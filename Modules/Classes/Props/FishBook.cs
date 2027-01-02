/*
 * ii's Stupid Menu  Modules/Classes/Props/FishBook.cs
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

using iiMenu.Core;
using iiMenu.Libraries.Interface;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace iiMenu.Modules.Classes.Props
{
    /// <summary>Remembers every kind of fish you caught, how many and the biggest one.</summary>
    public static class FishBook
    {
        private const string Page = "Fish Book";
        private static string Path => $"{PluginInfo.BaseDirectory}/FishBook.txt";

        private static Dictionary<string, (int count, float best)> caught;
        private static Module[] controls;

        /// <summary>One fish on each line: name;count;best. Lines that make no sense are left out.</summary>
        public static Dictionary<string, (int count, float best)> Parse(IEnumerable<string> lines)
        {
            Dictionary<string, (int, float)> made = new Dictionary<string, (int, float)>();
            foreach (string line in lines)
            {
                string[] parts = line.Split(';');
                FishKind kind = parts.Length == 3 ? FishModels.All.FirstOrDefault(one => one.name == parts[0].Trim()) : null;
                if (kind != null && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int count) && count > 0 && float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float best) && best > 0f && best <= kind.most * 1.01f)
                    made[kind.name] = (count, best);
            }
            return made;
        }

        public static string[] Lines(Dictionary<string, (int count, float best)> book) => book.Select(one => string.Format(CultureInfo.InvariantCulture, "{0};{1};{2:0.0}", one.Key, one.Value.count, one.Value.best)).ToArray();

        private static Dictionary<string, (int count, float best)> Load()
        {
            if (caught != null)
                return caught;
            caught = new Dictionary<string, (int, float)>();
            try
            {
                if (File.Exists(Path))
                    caught = Parse(File.ReadAllLines(Path));
            }
            catch (Exception exception)
            {
                Logs.LogError($"Could not read the fish book: {exception.Message}");
            }
            return caught;
        }

        /// <summary>Writes a catch down. Says whether it is the first of its kind, or the biggest.</summary>
        public static void Add(int kind, float size, out bool first, out bool record)
        {
            Dictionary<string, (int count, float best)> book = Load();
            string name = FishModels.All[kind].name;
            size = Mathf.Round(size * 10f) / 10f;
            first = !book.TryGetValue(name, out (int count, float best) before);
            record = size > before.best;
            book[name] = (before.count + 1, Mathf.Max(before.best, size));
            try
            {
                string[] lines = Lines(book);
                File.WriteAllLines(Path + ".new", lines);
                File.Copy(Path + ".new", Path, true);
                File.Delete(Path + ".new");
            }
            catch (Exception exception)
            {
                Logs.LogError($"Could not save the fish book: {exception.Message}");
            }
            if (Manager.CurrentCategoryName != Page)
                return;
            Fill();
            Frontend.Core.ReloadMenu();
        }

        private static string Place(FishWater water) => water == FishWater.All ? "any water" : string.Join(", ", new[] { (FishWater.Lake, "lakes and rivers"), (FishWater.Sea, "the sea"), (FishWater.Cave, "caves") }.Where(one => (water & one.Item1) != 0).Select(one => one.Item2));

        public static void Open()
        {
            Fill();
            Manager.CurrentCategoryName = Page;
        }

        private static void Fill()
        {
            Dictionary<string, (int count, float best)> book = Load();
            controls ??= Manager.modules[Page];
            List<Module> page = new List<Module>(controls) { new Module { name = "FishBookTotal", displayName = $"{book.Count} of {FishModels.All.Length} kinds, {book.Values.Sum(one => one.count)} fish", label = true } };
            foreach (FishKind kind in FishModels.All)
            {
                bool known = book.TryGetValue(kind.name, out (int count, float best) entry);
                string rarity = FishModels.Rarities[kind.rarity];
                page.Add(new Module
                {
                    name = "Fish" + kind.name, displayName = known ? $"{kind.name} x{entry.count}, {Size(entry.best)}" : $"??? ({rarity})", isTogglable = false, excludeFromSave = true, legal = true,
                    toolTip = known ? $"A {rarity} fish from {Place(kind.water)}. Your biggest one is {Size(entry.best)}." : $"You did not catch this {rarity} fish yet. It lives in {Place(kind.water)}.", method = () => { }
                });
            }
            Manager.modules[Page] = page.ToArray();
        }

        public static string Size(float centimeters) => centimeters < 100f ? string.Format(CultureInfo.InvariantCulture, "{0:0.0} cm", centimeters) : string.Format(CultureInfo.InvariantCulture, "{0:0.00} m", centimeters / 100f);
    }
}
