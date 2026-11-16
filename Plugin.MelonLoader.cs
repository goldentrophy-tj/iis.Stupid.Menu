/*
 * ii's Stupid Menu  Plugin.MelonLoader.cs
 * A mod menu for Gorilla Tag with over 2000+ mods
 *
 * Copyright (C) 2026  Goldentrophy Software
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

using MelonLoader;
using iiMenu.Core;
using iiMenu.Libraries.Core;

[assembly: MelonInfo(typeof(iiMenu.PluginMelonLoader), iiMenu.PluginInfo.Name, iiMenu.PluginInfo.Version, "Goldentrophy Software")]
[assembly: MelonOptionalDependencies("BepInEx")]
namespace iiMenu
{
    public class PluginMelonLoader : MelonMod
    {
        public override void OnInitializeMelon()
        {
            Logs.SetLogger((level, msg) =>
            {
                switch (level)
                {
                    case Level.Error:
                        LoggerInstance.Error(msg);
                        break;
                    case Level.Warning:
                        LoggerInstance.Warning(msg);
                        break;
                    default:
                        LoggerInstance.Msg(msg);
                        break;
                }
            });

            try
            {
                Bootstrapper.Initialize();
            }
            catch (System.Exception ex)
            {
                MelonLogger.Error($"Failed to initialize: {ex}");
            }
        }

        public override void OnDeinitializeMelon() =>
            Instance.UnloadMenu();
    }
}
