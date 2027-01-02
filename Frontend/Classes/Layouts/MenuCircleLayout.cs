/*
 * ii's Stupid Menu  Frontend/Classes/Layouts/MenuCircleLayout.cs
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

using iiMenu.Frontend.Classes.Themes;
using iiMenu.Frontend.Colors;
using iiMenu.Modules.Classes;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static iiMenu.Frontend.Settings;

namespace iiMenu.Frontend.Classes.Layouts
{
    public static class MenuCircleLayout
    {
        public const int ShapeIndex = 4;
        public const int DiamondIndex = 5;

        private const float Margin = 0.012f;
        private const float RoundButton = 0.07f;
        private const float ArcHeight = 0.03f;
        private const float ArcSpan = 70f;
        private const float PageSpan = 36f;

        public static bool Active => (menuShape == ShapeIndex || menuShape == DiamondIndex) && MenuRetroTheme.Active == RetroStyle.None;
        public static TMP_Text Title;
        private static bool Diamond => menuShape == DiamondIndex;

        private static float DiamondHeight => menuLayout.lossyScale.z * 1.95f * (1f + StretchLength);
        private static float DiamondWidth => DiamondHeight * (thinMenu ? 0.68f : 0.98f);

        public static void SizeBackground(Transform background)
        {
            Vector3 scale = menuLayout.lossyScale;
            float width = Diamond ? DiamondWidth : scale.z * 1.22f * (1f + StretchLength);
            float height = Diamond ? DiamondHeight : width;
            background.localScale = new Vector3(0.1f, width / scale.y, height / scale.z);
            background.localPosition = new Vector3(0.5f, 0f, 0f);
        }

        public static void Apply()
        {
            if (!Active || menuBackground == null || menuLayout == null)
                return;

            if (Diamond)
            {
                ApplyDiamond();
                FinishRest();
                return;
            }

            Vector3 scale = menuLayout.lossyScale;
            float sy = scale.y, sz = scale.z;
            Vector3 background = menuBackground.transform.localScale;
            float radius = background.y * sy / 2f;
            float centerZ = menuBackground.transform.localPosition.z;

            List<Transform> labels = new List<Transform>();
            foreach (Transform child in canvasObj.transform)
                if (child.GetComponent<TMP_Text>() != null || child.GetComponent<Image>() != null)
                    labels.Add(child);

            if (innerOutline || outlineMenu)
                AddRing(radius, centerZ, sy, sz);

            int extras = 0;
            foreach (ButtonCollider button in menuLayout.GetComponentsInChildren<ButtonCollider>(true).ToList())
            {
                if (button.GetComponent<Renderer>() == null) continue;

                switch (button.relatedText)
                {
                    case "PreviousPage":
                        PlaceArc(button, labels, -90f, PageSpan, radius, centerZ, sy, sz);
                        break;
                    case "NextPage":
                        PlaceArc(button, labels, 90f, PageSpan, radius, centerZ, sy, sz);
                        break;
                    case "Search":
                        PlaceRound(button, labels, 138f, radius, -0.2f, centerZ, sy, sz, true);
                        break;
                    case "Global Return":
                        PlaceRound(button, labels, 222f, radius, -0.2f, centerZ, sy, sz, true);
                        break;
                    case "Disconnect":
                        PlaceArc(button, labels, 0f, ArcSpan, radius, centerZ, sy, sz);
                        break;
                    default:
                        if (button.tracked && button.buttonIndex >= 0)
                            FitRow(button, radius, centerZ, sy, sz);
                        else if (button.buttonIndex < 0 && !button.relatedText.EndsWith(" Settings"))
                            PlaceRound(button, labels, 55f + 16f * extras++, radius, 0f, centerZ, sy, sz);
                        break;
                }
            }

            FinishRest();
        }

        // Objects waiting for the layout to settle before they get their outline and rounding
        private static readonly Dictionary<GameObject, bool> unfinished = new Dictionary<GameObject, bool>();

        public static void FinishLater(GameObject gameObject, bool shouldBeEnabled)
        {
            if (gameObject != menuBackground && gameObject.transform.parent == menuLayout)
                unfinished[gameObject] = shouldBeEnabled;
        }

        private static void FinishRest()
        {
            foreach (KeyValuePair<GameObject, bool> entry in unfinished)
                if (entry.Key != null)
                    Finish(entry.Key, entry.Value);

            unfinished.Clear();
        }

        private static void AddRing(float radius, float centerZ, float sy, float sz)
        {
            const int steps = 96;
            float outer = radius - 0.004f, inner = outer - 0.02f * menuOutlineAmount / 10f;

            List<Vector2> outside = new List<Vector2>(), inside = new List<Vector2>();
            for (int i = 0; i < steps; i++)
            {
                float a = i * Mathf.PI * 2f / steps;
                outside.Add(new Vector2(Mathf.Sin(a) * outer, Mathf.Cos(a) * outer));
                inside.Add(new Vector2(Mathf.Sin(a) * inner, Mathf.Cos(a) * inner));
            }

            AddRing(outside, inside, centerZ, sy, sz);
        }

        private static void AddRing(List<Vector2> outside, List<Vector2> inside, float centerZ, float sy, float sz)
        {
            List<Vector3> vertices = new List<Vector3>();
            List<int> triangles = new List<int>();
            for (int i = 0; i < outside.Count; i++)
            {
                vertices.Add(new Vector3(0f, outside[i].x / sy, outside[i].y / sz));
                vertices.Add(new Vector3(0f, inside[i].x / sy, inside[i].y / sz));
            }

            for (int i = 0; i < outside.Count; i++)
            {
                int n = (i + 1) % outside.Count;
                Quad(triangles, i * 2, n * 2, n * 2 + 1, i * 2 + 1);
            }

            Mesh mesh = new Mesh { name = "MenuRing" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);

            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(ring.GetComponent<Collider>());
            ring.transform.SetParent(menuLayout, false);
            ring.transform.localPosition = new Vector3(0.56f, 0f, centerZ);
            ring.GetComponent<MeshFilter>().sharedMesh = mesh;
            OwnedAssets.Track(ring, mesh);
            ring.AddComponent<ObjectColors>().colors = buttonColors[1];
        }

        private static void Finish(ButtonCollider button)
        {
            unfinished.Remove(button.gameObject);
            Finish(button.gameObject, !swapButtonColors);
        }

        private static void Finish(GameObject gameObject, bool shouldBeEnabled)
        {
            if (outlineMenu)
                iiMenu.Frontend.Core.OutlineMenuObject(gameObject, shouldBeEnabled);

            if (roundMenu)
                iiMenu.Frontend.Core.RoundMenuObject(gameObject);
        }

        private static void Shape(ButtonCollider button, Mesh mesh)
        {
            unfinished.Remove(button.gameObject);
            Renderer source = button.GetComponent<Renderer>();

            GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(visual.GetComponent<Collider>());
            visual.transform.SetParent(menuLayout, false);
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = Vector3.one;
            visual.transform.localPosition = button.transform.localPosition;
            visual.GetComponent<MeshFilter>().sharedMesh = mesh;
            OwnedAssets.Track(visual, mesh);
            visual.GetComponent<Renderer>().enabled = source.enabled;
            visual.AddComponent<ClampColor>().targetRenderer = source;

            if (outlineMenu)
            {
                Vector3 size = button.transform.localScale;
                float thickness = 0.008f * menuOutlineAmount / 10f;
                GameObject outline = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.Destroy(outline.GetComponent<Collider>());
                outline.transform.SetParent(menuLayout, false);
                outline.transform.localScale = new Vector3(1f, 1f + 2f * thickness / (size.y * menuLayout.lossyScale.y), 1f + 2f * thickness / (size.z * menuLayout.lossyScale.z));
                outline.transform.localPosition = button.transform.localPosition - new Vector3(0.008f, 0f, 0f);
                outline.GetComponent<MeshFilter>().sharedMesh = mesh;
                outline.AddComponent<ObjectColors>().colors = outlineMenuGradient ?? buttonColors[1];
            }

            source.enabled = false;
            ObjectColors colors = source.GetComponent<ObjectColors>();
            if (colors != null)
                colors.overrideTransparency = false;
        }

        private static void FitRow(ButtonCollider button, float radius, float centerZ, float sy, float sz)
        {
            Transform t = button.transform;
            Vector3 size = t.localScale;
            if (size.y < 0.85f) return;

            float height = size.z * sz;
            float z = (t.localPosition.z - centerZ) * sz;
            float reach = Mathf.Abs(z) + height / 2f;
            float chord = reach < radius ? Mathf.Sqrt(radius * radius - reach * reach) - Margin : 0f;
            float half = chord;

            if (half < height / 2f)
            {
                button.GetComponent<Renderer>().enabled = false;
                unfinished.Remove(button.gameObject);
                return;
            }

            size.y = 2f * half / sy;
            t.localScale = size;
            t.localPosition = new Vector3(t.localPosition.x, 0f, t.localPosition.z);

            Finish(button);
        }

        private static Transform TakeLabel(List<Transform> labels, Vector3 layoutPosition)
        {
            Transform best = null;
            float distance = 0.07f;

            foreach (Transform label in labels)
            {
                Vector3 local = menuLayout.InverseTransformPoint(label.position);
                float d = Vector2.Distance(new Vector2(local.y, local.z), new Vector2(layoutPosition.y, layoutPosition.z));
                if (d < distance)
                {
                    distance = d;
                    best = label;
                }
            }

            if (best != null) labels.Remove(best);
            return best;
        }

        private static void MoveLabel(Transform label, float y, float z)
        {
            if (label == null) return;

            Vector3 local = menuLayout.InverseTransformPoint(label.position);
            local.y = y;
            local.z = z;
            label.position = menuLayout.TransformPoint(local);
        }

        private static void PlaceRound(ButtonCollider button, List<Transform> labels, float degrees, float radius, float inset, float centerZ, float sy, float sz, bool keepSize = false)
        {
            Transform t = button.transform;
            Transform label = TakeLabel(labels, t.localPosition);

            float sizeY = keepSize ? t.localScale.y * sy : RoundButton, sizeZ = keepSize ? t.localScale.z * sz : RoundButton;
            float angle = degrees * Mathf.Deg2Rad;
            float ring = radius - Mathf.Max(sizeY, sizeZ) * inset * 2f;
            float y = -Mathf.Sin(angle) * ring / sy;
            float z = centerZ + Mathf.Cos(angle) * ring / sz;

            t.localScale = new Vector3(t.localScale.x, sizeY / sy, sizeZ / sz);
            t.localPosition = new Vector3(t.localPosition.x, y, z);
            MoveLabel(label, y, z);

            if (keepSize)
            {
                Finish(button);
                return;
            }

            float r = Mathf.Min(sizeY, sizeZ) / 2f;
            Shape(button, iiMenu.Frontend.Core.GetRoundedMenuMesh(t.localScale.x / 2f, sizeY / 2f / sy, sizeZ / 2f / sz, r / sy * 0.98f, r / sz * 0.98f));
        }

        private static void PlaceArc(ButtonCollider button, List<Transform> labels, float degrees, float span, float radius, float centerZ, float sy, float sz)
        {
            Transform t = button.transform;
            Transform label = TakeLabel(labels, t.localPosition);

            float inner = radius + 0.004f, outer = inner + ArcHeight, middle = (inner + outer) / 2f;
            float center = degrees * Mathf.Deg2Rad;
            float halfSpan = span / 2f * Mathf.Deg2Rad;
            float x = t.localScale.x / 2f;

            Vector2 mid = new Vector2(-Mathf.Sin(center) * middle, Mathf.Cos(center) * middle);
            float y = mid.x / sy, z = centerZ + mid.y / sz;

            float corner = roundMenu ? Mathf.Min(0.02f * roundingAmount, ArcHeight / 2f * 0.98f) : 0f;
            float length = 2f * halfSpan * middle;

            List<float[]> columns = new List<float[]>();
            const int cornerSteps = 6, bodySteps = 12;
            if (corner > 0.001f)
            {
                for (int i = 0; i <= cornerSteps; i++)
                {
                    float theta = Mathf.PI / 2f * i / cornerSteps;
                    columns.Add(new[] { corner * (1f - Mathf.Cos(theta)), ArcHeight / 2f - corner + corner * Mathf.Sin(theta) });
                }
                for (int i = 1; i < bodySteps; i++)
                    columns.Add(new[] { corner + (length - 2f * corner) * i / bodySteps, ArcHeight / 2f });
                for (int i = cornerSteps; i >= 0; i--)
                {
                    float theta = Mathf.PI / 2f * i / cornerSteps;
                    columns.Add(new[] { length - corner * (1f - Mathf.Cos(theta)), ArcHeight / 2f - corner + corner * Mathf.Sin(theta) });
                }
            }
            else
            {
                for (int i = 0; i <= bodySteps; i++)
                    columns.Add(new[] { length * i / bodySteps, ArcHeight / 2f });
            }

            int steps = columns.Count - 1;
            List<Vector3> vertices = new List<Vector3>();
            List<int> triangles = new List<int>();
            float reachY = 0f, reachZ = 0f;

            foreach (float[] column in columns)
            {
                float a = center - halfSpan + column[0] / middle;
                foreach (float r in new[] { middle + column[1], middle - column[1] })
                {
                    Vector2 offset = new Vector2(-Mathf.Sin(a) * r, Mathf.Cos(a) * r) - mid;
                    reachY = Mathf.Max(reachY, Mathf.Abs(offset.x));
                    reachZ = Mathf.Max(reachZ, Mathf.Abs(offset.y));
                    foreach (float depth in new[] { x, -x })
                        vertices.Add(new Vector3(depth, offset.x / sy, offset.y / sz));
                }
            }

            t.localScale = new Vector3(t.localScale.x, Mathf.Max(2f * reachY, ArcHeight) / sy, Mathf.Max(2f * reachZ, ArcHeight) / sz);
            t.localPosition = new Vector3(t.localPosition.x, y, z);
            MoveLabel(label, y, z);

            for (int i = 0; i < steps; i++)
            {
                int a = i * 4, b = (i + 1) * 4;
                Quad(triangles, a, b, b + 2, a + 2);
                Quad(triangles, a + 1, b + 1, b + 3, a + 3);
                Quad(triangles, a, b, b + 1, a + 1);
                Quad(triangles, a + 2, b + 2, b + 3, a + 3);
            }

            Quad(triangles, 0, 1, 3, 2);
            Quad(triangles, steps * 4, steps * 4 + 1, steps * 4 + 3, steps * 4 + 2);

            Mesh mesh = new Mesh { name = "MenuArc" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            Shape(button, mesh);
        }

        private const float MiniHalfWidth = 0.04f;
        private const float MiniHalfHeight = 0.05f;
        private const float DisconnectHalfHeight = 0.08f;

        private static void ApplyDiamond()
        {
            Vector3 scale = menuLayout.lossyScale;
            float sy = scale.y, sz = scale.z;
            float width = DiamondWidth, height = DiamondHeight;
            float hx = width / 2f, hz = height / 2f;
            float centerZ = menuBackground.transform.localPosition.z;
            float corner = roundMenu ? 0.02f * roundingAmount : 0f;

            Mesh diamond = Prism(Rhombus(hx, hz, corner), 0.5f, width, height);
            menuBackground.GetComponent<MeshFilter>().sharedMesh = diamond;
            OwnedAssets.Track(menuBackground, diamond);

            if (innerOutline || outlineMenu)
            {
                float inradius = hx * hz / Mathf.Sqrt(hx * hx + hz * hz);
                float outerK = 1f - 0.004f / inradius, innerK = outerK - 0.02f * menuOutlineAmount / 10f / inradius;
                List<Vector2> shape = Rhombus(hx, hz, corner);
                AddRing(shape.Select(p => p * outerK).ToList(), shape.Select(p => p * innerK).ToList(), centerZ, sy, sz);
            }

            List<Transform> labels = new List<Transform>();
            foreach (Transform child in canvasObj.transform)
                if (child.GetComponent<TMP_Text>() != null || child.GetComponent<Image>() != null)
                    labels.Add(child);

            FitTitle(hx, hz, centerZ, sz);

            Vector2 lowerRight = new Vector2(hx / 2f, -hz / 2f);
            Vector2 lowerNormal = new Vector2(1f / hx, -1f / hz).normalized, upperNormal = new Vector2(1f / hx, 1f / hz).normalized;
            float gap = MiniHalfWidth + 0.006f;

            int extras = 0;
            foreach (ButtonCollider button in menuLayout.GetComponentsInChildren<ButtonCollider>(true).ToList())
            {
                if (button.GetComponent<Renderer>() == null) continue;

                switch (button.relatedText)
                {
                    case "PreviousPage":
                        PlaceDiamond(button, labels, new Vector2(-(hx - MiniHalfWidth), 0f), MiniHalfWidth, MiniHalfHeight, centerZ, sy, sz);
                        break;
                    case "NextPage":
                        PlaceDiamond(button, labels, new Vector2(hx - MiniHalfWidth, 0f), MiniHalfWidth, MiniHalfHeight, centerZ, sy, sz);
                        break;
                    case "Search":
                        PlaceDiamond(button, labels, lowerRight + lowerNormal * gap, MiniHalfWidth, MiniHalfHeight, centerZ, sy, sz);
                        break;
                    case "Global Return":
                        PlaceDiamond(button, labels, Vector2.Scale(lowerRight + lowerNormal * gap, new Vector2(-1f, 1f)), MiniHalfWidth, MiniHalfHeight, centerZ, sy, sz);
                        break;
                    case "Disconnect":
                        PlaceDiamond(button, labels, new Vector2(0f, hz - DisconnectHalfHeight), DisconnectHalfHeight * hx / hz, DisconnectHalfHeight, centerZ, sy, sz);
                        break;
                    default:
                        if (button.tracked && button.buttonIndex >= 0)
                            FitDiamondRow(button, hx, hz, centerZ, sy, sz);
                        else if (button.buttonIndex < 0 && !button.relatedText.EndsWith(" Settings"))
                        {
                            float t = 0.4f + 0.2f * extras++;
                            Vector2 edge = new Vector2(hx * (1f - t), hz * t);
                            PlaceDiamond(button, labels, edge + upperNormal * gap, MiniHalfWidth, MiniHalfHeight, centerZ, sy, sz);
                        }
                        break;
                }
            }
        }

        private static void FitTitle(float hx, float hz, float centerZ, float sz)
        {
            if (Title == null) return;

            RectTransform rect = Title.rectTransform;
            Vector2 size = rect.sizeDelta;
            float metersPerUnit = rect.TransformVector(new Vector3(size.x, 0f, 0f)).magnitude / size.x;
            float halfHeight = size.y * metersPerUnit / 2f;
            float offset = Mathf.Abs((menuLayout.InverseTransformPoint(Title.transform.position).z - centerZ) * sz);

            float available = 2f * (hx * (1f - (offset + halfHeight) / hz) - Margin);
            rect.sizeDelta = new Vector2(Mathf.Clamp(available / metersPerUnit, 0.02f, size.x), size.y);
            Title = null;
        }

        private static void FitDiamondRow(ButtonCollider button, float hx, float hz, float centerZ, float sy, float sz)
        {
            Transform t = button.transform;
            Vector3 size = t.localScale;
            if (size.y < 0.85f) return;

            float height = size.z * sz;
            float reach = Mathf.Abs((t.localPosition.z - centerZ) * sz) + height / 2f;
            float fit = reach < hz ? hx * (1f - reach / hz) - Margin : 0f;
            float half = Mathf.Min(size.y * sy / 2f, fit);

            float nearest = Mathf.Max(0f, Mathf.Abs((t.localPosition.z - centerZ) * sz) - height / 2f);
            if (nearest < MiniHalfHeight)
                half = Mathf.Min(half, hx - 2f * MiniHalfWidth + MiniHalfWidth * nearest / MiniHalfHeight - 0.006f);

            if (half < height / 2f)
            {
                button.GetComponent<Renderer>().enabled = false;
                unfinished.Remove(button.gameObject);
                return;
            }

            size.y = 2f * half / sy;
            t.localScale = size;
            t.localPosition = new Vector3(t.localPosition.x, 0f, t.localPosition.z);
            Finish(button);
        }

        private static void PlaceDiamond(ButtonCollider button, List<Transform> labels, Vector2 center, float halfWidth, float halfHeight, float centerZ, float sy, float sz)
        {
            Transform t = button.transform;
            Transform label = TakeLabel(labels, t.localPosition);

            float y = -center.x / sy, z = centerZ + center.y / sz;
            t.localScale = new Vector3(t.localScale.x, 2f * halfWidth / sy, 2f * halfHeight / sz);
            t.localPosition = new Vector3(t.localPosition.x, y, z);
            MoveLabel(label, y, z);

            float corner = roundMenu ? 0.012f * roundingAmount : 0f;
            Shape(button, Prism(Rhombus(halfWidth, halfHeight, corner), t.localScale.x / 2f, sy, sz));
        }

        private static List<Vector2> Rhombus(float hx, float hz, float radius)
        {
            Vector2[] corners = { new Vector2(0f, hz), new Vector2(hx, 0f), new Vector2(0f, -hz), new Vector2(-hx, 0f) };
            List<Vector2> points = new List<Vector2>();

            for (int i = 0; i < 4; i++)
            {
                Vector2 v = corners[i];
                Vector2 toPrevious = (corners[(i + 3) % 4] - v).normalized, toNext = (corners[(i + 1) % 4] - v).normalized;
                float half = Mathf.Acos(Mathf.Clamp(Vector2.Dot(toPrevious, toNext), -1f, 1f)) / 2f;
                float shortest = Mathf.Min((corners[(i + 3) % 4] - v).magnitude, (corners[(i + 1) % 4] - v).magnitude);
                float r = Mathf.Min(radius, shortest / 2f * Mathf.Tan(half));

                if (r < 0.0005f)
                {
                    points.Add(v);
                    continue;
                }

                float tangent = r / Mathf.Tan(half);
                Vector2 center = v + (toPrevious + toNext).normalized * (r / Mathf.Sin(half));
                Vector2 start = v + toPrevious * tangent, end = v + toNext * tangent;
                float from = Mathf.Atan2(start.y - center.y, start.x - center.x);
                float sweep = Mathf.DeltaAngle(from * Mathf.Rad2Deg, Mathf.Atan2(end.y - center.y, end.x - center.x) * Mathf.Rad2Deg) * Mathf.Deg2Rad;

                const int steps = 6;
                for (int k = 0; k <= steps; k++)
                {
                    float a = from + sweep * k / steps;
                    points.Add(center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
                }
            }

            return points;
        }

        private static Mesh Prism(List<Vector2> shape, float halfDepth, float divideY, float divideZ)
        {
            List<Vector3> vertices = new List<Vector3>();
            List<int> triangles = new List<int>();

            foreach (Vector2 p in shape)
            {
                vertices.Add(new Vector3(halfDepth, p.x / divideY, p.y / divideZ));
                vertices.Add(new Vector3(-halfDepth, p.x / divideY, p.y / divideZ));
            }

            int front = vertices.Count, back = front + 1;
            vertices.Add(new Vector3(halfDepth, 0f, 0f));
            vertices.Add(new Vector3(-halfDepth, 0f, 0f));

            for (int i = 0; i < shape.Count; i++)
            {
                int n = (i + 1) % shape.Count;
                Quad(triangles, i * 2, n * 2, n * 2 + 1, i * 2 + 1);
                triangles.AddRange(new[] { front, i * 2, n * 2, front, n * 2, i * 2, back, i * 2 + 1, n * 2 + 1, back, n * 2 + 1, i * 2 + 1 });
            }

            Mesh mesh = new Mesh { name = "MenuDiamond" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            return mesh;
        }

        private static void Quad(List<int> triangles, int a, int b, int c, int d) =>
            triangles.AddRange(new[] { a, b, c, a, c, d, a, c, b, a, d, c });
    }
}
