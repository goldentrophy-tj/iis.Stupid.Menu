/*
 * ii's Stupid Menu  Modules/Classes/Disasters/Earthquake.cs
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

using iiMenu.Modules.Classes.Making;
using iiMenu.Modules.Classes.Toys;
using System.Collections.Generic;
using UnityEngine;

namespace iiMenu.Modules.Classes.Disasters
{
    /// <summary>A small shake first, then the big one, then aftershocks for as long as it lasts. The ground breaks open and throws around who stands on it.</summary>
    public sealed class Earthquake : Disaster
    {
        private const float MainStart = 6.5f, AfterStart = 32f, AfterEvery = 19f, JoltEvery = 1.15f, CrackSeconds = 55f, CrackClose = 4f, CrackEarly = 2.5f, NodeStep = 0.25f;
        private const int FirstCracks = 6;

        private static readonly int crackId = Shader.PropertyToID("_Crack"), grow = Shader.PropertyToID("_Grow"), steps = Shader.PropertyToID("_Steps"), show = Shader.PropertyToID("_Show"), hop = Shader.PropertyToID("_Hop");
        private static readonly string[] jolts = { "quake_jolt1", "quake_jolt2", "quake_jolt3" }, openings = { "quake_crack1", "quake_crack2" }, falls = { "quake_fall1", "quake_fall2", "quake_fall3" }, hits = { "quake_stone1", "quake_stone2", "quake_stone3" };

        private sealed class Crack
        {
            public GameObject holder;
            public Mesh strip, stones;
            public Material hole, rubble;
            public readonly List<Vector3> path = new List<Vector3>();
            public float born, wide, deep, offset;
            public int middle, number;
        }

        private sealed class Stone
        {
            public Transform transform;
            public MeshRenderer renderer;
            public Vector3 speed, axis;
            public float spin, radius, floor, until;
            public int bounces;
        }

        private readonly List<Crack> cracks = new List<Crack>();
        private readonly DisasterMesh rubble = new DisasterMesh(0);
        private Stone[] stones;
        private DisasterSmoke dust;
        private DisasterLoop low, roar, rattle;
        private Vector3 rolled;
        private float before, dusty, floorAt, jumpAt, fallAt, puffAt;
        private bool grounded, made;
        private IEnumerator<int> making;
        private int nextCrack, nextStone;

        protected override float Rise => 1.5f;
        protected override float Fade => 8f;

        private static float Hump(float time, float from, float up, float down, float to) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, up, time)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(down, to, time)));

        private float AfterAt(int number) => AfterStart + number * AfterEvery + Roll(100 + number) * 6f;
        private bool BigOne(int number) => number % 4 == 3;

        private float After(int number, float time)
        {
            if (number < 0)
                return 0f;
            float start = AfterAt(number), lasts = BigOne(number) ? 12f : Roll(5000 + number, 6f, 10f);
            return Hump(time, start, start + lasts * 0.2f, start + lasts * 0.45f, start + lasts) * (BigOne(number) ? 0.95f : Roll(20000 + number, 0.35f, 0.7f));
        }

        /// <summary>How hard the ground shakes at a time, from 0 to 1.</summary>
        private float Power(float time)
        {
            int number = Mathf.FloorToInt((time - AfterStart) / AfterEvery);
            float power = Mathf.Max(0.3f * Hump(time, 0.3f, 1.4f, 2f, 5f), Hump(time, MainStart, 13f, 20f, 28f), Mathf.Max(After(number, time), After(number - 1, time)));
            return power * (0.88f + 0.12f * Drift(time * 0.7f, 1));
        }

        /// <summary>Less the further you are from the middle of it, and more with its strength.</summary>
        private float Felt => Life * strength * Mathf.Lerp(1f, 0.4f, Vector3.Distance(ToyPlayer.Head, spot) / (110f * size));

        private float CrackAt(int number) => number == 0 ? 1.6f : number < FirstCracks ? 7.8f + number * 2.1f : AfterAt(number - FirstCracks) + 1.5f;

        public override void Begin()
        {
            before = age;
            dusty = Power(age);
            dust = new DisasterSmoke(root, 110, 1.1f, 0.25f, 2.6f, 0.7f);
            stones = new Stone[DisasterFx.Quality == 0 ? 14 : DisasterFx.Quality == 1 ? 28 : 44];
            Mesh[] shapes = new Mesh[4];
            for (int i = 0; i < shapes.Length; i++)
                shapes[i] = Own(new DisasterMesh(40 + i).Rock(1f, i % 2 == 0 ? new Color32(92, 88, 82, 0) : new Color32(82, 69, 54, 0), 1, 0.4f).Build("QuakeStone"));
            for (int i = 0; i < stones.Length; i++)
            {
                MeshRenderer renderer = DisasterFx.Renderer("Stone", root, shapes[i % shapes.Length], DisasterFx.Solid);
                renderer.enabled = false;
                stones[i] = new Stone { transform = renderer.transform, renderer = renderer };
            }
            making = Making();
            nextCrack = Mathf.Max(0, FirstCracks - 1 + Mathf.FloorToInt((age - AfterStart - CrackSeconds - CrackClose) / AfterEvery));

            low = DisasterAudio.Loop("quake_low");
            low.muffle = 0.1f;
            roar = DisasterAudio.Loop("quake_roar");
            roar.muffle = 0.3f;
            rattle = DisasterAudio.Loop("quake_rattle");
            rattle.muffle = 0f;
            DisasterAudio.Warm(jolts);
            DisasterAudio.Warm(openings);
            DisasterAudio.Warm(falls);
            DisasterAudio.Warm(hits);
        }

        private static float Chance(float number)
        {
            number = Mathf.Repeat(number * 0.1031f, 1f);
            number *= number + 33.33f;
            number *= number + number;
            return Mathf.Repeat(number, 1f);
        }

        // The same as in DisasterCrack.shader
        private static float Jag(float at)
        {
            float number = Mathf.Floor(at);
            return Mathf.Lerp(Chance(number), Chance(number + 1f), at - number) - 0.5f;
        }

        private static bool Floor(Vector3 from, Vector3 down, float length, out RaycastHit hit) =>
            Physics.Raycast(from, down, out hit, length, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) && hit.normal.y > 0.6f;

        // Makes the cracks a little before they open, one small part each frame. A wall or an edge can leave no room for one, then it tries another place
        private IEnumerator<int> Making()
        {
            while (true)
            {
                while (age < CrackAt(nextCrack) - CrackEarly)
                    yield return 0;
                made = age > CrackAt(nextCrack) + CrackSeconds;
                for (int attempt = 0; attempt < 5 && !made; attempt++)
                    for (IEnumerator<int> parts = Open(nextCrack, 30000 + nextCrack * 1600 + attempt * 300, attempt == 4 ? 12 : 28); parts.MoveNext();)
                        yield return 0;
                nextCrack++;
            }
        }

        private IEnumerator<int> Open(int number, int roll, int least)
        {
            float big = Mathf.Sqrt(size), turn = heading + number * 137.5f + Roll(roll, -50f, 50f), far = number == 0 ? 3.5f : Roll(roll + 1, 4f, 26f);
            Vector3 start = Ground(spot + Quaternion.Euler(0f, number == 0 ? heading : turn, 0f) * Vector3.forward * (far * big), 6f);
            float yaw = heading + 90f + Roll(roll + 2, -38f, 38f), wanted = (number == 0 ? 9f : Roll(roll + 3, 11f, 20f)) * big, half = 1.05f * big;
            Crack crack = new Crack { number = number, born = CrackAt(number), wide = (number == 0 ? 0.13f : Roll(roll + 4, 0.2f, 0.36f)) * big, deep = 1.1f * big, offset = Mathf.Floor(Roll(roll + 5) * 300f) + 50f };
            List<Vector3> points = new List<Vector3>(), normals = new List<Vector3>();
            Vector3[] five = new Vector3[5], five2 = new Vector3[5];
            int each = Mathf.CeilToInt(wanted * 0.5f / NodeStep);

            // One half backwards, then the other one, so the lists go from end to end. It stops at walls and edges
            for (int way = -1; way <= 1; way += 2)
            {
                Vector3 at = start;
                float angle = yaw;
                for (int i = way < 0 ? 0 : 1; i <= each; i++)
                {
                    Vector3 along = Quaternion.Euler(0f, angle, 0f) * Vector3.forward, next = i == 0 ? at : at + along * (way * NodeStep);
                    if (i > 0 && Physics.Raycast(at + Vector3.up * 0.4f, next - at, 0.6f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) || !Floor(next + Vector3.up * 0.7f, Vector3.down, 1.5f, out RaycastHit middle))
                        break;
                    Vector3 side = Vector3.Cross(middle.normal, along).normalized;
                    bool whole = true;
                    for (int j = 0; j < 5 && whole; j++)
                    {
                        whole = Floor(middle.point + side * ((j - 2) * 0.5f * half) + middle.normal * 0.5f, -middle.normal, 0.95f, out RaycastHit hit);
                        (five[j], five2[j]) = (hit.point + hit.normal * 0.022f, hit.normal);
                    }
                    if (!whole)
                        break;
                    at = middle.point;
                    if (way < 0)
                    {
                        points.InsertRange(0, five);
                        normals.InsertRange(0, five2);
                        crack.middle++;
                    }
                    else
                    {
                        points.AddRange(five);
                        normals.AddRange(five2);
                    }
                    if (i % 3 == 0)
                        yield return 0;
                    angle += Roll(roll + 150 + (i + 1) * way, -9f, 9f);
                }
            }
            crack.middle--;
            int count = points.Count / 5;
            if (count < least || crack.middle < 4 || count - crack.middle < 5)
                yield break;

            List<Vector4> tangents = new List<Vector4>();
            List<Vector3> uvs = new List<Vector3>();
            int[] triangles = new int[(count - 1) * 24];
            int corner = 0;
            rubble.Restart(roll);
            for (int i = 0; i < count; i++)
            {
                Vector3 along = (points[Mathf.Min(i + 1, count - 1) * 5 + 2] - points[Mathf.Max(i - 1, 0) * 5 + 2]).normalized, middle = points[i * 5 + 2], up = normals[i * 5 + 2];
                float metres = (i - crack.middle) * NodeStep, end = i < crack.middle ? -metres / (crack.middle * NodeStep) : i > crack.middle ? metres / ((count - 1 - crack.middle) * NodeStep) : 0f;
                crack.path.Add(middle);
                for (int j = 0; j < 5; j++)
                {
                    tangents.Add(new Vector4(along.x, along.y, along.z, 1f));
                    uvs.Add(new Vector3(metres, (j - 2) * 0.5f * half, end));
                    if (i == count - 1 || j == 4)
                        continue;
                    int a = i * 5 + j;
                    (triangles[corner++], triangles[corner++], triangles[corner++], triangles[corner++], triangles[corner++], triangles[corner++]) = (a, a + 5, a + 1, a + 1, a + 5, a + 6);
                }
                if (i % 2 != 0)
                    continue;
                yield return 0;
                Edge(rubble, crack, middle, along, Vector3.Cross(up, along).normalized, up, metres, end);
            }
            yield return 0;
            crack.strip = new Mesh { name = "iiMenu_Crack" };
            crack.strip.SetVertices(points);
            crack.strip.SetNormals(normals);
            crack.strip.SetTangents(tangents);
            crack.strip.SetUVs(0, uvs);
            crack.strip.SetTriangles(triangles, 0);
            crack.stones = rubble.Build("Rubble");
            crack.holder = new GameObject("Crack");
            crack.holder.transform.SetParent(root, false);
            crack.hole = DisasterFx.Make("DisasterCrack");
            crack.hole.SetFloat(steps, DisasterFx.Quality == 0 ? 8f : DisasterFx.Quality == 1 ? 12f : 16f);
            crack.rubble = DisasterFx.Make("DisasterRubble");
            crack.rubble.SetFloat(hop, 0.9f * big);
            DisasterFx.Renderer("Hole", crack.holder.transform, crack.strip, crack.hole);
            DisasterFx.Renderer("Rubble", crack.holder.transform, crack.stones, crack.rubble);
            cracks.Add(crack);
            made = true;
        }

        // Broken pieces of the top layer that stand up along both edges, and crumbs around them
        private static void Edge(DisasterMesh mesh, Crack crack, Vector3 middle, Vector3 along, Vector3 side, Vector3 up, float metres, float end)
        {
            float open = Mathf.Sqrt(Mathf.Clamp01(1f - end * end));
            if (open < 0.25f)
                return;
            Color32 crust = new Color32(84, 82, 78, 0), soil = new Color32(80, 66, 51, 0);
            for (int i = 0; i < 9; i++)
            {
                bool right = mesh.Next(0f, 1f) > 0.5f, slab = i < 2;
                float shift = mesh.Next(-1f, 1f) * NodeStep, at = metres + shift + crack.offset;
                float wide = crack.wide * open * (0.95f + Jag(at * 1.3f + 40f) * 0.9f), line = Jag(at * 0.9f) * 0.55f + Jag(at * 3.1f) * 0.16f;
                float away = wide + (slab ? mesh.Next(-0.01f, 0.07f) : mesh.Next(0f, 1f) * mesh.Next(0.05f, 0.5f)), tilt = mesh.Next(10f, 32f), radius = slab ? mesh.Next(0.04f, 0.13f) * (0.4f + open * crack.wide * 2.4f) : mesh.Next(0.012f, 0.045f);
                Vector3 place = middle + along * shift + side * (line + (right ? away : -away)) + up * (slab ? radius * (Mathf.Sin(tilt * Mathf.Deg2Rad) - 0.25f) : radius * 0.3f);
                mesh.Piece(place.x, place.y, place.z, end);
                Quaternion lie = Quaternion.LookRotation(along, up);
                if (slab)
                    mesh.At(place, lie * Quaternion.Euler(mesh.Next(-14f, 14f), mesh.Next(-35f, 35f), right ? -tilt : tilt)).Box(new Vector3(radius * 2f, radius * 0.6f, radius * mesh.Next(1.8f, 3.4f)), i == 0 ? soil : crust, radius * 0.36f);
                else
                    mesh.At(place, lie * Quaternion.Euler(0f, mesh.Next(0f, 360f), 0f)).Rock(radius, i % 3 == 0 ? crust : soil, 0, 0.4f);
            }
        }

        private void Shut(Crack crack)
        {
            DisasterFx.Forget(crack.hole);
            DisasterFx.Forget(crack.rubble);
            Object.Destroy(crack.strip);
            Object.Destroy(crack.stones);
            Object.Destroy(crack.holder);
        }

        public override void Tick(float delta)
        {
            float power = Power(age), life = Life, near = power * life, head = ToyPlayer.Scale;
            dusty = Mathf.MoveTowards(dusty, power, delta * (power > dusty ? 0.25f : 0.05f));
            making.MoveNext();
            float ending = Ease(0.01f, 5f);
            for (int i = cracks.Count - 1; i >= 0; i--)
            {
                Crack crack = cracks[i];
                float old = age - crack.born, shut = (1f - Mathf.SmoothStep(0f, 1f, (old - CrackSeconds) / CrackClose)) * ending;
                if (old > CrackSeconds + CrackClose)
                {
                    Shut(crack);
                    cracks.RemoveAt(i);
                    continue;
                }
                crack.hole.SetVector(crackId, new Vector4(crack.wide, crack.deep, shut * Mathf.SmoothStep(0.35f, 1f, old / 3.5f), crack.offset));
                float grown = 1f - Mathf.Pow(1f - Mathf.Clamp01(old / 2.2f), 2f);
                crack.hole.SetFloat(grow, grown);
                crack.rubble.SetFloat(grow, grown);
                crack.rubble.SetFloat(show, shut);
                if (before < crack.born && old >= 0f && old < 1f)
                    DisasterAudio.Play(openings[crack.number % 2], crack.path[crack.middle], 0.9f, near: 6f, far: 70f);
                if (old > 0f && old < 2.2f && age > puffAt)
                    Puff(On(crack, grown), 0.7f);
            }

            if (Time.time > floorAt)
            {
                floorAt = Time.time + 0.04f;
                grounded = Physics.Raycast(ToyPlayer.Head, Vector3.down, 0.95f * head, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore);
            }
            float felt = Felt;
            if (grounded)
                DisasterPlayer.Shake(ToyPlayer.Head, 0.55f * power * Mathf.Min(felt, 1.5f), 1f);
            int slot = Mathf.FloorToInt(age / JoltEvery);
            for (int i = slot - 1; i <= slot; i++)
                Jolt(i, felt);
            before = age;

            low.volume = Mathf.Clamp01(near * 1.5f + 0.1f * life);
            low.pitch = 0.9f + 0.15f * power;
            roar.volume = Mathf.Clamp01(near * near * 1.1f + near * 0.15f);
            roar.pitch = 0.85f + 0.2f * power;
            rattle.volume = Mathf.Clamp01(near * 0.9f - 0.12f) * 0.7f;
            Move(delta);
            if (near < 0.12f)
                return;
            if (age > jumpAt && cracks.Count > 0)
            {
                jumpAt = age + Random.Range(0.1f, 0.3f) / near;
                Crack crack = cracks[Random.Range(0, cracks.Count)];
                if (age > crack.born)
                    Throw(On(crack, Mathf.Clamp01((age - crack.born) / 2.2f)), Random.insideUnitSphere * 1.3f + Vector3.up * Random.Range(1.5f, 2f + 3f * near), Random.Range(0.02f, 0.08f) * Mathf.Sqrt(size), false);
            }
            if (age > fallAt && near > 0.25f)
            {
                fallAt = age + Random.Range(0.25f, 0.7f) / near;
                Crumble(near);
            }
            if (age > puffAt)
            {
                puffAt = age + 0.13f / near;
                Vector2 around = Random.insideUnitCircle * 11f;
                if (Floor(ToyPlayer.Head + new Vector3(around.x, 2f, around.y), Vector3.down, 9f, out RaycastHit hit))
                    Puff(hit.point, 0.3f + 0.4f * near);
            }
        }

        private static Vector3 On(Crack crack, float grown)
        {
            int reach = Mathf.RoundToInt((Random.value < 0.5f ? -crack.middle : crack.path.Count - 1 - crack.middle) * grown * Random.value);
            return crack.path[Mathf.Clamp(crack.middle + reach, 0, crack.path.Count - 1)];
        }

        private void Puff(Vector3 place, float thick)
        {
            puffAt = Mathf.Max(puffAt, age + 0.06f);
            Vector2 way = Random.insideUnitCircle;
            dust.Puff(place + Vector3.up * 0.15f, new Vector3(way.x, Random.Range(0.5f, 1.3f), way.y), new Color(0.52f, 0.5f, 0.46f, 0.95f * thick), Random.Range(0.6f, 1.5f), Random.Range(1.8f, 3.6f));
        }

        // The time of a jolt is the same for everyone, and only who stands on the ground is thrown
        private void Jolt(int number, float felt)
        {
            if (number < 0)
                return;
            float time = (number + 0.1f + Roll(60000 + number) * 0.8f) * JoltEvery;
            if (time <= before || time > age)
                return;
            float power = Power(time);
            if (power < 0.16f || Roll(90000 + number) > 0.25f + power * 0.55f)
                return;
            float turn = Roll(120000 + number) * 360f;
            Vector3 way = Quaternion.Euler(0f, turn, 0f) * Vector3.forward;
            DisasterAudio.Play(jolts[(int)(Roll(150000 + number) * 2.99f)], ToyPlayer.Head - way * 5f + Vector3.down, power * Life, Random.Range(0.72f, 0.9f), near: 8f, far: 60f);
            if (!grounded || felt < 0.02f)
                return;
            DisasterPlayer.Shake(ToyPlayer.Head, (0.3f + 0.8f * power) * Mathf.Min(felt, 1.5f), 1f);
            DisasterPlayer.Kick((way * (1f + 4.5f * power) + Vector3.up * (1.2f + 2.3f * power)) * felt, 0.1f + 0.4f * power);
            if (DisasterPlayer.Ragdolls && DisasterPlayer.Moves && power * felt > 0.8f)
                ToyPlayer.Fall(1.2f);
        }

        /// <summary>How fast the ground itself moves.</summary>
        private Vector3 Rolling(float time)
        {
            float Wave(float turns, int channel) => Mathf.Sin(Mathf.Repeat(time * turns, 1f) * Mathf.PI * 2f + Roll(300 + channel) * 6.28f);
            Vector3 along = Facing, side = new Vector3(along.z, 0f, -along.x);
            return (along * (1.5f * Wave(0.8f, 0) + 0.7f * Wave(1.9f, 1)) + side * (0.8f * Wave(1.1f, 2) + 0.45f * Wave(2.7f, 3)) + Vector3.up * (0.35f * Wave(1.6f, 4))) * Power(time);
        }

        // Only what the ground changed since the last step is added, so all of it adds up to nothing and the steps can have any length
        public override Vector3 Push(Vector3 velocity, float delta)
        {
            Vector3 now = Rolling(age) * Felt;
            if (grounded)
                velocity += now - rolled;
            rolled = now;
            if (grounded && Power(age) * Felt > 0.8f && Drift(age * 0.5f, 2) > 0.25f)
                DisasterPlayer.Slip(0.08f);
            return velocity;
        }

        // Looks for a ceiling above, or for a cliff or wall next to you, and lets stones fall from it
        private void Crumble(float power)
        {
            Vector2 around = Random.insideUnitCircle * 6f;
            Vector3 head = ToyPlayer.Head, from = head + new Vector3(around.x, 0.3f, around.y), place;
            if (Physics.Raycast(from, Vector3.up, out RaycastHit roof, 16f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                place = roof.point + Vector3.down * 0.15f;
            else
            {
                Vector3 way = new Vector3(around.x, 0f, around.y).normalized;
                if (!Physics.Raycast(head + Vector3.up * Random.Range(2f, 7f), way, out RaycastHit wall, 22f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                    return;
                place = wall.point + wall.normal * 0.25f;
            }
            dust.Puff(place, Vector3.down * 1.2f, new Color(0.52f, 0.5f, 0.46f, 0.35f + 0.55f * power), Random.Range(0.6f, 1.2f), Random.Range(1.4f, 2.4f));
            int count = Random.Range(1, 2 + Mathf.RoundToInt(3f * power));
            for (int i = 0; i < count; i++)
                Throw(place + Random.insideUnitSphere * 0.25f, Random.insideUnitSphere * 0.7f, Random.Range(0.025f, 0.12f) * Mathf.Sqrt(size), i == 0);
            if (Random.value < 0.4f)
                DisasterAudio.Play(falls[Random.Range(0, falls.Length)], place, 0.75f * power, near: 4f, far: 40f);
        }

        private void Throw(Vector3 place, Vector3 speed, float radius, bool loud)
        {
            Stone stone = stones[nextStone++ % stones.Length];
            // Where it is on top of its way is over where it lands, near enough for a pebble
            Vector3 top = place + new Vector3(speed.x, 0f, speed.z) * (Mathf.Max(speed.y, 0f) / 5f + 0.1f) + Vector3.up * 0.3f;
            if (!Physics.Raycast(top, Vector3.down, out RaycastHit hit, 30f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                return;
            (stone.speed, stone.axis, stone.spin, stone.radius, stone.floor, stone.bounces, stone.until) = (speed, Random.onUnitSphere, Random.Range(200f, 700f), radius, hit.point.y + radius * 0.5f, loud ? 0 : 1, age + 7f);
            stone.transform.SetPositionAndRotation(place, Random.rotation);
            stone.transform.localScale = Vector3.one * radius;
            stone.renderer.enabled = true;
        }

        private void Move(float delta)
        {
            foreach (Stone stone in stones)
            {
                if (!stone.renderer.enabled)
                    continue;
                float left = stone.until - age;
                if (left <= 0f)
                    stone.renderer.enabled = false;
                else if (left < 1f)
                    stone.transform.localScale = Vector3.one * (stone.radius * left);
                if (stone.spin == 0f)
                    continue;
                stone.speed.y -= 9.8f * delta;
                Vector3 place = stone.transform.position + stone.speed * delta;
                if (place.y < stone.floor && stone.speed.y < 0f)
                {
                    place.y = stone.floor;
                    if (stone.bounces == 0)
                    {
                        Puff(place, 0.4f);
                        DisasterAudio.Play(hits[Random.Range(0, hits.Length)], place, Mathf.Clamp01(stone.radius * 6f), near: 2f, far: 22f);
                    }
                    stone.speed = Vector3.Scale(stone.speed, new Vector3(0.55f, -0.3f, 0.55f));
                    stone.spin = ++stone.bounces > 3 ? 0f : stone.spin * 0.6f;
                }
                stone.transform.position = place;
                stone.transform.Rotate(stone.axis, stone.spin * delta, Space.World);
            }
        }

        public override void Paint(DisasterMood mood)
        {
            float thick = dusty * Life;
            mood.AddHaze(new Color32(150, 140, 125, 255), 0.004f * thick);
            mood.AddDark(0.16f * thick, new Color32(240, 232, 218, 255));
        }

        public override void End()
        {
            low.End();
            roar.End();
            rattle.End();
            dust.End();
            foreach (Crack crack in cracks)
                Shut(crack);
            cracks.Clear();
        }
    }
}
