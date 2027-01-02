/*
 * ii's Stupid Menu  Modules/Classes/Props/SandboxProp.cs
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

using iiMenu.Modules.Classes.Making;
using iiMenu.Modules.Classes.Toys;
using iiMenu.Modules.Classes.Training;
using iiMenu.Core;
using iiMenu.Libraries.Audio;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using static iiMenu.Modules.Classes.Toys.ToyKit;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes.Props
{
    public enum PropMatter : byte { Wood, Metal, Soft, Rubber, Card, Melon, Balloon }

    /// <summary>One kind of prop of the Prop Sandbox: how it looks, and how it falls and breaks.</summary>
    public sealed class PropDesign
    {
        public struct Hull
        {
            public char shape;
            public Vector3 center, size;
        }

        public string name, group;
        public PropMatter matter;
        /// <summary>Health of 0 never breaks. Fragile is how fast it can hit something, and 0 is as fast as you want.</summary>
        public float mass, health, fragile, blast;
        public bool stand = true;
        public Func<bool, ToyMesh> model;
        public Hull[] hulls;

        private static Hull Box(float x, float y, float z, float wide, float high, float deep) => new Hull { shape = 'b', center = new Vector3(x, y, z), size = new Vector3(wide, high, deep) };
        private static Hull Ball(float y, float radius) => new Hull { shape = 'o', center = Vector3.up * y, size = Vector3.one * radius };
        private static Hull Can(float radius, float low, float high) => new Hull { shape = 'c', center = Vector3.up * low, size = new Vector3(radius, high - low, radius) };

        private static PropDesign Of(string name, string group, PropMatter matter, float mass, float health, Func<ToyMesh> model, params Hull[] hulls) =>
            new PropDesign { name = name, group = group, matter = matter, mass = mass, health = health, model = _ => model(), hulls = hulls };

        private static PropDesign With(PropDesign design, Action<PropDesign> change)
        {
            change(design);
            return design;
        }

        public const string Containers = "Containers", Furniture = "Furniture", Street = "Street", Fun = "Fun";
        public static readonly string[] Groups = { Containers, Furniture, Street, Fun };

        // Saved and sent as numbers below 64, so only add new ones at the end
        public static readonly PropDesign[] All =
        {
            Of("Wooden Crate", Containers, PropMatter.Wood, 4f, 45f, () => ToyModels.WoodenCrate(0.5f, false), Box(0f, 0.25f, 0f, 0.5f, 0.5f, 0.5f)),
            Of("Big Crate", Containers, PropMatter.Wood, 12f, 110f, () => ToyModels.WoodenCrate(1f, true), Box(0f, 0.5f, 0f, 1f, 1f, 1f)),
            Of("Metal Crate", Containers, PropMatter.Metal, 14f, 0f, ToyModels.MetalCrate, Box(0f, 0.23f, 0f, 0.8f, 0.46f, 0.48f)),
            Of("Cardboard Box", Containers, PropMatter.Card, 1f, 14f, ToyModels.CardboardBox, Box(0f, 0.18f, 0f, 0.48f, 0.36f, 0.38f)),
            Of("Oil Drum", Containers, PropMatter.Metal, 10f, 0f, ToyModels.OilDrum, Can(0.295f, 0f, 0.86f)),
            Of("Trash Can", Containers, PropMatter.Metal, 3.5f, 0f, ToyModels.TrashCan, Can(0.25f, 0f, 0.66f)),
            Of("Wheelie Bin", Containers, PropMatter.Rubber, 6f, 0f, ToyModels.WheelieBin, Box(0f, 0.5f, 0f, 0.56f, 1f, 0.62f)),

            Of("Chair", Furniture, PropMatter.Wood, 3f, 35f, ToyModels.Chair, Box(0f, 0.235f, 0f, 0.42f, 0.47f, 0.42f), Box(0f, 0.7f, 0.22f, 0.4f, 0.48f, 0.07f)),
            Of("Bar Stool", Furniture, PropMatter.Metal, 3f, 0f, ToyModels.Stool, Can(0.19f, 0f, 0.685f)),
            Of("Table", Furniture, PropMatter.Wood, 9f, 70f, ToyModels.Table, Box(0f, 0.66f, 0f, 1.24f, 0.12f, 0.72f), Box(-0.53f, 0.3f, -0.27f, 0.08f, 0.6f, 0.08f), Box(0.53f, 0.3f, -0.27f, 0.08f, 0.6f, 0.08f), Box(-0.53f, 0.3f, 0.27f, 0.08f, 0.6f, 0.08f), Box(0.53f, 0.3f, 0.27f, 0.08f, 0.6f, 0.08f)),
            Of("Shelf", Furniture, PropMatter.Wood, 11f, 80f, ToyModels.Shelf, Box(-0.405f, 0.75f, 0f, 0.03f, 1.5f, 0.3f), Box(0.405f, 0.75f, 0f, 0.03f, 1.5f, 0.3f), Box(0f, 0.75f, 0.14f, 0.8f, 1.5f, 0.02f), Box(0f, 1.48f, 0f, 0.88f, 0.05f, 0.33f), Box(0f, 0.05f, 0f, 0.8f, 0.1f, 0.3f), Box(0f, 0.54f, 0f, 0.8f, 0.03f, 0.28f), Box(0f, 0.98f, 0f, 0.8f, 0.03f, 0.28f)),
            Of("Sofa", Furniture, PropMatter.Soft, 16f, 160f, ToyModels.Sofa, Box(0f, 0.23f, 0f, 1.66f, 0.46f, 0.78f), Box(0f, 0.6f, 0.31f, 1.6f, 0.46f, 0.22f), Box(-0.84f, 0.3f, 0f, 0.2f, 0.6f, 0.78f), Box(0.84f, 0.3f, 0f, 0.2f, 0.6f, 0.78f)),
            With(Of("Floor Lamp", Furniture, PropMatter.Metal, 3.5f, 30f, null, Can(0.155f, 0f, 0.05f), Box(0f, 0.65f, 0f, 0.04f, 1.2f, 0.04f), Can(0.19f, 1.2f, 1.48f)), lamp => (lamp.model, lamp.stand) = (ToyModels.FloorLamp, false)),
            Of("Bathtub", Furniture, PropMatter.Metal, 20f, 0f, ToyModels.Bathtub, Box(0f, 0.08f, 0f, 1f, 0.16f, 0.56f), Box(0f, 0.19f, 0f, 1.1f, 0.08f, 0.56f), Box(-0.6f, 0.38f, 0f, 0.08f, 0.44f, 0.5f), Box(0.66f, 0.4f, 0f, 0.08f, 0.48f, 0.5f), Box(0f, 0.38f, -0.33f, 1.2f, 0.44f, 0.07f), Box(0f, 0.38f, 0.33f, 1.2f, 0.44f, 0.07f)),

            Of("Traffic Cone", Street, PropMatter.Rubber, 1.5f, 0f, ToyModels.TrafficCone, Box(0f, 0.02f, 0f, 0.38f, 0.04f, 0.38f), Can(0.1f, 0.04f, 0.69f)),
            Of("Tire", Street, PropMatter.Rubber, 5f, 0f, ToyModels.Tire, Can(0.33f, 0f, 0.2f)),
            Of("Pallet", Street, PropMatter.Wood, 7f, 60f, ToyModels.Pallet, Box(0f, 0.073f, 0f, 1.2f, 0.146f, 0.8f)),
            Of("Road Barrier", Street, PropMatter.Metal, 6f, 0f, ToyModels.RoadBarrier, Box(0f, 0.55f, 0f, 1.24f, 0.72f, 0.06f), Box(-0.5f, 0.02f, 0f, 0.06f, 0.04f, 0.52f), Box(0.5f, 0.02f, 0f, 0.06f, 0.04f, 0.52f), Box(-0.5f, 0.12f, 0f, 0.04f, 0.2f, 0.36f), Box(0.5f, 0.12f, 0f, 0.04f, 0.2f, 0.36f)),
            With(Of("Stop Sign", Street, PropMatter.Metal, 6f, 0f, ToyModels.StopSign, Can(0.2f, 0f, 0.07f), Box(0f, 0.7f, 0f, 0.05f, 1.3f, 0.05f), Box(0f, 1.42f, -0.02f, 0.5f, 0.5f, 0.05f)), sign => sign.stand = false),
            Of("Park Bench", Street, PropMatter.Wood, 14f, 120f, ToyModels.Bench, Box(0f, 0.44f, -0.05f, 1.5f, 0.05f, 0.4f), Box(0f, 0.68f, 0.24f, 1.5f, 0.32f, 0.08f), Box(-0.6f, 0.21f, 0f, 0.06f, 0.42f, 0.56f), Box(0.6f, 0.21f, 0f, 0.06f, 0.42f, 0.56f)),
            With(Of("Explosive Barrel", Street, PropMatter.Metal, 8f, 25f, ToyModels.ExplosiveBarrel, Can(0.295f, 0f, 0.86f)), barrel => barrel.blast = 3.5f),
            With(Of("Gas Bottle", Street, PropMatter.Metal, 5f, 30f, ToyModels.GasBottle, Can(0.155f, 0f, 0.54f)), gas => gas.blast = 3f),

            With(Of("Beach Ball", Fun, PropMatter.Rubber, 0.4f, 18f, ToyModels.BeachBall, Ball(0.24f, 0.24f)), ball => ball.stand = false),
            With(Of("Basketball", Fun, PropMatter.Rubber, 0.7f, 0f, ToyModels.Basketball, Ball(0.125f, 0.125f)), ball => ball.stand = false),
            With(Of("Watermelon", Fun, PropMatter.Melon, 3f, 8f, ToyModels.Watermelon, Ball(0.15f, 0.15f), Box(0f, 0.15f, 0f, 0.4f, 0.16f, 0.16f)), melon => (melon.fragile, melon.stand) = (5f, false)),
            With(Of("Balloon", Fun, PropMatter.Balloon, 0.2f, 1f, ToyModels.PartyBalloon, Ball(0.56f, 0.15f)), balloon => balloon.stand = false),
            With(Of("Trampoline", Fun, PropMatter.Metal, 14f, 0f, ToyModels.Trampoline, Can(0.98f, 0.24f, ToyModels.TrampolineBed), Box(0f, 0.12f, 0f, 1.1f, 0.24f, 1.1f)), trampoline => trampoline.stand = false),
            With(Of("Rubber Duck", Fun, PropMatter.Rubber, 0.3f, 0f, ToyModels.RubberDuck, Box(0f, 0.08f, 0f, 0.18f, 0.16f, 0.28f), Box(0f, 0.22f, -0.06f, 0.14f, 0.14f, 0.14f)), duck => duck.stand = false),
            With(Of("Dynamite", Fun, PropMatter.Wood, 1f, 12f, ToyModels.Dynamite, Can(0.09f, 0f, 0.27f)), dynamite => (dynamite.blast, dynamite.stand) = (4f, false))
        };

        public static readonly int Lamp = Index("Floor Lamp"), Gas = Index("Gas Bottle"), Duck = Index("Rubber Duck"), Dynamite = Index("Dynamite"), Trampoline = Index("Trampoline");

        private static int Index(string name) => Array.FindIndex(All, design => design.name == name);
    }

    /// <summary>A prop of the Prop Sandbox: yours, or a copy of one that belongs to someone else.</summary>
    public sealed class SandboxProp : MonoBehaviour, IToyTarget
    {
        public const int MostAnywhere = 60;
        public const ushort Lit = 64, Burning = 128, Frozen = 256;
#if LEGAL || LEGAL_DEBUG
        private static readonly bool Carries = false;
#else
        private static readonly bool Carries = true;
#endif
        private const float Fastest = 22f, Fuse = 3f, Leak = 2.5f, DragTimeout = 0.6f, Lead = 0.25f;

        public static readonly List<SandboxProp> Mine = new List<SandboxProp>();
        private static readonly List<SandboxProp> everyone = new List<SandboxProp>();
        private static readonly Dictionary<int, Mesh> meshes = new Dictionary<int, Mesh>();
        private static readonly Dictionary<int, ToyMesh> models = new Dictionary<int, ToyMesh>();
        private static readonly Queue<GameObject> pieces = new Queue<GameObject>();
        private static PhysicsMaterial bouncy, sprung;
        private static Task lighting;
        private static SandboxProp lightingFor;
        private static int builtFrame;
        private static float bouncedAt;

        public int Kind { get; private set; }
        private PropDesign design;
        private PropThing thing;
        private Rigidbody body;
        private Renderer look;
        private MeshFilter filter;
        private Mesh relit;
        private ToyMesh model;
        private Vector3 litUp = Vector3.up;
        private GameObject stand;
        private Light lamp;
        private ToyGrab grab;
        private float health, burnUntil, soundAt, dragUntil, ledUntil, tellAt, smokeAt;
        private bool held, broken, shownLit, trigger, primary;
        private int dragger;
        private PropTrack drag;
        private Vector3 lastCenter, speed;

        private bool Guest => thing.actor != 0;
        /// <summary>Somebody else set it to kinematic, like the gravity gloves.</summary>
        private bool Taken => !Guest && body.isKinematic && !held && dragger == 0 && !IsFrozen;
        public bool IsFrozen => (thing.extra & Frozen) != 0;
        public Vector3 Center => look.bounds.center;

        private void Flag(ushort bit, bool on) => thing.extra = (ushort)(on ? thing.extra | bit : thing.extra & ~bit);

        #region Making

        public static Mesh Shape(int kind, bool lit = false)
        {
            int key = kind * 2 + (lit ? 1 : 0);
            if (meshes.TryGetValue(key, out Mesh known) && known != null)
                return known;
            ToyMesh model = models[key] = PropDesign.All[kind].model(lit).Turns();
            return Keep(key, model.Build(true));
        }

        /// <summary>Like Shape, but makes no more than one new one in a frame. Gives null when it is not ready.</summary>
        public static Mesh ShapeSoon(int kind, bool lit = false)
        {
            if (meshes.TryGetValue(kind * 2 + (lit ? 1 : 0), out Mesh known) && known != null)
                return known;
            if (builtFrame == Time.frameCount)
                return null;
            builtFrame = Time.frameCount;
            return Shape(kind, lit);
        }

        private static Mesh Keep(int key, Mesh made)
        {
            OwnedAssets.Track(ToyWorld.Root.gameObject, made);
            return meshes[key] = made;
        }

        // A tube with flat ends, which rolls and stands like the real thing
        private static Mesh CanShape(Vector3 size)
        {
            int key = -1 - Mathf.RoundToInt(size.x * 1000f) * 4096 - Mathf.RoundToInt(size.y * 1000f);
            if (meshes.TryGetValue(key, out Mesh known) && known != null)
                return known;
            const int sides = 16;
            Vector3[] points = new Vector3[sides * 2];
            int[] triangles = new int[sides * 6];
            for (int i = 0; i < sides; i++)
            {
                Vector3 way = Quaternion.Euler(0f, i * 360f / sides, 0f) * Vector3.forward * size.x;
                points[i] = way;
                points[i + sides] = way + Vector3.up * size.y;
                int next = (i + 1) % sides;
                new[] { i, next, i + sides, next, next + sides, i + sides }.CopyTo(triangles, i * 6);
            }
            return Keep(key, new Mesh { vertices = points, triangles = triangles });
        }

        private static PhysicsMaterial Material(ref PhysicsMaterial material, string name, float bounce)
        {
            if (material == null)
            {
                material = new PhysicsMaterial(name) { dynamicFriction = 0.6f, staticFriction = 0.6f, bounciness = bounce, bounceCombine = PhysicsMaterialCombine.Maximum };
                OwnedAssets.Track(ToyWorld.Root.gameObject, material);
            }
            return material;
        }

        private static void AddHulls(GameObject to, PropDesign design, int exclude)
        {
            bool springs = design == PropDesign.All[PropDesign.Trampoline], bounces = design.matter == PropMatter.Rubber && design.mass < 1f;
            foreach (PropDesign.Hull hull in design.hulls)
            {
                Collider made;
                if (hull.shape == 'b')
                {
                    BoxCollider box = to.AddComponent<BoxCollider>();
                    (box.center, box.size) = (hull.center, hull.size);
                    made = box;
                }
                else if (hull.shape == 'o')
                {
                    SphereCollider ball = to.AddComponent<SphereCollider>();
                    (ball.center, ball.radius) = (hull.center, hull.size.x);
                    made = ball;
                }
                else
                {
                    GameObject part = to;
                    if (hull.center != Vector3.zero)
                    {
                        part = new GameObject("Can") { layer = to.layer };
                        part.transform.SetParent(to.transform, false);
                        part.transform.localPosition = hull.center;
                    }
                    MeshCollider can = part.AddComponent<MeshCollider>();
                    can.convex = true;
                    can.sharedMesh = CanShape(hull.size);
                    made = can;
                }
                if (springs && hull.shape == 'c')
                    made.sharedMaterial = Material(ref sprung, "iiMenu_Trampoline", 0.92f);
                else if (bounces)
                    made.sharedMaterial = Material(ref bouncy, "iiMenu_Rubber", 0.75f);
                made.excludeLayers = exclude;
            }
        }

        private static SandboxProp Make(int kind, Mesh mesh, PropThing thing, Vector3 position, Quaternion rotation)
        {
            PropDesign design = PropDesign.All[kind];
            GameObject made = new GameObject("iiMenu_" + design.name) { layer = ToyPlayer.PropLayer };
            made.transform.SetParent(ToyWorld.Root, false);
            made.transform.SetPositionAndRotation(position, rotation);
            MeshFilter filter = made.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            MeshRenderer renderer = made.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = Lined;
            AddHulls(made, design, 0);

            int players = 1 << References.BodyCollider.gameObject.layer | 1 << References.HeadCollider.gameObject.layer;
            SandboxProp prop = made.AddComponent<SandboxProp>();
            if (Carries && design.stand)
            {
                // Hands and the body only notice the layers of the map, so there is a second set of colliders just for them
                int mask = ToyPlayer.MapMask, layer = 0;
                while (layer < 31 && (mask & 1 << layer) == 0)
                    layer++;
                prop.stand = new GameObject("Stand") { layer = layer };
                prop.stand.SetActive(false);
                prop.stand.transform.SetParent(made.transform, false);
                AddHulls(prop.stand, design, ~players);
            }

            (prop.Kind, prop.design, prop.thing, prop.look, prop.health, prop.filter, prop.model) = (kind, design, thing, renderer, design.health, filter, models[kind * 2]);
            prop.body = made.AddComponent<Rigidbody>();
            prop.body.mass = design.mass;
            prop.body.maxAngularVelocity = 20f;
            // The layer of the props ignores itself in the game
            prop.body.includeLayers = ToyPlayer.PropMask;
            prop.body.collisionDetectionMode = CollisionDetectionMode.Continuous;
            prop.body.isKinematic = thing.actor != 0 || prop.IsFrozen;
            prop.body.interpolation = thing.actor != 0 ? RigidbodyInterpolation.None : RigidbodyInterpolation.Interpolate;
            if (design.matter == PropMatter.Balloon)
                (prop.body.useGravity, prop.body.linearDamping, prop.body.angularDamping) = (false, 1.6f, 1.5f);
            Bounds size = mesh.bounds;
            prop.grab = new ToyGrab { smallest = 0.999f, center = size.center, half = size.extents, blocked = hand => prop.Nearest(hand) != prop };
            prop.lastCenter = prop.Center;
            ToyWorld.Targets.Add(prop);
            everyone.Add(prop);
            return prop;
        }

        public static SandboxProp Spawn(int kind, Vector3 position, Quaternion rotation, bool frozen = false, bool lit = false)
        {
            Mesh mesh = Shape(kind);
            PropThing thing = PropNet.Add(PropKind.Sandbox, position, rotation, 1f, (ushort)(kind | (frozen ? Frozen : 0) | (lit ? Lit : 0)));
            SandboxProp prop = Make(kind, mesh, thing, position, rotation);
            Mine.Add(prop);
            return prop;
        }

        /// <summary>The copy of a prop of someone else, or null while its mesh has to wait.</summary>
        public static GameObject Copy(PropThing thing)
        {
            Mesh mesh = ShapeSoon(thing.extra & 63);
            return mesh == null ? null : Make(thing.extra & 63, mesh, thing, thing.position, thing.rotation).gameObject;
        }

        public void Remove()
        {
            broken = true;
            Mine.Remove(this);
            PropNet.Remove(thing);
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            grab.Release();
            Destroy(relit);
            Mine.Remove(this);
            everyone.Remove(this);
            ToyWorld.Targets.Remove(this);
        }

        #endregion

        #region Breaking

        public void Hit(ToyHit hit)
        {
            if (broken)
                return;
            HitMarks.Hit(hit.point, hit.damage);
            if (Guest)
            {
                PropNet.Poke(thing, hit);
                return;
            }
            if (!body.isKinematic)
                body.AddForceAtPosition(hit.push * Mathf.Min(1f, 5f / design.mass), hit.point, ForceMode.VelocityChange);
            if (!hit.blast)
                Knock(hit.point, 0.5f);
            if (design.health <= 0f)
                return;
            health -= hit.damage;
            if (health > 0f)
                return;
            if (Kind == PropDesign.Gas && !hit.blast && burnUntil <= 0f)
                Burn(Leak);
            else if (Kind != PropDesign.Gas || hit.blast)
                Break(hit.push);
        }

        private void Burn(float seconds)
        {
            burnUntil = Time.time + seconds;
            Flag(Burning, true);
            ToyWorld.Play("click", Center, 0.6f, 1.4f);
        }

        private void Break(Vector3 push)
        {
            PropNet.Broke(thing.id);
            Shatter(push);
            Remove();
        }

        /// <summary>What everyone sees when it breaks.</summary>
        public void Shatter(Vector3 push)
        {
            Vector3 middle = Center;
            if (design.blast > 0f)
            {
                float reach = design.blast;
                if (Guest)
                    ToyWorld.Explode(middle, reach, 0f, guest: true);
                else
                    ToyWorld.Later(0.08f, () => ToyWorld.Explode(middle, reach, 90f, tell: false));
                return;
            }
            string share = Guest ? null : SharedSounds.Toys;
            (string sound, float pitch, Color color, int count, Func<ToyMesh> piece) = design.matter switch
            {
                PropMatter.Wood => ("break", 1f, new Color(0.7f, 0.48f, 0.27f), 8, ToyModels.Splinter),
                PropMatter.Soft => ("break", 0.8f, new Color(0.3f, 0.62f, 0.64f), 8, ToyModels.Splinter),
                PropMatter.Card => ("break", 1.5f, new Color(0.8f, 0.62f, 0.42f), 6, ToyModels.CardPiece),
                PropMatter.Melon => ("pat", 0.6f, new Color(0.95f, 0.25f, 0.28f), 7, ToyModels.MelonPiece),
                PropMatter.Metal => ("clang", 1f, new Color(0.8f, 0.8f, 0.84f), 5, ToyModels.Scrap),
                _ => ("bounce", 2f, new Color(0.95f, 0.3f, 0.35f), 0, (Func<ToyMesh>)null)
            };
            ToyWorld.Play(sound, middle, 0.8f, pitch, share);
            ToyWorld.Sparks(middle, push * 0.05f, color, 22, 3.2f, 0.05f, 0.9f);
            for (int i = 0; i < count; i++)
                Piece(-1 - (int)design.matter, piece, push);
        }

        private void Piece(int key, Func<ToyMesh> shape, Vector3 push)
        {
            while (pieces.Count > 0 && (pieces.Peek() == null || pieces.Count >= 40))
                Destroy(pieces.Dequeue());
            if (!meshes.TryGetValue(key, out Mesh mesh) || mesh == null)
                mesh = Keep(key, shape().Build());
            Bounds size = Size;
            GameObject made = new GameObject("iiMenu_Piece") { layer = ToyPlayer.PropLayer };
            made.transform.SetParent(ToyWorld.Root, false);
            made.transform.SetPositionAndRotation(transform.TransformPoint(size.center + Vector3.Scale(size.extents * 0.7f, new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), Random.Range(-1f, 1f)))), Random.rotation);
            made.AddComponent<MeshFilter>().sharedMesh = mesh;
            made.AddComponent<MeshRenderer>().sharedMaterials = Lined;
            BoxCollider box = made.AddComponent<BoxCollider>();
            (box.center, box.size) = (mesh.bounds.center, mesh.bounds.size * 0.9f);
            Rigidbody loose = made.AddComponent<Rigidbody>();
            loose.mass = 0.2f;
            loose.linearVelocity = body.linearVelocity * 0.5f + Vector3.ClampMagnitude(push, 8f) * 0.3f + Random.insideUnitSphere * 2f + Vector3.up;
            loose.angularVelocity = Random.insideUnitSphere * 12f;
            Destroy(made, 3f + Random.value);
            pieces.Enqueue(made);
        }

        private Bounds Size => new Bounds(grab.center, grab.half * 2f);

        private void Knock(Vector3 point, float volume)
        {
            if (Time.time < soundAt)
                return;
            soundAt = Time.time + 0.12f;
            string sound = design.matter switch { PropMatter.Metal => "clang", PropMatter.Rubber => "bounce", PropMatter.Wood => "thud", _ => "pat" };
            ToyWorld.Play(sound, point, volume, Mathf.Clamp(1.35f - design.mass * 0.03f, 0.75f, 1.3f) * Random.Range(0.94f, 1.06f));
        }

        private void OnCollisionEnter(Collision hit)
        {
            if (Guest || broken || held || hit.contactCount == 0 || (1 << hit.gameObject.layer & (ToyPlayer.MapMask | ToyPlayer.PropMask)) == 0)
                return;
            float strength = hit.relativeVelocity.magnitude;
            if (design.fragile > 0f && strength > design.fragile)
                Break(-hit.relativeVelocity * 0.3f);
            else if (strength > 1.2f)
                Knock(hit.GetContact(0).point, Mathf.Clamp(strength * 0.09f, 0.08f, 0.7f));
        }

        #endregion

        #region Moving

        private SandboxProp Nearest(int hand)
        {
            ToyPlayer.Hand(hand == 0, out Vector3 position, out _);
            SandboxProp best = null;
            float closest = float.MaxValue;
            foreach (SandboxProp prop in everyone)
            {
                if (!prop.Free)
                    continue;
                Bounds size = prop.Size;
                // Of two that are as close, the smaller one
                float away = Mathf.Sqrt(size.SqrDistance(prop.transform.InverseTransformPoint(position))) + size.extents.magnitude * 0.02f;
                if (away < closest)
                    (best, closest) = (prop, away);
            }
            return best;
        }

        private bool Free => PropSandbox.On && !broken && !Taken && !(Guest && (IsFrozen || thing.hand != 0));

        private void Update()
        {
            if (!ToyPlayer.Ready || broken)
                return;
            float delta = Mathf.Max(Time.deltaTime, 0.001f);
            grab.Update(transform, Free);
            bool now = grab.Hand >= 0;
            if (now && !held)
            {
                dragger = 0;
                if (!Guest)
                    body.isKinematic = true;
                trigger = primary = true;
                ToyWorld.Play("pat", Center, 0.25f);
            }
            Vector3 center = Center;
            speed = Vector3.Lerp(speed, (center - lastCenter) / delta, 0.35f);
            lastCenter = center;
            bool let = held && !now;
            held = now;
            if (let)
                LetGo();
            if (held)
                Using(grab.Hand == 0);
            if (broken)
                return;

            if (Guest)
                Lent(delta);
            else if (!Owned(center))
                return;
            Effects();
            Relight();
            Standing();
            if (Kind == PropDesign.Trampoline && Carries && !held)
                Bounce();
        }

        private void LetGo()
        {
            Vector3 way = Vector3.ClampMagnitude(speed * 1.1f, Fastest);
            if (Guest)
            {
                speed = way;
                ledUntil = Time.time + Lead;
                PropNet.Drag(thing, transform, way, true);
                return;
            }
            body.isKinematic = IsFrozen;
            if (!body.isKinematic)
                body.linearVelocity = way;
        }

        private void Using(bool left)
        {
            bool pulls = ToyPlayer.Trigger(left), presses = ToyPlayer.Primary(left);
            bool pulled = pulls && !trigger, pressed = presses && !primary;
            (trigger, primary) = (pulls, presses);
            if (Guest)
                return;
            if (pressed)
            {
                Flag(Frozen, !IsFrozen);
                ToyWorld.Play("click", Center, 0.5f, IsFrozen ? 0.8f : 1.2f);
                ToyPlayer.Vibrate(left, 0.8f, 0.06f);
                if (IsFrozen)
                {
                    grab.Release();
                    held = false;
                    LetGo();
                }
            }
            if (!pulled)
                return;
            if (Kind == PropDesign.Lamp)
            {
                Flag(Lit, (thing.extra & Lit) == 0);
                ToyWorld.Play("click", Center, 0.5f, 1.3f);
            }
            else if (Kind == PropDesign.Duck)
                ToyWorld.Play("bounce", Center, 0.7f, 2.2f);
            else if ((Kind == PropDesign.Dynamite || Kind == PropDesign.Gas) && burnUntil <= 0f)
                Burn(Kind == PropDesign.Gas ? Leak : Fuse);
        }

        /// <summary>A prop of someone else: only moves here while you hold it, and its owner does the same.</summary>
        private void Lent(float delta)
        {
            if (!held && Time.time >= ledUntil)
                return;
            if (!held)
            {
                speed += Physics.gravity * delta;
                transform.position += speed * delta;
            }
            else if (Time.time > tellAt)
            {
                tellAt = Time.time + 0.1f;
                PropNet.Drag(thing, transform, Vector3.zero, false);
            }
            thing.ledFrame = Time.frameCount;
            thing.track = default;
            thing.track.Push(transform.position, transform.rotation);
            thing.track.Push(thing.position, thing.rotation);
        }

        private bool Owned(Vector3 center)
        {
            if (center.y < ToyPlayer.Head.y - 80f || (center - ToyPlayer.Head).sqrMagnitude > 62500f || design.matter == PropMatter.Balloon && center.y > ToyPlayer.Head.y + 60f)
            {
                Remove();
                return false;
            }
            if (burnUntil > 0f && Time.time > burnUntil)
            {
                Break(Vector3.zero);
                return false;
            }
            if (dragger != 0)
            {
                if (Time.time > dragUntil)
                    Drop(Vector3.zero);
                else
                {
                    drag.Now(Time.deltaTime, out Vector3 position, out Quaternion rotation);
                    transform.SetPositionAndRotation(position, rotation);
                }
            }

            bool left = grab.Hand == 0;
            if (held && Vector3.Distance(transform.position, ToyPlayer.HandTransform(left).position) < 0.7f)
                PropNet.Hold(thing, left, transform);
            else
                (thing.hand, thing.position, thing.rotation) = (0, transform.position, transform.rotation);
            return true;
        }

        private void Drop(Vector3 way)
        {
            dragger = 0;
            body.isKinematic = IsFrozen;
            if (!body.isKinematic)
                body.linearVelocity = way;
        }

        /// <summary>Someone else holds a prop of yours, or lets go of it.</summary>
        public static void DraggedBy(PropNet.Peer peer, ushort id, Vector3 position, Quaternion rotation, Vector3 way, bool letGo)
        {
            SandboxProp prop = Mine.Find(one => one.thing.id == id);
            if (prop == null || prop.broken || prop.held || prop.IsFrozen || prop.Taken || prop.dragger != 0 && prop.dragger != peer.actor || peer.rig == null || (peer.rig.transform.position - position).sqrMagnitude > 36f)
                return;
            if (letGo)
            {
                if (prop.dragger != 0)
                    prop.Drop(Vector3.ClampMagnitude(way, Fastest));
                return;
            }
            if (prop.dragger == 0)
            {
                prop.dragger = peer.actor;
                prop.body.isKinematic = true;
                prop.drag = default;
                prop.drag.Push(prop.transform.position, prop.transform.rotation);
            }
            prop.dragUntil = Time.time + DragTimeout;
            prop.drag.Push(position, rotation);
        }

        public PropScene.Item ToItem() => new PropScene.Item { kind = (byte)Kind, flags = (byte)((IsFrozen ? PropScene.Frozen : 0) | ((thing.extra & Lit) != 0 ? PropScene.Lit : 0)), position = transform.position, rotation = transform.rotation };

        public static void PokedBy(ushort id, ToyHit hit)
        {
            SandboxProp prop = Mine.Find(one => one.thing.id == id);
            if (prop != null)
                prop.Hit(hit);
        }

        private void FixedUpdate()
        {
            if (Guest || body.isKinematic)
                return;
            if (design.matter == PropMatter.Balloon)
                body.AddForce(Vector3.up * 1.4f, ForceMode.Acceleration);
            else if (Kind == PropDesign.Gas && burnUntil > 0f)
            {
                body.AddForce((Vector3.up * 0.75f - transform.up * 0.5f) * 26f, ForceMode.Acceleration);
                body.AddTorque(Random.insideUnitSphere * 30f, ForceMode.Acceleration);
            }
        }

        public void Freeze(bool on)
        {
            if (Taken)
                return;
            Flag(Frozen, on);
            if (held || dragger != 0)
                return;
            body.isKinematic = on;
            if (!on)
                body.WakeUp();
        }

        #endregion

        private void Effects()
        {
            bool lit = (thing.extra & Lit) != 0;
            if (Kind == PropDesign.Lamp && lit != shownLit)
            {
                Mesh mesh = ShapeSoon(Kind, lit);
                if (mesh != null)
                {
                    shownLit = lit;
                    filter.sharedMesh = mesh;
                    model = models[Kind * 2 + (lit ? 1 : 0)];
                    Destroy(relit);
                    relit = null;
                    litUp = Vector3.up;
                    if (lightingFor == this)
                        lightingFor = null;
                    if (lamp == null)
                    {
                        lamp = new GameObject("Bulb").AddComponent<Light>();
                        lamp.transform.SetParent(transform, false);
                        lamp.transform.localPosition = Vector3.up * ToyModels.LampBulb;
                        (lamp.color, lamp.range, lamp.intensity) = (new Color32(255, 226, 170, 255), 5f, 2.5f);
                        ToyPlayer.AddGameLight(lamp);
                    }
                    lamp.gameObject.SetActive(lit);
                }
            }
            if ((thing.extra & Burning) == 0 || Time.time < smokeAt)
                return;
            smokeAt = Time.time + 0.04f;
            if (Kind == PropDesign.Dynamite)
                ToyWorld.Sparks(transform.TransformPoint(new Vector3(0.066f, 0.412f, 0f)), Vector3.up * 0.5f, new Color(1f, 0.8f, 0.35f), 3, 1.5f, 0.012f, 0.3f);
            else
                ToyWorld.Puff(transform.TransformPoint(Vector3.up * 0.56f), transform.up * 4f, new Color(0.92f, 0.95f, 1f, 0.5f), 0.22f, 0.35f);
        }

        // The light is part of the mesh, so a prop that fell over needs its own. One at a time
        private void Relight()
        {
            if (lighting != null && !lighting.IsCompleted)
                return;
            if (lightingFor == this)
            {
                lightingFor = null;
                if (relit == null)
                    filter.sharedMesh = relit = Instantiate(filter.sharedMesh);
                model.Shade(relit);
            }
            Vector3 up = transform.InverseTransformDirection(Vector3.up);
            if (lightingFor != null || Vector3.Dot(up, litUp) > 0.995f)
                return;
            litUp = up;
            lightingFor = this;
            ToyMesh lit = model;
            lighting = Task.Run(() => lit.Relight(up));
        }

        private void Standing()
        {
            if (stand == null)
                return;
            bool still = !held && dragger == 0 && !Taken && speed.sqrMagnitude < 4f && !(Guest && thing.hand != 0);
            // Never appears around you
            if (still != stand.activeSelf && (!still || !look.bounds.Intersects(References.BodyCollider.bounds)))
                stand.SetActive(still);
        }

        private void Bounce()
        {
            if (Time.time < bouncedAt + 0.2f || transform.up.y < 0.7f || ToyPlayer.Velocity.y > -1f)
                return;
            Bounds me = References.BodyCollider.bounds;
            ToyPlayer.Hand(true, out Vector3 left, out _);
            ToyPlayer.Hand(false, out Vector3 right, out _);
            bool On(Vector3 point)
            {
                Vector3 local = transform.InverseTransformPoint(point);
                return local.y > 0f && local.y < ToyModels.TrampolineBed + 0.08f && new Vector2(local.x, local.z).magnitude < ToyModels.TrampolineWide + 0.1f;
            }
            if (!On(new Vector3(me.center.x, me.min.y, me.center.z)) && !On(left) && !On(right))
                return;
            bouncedAt = Time.time;
            float down = -ToyPlayer.Velocity.y;
            ToyPlayer.Push(Vector3.up * (down + Mathf.Clamp(down * 0.95f + 1f, 4f, 12f)));
            ToyWorld.Play("bounce", transform.position, 0.8f, 0.6f);
            ToyPlayer.Vibrate(true, 0.8f, 0.08f);
            ToyPlayer.Vibrate(false, 0.8f, 0.08f);
        }
    }
}
