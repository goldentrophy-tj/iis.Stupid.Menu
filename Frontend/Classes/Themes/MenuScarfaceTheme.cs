/*
 * ii's Stupid Menu  Frontend/Classes/Themes/MenuScarfaceTheme.cs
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

using iiMenu.Extensions;
using iiMenu.Modules;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using static iiMenu.Frontend.Settings;
using static iiMenu.Modules.Categories.Settings;

namespace iiMenu.Frontend.Classes.Themes
{
    public sealed class MenuScarfaceTheme : MonoBehaviour
    {
        private const int PuffCount = 32;
        private readonly Vector3[] vertices = new Vector3[PuffCount * 4];
        private readonly Color[] colors = new Color[PuffCount * 4];
        private readonly float[] phases = new float[PuffCount];
        private Mesh smoke, whiteHalf;
        private Material smokeMaterial, whiteMaterial;
        private Texture2D smokeTexture;
        private Material bulletMaterial;
        private readonly List<Mesh> bulletMeshes = new List<Mesh>();

        public static void Attach(GameObject background)
        {
            if (background == null || themeType < 0 || themeType >= Modules.Categories.Settings.Themes.Count ||
                Modules.Categories.Settings.Themes[themeType].Name != "Scarface" || Manager.GetIndex("Custom Menu Theme")?.enabled == true)
                return;
            background.AddComponent<MenuScarfaceTheme>();
        }

        private void Start()
        {
            Shader panelShader = GameObj.FindShader("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            if (panelShader != null)
            {
                whiteMaterial = new Material(panelShader) { color = Color.white };
                GameObject half = new GameObject("Scarface_WhiteHalf");
                half.transform.SetParent(transform, false);
                whiteHalf = CreateWhiteHalf();
                half.AddComponent<MeshFilter>().sharedMesh = whiteHalf;
                half.AddComponent<MeshRenderer>().sharedMaterial = whiteMaterial;
            }

            if (title != null && !doCustomName)
            {
                title.fontStyle = FontStyles.Bold;
                if (iiMenu.Frontend.Resources.Fonts.Anton != null)
                    title.font = iiMenu.Frontend.Resources.Fonts.Anton;
            }

            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) return;
            AddBulletHoles(shader);
            smokeTexture = new Texture2D(64, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[64 * 64];
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    float radius = new Vector2((x - 31.5f) / 31.5f, (y - 31.5f) / 31.5f).magnitude;
                    float feather = Mathf.Pow(Mathf.Clamp01(1f - radius), 2f);
                    float cloud = 0.65f + 0.35f * Mathf.PerlinNoise(x * 0.12f, y * 0.12f);
                    pixels[y * 64 + x] = new Color(1f, 1f, 1f, feather * cloud);
                }
            smokeTexture.SetPixels(pixels);
            smokeTexture.Apply(false, true);
            smokeMaterial = new Material(shader) { mainTexture = smokeTexture, renderQueue = 3000 };
            var host = new GameObject("Scarface_Smoke");
            host.transform.SetParent(transform, false);
            smoke = new Mesh { name = "Scarface_Smoke" };
            smoke.MarkDynamic();
            host.AddComponent<MeshFilter>().sharedMesh = smoke;
            var renderer = host.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = smokeMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var uv = new Vector2[PuffCount * 4];
            var indices = new int[PuffCount * 6];
            for (int i = 0; i < PuffCount; i++)
            {
                phases[i] = i / (float)PuffCount;
                int v = i * 4, t = i * 6;
                uv[v] = Vector2.zero; uv[v + 1] = Vector2.right;
                uv[v + 2] = Vector2.one; uv[v + 3] = Vector2.up;
                indices[t] = v; indices[t + 1] = v + 1; indices[t + 2] = v + 2;
                indices[t + 3] = v; indices[t + 4] = v + 2; indices[t + 5] = v + 3;
            }
            smoke.vertices = vertices;
            smoke.uv = uv;
            smoke.triangles = indices;
        }

        private void AddBulletHoles(Shader shader)
        {
            bulletMaterial = new Material(shader) { name = "Scarface_BulletHoles", renderQueue = 2990 };
            if (!hideTitle)
            {
                AddBulletHole(transform, new Vector2(-0.23f, 0.355f), 0.031f, 19);
            }
            if (menuLayout == null) return;
            int contentButton = 0;
            foreach (ButtonCollider button in menuLayout.GetComponentsInChildren<ButtonCollider>(true))
            {
                if (button.relatedText == "PreviousPage" || button.relatedText == "NextPage")
                {
                    bool previous = button.relatedText == "PreviousPage";
                    Vector3 scale = button.transform.lossyScale;
                    Vector2 offset = previous ? new Vector2(0.16f, 0.19f) : new Vector2(-0.22f, -0.31f);
                    if (Mathf.Abs(scale.y) > Mathf.Abs(scale.z)) offset = new Vector2(offset.y, offset.x);
                    AddBulletHole(button.transform, offset, previous ? 0.18f : 0.13f, previous ? 41 : 83);
                }
                else if (button.tracked && Manager.GetIndex(button.relatedText) != null)
                {
                    if (contentButton == 1)
                        AddBulletHole(button.transform, new Vector2(-0.37f, 0.28f), 0.24f, 67);
                    else if (contentButton == 4)
                        AddBulletHole(button.transform, new Vector2(0.29f, -0.35f), 0.18f, 109);
                    contentButton++;
                }
            }
        }

        private void AddBulletHole(Transform parent, Vector2 center, float fraction, int seed)
        {
            const int segments = 28;
            var random = new System.Random(seed);
            var points = new List<Vector3>();
            var shades = new List<Color>();
            var triangles = new List<int>();
            Vector3 scale = parent.lossyScale;
            float radius = Mathf.Min(Mathf.Abs(scale.y), Mathf.Abs(scale.z)) * fraction;
            float ry = radius / Mathf.Max(Mathf.Abs(scale.y), 0.0001f);
            float rz = radius / Mathf.Max(Mathf.Abs(scale.z), 0.0001f);
            float rotation = (float)random.NextDouble() * Mathf.PI * 2f;
            float squash = 0.72f + (float)random.NextDouble() * 0.22f;
            Vector3 Position(float angle, float distance)
            {
                float u = Mathf.Cos(angle) * distance, v = Mathf.Sin(angle) * distance * squash;
                return new Vector3(0.515f,
                    center.x + (u * Mathf.Cos(rotation) - v * Mathf.Sin(rotation)) * ry,
                    center.y + (u * Mathf.Sin(rotation) + v * Mathf.Cos(rotation)) * rz);
            }

            points.Add(new Vector3(0.515f, center.x, center.y));
            shades.Add(new Color(0.015f, 0.012f, 0.012f, 1f));
            for (int i = 0; i < segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                float jagged = 0.73f + (float)random.NextDouble() * 0.5f;
                points.Add(Position(angle, jagged * 0.64f));
                shades.Add(new Color(0.025f, 0.02f, 0.02f, 1f));
                points.Add(Position(angle, jagged * (0.77f + (float)random.NextDouble() * 0.13f)));
                float highlight = 0.12f + 0.48f * Mathf.Max(0f, Mathf.Sin(angle + rotation)) * (float)random.NextDouble();
                shades.Add(new Color(highlight, highlight, highlight, 1f));
                points.Add(Position(angle, jagged));
                shades.Add(new Color(0.12f, 0.12f, 0.12f, 0f));
            }
            for (int i = 0; i < segments; i++)
            {
                int a = 1 + i * 3, b = 1 + ((i + 1) % segments) * 3;
                triangles.AddRange(new[] { 0, a, b, a, a + 1, b + 1, a, b + 1, b,
                    a + 1, a + 2, b + 2, a + 1, b + 2, b + 1 });
            }
            int crackCount = random.Next(3, 6);
            for (int i = 0; i < crackCount; i++)
            {
                float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                int start = points.Count;
                points.Add(Position(angle - 0.035f, 0.8f));
                points.Add(Position(angle + 0.035f, 0.8f));
                points.Add(Position(angle + 0.1f, 1.05f + (float)random.NextDouble() * 0.65f));
                shades.Add(new Color(0.25f, 0.25f, 0.25f, 0.9f));
                shades.Add(new Color(0.25f, 0.25f, 0.25f, 0.9f));
                shades.Add(new Color(0.25f, 0.25f, 0.25f, 0f));
                triangles.AddRange(new[] { start, start + 1, start + 2 });
            }
            var mesh = new Mesh { name = "Scarface_BulletHole" };
            mesh.SetVertices(points);
            mesh.SetColors(shades);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            bulletMeshes.Add(mesh);
            var decal = new GameObject("Scarface_BulletHole");
            decal.transform.SetParent(parent, false);
            decal.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = decal.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = bulletMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private Mesh CreateWhiteHalf()
        {
            Vector3 size = transform.localScale;
            var outline = roundMenu
                ? Menu.RoundedLoop(size.y / 2f, size.z / 2f, 0.0255f * roundingAmount, 0.02f * roundingAmount)
                : new List<Vector2> { new Vector2(size.y / 2f, size.z / 2f),
                    new Vector2(-size.y / 2f, size.z / 2f), new Vector2(-size.y / 2f, -size.z / 2f),
                    new Vector2(size.y / 2f, -size.z / 2f) };
            var clipped = new List<Vector2>();
            Vector2 previous = outline[outline.Count - 1];
            foreach (Vector2 point in outline)
            {
                if ((previous.x <= 0f) != (point.x <= 0f))
                    clipped.Add(Vector2.Lerp(previous, point, -previous.x / (point.x - previous.x)));
                if (point.x <= 0f) clipped.Add(point);
                previous = point;
            }
            var points = new Vector3[clipped.Count];
            for (int i = 0; i < points.Length; i++)
                points[i] = new Vector3(0.502f, clipped[i].x / size.y, clipped[i].y / size.z);
            var triangles = new List<int>();
            for (int i = 1; i < points.Length - 1; i++)
                triangles.AddRange(new[] { 0, i, i + 1, 0, i + 1, i });
            var mesh = new Mesh { name = "Scarface_ClippedWhiteHalf", vertices = points, triangles = triangles.ToArray() };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void LateUpdate()
        {
            if (smoke == null) return;
            for (int i = 0; i < PuffCount; i++)
            {
                float age = Mathf.Repeat(Time.time * 0.19f + phases[i], 1f);
                float side = i % 2 == 0 ? -1f : 1f;
                float y = side * (0.48f + age * 0.12f) + Mathf.Sin(age * 8f + i) * 0.055f;
                float z = -0.48f + age * 1.5f;
                float size = Mathf.Lerp(0.065f, 0.23f, age);
                float alpha = Mathf.Sin(age * Mathf.PI) * 0.48f;
                float shade = side > 0 ? 0.75f : 0.38f;
                int v = i * 4;
                vertices[v] = new Vector3(0.54f, y - size, z - size);
                vertices[v + 1] = new Vector3(0.54f, y + size, z - size);
                vertices[v + 2] = new Vector3(0.54f, y + size, z + size);
                vertices[v + 3] = new Vector3(0.54f, y - size, z + size);
                for (int j = 0; j < 4; j++) colors[v + j] = new Color(shade, shade, shade, alpha);
            }
            smoke.vertices = vertices;
            smoke.colors = colors;
            smoke.RecalculateBounds();
        }

        private void OnDestroy()
        {
            foreach (Mesh mesh in bulletMeshes)
                if (mesh != null) Destroy(mesh);
            if (bulletMaterial != null) Destroy(bulletMaterial);
            if (smoke != null) Destroy(smoke);
            if (whiteHalf != null) Destroy(whiteHalf);
            if (smokeMaterial != null) Destroy(smokeMaterial);
            if (whiteMaterial != null) Destroy(whiteMaterial);
            if (smokeTexture != null) Destroy(smokeTexture);
        }
    }
}
