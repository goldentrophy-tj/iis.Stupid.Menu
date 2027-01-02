/*
 * ii's Stupid Menu  Modules/Classes/Haptics/HapticBody.cs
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
using System.Globalization;
using System.Text;

namespace iiMenu.Modules.Classes.Haptics
{
    [Flags]
    public enum HapticLimb { None = 0, ArmL = 1, ArmR = 2, HandL = 4, HandR = 8, FootL = 16, FootR = 32, Head = 64, Arms = ArmL | ArmR, Hands = HandL | HandR, Feet = FootL | FootR, All = 127 }

    /// <summary>One effect that fades out. Angles go around the chest in degrees, 0 is the front and 90 is your right. Heights go from 0 at the waist to 1 at the shoulders.</summary>
    public struct HapticPulse
    {
        public const float Whole = 360f;

        public double start;
        public float length, level, angle, turn, from, to, spread, tall;
        public HapticLimb limbs;
        /// <summary>Keeps the same strength until the end instead of fading out.</summary>
        public bool steady;
        internal bool begun;
    }

    /// <summary>Mixes every effect into the strength of each motor of a bHaptics suit, and writes what the bHaptics Player wants to get.</summary>
    public sealed class HapticBody
    {
        public const int Columns = 4, Rows = 5, FrameMilliseconds = 120;

        public static readonly string[] Positions = { "VestFront", "VestBack", "Head", "ForearmL", "ForearmR", "HandL", "HandR", "GloveL", "GloveR", "FootL", "FootR" };
        private static readonly int[] counts = { 20, 20, 6, 6, 6, 3, 3, 6, 6, 3, 3 };
        private static readonly int[] groups = { 0, 0, 3, 1, 1, 2, 2, 2, 2, 4, 4 };
        private static readonly HapticLimb[] limbs = { HapticLimb.None, HapticLimb.None, HapticLimb.Head, HapticLimb.ArmL, HapticLimb.ArmR, HapticLimb.HandL, HapticLimb.HandR, HapticLimb.HandL, HapticLimb.HandR, HapticLimb.FootL, HapticLimb.FootR };

        /// <summary>1 is normal. The parts are vest, arms, hands, head and feet.</summary>
        public float strength = 1f;
        public readonly float[] partStrength = { 1f, 1f, 1f, 1f, 1f };

        public readonly float[][] motors = Array.ConvertAll(counts, count => new float[count]);
        private readonly List<HapticPulse> pulses = new List<HapticPulse>();
        private readonly StringBuilder text = new StringBuilder(4096);
        private readonly Random random = new Random();
        private const int MostPulses = 48;

        public void Play(HapticPulse pulse)
        {
            if (!(pulse.length > 0f) || !(pulse.level > 0f) || float.IsNaN(pulse.angle + pulse.from + pulse.to))
                return;
            if (pulses.Count >= MostPulses)
                pulses.RemoveAt(0);
            pulses.Add(pulse);
        }

        public void Clear()
        {
            pulses.Clear();
            foreach (float[] part in motors)
                Array.Clear(part, 0, part.Length);
        }

        public void Mix(double now)
        {
            foreach (float[] part in motors)
                Array.Clear(part, 0, part.Length);

            for (int i = pulses.Count - 1; i >= 0; i--)
            {
                HapticPulse pulse = pulses[i];
                // Mixing happens 20 times a second, so a short tap would lose half its strength if it began in between
                if (!pulse.begun && now >= pulse.start)
                {
                    pulse.begun = true;
                    pulse.start = now;
                    pulses[i] = pulse;
                }
                float at = (float)((now - pulse.start) / pulse.length);
                if (at >= 1f)
                {
                    pulses.RemoveAt(i);
                    continue;
                }
                if (at < 0f)
                    continue;

                float level = pulse.steady ? pulse.level : pulse.level * (1f - at);
                if (pulse.spread > 0f)
                    Spot(pulse.angle + pulse.turn * at, pulse.from + (pulse.to - pulse.from) * at, pulse.spread, pulse.tall, level);
                Limb(pulse.limbs, level);
            }
        }

        private static void Add(ref float motor, float level)
        {
            level = Math.Min(level, 1f);
            if (level > 0f)
                motor += level * (1f - motor);
        }

        // Full strength up to half the gap between two motors, so a spot between them does not get weaker
        private static float Near(float away, float reach, float gap) => Math.Max(0f, Math.Min(1f, (reach - away) / (reach - gap)));

        public static float AngleBetween(float a, float b)
        {
            float apart = Math.Abs(a - b) % 360f;
            return apart > 180f ? 360f - apart : apart;
        }

        // On both halves of the vest the first column is on your left, as in the pictures of the bHaptics docs
        public static float ColumnAngle(bool back, int column) => back ? 247.5f - column * 45f : -67.5f + column * 45f;

        public void Spot(float angle, float height, float spread, float tall, float level)
        {
            for (int half = 0; half < 2; half++)
                for (int column = 0; column < Columns; column++)
                {
                    float around = spread >= HapticPulse.Whole ? 1f : Near(AngleBetween(angle, ColumnAngle(half == 1, column)), spread, 22.5f);
                    if (around <= 0f)
                        continue;
                    for (int row = 0; row < Rows; row++)
                        Add(ref motors[half][row * Columns + column], level * around * Near(Math.Abs(height - (1f - row / (Rows - 1f))), tall, 0.125f));
                }
        }

        /// <summary>The motors of the head sit in one line over your face, from left to right, so what is behind you ends up on the nearest side.</summary>
        public void Head(float angle, float spread, float level)
        {
            angle %= 360f;
            if (angle > 180f) angle -= 360f;
            if (angle < -180f) angle += 360f;
            angle = Math.Max(-75f, Math.Min(75f, angle));
            for (int i = 0; i < 6; i++)
                Add(ref motors[2][i], level * Near(Math.Abs(angle - (i * 30f - 75f)), spread, 15f));
        }

        public void Limb(HapticLimb which, float level)
        {
            if (which == HapticLimb.None)
                return;
            for (int part = 2; part < motors.Length; part++)
                if ((which & limbs[part]) != 0)
                    for (int i = 0; i < motors[part].Length; i++)
                        Add(ref motors[part][i], level);
        }

        /// <summary>Every motor of the vest gets its own random strength, from the lowest row with the first strength to the highest with the second.</summary>
        public void Noise(float low, float high)
        {
            for (int half = 0; half < 2; half++)
                for (int i = 0; i < motors[half].Length; i++)
                    Add(ref motors[half][i], (float)random.NextDouble() * (high + (low - high) * (i / Columns) / (Rows - 1f)));
        }

        /// <summary>The message for the bHaptics Player, or null when nothing should move.</summary>
        public string Message()
        {
            text.Clear().Append("{\"Register\":[],\"Submit\":[");
            bool any = false;
            for (int part = 0; part < motors.Length; part++)
            {
                float scale = strength * partStrength[groups[part]] * 100f;
                bool open = false;
                for (int i = 0; i < motors[part].Length; i++)
                {
                    int intensity = Math.Min(100, (int)Math.Round(motors[part][i] * scale));
                    if (intensity <= 0)
                        continue;
                    if (!open)
                        text.Append(any ? "," : "").Append("{\"type\":\"frame\",\"key\":\"iiMenu_").Append(Positions[part]).Append("\",\"Frame\":{\"durationMillis\":").Append(FrameMilliseconds).Append(",\"position\":\"").Append(Positions[part]).Append("\",\"pathPoints\":[],\"dotPoints\":[");
                    text.Append(open ? "," : "").Append("{\"index\":").Append(i.ToString(CultureInfo.InvariantCulture)).Append(",\"intensity\":").Append(intensity.ToString(CultureInfo.InvariantCulture)).Append('}');
                    any = open = true;
                }
                if (open)
                    text.Append("]}}");
            }
            return any ? text.Append("]}").ToString() : null;
        }
    }
}
