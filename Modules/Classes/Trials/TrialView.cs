/*
 * ii's Stupid Menu  Modules/Classes/Trials/TrialView.cs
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

using iiMenu.Modules.Classes.Body;
using iiMenu.Modules.Classes.Lighting;
using iiMenu.Core;
using iiMenu.Extensions;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using static iiMenu.Frontend.Resources.Fonts;
using static iiMenu.Frontend.Settings;
using Object = UnityEngine.Object;
using TextMeshPro = TMPro.TextMeshPro;

namespace iiMenu.Modules.Classes.Trials
{
    /// <summary>A checkpoint in the world: a see-through box with bright edges that shows through walls.</summary>
    public sealed class TrialBox
    {
        private static readonly Vector3[] edges =
        {
            new Vector3(-1, -1, -1), new Vector3(1, -1, -1), new Vector3(1, -1, 1), new Vector3(-1, -1, 1), new Vector3(-1, -1, -1),
            new Vector3(-1, 1, -1), new Vector3(1, 1, -1), new Vector3(1, -1, -1), new Vector3(1, 1, -1), new Vector3(1, 1, 1),
            new Vector3(1, -1, 1), new Vector3(1, 1, 1), new Vector3(-1, 1, 1), new Vector3(-1, -1, 1), new Vector3(-1, 1, 1), new Vector3(-1, 1, -1)
        };

        private readonly GameObject holder;
        private readonly Material fill, edge;
        private readonly LineRenderer line;
        private readonly TextMeshPro label;
        private TrialPoint shown;
        private Vector3 shownPosition, shownSize;
        private float shownTurn;

        public TrialBox(Transform parent)
        {
            holder = new GameObject("Checkpoint") { layer = LightingPass.OverlayLayer };
            holder.transform.SetParent(parent, false);
            fill = new Material(GameObj.FindShader("GUI/Text Shader"));
            edge = new Material(fill);
            OwnedAssets.Track(holder, fill);
            OwnedAssets.Track(holder, edge);

            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(box.GetComponent<Collider>());
            box.layer = holder.layer;
            box.transform.SetParent(holder.transform, false);
            box.GetComponent<Renderer>().sharedMaterial = fill;

            line = holder.AddComponent<LineRenderer>();
            line.sharedMaterial = edge;
            line.useWorldSpace = false;
            line.positionCount = edges.Length;

            label = TrialView.Text("Label", parent, 2f);
        }

        public void Remove()
        {
            if (holder != null)
                Object.Destroy(holder);
            if (label != null)
                Object.Destroy(label.gameObject);
        }

        public void Hide()
        {
            if (holder != null && holder.activeSelf)
                holder.SetActive(false);
            if (label != null && label.gameObject.activeSelf)
                label.gameObject.SetActive(false);
        }

        public void Show(TrialPoint point, Color32 color, float strength, string text = null)
        {
            if (holder == null)
                return;
            if (!holder.activeSelf)
                holder.SetActive(true);

            Vector3 position = point.Position, size = point.Size;
            if (point != shown || position != shownPosition || size != shownSize || point.turn != shownTurn)
            {
                shown = point;
                shownPosition = position;
                shownSize = size;
                shownTurn = point.turn;
                holder.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, point.turn, 0f));
                holder.transform.GetChild(0).localScale = size;
                line.startWidth = line.endWidth = Mathf.Clamp(Mathf.Min(size.x, size.y, size.z) * 0.04f, 0.01f, 0.05f);
                for (int i = 0; i < edges.Length; i++)
                    line.SetPosition(i, Vector3.Scale(edges[i], size * 0.5f));
            }
            Color tint = color;
            tint.a = 0.16f * strength;
            fill.color = tint;
            tint.a = 0.9f * strength;
            edge.color = tint;

            if (text == null)
            {
                if (label.gameObject.activeSelf)
                    label.gameObject.SetActive(false);
                return;
            }
            if (!label.gameObject.activeSelf)
                label.gameObject.SetActive(true);
            label.SafeSetText(text);
            Vector3 eyes = References.MainCamera.transform.position, top = position + Vector3.up * (size.y * 0.5f + 0.1f), away = top - eyes;
            label.transform.localScale = Vector3.one * Mathf.Clamp(away.magnitude * 0.12f, 0.35f, 3f);
            away.y = 0f;
            label.transform.SetPositionAndRotation(top, away.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(away) : Quaternion.identity);
        }
    }

    /// <summary>The text in front of your eyes, the boxes, the line to the next one, the ghost and the sounds.</summary>
    public static class TrialView
    {
        public static readonly Color32 Green = new Color32(80, 230, 120, 255), White = new Color32(240, 245, 250, 255), Blue = new Color32(70, 170, 255, 255), Yellow = new Color32(255, 205, 60, 255), Red = new Color32(255, 95, 85, 255);

        public static bool sounds = true;
        public static int hudHeight = 1;

        private static GameObject root;
        private static readonly List<TrialBox> boxes = new List<TrialBox>();
        private static int used;
        private static LineRenderer line;
        private static TextMeshPro hud;
        private static LagGhost.Ghost ghost;
        private static TextMeshPro ghostName;
        private static AudioSource speaker;
        private static readonly Dictionary<int, AudioClip> tones = new Dictionary<int, AudioClip>();

        public static TextMeshPro Text(string name, Transform parent, float size)
        {
            TextMeshPro text = new GameObject(name) { layer = LightingPass.OverlayLayer }.AddComponent<TextMeshPro>();
            text.transform.SetParent(parent, false);
            text.SafeSetFont(activeFont);
            text.SafeSetFontStyle(activeFontStyle);
            text.fontSize = size;
            text.alignment = TextAlignmentOptions.Bottom;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.rectTransform.sizeDelta = new Vector2(4f, 0.5f);
            text.rectTransform.pivot = new Vector2(0.5f, 0f);
            text.color = White;
            return text;
        }

        /// <summary>Call before the boxes of a frame, and End after them.</summary>
        public static void Begin()
        {
            used = 0;
            if (root == null)
            {
                Forget();
                root = new GameObject("iiMenu_Trials");
                Object.DontDestroyOnLoad(root);
                GameObject way = new GameObject("Way") { layer = LightingPass.OverlayLayer };
                way.transform.SetParent(root.transform, false);
                Material paint = new Material(GameObj.FindShader("GUI/Text Shader"));
                OwnedAssets.Track(way, paint);
                line = way.AddComponent<LineRenderer>();
                line.sharedMaterial = paint;
                line.startWidth = 0.03f;
                line.endWidth = 0.01f;
                line.positionCount = 2;
                line.enabled = false;
                speaker = root.AddComponent<AudioSource>();
                speaker.spatialBlend = 0f;
            }
            line.enabled = false;
        }

        public static void Box(TrialPoint point, Color32 color, float strength, string text = null)
        {
            if (used == boxes.Count)
                boxes.Add(new TrialBox(root.transform));
            boxes[used++].Show(point, color, strength, text);
        }

        public static void Line(Vector3 from, Vector3 to, Color32 color)
        {
            line.enabled = true;
            color.a = 110;
            line.sharedMaterial.color = color;
            line.SetPosition(0, from);
            line.SetPosition(1, to);
        }

        public static void End()
        {
            for (int i = used; i < boxes.Count; i++)
                boxes[i].Hide();
        }

        public static void Hud(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                if (hud != null)
                    hud.gameObject.SetActive(false);
                return;
            }
            Camera camera = References.MainCamera;
            if (hud == null)
            {
                hud = Text("iiMenu_TrialHud", camera.transform, 0.9f);
                Material over = hud.fontMaterial;
                over.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
                OwnedAssets.Track(hud.gameObject, over);
            }
            if (hud.transform.parent != camera.transform)
                hud.transform.SetParent(camera.transform, false);
            hud.transform.localPosition = new Vector3(0f, hudHeight == 0 ? -0.5f : hudHeight == 1 ? -0.38f : 0.24f, 1f);
            hud.gameObject.SetActive(true);
            hud.SafeSetText(text);
        }

        public static void Ghost(TrialGhost run, double at)
        {
            VRRig rig = References.LocalRig;
            if (run == null || rig == null || rig.mainSkin == null)
            {
                if (ghost != null && ghost.Holder != null)
                    ghost.Holder.SetActive(false);
                return;
            }
            if (ghost == null || ghost.Holder == null)
            {
                RemoveGhost();
                ghost = LagGhost.Create(rig, false);
                ghost.Holder.name = "iiMenu_TrialGhost";
                ghost.Material.color = new Color32(120, 215, 255, 80);
                ghost.Skin.gameObject.layer = LightingPass.OverlayLayer;
                ghostName = Text("Name", ghost.Holder.transform, 1f);
            }
            ghost.Holder.SetActive(true);
            TrialFrame frame = run.At(at);
            LagGhost.Place(ghost, rig, new HumanBody.Rig
            {
                position = frame.position,
                rotation = frame.turn,
                head = frame.head,
                left = new HumanBody.Arm { position = frame.left, rotation = frame.leftTurn },
                right = new HumanBody.Arm { position = frame.right, rotation = frame.rightTurn }
            });
            if (Vector3.Distance(ghost.Head.position, References.HeadCollider.transform.position) < 0.5f)
            {
                ghost.Holder.SetActive(false);
                return;
            }
            ghostName.SafeSetText(run.name);
            Vector3 top = ghost.Head.position + Vector3.up * 0.35f, away = top - References.MainCamera.transform.position;
            away.y = 0f;
            ghostName.transform.SetPositionAndRotation(top, away.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(away) : Quaternion.identity);
        }

        /// <summary>How you stand right now, for the recording.</summary>
        public static TrialFrame Pose()
        {
            VRRig rig = References.LocalRig;
            Transform root = rig.transform;
            Quaternion toRig = Quaternion.Inverse(root.rotation);
            Transform left = rig.leftHand.rigTarget, right = rig.rightHand.rigTarget;
            return new TrialFrame
            {
                position = root.position,
                turn = root.rotation,
                head = toRig * rig.head.rigTarget.rotation,
                left = toRig * (left.position - root.position),
                leftTurn = toRig * left.rotation,
                right = toRig * (right.position - root.position),
                rightTurn = toRig * right.rotation
            };
        }

        /// <summary>Notes one after the other, in half steps above A.</summary>
        public static void Sound(params int[] notes)
        {
            if (!sounds || speaker == null)
                return;
            int key = 17;
            foreach (int note in notes)
                key = key * 31 + note;
            if (!tones.TryGetValue(key, out AudioClip clip) || clip == null)
            {
                const int Rate = 24000, Each = Rate / 11, Tail = Rate / 4;
                float[] samples = new float[Each * notes.Length + Tail];
                for (int i = 0; i < notes.Length; i++)
                {
                    float step = 440f * Mathf.Pow(2f, notes[i] / 12f) * 2f * Mathf.PI / Rate;
                    for (int s = 0; s < Each + Tail; s++)
                    {
                        float loud = Mathf.Min(1f, s / 60f) * Mathf.Exp(-s / (Rate * 0.07f));
                        samples[i * Each + s] += (Mathf.Sin(s * step) + 0.3f * Mathf.Sin(s * step * 2f)) * loud * 0.35f;
                    }
                }
                clip = AudioClip.Create("TrialTone", samples.Length, 1, Rate, false);
                clip.SetData(samples, 0);
                tones[key] = clip;
            }
            speaker.PlayOneShot(clip, 0.5f);
        }

        private static void RemoveGhost()
        {
            if (ghost == null)
                return;
            if (ghost.Holder != null)
                Object.Destroy(ghost.Holder);
            Object.Destroy(ghost.Material);
            ghost = null;
        }

        private static void Forget()
        {
            foreach (TrialBox box in boxes)
                box.Remove();
            boxes.Clear();
        }

        public static void Remove()
        {
            Forget();
            RemoveGhost();
            if (hud != null)
                Object.Destroy(hud.gameObject);
            if (root != null)
                Object.Destroy(root);
            foreach (AudioClip clip in tones.Values)
                Object.Destroy(clip);
            tones.Clear();
            hud = null;
            root = null;
        }
    }
}
