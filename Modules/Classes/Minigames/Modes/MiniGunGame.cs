/*
 * ii's Stupid Menu  Modules/Classes/Minigames/Modes/MiniGunGame.cs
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

using UnityEngine;

namespace iiMenu.Modules.Classes.Minigames.Modes
{
    public sealed class MiniGunGame : MiniMode
    {
        private const float Cell = 6.5f;
        private const byte LastNote = MiniMatch.OwnNotes;
        private static readonly byte[][] ladders =
        {
            new[] { MiniArms.Minigun, MiniArms.Rifle, MiniArms.Shotgun, MiniArms.Plasma, MiniArms.Sniper, MiniArms.Pistol, MiniArms.Katana, MiniArms.Pan },
            new[] { MiniArms.Rocket, MiniArms.Minigun, MiniArms.Rifle, MiniArms.Shotgun, MiniArms.Smg, MiniArms.Plasma, MiniArms.Railgun, MiniArms.Sniper, MiniArms.Pistol, MiniArms.Axe, MiniArms.Bat, MiniArms.Pan },
            new[] { MiniArms.Rocket, MiniArms.Minigun, MiniArms.Rifle, MiniArms.Shotgun, MiniArms.GrenadeLauncher, MiniArms.Smg, MiniArms.Plasma, MiniArms.Tesla, MiniArms.Railgun, MiniArms.Sniper, MiniArms.Laser, MiniArms.Pistol, MiniArms.EnergySword, MiniArms.Axe, MiniArms.Katana, MiniArms.Bat, MiniArms.Pan }
        };
        private static readonly MiniOption[] options = { new MiniOption("Weapons", 1, "8", "12", "17") };

        private static readonly Color32 ground = new Color32(52, 55, 68, 255), line = new Color32(226, 190, 84, 255), steel = new Color32(96, 102, 118, 255), dark = new Color32(34, 36, 46, 255), pale = new Color32(214, 218, 226, 255), lamp = new Color32(255, 226, 168, 255), crate = new Color32(166, 118, 74, 255);
        private static readonly Color32[] paints = { new Color32(222, 86, 68, 255), new Color32(36, 150, 152, 255), new Color32(234, 168, 54, 255), new Color32(66, 98, 176, 255), new Color32(122, 168, 84, 255) };

        private (int, bool) said;
        private string text = "";

        private byte[] Ladder => ladders[Option(0)];

        public override string Name => "Gun Game";
        public override string Rules => "Every kill gives you the next weapon. A melee kill also takes one from the other. Get a kill with the last one to win.";
        public override MiniOption[] Options => options;
        public override int Least => 2;
        public override bool JoinsLate => true;
        public override float Length => 600f;

        #region Yard
        public override MiniArena Build(System.Random random, int players)
        {
            text = "";
            int cells = players <= 4 ? 3 : players <= 10 ? 4 : 5;
            float half = cells * Cell * 0.5f + 1.6f, edge = half + 0.4f;
            MiniArena arena = new MiniArena { floor = -4f, reach = half + 17f, height = 12f };
            arena.Box(Vector3.down * 0.5f, new Vector3(half * 2f + 1.6f, 1f, half * 2f + 1.6f), ground);

            for (int i = 0; i <= cells; i++)
                for (int j = 0; j <= cells; j++)
                {
                    Vector3 at = new Vector3((i - cells * 0.5f) * Cell, 0f, (j - cells * 0.5f) * Cell);
                    arena.spots.Add(at);
                    arena.Box(at + Vector3.up * 0.01f, new Vector3(0.9f, 0.03f, 0.12f), line, ghost: true).Box(at + Vector3.up * 0.015f, new Vector3(0.12f, 0.03f, 0.9f), line, ghost: true);
                }
            arena.spawns.AddRange(arena.spots);
            for (int i = arena.spawns.Count - 1; i > 0; i--)
            {
                int other = random.Next(i + 1);
                (arena.spawns[i], arena.spawns[other]) = (arena.spawns[other], arena.spawns[i]);
            }

            int first = random.Next(5);
            for (int i = 0; i < cells * cells; i++)
                Piece(arena, random, (first + i % cells + i / cells * 2) % 5, new Vector3((i % cells - (cells - 1) * 0.5f) * Cell, 0f, (i / cells - (cells - 1) * 0.5f) * Cell));

            int panels = cells * 2 + 2;
            for (int side = 0; side < 4; side++)
            {
                float yaw = side * 90f;
                arena.Box(Turn(new Vector3(0f, 0.25f, edge), yaw), new Vector3(half * 2f + 1.6f, 0.5f, 0.9f), dark, yaw)
                    .Box(Turn(new Vector3(0f, 4.1f, edge), yaw), new Vector3(half * 2f + 1.6f, 0.2f, 0.9f), pale, yaw);
                for (int i = 0; i < panels; i++)
                {
                    float wide = half * 2f / panels, x = (i + 0.5f) * wide - half;
                    arena.Box(Turn(new Vector3(x, 2.25f, edge), yaw), new Vector3(wide, 3.5f, 0.6f), paints[(i / 2 + side) % paints.Length], yaw)
                        .Box(Turn(new Vector3(x, 2.25f, edge - 0.33f), yaw), new Vector3(0.3f, 3.5f, 0.1f), steel, yaw);
                }
                arena.Box(Turn(new Vector3(half * 0.5f, 3.5f, edge - 0.55f), yaw), new Vector3(1.6f, 0.2f, 0.4f), lamp, yaw, true, true)
                    .Box(Turn(new Vector3(half * -0.5f, 3.5f, edge - 0.55f), yaw), new Vector3(1.6f, 0.2f, 0.4f), lamp, yaw, true, true);
            }
            arena.Box(new Vector3(0f, 5.2f, half + 8.1f), new Vector3(7.8f, 0.4f, 1f), steel);
            return arena.Stand(new Vector3(0f, 5f, half + 12f), 8f, 9f);
        }

        private static Vector3 Turn(Vector3 point, float yaw)
        {
            float angle = yaw * Mathf.Deg2Rad, sin = Mathf.Sin(angle), cos = Mathf.Cos(angle);
            return new Vector3(point.x * cos + point.z * sin, point.y, point.z * cos - point.x * sin);
        }

        // Everything stays within 2.35 m of the middle, so the lanes between are always free
        private static void Piece(MiniArena arena, System.Random random, int kind, Vector3 at)
        {
            float yaw = random.Next(4) * 90f;
            Color32 paint = paints[random.Next(paints.Length)], other = paints[random.Next(paints.Length)];
            void Part(float x, float y, float z, float width, float height, float depth, Color32 color, bool ghost = false, bool glow = false) =>
                arena.Box(at + Turn(new Vector3(x, y, z), yaw), new Vector3(width, height, depth), color, yaw, ghost, glow);
            void Ribs(float x, float y, float height)
            {
                for (int i = 0; i < 4; i++)
                    Part(x, y, i * 1.1f - 1.65f, 2.26f, height, 0.14f, steel);
            }
            void Crate(float x, float y, float z, float size)
            {
                Part(x, y + size * 0.5f, z, size, size, size, crate);
                Part(x, y + size * 0.5f, z, size + 0.04f, size * 0.16f, size + 0.04f, dark, true);
            }
            switch (kind)
            {
                case 0:
                    Part(-1.1f, 1.15f, 0f, 2.2f, 2.3f, 4.6f, paint);
                    Ribs(-1.1f, 1.1f, 2.12f);
                    Crate(0.65f, 0f, -1.3f, 1.15f);
                    arena.Round(at + Turn(new Vector3(1.4f, 0.5f, 1.3f), yaw), 0.75f, 1f, other);
                    break;
                case 1:
                    Part(-1.1f, 1.15f, 0f, 2.2f, 2.3f, 4.6f, paint);
                    Ribs(-1.1f, 1.1f, 2.12f);
                    Part(-1.1f, 3.25f, 1.1f, 2.1f, 1.9f, 2.3f, other);
                    Crate(0.65f, 0f, -0.2f, 1.15f);
                    Crate(0.65f, 0f, 1.1f, 1.15f);
                    Crate(0.62f, 1.15f, 1.1f, 1.05f);
                    Crate(-1.5f, 2.3f, -1.2f, 0.9f);
                    break;
                case 2:
                    Part(-1.25f, 1.15f, 0f, 0.15f, 2.3f, 4.6f, paint);
                    Part(1.25f, 1.15f, 0f, 0.15f, 2.3f, 4.6f, paint);
                    Part(0f, 2.37f, 0f, 2.65f, 0.14f, 4.6f, steel);
                    Part(0f, 2.2f, 0f, 0.3f, 0.1f, 2f, lamp, true, true);
                    Crate(1.9f, 0f, 0.6f, 1.1f);
                    Part(0f, 2.8f, 1.9f, 2.2f, 0.7f, 0.2f, other);
                    break;
                case 3:
                    Part(0f, 0.55f, 0f, 4.4f, 1.1f, 4.4f, steel);
                    Part(0f, 1.1f, 0f, 4.5f, 0.12f, 4.5f, line);
                    Part(1.3f, 1.55f, 2f, 1.6f, 0.8f, 0.3f, pale);
                    Part(-1.3f, 1.55f, -2f, 1.6f, 0.8f, 0.3f, pale);
                    Crate(-0.1f, 1.16f, 0.1f, 1.1f);
                    arena.Round(at + Turn(new Vector3(-1.5f, 1.65f, 1.4f), yaw), 0.75f, 1f, paint);
                    break;
                default:
                    Part(0f, 0.45f, 1.9f, 3.4f, 0.9f, 0.5f, pale);
                    Part(0f, 0.45f, -1.9f, 3.4f, 0.9f, 0.5f, pale);
                    arena.Round(at + Vector3.up * 2.4f, 0.45f, 4.8f, dark)
                        .Round(at + Vector3.up * 0.3f, 1.5f, 0.6f, steel, MiniShape.Hex)
                        .Round(at + Vector3.up * 4.9f, 1.3f, 0.3f, lamp, MiniShape.Hex, true, true)
                        .Round(at + Turn(new Vector3(1.6f, 0.5f, 0.2f), yaw), 0.75f, 1f, paint)
                        .Round(at + Turn(new Vector3(-1.5f, 0.5f, -0.5f), yaw), 0.75f, 1f, other);
                    break;
            }
        }
        #endregion

        #region Rules
        public override void Begin()
        {
            foreach (MiniPlayer player in Match.Roster)
                if (player.playing)
                    Spawned(player);
        }

        public override void Spawned(MiniPlayer player) => Match.Arm(player, Ladder[Step(player)]);

        private int Step(MiniPlayer player) => Mathf.Clamp(player.points, 0, Ladder.Length - 1);

        public override void Tick(float delta)
        {
            foreach (MiniPlayer player in Match.Roster)
                if (player.Bot && player.In && Match.Phase == MiniPhase.Playing)
                    Match.Fight(player, delta);
        }

        // Bots shoot fast weapons one bullet at a time
        public override void Hurt(MiniPlayer target, MiniPlayer from, float damage) => Match.Damage(target, from, from.Bot ? Mathf.Max(damage, 14f) : damage);

        public override void Killed(MiniPlayer target, MiniPlayer from)
        {
            Match.Down(target, from, 3f);
            if (from == null || Match.Phase != MiniPhase.Playing)
                return;
            if (MiniArms.Of(from.weapon).melee && target.points > 0)
                Match.Score(target, -1);
            Match.Score(from, 1);
            if (from.points >= Ladder.Length)
            {
                Match.EndRound(from);
                return;
            }
            Spawned(from);
            if (from.points == Ladder.Length - 1)
                Match.Note(LastNote, from.actor);
        }

        public override void Fell(MiniPlayer player) => Match.Down(player, null, 3f);
        #endregion

        #region Shown
        public override string Status(MiniPlayer me)
        {
            int step = me != null ? Step(me) : 0;
            if (me == null)
                foreach (MiniPlayer player in Match.Roster)
                    step = Mathf.Max(step, player.playing ? Step(player) : 0);
            if (said == (step, me != null) && text.Length > 0)
                return text;
            said = (step, me != null);
            string now = MiniArms.Of(Ladder[step]).name, next = step + 1 < Ladder.Length ? $", next {MiniArms.Of(Ladder[step + 1]).name}" : ", the last one";
            return text = me == null ? $"Best is at {step + 1}/{Ladder.Length}, {now}" : $"{now} {step + 1}/{Ladder.Length}{next}";
        }

        public override string Note(byte code, string a, string b, int number) => code == LastNote ? $"{a} has the last weapon" : null;
        public override string NoteSound(byte code) => code == LastNote ? "beep" : null;
        #endregion
    }
}
