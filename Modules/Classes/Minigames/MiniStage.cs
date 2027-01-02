/*
 * ii's Stupid Menu  Modules/Classes/Minigames/MiniStage.cs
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

using iiMenu.Modules.Classes.Fortnite;
using iiMenu.Modules.Classes.Toys;
using iiMenu.Modules.Classes.Training;
using iiMenu.Core;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Minigames
{
    /// <summary>Shows an arena and everything in it, and makes it solid. Nothing of it exists for people who did not join.</summary>
    public sealed class MiniStage
    {
        private const float CellSize = 2f;

        private sealed class Body : MonoBehaviour, IToyTarget
        {
            public int actor;
            public Action<int, float> hit;
            public Vector3 Center => transform.position;
            public void Hit(ToyHit hit)
            {
                if (hit.damage > 0f)
                {
                    ToyWorld.Say(hit.point + Vector3.up * 0.2f, Mathf.RoundToInt(hit.damage).ToString(), Color.white, 0.6f);
                    HitMarks.Hit(hit.point, hit.damage);
                    this.hit(actor, hit.damage);
                }
            }
        }

        private sealed class Look
        {
            public Body body;
            public Collider solid;
            public GameObject mark, bot, weapon, spinner;
            public Transform[] arms;
            public MeshRenderer markLook;
            public byte held;
            public bool leftHand;
            public Vector3 head, forward = Vector3.forward, left, right;
            public int seen;
        }

        private readonly MiniMatch match;
        private readonly MiniArena arena;
        private readonly ConcurrentQueue<Action> ready = new ConcurrentQueue<Action>();
        private volatile bool gone;
        private readonly Transform root;
        private readonly GameObject[] tiles;
        private readonly MeshRenderer[] tileLooks;
        private readonly Color32[] tileColors;
        private readonly GameObject[] pickups;
        private readonly Dictionary<(MiniShape, Vector3, bool), Mesh> shapes = new Dictionary<(MiniShape, Vector3, bool), Mesh>();
        private readonly Dictionary<int, Material> paints = new Dictionary<int, Material>();
        private readonly Dictionary<int, Look> looks = new Dictionary<int, Look>();
        private readonly Dictionary<ushort, ToyMonster> mobs = new Dictionary<ushort, ToyMonster>();
        private readonly List<ushort> goneMobs = new List<ushort>();
        private readonly List<int> goneLooks = new List<int>();
        private readonly List<Object> owned = new List<Object>();
        private readonly Func<int, VRRig> rigOf;
        private Transform lava, zone;
        private Material lavaPaint, zonePaint;
        private readonly float clears;
        private readonly MiniProps props;
        private int frame;
        private float takeAt;

        public MiniStage(MiniMatch match, Func<int, VRRig> rigOf)
        {
            this.match = match;
            this.rigOf = rigOf;
            arena = match.Arena;
            root = new GameObject("iiMenu_Minigame").transform;
            root.SetParent(ToyWorld.Root, false);
            root.position = match.Origin;
            clears = match.OnMap ? 0f : arena.reach + arena.height;
            props = new MiniProps(root, BodyOf);

            BuildStatic();
            tiles = new GameObject[arena.tiles.Count];
            tileLooks = new MeshRenderer[tiles.Length];
            tileColors = new Color32[tiles.Length];
            for (int i = 0; i < tiles.Length; i++)
                BuildTile(i);
            pickups = new GameObject[arena.pickups.Count];
            for (int i = 0; i < pickups.Length; i++)
                pickups[i] = BuildPickup(arena.pickups[i]);
            ToyKit.Flush();
        }

        #region Arena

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

        private static float Light(Vector3 normal) => 0.5f + 0.5f * Vector3.Dot(normal, new Vector3(0.35f, 0.85f, -0.4f));

        /// <summary>A flat shaded mesh. Big faces get a faint checker, since a plain one gives no feeling of distance in a headset.</summary>
        private sealed class Shaper
        {
            private readonly List<Vector3> points = new List<Vector3>();
            private readonly List<Vector2> uvs = new List<Vector2>();
            private readonly List<int> triangles = new List<int>();

            private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 color, float light)
            {
                int start = points.Count;
                points.Add(a);
                points.Add(b);
                points.Add(c);
                points.Add(d);
                Vector2 uv = ToyKit.Shade(color, light);
                for (int i = 0; i < 4; i++)
                    uvs.Add(uv);
                triangles.Add(start);
                triangles.Add(start + 1);
                triangles.Add(start + 2);
                triangles.Add(start);
                triangles.Add(start + 2);
                triangles.Add(start + 3);
            }

            private void Face(Vector3 corner, Vector3 across, Vector3 up, Color32 color, bool glow)
            {
                float width = across.magnitude, height = up.magnitude;
                float light = glow ? 1f : Mathf.Min(Light(Vector3.Cross(up, across).normalized), 0.93f);
                int columns = glow ? 1 : Mathf.Clamp(Mathf.CeilToInt(width / CellSize), 1, 50), rows = glow ? 1 : Mathf.Clamp(Mathf.CeilToInt(height / CellSize), 1, 50);
                across /= columns;
                up /= rows;
                for (int x = 0; x < columns; x++)
                    for (int y = 0; y < rows; y++)
                    {
                        Vector3 at = corner + across * x + up * y;
                        Quad(at, at + up, at + up + across, at + across, color, light + (columns + rows > 2 && (x + y) % 2 == 0 ? 0.067f : 0f));
                    }
            }

            public void Add(MiniBlock block, bool atZero = false)
            {
                Vector3 half = block.size * 0.5f, middle = atZero ? Vector3.zero : block.center;
                Quaternion turn = Quaternion.Euler(0f, atZero ? 0f : block.yaw, 0f);
                Vector3 x = turn * Vector3.right, y = Vector3.up, z = turn * Vector3.forward;
                Vector3 P(float a, float b, float c) => middle + x * (a * half.x) + y * (b * half.y) + z * (c * half.z);
                if (block.shape == MiniShape.Box)
                {
                    Face(P(-1, 1, -1), x * block.size.x, z * block.size.z, block.color, block.glow);
                    Face(P(-1, -1, 1), x * block.size.x, z * -block.size.z, block.color, block.glow);
                    Face(P(-1, -1, -1), x * block.size.x, y * block.size.y, block.color, block.glow);
                    Face(P(1, -1, 1), x * -block.size.x, y * block.size.y, block.color, block.glow);
                    Face(P(1, -1, -1), z * block.size.z, y * block.size.y, block.color, block.glow);
                    Face(P(-1, -1, 1), z * -block.size.z, y * block.size.y, block.color, block.glow);
                    return;
                }

                int sides = block.shape == MiniShape.Hex ? 6 : block.size.x > 8f ? 32 : 14;
                for (int i = 0; i < sides; i++)
                {
                    float a = i * Mathf.PI * 2f / sides, b = (i + 1) * Mathf.PI * 2f / sides, c = (a + b) * 0.5f;
                    Vector3 from = turn * new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * half.x, to = turn * new Vector3(Mathf.Sin(b), 0f, Mathf.Cos(b)) * half.x, up = Vector3.up * half.y;
                    Quad(middle + from - up, middle + from + up, middle + to + up, middle + to - up, block.color, block.glow ? 1f : Light(turn * new Vector3(Mathf.Sin(c), 0f, Mathf.Cos(c))));
                    // Rings, for the same reason as the checker
                    int rings = block.glow ? 1 : Mathf.Clamp(Mathf.CeilToInt(half.x / CellSize), 1, 24);
                    for (int ring = 0; ring < rings; ring++)
                    {
                        float inner = (float)ring / rings, outer = (ring + 1f) / rings, shade = block.glow ? 1f : 0.88f + (rings > 1 && (ring + i / Mathf.Max(1, sides / 8)) % 2 == 0 ? 0.067f : 0f);
                        Quad(middle + from * inner + up, middle + from * inner + up, middle + to * outer + up, middle + from * outer + up, block.color, shade);
                        if (ring > 0)
                            Quad(middle + from * inner + up, middle + to * inner + up, middle + to * outer + up, middle + from * inner + up, block.color, shade);
                        Quad(middle + from * outer - up, middle + to * outer - up, middle + to * inner - up, middle + from * inner - up, block.color, block.glow ? 1f : 0.08f);
                    }
                }
            }

            public Mesh Build()
            {
                Mesh mesh = new Mesh { name = "iiMenu_Minigame" };
                if (points.Count > 65000)
                    mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(points);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        private GameObject Make(string name, Mesh mesh, Material material, Transform parent)
        {
            GameObject made = new GameObject(name);
            made.transform.SetParent(parent, false);
            made.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = made.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return made;
        }

        private T Own<T>(T asset) where T : Object
        {
            owned.Add(asset);
            return asset;
        }

        private GameObject Solid(Transform parent)
        {
            GameObject made = new GameObject("Solid") { layer = Layer };
            made.transform.SetParent(parent, false);
            made.AddComponent<GorillaSurfaceOverride>().overrideIndex = 13;
            return made;
        }

        private void BuildStatic()
        {
            Shaper shaper = new Shaper();
            GameObject straight = Solid(root);
            foreach (MiniBlock block in arena.blocks)
            {
                if (block.stuff == MiniStuff.Plain)
                    shaper.Add(block);
                if (block.ghost)
                    continue;
                if (block.shape == MiniShape.Box && block.yaw == 0f)
                {
                    BoxCollider box = straight.AddComponent<BoxCollider>();
                    box.center = block.center;
                    box.size = block.size;
                    continue;
                }
                GameObject solid = Solid(root);
                solid.transform.localPosition = block.center;
                solid.transform.localRotation = Quaternion.Euler(0f, block.yaw, 0f);
                Collide(solid, block);
            }
            Make("Arena", Own(shaper.Build()), ToyKit.Solid, root);
            _ = ToyKit.Solid;
            if (arena.models.Count > 0 || arena.blocks.Exists(block => block.stuff > MiniStuff.Hidden))
                Task.Run(Furnish);
        }

        // Runs on another thread, since it would stop the game for a moment
        private void Furnish()
        {
            try
            {
                MiniSurface surface = new MiniSurface(arena);
                foreach (MiniBlock block in arena.blocks)
                    if (block.stuff > MiniStuff.Hidden && !gone)
                        surface.Add(block);
                IEnumerator<(Mesh mesh, Material material)> parts = surface.Build().GetEnumerator();
                void Next()
                {
                    if (!parts.MoveNext())
                        return;
                    Make("Arena", Own(parts.Current.mesh), parts.Current.material, root);
                    ready.Enqueue(Next);
                }
                ready.Enqueue(Next);
                foreach (IGrouping<string, MiniModel> models in arena.models.GroupBy(model => model.key))
                {
                    if (gone)
                        return;
                    ToyMesh made = models.First().make().Prepare();
                    ready.Enqueue(() =>
                    {
                        ToyKit.Flush();
                        Mesh mesh = Own(made.Build());
                        Material[] materials = mesh.subMeshCount > 1 ? ToyKit.Lined : new[] { ToyKit.Solid };
                        foreach (MiniModel model in models)
                        {
                            GameObject copy = Make("Model", mesh, ToyKit.Solid, root);
                            copy.GetComponent<MeshRenderer>().sharedMaterials = materials;
                            copy.transform.localPosition = model.at;
                            copy.transform.localRotation = Quaternion.Euler(0f, model.yaw, 0f);
                        }
                    });
                }
            }
            catch (Exception exception)
            {
                if (!gone)
                    Logs.LogError($"Could not furnish the arena: {exception}");
            }
        }

        private Mesh ShapeOf(MiniBlock block, bool solid)
        {
            (MiniShape, Vector3, bool) key = (block.shape, block.size, solid);
            if (shapes.TryGetValue(key, out Mesh mesh))
                return mesh;
            Shaper shaper = new Shaper();
            block.color = new Color32(255, 255, 255, 255);
            block.glow = solid;
            shaper.Add(block, true);
            return shapes[key] = Own(shaper.Build());
        }

        private void Collide(GameObject solid, MiniBlock block)
        {
            if (block.shape == MiniShape.Box)
            {
                solid.AddComponent<BoxCollider>().size = block.size;
                return;
            }
            MeshCollider collider = solid.AddComponent<MeshCollider>();
            collider.sharedMesh = ShapeOf(block, true);
            collider.convex = true;
        }

        private void BuildTile(int index)
        {
            MiniBlock block = arena.tiles[index];
            GameObject tile = block.ghost ? new GameObject("Tile") : Solid(root);
            tile.transform.SetParent(root, false);
            tile.transform.localPosition = block.center;
            tile.transform.localRotation = Quaternion.Euler(0f, block.yaw, 0f);
            if (!block.ghost)
                Collide(tile, block);
            tiles[index] = tile;
            tile.AddComponent<MeshFilter>().sharedMesh = ShapeOf(block, block.glow);
            MeshRenderer look = tileLooks[index] = tile.AddComponent<MeshRenderer>();
            look.shadowCastingMode = ShadowCastingMode.Off;
            look.receiveShadows = false;
            tileColors[index] = match.Mode.TileColor(index);
            look.sharedMaterial = Paint(tileColors[index]);
            tile.SetActive(match.Mode.TileShown(index));
        }

        // One material per color, so tiles of the same color are drawn together
        private Material Paint(Color32 color)
        {
            int key = color.r << 16 | color.g << 8 | color.b;
            if (!paints.TryGetValue(key, out Material paint))
                paints[key] = paint = Own(new Material(ToyKit.Solid) { color = color });
            return paint;
        }

        private GameObject BuildPickup(MiniPickup pickup)
        {
            GameObject holder = new GameObject("Pickup");
            holder.transform.SetParent(root, false);
            holder.transform.localPosition = pickup.at;
            Color32 color = pickup.weapon != 0 ? new Color32(255, 200, 70, 255) : pickup.health != 0 ? new Color32(110, 230, 110, 255) : new Color32(90, 180, 255, 255);
            GameObject ring = new ToyMesh().Tube(Vector3.zero, Vector3.up * 0.03f, 0.3f, 0.3f, color, 18, true).Make("Ring", holder.transform);
            ring.transform.localPosition = Vector3.down * 0.45f;
            GameObject item = new GameObject("Item");
            item.transform.SetParent(holder.transform, false);
            if (pickup.weapon != 0 && MiniWeapons.IndexOf(pickup.weapon) is int weapon && weapon >= 0)
            {
                ToyHolder.MakeModel(ToyArsenal.All[weapon], out GameObject model, out _, out AudioSource loop);
                if (loop != null)
                    Object.Destroy(loop.gameObject);
                model.transform.SetParent(item.transform, false);
                model.transform.localPosition = Vector3.back * 0.15f;
            }
            else
                FortAssets.Spawn(pickup.health != 0 ? "Health/medkit.fnm" : "Health/shield.fnm", item.transform).transform.localPosition = Vector3.down * 0.15f;
            return holder;
        }

        #endregion

        #region Every frame

        public void Update(bool playing)
        {
            frame++;
            float start = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - start < 0.002f && ready.TryDequeue(out Action made))
                made();
            float delta = Time.deltaTime;
            MiniMode mode = match.Mode;
            for (int i = 0; i < tiles.Length; i++)
            {
                bool shown = mode.TileShown(i);
                if (tiles[i].activeSelf != shown)
                {
                    tiles[i].SetActive(shown);
                    if (!shown && match.Phase == MiniPhase.Playing)
                        ToyWorld.Puff(tiles[i].transform.position, Vector3.down * 2f, (Color)tileColors[i] * new Color(1f, 1f, 1f, 0.6f), 1.2f, 0.35f);
                }
                if (!shown)
                    continue;
                Color32 color = mode.TileColor(i);
                if (color.r == tileColors[i].r && color.g == tileColors[i].g && color.b == tileColors[i].b)
                    continue;
                tileColors[i] = color;
                tileLooks[i].sharedMaterial = Paint(color);
            }

            Pickups(mode);
            Lava(mode.Lava, delta);
            Zone(mode);
            Players(mode, playing, delta);
            Mobs(delta);
            props.Update(mode.Props, match.world.Me);
            ToyKit.Flush();
        }

        private void Pickups(MiniMode mode)
        {
            if (pickups.Length == 0)
                return;
            bool wants = match.Mine?.In == true && match.Phase == MiniPhase.Playing && Time.time > takeAt, leftGrip = ToyPlayer.Grip(true), rightGrip = ToyPlayer.Grip(false);
            ToyPlayer.Hand(true, out Vector3 left, out _);
            ToyPlayer.Hand(false, out Vector3 right, out _);
            float turn = Time.time * 70f, reach = 0.6f * ToyPlayer.Scale;
            for (int i = 0; i < pickups.Length; i++)
            {
                bool shown = mode.PickupShown(i);
                if (pickups[i].activeSelf != shown)
                    pickups[i].SetActive(shown);
                if (!shown)
                    continue;
                Transform item = pickups[i].transform;
                Vector3 at = item.position;
                if ((at - ToyPlayer.Head).sqrMagnitude > 1600f)
                    continue;
                item.GetChild(1).localRotation = Quaternion.Euler(0f, turn + i * 40f, 0f);
                item.GetChild(1).localPosition = Vector3.up * (Mathf.Sin(Time.time * 2f + i) * 0.05f);
                if (!wants || !(leftGrip && ((left - at).magnitude < reach || (ToyPlayer.Head - at).magnitude < reach * 1.5f) || rightGrip && ((right - at).magnitude < reach || (ToyPlayer.Head - at).magnitude < reach * 1.5f)))
                    continue;
                takeAt = Time.time + 0.4f;
                wants = false;
                match.Take(i);
            }
        }

        private void Lava(float height, float delta)
        {
            bool shown = !float.IsNaN(height);
            if (lava == null)
            {
                if (!shown)
                    return;
                const int size = 64;
                Texture2D picture = Own(new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat });
                for (int x = 0; x < size; x++)
                    for (int y = 0; y < size; y++)
                    {
                        // Four copies blended together, so it repeats without a seam
                        float u = (float)x / size, v = (float)y / size;
                        float N(float a, float b) => Mathf.PerlinNoise(a * 5f + 10f, b * 5f + 10f) * 0.65f + Mathf.PerlinNoise(a * 13f + 40f, b * 13f + 40f) * 0.35f;
                        float heat = N(u, v) * (1f - u) * (1f - v) + N(u - 1f, v) * u * (1f - v) + N(u, v - 1f) * (1f - u) * v + N(u - 1f, v - 1f) * u * v;
                        float crack = Mathf.Clamp01(1f - Mathf.Abs(heat - 0.5f) * 9f);
                        picture.SetPixel(x, y, Color.Lerp(new Color(0.62f, 0.12f, 0.03f), new Color(1f, 0.78f, 0.2f), crack));
                    }
                picture.Apply(true, true);
                lavaPaint = Own(new Material(ToyPlayer.UnlitShader) { mainTexture = picture });
                lavaPaint.SetFloat("_Cull", 0f);
                MeshRenderer made = ToyKit.Quad("Lava", root, lavaPaint);
                lava = made.transform;
                lava.localRotation = Quaternion.Euler(90f, 0f, 0f);
                float width = arena.reach * 2f + 80f;
                lava.localScale = new Vector3(width, width, 1f);
                lavaPaint.mainTextureScale = Vector2.one * (width / 7f);
            }
            if (lava.gameObject.activeSelf != shown)
                lava.gameObject.SetActive(shown);
            if (!shown)
                return;
            lava.localPosition = new Vector3(0f, height, 0f);
            lavaPaint.mainTextureOffset = new Vector2(Time.time * 0.02f % 1f, Mathf.Sin(Time.time * 0.2f) * 0.1f);
            if (UnityEngine.Random.value < delta * 12f)
            {
                Vector2 near = UnityEngine.Random.insideUnitCircle * 12f;
                Vector3 at = new Vector3(ToyPlayer.Head.x + near.x, root.position.y + height, ToyPlayer.Head.z + near.y);
                ToyWorld.Sparks(at, Vector3.up, new Color(1f, 0.6f, 0.15f), 2, 2.5f, 0.05f, 1f);
            }
        }

        private void Zone(MiniMode mode)
        {
            bool shown = mode.Zone(out Vector3 middle, out float radius);
            if (zone == null)
            {
                if (!shown)
                    return;
                Texture2D fade = Own(new Texture2D(1, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp });
                for (int y = 0; y < 32; y++)
                    fade.SetPixel(0, y, new Color(0.62f, 0.3f, 1f, y % 4 == 0 ? 0.5f : 0.28f * (1f - y / 40f)));
                fade.Apply(false, true);
                zonePaint = Own(ToyKit.Blended(fade, false));
                const int sides = 64;
                List<Vector3> points = new List<Vector3>();
                List<Vector2> uvs = new List<Vector2>();
                List<int> triangles = new List<int>();
                for (int i = 0; i <= sides; i++)
                {
                    float angle = i * Mathf.PI * 2f / sides;
                    points.Add(new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)));
                    points.Add(new Vector3(Mathf.Sin(angle), 1f, Mathf.Cos(angle)));
                    uvs.Add(new Vector2(0.5f, 0f));
                    uvs.Add(new Vector2(0.5f, 1f));
                    if (i == sides)
                        continue;
                    triangles.AddRange(new[] { i * 2, i * 2 + 1, i * 2 + 3, i * 2, i * 2 + 3, i * 2 + 2 });
                }
                Mesh mesh = Own(new Mesh { name = "iiMenu_MinigameZone" });
                mesh.SetVertices(points);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                zone = Make("Zone", mesh, zonePaint, root).transform;
            }
            if (zone.gameObject.activeSelf != shown)
                zone.gameObject.SetActive(shown);
            if (!shown)
                return;
            zone.localPosition = new Vector3(middle.x, -4f, middle.z);
            zone.localScale = new Vector3(Mathf.Max(radius, 0.05f), arena.height + 30f, Mathf.Max(radius, 0.05f));
        }

        #endregion

        #region Players and bots

        private static readonly Color32[] botColors =
        {
            new Color32(222, 92, 82, 255), new Color32(84, 148, 226, 255), new Color32(96, 190, 110, 255), new Color32(232, 180, 72, 255),
            new Color32(168, 112, 222, 255), new Color32(76, 196, 196, 255), new Color32(232, 128, 176, 255), new Color32(150, 156, 170, 255)
        };

        private void Players(MiniMode mode, bool playing, float delta)
        {
            MiniPlayer me = match.Mine;
            foreach (MiniPlayer player in match.Roster)
            {
                if (!player.playing)
                    continue;
                bool mine = player == me;
                if (!looks.TryGetValue(player.actor, out Look look))
                    looks[player.actor] = look = new Look { head = match.Origin + player.place + Vector3.up * MiniMatch.BotHeight };
                look.seen = frame;

                Vector3 head;
                float scale = 1f;
                if (player.Bot)
                {
                    bool near = (player.body.head + match.Origin - look.head).sqrMagnitude < 9f;
                    float blend = near ? 1f - Mathf.Exp(-12f * delta) : 1f;
                    look.head = Vector3.Lerp(look.head, match.Origin + player.body.head, blend);
                    look.forward = Vector3.Slerp(look.forward, player.body.forward, blend);
                    look.left = Vector3.Lerp(look.left, player.body.left - player.body.head, blend);
                    look.right = Vector3.Lerp(look.right, player.body.right - player.body.head, blend);
                    head = look.head;
                    ShowBot(player, look);
                }
                else if (mine)
                    head = ToyPlayer.Head;
                else
                {
                    VRRig rig = rigOf(player.actor);
                    if (rig == null)
                    {
                        Hide(look);
                        continue;
                    }
                    head = rig.headMesh.transform.position;
                    scale = rig.scaleFactor;
                }

                ShowMark(mode, player, look, head, scale, mine);
                if (mine)
                    continue;
                ShowTarget(mode, player, me, look, head, scale, playing);
                ShowWeapon(player, look, scale);
            }

            goneLooks.Clear();
            foreach (KeyValuePair<int, Look> pair in looks)
                if (pair.Value.seen != frame)
                    goneLooks.Add(pair.Key);
            foreach (int actor in goneLooks)
            {
                Remove(looks[actor]);
                looks.Remove(actor);
            }
        }

        private bool BodyOf(int actor, out Vector3 head, out Quaternion facing, out float scale)
        {
            head = default;
            facing = Quaternion.identity;
            scale = 1f;
            Vector3 forward;
            if (actor == match.world.Me)
                (head, forward, scale) = (ToyPlayer.Head, ToyPlayer.Forward, ToyPlayer.Scale);
            else if (actor >= MiniMatch.FirstBot && looks.TryGetValue(actor, out Look look))
                (head, forward) = (look.head, look.forward);
            else if (rigOf(actor) is VRRig rig && rig != null)
                (head, forward, scale) = (rig.headMesh.transform.position, rig.headMesh.transform.forward, rig.scaleFactor);
            else
                return false;
            forward.y = 0f;
            if (forward.sqrMagnitude > 1e-4f)
                facing = Quaternion.LookRotation(forward);
            return true;
        }

        private static void Hide(Look look)
        {
            if (look.body != null)
                look.body.gameObject.SetActive(false);
            if (look.weapon != null)
                look.weapon.SetActive(false);
            if (look.mark != null)
                look.mark.SetActive(false);
        }

        private void ShowMark(MiniMode mode, MiniPlayer player, Look look, Vector3 head, float scale, bool mine)
        {
            bool shown = mode.Mark(player, out Color32 color) && !mine;
            if (look.mark == null)
            {
                if (!shown)
                    return;
                look.mark = new ToyMesh().Tube(Vector3.zero, Vector3.up * 0.18f, 0f, 0.1f, new Color32(255, 255, 255, 255), 4).Make("Mark", root);
                look.markLook = look.mark.GetComponent<MeshRenderer>();
            }
            if (look.mark.activeSelf != shown)
                look.mark.SetActive(shown);
            if (!shown)
                return;
            look.markLook.sharedMaterial = Paint(color);
            look.mark.transform.position = head + Vector3.up * ((0.42f + Mathf.Sin(Time.time * 3f) * 0.03f) * scale);
            look.mark.transform.rotation = Quaternion.Euler(0f, Time.time * 90f, 0f);
            look.mark.transform.localScale = Vector3.one * scale;
        }

        private void ShowTarget(MiniMode mode, MiniPlayer player, MiniPlayer me, Look look, Vector3 head, float scale, bool playing)
        {
            bool hittable = playing && player.In && me != null && me.In && match.Phase == MiniPhase.Playing && mode.CanHit(player, me);
            if (look.body == null)
            {
                if (!hittable)
                    return;
                GameObject made = new GameObject("Target") { layer = ToyPlayer.PropLayer };
                made.transform.SetParent(root, false);
                CapsuleCollider capsule = made.AddComponent<CapsuleCollider>();
                capsule.radius = 0.19f;
                capsule.height = 0.8f;
                look.solid = capsule;
                Physics.IgnoreCollision(capsule, iiMenu.Core.References.BodyCollider);
                Physics.IgnoreCollision(capsule, iiMenu.Core.References.HeadCollider);
                look.body = made.AddComponent<Body>();
                look.body.actor = player.actor;
                look.body.hit = match.Hit;
                ToyWorld.Targets.Add(look.body);
            }
            if (look.body.gameObject.activeSelf != hittable)
            {
                look.body.gameObject.SetActive(hittable);
                if (hittable)
                    ToyWorld.Targets.Add(look.body);
                else
                    ToyWorld.Targets.Remove(look.body);
            }
            look.body.transform.position = head + Vector3.down * (0.2f * scale);
            look.body.transform.localScale = Vector3.one * scale;
        }

        private void ShowWeapon(MiniPlayer player, Look look, float scale)
        {
            if (look.held != player.weapon)
            {
                if (look.weapon != null)
                    Object.Destroy(look.weapon);
                look.weapon = null;
                look.held = player.weapon;
                if (MiniWeapons.IndexOf(player.weapon) is int index && index >= 0)
                {
                    ToyHolder.MakeModel(ToyArsenal.All[index], out look.weapon, out look.spinner, out AudioSource loop);
                    if (loop != null)
                        Object.Destroy(loop.gameObject);
                }
            }
            if (look.weapon == null)
                return;
            bool shown = player.In;
            if (look.weapon.activeSelf != shown)
                look.weapon.SetActive(shown);
            if (!shown)
                return;
            Vector3 position;
            Quaternion rotation;
            if (player.Bot)
            {
                position = look.head + look.right;
                rotation = Quaternion.LookRotation(look.forward);
            }
            else if (!ToyPlayer.RigHand(rigOf(player.actor), look.leftHand, out position, out rotation))
                return;
            bool melee = MiniArms.Of(player.weapon).melee;
            look.weapon.transform.SetPositionAndRotation(position, rotation * Quaternion.Euler(melee ? -48f : 0f, 0f, 0f));
            look.weapon.transform.localScale = Vector3.one * scale;
        }

        /// <summary>Where a shot came from tells which hand the weapon is in.</summary>
        public void ShotFrom(int actor, Vector3 from)
        {
            if (!looks.TryGetValue(actor, out Look look) || !(rigOf(actor) is VRRig rig) || rig == null)
                return;
            if (ToyPlayer.RigHand(rig, true, out Vector3 left, out _) && ToyPlayer.RigHand(rig, false, out Vector3 right, out _))
                look.leftHand = (left - from).sqrMagnitude < (right - from).sqrMagnitude;
        }

        private void ShowBot(MiniPlayer bot, Look look)
        {
            if (look.bot == null)
            {
                Color32 color = botColors[(bot.actor - MiniMatch.FirstBot) % botColors.Length], dark = Color32.Lerp(color, new Color32(20, 22, 28, 255), 0.55f), skin = new Color32(64, 58, 60, 255);
                look.bot = new GameObject("Bot");
                look.bot.transform.SetParent(root, false);
                GameObject body = new ToyMesh()
                    .Ball(new Vector3(0f, -0.24f, -0.02f), new Vector3(0.19f, 0.26f, 0.16f), color, 8, 14)
                    .Ball(new Vector3(0f, -0.21f, 0.05f), new Vector3(0.14f, 0.18f, 0.11f), skin, 8, 14)
                    .Ball(new Vector3(0f, -0.52f, -0.02f), new Vector3(0.16f, 0.1f, 0.15f), dark, 6, 12).Make("Body", look.bot.transform);
                body.transform.localPosition = Vector3.zero;
                new ToyMesh()
                    .Ball(Vector3.zero, new Vector3(0.14f, 0.14f, 0.14f), color, 8, 14)
                    .Ball(new Vector3(0f, -0.02f, 0.06f), new Vector3(0.105f, 0.1f, 0.1f), skin, 8, 14)
                    .Ball(new Vector3(0.045f, 0.02f, 0.14f), new Vector3(0.024f, 0.03f, 0.02f), new Color32(250, 250, 250, 255), 6, 8, true)
                    .Ball(new Vector3(-0.045f, 0.02f, 0.14f), new Vector3(0.024f, 0.03f, 0.02f), new Color32(250, 250, 250, 255), 6, 8, true)
                    .Ball(new Vector3(0.045f, 0.018f, 0.157f), new Vector3(0.011f, 0.014f, 0.01f), new Color32(20, 20, 24, 255), 5, 6)
                    .Ball(new Vector3(-0.045f, 0.018f, 0.157f), new Vector3(0.011f, 0.014f, 0.01f), new Color32(20, 20, 24, 255), 5, 6)
                    .Ball(new Vector3(0.14f, 0.01f, 0f), new Vector3(0.03f, 0.045f, 0.04f), skin, 5, 8)
                    .Ball(new Vector3(-0.14f, 0.01f, 0f), new Vector3(0.03f, 0.045f, 0.04f), skin, 5, 8).Make("Head", look.bot.transform);
                look.arms = new Transform[2];
                for (int i = 0; i < 2; i++)
                {
                    look.arms[i] = new ToyMesh().Tube(Vector3.zero, Vector3.forward, 0.055f, 0.045f, color, 8).Ball(Vector3.forward, new Vector3(0.06f, 0.06f, 0.1f), skin, 6, 8).Make("Arm", look.bot.transform).transform;
                }
            }
            bool shown = bot.In || match.Phase != MiniPhase.Playing || bot.back <= 0f;
            if (look.bot.activeSelf != shown)
                look.bot.SetActive(shown);
            if (!shown)
                return;
            Vector3 flat = new Vector3(look.forward.x, 0f, look.forward.z);
            Quaternion facing = flat.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(flat) : Quaternion.identity;
            look.bot.transform.SetPositionAndRotation(look.head, facing);
            look.bot.transform.GetChild(1).rotation = Quaternion.LookRotation(look.forward);
            for (int i = 0; i < 2; i++)
            {
                Vector3 shoulder = look.head + facing * new Vector3(i == 0 ? -0.17f : 0.17f, -0.14f, 0f), hand = look.head + (i == 0 ? look.left : look.right), way = hand - shoulder;
                if (way.sqrMagnitude < 1e-4f)
                    continue;
                look.arms[i].SetPositionAndRotation(shoulder, Quaternion.LookRotation(way));
                look.arms[i].localScale = new Vector3(1f, 1f, way.magnitude);
            }
        }

        private static void Remove(Look look)
        {
            if (look.body != null)
                ToyWorld.Targets.Remove(look.body);
            foreach (GameObject part in new[] { look.body != null ? look.body.gameObject : null, look.mark, look.bot, look.weapon })
                if (part != null)
                    Object.Destroy(part);
        }

        private void Mobs(float delta)
        {
            foreach (MiniMob mob in match.Mode.Mobs)
            {
                if (!mobs.TryGetValue(mob.id, out ToyMonster monster) || monster == null)
                {
                    monster = mobs[mob.id] = ToyMonster.SpawnGuest((ToyMonsterKind)mob.kind, 100);
                    monster.Owner = ToyNet.RoundOwner;
                    monster.Id = mob.id;
                    ToyHunters.AddGuest(monster);
                }
                monster.Receive(match.Origin + mob.at, mob.way, mob.facing, 64);
            }
            goneMobs.Clear();
            foreach (KeyValuePair<ushort, ToyMonster> pair in mobs)
                if (!HasMob(pair.Key))
                    goneMobs.Add(pair.Key);
            foreach (ushort id in goneMobs)
            {
                RemoveMob(mobs[id], true);
                mobs.Remove(id);
            }
        }

        private bool HasMob(ushort id)
        {
            foreach (MiniMob mob in match.Mode.Mobs)
                if (mob.id == id)
                    return true;
            return false;
        }

        private static void RemoveMob(ToyMonster monster, bool shown)
        {
            if (monster == null)
                return;
            if (shown)
                monster.Vanish();
            ToyHunters.Remove(monster);
        }

        #endregion

        public void Remove()
        {
            if (root != null && clears > 0f)
                ToyWorld.ClearMarks(root.position, clears);
            props.Remove();
            foreach (Look look in looks.Values)
                Remove(look);
            foreach (ToyMonster monster in mobs.Values)
                RemoveMob(monster, false);
            if (root != null)
                Object.Destroy(root.gameObject);
            gone = true;
            foreach (Object asset in owned)
                if (asset != null)
                    Object.Destroy(asset);
        }
    }
}
