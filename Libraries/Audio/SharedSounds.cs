/*
 * ii's Stupid Menu  Libraries/Audio/SharedSounds.cs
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
using iiMenu.Modules;
using iiMenu.Patches.Voice;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace iiMenu.Libraries.Audio
{
    /// <summary>Sends the sounds of mods through your microphone, for the mods that have their setting for it on.</summary>
    public static class SharedSounds
    {
        public const string Portals = "Network Portal Gun Sounds", Toys = "Network Toy Sounds", Monsters = "Network Monster Sounds", Anime = "Network Anime Sounds", Fortnite = Modules.Classes.Fortnite.Fort.Sounds, Tables = "Network Table Game Sounds",
            Guns = "Network Gun Sounds", TagSounds = "Network Tag Sounds", AngryBirds = "Network Angry Birds Sounds", Jumpscare = "Network Jumpscare Sounds";

        private sealed class Shared
        {
            public AudioSource source;
            public AudioClip clip;
            public string setting;
            public Voices.Clip voice;
        }

        private static readonly List<Shared> all = new List<Shared>();
        private static bool running;

        private static bool Allowed(string setting) => iiMenu.Core.Networking.InRoom && VoiceRecorder.enabled && Manager.GetIndex(setting).enabled;

        /// <summary>Call it after every Play of a sound, or once for one that loops. Without a setting the sound is never sent.</summary>
        public static void Share(AudioSource source, string setting)
        {
            int index = all.FindIndex(one => one.source == source);
            if (index >= 0)
            {
                Stop(all[index]);
                all.RemoveAt(index);
            }
            if (setting == null)
                return;

            Shared shared = new Shared { source = source, setting = setting };
            if (!Follow(shared))
                return;
            all.Add(shared);
            if (running)
                return;
            running = true;
            Coroutines.instance.StartCoroutine(Run());
        }

        public static void Play(AudioClip clip, float volume, string setting)
        {
            Sounds.Play2DAudio(clip, volume);
            Send(clip, volume, setting);
        }

        public static void PlayOneShot(AudioSource source, AudioClip clip, string setting)
        {
            source.PlayOneShot(clip);
            Send(clip, source.volume, setting);
        }

        private static void Send(AudioClip clip, float volume, string setting)
        {
            Voices.Clip voice = Allowed(setting) ? Say(clip, false) : null;
            if (voice != null)
                voice.Volume = volume;
        }

        private static Voices.Clip Say(AudioClip clip, bool loop)
        {
            // Unity can't read the samples of clips that stay compressed in memory
            if (clip.loadType != AudioClipLoadType.DecompressOnLoad && !clip.GetData(new float[clip.channels], 0))
                return null;

            Voices.Clip voice = Voices.Get().AudioClip(clip);
            if (voice == null)
                return null;
            voice.Looping = loop;
            voice.PlaysLocally = true;
            return voice;
        }

        private static IEnumerator Run()
        {
            while (all.Count > 0)
            {
                for (int i = all.Count - 1; i >= 0; i--)
                    if (!Follow(all[i]))
                        all.RemoveAt(i);
                yield return null;
            }
            running = false;
        }

        private static bool Follow(Shared shared)
        {
            AudioSource source = shared.source;
            if (source == null)
            {
                Stop(shared);
                return false;
            }
            if (!source.isPlaying && !source.loop)
                return false;
            if (!source.isPlaying || source.clip == null || !Allowed(shared.setting))
            {
                Stop(shared);
                return source.loop;
            }
            if (source.clip.loadState == AudioDataLoadState.Loading)
                return true;

            if (shared.clip != source.clip || source.loop && shared.voice != null && Voices.Get().GetAudioClip(shared.voice.Id) == null)
            {
                Stop(shared);
                shared.clip = source.clip;
                shared.voice = Say(source.clip, source.loop);
                if (shared.voice != null)
                    shared.voice.CurrentTime = source.time;
            }
            if (shared.voice == null)
                return true;
            shared.voice.Volume = Loudness(source);
            shared.voice.Speed = Mathf.Max(0.05f, source.pitch);
            return true;
        }

        private static void Stop(Shared shared)
        {
            if (shared.voice != null)
                Voices.Instance?.StopAudioClip(shared.voice);
            shared.voice = null;
            shared.clip = null;
        }

        // As loud as you hear it, since it comes out of your mouth for everyone else
        private static float Loudness(AudioSource source)
        {
            float away = Vector3.Distance(source.transform.position, References.HeadCollider.transform.position), near = source.minDistance;
            float left = source.rolloffMode == AudioRolloffMode.Linear ? 1f - Mathf.InverseLerp(near, source.maxDistance, away) : near / Mathf.Max(near, Mathf.Min(away, source.maxDistance));
            return source.volume * Mathf.Lerp(1f, left, source.spatialBlend);
        }
    }
}
