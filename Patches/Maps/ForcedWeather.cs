/*
 * ii's Stupid Menu  Patches/Maps/ForcedWeather.cs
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

using HarmonyLib;
using WeatherType = BetterDayNightManager.WeatherType;

namespace iiMenu.Patches.Maps
{
    // The game skips its weather cycle while the time of day is frozen
    public class ForcedWeather
    {
        public static WeatherType? weather;

        private static bool Force(ref WeatherType result)
        {
            if (weather == null)
                return true;

            result = weather.Value;
            return false;
        }

        [HarmonyPatch(typeof(BetterDayNightManager), nameof(BetterDayNightManager.CurrentWeather))]
        public class CurrentWeather
        {
            private static bool Prefix(ref WeatherType __result) => Force(ref __result);
        }

        [HarmonyPatch(typeof(BetterDayNightManager), nameof(BetterDayNightManager.NextWeather))]
        public class NextWeather
        {
            private static bool Prefix(ref WeatherType __result) => Force(ref __result);
        }

        [HarmonyPatch(typeof(BetterDayNightManager), nameof(BetterDayNightManager.LastWeather))]
        public class LastWeather
        {
            private static bool Prefix(ref WeatherType __result) => Force(ref __result);
        }
    }
}
