/*
 * ii's Stupid Menu  Libraries/Interface/ProfilePicture.cs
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
using iiMenu.Extensions;
using iiMenu.Modules.Categories;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static iiMenu.Frontend.Settings;
using Object = UnityEngine.Object;

namespace iiMenu.Libraries.Interface
{
    // A live portrait of the local gorilla's head, rendered by a small camera that sits in front of it
    public static class ProfilePicture
    {
        private static RenderTexture texture;
        private static Camera portraitCamera;
        private static Sprite circle;
        private static bool subscribed;
        private static GameObject hiddenFor;
        private static Renderer[] menuRenderers = new Renderer[0];

        public static Texture Texture
        {
            get
            {
                Ensure();
                return texture;
            }
        }

        public static Sprite Circle
        {
            get
            {
                if (circle != null)
                    return circle;

                const int size = 128;
                Texture2D mask = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size / 2f, size / 2f));
                        mask.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(size / 2f - distance)));
                    }

                mask.Apply();
                return circle = Sprite.Create(mask, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f));
            }
        }

        private static void Ensure()
        {
            if (texture == null)
                texture = new RenderTexture(256, 256, 16, RenderTextureFormat.ARGB32);

            if (!subscribed)
            {
                subscribed = true;
                RenderPipelineManager.beginCameraRendering += (_, camera) => HideMenu(camera, true);
                RenderPipelineManager.endCameraRendering += (_, camera) => HideMenu(camera, false);
            }

            if (portraitCamera != null || References.LocalRig == null || References.LocalRig.headMesh == null)
                return;

            GameObject cameraObject = new GameObject("iiMenu_ProfileCamera");
            cameraObject.transform.SetParent(References.LocalRig.headMesh.transform, false);
            cameraObject.transform.localPosition = new Vector3(0f, 0.04f, 0.6f);
            cameraObject.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            portraitCamera = cameraObject.AddComponent<Camera>();
            portraitCamera.targetTexture = texture;
            portraitCamera.clearFlags = CameraClearFlags.SolidColor;
            portraitCamera.backgroundColor = new Color(0.1f, 0.24f, 0.28f, 1f);
            portraitCamera.fieldOfView = 30f;
            portraitCamera.nearClipPlane = 0.05f;
            portraitCamera.farClipPlane = 0.95f;
            portraitCamera.depth = -50f;
        }

        // The menu is usually between the camera and the head, so its own meshes are left out of the portrait
        private static void HideMenu(Camera camera, bool hide)
        {
            if (camera != portraitCamera || portraitCamera == null)
                return;

            if (hide && menu != null && hiddenFor != menu)
            {
                hiddenFor = menu;
                menuRenderers = menu.GetComponentsInChildren<Renderer>(true);
            }

            foreach (Renderer renderer in menuRenderers)
                if (renderer != null)
                    renderer.forceRenderingOff = hide;
        }

        public static void SetActive(bool active)
        {
            if (portraitCamera != null)
                portraitCamera.enabled = active;
        }

        #region Player portraits
        private class Portrait
        {
            public RenderTexture texture;
            public int look;
            public float checkTime;
            public float drawTime;
        }

        // Zone looks that would tint a portrait
        private static readonly int[] zoneTints =
        {
            Shader.PropertyToID("_GreyZoneActive"),
            Shader.PropertyToID("_GTGameModes_PlayableBoundary_IsEnabled"),
            Shader.PropertyToID("_GT_DesaturateAndTint_TintAmount")
        };
        private const string ZoneLights = "_ZONE_DYNAMIC_LIGHTS__CUSTOMVERTEX";
        private const int PortraitSize = 256;

        private static readonly Dictionary<VRRig, Portrait> portraits = new Dictionary<VRRig, Portrait>();
        private static readonly List<(Mesh mesh, Matrix4x4 matrix, Material material, int submesh, MaterialPropertyBlock block)> portraitDraws = new List<(Mesh, Matrix4x4, Material, int, MaterialPropertyBlock)>();
        private static readonly List<Renderer> portraitRenderers = new List<Renderer>();
        private static Material portraitFill;
        private static Material portraitCut;
        private static Mesh portraitCircle;
        private static int portraitFrame;

        /// <summary>
        /// A round head and shoulders picture of what the player looks like, or null while there is none.
        /// Ask for it every frame it is on screen. At most one is checked or drawn per frame.
        /// </summary>
        public static Texture PlayerPortrait(VRRig rig)
        {
            if (rig == null)
                return null;

            if (!portraits.TryGetValue(rig, out Portrait portrait))
                portraits.Add(rig, portrait = new Portrait());

            if (portraitFrame != Time.frameCount && Time.unscaledTime >= portrait.checkTime)
            {
                portraitFrame = Time.frameCount;
                portrait.checkTime = Time.unscaledTime + 0.5f;

                int look = Look(rig);
                if (look != portrait.look || Time.unscaledTime >= portrait.drawTime)
                {
                    portrait.look = look;
                    portrait.drawTime = Time.unscaledTime + 10f;
                    DrawPortrait(rig, portrait);
                }
            }

            return portrait.texture;
        }

        public static void ReleasePortraits(Predicate<VRRig> keep = null)
        {
            foreach (VRRig rig in new List<VRRig>(portraits.Keys))
            {
                if (rig != null && keep != null && keep(rig))
                    continue;

                Object.Destroy(portraits[rig].texture);
                portraits.Remove(rig);
            }
        }

        private static IEnumerable<GameObject> Worn(VRRig rig)
        {
            foreach (GameObject cosmetic in rig.cosmetics)
                if (cosmetic != null && cosmetic.activeInHierarchy)
                    yield return cosmetic;
            foreach (GameObject cosmetic in rig.overrideCosmetics)
                if (cosmetic != null && cosmetic.activeInHierarchy)
                    yield return cosmetic;
        }

        private static int Look(VRRig rig)
        {
            SkinnedMeshRenderer body = rig.bodyRenderer.ActiveBody;
            if (body == null)
                return 0;

            HashCode look = new HashCode();
            look.Add(rig.setMatIndex);
            look.Add(rig.playerColor);
            look.Add(body);
            look.Add(body.sharedMesh);
            look.Add(rig.materialsToChangeTo[0]);
            foreach (GameObject cosmetic in Worn(rig))
                look.Add(cosmetic);
            return look.ToHashCode();
        }

        // Drawn by hand in the bind pose instead of with a camera: nothing in the world is touched, no other effect runs,
        // it works for rigs that are hidden or far away, and hands are never in front of the face
        private static void DrawPortrait(VRRig rig, Portrait portrait)
        {
            SkinnedMeshRenderer body = rig.bodyRenderer.ActiveBody;
            if (body == null || body.sharedMesh == null || rig.mainSkin.sharedMesh == null)
            {
                Object.Destroy(portrait.texture);
                portrait.texture = null;
                return;
            }

            Transform[] bones = rig.mainSkin.bones;
            Matrix4x4[] poses = rig.mainSkin.sharedMesh.bindposes;

            Material[] fur = PlainMaterials(body);
            if (body == rig.mainSkin && fur.Length > 0)
            {
                fur = (Material[])fur.Clone();
                fur[0] = rig.materialsToChangeTo[Mathf.Clamp(rig.setMatIndex, 0, rig.materialsToChangeTo.Length - 1)];
            }

            portraitDraws.Clear();
            AddPortraitPart(body, fur, bones, poses);
            if (rig.bodyRenderer.renderFace && rig.bodyRenderer.faceRenderer != null)
                AddPortraitPart(rig.bodyRenderer.faceRenderer, PlainMaterials(rig.bodyRenderer.faceRenderer), bones, poses);

            foreach (GameObject cosmetic in Worn(rig))
            {
                cosmetic.GetComponentsInChildren(false, portraitRenderers);
                foreach (Renderer renderer in portraitRenderers)
                    if (renderer.enabled)
                        AddPortraitPart(renderer, PlainMaterials(renderer), bones, poses);
            }

            portraitDraws.Sort((a, b) => a.material.renderQueue.CompareTo(b.material.renderQueue));

            if (portrait.texture == null)
                portrait.texture = new RenderTexture(PortraitSize, PortraitSize, 0, RenderTextureFormat.ARGB32) { useMipMap = true, autoGenerateMips = false };
            if (portraitCircle == null)
                MakePortraitCircle();

            // High up, away from the zone's fog and water
            Matrix4x4 place = Matrix4x4.Translate(new Vector3(0f, 1000f, 0f));
            Vector3 eye = place.MultiplyPoint3x4(new Vector3(0f, 0.24f, 1.8f));
            Matrix4x4 view = Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) * Matrix4x4.TRS(eye, Quaternion.Euler(0f, 180f, 0f), Vector3.one).inverse;

            RenderTexture canvas = RenderTexture.GetTemporary(PortraitSize, PortraitSize, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default, 4);
            CommandBuffer cmd = new CommandBuffer { name = "iiMenu_PlayerPortrait" };
            cmd.SetRenderTarget(canvas);
            cmd.ClearRenderTarget(true, true, Color.clear);
            cmd.SetViewProjectionMatrices(view, Matrix4x4.Perspective(20f, 1f, 0.3f, 4f));
            cmd.SetGlobalVector("_WorldSpaceCameraPos", eye);
            // It is zero outside of a camera, which turns glowing materials black
            cmd.SetGlobalVector("_Time", new Vector4(1f, 20f, 40f, 60f));
            foreach (int tint in zoneTints)
                cmd.SetGlobalFloat(tint, 0f);
            cmd.DisableShaderKeyword(ZoneLights);

            foreach (var (mesh, matrix, material, submesh, block) in portraitDraws)
                cmd.DrawMesh(mesh, place * matrix, material, submesh, ForwardPass(material.shader), block);

            // The game's shaders leave anything in alpha: solid wherever something was drawn, then cut round
            Matrix4x4 cover = Matrix4x4.TRS(eye + Vector3.back * 3.9f, Quaternion.identity, Vector3.one * (3.9f * Mathf.Tan(10f * Mathf.Deg2Rad)));
            cmd.DrawMesh(portraitCircle, cover, portraitFill, 0, 0);
            cmd.DrawMesh(portraitCircle, cover, portraitCut, 1, 0);

            foreach (int tint in zoneTints)
                cmd.SetGlobalFloat(tint, Shader.GetGlobalFloat(tint));
            if (Shader.IsKeywordEnabled(ZoneLights))
                cmd.EnableShaderKeyword(ZoneLights);

            cmd.Blit(canvas, portrait.texture);
            cmd.GenerateMips(portrait.texture);
            Graphics.ExecuteCommandBuffer(cmd);
            cmd.Release();
            RenderTexture.ReleaseTemporary(canvas);
            portraitDraws.Clear();
        }

        private static Material[] PlainMaterials(Renderer renderer) =>
            Visual.originalMaterials.TryGetValue(renderer, out Material[] originals) ? originals : renderer.sharedMaterials;

        private static void AddPortraitPart(Renderer renderer, Material[] materials, Transform[] bones, Matrix4x4[] poses)
        {
            Mesh mesh;
            Transform anchor = renderer.transform;
            Matrix4x4 matrix = Matrix4x4.identity;

            if (renderer is SkinnedMeshRenderer skin)
            {
                mesh = skin.sharedMesh;
                Transform[] own = skin.bones;
                if (mesh != null && own.Length > 0 && own[0] != null)
                {
                    anchor = own[0];
                    matrix = mesh.bindposes[0];
                }
            }
            else
                mesh = renderer is MeshRenderer && renderer.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;

            if (mesh == null)
                return;

            // The body's bones are copies below the rig's bones that cosmetics hang on
            int bone = -1;
            for (Transform parent = anchor; parent != null && bone < 0; parent = parent.parent)
                bone = Array.FindIndex(bones, part => part != null && (part == parent || part.parent == parent));
            if (bone < 0)
                return;

            matrix = poses[bone].inverse * bones[bone].worldToLocalMatrix * anchor.localToWorldMatrix * matrix;

            MaterialPropertyBlock block = null;
            if (renderer.HasPropertyBlock())
                renderer.GetPropertyBlock(block = new MaterialPropertyBlock());

            for (int i = 0; i < materials.Length; i++)
                if (materials[i] != null)
                    portraitDraws.Add((mesh, matrix, materials[i], Mathf.Min(i, mesh.subMeshCount - 1), block));
        }

        private static int ForwardPass(Shader shader)
        {
            for (int i = 0; i < shader.passCount; i++)
            {
                string mode = shader.FindPassTagValue(i, new ShaderTagId("LightMode")).name;
                if (mode == "UniversalForward" || mode == "UniversalForwardOnly" || mode == "SRPDefaultUnlit")
                    return i;
            }
            return 0;
        }

        private static void MakePortraitCircle()
        {
            Material Make(BlendMode source, BlendMode target, CompareFunction test)
            {
                Material material = new Material(GameObj.FindShader("Hidden/Internal-Colored"));
                material.SetInt("_SrcBlend", (int)source);
                material.SetInt("_DstBlend", (int)target);
                material.SetInt("_ZTest", (int)test);
                material.SetInt("_ZWrite", 0);
                material.SetInt("_Cull", (int)CullMode.Off);
                return material;
            }

            portraitFill = Make(BlendMode.One, BlendMode.One, CompareFunction.Greater);
            portraitCut = Make(BlendMode.Zero, BlendMode.OneMinusSrcAlpha, CompareFunction.Always);

            const int steps = 64;
            List<Vector3> points = new List<Vector3> { new Vector3(-1f, -1f), new Vector3(-1f, 1f), new Vector3(1f, 1f), new Vector3(1f, -1f) };
            List<Color> colors = new List<Color> { Color.black, Color.black, Color.black, Color.black };
            List<int> ring = new List<int>();
            for (int i = 0; i < steps; i++)
            {
                float angle = i * Mathf.PI * 2f / steps;
                Vector3 direction = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle));
                foreach (float radius in new[] { 0.975f, 0.995f, 1.5f })
                {
                    points.Add(direction * radius);
                    colors.Add(radius < 0.98f ? Color.clear : Color.black);
                }

                int from = 4 + i * 3, to = 4 + (i + 1) % steps * 3;
                for (int k = 0; k < 2; k++)
                    ring.AddRange(new[] { from + k, from + k + 1, to + k + 1, from + k, to + k + 1, to + k });
            }

            portraitCircle = new Mesh { subMeshCount = 2 };
            portraitCircle.SetVertices(points);
            portraitCircle.SetColors(colors);
            portraitCircle.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            portraitCircle.SetTriangles(ring, 1);
        }
        #endregion
    }
}
