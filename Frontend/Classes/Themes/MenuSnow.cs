/*
 * ii's Stupid Menu  Frontend/Classes/Themes/MenuSnow.cs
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

using iiMenu.Extensions;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace iiMenu.Frontend.Classes
{
    public class MenuSnow : MonoBehaviour
    {
        private const int Flakes = 70;

        private struct Flake
        {
            public float x, y, speed, size, sway, phase;
        }

        private readonly Flake[] flakes = new Flake[Flakes];
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<int> triangles = new List<int>();

        private Transform background;
        private Mesh mesh;
        private Material material;

        public static void Attach(GameObject menuBackground)
        {
            GameObject host = new GameObject("MenuSnow");
            host.transform.SetParent(menuBackground.transform, false);
            host.AddComponent<MenuSnow>().background = menuBackground.transform;
        }

        private void Awake()
        {
            mesh = new Mesh { name = "MenuSnow" };
            mesh.MarkDynamic();

            material = new Material(GameObj.FindShader("Universal Render Pipeline/Unlit")) { color = Color.white };

            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer meshRenderer = gameObject.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = material;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;

            for (int i = 0; i < Flakes; i++)
            {
                flakes[i] = NewFlake();
                flakes[i].y = Random.value;
            }
        }

        private void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
            if (material != null) Destroy(material);
        }

        private static Flake NewFlake() => new Flake
        {
            x = Random.value,
            y = -0.02f,
            speed = Random.Range(0.06f, 0.16f),
            size = Random.Range(0.6f, 1.4f),
            sway = Random.Range(0.01f, 0.035f),
            phase = Random.Range(0f, Mathf.PI * 2f)
        };

        private void LateUpdate()
        {
            if (background == null)
                return;

            Vector3 scale = background.lossyScale;
            if (scale.x <= 0f || scale.y <= 0f || scale.z <= 0f)
                return;

            float height = scale.x * 0.6f + 0.003f;
            float radius = Mathf.Min(scale.y, scale.z) * 0.011f;
            float delta = Mathf.Min(Time.deltaTime, 0.05f);

            vertices.Clear();
            triangles.Clear();

            for (int i = 0; i < Flakes; i++)
            {
                Flake flake = flakes[i];
                flake.y += flake.speed * delta;
                if (flake.y > 1.02f)
                    flake = NewFlake();

                flakes[i] = flake;

                float x = flake.x + Mathf.Sin(Time.time * 1.3f + flake.phase) * flake.sway;
                float u = (0.5f - x) * scale.y, v = (0.5f - flake.y) * scale.z, r = radius * flake.size;

                int start = vertices.Count;
                Vector3[] corners = { new Vector3(u + r, v, 0f), new Vector3(u, v + r, 0f), new Vector3(u - r, v, 0f), new Vector3(u, v - r, 0f) };
                foreach (Vector3 corner in corners)
                    vertices.Add(new Vector3(0.5f + height / scale.x, corner.x / scale.y, corner.y / scale.z));

                triangles.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3, start, start + 2, start + 1, start, start + 3, start + 2 });
            }

            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
        }
    }
}
