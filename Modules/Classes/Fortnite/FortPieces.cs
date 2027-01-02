/*
 * ii's Stupid Menu  Modules/Classes/Fortnite/FortPieces.cs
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
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes.Fortnite
{
    /// <summary>One wall, floor, stair or roof that stands in the world.</summary>
    public sealed class FortPiece : MonoBehaviour, IFortTarget
    {
        public int owner, turn;
        public ushort id;
        public FortMat mat;
        public FortShape shape;
        public Vector3Int cell;
        public float health, age;
        /// <summary>0 is closed, 1 and -1 are open to either side.</summary>
        public int door;

        internal bool grounded, editing;
        internal float placedAt, fallAt, swing;
        internal int reached;
        internal Transform leaf;
        internal Collider leafCollider;
        internal MeshFilter filter;
        internal MeshRenderer look;
        internal MeshCollider solid;
        internal GameObject outline;

        public float MaxHealth => FortGrid.MaxHealth(mat, shape.size);
        public bool Mine => owner == Fort.Me;
        public bool HasDoor => shape.kind == FortKind.Wall && shape.name.Contains("Door");
        public Vector3 Center => transform.position + Vector3.up * (shape.kind == FortKind.Floor ? 0f : FortGrid.Cell.y * 0.5f);

        public void Hit(FortHit hit) => FortPieces.Hit(this, hit);
    }

    /// <summary>Every piece in the world, whoever made it: how it looks, how it grows, breaks and falls. The mod that places them is FortBuilding, and the networking uses the same methods.</summary>
    public static class FortPieces
    {
        public const int Most = 250;
        private const int Stages = 8;
        private const float FallStart = 0.2f, FallStep = 0.12f;

        private static readonly Dictionary<(int, ushort), FortPiece> pieces = new Dictionary<(int, ushort), FortPiece>();
        private static readonly Dictionary<long, FortPiece> slots = new Dictionary<long, FortPiece>();
        private static readonly Dictionary<long, List<(FortPiece piece, int points)>> sides = new Dictionary<long, List<(FortPiece, int)>>();
        private static readonly List<FortPiece> mine = new List<FortPiece>(), growing = new List<FortPiece>(), falling = new List<FortPiece>(), swinging = new List<FortPiece>(), waiting = new List<FortPiece>();
        private static readonly Queue<FortPiece> reach = new Queue<FortPiece>();
        private static readonly Collider[] touched = new Collider[32];
        private static Transform root;
        private static int me, reachStamp = 1;
        private static bool clearing, stale;
        private static float nextBreakSound;

        #region For the networking

        /// <summary>You placed or edited one, opened its door, or it lost health.</summary>
        public static event Action<FortPiece> Placed, Edited, DoorMoved, Damaged;
        /// <summary>One of yours is gone. It still has all its values.</summary>
        public static event Action<FortPiece> Removed;
        /// <summary>You hit a piece of someone else. The owner has to call Hurt with it.</summary>
        public static event Action<FortPiece, FortHit> HitOther;

        public static IEnumerable<FortPiece> All => pieces.Values;
        public static FortPiece Find(int owner, ushort id) => pieces.TryGetValue((owner, id), out FortPiece piece) ? piece : null;

        /// <summary>Puts down a piece of someone. Health below 0 is what a new one has, and age is how many seconds ago it was placed. Null when something else is already there.</summary>
        public static FortPiece Place(int owner, ushort id, FortMat mat, byte shape, Vector3Int cell, int turn, float health = -1f, float age = 0f)
        {
            if (!ToyWorld.Exists || shape >= FortGrid.Shapes.Count || mat > FortMat.Metal || Find(owner, id) != null)
                return null;
            turn &= 3;
            FortPiece there = At(FortGrid.Slot(FortGrid.Shapes[shape].kind, cell, turn));
            if (there != null)
            {
                // Two people built the same thing at once. Everyone keeps the one of the lower actor
                if (there.owner <= owner)
                    return null;
                Take(there, false);
            }
            return Make(owner, id, mat, FortGrid.Shapes[shape], cell, turn, health, age);
        }

        public static void Edit(int owner, ushort id, byte shape, Vector3Int cell, int turn)
        {
            FortPiece piece = Find(owner, id);
            if (piece != null && shape < FortGrid.Shapes.Count && FortGrid.Shapes[shape].kind == piece.shape.kind)
                Reshape(piece, FortGrid.Shapes[shape], cell, turn & 3);
        }

        public static void Remove(int owner, ushort id)
        {
            FortPiece piece = Find(owner, id);
            if (piece != null)
                Take(piece, true);
        }

        public static void RemoveFrom(int owner)
        {
            clearing = true;
            foreach (FortPiece piece in new List<FortPiece>(pieces.Values))
                if (piece.owner == owner)
                    Take(piece, false);
            clearing = false;
            Support(Vector3Int.zero);
        }

        public static void SetHealth(int owner, ushort id, float health)
        {
            FortPiece piece = Find(owner, id);
            if (piece == null)
                return;
            piece.health = Mathf.Min(health, piece.MaxHealth);
            Paint(piece);
        }

        public static void SetDoor(int owner, ushort id, int door)
        {
            FortPiece piece = Find(owner, id);
            if (piece != null)
                MoveDoor(piece, Mathf.Clamp(door, -1, 1));
        }

        /// <summary>Someone else hit one of yours.</summary>
        public static void Hurt(ushort id, FortHit hit)
        {
            FortPiece piece = Find(Fort.Me, id);
            if (piece != null)
                Hurt(piece, hit.structure);
        }

        #endregion

        #region Placing

        public static FortPiece At(long slot) => slots.TryGetValue(slot, out FortPiece piece) ? piece : null;

        public static bool Full => mine.Count >= Most;

        public static FortPiece PlaceMine(FortMat mat, FortKind kind, Vector3Int cell, int turn)
        {
            FortPiece piece = Make(Fort.Me, Fort.NextId(), mat, FortGrid.Plain(kind), cell, turn, -1f, 0f);
            Placed?.Invoke(piece);
            return piece;
        }

        public static void EditMine(FortPiece piece, FortShape shape, Vector3Int cell, int turn)
        {
            Reshape(piece, shape, cell, turn);
            Edited?.Invoke(piece);
        }

        private static FortPiece Make(int owner, ushort id, FortMat mat, FortShape shape, Vector3Int cell, int turn, float health, float age)
        {
            if (root == null)
            {
                Forget();
                me = Fort.Me;
                root = new GameObject("Fortnite Builds").transform;
                root.SetParent(ToyWorld.Root, false);
                ToyWorld.Tick += Update;
                FortLooks.Load();
            }

            GameObject made = new GameObject(shape.name) { layer = Layer };
            made.transform.SetParent(root, false);
            made.transform.localScale = Vector3.one * Fort.World;
            FortPiece piece = made.AddComponent<FortPiece>();
            piece.filter = made.AddComponent<MeshFilter>();
            piece.look = made.AddComponent<MeshRenderer>();
            piece.look.shadowCastingMode = ShadowCastingMode.Off;
            piece.look.receiveShadows = false;
            piece.solid = made.AddComponent<MeshCollider>();
            made.AddComponent<GorillaSurfaceOverride>().overrideIndex = Surface(mat);
            piece.owner = owner;
            piece.id = id;
            piece.mat = mat;
            piece.shape = shape;
            piece.cell = cell;
            piece.turn = turn;
            piece.age = age;
            piece.health = health >= 0f ? health : piece.MaxHealth * FortGrid.StartHealth(mat);
            piece.placedAt = Time.time;
            pieces[(owner, id)] = piece;
            if (owner == Fort.Me)
                mine.Add(piece);
            if (age < FortGrid.BuildTime(mat))
                growing.Add(piece);
            Settle(piece);
            SupportNew(piece);
            FortAssets.Play($"Building/{Name(mat)}.ogg", piece.Center, 0.7f);
            return piece;
        }

        private static void Reshape(FortPiece piece, FortShape shape, Vector3Int cell, int turn)
        {
            float part = piece.health / piece.MaxHealth;
            Unlink(piece);
            piece.shape = shape;
            piece.cell = cell;
            piece.turn = turn;
            piece.health = part * piece.MaxHealth;
            piece.door = 0;
            piece.swing = 0f;
            Settle(piece);
            Support(cell);
            FortAssets.Play("Building/edit_done.ogg", piece.Center, 0.6f);
        }

        private static void Settle(FortPiece piece)
        {
            piece.transform.SetPositionAndRotation(FortGrid.Position(piece.shape.kind, piece.cell, piece.turn), FortGrid.Rotation(piece.turn));
            piece.grounded = Grounded(piece.shape.kind, piece.cell, piece.turn);
            slots[FortGrid.Slot(piece.shape.kind, piece.cell, piece.turn)] = piece;
            foreach (FortLink link in piece.shape.links[piece.turn])
            {
                long key = link.Key(piece.cell);
                if (!sides.TryGetValue(key, out List<(FortPiece, int)> side))
                    sides[key] = side = new List<(FortPiece, int)>(4);
                side.Add((piece, link.points));
            }
            Show(piece);
        }

        private static void Unlink(FortPiece piece)
        {
            long slot = FortGrid.Slot(piece.shape.kind, piece.cell, piece.turn);
            if (At(slot) == piece)
                slots.Remove(slot);
            foreach (FortLink link in piece.shape.links[piece.turn])
            {
                long key = link.Key(piece.cell);
                if (!sides.TryGetValue(key, out List<(FortPiece piece, int)> side))
                    continue;
                for (int i = side.Count - 1; i >= 0; i--)
                    if (side[i].piece == piece)
                        side.RemoveAt(i);
                if (side.Count == 0)
                    sides.Remove(key);
            }
        }

        private static int Layer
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

        // Rows of the game's MaterialDatasSO: woodensupport, rockwall2, metalbare
        private static int Surface(FortMat mat) => mat == FortMat.Wood ? 13 : mat == FortMat.Stone ? 1 : 18;

        public static string Name(FortMat mat) => mat == FortMat.Wood ? "wood" : mat == FortMat.Stone ? "stone" : "metal";

        #endregion

        #region Support

        /// <summary>If the piece would touch the map there.</summary>
        public static bool Grounded(FortKind kind, Vector3Int cell, int turn)
        {
            Quaternion rotation = FortGrid.Rotation(turn);
            Vector3 position = FortGrid.Position(kind, cell, turn), half, up;
            switch (kind)
            {
                case FortKind.Wall: up = new Vector3(0f, 0.9f, 0f); half = new Vector3(1.2f, 1f, 0.1f); break;
                // The grid does not follow the maps, so a floor may float a bit
                case FortKind.Floor: up = new Vector3(0f, -0.15f, 0f); half = new Vector3(1.2f, 0.25f, 1.2f); break;
                case FortKind.Roof: up = new Vector3(0f, 0.1f, 0f); half = new Vector3(1.2f, 0.25f, 1.2f); break;
                default: up = new Vector3(0f, 0.96f, 0f); half = new Vector3(1.2f, 0.15f, 1.6f); rotation *= Quaternion.Euler(-36.87f, 0f, 0f); break;
            }
            int count = Physics.OverlapBoxNonAlloc(position + up, half, touched, rotation, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (touched[i].transform.root != ToyWorld.Root)
                    return true;
            return false;
        }

        /// <summary>If a new piece could stand there: on the map or on another piece.</summary>
        public static bool Holds(FortShape shape, Vector3Int cell, int turn)
        {
            foreach (FortLink link in shape.links[turn])
                if (sides.TryGetValue(link.Key(cell), out List<(FortPiece piece, int points)> side))
                    foreach ((FortPiece piece, int points) in side)
                        if (link.Joins(points) && piece.fallAt == 0f)
                            return true;
            return Grounded(shape.kind, cell, turn);
        }

        /// <summary>Finds the pieces that no longer lead to the ground. They fall one after the other, the closest to the change first.</summary>
        private static void Support(Vector3Int changed)
        {
            stale = false;
            falling.Clear();
            reachStamp++;
            foreach (FortPiece piece in pieces.Values)
                if (piece.grounded)
                {
                    piece.reached = reachStamp;
                    reach.Enqueue(piece);
                }
            Spread();
            foreach (FortPiece piece in mine)
            {
                if (piece.reached == reachStamp)
                {
                    piece.fallAt = 0f;
                    continue;
                }
                if (piece.fallAt == 0f)
                {
                    Vector3Int away = piece.cell - changed;
                    piece.fallAt = Time.time + FallStart + FallStep * (Mathf.Abs(away.x) + Mathf.Abs(away.y) + Mathf.Abs(away.z));
                }
                falling.Add(piece);
            }
        }

        private static void Spread()
        {
            while (reach.Count > 0)
            {
                FortPiece from = reach.Dequeue();
                foreach (FortLink link in from.shape.links[from.turn])
                    foreach ((FortPiece piece, int points) in sides[link.Key(from.cell)])
                        if (piece.reached != reachStamp && link.Joins(points))
                        {
                            piece.reached = reachStamp;
                            reach.Enqueue(piece);
                            if (falling.Count > 0 && falling.Remove(piece))
                                piece.fallAt = 0f;
                        }
            }
        }

        // A new piece can only add ways to the ground, so only what hangs on it has to be looked at
        private static void SupportNew(FortPiece piece)
        {
            if (stale)
            {
                Support(piece.cell);
                return;
            }
            bool held = piece.grounded;
            foreach (FortLink link in piece.shape.links[piece.turn])
                foreach ((FortPiece other, int points) in sides[link.Key(piece.cell)])
                    held |= other.reached == reachStamp && link.Joins(points);
            if (held)
            {
                piece.reached = reachStamp;
                reach.Enqueue(piece);
                Spread();
            }
            else if (piece.Mine)
            {
                piece.fallAt = Time.time + FallStart;
                falling.Add(piece);
            }
        }

        // Nothing else can fall when it did not lead to the ground itself, or when all around it stands on the map
        private static void SupportGone(FortPiece gone)
        {
            bool needed = stale;
            if (!needed && gone.reached == reachStamp)
                foreach (FortLink link in gone.shape.links[gone.turn])
                    if (sides.TryGetValue(link.Key(gone.cell), out List<(FortPiece piece, int points)> side))
                        foreach ((FortPiece piece, int points) in side)
                            needed |= !piece.grounded && link.Joins(points);
            if (needed)
                Support(gone.cell);
        }

        #endregion

        #region Damage

        internal static void Hit(FortPiece piece, FortHit hit)
        {
            if (hit.structure <= 0f)
                return;
            ToyWorld.Sparks(hit.point, Vector3.zero, Dust(piece.mat), 6, 2f, 0.05f, 0.6f);
            if (piece.Mine)
                Hurt(piece, hit.structure);
            else
                HitOther?.Invoke(piece, hit);
        }

        private static void Hurt(FortPiece piece, float damage)
        {
            piece.health -= damage;
            if (piece.health <= 0f)
            {
                Break(piece);
                return;
            }
            Paint(piece);
            Damaged?.Invoke(piece);
        }

        /// <summary>Takes down one of yours.</summary>
        public static void Break(FortPiece piece)
        {
            Take(piece, true);
            Removed?.Invoke(piece);
        }

        private static void Take(FortPiece piece, bool effects)
        {
            if (!pieces.Remove((piece.owner, piece.id)))
                return;
            Unlink(piece);
            mine.Remove(piece);
            growing.Remove(piece);
            falling.Remove(piece);
            swinging.Remove(piece);
            waiting.Remove(piece);
            if (effects)
            {
                Vector3 center = piece.Center;
                Color dust = Dust(piece.mat);
                for (int i = 0; i < 5; i++)
                {
                    Vector3 spot = piece.transform.TransformPoint(Vector3.Scale(piece.filter.sharedMesh != null ? piece.filter.sharedMesh.bounds.extents : Vector3.one, Random.insideUnitSphere)) + center - piece.transform.position;
                    ToyWorld.Sparks(spot, Vector3.zero, Color.Lerp(Color.black, dust, Random.Range(0.7f, 1f)), 5, 3f, 0.16f, 1.1f);
                    ToyWorld.Puff(spot, Random.insideUnitSphere, new Color(dust.r, dust.g, dust.b, 0.45f), 0.9f, 0.7f);
                }
                if (Time.time >= nextBreakSound)
                {
                    nextBreakSound = Time.time + 0.08f;
                    FortAssets.Play($"Building/{Name(piece.mat)}_break.ogg", center, 0.8f);
                }
            }
            piece.gameObject.SetActive(false);
            Object.Destroy(piece.gameObject);
            if (clearing)
                stale = true;
            else
                SupportGone(piece);
        }

        private static Color Dust(FortMat mat) => mat == FortMat.Wood ? new Color32(168, 130, 88, 255) : mat == FortMat.Stone ? new Color32(150, 84, 66, 255) : new Color32(140, 146, 160, 255);

        #endregion

        #region Looks

        /// <summary>The models are done downloading.</summary>
        internal static void ShowAll()
        {
            foreach (FortPiece piece in pieces.Values)
                Show(piece);
        }

        private static void Show(FortPiece piece)
        {
            if (piece.leaf != null)
                Object.Destroy(piece.leaf.gameObject);
            piece.leaf = null;
            if (!FortLooks.Ready)
                return;
            piece.solid.sharedMesh = FortLooks.Solid(piece.shape.part, piece.shape.mirrored);
            piece.solid.enabled = false;
            if (!waiting.Contains(piece))
                waiting.Add(piece);

            if (piece.outline == null && piece.age < FortGrid.BuildTime(piece.mat))
            {
                piece.outline = Child(piece, "Outline", out MeshFilter _, out MeshRenderer look);
                look.sharedMaterial = FortLooks.Blueprint(piece.mat, true);
            }
            if (piece.outline != null)
                piece.outline.GetComponent<MeshFilter>().sharedMesh = FortLooks.Whole(piece.mat, piece.shape.part, piece.shape.mirrored);

            if (piece.HasDoor)
            {
                piece.leaf = Child(piece, "Door", out MeshFilter filter, out MeshRenderer look).transform;
                piece.leaf.gameObject.layer = piece.gameObject.layer;
                // The hinges are where DoorOffset of the game puts them
                piece.leaf.localPosition = new Vector3(piece.shape.name.EndsWith("C") || piece.shape.name == "HalfWallDoor" ? -0.72f : -2f, 0f, 0f);
                filter.sharedMesh = FortLooks.Whole(piece.mat, FortGrid.DoorPart, false);
                look.sharedMaterial = FortLooks.Paint(piece.mat, FortGrid.DoorPart, 0, piece.turn);
                MeshCollider solid = piece.leaf.gameObject.AddComponent<MeshCollider>();
                solid.sharedMesh = FortLooks.Solid(FortGrid.DoorPart, false);
                solid.enabled = false;
                piece.leafCollider = solid;
                piece.leaf.gameObject.AddComponent<GorillaSurfaceOverride>().overrideIndex = Surface(piece.mat);
                if (!swinging.Contains(piece))
                    swinging.Add(piece);
            }
            Paint(piece);
            Hide(piece, piece.editing);
        }

        private static GameObject Child(FortPiece piece, string name, out MeshFilter filter, out MeshRenderer look)
        {
            GameObject child = new GameObject(name) { layer = ToyPlayer.PropLayer };
            child.transform.SetParent(piece.transform, false);
            filter = child.AddComponent<MeshFilter>();
            look = child.AddComponent<MeshRenderer>();
            look.shadowCastingMode = ShadowCastingMode.Off;
            look.receiveShadows = false;
            return child;
        }

        internal static void Hide(FortPiece piece, bool hidden)
        {
            piece.editing = hidden;
            piece.look.enabled = !hidden;
            if (piece.outline != null)
                piece.outline.SetActive(!hidden);
            if (piece.leaf != null)
                piece.leaf.GetComponent<MeshRenderer>().enabled = !hidden;
        }

        private static int Stage(FortPiece piece) => Mathf.Clamp(Mathf.CeilToInt(piece.age / FortGrid.BuildTime(piece.mat) * Stages), 1, Stages);

        private static void Paint(FortPiece piece)
        {
            if (!FortLooks.Ready)
                return;
            float time = FortGrid.BuildTime(piece.mat), start = FortGrid.StartHealth(piece.mat);
            float left = piece.health / (piece.MaxHealth * Mathf.Lerp(start, 1f, piece.age / time));
            int damage = left > 0.66f ? 0 : left > 0.33f ? 1 : 2;
            if (piece.age >= time)
            {
                piece.filter.sharedMesh = FortLooks.Whole(piece.mat, piece.shape.part, piece.shape.mirrored);
                piece.look.sharedMaterial = FortLooks.Paint(piece.mat, piece.shape.part, damage, piece.turn);
                return;
            }
            // Parts of a mesh without a material are not drawn, so the number of materials is how far it is built
            piece.filter.sharedMesh = FortLooks.Steps(piece.mat, piece.shape.part, piece.shape.mirrored);
            piece.look.sharedMaterials = FortLooks.PaintSteps(piece.mat, piece.shape.part, damage, piece.turn, Stage(piece));
        }

        #endregion

        #region Every frame

        private static void Update(float delta)
        {
            if (root == null)
            {
                Forget();
                return;
            }

            if (me != Fort.Me)
            {
                me = Fort.Me;
                stale = true;
                foreach (FortPiece piece in mine)
                {
                    pieces.Remove((piece.owner, piece.id));
                    piece.owner = me;
                    pieces[(me, piece.id)] = piece;
                }
            }

            for (int i = growing.Count - 1; i >= 0; i--)
            {
                FortPiece piece = growing[i];
                float time = FortGrid.BuildTime(piece.mat);
                int stage = Stage(piece);
                piece.age += delta;
                piece.health = Mathf.Min(piece.MaxHealth, piece.health + piece.MaxHealth * (1f - FortGrid.StartHealth(piece.mat)) / time * delta);
                if (piece.age >= time)
                {
                    growing.RemoveAt(i);
                    Object.Destroy(piece.outline);
                    piece.outline = null;
                    Paint(piece);
                    Fort.Guest = !piece.Mine;
                    FortAssets.Play($"Building/{Name(piece.mat)}_done.ogg", piece.Center, 0.45f);
                    Fort.Guest = false;
                    ToyWorld.Sparks(piece.Center, Vector3.up * 0.4f, new Color32(255, 236, 170, 255), 8, 1.5f, 0.03f, 0.5f);
                }
                else if (Stage(piece) != stage)
                    Paint(piece);
            }

            if (falling.Count > 0)
                for (int i = mine.Count - 1; i >= 0; i--)
                    if (i < mine.Count && mine[i].fallAt > 0f && Time.time >= mine[i].fallAt)
                        Break(mine[i]);

            for (int i = waiting.Count - 1; i >= 0; i--)
            {
                FortPiece piece = waiting[i];
                if (InBody(piece, Vector3.zero) && !Lift(piece))
                    continue;
                piece.solid.enabled = true;
                waiting.RemoveAt(i);
            }

            for (int i = swinging.Count - 1; i >= 0; i--)
            {
                FortPiece piece = swinging[i];
                if (piece.swing != piece.door)
                {
                    piece.swing = Mathf.MoveTowards(piece.swing, piece.door, delta * 4f);
                    piece.leafCollider.enabled = false;
                }
                piece.leaf.localRotation = Quaternion.Euler(0f, piece.swing * 95f, 0f);
                Vector3 middle = piece.leaf.TransformPoint(new Vector3(0.72f, 1.1f, 0f));
                if (piece.swing != piece.door || (ToyPlayer.Head - middle).sqrMagnitude < 0.36f * ToyPlayer.Scale * ToyPlayer.Scale)
                    continue;
                piece.leafCollider.enabled = true;
                swinging.RemoveAt(i);
            }
        }

        #endregion

        #region Not getting stuck

        // Real hits need the collider on, and then the game already pushes. So this looks at the triangles itself
        private static bool InBody(FortPiece piece, Vector3 moved)
        {
            float scale = ToyPlayer.Scale, radius = 0.17f * scale;
            Vector3 head = ToyPlayer.Head + moved;
            if ((head - piece.Center).sqrMagnitude > 9f * Mathf.Max(1f, scale * scale))
                return false;
            float size = Fort.World;
            FortLooks.Triangles(piece.shape.part, piece.shape.mirrored, out Vector3[] points, out int[] corners);
            for (int step = 0; step < 3; step++)
            {
                Vector3 spot = piece.transform.InverseTransformPoint(head + Vector3.down * (0.25f * step * scale));
                for (int i = 0; i < corners.Length; i += 3)
                    if ((Closest(spot, points[corners[i]], points[corners[i + 1]], points[corners[i + 2]]) - spot).sqrMagnitude * size * size < radius * radius)
                        return true;
            }
            return false;
        }

        /// <summary>A ramp or floor that comes up under you lifts you on top of it, like in the game.</summary>
        private static bool Lift(FortPiece piece)
        {
            if (!piece.Mine || piece.shape.kind == FortKind.Wall || Time.time > piece.placedAt + 0.1f)
                return false;
            for (int i = 1; i <= 6; i++)
            {
                Vector3 up = Vector3.up * (0.1f * i * ToyPlayer.Scale);
                if (InBody(piece, up))
                    continue;
                Vector3 local = piece.transform.InverseTransformPoint(ToyPlayer.Head + up);
                float surface = piece.shape.kind == FortKind.Floor ? 0f : piece.shape.kind == FortKind.Stair ? (local.z + 2.56f) * 0.75f : 0.5f;
                if (local.y < surface || Physics.CheckSphere(ToyPlayer.Head + up, 0.12f * ToyPlayer.Scale, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                    return false;
                Vector3 velocity = ToyPlayer.Velocity;
                velocity.y = Mathf.Max(0f, velocity.y);
                ToyPlayer.Carry(iiMenu.Core.References.BodyCollider.transform.position + up, velocity);
                return true;
            }
            return false;
        }

        /// <summary>The closest point to p on a triangle.</summary>
        public static Vector3 Closest(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 ab = b - a, ac = c - a, ap = p - a;
            float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
            if (d1 <= 0f && d2 <= 0f)
                return a;
            Vector3 bp = p - b;
            float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
            if (d3 >= 0f && d4 <= d3)
                return b;
            float vc = d1 * d4 - d3 * d2;
            if (vc <= 0f && d1 >= 0f && d3 <= 0f)
                return a + ab * (d1 / (d1 - d3));
            Vector3 cp = p - c;
            float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
            if (d6 >= 0f && d5 <= d6)
                return c;
            float vb = d5 * d2 - d1 * d6;
            if (vb <= 0f && d2 >= 0f && d6 <= 0f)
                return a + ac * (d2 / (d2 - d6));
            float va = d3 * d6 - d5 * d4;
            if (va <= 0f && d4 - d3 >= 0f && d5 - d6 >= 0f)
                return b + (c - b) * ((d4 - d3) / (d4 - d3 + d5 - d6));
            float all = va + vb + vc;
            return a + ab * (vb / all) + ac * (vc / all);
        }

        #endregion

        #region Doors

        /// <summary>Opens or closes the door a hand is at. False when there is none.</summary>
        public static bool UseDoor(Vector3 hand)
        {
            foreach (FortPiece piece in pieces.Values)
            {
                if (piece.leaf is null || piece.leaf == null)
                    continue;
                if (!AtDoor(piece, hand))
                    continue;
                MoveDoor(piece, piece.door != 0 ? 0 : piece.transform.InverseTransformPoint(ToyPlayer.Head).z > 0f ? 1 : -1);
                DoorMoved?.Invoke(piece);
                return true;
            }
            return false;
        }

        public static void ShowDoors(Vector3 hand)
        {
            foreach (FortPiece piece in pieces.Values)
                if (!(piece.leaf is null) && piece.leaf != null)
                    FortPrompts.Show(piece.leaf.TransformPoint(new Vector3(0.75f, 1.3f, 0f)), "LG", piece.door != 0 ? "Close Door" : "Open Door", AtDoor(piece, hand));
        }

        private static bool AtDoor(FortPiece piece, Vector3 hand)
        {
            Vector3 local = piece.leaf.InverseTransformPoint(hand);
            return local.x >= -0.3f && local.x <= 1.8f && local.y >= 0f && local.y <= 2.6f && Mathf.Abs(local.z) <= 0.7f;
        }

        private static void MoveDoor(FortPiece piece, int door)
        {
            if (piece.door == door || !piece.HasDoor)
                return;
            piece.door = door;
            if (piece.leaf != null && !swinging.Contains(piece))
                swinging.Add(piece);
            FortAssets.Play(door == 0 ? "Building/door_close.ogg" : "Building/door_open.ogg", piece.Center, 0.7f);
        }

        #endregion

        private static void Forget()
        {
            ToyWorld.Tick -= Update;
            pieces.Clear();
            slots.Clear();
            sides.Clear();
            mine.Clear();
            growing.Clear();
            falling.Clear();
            swinging.Clear();
            waiting.Clear();
            stale = false;
        }

        /// <summary>Takes away all of yours, and everything when there is no networking to keep the rest for.</summary>
        public static void Clear()
        {
            clearing = true;
            foreach (FortPiece piece in new List<FortPiece>(mine))
            {
                Take(piece, false);
                Removed?.Invoke(piece);
            }
            clearing = false;
            if (Fort.Networked)
                return;
            if (root != null)
                Object.Destroy(root.gameObject);
            root = null;
            Forget();
            FortLooks.Free();
        }
    }
}
