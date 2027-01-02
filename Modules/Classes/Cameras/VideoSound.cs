/*
 * ii's Stupid Menu  Modules/Classes/Camera/VideoSound.cs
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
using System.Text;
using UnityEngine;

namespace iiMenu.Modules.Classes.Cameras
{
    /// <summary>Mixes the sounds of an exported video, as heard from where the camera was at each moment.</summary>
    public static class VideoSound
    {
        public const int Rate = 48000;
        private const int Block = 480;
        private const float Near = 1f, Far = 30f;

        public class Source
        {
            public float[] samples;
            public int rate;
            /// <summary>Seconds into the video where the samples start. Can be negative.</summary>
            public double start;
            public float volume = 1f;
            public Func<double, Vector3> place;
        }

        /// <summary>Left and right samples, one after the other. Ears gives the camera at a time of the video.</summary>
        public static float[] Mix(IEnumerable<Source> sources, double length, Func<double, (Vector3 position, Quaternion rotation)> ears)
        {
            int total = (int)Math.Round(length * Rate);
            float[] mix = new float[total * 2];

            foreach (Source source in sources)
            {
                long first = (long)Math.Round(source.start * Rate), count = (long)source.samples.Length * Rate / source.rate;
                int from = (int)Math.Max(0, first), to = (int)Math.Min(total, first + count);
                double step = source.rate / (double)Rate;

                (float left, float right) old = Hear(source, from / (double)Rate, ears);
                for (int block = from; block < to; block += Block)
                {
                    int end = Math.Min(block + Block, to);
                    (float left, float right) now = Hear(source, end / (double)Rate, ears);
                    if (old != (0f, 0f) || now != (0f, 0f))
                    {
                        for (int i = block; i < end; i++)
                        {
                            double at = (i - first) * step;
                            int index = (int)at;
                            float blend = (i - block) / (float)(end - block);
                            float a = source.samples[index], b = index + 1 < source.samples.Length ? source.samples[index + 1] : a;
                            float sample = a + (b - a) * (float)(at - index);
                            mix[i * 2] += sample * Mathf.Lerp(old.left, now.left, blend);
                            mix[i * 2 + 1] += sample * Mathf.Lerp(old.right, now.right, blend);
                        }
                    }
                    old = now;
                }
            }

            for (int i = 0; i < mix.Length; i++)
                mix[i] = Soften(mix[i]);
            return mix;
        }

        // shortcut: one straight falloff for everything, use the curves of the game's speakers if the distances sound wrong
        private static (float left, float right) Hear(Source source, double time, Func<double, (Vector3 position, Quaternion rotation)> ears)
        {
            (Vector3 position, Quaternion rotation) = ears(time);
            Vector3 way = source.place(time) - position;
            float gain = source.volume * (1f - Mathf.InverseLerp(Near, Far, way.magnitude));
            float side = way.sqrMagnitude > 0.0001f ? Vector3.Dot(way.normalized, rotation * Vector3.right) * 0.7f : 0f;
            return (gain * Mathf.Sqrt(1f - side), gain * Mathf.Sqrt(1f + side));
        }

        private static float Soften(float sample)
        {
            float size = Mathf.Abs(sample);
            return size <= 0.8f ? sample : Mathf.Sign(sample) * (0.8f + 0.2f * (float)Math.Tanh((size - 0.8f) / 0.2f));
        }

        public static void SaveWav(string path, float[] samples)
        {
            using BinaryWriter writer = new BinaryWriter(new FileStream(path, FileMode.CreateNew));
            int size = samples.Length * 2;
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36 + size);
            writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)2);
            writer.Write(Rate);
            writer.Write(Rate * 4);
            writer.Write((short)4);
            writer.Write((short)16);
            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write(size);
            foreach (float sample in samples)
                writer.Write((short)Mathf.RoundToInt(sample * short.MaxValue));
        }
    }
}
