/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Play/VbMusicPlay.cs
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
using iiMenu.Modules.Classes.Toys;
using iiMenu.Libraries.Core;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using MenuAssets = iiMenu.Libraries.Core.Assets;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes.Minecraft.Play
{
    /// <summary>What you hear and see of jukeboxes, campfires, item frames and chests.</summary>
    public static class VbMusicPlay
    {
        private const float Step = 0.25f, Hear = 64f * VbWorld.Cell, See = 24f;
        // shortcut: only the nearest few play at once, so that nobody can make a PC stream hundreds of songs
        private const int MostSongs = 4;

        private sealed class Song
        {
            public int disc;
            public float retryAt;
            public AudioSource source;
            public AudioClip clip;
            public bool gone, over;
        }

        private sealed class Shown
        {
            public GameObject model;
            public ushort id, value;
            public bool seen;
        }

        private static readonly Dictionary<Vector3Int, Song> songs = new Dictionary<Vector3Int, Song>();
        private static readonly Dictionary<(Vector3Int cell, int slot), Shown> items = new Dictionary<(Vector3Int, int), Shown>();
        private static readonly HashSet<Vector3Int> fires = new HashSet<Vector3Int>();
        private static readonly List<Vector3Int> near = new List<Vector3Int>();
        private static Transform root;
        private static ParticleSystem notes, smoke;
        private static Vector3Int? looking;
        private static float next, tellAt, burnAt;

        public static void Enable(Transform parent)
        {
            root = parent;
            VbWorld.Changed += OnChanged;
            VbWorld.Cleared += OnCleared;
            VbData.Blocks[VbData.Barrel].opens = cell =>
            {
                VbHud.OpenBox(cell);
                return true;
            };
        }

        public static void Disable()
        {
            VbWorld.Changed -= OnChanged;
            VbWorld.Cleared -= OnCleared;
            OnCleared();
            Drop(notes, smoke);
            notes = smoke = null;
            looking = null;
            root = null;
        }

        private static void OnCleared()
        {
            foreach (Song song in songs.Values)
                Stop(song);
            songs.Clear();
            foreach (Shown item in items.Values)
                Object.Destroy(item.model);
            items.Clear();
            fires.Clear();
        }

        private static void OnChanged(Vector3Int cell, ushort before, ushort now)
        {
            byte block = VbWorld.Block(now);
            int was = VbWorld.Meta(before), meta = VbWorld.Meta(now), flipped = was ^ meta;
            if (block == VbData.Campfire && VbMusic.Burns(meta))
                fires.Add(cell);
            else if (VbWorld.Block(before) == VbData.Campfire)
                fires.Remove(cell);
            if (block != VbWorld.Block(before))
                return;
            string sound = null;
            if (block == VbData.Crate && (flipped & 4) != 0 && meta >> 3 != 2)
                sound = (meta & 4) != 0 ? "chest_open" : "chest_close";
            else if (block == VbData.EnderChest && (flipped & 4) != 0)
                sound = (meta & 4) != 0 ? "ender_open" : "ender_close";
            else if (block == VbData.Barrel && (flipped & 8) != 0)
                sound = (meta & 8) != 0 ? "barrel_open" : "barrel_close";
            else if (block == VbData.Campfire && (flipped & 4) != 0)
                sound = "fizz";
            else if (block == VbData.ItemFrame && flipped != 0)
                sound = (flipped & 64) != 0 ? "frame_add" : "frame_turn";
            if (sound != null)
                VbSounds.Play(sound, VbWorld.Middle(cell), 0.5f);
        }

        public static void Update()
        {
            if (root == null)
                return;
            Look();
            Burn();
            if (Time.time < next)
                return;
            float passed = Mathf.Min(Time.time - next + Step, 2f);
            next = Time.time + Step;
            VbMusic.Tick(passed);
            Songs();
            Items();
            Particles();
            Flames();
        }

        #region Looking into a chest
        private static void Look()
        {
            Vector3Int? now = VbHud.OpenCell;
            if (now == looking && (now == null || Time.time < tellAt))
                return;
            if (looking.HasValue && now != looking)
                Tell(looking.Value, 1);
            if (now.HasValue)
                Tell(now.Value, 0);
            looking = now;
            tellAt = Time.time + 2f;
        }

        private static void Tell(Vector3Int cell, int side)
        {
            byte block = VbWorld.Block(VbWorld.Get(cell));
            if (block == VbData.Crate || block == VbData.Barrel || block == VbData.EnderChest)
                VbWorld.Do(new VbAction { kind = VbAct.Apply, cell = cell, id = side, point = VbWorld.Middle(cell) });
        }
        #endregion

        #region Songs
        private static void Songs()
        {
            near.Clear();
            foreach (Vector3Int cell in VbWorld.Boxes.Keys)
                if (VbMusic.DiscIn(cell, out _) >= 0 && Away(cell) < Hear)
                    near.Add(cell);
            if (near.Count > MostSongs)
            {
                near.Sort((one, two) => Away(one).CompareTo(Away(two)));
                near.RemoveRange(MostSongs, near.Count - MostSongs);
            }
            foreach (Vector3Int cell in songs.Keys.Where(cell => !near.Contains(cell) || songs[cell].disc != VbMusic.DiscIn(cell, out _)).ToArray())
            {
                Stop(songs[cell]);
                songs.Remove(cell);
            }
            foreach (Vector3Int cell in near)
            {
                int disc = VbMusic.DiscIn(cell, out float at);
                if (!songs.TryGetValue(cell, out Song song))
                {
                    songs[cell] = song = new Song { disc = disc };
                    if (at < 3f)
                        VbHud.Say("Now Playing: " + VbMusic.Discs[disc].title);
                    if (!Over(disc, at))
                        Start(song, cell);
                }
                if (Over(disc, at))
                {
                    song.over = true;
                    if (song.source == null || !song.source.isPlaying)
                        Free(song);
                }
                else if (song.over || song.clip != null && !song.source.isPlaying && at < song.clip.length - 2f && Time.time > song.retryAt)
                    // The audio was restarted, or it was put in again before it was noticed
                    Start(song, cell);
                else if (song.clip != null)
                    song.source.volume = VbSounds.Volume;
            }
        }

        private static float Away(Vector3Int cell) => Vector3.Distance(VbWorld.Middle(cell), ToyPlayer.Head);

        // The files are up to a second longer than the songs in Minecraft
        private static bool Over(int disc, float at) => at > VbMusic.Discs[disc].seconds + 1f;

        private static void Start(Song song, Vector3Int cell)
        {
            Free(song);
            song.over = false;
            song.retryAt = Time.time + 5f;
            string path = $"{VbSounds.Folder}/Music/{VbMusic.Discs[song.disc].file}.ogg";
            MenuAssets.LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/{path}", path, clip =>
            {
                // Each jukebox has a clip of its own, as one that streams can only play once at a time
                MenuAssets.audioFilePool.Remove(path);
                if (clip == null)
                    return;
                VbMusic.DiscIn(cell, out float at);
                if (song.gone || song.clip != null || root == null || at >= clip.length - 0.1f)
                {
                    Object.Destroy(clip);
                    return;
                }
                song.clip = clip;
                if (song.source == null)
                {
                    song.source = ToyWorld.Speaker("Jukebox", root);
                    song.source.rolloffMode = AudioRolloffMode.Linear;
                    song.source.minDistance = 1f;
                    song.source.maxDistance = Hear;
                }
                song.source.transform.position = VbWorld.Middle(cell);
                song.source.clip = clip;
                song.source.volume = VbSounds.Volume;
                song.source.Play();
                if (at > 0.5f)
                    song.source.time = at;
            }, true);
        }

        private static void Free(Song song)
        {
            if (song.source != null)
                song.source.Stop();
            if (song.clip != null)
                Object.Destroy(song.clip);
            song.clip = null;
        }

        private static void Stop(Song song)
        {
            song.gone = true;
            Free(song);
            if (song.source != null)
                Object.Destroy(song.source.gameObject);
        }
        #endregion

        #region Things on campfires and in frames
        private static void Items()
        {
            foreach (Shown item in items.Values)
                item.seen = false;
            foreach (KeyValuePair<Vector3Int, VbBox> box in VbWorld.Boxes)
            {
                ushort value = VbWorld.Get(box.Key);
                byte block = VbWorld.Block(value);
                if (block != VbData.Campfire && block != VbData.ItemFrame || Away(box.Key) > See)
                    continue;
                for (int i = 0; i < box.Value.slots.Length; i++)
                    if (!box.Value.slots[i].Empty)
                        Show(box.Key, i, value, VbBrewing.Look(box.Value.slots[i]));
            }
            foreach ((Vector3Int, int) old in items.Where(pair => !pair.Value.seen).Select(pair => pair.Key).ToArray())
            {
                Object.Destroy(items[old].model);
                items.Remove(old);
            }
        }

        private static void Show(Vector3Int cell, int slot, ushort value, ushort id)
        {
            if (items.TryGetValue((cell, slot), out Shown item) && (item.id != id || item.value != value))
            {
                Object.Destroy(item.model);
                item = null;
            }
            if (item == null)
            {
                items[(cell, slot)] = item = new Shown { model = VbMesh.ItemModel(id, root), id = id, value = value };
                Put(item.model.transform, id, cell, value, slot);
            }
            item.seen = true;
            VbMesh.Tint(item.model, VbWorld.Middle(cell));
        }

        internal static void Put(Transform model, ushort id, Vector3Int cell, ushort value, int slot)
        {
            bool flat = VbTiles.ItemTile(id) >= 0;
            int meta = VbWorld.Meta(value);
            Quaternion turn;
            Vector3 at;
            float size;
            if (VbWorld.Block(value) == VbData.Campfire)
            {
                turn = Quaternion.Euler(90f, ((meta & 3) + slot) * 90f, 0f);
                at = new Vector3(0f, 0.449f - 0.5f, 0f) + turn * new Vector3(-0.3125f, -0.3125f, 0f);
                size = 0.375f;
            }
            else
            {
                turn = VbMusic.Facing(meta & 7) * Quaternion.Euler(0f, 0f, (meta >> 3 & 7) * -45f);
                at = (Vector3)VbWorld.Sides[meta & 7] * -0.4375f;
                size = flat ? 0.5f : 0.25f;
            }
            // Tools are made to be held at their handle, here the middle of the picture counts
            bool tool = VbData.Item(VbBrewing.Id(id)).tool != VbTool.None, bow = id == VbData.Slinger;
            Quaternion undo = tool ? Quaternion.Inverse(Quaternion.Euler(0f, 0f, 45f)) : bow ? Quaternion.Inverse(Quaternion.Euler(0f, 90f, 0f) * Quaternion.Euler(0f, 0f, 45f)) : Quaternion.identity;
            Vector3 off = tool ? new Vector3(3.75f, 3.75f, 0f) : bow ? new Vector3(3f, -3f, 0f) : Vector3.zero;
            model.localScale = Vector3.one * (size * VbWorld.Cell);
            model.SetPositionAndRotation(VbWorld.Middle(cell) + (at - turn * off * (size / 16f)) * VbWorld.Cell, turn * undo);
        }
        #endregion

        #region Smoke, notes and fire
        private static void Particles()
        {
            if (!VbTiles.Ready)
                return;
            foreach (Vector3Int cell in VbWorld.Boxes.Keys)
                // One every second, like the song that plays is asked for
                if (Away(cell) < See && VbMusic.Plays(cell) && VbMusic.DiscIn(cell, out float at) >= 0 && at % 1f < Step)
                    Puff(ref notes, VbData.NotePicture, 60).Emit(new ParticleSystem.EmitParams
                    {
                        position = VbWorld.Middle(cell) + Vector3.up * (0.7f * VbWorld.Cell), velocity = Vector3.up * 0.8f, startLifetime = 0.35f, startSize = 0.3f * VbWorld.Cell, startColor = Color.HSVToRGB(Random.Range(0, 4) / 24f, 1f, 1f)
                    }, 1);
            foreach (Vector3Int cell in fires)
            {
                if (Away(cell) > See)
                    continue;
                Vector3 middle = VbWorld.Middle(cell);
                if (Random.value < Step * 0.6f)
                    VbSounds.Play("campfire", middle, Random.Range(0.5f, 1f));
                if (Random.value > 0.55f)
                    continue;
                // Over hay it goes up much further
                bool signal = VbWorld.Block(VbWorld.Get(cell + Vector3Int.down)) == VbData.Thatch;
                Color light = VbMesh.LightAt(middle).gamma;
                light.a = signal ? 0.95f : 0.9f;
                for (int i = Random.Range(2, 4); i > 0; i--)
                    Puff(ref smoke, VbData.SmokePicture, 400).Emit(new ParticleSystem.EmitParams
                    {
                        position = middle + new Vector3(Random.Range(-0.33f, 0.33f), Random.Range(0f, 0.5f), Random.Range(-0.33f, 0.33f)) * VbWorld.Cell, velocity = new Vector3(Random.Range(-0.06f, 0.06f), 1.4f * VbWorld.Cell, Random.Range(-0.06f, 0.06f)),
                        startLifetime = signal ? Random.Range(14f, 16.5f) : Random.Range(4f, 6.5f), startSize = Random.Range(0.6f, 1.2f) * VbWorld.Cell, startColor = light
                    }, 1);
            }
        }

        private static void Flames()
        {
            if (!VbTiles.Ready)
                return;
            foreach (Vector3Int cell in VbFire.All.Keys)
            {
                if (Away(cell) > See)
                    continue;
                Vector3 middle = VbWorld.Middle(cell);
                // However much burns, it is about as loud as a few fires
                if (Random.value * VbFire.All.Count < Step)
                    VbSounds.Play("fire", middle, Random.Range(0.5f, 1f));
                if (Random.value > 0.15f)
                    continue;
                Color light = VbMesh.LightAt(middle).gamma * 0.4f;
                light.a = 0.8f;
                Puff(ref smoke, VbData.SmokePicture, 400).Emit(new ParticleSystem.EmitParams
                {
                    position = middle + new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(0.1f, 0.7f), Random.Range(-0.4f, 0.4f)) * VbWorld.Cell, velocity = Vector3.up * Random.Range(0.3f, 0.6f),
                    startLifetime = Random.Range(0.8f, 1.6f), startSize = Random.Range(0.4f, 0.8f) * VbWorld.Cell, startColor = light
                }, 1);
            }
        }

        internal static void Drop(params ParticleSystem[] systems)
        {
            foreach (ParticleSystem system in systems)
                if (system != null)
                {
                    Material paint = system.GetComponent<ParticleSystemRenderer>().sharedMaterial;
                    Object.Destroy(paint.mainTexture);
                    Object.Destroy(paint);
                    Object.Destroy(system.gameObject);
                }
        }

        /// <summary>With more frames it plays that many pictures, from this one on.</summary>
        internal static ParticleSystem Puff(ref ParticleSystem system, int picture, int most, int frames = 1)
        {
            if (system != null)
                return system;
            GameObject holder = new GameObject("Puffs");
            holder.transform.SetParent(root, false);
            system = holder.AddComponent<ParticleSystem>();
            system.Stop();
            ParticleSystem.MainModule main = system.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = most;
            main.playOnAwake = false;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = false;
            ParticleSystem.ColorOverLifetimeModule fade = system.colorOverLifetime;
            fade.enabled = frames == 1;
            Gradient gone = new Gradient();
            gone.SetKeys(new[] { new GradientColorKey(Color.white, 0f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.4f), new GradientAlphaKey(0f, 1f) });
            fade.color = gone;
            Texture2D texture = new Texture2D(VbTiles.Size * frames, VbTiles.Size, TextureFormat.RGBA32, false) { name = "iiMenu_VbPuff", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            for (int i = 0; i < frames; i++)
                texture.SetPixels32(i * VbTiles.Size, 0, VbTiles.Size, VbTiles.Size, VbTiles.Pixels(picture + i));
            texture.Apply(false, true);
            ParticleSystem.TextureSheetAnimationModule sheet = system.textureSheetAnimation;
            sheet.enabled = frames > 1;
            sheet.numTilesX = frames;
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0.999f, AnimationCurve.Linear(0f, 0f, 1f, 1f));
            holder.GetComponent<ParticleSystemRenderer>().sharedMaterial = new Material(ToyPlayer.SpriteShader) { mainTexture = texture };
            system.Play();
            return system;
        }

        private static void Burn()
        {
            Vector3Int head = VbWorld.CellAt(ToyPlayer.Head), feet = VbWorld.CellAt(ToyPlayer.Head + Vector3.down * (0.4f * ToyPlayer.Scale));
            bool inFire = VbFire.All.ContainsKey(head) || VbFire.All.ContainsKey(feet);
            if (Time.time < burnAt || !inFire && !fires.Contains(feet))
                return;
            if (inFire && !VbPlayer.IsCreative)
                VbPlayer.Body.Burning = Mathf.Max(VbPlayer.Body.Burning, 8f * (1f - 0.15f * VbPlayer.Body.Cool));
            burnAt = Time.time + 0.5f;
            VbPlayer.Hurt(1f, "Fire", Vector3.zero);
        }
        #endregion
    }
}
