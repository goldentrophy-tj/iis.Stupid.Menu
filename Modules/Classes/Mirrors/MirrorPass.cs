/*
 * ii's Stupid Menu  Modules/Classes/Mirrors/MirrorPass.cs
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
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace iiMenu.Modules.Classes.Mirrors
{
    /// <summary>Draws the glass of every mirror. Each eye has its own picture, which the game's shaders can't do, so the eyes are drawn one by one.</summary>
    public sealed class MirrorPass : ScriptableRenderPass
    {
        private static readonly int MainTex = Shader.PropertyToID("_MainTex");

        private readonly Material material;
        private readonly Mesh glass;
        private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();

        private sealed class Data
        {
            public TextureHandle Color, Depth;
            public UniversalCameraData Camera;
            public bool Stereo;
            public int Slot;
        }

        public MirrorPass()
        {
            renderPassEvent = RenderPassEvent.AfterRenderingOpaques;
            material = new Material(GameObj.FindShader("UI/Default")) { hideFlags = HideFlags.HideAndDontSave };
            material.SetInt("unity_GUIZTestMode", (int)CompareFunction.LessEqual);
            glass = new Mesh
            {
                hideFlags = HideFlags.HideAndDontSave,
                vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f) },
                uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one },
                colors32 = new[] { new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255) },
                triangles = new[] { 0, 1, 2, 2, 1, 3 }
            };
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            UniversalResourceData resources = frame.Get<UniversalResourceData>();
            UniversalCameraData camera = frame.Get<UniversalCameraData>();

            using IUnsafeRenderGraphBuilder builder = graph.AddUnsafePass("Placeable Mirror", out Data data);
            data.Color = resources.activeColorTexture;
            data.Depth = resources.activeDepthTexture;
            data.Camera = camera;
            data.Stereo = camera.xr != null && camera.xr.singlePassEnabled;
            data.Slot = camera.xr is { enabled: true, singlePassEnabled: false } ? camera.xr.multipassId : camera.camera.stereoEnabled ? 0 : 2;
            builder.UseTexture(data.Color, AccessFlags.ReadWrite);
            builder.UseTexture(data.Depth, AccessFlags.ReadWrite);
            builder.AllowPassCulling(false);
            builder.AllowGlobalStateModification(true);
            builder.SetRenderFunc((Data pass, UnsafeGraphContext context) => Render(CommandBufferHelpers.GetNativeCommandBuffer(context.cmd), pass));
        }

        private void Render(CommandBuffer cmd, Data data)
        {
            RTHandle color = data.Color, depth = data.Depth;
            if (!data.Stereo)
            {
                cmd.SetRenderTarget(color, depth);
                cmd.SetViewport(data.Camera.camera.targetTexture == null && color.rt == null ? data.Camera.camera.pixelRect : new Rect(0f, 0f, data.Camera.cameraTargetDescriptor.width, data.Camera.cameraTargetDescriptor.height));
                Draw(cmd, data.Slot);
                return;
            }

            bool flipped = data.Camera.IsRenderTargetProjectionMatrixFlipped(color, depth);
            data.Camera.xr.StopSinglePass(cmd);
            // The left eye goes last, because its matrices are the ones the rest of the frame expects
            for (int eye = 1; eye >= 0; eye--)
            {
                cmd.SetRenderTarget(new RenderTargetIdentifier(color.nameID, 0, CubemapFace.Unknown, eye), new RenderTargetIdentifier(depth.nameID, 0, CubemapFace.Unknown, eye));
                RenderingUtils.SetViewAndProjectionMatrices(cmd, data.Camera.GetViewMatrix(eye), GL.GetGPUProjectionMatrix(data.Camera.GetProjectionMatrix(eye), flipped), false);
                Draw(cmd, eye);
            }
            cmd.SetRenderTarget(new RenderTargetIdentifier(color.nameID, 0, CubemapFace.Unknown, -1), new RenderTargetIdentifier(depth.nameID, 0, CubemapFace.Unknown, -1));
            data.Camera.xr.StartSinglePass(cmd);
        }

        private void Draw(CommandBuffer cmd, int slot)
        {
            foreach (PlaceableMirror.Mirror mirror in PlaceableMirror.mirrors)
            {
                if (mirror.root == null || mirror == PlaceableMirror.Taking) continue;
                RenderTexture picture = mirror.pictures[slot] != null ? mirror.pictures[slot] : mirror.pictures[0] != null ? mirror.pictures[0] : mirror.pictures[2];
                if (picture == null) continue;
                block.SetTexture(MainTex, picture);
                cmd.DrawMesh(glass, mirror.Glass, material, 0, 0, block);
            }
        }

        public void Dispose()
        {
            Object.Destroy(material);
            Object.Destroy(glass);
        }
    }
}
