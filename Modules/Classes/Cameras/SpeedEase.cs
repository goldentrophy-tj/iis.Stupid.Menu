/*
 * ii's Stupid Menu  Modules/Classes/Camera/SpeedEase.cs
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

using UnityEngine;

namespace iiMenu.Modules.Classes.Cameras
{
    /// <summary>Turns a rough speed into a smooth one and into the degrees to widen a view by.</summary>
    public class SpeedEase
    {
        private const float MaxChange = 40f;

        private float limited, settled;

        public float Speed { get; private set; }
        public float Extra { get; private set; }

        public void Reset() => limited = settled = Speed = Extra = 0f;

        public void Step(float speed, float delta, float strength, float start, float full, float smoothness)
        {
            // The goal climbs at a fixed rate, so a single bad reading or a sudden launch never kicks the view
            limited = Mathf.MoveTowards(limited, speed, MaxChange * delta);

            // Evens out arm swings before the part that reacts faster to speeding up than to slowing down
            settled = Mathf.Lerp(limited, settled, Mathf.Exp(-delta / (smoothness * 0.04f)));

            float time = smoothness * (settled > Speed ? 0.03f : 0.15f);
            Speed = Mathf.Lerp(settled, Speed, Mathf.Exp(-delta / time));
            if (limited == 0f && Speed < 0.01f) Speed = 0f;

            Extra = strength * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, Mathf.Max(full, start + 1f), Speed));
        }
    }

    /// <summary>Ignores an averaged speed while a teleport is still part of the average.</summary>
    public class TeleportFilter
    {
        private const float Jump = 8f;

        private float last, kept;
        private int ignored;

        public void Reset()
        {
            last = kept = 0f;
            ignored = 0;
        }

        public float Filter(float speed, int averagedFrames)
        {
            if (speed - last > Jump) ignored = averagedFrames;
            last = speed;

            if (ignored > 0) ignored--;
            else kept = speed;
            return kept;
        }
    }
}
