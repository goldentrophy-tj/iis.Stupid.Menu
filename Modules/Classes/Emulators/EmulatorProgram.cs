/*
 * ii's Stupid Menu  Modules/Classes/Emulators/EmulatorProgram.cs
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

using iiMenu.Modules.Classes.Toys;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace iiMenu.Modules.Classes.Emulators
{
    /// <summary>Finds an emulator on this PC and the window it plays in. Has nothing from Unity in it, and works on its own thread.</summary>
    public sealed class EmulatorProgram
    {
        private const int Deepest = 3, MostFolders = 30000;
        private const int SmallestWidth = 160, SmallestHeight = 120;

        public readonly Emulator emulator;
        private readonly string path;
        private readonly object gate = new object();
        private List<IntPtr> windows = new List<IntPtr>();
        private IntPtr chosen, lastFront;
        private volatile bool stopping;

        /// <summary>Path is the file somebody picked, which can have any name.</summary>
        public EmulatorProgram(Emulator emulator, string path = null)
        {
            (this.emulator, this.path) = (emulator, path);
            new Thread(Watch) { IsBackground = true, Name = "iiMenu Emulator", Priority = ThreadPriority.BelowNormal }.Start();
        }

        public void Stop() => stopping = true;

        /// <summary>Zero while it is not running.</summary>
        public IntPtr Window { get { lock (gate) return chosen; } }

        public void Next()
        {
            lock (gate)
                if (windows.Count > 0)
                    chosen = windows[(windows.IndexOf(chosen) + 1) % windows.Count];
        }

        private void Watch()
        {
            while (!stopping)
            {
                List<IntPtr> now = Windows();
                IntPtr front = GetForegroundWindow();
                lock (gate)
                {
                    chosen = Choose(now, chosen, front, lastFront);
                    windows = now;
                    lastFront = front;
                }
                Thread.Sleep(400);
            }
        }

        /// <summary>The biggest window first. After that it goes along when the emulator opens another one, like a game or a list of files.</summary>
        public static IntPtr Choose(List<IntPtr> windows, IntPtr chosen, IntPtr front, IntPtr lastFront)
        {
            if (front != lastFront && windows.Contains(front))
                return front;
            return windows.Contains(chosen) ? chosen : windows.FirstOrDefault();
        }

        private List<IntPtr> Windows()
        {
            List<(IntPtr window, int size)> found = new List<(IntPtr, int)>();
            StringBuilder file = new StringBuilder(1024);
            EnumWindows((window, data) =>
            {
                if (!IsWindowVisible(window) || DwmGetWindowAttribute(window, 14, out int cloaked, 4) == 0 && cloaked != 0)
                    return true;
                GetWindowThreadProcessId(window, out uint id);
                IntPtr process = OpenProcess(0x1000, false, id);
                if (process == IntPtr.Zero)
                    return true;
                int length = file.Capacity;
                bool named = QueryFullProcessImageName(process, 0, file, ref length);
                CloseHandle(process);
                if (!named || !emulator.Is(file.ToString()) && !string.Equals(file.ToString(), path, StringComparison.OrdinalIgnoreCase))
                    return true;
                GetClientRect(window, out Area area);
                if (IsIconic(window))
                    found.Add((window, 1));
                else if (area.right >= SmallestWidth && area.bottom >= SmallestHeight)
                    found.Add((window, area.right * area.bottom));
                return true;
            }, IntPtr.Zero);
            return found.OrderByDescending(one => one.size).Select(one => one.window).ToList();
        }

        /// <summary>Where the picture of a window is on the desktop.</summary>
        public static bool Place(IntPtr window, out DesktopCapture.Monitor place)
        {
            place = default;
            IntPtr before = DesktopCapture.Aware();
            Spot corner = default;
            bool found = GetClientRect(window, out Area area) && ClientToScreen(window, ref corner) && area.right > 0 && area.bottom > 0 && !IsIconic(window);
            DesktopCapture.Restore(before);
            if (found)
                place = new DesktopCapture.Monitor { left = corner.x, top = corner.y, width = area.right, height = area.bottom };
            return found;
        }

        public static bool InFront(IntPtr window) => window != IntPtr.Zero && GetForegroundWindow() == window;

        /// <summary>Windows only lets the program in front give the front to another one, so this joins it for a moment.</summary>
        public static void Focus(IntPtr window)
        {
            if (window == IntPtr.Zero || InFront(window))
                return;
            uint me = GetCurrentThreadId(), other = GetWindowThreadProcessId(GetForegroundWindow(), out _);
            bool joined = other != 0 && other != me && AttachThreadInput(me, other, true);
            if (IsIconic(window))
                ShowWindow(window, 9);
            BringWindowToTop(window);
            SetForegroundWindow(window);
            if (joined)
                AttachThreadInput(me, other, false);
        }

        /// <summary>The same as its X button, so it can still save.</summary>
        public void Close()
        {
            lock (gate)
                foreach (IntPtr window in windows)
                    PostMessage(window, 0x0010, IntPtr.Zero, IntPtr.Zero);
        }

        #region Files

        private static List<string> programs;
        private static readonly object searching = new object();

        /// <summary>Looks where emulators usually are. Takes a while the first time, so not for the main thread.</summary>
        public static string Find(Emulator emulator)
        {
            lock (searching)
            {
                if (programs == null)
                {
                    programs = new List<string>();
                    int left = MostFolders;
                    foreach (string root in Roots().Distinct(StringComparer.OrdinalIgnoreCase))
                        Search(root, Deepest, programs, ref left);
                }
                return programs.Where(emulator.Is).OrderBy(path => Path.GetFileName(path).Length).FirstOrDefault(File.Exists);
            }
        }

        /// <summary>For when something new was installed.</summary>
        public static void Forget()
        {
            lock (searching)
                programs = null;
        }

        private static IEnumerable<string> Roots()
        {
            string Special(Environment.SpecialFolder folder) => Environment.GetFolderPath(folder);
            string home = Special(Environment.SpecialFolder.UserProfile), local = Special(Environment.SpecialFolder.LocalApplicationData), roaming = Special(Environment.SpecialFolder.ApplicationData);
            foreach (string folder in new[]
            {
                Path.Combine(roaming, "EmuDeck"), Path.Combine(local, "Programs"), Path.Combine(roaming, "RetroArch"), Path.Combine(local, "yuzu"), Path.Combine(local, "Microsoft", "WinGet", "Packages"),
                Path.Combine(home, "scoop", "apps"), Path.Combine(home, "Emulators"), Path.Combine(home, "Emulation"), Special(Environment.SpecialFolder.DesktopDirectory), Special(Environment.SpecialFolder.MyDocuments),
                Special(Environment.SpecialFolder.ProgramFiles), Special(Environment.SpecialFolder.ProgramFilesX86)
            })
                yield return folder;

            string[] likely = { "emu", "rom", "game", "retro", "console" };
            foreach (DriveInfo drive in DriveInfo.GetDrives())
            {
                string[] folders;
                try { folders = drive.DriveType == DriveType.Fixed && drive.IsReady ? Directory.GetDirectories(drive.Name) : new string[0]; }
                catch (Exception) { continue; }
                foreach (string folder in folders)
                {
                    string name = Path.GetFileName(folder).ToLowerInvariant();
                    if (likely.Any(name.Contains) || Emulator.All.Any(one => one.files.Any(file => name.StartsWith(file.TrimEnd('*'), StringComparison.Ordinal))))
                        yield return folder;
                    if (name.Contains("steam"))
                    {
                        yield return Path.Combine(folder, "steamapps", "common", "RetroArch");
                        yield return Path.Combine(folder, "steamapps", "common", "Dolphin");
                    }
                }
            }
        }

        private static void Search(string folder, int deep, List<string> found, ref int left)
        {
            if (left-- <= 0)
                return;
            try
            {
                found.AddRange(Directory.EnumerateFiles(folder, "*.exe").Where(file => Array.Exists(Emulator.All, one => one.Is(file))));
                if (deep > 0)
                    foreach (string inside in Directory.EnumerateDirectories(folder))
                        if ((File.GetAttributes(inside) & FileAttributes.ReparsePoint) == 0)
                            Search(inside, deep - 1, found, ref left);
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException) { }
        }

        public const string Pictures = "Pictures (*.png;*.jpg;*.jpeg)\0*.png;*.jpg;*.jpeg\0\0";

        /// <summary>The same as Ask, without waiting for it.</summary>
        public static Task<string> AskLater(string title, string filter)
        {
            TaskCompletionSource<string> picked = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            Thread ask = new Thread(() =>
            {
                try { picked.SetResult(Ask(title, filter)); }
                catch (Exception exception) { picked.SetException(exception); }
            }) { IsBackground = true, Name = "iiMenu Pick File" };
            ask.SetApartmentState(ApartmentState.STA);
            ask.Start();
            return picked.Task;
        }

        /// <summary>The window of Windows to pick a file with. Gives null when it was closed. Waits, so not for the main thread.</summary>
        public static string Ask(string title, string filter = "Programs (*.exe)\0*.exe\0\0")
        {
            const int most = 2048;
            OpenFile ask = new OpenFile { size = Marshal.SizeOf<OpenFile>(), filter = filter, file = Marshal.AllocHGlobal(most * 2), maxFile = most, title = title, flags = 0x1000 | 0x800 | 0x8 | 0x80000 };
            Marshal.WriteInt16(ask.file, 0);
            try { return GetOpenFileName(ref ask) ? Marshal.PtrToStringUni(ask.file) : null; }
            finally { Marshal.FreeHGlobal(ask.file); }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct OpenFile
        {
            public int size;
            public IntPtr owner, instance;
            public string filter;
            public IntPtr customFilter;
            public int maxCustomFilter, filterIndex;
            public IntPtr file;
            public int maxFile;
            public IntPtr fileTitle;
            public int maxFileTitle;
            public string folder, title;
            public int flags;
            public short fileOffset, fileExtension;
            public string extension;
            public IntPtr data, hook;
            public string template;
            public IntPtr reserved;
            public int reserved2, flagsEx;
        }

        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetOpenFileNameW")] private static extern bool GetOpenFileName(ref OpenFile ask);

        #endregion

        [StructLayout(LayoutKind.Sequential)] private struct Area { public int left, top, right, bottom; }
        [StructLayout(LayoutKind.Sequential)] private struct Spot { public int x, y; }
        private delegate bool WindowCall(IntPtr window, IntPtr data);

        [DllImport("user32.dll")] private static extern bool EnumWindows(WindowCall call, IntPtr data);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr window, out Area area);
        [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr window, ref Spot spot);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll")] private static extern bool BringWindowToTop(IntPtr window);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr window, int how);
        [DllImport("user32.dll")] private static extern bool AttachThreadInput(uint from, uint to, bool join);
        [DllImport("user32.dll", EntryPoint = "PostMessageW")] private static extern bool PostMessage(IntPtr window, uint message, IntPtr a, IntPtr b);
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr window, int which, out int value, int size);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
        [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(uint access, bool inherit, uint id);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "QueryFullProcessImageNameW")] private static extern bool QueryFullProcessImageName(IntPtr process, uint flags, StringBuilder path, ref int length);
    }
}
