/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/VbMesh.cs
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
using iiMenu.Modules.Classes.Minecraft.Blocks;
using iiMenu.Modules.Classes.Minecraft.Ground;
using iiMenu.Modules.Classes.Toys;
using iiMenu.Core;
using iiMenu.Extensions;
using Photon.Pun;
using Photon.Realtime;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes.Minecraft
{
    /// <summary>Everything of Minecraft you can see and touch in the world: the blocks, their light, drops, cracks and items. It only listens to VbWorld and never changes it.</summary>
    public static class VbMesh
    {
        /// <summary>Milliseconds the blocks may take on the main thread in one frame.</summary>
        public static float Budget = 1.5f;
        private const int Solid = 0, Magma = 1, Water = 2, Glass = 3, Holes = 4;
        private const float See = 25f;

        /// <summary>What is shown of one chunk.</summary>
        private sealed class Shown
        {
            public GameObject body;
            public Mesh mesh;
            public MeshRenderer look;
            public ulong hash;
            public readonly MeshCollider[] solids = new MeshCollider[3];
            public readonly Mesh[] shapes = new Mesh[3];
            public readonly ulong[] shapeHashes = new ulong[3];
            public readonly ushort[] light = new ushort[VbChunk.Cells];
            public readonly List<Vector3Int> lamps = new List<Vector3Int>();
        }

        private sealed class Loose
        {
            public GameObject model;
            public Vector3 at;
            public float born, taken, nextTint;
            public int taker;
        }

        private sealed class Fuse
        {
            public VbLit lit;
            public GameObject model;
            public Vector3 from;
            public float since;
            public int left;
            public bool white;
        }

        private static readonly Dictionary<Vector3Int, Shown> shown = new Dictionary<Vector3Int, Shown>();
        private static readonly HashSet<Vector3Int> dirty = new HashSet<Vector3Int>(), lazy = new HashSet<Vector3Int>();
        private static readonly VbMesher[] meshers = new VbMesher[3];
        private static readonly Dictionary<int, Loose> drops = new Dictionary<int, Loose>();
        private static readonly List<Loose> flying = new List<Loose>();
        private static readonly Stack<GameObject> spare = new Stack<GameObject>();
        private static readonly List<Fuse> fuses = new List<Fuse>();
        private static readonly List<(GameObject model, ushort id, bool shiny)> undressed = new List<(GameObject, ushort, bool)>();
        private static readonly Dictionary<ushort, (Mesh mesh, int parts)> itemMeshes = new Dictionary<ushort, (Mesh, int)>();
        private static readonly List<(Vector3Int cell, ushort before, ushort now)> heard = new List<(Vector3Int, ushort, ushort)>();
        private static readonly Dictionary<Vector3Int, bool> mapSolid = new Dictionary<Vector3Int, bool>();
        private static readonly Material[] materials = new Material[VbMesher.Parts];
        private static readonly Material[][] materialSets = new Material[1 << VbMesher.Parts][];
        private static readonly Light[] lights = new Light[4];
        private static readonly Collider[] touched = new Collider[16];
        private static readonly RaycastHit[] hits = new RaycastHit[16];
        private static readonly Stopwatch clock = new Stopwatch();
        private static MaterialPropertyBlock block;
        private static VbMesher modeler;
        private static ParticleSystem bits;
        private static readonly List<Vector4> layers = new List<Vector4>();
        internal static Transform root;
        private static GameObject crack;
        private static (Vector3Int cell, ushort value, int stage) cracked;
        private static int changes;
        private static bool enabled;
        private static float nextDay, nextLights, nextMapForget;
        internal static Color day;

        private static readonly int baseColor = Shader.PropertyToID("_BaseColor"), baseMapPlace = Shader.PropertyToID("_BaseMap_ST");
        private static readonly string[] keywords = { "_GT_BASE_MAP_ATLAS_SLICE_SOURCE__UV1_Z", "_USE_TEXTURE", "_USE_TEX_ARRAY_ATLAS", "_USE_VERTEX_COLOR", "_UV_SOURCE__UV0" },
            holeKeywords = keywords.Concat(new[] { "_ALPHATEST_ON", "_USE_DAY_NIGHT_LIGHTMAP" }).ToArray();

        #region On and off
        public static void Enable()
        {
            if (enabled)
                return;
            enabled = true;
            VbTiles.Load();
            root = new GameObject("iiMenu_Minecraft").transform;
            Object.DontDestroyOnLoad(root.gameObject);
            VbSounds.Load(root);
            for (int i = 0; i < meshers.Length; i++)
                meshers[i] = new VbMesher();
            modeler = new VbMesher();
            block = new MaterialPropertyBlock();
            day = DayLight();
            for (int i = 0; i < lights.Length; i++)
            {
                lights[i] = new GameObject("Light").AddComponent<Light>();
                lights[i].transform.SetParent(root, false);
                lights[i].type = LightType.Point;
                lights[i].range = 5f;
                lights[i].intensity = 1.4f;
                lights[i].shadows = LightShadows.None;
                lights[i].enabled = false;
            }

            VbWorld.MapSolid = MapSolid;
            VbWorld.Changed += OnChanged;
            VbWorld.Cleared += OnCleared;
            VbWorld.DropAdded += OnDropAdded;
            VbWorld.DropGone += OnDropGone;
            VbWorld.Exploded += OnExploded;
            VbTnt.Changed += OnLit;
            SceneManager.sceneLoaded += OnSceneLoaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
            VbRealm.Built = at => dirty.Add(at);
            VbRealm.Freed = OnFreed;
            foreach (Vector3Int at in VbWorld.Chunks.Keys)
                dirty.Add(at);
            foreach (VbDrop drop in VbWorld.Drops.Values)
                OnDropAdded(drop);
        }

        public static void Disable()
        {
            if (!enabled)
                return;
            enabled = false;
            VbRealm.Free();
            VbRealm.Built = VbRealm.Freed = _ => { };
            VbWorld.MapSolid = _ => false;
            VbWorld.Changed -= OnChanged;
            VbWorld.Cleared -= OnCleared;
            VbWorld.DropAdded -= OnDropAdded;
            VbWorld.DropGone -= OnDropGone;
            VbWorld.Exploded -= OnExploded;
            VbTnt.Changed -= OnLit;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            OnCleared();
            Array.Clear(meshers, 0, meshers.Length);
            modeler = null;
            foreach (GameObject model in spare)
                Object.Destroy(model);
            spare.Clear();
            foreach ((Mesh mesh, int _) in itemMeshes.Values)
                Object.Destroy(mesh);
            itemMeshes.Clear();
            if (bent != null)
                Object.Destroy(bent);
            undressed.Clear();
            if (bits != null)
                Object.Destroy(bits.GetComponent<ParticleSystemRenderer>().sharedMaterial);
            bits = null;
            Object.Destroy(root.gameObject);
            root = null;
            foreach (Material material in materials)
                Object.Destroy(material);
            Array.Clear(materials, 0, materials.Length);
            Array.Clear(materialSets, 0, materialSets.Length);
            Array.Clear(shinySets, 0, shinySets.Length);
            Object.Destroy(glint);
            Object.Destroy(glintMap);
            glint = null;
            Object.Destroy(white);
            Object.Destroy(whiteMap);
            white = null;
            Array.Clear(lights, 0, lights.Length);
            mapSolid.Clear();
            VbSounds.Free();
            VbTiles.Free();
        }

        private static void OnCleared()
        {
            // A mesh can not go while another thread still works on its collider
            foreach (VbMesher mesher in meshers)
            {
                mesher.Wait();
                mesher.state = VbMesher.State.Free;
            }
            foreach (Shown chunk in shown.Values)
                Remove(chunk);
            shown.Clear();
            dirty.Clear();
            lazy.Clear();
            heard.Clear();
            foreach (Loose loose in drops.Values)
                Object.Destroy(loose.model);
            foreach (Loose loose in flying)
                Object.Destroy(loose.model);
            foreach (Fuse fuse in fuses)
                Object.Destroy(fuse.model);
            drops.Clear();
            flying.Clear();
            fuses.Clear();
            Crack(default, 0f);
        }

        /// <summary>A chunk of a realm is far away now.</summary>
        private static void OnFreed(Vector3Int at)
        {
            dirty.Remove(at);
            lazy.Remove(at);
            foreach (VbMesher mesher in meshers)
                if (mesher.state != VbMesher.State.Free && mesher.at == at)
                {
                    mesher.Wait();
                    mesher.state = VbMesher.State.Free;
                }
            if (shown.TryGetValue(at, out Shown chunk))
                Remove(chunk);
            shown.Remove(at);
        }

        /// <summary>You can stand there: everything around this place is drawn and solid.</summary>
        internal static bool There(Vector3 point)
        {
            Vector3Int from = VbWorld.ChunkOf(VbWorld.CellAt(point) - Vector3Int.one * 6), to = VbWorld.ChunkOf(VbWorld.CellAt(point) + Vector3Int.one * 6);
            for (int x = from.x; x <= to.x; x++)
                for (int y = from.y; y <= to.y; y++)
                    for (int z = from.z; z <= to.z; z++)
                    {
                        Vector3Int at = new Vector3Int(x, y, z);
                        if (VbRealm.Of(at * VbChunk.Size) != null && (!VbRealm.Ready(at) || dirty.Contains(at) && !shown.ContainsKey(at) || Array.Exists(meshers, mesher => mesher.state != VbMesher.State.Free && mesher.at == at && !(shown.TryGetValue(at, out Shown chunk) && Array.Exists(chunk.solids, solid => solid != null && solid.sharedMesh != null)))))
                            return false;
                    }
            return true;
        }

        private static void Remove(Shown chunk)
        {
            foreach (Mesh shape in chunk.shapes)
                Object.Destroy(shape);
            Object.Destroy(chunk.mesh);
            Object.Destroy(chunk.body);
        }

        private static void OnSceneLoaded(Scene _, LoadSceneMode __) => mapSolid.Clear();
        private static void OnSceneUnloaded(Scene _) => mapSolid.Clear();
        #endregion

        public static void Update()
        {
            if (!enabled || !VbTiles.Ready)
                return;
            foreach ((GameObject model, ushort id, bool shiny) in undressed)
                if (model != null)
                    Dress(model, id, shiny);
            undressed.Clear();
            if (glint != null)
                glint.SetVector(baseMapPlace, new Vector4(1f, 1f, Mathf.Repeat(Time.time * 0.12f, 1f), Mathf.Repeat(Time.time * -0.25f, 1f)));
            clock.Restart();
            Vector3 head = Head;

            if (Time.time >= nextDay)
            {
                nextDay = Time.time + 2f;
                Color now = DayLight();
                if (now != day)
                {
                    float before = day.a;
                    day = now;
                    foreach (Vector3Int at in shown.Keys)
                        if (at.x < VbRealm.Edge / VbChunk.Size || now.a != before)
                            lazy.Add(at);
                    VbGround.Relight();
                }
            }
            if (Time.time >= nextMapForget)
            {
                nextMapForget = Time.time + 20f;
                mapSolid.Clear();
            }
            if (materials[Water] != null)
            {
                materials[Water].SetVector(baseMapPlace, new Vector4(1f, 1f, Mathf.Repeat(Time.time * 0.03f, 1f), Mathf.Repeat(Time.time * 0.12f, 1f)));
                materials[Magma].SetVector(baseMapPlace, new Vector4(1f, 1f, 0f, Mathf.Repeat(Time.time * 0.03f, 1f)));
            }
            VbTiles.Flicker();

            Hear();
            MoveDrops(head);
            MoveFuses();
            if (Time.time >= nextLights)
            {
                nextLights = Time.time + 0.4f;
                PlaceLights(head);
            }

            foreach (VbMesher mesher in meshers)
            {
                if (mesher.state == VbMesher.State.Free || !mesher.Done || clock.Elapsed.TotalMilliseconds > Budget)
                    continue;
                if (mesher.state == VbMesher.State.Meshing)
                    Show(mesher);
                else
                    Touchable(mesher);
            }
            foreach (VbMesher mesher in meshers)
                if (mesher.state == VbMesher.State.Free && clock.Elapsed.TotalMilliseconds < Budget && Next(head, out Vector3Int at))
                    mesher.Start(at, day);
        }

        private static Vector3 Head => References.Tagger != null ? References.HeadCollider.transform.position : Vector3.zero;

        /// <summary>Still has chunks to build.</summary>
        public static bool Busy => dirty.Count + lazy.Count > 0 || Array.Exists(meshers, mesher => mesher != null && mesher.state != VbMesher.State.Free);

        /// <summary>Some chunks are not there at all yet. Machines change the others all the time.</summary>
        internal static bool Building => dirty.Any(at => !shown.ContainsKey(at)) || meshers.Any(mesher => mesher != null && mesher.state != VbMesher.State.Free && !shown.ContainsKey(mesher.at));

        #region Chunks
        private static void OnChanged(Vector3Int cell, ushort before, ushort now)
        {
            // A machine only changes what its blocks look like, over and over
            bool same = VbWorld.Block(before) == VbWorld.Block(now);
            if (!same && ++changes > 300)
                return;
            if (!VbWorld.Filling && heard.Count < 8 && (!same || VbWorld.Block(now) is byte id && (id == VbData.Door || id == VbData.Piston || id == VbData.StickyPiston)))
                heard.Add((cell, before, now));
            // Only when everything is built, or the light that is known may be an old one
            int reach = Busy ? 14 : 8, low = 0;
            for (int i = 0; i < 8; i++)
                dirty.Add(VbWorld.ChunkOf(cell + new Vector3Int((i & 1) * 2 - 1, (i & 2) - 1, (i >> 2) * 2 - 1)));
            VbBlock old = VbData.Blocks[VbWorld.Block(before)], made = VbData.Blocks[VbWorld.Block(now)];
            bool opaque = (old?.Opaque ?? false) != (made?.Opaque ?? false);
            int had = old?.Light(VbWorld.Meta(before)) ?? 0, has = made?.Light(VbWorld.Meta(now)) ?? 0;
            if (!opaque && had == has)
                return;
            // The light of the sky goes straight down to the next block and 7 cells to the sides, and that of lamps as far as it is bright
            while (opaque && low < 64 && VbWorld.BlockAt(cell + Vector3Int.down * (low + 1))?.Opaque != true)
                low++;
            reach = Math.Max(reach, Math.Max(had, has));
            for (int i = 0; i < 7 && reach < 14; i++)
            {
                Vector3Int near = i == 6 ? cell : cell + VbWorld.Sides[i];
                reach = Math.Max(reach, shown.TryGetValue(VbWorld.ChunkOf(near), out Shown there) ? there.light[VbChunk.Index(near)] >> 4 : 14);
            }
            reach = Math.Min(reach, 14);
            Vector3Int from = VbWorld.ChunkOf(cell - new Vector3Int(reach, low + reach, reach)), to = VbWorld.ChunkOf(cell + Vector3Int.one * reach);
            for (int x = from.x; x <= to.x; x++)
                for (int y = from.y; y <= to.y; y++)
                    for (int z = from.z; z <= to.z; z++)
                        if (shown.ContainsKey(new Vector3Int(x, y, z)))
                            lazy.Add(new Vector3Int(x, y, z));
        }

        private static bool Next(Vector3 head, out Vector3Int best)
        {
            best = default;
            HashSet<Vector3Int> from = dirty.Count > 0 ? dirty : lazy;
            float least = float.MaxValue;
            foreach (Vector3Int at in from)
            {
                float far = (((Vector3)at + Vector3.one * 0.5f) * (VbChunk.Size * VbWorld.Cell) - head).sqrMagnitude;
                if (far < least && !Working(at))
                {
                    least = far;
                    best = at;
                }
            }
            if (least == float.MaxValue)
                return false;
            dirty.Remove(best);
            lazy.Remove(best);
            return true;
        }

        private static bool Working(Vector3Int at)
        {
            foreach (VbMesher mesher in meshers)
                if (mesher.state != VbMesher.State.Free && mesher.at == at)
                    return true;
            return false;
        }

        private static void Show(VbMesher mesher)
        {
            mesher.state = VbMesher.State.Free;
            if (mesher.Failed(out Exception error))
            {
                Logs.LogError(error);
                return;
            }
            shown.TryGetValue(mesher.at, out Shown chunk);
            if (mesher.Empty)
            {
                if (chunk != null)
                    Remove(chunk);
                shown.Remove(mesher.at);
                return;
            }
            if (chunk == null)
            {
                chunk = new Shown { body = new GameObject("Chunk") { layer = Layer }, mesh = new Mesh { name = "iiMenu_Vb" } };
                chunk.body.transform.SetParent(root, false);
                chunk.body.transform.position = (Vector3)(mesher.at * VbChunk.Size) * VbWorld.Cell;
                chunk.body.AddComponent<MeshFilter>().sharedMesh = chunk.mesh;
                chunk.look = Renderer(chunk.body);
                shown[mesher.at] = chunk;
            }
            Array.Copy(mesher.lightOut, chunk.light, chunk.light.Length);
            chunk.lamps.Clear();
            chunk.lamps.AddRange(mesher.lamps);
            if (chunk.hash != mesher.hash)
            {
                chunk.hash = mesher.hash;
                chunk.look.sharedMaterials = Materials(mesher.Upload(chunk.mesh));
            }

            int bake = 0;
            for (int kind = 0; kind < 3; kind++)
            {
                if (chunk.shapeHashes[kind] == mesher.shapeHashes[kind])
                    continue;
                chunk.shapeHashes[kind] = mesher.shapeHashes[kind];
                if (mesher.shapes[kind].count == 0)
                {
                    Object.Destroy(chunk.solids[kind].gameObject);
                    Object.Destroy(chunk.shapes[kind]);
                    chunk.solids[kind] = null;
                    chunk.shapes[kind] = null;
                    continue;
                }
                if (chunk.solids[kind] == null)
                {
                    GameObject solid = new GameObject("Solid") { layer = Layer };
                    solid.transform.SetParent(chunk.body.transform, false);
                    chunk.solids[kind] = solid.AddComponent<MeshCollider>();
                    // Rows of the game's MaterialDatasSO: pitground, woodensupport, rockwall2
                    GorillaSurfaceOverride surface = solid.AddComponent<GorillaSurfaceOverride>();
                    surface.overrideIndex = kind == 0 ? 7 : kind == 1 ? 13 : 1;
                    // The game makes rockwall2 slippery
                    surface.slidePercentageOverride = 0.03f;
                    chunk.shapes[kind] = new Mesh { name = "iiMenu_VbSolid" };
                }
                mesher.shapes[kind].Upload(chunk.shapes[kind]);
                mesher.bakes[kind] = chunk.shapes[kind].GetInstanceID();
                bake |= 1 << kind;
            }
            if (bake != 0)
                mesher.Bake(bake);
        }

        private static void Touchable(VbMesher mesher)
        {
            mesher.state = VbMesher.State.Free;
            if (mesher.Failed(out Exception error))
                Logs.LogError(error);
            if (!shown.TryGetValue(mesher.at, out Shown chunk))
                return;
            for (int kind = 0; kind < 3; kind++)
                if ((mesher.baking & 1 << kind) != 0 && chunk.solids[kind] != null)
                {
                    chunk.solids[kind].sharedMesh = null;
                    chunk.solids[kind].sharedMesh = chunk.shapes[kind];
                }
        }

        internal static int Layer
        {
            get
            {
                if (References.Player == null)
                    return 0;
                int mask = ToyPlayer.MapMask;
                for (int i = 0; i < 32; i++)
                    if ((mask >> i & 1) != 0)
                        return i;
                return 0;
            }
        }

        internal static MeshRenderer Renderer(GameObject holder)
        {
            MeshRenderer renderer = holder.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return renderer;
        }

        /// <summary>The game's own map shader with its texture array. It has both eyes, fog and the grey zone, and every part below has to be one the game was built with.</summary>
        private static Material Paint(int kind)
        {
            if (materials[kind] != null)
                return materials[kind];
            bool clear = kind == Water || kind == Glass;
            Material material = new Material(GameObj.FindShader("GorillaTag/UberShader")) { name = "iiMenu_Vb", shaderKeywords = kind == Holes ? holeKeywords : keywords };
            material.SetTexture("_BaseMap_Atlas", VbTiles.Atlas);
            material.SetFloat("_SrcBlend", (float)(clear ? BlendMode.SrcAlpha : BlendMode.One));
            material.SetFloat("_DstBlend", (float)(clear ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
            material.SetFloat("_ZWrite", clear ? 0f : 1f);
            material.SetFloat("_Cull", (float)CullMode.Back);
            if (kind == Holes)
            {
                material.SetFloat("_AlphaClip", 1f);
                material.SetFloat("_Cutoff", 0.5f);
            }
            material.renderQueue = kind == Holes ? (int)RenderQueue.AlphaTest : (int)(clear ? RenderQueue.Transparent : RenderQueue.Geometry) + (kind == Glass ? 1 : 0);
            return materials[kind] = material;
        }

        internal static Material[] Materials(int parts)
        {
            if (materialSets[parts] != null)
                return materialSets[parts];
            for (int kind = 0; kind < VbMesher.Parts; kind++)
                Paint(kind);
            List<Material> set = new List<Material>();
            for (int kind = 0; kind < VbMesher.Parts; kind++)
                if ((parts & 1 << kind) != 0)
                    set.Add(materials[kind]);
            return materialSets[parts] = set.ToArray();
        }
        #endregion

        #region Light
        /// <summary>Night vision. Relit as soon as it changes.</summary>
        internal static bool Sees
        {
            set
            {
                if (value != (day.a == 0f))
                    nextDay = 0f;
                sees = value;
            }
        }
        private static bool sees;

        /// <summary>Without alpha it is for night vision, so that it counts as another light and everything is drawn again.</summary>
        private static Color DayLight()
        {
            Color light = Sky();
            light.a = sees ? 0f : 1f;
            VbMesher.Sees = sees;
            return light;
        }

        private static Color Sky()
        {
            if (VbTime.On)
                return Color.Lerp(new Color(0.13f, 0.17f, 0.27f), Color.white, Mathf.Round((VbTime.Sky - 4f) / 11f * 5f) / 5f);
            string time = BetterDayNightManager.instance != null ? BetterDayNightManager.instance.currentTimeOfDay ?? "" : "";
            bool Is(string part) => time.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0;
            return Is("night") ? new Color(0.13f, 0.17f, 0.27f) : Is("dawn") || Is("dusk") || Is("evening") || Is("sunset") || Is("sunrise") ? new Color(0.62f, 0.5f, 0.45f) : Color.white;
        }

        /// <summary>How bright it is there, for tinting things that are not blocks. Linear, 1 is full daylight.</summary>
        public static Color LightAt(Vector3 point)
        {
            Vector3Int cell = VbWorld.CellAt(point);
            if (VbGround.Lit(cell, out ushort ground))
                return VbMesher.Tint(ground, DayAt(point));
            return shown.TryGetValue(VbWorld.ChunkOf(cell), out Shown chunk) ? VbMesher.Tint(chunk.light[VbChunk.Index(cell)], DayAt(point)) : VbMesher.Tint(15, DayAt(point));
        }

        /// <summary>The light outside there: what the map is baked with, or just the time of day.</summary>
        private static Color DayAt(Vector3 point)
        {
            Vector3Int chunk = VbWorld.ChunkOf(VbWorld.CellAt(point));
            if (VbRealm.Of(point) is VbRealm realm)
                return realm.Light;
            return VbGround.Tone(chunk) is Color[] tones ? VbGlow.At(tones, point / VbWorld.Cell - chunk * VbChunk.Size) : day;
        }

        /// <summary>The map has other light here.</summary>
        internal static void Repaint(IEnumerable<Vector3Int> chunks)
        {
            foreach (Vector3Int at in chunks)
                if (shown.ContainsKey(at))
                    lazy.Add(at);
        }

        /// <summary>The light in a cell from 0 to 15, the same at night.</summary>
        internal static int Level(Vector3Int cell)
        {
            if (!VbGround.Lit(cell, out ushort light))
                light = shown.TryGetValue(VbWorld.ChunkOf(cell), out Shown chunk) ? chunk.light[VbChunk.Index(cell)] : (ushort)15;
            return Math.Max(cell.x < VbRealm.Edge ? light & 15 : 0, light >> 4 & 15);
        }

        /// <summary>The light of the sky alone.</summary>
        internal static int SkyLevel(Vector3Int cell) => cell.x >= VbRealm.Edge ? 0 : (VbGround.Lit(cell, out ushort light) ? light : shown.TryGetValue(VbWorld.ChunkOf(cell), out Shown chunk) ? chunk.light[VbChunk.Index(cell)] : 15) & 15;

        /// <summary>Makes an item model as bright as the place it is at.</summary>
        public static void Tint(GameObject model, Vector3 at)
        {
            if (block == null || !model.TryGetComponent(out MeshRenderer renderer))
                return;
            block.SetVector(baseColor, LightAt(at));
            renderer.SetPropertyBlock(block);
        }

        private static void PlaceLights(Vector3 head)
        {
            Span<float> least = stackalloc float[4];
            Span<Vector3Int> best = stackalloc Vector3Int[4];
            least.Fill(14f * 14f);
            foreach (Shown chunk in shown.Values)
                foreach (Vector3Int lamp in chunk.lamps)
                {
                    float far = (VbWorld.Middle(lamp) - head).sqrMagnitude;
                    for (int i = 0; i < 4; i++)
                        if (far < least[i])
                        {
                            for (int j = 3; j > i; j--)
                            {
                                least[j] = least[j - 1];
                                best[j] = best[j - 1];
                            }
                            least[i] = far;
                            best[i] = lamp;
                            break;
                        }
                }
            for (int i = 0; i < 4; i++)
            {
                bool on = least[i] < 14f * 14f;
                if (lights[i].enabled != on)
                    lights[i].enabled = on;
                if (!on)
                    continue;
                lights[i].transform.position = VbWorld.Middle(best[i]) + Vector3.up * 0.2f;
                byte id = VbWorld.Block(VbWorld.Get(best[i]));
                lights[i].color = id == VbData.Glowcap ? new Color32(255, 214, 130, 255) : id == VbData.Magma ? new Color32(255, 120, 50, 255) : new Color32(255, 180, 95, 255);
            }
        }
        #endregion

        #region The map
        /// <summary>True when the map itself is in this cell: a wall goes through it, or its ground is higher than most of the cell.</summary>
        public static bool MapSolid(Vector3Int cell)
        {
            if (cell.x >= VbRealm.Edge || VbWorld.IsDug(cell))
                return false;
            // What is under a hole is only known when the hole is open. Until then it is ground
            if (VbWorld.IsDug(cell + Vector3Int.up) && !VbGround.Lit(cell + Vector3Int.up, out _))
                return true;
            if (mapSolid.TryGetValue(cell, out bool solid))
                return solid;
            if (VbGround.IsWall(cell))
                return true;
            if (References.Player == null)
                return false;
            if (mapSolid.Count > 30000)
                mapSolid.Clear();
            bool backs = Physics.queriesHitBackfaces;
            Physics.queriesHitBackfaces = false;
            solid = LookAtMap(VbWorld.Middle(cell) + Vector3.up * (VbWorld.Cell * 0.25f));
            Physics.queriesHitBackfaces = backs;
            return mapSolid[cell] = solid;
        }

        /// <summary>The map was dug around here, so blocks in those chunks have other light.</summary>
        internal static void MapChanged(IEnumerable<Vector3Int> chunks)
        {
            mapSolid.Clear();
            foreach (Vector3Int at in chunks)
                if (shown.ContainsKey(at))
                    lazy.Add(at);
        }

        private static bool LookAtMap(Vector3 point)
        {
            int mask = ToyPlayer.MapMask, count = Physics.OverlapBoxNonAlloc(point, new Vector3(0.15f, 0.05f, 0.15f), touched, Quaternion.identity, mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (!Ours(touched[i]))
                    return true;
            // The ground is only a surface, so look for it above. A surface that can also be seen from below is a ceiling or a bridge
            float up = Nearest(point + Vector3.up, Vector3.down, 1f, mask);
            return up >= 0f && Nearest(point, Vector3.up, 1f - up + 0.01f, mask) < 0f;
        }

        private static bool Ours(Collider collider) => collider.transform.root == root;

        private static float Nearest(Vector3 from, Vector3 way, float reach, int mask)
        {
            int count = Physics.RaycastNonAlloc(from, way, hits, reach, mask, QueryTriggerInteraction.Ignore);
            float least = -1f;
            for (int i = 0; i < count; i++)
                if (!Ours(hits[i].collider) && (least < 0f || hits[i].distance < least))
                    least = hits[i].distance;
            return least;
        }
        #endregion

        #region Items and drops
        /// <summary>A model of an item. Blocks are 0.16 m wide around their middle. Flat items are 0.25 m. Tools are 0.55 m, held at their origin, with the shaft along up and the flat sides along forward.</summary>
        public static GameObject ItemModel(ushort id, Transform parent, bool shiny = false)
        {
            GameObject model = new GameObject("Root Item");
            model.transform.SetParent(parent, false);
            model.AddComponent<MeshFilter>();
            Renderer(model);
            Wear(model, id, shiny);
            return model;
        }

        // The middle of a closed right hand seen from ToyPlayer.Hand, and how a handle goes through it
        internal static readonly Vector3 Fist = new Vector3(-0.018f, 0f, 0.022f);
        private static readonly Quaternion Grip = Quaternion.Euler(-55f, 0f, 0f) * Quaternion.LookRotation(Vector3.right, Vector3.forward);

        /// <summary>An item's model in a closed hand. The parent is where ToyPlayer.Hand is.</summary>
        internal static void HeldModel(ushort id, Transform parent, bool left, bool shiny = false)
        {
            ushort plain = VbBrewing.Id(id);
            bool handled = VbData.Item(plain)?.Handled == true;
            // The line of a fishing rod is on the other side of its picture than the blade of an axe
            Quaternion turn = !handled ? Quaternion.identity : plain == VbData.FishingRod || plain == VbData.RodOut ? Grip * Quaternion.Euler(0f, 180f, 0f) : Grip;
            Vector3 at = Fist + (handled ? turn * new Vector3(0f, 0.05f, 0f) : plain == VbData.Slinger ? Vector3.zero : VbTiles.ItemTile(id) < 0 ? new Vector3(0f, 0.1f, 0.04f) : new Vector3(0f, 0.08f, 0f));
            if (left)
                at.x = -at.x;
            Transform model = ItemModel(id, parent, shiny).transform;
            model.SetLocalPositionAndRotation(at, turn);
            if (plain == VbData.Slinger)
                model.localScale = Vector3.one * BowSize;
        }

        // The string of a bow that is not drawn is this far behind the hand, and its ends this far from the middle, in parts of the model
        internal const float BowSize = 0.45f, StringAt = 0.3536f;
        private const float StringEnd = 0.4419f, StringWide = 0.4f, LimbFrom = 0.1f;
        private static Mesh bent;
        private static Vector3[] straight, curved;
        private static int stringFrom;
        private static float bentPull;
        private static Vector3 bentTo;

        /// <summary>Bends the bow in the hand. The pull goes from 0 to 1, and the middle of the string is at the point in the model.</summary>
        internal static void Bend(GameObject bow, float pull, Vector3 to)
        {
            MeshFilter filter = bow.GetComponent<MeshFilter>();
            if (filter.sharedMesh == null)
                return;
            if (bent == null)
            {
                bent = Object.Instantiate(filter.sharedMesh);
                straight = bent.vertices;
                curved = new Vector3[straight.Length];
            }
            else if (filter.sharedMesh == bent && pull == bentPull && to == bentTo)
                return;
            filter.sharedMesh = bent;
            bentPull = pull;
            bentTo = to;
            for (int i = 0; i < straight.Length; i++)
                curved[i] = i < stringFrom ? Limb(straight[i], pull) : Line(straight[i], pull, to);
            bent.vertices = curved;
            bent.RecalculateBounds();
        }

        private static Vector3 Limb(Vector3 point, float pull)
        {
            float out1 = Mathf.Abs(point.y) - LimbFrom, turn = Mathf.Min(1f, out1 / 0.15f) * pull * 0.49f, sin = Mathf.Sin(turn), cos = Mathf.Cos(turn);
            return out1 <= 0f ? point : new Vector3(point.x, Mathf.Sign(point.y) * (LimbFrom + out1 * cos + point.z * sin), point.z * cos - out1 * sin);
        }

        private static Vector3 Line(Vector3 point, float pull, Vector3 to)
        {
            float side = Mathf.Sign(point.y);
            Vector3 way = Limb(new Vector3(0f, side * StringEnd, -StringAt), pull) - to;
            float off = (point.z + StringAt) * StringWide * side / way.magnitude;
            return to + way * (Mathf.Abs(point.y) / StringEnd) + new Vector3(point.x * StringWide, -way.z * off, way.y * off);
        }

        /// <summary>The far end of a tool in the right hand.</summary>
        internal static Vector3 HeldEnd(Vector3 hand, Quaternion rotation, float scale) => hand + rotation * (Fist + Grip * new Vector3(0f, 0.57f, 0f)) * scale;

        private static void Wear(GameObject model, ushort id, bool shiny = false)
        {
            VbItem item = VbData.Item(VbBrewing.Id(id));
            if (!enabled || item == null)
                return;
            bool flat = VbTiles.ItemTile(id) >= 0;
            model.transform.localScale = Vector3.one * (!flat ? 0.16f / VbWorld.Cell : item.Handled ? 0.55f : 0.25f);
            if (VbTiles.Ready)
                Dress(model, id, shiny);
            else
                undressed.Add((model, id, shiny));
        }

        private static void Dress(GameObject model, ushort id, bool shiny)
        {
            if (!itemMeshes.TryGetValue(id, out (Mesh mesh, int parts) made))
            {
                Mesh mesh = made.mesh = new Mesh { name = "iiMenu_VbItem" };
                int tile = VbTiles.ItemTile(id);
                modeler.Begin();
                if (id == VbData.Slinger)
                {
                    Quaternion turn = Quaternion.Euler(0f, 90f, 0f) * Quaternion.Euler(0f, 0f, 45f);
                    Color32[] wood = (Color32[])VbTiles.Pixels(tile).Clone(), line = new Color32[wood.Length];
                    for (int y = 2; y < 12; y++)
                    {
                        int at = y * VbTiles.Size + y + 2;
                        line[at] = wood[at];
                        wood[at] = default;
                    }
                    modeler.CutOut(wood, tile, turn, new Vector2(5f, 11f));
                    stringFrom = modeler.Count;
                    modeler.CutOut(line, tile, turn, new Vector2(5f, 11f));
                }
                else if (tile >= 0)
                    modeler.CutOut(VbTiles.Pixels(tile), tile, VbData.Item(VbBrewing.Id(id)).Handled ? Quaternion.Euler(0f, 0f, 45f) : Quaternion.identity, VbData.Item(VbBrewing.Id(id)).Handled ? new Vector2(4.25f, 4.25f) : new Vector2(8f, 8f));
                else
                    modeler.Whole(VbData.Shown(VbBrewing.Id(id)));
                made.parts = modeler.Upload(mesh);
                mesh.RecalculateBounds();
                itemMeshes[id] = made;
            }
            model.GetComponent<MeshFilter>().sharedMesh = made.mesh;
            model.GetComponent<MeshRenderer>().sharedMaterials = shiny ? Shiny(made.parts) : Materials(made.parts);
        }

        private static Material glint;
        private static Texture2DArray glintMap;
        private static readonly Material[][] shinySets = new Material[1 << VbMesher.Parts][];

        /// <summary>The same materials with the shimmer of enchanted things on top. It is one material for all of them, and its picture has a single layer, so every tile shows that one.</summary>
        private static Material[] Shiny(int parts)
        {
            if (shinySets[parts] != null)
                return shinySets[parts];
            if (glint == null)
            {
                glintMap = new Texture2DArray(VbTiles.Size, VbTiles.Size, 1, TextureFormat.RGBA32, true, false) { name = "iiMenu_VbGlint", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
                glintMap.SetPixels32(VbTiles.Pixels(VbMagic.Glint), 0);
                glintMap.Apply(true, true);
                glint = new Material(Paint(Glass)) { name = "iiMenu_VbGlint" };
                glint.SetTexture("_BaseMap_Atlas", glintMap);
                glint.SetFloat("_DstBlend", (float)BlendMode.One);
            }
            return shinySets[parts] = Materials(parts).Append(glint).ToArray();
        }

        private static Material white;
        private static Texture2DArray whiteMap;

        /// <summary>TNT that burns is white now or looks normal again.</summary>
        internal static void Flash(GameObject model, bool on)
        {
            if (!itemMeshes.TryGetValue(VbData.BlastKeg, out (Mesh mesh, int parts) made))
                return;
            if (white == null)
            {
                whiteMap = new Texture2DArray(1, 1, 1, TextureFormat.RGBA32, false, false) { name = "iiMenu_VbWhite" };
                whiteMap.SetPixels32(new[] { new Color32(255, 255, 255, 191) }, 0);
                whiteMap.Apply(false, true);
                white = new Material(Paint(Glass)) { name = "iiMenu_VbWhite" };
                white.SetTexture("_BaseMap_Atlas", whiteMap);
            }
            model.GetComponent<MeshRenderer>().sharedMaterials = on ? Materials(made.parts).Append(white).ToArray() : Materials(made.parts);
        }

        /// <summary>A model out of boxes, where pixel 8 is its middle. Only while the pictures are there, and whoever asks for it destroys its mesh.</summary>
        internal static GameObject PartModel(Transform parent, params VbPart[] parts)
        {
            GameObject model = new GameObject("Root Parts");
            model.transform.SetParent(parent, false);
            Mesh mesh = model.AddComponent<MeshFilter>().sharedMesh = new Mesh { name = "iiMenu_VbParts" };
            modeler.Begin();
            modeler.Boxes(parts);
            Renderer(model).sharedMaterials = Materials(modeler.Upload(mesh));
            mesh.RecalculateBounds();
            return model;
        }

        /// <summary>A block as 64x64 pixels for the bag.</summary>
        internal static Color32[] Picture(ushort value) => (modeler ??= new VbMesher()).Picture(value);

        private static void OnDropAdded(VbDrop drop)
        {
            if (drops.ContainsKey(drop.id))
                return;
            GameObject model = spare.Count > 0 ? spare.Pop() : ItemModel(0, root);
            model.SetActive(true);
            Wear(model, VbBrewing.Look(drop.stack), VbMagic.Any(drop.stack.magic));
            if (VbData.Item(drop.stack.id)?.tool != VbTool.None)
                model.transform.localScale *= 0.5f;
            drops[drop.id] = new Loose { model = model, at = drop.position, born = Time.time };
        }

        private static void OnDropGone(int id, int actor)
        {
            if (!drops.TryGetValue(id, out Loose loose))
                return;
            drops.Remove(id);
            loose.taker = actor;
            loose.taken = Time.time;
            if (actor != 0 || VbWorld.Me() == 0)
                VbSounds.Play("pickup", loose.at, 0.5f);
            flying.Add(loose);
        }

        private static void MoveDrops(Vector3 head)
        {
            foreach (KeyValuePair<int, Loose> pair in drops)
            {
                Loose loose = pair.Value;
                bool near = (loose.at - head).sqrMagnitude < See * See;
                if (loose.model.activeSelf != near)
                    loose.model.SetActive(near);
                if (!near)
                    continue;
                float age = Time.time - loose.born, fall = Mathf.Max(0f, 1f - age * 3.5f);
                loose.model.transform.SetPositionAndRotation(loose.at + Vector3.up * (0.05f + 0.03f * Mathf.Sin(Time.time * 2.4f + pair.Key) + 0.35f * (1f - (1f - fall) * (1f - fall))), Quaternion.Euler(0f, Time.time * 70f + pair.Key * 47f, 0f));
                if (Time.time < loose.nextTint)
                    continue;
                // Not all in the same frame
                loose.nextTint = Time.time + 0.7f + pair.Key % 16 * 0.01f;
                Tint(loose.model, loose.at);
            }
            for (int i = flying.Count - 1; i >= 0; i--)
            {
                Loose loose = flying[i];
                float part = (Time.time - loose.taken) / 0.22f;
                if (part < 1f && Taker(loose.taker, head, out Vector3 to))
                {
                    loose.model.transform.position = Vector3.Lerp(loose.at, to, part * part);
                    continue;
                }
                loose.model.SetActive(false);
                spare.Push(loose.model);
                flying.RemoveAt(i);
            }
        }

        private static bool Taker(int actor, Vector3 head, out Vector3 at)
        {
            at = head + Vector3.down * 0.3f;
            if (actor == VbWorld.Me())
                return true;
            Player player = PhotonNetwork.InRoom ? PhotonNetwork.CurrentRoom.GetPlayer(actor) : null;
            VRRig rig = player?.VRRig();
            if (rig != null)
                at = rig.transform.position;
            return rig != null;
        }

        /// <summary>Shows how far a block is broken. 0 hides it. Cover is the surface of the map when that is what breaks.</summary>
        public static void Crack(Vector3Int cell, float amount01, Vector3[] cover = null)
        {
            ushort value = amount01 > 0f && enabled && VbTiles.Ready ? cover != null ? VbWorld.DugBit : VbWorld.Get(cell) : (ushort)0;
            if (value == 0)
            {
                if (crack != null)
                {
                    Object.Destroy(crack.GetComponent<MeshFilter>().sharedMesh);
                    Object.Destroy(crack);
                }
                crack = null;
                return;
            }
            int stage = Mathf.Clamp((int)(amount01 * VbTiles.CrackStages), 0, VbTiles.CrackStages - 1);
            if (crack != null && cracked == (cell, value, stage))
                return;
            if (crack == null)
            {
                crack = new GameObject("Crack");
                crack.transform.SetParent(root, false);
                crack.transform.localScale = Vector3.one * 1.008f;
                crack.AddComponent<MeshFilter>().sharedMesh = new Mesh { name = "iiMenu_VbCrack" };
                Renderer(crack).sharedMaterials = Materials(1 << Glass);
            }
            cracked = (cell, value, stage);
            crack.transform.position = VbWorld.Middle(cell);
            modeler.Begin();
            if (cover != null)
                modeler.Cover(cover, cell, VbTiles.Cracks + stage);
            else
                modeler.Model(value, VbTiles.Cracks + stage);
            Mesh mesh = crack.GetComponent<MeshFilter>().sharedMesh;
            modeler.Upload(mesh);
            mesh.RecalculateBounds();
        }
        #endregion

        #region Sounds, bits and fuses
        private static void Hear()
        {
            if (changes > 300)
                foreach (VbChunk chunk in VbWorld.Chunks.Values)
                    if (chunk.filled > 0)
                        dirty.Add(chunk.at);
            if (changes > 300)
                foreach (Vector3Int at in shown.Keys)
                    dirty.Add(at);
            // More at once is a world that loads or an explosion
            if (changes <= 8)
                foreach ((Vector3Int cell, ushort before, ushort now) in heard)
                {
                    VbBlock old = VbData.Blocks[VbWorld.Block(before)], made = VbData.Blocks[VbWorld.Block(now)];
                    if (old?.id == VbData.Fire || made?.id == VbData.Fire)
                        continue;
                    bool was = old != null && old.shape != VbShape.Fluid, now1 = made != null && made.shape != VbShape.Fluid;
                    Vector3 at = VbWorld.Middle(cell);
                    if (was != now1 && VbRedstone.Pushed(heard, (cell, before, now)))
                        continue;
                    if (was && !now1 && old.id == VbData.BlastKeg && VbTnt.All.Exists(lit => lit.from == cell))
                        continue;
                    if (was && !now1)
                    {
                        VbSounds.Play("break_" + VbSounds.Kind(old), at, 0.8f);
                        Shatter(cell, before);
                    }
                    else if (now1 && !was)
                        VbSounds.Play(VbSounds.Kind(made) == "soft" ? "break_soft" : "place", at, 0.7f);
                    else if (now1 && old == made && made.id == VbData.Door && (VbWorld.Meta(now) & 8) == 0 && ((before ^ now) >> 8 & 4) != 0)
                        VbSounds.Play("door", at, 0.7f);
                }
            heard.Clear();
            changes = 0;
        }

        internal static ParticleSystem Bits()
        {
            if (bits != null)
                return bits;
            GameObject holder = new GameObject("Bits");
            holder.transform.SetParent(root, false);
            bits = holder.AddComponent<ParticleSystem>();
            bits.Stop();
            ParticleSystem.MainModule main = bits.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 600;
            main.gravityModifier = 0.8f;
            main.playOnAwake = false;
            ParticleSystem.EmissionModule emission = bits.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = bits.shape;
            shape.enabled = false;
            ParticleSystem.TextureSheetAnimationModule pieces = bits.textureSheetAnimation;
            pieces.enabled = true;
            pieces.numTilesX = pieces.numTilesY = 4;
            pieces.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.999f);
            pieces.frameOverTime = 0f;
            ParticleSystem.CollisionModule ground = bits.collision;
            ground.enabled = true;
            ground.type = ParticleSystemCollisionType.World;
            ground.quality = ParticleSystemCollisionQuality.Medium;
            ground.voxelSize = 0.125f;
            ground.maxCollisionShapes = 64;
            ground.collidesWith = ToyPlayer.MapMask;
            ground.bounce = 0f;
            ground.dampen = 0.5f;
            ground.radiusScale = 0.5f;
            ParticleSystemRenderer renderer = holder.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = Paint(Holes);
            renderer.SetActiveVertexStreams(new List<ParticleSystemVertexStream> { ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Normal, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV, ParticleSystemVertexStream.Custom1X });
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            bits.Play();
            return bits;
        }

        /// <summary>A broken block flies apart in 64 pieces of its picture.</summary>
        internal static void Shatter(Vector3Int cell, ushort value)
        {
            if (!VbTiles.Ready)
                return;
            Vector3 from = (Vector3)cell * VbWorld.Cell;
            // The cell itself still has the light from before it broke
            Color light = Color.clear;
            foreach (Vector3Int side in VbWorld.Sides)
            {
                Color there = LightAt(VbWorld.Middle(cell + side));
                if (there.maxColorComponent > light.maxColorComponent)
                    light = there;
            }
            for (int x = 0; x < 4; x++)
                for (int y = 0; y < 4; y++)
                    for (int z = 0; z < 4; z++)
                    {
                        Vector3 off = new Vector3(x + 0.5f, y + 0.5f, z + 0.5f) / 4f;
                        Piece(from + off * VbWorld.Cell, off - Vector3.one * 0.5f, 1f, light);
                    }
            Cut(value, 64);
        }

        /// <summary>A small piece that comes off where someone digs.</summary>
        internal static void Chip(Vector3 at, Vector3 way, ushort value)
        {
            if (!VbTiles.Ready)
                return;
            Vector3 flat = Vector3.ProjectOnPlane(Random.insideUnitSphere, way) * (VbWorld.Cell * 0.35f);
            Piece(at + way * 0.03f + flat, way * 0.5f, 0.6f, LightAt(at + way * 0.1f));
            Cut(value, 1);
        }

        private static void Piece(Vector3 at, Vector3 way, float size, Color light)
        {
            light = (light * 0.6f).gamma;
            light.a = 1f;
            // Speeds and sizes of Minecraft, in cells
            way = (way + Random.insideUnitSphere * 0.4f) * (Random.Range(1f, 3f) * size) + Vector3.up * (2f * size);
            Bits().Emit(new ParticleSystem.EmitParams
            {
                position = at,
                velocity = way * VbWorld.Cell,
                startLifetime = Mathf.Min(0.2f / Random.Range(0.1f, 1f), 1.5f),
                startSize = Random.Range(0.1f, 0.2f) * size * VbWorld.Cell,
                startColor = light
            }, 1);
        }

        /// <summary>Gives the newest pieces the picture of this block.</summary>
        private static void Cut(ushort value, int count)
        {
            bits.GetCustomParticleData(layers, ParticleSystemCustomData.Custom1);
            for (int i = Mathf.Max(0, layers.Count - count); i < layers.Count; i++)
                layers[i] = new Vector4(VbTiles.Bits(value), 0f);
            bits.SetCustomParticleData(layers, ParticleSystemCustomData.Custom1);
        }

        private static void OnExploded(Vector3 center, float reach, float damage) => VbSounds.Play("boom", center);

        private static void OnLit(VbLit lit)
        {
            if (lit.gone || fuses.Exists(fuse => fuse.lit == lit))
                return;
            Vector3 at = lit.Position + Vector3.up * (0.5f * VbWorld.Cell);
            GameObject model = ItemModel(VbData.BlastKeg, root);
            model.transform.position = at;
            model.transform.localScale = Vector3.one;
            Tint(model, at);
            fuses.Add(new Fuse { lit = lit, model = model, from = at, since = Time.time, left = lit.left });
            // Like in Minecraft, what another blast lit is quiet
            if (lit.left > VbTnt.Fuse / 2)
                VbSounds.Play("fuse", at, 0.8f);
        }

        private static void MoveFuses()
        {
            for (int i = fuses.Count - 1; i >= 0; i--)
            {
                Fuse fuse = fuses[i];
                if (fuse.lit.gone)
                {
                    Object.Destroy(fuse.model);
                    fuses.RemoveAt(i);
                    continue;
                }
                Transform model = fuse.model.transform;
                if (fuse.left != fuse.lit.left)
                    (fuse.left, fuse.from, fuse.since) = (fuse.lit.left, model.position, Time.time);
                float past = Time.time - fuse.since;
                model.position = Vector3.Lerp(fuse.from, fuse.lit.Position + Vector3.up * (0.5f * VbWorld.Cell), past * 10f);
                bool now = VbTnt.White(fuse.left - past * 20f);
                if (now == fuse.white)
                    continue;
                fuse.white = now;
                Flash(fuse.model, now);
                Tint(fuse.model, model.position);
            }
        }
        #endregion
    }

    /// <summary>Turns one chunk into meshes on another thread. It reads the chunks around it while the game may change them, which is fine because every change builds it again.</summary>
    internal sealed class VbMesher
    {
        internal enum State { Free, Meshing, Baking }

        [StructLayout(LayoutKind.Sequential)]
        private struct Vertex
        {
            public Vector3 position;
            public sbyte nx, ny, nz, nw;
            public ushort r, g, b, a;
            public Vector3 uv;
        }

        internal sealed class Surface
        {
            public Vector3[] points = new Vector3[256];
            public int[] triangles = new int[384];
            public int count, corners;

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                if (count + 4 > points.Length)
                    Array.Resize(ref points, points.Length * 2);
                if (corners + 6 > triangles.Length)
                    Array.Resize(ref triangles, triangles.Length * 2);
                points[count] = a;
                points[count + 1] = b;
                points[count + 2] = c;
                points[count + 3] = d;
                foreach (int corner in order)
                    triangles[corners++] = count + corner;
                count += 4;
            }

            public void Upload(Mesh mesh)
            {
                mesh.Clear();
                mesh.SetVertices(points, 0, count, VbSkin.Quiet);
                mesh.SetIndexBufferParams(corners, IndexFormat.UInt32);
                mesh.SetIndexBufferData(triangles, 0, 0, corners, VbSkin.Quiet);
                mesh.SetSubMesh(0, new SubMeshDescriptor(0, corners), VbSkin.Quiet);
            }
        }

        private const int Pad = 15, Wide = VbChunk.Size + Pad * 2, Cells = Wide * Wide * Wide, Rim = VbChunk.Size + 2, Full = 1 << 20;
        internal const int Parts = 5;
        private static readonly int[] order = { 0, 1, 2, 0, 2, 3 }, steps = { 1, Wide, Wide * Wide }, along = { 2, 0, 0 }, upward = { 1, 2, 1 }, around = { 1, -1, Wide, -Wide, Wide * Wide, -Wide * Wide };
        // Top, bottom and the sides are each a bit darker, or flat colors would hide the edges
        private static readonly float[] shades = { 0.66f, 0.66f, 1f, 0.42f, 0.8f, 0.8f }, hollows = { 1f, 0.78f, 0.6f, 0.44f }, curve = new float[61];
        private static readonly VertexAttributeDescriptor[] layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm16, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 3)
        };
        private static readonly bool[] opaque = new bool[256], hollow = new bool[256], cube = new bool[256], fluid = new bool[256], leafy = new bool[256];
        private static readonly byte[] kinds = new byte[256], partOf = new byte[256], lamps8 = new byte[1 << 15];
        /// <summary>How many steps it is from each cell to the chunk and the cells right around it. Light that ends before that is not worth following.</summary>
        private static readonly byte[] away = new byte[Cells];

        static VbMesher()
        {
            for (int i = 0; i <= 60; i++)
                curve[i] = Mathf.Pow(i / 60f, 2f);
            int Off(int place) => Math.Max(0, Math.Max(Pad - 1 - place, place - Pad - VbChunk.Size));
            for (int i = 0; i < Cells; i++)
                away[i] = (byte)(Off(i % Wide) + Off(i / Wide % Wide) + Off(i / (Wide * Wide)));
            foreach (VbBlock block in VbData.Blocks)
            {
                if (block == null)
                    continue;
                opaque[block.id] = block.Opaque;
                leafy[block.id] = block.leafy;
                hollow[block.id] = block.Opaque || leafy[block.id];
                partOf[block.id] = (byte)(block.id == VbData.Glass ? 3 : block.id == VbData.Water ? 2 : block.id == VbData.Magma ? 1 : block.clear ? 4 : 0);
                cube[block.id] = block.shape == VbShape.Cube || block.shape == VbShape.Cutout;
                fluid[block.id] = block.shape == VbShape.Fluid;
                for (int meta = 0; meta < block.metas; meta++)
                    lamps8[block.id | meta << 8] = (byte)block.Light(meta);
                kinds[block.id] = (byte)(!block.Solid ? 0 : VbSounds.Kind(block) == "soft" ? 1 : VbSounds.Kind(block) == "wood" ? 2 : 3);
            }
        }

        private readonly VbChunk[] chunks = new VbChunk[9 * 7];
        private readonly VbHole[] holes = new VbHole[27];
        // Only for whole chunks, so the meshers of models and of the map do without
        private ushort[] cells;
        private byte[] sky, warm;
        private bool[] wall;
        private readonly ulong[] mask = new ulong[VbChunk.Size * VbChunk.Size];
        private readonly bool[] covered = new bool[Wide];
        private readonly int[] cubes = new int[Rim * Rim], opaques = new int[Rim * Rim], shows = new int[VbChunk.Size * VbChunk.Size];
        private int lampsIn;
        private int[] queue = new int[4096];
        private Vertex[] vertices = new Vertex[2048];
        private readonly int[][] triangles = { new int[3072], new int[384], new int[384], new int[384], new int[384] };
        private readonly int[] used = new int[Parts];
        private int[] joined = new int[3072];
        private int count;
        private Color day;
        private bool even;
        private Color[] tones;
        private Task task;

        public State state;
        public Vector3Int at;
        public ulong hash;
        public int baking;
        public readonly int[] bakes = new int[3];
        public readonly Surface[] shapes = { new Surface(), new Surface(), new Surface() };
        public readonly ulong[] shapeHashes = new ulong[3];
        public readonly ushort[] lightOut = new ushort[VbChunk.Cells];
        public readonly List<Vector3Int> lamps = new List<Vector3Int>();

        public bool Done => task == null || task.IsCompleted;
        public bool Empty => count == 0;

        public bool Failed(out Exception error)
        {
            error = task?.Exception;
            return error != null;
        }

        public void Wait()
        {
            try
            {
                task?.Wait();
            }
            catch (AggregateException) { }
        }

        #region Work
        public void Start(Vector3Int chunk, Color light)
        {
            at = chunk;
            day = light;
            VbRealm realm = VbRealm.Of(chunk * VbChunk.Size);
            even = realm != null;
            tones = null;
            if (even)
            {
                day = realm.Light;
                for (int i = 0; i < 27; i++)
                    chunks[i] = VbRealm.Look(at + new Vector3Int(i % 3 - 1, i / 9 - 1, i / 3 % 3 - 1));
                state = State.Meshing;
                task = Task.Run(Build);
                return;
            }
            tones = VbGround.Tone(chunk);
            for (int y = 0; y < 7; y++)
                for (int z = 0; z < 3; z++)
                    for (int x = 0; x < 3; x++)
                        VbWorld.Chunks.TryGetValue(at + new Vector3Int(x - 1, y - 1, z - 1), out chunks[x + z * 3 + y * 9]);
            for (int i = 0; i < 27; i++)
                holes[i] = VbGround.Hole(at + new Vector3Int(i % 3 - 1, i / 9 - 1, i / 3 % 3 - 1));
            state = State.Meshing;
            task = Task.Run(Build);
        }

        public void Bake(int which)
        {
            baking = which;
            state = State.Baking;
            task = Task.Run(() =>
            {
                for (int kind = 0; kind < 3; kind++)
                    if ((baking & 1 << kind) != 0)
                        Physics.BakeMesh(bakes[kind], false);
            });
        }

        internal void Build()
        {
            Begin();
            VbChunk middle = chunks[13];
            if (middle == null || (even ? Hidden() : middle.filled == 0))
            {
                Array.Clear(lightOut, 0, lightOut.Length);
                return;
            }
            Read();
            Light();
            Faces();
            Others(middle);
            Walls();
            Seal();
        }

        /// <summary>Most of a realm is all air or all rock.</summary>
        private bool Hidden()
        {
            if (Array.TrueForAll(chunks[13].cells, value => value == 0))
                return true;
            foreach (int i in new[] { 13, 12, 14, 10, 16, 4, 22 })
                if (chunks[i] != null && !Array.TrueForAll(chunks[i].cells, value => opaque[(byte)value]))
                    return false;
            return true;
        }

        private void Seal()
        {
            hash = Hash(MemoryMarshal.Cast<Vertex, uint>(vertices.AsSpan(0, count)), 1469598103934665603);
            for (int part = 0; part < Parts; part++)
                hash = Hash(MemoryMarshal.Cast<int, uint>(triangles[part].AsSpan(0, used[part])), hash + (ulong)part);
            for (int kind = 0; kind < 3; kind++)
                shapeHashes[kind] = shapes[kind].count == 0 ? 0 : Hash(MemoryMarshal.Cast<Vector3, uint>(shapes[kind].points.AsSpan(0, shapes[kind].count)), 1469598103934665603);
        }

        private static ulong Hash(ReadOnlySpan<uint> data, ulong from)
        {
            unchecked
            {
                foreach (uint part in data)
                    from = (from ^ part) * 1099511628211;
            }
            return from;
        }

        public void Begin()
        {
            count = 0;
            Array.Clear(used, 0, Parts);
            lamps.Clear();
            foreach (Surface shape in shapes)
                shape.count = shape.corners = 0;
            Array.Clear(shapeHashes, 0, 3);
            Array.Clear(mask, 0, mask.Length);
        }

        private static int At(int x, int y, int z) => x + Pad + Wide * (y + Pad + Wide * (z + Pad));

        private void Read()
        {
            if (cells == null)
            {
                cells = new ushort[Cells];
                sky = new byte[Cells];
                warm = new byte[Cells];
                wall = new bool[Cells];
            }
            Array.Clear(warm, 0, Cells);
            lampsIn = 0;
            for (int z = -Pad; z < VbChunk.Size + Pad; z++)
                for (int y = -Pad; y < VbChunk.Size + Pad; y++)
                {
                    int row = ((z >> 4) + 1) * 3 + ((y >> 4) + 1) * 9, from = (y & 15) << 4 | (z & 15) << 8, to = At(-Pad, y, z);
                    Copy(chunks[row], from + 1, to, Pad);
                    Copy(chunks[row + 1], from, to + Pad, VbChunk.Size);
                    Copy(chunks[row + 2], from, to + Pad + VbChunk.Size, Pad);
                }
            for (int z = 0; z < Rim; z++)
                for (int y = 0; y < Rim; y++)
                {
                    int cube1 = 0, opaque1 = 0;
                    for (int x = 0, from = At(-1, y - 1, z - 1); x < Rim; x++)
                    {
                        byte block = (byte)cells[from + x];
                        if (cube[block])
                            cube1 |= 1 << x;
                        if (opaque[block])
                            opaque1 |= 1 << x;
                    }
                    cubes[y + Rim * z] = cube1;
                    opaques[y + Rim * z] = opaque1;
                }
        }

        private void Copy(VbChunk chunk, int from, int to, int length)
        {
            if (chunk == null || chunk.filled == 0)
            {
                Array.Clear(cells, to, length);
                Array.Clear(wall, to, length);
                return;
            }
            ushort[] source = chunk.cells;
            for (int end = to + length; to < end; to++)
            {
                ushort value = source[from++];
                cells[to] = value;
                wall[to] = opaque[(byte)value];
                byte lamp = lamps8[value];
                if (lamp <= away[to])
                    continue;
                warm[to] = lamp;
                Push(ref lampsIn, to);
            }
        }

        /// <summary>The cubes with a side that nothing in hides is in front of, as one row along x for each y and z. Gives back the layers that have any, one bit each.</summary>
        private int Showing(int side, int[] hides)
        {
            int layers = 0, off = side == 2 ? 1 : side == 3 ? -1 : side == 4 ? Rim : side == 5 ? -Rim : 0;
            for (int z = 0; z < VbChunk.Size; z++)
                for (int y = 0; y < VbChunk.Size; y++)
                {
                    int row = y + 1 + Rim * (z + 1), hide = hides[row + off], show = (cubes[row] & ~(side == 0 ? hide >> 1 : side == 1 ? hide << 1 : hide)) >> 1 & 0xFFFF;
                    shows[y + VbChunk.Size * z] = show;
                    layers |= side < 2 ? show : show == 0 ? 0 : 1 << (side < 4 ? y : z);
                }
            return layers;
        }
        #endregion

        #region Light
        private void Light()
        {
            int lit = 0, last = lampsIn;
            bool dark = false;
            if (even)
            {
                // The middle of a sea of lava lights nothing
                last = 0;
                for (int i = 0; i < lampsIn; i++)
                    if (!Alike(queue[i]))
                        queue[last++] = queue[i];
                for (int i = 0; i < Cells; i++)
                    sky[i] = wall[i] ? (byte)0 : (byte)15;
            }
            for (int z = even ? Wide : 0; z < Wide; z++)
            {
                for (int x = 0; x < Wide; x++)
                    covered[x] = Covered(x - Pad, z - Pad);
                for (int y = Wide - 1; y >= 0; y--)
                    for (int x = 0, i = Wide * (y + Wide * z); x < Wide; x++, i++)
                        if (covered[x] || wall[i])
                        {
                            covered[x] = dark = true;
                            sky[i] = 0;
                        }
                        else
                            sky[i] = 15;
            }
            // The light stops at the rim, so nothing below has to check where it is
            for (int a = 0; a < Wide; a++)
                for (int b = 0; b < Wide; b++)
                    wall[a + Wide * b] = wall[a + Wide * (b + Wide * (Wide - 1))] = wall[a + Wide * Wide * b] = wall[a + Wide * (Wide - 1 + Wide * b)] = wall[Wide * (a + Wide * b)] = wall[Wide - 1 + Wide * (a + Wide * b)] = true;

            while (lit < last)
            {
                int i = queue[lit++], less = warm[i] - 1;
                foreach (int step in around)
                {
                    int next = i + step;
                    if (next < 0 || next >= Cells || less <= away[next] || warm[next] >= less || wall[next])
                        continue;
                    warm[next] = (byte)less;
                    Push(ref last, next);
                }
            }

            if (dark)
            {
                lit = last = 0;
                for (int z = Pad - 8; z < Pad + 24; z++)
                    for (int y = Pad - 8; y < Pad + 24; y++)
                        for (int i = Pad - 8 + Wide * (y + Wide * z), end = i + 32; i < end; i++)
                            if (sky[i] == 0 && !wall[i] && (sky[i + 1] == 15 || sky[i - 1] == 15 || sky[i + Wide] == 15 || sky[i - Wide] == 15 || sky[i + Wide * Wide] == 15 || sky[i - Wide * Wide] == 15))
                            {
                                sky[i] = 13;
                                Push(ref last, i);
                            }
                while (lit < last)
                {
                    int i = queue[lit++], less = sky[i] - 2;
                    if (less > 0)
                        foreach (int step in around)
                            if (less > away[i + step] * 2 && sky[i + step] < less && !wall[i + step])
                            {
                                sky[i + step] = (byte)less;
                                Push(ref last, i + step);
                            }
                }
            }

            if (!even)
                Ground();
            for (int i = 0; i < VbChunk.Cells; i++)
            {
                int from = At(i & 15, i >> 4 & 15, i >> 8);
                lightOut[i] = (ushort)(sky[from] | warm[from] << 4);
                if (lamps8[cells[from]] != 0 && lamps.Count < 24 && (sky[from + Wide] | warm[from + Wide]) != 0)
                    lamps.Add(at * VbChunk.Size + new Vector3Int(i & 15, i >> 4 & 15, i >> 8));
            }
        }

        private bool Alike(int cell)
        {
            foreach (int step in around)
                if (cell + step >= 0 && cell + step < Cells && cells[cell + step] != cells[cell])
                    return false;
            return true;
        }

        /// <summary>The blocks count as if they stood under the open sky. Where the map was dug it is known better.</summary>
        private void Ground()
        {
            for (int c = 0; c < 27; c++)
            {
                VbHole hole = holes[c];
                if (hole == null)
                    continue;
                Vector3Int off = new Vector3Int(c % 3 - 1, c / 9 - 1, c / 3 % 3 - 1);
                // Two cells around the chunk, because the one next to a hole is a wall
                int Low(int way) => way < 0 ? VbChunk.Size - 2 : 0;
                int High(int way) => way > 0 ? 2 : VbChunk.Size;
                for (int z = Low(off.z); z < High(off.z); z++)
                    for (int y = Low(off.y); y < High(off.y); y++)
                        for (int x = Low(off.x); x < High(off.x); x++)
                        {
                            int i = x | y << 4 | z << 8;
                            if (!hole.Dug(i))
                                continue;
                            Vector3Int place = off * VbChunk.Size + new Vector3Int(x, y, z);
                            if (Here(place, out int cell) && !wall[cell])
                            {
                                sky[cell] = (byte)(hole.light[i] & 15);
                                warm[cell] = Math.Max(warm[cell], (byte)(hole.light[i] >> 4));
                            }
                            for (int side = 0; side < 6; side++)
                                if ((hole.opens[i] & 64 << side) != 0 && Here(place + VbWorld.Sides[side], out cell) && !wall[cell])
                                    sky[cell] = 0;
                        }
            }

            bool Here(Vector3Int place, out int cell)
            {
                cell = At(place.x, place.y, place.z);
                return place.x >= -1 && place.y >= -1 && place.z >= -1 && place.x <= VbChunk.Size && place.y <= VbChunk.Size && place.z <= VbChunk.Size;
            }
        }

        private void Push(ref int last, int cell)
        {
            if (last == queue.Length)
                Array.Resize(ref queue, last * 2);
            queue[last++] = cell;
        }

        /// <summary>If something is above this column, outside of what was read.</summary>
        private bool Covered(int x, int z)
        {
            int column = (x >> 4) + 1 + ((z >> 4) + 1) * 3;
            if (chunks[column + 18] != null && opaque[(byte)chunks[column + 18].cells[x & 15 | 15 << 4 | (z & 15) << 8]])
                return true;
            for (int up = 3; up < 7; up++)
                if (chunks[column + up * 9] is VbChunk chunk && (chunk.roof[z & 15] >> (x & 15) & 1) != 0)
                    return true;
            return false;
        }

        /// <summary>The light at one corner of a side: 6 bits each for sky and warm, and from bit 18 on 2 for how deep it is in a corner.</summary>
        private int Corner(int open, int a, int b)
        {
            int left = open + a, right = open + b, far = left + b;
            bool blockA = hollow[(byte)cells[left]], blockB = hollow[(byte)cells[right]], blockC = blockA && blockB || hollow[(byte)cells[far]];
            int s = sky[open], w = warm[open], cellsIn = 1;
            if (!opaque[(byte)cells[left]])
                Add(left);
            if (!opaque[(byte)cells[right]])
                Add(right);
            if (!opaque[(byte)cells[far]] && !(blockA && blockB))
                Add(far);
            return s * 4 / cellsIn | w * 4 / cellsIn << 6 | (blockA ? 1 : 0) + (blockB ? 1 : 0) + (blockC ? 1 : 0) << 18;

            void Add(int cell)
            {
                s += sky[cell];
                w += warm[cell];
                cellsIn++;
            }
        }

        private int Here(int cell) => sky[cell] * 4 | warm[cell] * 4 << 6;

        public static Color Tint(ushort light, Color day) => Mix(curve[(light & 15) * 4], curve[(light >> 4 & 15) * 4], day);

        internal static bool Sees;

        private static Color Mix(float s, float w, Color day)
        {
            float r = Mathf.Min(1f, 0.012f + day.r * s + 1.25f * w), g = Mathf.Min(1f, 0.016f + day.g * s + 0.72f * w), b = Mathf.Min(1f, 0.02f + day.b * s + 0.3f * w);
            // Night vision makes the brightest of the three full, like in Minecraft
            float more = Sees ? 1f / Mathf.Max(r, Mathf.Max(g, b)) : 1f;
            return new Color(r * more, g * more, b * more);
        }
        #endregion

        #region Drawing
        private int Add(Vector3 position, int side, int light, float u, float v, int tile)
        {
            Color color = Color.white;
            if (light < Full)
            {
                color = Mix(curve[light & 63], curve[light >> 6 & 63], tones != null ? VbGlow.At(tones, position) : day) * hollows[light >> 18];
                color *= shades[side];
            }
            else if (light > Full)
                color *= shades[side];
            return Add(position, side, color, u, v, tile);
        }

        private int Add(Vector3 position, int side, Color color, float u, float v, int tile)
        {
            if (count == vertices.Length)
                Array.Resize(ref vertices, count * 2);
            vertices[count] = new Vertex
            {
                position = position * VbWorld.Cell,
                nx = (sbyte)(side == 0 ? 127 : side == 1 ? -127 : 0),
                ny = (sbyte)(side == 2 ? 127 : side == 3 ? -127 : 0),
                nz = (sbyte)(side == 4 ? 127 : side == 5 ? -127 : 0),
                r = (ushort)(color.r * 65535f),
                g = (ushort)(color.g * 65535f),
                b = (ushort)(color.b * 65535f),
                a = 65535,
                uv = new Vector3(u, v, tile)
            };
            return count++;
        }

        /// <summary>The sides of the cells that were dug out of the map in one chunk.</summary>
        internal void Pit(VbPit.Mate mate, VbPit.Pocket pocket, Color light, Color[] tones)
        {
            Begin();
            at = pocket.at;
            Vector3 start = (Vector3)(at * VbChunk.Size) * VbWorld.Cell;
            Span<Color> corners = stackalloc Color[4];
            for (int index = 0; index < VbChunk.Cells; index++)
            {
                if (pocket.faces[index] == null)
                    continue;
                Vector3Int cell = pocket.CellOf(index);
                int lit = -1;
                foreach (VbPit.Piece piece in pocket.faces[index])
                {
                    int axis = piece.side >> 1, u = (axis + 1) % 3, v = (axis + 2) % 3, side = piece.side ^ 1, tile = VbTiles.Face(piece.block == VbData.Glass ? VbData.Snow : piece.block, 0, side);
                    if (lit != piece.side)
                    {
                        lit = piece.side;
                        for (int i = 0; i < 4; i++)
                        {
                            Vector3Int a = default, b = default;
                            a[u] = (i & 1) * 2 - 1;
                            b[v] = (i & 2) - 1;
                            Vector3 level = mate.Corner(cell, a, b) * 4f;
                            if (tones != null)
                            {
                                Vector3 place = cell - at * VbChunk.Size + Vector3.one * 0.5f;
                                place[axis] += (piece.side & 1) == 0 ? 0.5f : -0.5f;
                                place[u] += a[u] * 0.5f;
                                place[v] += b[v] * 0.5f;
                                light = VbGlow.At(tones, place);
                            }
                            corners[i] = Mix(curve[(int)level.x], curve[(int)level.y], light) * hollows[(int)level.z >> 2] * shades[side];
                        }
                    }
                    // A bit too big, so that no light shines through between two pieces. What is drawn of the map is a few millimeters next to what is solid
                    VbPit.Corners(piece, 0.0006f, true, out Vector3 p0, out Vector3 p1, out Vector3 p2, out Vector3 p3);
                    int first = Put(p0, corners);
                    Put(p1, corners);
                    Put(p2, corners);
                    Put(p3, corners);
                    Triangle(0, first, first + 1, first + 2);
                    Triangle(0, first, first + 2, first + 3);
                    VbPit.Corners(piece, 0f, false, out p0, out p1, out p2, out p3);
                    shapes[Mathf.Max(0, kinds[piece.block] - 1)].Quad(p0 - start, p1 - start, p2 - start, p3 - start);

                    int Put(Vector3 point, Span<Color> lights)
                    {
                        float x = Mathf.Clamp01(point[u] / VbWorld.Cell - cell[u]), y = Mathf.Clamp01(point[v] / VbWorld.Cell - cell[v]);
                        Color color = Color.Lerp(Color.Lerp(lights[0], lights[1], x), Color.Lerp(lights[2], lights[3], x), y);
                        Vector3 place = (point - start) / VbWorld.Cell;
                        return Add(place, side, color, place[along[axis]], place[upward[axis]], tile);
                    }
                }
            }
            Seal();
        }

        /// <summary>Cracks on a piece of the map, three corners for each triangle.</summary>
        public void Cover(Vector3[] cover, Vector3Int cell, int tile)
        {
            Vector3 middle = VbWorld.Middle(cell);
            for (int i = 0; i + 2 < cover.Length; i += 3)
            {
                Vector3 normal = Vector3.Cross(cover[i + 1] - cover[i], cover[i + 2] - cover[i]).normalized;
                int axis = Mathf.Abs(normal.y) >= Mathf.Abs(normal.x) && Mathf.Abs(normal.y) >= Mathf.Abs(normal.z) ? 1 : Mathf.Abs(normal.x) > Mathf.Abs(normal.z) ? 0 : 2;
                int first = count;
                for (int k = 0; k < 3; k++)
                {
                    Vector3 place = (cover[i + k] + normal * 0.004f - middle) / VbWorld.Cell;
                    Add(place, 2, Color.white, place[along[axis]] + 0.5f, place[upward[axis]] + 0.5f, tile);
                }
                Triangle(3, first, first + 1, first + 2);
            }
        }

        private void Triangle(int part, int a, int b, int c)
        {
            int[] list = triangles[part];
            if (used[part] + 3 > list.Length)
                Array.Resize(ref triangles[part], list.Length * 2);
            list = triangles[part];
            list[used[part]++] = a;
            list[used[part]++] = b;
            list[used[part]++] = c;
        }

        /// <summary>A flat quad on one side. The corners go around it: start, along, both, up.</summary>
        private void Quad(int part, int side, int a, int b, int c, int d, bool other)
        {
            bool turn = side < 4 == ((side & 1) == 0);
            if (!other)
            {
                Face(a, b, c);
                Face(a, c, d);
            }
            else
            {
                Face(a, b, d);
                Face(b, c, d);
            }

            void Face(int first, int second, int third)
            {
                if (turn)
                    Triangle(part, first, third, second);
                else
                    Triangle(part, first, second, third);
            }
        }

        private static Vector3 Point(int axis, float plane, float u, float v)
        {
            Vector3 point = default;
            point[axis] = plane;
            point[along[axis]] = u;
            point[upward[axis]] = v;
            return point;
        }

        private void Faces()
        {
            const int size = VbChunk.Size;
            for (int side = 0; side < 6; side++)
            {
                int axis = side >> 1, out1 = (side & 1) == 0 ? steps[axis] : -steps[axis], uStep = steps[along[axis]], vStep = steps[upward[axis]], layers = Showing(side, opaques);
                for (int layer = 0; layer < size; layer++)
                {
                    if ((layers >> layer & 1) == 0)
                        continue;
                    bool any = false;
                    int plane = layer + ((side & 1) == 0 ? 1 : 0);
                    for (int v = 0; v < size; v++)
                        for (int u = 0; u < size; u++)
                        {
                            if (!Shows(axis, layer, u, v))
                                continue;
                            int cell = At(0, 0, 0) + layer * steps[axis] + u * uStep + v * vStep, open = cell + out1;
                            byte block = (byte)cells[cell];
                            if (block == (byte)cells[open] && !leafy[block])
                                continue;
                            int tile = VbTiles.Face(block, cells[cell] >> 8, side), c0 = Full, c1 = Full, c2 = Full, c3 = Full;
                            if (lamps8[cells[cell]] == 0)
                            {
                                c0 = Corner(open, -uStep, -vStep);
                                c1 = Corner(open, uStep, -vStep);
                                c2 = Corner(open, uStep, vStep);
                                c3 = Corner(open, -uStep, vStep);
                            }
                            if (c0 == c1 && c1 == c2 && c2 == c3)
                            {
                                mask[u + v * size] = (ulong)(uint)(tile + 1) | (ulong)partOf[block] << 12 | (ulong)(uint)c0 << 16;
                                any = true;
                                continue;
                            }
                            int a = Add(Point(axis, plane, u, v), side, c0, u, v, tile), b = Add(Point(axis, plane, u + 1, v), side, c1, u + 1, v, tile);
                            int c = Add(Point(axis, plane, u + 1, v + 1), side, c2, u + 1, v + 1, tile), d = Add(Point(axis, plane, u, v + 1), side, c3, u, v + 1, tile);
                            Quad(partOf[block], side, a, b, c, d, vertices[a].g + vertices[c].g < vertices[b].g + vertices[d].g);
                        }
                    if (!any)
                        continue;
                    for (int v = 0; v < size; v++)
                        for (int u = 0; u < size;)
                        {
                            ulong key = mask[u + v * size];
                            if (key == 0)
                            {
                                u++;
                                continue;
                            }
                            Grow(key, u, v, out int wide, out int high);
                            int tile = (int)(key & 4095) - 1, light = (int)(key >> 16);
                            int a = Add(Point(axis, plane, u, v), side, light, u, v, tile), b = Add(Point(axis, plane, u + wide, v), side, light, u + wide, v, tile);
                            int c = Add(Point(axis, plane, u + wide, v + high), side, light, u + wide, v + high, tile), d = Add(Point(axis, plane, u, v + high), side, light, u, v + high, tile);
                            Quad((int)(key >> 12 & 15), side, a, b, c, d, false);
                            u += wide;
                        }
                }
            }
        }

        private bool Shows(int axis, int layer, int u, int v)
        {
            const int size = VbChunk.Size;
            return (axis == 0 ? shows[v + size * u] >> layer & 1 : axis == 1 ? shows[layer + size * v] >> u & 1 : shows[v + size * layer] >> u & 1) != 0;
        }

        /// <summary>Finds the biggest rectangle with the same key from here, and takes it out of the mask.</summary>
        private void Grow(ulong key, int u, int v, out int wide, out int high)
        {
            const int size = VbChunk.Size;
            for (wide = 1; u + wide < size && mask[u + wide + v * size] == key;)
                wide++;
            for (high = 1; v + high < size; high++)
                for (int i = 0; i < wide; i++)
                    if (mask[u + i + (v + high) * size] != key)
                        goto done;
            done:
            for (int j = 0; j < high; j++)
                Array.Clear(mask, u + (v + j) * size, wide);
        }

        private void Others(VbChunk middle)
        {
            for (int i = 0; i < VbChunk.Cells; i++)
            {
                byte block = (byte)middle.cells[i];
                if (block == 0 || cube[block])
                    continue;
                Vector3 place = new Vector3(i & 15, i >> 4 & 15, i >> 8);
                int cell = At(i & 15, i >> 4 & 15, i >> 8);
                ushort value = cells[cell];
                if (fluid[(byte)value])
                    Pool((byte)value, cell, place);
                else if (value != 0 && !cube[(byte)value])
                {
                    spot = cell;
                    Shape(value, place, Here(cell), -1, kinds[block] == 0 ? null : shapes[kinds[block] - 1]);
                }
            }
        }

        private float Height(int cell, byte block)
        {
            if ((byte)cells[cell + Wide] == block)
                return 1f;
            int far = cells[cell] >> 8;
            return far == 7 ? 0.95f : 0.88f - far * 0.12f;
        }

        private float CornerHeight(int cell, byte block, int a, int b)
        {
            float sum = 0f;
            int found = 0;
            for (int i = 0; i < 4; i++)
            {
                int near = cell + ((i & 1) != 0 ? a : 0) + ((i & 2) != 0 ? b : 0);
                if ((byte)cells[near] != block)
                    continue;
                float high = Height(near, block);
                if (high == 1f)
                    return 1f;
                sum += high;
                found++;
            }
            return sum / found;
        }

        private void Pool(byte block, int cell, Vector3 place)
        {
            bool hot = block == VbData.Magma;
            int part = hot ? 1 : 2, tile = VbTiles.Face(block, 0, 2), x = steps[0], z = steps[2];
            // Same way around as a quad on top: start, along x, both, along z
            float h0 = CornerHeight(cell, block, -x, -z), h1 = CornerHeight(cell, block, x, -z), h2 = CornerHeight(cell, block, x, z), h3 = CornerHeight(cell, block, -x, z);
            int l0 = hot ? Full : Here(cell), l1 = l0, l2 = l0, l3 = l0;
            if (!hot)
            {
                const int noHollow = (1 << 18) - 1;
                l0 = Corner(cell, -x, -z) & noHollow;
                l1 = Corner(cell, x, -z) & noHollow;
                l2 = Corner(cell, x, z) & noHollow;
                l3 = Corner(cell, -x, z) & noHollow;
            }
            float u = place.x, w = place.z;
            if ((byte)cells[cell + Wide] != block)
            {
                int a = Add(place + new Vector3(0f, h0, 0f), 2, l0, u, w, tile), b = Add(place + new Vector3(1f, h1, 0f), 2, l1, u + 1f, w, tile);
                int c = Add(place + new Vector3(1f, h2, 1f), 2, l2, u + 1f, w + 1f, tile), d = Add(place + new Vector3(0f, h3, 1f), 2, l3, u, w + 1f, tile);
                Quad(part, 2, a, b, c, d, false);
                if (!hot)
                    Quad(part, 3, a, b, c, d, false);
            }
            for (int side = 0; side < 6; side++)
            {
                if (side == 2)
                    continue;
                byte next = (byte)cells[cell + around[side]];
                if (next == block || opaque[next])
                    continue;
                if (side == 3)
                {
                    int a = Add(place, 3, l0, u, w, tile), b = Add(place + new Vector3(1f, 0f, 0f), 3, l1, u + 1f, w, tile), c = Add(place + new Vector3(1f, 0f, 1f), 3, l2, u + 1f, w + 1f, tile), d = Add(place + new Vector3(0f, 0f, 1f), 3, l3, u, w + 1f, tile);
                    Quad(part, 3, a, b, c, d, false);
                    continue;
                }
                int axis = side >> 1;
                float plane = (side & 1) == 0 ? 1f : 0f, start = place[along[axis]];
                float low = side == 0 ? h1 : side == 1 ? h0 : side == 4 ? h3 : h0, high = side == 0 ? h2 : side == 1 ? h3 : side == 4 ? h2 : h1;
                int first = side == 0 ? l1 : side == 1 ? l0 : side == 4 ? l3 : l0, second = side == 0 ? l2 : side == 1 ? l3 : side == 4 ? l2 : l1;
                int e = Add(place + Point(axis, plane, 0f, 0f), side, first, start, place.y, tile), f = Add(place + Point(axis, plane, 1f, 0f), side, second, start + 1f, place.y, tile);
                int g = Add(place + Point(axis, plane, 1f, high), side, second, start + 1f, place.y + high, tile), h = Add(place + Point(axis, plane, 0f, low), side, first, start, place.y + low, tile);
                Quad(part, side, e, f, g, h, false);
            }
        }

        /// <summary>A block on its own around the origin, for hands, drops and cracks.</summary>
        public void Model(ushort value, int tile = -1)
        {
            VbBlock block = VbData.Blocks[VbWorld.Block(value)];
            Vector3 place = Vector3.one * -0.5f;
            int light = tile >= 0 || block.Light(VbWorld.Meta(value)) > 0 ? Full : Full + 1;
            spot = -1;
            row = block.joins && tile < 0 ? value : (ushort)0;
            if (cube[block.id] || fluid[block.id])
                Box(Matrix4x4.Translate(place), Vector3.zero, Vector3.one, light, side => tile >= 0 ? tile : VbTiles.Face(block.id, VbWorld.Meta(value), side), tile >= 0 ? 3 : partOf[block.id]);
            else
                Shape(value, place, light, tile, null);
        }

        /// <summary>Like Model, but a bed is both of its halves, half as big.</summary>
        public void Whole(ushort value)
        {
            VbBlock block = VbData.Blocks[VbWorld.Block(value)];
            if (block.pair == null || block.shape != VbShape.Model)
            {
                Model(value);
                return;
            }
            (Vector3Int other, ushort half) = block.pair(Vector3Int.zero, value);
            Vector3 off = (Vector3)other * 0.5f;
            int first = count;
            Model(value);
            int middle = count;
            Model(half);
            for (int i = first; i < count; i++)
                vertices[i].position = (vertices[i].position / VbWorld.Cell + (i < middle ? -off : off) + Vector3.up * 0.22f) * (0.55f * VbWorld.Cell);
        }

        public void Boxes(VbPart[] parts)
        {
            foreach (VbPart part in parts)
                Part(part, Vector3.one * -0.5f, Full + 1, -1, null);
        }

        private void Shape(ushort value, Vector3 place, int light, int tile, Surface solid)
        {
            int meta = value >> 8, part = tile >= 0 ? 3 : 0;
            Matrix4x4 turned = Matrix4x4.Translate(place + Vector3.one * 0.5f) * Matrix4x4.Rotate(Quaternion.Euler(0f, (meta & 3) * 90f, 0f)) * Matrix4x4.Translate(Vector3.one * -0.5f);
            Vector3Int hold = meta >= 1 && meta <= 6 ? VbWorld.Sides[meta - 1] : Vector3Int.down;
            int Or(int usual) => tile >= 0 ? tile : usual;
            switch (VbData.Blocks[(byte)value].shape)
            {
                case VbShape.Door:
                    bool open = (meta & 4) != 0;
                    Box(turned, Vector3.zero, open ? new Vector3(0.1875f, 1f, 1f) : new Vector3(1f, 1f, 0.1875f), light, side => Or(VbTiles.Face((byte)value, meta, side)), tile >= 0 ? 3 : 4, solid);
                    break;
                case VbShape.Model:
                    near ??= Near;
                    foreach (VbPart box in VbData.Blocks[(byte)value].look(meta, near))
                        Part(box, place, light, tile, solid);
                    break;
                case VbShape.Slab:
                    Box(turned, Vector3.zero, new Vector3(1f, 0.3125f, 1f), light, side => Or(VbTiles.Face((byte)value, meta, side)), part, solid);
                    break;
                case VbShape.Torch:
                    Matrix4x4 stand = hold.y != 0
                        ? Matrix4x4.Translate(place + new Vector3(0.5f, 0f, 0.5f))
                        : Matrix4x4.TRS(place + new Vector3(0.5f, 0.2f, 0.5f) + (Vector3)hold * 0.46f, Quaternion.FromToRotation(Vector3.up, Vector3.up - (Vector3)hold * 0.45f), Vector3.one);
                    // The stick is the two middle columns of its tile, and its top three pixels glow
                    stand *= Matrix4x4.Translate(new Vector3(-0.5f, 0f, -0.5f));
                    Box(stand, new Vector3(0.4375f, 0f, 0.4375f), new Vector3(0.5625f, 0.4375f, 0.5625f), light, _ => Or(VbTiles.TorchStick), part);
                    Box(stand, new Vector3(0.4375f, 0.4375f, 0.4375f), new Vector3(0.5625f, 0.625f, 0.5625f), tile >= 0 ? light : Full, _ => Or(VbTiles.TorchStick), part);
                    break;
                case VbShape.Ladder:
                    Matrix4x4 lean = Matrix4x4.TRS(place + Vector3.one * 0.5f, Quaternion.LookRotation(hold.y != 0 ? Vector3.forward : (Vector3)hold), Vector3.one);
                    for (int i = -1; i <= 1; i += 2)
                        Box(lean, new Vector3(i * 0.34f - 0.055f, -0.5f, 0.36f), new Vector3(i * 0.34f + 0.055f, 0.5f, 0.47f), light, _ => Or(VbTiles.Bark), part);
                    for (int i = -1; i <= 1; i++)
                        Box(lean, new Vector3(-0.42f, i * 0.333f - 0.04f, 0.34f), new Vector3(0.42f, i * 0.333f + 0.04f, 0.42f), light, _ => Or(VbTiles.Planks), part);
                    break;
            }
        }

        private int spot;
        private VbNear near;

        private ushort row;

        private ushort Near(int x, int y, int z) => spot < 0 ? y == 0 && z == 0 ? row : (ushort)0 : cells[spot + x + Wide * (y + Wide * z)];

        private void Part(VbPart box, Vector3 place, int light, int tile, Surface solid)
        {
            Vector3 half = new Vector3(0.5f, 0.5f, 0.5f), pivot = box.pivot / 16f, from = box.from / 16f, to = box.to / 16f;
            Vector3 Turn(Vector3 point) => place + half + box.whole * (pivot + box.turn * (point - pivot) - half);
            Quaternion turn = box.whole * box.turn;
            if (box.glow && light != Full)
                light = Full;
            for (int side = 0; side < 6; side++)
            {
                int axis = side >> 1, u = along[axis], v = upward[axis];
                int layer = box.tiles.Length == 0 ? -1 : box.tiles.Length == 1 ? box.tiles[0] : box.tiles[side];
                if (from[u] == to[u] || from[v] == to[v])
                    continue;
                float plane = (side & 1) == 0 ? to[axis] : from[axis];
                Vector3 a = Turn(Point(axis, plane, from[u], from[v])), b = Turn(Point(axis, plane, to[u], from[v])), c = Turn(Point(axis, plane, to[u], to[v])), d = Turn(Point(axis, plane, from[u], to[v]));
                if (layer >= 0)
                {
                    // Left is the left of whoever looks at that side
                    bool mirrored = side == 1 || side == 4;
                    float left = mirrored ? 1f - to[u] : from[u], right = mirrored ? 1f - from[u] : to[u], low = from[v], high = to[v];
                    if (box.uv != null && box.uv[side] != default)
                    {
                        Vector4 cut = box.uv[side] / 16f;
                        left = cut.x;
                        right = cut.z;
                        high = 1f - cut.y;
                        low = 1f - cut.w;
                    }
                    if (box.clear)
                    {
                        // The pictures repeat, so an edge right on the border shows a line of the other side
                        float thin = (right - left) * 0.002f, flat = (high - low) * 0.002f;
                        left += thin;
                        right -= thin;
                        low += flat;
                        high -= flat;
                    }
                    if (mirrored)
                        (left, right) = (right, left);
                    Vector3 out1 = turn * (Vector3)VbWorld.Sides[side];
                    int most = Mathf.Abs(out1.y) >= Mathf.Abs(out1.x) && Mathf.Abs(out1.y) >= Mathf.Abs(out1.z) ? 1 : Mathf.Abs(out1.x) > Mathf.Abs(out1.z) ? 0 : 2, seen = box.even ? 2 : most * 2 + (out1[most] > 0f ? 0 : 1);
                    int first = Add(a, seen, light, left, low, tile >= 0 ? tile : layer);
                    Add(b, seen, light, right, low, tile >= 0 ? tile : layer);
                    Add(c, seen, light, right, high, tile >= 0 ? tile : layer);
                    Add(d, seen, light, left, high, tile >= 0 ? tile : layer);
                    Quad(tile < 0 && box.flows ? 2 : tile >= 0 || box.blend ? 3 : box.clear ? 4 : 0, side, first, first + 1, first + 2, first + 3, false);
                }
                if (solid == null || box.soft)
                    continue;
                if (side < 4 == ((side & 1) == 0))
                    solid.Quad(a * VbWorld.Cell, d * VbWorld.Cell, c * VbWorld.Cell, b * VbWorld.Cell);
                else
                    solid.Quad(a * VbWorld.Cell, b * VbWorld.Cell, c * VbWorld.Cell, d * VbWorld.Cell);
            }
        }

        /// <summary>A block as a picture for the bag, seen from the front right and above.</summary>
        internal Color32[] Picture(ushort value)
        {
            const int wide = 64;
            Color32[] picture = new Color32[wide * wide];
            float[] depth = new float[wide * wide];
            Array.Fill(depth, float.MinValue);
            Begin();
            Whole(value);
            for (int part = 0; part < Parts; part++)
                for (int i = 0; i < used[part]; i += 3)
                {
                    Vertex a = vertices[triangles[part][i]], b = vertices[triangles[part][i + 1]], c = vertices[triangles[part][i + 2]];
                    Vector3 p = See(a), q = See(b), r = See(c);
                    float area = (q.x - p.x) * (r.y - p.y) - (q.y - p.y) * (r.x - p.x);
                    if (area > -0.01f)
                        continue;
                    int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(p.x, q.x, r.x))), x1 = Mathf.Min(wide - 1, Mathf.CeilToInt(Mathf.Max(p.x, q.x, r.x)));
                    int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(p.y, q.y, r.y))), y1 = Mathf.Min(wide - 1, Mathf.CeilToInt(Mathf.Max(p.y, q.y, r.y)));
                    Color32[] tile = VbTiles.Pixels((int)a.uv.z);
                    float bright = a.ny > 64 ? 1f : a.nz != 0 ? 0.8f : a.g == 65535 ? 1f : 0.6f;
                    for (int y = y0; y <= y1; y++)
                        for (int x = x0; x <= x1; x++)
                        {
                            float px = x + 0.5f, py = y + 0.5f;
                            float wb = ((px - p.x) * (r.y - p.y) - (py - p.y) * (r.x - p.x)) / area, wc = ((q.x - p.x) * (py - p.y) - (q.y - p.y) * (px - p.x)) / area, wa = 1f - wb - wc;
                            if (wa < 0f || wb < 0f || wc < 0f)
                                continue;
                            float far = wa * p.z + wb * q.z + wc * r.z;
                            int at = y * wide + x;
                            if (far <= depth[at])
                                continue;
                            float u = wa * a.uv.x + wb * b.uv.x + wc * c.uv.x, v = wa * a.uv.y + wb * b.uv.y + wc * c.uv.y;
                            Color32 color = tile[((int)Mathf.Floor(v * VbTiles.Size) & 15) * VbTiles.Size + ((int)Mathf.Floor(u * VbTiles.Size) & 15)];
                            if (color.a < 16)
                                continue;
                            depth[at] = far;
                            picture[at] = new Color32((byte)(color.r * bright), (byte)(color.g * bright), (byte)(color.b * bright), color.a);
                        }
                }
            return picture;

            static Vector3 See(Vertex corner)
            {
                Vector3 at = corner.position / VbWorld.Cell;
                return new Vector3(32f + (at.x + at.z) * 32f, 32f + at.y * 32f + (at.z - at.x) * 16f, at.x - at.z + at.y);
            }
        }

        private void Box(Matrix4x4 matrix, Vector3 from, Vector3 to, int light, Func<int, int> tile, int part, Surface solid = null)
        {
            for (int side = 0; side < 6; side++)
            {
                int axis = side >> 1, u = along[axis], v = upward[axis];
                float plane = (side & 1) == 0 ? to[axis] : from[axis];
                Vector3 a = matrix.MultiplyPoint3x4(Point(axis, plane, from[u], from[v])), b = matrix.MultiplyPoint3x4(Point(axis, plane, to[u], from[v])), c = matrix.MultiplyPoint3x4(Point(axis, plane, to[u], to[v])), d = matrix.MultiplyPoint3x4(Point(axis, plane, from[u], to[v]));
                float u0 = from[u], u1 = to[u], v0 = from[v], v1 = to[v];
                int layer = tile(side);
                Quad(part, side, Add(a, side, light, u0, v0, layer), Add(b, side, light, u1, v0, layer), Add(c, side, light, u1, v1, layer), Add(d, side, light, u0, v1, layer), false);
                if (solid == null)
                    continue;
                if (side < 4 == ((side & 1) == 0))
                    solid.Quad(a * VbWorld.Cell, d * VbWorld.Cell, c * VbWorld.Cell, b * VbWorld.Cell);
                else
                    solid.Quad(a * VbWorld.Cell, b * VbWorld.Cell, c * VbWorld.Cell, d * VbWorld.Cell);
            }
        }

        internal int Count => count;

        /// <summary>Gives a flat picture a thickness of one pixel. The hand holds it at the grip, in pixels from the bottom left.</summary>
        public void CutOut(Color32[] pixels, int tile, Quaternion turn, Vector2 grip)
        {
            const int size = VbTiles.Size;
            const float thick = 0.5f / size;
            // The pictures of tools go from the handle at the bottom left to the head at the top right
            Matrix4x4 matrix = Matrix4x4.Scale(Vector3.one / VbWorld.Cell) * Matrix4x4.Rotate(turn) * Matrix4x4.Translate(-grip / size);
            bool[] taken = new bool[size * size];
            bool Filled(int x, int y) => x >= 0 && y >= 0 && x < size && y < size && pixels[y * size + x].a > 127;
            void Piece(int side, float x0, float y0, float z0, float x1, float y1, float z1, Vector4 uv)
            {
                int axis = side >> 1;
                Vector3 from = new Vector3(x0, y0, z0), to = new Vector3(x1, y1, z1);
                float plane = from[axis];
                int u = along[axis], v = upward[axis];
                Vector3 P(float a, float b) => matrix.MultiplyPoint3x4(Point(axis, plane, a, b));
                // Uv has to follow x and y of the picture, whichever way the side runs
                Vector2 Uv(float a, float b) => axis == 0 ? new Vector2(uv.x, b) : axis == 1 ? new Vector2(a, uv.y) : new Vector2(a, b);
                int Put(float a, float b) => Add(P(a, b), side, Full + 1, Uv(a, b).x, Uv(a, b).y, tile);
                Quad(0, side, Put(from[u], from[v]), Put(to[u], from[v]), Put(to[u], to[v]), Put(from[u], to[v]), false);
            }

            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    if (!Filled(x, y) || taken[y * size + x])
                        continue;
                    int wide = 1, high = 1;
                    while (Filled(x + wide, y) && !taken[y * size + x + wide])
                        wide++;
                    for (bool more = true; more; )
                    {
                        for (int i = 0; i < wide && more; i++)
                            more = Filled(x + i, y + high) && !taken[(y + high) * size + x + i];
                        if (more)
                            high++;
                    }
                    for (int j = 0; j < high; j++)
                        for (int i = 0; i < wide; i++)
                            taken[(y + j) * size + x + i] = true;
                    Piece(4, (float)x / size, (float)y / size, thick, (float)(x + wide) / size, (float)(y + high) / size, thick, default);
                    Piece(5, (float)x / size, (float)y / size, -thick, (float)(x + wide) / size, (float)(y + high) / size, -thick, default);
                }
            for (int line = 0; line < size; line++)
                for (int side = 0; side < 4; side++)
                    for (int i = 0; i < size; i++)
                    {
                        int start = i;
                        while (i < size && Edge(i))
                            i++;
                        if (i == start)
                            continue;
                        float a = (float)start / size, b = (float)i / size, plane = (line + ((side & 1) == 0 ? 1f : 0f)) / size, middle = (line + 0.5f) / size;
                        if (side < 2)
                            Piece(side, plane, a, -thick, plane, b, thick, new Vector4(middle, 0f));
                        else
                            Piece(side, a, plane, -thick, b, plane, thick, new Vector4(0f, middle));

                        bool Edge(int step)
                        {
                            int x = side < 2 ? line : step, y = side < 2 ? step : line;
                            return Filled(x, y) && !Filled(x + VbWorld.Sides[side].x, y + VbWorld.Sides[side].y);
                        }
                    }
        }

        private void Walls()
        {
            const int size = VbChunk.Size;
            for (int side = 0; side < 6; side++)
            {
                int axis = side >> 1, uStep = steps[along[axis]], vStep = steps[upward[axis]], layers = Showing(side, cubes);
                bool turn = side < 4 == ((side & 1) == 0);
                for (int layer = 0; layer < size; layer++)
                {
                    if ((layers >> layer & 1) == 0)
                        continue;
                    for (int v = 0; v < size; v++)
                        for (int u = 0; u < size; u++)
                            if (Shows(axis, layer, u, v))
                                mask[u + v * size] = kinds[(byte)cells[At(0, 0, 0) + layer * steps[axis] + u * uStep + v * vStep]];
                    float plane = layer + ((side & 1) == 0 ? 1 : 0);
                    for (int v = 0; v < size; v++)
                        for (int u = 0; u < size;)
                        {
                            ulong key = mask[u + v * size];
                            if (key == 0)
                            {
                                u++;
                                continue;
                            }
                            Grow(key, u, v, out int wide, out int high);
                            Vector3 a = Point(axis, plane, u, v) * VbWorld.Cell, b = Point(axis, plane, u + wide, v) * VbWorld.Cell, c = Point(axis, plane, u + wide, v + high) * VbWorld.Cell, d = Point(axis, plane, u, v + high) * VbWorld.Cell;
                            if (turn)
                                shapes[key - 1].Quad(a, d, c, b);
                            else
                                shapes[key - 1].Quad(a, b, c, d);
                            u += wide;
                        }
                }
            }
        }

        /// <summary>Puts it into a mesh. Gives back which parts it has, one bit each.</summary>
        public int Upload(Mesh mesh)
        {
            const MeshUpdateFlags quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;
            int all = 0, parts = 0, sets = 0;
            for (int part = 0; part < Parts; part++)
                all += used[part];
            if (joined.Length < all)
                joined = new int[all * 2];
            mesh.Clear();
            mesh.SetVertexBufferParams(count, layout);
            mesh.SetVertexBufferData(vertices, 0, 0, count, 0, quiet);
            mesh.SetIndexBufferParams(all, IndexFormat.UInt32);
            for (int part = 0, to = 0; part < Parts; to += used[part++])
                Array.Copy(triangles[part], 0, joined, to, used[part]);
            mesh.SetIndexBufferData(joined, 0, 0, all, quiet);
            for (int part = 0; part < Parts; part++)
                if (used[part] > 0)
                {
                    parts |= 1 << part;
                    sets++;
                }
            mesh.subMeshCount = sets;
            for (int part = 0, to = 0, set = 0; part < Parts; to += used[part++])
                if (used[part] > 0)
                    mesh.SetSubMesh(set++, new SubMeshDescriptor(to, used[part]), quiet);
            float wide = VbChunk.Size * VbWorld.Cell;
            mesh.bounds = new Bounds(Vector3.one * (wide * 0.5f), Vector3.one * (wide + 0.3f));
            return parts;
        }
        #endregion
    }
}
