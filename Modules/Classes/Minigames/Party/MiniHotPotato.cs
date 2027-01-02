/*
 * ii's Stupid Menu  Modules/Classes/Minigames/Party/MiniHotPotato.cs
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

using System.IO;
using System.Linq;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minigames.Party
{
    public sealed class MiniHotPotato : PartyMode
    {
        private const float Break = 3f;
        private const byte NotePassed = MiniMatch.OwnNotes, NoteGot = MiniMatch.OwnNotes + 1, NoteBoom = MiniMatch.OwnNotes + 2;

        private static readonly Color32 hot = new Color32(255, 72, 48, 255), sand = new Color32(232, 196, 138, 255), brick = new Color32(196, 92, 70, 255), cream = new Color32(250, 236, 208, 255), leaf = new Color32(92, 160, 96, 255), navy = new Color32(52, 66, 104, 255), yellow = new Color32(250, 196, 70, 255);

        private static readonly MiniOption[] choices =
        {
            new MiniOption("Fuse", 1, "Short", "Normal", "Long"),
            new MiniOption("Passing back", 0, "After 3 sec", "Right away", "Never")
        };

        private int before;
        private float since, next;
        // Never sent, so nobody can look up when it goes off
        private float fuse;

        /// <summary>Who has the bomb, or 0.</summary>
        public int Holder { get; private set; }
        /// <summary>Goes up with every bomb that went off.</summary>
        public int Booms { get; private set; }
        /// <summary>Where the last one went off.</summary>
        public Vector3 BoomAt { get; private set; }

        public override string Name => "Hot Potato";
        public override string Rules => "Someone has a bomb and nobody knows when it goes off. Touch another player to pass it on. Last one left wins.";
        public override MiniOption[] Options => choices;
        public override int Least => 2;
        public override float Length => 900f;

        public override MiniArena Build(System.Random random, int players)
        {
            float wide = 13f + Mathf.Min(players, 20) * 0.35f;
            MiniArena arena = new MiniArena { reach = wide + 6f, height = 9f, floor = -6f, look = new Vector3(0f, 1f, 0f) };
            arena.Round(new Vector3(0f, -0.5f, 0f), wide * 2f, 1f, sand);
            arena.Round(new Vector3(0f, 0.02f, 0f), 6f, 0.04f, yellow, MiniShape.Round, true);
            arena.Round(new Vector3(0f, 0.03f, 0f), 5f, 0.05f, sand, MiniShape.Round, true);
            const int walls = 24;
            for (int i = 0; i < walls; i++)
            {
                float angle = (i + 0.5f) * Mathf.PI * 2f / walls, turn = angle * Mathf.Rad2Deg;
                Vector3 at = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * (wide - 0.1f);
                arena.Box(at + Vector3.up * 1.6f, new Vector3(wide * 0.272f, 3.2f, 0.4f), i % 2 == 0 ? brick : cream, turn);
                arena.Box(at + Vector3.up * 3.3f, new Vector3(wide * 0.276f, 0.2f, 0.6f), navy, turn);
            }

            const int things = 9;
            for (int i = 0; i < things; i++)
            {
                float angle = (i + (float)random.NextDouble() * 0.5f) * Mathf.PI * 2f / things, away = i % 3 == 0 ? 5.6f : wide * (0.6f + (float)random.NextDouble() * 0.12f);
                Vector3 at = new Vector3(Mathf.Sin(angle) * away, 0f, Mathf.Cos(angle) * away);
                float turn = random.Next(4) * 45f;
                switch (random.Next(4))
                {
                    case 0:
                        arena.Box(at + Vector3.up * 0.5f, new Vector3(2.4f, 1f, 1.3f), leaf, turn).Box(at + Vector3.up * 1.03f, new Vector3(2.5f, 0.08f, 1.4f), cream, turn);
                        break;
                    case 1:
                        arena.Box(at + Vector3.up * 1.1f, new Vector3(3f, 2.2f, 0.5f), navy, turn).Box(at + Vector3.up * 1.5f, new Vector3(3.06f, 0.3f, 0.56f), yellow, turn, true);
                        break;
                    case 2:
                        arena.Round(at + Vector3.up * 1.4f, 1f, 2.8f, brick).Round(at + Vector3.up * 2.9f, 1.4f, 0.25f, cream);
                        break;
                    default:
                        arena.Box(at + Vector3.up * 0.3f, new Vector3(2.8f, 0.6f, 2.8f), cream, turn).Box(at + Vector3.up * 0.75f, new Vector3(1.5f, 1.5f, 1.5f), brick, turn);
                        break;
                }
            }
            for (int i = 0; i < 12; i++)
            {
                float angle = i * Mathf.PI / 6f;
                arena.spots.Add(new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * (i % 2 == 0 ? wide - 2f : 3f));
            }
            arena.Ring(Mathf.Max(players, 6), 2.9f, 0f);
            return arena.Stand(new Vector3(0f, 4.6f, -wide - 2.6f), 10f, 4f);
        }

        #region Host
        public override void Begin()
        {
            Holder = before = Booms = 0;
            next = 1f;
        }

        private void Give(MiniPlayer player, bool fresh)
        {
            before = fresh ? 0 : Holder;
            Match.Note(fresh ? NoteGot : NotePassed, fresh ? player.actor : Holder, fresh ? 0 : player.actor);
            Holder = player.actor;
            since = Match.Clock;
            player.thinkAt = 0f;
            if (fresh)
                Light();
            Match.Changed();
        }

        private void Light()
        {
            float least = Option(0) == 0 ? 9f : Option(0) == 1 ? 16f : 30f;
            fuse = Match.Clock + least * (1f + (float)Match.Random.NextDouble() * 1.2f);
        }

        private void Drop(float pause)
        {
            Holder = before = 0;
            next = Match.Clock + pause;
            Match.Changed();
        }

        public override void Gone(MiniPlayer player)
        {
            base.Gone(player);
            if (player.actor == Holder)
                Drop(Break);
        }

        // The old host was the only one who knew how long this fuse was
        public override void TakeOver() => Light();

        public override void Tick(float delta)
        {
            if (Match.CountPlaying < 2)
            {
                Match.EndRound(In.ToArray());
                return;
            }
            MiniPlayer holder = Match.Find(Holder);
            foreach (MiniPlayer bot in Match.Roster)
                if (bot.Bot && bot.In)
                    Run(bot, holder, delta);

            if (holder == null || !holder.In)
            {
                if (Holder != 0)
                    Drop(Break);
                else if (Match.Clock >= next)
                    Give(Pick(In.ToArray()), true);
                return;
            }
            if (Match.Clock >= fuse)
            {
                Booms++;
                BoomAt = holder.placed ? holder.body.head : holder.place;
                Match.Note(NoteBoom, holder.actor);
                Match.Out(holder);
                Drop(Break);
                Match.LastOne();
                return;
            }
            if (!holder.placed || Match.Clock < since + 0.5f)
                return;
            MiniPlayer touched = null;
            float near = 1f;
            foreach (MiniPlayer other in Match.Roster)
            {
                if (other == holder || !other.In || !other.placed || other.actor == before && (Option(1) == 2 && Match.CountIn > 2 || Option(1) == 0 && Match.Clock < since + 3f))
                    continue;
                float away = Away(holder, other);
                if (away >= near)
                    continue;
                near = away;
                touched = other;
            }
            if (touched != null)
                Give(touched, false);
        }

        /// <summary>Below 1 is a touch. Fast hands get some more reach, since the host sees everyone a moment late.</summary>
        private static float Away(MiniPlayer from, MiniPlayer to)
        {
            float size = Mathf.Max(from.body.scale, to.body.scale, 0.2f), reach = 0.4f * size + Mathf.Min((from.velocity - to.velocity).magnitude * 0.06f, 0.3f);
            Vector3 chest = to.body.head + Vector3.down * (0.3f * to.body.scale);
            float Hand(Vector3 hand) => Mathf.Min((hand - to.body.head).magnitude, (hand - chest).magnitude, (hand - to.body.left).magnitude + 0.15f * size, (hand - to.body.right).magnitude + 0.15f * size);
            return Mathf.Min(Hand(from.body.left), Hand(from.body.right)) / reach;
        }

        private void Run(MiniPlayer bot, MiniPlayer holder, float delta)
        {
            Vector3 head = bot.body.head;
            if (bot == holder)
            {
                MiniPlayer target = null;
                float near = 999f;
                foreach (MiniPlayer other in Match.Roster)
                    if (other != bot && other.In && other.placed && other.actor != before && (other.body.head - head).magnitude is float away && away < near)
                        (target, near) = (other, away);
                Match.Walk(bot, target == null ? Vector3.zero : target.body.head, 4.5f, delta);
                return;
            }
            bool close = holder != null && (holder.body.head - head).magnitude < 7f;
            if (Match.Clock > bot.thinkAt || (new Vector2(bot.goal.x, bot.goal.z) - new Vector2(head.x, head.z)).magnitude < 0.7f)
            {
                bot.thinkAt = Match.Clock + (close ? 0.8f : 3f);
                bot.goal = Pick(Arena.spots);
                if (close)
                    foreach (Vector3 spot in Arena.spots)
                        if ((spot - holder.body.head).magnitude - (spot - head).magnitude * 0.6f > (bot.goal - holder.body.head).magnitude - (bot.goal - head).magnitude * 0.6f)
                            bot.goal = spot;
            }
            if (!Match.Walk(bot, bot.goal, close ? 4.1f : 2.2f, delta))
                bot.thinkAt = 0f;
        }

        public override void TimeUp() => Match.EndRound(In.ToArray());
        #endregion

        public override void Write(BinaryWriter writer)
        {
            writer.Write((ushort)Holder);
            writer.Write((ushort)before);
            writer.Write(since);
            writer.Write(next);
            writer.Write((byte)Booms);
            MiniMatch.WritePoint(writer, BoomAt);
        }

        public override void Read(BinaryReader reader)
        {
            int sentHolder = reader.ReadUInt16(), sentBefore = reader.ReadUInt16();
            float sentSince = reader.ReadSingle(), sentNext = reader.ReadSingle();
            MiniMatch.Check(sentSince >= 0f && sentSince < 36000f && sentNext >= 0f && sentNext < 36000f && (sentHolder == 0 || Match.Find(sentHolder) != null));
            int booms = reader.ReadByte();
            Vector3 at = MiniMatch.ReadPoint(reader);
            (Holder, before, since, next, Booms, BoomAt) = (sentHolder, sentBefore, sentSince, sentNext, booms, at);
        }

        #region Looks
        public override bool Mark(MiniPlayer player, out Color32 color)
        {
            color = hot;
            return player.actor == Holder && Holder != 0;
        }

        public override string Status(MiniPlayer me) => Holder == 0 ? "The next bomb is coming" : me == null || !me.In ? "Who will be next?" : me.actor == Holder ? "You have the bomb, touch someone" : "Stay away from the bomb";
        public override string Shout(MiniPlayer me) => me != null && me.In && me.actor == Holder && Match.Clock < since + 1.2f ? "You have the bomb" : null;
        public override string Note(byte code, string a, string b, int number) => code == NotePassed ? $"{a} passed the bomb to {b}" : code == NoteGot ? $"{a} got a new bomb" : code == NoteBoom ? $"{a} did not pass it on in time" : null;
        public override string NoteSound(byte code) => code == NotePassed ? "click" : code == NoteGot ? "beep" : null;
        public override string Points(MiniPlayer player) => player.alive ? "Still in" : "Out";
        #endregion
    }
}
