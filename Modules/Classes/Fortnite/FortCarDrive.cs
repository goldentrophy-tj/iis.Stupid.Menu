/*
 * ii's Stupid Menu  Modules/Classes/Fortnite/FortCarDrive.cs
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

namespace iiMenu.Modules.Classes.Fortnite
{
    /// <summary>Numbers of one kind of car. Speeds are real size km/h and get scaled down when they are used.</summary>
    public sealed class FortCarKind
    {
        public string name, file;
        public float[] gears, push, ramp, steer;
        public float reverse, health, mass, grip = 1.35f;
        public bool boost;
        /// <summary>How big the real model is shown.</summary>
        public float size = 0.6f;
        public float halfWidth, halfLength, wheel, wheelX, frontZ, backZ, bottom;
        /// <summary>The two boxes that collide.</summary>
        public Vector3 floor, floorSize, roof, roofSize;
        /// <summary>Where the eyes of everyone in it are, and where the hand goes to get in and out. The first seat drives.</summary>
        public Vector3[] eyes, doors;

        /// <summary>Middle of a wheel while the car stands on flat ground.</summary>
        public Vector3 Hub(int i) => new Vector3(i % 2 == 0 ? -wheelX : wheelX, wheel, i < 2 ? frontZ : backZ);

        public static readonly FortCarKind[] All =
        {
            new FortCarKind
            {
                name = "Pebble", file = "sedan", gears = new[] { 20f, 35f, 50f, 65f }, push = new[] { 1500f, 1200f, 900f, 400f }, ramp = new[] { 1f, 2f, 2f, 3f }, steer = new[] { 1f, 0.8f, 0.6f, 0.4f },
                reverse = 32f, health = 800f, mass = 700f,
                halfWidth = 0.68f, halfLength = 1.36f, wheel = 0.21f, wheelX = 0.52f, frontZ = 0.79f, backZ = -0.79f, bottom = 0.26f,
                floor = new Vector3(0f, 0.41f, -0.07f), floorSize = new Vector3(1.28f, 0.3f, 2.66f), roof = new Vector3(0f, 0.93f, -0.38f), roofSize = new Vector3(0.9f, 0.06f, 0.76f),
                eyes = new[] { new Vector3(-0.23f, 0.68f, 0f), new Vector3(0.23f, 0.68f, 0f), new Vector3(-0.23f, 0.7f, -0.43f), new Vector3(0.23f, 0.7f, -0.43f) },
                doors = new[] { new Vector3(-0.68f, 0.6f, 0.12f), new Vector3(0.68f, 0.6f, 0.12f), new Vector3(-0.68f, 0.6f, -0.4f), new Vector3(0.68f, 0.6f, -0.4f) }
            },
            new FortCarKind
            {
                name = "Comet", file = "sports", gears = new[] { 15f, 24f, 44f, 60f }, push = new[] { 4000f, 1700f, 1200f, 600f }, ramp = new[] { 0.1f, 0.4f, 0.5f, 0.6f }, steer = new[] { 1f, 1f, 0.75f, 0.65f },
                reverse = 20.8f, health = 650f, mass = 600f, grip = 1.5f, boost = true,
                size = 0.65f, halfWidth = 0.84f, halfLength = 1.66f, wheel = 0.25f, wheelX = 0.69f, frontZ = 0.85f, backZ = -0.85f, bottom = 0.22f,
                floor = new Vector3(0f, 0.38f, -0.07f), floorSize = new Vector3(1.6f, 0.3f, 3.2f), roof = new Vector3(0f, 0.89f, -0.45f), roofSize = new Vector3(0.95f, 0.05f, 0.8f),
                eyes = new[] { new Vector3(-0.25f, 0.69f, -0.12f), new Vector3(0.25f, 0.69f, -0.12f) },
                doors = new[] { new Vector3(-0.74f, 0.55f, 0.05f), new Vector3(0.74f, 0.55f, 0.05f) }
            },
            new FortCarKind
            {
                name = "Mule", file = "pickup", gears = new[] { 20f, 32f, 50f, 60f }, push = new[] { 1500f, 1000f, 700f, 300f }, ramp = new[] { 4f, 6f, 6f, 6f }, steer = new[] { 1f, 0.5f, 0.35f, 0.3f },
                reverse = 32f, health = 1000f, mass = 1100f,
                halfWidth = 0.72f, halfLength = 1.41f, wheel = 0.215f, wheelX = 0.56f, frontZ = 0.79f, backZ = -0.79f, bottom = 0.3f,
                floor = new Vector3(0f, 0.43f, -0.12f), floorSize = new Vector3(1.36f, 0.26f, 2.76f), roof = new Vector3(0f, 1.11f, 0.17f), roofSize = new Vector3(1f, 0.05f, 0.5f),
                eyes = new[] { new Vector3(-0.26f, 0.92f, 0.22f), new Vector3(0.26f, 0.92f, 0.22f), new Vector3(-0.3f, 1.06f, -0.95f), new Vector3(0.3f, 1.06f, -0.95f) },
                doors = new[] { new Vector3(-0.72f, 0.72f, 0.25f), new Vector3(0.72f, 0.72f, 0.25f), new Vector3(-0.72f, 0.75f, -0.95f), new Vector3(0.72f, 0.75f, -0.95f) }
            }
        };
    }

    public struct FortCarInput
    {
        /// <summary>gas is 1 forward and -1 for the brake, which turns into reverse.</summary>
        public float steer, gas;
        public bool drift, boost, horn;
    }

    /// <summary>Keeps a head at its seat while the player walks around for real. Plain math, so it runs without the game.</summary>
    public struct FortSeat
    {
        private const float Side = 0.15f, Up = 0.03f, Down = 0.2f, Back = 0.05f, Jump = 0.25f;
        private Vector3 lean, last;

        public static FortSeat At(Vector3 head) => new FortSeat { last = head };

        /// <summary>head is where it is in the play space, turned is the play space next to the car. Gives the lean away from the seat.</summary>
        public Vector3 Lean(Vector3 head, Quaternion turned, float delta)
        {
            Vector3 step = head - last;
            last = head;
            // That far in one frame is the headset being recentered, not a head moving
            if (step.sqrMagnitude < Jump * Jump)
                lean += turned * step;
            lean = Vector3.MoveTowards(lean, Vector3.zero, Back * delta);
            Vector3 flat = Vector3.ClampMagnitude(new Vector3(lean.x, 0f, lean.z), Side);
            return lean = new Vector3(flat.x, Mathf.Clamp(lean.y, -Down, Up), flat.z);
        }
    }

    /// <summary>The engine, the springs and the tires. Plain math, so it runs without the game.</summary>
    public sealed class FortCarDrive
    {
        public delegate bool Ground(Vector3 from, Vector3 way, float reach, out Vector3 point, out Vector3 normal);

        /// <summary>How far a wheel can go up from where it sits on flat ground.</summary>
        public const float Bump = 0.1f;
        private const float Gravity = 9.81f, Droop = 0.1f, Wide = 34f;
        private const float DriveFuel = 0.25f, BoostFuel = 2f, BoostSpeed = 1.3f, BoostPush = 1000f, BoostSteer = 0.45f;

        public readonly FortCarKind kind;
        public readonly float[] drop = new float[4], spin = new float[4];
        public float fuel = 100f, steer, speed, rpm, slide;
        public int gear, grounded;
        public bool running, boosting, braking;
        private float ramped, shiftedAt = -1f, time;

        public FortCarDrive(FortCarKind kind) => this.kind = kind;

        /// <summary>km/h in the real size to m/s in the small world.</summary>
        public static float Small(float speed) => speed / 3.6f * Fort.World;
        public float Fastest => Small(kind.gears[kind.gears.Length - 1]) * (boosting ? BoostSpeed : 1f);
        public bool Shifting => time - shiftedAt < 0.12f;

        /// <summary>Puts a wheel on the ground below it, or lets it hang when there is none.</summary>
        public bool Rest(int i, Vector3 position, Vector3 right, Vector3 up, Vector3 forward, float delta, Ground ground, out Vector3 point, out Vector3 normal)
        {
            Vector3 hub = kind.Hub(i);
            float top = hub.y * 2f + Bump, highest = -Droop;
            bool rests = false;
            point = normal = Vector3.zero;
            for (int part = -1; part < 2; part++)
            {
                float along = part * 0.9f * kind.wheel, round = kind.wheel - Mathf.Sqrt(kind.wheel * kind.wheel - along * along);
                Vector3 from = position + right * hub.x + up * top + forward * (hub.z + along);
                if (!ground(from, -up, top + Droop, out Vector3 floor, out Vector3 facing) || Vector3.Dot(facing, up) < 0.3f)
                    continue;
                float height = top - Vector3.Distance(from, floor) - round;
                if (height <= highest)
                    continue;
                rests = true;
                highest = height;
                point = floor;
                normal = facing;
            }
            drop[i] = rests ? highest : Mathf.MoveTowards(drop[i], -Droop, delta);
            return rests;
        }

        /// <summary>One physics step. force and torque are what to put on the center of mass.</summary>
        public void Step(FortCarInput input, bool driven, Vector3 position, Vector3 center, Vector3 right, Vector3 up, Vector3 forward, Vector3 velocity, Vector3 turning, float delta, Ground ground, out Vector3 force, out Vector3 torque)
        {
            time += delta;
            force = torque = Vector3.zero;
            speed = Vector3.Dot(velocity, forward);
            float pace = Mathf.Abs(speed), gas = Mathf.Clamp(input.gas, -1f, 1f);
            running = driven && fuel > 0f;
            boosting = running && kind.boost && input.boost;
            if (running)
                fuel = Mathf.Max(0f, fuel - (boosting ? BoostFuel : Mathf.Abs(gas) > 0.05f ? DriveFuel : 0f) * delta);

            Shift(pace);
            float push = Push(gas, pace, driven, delta);
            float turn = Mathf.Clamp(input.steer, -1f, 1f) * Wide * (speed < -0.5f ? 0.8f : input.drift ? Mathf.Max(0.6f, kind.steer[gear]) : kind.steer[gear]) * (boosting ? BoostSteer : 1f);
            steer = Mathf.MoveTowards(steer, driven ? turn : 0f, 140f * delta);

            float weight = kind.mass * Gravity / 4f, stiff = weight / Droop, damp = 1.1f * Mathf.Sqrt(stiff * kind.mass / 4f);
            float angle = steer * Mathf.Deg2Rad;
            Vector3 steered = forward * Mathf.Cos(angle) + right * Mathf.Sin(angle);
            grounded = 0;
            slide = 0f;
            for (int i = 0; i < 4; i++)
            {
                spin[i] = (spin[i] + speed / kind.wheel * Mathf.Rad2Deg * delta) % 360f;
                if (!Rest(i, position, right, up, forward, delta, ground, out Vector3 point, out Vector3 normal))
                    continue;
                grounded++;
                float squeeze = drop[i] + Droop + Mathf.Max(0f, drop[i] - Bump) * 4f;
                Vector3 arm = point - center, sliding = velocity + Vector3.Cross(turning, arm);
                float load = Mathf.Clamp(stiff * squeeze - damp * Vector3.Dot(sliding, up), 0f, weight * 8f);

                Vector3 way = Vector3.ProjectOnPlane(i < 2 ? steered : forward, normal).normalized, side = Vector3.Cross(normal, way);
                float along = Vector3.Dot(sliding, way), across = Vector3.Dot(sliding, side);
                float stop = kind.mass / 4f / delta;
                bool locked = i > 1 && input.drift;
                float brake = weight * (braking ? 0.9f : 0.12f);
                float drive = braking || locked ? Mathf.Clamp(weight * way.y - along * stop * 0.5f, -brake, brake) : push * kind.mass / 4f;
                if (!braking && push == 0f && !locked)
                    drive = Mathf.Clamp(-along * stop * 0.5f, -weight * 0.12f, weight * 0.12f);
                float grip = kind.grip * load * (locked ? 0.6f : 1f);
                Vector2 tire = Vector2.ClampMagnitude(new Vector2(weight * side.y - across * stop * 0.35f, drive), grip);
                slide = Mathf.Max(slide, Mathf.Abs(across));

                Vector3 spring = normal * load, rub = side * tire.x + way * tire.y;
                force += spring + rub;
                torque += Vector3.Cross(arm, spring) + Vector3.Cross(arm - up * (Vector3.Dot(arm, up) * 0.7f), rub);
            }

            if (grounded == 0)
                torque += (Vector3.Cross(up, Vector3.up) * 5f - turning * 1.2f) * (kind.mass * 0.35f);
            else
                torque -= turning * (kind.mass * 0.25f);
        }

        private void Shift(float pace)
        {
            int next = gear;
            if (gear < kind.gears.Length - 1 && pace > Small(kind.gears[gear]) * 0.97f)
                next++;
            else if (gear > 0 && pace < Small(kind.gears[gear - 1]) * 0.85f)
                next--;
            if (next == gear || time - shiftedAt < 0.25f)
                return;
            if (next > gear)
                shiftedAt = time;
            gear = next;
        }

        private float Push(float gas, float pace, bool driven, float delta)
        {
            braking = !driven || !running && pace < 0.6f || gas < -0.05f && speed > 0.4f || gas > 0.05f && speed < -0.4f;
            float low = gear == 0 ? 0f : Small(kind.gears[gear - 1]);
            float turns = running ? Mathf.Clamp01(Mathf.Lerp(0.3f, 1f, Mathf.InverseLerp(low, Small(kind.gears[gear]), pace)) - (Shifting ? 0.2f : 0f)) : 0f;
            if (running && Mathf.Abs(gas) < 0.05f && pace < 1f)
                turns = 0.16f;
            rpm = Mathf.Lerp(rpm, turns, 1f - Mathf.Exp(-9f * delta));

            if (!running || braking || Shifting || Mathf.Abs(gas) < 0.05f && !boosting)
            {
                ramped = Mathf.MoveTowards(ramped, 0.4f, delta);
                return 0f;
            }
            ramped = Mathf.MoveTowards(ramped, 1f, delta / Mathf.Max(0.1f, kind.ramp[gear]));
            if (gas < 0f && !boosting)
                return pace < Small(kind.reverse) ? gas * 1250f / 100f * Fort.World : 0f;
            float strength = kind.push[gear] * Mathf.Lerp(0.5f, 1f, ramped) * (boosting ? 1f : gas);
            if (boosting)
                strength = Mathf.Max(strength * 1.2f, BoostPush);
            // The last bit up to the top speed fades, so it does not stutter there
            return strength / 100f * Fort.World * Mathf.Clamp01((Fastest - pace) / 0.6f);
        }
    }
}
