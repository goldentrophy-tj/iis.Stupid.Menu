/*
 * ii's Stupid Menu  Modules/Classes/Making/PhotoPrint.cs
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
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Making
{
    public enum PrintState : byte { Loose, Held, Falling, Pinned, Offered }

    /// <summary>A photo on paper. Without its picture it is a blank one.</summary>
    public sealed class PhotoPrint
    {
        public const float Smallest = 0.03f, Biggest = 12f;
        private const float Long = 0.125f, Edge = 0.008f, Foot = 0.028f;

        public ushort id;
        public ulong hash;
        public float aspect = 1f;
        public PrintState state;
        public MakePlace place;
        public byte[] file;
        public float size = 1f, since, sendAt;
        public Vector3 velocity;
        public bool settled, told;
        public Transform root;
        public readonly ToyGrab grab = new ToyGrab { smallest = Smallest, biggest = Biggest };

        // For the prints of others
        public Vector3 toPlace;
        public Quaternion toTurn;

        private Texture2D texture;
        private Material material;

        public static Vector2 Picture(float aspect) => aspect >= 1f ? new Vector2(Long, Long / aspect) : new Vector2(Long * aspect, Long);
        public static Vector2 Paper(float aspect) => Picture(aspect) + new Vector2(Edge * 2f, Edge + Foot);

        /// <summary>Tells pictures apart (FNV-1a).</summary>
        public static ulong Hash(byte[] file)
        {
            ulong hash = 14695981039346656037;
            foreach (byte one in file)
                hash = (hash ^ one) * 1099511628211;
            return hash;
        }

        public void Make()
        {
            if (root != null)
                return;
            Vector2 picture = Picture(aspect), paper = Paper(aspect);
            root = new ToyMesh().Box(Vector3.zero, new Vector3(paper.x, paper.y, 0.0014f), ToyKit.Rgb(246, 244, 238), glow: true).Make("iiMenu_Photo", ToyWorld.Root).transform;
            material = new Material(ToyPlayer.UnlitShader) { color = ToyKit.Rgb(58, 60, 66) };
            OwnedAssets.Track(root.gameObject, material);
            MeshRenderer renderer = ToyKit.Quad("Picture", root, material);
            renderer.transform.localPosition = new Vector3(0f, (Foot - Edge) * 0.5f, -0.0012f);
            renderer.transform.localScale = new Vector3(picture.x, picture.y, 1f);
            grab.half = new Vector3(paper.x * 0.5f, paper.y * 0.5f, 0.01f);
            Develop(file);
        }

        /// <summary>Puts the picture on the paper.</summary>
        public bool Develop(byte[] picture)
        {
            if (picture == null || root == null)
                return false;
            if (texture == null)
            {
                texture = new Texture2D(2, 2, TextureFormat.RGB24, true) { filterMode = FilterMode.Trilinear, anisoLevel = 4, wrapMode = TextureWrapMode.Clamp };
                OwnedAssets.Track(root.gameObject, texture);
            }
            if (!texture.LoadImage(picture, true))
                return false;
            file = picture;
            material.mainTexture = texture;
            material.color = Color.white;
            return true;
        }

        public void Unmake()
        {
            grab.Release();
            if (root != null)
                Object.Destroy(root.gameObject);
            root = null;
            texture = null;
            settled = false;
        }

        public bool Near(Vector3 position, float reach)
        {
            if (root == null)
                return false;
            Vector3 local = root.InverseTransformPoint(position), half = grab.half;
            Vector3 outside = new Vector3(Mathf.Max(0f, Mathf.Abs(local.x) - half.x), Mathf.Max(0f, Mathf.Abs(local.y) - half.y), Mathf.Max(0f, Mathf.Abs(local.z) - half.z));
            return outside.magnitude * root.localScale.x < reach;
        }

        /// <summary>Averages blocks of pixels (RGBA), until the longer side is no longer than most.</summary>
        public static byte[] Smaller(ReadOnlySpan<byte> pixels, int wide, int high, int most, out int newWide, out int newHigh)
        {
            int step = Mathf.Max(1, Mathf.CeilToInt(Mathf.Max(wide, high) / (float)most));
            newWide = Mathf.Max(1, wide / step);
            newHigh = Mathf.Max(1, high / step);
            byte[] small = new byte[newWide * newHigh * 4];
            for (int y = 0; y < newHigh; y++)
                for (int x = 0; x < newWide; x++)
                {
                    int r = 0, g = 0, b = 0;
                    for (int j = 0; j < step; j++)
                    {
                        int at = ((y * step + j) * wide + x * step) * 4;
                        for (int i = 0; i < step; i++, at += 4)
                        {
                            r += pixels[at];
                            g += pixels[at + 1];
                            b += pixels[at + 2];
                        }
                    }
                    int to = (y * newWide + x) * 4, count = step * step;
                    small[to] = (byte)(r / count);
                    small[to + 1] = (byte)(g / count);
                    small[to + 2] = (byte)(b / count);
                    small[to + 3] = 255;
                }
            return small;
        }
    }
}
