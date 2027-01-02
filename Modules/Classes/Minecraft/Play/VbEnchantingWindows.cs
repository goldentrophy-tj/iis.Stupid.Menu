/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Play/VbEnchantingWindows.cs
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
using System;
using System.Collections.Generic;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minecraft.Play
{
    /// <summary>The windows of the enchanting table, the anvil and the grindstone. What lies in them is in VbBag.Work and only this player sees it.</summary>
    public static partial class VbHud
    {
        private static readonly RectInt[] levels = { VbTiles.Level1, VbTiles.Level2, VbTiles.Level3 }, levelsOff = { VbTiles.Level1Off, VbTiles.Level2Off, VbTiles.Level3Off };
        private static readonly Color32 rune = new Color32(104, 94, 74, 255), runeOver = new Color32(255, 255, 128, 255), runeOff = new Color32(52, 47, 37, 255), limeOff = new Color32(64, 127, 16, 255), refused = new Color32(255, 96, 96, 255);

        internal static void AddEnchanting()
        {
            void Add(string title, Action<float> draw, params byte[] blocks)
            {
                foreach (byte block in blocks)
                {
                    Windows[block] = (title, draw);
                    VbData.Blocks[block].opens = cell =>
                    {
                        OpenBox(cell);
                        return true;
                    };
                }
            }
            Add("Enchant", DrawEnchanting, VbData.EnchantingTable);
            // The hammer is where the title of the others is
            Add("", DrawAnvil, VbData.Anvil, VbData.ChippedAnvil, VbData.DamagedAnvil);
            Add("Repair & Disenchant", DrawGrindstone, VbData.Grindstone);
        }

        /// <summary>Single is a slot for one thing, like the one of the table.</summary>
        private static void PressWork(int slot, bool one, bool single, Func<VbStack, bool> takes = null)
        {
            VbStack carried = VbBag.Carried, there = VbBag.Work[slot];
            if (!carried.Empty && takes != null && !takes(carried) || single && !carried.Empty && !there.Empty && (carried.count > 1 || there.Stacks(carried)))
                return;
            VbBag.Press(ref VbBag.Work[slot], one || single && carried.count > 1);
        }

        private static VbStack[] Work => VbBag.Work;

        #region Enchanting table
        private static void DrawEnchanting(float left)
        {
            bool free = VbPlayer.IsCreative;
            VbOffer[] offers = VbMagic.Offers(VbPlayer.Body.Seed, Work[0], VbMagic.Shelves(box.Value));
            int lapis = Work[1].Empty ? 0 : Work[1].count, level = VbPlayer.Body.Level;
            bag.Part(VbTiles.TableBook, left + 18f, Top + 20f);
            Slot(left + 14f, Top + 46f, Work[0], one => PressWork(0, one, true));
            Slot(left + 34f, Top + 46f, Work[1], one => PressWork(1, one, false, stack => stack.id == VbData.Lapis), null, VbTiles.NoLapis);
            System.Random words = new System.Random(VbPlayer.Body.Seed);
            for (int i = 0; i < 3; i++)
            {
                VbOffer offer = offers[i];
                int which = i, costs = i + 1;
                Rect area = new Rect(left + 60f, Top + 14f + i * 19f, 108f, 19f);
                bool can = offer.level > 0 && (free || lapis >= costs && level >= offer.level && level >= costs), over = can && Over(area);
                bag.Part(over ? VbTiles.OfferHover : can ? VbTiles.Offer : VbTiles.OfferOff, area.x, area.y);
                if (offer.level == 0)
                    continue;
                bag.Part(can ? levels[i] : levelsOff[i], area.x + 1f, area.y + 1f);
                string number = offer.level.ToString();
                Runes(words, area.x + 20f, area.y + 2f, 84f - bag.Width(number), over ? runeOver : can ? rune : runeOff);
                bag.Text(number, area.xMax - 2f, area.y + 9f, can ? lime : limeOff, 1f);
                List<(string, Color32)> lines = new List<(string, Color32)> { (VbMagic.Name(offer.clue, VbMagic.Level(offer.magic, offer.clue)) + " . . . ?", white) };
                if (!free && level < offer.level)
                    lines.Add(("Level Requirement: " + offer.level, red));
                else if (!free)
                {
                    lines.Add((costs + " Lapis Lazuli", lapis >= costs ? grey : red));
                    lines.Add((costs == 1 ? "1 Enchantment Level" : costs + " Enchantment Levels", grey));
                }
                hits.Add(new Hit { area = area, lines = lines.ToArray(), press = can ? _ => Enchant(offer.magic, which + 1) : (Action<bool>)null });
            }
        }

        private static void Enchant(ulong magic, int costs)
        {
            if (!VbPlayer.IsCreative)
            {
                VbPlayer.Body.Pay(costs);
                Work[1] = Work[1].count > costs ? Work[1].With(Work[1].count - costs) : default;
            }
            if (Work[0].id == VbData.Book)
                Work[0].id = VbData.EnchantedBook;
            Work[0].magic |= magic;
            VbPlayer.Body.Seed = VbMagic.Dice.Next();
            VbSounds.Play("enchant", VbWorld.Middle(box.Value), 0.7f);
            VbBag.Tell();
        }

        /// <summary>A few words in the letters of the table that nobody is meant to read, on two lines at most.</summary>
        private static void Runes(System.Random words, float x, float y, float wide, Color32 color)
        {
            float at = 0f, line = 0f;
            for (int word = words.Next(3) + 3; word > 0; word--)
            {
                int length = words.Next(3, 8);
                if (at > 0f && at + length * 6f > wide)
                {
                    at = 0f;
                    line += 8f;
                }
                for (int i = 0; i < length; i++, at += 6f)
                {
                    int letter = words.Next(26);
                    if (line < 9f)
                        bag.Part(Cut(VbTiles.Runes, letter % 13 * 8, letter / 13 * 8, 6, 8), x + at, y + line, color);
                }
                at += 4f;
            }
        }
        #endregion

        #region Anvil and grindstone
        private static void DrawAnvil(float left)
        {
            VbStack made = VbMagic.Combine(Work[0], Work[1], VbPlayer.IsCreative, out int cost, out int uses);
            bool free = VbPlayer.IsCreative, tooMuch = cost >= VbMagic.TooExpensive && !free, can = !made.Empty && (free || VbPlayer.Body.Level >= cost);
            bag.Part(VbTiles.Hammer, left + 17f, Top + 7f);
            bag.Text("Repair", left + 60f, Top + 6f, ink, 0f, false);
            Slot(left + 26f, Top + 46f, Work[0], one => PressWork(0, one, false));
            bag.Part(VbTiles.Plus, left + 53f, Top + 49f);
            Slot(left + 75f, Top + 46f, Work[1], one => PressWork(1, one, false));
            if (made.Empty && !Work[0].Empty && !Work[1].Empty)
                bag.Part(VbTiles.NoArrow, left + 99f, Top + 45f);
            else
                bag.Part(VbTiles.Arrow, left + 101f, Top + 47f);
            Slot(left + 133f, Top + 46f, made, _ =>
            {
                if (!can || !VbBag.Carried.Empty)
                    return;
                VbBag.Carried = made;
                Work[0] = default;
                Work[1] = Work[1].count > uses ? Work[1].With(Work[1].count - uses) : default;
                if (!free)
                    VbPlayer.Body.Pay(cost);
                VbWorld.Do(new VbAction { kind = VbAct.Apply, cell = box.Value, point = VbWorld.Middle(box.Value) });
                VbBag.Tell();
            });
            if (cost == 0 || made.Empty && !tooMuch)
                return;
            string text = tooMuch ? "Too Expensive!" : "Enchantment Cost: " + cost;
            float wide = bag.Width(text);
            bag.Fill(left + 166f - wide, Top + 67f, wide + 4f, 12f, new Color32(0, 0, 0, 79));
            bag.Text(text, left + 168f, Top + 69f, tooMuch || !can ? refused : lime, 1f);
        }

        private static void DrawGrindstone(float left)
        {
            VbStack made = VbMagic.Grind(Work[0], Work[1], out int points);
            bag.Nine(VbTiles.Window, left + 29f, Top + 24f, 12f, 46f, 5);
            bag.Nine(VbTiles.Window, left + 71f, Top + 24f, 12f, 46f, 5);
            bag.Nine(VbTiles.Window, left + 38f, Top + 14f, 36f, 46f, 5);
            static bool Takes(VbStack stack) => stack.Item.durability > 0 || VbMagic.Any(stack.magic);
            for (int i = 0; i < 2; i++)
            {
                int slot = i;
                Slot(left + 47f, Top + 18f + i * 20f, Work[i], one => PressWork(slot, one, true, Takes));
            }
            bag.Part(made.Empty && !Work[0].Empty && !Work[1].Empty ? VbTiles.NoArrow : VbTiles.Arrow, left + 92f, Top + 31f);
            Slot(left + 128f, Top + 33f, made, _ =>
            {
                if (made.Empty || !VbBag.Carried.Empty)
                    return;
                VbBag.Carried = made;
                Work[0] = Work[1] = default;
                VbPlayer.Learn(VbMagic.Points(points));
                VbWorld.Do(new VbAction { kind = VbAct.Apply, cell = box.Value, point = VbWorld.Middle(box.Value) });
                VbBag.Tell();
            });
        }
        #endregion
    }
}
