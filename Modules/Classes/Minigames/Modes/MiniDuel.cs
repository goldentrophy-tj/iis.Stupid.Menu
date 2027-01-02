/*
 * ii's Stupid Menu  Modules/Classes/Minigames/Modes/MiniDuel.cs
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
    public sealed class MiniDuel : MiniMode
    {
        private const float Ready = 3f, Rest = 2.5f, FightTime = 60f;
        private static readonly int[] goals = { 2, 3, 5, 10 };
        private static readonly byte[] weapons = { 0, MiniArms.Pistol, MiniArms.Rifle, MiniArms.Shotgun, MiniArms.Sniper, MiniArms.Plasma, MiniArms.Rocket, MiniArms.Katana, MiniArms.Axe, MiniArms.Bat, MiniArms.EnergySword, MiniArms.Pan };
        private static readonly MiniOption[] options =
        {
            new MiniOption("Wins", 1, "2", "3", "5", "10"),
            new MiniOption("Weapon", 0, "Random", "Pistol", "Rifle", "Shotgun", "Sniper", "Plasma Blaster", "Rocket Launcher", "Katana", "Axe", "Bat", "Energy Sword", "Frying Pan")
        };
        private static readonly string[] counts = { "Fight", "1", "2", "3" };

        private static readonly Color32 wood = new Color32(176, 122, 74, 255), darkWood = new Color32(104, 64, 42, 255), red = new Color32(188, 48, 46, 255), mat = new Color32(206, 190, 142, 255), cream = new Color32(240, 232, 212, 255), rock = new Color32(106, 104, 116, 255), lamp = new Color32(255, 206, 120, 255), moss = new Color32(94, 130, 84, 255);

        /// <summary>The first two fight, the others wait for their turn.</summary>
        private readonly List<int> line = new List<int>();
        /// <summary>On the clock of the match. nextAt is 0 while there is a fight.</summary>
        private float startAt, nextAt;
        private (int, int, int) said;
        private string text = "";

        public override string Name => "Duel";
        public override string Rules => "Two fight and the others watch. The winner stays and the loser goes to the back of the line.";
        public override MiniOption[] Options => options;
        public override int Least => 2;
        public override bool JoinsLate => true;
        public override float Length => 900f;

        #region Dojo
        public override MiniArena Build(System.Random random, int players)
        {
            text = "";
            MiniArena arena = new MiniArena { floor = -5f, reach = 27f, height = 10f };
            arena.Round(Vector3.down * 0.4f, 18f, 0.8f, wood).Round(Vector3.down * 0.5f, 18.8f, 0.6f, darkWood).Round(Vector3.up * 0.01f, 14.6f, 0.06f, mat).Round(Vector3.up * 0.02f, 6f, 0.08f, red).Round(Vector3.up * 0.03f, 5.4f, 0.1f, mat)
                .Round(Vector3.down * 1.9f, 15f, 2.4f, rock, MiniShape.Hex).Round(Vector3.down * 4.2f, 10f, 2.4f, moss, MiniShape.Hex).Round(Vector3.down * 6.4f, 5f, 2.4f, rock, MiniShape.Hex);
            for (int i = 0; i < 12; i++)
            {
                Vector3 foot = Turn(Vector3.forward * 8.7f, i * 30f + 15f);
                arena.Box(foot + Vector3.up * 0.6f, new Vector3(0.35f, 1.2f, 0.35f), darkWood, i * 30f + 15f)
                    .Box(foot + Vector3.up * 1.4f, new Vector3(0.45f, 0.4f, 0.45f), lamp, i * 30f + 15f, true, true)
                    .Box(foot + Vector3.up * 1.66f, new Vector3(0.7f, 0.12f, 0.7f), red, i * 30f + 15f);
            }
            for (int side = -1; side < 2; side += 2)
            {
                arena.Round(new Vector3(side * 2.2f, 2f, -8.3f), 0.45f, 4f, red).Round(new Vector3(side * 2.2f, 0.2f, -8.3f), 0.7f, 0.4f, darkWood)
                    .Box(new Vector3(side * 3.35f, 4.2f, -8.3f), new Vector3(0.3f, 0.7f, 0.5f), darkWood);
                arena.spawns.Add(new Vector3(side * 6.9f, 0.04f, 0f));
            }
            arena.Box(new Vector3(0f, 3.1f, -8.3f), new Vector3(5f, 0.3f, 0.35f), red).Box(new Vector3(0f, 4f, -8.3f), new Vector3(6.6f, 0.35f, 0.5f), red).Box(new Vector3(0f, 4.24f, -8.3f), new Vector3(7f, 0.14f, 0.7f), darkWood);

            // The same for both, turned half around
            bool screen = random.Next(2) == 0;
            float tilt = (float)random.NextDouble() * 50f - 25f;
            arena.Box(Vector3.up * 0.9f, new Vector3(0.35f, 1.7f, screen ? 3.2f : 2f), cream, tilt).Box(Vector3.up * 1.8f, new Vector3(0.45f, 0.14f, screen ? 3.4f : 2.2f), darkWood, tilt).Box(Vector3.up * 0.2f, new Vector3(0.45f, 0.3f, screen ? 3.4f : 2.2f), darkWood, tilt);
            for (int i = 0; i < 2; i++)
            {
                Vector3 at = Turn(new Vector3(3.6f, 0f, 0f), 50f + i * 90f + (float)random.NextDouble() * 20f - 10f);
                int kind = random.Next(3);
                for (int side = 0; side < 2; side++)
                {
                    Cover(arena, kind, side == 0 ? at : new Vector3(-at.x, 0f, -at.z), tilt + i * 70f);
                    arena.spots.Add((side == 0 ? 1f : -1f) * at * 1.75f + Vector3.up * 0.04f);
                }
            }
            arena.spots.AddRange(arena.spawns);
            arena.spots.Add(new Vector3(0f, 0.04f, 3.2f));
            arena.spots.Add(new Vector3(0f, 0.04f, -3.2f));
            arena.Box(new Vector3(0f, 3.2f, 18.1f), new Vector3(7.8f, 0.4f, 1f), wood);
            return arena.Stand(new Vector3(0f, 3f, 22f), 8f, 9f);
        }

        private static Vector3 Turn(Vector3 point, float yaw)
        {
            float angle = yaw * Mathf.Deg2Rad, sin = Mathf.Sin(angle), cos = Mathf.Cos(angle);
            return new Vector3(point.x * cos + point.z * sin, point.y, point.z * cos - point.x * sin);
        }

        private static void Cover(MiniArena arena, int kind, Vector3 at, float yaw)
        {
            if (kind == 0)
                arena.Round(at + Vector3.up * 1.3f, 0.8f, 2.6f, red).Round(at + Vector3.up * 0.2f, 1.2f, 0.4f, darkWood).Round(at + Vector3.up * 2.7f, 1.1f, 0.2f, darkWood);
            else if (kind == 1)
                arena.Box(at + Vector3.up * 0.55f, new Vector3(2f, 1.1f, 0.5f), wood, yaw).Box(at + Vector3.up * 1.14f, new Vector3(2.2f, 0.12f, 0.7f), red, yaw);
            else
                arena.Box(at + Vector3.up * 0.5f, new Vector3(1.1f, 1f, 1.1f), wood, yaw).Box(at + Vector3.up * 0.5f, new Vector3(1.14f, 0.2f, 1.14f), darkWood, yaw).Round(at + Vector3.up * 1.3f, 0.8f, 0.6f, cream);
        }
        #endregion

        #region Rules
        public override void Begin()
        {
            line.Clear();
            foreach (MiniPlayer player in Match.Roster)
                if (player.playing)
                {
                    line.Insert(Match.Random.Next(line.Count + 1), player.actor);
                    Bench(player);
                }
            Next(0f);
        }

        // Out of the fight, but not out of the round
        private void Bench(MiniPlayer player)
        {
            player.alive = false;
            player.health = player.shield = player.back = 0f;
            Match.Arm(player, MiniArms.None);
            Match.Put(player, Arena.stand + new Vector3(player.number % 5 * 1.2f - 2.4f, 0f, player.number / 5 % 8 * 0.9f - 2.4f));
        }

        private void Next(float ready)
        {
            nextAt = 0f;
            startAt = Match.Clock + ready;
            byte weapon = weapons[Option(1) > 0 ? Option(1) : Match.Random.Next(1, weapons.Length)];
            for (int i = 0; i < 2; i++)
            {
                MiniPlayer player = Fighter(i);
                if (player == null)
                    continue;
                player.alive = true;
                player.health = 100f;
                player.shield = player.back = 0f;
                Match.Arm(player, weapon);
                Match.Put(player, Arena.spawns[i]);
            }
            Match.Changed();
        }

        private MiniPlayer Fighter(int index) => index < line.Count ? Match.Find(line[index]) : null;

        public override void Tick(float delta)
        {
            if (line.Count < 2)
            {
                Match.EndRound(Fighter(0));
                return;
            }
            if (nextAt > 0f)
            {
                if (Match.Clock >= nextAt)
                    Next(Ready);
                return;
            }
            MiniPlayer one = Fighter(0), two = Fighter(1);
            if (one == null || two == null || !one.In || !two.In)
            {
                Next(Ready);
                return;
            }
            if (Match.Clock < startAt)
                return;
            if (Match.Clock > startAt + FightTime)
            {
                Killed(one.health > two.health ? two : one, null);
                return;
            }
            for (int i = 0; i < 2; i++)
            {
                MiniPlayer player = i == 0 ? one : two;
                if (player.Bot && player.In && nextAt == 0f && Match.Phase == MiniPhase.Playing)
                    Match.Fight(player, delta);
            }
        }

        public override bool CanHit(MiniPlayer target, MiniPlayer from) => nextAt == 0f && Match.Clock >= startAt;

        public override void Killed(MiniPlayer target, MiniPlayer from)
        {
            if (nextAt > 0f || target.actor != line[0] && target.actor != line[1])
                return;
            MiniPlayer winner = Fighter(target.actor == line[0] ? 1 : 0);
            Match.Out(target, from);
            line.Remove(target.actor);
            line.Add(target.actor);
            Won(winner);
        }

        private void Won(MiniPlayer winner)
        {
            nextAt = Match.Clock + Rest;
            Match.Score(winner, 1);
            if (winner.points >= goals[Option(0)])
                Match.EndRound(winner);
        }

        public override void Fell(MiniPlayer player)
        {
            if (nextAt > 0f || Match.Clock < startAt)
                Match.Put(player, Arena.spawns[player.actor == line[0] ? 0 : 1]);
            else
                Killed(player, null);
        }

        public override void Gone(MiniPlayer player) => Drop(line.IndexOf(player.actor));

        public override void TakeOver()
        {
            for (int i = line.Count - 1; i >= 0; i--)
                if (Match.Find(line[i]) == null)
                    Drop(i);
        }

        private void Drop(int place)
        {
            if (place < 0)
                return;
            line.RemoveAt(place);
            Match.Changed();
            if (place > 1 || nextAt > 0f)
                return;
            if (Match.Phase == MiniPhase.Countdown)
                Next(0f);
            else if (Match.Phase == MiniPhase.Playing && line.Count > 0)
                Won(Fighter(0));
        }

        public override void Spawned(MiniPlayer player)
        {
            line.Remove(player.actor);
            line.Add(player.actor);
            Bench(player);
        }
        #endregion

        #region Shown
        public override void Write(BinaryWriter writer)
        {
            writer.Write(startAt);
            writer.Write(nextAt);
            writer.Write((byte)line.Count);
            foreach (int actor in line)
                writer.Write((ushort)actor);
        }

        public override void Read(BinaryReader reader)
        {
            float start = reader.ReadSingle(), next = reader.ReadSingle();
            int count = reader.ReadByte();
            MiniMatch.Check(start >= 0f && start < 36010f && next >= 0f && next < 36010f && count <= MiniMatch.MostPlayers + MiniMatch.MostBots);
            line.Clear();
            for (int i = 0; i < count; i++)
                line.Add(reader.ReadUInt16());
            startAt = start;
            nextAt = next;
        }

        public override bool Held(MiniPlayer player) => player.In && nextAt == 0f && Match.Clock < startAt;

        public override string Shout(MiniPlayer me) => me != null && me.playing && !me.alive ? "Wait for your turn" : me == null || !me.In || nextAt > 0f || Match.Clock > startAt + 1f || Match.Phase != MiniPhase.Playing ? null : counts[Mathf.Clamp(Mathf.CeilToInt(startAt - Match.Clock), 0, 3)];

        public override string Status(MiniPlayer me)
        {
            int place = me == null ? -1 : line.IndexOf(me.actor);
            (int, int, int) now = (place, me?.points ?? 0, nextAt > 0f ? 1 : 0);
            if (now == said && text.Length > 0)
                return text;
            said = now;
            string wins = $"{now.Item2}/{goals[Option(0)]} wins";
            return text = place < 0 ? "Two fight, the winner stays" : nextAt > 0f ? $"{wins}, next fight soon" : place < 2 ? $"{wins}, your fight" : place == 2 ? $"{wins}, you are next" : $"{wins}, number {place - 1} in line";
        }
        #endregion
    }
}
