/*
 * ii's Stupid Menu  Core/References.cs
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
using GorillaLocomotion;
using GorillaNetworking;
using UnityEngine;

namespace iiMenu.Core
{
    public class References
    {
        public static VRRig LocalRig
        {
            get => VRRig.LocalRig;
        }

        private static int physicsLayer = -1;

        public static int PhysicsLayer
        {
            get
            {
                if (physicsLayer >= 0)
                    return physicsLayer;

                if (Player == null)
                    return 3;

                int environmentMask = Player.locomotionEnabledLayers.value;
                int[] avoid = { 8, 10, 11, 13, 14, 15, 18 };
                int bestLayer = 3, bestScore = int.MinValue;
                for (int candidate = 0; candidate < 32; candidate++)
                {
                    if (candidate == 5 || candidate == 19 || candidate == 22) continue;
                    if (candidate != 0 && string.IsNullOrEmpty(LayerMask.LayerToName(candidate))) continue;

                    int score = 0;
                    for (int environment = 0; environment < 32; environment++)
                        if ((environmentMask & (1 << environment)) != 0 && Physics.GetIgnoreLayerCollision(candidate, environment))
                            score -= 1000;

                    if ((environmentMask & (1 << candidate)) == 0) score += 20;
                    foreach (int layer in avoid)
                        if (Physics.GetIgnoreLayerCollision(candidate, layer)) score += 3;

                    if (score <= bestScore) continue;
                    bestScore = score;
                    bestLayer = candidate;
                }

                return physicsLayer = bestLayer;
            }
        }

        public static GorillaTagger Tagger
        {
            get => GorillaTagger.Instance;
        }

        public static GTPlayer Player
        {
            get => GTPlayer.Instance;
        }

        public static ControllerInputPoller InputPoller
        {
            get => ControllerInputPoller.instance;
        }

        public static GorillaComputer Computer
        {
            get => GorillaComputer.instance;
        }

        public static SphereCollider HeadCollider
        {
            get => GorillaTagger.Instance.headCollider;
        }

        public static CapsuleCollider BodyCollider
        {
            get => GorillaTagger.Instance.bodyCollider;
        }

        public static Transform LeftHand
        {
            get => GorillaTagger.Instance.leftHandTransform;
        }

        public static Transform RightHand
        {
            get => GorillaTagger.Instance.rightHandTransform;
        }

        public static Rigidbody Rigidbody
        {
            get => GorillaTagger.Instance.rigidbody;
        }

        private static Camera mainCamera;
        public static Camera MainCamera
        {
            get => mainCamera != null && mainCamera.isActiveAndEnabled ? mainCamera : mainCamera = Camera.main;
        }

        public static NetworkView MyRigView
        {
            get => GorillaTagger.Instance.myVRRig;
        }
    }
}
