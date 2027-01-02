/*
 * ii's Stupid Menu  Libraries/Holdables/LckCamera.cs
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
using GorillaExtensions;
using GorillaLocomotion.Climbing;
using iiMenu.Core;
using iiMenu.Libraries.Interface;
using iiMenu.Modules.Categories;
using iiMenu.Modules.Classes;
using iiMenu.Patches.Netcode;
using Photon.Pun;
using Photon.Realtime;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using UnityEngine.XR;
using static iiMenu.Extensions.GameObj;
using static iiMenu.Extensions.Players;
using static iiMenu.Extensions.Random;
using static iiMenu.Frontend.Settings;
using static iiMenu.Libraries.Controls.Controllers;
using static iiMenu.Libraries.Networking.Serialization;
using static iiMenu.Modules.Categories.Fun;
using static iiMenu.Modules.Categories.Projectile;
using static iiMenu.Modules.Classes.GunLibrary;
using Manager = iiMenu.Modules.Manager;
using Object = UnityEngine.Object;
using Security = iiMenu.Core.Security;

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

        private static readonly HashSet<LckSocialCamera> drivenCameras = new HashSet<LckSocialCamera>();
        private static Coroutine releaseCoroutine;

        private static void ShowModel(LckSocialCamera camera, bool active)
        {
            LCKSocialCameraFollower follower = camera.SocialCameraFollower;
            if (follower == null || follower.gameObject.activeSelf == active)
                return;

            if (active)
            {
                follower.SetParentNull();
                follower.gameObject.SetActive(true);
                follower.SetNetworkController(camera);
            }
            else
            {
                follower.RemoveNetworkController(camera);
                follower.gameObject.SetActive(false);
            }
        }

        private static IEnumerator ReleaseCameras()
        {
            while (Driven)
            {
                foreach (LckSocialCamera camera in drivenCameras)
                    if (camera != null && camera.visible && camera.TryGetComponent(out ClampPosition _))
                        drivenUntil = Time.time + 0.25f;

                yield return null;
            }

            // The game only puts its flags back while the real tablet is out
            LckSocialCameraManager manager = ManagerRegistry.LckSocialCameraManager;
            bool restored = manager != null && manager.isActiveAndEnabled;

            foreach (LckSocialCamera camera in drivenCameras)
            {
                ShowModel(camera, false);
                if (camera != null && !restored)
                    camera.visible = camera.recording = false;
            }

            drivenCameras.Clear();
            releaseCoroutine = null;
        }

        public static void Drive(LckSocialCamera camera, bool active)
        {
            ShowModel(camera, active);

            drivenUntil = Time.time + 0.25f;
            drivenCameras.Add(camera);
            releaseCoroutine ??= iiMenu.Libraries.Core.Coroutines.instance.StartCoroutine(ReleaseCameras());

            camera.visible = active;
            camera.recording = active;
            camera.IsOnNeck = false;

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

        private static void PlaceTablet(LckSocialCamera camera, VRRig rig)
        {
            Transform head = rig.headMesh.transform;
            Vector3 eyes = head.TransformPoint(0f, 0.14f, 0.16f) + rig.LatestVelocity() * 0.5f;

            camera.transform.rotation = head.rotation;
            camera.transform.position = eyes - head.up * (0.036f * References.LocalRig.scaleFactor);
        }

        public static void TabletBlindGun()
        {
            GunLibrary.Target(rig =>
            {
                LckSocialCamera camera = GetSocialCamera(true);
                if (camera == null) return;
                Drive(camera, true);

                PlaceTablet(camera, rig);
            }, new GunSettings { locks = true });
        }

        public static void TabletBlindAll()
        {
            LckSocialCamera camera = GetSocialCamera(true);
            if (camera == null)
            {
                ViewSerialization.OverrideSerialization = null;
                return;
            }
            Drive(camera, true);

            ViewSerialization.OverrideSerialization = () =>
            {
                if (camera == null)
                    return true;

                PhotonView view = camera.GetComponent<PhotonView>();
                GorillaNetworkTransform networkTransform = camera.GetComponent<GorillaNetworkTransform>();
                MassSerialize(true, new[] { view });

                camera.transform.GetPositionAndRotation(out Vector3 archivePos, out Quaternion archiveRot);

                foreach (NetPlayer player in ManagerRegistry.NetworkSystem.PlayerListOthers)
                {
                    VRRig rig = GetVRRigFromPlayer(player);
                    if (rig == null)
                        continue;

                    PlaceTablet(camera, rig);

                    // The receiver adds the distance since the last send as speed, which here is the distance between two players
                    networkTransform.m_StoredPosition = camera.transform.position;
                    SendSerialize(view, new RaiseEventOptions { TargetActors = new[] { player.ActorNumber } });
                }

                Security.RPCProtection();

                camera.transform.SetPositionAndRotation(archivePos, archiveRot);
                networkTransform.m_StoredPosition = archivePos;
                return false;
            };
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
            foreach (LckSocialCamera camera in drivenCameras)
                if (camera != null)
                    Object.Destroy(camera.GetComponent<ClampPosition>());
        }

        public static void PhysicalCamera()
        {
            LckSocialCamera camera = GetSocialCamera(false);
            if (camera == null) return;

            if (!Driven || !camera.visible)
            {
                camera.transform.position = References.RightHand.position;
                camera.transform.rotation = References.RightHand.rotation;
            }

            Drive(camera, true);

            if (!grabbingCamera)
            {
                bool canGrabLeft = Vector3.Distance(References.LeftHand.position, camera.transform.position) < 0.3f && leftGrab;
                bool canGrabRight = Vector3.Distance(References.RightHand.position, camera.transform.position) < 0.3f && rightGrab;

                if (canGrabLeft || canGrabRight)
                {
                    grabbingCamera = true;
                    grabbingHand = canGrabLeft;
                    Object.Destroy(camera.GetComponent<ClampPosition>());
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
            LckSocialCamera camera = GetSocialCamera(true);
            if (camera == null) return;
            Drive(camera, true);

            camera.transform.position = References.HeadCollider.transform.position + new Vector3(MathF.Cos(60f + (float)Time.frameCount / 30), 1, MathF.Sin(60f + (float)Time.frameCount / 30));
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
            LckSocialCamera camera = GetSocialCamera(false);
            if (camera == null) return;
            Drive(camera, true);

            References.LocalRig.enabled = false;
            References.LocalRig.transform.position = References.BodyCollider.transform.position - Vector3.up * 99999f;

            camera.transform.position = References.BodyCollider.transform.position;
            camera.transform.rotation = References.HeadCollider.transform.rotation;
        }

        public static void BecomeTablet()
        {
            LckSocialCamera camera = GetSocialCamera(true);
            if (camera == null) return;
            Drive(camera, true);

            References.LocalRig.enabled = false;
            References.LocalRig.transform.position = References.BodyCollider.transform.position - Vector3.up * 99999f;

            camera.transform.position = References.BodyCollider.transform.position;
            camera.transform.rotation = References.HeadCollider.transform.rotation;
        }

        private static VRRig watchedRig;
        private static GameObject viewCanvas;
        private static TextMeshProUGUI viewName;
        private static Camera viewCamera;
        private static RenderTexture viewTexture;
        private static float viewDelay;

        // This one follows the camera that films, even while only the tablet is visible
        private static LckSocialCamera FilmingCamera(VRRig rig)
        {
            RigContainer container = rig == null || rig.IsLocal() ? null : rig.rigContainer;
            if (container == null || container.LckCococamFollower == null || container.LCKTabletFollower == null)
                return null;

            LckSocialCamera camera = container.LckCococamFollower.m_networkController;
            LckSocialCamera tablet = container.LCKTabletFollower.m_networkController;
            return camera != null && (camera.visible || tablet != null && tablet.visible) ? camera : null;
        }

        public static void SpectateTablet()
        {
            if (FilmingCamera(watchedRig) == null)
            {
                watchedRig = null;
                foreach (VRRig rig in ActiveRigs)
                {
                    if (FilmingCamera(rig) == null)
                        continue;

                    watchedRig = rig;
                    break;
                }
            }

            ShowView();
        }

        public static void SpectateTabletGun()
        {
            GunLibrary.Target(rig =>
            {
                if (FilmingCamera(rig) == null)
                    CameraError("This player doesn't have their camera out.");

                watchedRig = rig;
                ShowView();
            }, new GunSettings
            {
                locks = true,
                onRelease = () =>
                {
                    if (!Manager.GetIndex("Spectate Tablet").enabled)
                        DisableSpectateTablet();
                }
            });
        }

        private static void ShowView()
        {
            LckSocialCamera camera = FilmingCamera(watchedRig);
            if (camera == null)
            {
                if (viewCanvas != null)
                    viewCanvas.SetActive(false);
                return;
            }

            if (viewCanvas == null)
                BuildView();
            viewCanvas.SetActive(true);

            if (XRSettings.isDeviceActive)
            {
                Transform view = References.MainCamera.transform;
                float scale = scaleWithPlayer ? References.Player.scale : 1f;
                viewCanvas.transform.SetPositionAndRotation(view.position + view.rotation * new Vector3(0.32f, 0.17f, 1f) * scale, view.rotation);
                viewCanvas.transform.localScale = Vector3.one * 0.0007f * scale;
                viewCanvas.layer = viewCanvas.transform.GetChild(0).gameObject.layer = Manager.GetIndex("Hidden on Camera").enabled ? 19 : 5;
                foreach (Transform part in viewCanvas.transform.GetChild(0))
                    part.gameObject.layer = viewCanvas.layer;
            }

            if (Time.unscaledTime < viewDelay)
                return;
            viewDelay = Time.unscaledTime + 1f / 20f;

            Visual.TabWrite(viewName, watchedRig.GetPlayer()?.NickName ?? "", false);

            // Starts past the player's own head or camera model
            viewCamera.nearClipPlane = (camera.visible ? 0.1f : 0.2f) * watchedRig.scaleFactor;
            viewCamera.transform.SetPositionAndRotation(camera.transform.position, camera.transform.rotation);
            viewCamera.Render();
        }

        private static void BuildView()
        {
            viewTexture = new RenderTexture(384, 216, 16);
            viewCamera = ToyPlayer.MakeCamera("iiMenu_TabletView", null, viewTexture);
            viewCamera.orthographic = false;
            viewCamera.ResetProjectionMatrix();
            viewCamera.ResetAspect();
            viewCamera.fieldOfView = 80f;
            viewCamera.cullingMask &= ~((1 << 5) | (1 << 19));

            viewCanvas = Important.DesktopCanvas("iiMenu_TabletViewCanvas");
            Material material = new Material(FindShader("UI/Default"));
            material.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always);
            OwnedAssets.Track(viewCanvas, material);

            Image frame = new GameObject("Frame").AddComponent<Image>();
            frame.transform.SetParent(viewCanvas.transform, false);
            frame.material = material;
            frame.color = backgroundColor.GetCurrentColor();
            frame.rectTransform.sizeDelta = new Vector2(396f, 258f);

            if (XRSettings.isDeviceActive)
            {
                viewCanvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
                viewCanvas.GetComponent<RectTransform>().sizeDelta = frame.rectTransform.sizeDelta;
            }
            else
            {
                frame.rectTransform.anchorMin = frame.rectTransform.anchorMax = frame.rectTransform.pivot = new Vector2(1f, 0f);
                frame.rectTransform.anchoredPosition = new Vector2(-20f, 20f);
            }

            RawImage picture = new GameObject("Picture").AddComponent<RawImage>();
            picture.transform.SetParent(frame.transform, false);
            picture.material = material;
            picture.texture = viewTexture;
            picture.rectTransform.sizeDelta = new Vector2(384f, 216f);
            picture.rectTransform.anchoredPosition = new Vector2(0f, 15f);
            frame.raycastTarget = picture.raycastTarget = false;

            viewName = Visual.TabText(frame.transform, 6f, 226f, 384f, 28f, 22f, TextAlignmentOptions.Center);
            viewName.raycastTarget = false;
        }

        public static void DisableSpectateTablet()
        {
            watchedRig = null;
            ToyPlayer.RemoveCamera(viewCamera);
            viewCamera = null;

            if (viewCanvas != null)
                Object.Destroy(viewCanvas);
            viewCanvas = null;

            if (viewTexture != null)
            {
                viewTexture.Release();
                Object.Destroy(viewTexture);
            }
            viewTexture = null;
        }
    }
}
