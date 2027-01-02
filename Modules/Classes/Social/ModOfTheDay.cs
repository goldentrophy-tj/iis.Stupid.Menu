/*
 * ii's Stupid Menu  Modules/Classes/Social/ModOfTheDay.cs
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

using iiMenu.Modules.Classes.Minigames;
using iiMenu.Modules.Classes.Toys;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Interface;
using iiMenu.Modules.Categories;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using Valve.Newtonsoft.Json;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes.Social
{
    /// <summary>Shows a mod you never used on the main page, and turns it on for a minute when you ask.</summary>
    public static class ModOfTheDay
    {
        public const string User = "Mod Of The Day";
        private const string TryName = "Try Mod Of The Day";
        private const float TryTime = 60f;

        private sealed class Kept
        {
            public string Day, Mod;
            public HashSet<string> Used = new HashSet<string>();
        }

        private static readonly string path = $"{PluginInfo.BaseDirectory}/iiMenu_ModOfTheDay.json";
        private static Kept kept;
        private static bool on, changed;
        private static Module trying;
        private static float until, checkAt;
        private static int seenVersion = -1;

        // The menu marks what is fair for everyone as legal. Its tooltips say when a mod needs somebody else
        private static readonly Regex otherPlayers = new Regex(@"\b(guns?|all|every(one|body)|any(one|body)|some(one|body)|others?|who|whoever|people|players?|friends?|them|their|lobby|room|servers?|bots?|microphone|soundboard|discord|disconnect(ing)?|banned|admin|report(s|ed)?|crash(es|ed)?|kick(s|ed)?)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly string[] skippedCategories = { "Overpowered", "Experimental", "Detected", "Legacy", "Admin", "Patreon", "Givers", "Bots", "Settings", "Checks", "Safety", "Microphone", "Gore", "Internal", "Temporary", "Anti Cheat", "Master", "Macros", "Category", "Friends", "Anime", "Weapon", "Disasters", "Identity" };
        private static readonly string[] skippedStarts = { "Disable ", "Friends Only ", "Fix ", "Anti ", "Exit ", "No " };

        /// <summary>If a mod is harmless enough to suggest: fair, only about you, and not one of the risky categories.</summary>
        public static bool Suits(string category, Module module) =>
            module != null && module.isTogglable && module.legal && !module.label && !module.detected && !module.legacy && !module.warning && !module.master && !module.graphic && !module.patreon && !module.subscription && !module.excludeFromSave && !module.isSetting &&
            module.name != User && !skippedCategories.Any(category.Contains) && !skippedStarts.Any(module.name.StartsWith) &&
            !otherPlayers.IsMatch(Strings.NoRichtextTags($"{module.name} {module.displayName} {module.toolTip}", " "));

        private static List<Module> Suggestions()
        {
            List<Module> found = new List<Module>();
            HashSet<Module> risky = new HashSet<Module>(Manager.modules.Where(list => list.Key == "Detected Mods" || list.Key == "Overpowered Mods" || list.Key == "Experimental Mods").SelectMany(list => list.Value));
            foreach (KeyValuePair<string, Module[]> list in Manager.modules)
                foreach (Module module in list.Value)
                    if (Suits(list.Key, module) && !risky.Contains(module) && !module.enabled && !kept.Used.Contains(module.name.ClearTags()) && !found.Contains(module) && !NeedsAnother(module) && AutoSetups.Allowed(module))
                        found.Add(module);
            return found;
        }

        // "Minecraft Creative" does nothing without "Minecraft"
        private static bool NeedsAnother(Module module)
        {
            for (int space = module.name.IndexOf(' '); space > 0; space = module.name.IndexOf(' ', space + 1))
                if (Manager.GetIndex(module.name.Substring(0, space)) is Module other && other.isTogglable && !other.label)
                    return true;
            return false;
        }

        public static bool Holds(Module module) => trying != null && trying == module;

        public static void Enable()
        {
            Load();
            on = true;
            checkAt = 0f;
        }

        public static void Disable()
        {
            on = false;
            StopTrying(false);
            Save();
        }

        private static void Load()
        {
            try
            {
                if (File.Exists(path))
                    kept = JsonConvert.DeserializeObject<Kept>(File.ReadAllText(path));
            }
            catch (Exception e) { Logs.LogError($"Could not read the mod of the day: {e.Message}"); }
            kept ??= new Kept();
            kept.Used ??= new HashSet<string>();
            foreach (string name in Safety.ModHistoryNames())
                kept.Used.Add(name);
        }

        private static void Save()
        {
            changed = false;
            try { File.WriteAllText(path, JsonConvert.SerializeObject(kept)); }
            catch (Exception e) { Logs.LogError($"Could not save the mod of the day: {e.Message}"); }
        }

        /// <summary>Called for every mod that is turned on.</summary>
        public static void Used(string name)
        {
            if (on && kept.Used.Add(name.ClearTags()))
                changed = true;
        }

        public static void Update()
        {
            if (trying != null)
            {
                if (!trying.enabled && !MiniPause.IsPaused(trying) || trying.enabled && !trying.borrowed)
                    trying = null;
                else if (Time.unscaledTime >= until)
                    StopTrying(true);
            }
            if (Time.unscaledTime < checkAt || Backend.Preferences.IsApplyingPreferences)
                return;
            checkAt = Time.unscaledTime + 1f;

            if (seenVersion != Module.StateVersion)
            {
                seenVersion = Module.StateVersion;
                foreach (Module[] list in Manager.modules.Values)
                    foreach (Module module in list)
                        if (module != null && module.enabled && !module.borrowed && kept.Used.Add(module.name.ClearTags()))
                            changed = true;
            }

            string today = DateTime.Now.ToString("yyyy-MM-dd");
            Module shown = Manager.GetIndex(kept.Mod);
            if (kept.Day != today || shown == null || shown.detected)
            {
                List<Module> choices = Suggestions();
                kept.Day = today;
                kept.Mod = choices.Count > 0 ? choices[Random.Range(0, choices.Count)].name : null;
                shown = Manager.GetIndex(kept.Mod);
                changed = true;
            }
            if (changed)
                Save();

            Module row = Manager.GetIndex(TryName);
            row.displayName = trying != null ? $"Trying {Plain(trying)} {Strings.Bracket("green", Mathf.CeilToInt(until - Time.unscaledTime) + "s")}" : shown != null ? $"{User} {Strings.Bracket("green", Plain(shown))}" : $"{User} {Strings.Bracket("green", "All Used")}";
            row.toolTip = trying != null ? "Turns the mod you are trying off again." : shown != null ? $"Turns on {Plain(shown)} for a minute. {shown.toolTip}" : "You used every mod that could be shown here.";
        }

        private static string Plain(Module module) => Strings.NoRichtextTags(module.RenderName);

        /// <summary>The main page with the two rows of this mod below its first ones.</summary>
        public static IEnumerable<Module> MainRows(IEnumerable<Module> rows)
        {
            if (!on)
                return rows;
            List<Module> list = rows.ToList();
            list.InsertRange(Mathf.Min(2, list.Count), new[] { Manager.GetIndex(TryName), Manager.GetIndex("Surprise Me") });
            return list;
        }

        private static void StopTrying(bool over)
        {
            Module module = trying;
            if (module == null)
                return;
            // Cleared after, so a round that paused it still knows it is not yours
            bool lent = module.borrowed || MiniPause.IsPaused(module);
            if (lent)
                AutoSetups.TakeBack(module);
            trying = null;
            checkAt = 0f;
            if (lent && over)
                Notifications.SendFormat("purple", "MOD OF THE DAY", $"The minute is over, so {Plain(module)} is off again. It is in {Manager.modules.First(list => list.Value.Contains(module)).Key}.");
        }

        private static void Try(Module module)
        {
            StopTrying(false);
            if (module.enabled)
            {
                Notifications.SendFormat("purple", "MOD OF THE DAY", $"{Plain(module)} is on already.");
                return;
            }
            trying = module;
            if (!AutoSetups.Lend(module))
            {
                trying = null;
                Notifications.SendFormat("red", "ERROR", $"{Plain(module)} could not be turned on.");
                return;
            }
            until = Time.unscaledTime + TryTime;
            checkAt = 0f;
            Used(module.name);
            Notifications.SendFormat("purple", "MOD OF THE DAY", $"{Plain(module)} is on for a minute. {module.toolTip}");
        }

        public static void TryToday()
        {
            ToyPlayer.TurnOn(User);
            if (trying != null)
            {
                StopTrying(false);
                return;
            }
            Update();
            Module module = Manager.GetIndex(kept.Mod);
            if (module != null && AutoSetups.Allowed(module))
                Try(module);
            else
                Notifications.SendFormat("purple", "MOD OF THE DAY", "There is nothing to try today.");
        }

        public static void Surprise()
        {
            ToyPlayer.TurnOn(User);
            List<Module> choices = Suggestions();
            if (choices.Count == 0)
                Notifications.SendFormat("purple", "MOD OF THE DAY", "You used every mod that could be picked.");
            else
                Try(choices[Random.Range(0, choices.Count)]);
        }
    }
}
