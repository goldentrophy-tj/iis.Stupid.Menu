/*
 * ii's Stupid Menu  Libraries/Audio/ProgramVolumes.cs
 * A mod menu for Gorilla Tag with over 2000+ mods
 *
 * Copyright (C) 2027  Goldentrophy Software
 * https://tianjo.cc/goldentrophy/iis.Stupid.Menu
 *
 * This program is free software: you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation, either version 3 of the License, or
 * (at your option) any later version.
 *
 * This program is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 * GNU General Public License for more details.
 *
 * You should have received a copy of the GNU General Public License
 * along with this program.  If not, see <https://www.gnu.org/licenses/>.
 */

using iiMenu.Core;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace iiMenu.Libraries.Audio
{
    /// <summary>
    /// Turns the music players on this PC down in the Windows volume mixer and back up. Windows remembers these volumes, so the old ones
    /// are written to a file before the first change, and a start after a crash puts them back.
    /// Every COM call goes through raw vtable pointers, like in MediaCapture.
    /// </summary>
    public static class ProgramVolumes
    {
        private const float UserMoved = 0.015f;

        private sealed class Session
        {
            public IntPtr volume;
            public string id, key;
            public float original, set = -1f;
            public bool free;
        }

        private sealed class Saved
        {
            public float original, lowest;
        }

        private static readonly object gate = new object();
        private static readonly AutoResetEvent wake = new AutoResetEvent(false);
        private static readonly ManualResetEvent quiet = new ManualResetEvent(true);
        private static readonly Dictionary<string, Saved> saved = new Dictionary<string, Saved>();
        private static readonly List<Session> sessions = new List<Session>();
        private static HashSet<string> programs;
        private static string file;
        private static Thread thread;
        private static volatile bool on;
        private static volatile float target = 1f;

        /// <summary>1 is the volume the programs had before, 0.3 is 30% of it.</summary>
        public static float Target
        {
            set
            {
                if (target == value)
                    return;
                target = value;
                wake.Set();
            }
        }

        public static void Start(string saveFile, HashSet<string> names)
        {
            target = 1f;
            on = true;
            Run(saveFile, names);
        }

        /// <summary>Puts back what a crash left behind. Costs nothing when there is nothing to put back.</summary>
        public static void Recover(string saveFile, HashSet<string> names)
        {
            if (File.Exists(saveFile))
                Run(saveFile, names);
        }

        public static void Stop(bool wait)
        {
            on = false;
            target = 1f;
            wake.Set();
            if (wait)
                quiet.WaitOne(1500);
        }

        private static void Run(string saveFile, HashSet<string> names)
        {
            lock (gate)
            {
                file = saveFile;
                programs = names;
                if (thread != null)
                    return;
                thread = new Thread(Work) { IsBackground = true, Name = "iiMenu Program Volumes" };
                thread.Start();
            }
        }

        private static void Work()
        {
            CoInitializeEx(IntPtr.Zero, 0);
            float level = 1f;
            DateTime scanAt = DateTime.MinValue;
            try
            {
                Load();
                while (true)
                {
                    lock (gate)
                        if (!on && level >= 1f && saved.Count == 0)
                        {
                            thread = null;
                            return;
                        }

                    float goal = on ? target : 1f;
                    bool busy = goal < 1f || level < 1f;
                    if (!busy && saved.Count == 0)
                    {
                        wake.WaitOne();
                        scanAt = DateTime.MinValue;
                        continue;
                    }

                    if (goal < 1f)
                        quiet.Reset();
                    if (!busy || DateTime.UtcNow >= scanAt)
                    {
                        scanAt = DateTime.UtcNow.AddSeconds(2);
                        Scan();
                    }
                    // Down in 0.15 seconds and up in 0.8
                    level = !on ? 1f : goal < level ? Math.Max(goal, level - 0.2f) : Math.Min(goal, level + 0.04f);
                    Apply(level, goal);
                    if (level >= 1f && goal >= 1f)
                    {
                        Forget();
                        quiet.Set();
                        scanAt = DateTime.MinValue;
                        // What is left belongs to programs that are not open now
                        if (saved.Count > 0)
                            wake.WaitOne(15000);
                        continue;
                    }
                    wake.WaitOne(level == goal ? 250 : 30);
                }
            }
            catch (Exception e)
            {
                Logs.LogError($"Program volumes stopped: {e}");
                lock (gate)
                    thread = null;
                Free();
                quiet.Set();
            }
        }

        private static void Apply(float level, float goal)
        {
            foreach (Session session in sessions)
            {
                if (session.free || Method<ReadVolume>(session.volume, 4)(session.volume, out float now) != 0)
                    continue;
                if (session.set >= 0f && Math.Abs(now - session.set) > UserMoved)
                {
                    // Moved by hand in the mixer, so this is the volume to keep
                    session.free = true;
                    if (saved.Remove(session.id))
                        Save();
                    continue;
                }
                float wanted = session.original * level;
                if (Math.Abs(wanted - now) < 0.001f)
                {
                    session.set = now;
                    continue;
                }
                float lowest = session.original * Math.Min(level, goal);
                if (!saved.TryGetValue(session.id, out Saved old) || old.lowest > lowest + 0.001f)
                {
                    saved[session.id] = new Saved { original = session.original, lowest = lowest };
                    if (!Save())
                    {
                        saved.Remove(session.id);
                        session.free = true;
                        continue;
                    }
                }
                Guid context = Guid.Empty;
                if (Method<WriteVolume>(session.volume, 3)(session.volume, wanted, ref context) == 0)
                    session.set = wanted;
            }
        }

        // Everything that is open is back at its old volume, and the rest waits in the file until it is opened again
        private static void Forget()
        {
            bool changed = false;
            foreach (Session session in sessions)
                if (session.free || Math.Abs(session.set - session.original) < 0.01f)
                    changed |= saved.Remove(session.id);
            if (changed)
                Save();
            Free();
        }

        private static void Free()
        {
            foreach (Session session in sessions)
                Marshal.Release(session.volume);
            sessions.Clear();
        }

        private static void Load()
        {
            saved.Clear();
            if (!File.Exists(file))
                return;
            foreach (string line in File.ReadAllLines(file))
            {
                string[] parts = line.Split(new[] { '\t' }, 3);
                if (parts.Length == 3 && Number(parts[0], out float original) && Number(parts[1], out float lowest))
                    saved[parts[2]] = new Saved { original = original, lowest = lowest };
            }
            if (saved.Count == 0)
                File.Delete(file);
        }

        private static bool Number(string text, out float value) =>
            float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && value >= 0f && value <= 1f;

        private static bool Save()
        {
            try
            {
                if (saved.Count == 0)
                {
                    File.Delete(file);
                    return true;
                }
                string fresh = file + ".new";
                File.WriteAllLines(fresh, saved.Select(one => string.Format(CultureInfo.InvariantCulture, "{0:R}\t{1:R}\t{2}", one.Value.original, one.Value.lowest, one.Key)));
                File.Delete(file);
                File.Move(fresh, file);
                return true;
            }
            catch (Exception e)
            {
                Logs.LogWarning($"Could not save the old volumes: {e.Message}");
                return false;
            }
        }

        private static void Scan()
        {
            List<Session> found = new List<Session>();
            IntPtr devices = IntPtr.Zero, list = IntPtr.Zero;
            try
            {
                Guid maker = new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"), devicesId = new Guid("A95664D2-9614-4F35-A746-DE8DB63617E6");
                if (CoCreateInstance(ref maker, IntPtr.Zero, 23, ref devicesId, out devices) != 0 || Method<Endpoints>(devices, 3)(devices, 0, 1, out list) != 0)
                    return;
                Method<Count>(list, 3)(list, out int count);
                for (int i = 0; i < count; i++)
                    if (Method<Item>(list, 4)(list, i, out IntPtr device) == 0)
                    {
                        ScanDevice(device, found);
                        Marshal.Release(device);
                    }
            }
            finally
            {
                if (list != IntPtr.Zero)
                    Marshal.Release(list);
                if (devices != IntPtr.Zero)
                    Marshal.Release(devices);
            }

            foreach (Session session in found)
            {
                Session known = sessions.Find(one => one.key == session.key);
                if (known != null)
                {
                    session.original = known.original;
                    session.set = known.set;
                    session.free = known.free;
                }
            }
            Free();
            sessions.AddRange(found);
        }

        private static void ScanDevice(IntPtr device, List<Session> found)
        {
            IntPtr manager = IntPtr.Zero, list = IntPtr.Zero;
            try
            {
                Guid managerId = new Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F");
                if (Method<Activate>(device, 3)(device, ref managerId, 23, IntPtr.Zero, out manager) != 0 || Method<Get>(manager, 5)(manager, out list) != 0)
                    return;
                Method<Count>(list, 3)(list, out int count);
                for (int i = 0; i < count; i++)
                {
                    if (Method<Item>(list, 4)(list, i, out IntPtr plain) != 0)
                        continue;
                    try
                    {
                        Add(plain, found);
                    }
                    finally
                    {
                        Marshal.Release(plain);
                    }
                }
            }
            finally
            {
                if (list != IntPtr.Zero)
                    Marshal.Release(list);
                if (manager != IntPtr.Zero)
                    Marshal.Release(manager);
            }
        }

        private static void Add(IntPtr plain, List<Session> found)
        {
            Guid controlId = new Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), volumeId = new Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8");
            if (Marshal.QueryInterface(plain, ref controlId, out IntPtr control) != 0)
                return;
            try
            {
                if (Method<Process>(control, 14)(control, out uint process) < 0 || process == 0 || !programs.Contains(NameOf(process)) || !Read(control, 12, out string id) || !Read(control, 13, out string key))
                    return;
                if (Marshal.QueryInterface(plain, ref volumeId, out IntPtr volume) != 0)
                    return;
                Session session = new Session { volume = volume, id = id, key = key };
                Method<ReadVolume>(volume, 4)(volume, out session.original);
                // Windows gives a program that was turned down the same low volume when it comes back
                if (saved.TryGetValue(id, out Saved old))
                {
                    if (session.original >= old.lowest - 0.02f && session.original <= old.original + 0.02f)
                        session.original = old.original;
                    else if (saved.Remove(id))
                        Save();
                }
                found.Add(session);
            }
            finally
            {
                Marshal.Release(control);
            }
        }

        private static bool Read(IntPtr control, int slot, out string text)
        {
            text = null;
            if (Method<Get>(control, slot)(control, out IntPtr raw) != 0)
                return false;
            text = Marshal.PtrToStringUni(raw);
            Marshal.FreeCoTaskMem(raw);
            return text != null;
        }

        private static string NameOf(uint process)
        {
            IntPtr handle = OpenProcess(0x1000, false, process);
            if (handle == IntPtr.Zero)
                return "";
            StringBuilder path = new StringBuilder(1024);
            int length = path.Capacity;
            bool read = QueryFullProcessImageNameW(handle, 0, path, ref length);
            CloseHandle(handle);
            return read ? Path.GetFileName(path.ToString()) : "";
        }

        private static T Method<T>(IntPtr instance, int slot) where T : Delegate =>
            Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(instance), slot * IntPtr.Size));

        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int Endpoints(IntPtr self, int flow, int states, out IntPtr list);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int Count(IntPtr self, out int count);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int Item(IntPtr self, int index, out IntPtr item);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int Get(IntPtr self, out IntPtr value);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int Activate(IntPtr self, ref Guid id, int context, IntPtr options, out IntPtr instance);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int Process(IntPtr self, out uint id);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int WriteVolume(IntPtr self, float volume, ref Guid context);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int ReadVolume(IntPtr self, out float volume);

        [DllImport("ole32.dll")] private static extern int CoInitializeEx(IntPtr reserved, uint model);
        [DllImport("ole32.dll")] private static extern int CoCreateInstance(ref Guid maker, IntPtr outer, int context, ref Guid id, out IntPtr instance);
        [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(int access, bool inherit, uint process);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern bool QueryFullProcessImageNameW(IntPtr process, int flags, StringBuilder path, ref int length);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
    }
}
