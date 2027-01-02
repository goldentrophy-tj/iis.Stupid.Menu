/*
 * ii's Stupid Menu  Modules/Classes/Minigames/Modes/MiniSimonSays.cs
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

using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minigames.Modes
{
    public sealed class MiniSimonSays : MiniMode
    {
        private const int BothUp = 0, LeftUp = 1, RightUp = 2, HandsDown = 3, TouchHead = 4, Together = 5, Crouch = 6, Still = 7, Jump = 8, LookUp = 9, LookDown = 10, LookLeft = 11, LookRight = 12, Turn = 13, Fields = 14;
        private const byte TooSlow = MiniMatch.OwnNotes, Fooled = MiniMatch.OwnNotes + 1;
        private const float Late = 0.35f;
        private const int Lamps = 12;

        private static readonly string[] plain =
        {
            "Raise both hands", "Raise only your left hand", "Raise only your right hand", "Put your hands down", "Touch your head", "Put your hands together", "Crouch low", "Stand still", "Jump",
            "Look up", "Look down", "Look left", "Look right", "Turn around", "Stand on blue", "Stand on red", "Stand on yellow", "Stand on green"
        };
        private static readonly string[] simon = System.Array.ConvertAll(plain, text => "Simon says: " + char.ToLower(text[0]) + text.Substring(1));
        private static readonly Color32[] fields = { new Color32(44, 104, 206, 255), new Color32(204, 52, 58, 255), new Color32(222, 176, 40, 255), new Color32(50, 158, 84, 255) };
        private static readonly Color32[] lit = { new Color32(112, 176, 255, 255), new Color32(255, 118, 118, 255), new Color32(255, 232, 110, 255), new Color32(122, 240, 152, 255) };

        public override string Name => "Simon Says";
        public override string Rules => "Do it only when Simon says so. A wrong move or being too slow costs a life, and the last one left wins.";
        private static readonly MiniOption[] options =
        {
            new MiniOption("Lives", 0, "1", "3"),
            new MiniOption("Orders", 0, "All", "No hands"),
            new MiniOption("Speed", 1, "Slow", "Normal", "Fast")
        };
        public override MiniOption[] Options => options;
        public override float Length => 900f;

        private int count, order;
        private bool said;
        private float startAt, length;

        // Only the host uses these. On a player own is lives, 1 done or 2 wrong, held it before or when a bot acts, and how long it is held or if a bot acts
        private readonly Dictionary<int, MiniBody> stood = new Dictionary<int, MiniBody>();
        private bool looked;
        private int tricks;

        private bool Asking => Match.Phase == MiniPhase.Playing && Match.Clock >= startAt && Match.Clock < startAt + length;

        public override MiniArena Build(System.Random random, int players)
        {
            MiniArena arena = new MiniArena { floor = -6f, reach = 21f, height = 11f, look = new Vector3(0f, 3f, 12.5f) };
            Color32 stage = new Color32(56, 38, 92, 255), dark = new Color32(36, 25, 62, 255), gold = new Color32(232, 184, 74, 255), warm = new Color32(255, 226, 150, 255), curtain = new Color32(150, 30, 52, 255), fold = new Color32(118, 22, 42, 255), steel = new Color32(84, 88, 106, 255);
            arena.Box(new Vector3(0f, -0.5f, 0f), new Vector3(21f, 1f, 21f), stage).Box(new Vector3(0f, -0.5f, 12.6f), new Vector3(30f, 1f, 4.2f), dark);
            Vector2[] sides = { new Vector2(-1f, 1f), new Vector2(1f, 1f), new Vector2(-1f, -1f), new Vector2(1f, -1f) };
            for (int i = 0; i < 4; i++)
            {
                Vector3 middle = new Vector3(sides[i].x * 4.2f, 0f, sides[i].y * 4.2f);
                arena.Box(middle + Vector3.down * 0.09f, new Vector3(6.6f, 0.22f, 6.6f), gold);
                arena.Tile(middle + Vector3.down * 0.06f, new Vector3(6.2f, 0.2f, 6.2f), fields[i]);
            }
            arena.Round(new Vector3(0f, -0.09f, 0f), 1.6f, 0.22f, gold).Round(new Vector3(0f, -0.06f, 0f), 1.2f, 0.2f, dark);

            // Seats with a crowd on three sides
            Color32[] crowd = { new Color32(232, 120, 62, 255), new Color32(72, 176, 196, 255), new Color32(196, 92, 184, 255), new Color32(146, 196, 84, 255), new Color32(226, 214, 196, 255) };
            for (int row = 0; row < 3; row++)
            {
                float away = 11.2f + row * 1.4f, top = 0.7f + row * 0.7f;
                Color32 seat = row % 2 == 0 ? new Color32(78, 54, 122, 255) : new Color32(92, 64, 140, 255);
                arena.Box(new Vector3(-away, top * 0.5f - 0.5f, 0f), new Vector3(1.4f, top + 1f, 21f), seat);
                arena.Box(new Vector3(away, top * 0.5f - 0.5f, 0f), new Vector3(1.4f, top + 1f, 21f), seat);
                arena.Box(new Vector3(0f, top * 0.5f - 0.5f, -away), new Vector3(29.4f, top + 1f, 1.4f), seat);
                for (int i = 0; i < 24; i++)
                {
                    if (random.NextDouble() < 0.3)
                        continue;
                    float along = (i % 8 - 3.5f) * 2.4f + (float)random.NextDouble() * 0.8f;
                    Vector3 at = i < 8 ? new Vector3(-away, top, along) : i < 16 ? new Vector3(away, top, along) : new Vector3(along, top, -away);
                    Color32 shirt = crowd[random.Next(crowd.Length)];
                    arena.Round(at + Vector3.up * 0.25f, 0.5f, 0.5f, shirt, ghost: true).Round(at + Vector3.up * 0.66f, 0.32f, 0.32f, new Color32(74, 56, 50, 255), ghost: true);
                }
            }
            arena.Box(new Vector3(-15.1f, 1.5f, 0f), new Vector3(0.4f, 5f, 29.8f), dark).Box(new Vector3(15.1f, 1.5f, 0f), new Vector3(0.4f, 5f, 29.8f), dark).Box(new Vector3(0f, 1f, -14.9f), new Vector3(29.8f, 4f, 0.4f), dark);
            arena.Box(new Vector3(-15.1f, 4.05f, 0f), new Vector3(0.6f, 0.2f, 29.8f), gold).Box(new Vector3(15.1f, 4.05f, 0f), new Vector3(0.6f, 0.2f, 29.8f), gold);

            // The curtain, and Simon in front of it
            arena.Box(new Vector3(0f, 3f, 14.6f), new Vector3(30f, 8f, 0.6f), fold).Box(new Vector3(0f, 7.3f, 14.2f), new Vector3(30f, 0.9f, 1f), gold);
            for (int i = 0; i < 14; i++)
                arena.Box(new Vector3(-13.65f + i * 2.1f, 3f, 14.2f), new Vector3(1f, 7.8f, 0.4f), curtain);
            Color32 fur = new Color32(66, 48, 44, 255), skin = new Color32(198, 156, 124, 255), white = new Color32(250, 250, 244, 255), ink = new Color32(22, 20, 26, 255);
            arena.Box(new Vector3(0f, 0.3f, 12.3f), new Vector3(9f, 0.6f, 3.4f), gold).Box(new Vector3(0f, 0.36f, 12.3f), new Vector3(8.6f, 0.6f, 3f), dark);
            arena.Box(new Vector3(0f, 1.5f, 12.8f), new Vector3(5f, 1.8f, 1.6f), fur).Box(new Vector3(0f, 1.9f, 11.95f), new Vector3(1.6f, 0.6f, 0.2f), new Color32(214, 48, 70, 255)).Box(new Vector3(0f, 1.9f, 11.85f), new Vector3(0.4f, 0.4f, 0.2f), white);
            arena.Box(new Vector3(0f, 4.1f, 12.8f), new Vector3(4.2f, 3.4f, 2f), fur).Box(new Vector3(0f, 3.9f, 11.75f), new Vector3(3.2f, 2.4f, 0.2f), skin).Box(new Vector3(0f, 5.15f, 11.7f), new Vector3(3.6f, 0.4f, 0.5f), fur);
            foreach (float side in new[] { -1f, 1f })
            {
                arena.Box(new Vector3(side * 0.75f, 4.5f, 11.62f), new Vector3(0.8f, 0.7f, 0.1f), white, glow: true).Box(new Vector3(side * 0.7f, 4.45f, 11.55f), new Vector3(0.34f, 0.4f, 0.1f), ink);
                arena.Box(new Vector3(side * 0.25f, 3.8f, 11.62f), new Vector3(0.22f, 0.18f, 0.1f), ink).Box(new Vector3(side * 2.35f, 4.2f, 12.8f), new Vector3(0.6f, 1.1f, 0.8f), skin);
                arena.Box(new Vector3(side * 3f, 1.6f, 12.2f), new Vector3(1.1f, 2f, 1.1f), fur).Box(new Vector3(side * 3f, 0.9f, 11.6f), new Vector3(1.2f, 0.7f, 1.2f), skin);
                arena.Round(new Vector3(side * 7.5f, 3.5f, 12.6f), 0.7f, 7f, gold).Round(new Vector3(side * 7.5f, 0.3f, 12.6f), 1.2f, 0.6f, steel);
                arena.Box(new Vector3(side * 10.8f, 8f, 0f), new Vector3(0.35f, 0.35f, 29f), steel, ghost: true);
                for (int i = 0; i < 6; i++)
                    arena.Round(new Vector3(side * 10.8f, 7.6f, -11f + i * 4.4f), 0.7f, 0.5f, warm, MiniShape.Hex, true, true);
            }
            arena.Box(new Vector3(0f, 3f, 11.62f), new Vector3(1.7f, 0.3f, 0.1f), ink).Box(new Vector3(0f, 3.08f, 11.57f), new Vector3(1.4f, 0.12f, 0.1f), white);
            for (int i = 0; i < Lamps; i++)
                arena.Tile(new Vector3(-5.5f + i, 6.5f, 13.6f), new Vector3(0.6f, 0.6f, 0.3f), warm, MiniShape.Box, 0f, true, true);

            arena.Stand(new Vector3(0f, 4.2f, -18.2f), 12f, 6f);
            arena.Ring(Mathf.Max(players, 8), 6f, 0f, 0.2f);
            arena.spots.AddRange(arena.spawns);
            return arena;
        }

        public override void Begin()
        {
            count = tricks = 0;
            foreach (MiniPlayer player in Match.Roster)
                player.own[0] = Option(0) == 0 ? 1f : 3f;
            Next(2.5f);
        }

        private void Next(float pause)
        {
            int last = order;
            do
                order = Option(1) == 1 ? Match.Random.Next(Still, plain.Length) : Match.Random.Next(plain.Length);
            while (order == last || order > Fields && Match.Random.Next(2) == 0);
            said = count < 2 || order == Still || tricks >= 3 || Match.Random.NextDouble() > 0.38;
            tricks = said ? 0 : tricks + 1;
            float pace = Option(2) == 0 ? 1.3f : Option(2) == 1 ? 1f : 0.8f;
            length = Mathf.Max(1.9f, 4.5f * Mathf.Pow(0.965f, count)) * pace + (order >= Fields ? 2f : 0f);
            startAt = Match.Clock + pause;
            Restart();
        }

        private void Restart()
        {
            looked = false;
            foreach (MiniPlayer player in Match.Roster)
                player.own[1] = 0f;
            Match.Changed();
        }

        public override void TakeOver()
        {
            if (Match.Clock >= startAt)
                startAt = Match.Clock + 2f;
            Restart();
        }

        public override void Fell(MiniPlayer player) => Match.Put(player, Match.SpawnOf(player.number));

        public override void Tick(float delta)
        {
            if (Match.LastOne())
                return;
            float since = Match.Clock - startAt;
            if (!looked && since >= Late)
                Look();
            foreach (MiniPlayer player in Match.Roster)
                if (player.In && player.Bot)
                    Play(player, delta);
                else if (player.In && player.placed && looked && player.own[1] == 0f)
                    Judge(player, since, delta);
            if (looked && since >= length + Late)
                Count();
        }

        private void Look()
        {
            looked = true;
            stood.Clear();
            foreach (MiniPlayer player in Match.Roster)
            {
                if (player.Bot)
                {
                    bool right = Match.Random.NextDouble() > Mathf.Min(0.06f + count * 0.006f, 0.3f);
                    player.own[2] = startAt + Late + (float)Match.Random.NextDouble() * (order >= Fields ? 0.5f : length * 0.6f);
                    player.own[3] = right == said ? 1f : 0f;
                    if (order >= Fields)
                        player.goal = Arena.tiles[order - Fields].center + new Vector3((float)Match.Random.NextDouble() - 0.5f, 0f, (float)Match.Random.NextDouble() - 0.5f) * 4.5f;
                    continue;
                }
                player.own[3] = 0f;
                if (!player.placed)
                    continue;
                stood[player.actor] = player.body;
                player.own[2] = Does(player.body, player.body, false) ? 1f : 0f;
            }
        }

        private void Judge(MiniPlayer player, float since, float delta)
        {
            if (!stood.TryGetValue(player.actor, out MiniBody before))
            {
                stood[player.actor] = player.body;
                return;
            }
            if (order == Still)
            {
                if (since < 1.2f)
                    stood[player.actor] = player.body;
                else if ((player.body.head - before.head).magnitude > 0.5f * before.scale)
                    Mark(player, 2f);
                return;
            }
            if (said)
            {
                if (order == Jump && player.body.head.y < before.head.y)
                    stood[player.actor] = player.body;
                if (Does(player.body, before, false))
                    Mark(player, 1f);
                return;
            }
            if (player.own[2] == 1f)
                return;
            player.own[3] = Does(player.body, before, true) ? player.own[3] + delta : 0f;
            if (player.own[3] > (order == Jump ? 0f : order >= Fields ? 0.6f : 0.3f))
                Mark(player, 2f);
        }

        private void Mark(MiniPlayer player, float mark)
        {
            player.own[1] = mark;
            Match.Changed();
        }

        /// <summary>A trick has to be done much more clearly than an order before it counts.</summary>
        private bool Does(MiniBody now, MiniBody before, bool clearly)
        {
            float size = Mathf.Max(before.scale, 0.1f), left = (now.left.y - now.head.y) / size, right = (now.right.y - now.head.y) / size, up = clearly ? 0.18f : 0.02f;
            float turn = Flat(now.forward) && Flat(before.forward) ? Mathf.DeltaAngle(Mathf.Atan2(before.forward.x, before.forward.z) * Mathf.Rad2Deg, Mathf.Atan2(now.forward.x, now.forward.z) * Mathf.Rad2Deg) : 0f;
            switch (order)
            {
                case BothUp: return left > up && right > up;
                case LeftUp: return left > up && right < 0f;
                case RightUp: return right > up && left < 0f;
                case HandsDown: return left < -0.2f - up && right < -0.2f - up;
                case TouchHead: return Mathf.Min((now.left - now.head).magnitude, (now.right - now.head).magnitude) < (clearly ? 0.24f : 0.34f) * size;
                case Together: return (now.left - now.right).magnitude < (clearly ? 0.18f : 0.28f) * size;
                case Crouch: return now.head.y < before.head.y - (clearly ? 0.3f : 0.13f) * size || !clearly && now.head.y < 0.42f * size;
                case Jump: return now.head.y > before.head.y + (clearly ? 0.7f : 0.3f) * size;
                case LookUp: return now.forward.y > (clearly ? 0.65f : 0.42f);
                case LookDown: return now.forward.y < (clearly ? -0.8f : -0.5f);
                case LookLeft: return turn < (clearly ? -60f : -28f);
                case LookRight: return turn > (clearly ? 60f : 28f);
                case Turn: return Mathf.Abs(turn) > (clearly ? 150f : 115f);
                case Still: return false;
                default: return Arena.tiles[order - Fields].Over(now.head, clearly ? -0.3f : 0.35f);
            }
        }

        private static bool Flat(Vector3 way) => way.x * way.x + way.z * way.z > 0.04f;

        private void Play(MiniPlayer bot, float delta)
        {
            Vector3 feet = MiniMatch.FeetOf(bot), ahead = new Vector3(Arena.look.x - feet.x, 0f, Arena.look.z - feet.z).normalized;
            if (Arena.Ground(feet + Vector3.up, out float ground))
                feet.y = ground;
            float since = Match.Clock - bot.own[2];
            if (!looked || since < 0f || bot.own[3] == 0f)
            {
                MiniMatch.SetBot(bot, feet, ahead);
                return;
            }
            if (order >= Fields)
            {
                Match.Walk(bot, bot.goal, 3.8f, delta);
                if (bot.own[1] == 0f && Arena.tiles[order - Fields].Over(bot.body.head))
                    Mark(bot, said ? 1f : 2f);
                return;
            }
            if (bot.own[1] == 0f)
                Mark(bot, said ? 1f : 2f);
            bool left = order == BothUp || order == LeftUp || order == TouchHead, right = order == BothUp || order == RightUp;
            Vector3 side = new Vector3(ahead.z, 0f, -ahead.x);
            if (order == Jump)
                feet.y += Mathf.Max(0f, Mathf.Sin(Mathf.Min(since * 5f, Mathf.PI))) * 0.7f;
            else if (order == Crouch)
                feet.y -= 0.25f;
            Vector3 way = order == LookUp ? ahead + Vector3.up : order == LookDown ? ahead + Vector3.down : order == LookLeft ? -side : order == LookRight ? side : order == Turn ? -ahead : ahead;
            MiniMatch.SetBot(bot, feet, way.normalized, left, right);
        }

        private void Count()
        {
            int left = 0, people = Match.CountPlaying;
            foreach (MiniPlayer player in Match.Roster)
            {
                if (!player.In)
                    continue;
                if (player.own[1] == 0f && (!said || order == Still))
                    player.own[1] = 1f;
                if (player.own[1] == 1f)
                    Match.Score(player, 1);
                else if (--player.own[0] > 0f)
                    Match.Note(said && order != Still ? TooSlow : Fooled, player.actor);
                if (player.own[0] > 0f)
                    left++;
            }
            if (left == 0)
            {
                Match.EndRound(Match.Best());
                return;
            }
            foreach (MiniPlayer player in Match.Roster)
                if (player.In && player.own[0] <= 0f)
                    Match.Out(player);
            if (people > 1 && Match.LastOne())
                return;
            count++;
            Next(Mathf.Max(1.2f, 2.2f * Mathf.Pow(0.97f, count)));
        }

        public override void Write(BinaryWriter writer)
        {
            writer.Write((ushort)count);
            writer.Write((byte)(order | (said ? 128 : 0)));
            writer.Write(startAt);
            writer.Write(length);
            foreach (MiniPlayer player in Match.Roster)
                if (player.playing)
                    writer.Write((byte)((int)Mathf.Max(player.own[0], 0f) | (int)player.own[1] << 4));
        }

        public override void Read(BinaryReader reader)
        {
            int sentCount = reader.ReadUInt16(), sentOrder = reader.ReadByte();
            float sentStart = reader.ReadSingle(), sentLength = reader.ReadSingle();
            MiniMatch.Check((sentOrder & 127) < plain.Length && sentStart >= 0f && sentStart < 36000f && sentLength >= 0f && sentLength < 30f);
            count = sentCount;
            order = sentOrder & 127;
            said = (sentOrder & 128) != 0;
            startAt = sentStart;
            length = sentLength;
            foreach (MiniPlayer player in Match.Roster)
            {
                if (!player.playing)
                    continue;
                int state = reader.ReadByte();
                MiniMatch.Check((state & 15) <= 3 && state >> 4 <= 2);
                player.own[0] = state & 15;
                player.own[1] = state >> 4;
            }
        }

        public override Color32 TileColor(int tile)
        {
            if (tile < 4)
                return Asking && order == Fields + tile ? lit[tile] : fields[tile];
            return Asking && tile - 4 < (1f - (Match.Clock - startAt) / length) * Lamps ? new Color32(255, 226, 130, 255) : new Color32(70, 58, 84, 255);
        }

        private int shownFor = -1;
        private string shown;
        public override string Status(MiniPlayer me)
        {
            int key = count * 8 + (me != null && me.In ? (int)me.own[0] : 0);
            if (key == shownFor)
                return shown;
            shownFor = key;
            return shown = key % 8 == 0 ? $"Order {count + 1}" : $"Order {count + 1}, {key % 8} {(key % 8 == 1 ? "life" : "lives")} left";
        }

        public override string Shout(MiniPlayer me)
        {
            if (!Asking)
                return null;
            if (me != null && me.In && me.own[1] > 0f)
                return me.own[1] == 1f ? "Good" : "Wrong";
            return said ? simon[order] : plain[order];
        }

        public override string Note(byte code, string a, string b, int number) => code == TooSlow ? $"{a} was too slow" : code == Fooled ? $"{a} did it wrong" : null;
        public override string NoteSound(byte code) => "clang";
    }
}
