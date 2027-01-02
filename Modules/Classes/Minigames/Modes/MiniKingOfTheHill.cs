/*
 * ii's Stupid Menu  Modules/Classes/Minigames/Modes/MiniKingOfTheHill.cs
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
    public sealed class MiniKingOfTheHill : MiniMode
    {
        private const int Hills = 5, TilesOfHill = 14;
        private const float HillSize = 2.7f;
        private static readonly int[] goals = { 30, 60, 100, 150 };
        private static readonly float[] moves = { 20f, 30f, 45f, 60f };
        private static readonly byte[] weapons = { MiniArms.Rifle, MiniArms.Pistol, MiniArms.Smg, MiniArms.Shotgun, MiniArms.Plasma, MiniArms.Rocket, MiniArms.Bat, MiniArms.Katana };
        private static readonly MiniOption[] options =
        {
            new MiniOption("Points", 1, "30", "60", "100", "150"),
            new MiniOption("Hill moves", 1, "20 s", "30 s", "45 s", "60 s"),
            new MiniOption("Weapon", 0, "Rifle", "Pistol", "SMG", "Shotgun", "Plasma Blaster", "Rocket Launcher", "Bat", "Katana")
        };

        private static readonly Color32 sand = new Color32(226, 196, 142, 255), pale = new Color32(240, 220, 176, 255), stone = new Color32(200, 158, 106, 255), dark = new Color32(150, 110, 74, 255), teal = new Color32(44, 160, 156, 255), gold = new Color32(238, 190, 74, 255), fire = new Color32(255, 170, 76, 255);
        private static readonly Color32 free = new Color32(240, 244, 255, 255), fought = new Color32(255, 196, 40, 255), mine = new Color32(70, 220, 110, 255), theirs = new Color32(236, 66, 60, 255);

        private readonly Vector3[] hills = new Vector3[Hills];
        private enum State : byte { Free, Held, Fought }
        private State state;
        private int holder;
        private (int, int, State, bool) said;
        private string text = "";

        public override string Name => "King of the Hill";
        public override string Rules => "Stand on the hill alone to get a point every second. The hill moves, so follow the light.";
        public override MiniOption[] Options => options;
        public override int Least => 2;
        public override bool JoinsLate => true;
        public override float Length => 180f + goals[Option(0)] * 4f;

        private int Hill => (int)(Match.Clock / moves[Option(1)]) % Hills;

        #region Temple
        public override MiniArena Build(System.Random random, int players)
        {
            text = "";
            float size = 20.5f + Mathf.Min(players, 20) * 0.35f, turn = (float)random.NextDouble() * 6.28f;
            MiniArena arena = new MiniArena { floor = -4f, reach = size + 17f, height = 18f };
            arena.Round(Vector3.down * 0.5f, size * 2f + 1f, 1f, sand).Round(Vector3.down * 1.5f, size * 2f - 1f, 1.2f, dark);

            for (int i = 0; i < 24; i++)
            {
                float angle = i * Mathf.PI / 12f, yaw = i * 15f;
                Vector3 way = Way(angle);
                arena.Box(way * size + Vector3.up * 1.4f, new Vector3(size * 0.265f, 2.8f, 0.8f), stone, yaw)
                    .Box(way * size + Vector3.up * 2.9f, new Vector3(size * 0.27f, 0.3f, 1f), i % 2 == 0 ? teal : pale, yaw);
                if (i % 3 != 0)
                    continue;
                arena.Round(way * (size - 0.5f) + Vector3.up * 1.9f, 1.3f, 3.8f, pale)
                    .Round(way * (size - 0.5f) + Vector3.up * 3.95f, 1.6f, 0.3f, gold)
                    .Round(way * (size - 0.5f) + Vector3.up * 4.35f, 0.7f, 0.5f, fire, MiniShape.Hex, true, true);
            }
            arena.Ring(Mathf.Max(players, 12), size - 2.5f, 0f, turn);

            Vector3[] places = new Vector3[Hills];
            arena.Round(Vector3.up * 0.3f, 12f, 0.6f, stone).Round(Vector3.up * 0.9f, 9.4f, 0.64f, pale).Round(Vector3.up * 1.5f, 7f, 0.6f, stone).Round(Vector3.up * 1.52f, 7.1f, 0.2f, teal);
            places[0] = Vector3.up * 1.8f;
            int first = random.Next(4);
            for (int i = 0; i < 4; i++)
            {
                float angle = turn + i * Mathf.PI * 0.5f;
                Vector3 at = Way(angle) * size * 0.56f;
                places[i + 1] = at + Vector3.up * Outer(arena, random, (first + i) % 4, at, angle * Mathf.Rad2Deg);
                Between(arena, random, Way(angle + Mathf.PI * 0.25f), angle * Mathf.Rad2Deg + 45f, size);
            }

            for (int i = Hills - 1; i > 0; i--)
            {
                int other = random.Next(i + 1);
                (places[i], places[other]) = (places[other], places[i]);
            }
            places.CopyTo(hills, 0);
            foreach (Vector3 hill in hills)
            {
                arena.spots.Add(hill);
                arena.Tile(hill + Vector3.up * 0.03f, new Vector3(HillSize * 2f, 0.05f, HillSize * 2f), free, MiniShape.Round, 0f, true, true);
                arena.Tile(hill + Vector3.up * 7.5f, new Vector3(0.25f, 15f, 0.25f), free, MiniShape.Round, 0f, true, true);
                for (int i = 2; i < TilesOfHill; i++)
                    arena.Tile(hill + Way(i * Mathf.PI / 6f) * HillSize + Vector3.up * 0.25f, new Vector3(0.16f, 0.5f, 0.16f), free, MiniShape.Box, i * 30f, true, true);
            }
            for (int i = 0; i < arena.spawns.Count; i += 2)
                arena.spots.Add(arena.spawns[i]);
            arena.Box(new Vector3(0f, 5.2f, size + 8.1f), new Vector3(7.8f, 0.4f, 1f), stone);
            return arena.Stand(new Vector3(0f, 5f, size + 12f), 8f, 9f);
        }

        private static Vector3 Way(float angle) => new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));

        private static Vector3 Turn(Vector3 point, float yaw)
        {
            float angle = yaw * Mathf.Deg2Rad, sin = Mathf.Sin(angle), cos = Mathf.Cos(angle);
            return new Vector3(point.x * cos + point.z * sin, point.y, point.z * cos - point.x * sin);
        }

        /// <summary>Gives back how high the hill is.</summary>
        private static float Outer(MiniArena arena, System.Random random, int kind, Vector3 at, float yaw)
        {
            void Part(float x, float y, float z, float width, float height, float depth, Color32 color) => arena.Box(at + Turn(new Vector3(x, y, z), yaw), new Vector3(width, height, depth), color, yaw);
            switch (kind)
            {
                case 0:
                    arena.Round(at + Vector3.up * 0.05f, 7.2f, 0.14f, pale);
                    for (int i = 0; i < 5; i++)
                    {
                        float tall = 0.8f + (float)random.NextDouble() * 2f;
                        Vector3 foot = at + Turn(Way(i * 1.257f) * 3.25f, yaw);
                        arena.Round(foot + Vector3.up * tall * 0.5f, 0.75f, tall, stone).Round(foot + Vector3.up * 0.2f, 0.95f, 0.4f, dark);
                    }
                    return 0.12f;
                case 1:
                    Part(0f, 0.2f, 0f, 7f, 0.4f, 7f, stone);
                    for (int i = 0; i < 4; i++)
                    {
                        float x = i % 2 == 0 ? 2.95f : -2.95f, z = i < 2 ? 2.95f : -2.95f;
                        Part(x, 1.9f, z, 0.6f, 3f, 0.6f, pale);
                        Part(x, 3.3f, z, 0.8f, 0.2f, 0.8f, gold);
                    }
                    Part(0f, 3.55f, 0f, 7.2f, 0.3f, 7.2f, teal);
                    Part(0f, 3.9f, 0f, 4.8f, 0.4f, 4.8f, stone);
                    Part(0f, 4.3f, 0f, 2.4f, 0.4f, 2.4f, pale);
                    return 0.4f;
                case 2:
                    Part(0f, 0.55f, 0f, 6.8f, 1.1f, 6.8f, stone);
                    Part(0f, 1.02f, 0f, 6.9f, 0.1f, 6.9f, teal);
                    Part(3.7f, 0.3f, 0f, 0.7f, 0.6f, 4f, dark);
                    Part(-3.7f, 0.3f, 0f, 0.7f, 0.6f, 4f, dark);
                    Part(1.6f, 1.45f, 3.1f, 3f, 0.7f, 0.5f, pale);
                    Part(-1.6f, 1.45f, -3.1f, 3f, 0.7f, 0.5f, pale);
                    return 1.1f;
                default:
                    Part(0f, 0.05f, 0f, 6.6f, 0.14f, 6.4f, pale);
                    for (int side = -1; side < 2; side += 2)
                    {
                        Part(side * 3.1f, 1.2f, 0f, 0.6f, 2.4f, 4.6f, stone);
                        Part(side * 3.1f, 2.5f, 0f, 0.8f, 0.2f, 4.8f, teal);
                        Part(side * 3.1f, 0.5f, side * 2.75f, 0.9f, 1f, 0.9f, dark);
                    }
                    return 0.12f;
            }
        }

        private static void Between(MiniArena arena, System.Random random, Vector3 way, float yaw, float size)
        {
            Vector3 near = way * size * 0.47f, far = way * size * 0.72f;
            if (random.Next(2) == 0)
                arena.Box(near + Vector3.up * 0.35f, new Vector3(1.5f, 0.7f, 1.5f), dark, yaw)
                    .Box(near + Vector3.up * 2f, new Vector3(0.9f, 2.8f, 0.9f), pale, yaw)
                    .Box(near + Vector3.up * 2.2f, new Vector3(0.96f, 0.3f, 0.96f), teal, yaw)
                    .Box(near + Vector3.up * 3.6f, new Vector3(0.5f, 0.5f, 0.5f), gold, yaw);
            else
                arena.Box(near + Vector3.up * 0.55f, new Vector3(3f, 1.1f, 0.6f), stone, yaw)
                    .Box(near + Turn(new Vector3(1.2f, 0.85f, 0f), yaw), new Vector3(0.8f, 1.7f, 0.8f), pale, yaw);
            arena.Box(far + Vector3.up * 0.5f, new Vector3(1.4f, 1f, 1f), stone, yaw + 20f)
                .Box(far + Turn(new Vector3(1.2f, 0.3f, 0.2f), yaw), new Vector3(0.8f, 0.6f, 0.8f), dark, yaw - 15f);
        }
        #endregion

        #region Rules
        public override void Begin()
        {
            state = State.Free;
            holder = 0;
            foreach (MiniPlayer player in Match.Roster)
                if (player.playing)
                    Spawned(player);
        }

        public override void Spawned(MiniPlayer player) => Match.Arm(player, weapons[Option(2)]);

        public override void Tick(float delta)
        {
            Vector3 hill = hills[Hill];
            foreach (MiniPlayer player in Match.Roster)
                if (player.Bot && player.In)
                    Match.Fight(player, delta, toward: hill + Way(player.actor * 1.7f + (int)(Match.Clock * 0.25f)) * 1.4f);

            MiniPlayer on = null;
            int count = 0;
            foreach (MiniPlayer player in Match.Roster)
                if (player.In && player.placed && OnHill(player.body.head, hill))
                {
                    on = player;
                    count++;
                }
            State now = count == 0 ? State.Free : count == 1 ? State.Held : State.Fought;
            int who = count == 1 ? on.actor : 0;
            if (now != state || who != holder)
            {
                state = now;
                holder = who;
                Match.Changed();
            }
            if (count != 1 || (on.own[0] += delta) < 1f)
                return;
            on.own[0] -= 1f;
            Match.Score(on, 1);
            if (on.points >= goals[Option(0)])
                Match.EndRound(on);
        }

        private static bool OnHill(Vector3 head, Vector3 hill) => head.y > hill.y - 0.2f && head.y < hill.y + 3f && new Vector2(head.x - hill.x, head.z - hill.z).magnitude < HillSize + 0.2f;

        public override void Hurt(MiniPlayer target, MiniPlayer from, float damage) => Match.Damage(target, from, from.Bot ? Mathf.Max(damage, 14f) : damage);
        public override void Killed(MiniPlayer target, MiniPlayer from) => Match.Down(target, from, 4f);
        public override void Fell(MiniPlayer player) => Match.Down(player, null, 4f);
        #endregion

        #region Shown
        public override void Write(BinaryWriter writer)
        {
            writer.Write((byte)state);
            writer.Write((ushort)holder);
        }

        public override void Read(BinaryReader reader)
        {
            byte sent = reader.ReadByte();
            MiniMatch.Check(sent <= (byte)State.Fought);
            state = (State)sent;
            holder = reader.ReadUInt16();
        }

        public override bool TileShown(int tile) => tile / TilesOfHill == Hill;
        public override Color32 TileColor(int tile) => state == State.Free ? free : state == State.Fought ? fought : Match.Joined && holder == Match.world.Me ? mine : theirs;

        public override string Status(MiniPlayer me)
        {
            bool yours = me != null && state == State.Held && holder == me.actor;
            float time = moves[Option(1)];
            (int, int, State, bool) now = (me?.points ?? -1, Mathf.CeilToInt(time - Match.Clock % time), state, yours);
            if (now == said && text.Length > 0)
                return text;
            said = now;
            return text = (me == null ? "" : $"{me.points}/{goals[Option(0)]}, ") + (state == State.Free ? "the hill is free" : state == State.Fought ? "the hill is fought over" : yours ? "you hold the hill" : "the hill is taken") + $", moves in {now.Item2}";
        }
        #endregion
    }
}
