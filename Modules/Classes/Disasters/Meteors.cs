/*
 * ii's Stupid Menu  Modules/Classes/Disasters/Meteors.cs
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
using UnityEngine;

namespace iiMenu.Modules.Classes.Disasters
{
    /// <summary>Shooting stars first, then burning rocks that all come down from the same side in waves, and a huge one now and then.</summary>
    public sealed class Meteors : Disaster
    {
        private const int Most = 14, MostStars = 12, Rocks = 14;
        private const float Flight = 3.1f, BigFlight = 6.5f, Stay = 15f, BigEvery = 31f;

        private static readonly int fromId = Shader.PropertyToID("_From"), toId = Shader.PropertyToID("_To"), look = Shader.PropertyToID("_Look"), tail = Shader.PropertyToID("_Tail"), drift = Shader.PropertyToID("_Drift"),
            placeId = Shader.PropertyToID("_Place"), dirtId = Shader.PropertyToID("_Dirt"), craterId = Shader.PropertyToID("_Crater"), glow = Shader.PropertyToID("_Glow"), way = Shader.PropertyToID("_Way"), fly = Shader.PropertyToID("_Fly"), land = Shader.PropertyToID("_Land");

        private sealed class Meteor
        {
            public MeshRenderer trail, blast, crater, rocks, sparks, light;
            public Vector3 from, to, normal;
            /// <summary>When it starts, how long it flies, and when its last smoke is gone.</summary>
            public float at, flight, gone = -1f, wide, power, passAt, number;
            public bool smokes = true, big, lands, hit, dusted, rattled;
            public readonly Vector4[] flies = new Vector4[16], downs = new Vector4[16];
        }

        private readonly Meteor[] meteors = new Meteor[Most], stars = new Meteor[MostStars];
        private readonly List<Material> materials = new List<Material>();
        private DisasterSmoke dust;
        private DisasterLoop roar, fire;
        private Vector3 flying;
        private int nextMeteor, nextStar, nextBig, slot, starSlot;
        private float meteorAt, starAt;
        private Color dirt = new Color32(124, 104, 84, 255);

        protected override float Rise => 5f;
        protected override float Fade => 9f;

        private float Intro => Mathf.Min(9f, length * 0.16f);
        private float BigAt(int number) => Intro + Mathf.Min(11f, length * 0.2f) + number * BigEvery + Roll(70000 + number, 0f, 12f);
        private float Wave(float time) => 0.5f - 0.5f * Mathf.Cos((time - Intro) * (Mathf.PI * 2f / 27f));

        public override void Begin()
        {
            // They come from ahead and to one side, so you see the whole flight
            flying = Quaternion.Euler(0f, heading + 180f + (Roll(1) < 0.5f ? -1f : 1f) * Roll(2, 28f, 55f), 0f) * Vector3.forward;
            Mesh strip = Own(Strip()), box = Own(new DisasterMesh(1).Box(Vector3.one, Color.white).Build("Box")), rocks = Own(Stones()), sparks = Own(DisasterFx.Quads(new[] { 70, 130, 200 }[DisasterFx.Quality]));
            for (int i = 0; i < MostStars; i++)
                stars[i] = new Meteor { trail = Draw("Star", strip, "DisasterMeteorTrail") };
            for (int i = 0; i < Most; i++)
                meteors[i] = new Meteor
                {
                    trail = Draw("Meteor", strip, "DisasterMeteorTrail"), blast = Draw("Blast", box, "DisasterMeteorBlast", true), crater = Draw("Crater", box, "DisasterMeteorCrater", true),
                    rocks = Draw("Rocks", rocks, "DisasterMeteorRocks"), sparks = Draw("Sparks", sparks, "DisasterMeteorSparks"), light = Draw("Light", box, "DisasterMeteorLight", true)
                };
            dust = new DisasterSmoke(root, new[] { 70, 130, 220 }[DisasterFx.Quality], 0.9f, 0.25f, 2.8f, 0.8f);
            roar = DisasterAudio.Loop("meteor_roar");
            (roar.near, roar.far, roar.muffle) = (45f, 420f, 0.4f);
            fire = DisasterAudio.Loop("meteor_fire");
            (fire.near, fire.far) = (4f, 45f);
            DisasterAudio.Warm("meteor_hit1", "meteor_hit2", "meteor_far1", "meteor_far2", "meteor_big", "meteor_rocks", "meteor_pass1", "meteor_pass2");
            (starAt, meteorAt) = (1f, Intro);
        }

        private MeshRenderer Draw(string name, Mesh mesh, string shader, bool through = false)
        {
            Material material = DisasterFx.Make(shader, through);
            materials.Add(material);
            MeshRenderer renderer = DisasterFx.Renderer(name, root, mesh, material, !through);
            renderer.enabled = false;
            return renderer;
        }

        // Along the flight in x from the head to the start, and one quad with z at 1 for the glow
        private static Mesh Strip()
        {
            const int parts = 56;
            List<Vector3> points = new List<Vector3>();
            List<int> triangles = new List<int>();
            for (int i = 0; i <= parts; i++)
            {
                points.Add(new Vector3(i / (float)parts, -1f));
                points.Add(new Vector3(i / (float)parts, 1f));
                if (i < parts)
                    triangles.AddRange(new[] { i * 2, i * 2 + 1, i * 2 + 2, i * 2 + 2, i * 2 + 1, i * 2 + 3 });
            }
            int first = points.Count;
            points.AddRange(new[] { new Vector3(-1f, -1f, 1f), new Vector3(-1f, 1f, 1f), new Vector3(1f, 1f, 1f), new Vector3(1f, -1f, 1f) });
            triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            Mesh mesh = new Mesh { name = "iiMenu_Strip", vertices = points.ToArray(), triangles = triangles.ToArray() };
            mesh.UploadMeshData(true);
            return mesh;
        }

        private static Mesh Stones()
        {
            DisasterMesh made = new DisasterMesh(7);
            for (int i = 0; i < Rocks; i++)
                made.Piece(i, 0f, 0f, 0f).Rock(1f, new Color32(84, 76, 70, 0), i == 0 ? 2 : 1, 0.35f);
            return made.Build("Stones");
        }

        public override void Tick(float delta)
        {
            Send();
            float life = Life;
            Meteor biggest = null, warmest = null;
            foreach (Meteor one in stars)
                Trail(one, life);
            foreach (Meteor one in meteors)
            {
                if (age > one.gone)
                {
                    Show(one, false);
                    continue;
                }
                Trail(one, life);
                float since = age - one.at - one.flight;
                if (since < 0f)
                {
                    if (one.big)
                        biggest = one;
                    Pass(one, life);
                }
                if (!one.lands)
                    continue;
                if (since >= 0f && !one.hit)
                    Hit(one, life);
                Burn(one, since, life);
                if (since > 0f && (warmest == null || (one.to - ToyPlayer.Head).sqrMagnitude < (warmest.to - ToyPlayer.Head).sqrMagnitude))
                    warmest = one;
            }

            if (biggest != null)
                roar.place = Vector3.Lerp(biggest.from, biggest.to, (age - biggest.at) / biggest.flight);
            roar.volume = biggest == null ? 0f : life * Mathf.SmoothStep(0.15f, 1f, (age - biggest.at) / biggest.flight);
            if (warmest != null)
                fire.place = warmest.to;
            fire.volume = warmest == null ? 0f : life * 0.9f * Mathf.Exp((warmest.at + warmest.flight - age) / 8f);
        }

        // Everything that starts now. One that is already on its way when someone joins is seen for the rest of its flight
        private void Send()
        {
            for (; starAt <= age; nextStar++)
            {
                int roll = 100000 + nextStar * 8;
                // Later on many of them burn all the way down far behind the map
                bool far = starAt > Intro && Roll(roll + 7) < 0.6f;
                float seconds = far ? Roll(roll, 2.4f, 3.2f) : Roll(roll, 0.5f, 1.1f);
                if (starAt + seconds > age)
                    Star(roll, starAt, seconds, far);
                starAt += Roll(roll + 1, 0.3f, 1.9f) * (starAt < Intro ? 0.7f : Mathf.Lerp(1.4f, 0.55f, Wave(starAt)));
            }
            for (; BigAt(nextBig) <= age; nextBig++)
                if (BigAt(nextBig) + BigFlight > age)
                    Launch(80000 + nextBig * 12, BigAt(nextBig), true);
            for (; meteorAt <= age; nextMeteor++)
            {
                int roll = 500000 + nextMeteor * 12;
                // The big one has its moment for itself
                float hits = meteorAt + Flight - BigFlight;
                int near = Mathf.Max(0, (int)((hits - Intro) / BigEvery) - 1);
                bool crowded = false;
                for (int i = near; i < near + 3; i++)
                    crowded |= Mathf.Abs(BigAt(i) - hits) < 1f;
                if (meteorAt + Flight > age && !crowded)
                    Launch(roll, meteorAt, false);
                meteorAt += Mathf.Lerp(4.2f, 0.75f, Wave(meteorAt)) * Roll(roll + 1, 0.75f, 1.35f);
            }
        }

        private void Star(int roll, float at, float seconds, bool far)
        {
            Meteor star = stars[starSlot++ % MostStars];
            Vector3 up = Quaternion.Euler(-Roll(roll + 2, 24f, 62f), Roll(roll + 3, 0f, 360f), 0f) * Vector3.forward, go = (flying + Vector3.down * Roll(roll + 4, 0.3f, 0.7f)).normalized;
            float turn = Roll(roll + 3) * Mathf.PI * 2f, half = far ? 85f : Roll(roll + 5, 25f, 55f);
            Vector3 middle = spot + (far ? new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)) * Roll(roll + 2, 120f, 180f) - go * half : up * 185f);
            (star.from, star.to, star.smokes) = (middle - go * half, middle + go * half, far);
            (star.at, star.flight, star.gone, star.wide, star.number) = (at, seconds, at + seconds + (far ? 6f : 0.6f), far ? Roll(roll + 6, 0.45f, 0.95f) : Roll(roll + 6, 0.16f, 0.42f), Roll(roll + 7));
            star.trail.sharedMaterial.SetVector(tail, far ? new Vector4(42f, 3200f, 0f, 8f) : new Vector4(Roll(roll + 4, 22f, 55f), 3900f, Roll(roll + 7), 1f));
        }

        private void Launch(int roll, float at, bool big)
        {
            float flight = big ? BigFlight : Flight;
            if (at + flight > length - 3f || Close < 0.05f)
                return;
            float turn = Roll(roll + 2) * Mathf.PI * 2f, reach = (big ? 30f : 45f) * Mathf.Sqrt(size) * Mathf.Pow(Roll(roll + 3), 0.7f), steep = Roll(roll + 5, 0.72f, 1f);
            Vector3 side = Quaternion.Euler(0f, Roll(roll + 4, -7f, 7f), 0f) * flying, go = Vector3.down;
            Meteor one = meteors[slot++ % Most];
            Show(one, false);
            one.lands = false;
            // Steeper, closer to the spot and on another side of it when there is no map below, or a cliff in the way. The lowest one counts
            float lowest = float.MaxValue;
            for (int i = 0; i < 6 && lowest > spot.y + 5f; i++, reach *= 0.8f, steep *= 1.35f, turn += 2.4f)
            {
                Vector3 down = (side + Vector3.down * steep).normalized;
                Vector3 over = spot + new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)) * reach;
                if (!Physics.Raycast(over + Vector3.up * 70f, Vector3.down, out RaycastHit hit, 130f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                    continue;
                if (Physics.Raycast(hit.point - down * 90f, down, out RaycastHit first, 91f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                    hit = first;
                if (hit.point.y >= lowest)
                    continue;
                (lowest, go) = (hit.point.y, down);
                (one.to, one.normal, one.lands) = (hit.point, Vector3.Dot(hit.normal, go) > 0f ? -hit.normal : hit.normal, true);
            }
            if (!one.lands)
                (one.to, go) = (spot + Vector3.up * 60f, (side + Vector3.down * steep).normalized);
            float scale = Mathf.Lerp(0.8f, 1.25f, Roll(roll + 6)) * size;
            (one.at, one.flight, one.big, one.hit, one.dusted, one.rattled, one.number) = (at, flight, big, false, false, false, Roll(roll + 7));
            one.from = one.to - go * (big ? 235f : 175f);
            one.power = (big ? 7.5f : 3.1f) * scale;
            one.wide = (big ? 1.5f : 0.5f) * scale;
            one.gone = at + flight + Stay;
            one.trail.sharedMaterial.SetVector(tail, new Vector4(big ? 62f : 40f, big ? 3500f : 3250f, 0f, big ? 13f : 8f));

            // The sound of it is loudest when it is closest to you
            float nearest = Mathf.Clamp01(Vector3.Dot(ToyPlayer.Head - one.from, go) / Vector3.Distance(one.from, one.to));
            one.passAt = at + flight * nearest - (big ? 1.8f : 0.5f);
            if (age > one.passAt + 0.3f)
                one.passAt = float.MaxValue;
        }

        private void Pass(Meteor one, float life)
        {
            if (age < one.passAt)
                return;
            float nearest = (one.passAt + (one.big ? 1.8f : 0.5f) - one.at) / one.flight;
            one.passAt = float.MaxValue;
            DisasterAudio.Play(one.big ? "meteor_pass2" : "meteor_pass1", Vector3.Lerp(one.from, one.to, nearest), life * (one.big ? 1f : 0.85f), one.big ? 0.85f : Mathf.Lerp(0.9f, 1.25f, one.number), one.big ? 30f : 9f, one.big ? 220f : 75f);
        }

        private void Trail(Meteor one, float life)
        {
            bool shows = age <= one.gone && life > 0.001f;
            one.trail.enabled = shows;
            if (!shows)
                return;
            Material material = one.trail.sharedMaterial;
            material.SetVector(fromId, new Vector4(one.from.x, one.from.y, one.from.z, age - one.at));
            material.SetVector(toId, new Vector4(one.to.x, one.to.y, one.to.z, one.flight));
            material.SetVector(look, new Vector4(one.wide, one.smokes ? 1f : 0f, one.number, life));
            material.SetVector(drift, new Vector3(flying.z, 0.35f, -flying.x) * 0.7f);
        }

        private void Hit(Meteor one, float life)
        {
            one.hit = true;
            Vector3 over = one.to + one.normal * (one.power * 0.2f);
            float away = Vector3.Distance(one.to, ToyPlayer.Head);
            if (one.big)
                DisasterFx.Flash(over + Vector3.up * 2f, 0.35f * life);
            DisasterPlayer.Blast(over, (one.big ? 27f : 19f) * strength * life, one.power * (one.big ? 3.4f : 4.2f), one.big ? 3f : 2f);
            DisasterPlayer.Shake(one.to, (one.big ? 1.3f : 0.7f) * life, one.big ? 130f : 48f);
            string sound = one.big ? "meteor_big" : (away < 42f ? "meteor_hit" : "meteor_far") + (one.number < 0.5f ? 1 : 2);
            DisasterAudio.Play(sound, one.to, life, near: one.big ? 60f : 16f, far: one.big ? 500f : 260f, late: true);
            if (one.big && away < 60f)
                DisasterAudio.Play("meteor_hit2", one.to, life, 0.8f, 20f, 200f, true);

            // What it throws out. Every rock looks for the place where it comes down
            for (int i = 0; i < Rocks; i++)
            {
                float turn = (i + Random.value) * Mathf.PI * 2f / Rocks, big = i == 0 ? one.power * 0.09f : one.power * Random.Range(0.018f, 0.06f);
                Vector3 go = i == 0 ? Vector3.zero : (one.normal * Random.Range(0.7f, 1.6f) + Quaternion.LookRotation(one.normal) * new Vector3(Mathf.Cos(turn), Mathf.Sin(turn))) * (Mathf.Sqrt(one.power) * Random.Range(1.8f, 4.2f));
                Vector3 at = one.to + one.normal * 0.05f;
                float time = 0f;
                for (bool flies = i > 0; flies && time < 3.2f;)
                {
                    Vector3 next = one.to + go * (time + 0.3f) + Vector3.down * (4.9f * (time + 0.3f) * (time + 0.3f));
                    flies = !Physics.Linecast(at, next, out RaycastHit stop, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore);
                    time += flies ? 0.3f : 0.3f * stop.distance / Mathf.Max(Vector3.Distance(at, next), 0.01f);
                    at = flies ? next : stop.point;
                }
                one.flies[i] = new Vector4(go.x, go.y, go.z, time);
                one.downs[i] = new Vector4(at.x, at.y, at.z, big);
            }
            Material rocks = one.rocks.sharedMaterial;
            rocks.SetVectorArray(fly, one.flies);
            rocks.SetVectorArray(land, one.downs);

            one.crater.transform.SetPositionAndRotation(one.to, Quaternion.FromToRotation(Vector3.up, one.normal) * Quaternion.Euler(0f, one.number * 360f, 0f));
            one.crater.transform.localScale = Vector3.one * (one.power * 0.42f * 4f);
            one.blast.transform.SetPositionAndRotation(one.to + Vector3.up * (one.power * 0.85f), Quaternion.identity);
            one.blast.transform.localScale = Vector3.one * (one.power * 4.7f);
        }

        // The shock drives the dust away over the ground
        private void Dust(Meteor one)
        {
            one.dusted = true;
            if (Vector3.Distance(one.to, ToyPlayer.Head) > 140f)
                return;
            int count = 10 + 8 * DisasterFx.Quality;
            Quaternion flat = Quaternion.LookRotation(one.normal);
            for (int i = 0; i < count; i++)
            {
                float turn = (i + Random.value) * Mathf.PI * 2f / count;
                Vector3 go = flat * new Vector3(Mathf.Cos(turn), Mathf.Sin(turn), Random.Range(0.06f, 0.2f));
                dust.Puff(one.to + go * (one.power * Random.Range(0.8f, 1.1f)), go * (one.power * Random.Range(1.2f, 2.4f)), new Color(dirt.r, dirt.g, dirt.b, Random.Range(0.25f, 0.5f) * (one.big ? 0.6f : 1f)), one.power * (one.big ? 0.7f : 1f) * Random.Range(0.3f, 0.5f), Random.Range(2f, 4.2f));
            }
        }

        private void Burn(Meteor one, float since, float life)
        {
            float cloud = one.big ? 10f : 6.5f, left = Mathf.Clamp01((Stay - since) / 3f) * life;
            bool shows = since >= 0f && life > 0.001f;
            one.blast.enabled = shows && since < cloud;
            one.crater.enabled = one.rocks.enabled = shows;
            one.sparks.enabled = shows && since < 3f;
            Vector4 place = new Vector4(one.to.x, one.to.y, one.to.z, since);
            if (one.blast.enabled)
            {
                Material blast = one.blast.sharedMaterial;
                blast.SetVector(placeId, place);
                blast.SetVector(look, new Vector4(one.power, 14f + 9f * DisasterFx.Quality, one.number * 9f, life));
                blast.SetVector(dirtId, new Vector4(dirt.linear.r, dirt.linear.g, dirt.linear.b, cloud));
            }
            if (shows)
            {
                one.crater.sharedMaterial.SetVector(craterId, new Vector4(since, one.number * 5f, left * Mathf.Clamp01(since * 8f)));
                one.crater.sharedMaterial.SetVector(dirtId, dirt.linear);
                one.rocks.sharedMaterial.SetVector(placeId, place);
                one.rocks.sharedMaterial.SetVector(look, new Vector4(left, 0f));
            }
            if (one.sparks.enabled)
            {
                one.sparks.sharedMaterial.SetVector(placeId, place);
                one.sparks.sharedMaterial.SetVector(way, new Vector4(one.normal.x, one.normal.y, one.normal.z, 9f * Mathf.Sqrt(one.power)));
                one.sparks.sharedMaterial.SetVector(look, new Vector4(0.012f * Mathf.Sqrt(one.power), one.number, life));
            }

            // Its light falls on the map before it does. With less flashing it gets bright slower and less
            float calm = DisasterFx.NoFlash ? 0.35f : 1f;
            float coming = Mathf.Clamp01(1f + since / (one.big ? 4.5f : 1.1f));
            float bright = since < 0f ? coming * coming * (one.big ? 1f : 0.55f) : (1.7f * Mathf.Exp(-since * 2.4f) + 0.5f * Mathf.Exp(-since * 0.55f)) * Mathf.Lerp(0.5f, 1f, since * 12f);
            bright *= life * calm;
            one.light.enabled = bright > 0.02f;
            if (one.light.enabled)
            {
                Vector3 middle = since < 0f ? Vector3.Lerp(one.to, one.from, -since / one.flight) : one.to + one.normal * (one.power * (0.5f + 0.25f * Mathf.Min(since, 2f)));
                float reach = one.power * (since < 0f ? one.big ? 11f : 8f : 9f);
                Color warm = Color.Lerp(new Color(1f, 0.3f, 0.07f), new Color(1f, 0.7f, 0.38f), since < 0f ? 0.8f : Mathf.Exp(-since * 2f));
                one.light.sharedMaterial.SetVector(placeId, new Vector4(middle.x, middle.y, middle.z, reach));
                one.light.sharedMaterial.SetVector(glow, warm * (bright * 2.6f));
                one.light.transform.position = middle;
                one.light.transform.localScale = Vector3.one * (reach * 2f);
            }

            if (since > 0.22f && !one.dusted)
                Dust(one);
            if (since < 0.7f || one.rattled)
                return;
            one.rattled = true;
            DisasterAudio.Play("meteor_rocks", one.to, life * 0.8f, one.big ? 0.8f : 0f, one.big ? 14f : 6f, one.big ? 110f : 55f, true);
        }

        private static void Show(Meteor one, bool on) => one.trail.enabled = one.blast.enabled = one.crater.enabled = one.rocks.enabled = one.sparks.enabled = one.light.enabled = on;

        /// <summary>The shock of each hit goes out over the map as a gust.</summary>
        public override Vector3 Wind(Vector3 point)
        {
            Vector3 air = Vector3.zero;
            foreach (Meteor one in meteors)
            {
                if (one == null || !one.hit)
                    continue;
                Vector3 out2 = point - one.to;
                float far = out2.magnitude, since = age - one.at - one.flight - far / 110f;
                if (since < 0f || since > 2f || far < 0.5f)
                    continue;
                air += out2 / far * ((one.big ? 19f : 9f) * DisasterForce.Falloff(far, one.power * (one.big ? 10f : 13f)) * Mathf.Exp(-since * 3.2f));
            }
            return air * (strength * Life);
        }

        public override void Paint(DisasterMood mood)
        {
            float life = Ease(5f, 9f) * Close;
            mood.AddDark(0.72f * life, new Color32(214, 176, 178, 255));
            mood.AddHaze(new Color32(78, 62, 68, 255), 0.0028f * life);
            mood.AddSky(0.94f * life, new Color32(14, 20, 42, 255), new Color32(118, 84, 80, 255), 0.5f);
        }

        public override void End()
        {
            foreach (Material material in materials)
                DisasterFx.Forget(material);
            dust.End();
            roar.End();
            fire.End();
        }
    }
}
