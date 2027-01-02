/*
 * ii's Stupid Menu  Modules/Classes/Scenery/HeartRate.cs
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

using iiMenu.Modules.Classes.Movement;
using iiMenu.Modules.Classes.Toys;
using iiMenu.Extensions;
using iiMenu.Libraries.Interface;
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using References = iiMenu.Core.References;
using TextMeshPro = TMPro.TextMeshPro;
using Logs = iiMenu.Core.Logs;

namespace iiMenu.Modules.Classes.Scenery
{
    /// <summary>Your real pulse on your wrist or over your head, from any program that sends it to VRChat.</summary>
    public sealed class HeartRate : MonoBehaviour
    {
        private const string User = "Heart Rate";
        public static readonly string[] PlaceNames = { "Wrist", "Over Head", "Both" }, PortNames = { "9000", "9001", "9010", "9020" }, ShareNames = { "Nobody", "Friends", "Everyone" };
        public static int place, port, share;
        public static bool worldBeat, suitBeat, hideOthers;

        private static HeartRate instance;
        private static HeartOsc ear;
        private static int openPort = -1;
        private static float beatAt, suitAt = -1f;

        private sealed class Sign
        {
            public Transform root, heart;
            public TextMeshPro text;
            public int shown;
            public float phase;
        }

        private readonly Dictionary<VRRig, Sign> others = new Dictionary<VRRig, Sign>();
        private readonly List<VRRig> gone = new List<VRRig>();
        private Sign wrist, head;
        private MeshRenderer edge;
        private MaterialPropertyBlock block;
        private float since;

        /// <summary>Beats a minute, or 0 while none comes in.</summary>
        public static int Pulse => ear?.Pulse ?? 0;
        /// <summary>What others may see right now.</summary>
        public static int Shared => instance != null && share > 0 ? Pulse : 0;

        public static void Enable()
        {
            ToyWorld.Use(User);
            instance = new GameObject("Heart Rate").AddComponent<HeartRate>();
            instance.transform.SetParent(ToyWorld.Root, false);
        }

        public static void Disable()
        {
            Close();
            if (instance != null)
                Destroy(instance.gameObject);
            instance = null;
            ToyWorld.Drop(User);
        }

        private static void Close()
        {
            ear?.Dispose();
            ear = null;
            openPort = -1;
        }

        private static void Open()
        {
            if (openPort == port)
                return;
            Close();
            openPort = port;
            try
            {
                ear = new HeartOsc(int.Parse(PortNames[port]));
            }
            catch (Exception exception)
            {
                Logs.Debug(exception);
                Notifications.SendFormat("red", "HEART RATE", $"Another program uses port {PortNames[port]}. Close it, or pick another port here and in your heart rate program.");
            }
        }

        private void Start()
        {
            block = new MaterialPropertyBlock();
            wrist = Make("Wrist", 0.32f);
            head = Make("Head", 1f);
            since = Time.unscaledTime;
            ToyKit.Warm("heartbeat");
        }

        private Sign Make(string title, float size)
        {
            Transform root = new GameObject(title).transform;
            root.SetParent(transform, false);
            root.localScale = Vector3.one * size;
            Color32 red = ToyKit.Rgb(214, 46, 60);
            ToyMesh shape = new ToyMesh();
            Vector2[] outline = new Vector2[20];
            for (int i = 0; i < outline.Length; i++)
            {
                float t = i * Mathf.PI * 2f / outline.Length, s = Mathf.Sin(t);
                outline[i] = new Vector2(16f * s * s * s, 13f * Mathf.Cos(t) - 5f * Mathf.Cos(2f * t) - 2f * Mathf.Cos(3f * t) - Mathf.Cos(4f * t)) * 0.0028f;
            }
            GameObject heart = shape.Plate(outline, 0.02f, red).Make("Heart", root);
            heart.transform.localPosition = new Vector3(-0.075f, 0f, 0f);
            heart.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);

            TextMeshPro text = new GameObject("Number").AddComponent<TextMeshPro>();
            text.transform.SetParent(root, false);
            text.rectTransform.sizeDelta = new Vector2(0.4f, 0.2f);
            text.rectTransform.pivot = new Vector2(0f, 0.5f);
            text.transform.localPosition = new Vector3(-0.015f, 0f, 0f);
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.fontSize = 1.1f;
            text.color = Color.white;
            ToyKit.Flush();
            return new Sign { root = root, heart = heart.transform, text = text };
        }

        private static void Show(Sign sign, bool on, Vector3 position, float scale, float size, int pulse)
        {
            if (sign.root.gameObject.activeSelf != on)
                sign.root.gameObject.SetActive(on);
            if (!on)
                return;
            sign.root.position = position;
            sign.root.rotation = Quaternion.LookRotation(position - ToyPlayer.Camera.position);
            sign.root.localScale = Vector3.one * (scale * size);
            sign.phase = Mathf.Repeat(sign.phase + Time.deltaTime * pulse / 60f, 1f);
            sign.heart.localScale = Vector3.one * (1f + 0.28f * Thump(sign.phase));
            if (sign.shown == pulse)
                return;
            sign.shown = pulse;
            ToyPlayer.StyleText(sign.text, pulse > 0 ? pulse.ToString() : "--", false);
        }

        // Two bumps close together, like a heart
        private static float Thump(float phase) => Mathf.Exp(-60f * Mathf.Pow(phase - 0.08f, 2f) * 4f) + 0.55f * Mathf.Exp(-60f * Mathf.Pow(phase - 0.3f, 2f) * 4f);

        private void LateUpdate()
        {
            Open();
            if (!ToyPlayer.Ready || wrist == null)
                return;
            int pulse = Pulse;
            if (pulse > 0)
                since = float.PositiveInfinity;
            else if (Time.unscaledTime > since + 20f)
            {
                since = float.PositiveInfinity;
                Notifications.SendFormat("yellow", "HEART RATE", $"No pulse yet. Turn on VRChat OSC in your heart rate program and let it send to port {PortNames[port]}.");
            }

            float scale = ToyPlayer.Scale;
            Transform hand = References.LocalRig.leftHandTransform;
            Vector3 toEye = (ToyPlayer.Camera.position - hand.position).normalized;
            Show(wrist, place != 1, hand.position + toEye * 0.09f * scale, scale, 0.32f, pulse);
            Show(head, place != 0, Headpats.Top(References.LocalRig) + Vector3.up * 0.22f * scale, scale, 1f, pulse);
            ShowOthers();

            if (pulse > 0 && Time.time >= beatAt)
            {
                beatAt = Mathf.Max(beatAt, Time.time - 1f) + 60f / pulse;
                suitAt = Time.time;
                if (worldBeat)
                    ToyWorld.Play("heartbeat", ToyPlayer.Head, 0.35f, 1f, null);
            }
            Beat(worldBeat && pulse > 0 ? Thump(1f - Mathf.Clamp01((beatAt - Time.time) * pulse / 60f)) : 0f);
        }

        private void Beat(float power)
        {
            bool on = power > 0.02f;
            if (edge == null)
            {
                if (!on)
                    return;
                Material glass = ToyKit.Blended(Edge(), false);
                OwnedAssets.Track(gameObject, glass);
                OwnedAssets.Track(gameObject, glass.mainTexture);
                edge = ToyKit.Quad("Edge", transform, glass);
            }
            edge.enabled = on;
            if (!on)
                return;
            Transform camera = ToyPlayer.Camera;
            edge.transform.SetPositionAndRotation(camera.position + camera.forward * 0.3f * ToyPlayer.Scale, camera.rotation);
            Camera eye = camera.GetComponent<Camera>();
            float high = 0.3f * ToyPlayer.Scale * Mathf.Tan(eye.fieldOfView * 0.5f * Mathf.Deg2Rad) * 3.4f;
            edge.transform.localScale = new Vector3(high * Mathf.Max(eye.aspect, 1f), high, 1f);
            block.SetColor("_BaseColor", new Color(0.55f, 0.02f, 0.05f, 0.4f * power));
            edge.SetPropertyBlock(block);
        }

        private static Texture2D Edge()
        {
            Texture2D made = new Texture2D(64, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            Color32[] pixels = new Color32[64 * 64];
            for (int i = 0; i < pixels.Length; i++)
            {
                float x = (i % 64 - 31.5f) / 31.5f, y = (i / 64 - 31.5f) / 31.5f;
                pixels[i] = new Color32(255, 255, 255, (byte)(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 1f, Mathf.Sqrt(x * x + y * y))) * 255f));
            }
            made.SetPixels32(pixels);
            made.Apply(false, true);
            return made;
        }

        private void ShowOthers()
        {
            foreach (VRRig rig in Players.ActiveRigs)
            {
                int pulse = hideOthers ? 0 : SceneryNet.PulseOf(rig);
                if (pulse == 0 || others.ContainsKey(rig))
                    continue;
                others[rig] = Make("Other", 1f);
            }
            if (others.Count == 0)
                return;
            gone.Clear();
            foreach (KeyValuePair<VRRig, Sign> pair in others)
            {
                int pulse = hideOthers ? 0 : SceneryNet.PulseOf(pair.Key);
                if (pulse == 0 || pair.Key == null || !pair.Key.gameObject.activeInHierarchy)
                {
                    gone.Add(pair.Key);
                    continue;
                }
                Show(pair.Value, true, Headpats.Top(pair.Key) + Vector3.up * 0.22f * pair.Key.scaleFactor, pair.Key.scaleFactor, 1f, pulse);
            }
            foreach (VRRig rig in gone)
            {
                Destroy(others[rig].root.gameObject);
                others.Remove(rig);
            }
        }

        /// <summary>True once for every beat while the haptic suit should feel it.</summary>
        public static bool SuitBeat()
        {
            if (!suitBeat || suitAt < 0f || Time.time > suitAt + 0.3f)
                return false;
            suitAt = -1f;
            return true;
        }
    }
}
