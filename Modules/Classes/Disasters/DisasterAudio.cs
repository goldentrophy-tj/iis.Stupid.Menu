/*
 * ii's Stupid Menu  Modules/Classes/Disasters/DisasterAudio.cs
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

using iiMenu.Modules.Classes.Toys;
using iiMenu.Libraries.Core;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes.Disasters
{
    /// <summary>A sound that loops for as long as a disaster needs it. Set the volume every frame, it fades there by itself.</summary>
    public sealed class DisasterLoop
    {
        internal readonly string name;
        internal AudioSource source;
        internal AudioLowPassFilter filter;
        internal bool ended;
        /// <summary>From 0 to 1, before the volume setting.</summary>
        public float volume, pitch = 1f;
        /// <summary>How much walls and a roof muffle it, from 0 to 1.</summary>
        public float muffle = 0.7f;
        /// <summary>Leave it empty for a sound that is all around you.</summary>
        public Vector3? place;
        /// <summary>It is at full volume up to near, and gone at far.</summary>
        public float near = 6f, far = 160f;

        internal DisasterLoop(string name) => this.name = name;
        public void End() => ended = true;
    }

    /// <summary>The speakers of the disasters. All recordings are in Audio/Mods/Disasters, and CREDITS.txt there says where each one is from.</summary>
    public static class DisasterAudio
    {
        private const float SoundSpeed = 343f;

        private sealed class Waiting
        {
            public string name;
            public Vector3 place;
            public float at, volume, pitch, near, far;
        }

        public static float Volume = 0.7f;

        private static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        private static readonly List<DisasterLoop> loops = new List<DisasterLoop>();
        private static readonly List<Waiting> waiting = new List<Waiting>();
        private static readonly AudioSource[] shots = new AudioSource[14];
        private static readonly AudioLowPassFilter[] filters = new AudioLowPassFilter[14];
        private static Transform root;
        private static int next;

        /// <summary>Loads sounds ahead of time, so the first one is not silent.</summary>
        public static void Warm(params string[] names)
        {
            foreach (string name in names)
                Clip(name);
        }

        private static AudioClip Clip(string name)
        {
            if (clips.TryGetValue(name, out AudioClip clip))
                return clip;
            clips[name] = null;
            string file = $"Audio/Mods/Disasters/{name}.ogg";
            Libraries.Core.Assets.LoadServerSound(file, loaded =>
            {
                // Too late, or it was asked for twice
                if (root == null || clips.TryGetValue(name, out AudioClip there) && there != null && there != loaded)
                    Object.Destroy(loaded);
                else
                    clips[name] = loaded;
            });
            return null;
        }

        /// <summary>Starts silent. Call End on it when the disaster ends.</summary>
        public static DisasterLoop Loop(string name)
        {
            DisasterLoop loop = new DisasterLoop(name);
            loops.Add(loop);
            Clip(name);
            return loop;
        }

        /// <summary>One sound at a place. With late it arrives as late as real sound would.</summary>
        public static void Play(string name, Vector3 place, float volume = 1f, float pitch = 0f, float near = 8f, float far = 200f, bool late = false)
        {
            if (root == null || !ToyPlayer.Ready || waiting.Count > 40)
                return;
            Clip(name);
            waiting.Add(new Waiting
            {
                name = name, place = place, volume = volume, near = near, far = far, pitch = pitch > 0f ? pitch : Random.Range(0.94f, 1.06f),
                at = Time.time + (late ? Mathf.Min(Vector3.Distance(place, ToyPlayer.Head) / SoundSpeed, 8f) : 0f)
            });
        }

        internal static void Build(Transform parent)
        {
            root = new GameObject("Sounds").transform;
            root.SetParent(parent, false);
            for (int i = 0; i < shots.Length; i++)
                (shots[i], filters[i]) = Speaker("Shot", false);
        }

        private static (AudioSource, AudioLowPassFilter) Speaker(string name, bool loop)
        {
            GameObject holder = new GameObject(name);
            holder.transform.SetParent(root, false);
            AudioSource source = holder.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.dopplerLevel = 0f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 10000f;
            source.maxDistance = 20000f;
            source.priority = loop ? 20 : 60;
            AudioLowPassFilter filter = holder.AddComponent<AudioLowPassFilter>();
            filter.cutoffFrequency = 22000f;
            return (source, filter);
        }

        // Distance takes the high notes first. The curve is worked out here, so that near and far are what the disaster asked for
        private static float Reach(Vector3 place, float near, float far, out float dull)
        {
            float distance = Vector3.Distance(place, ToyPlayer.Head);
            float along = Mathf.InverseLerp(near, far, distance);
            dull = along;
            return (1f - along) * (1f - along) * (near + 12f) / (Mathf.Max(near, distance) + 12f) + (1f - along) * (1f - along) * 0.25f * along;
        }

        private static float Cutoff(float dull, float muffled) => Mathf.Lerp(20000f, 900f, Mathf.Pow(Mathf.Clamp01(dull), 0.5f)) * Mathf.Lerp(1f, 0.14f, muffled);

        internal static void Update(float delta)
        {
            if (root == null || !ToyPlayer.Ready)
                return;
            float inside = 1f - Mathf.Clamp01(DisasterPlayer.Open * 0.7f + DisasterPlayer.Exposed * 0.3f);

            for (int i = loops.Count - 1; i >= 0; i--)
            {
                DisasterLoop loop = loops[i];
                if (loop.source == null)
                {
                    AudioClip clip = loop.ended ? null : Clip(loop.name);
                    if (loop.ended)
                        loops.RemoveAt(i);
                    if (clip == null)
                        continue;
                    (loop.source, loop.filter) = Speaker(loop.name, true);
                    loop.source.clip = clip;
                    loop.source.volume = 0f;
                    loop.source.time = Random.Range(0f, clip.length * 0.9f);
                    loop.source.Play();
                }
                float goal = loop.ended ? 0f : Mathf.Clamp01(loop.volume), dull = 0f;
                if (loop.place.HasValue)
                {
                    goal *= Reach(loop.place.Value, loop.near, loop.far, out dull);
                    loop.source.transform.position = loop.place.Value;
                    // Right next to it the sound is all around you
                    loop.source.spatialBlend = Mathf.InverseLerp(0f, loop.near * 1.5f, Vector3.Distance(loop.place.Value, ToyPlayer.Head)) * 0.95f;
                }
                else
                    loop.source.spatialBlend = 0f;
                float muffled = inside * loop.muffle;
                loop.source.volume = Mathf.MoveTowards(loop.source.volume, goal * (1f - muffled * 0.55f) * Volume, delta * 1.2f);
                loop.source.pitch = loop.pitch;
                loop.filter.cutoffFrequency = Mathf.Lerp(loop.filter.cutoffFrequency, Cutoff(dull * 0.6f, muffled), 1f - Mathf.Exp(-delta * 5f));
                if (!loop.ended || loop.source.volume > 0.001f)
                    continue;
                Object.Destroy(loop.source.gameObject);
                loops.RemoveAt(i);
            }

            for (int i = waiting.Count - 1; i >= 0; i--)
            {
                Waiting one = waiting[i];
                if (Time.time < one.at)
                    continue;
                AudioClip clip = Clip(one.name);
                // Better silent than out of time with what is on screen
                if (clip == null && Time.time < one.at + 0.3f)
                    continue;
                waiting.RemoveAt(i);
                if (clip == null)
                    continue;
                int slot = next++ % shots.Length;
                for (int j = 1; j < shots.Length && shots[slot].isPlaying; j++)
                    slot = next++ % shots.Length;
                AudioSource source = shots[slot];
                float loud = one.volume * Reach(one.place, one.near, one.far, out float dull);
                source.transform.position = one.place;
                source.spatialBlend = 0.9f;
                source.pitch = one.pitch;
                source.clip = clip;
                source.volume = loud * (1f - inside * 0.35f) * Volume;
                filters[slot].cutoffFrequency = Cutoff(dull * 0.7f, inside * 0.6f);
                source.Play();
            }
        }

        internal static void Free()
        {
            foreach (AudioClip clip in clips.Values)
                if (clip != null)
                    Object.Destroy(clip);
            clips.Clear();
            loops.Clear();
            waiting.Clear();
            root = null;
        }
    }
}
