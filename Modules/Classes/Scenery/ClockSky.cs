/*
 * ii's Stupid Menu  Modules/Classes/Scenery/ClockSky.cs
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

using iiMenu.Modules.Classes.Minecraft;
using iiMenu.Libraries.Interface;
using System;
using UnityEngine;
using static iiMenu.Frontend.Keyboard;
using static iiMenu.Frontend.Prompts;

namespace iiMenu.Modules.Classes.Scenery
{
    /// <summary>Turns the game's day so its sun stands where it stands outside, for your computer's clock or a town from the list. Nothing is looked up online.</summary>
    public static class ClockSky
    {
        private static readonly (string name, float latitude, float longitude)[] towns =
        {
            ("Accra", 5.6f, -0.2f), ("Adelaide", -34.9f, 138.6f), ("Amsterdam", 52.4f, 4.9f), ("Anchorage", 61.2f, -149.9f), ("Athens", 38f, 23.7f), ("Atlanta", 33.7f, -84.4f),
            ("Auckland", -36.8f, 174.8f), ("Bangkok", 13.8f, 100.5f), ("Barcelona", 41.4f, 2.2f), ("Beijing", 39.9f, 116.4f), ("Berlin", 52.5f, 13.4f), ("Bogota", 4.7f, -74.1f),
            ("Boston", 42.4f, -71.1f), ("Brisbane", -27.5f, 153f), ("Brussels", 50.9f, 4.4f), ("Buenos Aires", -34.6f, -58.4f), ("Cairo", 30f, 31.2f), ("Calgary", 51f, -114.1f),
            ("Cape Town", -33.9f, 18.4f), ("Chicago", 41.9f, -87.6f), ("Copenhagen", 55.7f, 12.6f), ("Dallas", 32.8f, -96.8f), ("Delhi", 28.6f, 77.2f), ("Denver", 39.7f, -105f),
            ("Detroit", 42.3f, -83f), ("Dubai", 25.2f, 55.3f), ("Dublin", 53.3f, -6.3f), ("Helsinki", 60.2f, 24.9f), ("Hong Kong", 22.3f, 114.2f), ("Honolulu", 21.3f, -157.9f),
            ("Houston", 29.8f, -95.4f), ("Istanbul", 41f, 29f), ("Jakarta", -6.2f, 106.8f), ("Johannesburg", -26.2f, 28f), ("Karachi", 24.9f, 67f), ("Kyiv", 50.5f, 30.5f),
            ("Lagos", 6.5f, 3.4f), ("Las Vegas", 36.2f, -115.1f), ("Lima", -12f, -77f), ("Lisbon", 38.7f, -9.1f), ("London", 51.5f, -0.1f), ("Los Angeles", 34.1f, -118.2f),
            ("Madrid", 40.4f, -3.7f), ("Manila", 14.6f, 121f), ("Melbourne", -37.8f, 145f), ("Mexico City", 19.4f, -99.1f), ("Miami", 25.8f, -80.2f), ("Minneapolis", 45f, -93.3f),
            ("Montreal", 45.5f, -73.6f), ("Moscow", 55.8f, 37.6f), ("Mumbai", 19.1f, 72.9f), ("Nairobi", -1.3f, 36.8f), ("New York", 40.7f, -74f), ("Oslo", 59.9f, 10.8f),
            ("Paris", 48.9f, 2.4f), ("Perth", -31.9f, 115.9f), ("Philadelphia", 40f, -75.2f), ("Phoenix", 33.4f, -112.1f), ("Portland", 45.5f, -122.7f), ("Prague", 50.1f, 14.4f),
            ("Reykjavik", 64.1f, -21.9f), ("Rio de Janeiro", -22.9f, -43.2f), ("Rome", 41.9f, 12.5f), ("San Francisco", 37.8f, -122.4f), ("Santiago", -33.4f, -70.7f), ("Sao Paulo", -23.6f, -46.6f),
            ("Seattle", 47.6f, -122.3f), ("Seoul", 37.6f, 127f), ("Shanghai", 31.2f, 121.5f), ("Singapore", 1.4f, 103.8f), ("Stockholm", 59.3f, 18.1f), ("Sydney", -33.9f, 151.2f),
            ("Taipei", 25f, 121.5f), ("Tel Aviv", 32.1f, 34.8f), ("Tokyo", 35.7f, 139.7f), ("Toronto", 43.7f, -79.4f), ("Tromso", 69.6f, 19f), ("Vancouver", 49.3f, -123.1f),
            ("Vienna", 48.2f, 16.4f), ("Warsaw", 52.2f, 21f), ("Washington", 38.9f, -77f), ("Zurich", 47.4f, 8.5f)
        };

        public static readonly string[] TownNames = Names();
        public static int town;

        private static string[] Names()
        {
            string[] names = new string[towns.Length + 1];
            names[0] = "My Clock";
            for (int i = 0; i < towns.Length; i++)
                names[i + 1] = towns[i].name;
            return names;
        }

        public static void Ask() => Prompt("Which town's sky do you want to see?", true, ("Done", () =>
        {
            int found = Find(keyboardInput);
            if (found > 0)
                Manager.GetIndex("Change Clock Town").setSlider(found);
            else
                Notifications.SendFormat("red", "ERROR", "That town is not in the list. Try a bigger one near it.");
        }), ("Cancel", null));

        /// <summary>The town that is meant by what was typed, or -1. Upper case, spaces and missing ends don't matter.</summary>
        public static int Find(string typed)
        {
            string wanted = Plain(typed);
            if (wanted == "")
                return -1;
            int exact = Array.FindIndex(TownNames, name => Plain(name) == wanted);
            return exact >= 0 ? exact : Array.FindIndex(TownNames, name => Plain(name).StartsWith(wanted));
        }

        private static string Plain(string text) => (text ?? "").Replace(" ", "").ToLowerInvariant();

        private static float angle, lookAt;
        private static int shown = -1;

        public static void Update()
        {
            BetterDayNightManager clock = BetterDayNightManager.instance;
            if (VbTime.On || clock == null)
                return;
            if (Time.unscaledTime >= lookAt || shown != town)
            {
                lookAt = Time.unscaledTime + 1f;
                shown = town;
                angle = Angle();
            }
            // A time mod that was on before leaves the clock stopped
            clock.currentSetting = TimeSettings.Normal;
            VbTime.Turn(angle);
        }

        public static void Disable()
        {
            if (!VbTime.On)
                VbTime.GiveBack();
        }

        private static float Angle()
        {
            if (town > 0)
                return Angle(DateTime.UtcNow, towns[town - 1].latitude, towns[town - 1].longitude);
            // Without a place: which half of the year has summer time tells which half of the earth, and the clock without it is close to the sun
            TimeZoneInfo zone = TimeZoneInfo.Local;
            DateTime now = DateTime.Now;
            float latitude = zone.IsDaylightSavingTime(new DateTime(now.Year, 7, 1)) ? 42f : zone.IsDaylightSavingTime(new DateTime(now.Year, 1, 10)) ? -35f : 0f;
            return Angle(DateTime.UtcNow, latitude, (float)zone.BaseUtcOffset.TotalHours * 15f);
        }

        /// <summary>0 is sunrise, 90 noon, 180 sunset and 270 midnight, like the sky of the game.</summary>
        internal static float Angle(DateTime utc, float latitude, float longitude)
        {
            double year = 2 * Math.PI * (utc.DayOfYear - 1 + (utc.TimeOfDay.TotalHours - 12) / 24) / (DateTime.IsLeapYear(utc.Year) ? 366 : 365);
            double late = 229.18 * (0.000075 + 0.001868 * Math.Cos(year) - 0.032077 * Math.Sin(year) - 0.014615 * Math.Cos(2 * year) - 0.040849 * Math.Sin(2 * year));
            double tilt = 0.006918 - 0.399912 * Math.Cos(year) + 0.070257 * Math.Sin(year) - 0.006758 * Math.Cos(2 * year) + 0.000907 * Math.Sin(2 * year) - 0.002697 * Math.Cos(3 * year) + 0.00148 * Math.Sin(3 * year);
            double north = latitude * Math.PI / 180;
            double edge = (Math.Cos(90.833 * Math.PI / 180) - Math.Sin(north) * Math.Sin(tilt)) / (Math.Cos(north) * Math.Cos(tilt));
            // Close to the poles the sun can stay up or down all day, there a short day or night is left
            float half = Mathf.Clamp((float)(Math.Acos(Math.Max(-1, Math.Min(1, edge))) * 180 / Math.PI), 15f, 165f);
            float hour = Mathf.Repeat((float)((utc.TimeOfDay.TotalMinutes + late) / 4 + longitude), 360f) - 180f;
            return Mathf.Abs(hour) <= half ? 90f + hour / half * 90f : 180f + (Mathf.Repeat(hour, 360f) - half) / (360f - 2f * half) * 180f;
        }
    }
}
