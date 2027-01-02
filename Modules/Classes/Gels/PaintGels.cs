/*
 * ii's Stupid Menu  Modules/Classes/Gels/PaintGels.cs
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
using GorillaLocomotion.Climbing;
using iiMenu.Core;
using iiMenu.Libraries.Controls;
using iiMenu.Modules.Classes.Gore;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace iiMenu.Modules.Classes
{
    /// <summary>
    /// Gel that is sprayed on the map. All of it is one mesh without colliders: hands and the body look up the gel at the place they touch,
    /// so the map keeps its own colliders and a lot of gel costs the same as a little.
    /// </summary>
    public static class PaintGels
    {
        private const string Mod = "Paint Gels";
        private const int Most = 1536, MostMine = 768, MostTheirs = 256, Around = 8, Corners = 1 + Around * 2, BuiltPerFrame = 6;
        private const float Cell = 0.6f, Radius = 0.3f, Rate = 14f, SprayForce = 9f, Lift = 0.006f, LaunchTime = 0.15f, BounceRest = 0.2f, Yank = 2.4f, StickRest = 0.3f;

        public static float Power = 8f, TopSpeed = 14f;
        /// <summary>True while gel moves you.</summary>
        public static bool Acts => on && !GelNet.Blocked;
        /// <summary>Hands hold on to nothing right after a bounce, or the next frame would stop it.</summary>
        public static bool Launching => on && Time.time < launchUntil;

        private static readonly Color32[] colors = { new Color32(190, 225, 240, 255), new Color32(40, 140, 255, 255), new Color32(255, 130, 20, 255), new Color32(235, 240, 245, 255) };

        private struct Splat
        {
            public Vector3 at, normal;
            public float radius;
            public byte gel;
            public int owner;
        }

        private struct Droplet
        {
            public float lands;
            public Vector3 point, normal;
            public float radius;
            public byte gel;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Corner
        {
            public Vector3 at;
            public Color32 color;
            public Vector2 uv;
        }

        private sealed class Sprayer
        {
            public GameObject holder;
            public Transform nozzle;
            public MeshRenderer tank;
            public byte gel = GelPhysics.Blue;
            public float next;
            public bool pressed;
            public AudioSource hiss;
        }

        private static bool on;
        private static readonly Splat[] splats = new Splat[Most];
        private static readonly Stack<int> free = new Stack<int>();
        private static readonly Dictionary<int, LinkedList<int>> owned = new Dictionary<int, LinkedList<int>>();
        private static readonly LinkedListNode<int>[] places = new LinkedListNode<int>[Most];
        private static readonly Dictionary<Vector3Int, List<int>> cells = new Dictionary<Vector3Int, List<int>>();
        private static readonly Stack<List<int>> spare = new Stack<List<int>>();
        private static readonly Queue<int> unbuilt = new Queue<int>();
        private static readonly List<Droplet> flying = new List<Droplet>();
        private static readonly Corner[] corners = new Corner[Corners];
        private static readonly Sprayer[] sprayers = { new Sprayer(), new Sprayer() };
        private static readonly GorillaClimbable[] holds = new GorillaClimbable[2];
        private static readonly GorillaHandClimber[] climbers = new GorillaHandClimber[2];
        private static readonly float[] stickAt = new float[2];
        private static MaterialPropertyBlock block;
        private static ParticleSystem drops;
        private static GameObject holder;
        private static Mesh mesh;
        private static Material look;
        private static Bounds bounds;
        private static float launchUntil, bounceAt, reached, rushUntil, splatAt;
        private static Vector3 before;
        private static int stuck = -1;

        public static int Count => holder == null ? 0 : Most - free.Count;

        #region On and off

        public static void Enable()
        {
            on = true;
            GelNet.Use(Mod);
        }

        public static void Disable()
        {
            on = false;
            LetGo();
            Holster();
            flying.Clear();
            if (Count > 0)
                Clear();
            GelNet.Drop(Mod);
        }

        private static void Holster()
        {
            foreach (Sprayer sprayer in sprayers)
            {
                if (sprayer.holder != null)
                    Object.Destroy(sprayer.holder);
                sprayer.holder = null;
            }
        }

        public static void Clear()
        {
            flying.Clear();
            RemoveAll(0);
            GelNet.SendClear();
        }

        public static void Free()
        {
            LetGo();
            Holster();
            foreach (GorillaClimbable hold in holds)
                if (hold != null)
                    Object.Destroy(hold.gameObject);
            if (holder != null)
                Object.Destroy(holder);
            holder = null;
            if (drops != null)
                Object.Destroy(drops.gameObject);
            drops = null;
            flying.Clear();
            free.Clear();
            owned.Clear();
            cells.Clear();
            spare.Clear();
            unbuilt.Clear();
        }

        #endregion

        #region Every frame

        public static void Update()
        {
            for (int i = 0; i < BuiltPerFrame && unbuilt.Count > 0; i++)
                Build(unbuilt.Dequeue());
            if (!on)
                return;
            Spray(true);
            Spray(false);
            Land();
            if (!Acts || HamsterBall.Riding)
            {
                LetGo();
                return;
            }
            Touch();
        }

        private static void Touch()
        {
            GTPlayer player = References.Player;
            float scale = ToyPlayer.Scale;
            Vector3 velocity = References.Rigidbody.linearVelocity;
            if (stuck >= 0 && (!player.isClimbing || player.currentClimbable != holds[stuck]))
                stuck = -1;
            if (stuck >= 0 && (ToyPlayer.Grip(stuck == 0) || HandSpeed(stuck == 0) > Yank))
                LetGo();

            bool touching = false;
            for (int i = 0; i < 2; i++)
            {
                bool left = i == 0;
                GTPlayer.HandState hand = left ? player.LeftHand : player.RightHand;
                if (!hand.wasColliding)
                    continue;
                touching = true;
                switch (At(hand.lastHitInfo.point, hand.lastHitInfo.normal))
                {
                    case GelPhysics.Blue:
                        Launch(hand.lastHitInfo.point, hand.lastHitInfo.normal, velocity, scale);
                        break;
                    case GelPhysics.Orange when hand.wasSliding:
                        Hurry(ref player.slideVelocity, hand.lastHitInfo.normal, scale, Time.deltaTime);
                        break;
                    case GelPhysics.White:
                        Stick(left, hand.lastHitInfo.point);
                        break;
                }
            }
            if (!touching)
                before = velocity;
        }

        public static void FixedUpdate()
        {
            if (!Acts || HamsterBall.Riding || holder == null || References.Rigidbody.isKinematic || References.Player.isClimbing || !References.BodyCollider.gameObject.activeInHierarchy)
                return;
            CapsuleCollider body = References.BodyCollider;
            float scale = ToyPlayer.Scale, delta = Time.fixedDeltaTime, thick = body.radius * scale;
            Vector3 velocity = References.Rigidbody.linearVelocity, middle = body.transform.position, half = body.transform.up * Mathf.Max(0f, body.height * 0.5f * scale - thick);
            float ahead = Mathf.Min(velocity.magnitude * delta, Cell * 0.5f);
            int found = Nearest(middle - half, middle + half, thick + 0.04f * scale + ahead);
            if (found < 0)
                return;
            Vector3 normal = splats[found].normal;
            if (splats[found].gel == GelPhysics.Blue)
                Launch(splats[found].at, normal, velocity, scale);
            else if (splats[found].gel == GelPhysics.Orange && Vector3.Dot(normal, GTPlayerTransform.PhysicsUp) > 0.4f)
            {
                Hurry(ref velocity, normal, scale, delta);
                References.Rigidbody.linearVelocity = velocity;
            }
        }

        private static void Hurry(ref Vector3 velocity, Vector3 normal, float scale, float delta)
        {
            if (Time.time > rushUntil)
                reached = 0f;
            rushUntil = Time.time + 0.2f;
            velocity = GelPhysics.Rush(velocity / scale, normal, ref reached, TopSpeed, delta) * scale;
        }

        private static void Launch(Vector3 point, Vector3 normal, Vector3 velocity, float scale)
        {
            if (Time.time < bounceAt)
                return;
            bounceAt = Time.time + BounceRest;
            launchUntil = Time.time + LaunchTime;
            References.Rigidbody.linearVelocity = GelPhysics.Bounce(velocity / scale, (Vector3.Dot(before, normal) < Vector3.Dot(velocity, normal) ? before : velocity) / scale, normal, Power) * scale;
            GelNet.Play("boing", point, 0.8f, Random.Range(0.92f, 1.08f));
            ToyPlayer.Vibrate(true, 1.5f, 0.08f);
            ToyPlayer.Vibrate(false, 1.5f, 0.08f);
        }

        /// <summary>Changes how slippery the game thinks the touched place is.</summary>
        public static void Slide(RaycastHit hit, ref float slide)
        {
            switch (At(hit.point, hit.normal))
            {
                case GelPhysics.Orange:
                    slide = 1f;
                    break;
                case GelPhysics.White:
                    slide = 0f;
                    break;
            }
        }

        #endregion

        #region White gel

        private static float HandSpeed(bool left) =>
            (left ? References.Player.LeftHand : References.Player.RightHand).velocityTracker.GetAverageVelocity(false, 0.05f).magnitude;

        // The game's own climbing holds the hand, only without a grip to hold
        private static void Stick(bool left, Vector3 point)
        {
            int side = left ? 0 : 1;
            GTPlayer player = References.Player;
            if (stuck == side || Time.time < stickAt[side] || ToyPlayer.Grip(left) || player.isClimbing && stuck < 0)
                return;
            if (climbers[side] == null)
                climbers[side] = player.GetControllerTransform(left).GetComponentInChildren<GorillaHandClimber>(true);
            if (climbers[side] == null)
                return;
            if (holds[side] == null)
            {
                holds[side] = new GameObject("Gel hold").AddComponent<GorillaClimbable>();
                holds[side].transform.SetParent(ToyWorld.Root, false);
            }
            if (stuck >= 0)
                stickAt[stuck] = Time.time + StickRest;
            holds[side].transform.position = point;
            player.BeginClimbing(holds[side], climbers[side]);
            climbers[side].SetCanRelease(false);
            stuck = side;
            GelNet.Play("splat", point, 0.25f, 1.5f);
        }

        private static void LetGo()
        {
            if (stuck < 0)
                return;
            int side = stuck;
            stuck = -1;
            stickAt[side] = Time.time + StickRest;
            if (References.Player != null && References.Player.isClimbing && References.Player.currentClimbable == holds[side])
                References.Player.EndClimbing(climbers[side], false);
        }

        #endregion

        #region Spraying

        private static void Spray(bool left)
        {
            Sprayer sprayer = sprayers[left ? 0 : 1];
            bool vr = DesktopHands.InVR;
            if (!vr && left)
                return;
            if (sprayer.holder == null)
                Take(sprayer, left);
            float scale = ToyPlayer.Scale;
            Transform at = sprayer.holder.transform;
            if (vr)
            {
                ToyPlayer.Hand(left, out Vector3 hand, out Quaternion turn);
                at.SetPositionAndRotation(hand + turn * new Vector3(0f, 0.03f, 0.02f) * scale, turn);
            }
            else
            {
                Transform view = ToyPlayer.Camera;
                at.SetPositionAndRotation(view.position + view.rotation * new Vector3(0.18f, -0.16f, 0.35f) * scale, view.rotation);
            }
            at.localScale = Vector3.one * scale;

            bool change = vr ? ToyPlayer.Secondary(left) : DesktopHands.Key(Key.G);
            if (change && !sprayer.pressed)
            {
                sprayer.gel = (byte)((sprayer.gel + 1) % GelPhysics.Kinds);
                Fill(sprayer);
                ToyPlayer.Vibrate(left, 0.6f, 0.04f);
            }
            sprayer.pressed = change;

            bool sprays = (vr ? ToyPlayer.Trigger(left) : DesktopHands.Key(Key.F)) && Frontend.Settings.menu == null;
            if (sprayer.hiss.clip == null)
                sprayer.hiss.clip = GelNet.Sound("spray");
            if (sprays != sprayer.hiss.isPlaying && sprayer.hiss.clip != null)
            {
                if (sprays)
                    sprayer.hiss.Play();
                else
                    sprayer.hiss.Stop();
            }
            sprayer.hiss.volume = 0.3f * ToyWorld.Volume;
            if (!sprays || Time.time < sprayer.next)
                return;
            sprayer.next = Mathf.Max(sprayer.next + 1f / Rate, Time.time - 0.1f);
            Vector3 way = (at.forward + Random.insideUnitSphere * 0.07f).normalized;
            Throw(sprayer.nozzle.position, way * (SprayForce * scale) + References.Rigidbody.linearVelocity, sprayer.gel, scale);
            ToyPlayer.Vibrate(left, 0.25f, 0.03f);
        }

        // The whole flight is known when the drop leaves, so it costs a few rays once and nothing while it flies
        private static void Throw(Vector3 from, Vector3 velocity, byte gel, float scale)
        {
            const float step = 0.06f;
            Vector3 pull = Physics.gravity * scale, at = from;
            float time = 0f;
            for (int i = 0; i < 30; i++)
            {
                float next = time + step;
                Vector3 to = from + velocity * next + pull * (0.5f * next * next);
                if (Physics.Linecast(at, to, out RaycastHit hit, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                {
                    time += step * (hit.distance / Mathf.Max(0.001f, (to - at).magnitude));
                    // It would stay in the air when the thing below it drives away
                    if (hit.rigidbody == null)
                        flying.Add(new Droplet { lands = Time.time + time, point = hit.point, normal = hit.normal, gel = gel, radius = Mathf.Clamp(Radius * Random.Range(0.85f, 1.25f) * scale, 0.02f, 0.8f) });
                    break;
                }
                (at, time) = (to, next);
            }
            if (!Ready())
                return;
            if (drops == null)
                drops = Drops();
            drops.Emit(new ParticleSystem.EmitParams { position = from, velocity = velocity, startColor = colors[gel], startSize = 0.09f * scale * Random.Range(0.8f, 1.3f), startLifetime = time }, 1);
        }

        private static void Land()
        {
            for (int i = flying.Count - 1; i >= 0; i--)
            {
                Droplet drop = flying[i];
                if (Time.time < drop.lands)
                    continue;
                flying.RemoveAt(i);
                if (!Paint(0, drop.point, drop.normal, drop.radius, drop.gel))
                    continue;
                GelNet.SendSplat(drop.point, drop.normal, drop.radius, drop.gel);
                ToyWorld.Sparks(drop.point + drop.normal * 0.03f, drop.normal, colors[drop.gel], 3, 1.6f, 0.03f, 0.4f);
                if (Time.time < splatAt)
                    continue;
                splatAt = Time.time + 0.09f;
                GelNet.Play("splat" + new[] { "", "2", "3" }[Random.Range(0, 3)], drop.point, 0.35f, Random.Range(0.85f, 1.2f));
            }
        }

        private static void Take(Sprayer sprayer, bool left)
        {
            Color32 dark = new Color32(52, 56, 64, 255), light = new Color32(205, 210, 216, 255);
            sprayer.holder = new ToyMesh()
                .Tube(new Vector3(0f, 0f, -0.05f), new Vector3(0f, 0f, 0.1f), 0.022f, 0.022f, light, 12)
                .Tube(new Vector3(0f, 0f, 0.1f), new Vector3(0f, 0f, 0.15f), 0.022f, 0.012f, dark, 12)
                .Tube(new Vector3(0f, 0f, 0.15f), new Vector3(0f, 0f, 0.165f), 0.017f, 0.017f, light, 12)
                .Tube(new Vector3(0f, 0.018f, 0.03f), new Vector3(0f, 0.035f, 0.03f), 0.016f, 0.016f, dark, 10)
                .Make("iiMenu_Gel sprayer", ToyWorld.Root);
            sprayer.nozzle = new GameObject("Nozzle").transform;
            sprayer.nozzle.SetParent(sprayer.holder.transform, false);
            sprayer.nozzle.localPosition = new Vector3(0f, 0f, 0.18f);
            GameObject tank = new ToyMesh().Ball(Vector3.zero, Vector3.one * 0.038f, new Color32(255, 255, 255, 255), 8, 14).Make("Tank", sprayer.holder.transform);
            tank.transform.localPosition = new Vector3(0f, 0.065f, 0.03f);
            sprayer.tank = tank.GetComponent<MeshRenderer>();
            sprayer.hiss = ToyWorld.Speaker("Hiss", sprayer.holder.transform);
            sprayer.hiss.loop = true;
            Fill(sprayer);
        }

        private static void Fill(Sprayer sprayer)
        {
            block ??= new MaterialPropertyBlock();
            block.SetColor("_BaseColor", colors[sprayer.gel]);
            sprayer.tank.SetPropertyBlock(block);
        }

        private static ParticleSystem Drops()
        {
            GameObject made = new GameObject("iiMenu_Gel drops");
            made.transform.SetParent(ToyWorld.Root, false);
            ParticleSystem system = made.AddComponent<ParticleSystem>();
            system.Stop();
            ParticleSystem.MainModule main = system.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 80;
            main.playOnAwake = false;
            main.gravityModifier = 1f;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = false;
            ParticleSystem.TextureSheetAnimationModule blobs = system.textureSheetAnimation;
            blobs.enabled = true;
            blobs.numTilesX = blobs.numTilesY = 2;
            blobs.frameOverTime = 0f;
            blobs.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.99f);
            ParticleSystemRenderer renderer = made.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = look;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return system;
        }

        #endregion

        #region Splats

        private static Vector3Int CellOf(Vector3 at) => new Vector3Int(Mathf.FloorToInt(at.x / Cell), Mathf.FloorToInt(at.y / Cell), Mathf.FloorToInt(at.z / Cell));

        private static bool Covers(in Splat splat, Vector3 point, Vector3 normal)
        {
            if (Vector3.Dot(splat.normal, normal) < 0.5f)
                return false;
            Vector3 away = point - splat.at;
            float above = Vector3.Dot(away, splat.normal), flat = (away - splat.normal * above).magnitude;
            return flat < splat.radius && Mathf.Abs(above) < 0.06f + flat * 0.6f;
        }

        /// <summary>The gel on top at a place on the map, or 0 for none.</summary>
        public static byte At(Vector3 point, Vector3 normal)
        {
            if (!cells.TryGetValue(CellOf(point), out List<int> here))
                return 0;
            for (int i = here.Count - 1; i >= 0; i--)
                if (Covers(splats[here[i]], point, normal))
                    return splats[here[i]].gel;
            return 0;
        }

        // Blue or orange gel that either end of the body is this close to
        private static int Nearest(Vector3 low, Vector3 high, float reach)
        {
            Vector3 most = Vector3.one * reach;
            Vector3Int from = CellOf(Vector3.Min(low, high) - most), to = CellOf(Vector3.Max(low, high) + most);
            int best = -1;
            float least = reach;
            for (int x = from.x; x <= to.x; x++)
                for (int y = from.y; y <= to.y; y++)
                    for (int z = from.z; z <= to.z; z++)
                    {
                        if (!cells.TryGetValue(new Vector3Int(x, y, z), out List<int> here))
                            continue;
                        foreach (int i in here)
                        {
                            ref Splat splat = ref splats[i];
                            if (splat.gel == GelPhysics.White)
                                continue;
                            for (int end = 0; end < 2; end++)
                            {
                                Vector3 away = (end == 0 ? low : high) - splat.at;
                                float above = Vector3.Dot(away, splat.normal);
                                if (above < -0.05f || above > least || (away - splat.normal * above).sqrMagnitude > splat.radius * splat.radius)
                                    continue;
                                least = above;
                                best = i;
                            }
                        }
                    }
            return best;
        }

        /// <summary>Puts gel on the map, or washes it off with water. False when nothing changed.</summary>
        public static bool Paint(int owner, Vector3 point, Vector3 normal, float radius, byte gel)
        {
            if (!Ready())
                return false;
            bool washed = false;
            Vector3Int from = CellOf(point - Vector3.one * radius), to = CellOf(point + Vector3.one * radius);
            for (int x = from.x; x <= to.x; x++)
                for (int y = from.y; y <= to.y; y++)
                    for (int z = from.z; z <= to.z; z++)
                    {
                        Vector3Int cell = new Vector3Int(x, y, z);
                        for (int i = cells.TryGetValue(cell, out List<int> here) ? here.Count - 1 : -1; i >= 0; i--)
                        {
                            // Taking the last one out of a cell gives its list back
                            if (i >= here.Count)
                                continue;
                            int index = here[i];
                            ref Splat old = ref splats[index];
                            float gap = (old.at - point).magnitude / Mathf.Max(radius, old.radius);
                            if (gap > 1f || gel != GelPhysics.Water && Vector3.Dot(old.normal, normal) < 0.7f)
                                continue;
                            if (gel != GelPhysics.Water && old.gel == gel)
                            {
                                if (gap < 0.45f)
                                    return washed;
                            }
                            else if (gel == GelPhysics.Water || gap < 0.6f)
                            {
                                Remove(index);
                                washed = true;
                            }
                        }
                    }
            if (gel == GelPhysics.Water)
                return washed;

            if (!owned.TryGetValue(owner, out LinkedList<int> theirs))
                owned[owner] = theirs = new LinkedList<int>();
            if (theirs.Count >= (owner == 0 ? MostMine : MostTheirs))
                Remove(theirs.First.Value);
            if (free.Count == 0)
            {
                // Full because of many people, so the one with the most gives one up
                LinkedList<int> largest = theirs;
                foreach (LinkedList<int> list in owned.Values)
                    if (list.Count > largest.Count)
                        largest = list;
                Remove(largest.First.Value);
            }

            int made = free.Pop();
            splats[made] = new Splat { at = point, normal = normal, radius = radius, gel = gel, owner = owner };
            places[made] = theirs.AddLast(made);
            for (int x = from.x; x <= to.x; x++)
                for (int y = from.y; y <= to.y; y++)
                    for (int z = from.z; z <= to.z; z++)
                    {
                        Vector3Int cell = new Vector3Int(x, y, z);
                        if (!cells.TryGetValue(cell, out List<int> here))
                            cells[cell] = here = spare.Count > 0 ? spare.Pop() : new List<int>();
                        here.Add(made);
                    }
            unbuilt.Enqueue(made);
            return true;
        }

        private static void Remove(int index)
        {
            Splat splat = splats[index];
            if (splat.gel == GelPhysics.Water)
                return;
            Vector3Int from = CellOf(splat.at - Vector3.one * splat.radius), to = CellOf(splat.at + Vector3.one * splat.radius);
            for (int x = from.x; x <= to.x; x++)
                for (int y = from.y; y <= to.y; y++)
                    for (int z = from.z; z <= to.z; z++)
                    {
                        Vector3Int cell = new Vector3Int(x, y, z);
                        if (!cells.TryGetValue(cell, out List<int> here))
                            continue;
                        here.Remove(index);
                        if (here.Count > 0)
                            continue;
                        cells.Remove(cell);
                        spare.Push(here);
                    }
            owned[splat.owner].Remove(places[index]);
            splats[index].gel = GelPhysics.Water;
            free.Push(index);
            System.Array.Clear(corners, 0, Corners);
            Upload(index);
        }

        public static void RemoveAll(int owner)
        {
            if (!owned.TryGetValue(owner, out LinkedList<int> theirs))
                return;
            while (theirs.Count > 0)
                Remove(theirs.First.Value);
            owned.Remove(owner);
        }

        /// <summary>All of mine, for someone who just came.</summary>
        public static List<byte> Write()
        {
            List<byte> data = new List<byte>();
            if (!owned.TryGetValue(0, out LinkedList<int> mine))
                return data;
            byte[] one = new byte[GelPhysics.SplatSize];
            foreach (int index in mine)
            {
                GelPhysics.PutSplat(one, 0, splats[index].at, splats[index].normal, splats[index].radius, splats[index].gel);
                data.AddRange(one);
            }
            return data;
        }

        #endregion

        #region Mesh

        private static bool Ready()
        {
            if (holder != null)
                return true;
            if (!ToyWorld.Exists)
                return false;
            holder = new GameObject("iiMenu_Gels");
            holder.transform.SetParent(ToyWorld.Root, false);
            mesh = new Mesh { name = "iiMenu_Gels" };
            mesh.MarkDynamic();
            mesh.SetVertexBufferParams(Most * Corners, new VertexAttributeDescriptor(VertexAttribute.Position), new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2));
            mesh.SetVertexBufferData(new Corner[Most * Corners], 0, 0, Most * Corners);
            ushort[] triangles = new ushort[Most * Around * 9];
            int t = 0;
            for (int i = 0; i < Most; i++)
                for (int a = 0; a < Around; a++)
                {
                    int first = i * Corners, b = (a + 1) % Around, inA = first + 1 + a, inB = first + 1 + b;
                    foreach (int corner in new[] { first, inA, inB, inA, inA + Around, inB + Around, inA, inB + Around, inB })
                        triangles[t++] = (ushort)corner;
                }
            mesh.SetIndexBufferParams(triangles.Length, IndexFormat.UInt16);
            mesh.SetIndexBufferData(triangles, 0, 0, triangles.Length);
            mesh.subMeshCount = 1;
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, triangles.Length), MeshUpdateFlags.DontRecalculateBounds);
            bounds = default;

            holder.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = holder.AddComponent<MeshRenderer>();
            look = new Material(ToyPlayer.SpriteShader) { name = "iiMenu_Gels", mainTexture = Picture(out Texture2D picture), renderQueue = (int)RenderQueue.Transparent - 20 };
            renderer.sharedMaterial = look;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            OwnedAssets.Track(holder, mesh);
            OwnedAssets.Track(holder, look);
            OwnedAssets.Track(holder, picture);

            for (int i = Most - 1; i >= 0; i--)
            {
                splats[i] = default;
                free.Push(i);
            }
            return true;
        }

        // Every corner lies down on the map by itself, so gel bends over edges and bumps
        private static void Build(int index)
        {
            Splat splat = splats[index];
            if (splat.gel == GelPhysics.Water || holder == null)
                return;
            Vector3 right = Vector3.Cross(splat.normal, Mathf.Abs(splat.normal.y) > 0.9f ? Vector3.right : Vector3.up).normalized, ahead = Vector3.Cross(splat.normal, right);
            float light = Mathf.Lerp(0.5f, 1f, Blood.LightAt(splat.at + splat.normal * 0.1f).r);
            Color32 color = (Color)colors[splat.gel] * light;
            color.a = 242;
            int shape = index % 4;
            Vector2 middle = new Vector2(shape % 2, shape / 2) * 0.5f + Vector2.one * 0.25f;
            corners[0] = new Corner { at = splat.at + splat.normal * Lift, color = color, uv = middle };
            for (int i = 0; i < Around * 2; i++)
            {
                bool rim = i >= Around;
                float angle = (i % Around + index * 0.37f) * Mathf.PI * 2f / Around, far = rim ? 1f : 0.55f;
                // The picture reaches as far as the corners of an eight sided rim
                Vector2 way = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Vector3 inner = corners[rim ? 1 + i - Around : 0].at;
                Vector3 spot = splat.at + (right * way.x + ahead * way.y) * (splat.radius * 1.08f * far), above = splat.normal * (splat.radius * 0.6f);
                Vector3 place = Physics.Raycast(spot + above, -splat.normal, out RaycastHit hit, splat.radius * 1.2f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) && Vector3.Dot(hit.normal, splat.normal) > 0.2f && hit.rigidbody == null
                    ? hit.point + hit.normal * Lift
                    : inner;
                corners[1 + i] = new Corner { at = place, color = color, uv = middle + way * (0.24f * far) };
            }
            Upload(index);
            if (bounds.size == Vector3.zero)
                bounds = new Bounds(splat.at, Vector3.one * 2f);
            bounds.Encapsulate(new Bounds(splat.at, Vector3.one * 2f));
            mesh.bounds = bounds;
        }

        private static void Upload(int index) =>
            mesh.SetVertexBufferData(corners, 0, index * Corners, Corners, 0, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers);

        // Four blobs with a dark edge and a wet shine
        private static Texture2D Picture(out Texture2D made)
        {
            const int size = 512, cell = size / 2;
            System.Random random = new System.Random(7);
            Color32[] pixels = new Color32[size * size];
            for (int shape = 0; shape < 4; shape++)
            {
                float[] turn = { (float)random.NextDouble() * 6.28f, (float)random.NextDouble() * 6.28f, (float)random.NextDouble() * 6.28f };
                float Inside(float x, float y)
                {
                    float angle = Mathf.Atan2(y, x);
                    return 0.84f + 0.07f * Mathf.Sin(3f * angle + turn[0]) + 0.05f * Mathf.Sin(5f * angle + turn[1]) + 0.03f * Mathf.Sin(8f * angle + turn[2]) - Mathf.Sqrt(x * x + y * y);
                }
                float Height(float x, float y) => Mathf.Sqrt(Mathf.Clamp01(Inside(x, y) / 0.3f)) + 0.05f * Mathf.Sin(x * 9f + turn[0]) * Mathf.Sin(y * 8f + turn[1]);
                for (int y = 0; y < cell; y++)
                    for (int x = 0; x < cell; x++)
                    {
                        float u = (x + 0.5f) / cell * 2f - 1f, v = (y + 0.5f) / cell * 2f - 1f, inside = Inside(u, v);
                        Vector3 normal = new Vector3(Height(u - 0.02f, v) - Height(u + 0.02f, v), Height(u, v - 0.02f) - Height(u, v + 0.02f), 0.16f).normalized;
                        float shine = Mathf.Pow(Mathf.Max(0f, Vector3.Dot(normal, new Vector3(-0.45f, 0.55f, 0.7f).normalized)), 24f);
                        float light = Mathf.Clamp01(0.62f + 0.16f * normal.y + 0.1f * Mathf.Clamp01(inside / 0.25f) + 0.4f * shine);
                        byte value = (byte)(light * 255f);
                        pixels[(shape / 2 * cell + y) * size + shape % 2 * cell + x] = new Color32(value, value, value, (byte)(Mathf.Clamp01(inside / 0.03f) * 255f));
                    }
            }
            made = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "iiMenu_Gels", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            made.SetPixels32(pixels);
            made.Apply(true, true);
            return made;
        }

        #endregion
    }
}
