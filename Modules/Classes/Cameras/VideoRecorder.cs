/*
 * ii's Stupid Menu  Modules/Classes/Camera/VideoRecorder.cs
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

using iiMenu.Modules.Classes.Scenery;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Cameras
{
    /// <summary>
    /// Draws a fixed number of pictures, at most one each game frame, and hands them to ffmpeg. The time of each picture comes
    /// from its number and not from a clock, so a slow computer gives the same video, only later.
    /// </summary>
    public sealed class VideoRecorder : IDisposable
    {
        // Half of the time between two pictures, like a film camera
        private const double Shutter = 0.5;
        private const float SlowFrame = 1f / 45f;
        private const int Pictures = 5;

        private sealed class Reading
        {
            public NativeArray<byte> Pixels;
            public bool Done, Failed;
        }

        private readonly Camera camera;
        private readonly VideoFile file;
        private readonly int fps, blur;
        private readonly PhotoFaces faces;
        private readonly RenderTexture scene, flat, sum;
        private readonly Material blend, solid;
        private readonly Queue<Reading> readings = new Queue<Reading>();
        private readonly List<NativeArray<byte>> owned = new List<NativeArray<byte>>();
        private bool drawn;

        /// <summary>Seconds into the video of the picture that is being drawn.</summary>
        public double Time { get; private set; }
        /// <summary>Pictures that were drawn, including the ones ffmpeg still has to write.</summary>
        public int Drawn { get; private set; }

        /// <summary>Blur is how many pictures are mixed into one, or 1 for none.</summary>
        public VideoRecorder(Camera camera, int width, int height, int fps, int blur, VideoFile file, Shader blendShader, Shader solidShader, PhotoFaces faces = null)
        {
            this.camera = camera;
            this.file = file;
            this.fps = fps;
            this.blur = blur;
            this.faces = faces;

            // With faces the main camera only says where they are, its own picture is not used
            scene = new RenderTexture(faces == null ? width : 16, faces == null ? height : 16, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = width * height > 4000000 ? 2 : 4 };
            flat = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            if (blur > 1)
            {
                sum = new RenderTexture(width, height, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
                blend = new Material(blendShader);
                solid = new Material(solidShader);
                solid.SetInt("_SrcBlend", (int)BlendMode.One);
                solid.SetInt("_DstBlend", (int)BlendMode.One);
                solid.SetInt("_Cull", (int)CullMode.Off);
                solid.SetInt("_ZWrite", 0);
                solid.SetInt("_ZTest", (int)CompareFunction.Always);
            }

            for (int i = 0; i < Pictures; i++)
            {
                NativeArray<byte> pixels = new NativeArray<byte>(width * height * 4, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
                owned.Add(pixels);
                file.Free.Enqueue(pixels);
            }

            camera.targetTexture = scene;
            camera.enabled = false;
            RenderPipelineManager.endCameraRendering += CameraDrawn;
        }

        private void CameraDrawn(ScriptableRenderContext context, Camera done)
        {
            if (done == camera) drawn = true;
        }

        /// <summary>Draws without keeping the pictures, so textures and cosmetics have time to load.</summary>
        public IEnumerator WarmUp(float seconds, Action<double> show)
        {
            show(Time = 0);
            Draw(true);
            for (float end = UnityEngine.Time.realtimeSinceStartup + seconds; UnityEngine.Time.realtimeSinceStartup < end;)
                yield return null;
            Draw(false);
        }

        private void Draw(bool on)
        {
            camera.enabled = on;
            faces?.Draw(on);
        }

        /// <summary>Show sets the world to a time of the video before each picture. Hold pauses while it is true.</summary>
        public IEnumerator Record(int frames, Action<double> show, Func<bool> hold)
        {
            bool drawing = false, rested = true;
            for (int step = 0; step < frames * blur;)
            {
                yield return null;
                PassOn();
                if (file.Error != null) yield break;

                if (drawing)
                {
                    if (!drawn) continue;
                    drawing = false;
                    Keep(step % blur);
                    step++;
                    if (step == frames * blur) break;
                }

                // The game needs its time back when it gets slow
                bool slow = UnityEngine.Time.unscaledDeltaTime > SlowFrame && !rested;
                rested = slow;
                if (slow || file.Free.IsEmpty || hold())
                {
                    Draw(false);
                    continue;
                }

                show(Time = (step / blur + step % blur * Shutter / blur) / fps);
                drawn = false;
                drawing = true;
                Draw(true);
            }

            Draw(false);
            while (readings.Count > 0 && file.Error == null)
            {
                yield return null;
                PassOn();
            }
            file.Finish();
            while (!file.Ended) yield return null;
        }

        private void Keep(int part)
        {
            if (faces == null) Graphics.Blit(scene, flat);
            else faces.Develop(flat);
            if (blur > 1)
            {
                // Each part counts as much as all before it did, in linear light
                FillAlpha();
                blend.color = new Color(1f, 1f, 1f, 1f / (part + 1));
                if (part == 0) Graphics.Blit(flat, sum);
                else Graphics.Blit(flat, sum, blend);
                if (part < blur - 1) return;
                Graphics.Blit(sum, flat);
            }

            file.Free.TryDequeue(out NativeArray<byte> pixels);
            Reading reading = new Reading { Pixels = pixels };
            AsyncGPUReadback.RequestIntoNativeArray(ref pixels, flat, 0, GraphicsFormat.R8G8B8A8_SRGB, request =>
            {
                reading.Failed = request.hasError;
                reading.Done = true;
            });
            readings.Enqueue(reading);
            Drawn++;
        }

        // What the camera leaves in the alpha would change how much a part counts
        private void FillAlpha()
        {
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = flat;
            solid.SetPass(0);
            GL.PushMatrix();
            GL.LoadOrtho();
            GL.Begin(GL.QUADS);
            GL.Color(new Color(0f, 0f, 0f, 1f));
            GL.Vertex3(0f, 0f, 0f);
            GL.Vertex3(0f, 1f, 0f);
            GL.Vertex3(1f, 1f, 0f);
            GL.Vertex3(1f, 0f, 0f);
            GL.End();
            GL.PopMatrix();
            RenderTexture.active = before;
        }

        private void PassOn()
        {
            while (readings.Count > 0 && readings.Peek().Done)
            {
                Reading reading = readings.Dequeue();
                if (reading.Failed) throw new InvalidOperationException("The graphics card could not hand over a picture.");
                file.Add(reading.Pixels);
            }
        }

        public void Dispose()
        {
            RenderPipelineManager.endCameraRendering -= CameraDrawn;
            if (camera != null) camera.targetTexture = null;
            if (readings.Count > 0) AsyncGPUReadback.WaitAllRequests();

            // Ending ffmpeg can take seconds, and the headset must not wait for it
            Task.Run(() =>
            {
                if (file.Stop())
                    foreach (NativeArray<byte> pixels in owned) pixels.Dispose();
            });

            faces?.Dispose();
            foreach (Object made in new Object[] { scene, flat, sum, blend, solid })
                if (made != null) Object.Destroy(made);
        }
    }
}
