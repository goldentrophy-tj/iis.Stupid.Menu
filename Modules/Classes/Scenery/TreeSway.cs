/*
 * ii's Stupid Menu  Modules/Classes/Scenery/TreeSway.cs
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

using iiMenu.Modules.Classes.Disasters;
using iiMenu.Modules.Classes.Textures;
using iiMenu.Modules.Classes.Toys;
using GorillaLocomotion.Gameplay;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Logs = iiMenu.Core.Logs;

namespace iiMenu.Modules.Classes.Scenery
{
    /// <summary>
    /// Moves leaves, moss, vines and ropes in the wind. The corners are moved in a copy of the map's mesh on the graphics card, so every material
    /// keeps working on it, also the ones of Realistic Textures. Leaves are found by what their picture looks like and not by its name or number.
    /// </summary>
    public sealed class TreeSway : MonoBehaviour
    {
        public static readonly string[] WindNames = { "Calm", "Breeze", "Windy", "Storm" };
        private static readonly float[] winds = { 0.5f, 1f, 1.9f, 3.2f };
        public static int wind = 1;
        public static bool noRopes;

        private const string SliceKeyword = "_GT_BASE_MAP_ATLAS_SLICE_SOURCE__UV1_Z";
        private const float ScanGap = 30f, Farthest = 70f, RopeReach = 30f, Alike = 6f;
        private const int PrintSize = SceneryFiles.PrintSize, Kinds = 1 + PrintSize * 3, MostCorners = 1500000, PerFrame = 250;
        private static readonly int leavesId = Shader.PropertyToID("_Leaves"), verticesId = Shader.PropertyToID("_Vertices"), countId = Shader.PropertyToID("_Count"), toWorldId = Shader.PropertyToID("_ToWorld"),
            toLocalId = Shader.PropertyToID("_ToLocal"), windId = Shader.PropertyToID("_Wind"), clockId = Shader.PropertyToID("_Clock"), flagsId = Shader.PropertyToID("_RealFlags"), baseAtlasId = Shader.PropertyToID("_BaseMap_Atlas");

        private static TreeSway instance;
        private static bool wanted;

        private sealed class Atlas
        {
            public PlantKind[] kinds;
            public bool any;
        }

        // Something in a static batch loses its place in it for good when its mesh is changed, so that gets a copy next to it and is only hidden
        private sealed class Piece
        {
            public Mesh old, mesh;
            public MeshFilter filter;
            public MeshRenderer renderer, source;
            public (PlantKind kind, Atlas atlas)[] parts;
            public GraphicsBuffer vertices, leaves;
            public int count;
        }

        private readonly Dictionary<Texture, Atlas> atlases = new Dictionary<Texture, Atlas>();
        private readonly List<Piece> pieces = new List<Piece>();
        private readonly Dictionary<Mesh, List<Piece>> batches = new Dictionary<Mesh, List<Piece>>();
        private readonly HashSet<MeshRenderer> seen = new HashSet<MeshRenderer>();
        private readonly Queue<MeshRenderer> queue = new Queue<MeshRenderer>();
        private readonly List<MeshRenderer> later = new List<MeshRenderer>();
        private readonly List<Material> materials = new List<Material>();
        private float nextScan, gusts, flutter, strength = 1f;
        private int kernel, corners, reading;
        private Vector3 blowing = new Vector3(0.8f, 0f, 0.6f);

        public static void Enable()
        {
            wanted = true;
            SceneryFiles.Load("Swaying Trees", () =>
            {
                if (!wanted || instance != null)
                    return;
                instance = new GameObject("iiMenu_TreeSway").AddComponent<TreeSway>();
                DontDestroyOnLoad(instance.gameObject);
            });
        }

        public static void Disable()
        {
            wanted = false;
            if (instance != null)
                DestroyImmediate(instance.gameObject);
            instance = null;
        }

        private void Awake()
        {
            kernel = SceneryFiles.Shader.FindKernel("Sway");
            SceneManager.sceneLoaded += Loaded;
        }

        private void Loaded(Scene scene, LoadSceneMode mode) => nextScan = Mathf.Min(nextScan, Time.unscaledTime + 1f);

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= Loaded;
            foreach (Piece piece in pieces)
                Remove(piece);
            pieces.Clear();
            StopRopes();
        }

        private static void Remove(Piece piece)
        {
            if (piece.source != null)
                piece.source.forceRenderingOff = false;
            if (!ReferenceEquals(piece.source, null))
            {
                if (piece.renderer != null)
                    Destroy(piece.renderer.gameObject);
            }
            else if (piece.filter != null && piece.filter.sharedMesh == piece.mesh)
                piece.filter.sharedMesh = piece.old;
            piece.vertices?.Dispose();
            piece.leaves?.Dispose();
            if (piece.mesh != null)
                Destroy(piece.mesh);
        }

        private void Update()
        {
            if (Time.unscaledTime >= nextScan && queue.Count == 0 && reading == 0)
                Scan();
            for (int i = 0; i < PerFrame && queue.Count > 0; i++)
                Visit(queue.Dequeue());
            if (batches.Count > 0 && queue.Count == 0 && later.Count == 0)
            {
                foreach (KeyValuePair<Mesh, List<Piece>> batch in batches)
                    Copy(batch.Key, batch.Value);
                batches.Clear();
            }

            Blow(Time.deltaTime);
            Move();
            MoveRopes();
        }

        #region Finding leaves

        private void Scan()
        {
            nextScan = Time.unscaledTime + ScanGap;
            for (int i = pieces.Count - 1; i >= 0; i--)
            {
                Piece piece = pieces[i];
                if (piece.filter != null && (ReferenceEquals(piece.source, null) || piece.source != null))
                {
                    if (piece.source != null)
                        Dress(piece);
                    continue;
                }
                corners -= piece.mesh != null ? piece.mesh.vertexCount : 0;
                Remove(piece);
                pieces.RemoveAt(i);
            }
            seen.RemoveWhere(renderer => renderer == null);
            later.Clear();
            foreach (MeshRenderer renderer in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                if (!seen.Contains(renderer))
                    queue.Enqueue(renderer);
            FindRopes();
        }

        private void Visit(MeshRenderer renderer)
        {
            if (renderer == null || seen.Contains(renderer))
                return;
            renderer.GetSharedMaterials(materials);
            bool unknown = false, any = false;
            foreach (Material material in materials)
            {
                if (!Map(material, out Texture atlas, out _, out _))
                    continue;
                if (!atlases.TryGetValue(atlas, out Atlas known))
                    Learn(atlas);
                unknown |= known?.kinds == null;
                any |= known?.any == true;
            }
            if (unknown)
            {
                later.Add(renderer);
                return;
            }
            seen.Add(renderer);
            if (!any || !renderer.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null || renderer.GetComponentInParent<VRRig>() != null || renderer.GetComponentInParent<Rigidbody>() != null)
                return;
            Mesh mesh = filter.sharedMesh;
            bool batched = renderer.isPartOfStaticBatch;
            int first = batched ? renderer.subMeshStartIndex : 0;
            Piece piece = new Piece { old = mesh, filter = filter, renderer = renderer, source = batched ? renderer : null, parts = new (PlantKind, Atlas)[Mathf.Min(batched ? materials.Count : mesh.subMeshCount, mesh.subMeshCount - first)] };
            // Which kind every submesh is. A merged one has the number of its picture in the corners.
            bool leafy = false;
            for (int i = 0; i < materials.Count && i < piece.parts.Length; i++)
            {
                if (!Map(materials[i], out Texture atlas, out int slice, out bool merged))
                    continue;
                Atlas known = atlases[atlas];
                piece.parts[i] = merged ? (PlantKind.None, known.any ? known : null) : (slice >= 0 && slice < known.kinds.Length ? known.kinds[slice] : PlantKind.None, null);
                leafy |= piece.parts[i].kind != PlantKind.None || piece.parts[i].atlas != null;
            }
            if (!leafy || renderer.forceRenderingOff)
                return;
            if (!batched)
                Copy(mesh, new List<Piece> { piece });
            else if (batches.TryGetValue(mesh, out List<Piece> batch))
                batch.Add(piece);
            else
                batches[mesh] = new List<Piece> { piece };
        }

        private static bool Map(Material material, out Texture atlas, out int slice, out bool merged)
        {
            atlas = null;
            slice = 0;
            merged = false;
            if (material == null || !material.HasTexture(baseAtlasId) || !material.HasFloat("_BaseMap_AtlasSlice"))
                return false;
            (Texture picture, float number) = RealisticTextures.MapTexture(material);
            if (!(picture is Texture2DArray))
                return false;
            atlas = picture;
            slice = (int)number;
            merged = material.IsKeywordEnabled(SliceKeyword) || material.HasVector(flagsId) && material.GetVector(flagsId).y > 0.5f;
            return true;
        }

        private void Learn(Texture atlas)
        {
            Texture2DArray texture = (Texture2DArray)atlas;
            Atlas known = atlases[atlas] = new Atlas();
            SceneryFiles.Print(texture, prints =>
            {
                known.kinds = prints == null ? new PlantKind[texture.depth] : Recognize(prints, SceneryFiles.Plants);
                known.any = Array.Exists(known.kinds, kind => kind != PlantKind.None);
                if (this == null)
                    return;
                foreach (MeshRenderer renderer in later)
                    queue.Enqueue(renderer);
                later.Clear();
            });
        }

        internal static PlantKind[] Recognize(uint[] prints, byte[] plants)
        {
            PlantKind[] kinds = new PlantKind[prints.Length / PrintSize];
            for (int layer = 0; layer < kinds.Length; layer++)
            {
                float best = Alike;
                for (int plant = 0; plant + Kinds <= plants.Length; plant += Kinds)
                {
                    int sum = 0;
                    for (int i = 0; i < PrintSize; i++)
                    {
                        uint mine = prints[layer * PrintSize + i];
                        sum += Math.Abs((int)(mine & 255) - plants[plant + 1 + i * 3]) + Math.Abs((int)(mine >> 8 & 255) - plants[plant + 2 + i * 3]) + Math.Abs((int)(mine >> 16 & 255) - plants[plant + 3 + i * 3]);
                    }
                    if (sum / (PrintSize * 3f) >= best)
                        continue;
                    best = sum / (PrintSize * 3f);
                    kinds[layer] = (PlantKind)plants[plant];
                }
            }
            return kinds;
        }

        #endregion

        #region The copy that moves

        // Only the graphics card still has the corners of these meshes
        private void Copy(Mesh mesh, List<Piece> wanted)
        {
            if (mesh == null || corners + (wanted[0].source != null ? 0 : mesh.vertexCount) > MostCorners)
                return;
            List<(Piece piece, int first, Matrix4x4 turn)> parts = new List<(Piece, int, Matrix4x4)>();
            foreach (Piece piece in wanted)
                if (piece.renderer != null)
                    parts.Add((piece, piece.source != null ? piece.source.subMeshStartIndex : 0, piece.source != null ? Matrix4x4.identity : piece.renderer.localToWorldMatrix));
            bool batched = wanted[0].source != null;
            string title = mesh.name;
            if (!MapMesh.Read(mesh, read =>
            {
                if (read == null || this == null)
                {
                    reading--;
                    if (read == null)
                        Logs.LogError($"Swaying Trees could not read {title}.");
                    return;
                }
                Task.Run(() => parts.ConvertAll(part =>
                {
                    MapMesh own = batched ? read.Part(part.first, part.piece.parts.Length) : read;
                    return (part.piece, own, leaves: FindLeaves(own, part.piece.parts, part.turn));
                })).ContinueWith(task =>
                {
                    reading--;
                    if (task.IsFaulted)
                        Logs.LogError($"Swaying Trees could not read {title}: {task.Exception?.GetBaseException()}");
                    if (this == null || task.IsFaulted)
                        return;
                    foreach ((Piece piece, MapMesh own, Leaf[] leaves) in task.Result)
                        if (leaves.Length > 0 && piece.old != null && piece.renderer != null && corners + own.count <= MostCorners)
                            Build(piece, own, leaves);
                }, TaskScheduler.FromCurrentSynchronizationContext());
            }))
                return;
            reading++;
        }

        private static Leaf[] FindLeaves(MapMesh read, (PlantKind kind, Atlas atlas)[] parts, Matrix4x4 turn)
        {
            Vector3[] places = new Vector3[read.count];
            Vector2[] uvs = new Vector2[read.count];
            for (int i = 0; i < places.Length; i++)
                (places[i], uvs[i]) = (read.Place(i), read.Spot(i));
            int[][] triangles = new int[Mathf.Min(read.subs.Length, parts.Length)][];
            for (int i = 0; i < triangles.Length; i++)
                triangles[i] = parts[i].kind != PlantKind.None || parts[i].atlas != null ? read.Triangles(i) : Array.Empty<int>();
            PlantKind KindOf(int part, int corner)
            {
                Atlas atlas = parts[part].atlas;
                if (atlas == null)
                    return parts[part].kind;
                int layer = read.Layer(corner);
                return layer >= 0 && layer < atlas.kinds.Length ? atlas.kinds[layer] : PlantKind.None;
            }
            return LeafParts.Find(places, uvs, triangles, KindOf, turn, corner => (uint)(corner * read.placeStride + read.placeOffset));
        }

        private void Build(Piece piece, MapMesh read, Leaf[] leaves)
        {
            const MeshUpdateFlags quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;
            Mesh mesh = piece.mesh = new Mesh { name = piece.old.name, hideFlags = HideFlags.DontSave };
            int width = read.small ? 2 : 4, order = read.indices.Length / width;
            mesh.vertexBufferTarget |= GraphicsBuffer.Target.Raw;
            mesh.SetVertexBufferParams(read.count, read.layout);
            for (int i = 0; i < read.data.Length; i++)
                mesh.SetVertexBufferData(read.data[i], 0, 0, read.data[i].Length, i, quiet);
            mesh.SetIndexBufferParams(order, read.small ? IndexFormat.UInt16 : IndexFormat.UInt32);
            mesh.SetIndexBufferData(read.indices, 0, 0, order * width, quiet);
            mesh.subMeshCount = read.subs.Length;
            for (int i = 0; i < read.subs.Length; i++)
                mesh.SetSubMesh(i, read.subs[i], quiet);
            Bounds bounds = piece.source != null ? piece.source.bounds : piece.old.bounds;
            bounds.Expand(0.5f);
            mesh.bounds = bounds;
            mesh.UploadMeshData(true);

            piece.vertices = mesh.GetVertexBuffer(read.placeStream);
            piece.leaves = new GraphicsBuffer(GraphicsBuffer.Target.Structured, leaves.Length, 32);
            piece.leaves.SetData(leaves);
            piece.count = leaves.Length;
            corners += read.count;
            pieces.Add(piece);
            if (piece.source == null)
            {
                if (piece.filter.sharedMesh == piece.old)
                    piece.filter.sharedMesh = mesh;
                return;
            }
            GameObject copy = new GameObject(piece.source.name);
            copy.transform.SetParent(transform, false);
            piece.filter = copy.AddComponent<MeshFilter>();
            piece.filter.sharedMesh = mesh;
            piece.renderer = copy.AddComponent<MeshRenderer>();
            seen.Add(piece.renderer);
            Dress(piece);
            piece.source.forceRenderingOff = true;
        }

        private void Dress(Piece piece)
        {
            piece.source.GetSharedMaterials(materials);
            piece.renderer.SetSharedMaterials(materials);
            piece.renderer.lightmapIndex = piece.source.lightmapIndex;
            piece.renderer.lightmapScaleOffset = piece.source.lightmapScaleOffset;
            piece.renderer.shadowCastingMode = piece.source.shadowCastingMode;
            piece.renderer.receiveShadows = piece.source.receiveShadows;
            piece.renderer.lightProbeUsage = piece.source.lightProbeUsage;
            piece.renderer.reflectionProbeUsage = piece.source.reflectionProbeUsage;
        }

        // Other mods and the game can hide what was copied
        private static void Follow(Piece piece)
        {
            GameObject from = piece.source.gameObject, to = piece.renderer.gameObject;
            bool shown = piece.source.enabled && from.activeInHierarchy;
            if (piece.renderer.enabled != shown)
                piece.renderer.enabled = shown;
            if (to.layer != from.layer)
                to.layer = from.layer;
        }

        #endregion

        #region Wind

        private void Blow(float delta)
        {
            float target = winds[wind];
            Vector3 way = new Vector3(Mathf.Sin(Time.time * 0.013f), 0f, Mathf.Cos(Time.time * 0.013f));
            if (BetterDayNightManager.instance != null && BetterDayNightManager.instance.CurrentWeather() == BetterDayNightManager.WeatherType.Raining)
                target *= 1.6f;
            if (ToyPlayer.Ready && Disasters.Disasters.Active.Count > 0)
            {
                Vector3 air = Vector3.zero;
                foreach (Disaster disaster in Disasters.Disasters.Active)
                    air += disaster.Wind(ToyPlayer.Head);
                air.y = 0f;
                if (air.magnitude > 2f)
                {
                    target = Mathf.Max(target, Mathf.Min(target + air.magnitude * 0.12f, 5f));
                    way = air.normalized;
                }
            }
            strength = Mathf.Lerp(strength, target, 1f - Mathf.Exp(-delta));
            blowing = Vector3.Slerp(blowing, way, 1f - Mathf.Exp(-delta * 0.5f)).normalized;
            gusts = Mathf.Repeat(gusts + delta * (0.8f + 0.45f * strength), 10000f);
            flutter = Mathf.Repeat(flutter + delta * (2.2f + 1.8f * strength), 10000f);
        }

        private void Move()
        {
            if (pieces.Count == 0 || Camera.main == null)
                return;
            Vector3 eye = Camera.main.transform.position;
            ComputeShader shader = SceneryFiles.Shader;
            bool ready = false;
            foreach (Piece piece in pieces)
            {
                if (!ReferenceEquals(piece.source, null))
                {
                    if (piece.source == null)
                    {
                        // Its map was unloaded
                        nextScan = 0f;
                        if (piece.renderer != null)
                            piece.renderer.enabled = false;
                        continue;
                    }
                    Follow(piece);
                }
                if (piece.renderer == null || !piece.renderer.isVisible || piece.renderer.bounds.SqrDistance(eye) > Farthest * Farthest)
                    continue;
                if (!ready)
                {
                    ready = true;
                    shader.SetVector(windId, new Vector4(blowing.x, blowing.y, blowing.z, strength));
                    shader.SetVector(clockId, new Vector4(gusts, flutter, 0f, 0f));
                }
                shader.SetMatrix(toWorldId, piece.renderer.localToWorldMatrix);
                shader.SetMatrix(toLocalId, piece.renderer.worldToLocalMatrix);
                shader.SetInt(countId, piece.count);
                shader.SetBuffer(kernel, leavesId, piece.leaves);
                shader.SetBuffer(kernel, verticesId, piece.vertices);
                shader.Dispatch(kernel, (piece.count + 63) / 64, 1, 1);
            }
        }

        #endregion

        #region Ropes

        private sealed class Rope
        {
            public GorillaRopeSwing swing;
            public Transform[] meshes;
            public Vector3[] rests;
            public float amount;
        }

        private readonly Dictionary<GorillaRopeSwing, Rope> ropes = new Dictionary<GorillaRopeSwing, Rope>();
        private readonly List<GorillaRopeSwing> goneRopes = new List<GorillaRopeSwing>();

        private void FindRopes()
        {
            goneRopes.Clear();
            foreach (GorillaRopeSwing swing in ropes.Keys)
                if (swing == null)
                    goneRopes.Add(swing);
            foreach (GorillaRopeSwing swing in goneRopes)
                ropes.Remove(swing);
            foreach (GorillaRopeSwing swing in FindObjectsByType<GorillaRopeSwing>(FindObjectsSortMode.None))
            {
                if (ropes.ContainsKey(swing))
                    continue;
                Rope rope = new Rope { swing = swing, meshes = new Transform[swing.nodes.Length], rests = new Vector3[swing.nodes.Length] };
                for (int i = 0; i < swing.nodes.Length; i++)
                {
                    MeshRenderer mesh = swing.nodes[i] != null ? swing.nodes[i].GetComponentInChildren<MeshRenderer>(true) : null;
                    // Only what hangs below a node can move alone, the nodes themselves are what people hold
                    if (mesh == null || mesh.transform == swing.nodes[i] || mesh.isPartOfStaticBatch)
                        continue;
                    rope.meshes[i] = mesh.transform;
                    rope.rests[i] = mesh.transform.localPosition;
                }
                ropes[swing] = rope;
            }
        }

        // A rope somebody is on moves by itself. Only the picture of a resting one swings, its handles stay where everyone has them.
        private void MoveRopes()
        {
            if (ropes.Count == 0 || Camera.main == null)
                return;
            Vector3 eye = Camera.main.transform.position;
            foreach (Rope rope in ropes.Values)
            {
                if (rope.swing == null)
                    continue;
                Vector3 top = rope.swing.transform.position;
                bool still = !noRopes && rope.swing.isIdle && !rope.swing.hasPlayers && (new Vector2(top.x, top.z) - new Vector2(eye.x, eye.z)).sqrMagnitude < RopeReach * RopeReach;
                float amount = Mathf.MoveTowards(rope.amount, still ? 1f : 0f, Time.deltaTime * (still ? 0.5f : 5f));
                if (amount == 0f && rope.amount == 0f)
                    continue;
                rope.amount = amount;
                SwingRope(rope, top);
            }
        }

        private void SwingRope(Rope rope, Vector3 top)
        {
            float gust = Vector3.Dot(top, blowing) * 0.35f;
            float bend = 0.3f + 0.5f * Mathf.Sin(gusts - gust) + 0.2f * Mathf.Sin(gusts * 2.3f - gust);
            Vector3 push = (blowing * bend + Vector3.Cross(blowing, Vector3.up) * (0.35f * Mathf.Sin(gusts * 1.37f + gust))) * (Mathf.Min(strength, 3f) * 0.045f * rope.amount * rope.swing.transform.lossyScale.x);
            for (int i = 0; i < rope.meshes.Length; i++)
            {
                if (rope.meshes[i] == null)
                    continue;
                float down = (i + 1f) / rope.meshes.Length;
                rope.meshes[i].localPosition = rope.rests[i] + rope.meshes[i].parent.InverseTransformVector(push * (down * down));
            }
        }

        private void StopRopes()
        {
            foreach (Rope rope in ropes.Values)
                for (int i = 0; i < rope.meshes.Length; i++)
                    if (rope.meshes[i] != null)
                        rope.meshes[i].localPosition = rope.rests[i];
            ropes.Clear();
        }

        #endregion
    }
}
