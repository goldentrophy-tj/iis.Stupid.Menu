/*
 * ii's Stupid Menu  Modules/Classes/DummyRig.cs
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

using GorillaGameModes;
using GorillaNetworking;
using GorillaTagScripts;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Patches.Safety.RPC;
using Photon.Pun;
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace iiMenu.Modules.Classes
{
    /// <summary>Gives a test dummy a real VRRig, so everything that aims at players can aim at it too.</summary>
    public static class DummyRig
    {
        public const string Name = "iiMenu_TestRig";

        public static Shader GameShader => GameObj.FindShader("GorillaTag/UberShader");
        public static int SlingshotLayer => LayerMask.NameToLayer("GorillaSlingshotCollider");

        public static bool Is(VRRig rig) => rig != null && rig.creator != null && DummyGuard.Is(rig.creator.ActorNumber);
        public static TestDummy Of(NetPlayer player) => player == null ? null : Of(player.ActorNumber);
        public static TestDummy Of(int actor) => DummyGuard.Is(actor) ? TestDummy.Numbered(actor - DummyGuard.FirstActor) : null;

        /// <summary>True once after the network guard held something back for this dummy.</summary>
        public static bool TakeReached(int number)
        {
            if (DummyGuard.Reached != DummyGuard.FirstActor + number)
                return false;
            DummyGuard.Reached = 0;
            return true;
        }

        /// <summary>
        /// A copy of only the parts of your own rig that mods look at. The rig component stays off and never wakes up,
        /// so the game does not know about it. The other components sit on an object that is never turned on.
        /// </summary>
        public static VRRig Build(GameObject holder, int number, Material cloth)
        {
            VRRig local = References.LocalRig;
            VRRig rig = holder.AddComponent<VRRig>();
            rig.enabled = false;
            FillIn(rig);

            Dictionary<Transform, Transform> copies = new Dictionary<Transform, Transform> { [local.transform] = holder.transform };
            Transform Copy(Transform source)
            {
                if (source == null)
                    return null;
                if (copies.TryGetValue(source, out Transform copy))
                    return copy;

                Transform parent = source.parent != null && source.IsChildOf(local.transform) ? Copy(source.parent) : holder.transform;
                copy = new GameObject(source.name).transform;
                copy.SetParent(parent, false);
                copy.SetLocalPositionAndRotation(source.localPosition, source.localRotation);
                copy.localScale = source.localScale;
                return copies[source] = copy;
            }

            SkinnedMeshRenderer CopySkin(SkinnedMeshRenderer source)
            {
                SkinnedMeshRenderer skin = Copy(source.transform).gameObject.AddComponent<SkinnedMeshRenderer>();
                Transform[] bones = source.bones;
                for (int i = 0; i < bones.Length; i++)
                    bones[i] = Copy(bones[i]);
                skin.sharedMesh = source.sharedMesh;
                skin.bones = bones;
                skin.rootBone = Copy(source.rootBone);
                skin.localBounds = source.localBounds;
                skin.sharedMaterials = source.sharedMaterials;
                skin.gameObject.layer = source.gameObject.layer;
                return skin;
            }

            rig.mainSkin = CopySkin(local.mainSkin);
            rig.mainSkin.sharedMesh = local.bodyRenderer.defaultBodyMesh != null ? local.bodyRenderer.defaultBodyMesh : local.mainSkin.sharedMesh;
            SkinnedMeshRenderer bones = local.skeleton != null && local.skeleton.renderer != null ? CopySkin(local.skeleton.renderer) : null;
            if (bones != null)
                bones.enabled = false;

            rig.head.rigTarget = Copy(local.head.rigTarget);
            rig.leftHand.rigTarget = Copy(local.leftHand.rigTarget);
            rig.rightHand.rigTarget = Copy(local.rightHand.rigTarget);
            rig.headMesh = Copy(local.headMesh.transform).gameObject;
            rig.headConstraint = Copy(local.headConstraint);
            rig.bodyTransform = Copy(local.bodyTransform);
            rig.leftHandTransform = Copy(local.leftHandTransform);
            rig.rightHandTransform = Copy(local.rightHandTransform);
            TestDummy.Pose(holder.transform, rig.mainSkin);

            Material[] looks = (Material[])local.materialsToChangeTo.Clone();
            looks[0] = cloth;
            rig.materialsToChangeTo = looks;

            GameObject parts = new GameObject("Parts");
            parts.SetActive(false);
            parts.transform.SetParent(holder.transform, false);
            rig.rigContainer = parts.AddComponent<RigContainer>();
            rig.rigContainer.vrrig = rig;
            rig.reliableState = parts.GetComponent<VRRigReliableState>();
            rig.bodyRenderer = parts.AddComponent<GorillaBodyRenderer>();
            rig.skeleton = parts.AddComponent<XRaySkeleton>();
            rig.skeleton.renderer = bones;
            rig.zoneEntity = parts.AddComponent<ZoneEntityBSP>();
            rig.leftHandLink = parts.AddComponent<TakeMyHand_HandLink>();
            rig.rightHandLink = parts.AddComponent<TakeMyHand_HandLink>();
            rig.leftHandLink.myRig = rig.rightHandLink.myRig = rig;
            rig.voiceAudio = parts.AddComponent<AudioSource>();
            rig.playerText1 = parts.AddComponent<TMPro.TextMeshPro>();
            rig.netView = parts.AddComponent<NetworkView>();
            rig.netView.punView = parts.GetComponent<PhotonView>();
            rig.cosmeticSet = new CosmeticsController.CosmeticSet();
            rig.tryOnSet = new CosmeticsController.CosmeticSet();

            foreach (MonoBehaviour part in parts.GetComponents<MonoBehaviour>())
                FillIn(part);

            int actor = DummyGuard.FirstActor + number;
            rig.creator = DummyGuard.Add(actor, "DUMMY " + number);
            Players.creationDateCache[rig.creator.UserId] = "Test Dummy";
            return rig;
        }

        // Outside the editor, a component that is added by code has nothing in the fields a prefab would fill in
        private static void FillIn(MonoBehaviour part)
        {
            foreach (FieldInfo field in part.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                Type type = field.FieldType;
                if (type.IsValueType || field.IsNotSerialized || field.IsInitOnly || !(field.IsPublic || field.IsDefined(typeof(SerializeField), false)) || field.GetValue(part) != null)
                    continue;
                if (type.IsArray && type.GetArrayRank() == 1)
                    field.SetValue(part, Array.CreateInstance(type.GetElementType(), 0));
                else if (type.IsGenericType ? type.GetGenericTypeDefinition() == typeof(List<>) : type.IsSerializable && !type.IsAbstract && !typeof(Delegate).IsAssignableFrom(type) && type.GetConstructor(Type.EmptyTypes) != null)
                    field.SetValue(part, Activator.CreateInstance(type));
            }
        }

        /// <summary>Runs a mod that is aimed at a dummy. Nothing it sends leaves this PC, and it may expect things only a real player has.</summary>
        public static void Practice<T>(VRRig rig, System.Action<T> mod, T aim)
        {
            DummyGuard.Aimed = rig.creator.ActorNumber;
            try
            {
                mod(aim);
            }
            catch (System.Exception exception)
            {
                Logs.Debug(exception);
            }
            finally
            {
                DummyGuard.Aimed = 0;
            }
        }

        public static void Prepare(VRRig rig) =>
            rig.zoneEntity.currentNode = References.LocalRig.zoneEntity.currentNode;

        public static void Release(VRRig rig)
        {
            if (GunLibrary.lockTarget == rig)
            {
                GunLibrary.gunLocked = false;
                GunLibrary.lockTarget = null;
            }
        }

        #region Game modes

        public static bool LocalTagged => References.LocalRig.IsTagged();

        public static DummyRules Rules
        {
            get
            {
                GorillaGameManager mode = GorillaGameManager.instance;
                if (mode == null || !Networking.InRoom)
                    return DummyRules.None;

                switch (mode.GameType())
                {
                    case GameModeType.Infection:
                    case GameModeType.InfectionCompetitive:
                    case GameModeType.SuperInfect:
                    case GameModeType.PropHunt:
                        return mode is GorillaTagManager { isCurrentlyTag: true } ? DummyRules.It : DummyRules.Tag;
                    case GameModeType.Ghost:
                    case GameModeType.Ambush:
                        return DummyRules.Ambush;
                    case GameModeType.FreezeTag:
                        return DummyRules.Freeze;
                    case GameModeType.HuntDown:
                        return DummyRules.Hunt;
                    case GameModeType.Paintbrawl:
                        return DummyRules.Brawl;
                    default:
                        return DummyRules.None;
                }
            }
        }

        public static float FreezeSeconds => GorillaGameManager.instance is GorillaFreezeTagManager freeze ? freeze.freezeDuration : 0f;

        /// <summary>A guardian sends players flying, so a dummy flies further too.</summary>
        public static float HandStrength =>
            GorillaGameManager.instance is GorillaGuardianManager guardian && Networking.InRoom && guardian.IsPlayerGuardian(Networking.LocalPlayer) ? 2.5f : 1f;

        public static void TagSound() => References.LocalRig.PlayTagSoundLocal(0, 0.25f, false);

        #endregion
    }
}
