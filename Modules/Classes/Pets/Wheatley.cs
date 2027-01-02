/*
 * ii's Stupid Menu  Modules/Classes/Pets/Wheatley.cs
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

using iiMenu.Modules.Classes.Anime;
using iiMenu.Modules.Classes.Toys;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using static iiMenu.Modules.Classes.Pets.Pixiu;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes.Pets
{
    /// <summary>Wheatley from Portal 2, the round core with the blue eye, or the Space Core, which has the same body and a yellow eye. He rolls around, and his eyelids and handles show how he feels.</summary>
    public sealed class Wheatley : AnimePet
    {
        private const int Shell = 0, Face = 1, Eye = 2, Lid = 3, Bar = 4, Arm = 5, Knob = 6, SpaceEye = 7;
        private const float Wide = 0.13f, High = 0.112f, Deep = 0.115f, Radius = 0.117f, LidHigh = 0.055f, LidTop = 0.053f, EyeSize = 0.036f;
        private static readonly Vector3 Middle = V(0f, 0.2f, 0f), Pivot = V(0.112f, 0.066f, 0.022f), Grip = V(0.121f, 0.058f, 0.006f);
        private static Task<Part[]> model;

        private static readonly string[] chats =
        {
            "I've got a plan. Mostly.", "Not lost. Exploring.", "Did you hear that? No? Good.", "Rolling. Very dignified.", "Left. No, right. Left.",
            "I'd wave, but, you know.", "Very tall trees, these.", "Don't mind me. Just looking.", "Monkeys. Lovely. Loud."
        };
        private static readonly string[] lifts = { "Oh! Up we go, then.", "Careful, careful!", "Ooh, I can see everything.", "Good grip. Really good grip." };
        private static readonly string[] drops = { "Still in one piece! I think.", "Right. Ground's down there.", "Bit of warning next time?" };
        private static readonly string[] pets = { "Oh! That's... actually nice.", "Aw, cheers, mate.", "Mind the eye!" };

        private static readonly string[] spaceLifts = { "Liftoff! Liftoff!", "Higher! Higher!", "Is this space? Almost!", "Countdown! Ten! Nine! One!" };
        private static readonly string[] spaceDrops = { "Gravity! Boo, gravity!", "Landed. Wrong planet.", "Again! Throw me higher!" };
        private static readonly string[] spacePets = { "Hi! Hi! You like stars?", "Friend! Rocket friend!", "Best astronaut!" };

        public const float FaintSeconds = 3.5f;

        private readonly bool space;
        private readonly Transform holder;
        private Transform body, eye;
        private readonly Transform[] lids = new Transform[2], handles = new Transform[2];
        private readonly List<MeshRenderer> painted = new List<MeshRenderer>(), lit = new List<MeshRenderer>();
        private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        private Color tint = Color.white;
        private Vector3 last, flow, gaze, wantGaze;
        private float age, rest, held, lean, touched, scared, happyUntil, touchUntil, snoreAt, gazeAt, talkAt, quietUntil, cock, wantCock;
        private float upper = 0.031f, lower = 0.031f, upperSwing, lowerSwing;
        private float rolling, height = 0.13f;
        private Quaternion spin;
        private bool carried;
        private float hushUntil, faintUntil, groanAt = float.MaxValue, limp;
        private string groanShare;
        private readonly string voiceShare;
        private float babbleAt, thrownAt = float.MinValue;

        public override bool Purrs => false;
        public override bool HasHandles => true;
        // No mouth, so it carries the ball on its lower handle
        public override Vector3 Mouth(out Quaternion way)
        {
            way = body != null ? body.rotation : holder.rotation;
            return body != null ? body.TransformPoint(new Vector3(0f, -0.075f, 0.1f)) : holder.position;
        }

        public override bool Grab(Vector3 hand, float reach, out Vector3 hold, out Quaternion pose)
        {
            hold = Vector3.zero;
            pose = body != null ? body.rotation : Quaternion.identity;
            if (body == null)
                return false;
            float nearest = reach;
            for (int i = 0; i < 2; i++)
            {
                float way = i == 0 ? 1f : -1f, x = Mathf.Clamp(handles[i].InverseTransformPoint(hand).x, -0.1f, 0.1f), away = Vector3.Distance(hand, handles[i].TransformPoint(V(x, Grip.y + 0.005f, Grip.z)));
                if (away > nearest)
                    continue;
                nearest = away;
                hold = Middle + V(x * way, (Pivot.y + Grip.y + 0.005f) * way, Pivot.z + Grip.z);
            }
            return nearest < reach;
        }

        public Wheatley(Transform holder, bool space = false, string share = null)
        {
            this.space = space;
            this.holder = holder;
            voiceShare = share;
            last = holder.position;
            spin = holder.rotation;
            talkAt = Time.time + Random.Range(6f, 15f);
            model ??= Task.Run(Sculpt);
            if (space)
                ToyKit.Warm("corethrown", "corespace", "corebabble");
            else
                ToyKit.Warm("corefall", "corethud", "coregroan", "corehello", "corelookup", "corenag", "coreland", "coretagged", "coretag", "corechased");
        }

        public override void Paint(Color color)
        {
            if (body == null || color == tint)
                return;
            tint = color;
            Dye(painted, color);
        }

        private void Dye(List<MeshRenderer> renderers, Color color)
        {
            block.SetColor("_BaseColor", color);
            foreach (MeshRenderer renderer in renderers)
                renderer.SetPropertyBlock(block);
        }

        public override void Happy()
        {
            happyUntil = Time.time + 1.6f;
            rest = Mathf.Min(rest, 3f);
            if (body != null && Time.time > quietUntil)
                Talk(space ? spacePets : pets);
        }

        public override void Touch(Vector3 hand)
        {
            touchUntil = Time.time + 0.25f;
            lean = Mathf.Clamp(holder.InverseTransformPoint(hand).x * 160f, -16f, 16f);
            rest = Mathf.Min(rest, 3f);
        }

        /// <summary>Says one of Wheatley's voice lines. The Space Core babbles by itself.</summary>
        public void Speak(string sound, string share)
        {
            if (space || body == null)
                return;
            hushUntil = Time.time + 3f;
            quietUntil = Mathf.Max(quietUntil, hushUntil);
            talkAt = Mathf.Max(talkAt, Time.time + 8f);
            ToyWorld.PlayOn(body, sound, AnimeFx.PetVolume, 1f, share);
        }

        public void Launch()
        {
            if (!space || body == null)
                return;
            thrownAt = Time.time;
            Babble("corethrown");
        }

        private void Babble(string sound)
        {
            babbleAt = Time.time + 0.5f;
            ToyWorld.PlayOn(body, sound, AnimeFx.PetVolume, 1f, voiceShare);
        }

        public void Faint(string share)
        {
            if (space && body != null)
                ToyWorld.Hush(body);
            faintUntil = Time.time + FaintSeconds;
            happyUntil = 0f;
            Speak("corethud", share);
            groanAt = Time.time + Random.Range(1f, 1.5f);
            groanShare = share;
        }

        private void Talk(string[] lines)
        {
            if (Time.time < hushUntil || Time.time < faintUntil)
                return;
            quietUntil = Time.time + 15f;
            talkAt = Time.time + Random.Range(22f, 40f);
            float size = holder.lossyScale.y;
            ToyWorld.Say(holder.position + Vector3.up * (0.5f * size), lines[Random.Range(0, lines.Length)], space ? C(255, 232, 110) : C(170, 220, 255), 0.3f * Mathf.Clamp(size, 0.6f, 3f), 2.2f);
        }

        #region Model

        private static Color Light(Color color, Vector3 normal)
        {
            float light = 0.86f + normal.y * 0.13f + Mathf.Max(0f, normal.z) * 0.05f, shine = Mathf.Pow(Mathf.Clamp01(Vector3.Dot(normal, V(-0.35f, 0.75f, 0.56f))), 14f);
            color = Color.Lerp(new Color(color.r * light * 0.97f, color.g * light, Mathf.Min(1f, color.b * light * 1.03f)), Color.white, shine * 0.3f);
            color.a = 1f;
            return color;
        }

        // Goes once around the Y axis along a list of (radius, height) corners
        private static Func<float, float, (Vector3, Vector3)> Lathe(params Vector2[] corners) => (u, v) =>
        {
            float at = v * (corners.Length - 1), around = u * Mathf.PI * 2f;
            int one = Mathf.Min((int)at, corners.Length - 2);
            Vector2 spot = Vector2.Lerp(corners[one], corners[one + 1], at - one), way = corners[one + 1] - corners[one];
            Vector3 side = V(Mathf.Sin(around), 0f, Mathf.Cos(around));
            return (side * spot.x + Vector3.up * spot.y, (side * way.y - Vector3.up * way.x).normalized);
        };

        private static float Front(float x, float y) =>
            Deep * Mathf.Sqrt(Mathf.Max(0f, 1f - x * x / (Wide * Wide) - y * y / (High * High)));

        private static (Vector3, Vector3) Pipe(Func<float, Vector3> path, float u, float v, float radius, float flat = 1f)
        {
            Vector3 way = (path(Mathf.Min(1f, v + 0.004f)) - path(Mathf.Max(0f, v - 0.004f))).normalized, side = Vector3.Cross(way, Vector3.forward).normalized;
            float around = u * Mathf.PI * 2f, across = Mathf.Cos(around), along = Mathf.Sin(around);
            return (path(v) + (side * (across * flat) + Vector3.forward * along) * radius, (side * across + Vector3.forward * (along * flat)).normalized);
        }

        // 0 in the middle of a hexagon and 0.5 on its edge
        private static float Hexagon(float x, float y, float size)
        {
            const float high = 1.7320508f;
            x /= size;
            y /= size;
            Vector2 one = new Vector2(Mathf.Repeat(x, 1f) - 0.5f, Mathf.Repeat(y, high) - high * 0.5f), two = new Vector2(Mathf.Repeat(x - 0.5f, 1f) - 0.5f, Mathf.Repeat(y - high * 0.5f, high) - high * 0.5f);
            Vector2 near = one.sqrMagnitude < two.sqrMagnitude ? one : two;
            return Mathf.Max(Mathf.Abs(near.x), Mathf.Abs(near.x) * 0.5f + Mathf.Abs(near.y) * 0.8660254f);
        }

        private static float Slab(float x, float y, float wide, float high) => Mathf.Max(Mathf.Abs(x) - wide, Mathf.Abs(y) - high);

        private static Color Worn(Vector3 p)
        {
            float smudge = Mathf.PerlinNoise(p.x * 24f + p.z * 17f + 9f, p.y * 24f - p.z * 13f + 9f), fine = Mathf.PerlinNoise(p.x * 95f + p.z * 60f + 50f, p.y * 95f + p.z * 75f + 50f);
            float chip = Mathf.PerlinNoise(p.x * 210f + p.z * 150f + 90f, p.y * 210f - p.z * 180f + 90f);
            Color color = Color.Lerp(C(230, 229, 224), C(168, 167, 162), Mathf.Clamp01(smudge * 1.9f - 0.8f + fine * 0.5f) * 0.85f);
            return Color.Lerp(color, C(84, 82, 80), Mathf.Clamp01((chip * 0.6f + smudge * 0.55f - 0.77f) * 14f) * 0.85f);
        }

        private static Part[] Sculpt()
        {
            Color dark = C(40, 40, 42), grey = C(134, 134, 132), ink = C(26, 26, 28), blue = C(104, 164, 204), silver = C(186, 189, 198), rubber = C(56, 56, 58), black = C(46, 46, 49);

            List<Vector2> corners = new List<Vector2> { new Vector2(0f, 0.09f), new Vector2(0.012f, 0.09f), new Vector2(0.013f, 0.084f), new Vector2(0.046f, 0.08f), new Vector2(0.049f, 0.109f), new Vector2(0.051f, 0.1135f), new Vector2(0.057f, 0.1135f), new Vector2(0.059f, 0.111f) };
            int rim = corners.Count;
            float start = Mathf.Acos(0.11f / Wide);
            for (int i = 0; i <= 56; i++)
            {
                float turn = Mathf.Lerp(start, Mathf.PI - start, i / 56f);
                corners.Add(new Vector2(Mathf.Sin(turn) * High, Mathf.Cos(turn) * Wide));
            }
            for (int i = rim - 1; i >= 0; i--)
                corners.Add(new Vector2(corners[i].x, -corners[i].y));
            corners.Reverse();
            Func<float, float, (Vector3 at, Vector3 way)> spun = Lathe(corners.ToArray());

            Part shell = new Part { name = "Shell", columns = 112, rows = corners.Count - 1, size = 1024, line = ink };
            shell.surface = (u, v) =>
            {
                (Vector3 at, Vector3 way) = spun(u, v);
                Vector3 p = V(at.y, at.x, at.z * Deep / High), n = V(way.y, way.x, way.z);
                float from = new Vector2(p.x, p.y).magnitude;
                // The faceplate sits here and needs room behind it
                if (p.z > 0.062f && from < 0.078f)
                    p.z = Mathf.Lerp(Mathf.Lerp(0.015f, 0.062f, (from - 0.052f) / 0.01f), p.z, Mathf.Clamp01((from - 0.07f) / 0.008f));
                return (p, n);
            };
            shell.paint = (p, n) =>
            {
                float x = Mathf.Abs(p.x), from = new Vector2(p.y, p.z).magnitude;
                if (from < 0.0585f && x > 0.07f)
                {
                    if (from > 0.0485f)
                        return Light(Color.Lerp(grey, C(92, 92, 92), Mathf.PerlinNoise(p.y * 60f + 9f, p.z * 60f + 9f) * 0.7f), n);
                    if (from < 0.0125f)
                        return Light(Color.Lerp(C(120, 120, 120), dark, Fill(from - 0.0055f)), n);
                    float angle = Mathf.Repeat(Mathf.Atan2(p.z, p.y) / (Mathf.PI * 2f) * 3f, 1f) - 0.5f;
                    Color inside = Color.Lerp(C(22, 22, 24), C(74, 74, 76), Fill(Mathf.Abs(angle) * from * 2.1f - 0.0045f));
                    inside = Color.Lerp(inside, C(88, 88, 90), Fill(Mathf.Abs(from - 0.03f) - 0.0018f));
                    return Color.Lerp(inside, ink, Mathf.Clamp01((from - 0.036f) * 90f) * 0.8f);
                }

                n = V(p.x / (Wide * Wide), p.y / (High * High), p.z / (Deep * Deep)).normalized;
                Color color = Worn(p);
                void Line(float distance, float width, Color drawn, float amount = 1f) => color = Color.Lerp(color, drawn, Fill(Mathf.Abs(distance) - width) * amount);
                float up = Mathf.Abs(p.y);

                // The back is a guess, no picture shows it
                float behind = new Vector2(p.x, p.y).magnitude;
                if (p.z < 0f && behind < 0.05f)
                {
                    color = Color.Lerp(color, grey, Fill(behind - 0.046f));
                    Line(behind - 0.046f, 0.0012f, ink);
                    color = Color.Lerp(color, C(24, 24, 26), Fill(behind - 0.036f));
                    Line(behind - 0.022f, 0.002f, C(84, 84, 86));
                    for (int i = 0; i < 6; i++)
                        color = Color.Lerp(color, C(150, 150, 152), Fill(new Vector2(p.x - Mathf.Cos(i * Mathf.PI / 3f) * 0.029f, p.y - Mathf.Sin(i * Mathf.PI / 3f) * 0.029f).magnitude - 0.0026f));
                    return Light(color, n);
                }

                Line(p.z + 0.052f, 0.0009f, dark);
                Line(x - 0.079f, 0.0007f, C(96, 95, 92), 0.7f);
                if (up > 0.035f)
                {
                    float rib = Mathf.Max(Mathf.Abs(x - 0.047f) - 0.0042f, Mathf.Max(-0.048f - p.z, p.z - 0.09f));
                    color = Color.Lerp(color, Mathf.Repeat(p.z, 0.0052f) < 0.0024f ? C(96, 96, 96) : C(26, 26, 28), Fill(rib));
                    Line(rib, 0.0008f, ink);
                    float gap = Mathf.Max(x - 0.0085f, Mathf.Max(-0.048f - p.z, p.z - 0.09f));
                    color = Color.Lerp(color, Mathf.Repeat(p.z, 0.03f) < 0.012f ? blue : C(32, 33, 36), Fill(gap));
                    Line(gap, 0.0009f, ink);
                }
                float boltY = up - 0.036f, boltZ = p.z - 0.052f, bolt = new Vector2(boltY, boltZ).magnitude;
                if (x > 0.08f && p.y > 0f)
                {
                    color = Color.Lerp(color, C(126, 126, 124), Fill(bolt - 0.0075f));
                    Line(bolt - 0.0075f, 0.0008f, ink);
                    color = Color.Lerp(color, C(44, 44, 46), Fill(bolt - 0.0042f));
                }
                return Light(color, n);
            };

            List<Vector2> plate = new List<Vector2> { new Vector2(0.089f, 0.066f), new Vector2(0.089f, 0.0875f), new Vector2(0.0875f, 0.0905f), new Vector2(0.081f, 0.0935f), new Vector2(0.0795f, 0.0925f), new Vector2(0.0785f, 0.0895f) };
            for (int i = 0; i <= 26; i++)
                plate.Add(new Vector2(Mathf.Lerp(0.0775f, 0.051f, i / 26f), Mathf.Lerp(0.0912f, 0.0995f, Mathf.Sin(i / 26f * Mathf.PI * 0.5f))));
            plate.Add(new Vector2(0.0492f, 0.0985f));
            plate.Add(new Vector2(0.048f, 0.096f));
            plate.Add(new Vector2(0.0478f, 0.077f));
            for (int i = 0; i < 6; i++)
            {
                plate.Add(new Vector2(0.0458f - i * 0.0006f, 0.075f - i * 0.0075f));
                plate.Add(new Vector2(0.0472f - i * 0.0006f, 0.0705f - i * 0.0075f));
            }
            plate.Add(new Vector2(0.0425f, 0.026f));
            plate.Add(new Vector2(0f, 0.026f));
            Func<float, float, (Vector3 at, Vector3 way)> turned = Lathe(plate.ToArray());

            Part face = new Part { name = "Face", columns = 96, rows = plate.Count - 1, size = 1024, line = ink };
            face.surface = (u, v) =>
            {
                (Vector3 at, Vector3 way) = turned(u, v);
                Vector3 p = V(at.x, at.z, at.y);
                float from = new Vector2(p.x, p.y).magnitude;
                if (from > 0.0479f)
                    p.z += Front(p.x, p.y) - Front(from, 0f) + (from < 0.0885f ? 0.005f : 0f);
                return (p, V(way.x, way.z, way.y));
            };
            face.paint = (p, n) =>
            {
                // As somebody looking at him sees it
                float x = -p.x, y = p.y, from = new Vector2(x, y).magnitude, angle = Mathf.Atan2(y, x);
                if (from < 0.0482f)
                {
                    float deep = Mathf.Clamp01((0.092f - p.z) / 0.06f);
                    Color inside = Color.Lerp(n.z > 0.35f ? C(92, 93, 92) : C(46, 46, 47), n.z > 0.35f ? C(52, 55, 66) : C(20, 21, 28), deep);
                    return Color.Lerp(inside, C(10, 12, 26), Mathf.Clamp01((deep - 0.75f) * 4f) * 0.9f);
                }
                if (from > 0.0782f)
                {
                    Color edge = Color.Lerp(grey, C(104, 104, 103), Mathf.PerlinNoise(x * 50f + 9f, y * 50f + 9f));
                    float side = Mathf.Min(Mathf.Abs(x), Mathf.Abs(y));
                    edge = Color.Lerp(edge, x > 0.07f ? ink : blue, Fill(side - 0.0052f));
                    edge = Color.Lerp(edge, ink, Fill(Mathf.Abs(side - 0.0052f) - 0.0007f));
                    return Light(edge, n);
                }

                Color color = Worn(p + V(0.31f, 0.17f, 0f));
                void Line(float distance, float width, Color drawn, float amount = 1f) => color = Color.Lerp(color, drawn, Fill(Mathf.Abs(distance) - width) * amount);
                float streak = Mathf.PerlinNoise(angle * 17f + 60f, from * 34f), thin = Mathf.PerlinNoise(angle * 46f + 160f, from * 60f + 7f);
                color = Color.Lerp(color, C(112, 110, 107), Mathf.Clamp01((streak * 0.6f + thin * 0.6f - 0.72f) * 5f) * 0.6f);
                color = Color.Lerp(color, C(150, 149, 146), Mathf.Clamp01((from - 0.0735f) * 160f) * 0.6f);
                color = Color.Lerp(color, C(150, 149, 146), Fill(Mathf.Abs(from - 0.0505f) - 0.0008f));

                Line(x - (y > 0f ? 0.002f + (y - 0.05f) * 0.12f : -0.002f), 0.0008f, ink);
                Vector2[] jog = { new Vector2(0.023f, 0.0745f), new Vector2(0.0235f, 0.058f), new Vector2(0.031f, 0.0495f), new Vector2(0.052f, 0.0485f), new Vector2(0.061f, 0.049f) };
                for (int i = 0; i < jog.Length - 1; i++)
                    color = Color.Lerp(color, C(92, 91, 89), Fill(Stroke(x, y, jog[i].x, jog[i].y, jog[i + 1].x, jog[i + 1].y, 0.0009f, 0.0009f)));
                foreach (Vector2 dot in new[] { new Vector2(-0.0645f, -0.0165f), new Vector2(-0.0615f, -0.0255f), new Vector2(-0.057f, -0.0335f) })
                    color = Color.Lerp(color, ink, Fill((new Vector2(x, y) - dot).magnitude - 0.0024f));
                if (Slab(x + 0.07f, y + 0.004f, 0.0045f, 0.0055f) < 0.001f)
                {
                    color = Color.Lerp(color, C(240, 243, 246), Fill(Slab(x + 0.07f, y + 0.004f, 0.0045f, 0.0055f)));
                    color = Color.Lerp(color, C(82, 150, 204), Fill(Slab(x + 0.07f, y + 0.0015f, 0.0032f, 0.0018f)));
                    color = Color.Lerp(color, C(120, 128, 136), Fill(Slab(x + 0.07f, y + 0.0068f, 0.0032f, 0.0005f)));
                }
                float markX = x - 0.0105f, markY = y + 0.0635f, mark = new Vector2(markX, markY).magnitude;
                if (mark < 0.008f)
                {
                    float blade = Mathf.Repeat(Mathf.Atan2(markY, markX) / (Mathf.PI * 2f) * 8f + mark * 260f, 1f);
                    color = Color.Lerp(color, C(48, 48, 50), Fill(Mathf.Abs(mark - 0.0043f) - 0.0014f) * (blade < 0.2f ? 0.1f : 1f));
                }
                return Light(color, n);
            };

            Part ball = new Part { name = "Eye", columns = 40, rows = 28, size = 384, line = C(8, 22, 110) };
            ball.shape = p => Oval(p, Vector3.zero, V(EyeSize, EyeSize, 0.014f));
            ball.paint = (p, n) =>
            {
                float from = new Vector2(p.x, p.y).magnitude / EyeSize;
                Color color = from < 0.16f ? Color.Lerp(C(232, 250, 255), C(150, 222, 255), from / 0.16f) : from < 0.5f ? Color.Lerp(C(150, 222, 255), C(34, 132, 255), (from - 0.16f) / 0.34f) : Color.Lerp(C(34, 132, 255), C(18, 44, 214), Mathf.Clamp01((from - 0.5f) / 0.42f));
                return Color.Lerp(color, C(10, 40, 190), Mathf.Clamp01((Hexagon(p.x, p.y, 0.0019f) - 0.36f) * 9f) * 0.42f * Mathf.Clamp01(from * 2.6f - 0.25f));
            };

            Part stars = new Part { name = "SpaceEye", columns = 40, rows = 28, size = 512, line = C(30, 12, 0) };
            stars.shape = ball.shape;
            stars.paint = (p, n) =>
            {
                float from = new Vector2(p.x, p.y).magnitude / EyeSize, turn = (Mathf.Repeat(Mathf.Atan2(p.y, p.x) / (Mathf.PI * 2f) * 24f, 1f) - 0.5f) * Mathf.PI / 12f;
                float bar = Mathf.Max(Mathf.Abs(Mathf.Sin(turn)) * from - 0.036f, Mathf.Abs(from - 0.765f) - 0.185f) * EyeSize;
                Color color = from < 0.58f ? Color.Lerp(C(3, 1, 0), C(74, 29, 0), from / 0.58f) : Color.Lerp(C(112, 50, 0), C(44, 20, 0), Mathf.Clamp01((from - 0.8f) * 5f));
                color = Color.Lerp(color, C(190, 96, 4), Mathf.Clamp01(1f - bar / 0.0012f) * 0.6f);
                return Color.Lerp(color, C(255, 236, 48), Fill(bar));
            };

            Part lid = new Part { name = "Lid", columns = 4, rows = 2, size = 256, line = ink };
            lid.surface = (u, v) =>
            {
                float at = u * 4f, x = (v - 0.5f) * 0.13f;
                return at < 1f ? (V(x, -LidHigh * at, 0.0016f), Vector3.forward) : at < 2f ? (V(x, -LidHigh, Mathf.Lerp(0.0016f, -0.0016f, at - 1f)), Vector3.down) : at < 3f ? (V(x, LidHigh * (at - 3f), -0.0016f), Vector3.back) : (V(x, 0f, Mathf.Lerp(-0.0016f, 0.0016f, at - 3f)), Vector3.up);
            };
            lid.paint = (p, n) => Light(Color.Lerp(Worn(p + V(0.7f, 0.4f, 0f)), C(120, 119, 117), Mathf.Clamp01((p.y + LidHigh - 0.0022f) * -900f) * 0.7f), n);

            Part bar = new Part { name = "Bar", columns = 16, rows = 80, size = 256, line = ink };
            bar.surface = (u, v) => Pipe(t => V((t - 0.5f) * 2f * Grip.x, Grip.y + 0.007f * (1f - (t - 0.5f) * (t - 0.5f) * 4f), Grip.z), u, v, Mathf.Abs((v - 0.5f) * 2f * Grip.x) < 0.063f && Mathf.Abs((v - 0.5f) * 2f * Grip.x) > 0.0012f ? 0.0082f : 0.0052f);
            bar.paint = (p, n) => Light(Mathf.Abs(p.x) > 0.064f ? Color.Lerp(silver, C(140, 142, 150), Mathf.PerlinNoise(p.x * 80f + 30f, p.z * 200f + 9f) * 0.5f) : Mathf.Abs(p.x) < 0.0015f ? ink : Color.Lerp(rubber, black, Mathf.PerlinNoise(p.x * 60f + 30f, p.z * 90f + 9f)), n);

            Part arm = new Part { name = "Arm", columns = 16, rows = 12, size = 64, line = ink };
            arm.surface = (u, v) => Pipe(t => Vector3.LerpUnclamped(V(Pivot.x, -0.007f, 0f), V(Grip.x, Grip.y + 0.006f, Grip.z), t), u, v, 0.0096f * Mathf.Sqrt(Mathf.Clamp01(Mathf.Min(v, 1f - v) * 14f)), 0.42f);
            arm.paint = (p, n) => Light(Color.Lerp(rubber, C(76, 76, 78), Fill(Mathf.Abs(p.z - 0.003f) - 0.0032f) * 0.7f), n);

            Part knob = new Part { name = "Knob", columns = 24, rows = 6, size = 64, line = ink };
            knob.surface = Lathe(new Vector2(0.0095f, -0.012f), new Vector2(0.0095f, 0.005f), new Vector2(0.0078f, 0.0075f), new Vector2(0.004f, 0.0075f), new Vector2(0.004f, 0.006f), new Vector2(0.002f, 0.006f), new Vector2(0f, 0.006f));
            knob.paint = (p, n) => Light(new Vector2(p.x, p.z).magnitude < 0.0042f ? black : silver, n);

            Part[] parts = { shell, face, ball, lid, bar, arm, knob, stars };
            foreach (Part part in parts)
                Shape(part);
            return parts;
        }

        private void Build(Part[] parts)
        {
            body = Joint("Ball", holder, Middle);
            painted.Add(Assemble(parts[Shell], body));
            painted.Add(Assemble(parts[Face], body));
            eye = Joint("Eye", body, Vector3.zero);
            lit.Add(Assemble(parts[space ? SpaceEye : Eye], eye));
            for (int i = 0; i < 2; i++)
            {
                float way = i == 0 ? 1f : -1f;
                lids[i] = Joint("Lid", body, V(0f, way * LidTop, 0.081f));
                painted.Add(Assemble(parts[Lid], lids[i]));
                handles[i] = Joint("Handle", body, V(0f, way * Pivot.y, Pivot.z));
                Assemble(parts[Bar], handles[i]);
                for (int side = -1; side < 2; side += 2)
                {
                    Transform half = Joint("Side", handles[i], Vector3.zero);
                    half.localScale = V(side, 1f, 1f);
                    Assemble(parts[Arm], half);
                    foreach (Vector3 spot in new[] { V(Pivot.x + 0.004f, 0f, 0f), V(Grip.x + 0.006f, Grip.y, Grip.z) })
                    {
                        Transform knob = Joint("Knob", handles[i], V(spot.x * side, spot.y, spot.z));
                        knob.localRotation = Quaternion.Euler(0f, 0f, side * -90f);
                        knob.localScale = Vector3.one * (spot.y > 0f ? 0.66f : 1f);
                        Assemble(parts[Knob], knob);
                    }
                }
            }
        }

        #endregion

        public override void Animate(float delta, float size)
        {
            if (body == null)
            {
                if (model == null || !model.IsCompleted)
                    return;
                if (model.IsFaulted)
                {
                    Core.Logs.LogError($"Wheatley: {model.Exception?.InnerException}");
                    model = null;
                    return;
                }
                Build(model.Result);
            }

            float Ease(float speed) => 1f - Mathf.Exp(-speed * delta);
            if (Perch != 0)
            {
                last = holder.position;
                spin = body.rotation;
            }
            Vector3 moved = (holder.position - last) / Mathf.Max(delta, 0.001f) / Mathf.Max(size, 0.1f);
            last = holder.position;
            age += delta;
            flow = Vector3.Lerp(flow, moved.magnitude > 20f ? Vector3.zero : moved, Ease(8f));

            // Standing pets are never tipped, so the small tilt that the mod gives a carried one shows other players that it is held
            held = Mathf.Lerp(held, Perch != 0 ? 0f : Mathf.InverseLerp(4f, 8f, Vector3.Angle(holder.up, Vector3.up)), Ease(10f));
            if (carried ? held < 0.15f : held > 0.85f)
            {
                carried = !carried;
                if (Perch == 0)
                    Talk(carried ? space ? spaceLifts : lifts : space ? spaceDrops : drops);
                if (space && carried && Time.time > thrownAt + 0.4f)
                    ToyWorld.Hush(body);
            }
            bool faint = Time.time < faintUntil;
            limp = Mathf.Lerp(limp, faint ? 1f : 0f, Ease(faint ? 20f : 5f));
            if (space && ToyWorld.Talking(body))
                babbleAt = Time.time + Random.Range(0.3f, 0.7f);
            else if (space && !faint && held < 0.5f && Time.time > babbleAt)
                Babble(ToyPlayer.InSpace ? "corespace" : "corebabble");
            if (Time.time > groanAt)
            {
                groanAt = float.MaxValue;
                Speak("coregroan", groanShare);
            }
            float pace = flow.magnitude;
            scared = Mathf.Lerp(scared, Mathf.Clamp01(Mathf.Max((pace - 3f) * 0.6f, (-flow.y - 1.5f) * 0.8f)), Ease(scared > 0.5f ? 2f : 12f)) * (1f - limp);
            rest = faint || pace > 0.15f || held > 0.2f ? 0f : Mathf.Min(rest + delta, Naps && !space ? 60f : 20f);
            rest = Settle(rest, delta);
            touched = Mathf.Lerp(touched, Time.time < touchUntil ? lean : 0f, Ease(8f));
            float drowsy = Mathf.SmoothStep(0f, 1f, (rest - 21f) * 0.3f), sleep = Mathf.SmoothStep(0f, 1f, (rest - 25f) * 0.7f), awake = 1f - sleep;
            bool happy = Time.time < happyUntil && scared < 0.5f;

            if (age > gazeAt)
            {
                gazeAt = age + (space ? Random.Range(0.15f, 0.8f) : Random.Range(0.6f, 2.4f));
                wantGaze = Random.value < 0.4f ? Vector3.zero : V(Random.Range(-1f, 1f), Random.Range(-0.8f, 0.8f), 0f);
                wantCock = Random.value < 0.5f ? 0f : Random.Range(-1f, 1f);
            }
            gaze = Vector3.Lerp(gaze, faint || scared > 0.5f || happy || rolling > 0.5f ? Vector3.zero : wantGaze, Ease(16f));
            cock = Mathf.Lerp(cock, happy || scared > 0.5f ? 0f : wantCock * awake, Ease(5f));

            Vector3 along = moved.magnitude > 20f ? Vector3.zero : Vector3.ProjectOnPlane(moved, Vector3.up) * delta;
            bool rolls = held < 0.3f && Vector3.ProjectOnPlane(flow, Vector3.up).magnitude > 0.3f;
            rolling = Mathf.Lerp(rolling, rolls ? 1f : 0f, Ease(rolls ? 14f : 5f));
            Quaternion pose = Quaternion.Euler(drowsy * 12f - gaze.y * 8f * awake, gaze.x * 14f * awake, cock * 9f - touched + sleep * 7f + (happy ? Mathf.Sin(age * 9f) * 7f : 0f));
            spin = Quaternion.AngleAxis(along.magnitude / Radius * Mathf.Rad2Deg, Vector3.Cross(Vector3.up, along)) * spin;
            // Turns his sides toward the axis he rolls on, so his face goes over the top
            spin = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(spin * Vector3.right, holder.right), Ease(9f) * rolling) * spin;
            spin = Quaternion.Slerp(spin, holder.rotation * pose, Ease(6f) * (1f - rolling) * (1f - limp));
            spin = Quaternion.Slerp(spin, holder.rotation, held);
            body.rotation = spin;

            // Rests on the ball or on whichever handle is lowest, so he bumps over the handles while he rolls
            float low = Radius;
            foreach (Transform handle in handles)
                for (int side = -1; side < 2; side += 2)
                    low = Mathf.Max(low, 0.008f - (body.localRotation * body.InverseTransformPoint(handle.TransformPoint(V(side * Grip.x, Grip.y, Grip.z)))).y);
            height = Mathf.Lerp(height, low, Ease(30f));
            Vector3 shake = V(Mathf.Sin(age * 47f), Mathf.Sin(age * 59f), 0f) * (0.0025f * scared);
            body.localPosition = Vector3.Lerp(Vector3.up * (height + (happy ? Mathf.Abs(Mathf.Sin(age * 9f)) * 0.03f : 0f)), Middle, held);

            float dazed = 0.004f + Mathf.Max(0f, Mathf.Sin(age * 5f)) * 0.006f;
            bool blink = !faint && Mathf.Repeat(age, 3.7f) < 0.13f && scared < 0.5f;
            float top = blink ? 0.001f : happy ? 0.03f : Mathf.Lerp(Mathf.Lerp(Mathf.Lerp(0.031f, 0.012f, drowsy), -0.004f, sleep), 0.047f, scared), bottom = blink ? 0.001f : happy ? 0.006f : Mathf.Lerp(Mathf.Lerp(0.031f, 0.008f, sleep), 0.047f, scared);
            top = Mathf.Lerp(top, dazed, limp);
            bottom = Mathf.Lerp(bottom, dazed * 0.6f, limp);
            upper = Mathf.Lerp(upper, top + gaze.y * 0.004f * awake, Ease(blink ? 60f : 22f));
            lower = Mathf.Lerp(lower, bottom - gaze.y * 0.004f * awake, Ease(blink ? 60f : 22f));
            for (int i = 0; i < 2; i++)
            {
                lids[i].localScale = V(1f, (LidTop - (i == 0 ? upper : lower)) / LidHigh, 1f);
                lids[i].localRotation = Quaternion.Euler(0f, 0f, (i == 0 ? 0f : 180f) - cock * 5f + (i == 0 ? sleep * -4f : 0f));
            }
            eye.localPosition = V(gaze.x * 0.0065f, gaze.y * 0.006f, 0.061f) + shake * 0.6f;
            eye.localScale = Vector3.one * (1f - scared * 0.24f + (happy ? 0.06f : 0f) + Mathf.Sin(age * 3f) * 0.012f);
            Dye(lit, Color.Lerp(Color.white, C(74, 84, 120), Mathf.Max(sleep, limp * (Mathf.PerlinNoise(age * 14f, 3f) > 0.62f ? 0.2f : 0.9f))));

            float grip = Ease(held > 0.3f ? 20f : 9f);
            upperSwing = Mathf.Lerp(upperSwing, held > 0.3f ? 0f : happy ? -12f + Mathf.Sin(age * 11f) * 14f : Mathf.Lerp(8f - gaze.y * 13f, 38f, drowsy) - scared * 34f + limp * 30f, grip);
            lowerSwing = Mathf.Lerp(lowerSwing, held > 0.3f ? 0f : happy ? Mathf.Sin(age * 11f + 1.5f) * 14f : Mathf.Lerp(8f + gaze.y * 13f, 24f, drowsy) - scared * 30f + limp * 24f, grip);
            handles[0].localRotation = Quaternion.Euler(upperSwing, 0f, 0f);
            handles[1].localRotation = Quaternion.Euler(0f, 0f, 180f) * Quaternion.Euler(lowerSwing, 0f, 0f);

            if (sleep >= 1f && Time.time > snoreAt)
            {
                snoreAt = Time.time + 2.2f;
                ToyWorld.Say(body.position + Vector3.up * (0.25f * size), "z", Color.white, 0.5f);
            }
            if (!space && Time.time > talkAt && !faint && sleep <= 0f)
                Talk(chats);
        }

        public static void Free() => model = null;
    }
}
