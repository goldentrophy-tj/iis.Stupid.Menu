/*
 * ii's Stupid Menu  Modules/Classes/VoxelBlocks/VbSounds.cs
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

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes
{
    /// <summary>Every sound of VoxelBlocks, made from noise and tones on another thread.</summary>
    public static class VbSounds
    {
        private const int Rate = 24000, Speakers = 16;
        public static float Volume = 0.6f;
        public static readonly string[] Names = { "dig_soft", "dig_stone", "dig_wood", "break_soft", "break_stone", "break_wood", "place", "door", "pickup", "eat", "hurt", "splash", "fuse", "boom", "craft", "swing", "mob_hurt", "mob_die", "boss_roar" };

        private static Task<Dictionary<string, float[]>> making;
        private static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        private static readonly AudioSource[] sources = new AudioSource[Speakers];
        private static Transform root;
        private static int next;

        public static void Load(Transform parent)
        {
            root = parent;
            making ??= Task.Run(() =>
            {
                Dictionary<string, float[]> made = new Dictionary<string, float[]>();
                foreach (string name in Names)
                    made[name] = Make(name);
                return made;
            });
        }

        public static void Free()
        {
            foreach (AudioClip clip in clips.Values)
                Object.Destroy(clip);
            clips.Clear();
            Array.Clear(sources, 0, Speakers);
            making = null;
            root = null;
        }

        public static void Play(string name, Vector3 at, float volume = 1f)
        {
            if (root == null || !making.IsCompleted)
                return;
            if (!clips.TryGetValue(name, out AudioClip clip))
            {
                if (!making.Result.TryGetValue(name, out float[] samples))
                    return;
                clip = AudioClip.Create("iiMenu_Vb_" + name, samples.Length, 1, Rate, false);
                clip.SetData(samples, 0);
                clips[name] = clip;
            }
            int index = next++ % Speakers;
            for (int i = 1; i < Speakers && sources[index] != null && sources[index].isPlaying; i++)
                index = next++ % Speakers;
            AudioSource source = sources[index];
            if (source == null)
                sources[index] = source = ToyWorld.Speaker("VoxelBlocks Speaker", root);
            source.transform.position = at;
            source.pitch = Random.Range(0.92f, 1.08f);
            source.clip = clip;
            source.volume = Mathf.Clamp01(volume) * Volume;
            source.Play();
        }

        /// <summary>The kind of sound a block makes: soft, stone or wood.</summary>
        public static string Kind(VbBlock block)
        {
            if (block == null || block.tool == VbTool.Spade || block.tool == VbTool.Blade || block.id == VbData.Bedroll)
                return "soft";
            return block.tool == VbTool.Pick || block.id == VbData.Glass ? "stone" : "wood";
        }

        #region Making them
        private sealed class Track
        {
            public readonly float[] samples;
            private readonly System.Random random;

            public Track(float seconds, int seed)
            {
                samples = new float[(int)(seconds * Rate)];
                random = new System.Random(seed);
            }

            private float White => (float)random.NextDouble() * 2f - 1f;

            /// <summary>A burst of noise between two pitches that fades out.</summary>
            public Track Noise(float at, float length, float low, float high, float loud, float attack = 0.002f)
            {
                float smooth = 0f, smoother = 0f, slow = 0f, up = Mathf.Min(1f, high * 6.28f / Rate), down = low * 6.28f / Rate;
                int start = (int)(at * Rate), count = Mathf.Min((int)(length * Rate), samples.Length - start);
                for (int i = 0; i < count; i++)
                {
                    smooth += (White - smooth) * up;
                    smoother += (smooth - smoother) * up;
                    slow += (smoother - slow) * down;
                    samples[start + i] += (smoother - slow) * loud * Fade(i / (float)Rate, length, attack);
                }
                return this;
            }

            /// <summary>A tone that slides. Rough adds a growl.</summary>
            public Track Tone(float at, float length, float from, float to, float loud, float rough = 0f, float attack = 0.003f)
            {
                float phase = 0f;
                int start = (int)(at * Rate), count = Mathf.Min((int)(length * Rate), samples.Length - start);
                for (int i = 0; i < count; i++)
                {
                    float part = i / (float)count, pitch = from * Mathf.Pow(to / from, part);
                    phase += pitch / Rate;
                    float wave = Mathf.Sin(phase * 6.2832f) + rough * (Mathf.Sin(phase * 12.566f + Mathf.Sin(phase * 1.7f) * 3f) * 0.6f + (phase % 1f - 0.5f));
                    samples[start + i] += wave * loud * Fade(i / (float)Rate, length, attack);
                }
                return this;
            }

            private static float Fade(float time, float length, float attack)
            {
                float left = 1f - time / length;
                return Mathf.Clamp01(time / attack) * left * left * left;
            }

            public float[] Done(float peak = 0.85f)
            {
                float most = 0.0001f;
                foreach (float sample in samples)
                    most = Mathf.Max(most, Mathf.Abs(sample));
                for (int i = 0; i < samples.Length; i++)
                    samples[i] *= peak / most;
                return samples;
            }
        }

        private static float[] Make(string name)
        {
            Track track;
            switch (name)
            {
                case "dig_soft":
                    return new Track(0.14f, 1).Noise(0f, 0.13f, 120f, 1400f, 1f).Noise(0.03f, 0.08f, 600f, 3000f, 0.3f).Done(0.5f);
                case "dig_stone":
                    return new Track(0.13f, 2).Noise(0f, 0.05f, 1200f, 6000f, 0.8f).Tone(0f, 0.06f, 1500f, 900f, 0.25f).Tone(0f, 0.1f, 420f, 260f, 0.3f).Done(0.5f);
                case "dig_wood":
                    return new Track(0.15f, 3).Tone(0f, 0.11f, 330f, 210f, 0.6f).Noise(0f, 0.05f, 400f, 2600f, 0.9f).Done(0.5f);
                case "break_soft":
                    track = new Track(0.38f, 4).Noise(0f, 0.24f, 80f, 1100f, 1f);
                    for (int i = 0; i < 7; i++)
                        track.Noise(0.04f + i * 0.035f, 0.06f, 500f, 2600f, 0.35f);
                    return track.Done(0.75f);
                case "break_stone":
                    track = new Track(0.5f, 5).Noise(0f, 0.1f, 500f, 5000f, 1f).Tone(0f, 0.16f, 240f, 90f, 0.6f);
                    for (int i = 0; i < 8; i++)
                        track.Noise(0.05f + i * 0.04f, 0.05f, 1500f, 6500f, 0.5f - i * 0.04f).Tone(0.05f + i * 0.04f, 0.04f, 1300f + i % 3 * 330f, 800f, 0.14f);
                    return track.Done(0.75f);
                case "break_wood":
                    track = new Track(0.42f, 6).Tone(0f, 0.18f, 260f, 120f, 0.7f);
                    for (int i = 0; i < 5; i++)
                        track.Noise(i * i * 0.014f, 0.05f, 500f, 4200f, 0.9f - i * 0.12f).Tone(i * i * 0.014f, 0.06f, 520f - i * 50f, 300f, 0.3f);
                    return track.Done(0.75f);
                case "place":
                    return new Track(0.2f, 7).Tone(0f, 0.14f, 210f, 105f, 0.9f).Noise(0f, 0.06f, 200f, 2000f, 0.7f).Done(0.65f);
                case "door":
                    track = new Track(0.55f, 8);
                    for (int i = 0; i < 9; i++)
                        track.Tone(i * 0.03f, 0.045f, 340f + i * 16f, 300f + i * 18f, 0.2f, 0.8f);
                    return track.Tone(0.32f, 0.2f, 150f, 80f, 0.9f).Noise(0.32f, 0.07f, 200f, 2200f, 0.8f).Done(0.6f);
                case "pickup":
                    return new Track(0.2f, 9).Tone(0f, 0.09f, 520f, 700f, 0.5f).Tone(0.05f, 0.13f, 780f, 1040f, 0.5f).Done(0.4f);
                case "eat":
                    track = new Track(0.62f, 10);
                    for (int i = 0; i < 3; i++)
                        track.Noise(i * 0.19f, 0.1f, 500f, 3200f, 0.9f, 0.01f).Noise(0.05f + i * 0.19f, 0.1f, 150f, 900f, 0.8f, 0.01f);
                    return track.Done(0.6f);
                case "hurt":
                    return new Track(0.32f, 11).Tone(0f, 0.28f, 300f, 130f, 0.8f, 0.5f).Noise(0f, 0.06f, 150f, 1500f, 1f).Done(0.7f);
                case "splash":
                    track = new Track(0.75f, 12).Noise(0f, 0.5f, 300f, 2600f, 0.9f, 0.015f);
                    for (int i = 0; i < 9; i++)
                        track.Tone(0.12f + i * 0.055f, 0.05f, 500f + i * 71 % 260, 1000f + i * 113 % 400, 0.13f);
                    return track.Done(0.65f);
                case "fuse":
                    track = new Track(1.6f, 13);
                    for (int i = 0; i < 50; i++)
                        track.Noise(i * 0.03f, 0.06f, 2200f, 9000f, 0.4f + i % 7 * 0.08f);
                    return track.Done(0.4f);
                case "boom":
                    return new Track(1.9f, 14).Noise(0f, 1.8f, 25f, 420f, 2.2f).Noise(0f, 0.35f, 200f, 4000f, 0.9f).Tone(0f, 0.9f, 95f, 28f, 1.1f).Noise(0.25f, 1.5f, 60f, 900f, 0.5f, 0.1f).Done(0.95f);
                case "craft":
                    return new Track(0.5f, 15).Tone(0f, 0.08f, 300f, 190f, 0.8f).Noise(0f, 0.04f, 400f, 3000f, 0.8f).Tone(0.13f, 0.08f, 330f, 210f, 0.8f).Noise(0.13f, 0.04f, 400f, 3000f, 0.8f).Tone(0.26f, 0.22f, 660f, 655f, 0.5f).Tone(0.26f, 0.2f, 990f, 985f, 0.25f).Done(0.55f);
                case "swing":
                    return new Track(0.24f, 16).Noise(0f, 0.23f, 500f, 2400f, 1f, 0.07f).Done(0.35f);
                case "mob_hurt":
                    return new Track(0.3f, 17).Tone(0f, 0.27f, 460f, 250f, 0.6f, 0.9f, 0.01f).Noise(0f, 0.08f, 300f, 2000f, 0.6f).Done(0.65f);
                case "mob_die":
                    return new Track(0.85f, 18).Tone(0f, 0.75f, 380f, 85f, 0.7f, 1f, 0.02f).Noise(0.3f, 0.5f, 100f, 900f, 0.8f, 0.05f).Done(0.7f);
                default:
                    return new Track(2.3f, 19).Tone(0f, 2.2f, 120f, 46f, 0.9f, 1.4f, 0.25f).Tone(0.05f, 2f, 171f, 62f, 0.5f, 1.2f, 0.3f).Noise(0f, 2.2f, 80f, 1300f, 1.2f, 0.3f).Done(0.95f);
            }
        }
        #endregion
    }
}
