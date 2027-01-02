/*
 * ii's Stupid Menu  Modules/Classes/Minigames/Modes/MiniJuggernaut.cs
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
    public sealed class MiniJuggernaut : MiniMode
    {
        private const byte Hunter = 1, Big = 2, CrownNote = MiniMatch.OwnNotes;
        private const int ForBig = 3;
        private static readonly int[] goals = { 10, 20, 30, 50 };
        private static readonly float[] strengths = { 0.6f, 1f, 1.6f };
        private static readonly byte[] bigWeapons = { MiniArms.Minigun, MiniArms.Rocket, MiniArms.GrenadeLauncher, MiniArms.Railgun, MiniArms.EnergySword };
        private static readonly byte[] weapons = { MiniArms.Pistol, MiniArms.Smg, MiniArms.Rifle, MiniArms.Shotgun, MiniArms.Bat };
        private static readonly MiniOption[] options =
        {
            new MiniOption("Points", 1, "10", "20", "30", "50"),
            new MiniOption("Juggernaut health", 1, "Low", "Normal", "High"),
            new MiniOption("Juggernaut weapon", 0, "Minigun", "Rocket Launcher", "Grenade Launcher", "Railgun", "Energy Sword"),
            new MiniOption("Hunter weapon", 0, "Pistol", "SMG", "Rifle", "Shotgun", "Bat")
        };

        private static readonly Color32 basalt = new Color32(58, 52, 60, 255), black = new Color32(38, 34, 42, 255), steel = new Color32(104, 108, 122, 255), pale = new Color32(158, 160, 170, 255), red = new Color32(176, 54, 42, 255), hot = new Color32(255, 128, 44, 255), yellow = new Color32(240, 184, 62, 255);

        private (int, int, bool) said;
        private string text = "";

        public override string Name => "Juggernaut";
        public override string Rules => $"Hunt the juggernaut together. Who kills it gets {ForBig} points and becomes it, and it gets a point for every kill.";
        public override MiniOption[] Options => options;
        public override int Least => 2;
        public override bool JoinsLate => true;
        public override float Length => 480f;

        #region Foundry
        public override MiniArena Build(System.Random random, int players)
        {
            text = "";
            float size = 20f + Mathf.Min(players, 20) * 0.35f;
            MiniArena arena = new MiniArena { floor = -4f, reach = size + 17f, height = 14f };
            arena.Round(Vector3.down * 0.5f, size * 2f + 1f, 1f, basalt).Round(Vector3.down * 1.4f, size * 2f - 2f, 1f, black);

            for (int i = 0; i < 24; i++)
            {
                float yaw = i * 15f;
                Vector3 way = Turn(Vector3.forward, yaw);
                arena.Box(way * size + Vector3.up * 1.7f, new Vector3(size * 0.265f, 3.4f, 0.8f), i % 2 == 0 ? steel : black, yaw)
                    .Box(way * size + Vector3.up * 3.5f, new Vector3(size * 0.27f, 0.3f, 1f), red, yaw);
                if (i % 2 == 0)
                    arena.Box(way * (size - 0.42f) + Vector3.up * 2f, new Vector3(0.25f, 2.2f, 0.12f), hot, yaw, true, true);
            }

            arena.Round(Vector3.up * 0.55f, 8f, 1.1f, steel, MiniShape.Hex).Round(Vector3.up * 1.05f, 8.1f, 0.14f, yellow, MiniShape.Hex)
                .Round(Vector3.up * 1.6f, 4.8f, 1.2f, black, MiniShape.Hex).Round(Vector3.up * 1.9f, 4.86f, 0.2f, hot, MiniShape.Hex, true, true)
                .Round(Vector3.up * 5f, 1.8f, 6f, steel).Round(Vector3.up * 4f, 1.9f, 0.3f, hot, ghost: true, glow: true).Round(Vector3.up * 6f, 1.9f, 0.3f, hot, ghost: true, glow: true)
                .Round(Vector3.up * 8.1f, 2.4f, 0.4f, red);

            float turn = (float)random.NextDouble() * 360f;
            int first = random.Next(3);
            for (int i = 0; i < 6; i++)
            {
                float yaw = turn + i * 60f;
                Sector(arena, (first + i) % 3, Turn(Vector3.forward * size * 0.56f, yaw), yaw);
                for (int n = 0; n < 5; n++)
                    arena.Box(Turn(new Vector3(Mathf.Sin(n * 2f) * 0.35f, 0.01f, size * (0.27f + n * 0.13f)), yaw + 30f), new Vector3(0.22f, 0.05f, size * 0.12f), hot, yaw + 30f + (n % 2 * 24f - 12f), true, true);
                Vector3 cover = Turn(Vector3.forward * size * (0.4f + (float)random.NextDouble() * 0.15f), yaw + 30f);
                arena.Box(cover + Vector3.up * 0.5f, new Vector3(2.2f, 1f, 0.7f), pale, yaw + 30f).Box(cover + Vector3.up * 1.05f, new Vector3(2.3f, 0.14f, 0.8f), red, yaw + 30f);
                Vector3 barrel = Turn(new Vector3((float)random.NextDouble() * 3f - 1.5f, 0.5f, size * 0.74f), yaw + 30f);
                arena.Round(barrel, 0.8f, 1f, i % 2 == 0 ? yellow : red).Round(barrel + Vector3.up * 0.1f, 0.84f, 0.14f, black);
                arena.spots.Add(Turn(Vector3.forward * size * 0.3f, yaw));
                arena.spots.Add(Turn(Vector3.forward * size * 0.64f, yaw + 30f));
            }
            arena.Ring(Mathf.Max(players, 12), size - 2.2f, 0f, turn * Mathf.Deg2Rad);
            for (int i = 0; i < arena.spawns.Count; i += 2)
                arena.spots.Add(arena.spawns[i]);
            arena.Box(new Vector3(0f, 5.2f, size + 8.1f), new Vector3(7.8f, 0.4f, 1f), steel);
            return arena.Stand(new Vector3(0f, 5f, size + 12f), 8f, 9f);
        }

        private static Vector3 Turn(Vector3 point, float yaw)
        {
            float angle = yaw * Mathf.Deg2Rad, sin = Mathf.Sin(angle), cos = Mathf.Cos(angle);
            return new Vector3(point.x * cos + point.z * sin, point.y, point.z * cos - point.x * sin);
        }

        private static void Sector(MiniArena arena, int kind, Vector3 at, float yaw)
        {
            void Part(float x, float y, float z, float width, float height, float depth, Color32 color, bool glow = false) => arena.Box(at + Turn(new Vector3(x, y, z), yaw), new Vector3(width, height, depth), color, yaw, glow, glow);
            switch (kind)
            {
                case 0:
                    Part(0f, 0.55f, 0f, 6f, 1.1f, 4.2f, steel);
                    Part(0f, 1.05f, 0f, 6.1f, 0.14f, 4.3f, yellow);
                    Part(0f, 1.66f, 1f, 3f, 1.1f, 2f, black);
                    Part(0f, 2.14f, 1f, 3.1f, 0.14f, 2.1f, red);
                    Part(-2f, 1.45f, -1.9f, 1.8f, 0.7f, 0.3f, pale);
                    Part(2f, 1.45f, -1.9f, 1.8f, 0.7f, 0.3f, pale);
                    Part(0f, 0.6f, -2.16f, 2f, 0.4f, 0.06f, hot, true);
                    break;
                case 1:
                    for (int side = -1; side < 2; side += 2)
                    {
                        Vector3 foot = at + Turn(new Vector3(side * 2.4f, 0f, 0f), yaw);
                        arena.Round(foot + Vector3.up * 2.4f, 1.3f, 4.8f, steel).Round(foot + Vector3.up * 0.3f, 1.8f, 0.6f, black, MiniShape.Hex)
                            .Round(foot + Vector3.up * 3f, 1.36f, 0.25f, hot, ghost: true, glow: true).Round(foot + Vector3.up * 4.9f, 1.7f, 0.3f, red);
                    }
                    Part(0f, 0.9f, 0f, 3.6f, 1.8f, 0.5f, black);
                    Part(0f, 1.86f, 0f, 3.6f, 0.14f, 0.6f, red);
                    Part(0.8f, 0.5f, -1.1f, 1f, 1f, 1f, pale);
                    break;
                default:
                    for (int side = -1; side < 2; side += 2)
                    {
                        Part(side * 2.3f, 1f, 0f, 1.1f, 2f, 1.5f, black);
                        Part(side * 3.25f, 0.5f, 0f, 0.8f, 1f, 1.5f, steel);
                        Part(side * 2.3f, 1.3f, -0.78f, 0.5f, 0.3f, 0.06f, hot, true);
                    }
                    Part(0f, 2.1f, 0f, 5.8f, 0.2f, 1.7f, steel);
                    Part(0f, 2.45f, -0.75f, 2.6f, 0.5f, 0.2f, yellow);
                    Part(0f, 2.45f, 0.75f, 2.6f, 0.5f, 0.2f, yellow);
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
            CrownAny();
        }

        public override void Spawned(MiniPlayer player)
        {
            player.team = Hunter;
            Match.Arm(player, weapons[Option(3)]);
        }

        public override void Tick(float delta)
        {
            MiniPlayer big = Juggernaut();
            if (big == null)
                CrownAny();
            foreach (MiniPlayer player in Match.Roster)
                if (player.Bot && player.In && Match.Phase == MiniPhase.Playing)
                    Match.Fight(player, delta, player.team == Big ? 0.5f : 0.3f);
        }

        private MiniPlayer Juggernaut()
        {
            foreach (MiniPlayer player in Match.Roster)
                if (player.In && player.team == Big)
                    return player;
            return null;
        }

        private void CrownAny()
        {
            int pick = Match.Random.Next(Mathf.Max(1, Match.CountIn));
            foreach (MiniPlayer player in Match.Roster)
                if (player.In && pick-- == 0)
                {
                    Crown(player);
                    return;
                }
        }

        private void Crown(MiniPlayer player)
        {
            player.team = Big;
            player.health = (200f + 110f * (Match.CountPlaying - 1)) * strengths[Option(1)];
            Match.Arm(player, bigWeapons[Option(2)]);
            Match.Note(CrownNote, player.actor);
            Match.Changed();
        }

        public override void Hurt(MiniPlayer target, MiniPlayer from, float damage) => Match.Damage(target, from, !from.Bot ? damage : from.team == Big ? Mathf.Max(damage, 24f) * 1.5f : Mathf.Max(damage, 14f));

        public override void Killed(MiniPlayer target, MiniPlayer from)
        {
            bool big = target.team == Big;
            target.team = Hunter;
            Match.Down(target, from, 3f);
            if (from == null)
                return;
            Match.Score(from, big ? ForBig : 1);
            if (from.points >= goals[Option(0)])
                Match.EndRound(from);
            else if (big && from.In)
                Crown(from);
        }

        public override void Fell(MiniPlayer player) => Killed(player, null);
        #endregion

        #region Shown
        public override bool Mark(MiniPlayer player, out Color32 color)
        {
            color = hot;
            return player.In && player.team == Big;
        }

        public override string Status(MiniPlayer me)
        {
            MiniPlayer big = Juggernaut();
            (int, int, bool) now = (me?.points ?? -1, big != null ? Mathf.CeilToInt(big.health) : 0, big != null && big == me);
            if (now == said && text.Length > 0)
                return text;
            said = now;
            return text = (me == null ? "" : $"{me.points}/{goals[Option(0)]}, ") + (now.Item3 ? $"you are it, {now.Item2} health" : big == null ? "no juggernaut" : $"juggernaut has {now.Item2} health");
        }

        public override string Note(byte code, string a, string b, int number) => code == CrownNote ? $"{a} is the juggernaut" : null;
        public override string NoteSound(byte code) => code == CrownNote ? "roar" : null;
        #endregion
    }
}
