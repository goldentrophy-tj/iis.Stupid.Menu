/*
 * ii's Stupid Menu  Libraries/Core/AnimParser.cs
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

using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace iiMenu.Libraries.Core
{
    public class ParsedAnimation
    {
        public string name;
        public float length;
        public readonly Dictionary<string, float[]> curves = new Dictionary<string, float[]>();
    }

    public static class AnimParser
    {
        public static bool IsTextAnimation(string path)
        {
            try
            {
                using (StreamReader reader = new StreamReader(path))
                    return (reader.ReadLine() ?? "").StartsWith("%YAML");
            }
            catch { return false; }
        }

        private static float Number(string text)
        {
            text = text.Trim();
            if (text == "Infinity") return float.PositiveInfinity;
            if (text == "-Infinity") return float.NegativeInfinity;
            return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) ? value : 0f;
        }

        private static string After(string line, string key) =>
            line.Substring(key.Length).Trim();

        // Reads the humanoid muscle curves of a Unity text .anim. Each curve is stored flat as time, value, inSlope, outSlope per key.
        public static ParsedAnimation Parse(string path)
        {
            ParsedAnimation result = new ParsedAnimation { name = Path.GetFileNameWithoutExtension(path) };

            bool inFloat = false;
            List<float> keys = new List<float>();
            string attribute = null, curvePath = "";

            foreach (string line in File.ReadLines(path))
            {
                if (line.StartsWith("  m_"))
                {
                    inFloat = line.StartsWith("  m_FloatCurves:");
                    if (line.StartsWith("  m_Name:"))
                        result.name = After(line, "  m_Name:");

                    continue;
                }

                if (!inFloat)
                    continue;

                string text = line.TrimStart();

                if (text.StartsWith("- curve:"))
                {
                    keys.Clear();
                    attribute = null;
                    curvePath = "";
                }
                else if (text.StartsWith("- serializedVersion"))
                    keys.AddRange(new float[4]);
                else if (keys.Count >= 4 && text.StartsWith("time:"))
                    keys[keys.Count - 4] = Number(After(text, "time:"));
                else if (keys.Count >= 4 && text.StartsWith("value:"))
                    keys[keys.Count - 3] = Number(After(text, "value:"));
                else if (keys.Count >= 4 && text.StartsWith("inSlope:"))
                    keys[keys.Count - 2] = Number(After(text, "inSlope:"));
                else if (keys.Count >= 4 && text.StartsWith("outSlope:"))
                    keys[keys.Count - 1] = Number(After(text, "outSlope:"));
                else if (text.StartsWith("attribute:"))
                    attribute = After(text, "attribute:");
                else if (text.StartsWith("path:"))
                    curvePath = After(text, "path:");
                else if (text.StartsWith("classID:") && attribute != null && curvePath.Length == 0 && keys.Count >= 4)
                {
                    result.curves[attribute] = keys.ToArray();
                    float end = keys[keys.Count - 4];
                    if (end > result.length)
                        result.length = end;
                }
            }

            return result;
        }
    }
}
