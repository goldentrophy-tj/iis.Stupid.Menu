/*
 * ii's Stupid Menu  Modules/Classes/Making/PaintLayer.cs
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
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Making
{
    public struct PaintDot
    {
        public Vector3 at, normal;
        public float radius;
        public byte color, strength;
    }

    public sealed class PaintStencil
    {
        public Vector3 at;
        public Quaternion turn;
        public float size;
        public byte color, picture;
        /// <summary>Your own picture, which nobody else gets.</summary>
        public Texture2D own;
        internal GameObject made;

        public PaintStencil Copy() => new PaintStencil { at = at, turn = turn, size = size, color = color, picture = picture, own = own };
    }

    /// <summary>The paint of one person: one mesh for every dot, in which the oldest dots make room, and a few stencils.</summary>
    public sealed class PaintLayer
    {
        public const int MostDots = 2000, MostStencils = 40;
        public const float Smallest = 0.004f, Biggest = 1f, Lift = 0.004f;

        private static Texture2D speckle;
        private static Material paint, stock;

        private readonly Vector3[] vertices = new Vector3[MostDots * 4];
        private readonly Color32[] tints = new Color32[MostDots * 4];
        public readonly PaintDot[] dots = new PaintDot[MostDots];
        public readonly List<PaintStencil> stencils = new List<PaintStencil>();
        private GameObject made;
        private Mesh mesh;
        private bool dirty;

        /// <summary>How many dots there ever were. The place in the list goes around.</summary>
        public int Count { get; private set; }
        public bool Empty => Count == 0 && stencils.Count == 0;

        private static Material Painted(Texture texture) => new Material(ToyPlayer.SpriteShader) { mainTexture = texture, renderQueue = (int)RenderQueue.Transparent - 20 };

        /// <summary>A soft middle with loose drops around it. Made once.</summary>
        public static Color32[] Speckle(int size)
        {
            System.Random random = new System.Random(7);
            float[] amount = new float[size * size];
            float half = (size - 1) * 0.5f;
            for (int i = 0; i < amount.Length; i++)
            {
                float away = new Vector2(i % size - half, i / size - half).magnitude / half;
                amount[i] = 0.92f * Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.12f, 0.8f, away)) * (0.75f + 0.25f * (float)random.NextDouble());
            }
            for (int drop = 0; drop < 260; drop++)
            {
                float turn = (float)random.NextDouble() * Mathf.PI * 2f, away = Mathf.Pow((float)random.NextDouble(), 0.7f) * 0.9f * half, wide = Mathf.Lerp(0.5f, size / 56f, (float)random.NextDouble());
                Vector2 at = new Vector2(half + Mathf.Cos(turn) * away, half + Mathf.Sin(turn) * away);
                for (int y = Mathf.Max(0, (int)(at.y - wide - 1f)); y <= Mathf.Min(size - 1, at.y + wide + 1f); y++)
                    for (int x = Mathf.Max(0, (int)(at.x - wide - 1f)); x <= Mathf.Min(size - 1, at.x + wide + 1f); x++)
                        amount[y * size + x] = Mathf.Max(amount[y * size + x], 0.85f * Mathf.Clamp01(wide + 0.5f - (new Vector2(x, y) - at).magnitude));
            }
            Color32[] pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(amount[i]) * 255f));
            return pixels;
        }

        private static Material Paint
        {
            get
            {
                if (paint != null)
                    return paint;
                speckle = new Texture2D(128, 128, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
                speckle.SetPixels32(Speckle(128));
                speckle.Apply(true, true);
                return paint = Painted(speckle);
            }
        }

        public static void Free()
        {
            foreach (Object asset in new Object[] { speckle, paint, stock })
                if (asset != null)
                    Object.Destroy(asset);
            speckle = null;
            paint = stock = null;
        }

        public void Add(PaintDot dot)
        {
            int place = Count++ % MostDots;
            dots[place] = dot;
            // The same turn for everybody, so paint looks the same to all
            Quaternion turn = Quaternion.LookRotation(-dot.normal, Mathf.Abs(dot.normal.y) > 0.9f ? Vector3.forward : Vector3.up) * Quaternion.Euler(0f, 0f, place * 137.5f);
            Vector3 middle = dot.at + dot.normal * Lift, right = turn * Vector3.right * dot.radius, up = turn * Vector3.up * dot.radius;
            Color32 tint = Making.Colors[dot.color];
            tint.a = dot.strength;
            place *= 4;
            vertices[place] = middle - right - up;
            vertices[place + 1] = middle + right - up;
            vertices[place + 2] = middle + right + up;
            vertices[place + 3] = middle - right + up;
            for (int i = 0; i < 4; i++)
                tints[place + i] = tint;
            dirty = true;
        }

        public void Add(PaintStencil stencil)
        {
            if (stencils.Count >= MostStencils)
            {
                Unmake(stencils[0]);
                stencils.RemoveAt(0);
            }
            stencils.Add(stencil);
        }

        private static void Unmake(PaintStencil stencil)
        {
            if (stencil.made != null)
                Object.Destroy(stencil.made);
            stencil.made = null;
        }

        /// <summary>A grid that lies on whatever is under it, so a stencil bends around a branch.</summary>
        public static Mesh Cover(Vector3 at, Quaternion turn, float size, Rect area, Color32 color)
        {
            const int cells = 8;
            Vector3[] points = new Vector3[(cells + 1) * (cells + 1)];
            Vector2[] uvs = new Vector2[points.Length];
            Color32[] tints = new Color32[points.Length];
            int[] triangles = new int[cells * cells * 6];
            Vector3 normal = turn * Vector3.back;
            for (int i = 0; i < points.Length; i++)
            {
                Vector2 spot = new Vector2(i % (cells + 1), i / (cells + 1)) / cells;
                Vector3 flat = at + turn * new Vector3((spot.x - 0.5f) * size, (spot.y - 0.5f) * size, 0f);
                points[i] = (Physics.Raycast(flat + normal * (size * 0.35f), -normal, out RaycastHit hit, size * 0.7f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) ? hit.point : flat) + normal * (Lift * 1.3f);
                uvs[i] = new Vector2(area.x + spot.x * area.width, area.y + spot.y * area.height);
                tints[i] = color;
            }
            for (int i = 0; i < cells * cells; i++)
            {
                int a = i / cells * (cells + 1) + i % cells, t = i * 6;
                triangles[t] = a;
                triangles[t + 1] = triangles[t + 4] = a + cells + 1;
                triangles[t + 2] = triangles[t + 3] = a + 1;
                triangles[t + 5] = a + cells + 2;
            }
            return new Mesh { name = "iiMenu_Stencil", vertices = points, uv = uvs, colors32 = tints, triangles = triangles };
        }

        private static GameObject Renderer(string name, Mesh mesh, Material material)
        {
            GameObject made = new GameObject(name);
            made.transform.SetParent(ToyWorld.Root, false);
            made.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = made.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            OwnedAssets.Track(made, mesh);
            return made;
        }

        public static GameObject Make(PaintStencil stencil)
        {
            Texture2D picture = stencil.own != null ? stencil.own : Making.Stencils;
            if (picture == null)
                return null;
            Material material;
            if (stencil.own != null)
                material = Painted(picture);
            else
                material = stock != null ? stock : stock = Painted(picture);
            GameObject made = Renderer("iiMenu_Stencil", Cover(stencil.at, stencil.turn, stencil.size, stencil.own != null ? new Rect(0f, 0f, 1f, 1f) : Making.StencilArea(stencil.picture), Making.Colors[stencil.color]), material);
            if (stencil.own != null)
                OwnedAssets.Track(made, material);
            return made;
        }

        public void Draw()
        {
            // One at a time, each of them feels its way along the wall
            foreach (PaintStencil stencil in stencils)
                if (stencil.made == null)
                {
                    stencil.made = Make(stencil);
                    break;
                }
            if (!dirty)
                return;
            dirty = false;
            if (made == null)
            {
                mesh = new Mesh { name = "iiMenu_Paint" };
                mesh.MarkDynamic();
                Vector2[] uvs = new Vector2[MostDots * 4];
                int[] triangles = new int[MostDots * 6];
                for (int i = 0; i < MostDots; i++)
                {
                    int v = i * 4, t = i * 6;
                    (uvs[v], uvs[v + 1], uvs[v + 2], uvs[v + 3]) = (Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                    (triangles[t], triangles[t + 1], triangles[t + 2], triangles[t + 3], triangles[t + 4], triangles[t + 5]) = (v, v + 2, v + 1, v, v + 3, v + 2);
                }
                mesh.vertices = vertices;
                mesh.uv = uvs;
                mesh.triangles = triangles;
                made = Renderer("iiMenu_Paint", mesh, Paint);
            }
            // Places that were never used all sit on the first dot, so they do not make the bounds bigger
            if (Count < MostDots)
                for (int i = Count * 4; i < vertices.Length; i++)
                    vertices[i] = vertices[0];
            mesh.vertices = vertices;
            mesh.colors32 = tints;
            mesh.RecalculateBounds();
        }

        public void Clear()
        {
            foreach (PaintStencil stencil in stencils)
                Unmake(stencil);
            stencils.Clear();
            if (made != null)
                Object.Destroy(made);
            made = null;
            Count = 0;
            dirty = false;
        }
    }
}
