/*
 * ii's Stupid Menu  Modules/Classes/Access/SoundRadar.cs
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
using HarmonyLib;
using iiMenu.Core;
using iiMenu.Extensions;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;
using static iiMenu.Libraries.Core.Assets;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Access
{
    /// <summary>Shows where taps, voices and tags come from on a ring around your view. Only sounds that reach you with the game's own volume over distance.</summary>
    public static class SoundRadar
    {
        private const int Most = 12, Tap = 0, Voice = 1, Tag = 2;
        private const float Radius = 236f, Away = 0.7f, Quietest = 0.004f;

        public static int Size = 10;

        private sealed class Mark
        {
            public VRRig rig;
            public int kind;
            public Vector3 place;
            public float loud, until;
            public GameObject holder;
            public RectTransform turn, icon;
            public RawImage arc, picture;
        }

        private static readonly Color32[] colors = { new Color32(240, 228, 66, 255), new Color32(86, 180, 233, 255), new Color32(230, 90, 20, 255) };
        private static readonly float[] lasts = { 0.5f, 0.35f, 1.6f };
        // What counts as loud for each kind, since a tap is played much quieter than a voice
        private static readonly float[] full = { 0.08f, 0.35f, 0.2f };
        private static readonly string[] icons = { "radar-tap", "radar-voice", "radar-tag" };

        private static readonly Mark[] marks = new Mark[Most];
        private static readonly Dictionary<AudioSource, AnimationCurve> curves = new Dictionary<AudioSource, AnimationCurve>();
        private static GameObject root;
        private static Material material;
        private static Canvas canvas;

        public static bool On { get; private set; }

        public static void Enable() => On = true;

        public static void Disable()
        {
            On = false;
            curves.Clear();
            Clear();
        }

        private static void Clear()
        {
            if (root != null)
                Object.Destroy(root);
            if (material != null)
                Object.Destroy(material);
            root = null;
            material = null;
            System.Array.Clear(marks, 0, Most);
        }

        /// <summary>How loud a sound of this source is for you, the way Unity makes it quieter over distance.</summary>
        public static float Heard(AudioSource source, Vector3 place, float volume)
        {
            if (source == null || source.mute || !source.isActiveAndEnabled || References.MainCamera == null)
                return 0f;
            float away = Vector3.Distance(place, References.MainCamera.transform.position), least = Mathf.Max(source.minDistance, 0.01f), most = Mathf.Max(source.maxDistance, least), left;
            if (source.rolloffMode == AudioRolloffMode.Linear)
                left = most <= least ? away <= least ? 1f : 0f : 1f - Mathf.Clamp01((away - least) / (most - least));
            else if (source.rolloffMode == AudioRolloffMode.Custom)
            {
                if (!curves.TryGetValue(source, out AnimationCurve curve))
                {
                    if (curves.Count > 128)
                        curves.Clear();
                    curves[source] = curve = source.GetCustomCurve(AudioSourceCurveType.CustomRolloff);
                }
                left = Mathf.Clamp01(curve.Evaluate(Mathf.Clamp01(away / most)));
            }
            else
                left = least / Mathf.Clamp(away, least, most);
            return Mathf.Clamp01(volume) * Mathf.Lerp(1f, left, source.spatialBlend);
        }

        internal static void OnTap(VRRig rig, AudioSource source, Vector3 place, float volume) => Add(rig, Tap, place, Heard(source, place, volume));

        internal static void OnTag(VRRig rig, float volume)
        {
            if (rig.tagSound != null)
                Add(rig, Tag, rig.transform.position, Heard(rig.tagSound, rig.tagSound.transform.position, volume));
        }

        private static void Add(VRRig rig, int kind, Vector3 place, float heard)
        {
            if (!On || root == null || rig == null || rig.isLocal || heard < Quietest)
                return;
            float loud = Mathf.Sqrt(Mathf.Clamp01(heard / full[kind]));
            Mark used = null;
            foreach (Mark mark in marks)
            {
                if (mark.rig == rig && mark.kind == kind)
                {
                    used = mark;
                    break;
                }
                if (used == null || mark.until < used.until)
                    used = mark;
            }
            if (used.rig != rig || used.kind != kind)
            {
                (used.rig, used.kind, used.loud) = (rig, kind, 0f);
                used.arc.color = used.picture.color = colors[kind];
                used.picture.texture = LoadServerTexture($"Images/Mods/Visuals/{icons[kind]}.png");
            }
            used.place = place;
            used.loud = Time.time > used.until ? loud : Mathf.Max(loud, used.loud * 0.8f);
            used.until = Time.time + lasts[kind];
        }

        public static void Update()
        {
            Camera camera = References.MainCamera;
            if (camera == null)
                return;
            bool vr = XRSettings.isDeviceActive;
            if (root == null || vr != (canvas.renderMode == RenderMode.WorldSpace))
            {
                Clear();
                Build(vr);
            }

            Transform eye = camera.transform;
            if (!vr)
                canvas.scaleFactor = Screen.height / 560f * Size / 10f;
            else
            {
                if (root.transform.parent != eye)
                    root.transform.SetParent(eye, false);
                root.transform.localPosition = new Vector3(0f, 0f, Away / eye.lossyScale.x * References.Player.scale);
                root.transform.localRotation = Quaternion.identity;
                // At the normal size the ring is 24 degrees from the middle of the view
                root.transform.localScale = Vector3.one * (Away * 0.445f / Radius * Size / 10f / eye.lossyScale.x * References.Player.scale);
            }

            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (rig == null || rig.isLocal)
                    continue;
                float level = rig.GetRecorderLoudness();
                if (level < 0.02f)
                    continue;
                AudioSource voice = rig.voiceAudio;
                if (voice != null)
                    Add(rig, Voice, voice.transform.position, Heard(voice, voice.transform.position, voice.volume) * Mathf.Clamp01(level));
            }

            Vector3 ahead = Flat(eye.forward, eye.up);
            foreach (Mark mark in marks)
            {
                float left = mark.rig == null ? 0f : mark.until - Time.time;
                bool shown = left > 0f;
                if (mark.holder.activeSelf != shown)
                    mark.holder.SetActive(shown);
                if (!shown)
                    continue;
                Vector3 way = mark.place - eye.position;
                way.y = 0f;
                float angle = way.sqrMagnitude < 0.0025f ? 0f : Vector3.SignedAngle(ahead, way, Vector3.up);
                mark.turn.localRotation = Quaternion.Euler(0f, 0f, -angle);
                mark.icon.localRotation = Quaternion.Euler(0f, 0f, angle);
                float strength = Mathf.Lerp(0.25f, 1f, mark.loud) * Mathf.Clamp01(left / 0.3f);
                mark.arc.canvasRenderer.SetAlpha(strength);
                mark.picture.canvasRenderer.SetAlpha(strength);
            }
        }

        // Looking straight up or down the top of the head still says where the front is
        private static Vector3 Flat(Vector3 forward, Vector3 up)
        {
            Vector3 flat = new Vector3(forward.x, 0f, forward.z);
            return flat.sqrMagnitude > 0.02f ? flat : new Vector3(up.x, 0f, up.z) * -Mathf.Sign(forward.y);
        }

        private static void Build(bool vr)
        {
            root = new GameObject("iiMenu_SoundRadar");
            canvas = root.AddComponent<Canvas>();
            canvas.renderMode = vr ? RenderMode.WorldSpace : RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 4;
            LightingOverlay.Track(root);
            material = new Material(GameObj.FindShader("UI/Default"));
            material.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
            Texture2D arc = LoadServerTexture("Images/Mods/Visuals/radar-arc.png");
            for (int i = 0; i < Most; i++)
            {
                Mark mark = marks[i] = new Mark { holder = new GameObject("Mark", typeof(RectTransform)) };
                mark.turn = (RectTransform)mark.holder.transform;
                mark.turn.SetParent(root.transform, false);
                mark.arc = Picture(mark.turn, 0f, 512f, arc);
                mark.picture = Picture(mark.turn, Radius - 34f, 34f, null);
                mark.icon = mark.picture.rectTransform;
                mark.holder.SetActive(false);
            }
        }

        private static RawImage Picture(Transform parent, float y, float size, Texture texture)
        {
            RawImage made = new GameObject("Picture").AddComponent<RawImage>();
            made.transform.SetParent(parent, false);
            made.rectTransform.sizeDelta = new Vector2(size, size);
            made.rectTransform.anchoredPosition = new Vector2(0f, y);
            made.raycastTarget = false;
            made.material = material;
            made.texture = texture;
            return made;
        }
    }

    [HarmonyPatch(typeof(VRRig), nameof(VRRig.SetHandEffectData))]
    public class SoundRadarTap
    {
        private static void Postfix(VRRig __instance, HandEffectContext effectContext)
        {
            if (SoundRadar.On)
                SoundRadar.OnTap(__instance, effectContext.handSoundSource, effectContext.position, effectContext.soundVolume);
        }
    }

    [HarmonyPatch(typeof(VRRig), nameof(VRRig.PlayHandTapLocal))]
    public class SoundRadarOldTap
    {
        private static void Postfix(VRRig __instance, bool isLeftHand, float tapVolume)
        {
            if (!SoundRadar.On)
                return;
            AudioSource source = isLeftHand ? __instance.leftHandPlayer : __instance.rightHandPlayer;
            if (source != null)
                SoundRadar.OnTap(__instance, source, source.transform.position, tapVolume);
        }
    }

    [HarmonyPatch(typeof(VRRig), nameof(VRRig.PlayTagSoundLocal))]
    public class SoundRadarTag
    {
        private static void Postfix(VRRig __instance, float soundVolume)
        {
            if (SoundRadar.On)
                SoundRadar.OnTag(__instance, Mathf.Min(0.25f, soundVolume));
        }
    }
}
