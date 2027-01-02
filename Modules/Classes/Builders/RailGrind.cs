/*
 * ii's Stupid Menu  Modules/Classes/Builders/RailGrind.cs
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

using iiMenu.Modules.Classes.Movement;
using iiMenu.Modules.Classes.Toys;
using GorillaLocomotion.Gameplay;
using iiMenu.Core;
using iiMenu.Libraries.Controls;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace iiMenu.Modules.Classes.Builders
{
    /// <summary>Slides you along cables, rails and the edges of the map. It only changes your speed and never turns your view.</summary>
    public sealed class RailGrind : MonoBehaviour
    {
        private const string User = "Rail Grinding";
        private const float LeastSpeed = 1.5f, EdgeSpeed = 3f, StopSpeed = 0.3f, Side = 0.35f, Under = 0.3f, Over = 0.3f, Rest = 0.45f, InAir = 0.25f, Loose = 0.15f, Blocked = 0.9f, JumpSpeed = 5f, FeetGap = 0.03f;
        private static RailGrind instance;

        public static bool NoEdges;
        public static bool Grinding { get; private set; }

        private readonly GrindMotion motion = new GrindMotion();
        private readonly List<Vector3[]> cables = new List<Vector3[]>();
        private readonly List<GorillaZipline> owners = new List<GorillaZipline>();
        private readonly Collider[] near = new Collider[1];
        private AudioSource sound;
        private BuildThing thing;
        private GorillaZipline cable;
        private bool edge, pressed, rescan = true;
        private int side;
        private float restUntil, jumpUntil, touchedAt, sparkAt;

        public static void Enable()
        {
            Builds.Use(User);
            instance = new GameObject("RailGrind").AddComponent<RailGrind>();
            instance.transform.SetParent(Builds.Root, false);
        }

        public static void Disable()
        {
            if (instance != null)
                DestroyImmediate(instance.gameObject);
            instance = null;
            Builds.Drop(User);
        }

        private void Start()
        {
            sound = ToyWorld.Speaker("Grind", transform);
            sound.volume = 0f;
            ToyKit.Loop(sound, "buildersgrind", false);
            SceneManager.sceneLoaded += Loaded;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= Loaded;
            Stop();
        }

        private void Loaded(Scene scene, LoadSceneMode mode) => rescan = true;

        // The game's own ziplines never move, so once per loaded map is enough
        private void Scan()
        {
            rescan = false;
            cables.Clear();
            owners.Clear();
            foreach (GorillaZipline line in FindObjectsByType<GorillaZipline>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                BezierSpline spline = line.transform.IsChildOf(Builds.Root) ? null : line.GetComponent<BezierSpline>();
                if (spline == null || spline.points == null || spline.ControlPointCount < 4)
                    continue;
                Vector3[] points = new Vector3[spline.CurveCount * 16 + 1];
                for (int i = 0; i < points.Length; i++)
                    points[i] = spline.GetPoint(i / (points.Length - 1f));
                cables.Add(points);
                owners.Add(line);
            }
        }

        private void Update()
        {
            bool press = Controllers.rightPrimary || Controllers.gamepadJump || DesktopHands.Key(Key.Space);
            if (press && !pressed)
                jumpUntil = Time.time + 0.15f;
            pressed = press;
            if (rescan)
                Scan();
        }

        private void FixedUpdate()
        {
            if (!ToyPlayer.Ready)
                return;
            float scale = ToyPlayer.Scale, delta = Time.fixedDeltaTime;
            bool busy = References.Player.isClimbing || References.Player.InWater || HumanCannon.Inside || PogoStick.Riding || GroundPound.Falling || WallRun.Running;
            if (Grinding)
            {
                if (busy || thing != null && thing.root == null || cable != null && !cable.gameObject.activeInHierarchy || edge && NoEdges)
                    Stop();
                else
                    Slide(scale, delta);
                return;
            }
            if (References.Player.IsHandTouching(true) || References.Player.IsHandTouching(false))
                touchedAt = Time.time;
            if (!busy && Time.time > restUntil && touchedAt != Time.time)
                Look(scale, delta);
        }

        #region Getting on

        private static Vector3 Foot => References.BodyCollider.transform.position + Vector3.down * Builds.Feet;

        private void Look(float scale, float delta)
        {
            Vector3 velocity = References.Rigidbody.linearVelocity, flat = new Vector3(velocity.x, 0f, velocity.z), feet = Foot;
            float speed = flat.magnitude;
            if (velocity.y > 0.8f * scale || speed < LeastSpeed * scale)
                return;
            foreach (BuildThing one in Builds.All)
                if (one.points != null && On(one.points, feet, velocity, scale, delta))
                {
                    thing = one;
                    Begin(scale);
                    return;
                }
            for (int i = 0; i < cables.Count; i++)
                if (owners[i] != null && owners[i].isActiveAndEnabled && On(cables[i], feet, velocity, scale, delta))
                {
                    cable = owners[i];
                    Begin(scale);
                    return;
                }

            if (NoEdges || speed < EdgeSpeed * scale || velocity.y > -0.3f * scale || Time.time < touchedAt + InAir || Physics.OverlapSphereNonAlloc(feet, Side * scale, near, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) == 0)
                return;
            Vector3 way = flat / speed;
            if (!BuildEdges.Find(Ray, feet, way, scale, out Vector3 point, out Vector3 line, out side) || !Fits(feet - point, velocity, scale, delta))
                return;
            motion.path.Clear();
            motion.path.Add(point);
            motion.path.Add(point + line * (BuildEdges.Gap * scale));
            motion.Start(feet);
            motion.speed = speed * 0.95f;
            edge = true;
            Begin(scale);
        }

        private static bool Ray(Vector3 from, Vector3 way, float length, out Vector3 point, out Vector3 normal)
        {
            bool hit = Physics.Raycast(from, way, out RaycastHit found, length, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) && found.collider.attachedRigidbody == null;
            (point, normal) = (found.point, found.normal);
            return hit;
        }

        private static bool Fits(Vector3 off, Vector3 velocity, float scale, float delta) =>
            new Vector2(off.x, off.z).sqrMagnitude < Side * Side * scale * scale && off.y > -Under * scale && off.y < Over * scale + Mathf.Max(0f, -velocity.y) * delta;

        private bool On(Vector3[] points, Vector3 feet, Vector3 velocity, float scale, float delta)
        {
            Vector3 low = Vector3.Min(points[0], points[points.Length - 1]), high = Vector3.Max(points[0], points[points.Length - 1]), room = Vector3.one * (2f * scale);
            if (feet.x < low.x - room.x || feet.z < low.z - room.z || feet.x > high.x + room.x || feet.z > high.z + room.z || feet.y > high.y + room.y)
                return false;
            motion.path.Clear();
            motion.path.AddRange(points);
            motion.Start(feet);
            Vector3 way = motion.Way, flat = new Vector3(velocity.x, 0f, velocity.z);
            float along = Vector3.Dot(velocity, way), speed = flat.magnitude;
            if (!Fits(feet - motion.Point, velocity, scale, delta) || Mathf.Abs(along) < LeastSpeed * scale || Mathf.Abs(Vector3.Dot(flat / speed, new Vector3(way.x, 0f, way.z).normalized)) < 0.55f)
                return false;
            motion.speed = Mathf.Sign(along) * Mathf.Max(Mathf.Abs(along), speed * 0.95f);
            return true;
        }

        private void Begin(float scale)
        {
            Grinding = true;
            jumpUntil = 0f;
            References.Player.SetGravityOverride(this, _ => { });
            BuildNet.Show(BuildNet.Grinds, true);
            ToyWorld.Play("clang", motion.Point, 0.45f, 1.2f);
            sound.Play();
            ToyPlayer.Vibrate(true, 1f, 0.08f);
            ToyPlayer.Vibrate(false, 1f, 0.08f);
        }

        #endregion

        private void Slide(float scale, float delta)
        {
            Rigidbody body = References.Rigidbody;
            if (Time.time < jumpUntil)
            {
                Vector3 off = motion.Velocity;
                Stop();
                body.linearVelocity = new Vector3(off.x, Mathf.Max(off.y, 0f) + JumpSpeed * scale, off.z);
                ToyWorld.Play("swing", Foot, 0.5f, 1.1f);
                Builds.Thrown();
                return;
            }
            if (edge && motion.piece == motion.path.Count - 2 && motion.along + motion.speed * delta * 2f > 0f)
            {
                // Keeps a few pieces ahead at any speed
                for (float ahead = 0f; ahead < motion.speed * delta * 2f + 0.3f * scale; ahead += BuildEdges.Gap * scale)
                {
                    Vector3 last = motion.path[motion.path.Count - 1];
                    if (!BuildEdges.Next(Ray, last, (last - motion.path[motion.path.Count - 2]).normalized, side, scale, out Vector3 next))
                        break;
                    motion.path.Add(next);
                }
            }

            Vector3 before = motion.Point, wrong = before + Vector3.up * ((FeetGap * scale) + Builds.Feet) - References.BodyCollider.transform.position;
            bool on = motion.Step(-Physics.gravity.y * scale, delta);
            if (!on || Mathf.Abs(motion.speed) < StopSpeed * scale || wrong.sqrMagnitude > Blocked * Blocked * scale * scale)
            {
                Vector3 off = motion.Velocity;
                Stop();
                if (wrong.sqrMagnitude <= Blocked * Blocked * scale * scale)
                    body.linearVelocity = off;
                Builds.Thrown();
                return;
            }

            // You can lean over the rail without being pulled back to its middle
            Vector3 aside = Vector3.ProjectOnPlane(new Vector3(wrong.x, 0f, wrong.z), motion.Way);
            aside = aside.normalized * Mathf.Max(0f, aside.magnitude - Loose * scale);
            Vector3 fix = (aside * 6f + Vector3.up * (wrong.y * 14f)) * ((1f - Mathf.Exp(-14f * delta)) / (14f * delta));
            body.linearVelocity = (motion.Point - before) / delta + Vector3.ClampMagnitude(fix, 5f * scale);

            float fast = Mathf.Clamp01(Mathf.Abs(motion.speed) / (12f * scale));
            sound.transform.position = motion.Point;
            sound.volume = (0.15f + 0.5f * fast) * ToyWorld.Volume;
            sound.pitch = 0.75f + 0.5f * fast;
            if (Time.time < sparkAt)
                return;
            sparkAt = Time.time + 0.04f;
            Sparks(motion.Point, motion.Velocity.normalized, scale);
            ToyPlayer.Vibrate(true, 0.1f + 0.35f * fast, 0.05f);
            ToyPlayer.Vibrate(false, 0.1f + 0.35f * fast, 0.05f);
        }

        public static void Sparks(Vector3 point, Vector3 way, float scale) =>
            ToyWorld.Sparks(point, Vector3.up * 0.7f - way, new Color(1f, 0.72f, 0.28f), 2, 2.4f * scale, 0.02f * scale, 0.35f);

        private void Stop()
        {
            if (!Grinding)
                return;
            Grinding = edge = false;
            thing = null;
            cable = null;
            restUntil = Time.time + Rest;
            touchedAt = Time.time;
            BuildNet.Show(BuildNet.Grinds, false);
            if (sound != null)
                sound.Stop();
            if (References.Player != null)
                References.Player.UnsetGravityOverride(this);
        }
    }
}
