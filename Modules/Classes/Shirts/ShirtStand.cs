/*
 * ii's Stupid Menu  Modules/Classes/Shirts/ShirtStand.cs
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

using iiMenu.Modules.Classes.Toys;
using iiMenu.Core;
using System.Collections.Generic;
using UnityEngine;

namespace iiMenu.Modules.Classes.Shirts
{
    /// <summary>A copy of your gorilla on a turning stand that shirts can be tried on before you wear them.</summary>
    public sealed class ShirtStand : MonoBehaviour
    {
        private const float HeadHeight = 1.1f, Turn = 25f;

        private static ShirtStand stand;
        private static Material paint;

        private Transform gorilla;
        private readonly SkinnedMeshRenderer[] skins = new SkinnedMeshRenderer[3];
        private MeshRenderer face;
        private ShirtWearer wearer;
        private Component native;

        public static bool Here => stand != null;

        public static void Show(IEnumerable<ShirtPick> picks)
        {
            if (stand == null)
                stand = Make();
            Vector3 spot = ToyProp.Ahead(0f, 1.3f, out Vector3 forward);
            stand.transform.SetPositionAndRotation(spot, Quaternion.LookRotation(-forward));
            stand.transform.localScale = Vector3.one * ToyPlayer.Scale;
            Dress(picks);
        }

        public static void Dress(IEnumerable<ShirtPick> picks)
        {
            if (stand == null)
                return;
            if (stand.native != null)
                stand.Shape(ShirtMod.Show(stand.native, picks));
            else
                stand.wearer.Wear(picks);
        }

        public static void Hide()
        {
            if (stand == null)
                return;
            stand.wearer?.Remove();
            Destroy(stand.gameObject);
            stand = null;
        }

        private static ShirtStand Make()
        {
            VRRig local = References.LocalRig;
            GameObject root = new GameObject("iiMenu_ShirtStand");
            DontDestroyOnLoad(root);
            ShirtStand made = root.AddComponent<ShirtStand>();
            made.gorilla = new GameObject("Gorilla").transform;
            made.gorilla.SetParent(root.transform, false);
            made.gorilla.localPosition = Vector3.up * HeadHeight;

            Dictionary<Transform, Transform> copies = new Dictionary<Transform, Transform> { [local.transform] = made.gorilla };
            Transform Copy(Transform source)
            {
                if (source == null)
                    return null;
                if (copies.TryGetValue(source, out Transform copy))
                    return copy;
                Transform parent = source.parent == null ? made.gorilla : Copy(source.parent);
                copy = new GameObject(source.name).transform;
                copy.SetParent(parent, false);
                copy.SetLocalPositionAndRotation(source.localPosition, source.localRotation);
                copy.localScale = source.localScale;
                return copies[source] = copy;
            }

            for (int i = 0; i < made.skins.Length; i++)
            {
                SkinnedMeshRenderer source = local.bodyRenderer.GetBody((GorillaBodyType)i);
                if (source == null)
                    continue;
                SkinnedMeshRenderer skin = made.skins[i] = Copy(source.transform).gameObject.AddComponent<SkinnedMeshRenderer>();
                Transform[] bones = source.bones;
                for (int bone = 0; bone < bones.Length; bone++)
                    bones[bone] = Copy(bones[bone]);
                skin.sharedMesh = source.sharedMesh;
                skin.bones = bones;
                skin.rootBone = Copy(source.rootBone);
                skin.localBounds = source.localBounds;
                skin.sharedMaterials = source.sharedMaterials;
                skin.updateWhenOffscreen = true;
            }
            if (local.faceSkin != null && local.faceSkin.TryGetComponent(out MeshFilter shape))
            {
                GameObject copy = Copy(local.faceSkin.transform).gameObject;
                copy.AddComponent<MeshFilter>().sharedMesh = shape.sharedMesh;
                made.face = copy.AddComponent<MeshRenderer>();
                made.face.sharedMaterials = local.faceSkin.sharedMaterials;
            }

            Transform[] parts = ShirtWearer.BonesOf(local);
            for (int i = 0; i < parts.Length; i++)
                parts[i] = Copy(parts[i]);
            TestDummy.Pose(made.gorilla, made.skins[0]);

            if (paint == null)
                paint = new Material(ToyPlayer.UnlitShader) { color = new Color32(58, 60, 66, 255) };
            Mesh disc = new ToyMesh().Tube(Vector3.zero, Vector3.up * 0.04f, 0.32f, 0.3f, Color.white, 32)
                .Tube(Vector3.up * 0.04f, Vector3.up * (HeadHeight - 0.4f), 0.02f, 0.02f, Color.white, 12).Build();
            root.AddComponent<MeshFilter>().sharedMesh = disc;
            root.AddComponent<MeshRenderer>().sharedMaterial = paint;
            OwnedAssets.Track(root, disc);

            if (ShirtMod.Here)
                made.native = ShirtMod.Dress(made.gorilla.gameObject, parts, made.skins[0]);
            else
                made.wearer = new ShirtWearer(parts, made.skins[0]);
            made.Shape(0);
            return made;
        }

        private void Shape(int body)
        {
            for (int i = 0; i < skins.Length; i++)
                if (skins[i] != null)
                    skins[i].enabled = i == body;
            if (face != null)
                face.enabled = body == (int)GorillaBodyType.Default;
        }

        private void Update()
        {
            gorilla.Rotate(0f, Turn * Time.deltaTime, 0f, Space.Self);
            SkinnedMeshRenderer source = References.LocalRig == null ? null : References.LocalRig.mainSkin;
            if (source != null && source.sharedMaterial != skins[0].sharedMaterial)
                skins[0].sharedMaterials = source.sharedMaterials;
            if (wearer == null)
                return;
            wearer.Tick();
            Shape((int)wearer.Body);
        }
    }
}
