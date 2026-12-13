/*
 * ii's Stupid Menu  Libraries/Holdables/LckCamera.cs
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

using GorillaExtensions;
using GorillaLocomotion.Climbing;
using iiMenu.Core;
using iiMenu.Libraries.Interface;
using iiMenu.Modules.Classes;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static iiMenu.Extensions.GameObj;
using static iiMenu.Extensions.Random;
using static iiMenu.Libraries.Controls.Controllers;
using static iiMenu.Modules.Categories.Fun;
using static iiMenu.Modules.Categories.Projectile;
using static iiMenu.Modules.Classes.GunLibrary;
using Manager = iiMenu.Modules.Manager;
using Object = UnityEngine.Object;

namespace iiMenu.Libraries.Holdables
{
    public static class LckCamera
    {
        private static float drivenUntil;
        public static bool Driven => Time.time < drivenUntil;

        private static float nextCameraError;
        private static LckSocialCamera cococamCache, tabletCache;

        public static LckSocialCamera GetSocialCamera(bool tablet)
        {
            LckSocialCameraManager manager = ManagerRegistry.LckSocialCameraManager;
            LckSocialCamera camera = manager == null ? null : tablet ? manager._networkedTablet : manager._networkedCococam;

            if (camera == null && !iiMenu.Core.Networking.InRoom)
            {
                CameraError("Join a room first, your social camera only exists online.");
                return null;
            }

            if (camera == null)
            {
                ref LckSocialCamera cache = ref tablet ? ref tabletCache : ref cococamCache;
                if (cache == null)
                    cache = GetAllType<LckSocialCamera>().FirstOrDefault(c => c.IsLocallyOwned && !c.m_isCorrupted && (c.m_cameraType == LckSocialCamera.CameraType.Tablet) == tablet);

                camera = cache;
            }

            if (camera == null)
                CameraError("Couldn't find your social camera.");

            return camera;
        }

        private static void CameraError(string message)
        {
            if (Time.time < nextCameraError)
                return;

            nextCameraError = Time.time + 3f;
            Notifications.SendFormat("red", "ERROR", message);
        }

        private static readonly Dictionary<LckSocialCamera, GameObject> mockBalls = new Dictionary<LckSocialCamera, GameObject>();
        private static Coroutine mockCoroutine;

        private static void ShowMock(LckSocialCamera camera, bool active)
        {
            if (!mockBalls.TryGetValue(camera, out GameObject ball) || ball == null)
            {
                if (!active)
                    return;

                ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.Destroy(ball.GetComponent<Collider>());
                ball.transform.SetParent(camera.transform, false);
                ball.transform.localScale = Vector3.one * 0.1f;
                mockBalls[camera] = ball;
            }

            ball.SetActive(active);

            if (active && mockCoroutine == null)
                mockCoroutine = iiMenu.Libraries.Core.Coroutines.instance.StartCoroutine(HideMocks());
        }

        private static IEnumerator HideMocks()
        {
            while (Driven)
                yield return null;

            foreach (GameObject ball in mockBalls.Values)
                if (ball != null)
                    ball.SetActive(false);

            mockCoroutine = null;
        }

        public static void Drive(LckSocialCamera camera, bool active)
        {
            ShowMock(camera, active);

            drivenUntil = Time.time + 0.25f;
            camera.visible = active;
            camera.recording = active;

            camera.m_CameraVisuals?.SetNetworkedVisualsActive(active);
            camera.m_CameraVisuals?.SetRecordingState(active);
        }

        public static void CameraGun()
        {
            GunLibrary.Point(NewPointer =>
            {
                LckSocialCamera camera = GetSocialCamera(false);
                if (camera == null) return;
                Drive(camera, true);

                camera.transform.position = NewPointer.transform.position + Vector3.up;
            });
        }

        public static void TabletGun()
        {
            GunLibrary.Point(NewPointer =>
            {
                LckSocialCamera camera = GetSocialCamera(true);
                if (camera == null) return;
                Drive(camera, true);

                camera.transform.position = NewPointer.transform.position + Vector3.up;
            });
        }
        public static void CameraSpam()
        {
            if (rightGrab && Time.time > cameraSpamDelay)
            {
                cameraSpamDelay = Time.time + 0.25f;
                cameraSpamType = !cameraSpamType;

                LckSocialCamera camera = GetSocialCamera(!cameraSpamType);
                if (camera == null) return;

                GameObject cameraSpamObject = new GameObject("iiMenu_CameraSpamObject");
                cameraSpamObject.transform.localScale = Vector3.one * 0.2f;
                cameraSpamObject.layer = References.PhysicsLayer;

                if (Manager.GetIndex("Bug Colliders").enabled)
                {
                    SphereCollider collider = cameraSpamObject.AddComponent<SphereCollider>();

                    if (Manager.GetIndex("Bouncy Bug").enabled)
                    {
                        collider.material.bounciness = 1f;
                        collider.material.bounceCombine = PhysicsMaterialCombine.Maximum;
                        collider.material.dynamicFriction = 0f;
                    }
                }

                cameraSpamObject.transform.position = References.RightHand.position + GetGunDirection(References.RightHand) * 0.5f;
                cameraSpamObject.transform.rotation = References.RightHand.rotation;

                Rigidbody rigidbody = cameraSpamObject.AddComponent<Rigidbody>();
                rigidbody.linearVelocity = GetGunDirection(References.RightHand) * ShootStrength;
                rigidbody.angularVelocity = RandomVector3(100f);

                rigidbody.useGravity = !Manager.GetIndex("Zero Gravity Bugs").enabled;

                Drive(camera, true);

                camera.gameObject.GetOrAddComponent<ClampPosition>().targetTransform = cameraSpamObject.transform;

                cameraSpamObject.AddComponent<DestroyOnRest>();
                Object.Destroy(cameraSpamObject, 30f);
            }
        }

        public static void DisableCameraSpam()
        {
            LckSocialCamera camera = GetSocialCamera(false);
            if (camera == null) return;

            if (camera.GetComponent<ClampPosition>() != null)
                Object.Destroy(camera.GetComponent<ClampPosition>());
        }

        public static void PhysicalCamera()
        {
            LckSocialCamera camera = GetSocialCamera(false);
            if (camera == null) return;

            if (!camera.visible)
            {
                camera.transform.position = References.RightHand.position;
                camera.transform.rotation = References.RightHand.rotation;

                Drive(camera, true);
            }

            if (!grabbingCamera)
            {
                bool canGrabLeft = Vector3.Distance(References.LeftHand.position, camera.transform.position) < 0.3f && leftGrab;
                bool canGrabRight = Vector3.Distance(References.RightHand.position, camera.transform.position) < 0.3f && rightGrab;

                if (canGrabLeft || canGrabRight)
                {
                    grabbingCamera = true;
                    grabbingHand = canGrabLeft;
                }
            }
            else
            {
                Transform targetTransform = grabbingHand ?
                    References.LeftHand :
                    References.RightHand;

                camera.transform.position = targetTransform.position;
                camera.transform.rotation = targetTransform.rotation;

                GorillaVelocityTracker tracker = camera.gameObject.GetOrAddComponent<GorillaVelocityTracker>();
                GorillaVelocityEstimator estimator = camera.gameObject.GetOrAddComponent<GorillaVelocityEstimator>();

                if (grabbingHand ? !leftGrab : !rightGrab)
                {
                    grabbingCamera = false;

                    GameObject bugSpamObject = new GameObject("iiMenu_BugSpamObject");
                    bugSpamObject.transform.localScale = Vector3.one * 0.2f;
                    bugSpamObject.layer = References.PhysicsLayer;

                    if (Manager.GetIndex("Bug Colliders").enabled)
                    {
                        SphereCollider collider = bugSpamObject.AddComponent<SphereCollider>();

                        if (Manager.GetIndex("Bouncy Bug").enabled)
                        {
                            collider.material.bounciness = 1f;
                            collider.material.bounceCombine = PhysicsMaterialCombine.Maximum;
                            collider.material.dynamicFriction = 0f;
                        }
                    }

                    bugSpamObject.transform.position = camera.transform.position;
                    bugSpamObject.transform.rotation = camera.transform.rotation;

                    Rigidbody rigidbody = bugSpamObject.AddComponent<Rigidbody>();
                    rigidbody.linearVelocity = tracker.GetAverageVelocity(true, 0);
                    rigidbody.angularVelocity = estimator.angularVelocity;

                    rigidbody.useGravity = !Manager.GetIndex("Zero Gravity Bugs").enabled;

                    camera.gameObject.GetOrAddComponent<ClampPosition>().targetTransform = bugSpamObject.transform;

                    bugSpamObject.AddComponent<DestroyOnRest>();
                    Object.Destroy(bugSpamObject, 30f);
                }
            }
        }

        public static void GrabCamera()
        {
            if (rightGrab)
            {
                LckSocialCamera camera = GetSocialCamera(false);
                if (camera == null) return;
                Drive(camera, true);

                camera.transform.position = References.RightHand.position;
                camera.transform.rotation = References.RightHand.rotation;
            }
        }

        public static void GrabTablet()
        {
            if (rightGrab)
            {
                LckSocialCamera camera = GetSocialCamera(true);
                if (camera == null) return;
                Drive(camera, true);

                camera.transform.position = References.RightHand.position;
                camera.transform.rotation = References.RightHand.rotation;
            }
        }

        public static void DestroyCamera()
        {
            LckSocialCamera camera = GetSocialCamera(false);
            if (camera == null) return;
            Drive(camera, false);
        }

        public static void DestroyTablet()
        {
            LckSocialCamera camera = GetSocialCamera(true);
            if (camera == null) return;
            Drive(camera, false);
        }

        public static void SpazCamera()
        {
            LckSocialCamera camera = GetSocialCamera(false);
            if (camera == null) return;
            Drive(camera, true);

            camera.transform.rotation = RandomQuaternion();
        }

        public static void SpazTablet()
        {
            LckSocialCamera camera = GetSocialCamera(true);
            if (camera == null) return;
            Drive(camera, true);

            camera.transform.rotation = RandomQuaternion();
        }

        public static void OrbitCamera()
        {
            LckSocialCamera camera = GetSocialCamera(false);
            if (camera == null) return;
            Drive(camera, true);

            camera.transform.position = References.HeadCollider.transform.position + new Vector3(MathF.Cos(240f + (float)Time.frameCount / 30), 1, MathF.Sin(240f + (float)Time.frameCount / 30));
        }

        public static void OrbitTablet()
        {
            LckSocialCamera camera = GetSocialCamera(false);
            if (camera == null) return;
            Drive(camera, true);

            camera.transform.position = References.HeadCollider.transform.position + new Vector3(MathF.Cos(60f + (float)Time.frameCount / 30), 1, MathF.Sin(240f + (float)Time.frameCount / 30));
        }

        public static void CameraAura()
        {
            LckSocialCamera camera = GetSocialCamera(false);
            if (camera == null) return;
            Drive(camera, true);

            camera.transform.position = References.HeadCollider.transform.position + RandomVector3();
            camera.transform.rotation = RandomQuaternion();
        }

        public static void TabletAura()
        {
            LckSocialCamera camera = GetSocialCamera(true);
            if (camera == null) return;
            Drive(camera, true);

            camera.transform.position = References.HeadCollider.transform.position + RandomVector3();
            camera.transform.rotation = RandomQuaternion();
        }

        public static void BecomeCamera()
        {
            References.LocalRig.enabled = false;
            References.LocalRig.transform.position = References.BodyCollider.transform.position - Vector3.up * 99999f;

            LckSocialCamera camera = GetSocialCamera(false);
            if (camera == null) return;
            Drive(camera, true);

            camera.transform.position = References.BodyCollider.transform.position;
            camera.transform.rotation = References.HeadCollider.transform.rotation;
        }

        public static void BecomeTablet()
        {
            References.LocalRig.enabled = false;
            References.LocalRig.transform.position = References.BodyCollider.transform.position - Vector3.up * 99999f;

            LckSocialCamera camera = GetSocialCamera(true);
            if (camera == null) return;
            Drive(camera, true);

            camera.transform.position = References.BodyCollider.transform.position;
            camera.transform.rotation = References.HeadCollider.transform.rotation;
        }
    }
}
