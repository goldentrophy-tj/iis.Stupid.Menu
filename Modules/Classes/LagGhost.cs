/*
 * ii's Stupid Menu  Modules/Classes/LagGhost.cs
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

using iiMenu.Modules.Classes.Body;
using GorillaExtensions;
using iiMenu.Extensions;
using iiMenu.Modules.Categories;
using iiMenu.Patches.Netcode;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace iiMenu.Modules.Classes
{
    /// <summary>
    /// See-through copies of other players, posed from their newest data while Fake Lag holds back their real rigs.
    /// It has its own arm solver because the game's one only has room for 20 rigs.
    /// </summary>
    public static class LagGhost
    {
        private const float Opacity = 0.5f;

        internal sealed class Ghost
        {
            public GameObject Holder;
            public SkinnedMeshRenderer Skin;
            public Material Material;
            public bool Placed;

            public Transform Head;
            public Transform Body;
            public Arm Left;
            public Arm Right;
            public Quaternion HeadSpace;
            public Quaternion HeadRotation = Quaternion.identity;
            public Quaternion BodyRotation;
        }

        internal sealed class Arm
        {
            public Transform Upper;
            public Transform Lower;
            public Transform Hand;
            public Quaternion UpperRest;
            public Quaternion LowerRest;
            public Matrix4x4 Space;
            public Vector3 Position;
            public Quaternion Rotation = Quaternion.identity;
            public Vector3 Elbow;
        }

        private static readonly Dictionary<VRRig, InputStruct> latest = new Dictionary<VRRig, InputStruct>();
        private static readonly Dictionary<VRRig, Ghost> ghosts = new Dictionary<VRRig, Ghost>();
        private static readonly List<VRRig> left = new List<VRRig>();
        private static Mesh whiteMesh;

        public static void Receive(VRRig rig, InputStruct data) => latest[rig] = data;

        public static void Update()
        {
            left.Clear();
            foreach (VRRig rig in latest.Keys)
                if (!Players.IsActiveRig(rig))
                    left.Add(rig);
            foreach (VRRig gone in left)
                Remove(gone);

            bool hidden = Manager.GetIndex("Hidden on Camera").enabled;
            foreach (KeyValuePair<VRRig, InputStruct> pair in latest)
            {
                VRRig rig = pair.Key;
                if (rig.isLocal || rig.mainSkin == null) continue;

                if (!ghosts.TryGetValue(rig, out Ghost ghost))
                    ghosts[rig] = ghost = Create(rig, false);

                Pose(rig, ghost, pair.Value);

                Color color = Visual.ThemedColor(rig.GetColor(), ghost.Holder.transform.position.y);
                color.a *= Opacity;
                ghost.Material.color = color;
                ghost.Skin.gameObject.layer = hidden ? 19 : 0;
            }
        }

        public static void Clear()
        {
            if (latest.Count == 0) return;
            foreach (VRRig rig in latest.Keys.ToList())
                Remove(rig);
        }

        private static void Remove(VRRig rig)
        {
            latest.Remove(rig);
            if (!ghosts.TryGetValue(rig, out Ghost ghost)) return;
            ghosts.Remove(rig);
            Object.Destroy(ghost.Holder);
            Object.Destroy(ghost.Material);
        }

        internal static Ghost Create(VRRig rig, bool solid)
        {
            // The game only fills this in once the rig has been sent or received
            GorillaIK ik = rig.myIk != null ? rig.myIk : rig.myIk = rig.GetComponent<GorillaIK>();
            Ghost ghost = new Ghost { Holder = new GameObject("iiMenu_LagGhost") };
            Dictionary<Transform, Transform> bones = new Dictionary<Transform, Transform> { [rig.transform] = ghost.Holder.transform };

            Transform Copy(Transform source)
            {
                if (source == null) return ghost.Holder.transform;
                if (bones.TryGetValue(source, out Transform copy)) return copy;

                copy = new GameObject(source.name).transform;
                copy.SetParent(Copy(source.parent), false);
                copy.localPosition = source.localPosition;
                copy.localRotation = source.localRotation;
                copy.localScale = source.localScale;
                return bones[source] = copy;
            }

            Matrix4x4 Space(Transform target) => rig.transform.worldToLocalMatrix * target.parent.localToWorldMatrix;

            Arm CopyArm(Transform upper, Transform lower, Transform hand, Quaternion upperRest, Quaternion lowerRest, Transform target) => new Arm
            {
                Upper = Copy(upper), Lower = Copy(lower), Hand = Copy(hand),
                UpperRest = upperRest, LowerRest = lowerRest, Space = Space(target)
            };

            ghost.Head = Copy(ik.headBone);
            ghost.Body = Copy(ik.bodyBone);
            ghost.Left = CopyArm(ik.leftUpperArm, ik.leftLowerArm, ik.leftHand, ik.initialUpperLeft, ik.initialLowerLeft, rig.leftHand.rigTarget);
            ghost.Right = CopyArm(ik.rightUpperArm, ik.rightLowerArm, ik.rightHand, ik.initialUpperRight, ik.initialLowerRight, rig.rightHand.rigTarget);
            ghost.HeadSpace = Space(rig.head.rigTarget).rotation;

            SkinnedMeshRenderer source = rig.mainSkin;
            if (whiteMesh == null && !solid)
            {
                // The shader multiplies by the mesh's own colors
                whiteMesh = Object.Instantiate(source.sharedMesh);
                whiteMesh.colors32 = Enumerable.Repeat((Color32)Color.white, whiteMesh.vertexCount).ToArray();
            }

            if (!solid)
                ghost.Material = new Material(GameObj.FindShader("GUI/Text Shader"));
            GameObject skin = new GameObject("Skin");
            skin.transform.SetParent(ghost.Holder.transform, false);
            ghost.Skin = skin.AddComponent<SkinnedMeshRenderer>();
            ghost.Skin.sharedMesh = solid ? source.sharedMesh : whiteMesh;
            ghost.Skin.bones = source.bones.Select(Copy).ToArray();
            ghost.Skin.rootBone = source.rootBone == null ? null : Copy(source.rootBone);
            ghost.Skin.localBounds = source.localBounds;
            ghost.Skin.sharedMaterials = solid ? source.sharedMaterials : Enumerable.Repeat(ghost.Material, whiteMesh.subMeshCount).ToArray();
            return ghost;
        }

        internal static void Place(Ghost ghost, VRRig rig, HumanBody.Rig pose)
        {
            Transform root = ghost.Holder.transform;
            root.SetPositionAndRotation(pose.position, pose.rotation);
            root.localScale = Vector3.one;
            ghost.Body.localRotation = rig.myIk.bodyInitialRot;
            ghost.Head.rotation = pose.rotation * pose.head;
            PlaceArm(root, ghost.Left, pose.left);
            PlaceArm(root, ghost.Right, pose.right);
        }

        private static void PlaceArm(Transform root, Arm arm, HumanBody.Arm pose)
        {
            SolveArm(arm.Upper, arm.Lower, arm.Hand, arm.UpperRest, arm.LowerRest, root.TransformPoint(pose.position), pose.elbow);
            arm.Hand.rotation = root.rotation * pose.rotation;
        }

        private static void Pose(VRRig rig, Ghost ghost, InputStruct data)
        {
            Transform root = ghost.Holder.transform;
            GorillaIK ik = rig.myIk != null ? rig.myIk : rig.GetComponent<GorillaIK>();

            Vector3 position = root.position;
            position.SetValueSafe(BitPackUtils.UnpackWorldPosFromNetwork(data.position));
            Quaternion rotation = root.rotation;
            rotation.SetValueSafe(BitPackUtils.UnpackQuaternionFromNetwork(data.rotation));

            Quaternion head = ghost.HeadRotation;
            head.SetValueSafe(BitPackUtils.UnpackQuaternionFromNetwork(data.headRotation));
            ReadHand(ghost.Left, data.leftHandLong, out Vector3 leftPosition, out Quaternion leftRotation);
            ReadHand(ghost.Right, data.rightHandLong, out Vector3 rightPosition, out Quaternion rightRotation);

            bool straighten = RigSerialization.antiBodyTracking;
            if (straighten)
                RigSerialization.Straighten(rig, ref position, ref rotation, ref head, ref leftPosition, ref leftRotation, ref rightPosition, ref rightRotation);

            bool teleported = (data.packedFields & 0x100) != 0 && (position - root.position).sqrMagnitude > 1f;
            bool snap = !ghost.Placed || teleported;
            ghost.Placed = true;

            // The game smooths other players by the same amounts
            float blend = snap ? 1f : rig.lerpValueBody;
            root.SetPositionAndRotation(Vector3.Lerp(root.position, position, snap ? 1f : blend * 0.66f), Quaternion.Lerp(root.rotation, rotation, blend));
            root.localScale = Vector3.one * rig.scaleFactor;

            Quaternion body = ik.bodyInitialRot;
            if (data.usingNewIK && !straighten)
                body.SetValueSafe(BitPackUtils.UnpackQuaternionFromNetwork(data.bodyRotation));
            ghost.BodyRotation = snap ? body : Quaternion.Lerp(ghost.BodyRotation, body, blend);
            ghost.Body.localRotation = ghost.BodyRotation;

            ghost.HeadRotation = snap ? head : Quaternion.Lerp(ghost.HeadRotation, head, blend);
            ghost.Head.rotation = root.rotation * ghost.HeadSpace * ghost.HeadRotation;

            PoseArm(root, ghost.Left, leftPosition, leftRotation, data.usingNewIK, data.leftUpperArmRotation, snap, blend);
            PoseArm(root, ghost.Right, rightPosition, rightRotation, data.usingNewIK, data.rightUpperArmRotation, snap, blend);
        }

        private static void ReadHand(Arm arm, long packed, out Vector3 position, out Quaternion rotation)
        {
            BitPackUtils.UnpackHandPosRotFromNetwork(packed, out Vector3 sentPosition, out Quaternion sentRotation);
            position = arm.Position;
            position.SetValueSafe(sentPosition);
            rotation = arm.Rotation;
            rotation.SetValueSafe(sentRotation);
        }

        private static void PoseArm(Transform root, Arm arm, Vector3 position, Quaternion rotation, bool useElbow, int packedElbow, bool snap, float blend)
        {
            arm.Position = snap ? position : Vector3.Lerp(arm.Position, position, blend);
            arm.Rotation = snap ? rotation : Quaternion.Lerp(arm.Rotation, rotation, blend);

            if (useElbow)
            {
                Vector3 elbow = arm.Elbow;
                elbow.SetValueSafe(BitPackUtils.UnpackRelativePos16((ushort)packedElbow, Vector3.zero, 1f));
                arm.Elbow = snap ? elbow : Vector3.Lerp(arm.Elbow, elbow, blend);
            }

            Vector3 target = root.TransformPoint(arm.Space.MultiplyPoint3x4(arm.Position));
            SolveArm(arm.Upper, arm.Lower, arm.Hand, arm.UpperRest, arm.LowerRest, target, useElbow ? arm.Elbow : (Vector3?)null);
            arm.Hand.rotation = root.rotation * arm.Space.rotation * arm.Rotation;
        }

        // Same steps and bone lengths as GorillaIKMgr.IKJob
        private static readonly Vector3 shoulder = new Vector3(0f, 0.1454885f, -0.02598158f);
        private static readonly Vector3 forearm = new Vector3(0f, 0.4061671f, 0f);
        private static readonly Vector3 wrist = new Vector3(0f, 0.3816895f, 0f);

        public static void SolveArm(Transform upperBone, Transform lowerBone, Transform hand, Quaternion upperRest, Quaternion lowerRest, Vector3 worldTarget, Vector3? elbowDirection)
        {
            const float Margin = 0.001f;
            Vector3 target = upperBone.parent.InverseTransformPoint(worldTarget) - shoulder;
            Quaternion lowerWorldRest = upperRest * lowerRest;
            Vector3 toElbow = upperRest * forearm;
            Vector3 elbowToHand = lowerWorldRest * wrist;
            Vector3 toHand = toElbow + elbowToHand;

            float upperLength = toElbow.magnitude;
            float lowerLength = elbowToHand.magnitude;
            float reach = Mathf.Clamp(target.magnitude, Margin, upperLength + lowerLength - Margin);
            Vector3 handWay = toHand.normalized;
            Vector3 elbowWay = toElbow.normalized;
            Vector3 targetWay = target.normalized;

            float shoulderBefore = Angle(Vector3.Dot(handWay, elbowWay));
            float elbowBefore = Angle(Vector3.Dot(-elbowWay, elbowToHand.normalized));
            float swing = Angle(Vector3.Dot(handWay, targetWay));
            float shoulderAfter = Angle((lowerLength * lowerLength - upperLength * upperLength - reach * reach) / (-2f * upperLength * reach));
            float elbowAfter = Angle((reach * reach - upperLength * upperLength - lowerLength * lowerLength) / (-2f * upperLength * lowerLength));

            Vector3 bendAxis = Vector3.Cross(handWay, elbowWay).normalized;
            Vector3 swingAxis = Vector3.Cross(handWay, targetWay).normalized;
            Quaternion upper = upperRest
                * Quaternion.AngleAxis(swing, Quaternion.Inverse(upperRest) * swingAxis)
                * Quaternion.AngleAxis(shoulderAfter - shoulderBefore, Quaternion.Inverse(upperRest) * bendAxis);
            Quaternion lower = lowerRest * Quaternion.AngleAxis(elbowAfter - elbowBefore, Quaternion.Inverse(lowerWorldRest) * bendAxis);

            if (elbowDirection != null)
            {
                Vector3 current = Vector3.Cross(targetWay, (upper * forearm).normalized).normalized;
                Vector3 wanted = Vector3.Cross(targetWay, elbowDirection.Value.normalized).normalized;
                upper = Quaternion.AngleAxis(Vector3.SignedAngle(current, wanted, targetWay), targetWay) * upper;
            }

            upperBone.localRotation = upper;
            lowerBone.localRotation = lower;
            hand.position = lowerBone.TransformPoint(wrist);
        }

        private static float Angle(float cosine) => Mathf.Acos(Mathf.Clamp(cosine, -1f, 1f)) * Mathf.Rad2Deg;
    }
}
