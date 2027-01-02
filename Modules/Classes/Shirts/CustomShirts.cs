/*
 * ii's Stupid Menu  Modules/Classes/Shirts/CustomShirts.cs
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
using iiMenu.Extensions;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Interface;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using static iiMenu.Frontend.Prompts;
using static iiMenu.Frontend.Keyboard;
using static iiMenu.Extensions.Strings;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes.Shirts
{
    /// <summary>
    /// The wardrobe for shirts made for the GorillaShirts mod by dev9998 (GPL-3.0, github.com/developer9998/GorillaShirts).
    /// </summary>
    public static class CustomShirts
    {
        public const string Mod = "Custom Shirts", Wardrobe = "Shirt Wardrobe", Shown = "Shirt List", Downloads = "Shirt Downloads";

        [Serializable]
        private sealed class Kept
        {
            public List<Entry> worn = new List<Entry>();
            public List<string> favorites = new List<string>();
        }

        [Serializable]
        private sealed class Entry
        {
            public string id;
            public int color = -1;
        }

        public static string Folder => Path.Combine(PluginInfo.BaseDirectory, "Shirts");
        private static string KeptPath => Path.Combine(Folder, "Wardrobe.json");
        private static string IndexPath => Path.Combine(Folder, "Index.json");

        private static readonly Dictionary<string, Shirt> shirts = new Dictionary<string, Shirt>();
        private static Kept kept;
        private static List<Entry> tried = new List<Entry>();
        private static Shirt selected;
        private static ShirtWearer wearer;
        private static bool on, scanned, scanning, again, modReady;
        private static int tagOffset, toRead;
        private static float sweepAt, askAt;
        private static Func<IEnumerable<Shirt>> listed;
        private static string listName;

        /// <summary>What other people get to see. Empty while the mod is off.</summary>
        public static ShirtOutfit Outfit { get; private set; } = new ShirtOutfit();

        public static int TagOffset
        {
            set
            {
                tagOffset = value;
                Dress();
            }
        }

        private static List<Entry> Worn => Read().worn;

        public static Shirt Find(string id, int fallback)
        {
            if (shirts.TryGetValue(id, out Shirt shirt) && !shirt.info.broken)
                return shirt;
            string other = ShirtFallbacks.IdOf(fallback);
            return other != null && shirts.TryGetValue(other, out shirt) && !shirt.info.broken ? shirt : null;
        }

        private static ShirtPick[] Picks(List<Entry> entries) =>
            entries.Select(entry => new ShirtPick { shirt = Find(entry.id, 0), color = entry.color }).Where(pick => pick.shirt != null).ToArray();

        #region The mod

        public static void Enable()
        {
            on = true;
            modReady = false;
            if (!ShirtMod.Here)
                ShirtNet.Enable();
            else if (ShirtMod.TooOld)
                Notifications.SendFormat("red", "SHIRTS", "Your GorillaShirts mod is too old to work with the wardrobe. Update it, or remove it.");
            Scan(false);
            Dress();
        }

        public static void Update()
        {
            if (ShirtMod.Here)
            {
                // GorillaShirts reads all of its shirts when the game starts, which takes a while
                if (!modReady && Time.unscaledTime > askAt && !ShirtMod.TooOld)
                {
                    askAt = Time.unscaledTime + 1f;
                    if (modReady = ShirtMod.Ready)
                        Scan(true);
                }
                return;
            }

            if (wearer == null && References.LocalRig != null)
            {
                wearer = ShirtWearer.On(References.LocalRig);
                Dress();
            }
            wearer?.Tick();
            ShirtNet.Update();
            if (Time.unscaledTime < sweepAt)
                return;
            sweepAt = Time.unscaledTime + 5f;
            Shirt.Sweep(false);
        }

        public static void Disable()
        {
            on = false;
            StandOff();
            Outfit = new ShirtOutfit();
            if (ShirtMod.Here)
                return;
            ShirtNet.Disable();
            wearer?.Remove();
            wearer = null;
            Shirt.Sweep(true);
        }

        private static bool Need()
        {
            if (!on)
                Manager.Toggle(Mod);
            if (!ShirtMod.Here)
                return true;
            if (!ShirtMod.TooOld && ShirtMod.Ready)
                return true;
            Notifications.SendFormat("red", "SHIRTS", ShirtMod.TooOld ? "Your GorillaShirts mod is too old to work with the wardrobe. Update it, or remove it." : "GorillaShirts is still reading its shirts. Try again in a moment.");
            return false;
        }

        private static void Dress()
        {
            if (!on || ShirtMod.Here)
                return;
            ShirtPick[] picks = Picks(Worn);
            wearer?.Wear(picks);
            wearer?.SetTagOffset(tagOffset);

            ShirtOutfit outfit = new ShirtOutfit { tagOffset = (byte)tagOffset };
            foreach (ShirtPick pick in picks.Where(pick => pick.shirt.info.id.Length <= ShirtOutfit.LongestName).Take(ShirtOutfit.MostShirts))
                outfit.shirts.Add((pick.shirt.info.id, pick.color, (byte)Mathf.Clamp(pick.shirt.info.fallback, 0, ShirtFallbacks.Count - 1)));
            if (outfit.Same(Outfit))
                return;
            Outfit = outfit;
            ShirtNet.Changed();
        }

        #endregion

        #region Files

        private static Kept Read()
        {
            if (kept != null)
                return kept;
            try
            {
                if (File.Exists(KeptPath))
                    kept = Files.FromJson<Kept>(File.ReadAllText(KeptPath));
            }
            catch (Exception exception)
            {
                Logs.LogWarning($"Custom Shirts: {exception.Message}");
            }
            kept ??= new Kept();
            kept.worn = (kept.worn ?? new List<Entry>()).Where(entry => entry?.id != null).ToList();
            kept.favorites ??= new List<string>();
            return kept;
        }

        private static void Save(string path, object value)
        {
            try
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllText(path, Files.ToJson(value));
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                Logs.LogWarning($"Custom Shirts: {exception.Message}");
            }
        }

        private static void Scan(bool force)
        {
            if (scanning)
            {
                again |= force;
                return;
            }
            if (scanned && !force || ShirtMod.Here && (ShirtMod.TooOld || !ShirtMod.Ready))
                return;
            scanning = scanned = true;
            Coroutines.instance.StartCoroutine(ShirtMod.Here ? ScanMod() : ScanFiles());
        }

        private static void ScanDone()
        {
            scanning = false;
            toRead = 0;
            Dress();
            ShirtNet.Refresh();
            Rebuild(true);
            if (!again)
                return;
            again = false;
            Scan(true);
        }

        private static IEnumerator ScanMod()
        {
            Directory.CreateDirectory(Folder);
            yield return ShirtMod.Feed(ShirtFiles.Find(Folder), path => Logs.LogWarning($"Custom Shirts: {Path.GetFileName(path)} does not work"));
            shirts.Clear();
            foreach (Shirt shirt in ShirtMod.List())
                shirts[shirt.info.id] = shirt;
            ScanDone();
        }

        private static IEnumerator ScanFiles()
        {
            // The folders of GorillaShirts are only read, so the shirts you got for it still work after you removed it
            List<(string path, long size, long time)> files = new List<(string, long, long)>();
            Dictionary<string, ShirtInfo> index = null;
            Task look = Task.Run(() =>
            {
                Directory.CreateDirectory(Folder);
                foreach (string path in ShirtFiles.Find(Folder).Concat(ShirtFiles.Find("BepInEx/plugins")))
                {
                    FileInfo file = new FileInfo(path);
                    files.Add((path, file.Length, file.LastWriteTimeUtc.Ticks));
                }
                if (File.Exists(IndexPath))
                    index = Files.FromJson<Dictionary<string, ShirtInfo>>(File.ReadAllText(IndexPath));
            });
            while (!look.IsCompleted)
                yield return null;
            if (look.IsFaulted)
                Logs.LogWarning($"Custom Shirts: {look.Exception.InnerException.Message}");
            index ??= new Dictionary<string, ShirtInfo>();

            Dictionary<string, Shirt> before = shirts.Values.ToDictionary(shirt => shirt.path), found = new Dictionary<string, Shirt>();
            Dictionary<string, ShirtInfo> saved = new Dictionary<string, ShirtInfo>();
            HashSet<(string, long)> copies = new HashSet<(string, long)>();
            List<Shirt> unknown = new List<Shirt>();
            void Add(Shirt shirt)
            {
                saved[shirt.path] = shirt.info;
                if (!found.ContainsKey(shirt.info.id))
                    found[shirt.info.id] = shirt;
            }
            foreach ((string path, long size, long time) in files)
            {
                if (!copies.Add((Path.GetFileName(path), size)))
                    continue;
                if (before.TryGetValue(path, out Shirt same) && same.info.size == size && same.info.time == time && !same.info.broken)
                    Add(same);
                else if (index.TryGetValue(path, out ShirtInfo info) && info?.id != null && info.size == size && info.time == time)
                    Add(new Shirt(path) { info = info });
                else
                    unknown.Add(new Shirt(path));
            }

            toRead = unknown.Count;
            int broken = 0;
            foreach (Shirt shirt in unknown)
            {
                (long size, long time) = files.Where(file => file.path == shirt.path).Select(file => (file.size, file.time)).First();
                bool done = false;
                shirt.Load(() => done = true);
                while (!done)
                    yield return null;
                toRead--;
                if (shirt.info.broken)
                {
                    broken++;
                    continue;
                }
                (shirt.info.size, shirt.info.time) = (size, time);
                Add(shirt);
                Shirt.Sweep(true);
            }

            shirts.Clear();
            foreach (KeyValuePair<string, Shirt> pair in found)
                shirts[pair.Key] = pair.Value;
            Save(IndexPath, saved);
            if (broken > 0)
                Notifications.SendFormat("red", "SHIRTS", broken == 1 ? "One shirt file is broken, so it was skipped." : $"{broken} shirt files are broken, so they were skipped.");
            ScanDone();
        }

        #endregion

        #region Wearing

        private static List<Entry> Current => ShirtStand.Here ? tried : Worn;

        private static bool IsOn(Shirt shirt) =>
            ShirtMod.Here && !ShirtStand.Here ? modWorn.Contains(shirt.info.id) : Current.Any(entry => entry.id == shirt.info.id);

        private static List<string> modWorn = new List<string>();

        private static void Changed()
        {
            if (ShirtMod.Here)
                modWorn = ShirtMod.Ready ? ShirtMod.Worn() : new List<string>();
            else
            {
                Save(KeptPath, Read());
                Dress();
            }
            ShirtStand.Dress(Picks(tried));
            Rebuild(false);
        }

        /// <summary>Puts a shirt on over nothing that it clashes with, or takes it off.</summary>
        private static void Pick(Shirt shirt)
        {
            if (!Need())
                return;
            selected = shirt;
            if (ShirtMod.Here && !ShirtStand.Here)
                ShirtMod.Toggle(shirt);
            else
            {
                List<Entry> entries = Current;
                if (entries.RemoveAll(entry => entry.id == shirt.info.id) == 0)
                {
                    entries.RemoveAll(entry => Find(entry.id, 0) is Shirt other && !ShirtWearer.Fit(shirt, other));
                    entries.Add(new Entry { id = shirt.info.id, color = ShirtMod.Here ? ShirtMod.ColorOf(shirt) : -1 });
                }
            }
            Changed();
        }

        private static void TakeOff()
        {
            if (!Need())
                return;
            if (ShirtMod.Here && !ShirtStand.Here)
                foreach (string id in ShirtMod.Worn())
                {
                    if (shirts.TryGetValue(id, out Shirt shirt))
                        ShirtMod.Toggle(shirt);
                }
            else
                Current.Clear();
            Changed();
        }

        private static void WearRandom()
        {
            Shirt[] choices = shirts.Values.Where(shirt => !shirt.info.broken && !IsOn(shirt)).ToArray();
            if (choices.Length == 0)
                Notifications.SendFormat("red", "SHIRTS", "You have no more shirts. Get some in Download Shirt Packs.");
            else
                Pick(choices[Random.Range(0, choices.Length)]);
        }

        public static void StandOn()
        {
            if (!Need() || References.LocalRig == null)
                return;
            if (!ShirtStand.Here)
                tried = ShirtMod.Here
                    ? ShirtMod.Worn().Select(id => new Entry { id = id }).ToList()
                    : Worn.Select(entry => new Entry { id = entry.id, color = entry.color }).ToList();
            ShirtStand.Show(Picks(tried));
            Changed();
        }

        private static void StandOff()
        {
            if (!ShirtStand.Here)
                return;
            ShirtStand.Hide();
            Rebuild(false);
        }

        private static void WearStand()
        {
            if (!ShirtStand.Here || !Need())
                return;
            List<Entry> outfit = tried;
            StandOff();
            if (!ShirtMod.Here)
                Read().worn = outfit;
            else
            {
                List<string> worn = ShirtMod.Worn();
                foreach (string id in worn.Where(id => outfit.All(entry => entry.id != id)).Concat(outfit.Select(entry => entry.id).Where(id => !worn.Contains(id))).ToArray())
                    if (shirts.TryGetValue(id, out Shirt shirt) && ShirtMod.Worn().Contains(id) == worn.Contains(id))
                        ShirtMod.Toggle(shirt);
            }
            Changed();
        }

        private static void ChangeColor()
        {
            if (selected == null || !selected.info.features.HasFlag(ShirtFeature.CustomColours) || !Need())
            {
                Notifications.SendFormat("red", "SHIRTS", "Pick a shirt that can change color first.");
                return;
            }
            Shirt shirt = selected;
            Entry entry = Current.Find(worn => worn.id == shirt.info.id);
            int now = ShirtMod.Here ? ShirtMod.ColorOf(shirt) : entry?.color ?? -1;
            Color start = now != -1 ? ShirtWearer.Unpack(now) : References.LocalRig != null ? References.LocalRig.playerColor : Color.white;
            void Set(int color)
            {
                if (ShirtMod.Here)
                    ShirtMod.Paint(shirt, color);
                foreach (Entry worn in Worn.Concat(tried))
                    if (worn.id == shirt.info.id)
                        worn.color = color;
                Dress();
                ShirtStand.Dress(Picks(tried));
            }
            Prompt($"Pick a color for {Clean(shirt.info.name)}.", start, color => Set(ShirtWearer.Pack(color)), ("Done", Changed), ("My Color", () =>
            {
                Set(-1);
                Changed();
            }));
        }

        private static void Favorite()
        {
            if (selected == null)
            {
                Notifications.SendFormat("red", "SHIRTS", "Pick a shirt first.");
                return;
            }
            if (!Read().favorites.Remove(selected.info.id))
                kept.favorites.Add(selected.info.id);
            Save(KeptPath, kept);
            Rebuild(false);
        }

        #endregion

        #region Menu

        private static string Clean(string text, int length = 40)
        {
            text = NoRichtextTags(text ?? "").Replace('\n', ' ').Replace('\r', ' ').Trim();
            return text.Length > length ? text.Substring(0, length) + "..." : text;
        }

        private static Module Row(string name, Action method, string toolTip, string shown = null) =>
            new Module { name = name, displayName = shown, method = method, isTogglable = false, toolTip = toolTip, legal = true };

        private static Module Label(string text) => new Module { name = text, label = true, legal = true };

        /// <summary>Called once when the menu starts.</summary>
        public static Module[] Start()
        {
            Manager.OnCategoryChanged += () =>
            {
                if (Manager.CurrentCategoryName != Wardrobe)
                    return;
                Scan(false);
                if (ShirtMod.Here && !ShirtMod.TooOld && ShirtMod.Ready)
                    modWorn = ShirtMod.Worn();
                Rebuild(false);
            };
            return new[] { Row("Exit Shirt Wardrobe", () => Manager.CurrentCategoryName = "Identity & Cosmetic Mods", "Returns you back to the identity and cosmetic mods.") };
        }

        private static void Rebuild(bool reload)
        {
            List<Module> rows = new List<Module>
            {
                Row("Exit Shirt Wardrobe", () => Manager.CurrentCategoryName = "Identity & Cosmetic Mods", "Returns you back to the identity and cosmetic mods."),
                Row("Shirt Stand", ShirtStand.Here ? (Action)StandOff : StandOn, "Puts a copy of you on a turning stand. While it's there, the shirts you pick go on it instead of you.", ShirtStand.Here ? "Remove Shirt Stand" : "Shirt Stand")
            };
            if (ShirtStand.Here)
                rows.Add(Row("Wear Stand Outfit", WearStand, "Puts the shirts of the stand on you and takes the stand away."));
            rows.Add(Row("Take Off All Shirts", TakeOff, "Takes off every shirt."));
            rows.Add(Row("Random Shirt", WearRandom, "Puts on a random shirt you have."));
            rows.Add(Row("Search Shirts", Search, "Finds shirts by their name, pack or author."));
            rows.Add(Row("Download Shirt Packs", OpenDownloads, "Shows the packs of the GorillaShirts mod that you can download."));
            rows.Add(Row("Open Shirts Folder", () =>
            {
                Directory.CreateDirectory(Folder);
                Files.Start("explorer.exe", $"\"{Path.GetFullPath(Folder)}\"");
            }, "Opens the folder on your PC that your .gshirt and .shirt files go in."));
            rows.Add(Row("Refresh Shirts", () => Scan(true), "Looks for new files in your shirts folder."));
            if (scanning)
                rows.Add(Label(toRead > 0 ? $"Reading {toRead} new shirts..." : "Looking for shirts..."));
            else if (shirts.Count == 0)
                rows.Add(Label("You have no shirts yet"));
            else
            {
                rows.Add(Row("Worn Shirts", () => Open("Worn Shirts", () => shirts.Values.Where(IsOn)), "Shows the shirts that are on."));
                rows.Add(Row("Favorite Shirts", () => Open("Favorite Shirts", () => shirts.Values.Where(shirt => Read().favorites.Contains(shirt.info.id))), "Shows your favorite shirts."));
                rows.Add(Row("All Shirts", () => Open("All Shirts", () => shirts.Values), "Shows every shirt you have."));
                foreach (var pack in shirts.Values.GroupBy(shirt => shirt.info.pack).OrderBy(pack => pack.Key, StringComparer.OrdinalIgnoreCase))
                {
                    string name = pack.Key;
                    rows.Add(Row("Shirt Pack " + name, () => Open(name, () => shirts.Values.Where(shirt => shirt.info.pack == name)), $"Shows the {pack.Count()} shirts of this pack.", $"{Clean(name)} {Bracket("green", pack.Count().ToString())}"));
                }
            }
            Manager.modules[Wardrobe] = rows.ToArray();
            if (listed != null)
                BuildList();
            if (reload && (Manager.CurrentCategoryName == Wardrobe || Manager.CurrentCategoryName == Shown))
                Frontend.Core.ReloadMenu();
        }

        private static void Open(string name, Func<IEnumerable<Shirt>> which)
        {
            (listName, listed) = (name, which);
            BuildList();
            Manager.CurrentCategoryName = Shown;
        }

        private static void BuildList()
        {
            string picked = selected == null ? "None" : Clean(selected.info.name, 16);
            List<Module> rows = new List<Module>
            {
                Row("Exit Shirt List", () => Manager.CurrentCategoryName = Wardrobe, "Returns you back to the wardrobe."),
                Row("Change Shirt Color", ChangeColor, "Changes the color of the shirt you picked last, if it can have one.", $"Change Shirt Color {Bracket("green", picked)}"),
                Row("Favorite Shirt", Favorite, "Adds the shirt you picked last to your favorites, or removes it.", $"{(selected != null && Read().favorites.Contains(selected.info.id) ? "Unfavorite" : "Favorite")} Shirt {Bracket("green", picked)}")
            };
            foreach (Shirt shirt in listed().Where(shirt => !shirt.info.broken).OrderBy(shirt => shirt.info.name, StringComparer.OrdinalIgnoreCase))
            {
                ShirtInfo info = shirt.info;
                string by = string.IsNullOrWhiteSpace(info.author) ? "" : $" by {Clean(info.author, 60)}";
                rows.Add(Row("Shirt " + info.id, () => Pick(shirt), $"{Clean(info.name)}{by}, from {Clean(info.pack)}. {Clean(info.about, 160)}", IsOn(shirt) ? $"{Clean(info.name)} {Bracket("green", "On")}" : Clean(info.name)));
            }
            if (rows.Count == 3)
                rows.Add(Label($"Nothing in {Clean(listName)}"));
            Manager.modules[Shown] = rows.ToArray();
        }

        private static void Search() => Prompt("Search for a shirt.", true, ("Search", () =>
        {
            string[] words = keyboardInput.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            Open("Search", () => shirts.Values.Where(shirt => words.All(word => $"{shirt.info.id} {shirt.info.author}".Contains(word, StringComparison.OrdinalIgnoreCase))));
            Frontend.Core.ReloadMenu();
        }), ("Cancel", null));

        private static void OpenDownloads()
        {
            BuildDownloads();
            Manager.CurrentCategoryName = Downloads;
            ShirtPacks.Refresh(problem =>
            {
                if (problem != null)
                    Notifications.SendFormat("red", "SHIRTS", problem);
                BuildDownloads();
                if (Manager.CurrentCategoryName == Downloads)
                    Frontend.Core.ReloadMenu();
            });
        }

        private static string Size(ShirtPacks.Pack pack) => pack.size > 0 ? $"{pack.size / 1048576f:0.0} MB" : "?";

        private static void BuildDownloads()
        {
            List<Module> rows = new List<Module> { Row("Exit Shirt Downloads", () => Manager.CurrentCategoryName = Wardrobe, "Returns you back to the wardrobe.") };
            if (ShirtPacks.Busy || ShirtPacks.All.Count == 0)
                rows.Add(Label(ShirtPacks.Busy ? "Loading the packs..." : "The packs could not be loaded"));
            foreach (ShirtPacks.Pack pack in ShirtPacks.All)
                rows.Add(Row("Get Shirt Pack " + pack.Title, () => Ask(pack), $"{Clean(pack.Title)} by {Clean(pack.Author, 80)}. {Clean(pack.Description, 160)}",
                    $"{Clean(pack.Title)} {Bracket("green", pack.Installed ? "Installed" : Size(pack))}"));
            Manager.modules[Downloads] = rows.ToArray();
        }

        private static void Ask(ShirtPacks.Pack pack)
        {
            if (ShirtPacks.Busy)
                return;
            void Get()
            {
                Shirt.Sweep(true);
                Notifications.SendFormat("green", "SHIRTS", $"Downloading {Clean(pack.Title)}...");
                ShirtPacks.Download(pack, (saved, problem) => Finish(problem, $"Got {saved} shirts of {Clean(pack.Title)}."));
            }
            string about = $"{Clean(pack.Title)} by {Clean(pack.Author, 80)}, {Size(pack)}, from the GitHub page of the GorillaShirts mod.";
            if (pack.Installed)
                Prompt(about, ("Download Again", Get), ("Remove", () =>
                {
                    Shirt.Sweep(true);
                    Finish(ShirtPacks.Remove(pack), $"Removed {Clean(pack.Title)}.");
                }), ("Cancel", null));
            else
                Prompt("Download " + about, ("Download", Get), ("Cancel", null));
        }

        private static void Finish(string problem, string done)
        {
            Notifications.SendFormat(problem == null ? "green" : "red", "SHIRTS", problem ?? done);
            BuildDownloads();
            if (Manager.CurrentCategoryName == Downloads)
                Frontend.Core.ReloadMenu();
            Scan(true);
        }

        #endregion
    }
}
