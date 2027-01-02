/*
 * ii's Stupid Menu  Modules/Classes/Sound/PlayerVolumes.cs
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
using iiMenu.Frontend.Classes;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace iiMenu.Modules.Classes.Sound
{
    /// <summary>How loud each player is for you, in steps of ten percent, kept by their ID.</summary>
    public static class PlayerVolumes
    {
        private const int Normal = 10;
        private const int Loudest = 30;

        private static string SavePath => $"{PluginInfo.BaseDirectory}/PlayerVolumes.txt";

        private static Dictionary<string, int> saved;
        private static Dictionary<string, int> Saved => saved ??= Parse(File.Exists(SavePath) ? File.ReadAllText(SavePath) : "");

        public static Dictionary<string, int> Parse(string text)
        {
            Dictionary<string, int> volumes = new Dictionary<string, int>();
            foreach (string line in text.Split('\n'))
            {
                int split = line.IndexOf(';');
                if (split > 0 && int.TryParse(line.Substring(split + 1), out int level) && level >= 0 && level <= Loudest && level != Normal)
                    volumes[line.Substring(0, split)] = level;
            }
            return volumes;
        }

        public static string Write(Dictionary<string, int> volumes)
        {
            StringBuilder text = new StringBuilder();
            foreach (KeyValuePair<string, int> volume in volumes)
                text.Append(volume.Key).Append(';').Append(volume.Value).Append('\n');
            return text.ToString();
        }

        private static void Save()
        {
            try { File.WriteAllText(SavePath, Write(Saved)); }
            catch (Exception e) { Logs.LogError($"Could not save player volumes: {e.Message}"); }
        }

        public static void Update()
        {
            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (rig.IsLocal()) continue;
                string id = rig.GetPlayer()?.UserId;
                VoiceVolume.Set(rig, VoiceLayer.Player, id != null && Saved.TryGetValue(id, out int level) ? level / (float)Normal : 1f);
            }
        }

        public static void Disable() => VoiceVolume.Clear(VoiceLayer.Player);

        public static Module Slider(NetPlayer player, string name, string label)
        {
            string id = player.UserId;
            return ButtonHelper.CreateNumeric(name, 0, Loudest, id != null && Saved.TryGetValue(id, out int level) ? level : Normal, v => Change(id, v), v => $"{v * 10}%",
                "Changes how loud this player is for you. It is remembered and turns on Player Volumes.", true, label, persist: false);
        }

        private static void Change(string id, int level)
        {
            if (string.IsNullOrEmpty(id)) return;

            if (level == Normal)
                Saved.Remove(id);
            else
                Saved[id] = level;
            Save();

            Module mod = Manager.GetIndex("Player Volumes");
            if (!mod.enabled)
                Manager.Toggle(mod);
        }

        public static void Open()
        {
            List<Module> buttons = new List<Module>
            {
                new Module { name = "Exit Player Volumes", method = () => Manager.CurrentCategoryName = "Fun Mods", isTogglable = false, legal = true, toolTip = "Returns you back to the fun mods." }
            };

            NetPlayer[] players = Networking.InRoom ? ManagerRegistry.NetworkSystem.PlayerListOthers : Array.Empty<NetPlayer>();
            if (players.Length == 0)
                buttons.Add(new Module { name = Networking.InRoom ? "No players in room" : "Not in a room", label = true, legal = true });
            for (int i = 0; i < players.Length; i++)
                buttons.Add(Slider(players[i], $"PlayerVolume{i}", players[i].NickName.ClearTags()));

            Manager.modules["Temporary Category"] = buttons.ToArray();
            Manager.CurrentCategoryName = "Temporary Category";
        }

        public static void Forget()
        {
            Saved.Clear();
            Save();
        }
    }
}
