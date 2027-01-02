/*
 * ii's Stupid Menu  Modules/Classes/Disasters/Volcano.cs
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
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace iiMenu.Modules.Classes.Disasters
{
    /// <summary>A cinder cone that breaks out of the ground, with a crater, streams of lava, bursts that throw glowing rocks, and a column of ash.</summary>
    public sealed class Volcano : Disaster
    {
        private static readonly int lavaId = Shader.PropertyToID("_Lava"), vent = Shader.PropertyToID("_Vent"), burstsId = Shader.PropertyToID("_Bursts"), power = Shader.PropertyToID("_Power"),
            baseId = Shader.PropertyToID("_Base"), lean = Shader.PropertyToID("_Lean"), wide = Shader.PropertyToID("_Wide"), look = Shader.PropertyToID("_Look"), tone = Shader.PropertyToID("_Tone"), heat = Shader.PropertyToID("_Heat");

        private const int Streams = 4, Bombs = 10, BombsEach = 4;
        private const float Hidden = 13.5f, Wakes = 3.5f, Stands = 10f, Pool = 9.9f, BombSeconds = 9f;
        private static readonly Color32 cinder = new Color32(62, 58, 58, 0), clot = new Color32(58, 50, 48, 205);

        private sealed class Bomb
        {
            public Transform body;
            public Material material;
            public Vector3 from, speed, land, axis;
            public float start = -99f, flight, size, puffAt;
            public bool landed = true;
        }

        private sealed class Form
        {
            public readonly List<Vector3> points = new List<Vector3>(), normals = new List<Vector3>();
            public readonly List<Vector4> uvs = new List<Vector4>();
            public readonly List<Color32> colors = new List<Color32>();
            public readonly List<int> triangles = new List<int>();
            public int rockPoints, rockTriangles;
            public DisasterMesh stones;
        }

        private readonly Bomb[] bombs = new Bomb[Bombs];
        private readonly float[] widths = new float[Streams];
        private readonly float[] burstAt = { -99f, -99f }, burstPower = new float[2];
        private Task<Form> shaping;
        private Task baking;
        private Mesh solid;
        private MeshCollider wall;
        private Transform cone;
        private Material rock, fountain, plume;
        private DisasterSmoke smoke;
        private DisasterBolts bolts;
        private DisasterLoop fire, roar, rumble;
        private Vector3 noise, breeze;
        private float up, speedUp, burstNext, boltNext, puffAt, touchAt, shine;
        private int burst, bolt, nextBomb;

        protected override float Rise => Stands;
        protected override float Fade => 10f;

        private Vector3 Crater => cone.position + Vector3.up * (Pool * size);
        private float Front => Mathf.Max(0f, age - Stands + 1f) * 1.6f;
        private float Wave(float x, float z, float often, float from) => Mathf.PerlinNoise(x * often + noise.x + from, z * often + noise.z + from * 1.7f) - 0.5f;

        // Everything about the shape is in meters of a volcano of size 1, from its middle
        private float Rim(float angle) => 2.8f + 1.1f * Wave(Mathf.Cos(angle), Mathf.Sin(angle), 1.1f, 11f);
        private float Foot(float angle) => 17f + 6f * Wave(Mathf.Cos(angle), Mathf.Sin(angle), 1.3f, 23f);

        /// <summary>The angle of a stream of lava so far from the middle.</summary>
        private float Bend(int stream, float away) =>
            (stream + 0.5f + Roll(100 + stream, -0.28f, 0.28f)) * Mathf.PI * 2f / Streams + 1.1f * (Mathf.PerlinNoise(away * 0.17f + stream * 9.3f, noise.y) - 0.5f);

        private float Start(int stream) => stream < 2 ? 1.9f : Roll(110 + stream, 4.2f, 7f);

        private float Across(int stream, float angle, float away) => Mathf.DeltaAngle(angle * Mathf.Rad2Deg, Bend(stream, away) * Mathf.Rad2Deg) * Mathf.Deg2Rad * away;

        private float Height(float x, float z)
        {
            float away = Mathf.Sqrt(x * x + z * z), angle = Mathf.Atan2(z, x), rim = Rim(angle), top = 11f + 2.4f * Wave(Mathf.Cos(angle), Mathf.Sin(angle), 1.6f, 31f);
            float along = (away - rim) / (Foot(angle) - rim), height;
            if (along < 0f)
                height = Mathf.Lerp(Pool - 1f, top, Mathf.Pow(away / rim, 2.5f));
            else
            {
                float left = 1f - along;
                height = top * (left > 0f ? left * (0.84f + 0.16f * left) : left * 0.84f);
                float rough = Mathf.Clamp01(along * 4f);
                height += rough * (1.7f * Wave(x, z, 0.21f, 41f) + 0.6f * Wave(x, z, 0.75f, 53f) + 0.9f * Wave(x / away * 6f, z / away * 6f, 1f, 67f)) + 0.2f * Wave(x, z, 2.1f, 71f);
            }
            for (int i = 0; i < Streams; i++)
            {
                float across = Across(i, angle, away) / widths[i], deep = Mathf.Exp(-across * across);
                if (i < 2)
                    height = Mathf.Lerp(height, Mathf.Min(height, Pool - 0.35f), deep * (1f - Mathf.InverseLerp(rim + 0.4f, rim + 2.4f, away)));
                height -= 0.6f * deep * Mathf.InverseLerp(Start(i) - 0.6f, Start(i) + 1.4f, away);
            }
            return height;
        }

        /// <summary>How high the ground of the volcano is at a place in the world, and the way straight out of it.</summary>
        private float Surface(Vector3 place, out Vector3 normal)
        {
            float x = (place.x - cone.position.x) / size, z = (place.z - cone.position.z) / size, here = Height(x, z);
            normal = new Vector3(here - Height(x + 0.3f, z), 0.3f, here - Height(x, z + 0.3f)).normalized;
            return cone.position.y + here * size;
        }

        public override void Begin()
        {
            noise = new Vector3(Roll(1, 10f, 90f), Roll(2, 10f, 90f), Roll(3, 10f, 90f));
            breeze = Quaternion.Euler(0f, Roll(4, 0f, 360f), 0f) * Vector3.forward;
            for (int i = 0; i < Streams; i++)
                widths[i] = Roll(120 + i, 0.85f, 1.25f);
            up = Out(age);

            cone = new GameObject("Cone").transform;
            cone.SetParent(root, false);
            cone.localScale = Vector3.one * size;
            rock = DisasterFx.Make("DisasterVolcano");
            shaping = Task.Run(Shape);
            // Row rockwall2 of the game's MaterialDatasSO
            cone.gameObject.AddComponent<GorillaSurfaceOverride>().overrideIndex = 1;
            Place();

            fountain = DisasterFx.Make("DisasterFountain");
            DisasterFx.Renderer("Fountain", root, Own(DisasterFx.Quads(DisasterFx.Quality == 0 ? 1200 : DisasterFx.Quality == 1 ? 2400 : 3600)), fountain, true);
            plume = DisasterFx.Make("DisasterPlume");
            DisasterFx.Renderer("Plume", root, Own(Tube()), plume, true);
            smoke = new DisasterSmoke(root, 220, 0.9f, 0.7f, 2.4f);
            bolts = new DisasterBolts(root, 2);
            Mesh[] clots = new Mesh[3];
            for (int i = 0; i < clots.Length; i++)
                clots[i] = Own(new DisasterMesh(40 + i).Rock(0.4f, clot, 2, 0.4f).Build("Bomb"));
            for (int i = 0; i < Bombs; i++)
            {
                Bomb one = bombs[i] = new Bomb { material = DisasterFx.Make("DisasterSolid") };
                one.body = DisasterFx.Renderer("Bomb", root, clots[i % clots.Length], one.material).transform;
                one.body.gameObject.SetActive(false);
            }

            fire = DisasterAudio.Loop("volcano_fountain");
            (fire.near, fire.far) = (7f * size, 110f * size);
            roar = DisasterAudio.Loop("volcano_roar");
            (roar.near, roar.far) = (14f * size, 280f);
            rumble = DisasterAudio.Loop("volcano_rumble");
            rumble.muffle = 0.2f;
            DisasterAudio.Warm("volcano_burst1", "volcano_burst2", "volcano_burst3", "volcano_land1", "volcano_land2", "volcano_land3");
            if (age < 2f)
                DisasterAudio.Play("volcano_rise", spot, 1f, 1f, 18f * size, 260f);

            burstNext = Stands - 1.5f;
            boltNext = Stands + 4f;
            while (burstNext < age)
                burstNext += Roll(1000 + ++burst * 10, 2.6f, 6.5f);
            while (boltNext < age)
                boltNext += Roll(500000 + ++bolt * 4, 5f, 14f);
        }

        // It is a lot of noise, so it is worked out while the ground still only shakes, and next to the game
        private void Shaped()
        {
            if (shaping != null && shaping.IsCompleted)
            {
                Form form = shaping.Result;
                shaping = null;
                solid = Own(new Mesh { name = "iiMenu_VolcanoSolid", vertices = form.points.GetRange(0, form.rockPoints).ToArray(), triangles = form.triangles.GetRange(0, form.rockTriangles).ToArray() });
                solid.RecalculateNormals();
                form.normals.InsertRange(0, solid.normals);
                Mesh seen = new Mesh { name = "iiMenu_Volcano", vertices = form.points.ToArray(), normals = form.normals.ToArray(), colors32 = form.colors.ToArray(), triangles = form.triangles.ToArray() };
                seen.SetUVs(0, form.uvs);
                seen.RecalculateBounds();
                seen.UploadMeshData(true);
                DisasterFx.Renderer("Rock", cone, Own(seen), rock);
                DisasterFx.Renderer("Stones", cone, Own(form.stones.Build("VolcanoStones")), DisasterFx.Solid);
                int id = solid.GetInstanceID();
                baking = Task.Run(() => Physics.BakeMesh(id, false));
            }
            else if (baking != null && baking.IsCompleted)
            {
                baking = null;
                wall = cone.gameObject.AddComponent<MeshCollider>();
                wall.sharedMesh = solid;
            }
            if (wall != null)
                wall.enabled = !DisasterPlayer.Disabled;
        }

        private Form Shape()
        {
            const int around = 120, inside = 7, outside = 36;
            Form form = new Form { stones = Stones() };
            (List<Vector3> points, List<Vector3> normals, List<Vector4> uvs, List<Color32> colors, List<int> triangles) = (form.points, form.normals, form.uvs, form.colors, form.triangles);
            void Strip(int first, int rows, int columns, bool closed)
            {
                for (int row = 0; row < rows - 1; row++)
                    for (int i = 0; i < (closed ? columns : columns - 1); i++)
                    {
                        int a = first + row * columns + i, b = first + row * columns + (i + 1) % columns;
                        triangles.AddRange(new[] { a, b, a + columns, b, b + columns, a + columns });
                    }
            }

            for (int ring = 0; ring <= inside + outside; ring++)
                for (int i = 0; i < around; i++)
                {
                    float angle = i * Mathf.PI * 2f / around, rim = Rim(angle), part = (ring - inside) / (float)outside;
                    float away = ring <= inside ? Mathf.Lerp(0.05f, rim, ring / (float)inside) : Mathf.Lerp(rim, Foot(angle) + 9f, Mathf.Lerp(part * part, part, 0.6f));
                    float x = Mathf.Cos(angle) * away, z = Mathf.Sin(angle) * away, height = Height(x, z) - (ring == inside + outside ? 20f : 0f), near = ring < inside ? 1f : 0f, deep = 0f;
                    for (int stream = 0; stream < Streams; stream++)
                        if (away > Start(stream) - 1f)
                        {
                            float across = Mathf.Abs(Across(stream, angle, away)) / widths[stream];
                            near = Mathf.Max(near, Mathf.Exp(-across * 0.8f));
                            deep = Mathf.Max(deep, Mathf.Exp(-across * across));
                        }
                    points.Add(new Vector3(x, height, z));
                    uvs.Add(Vector4.zero);
                    colors.Add(new Color(near, Mathf.Clamp01(height / 11f), deep, Mathf.Clamp01(away / 30f)));
                }
            Strip(0, inside + outside + 1, around, true);
            (form.rockPoints, form.rockTriangles) = (points.Count, triangles.Count);

            const int sides = 7;
            for (int stream = 0; stream < Streams; stream++)
            {
                int first = points.Count, rows = 0;
                float along = 0f;
                Vector3 last = Vector3.zero;
                for (float away = Start(stream); away < Foot(Bend(stream, 17f)) + 2f; away += 0.4f, rows++)
                {
                    Vector3 At(float r) => new Vector3(Mathf.Cos(Bend(stream, r)) * r, 0f, Mathf.Sin(Bend(stream, r)) * r);
                    Vector3 middle = At(away), side = Vector3.Cross(At(away + 0.2f) - At(away - 0.2f), Vector3.up).normalized;
                    middle.y = Height(middle.x, middle.z) + 0.2f;
                    if (rows > 0)
                        along += Vector3.Distance(middle, last);
                    last = middle;
                    float half = widths[stream] * (0.8f + 0.5f * (Mathf.PerlinNoise(away * 0.4f, stream * 7f) - 0.5f) + away * 0.015f) * (stream < 2 ? 1f : Mathf.Clamp01(0.25f + rows * 0.2f));
                    for (int i = 0; i < sides; i++)
                    {
                        float across = i * 2f / (sides - 1f) - 1f;
                        points.Add(middle + side * (across * half) + Vector3.down * (across * across * 0.5f));
                        normals.Add((Vector3.up + side * (across * 0.4f) + middle.normalized * 0.4f).normalized);
                        uvs.Add(new Vector4(across, along, 1f, half));
                        colors.Add(Color.white);
                    }
                }
                Strip(first, rows, sides, false);
            }
            int pool = points.Count;
            for (int ring = 0; ring < 5; ring++)
                for (int i = 0; i < 24; i++)
                {
                    float angle = i * Mathf.PI / 12f, away = 0.02f + ring * 0.8f;
                    points.Add(new Vector3(Mathf.Cos(angle) * away, Pool + 0.12f - ring * 0.03f, Mathf.Sin(angle) * away));
                    normals.Add(Vector3.up);
                    uvs.Add(new Vector4(0f, away, 2f, 1f));
                    colors.Add(Color.white);
                }
            Strip(pool, 5, 24, true);

            return form;
        }

        private DisasterMesh Stones()
        {
            DisasterMesh mesh = new DisasterMesh((int)(seed & 0xFFFFFF));
            for (int i = 0; i < 150; i++)
            {
                float angle = mesh.Next(0f, Mathf.PI * 2f), away = Mathf.Lerp(Rim(angle) + 0.3f, 18f, Mathf.Sqrt(mesh.Next(0f, 1f))), x = Mathf.Cos(angle) * away, z = Mathf.Sin(angle) * away, radius = mesh.Next(0.09f, 0.24f) + 0.3f * Mathf.Pow(mesh.Next(0f, 1f), 6f);
                bool free = true;
                for (int stream = 0; stream < Streams; stream++)
                    free &= Mathf.Abs(Across(stream, angle, away)) > widths[stream] + radius;
                if (free)
                    mesh.At(new Vector3(x, Height(x, z) + radius * 0.25f, z), Quaternion.Euler(mesh.Next(0f, 360f), mesh.Next(0f, 360f), 0f)).Rock(radius, cinder, 1, 0.45f);
            }
            return mesh;
        }

        private static Mesh Tube()
        {
            const int around = 16, rows = 14;
            List<Vector3> points = new List<Vector3>();
            List<int> triangles = new List<int>();
            for (int row = 0; row <= rows; row++)
                for (int i = 0; i < around; i++)
                {
                    float turn = i * Mathf.PI * 2f / around;
                    points.Add(new Vector3(Mathf.Cos(turn), row / (float)rows, Mathf.Sin(turn)));
                    int a = row * around + i, b = row * around + (i + 1) % around;
                    if (row < rows)
                        triangles.AddRange(new[] { a, a + around, b, b, a + around, b + around });
                }
            for (int i = 1; i < around - 1; i++)
                triangles.AddRange(new[] { 0, i, i + 1, rows * around, rows * around + i + 1, rows * around + i });
            return new Mesh { name = "iiMenu_Plume", vertices = points.ToArray(), triangles = triangles.ToArray() };
        }

        private float Out(float time) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Wakes, Stands, time)) * Mathf.SmoothStep(0f, 1f, (length - time) / 9f);
        private void Place() => cone.position = spot + Vector3.down * ((1f - up) * Hidden * size);

        public override void Tick(float delta)
        {
            Shaped();
            float before = up, life = Life, close = Close;
            up = Mathf.MoveTowards(up, Out(age), delta * 0.3f);
            speedUp = delta > 0f ? (up - before) * Hidden * size / delta : 0f;
            bool shown = up > 0.001f && close > 0f;
            cone.gameObject.SetActive(shown);
            if (up != before)
                Place();

            if (age >= burstNext)
            {
                burstNext += Roll(1000 + ++burst * 10, 2.6f, 6.5f);
                if (age < length - 9f && close > 0.5f)
                    Burst(1000 + burst * 10);
            }
            float even = age - burstAt[0], odd = age - burstAt[1];
            shine = Mathf.Max(burstPower[0] * Glow(even), burstPower[1] * Glow(odd));

            float hot = Mathf.Clamp01((age - Wakes) / 4f) * Mathf.Clamp01((length - age) / 7f);
            rock.SetVector(lavaId, new Vector4(hot, Front, Mathf.Repeat(age * 0.34f, 1f), (0.35f + shine) * life));
            Vector3 crater = Crater, drift = breeze * 1.2f;
            fountain.SetVector(vent, new Vector4(crater.x, crater.y + 0.1f, crater.z, size));
            fountain.SetVector(burstsId, new Vector4(even, odd, burstPower[0], burstPower[1]));
            fountain.SetVector(power, new Vector4(0.65f * life, (0.5f + shine) * life, drift.x, drift.z));

            float tall = 62f * Mathf.Sqrt(size);
            Color ash = ((Color)new Color32(84, 79, 78, 255)).linear;
            plume.SetVector(baseId, new Vector4(crater.x, crater.y + 0.6f * size, crater.z, tall));
            plume.SetVector(lean, breeze * (tall * 0.38f));
            plume.SetVector(wide, new Vector4(2.5f * size, 0.21f, Mathf.Repeat(age * 0.75f, 400f / 1.2f), 0f));
            plume.SetVector(look, new Vector4(life, DisasterFx.Quality == 0 ? 20f : DisasterFx.Quality == 1 ? 32f : 50f, Mathf.Clamp01((age - Stands + 2f) / 9f), (0.55f + shine) * life));
            plume.SetVector(tone, ash);

            Smoke(life, close);
            for (int i = 0; i < Bombs; i++)
                Fly(bombs[i], delta, life);
            Thunder(delta, close);
            Touch();

            float waking = Mathf.Clamp01(age / 2f) * (1f - Mathf.InverseLerp(Stands - 1f, Stands + 3f, age)), sinking = Mathf.InverseLerp(length - 11f, length - 8f, age) * Mathf.Clamp01((length - age) / 2f);
            fire.place = roar.place = crater;
            fire.volume = life * (0.6f + 0.4f * shine);
            roar.volume = life * Mathf.Lerp(0.3f, 1f, shine);
            roar.pitch = 0.92f + 0.1f * shine;
            float moves = Mathf.Max(waking, sinking);
            rumble.volume = close * Mathf.Max(moves, 0.35f * life);
            DisasterPlayer.Shake(spot, close * (0.5f * moves + 0.25f * shine * life), 75f * size);
        }

        private static float Glow(float since) => since < 0f ? 0f : Mathf.Clamp01(since * 5f) * Mathf.Exp(-Mathf.Max(0f, since - 1f) * 0.9f);

        private void Smoke(float life, float close)
        {
            if (age < puffAt || close <= 0f)
                return;
            puffAt = age + 0.07f;
            bool moves = Mathf.Abs(speedUp) > 0.05f;
            if (!moves && (age > Wakes + 1f || age > length - 9f))
                return;
            // Cracks in the ground let steam out first, then dust rolls off the edge of what comes up
            float turn = Random.Range(0f, Mathf.PI * 2f), edge = moves ? Mathf.Lerp(3f, 17f, up) : Mathf.Sqrt(Random.value) * 9f;
            Vector3 away = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)), place = spot + away * (edge * size) + Vector3.up * 0.3f;
            float gray = Random.Range(0.3f, 0.46f);
            smoke.Puff(place, moves ? (away * 3.2f + Vector3.up * 1.8f) * size : Vector3.up * 2.6f, new Color(gray, gray * 0.94f, gray * 0.88f, 0.62f * Mathf.Clamp01(age)), Random.Range(1.8f, 3.4f) * size, Random.Range(2f, 3.6f));
            if (!moves && Random.value < 0.3f)
            {
                ToyWorld.Light(place, Vector3.up, new Color(1f, 0.35f, 0.08f), 1.6f * size, 1.4f);
                ToyWorld.Sparks(place, Vector3.up, new Color(1f, 0.5f, 0.14f), 5, 4f, 0.03f, 0.9f);
            }
            if (moves && Random.value < 0.25f)
                ToyWorld.Sparks(place, Vector3.up, new Color(0.25f, 0.23f, 0.22f), 3, 5f * size, 0.07f, 1f);
        }

        private void Burst(int roll)
        {
            bool big = burst % 3 == 1;
            float hard = big ? Roll(roll + 1, 0.85f, 1f) : Roll(roll + 1, 0.4f, 0.75f);
            (burstAt[burst & 1], burstPower[burst & 1]) = (age, hard);
            Vector3 crater = Crater;
            DisasterAudio.Play(big ? "volcano_burst1" : Roll(roll + 2) < 0.5f ? "volcano_burst2" : "volcano_burst3", crater, 0.45f + 0.55f * hard, 0f, 16f * size, 320f, true);
            if (big)
                DisasterPlayer.Blast(crater + Vector3.up * (2.5f * size), 15f * strength * hard, 27f * size, 2f);
            int count = big ? BombsEach : 1 + (int)(Roll(roll + 3) * 2.99f);
            for (int i = 0; i < count; i++)
                Throw(roll * 8 + i * 7 + 2000000);
        }

        private void Throw(int roll)
        {
            Bomb one = bombs[nextBomb++ % Bombs];
            float turn = Roll(roll) * Mathf.PI * 2f, away = Mathf.Lerp(8f, 46f, Mathf.Pow(Roll(roll + 1), 0.8f)) * size;
            one.from = Crater + Vector3.up * size;
            one.land = Ground(spot + new Vector3(Mathf.Cos(turn) * away, 0f, Mathf.Sin(turn) * away), 60f, 70f);
            one.flight = Roll(roll + 2, 2.5f, 3.9f) * Mathf.Pow(size, 0.3f);
            one.speed = (one.land - one.from) / one.flight + Vector3.up * (DisasterForce.Gravity * 0.5f * one.flight);
            one.axis = new Vector3(Roll(roll + 3) - 0.5f, Roll(roll + 4) - 0.5f, Roll(roll + 5) - 0.5f).normalized;
            one.size = Roll(roll + 6, 0.7f, 1.7f) * Mathf.Sqrt(size);
            (one.start, one.landed, one.puffAt) = (age, false, age + 0.35f);
            one.body.gameObject.SetActive(true);
        }

        private void Fly(Bomb one, float delta, float life)
        {
            float time = age - one.start, lies = time - one.flight;
            if (lies > BombSeconds || life <= 0f)
            {
                one.body.gameObject.SetActive(false);
                return;
            }
            float cool = lies < 0f ? 0.1f * time / one.flight : Mathf.Lerp(0.15f, 1f, lies / (BombSeconds - 2f)), left = 1f - cool;
            one.material.SetVector(heat, new Vector4(3.4f * left * left, 0.95f * left * left * left * left, 0.12f * Mathf.Pow(left, 8f), 1f));
            Vector3 place = lies < 0f ? one.from + one.speed * time + Vector3.down * (DisasterForce.Gravity * 0.5f * time * time) : one.land + Vector3.down * (Mathf.InverseLerp(BombSeconds - 2f, BombSeconds, lies) * one.size * 0.7f);
            one.body.SetPositionAndRotation(place, Quaternion.AngleAxis(Mathf.Min(time, one.flight) * 260f, one.axis));
            one.body.localScale = Vector3.one * (one.size * Mathf.Clamp01(life * 3f));
            if (age > one.puffAt)
            {
                one.puffAt = age + (lies < 0f ? 0.06f : 0.45f);
                float gray = Random.Range(0.16f, 0.26f);
                if (lies < 0f)
                    smoke.Puff(place, one.speed * 0.06f, new Color(gray, gray * 0.95f, gray * 0.92f, 0.6f), one.size * 0.75f, 1.9f);
                else if (lies < BombSeconds - 3f)
                    smoke.Puff(place + Vector3.up * 0.2f, Vector3.up * 0.9f, new Color(gray * 1.6f, gray * 1.6f, gray * 1.6f, 0.35f), one.size * 0.6f, 2.2f);
            }
            if (lies >= 0f && !one.landed)
                Land(one);
            if (lies > 0.3f && lies < 4f && age > touchAt && Vector3.Distance(ToyPlayer.Head, one.land) < 0.75f * one.size)
                Burn(ToyPlayer.Head - one.land, 6f);
        }

        private void Land(Bomb one)
        {
            one.landed = true;
            if (Vector3.Distance(one.land, ToyPlayer.Head) > 130f)
                return;
            DisasterAudio.Play("volcano_land" + Random.Range(1, 4), one.land, 1f, 0f, 9f, 120f, true);
            DisasterAudio.Play("volcano_burst2", one.land, 0.5f, Random.Range(1.15f, 1.35f), 7f, 110f, true);
            DisasterPlayer.Blast(one.land + Vector3.up * 0.3f, 12f * strength, 6.5f * Mathf.Sqrt(size) * one.size, 1.5f);
            DisasterPlayer.Shake(one.land, 0.55f, 22f);
            smoke.Burst(one.land + Vector3.up * 0.2f, 9, 4f, new Color(0.3f, 0.28f, 0.27f, 0.7f), 1.1f * one.size, 2.2f);
            ToyWorld.Sparks(one.land + Vector3.up * 0.2f, Vector3.up * 0.7f, new Color(1f, 0.5f, 0.12f), 26, 8f, 0.045f, 1f);
            ToyWorld.Light(one.land, Vector3.up, new Color(1f, 0.38f, 0.08f), 4f * one.size, 3.5f);
            ToyWorld.Mark(one.land, Vector3.up, 2.2f * one.size);
        }

        private void Thunder(float delta, float close)
        {
            bolts.Tick(delta);
            if (age < boltNext)
                return;
            int roll = 500000 + ++bolt * 4;
            boltNext += Roll(roll, 5f, 14f);
            if (age > length - 8f || close < 0.5f)
                return;
            Vector3 low = Crater + Vector3.up * (Roll(roll + 1, 9f, 18f) * size), high = low + breeze * (7f * size) + Vector3.up * (Roll(roll + 2, 14f, 24f) * size);
            // On your side of the ash, or it would hide it
            Vector3 near = ToyPlayer.Head - low;
            near.y = 0f;
            near = near.normalized * (5.5f * size);
            bolts.Strike(high + near * 1.3f, low + near, (int)(seed & 0xFFFFFF) + roll, 0.9f, 0.05f, 9);
            DisasterFx.Flash((low + high) * 0.5f + near, 0.8f);
            DisasterAudio.Play("thunder_near" + (1 + (int)(Roll(roll + 3) * 2.999f)), high, 0.7f, 0f, 25f, 400f, true);
        }

        // Lava does not kill here, but nobody stands in it
        private void Touch()
        {
            if (DisasterPlayer.Disabled || age < touchAt || up < 0.3f || age > length - 7f)
                return;
            Vector3 head = ToyPlayer.Head, from = (head - cone.position) / size;
            float away = new Vector2(from.x, from.z).magnitude, reach = 0.75f * ToyPlayer.Scale;
            if (away > 20f || from.y < -1f)
                return;
            float angle = Mathf.Atan2(from.z, from.x), high = head.y - Surface(head, out Vector3 normal);
            bool pool = away < Rim(angle) && from.y < Pool + 0.1f + reach / size, stream = false;
            for (int i = 0; i < Streams && !pool && high < reach; i++)
                stream |= away > Start(i) && (away - Start(i)) * 1.25f < Front && Mathf.Abs(Across(i, angle, away)) < widths[i] * 0.85f;
            if (pool)
                Burn(new Vector3(from.x * 0.25f, 1.6f, from.z * 0.25f), 17f);
            else if (stream)
                Burn(normal + new Vector3(from.x, 0f, from.z).normalized * 0.7f, 9f);
        }

        private void Burn(Vector3 way, float speed)
        {
            touchAt = age + 0.5f;
            DisasterPlayer.Kick((way.normalized + Vector3.up * 0.4f).normalized * (speed * Mathf.Sqrt(strength)), 0.5f);
            Vector3 place = ToyPlayer.Head + Vector3.down * (0.4f * ToyPlayer.Scale);
            smoke.Burst(place, 5, 1.5f, new Color(0.5f, 0.48f, 0.46f, 0.5f), 0.5f, 1.2f);
            ToyWorld.Sparks(place, Vector3.up, new Color(1f, 0.55f, 0.15f), 18, 4f, 0.03f, 0.7f);
            DisasterAudio.Play("volcano_land2", place, 0.5f, 1.3f, 4f, 40f);
        }

        /// <summary>Hot air over the crater, strongest just above it.</summary>
        public override Vector3 Wind(Vector3 point)
        {
            Vector3 away = point - Crater;
            float height = away.y / size;
            away.y = 0f;
            float near = away.magnitude / (3.6f * size);
            if (near > 2f || height < -1.5f || height > 15f)
                return Vector3.zero;
            float lift = 30f * Mathf.Sqrt(strength) * (0.75f + 0.35f * shine) * Mathf.Exp(-near * near * 1.4f) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(5f, 15f, height))) * Mathf.Clamp01(height + 1.5f);
            return (Vector3.up + away / (6f * size)) * (lift * Life);
        }

        /// <summary>Nobody stays inside of it: whoever it comes up under is carried up and out.</summary>
        public override Vector3 Push(Vector3 velocity, float delta)
        {
            if (up < 0.02f)
                return velocity;
            Vector3 head = ToyPlayer.Head, from = head - spot;
            if (from.y < -2f * size || new Vector2(from.x, from.z).sqrMagnitude > 484f * size * size)
                return velocity;
            float rising = Mathf.Max(0f, speedUp), deep = Surface(head, out Vector3 normal) + (rising > 0.05f ? 0.45f : 0.1f) * ToyPlayer.Scale - head.y;
            if (deep <= 0f)
                return velocity;
            if (deep > 0.5f || rising > 0.05f)
                DisasterPlayer.Slip(0.1f);
            // Under a roof there is only the way to the side
            Vector3 way = new Vector3(normal.x, normal.y * Mathf.Lerp(0.3f, 1f, DisasterPlayer.Open), normal.z).normalized;
            float wanted = rising * 1.15f + Mathf.Min(deep * 5f, 9f), now = Vector3.Dot(velocity, way);
            return now < wanted ? velocity + way * ((wanted - now) * (1f - Mathf.Exp(-delta * 25f))) : velocity;
        }

        public override void Paint(DisasterMood mood)
        {
            float life = Ease(8f, 7f) * Close, dust = Ease(4f, 7f) * Close;
            mood.AddDark(0.72f * life, new Color32(226, 196, 176, 255));
            mood.AddHaze(new Color32(92, 78, 70, 255), 0.007f * dust);
            mood.AddSky(life, new Color32(34, 29, 28, 255), new Color32(128, 98, 80, 255), 1.1f);
            mood.ash = Mathf.Max(mood.ash, 0.85f * Mathf.InverseLerp(Stands, Stands + 8f, age) * life);
        }

        public override void End()
        {
            baking?.Wait();
            fire.End();
            roar.End();
            rumble.End();
            smoke.End();
            bolts.End();
            foreach (Bomb one in bombs)
                DisasterFx.Forget(one.material);
            DisasterFx.Forget(rock);
            DisasterFx.Forget(fountain);
            DisasterFx.Forget(plume);
        }
    }
}
