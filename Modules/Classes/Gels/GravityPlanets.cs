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

using iiMenu.Modules.Classes.Toys;
using GorillaLocomotion;
using GorillaTag.Gravity;
using iiMenu.Core;
using System.Collections.Generic;
using UnityEngine;

namespace iiMenu.Modules.Classes.Gels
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

        private static GameObject Model(Vector3 at, float radius, byte style)
        {
            System.Random random = new System.Random(Mathf.RoundToInt(at.x * 7f) ^ Mathf.RoundToInt(at.z * 131f) ^ style);
            GameObject made = ToyModels.Planet(radius, style, random).Make("iiMenu_Planet", ToyWorld.Root);
            made.transform.position = at;
            return made;
        }

        #endregion
    }
}
