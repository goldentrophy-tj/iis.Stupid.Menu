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

namespace iiMenu.Modules.Classes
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

        private const int ShortSide = 2160;
        private static Coroutine counting;
        private static bool saving;

        private static string Folder => $"{PluginInfo.BaseDirectory}/Photos";

        public static void Take()
        {
            if (Cancel() || saving) return;
            if (TPC == null)
            {
                Notifications.SendFormat("red", "PHOTO", "Your computer's camera is not ready yet.");
                return;
            }
            counting = Coroutines.instance.StartCoroutine(Count(timerSeconds[timer]));
        }

        public static bool Cancel()
        {
            if (counting == null) return false;
            Coroutines.instance.StopCoroutine(counting);
            counting = null;
            Countdown = 0;
            return true;
        }

        private static IEnumerator Count(int seconds)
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
            Coroutines.instance.StartCoroutine(Shoot());
        }

        private static IEnumerator Shoot()
        {
            if (saving || TPC == null) yield break;
            saving = true;

            int width = CameraFrame.Aspect >= 1f ? Mathf.RoundToInt(ShortSide * CameraFrame.Aspect) : ShortSide;
            int height = CameraFrame.Aspect >= 1f ? ShortSide : Mathf.RoundToInt(ShortSide / CameraFrame.Aspect);
            string path = $"{Folder}/{DateTime.Now:yyyy-MM-dd_HH-mm-ss-fff}.png";

            RenderTexture plain = null;
            NativeArray<byte> pixels = default;
            Task save = null;
            bool read = false, failed = false;

            try
            {
                plain = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                Render(plain, width, height);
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

            while (!read) yield return null;
            if (plain != null)
            {
                plain.Release();
                Object.Destroy(plain);
            }

            if (!failed)
            {
                save = Task.Run(() => Save(pixels, width, height, path));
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

        private static void Render(RenderTexture result, int width, int height)
        {
            RenderTexture smooth = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 2);
            Camera = new GameObject("iiMenu_PhotoCamera").AddComponent<Camera>();
            try
            {
                Important.CameraPose(out Vector3 position, out Quaternion rotation, out float fov, out float nearClip);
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

                Camera.Render();
                Graphics.Blit(smooth, result);
            }
            finally
            {
                Camera.targetTexture = null;
                Object.Destroy(Camera.gameObject);
                Camera = null;
                RenderTexture.ReleaseTemporary(smooth);
            }
        }

        private static void Save(NativeArray<byte> pixels, int width, int height, string path)
        {
            for (int i = 3; i < pixels.Length; i += 4)
                pixels[i] = 255;

            using NativeArray<byte> image = ImageConversion.EncodeNativeArrayToPNG(pixels, GraphicsFormat.R8G8B8A8_SRGB, (uint)width, (uint)height);
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(path, image.ToArray());
            PhotoWall.Develop(pixels.AsReadOnlySpan(), width, height);
        }

        public static void OpenFolder()
        {
            Directory.CreateDirectory(Folder);
            Files.Start(Path.GetFullPath(Folder));
        }
    }
}
