/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/VbSave.cs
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

using iiMenu.Modules.Classes.Minecraft.Blocks;
using iiMenu.Modules.Classes.Minecraft.Mobs;
using iiMenu.Modules.Classes.Toys;
using iiMenu.Core;
using iiMenu.Libraries.Interface;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minecraft
{
    /// <summary>Your worlds. Every map has its own ones, and the one that is open follows you from map to map.</summary>
    public static class VbSave
    {
        public const byte Version = 4;
        private const int Header = 4 + 1 + 4 + 32, MostRaw = VbWorld.MostChunks * (VbChunk.Cells * 4 + 6) + (16 << 20), MostBag = 1 << 16;
        private const float SaveEvery = 60f, MapSettles = 3f;
        private static readonly byte[] Magic = { (byte)'V', (byte)'O', (byte)'X', (byte)'B' };

        private sealed class World_
        {
            public readonly List<VbChunk> chunks = new List<VbChunk>();
            public readonly List<(Vector3Int cell, VbBox box)> boxes = new List<(Vector3Int, VbBox)>();
            public readonly List<VbDrop> drops = new List<VbDrop>();
            public byte[] bag, mobs;
            /// <summary>What its realms grow from. Older worlds have none yet.</summary>
            public int? seed;
            public List<VbVehicle> vehicles = new List<VbVehicle>();
        }

        private sealed class NewerException : Exception
        {
            public NewerException() : base("It was made by a newer version of the menu.") { }
        }

        private static readonly Dictionary<Vector3Int, byte[]> encoded = new Dictionary<Vector3Int, byte[]>();
        private static readonly Dictionary<string, (string name, List<byte[]> parts)> parked = new Dictionary<string, (string, List<byte[]>)>();
        private static readonly ConcurrentQueue<(bool good, string text)> results = new ConcurrentQueue<(bool, string)>();
        private static Task writer = Task.CompletedTask;
        // The world that is being read on another thread. Until it is open nothing is saved, or the empty one would take its place
        private static Task<(World_ world, string name)> loading;
        private static bool loadBag, loadFresh;
        private static byte[] lastRaw;
        /// <summary>The last file that was written, which needs no other look when it is still the same. Only for the writer.</summary>
        private static byte[] written;
        private static string lastFile, lastError, nextMap;
        private static float saveAt, lookAt, nextMapAt, deleteAt = -99f;
        private static bool on, saving = true;

        /// <summary>The map the open world belongs to. Empty while Minecraft is off or the map is not known.</summary>
        public static string Map { get; private set; } = "";
        public static string World { get; private set; } = "World 1";
        /// <summary>True while the world of someone else is open. Nothing is saved then, and yours is kept.</summary>
        public static bool Visiting { get; private set; }

        internal static bool Loading => loading != null;

        public static bool Saving
        {
            get => saving;
            set
            {
                bool start = value && !saving;
                saving = value;
                saveAt = Time.unscaledTime + SaveEvery;
                if (start && on && Map != "" && !Visiting && Nothing)
                    OpenLast(true);
            }
        }

        private static string Folder => Path.Combine(PluginInfo.BaseDirectory, "Minecraft", Clean(Map));
        private static string FileOf(string name) => Path.Combine(Folder, Clean(name) + ".voxels");
        private static bool Nothing => VbWorld.Count == 0 && VbWorld.DugCount == 0 && VbWorld.Drops.Count == 0 && VbVehicles.All.Count == 0 && VbBag.Slots.All(stack => stack.Empty) && VbBag.Worn.All(stack => stack.Empty) && VbBag.Ender.All(stack => stack.Empty) && VbBag.Off[0].Empty;

        #region On and off
        public static void Enable()
        {
            if (on)
                return;
            on = true;
            encoded.Clear();
            VbWorld.Changed += OnChanged;
            VbWorld.DugChanged += OnDug;
            VbWorld.Filled += OnFilled;
            VbWorld.Cleared += encoded.Clear;
            Application.quitting += OnQuit;
            saveAt = Time.unscaledTime + SaveEvery;
            lookAt = 0f;
            Look();
        }

        public static void Disable()
        {
            if (!on)
                return;
            if (!Visiting)
                Park();
            loading = null;
            on = Visiting = false;
            VbWorld.Changed -= OnChanged;
            VbWorld.DugChanged -= OnDug;
            VbWorld.Filled -= OnFilled;
            VbWorld.Cleared -= encoded.Clear;
            Application.quitting -= OnQuit;
            encoded.Clear();
            Map = "";
            nextMap = null;
        }

        public static void Update()
        {
            while (results.TryDequeue(out (bool good, string text) result))
            {
                if (result.good || result.text != lastError)
                    Say(result.good, result.text);
                lastError = result.good ? null : result.text;
            }
            if (!on)
                return;
            Look();
            if (loading != null)
            {
                Opened();
                return;
            }
            if (saving && !Visiting && Map != "" && Time.unscaledTime > saveAt && writer.IsCompleted && Prepare(8))
            {
                saveAt = Time.unscaledTime + SaveEvery;
                if (!Nothing || File.Exists(FileOf(World)))
                    Write(FileOf(World), Parts(), false);
            }
        }

        private static void OnQuit()
        {
            if (!Visiting)
                Park();
            writer.Wait(3000);
        }

        private static void OnChanged(Vector3Int cell, ushort before, ushort now) => OnDug(cell, true);
        private static void OnDug(Vector3Int cell, bool now)
        {
            if (encoded.Count > 0)
                encoded.Remove(VbWorld.ChunkOf(cell));
        }

        private static void OnFilled(VbChunk chunk) => encoded.Remove(chunk.at);

        private static void Say(bool good, string text) => Notifications.SendFormat(good ? "green" : "red", good ? "MINECRAFT" : "ERROR", text);

        private static string FindMap()
        {
            if (!ToyPlayer.Ready || References.LocalRig.zoneEntity == null)
                return null;
            GTZone zone = References.LocalRig.zoneEntity.currentZone;
            if (zone == GTZone.none)
                return null;
            // The caves are right under the forest and you can dig from one to the other, so they are one world
            if (zone == GTZone.cave)
                zone = GTZone.forest;
            return zone == GTZone.customMaps ? $"{zone} {GorillaTagScripts.VirtualStumpCustomMaps.CustomMapManager.GetRoomMapId()._id}" : zone.ToString();
        }

        // Other maps lie below this one, and a tunnel into them still belongs to the world it was dug in
        private static bool InTunnel()
        {
            Vector3Int head = VbWorld.CellAt(ToyPlayer.Head);
            for (int i = 0; i < 27; i++)
                if (VbWorld.IsDug(head + new Vector3Int(i % 3 - 1, i / 3 % 3 - 1, i / 9 - 1)))
                    return true;
            return false;
        }

        // Walking along the border of two maps must not swap the world all the time
        private static void Look()
        {
            float now = Time.unscaledTime;
            if (now < lookAt)
                return;
            lookAt = now + 0.5f;
            string found = VbRealm.Of(ToyPlayer.Head) != null ? null : FindMap();
            if (found == null || found == Map || Map != "" && InTunnel())
            {
                nextMap = null;
                return;
            }
            if (Map == "")
            {
                Map = found;
                if (Nothing)
                    OpenLast(true);
                else
                    World = Unused();
                return;
            }
            if (found != nextMap)
            {
                nextMap = found;
                nextMapAt = now;
            }
            if (now < nextMapAt + MapSettles)
                return;
            nextMap = null;
            // You carry your own bag along, also when you come from the world of someone else
            if (!Visiting)
                Park();
            else if (parked.TryGetValue(Map, out (string, List<byte[]> parts) mine))
                ReadBag(Parse(Join(mine.parts)).bag);
            Visiting = false;
            Map = found;
            OpenLast(false);
        }
        #endregion

        #region What the menu asks for
        /// <summary>Never empty. Also works before the game is ready.</summary>
        public static string[] Names()
        {
            List<string> names = new List<string>();
            try
            {
                if (Map != "" && Directory.Exists(Folder))
                    foreach (string file in Directory.GetFiles(Folder))
                    {
                        string name = Path.GetFileName(file);
                        name = name.EndsWith(".voxels", StringComparison.OrdinalIgnoreCase) ? name[..^7] : name.EndsWith(".voxels.bak", StringComparison.OrdinalIgnoreCase) ? name[..^11] : "";
                        if (name != "" && Clean(name) == name && !names.Contains(name, StringComparer.OrdinalIgnoreCase))
                            names.Add(name);
                    }
            }
            catch (Exception e)
            {
                Logs.LogError($"Could not list the Minecraft worlds: {e.Message}");
            }
            if (!names.Contains(World, StringComparer.OrdinalIgnoreCase))
                names.Add(World);
            return names.OrderBy(name => name.Length).ThenBy(name => name, StringComparer.OrdinalIgnoreCase).ToArray();
        }

        public static void Pick(int index)
        {
            string[] names = Names();
            if (!on || index < 0 || index >= names.Length || names[index] == World || !Mine())
                return;
            Keep();
            Load(new[] { names[index] }, true, false);
        }

        public static void New()
        {
            if (!Mine())
                return;
            Keep();
            Fresh(true);
            Say(true, $"{World} is open.");
        }

        public static void Save()
        {
            if (Mine())
                Write(FileOf(World), Parts(), true);
        }

        /// <summary>The second time within 4 seconds does it.</summary>
        public static void Delete()
        {
            if (!Mine())
                return;
            if (Time.unscaledTime > deleteAt + 4f)
            {
                deleteAt = Time.unscaledTime;
                Say(true, $"Press it again to delete {World}.");
                return;
            }
            deleteAt = -99f;
            try
            {
                writer.Wait(5000);
                string file = FileOf(World);
                foreach (string one in new[] { file, file + ".bak", file + ".tmp" })
                    File.Delete(one);
            }
            catch (DirectoryNotFoundException) { }
            catch (Exception e)
            {
                Say(false, $"{World} could not be deleted. {e.Message}");
                return;
            }
            parked.Remove(Map);
            lastRaw = null;
            Say(true, $"{World} was deleted.");
            Fresh(true);
        }

        private static bool Mine()
        {
            if (!on || Map == "")
                Say(false, "Turn on Minecraft first.");
            else if (Visiting)
                Say(false, "This world belongs to someone else.");
            else if (loading != null)
                Say(false, "Your world is still being opened.");
            else
                return true;
            return false;
        }

        // The label of the setting in the menu
        private static void ShowName()
        {
            if (!(Manager.GetIndex("Change Minecraft World") is Module button))
                return;
            button.value = World;
            button.onValueChanged?.Invoke();
        }

        /// <summary>Letters, numbers, spaces, - and _ only, so it can not lead out of the folder.</summary>
        public static string Clean(string name)
        {
            string clean = new string((name ?? "").Where(letter => char.IsLetterOrDigit(letter) || letter == ' ' || letter == '-' || letter == '_').Take(32).ToArray()).Trim();
            if (clean == "")
                return "World";
            string start = clean.ToUpperInvariant();
            bool taken = start == "CON" || start == "PRN" || start == "AUX" || start == "NUL" || start.Length == 4 && (start.StartsWith("COM") || start.StartsWith("LPT"));
            return taken ? "_" + clean : clean;
        }

        private static string Unused()
        {
            string[] names = Names();
            bool current = File.Exists(FileOf(World)) || File.Exists(FileOf(World) + ".bak");
            for (int i = 1; ; i++)
                if (!names.Contains($"World {i}", StringComparer.OrdinalIgnoreCase) || $"World {i}" == World && !current)
                    return $"World {i}";
        }
        #endregion

        #region Swapping worlds
        /// <summary>Puts your world aside before the one of the host comes.</summary>
        public static void StartVisit()
        {
            if (Visiting)
                return;
            if (on)
                Park();
            loading = null;
            Visiting = true;
        }

        /// <summary>Opens your world again the way you left it.</summary>
        public static void EndVisit()
        {
            if (!Visiting)
                return;
            Visiting = false;
            if (on)
                OpenLast(true);
        }

        private static void Park()
        {
            if (Map == "")
                return;
            // A world that is still being read can have your bag in it
            Finish();
            List<byte[]> parts = Parts();
            parked[Map] = (World, parts);
            if (saving && (!Nothing || File.Exists(FileOf(World))))
                Write(FileOf(World), parts, false);
        }

        private static void Keep()
        {
            if (!Nothing || File.Exists(FileOf(World)))
                Write(FileOf(World), Parts(), false);
        }

        private static void OpenLast(bool withBag)
        {
            VbMobs.Clear();
            VbWorld.Clear();
            if (parked.TryGetValue(Map, out (string name, List<byte[]> parts) mine))
            {
                (loadBag, loadFresh) = (withBag, true);
                loading = Task.Run(() => (Parse(Join(mine.parts)), mine.name));
                return;
            }
            Load(saving ? Names().OrderByDescending(name => File.GetLastWriteTimeUtc(FileOf(name))).Where(name => File.Exists(FileOf(name)) || File.Exists(FileOf(name) + ".bak")).ToArray() : new string[0], withBag, true);
        }

        private static void Fresh(bool clearBag)
        {
            VbMobs.Clear();
            VbWorld.Clear();
            if (clearBag)
                VbBag.Clear();
            World = Unused();
            ShowName();
        }

        /// <summary>Opens the first of these worlds that can be read. If there is none it is a new one, or the one that is open stays.</summary>
        private static void Load(string[] names, bool withBag, bool orFresh)
        {
            (loadBag, loadFresh) = (withBag, orFresh);
            if (names.Length == 0)
            {
                loading = null;
                if (orFresh)
                    Fresh(false);
                return;
            }
            string[] files = names.Select(FileOf).ToArray();
            Task before = writer;
            loading = Task.Run(() =>
            {
                before.Wait();
                for (int i = 0; i < files.Length; i++)
                    if (Read(files[i], names[i]) is World_ world)
                        return (world, names[i]);
                return (null, null);
            });
        }

        private static World_ Read(string file, string name)
        {
            string why = "";
            foreach (string one in new[] { file, file + ".bak" })
                try
                {
                    World_ world = Read(one);
                    if (one != file)
                        results.Enqueue((true, $"{name} was damaged, so its backup is open."));
                    return world;
                }
                catch (NewerException e)
                {
                    why = e.Message;
                    break;
                }
                catch (Exception e)
                {
                    why = "It is damaged.";
                    Logs.LogError($"Could not open {one}: {e.Message}");
                }
            results.Enqueue((false, $"{name} could not be opened. {why}"));
            return null;
        }

        /// <summary>Waits for the world that is being read.</summary>
        internal static void Finish()
        {
            while (loading != null)
            {
                Task.WhenAny(loading).Wait();
                Opened();
            }
        }

        private static void Opened()
        {
            if (!loading.IsCompleted)
                return;
            Task<(World_ world, string name)> done = loading;
            loading = null;
            if (done.Exception != null)
                Logs.LogError(done.Exception);
            if (done.Exception == null && done.Result.world != null)
                Open(done.Result.world, done.Result.name, loadBag);
            else if (loadFresh)
                Fresh(false);
            else
                ShowName();
        }

        private static void Open(World_ world, string name, bool withBag)
        {
            VbMobs.Clear();
            VbWorld.Clear();
            if (world.seed.HasValue)
                VbRealm.Sow(world.seed.Value);
            foreach (VbChunk chunk in world.chunks)
                Fill(chunk);
            foreach ((Vector3Int cell, VbBox box) in world.boxes)
                if (VbWorld.BoxAt(cell) is VbBox there && there.slots.Length >= box.slots.Length)
                {
                    // Chests had 24 slots once
                    box.slots.CopyTo(there.slots, 0);
                    if (there.slots.Length == 0)
                        (there.text, there.ink) = (box.text, box.ink);
                    there.burn = box.burn;
                    there.cook = box.cook;
                    VbWorld.TellBox(cell);
                }
            foreach (VbDrop drop in world.drops)
                VbWorld.PutDrop(drop);
            VbVehicles.Open(world.vehicles);
            if (world.mobs.Length > 0)
                ReadMobs(world.mobs);
            if (withBag)
                ReadBag(world.bag);
            World = name;
            ShowName();
        }

        /// <summary>For a chunk that is not there yet. Much faster than VbWorld.Apply.</summary>
        internal static void Fill(VbChunk chunk)
        {
            VbWorld.Filling = true;
            try
            {
                if (chunk.x < VbRealm.Edge / VbChunk.Size)
                {
                    VbWorld.Put(chunk);
                    return;
                }
                for (int i = 0; i < VbChunk.Cells; i++)
                {
                    if (chunk.Dug(i))
                        VbWorld.SetWhole(chunk.CellOf(i), chunk.Whole(i));
                    else if (chunk.cells[i] != 0)
                        VbWorld.Set(chunk.CellOf(i), chunk.cells[i]);
                }
            }
            finally
            {
                VbWorld.Filling = false;
            }
        }

        private static void ReadMobs(byte[] mobs)
        {
            try
            {
                VbMob.ReadAll(new BinaryReader(new MemoryStream(mobs)));
            }
            catch (Exception e)
            {
                Logs.LogError($"Could not read the Minecraft creatures: {e.Message}");
            }
        }

        private static void ReadBag(byte[] bag)
        {
            try
            {
                VbBag.Read(new BinaryReader(new MemoryStream(bag)));
            }
            catch (Exception e)
            {
                Logs.LogError($"Could not read the Minecraft bag: {e.Message}");
            }
        }
        #endregion

        #region The file
        // The chunks are written a few at a time, so that the moment of the snapshot only has to put them together
        private static bool Prepare(int most)
        {
            foreach (VbChunk chunk in VbWorld.Chunks.Values)
                if (!encoded.ContainsKey(chunk.at))
                {
                    if (most-- <= 0)
                        return false;
                    Encode(chunk);
                }
            return true;
        }

        private static byte[] Encode(VbChunk chunk)
        {
            if (encoded.TryGetValue(chunk.at, out byte[] bytes))
                return bytes;
            using MemoryStream stream = new MemoryStream();
            using BinaryWriter to = new BinaryWriter(stream);
            VbWorld.WriteChunk(to, chunk);
            bytes = stream.ToArray();
            if (on)
                encoded[chunk.at] = bytes;
            return bytes;
        }

        private static byte[] Snapshot() => Join(Parts());

        private static byte[] Join(List<byte[]> parts)
        {
            byte[] all = new byte[parts.Sum(part => part.Length)];
            int at = 0;
            foreach (byte[] part in parts)
            {
                part.CopyTo(all, at);
                at += part.Length;
            }
            return all;
        }

        /// <summary>The world as it is now. The parts are never changed, so another thread can put them together.</summary>
        private static List<byte[]> Parts()
        {
            List<byte[]> parts = new List<byte[]>(VbWorld.Chunks.Count + 3) { BitConverter.GetBytes(VbRealm.Seed), BitConverter.GetBytes((ushort)VbWorld.Chunks.Count) };
            foreach (VbChunk chunk in VbWorld.Chunks.Values)
                parts.Add(Encode(chunk));
            using MemoryStream stream = new MemoryStream();
            using BinaryWriter to = new BinaryWriter(stream);
            to.Write((ushort)VbWorld.Boxes.Count);
            foreach (KeyValuePair<Vector3Int, VbBox> box in VbWorld.Boxes)
            {
                to.Write((short)box.Key.x);
                to.Write((short)box.Key.y);
                to.Write((short)box.Key.z);
                WriteBox(to, box.Value);
            }
            List<VbDrop> drops = VbWorld.Kept();
            to.Write((ushort)drops.Count);
            foreach (VbDrop drop in drops)
            {
                to.Write(drop.id);
                VbWorld.WriteStack(to, drop.stack);
                to.Write(drop.position.x);
                to.Write(drop.position.y);
                to.Write(drop.position.z);
                to.Write(drop.age);
            }
            using MemoryStream bag = new MemoryStream();
            VbBag.Write(new BinaryWriter(bag));
            to.Write((int)bag.Length);
            to.Write(bag.ToArray());
            if (VbVehicles.All.Count > 0 || VbMobs.All.Count > 0)
                VbVehicles.Write(to);
            if (VbMobs.All.Count > 0)
                VbMob.WriteAll(to);
            parts.Add(stream.ToArray());
            return parts;
        }

        internal static void WriteBox(BinaryWriter to, VbBox box)
        {
            to.Write((byte)box.slots.Length);
            if (box.slots.Length == 0)
            {
                to.Write(box.ink);
                VbSigns.WriteText(to, box.text);
                return;
            }
            foreach (VbStack stack in box.slots)
                VbWorld.WriteStack(to, stack);
            to.Write(box.burn);
            to.Write(box.cook);
        }

        internal static VbBox ReadBox(BinaryReader from)
        {
            int count = from.ReadByte();
            if (count == 0)
                return new VbBox { slots = Array.Empty<VbStack>(), ink = from.ReadByte(), text = VbSigns.ReadText(from) };
            if (count > 54)
                throw new InvalidDataException("box");
            VbBox box = new VbBox { slots = new VbStack[count] };
            for (int i = 0; i < count; i++)
                box.slots[i] = VbWorld.ReadStack(from);
            box.burn = Number(from, 0f, 1000f);
            box.cook = Number(from, 0f, VbWorld.CookTime);
            return box;
        }

        internal static float Number(BinaryReader from, float least, float most)
        {
            float number = from.ReadSingle();
            return number >= least && number <= most ? number : throw new InvalidDataException("number");
        }

        internal static Vector3 Place(BinaryReader from)
        {
            const float most = (VbWorld.MostReach - 1) * VbWorld.Cell;
            return new Vector3(Number(from, -most, most), Number(from, -most, most), Number(from, -most, most));
        }

        private static World_ Parse(byte[] raw, byte version = Version)
        {
            World_ world = new World_();
            using MemoryStream stream = new MemoryStream(raw);
            using BinaryReader from = new BinaryReader(stream);
            if (version > 1)
                world.seed = from.ReadInt32();
            int chunks = from.ReadUInt16(), filled = 0;
            HashSet<Vector3Int> seen = new HashSet<Vector3Int>();
            int holes = 0, built = 0;
            for (int i = 0; i < chunks; i++)
            {
                VbChunk chunk = VbWorld.ReadChunk(from);
                if (!seen.Add(chunk.at) || (filled += chunk.filled) > VbWorld.MostBlocks || (holes += chunk.holes) > VbWorld.MostDug || chunk.filled > 0 && ++built > VbWorld.MostBuilt || i >= VbWorld.MostChunks || !Sane(chunk))
                    throw new InvalidDataException("chunk");
                world.chunks.Add(chunk);
            }
            int boxes = from.ReadUInt16();
            if (boxes > VbWorld.MostBoxes)
                throw new InvalidDataException("boxes");
            for (int i = 0; i < boxes; i++)
                world.boxes.Add((new Vector3Int(from.ReadInt16(), from.ReadInt16(), from.ReadInt16()), ReadBox(from)));
            int drops = from.ReadUInt16();
            if (drops > VbWorld.MostDrops)
                throw new InvalidDataException("drops");
            for (int i = 0; i < drops; i++)
            {
                VbDrop drop = new VbDrop { id = from.ReadInt32(), stack = VbWorld.ReadStack(from), position = Place(from), age = Number(from, 0f, VbWorld.DropLife + 1f) };
                if (drop.stack.Empty)
                    throw new InvalidDataException("drop");
                world.drops.Add(drop);
            }
            int bag = from.ReadInt32();
            if (bag < 0 || bag > MostBag || bag > stream.Length - stream.Position)
                throw new InvalidDataException("bag");
            world.bag = from.ReadBytes(bag);
            // Older saves end here
            if (stream.Position < stream.Length)
                world.vehicles = VbVehicles.Read(from);
            world.mobs = from.ReadBytes((int)(stream.Length - stream.Position));
            return world;
        }

        /// <summary>If the turn and state of a block are ones that exist.</summary>
        internal static bool Sane(ushort value)
        {
            if (value == 0)
                return true;
            int meta = VbWorld.Meta(value);
            VbBlock block = VbData.Blocks[VbWorld.Block(value)];
            return block != null && meta < (block.shape == VbShape.Torch || block.shape == VbShape.Ladder ? VbWorld.Sides.Length + 1 : block.metas);
        }

        internal static bool Sane(VbChunk chunk)
        {
            ushort last = 0;
            foreach (ushort value in chunk.cells)
                if (value != last && !Sane(last = value))
                    return false;
            return true;
        }

        internal static byte[] Inflate(byte[] bytes, int start, int count, int most)
        {
            using DeflateStream from = new DeflateStream(new MemoryStream(bytes, start, count), CompressionMode.Decompress);
            using MemoryStream to = new MemoryStream();
            byte[] part = new byte[8192];
            for (int read; (read = from.Read(part, 0, part.Length)) > 0;)
            {
                if (to.Length + read > most)
                    throw new InvalidDataException("size");
                to.Write(part, 0, read);
            }
            return to.ToArray();
        }

        internal static byte[] Deflate(byte[] raw)
        {
            using MemoryStream to = new MemoryStream();
            using (DeflateStream stream = new DeflateStream(to, System.IO.Compression.CompressionLevel.Optimal))
                stream.Write(raw, 0, raw.Length);
            return to.ToArray();
        }

        private static World_ Read(string file)
        {
            byte[] bytes = File.ReadAllBytes(file);
            return Parse(Unpack(bytes), bytes[4]);
        }

        private static byte[] Unpack(byte[] file)
        {
            if (file.Length < 5 || !file.Take(4).SequenceEqual(Magic))
                throw new InvalidDataException("head");
            if (file[4] > Version)
                throw new NewerException();
            if (file.Length < Header || BitConverter.ToInt32(file, 5) != file.Length - Header)
                throw new InvalidDataException("length");
            using SHA256 sha = SHA256.Create();
            if (!sha.ComputeHash(file, Header, file.Length - Header).SequenceEqual(file.Skip(9).Take(32)))
                throw new InvalidDataException("checksum");
            return Inflate(file, Header, file.Length - Header, MostRaw);
        }

        private static void Write(string file, List<byte[]> parts, bool tell)
        {
            string name = Path.GetFileNameWithoutExtension(file);
            writer = writer.ContinueWith(_ =>
            {
                try
                {
                    byte[] raw = Join(parts);
                    if (!tell && lastFile == file && lastRaw != null && raw.AsSpan().SequenceEqual(lastRaw))
                        return;
                    WriteFile(file, raw);
                    lastFile = file;
                    lastRaw = raw;
                    if (tell)
                        results.Enqueue((true, $"{name} is saved."));
                }
                catch (Exception e)
                {
                    lastRaw = null;
                    results.Enqueue((false, $"{name} could not be saved. {e.Message}"));
                }
            }, TaskScheduler.Default);
        }

        private static void WriteFile(string file, byte[] raw)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            string backup = file + ".bak", fresh = file + ".tmp";
            // A damaged file never takes the place of a good backup
            bool good = Good(file);
            byte[] packed = Deflate(raw), whole = new byte[Header + packed.Length];
            using (BinaryWriter to = new BinaryWriter(new MemoryStream(whole)))
            using (SHA256 sha = SHA256.Create())
            {
                to.Write(Magic);
                to.Write(Version);
                to.Write(packed.Length);
                to.Write(sha.ComputeHash(packed));
                to.Write(packed);
            }
            using (FileStream stream = new FileStream(fresh, FileMode.Create, FileAccess.Write))
            {
                stream.Write(whole, 0, whole.Length);
                stream.Flush(true);
            }
            if (File.Exists(file))
                File.Replace(fresh, file, good ? backup : null);
            else
                File.Move(fresh, file);
            written = whole;
        }

        /// <summary>Throws NewerException for a file that must stay as it is.</summary>
        private static bool Good(string file)
        {
            try
            {
                byte[] whole = File.ReadAllBytes(file);
                if (written == null || !whole.AsSpan().SequenceEqual(written))
                    Parse(Unpack(whole), whole[4]);
                return true;
            }
            catch (NewerException)
            {
                throw;
            }
            catch (Exception)
            {
                return false;
            }
        }
        #endregion
    }
}
