/*
 * ii's Stupid Menu  Modules/Classes/Minigames/MiniMatch.Own.cs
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
using System.IO;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minigames
{
    // What a mode sends by itself. Every mode checks what it gets, and a packet for another mode is dropped.
    public sealed partial class MiniMatch
    {
        private byte[] Own(Kind kind, Action<BinaryWriter> write)
        {
            using (MemoryStream stream = new MemoryStream())
            using (BinaryWriter writer = new BinaryWriter(stream))
            {
                writer.Write((byte)kind);
                writer.Write((byte)ModeIndex);
                write(writer);
                return stream.ToArray();
            }
        }

        /// <summary>From the host to one player. Nobody else gets it, so secrets belong in here and never in Write.</summary>
        public void Tell(MiniPlayer player, Action<BinaryWriter> write)
        {
            if (!Hosting || player.Bot)
                return;
            byte[] packet = Own(Kind.Own, write);
            if (player.actor != world.Me)
                world.Send(player.actor, true, packet);
            else
                using (BinaryReader reader = new BinaryReader(new MemoryStream(packet, 2, packet.Length - 2)))
                    Mode.Told(reader);
        }

        /// <summary>From you to the host.</summary>
        public void Ask(Action<BinaryWriter> write)
        {
            MiniPlayer me = Mine;
            if (me == null)
                return;
            byte[] packet = Own(Kind.Own, write);
            if (!Hosting)
                world.Send(Host, true, packet);
            else
                using (BinaryReader reader = new BinaryReader(new MemoryStream(packet, 2, packet.Length - 2)))
                    Mode.Asked(me, reader);
        }

        /// <summary>From you to everyone else in the round.</summary>
        public void Share(Action<BinaryWriter> write)
        {
            byte[] packet = Own(Kind.Shared, write);
            foreach (MiniPlayer player in Roster)
                if (player.playing && !player.Bot && player.actor != world.Me)
                    world.Send(player.actor, true, packet);
        }

        private void GotOwn(Kind kind, int sender, MiniPlayer from, BinaryReader reader)
        {
            if (reader.ReadByte() != ModeIndex || !Joined || Phase == MiniPhase.Lobby)
                return;
            if (kind == Kind.Shared)
            {
                if (from?.playing == true)
                    Mode.Shared(from, reader);
            }
            else if (!Hosting && sender == Host)
                Mode.Told(reader);
            else if (Hosting && from?.playing == true)
                Mode.Asked(from, reader);
        }

        /// <summary>The ground near a point. On the map only the game knows where that is, so there it is guessed from the head.</summary>
        public Vector3 Floor(MiniPlayer player)
        {
            Vector3 head = player.body.head;
            return !OnMap && Arena.Ground(head, out float ground) ? new Vector3(head.x, ground, head.z) : head + Vector3.down * (BotHeight * Mathf.Max(player.body.scale, 0.1f));
        }

        /// <summary>Whether someone has a hand or the head close to the head or body of someone else.</summary>
        public bool Touches(MiniPlayer from, MiniPlayer target, float reach = 0.55f)
        {
            if (!from.placed || !target.placed)
                return false;
            Vector3 head = target.body.head, body = head + Vector3.down * 0.25f * target.body.scale;
            // They see each other a bit late, so someone who runs is touched from further away
            reach += Mathf.Min(target.velocity.magnitude * 0.12f, 0.4f);
            return Near(from.body.head, from.Bot ? 0.15f : 0f) || Near(from.body.left) || Near(from.body.right);

            bool Near(Vector3 point, float more = 0f)
            {
                Vector3 at = (point - head).sqrMagnitude < (point - body).sqrMagnitude ? head : body;
                return (point - at).magnitude < reach + more && (OnMap || Arena.Clear(point, at) || Arena.Clear(from.body.head, at));
            }
        }

        public MiniPlayer[] Where(Predicate<MiniPlayer> which) => Roster.FindAll(which).ToArray();
    }

    public enum MiniThing : byte { Flag, Part, Gun, Grave }

    /// <summary>Something that lies around or is carried, and is only there to look at.</summary>
    public struct MiniProp
    {
        public MiniThing kind;
        public Vector3 at;
        public Color32 color;
        public bool shown;
        /// <summary>The player who has it on the back, or 0.</summary>
        public int carrier;
    }
}