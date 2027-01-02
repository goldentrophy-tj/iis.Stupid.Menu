/*
 * ii's Stupid Menu  Modules/Classes/Disasters/Sandstorm.cs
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

using iiMenu.Modules.Classes.Gore;
using iiMenu.Modules.Classes.Toys;
using UnityEngine;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes.Disasters
{
    /// <summary>A wall of dust as high as a hill rolls in from the way it is turned to, swallows the map, and moves on at the end.</summary>
    public sealed class Sandstorm : WindStorm
    {
        private const float FarAway = 175f, Leaving = 14f;
        private static readonly int wallId = Shader.PropertyToID("_Wall"), roll = Shader.PropertyToID("_Roll"), look = Shader.PropertyToID("_Look"), lit = Shader.PropertyToID("_Lit"), shade = Shader.PropertyToID("_Shade");

        private sealed class Tumbler
        {
            public Transform body;
            public Vector3 speed, axis;
            public float radius, floor, lookAt, until;
        }

        private readonly Tumbler[] tumblers = new Tumbler[14];
        private Material wall;
        private MeshRenderer wallView;
        private DisasterLoop front, wind, rush, sand;
        private float thick;

        protected override float Rise => 5f;
        protected override float Fade => Leaving;
        protected override Vector3 Blows => -Facing;

        private float Height => 62f * Mathf.Sqrt(size);
        /// <summary>How far past the spot the wall is, and how far its end.</summary>
        private float Front => Mathf.LerpUnclamped(-FarAway, 0f, age / Mathf.Min(20f, planned * 0.35f));
        private float Back => Mathf.LerpUnclamped(90f, -120f, (length - age) / Leaving);

        // Like Life, but it stays strong while its end rolls over you
        private float Power => Ease(Rise, 4f) * Close;

        /// <summary>1 in the dust, 0 before and behind it.</summary>
        private float Inside(Vector3 point, float ahead)
        {
            float along = Vector3.Dot(point - spot, Blows);
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(10f + ahead, -14f + ahead, along - Front)) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-20f, 30f, along - Back)) * Close;
        }

        public override void Begin()
        {
            base.Begin();
            wallView = DisasterFx.Renderer("Wall", root, view, wall = DisasterFx.Make("DisasterWall"), true);
            wall.SetVector(lit, ((Color)new Color32(226, 176, 122, 255)).linear);
            wall.SetVector(shade, ((Color)new Color32(134, 86, 54, 255)).linear);
            Mesh[] kinds = { Own(Tumbleweed()), Own(new DisasterMesh(4).Branch(0.9f, 0.03f, new Color32(104, 80, 58, 0)).Build("Branch")), Own(Scraps()) };
            for (int i = 0; i < tumblers.Length; i++)
            {
                int kind = i < 7 ? 0 : i < 10 ? 1 : 2;
                MeshRenderer made = DisasterFx.Renderer("Tumbler", root, kinds[kind], DisasterFx.Solid);
                float scale = Random.Range(0.7f, 1.25f);
                made.transform.localScale = Vector3.one * scale;
                made.gameObject.SetActive(false);
                tumblers[i] = new Tumbler { body = made.transform, radius = (kind == 0 ? 0.26f : 0.1f) * scale };
            }
            front = DisasterAudio.Loop("sand_wall");
            (front.near, front.far) = (30f, 260f);
            wind = DisasterAudio.Loop("sand_wind");
            rush = DisasterAudio.Loop("wind_gusts");
            sand = DisasterAudio.Loop("sand_hiss");
        }

        // Thin twigs that bend around a ball
        private static Mesh Tumbleweed()
        {
            DisasterMesh mesh = new DisasterMesh(9);
            for (int i = 0; i < 84; i++)
            {
                Quaternion turn = Quaternion.Euler(mesh.Next(0f, 360f), mesh.Next(0f, 360f), mesh.Next(0f, 360f));
                float ring = mesh.Next(0.1f, 0.27f), off = mesh.Next(-0.13f, 0.13f), from = mesh.Next(0f, 360f), shine = mesh.Next(0.75f, 1.2f);
                Color32 color = new Color32((byte)(142 * shine), (byte)(108 * shine), (byte)(68 * shine), 0);
                Vector3 At(int step) => turn * (Quaternion.Euler(0f, from + step * 19f, 0f) * new Vector3(0f, off + step * 0.008f, ring));
                for (int step = 0; step < 7; step++)
                    mesh.Stick(At(step), At(step + 1), 0.0035f, 0.003f, color, 3);
            }
            return mesh.Build("Tumbleweed");
        }

        private static Mesh Scraps()
        {
            DisasterMesh mesh = new DisasterMesh(12);
            for (int i = 0; i < 5; i++)
                mesh.At(new Vector3(mesh.Next(-0.7f, 0.7f), mesh.Next(0f, 0.5f), mesh.Next(-0.7f, 0.7f)), Quaternion.Euler(mesh.Next(0f, 360f), mesh.Next(0f, 360f), 0f)).Leaf(mesh.Next(0.1f, 0.2f), i % 2 == 0 ? new Color32(150, 116, 70, 0) : new Color32(196, 184, 160, 0));
            return mesh.Build("Scraps");
        }

        public override void Tick(float delta)
        {
            Vector3 head = ToyPlayer.Head;
            float life = Power, gust = Gust(age), inside = Inside(head, 0f), near = Inside(head, 14f) * life;
            thick = Mathf.Lerp(thick, gust, 1f - Mathf.Exp(-delta * 1.2f));
            wallView.enabled = life > 0.01f && (inside < 0.985f || age < 1f);
            if (wallView.enabled)
            {
                wall.SetVector(wallId, new Vector4(spot.x, spot.y - 2f, spot.z, Height));
                wall.SetVector(roll, new Vector4(Blows.x, Blows.z, Front, Mathf.Min(Back, Front - 1f)));
                wall.SetVector(look, new Vector4(Mathf.Clamp01(life * 1.5f), DisasterFx.Quality == 0 ? 26f : DisasterFx.Quality == 1 ? 42f : 64f, Mathf.Repeat(age, 3000f), 0f));
            }
            float settled = Mathf.Clamp01((age - 15f) / 40f) * Mathf.Clamp01((length - age) / 8f) * Close;
            Drive(delta, new Color32(206, 156, 102, 255), 1.15f, settled * 0.62f, 0.8f, near * (0.5f + 0.5f * gust), inside * life * (0.15f + 0.4f * thick));
            Shove(3f, inside * life);
            Tumble(delta, near, gust);

            // The wall is heard from the nearest place of it
            float ahead = Vector3.Dot(head - spot, Blows) - Front;
            front.place = head - Blows * Mathf.Max(ahead, 0f) + Vector3.up * 2f;
            front.volume = life * Mathf.Lerp(1f, 0.55f, inside);
            wind.volume = near * (0.5f + 0.5f * gust);
            wind.pitch = 0.92f + 0.16f * gust;
            rush.volume = near * (0.15f + 0.85f * gust * gust);
            rush.pitch = 0.82f + 0.2f * gust;
            sand.volume = inside * life * (0.3f + 0.6f * gust);
            sand.pitch = 0.9f + 0.25f * gust;
        }

        // They roll and hop with the wind, and start again behind you when they are gone
        private void Tumble(float delta, float amount, float gust)
        {
            Vector3 way = Way(age), head = ToyPlayer.Head;
            for (int i = 0; i < tumblers.Length; i++)
            {
                Tumbler one = tumblers[i];
                bool on = one.body.gameObject.activeSelf;
                if (!on || age > one.until || Vector3.Dot(one.body.position - head, way) > 26f)
                {
                    bool starts = amount > 0.25f && Time.time > one.lookAt && (i < 7 || DisasterFx.Quality > 0);
                    if (on != starts)
                        one.body.gameObject.SetActive(starts);
                    if (!starts)
                        continue;
                    one.lookAt = Time.time + Random.Range(0.2f, 2.5f);
                    Vector3 from = Ground(head - way * Random.Range(12f, 22f) + Vector3.Cross(way, Vector3.up) * Random.Range(-11f, 11f), 6f, 30f);
                    // No floor there, or it is inside something
                    if (from.y > head.y + 5f || from.y < head.y - 15f || Physics.CheckSphere(from + Vector3.up * (one.radius + 0.1f), one.radius * 0.8f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                    {
                        one.body.gameObject.SetActive(false);
                        continue;
                    }
                    one.body.position = from + Vector3.up * (one.radius + Random.Range(0f, 0.6f));
                    (one.speed, one.floor, one.until) = (way * 4f, from.y, age + 14f);
                }
                Vector3 goal = way * ((5f + 8f * gust) * Pull * (i < 7 ? 0.7f : 0.95f));
                float rate = 1f - Mathf.Exp(-delta * 1.4f);
                one.speed = new Vector3(Mathf.Lerp(one.speed.x, goal.x, rate), one.speed.y - (i < 7 ? 7f : 4f) * delta, Mathf.Lerp(one.speed.z, goal.z, rate));
                Vector3 place = one.body.position;
                if (Time.time > one.lookAt)
                {
                    one.lookAt = Time.time + 0.08f;
                    one.floor = Ground(place, 0.5f, 20f).y;
                    if (Physics.Raycast(place, one.speed, out RaycastHit hit, one.speed.magnitude * 0.1f + one.radius, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) && hit.normal.y < 0.6f)
                        one.speed = Vector3.Reflect(one.speed, hit.normal) * 0.35f + Vector3.up * 3.2f;
                }
                place += one.speed * delta;
                if (place.y < one.floor + one.radius)
                {
                    place.y = one.floor + one.radius;
                    one.speed.y = Random.Range(0.6f, 2.6f) * (0.6f + gust);
                }
                one.body.position = place;
                one.axis = Vector3.Lerp(one.axis, Vector3.Cross(Vector3.up, one.speed), 1f - Mathf.Exp(-delta * 6f));
                one.body.Rotate(one.axis, one.axis.magnitude / one.radius * 40f * delta, Space.World);
            }
        }

        public override Vector3 Wind(Vector3 point)
        {
            float gust = Gust(age);
            return (Way(age) + Vector3.up * (0.1f * gust)) * (Mathf.Lerp(6f, 20f, gust) * Pull * Inside(point, 8f) * Power);
        }

        public override void Paint(DisasterMood mood)
        {
            float life = Ease(4f, 5f) * Close, inside = Inside(ToyPlayer.Head, 0f) * Ease(1f, 3f), closer = Mathf.InverseLerp(-FarAway, 0f, Front) * Mathf.InverseLerp(0f, Leaving, length - age);
            float shelter = Mathf.Lerp(0.35f, 1f, Mathf.Max(DisasterPlayer.Open, DisasterPlayer.Exposed * 0.7f));
            mood.AddDark(Mathf.Max(0.3f * closer * life, Mathf.Lerp(0.62f, 0.78f, thick) * inside), Color.Lerp(new Color32(236, 220, 200, 255), new Color32(238, 180, 120, 255), inside));
            mood.AddHaze(Color.Lerp(new Color32(168, 148, 126, 255), Color.Lerp(new Color32(176, 112, 58, 255), new Color32(126, 72, 34, 255), thick), inside), Mathf.Max(0.0025f * closer * life, Mathf.Lerp(0.055f, 0.13f, thick) * inside * shelter));
            mood.AddSky(inside, new Color32(120, 70, 34, 255), new Color32(190, 124, 66, 255), 2f);
            mood.sand = Mathf.Max(mood.sand, inside);
        }

        public override void End()
        {
            base.End();
            DisasterFx.Forget(wall);
            front.End();
            wind.End();
            rush.End();
            sand.End();
        }
    }
}
