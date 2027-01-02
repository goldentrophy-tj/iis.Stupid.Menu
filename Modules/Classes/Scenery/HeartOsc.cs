/*
 * ii's Stupid Menu  Modules/Classes/Scenery/HeartOsc.cs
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
using System.Text;
using System.Threading;

namespace iiMenu.Modules.Classes.Scenery
{
    /// <summary>Hears the pulse that heart rate programs send to VRChat on this computer. It only listens, and only to this computer.</summary>
    public sealed class HeartOsc : IDisposable
    {
        private readonly Socket socket;
        private volatile bool stopped;
        private volatile int pulse;
        private int at;

        public HeartOsc(int port)
        {
            socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            try
            {
                // VRChat may already listen here
                socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                socket.Bind(new IPEndPoint(IPAddress.Loopback, port));
            }
            catch
            {
                socket.Dispose();
                throw;
            }
            new Thread(Listen) { IsBackground = true, Name = "iiMenu heart rate" }.Start();
        }

        /// <summary>Beats a minute, or 0 when nothing came in for a while.</summary>
        public int Pulse => pulse > 0 && unchecked(Environment.TickCount - Volatile.Read(ref at)) < 15000 ? pulse : 0;

        private void Listen()
        {
            byte[] buffer = new byte[4096];
            while (!stopped)
            {
                try
                {
                    int length = socket.Receive(buffer);
                    int heard = Read(buffer, 0, length);
                    if (heard == 0)
                        continue;
                    pulse = heard;
                    Volatile.Write(ref at, Environment.TickCount);
                }
                catch (SocketException)
                {
                    // A packet that was too long, or the socket is closing
                    if (!stopped)
                        Thread.Sleep(50);
                }
                catch (ObjectDisposedException)
                {
                    return;
                }
            }
        }

        /// <summary>The pulse in an OSC message or bundle, or 0 when it has none.</summary>
        internal static int Read(byte[] data, int from, int to, int depth = 0)
        {
            if (from < 0 || to > data.Length || to - from < 8)
                return 0;
            string address = Text(data, ref from, to);
            if (address == "#bundle")
            {
                int found = 0;
                for (from += 8; depth < 4 && from + 4 <= to;)
                {
                    int size = Int(data, from);
                    from += 4;
                    if (size <= 0 || size > to - from)
                        break;
                    int inside = Read(data, from, from + size, depth + 1);
                    found = inside > 0 ? inside : found;
                    from += size;
                }
                return found;
            }
            string types = Text(data, ref from, to);
            if (address == null || types == null || types.Length < 2 || types[0] != ',' || from + 4 > to)
                return 0;
            bool whole = types[1] == 'i';
            if (!whole && types[1] != 'f')
                return 0;
            return Pulse1(address, whole, whole ? Int(data, from) : BitConverter.ToSingle(BitConverter.GetBytes(Int(data, from)), 0));
        }

        private static int Pulse1(string address, bool whole, float value)
        {
            string name = Plain(address);
            switch (name)
            {
                case "hr":
                case "bpm":
                case "heartrate":
                case "heartrateint":
                case "heartrate3":
                case "heartratevalue":
                case "vrcoscheartratevalue":
                case "vrcoscheartrate":
                    break;
                case "heartrate2":
                case "heartratefloat01":
                    return whole ? 0 : Sane(value * 255f);
                case "heartratefloat":
                    return whole ? 0 : Sane((value + 1f) * 127.5f);
                default:
                    return 0;
            }
            // Without a whole number VRChat only knows -1 to 1
            return !whole && value >= -1f && value <= 1f ? Sane((value + 1f) * 127.5f) : Sane(value);
        }

        private static int Sane(float value) => value >= 30f && value <= 240f ? (int)Math.Round(value) : 0;

        private static string Plain(string address)
        {
            const string avatar = "/avatar/parameters/";
            StringBuilder plain = new StringBuilder();
            foreach (char c in address.StartsWith(avatar, StringComparison.OrdinalIgnoreCase) ? address.Substring(avatar.Length) : address)
                if (char.IsLetterOrDigit(c))
                    plain.Append(char.ToLowerInvariant(c));
            return plain.ToString();
        }

        private static string Text(byte[] data, ref int from, int to)
        {
            int end = from;
            while (end < to && data[end] != 0)
                end++;
            if (end >= to)
                return null;
            string text = Encoding.ASCII.GetString(data, from, end - from);
            from += (end - from) / 4 * 4 + 4;
            return text;
        }

        private static int Int(byte[] data, int at) => data[at] << 24 | data[at + 1] << 16 | data[at + 2] << 8 | data[at + 3];

        public void Dispose()
        {
            stopped = true;
            socket.Dispose();
        }
    }
}
