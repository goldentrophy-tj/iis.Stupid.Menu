/*
 * ii's Stupid Menu  Modules/Classes/Minigames/Modes/MiniLavaRising.cs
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
using UnityEngine;

namespace iiMenu.Modules.Classes.Minigames.Modes
{
    public sealed class MiniLavaRising : MiniMode
    {
        private const float Wait = 12f;

        private static readonly MiniOption[] choices =
        {
            new MiniOption("Lava", 1, "Slow", "Normal", "Fast"),
            new MiniOption("Height", 1, "30 m", "45 m", "60 m")
        };
        private static readonly MiniLook[] looks =
        {
            new MiniLook(new Color32(108, 92, 92, 255), new Color32(66, 58, 64, 255), new Color32(44, 38, 44, 255), new Color32(255, 120, 40, 255), MiniShape.Hex),
            new MiniLook(new Color32(182, 122, 78, 255), new Color32(120, 82, 66, 255), new Color32(80, 54, 50, 255), new Color32(255, 180, 70, 255), MiniShape.Box),
            new MiniLook(new Color32(196, 178, 150, 255), new Color32(150, 132, 114, 255), new Color32(94, 110, 120, 255), new Color32(255, 225, 130, 255), MiniShape.Round),
            new MiniLook(new Color32(112, 158, 176, 255), new Color32(214, 222, 220, 255), new Color32(58, 88, 112, 255), new Color32(170, 240, 255, 255), MiniShape.Hex)
        };

        public MiniTower Tower { get; private set; }
        private int shown = -1;
        private string text = "";

        public override string Name => "Lava Rising";
        public override string Rules => "The lava comes up faster and faster. Climb away from it and be the last one left.";
        public override MiniOption[] Options => choices;
        private float Top => 30f + 15f * Option(1);

        public override float Lava
        {
            get
            {
                float time = Mathf.Max(0f, Match.Clock - Wait);
                int speed = Option(0);
                return -0.8f + time * (speed == 0 ? 0.1f : speed == 1 ? 0.15f : 0.25f) + time * time * (speed == 0 ? 0.001f : speed == 1 ? 0.002f : 0.004f);
            }
        }

        public override MiniArena Build(System.Random random, int players)
        {
            MiniArena arena = new MiniArena { floor = -10f };
            Tower = new MiniTower(arena, random, 3, 12.5f, Top, false, looks);
            shown = -1;
            Vector3 top = Vector3.up * Top;
            for (int i = 0; i < 6; i++)
            {
                float angle = i * Mathf.PI / 3f;
                Vector3 foot = top + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * 3.4f;
                arena.Box(foot + Vector3.up * 0.3f, new Vector3(1.2f, 0.6f, 0.8f), looks[3].second, angle * Mathf.Rad2Deg);
                arena.Round(foot + Vector3.up * 0.8f, 0.5f, 0.4f, looks[0].glow, MiniShape.Hex, true, true);
            }
            arena.Ring(Mathf.Max(players, 6), 18f, 0f, 0.3f);
            return arena.Stand(new Vector3(0f, Top + 5f, 24f));
        }

        #region Host
        public override void Begin()
        {
            foreach (MiniPlayer bot in Match.Roster)
            {
                bot.own[1] = -1f;
                bot.actAt = bot.thinkAt = 0f;
                if (bot.Bot)
                    Nearest(bot, 1);
            }
        }

        // Picks the way, and gives the step of it that is the closest of the first ones
        private int Nearest(MiniPlayer bot, int steps)
        {
            Vector3 feet = MiniMatch.FeetOf(bot);
            float near = float.MaxValue;
            int best = 0;
            for (int way = 0; way < Tower.ways.Count; way++)
                for (int i = 0; i < Mathf.Min(steps, Tower.ways[way].Count); i++)
                {
                    float away = (Tower.ways[way][i].at - feet).magnitude;
                    if (away >= near)
                        continue;
                    near = away;
                    best = i;
                    bot.own[3] = way;
                }
            return best;
        }

        public override void TakeOver()
        {
            foreach (MiniPlayer bot in Match.Roster)
            {
                bot.own[0] = bot.actAt = bot.thinkAt = 0f;
                bot.own[1] = -1f;
                if (!bot.Bot)
                    continue;
                if (MiniMatch.FeetOf(bot).y < 0.3f)
                    Nearest(bot, 1);
                else
                    bot.own[1] = Nearest(bot, int.MaxValue);
            }
        }

        public override void Tick(float delta)
        {
            float lava = Lava;
            MiniPlayer lowest = null;
            for (int i = 0; i < Match.Roster.Count; i++)
            {
                MiniPlayer player = Match.Roster[i];
                if (!player.In)
                    continue;
                if (player.points != (int)Match.Clock)
                    Match.Score(player, (int)Match.Clock - player.points);
                if (!player.placed)
                    continue;
                if (player.Bot)
                    Climb(player, delta);
                player.own[0] = lava > player.body.head.y - 0.45f ? player.own[0] + delta : 0f;
                if (player.own[0] > 0.3f && (lowest == null || player.body.head.y < lowest.body.head.y))
                    lowest = player;
            }
            // One at a time, so the highest one wins when the top goes under
            if (lowest != null)
                Match.Out(lowest);
            Match.LastOne();
        }

        private void Climb(MiniPlayer bot, float delta)
        {
            List<MiniStep> way = Tower.ways[(int)bot.own[3]];
            int step = (int)bot.own[1];
            if (step < 0)
            {
                Match.Walk(bot, way[0].at, 3.2f, delta);
                if ((MiniMatch.FeetOf(bot) - way[0].at).magnitude < 0.7f)
                    bot.own[1] = 0f;
                return;
            }
            if (bot.actAt > 0f)
            {
                float part = Mathf.Clamp01(1f - (bot.actAt - Match.Clock) / bot.own[2]);
                Vector3 from = bot.velocity;
                bool climbs = way[step].link != MiniLink.Jump;
                if (!climbs)
                    MiniMatch.SetBot(bot, MiniTower.Hop(from, bot.goal, part, 0.5f), bot.goal - from);
                else
                {
                    float across = Mathf.Min(part * 2.5f, 0.35f) + Mathf.Max(0f, part - 0.85f) / 0.15f * 0.65f;
                    Vector3 feet = Vector3.Lerp(from, bot.goal, across);
                    feet.y = Mathf.Lerp(from.y, bot.goal.y, part / 0.85f);
                    bool left = (int)(Match.Clock * 3f) % 2 == 0;
                    MiniMatch.SetBot(bot, feet, new Vector3(bot.goal.x - from.x, 0f, bot.goal.z - from.z), left, !left);
                }
                if (part >= 1f)
                    bot.actAt = 0f;
                return;
            }
            if (Match.Clock < bot.thinkAt || step >= way.Count - 1)
                return;
            bot.own[1] = ++step;
            bot.velocity = MiniMatch.FeetOf(bot);
            bot.goal = way[step].at;
            bot.own[2] = way[step].link == MiniLink.Jump ? 0.55f : 0.5f + (bot.goal.y - bot.velocity.y) / 1.7f;
            bot.actAt = Match.Clock + bot.own[2];
            bot.thinkAt = bot.actAt + (0.5f + bot.number % 7 * 0.2f) * (0.5f + (float)Match.Random.NextDouble()) + (Match.Random.Next(8) == 0 ? 3f : 0f);
        }
        #endregion

        public override string Status(MiniPlayer me)
        {
            int now = Match.Clock < Wait ? -1 - Mathf.CeilToInt(Wait - Match.Clock) : Mathf.Max(0, Mathf.FloorToInt(Lava));
            if (now == shown && text.Length > 0)
                return text;
            shown = now;
            return text = now < 0 ? $"Lava in {-1 - now} s" : $"Lava at {now} of {(int)Top} m";
        }

        public override string Points(MiniPlayer player) => player.points + " s";
    }
}
