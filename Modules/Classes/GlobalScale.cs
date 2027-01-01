/*
 * ii's Stupid Menu  Modules/Classes/GlobalScale.cs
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

using iiMenu.Core;
using System.Collections.Generic;
using UnityEngine;

namespace iiMenu.Modules.Classes
{
    /// <summary>
    /// Makes visuals look equally big at any distance. Sizes are only changed while a frame is drawn and put back
    /// before any mod runs again, so mods always work with their own sizes.
    /// </summary>
    [DefaultExecutionOrder(-32000)]
    public sealed class GlobalScale : MonoBehaviour
    {
        private const float Closest = 0.05f;
        private const int LinePoints = 17;

        public static bool Enabled;

        private sealed class Entry
        {
            public GameObject Object;
            public Vector3 Pivot;
            public LineRenderer Line;
            public TrailRenderer Trail;
            public LineRenderer[] Parts;
            public float[] PartWidths;
            public bool Applied;

            public Vector3 Scale;
            public Vector3 Position;
            public float Start;
            public float End;
            public Vector3 From;
            public Vector3 To;
            public bool Divided;
        }

        private static readonly List<Entry> entries = new List<Entry>();
        private static readonly HashSet<Transform> roots = new HashSet<Transform>();
        private static readonly Dictionary<int, Keyframe[]> keys = new Dictionary<int, Keyframe[]>();
        private static readonly AnimationCurve curve = new AnimationCurve();
        private static Vector3[] points = new Vector3[256];
        private static GlobalScale instance;
        private static bool applied;

        /// <summary>Pivot is the spot that stays in place when the visual grows, in its own space.</summary>
        public static GameObject Register(GameObject visual, Vector3 pivot = default)
        {
            entries.Add(new Entry { Object = visual, Pivot = pivot });
            roots.Add(visual.transform);
            Begin();
            return visual;
        }

        // For lines that sit on objects of the game, which must keep their own size
        public static LineRenderer Register(LineRenderer line)
        {
            entries.Add(new Entry { Object = line.gameObject, Line = line });
            Begin();
            return line;
        }

        public static TrailRenderer Register(TrailRenderer trail)
        {
            entries.Add(new Entry { Object = trail.gameObject, Trail = trail });
            Begin();
            return trail;
        }

        public static float Factor(Vector3 position)
        {
            Camera camera = Enabled ? References.MainCamera : null;
            return camera == null ? 1f : Factor(position, camera.transform.position);
        }

        private static float Factor(Vector3 position, Vector3 eye) => Mathf.Max(Vector3.Distance(eye, position), Closest);

        private static void Begin()
        {
            if (instance != null) return;
            GameObject holder = new GameObject("iiMenu_GlobalScale");
            DontDestroyOnLoad(holder);
            instance = holder.AddComponent<GlobalScale>();
        }

        private void OnEnable() => Application.onBeforeRender += BeforeRender;

        private void OnDisable()
        {
            Application.onBeforeRender -= BeforeRender;
            Restore();
        }

        private void Update() => Tidy();

        // With nothing scaled there is nothing to put back, only destroyed visuals to forget now and then
        private static void Tidy()
        {
            if (applied || Enabled || Time.frameCount % 64 == 0)
                Restore();
        }

        private static void BeforeRender()
        {
            Tidy();
            Camera camera = Enabled ? References.MainCamera : null;
            if (camera != null)
                Apply(camera.transform.position);
        }

        public static void Apply(Vector3 eye)
        {
            applied = true;
            foreach (Entry entry in entries)
            {
                if (entry.Object == null || !entry.Object.activeInHierarchy) continue;

                if (entry.Trail == null && entry.Line == null && entry.Parts == null)
                {
                    entry.Line = entry.Object.TryGetComponent(out LineRenderer line) ? line : null;
                    entry.Parts = entry.Object.GetComponentsInChildren<LineRenderer>(true);
                    entry.PartWidths = new float[entry.Parts.Length];
                }

                if (entry.Trail != null)
                    ApplyTrail(entry, eye);
                else if (entry.Line != null && entry.Line.useWorldSpace)
                    ApplyLine(entry, eye);
                else if (!HasRegisteredParent(entry.Object.transform))
                    ApplyObject(entry, eye);
            }
        }

        private static bool HasRegisteredParent(Transform visual)
        {
            for (Transform parent = visual.parent; parent != null; parent = parent.parent)
            {
                if (roots.Contains(parent))
                    return true;
            }
            return false;
        }

        private static void ApplyObject(Entry entry, Vector3 eye)
        {
            Transform visual = entry.Object.transform;
            float factor = Factor(visual.position, eye);
            entry.Scale = visual.localScale;
            entry.Position = visual.localPosition;
            entry.Applied = true;

            Vector3 pivot = visual.TransformPoint(entry.Pivot);
            visual.localScale = entry.Scale * factor;
            visual.position += pivot - visual.TransformPoint(entry.Pivot);

            // Growing an object leaves the width of its lines alone
            for (int i = 0; i < entry.Parts.Length; i++)
            {
                if (entry.Parts[i] == null) continue;
                entry.PartWidths[i] = entry.Parts[i].widthMultiplier;
                entry.Parts[i].widthMultiplier = entry.PartWidths[i] * factor;
            }
        }

        private static void ApplyLine(Entry entry, Vector3 eye)
        {
            LineRenderer line = entry.Line;
            int count = line.positionCount;
            if (count < 2) return;

            entry.Start = line.startWidth;
            entry.End = line.endWidth;
            entry.Divided = count == 2;
            if (entry.Divided)
            {
                entry.From = line.GetPosition(0);
                entry.To = line.GetPosition(1);
                if ((entry.To - entry.From).sqrMagnitude < 1e-8f) return;
                Divide(entry.From, entry.To, eye);
                count = LinePoints;
                line.positionCount = count;
                line.SetPositions(points);
            }
            else
            {
                Fit(count);
                line.GetPositions(points);
            }

            entry.Applied = true;
            if (!FillCurve(count, entry.Start, entry.End, eye)) return;
            line.widthMultiplier = 1f;
            line.widthCurve = curve;
        }

        private static void ApplyTrail(Entry entry, Vector3 eye)
        {
            TrailRenderer trail = entry.Trail;
            int count = trail.positionCount;
            if (count < 2) return;

            Fit(count);
            trail.GetPositions(points);
            // A trail lists its oldest point first, but its width starts at the newest
            System.Array.Reverse(points, 0, count);
            entry.Start = trail.startWidth;
            entry.End = trail.endWidth;
            entry.Applied = true;
            if (!FillCurve(count, entry.Start, entry.End, eye)) return;
            trail.widthMultiplier = 1f;
            trail.widthCurve = curve;
        }

        private static void Fit(int count)
        {
            if (points.Length < count)
                points = new Vector3[Mathf.NextPowerOfTwo(count)];
        }

        // A line only has a width at its points, so a straight one gets more of them, closest together where it passes the eye
        private static void Divide(Vector3 from, Vector3 to, Vector3 eye)
        {
            Vector3 way = to - from;
            float length = way.magnitude;
            way /= length;
            float middle = Vector3.Dot(eye - from, way);
            float gap = Mathf.Max(Vector3.Distance(from + way * middle, eye), Closest);
            float first = Mathf.Atan(-middle / gap), last = Mathf.Atan((length - middle) / gap);
            for (int i = 0; i < LinePoints; i++)
                points[i] = from + way * Mathf.Clamp(middle + gap * Mathf.Tan(Mathf.Lerp(first, last, i / (LinePoints - 1f))), 0f, length);
            points[0] = from;
            points[LinePoints - 1] = to;
        }

        private static bool FillCurve(int count, float start, float end, Vector3 eye)
        {
            float total = 0f;
            for (int i = 1; i < count; i++)
                total += Vector3.Distance(points[i - 1], points[i]);
            if (total <= 0f) return false;

            if (!keys.TryGetValue(count, out Keyframe[] frames))
                keys[count] = frames = new Keyframe[count];

            float along = 0f;
            for (int i = 0; i < count; i++)
            {
                if (i > 0)
                    along += Vector3.Distance(points[i - 1], points[i]);
                float time = i == count - 1 ? 1f : along / total;
                frames[i] = new Keyframe(time, Mathf.Lerp(start, end, time) * Factor(points[i], eye));
            }

            for (int i = 1; i < count; i++)
            {
                float step = frames[i].time - frames[i - 1].time;
                float slope = step > 0f ? (frames[i].value - frames[i - 1].value) / step : 0f;
                frames[i - 1].outTangent = slope;
                frames[i].inTangent = slope;
            }
            curve.keys = frames;
            return true;
        }

        public static void Restore()
        {
            applied = false;
            bool gone = false;
            foreach (Entry entry in entries)
            {
                if (Gone(entry))
                {
                    gone = true;
                    continue;
                }
                if (!entry.Applied) continue;
                entry.Applied = false;

                if (entry.Trail != null)
                {
                    entry.Trail.widthMultiplier = 1f;
                    entry.Trail.widthCurve = Plain(entry.Start, entry.End);
                }
                else if (entry.Line != null && entry.Line.useWorldSpace)
                {
                    entry.Line.widthMultiplier = 1f;
                    entry.Line.widthCurve = Plain(entry.Start, entry.End);
                    if (!entry.Divided) continue;
                    entry.Line.positionCount = 2;
                    entry.Line.SetPosition(0, entry.From);
                    entry.Line.SetPosition(1, entry.To);
                }
                else
                {
                    entry.Object.transform.localScale = entry.Scale;
                    entry.Object.transform.localPosition = entry.Position;
                    for (int i = 0; i < entry.Parts.Length; i++)
                    {
                        if (entry.Parts[i] != null)
                            entry.Parts[i].widthMultiplier = entry.PartWidths[i];
                    }
                }
            }

            if (!gone) return;
            entries.RemoveAll(Gone);
            roots.RemoveWhere(root => root == null);
        }

        private static bool Gone(Entry entry) =>
            entry.Object == null || (!(entry.Trail is null) && entry.Trail == null) || (!(entry.Line is null) && entry.Line == null);

        private static AnimationCurve Plain(float start, float end)
        {
            if (!keys.TryGetValue(2, out Keyframe[] frames))
                keys[2] = frames = new Keyframe[2];
            frames[0] = new Keyframe(0f, start, 0f, end - start);
            frames[1] = new Keyframe(1f, end, end - start, 0f);
            curve.keys = frames;
            return curve;
        }
    }
}
