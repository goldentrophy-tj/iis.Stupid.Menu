/*
 * ii's Stupid Menu  Modules/Classes/Disasters/Tornado.cs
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
using UnityEngine;

namespace iiMenu.Modules.Classes.Disasters
{
    /// <summary>A funnel that wanders around its spot, bends, pulls in everything near it, and throws it out again.</summary>
    public sealed class Tornado : Disaster
    {
        private static readonly int baseId = Shader.PropertyToID("_Base"), bend1 = Shader.PropertyToID("_Bend1"), bend2 = Shader.PropertyToID("_Bend2"), bend3 = Shader.PropertyToID("_Bend3"),
            wide = Shader.PropertyToID("_Wide"), dust = Shader.PropertyToID("_Dust"), look = Shader.PropertyToID("_Look"), tone = Shader.PropertyToID("_Tone"), show = Shader.PropertyToID("_Show"), orbit = Shader.PropertyToID("_Orbit");

        private Material funnel, debris;
        private Material[] shaped;
        private DisasterSmoke dirt;
        private DisasterLoop roar, far, wind;
        private Vector3 foot, bendA, bendB, bendC;
        private readonly float[] heights = new float[5];
        private float height, turned, puffAt, hitAt, floorAt, floor;
        private Color soil = new Color32(112, 92, 72, 255);

        protected override float Rise => 9f;
        protected override float Fade => 9f;

        private float Ground0 => 1.5f * size;
        private float Radius(float h) => Ground0 + 6.5f * size * h * Mathf.Sqrt(h) + 24f * size * h * h * h * h * h * h * h;
        private Vector3 Middle(float h) => foot + Vector3.up * (height * h) + (bendA + (bendB + bendC * h) * h) * h;

        /// <summary>Where it touches the ground after so many seconds. It starts at the spot, comes over to who started it about half a minute later, and goes back again.</summary>
        private Vector3 Path(float time)
        {
            float reach = 15f * size, slow = time * 0.022f;
            return spot - Facing * (16f * (1f - Mathf.Cos(time * 0.11f))) + new Vector3(Drift(slow, 1), 0f, Drift(slow, 2)) * reach;
        }

        // The middle one of five heights, so a roof or a rock does not lift it up
        private float Floor(Vector3 at)
        {
            heights[0] = Ground(at, 6f, 30f).y;
            for (int i = 1; i < 5; i++)
                heights[i] = Ground(at + Quaternion.Euler(0f, i * 90f, 0f) * Vector3.forward * 6f, 6f, 30f).y;
            System.Array.Sort(heights);
            return heights[2];
        }

        public override void Begin()
        {
            height = 46f * Mathf.Sqrt(size);
            foot = Ground(Path(age));
            floor = foot.y;
            funnel = DisasterFx.Make("DisasterFunnel");
            DisasterFx.Renderer("Funnel", root, Own(Tube()), funnel, true);
            debris = DisasterFx.Make("DisasterSolid");
            debris.SetFloat(orbit, 1f);
            shaped = new[] { funnel, debris };
            DisasterFx.Renderer("Debris", root, Own(Debris()), debris, true);
            dirt = new DisasterSmoke(root, 90, 0.8f, 0.6f, 2.4f);

            roar = DisasterAudio.Loop("tornado_roar");
            (roar.near, roar.far) = (5f * size, 130f * size);
            if (age < 2f)
                DisasterAudio.Play("tornado_siren", spot + Facing * 70f + Vector3.up * 15f, 0.5f, near: 40f, far: 300f);
            far = DisasterAudio.Loop("tornado_far");
            (far.near, far.far) = (35f * size, 320f);
            wind = DisasterAudio.Loop("wind_howl");
            DisasterAudio.Warm("debris1", "debris2", "debris3");
        }

        private static Mesh Tube()
        {
            const int around = 20, up = 26;
            Vector3[] points = new Vector3[(around + 1) * (up + 1) + 2];
            int[] triangles = new int[around * up * 6 + around * 6];
            int next = 0;
            for (int ring = 0; ring <= up; ring++)
                for (int i = 0; i <= around; i++)
                {
                    float turn = i * Mathf.PI * 2f / around, h = ring / (float)up;
                    int at = ring * (around + 1) + i;
                    points[at] = new Vector3(Mathf.Cos(turn) * 1.06f, h, Mathf.Sin(turn) * 1.06f);
                    if (i == around)
                        continue;
                    if (ring == 0)
                    {
                        (triangles[next++], triangles[next++], triangles[next++]) = (points.Length - 2, at, at + 1);
                        int top = up * (around + 1) + i;
                        (triangles[next++], triangles[next++], triangles[next++]) = (points.Length - 1, top + 1, top);
                    }
                    if (ring == up)
                        continue;
                    int over = at + around + 1;
                    (triangles[next++], triangles[next++], triangles[next++]) = (at, over, at + 1);
                    (triangles[next++], triangles[next++], triangles[next++]) = (at + 1, over, over + 1);
                }
            points[points.Length - 1] = Vector3.up;
            return new Mesh { name = "iiMenu_Funnel", vertices = points, triangles = triangles };
        }

        private static Mesh Debris()
        {
            DisasterMesh mesh = new DisasterMesh(11);
            Color32 wood = new Color32(138, 108, 76, 0), bark = new Color32(84, 66, 50, 0), leaf = new Color32(74, 96, 44, 0), dead = new Color32(128, 102, 58, 0), metal = new Color32(146, 150, 154, 0), stone = new Color32(112, 106, 98, 0);
            for (int i = 0; i < 300; i++)
            {
                mesh.Piece(mesh.Next(0f, 1f), mesh.Next(0f, 1f), mesh.Next(0f, 1f), i < 210 ? mesh.Next(0.25f, 0.85f) : mesh.Next(0.08f, 0.5f));
                if (i < 210)
                    mesh.Leaf(mesh.Next(0.1f, 0.24f), i % 3 == 0 ? dead : leaf);
                else if (i < 245)
                    mesh.Box(new Vector3(mesh.Next(0.1f, 0.2f), 0.03f, mesh.Next(0.5f, 1.5f)), wood, 0.012f);
                else if (i < 268)
                    mesh.Branch(mesh.Next(0.6f, 1.8f), mesh.Next(0.02f, 0.05f), bark);
                else if (i < 280)
                    mesh.Box(new Vector3(mesh.Next(0.4f, 0.8f), 0.012f, mesh.Next(0.6f, 1.2f)), metal, 0.05f);
                else
                    mesh.Rock(mesh.Next(0.05f, 0.14f), stone, 1);
            }
            return mesh.Build("TornadoDebris");
        }

        public override void Tick(float delta)
        {
            Vector3 goal = Path(age);
            goal.y = foot.y;
            if (age > floorAt)
            {
                floorAt = age + 0.15f;
                floor = Floor(goal);
            }
            goal.y = floor;
            foot = new Vector3(goal.x, Mathf.Lerp(foot.y, goal.y, 1f - Mathf.Exp(-delta * 2.5f)), goal.z);
            float life = Life, sway = age * 0.075f;
            // The foot drags behind the cloud, and the middle whips around on its own
            Vector3 ahead = (Path(age + 4f) - Path(age)) * 1.5f;
            ahead.y = 0f;
            bendA = new Vector3(Drift(sway * 1.3f, 3), 0f, Drift(sway * 1.3f, 4)) * (9f * size);
            bendB = new Vector3(Drift(sway * 1.1f, 5), 0f, Drift(sway * 1.1f, 6)) * (16f * size) - bendA;
            bendC = Vector3.ClampMagnitude(ahead, 14f * size) - bendB * 0.55f;
            turned = Mathf.Repeat(age * 2.6f * Mathf.Sqrt(strength), Mathf.PI * 200f);

            foreach (Material one in shaped)
            {
                one.SetVector(baseId, new Vector4(foot.x, foot.y, foot.z, height));
                one.SetVector(bend1, bendA);
                one.SetVector(bend2, bendB);
                one.SetVector(bend3, bendC);
                one.SetVector(wide, new Vector4(Ground0, 6.5f * size, 24f * size, turned));
            }
            Color dark = soil.linear;
            funnel.SetVector(dust, new Vector4(dark.r, dark.g, dark.b, life));
            funnel.SetVector(tone, ((Color)new Color32(122, 128, 134, 255)).linear);
            funnel.SetVector(look, new Vector4(life, DisasterFx.Quality == 0 ? 20f : DisasterFx.Quality == 1 ? 34f : 56f, 1.25f, 10f * size));
            debris.SetFloat(show, Mathf.Clamp01(life * 1.5f - 0.3f) * Mathf.Sqrt(size));

            if (age > puffAt)
            {
                puffAt = age + 0.09f;
                float angle = Random.Range(0f, Mathf.PI * 2f);
                Vector3 out2 = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                dirt.Puff(foot + out2 * (Random.Range(2.5f, 7f) * size) + Vector3.up * 0.4f, (Vector3.Cross(out2, Vector3.up) * 7f - out2 * 2f + Vector3.up * 1.6f) * strength, new Color(soil.r * 1.25f, soil.g * 1.25f, soil.b * 1.25f, 0.42f * life), Random.Range(1.6f, 3.2f) * size, Random.Range(1.2f, 2.2f));
            }

            float gusts = 0.85f + 0.15f * Drift(age * 0.4f, 7), speed = DisasterPlayer.Wind.magnitude;
            roar.place = far.place = foot + Vector3.up * 3f;
            roar.volume = life * gusts;
            roar.pitch = 0.92f + 0.1f * gusts;
            far.volume = life * 0.8f;
            wind.volume = Mathf.InverseLerp(3f, 24f, speed) * 0.75f;
            wind.pitch = 0.85f + Mathf.Clamp01(speed / 30f) * 0.35f;
            float close = 1f - Vector3.Distance(ToyPlayer.Head, foot) / (18f * size);
            if (close <= 0f)
                return;
            DisasterPlayer.Shake(foot, 0.35f * life * strength, 18f * size);
            if (age < hitAt)
                return;
            hitAt = age + Random.Range(0.35f, 1.4f) / (0.4f + close);
            DisasterAudio.Play("debris" + Random.Range(1, 4), ToyPlayer.Head + Random.onUnitSphere * 2.5f, 0.55f * life * Mathf.Clamp01(close + 0.3f), near: 3f, far: 25f);
        }

        public override Vector3 Wind(Vector3 point)
        {
            float h = (point.y - foot.y) / height;
            if (h < -0.15f || h > 1.1f)
                return Vector3.zero;
            h = Mathf.Clamp01(h);
            Vector3 away = point - Middle(h);
            away.y = 0f;
            float reach = 48f * size, fade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(reach * 0.45f, reach, away.magnitude));
            return DisasterForce.Vortex(away, h, Mathf.Min(Radius(h), 7f * size) * 1.1f + 3.5f * size, 30f * strength) * (fade * Life);
        }

        public override void Paint(DisasterMood mood)
        {
            float life = Ease(5f, 6f) * Close;
            mood.AddDark(0.62f * life, new Color32(214, 222, 214, 255));
            mood.AddHaze(new Color32(112, 118, 112, 255), 0.0026f * life);
            mood.AddSky(life, new Color32(36, 42, 44, 255), new Color32(150, 162, 150, 255), 1.6f, 0.5f);
            mood.cloudTurn = Mathf.Max(mood.cloudTurn, life * 1.2f);
            mood.cloudSpot = Middle(1f);
            mood.rain = Mathf.Max(mood.rain, 0.25f * life);
        }

        public override void End()
        {
            roar.End();
            far.End();
            wind.End();
            dirt.End();
            DisasterFx.Forget(funnel);
            DisasterFx.Forget(debris);
        }
    }
}
