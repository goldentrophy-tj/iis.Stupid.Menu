/*
 * ii's Stupid Menu  Modules/Classes/Minigames/Modes/MiniHorde.cs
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
using System.Linq;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minigames.Modes
{
    public sealed class MiniHorde : MiniMode
    {
        private const byte Zombie = 0, Brute = 3, Survived = MiniMatch.OwnNotes, Reached = MiniMatch.OwnNotes + 1;
        private const float Half = 17f, Break = 14f;
        private const int MostAlive = 24, Heals = 10;

        // A weapon shows up from this wave on
        private static readonly (byte weapon, int wave)[] arms =
        {
            (MiniArms.Smg, 1), (MiniArms.Bat, 1), (MiniArms.Shotgun, 2), (MiniArms.Katana, 3), (MiniArms.Rifle, 3), (MiniArms.Axe, 4),
            (MiniArms.Plasma, 5), (MiniArms.Tesla, 6), (MiniArms.GrenadeLauncher, 6), (MiniArms.Minigun, 8), (MiniArms.Rocket, 8), (MiniArms.EnergySword, 9)
        };
        private static readonly int[] starts = { 1, 5, 10 };
        private static readonly float[] strengths = { 0.7f, 1f, 1.4f };

        public override string Name => "Horde Survival";
        public override string Rules => "Hold out together against waves of zombies. Grab better weapons between waves, and whoever is down comes back with the next one.";
        private static readonly MiniOption[] options =
        {
            new MiniOption("First wave", 0, "1", "5", "10"),
            new MiniOption("Difficulty", 1, "Easy", "Normal", "Hard")
        };
        public override MiniOption[] Options => options;
        public override bool JoinsLate => true;
        public override float Length => 3600f;

        private int wave, left, shownPickups;
        private bool resting;
        private float changedAt;
        private ushort nextId;
        private readonly Dictionary<ushort, float> healths = new Dictionary<ushort, float>();

        // Only the host uses these
        private float spawnAt;
        private static readonly MiniPlayer aim = new MiniPlayer();

        /// <summary>A bot does less than a person, so it brings fewer zombies.</summary>
        private float Crowd => Match.Roster.Sum(player => !player.playing ? 0f : player.Bot ? 0.4f : 1f);
        private float Strength => strengths[Option(1)];
        private static Vector3 Gate(int gate)
        {
            float along = gate % 2 == 0 ? -8f : 8f, away = gate % 4 < 2 ? Half - 1.2f : 1.2f - Half;
            return gate < 4 ? new Vector3(along, 0f, away) : new Vector3(away, 0f, along);
        }

        public override MiniArena Build(System.Random random, int players)
        {
            MiniArena arena = new MiniArena { floor = -6f, reach = 29f, height = 12f };
            Color32 moss = new Color32(54, 68, 50, 255), grass = new Color32(66, 84, 56, 255), mud = new Color32(72, 60, 46, 255), plank = new Color32(104, 78, 54, 255), beam = new Color32(74, 54, 40, 255), sand = new Color32(176, 154, 108, 255), sack = new Color32(154, 132, 90, 255), rust = new Color32(158, 84, 46, 255), rustDark = new Color32(122, 62, 38, 255), stone = new Color32(128, 134, 136, 255), stoneDark = new Color32(98, 104, 108, 255), lamp = new Color32(255, 190, 96, 255), red = new Color32(255, 66, 46, 255), black = new Color32(20, 18, 22, 255);
            float Roll(float from, float to) => from + (float)random.NextDouble() * (to - from);

            arena.Box(Vector3.down * 0.5f, new Vector3(Half * 2f + 1f, 1f, Half * 2f + 1f), moss);
            for (int i = 0; i < 16; i++)
                arena.Box(new Vector3(Roll(-14f, 14f), 0.005f + i * 0.004f, Roll(-14f, 14f)), new Vector3(Roll(2f, 6f), 0.01f, Roll(2f, 6f)), i % 3 == 0 ? mud : grass, 0f, true);

            for (int side = 0; side < 4; side++)
            {
                Vector3 way = side == 0 ? Vector3.forward : side == 1 ? Vector3.back : side == 2 ? Vector3.right : Vector3.left, across = new Vector3(way.z, 0f, -way.x);
                Vector3 Size(float wide, float high, float deep) => side < 2 ? new Vector3(wide, high, deep) : new Vector3(deep, high, wide);
                arena.Box(way * Half + Vector3.up * 2.2f, Size(Half * 2f + 1f, 4.4f, 0.8f), plank);
                arena.Box(way * Half + Vector3.up * 4.5f, Size(Half * 2f + 1.3f, 0.25f, 1.1f), beam);
                arena.Box(way * (Half - 0.45f) + Vector3.up * 1f, Size(Half * 2f, 0.3f, 0.15f), beam, 0f, true);
                for (int i = -3; i <= 3; i++)
                    arena.Box(way * (Half - 0.42f) + across * (i * 5.3f) + Vector3.up * 2.2f, Size(0.45f, 4.4f, 0.2f), beam, 0f, true);
                foreach (float along in new[] { -8f, 8f })
                {
                    Vector3 gate = way * (Half - 0.46f) + across * along;
                    arena.Box(gate + Vector3.up * 1.35f, Size(2.6f, 2.7f, 0.25f), black, 0f, true).Box(gate + Vector3.up * 2.8f, Size(3f, 0.25f, 0.4f), rustDark, 0f, true).Box(gate + Vector3.up * 3.2f, Size(0.9f, 0.3f, 0.35f), red, 0f, true, true);
                    arena.Box(gate + across * 1.4f + Vector3.up * 1.35f, Size(0.25f, 2.7f, 0.4f), rustDark, 0f, true).Box(gate - across * 1.4f + Vector3.up * 1.35f, Size(0.25f, 2.7f, 0.4f), rustDark, 0f, true);
                }
            }

            // Dead trees and a moon outside
            for (int i = 0; i < 14; i++)
            {
                float angle = i * Mathf.PI / 7f + Roll(-0.15f, 0.15f), away = Roll(26f, 29f), high = Roll(6f, 10f);
                Vector3 root = new Vector3(Mathf.Sin(angle) * away, 0f, Mathf.Cos(angle) * away);
                arena.Round(root + Vector3.up * (high * 0.5f - 1f), 0.8f, high, beam, MiniShape.Hex, true).Box(root + Vector3.up * (high - 2.5f), new Vector3(3f, 0.25f, 0.25f), beam, Roll(0f, 180f), true).Box(root + Vector3.up * (high - 3.6f), new Vector3(0.25f, 0.25f, 2.4f), beam, Roll(0f, 180f), true);
            }
            arena.Box(new Vector3(20f, 11f, 21f), new Vector3(2.4f, 2.4f, 0.3f), new Color32(236, 236, 214, 255), 45f, true, true);

            List<Vector3> used = new List<Vector3>();
            bool Free(float size, out Vector3 at)
            {
                for (int tries = 0; tries < 60; tries++)
                {
                    float angle = Roll(0f, Mathf.PI * 2f);
                    at = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * Roll(7f + size, 20f);
                    if (Mathf.Max(Mathf.Abs(at.x), Mathf.Abs(at.z)) > Half - 1.8f - size)
                        continue;
                    bool good = true;
                    foreach (Vector3 other in used)
                        good &= new Vector2(other.x - at.x, other.z - at.z).magnitude > other.y + size + 1f;
                    for (int gate = 0; gate < 8; gate++)
                        good &= (Gate(gate) - at).magnitude > size + 2f;
                    if (!good)
                        continue;
                    used.Add(new Vector3(at.x, size, at.z));
                    return true;
                }
                at = default;
                return false;
            }

            // Everything to stand on goes up in steps the zombies can hop too
            for (int i = 0; i < 3; i++)
            {
                if (!Free(3.3f, out Vector3 at))
                    continue;
                arena.Box(at + Vector3.up * 0.5f, new Vector3(5.2f, 1f, 5.2f), rust).Box(at + Vector3.up * 1f, new Vector3(5.3f, 0.12f, 5.3f), rustDark).Box(at + Vector3.up * 1.5f, new Vector3(2.8f, 1.1f, 2.8f), stoneDark).Box(at + Vector3.up * 2.06f, new Vector3(3f, 0.12f, 3f), stone);
                for (int rib = -2; rib <= 2; rib++)
                    arena.Box(at + new Vector3(rib * 1.1f, 0.47f, 0f), new Vector3(0.15f, 0.9f, 5.28f), rustDark, 0f, true);
                arena.Round(at + Vector3.up * 2.9f, 0.16f, 1.6f, beam, MiniShape.Round, true).Box(at + new Vector3(0.45f, 3.4f, 0f), new Vector3(0.9f, 0.55f, 0.06f), red, 0f, true);
            }
            for (int i = 0; i < 7; i++)
                if (Free(1.7f, out Vector3 at))
                {
                    float yaw = Roll(0f, 180f);
                    for (int row = 0; row < 3; row++)
                        arena.Box(at + Vector3.up * (0.17f + row * 0.33f), new Vector3(3.1f - row * 0.25f, 0.33f, 0.8f - row * 0.1f), row == 1 ? sack : sand, yaw);
                }
            for (int i = 0; i < 7; i++)
                if (Free(1.1f, out Vector3 at))
                {
                    float yaw = Roll(0f, 90f);
                    arena.Box(at + Vector3.up * 0.55f, new Vector3(1.1f, 1.1f, 1.1f), plank, yaw).Box(at + Vector3.up * 0.2f, new Vector3(1.16f, 0.14f, 1.16f), beam, yaw).Box(at + Vector3.up * 0.9f, new Vector3(1.16f, 0.14f, 1.16f), beam, yaw);
                }
            for (int i = 0; i < 6; i++)
                if (Free(0.8f, out Vector3 at))
                    arena.Round(at + Vector3.up * 0.3f, 1.2f, 0.6f, stoneDark).Round(at + Vector3.up * 1.7f, 0.9f, 3.4f, stone, MiniShape.Hex).Round(at + Vector3.up * 3.6f, 0.7f, 0.5f, lamp, MiniShape.Round, false, true).Round(at + Vector3.up * 3.9f, 1f, 0.15f, beam);
            for (int i = 0; i < 12; i++)
                if (Free(0.5f, out Vector3 at))
                {
                    float yaw = Roll(-30f, 30f);
                    arena.Box(at + Vector3.up * 0.45f, new Vector3(0.75f, 0.9f, 0.22f), i % 2 == 0 ? stone : stoneDark, yaw).Box(at + Vector3.up * 0.06f, new Vector3(1f, 0.12f, 0.5f), stoneDark, yaw);
                }

            // The camp in the middle with the weapons around a fire
            arena.Round(Vector3.up * 0.04f, 5.2f, 0.1f, stoneDark).Round(Vector3.up * 0.06f, 4.8f, 0.1f, mud).Round(Vector3.up * 0.2f, 1.3f, 0.3f, stone, MiniShape.Hex).Round(Vector3.up * 0.3f, 0.9f, 0.3f, red, MiniShape.Hex, true, true).Round(Vector3.up * 0.55f, 0.5f, 0.5f, lamp, MiniShape.Hex, true, true);
            for (int i = 0; i < arms.Length + Heals; i++)
            {
                bool weapon = i < arms.Length;
                float angle = weapon ? i * Mathf.PI * 2f / arms.Length : (i - arms.Length + 0.5f) * Mathf.PI * 2f / Heals;
                Vector3 at = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * (weapon ? 3.4f : 5.6f);
                arena.Round(at + Vector3.up * 0.04f, 0.9f, 0.1f, weapon ? rustDark : stone, MiniShape.Hex);
                arena.pickups.Add(new MiniPickup { at = at + Vector3.up * 0.7f, weapon = weapon ? arms[i].weapon : MiniArms.None, health = (byte)(!weapon && i % 2 == 0 ? 50 : 0), shield = (byte)(!weapon && i % 2 == 1 ? 50 : 0) });
            }

            arena.Ring(10, 2f, 0f, 0.3f);
            arena.Ring(12, 4.5f, 0f);
            for (int i = 0; i < 24; i++)
            {
                Vector3 at = new Vector3(Roll(-14f, 14f), 0f, Roll(-14f, 14f));
                if (arena.Clear(at + Vector3.up * 0.5f, at + Vector3.up * 3f, 0.35f))
                    arena.spots.Add(at);
            }
            return arena.Stand(new Vector3(0f, 6f, -Half - 4f), 12f, 6f);
        }

        public override void Begin()
        {
            nextId = 1;
            spawnAt = 0f;
            healths.Clear();
            wave = starts[Option(0)] - 1;
            Rest();
            foreach (MiniPlayer player in Match.Roster)
                if (player.playing)
                    Spawned(player);
        }

        public override void Spawned(MiniPlayer player) => Match.Arm(player, wave < 5 ? MiniArms.Pistol : wave < 9 ? MiniArms.Smg : MiniArms.Rifle);
        public override bool CanHit(MiniPlayer target, MiniPlayer from) => false;

        private void Rest()
        {
            resting = true;
            wave++;
            left = 0;
            changedAt = Match.Clock;
            shownPickups = 0;
            int first = 0;
            while (first < arms.Length && arms[first].wave <= wave)
                first++;
            // The newest weapons come up most of the time
            for (int i = 0; i < 4; i++)
                shownPickups |= 1 << Match.Random.Next(Mathf.Max(0, first - 5), first);
            for (int i = Mathf.Min(Heals, 2 + Match.CountPlaying / 2); i > 0;)
            {
                int heal = 1 << arms.Length + Match.Random.Next(Heals);
                if ((shownPickups & heal) != 0)
                    continue;
                shownPickups |= heal;
                i--;
            }
            Match.Changed();
        }

        public override bool PickupShown(int pickup) => (shownPickups & 1 << pickup) != 0;

        public override void Took(MiniPlayer player, int pickup)
        {
            MiniPickup item = Arena.pickups[pickup];
            if (item.weapon != MiniArms.None)
            {
                // Weapons stay, so there is one for everyone
                Match.Arm(player, item.weapon);
                return;
            }
            if (item.health > 0 ? player.health >= 100f : player.shield >= 100f)
                return;
            player.health = Mathf.Min(100f, player.health + item.health);
            player.shield = Mathf.Min(100f, player.shield + item.shield);
            shownPickups &= ~(1 << pickup);
            Match.Changed();
        }

        public override void Tick(float delta)
        {
            float clock = Match.Clock;
            if (resting)
            {
                // Out with a time to come back means the match brings them back
                foreach (MiniPlayer player in Match.Roster)
                    if (player.playing && !player.alive && player.back <= 0f)
                        player.back = 0.01f;
                if (clock > changedAt + Break)
                {
                    resting = false;
                    changedAt = clock;
                    left = Mathf.Min(150, Mathf.RoundToInt((4f + wave * 2.5f) * (0.5f + Crowd * 0.5f) * Mathf.Sqrt(Strength)));
                    Match.Changed();
                }
            }
            else
            {
                if (Match.CountIn == 0)
                {
                    Match.Note(Reached, 0, 0, wave);
                    Match.EndRound(Match.Best());
                    return;
                }
                if (left == 0 && Mobs.Count == 0)
                {
                    Match.Note(Survived, 0, 0, wave);
                    foreach (MiniPlayer player in Match.Roster)
                        if (player.In)
                            Match.Score(player, 5);
                    Rest();
                }
                else if (left > 0 && clock >= spawnAt && Mobs.Count < Mathf.Min(MostAlive, 5 + Mathf.RoundToInt(Crowd * 2f) + wave))
                    Spawn();
            }
            for (int i = Mobs.Count - 1; i >= 0; i--)
                Hunt(Mobs[i], delta);
            foreach (MiniPlayer player in Match.Roster)
                if (player.Bot && player.In)
                    Defend(player, delta);
        }

        private void Spawn()
        {
            spawnAt = Match.Clock + Mathf.Max(0.2f, 1.6f - wave * 0.08f) / (1f + Crowd * 0.12f);
            Vector3 best = Gate(0);
            float most = -1f;
            for (int i = 0; i < 3; i++)
            {
                Vector3 gate = Gate(Match.Random.Next(8));
                MiniPlayer close = Nearest(gate);
                float away = close == null ? 0f : (close.body.head - gate).magnitude;
                if (away <= most)
                    continue;
                most = away;
                best = gate;
            }
            bool brute = wave >= 4 && left % (wave % 5 == 0 ? 5 : 10) == 0;
            best += new Vector3((float)Match.Random.NextDouble() - 0.5f, 0f, (float)Match.Random.NextDouble() - 0.5f);
            Mobs.Add(new MiniMob { id = nextId++, kind = brute ? Brute : Zombie, at = best, health = Full(brute), facing = Mathf.Atan2(-best.x, -best.z) * Mathf.Rad2Deg, attackAt = Match.Clock + 1f });
            left--;
            Match.Changed();
        }

        private float Full(bool brute) => (brute ? 380f + wave * 30f : 50f + wave * 9f) * Strength;

        private MiniPlayer Nearest(Vector3 point)
        {
            MiniPlayer best = null;
            float near = float.MaxValue;
            foreach (MiniPlayer player in Match.Roster)
            {
                if (!player.In || !player.placed)
                    continue;
                float away = (player.body.head - point).sqrMagnitude;
                if (away >= near)
                    continue;
                near = away;
                best = player;
            }
            return best;
        }

        private void Hunt(MiniMob mob, float delta)
        {
            float clock = Match.Clock;
            bool brute = mob.kind == Brute;
            MiniPlayer prey = Nearest(mob.at);
            if (prey == null || mob.at.y < Arena.floor)
            {
                mob.at = prey == null ? mob.at : Gate(mob.id % 8);
                mob.way = Vector3.zero;
                return;
            }
            Vector3 head = prey.body.head, flat = new Vector3(head.x - mob.at.x, 0f, head.z - mob.at.z);
            float reach = brute ? 1.7f : 1.25f, high = head.y - mob.at.y;
            // They leap, so no wall or roof in here is out of reach
            bool close = flat.magnitude < reach && high > -1.5f && high < 5.6f;
            if (!close)
                mob.attackAt = Mathf.Max(mob.attackAt, clock + (brute ? 0.7f : 0.45f));
            else if (clock >= mob.attackAt)
            {
                mob.attackAt = clock + (brute ? 1.6f : 1.1f);
                if (Match.world.Now > prey.graceUntil)
                    Match.Damage(prey, null, (brute ? 34f : 11f + wave * 0.5f) * Strength);
            }

            mob.way = Vector3.zero;
            if (flat.sqrMagnitude > 0.01f)
                mob.facing = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
            if (flat.magnitude < reach * 0.65f)
                return;
            Vector3 goal = clock < mob.thinkAt ? mob.goal : mob.at + flat.normalized * Mathf.Min(flat.magnitude, 3f);
            foreach (MiniMob other in Mobs)
            {
                Vector3 off = mob.at - other.at;
                off.y = 0f;
                if (other != mob && off.sqrMagnitude < 0.8f)
                    goal += (off.sqrMagnitude < 0.001f ? new Vector3(mob.id % 3 - 1f, 0f, mob.id % 2) : off.normalized) * 1.4f;
            }
            float speed = brute ? 2.1f : Mathf.Min(2.3f + wave * 0.07f + mob.id % 5 * 0.15f, 4f);
            Vector3 before = mob.at;
            bool moved = Match.Step(ref mob.at, goal, speed, delta, 0.3f, out Vector3 way);
            if (clock >= mob.thinkAt && !moved || clock >= mob.thinkAt + 1.5f)
            {
                // Went back and forth at the same place, so it takes another way for a moment
                bool stuck = !moved || (mob.at - mob.goal).sqrMagnitude < 0.5f;
                mob.thinkAt = stuck ? clock + 1.2f : clock;
                mob.goal = mob.at + (stuck ? new Vector3((float)Match.Random.NextDouble() - 0.5f, 0f, (float)Match.Random.NextDouble() - 0.5f) * 10f : Vector3.zero);
            }
            if ((mob.at - before).sqrMagnitude < 1e-7f)
                return;
            mob.way = way * speed;
            mob.facing = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
        }

        public override void HitMob(MiniMob mob, MiniPlayer from, float damage)
        {
            mob.health -= damage;
            if (mob.health <= 0f && Mobs.Remove(mob))
                Match.Score(from, mob.kind == Brute ? 5 : 1);
            Match.Changed();
        }

        private void Defend(MiniPlayer bot, float delta)
        {
            float now = Match.world.Now, near = 24f;
            MiniMob target = null;
            foreach (MiniMob mob in Mobs)
            {
                float away = (mob.at - bot.body.head).magnitude;
                if (away >= near || !Arena.Clear(bot.body.head, mob.at + Vector3.up * 1.2f))
                    continue;
                near = away;
                target = mob;
            }

            if (resting && bot.own[0] != wave)
            {
                // Each bot wants another one of the weapons, and keeps what it has when that is newer
                int wanted = -1;
                for (int i = 0, skip = bot.actor % 4; i < arms.Length; i++)
                    if (PickupShown(i) && !MiniArms.Of(arms[i].weapon).melee && arms[i].weapon >= bot.weapon && skip-- >= 0)
                        wanted = i;
                bot.goal = wanted < 0 ? bot.body.head : Arena.pickups[wanted].at;
                if (new Vector2(bot.goal.x - bot.body.head.x, bot.goal.z - bot.body.head.z).magnitude < 1f)
                {
                    bot.own[0] = wave;
                    if (wanted >= 0)
                        Took(bot, wanted);
                }
            }
            else if (target != null && near < 4.5f)
            {
                Vector3 off = new Vector3(bot.body.head.x - target.at.x, 0f, bot.body.head.z - target.at.z).normalized;
                bot.goal = bot.body.head + off * 2f + new Vector3(off.z, 0f, -off.x) * (bot.actor % 2 == 0 ? 2f : -2f);
                bot.thinkAt = now + 0.3f;
            }
            else if (now > bot.thinkAt)
            {
                bot.thinkAt = now + 3f + (float)Match.Random.NextDouble() * 3f;
                bot.goal = Arena.spots.Count > 0 ? Arena.spots[Match.Random.Next(Arena.spots.Count)] : Vector3.zero;
            }
            Match.Walk(bot, bot.goal, 3.1f, delta, target != null ? target.at + Vector3.up * 0.8f : (Vector3?)null);

            if (target == null || bot.weapon == MiniArms.None || now < bot.actAt)
                return;
            bot.actAt = now + 0.6f + (float)Match.Random.NextDouble() * 0.4f;
            bool lands = Match.Random.NextDouble() < 0.65f;
            // Not in the round, so this only shows the shot
            aim.body.head = target.at + Vector3.up * 1.4f;
            Match.BotShot(bot, aim, lands, 0f);
            if (lands)
                HitMob(target, bot, Mathf.Clamp(MiniArms.Of(bot.weapon).second * 0.16f, 24f, 45f));
        }

        public override void TakeOver()
        {
            foreach (MiniMob mob in Mobs)
            {
                mob.health = healths.TryGetValue(mob.id, out float health) ? health : Full(mob.kind == Brute);
                mob.attackAt = Match.Clock + 1f;
                mob.thinkAt = 0f;
                nextId = (ushort)Mathf.Max(nextId, mob.id + 1);
            }
            spawnAt = 0f;
        }

        public override void Write(BinaryWriter writer)
        {
            writer.Write((byte)Mathf.Min(wave, 255));
            writer.Write((byte)left);
            writer.Write(resting);
            writer.Write(changedAt);
            writer.Write(shownPickups);
            writer.Write(nextId);
            writer.Write((byte)Mobs.Count);
            foreach (MiniMob mob in Mobs)
            {
                writer.Write(mob.id);
                writer.Write((ushort)Mathf.Clamp(Mathf.CeilToInt(mob.health), 1, 65535));
            }
        }

        public override void Read(BinaryReader reader)
        {
            int sentWave = reader.ReadByte(), sentLeft = reader.ReadByte();
            bool rests = reader.ReadBoolean();
            float sentAt = reader.ReadSingle();
            int pickups = reader.ReadInt32();
            ushort id = reader.ReadUInt16();
            int mobs = reader.ReadByte();
            MiniMatch.Check(sentWave > 0 && sentLeft <= 150 && sentAt >= 0f && sentAt < 36000f && mobs <= MiniMatch.MostMobs);
            wave = sentWave;
            left = sentLeft;
            resting = rests;
            changedAt = sentAt;
            shownPickups = pickups;
            nextId = id;
            healths.Clear();
            for (int i = 0; i < mobs; i++)
                healths[reader.ReadUInt16()] = reader.ReadUInt16();
        }

        private int shownFor = -1;
        private string shown;
        public override string Status(MiniPlayer me)
        {
            int number = resting ? Mathf.Clamp(Mathf.CeilToInt(changedAt + Break - Match.Clock), 0, 99) : left + Mobs.Count;
            bool down = me != null && !me.alive;
            int key = (wave * 1000 + number) * 4 + (resting ? 2 : 0) + (down ? 1 : 0);
            if (key == shownFor)
                return shown;
            shownFor = key;
            return shown = resting ? $"Wave {wave} in {number} s, get ready" : down ? $"Wave {wave}, you are back after it" : $"Wave {wave}, {number} left";
        }

        private int calledFor = -1;
        private string called;
        public override string Shout(MiniPlayer me)
        {
            if (Match.Phase != MiniPhase.Playing || resting || Match.Clock > changedAt + 2.5f)
                return null;
            if (calledFor != wave)
            {
                calledFor = wave;
                called = $"Wave {wave}";
            }
            return called;
        }

        public override string Note(byte code, string a, string b, int number) => code == Survived ? $"Wave {number} is done" : code == Reached ? $"You made it to wave {number}" : null;
        public override string NoteSound(byte code) => code == Survived ? "beep" : "roar";
    }
}
