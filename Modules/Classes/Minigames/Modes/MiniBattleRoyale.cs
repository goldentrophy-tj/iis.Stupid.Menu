/*
 * ii's Stupid Menu  Modules/Classes/Minigames/Modes/MiniBattleRoyale.cs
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
    public sealed class MiniBattleRoyale : MiniMode
    {
        private const float Wait = 35f, Close = 20f, MostPickups = 250;
        private static readonly float[] radii = { 46f, 30f, 19f, 11f, 5f, 0f }, harm = { 2f, 4f, 7f, 11f, 16f, 20f }, paces = { 1.5f, 1f, 0.6f }, filled = { 0.55f, 0.85f, 1f };
        private static readonly int[] lying = { 6, 12, 20 };
        private static readonly byte[] poor = { MiniArms.Pistol, MiniArms.Pistol, MiniArms.Smg, MiniArms.Shotgun, MiniArms.Bat, MiniArms.Pan };
        private static readonly byte[] good = { MiniArms.Rifle, MiniArms.Rifle, MiniArms.Smg, MiniArms.Shotgun, MiniArms.Plasma, MiniArms.Sniper, MiniArms.Katana, MiniArms.Axe };
        private static readonly byte[] great = { MiniArms.Minigun, MiniArms.Rocket, MiniArms.Railgun, MiniArms.GrenadeLauncher, MiniArms.EnergySword };
        // How much a bot wants each weapon
        private static readonly byte[] worth = { 0, 1, 3, 5, 4, 5, 6, 5, 1, 5, 5, 2, 3, 3, 2, 4, 2, 5 };
        private static readonly MiniOption[] options =
        {
            new MiniOption("Zone", 1, "Slow", "Normal", "Fast"),
            new MiniOption("Loot", 1, "Little", "Normal", "Lots")
        };

        private static readonly Color32 stone = new Color32(136, 138, 146, 255), darkStone = new Color32(108, 110, 120, 255), wood = new Color32(150, 104, 62, 255), darkWood = new Color32(104, 70, 44, 255),
            cream = new Color32(238, 226, 200, 255), lamp = new Color32(255, 222, 140, 255);
        private static readonly Color32[] walls = { new Color32(224, 138, 104, 255), new Color32(112, 166, 190, 255), new Color32(232, 196, 110, 255), new Color32(172, 142, 190, 255), new Color32(216, 212, 200, 255) };
        private static readonly Color32[] roofs = { new Color32(150, 66, 54, 255), new Color32(52, 86, 112, 255), new Color32(146, 100, 46, 255), new Color32(96, 72, 118, 255), new Color32(92, 104, 88, 255) };
        private static readonly Color32[] leaves = { new Color32(70, 140, 66, 255), new Color32(92, 160, 70, 255), new Color32(54, 118, 70, 255) };

        private readonly List<(Vector3 at, float size)> used = new List<(Vector3, float)>();
        private Vector3 final;
        private bool[] taken = new bool[0];
        private float hurtAt;
        private (int, int, int, int) said;
        private string text = "";

        public override string Name => "Battle Royale";
        public override string Rules => "Find weapons and shields with grip and stay inside the zone. The last one alive wins.";
        public override MiniOption[] Options => options;
        public override float Length => (Wait + Close) * (radii.Length - 1) * paces[Option(0)] + 60f;

        #region Island
        public override MiniArena Build(System.Random random, int players)
        {
            text = "";
            MiniArena arena = new MiniArena { floor = -3f, reach = 47f, height = 25f };
            used.Clear();
            float Roll(float from, float to) => from + (float)random.NextDouble() * (to - from);
            Color32 Of(Color32[] colors) => colors[random.Next(colors.Length)];

            arena.Round(new Vector3(0f, -1.55f, 0f), 94f, 0.1f, new Color32(64, 148, 190, 255), ghost: true)
                .Round(new Vector3(0f, -3.6f, 0f), 82f, 4f, new Color32(122, 100, 78, 255))
                .Round(new Vector3(0f, -1.1f, 0f), 90f, 1f, new Color32(232, 212, 156, 255))
                .Round(new Vector3(0f, -0.4f, 0f), 83f, 0.8f, new Color32(112, 168, 78, 255))
                .Round(new Vector3(0f, 0.01f, 0f), 64f, 0.04f, new Color32(122, 180, 84, 255));

            float turn = Roll(0f, 6f);
            arena.Ring(Mathf.Max(players, 8), 36f, 0f, turn);
            foreach (Vector3 spawn in arena.spawns)
            {
                used.Add((spawn, 1.3f));
                Vector3 near = spawn * 0.87f;
                used.Add((near, 0.8f));
                Loot(arena, near, poor[random.Next(poor.Length)]);
            }

            float full = filled[Option(1)];
            void Slot(Vector3 at, byte[] kinds, float cure = 0f)
            {
                if (random.NextDouble() > full)
                    return;
                bool heals = random.NextDouble() < cure, shield = random.NextDouble() < 0.5;
                Loot(arena, at, heals ? (byte)0 : kinds[random.Next(kinds.Length)], heals && !shield ? (byte)50 : (byte)0, heals && shield ? (byte)50 : (byte)0);
            }

            for (int i = 0; i < 2; i++)
                if (Free(random, 6.9f, 8f, 26f, out Vector3 at))
                {
                    for (int step = 0; step < 3; step++)
                        arena.Round(at + new Vector3(Roll(-0.5f, 0.5f) * step, step * 0.9f + 0.4f, Roll(-0.5f, 0.5f) * step), 13f - step * 3.6f, 1f, new Color32((byte)(104 + step * 14), (byte)(158 + step * 12), (byte)(72 + step * 8), 255));
                    Vector3 top = at + Vector3.up * 2.7f;
                    Slot(top, great);
                    arena.Box(top + new Vector3(0f, 0.45f, 1.5f), new Vector3(2.4f, 0.9f, 0.5f), stone, 0f);
                    arena.spots.Add(top);
                }

            if (Free(random, 3f, 6f, 28f, out Vector3 tower))
            {
                arena.Round(tower + Vector3.up * 2.7f, 2.4f, 5.4f, cream);
                for (int i = 0; i < 2; i++)
                    arena.Round(tower + Vector3.up * (1.5f + i * 2f), 2.46f, 0.8f, new Color32(198, 70, 60, 255));
                for (int i = 1; i < 6; i++)
                {
                    float angle = turn + i * 0.95f;
                    arena.Box(tower + new Vector3(Mathf.Sin(angle) * 1.95f, i * 0.9f - 0.15f, Mathf.Cos(angle) * 1.95f), new Vector3(1.6f, 0.3f, 1.5f), wood, angle * Mathf.Rad2Deg);
                }
                arena.Round(tower + new Vector3(0.9f, 6.4f, 0f), 0.14f, 2f, darkWood, ghost: true)
                    .Round(tower + new Vector3(0.9f, 7.5f, 0f), 0.6f, 0.5f, lamp, MiniShape.Hex, true, true);
                Slot(tower + Vector3.up * 5.4f, great);
            }

            for (int i = 0; i < 6; i++)
            {
                if (!Free(random, 5.3f, 3f, 29f, out Vector3 at))
                    continue;
                float yaw = Roll(0f, 360f);
                int floors = i % 3 == 0 ? 2 : 1, color = (i + players) % walls.Length;
                House(arena, at, yaw, floors, walls[color], roofs[color]);
                arena.spots.Add(at + Turn(new Vector3(0f, 0f, -4.4f), yaw));
                arena.spots.Add(at + Turn(new Vector3(0.5f, 0.2f, 0f), yaw));
                Slot(at + Turn(new Vector3(0.3f, 0.2f, 1.9f), yaw), good);
                Slot(at + Turn(new Vector3(2.3f, 0.95f, 1.9f), yaw), good, 0.8f);
                if (floors == 2)
                    Slot(at + Turn(new Vector3(0f, 2.8f, 0.5f), yaw), good, 0.3f);
                Slot(at + Turn(new Vector3(0f, 0.2f + floors * 2.6f, 0.6f), yaw), floors == 2 ? great : good);
            }

            for (int i = 0; i < 18; i++)
                if (Free(random, 1f, 2f, 39f, out Vector3 at))
                {
                    float tall = Roll(2.6f, 4.2f);
                    Color32 leaf = Of(leaves);
                    arena.Round(at + Vector3.up * tall * 0.5f, 0.45f, tall, darkWood)
                        .Round(at + Vector3.up * tall, Roll(2.8f, 3.6f), 1f, leaf, MiniShape.Hex, true)
                        .Round(at + Vector3.up * (tall + 0.9f), 2f, 0.9f, Of(leaves), MiniShape.Hex, true);
                }
            for (int i = 0; i < 16; i++)
                if (Free(random, 1.5f, 2f, 39f, out Vector3 at))
                {
                    float wide = Roll(1.5f, 2.4f), tall = Roll(0.8f, 1.2f);
                    arena.Round(at + Vector3.up * tall * 0.5f, wide, tall, stone, MiniShape.Hex)
                        .Box(at + new Vector3(0.3f, tall + 0.25f, 0.1f), new Vector3(wide * 0.5f, 0.6f, wide * 0.45f), darkStone, Roll(0f, 90f));
                }
            for (int i = 0; i < 10; i++)
                if (Free(random, 1.7f, 2f, 36f, out Vector3 at))
                {
                    float yaw = Roll(0f, 360f);
                    arena.Box(at + Vector3.up * 0.5f, new Vector3(1.2f, 1f, 1.2f), wood, yaw)
                        .Box(at + Vector3.up * 1.03f, new Vector3(1.26f, 0.1f, 1.26f), darkWood, yaw)
                        .Box(at + Turn(new Vector3(1.05f, 0.35f, 0.2f), yaw), new Vector3(0.7f, 0.7f, 0.7f), wood, yaw);
                }
            for (int i = 0; i < 10; i++)
                if (Free(random, 2.2f, 4f, 37f, out Vector3 at))
                {
                    float yaw = Roll(0f, 360f);
                    arena.Box(at + Vector3.up * 0.55f, new Vector3(3.6f, 1.1f, 0.45f), stone, yaw)
                        .Box(at + Turn(new Vector3(1.6f, 0.7f, 0f), yaw), new Vector3(0.6f, 1.4f, 0.6f), darkStone, yaw);
                }

            int more = lying[Option(1)] + players * (Option(1) + 1);
            for (int i = 0; i < more && arena.pickups.Count < MostPickups; i++)
                if (Free(random, 0.7f, 2f, 38f, out Vector3 at))
                {
                    bool heals = random.NextDouble() < 0.45, shield = random.NextDouble() < 0.5;
                    Loot(arena, at, heals ? (byte)0 : random.NextDouble() < 0.7 ? poor[random.Next(poor.Length)] : good[random.Next(good.Length)], heals && !shield ? (byte)50 : (byte)0, heals && shield ? (byte)50 : (byte)0);
                }
            for (int i = 0; i < 16; i++)
                if (Free(random, 0.5f, 2f, 38f, out Vector3 at))
                    arena.spots.Add(at);

            Vector3 ship = new Vector3(0f, 16f, 0f);
            arena.Stand(ship, 9f, 9f);
            for (int side = -1; side < 2; side++)
                arena.Box(ship + (side == 0 ? new Vector3(0f, 0.2f, -3.9f) : new Vector3(side * 3.9f, 0.2f, 0.3f)), side == 0 ? new Vector3(8.8f, 0.4f, 1f) : new Vector3(1f, 0.4f, 7.3f), wood);
            arena.Round(ship + Vector3.up * 5.2f, 8f, 2.6f, new Color32(226, 92, 74, 255), ghost: true)
                .Round(ship + Vector3.up * 6.8f, 6f, 0.8f, cream, ghost: true)
                .Round(ship + Vector3.up * 3.6f, 6f, 0.8f, cream, ghost: true);
            for (int i = 0; i < 4; i++)
                arena.Round(ship + new Vector3(i % 2 == 0 ? 4f : -4f, 2f, i < 2 ? 4f : -4f) * 0.7f + Vector3.up * 1f, 0.1f, 5f, darkWood, ghost: true);

            float away = Roll(0f, 18f), way = Roll(0f, 6.3f);
            final = new Vector3(Mathf.Sin(way) * away, 0f, Mathf.Cos(way) * away);
            taken = new bool[arena.pickups.Count];
            return arena;
        }

        private static Vector3 Turn(Vector3 point, float yaw)
        {
            float angle = yaw * Mathf.Deg2Rad, sin = Mathf.Sin(angle), cos = Mathf.Cos(angle);
            return new Vector3(point.x * cos + point.z * sin, point.y, point.z * cos - point.x * sin);
        }

        private static void Loot(MiniArena arena, Vector3 ground, byte weapon, byte health = 0, byte shield = 0) =>
            arena.pickups.Add(new MiniPickup { at = ground + Vector3.up * 0.4f, weapon = weapon, health = health, shield = shield });

        private bool Free(System.Random random, float size, float inner, float outer, out Vector3 at)
        {
            at = default;
            for (int i = 0; i < 200; i++)
            {
                float angle = (float)random.NextDouble() * 6.2832f, away = Mathf.Lerp(inner, outer, Mathf.Sqrt((float)random.NextDouble()));
                at = new Vector3(Mathf.Sin(angle) * away, 0f, Mathf.Cos(angle) * away);
                bool clear = true;
                foreach ((Vector3 other, float room) in used)
                    clear &= (other - at).magnitude > room + size;
                if (!clear)
                    continue;
                used.Add((at, size));
                return true;
            }
            return false;
        }

        private static void House(MiniArena arena, Vector3 at, float yaw, int floors, Color32 wall, Color32 trim)
        {
            void Part(float x, float y, float z, float width, float height, float depth, Color32 color, bool ghost = false, bool glow = false) =>
                arena.Box(at + Turn(new Vector3(x, y, z), yaw), new Vector3(width, height, depth), color, yaw, ghost, glow);
            // A wall with a hole in the middle, along x or along z
            void Side(bool across, float place, float y, float length, float open, float sill, float top)
            {
                void Piece(float along, float middle, float size, float height)
                {
                    if (across)
                        Part(along, y + middle, place, size, height, 0.2f, wall);
                    else
                        Part(place, y + middle, along, 0.2f, height, size, wall);
                }
                Piece((length + open) * 0.25f, 1.2f, (length - open) * 0.5f, 2.4f);
                Piece((length + open) * -0.25f, 1.2f, (length - open) * 0.5f, 2.4f);
                Piece(0f, (top + 2.4f) * 0.5f, open, 2.4f - top);
                if (sill > 0f)
                    Piece(0f, sill * 0.5f, open, sill);
            }

            Part(0f, 0.1f, 0f, 7.6f, 0.2f, 6.6f, stone);
            for (int i = 0; i < floors; i++)
            {
                float y = 0.2f + i * 2.6f, side = i % 2 == 0 ? -1f : 1f, roof = y + 2.5f;
                Side(true, -2.9f, y, 7f, i == 0 ? 1.7f : 2.4f, i == 0 ? 0f : 0.7f, 1.9f);
                Side(true, 2.9f, y, 7f, 1.9f, 0.7f, 1.9f);
                Side(false, side * -3.4f, y, 5.6f, 1.8f, i == 0 ? 0f : 0.7f, 1.9f);
                Part(side * 3.4f, y + 1.2f, 0f, 0.2f, 2.4f, 5.6f, wall);
                Part(side * -0.75f, roof, 0f, 5.5f, 0.2f, 6f, trim);
                Part(side * 2.75f, roof, 2.25f, 1.5f, 0.2f, 1.5f, trim);
                Part(side * 3.4f, roof, -0.75f, 0.2f, 0.2f, 4.5f, trim);
                Part(side * 2.65f, roof, -2.9f, 1.3f, 0.2f, 0.2f, trim);
                for (int step = 1; step < 5; step++)
                    Part(side * 2.65f, y + step * 0.26f, step * 1.06f - 3.31f, 1.28f, step * 0.52f, 1.06f, step % 2 == 0 ? wood : darkWood);
            }
            float deck = 0.2f + floors * 2.6f, left = floors % 2 == 1 ? 1f : -1f;
            Part(0f, deck + 0.3f, -2.9f, 7f, 0.6f, 0.2f, cream);
            Part(0f, deck + 0.3f, 2.9f, 7f, 0.6f, 0.2f, cream);
            Part(3.4f, deck + 0.3f, 0f, 0.2f, 0.6f, 5.6f, cream);
            Part(-3.4f, deck + 0.3f, 0f, 0.2f, 0.6f, 5.6f, cream);
            Part(left * 2.5f, deck + 0.7f, -1.8f, 1f, 1.4f, 1f, trim);
            Part(2.3f, 0.575f, 1.9f, 1.3f, 0.75f, 1f, wood);
            Part(0f, 2.3f, -3.3f, 2.3f, 0.12f, 0.9f, trim, true);
            Part(1.25f, 1.9f, -3.1f, 0.2f, 0.3f, 0.2f, lamp, true, true);
        }
        #endregion

        #region Rules
        public override void Begin()
        {
            System.Array.Clear(taken, 0, taken.Length);
            hurtAt = 0f;
        }

        public override void TakeOver() => hurtAt = Match.Clock + 1f;

        public override void Tick(float delta)
        {
            foreach (MiniPlayer player in Match.Roster)
            {
                if (!player.Bot || !player.In)
                    continue;
                Think(player);
                Match.Fight(player, delta);
                if (Match.Phase != MiniPhase.Playing)
                    return;
            }

            if (Match.Clock >= hurtAt)
            {
                hurtAt = Match.Clock + 1f;
                Zone(out Vector3 middle, out float radius);
                foreach (MiniPlayer player in Match.Roster)
                {
                    if (!player.In || !player.placed || Away(player.body.head, middle) <= radius)
                        continue;
                    Match.Damage(player, null, harm[Stage(out _)]);
                    // So that the last two never both lose to the zone
                    if (!player.alive && Match.CountIn == 1)
                        break;
                }
            }
            Match.LastOne();
        }

        public override void Killed(MiniPlayer target, MiniPlayer from)
        {
            if (from != null)
                Match.Score(from, 1);
            Match.Out(target, from);
        }

        public override void Took(MiniPlayer player, int pickup)
        {
            if (!Wants(player, pickup))
                return;
            MiniPickup found = Arena.pickups[pickup];
            taken[pickup] = true;
            if (found.weapon > 0)
                Match.Arm(player, found.weapon);
            player.health = Mathf.Min(100f, player.health + found.health);
            player.shield = Mathf.Min(100f, player.shield + found.shield);
            Match.Changed();
        }

        private bool Wants(MiniPlayer player, int pickup)
        {
            MiniPickup found = Arena.pickups[pickup];
            return !taken[pickup] && (found.weapon > 0 ? found.weapon != player.weapon : found.health > 0 ? player.health < 99f : player.shield < 99f);
        }

        // own: when to think again, the pickup it goes for, until when it tries that
        private void Think(MiniPlayer bot)
        {
            if (Match.Clock < bot.own[0])
                return;
            bot.own[0] = Match.Clock + 0.25f;
            Zone(out Vector3 middle, out float radius);
            Vector3 head = bot.body.head;
            if (Away(head, middle) > radius * 0.8f)
            {
                bot.goal = middle + new Vector3(Mathf.Sin(bot.actor), 0f, Mathf.Cos(bot.actor)) * radius * 0.4f;
                bot.thinkAt = Match.world.Now + 2f;
                return;
            }

            int best = -1;
            float near = 24f;
            for (int i = 0; i < Arena.pickups.Count; i++)
            {
                MiniPickup found = Arena.pickups[i];
                float away = (found.at - head).magnitude;
                if (away >= near || !Wants(bot, i) || worth[found.weapon] < worth[bot.weapon] && found.weapon > 0 || Away(found.at, middle) > radius || bot.own[1] == i + 1 && Match.Clock > bot.own[2] || !Arena.Clear(head, found.at))
                    continue;
                near = away;
                best = i;
            }
            if (best < 0)
                return;
            if (near < 1.5f)
            {
                Took(bot, best);
                return;
            }
            if (bot.own[1] != best + 1)
            {
                bot.own[1] = best + 1;
                bot.own[2] = Match.Clock + 10f;
            }
            bot.goal = Arena.pickups[best].at;
            bot.thinkAt = Match.world.Now + 1f;
        }

        private static float Away(Vector3 point, Vector3 middle) => new Vector2(point.x - middle.x, point.z - middle.z).magnitude;
        #endregion

        #region Shown
        public override void Write(BinaryWriter writer)
        {
            writer.Write((byte)taken.Length);
            for (int i = 0; i < taken.Length; i += 8)
            {
                int bits = 0;
                for (int bit = 0; bit < 8 && i + bit < taken.Length; bit++)
                    bits |= taken[i + bit] ? 1 << bit : 0;
                writer.Write((byte)bits);
            }
        }

        public override void Read(BinaryReader reader)
        {
            MiniMatch.Check(reader.ReadByte() == taken.Length);
            for (int i = 0; i < taken.Length; i += 8)
            {
                int bits = reader.ReadByte();
                for (int bit = 0; bit < 8 && i + bit < taken.Length; bit++)
                    taken[i + bit] = (bits >> bit & 1) != 0;
            }
        }

        public override bool PickupShown(int pickup) => pickup < taken.Length && !taken[pickup];

        // left is until the next time the zone starts or stops moving, and below 0 while it moves
        private int Stage(out float left)
        {
            float clock = Match.Clock / paces[Option(0)];
            int stage = Mathf.Min((int)(clock / (Wait + Close)), radii.Length - 1);
            left = Wait - (clock - stage * (Wait + Close));
            return stage;
        }

        public override bool Zone(out Vector3 middle, out float radius)
        {
            int stage = Stage(out float left);
            radius = stage == radii.Length - 1 ? 0f : Mathf.Lerp(radii[stage], radii[stage + 1], -left / Close);
            // Every smaller zone lies inside the one before
            middle = final * (1f - radius / radii[0]);
            return true;
        }

        public override string Status(MiniPlayer me)
        {
            int stage = Stage(out float left), alive = 0, playing = 0;
            foreach (MiniPlayer player in Match.Roster)
            {
                playing += player.playing ? 1 : 0;
                alive += player.In ? 1 : 0;
            }
            int wait = stage == radii.Length - 1 ? -1 : left > 0f ? Mathf.CeilToInt(left * paces[Option(0)]) : -1, first = playing == 1 ? (int)Match.Clock : alive;
            (int, int, int, int) now = (first, wait, me?.points ?? -1, playing == 1 ? 1 : 0);
            if (now != said || text.Length == 0)
            {
                said = now;
                text = (playing == 1 ? $"{first} seconds alive, " : me == null ? $"{alive} left, " : $"{alive} left, {me.points} kills, ") + (wait >= 0 ? $"zone moves in {wait}" : "the zone is closing");
            }
            return text;
        }
        #endregion
    }
}
