/*
 * ii's Stupid Menu  Modules/Classes/Access/ColorHelp.cs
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
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Access
{
    /// <summary>Moves the colors a color blind eye can't tell apart to ones it can, and draws patterns on the players whose fur color means something.</summary>
    public static class ColorHelp
    {
        public static readonly string[] TypeNames = { "Red Weak", "Green Weak", "Blue Weak", "Patterns Only" };
        public static int Type = 1;
        public static int Strength = 10;
        public static bool NoPatterns;

        // How each kind sees colors, in linear light: Machado, Oliveira and Fernandes 2009, full strength
        private static readonly float[][] seen =
        {
            new[] { 0.152286f, 1.052583f, -0.204868f, 0.114503f, 0.786281f, 0.099216f, -0.003882f, -0.048116f, 1.051998f },
            new[] { 0.367322f, 0.860646f, -0.227968f, 0.280085f, 0.672501f, 0.047413f, -0.011820f, 0.042940f, 0.968881f },
            new[] { 1.255528f, -0.076749f, -0.178779f, -0.078411f, 0.930809f, 0.147602f, 0.004733f, 0.691367f, 0.303900f }
        };

        // Where the lost part of the color goes: into green and blue, or into red and green when blue is the one that is weak
        private static readonly float[] toBlue = { 0f, 0f, 0f, 0.7f, 1f, 0f, 0.7f, 0f, 1f }, toRed = { 1f, 0f, 0.7f, 0f, 1f, 0.7f, 0f, 0f, 0f };

        private static readonly int mixRed = Shader.PropertyToID("_MixRed"), mixGreen = Shader.PropertyToID("_MixGreen"), mixBlue = Shader.PropertyToID("_MixBlue");
        private static readonly int pattern = Shader.PropertyToID("_Pattern"), size = Shader.PropertyToID("_Size"), center = Shader.PropertyToID("_Center"), right = Shader.PropertyToID("_Right"), up = Shader.PropertyToID("_Up");

        private static bool on;
        private static Material mix, mark;
        private static ColorPass pass;
        private static MaterialPropertyBlock block;
        private static readonly Dictionary<VRRig, SkinnedMeshRenderer> marked = new Dictionary<VRRig, SkinnedMeshRenderer>();
        private static readonly List<VRRig> gone = new List<VRRig>();

        /// <summary>The color matrix, row by row.</summary>
        public static float[] Matrix(int type, float strength)
        {
            float[] made = { 1f, 0f, 0f, 0f, 1f, 0f, 0f, 0f, 1f };
            if (type >= seen.Length)
                return made;
            float[] move = type == 2 ? toRed : toBlue;
            for (int row = 0; row < 3; row++)
                for (int column = 0; column < 3; column++)
                    for (int i = 0; i < 3; i++)
                        made[row * 3 + column] += strength * move[row * 3 + i] * ((i == column ? 1f : 0f) - seen[type][i * 3 + column]);
            return made;
        }

        public static void Enable()
        {
            on = true;
            block ??= new MaterialPropertyBlock();
            AccessShaders.Load(bundle =>
            {
                if (!on || mix != null)
                    return;
                mix = new Material(bundle.LoadAsset<Shader>("ColorHelp"));
                mark = AccessShaders.Mark(bundle);
                SetMatrix();
                pass = new ColorPass();
                RenderPipelineManager.beginCameraRendering += BeforeCamera;
            });
        }

        public static void Disable()
        {
            on = false;
            RenderPipelineManager.beginCameraRendering -= BeforeCamera;
            foreach (SkinnedMeshRenderer copy in marked.Values)
                if (copy != null)
                    Object.Destroy(copy.gameObject);
            marked.Clear();
            AccessShaders.Drop(ref mark);
            if (mix != null)
                Object.Destroy(mix);
            mix = null;
            pass = null;
        }

        public static void SetMatrix()
        {
            if (mix == null)
                return;
            float[] made = Matrix(Type, Strength / 10f);
            mix.SetVector(mixRed, new Vector4(made[0], made[1], made[2]));
            mix.SetVector(mixGreen, new Vector4(made[3], made[4], made[5]));
            mix.SetVector(mixBlue, new Vector4(made[6], made[7], made[8]));
        }

        private static void BeforeCamera(ScriptableRenderContext context, Camera camera)
        {
            if (Type >= seen.Length || camera.cameraType != CameraType.Game || camera.targetTexture != null && !camera.stereoEnabled && camera != Camera.main)
                return;
            if (camera.TryGetComponent(out UniversalAdditionalCameraData data) && data.renderType == CameraRenderType.Base)
                data.scriptableRenderer.EnqueuePass(pass);
        }

        // Checks for "it", stripes for who chases, dots for frozen and hunted, and one pattern for each team in Paintbrawl
        private static int PatternOf(int material) => material switch
        {
            1 => 1,
            2 => 2,
            14 => 2,
            3 => 3,
            4 => 5,
            5 => 5,
            6 => 5,
            7 => 5,
            8 => 6,
            9 => 6,
            10 => 6,
            11 => 6,
            _ => 0
        };

        public static void Update()
        {
            if (mark == null)
                return;
            foreach (VRRig rig in marked.Keys)
                if (rig == null || marked[rig] == null || NoPatterns || PatternOf(rig.setMatIndex) == 0 || !rig.gameObject.activeInHierarchy)
                    gone.Add(rig);
            foreach (VRRig rig in gone)
            {
                if (marked[rig] != null)
                    Object.Destroy(marked[rig].gameObject);
                marked.Remove(rig);
            }
            gone.Clear();
            if (NoPatterns || References.MainCamera == null)
                return;

            Transform eye = References.MainCamera.transform;
            foreach (VRRig rig in Players.SeenRigs)
            {
                int which = rig == null || rig.mainSkin == null ? 0 : PatternOf(rig.setMatIndex);
                if (which == 0)
                    continue;
                SkinnedMeshRenderer skin = rig.mainSkin;
                if (!marked.TryGetValue(rig, out SkinnedMeshRenderer copy))
                    marked[rig] = copy = Cover(skin.transform);
                copy.enabled = skin.enabled && skin.sharedMesh != null;
                if (!copy.enabled)
                    continue;
                if (copy.sharedMesh != skin.sharedMesh)
                {
                    copy.sharedMesh = skin.sharedMesh;
                    copy.bones = skin.bones;
                    copy.rootBone = skin.rootBone;
                    copy.localBounds = skin.localBounds;
                    Material[] materials = new Material[skin.sharedMesh.subMeshCount];
                    for (int i = 0; i < materials.Length; i++)
                        materials[i] = mark;
                    copy.sharedMaterials = materials;
                }
                copy.gameObject.layer = skin.gameObject.layer;

                Vector3 middle = rig.transform.position, way = middle - eye.position;
                Quaternion turn = way.sqrMagnitude < 0.0001f ? eye.rotation : Quaternion.LookRotation(way);
                block.SetFloat(pattern, which);
                block.SetFloat(size, 0.1f * rig.scaleFactor);
                block.SetVector(center, middle);
                block.SetVector(right, turn * Vector3.right);
                block.SetVector(up, turn * Vector3.up);
                copy.SetPropertyBlock(block);
            }
        }

        private static SkinnedMeshRenderer Cover(Transform parent)
        {
            GameObject holder = new GameObject("iiMenu_TagPattern");
            holder.transform.SetParent(parent, false);
            SkinnedMeshRenderer made = holder.AddComponent<SkinnedMeshRenderer>();
            made.shadowCastingMode = ShadowCastingMode.Off;
            made.receiveShadows = false;
            made.lightProbeUsage = LightProbeUsage.Off;
            made.reflectionProbeUsage = ReflectionProbeUsage.Off;
            made.skinnedMotionVectors = false;
            return made;
        }

        private sealed class ColorPass : ScriptableRenderPass
        {
            private static readonly MaterialPropertyBlock settings = new MaterialPropertyBlock();
            private static readonly int source = Shader.PropertyToID("_BlitTexture"), area = Shader.PropertyToID("_BlitScaleBias");

            private sealed class Data
            {
                public TextureHandle color, spare;
                public bool stereo, copy;
            }

            public ColorPass()
            {
                // After the Shaders mod, so its picture is changed too
                renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing + 5;
                requiresIntermediateTexture = true;
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                UniversalResourceData resources = frame.Get<UniversalResourceData>();
                UniversalCameraData camera = frame.Get<UniversalCameraData>();
                RenderTextureDescriptor form = camera.cameraTargetDescriptor;
                form.msaaSamples = 1;
                form.bindMS = false;
                form.depthStencilFormat = GraphicsFormat.None;
                form.useMipMap = false;

                using IUnsafeRenderGraphBuilder builder = graph.AddUnsafePass("Colorblind Help", out Data data);
                data.stereo = camera.xr != null && camera.xr.singlePassEnabled;
                data.color = resources.activeColorTexture;
                data.spare = UniversalRenderer.CreateRenderGraphTexture(graph, form, "_ColorHelp", false);
                data.copy = resources.isActiveTargetBackBuffer || !camera.resolveFinalTarget || camera.cameraTargetDescriptor.msaaSamples > 1;
                builder.UseTexture(data.color, AccessFlags.ReadWrite);
                builder.UseTexture(data.spare, AccessFlags.ReadWrite);
                if (!data.copy)
                    resources.cameraColor = data.spare;
                builder.AllowPassCulling(false);
                builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc((Data made, UnsafeGraphContext context) => Render(CommandBufferHelpers.GetNativeCommandBuffer(context.cmd), made));
            }

            private static void Render(CommandBuffer cmd, Data data)
            {
                if (mix == null)
                    return;
                if (data.copy)
                    Blitter.BlitCameraTexture(cmd, data.color, data.spare);
                settings.Clear();
                settings.SetVector(area, new Vector4(1f, 1f, 0f, 0f));
                settings.SetTexture(source, data.copy ? data.spare : data.color);
                CoreUtils.SetRenderTarget(cmd, data.copy ? data.color : data.spare, ClearFlag.None);
                cmd.DrawProcedural(Matrix4x4.identity, mix, data.stereo ? 1 : 0, MeshTopology.Triangles, 3, 1, settings);
            }
        }
    }
}
