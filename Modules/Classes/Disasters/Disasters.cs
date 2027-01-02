/*
 * ii's Stupid Menu  Modules/Classes/Disasters/Disasters.cs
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
using iiMenu.Libraries.Interface;
using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes.Disasters
{
    /// <summary>Starts, runs and stops the natural disasters. Everything they need exists only while there is one.</summary>
    public static class Disasters
    {
        private const string User = "Disasters";
        private const int Most = 4;
        private const float Endless = 36000f;

        /// <summary>In the order of DisasterKind.</summary>
        public static readonly string[] Names = { "Tornado", "Thunderstorm", "Earthquake", "Tsunami", "Volcano", "Meteor Shower", "Blizzard", "Sandstorm" };
        // How far in front of you each one starts
        private static readonly float[] ahead = { 32f, 0f, 0f, 0f, 45f, 0f, 0f, 0f };

        public static float Size = 1f, Strength = 1f;
        /// <summary>0 for one that only stops when you stop it.</summary>
        public static int Seconds = 90;
        public static int Chosen;

        public static readonly List<Disaster> Active = new List<Disaster>();
        private static readonly List<Disaster> waiting = new List<Disaster>();
        private static World world;
        private static float gunAt, sharedAt;

        internal static bool Running => world != null;

        private static Disaster New(DisasterKind kind)
        {
            switch (kind)
            {
                case DisasterKind.Tornado: return new Tornado();
                case DisasterKind.Thunderstorm: return new Thunderstorm();
                case DisasterKind.Earthquake: return new Earthquake();
                case DisasterKind.Tsunami: return new Tsunami();
                case DisasterKind.Volcano: return new Volcano();
                case DisasterKind.Meteors: return new Meteors();
                case DisasterKind.Blizzard: return new Blizzard();
                case DisasterKind.Sandstorm: return new Sandstorm();
                default: return null;
            }
        }

        public static void Start(DisasterKind kind)
        {
            if (!ToyPlayer.Ready)
                return;
            Vector3 head = ToyPlayer.Head, place = head + Flat() * ahead[(int)kind];
            // Stays under your roof in a room, but goes up a hill that is in the way
            Start(kind, Disaster.Ground(place, Physics.Linecast(head, place, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) ? 12f : 0.5f));
        }

        public static void Start(DisasterKind kind, Vector3 place)
        {
            if (!ToyPlayer.Ready)
                return;
            // You see the wave come
            Vector3 way = kind == DisasterKind.Tsunami ? -Flat() : Flat();
            Disaster made = Add(kind, 0, (uint)Random.Range(1, int.MaxValue), place, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, Size, Strength, Seconds == 0 ? Endless : Seconds, 0f);
            if (made != null)
                DisasterNet.Started(made);
        }

        public static void StartRandom() => Start((DisasterKind)Random.Range(0, Names.Length));

        public static void Gun() => GunLibrary.Aim(gunData =>
        {
            if (!GunLibrary.GetGunInput(true) || Time.time < gunAt || gunData.Ray.collider == null)
                return;
            gunAt = Time.time + 1f;
            Start((DisasterKind)Chosen, Disaster.Ground(gunData.Ray.point + gunData.Ray.normal * 0.3f, 0.5f));
        });

        /// <summary>Stops all of them, also the ones of others for you.</summary>
        public static void StopAll()
        {
            waiting.Clear();
            foreach (Disaster one in Active)
                one.Stop();
            DisasterNet.StoppedAll();
        }

        public static readonly string[] TimeNames = { "30 Seconds", "1 Minute", "90 Seconds", "3 Minutes", "5 Minutes", "Endless" };
        public static void ChangeTime(int index) => Seconds = new[] { 30, 60, 90, 180, 300, 0 }[index];

        private static Vector3 Flat()
        {
            Vector3 way = Vector3.ProjectOnPlane(ToyPlayer.Forward, Vector3.up);
            return way.sqrMagnitude < 0.001f ? Vector3.forward : way.normalized;
        }

        internal static Disaster Add(DisasterKind kind, int owner, uint seed, Vector3 spot, float heading, float size, float strength, float length, float age)
        {
            // What others share never takes the place of yours or of someone else's
            bool Blocks(Disaster one) => one.kind == kind && one.owner != owner && !one.Done;
            if (owner != 0 && (Active.Exists(Blocks) || waiting.Exists(Blocks) || Active.Count + waiting.Count >= Most))
                return null;
            Disaster made = New(kind);
            if (made == null)
                return null;
            (made.kind, made.owner, made.seed, made.spot, made.heading, made.size, made.strength, made.length, made.age) = (kind, owner, seed, spot, heading, size, strength, length, age);
            // One of a kind, so two storms do not add up, and the oldest one goes when there are too many
            int going = 0;
            foreach (Disaster one in Active)
                if (one.kind == kind)
                    one.Stop();
                else
                    going++;
            if (going >= Most)
                Active[0].Stop();
            waiting.RemoveAll(one => one.kind == kind);
            waiting.Add(made);
            if (world == null)
            {
                GameObject holder = new GameObject("iiMenu_Disasters");
                Object.DontDestroyOnLoad(holder);
                world = holder.AddComponent<World>();
                ToyWorld.Use(User);
                DisasterPlayer.Reset();
                DisasterAudio.Build(holder.transform);
            }
            DisasterFx.Load(Failed);
            return made;
        }

        private static void Failed()
        {
            waiting.Clear();
            Notifications.SendFormat("red", "ERROR", "Could not load the files of the natural disasters.");
        }

        /// <summary>Stops what someone else shared with you.</summary>
        internal static void Remove(int owner)
        {
            waiting.RemoveAll(one => one.owner == owner);
            foreach (Disaster one in Active)
                if (one.owner == owner)
                    one.Stop();
        }

        internal static IEnumerable<Disaster> Own()
        {
            foreach (Disaster one in waiting)
                if (one.owner == 0)
                    yield return one;
            foreach (Disaster one in Active)
                if (one.owner == 0 && one.length - one.age > 10f)
                    yield return one;
        }

        private sealed class World : MonoBehaviour
        {
            private bool built;
            private float quietAt;

            private void Update() => Step(Time.deltaTime);

            internal void Step(float delta)
            {
                if (!ToyPlayer.Ready)
                    return;
                // What others share goes on for them while it waits here
                foreach (Disaster one in waiting)
                    if (one.owner != 0)
                        one.age += delta;
                if (waiting.Count > 0 && DisasterFx.Ready)
                {
                    if (!built)
                        DisasterFx.Build(transform);
                    else
                        BeginNext();
                    built = true;
                }

                DisasterFx.Mood.Clear();
                for (int i = Active.Count - 1; i >= 0; i--)
                {
                    Disaster one = Active[i];
                    one.age += delta;
                    try
                    {
                        if (!one.Done)
                        {
                            one.Tick(delta);
                            one.Paint(DisasterFx.Mood);
                            continue;
                        }
                        one.End();
                    }
                    catch (Exception exception) { Broken(one, exception); }
                    Active.RemoveAt(i);
                    Destroy(one.root.gameObject);
                }
                DisasterPlayer.Update(delta);
                if (built)
                    DisasterFx.Update(delta);
                DisasterAudio.Update(delta);

                // Sounds and the last drops get a moment to fade
                if (Active.Count > 0 || waiting.Count > 0)
                    quietAt = Time.time + 3f;
                else if (Time.time > quietAt)
                    Destroy(gameObject);
            }

            // One each frame, and from others only one each second, so nobody can slow you down by starting them over and over
            private void BeginNext()
            {
                int next = waiting.FindIndex(one => one.owner == 0);
                if (next < 0)
                {
                    if (Time.time < sharedAt)
                        return;
                    sharedAt = Time.time + 1f;
                    next = 0;
                }
                Disaster one = waiting[next];
                waiting.RemoveAt(next);
                if (one.Done)
                    return;
                one.root = new GameObject(Names[(int)one.kind]).transform;
                one.root.SetParent(transform, false);
                Active.Add(one);
                try { one.Begin(); }
                catch (Exception exception) { Broken(one, exception); }
            }

            private static void Broken(Disaster one, Exception exception)
            {
                one.length = 0f;
                if (iiMenu.Core.Logs.ShouldLogRepeated("disaster", out int times))
                    iiMenu.Core.Logs.LogError($"{Names[(int)one.kind]} stopped by an error (x{times}): {exception}");
            }

            private void FixedUpdate() => DisasterPlayer.FixedStep(Active, Time.fixedDeltaTime);

            private void OnDestroy()
            {
                foreach (Disaster one in Active)
                    try { one.End(); }
                    catch (Exception exception) { Broken(one, exception); }
                Active.Clear();
                waiting.Clear();
                world = null;
                DisasterAudio.Free();
                DisasterFx.Free();
                ToyWorld.Drop(User);
            }
        }
    }
}
