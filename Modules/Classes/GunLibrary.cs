/*
 * ii's Stupid Menu  Modules/Classes/GunLibrary.cs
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

using iiMenu.Libraries.Audio;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Frontend;
using iiMenu.Frontend.Classes;
using iiMenu.Libraries.Controls;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Interface;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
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

            /// <summary>Runs once when the gun is let go or its mod is turned off while held.</summary>
            public Action onRelease;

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

        private static readonly Dictionary<Module, (GunSettings settings, bool locked)> heldGuns = new Dictionary<Module, (GunSettings settings, bool locked)>();

        private static void Hold(GunSettings settings)
        {
            if (RunningModule == null)
                return;

            heldGuns.TryGetValue(RunningModule, out var held);
            heldGuns[RunningModule] = (settings, held.locked || gunLocked);
        }

        public static bool Release(Module module)
        {
            if (module == null || !heldGuns.TryGetValue(module, out var held))
                return false;

            heldGuns.Remove(module);

            // Another gun may have let go of the shared lock already, and this one still has to clean up after it
            bool wasLocked = gunLocked;
            gunLocked |= held.locked && lockTarget != null;
            try
            {
                held.settings?.onIdle?.Invoke();
                held.settings?.onRelease?.Invoke();
            }
            catch (Exception exception) { Logs.Debug(exception); }
            finally { gunLocked &= wasLocked; }

            return true;
        }

        public static void RigDeactivated(RigContainer container)
        {
            if (!gunLocked || lockTarget != container?.Rig)
                return;

            foreach (Module module in heldGuns.Where(held => held.Value.locked).Select(held => held.Key).ToArray())
                Release(module);

            gunLocked = false;
        }

        public static void Aim(Action<(RaycastHit Ray, GameObject NewPointer)> action, GunSettings settings = null)
        {
            // Gripless guns never see grip let go, so there letting go of everything lets go of the target
            if (GriplessGuns && !HardGunLocks && !Gripping && !GetGunInput(true) && RunningModule != null && heldGuns.TryGetValue(RunningModule, out var held) && held.locked)
                Release(RunningModule);

            if (GetGunInput(false))
            {
                TrackGunMod();
                (RaycastHit Ray, GameObject NewPointer) gun = RenderGun(settings?.layerMask);
                VRRig aimed = TestDummy.Standing.Count == 0 ? null : gunLocked && lockTarget != null ? lockTarget : gun.Ray.collider?.GetComponentInParent<VRRig>();
                try
                {
                    if (DummyRig.Is(aimed))
                        DummyRig.Practice(aimed, action, gun);
                    else
                        action(gun);
                }
                finally { Hold(settings); }
            }
            else if (!Release(RunningModule))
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
                        settings?.onIdle?.Invoke();
                        if (gunLocked)
                            gunLocked = false;
                    }
                    else
                        settings?.onIdle?.Invoke();

                },
                onRelease = settings?.onRelease,
                layerMask = settings?.layerMask
            });
        }

        public static void Point(Action<GameObject> action, GunSettings settings = null)
        {
            GunLibrary.Aim(gunData =>
            {
                if (GetGunInput(true) && (settings?.when == null || settings.when()))
                    action(gunData.NewPointer);

            }, new GunLibrary.GunSettings { onIdle = () => { settings?.onIdle?.Invoke(); }, onRelease = settings?.onRelease, layerMask = settings?.layerMask });
        }

        public static bool AttacksForceTarget;
        private static Collider forcedCollider;
        private static float forcedUntil;

        private static bool Forced => Time.time < forcedUntil && forcedCollider != null && forcedCollider.enabled && forcedCollider.gameObject.activeInHierarchy;

        public static void ForceTarget(VRRig rig, bool always = false)
        {
            if (!AttacksForceTarget && !always || rig == null)
                return;

            int mask = NoInvisLayerMask();
            Collider body = Array.Find(rig.GetComponentsInChildren<Collider>(), part => part.enabled && (mask & 1 << part.gameObject.layer) != 0);
            if (body == null)
                return;

            forcedCollider = body;
            forcedUntil = Time.time + 0.5f;
            renderedFrame = -1;
        }

        /// <summary>Forces every gun onto the first player within the radius of a line. An empty line checks around a point.</summary>
        public static bool ForceAlong(Vector3 from, Vector3 line, float radius)
        {
            if (!AttacksForceTarget)
                return false;

            VRRig first = null;
            float closest = float.MaxValue;
            foreach (VRRig rig in Players.SeenRigs)
            {
                if (rig == null || rig.IsLocal() || rig.headMesh == null)
                    continue;

                Vector3 away = rig.headMesh.transform.position - Vector3.up * 0.2f * rig.scaleFactor - from;
                float along = line == Vector3.zero ? 0f : Mathf.Clamp01(Vector3.Dot(away, line) / line.sqrMagnitude);
                if ((away - line * along).magnitude > radius || away.magnitude >= closest)
                    continue;

                closest = away.magnitude;
                first = rig;
            }

            ForceTarget(first);
            return first != null;
        }

        private static RaycastHit ForcedRay(Vector3 start)
        {
            Bounds bounds = forcedCollider.bounds;
            Vector3 way = (bounds.center - start).normalized;
            float reach = bounds.extents.magnitude + 0.1f;
            forcedCollider.Raycast(new Ray(bounds.center - way * reach, way), out RaycastHit hit, reach * 2f);
            return hit;
        }

        private static Vector3 GunPositionSmoothed = Vector3.zero;

        public static GameObject GunPointer;
        public static LineRenderer GunLine;
        private static Material trackedLineMaterial;
        private static Vector3[] linePoints = new Vector3[64];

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
            Vector3 Direction = GetGunDirection(GunTransform);

            Vector3 Up = -GunTransform.up;
            Vector3 Right = GunTransform.right;

            switch (GunDirection)
            {
                case 1:
                    Up = GunTransform.forward;
                    break;
                case 2:
                    Up = GunTransform.forward;
                    Right = -GunTransform.up;
                    break;
                case 3:
                    var (_, _, up, _, right) = SwapGunHand ? Controllers.GetTrueLeftHand() : Controllers.GetTrueRightHand();

                    Up = up;
                    Right = right;
                    break;
                case 4:
                    Up = References.HeadCollider.transform.up;
                    Right = References.HeadCollider.transform.right;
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

            Transform muzzle = RealisticGun.Pose();
            if (muzzle != null)
            {
                StartPosition = muzzle.position;
                Direction = muzzle.forward;
                Up = muzzle.up;
                Right = muzzle.right;
            }

            if (GiveGunTarget == null && !gunLocked)
                Direction = AssistDirection(StartPosition, Direction);
            else
                assistStartTime = -1f;

            Physics.Raycast(muzzle != null ? StartPosition : StartPosition + Direction / 4f * (scaleWithPlayer ? References.Player.scale : 1f), Direction, out var Ray, 512f, overrideLayerMask ?? NoInvisLayerMask());

            if (Forced)
                Ray = ForcedRay(StartPosition);
            else if (shouldBePC)
                UI.AimGunAtMouse(out Ray, ref Direction, overrideLayerMask);
            Vector3 EndPosition = gunLocked ? lockTarget.transform.position : Ray.point;

            if (EndPosition == Vector3.zero)
                EndPosition = StartPosition + Direction * 512f;

            if (SmoothGunPointer)
            {
                GunPositionSmoothed = Forced ? EndPosition : Vector3.Lerp(GunPositionSmoothed, EndPosition, Time.deltaTime * 6f);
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

            Color pointerColor = gunLocked || GetGunInput(true) ? buttonColors[1].GetCurrentColor() : buttonColors[0].GetCurrentColor();
            pointerColor.a = gunAlpha;

            GunPointer.SetActive(true);
            PosePointer(GunPointer, gunPointerShape, gunPointerSize * (scaleWithPlayer ? References.Player.scale : 1f), EndPosition, pointerColor);

            Color lineStart = backgroundColor.GetCurrentColor();
            Color lineEnd = backgroundColor.GetCurrentColor(0.5f);
            lineStart.a = gunAlpha;
            lineEnd.a = gunAlpha;

            iiMenu.Libraries.Networking.Friends.GunRendered(StartPosition, EndPosition, Up, Right, pointerColor, lineStart, lineEnd);

            Renderer PointerRenderer = GunPointer.GetComponent<Renderer>();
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
            Material material = GunLine.material;
            Shader textShader = GameObj.FindShader("GUI/Text Shader");
            if (material.shader != textShader)
                material.shader = textShader;
            if (material != trackedLineMaterial)
            {
                OwnedAssets.Track(GunLine.gameObject, material);
                trackedLineMaterial = material;
            }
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
            DrawLine(GunLine, localLine, gunVariation, GunLineQuality, StartPosition, EndPosition, Up, Right, GetGunInput(true) || gunLocked, References.LocalRig, gunLocked ? lockTarget : null);

            return (Ray, GunPointer);
        }

        /// <summary>What a gun line remembers between frames. Every gun that is drawn needs its own.</summary>
        public sealed class GunLineState
        {
            public readonly List<float> volumeArchive = new List<float>();
            public Vector3 MidPosition;
            public Vector3 MidVelocity;
        }

        private static readonly GunLineState localLine = new GunLineState();

        public static GameObject CreatePointer(int shape)
        {
            GameObject pointer = GameObject.CreatePrimitive(GunPointerShapes[Mathf.Clamp(shape, 0, GunPointerShapes.Length - 1)]);
            UnityEngine.Object.Destroy(pointer.GetComponent<Collider>());
            return pointer;
        }

        public static void PosePointer(GameObject pointer, int shape, float size, Vector3 position, Color color)
        {
            pointer.transform.localScale = (shape >= 2 ? new Vector3(1f, 0.5f, 1f) : Vector3.one) * size;
            pointer.transform.position = position;
            pointer.transform.rotation = shape == 0
                ? Quaternion.identity
                : Quaternion.AngleAxis(Time.time * 38f, new Vector3(0.3f, 1f, 0.2f)) * Quaternion.AngleAxis(Time.time * 21f, new Vector3(1f, 0.1f, 0.6f)) * Quaternion.AngleAxis(Mathf.Sin(Time.time * 0.8f) * 25f, Vector3.right);

            Renderer renderer = pointer.GetComponent<Renderer>();
            Shader textShader = GameObj.FindShader("GUI/Text Shader");
            if (renderer.sharedMaterial.shader != textShader)
                renderer.material.shader = textShader;

            renderer.material.color = color;
        }

        public static void DrawLine(LineRenderer line, GunLineState state, int variation, int quality, Vector3 StartPosition, Vector3 EndPosition, Vector3 Up, Vector3 Right, bool active, VRRig shooter, VRRig lockedRig)
        {
            if (variation != 9)
            {
                if (line.TryGetComponent(out RopePhysics rope))
                    UnityEngine.Object.Destroy(rope);

                line.positionCount = 2;
                line.SetPosition(0, StartPosition);
                line.SetPosition(1, EndPosition);
            }
            int Step = quality;
            switch (variation)
            {
                case 1:
                    if (active)
                    {
                        line.positionCount = Step;
                        line.SetPosition(0, StartPosition);

                        for (int i = 1; i < Step - 1; i++)
                        {
                            Vector3 Position = Vector3.Lerp(StartPosition, EndPosition, i / (Step - 1f));
                            line.SetPosition(i, Position + (Random.Range(0f, 1f) > 0.75f ? new Vector3(Random.Range(-0.1f, 0.1f), Random.Range(-0.1f, 0.1f), Random.Range(-0.1f, 0.1f)) : Vector3.zero));
                        }

                        line.SetPosition(Step - 1, EndPosition);
                    }
                    break;
                case 2:
                    if (active)
                    {
                        line.positionCount = Step;
                        line.SetPosition(0, StartPosition);

                        for (int i = 1; i < Step - 1; i++)
                        {
                            float value = i / (float)Step * 50f;

                            Vector3 Position = Vector3.Lerp(StartPosition, EndPosition, i / (Step - 1f));
                            line.SetPosition(i, Position + Up * (Mathf.Sin(Time.time * -10f + value) * 0.1f));
                        }

                        line.SetPosition(Step - 1, EndPosition);
                    }
                    break;
                case 3:
                    if (active)
                    {
                        line.positionCount = Step;
                        line.SetPosition(0, StartPosition);

                        for (int i = 1; i < Step - 1; i++)
                        {
                            Vector3 Position = Vector3.Lerp(StartPosition, EndPosition, i / (Step - 1f));
                            line.SetPosition(i, new Vector3(Mathf.Round(Position.x * 25f) / 25f, Mathf.Round(Position.y * 25f) / 25f, Mathf.Round(Position.z * 25f) / 25f));
                        }

                        line.SetPosition(Step - 1, EndPosition);
                    }
                    break;
                case 4:
                    Step = quality / 2;

                    if (active)
                    {
                        line.positionCount = Step;
                        line.SetPosition(0, StartPosition);

                        for (int i = 1; i < Step - 1; i++)
                        {
                            Vector3 Position = Vector3.Lerp(StartPosition, EndPosition, i / (Step - 1f));
                            line.SetPosition(i, Position + Up * (Mathf.Sin(Time.time * 10f) * (i % 2 == 0 ? 0.1f : -0.1f)));
                        }

                        line.SetPosition(Step - 1, EndPosition);
                    }
                    break;
                case 5:
                    if (active)
                    {
                        line.positionCount = Step;
                        line.SetPosition(0, StartPosition);

                        for (int i = 1; i < Step - 1; i++)
                        {
                            float value = i / (float)Step * 50f;

                            Vector3 Position = Vector3.Lerp(StartPosition, EndPosition, i / (Step - 1f));
                            line.SetPosition(i, Position + Right * (Mathf.Cos(Time.time * -10f + value) * 0.1f) + Up * (Mathf.Sin(Time.time * -10f + value) * 0.1f));
                        }

                        line.SetPosition(Step - 1, EndPosition);
                    }
                    break;
                case 6:
                    if (active)
                    {
                        line.positionCount = Step;
                        line.SetPosition(0, StartPosition);

                        for (int i = 1; i < Step - 1; i++)
                        {
                            float value = i / (float)Step * 15f;
                            line.SetPosition(i, Vector3.Lerp(StartPosition, EndPosition, i / (Step - 1f)) + Up * (Mathf.Abs(Mathf.Sin(Time.time * -10f + value)) * 0.3f));
                        }

                        line.SetPosition(Step - 1, EndPosition);
                    }
                    break;
                case 7:
                    if (active)
                    {
                        float audioSize = 0f;

                        if (lockedRig != null)
                        {
                            GorillaSpeakerLoudness targetRecorder = lockedRig.GetComponent<GorillaSpeakerLoudness>();
                            if (targetRecorder != null)
                                audioSize += targetRecorder.Loudness * 3f;
                        }

                        GorillaSpeakerLoudness localRecorder = shooter.GetComponent<GorillaSpeakerLoudness>();
                        if (localRecorder != null)
                            audioSize += localRecorder.Loudness * 3f;

                        state.volumeArchive.Insert(0, audioSize);
                        if (state.volumeArchive.Count > Step)
                            state.volumeArchive.RemoveAt(state.volumeArchive.Count - 1);

                        line.positionCount = Step;
                        line.SetPosition(0, StartPosition);

                        for (int i = 1; i < Step - 1; i++)
                        {
                            Vector3 Position = Vector3.Lerp(StartPosition, EndPosition, i / (Step - 1f));
                            line.SetPosition(i, Position + Up * ((i >= state.volumeArchive.Count ? 0 : state.volumeArchive[i]) * (i % 2 == 0 ? 1f : -1f)));
                        }

                        line.SetPosition(Step - 1, EndPosition);
                    }
                    break;
                case 8:
                    Vector3 BaseMid = Vector3.Lerp(StartPosition, EndPosition, 0.5f);

                    float angle = Time.time * 3f;
                    Vector3 wobbleOffset = Up * (Mathf.Sin(angle) * 0.15f) + Right * (Mathf.Cos(angle * 1.3f) * 0.15f);
                    Vector3 targetMid = BaseMid + wobbleOffset;

                    if (state.MidPosition == Vector3.zero) state.MidPosition = targetMid;

                    Vector3 force = (targetMid - state.MidPosition) * 40f;
                    state.MidVelocity += force * Time.deltaTime;
                    state.MidVelocity *= Mathf.Exp(-6f * Time.deltaTime);
                    state.MidPosition += state.MidVelocity * Time.deltaTime;

                    line.positionCount = Step;
                    line.SetPosition(0, StartPosition);

                    if (linePoints.Length < Step)
                        linePoints = new Vector3[Step];
                    Vector3[] points = linePoints;
                    for (int i = 0; i < Step; i++)
                    {
                        float t = (float)i / (Step - 1);
                        points[i] = Mathf.Pow(1 - t, 2) * StartPosition +
                                    2 * (1 - t) * t * state.MidPosition +
                                    Mathf.Pow(t, 2) * EndPosition;
                    }

                    line.positionCount = Step;
                    line.SetPositions(points);
                    break;
                case 9:
                    line.positionCount = Step;

                    RopePhysics physics = line.gameObject.GetComponent<RopePhysics>();
                    if (physics == null)
                    {
                        for (int i = 0; i < Step; i++)
                        {
                            Vector3 Position = Vector3.Lerp(StartPosition, EndPosition, i / (Step - 1f));
                            line.SetPosition(i, Position);
                        }

                        physics = line.gameObject.AddComponent<RopePhysics>();
                    }

                    physics.segmentLength = Vector3.Distance(StartPosition, EndPosition) / (Step - 1) * (active ? 1.1f : 1.2f);
                    physics.SetStartPosition(StartPosition);
                    physics.SetEndPosition(EndPosition);
                    break;
            }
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
            foreach (VRRig rig in Players.SeenRigs)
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
                if (_giveGunTarget is null)
                    return null;

                if (!Players.ActiveRigs.Contains(_giveGunTarget))
                    _giveGunTarget = null;

                return _giveGunTarget;
            }
            set => _giveGunTarget = value;
        }

        private static bool Gripping => GiveGunTarget != null
            ? (SwapGunHand ? GiveGunTarget.leftMiddle.calcT : GiveGunTarget.rightMiddle.calcT) > 0.5f
            : (SwapGunHand ? leftGrab : rightGrab) || UI.IsMouseGripping();

        public static bool GetGunInput(bool isShooting)
        {
            if (Forced)
                return true;

            return GiveGunTarget != null
                ? isShooting
                    ? TriggerlessGuns || (SwapGunHand ? GiveGunTarget.leftIndex.calcT > 0.5f : GiveGunTarget.rightIndex.calcT > 0.5f)
                    : GriplessGuns || Gripping
                : isShooting
                ? TriggerlessGuns || (SwapGunHand ? leftTrigger > 0.5f : rightTrigger > 0.5f) || UI.IsMouseShooting()
                : GriplessGuns || Gripping || (HardGunLocks && gunLocked && !rightSecondary);
        }

        public static Vector3 GetGunDirection(Transform transform)
        {
            return GunDirection switch
            {
                1 => -transform.up,

                2 => transform.right * (transform == References.LeftHand ? 1f : -1f),

                3 => Vector3.Distance(transform.position, Controllers.GetTrueRightHand().position) <
                     Vector3.Distance(transform.position, Controllers.GetTrueLeftHand().position)
                    ? Controllers.GetTrueRightHand().forward
                    : Controllers.GetTrueLeftHand().forward,

                4 => References.HeadCollider.transform.forward,

                _ => transform.forward
            };
        }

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

    public static class RealisticGun
    {
        private const string ModuleName = "Realistic Gun";
        private static string BundlePath => AssetBundleLoader.PathFor("iipistol");

        private static GameObject prefab;
        private static AudioClip shootSound;

        private static GameObject pistol;
        private static Transform model;
        private static Transform muzzle;
        private static Vector3 modelPosition;
        private static Quaternion modelRotation;

        private static int posedFrame;
        private static bool triggerHeld;

        public static void Enable()
        {
            if (prefab != null)
                return;

            if (!AssetBundleLoader.IsDownloaded(BundlePath))
                Manager.GetIndex(ModuleName).SetEnabled(false);

            AssetBundleLoader.EnsureServer("AssetBundles/iipistol", "Realistic Gun assets", OnBundle, 120, Validate);
        }

        private static bool Validate(AssetBundle bundle)
        {
            Transform root = bundle.LoadAsset<GameObject>("Pistol")?.transform.Find("Model");
            return root != null && root.Find("RayPoint") != null && root.GetComponent<Animator>() != null
                && root.GetComponent<AudioSource>() != null && bundle.LoadAsset<AudioClip>("PistolShoot") != null;
        }

        private static void OnBundle(AssetBundle bundle)
        {
            if (bundle == null)
            {
                Manager.GetIndex(ModuleName).SetEnabled(false);
                Notifications.SendFormat("red", "REALISTIC GUN", "Could not load the download. Enable Realistic Gun to retry.");
                Frontend.Core.ReloadMenu();
                return;
            }

            prefab = bundle.LoadAsset<GameObject>("Pistol");
            shootSound = bundle.LoadAsset<AudioClip>("PistolShoot");

            Module module = Manager.GetIndex(ModuleName);
            if (module.enabled)
                return;

            module.SetEnabled(true);
            Notifications.SendFormat("green", "REALISTIC GUN", "Download finished. Your menu gun is now a pistol.");
            Frontend.Core.ReloadMenu();
        }

        public static void Update()
        {
            if (posedFrame >= Time.frameCount - 1)
                return;

            triggerHeld = false;
            if (pistol != null && pistol.activeSelf)
                pistol.SetActive(false);
        }

        public static void Disable()
        {
            AssetBundleLoader.Forget(BundlePath);
            triggerHeld = false;

            // Pose needs the prefab, so clearing it keeps the pistol from coming back while the mod is off
            prefab = null;
            if (pistol != null)
                UnityEngine.Object.Destroy(pistol);
            pistol = null;
        }

        /// <summary>Puts the pistol in the gun hand and returns its muzzle, or null when the mod is off.</summary>
        public static Transform Pose()
        {
            if (prefab == null)
                return null;

            if (pistol == null)
            {
                pistol = UnityEngine.Object.Instantiate(prefab);
                model = pistol.transform.Find("Model");
                muzzle = model.Find("RayPoint");
                modelPosition = model.localPosition;
                modelRotation = model.localRotation;
            }

            bool left = GunLibrary.SwapGunHand;
            HoldIn(GunLibrary.GiveGunTarget != null ? GunLibrary.GiveGunTarget : References.LocalRig, left);

            // The left hand bone is the right one mirrored on X
            if (left)
            {
                Vector3 barrel = Vector3.Scale(modelRotation * Vector3.right, new Vector3(-1f, 1f, 1f));
                Vector3 up = Vector3.Scale(modelRotation * Vector3.up, new Vector3(-1f, 1f, 1f));
                model.localPosition = Vector3.Scale(modelPosition, new Vector3(-1f, 1f, 1f));
                model.localRotation = Quaternion.LookRotation(Vector3.Cross(barrel, up), up);
            }
            else
            {
                model.localPosition = modelPosition;
                model.localRotation = modelRotation;
            }

            pistol.SetActive(true);
            posedFrame = Time.frameCount;

            bool trigger = GunLibrary.GetGunInput(true);
            if (trigger && !triggerHeld)
                Coroutines.instance.StartCoroutine(Shoot(model.GetComponent<Animator>(), model.GetComponent<AudioSource>()));
            triggerHeld = trigger;

            return muzzle;
        }

        private static void HoldIn(VRRig rig, bool left)
        {
            Transform hand = rig.transform.Find(left ? "rig/hand.L" : "rig/hand.R");
            Transform holder = pistol.transform;

            if (hand != null && (rig.enabled || !rig.IsLocal()))
            {
                if (holder.parent != hand)
                    holder.SetParent(hand, false);

                holder.localPosition = Vector3.zero;
                holder.localRotation = Quaternion.identity;
                holder.localScale = Vector3.one;
                return;
            }

            // Gun mods that move your rig disable it, so aim from where the real hand would put the bone
            VRMap map = left ? rig.leftHand : rig.rightHand;
            Transform follower = References.Player.GetHandFollower(left);
            float scale = References.Player.scale;
            Quaternion rotation = follower.rotation * Quaternion.Euler(map.trackingRotationOffset);

            if (holder.parent != null)
                holder.SetParent(null, false);

            holder.SetPositionAndRotation(follower.position + rotation * map.trackingPositionOffset * scale, rotation);
            holder.localScale = Vector3.one * scale;
        }

        private static IEnumerator Shoot(Animator animator, AudioSource source)
        {
            animator.Play("Default");

            yield return null;
            yield return null;

            if (animator == null || !animator.isActiveAndEnabled)
                yield break;

            animator.Play("Shoot");
            SharedSounds.PlayOneShot(source, shootSound, SharedSounds.Guns);
        }
    }
}
