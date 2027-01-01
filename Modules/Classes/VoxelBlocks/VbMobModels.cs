/*
 * ii's Stupid Menu  Modules/Classes/VoxelBlocks/VbMobModels.cs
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

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes
{
    /// <summary>One creature you can see: one mesh on a few bones that are moved by sines.</summary>
    public sealed class VbMobModel
    {
        internal readonly VbMobKind kind;
        internal readonly Transform root;
        internal readonly Transform[] bones;
        internal readonly Vector3[] rest;
        internal readonly SkinnedMeshRenderer skin;
        private float stride, pitch, bank, lastFacing, blend;
        private bool flashing;

        internal VbMobModel(VbMobKind kind, Transform root, Transform[] bones, Vector3[] rest, SkinnedMeshRenderer skin)
        {
            this.kind = kind;
            this.root = root;
            this.bones = bones;
            this.rest = rest;
            this.skin = skin;
        }

        internal void Reset()
        {
            stride = pitch = bank = blend = 0f;
            if (flashing)
                skin.SetPropertyBlock(null);
            flashing = false;
            root.localScale = Vector3.one;
            for (int i = 0; i < bones.Length; i++)
            {
                bones[i].localPosition = rest[i];
                bones[i].localRotation = Quaternion.identity;
                bones[i].localScale = Vector3.one;
            }
        }

        private void Turn(int bone, float x, float y = 0f, float z = 0f) => bones[bone].localRotation = Quaternion.Euler(x, y, z);
        private void Shift(int bone, float x, float y, float z = 0f) => bones[bone].localPosition = rest[bone] + new Vector3(x, y, z);
        private static float Ease(float t) => Mathf.Clamp01(t) * Mathf.Clamp01(t) * (3f - 2f * Mathf.Clamp01(t));

        internal void Draw(Vector3 at, float facing, Vector3 way, float speed, VbMobPose pose, float poseTime, float health, bool flash, float delta, float clock)
        {
            bool flies = kind == VbMobKind.Wisp || kind == VbMobKind.GaleRay;
            float soft = 1f - Mathf.Exp(-7f * delta), wantPitch = 0f, wantBank = 0f;
            if (flies && pose != VbMobPose.Tired && pose != VbMobPose.Dying)
            {
                wantPitch = Mathf.Clamp(-Mathf.Atan2(way.y, Mathf.Max(speed, 1f)) * Mathf.Rad2Deg, -50f, 50f);
                wantBank = delta > 0f ? Mathf.Clamp(-Mathf.DeltaAngle(lastFacing, facing) / delta * 0.35f, -40f, 40f) : 0f;
            }
            else if (kind == VbMobKind.Skitter && pose == VbMobPose.Climb)
                wantPitch = -88f;
            lastFacing = facing;
            pitch = Mathf.Lerp(pitch, wantPitch, soft);
            bank = Mathf.Lerp(bank, wantBank, soft * 0.5f);
            root.SetPositionAndRotation(at, Quaternion.Euler(pitch, facing, bank));
            if (flash != flashing)
            {
                flashing = flash;
                skin.SetPropertyBlock(flash ? VbMobModels.Flash : null);
            }
            if (!skin.isVisible && pose != VbMobPose.Dying)
                return;

            stride += Mathf.Max(speed, kind == VbMobKind.Skitter && pose == VbMobPose.Climb ? 2f : 0f) * delta;
            float pace = Mathf.Clamp01(speed / 0.6f), breathe = Mathf.Sin(clock * 1.8f);
            switch (kind)
            {
                case VbMobKind.Mossback:
                {
                    blend = Mathf.MoveTowards(blend, pose == VbMobPose.Hide ? 1f : 0f, delta * 5f);
                    float s = Mathf.Sin(stride * 7f) * pace;
                    Shift(0, 0f, breathe * 0.006f - blend * 0.14f);
                    Turn(0, 0f, 0f, s * 3f);
                    Shift(1, 0f, -blend * 0.02f, -blend * 0.3f);
                    Turn(1, breathe * 3f + blend * 10f, Mathf.Sin(clock * 0.5f) * 14f * (1f - blend));
                    for (int i = 0; i < 4; i++)
                    {
                        float leg = Mathf.Sin(stride * 7f + (i == 0 || i == 3 ? 0f : Mathf.PI));
                        Turn(2 + i, leg * 26f * pace);
                        Shift(2 + i, rest[2 + i].x * -0.3f * blend, blend * 0.14f + Mathf.Max(0f, Mathf.Cos(stride * 7f + (i == 0 || i == 3 ? 0f : Mathf.PI))) * 0.04f * pace);
                    }
                    break;
                }
                case VbMobKind.Tuftling:
                {
                    float hop = pace * Mathf.Abs(Mathf.Sin(stride * 3.4f));
                    Shift(0, 0f, hop * 0.2f);
                    float squash = (1f - hop) * 0.1f * pace + breathe * 0.015f;
                    bones[0].localScale = new Vector3(1f + squash, 1f - squash, 1f + squash);
                    Turn(1, -hop * 40f + breathe * 4f, 0f, Mathf.Sin(clock * 2.3f) * 5f);
                    Turn(2, -hop * 40f + breathe * 4f, 0f, -Mathf.Sin(clock * 2.1f) * 5f);
                    Turn(3, hop * 50f);
                    Turn(4, hop * 50f);
                    break;
                }
                case VbMobKind.Snout:
                {
                    bool dig = pose == VbMobPose.Dig;
                    blend = Mathf.MoveTowards(blend, dig ? 1f : 0f, delta * 4f);
                    Turn(0, blend * 14f, Mathf.Sin(stride * 9f) * 4f * pace);
                    Turn(1, blend * 22f + breathe * 3f, Mathf.Sin(clock * 0.8f) * 16f * (1f - blend));
                    Turn(2, Mathf.Sin(clock * 9f) * 5f + blend * 10f, Mathf.Sin(clock * 5f) * 10f);
                    for (int i = 0; i < 4; i++)
                        Turn(3 + i, Mathf.Sin(stride * 11f + (i == 0 || i == 3 ? 0f : Mathf.PI)) * 32f * pace + (i < 2 ? blend * (Mathf.Sin(clock * 19f + i * Mathf.PI) * 40f - 25f) : 0f));
                    Turn(7, breathe * 5f, Mathf.Sin(clock * 3f) * 18f);
                    break;
                }
                case VbMobKind.Hollow:
                {
                    float s = Mathf.Sin(stride * 4.2f) * pace;
                    Shift(0, 0f, Mathf.Abs(Mathf.Cos(stride * 4.2f)) * 0.04f * pace);
                    Turn(0, 5f * pace, s * 7f, s * 4f);
                    Turn(1, breathe * 3f, Mathf.Sin(clock * 0.7f) * 9f, Mathf.Sin(clock * 1.1f) * 7f);
                    float lift = pose == VbMobPose.Windup ? Ease(poseTime / 0.35f) : 0f, slam = pose == VbMobPose.Strike ? 1f - Ease(poseTime / 0.35f) : 0f;
                    Turn(2, s * 26f - lift * 130f - slam * 55f, 0f, -5f - breathe * 2f);
                    Turn(3, -12f - lift * 30f);
                    Turn(4, -s * 26f - lift * 130f - slam * 55f, 0f, 5f + breathe * 2f);
                    Turn(5, -12f - lift * 30f);
                    Turn(6, -s * 30f);
                    Turn(7, s * 30f);
                    bones[8].localScale = Vector3.one * (1f + Mathf.Sin(clock * 3.3f) * 0.09f);
                    break;
                }
                case VbMobKind.Thornspitter:
                {
                    bool up = pose == VbMobPose.Calm;
                    blend = Mathf.MoveTowards(blend, up ? 1f : 0f, delta * 2.5f);
                    float gulp = pose == VbMobPose.Windup ? Ease(poseTime / 0.5f) : 0f, spit = pose == VbMobPose.Strike ? 1f - Ease(poseTime / 0.25f) : 0f;
                    Shift(0, 0f, blend * 0.16f + breathe * 0.008f);
                    Turn(0, Mathf.Sin(stride * 6f) * 5f * blend, 0f, Mathf.Cos(stride * 6f) * 7f * blend * pace);
                    bones[0].localScale = new Vector3(1f + gulp * 0.16f - spit * 0.08f, 1f + breathe * 0.01f, 1f + gulp * 0.16f - spit * 0.08f);
                    Turn(1, -gulp * 24f + spit * 16f + breathe * 2f);
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * Mathf.PI / 3f + Mathf.PI / 6f, leg = Mathf.Sin(stride * 8f + i * 2.1f) * pace * blend;
                        Shift(2 + i, 0f, Mathf.Max(0f, leg) * 0.07f - (1f - blend) * 0.13f);
                        bones[2 + i].localRotation = Quaternion.AngleAxis(blend * -12f + leg * 12f, new Vector3(Mathf.Cos(a), 0f, -Mathf.Sin(a)));
                    }
                    break;
                }
                case VbMobKind.Fumecap:
                {
                    float swell = pose == VbMobPose.Swell ? Mathf.Clamp01(poseTime / 1.4f) : pose == VbMobPose.Dying ? Mathf.Max(0f, 1f - poseTime * 4f) * blend : 0f;
                    if (pose != VbMobPose.Dying)
                        blend = swell;
                    float shake = swell * Mathf.Sin(clock * 46f) * 3f;
                    Turn(0, Mathf.Sin(stride * 5f) * 8f * pace, 0f, Mathf.Cos(stride * 5f) * 10f * pace + breathe * 2f + shake);
                    Turn(1, -Mathf.Sin(stride * 5f - 0.9f) * 10f * pace, 0f, -Mathf.Cos(stride * 5f - 0.9f) * 12f * pace);
                    bones[1].localScale = new Vector3(1f + swell * 0.55f, 1f + swell * 0.75f, 1f + swell * 0.55f);
                    bones[0].localScale = new Vector3(1f + swell * 0.2f, 1f - swell * 0.12f, 1f + swell * 0.2f);
                    Shift(2, 0f, Mathf.Max(0f, Mathf.Sin(stride * 5f)) * 0.07f * pace, Mathf.Cos(stride * 5f) * 0.08f * pace);
                    Shift(3, 0f, Mathf.Max(0f, -Mathf.Sin(stride * 5f)) * 0.07f * pace, -Mathf.Cos(stride * 5f) * 0.08f * pace);
                    break;
                }
                case VbMobKind.Skitter:
                {
                    float rear = pose == VbMobPose.Windup ? Ease(poseTime / 0.2f) : 0f, snap = pose == VbMobPose.Strike ? 1f - Ease(poseTime / 0.3f) : 0f, run = Mathf.Clamp01(speed + (pose == VbMobPose.Climb ? 1f : 0f));
                    Shift(0, 0f, Mathf.Sin(stride * 18f) * 0.012f * run, snap * 0.18f);
                    Turn(0, -rear * 24f + breathe);
                    for (int i = 0; i < 6; i++)
                    {
                        float phase = stride * 9f + (i % 2 == 0 ? 0f : Mathf.PI) + (i < 3 ? 0f : Mathf.PI), way1 = i < 3 ? -1f : 1f;
                        Turn(1 + i, 0f, Mathf.Sin(phase) * 24f * run, Mathf.Max(0f, Mathf.Cos(phase)) * 16f * run * way1);
                    }
                    float bite = Mathf.Max(0f, Mathf.Sin(clock * 2.1f)) * 8f + rear * 26f - snap * 12f;
                    Turn(7, 0f, -bite);
                    Turn(8, 0f, bite);
                    break;
                }
                case VbMobKind.Wisp:
                {
                    float flap = Mathf.Sin(clock * (pose == VbMobPose.Strike ? 16f : 6.5f)) * 32f;
                    Shift(0, 0f, Mathf.Sin(clock * 6.5f - 1.2f) * 0.03f);
                    Turn(1, 0f, -8f, -flap - 6f);
                    Turn(2, 0f, 8f, flap + 6f);
                    Turn(3, 10f * pace + Mathf.Sin(clock * 2.6f) * 8f, 0f, Mathf.Cos(clock * 2.1f) * 7f);
                    float fed = pose == VbMobPose.Feed ? 1.25f + Mathf.Sin(clock * 14f) * 0.12f : 1f + Mathf.Sin(clock * 3.1f) * 0.06f;
                    bones[4].localScale = Vector3.one * fed;
                    break;
                }
                case VbMobKind.Rootmother:
                {
                    blend = Mathf.MoveTowards(blend, pose == VbMobPose.Open ? 1f : 0f, delta * 1.6f);
                    float open = Ease(blend), rage = 1f + (1f - health) * 1.2f, sway = Mathf.Sin(clock * 0.9f * rage);
                    Turn(0, sway * 1.5f + open * 6f, 0f, Mathf.Cos(clock * 0.7f * rage) * 2f);
                    bones[1].localScale = Vector3.one * (1f + Mathf.Sin(clock * 2.6f * rage) * 0.05f + open * 0.1f);
                    Turn(2, 0f, -open * 74f);
                    Turn(3, 0f, open * 74f);
                    Turn(4, -open * 62f);
                    Turn(5, open * 48f);
                    float raise = pose == VbMobPose.Windup ? Ease(poseTime / 0.6f) : 0f, call = pose == VbMobPose.Strike ? Ease(poseTime / 0.5f) : 0f;
                    float beat = raise * Mathf.Abs(Mathf.Sin(clock * 5f)) * 18f;
                    Turn(6, -raise * 38f + beat - open * -14f, 0f, sway * 4f - call * 40f);
                    Turn(7, -raise * 38f + beat - open * -14f, 0f, sway * 4f + call * 40f);
                    Turn(8, sway * 3f, Mathf.Sin(clock * 0.5f) * 8f, Mathf.Cos(clock * 1.1f) * 3f);
                    break;
                }
                case VbMobKind.GaleRay:
                {
                    bool tired = pose == VbMobPose.Tired || pose == VbMobPose.Dying, sweep = pose == VbMobPose.Sweep;
                    blend = Mathf.MoveTowards(blend, tired ? 1f : 0f, delta * 1.5f);
                    float beat = clock * (pose == VbMobPose.Windup ? 5f : 2.3f), size = Mathf.Lerp(sweep ? 5f : 17f, 2.5f, blend), droop = Mathf.Lerp(sweep ? -8f : 0f, -5f, blend);
                    Shift(0, 0f, -Mathf.Sin(beat) * 0.1f * (1f - blend));
                    Turn(1, 0f, 0f, -Mathf.Sin(beat) * size - droop);
                    Turn(2, 0f, 0f, -Mathf.Sin(beat - 0.9f) * size * 1.5f - droop);
                    Turn(3, 0f, 0f, Mathf.Sin(beat) * size + droop);
                    Turn(4, 0f, 0f, Mathf.Sin(beat - 0.9f) * size * 1.5f + droop);
                    for (int i = 0; i < 3; i++)
                        Turn(5 + i, Mathf.Sin(beat - 1f - i * 0.8f) * 6f * (1f - blend), Mathf.Sin(clock * 1.1f - i * 0.9f) * 12f);
                    break;
                }
                case VbMobKind.Spike:
                {
                    float rise = pose == VbMobPose.Strike ? Ease(poseTime / 0.14f) * (1f - Ease((poseTime - 0.75f) / 0.4f)) : 0f;
                    bones[0].localScale = new Vector3(1f, Mathf.Max(0.001f, rise), 1f);
                    float crack = Ease(poseTime / 0.3f) * (1f + Mathf.Sin(clock * 30f) * 0.05f);
                    bones[1].localScale = pose == VbMobPose.Calm ? new Vector3(crack, 1f, crack) : pose == VbMobPose.Strike ? Vector3.one : Vector3.zero;
                    break;
                }
                case VbMobKind.Seed:
                    Turn(0, clock * 260f, clock * 90f);
                    break;
            }

            if (pose != VbMobPose.Dying)
                return;
            float fade = Ease(poseTime / VbMob.DyingTime);
            bool thing = kind >= VbMobKind.Thorn;
            if (!flies && !thing && kind != VbMobKind.Rootmother && kind != VbMobKind.Fumecap)
                root.rotation = Quaternion.Euler(0f, facing, Ease(poseTime * 3f) * 85f);
            root.localScale = Vector3.one * Mathf.Max(0.001f, thing || kind == VbMobKind.Fumecap ? 1f - Ease(poseTime * 5f) : 1f - fade * fade);
        }
    }

    /// <summary>Builds the creature meshes. All of them share one material, where every color is a strip from its shade to its light.</summary>
    public static class VbMobModels
    {
        private const int Wide = 64, Strips = 32, Tall = 4;
        private const int Bark = 0, Moss = 1, Shell = 2, Hide = 3, Leaf = 4, Amber = 5, Teal = 6, Fluff = 7, Eye = 8, Pink = 9, Cap = 10, Stem = 11, Horn = 12, Beetle = 13, Copper = 14, Petal = 15, Ray = 16, Belly = 17, Root = 18, Dark = 19, Fern = 20, Bulb = 21, Cloak = 22, Glint = 23, Sole = 24;
        private static readonly Color32[] colors =
        {
            C(44, 29, 21), C(104, 72, 48), C(168, 127, 86),
            C(30, 46, 22), C(74, 104, 40), C(140, 166, 66),
            C(43, 44, 38), C(99, 97, 78), C(158, 152, 122),
            C(70, 52, 38), C(137, 108, 76), C(196, 168, 122),
            C(24, 56, 36), C(50, 112, 62), C(118, 176, 88),
            C(232, 120, 24), C(255, 176, 52), C(255, 232, 150),
            C(24, 150, 140), C(64, 214, 190), C(190, 255, 236),
            C(128, 104, 84), C(212, 190, 156), C(255, 244, 220),
            C(10, 9, 12), C(18, 17, 22), C(40, 38, 48),
            C(136, 62, 62), C(214, 122, 108), C(250, 186, 164),
            C(62, 24, 40), C(138, 54, 64), C(206, 110, 84),
            C(112, 96, 82), C(190, 174, 146), C(238, 228, 200),
            C(96, 74, 50), C(184, 156, 108), C(244, 226, 176),
            C(12, 30, 36), C(28, 74, 78), C(84, 150, 136),
            C(74, 34, 20), C(162, 86, 44), C(232, 156, 84),
            C(110, 50, 92), C(190, 104, 150), C(246, 184, 204),
            C(18, 30, 44), C(42, 74, 90), C(98, 146, 146),
            C(128, 130, 122), C(192, 194, 176), C(236, 234, 212),
            C(36, 24, 22), C(84, 58, 44), C(142, 104, 72),
            C(14, 11, 12), C(26, 20, 20), C(48, 37, 32),
            C(36, 76, 34), C(86, 142, 54), C(172, 208, 96),
            C(52, 62, 34), C(118, 122, 58), C(190, 178, 92),
            C(30, 32, 52), C(66, 70, 98), C(128, 134, 156),
            C(210, 214, 220), C(244, 246, 250), C(255, 255, 255),
            C(40, 32, 28), C(74, 60, 50), C(112, 94, 76)
        };
        private static readonly Color32[] pixels = new Color32[Wide * Strips * Tall];
        private static readonly Dictionary<VbMobKind, Stack<VbMobModel>> spare = new Dictionary<VbMobKind, Stack<VbMobModel>>();
        private static readonly Dictionary<VbMobKind, Shape> shapes = new Dictionary<VbMobKind, Shape>();
        private static Transform holder;
        private static Texture2D texture;
        private static Material material;
        private static float lit = 1f;
        private static MaterialPropertyBlock flash;

        internal static MaterialPropertyBlock Flash
        {
            get
            {
                if (flash == null)
                {
                    flash = new MaterialPropertyBlock();
                    flash.SetColor("_BaseColor", new Color(1f, 0.42f, 0.34f));
                }
                return flash;
            }
        }

        private static Color32 C(int r, int g, int b) => new Color32((byte)r, (byte)g, (byte)b, 255);

        internal static VbMobModel Take(VbMobKind kind)
        {
            if (holder == null)
            {
                // Something else destroyed the holder and everything on it
                spare.Clear();
                GameObject made = new GameObject("iiMenu_VbMobs");
                Object.DontDestroyOnLoad(made);
                holder = made.transform;
            }
            VbMobModel model = spare.TryGetValue(kind, out Stack<VbMobModel> pool) && pool.Count > 0 ? pool.Pop() : Make(kind);
            model.Reset();
            model.root.gameObject.SetActive(true);
            return model;
        }

        internal static void Give(VbMobModel model)
        {
            if (model.root == null)
                return;
            model.root.gameObject.SetActive(false);
            if (!spare.TryGetValue(model.kind, out Stack<VbMobModel> pool))
                spare[model.kind] = pool = new Stack<VbMobModel>();
            pool.Push(model);
        }

        internal static void Free()
        {
            foreach (Shape shape in shapes.Values)
                Object.Destroy(shape.mesh);
            shapes.Clear();
            spare.Clear();
            if (holder != null)
                Object.Destroy(holder.gameObject);
            if (material != null)
                Object.Destroy(material);
            if (texture != null)
                Object.Destroy(texture);
            holder = null;
            material = null;
            texture = null;
        }

        /// <summary>Dims everything but what glows.</summary>
        internal static void Light(float amount)
        {
            if (texture != null && Mathf.Abs(amount - lit) < 0.02f)
                return;
            lit = amount;
            if (texture != null)
                Paint();
        }

        private static void Paint()
        {
            for (int strip = 0; strip < colors.Length / 3; strip++)
            {
                bool glows = strip == Amber || strip == Teal || strip == Glint;
                Color dim = glows ? Color.white : new Color(lit, lit, Mathf.Lerp(1f, lit, 0.75f));
                for (int x = 0; x < Wide; x++)
                {
                    float t = x / (Wide - 1f) * 2f;
                    Color32 color = (t < 1f ? Color.Lerp(colors[strip * 3], colors[strip * 3 + 1], t) : Color.Lerp(colors[strip * 3 + 1], colors[strip * 3 + 2], t - 1f)) * dim;
                    for (int y = 0; y < Tall; y++)
                        pixels[(strip * Tall + y) * Wide + x] = color;
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false);
        }

        private static VbMobModel Make(VbMobKind kind)
        {
            if (material == null)
            {
                texture = new Texture2D(Wide, Strips * Tall, TextureFormat.RGBA32, false) { name = "iiMenu_VbMobs", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                Paint();
                material = new Material(ToyPlayer.UnlitShader) { name = "iiMenu_VbMobs", color = Color.white, mainTexture = texture };
                material.SetFloat("_Cull", 0f);
            }
            if (!shapes.TryGetValue(kind, out Shape shape))
            {
                shapes[kind] = shape = new Shape();
                Build(kind, shape);
                shape.Finish(kind);
            }

            GameObject made = new GameObject(kind.ToString());
            made.transform.SetParent(holder, false);
            Transform[] bones = new Transform[shape.joints.Count];
            Vector3[] rest = new Vector3[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                (Vector3 at, int parent) = shape.joints[i];
                bones[i] = new GameObject("b" + i).transform;
                bones[i].SetParent(parent < 0 ? made.transform : bones[parent], false);
                bones[i].localPosition = rest[i] = parent < 0 ? at : at - shape.joints[parent].at;
            }
            SkinnedMeshRenderer skin = made.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh = shape.mesh;
            skin.bones = bones;
            skin.rootBone = made.transform;
            skin.sharedMaterial = material;
            skin.quality = SkinQuality.Bone1;
            skin.updateWhenOffscreen = false;
            skin.skinnedMotionVectors = false;
            skin.shadowCastingMode = ShadowCastingMode.Off;
            skin.receiveShadows = false;
            skin.lightProbeUsage = LightProbeUsage.Off;
            skin.reflectionProbeUsage = ReflectionProbeUsage.Off;
            Bounds bounds = shape.mesh.bounds;
            bounds.Expand(bounds.size * 0.5f + Vector3.one * 0.3f);
            skin.localBounds = bounds;
            return new VbMobModel(kind, made.transform, bones, rest, skin);
        }

        internal sealed class Shape
        {
            public readonly List<(Vector3 at, int parent)> joints = new List<(Vector3, int)>();
            private readonly List<Vector3> vertices = new List<Vector3>();
            private readonly List<Vector2> uvs = new List<Vector2>();
            private readonly List<BoneWeight> weights = new List<BoneWeight>();
            private readonly List<int> triangles = new List<int>();
            private static readonly Vector3 sun = new Vector3(0.28f, 0.86f, 0.42f).normalized;
            public Mesh mesh;
            public int bone;

            public int Bone(Vector3 at, int parent = -1)
            {
                joints.Add((at, parent));
                return bone = joints.Count - 1;
            }

            private static float Noise(Vector3 at)
            {
                float value = Mathf.Sin(at.x * 127.1f + at.y * 311.7f + at.z * 74.7f) * 43758.5453f;
                return value - Mathf.Floor(value);
            }

            private void Corner(Vector3 at, float shade, int color, int joint)
            {
                triangles.Add(vertices.Count);
                vertices.Add(at);
                uvs.Add(new Vector2((Mathf.Clamp01(shade) * (Wide - 1) + 0.5f) / Wide, (color * Tall + Tall * 0.5f) / (Strips * Tall)));
                weights.Add(new BoneWeight { boneIndex0 = joint, weight0 = 1f });
            }

            private void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc, int color, int ja, int jb, int jc, float light)
            {
                Vector3 flat = Vector3.Cross(b - a, c - a);
                if (flat.sqrMagnitude < 1e-13f)
                    return;
                flat = flat.normalized;
                if (Vector3.Dot(flat, na + nb + nc) < 0f)
                    flat = -flat;
                float face = Vector3.Dot(flat, sun) * 0.2f + (Noise(a + b + c) - 0.5f) * 0.11f + light;
                Corner(a, 0.47f + Vector3.Dot(na, sun) * 0.3f + face, color, ja);
                Corner(b, 0.47f + Vector3.Dot(nb, sun) * 0.3f + face, color, jb);
                Corner(c, 0.47f + Vector3.Dot(nc, sun) * 0.3f + face, color, jc);
            }

            /// <summary>Skin over rings of points. Joints gives the bone of each ring, so it bends between two of them.</summary>
            public Shape Loft(Vector3[][] rings, int color, int[] of = null, float light = 0f, bool caps = true)
            {
                int sides = rings[0].Length;
                Vector3[] middles = new Vector3[rings.Length];
                for (int i = 0; i < rings.Length; i++)
                    foreach (Vector3 point in rings[i])
                        middles[i] += point / sides;
                Vector3 N(int ring, int s)
                {
                    Vector3 out1 = rings[ring][s] - middles[ring], along = middles[Math.Min(ring + 1, rings.Length - 1)] - middles[Math.Max(ring - 1, 0)];
                    if (out1.sqrMagnitude < 1e-9f)
                        return (ring == 0 ? -along : along).normalized;
                    float wider = (rings[Math.Min(ring + 1, rings.Length - 1)][s] - middles[Math.Min(ring + 1, rings.Length - 1)]).magnitude - (rings[Math.Max(ring - 1, 0)][s] - middles[Math.Max(ring - 1, 0)]).magnitude;
                    return (out1.normalized * Mathf.Max(along.magnitude, 0.0001f) - along.normalized * wider).normalized;
                }
                for (int r = 0; r + 1 < rings.Length; r++)
                    for (int s = 0; s < sides; s++)
                    {
                        int t = (s + 1) % sides, j = of == null ? bone : of[r], k = of == null ? bone : of[r + 1];
                        Tri(rings[r][s], rings[r][t], rings[r + 1][t], N(r, s), N(r, t), N(r + 1, t), color, j, j, k, light);
                        Tri(rings[r][s], rings[r + 1][t], rings[r + 1][s], N(r, s), N(r + 1, t), N(r + 1, s), color, j, k, k, light);
                    }
                if (!caps)
                    return this;
                for (int end = 0; end < 2; end++)
                {
                    int r = end == 0 ? 0 : rings.Length - 1, j = of == null ? bone : of[r];
                    Vector3 normal = (middles[r] - middles[end == 0 ? 1 : r - 1]).normalized;
                    for (int s = 0; s < sides; s++)
                        Tri(middles[r], rings[r][s], rings[r][(s + 1) % sides], normal, normal, normal, color, j, j, j, light);
                }
                return this;
            }

            /// <summary>A strip two points wide, lit from the side that up says.</summary>
            public void Sheet(Vector3[][] strip, int color, int[] of, float up)
            {
                for (int r = 0; r + 1 < strip.Length; r++)
                {
                    Vector3 a = strip[r][0], b = strip[r][1], c = strip[r + 1][1], d = strip[r + 1][0], normal = Vector3.Cross(b - a, d - a).normalized;
                    if (normal.y * up < 0f)
                        normal = -normal;
                    Tri(a, b, c, normal, normal, normal, color, of[r], of[r], of[r + 1], 0f);
                    Tri(a, c, d, normal, normal, normal, color, of[r], of[r + 1], of[r + 1], 0f);
                }
            }

            /// <summary>A lumpy ball.</summary>
            public Shape Blob(Vector3 middle, Vector3 size, int color, int count = 6, int sides = 10, float lumps = 0f, float light = 0f, float from = 0f, float to = 1f)
            {
                Vector3[][] rings = new Vector3[count + 1][];
                for (int r = 0; r <= count; r++)
                {
                    float v = Mathf.PI * Mathf.Lerp(from, to, r / (float)count);
                    rings[r] = new Vector3[sides];
                    for (int s = 0; s < sides; s++)
                    {
                        float u = Mathf.PI * 2f * (s + (r & 1) * 0.5f) / sides;
                        Vector3 way = new Vector3(Mathf.Sin(v) * Mathf.Cos(u), Mathf.Cos(v), Mathf.Sin(v) * Mathf.Sin(u));
                        float lump = Mathf.Sin(v) < 0.01f ? 1f : 1f + (Noise(new Vector3(r, s, size.x * 9f)) - 0.5f) * lumps;
                        rings[r][s] = middle + Vector3.Scale(way, size) * lump;
                    }
                }
                return Loft(rings, color, null, light, from > 0f || to < 1f);
            }

            /// <summary>A tube along points with a radius at each.</summary>
            public Shape Tube(int color, int sides, float light, int[] of, params (Vector3 at, float radius)[] path)
            {
                Vector3[][] rings = new Vector3[path.Length][];
                Vector3 right = Vector3.zero;
                for (int r = 0; r < path.Length; r++)
                {
                    Vector3 along = (path[Math.Min(r + 1, path.Length - 1)].at - path[Math.Max(r - 1, 0)].at).normalized;
                    right = r == 0 ? Vector3.Cross(Mathf.Abs(along.y) > 0.9f ? Vector3.forward : Vector3.up, along).normalized : (right - along * Vector3.Dot(right, along)).normalized;
                    Vector3 up = Vector3.Cross(along, right);
                    rings[r] = new Vector3[sides];
                    for (int s = 0; s < sides; s++)
                    {
                        float u = Mathf.PI * 2f * s / sides;
                        rings[r][s] = path[r].at + (right * Mathf.Cos(u) + up * Mathf.Sin(u)) * path[r].radius;
                    }
                }
                return Loft(rings, color, of, light);
            }

            public Shape Tube(int color, int sides, params (Vector3, float)[] path) => Tube(color, sides, 0f, null, path);

            /// <summary>A tube that bends smoothly through its points.</summary>
            public Shape Vine(int color, int sides, float thick, float thin, params Vector3[] points)
            {
                int parts = (points.Length - 1) * 4;
                (Vector3, float)[] path = new (Vector3, float)[parts + 1];
                for (int i = 0; i <= parts; i++)
                    path[i] = (Curve(points, i / 4f), Mathf.Lerp(thick, thin, i / (float)parts) * (1f + (Noise(points[0] + Vector3.one * i) - 0.5f) * 0.25f));
                return Tube(color, sides, 0f, null, path);
            }

            private static Vector3 Curve(Vector3[] p, float at)
            {
                int i = Mathf.Min((int)at, p.Length - 2);
                float t = at - i;
                Vector3 a = p[Math.Max(i - 1, 0)], b = p[i], c = p[i + 1], d = p[Math.Min(i + 2, p.Length - 1)];
                return 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) + (3f * b - a - 3f * c + d) * (t * t * t));
            }

            /// <summary>A leaf with a fold down the middle, from its foot to its tip.</summary>
            public Shape Blade(Vector3 foot, Vector3 tip, Vector3 side, float droop, int color, float light = 0f, float fold = 0.3f)
            {
                const int parts = 4;
                Vector3 up = Vector3.Cross(tip - foot, side).normalized;
                if (up.y < 0f)
                    up = -up;
                Vector3 lastLeft = foot, lastRight = foot, lastMiddle = foot;
                for (int i = 1; i <= parts; i++)
                {
                    float t = i / (float)parts, wide = Mathf.Sin(Mathf.Pow(t, 0.75f) * Mathf.PI);
                    Vector3 middle = Vector3.Lerp(foot, tip, t) + Vector3.down * (droop * t * t) + up * (Mathf.Sin(t * Mathf.PI) * droop * 0.5f);
                    Vector3 left = middle - side * wide + up * (side.magnitude * wide * fold), right = middle + side * wide + up * (side.magnitude * wide * fold);
                    float more = light + t * 0.16f;
                    Tri(lastMiddle, lastLeft, left, up, up, up, color, bone, bone, bone, more);
                    Tri(lastMiddle, left, middle, up, up, up, color, bone, bone, bone, more);
                    Tri(lastMiddle, middle, right, up, up, up, color, bone, bone, bone, more - 0.1f);
                    Tri(lastMiddle, right, lastRight, up, up, up, color, bone, bone, bone, more - 0.1f);
                    lastLeft = left;
                    lastRight = right;
                    lastMiddle = middle;
                }
                return this;
            }

            public Shape Eye(Vector3 at, float size, Vector3 look, int color = VbMobModels.Eye)
            {
                Blob(at, Vector3.one * size, color, 4, 7);
                return color == VbMobModels.Eye ? Blob(at + (look.normalized + Vector3.up * 0.5f) * (size * 0.72f), Vector3.one * (size * 0.3f), Glint, 2, 5) : this;
            }

            public void Finish(VbMobKind kind)
            {
                mesh = new Mesh { name = "iiMenu_Root" + kind };
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uvs);
                mesh.boneWeights = weights.ToArray();
                Matrix4x4[] poses = new Matrix4x4[joints.Count];
                for (int i = 0; i < poses.Length; i++)
                    poses[i] = Matrix4x4.Translate(-joints[i].at);
                mesh.bindposes = poses;
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                mesh.UploadMeshData(true);
            }
        }

        private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        private static Vector3 Round(float degrees, float far, float y) => new Vector3(Mathf.Sin(degrees * Mathf.Deg2Rad) * far, y, Mathf.Cos(degrees * Mathf.Deg2Rad) * far);

        private static void Build(VbMobKind kind, Shape m)
        {
            switch (kind)
            {
                case VbMobKind.Mossback: Mossback(m); break;
                case VbMobKind.Tuftling: Tuftling(m); break;
                case VbMobKind.Snout: Snout(m); break;
                case VbMobKind.Hollow: Hollow(m); break;
                case VbMobKind.Thornspitter: Thornspitter(m); break;
                case VbMobKind.Fumecap: Fumecap(m); break;
                case VbMobKind.Skitter: Skitter(m); break;
                case VbMobKind.Wisp: Wisp(m); break;
                case VbMobKind.Rootmother: Rootmother(m); break;
                case VbMobKind.GaleRay: GaleRay(m); break;
                case VbMobKind.Thorn:
                    m.Bone(Vector3.zero);
                    m.Tube(Horn, 5, (V(0f, 0f, -0.16f), 0.008f), (V(0f, 0f, -0.1f), 0.032f), (V(0f, 0.01f, 0.06f), 0.02f), (V(0f, 0f, 0.2f), 0f));
                    m.Blade(V(0f, 0f, -0.1f), V(0f, 0.07f, -0.22f), V(0.03f, 0f, 0f), 0f, Leaf);
                    break;
                case VbMobKind.Seed:
                    m.Bone(Vector3.zero);
                    m.Blob(Vector3.zero, V(0.15f, 0.19f, 0.15f), Teal, 5, 8);
                    for (int i = 0; i < 5; i++)
                        m.Blade(V(0f, -0.2f, 0f), Round(i * 72f, 0.1f, 0.24f), Round(i * 72f + 90f, 0.08f, 0f), -0.1f, Ray);
                    break;
                case VbMobKind.Spike:
                    m.Bone(Vector3.zero);
                    for (int i = 0; i < 7; i++)
                    {
                        float far = i == 0 ? 0f : 0.26f + (i % 3) * 0.07f, high = i == 0 ? 1.8f : 0.85f + (i * 37 % 5) * 0.12f;
                        Vector3 foot = Round(i * 60f, far, -0.1f);
                        m.Vine(Root, 6, i == 0 ? 0.15f : 0.09f, 0.004f, foot, foot * 1.25f + Vector3.up * (high * 0.5f), Round(i * 60f + 30f, far * 1.1f + 0.05f, high));
                    }
                    m.Bone(Vector3.zero);
                    for (int i = 0; i < 6; i++)
                    {
                        m.Blade(Round(i * 60f, 0.05f, 0.03f), Round(i * 60f + 14f, 0.62f, 0.03f), Round(i * 60f + 90f, 0.05f, 0f), 0f, Amber, 0f, 0f);
                        m.Blob(Round(i * 60f + 30f, 0.44f, 0.02f), V(0.11f, 0.07f, 0.09f), Root, 3, 6, 0.4f);
                    }
                    break;
            }
        }

        // A broad shell with a whole garden on it
        private static void Mossback(Shape m)
        {
            int body = m.Bone(V(0f, 0.34f, 0f));
            m.Blob(V(0f, 0.34f, 0f), V(0.43f, 0.15f, 0.52f), Hide, 5, 12);
            m.Blob(V(0f, 0.36f, -0.02f), V(0.5f, 0.36f, 0.58f), Shell, 6, 14, 0.1f, 0f, 0f, 0.56f);
            m.Blob(V(0f, 0.42f, -0.04f), V(0.45f, 0.34f, 0.52f), Moss, 5, 14, 0.14f, 0f, 0f, 0.43f);
            for (int i = 0; i < 11; i++)
                m.Blob(Round(i * 32.7f, 0.47f, 0.35f) + V(0f, 0f, Mathf.Cos(i * 32.7f * Mathf.Deg2Rad) * 0.08f), V(0.085f, 0.07f, 0.085f), Shell, 3, 6, 0.2f, 0.06f);
            // The crooked sapling that makes it easy to spot
            m.Vine(Bark, 6, 0.04f, 0.018f, V(-0.05f, 0.7f, -0.12f), V(0.02f, 0.88f, -0.16f), V(-0.05f, 1.02f, -0.22f), V(0.02f, 1.14f, -0.3f));
            for (int i = 0; i < 7; i++)
                m.Blade(V(0.01f, 1.13f, -0.29f), V(0.01f, 1.15f, -0.29f) + Round(i * 51f, 0.22f, 0.04f + (i % 2) * 0.08f), Round(i * 51f + 90f, 0.075f, 0f), 0.08f, Fern);
            for (int i = 0; i < 9; i++)
            {
                Vector3 at = V(0.2f, 0.66f, 0.12f);
                m.Blade(at, at + Round(i * 40f, 0.17f, 0.12f + (i % 3) * 0.04f), Round(i * 40f + 90f, 0.03f, 0f), 0.06f, Leaf);
            }
            Mushroom(m, V(-0.24f, 0.63f, 0.14f), 0.14f, 0.085f, Teal);
            Mushroom(m, V(-0.3f, 0.59f, 0.03f), 0.09f, 0.055f, Teal);
            Mushroom(m, V(0.27f, 0.6f, -0.2f), 0.12f, 0.08f, Cap);
            for (int i = 0; i < 5; i++)
                m.Blade(V(0.02f, 0.78f, 0.14f), V(0.02f, 0.82f, 0.14f) + Round(i * 72f, 0.075f, 0.02f), Round(i * 72f + 90f, 0.03f, 0f), 0f, Petal);
            m.Blob(V(0.02f, 0.81f, 0.14f), Vector3.one * 0.025f, Amber, 3, 6);

            int head = m.Bone(V(0f, 0.34f, 0.42f), body);
            m.Tube(Hide, 8, 0f, new[] { body, head, head, head }, (V(0f, 0.32f, 0.36f), 0.13f), (V(0f, 0.34f, 0.5f), 0.1f), (V(0f, 0.38f, 0.62f), 0.1f), (V(0f, 0.4f, 0.68f), 0.11f));
            m.Blob(V(0f, 0.41f, 0.74f), V(0.125f, 0.11f, 0.15f), Hide, 5, 9);
            m.Blob(V(0f, 0.37f, 0.83f), V(0.085f, 0.075f, 0.1f), Horn, 4, 8);
            m.Blob(V(0f, 0.48f, 0.7f), V(0.1f, 0.055f, 0.12f), Moss, 3, 8, 0.2f);
            m.Eye(V(-0.108f, 0.43f, 0.79f), 0.032f, V(-1f, 0f, 0.5f)).Eye(V(0.108f, 0.43f, 0.79f), 0.032f, V(1f, 0f, 0.5f));
            for (int i = 0; i < 4; i++)
            {
                float x = i % 2 == 0 ? -0.34f : 0.34f, z = i < 2 ? 0.3f : -0.34f;
                m.Bone(V(x, 0.3f, z), body);
                m.Tube(Hide, 8, (V(x * 0.85f, 0.34f, z), 0.13f), (V(x, 0.18f, z + 0.02f), 0.11f), (V(x * 1.03f, 0.05f, z + 0.03f), 0.115f), (V(x * 1.03f, 0f, z + 0.03f), 0.12f));
                for (int toe = -1; toe <= 1; toe++)
                    m.Blob(V(x * 1.03f + toe * 0.065f, 0.025f, z + 0.13f), V(0.03f, 0.028f, 0.035f), Horn, 3, 5);
            }
            m.bone = body;
            m.Vine(Hide, 6, 0.06f, 0.012f, V(0f, 0.3f, -0.48f), V(0f, 0.2f, -0.62f), V(0.05f, 0.16f, -0.74f));
        }

        private static void Mushroom(Shape m, Vector3 at, float high, float wide, int color)
        {
            m.Tube(Stem, 5, (at - Vector3.up * 0.03f, wide * 0.3f), (at + Vector3.up * high, wide * 0.24f));
            m.Blob(at + Vector3.up * high, V(wide, wide * 0.75f, wide), color, 4, 8, 0f, 0f, 0f, 0.55f);
        }

        // A puff with two long leaf ears and feet too big for it
        private static void Tuftling(Shape m)
        {
            int body = m.Bone(V(0f, 0.08f, 0f));
            m.Blob(V(0f, 0.23f, 0f), V(0.17f, 0.165f, 0.17f), Fluff, 6, 10);
            for (int ring = 0; ring < 6; ring++)
                for (int i = 0; i < 12; i++)
                {
                    float up = 0.16f + ring * 0.145f, around = (i + (ring & 1) * 0.5f) * 30f;
                    Vector3 way = new Vector3(Mathf.Sin(up * Mathf.PI) * Mathf.Sin(around * Mathf.Deg2Rad), Mathf.Cos(up * Mathf.PI), Mathf.Sin(up * Mathf.PI) * Mathf.Cos(around * Mathf.Deg2Rad));
                    if (way.z > 0.72f && way.y > -0.35f && way.y < 0.5f)
                        continue;
                    Vector3 middle = V(0f, 0.23f, 0f);
                    m.Tube(Fluff, 4, way.y * 0.1f, null, (middle + way * 0.14f, 0.062f), (middle + way * 0.2f + V(0f, -0.005f, -0.012f), 0.04f), (middle + way * 0.255f + V(0f, -0.022f, -0.03f), 0f));
                }
            m.Blob(V(0f, 0.25f, 0.13f), V(0.095f, 0.08f, 0.06f), Horn, 4, 8);
            m.Blob(V(0f, 0.245f, 0.192f), V(0.02f, 0.014f, 0.012f), Pink, 3, 5);
            m.Eye(V(-0.062f, 0.275f, 0.172f), 0.024f, V(-0.5f, 0f, 1f)).Eye(V(0.062f, 0.275f, 0.172f), 0.024f, V(0.5f, 0f, 1f));
            m.Blob(V(0f, 0.2f, -0.22f), Vector3.one * 0.075f, Stem, 4, 7, 0.5f, 0.15f);
            for (int s = -1; s <= 1; s += 2)
            {
                m.Bone(V(s * 0.06f, 0.37f, 0.02f), body);
                m.Blade(V(s * 0.055f, 0.35f, 0.02f), V(s * 0.17f, 0.62f, -0.08f), V(0.05f, 0.012f, 0.03f), 0.09f, Leaf, 0.05f, 0.5f);
                m.Blade(V(s * 0.055f, 0.36f, 0.03f), V(s * 0.155f, 0.56f, -0.05f), V(0.026f, 0.006f, 0.016f), 0.07f, Pink, 0f, 0.5f);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                m.Bone(V(s * 0.085f, 0.06f, 0f), body);
                m.Blob(V(s * 0.09f, 0.035f, 0.06f), V(0.05f, 0.036f, 0.11f), Hide, 4, 8);
            }
        }

        // Nearly half of it is nose
        private static void Snout(Shape m)
        {
            int body = m.Bone(V(0f, 0.28f, -0.1f));
            m.Tube(Hide, 10, (V(0f, 0.24f, -0.42f), 0.06f), (V(0f, 0.27f, -0.34f), 0.16f), (V(0f, 0.3f, -0.18f), 0.215f), (V(0f, 0.3f, 0f), 0.2f), (V(0f, 0.3f, 0.14f), 0.15f), (V(0f, 0.3f, 0.2f), 0.1f));
            // A ridge of bristles and a dark saddle
            m.Blob(V(0f, 0.38f, -0.17f), V(0.165f, 0.145f, 0.2f), Bark, 5, 9, 0.12f);
            for (int i = 0; i < 9; i++)
                m.Tube(Dark, 4, (V(0f, 0.46f - Mathf.Abs(i - 4) * 0.012f, 0.06f - i * 0.055f), 0.032f), (V(0f, 0.59f - Mathf.Abs(i - 3) * 0.02f, -0.02f - i * 0.06f), 0f));

            int head = m.Bone(V(0f, 0.32f, 0.16f), body);
            m.Blob(V(0f, 0.32f, 0.22f), V(0.12f, 0.115f, 0.14f), Hide, 5, 9);
            int nose = m.Bone(V(0f, 0.25f, 0.44f), head);
            m.Tube(Hide, 8, 0.05f, new[] { head, head, head, nose, nose, nose }, (V(0f, 0.31f, 0.28f), 0.09f), (V(0f, 0.28f, 0.37f), 0.066f), (V(0f, 0.24f, 0.45f), 0.052f), (V(0f, 0.18f, 0.53f), 0.044f), (V(0f, 0.12f, 0.59f), 0.04f), (V(0f, 0.08f, 0.64f), 0.045f));
            for (int i = 0; i < 7; i++)
            {
                float a = i * 51.4f * Mathf.Deg2Rad;
                Vector3 off = V(Mathf.Cos(a), Mathf.Sin(a) * 0.75f, Mathf.Sin(a) * 0.65f);
                m.Tube(Pink, 4, 0.1f, null, (V(0f, 0.075f, 0.645f) + off * 0.02f, 0.016f), (V(0f, 0.06f, 0.67f) + off * 0.07f, 0.006f));
            }
            m.bone = head;
            m.Eye(V(-0.092f, 0.375f, 0.285f), 0.021f, V(-1f, 0f, 0.6f)).Eye(V(0.092f, 0.375f, 0.285f), 0.021f, V(1f, 0f, 0.6f));
            for (int s = -1; s <= 1; s += 2)
                m.Blade(V(s * 0.07f, 0.4f, 0.17f), V(s * 0.17f, 0.5f, 0.1f), V(0.03f, 0f, 0.045f), 0.02f, Pink, -0.1f, 0.6f);
            for (int i = 0; i < 4; i++)
            {
                float x = i % 2 == 0 ? -0.15f : 0.15f, z = i < 2 ? 0.07f : -0.28f;
                m.Bone(V(x, 0.2f, z), body);
                m.Tube(Hide, 7, (V(x * 0.85f, 0.25f, z), 0.085f), (V(x * 1.1f, 0.12f, z + 0.01f), 0.055f), (V(x * 1.15f, 0.03f, z + 0.03f), 0.05f), (V(x * 1.15f, 0f, z + 0.04f), 0.045f));
                for (int claw = -1; claw <= 1; claw++)
                    m.Tube(Horn, 4, (V(x * 1.15f + claw * 0.03f, 0.035f, z + 0.05f), 0.017f), (V(x * 1.2f + claw * 0.045f, 0.002f, z + (i < 2 ? 0.16f : 0.11f)), 0f));
            }
            m.Bone(V(0f, 0.25f, -0.4f), body);
            m.Vine(Pink, 5, 0.026f, 0.006f, V(0f, 0.24f, -0.4f), V(0f, 0.2f, -0.52f), V(0.03f, 0.22f, -0.64f), V(0f, 0.29f, -0.72f));
        }

        // Slabs of bark that stand around a light, with nobody in them
        private static void Hollow(Shape m)
        {
            int body = m.Bone(V(0f, 0.62f, 0f));
            float[] lean = { 0f, 52f, 103f, 154f, 206f, 257f, 308f };
            for (int i = 0; i < lean.Length; i++)
            {
                // The front slabs leave a gap where the light falls out
                float a = lean[i] + 24f, wide = i == 0 || i == 6 ? 0.085f : 0.115f, top = 1f + (i * 53 % 7) * 0.022f;
                Vector3 side = Round(a + 90f, wide, 0f);
                Vector3[][] rings = new Vector3[5][];
                float[] ys = { 0.5f, 0.62f, 0.8f, 0.94f, top }, far = { 0.1f, 0.165f, 0.2f, 0.185f, 0.13f }, width = { 0.45f, 0.9f, 1f, 1f, 0.5f };
                for (int r = 0; r < 5; r++)
                {
                    Vector3 at = Round(a, far[r], ys[r]), s = side * width[r], thick = Round(a, 0.03f, 0f);
                    rings[r] = new[] { at - s - thick * 0.6f, at - s * 0.45f + thick, at + s * 0.45f + thick, at + s - thick * 0.6f, at - thick * 0.9f };
                }
                m.Loft(rings, Bark, null, (i * 31 % 5 - 2) * 0.05f);
            }
            m.Blob(V(0.13f, 0.99f, -0.1f), V(0.12f, 0.05f, 0.11f), Moss, 4, 8, 0.3f);
            m.Blob(V(-0.15f, 0.97f, 0.02f), V(0.09f, 0.045f, 0.1f), Moss, 4, 7, 0.3f);
            Mushroom(m, V(0.19f, 0.96f, -0.06f), 0.06f, 0.05f, Teal);

            int head = m.Bone(V(0f, 1.05f, 0.02f), body);
            m.Tube(Bark, 7, (V(0f, 0.98f, 0f), 0.05f), (V(0f, 1.1f, 0.02f), 0.06f));
            // A broken stump with a face knocked through the front
            Vector3[][] skull = new Vector3[4][];
            for (int r = 0; r < 4; r++)
            {
                skull[r] = new Vector3[9];
                for (int s = 0; s < 9; s++)
                {
                    float a = s * 40f + 20f, far = new[] { 0.085f, 0.145f, 0.15f, 0.135f }[r];
                    skull[r][s] = Round(a, far, new[] { 1.07f, 1.13f, 1.25f, 1.35f }[r] + (r == 3 ? (s * 47 % 9) * 0.019f - 0.03f : 0f)) + V(0f, 0f, 0.02f);
                }
            }
            m.Loft(skull, Bark, null, 0.04f, false);
            m.Blob(V(0f, 1.2f, 0.02f), V(0.12f, 0.12f, 0.12f), Dark, 4, 8);
            m.Blob(V(-0.058f, 1.235f, 0.158f), V(0.03f, 0.042f, 0.022f), Amber, 4, 6, 0f, 0.2f);
            m.Blob(V(0.062f, 1.225f, 0.156f), V(0.036f, 0.03f, 0.022f), Amber, 4, 6, 0f, 0.2f);
            m.Blob(V(0.004f, 1.145f, 0.152f), V(0.05f, 0.016f, 0.02f), Amber, 3, 6, 0.5f);
            m.Vine(Bark, 5, 0.034f, 0.008f, V(-0.1f, 1.3f, -0.02f), V(-0.19f, 1.42f, -0.04f), V(-0.17f, 1.56f, -0.02f), V(-0.25f, 1.64f, -0.06f));
            m.Vine(Bark, 4, 0.018f, 0.005f, V(-0.18f, 1.46f, -0.04f), V(-0.27f, 1.5f, 0.02f), V(-0.33f, 1.5f, 0.02f));
            m.Vine(Bark, 5, 0.03f, 0.008f, V(0.1f, 1.31f, -0.02f), V(0.16f, 1.4f, -0.05f), V(0.24f, 1.44f, -0.02f));
            m.Blade(V(-0.25f, 1.63f, -0.06f), V(-0.33f, 1.66f, -0.02f), V(0.01f, 0f, 0.03f), 0.03f, Fern);

            for (int s = -1; s <= 1; s += 2)
            {
                int arm = m.Bone(V(s * 0.22f, 0.94f, 0f), body), fore = m.Bone(V(s * 0.3f, 0.66f, 0.01f), arm);
                m.Tube(Bark, 6, 0f, new[] { arm, arm, arm, fore, fore, fore }, (V(s * 0.16f, 0.96f, 0f), 0.05f), (V(s * 0.24f, 0.94f, 0f), 0.055f), (V(s * 0.285f, 0.78f, 0f), 0.036f), (V(s * 0.3f, 0.66f, 0.01f), 0.045f), (V(s * 0.3f, 0.5f, 0.05f), 0.04f), (V(s * 0.29f, 0.4f, 0.07f), 0.05f));
                for (int f = -1; f <= 1; f++)
                    m.Tube(Root, 4, (V(s * 0.29f, 0.42f, 0.07f + f * 0.025f), 0.022f), (V(s * (0.31f + f * 0.01f), 0.32f, 0.09f + f * 0.05f), 0.017f), (V(s * 0.27f, 0.23f, 0.12f + f * 0.055f), 0f));
            }
            for (int s = -1; s <= 1; s += 2)
            {
                m.Bone(V(s * 0.09f, 0.52f, 0f), body);
                m.Tube(Root, 6, (V(s * 0.07f, 0.58f, 0f), 0.06f), (V(s * 0.11f, 0.36f, 0.03f), 0.042f), (V(s * 0.1f, 0.14f, 0f), 0.04f), (V(s * 0.11f, 0.03f, 0.01f), 0.05f));
                for (int f = 0; f < 4; f++)
                    m.Tube(Root, 4, (V(s * 0.11f, 0.06f, 0.01f), 0.03f), (V(s * 0.11f, 0.035f, 0.01f) + Round(f * 90f + 20f, 0.08f, 0f), 0.022f), (V(s * 0.11f, 0.005f, 0.01f) + Round(f * 90f + 35f, 0.16f, 0f), 0f));
            }
            m.Bone(V(0f, 0.78f, 0f), body);
            m.Blob(V(0f, 0.78f, 0f), V(0.125f, 0.17f, 0.125f), Amber, 5, 8, 0.15f);
        }

        // An onion with a throat
        private static void Thornspitter(Shape m)
        {
            int body = m.Bone(V(0f, 0.12f, 0f));
            m.Tube(Bulb, 12, (V(0f, 0.04f, 0f), 0.14f), (V(0f, 0.12f, 0f), 0.27f), (V(0f, 0.25f, 0f), 0.325f), (V(0f, 0.38f, 0f), 0.29f), (V(0f, 0.5f, 0.01f), 0.19f), (V(0f, 0.6f, 0.03f), 0.125f));
            for (int i = 0; i < 8; i++)
                m.Vine(Root, 4, 0.022f, 0.012f, Round(i * 45f, 0.255f, 0.1f), Round(i * 45f + 4f, 0.335f, 0.25f), Round(i * 45f + 2f, 0.195f, 0.5f));
            for (int ring = 0; ring < 2; ring++)
                for (int i = 0; i < 7; i++)
                {
                    float a = i * 51.4f + ring * 25.7f, y = 0.2f + ring * 0.16f, far = ring == 0 ? 0.3f : 0.27f;
                    m.Tube(Horn, 5, (Round(a, far, y), 0.034f), (Round(a + 3f, far + 0.09f, y + 0.035f), 0.018f), (Round(a + 5f, far + 0.17f, y + 0.1f), 0f));
                }
            for (int i = 0; i < 7; i++)
                m.Blade(Round(i * 51.4f, 0.11f, 0.54f), Round(i * 51.4f, 0.38f, 0.66f + (i % 2) * 0.05f), Round(i * 51.4f + 90f, 0.085f, 0f), 0.16f, Leaf);

            int neck = m.Bone(V(0f, 0.56f, 0.02f), body);
            m.Tube(Leaf, 9, 0f, new[] { body, neck, neck, neck }, (V(0f, 0.54f, 0.02f), 0.11f), (V(0f, 0.68f, 0.03f), 0.085f), (V(0f, 0.8f, 0.08f), 0.09f), (V(0f, 0.87f, 0.17f), 0.11f));
            // The trumpet and its teeth
            m.Tube(Petal, 9, 0f, null, (V(0f, 0.85f, 0.14f), 0.1f), (V(0f, 0.89f, 0.24f), 0.135f), (V(0f, 0.93f, 0.36f), 0.105f), (V(0f, 0.955f, 0.43f), 0.15f));
            m.Blob(V(0f, 0.956f, 0.432f), V(0.11f, 0.1f, 0.035f), Dark, 4, 9);
            for (int i = 0; i < 9; i++)
            {
                float a = i * 40f * Mathf.Deg2Rad;
                Vector3 off = V(Mathf.Cos(a), Mathf.Sin(a) * 0.95f, -Mathf.Sin(a) * 0.3f);
                m.Tube(Horn, 4, (V(0f, 0.955f, 0.43f) + off * 0.135f, 0.024f), (V(0f, 0.98f, 0.5f) + off * 0.1f, 0f));
                m.Blade(V(0f, 0.945f, 0.41f) + off * 0.13f, V(0f, 0.93f, 0.38f) + off * 0.27f, V(-Mathf.Sin(a), Mathf.Cos(a), 0f) * 0.055f, 0.02f, Petal, 0.1f);
            }
            for (int i = 0; i < 6; i++)
            {
                float a = i * 60f + 30f;
                m.Bone(Round(a, 0.18f, 0.1f));
                m.Vine(Root, 6, 0.06f, 0.006f, Round(a, 0.1f, 0.15f), Round(a + 4f, 0.3f, 0.17f), Round(a + 10f, 0.46f, 0.04f), Round(a + 24f, 0.6f, 0.01f));
            }
        }

        // A hat that is far too heavy for the legs under it
        private static void Fumecap(Shape m)
        {
            int stem = m.Bone(V(0f, 0.1f, 0f));
            m.Tube(Stem, 10, (V(0f, 0.07f, 0f), 0.12f), (V(0f, 0.13f, 0f), 0.19f), (V(0f, 0.27f, 0f), 0.185f), (V(0f, 0.42f, 0f), 0.13f), (V(0f, 0.56f, 0f), 0.12f));
            for (int i = 0; i < 9; i++)
                m.Blade(Round(i * 40f, 0.12f, 0.45f), Round(i * 40f + 8f, 0.235f, 0.34f - (i % 2) * 0.05f), Round(i * 40f + 90f, 0.06f, 0f), 0.02f, Stem, 0.08f);
            m.Blob(V(-0.07f, 0.28f, 0.172f), V(0.022f, 0.04f, 0.018f), Eye, 4, 6).Blob(V(0.07f, 0.28f, 0.172f), V(0.022f, 0.04f, 0.018f), Eye, 4, 6);
            m.Blob(V(-0.065f, 0.3f, 0.19f), V(0.008f, 0.01f, 0.006f), Glint, 2, 5).Blob(V(0.075f, 0.3f, 0.19f), V(0.008f, 0.01f, 0.006f), Glint, 2, 5);
            m.Blob(V(0f, 0.2f, 0.19f), V(0.026f, 0.014f, 0.01f), Dark, 3, 6);

            m.Bone(V(0f, 0.52f, 0f), stem);
            // Lopsided dome with a curled rim, gills under it
            (float far, float y)[] line = { (0.13f, 0.53f), (0.4f, 0.49f), (0.455f, 0.5f), (0.45f, 0.57f), (0.38f, 0.7f), (0.25f, 0.82f), (0.1f, 0.9f), (0f, 0.91f) };
            Vector3[][] rings = new Vector3[line.Length][];
            for (int r = 0; r < line.Length; r++)
            {
                rings[r] = new Vector3[14];
                for (int s = 0; s < 14; s++)
                {
                    float a = s * 360f / 14f, wave = r > 0 && r < 4 ? Mathf.Sin(a * 3f * Mathf.Deg2Rad) * 0.03f : 0f;
                    rings[r][s] = Round(a, line[r].far * (1f + wave), line[r].y + wave * 1.2f) + V(0.05f, 0f, -0.05f) * Mathf.Max(0f, (line[r].y - 0.55f) * 3f);
                }
            }
            m.Loft(new[] { rings[0], rings[1], rings[2] }, Stem, null, -0.05f, false);
            m.Loft(new[] { rings[2], rings[3], rings[4], rings[5], rings[6], rings[7] }, Cap, null, 0f, false);
            for (int i = 0; i < 14; i++)
                m.Blade(Round(i * 25.7f, 0.14f, 0.5f), Round(i * 25.7f, 0.4f, 0.47f), V(0f, 0.025f, 0f), 0f, Hide, -0.1f, 0f);
            for (int i = 0; i < 12; i++)
            {
                float a = i * 137.5f, t = (i + 1f) / 13f, far = Mathf.Lerp(0.1f, 0.42f, t), y = Mathf.Lerp(0.89f, 0.65f, t * t), size = 0.03f + (i * 29 % 5) * 0.009f;
                Vector3 off = V(0.05f, 0f, -0.05f) * ((y - 0.55f) * 3f);
                m.Blob(Round(a, far, y) + off, V(size, size * 0.8f, size), i % 3 == 0 ? Amber : Teal, 4, 7);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                m.Bone(V(s * 0.1f, 0.08f, 0f));
                m.Blob(V(s * 0.1f, 0.05f, 0.03f), V(0.075f, 0.055f, 0.11f), Root, 4, 8);
            }
        }

        // Flat, wide and mostly legs and jaws
        private static void Skitter(Shape m)
        {
            int body = m.Bone(V(0f, 0.2f, 0f));
            m.Blob(V(0f, 0.2f, -0.12f), V(0.235f, 0.1f, 0.3f), Dark, 5, 10);
            for (int s = -1; s <= 1; s += 2)
            {
                // Two wing cases with a gap between them
                Vector3[][] rings = new Vector3[6][];
                for (int r = 0; r < 6; r++)
                {
                    float z = new[] { 0.12f, 0.06f, -0.08f, -0.24f, -0.37f, -0.46f }[r], wide = new[] { 0.13f, 0.225f, 0.28f, 0.255f, 0.15f, 0.02f }[r], high = new[] { 0.06f, 0.115f, 0.155f, 0.135f, 0.08f, 0.02f }[r];
                    rings[r] = new[] { V(s * 0.012f, 0.19f, z), V(s * 0.012f, 0.2f + high, z), V(s * wide * 0.5f, 0.2f + high * 0.92f, z), V(s * wide * 0.9f, 0.2f + high * 0.5f, z), V(s * wide, 0.19f, z) };
                }
                m.Loft(rings, Beetle);
                for (int i = 0; i < 3; i++)
                    m.Blob(V(s * (0.135f - i * 0.022f), 0.33f - i * i * 0.016f, -0.04f - i * 0.13f), V(0.034f - i * 0.006f, 0.016f, 0.045f - i * 0.006f), Teal, 3, 6);
                m.Vine(Copper, 4, 0.014f, 0.006f, V(s * 0.22f, 0.245f, 0.06f), V(s * 0.285f, 0.215f, -0.1f), V(s * 0.25f, 0.215f, -0.26f), V(s * 0.05f, 0.2f, -0.45f));
            }
            m.Blob(V(0f, 0.22f, 0.15f), V(0.19f, 0.1f, 0.11f), Copper, 5, 10, 0.06f);
            m.Blob(V(0f, 0.19f, 0.27f), V(0.11f, 0.07f, 0.09f), Beetle, 5, 8);
            // A forked horn
            m.Vine(Copper, 6, 0.04f, 0.014f, V(0f, 0.28f, 0.18f), V(0f, 0.37f, 0.25f), V(0f, 0.4f, 0.36f));
            for (int s = -1; s <= 1; s += 2)
            {
                m.Tube(Copper, 5, (V(0f, 0.395f, 0.34f), 0.02f), (V(s * 0.055f, 0.42f, 0.4f), 0.014f), (V(s * 0.075f, 0.47f, 0.43f), 0f));
                m.Blob(V(s * 0.085f, 0.215f, 0.315f), Vector3.one * 0.026f, Amber, 3, 6);
            }
            for (int i = 0; i < 6; i++)
            {
                float s = i < 3 ? -1f : 1f;
                int row = i % 3;
                float z = 0.14f - row * 0.15f, reach = (1 - row) * 0.17f;
                m.Bone(V(s * 0.17f, 0.18f, z), body);
                m.Tube(Dark, 5, 0.2f, null, (V(s * 0.14f, 0.18f, z), 0.036f), (V(s * 0.3f, 0.3f, z + reach * 0.5f), 0.028f), (V(s * 0.33f, 0.29f, z + reach * 0.55f), 0.03f), (V(s * 0.43f, 0.09f, z + reach), 0.019f), (V(s * 0.49f, 0f, z + reach * 1.15f), 0.006f));
                m.Blob(V(s * 0.315f, 0.3f, z + reach * 0.52f), Vector3.one * 0.032f, Copper, 3, 6);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                m.Bone(V(s * 0.06f, 0.16f, 0.32f), body);
                m.Vine(Horn, 5, 0.032f, 0.003f, V(s * 0.05f, 0.16f, 0.31f), V(s * 0.13f, 0.15f, 0.4f), V(s * 0.1f, 0.14f, 0.5f), V(s * 0.01f, 0.13f, 0.54f));
            }
        }

        // A hood of dead leaves around a light it has eaten
        private static void Wisp(Shape m)
        {
            int body = m.Bone(V(0f, 0.5f, 0f));
            m.Tube(Cloak, 9, (V(0f, 0.4f, -0.02f), 0.16f), (V(0f, 0.52f, -0.02f), 0.15f), (V(0f, 0.63f, 0f), 0.115f), (V(0f, 0.72f, 0.05f), 0.07f), (V(0f, 0.77f, 0.13f), 0.025f), (V(0f, 0.765f, 0.19f), 0f));
            for (int i = 0; i < 9; i++)
                m.Blade(Round(i * 40f, 0.14f, 0.45f), Round(i * 40f + 6f, 0.2f, 0.2f + (i % 3) * 0.05f), Round(i * 40f + 90f, 0.06f, 0f), 0f, Cloak, 0.04f);
            m.Blob(V(0f, 0.56f, 0.075f), V(0.085f, 0.075f, 0.06f), Dark, 4, 8);
            for (int s = -1; s <= 1; s += 2)
                m.Blob(V(s * 0.038f, 0.565f, 0.13f), V(0.017f, 0.026f, 0.012f), Amber, 3, 6, 0f, 0.3f);
            for (int s = -1; s <= 1; s += 2)
            {
                m.Bone(V(s * 0.11f, 0.56f, -0.05f), body);
                m.Blade(V(s * 0.1f, 0.57f, -0.05f), V(s * 0.58f, 0.74f, -0.16f), V(-s * 0.05f, 0.03f, 0.15f), 0.03f, Cloak, 0.05f);
                m.Blade(V(s * 0.1f, 0.53f, -0.06f), V(s * 0.46f, 0.38f, -0.24f), V(s * 0.06f, 0.05f, 0.11f), 0.04f, Cloak, -0.06f);
                m.Vine(Copper, 4, 0.014f, 0.003f, V(s * 0.1f, 0.572f, -0.045f), V(s * 0.34f, 0.675f, -0.095f), V(s * 0.57f, 0.735f, -0.16f));
                m.Blob(V(s * 0.37f, 0.69f, -0.09f), V(0.035f, 0.012f, 0.045f), Teal, 3, 6);
            }
            m.Bone(V(0f, 0.3f, 0f), body);
            for (int i = 0; i < 5; i++)
                m.Vine(Root, 4, 0.014f, 0.003f, Round(i * 72f, 0.05f, 0.34f), Round(i * 72f + 20f, 0.09f, 0.18f), Round(i * 72f + 70f, 0.07f, 0.06f), Round(i * 72f + 100f, 0.1f, -0.05f));
            m.Bone(V(0f, 0.35f, 0.01f), body);
            m.Blob(V(0f, 0.34f, 0.01f), V(0.105f, 0.12f, 0.105f), Amber, 6, 9, 0f, 0.05f);
        }

        // A knot of roots as high as a house, closed around its heart
        private static void Rootmother(Shape m)
        {
            int body = m.Bone(V(0f, 0.6f, 0f));
            for (int i = 0; i < 9; i++)
            {
                // Legs that leave the knot high up and arch to the ground
                float a = i * 40f + 20f;
                m.Vine(i % 3 == 0 ? Root : Bark, 7, 0.3f, 0.05f, Round(a - 40f, 0.5f, 2f), Round(a - 14f, 1.05f, 1.75f - (i % 2) * 0.3f), Round(a, 1.5f, 0.75f), Round(a + 8f, 1.8f, 0.08f), Round(a + 20f, 2.35f, -0.05f));
            }
            for (int i = 0; i < 7; i++)
            {
                // And some that run around it, except over the front
                float a = 62f + i * 11f, tilt = (i - 3) * 0.24f;
                m.Vine(i % 2 == 0 ? Root : Bark, 7, 0.2f, 0.15f, Round(a, 0.95f, 1.5f + i * 0.17f + tilt), Round(a + 60f, 1.1f, 1.45f + i * 0.2f), Round(a + 120f, 1.1f, 1.7f + i * 0.14f - tilt), Round(a + 180f, 1f, 1.5f + i * 0.19f), Round(a + 215f, 0.9f, 1.6f + i * 0.16f));
            }
            m.Blob(V(0f, 2f, -0.3f), V(0.95f, 1.05f, 0.75f), Dark, 7, 12, 0.15f);
            m.Blob(V(0f, 2.9f, -0.15f), V(0.85f, 0.42f, 0.75f), Bark, 5, 11, 0.2f);
            m.Blob(V(-0.45f, 3.12f, -0.15f), V(0.5f, 0.2f, 0.5f), Moss, 4, 10, 0.3f).Blob(V(0.5f, 3.05f, -0.3f), V(0.45f, 0.2f, 0.5f), Moss, 4, 10, 0.3f);
            m.Blob(V(0f, 0.95f, 0.1f), V(0.8f, 0.45f, 0.7f), Bark, 5, 11, 0.2f);
            for (int i = 0; i < 5; i++)
                Mushroom(m, Round(130f + i * 28f, 0.85f, 2.95f - (i % 2) * 0.35f), 0.16f, 0.13f + (i % 3) * 0.04f, Teal);

            m.Bone(V(0f, 2f, 0.3f), body);
            m.Blob(V(0f, 2f, 0.3f), V(0.55f, 0.62f, 0.5f), Amber, 7, 12, 0.1f);

            // Four lids over the heart: left, right, top, bottom
            for (int s = -1; s <= 1; s += 2)
            {
                m.Bone(V(s * 0.78f, 2f, 0.35f), body);
                for (int i = 0; i < 4; i++)
                {
                    float y = 1.5f + i * 0.33f;
                    m.Vine(i % 2 == 0 ? Bark : Root, 6, 0.17f, 0.035f, V(s * 0.85f, 2f + (y - 2f) * 0.8f, 0.3f), V(s * 0.62f, y + 0.05f, 0.78f), V(s * 0.24f, y, 0.98f), V(-s * 0.06f, y - 0.08f, 1.02f));
                }
            }
            for (int s = 1; s >= -1; s -= 2)
            {
                m.Bone(V(0f, 2f + s * 0.72f, 0.4f), body);
                for (int i = 0; i < 4; i++)
                    m.Vine(Root, 6, 0.15f, 0.03f, V(-0.4f + i * 0.27f, 2f + s * 0.82f, 0.35f), V(-0.37f + i * 0.25f, 2f + s * 0.62f, 0.83f), V(-0.2f + i * 0.14f, 2f + s * 0.2f, 1.08f));
            }

            for (int s = -1; s <= 1; s += 2)
            {
                // Arms like fallen trunks that end in a fan of roots
                m.Bone(V(s * 0.95f, 2.7f, 0f), body);
                m.Vine(Bark, 8, 0.3f, 0.2f, V(s * 0.7f, 2.65f, -0.1f), V(s * 1.5f, 3.05f, 0.1f), V(s * 2.1f, 2.3f, 0.5f), V(s * 2.15f, 1.3f, 0.85f));
                for (int i = 0; i < 5; i++)
                    m.Vine(Root, 5, 0.1f, 0.01f, V(s * 2.15f, 1.35f, 0.83f), V(s * (1.95f + i * 0.13f), 0.95f, 0.95f + (i % 2) * 0.2f), V(s * (1.7f + i * 0.24f), 0.5f, 1f + (i % 2) * 0.3f));
                m.Blob(V(s * 1.5f, 3.2f, 0.08f), V(0.36f, 0.14f, 0.28f), Moss, 4, 9, 0.3f);
                for (int i = 0; i < 4; i++)
                    m.Vine(Moss, 4, 0.035f, 0.008f, V(s * (1.3f + i * 0.17f), 2.95f - i * 0.1f, 0.15f), V(s * (1.3f + i * 0.17f), 2.55f - i * 0.15f, 0.18f), V(s * (1.32f + i * 0.17f), 2.3f - i * 0.2f, 0.15f));
            }

            m.Bone(V(0f, 3.1f, -0.1f), body);
            for (int i = 0; i < 7; i++)
            {
                // Crown of bare branches, highest on the sides
                float a = -105f + i * 35f, high = 0.75f + Mathf.Abs(i - 3) * 0.16f;
                Vector3 foot = Round(a, 0.45f, 3.1f) - V(0f, 0f, 0.25f), mid = Round(a + 6f, 0.85f, 3.15f + high * 0.5f) - V(0f, 0f, 0.3f), tip = Round(a - 8f, 1f, 3.15f + high) - V(0f, 0f, 0.35f);
                m.Vine(Root, 6, 0.11f, 0.012f, foot, mid, tip);
                m.Vine(Root, 4, 0.045f, 0.006f, mid, mid + Round(a + 50f, 0.3f, 0.2f), mid + Round(a + 40f, 0.42f, 0.48f));
                if (i % 2 == 0)
                    m.Blob(tip, Vector3.one * 0.055f, Amber, 4, 6);
            }
            for (int s = -1; s <= 1; s += 2)
                m.Blob(V(s * 0.27f, 2.98f, 0.55f), V(0.13f, 0.05f, 0.05f), Amber, 4, 7, 0.2f, 0.2f);
        }

        // All wing. Two horns in front, a long whip behind
        private static void GaleRay(Shape m)
        {
            int body = m.Bone(V(0f, 0.45f, 0f));
            int inL = m.Bone(V(-0.75f, 0.5f, 0f), body), outL = m.Bone(V(-2f, 0.56f, -0.1f), inL), inR = m.Bone(V(0.75f, 0.5f, 0f), body), outR = m.Bone(V(2f, 0.56f, -0.1f), inR);
            // Span, front edge, back edge, height, thickness
            (float x, float front, float back, float y, float thick)[] cuts = { (0f, 1.5f, -1.35f, 0.47f, 0.42f), (0.45f, 1.38f, -1.25f, 0.48f, 0.36f), (0.9f, 1.05f, -1.05f, 0.5f, 0.24f), (1.45f, 0.72f, -0.85f, 0.53f, 0.15f), (2.05f, 0.35f, -0.72f, 0.57f, 0.1f), (2.65f, -0.08f, -0.72f, 0.63f, 0.06f), (3.2f, -0.52f, -0.85f, 0.72f, 0.025f), (3.5f, -0.9f, -0.95f, 0.8f, 0f) };
            for (int s = -1; s <= 1; s += 2)
            {
                int[] of = s < 0 ? new[] { body, body, inL, inL, outL, outL, outL, outL } : new[] { body, body, inR, inR, outR, outR, outR, outR };
                Vector3[][] top = new Vector3[cuts.Length][], under = new Vector3[cuts.Length][];
                for (int r = 0; r < cuts.Length; r++)
                {
                    (float x, float front, float back, float y, float thick) c = cuts[r];
                    Vector3 P(float t, float h) => V(s * c.x, c.y + c.thick * h, Mathf.Lerp(c.front, c.back, t));
                    top[r] = new[] { P(0f, 0f), P(0.12f, 0.5f), P(0.33f, 0.9f), P(0.6f, 0.62f), P(0.84f, 0.2f), P(1f, 0f), P(0.5f, 0.1f) };
                    under[r] = new[] { P(0f, 0f), P(0.15f, -0.35f), P(0.4f, -0.5f), P(0.7f, -0.3f), P(1f, 0f), P(0.5f, 0f) };
                }
                Skin(m, top, 5, Ray, of, 1f);
                Skin(m, under, 4, Belly, of, -1f);
                // Glowing veins along the wing
                for (int i = 0; i < 3; i++)
                {
                    Vector3[] line = new Vector3[4];
                    for (int k = 0; k < 4; k++)
                    {
                        (float x, float front, float back, float y, float thick) c = cuts[k + 2];
                        line[k] = V(s * c.x, c.y + c.thick * (0.84f - i * 0.12f) + 0.012f, Mathf.Lerp(c.front, c.back, 0.3f + i * 0.15f));
                    }
                    for (int k = 0; k < 3; k++)
                    {
                        int from = of[k + 2], to = of[k + 3];
                        m.Tube(Teal, 4, 0f, new[] { from, to }, (line[k], 0.034f - k * 0.007f), (line[k + 1], 0.027f - k * 0.007f));
                    }
                }
                m.bone = body;
                // Horns that curl in front of the mouth
                m.Vine(Ray, 7, 0.13f, 0.035f, V(s * 0.42f, 0.5f, 1.25f), V(s * 0.52f, 0.47f, 1.7f), V(s * 0.4f, 0.36f, 2.05f), V(s * 0.27f, 0.25f, 2.2f));
                m.Blob(V(s * 0.57f, 0.6f, 1.2f), V(0.1f, 0.085f, 0.13f), Dark, 4, 8);
                m.Blob(V(s * 0.615f, 0.61f, 1.235f), V(0.07f, 0.06f, 0.09f), Amber, 4, 8);
                for (int i = 0; i < 4; i++)
                    m.Blob(V(s * (0.33f - i * 0.015f), 0.335f, 0.75f - i * 0.2f), V(0.15f, 0.03f, 0.045f), Dark, 3, 7);
                for (int i = 0; i < 3; i++)
                    m.Blob(V(s * 0.22f, 0.25f, -0.1f - i * 0.28f), V(0.12f, 0.13f, 0.12f), Teal, 4, 8);
            }
            // Ferns and crust on its back, it has been up there for long
            m.Blob(V(0f, 0.84f, 0.15f), V(0.27f, 0.09f, 0.62f), Moss, 4, 10, 0.3f);
            for (int i = 0; i < 6; i++)
                m.Tube(Copper, 5, (V(0f, 0.84f - i * 0.045f, 0.5f - i * 0.25f), 0.07f), (V(0f, 1.08f - i * 0.06f, 0.3f - i * 0.25f), 0f));
            m.Blob(V(0f, 0.43f, 1.47f), V(0.3f, 0.05f, 0.06f), Dark, 3, 9);

            int one = m.Bone(V(0f, 0.5f, -1.3f), body), two = m.Bone(V(0f, 0.5f, -2.1f), one), three = m.Bone(V(0f, 0.5f, -2.9f), two);
            m.Tube(Ray, 6, 0f, new[] { body, one, one, two, two, three, three }, (V(0f, 0.5f, -1.1f), 0.17f), (V(0f, 0.5f, -1.3f), 0.1f), (V(0f, 0.5f, -1.7f), 0.065f), (V(0f, 0.5f, -2.1f), 0.05f), (V(0f, 0.5f, -2.5f), 0.04f), (V(0f, 0.5f, -2.9f), 0.03f), (V(0f, 0.5f, -3.5f), 0.01f));
            for (int i = 0; i < 4; i++)
                m.Blade(V(0f, 0.5f, -3.4f), V(0f, 0.5f, -3.45f) + V(i < 2 ? -0.22f : 0.22f, i % 2 == 0 ? 0.16f : -0.08f, -0.45f), V(0.09f, 0f, 0.02f), 0f, Teal);
        }

        /// <summary>An open sheet over cuts of a wing, for which only the first points are used.</summary>
        private static void Skin(Shape m, Vector3[][] cuts, int last, int color, int[] of, float up)
        {
            for (int i = 0; i < last; i++)
            {
                Vector3[][] strip = new Vector3[cuts.Length][];
                for (int r = 0; r < cuts.Length; r++)
                    strip[r] = new[] { cuts[r][i], cuts[r][i + 1] };
                m.Sheet(strip, color, of, up);
            }
        }
    }
}
