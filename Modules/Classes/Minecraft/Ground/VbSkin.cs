/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Ground/VbSkin.cs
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
using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

namespace iiMenu.Modules.Classes.Minecraft.Ground
{
    /// <summary>A mesh of the map that is drawn, with the dug cells cut out of a copy of it. The map's own mesh is never changed. Most of them can not be read, so their data comes back from the graphics card.</summary>
    internal sealed class VbSkin
    {
        private const int Spare = 6000;
        private const MeshUpdateFlags Quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers | MeshUpdateFlags.DontResetBoneBounds;

        public readonly Mesh source;
        private readonly List<MeshFilter> users;
        private readonly Matrix4x4 toWorld, toMesh;
        private readonly VertexAttributeDescriptor[] layout;
        private readonly SubMeshDescriptor[] parts;
        private readonly Bounds bounds;
        private readonly int count;
        private readonly bool wide;
        private readonly NativeArray<byte>[] streams = new NativeArray<byte>[4];
        private readonly byte[][] more = new byte[4][];
        private readonly int[] strides = new int[4];
        private NativeArray<byte> rawIndex;
        private int streamCount, waiting;
        private Mesh copy;
        private int filled;

        // Made on the other thread
        private int[] index;
        private Vector3[] world;
        private Dictionary<Vector3Int, List<int>> grid;
        private readonly Dictionary<int, int[]> hurt = new Dictionary<int, int[]>();
        private ushort[] indexShort;
        private uint[] indexLong;
        private int used, upTo, room, indexUsed;
        private readonly SubMeshDescriptor[] partsNow;
        private bool changed;

        public bool Failed { get; private set; }
        public bool Read => waiting == 0;
        public bool Ready => Failed || grid != null;
        /// <summary>It was cut before, so it has every dug cell already.</summary>
        public bool Cuts { get; private set; }

        public VbSkin(Mesh mesh, Matrix4x4 matrix, List<MeshFilter> users)
        {
            this.users = users;
            source = mesh;
            toWorld = matrix;
            toMesh = matrix.inverse;
            count = mesh.vertexCount;
            layout = mesh.GetVertexAttributes();
            bounds = mesh.bounds;
            parts = new SubMeshDescriptor[mesh.subMeshCount];
            for (int i = 0; i < parts.Length; i++)
                parts[i] = mesh.GetSubMesh(i);
            partsNow = (SubMeshDescriptor[])parts.Clone();
            wide = mesh.indexFormat == IndexFormat.UInt32;
            streamCount = mesh.vertexBufferCount;
            room = count + Spare;
            for (int i = 0; i < streamCount; i++)
            {
                strides[i] = mesh.GetVertexBufferStride(i);
                streams[i] = new NativeArray<byte>(count * strides[i], Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
                int stream = i;
                Fetch(mesh.GetVertexBuffer(i), streams[i]);
            }
            int indices = 0;
            foreach (SubMeshDescriptor part in parts)
                indices = Mathf.Max(indices, part.indexStart + part.indexCount);
            rawIndex = new NativeArray<byte>(Mathf.CeilToInt(indices * (wide ? 4 : 2) / 4f) * 4, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
            Fetch(mesh.GetIndexBuffer(), rawIndex);
        }

        private void Fetch(GraphicsBuffer buffer, NativeArray<byte> to)
        {
            waiting++;
            int size = Mathf.Min(to.Length, buffer.count * buffer.stride);
            AsyncGPUReadback.Request(buffer, size, 0, request =>
            {
                if (request.hasError || !to.IsCreated)
                    Failed = true;
                else
                    NativeArray<byte>.Copy(request.GetData<byte>(), to, size);
                waiting--;
                buffer.Dispose();
            });
        }

        /// <summary>Puts the map's own mesh back, but keeps what was read.</summary>
        public void Reset()
        {
            foreach (MeshFilter user in users)
                if (user != null && copy != null && user.sharedMesh == copy)
                    user.sharedMesh = source;
            if (copy != null)
                UnityEngine.Object.DestroyImmediate(copy);
            if (stale != null)
                UnityEngine.Object.DestroyImmediate(stale);
            copy = stale = null;
            hurt.Clear();
            Array.Clear(more, 0, more.Length);
            indexShort = null;
            indexLong = null;
            used = upTo = sent = filled = indexUsed = 0;
            room = count + Spare;
            Cuts = changed = false;
        }

        public void Free()
        {
            Reset();
            AsyncGPUReadback.WaitAllRequests();
            foreach (NativeArray<byte> stream in streams)
                if (stream.IsCreated)
                    stream.Dispose();
            if (rawIndex.IsCreated)
                rawIndex.Dispose();
        }

        #region Cutting, on the other thread
        public void Unpack()
        {
            if (Ready)
                return;
            index = new int[rawIndex.Length / (wide ? 4 : 2)];
            if (wide)
                NativeArray<int>.Copy(rawIndex.Reinterpret<int>(1), index);
            else
            {
                NativeArray<ushort> half = rawIndex.Reinterpret<ushort>(1);
                for (int i = 0; i < index.Length; i++)
                    index[i] = half[i];
            }
            rawIndex.Dispose();
            world = new Vector3[count];
            Find(VertexAttribute.Position, out int stream, out int offset, out _);
            for (int i = 0; i < count; i++)
                world[i] = toWorld.MultiplyPoint3x4(streams[stream].ReinterpretLoad<Vector3>(i * strides[stream] + offset));
            grid = new Dictionary<Vector3Int, List<int>>();
            for (int part = 0; part < parts.Length; part++)
            {
                if (parts[part].topology != MeshTopology.Triangles)
                    continue;
                for (int i = parts[part].indexStart, end = i + parts[part].indexCount; i + 2 < end; i += 3)
                {
                    Vector3 a = At(i), b = At(i + 1), c = At(i + 2);
                    Vector3Int low = Box(Vector3.Min(a, Vector3.Min(b, c)) - Vector3.one * 0.01f), high = Box(Vector3.Max(a, Vector3.Max(b, c)) + Vector3.one * 0.01f);
                    bool one = low == high;
                    for (int x = low.x; x <= high.x; x++)
                        for (int y = low.y; y <= high.y; y++)
                            for (int z = low.z; z <= high.z; z++)
                            {
                                Vector3 min = new Vector3(x, y, z) * 2f;
                                if (!one && !VbPit.Touches(a, b, c, min, min + Vector3.one * 2f))
                                    continue;
                                if (!grid.TryGetValue(new Vector3Int(x, y, z), out List<int> list))
                                    grid[new Vector3Int(x, y, z)] = list = new List<int>();
                                list.Add(i);
                            }
                }
            }
        }

        private static Vector3Int Box(Vector3 point) => Vector3Int.FloorToInt(point * 0.5f);
        private Vector3 At(int corner) => world[index[corner]];

        private bool Find(VertexAttribute attribute, out int stream, out int offset, out VertexAttributeDescriptor found)
        {
            Span<int> at = stackalloc int[4];
            at.Clear();
            foreach (VertexAttributeDescriptor part in layout)
            {
                if (part.attribute == attribute)
                {
                    stream = part.stream;
                    offset = at[part.stream];
                    found = part;
                    return true;
                }
                at[part.stream] += Size(part.format) * part.dimension;
            }
            stream = offset = 0;
            found = default;
            return false;
        }

        private static int Size(VertexAttributeFormat format) => format == VertexAttributeFormat.Float32 || format == VertexAttributeFormat.UInt32 || format == VertexAttributeFormat.SInt32 ? 4
            : format == VertexAttributeFormat.UNorm8 || format == VertexAttributeFormat.SNorm8 || format == VertexAttributeFormat.UInt8 || format == VertexAttributeFormat.SInt8 ? 1 : 2;

        /// <summary>Cuts these newly dug cells, or all of them the first time.</summary>
        public void Cut(ICollection<Vector3Int> cells, HashSet<Vector3Int> dug, VbCutter cutter)
        {
            if (Failed)
                return;
            if (!Cuts)
            {
                Cuts = true;
                Unpack();
                cells = dug;
                for (int i = 0; i < streamCount; i++)
                    more[i] = new byte[(room - count) * strides[i]];
            }
            HashSet<int> touched = new HashSet<int>();
            foreach (Vector3Int cell in cells)
            {
                Vector3 min = new Vector3(VbPit.Edge(cell.x, false), VbPit.Edge(cell.y, false), VbPit.Edge(cell.z, false)), max = new Vector3(VbPit.Edge(cell.x, true), VbPit.Edge(cell.y, true), VbPit.Edge(cell.z, true));
                Vector3Int low = Box(min), high = Box(max);
                for (int x = low.x; x <= high.x; x++)
                    for (int y = low.y; y <= high.y; y++)
                        for (int z = low.z; z <= high.z; z++)
                            if (grid.TryGetValue(new Vector3Int(x, y, z), out List<int> list))
                                foreach (int i in list)
                                    if (VbPit.Touches(At(i), At(i + 1), At(i + 2), min, max))
                                        touched.Add(i);
            }
            if (touched.Count == 0)
                return;
            if (!changed)
                upTo = used;
            changed = true;
            foreach (int i in touched)
                hurt[i] = Pieces(i, dug, cutter);
            Order();
        }

        /// <summary>Where this mesh runs through a flat box, as lines on it: u and v of one end, then of the other.</summary>
        public void Lines(int axis, float plane, Vector3 min, Vector3 max, List<Vector4> to)
        {
            if (grid == null)
                return;
            Vector3Int low = Box(min), high = Box(max);
            for (int x = low.x; x <= high.x; x++)
                for (int y = low.y; y <= high.y; y++)
                    for (int z = low.z; z <= high.z; z++)
                        if (grid.TryGetValue(new Vector3Int(x, y, z), out List<int> list))
                            foreach (int i in list)
                                if (VbPit.Touches(At(i), At(i + 1), At(i + 2), min, max) && VbPit.Cross(At(i), At(i + 1), At(i + 2), axis, plane, out Vector3 p, out Vector3 q))
                                    to.Add(new Vector4(p[(axis + 1) % 3], p[(axis + 2) % 3], q[(axis + 1) % 3], q[(axis + 2) % 3]));
        }

        /// <summary>Gives the lit triangles around a chunk to its glow.</summary>
        public void Shine(VbGlow glow, Bounds around, VbPaper[] papers, Vector4 place)
        {
            if (Failed || !Find(VertexAttribute.TexCoord1, out int stream, out int offset, out VertexAttributeDescriptor found))
                return;
            Unpack();
            HashSet<int> done = new HashSet<int>();
            Vector3 min = around.min, max = around.max;
            Vector3Int low = Box(min), high = Box(max);
            for (int x = low.x; x <= high.x; x++)
                for (int y = low.y; y <= high.y; y++)
                    for (int z = low.z; z <= high.z; z++)
                        if (grid.TryGetValue(new Vector3Int(x, y, z), out List<int> list))
                            foreach (int i in list)
                                if (done.Add(i) && PaperOf(i) is VbPaper paper && VbPit.Touches(At(i), At(i + 1), At(i + 2), min, max))
                                    glow.Add(At(i), At(i + 1), At(i + 2), Place(i), Place(i + 1), Place(i + 2), paper);

            VbPaper PaperOf(int i)
            {
                for (int part = 0; part < parts.Length; part++)
                    if (i >= parts[part].indexStart && i < parts[part].indexStart + parts[part].indexCount)
                        return papers[part];
                return null;
            }
            Vector2 Place(int corner)
            {
                int at = index[corner] * strides[stream] + offset;
                float much = found.format == VertexAttributeFormat.UNorm16 ? 1f / 65535f : found.format == VertexAttributeFormat.SNorm16 ? 1f / 32767f : 1f;
                return new Vector2(Load(stream, at, found.format) * much * place.x + place.z, Load(stream, at + Size(found.format), found.format) * much * place.y + place.w);
            }
        }

        private static readonly List<Vector3Int> near = new List<Vector3Int>();
        private static readonly List<Bounds> boxes = new List<Bounds>();

        /// <summary>The dug cells this triangle may run through, as boxes.</summary>
        internal static List<Bounds> Boxes(Vector3 a, Vector3 b, Vector3 c, HashSet<Vector3Int> dug)
        {
            near.Clear();
            Vector3 more = Vector3.one * VbCutter.More;
            Vector3Int low = VbWorld.CellAt(Vector3.Min(a, Vector3.Min(b, c)) - more), high = VbWorld.CellAt(Vector3.Max(a, Vector3.Max(b, c)) + more);
            Vector3Int size = high - low + Vector3Int.one;
            if ((long)size.x * size.y * size.z > dug.Count)
            {
                foreach (Vector3Int cell in dug)
                    if (cell.x >= low.x && cell.y >= low.y && cell.z >= low.z && cell.x <= high.x && cell.y <= high.y && cell.z <= high.z)
                        Add(cell);
            }
            else
                for (int x = low.x; x <= high.x; x++)
                    for (int y = low.y; y <= high.y; y++)
                        for (int z = low.z; z <= high.z; z++)
                            if (dug.Contains(new Vector3Int(x, y, z)))
                                Add(new Vector3Int(x, y, z));
            VbCutter.Boxes(near, boxes);
            return boxes;

            void Add(Vector3Int cell)
            {
                Vector3 min = (Vector3)cell * VbWorld.Cell - more;
                if (VbPit.Touches(a, b, c, min, min + Vector3.one * VbWorld.Cell + more * 2f))
                    near.Add(cell);
            }
        }

        /// <summary>The corners of what is left of a triangle. New ones are added at the end of the copy.</summary>
        private int[] Pieces(int i, HashSet<Vector3Int> dug, VbCutter cutter)
        {
            List<VbCutter.Corner> left = cutter.Cut(At(i), At(i + 1), At(i + 2), Boxes(At(i), At(i + 1), At(i + 2), dug));
            if (left == null)
                return new[] { index[i], index[i + 1], index[i + 2] };
            int[] made = new int[left.Count];
            for (int k = 0; k < made.Length; k++)
            {
                VbCutter.Corner corner = left[k];
                made[k] = -1;
                if (corner.a == 1f || corner.b == 1f || corner.a == 0f && corner.b == 0f)
                    made[k] = index[corner.a == 1f ? i : corner.b == 1f ? i + 1 : i + 2];
                for (int before = 0; before < k && made[k] < 0; before++)
                    if (left[before].at == corner.at)
                        made[k] = made[before];
                if (made[k] < 0)
                    made[k] = Mix(i, corner);
            }
            return made;
        }

        private int Mix(int i, VbCutter.Corner corner)
        {
            if (count + used >= room)
            {
                room += Mathf.Max(Spare, used);
                for (int k = 0; k < streamCount; k++)
                    Array.Resize(ref more[k], (room - count) * strides[k]);
            }
            int a = index[i], b = index[i + 1], c = index[i + 2];
            Vector3 part = new Vector3(corner.a, corner.b, 1f - corner.a - corner.b), place = toMesh.MultiplyPoint3x4(corner.at);
            Span<int> at = stackalloc int[4];
            at.Clear();
            foreach (VertexAttributeDescriptor element in layout)
            {
                int stream = element.stream, size = Size(element.format), stride = strides[stream], to = used * stride + at[stream];
                for (int k = 0; k < element.dimension; k++)
                {
                    int offset = at[stream] + k * size;
                    float value = element.attribute == VertexAttribute.Position && k < 3 ? place[k]
                        : Load(stream, a * stride + offset, element.format) * part.x + Load(stream, b * stride + offset, element.format) * part.y + Load(stream, c * stride + offset, element.format) * part.z;
                    Store(more[stream], to + k * size, element.format, value);
                }
                at[stream] += size * element.dimension;
            }
            return count + used++;
        }

        private float Load(int stream, int at, VertexAttributeFormat format)
        {
            NativeArray<byte> data = streams[stream];
            switch (format)
            {
                case VertexAttributeFormat.Float32:
                    return data.ReinterpretLoad<float>(at);
                case VertexAttributeFormat.Float16:
                    return math.f16tof32(data.ReinterpretLoad<ushort>(at));
                case VertexAttributeFormat.UNorm8:
                case VertexAttributeFormat.UInt8:
                    return data[at];
                case VertexAttributeFormat.SNorm8:
                case VertexAttributeFormat.SInt8:
                    return (sbyte)data[at];
                case VertexAttributeFormat.UNorm16:
                case VertexAttributeFormat.UInt16:
                    return data.ReinterpretLoad<ushort>(at);
                case VertexAttributeFormat.SNorm16:
                case VertexAttributeFormat.SInt16:
                    return data.ReinterpretLoad<short>(at);
                default:
                    return data.ReinterpretLoad<int>(at);
            }
        }

        private static void Store(byte[] data, int at, VertexAttributeFormat format, float value)
        {
            switch (format)
            {
                case VertexAttributeFormat.Float32:
                    BitConverter.TryWriteBytes(data.AsSpan(at), value);
                    break;
                case VertexAttributeFormat.Float16:
                    BitConverter.TryWriteBytes(data.AsSpan(at), (ushort)math.f32tof16(value));
                    break;
                case VertexAttributeFormat.UNorm8:
                case VertexAttributeFormat.UInt8:
                    data[at] = (byte)Mathf.RoundToInt(value);
                    break;
                case VertexAttributeFormat.SNorm8:
                case VertexAttributeFormat.SInt8:
                    data[at] = (byte)(sbyte)Mathf.RoundToInt(value);
                    break;
                case VertexAttributeFormat.UNorm16:
                case VertexAttributeFormat.UInt16:
                    BitConverter.TryWriteBytes(data.AsSpan(at), (ushort)Mathf.RoundToInt(value));
                    break;
                case VertexAttributeFormat.SNorm16:
                case VertexAttributeFormat.SInt16:
                    BitConverter.TryWriteBytes(data.AsSpan(at), (short)Mathf.RoundToInt(value));
                    break;
                default:
                    BitConverter.TryWriteBytes(data.AsSpan(at), Mathf.RoundToInt(value));
                    break;
            }
        }

        /// <summary>Writes the corners of every part again, with the pieces in the place of the triangles they are from.</summary>
        private void Order()
        {
            int most = index.Length;
            foreach (int[] pieces in hurt.Values)
                most += pieces.Length;
            bool big = Big;
            if (big && (indexLong == null || indexLong.Length < most))
                indexLong = new uint[most + 3000];
            if (!big && (indexShort == null || indexShort.Length < most))
                indexShort = new ushort[most + 3000];
            indexUsed = 0;
            List<int> places = new List<int>(hurt.Keys);
            places.Sort();
            for (int part = 0; part < parts.Length; part++)
            {
                int start = indexUsed, from = parts[part].indexStart, end = from + parts[part].indexCount, next = places.BinarySearch(from);
                if (next < 0)
                    next = ~next;
                for (; next < places.Count && places[next] < end; next++)
                {
                    Write(index, from, places[next]);
                    int[] pieces = hurt[places[next]];
                    Write(pieces, 0, pieces.Length);
                    from = places[next] + 3;
                }
                Write(index, from, end);
                partsNow[part] = new SubMeshDescriptor(start, indexUsed - start, parts[part].topology) { baseVertex = parts[part].baseVertex, firstVertex = 0, vertexCount = count + used, bounds = parts[part].bounds };
            }

            void Write(int[] from, int at, int to)
            {
                if (big)
                    for (; at < to; at++)
                        indexLong[indexUsed++] = (uint)from[at];
                else
                    for (; at < to; at++)
                        indexShort[indexUsed++] = (ushort)from[at];
            }
        }

        private bool Big => wide || room > 65535;
        #endregion

        /// <summary>Makes the copy with all corners of the map's mesh, which is the slow part. True when there was something to do.</summary>
        public bool Stage()
        {
            if (!changed || copy != null && filled == room)
                return false;
            stale = copy;
            copy = new Mesh { name = source.name, bounds = bounds };
            filled = room;
            copy.SetVertexBufferParams(room, layout);
            for (int i = 0; i < streamCount; i++)
                copy.SetVertexBufferData(streams[i], 0, 0, streams[i].Length, i, Quiet);
            upTo = sent = 0;
            return true;
        }

        /// <summary>Shows what was cut. Only the new corners and the order of the corners are sent again.</summary>
        public void Show()
        {
            if (!changed)
                return;
            Stage();
            changed = false;
            if (used > upTo)
                for (int i = 0; i < streamCount; i++)
                    Send(i);
            int length = Big ? indexLong.Length : indexShort.Length;
            if (sent != length)
            {
                sent = length;
                copy.SetIndexBufferParams(length, Big ? IndexFormat.UInt32 : IndexFormat.UInt16);
            }
            if (Big)
                copy.SetIndexBufferData(indexLong, 0, 0, indexUsed, Quiet);
            else
                copy.SetIndexBufferData(indexShort, 0, 0, indexUsed, Quiet);
            copy.SetSubMeshes(partsNow, Quiet);
            copy.bounds = bounds;
            foreach (MeshFilter user in users)
                if (user != null && user.sharedMesh != copy)
                    user.sharedMesh = copy;
            if (stale != null)
                UnityEngine.Object.DestroyImmediate(stale);
            stale = null;
        }

        private Mesh stale;
        private int sent;

        private void Send(int stream) => copy.SetVertexBufferData(more[stream], upTo * strides[stream], (count + upTo) * strides[stream], (used - upTo) * strides[stream], stream, Quiet);
    }

    /// <summary>A collider of the map with the dug cells cut out. The same collider stays, so everything that knows it keeps working. Only its mesh is another one. Boxes get a mesh collider next to them.</summary>
    internal sealed class VbSolid
    {
        public readonly Collider own;
        private readonly MeshCollider shaped;
        private readonly Mesh source;
        private readonly bool convex;
        private readonly Matrix4x4 toMesh;
        private GorillaSurfaceOverride added;
        private Mesh now, next;
        private Vector3[] points;
        private int[] order;
        private readonly Dictionary<int, Vector3[]> hurt = new Dictionary<int, Vector3[]>();
        private bool changed, first = true;

        public VbSolid(Collider collider)
        {
            own = collider;
            toMesh = collider.transform.worldToLocalMatrix;
            shaped = collider as MeshCollider;
            if (shaped == null)
                return;
            source = shaped.sharedMesh;
            convex = shaped.convex;
        }

        public MeshCollider Shaped { get; private set; }
        public int Baking { get; private set; }
        public MeshColliderCookingOptions Options { get; private set; }

        /// <summary>On the other thread. The corners are in the world, three for each triangle.</summary>
        public void Cut(ReadOnlySpan<Vector3> corners, ICollection<Vector3Int> cells, HashSet<Vector3Int> dug, VbCutter cutter)
        {
            changed = false;
            if (first)
                cells = dug;
            first = false;
            Vector3 low = Vector3.positiveInfinity, high = Vector3.negativeInfinity;
            List<(Vector3 min, Vector3 max)> holes = new List<(Vector3, Vector3)>();
            foreach (Vector3Int cell in cells)
            {
                Vector3 min = new Vector3(VbPit.Edge(cell.x, false), VbPit.Edge(cell.y, false), VbPit.Edge(cell.z, false)), max = new Vector3(VbPit.Edge(cell.x, true), VbPit.Edge(cell.y, true), VbPit.Edge(cell.z, true));
                holes.Add((min, max));
                low = Vector3.Min(low, min);
                high = Vector3.Max(high, max);
            }
            int more = 0;
            for (int i = 0; i < corners.Length; i += 3)
            {
                Vector3 a = corners[i], b = corners[i + 1], c = corners[i + 2];
                if (!VbPit.Touches(a, b, c, low, high))
                    continue;
                foreach ((Vector3 min, Vector3 max) in holes)
                    if (VbPit.Touches(a, b, c, min, max))
                    {
                        List<VbCutter.Corner> left = cutter.Cut(a, b, c, VbSkin.Boxes(a, b, c, dug));
                        if (left == null)
                            break;
                        Vector3[] pieces = new Vector3[left.Count];
                        for (int k = 0; k < pieces.Length; k++)
                            pieces[k] = left[k].at;
                        hurt[i] = pieces;
                        changed = true;
                        break;
                    }
            }
            if (!changed)
                return;
            foreach (Vector3[] pieces in hurt.Values)
                more += pieces.Length;
            Dictionary<Vector3, int> known = new Dictionary<Vector3, int>();
            List<Vector3> made = new List<Vector3>();
            order = new int[corners.Length - hurt.Count * 3 + more];
            int count = 0;
            for (int i = 0; i < corners.Length; i += 3)
                if (hurt.TryGetValue(i, out Vector3[] pieces))
                    foreach (Vector3 piece in pieces)
                        order[count++] = Corner(piece);
                else
                    for (int k = 0; k < 3; k++)
                        order[count++] = Corner(corners[i + k]);
            points = made.ToArray();

            int Corner(Vector3 at)
            {
                if (!known.TryGetValue(at, out int place))
                {
                    known[at] = place = made.Count;
                    made.Add(toMesh.MultiplyPoint3x4(at));
                }
                return place;
            }
        }

        /// <summary>Makes the mesh to bake. False when there is nothing new.</summary>
        public bool Prepare()
        {
            if (!changed || own == null)
                return false;
            if (next == null)
                next = new Mesh { name = source != null ? source.name : "iiMenu_VbBox" };
            next.Clear();
            next.indexFormat = points.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            next.SetVertices(points);
            next.SetTriangles(order, 0);
            Baking = next.GetInstanceID();
            Options = shaped != null ? shaped.cookingOptions : MeshColliderCookingOptions.CookForFasterSimulation | MeshColliderCookingOptions.EnableMeshCleaning | MeshColliderCookingOptions.WeldColocatedVertices | MeshColliderCookingOptions.UseFastMidphase;
            return true;
        }

        public void Show()
        {
            if (!changed || own == null)
                return;
            changed = false;
            if (Shaped == null)
            {
                Shaped = shaped;
                if (shaped == null)
                {
                    Shaped = own.gameObject.AddComponent<MeshCollider>();
                    Shaped.sharedMaterial = own.sharedMaterial;
                    Shaped.cookingOptions = Options;
                    own.enabled = false;
                }
                else if (convex)
                    shaped.convex = false;
                // Without one the game looks the triangle up in a list it keeps for the mesh forever, which does not fit anymore after the next cut
                if (own.GetComponent<GorillaSurfaceOverride>() == null)
                    added = own.gameObject.AddComponent<GorillaSurfaceOverride>();
            }
            Shaped.sharedMesh = order.Length == 0 ? null : next;
            (now, next) = (next, now);
        }

        public void Free()
        {
            if (own != null && Shaped != null)
            {
                if (shaped == null)
                {
                    UnityEngine.Object.DestroyImmediate(Shaped);
                    own.enabled = true;
                }
                else
                {
                    shaped.sharedMesh = source;
                    shaped.convex = convex;
                }
                if (added != null)
                    UnityEngine.Object.DestroyImmediate(added);
            }
            if (now != null)
                UnityEngine.Object.DestroyImmediate(now);
            if (next != null)
                UnityEngine.Object.DestroyImmediate(next);
        }
    }
}
