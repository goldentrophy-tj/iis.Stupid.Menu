/*
 * ii's Stupid Menu  Modules/Classes/Gore/GoreDummies.cs
 * A mod menu for Gorilla Tag with over 2000+ mods
 *
 * Copyright (C) 2027  Goldentrophy Software
 * https://tianjo.cc/goldentrophy/iis.Stupid.Menu
 *
 * Ported from MonkeRip, Copyright (C) 2026 itsreallyhex, GPL-3.0
 * https://github.com/itsreallyhex/MonkeRip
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
using UnityEngine;
using iiMenu.Core;

namespace iiMenu.Modules.Classes.Gore
{
    public static class Dummies
    {
        const int FirstActor = -1000;
        const float DownAngle = 60f;

        static readonly Color[] Fur =
        {
            new Color(1f, 0.5f, 0.1f), new Color(0.15f, 0.4f, 1f), new Color(0.9f, 0.1f, 0.1f), new Color(0.2f, 0.8f, 0.2f),
            new Color(0.6f, 0.2f, 0.9f), new Color(1f, 0.85f, 0.1f), new Color(0.1f, 0.75f, 0.7f), new Color(0.95f, 0.95f, 0.95f)
        };

        sealed class Arm
        {
            public Transform Upper, Fore, Hand;
            public Rigidbody UpperBody, ForeBody;
            public Quaternion UpperOff, ForeOff, HandOff;
            public Vector3 HandAt;
        }

        sealed class PoseJoint { public ConfigurableJoint Joint; public Rigidbody Body, Parent; public Quaternion Start; public float Spring, Damper; }

        sealed class Dummy
        {
            public int Actor;
            public float Born, HalvedAt = -1f, StillSince = -1f;
            public bool Limp = true, WasHeld;
            public readonly List<PoseJoint> Poses = new List<PoseJoint>();
            public GameObject Body, Record;
            public Rigidbody Root, Head;
            public Transform HeadBone;
            public Quaternion HeadOff;
            public Vector3 HeadAt, NeckOnBody, NeckOnHead, Velocity;
            public VRRig Rig;
            public readonly BodyState State = new BodyState();
            public readonly Arm[] Arms = new Arm[2];
            public readonly List<GameObject> Parts = new List<GameObject>();
            public readonly List<Rigidbody> Bodies = new List<Rigidbody>();
        }

        static readonly List<Dummy> all = new List<Dummy>();
        static int nextActor = FirstActor;

        public static bool Is(int actor) => Get(actor) != null;

        public static byte FlagsOf(int actor)
        {
            Dummy d = Get(actor);
            return d != null ? d.State.Flags : (byte)0;
        }

        public static readonly List<int> Actors = new List<int>();
        public static int Most = 5;

        public static bool Settled(int actor)
        {
            Dummy d = Get(actor);
            return d != null && Time.time - d.Born >= Tuning.ImpactGrace;
        }

        public static Vector3 VelocityOf(int actor) { Dummy d = Get(actor); return d != null ? d.Velocity : Vector3.zero; }

        public static void Grab(int actor, ArmUtilities.Hit hit, bool left, Vector3 hand)
        {
            Dummy d = Get(actor);
            if (d == null) return;
            Rigidbody target = d.Root;
            if (hit.Part == Part.Head) target = d.Head;
            else if (BodyState.IsArm(hit.Part))
            {
                Arm arm = d.Arms[BodyState.IsLeft(hit.Part) ? 0 : 1];
                target = arm == null ? null : BodyState.IsForearm(hit.Part) ? arm.ForeBody : arm.UpperBody;
            }
            if (target == null) return;
            HandHold.Hold(left, target, target.GetComponent<Collider>().ClosestPoint(hit.Point), hand, Mass(d), d.Bodies.ToArray());
        }

        public static void Push(int actor, Vector3 at, Vector3 impulse)
        {
            Dummy d = Get(actor);
            if (d == null) return;
            Rigidbody best = null;
            float bestDistance = float.MaxValue;
            foreach (var b in d.Bodies)
            {
                if (b == null) continue;
                float dist = Vector3.Distance(b.GetComponent<Collider>().ClosestPoint(at), at);
                if (dist < bestDistance) { bestDistance = dist; best = b; }
            }
            if (best != null) best.AddForceAtPosition(impulse, at, ForceMode.Impulse);
            Loosen(d);
        }

        public static Vector3 Knock(int actor, Vector3 swing, Vector3 away, float scale)
        {
            Dummy d = Get(actor);
            if (d == null || d.Root == null) return Vector3.zero;
            bool down = Vector3.Angle(d.Root.transform.up, Vector3.up) > DownAngle;
            Vector3 v = Blows.Knock(swing, d.Root.linearVelocity, away, down, scale), change = v - d.Root.linearVelocity;
            foreach (var b in d.Bodies) if (b != null) b.linearVelocity += change;
            Loosen(d);
            return v;
        }

        public static void Lose(int actor, Part part)
        {
            Dummy d = Get(actor);
            if (d == null) return;
            if (!d.State.Lose(part, Time.time)) return;
            if (part == Part.Body) d.HalvedAt = Time.time;
            else if (part == Part.Head) Drop(d, ref d.Head);
            else
            {
                Arm arm = d.Arms[BodyState.IsLeft(part) ? 0 : 1];
                if (arm == null) return;
                Drop(d, ref arm.ForeBody);
                if (!BodyState.IsForearm(part)) Drop(d, ref arm.UpperBody);
            }
        }

        static void Drop(Dummy d, ref Rigidbody body)
        {
            if (body == null) return;
            d.Bodies.Remove(body);
            Object.Destroy(body.gameObject);
            body = null;
        }

        public static void Tick()
        {
            float now = Time.time;
            for (int i = all.Count - 1; i >= 0; i--)
                if ((all[i].HalvedAt >= 0f && now - all[i].HalvedAt > 0.5f) || ToyPlayer.Head.y - all[i].Root.position.y > Tuning.LostBelow) Remove(all[i]);
        }

        public static void LateTick()
        {
            foreach (var d in all)
            {
                if (d.Head != null && d.HeadBone != null)
                {
                    Vector3 slip = d.Root.transform.TransformPoint(d.NeckOnBody) - d.Head.transform.TransformPoint(d.NeckOnHead);
                    d.HeadBone.SetPositionAndRotation(d.Head.transform.TransformPoint(d.HeadAt) + slip, d.Head.rotation * d.HeadOff);
                }
                foreach (var a in d.Arms)
                {
                    if (a == null || a.UpperBody == null) continue;
                    a.Upper.rotation = a.UpperBody.rotation * a.UpperOff;
                    if (a.ForeBody == null) continue;
                    a.Fore.rotation = a.ForeBody.rotation * a.ForeOff;
                    a.Hand.SetPositionAndRotation(a.ForeBody.transform.TransformPoint(a.HandAt), a.ForeBody.rotation * a.HandOff);
                }
            }
        }

        public static void Spawn(Vector3 spot, Vector3 facing)
        {
            VRRig mine = ArmUtilities.LocalRig;
            if (mine == null || mine.mainSkin == null || mine.bodyRenderer == null) return;
            while (all.Count > 0 && all.Count >= Most) Remove(all[0]);

            var d = new Dummy { Actor = nextActor--, Born = Time.time };
            d.Body = CopyBody(mine, out SkinnedMeshRenderer skin, out MeshRenderer face);
            int walk = ToyPlayer.MapMask;
            d.Body.transform.rotation = Quaternion.LookRotation(facing);
            TestDummy.Pose(d.Body.transform, skin);
            ArmUtilities.Torso(skin, out Vector3 middle, out _, out float tall);
            float low = middle.y - tall * 0.5f;
            foreach (Transform bone in skin.bones) low = Mathf.Min(low, bone.position.y - Tuning.ForearmRadius * mine.scaleFactor);
            d.Body.transform.position += new Vector3(spot.x - middle.x, spot.y + 0.01f - low, spot.z - middle.z);
            Paint(skin, Fur[Random.Range(0, Fur.Length)]);

            d.Record = new GameObject("iiMenu_Gore dummy record");
            d.Record.SetActive(false);
            d.Record.transform.SetParent(d.Body.transform, false);
            d.Rig = d.Record.AddComponent<VRRig>();
            d.Rig.mainSkin = skin;
            d.Rig.faceSkin = face;
            d.Rig.ScaleMultiplier = mine.scaleFactor;
            if (d.Rig.leftHand == null) d.Rig.leftHand = new VRMap();
            if (d.Rig.rightHand == null) d.Rig.rightHand = new VRMap();
            d.Rig.leftHand.rigTarget = ArmUtilities.HandBone(d.Rig, true);
            d.Rig.rightHand.rigTarget = ArmUtilities.HandBone(d.Rig, false);
            Collider torso = AddTorso(d, skin, walk);
            d.Arms[0] = AddArm(d, true, torso, walk);
            d.Arms[1] = AddArm(d, false, torso, walk);
            AddHead(d, torso, walk);
            var colliders = new List<Collider>();
            foreach (var b in d.Bodies)
            {
                b.solverIterations = Tuning.SolverIterations;
                b.solverVelocityIterations = Tuning.SolverVelocityIterations;
                var mark = b.gameObject.AddComponent<Impact>();
                mark.Actor = d.Actor;
                mark.Part = PartOf(d, b);
                b.gameObject.AddComponent<GroundDrag>();
                colliders.Add(b.GetComponent<Collider>());
            }
            Ground.Arrive(colliders.ToArray());
            Vector2 tip = Random.insideUnitCircle.normalized * 0.4f;
            d.Root.angularVelocity = new Vector3(tip.x, 0f, tip.y);

            all.Add(d);
            Actors.Add(d.Actor);
            ArmUtilities.StandIns[d.Actor] = d.Rig;
        }

        static void Paint(SkinnedMeshRenderer skin, Color c)
        {
            if (skin == null) return;
            var block = new MaterialPropertyBlock();
            skin.GetPropertyBlock(block, 0);
            block.SetColor("_BaseColor", c);
            block.SetColor("_Color", c);
            skin.SetPropertyBlock(block, 0);
        }

        static Part PartOf(Dummy d, Rigidbody b)
        {
            if (b == d.Head) return Part.Head;
            for (int i = 0; i < 2; i++)
            {
                if (d.Arms[i] == null) continue;
                if (b == d.Arms[i].UpperBody) return BodyState.Arm(i == 0);
                if (b == d.Arms[i].ForeBody) return BodyState.Forearm(i == 0);
            }
            return Part.Body;
        }

        static float Mass(Dummy d)
        {
            float m = 0f;
            foreach (var b in d.Bodies) if (b != null) m += b.mass;
            return m;
        }

        static GameObject CopyBody(VRRig mine, out SkinnedMeshRenderer skin, out MeshRenderer face)
        {
            SkinnedMeshRenderer source = mine.mainSkin;
            Transform top = source.transform.parent;
            var body = new GameObject("iiMenu_Gore dummy");
            body.transform.localScale = top.lossyScale;
            var copies = new Dictionary<Transform, Transform> { [top] = body.transform };
            Transform Copy(Transform from)
            {
                if (from == null) return null;
                if (copies.TryGetValue(from, out Transform to)) return to;
                Transform parent = from.parent != null && from.IsChildOf(top) ? Copy(from.parent) : body.transform;
                to = new GameObject(from.name).transform;
                to.SetParent(parent, false);
                to.localPosition = from.localPosition;
                to.localRotation = from.localRotation;
                to.localScale = from.localScale;
                return copies[from] = to;
            }

            Transform[] bones = source.bones;
            for (int i = 0; i < bones.Length; i++) bones[i] = Copy(bones[i]);
            skin = Copy(source.transform).gameObject.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh = mine.bodyRenderer.defaultBodyMesh != null ? mine.bodyRenderer.defaultBodyMesh : source.sharedMesh;
            skin.bones = bones;
            skin.rootBone = Copy(source.rootBone);
            skin.localBounds = source.localBounds;
            Material[] looks = source.sharedMaterials;
            if (looks.Length > 0) looks[0] = mine.materialsToChangeTo[0];
            skin.sharedMaterials = looks;

            face = null;
            MeshRenderer mask = mine.faceSkin;
            if (mask == null) return body;
            face = Copy(mask.transform).gameObject.AddComponent<MeshRenderer>();
            face.gameObject.AddComponent<MeshFilter>().sharedMesh = mask.GetComponent<MeshFilter>().sharedMesh;
            face.sharedMaterials = mask.sharedMaterials;
            return body;
        }

        static Collider AddTorso(Dummy d, SkinnedMeshRenderer skin, int walk)
        {
            Transform t = d.Body.transform;
            Vector3 center; float radius, height;
            ArmUtilities.Torso(skin, out center, out radius, out height);
            float k = Mathf.Max(0.001f, t.lossyScale.x);
            var cap = d.Body.AddComponent<CapsuleCollider>();
            cap.center = t.InverseTransformPoint(center);
            cap.radius = radius / k;
            cap.height = height / k;
            Ground.Setup(cap, walk);
            var body = d.Body.AddComponent<Rigidbody>();
            body.mass = Tuning.DummyTorsoMass;
            body.angularDamping = 0.5f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.maxDepenetrationVelocity = 1f;
            d.Body.layer = ToyPlayer.PropLayer;
            d.Root = body;
            d.Bodies.Add(body);
            return cap;
        }

        static Arm AddArm(Dummy d, bool left, Collider torso, int walk)
        {
            var a = new Arm();
            ArmUtilities.ArmBones(d.Rig, left, out a.Upper, out a.Fore, out a.Hand);
            if (a.Upper == null || a.Fore == null || a.Hand == null) { return null; }
            a.UpperBody = Segment(d, a.Upper.position, a.Fore.position, walk, torso, Tuning.UpperArmRadius, Tuning.DummyUpperArmMass);
            a.ForeBody = Segment(d, a.Fore.position, a.Hand.position, walk, null, Tuning.ForearmRadius, Tuning.DummyForearmMass);
            float upperLength = Vector3.Distance(a.Upper.position, a.Fore.position), foreLength = Vector3.Distance(a.Fore.position, a.Hand.position);
            Joint(d, a.UpperBody, d.Root, a.Upper.position, 80f, 30f, Tuning.DummyUpperArmMass + Tuning.DummyForearmMass, upperLength);
            Joint(d, a.ForeBody, a.UpperBody, a.Fore.position, 60f, 30f, Tuning.DummyForearmMass, foreLength * 0.5f);
            Physics.IgnoreCollision(a.UpperBody.GetComponent<Collider>(), a.ForeBody.GetComponent<Collider>(), true);
            a.UpperOff = Quaternion.Inverse(a.UpperBody.rotation) * a.Upper.rotation;
            a.ForeOff = Quaternion.Inverse(a.ForeBody.rotation) * a.Fore.rotation;
            a.HandOff = Quaternion.Inverse(a.ForeBody.rotation) * a.Hand.rotation;
            a.HandAt = a.ForeBody.transform.InverseTransformPoint(a.Hand.position);
            return a;
        }

        static void AddHead(Dummy d, Collider torso, int walk)
        {
            Transform bone = ArmUtilities.HeadBone(d.Rig);
            Vector3 center; float radius;
            if (bone == null || !ArmUtilities.HeadShape(d.Rig, out center, out radius)) { return; }
            var go = new GameObject("iiMenu_Gore dummy head") { layer = ToyPlayer.PropLayer };
            go.transform.SetPositionAndRotation(center, bone.rotation);
            var ball = go.AddComponent<SphereCollider>();
            ball.radius = radius;
            Ground.Setup(ball, walk);
            Physics.IgnoreCollision(ball, torso, true);
            foreach (var a in d.Arms) if (a != null) Physics.IgnoreCollision(ball, a.UpperBody.GetComponent<Collider>(), true);
            var r = go.AddComponent<Rigidbody>();
            r.mass = Tuning.DummyHeadMass;
            r.angularDamping = 2f;
            r.interpolation = RigidbodyInterpolation.Interpolate;
            r.maxDepenetrationVelocity = 1f;
            Vector3 neck = ArmUtilities.Neck(d.Rig);
            Joint(d, r, d.Root, neck, Tuning.NeckSwing, Tuning.NeckTwist, Tuning.DummyHeadMass, radius);
            d.NeckOnBody = d.Root.transform.InverseTransformPoint(neck);
            d.NeckOnHead = go.transform.InverseTransformPoint(neck);
            d.Head = r;
            d.HeadBone = bone;
            d.HeadOff = Quaternion.Inverse(r.rotation) * bone.rotation;
            d.HeadAt = go.transform.InverseTransformPoint(bone.position);
            d.Parts.Add(go);
            d.Bodies.Add(r);
        }

        static Rigidbody Segment(Dummy d, Vector3 from, Vector3 to, int walk, Collider torso, float radius, float mass)
        {
            var go = new GameObject("iiMenu_Gore dummy arm") { layer = ToyPlayer.PropLayer };
            Vector3 axis = to - from;
            go.transform.SetPositionAndRotation((from + to) * 0.5f, Quaternion.FromToRotation(Vector3.up, axis.sqrMagnitude > 1e-6f ? axis.normalized : Vector3.down));
            var c = go.AddComponent<CapsuleCollider>();
            c.radius = radius;
            c.height = Mathf.Max(2f * radius, axis.magnitude);
            Ground.Setup(c, walk);
            if (torso != null) Physics.IgnoreCollision(c, torso, true);
            var r = go.AddComponent<Rigidbody>();
            r.mass = mass;
            r.angularDamping = Tuning.DummyArmDamping;
            r.interpolation = RigidbodyInterpolation.Interpolate;
            r.maxDepenetrationVelocity = 1f;
            d.Parts.Add(go);
            d.Bodies.Add(r);
            return r;
        }

        static void Joint(Dummy d, Rigidbody child, Rigidbody parent, Vector3 at, float swing, float twist, float hung, float lever)
        {
            var j = child.gameObject.AddComponent<ConfigurableJoint>();
            j.connectedBody = parent;
            j.anchor = child.transform.InverseTransformPoint(at);
            j.xMotion = j.yMotion = j.zMotion = ConfigurableJointMotion.Locked;
            j.angularXMotion = j.angularYMotion = j.angularZMotion = ConfigurableJointMotion.Limited;
            j.lowAngularXLimit = new SoftJointLimit { limit = -twist };
            j.highAngularXLimit = new SoftJointLimit { limit = twist };
            j.angularYLimit = new SoftJointLimit { limit = swing };
            j.angularZLimit = new SoftJointLimit { limit = swing };
            j.projectionMode = JointProjectionMode.PositionAndRotation;
            j.rotationDriveMode = RotationDriveMode.Slerp;
            float inertia = hung * lever * lever, w = Tuning.PoseRate;
            d.Poses.Add(new PoseJoint
            {
                Joint = j, Body = child, Parent = parent, Start = Quaternion.Inverse(parent.rotation) * child.rotation,
                Spring = inertia * w * w, Damper = 2f * inertia * w * Tuning.PoseDamping
            });
        }

        public static void FixedTick()
        {
            float now = Time.time;
            foreach (var d in all)
            {
                Vector3 momentum = Vector3.zero;
                float mass = 0f;
                foreach (var b in d.Bodies) if (b != null) { momentum += b.linearVelocity * b.mass; mass += b.mass; }
                d.Velocity = mass > 0f ? momentum / mass : Vector3.zero;

                bool held = false;
                foreach (var b in d.Bodies) if (HandHold.Holds(b)) { held = true; break; }
                if (held) { Follow(d); if (d.Limp) Drive(d, true); }
                else if (d.WasHeld)
                {
                    if (Fastest(d, false) > Tuning.PoseLooseSpeed) Loosen(d);
                    else Follow(d);
                }
                else if (d.Limp && Still(d, now)) { Follow(d); Drive(d, true); }
                d.WasHeld = held;
            }
        }

        public static void Loosen(int actor) { Dummy d = Get(actor); if (d != null) Loosen(d); }

        static void Loosen(Dummy d)
        {
            d.StillSince = -1f;
            Drive(d, false);
        }

        static void Follow(Dummy d)
        {
            foreach (var p in d.Poses)
                if (p.Joint != null && p.Body != null && p.Parent != null)
                    p.Joint.targetRotation = Quaternion.Inverse(Quaternion.Inverse(p.Parent.rotation) * p.Body.rotation) * p.Start;
        }

        static void Drive(Dummy d, bool on)
        {
            d.Limp = !on;
            foreach (var p in d.Poses)
                if (p.Joint != null)
                    p.Joint.slerpDrive = on ? new JointDrive { positionSpring = p.Spring, positionDamper = p.Damper, maximumForce = p.Spring * Tuning.PoseMaxAngle * Mathf.Deg2Rad } : default(JointDrive);
        }

        static float Fastest(Dummy d, bool spin)
        {
            float top = 0f;
            foreach (var b in d.Bodies) if (b != null) top = Mathf.Max(top, spin ? b.angularVelocity.magnitude : b.linearVelocity.magnitude);
            return top;
        }

        static bool Still(Dummy d, float now)
        {
            if (Fastest(d, false) > Tuning.PoseStillSpeed || Fastest(d, true) > Tuning.PoseStillSpin) { d.StillSince = -1f; return false; }
            if (d.StillSince < 0f) d.StillSince = now;
            return now - d.StillSince >= Tuning.PoseStillSeconds;
        }

        static Dummy Get(int actor)
        {
            foreach (var d in all) if (d.Actor == actor) return d;
            return null;
        }

        static void Remove(Dummy d)
        {
            ArmUtilities.StandIns.Remove(d.Actor);
            ArmUtilities.Forget(d.Rig);
            Pieces.Forget(d.Rig);
            Actors.Remove(d.Actor);
            foreach (var p in d.Parts) if (p != null) Object.Destroy(p);
            if (d.Body != null) Object.Destroy(d.Body);
            all.Remove(d);
        }

        public static void Clear()
        {
            HandHold.Release(true);
            HandHold.Release(false);
            while (all.Count > 0) Remove(all[0]);
            Pieces.ClearPieces();
            Wounds.ClearAll();
            Blood.Stop();
        }
    }
}
