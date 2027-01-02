/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Play/VbVillageWindow.cs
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

using iiMenu.Modules.Classes.Minecraft.Blocks;
using iiMenu.Modules.Classes.Minecraft.Mobs;
using iiMenu.Modules.Classes.Toys;
using System;
using System.Linq;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minecraft.Play
{
    /// <summary>The window of a villager: his trades on the left, and what you pay and get on the right. The two slots are in VbBag.Work.</summary>
    public static partial class VbHud
    {
        // Not a block, this only says which window it is
        private const byte ShopWindow = 255;
        private const int TradeRows = 6;
        private const float RowTall = 20f, RowWide = 92f;
        private static readonly Color32 barBack = new Color32(40, 40, 40, 255), barFull = new Color32(128, 255, 32, 255), cross = new Color32(200, 30, 30, 255);
        private static VbShop shop;
        private static int trade, learned;

        internal static void OpenShop(VbShop from)
        {
            if (!on || !VbPlayer.Alive)
                return;
            Close();
            Windows[ShopWindow] = ("", DrawShop);
            (shop, trade, learned) = (from, -1, from.learned);
            Open(null);
        }

        /// <summary>False when it is not the villager that is open.</summary>
        internal static bool Update(VbShop from)
        {
            if (shop == null || shop.id != from.id)
                return false;
            if (from.learned > learned)
                VbPlayer.Learn(UnityEngine.Random.Range(3, 7));
            (shop, learned) = (from, from.learned);
            bagDirty = true;
            return true;
        }

        private static bool ShopGone => shop != null && (!(VbMobs.Find(shop.id) is VbMob mob) || mob.Dying || (mob.Center - ToyPlayer.Head).sqrMagnitude > VbMob.TalkReach * VbMob.TalkReach * Mathf.Max(1f, ToyPlayer.Scale * ToyPlayer.Scale));

        private static void LeaveShop()
        {
            if (shop == null)
                return;
            int id = shop.id;
            shop = null;
            VbWorld.Do(new VbAction { kind = VbAct.Trade, id = id });
        }

        private static int Trade => trade >= 0 && trade < shop.trades.Count && shop.trades[trade].Pays(Work[0], Work[1]) ? trade : shop.trades.FindIndex(one => one.Pays(Work[0], Work[1]));

        /// <summary>Puts the payment from the bag into the two slots.</summary>
        private static void Fill(int which)
        {
            if (which >= shop.trades.Count)
                return;
            trade = which;
            for (int i = 0; i < 2; i++)
            {
                VbStack back = Work[i], need = i == 0 ? shop.trades[which].wants : shop.trades[which].also;
                Work[i] = default;
                if (!back.Empty)
                    VbBag.Give(back);
                if (need.Empty)
                    continue;
                int count = Mathf.Min(VbBag.Count(need.id), need.Item.stack);
                if (count > 0 && VbBag.Take(need.id, count))
                    Work[i] = new VbStack(need.id, count);
            }
            VbBag.Tell();
        }

        private static void Buy()
        {
            int which = Trade;
            if (which < 0 || shop.trades[which].Out)
                return;
            VbTrade deal = shop.trades[which];
            Work[0] = Less(Work[0], deal.wants.count);
            if (!deal.also.Empty)
                Work[1] = Less(Work[1], deal.also.count);
            VbBag.Tell();
            VbWorld.Do(new VbAction { kind = VbAct.Trade, id = shop.id, value = (ushort)(which + 1), stack = deal.wants, cell = deal.also.Empty ? default : new Vector3Int(deal.also.id, deal.also.count, 0) });

            VbStack Less(VbStack from, int count) => from.count > count ? from.With(from.count - count) : default;
        }

        private static void DrawShop(float left)
        {
            Plate(VbTiles.Window, 0f, Top, BookWide, Tall);
            bag.Text("Trades", BookWide * 0.5f, Top + 6f, ink, 0.5f, false);
            bag.Nine(VbTiles.Slot, 98f, Top + 17f, 14f, TradeRows * RowTall, 1);
            bag.Part(Hidden > 0 ? VbTiles.Scroller : VbTiles.ScrollerOff, 99f, Top + 18f + (Hidden > 0 ? Mathf.Round((TradeRows * RowTall - 17f) * row / Hidden) : 0f));
            for (int i = 0; i < TradeRows && row + i < shop.trades.Count; i++)
            {
                int which = row + i;
                VbTrade deal = shop.trades[which];
                Rect area = new Rect(5f, Top + 17f + i * RowTall, RowWide, RowTall);
                bag.Nine(which == trade || Over(area) ? VbTiles.ButtonHover : VbTiles.Button, area.x, area.y, area.width, area.height, 3, true);
                Put(deal.wants, 5f);
                Put(deal.also, 29f);
                bag.Fill(area.x + 51f, area.y + 9f, 9f, 2f, white);
                for (int step = 0; step < 4; step++)
                    bag.Fill(area.x + 60f + step, area.y + 6f + step, 1f, 8f - step * 2f, white);
                if (deal.Out)
                    bag.Text("x", area.x + 57f, area.y + 6f, cross);
                Put(deal.gives, 70f);
                hits.Add(new Hit { area = area, press = _ => Fill(which) });

                void Put(VbStack stack, float x)
                {
                    if (stack.Empty)
                        return;
                    bag.Item(stack, area.x + x, area.y + 2f);
                    hits.Add(new Hit { area = new Rect(area.x + x, area.y + 2f, 16f, 16f), stack = stack, press = _ => Fill(which) });
                }
            }

            bag.Text($"{VbVillage.Jobs[shop.job]} - {VbVillage.Levels[shop.level - 1]}", left + Window * 0.5f, Top + 6f, ink, 0.5f, false);
            if (shop.level < VbVillage.Levels.Length)
            {
                float from = VbVillage.Steps[shop.level - 1], done = Mathf.Clamp01((shop.learned - from) / (VbVillage.Steps[shop.level] - from));
                bag.Fill(left + 37f, Top + 18f, 102f, 5f, barBack);
                bag.Fill(left + 38f, Top + 19f, Mathf.Round(100f * done), 3f, barFull);
            }
            int now = Trade;
            VbTrade best = now < 0 ? null : shop.trades[now];
            Slot(left + 35f, Top + 36f, Work[0], one => PressWork(0, one, false));
            Slot(left + 61f, Top + 36f, Work[1], one => PressWork(1, one, false));
            bool closed = best?.Out ?? trade >= 0 && trade < shop.trades.Count && shop.trades[trade].Out;
            bag.Part(closed ? VbTiles.NoArrow : VbTiles.Arrow, left + 85f, Top + (closed ? 34f : 36f));
            Rect gives = new Rect(left + 117f, Top + 32f, 26f, 26f);
            bag.Part(VbTiles.BigSlot, gives.x, gives.y);
            Inside(gives, best == null || best.Out ? default : best.gives, _ => Buy(), null);
            if (closed)
                hits.Add(new Hit { area = new Rect(left + 85f, Top + 34f, 28f, 21f), lines = new[] { ("The villager is out of this for now", grey) } });
        }

        private static void SlideShop(Vector2 spot)
        {
            if (new Rect(97f, Top + 17f, 18f, TradeRows * RowTall).Contains(spot))
                Scroll(Mathf.RoundToInt(Hidden * (spot.y - Top - 25.5f) / (TradeRows * RowTall - 17f)));
        }
    }
}
