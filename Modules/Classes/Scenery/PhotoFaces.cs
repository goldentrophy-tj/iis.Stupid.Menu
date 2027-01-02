/*
 * ii's Stupid Menu  Modules/Classes/Scenery/PhotoFaces.cs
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

using iiMenu.Modules.Classes.Lighting;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Scenery
{
    public enum PhotoKind { Flat, Round, Stereo, Half }

    /// <summary>
    /// The extra cameras behind round and 3D pictures. Round is everything around you as one 2:1 picture, Stereo a flat picture for each eye
    /// and Half what is in front of you for each eye, both with the left eye on the left.
    /// </summary>
    public sealed class PhotoFaces : IDisposable
    {
        // A face sees a little more than a quarter turn, so the edges of two never leave a line
        private const float FaceAngle = 92f, EyeGap = 0.064f, Focus = 3f;
        private static readonly Vector3[] turns = { Vector3.zero, new Vector3(0f, 90f), new Vector3(0f, 270f), new Vector3(270f, 0f), new Vector3(90f, 0f), new Vector3(0f, 180f) };
        private static readonly string[] endings = { "", "_360", "_3D_LR", "_180_LR" };
        private static readonly int faceId = Shader.PropertyToID("_Faces"), turnId = Shader.PropertyToID("_Turns"), shapeId = Shader.PropertyToID("_Shape"), resultId = Shader.PropertyToID("_Result");

        private readonly PhotoKind kind;
        private readonly int width, height, faces, eyes;
        private readonly Camera[] cameras;
        private readonly RenderTexture[] shots;
        private readonly RenderTexture all, result;

        /// <summary>Every camera of this kind that is there, they record for other people too.</summary>
        public static readonly HashSet<Camera> Live = new HashSet<Camera>();

        public static string Ending(PhotoKind kind) => endings[(int)kind];
        public static bool NeedsShader(PhotoKind kind) => kind == PhotoKind.Round || kind == PhotoKind.Half;

        /// <summary>Together draws every camera in the same frame and gives each its own picture. Otherwise they share one and Shoot draws them one after another.</summary>
        public PhotoFaces(PhotoKind kind, Camera like, int width, int height, bool together)
        {
            this.kind = kind;
            this.width = width;
            this.height = height;
            faces = kind == PhotoKind.Round ? 6 : kind == PhotoKind.Half ? 5 : 1;
            eyes = kind == PhotoKind.Round ? 1 : 2;
            int across = kind == PhotoKind.Stereo ? width / 2 : Mathf.Min(height / 2 * 92 / 90 / 8 * 8, 4096), down = kind == PhotoKind.Stereo ? height : across;

            cameras = new Camera[faces * eyes];
            shots = new RenderTexture[together ? cameras.Length : 1];
            for (int i = 0; i < shots.Length; i++)
                shots[i] = new RenderTexture(across, down, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 2 };
            if (kind != PhotoKind.Stereo)
            {
                all = new RenderTexture(new RenderTextureDescriptor(across, down, GraphicsFormat.R8G8B8A8_SRGB, 0) { dimension = UnityEngine.Rendering.TextureDimension.Tex2DArray, volumeDepth = cameras.Length });
                result = new RenderTexture(width, height, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { enableRandomWrite = true };
            }

            for (int i = 0; i < cameras.Length; i++)
            {
                Camera camera = cameras[i] = new GameObject("iiMenu_PhotoFace").AddComponent<Camera>();
                camera.CopyFrom(like);
                Live.Add(camera);
                camera.enabled = false;
                camera.depth = like.depth + 1f + i;
                camera.rect = new Rect(0f, 0f, 1f, 1f);
                camera.stereoTargetEye = StereoTargetEyeMask.None;
                camera.targetTexture = shots[together ? i : 0];
                camera.aspect = across / (float)down;
                UniversalAdditionalCameraData from = like.GetUniversalAdditionalCameraData(), to = camera.GetUniversalAdditionalCameraData();
                to.renderPostProcessing = kind == PhotoKind.Stereo && from.renderPostProcessing;
                to.renderShadows = from.renderShadows;
                to.volumeLayerMask = from.volumeLayerMask;
                to.allowXRRendering = false;
                // Effects that look at the whole screen would show where two faces meet
                if (kind != PhotoKind.Stereo)
                    LightingPass.plainCameras.Add(camera);
            }
        }

        public bool Has(Camera camera) => Array.IndexOf(cameras, camera) >= 0;

        public void Draw(bool on)
        {
            foreach (Camera camera in cameras)
                camera.enabled = on;
        }

        /// <summary>Puts the cameras around this view. Round pictures keep the horizon straight.</summary>
        public void Place(Camera view, float scale)
        {
            view.transform.GetPositionAndRotation(out Vector3 position, out Quaternion rotation);
            if (kind != PhotoKind.Stereo)
            {
                Vector3 ahead = Vector3.ProjectOnPlane(rotation * Vector3.forward, Vector3.up);
                rotation = ahead.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(ahead) : Quaternion.identity;
            }
            for (int i = 0; i < cameras.Length; i++)
            {
                Camera camera = cameras[i];
                float side = eyes == 1 ? 0f : (i / faces - 0.5f) * EyeGap * scale;
                camera.transform.SetPositionAndRotation(position + rotation * new Vector3(side, 0f, 0f), kind == PhotoKind.Stereo ? rotation : rotation * Quaternion.Euler(turns[i % faces]));
                camera.nearClipPlane = Mathf.Min(view.nearClipPlane, 0.05f * scale);
                camera.fieldOfView = kind == PhotoKind.Stereo ? view.fieldOfView : FaceAngle;
                if (kind != PhotoKind.Stereo)
                    continue;
                // Both eyes meet a few steps ahead, so what is further away sits behind the picture
                camera.ResetProjectionMatrix();
                Matrix4x4 lens = camera.projectionMatrix;
                lens.m02 -= side / (Focus * scale) * lens.m00;
                camera.projectionMatrix = lens;
            }
        }

        /// <summary>Draws all of it right now.</summary>
        public void Shoot(RenderTexture target)
        {
            for (int i = 0; i < cameras.Length; i++)
            {
                cameras[i].Render();
                Collect(i, shots[0], target);
            }
            Finish(target);
        }

        /// <summary>Makes one picture of what the cameras drew in the last frame.</summary>
        public void Develop(RenderTexture target)
        {
            for (int i = 0; i < cameras.Length; i++)
                Collect(i, shots[i], target);
            Finish(target);
        }

        private void Collect(int i, RenderTexture shot, RenderTexture target)
        {
            if (kind != PhotoKind.Stereo)
            {
                Graphics.Blit(shot, all, 0, i);
                return;
            }
            RenderTexture plain = RenderTexture.GetTemporary(shot.width, shot.height, 0, target.graphicsFormat);
            Graphics.Blit(shot, plain);
            Graphics.CopyTexture(plain, 0, 0, 0, 0, shot.width, shot.height, target, 0, 0, i * shot.width, 0);
            RenderTexture.ReleaseTemporary(plain);
        }

        private void Finish(RenderTexture target)
        {
            if (kind == PhotoKind.Stereo)
                return;
            ComputeShader shader = SceneryFiles.Shader;
            int kernel = shader.FindKernel("Sphere");
            Matrix4x4[] back = new Matrix4x4[6];
            for (int i = 0; i < back.Length; i++)
                back[i] = Matrix4x4.Rotate(Quaternion.Inverse(Quaternion.Euler(turns[i])));
            shader.SetMatrixArray(turnId, back);
            shader.SetVector(shapeId, new Vector4(width, height, faces, 1f / Mathf.Tan(FaceAngle * 0.5f * Mathf.Deg2Rad)));
            shader.SetTexture(kernel, faceId, all);
            shader.SetTexture(kernel, resultId, result);
            shader.Dispatch(kernel, (width + 7) / 8, (height + 7) / 8, 1);
            Graphics.Blit(result, target);
        }

        public void Dispose()
        {
            foreach (Camera camera in cameras)
            {
                LightingPass.plainCameras.Remove(camera);
                Live.Remove(camera);
                if (camera == null)
                    continue;
                camera.targetTexture = null;
                Object.Destroy(camera.gameObject);
            }
            foreach (RenderTexture shot in shots)
                Object.Destroy(shot);
            foreach (RenderTexture made in new[] { all, result })
                if (made != null)
                    Object.Destroy(made);
        }
    }
}
