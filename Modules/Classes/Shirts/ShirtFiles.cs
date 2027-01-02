/*
 * ii's Stupid Menu  Modules/Classes/Shirts/ShirtFiles.cs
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

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Valve.Newtonsoft.Json;

namespace iiMenu.Modules.Classes.Shirts
{
    public enum ShirtPart { Body, Head, LeftUpper, LeftLower, LeftHand, RightUpper, RightLower, RightHand }

    public enum ShirtAnchor { NameTagAnchor, BadgeAnchor, SlingshotAnchor }

    [Flags]
    public enum ShirtFeature { Audio = 1, Billboard = 2, CustomColours = 4, Invisibility = 8, Light = 16, Particles = 32, Wobble = 64 }

    /// <summary>What is known of a shirt without loading it. Saved, because a new shirt file has to be loaded once to read its name.</summary>
    public sealed class ShirtInfo
    {
        /// <summary>The pack and name together, which is how GorillaShirts tells shirts apart.</summary>
        public string id, name, pack, author, about;
        public int parts, body, fallback;
        public ShirtFeature features;
        public long size, time;
        public bool broken;

        public bool Has(ShirtPart part) => (parts & 1 << (int)part) != 0;
    }

    /// <summary>
    /// Reads the files of GorillaShirts (GPL-3.0, by dev9998): .gshirt is an asset bundle, .shirt is the older zip with a json and a bundle.
    /// Nothing in here trusts the files.
    /// </summary>
    public static class ShirtFiles
    {
        private const long LargestBundle = 64L << 20, LargestJson = 256L << 10, LargestPack = 512L << 20;
        private const int MostEntries = 1000;
        private const string Signature = "UnityFS\0";

        [Serializable]
        public sealed class LegacyData
        {
            public string assetName, packName;
            public LegacyNames infoDescriptor;
            public LegacyConfig infoConfig;
        }

        [Serializable]
        public sealed class LegacyNames
        {
            public string shirtName, shirtAuthor, shirtDescription;
        }

        [Serializable]
        public sealed class LegacyConfig
        {
            public bool customColors, invisibility, wobbleLoose, wobbleLockHorizontal, wobbleLockVertical, wobbleLockRoot = true;
        }

        public static bool IsShirt(string path) => IsLegacy(path) || path.EndsWith(".gshirt", StringComparison.OrdinalIgnoreCase);

        public static bool IsLegacy(string path) => path.EndsWith(".shirt", StringComparison.OrdinalIgnoreCase);

        public static List<string> Find(string folder)
        {
            List<string> found = new List<string>();
            if (Directory.Exists(folder))
                foreach (string path in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
                    if (IsShirt(path))
                        found.Add(path);
            return found;
        }

        /// <summary>Throws when this is not a whole asset bundle. Unity only logs an error for those, and may crash on a cut off one.</summary>
        public static void CheckBundle(System.IO.Stream stream)
        {
            if (stream.Length > LargestBundle)
                throw new InvalidDataException("The shirt is too big");

            using BinaryReader reader = new BinaryReader(stream, Encoding.ASCII, true);
            if (stream.Length < 64 || Encoding.ASCII.GetString(reader.ReadBytes(Signature.Length)) != Signature)
                throw new InvalidDataException("This is not an asset bundle");

            reader.ReadInt32();
            for (int text = 0; text < 2; text++)
                for (int read = 0; reader.ReadByte() != 0; read++)
                    if (read > 64)
                        throw new InvalidDataException("This is not an asset bundle");

            long size = 0;
            for (int i = 0; i < 8; i++)
                size = size << 8 | reader.ReadByte();
            if (size != stream.Length)
                throw new InvalidDataException("The file is cut off");
        }

        public static void CheckBundle(string path)
        {
            using FileStream stream = File.OpenRead(path);
            CheckBundle(stream);
        }

        /// <summary>Reads an old shirt. The bundle is only unpacked when asked for.</summary>
        public static LegacyData ReadLegacy(System.IO.Stream file, bool withBundle, out byte[] bundle)
        {
            bundle = null;
            using ZipArchive zip = new ZipArchive(file, ZipArchiveMode.Read, true);
            LegacyData data = JsonConvert.DeserializeObject<LegacyData>(Encoding.UTF8.GetString(ReadEntry(zip, "ShirtData.json", LargestJson)).TrimStart('\uFEFF'));
            if (data?.infoDescriptor == null || string.IsNullOrEmpty(data.infoDescriptor.shirtName) || string.IsNullOrEmpty(data.assetName))
                throw new InvalidDataException("The shirt has no name");

            data.packName ??= "";
            data.infoConfig ??= new LegacyConfig();
            if (!withBundle)
                return data;

            bundle = ReadEntry(zip, data.assetName, LargestBundle);
            CheckBundle(new MemoryStream(bundle));
            return data;
        }

        public static LegacyData ReadLegacy(string path, bool withBundle, out byte[] bundle)
        {
            using FileStream stream = File.OpenRead(path);
            return ReadLegacy(stream, withBundle, out bundle);
        }

        private static byte[] ReadEntry(ZipArchive zip, string name, long most)
        {
            ZipArchiveEntry entry = zip.Entries.FirstOrDefault(found => found.Name == name) ?? throw new InvalidDataException($"{name} is missing");
            return ReadEntry(entry, most);
        }

        // The size a zip claims can be a lie, so this counts what comes out
        private static byte[] ReadEntry(ZipArchiveEntry entry, long most)
        {
            using System.IO.Stream from = entry.Open();
            using MemoryStream to = new MemoryStream();
            byte[] part = new byte[81920];
            int read;
            while ((read = from.Read(part, 0, part.Length)) > 0)
            {
                if (to.Length + read > most)
                    throw new InvalidDataException($"{entry.Name} is too big");
                to.Write(part, 0, read);
            }
            return to.ToArray();
        }

        /// <summary>Saves the shirts of a downloaded pack right into the folder. Only the file name of an entry is used, so a zip can't write anywhere else.</summary>
        public static int Unpack(string zipPath, string folder)
        {
            using ZipArchive zip = ZipFile.OpenRead(zipPath);
            if (zip.Entries.Count > MostEntries)
                throw new InvalidDataException("The pack has too many files");

            Directory.CreateDirectory(folder);
            long total = 0;
            int saved = 0;
            foreach (ZipArchiveEntry entry in zip.Entries)
            {
                string name = CleanName(entry.Name);
                if (name == null || !IsShirt(name))
                    continue;

                byte[] bytes = ReadEntry(entry, LargestBundle);
                total += bytes.Length;
                if (total > LargestPack)
                    throw new InvalidDataException("The pack is too big");
                try
                {
                    if (IsLegacy(name))
                        ReadLegacy(new MemoryStream(bytes), true, out _);
                    else
                        CheckBundle(new MemoryStream(bytes));
                }
                catch (Exception exception) when (exception is InvalidDataException || exception is JsonException || exception is EndOfStreamException)
                {
                    continue;
                }

                string path = Path.Combine(folder, name), part = path + ".part";
                File.WriteAllBytes(part, bytes);
                if (File.Exists(path))
                    File.Delete(path);
                File.Move(part, path);
                saved++;
            }
            if (saved == 0)
                throw new InvalidDataException("There are no working shirts in the pack");
            return saved;
        }

        /// <summary>Null when nothing safe is left of a file or folder name.</summary>
        public static string CleanName(string name)
        {
            name = (name ?? "").Replace('\\', '/');
            name = name.Substring(name.LastIndexOf('/') + 1);
            foreach (char bad in Path.GetInvalidFileNameChars())
                name = name.Replace(bad, '_');
            name = name.Trim(' ', '.');
            string first = name.Split('.')[0].TrimEnd().ToUpperInvariant();
            bool device = first == "CON" || first == "PRN" || first == "AUX" || first == "NUL" || first.Length == 4 && (first.StartsWith("COM") || first.StartsWith("LPT"));
            return name.Length == 0 || name.Length > 100 || device ? null : name;
        }
    }
}
