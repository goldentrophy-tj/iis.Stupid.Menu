/*
 * ii's Stupid Menu  Modules/Classes/Shirts/ShirtWearer.cs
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
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Shirts
{
    /// <summary>A shirt and its color. The color is -1 for the color of whoever wears it, or red, green and blue from 0 to 9 in a byte each.</summary>
    public struct ShirtPick : IEquatable<ShirtPick>
    {
        public Shirt shirt;
        public int color;

        public bool Equals(ShirtPick other) => shirt == other.shirt && color == other.color;
    }

    /// <summary>Dresses one gorilla, which is a player or the one on the shirt stand.</summary>
    public sealed class ShirtWearer
    {
        public const int MostTagOffset = 8;

        private sealed class Worn
        {
            public Shirt shirt;
            public int color = -2;
            public readonly List<GameObject> parts = new List<GameObject>();
            public readonly List<(Renderer renderer, Material material, int property, bool lifted)> paints = new List<(Renderer, Material, int, bool)>();
            public readonly List<Renderer> skins = new List<Renderer>();
        }

        /// <summary>The body shape shirts ask for. The game is told through a patch.</summary>
        public static readonly Dictionary<VRRig, GorillaBodyType> Bodies = new Dictionary<VRRig, GorillaBodyType>();

        private static readonly HashSet<VRRig> covered = new HashSet<VRRig>();

        private readonly VRRig rig;
        private readonly Transform[] bones;
        private readonly Renderer skin;
        private readonly VRRigAnchorOverrides holders;
        private readonly List<Worn> worn = new List<Worn>();
        private ShirtPick[] wanted = Array.Empty<ShirtPick>();
        private readonly Transform[] moved = new Transform[3];
        private readonly Vector3[] usedToBe = new Vector3[3];
        private readonly Quaternion[] usedToTurn = new Quaternion[3];
        private Color shownColor;
        private Material shownSkin;
        private bool hidden, gone, sounds;
        private int tagOffset;
        private float tagDepth;

        public GorillaBodyType Body { get; private set; }

        /// <summary>Whether a shirt covers the chest, for mods that draw on the skin.</summary>
        public static bool Covers(VRRig rig) => covered.Count > 0 && covered.Contains(rig);

        /// <summary>The bones are in the order of ShirtPart. Without a rig it only follows the color of the skin.</summary>
        public ShirtWearer(Transform[] bones, Renderer skin, VRRig rig = null)
        {
            this.bones = bones;
            this.skin = skin;
            this.rig = rig;
            if (rig == null)
                return;
            holders = rig.GetComponent<VRRigAnchorOverrides>();
            if (rig.playerText1 != null)
                tagDepth = rig.playerText1.transform.localPosition.z;
        }

        public static ShirtWearer On(VRRig rig)
        {
            Transform[] bones = BonesOf(rig);
            return bones == null ? null : new ShirtWearer(bones, rig.mainSkin, rig);
        }

        public static Transform[] BonesOf(VRRig rig)
        {
            GorillaIK ik = rig.myIk != null ? rig.myIk : rig.GetComponent<GorillaIK>();
            if (ik == null || ik.bodyBone == null || ik.headBone == null)
                return null;
            Transform body = ik.bodyBone.Find("body");
            return new[] { body != null ? body : ik.bodyBone, ik.headBone, ik.leftUpperArm, ik.leftLowerArm, ik.leftHand, ik.rightUpperArm, ik.rightLowerArm, ik.rightHand };
        }

        /// <summary>Two shirts go together when they don't cover the same part.</summary>
        public static bool Fit(Shirt one, Shirt other) => (one.info.parts & other.info.parts) == 0;

        public void Wear(IEnumerable<ShirtPick> picks)
        {
            List<ShirtPick> kept = new List<ShirtPick>();
            foreach (ShirtPick pick in picks)
                if (pick.shirt != null && kept.All(other => other.shirt != pick.shirt))
                    kept.Add(pick);

            Shirt[] before = wanted.Select(pick => pick.shirt).ToArray();
            wanted = kept.ToArray();
            foreach (ShirtPick pick in wanted)
                if (!before.Contains(pick.shirt))
                    pick.shirt.Use(Dress);
            foreach (Shirt shirt in before)
                if (wanted.All(pick => pick.shirt != shirt))
                    shirt.Drop();
            Dress();
        }

        public void SetTagOffset(int offset)
        {
            tagOffset = Mathf.Clamp(offset, 0, MostTagOffset);
            MoveTag();
        }

        private void MoveTag()
        {
            if (rig == null || rig.playerText1 == null)
                return;
            Transform text = rig.playerText1.transform;
            Vector3 position = text.localPosition;
            position.z = tagDepth + (worn.Count > 0 ? tagOffset * 0.02f : 0f);
            text.localPosition = position;
        }

        private void Dress()
        {
            if (gone)
                return;
            for (int i = worn.Count - 1; i >= 0; i--)
                if (wanted.All(pick => pick.shirt != worn[i].shirt))
                {
                    Sound(worn[i].shirt.TakeOff);
                    Undress(worn[i]);
                    worn.RemoveAt(i);
                }

            foreach (ShirtPick pick in wanted)
            {
                if (!pick.shirt.Ready)
                    continue;
                Worn on = worn.Find(other => other.shirt == pick.shirt);
                // What a file covers is only certain once it is open
                if (on == null && worn.All(other => Fit(other.shirt, pick.shirt)))
                {
                    worn.Add(on = PutOn(pick.shirt));
                    Sound(pick.shirt.PutOn);
                }
                if (on != null && on.color != pick.color)
                {
                    on.color = pick.color;
                    Paint(on);
                }
            }
            MoveAnchors();
            MoveTag();
            Shape();
        }

        private void Sound(AudioClip clip)
        {
            if (Shirt.Sounds && rig != null && clip != null)
                AudioSource.PlayClipAtPoint(clip, bones[0].position, 0.25f);
        }

        private Worn PutOn(Shirt shirt)
        {
            Worn on = new Worn { shirt = shirt };
            for (int i = 0; i < bones.Length; i++)
            {
                Transform part = shirt.parts[i];
                if (part == null || bones[i] == null)
                    continue;

                // The copy is made where nothing runs yet, so it wakes up in its place and not in the middle of the map
                GameObject copy = Object.Instantiate(part.gameObject, part.parent);
                copy.name = "iiMenu_Shirt";
                Transform place = copy.transform;
                Vector3 position = place.localPosition, scale = place.localScale;
                Quaternion rotation = place.localRotation;
                copy.SetActive(false);
                place.SetParent(bones[i], false);
                place.SetLocalPositionAndRotation(position, rotation);
                place.localScale = scale;
                on.parts.Add(copy);

                foreach (AudioSource source in copy.GetComponentsInChildren<AudioSource>(true))
                    source.enabled = Shirt.Sounds;
                foreach (ShirtPaint paint in copy.GetComponentsInChildren<ShirtPaint>(true))
                    Prepare(on, paint);
                if (rig != null && rig.isOfflineVRRig)
                    foreach (Renderer renderer in copy.GetComponentsInChildren<Renderer>(true))
                        if (i == (int)ShirtPart.Head)
                            renderer.gameObject.layer = (int)UnityLayer.MirrorOnly;
                copy.SetActive(!hidden);
            }
            return on;
        }

        private void Prepare(Worn on, ShirtPaint paint)
        {
            Renderer renderer = paint.GetComponent<Renderer>();
            if (paint.kind == ShirtPaint.Skin)
            {
                on.skins.Add(renderer);
                renderer.sharedMaterial = skin.sharedMaterial;
                return;
            }

            Material[] materials = renderer.sharedMaterials;
            if (paint.kind != ShirtPaint.Tint)
            {
                Material fur = Fur();
                if (fur == null || materials.Length == 0)
                    return;
                materials[0] = fur;
                fur.color = Color.white;
                on.paints.Add((renderer, fur, paint.kind == ShirtPaint.TintedFur ? Shader.PropertyToID("_BaseColor") : 0, false));
            }
            else
                foreach (int slot in paint.slots.Distinct())
                {
                    if (slot < 0 || slot >= materials.Length || materials[slot] == null)
                        continue;
                    Material material = materials[slot] = new Material(materials[slot]);
                    int property = Shirt.PropertyOf(material.shader, UnityEngine.Rendering.ShaderPropertyType.Color);
                    on.paints.Add((renderer, material, property != 0 ? property : Shader.PropertyToID("_BaseColor"), paint.lifted));
                }
            renderer.sharedMaterials = materials;
        }

        // The chest of the game's own gorilla is the same gray fur that GorillaShirts brings along
        private static Material Fur()
        {
            VRRig local = Core.References.LocalRig;
            Material chest = local == null || local.defaultSkin == null ? null : local.defaultSkin.chestMaterial;
            return chest == null ? null : new Material(chest);
        }

        /// <summary>How the game sets its shader up for a gorilla, without the shared texture a shirt doesn't have.</summary>
        public static string[] SkinKeywords()
        {
            VRRig local = Core.References.LocalRig;
            Material body = local == null || local.bodyRenderer == null ? null : local.bodyRenderer.myDefaultSkinMaterialInstance;
            return body == null
                ? new[] { "_USE_TEXTURE", "_WATER_EFFECT", "_HEIGHT_BASED_WATER_EFFECT" }
                : body.shaderKeywords.Where(word => word != "_USE_TEX_ARRAY_ATLAS" && word != "_GT_BASE_MAP_ATLAS_SLICE_SOURCE__PROPERTY").ToArray();
        }

        public static Color Unpack(int color) =>
            new Color(Mathf.Clamp(color & 255, 0, 9) / 9f, Mathf.Clamp(color >> 8 & 255, 0, 9) / 9f, Mathf.Clamp(color >> 16 & 255, 0, 9) / 9f);

        public static int Pack(Color color) =>
            Mathf.CeilToInt(Mathf.Clamp01(color.r) * 9f) | Mathf.CeilToInt(Mathf.Clamp01(color.g) * 9f) << 8 | Mathf.CeilToInt(Mathf.Clamp01(color.b) * 9f) << 16;

        private Color OwnColor => rig != null ? rig.playerColor : Core.References.LocalRig != null ? Core.References.LocalRig.playerColor : Color.white;

        private void Paint(Worn on)
        {
            Color color = on.color == -1 ? OwnColor : Unpack(on.color);
            Color.RGBToHSV(color, out float hue, out float saturation, out float value);
            Color lifted = Color.HSVToRGB(hue, saturation, Mathf.Clamp01(value * 0.9f + 0.1f));
            foreach (var paint in on.paints)
                if (paint.property != 0)
                    paint.material.SetColor(paint.property, paint.lifted ? lifted : color);
        }

        /// <summary>Call every frame. Follows colors, tags and anything that hides the body.</summary>
        public void Tick()
        {
            if (worn.Count == 0)
                return;

            Color color = OwnColor;
            if (color != shownColor)
            {
                shownColor = color;
                foreach (Worn on in worn)
                    if (on.color == -1)
                        Paint(on);
            }

            if (sounds != Shirt.Sounds)
            {
                sounds = Shirt.Sounds;
                foreach (Worn on in worn)
                    foreach (GameObject part in on.parts)
                        foreach (AudioSource source in part.GetComponentsInChildren<AudioSource>(true))
                            source.enabled = sounds;
            }

            if (skin != null && skin.sharedMaterial != shownSkin)
            {
                shownSkin = skin.sharedMaterial;
                foreach (Worn on in worn)
                    foreach (Renderer renderer in on.skins)
                        renderer.sharedMaterial = shownSkin;
            }

            if (rig == null)
                return;
            bool hide = rig.IsInvisibleToLocalPlayer || skin.forceRenderingOff || !skin.gameObject.activeInHierarchy || rig.bodyRenderer.gameModeBodyType == GorillaBodyType.Invisible
                || rig.bodyRenderer.bodyType == GorillaBodyType.Default && !skin.enabled;
            if (hide != hidden)
            {
                hidden = hide;
                foreach (Worn on in worn)
                    foreach (GameObject part in on.parts)
                        part.SetActive(!hidden);
            }

            Transform badge = moved[(int)ShirtAnchor.BadgeAnchor], at = holders == null ? null : holders.CurrentBadgeTransform;
            if (badge != null && at != null && (at.localPosition != badge.localPosition || at.localRotation != badge.localRotation))
                at.SetLocalPositionAndRotation(badge.localPosition, badge.localRotation);
        }

        // Shirts can be thick, so they say where the name, the badge and the slingshot go
        private void MoveAnchors()
        {
            if (holders == null)
                return;
            for (int i = 0; i < moved.Length; i++)
            {
                Transform best = null;
                foreach (Worn on in worn)
                    if (on.shirt.anchors[i] != null && (best == null || on.shirt.anchors[i].localPosition.z > best.localPosition.z))
                        best = on.shirt.anchors[i];
                if (best == moved[i])
                    continue;

                if (i == (int)ShirtAnchor.BadgeAnchor)
                {
                    moved[i] = best;
                    if (best == null)
                        holders.UpdateBadge();
                    continue;
                }

                Transform holder = i == (int)ShirtAnchor.NameTagAnchor ? holders.nameDefaultAnchor : holders.chestDefaultTransform;
                if (holder == null)
                    continue;
                if (moved[i] == null)
                    (usedToBe[i], usedToTurn[i]) = (holder.localPosition, holder.localRotation);
                moved[i] = best;
                if (best == null)
                    holder.SetLocalPositionAndRotation(usedToBe[i], usedToTurn[i]);
                else
                    holder.SetPositionAndRotation(bones[0].TransformPoint(best.localPosition), bones[0].rotation * best.localRotation);
            }
        }

        private void Shape()
        {
            Body = GorillaBodyType.Default;
            foreach (Worn on in worn)
                if (on.shirt.info.body == (int)GorillaBodyType.Invisible)
                {
                    Body = GorillaBodyType.Invisible;
                    break;
                }
                else if (on.shirt.info.body > (int)Body)
                    Body = (GorillaBodyType)on.shirt.info.body;

            if (rig == null)
                return;
            if (worn.Any(on => on.shirt.info.Has(ShirtPart.Body)))
                covered.Add(rig);
            else
                covered.Remove(rig);
            bool changed = Body == GorillaBodyType.Default ? Bodies.Remove(rig) : !Bodies.TryGetValue(rig, out GorillaBodyType before) || before != Body;
            if (!changed)
                return;
            if (Body != GorillaBodyType.Default)
                Bodies[rig] = Body;
            if (rig.bodyRenderer != null)
                rig.bodyRenderer.Refresh();
        }

        private static void Undress(Worn on)
        {
            foreach (GameObject part in on.parts)
                Object.Destroy(part);
            foreach (var paint in on.paints)
                Object.Destroy(paint.material);
        }

        /// <summary>Takes everything off and leaves the gorilla the way it was.</summary>
        public void Remove()
        {
            Wear(Array.Empty<ShirtPick>());
            gone = true;
        }
    }
}
