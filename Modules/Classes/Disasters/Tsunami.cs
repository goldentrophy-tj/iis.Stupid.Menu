/*
 * ii's Stupid Menu  Modules/Classes/Disasters/Tsunami.cs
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
    /// <summary>A breaking front that comes from behind its spot and crosses the map, and the flood it leaves behind.</summary>
    public sealed class Tsunami : Disaster
    {
        private const float Reach = 130f, Start = 105f, Speed = 11f;

        private static readonly int spotId = Shader.PropertyToID("_Spot"), way = Shader.PropertyToID("_Way"), frontId = Shader.PropertyToID("_Front"), level = Shader.PropertyToID("_Level"),
            skyUp = Shader.PropertyToID("_SkyUp"), skyLow = Shader.PropertyToID("_SkyLow"), water = Shader.PropertyToID("_Water"), foam = Shader.PropertyToID("_Foam"), detail = Shader.PropertyToID("_Detail"), share = Shader.PropertyToID("_Share");

        private Material sea, spray, debris;
        private Material[] shaped;
        private DisasterSmoke mist;
        private DisasterLoop far, roar, flood, under;
        private int wave = -1, hitWave = -1;
        private float waveAt, nextAt, front, crest, after, before, sunk, mistAt, wallAt, floorAt;
        private bool floor = true;

        protected override float Rise => 4f;
        protected override float Fade => 10f;

        private float Flood => 2.6f * Mathf.Sqrt(size);
        private float Since => age - waveAt;
        private float Bend1 => Roll(1) * 6.28f;
        private float Bend2 => Roll(2) * 6.28f;
        private Vector3 Sideways => Quaternion.Euler(0f, heading, 0f) * Vector3.right;

        /// <summary>The height of the water over a point, and how far that point is behind the front. DisasterTsunami.hlsl has the same math.</summary>
        private float Surface(Vector3 point, out float behind)
        {
            point -= spot;
            float side = Vector3.Dot(point, Sideways);
            behind = front + size * (3f * Mathf.Sin(side * 0.045f + Bend1) + 1.2f * Mathf.Sin(side * 0.13f + Bend2)) - Vector3.Dot(point, Facing);
            float top = crest * (1f + 0.14f * Mathf.Sin(side * 0.07f + Bend1) + 0.07f * Mathf.Sin(side * 0.19f + Bend2 + age * 0.6f));
            float low = before < 0f ? Mathf.Lerp(before, Mathf.Min(after, 0f), Mathf.SmoothStep(0f, 1f, behind / (1.5f * size) + 1f)) : before;
            float rise = 0.3f * Mathf.SmoothStep(0f, 1f, behind / (1.6f * size)) + 0.7f * Mathf.SmoothStep(0f, 1f, (behind - 1.2f * size) / (4.3f * size));
            float tail = Mathf.Exp(Mathf.Min((5.5f * size - behind) / (13f * size), 0f));
            return spot.y + Mathf.Lerp(low, after + Mathf.Max(top - after, 0f) * tail, rise);
        }

        // Only depends on the age, so someone who comes late is at the same wave
        private void Waves()
        {
            if (wave < 0)
                (wave, waveAt, nextAt) = (0, Mathf.Min(5f, length * 0.12f), Mathf.Min(5f, length * 0.12f) + Roll(100, 55f, 90f));
            while (age >= nextAt && (nextAt + 35f < length || age < length - 60f))
                (wave, waveAt, nextAt) = (wave + 1, nextAt, nextAt + Roll(101 + wave, 55f, 90f));
            float left = Mathf.SmoothStep(0f, 1f, (length - age) / Fade);
            float went = -Start + Speed * Since;
            front = Mathf.Min(went, Reach + 12f * size);
            crest = 8.5f * size * (wave == 0 ? 1f : Roll(300 + wave, 0.6f, 1f)) * Mathf.SmoothStep(0f, 1f, Since / 3f) * left * (1f - Mathf.SmoothStep(0f, 1f, (went - Reach + 10f) / 40f));
            after = Mathf.Lerp(-5f, Flood * (1f - 0.45f * Mathf.SmoothStep(0f, 1f, (Since - 25f) / 30f)), left);
            before = wave == 0 ? -12f : Mathf.Lerp(-5f, Flood * 0.55f, left);
        }

        public override void Begin()
        {
            sea = DisasterFx.Make("DisasterTsunami");
            DisasterFx.Renderer("Water", root, Own(Sheet()), sea, true);
            spray = DisasterFx.Make("DisasterTsunamiSpray");
            spray.SetTexture("_Puffs", DisasterFx.Asset<Texture2D>("DisasterPuffs"));
            DisasterFx.Renderer("Spray", root, Own(DisasterFx.Quads(5000)), spray, true);
            debris = DisasterFx.Make("DisasterTsunamiDebris");
            shaped = new[] { sea, spray, debris };
            DisasterFx.Renderer("Flotsam", root, Own(Flotsam()), debris, true);
            mist = new DisasterSmoke(root, 130, 0.25f, -1.2f, 2.4f, 2f, spray: true);

            far = DisasterAudio.Loop("tsunami_far");
            (far.near, far.far, far.muffle) = (70f, 400f, 0.4f);
            roar = DisasterAudio.Loop("tsunami_front");
            (roar.near, roar.far) = (14f, 150f);
            flood = DisasterAudio.Loop("tsunami_flood");
            under = DisasterAudio.Loop("tsunami_under");
            under.muffle = 0f;
            DisasterAudio.Warm("tsunami_crash1", "tsunami_crash2", "tsunami_crash3", "debris1", "debris2", "debris3");
            Waves();
            if (Since > 3f)
                hitWave = Surface(ToyPlayer.Head, out float behind) > -999f && behind > 0f ? wave : wave - 1;
        }

        // Rows are close together at the front, columns near the middle
        private static Mesh Sheet()
        {
            System.Collections.Generic.List<float> rows = new System.Collections.Generic.List<float>(), columns = new System.Collections.Generic.List<float>();
            for (float at = -2f * Reach - 8f; at < 2f * Reach + 8f; at += at < -3f ? Mathf.Max(0.5f, -at * 0.16f) : at < 14f ? 0.3f : Mathf.Max(0.35f, (at - 11f) * 0.13f))
                rows.Add(at);
            rows.Add(2f * Reach + 8f);
            for (float at = -Reach; at < Reach; at += Mathf.Abs(at) < 62f ? 0.62f : 2f)
                columns.Add(at);
            columns.Add(Reach);
            Vector3[] points = new Vector3[rows.Count * columns.Count];
            int[] triangles = new int[(rows.Count - 1) * (columns.Count - 1) * 6];
            int next = 0;
            for (int row = 0; row < rows.Count; row++)
                for (int column = 0; column < columns.Count; column++)
                {
                    int a = row * columns.Count + column, b = a + columns.Count;
                    points[a] = new Vector3(columns[column], 0f, rows[row]);
                    if (row == rows.Count - 1 || column == columns.Count - 1)
                        continue;
                    (triangles[next++], triangles[next++], triangles[next++]) = (a, a + 1, b);
                    (triangles[next++], triangles[next++], triangles[next++]) = (a + 1, b + 1, b);
                }
            return new Mesh { name = "iiMenu_Tsunami", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, vertices = points, triangles = triangles };
        }

        private static Mesh Flotsam()
        {
            DisasterMesh mesh = new DisasterMesh(23);
            Color32 wood = new Color32(128, 100, 70, 0), pale = new Color32(164, 140, 104, 0), bark = new Color32(78, 62, 48, 0), leaf = new Color32(70, 88, 42, 0), metal = new Color32(136, 142, 144, 0), red = new Color32(138, 58, 44, 0), blue = new Color32(52, 84, 112, 0);
            for (int i = 0; i < 230; i++)
            {
                mesh.At(Vector3.zero, Quaternion.identity).Piece(mesh.Next(0f, 1f), mesh.Next(0f, 1f), mesh.Next(0f, 1f), mesh.Next(0f, 0.06f));
                if (i < 80)
                    mesh.Box(new Vector3(mesh.Next(0.1f, 0.24f), 0.04f, mesh.Next(0.6f, 2.4f)), i % 3 == 0 ? pale : wood, 0.012f);
                else if (i < 130)
                    mesh.Branch(mesh.Next(0.8f, 2.6f), mesh.Next(0.02f, 0.06f), bark);
                else if (i < 142)
                    mesh.Stick(Vector3.back * mesh.Next(1.2f, 2.6f), Vector3.forward * mesh.Next(1.2f, 2.6f), 0.2f, 0.13f, bark, 8).Stick(Vector3.forward * 0.6f, new Vector3(0.5f, 0.5f, 1.3f), 0.07f, 0.03f, bark);
                else if (i < 156)
                    for (int plank = 0; plank < 5; plank++)
                        mesh.At(new Vector3((plank - 2) * 0.24f, 0f, 0f), Quaternion.identity).Box(new Vector3(0.19f, 0.03f, 1.1f), pale, 0.01f).At(new Vector3(0f, -0.07f, (plank - 2) * 0.24f), Quaternion.identity).Box(new Vector3(1.15f, 0.08f, 0.09f), wood, 0.01f);
                else if (i < 166)
                    mesh.Box(Vector3.one * mesh.Next(0.45f, 0.7f), wood, 0.02f);
                else if (i < 176)
                    mesh.Stick(Vector3.back * 0.45f, Vector3.forward * 0.45f, 0.29f, 0.29f, i % 2 == 0 ? red : blue, 12);
                else if (i < 184)
                    mesh.Box(new Vector3(0.9f, 0.015f, 1.7f), metal, 0.05f);
                else
                    for (int one = 0; one < 7; one++)
                        mesh.At(new Vector3(mesh.Next(-0.5f, 0.5f), 0.02f, mesh.Next(-0.5f, 0.5f)), Quaternion.Euler(0f, mesh.Next(0f, 360f), 0f)).Leaf(mesh.Next(0.1f, 0.24f), leaf);
            }
            return mesh.Build("Flotsam");
        }

        public override void Tick(float delta)
        {
            Waves();
            Vector3 head = ToyPlayer.Head, eye = ToyPlayer.Camera.position, ahead = Facing;
            float life = Life, shown = Mathf.Clamp01((length - age) / 2.5f) * Close, flow = Mathf.Clamp01(1.25f - Since / 70f) * 2f * Mathf.Sqrt(strength);
            foreach (Material one in shaped)
            {
                one.SetVector(spotId, new Vector4(spot.x, spot.y, spot.z, Reach));
                one.SetVector(way, new Vector4(ahead.x, ahead.z, Bend1, Bend2));
                one.SetVector(frontId, new Vector4(front, crest, size, age));
                one.SetVector(level, new Vector4(after, before, shown, flow));
            }
            Color white = ((Color)new Color32(232, 230, 221, 255)).linear;
            sea.SetVector(foam, white);
            spray.SetVector(foam, white);
            sea.SetVector(water, ((Color)new Color32(58, 82, 74, 255)).linear);
            sea.SetFloat(detail, DisasterFx.Quality);
            spray.SetFloat(share, DisasterFx.Quality == 0 ? 0.25f : DisasterFx.Quality == 1 ? 0.6f : 1f);

            float top = Surface(eye, out _), behind;
            sunk = Mathf.MoveTowards(sunk, floor && eye.y < top - 0.03f ? shown : 0f, delta * (8f + 30f * Mathf.Clamp01(top - eye.y)));
            top = Surface(head, out behind);
            float side = Vector3.Dot(head - spot, Sideways), high = Mathf.Clamp01(crest / (4f * size)), dull = 1f - sunk * 0.8f;
            Vector3 nearest = spot + Sideways * Mathf.Clamp(side, -Reach, Reach) + ahead * Mathf.Min(front, Reach) + Vector3.up * (crest * 0.5f);
            float wet = Mathf.Clamp01(after / Flood) * (behind > 0f || before > 0f ? 1f : 0f);
            far.place = nearest;
            far.volume = Mathf.Clamp01(age / 3f) * (wave == 0 && Since < 3f ? 0.8f : high) * dull * Close;
            roar.place = nearest;
            roar.volume = high * dull * Close;
            roar.pitch = 0.9f + 0.08f * Drift(age * 0.3f, 1);
            flood.volume = wet * (0.25f + 0.35f * flow) * Mathf.Clamp01(1f - (head.y - top) / 14f) * dull * Close;
            under.volume = sunk;

            if (Time.time > floorAt)
            {
                floorAt = Time.time + 0.1f;
                floor = Physics.Raycast(head + Vector3.up * 0.1f, Vector3.down, 90f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore);
            }
            if (high <= 0.1f)
                return;
            float gap = Mathf.Abs(behind);
            if (gap < 45f)
                DisasterPlayer.Shake(head, 0.3f * high * (1f - gap / 45f) * strength * life, 10f);
            if (behind > 0f && hitWave < wave)
            {
                hitWave = wave;
                if (head.y < spot.y + crest && floor)
                    DisasterPlayer.Blast(head - ahead * 1.2f - Vector3.up * 0.6f, 9f * Mathf.Sqrt(strength) * high * life, 9f, 1.5f);
                DisasterAudio.Play("tsunami_crash1", head - ahead * 3f, 0.95f * high, near: 10f, far: 60f);
            }
            if (gap > 90f)
                return;
            Color damp = new Color(1f, 0.99f, 0.95f);
            if (age > mistAt)
            {
                mistAt = age + (DisasterFx.Quality == 0 ? 0.1f : 0.03f);
                bool high2 = Random.value < 0.6f;
                Vector3 place = Line(side + Random.Range(-45f, 45f), high2 ? 4f * size : 0f);
                place.y = spot.y + (high2 ? crest * Random.Range(0.85f, 1.05f) : Random.Range(0.3f, 1.4f) * size);
                damp.a = (high2 ? 0.62f : 0.72f) * high;
                mist.Puff(place, ahead * (high2 ? Speed * 1.05f : Speed * 1.35f) + Vector3.up * (high2 ? 3f : 2f), damp, Random.Range(2.2f, 5f) * size, Random.Range(1f, 1.9f));
            }
            // Where it runs into a wall it shoots up
            if (age < wallAt)
                return;
            wallAt = age + 0.09f;
            Vector3 from = Line(side + Random.Range(-26f, 26f), 2.5f * size);
            from.y = spot.y + Random.Range(0.8f, 5f) * size;
            if (!Physics.Raycast(from, ahead, out RaycastHit hit, 4.5f * size, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) || hit.normal.y > 0.5f || Vector3.Dot(hit.normal, ahead) > -0.3f)
                return;
            wallAt = age + 0.28f;
            damp.a = 0.75f * high;
            for (int i = 0; i < 7; i++)
                mist.Puff(hit.point + hit.normal * 0.4f + Random.insideUnitSphere * (0.9f * size), (hit.normal * Random.Range(1f, 3.5f) + Vector3.up * Random.Range(4f, 11f) + Random.insideUnitSphere * 2f) * Mathf.Sqrt(size), damp, Random.Range(0.8f, 1.8f) * size, Random.Range(0.8f, 1.5f));
            DisasterAudio.Play(Random.value < 0.7f ? "tsunami_crash" + Random.Range(2, 4) : "debris" + Random.Range(1, 4), hit.point, 0.7f * high, near: 8f, far: 70f);
        }

        /// <summary>The place so many meters behind the front, at the height of the spot.</summary>
        private Vector3 Line(float side, float behind) =>
            spot + Sideways * side + Facing * (front + size * (3f * Mathf.Sin(side * 0.045f + Bend1) + 1.2f * Mathf.Sin(side * 0.13f + Bend2)) - behind);

        /// <summary>The air the front pushes ahead of itself. It is never quite 0, so DisasterPlayer looks for walls on the side the water comes from.</summary>
        public override Vector3 Wind(Vector3 point)
        {
            if (Close <= 0f)
                return Vector3.zero;
            float top = Surface(point, out float behind);
            float blow = point.y < top ? 0f : Mathf.Clamp01(crest / (8f * size)) * Mathf.Clamp01(1f - Mathf.Abs(behind) / (22f * size)) * 9f * Mathf.Sqrt(strength);
            return Facing * Mathf.Max(blow, 1.05f);
        }

        public override Vector3 Push(Vector3 velocity, float delta)
        {
            if (Close <= 0f)
                return velocity;
            Vector3 head = ToyPlayer.Head;
            float scale = ToyPlayer.Scale, top = Surface(head, out float behind), wet = Mathf.Clamp01((top - head.y) / (0.5f * scale) + 1.5f);
            if (wet <= 0f || behind < 0f && before < 0f || Mathf.Abs(Vector3.Dot(head - spot, Sideways)) > Reach || Mathf.Abs(Vector3.Dot(head - spot, Facing)) > Reach)
                return velocity;
            if (!floor)
            {
                // Out of the map. It lets go, so that DisasterPlayer brings the player back
                DisasterPlayer.Slip(0.2f);
                return velocity;
            }
            float power = Mathf.Sqrt(strength), open = Mathf.Lerp(0.4f, 1f, DisasterPlayer.Exposed);
            float push = Mathf.Clamp01(crest / (4f * size)) * (1f - Mathf.SmoothStep(0f, 1f, (behind - 8f * size) / (8f * size))) * (behind > 0f ? 1f : 0f);
            if (push > 0.25f)
                DisasterPlayer.Slip(0.15f);
            float swirl = age * 0.05f;
            Vector3 current = Facing * (1.1f * Mathf.Clamp01(1.25f - Since / 70f) + 0.2f) + new Vector3(Mathf.Sin(head.z * 0.13f + swirl + Bend1), 0f, Mathf.Sin(head.x * 0.13f - swirl + Bend2)) * 0.8f;
            Vector3 stream = Vector3.Lerp(current * power, Facing * (Speed * Mathf.Clamp(0.7f * power, 0.3f, 0.86f)), push) * open;
            stream.y = Mathf.Clamp((top + 0.8f * scale - head.y) * 2.2f, -0.6f, Mathf.Lerp(2.5f, 6f, push));
            velocity.y += DisasterForce.Gravity * wet * delta;
            return Vector3.Lerp(velocity, DisasterForce.Flow(velocity, stream, delta, Mathf.Lerp(3f, 2f, push)), wet);
        }

        public override void Paint(DisasterMood mood)
        {
            float life = Ease(4f, 8f) * Close;
            mood.AddDark(0.34f * life, new Color32(222, 226, 226, 255));
            mood.AddHaze(new Color32(142, 148, 148, 255), 0.0032f * life);
            mood.AddSky(life, new Color32(72, 80, 86, 255), new Color32(186, 192, 192, 255), 1.3f, 0.25f);
            if (sunk > 0f)
            {
                mood.AddHaze(new Color32(52, 74, 66, 255), 0.42f * sunk);
                mood.AddDark(0.55f * sunk, new Color32(184, 212, 198, 255));
            }
            sea.SetVector(skyUp, mood.skyDark.linear);
            sea.SetVector(skyLow, mood.skyLight.linear);
        }

        public override void End()
        {
            far.End();
            roar.End();
            flood.End();
            under.End();
            mist.End();
            DisasterFx.Forget(sea);
            DisasterFx.Forget(spray);
            DisasterFx.Forget(debris);
        }
    }
}
