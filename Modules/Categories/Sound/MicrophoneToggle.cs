/*
 * ii's Stupid Menu  Modules/Categories/Sound/MicrophoneToggle.cs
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

using iiMenu.Core;
using iiMenu.Libraries.Audio;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace iiMenu.Modules.Categories.Sound
{
    public static class MicrophoneToggle
    {
        private static bool wasPressed;
        private static bool armed;
        private static bool wasKeyboardPressed;
        private static GameObject indicator;
        private static Canvas canvas;
        private static RawImage icon;
        internal static AudioClip onSound;
        internal static AudioClip offSound;

        public static void Enable()
        {
            armed = false;
            wasPressed = ControllerInputPoller.instance != null &&
                ControllerInputPoller.instance.rightControllerSecondaryButton;
            wasKeyboardPressed = Keyboard.current != null && Keyboard.current.f2Key.isPressed;
        }

        public static void Update()
        {
            var poller = ControllerInputPoller.instance;
            bool pressed = poller != null && poller.rightControllerSecondaryButton;
            bool keyboardPressed = Keyboard.current != null && Keyboard.current.f2Key.isPressed;
            var mute = Manager.GetIndex("Mute Microphone");
            armed |= pressed && !wasPressed;
            bool letGo = !pressed && wasPressed && armed && !Libraries.Interface.ActionMenu.UsedPress;
            if (letGo || (keyboardPressed && !wasKeyboardPressed))
            {
                mute.SetEnabled(!mute.enabled);
                Microphone.MuteMicrophone(mute.enabled);
                if (onSound == null) onSound = CreateChime(false);
                if (offSound == null) offSound = CreateChime(true);
                Sounds.Play2DAudio(mute.enabled ? offSound : onSound, 0.25f);
            }
            wasPressed = pressed;
            wasKeyboardPressed = keyboardPressed;

            var camera = References.MainCamera;
            if (camera == null) return;
            if (indicator == null)
            {
                indicator = new GameObject("Microphone Toggle HUD", typeof(RectTransform), typeof(Canvas));
                canvas = indicator.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.sortingOrder = 100;
                indicator.GetComponent<RectTransform>().sizeDelta = new Vector2(65f, 65f);
                var imageObject = new GameObject("Microphone Icon", typeof(RectTransform), typeof(RawImage));
                imageObject.transform.SetParent(indicator.transform, false);
                icon = imageObject.GetComponent<RawImage>();
                icon.rectTransform.sizeDelta = new Vector2(65f, 65f);
                icon.raycastTarget = false;
                icon.material = iiMenu.Extensions.TextMeshPro.BackdropMaterial();
                icon.texture = iiMenu.Libraries.Core.Assets.LoadTextureFromURL(
                    $"{PluginInfo.ServerResourcePath}/Images/Mods/Sound/microphone-toggle.png", "Images/Mods/Sound/microphone-toggle.png");
            }

            if (canvas.worldCamera != camera || indicator.transform.parent != camera.transform)
            {
                indicator.transform.SetParent(camera.transform, false);
                indicator.transform.localPosition = new Vector3(0.5f, -1f, 2.6f);
                indicator.transform.localRotation = Quaternion.identity;
                indicator.transform.localScale = Vector3.one * 0.00333333333f;
                canvas.worldCamera = camera;
            }
            icon.uvRect = new Rect(mute.enabled ? 0.5f : 0f, 0f, 0.5f, 1f);
        }

        public static void Disable()
        {
            Object.Destroy(indicator);
            indicator = null;
            canvas = null;
            icon = null;
            Object.Destroy(onSound);
            Object.Destroy(offSound);
            onSound = null;
            offSound = null;
            wasPressed = false;
            wasKeyboardPressed = false;
        }

        private static AudioClip CreateChime(bool muted)
        {
            const int rate = 24000;
            const float noteLength = 0.12f;
            var samples = new float[(int)(rate * noteLength * 2)];
            for (int i = 0; i < samples.Length; i++)
            {
                float time = i / (float)rate;
                bool second = time >= noteLength;
                float localTime = second ? time - noteLength : time;
                float frequency = second ^ muted ? 1046.5f : 783.99f;
                float envelope = Mathf.Sin(Mathf.PI * localTime / noteLength);
                samples[i] = 0.5f * envelope * envelope * Mathf.Sin(2f * Mathf.PI * frequency * localTime);
            }
            var clip = AudioClip.Create(muted ? "Mic Off Chime" : "Mic On Chime", samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
