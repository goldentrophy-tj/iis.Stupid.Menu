/*
 * ii's Stupid Menu  Modules/Classes/Minigames/Party/MiniMatch.Party.cs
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

using iiMenu.Modules.Classes.Minigames.Party;
using System;
using System.IO;

namespace iiMenu.Modules.Classes.Minigames
{
    public sealed partial class MiniMatch
    {
        private const byte PartyTell = 40, PartyAct = 41;

        /// <summary>The host tells one player something, or everyone in the room with the mod when target is 0.</summary>
        public void Tell(int target, Action<BinaryWriter> write)
        {
            if (!Hosting)
                return;
            byte[] packet = PartyPacket(PartyTell, write);
            if (target == world.Me)
                Receive(target, packet);
            else
                world.Send(target, true, packet);
        }

        /// <summary>You do something in this round, and the host decides what comes of it.</summary>
        public void Act(Action<BinaryWriter> write)
        {
            if (Mine?.playing != true || Phase != MiniPhase.Playing)
                return;
            byte[] packet = PartyPacket(PartyAct, write);
            if (Hosting)
                Receive(world.Me, packet);
            else
                world.Send(Host, true, packet);
        }

        private byte[] PartyPacket(byte kind, Action<BinaryWriter> write)
        {
            using (MemoryStream stream = new MemoryStream())
            using (BinaryWriter writer = new BinaryWriter(stream))
            {
                writer.Write(kind);
                writer.Write((byte)ModeIndex);
                writer.Write((byte)Round);
                write(writer);
                return stream.ToArray();
            }
        }

        private bool GotParty(int sender, byte kind, BinaryReader reader)
        {
            if (kind != PartyTell && kind != PartyAct)
                return false;
            // Left over from another round, or for a game this one is not
            if (reader.ReadByte() != ModeIndex || reader.ReadByte() != Round || !(Mode is PartyMode mode))
                return true;
            if (kind == PartyTell)
            {
                if (sender == Host && Joined && Phase != MiniPhase.Lobby)
                    mode.Told(reader);
            }
            else if (Hosting && Phase == MiniPhase.Playing && Find(sender) is MiniPlayer from && from.playing)
                mode.Acted(from, reader);
            return true;
        }
    }
}
