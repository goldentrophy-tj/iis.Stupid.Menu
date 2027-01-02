/*
 * ii's Stupid Menu  Modules/Classes/Builders/BuildThing.cs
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

using iiMenu.Modules.Classes.Gore;
using iiMenu.Modules.Classes.Toys;
using GorillaLocomotion.Climbing;
using GorillaLocomotion.Gameplay;
using iiMenu.Core;
using UnityEngine;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Builders
{
    /// <summary>A nail, zipline, rail, cannon or target that stands in the map.</summary>
    public sealed class BuildThing
    {
        private const int Pieces = 24;
        private const float EndGap = 0.45f;

        /// <summary>The actor number, or 0 for your own.</summary>
        public readonly int owner;
        public readonly Transform root;
        public readonly Vector3[] points;
        public readonly CannonPart cannon;
        public BuildRecord record;
        private readonly GorillaClimbable climb;
        private readonly GorillaZipline zipline;

        public bool Mine => owner == 0;

        public BuildThing(int owner, BuildRecord record)
        {
            this.owner = owner;
            this.record = record;
            root = new GameObject("iiMenu_Build" + record.kind).transform;
            root.SetParent(Builds.Root, false);
            float size = record.size;
            switch (record.kind)
            {
                case BuildKind.Nail:
                    root.SetPositionAndRotation(record.from, Quaternion.LookRotation(record.to));
                    root.localScale = Vector3.one * size;
                    BuildModels.Nail(root);
                    climb = Holdable<GorillaClimbable>("Climb", root);
                    SphereCollider ball = climb.gameObject.AddComponent<SphereCollider>();
                    ball.isTrigger = true;
                    ball.radius = 0.08f;
                    climb.transform.localPosition = Vector3.forward * 0.09f;
                    climb.snapX = climb.snapY = climb.snapZ = true;
                    climb.maxDistanceSnap = 0.03f;
                    climb.gameObject.SetActive(true);
                    break;
                case BuildKind.Rail:
                    points = new[] { record.from, record.to };
                    BuildModels.Rail(root, record.from, record.to, size);
                    break;
                case BuildKind.Zipline:
                    float sag = BuildMath.Sag(Vector3.Distance(record.from, record.to));
                    points = new Vector3[Pieces + 1];
                    for (int i = 0; i <= Pieces; i++)
                        points[i] = BuildMath.Hang(record.from, record.to, sag, i / (float)Pieces);
                    BuildModels.Cable(root, points, size);
                    (climb, zipline) = Zipline(sag);
                    break;
                case BuildKind.Cannon:
                    root.position = record.from;
                    root.localScale = Vector3.one * size;
                    cannon = new CannonPart(this);
                    break;
                case BuildKind.Target:
                    root.SetPositionAndRotation(record.from, Quaternion.FromToRotation(Vector3.up, record.to));
                    root.localScale = Vector3.one * size;
                    BuildModels.Target(root);
                    break;
            }
        }

        // Stays off until all of its parts are there
        private static T Holdable<T>(string name, Transform parent) where T : GorillaClimbable
        {
            GameObject made = new GameObject(name) { layer = LayerMask.NameToLayer("GorillaInteractable") };
            made.SetActive(false);
            made.transform.SetParent(parent, false);
            return made.AddComponent<T>();
        }

        /// <summary>The same zipline the game has in its maps, so sliding, sound and letting go are the game's own.</summary>
        private (GorillaClimbable, GorillaZipline) Zipline(float sag)
        {
            Vector3 from = record.from, to = record.to;
            float length = Vector3.Distance(from, to), gap = Mathf.Min(EndGap * record.size / length, 0.3f);
            BuildMath.Cut(ref from, ref to, ref sag, gap, 1f - gap);

            GameObject holder = new GameObject("Slide");
            holder.SetActive(false);
            holder.transform.SetParent(root, false);
            GorillaClimbable slide = Holdable<GorillaClimbable>("Helper", holder.transform);
            slide.snapX = slide.snapY = slide.snapZ = true;
            slide.maxDistanceSnap = 0.02f;
            slide.gameObject.SetActive(true);

            const int parts = Pieces / 2;
            for (int i = 0; i < parts; i++)
            {
                Vector3 start = BuildMath.Hang(from, to, sag, i / (float)parts), end = BuildMath.Hang(from, to, sag, (i + 1) / (float)parts);
                GorillaClimbableRef part = Holdable<GorillaClimbableRef>("Part", holder.transform);
                part.climb = slide;
                part.transform.SetPositionAndRotation(start, Quaternion.LookRotation(end - start));
                CapsuleCollider shape = part.gameObject.AddComponent<CapsuleCollider>();
                shape.isTrigger = true;
                shape.direction = 2;
                shape.radius = 0.09f * record.size;
                shape.height = Vector3.Distance(start, end) + shape.radius * 2f;
                shape.center = Vector3.forward * (Vector3.Distance(start, end) * 0.5f);
                part.gameObject.SetActive(true);
            }

            BezierSpline spline = holder.AddComponent<BezierSpline>();
            spline.BuildSplineFromPoints(BuildMath.Spline(from, to, sag), new BezierControlPointMode[2], false);
            AudioSource sound = ToyWorld.Speaker("Sound", slide.transform);
            sound.gameObject.SetActive(false);
            ToyKit.Loop(sound, "builderszip", false);
            GorillaZipline line = holder.AddComponent<GorillaZipline>();
            line.slideHelper = slide;
            line.audioSlide = sound;
            line.climbOffsetHelper = new GameObject("Offset").transform;
            line.climbOffsetHelper.SetParent(holder.transform, false);
            line.settings = Ziplines.Settings;
            line.ziplineDistance = length;
            holder.SetActive(true);
            return (slide, line);
        }

        /// <summary>How close a point is to something you can hold, for playing without a headset.</summary>
        public float Away(Vector3 point, out Vector3 place)
        {
            place = record.from;
            if (climb == null)
                return float.MaxValue;
            if (points == null)
                return Vector3.Distance(point, place);
            float best = float.MaxValue;
            for (int i = 1; i < points.Length - 1; i++)
            {
                float away = (points[i] - point).sqrMagnitude;
                if (away < best)
                    (best, place) = (away, points[i]);
            }
            return Mathf.Sqrt(best);
        }

        public void Hold(GorillaHandClimber hand)
        {
            if (zipline != null)
                zipline.climbOffsetHelper.position = hand.transform.position;
            References.Player.BeginClimbing(climb, hand);
        }

        private void LetGo()
        {
            if (climb != null && climb.isBeingClimbed && References.Player != null)
                References.Player.EndClimbing(References.Player.CurrentClimber, false);
        }

        public void Remove()
        {
            LetGo();
            cannon?.Remove();
            if (root != null)
                Object.Destroy(root.gameObject);
        }
    }
}
