/*
 * ii's Stupid Menu  Modules/Classes/Scenery/LivingMap.cs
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

using iiMenu.Modules.Classes.Disasters;
using iiMenu.Modules.Classes.Toys;
using GorillaLocomotion.Swimming;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes.Scenery
{
    /// <summary>Birds that fly off when you get close, butterflies by day, fireflies at night and fish in the water. Only you see them, and only what is around you exists.</summary>
    public sealed class LivingMap : MonoBehaviour
    {
        private const string User = "Living Map";
        private const MeshUpdateFlags Quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;
        private const float Reach = 24f, Gone = 34f, WingHeight = 0.09f;
        public static readonly string[] AmountNames = { "Few", "Normal", "Many" };
        public static int amount = 1;
        private static LivingMap instance;

        private enum Mood { Away, Resting, Flying, Landing }

        private sealed class Animal
        {
            public Mood mood, drawn;
            public Vector3 at, speed, goal, up = Vector3.up;
            public Quaternion turn = Quaternion.identity, drawnTurn;
            public float until, beat, size = 1f, spread, checkAt, rate = 1f;
            public int look;
            public WaterVolume water;
        }

        // One mesh for all animals of a kind, so each kind is one draw
        private sealed class Flock
        {
            public Animal[] animals;
            public Vector3[][] shapes;
            public float[] parts;
            public Vector3[] places;
            public Mesh mesh;
            public MeshRenderer renderer;
            public int corners;
        }

        private Flock birds, butterflies, fish;
        private Animal[] flies;
        private Mesh glowMesh;
        private Vector3[] glowPlaces;
        private Color[] glowColors;
        private MeshRenderer glow;
        private MaterialPropertyBlock block;
        private readonly List<WaterVolume> waters = new List<WaterVolume>();
        private readonly List<Vector3> scares = new List<Vector3>();
        private readonly Vector3[] hands = new Vector3[2];
        private float light = 1f, nextLook;
        private int made = -1, searches;
        private bool raining;

        public static void Enable()
        {
            ToyWorld.Use(User);
            instance = new GameObject("Living Map").AddComponent<LivingMap>();
            instance.transform.SetParent(ToyWorld.Root, false);
        }

        public static void Disable()
        {
            if (instance != null)
                Destroy(instance.gameObject);
            instance = null;
            ToyWorld.Drop(User);
        }

        private void Update()
        {
            if (ToyPlayer.Ready)
                Step(Time.deltaTime);
        }

        internal void Step(float delta)
        {
            if (made != amount)
                Make();
            Vector3 head = ToyPlayer.Head;
            if (Time.time >= nextLook)
            {
                nextLook = Time.time + 2f;
                ToyPlayer.TimeOfDay(out raining);
                FindWater(head);
            }
            light = Mathf.MoveTowards(light, DisasterFx.DayLight(), delta * 0.2f);
            searches = 4;
            Scare(head, delta);

            bool day = light > 0.5f;
            foreach (Animal bird in birds.animals)
                Bird(bird, head, day, delta);
            foreach (Animal butterfly in butterflies.animals)
                Butterfly(butterfly, head, day && !raining, delta);
            foreach (Animal one in fish.animals)
                Swim(one, head, delta);
            foreach (Animal fly in flies)
                Firefly(fly, head, light < 0.62f && !raining, delta);
            Draw();
        }

        #region What they do

        private void Scare(Vector3 head, float delta)
        {
            scares.Clear();
            scares.Add(head);
            foreach ((VRRig rig, string _) in ToyPlayer.Others())
                scares.Add(rig.transform.position);
            for (int i = 0; i < 2; i++)
            {
                ToyPlayer.Hand(i == 0, out Vector3 hand, out _);
                // A fast hand is scarier than a slow one
                if (delta > 0f && (hand - hands[i]).magnitude / delta > 3f)
                    scares.Add(hand + (hand - hands[i]).normalized * 1.5f);
                hands[i] = hand;
            }
        }

        private bool Scared(Vector3 at, float reach, out Vector3 from)
        {
            foreach (Vector3 scare in scares)
                if ((scare - at).sqrMagnitude < reach * reach)
                {
                    from = scare;
                    return true;
                }
            from = default;
            return false;
        }

        // A flat place with open air above it, which leaves out caves and rooms
        private bool FindPerch(Vector3 head, float nearest, float farthest, float headroom, out Vector3 perch)
        {
            perch = default;
            if (searches <= 0)
                return false;
            searches--;
            Vector2 way = Random.insideUnitCircle.normalized * Random.Range(nearest, farthest);
            Vector3 from = head + new Vector3(way.x, Random.Range(2f, 14f), way.y);
            if (!Physics.Raycast(from, Vector3.down, out RaycastHit hit, 25f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) || hit.distance < headroom || hit.normal.y < 0.8f || hit.point.y > head.y + 9f || InWater(hit.point))
                return false;
            if (Physics.Raycast(hit.point + Vector3.up * 0.1f, Vector3.up, headroom, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                return false;
            perch = hit.point;
            return true;
        }

        private bool InWater(Vector3 point)
        {
            foreach (WaterVolume water in waters)
                if (water != null && water.GetSurfaceQueryForPoint(point, out WaterVolume.SurfaceQuery query) && Vector3.Dot(point - query.surfacePoint, query.surfaceNormal) < 0.02f && Bounded(water, point))
                    return true;
            return false;
        }

        private static bool Bounded(WaterVolume water, Vector3 point)
        {
            foreach (Collider part in water.volumeColliders)
                if (part != null && part.bounds.Contains(point))
                    return true;
            return false;
        }

        private void Bird(Animal bird, Vector3 head, bool day, float delta)
        {
            switch (bird.mood)
            {
                case Mood.Away:
                    if (!day || Time.time < bird.until || !FindPerch(head, 7f, Reach, 3f, out Vector3 perch))
                        return;
                    bird.goal = perch;
                    bird.at = perch + new Vector3(Random.Range(-9f, 9f), 11f, Random.Range(-9f, 9f));
                    bird.speed = (perch - bird.at).normalized * 4f;
                    bird.mood = Mood.Landing;
                    bird.size = Random.Range(0.85f, 1.15f);
                    return;
                case Mood.Resting:
                    bird.spread = Mathf.MoveTowards(bird.spread, 0f, delta * 3f);
                    if (Scared(bird.at, 3.2f, out Vector3 from) || Time.time > bird.until || (bird.at - head).sqrMagnitude > Gone * Gone || !day)
                    {
                        Vector3 away = bird.at - (from == default ? head : from);
                        away.y = 0f;
                        bird.speed = away.normalized * 2.5f + Vector3.up * 3f;
                        bird.goal = bird.at + away.normalized * 9f + Vector3.up * 7f;
                        bird.mood = Mood.Flying;
                        bird.until = Time.time + Random.Range(3f, 8f);
                        return;
                    }
                    // Small hops and looks around
                    if (Time.time > bird.checkAt)
                    {
                        bird.checkAt = Time.time + Random.Range(0.6f, 3f);
                        bird.goal = Quaternion.Euler(0f, Random.Range(-70f, 70f), 0f) * bird.turn * Vector3.forward;
                    }
                    Vector3 look = Vector3.ProjectOnPlane(bird.goal, Vector3.up);
                    if (look.sqrMagnitude > 0.01f)
                        bird.turn = Quaternion.Slerp(bird.turn, Quaternion.LookRotation(look), 1f - Mathf.Exp(-delta * 10f));
                    return;
                case Mood.Flying:
                    if (Time.time > bird.until && day && FindPerch(head, 7f, Reach, 3f, out Vector3 next))
                    {
                        bird.goal = next;
                        bird.mood = Mood.Landing;
                        break;
                    }
                    if ((bird.goal - bird.at).sqrMagnitude < 4f)
                    {
                        if (!day)
                        {
                            bird.mood = Mood.Away;
                            return;
                        }
                        Vector2 round = Random.insideUnitCircle * Reach;
                        bird.goal = head + new Vector3(round.x, Random.Range(5f, 12f), round.y);
                    }
                    break;
                case Mood.Landing:
                    if (Scared(bird.goal, 3.5f, out _))
                    {
                        bird.goal = bird.at + Vector3.up * 5f + bird.speed;
                        bird.mood = Mood.Flying;
                        bird.until = Time.time + 2f;
                        break;
                    }
                    Vector3 left = bird.goal - bird.at;
                    if (left.sqrMagnitude < 0.02f)
                    {
                        bird.at = bird.goal;
                        bird.mood = Mood.Resting;
                        bird.turn = Quaternion.LookRotation(Vector3.ProjectOnPlane(bird.turn * Vector3.forward, Vector3.up).normalized + Vector3.forward * 0.001f);
                        bird.goal = bird.turn * Vector3.forward;
                        bird.until = Time.time + Random.Range(15f, 70f);
                        return;
                    }
                    break;
            }
            Fly(bird, bird.mood == Mood.Landing ? Mathf.Clamp((bird.goal - bird.at).magnitude * 1.6f, 0.6f, 6f) : 6f, 3.5f, delta);
            bird.spread = Mathf.MoveTowards(bird.spread, 1f, delta * 5f);
            bird.beat += delta * (bird.speed.y < -1f && bird.mood != Mood.Landing ? 8f : 26f);
            if ((bird.at - head).sqrMagnitude > 50f * 50f)
                (bird.mood, bird.until) = (Mood.Away, Time.time + Random.Range(0f, 3f));
        }

        // Steers to the goal and around what is in the way
        private static void Fly(Animal one, float fast, float agile, float delta)
        {
            Vector3 way = one.goal - one.at;
            if (Time.time > one.checkAt)
            {
                one.checkAt = Time.time + 0.15f;
                float ahead = Mathf.Min(Mathf.Max(one.speed.magnitude * 0.5f, 0.4f), way.magnitude - 0.15f);
                if (ahead > 0.05f && Physics.Raycast(one.at, one.speed.normalized, out RaycastHit hit, ahead, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                    one.speed = Vector3.Reflect(one.speed, hit.normal) * 0.5f + hit.normal + Vector3.up;
            }
            one.speed = Vector3.Lerp(one.speed, way.normalized * fast, 1f - Mathf.Exp(-delta * agile));
            one.at += one.speed * delta;
            if (one.speed.sqrMagnitude > 0.01f)
                one.turn = Quaternion.Slerp(one.turn, Quaternion.LookRotation(one.speed + Vector3.up * 0.001f), 1f - Mathf.Exp(-delta * 8f));
        }

        private void Butterfly(Animal one, Vector3 head, bool wanted, float delta)
        {
            if (one.mood == Mood.Away)
            {
                if (!wanted || Time.time < one.until || !FindPerch(head, 2.5f, 12f, 3f, out Vector3 spot))
                    return;
                one.at = spot + Vector3.up * Random.Range(0.5f, 1.8f);
                one.goal = one.at;
                one.size = 0f;
                one.mood = Mood.Flying;
            }
            bool leaving = !wanted || (one.at - head).sqrMagnitude > 17f * 17f;
            one.size = Mathf.MoveTowards(one.size, leaving ? 0f : 1f, delta);
            if (leaving && one.size <= 0f)
            {
                (one.mood, one.until) = (Mood.Away, Time.time + Random.Range(0f, 4f));
                return;
            }
            if (one.mood == Mood.Resting)
            {
                one.beat += delta * 2.5f;
                if (Time.time < one.until && !Scared(one.at, 0.7f, out _))
                    return;
                one.mood = Mood.Flying;
                one.goal = one.at + Vector3.up * 0.8f;
            }
            if ((one.goal - one.at).sqrMagnitude < 0.05f)
            {
                if (one.mood == Mood.Landing)
                {
                    (one.at, one.mood, one.until) = (one.goal, Mood.Resting, Time.time + Random.Range(3f, 10f));
                    one.turn = Quaternion.LookRotation(Vector3.ProjectOnPlane(one.turn * Vector3.forward, Vector3.up) + Vector3.forward * 0.001f);
                    return;
                }
                Vector3 next = one.at + new Vector3(Random.Range(-2f, 2f), 0f, Random.Range(-2f, 2f));
                if (Physics.Raycast(next + Vector3.up, Vector3.down, out RaycastHit hit, 6f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                {
                    bool land = Random.value < 0.25f && hit.normal.y > 0.7f && !InWater(hit.point);
                    one.goal = hit.point + Vector3.up * (land ? 0.02f : Random.Range(0.4f, 1.9f));
                    one.mood = land ? Mood.Landing : Mood.Flying;
                }
                else
                    one.goal = one.at + Random.insideUnitSphere;
            }
            Fly(one, one.mood == Mood.Landing ? 0.5f : 1.1f, 3f, delta);
            one.at += new Vector3(Mathf.Sin(Time.time * 7f + one.look), Mathf.Sin(Time.time * 11f + one.look * 3f) * 1.4f, Mathf.Cos(Time.time * 6f + one.look)) * (0.35f * delta);
            one.beat += delta * 32f;
        }

        private void Firefly(Animal fly, Vector3 head, bool wanted, float delta)
        {
            if (fly.mood == Mood.Away)
            {
                if (!wanted || Time.time < fly.until || !FindPerch(head, 2f, 11f, 3f, out Vector3 spot))
                    return;
                fly.goal = fly.at = spot + Vector3.up * Random.Range(0.3f, 2f);
                fly.size = 0f;
                fly.mood = Mood.Flying;
            }
            bool leaving = !wanted || (fly.at - head).sqrMagnitude > 18f * 18f;
            fly.size = Mathf.MoveTowards(fly.size, leaving ? 0f : 1f, delta * 0.7f);
            if (leaving && fly.size <= 0f)
            {
                (fly.mood, fly.until) = (Mood.Away, Time.time + Random.Range(0f, 3f));
                return;
            }
            if ((fly.at - fly.goal).sqrMagnitude < 0.04f || Time.time > fly.until)
            {
                fly.until = Time.time + Random.Range(3f, 6f);
                Vector3 next = fly.at + Random.insideUnitSphere * 1.5f;
                if (!Physics.Linecast(fly.at, next, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                    fly.goal = next;
            }
            fly.speed = Vector3.Lerp(fly.speed, (fly.goal - fly.at).normalized * 0.3f, 1f - Mathf.Exp(-delta * 1.5f));
            fly.at += fly.speed * delta;
            fly.beat += delta * fly.rate;
        }

        private void FindWater(Vector3 head)
        {
            waters.Clear();
            foreach (WaterVolume water in FindObjectsByType<WaterVolume>(FindObjectsSortMode.None))
                if (water.LiquidType == GorillaLocomotion.GTPlayer.LiquidType.Water && water.isStationary)
                    foreach (Collider part in water.volumeColliders)
                        if (part != null && part.bounds.SqrDistance(head) < Reach * Reach)
                        {
                            waters.Add(water);
                            break;
                        }
        }

        // A place in the water between its floor and its surface
        private static bool WaterSpot(WaterVolume water, Vector3 around, float reach, out Vector3 spot)
        {
            spot = around + Random.insideUnitSphere * reach;
            if (water == null || !water.GetSurfaceQueryForPoint(spot, out WaterVolume.SurfaceQuery query) || query.surfaceNormal.y < 0.9f)
                return false;
            float deep = query.maxDepth;
            if (Physics.Raycast(query.surfacePoint + Vector3.down * 0.02f, Vector3.down, out RaycastHit hit, deep, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                deep = hit.distance;
            if (deep < 0.5f)
                return false;
            spot.y = query.surfacePoint.y - Mathf.Min(Random.Range(0.25f, 0.85f) * deep, 3f);
            return Bounded(water, spot);
        }

        private void Swim(Animal one, Vector3 head, float delta)
        {
            if (one.mood == Mood.Away)
            {
                if (waters.Count == 0 || Time.time < one.until || searches <= 0)
                    return;
                searches--;
                WaterVolume water = waters[Random.Range(0, waters.Count)];
                if (!WaterSpot(water, new Vector3(head.x, head.y - 1f, head.z), 13f, out Vector3 spot) || (spot - head).sqrMagnitude < 4f)
                {
                    one.until = Time.time + 0.3f;
                    return;
                }
                (one.water, one.at, one.goal, one.size, one.mood) = (water, spot, spot, 0f, Mood.Flying);
                one.speed = Random.onUnitSphere * 0.1f;
            }
            bool leaving = one.water == null || !one.water.isActiveAndEnabled || (one.at - head).sqrMagnitude > Gone * Gone;
            one.size = Mathf.MoveTowards(one.size, leaving ? 0f : 0.8f + one.look * 0.12f, delta * 2f);
            if (leaving && one.size <= 0f)
            {
                one.mood = Mood.Away;
                return;
            }
            bool scared = Scared(one.at, 1.6f, out Vector3 from);
            if (Time.time > one.until || scared && one.rate < 2f || (one.goal - one.at).sqrMagnitude < 0.06f)
            {
                Vector3 around = scared ? one.at + (one.at - from).normalized * 3f : one.at;
                if (WaterSpot(one.water, around, 2.5f, out Vector3 next) && !Physics.Linecast(one.at, next, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                {
                    one.goal = next;
                    one.until = Time.time + Random.Range(2f, 6f);
                    one.rate = scared ? 4f : Random.Range(0.6f, 1.2f);
                }
                else
                    one.until = Time.time + 0.2f;
            }
            one.rate = Mathf.MoveTowards(one.rate, Mathf.Min(one.rate, 1f), delta);
            Vector3 way = one.goal - one.at;
            one.speed = Vector3.Lerp(one.speed, way.normalized * Mathf.Min(0.55f * one.rate, way.magnitude * 1.5f), 1f - Mathf.Exp(-delta * 2.5f));
            one.at += one.speed * delta;
            if (one.speed.sqrMagnitude > 0.0025f)
                one.turn = Quaternion.Slerp(one.turn, Quaternion.LookRotation(one.speed), 1f - Mathf.Exp(-delta * 4f));
            one.beat += delta * (4f + one.speed.magnitude * 22f);
        }

        #endregion

        #region How they look

        private void Make()
        {
            made = amount;
            foreach (Transform child in transform)
                Destroy(child.gameObject);
            block ??= new MaterialPropertyBlock();
            int many = amount + 1;
            birds = Herd("Birds", 5 * many, 4, BirdShape);
            butterflies = Herd("Butterflies", 5 * many, 5, ButterflyShape);
            fish = Herd("Fish", 8 * many, 3, FishShape);

            flies = new Animal[20 * many];
            glowPlaces = new Vector3[flies.Length * 4];
            glowColors = new Color[flies.Length * 4];
            Vector2[] uvs = new Vector2[flies.Length * 4];
            int[] triangles = new int[flies.Length * 6];
            for (int i = 0; i < flies.Length; i++)
            {
                flies[i] = new Animal { beat = Random.value * 10f, rate = Random.Range(0.7f, 1.4f) };
                for (int k = 0; k < 4; k++)
                    uvs[i * 4 + k] = new Vector2(k == 1 || k == 2 ? 1f : 0f, k > 1 ? 1f : 0f);
                for (int k = 0; k < 6; k++)
                    triangles[i * 6 + k] = i * 4 + (k < 3 ? new[] { 0, 2, 1 }[k] : new[] { 0, 3, 2 }[k - 3]);
            }
            (glowMesh, glow) = Show("Fireflies", glowPlaces, uvs, triangles, ToyKit.Painted);
        }

        private delegate void Shape(int look, ToyMesh body, ToyMesh wing);

        private Flock Herd(string title, int count, int looks, Shape shape)
        {
            Flock flock = new Flock { animals = new Animal[count], shapes = new Vector3[looks][] };
            Vector2[][] colors = new Vector2[looks][];
            for (int look = 0; look < looks; look++)
            {
                ToyMesh body = new ToyMesh(), wing = new ToyMesh();
                shape(look, body, wing);
                (Vector3[] bodyPlaces, Vector2[] bodyUvs) = body.Corners();
                (Vector3[] wingPlaces, Vector2[] wingUvs) = wing.Corners();
                int one = bodyPlaces.Length, two = wingPlaces.Length;
                flock.corners = one + two * 2;
                flock.parts = new float[flock.corners];
                flock.shapes[look] = new Vector3[flock.corners];
                colors[look] = new Vector2[flock.corners];
                for (int i = 0; i < flock.corners; i++)
                {
                    bool left = i >= one + two;
                    int at = i < one ? i : (i - one) % two;
                    Vector3 place = i < one ? bodyPlaces[at] : wingPlaces[at];
                    flock.parts[i] = i < one ? 0f : left ? -1f : 1f;
                    flock.shapes[look][i] = left ? new Vector3(-place.x, place.y, place.z) : place;
                    colors[look][i] = i < one ? bodyUvs[at] : wingUvs[at];
                }
            }
            ToyKit.Flush();
            int[] order = Weld(flock, colors);
            flock.places = new Vector3[count * flock.corners];
            Vector2[] uvs = new Vector2[flock.places.Length];
            int[] triangles = new int[count * order.Length];
            for (int i = 0; i < count; i++)
            {
                flock.animals[i] = new Animal { look = i % looks, beat = Random.value * 6f, until = Time.time + Random.value * 2f };
                colors[i % looks].CopyTo(uvs, i * flock.corners);
            }
            for (int i = 0; i < triangles.Length; i++)
                triangles[i] = i / order.Length * flock.corners + order[i % order.Length];
            (flock.mesh, flock.renderer) = Show(title, flock.places, uvs, triangles, ToyKit.Solid);
            return flock;
        }

        // Every corner is moved by hand each frame, so the ones that look the same in every color are only kept once
        private static int[] Weld(Flock flock, Vector2[][] colors)
        {
            Dictionary<string, int> known = new Dictionary<string, int>();
            List<int> kept = new List<int>();
            int[] order = new int[flock.corners];
            for (int i = 0; i < order.Length; i++)
            {
                Vector3 place = flock.shapes[0][i];
                string key = $"{place.x:0.00000} {place.y:0.00000} {place.z:0.00000} {flock.parts[i]}";
                foreach (Vector2[] look in colors)
                    key += $" {look[i].x:0.0000} {look[i].y:0.0000}";
                if (!known.TryGetValue(key, out order[i]))
                {
                    known[key] = order[i] = kept.Count;
                    kept.Add(i);
                }
            }
            flock.corners = kept.Count;
            flock.parts = kept.ConvertAll(i => flock.parts[i]).ToArray();
            for (int look = 0; look < colors.Length; look++)
            {
                Vector3[] shape = flock.shapes[look];
                Vector2[] color = colors[look];
                flock.shapes[look] = kept.ConvertAll(i => shape[i]).ToArray();
                colors[look] = kept.ConvertAll(i => color[i]).ToArray();
            }
            return order;
        }

        private (Mesh, MeshRenderer) Show(string title, Vector3[] places, Vector2[] uvs, int[] triangles, Material material)
        {
            Mesh mesh = new Mesh { name = "iiMenu_" + title, indexFormat = IndexFormat.UInt32 };
            mesh.MarkDynamic();
            mesh.SetVertices(places);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0, false);
            GameObject made = new GameObject(title);
            made.transform.SetParent(transform, false);
            made.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = made.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            OwnedAssets.Track(made, mesh);
            return (mesh, renderer);
        }

        private void Draw()
        {
            transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            transform.localScale = Vector3.one;
            Pose(birds, Kind.Bird);
            Pose(butterflies, Kind.Butterfly);
            Pose(fish, Kind.Fish);

            bool lit = false;
            Quaternion face = ToyPlayer.Camera.rotation;
            Vector3 right = face * Vector3.right, up = face * Vector3.up;
            for (int i = 0; i < flies.Length; i++)
            {
                Animal fly = flies[i];
                float shine = fly.mood == Mood.Away ? 0f : fly.size * Mathf.SmoothStep(0f, 1f, Mathf.Sin(fly.beat * 2f) * 1.4f);
                lit |= fly.mood != Mood.Away;
                Color color = Color.Lerp(new Color(0.75f, 1f, 0.25f, shine), new Color(1f, 1f, 0.55f, shine), shine * 0.3f);
                float size = 0.075f * (0.4f + 0.6f * shine);
                for (int k = 0; k < 4; k++)
                {
                    glowPlaces[i * 4 + k] = shine <= 0f ? Vector3.zero : fly.at + right * (k == 1 || k == 2 ? size : -size) + up * (k > 1 ? size : -size);
                    glowColors[i * 4 + k] = color;
                }
            }
            glow.enabled = lit;
            if (!lit)
                return;
            glowMesh.SetVertices(glowPlaces, 0, glowPlaces.Length, Quiet);
            glowMesh.SetColors(glowColors, 0, glowColors.Length, Quiet);
            glowMesh.bounds = new Bounds(ToyPlayer.Head, Vector3.one * 60f);
        }

        private enum Kind { Bird, Butterfly, Fish }

        private void Pose(Flock flock, Kind kind)
        {
            bool any = false, changed = false;
            for (int i = 0; i < flock.animals.Length; i++)
            {
                Animal one = flock.animals[i];
                any |= one.mood != Mood.Away;
                // One that sits still was already put there
                if (one.drawn == one.mood && (one.mood == Mood.Away || kind == Kind.Bird && one.mood == Mood.Resting && one.spread == 0f && one.drawnTurn == one.turn))
                    continue;
                // Half as often when they are too far away to tell
                if (one.drawn == one.mood && (one.at - ToyPlayer.Head).sqrMagnitude > 100f && (Time.frameCount + i & 1) == 0)
                    continue;
                changed = true;
                (one.drawn, one.drawnTurn) = (one.mood, one.turn);
                int start = i * flock.corners;
                if (one.mood == Mood.Away)
                {
                    for (int k = 0; k < flock.corners; k++)
                        flock.places[start + k] = Vector3.zero;
                    continue;
                }
                float flap = kind == Kind.Bird ? Mathf.Sin(one.beat) * 0.9f + 0.14f : one.mood == Mood.Resting ? 0.84f + 0.56f * Mathf.Sin(one.beat) : 0.26f + 1.08f * Mathf.Sin(one.beat);
                float late = Mathf.Cos(one.beat) * 0.38f, pivot = kind == Kind.Bird ? WingHeight : 0f;
                Vector3[] shape = flock.shapes[one.look];
                Vector3 right = one.turn * Vector3.right * one.size, up = one.turn * Vector3.up * one.size, ahead = one.turn * Vector3.forward * one.size;
                for (int k = 0; k < flock.corners; k++)
                {
                    Vector3 place = shape[k];
                    float side = flock.parts[k];
                    if (kind == Kind.Fish)
                        place.x += Mathf.Sin(one.beat + place.z * 22f) * 0.018f * Mathf.Clamp01(0.5f - place.z * 6f);
                    else if (side != 0f)
                    {
                        // The outer half of a bird's wing follows a moment later
                        float outward = Mathf.Abs(place.x), angle = flap + (kind == Kind.Bird ? late * Mathf.Clamp01(outward * 5f) : 0f), high = place.y - pivot;
                        float cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);
                        Vector3 open = new Vector3(side * (outward * cos - high * sin), pivot + outward * sin + high * cos, place.z);
                        place = kind == Kind.Bird ? Vector3.Lerp(new Vector3(side * (0.039f - outward * 0.1f), 0.082f + place.z * 0.5f - outward * 0.1f, 0.045f - outward * 0.62f), open, one.spread) : open;
                    }
                    ref Vector3 made = ref flock.places[start + k];
                    made.x = one.at.x + right.x * place.x + up.x * place.y + ahead.x * place.z;
                    made.y = one.at.y + right.y * place.x + up.y * place.y + ahead.y * place.z;
                    made.z = one.at.z + right.z * place.x + up.z * place.y + ahead.z * place.z;
                }
            }
            flock.renderer.enabled = any;
            if (!any)
                return;
            if (changed)
                flock.mesh.SetVertices(flock.places, 0, flock.places.Length, Quiet);
            flock.mesh.bounds = new Bounds(ToyPlayer.Head, Vector3.one * 110f);
            block.SetColor("_BaseColor", new Color(light, light, Mathf.Min(1f, light * 1.08f)) * 0.92f);
            flock.renderer.SetPropertyBlock(block);
        }

        // Sizes are in meters, they look along +Z and stand on 0
        private static void BirdShape(int look, ToyMesh body, ToyMesh wing)
        {
            Color32[] backs = { ToyKit.Rgb(58, 98, 168), ToyKit.Rgb(116, 84, 58), ToyKit.Rgb(54, 56, 66), ToyKit.Rgb(196, 62, 48) };
            Color32[] bellies = { ToyKit.Rgb(232, 168, 108), ToyKit.Rgb(216, 196, 164), ToyKit.Rgb(96, 100, 116), ToyKit.Rgb(232, 122, 86) };
            Color32 back = backs[look], belly = bellies[look], beak = ToyKit.Rgb(232, 176, 62), dark = ToyKit.Rgb(20, 18, 22);
            body.At(new Vector3(0f, 0.075f, 0f), new Vector3(-18f, 0f, 0f)).Ball(Vector3.zero, new Vector3(0.036f, 0.038f, 0.066f), back, 4, 7);
            body.At(new Vector3(0f, 0.066f, 0.012f), new Vector3(-18f, 0f, 0f)).Ball(Vector3.zero, new Vector3(0.033f, 0.034f, 0.056f), belly, 4, 7);
            body.At(new Vector3(0f, 0.118f, 0.058f)).Ball(Vector3.zero, new Vector3(0.027f, 0.026f, 0.029f), back, 4, 7);
            body.Tube(new Vector3(0f, -0.002f, 0.022f), new Vector3(0f, -0.006f, 0.05f), 0.008f, 0.0005f, beak, 5);
            body.Ball(new Vector3(0.021f, 0.006f, 0.014f), Vector3.one * 0.0055f, dark, 3, 5).Ball(new Vector3(-0.021f, 0.006f, 0.014f), Vector3.one * 0.0055f, dark, 3, 5);
            body.At(new Vector3(0f, 0.062f, -0.055f), new Vector3(-8f, 0f, 0f)).Box(new Vector3(0f, 0f, -0.04f), new Vector3(0.05f, 0.005f, 0.085f), back, 0.45f);
            body.At(Vector3.zero);
            for (int side = -1; side < 2; side += 2)
                body.Tube(new Vector3(side * 0.014f, 0.044f, 0f), new Vector3(side * 0.015f, 0.001f, 0.006f), 0.0025f, 0.002f, beak, 4).Box(new Vector3(side * 0.015f, 0.002f, 0.014f), new Vector3(0.012f, 0.003f, 0.024f), beak);
            wing.At(new Vector3(0f, WingHeight, 0f));
            Color32 tip = Color32.Lerp(back, dark, 0.45f);
            float[] near = { 0.02f, 0.085f, 0.15f, 0.2f }, front = { 0.036f, 0.046f, 0.03f, -0.004f }, rear = { -0.04f, -0.046f, -0.05f, -0.03f };
            for (int i = 0; i < 3; i++)
                wing.Quad(new Vector3(near[i], 0f, rear[i]), new Vector3(near[i], 0f, front[i]), new Vector3(near[i + 1], 0f, front[i + 1]), new Vector3(near[i + 1], 0f, rear[i + 1]), i < 1 ? back : tip);
        }

        private static void ButterflyShape(int look, ToyMesh body, ToyMesh wing)
        {
            Color32[] colors = { ToyKit.Rgb(244, 138, 32), ToyKit.Rgb(72, 148, 236), ToyKit.Rgb(250, 222, 84), ToyKit.Rgb(244, 244, 236), ToyKit.Rgb(206, 84, 168) };
            Color32 dark = ToyKit.Rgb(34, 26, 24), main = colors[look];
            body.Tube(new Vector3(0f, 0.004f, -0.02f), new Vector3(0f, 0.006f, 0.018f), 0.0022f, 0.0032f, dark, 5);
            for (int side = -1; side < 2; side += 2)
                body.Tube(new Vector3(0f, 0.006f, 0.018f), new Vector3(side * 0.009f, 0.014f, 0.031f), 0.0006f, 0.0006f, dark, 3, false, false);
            Fan(wing, dark, 1f, 0.0045f);
            Fan(wing, main, 0.8f, 0.005f);
            Fan(wing, main, 0.8f, 0.004f);
        }

        // Two rounded wings on one side
        private static void Fan(ToyMesh wing, Color32 color, float size, float height)
        {
            Vector2[] front = { new Vector2(0.002f, 0.012f), new Vector2(0.018f, 0.034f), new Vector2(0.04f, 0.04f), new Vector2(0.046f, 0.028f), new Vector2(0.036f, 0.006f), new Vector2(0.002f, 0f) };
            Vector2[] back = { new Vector2(0.002f, 0.002f), new Vector2(0.032f, 0.002f), new Vector2(0.034f, -0.014f), new Vector2(0.022f, -0.03f), new Vector2(0.01f, -0.026f), new Vector2(0.002f, -0.006f) };
            foreach (Vector2[] outline in new[] { front, back })
            {
                Vector2 middle = Vector2.zero;
                foreach (Vector2 point in outline)
                    middle += point / outline.Length;
                Vector3 At(Vector2 point)
                {
                    Vector2 small = middle + (point - middle) * size;
                    return new Vector3(small.x, height, small.y);
                }
                for (int i = 1; i + 1 < outline.Length; i++)
                    wing.Tri(At(outline[0]), At(outline[i]), At(outline[i + 1]), color);
            }
        }

        private static void FishShape(int look, ToyMesh body, ToyMesh wing)
        {
            Color32[] colors = { ToyKit.Rgb(246, 132, 40), ToyKit.Rgb(70, 152, 214), ToyKit.Rgb(236, 206, 78) };
            Color32 main = colors[look], light = Color32.Lerp(main, Color.white, 0.6f), dark = ToyKit.Rgb(22, 24, 30);
            body.Ball(Vector3.zero, new Vector3(0.018f, 0.034f, 0.07f), main, 5, 6).Ball(new Vector3(0f, -0.005f, 0.006f), new Vector3(0.0185f, 0.028f, 0.05f), light, 5, 6);
            Vector3 root = new Vector3(0f, 0f, -0.062f);
            body.Tri(root, new Vector3(0f, 0.04f, -0.112f), new Vector3(0f, 0.002f, -0.092f), main).Tri(root, new Vector3(0f, -0.002f, -0.092f), new Vector3(0f, -0.04f, -0.112f), main);
            body.Tri(new Vector3(0f, 0.03f, 0.024f), new Vector3(0f, 0.056f, -0.02f), new Vector3(0f, 0.024f, -0.034f), main);
            wing.Ball(new Vector3(0.0155f, 0.008f, 0.042f), Vector3.one * 0.0055f, dark, 3, 5);
            wing.Tri(new Vector3(0.016f, -0.006f, 0.018f), new Vector3(0.036f, -0.018f, -0.01f), new Vector3(0.016f, -0.016f, 0.004f), main);
        }

        #endregion
    }
}
