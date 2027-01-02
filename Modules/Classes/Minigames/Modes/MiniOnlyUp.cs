/*
 * ii's Stupid Menu  Modules/Classes/Minigames/Modes/MiniOnlyUp.cs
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
    public sealed class MiniOnlyUp : MiniMode
    {
        private static readonly MiniOption[] choices =
        {
            new MiniOption("Height", 1, "40 m", "80 m", "120 m"),
            new MiniOption("Time", 1, "5 min", "10 min", "20 min", "30 min")
        };
        private static readonly MiniLook[] looks =
        {
            new MiniLook(new Color32(112, 176, 92, 255), new Color32(150, 108, 72, 255), new Color32(92, 66, 48, 255), new Color32(250, 210, 90, 255), MiniShape.Box),
            new MiniLook(new Color32(204, 98, 72, 255), new Color32(238, 216, 180, 255), new Color32(120, 60, 52, 255), new Color32(255, 170, 70, 255), MiniShape.Box),
            new MiniLook(new Color32(150, 214, 238, 255), new Color32(232, 244, 250, 255), new Color32(84, 138, 190, 255), new Color32(120, 240, 255, 255), MiniShape.Hex),
            new MiniLook(new Color32(246, 142, 182, 255), new Color32(255, 234, 214, 255), new Color32(140, 96, 196, 255), new Color32(255, 245, 130, 255), MiniShape.Round),
            new MiniLook(new Color32(88, 72, 150, 255), new Color32(44, 40, 88, 255), new Color32(190, 150, 250, 255), new Color32(150, 255, 220, 255), MiniShape.Hex)
        };

        public MiniTower Tower { get; private set; }
        private int shown = -1;
        private string text = "";

        public override string Name => "Only Up";
        public override string Rules => "Climb the tower. Falling only costs height. First one on the top wins.";
        public override MiniOption[] Options => choices;
        public override bool Bots => false;
        public override bool JoinsLate => true;
        public override float Length => Option(1) == 0 ? 300f : Option(1) * 600f;
        private float Top => 40f * (Option(0) + 1);

        public override MiniArena Build(System.Random random, int players)
        {
            MiniArena arena = new MiniArena { floor = -10f };
            Tower = new MiniTower(arena, random, 1, 6.5f, Top, true, looks);
            shown = -1;
            Color32 gold = new Color32(255, 200, 60, 255), shine = new Color32(255, 240, 170, 255), marble = new Color32(240, 236, 228, 255);
            Vector3 top = Vector3.up * Top;
            arena.Round(top + Vector3.up * 0.2f, 2.4f, 0.4f, marble, MiniShape.Hex);
            arena.Round(top + Vector3.up * 0.55f, 1.6f, 0.3f, gold, MiniShape.Hex);
            arena.Round(top + Vector3.up * 1.1f, 0.35f, 0.9f, gold);
            arena.Round(top + Vector3.up * 1.95f, 1.3f, 0.9f, gold, MiniShape.Round, false, true);
            arena.Round(top + Vector3.up * 2.45f, 1.5f, 0.15f, shine, MiniShape.Round, true, true);
            arena.Box(top + Vector3.up * 2f, new Vector3(2f, 0.5f, 0.2f), shine, 0f, true);
            for (int i = 0; i < 6; i++)
            {
                float angle = (i + 0.5f) * Mathf.PI / 3f;
                Vector3 foot = top + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * 3f;
                arena.Round(foot + Vector3.up * 1.5f, 0.3f, 3f, marble);
                arena.Round(foot + Vector3.up * 3.2f, 0.6f, 0.4f, looks[i % 5].glow, MiniShape.Hex, true, true);
            }
            // A beam of light to see the goal from below
            arena.Round(top + Vector3.up * 5.5f, 0.4f, 5f, shine, MiniShape.Round, true, true);
            arena.Ring(Mathf.Max(players, 8), 11.5f, 0f, 0.3f);
            return arena.Stand(new Vector3(0f, 8f, 23f));
        }

        public override void Fell(MiniPlayer player) => Match.Put(player, Match.SpawnOf(player.number));

        public override void Tick(float delta)
        {
            for (int i = 0; i < Match.Roster.Count; i++)
            {
                MiniPlayer player = Match.Roster[i];
                if (!player.In || !player.placed || Match.world.Now < player.graceUntil)
                    continue;
                Vector3 head = player.body.head;
                int high = Mathf.Clamp(Mathf.FloorToInt(head.y - 0.5f), 0, (int)Top);
                if (high > player.points)
                    Match.Score(player, high - player.points);
                if (head.y < Top + 0.2f || new Vector2(head.x, head.z).magnitude > Tower.topRadius + 0.3f)
                    continue;
                Match.EndRound(player);
                return;
            }
        }

        public override string Status(MiniPlayer me)
        {
            int best = me?.points ?? 0;
            if (best == shown)
                return text;
            shown = best;
            return text = $"Best {best} of {(int)Top} m";
        }

        public override string Points(MiniPlayer player) => player.points + " m";
    }
}
