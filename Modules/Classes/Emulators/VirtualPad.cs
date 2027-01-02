/*
 * ii's Stupid Menu  Modules/Classes/Emulators/VirtualPad.cs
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
using System.Runtime.InteropServices;

namespace iiMenu.Modules.Classes.Emulators
{
    /// <summary>Everything an Xbox 360 controller can do. Sticks and triggers go to 1.</summary>
    public struct PadState
    {
        public const ushort Up = 1, Down = 2, Left = 4, Right = 8, Start = 16, Back = 32, LeftStick = 64, RightStick = 128, LeftBumper = 256, RightBumper = 512, A = 4096, B = 8192, X = 16384, Y = 32768;

        public ushort buttons;
        public float leftTrigger, rightTrigger, leftX, leftY, rightX, rightY;
    }

    /// <summary>
    /// What your VR controllers do on the pad. VR controllers have no D-pad, Start or Select, so those are on the sticks: a click of the left one is
    /// Select and of the right one Start, held in the left stick is the D-pad and with the right one the triggers are L3 and R3. Holding both lets go.
    /// </summary>
    public sealed class PadRules
    {
        public struct Hands
        {
            public bool a, b, x, y, leftGrip, rightGrip, leftClick, rightClick;
            public float leftTrigger, rightTrigger, leftX, leftY, rightX, rightY;
        }

        public const float LetGoTime = 0.7f;
        private const float TapTime = 0.1f, StickPress = 0.4f;
        private bool wasLeft, wasRight, usedLeft, usedRight, both;
        private float bothFor, backFor, startFor;

        /// <summary>True once you let go of the controller. Without sticks the left stick is always the D-pad.</summary>
        public bool Step(Hands hands, bool sticks, float time, out PadState pad)
        {
            pad = new PadState { leftTrigger = hands.leftTrigger, rightTrigger = hands.rightTrigger, leftX = hands.leftX, leftY = hands.leftY, rightX = hands.rightX, rightY = hands.rightY };
            void Press(bool down, ushort button, ref PadState on) => on.buttons |= down ? button : (ushort)0;

            both |= hands.leftClick && hands.rightClick;
            bothFor = hands.leftClick && hands.rightClick ? bothFor + time : 0f;
            if (!sticks || hands.leftClick && !both)
            {
                Press(hands.leftY > StickPress, PadState.Up, ref pad);
                Press(hands.leftY < -StickPress, PadState.Down, ref pad);
                Press(hands.leftX < -StickPress, PadState.Left, ref pad);
                Press(hands.leftX > StickPress, PadState.Right, ref pad);
                usedLeft |= sticks && hands.leftClick && pad.buttons != 0;
                pad.leftX = pad.leftY = 0f;
            }
            if (hands.rightClick && !both)
            {
                Press(hands.leftTrigger > 0.5f, PadState.LeftStick, ref pad);
                Press(hands.rightTrigger > 0.5f, PadState.RightStick, ref pad);
                usedRight |= hands.leftTrigger > 0.5f || hands.rightTrigger > 0.5f;
                pad.leftTrigger = pad.rightTrigger = 0f;
            }

            backFor = wasLeft && !hands.leftClick && !usedLeft && !both ? TapTime : backFor - time;
            startFor = wasRight && !hands.rightClick && !usedRight && !both ? TapTime : startFor - time;
            (wasLeft, wasRight) = (hands.leftClick, hands.rightClick);
            usedLeft &= hands.leftClick;
            usedRight &= hands.rightClick;
            both &= hands.leftClick || hands.rightClick;

            Press(backFor > 0f, PadState.Back, ref pad);
            Press(startFor > 0f, PadState.Start, ref pad);
            Press(hands.a, PadState.A, ref pad);
            Press(hands.b, PadState.B, ref pad);
            Press(hands.x, PadState.X, ref pad);
            Press(hands.y, PadState.Y, ref pad);
            Press(hands.leftGrip, PadState.LeftBumper, ref pad);
            Press(hands.rightGrip, PadState.RightBumper, ref pad);
            return bothFor >= LetGoTime;
        }
    }

    /// <summary>
    /// A real controller for Windows, made by the ViGEmBus driver if it is installed. Without it the buttons press keys,
    /// which only reach the emulator while its window is in front.
    /// </summary>
    public sealed class VirtualPad : IDisposable
    {
        private static readonly IntPtr nothing = new IntPtr(-1);
        private IntPtr bus = nothing;
        private uint serial;
        private PadState last;

        // The keys RetroArch has from the start
        private static readonly (ushort button, ushort scan, bool extended)[] keys =
        {
            (PadState.Up, 0x48, true), (PadState.Down, 0x50, true), (PadState.Left, 0x4B, true), (PadState.Right, 0x4D, true), (PadState.Start, 0x1C, false), (PadState.Back, 0x36, false),
            (PadState.A, 0x2C, false), (PadState.B, 0x2D, false), (PadState.X, 0x1E, false), (PadState.Y, 0x1F, false), (PadState.LeftBumper, 0x10, false), (PadState.RightBumper, 0x11, false)
        };
        private ushort heldKeys;

        public bool Real => bus != nothing;

        public VirtualPad()
        {
            try { Plug(); }
            catch (Exception exception) when (exception is DllNotFoundException || exception is EntryPointNotFoundException) { Unplug(); }
        }

        private void Plug()
        {
            Guid kind = new Guid("96E42B22-F5E9-42F8-B043-ED0F932F014F");
            IntPtr list = SetupDiGetClassDevs(ref kind, IntPtr.Zero, IntPtr.Zero, 0x12);
            if (list == nothing)
                return;
            IntPtr detail = Marshal.AllocHGlobal(1024);
            try
            {
                Interface device = new Interface { size = Marshal.SizeOf<Interface>() };
                for (uint i = 0; bus == nothing && SetupDiEnumDeviceInterfaces(list, IntPtr.Zero, ref kind, i, ref device); i++)
                {
                    Marshal.WriteInt32(detail, IntPtr.Size == 8 ? 8 : 6);
                    if (!SetupDiGetDeviceInterfaceDetail(list, ref device, detail, 1024, out _, IntPtr.Zero))
                        continue;
                    bus = CreateFile(Marshal.PtrToStringUni(IntPtr.Add(detail, 4)), 0xC0000000, 3, IntPtr.Zero, 3, 0x80, IntPtr.Zero);
                    if (bus != nothing && !Tell(0x2AA00C, 8, 1))
                        Unplug();
                }
            }
            finally
            {
                Marshal.FreeHGlobal(detail);
                SetupDiDestroyDeviceInfoList(list);
            }
            if (bus == nothing)
                return;
            // An Xbox 360 controller with a wire, on the first free number
            for (uint number = 1; number <= 64; number++)
                if (Tell(0x2AA004, 16, number, 0, 0x028E045E))
                {
                    serial = number;
                    return;
                }
            Unplug();
        }

        private bool Tell(uint code, params uint[] words) => DeviceIoControl(bus, code, words, words.Length * 4, IntPtr.Zero, 0, out _, IntPtr.Zero);

        private static uint Pair(float low, float high)
        {
            uint Whole(float value) => (ushort)(short)Math.Round(Math.Max(-1f, Math.Min(value, 1f)) * 32767f);
            return Whole(low) | Whole(high) << 16;
        }

        /// <summary>Window is where the keys go if there is no driver.</summary>
        public void Send(PadState pad, IntPtr window)
        {
            if (Real)
            {
                uint Part(float value) => (uint)Math.Round(Math.Max(0f, Math.Min(value, 1f)) * 255f);
                if (!pad.Equals(last))
                    Tell(0x2AA808, 20, serial, pad.buttons | Part(pad.leftTrigger) << 16 | Part(pad.rightTrigger) << 24, Pair(pad.leftX, pad.leftY), Pair(pad.rightX, pad.rightY));
                last = pad;
                return;
            }

            const float far = 0.4f;
            int wanted = pad.buttons | (pad.leftY > far ? PadState.Up : 0) | (pad.leftY < -far ? PadState.Down : 0) | (pad.leftX < -far ? PadState.Left : 0) | (pad.leftX > far ? PadState.Right : 0);
            bool front = EmulatorProgram.InFront(window);
            foreach ((ushort button, ushort scan, bool extended) in keys)
            {
                bool down = front && (wanted & button) != 0;
                if (down == ((heldKeys & button) != 0))
                    continue;
                DesktopInput.Hold(scan, extended, down);
                heldKeys ^= button;
            }
        }

        private void Unplug()
        {
            if (bus != nothing)
                CloseHandle(bus);
            bus = nothing;
        }

        public void Dispose()
        {
            Send(default, IntPtr.Zero);
            if (Real)
                Tell(0x2AA008, 8, serial);
            Unplug();
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Interface
        {
            public int size;
            public Guid kind;
            public int flags;
            public IntPtr reserved;
        }

        [DllImport("setupapi.dll", EntryPoint = "SetupDiGetClassDevsW")] private static extern IntPtr SetupDiGetClassDevs(ref Guid kind, IntPtr name, IntPtr window, uint flags);
        [DllImport("setupapi.dll")] private static extern bool SetupDiEnumDeviceInterfaces(IntPtr list, IntPtr device, ref Guid kind, uint index, ref Interface found);
        [DllImport("setupapi.dll", EntryPoint = "SetupDiGetDeviceInterfaceDetailW")] private static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr list, ref Interface device, IntPtr detail, int size, out int needed, IntPtr info);
        [DllImport("setupapi.dll")] private static extern bool SetupDiDestroyDeviceInfoList(IntPtr list);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "CreateFileW")] private static extern IntPtr CreateFile(string path, uint access, uint share, IntPtr security, uint how, uint flags, IntPtr template);
        [DllImport("kernel32.dll")] private static extern bool DeviceIoControl(IntPtr device, uint code, uint[] input, int inputSize, IntPtr output, int outputSize, out int written, IntPtr overlapped);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
    }
}
