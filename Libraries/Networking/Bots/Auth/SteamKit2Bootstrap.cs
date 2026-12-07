/*
 * ii's Stupid Menu  Libraries/Networking/Bots/Auth/SteamKit2Bootstrap.cs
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

using System;
using System.Reflection;
using iiMenu.Libraries.Core;
using Logs = iiMenu.Core.Logs;

namespace iiMenu.Libraries.Networking.Bots.Auth
{
    /// <summary>
    /// Fetches SteamKit2 through NugetLoader on first use and hands the loaded
    /// assembly to the reflection bridge. Nothing else in the bot code needs to
    /// know SteamKit2 exists at compile time.
    /// </summary>
    public static class SteamKit2Bootstrap
    {
        // Bump if a newer SteamKit2 is wanted; the flat-container URL is derived.
        public const string Version = "2.5.0";
        private const string PackageId = "SteamKit2";
        private const string MainDll = "SteamKit2.dll";

        private static bool ready;

        public static bool Ready => ready;

        /// <summary>Downloads (with a prompt) and loads SteamKit2, then calls back once.</summary>
        public static void Ensure(Action<bool> done)
        {
            if (ready)
            {
                done?.Invoke(true);
                return;
            }

            NugetLoader.Ensure(PackageId, Version, MainDll, assembly =>
            {
                try
                {
                    SteamKit2Reflection.Init(assembly);
                    ready = SteamKit2Reflection.Assembly != null;
                }
                catch (Exception e)
                {
                    Logs.LogError($"SteamKit2 init failed: {e.Message}");
                    ready = false;
                }
                done?.Invoke(ready);
            });
        }
    }
}
