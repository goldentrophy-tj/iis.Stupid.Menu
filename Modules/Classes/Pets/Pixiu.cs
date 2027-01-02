/*
 * ii's Stupid Menu  Modules/Classes/Pets/Pixiu.cs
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
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Pets
{
    /// <summary>A pet of the Anime Pet mod. The mod moves the holder, and the pet works out everything else from that.</summary>
    public abstract class AnimePet
    {
        public bool Naps = true;
        /// <summary>The spot of PetPerch it is on, or 0. The rig moves it there, so nothing it does then counts as walking, falling or being held.</summary>
        public int Perch;
        /// <summary>From 0 to 1, how much it is in the pose for that.</summary>
        protected float perched;
        private bool wakes;
        public bool Asleep { get; private set; }
        public virtual Vector3 Scruff => Vector3.zero;
        public virtual Vector3 Ribs => new Vector3(0f, 0.104f, -0.001f);
        public virtual Vector3 ScruffPoint => new Vector3(0f, 0.206f, 0.012f);
        public virtual float RibsTilt => -56f;
        public virtual float ScruffTilt => -84f;
        public virtual bool Purrs => true;
        /// <summary>Where it holds a ball, in the world.</summary>
        public abstract Vector3 Mouth(out Quaternion way);
        private Vector3 lips;
        /// <summary>Finds the mouth on a head: the front of its lower half.</summary>
        protected Vector3 Lips(MeshRenderer head, Transform holder, out Quaternion way)
        {
            way = holder.rotation;
            if (head == null)
                return holder.TransformPoint(new Vector3(0f, 0.15f, 0.12f));
            way = head.transform.rotation;
            if (lips == Vector3.zero)
            {
                Mesh mesh = head.GetComponent<MeshFilter>().sharedMesh;
                Bounds box = mesh.bounds;
                float low = box.min.y + box.size.y * 0.3f, band = box.size.y * 0.09f, side = box.size.x * 0.12f, front = float.MinValue;
                foreach (Vector3 point in mesh.vertices)
                    if (Mathf.Abs(point.x - box.center.x) < side && Mathf.Abs(point.y - low) < band)
                        front = Mathf.Max(front, point.z);
                lips = new Vector3(box.center.x, low, front == float.MinValue ? box.max.z : front + 0.012f);
            }
            return head.transform.TransformPoint(lips);
        }
        public virtual bool HasHandles => false;
        /// <summary>Finds the handle at a hand. The hold is where that is on a carried pet, and the pose is how the pet is turned right now.</summary>
        public virtual bool Grab(Vector3 hand, float reach, out Vector3 hold, out Quaternion pose)
        {
            hold = Vector3.zero;
            pose = Quaternion.identity;
            return false;
        }
        public abstract void Paint(Color color);
        public abstract void Happy();
        public abstract void Touch(Vector3 hand);
        public abstract void Animate(float delta, float size);

        /// <summary>On a player it wakes up by itself now and then, because nothing else would.</summary>
        protected float Settle(float rest, float delta)
        {
            perched = Mathf.MoveTowards(perched, Perch == 0 ? 0f : 1f, delta * 4f);
            wakes = Perch != 0 && (rest > 45f || wakes && rest > 3f);
            Asleep = rest > 27f;
            return wakes ? rest - delta * 3f : rest;
        }
    }

    /// <summary>Tianlu and Bixie from Fabulous Beasts, and Chomusuke from KonoSuba. Every part is a smooth shape that gets painted, with a drawn line around it.</summary>
    public sealed class Pixiu : AnimePet
    {
        public sealed class Part
        {
            public string name;
            public Vector3 center;
            public Func<Vector3, float> shape;
            public Func<Vector3, Vector3, Color> paint;
            public Func<Vector3, int, Color, Color> face;
            public Func<float, float, (Vector3 at, Vector3 way)> surface;
            public int columns = 48, rows = 32, size = 128;
            public float faceFront = 0.02f, faceTop = 0.03f;
            public Color line;
            public readonly List<(Vector3 at, Vector3 way, float length, float width)> tufts = new List<(Vector3, Vector3, float, float)>();
            public Vector3[] points, normals;
            public Vector2[] uvs;
            public int[] triangles;
            public Color32[][] pixels;
            public Mesh mesh;
            public Material[] materials;
            public Material outline;
        }

        private const int Head = 0, Body = 1, Tail = 2, FrontLeg = 3, BackLeg = 4, HornFront = 5, HornBack = 6, Wing = 5;
        private static readonly Dictionary<int, Task<Part[]>> models = new Dictionary<int, Task<Part[]>>();
        private static readonly List<Object> owned = new List<Object>();

        private readonly Transform holder;
        private readonly int breed;
        private readonly bool red, cat;
        private Transform body, head, tail;
        private readonly Transform[] legs = new Transform[4], wings = new Transform[2];
        private MeshRenderer faceRenderer;
        private Material[] faces;
        private Vector3 last;
        private float age, touched, pace, stride, rest, happyUntil, snoreAt, touchUntil, lean, cuddled, scruffed;
        private readonly List<MeshRenderer> painted = new List<MeshRenderer>();
        private Color tint = Color.white;

        public override Vector3 Mouth(out Quaternion way) => Lips(faceRenderer, holder, out way);
        public override Vector3 Scruff => head != null ? head.parent.TransformPoint(ScruffPoint) : holder.TransformPoint(ScruffPoint);

        public override void Paint(Color color)
        {
            if (body == null || color == tint)
                return;
            tint = color;
            MaterialPropertyBlock block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            foreach (MeshRenderer renderer in painted)
                renderer.SetPropertyBlock(block);
        }

        public Pixiu(Transform holder, int breed)
        {
            this.holder = holder;
            this.breed = breed;
            red = breed == 1;
            cat = breed == 2;
            last = holder.position;
            if (!models.ContainsKey(breed))
                models[breed] = Task.Run(() => breed == 2 ? SculptCat() : Sculpt(breed == 1));
        }

        public override void Happy()
        {
            happyUntil = Time.time + 1.6f;
            rest = Mathf.Min(rest, 3f);
        }

        public override void Touch(Vector3 hand)
        {
            touchUntil = Time.time + 0.25f;
            lean = Mathf.Clamp(holder.InverseTransformPoint(hand).x * 160f, -16f, 16f);
            rest = Mathf.Min(rest, 3f);
        }

        #region Shapes

        internal static float Oval(Vector3 p, Vector3 center, Vector3 radius)
        {
            p -= center;
            float near = new Vector3(p.x / radius.x, p.y / radius.y, p.z / radius.z).magnitude;
            float slope = new Vector3(p.x / (radius.x * radius.x), p.y / (radius.y * radius.y), p.z / (radius.z * radius.z)).magnitude;
            return slope < 0.0001f ? -Mathf.Min(radius.x, radius.y, radius.z) : near * (near - 1f) / slope;
        }

        internal static float Limb(Vector3 p, Vector3 from, Vector3 to, float start, float end)
        {
            Vector3 way = to - from;
            float along = Mathf.Clamp01(Vector3.Dot(p - from, way) / way.sqrMagnitude);
            return (p - from - way * along).magnitude - Mathf.Lerp(start, end, along);
        }

        internal static float Join(float a, float b, float soft)
        {
            float mix = Mathf.Max(soft - Mathf.Abs(a - b), 0f) / soft;
            return Mathf.Min(a, b) - mix * mix * soft * 0.25f;
        }

        internal static Vector3 Mirror(Vector3 p) => new Vector3(Mathf.Abs(p.x), p.y, p.z);
        internal static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        internal static Color C(int r, int g, int b) => new Color(r / 255f, g / 255f, b / 255f);

        #endregion

        #region Paint

        private const float Edge = 0.0007f;
        internal static float Fill(float distance) => Mathf.Clamp01(0.5f - distance / Edge);
        internal static float Ring(float x, float y, float cx, float cy, float rx, float ry) =>
            (new Vector2((x - cx) / rx, (y - cy) / ry).magnitude - 1f) * Mathf.Min(rx, ry);

        internal static float Stroke(float x, float y, float ax, float ay, float bx, float by, float start, float end)
        {
            Vector2 way = new Vector2(bx - ax, by - ay), at = new Vector2(x - ax, y - ay);
            float along = Mathf.Clamp01(Vector2.Dot(at, way) / way.sqrMagnitude);
            return (at - way * along).magnitude - Mathf.Lerp(start, end, along);
        }

        // Part of a circle, with ends that get thinner. The angles are in degrees and go up.
        internal static float Arc(float x, float y, float cx, float cy, float radius, float from, float to, float width)
        {
            float angle = Mathf.Repeat(Mathf.Atan2(y - cy, x - cx) * Mathf.Rad2Deg - from, 360f), length = to - from;
            float away = Mathf.Abs(new Vector2(x - cx, y - cy).magnitude - radius);
            if (angle > length)
                return 1f;
            float middle = 1f - Mathf.Abs(angle / length * 2f - 1f);
            return away - width * Mathf.Clamp01(middle * 2.5f + 0.25f);
        }

        internal static float Spiral(float x, float y, float cx, float cy, float reach, float turns, float start, float width)
        {
            float radius = new Vector2(x - cx, y - cy).magnitude, angle = Mathf.Repeat((Mathf.Atan2(y - cy, x - cx) - start) / (Mathf.PI * 2f), 1f), away = 1f;
            for (int turn = 0; turn <= turns; turn++)
            {
                float along = (angle + turn) / turns;
                if (along <= 1f)
                    away = Mathf.Min(away, Mathf.Abs(radius - reach * Mathf.Pow(along, 0.8f)) - width * Mathf.Lerp(0.6f, 1f, along) * Mathf.Clamp01((1f - along) * 8f + 0.2f));
            }
            return away;
        }

        internal static Color Over(Color under, Color over, float amount) => Color.Lerp(under, over, amount);

        internal enum Paw { Cat, Dog, PixiuFront, PixiuBack }

        /// <summary>The pads under a paw. The middle and half the width are those of the foot, and -x is the outside.</summary>
        internal static Color Beans(Color fur, Color pad, Vector3 p, Vector3 n, float middle, float wide, Paw paw = Paw.Cat)
        {
            if (n.y > -0.3f)
                return fur;
            float x = p.x / wide, y = (p.z - middle) / wide, side = Mathf.Abs(x), palm, toes;
            switch (paw)
            {
                case Paw.PixiuFront:
                    palm = Join(Join(Ring(x, y, 0.08f, -0.2f, 0.21f, 0.21f), Ring(x, y, -0.05f, -0.47f, 0.2f, 0.2f), 0.25f), Ring(x, y, 0.3f, -0.29f, 0.18f, 0.18f), 0.25f);
                    toes = Mathf.Min(Mathf.Min(Ring(x, y, 0.06f, 0.44f, 0.22f, 0.23f), Ring(x, y, -0.53f, 0.13f, 0.21f, 0.22f)), Mathf.Min(Ring(x, y, 0.62f, 0.23f, 0.21f, 0.22f), Ring(x, y, -0.6f, -0.46f, 0.2f, 0.21f)));
                    break;
                case Paw.PixiuBack:
                    palm = Join(Stroke(x, y, -0.44f, -0.5f, 0f, -0.28f, 0.16f, 0.2f), Stroke(x, y, 0f, -0.28f, 0.6f, -0.36f, 0.2f, 0.16f), 0.05f);
                    toes = Mathf.Min(Mathf.Min(Ring(x, y, -0.64f, 0.12f, 0.19f, 0.27f), Ring(x, y, -0.13f, 0.42f, 0.25f, 0.32f)), Ring(x, y, 0.53f, 0.32f, 0.25f, 0.3f));
                    break;
                case Paw.Dog:
                    palm = Join(Ring(side, y, 0f, -0.1f, 0.2f, 0.22f), Ring(side, y, 0.28f, -0.4f, 0.19f, 0.17f), 0.3f);
                    toes = Mathf.Min(Ring(side, y, 0.23f, 0.62f, 0.18f, 0.25f), Ring(side, y, 0.61f, 0.17f, 0.165f, 0.24f));
                    break;
                default:
                    palm = Join(Ring(side, y, 0f, -0.14f, 0.4f, 0.33f), Ring(side, y, 0.27f, -0.34f, 0.24f, 0.21f), 0.1f);
                    toes = Mathf.Min(Ring(side, y, 0.22f, 0.63f, 0.165f, 0.215f), Ring(side, y, 0.61f, 0.3f, 0.155f, 0.205f));
                    break;
            }
            return Over(fur, pad, Fill(Mathf.Min(palm, toes) * wide));
        }

        #endregion

        private static Part[] Sculpt(bool red)
        {
            Color white = C(255, 252, 247), brown = C(112, 62, 34), pink = C(247, 158, 146), blush = C(248, 146, 138), stroke = C(214, 74, 72);
            Color main = red ? C(226, 98, 88) : C(118, 204, 220), deep = red ? C(150, 34, 42) : C(34, 104, 142), low = red ? C(212, 82, 76) : C(98, 186, 210);
            Color tint = red ? C(250, 214, 208) : C(205, 230, 242);

            Color Fur(Vector3 normal, float height)
            {
                Color color = Over(white, tint, Mathf.Clamp01(-normal.y * 0.6f + 0.1f) * 0.75f);
                return Over(color, tint, Mathf.Clamp01(1f - height / 0.09f) * 0.55f);
            }

            Part headPart = new Part { name = "Head", columns = 128, rows = 84, size = 512, line = brown };
            headPart.shape = p =>
            {
                Vector3 m = Mirror(p);
                float d = Oval(p, V(0f, -0.004f, 0f), V(0.1f, 0.08f, 0.086f));
                d = Join(d, Oval(m, V(0.058f, -0.04f, 0.008f), V(0.05f, 0.038f, 0.056f)), 0.03f);
                d = Join(d, Oval(m, V(0.068f, 0.045f, -0.004f), V(0.056f, 0.056f, 0.036f)), 0.022f);
                d = Join(d, Oval(p, V(0f, -0.045f, 0.072f), V(0.026f, 0.018f, 0.018f)), 0.02f);
                d = Join(d, Oval(m, V(0.034f, 0.034f, 0.07f), V(0.024f, 0.019f, 0.011f)), 0.02f);
                return red ? Mathf.Max(d, 0.0125f - (new Vector2(p.x + 0.122f, p.y - 0.08f)).magnitude) : d;
            };
            headPart.paint = (p, n) =>
            {
                float x = Mathf.Abs(p.x), y = p.y;
                Color color = Over(white, tint, Mathf.Clamp01(-n.y * 0.7f - 0.1f) * 0.8f);
                float patch = Ring(x + (y - 0.08f) * 0.25f, y, 0.05f, 0.083f, 0.038f, 0.036f);
                color = Over(color, Over(main, white, Mathf.Clamp01(n.y - 0.3f) * 0.25f), Fill(patch));
                if (p.z < -0.012f)
                    return color;

                float lean = x - (y - 0.03f) * 0.22f, ear = (V((lean - 0.1015f) / 0.0225f, (y - 0.034f) / 0.0375f, Mathf.Max(0f, 0.016f - p.z) / 0.02f).magnitude - 1f) * 0.0225f;
                color = Over(color, Over(pink, C(255, 206, 190), Mathf.Clamp01((y - 0.03f) * 14f + 0.3f)), Fill(ear));
                color = Over(color, brown, Fill(Arc(lean * 1.65f, y, 0.1675f, 0.034f, 0.0372f, 70f, 215f, 0.0016f)) * Mathf.Clamp01((p.z + 0.004f) * 250f));
                if (p.z < 0f)
                    return color;

                color = Over(color, blush, Mathf.Clamp01(1f - Mathf.Pow(new Vector2((x - 0.084f) / 0.021f, (y + 0.047f) / 0.0195f).magnitude, 4f)) * 0.85f);
                for (int i = 0; i < 3; i++)
                    color = Over(color, stroke, Fill(Stroke(x, y, 0.074f + i * 0.0085f, -0.053f + i * 0.001f, 0.0785f + i * 0.0085f, -0.043f + i * 0.001f, 0.0021f, 0.0012f)));

                float curl = Join(Ring(x, y, 0.032f, 0.031f, 0.0185f, 0.0165f), Ring(x, y, 0.0435f, 0.041f, 0.0125f, 0.0125f), 0.003f);
                color = Over(color, main, Fill(curl));
                color = Over(color, deep, Fill(Mathf.Abs(curl) - 0.0014f));
                color = Over(color, deep, Fill(Arc(x, y, 0.0305f, 0.036f, 0.0075f, -110f, 100f, 0.0016f)));
                color = Over(color, C(250, 150, 140), Mathf.Clamp01(3.4f - new Vector2(x / 0.0115f, (y + 0.021f) / 0.0085f).magnitude * 3f) * 0.95f);
                return Over(color, brown, Fill(Ring(x, y, 0f, -0.0335f, 0.0042f, 0.0026f)));
            };
            headPart.face = (p, look, color) =>
            {
                float x = Mathf.Abs(p.x), y = p.y, ex = 0.0435f, ey = -0.0155f;
                Color dark = C(74, 40, 26);
                if (look == 0)
                {
                    float eye = Ring(x, y, ex, ey, 0.0245f, 0.0265f), lid = red ? 0.0055f + (x - ex) * 0.05f + ey : 1f;
                    Color iris = Color.Lerp(C(226, 218, 96), C(110, 142, 40), Mathf.Clamp01((y - ey) * 32f + 0.35f));
                    iris = Over(iris, Color.Lerp(C(128, 74, 34), C(82, 42, 28), Mathf.Clamp01((y - ey) * 40f + 0.5f)), Fill(Ring(x, y, ex - 0.0005f, ey + 0.0015f, 0.0182f, 0.0205f)));
                    float shift = p.x < 0f ? -1f : 1f;
                    iris = Over(iris, Color.white, Fill(Ring(p.x, y, shift * ex + 0.0095f, ey + (red ? -0.001f : 0.0085f), 0.0072f, 0.0076f)));
                    iris = Over(iris, C(255, 250, 220), Fill(Ring(p.x, y, shift * ex - 0.008f, ey - 0.0125f, 0.003f, 0.0026f)) * 0.6f);
                    color = Over(color, iris, Fill(Mathf.Max(eye, y - lid)));
                    color = Over(color, dark, Fill(Mathf.Max(Mathf.Abs(eye) - (y > ey ? 0.0021f : 0.0012f), y - lid - 0.001f)));
                    color = Over(color, dark, Fill(Arc(x, y, ex, ey, 0.0295f, 238f, 325f, 0.0011f)));
                    if (red)
                        color = Over(color, dark, Fill(Stroke(x, y, ex - 0.026f, lid - 0.0015f, ex + 0.03f, lid + 0.002f, 0.002f, 0.0014f)));
                    else
                        color = Over(color, brown, Fill(Arc(x, y, ex + 0.002f, ey, 0.0325f, 20f, 125f, 0.0017f)));
                    color = Over(color, brown, Fill(red ? Arc(p.x, y, 0f, -0.0585f, 0.006f, 35f, 145f, 0.0011f) : Mathf.Min(Arc(x, y, 0.0052f, -0.0435f, 0.0052f, 180f, 350f, 0.0011f), 1f)));
                    return color;
                }

                color = Over(color, dark, Fill(look == 1 ? Arc(x, y, ex, ey + 0.012f, 0.022f, 215f, 330f, 0.0021f) : Arc(x, y, ex, ey - 0.014f, 0.021f, 25f, 155f, 0.0023f)));
                if (look == 1)
                    return Over(color, brown, Fill(Arc(x, y, 0.0052f, -0.0435f, 0.0052f, 180f, 350f, 0.0011f)));
                float mouth = Mathf.Max(Ring(x, y, 0f, -0.044f, 0.0125f, 0.0175f), y + 0.0445f - x * 0.12f);
                color = Over(color, C(190, 62, 58), Fill(mouth));
                color = Over(color, C(246, 140, 126), Fill(Mathf.Max(mouth, Ring(x, y, 0f, -0.062f, 0.0095f, 0.009f))));
                color = Over(color, Color.white, Fill(Stroke(x, y, 0.0075f, -0.0445f, 0.0068f, -0.0495f, 0.002f, 0.0004f)));
                return Over(color, brown, Fill(Mathf.Abs(mouth) - 0.0011f));
            };
            foreach (int side in new[] { 1, -1 })
            {
                headPart.tufts.Add((V(side * 0.097f, -0.004f, 0.004f), V(side, -0.25f, 0f), 0.02f, 0.008f));
                headPart.tufts.Add((V(side * 0.1f, -0.026f, 0.006f), V(side, -0.45f, 0f), 0.022f, 0.01f));
                headPart.tufts.Add((V(side * 0.096f, -0.052f, 0.006f), V(side * 0.8f, -0.75f, 0f), 0.02f, 0.01f));
                headPart.tufts.Add((V(side * 0.082f, 0.01f, 0.036f), V(side * 0.8f, 0.5f, 0.1f), 0.032f, 0.0085f));
                headPart.tufts.Add((V(side * 0.082f, 0.026f, 0.032f), V(side * 0.7f, 0.75f, 0.1f), 0.03f, 0.0075f));
            }

            Part bodyPart = new Part { name = "Body", center = V(0f, 0.15f, -0.02f), columns = 96, rows = 64, size = 384, line = brown };
            bodyPart.shape = p =>
            {
                Vector3 m = Mirror(p);
                float d = Oval(p, V(0f, 0.148f, -0.075f), V(0.068f, 0.066f, 0.08f));
                d = Join(d, Oval(p, V(0f, 0.158f, 0.03f), V(0.062f, 0.07f, 0.075f)), 0.05f);
                d = Join(d, Oval(m, V(0.042f, 0.122f, -0.086f), V(0.05f, 0.06f, 0.056f)), 0.025f);
                d = Join(d, Oval(m, V(0.032f, 0.12f, 0.04f), V(0.036f, 0.045f, 0.038f)), 0.025f);
                return Join(d, Oval(p, V(0f, 0.176f, 0.057f), V(0.08f, 0.074f, 0.06f)), 0.025f);
            };
            bodyPart.paint = (p, n) =>
            {
                Color color = Fur(n, p.y - 0.02f);
                float x = p.z + 0.088f, y = p.y - 0.142f, away = new Vector2(x, y).magnitude;
                if (Mathf.Abs(p.x) < 0.02f)
                    return color;
                if (red)
                {
                    float petal = 0.76f + 0.24f * Mathf.Abs(Mathf.Cos((Mathf.Atan2(y, x) - Mathf.PI * 0.5f) * 2.5f));
                    color = Over(color, main, Fill(away - 0.04f * petal));
                    color = Over(color, white, Fill(away - 0.022f * petal));
                    return Over(color, main, Fill(away - 0.0065f));
                }
                color = Over(color, main, Fill(Mathf.Abs(away - 0.031f) - 0.0055f));
                return Over(color, main, Fill(Mathf.Abs(away - 0.011f) - 0.0042f));
            };
            for (int row = 0; row < 2; row++)
                for (int i = 0; i < 7 - row; i++)
                {
                    float turn = Mathf.Lerp(-1.7f, 1.7f, (i + 0.5f) / (7f - row)), middle = Mathf.Cos(turn * 0.8f);
                    bodyPart.tufts.Add((V(Mathf.Sin(turn) * (0.076f - row * 0.006f), 0.17f - row * 0.004f - middle * middle * 0.05f, 0.058f + Mathf.Cos(turn) * (0.05f - row * 0.004f)), V(Mathf.Sin(turn) * (row == 0 ? 0.65f : 0.3f), -1f, Mathf.Cos(turn) * -0.05f), 0.036f, 0.021f));
                }

            Part tailPart = new Part { name = "Tail", center = V(0f, 0.085f, -0.08f), columns = 80, rows = 56, size = 384, line = deep };
            tailPart.shape = p =>
            {
                float d = Limb(p, V(0f, 0f, 0.012f), V(0f, 0.05f, -0.06f), 0.02f, 0.048f);
                d = Join(d, Oval(p, V(0f, 0.085f, -0.088f), V(0.056f, 0.09f, 0.092f)), 0.03f);
                d = Join(d, Oval(p, V(0f, 0.15f, -0.115f), V(0.04f, 0.054f, 0.055f)), 0.04f);
                return Join(d, Limb(p, V(0f, 0.19f, -0.115f), V(0f, 0.226f, -0.095f), 0.017f, 0.004f), 0.025f);
            };
            tailPart.paint = (p, n) =>
            {
                Color color = Over(Over(low, main, Mathf.Clamp01(p.y * 7f)), white, Mathf.Clamp01(n.y - 0.35f) * 0.3f);
                return Mathf.Abs(p.x) < 0.012f ? color : Over(color, deep, Fill(Spiral(p.z, p.y, -0.082f, 0.08f, 0.056f, 1.6f, -0.9f, 0.0023f)));
            };
            for (int i = 0; i < 12; i++)
            {
                float turn = Mathf.Lerp(-0.55f, 3.5f, i / 11f), side = i % 2 == 0 ? 0.014f : -0.014f;
                Vector3 outward = V(0f, Mathf.Cos(turn), -Mathf.Sin(turn));
                tailPart.tufts.Add((V(side, 0.085f + outward.y * 0.078f, -0.088f + outward.z * 0.078f), (outward * 0.7f + V(side * 5f, 0.75f, 0f) + V(0f, outward.z * -0.5f, outward.y * 0.5f)).normalized, 0.052f, 0.04f));
            }

            Part Leg(bool front)
            {
                Part leg = new Part { name = "Leg", center = V(0f, -0.05f, 0f), columns = 40, rows = 32, size = 192, line = brown };
                leg.shape = p =>
                {
                    float d = Limb(p, V(0f, 0f, 0f), V(0f, -0.075f, 0f), 0.034f, 0.0255f);
                    d = Join(d, Oval(p, V(0f, -0.09f, 0.01f), V(0.0315f, 0.0195f, 0.037f)), 0.012f);
                    return Join(d, Oval(Mirror(p), V(0.014f, -0.093f, 0.035f), V(0.0135f, 0.0145f, 0.013f)), 0.004f);
                };
                leg.paint = (p, n) =>
                {
                    Color color = Beans(Fur(n, p.y + 0.11f), pink, p, n, 0.01f, 0.0315f, front ? Paw.PixiuFront : Paw.PixiuBack);
                    if (front)
                        for (int i = 0; i < 2; i++)
                        {
                            float side = Mathf.Atan2(p.x, p.z) * 0.03f;
                            color = Over(color, main, Fill(Stroke(side, p.y, 0.034f, -0.03f - i * 0.02f, -0.012f, -0.024f - i * (red ? 0.028f : 0.02f), 0.0078f, red ? 0.0012f : 0.0034f)));
                        }
                    if (p.z > 0.02f && p.y < -0.076f)
                        foreach (float x in new[] { -0.0145f, 0f, 0.0145f })
                            color = Over(color, brown, Fill(Stroke(p.x, p.y, x, -0.085f, x, -0.101f, 0.0006f, 0.0011f)));
                    return color;
                };
                return leg;
            }

            Part Horn(bool front)
            {
                Vector3 from = front ? V(0f, 0.045f, 0.077f) : V(0f, 0.066f, 0.052f), to = front ? V(0f, 0.082f, 0.06f) : V(0f, 0.102f, 0.022f);
                return new Part
                {
                    name = "Horn",
                    center = (from + to) * 0.5f,
                    columns = 24,
                    rows = 24,
                    size = 64,
                    line = C(176, 98, 30),
                    shape = p => Join(Limb(p, from, to, 0.0145f, 0.0195f), Limb(p, from, to + (to - from) * 0.25f, 0.011f, 0.0125f), 0.01f),
                    paint = (p, n) => Over(Over(C(255, 208, 130), C(242, 166, 84), Mathf.Clamp01((p.y - from.y) / (to.y - from.y))), white, Mathf.Clamp01(n.y * 0.5f + n.z * 0.3f - 0.4f))
                };
            }

            Part[] parts = { headPart, bodyPart, tailPart, Leg(true), Leg(false), Horn(true), Horn(false) };
            foreach (Part part in parts)
                Shape(part);
            return parts;
        }

        private static Part[] SculptCat()
        {
            Color fur = C(101, 75, 84), light = C(117, 89, 100), shade = C(80, 59, 69), line = C(44, 30, 38), ink = C(38, 25, 32);

            Color Coat(Vector3 normal) => Over(Over(fur, light, Mathf.Clamp01(normal.y * 1.4f - 0.45f)), shade, Mathf.Clamp01(-normal.y * 1.6f - 0.1f));

            float Ear(Vector3 p)
            {
                Vector2 at = new Vector2(Mathf.Abs(p.x), p.y), tip = new Vector2(0.101f, 0.116f), outside = new Vector2(0.1f, 0.006f), inside = new Vector2(0.02f, 0.066f);
                float Side(Vector2 from, Vector2 to)
                {
                    Vector2 way = (to - from).normalized;
                    return Vector2.Dot(at - from, new Vector2(-way.y, way.x));
                }
                float flat = Mathf.Max(Side(tip, outside), Side(inside, tip)) + 0.004f;
                flat = Mathf.Max(flat, 0.01f - p.y);
                float thick = Mathf.Lerp(0.03f, 0.005f, Mathf.InverseLerp(0.03f, 0.115f, p.y));
                return -Join(-flat, thick - Mathf.Abs(p.z + 0.004f), 0.012f);
            }

            Part headPart = new Part { name = "Head", columns = 160, rows = 104, size = 512, line = line };
            headPart.shape = p =>
            {
                Vector3 m = Mirror(p);
                float d = Oval(p, V(0f, 0.002f, 0f), V(0.099f, 0.076f, 0.084f));
                d = Join(d, Oval(m, V(0.044f, -0.018f, 0.012f), V(0.055f, 0.055f, 0.066f)), 0.03f);
                return Join(d, Ear(p), 0.014f);
            };
            headPart.paint = (p, n) =>
            {
                float x = Mathf.Abs(p.x), y = p.y;
                Color color = Coat(n);
                if (p.z < 0f)
                    return color;
                float inner = Mathf.Max(Mathf.Max(x - 0.0935f, y - 0.0585f - (x - 0.02f) * 0.62f), 0.056f - y + (0.094f - x) * 0.55f);
                color = Over(color, shade, Fill(inner));
                Vector2 mark = new Vector2(p.x + (y - 0.055f) * 0.06f, y - 0.0525f);
                float cross = Mathf.Min(Mathf.Max(Mathf.Abs(mark.x) - 0.0029f - Mathf.Abs(mark.y) * 0.03f, Mathf.Abs(mark.y) - 0.0125f), Mathf.Max(Mathf.Abs(mark.y - 0.0035f) - 0.0027f - Mathf.Abs(mark.x) * 0.05f, Mathf.Abs(mark.x) - 0.0095f));
                return Over(color, C(176, 42, 92), Fill(cross));
            };
            headPart.face = (p, look, color) =>
            {
                float x = Mathf.Abs(p.x), y = p.y, ex = 0.0415f, ey = 0.0005f;
                if (look == 0)
                {
                    float eye = Ring(x - (y - ey) * 0.08f, y, ex, ey, 0.0128f, 0.0188f);
                    color = Over(color, Color.Lerp(C(250, 240, 160), C(236, 214, 92), Mathf.Clamp01(0.45f - (y - ey) * 26f)), Fill(eye));
                    color = Over(color, ink, Fill(Mathf.Abs(eye) - (y > ey ? 0.0014f : 0.0009f)));
                }
                else
                    color = Over(color, ink, Fill(look == 1 ? Stroke(x, y, ex - 0.0145f, ey - 0.004f, ex + 0.0145f, ey - 0.003f, 0.0014f, 0.0014f) : Arc(x, y, ex, ey - 0.0135f, 0.0165f, 25f, 155f, 0.0018f)));

                color = Over(color, C(236, 150, 128), Fill(Mathf.Max(Mathf.Abs(p.x) - (y + 0.0265f) * 0.75f, y + 0.0215f)));
                if (look < 2)
                    return Over(color, ink, Fill(Arc(x, y, 0.0056f, -0.0335f, 0.0056f, 190f, 350f, 0.0008f)));
                float mouth = Mathf.Max(Ring(x, y, 0f, -0.032f, 0.0135f, 0.016f), y + 0.0325f - x * 0.12f);
                color = Over(color, C(168, 50, 66), Fill(mouth));
                color = Over(color, Color.white, Fill(Mathf.Max(mouth, Mathf.Max(-y - 0.0385f + Mathf.Abs(Mathf.Repeat(x, 0.007f) - 0.0035f) * -1.4f + 0.0025f, -1f))));
                return Over(color, ink, Fill(Mathf.Abs(mouth) - 0.0009f));
            };

            Part bodyPart = new Part { name = "Body", center = V(0f, 0.15f, -0.02f), columns = 80, rows = 56, size = 192, line = line };
            bodyPart.shape = p =>
            {
                Vector3 m = Mirror(p);
                float d = Oval(p, V(0f, 0.142f, -0.078f), V(0.057f, 0.056f, 0.068f));
                d = Join(d, Oval(p, V(0f, 0.152f, 0.02f), V(0.05f, 0.056f, 0.066f)), 0.05f);
                d = Join(d, Oval(m, V(0.036f, 0.118f, -0.09f), V(0.036f, 0.048f, 0.044f)), 0.022f);
                return Join(d, Oval(p, V(0f, 0.188f, 0.048f), V(0.043f, 0.046f, 0.04f)), 0.045f);
            };
            bodyPart.paint = (p, n) => Over(Coat(n), shade, Mathf.Clamp01((p.y - 0.178f) * 40f) * Mathf.Clamp01(p.z * 40f) * 0.8f);

            Vector3[] spine = { V(0f, -0.012f, 0.02f), V(0f, -0.022f, -0.05f), V(0f, 0.012f, -0.1f), V(0f, 0.07f, -0.105f), V(0f, 0.125f, -0.075f) };
            Vector3 Spine(float along)
            {
                float at = Mathf.Clamp(along, 0f, 0.9999f) * (spine.Length - 1);
                int i = (int)at;
                float t = at - i;
                Vector3 a = spine[Mathf.Max(i - 1, 0)], b = spine[i], c = spine[i + 1], d = spine[Mathf.Min(i + 2, spine.Length - 1)];
                return 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) + (3f * b - a - 3f * c + d) * (t * t * t));
            }
            Part tailPart = new Part { name = "Tail", columns = 16, rows = 40, size = 64, line = line, paint = (p, n) => Coat(n) };
            tailPart.surface = (u, v) =>
            {
                float along = Mathf.Clamp01(v / 0.85f), dome = Mathf.Clamp01((v - 0.85f) / 0.15f) * Mathf.PI * 0.5f, wide = Mathf.Lerp(0.0115f, 0.0165f, along);
                Vector3 way = (Spine(along + 0.01f) - Spine(along - 0.01f)).normalized, up = Vector3.Cross(way, Vector3.right).normalized;
                Vector3 round = Vector3.right * Mathf.Sin(u * Mathf.PI * 2f) + up * Mathf.Cos(u * Mathf.PI * 2f), normal = round * Mathf.Cos(dome) + way * Mathf.Sin(dome);
                return (Spine(along) + normal * wide, normal);
            };

            Vector2[] rim =
            {
                new Vector2(0f, 0f), new Vector2(20f, 9f), new Vector2(43f, 17f), new Vector2(60f, 18f), new Vector2(70f, 2f), new Vector2(78f, -20f), new Vector2(66f, -11f),
                new Vector2(57f, -9f), new Vector2(51f, -18f), new Vector2(45f, -31f), new Vector2(37f, -18f), new Vector2(29f, -11f), new Vector2(22f, -16f), new Vector2(16f, -26f), new Vector2(9f, -12f)
            };
            Part wingPart = new Part { name = "Wing", columns = rim.Length * 4, rows = 12, size = 64, line = line };
            wingPart.surface = (u, v) =>
            {
                float at = Mathf.Repeat(u, 1f) * rim.Length;
                int i = (int)at % rim.Length;
                Vector2 middle = new Vector2(36f, 0f), edge = Vector2.Lerp(rim[i], rim[(i + 1) % rim.Length], at - (int)at) - middle, flat = middle + edge * Mathf.Sin(v * Mathf.PI);
                float bend = flat.x * 0.00095f;
                return (V(bend, flat.y * 0.00095f, Mathf.Cos(v * Mathf.PI) * -0.0025f - bend * bend * 3f), V(edge.normalized.x * Mathf.Sin(v * Mathf.PI), edge.normalized.y * Mathf.Sin(v * Mathf.PI), -Mathf.Cos(v * Mathf.PI)).normalized);
            };
            wingPart.paint = (p, n) =>
            {
                float x = p.x / 0.00095f, y = p.y / 0.00095f;
                Color color = Over(C(82, 64, 84), C(66, 52, 74), Mathf.Clamp01(-y / 20f));
                float bones = Mathf.Min(Stroke(x, y, 2f, 1f, 58f, 15f, 2.4f, 1.6f), Mathf.Min(Stroke(x, y, 58f, 15f, 45f, -28f, 1.4f, 0.6f), Stroke(x, y, 30f, 9f, 17f, -23f, 1.4f, 0.6f)));
                return Over(color, line, Mathf.Clamp01(0.5f - bones) * 0.75f);
            };

            Part Leg(bool front)
            {
                Part leg = new Part { name = "Leg", center = V(0f, -0.05f, 0f), columns = 40, rows = 32, size = 192, line = line };
                leg.shape = p => Join(Limb(p, V(0f, 0f, 0f), V(0f, -0.08f, 0f), front ? 0.024f : 0.029f, 0.0185f), Oval(p, V(0f, -0.094f, 0.006f), V(0.0215f, 0.0155f, 0.026f)), 0.014f);
                leg.paint = (p, n) => Beans(Coat(n), C(206, 120, 124), p, n, 0.006f, 0.0215f);
                return leg;
            }

            Part[] parts = { headPart, bodyPart, tailPart, Leg(true), Leg(false), wingPart };
            foreach (Part part in parts)
                Shape(part);
            return parts;
        }

        #region Building

        private static Vector3 Way(float u, float v)
        {
            float around = (u - 0.5f) * Mathf.PI * 2f, up = (v - 0.5f) * Mathf.PI;
            return V(Mathf.Sin(around) * Mathf.Cos(up), Mathf.Sin(up), Mathf.Cos(around) * Mathf.Cos(up));
        }

        private static Vector3 Slope(Func<Vector3, float> shape, Vector3 p)
        {
            const float e = 0.0012f;
            return V(shape(p + Vector3.right * e) - shape(p - Vector3.right * e), shape(p + Vector3.up * e) - shape(p - Vector3.up * e), shape(p + Vector3.forward * e) - shape(p - Vector3.forward * e)).normalized;
        }

        internal static void Shape(Part part)
        {
            int columns = part.columns, rows = part.rows, wide = columns + 1;
            List<Vector3> points = new List<Vector3>(), normals = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> triangles = new List<int>();
            float[] reach = new float[wide * (rows + 1)];
            for (int row = 0; row <= rows; row++)
                for (int column = 0; column <= columns; column++)
                {
                    float u = column / (float)columns, v = row / (float)rows, far = 0.32f;
                    if (part.surface != null)
                    {
                        (Vector3 at, Vector3 way) spot = part.surface(u, v);
                        points.Add(spot.at);
                        normals.Add(spot.way);
                        uvs.Add(new Vector2(u, v));
                        continue;
                    }
                    Vector3 way = Way(u, v);
                    for (int step = 0; step < 60; step++)
                    {
                        float gap = part.shape(part.center + way * far);
                        if (gap < 0.0002f)
                            break;
                        far -= gap * 0.8f;
                    }
                    reach[points.Count] = far;
                    points.Add(part.center + way * far);
                    normals.Add(Slope(part.shape, part.center + way * far));
                    uvs.Add(new Vector2(u, v));
                    if (row == rows || column == columns)
                        continue;
                    int at = row * wide + column;
                    triangles.AddRange(new[] { at, at + 1, at + wide + 1, at, at + wide + 1, at + wide });
                }

            if (part.surface != null)
            {
                float outward = 0f;
                for (int i = 0; i < rows * wide - 1; i++)
                    outward += Vector3.Dot(Vector3.Cross(points[i + 1] - points[i], points[i + wide] - points[i]), normals[i]);
                bool turned = outward < 0f;
                for (int row = 0; row < rows; row++)
                    for (int column = 0; column < columns; column++)
                    {
                        int at = row * wide + column, left = turned ? at + wide + 1 : at + 1, right = turned ? at + 1 : at + wide + 1;
                        triangles.AddRange(new[] { at, left, right, at, turned ? at + wide : right, turned ? left : at + wide });
                    }
            }

            foreach ((Vector3 at, Vector3 way, float length, float width) in part.tufts)
                Tuft(part, at, way.normalized, length, width, points, normals, uvs, triangles);

            part.points = points.ToArray();
            part.normals = normals.ToArray();
            part.uvs = uvs.ToArray();
            part.triangles = triangles.ToArray();
            Paint(part, reach, wide);
        }

        private static void Tuft(Part part, Vector3 at, Vector3 way, float length, float width, List<Vector3> points, List<Vector3> normals, List<Vector2> uvs, List<int> triangles)
        {
            Vector3 outward = Slope(part.shape, at), side = Vector3.Cross(way, outward).normalized, up = Vector3.Cross(side, way);
            Vector3 local = (at - part.center).normalized;
            Vector2 uv = new Vector2(Mathf.Atan2(local.x, local.z) / (Mathf.PI * 2f) + 0.5f, Mathf.Asin(local.y) / Mathf.PI + 0.5f);
            const int sides = 8, steps = 5;
            int start = points.Count;
            for (int step = 0; step <= steps; step++)
            {
                float along = step / (float)steps, thick = width * Mathf.Pow(1f - along, 0.75f);
                Vector3 middle = at + way * (length * (along - 0.25f)) + outward * (length * 0.28f * along * along);
                for (int i = 0; i < sides; i++)
                {
                    float turn = i * Mathf.PI * 2f / sides;
                    Vector3 round = side * Mathf.Cos(turn) + up * (Mathf.Sin(turn) * 0.45f);
                    points.Add(middle + round * thick);
                    normals.Add((round + way * 0.25f).normalized);
                    uvs.Add(uv);
                    if (step == steps)
                        continue;
                    int a = start + step * sides + i, b = start + step * sides + (i + 1) % sides;
                    triangles.AddRange(new[] { a, b + sides, b, a, a + sides, b + sides });
                }
            }
        }

        private static void Paint(Part part, float[] reach, int wide)
        {
            int height = part.size, width = height * 2, looks = part.face == null ? 1 : 3;
            part.pixels = new Color32[looks][];
            for (int look = 0; look < looks; look++)
                part.pixels[look] = new Color32[width * height];

            Parallel.For(0, height, new ParallelOptions { MaxDegreeOfParallelism = Mathf.Max(1, Environment.ProcessorCount / 4) }, y =>
            {
                float v = (y + 0.5f) / height, row = v * part.rows;
                int low = Mathf.Min((int)row, part.rows - 1);
                for (int x = 0; x < width; x++)
                {
                    float u = (x + 0.5f) / width, column = u * part.columns;
                    if (part.surface != null)
                    {
                        (Vector3 at, Vector3 way) spot = part.surface(u, v);
                        part.pixels[0][y * width + x] = part.paint(spot.at, spot.way);
                        continue;
                    }
                    int left = Mathf.Min((int)column, part.columns - 1), at = low * wide + left;
                    float a = column - left, b = row - low;
                    float far = Mathf.Lerp(Mathf.Lerp(reach[at], reach[at + 1], a), Mathf.Lerp(reach[at + wide], reach[at + wide + 1], a), b);
                    Vector3 p = part.center + Way(u, v) * far;
                    Vector3 n = Vector3.Lerp(Vector3.Lerp(part.normals[at], part.normals[at + 1], a), Vector3.Lerp(part.normals[at + wide], part.normals[at + wide + 1], a), b);
                    Color color = part.paint(p, n);
                    for (int look = 0; look < looks; look++)
                        part.pixels[look][y * width + x] = part.face != null && p.z > part.faceFront && p.y < part.faceTop ? part.face(p, look, color) : color;
                }
            });
        }

        private static void Finish(Part part)
        {
            if (part.mesh != null)
                return;
            part.mesh = new Mesh { name = "iiMenu_Pixiu" + part.name };
            part.mesh.SetVertices(part.points);
            part.mesh.SetNormals(part.normals);
            part.mesh.SetUVs(0, part.uvs);
            part.mesh.SetTriangles(part.triangles, 0);
            part.mesh.RecalculateBounds();
            owned.Add(part.mesh);

            part.materials = new Material[part.pixels.Length];
            for (int i = 0; i < part.pixels.Length; i++)
            {
                Texture2D picture = new Texture2D(part.size * 2, part.size, TextureFormat.RGBA32, true) { wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
                picture.SetPixels32(part.pixels[i]);
                picture.Apply(true, true);
                part.materials[i] = new Material(ToyPlayer.UnlitShader) { color = Color.white, mainTexture = picture };
                owned.Add(picture);
                owned.Add(part.materials[i]);
            }
            part.pixels = null;
            part.outline = new Material(ToyPlayer.UnlitShader) { color = part.line };
            part.outline.SetFloat("_Cull", 1f);
            owned.Add(part.outline);
        }

        private static MeshRenderer Place(Part part, string name, Transform parent, Mesh mesh, Material material)
        {
            MeshRenderer renderer = ToyKit.Quad(name, parent, material);
            renderer.GetComponent<MeshFilter>().sharedMesh = mesh;
            return renderer;
        }

        private static readonly Dictionary<Part, Mesh> hulls = new Dictionary<Part, Mesh>();

        private MeshRenderer Add(Part part, Transform parent)
        {
            MeshRenderer renderer = Assemble(part, parent);
            painted.Add(renderer);
            return renderer;
        }

        internal static MeshRenderer Assemble(Part part, Transform parent)
        {
            Finish(part);
            if (!hulls.TryGetValue(part, out Mesh hull))
            {
                Vector3[] grown = new Vector3[part.points.Length];
                for (int i = 0; i < grown.Length; i++)
                    grown[i] = part.points[i] + part.normals[i] * 0.0028f;
                hulls[part] = hull = new Mesh { name = "iiMenu_PixiuLine" };
                hull.SetVertices(grown);
                hull.SetTriangles(part.triangles, 0);
                hull.RecalculateBounds();
                owned.Add(hull);
            }
            Place(part, part.name + "Line", parent, hull, part.outline);
            return Place(part, part.name, parent, part.mesh, part.materials[0]);
        }

        internal static Transform Joint(string name, Transform parent, Vector3 position)
        {
            Transform joint = new GameObject(name).transform;
            joint.SetParent(parent, false);
            joint.localPosition = position;
            return joint;
        }

        private void Build(Part[] parts)
        {
            body = Joint("Hips", holder, Hips);
            Transform hull = Joint("Body", body, -Hips);
            Add(parts[Body], hull);
            head = Joint("Neck", hull, Neck);
            Transform skull = Joint("Skull", head, V(0f, 0.062f, 0.03f));
            faceRenderer = Add(parts[Head], skull);
            faces = parts[Head].materials;
            if (cat)
                for (int i = 0; i < 2; i++)
                {
                    wings[i] = Joint("Wing", hull, V(i == 0 ? -0.022f : 0.022f, 0.192f, -0.006f));
                    wings[i].localScale = V(i == 0 ? -1.3f : 1.3f, 1.3f, 1.3f);
                    Add(parts[Wing], wings[i]);
                }
            else
            {
                Add(parts[HornBack], skull);
                Add(parts[HornFront], skull);
            }
            tail = Joint("Tail", hull, V(0f, 0.17f, -0.14f));
            Add(parts[Tail], tail);
            for (int i = 0; i < 4; i++)
            {
                legs[i] = Joint("Leg", hull, V(i % 2 == 0 ? -0.037f : 0.037f, 0.106f, i < 2 ? 0.045f : -0.088f));
                Add(parts[i < 2 ? FrontLeg : BackLeg], legs[i]);
            }
        }

        private static readonly Vector3 Hips = V(0f, 0.11f, -0.09f), Neck = V(0f, 0.212f, 0.058f);

        #endregion

        // Only the place is sent, so the way it moves is worked out from that on both ends
        public override void Animate(float delta, float size)
        {
            if (body == null)
            {
                if (!models.TryGetValue(breed, out Task<Part[]> model) || !model.IsCompleted)
                    return;
                if (model.IsFaulted)
                {
                    Core.Logs.LogError($"Pixiu: {model.Exception?.InnerException}");
                    models.Remove(breed);
                    return;
                }
                Build(model.Result);
            }

            if (Perch != 0)
                last = holder.position;
            float speed = (holder.position - last).magnitude / Mathf.Max(delta, 0.001f) / Mathf.Max(size, 0.1f), tip = Perch != 0 ? 0f : holder.forward.y;
            last = holder.position;
            age += delta;
            pace = Mathf.Lerp(pace, speed > 20f ? 0f : speed, 1f - Mathf.Exp(-10f * delta));
            // How far it is tipped back tells how it is held: 56 degrees under the front legs, 84 by the scruff
            float held = Mathf.InverseLerp(0.25f, 0.65f, tip);
            scruffed = Mathf.Lerp(scruffed, Mathf.InverseLerp(0.87f, 0.93f, tip), 1f - Mathf.Exp(-10f * delta));
            cuddled = held > 0.5f && scruffed < 0.5f ? cuddled + delta : 0f;
            pace *= 1f - held;
            rest = pace > 0.05f || held > 0f ? 0f : Mathf.Min(rest + delta, Naps ? 60f : 20f);
            rest = Settle(rest, delta);
            touched = Mathf.Lerp(touched, Time.time < touchUntil ? lean : 0f, 1f - Mathf.Exp(-8f * delta));
            bool happy = Time.time < happyUntil;
            float run = Mathf.Clamp01(pace / 1.5f), walk = Mathf.Clamp01(pace / 0.3f), sit = Mathf.SmoothStep(0f, 1f, (rest - 1.2f) * 2f), sleep = Mathf.SmoothStep(0f, 1f, (rest - 25f) * 0.7f);
            sit *= (1f - sleep) * (1f - perched);
            stride += delta * (6f + pace * 4f) * walk;
            float swing = Mathf.Sin(stride) * walk, breath = Mathf.Sin(age * (sleep > 0.5f ? 1.6f : 2.6f)), pitch = sit * -32f + swing * 5f;

            body.localPosition = Hips + V(0f, Mathf.Abs(Mathf.Sin(stride)) * 0.035f * run - sit * 0.046f - sleep * 0.062f, 0f);
            body.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            body.localScale = V(1f + breath * 0.008f + sit * (cat ? 0.2f : 0.1f), 1f + breath * 0.012f, 1f);
            head.localScale = V(1f / body.localScale.x, 1f, 1f);
            head.localRotation = Quaternion.Euler(-pitch + sleep * 14f - swing * 4f + (happy ? -8f : 0f) + held * Mathf.Lerp(52f, 78f, scruffed), sleep * 14f, -touched + Mathf.Sin(age * (happy ? 7f : 0.8f)) * 6f * (1f - sleep) * (1f - run));
            tail.localRotation = Quaternion.Euler(-pitch * 0.6f - sit * 18f - sleep * 38f + run * 8f - held * 40f, Mathf.Sin(age * (happy || run > 0.3f ? 9f : 2.2f)) * 13f * (1f - sleep) + sit * (red ? 32f : -32f), 0f);
            for (int i = 0; i < 4; i++)
            {
                bool front = i < 2, first = i % 3 == 0;
                legs[i].localRotation = Quaternion.Euler((first ? swing : -swing) * 40f + sit * (front ? 30f : 32f) + sleep * (front ? -78f : -80f), sit * (front ? 0f : i % 2 == 0 ? -20f : 20f), 0f);
                if (held > 0f)
                    legs[i].localRotation = Quaternion.Slerp(legs[i].localRotation, front ? Quaternion.Euler(Mathf.Lerp(2f, 52f, scruffed), 0f, (i % 2 == 0 ? -1f : 1f) * Mathf.Lerp(14f, 5f, scruffed)) : Quaternion.Euler(Mathf.Lerp(30f, 22f, scruffed) + Mathf.Sin(age * 2f + i * 2f) * Mathf.Lerp(7f, 3f, scruffed), 0f, i % 2 == 0 ? -8f : 8f), held);
                float thin = cat && front ? 1f - sit * 0.2f : 1f;
                if (cat && front)
                    legs[i].localRotation *= Quaternion.Euler(0f, 0f, sit * (i == 0 ? 9f : -9f));
                legs[i].localScale = V(i % 2 == 0 ? thin : -thin, front ? 1f + sit * 0.2f : 1f - sit * 0.45f, thin);
            }

            PetPerch.Drape(perched, sleep, age, body, Hips + Vector3.down * 0.062f, head, legs);
            if (cat)
                for (int i = 0; i < 2; i++)
                {
                    float flap = (happy && held < 0.5f) || run > 0.3f ? Mathf.Sin(age * 22f) * 28f : Mathf.Sin(age * 2.2f) * 5f;
                    wings[i].localRotation = Quaternion.Euler(-pitch * 0.5f, 0f, 0f) * Quaternion.Euler(0f, i == 0 ? -24f : 24f, 0f) * Quaternion.Euler(0f, 0f, (i == 0 ? -1f : 1f) * (flap + 6f - sleep * 30f));
                }

            bool closed = sleep > 0.5f || Mathf.Repeat(age, 3.7f) < 0.13f;
            Material face = faces[happy || cuddled > 0.5f ? 2 : closed ? 1 : 0];
            if (faceRenderer.sharedMaterial != face)
                faceRenderer.sharedMaterial = face;

            if (sleep < 1f || Time.time < snoreAt)
                return;
            snoreAt = Time.time + 2.2f;
            ToyWorld.Say(head.position + Vector3.up * (0.25f * size), "z", Color.white, 0.5f);
        }

        public static void Free()
        {
            foreach (Object asset in owned)
                if (asset != null)
                    Object.Destroy(asset);
            owned.Clear();
            hulls.Clear();
            models.Clear();
        }
    }
}
