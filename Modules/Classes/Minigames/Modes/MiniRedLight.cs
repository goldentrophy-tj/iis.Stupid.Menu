/*
 * ii's Stupid Menu  Modules/Classes/Minigames/Modes/MiniRedLight.cs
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
using UnityEngine;

namespace iiMenu.Modules.Classes.Minigames.Modes
{
    public sealed class MiniRedLight : MiniMode
    {
        private const float Warning = 0.8f, Grace = 0.8f, Line = 30f;
        private const byte NoteFinished = MiniMatch.OwnNotes, NoteBackToStart = MiniMatch.OwnNotes + 1;

        private static readonly Color32[] bright = { new Color32(70, 235, 105, 255), new Color32(255, 205, 55, 255), new Color32(245, 55, 60, 255) };
        private static readonly Color32[] deep = { new Color32(40, 180, 80, 255), new Color32(220, 155, 30, 255), new Color32(185, 30, 45, 255) };
        private static readonly Color32 dark = new Color32(48, 44, 58, 255), cream = new Color32(246, 232, 205, 255), coral = new Color32(232, 112, 92, 255), teal = new Color32(54, 142, 148, 255), sand = new Color32(222, 190, 140, 255), plum = new Color32(118, 74, 110, 255);

        private static readonly MiniOption[] choices =
        {
            new MiniOption("When caught", 0, "Out", "Back to start"),
            new MiniOption("Lights", 1, "Slow", "Normal", "Fast"),
            new MiniOption("Time", 1, "2 min", "3 min", "5 min")
        };

        // When the light goes red, and when it is green again
        private float red, green;

        public override string Name => "Red Light Green Light";
        public override string Rules => "Run to the finish while the light is green. Stand still when it is red.";
        public override MiniOption[] Options => choices;
        public override float Length => Option(2) == 0 ? 120f : Option(2) == 1 ? 180f : 300f;

        private int Light => Match.Clock < red - Warning || Match.Clock >= green ? 0 : Match.Clock < red ? 1 : 2;

        #region Arena
        public override MiniArena Build(System.Random random, int players)
        {
            MiniArena arena = new MiniArena { reach = 48f, height = 15f, floor = -8f, look = new Vector3(0f, 5f, 42f) };
            float wide = 10f + Mathf.Min(players, 20) * 0.5f, side = wide * 0.5f;
            float Roll(float from, float to) => from + (float)random.NextDouble() * (to - from);

            for (int i = 0; i < 12; i++)
                arena.Box(new Vector3(0f, -0.5f, -27f + i * 6f), new Vector3(wide + 1f, 1f, 6f), i % 2 == 0 ? sand : new Color32(210, 175, 124, 255));
            arena.Box(new Vector3(0f, -0.5f, -34.5f), new Vector3(wide + 1f, 1f, 9f), teal);
            arena.Box(new Vector3(0f, -0.5f, 42f), new Vector3(wide + 1f, 1f, 6f), teal);
            for (int i = 0; i < 2; i++)
            {
                float x = (i * 2 - 1) * (side + 0.25f);
                for (int n = 0; n < 14; n++)
                {
                    float z = -36f + n * 6f;
                    arena.Box(new Vector3(x, 1.4f, z), new Vector3(0.5f, 2.8f, 6f), n % 2 == 0 ? coral : cream);
                    arena.Box(new Vector3(x, 1.7f, z - 3f), new Vector3(0.8f, 3.4f, 0.8f), plum);
                }
            }
            arena.Box(new Vector3(0f, 1.4f, -39.25f), new Vector3(wide + 1f, 2.8f, 0.5f), plum);
            int squares = Mathf.RoundToInt(wide);
            for (int i = 0; i < squares * 2; i++)
                arena.Box(new Vector3(-side + (i / 2 + 0.5f) * wide / squares, 0.02f, Line + (i % 2 - 0.5f) * 0.7f), new Vector3(wide / squares, 0.04f, 0.7f), (i / 2 + i) % 2 == 0 ? dark : cream, 0f, true);
            arena.Box(new Vector3(0f, 0.02f, -Line), new Vector3(wide, 0.04f, 0.5f), cream, 0f, true);

            int before = -1;
            for (float z = -23.5f; z < 26f; z += 5.4f)
            {
                int kind = random.Next(5);
                if (kind == before)
                    kind = (kind + 1) % 5;
                before = kind;
                switch (kind)
                {
                    case 0:
                        float tall = Roll(0.6f, 0.95f);
                        arena.Box(new Vector3(0f, tall * 0.5f, z), new Vector3(wide, tall, 0.5f), coral);
                        for (float x = -side + 1f; x < side; x += 2f)
                            arena.Box(new Vector3(x, tall * 0.5f, z), new Vector3(0.9f, tall - 0.1f, 0.56f), cream, 0f, true);
                        break;
                    case 1:
                        // The bots pass on the left, so there is always a way there
                        for (float x = -side + Roll(1.8f, 3f); x < side - 0.8f;)
                        {
                            float length = Mathf.Min(Roll(2f, 3.6f), side - x);
                            arena.Box(new Vector3(x + length * 0.5f, 1.1f, z), new Vector3(length, 2.2f, 0.6f), teal);
                            arena.Box(new Vector3(x + length * 0.5f, 2.3f, z), new Vector3(length + 0.15f, 0.2f, 0.75f), cream);
                            x += length + Roll(1.7f, 2.3f);
                        }
                        break;
                    case 2:
                        for (float x = -side + 1.8f; x < side - 1f; x += Roll(2.6f, 3.4f))
                        {
                            float size = Roll(0.9f, 1.4f), high = Roll(0.8f, 1.7f), at = z + Roll(-1f, 1f), turn = Roll(-25f, 25f);
                            arena.Box(new Vector3(x, high * 0.5f, at), new Vector3(size, high, size), plum, turn);
                            arena.Box(new Vector3(x, high * 0.5f, at), new Vector3(size + 0.08f, 0.16f, size + 0.08f), sand, turn, true);
                        }
                        break;
                    case 3:
                        arena.Box(new Vector3(0f, 0.25f, z), new Vector3(wide, 0.5f, 3.2f), teal);
                        arena.Box(new Vector3(0f, 0.5f, z), new Vector3(wide, 1f, 1.5f), cream);
                        break;
                    default:
                        for (float x = -side + Roll(1.5f, 2.3f); x < side - 1f; x += Roll(2.5f, 3.3f))
                        {
                            float at = z + Roll(-0.8f, 0.8f);
                            arena.Round(new Vector3(x, 1.5f, at), 0.8f, 3f, coral);
                            arena.Round(new Vector3(x, 0.15f, at), 1.05f, 0.3f, dark, MiniShape.Round, true);
                            arena.Round(new Vector3(x, 3.1f, at), 1.05f, 0.25f, cream);
                        }
                        break;
                }
            }

            Figure(arena, side);
            int row = Mathf.Max(1, Mathf.FloorToInt((wide - 1.5f) / 1.5f));
            for (int i = 0, count = Mathf.Max(players, 4); i < count; i++)
                arena.spawns.Add(new Vector3((i % row - (Mathf.Min(row, count - i / row * row) - 1) * 0.5f) * 1.5f, 0f, -32f - i / row * 1.5f));
            return arena.Stand(new Vector3(side + 6f, 5f, 4f), 7f, 8f);
        }

        /// <summary>The robot at the end. Its three lamps are the first tiles.</summary>
        private static void Figure(MiniArena arena, float side)
        {
            const float z = 42f;
            for (int i = 0; i < 3; i++)
                arena.Tile(new Vector3(0f, 6.3f - i * 1.15f, z - 1.35f), new Vector3(1.9f, 0.95f, 0.3f), dark, glow: true);
            arena.Box(new Vector3(0f, 5.1f, z), new Vector3(3.4f, 4.4f, 2.4f), dark);
            arena.Box(new Vector3(0f, 7.45f, z), new Vector3(1.2f, 0.5f, 1.2f), plum);
            arena.Box(new Vector3(0f, 9f, z), new Vector3(4f, 2.7f, 2.6f), cream);
            arena.Box(new Vector3(0f, 9f, z - 1.35f), new Vector3(3.5f, 1.9f, 0.12f), dark);
            arena.Box(new Vector3(0f, 10.9f, z), new Vector3(0.25f, 1.1f, 0.25f), plum);
            arena.Tile(new Vector3(0f, 11.7f, z), new Vector3(0.7f, 0.7f, 0.7f), dark, glow: true);
            arena.Tile(new Vector3(0f, 8.45f, z - 1.45f), new Vector3(1.8f, 0.2f, 0.1f), dark, glow: true);
            for (int i = -1; i < 2; i += 2)
            {
                arena.Tile(new Vector3(i * 0.95f, 9.3f, z - 1.45f), new Vector3(0.85f, 0.7f, 0.1f), dark, glow: true);
                arena.Box(new Vector3(i * 1f, 1.45f, z), new Vector3(1.1f, 2.9f, 1.3f), plum);
                arena.Box(new Vector3(i * 1f, 0.25f, z - 0.35f), new Vector3(1.4f, 0.5f, 2f), dark);
                arena.Box(new Vector3(i * 2.2f, 6.7f, z), new Vector3(1f, 1f, 1.4f), coral);
                arena.Box(new Vector3(i * 2.3f, 5f, z), new Vector3(0.7f, 2.4f, 0.8f), plum);
                arena.Box(new Vector3(i * 2.3f, 3.5f, z), new Vector3(0.95f, 0.8f, 1f), cream);
                arena.Box(new Vector3(i * 2.15f, 9f, z), new Vector3(0.4f, 1.1f, 1.1f), coral);
                arena.Box(new Vector3(i * (side * 0.5f + 1.7f), 2.2f, z + 1.6f), new Vector3(side - 2.8f, 4.4f, 0.4f), dark);
                for (int n = 0; n < 9; n++)
                    arena.Tile(new Vector3(i * (side * 0.5f + 1.7f + (n % 3 - 1) * (side - 2.8f) / 3f), 0.8f + n / 3 * 1.4f, z + 1.35f), new Vector3((side - 2.8f) / 3f - 0.15f, 1.2f, 0.15f), dark, glow: true);
                for (int n = 0; n < 11; n++)
                    arena.Tile(new Vector3(i * (side + 0.25f), 2.9f, -30f + n * 6f), new Vector3(0.3f, 0.2f, 4.6f), dark, glow: true);
            }
        }
        #endregion

        #region Host
        public override void Begin()
        {
            green = 0f;
            foreach (MiniPlayer bot in Match.Roster)
                bot.thinkAt = 0f;
            Next();
        }

        // Starts when it is green again, so everyone hears of it long before the next warning
        private void Next()
        {
            float scale = Option(1) == 0 ? 1.35f : Option(1) == 1 ? 1f : 0.75f;
            red = green + Warning + (1.5f + (float)Match.Random.NextDouble() * 3.5f) * scale;
            green = red + 2.6f + (float)Match.Random.NextDouble() * 1.8f;
            foreach (MiniPlayer bot in Match.Roster)
                if (bot.Bot)
                    bot.actAt = red - Warning + 0.25f + (float)Match.Random.NextDouble() * (Match.Random.Next(9) == 0 ? 4f : 0.9f);
            Match.Changed();
        }

        public override void TakeOver()
        {
            foreach (MiniPlayer player in Match.Roster)
                player.own[3] = player.actAt = player.thinkAt = 0f;
        }

        public override void Tick(float delta)
        {
            if (Match.Clock >= green)
                Next();
            bool running = false;
            for (int i = 0; i < Match.Roster.Count; i++)
            {
                MiniPlayer player = Match.Roster[i];
                if (!player.In || player.points > 0)
                    continue;
                running = true;
                if (!player.placed)
                    continue;
                if (player.Bot && Match.Clock < player.actAt)
                    Run(player, delta);
                if (player.body.head.z > Line && player.body.head.z < Line + 15f && Match.world.Now > player.graceUntil)
                    Finish(player);
                else
                    Judge(player);
            }
            if (!running)
                TimeUp();
        }

        private void Run(MiniPlayer bot, float delta)
        {
            Vector3 head = bot.body.head;
            if (Match.Clock >= bot.thinkAt)
            {
                // Goes to the side for a moment when it got nowhere
                bool stuck = bot.goal.z > 0f && Mathf.Abs(head.z - bot.aimAt) < 0.5f;
                bot.goal = new Vector3(stuck ? (head.x > 0f ? -1f : 1f) * (1f + (float)Match.Random.NextDouble() * 2f) : 0f, 0f, stuck ? 0f : 5f);
                bot.aimAt = head.z;
                bot.thinkAt = Match.Clock + 0.8f;
            }
            Match.Walk(bot, new Vector3(head.x, 0f, head.z) + bot.goal, 2.7f + bot.number % 5 * 0.3f, delta);
        }

        private void Finish(MiniPlayer player)
        {
            int last = 21;
            foreach (MiniPlayer other in Match.Roster)
                if (other.playing && other.points > 0 && other.points < last)
                    last = other.points;
            Match.Score(player, last - 1);
            Match.Note(NoteFinished, player.actor, 0, 22 - last);
        }

        private void Judge(MiniPlayer player)
        {
            float[] mark = player.own;
            if (Match.Clock < red + Grace || Match.Clock > green - 0.3f || Match.world.Now < player.graceUntil)
            {
                mark[3] = 0f;
                return;
            }
            Vector3 head = player.body.head;
            if (mark[3] == 0f || player.velocity.y < -1.5f && Match.Clock < red + 1.9f)
            {
                mark[0] = head.x;
                mark[1] = head.y;
                mark[2] = head.z;
                mark[3] = 1f;
            }
            else if (new Vector2(head.x - mark[0], head.z - mark[2]).magnitude > 0.5f || head.y > mark[1] + 0.7f)
                Fell(player);
        }

        public override void Fell(MiniPlayer player)
        {
            if (player.points > 0)
                Match.Put(player, new Vector3(0f, 0f, Line + 4f));
            else if (Option(0) == 0)
                Match.Out(player);
            else
            {
                Match.Put(player, Match.SpawnOf(player.number));
                Match.Note(NoteBackToStart, player.actor);
            }
        }

        public override void TimeUp()
        {
            MiniPlayer first = null;
            foreach (MiniPlayer player in Match.Roster)
                if (player.playing && player.points > (first?.points ?? 0))
                    first = player;
            Match.EndRound(first);
        }
        #endregion

        public override void Write(BinaryWriter writer)
        {
            writer.Write(red);
            writer.Write(green);
        }

        public override void Read(BinaryReader reader)
        {
            float sentRed = reader.ReadSingle(), sentGreen = reader.ReadSingle();
            MiniMatch.Check(sentRed >= 0f && sentRed <= sentGreen && sentGreen < 36000f);
            red = sentRed;
            green = sentGreen;
        }

        #region Looks
        public override Color32 TileColor(int tile)
        {
            int light = Light;
            if (tile < 3)
                return tile == 2 - light ? bright[light] : dark;
            return tile % 2 == 0 ? bright[light] : deep[light];
        }

        public override string Status(MiniPlayer me)
        {
            if (me != null && me.points > 0)
                return "You made it";
            int light = Light;
            return light == 0 ? "Green, run" : light == 1 ? "Yellow, stop" : "Red, stand still";
        }

        public override string Shout(MiniPlayer me) =>
            me == null || !me.In || me.points > 0 ? null : Light == 1 ? "Stop" : Light == 2 && Match.Clock < red + 0.8f ? "Red light" : null;

        public override string Note(byte code, string a, string b, int number) =>
            code == NoteFinished ? $"{a} finished as number {number}" : code == NoteBackToStart ? $"{a} has to start over" : null;
        public override string NoteSound(byte code) => code == NoteFinished ? "clang" : code == NoteBackToStart ? "thud" : null;
        public override string Points(MiniPlayer player) => player.points > 0 ? "Place " + (21 - player.points) : "-";
        #endregion
    }
}
