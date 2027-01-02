/*
 * ii's Stupid Menu  Modules/Classes/Minigames/Modes/MiniFallingFloor.cs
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
using System.IO;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minigames.Modes
{
    public sealed class MiniFallingFloor : MiniMode
    {
        // Across the corners. The corners point along z.
        private const float Wide = 2.1f, Across = Wide * 0.866f, Row = Wide * 0.75f, Gap = 5f;

        private static readonly MiniOption[] choices =
        {
            new MiniOption("Floors", 1, "2", "3", "4"),
            new MiniOption("Tiles last", 1, "Short", "Normal", "Long")
        };
        // From the lowest floor up
        private static readonly Color32[] colors = { new Color32(238, 92, 120, 255), new Color32(250, 176, 72, 255), new Color32(74, 200, 168, 255), new Color32(104, 138, 240, 255) };
        private static readonly Color32 flash = new Color32(255, 250, 235, 255);

        private int floors, each, rows, columns;
        private int[] map = new int[0];
        // 0 is there, 1 flashes and 2 is gone
        private byte[] state = new byte[0];
        private float[] goneAt = new float[0];

        public override string Name => "Falling Floor";
        public override string Rules => "Tiles you stand on fall away. Keep moving and be the last one up.";
        public override MiniOption[] Options => choices;
        private float Life => Option(1) == 0 ? 0.4f : Option(1) == 1 ? 0.6f : 1f;
        private float Top(int floor) => floor * Gap;

        #region Arena
        public override MiniArena Build(System.Random random, int players)
        {
            floors = Option(0) + 2;
            float radius = 7f + Mathf.Min(players, 20) * 0.35f, top = Top(floors - 1);
            MiniArena arena = new MiniArena { floor = -7f, reach = radius + 13f, height = top + 8f, look = new Vector3(0f, top * 0.5f, 0f) };
            rows = Mathf.CeilToInt(radius / Row);
            columns = Mathf.CeilToInt(radius / Across) + 1;
            map = new int[(rows * 2 + 1) * (columns * 2 + 1)];
            for (int floor = 0; floor < floors; floor++)
            {
                int index = 0;
                for (int row = -rows; row <= rows; row++)
                    for (int column = -columns; column <= columns; column++)
                    {
                        Vector3 at = Middle(row, column);
                        bool inside = at.magnitude <= radius;
                        map[Key(row, column)] = inside ? index++ : -1;
                        if (!inside)
                            continue;
                        Color32 color = colors[floor];
                        int shade = ((column - (row - (row & 1)) / 2) % 3 + row % 3 + 6) % 3 * 16;
                        arena.Tile(at + Vector3.up * (Top(floor) - 0.2f), new Vector3(Wide - 0.06f, 0.4f, Wide - 0.06f), new Color32((byte)Mathf.Max(0, color.r - shade), (byte)Mathf.Max(0, color.g - shade), (byte)Mathf.Max(0, color.b - shade), 255), MiniShape.Hex);
                    }
                each = index;
            }
            if (state.Length != arena.tiles.Count)
            {
                state = new byte[arena.tiles.Count];
                goneAt = new float[arena.tiles.Count];
            }

            Color32 night = new Color32(46, 42, 78, 255), steel = new Color32(150, 156, 190, 255);
            for (int i = 0; i < 12; i++)
            {
                float angle = (i + 0.5f) * Mathf.PI / 6f;
                Vector3 way = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)), at = way * (radius + 4f);
                arena.Box(at + Vector3.up * (top * 0.5f - 1f), new Vector3(0.8f, top + 8f, 0.8f), night, angle * Mathf.Rad2Deg, true);
                arena.Box(at + Vector3.up * (top + 3.15f), new Vector3(1.2f, 0.3f, 1.2f), steel, angle * Mathf.Rad2Deg, true);
                arena.Round(at + Vector3.up * (top + 3.7f), 0.7f, 0.8f, colors[i % 4], MiniShape.Hex, true, true);
                for (int floor = 0; floor < floors; floor++)
                    arena.Box(at + Vector3.up * (Top(floor) - 0.2f), new Vector3(1f, 0.5f, 1f), colors[floor], angle * Mathf.Rad2Deg, true, true);
                float far = radius + 7f + (float)random.NextDouble() * 4f, high = -3f + (float)random.NextDouble() * (top + 4f), turn = angle + 0.26f;
                arena.Round(new Vector3(Mathf.Sin(turn) * far, high, Mathf.Cos(turn) * far), 0.5f + (float)random.NextDouble(), 0.3f + (float)random.NextDouble(), colors[random.Next(4)], MiniShape.Hex, true);
            }
            arena.Round(Vector3.down * 10f, radius * 2f + 12f, 0.5f, night, MiniShape.Hex, true);
            arena.Round(Vector3.down * 9.6f, radius * 1.3f, 0.3f, colors[0], MiniShape.Hex, true, true);

            arena.Ring(Mathf.Max(players, 4), radius * 0.65f, top);
            for (int i = 0; i < arena.spawns.Count; i++)
            {
                MiniBlock near = arena.tiles[each * (floors - 1)];
                for (int tile = each * (floors - 1); tile < arena.tiles.Count; tile++)
                    if ((arena.tiles[tile].center - arena.spawns[i]).sqrMagnitude < (near.center - arena.spawns[i]).sqrMagnitude)
                        near = arena.tiles[tile];
                arena.spawns[i] = new Vector3(near.center.x, top, near.center.z);
            }
            return arena.Stand(new Vector3(0f, top + 3f, radius + 9f));
        }

        private int Key(int row, int column) => (row + rows) * (columns * 2 + 1) + column + columns;
        private static Vector3 Middle(int row, int column) => new Vector3((column + (row & 1) * 0.5f) * Across, 0f, row * Row);

        /// <summary>The tile of a floor that still holds someone at this point, or -1.</summary>
        private int Near(Vector3 point, int floor, float reach)
        {
            int best = -1, row = Mathf.RoundToInt(point.z / Row);
            reach *= reach;
            for (int r = Mathf.Max(-rows, row - 1); r <= Mathf.Min(rows, row + 1); r++)
            {
                int column = Mathf.RoundToInt(point.x / Across - (r & 1) * 0.5f);
                for (int c = Mathf.Max(-columns, column - 1); c <= Mathf.Min(columns, column + 1); c++)
                {
                    int tile = map[Key(r, c)];
                    if (tile < 0 || state[tile + floor * each] == 2)
                        continue;
                    Vector3 middle = Middle(r, c);
                    float away = (middle.x - point.x) * (middle.x - point.x) + (middle.z - point.z) * (middle.z - point.z);
                    if (away > reach)
                        continue;
                    reach = away;
                    best = tile + floor * each;
                }
            }
            return best;
        }
        #endregion

        #region Host
        public override void Begin()
        {
            Array.Clear(state, 0, state.Length);
            Ready();
        }

        private void Ready()
        {
            foreach (MiniPlayer bot in Match.Roster)
                bot.actAt = bot.thinkAt = 0f;
        }

        public override void TakeOver()
        {
            Ready();
            for (int i = 0; i < state.Length; i++)
                goneAt[i] = Match.Clock + Life;
        }

        private void Touch(Vector3 point, float below, float above, float reach)
        {
            for (int floor = 0; floor < floors; floor++)
            {
                float high = point.y - Top(floor);
                if (high < below || high > above)
                    continue;
                int tile = Near(point, floor, reach);
                if (tile < 0 || state[tile] != 0)
                    continue;
                state[tile] = 1;
                goneAt[tile] = Match.Clock + Life;
                Match.Changed();
            }
        }

        public override void Tick(float delta)
        {
            for (int i = 0; i < state.Length; i++)
                if (state[i] == 1 && Match.Clock >= goneAt[i])
                {
                    state[i] = 2;
                    Match.Changed();
                }
            for (int i = 0; i < Match.Roster.Count; i++)
            {
                MiniPlayer player = Match.Roster[i];
                if (!player.In)
                    continue;
                if (player.points != (int)Match.Clock)
                    Match.Score(player, (int)Match.Clock - player.points);
                if (!player.placed || Match.Clock < 1.5f)
                    continue;
                if (player.Bot)
                    Hop(player, delta);
                float scale = Mathf.Max(1f, player.body.scale);
                // Too high for a head that only passes by, but standing, leaning and hanging all count
                Touch(player.body.head, 0.1f, 0.95f * scale, Wide * 0.5f + 0.2f);
                Touch(player.body.left, -0.3f, 0.2f, Wide * 0.5f + 0.15f);
                Touch(player.body.right, -0.3f, 0.2f, Wide * 0.5f + 0.15f);
            }
            Match.LastOne();
        }

        private void Hop(MiniPlayer bot, float delta)
        {
            Vector3 feet = MiniMatch.FeetOf(bot);
            if (bot.actAt > 0f)
            {
                float part = Mathf.Clamp01(1f - (bot.actAt - Match.Clock) / bot.own[0]);
                feet = MiniTower.Hop(new Vector3(bot.own[1], bot.goal.y, bot.own[2]), bot.goal, part, 0.5f);
                MiniMatch.SetBot(bot, feet, bot.goal - new Vector3(bot.own[1], bot.goal.y, bot.own[2]));
                if (part >= 1f)
                    bot.actAt = 0f;
                return;
            }

            int floor = Mathf.Clamp(Mathf.RoundToInt(feet.y / Gap), 0, floors - 1);
            if (Mathf.Abs(feet.y - Top(floor)) > 0.01f || Near(feet, floor, Wide * 0.5f) < 0)
            {
                float next = feet.y - 8f * delta;
                for (int i = 0; i < floors; i++)
                    if (feet.y > Top(i) + 0.01f && next <= Top(i) && Near(feet, i, Wide * 0.5f) >= 0)
                    {
                        next = Top(i);
                        bot.thinkAt = Match.Clock + 0.25f;
                    }
                feet.y = next;
                MiniMatch.SetBot(bot, feet, bot.body.forward);
                return;
            }
            if (Match.Clock < bot.thinkAt)
                return;

            int best = -1;
            float most = 0f;
            for (int tile = floor * each; tile < (floor + 1) * each; tile++)
            {
                if (state[tile] != 0)
                    continue;
                Vector3 at = Arena.tiles[tile].center;
                float away = new Vector2(at.x - feet.x, at.z - feet.z).magnitude;
                if (away < 0.5f || away > Across * 2.05f)
                    continue;
                float worth = (away < Across * 1.1f ? 10f : 1f) + Room(at, floor) + (float)Match.Random.NextDouble() * 3f;
                if (worth <= most)
                    continue;
                most = worth;
                best = tile;
            }
            if (best < 0)
                return;
            Vector3 goal = Arena.tiles[best].center;
            bot.goal = new Vector3(goal.x, Top(floor), goal.z);
            bot.own[0] = 0.25f + (bot.goal - feet).magnitude * 0.12f;
            bot.own[1] = feet.x;
            bot.own[2] = feet.z;
            bot.actAt = Match.Clock + bot.own[0];
            bot.thinkAt = bot.actAt + (float)Match.Random.NextDouble() * Mathf.Max(0.05f, Life - 0.35f) + (Match.Random.Next(16) == 0 ? Life : 0f);
        }

        private int Room(Vector3 at, int floor)
        {
            int free = 0;
            for (int i = 0; i < 6; i++)
            {
                float angle = (i + 0.5f) * Mathf.PI / 3f;
                int tile = Near(at + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * Across, floor, 0.3f);
                if (tile >= 0 && state[tile] == 0)
                    free++;
            }
            return free;
        }
        #endregion

        public override void Write(BinaryWriter writer)
        {
            for (int i = 0; i < state.Length; i += 4)
            {
                int four = 0;
                for (int n = 0; n < 4 && i + n < state.Length; n++)
                    four |= state[i + n] << n * 2;
                writer.Write((byte)four);
            }
        }

        public override void Read(BinaryReader reader)
        {
            for (int i = 0; i < state.Length; i += 4)
            {
                int four = reader.ReadByte();
                for (int n = 0; n < 4 && i + n < state.Length; n++)
                {
                    int sent = four >> n * 2 & 3;
                    MiniMatch.Check(sent < 3);
                    state[i + n] = (byte)sent;
                }
            }
        }

        #region Looks
        public override bool TileShown(int tile) => state[tile] != 2;
        public override Color32 TileColor(int tile) => state[tile] == 1 && (int)(Match.Clock * 12f) % 2 == 0 ? flash : Arena.tiles[tile].color;
        public override string Status(MiniPlayer me) => me != null && me.In ? "Keep moving" : "";
        public override string Points(MiniPlayer player) => player.points + " s";
        #endregion
    }
}
