/*
 * ii's Stupid Menu  Libraries/Audio/MediaCapture.cs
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
using System.Runtime.InteropServices;
using System.Threading;

namespace iiMenu.Libraries.Audio
{
    // Records the sound of media players with the Windows process loopback API (Windows 10 2004+).
    // Every COM call goes through raw vtable pointers, since Unity's Mono has unreliable COM interop.
    public static class MediaCapture
    {
        public const int Rate = 48000;
        private const int MaxQueued = Rate * 2 / 4;

        public static readonly HashSet<string> Players = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "spotify.exe", "chrome.exe", "msedge.exe", "firefox.exe", "librewolf.exe", "waterfox.exe", "zen.exe", "brave.exe", "opera.exe", "vivaldi.exe",
            "vlc.exe", "wmplayer.exe", "Microsoft.Media.Player.exe", "Music.UI.exe", "AppleMusic.exe", "iTunes.exe", "foobar2000.exe", "MusicBee.exe",
            "aimp.exe", "winamp.exe", "mpv.exe", "mpc-hc64.exe", "PotPlayerMini64.exe", "TIDAL.exe", "Deezer.exe", "Amazon Music.exe", "YouTube Music.exe"
        };

        private class Source
        {
            public uint Process;
            public IntPtr Client;
            public IntPtr Capture;
            public NextPacket Next;
            public GetBuffer Get;
            public ReleaseBuffer Release;

            // A ring that drops the oldest samples once it is full
            private readonly float[] ring = new float[MaxQueued];
            private int head;
            public int Count;

            public void Write(float[] data, int length)
            {
                int from = Math.Max(0, length - MaxQueued);
                length -= from;
                int drop = Math.Max(0, Count + length - MaxQueued);
                Skip(drop);

                int at = (head + Count) % MaxQueued;
                int first = Math.Min(length, MaxQueued - at);
                Array.Copy(data, from, ring, at, first);
                Array.Copy(data, from + first, ring, 0, length - first);
                Count += length;
            }

            public void Read(out float left, out float right)
            {
                left = ring[head];
                right = ring[head + 1];
                Skip(2);
            }

            public void Skip(int samples)
            {
                head += samples;
                if (head >= MaxQueued)
                    head -= MaxQueued;
                Count -= samples;
            }
        }

        private static readonly List<Source> sources = new List<Source>();
        private static readonly HashSet<string> users = new HashSet<string>();
        private static Thread thread;
        private static double readPosition;

        // RMS of what the players are putting out right now
        public static volatile float Level;

        public static void Acquire(string user)
        {
            lock (users)
            {
                users.Add(user);
                if (thread != null)
                    return;

                thread = new Thread(Run) { IsBackground = true, Name = "iiMenu Media Capture" };
                thread.Start();
            }
        }

        public static void Release(string user)
        {
            lock (users)
                users.Remove(user);
        }

        // Adds the captured audio on top of an interleaved stereo buffer
        public static void Mix(float[] buffer, int outputRate, float volume)
        {
            double step = (double)Rate / outputRate;
            int frames = buffer.Length / 2;
            int needed = (int)(readPosition + frames * step);

            lock (sources)
            {
                foreach (Source source in sources)
                {
                    int consumed = 0;
                    float left = 0f, right = 0f;
                    double position = readPosition;

                    for (int frame = 0; frame < frames; frame++)
                    {
                        while (consumed <= (int)position && source.Count >= 2)
                        {
                            source.Read(out left, out right);
                            consumed++;
                        }

                        if (consumed <= (int)position)
                            break;

                        buffer[frame * 2] += left * volume;
                        buffer[frame * 2 + 1] += right * volume;
                        position += step;
                    }

                    if (consumed < needed)
                        source.Skip(Math.Min(needed - consumed, source.Count / 2) * 2);
                }
            }

            readPosition += frames * step - needed;
        }

        private static void Run()
        {
            CoInitializeEx(IntPtr.Zero, 0);
            HashSet<uint> failed = new HashSet<uint>();
            DateTime nextScan = DateTime.MinValue;

            try
            {
                while (true)
                {
                    lock (users)
                    {
                        if (users.Count == 0)
                        {
                            thread = null;
                            break;
                        }
                    }

                    if (DateTime.UtcNow >= nextScan)
                    {
                        nextScan = DateTime.UtcNow.AddSeconds(2);
                        Scan(failed);
                    }

                    Pump();
                    Thread.Sleep(10);
                }
            }
            catch (Exception e)
            {
                Logs.LogError($"Media capture stopped: {e}");
                lock (users)
                    thread = null;
            }

            // A newer thread may own the sources already, so only drop them when nothing replaced this one
            lock (users)
            {
                if (thread != null)
                    return;
            }

            lock (sources)
            {
                sources.ForEach(Close);
                sources.Clear();
            }

            Level = 0f;
        }

        private static void Scan(HashSet<uint> failed)
        {
            HashSet<uint> running = FindPlayers();

            lock (sources)
            {
                foreach (Source source in sources.FindAll(source => !running.Contains(source.Process)))
                {
                    sources.Remove(source);
                    Close(source);
                }
            }

            foreach (uint process in running)
            {
                if (failed.Contains(process) || sources.Exists(source => source.Process == process))
                    continue;

                Source source = Open(process);
                if (source == null)
                {
                    failed.Add(process);
                    continue;
                }

                lock (sources)
                    sources.Add(source);
            }
        }

        // The topmost process of each player, capturing it covers its children (browsers play audio from one)
        private static HashSet<uint> FindPlayers()
        {
            Dictionary<uint, (uint Parent, string Name)> processes = new Dictionary<uint, (uint Parent, string Name)>();
            IntPtr snapshot = CreateToolhelp32Snapshot(2, 0);

            ProcessEntry entry = new ProcessEntry { Size = (uint)Marshal.SizeOf(typeof(ProcessEntry)) };
            for (bool more = Process32FirstW(snapshot, ref entry); more; more = Process32NextW(snapshot, ref entry))
                processes[entry.Id] = (entry.Parent, entry.Name);

            CloseHandle(snapshot);

            HashSet<uint> found = new HashSet<uint>();
            foreach (var process in processes)
                if (Players.Contains(process.Value.Name) && !(processes.TryGetValue(process.Value.Parent, out var parent) && string.Equals(parent.Name, process.Value.Name, StringComparison.OrdinalIgnoreCase)))
                    found.Add(process.Key);

            return found;
        }

        private static Source Open(uint process)
        {
            IntPtr parameters = Marshal.AllocHGlobal(12);
            IntPtr variant = Marshal.AllocHGlobal(24);
            IntPtr format = Marshal.AllocHGlobal(18);
            IntPtr operation = IntPtr.Zero;
            Source source = new Source { Process = process };

            try
            {
                // AUDIOCLIENT_ACTIVATION_PARAMS: process loopback, include this process tree
                Marshal.WriteInt32(parameters, 0, 1);
                Marshal.WriteInt32(parameters, 4, (int)process);
                Marshal.WriteInt32(parameters, 8, 0);

                // PROPVARIANT holding a VT_BLOB
                for (int i = 0; i < 24; i += 8)
                    Marshal.WriteInt64(variant, i, 0);

                Marshal.WriteInt16(variant, 0, 65);
                Marshal.WriteInt32(variant, 8, 12);
                Marshal.WriteIntPtr(variant, 16, parameters);

                activated.Reset();
                Guid clientId = new Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2");
                Check(ActivateAudioInterfaceAsync("VAD\\Process_Loopback", ref clientId, variant, CompletionHandler(), out operation));

                if (!activated.WaitOne(2000))
                    throw new TimeoutException("Activation timed out");

                Check(Method<GetResult>(operation, 3)(operation, out int result, out source.Client));
                Check(result);

                // WAVEFORMATEX: 32 bit float stereo
                Marshal.WriteInt16(format, 0, 3);
                Marshal.WriteInt16(format, 2, 2);
                Marshal.WriteInt32(format, 4, Rate);
                Marshal.WriteInt32(format, 8, Rate * 8);
                Marshal.WriteInt16(format, 12, 8);
                Marshal.WriteInt16(format, 14, 32);
                Marshal.WriteInt16(format, 16, 0);

                // Loopback, event driven, converted to our format
                const uint flags = 0x00020000 | 0x00040000 | 0x80000000 | 0x08000000;
                Check(Method<Initialize>(source.Client, 3)(source.Client, 0, flags, 2000000, 0, format, IntPtr.Zero));
                Check(Method<SetEventHandle>(source.Client, 13)(source.Client, packetEvent));

                Guid captureId = new Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317");
                Check(Method<GetService>(source.Client, 14)(source.Client, ref captureId, out source.Capture));
                source.Get = Method<GetBuffer>(source.Capture, 3);
                source.Release = Method<ReleaseBuffer>(source.Capture, 4);
                source.Next = Method<NextPacket>(source.Capture, 5);
                Check(Method<Simple>(source.Client, 10)(source.Client));
                return source;
            }
            catch (Exception e)
            {
                Logs.LogWarning($"Could not capture process {process}: {e.Message}");
                Close(source);
                return null;
            }
            finally
            {
                if (operation != IntPtr.Zero)
                    Marshal.Release(operation);

                Marshal.FreeHGlobal(parameters);
                Marshal.FreeHGlobal(variant);
                Marshal.FreeHGlobal(format);
            }
        }

        private static float[] packetData = new float[0];

        private static void Pump()
        {
            double energy = 0;
            int count = 0;
            float[] data = packetData;

            // Only this thread changes the list, so it can be walked without the lock
            foreach (Source source in sources)
            {
                while (source.Next(source.Capture, out uint size) == 0 && size > 0)
                {
                    if (source.Get(source.Capture, out IntPtr pointer, out uint frames, out uint flags, IntPtr.Zero, IntPtr.Zero) != 0)
                        break;

                    int length = (int)frames * 2;
                    if (data.Length < length)
                        data = packetData = new float[length];

                    // AUDCLNT_BUFFERFLAGS_SILENT
                    if ((flags & 2) != 0)
                        Array.Clear(data, 0, length);
                    else
                        Marshal.Copy(pointer, data, 0, length);

                    source.Release(source.Capture, frames);

                    lock (sources)
                        source.Write(data, length);

                    for (int i = 0; i < length; i++)
                        energy += data[i] * data[i];

                    count += length;
                }
            }

            Level = count > 0 ? (float)Math.Sqrt(energy / count) : Level * 0.8f;
        }

        private static void Close(Source source)
        {
            if (source.Capture != IntPtr.Zero)
                Marshal.Release(source.Capture);

            if (source.Client != IntPtr.Zero)
            {
                Method<Simple>(source.Client, 11)(source.Client);
                Marshal.Release(source.Client);
            }
        }

        private static void Check(int result)
        {
            if (result < 0)
                Marshal.ThrowExceptionForHR(result);
        }

        private static T Method<T>(IntPtr instance, int slot) where T : Delegate =>
            Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(instance), slot * IntPtr.Size));

        // A hand built IActivateAudioInterfaceCompletionHandler, which also has to claim IAgileObject
        private static readonly ManualResetEvent activated = new ManualResetEvent(false);
        private static readonly IntPtr packetEvent = CreateEventW(IntPtr.Zero, false, false, IntPtr.Zero);
        private static readonly QueryInterface queryInterface = (IntPtr self, ref Guid id, out IntPtr instance) =>
        {
            bool known = id == new Guid("00000000-0000-0000-C000-000000000046") || id == new Guid("94ea2b94-e9cc-49e0-c0ff-ee64ca8f5b90") || id == new Guid("41D949AB-9862-444A-80F6-C261334DA5EB");
            instance = known ? self : IntPtr.Zero;
            return known ? 0 : unchecked((int)0x80004002);
        };
        private static readonly Simple reference = self => 1;
        private static readonly Completed completed = (self, operation) =>
        {
            activated.Set();
            return 0;
        };
        private static IntPtr handler;

        private static IntPtr CompletionHandler()
        {
            if (handler != IntPtr.Zero)
                return handler;

            IntPtr table = Marshal.AllocHGlobal(IntPtr.Size * 4);
            Marshal.WriteIntPtr(table, 0, Marshal.GetFunctionPointerForDelegate(queryInterface));
            Marshal.WriteIntPtr(table, IntPtr.Size, Marshal.GetFunctionPointerForDelegate(reference));
            Marshal.WriteIntPtr(table, IntPtr.Size * 2, Marshal.GetFunctionPointerForDelegate(reference));
            Marshal.WriteIntPtr(table, IntPtr.Size * 3, Marshal.GetFunctionPointerForDelegate(completed));

            handler = Marshal.AllocHGlobal(IntPtr.Size);
            Marshal.WriteIntPtr(handler, table);
            return handler;
        }

        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int QueryInterface(IntPtr self, ref Guid id, out IntPtr instance);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int Completed(IntPtr self, IntPtr operation);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int Simple(IntPtr self);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int GetResult(IntPtr self, out int result, out IntPtr instance);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int Initialize(IntPtr self, int shareMode, uint flags, long duration, long periodicity, IntPtr format, IntPtr session);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int SetEventHandle(IntPtr self, IntPtr handle);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int GetService(IntPtr self, ref Guid id, out IntPtr service);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int NextPacket(IntPtr self, out uint frames);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int GetBuffer(IntPtr self, out IntPtr data, out uint frames, out uint flags, IntPtr devicePosition, IntPtr performancePosition);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int ReleaseBuffer(IntPtr self, uint frames);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct ProcessEntry
        {
            public uint Size;
            public uint Usage;
            public uint Id;
            public IntPtr Heap;
            public uint Module;
            public uint Threads;
            public uint Parent;
            public int Priority;
            public uint Flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Name;
        }

        [DllImport("Mmdevapi.dll")] private static extern int ActivateAudioInterfaceAsync([MarshalAs(UnmanagedType.LPWStr)] string path, ref Guid id, IntPtr parameters, IntPtr completionHandler, out IntPtr operation);
        [DllImport("ole32.dll")] private static extern int CoInitializeEx(IntPtr reserved, uint model);
        [DllImport("kernel32.dll")] private static extern IntPtr CreateEventW(IntPtr security, bool manualReset, bool initialState, IntPtr name);
        [DllImport("kernel32.dll")] private static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint process);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern bool Process32FirstW(IntPtr snapshot, ref ProcessEntry entry);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern bool Process32NextW(IntPtr snapshot, ref ProcessEntry entry);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
    }
}
