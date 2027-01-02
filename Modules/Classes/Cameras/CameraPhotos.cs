/*
 * ii's Stupid Menu  Modules/Classes/Camera/CameraPhotos.cs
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

using iiMenu.Modules.Classes.Making;
using iiMenu.Modules.Classes.Scenery;
using iiMenu.Modules.Classes.Toys;
using System;
using System.Collections;
using System.IO;
using System.Threading.Tasks;
using iiMenu.Core;
using iiMenu.Libraries.Audio;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Interface;
using iiMenu.Modules.Categories;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static iiMenu.Frontend.Settings;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Cameras
{
    /// <summary>Takes pictures with whichever camera is on the computer screen.</summary>
    public static class CameraPhotos
    {
        public static readonly string[] TimerNames = { "Off", "3s", "5s", "10s" };
        private static readonly int[] timerSeconds = { 0, 3, 5, 10 };
        public static int timer;

        /// <summary>Seconds until the picture, or 0 when no timer is running.</summary>
        public static int Countdown { get; private set; }
        public static Camera Camera { get; private set; }

        private const int ShortSide = 2160, RoundWidth = 8192;
        private static bool frozen;
        private static Vector3 frozenPosition;
        private static Quaternion frozenRotation;
        private static float frozenFov, frozenClip;
        private static Coroutine counting;
        private static bool saving;

        private static string Folder => $"{PluginInfo.BaseDirectory}/Photos";

        public static void Take() => Take(PhotoKind.Flat, false);

        public static void TakePainting() => SceneryFiles.Load("Light Painting Photo", () => Take(PhotoKind.Flat, true));

        public static void Take(PhotoKind kind)
        {
            if (PhotoFaces.NeedsShader(kind)) SceneryFiles.Load("The photo", () => Take(kind, false));
            else Take(kind, false);
        }

        private static void Take(PhotoKind kind, bool painting)
        {
            if (Cancel() || saving) return;
            if (TPC == null)
            {
                Notifications.SendFormat("red", "PHOTO", "Your computer's camera is not ready yet.");
                return;
            }
            counting = Coroutines.instance.StartCoroutine(Count(timerSeconds[timer], kind, painting));
        }

        public static bool Cancel()
        {
            if (counting == null) return false;
            Coroutines.instance.StopCoroutine(counting);
            counting = null;
            Countdown = 0;
            return true;
        }

        private static IEnumerator Count(int seconds, PhotoKind kind, bool painting)
        {
            float end = Time.unscaledTime + seconds;
            while (Time.unscaledTime < end)
            {
                int left = Mathf.CeilToInt(end - Time.unscaledTime);
                if (left != Countdown)
                {
                    Countdown = left;
                    Sounds.Play(Sounds.DefaultSounds["Button"], vibrate: false);
                }
                yield return null;
            }

            Countdown = 0;
            counting = null;
            // The number is gone from the held camera one frame later
            yield return null;
            Coroutines.instance.StartCoroutine(Shoot(kind, painting));
        }

        private static IEnumerator Shoot(PhotoKind kind, bool painting)
        {
            if (saving || TPC == null) yield break;
            saving = true;

            int width = CameraFrame.Aspect >= 1f ? Mathf.RoundToInt(ShortSide * CameraFrame.Aspect) : ShortSide;
            int height = CameraFrame.Aspect >= 1f ? ShortSide : Mathf.RoundToInt(ShortSide / CameraFrame.Aspect);
            if (painting) (width, height) = (width / 2, height / 2);
            if (kind == PhotoKind.Stereo) width *= 2;
            if (PhotoFaces.NeedsShader(kind)) (width, height) = (RoundWidth, RoundWidth / 2);
            string path = $"{Folder}/{DateTime.Now:yyyy-MM-dd_HH-mm-ss-fff}{PhotoFaces.Ending(kind)}.{(PhotoFaces.NeedsShader(kind) ? "jpg" : "png")}";

            RenderTexture plain = null;
            NativeArray<byte> pixels = default;
            Task save = null;
            bool read = false, failed = false;
            LightPainting paint = null;
            frozen = painting;
            if (painting)
            {
                Important.CameraPose(out frozenPosition, out frozenRotation, out frozenFov, out frozenClip);
                paint = new LightPainting(width, height);
                Notifications.SendFormat("green", "PHOTO", $"The shutter is open for {LightPainting.Seconds} seconds.");
                RenderTexture frame = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                for (float end = Time.unscaledTime + LightPainting.Seconds; Time.unscaledTime < end && !failed;)
                {
                    try
                    {
                        paint.MoveLights();
                        Render(frame, width, height, kind);
                        paint.Add(frame);
                    }
                    catch (Exception exception)
                    {
                        Logs.LogError($"Could not take a light painting: {exception}");
                        failed = true;
                    }
                    yield return null;
                }
                RenderTexture.ReleaseTemporary(frame);
                frozen = false;
                RemoveCamera();
                Sounds.Play(Sounds.DefaultSounds["Button"], vibrate: false);
            }

            try
            {
                if (failed) throw new InvalidOperationException("The light painting stopped.");
                plain = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                if (paint != null) paint.Develop(plain);
                else Render(plain, width, height, kind);
                pixels = new NativeArray<byte>(width * height * 4, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
                AsyncGPUReadback.RequestIntoNativeArray(ref pixels, plain, 0, GraphicsFormat.R8G8B8A8_SRGB, request =>
                {
                    failed = request.hasError;
                    read = true;
                });
            }
            catch (Exception exception)
            {
                Logs.LogError($"Could not take a photo: {exception}");
                failed = read = true;
            }

            paint?.Dispose();
            while (!read) yield return null;
            if (plain != null)
            {
                plain.Release();
                Object.Destroy(plain);
            }

            if (!failed)
            {
                save = Task.Run(() => Save(pixels, width, height, path, kind));
                while (!save.IsCompleted) yield return null;
                if (save.IsFaulted)
                {
                    Logs.LogError($"Could not save a photo: {save.Exception?.GetBaseException()}");
                    failed = true;
                }
            }

            if (pixels.IsCreated) pixels.Dispose();
            saving = false;

            if (failed) Notifications.SendFormat("red", "PHOTO", "Could not save that photo.");
            else Notifications.SendFormat("green", "PHOTO", $"Saved {Path.GetFileName(path)}.");
        }

        private static void Render(RenderTexture result, int width, int height, PhotoKind kind)
        {
            RenderTexture smooth = RenderTexture.GetTemporary(kind == PhotoKind.Flat ? width : 16, kind == PhotoKind.Flat ? height : 16, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 2);
            if (Camera == null) Camera = new GameObject("iiMenu_PhotoCamera").AddComponent<Camera>();
            try
            {
                Important.CameraPose(out Vector3 position, out Quaternion rotation, out float fov, out float nearClip);
                if (frozen) (position, rotation, fov, nearClip) = (frozenPosition, frozenRotation, frozenFov, frozenClip);
                Camera.CopyFrom(TPC);
                Camera.enabled = false;
                Camera.stereoTargetEye = StereoTargetEyeMask.None;
                Camera.rect = new Rect(0f, 0f, 1f, 1f);
                Camera.targetTexture = smooth;
                Camera.ResetAspect();
                Camera.fieldOfView = fov;
                Camera.nearClipPlane = nearClip;
                Camera.transform.SetPositionAndRotation(position, rotation);

                UniversalAdditionalCameraData from = TPC.GetUniversalAdditionalCameraData(), to = Camera.GetUniversalAdditionalCameraData();
                to.renderPostProcessing = from.renderPostProcessing;
                to.renderShadows = from.renderShadows;
                to.volumeLayerMask = from.volumeLayerMask;
                to.allowXRRendering = false;

                if (kind != PhotoKind.Flat)
                {
                    using PhotoFaces faces = new PhotoFaces(kind, Camera, width, height, false);
                    faces.Place(Camera, ToyPlayer.Ready ? ToyPlayer.Scale : 1f);
                    faces.Shoot(result);
                    return;
                }
                Camera.Render();
                Graphics.Blit(smooth, result);
            }
            finally
            {
                Camera.targetTexture = null;
                if (!frozen) RemoveCamera();
                RenderTexture.ReleaseTemporary(smooth);
            }
        }

        private static void RemoveCamera()
        {
            if (Camera != null) Object.Destroy(Camera.gameObject);
            Camera = null;
        }

        private static void Save(NativeArray<byte> pixels, int width, int height, string path, PhotoKind kind)
        {
            for (int i = 3; i < pixels.Length; i += 4)
                pixels[i] = 255;

            Directory.CreateDirectory(Folder);
            if (PhotoFaces.NeedsShader(kind))
            {
                using NativeArray<byte> picture = ImageConversion.EncodeNativeArrayToJPG(pixels, GraphicsFormat.R8G8B8A8_SRGB, (uint)width, (uint)height, 0, 95);
                File.WriteAllBytes(path, kind == PhotoKind.Round ? MarkRound(picture.ToArray(), width, height) : picture.ToArray());
                return;
            }
            using NativeArray<byte> image = ImageConversion.EncodeNativeArrayToPNG(pixels, GraphicsFormat.R8G8B8A8_SRGB, (uint)width, (uint)height);
            File.WriteAllBytes(path, image.ToArray());
            PhotoWall.Develop(pixels.AsReadOnlySpan(), width, height);
        }

        /// <summary>Adds the note that makes photo apps and websites show a picture as a round one.</summary>
        internal static byte[] MarkRound(byte[] picture, int width, int height)
        {
            string note = "http://ns.adobe.com/xap/1.0/\0<x:xmpmeta xmlns:x=\"adobe:ns:meta/\"><rdf:RDF xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\"><rdf:Description rdf:about=\"\" " +
                "xmlns:GPano=\"http://ns.google.com/photos/1.0/panorama/\" GPano:ProjectionType=\"equirectangular\" GPano:UsePanoramaViewer=\"True\" " +
                $"GPano:CroppedAreaImageWidthPixels=\"{width}\" GPano:CroppedAreaImageHeightPixels=\"{height}\" GPano:FullPanoWidthPixels=\"{width}\" GPano:FullPanoHeightPixels=\"{height}\" " +
                "GPano:CroppedAreaLeftPixels=\"0\" GPano:CroppedAreaTopPixels=\"0\"/></rdf:RDF></x:xmpmeta>";
            byte[] text = System.Text.Encoding.ASCII.GetBytes(note), marked = new byte[picture.Length + text.Length + 4];
            int size = text.Length + 2;
            Array.Copy(picture, marked, 2);
            (marked[2], marked[3], marked[4], marked[5]) = (0xFF, 0xE1, (byte)(size >> 8), (byte)size);
            text.CopyTo(marked, 6);
            Array.Copy(picture, 2, marked, 6 + text.Length, picture.Length - 2);
            return marked;
        }

        public static void OpenFolder()
        {
            Directory.CreateDirectory(Folder);
            Files.Start(Path.GetFullPath(Folder));
        }
    }
}
