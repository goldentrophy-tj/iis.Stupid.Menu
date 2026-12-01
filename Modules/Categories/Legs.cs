/*
 * ii's Stupid Menu  Modules/Categories/Legs.cs
 * A mod menu for Gorilla Tag with over 2000+ mods
 *
 * Copyright (C) 2026  Goldentrophy Software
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

using HarmonyLib;
using iiMenu.Extensions;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace iiMenu.Modules.Categories
{
    // Reduced port of GorillaLegs by PurpleMoonieee-Real (GPL-3.0): https://github.com/PurpleMoonieee-Real/GorillaLegs
    public static class Legs
    {
        private const float ShoulderDrop = 0.35f;
        private const float HandRaise = 0.002f;
        private const float HandTowardTorso = 0.0465f;

        public static bool enabled;

        private sealed class HandProxy
        {
            public Transform source, proxy;
            public Vector3 rootToMarkerLocal;
            public readonly Dictionary<Transform, Transform> map = new Dictionary<Transform, Transform>();
        }

        private sealed class BoneBackup
        {
            public SkinnedMeshRenderer renderer;
            public Transform[] bones;
            public Transform rootBone;
        }

        private sealed class RigState
        {
            public Transform leftShoulder, rightShoulder;
            public Vector3 leftOriginal, rightOriginal;
            public bool hasOriginals, visualReady;
            public float nextLookup;
            public readonly List<HandProxy> hands = new List<HandProxy>();
            public readonly List<BoneBackup> backups = new List<BoneBackup>();
        }

        private static readonly Dictionary<VRRig, RigState> states = new Dictionary<VRRig, RigState>();

        private static Transform FindDescendant(Transform root, string name)
        {
            if (root.name == name)
                return root;

            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindDescendant(root.GetChild(i), name);
                if (found != null)
                    return found;
            }

            return null;
        }

        private static Transform CloneTree(Transform source, Transform parent, Dictionary<Transform, Transform> map)
        {
            GameObject clone = new GameObject("__LegsVisual_" + source.name) { hideFlags = HideFlags.HideInHierarchy };
            clone.transform.SetParent(parent, false);
            clone.transform.localPosition = source.localPosition;
            clone.transform.localRotation = source.localRotation;
            clone.transform.localScale = source.localScale;
            map[source] = clone.transform;

            for (int i = 0; i < source.childCount; i++)
                CloneTree(source.GetChild(i), clone.transform, map);

            return clone.transform;
        }

        private static HandProxy CreateHand(Transform rig, string root, string marker)
        {
            Transform source = rig.Find(root);
            SphereCollider collider = rig.Find(marker)?.GetComponent<SphereCollider>();
            if (source == null || collider == null)
                return null;

            HandProxy hand = new HandProxy
            {
                source = source,
                rootToMarkerLocal = source.InverseTransformVector(collider.bounds.center - source.position)
            };

            hand.proxy = CloneTree(source, source.parent, hand.map);
            return hand;
        }

        private static void CreateProxies(VRRig rig, RigState state)
        {
            HandProxy left = CreateHand(rig.transform, "rig/hand.L", "rig/hand.L/palm.01.L/GameGrabbableL/ScannableHand");
            HandProxy right = CreateHand(rig.transform, "rig/hand.R", "rig/hand.R/palm.01.R/GameGrabbableR/ScannableHand");

            if (left == null || right == null)
            {
                foreach (HandProxy hand in new[] { left, right })
                    if (hand != null)
                        Object.Destroy(hand.proxy.gameObject);

                return;
            }

            Dictionary<Transform, Transform> all = new Dictionary<Transform, Transform>(left.map);
            foreach (KeyValuePair<Transform, Transform> pair in right.map)
                all[pair.Key] = pair.Value;

            foreach (SkinnedMeshRenderer renderer in rig.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Transform[] original = renderer.bones;
                if (original == null || original.Length == 0)
                    continue;

                Transform[] replaced = (Transform[])original.Clone();
                bool changed = false;
                for (int i = 0; i < original.Length; i++)
                {
                    if (original[i] != null && all.TryGetValue(original[i], out Transform proxy))
                    {
                        replaced[i] = proxy;
                        changed = true;
                    }
                }

                Transform originalRoot = renderer.rootBone;
                bool rootChanged = originalRoot != null && all.TryGetValue(originalRoot, out Transform proxyRoot);
                if (!changed && !rootChanged)
                    continue;

                state.backups.Add(new BoneBackup { renderer = renderer, bones = original, rootBone = originalRoot });
                renderer.bones = replaced;
                if (rootChanged)
                    renderer.rootBone = all[originalRoot];
            }

            if (state.backups.Count == 0)
            {
                Object.Destroy(left.proxy.gameObject);
                Object.Destroy(right.proxy.gameObject);
                return;
            }

            state.hands.Add(left);
            state.hands.Add(right);
            state.visualReady = true;
        }

        public static void Apply(VRRig rig)
        {
            if (!enabled || rig == null)
                return;

            if (!states.TryGetValue(rig, out RigState state))
                states[rig] = state = new RigState();

            if (state.leftShoulder == null)
                state.leftShoulder = FindDescendant(rig.transform, "shoulder.L");
            if (state.rightShoulder == null)
                state.rightShoulder = FindDescendant(rig.transform, "shoulder.R");

            if (!state.visualReady && Time.unscaledTime >= state.nextLookup)
            {
                state.nextLookup = Time.unscaledTime + 1f;
                CreateProxies(rig, state);
            }

            if (state.leftShoulder == null || state.rightShoulder == null)
                return;

            if (!state.hasOriginals)
            {
                state.leftOriginal = state.leftShoulder.localPosition;
                state.rightOriginal = state.rightShoulder.localPosition;
                state.hasOriginals = true;
            }

            state.leftShoulder.localPosition = state.leftOriginal - Vector3.up * ShoulderDrop;
            state.rightShoulder.localPosition = state.rightOriginal - Vector3.up * ShoulderDrop;

            if (!state.visualReady)
                return;

            Vector3 offset = rig.transform.up * (HandRaise - ShoulderDrop) - rig.transform.forward * HandTowardTorso;
            foreach (HandProxy hand in state.hands)
            {
                foreach (KeyValuePair<Transform, Transform> pair in hand.map)
                {
                    if (pair.Key == null || pair.Value == null)
                        continue;

                    pair.Value.localPosition = pair.Key.localPosition;
                    pair.Value.localRotation = pair.Key.localRotation;
                    pair.Value.localScale = pair.Key.localScale;
                }

                hand.proxy.position = hand.source.position + hand.source.TransformVector(hand.rootToMarkerLocal) * 0.5f + offset;
            }
        }

        private static void Restore(VRRig rig, RigState state)
        {
            if (rig != null && state.hasOriginals)
            {
                if (state.leftShoulder != null)
                    state.leftShoulder.localPosition = state.leftOriginal;
                if (state.rightShoulder != null)
                    state.rightShoulder.localPosition = state.rightOriginal;
            }

            foreach (BoneBackup backup in state.backups)
            {
                if (backup.renderer == null)
                    continue;

                backup.renderer.bones = backup.bones;
                backup.renderer.rootBone = backup.rootBone;
            }

            foreach (HandProxy hand in state.hands)
                if (hand.proxy != null)
                    Object.Destroy(hand.proxy.gameObject);
        }

        public static void Enable() => enabled = true;

        public static void Update()
        {
            foreach (VRRig rig in states.Keys.ToList())
            {
                if (rig != null && Players.ActiveRigs.Contains(rig))
                    continue;

                Restore(rig, states[rig]);
                states.Remove(rig);
            }
        }

        public static void Disable()
        {
            enabled = false;

            foreach (KeyValuePair<VRRig, RigState> pair in states)
                Restore(pair.Key, pair.Value);

            states.Clear();
        }
    }

    [HarmonyPatch(typeof(VRRig), nameof(VRRig.PostTick))]
    public class LegsPatch
    {
        public static void Postfix(VRRig __instance) =>
            Legs.Apply(__instance);
    }
}
