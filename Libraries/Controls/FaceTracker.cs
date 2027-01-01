/*
 * ii's Stupid Menu  Libraries/Controls/FaceTracker.cs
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
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace iiMenu.Libraries.Controls
{
    /// <summary>Reads your real face from Virtual Desktop, or from Steam Link when Virtual Desktop has none.</summary>
    public static class FaceTracker
    {
        // Both apps use the names and order of the XR_FB_face_tracking2 expressions.
        private const int EyesClosedL = 12, EyesClosedR = 13, JawDrop = 24, LipsToward = 50;
        private const int WeightsOffset = 4, StateSize = 292;
        private const int SteamLinkPort = 9015;
        private static readonly byte[] Bundle = Encoding.ASCII.GetBytes("#bundle"), FloatType = Encoding.ASCII.GetBytes(",f"), SteamLinkAddress = Encoding.ASCII.GetBytes("/sl/xrfb/facew/");
        private static readonly byte[][] SteamLinkSlots = { Encoding.ASCII.GetBytes("JawDrop"), Encoding.ASCII.GetBytes("LipsToward"), Encoding.ASCII.GetBytes("EyesClosedL"), Encoding.ASCII.GetBytes("EyesClosedR") };
        private const float RetryTime = 2f, SteamLinkTimeout = 1f;
        private const uint FileMapRead = 4;

        private static IntPtr mapping, view;
        private static Socket socket;
        private static readonly byte[] packet = new byte[65536];
        private static readonly float[] steamLink = new float[4];
        private static float nextTry, steamLinkAt = float.NegativeInfinity;

        /// <summary>How far your mouth is open and how closed your eyes are, from 0 to 1.</summary>
        public static bool Read(out float mouth, out float eyes)
        {
            mouth = eyes = 0f;
            if (Time.unscaledTime > nextTry)
            {
                nextTry = Time.unscaledTime + RetryTime;
                if (view == IntPtr.Zero)
                    OpenVirtualDesktop();
                if (socket == null)
                    OpenSteamLink();
            }

            if (view != IntPtr.Zero && (Marshal.ReadByte(view) & 1) != 0)
            {
                mouth = Mouth(Weight(JawDrop), Weight(LipsToward));
                if (Marshal.ReadByte(view, 1) != 0)
                    eyes = (Weight(EyesClosedL) + Weight(EyesClosedR)) / 2f;
                return true;
            }

            ReceiveSteamLink();
            if (Time.unscaledTime > steamLinkAt + SteamLinkTimeout) return false;
            mouth = Mouth(steamLink[0], steamLink[1]);
            eyes = (steamLink[2] + steamLink[3]) / 2f;
            return true;
        }

        public static void Close()
        {
            if (view != IntPtr.Zero)
                UnmapViewOfFile(view);
            if (mapping != IntPtr.Zero)
                CloseHandle(mapping);
            view = mapping = IntPtr.Zero;
            socket?.Close();
            socket = null;
            nextTry = 0f;
        }

        // Your jaw can be down with your lips still together.
        private static float Mouth(float jaw, float lips) => Mathf.Clamp01(jaw - lips);

        private static float Weight(int expression) =>
            BitConverter.Int32BitsToSingle(Marshal.ReadInt32(view, WeightsOffset + expression * 4));

        private static void OpenVirtualDesktop()
        {
            mapping = OpenFileMapping(FileMapRead, false, "VirtualDesktop.BodyState");
            if (mapping == IntPtr.Zero) return;
            view = MapViewOfFile(mapping, FileMapRead, 0, 0, (UIntPtr)StateSize);
            if (view != IntPtr.Zero) return;
            CloseHandle(mapping);
            mapping = IntPtr.Zero;
        }

        private static void OpenSteamLink()
        {
            Socket opened = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { Blocking = false };
            try
            {
                opened.Bind(new IPEndPoint(IPAddress.Loopback, SteamLinkPort));
                socket = opened;
            }
            catch (SocketException)
            {
                opened.Close();
            }
        }

        private static void ReceiveSteamLink()
        {
            try
            {
                while (socket != null && socket.Available > 0)
                    ReadOsc(packet, 0, socket.Receive(packet));
            }
            catch (SocketException) { }
        }

        private static void ReadOsc(byte[] data, int start, int end)
        {
            int at = start;
            int length = SkipText(data, ref at, end);
            if (length == Bundle.Length && Matches(data, start, Bundle))
            {
                at += 8;
                while (at + 4 <= end)
                {
                    int size = ReadInt(data, at);
                    at += 4;
                    if (size <= 0 || size > end - at) return;
                    ReadOsc(data, at, at + size);
                    at += size;
                }
                return;
            }

            int name = length - SteamLinkAddress.Length;
            if (name < 0 || !Matches(data, start, SteamLinkAddress)) return;
            int types = at;
            if (SkipText(data, ref at, end) < FloatType.Length || !Matches(data, types, FloatType) || at + 4 > end) return;

            int slot = -1;
            for (int i = 0; i < SteamLinkSlots.Length; i++)
                if (name == SteamLinkSlots[i].Length && Matches(data, start + SteamLinkAddress.Length, SteamLinkSlots[i]))
                    slot = i;
            if (slot == -1) return;
            steamLink[slot] = BitConverter.Int32BitsToSingle(ReadInt(data, at));
            steamLinkAt = Time.unscaledTime;
        }

        // Text ends in a zero and is padded to a multiple of 4 bytes.
        private static int SkipText(byte[] data, ref int at, int end)
        {
            int stop = at < end ? Array.IndexOf(data, (byte)0, at, end - at) : -1;
            if (stop == -1) return -1;
            int length = stop - at;
            at += length / 4 * 4 + 4;
            return length;
        }

        private static bool Matches(byte[] data, int at, byte[] text)
        {
            for (int i = 0; i < text.Length; i++)
                if (data[at + i] != text[i])
                    return false;
            return true;
        }

        private static int ReadInt(byte[] data, int at) =>
            data[at] << 24 | data[at + 1] << 16 | data[at + 2] << 8 | data[at + 3];

        [DllImport("kernel32", CharSet = CharSet.Unicode, EntryPoint = "OpenFileMappingW")]
        private static extern IntPtr OpenFileMapping(uint access, bool inherit, string name);

        [DllImport("kernel32")]
        private static extern IntPtr MapViewOfFile(IntPtr mapping, uint access, uint offsetHigh, uint offsetLow, UIntPtr size);

        [DllImport("kernel32")]
        private static extern bool UnmapViewOfFile(IntPtr address);

        [DllImport("kernel32")]
        private static extern bool CloseHandle(IntPtr handle);
    }
}
