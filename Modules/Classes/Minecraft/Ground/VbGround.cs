/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Ground/VbGround.cs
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

using iiMenu.Modules.Classes.Minecraft.Blocks;
using iiMenu.Modules.Classes.Toys;
using iiMenu.Core;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Minecraft.Ground
{
    /// <summary>Digs into the game's own map. Cells are cut out of copies of its meshes and colliders, and what is behind them gets block faces. Everything is put back when Minecraft is turned off.</summary>
    public static class VbGround
    {
        /// <summary>Milliseconds it may take on the main thread in one frame.</summary>
        public static float Budget = 0.7f;
        private const float Around = VbShell.Reach + 1f;

        /// <summary>A solid object of the map.</summary>
        private sealed class Site
        {
            public Collider collider;
            public Bounds bounds;
            public VbSource source;
            /// <summary>Null when they are the same as in the shell.</summary>
            public Vector3[] corners;
            public Mesh.MeshDataArray data;
            public bool reading;
            public Matrix4x4 matrix;
            public VbSolid solid;
            public bool known;
        }

        /// <summary>A drawn mesh of the map and everyone who uses it.</summary>
        private sealed class Drawn
        {
            public Mesh mesh;
            public Matrix4x4 matrix;
            public readonly List<MeshFilter> users = new List<MeshFilter>();
            public readonly List<Bounds> bounds = new List<Bounds>();
            public VbSkin skin;
            /// <summary>Whose baked light each part of the mesh has, and where in the picture.</summary>
            public readonly List<(MeshRenderer user, int first, int count)> lit = new List<(MeshRenderer, int, int)>();
            public Vector4 place = new Vector4(1f, 1f, 0f, 0f);
            public VbPaper[] papers;
        }

        /// <summary>The walls of the dug cells of one chunk.</summary>
        private sealed class Wall
        {
            public GameObject body;
            public MeshFilter look;
            /// <summary>What is seen, and what will be.</summary>
            public Mesh mesh, later;
            public ulong hash;
            public readonly MeshCollider[] solids = new MeshCollider[3];
            public readonly Mesh[] shapes = new Mesh[3], next = new Mesh[3];
            public readonly ulong[] shapeHashes = new ulong[3];
        }

        public struct Answer
        {
            /// <summary>What the map is made of there, 0 for nothing that can be dug.</summary>
            public byte block;
            /// <summary>Its surface, for the cracks.</summary>
            public Vector3[] cover;
        }

        private enum State { Idle, Choosing, Gathering, Working, Preparing, Baking, Staging }

        private static readonly List<Site> sites = new List<Site>();
        private static readonly List<Drawn> drawn = new List<Drawn>();
        private static readonly Dictionary<Mesh, Drawn> batches = new Dictionary<Mesh, Drawn>();
        private static readonly Dictionary<(string, Vector3Int, Vector3Int), VbSource> sources = new Dictionary<(string, Vector3Int, Vector3Int), VbSource>();
        private static readonly Stack<Transform> walk = new Stack<Transform>();
        private static readonly HashSet<int> walked = new HashSet<int>();
        private static readonly HashSet<GameObject> zoneRoots = new HashSet<GameObject>();
        private static readonly List<Component> parts = new List<Component>();
        private static readonly Dictionary<Type, int> kinds = new Dictionary<Type, int>();

        private static readonly Dictionary<Vector3Int, Answer> answers = new Dictionary<Vector3Int, Answer>();
        private static readonly List<Vector3Int> asked = new List<Vector3Int>(), dig = new List<Vector3Int>();
        private static readonly List<(Vector3 center, float reach)> blasts = new List<(Vector3, float)>();
        /// <summary>Dug on the host, but still to be seen until the next job is done. The block is 0 when no blast did it.</summary>
        private static readonly List<(Vector3Int cell, byte block, float reach)> blown = new List<(Vector3Int, byte, float)>();
        // A big blast is worth a few frames: first its cells are opened, and when the hole is there, what stood on it falls
        private static readonly Queue<(Vector3Int cell, byte block, float reach)> opening = new Queue<(Vector3Int, byte, float)>(), falling = new Queue<(Vector3Int, byte, float)>();
        private static readonly Dictionary<Vector3Int, Wall> walls = new Dictionary<Vector3Int, Wall>();
        private static readonly HashSet<Collider> wallColliders = new HashSet<Collider>();
        private static readonly List<VbMesher> meshers = new List<VbMesher>();
        private static readonly Stopwatch clock = new Stopwatch();

        // What the other thread works on. The main thread leaves it alone until the task is done
        private static readonly List<Vector3Int> jobDig = new List<Vector3Int>(), jobAsked = new List<Vector3Int>(), jobWarm = new List<Vector3Int>(), jobFill = new List<Vector3Int>();
        private static readonly List<Site> jobSites = new List<Site>(), jobNew = new List<Site>(), jobSolids = new List<Site>();
        private static readonly List<Drawn> jobDrawn = new List<Drawn>(), jobSkins = new List<Drawn>(), jobUnpack = new List<Drawn>();
        private static readonly List<(Vector3Int cell, Answer answer)> jobAnswers = new List<(Vector3Int, Answer)>();
        private static readonly List<(Vector3 center, float reach)> jobBlasts = new List<(Vector3, float)>();
        private static readonly List<(Vector3Int cell, byte block, float reach)> jobBlown = new List<(Vector3Int, byte, float)>();
        private static readonly List<VbSkin> jobCuts = new List<VbSkin>();
        private static readonly HashSet<Vector3Int> jobChanged = new HashSet<Vector3Int>();
        /// <summary>The chunks that were dug or filled and not looked at yet, those whose faces are made again because more of the map is there, and those that only have other light.</summary>
        private static readonly HashSet<Vector3Int> dirty = new HashSet<Vector3Int>(), stale = new HashSet<Vector3Int>(), worn = new HashSet<Vector3Int>();
        private static readonly List<Vector3Int> jobDirty = new List<Vector3Int>(), jobStale = new List<Vector3Int>(), jobWorn = new List<Vector3Int>(), jobTurned = new List<Vector3Int>();
        /// <summary>The dug cells where a block came or went, or next to one.</summary>
        private static readonly HashSet<Vector3Int> turned = new HashSet<Vector3Int>();
        /// <summary>The chunks with blocks, for the other threads, and those that may be others now.</summary>
        private static readonly Dictionary<Vector3Int, VbChunk> placed = new Dictionary<Vector3Int, VbChunk>();
        private static readonly HashSet<Vector3Int> placedAnew = new HashSet<Vector3Int>();
        /// <summary>Parts of the map that were found since the first hole.</summary>
        private static readonly List<(Bounds bounds, float far, bool lit)> news = new List<(Bounds, float, bool)>(), jobNews = new List<(Bounds, float, bool)>();
        private static readonly List<Vector3Int> newStale = new List<Vector3Int>(), newRedo = new List<Vector3Int>();
        /// <summary>How many cells it takes at once when there are many, so that one job is never long.</summary>
        private static int batch = 3000;
        private static bool jobFar;
        private static float dugAt = float.NegativeInfinity;
        private static double worked;
        private static readonly HashSet<Vector3Int> wanted = new HashSet<Vector3Int>(), redo = new HashSet<Vector3Int>();
        /// <summary>Everything around these is made ready while there is nothing else to do, so the next cells open at once.</summary>
        private static readonly HashSet<Vector3Int> warm = new HashSet<Vector3Int>();
        private static List<(Vector3Int at, int turn)> holds, jobHolds, heldHolds;
        private static int holdsAt;
        private static readonly List<Vector3Int> jobGlows = new List<Vector3Int>();
        private static readonly List<Drawn> jobLit = new List<Drawn>();
        private static readonly Dictionary<(int scene, int map), VbPaper> papers = new Dictionary<(int, int), VbPaper>();
        private static readonly Dictionary<Vector3Int, VbGlow> glows = new Dictionary<Vector3Int, VbGlow>();
        private static readonly HashSet<Vector3Int> jobToned = new HashSet<Vector3Int>(), jobSkies = new HashSet<Vector3Int>();
        private static Dictionary<Vector3Int, Color[]> newTones;
        private static bool repaint, jobPaint, hurry;
        private static float nextPaper;
        private static int jobWalls, step;
        private static Color jobDay;
        private static VbPit pit;

        private static State state;
        private static Task task;
        private static bool enabled, gone;
        private static float nextZone;

        private static readonly Dictionary<Vector3Int, VbHole> holes = new Dictionary<Vector3Int, VbHole>();

        /// <summary>The dug cells of a chunk that can be seen, or null.</summary>
        internal static VbHole Hole(Vector3Int chunk) => holes.TryGetValue(chunk, out VbHole hole) ? hole : null;

        /// <summary>The light in a dug cell, like a chunk of blocks has it. False when it is not open.</summary>
        public static bool Lit(Vector3Int cell, out ushort light)
        {
            light = 0;
            if (holes.Count == 0 || !holes.TryGetValue(VbWorld.ChunkOf(cell), out VbHole hole) || !hole.Dug(VbChunk.Index(cell)))
                return false;
            light = hole.light[VbChunk.Index(cell)];
            return true;
        }

        /// <summary>True for a cell next to a dug one that is mostly ground.</summary>
        internal static bool IsWall(Vector3Int cell)
        {
            if (holes.Count == 0)
                return false;
            for (int side = 0; side < 6; side++)
                if (Hole(VbWorld.ChunkOf(cell + VbWorld.Sides[side])) is VbHole hole && (hole.opens[VbChunk.Index(cell + VbWorld.Sides[side])] & 64 << (side ^ 1)) != 0)
                    return true;
            return false;
        }

        /// <summary>The light of the map by chunk, null where it has none. Never changed, only replaced.</summary>
        public static Dictionary<Vector3Int, Color[]> Tones { get; private set; } = new Dictionary<Vector3Int, Color[]>();

        /// <summary>The light the map has in this chunk, null while it is not known. Then it is looked up.</summary>
        public static Color[] Tone(Vector3Int chunk)
        {
            if (Tones.TryGetValue(chunk, out Color[] tones))
                return tones;
            if (enabled && wanted.Count < 200)
                wanted.Add(chunk);
            return null;
        }

        private static int Waiting => dig.Count + asked.Count + blasts.Count + turned.Count + dirty.Count + stale.Count + worn.Count + news.Count + wanted.Count + redo.Count + warm.Count + opening.Count + falling.Count;
        public static bool Busy => Waiting > 0 || holds != null || repaint || state != State.Idle || walk.Count > 0;

        internal static bool Reading => walk.Count > 0;
        /// <summary>Holes near you are still to be cut, and not only lit again.</summary>
        internal static bool Digging => state != State.Idle && jobDirty.Count + jobStale.Count > 0 && Far(jobDirty.Count > 0 ? jobDirty[0] : jobStale[0]) < Near2 || Nearest(dirty, out Vector3Int chunk) && Far(chunk) < Near2 || Nearest(stale, out chunk) && Far(chunk) < Near2;

        private const float Near2 = 20f * 20f;
        private static float Far(Vector3Int chunk) => VbPit.Around(chunk, 0f).SqrDistance(Head);

        private static bool Nearest(HashSet<Vector3Int> from, out Vector3Int best)
        {
            best = default;
            float least = float.MaxValue;
            Vector3 head = Head;
            foreach (Vector3Int chunk in from)
            {
                float far = (((Vector3)chunk + Vector3.one * 0.5f) * (VbChunk.Size * VbWorld.Cell) - head).sqrMagnitude;
                if (far >= least)
                    continue;
                least = far;
                best = chunk;
            }
            return least < float.MaxValue;
        }

        #region On and off
        public static void Enable()
        {
            if (enabled)
                return;
            enabled = true;
            VbWorld.DugChanged += OnDug;
            VbWorld.Filled += OnFilled;
            VbWorld.Changed += OnChanged;
            VbWorld.Exploded += OnExploded;
            VbWorld.Cleared += PutBack;
            VbWorld.MapHas = MapHas;
            VbFire.MapBlock = cell => Ask(cell, out Answer answer) ? answer.block : -1;
            SceneManager.sceneLoaded += OnSceneLoaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
            foreach (VbChunk chunk in VbWorld.Chunks.Values)
            {
                placedAnew.Add(chunk.at);
                if (chunk.holes > 0 && chunk.x < VbRealm.Edge / VbChunk.Size)
                    dirty.Add(chunk.at);
            }
        }

        public static void Disable()
        {
            if (!enabled)
                return;
            enabled = false;
            PutBack();
            VbWorld.DugChanged -= OnDug;
            VbWorld.Filled -= OnFilled;
            VbWorld.Changed -= OnChanged;
            VbWorld.Exploded -= OnExploded;
            VbWorld.Cleared -= PutBack;
            VbWorld.MapHas = (_, __) => false;
            VbFire.MapBlock = _ => 0;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            sites.Clear();
            drawn.Clear();
            batches.Clear();
            sources.Clear();
            walk.Clear();
            walked.Clear();
            zoneRoots.Clear();
            answers.Clear();
            asked.Clear();
            meshers.Clear();
            scenery.Clear();
            wanted.Clear();
            redo.Clear();
            warm.Clear();
            news.Clear();
            glows.Clear();
            foreach (VbPaper paper in papers.Values)
                paper.Free();
            papers.Clear();
            Tones = new Dictionary<Vector3Int, Color[]>();
            repaint = false;
            pit = null;
            holds = heldHolds = null;
        }

        /// <summary>Makes the map whole again.</summary>
        private static void PutBack()
        {
            Wait();
            foreach (Site site in sites)
            {
                site.solid?.Free();
                site.solid = null;
            }
            // What was read of the map is the same in every world
            foreach (Drawn one in drawn)
                if (enabled)
                    one.skin?.Reset();
                else
                    one.skin?.Free();
            // The ground is whole again around the far ones, so nobody sees them and they can go bit by bit
            foreach (KeyValuePair<Vector3Int, Wall> wall in walls)
                if (enabled && Far(wall.Key) > Near2)
                    trash.Enqueue(wall.Value);
                else
                    Remove(wall.Value);
            while (!enabled && trash.Count > 0)
                Remove(trash.Dequeue());
            bool inside = Lit(VbWorld.CellAt(Head), out _);
            walls.Clear();
            wallColliders.Clear();
            dig.Clear();
            blasts.Clear();
            blown.Clear();
            opening.Clear();
            falling.Clear();
            answers.Clear();
            holes.Clear();
            dirty.Clear();
            stale.Clear();
            worn.Clear();
            turned.Clear();
            placed.Clear();
            placedAnew.Clear();
            pit = pit?.Whole();
            readyAt = Vector3.positiveInfinity;
            if (inside)
                GetOut();
        }

        private static void Wait()
        {
            VbCrew.Stop = true;
            try
            {
                task?.Wait();
            }
            catch (AggregateException) { }
            VbCrew.Stop = false;
            task = null;
            Cancel();
        }

        /// <summary>The job is not done now, but what it was for is not forgotten.</summary>
        private static void Cancel()
        {
            // What was read but not used yet is not lost, the next job takes it
            foreach (Site site in jobNew)
                if (site.source.first < 0)
                    site.known = false;
            jobNew.Clear();
            holds ??= jobHolds;
            jobHolds = null;
            foreach (Site site in jobSites)
                site.known &= site.corners != null && !site.reading;
            Close();
            if (state != State.Idle)
            {
                dirty.UnionWith(jobDirty);
                stale.UnionWith(jobStale);
                worn.UnionWith(jobWorn);
                turned.UnionWith(jobTurned);
                news.AddRange(jobNews);
                redo.UnionWith(jobGlows);
                repaint |= jobPaint || jobNewLight;
            }
            state = State.Idle;
        }

        private static readonly Queue<Wall> trash = new Queue<Wall>();

        private static void Remove(Wall wall)
        {
            for (int kind = 0; kind < 3; kind++)
            {
                Object.Destroy(wall.shapes[kind]);
                Object.Destroy(wall.next[kind]);
            }
            Object.Destroy(wall.mesh);
            Object.Destroy(wall.later);
            Object.Destroy(wall.body);
        }

        // The ground is closing around you, so you go up to the first place with room
        private static void GetOut()
        {
            if (!ToyPlayer.Ready)
                return;
            Physics.SyncTransforms();
            Vector3 head = Head;
            for (float up = 1f; up < 40f; up += 0.5f)
            {
                Vector3 from = head + Vector3.up * up;
                if (Physics.Raycast(from, Vector3.down, out RaycastHit ground, up, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) && ground.normal.y > 0.4f && !Physics.CheckSphere(ground.point + Vector3.up * 0.9f, 0.35f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                {
                    ToyPlayer.Carry(ground.point + Vector3.up * 0.9f, Vector3.zero);
                    return;
                }
            }
        }

        private static Vector3 Head => ToyPlayer.Ready ? ToyPlayer.Head : Vector3.zero;

        private static void OnSceneLoaded(Scene scene, LoadSceneMode _) => Walk(scene);

        private static void OnSceneUnloaded(Scene _)
        {
            // Its surfaces stay known, so a pit next to a map that is not there right now looks the same
            gone = true;
        }

        private static void Gone()
        {
            gone = false;
            for (int i = sites.Count - 1; i >= 0; i--)
                if (sites[i].collider == null)
                {
                    sites[i].solid?.Free();
                    sites.RemoveAt(i);
                }
            for (int i = drawn.Count - 1; i >= 0; i--)
                if (drawn[i].mesh == null || drawn[i].users.TrueForAll(user => user == null))
                {
                    drawn[i].skin?.Free();
                    batches.Remove(drawn[i].mesh);
                    drawn.RemoveAt(i);
                }
            HashSet<int> there = new HashSet<int>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
                there.Add(SceneManager.GetSceneAt(i).handle);
            foreach (KeyValuePair<(int scene, int map), VbPaper> paper in new List<KeyValuePair<(int, int), VbPaper>>(papers))
            {
                if (there.Contains(paper.Key.scene) || !paper.Value.Gone)
                    continue;
                papers.Remove(paper.Key);
                foreach (KeyValuePair<Vector3Int, VbGlow> glow in new List<KeyValuePair<Vector3Int, VbGlow>>(glows))
                    if (glow.Value.Uses(paper.Value))
                    {
                        glows.Remove(glow.Key);
                        if (walls.ContainsKey(glow.Key))
                            redo.Add(glow.Key);
                        else
                        {
                            Tones = new Dictionary<Vector3Int, Color[]>(Tones);
                            Tones.Remove(glow.Key);
                        }
                    }
                paper.Value.Free();
            }
        }
        #endregion

        #region What others ask
        private static void OnFilled(VbChunk chunk)
        {
            placedAnew.Add(chunk.at);
            if (chunk.holes > 0)
                dirty.Add(chunk.at);
        }

        // More at once is not waited for
        private const int MostDig = 6000;

        private static void OnDug(Vector3Int cell, bool now)
        {
            placedAnew.Add(VbWorld.ChunkOf(cell));
            if (VbWorld.Filling || dig.Count > MostDig)
                dirty.Add(VbWorld.ChunkOf(cell));
            else
                dig.Add(cell);
            if (!now)
                blown.RemoveAll(one => one.cell == cell);
            if (!now || VbWorld.Filling)
                return;
            dugAt = Time.time;
            if (VbWorld.Hosting)
                blown.Add((cell, 0, 0f));
            // More at once is a blast
            if (dig.Count > 4)
                return;
            byte block = answers.TryGetValue(cell, out Answer answer) && answer.block != 0 ? answer.block : VbData.Shale;
            VbSounds.Play("break_" + VbSounds.Kind(VbData.Blocks[block]), VbWorld.Middle(cell), 0.8f);
            VbMesh.Shatter(cell, VbWorld.Value(block));
        }

        private static void OnExploded(Vector3 center, float reach, float damage)
        {
            if (VbWorld.Hosting && !VbWorld.Wet(center))
                blasts.Add((center, reach));
        }

        private static void OnChanged(Vector3Int cell, ushort before, ushort now)
        {
            placedAnew.Add(VbWorld.ChunkOf(cell));
            if (holes.Count + dirty.Count + jobDig.Count == 0 || cell.x >= VbRealm.Edge)
                return;
            bool near = VbWorld.IsDug(cell);
            for (int side = 0; side < 6 && !near; side++)
                near = VbWorld.IsDug(cell + VbWorld.Sides[side]);
            if (near)
                turned.Add(cell);
        }

        public static void Relight() => worn.UnionWith(holes.Keys);

        private static bool MapHas(Vector3Int cell, byte block) => answers.TryGetValue(cell, out Answer answer) ? answer.block == block : VbStuffs.Can(cell, block);

        /// <summary>The cell of the map behind a hit, if that is a part of the map that can be dug.</summary>
        public static bool Hit(RaycastHit hit, out Vector3Int cell)
        {
            cell = VbWorld.CellAt(hit.point - hit.normal * 0.03f);
            if (VbWorld.IsDug(cell))
                cell = VbWorld.CellAt(hit.point);
            if (VbWorld.IsDug(cell))
                return false;
            if (wallColliders.Contains(hit.collider))
                return true;
            if (!scenery.TryGetValue(hit.collider, out bool can))
            {
                if (scenery.Count > 300)
                    scenery.Clear();
                scenery[hit.collider] = can = Scenery(hit.collider);
            }
            return can;
        }

        /// <summary>The first of these places that a stronghold fits into, -1 for none. False while it is not known yet, so ask again with the same list.</summary>
        internal static bool Test(List<(Vector3Int at, int turn)> places, out int first)
        {
            first = holdsAt;
            if (heldHolds == places)
                return true;
            if (jobHolds != places)
                holds = places;
            return false;
        }

        private static readonly Dictionary<Collider, bool> scenery = new Dictionary<Collider, bool>();

        /// <summary>What the map is in this cell. False while it is not known yet, so ask again in the next frames.</summary>
        public static bool Ask(Vector3Int cell, out Answer answer)
        {
            if (answers.TryGetValue(cell, out answer))
                return true;
            if (!asked.Contains(cell) && asked.Count < 8)
                asked.Add(cell);
            return false;
        }

        private static Vector3 readyAt = Vector3.positiveInfinity;

        /// <summary>Reads the map around a hand that may dig soon.</summary>
        public static void Ready(Vector3 hand)
        {
            if (!enabled || (hand - readyAt).sqrMagnitude < 9f)
                return;
            readyAt = hand;
            if (warm.Count > 3)
                warm.Clear();
            warm.Add(VbWorld.CellAt(hand));
        }
        #endregion

        #region Finding the map
        // These only draw, are solid or belong to the scenery. Something with any other part is left alone: doors, buttons, screens, things that move
        private static readonly HashSet<string> plain = new HashSet<string>
        {
            "Transform", "MeshFilter", "MeshRenderer", "MeshCollider", "BoxCollider", "CapsuleCollider", "SphereCollider", "LODGroup", "GorillaSurfaceOverride", "MaterialCombinerPerRendererMono", "GorillaCaveCrystal", "TapInnerGlow", "InspectorNote",
            "StaticLodGroupExcluder", "StaticLodGroup", "EdMeshCombinerModifierUVOffset", "FlagForBaking", "HoverboardCantHover", "HoverboardGrindRail", "EdDoNotMeshCombine", "DisableOtherObjectsWhileActive",
            "SlingshotProjectileHitNotifier", "HitTargetNetworkState", "HitTargetScoreDisplay"
        };
        private static readonly Regex moving = new Regex("Rigidbody|Animat|PhotonView|Platform|Door|Elevator|Shuttle|Terminal|Holdable|Kiosk|Actor|Mole|Arcade|SuperInfection|GhostReactor|Builder|ATM_UI|Store|Cosmetic|Station|ScoreBoard|Spawner|Wardrobe|Firework|SplineFollow|Rotat|Button|Quest|FriendDisplay|Stand$|Obstacle");

        /// <summary>0 for a plain part, 1 for one that only this object may not have, 2 for one that takes everything below it along.</summary>
        private static int Kind(Component part)
        {
            if (part == null)
                return 1;
            Type type = part.GetType();
            if (!kinds.TryGetValue(type, out int kind))
                kinds[type] = kind = plain.Contains(type.Name) ? 0 : moving.IsMatch(type.Name) ? 2 : 1;
            return kind;
        }

        private static int Kind(Transform at)
        {
            int most = 0;
            at.GetComponents(parts);
            foreach (Component part in parts)
                most = Mathf.Max(most, Kind(part));
            return most == 2 && (at.name == "HitTargets" || at.TryGetComponent(out HitTargetNetworkState _)) ? 0 : most;
        }

        private static bool Scenery(Collider collider)
        {
            if (collider == null || collider is CharacterController || collider is CapsuleCollider || collider is SphereCollider || Kind(collider.transform) != 0 || Helper(collider))
                return false;
            for (Transform up = collider.transform.parent; up != null; up = up.parent)
                if (Kind(up) == 2)
                    return false;
            return !(collider is MeshCollider mesh) || mesh.sharedMesh != null && (mesh.sharedMesh.isReadable || wallColliders.Contains(collider));
        }

        // A box that is not drawn and has no surface is an invisible helper, like the walls that keep you in
        private static bool Helper(Collider collider) => !(collider is MeshCollider) && !collider.TryGetComponent(out GorillaSurfaceOverride _) && !collider.TryGetComponent(out MeshFilter _);

        private static void Walk(Scene scene)
        {
            if (!scene.isLoaded || !walked.Add(scene.handle))
                return;
            zoneRoots.Clear();
            if (ZoneManagement.instance != null && ZoneManagement.instance.allObjects != null)
                foreach (GameObject zone in ZoneManagement.instance.allObjects)
                    if (zone != null)
                        zoneRoots.Add(zone);
            foreach (GameObject one in scene.GetRootGameObjects())
                walk.Push(one.transform);
        }

        private static void Look()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
                Walk(SceneManager.GetSceneAt(i));
            while (walk.Count > 0 && clock.Elapsed.TotalMilliseconds < (Few ? Quick : Budget))
            {
                Transform at = walk.Pop();
                // What a zone that nobody is in turned off still counts, so the ground is the same for everyone.
                // The mines and the new caves are one scene, and triggers between them turn off the one you are not in
                if (at == null || at == VbMesh.root || !at.gameObject.activeSelf && !zoneRoots.Contains(at.gameObject) && at.name != "OldCave" && at.name != "NewCave")
                    continue;
                int kind = Kind(at);
                if (kind == 2)
                    continue;
                // The list is used again below
                Collider solid = null;
                MeshFilter filter = null;
                MeshRenderer renderer = null;
                foreach (Component part in parts)
                    if (part is MeshFilter f)
                        filter = f;
                    else if (part is MeshRenderer r)
                        renderer = r;
                    else if (part is MeshCollider || part is BoxCollider)
                        solid = (Collider)part;
                if (kind == 0 && solid != null)
                    AddSite(solid, at);
                if (renderer != null && filter != null && renderer.enabled && filter.sharedMesh != null && kind == 0)
                    AddDrawn(filter, renderer, at);
                for (int i = at.childCount - 1; i >= 0; i--)
                    walk.Push(at.GetChild(i));
            }
        }

        private static void AddSite(Collider collider, Transform at)
        {
            if (!collider.enabled || collider.isTrigger || (ToyPlayer.MapMask >> at.gameObject.layer & 1) == 0 || Helper(collider))
                return;
            Bounds bounds;
            if (collider is MeshCollider mesh)
            {
                if (mesh.sharedMesh == null || !mesh.sharedMesh.isReadable)
                    return;
                bounds = Moved(mesh.sharedMesh.bounds, at.localToWorldMatrix);
            }
            else
                bounds = Moved(new Bounds(((BoxCollider)collider).center, ((BoxCollider)collider).size), at.localToWorldMatrix);
            sites.Add(new Site { collider = collider, bounds = bounds });
            News(bounds, Around, false);
        }

        private static void AddDrawn(MeshFilter filter, MeshRenderer renderer, Transform at)
        {
            Mesh mesh = filter.sharedMesh;
            bool batch = renderer.isPartOfStaticBatch;
            if (!batch || !batches.TryGetValue(mesh, out Drawn one))
            {
                drawn.Add(one = new Drawn { mesh = mesh, matrix = batch ? Matrix4x4.identity : at.localToWorldMatrix });
                if (batch)
                    batches[mesh] = one;
            }
            one.users.Add(filter);
            if (renderer.lightmapIndex >= 0 && renderer.lightmapIndex < 65534)
            {
                // Meshes that were joined when the game was built have it in their corners already
                one.lit.Add((renderer, batch ? renderer.subMeshStartIndex : 0, batch ? renderer.sharedMaterials.Length : mesh.subMeshCount));
                if (!batch)
                    one.place = renderer.lightmapScaleOffset;
            }
            Bounds bounds = batch && at.gameObject.activeInHierarchy ? renderer.bounds : Moved(mesh.bounds, one.matrix);
            one.bounds.Add(bounds);
            // A new part of the map can light what is next to it
            News(bounds, 1f, renderer.lightmapIndex >= 0 && renderer.lightmapIndex < 65534);
        }

        private static void News(Bounds bounds, float far, bool lit)
        {
            if (holes.Count + dirty.Count + Tones.Count > 0 || state != State.Idle)
                news.Add((bounds, far, lit));
        }

        private static Bounds Moved(Bounds from, Matrix4x4 by)
        {
            Vector3 size = from.extents, x = by.GetColumn(0) * size.x, y = by.GetColumn(1) * size.y, z = by.GetColumn(2) * size.z;
            return new Bounds(by.MultiplyPoint3x4(from.center), new Vector3(Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x), Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y), Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z)) * 2f);
        }

        private static readonly int[] boxOrder = { 0, 2, 3, 0, 3, 1, 5, 7, 6, 5, 6, 4, 4, 6, 2, 4, 2, 0, 1, 3, 7, 1, 7, 5, 2, 6, 7, 2, 7, 3, 4, 0, 1, 4, 1, 5 };

        /// <summary>Takes what the other thread needs to read an object of the map. True when its surface was not known yet.</summary>
        private static bool Load(Site site)
        {
            site.known = true;
            if (site.collider == null)
                return false;
            Transform at = site.collider.transform;
            site.matrix = at.localToWorldMatrix;
            if (site.collider is MeshCollider shape)
            {
                site.data = Mesh.AcquireReadOnlyMeshData(shape.sharedMesh);
                site.reading = true;
            }
            else
            {
                BoxCollider box = (BoxCollider)site.collider;
                Vector3[] points = new Vector3[8];
                for (int i = 0; i < 8; i++)
                    points[i] = box.center + Vector3.Scale(box.size * 0.5f, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i >> 2) * 2 - 1));
                site.corners = Array.ConvertAll(boxOrder, corner => points[corner]);
            }

            string name = at.name;
            (string, Vector3Int, Vector3Int) key = (name, Vector3Int.RoundToInt(site.bounds.center * 20f), Vector3Int.RoundToInt(site.bounds.size * 20f));
            // Known, but the job that read it was stopped before it was used
            if (sources.TryGetValue(key, out site.source))
                return site.source.first < 0 && !jobNew.Exists(other => other.source == site.source);
            Transform up = at.parent;
            string material = at.TryGetComponent(out MeshRenderer renderer) && renderer.sharedMaterial != null ? renderer.sharedMaterial.name : "";
            sources[key] = site.source = new VbSource { name = name, stuff = VbStuffs.Of(SurfaceOf(site.collider), name, material, up != null ? up.name : "", up != null && up.parent != null ? up.parent.name : "") };
            return true;
        }

        /// <summary>On the other thread: the corners of an object in the world, three for each triangle.</summary>
        private static void Read(Site site)
        {
            if (site.reading)
            {
                Mesh.MeshData data = site.data[0];
                using NativeArray<Vector3> points = new NativeArray<Vector3>(data.vertexCount, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
                data.GetVertices(points);
                List<Vector3> corners = new List<Vector3>();
                for (int part = 0; part < data.subMeshCount; part++)
                {
                    SubMeshDescriptor sub = data.GetSubMesh(part);
                    if (sub.topology != MeshTopology.Triangles)
                        continue;
                    using NativeArray<int> order = new NativeArray<int>(sub.indexCount, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
                    data.GetIndices(order, part);
                    foreach (int corner in order)
                        corners.Add(points[corner]);
                }
                site.corners = corners.ToArray();
            }
            for (int i = 0; i < site.corners.Length; i++)
                site.corners[i] = site.matrix.MultiplyPoint3x4(site.corners[i]);
            if (site.matrix.determinant < 0f)
                for (int i = 0; i + 2 < site.corners.Length; i += 3)
                    (site.corners[i], site.corners[i + 2]) = (site.corners[i + 2], site.corners[i]);
        }

        private static string SurfaceOf(Collider collider)
        {
            if (!collider.TryGetComponent(out GorillaSurfaceOverride surface) || References.Player == null)
                return "";
            List<GorillaLocomotion.GTPlayer.MaterialData> all = References.Player.materialData;
            return surface.overrideIndex >= 0 && surface.overrideIndex < all.Count ? all[surface.overrideIndex].matName : "";
        }
        #endregion

        public static void Update()
        {
            if (!enabled || VbMesh.root == null)
                return;
            clock.Restart();
            if (gone && state == State.Idle)
                Gone();
            LoadZones();
            LookAtLight();
            // The lists are in use on the other thread while it chooses
            if (state != State.Choosing)
                Look();
            State at;
            do
            {
                at = state;
                Go();
            }
            while (state != at && state != State.Idle && clock.Elapsed.TotalMilliseconds < Limit);
            Fall();
            while (trash.Count > 0 && clock.Elapsed.TotalMilliseconds < Limit)
                Remove(trash.Dequeue());
        }

        private static void Blow()
        {
            while (opening.Count > 0 && clock.Elapsed.TotalMilliseconds < Limit)
            {
                (Vector3Int cell, byte block, float reach) = opening.Dequeue();
                if (!VbWorld.Hosting || VbWorld.IsDug(cell) || !VbWorld.Open(VbWorld.Get(cell)))
                    continue;
                answers[cell] = new Answer { block = block };
                if (VbWorld.SetDug(cell, true))
                    blown[blown.Count - 1] = (cell, block, reach);
                else
                    answers.Remove(cell);
            }
        }

        private static void Fall()
        {
            while (falling.Count > 0)
            {
                List<(Vector3Int, byte, float)> some = new List<(Vector3Int, byte, float)>();
                for (int i = 0; i < 64 && falling.Count > 0; i++)
                    if (falling.Dequeue() is var one && VbWorld.IsDug(one.cell))
                        some.Add(one);
                if (some.Count > 0 && VbWorld.Hosting)
                    VbWorld.Crumble(some);
                if (clock.Elapsed.TotalMilliseconds > Limit)
                    return;
            }
        }

        // For a moment it may take more, so you do not wait for the block you are at
        private const float Quick = 2f;
        private static bool Few => asked.Count > 0 || dig.Count > 0 && dig.Count <= 4;
        private static float Limit => hurry ? Mathf.Max(Budget, Quick) : Budget;

        private static void Go()
        {
            switch (state)
            {
                case State.Idle:
                    // Everything that is there has to be found first, or a wall would be missing
                    Blow();
                    if (opening.Count == 0 && walk.Count == 0 && (Waiting > 0 || holds != null || repaint) && VbTiles.Ready)
                        Begin();
                    break;
                case State.Choosing:
                    if (Done())
                        Next(State.Gathering);
                    break;
                case State.Gathering:
                    // What you dig does not wait for what is far away
                    if (jobFar && dig.Count + asked.Count + blasts.Count > 0)
                        Cancel();
                    else
                        Gather();
                    break;
                case State.Working:
                    if (Done())
                        Worked();
                    break;
                case State.Preparing:
                    Prepare();
                    break;
                case State.Baking:
                    if (Done())
                        Next(State.Staging);
                    break;
                case State.Staging:
                    Stage();
                    break;
            }
        }

        // The caves are right under the forest, but the game only loads them at their entrance
        private static void LoadZones()
        {
            if (Time.unscaledTime < nextZone || holes.Count == 0 || ZoneManagement.instance == null)
                return;
            nextZone = Time.unscaledTime + 1f;
            List<GTZone> zones = ZoneManagement.instance.activeZones;
            bool forest = zones.Contains(GTZone.forest), cave = zones.Contains(GTZone.cave);
            if (forest == cave)
                return;
            Vector3Int head = VbWorld.ChunkOf(VbWorld.CellAt(Head));
            for (int i = 0; i < 27; i++)
                if (holes.ContainsKey(head + new Vector3Int(i % 3 - 1, i / 3 % 3 - 1, i / 9 - 1)))
                {
                    ZoneManagement.SetActiveZones(new List<GTZone>(zones) { forest ? GTZone.cave : GTZone.forest }.ToArray());
                    return;
                }
        }

        /// <summary>The game changes its baked light a few times a day.</summary>
        private static void LookAtLight()
        {
            if (papers.Count == 0 || state != State.Idle || Time.unscaledTime < nextPaper)
                return;
            nextPaper = Time.unscaledTime + 5f;
            LightmapData[] all = LightmapSettings.lightmaps;
            foreach (VbPaper paper in papers.Values)
                repaint |= paper.Old(all);
        }

        #region One step after the other
        private static void Next(State to)
        {
            state = to;
            step = 0;
        }

        private static bool Done()
        {
            if (!task.IsCompleted)
                return false;
            Exception error = task.Exception;
            task = null;
            if (error == null)
                return true;
            Logs.LogError(error);
            Close();
            jobHolds = null;
            Next(State.Idle);
            return false;
        }

        private static void Begin()
        {
            pit ??= new VbPit(new VbShell());
            foreach (Vector3Int at in placedAnew)
                if (VbWorld.Chunks.TryGetValue(at, out VbChunk chunk))
                    placed[at] = chunk;
                else
                    placed.Remove(at);
            placedAnew.Clear();
            pit.Placed = at => placed.TryGetValue(at, out VbChunk chunk) ? chunk : null;
            jobDig.Clear();
            jobFill.Clear();
            jobAsked.Clear();
            jobSites.Clear();
            jobSolids.Clear();
            jobDrawn.Clear();
            jobGlows.Clear();
            jobLit.Clear();
            jobWarm.Clear();
            jobDirty.Clear();
            jobStale.Clear();
            jobWorn.Clear();
            jobBlasts.Clear();
            jobNews.Clear();
            hurry = Few;
            bool now = dig.Count + asked.Count + blasts.Count + turned.Count + news.Count > 0 || holds != null || repaint;
            foreach (Vector3Int cell in dig)
                if (VbWorld.IsDug(cell) is bool open && open != pit.Dug(cell))
                    (open ? jobDig : jobFill).Add(cell);
            jobAsked.AddRange(asked);
            jobBlasts.AddRange(blasts);
            jobNews.AddRange(news);
            dig.Clear();
            asked.Clear();
            blasts.Clear();
            news.Clear();
            (jobHolds, holds) = (holds, null);
            jobDay = VbMesh.day;
            wanted.ExceptWith(glows.Keys);
            if (jobDig.Count <= 4)
            {
                if (jobDig.Count + jobAsked.Count > 0)
                    warm.Clear();
                warm.UnionWith(jobDig);
                warm.UnionWith(jobAsked);
                foreach (Vector3Int cell in jobDig)
                    Beside(cell, true);
            }
            jobFar = !now && Fill();
            if (!now && !jobFar)
            {
                // A few at a time, so what you dig never waits long
                foreach (HashSet<Vector3Int> from in new[] { wanted, redo })
                    while (jobGlows.Count < GlowsAtOnce && Nearest(from, out Vector3Int chunk))
                    {
                        from.Remove(chunk);
                        jobGlows.Add(chunk);
                    }
                if (jobGlows.Count == 0)
                {
                    jobWarm.AddRange(warm);
                    foreach (Vector3Int cell in jobWarm)
                        Beside(cell, false);
                }
            }
            jobTurned.Clear();
            jobTurned.AddRange(turned);
            turned.Clear();
            HashSet<Vector3Int> chunks = new HashSet<Vector3Int>();
            foreach (Vector3Int cell in jobDig)
                if (chunks.Add(VbWorld.ChunkOf(cell)) && !glows.ContainsKey(VbWorld.ChunkOf(cell)))
                    jobGlows.Add(VbWorld.ChunkOf(cell));
            wanted.ExceptWith(jobGlows);
            redo.ExceptWith(jobGlows);
            jobPaint = repaint;
            repaint = false;

            Next(State.Choosing);
            task = VbCrew.Run(Choose);

            void Beside(Vector3Int cell, bool anew)
            {
                for (int i = 0; i < 27; i++)
                {
                    Vector3Int one = cell + new Vector3Int(i % 3 - 1, i / 3 % 3 - 1, i / 9 - 1);
                    if ((anew || !answers.ContainsKey(one)) && !VbWorld.IsDug(one) && !jobAsked.Contains(one))
                        jobAsked.Add(one);
                }
            }
        }

        /// <summary>Takes the nearest chunks of what there is to do, as much as fits into one job.</summary>
        private static bool Fill()
        {
            while (jobDirty.Count < MostAtOnce && jobDig.Count + jobFill.Count < batch && Nearest(dirty, out Vector3Int chunk))
            {
                jobDirty.Add(chunk);
                ulong[] to = VbWorld.Chunks.TryGetValue(chunk, out VbChunk there) ? there.dug : null, from = pit.pockets.TryGetValue(chunk, out VbPit.Pocket pocket) ? pocket.hole.dug : null;
                bool all = true;
                for (int word = 0; word < VbChunk.Cells / 64 && all; word++)
                    for (ulong off = (to?[word] ?? 0) ^ (from?[word] ?? 0); off != 0; off &= off - 1)
                    {
                        int index = word << 6 | Bit(off);
                        (to != null && (to[word] & off & (~off + 1)) != 0 ? jobDig : jobFill).Add(chunk * VbChunk.Size + new Vector3Int(index & 15, index >> 4 & 15, index >> 8));
                        all = jobDig.Count + jobFill.Count < batch * 2;
                        if (!all)
                            break;
                    }
                if (!all)
                    break;
                dirty.Remove(chunk);
            }
            if (jobDirty.Count > 0)
                return true;
            while (jobStale.Count < 1 + batch / 2000 && Nearest(stale, out Vector3Int chunk))
            {
                stale.Remove(chunk);
                jobStale.Add(chunk);
            }
            while (jobStale.Count == 0 && jobWorn.Count < MostAtOnce && Nearest(worn, out Vector3Int chunk))
            {
                worn.Remove(chunk);
                jobWorn.Add(chunk);
            }
            return jobStale.Count + jobWorn.Count > 0;
        }

        private const int MostAtOnce = 16, GlowsAtOnce = 6;

        private static int Bit(ulong of)
        {
            int at = 0;
            for (int half = 32; half > 0; half >>= 1)
                if ((of & (1ul << half) - 1) == 0)
                {
                    of >>= half;
                    at += half;
                }
            return at;
        }

        /// <summary>On the other thread: which objects and meshes are near enough to matter.</summary>
        private static void Choose()
        {
            newStale.Clear();
            newRedo.Clear();
            foreach ((Bounds bounds, float far, bool shines) in jobNews)
            {
                foreach (KeyValuePair<Vector3Int, VbPit.Pocket> pocket in pit.pockets)
                    if (pocket.Value.count > 0 && VbPit.Around(pocket.Key, far).Intersects(bounds))
                        newStale.Add(pocket.Key);
                if (shines)
                    foreach (Vector3Int chunk in Tones.Keys)
                        if (Lit(chunk).Intersects(bounds))
                            newRedo.Add(chunk);
            }
            HashSet<Vector3Int> cut = new HashSet<Vector3Int>(jobDig);
            cut.UnionWith(jobFill);
            bool cuts = cut.Count > 0;
            foreach (Vector3Int chunk in jobStale)
                cut.UnionWith(pit.In(VbPit.Around(chunk, -0.1f)));
            HashSet<Vector3Int> near = new HashSet<Vector3Int>(cut);
            near.UnionWith(jobAsked);
            near.UnionWith(jobWarm);
            float around = jobWarm.Count > 0 ? Around + 8f : Around;
            foreach ((Vector3 center, float far) in jobBlasts)
                foreach ((Vector3Int cell, _) in VbWorld.Ball(center, far))
                    near.Add(cell);
            if (jobHolds != null)
                foreach ((Vector3Int at, int turn) in jobHolds)
                {
                    near.Add(at + VbEnd.Turned(VbEnd.Low, turn));
                    near.Add(at + VbEnd.Turned(VbEnd.High, turn));
                    near.Add(at + Vector3Int.up * VbStronghold.Most);
                }
            List<(Bounds box, List<Bounds> cells)> wide = Boxes(near), exact = Boxes(cut);
            Bounds reach = Outer(wide, around), close = Outer(wide, jobWarm.Count > 0 ? 3f : VbCutter.More);
            reach.SetMinMax(reach.min - Vector3.up * VbShell.Deep, reach.max);
            foreach (Site site in sites)
            {
                if (!reach.Intersects(site.bounds))
                    continue;
                if (!site.known && (jobWarm.Count == 0 || jobSites.Count < 40) && (Near(wide, site.bounds, around, false) || Under(wide, site.bounds)))
                    jobSites.Add(site);
                if ((site.solid == null || cuts) && Near(exact, site.bounds, VbCutter.More, true))
                    jobSolids.Add(site);
            }
            // Those that are looked at are read already, so that they are there when the cell is dug
            List<(Bounds, List<Bounds>)> looked = Boxes(new HashSet<Vector3Int>(jobDig.Count > 0 ? nothing : jobWarm.Count > 0 ? jobWarm : jobAsked));
            jobSkins.Clear();
            jobUnpack.Clear();
            List<Bounds> lit = jobGlows.ConvertAll(Lit);
            foreach (Drawn one in drawn)
            {
                bool use = false, seen = false, shines = one.lit.Count > 0 && lit.Exists(box => one.bounds.Exists(bounds => bounds.Intersects(box)));
                if (shines)
                    jobLit.Add(one);
                foreach (Bounds bounds in one.bounds)
                    if (close.Intersects(bounds))
                    {
                        use |= (one.skin == null || !one.skin.Cuts || cuts) && Near(exact, bounds, VbCutter.More, true);
                        seen |= (one.skin == null || !one.skin.Ready) && Near(looked, bounds, jobWarm.Count > 0 ? 3f : VbCutter.More, true);
                    }
                if (use)
                    jobDrawn.Add(one);
                if (one.skin == null && (use || seen || shines))
                    jobSkins.Add(one);
                else if (jobWarm.Count > 0 && seen && one.skin.Read && jobUnpack.Count < 2)
                    jobUnpack.Add(one);
            }
        }

        private static Bounds Lit(Vector3Int chunk) => new Bounds(((Vector3)chunk + Vector3.one * 0.5f) * (VbChunk.Size * VbWorld.Cell), Vector3.one * (VbChunk.Size * VbWorld.Cell + 3.2f));

        private static List<(Bounds, List<Bounds>)> Boxes(HashSet<Vector3Int> cells)
        {
            Dictionary<Vector3Int, (Bounds box, List<Bounds> cells)> boxes = new Dictionary<Vector3Int, (Bounds, List<Bounds>)>();
            foreach (Vector3Int cell in cells)
            {
                Bounds one = new Bounds(VbWorld.Middle(cell), Vector3.one * VbWorld.Cell);
                if (!boxes.TryGetValue(VbWorld.ChunkOf(cell), out (Bounds box, List<Bounds> cells) all))
                    all = (one, new List<Bounds>());
                all.box.Encapsulate(one);
                all.cells.Add(one);
                boxes[VbWorld.ChunkOf(cell)] = all;
            }
            return new List<(Bounds, List<Bounds>)>(boxes.Values);
        }

        private static Bounds Outer(List<(Bounds box, List<Bounds> cells)> boxes, float more)
        {
            if (boxes.Count == 0)
                return new Bounds(Vector3.one * 1e6f, Vector3.zero);
            Bounds all = boxes[0].box;
            foreach ((Bounds box, _) in boxes)
                all.Encapsulate(box);
            all.Expand(more * 2f);
            return all;
        }

        private static bool Near(List<(Bounds box, List<Bounds> cells)> boxes, Bounds bounds, float more, bool exact)
        {
            bounds.Expand(more * 2f);
            foreach ((Bounds box, List<Bounds> cells) in boxes)
                if (box.Intersects(bounds) && (!exact || cells.Exists(cell => cell.Intersects(bounds))))
                    return true;
            return false;
        }

        /// <summary>If a place is ground or only behind a wall depends on whether anything is below it, so that has to be known too.</summary>
        private static bool Under(List<(Bounds box, List<Bounds> cells)> boxes, Bounds bounds)
        {
            foreach ((Bounds box, _) in boxes)
                if (bounds.min.x < box.max.x + 2f && bounds.max.x > box.min.x - 2f && bounds.min.z < box.max.z + 2f && bounds.max.z > box.min.z - 2f && bounds.min.y < box.max.y && bounds.max.y > box.min.y - VbShell.Deep)
                    return true;
            return false;
        }

        /// <summary>Reads the surfaces that are needed and waits for the graphics card.</summary>
        private static void Gather()
        {
            for (; step < jobSites.Count; step++)
            {
                if (clock.Elapsed.TotalMilliseconds > Limit)
                    return;
                if (Load(jobSites[step]))
                    jobNew.Add(jobSites[step]);
            }
            for (; step - jobSites.Count < jobSkins.Count; step++)
            {
                if (clock.Elapsed.TotalMilliseconds > Limit)
                    return;
                Drawn one = jobSkins[step - jobSites.Count];
                one.skin = one.mesh == null ? null : new VbSkin(one.mesh, one.matrix, one.users);
            }
            jobDrawn.RemoveAll(one => one.skin == null);
            jobLit.RemoveAll(one => one.skin == null);
            foreach (Drawn one in jobDrawn)
                if (!one.skin.Read)
                    return;
            foreach (Drawn one in jobLit)
            {
                if (!one.skin.Read)
                    return;
                if (one.papers != null)
                    continue;
                if (clock.Elapsed.TotalMilliseconds > Limit)
                    return;
                one.papers = new VbPaper[one.mesh == null ? 0 : one.mesh.subMeshCount];
                foreach ((MeshRenderer user, int first, int count) in one.lit)
                {
                    if (user == null)
                        continue;
                    (int, int) key = (user.gameObject.scene.handle, user.lightmapIndex);
                    if (!papers.TryGetValue(key, out VbPaper paper))
                        papers[key] = paper = new VbPaper(user);
                    for (int i = first; i < first + count && i < one.papers.Length; i++)
                        one.papers[i] = paper;
                }
                jobPaint = true;
            }
            if (jobPaint)
            {
                LightmapData[] all = LightmapSettings.lightmaps;
                foreach (VbPaper paper in papers.Values)
                {
                    if (clock.Elapsed.TotalMilliseconds > Limit)
                        return;
                    paper.Load(all);
                }
                jobPaint = false;
                jobNewLight = true;
            }
            foreach (VbPaper paper in papers.Values)
                if (!paper.Read)
                    return;
            for (int first = jobSites.Count + jobSkins.Count; step - first < jobSolids.Count; step++)
            {
                if (clock.Elapsed.TotalMilliseconds > Limit)
                    return;
                Site site = jobSolids[step - first];
                if (site.solid == null && site.collider != null && site.known)
                    site.solid = new VbSolid(site.collider);
            }
            jobCuts.Clear();
            foreach (Drawn one in drawn)
                if (one.skin != null && one.skin.Read)
                    jobCuts.Add(one.skin);
            Next(State.Working);
            task = VbCrew.Run(Work);
        }

        /// <summary>On the other threads: the cuts, the new walls and the light.</summary>
        private static void Work()
        {
            Stopwatch time = Stopwatch.StartNew();
            VbCrew.Each(jobSites.Count, (i, _) =>
            {
                if (jobSites[i].corners != null || jobSites[i].reading)
                    Read(jobSites[i]);
            });
            foreach (Site site in jobNew)
            {
                pit.shell.Add(site.source, site.corners, site.corners.Length);
                pit.Forget(site.source.min, site.source.max);
            }
            jobNew.Clear();
            VbCrew.Each(jobSites.Count, (i, _) =>
            {
                Site site = jobSites[i];
                if (site.corners != null && pit.shell.Corners(site.source).SequenceEqual(site.corners))
                    site.corners = null;
            });
            pit.Mark(jobDig, jobFill);
            foreach (Vector3Int chunk in jobStale)
                pit.Again(chunk);
            List<Vector3Int> cells = jobDig;
            if (jobFill.Count > 0)
                (cells = new List<Vector3Int>(jobDig)).AddRange(jobFill);
            HashSet<Drawn> skins = new HashSet<Drawn>(jobDrawn), cut = new HashSet<Drawn>(jobDrawn);
            skins.UnionWith(jobUnpack);
            skins.UnionWith(jobLit);
            List<Drawn> each = new List<Drawn>(skins);
            VbCrew.Each(each.Count, (i, who) =>
            {
                each[i].skin.Unpack();
                if (cut.Contains(each[i]))
                    each[i].skin.Cut(cells, pit, pit.Of(who));
            });
            Glow();
            pit.Build(jobCuts);
            VbCrew.Each(jobSolids.Count, (i, who) =>
            {
                Site site = jobSolids[i];
                site.solid?.Cut(site.corners ?? pit.shell.Corners(site.source), cells, pit, pit.Of(who));
            });
            pit.Shine(jobTurned, jobSkies);

            jobChanged.Clear();
            HashSet<Vector3Int> mesh = new HashSet<Vector3Int>(jobWorn);
            foreach (VbPit.Pocket pocket in pit.changing)
            {
                mesh.Add(pocket.at);
                // A cell is also seen in the corners of those next to it
                int around = 0;
                for (int i = 0; i < VbChunk.Cells; i++)
                    if (pocket.before.light[i] != pocket.hole.light[i] || ((pocket.before.dug[i >> 6] ^ pocket.hole.dug[i >> 6]) >> (i & 63) & 1) != 0)
                        around |= Side(i & 15) | Side(i >> 4 & 15) << 3 | Side(i >> 8) << 6 | 512;
                for (int i = 0; i < 27 && around != 0; i++)
                    if ((around >> i % 3 & 1) != 0 && (around >> 3 + i / 3 % 3 & 1) != 0 && (around >> 6 + i / 9 & 1) != 0)
                        jobChanged.Add(pocket.at + new Vector3Int(i % 3 - 1, i / 3 % 3 - 1, i / 9 - 1));
            }
            static int Side(int at) => at == 0 ? 3 : at == 15 ? 6 : 2;
            mesh.UnionWith(jobChanged);
            foreach (Vector3Int chunk in jobToned)
                if (jobGlows.Contains(chunk))
                    mesh.Add(chunk);
            List<VbPit.Pocket> build = new List<VbPit.Pocket>();
            foreach (Vector3Int chunk in mesh)
                if (pit.pockets.TryGetValue(chunk, out VbPit.Pocket pocket))
                    build.Add(pocket);
            while (meshers.Count < build.Count)
                meshers.Add(new VbMesher());
            Dictionary<Vector3Int, Color[]> tones = newTones ?? Tones;
            VbCrew.Each(build.Count, (i, who) => meshers[i].Pit(pit.Of(who), build[i], jobDay, tones.TryGetValue(build[i].at, out Color[] tone) ? tone : null));
            jobWalls = build.Count;
            holdsAt = jobHolds?.FindIndex(one => VbStronghold.Fits(pit.shell, one.at, one.turn)) ?? -1;
            jobAnswers.Clear();
            foreach (Vector3Int cell in jobAsked)
            {
                byte block = pit.Dug(cell) ? (byte)0 : pit.BlockOf(cell);
                jobAnswers.Add((cell, new Answer { block = block, cover = block == 0 ? null : pit.Cover(cell) }));
            }
            jobBlown.Clear();
            List<(Vector3Int cell, float power, float reach)> shaken = new List<(Vector3Int, float, float)>();
            foreach ((Vector3 center, float reach) in jobBlasts)
                foreach ((Vector3Int cell, float power) in VbWorld.Ball(center, reach))
                    if (!pit.Dug(cell))
                        shaken.Add((cell, power, reach));
            byte[] blocks = new byte[shaken.Count];
            VbCrew.Each((shaken.Count + 15) / 16, (part, who) =>
            {
                for (int i = part * 16; i < Math.Min(shaken.Count, part * 16 + 16); i++)
                    blocks[i] = pit.Of(who).BlockOf(shaken[i].cell);
            });
            for (int i = 0; i < blocks.Length; i++)
                if (blocks[i] != 0 && VbWorld.Weak(blocks[i], shaken[i].power))
                    jobBlown.Add((shaken[i].cell, blocks[i], shaken[i].reach));
            worked = time.Elapsed.TotalMilliseconds;
        }

        /// <summary>On the other thread: how bright the map is in the chunks that were asked for, and in all of them when the time of day is another one.</summary>
        private static void Glow()
        {
            jobToned.Clear();
            jobSkies.Clear();
            newTones = null;
            if (jobGlows.Count == 0 && !jobNewLight)
            {
                Know(Tones);
                return;
            }
            VbGlow[] made = new VbGlow[jobGlows.Count];
            VbCrew.Each(made.Length, (i, _) =>
            {
                VbGlow glow = new VbGlow(jobGlows[i]);
                Bounds around = Lit(jobGlows[i]);
                foreach (Drawn one in jobLit)
                    if (one.papers != null && one.bounds.Exists(bounds => bounds.Intersects(around)))
                        one.skin.Shine(glow, around, one.papers, one.place);
                glow.Fill();
                made[i] = glow;
            });
            if (VbCrew.Stop)
                return;
            for (int i = 0; i < made.Length; i++)
                glows[jobGlows[i]] = made[i];
            newTones = new Dictionary<Vector3Int, Color[]>(Tones);
            List<KeyValuePair<Vector3Int, VbGlow>> paint = new List<KeyValuePair<Vector3Int, VbGlow>>();
            foreach (KeyValuePair<Vector3Int, VbGlow> glow in glows)
                if (jobNewLight || jobGlows.Contains(glow.Key))
                    paint.Add(glow);
            Color[][] painted = new Color[paint.Count][];
            VbCrew.Each(painted.Length, (i, _) => painted[i] = paint[i].Value.Paint());
            if (VbCrew.Stop)
                return;
            for (int i = 0; i < painted.Length; i++)
            {
                Vector3Int chunk = paint[i].Key;
                Color[] tones = painted[i];
                if (newTones.TryGetValue(chunk, out Color[] had) && VbGlow.Same(had, tones))
                    continue;
                newTones[chunk] = tones;
                if (tones != null || had != null)
                    jobToned.Add(chunk);
                if (tones == null != (had == null))
                    jobSkies.Add(chunk);
            }
            jobNewLight = false;
            Know(newTones);

            void Know(Dictionary<Vector3Int, Color[]> all) => pit.Known = chunk => all.TryGetValue(chunk, out Color[] tones) && tones != null;
        }

        private static bool jobNewLight;
        private static readonly List<Vector3Int> nothing = new List<Vector3Int>();

        private static void Close()
        {
            foreach (Site site in jobSites)
                if (site.reading)
                {
                    site.data.Dispose();
                    site.reading = false;
                }
            jobSites.Clear();
        }

        private static void Worked()
        {
            bool more = jobSites.Count + jobSkins.Count + jobUnpack.Count + jobAsked.Count > 0;
            // While you dig, what is far away takes less at once
            if (jobFar && jobDirty.Count > 0)
                batch = (int)Mathf.Clamp(batch * Mathf.Clamp((Time.time - dugAt < 4f ? 15f : 120f) / Mathf.Max((float)worked, 1f), 0.2f, 2f), 100f, 30000f);
            stale.UnionWith(newStale);
            redo.UnionWith(newRedo);
            Close();
            (heldHolds, jobHolds) = (jobHolds ?? heldHolds, null);
            if (answers.Count > 1000 || jobDig.Count + jobFill.Count > 4 || jobStale.Count > 0)
                answers.Clear();
            foreach (Vector3Int cell in jobDig)
                for (int i = 0; i < 27 && answers.Count > 0; i++)
                    answers.Remove(cell + new Vector3Int(i % 3 - 1, i / 3 % 3 - 1, i / 9 - 1));
            if (jobWarm.Count > 0)
                foreach (Vector3Int cell in jobWarm)
                    if (!more)
                        warm.Remove(cell);
                    else
                        foreach (Vector3Int side in VbWorld.Sides)
                            wanted.Add(VbWorld.ChunkOf(cell + side * 3));
            foreach ((Vector3Int cell, Answer answer) in jobAnswers)
                answers[cell] = answer;
            jobBlown.ForEach(opening.Enqueue);
            bakes.Clear();
            if (newTones != null)
                Tones = newTones;
            if (jobToned.Count > 0)
                VbMesh.Repaint(jobToned);
            foreach (Vector3Int chunk in jobToned)
                if (holes.ContainsKey(chunk) && !jobGlows.Contains(chunk))
                    worn.Add(chunk);
            Next(jobWalls == 0 && jobSolids.Count + jobDrawn.Count == 0 ? State.Idle : State.Preparing);
        }

        private static readonly List<(int mesh, MeshColliderCookingOptions how)> bakes = new List<(int, MeshColliderCookingOptions)>();

        /// <summary>Makes the meshes of the colliders, which are then baked on the other thread.</summary>
        private static void Prepare()
        {
            for (; step < jobSolids.Count; step++)
            {
                if (clock.Elapsed.TotalMilliseconds > Limit)
                    return;
                if (jobSolids[step].solid is VbSolid solid && solid.Prepare())
                    bakes.Add((solid.Baking, solid.Options));
            }
            for (; step - jobSolids.Count < jobWalls; step++)
            {
                if (clock.Elapsed.TotalMilliseconds > Limit)
                    return;
                VbMesher mesher = meshers[step - jobSolids.Count];
                if (!walls.TryGetValue(mesher.at, out Wall wall))
                {
                    walls[mesher.at] = wall = new Wall { body = new GameObject("Ground") { layer = VbMesh.Layer } };
                    wall.body.transform.SetParent(VbMesh.root, false);
                    wall.body.transform.position = (Vector3)(mesher.at * VbChunk.Size) * VbWorld.Cell;
                    wall.look = wall.body.AddComponent<MeshFilter>();
                    VbMesh.Renderer(wall.body).sharedMaterials = VbMesh.Materials(1);
                }
                if (wall.hash != mesher.hash && !mesher.Empty)
                {
                    mesher.Upload(wall.later = new Mesh { name = "iiMenu_VbGround" });
                    wall.later.UploadMeshData(true);
                }
                for (int kind = 0; kind < 3; kind++)
                {
                    if (wall.shapeHashes[kind] == mesher.shapeHashes[kind] || mesher.shapes[kind].count == 0)
                        continue;
                    if (wall.next[kind] == null)
                        wall.next[kind] = new Mesh { name = "iiMenu_VbGroundSolid" };
                    mesher.shapes[kind].Upload(wall.next[kind]);
                    bakes.Add((wall.next[kind].GetInstanceID(), Cooking));
                }
            }
            Next(State.Baking);
            task = VbCrew.Run(() => VbCrew.Each(bakes.Count, (i, _) => Physics.BakeMesh(bakes[i].mesh, false, bakes[i].how)));
        }

        private const MeshColliderCookingOptions Cooking = MeshColliderCookingOptions.CookForFasterSimulation | MeshColliderCookingOptions.EnableMeshCleaning | MeshColliderCookingOptions.WeldColocatedVertices | MeshColliderCookingOptions.UseFastMidphase;

        /// <summary>The slow part of the pictures is made a bit in each frame. Then everything changes in the same frame, so there is never a gap.</summary>
        private static void Stage()
        {
            for (; step < jobDrawn.Count; step++)
                while (jobDrawn[step].skin.Stage())
                    if (clock.Elapsed.TotalMilliseconds > Limit)
                        return;
            foreach (Drawn one in jobDrawn)
                one.skin.Show();
            foreach (Site site in jobSolids)
                site.solid?.Show();
            for (int i = 0; i < jobWalls; i++)
                Show(meshers[i]);
            foreach (VbPit.Pocket pocket in pit.changing)
            {
                pocket.before = pocket.hole;
                if (pocket.count > 0)
                    holes[pocket.at] = pocket.hole;
                else
                    holes.Remove(pocket.at);
            }
            pit.changing.Clear();
            VbMesh.MapChanged(jobChanged);
            Next(State.Idle);
            blown.RemoveAll(one =>
            {
                if (!Lit(one.cell, out _))
                    return false;
                falling.Enqueue(one);
                return true;
            });
        }

        private static void Show(VbMesher mesher)
        {
            Wall wall = walls[mesher.at];
            if (mesher.Empty)
            {
                foreach (MeshCollider solid in wall.solids)
                    wallColliders.Remove(solid);
                Remove(wall);
                walls.Remove(mesher.at);
                return;
            }
            if (wall.hash != mesher.hash)
            {
                wall.hash = mesher.hash;
                Object.Destroy(wall.mesh);
                wall.look.sharedMesh = wall.mesh = wall.later;
                wall.later = null;
            }
            for (int kind = 0; kind < 3; kind++)
            {
                if (wall.shapeHashes[kind] == mesher.shapeHashes[kind])
                    continue;
                wall.shapeHashes[kind] = mesher.shapeHashes[kind];
                if (wall.solids[kind] == null)
                {
                    GameObject solid = new GameObject("Solid") { layer = VbMesh.Layer };
                    solid.transform.SetParent(wall.body.transform, false);
                    wall.solids[kind] = solid.AddComponent<MeshCollider>();
                    wall.solids[kind].cookingOptions = Cooking;
                    // Rows of the game's MaterialDatasSO: pitground, woodensupport, rockwall2
                    GorillaSurfaceOverride surface = solid.AddComponent<GorillaSurfaceOverride>();
                    surface.overrideIndex = kind == 0 ? 7 : kind == 1 ? 13 : 1;
                    // The game makes rockwall2 slippery
                    surface.slidePercentageOverride = 0.03f;
                    wallColliders.Add(wall.solids[kind]);
                }
                wall.solids[kind].sharedMesh = mesher.shapes[kind].count == 0 ? null : wall.next[kind];
                (wall.shapes[kind], wall.next[kind]) = (wall.next[kind], wall.shapes[kind]);
            }
        }
        #endregion
    }
}
