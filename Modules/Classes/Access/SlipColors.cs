/*
 * ii's Stupid Menu  Modules/Classes/Access/SlipColors.cs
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

using GorillaLocomotion;
using iiMenu.Core;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Access
{
    /// <summary>Tints what your hands would touch by how much it slides. Every part of a merged mesh gets the grip of its own material.</summary>
    public static class SlipColors
    {
        private const int Normal = 0, Slippery = 1, Ice = 2, MostColliders = 1024, MostDraws = 400;

        public static int Range = 8;
        public static bool HideNormal;

        private struct Tint
        {
            public Transform owner;
            public Collider collider;
            public Matrix4x4 local;
            public Mesh mesh;
            public int part, kind;
        }

        // Green, yellow with stripes, blue with dots, and red with a grid for walls of ice. These colors also differ for a color blind eye
        private static readonly Color32[] colors = { new Color32(0, 158, 115, 105), new Color32(240, 228, 66, 115), new Color32(86, 180, 233, 125) };
        private static readonly Color32 wall = new Color32(213, 60, 0, 135);
        private static readonly int[] patterns = { 0, 2, 3 };

        private static readonly Material[] materials = new Material[3];
        private static readonly List<Tint> tints = new List<Tint>();
        private static readonly Collider[] near = new Collider[MostColliders];
        private static readonly List<Material> shared = new List<Material>();
        private static readonly Dictionary<Material, float> known = new Dictionary<Material, float>();
        private static readonly int reach = Shader.PropertyToID("_Reach");
        private static Mesh cube, ball, pill;
        private static bool on;
        private static float nextScan;
        private static Vector3 scanned;

        public static void Enable()
        {
            on = true;
            AccessShaders.Load(bundle =>
            {
                if (!on || materials[0] != null)
                    return;
                for (int i = 0; i < materials.Length; i++)
                {
                    Material made = materials[i] = AccessShaders.Mark(bundle);
                    made.SetColor("_Color", colors[i]);
                    made.SetFloat("_Pattern", patterns[i]);
                    made.SetFloat("_Ink", 0.45f);
                    made.SetFloat("_Size", 0.25f);
                    made.SetFloat("_Lift", 0.01f);
                    made.SetFloat("_World", 1f);
                }
                materials[Ice].SetColor("_SteepColor", wall);
                materials[Ice].SetFloat("_SteepPattern", 4f);
                nextScan = 0f;
            });
        }

        public static void Disable()
        {
            on = false;
            for (int i = 0; i < materials.Length; i++)
                AccessShaders.Drop(ref materials[i]);
            tints.Clear();
            known.Clear();
        }

        public static void Update()
        {
            if (materials[0] == null || References.Player == null || References.MainCamera == null)
                return;
            Vector3 head = References.MainCamera.transform.position;
            if (Time.time >= nextScan || (head - scanned).sqrMagnitude > 1.5f * 1.5f)
                Scan(head);

            foreach (Material material in materials)
                material.SetVector(reach, new Vector4(head.x, head.y, head.z, Range));
            foreach (Tint tint in tints)
            {
                if (tint.collider == null || !tint.collider.enabled)
                    continue;
                RenderParams how = new RenderParams(materials[tint.kind]) { shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false, lightProbeUsage = LightProbeUsage.Off };
                Graphics.RenderMesh(how, tint.mesh, tint.part, tint.owner.localToWorldMatrix * tint.local);
            }
        }

        private static void Scan(Vector3 head)
        {
            nextScan = Time.time + 1f;
            scanned = head;
            tints.Clear();
            if (known.Count > 2048)
                known.Clear();
            int count = Physics.OverlapSphereNonAlloc(head, Range, near, References.Player.locomotionEnabledLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count && tints.Count < MostDraws; i++)
                Add(near[i]);
            System.Array.Clear(near, 0, count);
        }

        private static int KindOf(float slide) =>
            slide > References.Player.iceThreshold ? Ice : slide > References.Player.defaultSlideFactor + 0.05f ? Slippery : Normal;

        // The same rules as GTPlayer.GetSlidePercentage, for a whole collider instead of one triangle
        private static void Add(Collider collider)
        {
            List<GTPlayer.MaterialData> surfaces = References.Player.materialData;
            float plain = References.Player.defaultSlideFactor;
            MeshCollider shape = collider as MeshCollider;
            Mesh mesh = shape != null ? shape.sharedMesh : null;
            float slide = plain;
            bool whole = true;

            if (collider.TryGetComponent(out GorillaSurfaceOverride surface))
            {
                if (surface.slidePercentageOverride >= 0f)
                    slide = surface.slidePercentageOverride;
                else if (surface.overrideIndex >= 0 && surface.overrideIndex < surfaces.Count && surfaces[surface.overrideIndex].overrideSlidePercent)
                    slide = surfaces[surface.overrideIndex].slidePercent;
            }
            else if (mesh != null && !shape.convex && collider.TryGetComponent(out Renderer renderer))
            {
                renderer.GetSharedMaterials(shared);
                whole = shared.Count < 2;
            }

            if (whole)
            {
                int kind = KindOf(slide);
                if (kind == Normal && HideNormal)
                    return;
                if (mesh != null)
                    for (int i = 0; i < mesh.subMeshCount; i++)
                        Put(collider, mesh, i, kind, Matrix4x4.identity);
                else if (collider is BoxCollider box)
                    Put(collider, cube = Shape(cube, PrimitiveType.Cube), 0, kind, Matrix4x4.TRS(box.center, Quaternion.identity, box.size));
                else if (collider is SphereCollider sphere)
                    Put(collider, ball = Shape(ball, PrimitiveType.Sphere), 0, kind, Matrix4x4.TRS(sphere.center, Quaternion.identity, Vector3.one * (sphere.radius * 2f)));
                else if (collider is CapsuleCollider capsule)
                    Put(collider, pill = Shape(pill, PrimitiveType.Capsule), 0, kind, Matrix4x4.TRS(capsule.center,
                        capsule.direction == 0 ? Quaternion.Euler(0f, 0f, 90f) : capsule.direction == 2 ? Quaternion.Euler(90f, 0f, 0f) : Quaternion.identity,
                        new Vector3(capsule.radius * 2f, Mathf.Max(capsule.height * 0.5f, capsule.radius), capsule.radius * 2f)));
                return;
            }

            for (int i = 0; i < mesh.subMeshCount; i++)
            {
                slide = plain;
                Material material = i < shared.Count ? shared[i] : null;
                if (material != null && !known.TryGetValue(material, out slide))
                {
                    string name = material.name;
                    if (name.EndsWith("Uber"))
                        name = name.Substring(0, name.Length - 4);
                    int found = surfaces.FindIndex(entry => entry.matName == name);
                    known[material] = slide = found >= 0 && surfaces[found].overrideSlidePercent ? surfaces[found].slidePercent : plain;
                }
                int kind = KindOf(slide);
                if (kind != Normal || !HideNormal)
                    Put(collider, mesh, i, kind, Matrix4x4.identity);
            }
        }

        private static void Put(Collider collider, Mesh mesh, int part, int kind, Matrix4x4 local)
        {
            if (mesh.GetTopology(part) == MeshTopology.Triangles)
                tints.Add(new Tint { owner = collider.transform, collider = collider, mesh = mesh, part = part, kind = kind, local = local });
        }

        private static Mesh Shape(Mesh ready, PrimitiveType type)
        {
            if (ready != null)
                return ready;
            GameObject sample = GameObject.CreatePrimitive(type);
            ready = sample.GetComponent<MeshFilter>().sharedMesh;
            Object.Destroy(sample);
            return ready;
        }
    }
}
