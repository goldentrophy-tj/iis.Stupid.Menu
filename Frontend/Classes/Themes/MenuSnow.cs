/*
 * ii's Stupid Menu  Frontend/Classes/Themes/MenuSnow.cs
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
using UnityEngine;
using Random = UnityEngine.Random;

namespace iiMenu.Frontend.Classes.Themes
{
    public class MenuSnow : MonoBehaviour
    {
        private const int Flakes = 70;

        private struct Flake
        {
            public float x, y, speed, size, sway, phase;
        }

        private readonly Flake[] flakes = new Flake[Flakes];
        private readonly Vector3[] vertices = new Vector3[Flakes * 4];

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

            int[] triangles = new int[Flakes * 12];
            for (int i = 0; i < Flakes; i++)
            {
                int start = i * 4, at = i * 12;
                triangles[at] = start; triangles[at + 1] = start + 1; triangles[at + 2] = start + 2;
                triangles[at + 3] = start; triangles[at + 4] = start + 2; triangles[at + 5] = start + 3;
                triangles[at + 6] = start; triangles[at + 7] = start + 2; triangles[at + 8] = start + 1;
                triangles[at + 9] = start; triangles[at + 10] = start + 3; triangles[at + 11] = start + 2;
            }

            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);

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

            float depth = 0.5f + height / scale.x;
            float time = Time.time * 1.3f;

            for (int i = 0; i < Flakes; i++)
            {
                Flake flake = flakes[i];
                flake.y += flake.speed * delta;
                if (flake.y > 1.02f)
                    flake = NewFlake();

                flakes[i] = flake;

                float x = flake.x + Mathf.Sin(time + flake.phase) * flake.sway;
                float u = (0.5f - x) * scale.y, v = (0.5f - flake.y) * scale.z, r = radius * flake.size;

                int start = i * 4;
                vertices[start] = new Vector3(depth, (u + r) / scale.y, v / scale.z);
                vertices[start + 1] = new Vector3(depth, u / scale.y, (v + r) / scale.z);
                vertices[start + 2] = new Vector3(depth, (u - r) / scale.y, v / scale.z);
                vertices[start + 3] = new Vector3(depth, u / scale.y, (v - r) / scale.z);
            }

            mesh.SetVertices(vertices);
            mesh.RecalculateBounds();
        }
    }
}
