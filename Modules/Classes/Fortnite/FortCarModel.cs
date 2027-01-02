/*
 * ii's Stupid Menu  Modules/Classes/Fortnite/FortCarModel.cs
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
using UnityEngine;
using UnityEngine.Rendering;

namespace iiMenu.Modules.Classes.Fortnite
{
    /// <summary>The real model of a car with its wheels and its lights. Its bones are the body, the four wheels and the steering wheel.</summary>
    public sealed class FortCarModel
    {
        private const int Bones = 6, Steering = 5;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static Material pane;
        private static Material[] lights = new Material[FortCarKind.All.Length];
        private static MaterialPropertyBlock block;

        private readonly Transform[] parts = new Transform[Bones];
        private readonly Vector3[] rest = new Vector3[Bones];
        private readonly Quaternion[] turned = new Quaternion[Bones];
        private SkinnedMeshRenderer shown;
        private Material[] lit, unlit;
        private float head = -1f, tail = -1f;

        public Transform Wheel(int i) => parts[i + 1];

        public FortCarModel(int kind, Transform car)
        {
            FortCarKind spec = FortCarKind.All[kind];
            for (int i = 0; i < Bones; i++)
            {
                parts[i] = new GameObject("Part").transform;
                parts[i].SetParent(car, false);
                parts[i].localScale = Vector3.one * spec.size;
                turned[i] = Quaternion.identity;
                rest[i] = i > 0 && i < Steering ? spec.Hub(i - 1) : Vector3.zero;
            }
            FortAssets.Model($"Car/{spec.file}.fnm", model =>
            {
                if (car != null)
                    Fill(model, kind, spec, car);
            });
        }

        private void Fill(FortModel model, int kind, FortCarKind spec, Transform car)
        {
            if (model.mesh.bindposes.Length == 0)
            {
                Matrix4x4[] poses = new Matrix4x4[Bones];
                for (int i = 0; i < Bones; i++)
                    poses[i] = Matrix4x4.TRS(model.bones[i].position, model.bones[i].rotation, Vector3.one).inverse;
                BoneWeight[] weights = new BoneWeight[model.boneOf.Length];
                for (int i = 0; i < weights.Length; i++)
                    weights[i] = new BoneWeight { boneIndex0 = model.boneOf[i], weight0 = 1f };
                model.mesh.boneWeights = weights;
                model.mesh.bindposes = poses;
            }
            for (int i = 0; i < Bones; i++)
            {
                parts[i].localPosition = rest[i] = model.bones[i].position * spec.size;
                parts[i].localRotation = turned[i] = model.bones[i].rotation;
            }

            if (pane == null)
            {
                pane = ToyKit.Blended(Texture2D.whiteTexture, false);
                pane.color = new Color32(150, 185, 200, 45);
            }
            if (lights[kind] == null)
                lights[kind] = ToyKit.Blended(FortAssets.Picture($"Car/{spec.file}_lights.jpg"), true);
            // The last three are always the glass, the head lights and the tail lights
            lit = (Material[])model.materials.Clone();
            int last = lit.Length;
            lit[last - 3] = pane;
            lit[last - 2] = lit[last - 1] = lights[kind];
            unlit = lit[..(last - 2)];
            // Only the graphics card needs the picture. One that is still downloading has no size yet
            if (lit[0].mainTexture is Texture2D picture && picture.isReadable && picture.width > 2)
                picture.Apply(false, true);

            GameObject look = new GameObject("Look") { layer = ToyPlayer.PropLayer };
            look.transform.SetParent(car, false);
            shown = look.AddComponent<SkinnedMeshRenderer>();
            shown.sharedMesh = model.mesh;
            shown.bones = parts;
            shown.rootBone = parts[0];
            shown.sharedMaterials = unlit;
            shown.localBounds = model.mesh.bounds;
            shown.quality = SkinQuality.Bone1;
            shown.shadowCastingMode = ShadowCastingMode.Off;
            head = tail = -1f;
        }

        public void Move(FortCarDrive drive)
        {
            for (int i = 0; i < 4; i++)
            {
                parts[i + 1].localPosition = rest[i + 1] + Vector3.up * Mathf.Min(drive.drop[i], FortCarDrive.Bump);
                parts[i + 1].localRotation = Quaternion.Euler(0f, i < 2 ? drive.steer : 0f, 0f) * Quaternion.Euler(drive.spin[i], 0f, 0f);
            }
            parts[Steering].localRotation = turned[Steering] * Quaternion.Euler(0f, 0f, -drive.steer * 4f);
        }

        /// <summary>How bright the lights in front and behind are, from 0 to 1.</summary>
        public void Light(float front, float back)
        {
            if (shown == null || front == head && back == tail)
                return;
            head = front;
            tail = back;
            // Parts without a material are not drawn
            bool on = front > 0f || back > 0f;
            shown.sharedMaterials = on ? lit : unlit;
            if (!on)
                return;
            block ??= new MaterialPropertyBlock();
            int last = lit.Length;
            block.SetColor(BaseColor, new Color(front, front, front, 1f));
            shown.SetPropertyBlock(block, last - 2);
            block.SetColor(BaseColor, new Color(back, back, back, 1f));
            shown.SetPropertyBlock(block, last - 1);
        }
    }
}
