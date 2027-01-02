/*
 * ii's Stupid Menu  Modules/Classes/Hands/HandDrawing.cs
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

using iiMenu.Modules.Classes.Anime;
using iiMenu.Modules.Classes.Movement;
using iiMenu.Modules.Classes.Toys;
using iiMenu.Core;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace iiMenu.Modules.Classes.Hands
{
    /// <summary>A line you draw in the air with one hand, or with the mouse on PC. Drawn spells and hand shortcuts read their shapes from it.</summary>
    public sealed class HandDrawing
    {
        private const int MostPoints = 700;
        private const float Gap = 0.004f, Longest = 8f;
        private static readonly List<Vector2> flat = new List<Vector2>();

        private readonly List<Vector3> points = new List<Vector3>();
        private readonly Color color;
        private LineRenderer line;
        private float since;
        private bool dropped;

        public bool Busy => points.Count > 0;

        public HandDrawing(Color color) => this.color = color;

        /// <summary>Where the mouse draws: on a screen a bit in front of the camera.</summary>
        public static bool MouseTip(out Vector3 tip)
        {
            tip = default;
            Camera camera = Frontend.Settings.TPC;
            if (Mouse.current == null || camera == null)
                return false;
            Ray ray = camera.ScreenPointToRay(Mouse.current.position.ReadValue());
            tip = ray.GetPoint(0.5f * ToyPlayer.Scale);
            return true;
        }

        /// <summary>True in the frame you stop drawing something that was long enough to be a shape.</summary>
        public bool Step(bool drawing, Vector3 tip, out HandShape shape)
        {
            shape = HandShape.None;
            // Measured in the room you stand in, so walking and turning while you draw do not bend the line
            Transform room = References.LeftHand.parent;
            if (drawing)
            {
                if (dropped)
                    return false;
                Vector3 at = room.InverseTransformPoint(tip);
                if (points.Count == 0)
                    since = Time.time;
                if (points.Count > 0 && (at - points[points.Count - 1]).sqrMagnitude < Gap * Gap)
                    return false;
                if (points.Count >= MostPoints || Time.time > since + Longest)
                {
                    dropped = true;
                    Clear();
                    return false;
                }
                points.Add(at);
                Draw(room);
                return false;
            }

            dropped = false;
            if (points.Count == 0)
                return false;
            bool enough = points.Count >= StrokeReader.Fewest && Length() > StrokeReader.Smallest;
            if (enough)
            {
                Transform eye = DesktopHands.InVR || Frontend.Settings.TPC == null ? ToyPlayer.Camera : Frontend.Settings.TPC.transform;
                Flatten(points, room.InverseTransformPoint(eye.position), room.InverseTransformDirection(eye.up), flat);
                shape = StrokeReader.Read(flat);
            }
            Clear();
            return enough;
        }

        private float Length()
        {
            float length = 0f;
            for (int i = 1; i < points.Count; i++)
                length += (points[i] - points[i - 1]).magnitude;
            return length;
        }

        /// <summary>The line as you saw it while drawing.</summary>
        public static void Flatten(List<Vector3> points, Vector3 eye, Vector3 eyeUp, List<Vector2> result)
        {
            Vector3 middle = Vector3.zero;
            foreach (Vector3 point in points)
                middle += point / points.Count;
            Vector3 look = (middle - eye).normalized, right = Vector3.Cross(eyeUp, look);
            right = (right.sqrMagnitude < 0.001f ? Vector3.Cross(Mathf.Abs(look.y) < 0.9f ? Vector3.up : Vector3.forward, look) : right).normalized;
            Vector3 up = Vector3.Cross(look, right);
            result.Clear();
            foreach (Vector3 point in points)
                result.Add(new Vector2(Vector3.Dot(point - middle, right), Vector3.Dot(point - middle, up)));
        }

        private void Draw(Transform room)
        {
            if (line == null)
            {
                line = new GameObject("iiMenu_Drawing").AddComponent<LineRenderer>();
                line.transform.SetParent(ToyWorld.Root, false);
                line.sharedMaterial = AnimeFx.LineMaterial;
                line.useWorldSpace = false;
                line.numCapVertices = line.numCornerVertices = 3;
                line.startColor = new Color(color.r, color.g, color.b, 0.35f);
                line.endColor = color;
            }
            Follow(room);
            line.enabled = true;
            line.positionCount = points.Count;
            line.SetPosition(points.Count - 1, points[points.Count - 1]);
        }

        private void Follow(Transform room)
        {
            line.transform.SetPositionAndRotation(room.position, room.rotation);
            line.transform.localScale = room.lossyScale;
            line.widthMultiplier = 0.008f * ToyPlayer.Scale;
        }

        /// <summary>Keeps the line in front of you while you move.</summary>
        public void Keep()
        {
            if (line != null && line.enabled)
                Follow(References.LeftHand.parent);
        }

        public void Clear()
        {
            points.Clear();
            if (line != null)
            {
                line.positionCount = 0;
                line.enabled = false;
            }
        }

        public void Remove()
        {
            Clear();
            if (line != null)
                Object.DestroyImmediate(line.gameObject);
            line = null;
        }
    }
}
