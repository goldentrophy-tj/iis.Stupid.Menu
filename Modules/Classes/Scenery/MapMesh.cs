/*
 * ii's Stupid Menu  Modules/Classes/Scenery/MapMesh.cs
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

using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace iiMenu.Modules.Classes.Scenery
{
    /// <summary>The corners and triangles of a mesh the game keeps only on the graphics card.</summary>
    public sealed class MapMesh
    {
        public byte[][] data;
        public byte[] indices;
        public int count, placeStream, placeStride, placeOffset;
        public SubMeshDescriptor[] subs;
        public VertexAttributeDescriptor[] layout;
        public bool small;
        private int uvStream, uvStride, uvOffset, wide;
        private bool layered;

        /// <summary>False when the mesh is stored in a way no map uses. Done gets null when the graphics card could not give it.</summary>
        public static bool Read(Mesh mesh, Action<MapMesh> done)
        {
            VertexAttributeFormat uvFormat = mesh.GetVertexAttributeFormat(VertexAttribute.TexCoord0);
            int streams = mesh.vertexBufferCount;
            MapMesh read = new MapMesh
            {
                count = mesh.vertexCount, placeStream = mesh.GetVertexAttributeStream(VertexAttribute.Position), uvStream = mesh.GetVertexAttributeStream(VertexAttribute.TexCoord0),
                small = mesh.indexFormat == IndexFormat.UInt16, layered = mesh.GetVertexAttributeDimension(VertexAttribute.TexCoord0) >= 3, wide = uvFormat == VertexAttributeFormat.Float16 ? 2 : 4,
                data = new byte[streams][], subs = new SubMeshDescriptor[mesh.subMeshCount]
            };
            if (read.count == 0 || read.placeStream < 0 || read.uvStream < 0 || uvFormat != VertexAttributeFormat.Float16 && uvFormat != VertexAttributeFormat.Float32 || mesh.GetVertexAttributeFormat(VertexAttribute.Position) != VertexAttributeFormat.Float32)
                return false;
            for (int i = 0; i < read.subs.Length; i++)
                read.subs[i] = mesh.GetSubMesh(i);
            read.layout = mesh.GetVertexAttributes();
            (read.placeStride, read.placeOffset) = (mesh.GetVertexBufferStride(read.placeStream), mesh.GetVertexAttributeOffset(VertexAttribute.Position));
            (read.uvStride, read.uvOffset) = (mesh.GetVertexBufferStride(read.uvStream), mesh.GetVertexAttributeOffset(VertexAttribute.TexCoord0));
            int left = streams + 1;
            bool failed = false;

            void Ask(GraphicsBuffer buffer, Action<byte[]> keep)
            {
                if (buffer == null)
                {
                    failed = true;
                    if (--left == 0)
                        done(null);
                    return;
                }
                AsyncGPUReadback.Request(buffer, request =>
                {
                    buffer.Dispose();
                    failed |= request.hasError;
                    if (!request.hasError)
                        keep(request.GetData<byte>().ToArray());
                    if (--left == 0)
                        done(failed ? null : read);
                });
            }

            for (int i = 0; i < streams; i++)
            {
                int stream = i;
                Ask(mesh.GetVertexBuffer(stream), bytes => read.data[stream] = bytes);
            }
            Ask(mesh.GetIndexBuffer(), bytes => read.indices = bytes);
            return true;
        }

        /// <summary>A mesh of its own with only some of the submeshes.</summary>
        public MapMesh Part(int first, int many)
        {
            MapMesh part = (MapMesh)MemberwiseClone();
            part.subs = new SubMeshDescriptor[Math.Min(many, subs.Length - first)];
            int[][] triangles = new int[part.subs.Length][];
            int low = int.MaxValue, high = -1, all = 0;
            for (int i = 0; i < triangles.Length; i++)
            {
                triangles[i] = Triangles(first + i);
                foreach (int corner in triangles[i])
                    (low, high) = (Math.Min(low, corner), Math.Max(high, corner));
                part.subs[i] = new SubMeshDescriptor(all, triangles[i].Length);
                all += triangles[i].Length;
            }
            part.count = high < 0 ? 0 : high - low + 1;
            part.small = false;
            part.indices = new byte[all * 4];
            for (int i = 0; i < triangles.Length; i++)
            {
                int[] order = Array.ConvertAll(triangles[i], corner => corner - low);
                Buffer.BlockCopy(order, 0, part.indices, part.subs[i].indexStart * 4, order.Length * 4);
            }
            part.data = new byte[data.Length][];
            for (int i = 0; i < data.Length; i++)
            {
                int stride = data[i].Length / count;
                part.data[i] = new byte[part.count * stride];
                if (part.count > 0)
                    Buffer.BlockCopy(data[i], low * stride, part.data[i], 0, part.data[i].Length);
            }
            return part;
        }

        public Vector3 Place(int corner)
        {
            int at = corner * placeStride + placeOffset;
            byte[] from = data[placeStream];
            return new Vector3(BitConverter.ToSingle(from, at), BitConverter.ToSingle(from, at + 4), BitConverter.ToSingle(from, at + 8));
        }

        private float Uv(int corner, int part)
        {
            int at = corner * uvStride + uvOffset + part * wide;
            return wide == 2 ? Mathf.HalfToFloat(BitConverter.ToUInt16(data[uvStream], at)) : BitConverter.ToSingle(data[uvStream], at);
        }

        public Vector2 Spot(int corner) => new Vector2(Uv(corner, 0), Uv(corner, 1));

        /// <summary>The number of the texture, for merged meshes.</summary>
        public int Layer(int corner) => layered ? Mathf.RoundToInt(Uv(corner, 2)) : 0;

        public int[] Triangles(int sub)
        {
            if (subs[sub].topology != MeshTopology.Triangles)
                return Array.Empty<int>();
            int[] triangles = new int[subs[sub].indexCount];
            for (int i = 0; i < triangles.Length; i++)
            {
                int at = subs[sub].indexStart + i;
                triangles[i] = subs[sub].baseVertex + (small ? BitConverter.ToUInt16(indices, at * 2) : BitConverter.ToInt32(indices, at * 4));
            }
            return triangles;
        }
    }
}
