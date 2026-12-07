/*
 * ii's Stupid Menu  Libraries/Core/BridgeHashes.cs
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

namespace iiMenu.Libraries.Core
{
    /// <summary>
    /// SHA256 hashes of the bridge DLLs this build was validated against, used
    /// to verify downloaded bridges match the running menu version.
    /// Rebuild the bridges with RebuildBridges=true and update these if changed.
    /// </summary>
    internal static class BridgeHashes
    {
        public const string BananaOS = "3BEF60285CD2E6722F807AFD7CD6DC9583DCDC2586137C26029701DB1BD993D4";
        public const string ComputerInterface = "BE38B10056C33FCE99436FA96BBA17A653BA99D2AD4FF7DAC16874BBE4D77079";

        public static string Get(string file)
        {
            switch (file)
            {
                case "BananaOS.dll": return BananaOS;
                case "ComputerInterface.dll": return ComputerInterface;
            }

            return null;
        }
    }
}
