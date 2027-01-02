/*
 * ii's Stupid Menu  Modules/Classes/Hands/RawMice.cs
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
using UnityEngine;

namespace iiMenu.Modules.Classes.Hands
{
    /// <summary>
    /// Tells several mice apart, which Unity can't. Windows gives raw input of a kind of device to one window of a program only, so while this runs
    /// Unity's own registration is set aside and everything is passed on to it. Closing puts it back.
    /// </summary>
    public static unsafe class RawMice
    {
        public sealed class Pointer
        {
            public IntPtr device;
            public Vector2 moved;
            public float wheel;
            public bool left, right, middle, leftPressed;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Registration
        {
            public ushort page, usage;
            public uint flags;
            public IntPtr window;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Header
        {
            public uint type, size;
            public IntPtr device, source;
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct Report
        {
            [FieldOffset(0)] public ushort flags;
            [FieldOffset(4)] public ushort buttons;
            [FieldOffset(6)] public short wheel;
            [FieldOffset(12)] public int x;
            [FieldOffset(16)] public int y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Message
        {
            public IntPtr window;
            public uint id;
            public IntPtr wide, low;
            public uint time;
            public int x, y;
        }

        private const uint Input = 0x00FF, Background = 0x00000100, Remove = 0x00000001, Data = 0x10000003;
        private const int Largest = 256, MostPerFrame = 2048;
        private static readonly IntPtr MessagesOnly = new IntPtr(-3);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateWindowExW(uint extra, string kind, string name, uint style, int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr program, IntPtr data);
        [DllImport("user32.dll")]
        private static extern bool DestroyWindow(IntPtr window);
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterRawInputDevices(Registration* devices, uint count, uint size);
        [DllImport("user32.dll")]
        private static extern uint GetRegisteredRawInputDevices(Registration* devices, ref uint count, uint size);
        [DllImport("user32.dll")]
        private static extern uint GetRawInputData(IntPtr input, uint command, void* data, ref uint size, uint headerSize);
        [DllImport("user32.dll")]
        private static extern bool PeekMessageW(out Message message, IntPtr window, uint first, uint last, uint remove);
        [DllImport("user32.dll")]
        private static extern IntPtr DispatchMessageW(ref Message message);

        /// <summary>Gets every report after it was read. In the game that is Unity.</summary>
        public static Action<IntPtr, uint> Forward = ToUnity;

        private static readonly Dictionary<IntPtr, Pointer> pointers = new Dictionary<IntPtr, Pointer>();
        private static Registration before;
        private static IntPtr window;

        public static bool Opened => window != IntPtr.Zero;
        public static Dictionary<IntPtr, Pointer>.ValueCollection Pointers => pointers.Values;

        public static bool Open()
        {
            if (Opened)
                return true;
            pointers.Clear();
            before = Current();
            // A plain window of a kind Windows already has. It is never shown and only gets messages.
            window = CreateWindowExW(0, "STATIC", "iiMenu_Mice", 0, 0, 0, 0, 0, MessagesOnly, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            if (!Opened)
                return false;
            Registration own = new Registration { page = 1, usage = 2, flags = Background, window = window };
            if (RegisterRawInputDevices(&own, 1, (uint)sizeof(Registration)))
                return true;
            DestroyWindow(window);
            window = IntPtr.Zero;
            return false;
        }

        public static void Close()
        {
            if (!Opened)
                return;
            Registration old = before.usage == 2 ? before : new Registration { page = 1, usage = 2, flags = Remove };
            if (!RegisterRawInputDevices(&old, 1, (uint)sizeof(Registration)))
                Logs.LogError($"Could not give the mouse back to the game, error {Marshal.GetLastWin32Error()}");
            DestroyWindow(window);
            window = IntPtr.Zero;
            pointers.Clear();
        }

        /// <summary>Who gets the raw input of mice right now. Its usage is 0 when nobody does.</summary>
        private static Registration Current()
        {
            uint count = 0;
            GetRegisteredRawInputDevices(null, ref count, (uint)sizeof(Registration));
            if (count == 0 || count > 64)
                return default;
            Registration* all = stackalloc Registration[(int)count];
            uint found = GetRegisteredRawInputDevices(all, ref count, (uint)sizeof(Registration));
            for (uint i = 0; i < found && i < count; i++)
                if (all[i].page == 1 && all[i].usage == 2)
                    return all[i];
            return default;
        }

        /// <summary>Call it once a frame. What the mice did since the last time is in Pointers until then.</summary>
        public static void Poll()
        {
            foreach (Pointer pointer in pointers.Values)
            {
                pointer.moved = Vector2.zero;
                pointer.wheel = 0f;
                pointer.leftPressed = false;
            }
            if (!Opened)
                return;

            ulong* space = stackalloc ulong[Largest / 8];
            for (int i = 0; i < MostPerFrame && PeekMessageW(out Message message, window, Input, Input, 1); i++)
            {
                uint size = Largest;
                uint read = GetRawInputData(message.low, Data, space, ref size, (uint)sizeof(Header));
                if (read != uint.MaxValue && Take((byte*)space, read))
                    Forward?.Invoke((IntPtr)space, read);
                // Windows frees the report here
                DispatchMessageW(ref message);
            }
        }

        private static bool Take(byte* data, uint size)
        {
            if (size < sizeof(Header) + sizeof(Report))
                return false;
            Header* header = (Header*)data;
            if (header->type != 0)
                return false;
            Report* report = (Report*)(data + sizeof(Header));
            if (!pointers.TryGetValue(header->device, out Pointer pointer))
            {
                if (pointers.Count >= 16)
                    return true;
                pointers[header->device] = pointer = new Pointer { device = header->device };
            }

            // shortcut: tablets and remote desktops send places instead of movement and are left out, until somebody wants to play with one
            if ((report->flags & 1) == 0)
                pointer.moved += new Vector2(report->x, -report->y);
            ushort buttons = report->buttons;
            if ((buttons & 1) != 0)
                pointer.left = pointer.leftPressed = true;
            if ((buttons & 2) != 0)
                pointer.left = false;
            if ((buttons & 4) != 0)
                pointer.right = true;
            if ((buttons & 8) != 0)
                pointer.right = false;
            if ((buttons & 16) != 0)
                pointer.middle = true;
            if ((buttons & 32) != 0)
                pointer.middle = false;
            if ((buttons & 1024) != 0)
                pointer.wheel += report->wheel / 120f;
            return true;
        }

        private static void ToUnity(IntPtr data, uint size)
        {
            uint header = 0, rest = (uint)sizeof(Header);
            UnityEngine.Windows.Input.ForwardRawInput(&header, &rest, 1, (byte*)data, size);
        }
    }
}
