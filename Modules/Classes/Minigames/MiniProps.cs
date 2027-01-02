/*
 * ii's Stupid Menu  Modules/Classes/Minigames/MiniProps.cs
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

using iiMenu.Modules.Classes.Minigames.Modes;
using iiMenu.Modules.Classes.Toys;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Minigames
{
    /// <summary>Shows the flags, parts and other things of a mode. Points are measured from the parent.</summary>
    public sealed class MiniProps
    {
        public delegate bool BodyOf(int actor, out Vector3 head, out Quaternion facing, out float scale);

        private const int Across = 10;
        private const float Pole = 1.9f, ClothWide = 0.95f, ClothHigh = 0.6f, Beam = 26f;

        private sealed class Shown
        {
            public GameObject root, beam;
            public MiniThing kind;
            public Color32 color;
            public Mesh cloth;
            public float phase;
        }

        private readonly Transform parent;
        private readonly BodyOf bodyOf;
        private readonly List<Shown> shown = new List<Shown>();
        private readonly Vector3[] points = new Vector3[(Across + 1) * 2];

        public MiniProps(Transform parent, BodyOf bodyOf = null)
        {
            this.parent = parent;
            this.bodyOf = bodyOf;
        }

        public void Update(List<MiniProp> props, int me)
        {
            while (shown.Count > props.Count)
            {
                Remove(shown[shown.Count - 1]);
                shown.RemoveAt(shown.Count - 1);
            }
            for (int i = 0; i < props.Count; i++)
            {
                MiniProp prop = props[i];
                if (i == shown.Count)
                    shown.Add(new Shown());
                Shown look = shown[i];
                if (look.root == null || look.kind != prop.kind || look.color.r != prop.color.r || look.color.g != prop.color.g || look.color.b != prop.color.b)
                {
                    Remove(look);
                    if (!prop.shown)
                        continue;
                    Build(look, prop);
                }
                if (look.root.activeSelf != prop.shown)
                    look.root.SetActive(prop.shown);
                if (prop.shown)
                    Place(look, prop, me);
            }
        }

        private void Place(Shown look, MiniProp prop, int me)
        {
            Transform root = look.root.transform;
            float time = Time.time;
            if (prop.kind == MiniThing.Part || prop.kind == MiniThing.Gun)
            {
                bool part = prop.kind == MiniThing.Part;
                root.localPosition = prop.at + Vector3.up * (0.32f + Mathf.Sin(time * 2f + prop.at.x) * 0.04f);
                root.localRotation = Quaternion.Euler(part ? 70f : 0f, time * 80f, 0f);
                return;
            }
            if (prop.kind == MiniThing.Grave)
            {
                root.localPosition = prop.at;
                root.localRotation = Quaternion.Euler(0f, prop.at.x * 57f, 0f);
                return;
            }

            bool carried = prop.carrier != 0 && bodyOf != null && bodyOf(prop.carrier, out _, out _, out _);
            if (carried)
            {
                bodyOf(prop.carrier, out Vector3 head, out Quaternion facing, out float scale);
                root.SetPositionAndRotation(head + facing * new Vector3(0.12f, -0.62f, -0.24f) * scale, facing * Quaternion.Euler(-14f, 0f, -8f));
                root.localScale = Vector3.one * scale;
            }
            else
            {
                root.localPosition = prop.at;
                root.localRotation = Quaternion.identity;
                root.localScale = Vector3.one;
            }
            bool beam = prop.carrier != me || me == 0;
            if (look.beam.activeSelf != beam)
                look.beam.SetActive(beam);
            if (beam)
                look.beam.transform.rotation = Quaternion.identity;
            if ((root.position - ToyPlayer.Camera.position).sqrMagnitude > 2500f)
                return;
            look.phase += Time.deltaTime * (carried ? 9f : 4f);
            for (int i = 0; i <= Across; i++)
            {
                float along = (float)i / Across, wave = Mathf.Sin(look.phase - along * 7f) * 0.09f * along, sag = along * along * (carried ? 0.03f : 0.09f);
                points[i * 2] = new Vector3(along * ClothWide, Pole - 0.04f - sag, wave);
                points[i * 2 + 1] = new Vector3(along * ClothWide, Pole - 0.04f - ClothHigh - sag, wave * 1.15f);
            }
            look.cloth.SetVertices(points);
        }

        private void Build(Shown look, MiniProp prop)
        {
            look.kind = prop.kind;
            look.color = prop.color;
            switch (prop.kind)
            {
                case MiniThing.Gun:
                    look.root = new GameObject("Gun");
                    look.root.transform.SetParent(parent, false);
                    ToyHolder.MakeModel(ToyArsenal.All[MiniWeapons.IndexOf(MiniArms.Pistol)], out GameObject model, out _, out _);
                    model.transform.SetParent(look.root.transform, false);
                    model.transform.localPosition = Vector3.back * 0.1f;
                    model.transform.localScale = Vector3.one * 1.3f;
                    return;
                case MiniThing.Part:
                    ToyMesh gear = new ToyMesh();
                    Color32 dark = Color32.Lerp(prop.color, new Color32(40, 36, 30, 255), 0.5f);
                    gear.Tube(Vector3.down * 0.025f, Vector3.up * 0.025f, 0.1f, 0.1f, prop.color, 16).Tube(Vector3.down * 0.03f, Vector3.up * 0.03f, 0.045f, 0.045f, dark, 10);
                    for (int i = 0; i < 8; i++)
                        gear.At(Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * 0.11f, new Vector3(0f, i * 45f, 0f)).Box(Vector3.zero, new Vector3(0.04f, 0.045f, 0.05f), prop.color);
                    look.root = gear.At(Vector3.zero).Make("Part", parent);
                    return;
                case MiniThing.Grave:
                    Color32 moss = Color32.Lerp(prop.color, new Color32(60, 90, 60, 255), 0.5f);
                    look.root = new ToyMesh().Box(new Vector3(0f, 0.05f, 0f), new Vector3(0.5f, 0.1f, 0.26f), moss).Box(new Vector3(0f, 0.3f, 0f), new Vector3(0.36f, 0.42f, 0.11f), prop.color)
                        .Tube(new Vector3(0f, 0.51f, -0.055f), new Vector3(0f, 0.51f, 0.055f), 0.18f, 0.18f, prop.color, 20).Box(new Vector3(0f, 0.42f, 0f), new Vector3(0.035f, 0.2f, 0.13f), moss).Box(new Vector3(0f, 0.45f, 0f), new Vector3(0.12f, 0.035f, 0.13f), moss).Make("Grave", parent);
                    return;
            }

            look.root = new ToyMesh().Tube(Vector3.zero, Vector3.up * Pole, 0.024f, 0.018f, new Color32(132, 88, 52, 255), 10).Ball(Vector3.up * (Pole + 0.03f), Vector3.one * 0.045f, new Color32(230, 184, 74, 255)).Make("Flag", parent);
            look.cloth = new Mesh { name = "iiMenu_MinigameFlag" };
            look.cloth.MarkDynamic();
            Vector2[] uvs = new Vector2[points.Length];
            int[] triangles = new int[Across * 6];
            for (int i = 0; i <= Across; i++)
            {
                uvs[i * 2] = uvs[i * 2 + 1] = ToyKit.Shade(prop.color, i % 4 < 2 ? 1f : 0.86f);
                if (i == Across)
                    continue;
                int at = i * 6, corner = i * 2;
                (triangles[at], triangles[at + 1], triangles[at + 2], triangles[at + 3], triangles[at + 4], triangles[at + 5]) = (corner, corner + 2, corner + 1, corner + 1, corner + 2, corner + 3);
            }
            look.cloth.SetVertices(points);
            look.cloth.SetUVs(0, uvs);
            look.cloth.SetTriangles(triangles, 0);
            look.cloth.bounds = new Bounds(new Vector3(0.5f, Pole - 0.4f, 0f), new Vector3(1.2f, 1f, 0.5f));
            GameObject cloth = new GameObject("Cloth");
            cloth.transform.SetParent(look.root.transform, false);
            cloth.AddComponent<MeshFilter>().sharedMesh = look.cloth;
            MeshRenderer renderer = cloth.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = ToyKit.Solid;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            look.beam = new ToyMesh().Tube(Vector3.up * (Pole + 0.4f), Vector3.up * Beam, 0.035f, 0.035f, prop.color, 6, true).Make("Beam", look.root.transform);
        }

        private static void Remove(Shown look)
        {
            if (look.root != null)
                Object.Destroy(look.root);
            if (look.cloth != null)
                Object.Destroy(look.cloth);
            look.root = look.beam = null;
            look.cloth = null;
        }

        public void Remove()
        {
            foreach (Shown look in shown)
                Remove(look);
            shown.Clear();
        }
    }

    /// <summary>The two bases you planted for Capture the Flag on the map, shown while your lobby waits for it.</summary>
    public static class MiniBases
    {
        private static readonly List<MiniProp> props = new List<MiniProp>();
        private static MiniProps view;

        public static void Plant(int team)
        {
            if (!ToyPlayer.Ready)
                return;
            if (!Physics.Raycast(ToyPlayer.Head, Vector3.down, out RaycastHit ground, 4f * Mathf.Max(1f, ToyPlayer.Scale), ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
            {
                ToyPlayer.Error("Stand on the ground first.");
                return;
            }
            MiniCaptureTheFlag.Planted[team] = ground.point;
            ToyWorld.Play("thud", ground.point, 0.7f, 1f, null);
        }

        public static void Clear() => MiniCaptureTheFlag.Planted[0] = MiniCaptureTheFlag.Planted[1] = null;

        public static void Update(bool wanted)
        {
            wanted &= MiniCaptureTheFlag.Planted[0].HasValue || MiniCaptureTheFlag.Planted[1].HasValue;
            if (!wanted)
            {
                view?.Remove();
                view = null;
                return;
            }
            view ??= new MiniProps(ToyWorld.Root);
            props.Clear();
            for (int i = 0; i < 2; i++)
                props.Add(new MiniProp { kind = MiniThing.Flag, shown = MiniCaptureTheFlag.Planted[i].HasValue, at = MiniCaptureTheFlag.Planted[i] ?? Vector3.zero, color = MiniCaptureTheFlag.ColorOf(i + 1) });
            view.Update(props, 0);
            ToyKit.Flush();
        }
    }
}