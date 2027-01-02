/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/VbMobModels.cs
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

using iiMenu.Modules.Classes.Minecraft.Mobs;
using iiMenu.Modules.Classes.Toys;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using MenuAssets = iiMenu.Libraries.Core.Assets;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Minecraft.Play
{
    /// <summary>Falls lies down on its side, Stays does nothing, Pops gets small at once.</summary>
    internal enum VbMobEnd { Falls, Stays, Pops }

    /// <summary>How one creature looks. Each has its own in the Mobs folder.</summary>
    internal sealed class VbMobLook
    {
        public Action<VbMobModels.Shape> build;
        public Action<VbMobModel> pose;
        /// <summary>The size of the body you can hit, in metres. Side is how far its side is from its middle, so it does not sink in when it falls.</summary>
        public float radius, height, side;
        public bool flies;
        public VbMobEnd end;
        /// <summary>Names of pictures in the mobs folder. What is on the eyes one glows over the skin.</summary>
        public string skin, eyes;
        /// <summary>As bright as its picture, in any light.</summary>
        public bool bright;
        /// <summary>Two looks on the same bones: one it can wear instead of this one, and one that is drawn over it.</summary>
        public VbMobLook other, over;
        /// <summary>Glows through whatever is behind it. The whole picture is one pattern that can be moved over the boxes.</summary>
        public bool shine;
        /// <summary>As see-through as its picture.</summary>
        public bool blend;
        /// <summary>A picture 16 pixels high that goes under the skin, for what it holds.</summary>
        public string held;
        /// <summary>A picture that is painted over the skin.</summary>
        public string coat;
        /// <summary>The size of the skin the boxes are measured on. The picture can be finer or longer.</summary>
        public int wide = 64, tall = 64;
        /// <summary>How many times bigger it is than its model pixels.</summary>
        public float size = 1f;
        /// <summary>Its color until the skin is there.</summary>
        public Color32 plain;
    }

    /// <summary>One creature you can see: one mesh on a few bones that are moved by sines.</summary>
    public sealed class VbMobModel
    {
        internal readonly VbMobKind kind;
        internal readonly VbMobLook look;
        internal readonly Transform root;
        internal readonly Transform[] bones;
        internal readonly Vector3[] rest;
        internal readonly SkinnedMeshRenderer skin, over;
        private float pitch, bank, lastFacing;
        private readonly bool lives;
        private Color light;
        /// <summary>Worn instead of its skin while it is there.</summary>
        internal Texture2D bleached;

        // For the poses. Hurt goes from 1 to 0 after a hit, rise is how fast it goes up, blend is free to use and starts at 0
        internal VbMobPose pose;
        internal float poseTime, stride, speed, pace, breathe, clock, delta, health, hurt, rise, blend;
        internal Vector3[] path;
        /// <summary>VbMob.Marks. Babies are half as big, but their heads are not.</summary>
        internal int marks;
        private float size = 1f;

        internal VbMobModel(VbMobKind kind, Transform root, Transform[] bones, Vector3[] rest, SkinnedMeshRenderer skin, SkinnedMeshRenderer over)
        {
            this.kind = kind;
            this.root = root;
            this.bones = bones;
            this.rest = rest;
            this.skin = skin;
            this.over = over;
            look = VbMobModels.Looks[(int)kind];
            lives = VbMobSort.All[(int)kind].side != VbMobSide.Thing;
        }

        internal void Reset()
        {
            stride = pitch = bank = blend = hurt = 0f;
            path = null;
            light = Color.clear;
            bleached = null;
            Wear(false);
            if (over != null)
                over.enabled = false;
            root.localScale = Vector3.one;
            size = 1f;
            marks = 0;
            for (int i = 0; i < bones.Length; i++)
            {
                bones[i].localPosition = rest[i];
                bones[i].localRotation = Quaternion.identity;
                bones[i].localScale = Vector3.one;
            }
        }

        internal void Turn(int bone, float x, float y = 0f, float z = 0f) => bones[bone].localRotation = Quaternion.Euler(x, y, z);
        internal void Shift(int bone, float x, float y, float z = 0f) => bones[bone].localPosition = rest[bone] + new Vector3(x, y, z);
        /// <summary>Changes between its own look and the other one.</summary>
        internal void Wear(bool other) => VbMobModels.Wear(skin, other ? look.other : look);
        internal static float Ease(float t) => Mathf.Clamp01(t) * Mathf.Clamp01(t) * (3f - 2f * Mathf.Clamp01(t));
        /// <summary>How many degrees a leg is swung, wide when it runs and when it is hit. Other is for the legs that go the other way.</summary>
        internal float Leg(bool other) => Mathf.Cos(stride * 5.3f) * (other ? -70f : 70f) * Mathf.Clamp01(speed * 0.5f + hurt * 0.7f);

        internal void Draw(Vector3 at, float facing, Vector3 way, float speed, VbMobPose pose, float poseTime, float health, bool flash, float delta, float clock)
        {
            bool climbs = pose == VbMobPose.Climb;
            float soft = 1f - Mathf.Exp(-7f * delta), wantPitch = climbs ? -88f : 0f, wantBank = 0f;
            if (look.flies && pose != VbMobPose.Tired && pose != VbMobPose.Dying)
            {
                wantPitch = Mathf.Clamp(-Mathf.Atan2(way.y, Mathf.Max(speed, 1f)) * Mathf.Rad2Deg, -50f, 50f);
                wantBank = delta > 0f ? Mathf.Clamp(-Mathf.DeltaAngle(lastFacing, facing) / delta * 0.35f, -40f, 40f) : 0f;
            }
            lastFacing = facing;
            pitch = Mathf.Lerp(pitch, wantPitch, soft);
            bank = Mathf.Lerp(bank, wantBank, soft * 0.5f);
            root.SetPositionAndRotation(at, Quaternion.Euler(pitch, facing, bank));
            float wanted = VbMob.Scale(kind, marks);
            if (wanted != size)
            {
                size = wanted;
                root.localScale = Vector3.one * size;
                bones[1].localScale = Vector3.one / size;
            }
            hurt = flash ? 1f : Mathf.Max(0f, hurt - delta * 3f);
            if (!skin.isVisible && pose != VbMobPose.Dying)
                return;

            stride += Mathf.Max(speed, climbs ? 2f : hurt * 2f) * delta;
            pace = Mathf.Clamp01(speed / 0.6f);
            breathe = Mathf.Sin(clock * 1.8f);
            rise = way.y;
            this.speed = speed;
            this.pose = pose;
            this.poseTime = poseTime;
            this.health = health;
            this.delta = delta;
            this.clock = clock;
            look.pose?.Invoke(this);
            Color there = look.bright ? Color.white : VbMesh.LightAt(at + Vector3.up * (look.height * size * 0.5f));
            light = light.a == 0f ? there : Color.Lerp(light, there, 1f - Mathf.Exp(-10f * delta));
            VbMobModels.Paint(this, lives && (flash || pose == VbMobPose.Dying) ? light * VbMobModels.Red : light);

            if (pose != VbMobPose.Dying)
                return;
            if (look.end == VbMobEnd.Falls)
            {
                float over = Ease(poseTime * 3f) * 90f;
                root.SetPositionAndRotation(at + Vector3.up * (look.side * Mathf.Sin(over * Mathf.Deg2Rad)), Quaternion.Euler(0f, facing, over));
            }
            else if (look.end == VbMobEnd.Pops)
                root.localScale = Vector3.one * size * Mathf.Max(0.001f, 1f - Ease(poseTime * 5f));
        }
    }

    /// <summary>Builds the creatures out of boxes with a skin around them and keeps the ones nobody sees for later.</summary>
    public static partial class VbMobModels
    {
        /// <summary>A model pixel in metres. A block is 16 of them.</summary>
        internal const float Pixel = VbWorld.Cell / 16f;
        private const string Folder = "Images/Mods/Minecraft/mobs";

        internal static readonly VbMobLook[] Looks =
        {
            VbCow.Look, VbChicken.Look, VbPig.Look, VbZombie.Look, VbSkeleton.Look, VbCreeper.Look, VbSpider.Look, VbPhantom.Look,
            VbWither.Look, VbEnderDragon.Look, VbArrow.Look, VbWitherSkull.Look, VbFangs.Look, VbThrown.Look, VbVillager.Look, VbWolf.Look, VbSheep.Look,
            VbBlaze.Look, VbGhast.Look, VbPiglin.Look, VbMagmaCube.Look, VbWitherSkeleton.Look, VbFireball.Look, VbEnderman.Look, VbEndCrystal.Look, VbEnderEye.Look,
            VbSnowGolem.Look, VbIronGolem.Look, VbCat.Look, VbSlime.Look
        };
        private static readonly Dictionary<VbMobKind, Stack<VbMobModel>> spare = new Dictionary<VbMobKind, Stack<VbMobModel>>();
        private static readonly Dictionary<VbMobLook, Shape> shapes = new Dictionary<VbMobLook, Shape>();
        private static Transform holder;
        private static MaterialPropertyBlock paint;
        private static int baseColor, baseMap;
        internal static readonly Color Red = new Color(3.64f, 0.214f, 0.147f);

        /// <summary>The light where it is, in linear colors. What glows is a second material, which keeps its own.</summary>
        internal static void Paint(VbMobModel model, Color light)
        {
            if (paint == null)
            {
                paint = new MaterialPropertyBlock();
                baseColor = Shader.PropertyToID("_BaseColor");
                baseMap = Shader.PropertyToID("_BaseMap");
            }
            paint.Clear();
            paint.SetVector(baseColor, light);
            if (model.over != null && model.over.enabled && !model.look.over.shine)
                model.over.SetPropertyBlock(paint, 0);
            if (model.bleached != null)
                paint.SetTexture(baseMap, model.bleached);
            model.skin.SetPropertyBlock(paint, 0);
        }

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
                shape.Free();
            shapes.Clear();
            spare.Clear();
            if (holder != null)
                Object.Destroy(holder.gameObject);
            holder = null;
        }

        /// <summary>Puts on the skins that were still on their way.</summary>
        internal static void Dress()
        {
            foreach (Shape shape in shapes.Values)
                shape.Dress();
        }

        /// <summary>The pixels of a picture from the mobs folder, null while it is not there yet. Read again each time, so an edited one shows.</summary>
        private static Color32[] Picture(string name, out int wide, out int tall)
        {
            string file = $"{Folder}/{name}.png", url = $"{PluginInfo.ServerResourcePath}/{file}";
            Texture2D picture = MenuAssets.LoadTextureFromURL(url, file);
            wide = tall = 0;
            if (!MenuAssets.IsTextureReady(url))
                return null;
            wide = picture.width;
            tall = picture.height;
            Color32[] colors = picture.GetPixels32();
            MenuAssets.textureUrlDictionary.Remove(url);
            MenuAssets.textureFileDirectory.Remove(file);
            Object.Destroy(picture);
            return colors;
        }

        private static Shape ShapeOf(VbMobLook look, VbMobKind kind)
        {
            if (!shapes.TryGetValue(look, out Shape shape))
            {
                shapes[look] = shape = new Shape(look);
                look.build(shape);
                shape.Finish(kind);
            }
            return shape;
        }

        internal static void Wear(SkinnedMeshRenderer skin, VbMobLook look)
        {
            Shape shape = ShapeOf(look, default);
            if (skin.sharedMaterial == shape.material)
                return;
            skin.sharedMesh = shape.mesh;
            skin.sharedMaterials = shape.materials;
        }

        private static VbMobModel Make(VbMobKind kind)
        {
            VbMobLook look = Looks[(int)kind];
            Shape shape = ShapeOf(look, kind);
            GameObject made = new GameObject(kind.ToString());
            made.transform.SetParent(holder, false);
            Transform[] bones = new Transform[shape.joints.Count];
            Vector3[] rest = new Vector3[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                (Vector3 at, int parent, string name) = shape.joints[i];
                bones[i] = new GameObject(name ?? "b" + i).transform;
                bones[i].SetParent(parent < 0 ? made.transform : bones[parent], false);
                bones[i].localPosition = rest[i] = parent < 0 ? at : at - shape.joints[parent].at;
            }
            SkinnedMeshRenderer skin = Skin(made, shape, bones), over = null;
            if (look.other != null)
                ShapeOf(look.other, kind);
            if (look.over != null)
            {
                GameObject more = new GameObject("over");
                more.transform.SetParent(made.transform, false);
                over = Skin(more, ShapeOf(look.over, kind), bones);
                over.enabled = false;
            }
            return new VbMobModel(kind, made.transform, bones, rest, skin, over);
        }

        private static SkinnedMeshRenderer Skin(GameObject on, Shape shape, Transform[] bones)
        {
            SkinnedMeshRenderer skin = on.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh = shape.mesh;
            skin.bones = bones;
            skin.rootBone = on.transform;
            skin.sharedMaterials = shape.materials;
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
            return skin;
        }

        internal sealed partial class Shape
        {
            /// <summary>One side of a box: where it is on the skin in skin pixels and where its top left corner is on the creature.</summary>
            private struct Face
            {
                public int u, v, wide, tall, bone;
                public Vector3 corner, right, down, deep;
                public float shade;
                public bool over;
            }

            public readonly VbMobLook look;
            public readonly List<(Vector3 at, int parent, string name)> joints = new List<(Vector3, int, string)>();
            private readonly List<Face> faces = new List<Face>();
            // Only used while a mesh is cut, so all of them share these
            private static readonly List<Vector3> vertices = new List<Vector3>();
            private static readonly List<Vector2> uvs = new List<Vector2>();
            private static readonly List<BoneWeight> weights = new List<BoneWeight>();
            private static readonly List<int> triangles = new List<int>();
            private Color32[] pixels, shown;
            private int wide, tall;
            private bool dressed, holds, coated, glows;
            private Texture2D cloth, eyes;
            public Mesh mesh;
            public Material material;
            public Material[] materials;
            public int bone;

            public Shape(VbMobLook look) => this.look = look;

            public int Bone(Vector3 at, int parent = -1, string name = null)
            {
                joints.Add((at, parent, name));
                return bone = joints.Count - 1;
            }

            /// <summary>A bone at a place in model pixels: x to its right, y up from the ground, z to the front.</summary>
            public int Bone(string name, float x, float y, float z, int parent = -1) => Bone(new Vector3(x, y, z) * (Pixel * look.size), parent, name);

            /// <summary>
            /// A box on the last bone, in model pixels from its lowest corner, unwrapped with the top left of its cross at u, v.
            /// Grow makes it fatter without more skin, for second layers. Mirror flips the skin. Turn turns the box around its own middle.
            /// Held says how the part is mostly held, which is only for its shading. Inside is for boxes that you look into.
            /// </summary>
            public void Box(int u, int v, Vector3 from, Vector3 size, float grow = 0f, bool mirror = false, Vector3 turn = default, Vector3 held = default, bool inside = false)
            {
                int w = (int)size.x, h = (int)size.y, d = (int)size.z;
                Vector3 middle = from + size * 0.5f, half = size * 0.5f + Vector3.one * grow;
                Quaternion turned = Quaternion.Euler(turn), lies = Quaternion.Euler(held) * turned;
                // Right, front, left, back, top, bottom
                for (int i = 0; i < 6; i++)
                {
                    Vector3 normal = i == 0 ? Vector3.right : i == 1 ? Vector3.forward : i == 2 ? Vector3.left : i == 3 ? Vector3.back : i == 4 ? Vector3.up : Vector3.down;
                    Vector3 down = i < 4 ? Vector3.down : Vector3.forward, right = i == 0 ? Vector3.forward : i == 2 ? Vector3.back : i == 3 ? Vector3.right : Vector3.left;
                    // A flat box has the same side twice
                    if (i == 2 && w == 0 || i == 3 && d == 0 || i == 5 && h == 0)
                        continue;
                    Face face = new Face
                    {
                        u = u + (i == 0 ? 0 : i == 1 || i == 4 ? d : i == 3 ? d + w + d : d + w), v = i < 4 ? v + d : v,
                        wide = i == 0 || i == 2 ? d : w, tall = i < 4 ? h : d, bone = bone, over = grow > 0f
                    };
                    if (face.wide == 0 || face.tall == 0)
                        continue;
                    Vector3 corner = normal - right - down;
                    if (mirror)
                    {
                        corner.x = -corner.x;
                        right.x = -right.x;
                        normal.x = -normal.x;
                    }
                    face.corner = (middle + turned * Vector3.Scale(corner, half)) * (Pixel * look.size);
                    face.right = turned * Vector3.Scale(right, half) * (2f * Pixel * look.size);
                    face.down = turned * Vector3.Scale(down, half) * (2f * Pixel * look.size);
                    normal = lies * (inside ? -normal : normal);
                    face.shade = normal.x * normal.x * 0.62f + normal.y * normal.y * (normal.y > 0f ? 1f : 0.5f) + normal.z * normal.z * 0.8f;
                    faces.Add(face);
                }
            }

            /// <summary>Four legs on bones of their own: front right, front left, back right, back left. X, front and back are their middles and up is where they start.</summary>
            public void Legs(int u, int v, float x, float front, float back, Vector3 size, float up = 0f, float grow = 0f, int parent = -1)
            {
                for (int i = 0; i < 4; i++, x = -x)
                {
                    float z = i < 2 ? front : back;
                    Bone((i < 2 ? "front " : "back ") + (x > 0f ? "right leg" : "left leg"), x, up + size.y, z, parent);
                    Box(u, v, new Vector3(x - size.x * 0.5f, up, z - size.z * 0.5f), size, grow);
                }
            }

            /// <summary>A flat picture with a thickness, cut out of the held picture. Corner is the top left, right and down are one pixel of it, all in model pixels.</summary>
            public void Held(int u, int size, Vector3 corner, Vector3 right, Vector3 down, float thick)
            {
                Vector3 deep = Vector3.Cross(right, down).normalized * (thick * Pixel);
                Face face = new Face { u = u, v = look.tall, wide = size, tall = size, bone = bone, over = true, shade = 0.85f, right = right * (size * Pixel), down = down * (size * Pixel), corner = corner * Pixel + deep * 0.5f };
                faces.Add(face);
                face.corner -= deep;
                face.deep = deep;
                faces.Add(face);
            }

            public void Finish(VbMobKind kind)
            {
                mesh = new Mesh { name = "iiMenu_Root" + kind };
                wide = look.wide;
                tall = look.tall;
                pixels = new Color32[wide * tall];
                for (int i = 0; i < pixels.Length; i++)
                    pixels[i] = look.plain;
                cloth = new Texture2D(wide, tall, TextureFormat.RGBA32, false) { name = "iiMenu_Vb" + kind, wrapMode = look.shine ? TextureWrapMode.Repeat : TextureWrapMode.Clamp, filterMode = FilterMode.Point };
                material = new Material(ToyPlayer.UnlitShader) { name = "iiMenu_Vb" + kind, color = UnityEngine.Color.white, mainTexture = cloth };
                material.SetFloat("_Cull", 0f);
                if (look.shine)
                    Shine(material);
                if (look.blend)
                    Blend(material);
                materials = new[] { material };
                if (look.eyes != null)
                {
                    eyes = new Texture2D(1, 1, TextureFormat.RGBA32, false) { name = "iiMenu_VbEyes" + kind, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point };
                    eyes.SetPixels32(new[] { new Color32(0, 0, 0, 255) });
                    eyes.Apply(false);
                    Material shine = new Material(material) { name = "iiMenu_VbEyes" + kind, mainTexture = eyes };
                    Shine(shine);
                    materials = new[] { material, shine };
                }
                Dress();
                if (!dressed)
                {
                    Cut();
                    Tint();
                }
            }

            private static void Shine(Material material)
            {
                material.SetFloat("_DstBlend", (float)BlendMode.One);
                material.SetFloat("_ZWrite", 0f);
                material.renderQueue = (int)RenderQueue.Transparent;
            }

            private static void Blend(Material material)
            {
                material.SetFloat("_Surface", 1f);
                material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_ZWrite", 0f);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.renderQueue = (int)RenderQueue.Transparent;
            }

            public void Free()
            {
                Object.Destroy(mesh);
                if (cloth == null)
                    return;
                Object.Destroy(cloth);
                Object.Destroy(eyes);
                foreach (Material one in materials)
                    Object.Destroy(one);
            }

            public void Dress()
            {
                bool change = false;
                if (look.skin != null && !dressed && Picture(look.skin, out int w, out int t) is Color32[] skin)
                {
                    pixels = skin;
                    wide = w;
                    tall = t;
                    change = dressed = true;
                    if (look.held != null)
                        Deepen();
                }
                if (look.held != null && dressed && !holds && Picture(look.held, out w, out t) is Color32[] item)
                {
                    int top = look.tall * wide / look.wide, rows = 16 * wide / look.wide;
                    for (int y = 0; y < rows; y++)
                        for (int x = 0; x < wide; x++)
                            pixels[(tall - 1 - top - y) * wide + x] = item[(t - 1 - y * t / rows) * w + x * w / wide];
                    change = holds = true;
                }
                if (look.coat != null && dressed && !coated && Picture(look.coat, out w, out t) is Color32[] coat)
                {
                    for (int y = 0; y < tall; y++)
                        for (int x = 0; x < wide; x++)
                            if (coat[y * t / tall * w + x * w / wide] is Color32 color && color.a > 25)
                                pixels[y * wide + x] = color;
                    change = coated = true;
                }
                if (change)
                    Cut();
                if (look.eyes != null && !glows && Picture(look.eyes, out w, out t) is Color32[] glow)
                {
                    glows = true;
                    for (int i = 0; i < glow.Length; i++)
                        glow[i] = Color32.Lerp(new Color32(0, 0, 0, 255), glow[i], glow[i].a / 255f);
                    eyes.Reinitialize(w, t);
                    eyes.SetPixels32(glow);
                    eyes.Apply(false);
                }
                if (change)
                    Tint();
            }

            private void Deepen()
            {
                int rows = (look.tall + 16) * wide / look.wide - tall;
                if (rows <= 0)
                    return;
                Color32[] more = new Color32[pixels.Length + rows * wide];
                pixels.CopyTo(more, rows * wide);
                pixels = more;
                tall += rows;
            }

            private bool Clear(int x, int y) => !look.shine && (y >= tall || pixels[(tall - 1 - y) * wide + x].a < 26);

            // The game has no shader variant that leaves out clear pixels, so the mesh does
            private void Cut()
            {
                vertices.Clear();
                uvs.Clear();
                weights.Clear();
                triangles.Clear();
                foreach (Face face in faces)
                {
                    if (face.over && !dressed)
                        continue;
                    int left = face.u * wide / look.wide, top = face.v * wide / look.wide, w = face.wide * wide / look.wide, t = face.tall * wide / look.wide;
                    for (int y = 0; y < t;)
                    {
                        int rows = 1;
                        while (y + rows < t && Same(left, top + y, top + y + rows, w))
                            rows++;
                        for (int x = 0; x < w; x++)
                        {
                            int from = x;
                            while (x < w && !Clear(left + x, top + y))
                                x++;
                            if (x > from)
                                Piece(face, left, top, from / (float)w, y / (float)t, x / (float)w, (y + rows) / (float)t, w, t);
                        }
                        y += rows;
                    }
                    if (face.deep != Vector3.zero)
                        Rim(face, left, top, w, t);
                }
                Fill();
            }

            private void Rim(Face face, int left, int top, int w, int t)
            {
                Vector3 right = face.right / w, down = face.down / t;
                for (int y = 0; y < t; y++)
                    for (int x = 0; x < w; x++)
                        for (int i = 0; i < 4 && !Clear(left + x, top + y); i++)
                        {
                            int nextX = x + (i == 0 ? -1 : i == 1 ? 1 : 0), nextY = y + (i == 2 ? -1 : i == 3 ? 1 : 0);
                            if (nextX >= 0 && nextX < w && nextY >= 0 && nextY < t && !Clear(left + nextX, top + nextY))
                                continue;
                            Vector3 from = face.corner + right * (i == 1 ? x + 1 : x) + down * (i == 3 ? y + 1 : y), to = from + (i < 2 ? down : right);
                            Quad(from, to, to + face.deep, from + face.deep, face.bone);
                            for (int j = 0; j < 4; j++)
                                uvs.Add(new Vector2((left + x + 0.5f) / wide, 1f - (top + y + 0.5f) / tall));
                        }
            }

            private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int bone)
            {
                int first = vertices.Count;
                vertices.Add(a);
                vertices.Add(b);
                vertices.Add(c);
                vertices.Add(d);
                for (int i = 0; i < 4; i++)
                    weights.Add(new BoneWeight { boneIndex0 = bone, weight0 = 1f });
                triangles.Add(first);
                triangles.Add(first + 1);
                triangles.Add(first + 2);
                triangles.Add(first);
                triangles.Add(first + 2);
                triangles.Add(first + 3);
            }

            private bool Same(int left, int a, int b, int count)
            {
                for (int x = left; x < left + count; x++)
                    if (Clear(x, a) != Clear(x, b))
                        return false;
                return true;
            }

            private void Piece(Face face, int left, int top, float x0, float y0, float x1, float y1, int w, int t)
            {
                Vector3 a = face.corner + face.right * x0, b = face.corner + face.right * x1;
                Quad(a + face.down * y0, b + face.down * y0, b + face.down * y1, a + face.down * y1, face.bone);
                for (int i = 0; i < 4; i++)
                {
                    float x = i == 0 || i == 3 ? x0 : x1, y = i < 2 ? y0 : y1;
                    // A bit inside, so the edge never shows the pixel next to it
                    uvs.Add(new Vector2((left + x * w + (x == x0 ? 0.03f : -0.03f)) / wide, 1f - (top + y * t + (y == y0 ? 0.03f : -0.03f)) / tall));
                }
            }

            private void Fill()
            {
                mesh.Clear();
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uvs);
                mesh.boneWeights = weights.ToArray();
                Matrix4x4[] poses = new Matrix4x4[joints.Count];
                for (int i = 0; i < poses.Length; i++)
                    poses[i] = Matrix4x4.Translate(-joints[i].at);
                mesh.bindposes = poses;
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
            }

            /// <summary>Draws the skin with the shade of each side in it.</summary>
            public void Tint()
            {
                if (cloth == null)
                    return;
                if (shown == null || shown.Length != pixels.Length)
                    shown = new Color32[pixels.Length];
                if (cloth.width != wide || cloth.height != tall)
                    cloth.Reinitialize(wide, tall);
                if (look.shine)
                {
                    for (int i = 0; i < pixels.Length; i++)
                        shown[i] = Color32.Lerp(new Color32(0, 0, 0, 255), pixels[i], pixels[i].a / 255f);
                    cloth.SetPixels32(shown);
                    cloth.Apply(false);
                    return;
                }
                foreach (Face face in faces)
                    for (int y = face.v * wide / look.wide; y < Mathf.Min(tall, (face.v + face.tall) * wide / look.wide); y++)
                        for (int x = face.u * wide / look.wide; x < (face.u + face.wide) * wide / look.wide; x++)
                        {
                            int i = (tall - 1 - y) * wide + x;
                            Color32 color = pixels[i];
                            shown[i] = new Color32((byte)(color.r * face.shade), (byte)(color.g * face.shade), (byte)(color.b * face.shade), look.blend ? color.a : (byte)255);
                        }
                cloth.SetPixels32(shown);
                cloth.Apply(false);
            }
        }
    }
}
