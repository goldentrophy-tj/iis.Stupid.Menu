/*
 * ii's Stupid Menu  Modules/Categories/Fun.cs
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

using iiMenu.Modules.Classes.Sound;
using iiMenu.Modules.Classes.Toys;
using ExitGames.Client.Photon;
using GorillaExtensions;
using GorillaGameModes;
using GorillaLocomotion.Gameplay;
using GorillaLocomotion.Swimming;
using GorillaNetworking;
using GorillaTagScripts;
using HarmonyLib;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Audio;
using iiMenu.Libraries.Controls;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Entities;
using iiMenu.Libraries.Holdables;
using iiMenu.Libraries.Interface;
using iiMenu.Libraries.Networking;
using iiMenu.Modules.Classes;
using iiMenu.Patches.Netcode;
using iiMenu.Patches.Rigs;
using iiMenu.Patches.Voice;
using Photon.Pun;
using Photon.Realtime;
using Photon.Voice;
using Photon.Voice.Unity;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Rendering;
using static iiMenu.Extensions.GameObj;
using static iiMenu.Extensions.Players;
using static iiMenu.Extensions.Random;
using static iiMenu.Frontend.Keyboard;
using static iiMenu.Frontend.Prompts;
using static iiMenu.Frontend.Settings;
using static iiMenu.Libraries.Audio.Transcription;
using static iiMenu.Libraries.Controls.Controllers;
using static iiMenu.Libraries.Core.Assets;
using static iiMenu.Libraries.Entities.Blocks;
using static iiMenu.Libraries.Entities.Cosmetics;
using static iiMenu.Libraries.Holdables.Bugs;
using static iiMenu.Libraries.Holdables.Hoverboards;
using static iiMenu.Libraries.Holdables.LckCamera;
using static iiMenu.Libraries.Networking.GameModes;
using static iiMenu.Libraries.Networking.LocalPlayer;
using static iiMenu.Libraries.Networking.Serialization;
using static iiMenu.Modules.Categories.Projectile;
using static iiMenu.Modules.Classes.GunLibrary;
using Audio = iiMenu.Modules.Categories.Sound.Audio;
using Hashtable = ExitGames.Client.Photon.Hashtable;
using Microphone = iiMenu.Modules.Categories.Sound.Microphone;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;
using Security = iiMenu.Core.Security;
using Soundboard = iiMenu.Modules.Categories.Sound.Soundboard;

namespace iiMenu.Modules.Categories
{
    public static partial class Fun
    {
        #region Types
        public class MicPitchShifter : VoiceComponent
        {
            public float PitchFactor = 1.5f;
            public PitchProcessor floatProcessor;

            public void PhotonVoiceCreated(PhotonVoiceCreatedParams p)
            {
                if (p.Voice is LocalVoiceAudioFloat floatVoice)
                {
                    floatProcessor = new PitchProcessor(PitchFactor);
                    floatVoice.AddPostProcessor(floatProcessor);
                }
            }

            public class PitchProcessor : IProcessor<float>
            {
                private readonly float pitch;
                private float[] output = Array.Empty<float>();

                public PitchProcessor(float pitchFactor) =>
                    pitch = Mathf.Clamp(pitchFactor, 0.5f, 2f);

                public float[] Process(float[] buf)
                {
                    int inputLength = buf.Length;
                    if (output.Length != inputLength)
                        output = new float[inputLength];
                    else
                        Array.Clear(output, 0, inputLength);

                    float sampleIndex = 0f;
                    for (int i = 0; i < inputLength; i++)
                    {
                        int indexFloor = Mathf.FloorToInt(sampleIndex);
                        int indexCeil = Mathf.Min(indexFloor + 1, inputLength - 1);
                        float t = sampleIndex - indexFloor;

                        float interpolated = Mathf.Lerp(buf[indexFloor], buf[indexCeil], t);
                        output[i] = interpolated;

                        sampleIndex += pitch;
                        if (sampleIndex >= inputLength - 1)
                            break;
                    }

                    Array.Copy(output, buf, inputLength);
                    return buf;
                }

                public void Dispose() { }
            }
        }

        #endregion

        #region Settings
        public static float lastBangTime;
        public static readonly float BPM = 159f;

        public static float soundboardVolumeIndex = 1;

        public static float soundboardSpeedIndex = 1;

        public static int headSpinIndex;
        public static readonly float[] HeadSpinSpeedAmounts = { 2f, 7.5f, 8f, 9f, 200f };
        public static readonly string[] HeadSpinSpeedNames = { "Very Slow", "Slow", "Normal", "Fast", "Very Fast" };

        public static float headSpinSpeed = 10f;

        public static float instantPartyDelay;

        public static float splashDel;

        private static bool lastlhboop;
        private static bool lastrhboop;

        private static bool autoclickstate;

        public static readonly List<object[]> keyLogs = new List<object[]>();

        private static GameObject FreeCamObject;
        private static Vector3 CameraVelocity;

        public static float elapsedTime = Time.time;

        private static bool wasTagged;

        public static int targetFOV = 90;

        private static float muteDelay;

        private static float pressButtonDelay;

        public static readonly Dictionary<string, string> modsToSpoof = new Dictionary<string, string>();

        private static float hitDelay;

        private static float moleMachineDelay;

        private static bool previousBraceletSpamState;
        private static float braceletSpamDelay;

        public static float isDirtyDelay;

        private static float lastTimeDingied;

        private static float delaybetweenscore;

        public static int targetQuestScore = 69;

        private static bool returnOrTeleport;
        public static float spamDelay;

        private static VirtualStumpAd virtualStumpAd;

        private static float purchaseDelay;

        public static float killDelay;

        public static Coroutine dropBoard;

        public static float hoverboardGunDelay;

        public static float gbgd;

        public static Color projHookColor = Color.white;

        public static float hoverboardSpamDelay;

        public static bool flashColor;
        public static float flashDelay;

        private static bool lastDrawing;

        public static LineRenderer paintbrawlTriggerLine;
        public static float triggerBotDelay;

        public static float getOwnershipDelay;

        public static float bugSpamDelay;
        public static bool bugSpamToggle;

        public static float cameraSpamDelay;
        public static bool cameraSpamType;

        private static int objectIndex;
        private static float everythingSpamDelay;

        public static readonly Dictionary<string, bool> lastInAirValues = new Dictionary<string, bool>();

        public static bool grabbingCamera;
        public static bool grabbingHand;

        public static float delayer = -1f;

        public static float floatPower = 0.35f;

        public static Vector3 position = Vector3.zero;

        public static bool isFiring;

        public static float hoverboardAuraDelay;

        public static bool lastWasNull;

        public static bool previousGripDown;
        public static bool previousTriggerDown;

        public static float nameCycleDelay;
        public static int nameCycleIndex;
        public static int cycleSpeedIndex = 2;
        public static float nameCycleDebounce = 1f;

        public static string[] names = { };

        public static string name;

        public static float colorChangerDelay;

        public static float colorChangeDebounce = 0.05f;
        public static int colorDelayIndex = 5;

        public static int colorChangeType;
        public static bool strobeColor;

        public static float stealIdentityDelay;

        private static float stealCosmeticsDelay;

        public static int accessoryType;
        public static int hat;

        public static bool lastHitL;
        public static bool lastHitR;
        public static bool lastHitLP;
        public static bool lastHitRP;
        public static bool lastHitRS;

        public static readonly Dictionary<string[], int[]> cachePacked = new Dictionary<string[], int[]>();

        public static List<string> ownedArchive;
        public static List<string> tryOnCosmetics;

        public static float delay;

        private static float delayonhold;

        public static int[] archiveCosmetics;

        public static int rememberdirectory;

        public static float lastTimeCosmeticsChecked;

        public static float lastTimePaidCosmeticsChecked;

        public static bool lasttagged;

        public static bool hasGivenCosmetics;

        private static float idgundelay;

        private static float allNarrationDelay;

        private static float creationDateDelay;

        public static bool tinnitusSelf;

        public static Dictionary<string, int> ObjectByName => Gadgets.GadgetByName;

        public static string textToRender;

        public static float lucyDelay;

        public static void LowercaseName() => ChangeName(PhotonNetwork.NickName.ToLower());

        public static int red = 10;
        public static int green = 5;
        public static int blue;

        public static string targetRank = "High";
        #endregion

        #region Methods

        public static void UpsideDownHead() =>
            References.LocalRig.head.trackingRotationOffset.z = 180f;

        public static void BrokenNeck() =>
            References.LocalRig.head.trackingRotationOffset.z = 90f;

        public static void BackwardsHead() =>
            References.LocalRig.head.trackingRotationOffset.y = 180f;

        public static void SidewaysHead() =>
            References.LocalRig.head.trackingRotationOffset.y = 90f;
        public static void HeadBang()
        {
            if (Time.time > lastBangTime)
            {
                References.LocalRig.head.trackingRotationOffset.x = 50f;
                lastBangTime = Time.time + 60f / BPM;
            }
            else
                References.LocalRig.head.trackingRotationOffset.x = Mathf.Lerp(References.LocalRig.head.trackingRotationOffset.x, 0f, 0.1f);
        }
        public static void ApplySoundboardVolume(int index)
        {
            soundboardVolumeIndex = index * 0.05f;
            Voices.Get().ClipVolume = soundboardVolumeIndex;
        }
        public static void ApplySoundboardSpeed(int index)
        {
            soundboardSpeedIndex = index * 0.05f;
            Voices.Get().ClipSpeed = soundboardSpeedIndex;
        }
        public static void ApplyHeadSpinSpeed(int index)
        {
            headSpinIndex = index;
            headSpinSpeed = HeadSpinSpeedAmounts[index];
        }

        public static void FlipHands()
        {
            Vector3 lh = References.LeftHand.position;
            Vector3 rh = References.RightHand.position;
            Quaternion lhr = References.LeftHand.rotation;
            Quaternion rhr = References.RightHand.rotation;

            References.Player.GetControllerTransform(false).transform.position = lh;
            References.Player.GetControllerTransform(true).transform.position = rh;

            References.Player.GetControllerTransform(false).transform.rotation = lhr;
            References.Player.GetControllerTransform(true).transform.rotation = rhr;
        }

        public static void FixHandTaps()
        {
            HandEffects.enabled = false;
            HandEffects.tapsEnabled = true;
            HandEffects.doOverride = false;
            HandEffects.overrideVolume = 0.1f;
            HandEffects.tapMultiplier = 1;
            References.Tagger.handTapVolume = 0.1f;
        }

        public static void LoudHandTaps()
        {
            HandEffects.enabled = true;
            HandEffects.tapsEnabled = true;
            HandEffects.doOverride = true;
            HandEffects.overrideVolume = 99999f;
            HandEffects.tapMultiplier = 10;
            References.Tagger.handTapVolume = 99999f;
        }

        public static void SilentHandTaps()
        {
            HandEffects.enabled = true;
            HandEffects.tapsEnabled = false;
            HandEffects.doOverride = false;
            HandEffects.overrideVolume = 0f;
            HandEffects.tapMultiplier = 0;
            References.Tagger.handTapVolume = 0;
        }

        public static void SilentHandTapsOnTag()
        {
            if (References.LocalRig.IsTagged())
                SilentHandTaps();
            else
                FixHandTaps();
        }
        public static IEnumerator EnableRig()
        {
            yield return new WaitForSeconds(0.3f);
            References.LocalRig.enabled = true;
        }

        public static void WaterSplash(Vector3 splashPosition, Quaternion splashRotation, float splashScale = 4, float boundingRadius = 100f, bool bigSplash = true, bool enteringWater = false, object general = null, bool bypassDelay = false)
        {
            if (CanCallWaterSplashNow() || bypassDelay)
            {
                try
                {
                    general ??= RpcTarget.All;

                    splashScale = Mathf.Clamp(splashScale, 1E-05f, 1f);
                    boundingRadius = Mathf.Clamp(boundingRadius, 0.0001f, 0.5f);

                    if ((References.BodyCollider.transform.position - splashPosition).sqrMagnitude >= 8.5f)
                    {
                        References.LocalRig.transform.position = splashPosition;
                        SendSerialize(References.LocalRig.GetPhotonView());
                    }

                    object[] parameters = {
                        splashPosition,
                        splashRotation,
                        splashScale,
                        boundingRadius,
                        bigSplash,
                        enteringWater
                    };

                    switch (general)
                    {
                        case NetPlayer player:
                            References.MyRigView?.SendRPC(WaterVolume.WaterSplashRPC, NetPlayerToPlayer(player), parameters);
                            break;
                        case RpcTarget target:
                            {
                                if (target == RpcTarget.All)
                                {
                                    ManagerRegistry.ObjectPools.Instantiate(References.Player.waterParams.rippleEffect, splashPosition, splashRotation, References.Player.waterParams.rippleEffectScale * boundingRadius * 2f);
                                    ManagerRegistry.ObjectPools.Instantiate(References.Player.waterParams.splashEffect, splashPosition, splashRotation, splashScale).GetComponent<WaterSplashEffect>().PlayEffect(bigSplash, enteringWater, splashScale);

                                    target = RpcTarget.Others;
                                }

                                References.MyRigView?.SendRPC(WaterVolume.WaterSplashRPC, target, parameters);
                                break;
                            }
                        case int[] targets:
                            {
                                if (targets.Contains(Networking.LocalPlayer.ActorNumber))
                                    ManagerRegistry.ObjectPools.Instantiate(References.Player.waterParams.rippleEffect, splashPosition, splashRotation, References.Player.waterParams.rippleEffectScale * boundingRadius * 2f);

                                References.LocalRig.GetPhotonView().RPC(WaterVolume.WaterSplashRPC, new RaiseEventOptions { TargetActors = targets }, parameters);
                                break;
                            }
                    }

                    Security.RPCProtection();
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
            }
        }
        private static float sparkleDelay;
        private static bool sparkleOn;

        public static void SparkleHands()
        {
            if (Time.time > sparkleDelay)
            {
                sparkleDelay = Time.time + 0.1f;
                sparkleOn = !sparkleOn;
            }

            SetSparkle(true, leftGrab && sparkleOn);
            SetSparkle(false, rightGrab && sparkleOn);
        }

        public static void DisableSparkleHands()
        {
            SetSparkle(true, false);
            SetSparkle(false, false);
        }

        private static void SetSparkle(bool left, bool active) =>
            HoldProjectile("Holiday Treats_ Candy Cane", left, active);

        private static SnowballThrowable HoldProjectile(string name, bool left, bool active)
        {
            ThrowableProjectiles.ProjectileEntry entry = ThrowableProjectiles.FindProjectile(name);
            if (entry == null)
                return null;

            entry.Resolve();
            SnowballThrowable projectile = left ? entry.ThrowableLeft : entry.ThrowableRight;
            EquipmentInteractor hands = EquipmentInteractor.instance;
            if (projectile == null || hands == null)
                return null;

            if (projectile.gameObject.activeSelf == active)
                return projectile;

            if (active && (left ? hands.leftHandHeldEquipment : hands.rightHandHeldEquipment) != null)
                return null;

            projectile.SetSnowballActiveLocal(active);

            // Left in the hand, the game would throw it when grip is let go
            if (left)
                hands.leftHandHeldEquipment = null;
            else
                hands.rightHandHeldEquipment = null;

            return projectile;
        }

        public static void WaterSplashHands()
        {
            if (Time.time > splashDel && (rightGrab || leftGrab))
            {
                WaterSplash(rightGrab ? References.RightHand.position : References.LeftHand.position, rightGrab ? References.RightHand.rotation : References.LeftHand.rotation);
                splashDel = Time.time + 0.1f;
            }
        }

        public static void GiveWaterSplashHandsGun()
        {
            GunLibrary.Target(lockTarget =>
            {
                if (lockTarget.rightMiddle.calcT > 0.5f || lockTarget.leftMiddle.calcT > 0.5f)
                {
                    if (Time.time > splashDel)
                    {
                        Vector3 splashPosition = lockTarget.rightMiddle.calcT > 0.5f ? lockTarget.rightHandTransform.position : lockTarget.leftHandTransform.position;
                        Quaternion splashRotation = lockTarget.rightMiddle.calcT > 0.5f ? lockTarget.rightHandTransform.rotation : lockTarget.leftHandTransform.rotation;

                        WaterSplash(splashPosition, splashRotation);
                        splashDel = Time.time + 0.1f;
                    }
                }
            }, new GunLibrary.GunSettings { locks = true });
        }

        public static bool CanCallWaterSplashNow()
        {
            float time = Time.time;
            int num = -1;
            float num2 = time + 10f;

            for (int i = 0; i < WaterVolume.splashRPCSendTimes.Length; i++)
            {
                if (WaterVolume.splashRPCSendTimes[i] < num2)
                {
                    num2 = WaterVolume.splashRPCSendTimes[i];
                    num = i;
                }
            }

            if (num != -1 && time - 0.5f > num2)
            {
                WaterVolume.splashRPCSendTimes[num] = time;
                return true;
            }
            return false;
        }

        public static void WaterSplashAura() =>
            WaterSplash(References.LocalRig.transform.position + RandomVector3(2f), RandomQuaternion());

        public static void OrbitWaterSplash() =>
            WaterSplash(References.HeadCollider.transform.position + new Vector3(MathF.Cos((float)Time.frameCount / 30), 1f, MathF.Sin((float)Time.frameCount / 30)), RandomQuaternion());

        private static float dummyDelay;

        public static void SpawnTestDummyGun() =>
            GunLibrary.Aim(gunData =>
            {
                if (!GunLibrary.GetGunInput(true) || Time.time < dummyDelay || gunData.Ray.collider == null)
                    return;

                dummyDelay = Time.time + 0.5f;
                Vector3 position = gunData.Ray.point;
                Vector3 facing = Vector3.ProjectOnPlane(ToyPlayer.Head - position, Vector3.up);
                TestDummy.Spawn(position + Vector3.up * 0.02f, facing == Vector3.zero ? Quaternion.identity : Quaternion.LookRotation(facing));
            });

        public static void RemoveTestDummyGun() =>
            GunLibrary.Target(gunTarget => TestDummy.Of(gunTarget)?.Remove());

        public static void WaterSplashGun()
        {
            GunLibrary.Point(NewPointer =>
            {
                WaterSplash(NewPointer.transform.position, RandomQuaternion());
            });
        }

        private static BalloonHoldable lineBalloon;
        private static float lineBalloonRange;
        private static float lineBalloonLength;
        private static float lineBalloonStrength;

        public static void RenderLineGun()
        {
            GunLibrary.Aim(gunData =>
            {
                if (GunLibrary.GetGunInput(true))
                    RenderBalloonLine(gunData.NewPointer.transform.position);
                else
                    StopRenderLine();
            }, new GunLibrary.GunSettings { onIdle = StopRenderLine });
        }

        private static void RenderBalloonLine(Vector3 end)
        {
            if (lineBalloon == null || !lineBalloon.gameObject.activeInHierarchy)
            {
                lineBalloon = Movement.GetTargetBalloon();
                if (lineBalloon == null)
                    return;

                BalloonDynamics original = lineBalloon.GetComponent<BalloonDynamics>();
                lineBalloonRange = lineBalloon.maxDistanceFromOwner;
                lineBalloonLength = original.stringLength;
                lineBalloonStrength = original.stringStrength;
            }

            BalloonDynamics dynamics = lineBalloon.GetComponent<BalloonDynamics>();
            Vector3 hand = GunLibrary.SwapGunHand ? References.LeftHand.position : References.RightHand.position;

            lineBalloon.balloonState = BalloonHoldable.BalloonStates.Normal;
            lineBalloon.maxDistanceFromOwner = float.MaxValue;
            lineBalloon.currentState = GunLibrary.SwapGunHand ? TransferrableObject.PositionState.InLeftHand : TransferrableObject.PositionState.InRightHand;

            lineBalloon.rigidbodyInstance.isKinematic = true;
            dynamics.stringLength = 512f;
            dynamics.stringStrength = 512f;
            dynamics.enableDynamics = false;

            lineBalloon.transform.up = end - hand;
            lineBalloon.transform.position += end - dynamics.knot.transform.position;
        }

        public static void StopRenderLine()
        {
            if (lineBalloon == null)
                return;

            BalloonDynamics dynamics = lineBalloon.GetComponent<BalloonDynamics>();

            lineBalloon.transform.position = GunLibrary.SwapGunHand ? References.LeftHand.position : References.RightHand.position;
            lineBalloon.transform.rotation = Quaternion.identity;
            lineBalloon.maxDistanceFromOwner = lineBalloonRange;
            lineBalloon.rigidbodyInstance.isKinematic = false;
            dynamics.stringLength = lineBalloonLength;
            dynamics.stringStrength = lineBalloonStrength;
            dynamics.enableDynamics = true;
            lineBalloon.currentState = TransferrableObject.PositionState.Dropped;
            lineBalloon = null;
        }

        private static bool projectileLineActive;
        private static bool projectileLineAtEnd;
        private static float projectileLineDelay;

        public static void RenderProjectileLineGun()
        {
            GunLibrary.Aim(gunData =>
            {
                if (GunLibrary.GetGunInput(true))
                    RenderProjectileLine(gunData.NewPointer.transform.position);
                else
                    StopProjectileLine();
            }, new GunLibrary.GunSettings { onIdle = StopProjectileLine, layerMask = References.Player.locomotionEnabledLayers });
        }

        private static void RenderProjectileLine(Vector3 end)
        {
            bool left = GunLibrary.SwapGunHand;
            if (!HoldFirework(left, 0.05f))
                return;

            projectileLineAtEnd = !projectileLineAtEnd;

            VRRig rig = References.LocalRig;
            if (projectileLineAtEnd)
                MoveFirework(left, end);
            else
            {
                rig.enabled = true;
                rig.PostTick();
                rig.enabled = false;
                SendFirework();
            }
        }

        // True when it is time for the next jump
        private static bool HoldFirework(bool left, float delay)
        {
            SnowballThrowable firework = HoldProjectile("Fireworks", left, true);
            if (firework == null)
                return false;

            // The fuse would run out and launch it
            firework.destroyTimer = 0f;
            projectileLineActive = true;

            if (Time.time < projectileLineDelay)
                return false;

            projectileLineDelay = Time.time + delay;
            return true;
        }

        private static void MoveFirework(bool left, Vector3 position)
        {
            VRRig rig = References.LocalRig;
            rig.enabled = false;
            rig.transform.position = position;
            (left ? rig.leftHand : rig.rightHand).rigTarget.position = position;
            SendFirework();
        }

        private static void SendFirework()
        {
            References.LocalRig.justTeleportedSendsRemaining = 3;
            SendSerialize(References.LocalRig.GetPhotonView());
        }

        public static void StopProjectileLine()
        {
            if (!projectileLineActive)
                return;

            projectileLineActive = false;
            projectileLineAtEnd = false;

            HoldProjectile("Fireworks", true, false);
            HoldProjectile("Fireworks", false, false);
            References.LocalRig.enabled = true;
        }

        public static void WaterSplashAll()
        {
            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (CanCallWaterSplashNow())
                {
                    References.LocalRig.transform.position = rig.transform.position;
                    SendSerialize(References.LocalRig.GetPhotonView(), new RaiseEventOptions { TargetActors = new[] { rig.Creator.ActorNumber } });
                    WaterSplash(rig.head.rigTarget.position, RandomQuaternion(), bypassDelay: true);
                }
            }
        }

        public static void WaterSplashOnTouch()
        {
            foreach (VRRig rig in Players.ActiveRigs)
                if (!rig.IsLocal() && rig.IsBeingTouched())
                    WaterSplash(rig.head.rigTarget.position, RandomQuaternion());
        }

        private static WaterVolume lavaWaterVolume;
        private static float lavaLookupDelay;
        private static WaterVolume LavaWaterVolume
        {
            get
            {
                if (lavaWaterVolume == null && Time.time >= lavaLookupDelay)
                {
                    lavaLookupDelay = Time.time + 1f;
                    lavaWaterVolume = GetObject("Environment Objects/LocalObjects_Prefab/Forest/ILavaYou_PrefabV/Lava/ForestLavaWaterVolume")?.GetComponent<WaterVolume>();
                }

                return lavaWaterVolume;
            }
        }

        private static void EnterLavaVolume()
        {
            if (LavaWaterVolume != null)
                References.Player.OnEnterWaterVolume(References.Player.bodyCollider, LavaWaterVolume);
        }

        public static void LavaSplashHands()
        {
            if (Time.time > splashDel && (rightGrab || leftGrab))
            {
                EnterLavaVolume();
                WaterSplash(rightGrab ? References.RightHand.position : References.LeftHand.position, rightGrab ? References.RightHand.rotation : References.LeftHand.rotation);
                splashDel = Time.time + 0.1f;
            }
        }

        public static void LavaSplashAura()
        {
            EnterLavaVolume();
            WaterSplash(References.LocalRig.transform.position + RandomVector3(2f), RandomQuaternion());
        }

        public static void LavaSplashGun()
        {
            GunLibrary.Point(NewPointer =>
            {
                EnterLavaVolume();
                WaterSplash(NewPointer.transform.position, RandomQuaternion());
            });
        }

        public static void WaterSplashWalk()
        {
            if (References.Player.IsHandTouching(true))
            {
                RaycastHit ray = References.Player.lastHitInfoHand;
                WaterSplash(References.LeftHand.position, Quaternion.Euler(ray.normal));
            }
            else if (References.Player.IsHandTouching(false))
            {
                RaycastHit ray = References.Player.lastHitInfoHand;
                WaterSplash(References.RightHand.position, Quaternion.Euler(ray.normal));
            }
        }
        public static void Boop(int sound = 84)
        {
            bool isBoopLeft = false;
            bool isBoopRight = false;
            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                if (!vrrig.isLocal)
                {
                    float D1 = Vector3.Distance(References.LeftHand.position, vrrig.headMesh.transform.position);
                    float D2 = Vector3.Distance(References.RightHand.position, vrrig.headMesh.transform.position);

                    float threshold = 0.275f;

                    if (!isBoopLeft)
                        isBoopLeft = D1 < threshold;

                    if (!isBoopRight)
                        isBoopRight = D2 < threshold;
                }
            }
            if (isBoopLeft && !lastlhboop)
            {
                if (Networking.InRoom)
                {
                    References.MyRigView?.SendRPC("RPC_PlayHandTap", RpcTarget.All, sound, true, 0.1f);
                    Security.RPCProtection();
                }
                else
                    References.LocalRig.PlayHandTapLocal(sound, true, 999999f);
            }
            if (isBoopRight && !lastrhboop)
            {
                if (Networking.InRoom)
                {
                    References.MyRigView?.SendRPC("RPC_PlayHandTap", RpcTarget.All, sound, false, 0.1f);
                    Security.RPCProtection();
                }
                else
                    References.LocalRig.PlayHandTapLocal(sound, false, 999999f);
            }
            lastlhboop = isBoopLeft;
            lastrhboop = isBoopRight;
        }

        private static float handTapGunDelay;

        public static void HandTapGun()
        {
            if (!Networking.InRoom)
            {
                References.LocalRig.enabled = true;
                return;
            }

            GunLibrary.Aim(GunData =>
            {
                if (!GetGunInput(true))
                {
                    References.LocalRig.enabled = true;
                    return;
                }

                References.LocalRig.enabled = false;
                References.LocalRig.transform.position = GunData.NewPointer.transform.position + GunData.Ray.normal * 0.3f;

                if (Time.time < handTapGunDelay)
                    return;

                handTapGunDelay = Time.time + Audio.SoundSpamDelay;

                References.LocalRig.justTeleportedSendsRemaining = 3;
                SendSerialize(References.LocalRig.GetPhotonView());
                References.MyRigView?.SendRPC("RPC_PlayHandTap", RpcTarget.All, 8, false, 0.1f);
                Security.RPCProtection();
            }, new GunLibrary.GunSettings { onIdle = () => References.LocalRig.enabled = true });
        }
        public static void AutoClicker()
        {
            autoclickstate = !autoclickstate;
            if (leftTrigger > 0.5f)
            {
                References.InputPoller.leftControllerIndexFloat = autoclickstate ? 1f : 0f;

                References.LocalRig.leftHand.calcT = autoclickstate ? 1f : 0f;
                References.LocalRig.leftHand.MapMyFinger(1f);
            }
            if (rightTrigger > 0.5f)
            {
                References.InputPoller.rightControllerIndexFloat = autoclickstate ? 1f : 0f;

                References.LocalRig.rightHand.calcT = autoclickstate ? 1f : 0f;
                References.LocalRig.rightHand.MapMyFinger(1f);
            }
        }

        private static List<Transform> Keys;
        private const string KeyboardPath = "Environment Objects/LocalObjects_Prefab/TreeRoom/TreeRoomInteractables/GorillaComputerObject/ComputerUI/NewKeyboard/MainKeys";
        public static void EventReceived_KeyboardTracker(EventData data)
        {
            try
            {
                if (data.Code == Photon.Pun.PunEvent.RPC)
                {
                    string rpcName = PhotonNetwork.PhotonServerSettings.RpcList[int.Parse(((Hashtable)data.CustomData)[5].ToString())];
                    object[] args = (object[])((Hashtable)data.CustomData)[4];
                    if (rpcName == "RPC_PlayHandTap" && (int)args[0] == 66)
                    {
                        VRRig target = GetVRRigFromPlayer(ManagerRegistry.NetworkingClient.CurrentRoom.GetPlayer(data.Sender));

                        Transform keyboardTransform = GetObject(KeyboardPath).transform;
                        if (Vector3.Distance(target.transform.position, keyboardTransform.position) < 3f)
                        {
                            string handPath = (bool)args[1]
                                ? "rig/hand.L/palm.01.L/f_index.01.L/f_index.02.L/f_index.03.L/f_index.03.L_end"
                                : "rig/hand.R/palm.01.R/f_index.01.R/f_index.02.R/f_index.03.R/f_index.03.R_end";

                            Vector3 position = target.gameObject.transform.Find(handPath).position;

                            if (Keys == null)
                            {
                                var keyboardNames = new[]
                                {
                                    $"AlphaNumericKeys/NumKeys",
                                    $"AlphaNumericKeys/FuncKeys",
                                    $"AlphaNumericKeys/AlphaKeys/TopRow",
                                    $"AlphaNumericKeys/AlphaKeys/MiddleRow",
                                    $"AlphaNumericKeys/AlphaKeys/BottomRow",
                                    $"Arrows",
                                    $"OptionKeys",
                                    $"Special"
                                };

                                Keys = new List<Transform>();
                                foreach (string name in keyboardNames)
                                {
                                    var path = keyboardTransform.Find(name);
                                    if (path != null)
                                        Keys.AddRange(path.ChildrenTransforms());
                                }
                            }

                            float minimalDist = float.MaxValue;
                            string closestKey = "[Null]";

                            foreach (Transform child in Keys)
                            {
                                float dist = Vector3.Distance(child.position, position);
                                if (dist < minimalDist)
                                {
                                    minimalDist = dist;
                                    closestKey = Strings.ToTitleCase(child.name);
                                }
                            }

                            if (closestKey.Length > 1)
                                closestKey = "[" + closestKey + "]";

                            bool isKeyLogged = false;
                            for (int i = 0; i < keyLogs.Count; i++)
                            {
                                object[] keyLog = keyLogs[i];
                                if ((VRRig)keyLog[0] == target)
                                {
                                    isKeyLogged = true;

                                    string currentText = (string)keyLog[1];

                                    keyLogs[i][1] = closestKey.Contains("Delete") ? currentText.Length == 0 ? currentText : currentText[..^1] : currentText.Length >= 64 ? currentText : currentText + closestKey;
                                    keyLogs[i][2] = Time.time + 5f;
                                    break;
                                }
                            }

                            if (!isKeyLogged)
                            {
                                if (!closestKey.Contains("Delete"))
                                    keyLogs.Add(new object[] { target, closestKey, Time.time + 5f });
                            }
                        }
                    }
                }
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }

        public static void EnableKeyboardTracker() =>
            ManagerRegistry.NetworkingClient.EventReceived += EventReceived_KeyboardTracker;

        public static void KeyboardTracker()
        {
            if (keyLogs.Count > 0)
            {
                foreach (var keylog in keyLogs.Where(keylog => Time.time > (float)keylog[2]).ToList())
                {
                    Notifications.SendFormat("purple", "KEYLOGS", "" + (string)keylog[1], 5000);
                    keyLogs.Remove(keylog);
                }
            }
        }

        public static void DisableKeyboardTracker() =>
            ManagerRegistry.NetworkingClient.EventReceived -= EventReceived_KeyboardTracker;

        public static void PreloadTagSounds()
        {
            string[] sounds = {
                "firstblood",
                "doublekill",
                "triplekill",
                "killingspree",
                "wickedsick",
                "monsterkill",
                "rampage"
            };

            foreach (string sound in sounds)
                LoadServerSound($"Audio/Mods/Fun/TagSounds/{sound}.ogg");
        }
        public static void Freecam()
        {
            if (FreeCamObject == null)
            {
                FreeCamObject = new GameObject("iiMenu_CameraObj");
                FreeCamObject.transform.position = References.HeadCollider.transform.position;
            }

            Camera FreeCamera = FreeCamObject.GetOrAddComponent<Camera>();
            FreeCamera.nearClipPlane = 0.01f;
            FreeCamera.cameraType = CameraType.Game;

            Vector3 inputDirection = new Vector3(leftJoystick.x, rightJoystick.y, leftJoystick.y);

            Vector3 playerForward = References.Player.bodyCollider.transform.forward.X_Z();
            Vector3 playerRight = References.Player.bodyCollider.transform.right.X_Z();

            Vector3 velocity = inputDirection.x * playerRight + inputDirection.y * Vector3.up + inputDirection.z * playerForward;
            velocity *= Movement.FlySpeed;

            CameraVelocity = Vector3.Lerp(CameraVelocity, velocity, 0.12875f);
            FreeCamObject.transform.position += CameraVelocity * Time.unscaledDeltaTime;
            FreeCamObject.transform.rotation = References.HeadCollider.transform.rotation;
        }

        public static void ThirdPersonCamera()
        {
            if (FreeCamObject == null)
            {
                FreeCamObject = new GameObject("iiMenu_CameraObj");
                FreeCamObject.transform.position = References.HeadCollider.transform.position;
            }

            Camera FreeCamera = FreeCamObject.GetOrAddComponent<Camera>();
            FreeCamera.nearClipPlane = 0.01f;
            FreeCamera.cameraType = CameraType.Game;

            FreeCamObject.transform.position = References.BodyCollider.transform.TransformPoint(new Vector3(0f, 0.5f, -1.5f));
            FreeCamObject.transform.rotation = References.HeadCollider.transform.rotation;
        }

        public static void FlipCamera()
        {
            if (FreeCamObject == null)
            {
                FreeCamObject = new GameObject("iiMenu_CameraObj");
                FreeCamObject.transform.position = References.HeadCollider.transform.position;
            }

            Camera FreeCamera = FreeCamObject.GetOrAddComponent<Camera>();
            FreeCamera.nearClipPlane = 0.01f;
            FreeCamera.cameraType = CameraType.Game;

            FreeCamObject.transform.position = References.HeadCollider.transform.position;
            FreeCamObject.transform.rotation = References.HeadCollider.transform.rotation * Quaternion.Euler(0f, 180f, 0f);
        }

        public static void Nausea()
        {
            if (FreeCamObject == null)
            {
                FreeCamObject = new GameObject("iiMenu_CameraObj");
                FreeCamObject.transform.position = References.HeadCollider.transform.position;
            }

            float intensity = 15f;

            Camera FreeCamera = FreeCamObject.GetOrAddComponent<Camera>();
            FreeCamera.nearClipPlane = 0.01f;
            FreeCamera.cameraType = CameraType.Game;

            FreeCamObject.transform.position = References.HeadCollider.transform.position;
            FreeCamObject.transform.rotation = References.HeadCollider.transform.rotation * Quaternion.Euler(Mathf.Sin(Time.time) * intensity, Mathf.Cos(Time.time * 0.7f) * intensity, Mathf.Sin(Time.time * 1.3f) * intensity);
        }

        public static void HueShift(Color color) =>
            ManagerRegistry.ZoneShaderSettings.SetGroundFogValue(color, 0f, float.MaxValue, 0f);
        public static void PreloadJumpscareData()
        {
            LoadServerTexture("Images/Mods/Fun/jumpscare.png");
            LoadServerSound("Audio/Mods/Fun/jumpscare.ogg");
        }

        public static void JumpscareOnTag()
        {
            bool isTagged = References.LocalRig.IsTagged();

            if (isTagged && !wasTagged && Random.Range(0, 2000) == 1)
                Jumpscare();

            wasTagged = isTagged;
        }

        public static void Jumpscare() =>
            Coroutines.instance.StartCoroutine(JumpscareCoroutine());

        public static IEnumerator JumpscareCoroutine()
        {
            LoadServerSound("Audio/Mods/Fun/jumpscare.ogg", clip => SharedSounds.Play(clip, 1f, SharedSounds.Jumpscare));

            HueShift(Color.black);
            GameObject jumpscareObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
            jumpscareObject.transform.SetParent(References.HeadCollider.transform, false);
            jumpscareObject.transform.localPosition = Vector3.forward * 1f;
            jumpscareObject.transform.localScale = new Vector3(1f, 1f, 0.01f);
            jumpscareObject.transform.localRotation = Quaternion.Euler(0f, 0f, 180f);
            Object.Destroy(jumpscareObject.GetComponent<Collider>());

            Material jumpscareMaterial = new Material(GameObj.FindShader("Universal Render Pipeline/Unlit"));

            jumpscareMaterial.SetFloat("_Surface", 1);
            jumpscareMaterial.SetFloat("_Blend", 0);
            jumpscareMaterial.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            jumpscareMaterial.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            jumpscareMaterial.SetFloat("_ZWrite", 0);
            jumpscareMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            jumpscareMaterial.renderQueue = (int)RenderQueue.Transparent;

            jumpscareObject.GetComponent<Renderer>().material = jumpscareMaterial;
            OwnedAssets.Track(jumpscareObject, jumpscareMaterial);
            jumpscareObject.GetComponent<Renderer>().material.mainTexture = LoadServerTexture("Images/Mods/Fun/jumpscare.png");

            for (int i = 0; i < 10; i++)
            {
                jumpscareObject.GetComponent<Renderer>().material.color = Color.white * ((i + 1) % 2);
                yield return new WaitForSeconds(0.05f);
            }

            Object.Destroy(jumpscareObject);

            HueShift(Color.clear);
        }

        public static void SpectateGun()
        {
            if (GetGunInput(false))
            {
                if (gunLocked && lockTarget != null)
                {
                    if (FreeCamObject == null)
                    {
                        FreeCamObject = new GameObject("iiMenu_CameraObj");
                        FreeCamObject.transform.position = References.HeadCollider.transform.position;
                    }

                    Camera FreeCamera = FreeCamObject.GetOrAddComponent<Camera>();
                    FreeCamera.nearClipPlane = 0.01f;
                    FreeCamera.cameraType = CameraType.Game;

                    FreeCamObject.transform.position = lockTarget.headMesh.transform.transform.TransformPoint(new Vector3(0f, 0.25f, 0.25f));
                    FreeCamObject.transform.rotation = lockTarget.headMesh.transform.rotation;
                }
                else
                    GunLibrary.Target(lockTarget => { }, new GunLibrary.GunSettings { locks = true });
            }
            else
            {
                if (gunLocked)
                {
                    gunLocked = false;
                    DisableFreecam();
                }
            }
        }

        public static void DisableFreecam()
        {
            if (FreeCamObject != null)
            {
                Object.Destroy(FreeCamObject.GetComponent<Camera>());
                Object.Destroy(FreeCamObject);
                FreeCamObject = null;
            }
        }

        public static void ApplyTargetFOV(int level) =>
            targetFOV = 70 + (level * 10);

        public static void CameraFOV()
        {
            if (TPC != null)
                TPC.GetComponent<Camera>().fieldOfView = targetFOV;
        }

        public static void FixCameraFOV()
        {
            if (TPC != null)
                TPC.GetComponent<Camera>().fieldOfView = 60f;
        }

        private static Camera[] pcCameras = new Camera[8];

        public static bool IsPCCamera(Camera camera) =>
            camera.cameraType == CameraType.Game && camera.targetTexture == null && (camera == TPC || !camera.stereoEnabled);

        public static void Stretchres()
        {
            foreach (Camera camera in FindPCCameras())
                camera.aspect = 4f / 3f;
        }

        public static void DisableStretchres()
        {
            foreach (Camera camera in FindPCCameras())
                camera.ResetAspect();
        }

        private static IEnumerable<Camera> FindPCCameras()
        {
            if (pcCameras.Length < Camera.allCamerasCount)
                pcCameras = new Camera[Camera.allCamerasCount];

            int count = Camera.GetAllCameras(pcCameras);
            for (int i = 0; i < count; i++)
                if (IsPCCamera(pcCameras[i]))
                    yield return pcCameras[i];

            // The PC camera is turned off by some mods, and would keep the stretch when it comes back
            if (TPC != null && !TPC.isActiveAndEnabled)
                yield return TPC;
        }

        public static void PrioritizeVoice(VRRig target)
        {
            foreach (VRRig rig in Players.ActiveRigs)
                VoiceVolume.Set(rig, VoiceLayer.Focus, rig != target ? 0.1f : 1f);
        }

        public static void PrioritizeVoiceGun()
        {
            GunLibrary.Aim(GunData =>
            {
                RaycastHit Ray = GunData.Ray;

                PrioritizeVoice(lockTarget);

                if (GetGunInput(true))
                {
                    VRRig gunTarget = Ray.collider?.GetComponentInParent<VRRig>();
                    if (gunTarget && !gunTarget.IsLocal())
                    {
                        gunLocked = true;
                        lockTarget = gunTarget;
                    }
                }
            }, new GunLibrary.GunSettings { onIdle = () => { gunLocked = false; } });
        }

        public static void DeprioritizeVoiceGun()
        {
            GunLibrary.Aim(GunData =>
            {
                RaycastHit Ray = GunData.Ray;

                foreach (VRRig rig in Players.ActiveRigs)
                    VoiceVolume.Set(rig, VoiceLayer.Focus, rig != lockTarget ? 1f : 0.1f);

                if (GetGunInput(true))
                {
                    VRRig gunTarget = Ray.collider?.GetComponentInParent<VRRig>();
                    if (gunTarget && !gunTarget.IsLocal())
                    {
                        gunLocked = true;
                        lockTarget = gunTarget;
                    }
                }
            }, new GunLibrary.GunSettings { onIdle = () => { gunLocked = false; } });
        }

        public static float proximityChatRange = 15f;

        public static void ProximityChat()
        {
            const float clear = 2f;
            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (rig.IsLocal()) continue;
                float near = 1f - Mathf.InverseLerp(clear, proximityChatRange, rig.Distance(References.HeadCollider.transform.position));
                VoiceVolume.Set(rig, VoiceLayer.Proximity, near * near);
            }
        }

        public static void DisableProximityChat() => VoiceVolume.Clear(VoiceLayer.Proximity);

        private static readonly string[] eightBallAnswers =
        {
            "Yes.", "No.", "Definitely.", "Not a chance.", "Ask again later.", "Probably.", "Doubt it.", "The monkes say yes.", "The monkes say no.", "Don't count on it.", "Looks good.", "You already know."
        };

        public static void MagicEightBall() =>
            Notifications.SendFormat("purple", "8 BALL", eightBallAnswers[Random.Range(0, eightBallAnswers.Length)]);

        public static void RollDice() =>
            Notifications.SendFormat("purple", "DICE", $"You rolled a {Random.Range(1, 7)} and a {Random.Range(1, 7)}.");

        public static void FlipCoin() =>
            Notifications.SendFormat("purple", "COIN", Random.Range(0, 2) == 0 ? "Heads." : "Tails.");

        private static GameObject fidgetSpinner;
        private static float fidgetSpeed;

        public static void FidgetSpinner()
        {
            if (!rightGrab)
            {
                DisableFidgetSpinner();
                return;
            }

            if (fidgetSpinner == null)
            {
                fidgetSpinner = new GameObject("iiMenu_FidgetSpinner");
                fidgetSpinner.transform.SetParent(References.RightHand, false);
                fidgetSpinner.transform.localPosition = new Vector3(0f, 0.08f, 0f);

                for (int i = 0; i < 4; i++)
                {
                    GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    Object.Destroy(part.GetComponent<Collider>());
                    part.transform.SetParent(fidgetSpinner.transform, false);
                    part.transform.localPosition = i == 3 ? Vector3.zero : Quaternion.Euler(0f, i * 120f, 0f) * new Vector3(0f, 0f, 0.045f);
                    part.transform.localScale = new Vector3(0.05f, i == 3 ? 0.009f : 0.006f, 0.05f);
                    part.GetComponent<Renderer>().material.shader = GameObj.FindShader("GorillaTag/UberShader");
                    part.GetComponent<Renderer>().material.color = i == 3 ? Color.white : backgroundColor.GetColor(0);
                    OwnedAssets.TrackPrimitive(part);
                }
            }

            fidgetSpeed = rightTrigger > 0.5f
                ? Mathf.Min(fidgetSpeed + 2500f * Time.deltaTime, 2000f)
                : fidgetSpeed * Mathf.Exp(-0.25f * Time.deltaTime);
            fidgetSpinner.transform.Rotate(0f, fidgetSpeed * Time.deltaTime, 0f, Space.Self);
        }

        public static void DisableFidgetSpinner()
        {
            fidgetSpeed = 0f;
            if (fidgetSpinner != null)
                Object.Destroy(fidgetSpinner);
        }

        public static void ResetVoiceAll() => VoiceVolume.Clear(VoiceLayer.Focus);

        public static void MuteGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                foreach (var line in GetPlayerFromVRRig(gunTarget).GetScoreboardLines())
                {
                    muteDelay = Time.time + 0.5f;

                    line.muteButton.isOn = !line.muteButton.isOn;
                    line.PressButton(line.muteButton.isOn, GorillaPlayerLineButton.ButtonType.Mute);
                }
            }, new GunLibrary.GunSettings { when = () => Time.time > muteDelay });
        }

        private static float muteAllDelay;

        public static void MuteAll()
        {
            bool repeat = Time.time > muteAllDelay;
            if (repeat)
                muteAllDelay = Time.time + 1f;

            foreach (var line in GorillaScoreboardTotalUpdater.allScoreboardLines)
            {
                if (line.muteButton.isAutoOn || (!repeat && line.muteButton.isOn && line.mute == 1))
                    continue;

                line.muteButton.isOn = true;
                line.PressButton(true, GorillaPlayerLineButton.ButtonType.Mute);
            }
        }

        public static void UnmuteAll()
        {
            foreach (var line in GorillaScoreboardTotalUpdater.allScoreboardLines.Where(line => line.muteButton.isAutoOn))
            {
                line.muteButton.isOn = false;
                line.PressButton(false, GorillaPlayerLineButton.ButtonType.Mute);
            }
        }

        public static void ReportGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                NetPlayer player = GetPlayerFromVRRig(gunTarget);

                GorillaPlayerScoreboardLine.ReportPlayer(player.UserId, GorillaPlayerLineButton.ButtonType.Cheating, player.NickName);
                muteDelay = Time.time + 0.2f;
            }, new GunLibrary.GunSettings { when = () => Time.time > muteDelay });
        }

        public static void ReportAll()
        {
            foreach (NetPlayer player in ManagerRegistry.NetworkSystem.PlayerListOthers)
                GorillaPlayerScoreboardLine.ReportPlayer(player.UserId, GorillaPlayerLineButton.ButtonType.Cheating, player.NickName);
        }
        private const string AutoReportListUrl = "https://raw.githubusercontent.com/AutoReportSystem/ARSPlayerIDs/refs/heads/main/Player%20Ids.txt";
        private static HashSet<string> autoReportList = new HashSet<string>();
        private static readonly HashSet<string> autoReported = new HashSet<string>();
        private static bool autoReportActive;

        public static void EnableAutoReporting()
        {
            autoReportActive = true;
            autoReportList = new HashSet<string>();
            Coroutines.instance.StartCoroutine(LoadAutoReportList());
        }

        private static IEnumerator LoadAutoReportList()
        {
            using UnityWebRequest request = UnityWebRequest.Get(AutoReportListUrl);
            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success || !autoReportActive)
                yield break;

            autoReportList = request.downloadHandler.text
                .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(line => line.Trim())
                .Where(line => line.Length > 0 && !line.StartsWith("#"))
                .ToHashSet();
        }

        public static void AutoReporting()
        {
            if (!iiMenu.Core.Networking.InRoom || autoReportList.Count == 0)
                return;

            foreach (NetPlayer player in ManagerRegistry.NetworkSystem.PlayerListOthers)
            {
                if (!autoReportList.Contains(player.UserId) || !autoReported.Add(player.UserId))
                    continue;

                Notifications.SendFormat("red", "AUTO-REPORT", $"{player.NickName} is on the report list, reporting them.");
                GorillaPlayerScoreboardLine.ReportPlayer(player.UserId, GorillaPlayerLineButton.ButtonType.Cheating, player.NickName);
            }
        }

        public static void DisableAutoReporting()
        {
            autoReportActive = false;
            autoReportList.Clear();
            autoReported.Clear();
        }

        private static float mothershipIdDelay;
        public static void MothershipIdGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                mothershipIdDelay = Time.time + 0.5f;

                try
                {
                    Player player = gunTarget.GetPhotonPlayer();
                    string id = player.CustomProperties[PlayerConfig.Mothership_Id]?.ToString();

                    if (string.IsNullOrEmpty(id))
                        return;

                    GUIUtility.systemCopyBuffer = id;
                    Notifications.SendFormat("green", "SUCCESS", $"Copied {player.NickName}'s mothership ID: {id}");
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
            }, new GunLibrary.GunSettings { when = () => Time.time > mothershipIdDelay });
        }

        public static void TriggerAntiReportGun()
        {
            GunLibrary.Aim(GunData =>
            {
                RaycastHit Ray = GunData.Ray;

                Safety.ProcessAntiReportTriggered();

                if (gunLocked && lockTarget != null)
                {
                    References.LocalRig.enabled = false;

                    try
                    {
                        foreach (var report in from line in lockTarget.GetPlayer().GetScoreboardLines() where Vector3.Distance(line.reportButton.transform.position, References.BodyCollider.transform.position) < 50f select line.reportButton.gameObject.transform)
                        {
                            References.LocalRig.transform.position = report.transform.position;
                            References.LocalRig.leftHand.rigTarget.transform.position = report.transform.position;
                            References.LocalRig.rightHand.rigTarget.transform.position = report.transform.position;
                        }
                    }
                    catch (Exception swallowed) { Logs.Debug(swallowed); }

                    if (Time.time > pressButtonDelay)
                    {
                        pressButtonDelay = Time.time + Audio.SoundSpamDelay;
                        References.MyRigView?.SendRPC("RPC_PlayHandTap", lockTarget.GetPlayer(), 67, false, 0.1f);
                        Security.RPCProtection();
                        Safety.MarkAntiReportTriggered(lockTarget.GetPlayer()?.UserId, lockTarget.GetPlayer()?.NickName);
                    }
                }

                if (GetGunInput(true))
                {
                    VRRig gunTarget = Ray.collider?.GetComponentInParent<VRRig>();
                    if (gunTarget && !gunTarget.IsLocal())
                    {
                        gunLocked = true;
                        lockTarget = gunTarget;
                    }
                }
            }, new GunLibrary.GunSettings
            {
                onIdle = () =>
                {
                    if (gunLocked)
                    {
                        References.LocalRig.enabled = true;
                        gunLocked = false;
                    }
                }
            });
        }

        public static void TriggerAntiReportAll()
        {
            Safety.ProcessAntiReportTriggered();

            ViewSerialization.OverrideSerialization = () =>
            {
                MassSerialize(true, new[] { References.LocalRig.GetPhotonView() });

                Vector3 archivePos = References.LocalRig.transform.position;
                Vector3 archivePosLeft = References.LocalRig.leftHand.rigTarget.position;
                Vector3 archivePosRight = References.LocalRig.rightHand.rigTarget.position;
                foreach (NetPlayer Player in ManagerRegistry.NetworkSystem.PlayerListOthers)
                {
                    try
                    {
                        foreach (var report in from line in Player.GetScoreboardLines() where Vector3.Distance(line.reportButton.transform.position, References.BodyCollider.transform.position) < 50f select line.reportButton.gameObject.transform)
                        {
                            References.LocalRig.justTeleportedSendsRemaining = 3;
                            References.LocalRig.transform.position = report.transform.position;
                            References.LocalRig.leftHand.rigTarget.transform.position = report.transform.position;
                            References.LocalRig.rightHand.rigTarget.transform.position = report.transform.position;
                        }
                    }
                    catch (Exception swallowed) { Logs.Debug(swallowed); }
                    SendSerialize(References.LocalRig.GetPhotonView(), new RaiseEventOptions { TargetActors = new[] { Player.ActorNumber } });
                    Safety.MarkAntiReportTriggered(Player.UserId, Player.NickName);
                }

                Core.Security.RPCProtection();

                References.LocalRig.transform.position = archivePos;
                References.LocalRig.leftHand.rigTarget.position = archivePosLeft;
                References.LocalRig.rightHand.rigTarget.position = archivePosRight;

                return false;
            };

            if (Time.time > pressButtonDelay)
            {
                pressButtonDelay = Time.time + Audio.SoundSpamDelay;
                References.MyRigView?.SendRPC("RPC_PlayHandTap", RpcTarget.Others, 67, false, 0.1f);
                Security.RPCProtection();
            }
        }

        private static IEnumerator AntiReportCoroutine(NetPlayer plr)
        {
            var endWaitTime = Time.time + 0.5f;
            yield return new WaitUntil(() => Time.time > endWaitTime || plr.VRRig().Active());

            ViewSerialization.OverrideSerialization = () =>
            {
                MassSerialize(true, new PhotonView[] { References.LocalRig.GetPhotonView() });
                SendSerialize(References.LocalRig.GetPhotonView(), new RaiseEventOptions { TargetActors = PhotonNetwork.PlayerList.Where(plar => plar.ActorNumber != plr.ActorNumber).Select(plar => plar.ActorNumber).ToArray() });

                Vector3 archivePos = References.LocalRig.transform.position;
                Vector3 archivePosLeft = References.LocalRig.leftHand.rigTarget.position;
                Vector3 archivePosRight = References.LocalRig.rightHand.rigTarget.position;

                try
                {
                    foreach (var report in from line in plr.GetScoreboardLines() where Vector3.Distance(line.reportButton.transform.position, References.BodyCollider.transform.position) < 50f select line.reportButton.gameObject.transform)
                    {
                        References.LocalRig.justTeleportedSendsRemaining = 3;
                        References.LocalRig.transform.position = report.transform.position;
                        References.LocalRig.leftHand.rigTarget.transform.position = report.transform.position;
                        References.LocalRig.rightHand.rigTarget.transform.position = report.transform.position;
                    }
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
                SendSerialize(References.LocalRig.GetPhotonView(), new RaiseEventOptions { TargetActors = new[] { plr.ActorNumber } });

                Core.Security.RPCProtection();

                References.LocalRig.transform.position = archivePos;
                References.LocalRig.leftHand.rigTarget.position = archivePosLeft;
                References.LocalRig.rightHand.rigTarget.position = archivePosRight;

                return true;
            };

            var endTime = Time.time + 0.5f;

            while (Time.time < endTime || plr.InRoom())
            {
                yield return null;
                if (Time.time > pressButtonDelay)
                {
                    pressButtonDelay = Time.time + Audio.SoundSpamDelay;
                    References.MyRigView?.SendRPC("RPC_PlayHandTap", plr, 67, false, 0.1f);
                    Security.RPCProtection();
                }
            }
            ViewSerialization.OverrideSerialization = null;

            if (Networking.InRoom && !plr.InRoom())
                Safety.FlagAntiReport(plr.UserId, plr.NickName);

            yield break;
        }
        private static void TriggerAntiReportJoinHook(NetPlayer plr)
        {
            if (plr == null || plr.UserId == Networking.LocalPlayer?.UserId)
                return;

            Coroutines.instance.StartCoroutine(AntiReportCoroutine(plr));
        }

        public static void TriggerAntiReportOnJoin(bool enable)
        {
            if (enable)
            {
                ManagerRegistry.NetworkSystem.OnPlayerJoined += TriggerAntiReportJoinHook;
            }
            else
            {
                ManagerRegistry.NetworkSystem.OnPlayerJoined -= TriggerAntiReportJoinHook;
                ViewSerialization.OverrideSerialization = null;
            }
        }

        

        private static IEnumerator TriggerAntiReportAllCoroutine()
        {
            var endWaitTime = Time.time + 0.5f;
            yield return new WaitUntil(() => Time.time > endWaitTime || PhotonNetwork.MasterClient.VRRig().Active());

            TriggerAntiReportAll();
            var endTime = Time.time + 0.5f;
            while (Time.time < endTime)
            {
                Safety.ProcessAntiReportTriggered();
                if (Time.time > pressButtonDelay)
                {
                    pressButtonDelay = Time.time + Audio.SoundSpamDelay;
                    References.MyRigView?.SendRPC("RPC_PlayHandTap", RpcTarget.Others, 67, false, 0.1f);
                    Security.RPCProtection();
                }
                yield return null;
            }
            ViewSerialization.OverrideSerialization = null;

            float watchEnd = Time.time + 1f;
            while (Time.time < watchEnd)
            {
                Safety.ProcessAntiReportTriggered();
                yield return null;
            }
        }

        public static void TriggerAntiReportOnJoinHook() =>
            Coroutines.instance.StartCoroutine(TriggerAntiReportAllCoroutine());

        public static void TriggerAntiReportOnRoomJoin(bool enable)
        {
            if (enable)
            {
                ManagerRegistry.NetworkSystem.OnJoinedRoomEvent += TriggerAntiReportOnJoinHook;
            }
            else
            {
                ManagerRegistry.NetworkSystem.OnJoinedRoomEvent -= TriggerAntiReportOnJoinHook;
                ViewSerialization.OverrideSerialization = null;
            }
        }

        public static void BypassAntiReport()
        {
            ViewSerialization.OverrideSerialization = () =>
            {
                bool isNearReportButton = false;
                List<int> people = new List<int> { };
                try
                {
                    foreach (GorillaPlayerScoreboardLine line in GorillaScoreboardTotalUpdater.allScoreboardLines)
                    {
                        Transform report = line.reportButton.gameObject.transform;
                        float D1 = Vector3.Distance(References.RightHand.position, report.position);
                        float D2 = Vector3.Distance(References.LeftHand.position, report.position);

                        if (D1 < 0.5f || D2 < 0.5f)
                        {
                            people.Add(line.linePlayer.ActorNumber);
                            isNearReportButton = true;
                        }
                    }
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }

                if (References.MyRigView != null && isNearReportButton)
                {
                    MassSerialize(true, new PhotonView[] { References.LocalRig.GetPhotonView() });

                    Vector3 positionArchiveLeft = References.LocalRig.leftHand.rigTarget.transform.position;
                    Vector3 positionArchiveRight = References.LocalRig.rightHand.rigTarget.transform.position;
                    SendSerialize(References.LocalRig.GetPhotonView(), new RaiseEventOptions() { TargetActors = PhotonNetwork.PlayerListOthers.Where(player => !people.ToArray().Contains(player.ActorNumber)).Select(player => player.ActorNumber).ToArray() });
                    References.LocalRig.leftHand.rigTarget.transform.position = References.HeadCollider.transform.position - (References.HeadCollider.transform.forward * 100f);
                    References.LocalRig.rightHand.rigTarget.transform.position = References.HeadCollider.transform.position - (References.HeadCollider.transform.forward * 100f);

                    SendSerialize(References.LocalRig.GetPhotonView(), new RaiseEventOptions() { TargetActors = people.ToArray() });

                    References.LocalRig.leftHand.rigTarget.transform.position = positionArchiveLeft;
                    References.LocalRig.rightHand.rigTarget.transform.position = positionArchiveRight;

                    Security.RPCProtection();

                    return false;
                }

                return true;
            };
        }

        public static void BreakModCheckers()
        {
            Hashtable props = new Hashtable();
            foreach (string mod in Visual.ModDictionary.Keys)
                props[mod] = true;

            PhotonNetwork.LocalPlayer.SetCustomProperties(props);
        }

        public static void ReloadModsToSpoof(string key, string value, bool add = true)
        {
            switch (add)
            {
                case true:
                    modsToSpoof.Add(key, value);
                    break;
                case false:
                    modsToSpoof.Remove(key);
                    break;
            }
            Hashtable props = new Hashtable();

            foreach (string mod in modsToSpoof.Keys)
                props[mod] = true;

            PhotonNetwork.LocalPlayer.SetCustomProperties(props);
        }
        public static void CustomModSpoofer()
        {
            Prompt("Would you like to choose from a mod list or type the mod property?", ("Mod List", () =>
            {
                List<Module> modList = new List<Module> { new Module { name = "Exit Mod List", method = () => Manager.CurrentCategoryName = "Main", isTogglable = false, toolTip = "Returns you back to the main page." } };
                modList.AddRange(Visual.ModDictionary.Select((t, i) => Visual.ModDictionary.ElementAt(i))
                .Select((mod, i) => new Module
                {
                    name = $"Mod{i}",
                    displayName = mod.Value,
                    enableMethod = () => ReloadModsToSpoof(mod.Key, mod.Value),
                    disableMethod = () => ReloadModsToSpoof(mod.Key, mod.Value, false),
                    toolTip = $"Show that you are using the mod {mod.Value} to other players."
                }));

                Manager.modules["Mod List"] = modList.ToArray();
                Manager.CurrentCategoryName = "Mod List";
            }), ("Type", () =>
            {
                Prompt("Please enter what you would like to spoof your mods to (seperated by commas).", true, ("Done", () =>
                {
                    string[] input = keyboardInput.Split(',').Select(s => s.Trim()).ToArray();
                    Hashtable props = new Hashtable();

                    foreach (string mod in input)
                    {
                        string foundKey = null;

                        foreach (var kv in Visual.ModDictionary)
                        {
                            if (string.Equals(kv.Value, mod, StringComparison.OrdinalIgnoreCase))
                            {
                                foundKey = kv.Key;
                                break;
                            }
                        }

                        props[foundKey ?? mod] = true;
                    }

                    PhotonNetwork.LocalPlayer.SetCustomProperties(props);
                }));
            }));
        }

        public static void MuteDJSets()
        {
            foreach (RadioButtonGroupWearable djSet in GetAllType<RadioButtonGroupWearable>())
            {
                if (djSet.enabled)
                    djSet.enabled = false;
            }
        }

        public static void UnmuteDJSets()
        {
            foreach (RadioButtonGroupWearable djSet in GetAllType<RadioButtonGroupWearable>())
            {
                if (!djSet.enabled)
                    djSet.enabled = true;
            }
        }

        public static void AutoHitMoleType(bool isHazard)
        {
            foreach (Mole mole in GetAllType<Mole>())
            {
                int state = mole.randomMolePickedIndex;
                if (mole.CanTap() && mole.moleTypes[state].isHazard == isHazard && Time.time > hitDelay)
                {
                    hitDelay = Time.time + 0.1f;

                    mole.OnTap(1f);
                    Security.RPCProtection();
                }
            }
        }
        public static void SpazMoleMachines()
        {
            if (Time.time > moleMachineDelay)
            {
                moleMachineDelay = Time.time + 0.25f;
                foreach (WhackAMole moleMachine in GetAllType<WhackAMole>())
                {
                    moleMachine.GetView.RPC("WhackAMoleButtonPressed", RpcTarget.All);
                    Security.RPCProtection();
                }
            }
        }

        public static void AutoStartMoles()
        {
            if (Time.time > moleMachineDelay)
            {
                moleMachineDelay = Time.time + 0.1f;
                foreach (WhackAMole moleMachine in GetAllType<WhackAMole>())
                {
                    if (moleMachine.currentState == WhackAMole.GameState.Off || moleMachine.currentState == WhackAMole.GameState.TimesUp)
                    {
                        moleMachine.GetView.RPC("WhackAMoleButtonPressed", RpcTarget.All);
                        Security.RPCProtection();
                    }
                }
            }
        }

        public static void SetBraceletState(bool enable, bool isLeftHand)
        {
            // Applied to your own rig directly, so it also works offline. The RPC only tells everyone else.
            NonCosmeticHandItem item = isLeftHand ? References.LocalRig.nonCosmeticLeftHandItem : References.LocalRig.nonCosmeticRightHandItem;
            if (item != null)
                item.EnableItem(enable);

            References.MyRigView?.SendRPC("EnableNonCosmeticHandItemRPC", RpcTarget.All, enable, isLeftHand);
        }

        public static void GetBracelet(bool state)
        {
            if (leftGrab)
            {
                SetBraceletState(false, false);
                SetBraceletState(state, true);
            }

            if (rightGrab)
            {
                SetBraceletState(state, false);
                SetBraceletState(false, true);
            }

            if (leftGrab || rightGrab)
                Security.RPCProtection();
        }
        public static void BraceletSpam()
        {
            if (Time.time > braceletSpamDelay)
            {
                GetBracelet(Time.frameCount % 2 == 0);
                braceletSpamDelay = Time.time + 0.1f;

                previousBraceletSpamState = !previousBraceletSpamState;
            }
        }

        private static readonly List<Color> braceletColors = new List<Color>(10);

        public static void RainbowBracelet()
        {
            BraceletUpdates.enabled = true;
            if (!References.LocalRig.nonCosmeticRightHandItem.IsEnabled)
            {
                SetBraceletState(true, false);
                Security.RPCProtection();

                References.LocalRig.nonCosmeticRightHandItem.EnableItem(true);
            }
            List<Color> rgbColors = braceletColors;
            rgbColors.Clear();
            for (int i = 0; i < 10; i++)
                rgbColors.Add(Color.HSVToRGB((Time.frameCount / 180f + i / 10f) % 1f, 1f, 1f));

            References.LocalRig.reliableState.isBraceletLeftHanded = false;
            References.LocalRig.reliableState.braceletSelfIndex = 99;
            References.LocalRig.reliableState.braceletBeadColors = rgbColors;
            References.LocalRig.friendshipBraceletRightHand.UpdateBeads(rgbColors, 99);

            if (Time.time > isDirtyDelay)
            {
                isDirtyDelay = Time.time + 0.1f;
                References.LocalRig.reliableState.SetIsDirty();
            }
        }

        public static void RemoveRainbowBracelet()
        {
            BraceletUpdates.enabled = false;
            if (!References.LocalRig.nonCosmeticRightHandItem.IsEnabled)
            {
                SetBraceletState(false, false);
                Security.RPCProtection();

                References.LocalRig.nonCosmeticRightHandItem.EnableItem(false);
            }

            References.LocalRig.reliableState.isBraceletLeftHanded = false;
            References.LocalRig.reliableState.braceletSelfIndex = 0;
            References.LocalRig.reliableState.braceletBeadColors.Clear();
            References.LocalRig.UpdateFriendshipBracelet();

            References.LocalRig.reliableState.SetIsDirty();
        }
        public static void QuestNoises()
        {
            if (!Networking.InRoom) return;
            if (rightTrigger > 0.5f && Time.time > lastTimeDingied)
            {
                lastTimeDingied = Time.time + References.LocalRig.fxSettings.GetDelay(10);
                RoomSystem.SendMonkePointsRedeemed(50);
            }
        }
        private static float lastTimeSparkles;
        public static void SparklyRig()
        {
            if (!Networking.InRoom) return;
            if (Time.time > lastTimeSparkles)
            {
                lastTimeSparkles = Time.time + References.LocalRig.updateQuestCallLimit.GetDelay();
                References.LocalRig.SetQuestScore(References.LocalRig.currentQuestScore);
            }
        }
        public static void MaxQuestScore()
        {
            if (Time.time > delaybetweenscore)
            {
                delaybetweenscore = Time.time + 1f;
                References.LocalRig.SetQuestScore(int.MaxValue);
            }
        }
        public static void CustomQuestScore()
        {
            if (Time.time > delaybetweenscore)
            {
                delaybetweenscore = Time.time + 1f;
                References.LocalRig.SetQuestScore(targetQuestScore);
            }
        }
        public static void ArcadeTeleporterEffectSpam()
        {
            if (!Networking.InRoom) return;
            if (Time.time > spamDelay)
            {
                spamDelay = Time.time + 0.1f;
                returnOrTeleport = !returnOrTeleport;

                GetObject("City_Pretty/CosmeticsScoreboardAnchor/Arcade_prefab/MainRoom/VRArea/ModIOArcadeTeleporter/NetObject_VRTeleporter").GetComponent<PhotonView>().RPC("ActivateTeleportVFX", RpcTarget.All, returnOrTeleport, (short)Random.Range(0, 7));
                Security.RPCProtection();
            }
        }

        public static void StumpTeleporterEffectSpam()
        {
            if (!Networking.InRoom) return;
            if (Time.time > spamDelay)
            {
                spamDelay = Time.time + 0.1f;
                returnOrTeleport = !returnOrTeleport;

                GetObject("Environment Objects/LocalObjects_Prefab/TreeRoom/StumpVRHeadset/VirtualStump_StumpTeleporter/NetObject_VRTeleporter").GetComponent<PhotonView>().RPC("ActivateTeleportVFX", RpcTarget.All, returnOrTeleport, (short)0);
                Security.RPCProtection();
            }
        }

        public static void OpenAllElevators()
        {
            if (ManagerRegistry.GRElevatorManager == null) return;
            foreach (GRElevatorManager.ElevatorLocation location in Enum.GetValues(typeof(GRElevatorManager.ElevatorLocation)))
                ManagerRegistry.GRElevatorManager.OpenElevator(location);
        }

        public static void CloseAllElevators() => ManagerRegistry.GRElevatorManager?.CloseAllElevators();

        public static void DrawLine()
        {
            if (!rightGrab)
            {
                StopProjectileLine();
                return;
            }

            if (!HoldFirework(false, 0.05f))
                return;

            projectileLineAtEnd = !projectileLineAtEnd;
            Transform body = References.BodyCollider.transform;
            MoveFirework(false, body.position + body.forward * (projectileLineAtEnd ? 2f : -2f));
        }

        private static float drawCircleAngle;

        public static void DrawCircle()
        {
            if (!rightGrab)
            {
                StopProjectileLine();
                return;
            }

            if (!HoldFirework(false, 0.03f))
                return;

            // Steps that don't divide a full turn, so the straight sides add up to a round circle
            drawCircleAngle = Mathf.Repeat(drawCircleAngle + 50f, 360f);
            MoveFirework(false, References.BodyCollider.transform.position + Quaternion.Euler(0f, drawCircleAngle, 0f) * Vector3.forward * 2f);
        }

        public static Coroutine floodDeveloperMessagesRoutine;
        public static IEnumerator FloodDeveloperMessagesCoroutine()
        {
            while (true)
            {
                DearLemmingController.instance.StartSubmit(PluginInfo.DiscordInvite);
                yield return new WaitForSeconds(0.5f);
            }
        }
        public static void EnableFloodDeveloperMessages() => floodDeveloperMessagesRoutine = Coroutines.instance.StartCoroutine(FloodDeveloperMessagesCoroutine());
        public static void DisableFloodDeveloperMessages()
        {
            if (floodDeveloperMessagesRoutine != null)
                Coroutines.instance.StopCoroutine(floodDeveloperMessagesRoutine);
        }

        private static float floodLogsDelay;
        public static void FloodLogsAll()
        {
            if (!Networking.InRoom || Time.time < floodLogsDelay) return;
            floodLogsDelay = Time.time + 0.25f;

            for (int i = 0; i < 10; i++)
                ManagerRegistry.NetworkingClient.OpRaiseEvent(200, null, new RaiseEventOptions { Receivers = ReceiverGroup.All }, SendOptions.SendUnreliable);

            Security.RPCProtection();
        }

        public static void FloodLogsGun()
        {
            GunLibrary.Target(lockTarget =>
            {
                if (Time.time < floodLogsDelay) return;
                floodLogsDelay = Time.time + 0.25f;

                int actorNumber = GetPlayerFromVRRig(lockTarget).ActorNumber;
                for (int i = 0; i < 10; i++)
                    ManagerRegistry.NetworkingClient.OpRaiseEvent(200, null, new RaiseEventOptions { TargetActors = new[] { actorNumber } }, SendOptions.SendUnreliable);

                Security.RPCProtection();
            }, new GunLibrary.GunSettings { locks = true });
        }

        public static int splashSizeCycle = 2;
        public static readonly string[] SplashSizeNames = { "Tiny", "Small", "Normal", "Large", "Huge" };
        public static readonly float[] SplashSizeValues = { 1f, 2.5f, 4f, 7f, 12f };
        public static float SplashSize = 4f;
        public static void ApplySplashSize(int index) => SplashSize = SplashSizeValues[index];

        public static void CustomVirtualStumpVideo() =>
            virtualStumpAd ??= new GameObject("iiMenu_VirtualStumpAd").AddComponent<VirtualStumpAd>();

        public static void DisableCustomVirtualStumpVideo()
        {
            virtualStumpAd.enabled = false;
            Object.Destroy(virtualStumpAd.gameObject);
        }

        public static void ApplyCustomQuestScore(int index) => targetQuestScore = index;

        public static void SetPropDistanceLimit(float distance)
        {
            if (Networking.InRoom && ManagerRegistry.GorillaGameManager.GameType() == GameModeType.PropHunt)
            {
                GameModes.SetPropHuntHandDistance(distance);
            }
        }
        public static void PurchaseAllToolStations()
        {
            if (Time.time > purchaseDelay)
            {
                ManagerRegistry.GhostReactor.GhostReactorManager.ToolPurchaseStationRequest(Random.Range(0, ManagerRegistry.GhostReactor.GhostReactorManager.reactor.toolPurchasingStations.Count - 1), GhostReactorManager.ToolPurchaseStationAction.TryPurchase);
                purchaseDelay = Time.time + 0.1f;
            }
        }

        public static void RemoveCurrencySelf()
        {
            if (!Networking.IsMasterClient) { return; }
            GRPlayer.Get(PhotonNetwork.LocalPlayer.ActorNumber).shiftCreditCache = 0;
        }

        public static void RemoveCurrencyGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                if (PhotonNetwork.IsMasterClient)
                    GRPlayer.Get(GetPlayerFromVRRig(gunTarget).ActorNumber).shiftCreditCache = 0;
                else
                    Notifications.SendFormat("red", "ERROR", "You are not master client.");
            });
        }

        public static void RemoveCurrencyAll()
        {
            if (!Networking.IsMasterClient) { Notifications.SendFormat("red", "ERROR", "You are not master client."); return; }

            foreach (Player target in PhotonNetwork.PlayerList)
            {
                GRPlayer plr = GRPlayer.Get(target.ActorNumber);
                plr.shiftCreditCache = 0;
            }
        }

        public static void SetPlayerState(Player Target, GRPlayer.GRPlayerState State)
        {
            GRPlayer GRPlayer = GRPlayer.Get(Target.ActorNumber);

            if (GRPlayer.State == State)
                return;

            if ((Target == PhotonNetwork.LocalPlayer && State == GRPlayer.GRPlayerState.Ghost)
                    || (Networking.IsMasterClient && State == GRPlayer.GRPlayerState.Alive)
                    )
            {
                ManagerRegistry.GhostReactor.GhostReactorManager.RequestPlayerStateChange(GRPlayer, State);
                Security.RPCProtection();
                return;
            }

            if (!Networking.IsMasterClient) { Notifications.SendFormat("red", "ERROR", "You are not master client."); return; }

            if (State == GRPlayer.GRPlayerState.Ghost)
                Coroutines.instance.StartCoroutine(KillTarget(Target));
        }

        public static void SetPlayerState(NetPlayer Target, GRPlayer.GRPlayerState State) =>
            SetPlayerState(NetPlayerToPlayer(Target), State);

        public static void SetPlayerState(VRRig Target, GRPlayer.GRPlayerState State) =>
            SetPlayerState(NetPlayerToPlayer(GetPlayerFromVRRig(Target)), State);

        public static bool trueInvisibleShowCosmetics;

        public static void HideRigSkinNoMaster()
        {
            if (!PhotonNetwork.InRoom)
                return;

            PhotonView view = null;
            foreach (GhostReactorManager manager in Object.FindObjectsByType<GhostReactorManager>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (manager == null)
                    continue;

                view = manager.GetView ?? manager.photonView;
                if (view != null)
                    break;
            }

            if (view == null)
            {
                Notifications.SendFormat("red", "ERROR", "Ghost reactor manager not found.");
                return;
            }

            view.RPC("ReportLocalPlayerHitRPC", RpcTarget.All);
            Security.RPCProtection();

            if (trueInvisibleShowCosmetics)
                Coroutines.instance.StartCoroutine(ShowCosmeticsOnceHidden());
        }

        // The hit hides your cosmetics a few frames later, so showing them right away does nothing.
        private static IEnumerator ShowCosmeticsOnceHidden()
        {
            float giveUp = Time.time + 3f;
            while (!CosmeticsController.instance.isHidingCosmeticsFromRemotePlayers && Time.time < giveUp)
                yield return null;

            CosmeticsController.instance.SetHideCosmeticsFromRemotePlayers(false);
            Security.RPCProtection();
        }

        public static IEnumerator KillTarget(Player Target)
        {
            GRPlayer GRPlayer = GRPlayer.Get(Target.ActorNumber);
            VRRig Rig = GetVRRigFromPlayer(Target);

            int netId = ManagerRegistry.GameEntityManager.CreateTypeNetId(Fun.ObjectByName["GhostReactorEnemyChaserArmored"]);

            ManagerRegistry.GameEntityManager.photonView.RPC("CreateItemRPC", Target, new[] { netId }, new[] { (int)ManagerRegistry.GameEntityManager.zone }, new[] { Fun.ObjectByName["GhostReactorEnemyChaserArmored"] }, new[] { BitPackUtils.PackWorldPosForNetwork(Rig.transform.position) }, new[] { BitPackUtils.PackQuaternionForNetwork(Rig.transform.rotation) }, new[] { 0L }, new[] { 0 });

            ManagerRegistry.GhostReactor.GhostReactorManager.gameAgentManager.photonView.RPC("ApplyBehaviorRPC", Target, new[] { netId }, new byte[] { 6 });

            GRPlayer.ChangePlayerState(GRPlayer.GRPlayerState.Ghost, ManagerRegistry.GhostReactor.GhostReactorManager);

            Security.RPCProtection();

            yield return null;
            yield return null;
            yield return null;

            ManagerRegistry.GameEntityManager.photonView.RPC("DestroyItemRPC", Target, new[] { netId });

            Security.RPCProtection();
        }

        public static void SpazToolStations()
        {
            if (Time.time > purchaseDelay)
            {
                ManagerRegistry.GhostReactor.GhostReactorManager.ToolPurchaseStationRequest(Random.Range(0, ManagerRegistry.GhostReactor.GhostReactorManager.reactor.toolPurchasingStations.Count - 1), (GhostReactorManager.ToolPurchaseStationAction)Random.Range(0, 2));
                purchaseDelay = Time.time + 0.1f;
            }
        }

        public static void EchoMicrophone(bool status)
        {
            Module button = Manager.GetIndex("Legacy Microphone");
            if (button.enabled)
            {
                Notifications.SendFormat("red", "ERROR", "You are using Legacy UnityEngine.Microphone. This mod does not support using the old microphone system.");
                Manager.GetIndex("Echo Microphone").SetEnabled(false);
                return;
            }

            if (status)
            {
                int sampleRate = Voices.Get().SamplingRate;
                int samples = Mathf.Max(1, sampleRate / 4);
                float[] delayedBuffer = new float[samples];
                int index = 0;

                if (!Voices.Get().PostProcessors.ContainsKey("Echo"))
                {
                    Voices.Get().PostProcessors["Echo"] = buffer =>
                    {
                        for (int i = 0; i < buffer.Length; i++)
                        {
                            float delayed = delayedBuffer[index];
                            float raw = buffer[i];
                            float mix = raw + delayed * 0.5f;

                            buffer[i] = Mathf.Clamp(mix, -1f, 1f);

                            delayedBuffer[index] = mix;
                            index = (index + 1) % samples;
                        }
                    };
                }
            }
            else
            {
                Voices.Get().PostProcessors.Remove("Echo");
            }
        }

        public static void GlitchyMicrophone(bool status)
        {
            Module button = Manager.GetIndex("Legacy Microphone");
            if (button.enabled)
            {
                Notifications.SendFormat("red", "ERROR", "You are using Legacy UnityEngine.Microphone. This mod does not support using the old microphone system.");
                Manager.GetIndex("Glitchy Microphone").SetEnabled(false);
                return;
            }

            if (status)
            {
                int rate = Voices.Get().SamplingRate;
                int repeatLength = Mathf.Max(1, rate / 2);
                float[] history = new float[repeatLength];
                int historyIndex = 0;

                float[] repeatBuffer = new float[repeatLength];
                int repeatIndex = 0;
                int repeatsLeft = 0;

                int samplesUntilNext = Random.Range(rate * 1, rate * 4);

                Voices.Get().PostProcessClip = true;
                if (!Voices.Get().PostProcessors.ContainsKey("Glitch"))
                {
                    Voices.Get().PostProcessors["Glitch"] = buffer =>
                    {
                        for (int i = 0; i < buffer.Length; i++)
                        {
                            history[historyIndex] = buffer[i];
                            historyIndex = (historyIndex + 1) % repeatLength;
                            if (repeatsLeft > 0)
                            {
                                buffer[i] = repeatBuffer[repeatIndex];
                                repeatIndex++;
                                if (repeatIndex >= repeatLength)
                                {
                                    repeatIndex = 0;
                                    repeatsLeft--;
                                }
                            }
                            else
                            {
                                samplesUntilNext--;
                                if (samplesUntilNext <= 0)
                                {
                                    for (int j = 0; j < repeatLength; j++)
                                    {
                                        int index = (historyIndex + j) % repeatLength;
                                        repeatBuffer[j] = history[index];
                                    }
                                    repeatsLeft = Random.Range(1, 2);
                                    repeatIndex = 0;
                                    samplesUntilNext = Random.Range(rate * 1, rate * 4);
                                }
                            }
                        }
                    };
                }
            }
            else
            {
                Voices.Get().PostProcessors.Remove("Glitch");
            }
        }

        public static void LaggyMicrophone(bool status)
        {
            Module button = Manager.GetIndex("Legacy Microphone");
            if (button.enabled)
            {
                Notifications.SendFormat("red", "ERROR", "You are using Legacy UnityEngine.Microphone. This mod does not support using the old microphone system.");
                button.enabled = false;
                return;
            }

            if (status)
            {
                if (!Voices.Get().PostProcessors.ContainsKey("Lag"))
                {
                    Voices.Get().PostProcessors["Lag"] = buffer =>
                    {
                        if (Random.value < 0.25f)
                            Array.Clear(buffer, 0, buffer.Length);
                    };
                }
            }
            else
                Voices.Get().PostProcessors.Remove("Lag");
        }

        private static float micSlowdown, micSlowdownRestorePitch = 1f;

        public static void EnableMicrophoneSlowdown()
        {
            Module button = Manager.GetIndex("Legacy Microphone");
            if (button.enabled)
            {
                Notifications.SendFormat("red", "ERROR", "You are using Legacy UnityEngine.Microphone. This mod does not support using the old microphone system.");
                Manager.GetIndex("Microphone Slowdown").enabled = false;
                return;
            }

            Voices voices = Voices.Get();
            micSlowdownRestorePitch = voices.Pitch;
            micSlowdown = 0f;

            voices.PostProcessors["Slowdown"] = buffer =>
            {
                if (micSlowdown <= 0f)
                    return;

                float gain = 1f - micSlowdown;
                for (int i = 0; i < buffer.Length; i++)
                    buffer[i] *= gain;
            };
        }

        public static void MicrophoneSlowdown()
        {
            micSlowdown = leftTrigger > 0.5f ? Mathf.Min(1f, micSlowdown + Time.deltaTime / 1.5f) : 0f;
            Voices.Get().Pitch = Mathf.Lerp(micSlowdownRestorePitch, 0f, micSlowdown);
        }

        public static void DisableMicrophoneSlowdown()
        {
            Voices voices = Voices.Get();
            voices.PostProcessors.Remove("Slowdown");
            voices.Pitch = micSlowdownRestorePitch;
            micSlowdown = 0f;
        }

        public static void SetMicrophonePitch(float pitch)
        {
            if (VoiceRecorder.enabled)
            {
                Voices.Get().Pitch = pitch;
                return;
            }

            if (!Networking.InRoom)
                return;

            Recorder mic = ManagerRegistry.NetworkSystem.VoiceConnection.PrimaryRecorder;

            if (!Mathf.Approximately(pitch, 1f))
            {
                MicPitchShifter pitchShifter = mic.gameObject.GetComponent<MicPitchShifter>();
                if (pitchShifter != null && Mathf.Approximately(pitchShifter.PitchFactor, pitch))
                    return;

                MicPitchShifter microphoneAmplifier = mic.gameObject.GetOrAddComponent<MicPitchShifter>();
                microphoneAmplifier.PitchFactor = pitch;
            }
            else
            {
                if (mic.gameObject.GetComponent<MicPitchShifter>())
                {
                    MicPitchShifter microphoneAmplifier = mic.gameObject.GetComponent<MicPitchShifter>();
                    microphoneAmplifier.enabled = false;
                    Object.Destroy(mic.gameObject.GetComponent<MicPitchShifter>());
                }
                else
                    return;
            }

            Coroutines.instance.StartCoroutine(Microphone.DelayReloadMicrophone());
        }

        public static void ProcessFrameBuffer(float[] data) =>
            Microphone.factory.Feed(data);

        public static void ProjectileRange()
        {
            LoopingArray<ProjectileTracker.ProjectileInfo> projectileArray = ProjectileTracker.m_localProjectiles;
            if (projectileArray == null || projectileArray.Length <= 0) return;
            for (int index = 0; index < projectileArray.Length; index++)
            {
                SlingshotProjectile projectileInstance = projectileArray[index].projectileInstance;
                if (projectileInstance == null || !projectileInstance.gameObject.activeSelf) continue;

                Transform projectile = projectileInstance.transform;
                Vector3 projectilePosition = projectile.position;
                foreach (VRRig rig in Players.ActiveRigs)
                {
                    if (rig.IsLocal() || !(rig.Distance(projectilePosition) < 0.5f))
                        continue;

                    projectile.position = rig.headMesh.transform.position;
                    projectilePosition = projectile.position;
                }
            }
        }

        public static void StartAllRaces()
        {
            foreach (RacingManager.Race race in ManagerRegistry.RacingManager.races)
            {
                if (race.racingState == RacingManager.RacingState.Inactive)
                    race.Button_StartRace(5);
            }
        }

        public static void AngryBirdsSounds()
        {
            if (!dynamicSounds) return;
            Slingshot slingshot = References.LocalRig.GetSlingshot() as Slingshot;

            if (!slingshot) return;

            if (slingshot.InDrawingState() && !lastDrawing)
                LoadServerSound("Audio/Mods/Fun/AngryBirds/drawing.ogg", clip => SharedSounds.Play(clip, buttonClickVolume / 10f, SharedSounds.AngryBirds));

            lastDrawing = slingshot.InDrawingState();
        }

        public static void SlingshotSelf(bool active = true)
        {
            try
            {
                References.LocalRig.SetActiveTransferrableObjectIndex(0, active ? References.LocalRig.GetSlingshot().objectIndex : -1);
                References.LocalRig.myBodyDockPositions.RefreshTransferrableItems();
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }
        public static IEnumerator ReturnRig()
        {
            yield return new WaitForSeconds(0.2f);
            References.LocalRig.enabled = true;
            BugCoroutine = null;
        }
        public static void EverythingSpam()
        {
            ThrowableBug bugObject = GetBugObject("Floating Bug Holdable");

            if ((!bugObject.IsMyItem() || (bugObject.currentState != TransferrableObject.PositionState.Dropped && bugObject.currentState != TransferrableObject.PositionState.None)) && bugObject.GetComponent<ClampPosition>() != null)
                Object.Destroy(bugObject.GetComponent<ClampPosition>());

            ThrowableBug fireflyObject = GetBugObject("Firefly");

            if ((!fireflyObject.IsMyItem() || (fireflyObject.currentState != TransferrableObject.PositionState.Dropped && fireflyObject.currentState != TransferrableObject.PositionState.None)) && fireflyObject.GetComponent<ClampPosition>() != null)
                Object.Destroy(fireflyObject.GetComponent<ClampPosition>());

            ThrowableBug bug = GetBug("Floating Bug Holdable");
            ThrowableBug firefly = bug != null ? GetBug("Firefly") : bug;

            if (rightGrab && Time.time > everythingSpamDelay)
            {
                everythingSpamDelay = Time.time + 0.0625f;

                objectIndex++;
                objectIndex %= 8;

                switch (objectIndex)
                {
                    case 0:
                        {
                            ThrowableBug targetBug = bug;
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

                            bugSpamObject.transform.position = References.RightHand.position + GetGunDirection(References.RightHand) * 0.5f;
                            bugSpamObject.transform.rotation = References.RightHand.rotation;

                            Rigidbody rigidbody = bugSpamObject.AddComponent<Rigidbody>();
                            rigidbody.linearVelocity = GetGunDirection(References.RightHand) * ShootStrength;
                            rigidbody.angularVelocity = RandomVector3(100f);

                            rigidbody.useGravity = !Manager.GetIndex("Zero Gravity Bugs").enabled;

                            targetBug.gameObject.GetOrAddComponent<ClampPosition>().targetTransform = bugSpamObject.transform;

                            bugSpamObject.AddComponent<DestroyOnRest>();
                            Object.Destroy(bugSpamObject, 30f);
                            break;
                        }
                    case 1:
                        {
                            ThrowableBug targetBug = firefly;
                            GameObject bugSpamObject = new GameObject("iiMenu_FireflySpamObject");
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

                            bugSpamObject.transform.position = References.RightHand.position + GetGunDirection(References.RightHand) * 0.5f;
                            bugSpamObject.transform.rotation = References.RightHand.rotation;

                            Rigidbody rigidbody = bugSpamObject.AddComponent<Rigidbody>();
                            rigidbody.linearVelocity = GetGunDirection(References.RightHand) * ShootStrength;
                            rigidbody.angularVelocity = RandomVector3(100f);

                            rigidbody.useGravity = !Manager.GetIndex("Zero Gravity Bugs").enabled;

                            targetBug.gameObject.GetOrAddComponent<ClampPosition>().targetTransform = bugSpamObject.transform;

                            bugSpamObject.AddComponent<DestroyOnRest>();
                            Object.Destroy(bugSpamObject, 30f);
                            break;
                        }
                    case 2:
                        {
                            if (!Networking.InRoom)
                                break;

                            LckSocialCamera camera = LckCamera.GetSocialCamera(false);
                            if (camera == null)
                                break;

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

                            iiMenu.Libraries.Holdables.LckCamera.Drive(camera, true);

                            camera.gameObject.GetOrAddComponent<ClampPosition>().targetTransform = cameraSpamObject.transform;

                            cameraSpamObject.AddComponent<DestroyOnRest>();
                            Object.Destroy(cameraSpamObject, 30f);
                            break;
                        }
                    case 3:
                        {
                            if (!Networking.InRoom)
                                break;

                            LckSocialCamera camera = LckCamera.GetSocialCamera(true);
                            if (camera == null)
                                break;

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

                            iiMenu.Libraries.Holdables.LckCamera.Drive(camera, true);

                            camera.gameObject.GetOrAddComponent<ClampPosition>().targetTransform = cameraSpamObject.transform;

                            cameraSpamObject.AddComponent<DestroyOnRest>();
                            Object.Destroy(cameraSpamObject, 30f);
                            break;
                        }
                    case 4:
                    case 5:
                        DropBoard(References.RightHand.position, References.RightHand.rotation, GetGunDirection(References.RightHand) * ShootStrength, Vector3.zero, RandomColor());
                        break;
                    case 6:
                        Projectile.SendProjectile(ThrowableProjectiles.GetAll()[Random.Range(0, ThrowableProjectiles.GetAll().Count)], References.RightHand.position, GetGunDirection(References.RightHand) * ShootStrength, RandomColor());
                        break;
                    case 7:
                        Projectile.SendProjectile(ThrowableProjectiles.GetGrowingSnowballProjectileEntry(), References.RightHand.position, GetGunDirection(References.RightHand) * ShootStrength);
                        break;
                }
            }
        }

        public static void DisableEverythingSpam()
        {
            DisableBugSpam();
            DisableCameraSpam();
        }

        public static void FireSoundSpam()
        {
            if (rightTrigger > 0.5f)
                EquipCosmetic("LBALH.");
        }

        public static void BubblerGun(int index, Quaternion handRotation, float handOffset = 0.5f)
        {
            GunLibrary.Point(NewPointer =>
            {
                DisableThrowableCoroutine = Coroutines.instance.StartCoroutine(DisableThrowable(index));
                TransferrableObject transferrableObject = References.LocalRig.myBodyDockPositions.allObjects[index];

                if (!CosmeticsOwned.Contains(transferrableObject.gameObject.name))
                {
                    References.LocalRig.enabled = false;
                    References.LocalRig.transform.position = TryOnRoom.transform.position;
                }

                if (!transferrableObject.gameObject.activeSelf)
                {
                    References.LocalRig.SetActiveTransferrableObjectIndex(1, index);
                    transferrableObject.gameObject.SetActive(true);
                }

                transferrableObject.storedZone = BodyDockPositions.DropPositions.RightArm;
                transferrableObject.currentState = TransferrableObject.PositionState.InRightHand;

                References.LocalRig.enabled = false;
                References.LocalRig.transform.position = NewPointer.transform.position - Vector3.up * 0.5f;

                References.LocalRig.rightHand.rigTarget.transform.position = NewPointer.transform.position + Vector3.up * handOffset;
                References.LocalRig.rightHand.rigTarget.transform.rotation = handRotation;

                References.LocalRig.rightIndex.calcT = 1f;
                References.LocalRig.rightMiddle.calcT = 1f;

                References.LocalRig.rightIndex.LerpFinger(1f, false);
                References.LocalRig.rightMiddle.LerpFinger(1f, false);
            }, new GunLibrary.GunSettings { onIdle = () => { References.LocalRig.enabled = true; }, layerMask = References.Player.locomotionEnabledLayers });
        }

        public static void WhiteColorTarget(VRRig rig)
        {
            int index = 629;
            DisableThrowableCoroutine = Coroutines.instance.StartCoroutine(DisableThrowable(index));
            TransferrableObject transferrableObject = References.LocalRig.myBodyDockPositions.allObjects[index];

            if (!CosmeticsOwned.Contains(transferrableObject.gameObject.name))
            {
                References.LocalRig.enabled = false;
                References.LocalRig.transform.position = TryOnRoom.transform.position;
            }

            if (!transferrableObject.gameObject.activeSelf)
            {
                References.LocalRig.SetActiveTransferrableObjectIndex(1, index);
                transferrableObject.gameObject.SetActive(true);
            }

            transferrableObject.storedZone = BodyDockPositions.DropPositions.RightArm;
            transferrableObject.currentState = TransferrableObject.PositionState.InRightHand;

            References.LocalRig.enabled = false;
            References.LocalRig.transform.position = rig.transform.position - Vector3.up;

            References.LocalRig.rightHand.rigTarget.transform.position = rig.transform.position;
            References.LocalRig.rightHand.rigTarget.transform.rotation = RandomQuaternion();

            References.LocalRig.rightIndex.calcT = 1f;
            References.LocalRig.rightMiddle.calcT = 1f;

            References.LocalRig.rightIndex.LerpFinger(1f, false);
            References.LocalRig.rightMiddle.LerpFinger(1f, false);
        }

        public static void WhiteColorGun()
        {
            GunLibrary.Aim(GunData =>
            {
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                    WhiteColorTarget(lockTarget);

                if (GetGunInput(true))
                {
                    VRRig gunTarget = Ray.collider?.GetComponentInParent<VRRig>();
                    if (gunTarget && !gunTarget.IsLocal())
                    {
                        gunLocked = true;
                        lockTarget = gunTarget;
                    }
                }
            }, new GunLibrary.GunSettings
            {
                onIdle = () =>
                {
                    if (gunLocked)
                    {
                        gunLocked = false;
                        References.LocalRig.enabled = true;
                    }
                }
            });
        }

        public static void BlackColorTarget(VRRig rig) =>
            SendThrowableProjectile(600, rig.transform.position, Vector3.zero, Quaternion.identity);

        public static void BlackColorGun()
        {
            GunLibrary.Aim(GunData =>
            {
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                    BlackColorTarget(lockTarget);

                if (GetGunInput(true))
                {
                    VRRig gunTarget = Ray.collider?.GetComponentInParent<VRRig>();
                    if (gunTarget && !gunTarget.IsLocal())
                    {
                        gunLocked = true;
                        lockTarget = gunTarget;
                    }
                }
            }, new GunLibrary.GunSettings
            {
                onIdle = () =>
                {
                    if (gunLocked)
                    {
                        gunLocked = false;
                        References.LocalRig.enabled = true;
                    }
                }
            });
        }

        public static void ChickenTarget(VRRig rig)
        {
            int index = 651;
            DisableThrowableCoroutine = Coroutines.instance.StartCoroutine(DisableThrowable(index));
            TransferrableObject transferrableObject = References.LocalRig.myBodyDockPositions.allObjects[index];

            if (!CosmeticsOwned.Contains(transferrableObject.gameObject.name))
            {
                References.LocalRig.enabled = false;
                References.LocalRig.transform.position = TryOnRoom.transform.position;
            }

            if (!transferrableObject.gameObject.activeSelf)
                EquipCosmetic("LMAQL.");

            transferrableObject.storedZone = BodyDockPositions.DropPositions.RightBack;
            transferrableObject.currentState = TransferrableObject.PositionState.InRightHand;

            References.LocalRig.enabled = false;
            References.LocalRig.transform.position = rig.transform.position;

            References.LocalRig.rightHand.rigTarget.transform.position = rig.transform.position + Vector3.up * (Time.time * 5f % 1f - 0.5f);
            References.LocalRig.rightHand.rigTarget.transform.rotation = Quaternion.identity;

            References.LocalRig.rightIndex.calcT = 1f;
            References.LocalRig.rightMiddle.calcT = 1f;

            References.LocalRig.rightIndex.LerpFinger(1f, false);
            References.LocalRig.rightMiddle.LerpFinger(1f, false);
        }

        public static void ChickenGun()
        {
            GunLibrary.Aim(GunData =>
            {
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                    ChickenTarget(lockTarget);

                if (GetGunInput(true))
                {
                    VRRig gunTarget = Ray.collider?.GetComponentInParent<VRRig>();
                    if (gunTarget && !gunTarget.IsLocal())
                    {
                        gunLocked = true;
                        lockTarget = gunTarget;
                    }
                }
            }, new GunLibrary.GunSettings
            {
                onIdle = () =>
                {
                    if (gunLocked)
                    {
                        gunLocked = false;
                        References.LocalRig.enabled = true;
                    }
                }
            });
        }

        public static IEnumerator DrawSmallDelay(Vector3 position)
        {
            GameObject Temporary = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Temporary.transform.localScale = new Vector3(0.4f, 0.4f, 0.4f);
            Temporary.transform.position = position;
            Object.Destroy(Temporary.GetComponent<Collider>());
            yield return new WaitForSeconds(0.5f);
            CreatePiece(pieceIdSet, Temporary.transform.position, RandomQuaternion(), 0, null, true);
            Object.Destroy(Temporary);
            Security.RPCProtection();
        }
        public static IEnumerator FireShotgun()
        {
            if (!Networking.IsMasterClient)
            {
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
                yield break;
            }

            isFiring = true;

            if (!File.Exists($"{PluginInfo.BaseDirectory}/shotgun.wav"))
                LoadServerSound("Audio/Mods/Fun/shotgun.ogg");

            Fun.PlayAudio("shotgun.wav");

            BuilderPiece bullet = null;

            yield return CreateGetPiece(1925587737, piece => bullet = piece);
            while (bullet == null)
                yield return null;

            GrabPiece(bullet, true, Vector3.zero, Quaternion.identity);
            yield return null;
            DropPiece(bullet, Controllers.GetTrueRightHand().position + Controllers.GetTrueRightHand().forward * 0.65f + Controllers.GetTrueRightHand().right * 0.03f + Controllers.GetTrueRightHand().up * 0.05f, Controllers.GetTrueRightHand().rotation, Controllers.GetTrueRightHand().forward * 19.9f, Vector3.zero);
            yield return null;
        }

        public static void AtticSizeToggle()
        {
            if (rightTrigger > 0.5f)
                References.LocalRig.sizeManager.currentSizeLayerMaskValue = 13;

            if (rightGrab)
                References.LocalRig.sizeManager.currentSizeLayerMaskValue = 2;
        }

        public static void ApplyCycleDelay(int index)
        {
            cycleSpeedIndex = index;
            nameCycleDebounce = index / 2f;
        }

        public static void ApplyColorDelay(int index)
        {
            colorDelayIndex = index;
            colorChangeDebounce = index / 100f;
        }

        public static void GoldenNameTag(bool isGolden)
        {
            References.LocalRig.ShowGoldNameTag = isGolden;
            References.LocalRig.playerText1.color = References.LocalRig.ShowGoldNameTag ? SubscriptionManager.SUBSCRIBER_NAME_COLOR : Color.white;
        }

        public static void FlashNameTag() =>
            GoldenNameTag((Time.time % 0.2f) > 0.1f);

        public static void DisableMiningCooldown(bool enabled)
        {
            Voxel_Pickaxe pickaxe = References.LocalRig.transform.Find("rig/hand.R/VIMVoxelPickaxe").GetComponent<Voxel_Pickaxe>();
            if (pickaxe)
                pickaxe.hitCooldown = enabled ? 0 : 0.5f;
        }

        public static void StationaryMining(bool enabled)
        {
            Voxel_Pickaxe pickaxe = References.LocalRig.transform.Find("rig/hand.R/VIMVoxelPickaxe").GetComponent<Voxel_Pickaxe>();
            if (pickaxe)
            {
                pickaxe.minHitSpeed = enabled ? 0 : 1;
                pickaxe.minMineSpeed = enabled ? 0 : 5;
            }
        }

        public static void NameCycle(string[] names)
        {
            if (names == null || names.Length == 0)
                return;

            if (Time.time > nameCycleDelay)
            {
                nameCycleIndex++;
                if (nameCycleIndex > names.Length - 1)
                    nameCycleIndex = 0;

                ChangeName(names[nameCycleIndex]);
                nameCycleDelay = Time.time + nameCycleDebounce;
            }
        }

        private static string[] textCycleNames = Array.Empty<string>();
        private static bool textCycleHolding;
        public static bool textCycleLyrics;
        private static string TextCyclePath => $"{PluginInfo.BaseDirectory}/iiMenu_TextCycle.txt";

        public static void EnableTextCycle(string moduleName)
        {
            textCycleNames = SplitTextCycle(File.Exists(TextCyclePath) ? File.ReadAllText(TextCyclePath) : "YOUR TEXT HERE");
            nameCycleIndex = -1;

            if (textCycleLyrics)
            {
                Lyrics.Enable(moduleName);
                return;
            }

            if (!Manager.enabledDirectly)
                return;

            string[] previous = textCycleNames;
            textCycleNames = Array.Empty<string>();

            Frontend.Prompts.Prompt("What names should it cycle through? Separate them with spaces.", true, ("Done", () =>
            {
                textCycleNames = SplitTextCycle(Frontend.Keyboard.keyboardInput);
                if (textCycleNames.Length == 0)
                    textCycleNames = previous;
                else
                    File.WriteAllText(TextCyclePath, string.Join(" ", textCycleNames));
            }
            ), ("Cancel", () =>
            {
                textCycleNames = previous;
                Manager.Toggle(moduleName);
            }));
        }

        private static string[] SplitTextCycle(string text) =>
            text.ToUpper().Split(new[] { ' ', ',', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(word => word.Length > 12 ? word[..12] : word)
                .ToArray();

        // Where our chest, and the name on it, sits right in front of their eyes
        private static (Vector3 Position, Quaternion Rotation) InFrontOfFace(VRRig target)
        {
            Transform head = target.headMesh.transform;
            Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
            return (head.position + forward * 0.5f + Vector3.up * 0.15f, Quaternion.LookRotation(-forward));
        }

        private static void StepTextCycle()
        {
            if (textCycleLyrics)
                Lyrics.CycleName();
            else
                NameCycle(textCycleNames);
        }

        public static void TextCycleGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                textCycleHolding = true;
                StepTextCycle();
                References.LocalRig.enabled = false;

                // Changing name teleports us to a wardrobe for a moment so it applies right away
                if (LocalPlayer.ChangingColor)
                    return;

                var (position, rotation) = InFrontOfFace(gunTarget);
                References.LocalRig.transform.SetPositionAndRotation(position, rotation);
            }, new GunLibrary.GunSettings { locks = true, onIdle = StopTextCycleGun });
        }

        public static void StopTextCycleGun()
        {
            if (!textCycleHolding)
                return;

            textCycleHolding = false;
            References.LocalRig.enabled = true;
        }

        public static void TextCycleAll()
        {
            if (!Networking.InRoom)
                return;

            StepTextCycle();

            ViewSerialization.OverrideSerialization = () =>
            {
                MassSerialize(true, new[] { References.LocalRig.GetPhotonView() });

                if (LocalPlayer.ChangingColor)
                    return false;

                Transform rig = References.LocalRig.transform;
                Vector3 archivePosition = rig.position;
                Quaternion archiveRotation = rig.rotation;

                foreach (NetPlayer player in ManagerRegistry.NetworkSystem.PlayerListOthers)
                {
                    VRRig targetRig = GetVRRigFromPlayer(player);
                    if (targetRig == null)
                        continue;

                    var (position, rotation) = InFrontOfFace(targetRig);
                    rig.SetPositionAndRotation(position, rotation);
                    SendSerialize(References.LocalRig.GetPhotonView(), new RaiseEventOptions { TargetActors = new[] { player.ActorNumber } });
                }

                Security.RPCProtection();
                rig.SetPositionAndRotation(archivePosition, archiveRotation);

                return false;
            };
        }

        public static void DisableTextCycleAll()
        {
            ViewSerialization.OverrideSerialization = null;
            if (textCycleLyrics)
                Lyrics.Release();
        }

        public static void RandomNameCycle()
        {
            if (Time.time > nameCycleDelay)
            {
                ChangeName(RandomString(8));
                nameCycleDelay = Time.time + nameCycleDebounce;
            }
        }
        public static void EnableCustomNameCycle()
        {
            string path = $"{PluginInfo.BaseDirectory}/iiMenu_CustomNameCycle.txt";
            if (!File.Exists(path))
                File.WriteAllText(path, "YOUR\nTEXT\nHERE");

            string[] saved = SplitNames(File.ReadAllText(path), '\n');
            nameCycleIndex = -1;

            if (!Manager.enabledDirectly)
            {
                names = saved;
                return;
            }

            names = Array.Empty<string>();
            Frontend.Prompts.Prompt("Would you like to change the words it cycles through?", ("Yes", () =>
                Frontend.Prompts.Prompt("What words should it cycle through? Separate them with spaces, or with commas to use more than one word at a time.", true, ("Done", () =>
                {
                    string input = Frontend.Keyboard.keyboardInput.ToUpper();
                    names = SplitNames(input, input.Contains(",") ? ',' : ' ').Select(word => word.Length > 12 ? word[..12] : word).ToArray();
                    if (names.Length == 0)
                        names = saved;
                    else
                        File.WriteAllText(path, string.Join("\n", names));
                }
                ), ("Cancel", () => names = saved))
            ), ("No", () => names = saved));
        }

        private static string[] SplitNames(string text, char separator) =>
            text.Split(separator).Select(word => word.Trim()).Where(word => word.Length > 0).ToArray();

        private static void KeepName(string newName)
        {
            if (References.Computer.currentName != newName || References.Computer.savedName != newName || PhotonNetwork.LocalPlayer.NickName != newName)
            {
                ChangeName(newName);
                return;
            }

            References.Computer.SetLocalNameTagText(newName);
            if (!LocalPlayer.ChangingColor)
                ChangeColor(References.LocalRig.playerColor);

            Security.RPCProtection();
        }

        public static void AnimatedName()
        {
            if (!Networking.InRoom)
            {
                KeepName(name);
                return;
            }
            if (string.IsNullOrEmpty(name))
                name = PhotonNetwork.LocalPlayer?.NickName;
            if (string.IsNullOrEmpty(name))
                return;
            int length = Mathf.Clamp((int)Mathf.PingPong(Time.time / 0.25f, name.Length) + 1, 1, name.Length);

            KeepName(name[..length]);
        }

        public static void FlashColor()
        {
            if (Time.time > colorChangerDelay)
            {
                colorChangerDelay = Time.time + colorChangeDebounce;
                strobeColor = !strobeColor;
                ChangeColor(strobeColor ? Color.white : Color.black);
            }
        }

        public static void StrobeColor()
        {
            if (Time.time > colorChangerDelay)
            {
                colorChangerDelay = Time.time + colorChangeDebounce;
                ChangeColor(RandomColor());
            }
        }

        public static void RainbowColor()
        {
            if (Time.time > colorChangerDelay)
            {
                colorChangerDelay = Time.time + colorChangeDebounce;
                float h = Time.frameCount / 180f % 1f;
                ChangeColor(Color.HSVToRGB(h, 1f, 1f));
            }
        }

        public static void HardRainbowColor()
        {
            if (Time.time > colorChangerDelay)
            {
                colorChangerDelay = Time.time + colorChangeDebounce;
                colorChangeType++;
                if (colorChangeType > 3)
                    colorChangeType = 0;

                Color[] colors = {
                    Color.red,
                    Color.green,
                    Color.blue,
                    Color.magenta
                };

                ChangeColor(colors[colorChangeType]);
            }
        }

        private static Material gradientCosmeticMaterial;
        private static readonly Dictionary<Renderer, Material[]> gradientCosmeticOriginals = new Dictionary<Renderer, Material[]>();
        private static readonly List<Renderer> gradientCosmeticBuffer = new List<Renderer>();

        public static void GradientCosmetics()
        {
            if (gradientCosmeticMaterial == null)
                gradientCosmeticMaterial = new Material(FindShader("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color"));

            gradientCosmeticMaterial.color = buttonColors[1].GetCurrentColor();

            VRRig rig = References.LocalRig;
            ApplyGradientCosmetics(rig.cosmetics);
            ApplyGradientCosmetics(rig.overrideCosmetics);
        }

        private static void ApplyGradientCosmetics(List<GameObject> cosmetics)
        {
            foreach (GameObject cosmetic in cosmetics)
            {
                if (cosmetic == null || !cosmetic.activeInHierarchy)
                    continue;

                cosmetic.GetComponentsInChildren(true, gradientCosmeticBuffer);
                foreach (Renderer renderer in gradientCosmeticBuffer)
                {
                    if (!(renderer is MeshRenderer || renderer is SkinnedMeshRenderer) || renderer.sharedMaterial == gradientCosmeticMaterial || renderer.TryGetComponent(out TMPro.TMP_Text _))
                        continue;

                    Material[] originals = renderer.sharedMaterials;
                    gradientCosmeticOriginals[renderer] = originals;
                    renderer.sharedMaterials = Enumerable.Repeat(gradientCosmeticMaterial, originals.Length).ToArray();
                }
            }
        }

        public static void DisableGradientCosmetics()
        {
            foreach (var pair in gradientCosmeticOriginals)
            {
                if (pair.Key != null)
                    pair.Key.sharedMaterials = pair.Value;
            }

            gradientCosmeticOriginals.Clear();
        }

        private static float colorFadeStart = -1f;
        private static Color colorFadeFrom;
        private static Color? colorFadeOriginal;
        private static bool colorFadeReset;

        public static void FadeColorToBlack()
        {
            if (rightJoystickClick && colorFadeOriginal != null)
            {
                colorFadeStart = -1f;
                colorFadeReset = true;
            }
            else if (leftJoystickClick && colorFadeStart < 0f && !colorFadeReset)
            {
                colorFadeStart = Time.time;
                colorFadeFrom = References.LocalRig.playerColor;
                colorFadeOriginal ??= colorFadeFrom;
            }

            if ((colorFadeStart < 0f && !colorFadeReset) || Time.time <= colorChangerDelay)
                return;

            colorChangerDelay = Time.time + colorChangeDebounce;

            if (colorFadeReset)
            {
                ChangeColor(colorFadeOriginal.Value);
                colorFadeOriginal = null;
                colorFadeReset = false;
                return;
            }

            float t = Mathf.Clamp01((Time.time - colorFadeStart) / 2f);
            ChangeColor(Color.Lerp(colorFadeFrom, Color.black, t));

            if (t >= 1f)
                colorFadeStart = -1f;
        }

        public static void StopColorFade()
        {
            colorFadeStart = -1f;
            colorFadeReset = false;
            colorFadeOriginal = null;
        }

        public static void BecomePlayer(string name, Color color)
        {
            ChangeName(name);
            ChangeColor(color);
        }

        public static void BecomeMinigamesKid()
        {
            string[] names = {
                "MINIGAMES",
                "MINIGAMESKID",
                "LITTLETIMMY",
                "TIMMY",
                "SILLYBILLY"
            };
            Color[] colors = {
                Color.cyan,
                Color.green,
                Color.red,
                Color.magenta
            };

            BecomePlayer(names[Random.Range(0, names.Length)], colors[Random.Range(0, colors.Length)]);
        }
        public static void CopyIdentityGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                ChangeName(GetPlayerFromVRRig(gunTarget).NickName);
                ChangeColor(gunTarget.playerColor);
                stealIdentityDelay = Time.time + 0.5f;
            }, new GunLibrary.GunSettings { when = () => Time.time > stealIdentityDelay });
        }
        public static void CopyCosmeticsGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                References.MyRigView?.SendRPC("RPC_UpdateCosmeticsWithTryonPacked", RpcTarget.All, gunTarget.cosmeticSet.ToPackedIDArray(), gunTarget.tryOnSet.ToPackedIDArray(), false);
                stealCosmeticsDelay = Time.time + 0.5f;
            }, new GunLibrary.GunSettings { when = () => Time.time > stealCosmeticsDelay });
        }

        public static void ChangeAccessories()
        {
            if (leftGrab && !lastHitL)
            {
                hat--;
                if (hat < 1)
                    hat = 3;

                switch (hat)
                {
                    case 1:
                        GetObject("Environment Objects/LocalObjects_Prefab/TreeRoom/TreeRoomInteractables/UI/Wardrobe/WardrobeItemButton")
                            .GetComponent<GorillaPressableButton>().ButtonActivationWithHand(false);
                        break;
                    case 2:
                        GetObject("Environment Objects/LocalObjects_Prefab/TreeRoom/TreeRoomInteractables/UI/Wardrobe/WardrobeItemButton (1)")
                            .GetComponent<GorillaPressableButton>().ButtonActivationWithHand(false);
                        break;
                    case 3:
                        GetObject("Environment Objects/LocalObjects_Prefab/TreeRoom/TreeRoomInteractables/UI/Wardrobe/WardrobeItemButton (2)")
                            .GetComponent<GorillaPressableButton>().ButtonActivationWithHand(false);
                        break;
                }
            }
            lastHitL = leftGrab;
            if (rightGrab && !lastHitR)
            {
                hat++;
                if (hat > 3)
                    hat = 1;

                switch (hat)
                {
                    case 1:
                        GetObject("Environment Objects/LocalObjects_Prefab/TreeRoom/TreeRoomInteractables/UI/Wardrobe/WardrobeItemButton").GetComponent<GorillaPressableButton>().ButtonActivationWithHand(false);
                        break;
                    case 2:
                        GetObject("Environment Objects/LocalObjects_Prefab/TreeRoom/TreeRoomInteractables/UI/Wardrobe/WardrobeItemButton (1)").GetComponent<GorillaPressableButton>().ButtonActivationWithHand(false);
                        break;
                    case 3:
                        GetObject("Environment Objects/LocalObjects_Prefab/TreeRoom/TreeRoomInteractables/UI/Wardrobe/WardrobeItemButton (2)").GetComponent<GorillaPressableButton>().ButtonActivationWithHand(false);
                        break;
                }
            }
            lastHitR = rightGrab;
            if (leftPrimary && !lastHitLP)
            {
                GetObject("Environment Objects/LocalObjects_Prefab/TreeRoom/TreeRoomInteractables/UI/Wardrobe/WardrobeLeftButton").GetComponent<WardrobeFunctionButton>().ButtonActivation();
                switch (hat)
                {
                    case 1:
                        GetObject("Environment Objects/LocalObjects_Prefab/TreeRoom/TreeRoomInteractables/UI/Wardrobe/WardrobeItemButton").GetComponent<GorillaPressableButton>().ButtonActivationWithHand(false);
                        break;
                    case 2:
                        GetObject("Environment Objects/LocalObjects_Prefab/TreeRoom/TreeRoomInteractables/UI/Wardrobe/WardrobeItemButton (1)").GetComponent<GorillaPressableButton>().ButtonActivationWithHand(false);
                        break;
                    case 3:
                        GetObject("Environment Objects/LocalObjects_Prefab/TreeRoom/TreeRoomInteractables/UI/Wardrobe/WardrobeItemButton (2)").GetComponent<GorillaPressableButton>().ButtonActivationWithHand(false);
                        break;
                }
            }
            lastHitLP = leftPrimary;

            if (rightPrimary && !lastHitRP)
            {
                GetObject("Environment Objects/LocalObjects_Prefab/TreeRoom/TreeRoomInteractables/UI/Wardrobe/WardrobeRightItem").GetComponent<WardrobeFunctionButton>().ButtonActivation();
                switch (hat)
                {
                    case 1:
                        GetObject("Environment Objects/LocalObjects_Prefab/TreeRoom/TreeRoomInteractables/UI/Wardrobe/WardrobeItemButton").GetComponent<GorillaPressableButton>().ButtonActivationWithHand(false);
                        break;
                    case 2:
                        GetObject("Environment Objects/LocalObjects_Prefab/TreeRoom/TreeRoomInteractables/UI/Wardrobe/WardrobeItemButton (1)").GetComponent<GorillaPressableButton>().ButtonActivationWithHand(false);
                        break;
                    case 3:
                        GetObject("Environment Objects/LocalObjects_Prefab/TreeRoom/TreeRoomInteractables/UI/Wardrobe/WardrobeItemButton (2)").GetComponent<GorillaPressableButton>().ButtonActivationWithHand(false);
                        break;
                }
            }
            lastHitRP = rightPrimary;

            if (rightSecondary && !lastHitRS)
            {
                accessoryType++;
                if (accessoryType > 4)
                    accessoryType = 1;

                switch (accessoryType)
                {
                    case 1:
                        GetObject("Environment Objects/LocalObjects_Prefab/TreeRoom/TreeRoomInteractables/UI/Wardrobe/WardobeHatButton").GetComponent<WardrobeFunctionButton>().ButtonActivation();
                        break;
                    case 2:
                        GetObject("Environment Objects/LocalObjects_Prefab/TreeRoom/TreeRoomInteractables/UI/Wardrobe/WardrobeFaceButton").GetComponent<WardrobeFunctionButton>().ButtonActivation();
                        break;
                    case 3:
                        GetObject("Environment Objects/LocalObjects_Prefab/TreeRoom/TreeRoomInteractables/UI/Wardrobe/WardrobeBadgeButton").GetComponent<WardrobeFunctionButton>().ButtonActivation();
                        break;
                    case 4:
                        GetObject("Environment Objects/LocalObjects_Prefab/TreeRoom/TreeRoomInteractables/UI/Wardrobe/WardrobeHoldableButton").GetComponent<WardrobeFunctionButton>().ButtonActivation();
                        break;
                }
            }
            lastHitRS = rightSecondary;
        }
        public static void StickyHoldables()
        {
            if (Time.time > delayonhold)
            {
                delayonhold = Time.time + 0.1f;
                foreach (TransferrableObject cosmet in GetAllType<TransferrableObject>())
                {
                    if (cosmet.IsMyItem())
                    {
                        if (cosmet.currentState == TransferrableObject.PositionState.OnLeftArm || cosmet.currentState == TransferrableObject.PositionState.OnLeftShoulder)
                            cosmet.currentState = TransferrableObject.PositionState.InLeftHand;
                        if (cosmet.currentState == TransferrableObject.PositionState.OnRightArm || cosmet.currentState == TransferrableObject.PositionState.OnRightShoulder || cosmet.currentState == TransferrableObject.PositionState.OnChest)
                            cosmet.currentState = TransferrableObject.PositionState.InRightHand;
                    }
                }
            }
        }

        public static void SpazHoldables()
        {
            if (Time.time > delayonhold)
            {
                delayonhold = Time.time + 0.1f;
                foreach (TransferrableObject cosmet in GetAllType<TransferrableObject>())
                {
                    if (cosmet.IsMyItem())
                    {
                        cosmet.currentState = (TransferrableObject.PositionState)((int)cosmet.currentState * 2);
                        if ((int)cosmet.currentState > 128)
                            cosmet.currentState = TransferrableObject.PositionState.OnLeftArm;
                    }
                }
            }
        }

        public static void RemoveCosmeticBrowser()
        {
            pageNumber = rememberdirectory;
            Manager.CurrentCategoryName = "Fun Mods";
        }

        public static void AutoLoadCosmetics()
        {
            CosmeticRequests.enabled = true;
            CosmeticRequests.currentCoroutine ??= Coroutines.instance.StartCoroutine(CosmeticRequests.LoadCosmetics());
            TryOnRoom.GetComponent<CosmeticBoundaryTrigger>().enabled = false;
        }

        public static void NoAutoLoadCosmetics()
        {
            TryOnRoom.GetComponent<CosmeticBoundaryTrigger>().enabled = true;
            CosmeticRequests.enabled = false;
        }
        public static void CopyIDGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                idgundelay = Time.time + 0.5f;
                string id = GetPlayerFromVRRig(gunTarget).UserId;
                Notifications.SendFormat("green", "SUCCESS", "" + id, 5000);
                GUIUtility.systemCopyBuffer = id;
            }, new GunLibrary.GunSettings { when = () => Time.time > idgundelay });
        }

        public static void CopyIDAura()
        {
            if (!Networking.InRoom) return;
            List<VRRig> nearbyPlayers = new List<VRRig>();

            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                if (Vector3.Distance(vrrig.transform.position, References.LocalRig.transform.position) < 4 && !vrrig.IsLocal())
                    nearbyPlayers.Add(vrrig);
                else if (nearbyPlayers.Contains(vrrig))
                    nearbyPlayers.Remove(vrrig);
            }

            if (nearbyPlayers.Count > 0)
            {
                foreach (var id in nearbyPlayers.Select(nearbyPlayer => GetPlayerFromVRRig(nearbyPlayer).UserId))
                {
                    Notifications.SendFormat("green", "SUCCESS", "" + id, 5000);
                    GUIUtility.systemCopyBuffer = id;
                }
            }
        }

        public static void CopyIDOnTouch()
        {
            if (!Networking.InRoom) return;

            List<VRRig> touchedPlayers = new List<VRRig>();

            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (!rig.IsLocal())
                {
                    if (rig.IsBeingTouched())
                    {
                        touchedPlayers.Add(rig);
                    }
                }
            }

            if (touchedPlayers.Count > 0)
            {
                foreach (var id in touchedPlayers.Select(rig => rig.GetPlayer().UserId))
                {
                    Notifications.SendFormat("green", "SUCCESS", "" + id, 5000);
                    GUIUtility.systemCopyBuffer = id;
                }
            }
        }

        public static void CopyIDAll()
        {
            foreach (var id in Players.ActiveRigs.Select(vrrig => GetPlayerFromVRRig(vrrig).UserId))
            {
                Notifications.SendFormat("green", "SUCCESS", "" + id, 5000);
                GUIUtility.systemCopyBuffer = id;
            }
        }

        public static void CopySelfID()
        {
            string id = PhotonNetwork.LocalPlayer.UserId;
            Notifications.SendFormat("green", "SUCCESS", "" + id, 5000);
            GUIUtility.systemCopyBuffer = id;
        }

        public static void NarrateIDGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                idgundelay = Time.time + 0.5f;
                SpeakText("Name: " + GetPlayerFromVRRig(gunTarget).NickName + ". I D: " + string.Join(" ", GetPlayerFromVRRig(gunTarget).UserId));
            }, new GunLibrary.GunSettings { when = () => Time.time > idgundelay });
        }

        public static void NarrateIDAll()
        {
            string ids = "";
            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                if (!vrrig.isLocal)
                    ids += "Name: " + GetPlayerFromVRRig(vrrig).NickName + ". I D: " + string.Join(" ", GetPlayerFromVRRig(vrrig).UserId) + ". ";
            }
            SpeakText(ids);
        }
        public static void NarrateIDAura()
        {
            if (!Networking.InRoom) return;
            List<VRRig> nearbyPlayers = new List<VRRig>();

            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                if (Vector3.Distance(vrrig.transform.position, References.LocalRig.transform.position) < 4 && !vrrig.IsLocal())
                    nearbyPlayers.Add(vrrig);
                else if (nearbyPlayers.Contains(vrrig))
                    nearbyPlayers.Remove(vrrig);
            }

            if (nearbyPlayers.Count > 0 && Time.time > allNarrationDelay)
            {
                allNarrationDelay = Time.time + 10f;

                string ids = "";
                foreach (VRRig vrrig in nearbyPlayers)
                    ids += "Name: " + GetPlayerFromVRRig(vrrig).NickName + ". I D: " + string.Join(" ", GetPlayerFromVRRig(vrrig).UserId) + ". ";
                SpeakText(ids);
            }
        }

        public static void NarrateIDOnTouch()
        {
            if (!Networking.InRoom) return;

            List<VRRig> touchedPlayers = new List<VRRig>();

            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (!rig.IsLocal())
                {
                    if (rig.IsBeingTouched())
                    {
                        touchedPlayers.Add(rig);
                    }
                }
            }

            if (touchedPlayers.Count > 0 && Time.time > allNarrationDelay)
            {
                allNarrationDelay = Time.time + 10f;

                string ids = "";
                foreach (VRRig vrrig in touchedPlayers)
                    ids += "Name: " + GetPlayerFromVRRig(vrrig).NickName + ". I D: " + string.Join(" ", GetPlayerFromVRRig(vrrig).UserId) + ". ";
                SpeakText(ids);
            }
        }

        public static void NarrateSelfID() =>
            SpeakText("Name: " + PhotonNetwork.LocalPlayer.NickName + ". I D: " + string.Join(" ", PhotonNetwork.LocalPlayer.UserId));

        public static void NarrateFakeDoxxGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                idgundelay = Time.time + 0.5f;
                SpeakText("Name: " + GetPlayerFromVRRig(gunTarget).NickName + ". I P  ADD DRESS: " + string.Join(" ", $"{Random.Range(1, 255)}.{Random.Range(1, 255)}.{Random.Range(1, 255)}"));
            }, new GunLibrary.GunSettings { when = () => Time.time > idgundelay });
        }

        public static void NarrateFakeDoxxAll()
        {
            string ids = "";
            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                if (!vrrig.isLocal)
                    ids += "Name: " + GetPlayerFromVRRig(vrrig).NickName + ". I P  ADD DRESS: " + string.Join(" ", $"{Random.Range(1, 255)}.{Random.Range(1, 255)}.{Random.Range(1, 255)}") + ". ";
            }
            SpeakText(ids);
        }

        public static void NarrateFakeDoxxAura()
        {
            if (!Networking.InRoom) return;
            List<VRRig> nearbyPlayers = new List<VRRig>();

            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                if (Vector3.Distance(vrrig.transform.position, References.LocalRig.transform.position) < 4 && !vrrig.IsLocal())
                    nearbyPlayers.Add(vrrig);
                else if (nearbyPlayers.Contains(vrrig))
                    nearbyPlayers.Remove(vrrig);
            }

            if (nearbyPlayers.Count > 0 && Time.time > allNarrationDelay)
            {
                allNarrationDelay = Time.time + 10f;

                string ids = "";
                foreach (VRRig vrrig in nearbyPlayers)
                    ids += "Name: " + GetPlayerFromVRRig(vrrig).NickName + ". I P  ADD DRESS: " + string.Join(" ", $"{Random.Range(1, 255)}.{Random.Range(1, 255)}.{Random.Range(1, 255)}") + ". ";
                SpeakText(ids);
            }
        }

        public static void NarrateFakeDoxxOnTouch()
        {
            if (!Networking.InRoom) return;

            List<VRRig> touchedPlayers = new List<VRRig>();

            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (!rig.IsLocal())
                {
                    if (rig.IsBeingTouched())
                    {
                        touchedPlayers.Add(rig);
                    }
                }
            }

            if (touchedPlayers.Count > 0 && Time.time > allNarrationDelay)
            {
                allNarrationDelay = Time.time + 10f;

                string ids = "";
                foreach (VRRig vrrig in touchedPlayers)
                    ids += "Name: " + GetPlayerFromVRRig(vrrig).NickName + ". I P  ADD DRESS: " + string.Join(" ", $"{Random.Range(1, 255)}.{Random.Range(1, 255)}.{Random.Range(1, 255)}") + ". ";
                SpeakText(ids);
            }
        }

        public static void NarrateFakeDoxxSelf() =>
            SpeakText("Name: " + PhotonNetwork.LocalPlayer.NickName + ". I P  ADD DRESS: " + string.Join(" ", $"{Random.Range(1, 255)}.{Random.Range(1, 255)}.{Random.Range(1, 255)}"));
        public static void CopyCreationDateSelf()
        {
            string date = GetCreationDate(PhotonNetwork.LocalPlayer.UserId, CopyCreationDate);
            if (date != "Loading...")
                CopyCreationDate(date);
        }

        public static void CopyCreationDateGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                creationDateDelay = Time.time + 0.5f;

                string date = GetCreationDate(GetPlayerFromVRRig(gunTarget).UserId, CopyCreationDate);
                if (date != "Loading...")
                    CopyCreationDate(date);
            }, new GunLibrary.GunSettings { when = () => Time.time > creationDateDelay });
        }

        public static void CopyCreationDateAura()
        {
            if (!Networking.InRoom) return;
            List<VRRig> nearbyPlayers = new List<VRRig>();

            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                if (Vector3.Distance(vrrig.transform.position, References.LocalRig.transform.position) < 4 && !vrrig.IsLocal())
                    nearbyPlayers.Add(vrrig);
                else if (nearbyPlayers.Contains(vrrig))
                    nearbyPlayers.Remove(vrrig);
            }

            if (nearbyPlayers.Count <= 0) return;
            foreach (var date in nearbyPlayers.Select(nearbyPlayer => GetCreationDate(GetPlayerFromVRRig(nearbyPlayer).UserId, CopyCreationDate)).Where(date => date != "Loading..."))
                CopyCreationDate(date);
        }

        public static void CopyCreationDateOnTouch()
        {
            if (!Networking.InRoom) return;

            List<VRRig> touchedPlayers = new List<VRRig>();

            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (!rig.IsLocal())
                {
                    if (rig.IsBeingTouched())
                    {
                        touchedPlayers.Add(rig);
                    }
                }
            }

            if (touchedPlayers.Count > 0)
            {
                foreach (var date in touchedPlayers.Select(rig => GetCreationDate(rig.GetPlayer().UserId, CopyCreationDate)).Where(date => date != "Loading..."))
                    CopyCreationDate(date);
            }
        }

        public static void CopyCreationDateAll()
        {
            foreach (var date in Players.ActiveRigs.Select(vrrig => GetCreationDate(GetPlayerFromVRRig(vrrig).UserId, CopyCreationDate)).Where(date => date != "Loading..."))
            {
                CopyCreationDate(date);
            }
        }

        public static void CopyCreationDate(string date)
        {
            if (date == "Error") return;

            Notifications.SendFormat("green", "SUCCESS", "" + date, 5000);
            GUIUtility.systemCopyBuffer = date;
        }

        public static void SpeakCreationDate(string date)
        {
            if (date == "Error") return;
            SpeakText(date);
        }

        public static void NarrateCreationDateSelf()
        {
            string date = GetCreationDate(PhotonNetwork.LocalPlayer.UserId, SpeakCreationDate);
            if (date != "Loading...")
                SpeakCreationDate(date);
        }

        public static void NarrateCreationDateAll()
        {
            foreach (var date in Players.ActiveRigs.Select(vrrig => GetCreationDate(GetPlayerFromVRRig(vrrig).UserId, SpeakCreationDate)).Where(date => date != "Loading..."))
                SpeakCreationDate(date);
        }

        public static void NarrateCreationDateAura()
        {
            if (!Networking.InRoom) return;
            List<VRRig> nearbyPlayers = new List<VRRig>();

            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                if (Vector3.Distance(vrrig.transform.position, References.LocalRig.transform.position) < 4 && !vrrig.IsLocal())
                    nearbyPlayers.Add(vrrig);
                else if (nearbyPlayers.Contains(vrrig))
                    nearbyPlayers.Remove(vrrig);
            }

            if (nearbyPlayers.Count <= 0 || Time.time < allNarrationDelay) return;
            allNarrationDelay = Time.time + 10f;

            foreach (var date in nearbyPlayers.Select(nearbyPlayer => GetCreationDate(GetPlayerFromVRRig(nearbyPlayer).UserId, SpeakCreationDate)).Where(date => date != "Loading..."))
                SpeakCreationDate(date);
        }

        public static void NarrateCreationDateOnTouch()
        {
            if (!Networking.InRoom) return;

            List<VRRig> touchedPlayers = Players.ActiveRigs.Where(rig => !rig.IsLocal()).Where(rig => rig.IsBeingTouched()).ToList();

            if (touchedPlayers.Count <= 0 || Time.time < allNarrationDelay) return;
            allNarrationDelay = Time.time + 10f;

            foreach (var date in touchedPlayers.Select(rig => GetCreationDate(rig.GetPlayer().UserId, SpeakCreationDate)).Where(date => date != "Loading..."))
                SpeakCreationDate(date);
        }

        public static void NarrateCreationDateGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                creationDateDelay = Time.time + 0.5f;

                string date = GetCreationDate(GetPlayerFromVRRig(gunTarget).UserId, SpeakCreationDate);
                if (date != "Loading...")
                    SpeakCreationDate(date);
            }, new GunLibrary.GunSettings { when = () => Time.time > creationDateDelay });
        }

        public static void GrabPlayerInfo()
        {
            string text = "Room: " + PhotonNetwork.CurrentRoom.Name;
            foreach (Player player in PhotonNetwork.PlayerList)
            {
                float r = 0f;
                float g = 0f;
                float b = 0f;
                string cosmetics = "";
                try
                {
                    VRRig plr = GetVRRigFromPlayer(player);
                    r = plr.playerColor.r * 255;
                    g = plr.playerColor.g * 255;
                    b = plr.playerColor.b * 255;
                    cosmetics = plr.Cosmetics();
                }
                catch { Logs.Log("Failed to log colors, rig most likely nonexistent"); }
                try
                {
                    text += "\n====================================\n";
                    text += string.Concat("Player Name: \"", player.NickName, "\", Player ID: \"", player.UserId, "\", Player Color: (R: ", r.ToString(), ", G: ", g.ToString(), ", B: ", b.ToString(), "), Cosmetics: ", cosmetics);
                }
                catch { Logs.Log("Failed to log player"); }
            }
            text += "\n====================================\n";
            text += PluginInfo.GeneratedFileFooter;
            string fileName = $"{PluginInfo.BaseDirectory}/PlayerInfo/" + PhotonNetwork.CurrentRoom.Name + ".txt";

            File.WriteAllText(fileName, text);

            string filePath = Files.GetGamePath() + "/" + fileName;
            Files.Start(filePath);
        }

        private static AnimationCurve flatPitch;

        public static void DisablePitchScaling()
        {
            flatPitch ??= new AnimationCurve(
                new Keyframe(0f, 1f, 0f, 0f),
                new Keyframe(1f, 1f, 0f, 0f)
            );

            foreach (var vrrig in Players.ActiveRigs)
            {
                if (!(!vrrig.isLocal))
                    continue;

                vrrig.voicePitchForRelativeScale = flatPitch;
            }
        }

        public static void EnablePitchScaling()
        {
            foreach (var vrrig in Players.ActiveRigs.Where(vrrig => !vrrig.isLocal))
                vrrig.voicePitchForRelativeScale = References.LocalRig.voicePitchForRelativeScale;
        }

        public static void DisableMouthMovement()
        {
            References.LocalRig.shouldSendSpeakingLoudness = false;
            Loudness.enabled = true;
        }

        public static void EnableMouthMovement()
        {
            References.LocalRig.shouldSendSpeakingLoudness = true;
            Loudness.enabled = false;
        }

        public static void ConfusePlayerGun()
        {
            GunLibrary.Aim(GunData =>
            {
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    References.LocalRig.enabled = false;
                    References.LocalRig.transform.position = lockTarget.transform.position - new Vector3(0f, 2f, 0f);

                    if (Time.time > Fun.splashDel)
                    {
                        References.MyRigView?.SendRPC("RPC_PlaySplashEffect", lockTarget.GetPlayer(), lockTarget.transform.position + RandomVector3(0.5f), RandomQuaternion(), SplashSize, 100f, true, false);
                        Security.RPCProtection();
                        Fun.splashDel = Time.time + 0.1f;
                    }
                }
                if (GetGunInput(true))
                {
                    VRRig gunTarget = Ray.collider?.GetComponentInParent<VRRig>();
                    if (gunTarget && !gunTarget.IsLocal())
                    {
                        gunLocked = true;
                        lockTarget = gunTarget;
                    }
                }
            }, new GunLibrary.GunSettings
            {
                onIdle = () =>
                {
                    if (gunLocked)
                    {
                        gunLocked = false;
                        References.LocalRig.enabled = true;
                    }
                }
            });
        }

        public static void ConfuseAllPlayers()
        {
            ViewSerialization.OverrideSerialization = () =>
            {
                MassSerialize(true, new[] { References.LocalRig.GetPhotonView() });

                Vector3 archivePos = References.LocalRig.transform.position;

                foreach (NetPlayer Player in ManagerRegistry.NetworkSystem.PlayerListOthers)
                {
                    VRRig targetRig = GetVRRigFromPlayer(Player);

                    References.LocalRig.transform.position = targetRig.transform.position - Vector3.up * 2f;
                    SendSerialize(References.LocalRig.GetPhotonView(), new RaiseEventOptions { TargetActors = new[] { Player.ActorNumber } });
                }

                Security.RPCProtection();

                References.LocalRig.transform.position = archivePos;

                return false;
            };
        }

        public static void ConfuseAllPlayersSplash()
        {
            if (Time.time > Fun.splashDel)
            {
                Fun.splashDel = Time.time + 0.05f;
                VRRig rig = GetRandomVRRig();
                References.MyRigView?.SendRPC("RPC_PlaySplashEffect", rig.GetPlayer(), rig.transform.position + RandomVector3(0.5f), RandomQuaternion(), SplashSize, 100f, true, false);
            }
        }
        public static void TinnitusGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                if (!Networking.InRoom) return;
                gunLocked = true;
                lockTarget = gunTarget;

                if (Movement.tinnitus.Count == 0)
                {
                    AudioClip audioClip = Movement.CreateTinnitusSound(Movement.targetHz);
                    Voices.Clip clip = Voices.Get().AudioClip(audioClip);
                    Object.Destroy(audioClip);
                    clip.Looping = true;
                    Movement.tinnitus[clip.Id] = clip;
                }
                ManagerRegistry.NetworkSystem.VoiceConnection.PrimaryRecorder.DebugEchoMode = tinnitusSelf;

                ViewSerialization.OverrideSerialization = () =>
                {
                    NetPlayer target = lockTarget.GetPlayer();
                    MassSerialize(true, new[] { References.LocalRig.GetPhotonView() });

                    Vector3 positionArchive = References.LocalRig.transform.position;
                    References.LocalRig.transform.position = lockTarget.transform.position - (lockTarget.headMesh.transform.forward * 0.2f);
                    SendSerialize(References.LocalRig.GetPhotonView(), new RaiseEventOptions { TargetActors = new[] { target.ActorNumber } });

                    References.LocalRig.transform.position = new Vector3(Random.Range(-99999f, 99999f), 99999f, Random.Range(-99999f, 99999f));
                    SendSerialize(References.LocalRig.GetPhotonView(), new RaiseEventOptions { TargetActors = PhotonNetwork.PlayerList.Where(plr => plr.ActorNumber != target.ActorNumber).Select(plr => plr.ActorNumber).ToArray() });

                    Security.RPCProtection();
                    References.LocalRig.transform.position = positionArchive;

                    return false;
                };
            }, new GunLibrary.GunSettings
            {
                when = () => !gunLocked,
                onIdle = () =>
                {
                    if (gunLocked)
                    {
                        gunLocked = false;
                        Microphone.FixMicrophone();
                        ViewSerialization.OverrideSerialization = null;
                    }
                }
            });
        }

        public static void TinnitusAll()
        {
            if (!Networking.InRoom) return;
            if (Movement.tinnitus.Count > 0)
            {
                if (Movement.tinnitus.Keys.All(id => Voices.Get().GetAudioClip(id) != null)) return;
                Movement.tinnitus.Clear();
            }
            if (Movement.tinnitus.Count == 0)
            {
                AudioClip audioClip = Movement.CreateTinnitusSound(Movement.targetHz);
                Voices.Clip clip = Voices.Get().AudioClip(audioClip);
                Object.Destroy(audioClip);
                clip.Looping = true;
                Movement.tinnitus[clip.Id] = clip;
            }
            ManagerRegistry.NetworkSystem.VoiceConnection.PrimaryRecorder.DebugEchoMode = tinnitusSelf;

            ViewSerialization.OverrideSerialization = () =>
            {
                MassSerialize(true, new[] { References.LocalRig.GetPhotonView() });

                Vector3 archivePos = References.LocalRig.transform.position;

                foreach (NetPlayer Player in ManagerRegistry.NetworkSystem.PlayerListOthers)
                {
                    VRRig targetRig = GetVRRigFromPlayer(Player);

                    References.LocalRig.transform.position = targetRig.transform.position - (targetRig.headMesh.transform.forward * 0.2f);
                    SendSerialize(References.LocalRig.GetPhotonView(), new RaiseEventOptions { TargetActors = new[] { Player.ActorNumber } });
                }

                Security.RPCProtection();

                References.LocalRig.transform.position = archivePos;

                return false;
            };
        }

        public static void DisableTinnitus()
        {
            ViewSerialization.OverrideSerialization = null;
            foreach (Voices.Clip clip in Movement.tinnitus.Values)
                Voices.Get().StopAudioClip(clip);
            Movement.tinnitus.Clear();
        }
        public static void OverstimulateGun()
        {
            GunLibrary.Aim(GunData =>
            {
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    if (Time.time > Fun.splashDel)
                    {
                        References.MyRigView?.SendRPC("RPC_PlaySplashEffect", lockTarget.GetPlayer(), lockTarget.headMesh.transform.TransformPoint(Vector3.forward * 0.2f), RandomQuaternion(), SplashSize, 100f, true, false);
                        Fun.splashDel = Time.time + 0.1f;
                    }

                    if (Random.Range(0f, 1f) > 0.5f)
                    {
                        if (Time.time > Movement.soundSpamDelay)
                        {
                            Movement.soundSpamDelay = Time.time + Audio.SoundSpamDelay;
                            References.MyRigView?.SendRPC("RPC_PlayHandTap", lockTarget.GetPhotonPlayer(), Random.Range(336, 338), false, 0.1f);
                        }
                    }
                    else
                    {
                        if (Time.time > Movement.soundSpamDelay)
                        {
                            int[] sounds = {
                                Random.Range(40,54),
                                Random.Range(214,221)
                            };

                            Movement.soundSpamDelay = Time.time + Audio.SoundSpamDelay;
                            References.MyRigView?.SendRPC("RPC_PlayHandTap", lockTarget.GetPhotonPlayer(), sounds[Random.Range(0, 1)], false, 0.1f);
                        }
                    }

                    if (Time.time > Hoverboards.hoverboardSpawnDelay)
                    {
                        Hoverboards.hoverboardSpawnDelay = Time.time + 0.25f;

                        FreeHoverboardManager.DataPerPlayer orCreatePlayerData = ManagerRegistry.FreeHoverboardManager.GetOrCreatePlayerData(Networking.LocalPlayer.ActorNumber);
                        int boardIndex = orCreatePlayerData.board0.gameObject.activeSelf ? ((!orCreatePlayerData.board1.gameObject.activeSelf) ? 1 : (1 - ManagerRegistry.FreeHoverboardManager.localPlayerLastSpawnedBoardIndex)) : 0;

                        ManagerRegistry.FreeHoverboardManager.photonView.RPC("DropBoard_RPC", lockTarget.GetPhotonPlayer(), boardIndex == 1,
                            BitPackUtils.PackWorldPosForNetwork(lockTarget.headMesh.transform.TransformPoint(Vector3.forward * 0.2f)),
                            BitPackUtils.PackQuaternionForNetwork(RandomQuaternion()),
                            BitPackUtils.PackWorldPosForNetwork(RandomVector3(3)), BitPackUtils.PackWorldPosForNetwork(RandomVector3(3)),
                            BitPackUtils.PackColorForNetwork(RandomColor()));

                        ManagerRegistry.FreeHoverboardManager.localPlayerLastSpawnedBoardIndex = boardIndex;
                    }

                    Security.RPCProtection();
                }

                if (GetGunInput(true))
                {
                    VRRig gunTarget = Ray.collider?.GetComponentInParent<VRRig>();
                    if (gunTarget && !gunTarget.IsLocal() && !gunLocked)
                    {
                        gunLocked = true;
                        lockTarget = gunTarget;

                        ViewSerialization.OverrideSerialization = () =>
                        {
                            NetPlayer target = lockTarget.GetPlayer();
                            MassSerialize(true, new[] { References.LocalRig.GetPhotonView() });

                            Vector3 positionArchive = References.LocalRig.transform.position;
                            References.LocalRig.transform.position = lockTarget.transform.position + RandomVector3();
                            SendSerialize(References.LocalRig.GetPhotonView(), new RaiseEventOptions { TargetActors = new[] { target.ActorNumber } });

                            Security.RPCProtection();
                            References.LocalRig.transform.position = positionArchive;
                            SendSerialize(References.LocalRig.GetPhotonView(), new RaiseEventOptions { TargetActors = PhotonNetwork.PlayerList.Where(plr => plr.ActorNumber != target.ActorNumber).Select(plr => plr.ActorNumber).ToArray() });

                            return false;
                        };
                    }
                }
            }, new GunLibrary.GunSettings
            {
                onIdle = () =>
                {
                    if (gunLocked)
                    {
                        gunLocked = false;
                        ViewSerialization.OverrideSerialization = null;
                    }
                }
            });
        }

        public static void OverstimulateAll()
        {
            ViewSerialization.OverrideSerialization ??= () =>
            {
                MassSerialize(true, new[] { References.LocalRig.GetPhotonView() });
                Vector3 archivePos = References.LocalRig.transform.position;
                foreach (NetPlayer Player in ManagerRegistry.NetworkSystem.PlayerListOthers)
                {
                    VRRig targetRig = GetVRRigFromPlayer(Player);
                    References.LocalRig.transform.position = targetRig.transform.position + RandomVector3();
                    SendSerialize(References.LocalRig.GetPhotonView(), new RaiseEventOptions { TargetActors = new[] { Player.ActorNumber } });
                }
                Security.RPCProtection();
                References.LocalRig.transform.position = archivePos;
                return false;
            };

            VRRig randomRig = GetRandomVRRig();

            if (Time.time > Fun.splashDel)
            {
                References.MyRigView?.SendRPC("RPC_PlaySplashEffect", GetPlayerFromVRRig(randomRig), randomRig.headMesh.transform.TransformPoint(Vector3.forward * 0.2f), RandomQuaternion(), SplashSize, 100f, true, false);
                Fun.splashDel = Time.time + 0.1f;
            }

            if (Random.Range(0f, 1f) > 0.5f)
            {
                if (Time.time > Movement.soundSpamDelay)
                {
                    Movement.soundSpamDelay = Time.time + Audio.SoundSpamDelay;
                    References.MyRigView?.SendRPC("RPC_PlayHandTap", randomRig.GetPhotonPlayer(), Random.Range(336, 338), false, 0.1f);
                }
            }
            else
            {
                if (Time.time > Movement.soundSpamDelay)
                {
                    int[] sounds = {
                        Random.Range(40,54),
                        Random.Range(214,221)
                    };

                    Movement.soundSpamDelay = Time.time + Audio.SoundSpamDelay;
                    References.MyRigView?.SendRPC("RPC_PlayHandTap", randomRig.GetPhotonPlayer(), sounds[Random.Range(0, 1)], false, 0.1f);
                }
            }

            if (Time.time > Hoverboards.hoverboardSpawnDelay)
            {
                Hoverboards.hoverboardSpawnDelay = Time.time + 0.25f;

                FreeHoverboardManager.DataPerPlayer orCreatePlayerData = ManagerRegistry.FreeHoverboardManager.GetOrCreatePlayerData(Networking.LocalPlayer.ActorNumber);
                int boardIndex = orCreatePlayerData.board0.gameObject.activeSelf ? ((!orCreatePlayerData.board1.gameObject.activeSelf) ? 1 : (1 - ManagerRegistry.FreeHoverboardManager.localPlayerLastSpawnedBoardIndex)) : 0;

                ManagerRegistry.FreeHoverboardManager.photonView.RPC("DropBoard_RPC", randomRig.GetPhotonPlayer(), boardIndex == 1,
                    BitPackUtils.PackWorldPosForNetwork(randomRig.headMesh.transform.TransformPoint(Vector3.forward * 0.2f)),
                    BitPackUtils.PackQuaternionForNetwork(RandomQuaternion()),
                    BitPackUtils.PackWorldPosForNetwork(RandomVector3(3)), BitPackUtils.PackWorldPosForNetwork(RandomVector3(3)),
                    BitPackUtils.PackColorForNetwork(RandomColor()));

                ManagerRegistry.FreeHoverboardManager.localPlayerLastSpawnedBoardIndex = boardIndex;
            }
        }

        public static void ShutdownHeadsetGun()
        {
            GunLibrary.Aim(GunData =>
            {
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                    Hoverboards.HoverboardScreenTarget(lockTarget, Color.black);

                if (GetGunInput(true))
                {
                    VRRig gunTarget = Ray.collider?.GetComponentInParent<VRRig>();
                    if (gunTarget && !gunTarget.IsLocal())
                    {
                        gunLocked = true;
                        lockTarget = gunTarget;

                        LoadServerSound("Audio/Mods/Fun/shutdown.ogg", clip => Fun.PlayAudio(clip));
                    }
                }
            }, new GunLibrary.GunSettings
            {
                onIdle = () =>
                {
                    if (gunLocked)
                    {
                        gunLocked = false;
                        References.LocalRig.enabled = true;
                    }
                }
            });
        }

        public static void ShutdownHeadsetAll() =>
            Hoverboards.HoverboardScreenAll(Color.black);

        public static void ReverseSchizophrenicGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                gunLocked = true;
                lockTarget = gunTarget;

                ViewSerialization.OverrideSerialization = () =>
                {
                    NetPlayer target = lockTarget.GetPlayer();
                    MassSerialize(true, new[] { References.LocalRig.GetPhotonView() });

                    Vector3 positionArchive = References.LocalRig.transform.position;
                    SendSerialize(References.LocalRig.GetPhotonView(), new RaiseEventOptions { TargetActors = PhotonNetwork.PlayerList.Where(plr => plr.ActorNumber != target.ActorNumber).Select(plr => plr.ActorNumber).ToArray() });

                    References.LocalRig.transform.position = new Vector3(Random.Range(-99999f, 99999f), 99999f, Random.Range(-99999f, 99999f));
                    SendSerialize(References.LocalRig.GetPhotonView(), new RaiseEventOptions { TargetActors = new[] { target.ActorNumber } });

                    Security.RPCProtection();
                    References.LocalRig.transform.position = positionArchive;

                    return false;
                };
            }, new GunLibrary.GunSettings
            {
                when = () => !gunLocked,
                onIdle = () =>
                {
                    if (gunLocked)
                    {
                        gunLocked = false;
                        ViewSerialization.OverrideSerialization = null;
                    }
                }
            });
        }

        public static void SchizophrenicGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                gunLocked = true;
                lockTarget = gunTarget;

                ViewSerialization.OverrideSerialization = () =>
                {
                    NetPlayer target = lockTarget.GetPlayer();
                    MassSerialize(true, new[] { References.LocalRig.GetPhotonView() });

                    Vector3 positionArchive = References.LocalRig.transform.position;
                    SendSerialize(References.LocalRig.GetPhotonView(), new RaiseEventOptions { TargetActors = new[] { target.ActorNumber } });

                    References.LocalRig.transform.position = new Vector3(Random.Range(-99999f, 99999f), 99999f, Random.Range(-99999f, 99999f));
                    SendSerialize(References.LocalRig.GetPhotonView(), new RaiseEventOptions { TargetActors = PhotonNetwork.PlayerList.Where(plr => plr.ActorNumber != target.ActorNumber).Select(plr => plr.ActorNumber).ToArray() });

                    Security.RPCProtection();
                    References.LocalRig.transform.position = positionArchive;

                    return false;
                };
            }, new GunLibrary.GunSettings
            {
                when = () => !gunLocked,
                onIdle = () =>
                {
                    if (gunLocked)
                    {
                        gunLocked = false;
                        ViewSerialization.OverrideSerialization = null;
                    }
                }
            });
        }

        public static void SpawnBlueLucy()
        {
            HalloweenGhostChaser hgc = Overpowered.Lucy;
            if (hgc.IsMine)
            {
                hgc.timeGongStarted = Time.time;
                hgc.currentState = HalloweenGhostChaser.ChaseState.Gong;
                hgc.isSummoned = false;
            }
            else Notifications.SendFormat("red", "ERROR", "You are not master client.");
        }

        public static void SpawnRedLucy()
        {
            HalloweenGhostChaser hgc = Overpowered.Lucy;
            if (hgc.IsMine)
            {
                hgc.timeGongStarted = Time.time;
                hgc.currentState = HalloweenGhostChaser.ChaseState.Gong;
                hgc.isSummoned = true;
            }
            else Notifications.SendFormat("red", "ERROR", "You are not master client.");
        }

        public static void DespawnLucy()
        {
            HalloweenGhostChaser hgc = Overpowered.Lucy;
            if (hgc.IsMine)
            {
                hgc.currentState = HalloweenGhostChaser.ChaseState.Dormant;
                hgc.isSummoned = false;
            }
            else Notifications.SendFormat("red", "ERROR", "You are not master client.");
        }

        public static void LucyChase(NetPlayer player)
        {
            HalloweenGhostChaser hgc = Overpowered.Lucy;
            if (hgc.IsMine)
            {
                hgc.currentState = HalloweenGhostChaser.ChaseState.Chasing;
                hgc.targetPlayer = player;
                hgc.followTarget = References.Tagger.offlineVRRig.transform;
            }
            else
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
        }

        public static void LucyChaseGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                LucyChase(gunTarget.GetPlayer());
            });
        }

        public static void LucyAttack(NetPlayer player)
        {
            HalloweenGhostChaser hgc = Overpowered.Lucy;
            if (hgc.IsMine)
            {
                if (Time.time > hgc.grabTime + hgc.grabDuration + 0.1f)
                {
                    if (hgc.targetPlayer != player)
                    {
                        hgc.currentState = HalloweenGhostChaser.ChaseState.Dormant;
                        SendSerialize(hgc.GetView);
                    }
                    hgc.currentState = HalloweenGhostChaser.ChaseState.Grabbing;
                    hgc.grabTime = Time.time;
                    hgc.targetPlayer = player;
                }
            }
            else
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
        }

        public static void LucyAttackGun()
        {
            GunLibrary.Target(lockTarget =>
            {
                LucyAttack(lockTarget.GetPlayer());
            }, new GunLibrary.GunSettings { locks = true });
        }

        public static void LucyHarassGun()
        {
            GunLibrary.Target(lockTarget =>
            {
                HalloweenGhostChaser hgc = Overpowered.Lucy;
                if (hgc.IsMine)
                {
                    if (Time.time > lucyDelay)
                    {
                        hgc.currentState = hgc.currentState == HalloweenGhostChaser.ChaseState.Grabbing ? HalloweenGhostChaser.ChaseState.Chasing : HalloweenGhostChaser.ChaseState.Grabbing;
                        hgc.transform.position = lockTarget.transform.position + Vector3.up;
                        hgc.currentSpeed = 0f;
                        hgc.targetPlayer = lockTarget.GetPlayer();
                        hgc.followTarget = lockTarget.transform;
                        lucyDelay = Time.time + 0.1f;
                    }
                }
                else
                    Notifications.SendFormat("red", "ERROR", "You are not master client.");
            }, new GunLibrary.GunSettings { locks = true });
        }

        public static void LucyAttackAll()
        {
            HalloweenGhostChaser hgc = Overpowered.Lucy;
            if (ViewSerialization.OverrideSerialization != null)
            {
                ViewSerialization.OverrideSerialization = () =>
                {
                    MassSerialize(true, new[] { hgc.GetView });
                    return false;
                };
            }

            if (hgc.IsMine)
            {
                if (Time.time > hgc.grabTime + hgc.grabDuration + 0.1f)
                {
                    foreach (NetPlayer player in ManagerRegistry.NetworkSystem.PlayerListOthers)
                    {
                        hgc.currentState = HalloweenGhostChaser.ChaseState.Grabbing;
                        hgc.grabTime = Time.time;
                        hgc.targetPlayer = player;
                        SendSerialize(Overpowered.Lucy.GetView, new RaiseEventOptions { TargetActors = new[] { player.ActorNumber } });
                    }
                }
            }
            else
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
        }
        public static void SpazLucy()
        {
            HalloweenGhostChaser hgc = Overpowered.Lucy;
            if (hgc.IsMine)
            {
                if (Time.time > lucyDelay)
                {
                    hgc.timeGongStarted = hgc.timeGongStarted == 0f ? Time.time : 0f;
                    hgc.currentState = HalloweenGhostChaser.ChaseState.Gong;
                    hgc.isSummoned = true;
                    lucyDelay = Time.time + 0.1f;
                }
            }
            else Notifications.SendFormat("red", "ERROR", "You are not master client.");
        }

        public static void AnnoyingLucy()
        {
            HalloweenGhostChaser hgc = Overpowered.Lucy;
            if (hgc.IsMine)
            {
                if (Time.time > lucyDelay)
                {
                    hgc.timeGongStarted = Time.time;
                    hgc.grabTime = Time.time;
                    hgc.currentState = hgc.currentState == HalloweenGhostChaser.ChaseState.Gong ? HalloweenGhostChaser.ChaseState.Grabbing : HalloweenGhostChaser.ChaseState.Gong;
                    hgc.targetPlayer = GetRandomPlayer(true);
                    lucyDelay = Time.time + 0.1f;
                }
            }
            else Notifications.SendFormat("red", "ERROR", "You are not master client.");
        }

        public static void MoveLucyGun()
        {
            GunLibrary.Point(NewPointer =>
            {
                if (Overpowered.Lucy.IsMine)
                    Overpowered.Lucy.transform.position = NewPointer.transform.position + Vector3.up;
                else Notifications.SendFormat("red", "ERROR", "You are not master client.");
            });
        }

        public static void FastLucy()
        {
            HalloweenGhostChaser hgc = Overpowered.Lucy;
            if (hgc.IsMine)
                hgc.currentSpeed = 10f;
            else Notifications.SendFormat("red", "ERROR", "You are not master client.");
        }

        private static float? originalLabDoorSpeed;
        private static float? originalLabSingleDoorSpeed;

        public static void InstantLabDoors()
        {
            foreach (GhostLab lab in GetAllType<GhostLab>())
            {
                originalLabDoorSpeed ??= lab.doorMoveSpeed;
                originalLabSingleDoorSpeed ??= lab.singleDoorMoveSpeed;

                lab.doorMoveSpeed = 99f;
                lab.singleDoorMoveSpeed = 99f;
            }
        }

        public static void SlowLabDoors()
        {
            if (originalLabDoorSpeed == null)
                return;

            foreach (GhostLab lab in GetAllType<GhostLab>())
            {
                lab.doorMoveSpeed = originalLabDoorSpeed.Value;
                lab.singleDoorMoveSpeed = originalLabSingleDoorSpeed.Value;
            }

            originalLabDoorSpeed = originalLabSingleDoorSpeed = null;
        }

        public static void SlowLucy()
        {
            HalloweenGhostChaser hgc = Overpowered.Lucy;
            if (hgc.IsMine)
                hgc.currentSpeed = 1f;
            else Notifications.SendFormat("red", "ERROR", "You are not master client.");
        }

        public static void FreezeLucy()
        {
            HalloweenGhostChaser hgc = Overpowered.Lucy;
            if (hgc.IsMine)
                hgc.currentSpeed = 0f;
            else Notifications.SendFormat("red", "ERROR", "You are not master client.");
        }

        public static void SetHalloweenTerraformer(bool active)
        {
            // The object sits somewhere under the Halloween hierarchy, so match on name and an ancestor
            foreach (Transform candidate in GetAllType<Transform>(0f))
            {
                if (candidate == null || candidate.name.IndexOf("Terraformer", StringComparison.OrdinalIgnoreCase) < 0)
                    continue;

                for (Transform parent = candidate.parent; parent != null; parent = parent.parent)
                {
                    if (parent.name.IndexOf("Halloween", StringComparison.OrdinalIgnoreCase) < 0)
                        continue;

                    candidate.gameObject.SetActive(active);
                    break;
                }
            }
        }

        private static readonly Dictionary<NoncontrollableBroomstick, float> originalBroomstickDurations = new Dictionary<NoncontrollableBroomstick, float>();
        private const float FastBroomstickDuration = 10f;
        private const float SlowBroomstickDuration = 90f;

        /// <summary>
        /// Changes how long the Halloween broomsticks take to travel their path. Pass null to restore the default.
        /// </summary>
        public static void SetBroomstickDuration(float? duration)
        {
            if (!PhotonNetwork.IsMasterClient)
            {
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
                return;
            }

            foreach (NoncontrollableBroomstick broomstick in GetAllType<NoncontrollableBroomstick>(0f))
            {
                originalBroomstickDurations.TryAdd(broomstick, broomstick.duration);
                float target = duration ?? originalBroomstickDurations[broomstick];

                // The travel rate is cached from duration when the broomstick starts
                broomstick.duration = target;
                HarmonyLib.Traverse broomstickData = HarmonyLib.Traverse.Create(broomstick);
                broomstickData.Field("secondsToCycles").SetValue(1.0 / target);
                broomstickData.Field("progressPerFixedUpdate").SetValue(Time.fixedDeltaTime / target);
            }
        }

        public static void FastBroomsticks() => SetBroomstickDuration(FastBroomstickDuration);
        public static void SlowBroomsticks() => SetBroomstickDuration(SlowBroomstickDuration);
        public static void ResetBroomsticks() => SetBroomstickDuration(null);

        public static void SpoofRank(bool enabled, string tier = null)
        {
            RankedRooms.enabled = enabled;
            RankedRooms.targetTier = tier;
        }

        public static void SpoofPlatform(bool enabled, string target = null)
        {
            RankedRooms.enabled = enabled;
            RankedRooms.targetPlatform = target;
        }
        private static string originalPlatform;
        private static float platformSpoofDelay;

        public static void SpoofPlayerPlatform()
        {
            if (!Networking.InRoom)
                return;

            Player player = PhotonNetwork.LocalPlayer;
            if (originalPlatform == null && player.CustomProperties.TryGetValue("platform", out object original))
                originalPlatform = original as string;

            if (Time.time < platformSpoofDelay)
                return;

            platformSpoofDelay = Time.time + 1f;

            if (player.CustomProperties.TryGetValue("platform", out object current) && current as string == "Quest")
                return;

            player.SetCustomProperties(new Hashtable { { "platform", "Quest" } });
        }

        public static void RestorePlayerPlatform()
        {
            if (originalPlatform != null && Networking.InRoom)
                PhotonNetwork.LocalPlayer.SetCustomProperties(new Hashtable { { "platform", originalPlatform } });

            originalPlatform = null;
            platformSpoofDelay = 0f;
        }

        public static void SpoofBadge()
        {
            RankedProgression.enabled = true;
            if (!Mathf.Approximately(References.LocalRig.currentRankedELO, Safety.targetElo) || References.LocalRig.currentRankedSubTierQuest != Safety.targetBadge || References.LocalRig.currentRankedSubTierPC != Safety.targetBadge)
                References.LocalRig.SetRankedInfo(Safety.targetElo, Safety.targetBadge, Safety.targetBadge);
        }
        public static void PlayAudio(AudioClip sound, bool disableMicrophone = false, bool botsOnly = false)
        {
            if (sound == null)
            {
                Logs.LogError("AudioClip is null");
                return;
            }
            if (!Networking.InRoom)
            {
                if (Audio.soundboardAudioManager == null)
                {
                    Audio.soundboardAudioManager = new GameObject("2DAudioMgr");
                    AudioSource temp = Audio.soundboardAudioManager.AddComponent<AudioSource>();
                    temp.spatialBlend = 0f;
                }

                AudioSource ausrc = Audio.soundboardAudioManager.GetComponent<AudioSource>();
                ausrc.volume = 1f;
                ausrc.clip = sound;
                ausrc.loop = false;
                ausrc.Play();

                Audio.AudioIsPlaying = true;
                Audio.RecoverTime = Time.time + sound.length;

                return;
            }

            if (!VoiceRecorder.enabled)
            {
                ManagerRegistry.NetworkSystem.VoiceConnection.PrimaryRecorder.SourceType = Recorder.InputSourceType.AudioClip;
                ManagerRegistry.NetworkSystem.VoiceConnection.PrimaryRecorder.AudioClip = sound;
                ManagerRegistry.NetworkSystem.VoiceConnection.PrimaryRecorder.RestartRecording(true);
            }
            else if (VoiceRecorder.enabled)
            {
                if (Soundboard.LegacySoundboard && Voices.Get().AudioClips.Count == 1)
                    Voices.Get().StopAudioClips();
                Voices.Clip voice = Voices.Get().AudioClip(sound, disableMicrophone);
                if (voice != null) voice.BotsOnly = botsOnly;
            }

            if (!Soundboard.LoopAudio)
            {
                Audio.AudioIsPlaying = true;
                Audio.RecoverTime = Time.time + sound.length + 0.4f;
            }
        }

        public static void PlayAudio(string file, bool botsOnly = false)
        {
            if (Networking.InRoom)
            {
                LoadSoundFromFile(file, clip =>
                {
                    PlayAudio(clip, false, botsOnly);
                });
            }
        }
        #endregion

        /*
        public static string consoleTyped = "";
        public static int currentModIndex = 0;
        public static int pageNumber = 0;
        public static void ConsoleFrame()
        {
            int halfPoint = Mathf.FloorToInt((System.Console.WindowWidth - 1) / 2f);
            string logoPrefix = "";
            for (int i = 0; i < halfPoint - math.floor(PluginInfo.Logo.Split("\n")[0].Length * 0.5); i++)
                logoPrefix += " ";
            string logo = logoPrefix + PluginInfo.Logo.Replace("\n", "\n" + logoPrefix);
            
            int pageSize = System.Console.WindowHeight - 9 - (logo.Split("\n").Length - 1);
            if (Time.frameCount % 1000 == 0)
                System.Console.Clear();

            string largeNewLine = "";
            for (int i = 0; i < 100; i++)
                largeNewLine += Environment.NewLine;
            
            string modList = "";

            ButtonInfo[] categoryButtonsPre = Buttons.buttons[currentCategoryIndex];
            ButtonInfo[] categoryButtons = new ButtonInfo[categoryButtonsPre.Length + 2];
            int pageCount = (int)Math.Ceiling((double)categoryButtons.Length / pageSize) - 1;
            categoryButtons[0] = new ButtonInfo { name = "Previous Page", method =() => { pageNumber--; if (pageNumber < 0) { pageNumber = pageCount; } }, isTogglable = false, toolTip = "Takes you to the previous page."};
            categoryButtons[1] = new ButtonInfo { name = "Next Page", method =() => { pageNumber++; pageNumber %= pageCount + 1; }, isTogglable = false, toolTip = "Takes you to the previous page."};
            Array.Copy(categoryButtonsPre, 0, categoryButtons, 2, categoryButtonsPre.Length);
            for (int index = 0; index < categoryButtons.Length; index++)
            {
                ButtonInfo mod = categoryButtons[index];
                if (index != 0 && index != 1)
                {
                    int start = 2 + pageNumber * pageSize;
                    int end = start + pageSize;

                    if (index < start || index >= end)
                        continue;
                }
                string modName = NoRichtextTags(mod.RenderName);
                if (index == currentModIndex + (pageNumber * pageSize) || (index < 2 && index == currentModIndex))
                    modList += Environment.NewLine + "> " + (mod.enabled ? "[E] " : "" ) + modName;
                else
                    modList += Environment.NewLine + "  " + (mod.enabled ? "[E] " : "" ) + modName;
            }

            if (System.Console.KeyAvailable)
            {
                int buttonCount = categoryButtonsPre.Length % pageSize;
                if (pageCount != pageNumber)
                    buttonCount = pageSize;
                
                var key = System.Console.ReadKey(true);
                string stringKey = key.KeyChar.ToString();
                switch (key.Key)
                {
                    case ConsoleKey.Backspace:
                        consoleTyped = consoleTyped.Length != 0 ? consoleTyped[..^1] : consoleTyped;
                        break;
                    case ConsoleKey.Enter:
                        if (consoleTyped != "")
                        {
                            ButtonInfo selButton = Buttons.GetIndex(consoleTyped);
                            if (selButton == null)
                            {
                                for (int i = 0; i < Buttons.buttons.Length; i++)
                                {
                                    ButtonInfo[] buttonList = Buttons.buttons[i];
                                    foreach (ButtonInfo buttonInfo in buttonList)
                                    {
                                        string text = (buttonInfo.RenderName).ToLower();
                                        if (text.Contains(consoleTyped.ToLower()) &&
                                            (selButton == null || i == currentCategoryIndex))
                                            selButton = buttonInfo;
                                    }
                                }
                            }

                            if (selButton != null)
                                Toggle(selButton.name, true);
                            else
                                Notifications.SendFormat("red", "ERROR", $"Mod \"{consoleTyped}\" does not exist.");
                            consoleTyped = "";
                            break;
                        }
                        goto case ConsoleKey.RightArrow;
                    case ConsoleKey.UpArrow:
                        currentModIndex--;
                        if (currentModIndex < 0)
                            currentModIndex = buttonCount + 1;
                        break;
                    case ConsoleKey.DownArrow:
                        currentModIndex++;
                        currentModIndex %= buttonCount + 2;
                        break;
                    case ConsoleKey.RightArrow:
                        ButtonInfo button = categoryButtons[currentModIndex + (pageNumber * pageSize)];
                        if (currentModIndex < 2)
                        {
                            button = categoryButtons[currentModIndex];
                            button.method();
                            break;
                        }
                        int prevCategory = currentCategoryIndex;
                        Toggle(button.name, true);
                        if (prevCategory != currentCategoryIndex)
                        {
                            pageNumber = 0;
                            currentModIndex = 0;
                        }
                        break;
                    default:
                        if (stringKey == " ")
                        {
                            if (key.Key != ConsoleKey.Spacebar)
                                break;
                        }
                        consoleTyped += stringKey;
                        break;
                }
            }
            
            string screenLine = "";
            for (int i = 0; i < System.Console.WindowWidth - 1; i++)
                screenLine += "-";
            
            string infoPrefix = "";
            for (int i = 0; i < halfPoint - 16; i++)
                infoPrefix += " ";
            
            System.Console.WriteLine(
$@"{largeNewLine}
{logo}
{infoPrefix}> Use the arrow keys to navigate.
{screenLine}{modList}
{screenLine}

> {consoleTyped}");
        }*/

        #region Extra Mods

        public static void HideWeatherText()
        {
            foreach (GorillaScoreBoard scoreboard in GorillaScoreboardTotalUpdater.allScoreboards)
                if (scoreboard.weatherControlsParent != null)
                    scoreboard.weatherControlsParent.SetActive(false);
        }

        public static void ShowWeatherText()
        {
            foreach (GorillaScoreBoard scoreboard in GorillaScoreboardTotalUpdater.allScoreboards)
                if (scoreboard.weatherControlsParent != null)
                    scoreboard.weatherControlsParent.SetActive(true);
        }

        private static int slideshowScenes = -1;

        public static void MuteAllTVs()
        {
            int scenes = UnityEngine.SceneManagement.SceneManager.loadedSceneCount;
            if (scenes != slideshowScenes)
            {
                slideshowScenes = scenes;
                ClearType<TextureSlideshow>();
            }

            foreach (TextureSlideshow slideshow in GetAllType<TextureSlideshow>())
            {
                if (slideshow == null)
                    continue;

                AudioSource audio = slideshow.GetComponent<AudioSource>();
                if (audio != null)
                    audio.mute = true;
            }
        }

        public static void UnmuteAllTVs()
        {
            foreach (TextureSlideshow slideshow in GetAllType<TextureSlideshow>(0.5f))
            {
                AudioSource audio = slideshow.GetComponent<AudioSource>();
                if (audio != null)
                    audio.mute = false;
            }
        }

        private static float randomSoundDelay;

        public static void RandomSoundSpam()
        {
            if (Time.time > randomSoundDelay)
            {
                randomSoundDelay = Time.time + 0.5f;
                string[] soundKeys = Sounds.SoundList.Keys.ToArray();
                string sound = soundKeys[Random.Range(0, soundKeys.Length)];
                Sounds.Play(sound);
            }
        }

        public static void ItemESP()
        {
            if (!Networking.InRoom)
                return;

            Color itemColor = Color.cyan;

            foreach (GameEntity entity in ManagerRegistry.GameEntityManager.entities)
            {
                if (entity == null)
                    continue;

                Visual.Visualize(PrimitiveType.Sphere, entity.transform.position, Quaternion.identity, Vector3.one * 0.4f, itemColor, entity.gameObject.GetInstanceID(), itemColor.a);
            }
        }

        public static void ItemPointGun()
        {
            GunLibrary.Point(NewPointer =>
            {
                GameEntity closest = null;
                float closestDist = float.MaxValue;

                foreach (GameEntity entity in ManagerRegistry.GameEntityManager.entities)
                {
                    if (entity == null)
                        continue;

                    float distance = Vector3.Distance(NewPointer.transform.position, entity.transform.position);
                    if (distance < 1f && distance < closestDist)
                    {
                        closest = entity;
                        closestDist = distance;
                    }
                }

                if (closest != null && Time.time > randomSoundDelay)
                {
                    randomSoundDelay = Time.time + 0.2f;
                    closest.RequestGrab(false, Vector3.zero, Quaternion.identity);
                }
            });
        }

        #region Tryon / VIM / Misc

        private static bool tryonBusy;

        /// <summary>
        /// Tryon room positions per zone.
        /// </summary>
        private static Vector3 GetTryonPosition()
        {
            return References.LocalRig.zoneEntity.currentZone switch
            {
                GTZone.city => new Vector3(-52.06f, 17.6f, -119.6f),
                GTZone.mountain => new Vector3(-14.62f, 18.11f, -111.72f),
                GTZone.GTFC => new Vector3(232.45f, 160f, -788.25f),
                _ => Vector3.zero
            };
        }

        /// <summary>
        /// Breaks the tryon stand so cosmetics don't get validated, letting you steal them or stack them.
        /// </summary>
        public static void BreakTryon()
        {
            if (tryonBusy) { Notifications.SendFormat("red", "ERROR", "Something else is running, please wait until it's done."); return; }
            tryonBusy = true;

            Coroutines.instance.StartCoroutine(TryonCoroutine(0));
        }

        /// <summary>
        /// Fixes the tryon stand after breaking it.
        /// </summary>
        public static void FixTryon()
        {
            if (tryonBusy) { Notifications.SendFormat("red", "ERROR", "Something else is running, please wait until it's done."); return; }
            tryonBusy = true;

            Coroutines.instance.StartCoroutine(TryonCoroutine(-1));
        }

        /// <summary>
        /// Equips every tryon cosmetic, server sided.
        /// </summary>
        // Credits to Malachi_New <@1276116949893517363>
        public static void GetAllTryonCosmetics()
        {
            if (tryonBusy) { Notifications.SendFormat("red", "ERROR", "Something else is running, please wait until it's done."); return; }
            tryonBusy = true;

            Coroutines.instance.StartCoroutine(TryonCoroutine(1));
        }

        /// <summary>
        /// Removes all tryon cosmetics.
        /// </summary>
        public static void RemoveAllTryonCosmetics()
        {
            if (tryonBusy) { Notifications.SendFormat("red", "ERROR", "Something else is running, please wait until it's done."); return; }
            tryonBusy = true;

            Coroutines.instance.StartCoroutine(TryonCoroutine(2));
        }

        private static System.Collections.IEnumerator TryonCoroutine(int mode)
        {
            Vector3 tryonPosition = GetTryonPosition();
            if (tryonPosition == Vector3.zero)
            {
                Notifications.SendFormat("red", "ERROR", "You must be in city, mountains, or the GTFC room.");
                tryonBusy = false;
                yield break;
            }

            VRRig rig = References.LocalRig;
            if (!rig.inTryOnRoom)
            {
                rig.enabled = false;
                rig.transform.position = tryonPosition;
            }

            // Break the stand by wearing a nonsense set of 16 invalid slots.
            CosmeticsController controller = ManagerRegistry.CosmeticsController;
            string filler = mode == -1 || mode == 2 ? "NOTHING" : "LFAGX.";
            string[] slots = Enumerable.Repeat(filler, 16).ToArray();
            var brokenSet = new CosmeticsController.CosmeticSet(slots, controller);
            controller.currentWornSet = brokenSet;
            References.LocalRig.cosmeticSet = brokenSet;

            References.MyRigView?.SendRPC("RPC_UpdateCosmeticsWithTryonPacked", RpcTarget.All, brokenSet.ToPackedIDArray(), controller.tryOnSet.ToPackedIDArray());

            yield return new WaitForSeconds(0.1f);

            if (mode == -1)
            {
                rig.enabled = true;
                tryonBusy = false;
                yield break;
            }

            // Re-enter the room to re-register.
            rig.enabled = false;
            rig.transform.position = tryonPosition + new Vector3(0f, 7f, 0f);
            yield return new WaitForSeconds(0.1f);
            rig.transform.position = tryonPosition;
            yield return new WaitForSeconds(0.1f);
            rig.transform.position = tryonPosition + new Vector3(0f, 7f, 0f);
            yield return new WaitForSeconds(0.1f);
            rig.transform.position = tryonPosition;

            if (mode > 0)
            {
                var cosmetics = controller.allCosmetics.Where(item =>
                    item.itemName != "LFAEK." && item.itemName != "LFAAJ." && item.itemName != "LFAAI." &&
                    item.itemName != "LFAAH." && item.itemName != "LFAAM." &&
                    item.canTryOn && !item.isHoldable && !item.IsCollectable && !item.isThrowable &&
                    (int)item.itemCategory != 6 && (int)item.itemCategory != 2 && (int)item.itemCategory != 11).ToList();

                for (int i = 0; i < cosmetics.Count; i++)
                {
                    var cosmetic = cosmetics[i];
                    controller.ApplyCosmeticItemToSet(controller.tryOnSet, cosmetic, false, false);
                    try { controller.UpdateWornCosmetics(true); } catch (Exception swallowed) { Logs.Debug(swallowed); }

                    yield return new WaitForSeconds(Networking.InRoom ? 0.085f : 0f);

                    if (mode != 2)
                    {
                        controller.ApplyCosmeticItemToSet(controller.tryOnSet, cosmetic, false, false);
                        try { controller.UpdateWornCosmetics(true); } catch (Exception swallowed) { Logs.Debug(swallowed); }
                    }
                }

                if (mode == 2)
                {
                    rig.enabled = false;
                    rig.transform.position = tryonPosition + new Vector3(0f, 7f, 0f);
                    yield return new WaitForSeconds(0.1f);
                    rig.enabled = true;
                }

                Notifications.SendFormat("green", "COSMETICS", "Cosmetics finished.");
            }

            rig.enabled = true;
            tryonBusy = false;
        }

        private static bool loadGtfcForCart;

        /// <summary>
        /// Adds the VIM store cosmetics to your cart.
        /// </summary>
        // Credits to Malachi_New <@1276116949893517363>
        public static void AddVIMCosmeticsToCart()
        {
            if (GameObject.Find("GTFC Scene") == null)
            {
                loadGtfcForCart = true;
                UnityEngine.SceneManagement.SceneManager.LoadScene("GTFC", UnityEngine.SceneManagement.LoadSceneMode.Additive);
                return;
            }

            AddVIMCartItems();
        }

        private static void AddVIMCartItems()
        {
            var displays = Resources.FindObjectsOfTypeAll<GorillaNetworking.Store.StoreDisplay>();
            foreach (string displayName in new[] { "BakeryBox", "GTFC2" })
            {
                GorillaNetworking.Store.StoreDisplay display = displays.FirstOrDefault(d => d.displayName == displayName);
                if (display == null) continue;

                foreach (GorillaNetworking.Store.DynamicCosmeticStand stand in display.Stands)
                    stand.AddToCartButton.Click(true);
            }

            if (loadGtfcForCart)
            {
                UnityEngine.SceneManagement.SceneManager.UnloadSceneAsync("GTFC");
                loadGtfcForCart = false;
            }
        }

        /// <summary>
        /// Toggles hearing your own server-processed microphone.
        /// </summary>
        public static void HearServerMic()
        {
            if (!Networking.InRoom)
            {
                Notifications.SendFormat("red", "ERROR", "You must be in a room.");
                return;
            }

            Recorder recorder = References.LocalRig.GetComponentInChildren<Recorder>(true);
            if (recorder == null)
                return;

            recorder.DebugEchoMode = !recorder.DebugEchoMode;
            Notifications.SendFormat("purple", "MIC", $"Hear server mic: {recorder.DebugEchoMode}.");
        }

        /// <summary>
        /// Deafens the master client so they can't hear anyone.
        /// </summary>
        public static void DeafenMaster()
        {
            if (!Networking.InRoom)
                return;

            object[] eventData = { (byte)0, (byte)2, new object[] { PluginInfo.DiscordInvite } };
            ManagerRegistry.NetworkingClient.OpRaiseEvent(202, eventData,
                new Photon.Realtime.RaiseEventOptions { Receivers = Photon.Realtime.ReceiverGroup.MasterClient },
                ExitGames.Client.Photon.SendOptions.SendUnreliable);
        }

        /// <summary>
        /// Gives or removes the friendship bracelet on both wrists.
        /// </summary>
        public static void SetBracelet(bool enable)
        {
            if (!Networking.InRoom)
            {
                References.LocalRig.nonCosmeticLeftHandItem.EnableItem(enable);
                References.LocalRig.nonCosmeticRightHandItem.EnableItem(enable);
                return;
            }

            References.MyRigView?.SendRPC("RPC_EnableNonCosmeticHandItem", RpcTarget.All, enable, true);
            References.MyRigView?.SendRPC("RPC_EnableNonCosmeticHandItem", RpcTarget.All, enable, false);
        }

        private static bool braceletSpam;
        private static float braceletDelay;

        public static void SpamBracelet()
        {
            if (Time.time < braceletDelay) return;
            braceletDelay = Time.time + 0.09f;

            braceletSpam = !braceletSpam;
            SetBracelet(braceletSpam);
        }

        #endregion
        #endregion

        static bool NoclipDashRestore;
        static bool ReverseVelocityRestore;

        static string Hexify(Color c)
        {
            return $"#{Mathf.RoundToInt(c.r * 255):X2}{Mathf.RoundToInt(c.g * 255):X2}{Mathf.RoundToInt(c.b * 255):X2}";
        }

        static void Clip(string s)
        {
            GUIUtility.systemCopyBuffer = s ?? "";
            string prev = s ?? "";
            Notifications.Send("copied: " + prev.Substring(0, Mathf.Min(24, prev.Length)), 2);
        }

        public static void CopyMyNickname() { try { Clip(PhotonNetwork.NickName); } catch (Exception swallowed) { Logs.Debug(swallowed); } }
        public static void CopyMyColor() { try { Clip(Hexify(References.LocalRig.playerColor)); } catch (Exception swallowed) { Logs.Debug(swallowed); } }
        public static void CopyMyId() { try { Clip(PhotonNetwork.LocalPlayer.UserId); } catch (Exception swallowed) { Logs.Debug(swallowed); } }
        public static void CopyMyPing() { try { Clip(PhotonNetwork.GetPing().ToString()); } catch (Exception swallowed) { Logs.Debug(swallowed); } }
        public static void CopyRoomName() { try { Clip(PhotonNetwork.CurrentRoom.Name); } catch { Clip(""); } }
        public static void CopyRoomSize() { try { Clip(PhotonNetwork.CurrentRoom.PlayerCount + "/" + PhotonNetwork.CurrentRoom.MaxPlayers); } catch (Exception swallowed) { Logs.Debug(swallowed); } }
        public static void CopyMasterName() { try { Clip(PhotonNetwork.MasterClient.NickName); } catch (Exception swallowed) { Logs.Debug(swallowed); } }
        public static void CopyAllNicknames()
        {
            try
            {
                var nicks = PhotonNetwork.PlayerList.Select(p => p.NickName);
                Clip(string.Join(", ", nicks));
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }
        public static void CopyCurrentScene() { try { Clip(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name); } catch (Exception swallowed) { Logs.Debug(swallowed); } }
        public static void CopyCurrentTime() { Clip(DateTime.Now.ToString("hh:mm:ss tt")); }
        public static void CopyHeadPosition() { try { Clip(References.LocalRig.head.rigTarget.position.ToString()); } catch (Exception swallowed) { Logs.Debug(swallowed); } }
        public static void CopyBodyPosition() { try { Clip(References.LocalRig.transform.position.ToString()); } catch (Exception swallowed) { Logs.Debug(swallowed); } }
        public static void ClearClipboard() { GUIUtility.systemCopyBuffer = ""; Notifications.Send("clip cleared", 2); }
        public static void CopyMyFps() { try { Clip((1f / Mathf.Max(0.0001f, Time.smoothDeltaTime)).ToString("0")); } catch (Exception swallowed) { Logs.Debug(swallowed); } }
        public static void CopyMyScale() { try { Clip(References.LocalRig.transform.localScale.ToString("0.00")); } catch (Exception swallowed) { Logs.Debug(swallowed); } }

        private static readonly Dictionary<string, float> overlayDelays = new Dictionary<string, float>();

        private static bool OverlayDue(string key, float delay = 0.05f)
        {
            if (Notifications.information.ContainsKey(key) && overlayDelays.TryGetValue(key, out float next) && Time.unscaledTime < next)
                return false;

            overlayDelays[key] = Time.unscaledTime + delay;
            return true;
        }

        public static void CoordinateOverlay() { if (!OverlayDue("xyz")) return; try { Notifications.information["xyz"] = References.LocalRig.transform.position.ToString("0.0"); } catch (Exception swallowed) { Logs.Debug(swallowed); } }
        public static void HeadingOverlay() { if (!OverlayDue("yaw")) return; try { Notifications.information["yaw"] = ((int)References.LocalRig.transform.eulerAngles.y).ToString(); } catch (Exception swallowed) { Logs.Debug(swallowed); } }
        public static void MemoryOverlay() { if (!OverlayDue("mem", 0.25f)) return; try { using var process = System.Diagnostics.Process.GetCurrentProcess(); Notifications.information["mem"] = (process.WorkingSet64 / 1048576) + "mb"; } catch (Exception swallowed) { Logs.Debug(swallowed); } }
        public static void SceneOverlay() { if (!OverlayDue("scene")) return; try { Notifications.information["scene"] = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name; } catch (Exception swallowed) { Logs.Debug(swallowed); } }
        public static void FrameCounterOverlay() { if (!OverlayDue("frames")) return; Notifications.information["frames"] = Time.frameCount.ToString(); }
        public static void NicknameOverlay() { Notifications.information["nick"] = PhotonNetwork.NickName; }
        public static void ColorOverlay() { if (!OverlayDue("color")) return; try { Notifications.information["color"] = Hexify(References.LocalRig.playerColor); } catch (Exception swallowed) { Logs.Debug(swallowed); } }
        public static void MasterNameOverlay() { try { Notifications.information["host"] = PhotonNetwork.MasterClient?.NickName ?? ""; } catch (Exception swallowed) { Logs.Debug(swallowed); } }
        public static void HeartbeatOverlay()
        {
            if (Time.frameCount % 60 != 0) return;
            Notifications.information["beat"] = Time.frameCount % 120 == 0 ? "bump" : "..";
        }
        public static void NicknameLengthOverlay() { if (!OverlayDue("nicklen")) return; Notifications.information["nicklen"] = PhotonNetwork.NickName.Length + " chars"; }
        public static void GravityOverlay() { if (!OverlayDue("grav")) return; Notifications.information["grav"] = Physics.gravity.y.ToString("0.0"); }
        public static void TimeScaleOverlay() { if (!OverlayDue("timescale")) return; Notifications.information["timescale"] = Time.timeScale.ToString("0.00"); }

        public static void HideCoordinateOverlay() { Notifications.information.Remove("xyz"); }
        public static void HideHeadingOverlay() { Notifications.information.Remove("yaw"); }
        public static void HideMemoryOverlay() { Notifications.information.Remove("mem"); }
        public static void HideSceneOverlay() { Notifications.information.Remove("scene"); }
        public static void HideFrameCounterOverlay() { Notifications.information.Remove("frames"); }
        public static void HideNicknameOverlay() { Notifications.information.Remove("nick"); }
        public static void HideColorOverlay() { Notifications.information.Remove("color"); }
        public static void HideMasterNameOverlay() { Notifications.information.Remove("host"); }
        public static void HideHeartbeatOverlay() { Notifications.information.Remove("beat"); }
        public static void HideNicknameLengthOverlay() { Notifications.information.Remove("nicklen"); }
        public static void HideGravityOverlay() { Notifications.information.Remove("grav"); }
        public static void HideTimeScaleOverlay() { Notifications.information.Remove("timescale"); }

        public static void NoclipDash()
        {
            try
            {
                if (rightPrimary)
                {
                    References.BodyCollider.enabled = false;
                    References.HeadCollider.enabled = false;
                    References.Rigidbody.AddForce(References.LocalRig.transform.forward * 12f, ForceMode.Acceleration);
                    NoclipDashRestore = true;
                }
                else if (NoclipDashRestore)
                {
                    References.BodyCollider.enabled = true;
                    References.HeadCollider.enabled = true;
                    NoclipDashRestore = false;
                }
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }
        public static void NoclipDashOff()
        {
            try { References.BodyCollider.enabled = true; References.HeadCollider.enabled = true; NoclipDashRestore = false; } catch (Exception swallowed) { Logs.Debug(swallowed); }
        }

        public static void DashFly()
        {
            try
            {
                if (rightPrimary)
                {
                    References.Rigidbody.useGravity = false;
                    References.Rigidbody.linearVelocity = References.LocalRig.transform.forward * 8f;
                }
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }
        public static void DashFlyOff()
        {
            try { References.Rigidbody.useGravity = true; } catch (Exception swallowed) { Logs.Debug(swallowed); }
        }

        public static void AirStuck()
        {
            try
            {
                if (rightPrimary)
                {
                    References.Rigidbody.useGravity = false;
                    References.Rigidbody.linearVelocity = Vector3.zero;
                    ReverseVelocityRestore = true;
                }
                else if (ReverseVelocityRestore)
                {
                    References.Rigidbody.useGravity = true;
                    ReverseVelocityRestore = false;
                }
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }
        public static void AirStuckOff()
        {
            try { References.Rigidbody.useGravity = true; ReverseVelocityRestore = false; } catch (Exception swallowed) { Logs.Debug(swallowed); }
        }

        public static void DataGun()
        {
            try
            {
                GunLibrary.Target(t =>
                {
                    if (t == null) return;
                    var np = GetPlayerFromVRRig(t);
                    string info = "nick: " + np.NickName + "\nid: " + np.UserId + "\ncolor: " + Hexify(t.playerColor) + "\nactor: " + np.ActorNumber;
                    GUIUtility.systemCopyBuffer = info;
                    Notifications.Send("data copied for " + np.NickName, 3);
                });
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }

        public static void PropertyViewer()
        {
            try
            {
                var props = PhotonNetwork.CurrentRoom.CustomProperties;
                var lines = new List<string>();
                foreach (var k in props.Keys) lines.Add(k + "=" + props[k]);
                GUIUtility.systemCopyBuffer = string.Join("\n", lines);
                Notifications.Send("room props: " + lines.Count + " keys copied", 3);
            }
            catch { Notifications.Send("not in room", 2); }
        }

        public static void PlayerPropertyViewer()
        {
            try
            {
                var lines = new List<string>();
                foreach (var p in PhotonNetwork.PlayerList)
                {
                    lines.Add("[" + p.NickName + "]");
                    if (p.CustomProperties != null)
                        foreach (var k in p.CustomProperties.Keys)
                            lines.Add("  " + k + "=" + p.CustomProperties[k]);
                }
                GUIUtility.systemCopyBuffer = string.Join("\n", lines);
                Notifications.Send("player props copied for " + PhotonNetwork.PlayerList.Length + " players", 3);
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }

        static List<GameObject> DroppedPlatforms = new List<GameObject>();
        static float LastPlatformTime;
        static float LastLaunchTime;

        public static void Backwards()
        {
            try
            {
                var v = References.Rigidbody.linearVelocity;
                References.Rigidbody.linearVelocity = new Vector3(-v.x, v.y, -v.z);
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }

        public static void Launch()
        {
            try
            {
                if (!rightPrimary || Time.time - LastLaunchTime < 0.6f) return;
                LastLaunchTime = Time.time;
                var v = References.Rigidbody.linearVelocity;
                References.Rigidbody.linearVelocity = new Vector3(v.x, LaunchStrengthIndex, v.z);
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }

        public static void DropPlatform()
        {
            try
            {
                if (!rightPrimary || Time.time - LastPlatformTime < 0.4f) return;
                LastPlatformTime = Time.time;
                var plat = GameObject.CreatePrimitive(PrimitiveType.Cube);
                plat.transform.position = References.LocalRig.transform.position + Vector3.down * 0.4f;
                plat.transform.localScale = new Vector3(1.5f, 0.1f, 1.5f);
                var rb = plat.AddComponent<Rigidbody>();
                rb.isKinematic = true;
                DroppedPlatforms.Add(plat);
                if (DroppedPlatforms.Count > 12) { var old = DroppedPlatforms[0]; DroppedPlatforms.RemoveAt(0); if (old != null) UnityEngine.Object.Destroy(old); }
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }
        public static void DropPlatformOff()
        {
            try { foreach (var p in DroppedPlatforms) if (p != null) UnityEngine.Object.Destroy(p); DroppedPlatforms.Clear(); } catch (Exception swallowed) { Logs.Debug(swallowed); }
        }

        public static void RejoinRoom()
        {
            try
            {
                var room = PhotonNetwork.CurrentRoom?.Name;
                if (string.IsNullOrEmpty(room)) { Notifications.Send("not in a room", 2); return; }
                iiMenu.Libraries.Networking.Rooms.JoinRoom(room, GorillaNetworking.JoinType.Solo);
                Notifications.Send("rejoining " + room, 2);
            }
            catch { Notifications.Send("rejoin failed", 2); }
        }

        public static void ForceRigidbodySync() { try { References.Player.ForceRigidBodySync(); } catch (Exception swallowed) { Logs.Debug(swallowed); } }
        public static void ResetRigHands() { try { References.Player.ResetHands(); } catch (Exception swallowed) { Logs.Debug(swallowed); } }
        public static void ResetRigidbodyInterpolation() { try { References.Player.ResetRigidbodyInterpolation(); } catch (Exception swallowed) { Logs.Debug(swallowed); } }
        public static void MaximumSlip() { try { References.Player.SetMaximumSlipThisFrame(); } catch (Exception swallowed) { Logs.Debug(swallowed); } }
        public static void TeleportToOrigin() { try { References.Player.TeleportTo(Vector3.zero, Quaternion.identity); } catch (Exception swallowed) { Logs.Debug(swallowed); } }

        static Rigidbody GetRigidbody() { try { return References.Rigidbody; } catch { return null; } }
        public static float? lockHeightY;
        public static void LockHeight() { try { var rb = GetRigidbody(); if (rb != null) { lockHeightY ??= rb.position.y; Vector3 p = rb.position; rb.position = new Vector3(p.x, lockHeightY.Value, p.z); rb.linearVelocity = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z); } } catch (Exception swallowed) { Logs.Debug(swallowed); } }
        public static void TeleportUp() { try { References.Player.TeleportTo(References.LocalRig.transform.position + Vector3.up * TeleportDistanceIndex, References.LocalRig.transform.rotation); } catch (Exception swallowed) { Logs.Debug(swallowed); } }
        public static void TeleportDown() { try { References.Player.TeleportTo(References.LocalRig.transform.position + Vector3.down * TeleportDistanceIndex, References.LocalRig.transform.rotation); } catch (Exception swallowed) { Logs.Debug(swallowed); } }
        public static void FastTurn() { try { References.Player.Turn(Time.deltaTime * 180f); } catch (Exception swallowed) { Logs.Debug(swallowed); } }
        public static void ReverseTurn() { try { References.Player.Turn(Time.deltaTime * -180f); } catch (Exception swallowed) { Logs.Debug(swallowed); } }

        public static int TagRadiusIndex = 30;
        public static int VelBoostIndex = 12;
        public static int TeleportDistanceIndex = 10;
        public static int LaunchStrengthIndex = 14;
        public static void SetTagRadius(int v) => TagRadiusIndex = v;
        public static void SetVelBoost(int v) { VelBoostIndex = v; iiMenu.Patches.Locomotion.VelMaxBoost.Multiplier = v / 10f; }
        public static void SetTeleportDistance(int v) => TeleportDistanceIndex = v;
        public static void SetLaunchStrength(int v) => LaunchStrengthIndex = v;
        public static void TagRadius() { try { GorillaTagger.Instance.SetTagRadiusOverrideThisFrame(TagRadiusIndex / 10f); } catch (Exception swallowed) { Logs.Debug(swallowed); } }
        public static void RumbleHands() { try { GorillaTagger.Instance.StartVibration(true, 1f, 0.05f); GorillaTagger.Instance.StartVibration(false, 1f, 0.05f); } catch (Exception swallowed) { Logs.Debug(swallowed); } }
        public static void FreezeRightHand() { try { References.Player.TempFreezeHand(false, 0.1f); } catch (Exception swallowed) { Logs.Debug(swallowed); } }
        public static void FreezeLeftHand() { try { References.Player.TempFreezeHand(true, 0.1f); } catch (Exception swallowed) { Logs.Debug(swallowed); } }
    }

    public static class Echolocation
    {
        public static readonly string[] ModeNames = { "Sound", "Movement" };
        public static int modeIndex;

        public static void ApplyMode(int index) => modeIndex = index;

        private const float PingSpeed = 20f;
        private const float PingRange = 18f;
        private const float LitTime = 1.5f;
        private const float MovementThreshold = 1.5f;
        private const float LoudnessThreshold = 0.15f;
        private const int MaxPings = 24;

        private struct Ping
        {
            public Vector3 position;
            public float start;
            public float previousRadius;
            public List<Hit> hits;
        }

        private struct Hit
        {
            public int index;
            public float distance;
        }

        private static readonly List<Ping> pings = new List<Ping>();
        private static readonly Stack<List<Hit>> hitPool = new Stack<List<Hit>>();
        private static readonly Dictionary<VRRig, float> nextPing = new Dictionary<VRRig, float>();
        private static readonly Dictionary<VRRig, Vector3> lastPosition = new Dictionary<VRRig, Vector3>();

        private static Renderer[] renderers = new Renderer[0];
        private static Bounds[] bounds = new Bounds[0];
        private static float[] litUntil = new float[0];
        private static bool[] visible = new bool[0];
        private static float nextScan;
        private static bool wasInRoom;

        private static bool cameraSaved;
        private static CameraClearFlags previousClearFlags;
        private static Color previousBackground;

        private static bool IsEnvironment(MeshRenderer renderer, GameObject[] uis)
        {
            if (!renderer.enabled || renderer.gameObject.layer == 5 || renderer.GetComponentInParent<VRRig>() != null)
                return false;

            foreach (GameObject ui in uis)
                if (ui != null && renderer.transform.IsChildOf(ui.transform))
                    return false;

            return !renderer.TryGetComponent(out TMPro.TMP_Text _);
        }

        private static void Scan()
        {
            Restore();

            GameObject[] uis = { menu, menuBackground, canvasObj };
            List<Renderer> found = new List<Renderer>();
            foreach (MeshRenderer renderer in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                if (IsEnvironment(renderer, uis))
                    found.Add(renderer);

            renderers = found.ToArray();
            bounds = new Bounds[renderers.Length];
            litUntil = new float[renderers.Length];
            visible = new bool[renderers.Length];

            for (int i = 0; i < renderers.Length; i++)
            {
                bounds[i] = renderers[i].bounds;
                renderers[i].enabled = false;
            }

            for (int i = 0; i < pings.Count; i++)
            {
                Ping ping = pings[i];
                ReleaseHits(ping);
                ping.hits = null;
                pings[i] = ping;
            }
        }

        private static void ReleaseHits(Ping ping)
        {
            if (ping.hits == null)
                return;

            ping.hits.Clear();
            hitPool.Push(ping.hits);
        }

        private static void RemovePing(int index)
        {
            ReleaseHits(pings[index]);
            pings.RemoveAt(index);
        }

        private static List<Hit> FindHits(Ping ping)
        {
            List<Hit> hits = hitPool.Count > 0 ? hitPool.Pop() : new List<Hit>();
            float reachedSqr = ping.previousRadius * ping.previousRadius;

            for (int i = 0; i < bounds.Length; i++)
            {
                float distance = bounds[i].SqrDistance(ping.position);
                if (distance > reachedSqr && distance <= PingRange * PingRange)
                    hits.Add(new Hit { index = i, distance = distance });
            }

            return hits;
        }

        private static void Restore()
        {
            foreach (Renderer renderer in renderers)
                if (renderer != null)
                    renderer.enabled = true;

            renderers = new Renderer[0];
        }

        private static void AddPing(Vector3 position)
        {
            if (pings.Count >= MaxPings)
                RemovePing(0);

            pings.Add(new Ping { position = position, start = Time.time });
        }

        private static bool Throttled(VRRig rig, float interval)
        {
            if (nextPing.TryGetValue(rig, out float next) && Time.time < next)
                return true;

            nextPing[rig] = Time.time + interval;
            return false;
        }

        public static void OnHandTap(VRRig rig, bool leftHand)
        {
            if (!enabled || modeIndex != 0 || rig == null || Throttled(rig, 0.1f))
                return;

            AddPing((leftHand ? rig.leftHandTransform : rig.rightHandTransform).position);
        }

        private static bool enabled;

        public static void Enable() => enabled = true;

        public static void Update()
        {
            Camera camera = References.MainCamera;
            if (camera != null)
            {
                if (!cameraSaved)
                {
                    cameraSaved = true;
                    previousClearFlags = camera.clearFlags;
                    previousBackground = camera.backgroundColor;
                }

                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
            }

            bool inRoom = Networking.InRoom;
            if (renderers.Length == 0 || inRoom != wasInRoom || Time.time > nextScan)
            {
                wasInRoom = inRoom;
                nextScan = Time.time + 20f;
                Scan();
            }

            if (!Manager.GetIndex("Chams").enabled)
                Visual.Chams();

            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (rig == null)
                    continue;

                if (modeIndex == 0)
                {
                    if (rig.GetRecorderLoudness() > LoudnessThreshold && !Throttled(rig, 0.4f))
                        AddPing(rig.transform.position);
                }
                else
                {
                    Vector3 position = rig.transform.position;
                    if (lastPosition.TryGetValue(rig, out Vector3 previous) && Time.deltaTime > 0f &&
                        Vector3.Distance(position, previous) / Time.deltaTime > MovementThreshold && !Throttled(rig, 0.35f))
                        AddPing(position);

                    lastPosition[rig] = position;
                }
            }

            for (int i = pings.Count - 1; i >= 0; i--)
                if ((Time.time - pings[i].start) * PingSpeed > PingRange)
                    RemovePing(i);

            for (int p = 0; p < pings.Count; p++)
            {
                Ping ping = pings[p];
                float radius = (Time.time - ping.start) * PingSpeed;
                float sqr = radius * radius;
                List<Hit> hits = ping.hits ??= FindHits(ping);

                for (int i = hits.Count - 1; i >= 0; i--)
                {
                    if (hits[i].distance > sqr)
                        continue;

                    litUntil[hits[i].index] = Time.time + LitTime;
                    hits[i] = hits[hits.Count - 1];
                    hits.RemoveAt(hits.Count - 1);
                }

                ping.previousRadius = radius;
                pings[p] = ping;
            }

            float now = Time.time;
            for (int i = 0; i < renderers.Length; i++)
            {
                bool shouldShow = now < litUntil[i];
                if (shouldShow == visible[i] || renderers[i] == null)
                    continue;

                visible[i] = shouldShow;
                renderers[i].enabled = shouldShow;
            }

            if (nextPing.Count > 64)
            {
                nextPing.Clear();
                lastPosition.Clear();
            }
        }

        public static void Disable()
        {
            enabled = false;
            Restore();
            pings.Clear();
            hitPool.Clear();
            nextPing.Clear();
            lastPosition.Clear();

            Camera camera = References.MainCamera;
            if (cameraSaved && camera != null)
            {
                camera.clearFlags = previousClearFlags;
                camera.backgroundColor = previousBackground;
            }
            cameraSaved = false;

            if (!Manager.GetIndex("Chams").enabled)
                Visual.DisableShaderChams();
        }
    }

    [HarmonyPatch(typeof(VRRig), "PlayHandTapLocal")]
    public class EcholocationHandTap
    {
        public static void Postfix(VRRig __instance, bool __1) =>
            Echolocation.OnHandTap(__instance, __1);
    }
}