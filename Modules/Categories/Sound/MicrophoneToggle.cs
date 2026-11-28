using iiMenu.Core;
using iiMenu.Libraries.Audio;
using iiMenu.Libraries.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace iiMenu.Modules.Categories.Sound
{
    public static class MicrophoneToggle
    {
        private static bool wasPressed;
        private static bool wasKeyboardPressed;
        private static GameObject indicator;
        private static RawImage icon;
        private static AudioClip onSound;
        private static AudioClip offSound;

        public static void Enable()
        {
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
            if ((pressed && !wasPressed) || (keyboardPressed && !wasKeyboardPressed))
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
                indicator.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
                indicator.GetComponent<Canvas>().sortingOrder = 100;
                indicator.GetComponent<RectTransform>().sizeDelta = new Vector2(65f, 65f);
                var imageObject = new GameObject("Microphone Icon", typeof(RectTransform), typeof(RawImage));
                imageObject.transform.SetParent(indicator.transform, false);
                icon = imageObject.GetComponent<RawImage>();
                icon.rectTransform.sizeDelta = new Vector2(65f, 65f);
                icon.raycastTarget = false;
                icon.texture = iiMenu.Libraries.Core.Assets.LoadTextureFromResource($"{PluginInfo.ClientResourcePath}.microphone-toggle.png");
            }
            // Match Notifications' world-space anchor and player scaling. Its text
            // sits at (-1, -1, -0.5) in a canvas rotated 90 degrees around Y;
            // mirroring the last coordinate puts this icon on the right instead.
            float hudScale = iiMenu.Frontend.Settings.scaleWithPlayer ? References.Player.scale : 1f;
            Quaternion notificationRotation = camera.transform.rotation * Quaternion.Euler(0f, 90f, 0f);
            indicator.transform.position = camera.transform.TransformPoint(0f, 0f, 1.6f)
                + notificationRotation * (new Vector3(-1f, -1f, 0.5f) * hudScale);
            indicator.transform.rotation = camera.transform.rotation;
            indicator.transform.localScale = Vector3.one * (0.00333333333f * hudScale);
            indicator.GetComponent<Canvas>().worldCamera = camera;
            icon.uvRect = new Rect(mute.enabled ? 0.5f : 0f, 0f, 0.5f, 1f);
        }

        public static void Disable()
        {
            Object.Destroy(indicator);
            indicator = null;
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
