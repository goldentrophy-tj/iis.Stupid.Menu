/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/VbSounds.cs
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

using iiMenu.Libraries.Core;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using MenuAssets = iiMenu.Libraries.Core.Assets;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes
{
    /// <summary>Every sound of Minecraft, one ogg file each. Files in the menu folder can be edited, name_1, name_2 and so on are picked at random.</summary>
    public static class VbSounds
    {
        internal const string Folder = "Audio/Mods/Fun/Minecraft";
        private const int Speakers = 16;
        public static float Volume = 0.6f;

        // How many files the server has of each, 0 is a single one without a number
        private static readonly Dictionary<string, int> files = new Dictionary<string, int>
        {
            { "dig_soft", 4 }, { "dig_stone", 4 }, { "dig_wood", 4 }, { "dig_snow", 4 },
            { "break_soft", 3 }, { "break_stone", 3 }, { "break_wood", 3 }, { "break_snow", 3 },
            { "place", 3 }, { "door", 0 }, { "pickup", 0 }, { "eat", 3 }, { "hurt", 3 }, { "splash", 2 },
            { "chest_open", 0 }, { "chest_close", 3 }, { "barrel_open", 2 }, { "barrel_close", 0 }, { "campfire", 3 }, { "fizz", 0 }, { "frame_add", 2 }, { "frame_turn", 2 },
            { "enchant", 3 }, { "anvil_use", 0 }, { "anvil_land", 0 }, { "anvil_break", 0 }, { "grindstone", 3 },
            { "brew", 2 }, { "bottle_fill", 3 }, { "bottle_empty", 2 }, { "drink", 2 }, { "potion_break", 3 },
            { "fuse", 0 }, { "boom", 0 }, { "craft", 0 }, { "swing", 2 },
            { "mob_hurt", 2 }, { "mob_die", 2 }, { "boss_roar", 2 },
            { "mob_cow_idle", 3 }, { "mob_cow_hurt", 2 }, { "mob_cow_die", 2 },
            { "mob_pig_idle", 3 }, { "mob_pig_hurt", 2 }, { "mob_pig_die", 2 },
            { "mob_chicken_idle", 3 }, { "mob_chicken_hurt", 2 }, { "mob_chicken_die", 2 },
            { "mob_zombie_idle", 3 }, { "mob_zombie_hurt", 2 }, { "mob_zombie_die", 2 },
            { "mob_skeleton_idle", 3 }, { "mob_skeleton_hurt", 2 }, { "mob_skeleton_die", 2 },
            { "mob_creeper_hurt", 2 }, { "mob_creeper_die", 2 },
            { "mob_spider_idle", 3 }, { "mob_spider_hurt", 2 }, { "mob_spider_die", 2 },
            { "mob_phantom_idle", 3 }, { "mob_phantom_hurt", 2 }, { "mob_phantom_die", 2 },
            { "mob_wither_idle", 3 }, { "mob_wither_hurt", 2 }, { "mob_wither_die", 0 }, { "mob_wither_shoot", 2 },
            { "mob_enderdragon_idle", 3 }, { "mob_enderdragon_hurt", 2 }, { "mob_enderdragon_die", 0 }, { "mob_enderdragon_flap", 3 },
            { "mob_villager_idle", 3 }, { "mob_villager_hurt", 2 }, { "mob_villager_die", 0 }, { "mob_villager_yes", 3 }, { "mob_villager_no", 3 },
            { "mob_wolf_idle", 3 }, { "mob_wolf_hurt", 3 }, { "mob_wolf_die", 0 }, { "mob_wolf_growl", 3 }, { "mob_wolf_shake", 0 },
            { "mob_sheep_idle", 3 }, { "mob_sheep_hurt", 2 }, { "mob_sheep_die", 0 }, { "shear", 0 },
            { "till", 2 }, { "bonemeal", 2 }, { "compost", 2 }, { "berries", 2 },
            { "mob_skeleton_shoot", 2 }, { "arrow_hit", 3 }, { "fangs", 2 },
            { "bobber_cast", 0 }, { "bobber_reel", 2 }, { "bobber_splash", 0 }, { "throw", 0 }, { "elytra", 0 }, { "rocket", 0 }, { "shield_block", 3 }, { "totem", 0 }, { "flint", 0 }, { "teleport", 2 },
            { "minecart", 0 }, { "paddle_water", 3 }, { "paddle_land", 3 },
            { "click", 0 }, { "click_wood", 0 }, { "piston_out", 0 }, { "piston_in", 0 }, { "iron_door_open", 0 }, { "iron_door_close", 0 }, { "iron_trapdoor_open", 0 }, { "iron_trapdoor_close", 0 }, { "trapdoor", 2 }, { "gate", 2 }, { "bell_ring", 2 },
            { "note_harp", 0 }, { "note_basedrum", 0 }, { "note_snare", 0 }, { "note_hat", 0 }, { "note_bass", 0 }, { "note_flute", 0 }, { "note_bell", 0 }, { "note_guitar", 0 }, { "note_chime", 0 }, { "note_xylophone", 0 }, { "note_iron_xylophone", 0 }, { "note_cow_bell", 0 }, { "note_didgeridoo", 0 }, { "note_bit", 0 }, { "note_banjo", 0 }, { "note_pling", 0 }
        };
        public static readonly string[] Names = files.Keys.ToArray();

        private static readonly Dictionary<string, List<AudioClip>> clips = new Dictionary<string, List<AudioClip>>();
        private static readonly Dictionary<string, int> last = new Dictionary<string, int>();
        private static readonly AudioSource[] sources = new AudioSource[Speakers];
        private static Transform root;
        private static int next, session;

        public static void Load(Transform parent)
        {
            root = parent;
            AudioSettings.OnAudioConfigurationChanged += Reload;
            int mine = ++session;
            string local = $"{PluginInfo.BaseDirectory}/{Folder}";
            List<string> wanted = Directory.Exists(local) ? Directory.GetFiles(local, "*.ogg").Select(Path.GetFileNameWithoutExtension).ToList() : new List<string>();
            // A name with any file in the folder only uses those, so replaced sounds never get the server's variants mixed in
            HashSet<string> replaced = new HashSet<string>(wanted.Select(Plain));
            foreach (KeyValuePair<string, int> file in files.Where(file => !replaced.Contains(file.Key)))
                wanted.AddRange(file.Value == 0 ? new[] { file.Key } : Enumerable.Range(1, file.Value).Select(i => $"{file.Key}_{i}"));

            foreach (string file in wanted)
            {
                string path = $"{Folder}/{file}.ogg", name = Plain(file);
                MenuAssets.LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/{path}", path, clip =>
                {
                    if (clip == null)
                        return;
                    MenuAssets.audioFilePool.Remove(path);
                    if (mine != session)
                    {
                        Object.Destroy(clip);
                        return;
                    }
                    if (!clips.TryGetValue(name, out List<AudioClip> variants))
                        clips[name] = variants = new List<AudioClip>();
                    variants.Add(clip);
                });
            }
        }

        private static string Plain(string file) => Regex.Replace(file, @"_\d+$", "");

        public static void Free()
        {
            StopMusic();
            session++;
            AudioSettings.OnAudioConfigurationChanged -= Reload;
            foreach (AudioSource source in sources)
                if (source != null)
                    Object.Destroy(source.gameObject);
            foreach (AudioClip clip in clips.Values.SelectMany(variants => variants))
                Object.Destroy(clip);
            clips.Clear();
            Array.Clear(sources, 0, Speakers);
            root = null;
        }

        // Clips stay silent after the audio restarts
        private static void Reload(bool changed)
        {
            Transform parent = root;
            Free();
            Load(parent);
        }

        /// <summary>One of the clips with this name, or null while it is not there.</summary>
        internal static AudioClip Clip(string name) => clips.TryGetValue(name, out List<AudioClip> variants) ? variants[0] : null;

        /// <summary>Pitch 0 is a bit of chance around the normal one.</summary>
        public static void Play(string name, Vector3 at, float volume = 1f, float pitch = 0f)
        {
            if (root == null)
                return;
            if (!clips.TryGetValue(name, out List<AudioClip> variants))
            {
                string generic = name.EndsWith("_hurt") ? "mob_hurt" : name.EndsWith("_die") ? "mob_die" : null;
                if (!name.StartsWith("mob_") || generic == null || !clips.TryGetValue(generic, out variants))
                    return;
                name = generic;
            }
            last.TryGetValue(name, out int pick);
            last[name] = pick = (pick + Random.Range(1, variants.Count)) % variants.Count;

            int index = next++ % Speakers;
            for (int i = 1; i < Speakers && sources[index] != null && sources[index].isPlaying; i++)
                index = next++ % Speakers;
            AudioSource source = sources[index];
            if (source == null)
                sources[index] = source = ToyWorld.Speaker("Minecraft Speaker", root);
            source.transform.position = at;
            source.pitch = pitch > 0f ? pitch : Random.Range(0.92f, 1.08f);
            source.clip = variants[pick];
            source.volume = Mathf.Clamp01(volume) * Volume;
            source.Play();
        }

        #region Music
        private const float FadeTime = 1.5f, SoonestSong = 120f;
        // How many songs there are for survival and for creative
        private static readonly int[] songs = { 12, 6 }, lastSong = { -1, -1 };
        private static float MusicVolume => Volume * 0.5f;
        private static AudioSource music;
        private static AudioClip song;
        private static float musicAt;
        private static int mood, asked;
        private static bool asking;

        /// <summary>For every frame that the music is on. Only the song that plays is in memory.</summary>
        public static void PlayMusic()
        {
            if (root == null)
                return;
            int now = VbPlayer.IsCreative ? 1 : 0;
            bool change = now != mood;
            if (song != null)
            {
                music.volume = Mathf.MoveTowards(music.volume, change ? 0f : MusicVolume, MusicVolume / FadeTime * Time.unscaledDeltaTime);
                if (change ? music.volume > 0f : music.isPlaying)
                    return;
                DropSong();
                musicAt = Mathf.Max(musicAt, Time.unscaledTime + Random.Range(10f, 30f));
            }
            if (change)
            {
                mood = now;
                musicAt = 0f;
                asking = false;
                asked++;
            }
            if (!asking && Time.unscaledTime >= musicAt)
                NextSong();
        }

        private static void NextSong()
        {
            asking = true;
            // Also for songs that are short or missing, so nothing loads again and again
            musicAt = Time.unscaledTime + SoonestSong;
            int mine = ++asked, count = songs[mood], before = lastSong[mood], pick = lastSong[mood] = before < 0 ? Random.Range(0, count) : (before + Random.Range(1, count)) % count;
            string path = $"{Folder}/Music/{(mood == 1 ? "creative" : "survival")}_{pick + 1}.ogg";
            MenuAssets.LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/{path}", path, clip =>
            {
                MenuAssets.audioFilePool.Remove(path);
                if (mine != asked)
                {
                    if (clip != null)
                        Object.Destroy(clip);
                    return;
                }
                asking = false;
                if (clip == null)
                    return;
                if (music == null)
                {
                    music = ToyWorld.Speaker("Minecraft Music", root);
                    music.spatialBlend = 0f;
                }
                song = clip;
                music.clip = clip;
                music.volume = MusicVolume;
                music.Play();
            }, true);
        }

        private static void DropSong()
        {
            if (song == null)
                return;
            music.Stop();
            music.clip = null;
            Object.Destroy(song);
            song = null;
        }

        public static void StopMusic()
        {
            DropSong();
            if (music != null)
                Object.Destroy(music.gameObject);
            music = null;
            musicAt = 0f;
            asking = false;
            asked++;
        }
        #endregion

        /// <summary>The kind of sound a block makes: soft, stone, wood or snow.</summary>
        public static string Kind(VbBlock block)
        {
            if (block?.sound != null)
                return block.sound;
            if (block == null || block.tool == VbTool.Spade || block.tool == VbTool.Blade || block.id == VbData.Bedroll)
                return "soft";
            return block.tool == VbTool.Pick || block.id == VbData.Glass ? "stone" : "wood";
        }
    }
}
