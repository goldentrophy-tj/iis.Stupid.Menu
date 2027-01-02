/*
 * ii's Stupid Menu  Modules/Classes/Toys/DesktopCapture.cs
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

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace iiMenu.Modules.Classes.Toys
{
    /// <summary>
    /// Copies one monitor or window into memory on its own thread. Uses Desktop Duplication and falls back to GDI. A locked screen,
    /// a new resolution or a lost graphics device only makes it start over. Has nothing from Unity in it, so it runs in a console too.
    /// </summary>
    public sealed class DesktopCapture
    {
        public struct Monitor
        {
            public string device;
            public int left, top, width, height;
            public bool main;
        }

        private readonly object gate = new object();
        private readonly Monitor monitor;
        private readonly Func<IntPtr> window;
        private readonly int widest;
        private byte[] back = new byte[0], ready = new byte[0], front = new byte[0];
        private int readyWidth, readyHeight;
        private bool fresh;
        private volatile bool stopping;
        private volatile int rate;

        public volatile bool Paused;
        public string Status { get; private set; } = "Starting";
        public string Method { get; private set; } = "";

        public int Rate { set => rate = Math.Max(1, Math.Min(value, 90)); }

        public DesktopCapture(Monitor monitor, int rate, int widest) : this(monitor, rate, widest, null) { }

        /// <summary>A window instead of a monitor, also while something else is over it. Window gives zero while there is none.</summary>
        public DesktopCapture(Func<IntPtr> window, int rate, int widest) : this(default(Monitor), rate, widest, window) { }

        private DesktopCapture(Monitor monitor, int rate, int widest, Func<IntPtr> window)
        {
            (this.monitor, this.widest, this.window) = (monitor, widest, window);
            Rate = rate;
            new Thread(Run) { IsBackground = true, Name = "iiMenu Desktop Capture", Priority = ThreadPriority.BelowNormal }.Start();
        }

        public void Stop() => stopping = true;

        /// <summary>BGRA, top row first. The array is reused, so read it before the next call.</summary>
        public bool TryTake(out byte[] pixels, out int width, out int height)
        {
            lock (gate)
            {
                pixels = null;
                width = readyWidth;
                height = readyHeight;
                if (!fresh)
                    return false;
                (front, ready) = (ready, front);
                pixels = front;
                fresh = false;
                return true;
            }
        }

        private void Publish(int width, int height)
        {
            lock (gate)
            {
                (back, ready) = (ready, back);
                readyWidth = width;
                readyHeight = height;
                fresh = true;
            }
            Status = "";
        }

        private byte[] Back(int width, int height)
        {
            int size = width * height * 4;
            if (back.Length != size)
                back = new byte[size];
            return back;
        }

        private void Run()
        {
            Aware();
            if (window != null)
            {
                CopyWindow();
                return;
            }
            while (!stopping)
            {
                try
                {
                    Method = "Desktop Duplication";
                    Duplicate();
                }
                catch (Exception exception) { Status = exception.Message; }
                if (stopping)
                    break;

                try
                {
                    Method = "GDI";
                    CopyWithGdi(10f);
                }
                catch (Exception exception) { Status = exception.Message; }

                for (int i = 0; i < 10 && !stopping; i++)
                    Thread.Sleep(100);
            }
        }

        private bool WaitTurn(Stopwatch clock, ref double next)
        {
            double wait = next - clock.Elapsed.TotalMilliseconds;
            if (wait > 1)
                Thread.Sleep((int)wait);
            next = Math.Max(next + 1000.0 / rate, clock.Elapsed.TotalMilliseconds);
            while (Paused && !stopping)
                Thread.Sleep(100);
            return !stopping;
        }

        #region Desktop Duplication

        private const int WaitTimeout = unchecked((int)0x887A0027);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int QueryCall(IntPtr self, ref Guid id, out IntPtr made);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int EnumCall(IntPtr self, uint index, out IntPtr made);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int DescCall(IntPtr self, IntPtr desc);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int DuplicateCall(IntPtr self, IntPtr device, out IntPtr made);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int AcquireCall(IntPtr self, uint timeout, IntPtr info, out IntPtr resource);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int ReleaseFrameCall(IntPtr self);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int TextureCall(IntPtr self, uint[] desc, IntPtr data, out IntPtr made);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int ViewCall(IntPtr self, IntPtr resource, IntPtr desc, out IntPtr made);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate void RegionCall(IntPtr self, IntPtr to, uint toLevel, uint x, uint y, uint z, IntPtr from, uint fromLevel, IntPtr box);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate void OneCall(IntPtr self, IntPtr other);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int MapCall(IntPtr self, IntPtr resource, uint level, uint kind, uint flags, out Mapped mapped);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate void UnmapCall(IntPtr self, IntPtr resource, uint level);

        [StructLayout(LayoutKind.Sequential)]
        private struct Mapped
        {
            public IntPtr data;
            public uint rowPitch, depthPitch;
        }

        [DllImport("dxgi.dll")] private static extern int CreateDXGIFactory1(ref Guid id, out IntPtr factory);
        [DllImport("d3d11.dll")] private static extern int D3D11CreateDevice(IntPtr adapter, int driver, IntPtr software, uint flags, IntPtr levels, uint levelCount, uint sdk, out IntPtr device, out int level, out IntPtr context);

        private static T Slot<T>(IntPtr self, int slot) where T : Delegate =>
            Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(self), slot * IntPtr.Size));

        private static void Check(int result, string step)
        {
            if (result < 0)
                throw new InvalidOperationException($"{step} failed (0x{result:X8})");
        }

        private static void Free(ref IntPtr pointer)
        {
            if (pointer != IntPtr.Zero)
                Marshal.Release(pointer);
            pointer = IntPtr.Zero;
        }

        private void Duplicate()
        {
            IntPtr factory = IntPtr.Zero, adapter = IntPtr.Zero, output = IntPtr.Zero, output1 = IntPtr.Zero, device = IntPtr.Zero, context = IntPtr.Zero, duplication = IntPtr.Zero;
            IntPtr small = IntPtr.Zero, view = IntPtr.Zero, staging = IntPtr.Zero, resource = IntPtr.Zero, texture = IntPtr.Zero;
            IntPtr info = Marshal.AllocHGlobal(256);
            ReleaseFrameCall releaseFrame = null;
            bool holding = false;
            try
            {
                Guid factoryId = new Guid("770aae78-f26f-4dba-a829-253c83d1b387"), outputId = new Guid("00cddea8-939b-4b83-a340-a685226666cc"), textureId = new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");
                Check(CreateDXGIFactory1(ref factoryId, out factory), "CreateDXGIFactory1");
                EnumCall adapters = Slot<EnumCall>(factory, 12);
                for (uint a = 0; output == IntPtr.Zero && adapters(factory, a, out adapter) >= 0; a++)
                {
                    EnumCall outputs = Slot<EnumCall>(adapter, 7);
                    for (uint o = 0; outputs(adapter, o, out output) >= 0; o++)
                    {
                        Slot<DescCall>(output, 7)(output, info);
                        if (Marshal.PtrToStringUni(info, 32).Split('\0')[0] == monitor.device)
                            break;
                        Free(ref output);
                    }
                    if (output == IntPtr.Zero)
                        Free(ref adapter);
                }
                if (output == IntPtr.Zero)
                    throw new InvalidOperationException("The monitor is gone");
                if (Marshal.ReadInt32(info, 84) > 1)
                    throw new InvalidOperationException("Rotated monitor");

                Check(D3D11CreateDevice(adapter, 0, IntPtr.Zero, 0x20, IntPtr.Zero, 0, 7, out device, out _, out context), "D3D11CreateDevice");
                Check(Marshal.QueryInterface(output, ref outputId, out output1), "IDXGIOutput1");
                Check(Slot<DuplicateCall>(output1, 22)(output1, device, out duplication), "DuplicateOutput");

                AcquireCall acquire = Slot<AcquireCall>(duplication, 8);
                releaseFrame = Slot<ReleaseFrameCall>(duplication, 14);
                TextureCall createTexture = Slot<TextureCall>(device, 5);
                RegionCall copyRegion = Slot<RegionCall>(context, 46);
                OneCall generateMips = Slot<OneCall>(context, 54);
                MapCall map = Slot<MapCall>(context, 14);
                UnmapCall unmap = Slot<UnmapCall>(context, 15);

                uint[] desc = new uint[11];
                IntPtr descPointer = Marshal.AllocHGlobal(44);
                int width = 0, height = 0, level = 0, format = 0;
                Stopwatch clock = Stopwatch.StartNew();
                double next = 0;
                bool first = true;
                try
                {
                    while (WaitTurn(clock, ref next))
                    {
                        int result = acquire(duplication, 250, info, out resource);
                        if (result == WaitTimeout)
                        {
                            if (first && clock.Elapsed.TotalSeconds > 2)
                                throw new InvalidOperationException("No picture yet");
                            continue;
                        }
                        Check(result, "AcquireNextFrame");
                        holding = true;

                        // Zero means only the mouse moved, or that this is the black picture Windows starts with
                        if (Marshal.ReadInt64(info) == 0)
                        {
                            Free(ref resource);
                            releaseFrame(duplication);
                            holding = false;
                            continue;
                        }

                        Check(Marshal.QueryInterface(resource, ref textureId, out texture), "ID3D11Texture2D");
                        Slot<DescCall>(texture, 10)(texture, descPointer);
                        int newWidth = Marshal.ReadInt32(descPointer), newHeight = Marshal.ReadInt32(descPointer, 4), newFormat = Marshal.ReadInt32(descPointer, 16);
                        if (newWidth != width || newHeight != height || newFormat != format)
                        {
                            width = newWidth;
                            height = newHeight;
                            format = newFormat;
                            if (format != 87)
                                throw new InvalidOperationException($"Unknown desktop format {format}");
                            level = 0;
                            while (width >> level > widest * 1.15f)
                                level++;
                            Free(ref view);
                            Free(ref small);
                            Free(ref staging);
                            desc[0] = (uint)width; desc[1] = (uint)height; desc[2] = (uint)level + 1; desc[3] = 1; desc[4] = (uint)format; desc[5] = 1; desc[6] = 0;
                            desc[7] = 0; desc[8] = 0x28; desc[9] = 0; desc[10] = 1;
                            if (level > 0)
                            {
                                Check(createTexture(device, desc, IntPtr.Zero, out small), "CreateTexture2D");
                                Check(Slot<ViewCall>(device, 7)(device, small, IntPtr.Zero, out view), "CreateShaderResourceView");
                            }
                            desc[0] = (uint)Math.Max(1, width >> level); desc[1] = (uint)Math.Max(1, height >> level); desc[2] = 1;
                            desc[7] = 3; desc[8] = 0; desc[9] = 0x20000; desc[10] = 0;
                            Check(createTexture(device, desc, IntPtr.Zero, out staging), "CreateTexture2D");
                        }

                        if (level > 0)
                        {
                            copyRegion(context, small, 0, 0, 0, 0, texture, 0, IntPtr.Zero);
                            generateMips(context, view);
                            copyRegion(context, staging, 0, 0, 0, 0, small, (uint)level, IntPtr.Zero);
                        }
                        else
                            copyRegion(context, staging, 0, 0, 0, 0, texture, 0, IntPtr.Zero);

                        Free(ref texture);
                        Free(ref resource);
                        releaseFrame(duplication);
                        holding = false;

                        Check(map(context, staging, 0, 1, 0, out Mapped mapped), "Map");
                        int w = Math.Max(1, width >> level), h = Math.Max(1, height >> level);
                        byte[] pixels = Back(w, h);
                        for (int y = 0; y < h; y++)
                            Marshal.Copy(IntPtr.Add(mapped.data, y * (int)mapped.rowPitch), pixels, y * w * 4, w * 4);
                        unmap(context, staging, 0);
                        first = false;
                        Publish(w, h);
                    }
                }
                finally { Marshal.FreeHGlobal(descPointer); }
            }
            finally
            {
                if (holding)
                    releaseFrame(duplication);
                Free(ref texture);
                Free(ref resource);
                Free(ref staging);
                Free(ref view);
                Free(ref small);
                Free(ref duplication);
                Free(ref context);
                Free(ref device);
                Free(ref output1);
                Free(ref output);
                Free(ref adapter);
                Free(ref factory);
                Marshal.FreeHGlobal(info);
            }
        }

        #endregion

        #region GDI

        [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr window);
        [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr window, IntPtr dc);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateDIBSection(IntPtr dc, int[] info, uint usage, out IntPtr bits, IntPtr section, uint offset);
        [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc, IntPtr thing);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr thing);
        [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] private static extern int SetStretchBltMode(IntPtr dc, int mode);
        [DllImport("gdi32.dll")] private static extern bool StretchBlt(IntPtr to, int x, int y, int width, int height, IntPtr from, int fromX, int fromY, int fromWidth, int fromHeight, uint operation);
        [DllImport("gdi32.dll")] private static extern bool GdiFlush();

        private void CopyWithGdi(float seconds)
        {
            Monitor now = monitor;
            bool found = false;
            foreach (Monitor other in Monitors())
                if (other.device == monitor.device)
                {
                    now = other;
                    found = true;
                }
            if (!found)
                throw new InvalidOperationException("The monitor is gone");

            float scale = Math.Min(1f, widest / (float)now.width);
            int width = Math.Max(1, (int)(now.width * scale)), height = Math.Max(1, (int)(now.height * scale));
            IntPtr screen = GetDC(IntPtr.Zero), memory = CreateCompatibleDC(screen), bitmap = IntPtr.Zero, old = IntPtr.Zero;
            try
            {
                bitmap = CreateDIBSection(screen, new[] { 40, width, -height, 1 | 32 << 16, 0, 0, 0, 0, 0, 0 }, 0, out IntPtr bits, IntPtr.Zero, 0);
                if (bitmap == IntPtr.Zero)
                    throw new InvalidOperationException("The screen can't be read right now");
                old = SelectObject(memory, bitmap);
                SetStretchBltMode(memory, scale < 1f ? 4 : 3);
                Stopwatch clock = Stopwatch.StartNew();
                double next = 0;
                while (clock.Elapsed.TotalSeconds < seconds && WaitTurn(clock, ref next))
                {
                    if (!StretchBlt(memory, 0, 0, width, height, screen, now.left, now.top, now.width, now.height, 0x00CC0020))
                        throw new InvalidOperationException("The screen is locked");
                    GdiFlush();
                    Marshal.Copy(bits, Back(width, height), 0, width * height * 4);
                    Publish(width, height);
                }
            }
            finally
            {
                if (old != IntPtr.Zero)
                    SelectObject(memory, old);
                if (bitmap != IntPtr.Zero)
                    DeleteObject(bitmap);
                DeleteDC(memory);
                ReleaseDC(IntPtr.Zero, screen);
            }
        }

        #endregion

        #region Window

        [DllImport("user32.dll")] private static extern bool PrintWindow(IntPtr window, IntPtr dc, uint flags);
        [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr window, int[] area);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr window, int how);

        private void CopyWindow()
        {
            IntPtr memory = CreateCompatibleDC(IntPtr.Zero), bitmap = IntPtr.Zero, old = IntPtr.Zero, bits = IntPtr.Zero;
            int width = 0, height = 0;
            int[] area = new int[4];
            Stopwatch clock = Stopwatch.StartNew();
            double next = 0;
            while (WaitTurn(clock, ref next))
            {
                IntPtr now = window();
                if (now == IntPtr.Zero)
                {
                    Status = "Not running";
                    Thread.Sleep(200);
                    continue;
                }
                // Windows does not draw a window that is minimized
                if (IsIconic(now))
                {
                    ShowWindow(now, 4);
                    Thread.Sleep(200);
                    continue;
                }
                if (!GetClientRect(now, area) || area[2] <= 0 || area[3] <= 0)
                    continue;
                if (area[2] != width || area[3] != height)
                {
                    if (bitmap != IntPtr.Zero)
                    {
                        SelectObject(memory, old);
                        DeleteObject(bitmap);
                    }
                    (width, height) = (area[2], area[3]);
                    bitmap = CreateDIBSection(memory, new[] { 40, width, -height, 1 | 32 << 16, 0, 0, 0, 0, 0, 0 }, 0, out bits, IntPtr.Zero, 0);
                    if (bitmap == IntPtr.Zero)
                    {
                        width = height = 0;
                        Thread.Sleep(500);
                        continue;
                    }
                    old = SelectObject(memory, bitmap);
                }
                if (!PrintWindow(now, memory, 3))
                    continue;
                GdiFlush();
                int step = (width + widest - 1) / widest, w = width / step, h = height / step;
                byte[] pixels = Back(w, h);
                if (step == 1)
                    Marshal.Copy(bits, pixels, 0, pixels.Length);
                else
                    Shrink(bits, width, pixels, w, h, step);
                Publish(w, h);
            }
            if (bitmap != IntPtr.Zero)
            {
                SelectObject(memory, old);
                DeleteObject(bitmap);
            }
            DeleteDC(memory);
        }

        private static void Shrink(IntPtr from, int width, byte[] to, int w, int h, int step)
        {
            int[] row = new int[width], small = new int[w];
            for (int y = 0; y < h; y++)
            {
                Marshal.Copy(IntPtr.Add(from, y * step * width * 4), row, 0, width);
                for (int x = 0; x < w; x++)
                    small[x] = row[x * step];
                Buffer.BlockCopy(small, 0, to, y * w * 4, w * 4);
            }
        }

        #endregion

        #region Monitors

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct MonitorInfo
        {
            public int size, left, top, right, bottom, workLeft, workTop, workRight, workBottom;
            public uint flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string device;
        }

        private delegate bool MonitorCall(IntPtr monitor, IntPtr dc, IntPtr area, IntPtr data);
        [DllImport("user32.dll")] private static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorCall call, IntPtr data);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetMonitorInfoW")] private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
        [DllImport("user32.dll")] private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);

        /// <summary>Real pixels instead of scaled ones, for the calling thread. Returns what it was before.</summary>
        public static IntPtr Aware()
        {
            try { return SetThreadDpiAwarenessContext(new IntPtr(-4)); }
            catch (EntryPointNotFoundException) { return IntPtr.Zero; }
        }

        public static void Restore(IntPtr context)
        {
            if (context != IntPtr.Zero)
                SetThreadDpiAwarenessContext(context);
        }

        public static List<Monitor> Monitors()
        {
            List<Monitor> found = new List<Monitor>();
            IntPtr before = Aware();
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (handle, dc, area, data) =>
            {
                MonitorInfo info = new MonitorInfo { size = Marshal.SizeOf<MonitorInfo>() };
                if (GetMonitorInfo(handle, ref info))
                    found.Add(new Monitor { device = info.device, left = info.left, top = info.top, width = info.right - info.left, height = info.bottom - info.top, main = (info.flags & 1) != 0 });
                return true;
            }, IntPtr.Zero);
            Restore(before);
            found.Sort((a, b) => a.main != b.main ? (a.main ? -1 : 1) : a.left.CompareTo(b.left));
            return found;
        }

        #endregion
    }

    /// <summary>Sends the mouse and keys to Windows, for touches on the TV.</summary>
    public static class DesktopInput
    {
        [StructLayout(LayoutKind.Explicit, Size = 40)]
        private struct Input
        {
            [FieldOffset(0)] public uint type;
            [FieldOffset(8)] public int x;
            [FieldOffset(12)] public int y;
            [FieldOffset(16)] public uint wheel;
            [FieldOffset(20)] public uint mouseFlags;
            [FieldOffset(8)] public ushort key;
            [FieldOffset(10)] public ushort letter;
            [FieldOffset(12)] public uint keyFlags;
        }

        [DllImport("user32.dll", SetLastError = true)] private static extern uint SendInput(uint count, Input[] inputs, int size);
        [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);
        [DllImport("user32.dll")] private static extern bool GetCursorPos(out Point point);

        [StructLayout(LayoutKind.Sequential)]
        private struct Point { public int x, y; }

        private const uint Move = 0x0001, Absolute = 0x8000, Desktop = 0x4000, Wheel = 0x0800;

        /// <summary>Turns a spot on a monitor (0 to 1, from the top left) into the 0 to 65535 range Windows wants over all monitors.</summary>
        public static (int x, int y) Spread(DesktopCapture.Monitor monitor, float u, float v, int left, int top, int width, int height)
        {
            double x = monitor.left + Math.Max(0f, Math.Min(u, 1f)) * (monitor.width - 1), y = monitor.top + Math.Max(0f, Math.Min(v, 1f)) * (monitor.height - 1);
            return ((int)Math.Round((x - left + 0.5) * 65536.0 / width), (int)Math.Round((y - top + 0.5) * 65536.0 / height));
        }

        public static void MoveTo(DesktopCapture.Monitor monitor, float u, float v)
        {
            IntPtr before = DesktopCapture.Aware();
            var (x, y) = Spread(monitor, u, v, GetSystemMetrics(76), GetSystemMetrics(77), GetSystemMetrics(78), GetSystemMetrics(79));
            Send(new Input { x = x, y = y, mouseFlags = Move | Absolute | Desktop });
            DesktopCapture.Restore(before);
        }

        public static void Button(bool right, bool down) =>
            Send(new Input { mouseFlags = right ? (down ? 0x0008u : 0x0010u) : down ? 0x0002u : 0x0004u });

        public static void Scroll(float notches) =>
            Send(new Input { wheel = unchecked((uint)(int)(notches * 120f)), mouseFlags = Wheel });

        public static void Type(char letter)
        {
            Send(new Input { type = 1, letter = letter, keyFlags = 0x0004 });
            Send(new Input { type = 1, letter = letter, keyFlags = 0x0004 | 0x0002 });
        }

        public static void Key(ushort virtualKey, bool extended = false)
        {
            uint flags = extended ? 1u : 0u;
            Send(new Input { type = 1, key = virtualKey, keyFlags = flags });
            Send(new Input { type = 1, key = virtualKey, keyFlags = flags | 0x0002 });
        }

        /// <summary>A key by its place on the keyboard, which is what games look at.</summary>
        public static void Hold(ushort scan, bool extended, bool down) =>
            Send(new Input { type = 1, letter = scan, keyFlags = 0x0008 | (extended ? 1u : 0u) | (down ? 0u : 0x0002u) });

        public static bool Cursor(DesktopCapture.Monitor monitor, out float u, out float v)
        {
            IntPtr before = DesktopCapture.Aware();
            bool found = GetCursorPos(out Point point);
            DesktopCapture.Restore(before);
            u = (point.x - monitor.left) / (float)monitor.width;
            v = (point.y - monitor.top) / (float)monitor.height;
            return found && u >= 0f && u <= 1f && v >= 0f && v <= 1f;
        }

        private static void Send(Input input) => SendInput(1, new[] { input }, 40);
    }
}
