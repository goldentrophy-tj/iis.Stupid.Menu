/*
 * ii's Stupid Menu  Modules/Classes/Social/AutoSetups.cs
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

using iiMenu.Modules.Classes.Gore;
using iiMenu.Modules.Classes.Minigames;
using GorillaGameModes;
using iiMenu.Backend;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Interface;
using iiMenu.Libraries.Networking;
using iiMenu.Modules.Categories;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Valve.Newtonsoft.Json;
using static iiMenu.Frontend.Keyboard;
using static iiMenu.Frontend.Prompts;

namespace iiMenu.Modules.Classes.Social
{
    /// <summary>Mods that are on while you are in a place, a mode or a kind of room, and off again when you leave.</summary>
    public static class AutoSetups
    {
        public const string User = "Auto Setups";
        private const int MostSetups = 30, MostMods = 60, MostLines = 20;
        private const float CheckTime = 0.5f, SettleTime = 1f;
        private const string Any = "Any";

        public sealed class Setup
        {
            public string Place = Any, Mode = Any, Room = Any;
            public List<string> Mods = new List<string>();

            [JsonIgnore]
            public string Title => Place == Any && Mode == Any && Room == Any ? "Everywhere" : string.Join(", ", new[] { Place, Mode, Room }.Where(part => part != Any));

            public bool Fits(string place, string mode, string room, bool modded) =>
                (Place == Any || Place == place) && (Mode == Any || Mode == mode) && (Room == Any || Room == room || Room == "Modded" && modded);
        }

        private static readonly string path = $"{PluginInfo.BaseDirectory}/iiMenu_AutoSetups.json";
        private static readonly string[] rooms = { Any, "No Room", "Public", "Private", "Modded" };
        private static readonly string[] places = new[] { Any }.Concat(Categories.Movement.mapData.Keys).ToArray();
        private static readonly string[] modes = new[] { Any }.Concat(Enum.GetNames(typeof(GameModeType)).Where(name => name != "None" && name != "Count")).ToArray();

        private static readonly SetupKeeper keeper = new SetupKeeper(Look, TurnOn, TurnOff);
        private static readonly List<string> changes = new List<string>();
        private static List<Setup> setups;
        private static (string place, string mode, string room, bool modded) here, seen;
        private static float checkAt, seenAt;
        private static bool on;

        private static List<Setup> Setups
        {
            get
            {
                if (setups != null)
                    return setups;
                try
                {
                    if (File.Exists(path))
                        setups = JsonConvert.DeserializeObject<List<Setup>>(File.ReadAllText(path));
                }
                catch (Exception e)
                {
                    Logs.LogError($"Could not read the auto setups: {e.Message}");
                    try { File.Copy(path, path + ".broken", true); }
                    catch (Exception swallowed) { Logs.Debug(swallowed); }
                }
                setups = (setups ?? new List<Setup>()).Where(setup => setup != null).Take(MostSetups).ToList();
                foreach (Setup setup in setups)
                {
                    setup.Place ??= Any;
                    setup.Mode ??= Any;
                    setup.Room ??= Any;
                    setup.Mods = (setup.Mods ?? new List<string>()).Where(mod => mod != null).Distinct().Take(MostMods).ToList();
                }
                return setups;
            }
        }

        private static void Save()
        {
            seenAt = 0f;
            checkAt = 0f;
            try { File.WriteAllText(path, JsonConvert.SerializeObject(Setups, Formatting.Indented)); }
            catch (Exception e) { Logs.LogError($"Could not save the auto setups: {e.Message}"); }
        }

        #region Turning mods on and off

        public static bool Holds(Module module) => !keeper.Idle && keeper.Holds(module.name);

        /// <summary>What may be turned on without you: nothing detected, nothing that first asks you something, and no settings of this mod itself.</summary>
        public static bool Allowed(Module module) =>
            module != null && module.isTogglable && !module.label && !module.detected && !module.legacy && !module.excludeFromSave && module.name != User &&
            !(module.patreon && !Patreon.LoggedIn) && !GoreMods.Blocked(module) && !Manager.modules["Detected Mods"].Contains(module);

        private static SetupKeeper.State Look(string name)
        {
            Module module = Manager.GetIndex(name);
            if (module == null)
                return SetupKeeper.State.Busy;
            if (MiniPause.IsPaused(module))
                return keeper.Holds(name) ? SetupKeeper.State.Lent : SetupKeeper.State.Yours;
            if (!module.enabled)
                return SetupKeeper.State.Off;
            return !module.borrowed ? SetupKeeper.State.Yours : keeper.Holds(name) ? SetupKeeper.State.Lent : SetupKeeper.State.Busy;
        }

        private static bool TurnOn(string name) => Lend(Manager.GetIndex(name));

        private static void TurnOff(string name) => TakeBack(Manager.GetIndex(name));

        /// <summary>Turns a mod on without saving it as on. Touching it by hand makes it yours.</summary>
        internal static bool Lend(Module module)
        {
            if (!Allowed(module) || module.enabled)
                return false;
            module.enabled = true;
            module.borrowed = true;
            Notifications.arraylistVersion++;
            try { module.enableMethod?.Invoke(); }
            catch (Exception e)
            {
                Logs.LogError($"Could not turn on {module.name}: {e}");
                TakeBack(module);
                return false;
            }
            return true;
        }

        internal static void TakeBack(Module module)
        {
            if (module == null)
                return;
            MiniPause.Forget(module);
            if (!module.enabled)
                return;
            GunLibrary.Release(module);
            module.enabled = false;
            Notifications.arraylistVersion++;
            try { module.disableMethod?.Invoke(); }
            catch (Exception e) { Logs.LogError($"Could not turn off {module.name}: {e}"); }
        }

        public static void Enable()
        {
            on = true;
            seenAt = checkAt = 0f;
            seen = here = default;
        }

        public static void Disable()
        {
            on = false;
            if (keeper.Update(Array.Empty<string>()))
                Tell("Auto Setups is off");
        }

        public static void Update()
        {
            if (Time.unscaledTime < checkAt || Preferences.IsApplyingPreferences || References.LocalRig == null)
                return;
            checkAt = Time.unscaledTime + CheckTime;

            (string, string, string, bool) now = Now();
            if (now != seen)
            {
                seen = now;
                seenAt = Time.unscaledTime;
            }
            // Zones flicker at their borders, and a room has no mode for a moment while you join it
            if (Time.unscaledTime < seenAt + SettleTime)
                return;
            here = seen;

            HashSet<string> wanted = new HashSet<string>();
            foreach (Setup setup in Setups)
                if (Fits(setup))
                    foreach (string mod in setup.Mods)
                        if (Allowed(Manager.GetIndex(mod)))
                            wanted.Add(mod);
            if (keeper.Update(wanted))
                Tell(string.Join(", ", new[] { here.place, here.mode, here.room }.Where(part => part != null)));
        }

        private static bool Fits(Setup setup) => setup.Fits(here.place, here.mode, here.room, here.modded);

        /// <summary>The map you are on, or null when it has no name.</summary>
        internal static string PlaceNow()
        {
            GTZone zone = References.LocalRig.zoneEntity != null ? References.LocalRig.zoneEntity.currentZone : GTZone.none;
            foreach (KeyValuePair<string, GTZone> map in Categories.Movement.mapData)
                if (map.Value == zone)
                    return map.Key;
            return null;
        }

        private static (string, string, string, bool) Now()
        {
            bool inRoom = Networking.InRoom;
            string mode = inRoom && ManagerRegistry.GorillaGameManager != null ? ManagerRegistry.GorillaGameManager.GameType().ToString() : null;
            return (PlaceNow(), mode, !inRoom ? "No Room" : ManagerRegistry.NetworkSystem.SessionIsPrivate ? "Private" : "Public", inRoom && Overpowered.IsModded(false));
        }

        private static void Tell(string where)
        {
            List<string> parts = new List<string>();
            if (keeper.TurnedOn.Count > 0)
                parts.Add($"turned on {List(keeper.TurnedOn)}");
            if (keeper.TurnedOff.Count > 0)
                parts.Add($"turned off {List(keeper.TurnedOff)}");
            Notifications.SendFormat("purple", "AUTO SETUPS", $"{where}: {string.Join(", ", parts)}.");

            string time = DateTime.Now.ToString("h:mm tt");
            changes.InsertRange(0, keeper.TurnedOn.Select(mod => $"<color=green>On</color> {Name(mod)} <color=grey>{time}, {where}</color>").Concat(keeper.TurnedOff.Select(mod => $"<color=red>Off</color> {Name(mod)} <color=grey>{time}, {where}</color>")));
            if (changes.Count > MostLines)
                changes.RemoveRange(MostLines, changes.Count - MostLines);
        }

        private static string Name(string mod) => Strings.NoRichtextTags(Manager.GetIndex(mod)?.RenderName ?? mod);

        private static string List(List<string> mods) =>
            string.Join(", ", mods.Take(5).Select(Name)) + (mods.Count > 5 ? $" and {mods.Count - 5} more" : "");

        #endregion

        #region Pages

        private static void Show(List<Module> rows)
        {
            Manager.modules["Temporary Category"] = rows.ToArray();
            Manager.CurrentCategoryName = "Temporary Category";
        }

        private static Module Row(string name, string text, Action press, string tip) =>
            new Module { name = "AutoSetup" + name, displayName = text, method = press, isTogglable = false, toolTip = tip, legal = true };

        private static Module Line(int index, string text) => new Module { name = "AutoSetupLine" + index, displayName = text, label = true, legal = true };

        public static void ShowSetups()
        {
            List<Module> rows = new List<Module>
            {
                Row("Exit", "Exit Auto Setups", () => Manager.CurrentCategoryName = "Important Mods", "Returns you back to the important mods."),
                Row("New", "New Setup", AddSetup, "Makes a setup for the place, mode and room you are in now. You can change those after."),
                Row("Changes", "Show Changes", ShowChanges, "Shows what Auto Setups turned on and off since you started the game.")
            };
            if (!on)
                rows.Add(Line(0, "<color=grey>Turn on Auto Setups to use these</color>"));
            for (int i = 0; i < Setups.Count; i++)
            {
                Setup setup = Setups[i];
                rows.Add(Row(i.ToString(), $"{setup.Title} {Strings.Bracket("green", setup.Mods.Count.ToString())}{(on && Fits(setup) ? " <color=green>on now</color>" : "")}", () => ShowSetup(setup), "Opens this setup to change it."));
            }
            Show(rows);
        }

        private static void ShowChanges()
        {
            List<Module> rows = new List<Module> { Row("Exit", "Exit Changes", ShowSetups, "Returns you back to your setups.") };
            for (int i = 0; i < changes.Count; i++)
                rows.Add(Line(i, changes[i]));
            if (changes.Count == 0)
                rows.Add(Line(0, "Nothing was changed yet"));
            Show(rows);
        }

        private static void AddSetup()
        {
            if (Setups.Count >= MostSetups)
            {
                Notifications.SendFormat("red", "ERROR", $"You can have {MostSetups} setups. Delete one first.");
                return;
            }
            (string place, string mode, string room, bool _) = References.LocalRig != null ? Now() : (null, null, null, false);
            Setup setup = new Setup { Place = place ?? Any, Mode = mode != null && modes.Contains(mode) ? mode : Any, Room = room ?? Any };
            Setups.Add(setup);
            Save();
            ShowSetup(setup);
        }

        private static Module Choice(string name, string[] options, Func<string> get, Action<string> set, string tip)
        {
            Module button = Row(name, null, null, tip);
            button.incremental = true;
            button.cycleValue = up =>
            {
                int index = Array.IndexOf(options, get());
                set(options[((index < 0 ? 0 : index + (up ? 1 : -1)) + options.Length) % options.Length]);
                button.displayName = $"{name} {Strings.Bracket("green", get())}";
                Save();
            };
            button.method = () => button.cycleValue(true);
            button.displayName = $"{name} {Strings.Bracket("green", get())}";
            return button;
        }

        private static void ShowSetup(Setup setup)
        {
            List<Module> rows = new List<Module>
            {
                Row("Exit", "Exit Setup", ShowSetups, "Returns you back to your setups."),
                Choice("Place", places, () => setup.Place, value => setup.Place = value, "Changes which map this setup is for."),
                Choice("Mode", modes, () => setup.Mode, value => setup.Mode = value, "Changes which game mode this setup is for."),
                Choice("Room", rooms, () => setup.Room, value => setup.Room = value, "Changes which kind of room this setup is for."),
                Row("Add", "Add Mod", () => AskMod(setup), "Searches for a mod to turn on in this setup."),
                Row("AddOn", "Add Mods That Are On", () => AddEnabled(setup), "Adds every mod you have on now. Settings and detected mods are left out."),
                Row("Delete", "<color=red>Delete Setup</color>", () => Prompt($"Delete the setup for {setup.Title}?", ("Delete", () =>
                {
                    Setups.Remove(setup);
                    Save();
                    ShowSetups();
                }), ("Cancel", null)), "Deletes this setup.")
            };
            for (int i = 0; i < setup.Mods.Count; i++)
            {
                string mod = setup.Mods[i];
                Module module = Manager.GetIndex(mod);
                string why = module == null ? " <color=grey>not in the menu</color>" : module.detected ? " <color=red>detected, stays off</color>" : !Allowed(module) ? " <color=yellow>can't be turned on for you</color>" : "";
                rows.Add(Row("Mod" + i, $"{Name(mod)}{why}", () =>
                {
                    setup.Mods.Remove(mod);
                    Save();
                    ShowSetup(setup);
                }, "Takes this mod out of the setup."));
            }
            if (setup.Mods.Count == 0)
                rows.Add(Line(0, "<color=grey>No mods yet</color>"));
            Show(rows);
        }

        private static void Add(Setup setup, string mod)
        {
            if (!setup.Mods.Contains(mod) && setup.Mods.Count < MostMods)
                setup.Mods.Add(mod);
        }

        private static IEnumerable<Module> Choices() =>
            Manager.modules.Where(list => list.Key != "Temporary Category").SelectMany(list => list.Value).Where(Allowed).Distinct();

        private static void AddEnabled(Setup setup)
        {
            foreach (Module module in Manager.modules.Where(list => !list.Key.Contains("Settings") && list.Key != "Temporary Category").SelectMany(list => list.Value).Where(module => module.enabled && !module.borrowed && Allowed(module)).ToArray())
                Add(setup, module.name);
            Save();
            ShowSetup(setup);
        }

        private static void AskMod(Setup setup) =>
            Prompt("Which mod should this setup turn on?", true, ("Search", () => Find(setup, keyboardInput)), ("Cancel", null));

        private static void Find(Setup setup, string text)
        {
            text = (text ?? "").Trim();
            if (text.Length == 0)
                return;
            bool Has(string name) => name != null && name.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0;
            Module[] found = Choices().Where(module => Has(Strings.NoRichtextTags(module.RenderName)) || Has(module.name) || module.aliases?.Any(Has) == true)
                .OrderBy(module => !module.name.StartsWith(text, StringComparison.OrdinalIgnoreCase)).ThenBy(module => module.name.Length).Take(40).ToArray();

            List<Module> rows = new List<Module> { Row("Exit", "Exit Search", () => ShowSetup(setup), "Returns you back to the setup.") };
            for (int i = 0; i < found.Length; i++)
            {
                Module module = found[i];
                rows.Add(Row("Found" + i, Strings.NoRichtextTags(module.RenderName), () =>
                {
                    Add(setup, module.name);
                    Save();
                    ShowSetup(setup);
                }, module.toolTip));
            }
            if (found.Length == 0)
                rows.Add(Line(0, "No mod found that may be turned on for you"));
            Show(rows);
        }

        #endregion
    }
}
