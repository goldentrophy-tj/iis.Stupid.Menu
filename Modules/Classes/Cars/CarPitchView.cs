/*
 * ii's Stupid Menu  Modules/Classes/Cars/CarPitchView.cs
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
using iiMenu.Modules.Classes.Trials;
using iiMenu.Extensions;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;
using TextMeshPro = TMPro.TextMeshPro;

namespace iiMenu.Modules.Classes.Cars
{
    /// <summary>The pitch of Car Soccer with everything on it.</summary>
    public sealed class CarPitchView
    {
        public static readonly Color32 Blue = new Color32(45, 125, 255, 255), Orange = new Color32(255, 125, 25, 255);
        private static readonly Color32 line = new Color32(235, 245, 240, 255), net = new Color32(205, 215, 225, 255);
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private const float Deep = 1f, Tall = CarPitch.Height + 3f, PadAgain = 8f;

        private readonly CarPitch pitch;
        private readonly GameObject root;
        private readonly Transform ball, shade, shadow;
        private readonly MeshRenderer[] glows = new MeshRenderer[8], arrows = new MeshRenderer[8];
        private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        private readonly TextMeshPro[] boards = new TextMeshPro[2];
        private readonly List<Pad> pads = new List<Pad>();
        private readonly float radius;
        private int shownBlue = -1, shownOrange;
        private string shownClock;

        private sealed class Pad
        {
            public Vector3 place;
            public bool big;
            public float readyAt;
            public MeshRenderer glow;
        }

        public CarPitchView(CarPitch pitch, float radius, Vector3 place, Quaternion facing)
        {
            this.pitch = pitch;
            this.radius = radius;
            root = new GameObject("iiMenu_CarPitch");
            root.transform.SetParent(ToyWorld.Root, false);
            root.transform.SetPositionAndRotation(place, facing);

            Solids();
            Ground();
            Glass();
            Material skin = new Material(ToyPlayer.UnlitShader) { color = Color.white, mainTexture = Skin() };
            OwnedAssets.Track(root, skin);
            OwnedAssets.Track(root, skin.mainTexture);
            Mesh sphere = Sphere(32, 20);
            OwnedAssets.Track(root, sphere);
            ball = Part("Ball", sphere, skin).transform;
            Material dark = ToyKit.Blended(Shading(), false);
            OwnedAssets.Track(root, dark);
            OwnedAssets.Track(root, dark.mainTexture);
            shade = Part("Shade", sphere, dark).transform;
            ball.localScale = Vector3.one * radius;
            shade.localScale = Vector3.one * (radius * 1.004f);
            shadow = Quad("Shadow", ToyKit.Soft, new Color32(0, 0, 0, 170)).transform;
            shadow.localRotation = Quaternion.Euler(90f, 0f, 0f);

            for (int i = 0; i < glows.Length; i++)
            {
                glows[i] = Quad("Team", ToyKit.Glow, Blue);
                glows[i].transform.localScale = new Vector3(3.6f, 5.2f, 1f);
                arrows[i] = Part("Arrow", Arrow(), ToyKit.Solid);
                glows[i].enabled = arrows[i].enabled = false;
            }
            for (int i = 0; i < 2; i++)
            {
                boards[i] = TrialView.Text("Score", root.transform, 14f);
                boards[i].gameObject.layer = 0;
                boards[i].alignment = TextAlignmentOptions.Center;
                boards[i].rectTransform.pivot = Vector2.one * 0.5f;
                boards[i].rectTransform.sizeDelta = new Vector2(12f, 3f);
                boards[i].transform.localPosition = new Vector3(0f, CarPitch.GoalHeight + 2.6f, (i == 0 ? 1f : -1f) * (pitch.halfLength - 0.1f));
                boards[i].transform.localRotation = Quaternion.Euler(0f, i == 0 ? 0f : 180f, 0f);
            }
            MakePads();
            ToyKit.Flush();
        }

        public void Remove()
        {
            if (root != null)
                Object.Destroy(root);
        }

        #region Building it
        private MeshRenderer Part(string name, Mesh mesh, Material material)
        {
            GameObject made = new GameObject(name);
            made.transform.SetParent(root.transform, false);
            made.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = made.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        private MeshRenderer Quad(string name, Material material, Color color)
        {
            MeshRenderer made = ToyKit.Quad(name, root.transform, material);
            Paint(made, color);
            return made;
        }

        private void Paint(MeshRenderer renderer, Color color)
        {
            block.SetColor(BaseColor, color);
            renderer.SetPropertyBlock(block);
        }

        private static int SolidLayer
        {
            get
            {
                int mask = ToyPlayer.MapMask;
                for (int i = 0; i < 32; i++)
                    if ((mask >> i & 1) != 0)
                        return i;
                return 0;
            }
        }

        private void Solids()
        {
            GameObject solid = new GameObject("Solid") { layer = SolidLayer };
            solid.transform.SetParent(root.transform, false);
            void Box(Vector3 center, Vector3 size, float turn = 0f)
            {
                GameObject holder = solid;
                if (turn != 0f)
                {
                    holder = new GameObject("Corner") { layer = solid.layer };
                    holder.transform.SetParent(solid.transform, false);
                    holder.transform.localPosition = center;
                    holder.transform.localRotation = Quaternion.Euler(0f, turn, 0f);
                    center = Vector3.zero;
                }
                BoxCollider box = holder.AddComponent<BoxCollider>();
                box.center = center;
                box.size = size;
            }
            float w = pitch.halfWidth, l = pitch.halfLength, end = l + CarPitch.GoalDepth, half = Deep * 0.5f, high = Tall * 0.5f;
            Box(new Vector3(0f, -half, 0f), new Vector3(w * 2f + 2f, Deep, end * 2f + 2f));
            for (int side = -1; side < 2; side += 2)
            {
                Box(new Vector3(side * (w + half), high, 0f), new Vector3(Deep, Tall, l * 2f + 2f));
                float wide = w - pitch.goal;
                for (int part = -1; part < 2; part += 2)
                {
                    Box(new Vector3(part * (pitch.goal + wide * 0.5f), high, side * (l + half)), new Vector3(wide, Tall, Deep));
                    Box(new Vector3(part * (pitch.goal + half), CarPitch.GoalHeight * 0.5f, side * (l + CarPitch.GoalDepth * 0.5f)), new Vector3(Deep, CarPitch.GoalHeight, CarPitch.GoalDepth));
                    float inward = pitch.corner * 0.5f - half * CarPitch.Half;
                    Box(new Vector3(part * (w - inward), high, side * (l - inward)), new Vector3(pitch.corner * 1.5f, Tall, Deep), part * side * 45f);
                }
                Box(new Vector3(0f, (CarPitch.GoalHeight + Tall) * 0.5f, side * (l + half)), new Vector3(pitch.goal * 2f, Tall - CarPitch.GoalHeight, Deep));
                Box(new Vector3(0f, CarPitch.GoalHeight * 0.5f, side * (end + half)), new Vector3(pitch.goal * 2f + 2f, CarPitch.GoalHeight, Deep));
                Box(new Vector3(0f, CarPitch.GoalHeight + 0.1f, side * (l + CarPitch.GoalDepth * 0.5f)), new Vector3(pitch.goal * 2f, 0.2f, CarPitch.GoalDepth));
            }
        }

        private void Ground()
        {
            ToyMesh mesh = new ToyMesh();
            float w = pitch.halfWidth, l = pitch.halfLength, cut = pitch.corner;
            float Width(float z) => Mathf.Min(w, w + l - cut - Mathf.Abs(z));
            void Flat(float x1, float z1, float x2, float z2, float y, Color32 color, bool glow = false) =>
                mesh.Quad(new Vector3(x1, y, z1), new Vector3(x1, y, z2), new Vector3(x2, y, z2), new Vector3(x2, y, z1), color, glow);

            const int Stripes = 12;
            List<float> cuts = new List<float> { -l + cut, l - cut };
            for (int i = 0; i <= Stripes; i++)
                cuts.Add(Mathf.Lerp(-l, l, i / (float)Stripes));
            cuts.Sort();
            for (int i = 1; i < cuts.Count; i++)
            {
                float a = cuts[i - 1], b = cuts[i], middle = (a + b) * 0.5f;
                if (b - a < 0.001f)
                    continue;
                bool even = (int)((middle + l) / (l * 2f) * Stripes) % 2 == 0;
                Color32 grass = even ? new Color32(58, 126, 66, 255) : new Color32(50, 112, 58, 255);
                mesh.Quad(new Vector3(-Width(a), 0f, a), new Vector3(-Width(b), 0f, b), new Vector3(Width(b), 0f, b), new Vector3(Width(a), 0f, a), grass);
            }
            const float Up = 0.02f, Thin = 0.12f;
            Flat(-w, -Thin, w, Thin, Up, line);
            float round = w * 0.28f;
            for (int i = 0; i < 48; i++)
            {
                Vector3 At(int step, float far) => new Vector3(Mathf.Sin(step * Mathf.PI / 24f) * far, Up, Mathf.Cos(step * Mathf.PI / 24f) * far);
                mesh.Quad(At(i, round - Thin), At(i, round + Thin), At(i + 1, round + Thin), At(i + 1, round - Thin), line);
            }
            for (int side = -1; side < 2; side += 2)
            {
                Color32 color = side > 0 ? Orange : Blue;
                float end = l + CarPitch.GoalDepth, g = pitch.goal, box = g + 2.5f, front = l - w * 0.3f, h = CarPitch.GoalHeight;
                Flat(-g, side * l, g, side * end, 0f, new Color32((byte)(color.r / 3), (byte)(color.g / 3), (byte)(color.b / 3), 255));
                Flat(-g, side * l - Thin, g, side * l + Thin, Up, line);
                Flat(-box, side * front - Thin, box, side * front + Thin, Up, line);
                for (int part = -1; part < 2; part += 2)
                {
                    Flat(part * box - Thin, side * Mathf.Min(l, w + l - cut - box), part * box + Thin, side * front, Up, line);
                    mesh.Tube(new Vector3(part * g, 0f, side * l), new Vector3(part * g, h, side * l), 0.13f, 0.13f, color, 8, true);
                    mesh.Tube(new Vector3(part * g, h, side * l), new Vector3(part * g, h, side * end), 0.07f, 0.07f, color, 6, true);
                    mesh.Tube(new Vector3(part * g, 0f, side * end), new Vector3(part * g, h, side * end), 0.07f, 0.07f, color, 6, true);
                }
                mesh.Tube(new Vector3(-g, h, side * l), new Vector3(g, h, side * l), 0.13f, 0.13f, color, 8, true);
                mesh.Tube(new Vector3(-g, h, side * end), new Vector3(g, h, side * end), 0.07f, 0.07f, color, 6, true);

                const float Gap = 0.6f, String = 0.018f;
                int across = Mathf.RoundToInt(g * 2f / Gap), up = Mathf.RoundToInt(h / Gap), deep = Mathf.RoundToInt(CarPitch.GoalDepth / Gap);
                for (int i = 1; i < across; i++)
                {
                    float x = Mathf.Lerp(-g, g, i / (float)across);
                    mesh.Quad(new Vector3(x - String, 0f, side * end), new Vector3(x - String, h, side * end), new Vector3(x + String, h, side * end), new Vector3(x + String, 0f, side * end), net, true);
                    Flat(x - String, side * l, x + String, side * end, h, net, true);
                }
                for (int i = 1; i < up; i++)
                {
                    float y = h * i / up;
                    mesh.Quad(new Vector3(-g, y - String, side * end), new Vector3(-g, y + String, side * end), new Vector3(g, y + String, side * end), new Vector3(g, y - String, side * end), net, true);
                    for (int part = -1; part < 2; part += 2)
                        mesh.Quad(new Vector3(part * g, y - String, side * l), new Vector3(part * g, y + String, side * l), new Vector3(part * g, y + String, side * end), new Vector3(part * g, y - String, side * end), net, true);
                }
                for (int i = 1; i < deep; i++)
                {
                    float z = side * (l + CarPitch.GoalDepth * i / deep);
                    Flat(-g, z - String, g, z + String, h, net, true);
                    for (int part = -1; part < 2; part += 2)
                        mesh.Quad(new Vector3(part * g, 0f, z - String), new Vector3(part * g, h, z - String), new Vector3(part * g, h, z + String), new Vector3(part * g, 0f, z + String), net, true);
                }
            }
            // A rim along the walls, so the glass can be seen from every side
            foreach ((Vector3 a, Vector3 b) in Outline())
            {
                Color32 color = a.z + b.z > 0f ? Orange : Blue;
                mesh.Tube(a + Vector3.up * 0.08f, b + Vector3.up * 0.08f, 0.08f, 0.08f, color, 6, true);
                mesh.Tube(a + Vector3.up * CarPitch.Height, b + Vector3.up * CarPitch.Height, 0.06f, 0.06f, color, 6, true);
            }
            mesh.Make("Ground", root.transform);
        }

        // The walls from above, cut in the middle where the color changes
        private IEnumerable<(Vector3, Vector3)> Outline()
        {
            float w = pitch.halfWidth, l = pitch.halfLength, cut = pitch.corner, g = pitch.goal;
            for (int x = -1; x < 2; x += 2)
                for (int z = -1; z < 2; z += 2)
                {
                    yield return (new Vector3(x * w, 0f, 0f), new Vector3(x * w, 0f, z * (l - cut)));
                    yield return (new Vector3(x * w, 0f, z * (l - cut)), new Vector3(x * (w - cut), 0f, z * l));
                    yield return (new Vector3(x * (w - cut), 0f, z * l), new Vector3(x * g, 0f, z * l));
                }
        }

        private void Glass()
        {
            List<Vector3> points = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int>[] indices = { new List<int>(), new List<int>() };
            void Wall(Vector3 a, Vector3 b, float low)
            {
                int start = points.Count;
                points.AddRange(new[] { a + Vector3.up * low, a + Vector3.up * CarPitch.Height, b + Vector3.up * CarPitch.Height, b + Vector3.up * low });
                float from = low / CarPitch.Height;
                uvs.AddRange(new[] { new Vector2(0f, from), Vector2.up, Vector2.one, new Vector2(1f, from) });
                indices[a.z + b.z > 0f ? 1 : 0].AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
            }
            foreach ((Vector3 a, Vector3 b) in Outline())
                Wall(a, b, 0f);
            for (int side = -1; side < 2; side += 2)
                Wall(new Vector3(-pitch.goal, 0f, side * pitch.halfLength), new Vector3(pitch.goal, 0f, side * pitch.halfLength), CarPitch.GoalHeight);

            Mesh mesh = new Mesh { name = "iiMenu_Glass", subMeshCount = 2 };
            mesh.SetVertices(points);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(indices[0], 0);
            mesh.SetTriangles(indices[1], 1);
            mesh.RecalculateBounds();
            Texture2D fade = new Texture2D(1, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 32; y++)
            {
                float low = 1f - y / 31f;
                fade.SetPixel(0, y, new Color(1f, 1f, 1f, 0.1f + 0.32f * low * low * low));
            }
            fade.Apply(false, true);
            Material blue = ToyKit.Blended(fade, false), orange = ToyKit.Blended(fade, false);
            blue.color = Blue;
            orange.color = Orange;
            MeshRenderer glass = Part("Glass", mesh, blue);
            glass.sharedMaterials = new[] { blue, orange };
            foreach (Object made in new Object[] { mesh, fade, blue, orange })
                OwnedAssets.Track(root, made);
        }

        private static Mesh Sphere(int around, int up)
        {
            List<Vector3> points = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> indices = new List<int>();
            for (int y = 0; y <= up; y++)
                for (int x = 0; x <= around; x++)
                {
                    float v = Mathf.PI * y / up, u = Mathf.PI * 2f * x / around;
                    points.Add(new Vector3(Mathf.Sin(v) * Mathf.Cos(u), -Mathf.Cos(v), Mathf.Sin(v) * Mathf.Sin(u)));
                    uvs.Add(new Vector2(x / (float)around, y / (float)up));
                    if (x == around || y == up)
                        continue;
                    int at = y * (around + 1) + x, over = at + around + 1;
                    indices.AddRange(new[] { at, over, over + 1, at, over + 1, at + 1 });
                }
            Mesh mesh = new Mesh { name = "iiMenu_CarBall" };
            mesh.SetVertices(points);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        // The corners of an icosahedron are the black patches of a ball, and the seams run where two patches are just as close
        private static Texture2D Skin()
        {
            const int Wide = 512, High = 256;
            float golden = (1f + Mathf.Sqrt(5f)) * 0.5f;
            List<Vector3> dark = new List<Vector3>(), light = new List<Vector3>();
            for (int a = -1; a < 2; a += 2)
                for (int b = -1; b < 2; b += 2)
                {
                    dark.Add(new Vector3(0f, a, b * golden).normalized);
                    dark.Add(new Vector3(a, b * golden, 0f).normalized);
                    dark.Add(new Vector3(b * golden, 0f, a).normalized);
                    light.Add(new Vector3(0f, a / golden, b * golden).normalized);
                    light.Add(new Vector3(a / golden, b * golden, 0f).normalized);
                    light.Add(new Vector3(b * golden, 0f, a / golden).normalized);
                    light.Add(new Vector3(a, b, 1f).normalized);
                    light.Add(new Vector3(a, b, -1f).normalized);
                }
            Color32[] pixels = new Color32[Wide * High];
            for (int y = 0; y < High; y++)
                for (int x = 0; x < Wide; x++)
                {
                    float v = Mathf.PI * (y + 0.5f) / High, u = Mathf.PI * 2f * x / Wide;
                    Vector3 way = new Vector3(Mathf.Sin(v) * Mathf.Cos(u), -Mathf.Cos(v), Mathf.Sin(v) * Mathf.Sin(u));
                    float first = -2f, second = -2f;
                    bool black = false;
                    void Near(Vector3 patch, float extra, bool isBlack)
                    {
                        float close = Vector3.Dot(way, patch) + extra;
                        if (close > first)
                        {
                            second = first;
                            first = close;
                            black = isBlack;
                        }
                        else if (close > second)
                            second = close;
                    }
                    foreach (Vector3 patch in dark)
                        Near(patch, -0.018f, true);
                    foreach (Vector3 patch in light)
                        Near(patch, 0f, false);
                    bool seam = first - second < 0.014f;
                    pixels[y * Wide + x] = seam ? new Color32(120, 130, 142, 255) : black ? new Color32(38, 44, 54, 255) : new Color32(244, 247, 250, 255);
                }
            Texture2D texture = new Texture2D(Wide, High, TextureFormat.RGBA32, true) { anisoLevel = 4 };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        private static Texture2D Shading()
        {
            Texture2D texture = new Texture2D(1, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 32; y++)
                texture.SetPixel(0, y, new Color(0.03f, 0.06f, 0.1f, 0.62f * Mathf.Pow(1f - y / 31f, 1.5f)));
            texture.Apply(false, true);
            return texture;
        }

        private Mesh arrow;
        private Mesh Arrow()
        {
            if (arrow == null)
            {
                arrow = new ToyMesh().Tube(Vector3.zero, Vector3.up * 0.42f, 0.01f, 0.26f, new Color32(255, 255, 255, 255), 4, true).Build();
                OwnedAssets.Track(root, arrow);
            }
            return arrow;
        }

        private void MakePads()
        {
            float w = pitch.halfWidth, l = pitch.halfLength;
            void Add(float x, float z, bool big)
            {
                Pad pad = new Pad { place = new Vector3(x, 0f, z), big = big, glow = Quad("Boost", ToyKit.Glow, new Color32(255, 190, 40, 255)) };
                pad.glow.transform.localPosition = pad.place + Vector3.up * 0.05f;
                pad.glow.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                pad.glow.transform.localScale = Vector3.one * (big ? 4.2f : 1.9f);
                pads.Add(pad);
            }
            for (int x = -1; x < 2; x += 2)
            {
                Add(x * w * 0.86f, 0f, true);
                for (int z = -1; z < 2; z += 2)
                {
                    Add(x * w * 0.76f, z * l * 0.76f, true);
                    Add(x * w * 0.45f, z * l * 0.3f, false);
                    Add(x * w * 0.5f, z * l * 0.62f, false);
                }
            }
            for (int z = -1; z < 2; z += 2)
            {
                Add(0f, z * l * 0.22f, false);
                Add(0f, z * l * 0.7f, false);
            }
        }
        #endregion

        #region Each frame
        public void Ball(Vector3 position, Vector3 spin, float delta)
        {
            ball.localPosition = shade.localPosition = position;
            float speed = spin.magnitude;
            if (speed > 0.01f)
                ball.localRotation = Quaternion.AngleAxis(speed * Mathf.Rad2Deg * delta, spin / speed) * ball.localRotation;
            shadow.localPosition = new Vector3(position.x, 0.03f, position.z);
            shadow.localScale = Vector3.one * (radius * (2.3f + position.y * 0.12f));
        }

        public void Marker(int i, Transform car, bool orange, bool mine)
        {
            bool show = car != null;
            if (glows[i].enabled != show)
                glows[i].enabled = show;
            if (arrows[i].enabled != (show && !mine))
                arrows[i].enabled = show && !mine;
            if (!show)
                return;
            Paint(glows[i], orange ? Orange : Blue);
            Paint(arrows[i], orange ? Orange : Blue);
            Vector3 at = root.transform.InverseTransformPoint(car.position);
            glows[i].transform.localPosition = new Vector3(at.x, 0.04f, at.z);
            glows[i].transform.rotation = Quaternion.Euler(90f, car.eulerAngles.y, 0f);
            arrows[i].transform.localPosition = at + Vector3.up * 1.6f;
        }

        /// <summary>How much boost you get at that place right now.</summary>
        public float Pads(Vector3 at)
        {
            float got = 0f;
            foreach (Pad pad in pads)
            {
                bool ready = Time.time > pad.readyAt;
                if (pad.glow.enabled != ready)
                    pad.glow.enabled = ready;
                float reach = pad.big ? 2f : 1.3f;
                if (!ready || at.y > 1.5f || (new Vector2(at.x, at.z) - new Vector2(pad.place.x, pad.place.z)).sqrMagnitude > reach * reach)
                    continue;
                pad.readyAt = Time.time + (pad.big ? PadAgain : PadAgain * 0.5f);
                got += pad.big ? 100f : 12f;
                ToyWorld.Play("click", root.transform.TransformPoint(pad.place), 0.7f, pad.big ? 0.8f : 1.3f, null);
            }
            return got;
        }

        public void Score(int blue, int orange, string clock)
        {
            if (blue == shownBlue && orange == shownOrange && clock == shownClock)
                return;
            shownBlue = blue;
            shownOrange = orange;
            shownClock = clock;
            foreach (TextMeshPro board in boards)
                board.SafeSetText($"<color=#4FA3FF>{blue}</color>  :  <color=#FF9A3C>{orange}</color>\n<size=45%>{clock}</size>");
        }
        #endregion
    }
}
