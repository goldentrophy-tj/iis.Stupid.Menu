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

using iiMenu.Modules.Classes.Minecraft.Blocks;
using iiMenu.Modules.Classes.Toys;
using iiMenu.Libraries.Core;
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using MenuAssets = iiMenu.Libraries.Core.Assets;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes.Minecraft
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
            { "dig_soft", 6 }, { "dig_stone", 6 }, { "dig_wood", 6 }, { "dig_snow", 4 },
            { "break_soft", 4 }, { "break_stone", 4 }, { "break_wood", 4 }, { "break_snow", 4 },
            { "place", 4 }, { "door", 4 }, { "pickup", 1 }, { "eat", 3 }, { "hurt", 3 }, { "splash", 3 },
            { "chest_open", 1 }, { "chest_close", 3 }, { "ender_open", 1 }, { "ender_close", 1 }, { "barrel_open", 2 }, { "barrel_close", 1 }, { "campfire", 6 }, { "fizz", 1 }, { "frame_add", 4 }, { "frame_turn", 4 },
            { "enchant", 3 }, { "anvil_use", 1 }, { "anvil_land", 1 }, { "anvil_break", 1 }, { "grindstone", 3 },
            { "brew", 2 }, { "bottle_empty", 2 }, { "drink", 1 }, { "potion_break", 3 },
            { "fuse", 1 }, { "fire", 0 }, { "boom", 4 }, { "swing", 4 },
            { "mob_hurt", 3 }, { "mob_die", 3 }, { "boss_roar", 4 },
            { "mob_cow_idle", 4 }, { "mob_cow_hurt", 3 }, { "mob_cow_die", 3 },
            { "mob_pig_idle", 3 }, { "mob_pig_hurt", 3 }, { "mob_pig_die", 2 },
            { "mob_chicken_idle", 3 }, { "mob_chicken_hurt", 2 }, { "mob_chicken_die", 2 },
            { "mob_zombie_idle", 3 }, { "mob_zombie_hurt", 2 }, { "mob_zombie_die", 1 },
            { "mob_skeleton_idle", 3 }, { "mob_skeleton_hurt", 4 }, { "mob_skeleton_die", 1 },
            { "mob_creeper_hurt", 4 }, { "mob_creeper_die", 1 },
            { "mob_spider_idle", 4 }, { "mob_spider_hurt", 4 }, { "mob_spider_die", 1 },
            { "mob_phantom_idle", 5 }, { "mob_phantom_hurt", 3 }, { "mob_phantom_die", 3 },
            { "mob_wither_idle", 4 }, { "mob_wither_hurt", 4 }, { "mob_wither_die", 1 }, { "mob_wither_shoot", 1 },
            { "mob_enderdragon_idle", 4 }, { "mob_enderdragon_hurt", 4 }, { "mob_enderdragon_die", 1 }, { "mob_enderdragon_flap", 6 },
            { "mob_villager_idle", 3 }, { "mob_villager_hurt", 4 }, { "mob_villager_die", 1 }, { "mob_villager_yes", 3 }, { "mob_villager_no", 3 },
            { "mob_wolf_idle", 3 }, { "mob_wolf_hurt", 3 }, { "mob_wolf_die", 1 }, { "mob_wolf_growl", 3 }, { "mob_wolf_shake", 1 },
            { "mob_sheep_idle", 3 }, { "mob_sheep_hurt", 3 }, { "mob_sheep_die", 3 }, { "shear", 1 },
            { "mob_cat_idle", 4 }, { "mob_cat_purr", 1 }, { "mob_cat_hurt", 2 }, { "mob_cat_die", 1 },
            { "till", 4 }, { "bonemeal", 5 }, { "compost", 4 }, { "berries", 2 },
            { "mob_skeleton_shoot", 1 }, { "arrow_hit", 4 }, { "fangs", 1 },
            { "bobber_cast", 1 }, { "bobber_reel", 3 }, { "bobber_splash", 1 }, { "throw", 1 }, { "elytra", 1 }, { "rocket", 1 }, { "shield_block", 5 }, { "totem", 1 }, { "flint", 1 }, { "teleport", 2 },
            { "minecart", 1 }, { "paddle_water", 8 }, { "paddle_land", 6 },
            { "click", 1 }, { "click_wood", 1 }, { "piston_out", 0 }, { "piston_in", 0 }, { "iron_door_open", 4 }, { "iron_door_close", 4 }, { "iron_trapdoor_open", 4 }, { "iron_trapdoor_close", 4 }, { "trapdoor", 5 }, { "gate", 2 }, { "bell_ring", 2 },
            { "note_harp", 1 }, { "note_basedrum", 1 }, { "note_snare", 1 }, { "note_hat", 1 }, { "note_bass", 1 }, { "note_flute", 1 }, { "note_bell", 1 }, { "note_guitar", 1 }, { "note_chime", 1 }, { "note_xylophone", 1 }, { "note_iron_xylophone", 1 }, { "note_cow_bell", 1 }, { "note_didgeridoo", 1 }, { "note_bit", 1 }, { "note_banjo", 1 }, { "note_pling", 1 }
        };
        // What the server has no file of sounds like something else. A file with that name in the folder is used instead
        private static readonly Dictionary<string, (string name, float pitch)> others = new Dictionary<string, (string, float)>
        {
            { "portal_trigger", ("teleport", 0.5f) }, { "portal", ("teleport", 0.4f) }, { "portal_travel", ("teleport", 0f) }, { "end_portal", ("totem", 0f) }, { "eye_place", ("frame_add", 0f) }, { "fireball", ("mob_wither_shoot", 0f) },
            { "mob_blaze_idle", ("campfire", 0f) }, { "mob_blaze_hurt", ("mob_creeper_hurt", 0f) }, { "mob_blaze_die", ("mob_creeper_die", 0f) },
            { "mob_ghast_idle", ("mob_phantom_idle", 0f) }, { "mob_ghast_hurt", ("mob_phantom_hurt", 0f) }, { "mob_ghast_die", ("mob_phantom_die", 0f) },
            { "mob_zombified_piglin_idle", ("mob_pig_idle", 0f) }, { "mob_zombified_piglin_hurt", ("mob_pig_hurt", 0f) }, { "mob_zombified_piglin_die", ("mob_pig_die", 0f) },
            { "mob_magma_cube_hurt", ("dig_soft", 0f) }, { "mob_magma_cube_die", ("break_soft", 0f) },
            { "mob_wither_skeleton_idle", ("mob_skeleton_idle", 0f) }, { "mob_wither_skeleton_hurt", ("mob_skeleton_hurt", 0f) }, { "mob_wither_skeleton_die", ("mob_skeleton_die", 0f) },
            { "mob_enderman_teleport", ("teleport", 0f) },
            { "mob_slime_hurt", ("dig_soft", 0f) }, { "mob_slime_die", ("break_soft", 0f) }, { "mob_slime_jump", ("dig_soft", 0.8f) }, { "mob_snow_golem_hurt", ("dig_snow", 0f) }, { "mob_snow_golem_die", ("break_snow", 0f) },
            { "mob_iron_golem_hurt", ("iron_door_close", 0f) }, { "mob_iron_golem_die", ("anvil_break", 0f) }, { "mob_iron_golem_attack", ("iron_door_open", 0.7f) }, { "mob_iron_golem_repair", ("anvil_use", 0f) }, { "pumpkin_carve", ("dig_wood", 0f) }
        };
        private sealed class Sound
        {
            public readonly List<AudioClip> clips = new List<AudioClip>();
            public int coming, last;
            /// <summary>What was played before the first clip was there. It still sounds when that takes no longer than this.</summary>
            public float until, volume, pitch;
            public Vector3 at;
        }

        // The server turns away who asks for about 29 files at once
        private const float DownloadEvery = 0.15f, RetryAfter = 5f, MostLate = 0.5f;
        private const int MostDownloads = 4, MostTries = 3;
        private static readonly Dictionary<string, Sound> sounds = new Dictionary<string, Sound>();
        private static readonly Dictionary<string, List<string>> local = new Dictionary<string, List<string>>();
        private static readonly List<(Sound sound, string file, int tries)> waiting = new List<(Sound, string, int)>();
        private static readonly AudioSource[] sources = new AudioSource[Speakers];
        private static Transform root;
        private static int next, session, downloads;
        private static float downloadAt;

        /// <summary>Only looks which files are there. Each sound loads when it is needed for the first time.</summary>
        public static void Load(Transform parent)
        {
            root = parent;
            AudioSettings.OnAudioConfigurationChanged += Reload;
            string folder = $"{PluginInfo.BaseDirectory}/{Folder}";
            if (!Directory.Exists(folder))
                return;
            foreach (string path in Directory.GetFiles(folder, "*.ogg"))
            {
                string file = Path.GetFileNameWithoutExtension(path);
                int at = file.LastIndexOf('_');
                string name = at > 0 && int.TryParse(file.Substring(at + 1), out int _) ? file.Substring(0, at) : file;
                if (!local.TryGetValue(name, out List<string> all))
                    local[name] = all = new List<string>();
                all.Add(file);
            }
        }

        /// <summary>For every frame: starts the next download.</summary>
        public static void Update()
        {
            if (waiting.Count == 0 || downloads >= MostDownloads || Time.unscaledTime < downloadAt)
                return;
            downloadAt = Time.unscaledTime + DownloadEvery;
            (Sound sound, string file, int tries) = waiting[0];
            waiting.RemoveAt(0);
            downloads++;
            Fetch(sound, file, tries);
        }

        /// <summary>Starts to load it the first time. Null when there is no such sound.</summary>
        private static Sound Find(string name)
        {
            if (sounds.TryGetValue(name, out Sound sound))
                return sound.clips.Count + sound.coming > 0 ? sound : null;
            bool listed = files.TryGetValue(name, out int count), here = local.TryGetValue(name, out List<string> own);
            if (root == null || !listed && !here)
                return null;
            sounds[name] = sound = new Sound();
            if (here)
            {
                sound.coming = own.Count;
                foreach (string file in own)
                    Fetch(sound, file, 0);
            }
            // A name with any file in the folder only uses those, so replaced sounds never get the server's variants mixed in.
            // Number 1 is downloaded last, so without it the game was closed halfway and the rest is still missing
            if (!listed || here && (count < 2 || own.Contains(name) || own.Contains(name + "_1")))
                return sound;
            // The first to come goes before everything else that waits, so it sounds soon
            bool first = true;
            for (int i = Math.Max(1, count); i > 0; i--)
            {
                string file = count == 0 ? name : $"{name}_{i}";
                if (here && own.Contains(file))
                    continue;
                waiting.Insert(first ? 0 : waiting.Count, (sound, file, 1));
                sound.coming++;
                first = false;
            }
            return sound;
        }

        /// <summary>No tries for a file that is already there.</summary>
        private static void Fetch(Sound sound, string file, int tries)
        {
            string path = $"{Folder}/{file}.ogg";
            int mine = session;
            MenuAssets.LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/{path}", path, clip =>
            {
                MenuAssets.audioFilePool.Remove(path);
                if (mine != session)
                {
                    if (clip != null)
                        Object.Destroy(clip);
                    return;
                }
                if (tries > 0)
                    downloads--;
                if (clip == null && tries > 0 && tries < MostTries)
                {
                    waiting.Add((sound, file, tries + 1));
                    downloadAt = Time.unscaledTime + RetryAfter;
                    return;
                }
                sound.coming--;
                if (clip == null)
                    return;
                sound.clips.Add(clip);
                if (Time.unscaledTime < sound.until)
                    Play(sound, sound.at, sound.volume, sound.pitch);
                sound.until = 0f;
            });
        }

        public static void Free()
        {
            StopMusic();
            session++;
            AudioSettings.OnAudioConfigurationChanged -= Reload;
            foreach (AudioSource source in sources)
                if (source != null)
                    Object.Destroy(source.gameObject);
            foreach (Sound sound in sounds.Values)
                foreach (AudioClip clip in sound.clips)
                    Object.Destroy(clip);
            sounds.Clear();
            local.Clear();
            waiting.Clear();
            downloads = 0;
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
        internal static AudioClip Clip(string name) => Find(name) is Sound sound && sound.clips.Count > 0 ? sound.clips[0] : null;

        /// <summary>Pitch 0 is a bit of chance around the normal one.</summary>
        public static void Play(string name, Vector3 at, float volume = 1f, float pitch = 0f)
        {
            if (root == null)
                return;
            Sound sound = Find(name);
            if (sound == null && others.TryGetValue(name, out (string name, float pitch) other))
            {
                sound = Find(other.name);
                pitch = other.pitch;
            }
            if (sound == null && name.StartsWith("mob_"))
                sound = name.EndsWith("_hurt") ? Find("mob_hurt") : name.EndsWith("_die") ? Find("mob_die") : null;
            if (sound == null)
                return;
            if (sound.clips.Count > 0)
            {
                Play(sound, at, volume, pitch);
                return;
            }
            sound.until = Time.unscaledTime + MostLate;
            (sound.at, sound.volume, sound.pitch) = (at, volume, pitch);
        }

        private static void Play(Sound sound, Vector3 at, float volume, float pitch)
        {
            List<AudioClip> variants = sound.clips;
            int pick = sound.last = (sound.last + Random.Range(1, variants.Count)) % variants.Count;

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
