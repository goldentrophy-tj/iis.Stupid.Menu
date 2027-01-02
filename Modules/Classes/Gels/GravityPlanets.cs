/*
 * ii's Stupid Menu  Modules/Classes/Gels/GravityPlanets.cs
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

using GorillaLocomotion;
using GorillaTag.Gravity;
using iiMenu.Core;
using System.Collections.Generic;
using UnityEngine;

namespace iiMenu.Modules.Classes
{
    /// <summary>
    /// Small planets that pull you to their middle. Each one has the game's own PlanetZone, the same thing that turns you on the planets of the space map.
    /// The game turns your whole play space around your body, or around a hand that touches something, so your hands stay where they hold on.
    /// </summary>
    public static class GravityPlanets
    {
        private const string Mod = "Gravity Planets";
        public const int Most = 8;
        // Above every zone of the maps, so a planet also works in the space map
        private const int Strongest = 1000;
        private const float Gap = 2.5f, FarthestAim = 40f, SkyPlace = 12f, Room = 0.5f, Standing = 1f;

        public static readonly string[] LookNames = { "Grass", "Moon", "Sand", "Ice", "Lava", "Random" };
        public static float Size = 3.5f;
        public static int Style = LookNames.Length - 1;
        private static float turnSpeed = 3f;

        private sealed class Planet
        {
            public int owner;
            public byte style;
            public Vector3 at;
            public float radius;
            public SphereCollider ground;
            public PlanetZone zone;
        }

        private static readonly List<Planet> planets = new List<Planet>();
        private static readonly List<Vector4> shapes = new List<Vector4>();
        private static readonly byte[] one = new byte[GelPhysics.PlanetSize];
        private static bool on, held;
        private static Planet current;
        private static BasicGravityZone upright;

        private static bool Acts => on && !GelNet.Blocked;

        /// <summary>How fast a planet turns you upright, in radians for every second.</summary>
        public static void SetTurnSpeed(int value)
        {
            turnSpeed = value;
            foreach (Planet planet in planets)
                planet.zone.m_rotationSpeed = value;
            if (upright != null)
                upright.m_rotationSpeed = value;
        }

        #region On and off

        public static void Enable()
        {
            on = true;
            GelNet.Use(Mod);
        }

        public static void Disable()
        {
            on = false;
            Leave();
            if (upright != null)
                Object.DestroyImmediate(upright.gameObject);
            upright = null;
            Clear();
            FixedUpdate();
            GelNet.Drop(Mod);
        }

        public static void Clear()
        {
            if (RemoveAll(0))
                GelNet.SendPlanets();
        }

        public static void Free()
        {
            for (int i = planets.Count - 1; i >= 0; i--)
                Remove(i);
        }

        #endregion

        #region Placing

        /// <summary>The mod itself, so the gun knows whose it is.</summary>
        public static void Aim() =>
            GunLibrary.Aim(gun =>
            {
                bool press = GunLibrary.GetGunInput(true);
                if (press && !held && ToyPlayer.Ready)
                    Place(gun.Ray, gun.NewPointer.transform.position);
                held = press;
            }, new GunLibrary.GunSettings { onIdle = () => held = false, layerMask = ToyPlayer.MapMask });

        private static void Place(RaycastHit hit, Vector3 pointer)
        {
            for (int i = 0; i < planets.Count && hit.collider != null; i++)
                if (planets[i].ground == hit.collider && planets[i].owner == 0)
                {
                    Pop(planets[i]);
                    Remove(i);
                    GelNet.SendPlanets();
                    return;
                }

            float radius = Mathf.Clamp(Size, GelPhysics.LeastPlanet, GelPhysics.MostPlanet);
            bool near = hit.collider != null && hit.distance < FarthestAim;
            Vector3 head = ToyPlayer.Head, at = near ? hit.point + hit.normal * (radius + Gap) : head + (pointer - head).normalized * (radius + SkyPlace);
            // The same place as in the packet, so it looks the same for everyone
            GelPhysics.PutPoint(one, 0, at);
            at = GelPhysics.GetPoint(one, 0);
            int mine = 0, oldest = -1;
            for (int i = planets.Count - 1; i >= 0; i--)
                if (planets[i].owner == 0)
                {
                    mine++;
                    oldest = i;
                }
            if (mine >= Most)
                Remove(oldest);
            Pop(Add(0, at, radius, (byte)(Style < LookNames.Length - 1 ? Style : Random.Range(0, LookNames.Length - 1))));
            GelNet.SendPlanets();
        }

        private static void Pop(Planet planet)
        {
            ToyWorld.Play("thud", planet.at, 0.7f, 0.7f, null);
            for (int i = 0; i < 20; i++)
            {
                Vector3 way = Random.onUnitSphere;
                ToyWorld.Puff(planet.at + way * planet.radius, way * 2f, new Color(0.85f, 0.85f, 0.9f, 0.5f), 0.7f, 0.9f);
            }
        }

        private static Planet Add(int owner, Vector3 at, float radius, byte style)
        {
            GameObject made = Model(at, radius, style);
            Planet planet = new Planet { owner = owner, at = at, radius = radius, style = style, ground = made.AddComponent<SphereCollider>() };
            planet.ground.radius = radius;
            planet.ground.enabled = false;
            made.AddComponent<GorillaSurfaceOverride>().overrideIndex = style == 0 ? 7 : 1;

            GameObject pull = new GameObject("Pull");
            pull.SetActive(false);
            pull.transform.SetParent(made.transform, false);
            planet.zone = pull.AddComponent<PlanetZone>();
            Prepare(planet.zone, GelPhysics.Pull(radius));
            pull.SetActive(true);
            planets.Add(planet);
            shapes.Add(new Vector4(at.x, at.y, at.z, radius));
            return planet;
        }

        private static void Prepare(BasicGravityZone zone, float strength)
        {
            zone.gravityStrength = MonkeGravityManager.DefaultGravityInfo.gravityStrength * strength;
            zone.m_authorityLevel = Strongest;
            zone.m_useRotationSpeedOverride = true;
            zone.m_rotationSpeedOverride = turnSpeed;
        }

        private static void Remove(int index)
        {
            Planet planet = planets[index];
            if (current == planet)
                Leave();
            planets.RemoveAt(index);
            shapes.RemoveAt(index);
            if (planet.ground != null)
                Object.DestroyImmediate(planet.ground.gameObject);
        }

        private static bool RemoveAll(int owner)
        {
            bool removed = false;
            for (int i = planets.Count - 1; i >= 0; i--)
                if (planets[i].owner == owner)
                {
                    Remove(i);
                    removed = true;
                }
            return removed;
        }

        #endregion

        #region Pulling

        public static void FixedUpdate()
        {
            if (!Acts || GTPlayerTransform.Instance == null)
            {
                Leave();
                foreach (Planet planet in planets)
                    planet.ground.enabled = false;
                return;
            }

            Vector3 body = GTPlayerTransform.Instance.GetWorldPoint();
            foreach (Planet planet in planets)
                // One that appears around you only gets solid after you are out of it
                if (!planet.ground.enabled && (planet.at - body).magnitude > planet.radius + Room * ToyPlayer.Scale)
                    planet.ground.enabled = true;

            int closest = GelPhysics.Closest(shapes, body, current == null ? -1 : planets.IndexOf(current));
            Planet next = closest < 0 || !planets[closest].ground.enabled || !planets[closest].zone.isActiveAndEnabled ? null : planets[closest];
            if (next != current)
            {
                Planet last = current;
                if (next == null)
                    Leave();
                else
                {
                    current = next;
                    current.zone.AddTarget(GTPlayerTransform.Instance);
                    if (last != null)
                        last.zone.RemoveTarget(GTPlayerTransform.Instance);
                    StopTurning();
                }
            }
            if (upright != null && upright.gameObject.activeSelf && (GTPlayerTransform.Instance.GravityZonesCount > 1 || Vector3.Angle(GTPlayerTransform.Up, Vector3.up) < Standing))
                StopTurning();
        }

        // The game itself turns you back in a fraction of a second, which is hard on the stomach, so a zone with normal gravity does it at your speed
        private static void Leave()
        {
            if (current == null)
                return;
            Planet last = current;
            current = null;
            if (GTPlayerTransform.Instance == null || last.zone == null)
                return;
            last.zone.RemoveTarget(GTPlayerTransform.Instance);
            if (!Acts || GTPlayerTransform.Instance.GravityZonesCount > 0)
                return;
            if (upright == null)
            {
                GameObject made = new GameObject("iiMenu_Upright");
                made.SetActive(false);
                made.transform.SetParent(ToyWorld.Root, false);
                upright = made.AddComponent<BasicGravityZone>();
                Prepare(upright, 1f);
            }
            upright.gameObject.SetActive(true);
            upright.AddTarget(GTPlayerTransform.Instance);
        }

        private static void StopTurning()
        {
            if (upright != null)
                upright.gameObject.SetActive(false);
        }

        #endregion

        #region Packets

        /// <summary>All of mine.</summary>
        public static List<byte> Write()
        {
            List<byte> data = new List<byte>();
            foreach (Planet planet in planets)
            {
                if (planet.owner != 0)
                    continue;
                GelPhysics.PutPoint(one, 0, planet.at);
                one[GelPhysics.PointSize] = (byte)Mathf.RoundToInt(planet.radius * 20f);
                one[GelPhysics.PointSize + 1] = planet.style;
                data.AddRange(one);
            }
            return data;
        }

        /// <summary>The planets someone else has now, or null when they are gone. Only ones that changed are made again.</summary>
        public static void Take(int actor, byte[] packet)
        {
            int count = packet == null ? 0 : (packet.Length - 2) / GelPhysics.PlanetSize;
            for (int i = planets.Count - 1; i >= 0; i--)
                if (planets[i].owner == actor && Find(packet, count, planets[i]) < 0)
                    Remove(i);
            for (int i = 0; i < count; i++)
            {
                int at = 2 + i * GelPhysics.PlanetSize;
                Vector3 point = GelPhysics.GetPoint(packet, at);
                float radius = packet[at + GelPhysics.PointSize] / 20f;
                byte style = packet[at + GelPhysics.PointSize + 1];
                if (radius < GelPhysics.LeastPlanet || radius > GelPhysics.MostPlanet || style >= LookNames.Length - 1)
                    continue;
                bool known = false;
                foreach (Planet planet in planets)
                    known |= planet.owner == actor && planet.at == point;
                if (!known)
                    Add(actor, point, radius, style);
            }
        }

        private static int Find(byte[] packet, int count, Planet planet)
        {
            for (int i = 0; i < count; i++)
                if (GelPhysics.GetPoint(packet, 2 + i * GelPhysics.PlanetSize) == planet.at)
                    return i;
            return -1;
        }

        #endregion

        #region Looks

        private static readonly Color32[][] colors =
        {
            new[] { new Color32(96, 168, 74, 255), new Color32(112, 186, 84, 255), new Color32(82, 148, 66, 255), new Color32(66, 132, 196, 255) },
            new[] { new Color32(168, 168, 172, 255), new Color32(184, 184, 188, 255), new Color32(152, 152, 158, 255), new Color32(118, 118, 126, 255) },
            new[] { new Color32(222, 190, 132, 255), new Color32(232, 204, 148, 255), new Color32(208, 172, 114, 255), new Color32(186, 138, 84, 255) },
            new[] { new Color32(196, 226, 242, 255), new Color32(216, 238, 250, 255), new Color32(172, 210, 234, 255), new Color32(120, 176, 220, 255) },
            new[] { new Color32(70, 60, 62, 255), new Color32(84, 72, 72, 255), new Color32(58, 50, 54, 255), new Color32(255, 124, 34, 255) }
        };

        private static GameObject Model(Vector3 at, float radius, byte style)
        {
            System.Random random = new System.Random(Mathf.RoundToInt(at.x * 7f) ^ Mathf.RoundToInt(at.z * 131f) ^ style);
            float Roll(float low, float high) => low + (float)random.NextDouble() * (high - low);
            Vector3 Way() => new Vector3(Roll(-1f, 1f), Roll(-1f, 1f), Roll(-1f, 1f) + 0.001f).normalized;

            // Lakes, craters, dunes or lava, as round spots that overlap
            (Vector3 way, float size)[] spots = new (Vector3, float)[style == 1 ? 14 : 9];
            for (int i = 0; i < spots.Length; i++)
                spots[i] = (Way(), Roll(0.14f, style == 1 ? 0.3f : 0.42f));
            bool Spot(Vector3 way)
            {
                foreach ((Vector3 middle, float size) in spots)
                {
                    float away = Vector3.Angle(way, middle) * Mathf.Deg2Rad;
                    if (away < size && (style != 4 || away > size - 0.13f))
                        return true;
                }
                return false;
            }

            ToyMesh mesh = new ToyMesh();
            Color32[] paint = colors[style];
            void Face(Vector3 a, Vector3 b, Vector3 c, int deeper)
            {
                if (deeper > 0)
                {
                    Vector3 ab = (a + b).normalized, bc = (b + c).normalized, ca = (c + a).normalized;
                    Face(a, ab, ca, deeper - 1);
                    Face(ab, b, bc, deeper - 1);
                    Face(ca, bc, c, deeper - 1);
                    Face(ab, bc, ca, deeper - 1);
                    return;
                }
                bool spot = Spot((a + b + c).normalized);
                mesh.Tri(a * radius, b * radius, c * radius, spot ? paint[3] : paint[random.Next(3)], spot && style == 4);
            }
            float golden = (1f + Mathf.Sqrt(5f)) * 0.5f;
            Vector3[] p = { new Vector3(-1, golden, 0), new Vector3(1, golden, 0), new Vector3(-1, -golden, 0), new Vector3(1, -golden, 0), new Vector3(0, -1, golden), new Vector3(0, 1, golden), new Vector3(0, -1, -golden), new Vector3(0, 1, -golden), new Vector3(golden, 0, -1), new Vector3(golden, 0, 1), new Vector3(-golden, 0, -1), new Vector3(-golden, 0, 1) };
            int[] faces = { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 };
            for (int i = 0; i < faces.Length; i += 3)
                Face(p[faces[i]].normalized, p[faces[i + 1]].normalized, p[faces[i + 2]].normalized, 3);

            // Small things on the ground that hands go through
            for (int i = 0; i < 16; i++)
            {
                Vector3 way = Way(), foot = way * (radius - 0.03f);
                float tall = Roll(0.25f, 0.55f) * Mathf.Clamp(radius / 3.5f, 0.6f, 1.4f);
                if (Spot(way))
                    continue;
                if (style == 0)
                    mesh.Tube(foot, foot + way * (tall * 0.4f), 0.04f, 0.035f, new Color32(112, 78, 52, 255), 6).Tube(foot + way * (tall * 0.35f), foot + way * tall, tall * 0.34f, 0f, new Color32(52, 122, 62, 255), 7).Tube(foot + way * (tall * 0.7f), foot + way * (tall * 1.3f), tall * 0.25f, 0f, new Color32(64, 138, 70, 255), 7);
                else if (style == 3)
                    mesh.Tube(foot, foot + (way + Way() * 0.3f).normalized * tall, tall * 0.16f, 0f, new Color32(150, 206, 240, 255), 5);
                else
                    mesh.Ball(foot, Vector3.one * (tall * 0.25f), paint[2], 3, 5);
            }
            GameObject made = mesh.Make("iiMenu_Planet", ToyWorld.Root);
            made.transform.position = at;
            return made;
        }

        #endregion
    }
}
