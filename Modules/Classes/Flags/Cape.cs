/*
 * ii's Stupid Menu  Modules/Classes/Flags/Cape.cs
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

using iiMenu.Modules.Classes.Phone;
using iiMenu.Modules.Classes.Toys;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Flags
{
    /// <summary>A piece of cloth that hangs from someone's shoulders. Sizes are for a player of normal size.</summary>
    public sealed class Cape
    {
        private const int Across = 9, Down = 12, Points = Across * Down, Fine = 3;
        private const int FineAcross = (Across - 1) * Fine + 1, FineDown = (Down - 1) * Fine + 1;
        private const float Gap = 0.02f, Fastest = 6.5f;
        private static readonly int flags = Shader.PropertyToID("_Flags");
        private static readonly string[] bones = { "rig/body_pivot/shoulder.L/upper_arm.L", "rig/body_pivot/shoulder.L/upper_arm.L/forearm.L", "rig/hand.L", "rig/body_pivot/shoulder.R/upper_arm.R", "rig/body_pivot/shoulder.R/upper_arm.R/forearm.R", "rig/hand.R", "rig/head", "rig/body_pivot/body" };
        private static Vector4[] curve;
        private static Vector2[] uvs;
        private static int[] triangles;

        private struct Thread
        {
            public int one, two;
            public float rest, first, second;
        }

        private readonly Transform root;
        private readonly Mesh mesh;
        private readonly MeshRenderer renderer;
        private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        private readonly Vector3[] now = new Vector3[Points], before = new Vector3[Points], normals = new Vector3[Points];
        private readonly Vector3[] half = new Vector3[FineAcross * Down], fine = new Vector3[FineAcross * FineDown], fineNormals = new Vector3[FineAcross * FineDown];
        private readonly Transform[] parts = new Transform[bones.Length];
        private readonly Vector3[] joints = new Vector3[bones.Length];
        private Thread[] threads;
        private VRRig rig;
        private Vector3 position;
        private Quaternion rotation;
        private float scale, aspect, seed;
        private Texture picture;
        private bool fresh = true;

        public Cape()
        {
            Prepare();
            GameObject holder = new GameObject("iiMenu_Cape");
            root = holder.transform;
            root.SetParent(ToyWorld.Root, false);
            mesh = new Mesh { name = "iiMenu_Cape", vertices = fine, normals = fineNormals, uv = uvs, triangles = triangles };
            mesh.MarkDynamic();
            holder.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = holder.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            seed = UnityEngine.Random.value * 50f;
        }

        public void Remove()
        {
            Object.Destroy(mesh);
            if (root != null)
                Object.Destroy(root.gameObject);
        }

        private static void Prepare()
        {
            if (curve != null)
                return;
            curve = new Vector4[Fine];
            for (int i = 0; i < Fine; i++)
            {
                float t = i / (float)Fine;
                curve[i] = new Vector4(-t + 2f * t * t - t * t * t, 2f - 5f * t * t + 3f * t * t * t, t + 4f * t * t - 3f * t * t * t, t * t * t - t * t) * 0.5f;
            }
            uvs = new Vector2[FineAcross * FineDown];
            for (int i = 0; i < uvs.Length; i++)
                uvs[i] = new Vector2(i % FineAcross / (FineAcross - 1f), 1f - i / FineAcross / (FineDown - 1f));
            triangles = new int[(FineAcross - 1) * (FineDown - 1) * 6];
            for (int i = 0, next = 0; i < (FineAcross - 1) * (FineDown - 1); i++)
            {
                int corner = i / (FineAcross - 1) * FineAcross + i % (FineAcross - 1);
                foreach (int step in new[] { 0, 1, FineAcross, 1, FineAcross + 1, FineAcross })
                    triangles[next++] = corner + step;
            }
        }

        private float Long => aspect < 1f ? 0.44f / aspect : 0.56f / aspect;
        private float HalfWide(int row) => Mathf.Lerp(0.195f, aspect < 1f ? 0.28f : 0.34f, row / (Down - 1f));

        // Around the back of the neck and out over the shoulders
        private static Vector3 Pin(int column)
        {
            float side = column / (Across - 1f) * 2f - 1f, out2 = side * side;
            return new Vector3(side * 0.185f, 0.345f + 0.065f * out2, -0.155f + 0.105f * out2);
        }

        private void Hang()
        {
            for (int i = 0; i < Points; i++)
            {
                Vector3 pin = Pin(i % Across);
                int row = i / Across;
                pin.x *= HalfWide(row) / HalfWide(0);
                now[i] = before[i] = position + rotation * (pin + new Vector3(0f, -Long * row / (Down - 1f), row == 0 ? 0f : -0.07f)) * scale;
            }
        }

        public void Update(VRRig wearer, FlagKind kind, float delta, float away)
        {
            PhoneMount.Waist(wearer, out Vector3 place, out Quaternion turn, out float size);
            if (size < 0.001f || kind == null)
                return;
            if (rig != wearer)
            {
                rig = wearer;
                for (int i = 0; i < bones.Length; i++)
                    parts[i] = wearer.transform.Find(bones[i]);
                fresh = true;
            }
            if (fresh || size != scale || kind.aspect != aspect)
            {
                (position, rotation, scale, aspect) = (place, turn, size, kind.aspect);
                Hang();
                Weave();
                fresh = false;
            }
            if (picture != kind.picture)
            {
                picture = kind.picture;
                block.SetTexture(flags, picture);
                renderer.SetPropertyBlock(block);
            }
            renderer.sharedMaterial = ArtStore.Material;

            // Out of sight, or after a teleport, it only comes along
            bool carried = (place - position).magnitude > 2.5f * scale || delta > 0.2f;
            if (carried || !renderer.isVisible && away > 0f)
            {
                Quaternion change = turn * Quaternion.Inverse(rotation);
                for (int i = 0; i < Points; i++)
                    now[i] = before[i] = place + change * (now[i] - position);
                (position, rotation) = (place, turn);
                Draw();
                return;
            }

            FindJoints(wearer);
            float ground = Physics.Raycast(place, Vector3.down, out RaycastHit hit, 1.5f * scale, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) ? hit.point.y + Gap * scale : float.NegativeInfinity;
            Vector3 wind = PoleFlag.Wind(place, FlagMod.WindStrength * 0.35f, Time.time) * scale;
            int steps = Mathf.Clamp(Mathf.RoundToInt(delta * 80f), 1, away > 10f ? 1 : 3);
            float step = delta / steps;

            // Faster than this the cape rides along, or it would stand straight out at every jump
            Vector3 moved = place - position, ride = moved - Vector3.ClampMagnitude(moved, Fastest * scale * delta), from = position + ride;
            Quaternion spin = turn * Quaternion.Inverse(rotation);
            spin = Quaternion.Slerp(Quaternion.identity, spin, Mathf.Lerp(0.3f, 1f, Quaternion.Angle(rotation, turn) / delta / 700f));
            Quaternion fromTurn = spin * rotation;
            for (int i = 0; i < Points; i++)
            {
                now[i] = from + spin * (now[i] - position);
                before[i] = from + spin * (before[i] - position);
            }
            for (int i = 1; i <= steps; i++)
                Step(Vector3.Lerp(from, place, i / (float)steps), Quaternion.Slerp(fromTurn, turn, i / (float)steps), step, wind, ground, away > 10f ? 3 : 6);
            (position, rotation) = (place, turn);
            Draw();
        }

        private void FindJoints(VRRig wearer)
        {
            Transform body = parts[bones.Length - 1];
            for (int i = 0; i < bones.Length - 1; i++)
                joints[i] = body == null || parts[i] == null ? Vector3.zero : Quaternion.Inverse(body.rotation) * (parts[i].position - body.position) / Mathf.Max(wearer.scaleFactor, 0.001f);
        }

        private void Step(Vector3 place, Quaternion turn, float step, Vector3 wind, float ground, int rounds)
        {
            FindNormals(now, normals, Across, Down);
            float drag = Mathf.Exp(-0.9f * step);
            Vector3 fall = Vector3.down * (9.81f * scale);
            for (int i = 0; i < Points; i++)
            {
                if (i < Across)
                {
                    now[i] = before[i] = place + turn * Pin(i) * scale;
                    continue;
                }
                Vector3 speed = Vector3.ClampMagnitude((now[i] - before[i]) / step, 14f * scale);
                float gust = 0.35f + 1.3f * Mathf.PerlinNoise(seed + Time.time * 1.6f + i / Across * 0.22f, i % Across * 0.35f);
                Vector3 air = wind * gust - speed;
                speed = speed * drag + (fall + normals[i] * (Vector3.Dot(air, normals[i]) * 4.2f) + air * 0.5f) * step;
                before[i] = now[i];
                now[i] += speed * step;
            }

            for (int round = 0; round < rounds; round++)
            {
                for (int i = 0; i < threads.Length; i++)
                    Pull(threads[i]);
                if (round % 3 == 1)
                    Collide(place, turn, ground);
            }
            // Keeps it from stretching like rubber when everything else was not enough
            float down = Long / (Down - 1f) * scale;
            for (int i = Across; i < Points; i++)
            {
                Vector3 pin = now[i % Across];
                now[i] = pin + Vector3.ClampMagnitude(now[i] - pin, down * (i / Across) * 1.12f);
            }
            Collide(place, turn, ground);
        }

        // Plain numbers, because this runs thousands of times a frame
        private void Pull(in Thread thread)
        {
            ref Vector3 one = ref now[thread.one], two = ref now[thread.two];
            float x = two.x - one.x, y = two.y - one.y, z = two.z - one.z, length = (float)Math.Sqrt(x * x + y * y + z * z);
            if (length < 1e-6f)
                return;
            float fix = (length - thread.rest) / length, first = fix * thread.first, second = fix * thread.second;
            one.x += x * first;
            one.y += y * first;
            one.z += z * first;
            two.x -= x * second;
            two.y -= y * second;
            two.z -= z * second;
        }

        private void Weave()
        {
            List<Thread> made = new List<Thread>();
            void Tie(int one, int two, float rest, float strength)
            {
                if (two >= Across)
                    made.Add(new Thread { one = one, two = two, rest = rest, first = one < Across ? 0f : strength * 0.5f, second = one < Across ? strength : strength * 0.5f });
            }
            float down = Long / (Down - 1f) * scale;
            for (int i = 0; i < Points; i++)
            {
                int x = i % Across, y = i / Across;
                float wide = HalfWide(y) * 2f / (Across - 1f) * scale, slant = Mathf.Sqrt(wide * wide + down * down);
                if (x + 1 < Across)
                    Tie(i, i + 1, wide, 1f);
                if (y + 1 < Down)
                {
                    Tie(i, i + Across, down, 1f);
                    if (x + 1 < Across)
                        Tie(i, i + Across + 1, slant, 0.5f);
                    if (x > 0)
                        Tie(i, i + Across - 1, slant, 0.5f);
                }
                if (x + 2 < Across)
                    Tie(i, i + 2, wide * 2f, 0.05f);
                if (y + 2 < Down)
                    Tie(i, i + Across * 2, down * 2f, 0.08f);
            }
            threads = made.ToArray();
        }

        private void Collide(Vector3 place, Quaternion turn, float ground)
        {
            Quaternion back = Quaternion.Inverse(turn);
            for (int i = Across; i < Points; i++)
            {
                Vector3 point = back * (now[i] - place) / scale, start = point;
                Out(ref point, new Vector3(0f, 0.04f, -0.055f), new Vector3(0f, 0.2f, -0.05f), 0.16f);
                Out(ref point, new Vector3(-0.07f, 0.28f, -0.035f), new Vector3(0.07f, 0.28f, -0.035f), 0.125f);
                if (joints[6] != Vector3.zero)
                    Out(ref point, joints[6], joints[6], 0.14f);
                for (int side = 0; side < 6; side += 3)
                    if (joints[side] != Vector3.zero)
                    {
                        Out(ref point, joints[side], joints[side + 1], 0.09f);
                        Out(ref point, joints[side + 1], joints[side + 2], 0.08f);
                    }
                // The body is between the cape and the chest, so nothing may go around to the front
                if (point.z > 0.05f)
                    point.z = 0.05f;
                if (point != start)
                {
                    now[i] = place + turn * point * scale;
                    before[i] = Vector3.Lerp(before[i], now[i], 0.15f);
                }
                if (now[i].y < ground)
                {
                    now[i].y = ground;
                    before[i] = Vector3.Lerp(before[i], now[i], 0.5f);
                }
            }
        }

        private static void Out(ref Vector3 point, Vector3 from, Vector3 to, float thick)
        {
            thick += Gap;
            float wayX = to.x - from.x, wayY = to.y - from.y, wayZ = to.z - from.z, x = point.x - from.x, y = point.y - from.y, z = point.z - from.z;
            float length = wayX * wayX + wayY * wayY + wayZ * wayZ, along = length < 1e-6f ? 0f : (x * wayX + y * wayY + z * wayZ) / length;
            along = along < 0f ? 0f : along > 1f ? 1f : along;
            x -= wayX * along;
            y -= wayY * along;
            z -= wayZ * along;
            float distance = x * x + y * y + z * z;
            if (distance >= thick * thick || distance < 1e-8f)
                return;
            float push = thick / (float)Math.Sqrt(distance) - 1f;
            point.x += x * push;
            point.y += y * push;
            point.z += z * push;
        }

        private static void FindNormals(Vector3[] points, Vector3[] into, int across, int down)
        {
            for (int y = 0; y < down; y++)
                for (int x = 0; x < across; x++)
                {
                    int at = y * across + x;
                    ref Vector3 right = ref points[x + 1 < across ? at + 1 : at], left = ref points[x > 0 ? at - 1 : at], low = ref points[y + 1 < down ? at + across : at], high = ref points[y > 0 ? at - across : at];
                    float sideX = right.x - left.x, sideY = right.y - left.y, sideZ = right.z - left.z, dropX = low.x - high.x, dropY = low.y - high.y, dropZ = low.z - high.z;
                    float wayX = sideY * dropZ - sideZ * dropY, wayY = sideZ * dropX - sideX * dropZ, wayZ = sideX * dropY - sideY * dropX, length = (float)Math.Sqrt(wayX * wayX + wayY * wayY + wayZ * wayZ);
                    into[at] = length < 1e-12f ? Vector3.back : new Vector3(wayX / length, wayY / length, wayZ / length);
                }
        }

        private void Draw()
        {
            for (int y = 0; y < Down; y++)
                for (int x = 0; x < FineAcross; x++)
                {
                    int at = Math.Min(x / Fine, Across - 2), row = y * Across;
                    half[y * FineAcross + x] = Smooth(now, row + Math.Max(at - 1, 0), row + at, row + at + 1, row + Math.Min(at + 2, Across - 1), x - at * Fine) - position;
                }
            for (int y = 0; y < FineDown; y++)
            {
                int at = Math.Min(y / Fine, Down - 2), above = Math.Max(at - 1, 0) * FineAcross, below = Math.Min(at + 2, Down - 1) * FineAcross;
                for (int x = 0; x < FineAcross; x++)
                    fine[y * FineAcross + x] = Smooth(half, above + x, at * FineAcross + x, (at + 1) * FineAcross + x, below + x, y - at * Fine);
            }
            FindNormals(fine, fineNormals, FineAcross, FineDown);
            root.SetPositionAndRotation(position, Quaternion.identity);
            mesh.vertices = fine;
            mesh.normals = fineNormals;
            mesh.RecalculateBounds();
        }

        private static Vector3 Smooth(Vector3[] points, int one, int two, int three, int four, int step)
        {
            if (step == Fine)
                return points[three];
            Vector4 part = curve[step];
            ref Vector3 a = ref points[one], b = ref points[two], c = ref points[three], d = ref points[four];
            return new Vector3(a.x * part.x + b.x * part.y + c.x * part.z + d.x * part.w, a.y * part.x + b.y * part.y + c.y * part.z + d.y * part.w, a.z * part.x + b.z * part.y + c.z * part.z + d.z * part.w);
        }
    }
}
