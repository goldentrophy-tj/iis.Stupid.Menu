/*
 * ii's Stupid Menu  Modules/Classes/Props/ToolMachine.cs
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
using System.Linq;
using UnityEngine;
using static iiMenu.Modules.Classes.Toys.ToyKit;

namespace iiMenu.Modules.Classes.Props
{
    /// <summary>One piece of a machine in the world. Weapons and gloves can hit it.</summary>
    public sealed class ToolBody : MonoBehaviour, IToyTarget
    {
        internal ToolMachine machine;
        internal Rigidbody body;
        internal int index;
        public Vector3 Center => body.worldCenterOfMass;

        public void Hit(ToyHit hit)
        {
            if (!machine.mine)
                return;
            if (!body.isKinematic)
                body.AddForceAtPosition(hit.push * 2f, hit.point, ForceMode.Impulse);
            if (hit.damage > 0f)
                machine.Pop(index);
        }
    }

    /// <summary>A plan as real things. The one who built it runs the physics, and for everyone else it only follows.</summary>
    public sealed class ToolMachine
    {
        public const float WheelRadius = 0.24f, WheelWide = 0.13f, SeatHigh = 0.5f;
        private const float Lift = 75f, Thrust = 130f, Spin = 1150f;

        public readonly bool mine;
        public ToolPlan Plan { get; private set; } = new ToolPlan();
        public readonly List<ToolBody> bodies = new List<ToolBody>();
        private readonly List<Collider> colliders = new List<Collider>();
        private readonly List<(ToolPlan.Link link, LineRenderer line)> ropes = new List<(ToolPlan.Link, LineRenderer)>();
        private readonly List<(HingeJoint joint, int parent)> wheels = new List<(HingeJoint, int)>();
        private PropTrack[] tracks = new PropTrack[0];
        private GameObject root;
        private float flameAt;

        /// <summary>What the driver wants.</summary>
        public float throttle, steer;
        public bool thrusting;

        public ToolMachine(bool mine) => this.mine = mine;

        #region Looks

        /// <summary>The size of the box around it. Up is the side that looks away from what it is put on.</summary>
        public static Vector3 Size(ToolKind kind) => kind switch
        {
            ToolKind.Plank => new Vector3(0.3f, 0.06f, 1.2f),
            ToolKind.Beam => new Vector3(0.12f, 0.12f, 1.2f),
            ToolKind.Plate => new Vector3(0.9f, 0.06f, 0.9f),
            ToolKind.Block => new Vector3(0.4f, 0.4f, 0.4f),
            ToolKind.Pole => new Vector3(0.08f, 1.2f, 0.08f),
            ToolKind.Ramp => new Vector3(0.6f, 0.3f, 0.6f),
            ToolKind.Wheel => new Vector3(WheelRadius * 2f, WheelWide, WheelRadius * 2f),
            ToolKind.Thruster => new Vector3(0.22f, 0.32f, 0.22f),
            ToolKind.Balloon => new Vector3(0.46f, 0.56f, 0.46f),
            _ => new Vector3(0.44f, 0.12f, 0.44f)
        };

        private static float Mass(ToolKind kind) => kind switch { ToolKind.Plank => 3f, ToolKind.Beam => 2.5f, ToolKind.Plate => 4f, ToolKind.Block => 4f, ToolKind.Pole => 1.5f, ToolKind.Ramp => 3f, ToolKind.Wheel => 3f, ToolKind.Thruster => 2f, ToolKind.Balloon => 0.3f, _ => 2.5f };

        public static bool Inside(ToolPlan.Part part, Vector3 point)
        {
            Vector3 local = Quaternion.Inverse(part.rotation) * (point - part.position), half = Size(part.kind) * 0.5f + Vector3.one * 0.03f;
            return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
        }

        private static readonly Dictionary<ToolKind, Mesh> meshes = new Dictionary<ToolKind, Mesh>();

        public static Mesh Shape(ToolKind kind)
        {
            if (meshes.TryGetValue(kind, out Mesh known) && known != null)
                return known;
            ToyMesh mesh = new ToyMesh();
            Draw(mesh, kind);
            Mesh made = mesh.Build();
            OwnedAssets.Track(ToyWorld.Root.gameObject, made);
            return meshes[kind] = made;
        }

        private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        private static void Draw(ToyMesh m, ToolKind kind)
        {
            Color32 wood = Rgb(206, 156, 96), grain = Rgb(182, 130, 76), nail = Rgb(118, 122, 130), steel = Rgb(150, 160, 172), dark = Rgb(58, 62, 70), yellow = Rgb(252, 196, 44), red = Rgb(226, 62, 52);
            Vector3 size = Size(kind);
            switch (kind)
            {
                case ToolKind.Plank:
                    m.Box(Vector3.zero, size, wood);
                    foreach (float x in new[] { -0.085f, 0.02f, 0.1f })
                        m.Box(V(x, 0f, 0f), V(0.007f, 0.0615f, 1.201f), grain);
                    foreach (float x in new[] { -0.1f, 0.1f })
                        foreach (float z in new[] { -0.54f, 0.54f })
                            m.Tube(V(x, -0.033f, z), V(x, 0.033f, z), 0.012f, 0.012f, nail, 8);
                    break;
                case ToolKind.Beam:
                    m.Box(V(0f, 0.05f, 0f), V(0.12f, 0.02f, 1.2f), red).Box(V(0f, -0.05f, 0f), V(0.12f, 0.02f, 1.2f), red).Box(Vector3.zero, V(0.024f, 0.08f, 1.2f), Rgb(188, 46, 40));
                    for (int i = 0; i < 7; i++)
                        m.Box(V(0f, 0f, -0.54f + i * 0.18f), V(0.1f, 0.08f, 0.014f), Rgb(188, 46, 40));
                    break;
                case ToolKind.Plate:
                    m.Box(Vector3.zero, size, steel).Box(Vector3.zero, V(0.78f, 0.063f, 0.78f), Rgb(168, 178, 190));
                    foreach (float x in new[] { -0.41f, 0.41f })
                        foreach (float z in new[] { -0.41f, 0f, 0.41f })
                            m.Tube(V(x, -0.036f, z), V(x, 0.036f, z), 0.018f, 0.018f, dark, 8).Tube(V(z, -0.036f, x), V(z, 0.036f, x), 0.018f, 0.018f, dark, 8);
                    break;
                case ToolKind.Block:
                    m.Box(Vector3.zero, size * 0.985f, Rgb(74, 138, 214));
                    foreach (float a in new[] { -0.175f, 0.175f })
                        foreach (float b in new[] { -0.175f, 0.175f })
                            m.Box(V(a, b, 0f), V(0.05f, 0.05f, 0.4f), Rgb(228, 236, 246)).Box(V(a, 0f, b), V(0.05f, 0.4f, 0.05f), Rgb(228, 236, 246)).Box(V(0f, a, b), V(0.4f, 0.05f, 0.05f), Rgb(228, 236, 246));
                    break;
                case ToolKind.Pole:
                    for (int i = 0; i < 8; i++)
                        m.Tube(V(0f, -0.6f + i * 0.15f, 0f), V(0f, -0.45f + i * 0.15f, 0f), 0.036f, 0.036f, i % 2 == 0 ? yellow : dark, 12);
                    m.Tube(V(0f, -0.6f, 0f), V(0f, -0.58f, 0f), 0.04f, 0.04f, steel, 12).Tube(V(0f, 0.58f, 0f), V(0f, 0.6f, 0f), 0.04f, 0.04f, steel, 12);
                    break;
                case ToolKind.Ramp:
                    m.Plate(new[] { new Vector2(-0.3f, -0.15f), new Vector2(0.3f, -0.15f), new Vector2(0.3f, 0.15f) }, 0.6f, Rgb(92, 178, 104));
                    break;
                case ToolKind.Wheel:
                    m.Tube(V(0f, -0.05f, 0f), V(0f, 0.05f, 0f), WheelRadius, WheelRadius, dark, 22).Tube(V(0f, -0.065f, 0f), V(0f, -0.05f, 0f), WheelRadius * 0.9f, WheelRadius, dark, 22).Tube(V(0f, 0.05f, 0f), V(0f, 0.065f, 0f), WheelRadius, WheelRadius * 0.9f, dark, 22);
                    for (int i = 0; i < 22; i++)
                    {
                        m.At(Vector3.zero, V(0f, i * 360f / 22f, 0f)).Box(V(0f, i % 2 == 0 ? 0.022f : -0.022f, WheelRadius), V(0.03f, 0.055f, 0.016f), Rgb(38, 40, 46));
                        if (i < 5)
                            m.At(Vector3.zero, V(0f, i * 72f, 0f)).Box(V(0f, 0.068f, 0.082f), V(0.034f, 0.014f, 0.11f), yellow);
                    }
                    m.At(Vector3.zero).Tube(V(0f, -0.068f, 0f), V(0f, 0.066f, 0f), 0.145f, 0.145f, steel, 20).Tube(V(0f, 0.066f, 0f), V(0f, 0.084f, 0f), 0.04f, 0.032f, red, 12).Tube(V(0f, -0.1f, 0f), V(0f, -0.066f, 0f), 0.028f, 0.028f, nail, 10);
                    break;
                case ToolKind.Thruster:
                    m.Box(V(0f, -0.145f, 0f), V(0.22f, 0.03f, 0.22f), dark).Tube(V(0f, -0.13f, 0f), V(0f, 0.04f, 0f), 0.078f, 0.085f, Rgb(236, 238, 242), 16).Tube(V(0f, -0.06f, 0f), V(0f, -0.03f, 0f), 0.084f, 0.086f, red, 16)
                        .Tube(V(0f, 0.04f, 0f), V(0f, 0.065f, 0f), 0.05f, 0.05f, dark, 14).Tube(V(0f, 0.065f, 0f), V(0f, 0.16f, 0f), 0.05f, 0.098f, steel, 18).Tube(V(0f, 0.157f, 0f), V(0f, 0.161f, 0f), 0.086f, 0.086f, Rgb(255, 150, 50), 18, true);
                    for (int i = 0; i < 3; i++)
                        m.At(Vector3.zero, V(0f, i * 120f, 0f)).Plate(new[] { new Vector2(0.07f, -0.12f), new Vector2(0.112f, -0.12f), new Vector2(0.078f, 0.02f) }, 0.012f, red);
                    m.At(Vector3.zero);
                    break;
                case ToolKind.Balloon:
                    for (int ring = 0; ring < 12; ring++)
                    {
                        float a = Mathf.PI * ring / 12f, b = Mathf.PI * (ring + 1) / 12f;
                        float Wide(float t) => 0.225f * Mathf.Sin(t) * (1f - 0.16f * Mathf.Cos(Mathf.PI - t) * (t > Mathf.PI * 0.5f ? 1f : 0f));
                        m.Tube(V(0f, 0.03f + 0.245f * Mathf.Cos(a), 0f), V(0f, 0.03f + 0.245f * Mathf.Cos(b), 0f), Wide(a), Wide(b), Rgb(242, 72, 92), 20, caps: false);
                    }
                    m.Tube(V(0f, -0.212f, 0f), V(0f, -0.25f, 0f), 0.012f, 0.032f, Rgb(200, 48, 70), 10).Ball(V(-0.085f, 0.15f, 0.125f), V(0.03f, 0.045f, 0.02f), Color.white, 6, 8, true);
                    break;
                default:
                    m.Box(V(0f, -0.03f, 0f), V(0.4f, 0.05f, 0.4f), dark).Box(V(0f, 0.025f, 0.01f), V(0.42f, 0.06f, 0.4f), red).Box(V(0f, 0.058f, 0.01f), V(0.34f, 0.012f, 0.32f), Rgb(246, 96, 84));
                    m.At(V(0f, 0.03f, -0.19f), V(-10f, 0f, 0f)).Box(V(0f, 0.2f, 0f), V(0.42f, 0.4f, 0.06f), red).Box(V(0f, 0.2f, 0.033f), V(0.32f, 0.3f, 0.01f), Rgb(246, 96, 84)).At(Vector3.zero);
                    foreach (float side in new[] { -0.215f, 0.215f })
                        m.Box(V(side, 0.13f, 0.02f), V(0.035f, 0.025f, 0.26f), dark).Box(V(side, 0.06f, 0.12f), V(0.025f, 0.13f, 0.025f), dark);
                    break;
            }
        }

        private static void Collide(GameObject made, ToolKind kind)
        {
            Vector3 size = Size(kind);
            switch (kind)
            {
                case ToolKind.Wheel:
                    made.AddComponent<SphereCollider>().radius = WheelRadius;
                    break;
                case ToolKind.Balloon:
                    made.AddComponent<SphereCollider>().radius = 0.24f;
                    break;
                case ToolKind.Ramp:
                    MeshCollider ramp = made.AddComponent<MeshCollider>();
                    ramp.convex = true;
                    ramp.sharedMesh = Wedge;
                    break;
                case ToolKind.Seat:
                    BoxCollider back = made.AddComponent<BoxCollider>();
                    back.center = V(0f, 0.23f, -0.22f);
                    back.size = V(0.42f, 0.4f, 0.08f);
                    made.AddComponent<BoxCollider>().size = size;
                    break;
                default:
                    made.AddComponent<BoxCollider>().size = size;
                    break;
            }
        }

        private static Mesh wedge;

        // The drawn meshes can not be read any more, and a collider has to read its mesh
        private static Mesh Wedge
        {
            get
            {
                if (wedge != null)
                    return wedge;
                wedge = new Mesh { name = "iiMenu_Ramp", vertices = new[] { V(-0.3f, -0.15f, -0.3f), V(0.3f, -0.15f, -0.3f), V(-0.3f, -0.15f, 0.3f), V(0.3f, -0.15f, 0.3f), V(-0.3f, 0.15f, 0.3f), V(0.3f, 0.15f, 0.3f) }, triangles = new[] { 0, 1, 3, 0, 3, 2, 0, 4, 5, 0, 5, 1, 2, 3, 5, 2, 5, 4, 0, 2, 4, 1, 5, 3 } };
                OwnedAssets.Track(ToyWorld.Root.gameObject, wedge);
                return wedge;
            }
        }

        #endregion

        #region Building

        private static PhysicsMaterial rubber;

        public void Remove()
        {
            if (root != null)
                Object.Destroy(root);
            root = null;
            bodies.Clear();
            colliders.Clear();
            ropes.Clear();
            wheels.Clear();
        }

        /// <summary>Writes down where everything is now, so it can be changed or sent.</summary>
        public void Remember()
        {
            for (int i = 0; i < bodies.Count; i++)
            {
                ToolPlan.Body body = Plan.bodies[i];
                body.position = bodies[i].transform.position;
                body.rotation = bodies[i].transform.rotation;
                if (bodies[i].body.isKinematic)
                    continue;
                body.velocity = bodies[i].body.linearVelocity;
                body.spin = bodies[i].body.angularVelocity;
            }
        }

        public void Build(ToolPlan plan)
        {
            // Destroyed things stay until the end of the frame, and would push the new ones away
            if (root != null)
                root.SetActive(false);
            Remove();
            Plan = plan;
            tracks = new PropTrack[plan.bodies.Count];
            root = new GameObject("iiMenu_Machine");
            root.transform.SetParent(ToyWorld.Root, false);
            root.AddComponent<ToolForces>().machine = this;
            if (rubber == null)
            {
                rubber = new PhysicsMaterial("iiMenu_Rubber") { dynamicFriction = 1f, staticFriction = 1.1f, bounciness = 0f, frictionCombine = PhysicsMaterialCombine.Maximum };
                OwnedAssets.Track(ToyWorld.Root.gameObject, rubber);
            }

            for (int i = 0; i < plan.bodies.Count; i++)
            {
                GameObject made = new GameObject("Body") { layer = ToyPlayer.PropLayer };
                made.transform.SetParent(root.transform, false);
                made.transform.SetPositionAndRotation(plan.bodies[i].position, plan.bodies[i].rotation);
                ToolBody body = made.AddComponent<ToolBody>();
                (body.machine, body.index) = (this, i);
                body.body = made.AddComponent<Rigidbody>();
                body.body.isKinematic = true;
                bodies.Add(body);
                tracks[i].Push(plan.bodies[i].position, plan.bodies[i].rotation);
            }

            float[] mass = new float[plan.bodies.Count];
            bool[] floats = Enumerable.Repeat(true, plan.bodies.Count).ToArray();
            for (int i = 0; i < plan.parts.Count; i++)
            {
                ToolPlan.Part part = plan.parts[i];
                GameObject made = new GameObject(part.kind.ToString()) { layer = ToyPlayer.PropLayer };
                made.transform.SetParent(bodies[part.body].transform, false);
                made.transform.localPosition = part.position;
                made.transform.localRotation = part.rotation;
                made.AddComponent<MeshFilter>().sharedMesh = Shape(part.kind);
                MeshRenderer renderer = made.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = Solid;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                Collide(made, part.kind);
                Collider collider = made.GetComponent<Collider>();
                if (part.kind == ToolKind.Wheel)
                    collider.sharedMaterial = rubber;
                colliders.Add(collider);
                mass[part.body] += Mass(part.kind);
                floats[part.body] &= part.kind == ToolKind.Balloon;
            }

            for (int i = 0; i < bodies.Count; i++)
            {
                Rigidbody body = bodies[i].body;
                body.mass = mass[i];
                body.useGravity = !floats[i];
                body.linearDamping = floats[i] ? 1.4f : 0.06f;
                body.angularDamping = floats[i] ? 2f : 0.25f;
                body.maxAngularVelocity = 40f;
                body.solverIterations = 20;
                body.solverVelocityIterations = 6;
                body.ResetCenterOfMass();
                body.ResetInertiaTensor();
                if (!mine)
                    continue;
                body.interpolation = RigidbodyInterpolation.Interpolate;
            }

            foreach (ToolPlan.Link link in plan.links)
            {
                Rigidbody a = bodies[link.a].body, b = link.b == ToolPlan.World ? null : bodies[link.b].body;
                if (link.rope)
                {
                    LineRenderer line = new GameObject("Rope").AddComponent<LineRenderer>();
                    line.transform.SetParent(root.transform, false);
                    line.sharedMaterial = Painted;
                    bool thin = b != null && floats[link.b];
                    line.startColor = line.endColor = thin ? new Color32(240, 236, 226, 255) : new Color32(198, 164, 108, 255);
                    line.widthMultiplier = thin ? 0.006f : 0.022f;
                    line.positionCount = 12;
                    line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    ropes.Add((link, line));
                }
                if (!mine)
                    continue;
                if (link.rope)
                {
                    ConfigurableJoint joint = a.gameObject.AddComponent<ConfigurableJoint>();
                    joint.autoConfigureConnectedAnchor = false;
                    joint.connectedBody = b;
                    joint.anchor = link.atA;
                    joint.connectedAnchor = link.atB;
                    joint.xMotion = joint.yMotion = joint.zMotion = ConfigurableJointMotion.Limited;
                    joint.linearLimit = new SoftJointLimit { limit = Mathf.Max(0.05f, link.length) };
                    joint.enableCollision = true;
                }
                else
                {
                    HingeJoint joint = b.gameObject.AddComponent<HingeJoint>();
                    joint.autoConfigureConnectedAnchor = false;
                    joint.connectedBody = a;
                    joint.anchor = Vector3.zero;
                    joint.connectedAnchor = link.atA;
                    joint.axis = Vector3.up;
                    joint.useMotor = true;
                    wheels.Add((joint, link.a));
                }
            }
            // A heavy bottom keeps small cars from falling over
            if (mine && wheels.Count > 2)
            {
                Vector3 down = Facing(out _) * Vector3.down;
                foreach (ToolBody body in bodies)
                    if (wheels.Count(wheel => wheel.parent == body.index) > 2)
                        body.body.centerOfMass += Quaternion.Inverse(body.transform.rotation) * down * 0.28f;
            }
            Loosen();
            foreach (ToolBody body in bodies)
                if (!body.body.isKinematic)
                {
                    body.body.linearVelocity = plan.bodies[body.index].velocity;
                    body.body.angularVelocity = plan.bodies[body.index].spin;
                }
            Draw();
        }

        /// <summary>Lets go of everything that is not frozen.</summary>
        public void Loosen()
        {
            foreach (ToolBody body in bodies)
            {
                bool still = !mine || Plan.bodies[body.index].frozen;
                body.body.collisionDetectionMode = still ? CollisionDetectionMode.Discrete : CollisionDetectionMode.Continuous;
                body.body.isKinematic = still;
            }
        }

        public int PartOf(Collider collider)
        {
            int index = colliders.IndexOf(collider);
            if (index >= 0 || collider == null || collider.GetComponentInParent<ToolBody>()?.machine != this)
                return index;
            // The back of a seat is its second collider
            return colliders.FindIndex(one => one.transform == collider.transform);
        }

        public Transform PartAt(int index) => index >= 0 && index < colliders.Count ? colliders[index].transform : null;

        #endregion

        #region Running

        private bool Popped;

        /// <summary>A hit bursts the balloons of a body.</summary>
        internal void Pop(int body)
        {
            for (int i = Plan.parts.Count - 1; i >= 0; i--)
                if (Plan.parts[i].body == body && Plan.parts[i].kind == ToolKind.Balloon)
                {
                    Popped = true;
                    Vector3 at = PartAt(i).position;
                    ToyWorld.Play("pistol", at, 0.35f, 2.1f);
                    ToyWorld.Sparks(at, Vector3.up, new Color(0.95f, 0.3f, 0.38f), 18, 3f, 0.03f, 0.6f);
                    Remember();
                    Plan.RemovePart(i);
                    ToolGun.Changed();
                    return;
                }
        }

        /// <summary>True once after a balloon burst, so it is built again outside of the physics.</summary>
        internal bool TakePopped()
        {
            bool was = Popped;
            Popped = false;
            return was;
        }

        /// <summary>Where the machine goes when the stick is pushed forward: where its first seat looks.</summary>
        private Quaternion Facing(out Vector3 middle)
        {
            int seat = Plan.parts.FindIndex(part => part.kind == ToolKind.Seat);
            Transform front = seat >= 0 ? PartAt(seat) : bodies[0].transform;
            middle = front.position;
            return front.rotation;
        }

        internal void Forces()
        {
            if (!mine || Popped || bodies.Count == 0)
                return;
            for (int i = 0; i < Plan.parts.Count; i++)
            {
                ToolPlan.Part part = Plan.parts[i];
                Rigidbody body = bodies[part.body].body;
                if (body.isKinematic)
                    continue;
                if (part.kind == ToolKind.Balloon)
                    body.AddForceAtPosition(Vector3.up * (Lift * Mathf.Clamp01(1.5f - body.linearVelocity.y * 0.5f)), PartAt(i).position);
                else if (part.kind == ToolKind.Thruster && thrusting)
                    body.AddForceAtPosition(PartAt(i).up * -Thrust, PartAt(i).position);
            }
            if (wheels.Count == 0)
                return;
            Quaternion facing = Facing(out Vector3 middle);
            Vector3 forward = facing * Vector3.forward, up = facing * Vector3.up, right = facing * Vector3.right;
            float mass = 0f;
            foreach (ToolBody one in bodies)
                mass += one.body.mass;
            // More than this only lifts the front off the ground
            float force = Mathf.Max(2f, mass * 4.5f * WheelRadius / wheels.Count);
            bool drives = Mathf.Abs(throttle) > 0.1f || Mathf.Abs(steer) > 0.1f;
            foreach ((HingeJoint joint, int parent) in wheels)
            {
                Transform wheel = joint.transform;
                float sign = Mathf.Sign(Vector3.Dot(Vector3.Cross(wheel.up, up), forward)), side = Mathf.Sign(Vector3.Dot(wheel.position - middle, right));
                joint.motor = new JointMotor { targetVelocity = drives ? sign * Mathf.Clamp(throttle - side * steer * 0.6f, -1f, 1f) * Spin : 0f, force = drives ? force : force * 0.4f, freeSpin = false };
                if (Mathf.Abs(steer) <= 0.1f || bodies[parent].body.isKinematic)
                    continue;
                // Wheels that can not turn to the side need a little help in a curve
                Rigidbody body = bodies[parent].body;
                float turning = Vector3.Dot(body.angularVelocity, up), want = steer * 1.3f * (throttle < -0.1f ? -1f : 1f);
                if (Physics.Raycast(wheel.position, -up, WheelRadius + 0.12f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                    body.AddTorque(up * (Mathf.Clamp(want - turning, -1f, 1f) * body.mass * 6f));
            }
        }

        /// <summary>The place the owner said a body has now.</summary>
        public void Heard(int index, Vector3 position, Quaternion rotation)
        {
            if (index < tracks.Length)
                tracks[index].Push(position, rotation);
        }

        public void Follow(float delta)
        {
            for (int i = 0; i < bodies.Count; i++)
            {
                tracks[i].Now(delta, out Vector3 position, out Quaternion rotation);
                bodies[i].transform.SetPositionAndRotation(position, rotation);
            }
            Draw();
        }

        public void Draw()
        {
            foreach ((ToolPlan.Link link, LineRenderer line) in ropes)
            {
                Vector3 from = bodies[link.a].transform.TransformPoint(link.atA), to = link.b == ToolPlan.World ? link.atB : bodies[link.b].transform.TransformPoint(link.atB);
                float far = Vector3.Distance(from, to), sag = Mathf.Sqrt(Mathf.Max(0f, link.length * link.length - far * far)) * 0.45f;
                for (int i = 0; i < line.positionCount; i++)
                {
                    float t = i / (line.positionCount - 1f);
                    line.SetPosition(i, Vector3.Lerp(from, to, t) + Vector3.down * (sag * 4f * t * (1f - t)));
                }
            }
            if (!thrusting || Time.time < flameAt)
                return;
            flameAt = Time.time + 0.03f;
            for (int i = 0; i < Plan.parts.Count; i++)
                if (Plan.parts[i].kind == ToolKind.Thruster)
                {
                    Transform engine = PartAt(i);
                    Vector3 at = engine.TransformPoint(0f, 0.2f, 0f);
                    ToyWorld.Puff(at, engine.up * 5f, new Color(1f, 0.62f, 0.2f, 0.9f), 0.2f, 0.16f);
                    ToyWorld.Puff(at, engine.up * 2.5f, new Color(0.75f, 0.75f, 0.78f, 0.3f), 0.26f, 0.6f);
                }
        }

        #endregion
    }

    internal sealed class ToolForces : MonoBehaviour
    {
        internal ToolMachine machine;
        private void FixedUpdate() => machine.Forces();
    }
}
