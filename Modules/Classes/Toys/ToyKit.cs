/*
 * ii's Stupid Menu  Modules/Classes/Toys/ToyKit.cs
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

using iiMenu.Libraries.Core;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes.Toys
{
    /// <summary>Builds flat shaded low poly meshes. Colors and their shading sit in one shared palette texture, so every toy uses the same material.</summary>
    public sealed partial class ToyMesh
    {
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector2> uvs = new List<Vector2>();
        private readonly List<int> triangles = new List<int>();
        private Vector3 offset;
        private bool ready;
        private Quaternion turn = Quaternion.identity;

        public ToyMesh At(Vector3 position, Vector3 euler = default)
        {
            offset = position;
            turn = Quaternion.Euler(euler);
            return this;
        }

        public ToyMesh Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 color, bool glow = false)
        {
            Tri(a, b, c, color, glow);
            return Tri(a, c, d, color, glow);
        }

        public ToyMesh Tri(Vector3 a, Vector3 b, Vector3 c, Color32 color, bool glow = false)
        {
            a = turn * a + offset;
            b = turn * b + offset;
            c = turn * c + offset;
            Vector3 normal = Vector3.Cross(b - a, c - a);
            if (normal.sqrMagnitude < 1e-14f)
                return this;

            Vector2 uv = ToyKit.Shade(color, glow ? 1f : 0.5f + 0.5f * Vector3.Dot(normal.normalized, new Vector3(0.35f, 0.85f, -0.4f)));
            int start = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            for (int i = 0; i < 3; i++)
            {
                uvs.Add(uv);
                triangles.Add(start + i);
            }
            return this;
        }

        /// <summary>front is how big the +Z face is compared to the back one.</summary>
        public ToyMesh Box(Vector3 center, Vector3 size, Color32 color, float frontX = 1f, float frontY = 1f, bool glow = false)
        {
            Vector3 h = size * 0.5f;
            Vector3 P(float x, float y, float z) => center + new Vector3(x * h.x * (z > 0f ? frontX : 1f), y * h.y * (z > 0f ? frontY : 1f), z * h.z);
            Vector3 a = P(-1, -1, -1), b = P(1, -1, -1), c = P(1, 1, -1), d = P(-1, 1, -1), e = P(-1, -1, 1), f = P(1, -1, 1), g = P(1, 1, 1), i = P(-1, 1, 1);
            Quad(a, d, c, b, color, glow);
            Quad(e, f, g, i, color, glow);
            Quad(d, i, g, c, color, glow);
            Quad(a, b, f, e, color, glow);
            Quad(b, c, g, f, color, glow);
            return Quad(a, e, i, d, color, glow);
        }

        public ToyMesh Tube(Vector3 from, Vector3 to, float startRadius, float endRadius, Color32 color, int sides = 8, bool glow = false, bool caps = true)
        {
            Vector3 axis = (to - from).normalized;
            Vector3 right = Vector3.Cross(Mathf.Abs(axis.y) > 0.9f ? Vector3.right : Vector3.up, axis).normalized;
            Vector3 up = Vector3.Cross(axis, right);
            Vector3 Ring(int i)
            {
                float angle = (i + 0.5f) * Mathf.PI * 2f / sides;
                return right * Mathf.Cos(angle) + up * Mathf.Sin(angle);
            }

            for (int i = 0; i < sides; i++)
            {
                Vector3 a = Ring(i), b = Ring(i + 1);
                Quad(from + a * startRadius, from + b * startRadius, to + b * endRadius, to + a * endRadius, color, glow);
                if (!caps)
                    continue;
                Tri(from, from + b * startRadius, from + a * startRadius, color, glow);
                Tri(to, to + a * endRadius, to + b * endRadius, color, glow);
            }
            return this;
        }

        public ToyMesh Ball(Vector3 center, Vector3 radius, Color32 color, int rings = 6, int sides = 10, bool glow = false)
        {
            Vector3 P(int ring, int side)
            {
                float v = Mathf.PI * ring / rings, u = Mathf.PI * 2f * side / sides;
                return center + new Vector3(Mathf.Sin(v) * Mathf.Cos(u) * radius.x, Mathf.Cos(v) * radius.y, Mathf.Sin(v) * Mathf.Sin(u) * radius.z);
            }

            for (int ring = 0; ring < rings; ring++)
                for (int side = 0; side < sides; side++)
                    Quad(P(ring, side), P(ring, side + 1), P(ring + 1, side + 1), P(ring + 1, side), color, glow);
            return this;
        }

        /// <summary>A flat outline in the YZ plane pushed out along X, for blades and axe heads. Points go around the shape once.</summary>
        public ToyMesh Plate(Vector2[] points, float thickness, Color32 color, bool glow = false)
        {
            float half = thickness * 0.5f, area = 0f;
            Vector2 middle = Vector2.zero;
            for (int i = 0; i < points.Length; i++)
            {
                Vector2 a = points[i], b = points[(i + 1) % points.Length];
                middle += a / points.Length;
                area += a.x * b.y - b.x * a.y;
            }

            for (int i = 0; i < points.Length; i++)
            {
                Vector2 a = points[i], b = points[(i + 1) % points.Length];
                if (area < 0f)
                    (a, b) = (b, a);
                Tri(new Vector3(half, middle.y, middle.x), new Vector3(half, b.y, b.x), new Vector3(half, a.y, a.x), color, glow);
                Tri(new Vector3(-half, middle.y, middle.x), new Vector3(-half, a.y, a.x), new Vector3(-half, b.y, b.x), color, glow);
                Quad(new Vector3(-half, a.y, a.x), new Vector3(half, a.y, a.x), new Vector3(half, b.y, b.x), new Vector3(-half, b.y, b.x), color, glow);
            }
            return this;
        }

        /// <summary>For meshes that are moved by hand. Every three corners are a triangle.</summary>
        public (Vector3[] places, Vector2[] uvs) Corners() => (vertices.ToArray(), uvs.ToArray());

        /// <summary>The slow part of Build, for another thread. ToyKit.Solid has to be there already.</summary>
        public ToyMesh Prepare()
        {
            if (ready)
                return this;
            ready = true;
            Outline();
            Bake();
            return this;
        }

        /// <summary>Editable keeps the points, for a mesh that bends.</summary>
        public Mesh Build(bool editable = false)
        {
            Prepare();
            Mesh mesh = new Mesh { name = "iiMenu_Toy" };
            if (vertices.Count > 65000)
                mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = hull == null ? 1 : 2;
            mesh.SetTriangles(triangles, 0);
            if (hull != null)
                mesh.SetTriangles(hull, 1);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(!editable);
            return mesh;
        }

        public GameObject Make(string name, Transform parent = null)
        {
            GameObject made = new GameObject(name);
            made.transform.SetParent(parent, false);
            Mesh mesh = Build();
            made.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = made.AddComponent<MeshRenderer>();
            if (hull == null)
                renderer.sharedMaterial = ToyKit.Solid;
            else
                renderer.sharedMaterials = ToyKit.Lined;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            OwnedAssets.Track(made, mesh);
            return made;
        }
    }

    public static class ToyKit
    {
        private const int Colors = 1024, Shades = 16, Dark = 6, Bright = 8, Rows = 32, Steps = 24;
        private static readonly Dictionary<int, int> colorIndex = new Dictionary<int, int>();
        private static readonly Dictionary<string, int> ramps = new Dictionary<string, int>();
        private static int used;
        private static readonly Dictionary<string, AudioClip[]> sounds = new Dictionary<string, AudioClip[]>();
        private static Texture2D palette, dot, rounded;
        private static Color32[] pixels;
        private static Material solid, lines, glow, soft, sprite;
        private static Sprite roundedSprite;
        private static Mesh quad;
        private static bool paletteChanged;

        public static Color32 Rgb(int r, int g, int b) => new Color32((byte)r, (byte)g, (byte)b, 255);

        // Models can be made on another thread, so only the lists are touched here. Flush does the rest.
        private static float Column(Color32 color)
        {
            if (pixels == null)
                _ = Solid;
            int key = color.r << 16 | color.g << 8 | color.b;
            lock (colorIndex)
            {
                if (!colorIndex.TryGetValue(key, out int column))
                {
                    column = used++ % Colors;
                    colorIndex[key] = column;
                    Fill(column, color);
                }
                return (column + 0.5f) / Colors;
            }
        }

        private static void Fill(int column, Color color)
        {
            for (int row = 0; row < Rows; row++)
            {
                float strength = row >= Dark + Shades + Bright ? 0.2f : row < Dark ? Mathf.Lerp(0.14f, 0.42f, row / (float)Dark) : Mathf.Lerp(0.42f, 1f, Mathf.Min(1f, (row - Dark) / (Shades - 1f)));
                Color paint = color * new Color(strength, strength, Mathf.Min(1f, strength * 1.06f), 1f);
                if (row >= Dark + Shades && row < Dark + Shades + Bright)
                    paint = Color.Lerp(paint, Color.white, (row - Dark - Shades + 1f) / Bright * 0.92f);
                pixels[row * Colors + column] = paint;
            }
            paletteChanged = true;
        }

        /// <summary>Columns next to each other that go from one color to the next. Returns the first.</summary>
        public static int Ramp(Color32[] colors)
        {
            if (pixels == null)
                _ = Solid;
            string key = string.Join("-", colors.Select(color => color.r << 16 | color.g << 8 | color.b));
            lock (colorIndex)
            {
                if (ramps.TryGetValue(key, out int first))
                    return first;
                if (used % Colors + Steps > Colors)
                    used += Colors - used % Colors;
                first = ramps[key] = used % Colors;
                used += Steps;
                for (int i = 0; i < Steps; i++)
                {
                    float at = i / (Steps - 1f) * (colors.Length - 1);
                    int color = Mathf.Min((int)at, colors.Length - 2);
                    Fill(first + i, Color.Lerp(colors[color], colors[color + 1], at - color));
                }
                return first;
            }
        }

        private static float Place(Color32 color, int ramp) => color.a == 255 ? Column(color) : (ramp + 0.5f + color.a / 254f * (Steps - 1)) / Colors;

        public static Vector2 Shade(Color32 color, float light) => new Vector2(Column(color), (Dark + Mathf.RoundToInt(Mathf.Clamp01(light) * (Shades - 1)) + 0.5f) / Rows);

        /// <summary>Like Shade but without steps. Below 0 is deep shadow and above 1 it goes to white.</summary>
        public static Vector2 Tone(Color32 color, int ramp, float light) => new Vector2(Place(color, ramp), Row(light));

        public static float Row(float light) => (Dark + Mathf.Clamp(light * (Shades - 1), -Dark, Shades - 1f + Bright) + 0.5f) / Rows;

        public static Vector2 Ink(Color32 color, int ramp) => new Vector2(Place(color, ramp), (Rows - 0.5f) / Rows);

        public static Material Solid
        {
            get
            {
                if (solid == null)
                {
                    colorIndex.Clear();
                    ramps.Clear();
                    used = 0;
                    palette = new Texture2D(Colors, Rows, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                    pixels = new Color32[Colors * Rows];
                    solid = new Material(ToyPlayer.UnlitShader) { color = Color.white, mainTexture = palette };
                    solid.SetFloat("_Cull", 0f);
                }
                return solid;
            }
        }

        /// <summary>For the dark line around round shapes.</summary>
        public static Material Line
        {
            get
            {
                if (lines == null)
                {
                    lines = new Material(Solid);
                    lines.SetFloat("_Cull", 1f);
                }
                return lines;
            }
        }

        /// <summary>For a mesh with a dark line around it, on a renderer of your own.</summary>
        public static Material[] Lined => new[] { Solid, Line };

        public static void Flush()
        {
            if (!paletteChanged || palette == null)
                return;
            paletteChanged = false;
            palette.SetPixels32(pixels);
            palette.Apply(false);
        }

        /// <summary>A white dot that fades out.</summary>
        public static Texture2D Dot
        {
            get
            {
                if (dot != null)
                    return dot;
                dot = new Texture2D(64, 64, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
                Color32[] pixels = new Color32[64 * 64];
                for (int i = 0; i < pixels.Length; i++)
                {
                    float x = (i % 64 - 31.5f) / 31.5f, y = (i / 64 - 31.5f) / 31.5f;
                    float fade = Mathf.Clamp01(1f - Mathf.Sqrt(x * x + y * y));
                    pixels[i] = new Color32(255, 255, 255, (byte)(fade * fade * (3f - 2f * fade) * 255f));
                }
                dot.SetPixels32(pixels);
                dot.Apply(true, true);
                return dot;
            }
        }

        public static Sprite Rounded
        {
            get
            {
                if (roundedSprite != null)
                    return roundedSprite;
                const int size = 256;
                rounded = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
                Color32[] pixels = new Color32[size * size];
                for (int i = 0; i < pixels.Length; i++)
                {
                    float x = Mathf.Max(0f, Mathf.Abs(i % size - 127.5f) - 39.5f), y = Mathf.Max(0f, Mathf.Abs(i / size - 127.5f) - 39.5f);
                    pixels[i] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(88f - Mathf.Sqrt(x * x + y * y)) * 255f));
                }
                rounded.SetPixels32(pixels);
                rounded.Apply(true, true);
                return roundedSprite = Sprite.Create(rounded, new Rect(0f, 0f, size, size), Vector2.one * 0.5f, 100f, 0, SpriteMeshType.FullRect, Vector4.one * 88f);
            }
        }

        public static Material Blended(Texture texture, bool additive)
        {
            Material material = new Material(ToyPlayer.UnlitShader) { color = Color.white, mainTexture = texture };
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", additive ? 2f : 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_Cull", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
            return material;
        }

        public static Material Glow => glow != null ? glow : glow = Blended(Dot, true);
        public static Material Soft => soft != null ? soft : soft = Blended(Dot, false);

        /// <summary>Keeps vertex colors, for particles and trails.</summary>
        public static Material Painted => sprite != null ? sprite : sprite = new Material(ToyPlayer.SpriteShader) { mainTexture = Dot };

        public static Mesh QuadMesh
        {
            get
            {
                if (quad != null)
                    return quad;
                quad = new Mesh { name = "iiMenu_ToyQuad" };
                quad.SetVertices(new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(0.5f, 0.5f), new Vector3(-0.5f, 0.5f) });
                quad.SetUVs(0, new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up });
                quad.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
                quad.RecalculateNormals();
                quad.RecalculateBounds();
                return quad;
            }
        }

        public static MeshRenderer Quad(string name, Transform parent, Material material)
        {
            GameObject made = new GameObject(name);
            made.transform.SetParent(parent, false);
            made.AddComponent<MeshFilter>().sharedMesh = QuadMesh;
            MeshRenderer renderer = made.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        public static void Free()
        {
            foreach (AudioClip[] clips in sounds.Values)
                foreach (AudioClip clip in clips)
                    Object.Destroy(clip);
            sounds.Clear();
            colorIndex.Clear();
            foreach (Object asset in new Object[] { roundedSprite, solid, lines, glow, soft, sprite, palette, dot, rounded, quad })
                if (asset != null)
                    Object.Destroy(asset);
            roundedSprite = null;
            solid = lines = glow = soft = sprite = null;
            palette = dot = rounded = null;
            pixels = null;
            quad = null;
            paletteChanged = false;
        }

        #region Sounds

        // How many recordings there are of a sound, when it is more than one
        private static readonly Dictionary<string, int> takes = new Dictionary<string, int>
        {
            ["pistol"] = 3, ["smg"] = 3, ["rifle"] = 3, ["shotgun"] = 3, ["explosion"] = 3, ["plasma"] = 2, ["tesla"] = 3, ["swing"] = 4, ["slice"] = 3, ["thud"] = 3, ["clang"] = 3, ["click"] = 2,
            ["break"] = 2, ["glass"] = 3, ["bounce"] = 2, ["twang"] = 2, ["scribble"] = 2, ["water"] = 3, ["growl"] = 3, ["roar"] = 2, ["screech"] = 2, ["stone"] = 2, ["step"] = 3, ["pat"] = 3, ["corehello"] = 3, ["corenag"] = 7, ["coreland"] = 2, ["coretagged"] = 2, ["coretag"] = 4, ["corechased"] = 8, ["corethrown"] = 3, ["corespace"] = 19, ["corebabble"] = 30
        };

        /// <summary>Loads sounds ahead of time, so the first one is not silent.</summary>
        public static void Warm(params string[] names)
        {
            foreach (string name in names)
                Load(name);
        }

        public static void ReloadSounds()
        {
            string[] names = sounds.Keys.ToArray();
            sounds.Clear();
            Warm(names);
        }

        private static AudioClip[] Load(string name)
        {
            if (sounds.TryGetValue(name, out AudioClip[] clips))
                return clips;

            clips = sounds[name] = new AudioClip[takes.TryGetValue(name, out int count) ? count : 1];
            for (int i = 0; i < clips.Length; i++)
            {
                int take = i;
                string file = $"Audio/Mods/Toys/{name}{(i == 0 ? "" : (i + 1).ToString())}.ogg";
                Libraries.Core.Assets.LoadServerSound(file, clip => clips[take] = clip);
            }
            return clips;
        }

        /// <summary>One of the recordings of a sound, or null while none is loaded.</summary>
        public static AudioClip Sound(string name)
        {
            AudioClip[] clips = Load(name);
            int first = Random.Range(0, clips.Length);
            for (int i = 0; i < clips.Length; i++)
            {
                AudioClip clip = clips[(first + i) % clips.Length];
                if (clip != null)
                    return clip;
            }
            return null;
        }

        /// <summary>Gives a speaker a sound that loops, as soon as it is loaded.</summary>
        public static void Loop(AudioSource source, string name, bool play = true)
        {
            source.loop = true;
            Coroutines.instance.StartCoroutine(Wait());

            IEnumerator Wait()
            {
                AudioClip clip = Sound(name);
                while (clip == null)
                {
                    yield return null;
                    if (source == null)
                        yield break;
                    clip = Sound(name);
                }
                source.clip = clip;
                if (!play)
                    yield break;
                source.time = Random.Range(0f, clip.length * 0.9f);
                source.Play();
            }
        }

        #endregion
    }
}
