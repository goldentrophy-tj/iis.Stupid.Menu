/*
 * ii's Stupid Menu  Modules/Classes/GunLibrary.cs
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

using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Frontend;
using iiMenu.Frontend.Classes;
using iiMenu.Libraries.Controls;
using System;
using System.Collections.Generic;
using UnityEngine;
using static iiMenu.Extensions.GameObj;
using static iiMenu.Frontend.Settings;
using static iiMenu.Libraries.Controls.Controllers;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes
{
    public static class GunLibrary
    {
        public sealed class GunSettings
        {
            public bool locks;

            public Func<bool> when;

            public Action onIdle;

            public int? layerMask;
        }

        public static Module RunningModule;
        public static bool disableGunWarning;

        private static int gunModFrame = -1;
        private static readonly List<string> gunModsThisFrame = new List<string>();
        private static string lastGunWarning;
        private static float lastGunAimTime;

        private static void TrackGunMod()
        {
            if (gunModFrame != Time.frameCount)
            {
                gunModFrame = Time.frameCount;
                gunModsThisFrame.Clear();
            }

            string name = RunningModule?.name;
            if (name == null || gunModsThisFrame.Contains(name))
                return;

            gunModsThisFrame.Add(name);

            if (Time.time - lastGunAimTime > 2f)
                lastGunWarning = null;

            lastGunAimTime = Time.time;

            if (gunModsThisFrame.Count < 2 || disableGunWarning)
                return;

            string list = string.Join(", ", gunModsThisFrame);
            if (list == lastGunWarning)
                return;

            lastGunWarning = list;
            iiMenu.Libraries.Interface.Notifications.SendFormat("yellow", "WARNING", $"You have {gunModsThisFrame.Count} gun mods enabled: {list}. These mods may collide.");
        }

        public static void Aim(Action<(RaycastHit Ray, GameObject NewPointer)> action, GunSettings settings = null)
        {
            if (GetGunInput(false))
            {
                TrackGunMod();
                action(RenderGun(settings?.layerMask));
            }
            else
                settings?.onIdle?.Invoke();
        }

        public static void Target(Action<VRRig> action, GunSettings settings = null)
        {
            bool locks = settings != null && settings.locks;

            GunLibrary.Aim(gunData =>
            {
                if (locks && gunLocked && lockTarget != null)
                    action(lockTarget);

                if (GetGunInput(true) && (locks || settings?.when == null || settings.when()))
                {
                    VRRig gunTarget = gunData.Ray.collider?.GetComponentInParent<VRRig>();
                    if (gunTarget && !gunTarget.IsLocal())
                    {
                        if (locks)
                        {
                            gunLocked = true;
                            lockTarget = gunTarget;
                        }
                        else
                            action(gunTarget);
                    }
                }

            }, new GunLibrary.GunSettings
            {
                onIdle = () =>
                {
                    if (locks)
                    {
                        if (gunLocked)
                            gunLocked = false;
                    }
                    else
                        settings?.onIdle?.Invoke();

                },
                layerMask = settings?.layerMask
            });
        }

        public static void Point(Action<GameObject> action, GunSettings settings = null)
        {
            GunLibrary.Aim(gunData =>
            {
                if (GetGunInput(true) && (settings?.when == null || settings.when()))
                    action(gunData.NewPointer);

            }, new GunLibrary.GunSettings { onIdle = () => { settings?.onIdle?.Invoke(); }, layerMask = settings?.layerMask });
        }

        private static readonly List<float> volumeArchive = new List<float>();
        private static Vector3 GunPositionSmoothed = Vector3.zero;

        public static GameObject GunPointer;
        public static LineRenderer GunLine;

        private static int renderedFrame = -1;
        private static int? renderedMask;
        private static (RaycastHit Ray, GameObject NewPointer) renderedGun;

        public static (RaycastHit Ray, GameObject NewPointer) RenderGun(int? overrideLayerMask = null)
        {
            if (renderedFrame == Time.frameCount && renderedMask == overrideLayerMask && renderedGun.NewPointer != null)
                return renderedGun;

            renderedGun = RenderGunOnce(overrideLayerMask);
            renderedFrame = Time.frameCount;
            renderedMask = overrideLayerMask;
            return renderedGun;
        }

        private static (RaycastHit Ray, GameObject NewPointer) RenderGunOnce(int? overrideLayerMask)
        {
            GunSpawned = true;
            Transform GunTransform = SwapGunHand ? References.LeftHand : References.RightHand;

            Vector3 StartPosition = GunTransform.position;
            Vector3 Direction = GunTransform.forward;

            Vector3 Up = -GunTransform.up;
            Vector3 Right = GunTransform.right;

            switch (GunDirection)
            {
                case 1:
                    Up = GunTransform.forward;
                    Direction = -GunTransform.up;
                    break;
                case 2:
                    Up = GunTransform.forward;
                    Right = -GunTransform.up;
                    Direction = GunTransform.right * (SwapGunHand ? 1f : -1f);
                    break;
                case 3:
                    var (_, _, up, forward, right) = SwapGunHand ? Controllers.GetTrueLeftHand() : Controllers.GetTrueRightHand();

                    Up = up;
                    Right = right;
                    Direction = forward;
                    break;
                case 4:
                    Up = References.HeadCollider.transform.up;
                    Right = References.HeadCollider.transform.right;
                    Direction = References.HeadCollider.transform.forward;
                    StartPosition = References.HeadCollider.transform.position + Up * 0.1f;
                    break;
            }

            if (GiveGunTarget != null)
            {
                GunTransform = SwapGunHand ? GiveGunTarget.leftHandTransform : GiveGunTarget.rightHandTransform;

                StartPosition = GunTransform.position;
                Direction = GunTransform.up;

                Up = GunTransform.forward;
                Right = GunTransform.right;
            }

            if (GiveGunTarget == null && !gunLocked)
                Direction = AssistDirection(StartPosition, Direction);
            else
                assistStartTime = -1f;

            Physics.Raycast(StartPosition + Direction / 4f * (scaleWithPlayer ? References.Player.scale : 1f), Direction, out var Ray, 512f, overrideLayerMask ?? NoInvisLayerMask());

            if (shouldBePC)
                UI.AimGunAtMouse(out Ray, ref Direction, overrideLayerMask);
            Vector3 EndPosition = gunLocked ? lockTarget.transform.position : Ray.point;

            if (EndPosition == Vector3.zero)
                EndPosition = StartPosition + Direction * 512f;

            if (SmoothGunPointer)
            {
                GunPositionSmoothed = Vector3.Lerp(GunPositionSmoothed, EndPosition, Time.deltaTime * 6f);
                EndPosition = GunPositionSmoothed;
            }

            if (GunPointer != null && gunPointerShape != builtPointerShape)
            {
                UnityEngine.Object.Destroy(GunPointer);
                GunPointer = null;
            }

            if (GunPointer == null)
            {
                GunPointer = GameObject.CreatePrimitive(GunPointerShapes[gunPointerShape]);
                builtPointerShape = gunPointerShape;
            }

            GunPointer.SetActive(true);
            GunPointer.transform.localScale = (gunPointerShape >= 2 ? new Vector3(1f, 0.5f, 1f) : Vector3.one) * gunPointerSize * (scaleWithPlayer ? References.Player.scale : 1f);
            GunPointer.transform.position = EndPosition;
            GunPointer.transform.rotation = gunPointerShape == 0
                ? Quaternion.identity
                : Quaternion.AngleAxis(Time.time * 38f, new Vector3(0.3f, 1f, 0.2f)) * Quaternion.AngleAxis(Time.time * 21f, new Vector3(1f, 0.1f, 0.6f)) * Quaternion.AngleAxis(Mathf.Sin(Time.time * 0.8f) * 25f, Vector3.right);

            Renderer PointerRenderer = GunPointer.GetComponent<Renderer>();

            if (PointerRenderer.sharedMaterial.shader.name != "GUI/Text Shader")
                PointerRenderer.material.shader = GameObj.FindShader("GUI/Text Shader");

            Color pointerColor = gunLocked || GetGunInput(true) ? buttonColors[1].GetCurrentColor() : buttonColors[0].GetCurrentColor();
            pointerColor.a = gunAlpha;
            PointerRenderer.material.color = pointerColor;

            if (disableGunPointer)
                PointerRenderer.enabled = false;

            if (GunParticles && (GetGunInput(true) || gunLocked))
            {
                GameObject Particle = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Particle.transform.position = EndPosition;
                Particle.transform.localScale = Vector3.one * (0.025f * (scaleWithPlayer ? References.Player.scale : 1f));
                Particle.GetComponent<Renderer>().material.shader = GameObj.FindShader("GUI/Text Shader");
                Particle.AddComponent<CustomParticle>();
                UnityEngine.Object.Destroy(Particle.GetComponent<Collider>());
            }

            Collider gunPointerCollider = GunPointer.GetComponent<Collider>();
            if (gunPointerCollider != null)
                UnityEngine.Object.Destroy(gunPointerCollider);

            if (disableGunLine) return (Ray, GunPointer);
            if (GunLine == null)
            {
                GameObject line = new GameObject("iiMenu_GunLine");
                GunLine = line.AddComponent<LineRenderer>();
            }

            GunLine.gameObject.SetActive(true);
            if (GunLine.material.shader.name != "GUI/Text Shader")
                GunLine.material.shader = GameObj.FindShader("GUI/Text Shader");
            Color lineStart = backgroundColor.GetCurrentColor();
            Color lineEnd = backgroundColor.GetCurrentColor(0.5f);
            lineStart.a = gunAlpha;
            lineEnd.a = gunAlpha;
            GunLine.startColor = lineStart;
            GunLine.endColor = lineEnd;
            GunLine.startWidth = gunLineWidth * (scaleWithPlayer ? References.Player.scale : 1f);
            GunLine.endWidth = gunLineWidth * (scaleWithPlayer ? References.Player.scale : 1f);
            GunLine.useWorldSpace = true;
            if (smoothLines)
            {
                GunLine.numCapVertices = 10;
                GunLine.numCornerVertices = 5;
            }
            if (gunVariation != 9)
            {
                GunLine.positionCount = 2;
                GunLine.SetPosition(0, StartPosition);
                GunLine.SetPosition(1, EndPosition);
            }
            int Step = GunLineQuality;
            switch (gunVariation)
            {
                case 1:
                    if (GetGunInput(true) || gunLocked)
                    {
                        GunLine.positionCount = Step;
                        GunLine.SetPosition(0, StartPosition);

                        for (int i = 1; i < Step - 1; i++)
                        {
                            Vector3 Position = Vector3.Lerp(StartPosition, EndPosition, i / (Step - 1f));
                            GunLine.SetPosition(i, Position + (Random.Range(0f, 1f) > 0.75f ? new Vector3(Random.Range(-0.1f, 0.1f), Random.Range(-0.1f, 0.1f), Random.Range(-0.1f, 0.1f)) : Vector3.zero));
                        }

                        GunLine.SetPosition(Step - 1, EndPosition);
                    }
                    break;
                case 2:
                    if (GetGunInput(true) || gunLocked)
                    {
                        GunLine.positionCount = Step;
                        GunLine.SetPosition(0, StartPosition);

                        for (int i = 1; i < Step - 1; i++)
                        {
                            float value = i / (float)Step * 50f;

                            Vector3 Position = Vector3.Lerp(StartPosition, EndPosition, i / (Step - 1f));
                            GunLine.SetPosition(i, Position + Up * (Mathf.Sin(Time.time * -10f + value) * 0.1f));
                        }

                        GunLine.SetPosition(Step - 1, EndPosition);
                    }
                    break;
                case 3:
                    if (GetGunInput(true) || gunLocked)
                    {
                        GunLine.positionCount = Step;
                        GunLine.SetPosition(0, StartPosition);

                        for (int i = 1; i < Step - 1; i++)
                        {
                            Vector3 Position = Vector3.Lerp(StartPosition, EndPosition, i / (Step - 1f));
                            GunLine.SetPosition(i, new Vector3(Mathf.Round(Position.x * 25f) / 25f, Mathf.Round(Position.y * 25f) / 25f, Mathf.Round(Position.z * 25f) / 25f));
                        }

                        GunLine.SetPosition(Step - 1, EndPosition);
                    }
                    break;
                case 4:
                    Step = GunLineQuality / 2;

                    if (GetGunInput(true) || gunLocked)
                    {
                        GunLine.positionCount = Step;
                        GunLine.SetPosition(0, StartPosition);

                        for (int i = 1; i < Step - 1; i++)
                        {
                            Vector3 Position = Vector3.Lerp(StartPosition, EndPosition, i / (Step - 1f));
                            GunLine.SetPosition(i, Position + Up * (Mathf.Sin(Time.time * 10f) * (i % 2 == 0 ? 0.1f : -0.1f)));
                        }

                        GunLine.SetPosition(Step - 1, EndPosition);
                    }
                    break;
                case 5:
                    if (GetGunInput(true) || gunLocked)
                    {
                        GunLine.positionCount = Step;
                        GunLine.SetPosition(0, StartPosition);

                        for (int i = 1; i < Step - 1; i++)
                        {
                            float value = i / (float)Step * 50f;

                            Vector3 Position = Vector3.Lerp(StartPosition, EndPosition, i / (Step - 1f));
                            GunLine.SetPosition(i, Position + Right * (Mathf.Cos(Time.time * -10f + value) * 0.1f) + Up * (Mathf.Sin(Time.time * -10f + value) * 0.1f));
                        }

                        GunLine.SetPosition(Step - 1, EndPosition);
                    }
                    break;
                case 6:
                    if (GetGunInput(true) || gunLocked)
                    {
                        GunLine.positionCount = Step;
                        GunLine.SetPosition(0, StartPosition);

                        for (int i = 1; i < Step - 1; i++)
                        {
                            float value = i / (float)Step * 15f;
                            GunLine.SetPosition(i, Vector3.Lerp(StartPosition, EndPosition, i / (Step - 1f)) + Up * (Mathf.Abs(Mathf.Sin(Time.time * -10f + value)) * 0.3f));
                        }

                        GunLine.SetPosition(Step - 1, EndPosition);
                    }
                    break;
                case 7:
                    if (GetGunInput(true) || gunLocked)
                    {
                        float audioSize = 0f;

                        if (gunLocked)
                        {
                            GorillaSpeakerLoudness targetRecorder = lockTarget.GetComponent<GorillaSpeakerLoudness>();
                            if (targetRecorder != null)
                                audioSize += targetRecorder.Loudness * 3f;
                        }

                        GorillaSpeakerLoudness localRecorder = References.LocalRig.GetComponent<GorillaSpeakerLoudness>();
                        if (localRecorder != null)
                            audioSize += localRecorder.Loudness * 3f;

                        if (volumeArchive.Count > Step)
                            volumeArchive.RemoveAt(volumeArchive.Count - 1);

                        GunLine.positionCount = Step;
                        GunLine.SetPosition(0, StartPosition);

                        for (int i = 1; i < Step - 1; i++)
                        {
                            Vector3 Position = Vector3.Lerp(StartPosition, EndPosition, i / (Step - 1f));
                            GunLine.SetPosition(i, Position + Up * ((i >= volumeArchive.Count ? 0 : volumeArchive[i]) * (i % 2 == 0 ? 1f : -1f)));
                        }

                        GunLine.SetPosition(Step - 1, EndPosition);
                    }
                    break;
                case 8:
                    Vector3 BaseMid = Vector3.Lerp(StartPosition, EndPosition, 0.5f);

                    float angle = Time.time * 3f;
                    Vector3 wobbleOffset = Up * (Mathf.Sin(angle) * 0.15f) + Right * (Mathf.Cos(angle * 1.3f) * 0.15f);
                    Vector3 targetMid = BaseMid + wobbleOffset;

                    if (MidPosition == Vector3.zero) MidPosition = targetMid;

                    Vector3 force = (targetMid - MidPosition) * 40f;
                    MidVelocity += force * Time.deltaTime;
                    MidVelocity *= Mathf.Exp(-6f * Time.deltaTime);
                    MidPosition += MidVelocity * Time.deltaTime;

                    GunLine.positionCount = Step;
                    GunLine.SetPosition(0, StartPosition);

                    Vector3[] points = new Vector3[Step];
                    for (int i = 0; i < Step; i++)
                    {
                        float t = (float)i / (Step - 1);
                        points[i] = Mathf.Pow(1 - t, 2) * StartPosition +
                                    2 * (1 - t) * t * MidPosition +
                                    Mathf.Pow(t, 2) * EndPosition;
                    }

                    GunLine.positionCount = Step;
                    GunLine.SetPositions(points);
                    break;
                case 9:
                    GunLine.positionCount = Step;

                    RopePhysics physics = GunLine.gameObject.GetComponent<RopePhysics>();
                    if (physics == null)
                    {
                        for (int i = 0; i < Step; i++)
                        {
                            Vector3 Position = Vector3.Lerp(StartPosition, EndPosition, i / (Step - 1f));
                            GunLine.SetPosition(i, Position);
                        }

                        physics = GunLine.gameObject.AddComponent<RopePhysics>();
                    }

                    physics.segmentLength = Vector3.Distance(StartPosition, EndPosition) / (Step - 1) * (GetGunInput(true) || gunLocked ? 1.1f : 1.2f);
                    physics.SetStartPosition(StartPosition);
                    physics.SetEndPosition(EndPosition);
                    break;
            }

            return (Ray, GunPointer);
        }

        public static int gunAssistIndex;
        public static readonly string[] GunAssistNames = { "Off", "Low", "Medium", "High" };
        private static readonly float[] GunAssistDelays = { 0f, 4f, 2.5f, 1.5f };
        private static readonly float[] GunAssistRamps = { 0f, 6f, 4f, 2.5f };
        public static void ApplyGunAssist(int index) => gunAssistIndex = Mathf.Clamp(index, 0, GunAssistNames.Length - 1);

        private static float assistStartTime = -1f;
        private static float assistLastTime;

        private static Vector3 AssistDirection(Vector3 start, Vector3 direction)
        {
            if (gunAssistIndex <= 0)
                return direction;

            if (assistStartTime < 0f || Time.time - assistLastTime > 0.25f)
                assistStartTime = Time.time;
            assistLastTime = Time.time;

            float progress = Mathf.Clamp01((Time.time - assistStartTime - GunAssistDelays[gunAssistIndex]) / GunAssistRamps[gunAssistIndex]);
            if (progress <= 0f)
                return direction;

            VRRig closest = null;
            Vector3 closestPoint = Vector3.zero;
            float closestAngle = 45f;
            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (rig == null || rig.IsLocal() || rig.headMesh == null)
                    continue;

                Vector3 point = rig.headMesh.transform.position - Vector3.up * 0.2f * rig.scaleFactor;
                float angle = Vector3.Angle(direction, point - start);
                if (angle < closestAngle)
                {
                    closestAngle = angle;
                    closest = rig;
                    closestPoint = point;
                }
            }

            if (closest == null)
                return direction;

            float blend = (Mathf.Pow(8f, progress) - 1f) / 7f;
            return Vector3.Slerp(direction, (closestPoint - start).normalized, blend);
        }

        private static VRRig _giveGunTarget;
        public static VRRig GiveGunTarget
        {
            get
            {
                if (!Players.ActiveRigs.Contains(_giveGunTarget))
                    _giveGunTarget = null;

                return _giveGunTarget;
            }
            set => _giveGunTarget = value;
        }

        public static bool GetGunInput(bool isShooting)
        {
            return GiveGunTarget != null
                ? isShooting
                    ? TriggerlessGuns || (SwapGunHand ? GiveGunTarget.leftIndex.calcT > 0.5f : GiveGunTarget.rightIndex.calcT > 0.5f)
                    : GriplessGuns || (SwapGunHand ? GiveGunTarget.leftMiddle.calcT > 0.5f : GiveGunTarget.rightMiddle.calcT > 0.5f)
                : isShooting
                ? TriggerlessGuns || (SwapGunHand ? leftTrigger > 0.5f : rightTrigger > 0.5f) || UI.IsMouseShooting()
                : GriplessGuns || (SwapGunHand ? leftGrab : rightGrab) || (HardGunLocks && gunLocked && !rightSecondary) || UI.IsMouseGripping();
        }

        public static Vector3 GetGunDirection(Transform transform)
        {
            return GunDirection switch
            {
                1 => transform.forward,

                2 => -transform.up,

                3 => Vector3.Distance(transform.position, Controllers.GetTrueRightHand().position) <
                     Vector3.Distance(transform.position, Controllers.GetTrueLeftHand().position)
                    ? Controllers.GetTrueRightHand().forward
                    : Controllers.GetTrueLeftHand().forward,

                4 => References.HeadCollider.transform.forward,

                _ => transform.forward
            };
        }

        public static Vector3 MidPosition;
        public static Vector3 MidVelocity;

        public static bool SmoothGunPointer;
        // Set by the Change Gun Pointer Size, Change Gun Line Width and Change Gun Transparency settings
        public static float gunPointerSize = 0.1f;
        public static float gunLineWidth = 0.025f;
        public static float gunAlpha = 1f;
        public static readonly string[] GunPointerShapeNames = { "Sphere", "Cube", "Capsule", "Cylinder" };
        private static readonly PrimitiveType[] GunPointerShapes = { PrimitiveType.Sphere, PrimitiveType.Cube, PrimitiveType.Capsule, PrimitiveType.Cylinder };
        public static int gunPointerShape;
        private static int builtPointerShape;
        public static void ApplyGunPointerShape(int index) => gunPointerShape = Mathf.Clamp(index, 0, GunPointerShapes.Length - 1);
        public static void ApplyGunPointerSize(int hundredths) => gunPointerSize = hundredths / 100f;
        public static void ApplyGunLineWidth(int steps) => gunLineWidth = steps * 0.0025f;
        public static void ApplyGunTransparency(int tenths) => gunAlpha = tenths / 10f;
        public static bool disableGunPointer;
        public static bool disableGunLine;
        public static bool SwapGunHand;
        public static bool GriplessGuns;
        public static bool TriggerlessGuns;
        public static bool HardGunLocks;
        public static bool GunSounds;
        public static bool GunVibrations;
        public static bool GunParticles;
        public static int gunVariation;
        public static int GunDirection;
        public static int GunLineQuality = 50;

        public static bool GunSpawned;
        public static bool gunLocked;
        public static VRRig lockTarget;

        public static bool lastGunSpawned;
        public static bool lastGunTrigger;

        public static bool lastGunSpawnedVibration;
    }
}
