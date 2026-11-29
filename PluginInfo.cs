/*
 * ii's Stupid Menu  PluginInfo.cs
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

namespace iiMenu
{
    public class PluginInfo
    {
        public const string GUID = "org.iidk.gorillatag.iimenu";
        public const string Name = "ii's Stupid Menu^2";
        public const string Description = "Created by @crimsoncauldron with love <3";
<<<<<<< HEAD
        public const string BuildTimestamp = "2026-11-29T20:43:31Z";
=======
        public const string BuildTimestamp = "2026-11-29T21:03:02Z";
>>>>>>> 4be9c54fcca9860f532e5c98824af9423acc7b54

        public const string Version = "2.0.0.0";

        public const string BaseDirectory =
#if LEGAL || LEGAL_DEBUG
            "iisStupidMenu/Legal";
#else
            "iisStupidMenu";
#endif

        public const string ServerAPI = "https://iidk.online";
        public static string GitMaster = "https://tianjo.cc/goldentrophy/iis.Stupid.Menu";
        public static string DonateMaster = "https://patreon.com/iiDk";
        public static string DiscordInvite = "https://discord.gg/iidk2";
        public static string GeneratedFileFooter => $"Text file generated with ii's Stupid Menu^2 || {GitMaster}";

        public const string ClientResourcePath = "iiMenu.Resources.Client";
        public static string ServerResourcePath
        {
            get => GitMaster + "/raw/branch/master/Resources/Server";
        }

        public const string Logo = @"••╹   ┏┓     • ┓  ┳┳┓      ^2
┓┓ ┏  ┗┓╋┓┏┏┓┓┏┫  ┃┃┃┏┓┏┓┓┏
┗┗ ┛  ┗┛┗┗┻┣┛┗┗┻  ┛ ┗┗ ┛┗┗┻
           ┛";

#if DEBUG || LEGAL_DEBUG
        public static bool BetaBuild = true;
#else
        public static bool BetaBuild = false;
#endif
    }
}
