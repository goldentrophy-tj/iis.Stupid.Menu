/*
 * ii's Stupid Menu  Modules/Classes/Minigames/Party/PartySongs.cs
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
using iiMenu.Libraries.Core;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace iiMenu.Modules.Classes.Minigames.Party
{
    /// <summary>The songs of the MIDI folder, for Freeze Dance. A song is only read when a round with it starts.</summary>
    public static class PartySongs
    {
        private const long Largest = 8 * 1024 * 1024;
        private static readonly string[] endings = { ".mid", ".midi", ".mod", ".xm", ".it", ".mptm", ".s3m", ".med" };
        private static string[] files = new string[0], names = { "None" };
        private static DateTime lookAt;

        public static string[] Names
        {
            get
            {
                if (DateTime.UtcNow < lookAt)
                    return names;
                lookAt = DateTime.UtcNow.AddSeconds(5d);
                try
                {
                    string folder = Path.Combine(PluginInfo.BaseDirectory, "MIDI");
                    files = !Directory.Exists(folder) ? new string[0] : Directory.GetFiles(folder, "*", SearchOption.AllDirectories)
                        .Where(file => endings.Contains(Path.GetExtension(file).ToLowerInvariant())).OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase).GroupBy(Path.GetFileNameWithoutExtension).Select(same => same.First()).ToArray();
                    names = new[] { "None" }.Concat(files.Select(Path.GetFileNameWithoutExtension)).ToArray();
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    Logs.LogError($"Could not look into the MIDI folder: {e.Message}");
                }
                return names;
            }
        }

        public static void Choose(int index)
        {
            string file = index > 0 && index <= files.Length ? files[index - 1] : null;
            PartySong.Mine = file == null ? (Func<byte[]>)null : () => Load(file);
        }

        private static byte[] Load(string file)
        {
            try
            {
                if (new FileInfo(file).Length > Largest)
                    return null;
                byte[] bytes = File.ReadAllBytes(file);
                List<MidiNote> notes = MidiFile.Parse(bytes);
                if (notes.Count == 0)
                    notes = TrackerFile.Parse(bytes);
                return notes.Count == 0 ? null : PartySong.Pack(notes);
            }
            catch (Exception e)
            {
                // The parsers run off the end of a broken file
                Logs.LogError($"Could not read {Path.GetFileName(file)}: {e.Message}");
                return null;
            }
        }
    }
}
