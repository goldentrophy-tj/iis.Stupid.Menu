/*
 * ii's Stupid Menu  Modules/Classes/Controllers/NetworkedControllerData.cs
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
using System.IO;
using System.IO.Compression;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.ControllerLooks
{
    /// <summary>Which controller models exist, how to tell them apart, where they sit and how their files are read.</summary>
    public static class NetworkedControllerData
    {
        public enum Runtime { OpenVR, Oculus, OpenXR }

        // The index is what goes over the network, so only ever add to the end. 0 is no controller
        public static readonly string[] Files =
        {
            null, "quest1", "riftcv1", "quest2", "touchplus", "questpro", "index", "vive", "cosmos", "focus3", "wmr", "odyssey",
            "reverbg2", "pico4", "pico4u", "neo3", "neo2", "galaxyxr", "yvr", "generic"
        };

        public static readonly string[] Names =
        {
            "Automatic", "Quest 1 / Rift S", "Rift CV1", "Quest 2", "Quest 3 / 3S", "Quest Pro", "Valve Index", "Vive Wand",
            "Vive Cosmos", "Vive Focus 3", "Windows MR", "Odyssey", "Reverb G2", "Pico 4", "Pico 4 Ultra", "Pico Neo 3",
            "Pico Neo 2", "Galaxy XR", "YVR", "Generic"
        };

        private const int Quest1 = 1, RiftCv1 = 2, Quest2 = 3, Quest3 = 4, QuestPro = 5, Index = 6, Vive = 7, Cosmos = 8,
            Focus3 = 9, Wmr = 10, Odyssey = 11, ReverbG2 = 12, Pico4 = 13, Pico4Ultra = 14, Neo3 = 15, Neo2 = 16,
            GalaxyXr = 17, Yvr = 18, Generic = 19;

        private static bool Has(string text, params string[] words)
        {
            foreach (string word in words)
                if (text.Contains(word))
                    return true;
            return false;
        }

        private static string Normalize(string text) =>
            (text ?? "").ToLowerInvariant().Replace('_', ' ').Replace('-', ' ');

        private static int FromHeadset(string headset)
        {
            if (Has(headset, "pico 4 ultra", "pico 4u")) return Pico4Ultra;
            if (Has(headset, "neo 3", "neo3")) return Neo3;
            if (Has(headset, "neo 2", "neo2")) return Neo2;
            if (Has(headset, "pico")) return Pico4;
            if (Has(headset, "quest 3", "quest3", "eureka", "panther")) return Quest3;
            if (Has(headset, "quest pro", "seacliff")) return QuestPro;
            if (Has(headset, "quest 2", "quest2", "miramar", "hollywood")) return Quest2;
            if (Has(headset, "rift s", "rifts")) return Quest1;
            if (Has(headset, "cv1")) return RiftCv1;
            if (Has(headset, "quest", "monterey")) return Quest1;
            if (Has(headset, "focus 3", "focus3", "xr elite")) return Focus3;
            if (Has(headset, "cosmos")) return Cosmos;
            if (Has(headset, "galaxy xr")) return GalaxyXr;
            if (Has(headset, "yvr")) return Yvr;
            return 0;
        }

        /// <summary>
        /// The model for one hand. The controller text is everything the runtime says about the controller, the headset
        /// text the same for the headset. Cheap and streamed headsets often claim to be something else.
        /// </summary>
        public static int Detect(string controller, string headset)
        {
            controller = Normalize(controller);
            headset = Normalize(headset);
            if (controller.Trim().Length == 0) return 0;

            if (Has(controller, "tracker", "psvr", "ps vr2", "playstation", "psmove", "ps move", "driver4vr", "gamepad", "daydream")) return Generic;
            if (Has(controller, "knuckles", "index controller")) return Index;
            if (Has(controller, "frame controller")) return Quest3;
            if (Has(controller, "focus3", "focus 3", "vive focus", "xr elite")) return Focus3;
            if (Has(controller, "cosmos")) return Cosmos;
            if (Has(controller, "hpmotioncontroller", "reverb g2")) return ReverbG2;
            if (Has(controller, "odyssey", "0x065d", "800zaa", "800zba")) return Odyssey;

            if (Has(controller, "holographic", "windowsmr", "windows mr", "mixed reality", "spatial controller"))
            {
                if (Has(headset, "odyssey", "800zaa", "800zba", "xe800", "xe500")) return Odyssey;
                if (Has(headset, "reverb") && Has(headset, "g2")) return ReverbG2;
                return Wmr;
            }

            if (Has(controller, "pimax", "vrgineers")) return Generic;
            if (Has(controller, "vive")) return Vive;

            if (Has(controller, "pico"))
            {
                int pico = FromHeadset(controller);
                return pico == Pico4 && Has(headset, "pico 4 ultra", "neo") ? FromHeadset(headset) : pico;
            }

            if (Has(controller, "galaxy xr")) return GalaxyXr;
            if (Has(controller, "yvr")) return Yvr;

            if (Has(controller, "quest 3", "quest3", "touch plus", "quest plus")) return Quest3;
            if (Has(controller, "quest pro", "touch pro")) return QuestPro;
            if (Has(controller, "cv1")) return RiftCv1;
            if (Has(controller, "rift s", "rifts")) return Quest1;

            int hint = FromHeadset(headset);
            if (Has(controller, "oculus", "meta", "touch", "quest", "miramar"))
            {
                // Streaming apps pass other headsets off as a Quest 2, so the headset's own name wins
                if (hint != 0) return hint;
                return Has(controller, "quest") && !Has(controller, "quest2", "quest 2") ? Quest1 : Quest2;
            }

            return hint != 0 ? hint : Generic;
        }

        public static int Encode(Runtime runtime, int left, int right) =>
            left == 0 && right == 0 ? 0 : 1 << 24 | (int)runtime << 16 | right << 8 | left;

        /// <summary>Reads another player's value. Anything that is not exactly a known version, runtime and model is refused.</summary>
        public static bool Decode(object value, out Runtime runtime, out int left, out int right)
        {
            runtime = Runtime.OpenVR;
            left = right = 0;
            if (!(value is int packed) || packed >> 24 != 1) return false;

            int kind = packed >> 16 & 255;
            left = packed & 255;
            right = packed >> 8 & 255;
            if (kind > (int)Runtime.OpenXR || left >= Files.Length || right >= Files.Length || left == 0 && right == 0) return false;

            runtime = (Runtime)kind;
            return true;
        }

        // Where the grip pose, which the models are built around, sits from the pose the runtime reports
        public static Pose Grip(Runtime runtime, int model, bool left)
        {
            if (runtime == Runtime.OpenXR) return Pose.identity;

            Vector3 position;
            float pitch;
            switch (model)
            {
                case Index:
                    position = new Vector3(-0.0039f, 0.0037f, -0.076f);
                    pitch = -30f;
                    break;
                case Vive:
                    position = new Vector3(0f, 0.003f, -0.097f);
                    pitch = -5f;
                    break;
                case Wmr:
                case Odyssey:
                case ReverbG2:
                    position = new Vector3(0f, -0.009f, -0.063f);
                    pitch = 7f;
                    break;
                default:
                    position = new Vector3(0.007f, -0.0018f, -0.102f);
                    pitch = -20.6f;
                    break;
            }

            if (!left) position.x = -position.x;
            return new Pose(position, Quaternion.Euler(pitch, 0f, 0f));
        }

        // Where another player's controller goes from their rig hand: in the middle of the gorilla palm, turned the way they hold it
        public static Pose Held(Runtime runtime, int model, bool left, Vector3 trackingRotationOffset) => new Pose(
            new Vector3(left ? -0.022f : 0.022f, 0.07f, 0.029f),
            Quaternion.Inverse(Quaternion.Euler(trackingRotationOffset)) * Grip(runtime, model, left).rotation);

        public sealed class Node
        {
            public int Parent, Input;
            public Vector3 Position, MinPosition, MaxPosition, Scale;
            public Quaternion Rotation, MinRotation, MaxRotation;
        }

        public sealed class Part
        {
            public int Node, Texture;
            public Mesh Mesh;
        }

        public sealed class Hand
        {
            public Node[] Nodes;
            public Part[] Parts;

            // Everything at rest as one mesh, for other players whose buttons do not move
            public Mesh Rest;
            public Material[] RestMaterials;
        }

        public sealed class Model
        {
            public Texture2D[] Textures;
            public Material[] Materials;
            public readonly Hand[] Hands = new Hand[2];

            public void Destroy()
            {
                if (Materials != null)
                    foreach (Material material in Materials)
                        if (material != null) Object.Destroy(material);

                if (Textures != null)
                    foreach (Texture2D texture in Textures)
                        if (texture != null) Object.Destroy(texture);

                foreach (Hand hand in Hands)
                {
                    if (hand == null) continue;
                    if (hand.Rest != null) Object.Destroy(hand.Rest);
                    if (hand.Parts != null)
                        foreach (Part part in hand.Parts)
                            if (part != null && part.Mesh != null) Object.Destroy(part.Mesh);
                }
            }
        }

        private const int MaxBytes = 16 * 1024 * 1024;

        /// <summary>Reads a controller file. Throws on anything that does not fit the format.</summary>
        public static Model Load(byte[] file, Shader shader)
        {
            if (file.Length < 8 || file[0] != 'I' || file[1] != 'I' || file[2] != 'C' || file[3] != '1')
                throw new InvalidDataException("Not a controller file");

            int length = BitConverter.ToInt32(file, 4);
            if (length <= 0 || length > MaxBytes) throw new InvalidDataException("Bad size");

            byte[] data = new byte[length];
            using (DeflateStream stream = new DeflateStream(new MemoryStream(file, 8, file.Length - 8), CompressionMode.Decompress))
            {
                int read = 0;
                while (read < length)
                {
                    int count = stream.Read(data, read, length - read);
                    if (count <= 0) throw new EndOfStreamException();
                    read += count;
                }
            }

            Model model = new Model();
            try
            {
                Read(model, new BinaryReader(new MemoryStream(data)), shader);
                return model;
            }
            catch
            {
                model.Destroy();
                throw;
            }
        }

        private static byte[] Bytes(BinaryReader reader, int count)
        {
            byte[] bytes = count >= 0 && count <= MaxBytes ? reader.ReadBytes(count) : null;
            if (bytes == null || bytes.Length != count) throw new EndOfStreamException();
            return bytes;
        }

        private static void Read(Model model, BinaryReader reader, Shader shader)
        {
            int textureCount = reader.ReadByte();
            model.Textures = new Texture2D[textureCount];
            model.Materials = new Material[textureCount];
            for (int i = 0; i < textureCount; i++)
            {
                Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
                model.Textures[i] = texture;
                if (!texture.LoadImage(Bytes(reader, reader.ReadInt32()), true) || texture.width > 512 || texture.height > 512)
                    throw new InvalidDataException("Bad texture");

                model.Materials[i] = new Material(shader) { mainTexture = texture };
                model.Materials[i].SetFloat("_Cull", (float)CullMode.Off);
            }

            for (int side = 0; side < 2; side++)
            {
                Hand hand = model.Hands[side] = new Hand { Nodes = new Node[reader.ReadByte()] };
                for (int i = 0; i < hand.Nodes.Length; i++)
                {
                    Node node = hand.Nodes[i] = new Node { Parent = reader.ReadSByte(), Input = reader.ReadByte() };
                    if (node.Parent >= i) throw new InvalidDataException("Bad node");

                    node.Position = Vector(reader);
                    node.Rotation = Rotation(reader);
                    node.Scale = Vector(reader);
                    node.MinPosition = Vector(reader);
                    node.MinRotation = Rotation(reader);
                    Vector(reader);
                    node.MaxPosition = Vector(reader);
                    node.MaxRotation = Rotation(reader);
                    Vector(reader);
                }

                hand.Parts = new Part[reader.ReadByte()];
                for (int i = 0; i < hand.Parts.Length; i++)
                {
                    Part part = hand.Parts[i] = new Part { Node = reader.ReadSByte(), Texture = reader.ReadByte() };
                    int vertexCount = reader.ReadInt32();
                    int indexCount = reader.ReadInt32();
                    if (part.Node >= hand.Nodes.Length || part.Texture >= textureCount || vertexCount <= 0 || vertexCount > 65535 || indexCount <= 0 || indexCount % 3 != 0 || indexCount > MaxBytes / 2)
                        throw new InvalidDataException("Bad mesh");

                    Vector3[] vertices = new Vector3[vertexCount];
                    for (int v = 0; v < vertexCount; v++)
                        vertices[v] = Vector(reader);

                    Vector2[] uvs = new Vector2[vertexCount];
                    for (int v = 0; v < vertexCount; v++)
                        uvs[v] = new Vector2(reader.ReadSingle(), reader.ReadSingle());

                    int[] triangles = new int[indexCount];
                    for (int t = 0; t < indexCount; t++)
                        if ((triangles[t] = reader.ReadUInt16()) >= vertexCount)
                            throw new InvalidDataException("Bad index");

                    part.Mesh = new Mesh { name = "iiMenu_NetworkedController", vertices = vertices, uv = uvs, triangles = triangles };
                    part.Mesh.RecalculateBounds();
                }

                Combine(model, hand);
            }
        }

        private static void Combine(Model model, Hand hand)
        {
            Matrix4x4[] rest = new Matrix4x4[hand.Nodes.Length];
            for (int i = 0; i < rest.Length; i++)
            {
                Node node = hand.Nodes[i];
                rest[i] = Matrix4x4.TRS(node.Position, node.Rotation, node.Scale);
                if (node.Parent >= 0)
                    rest[i] = rest[node.Parent] * rest[i];
            }

            var materials = new System.Collections.Generic.List<Material>();
            var submeshes = new System.Collections.Generic.List<CombineInstance>();
            for (int texture = 0; texture < model.Materials.Length; texture++)
            {
                var pieces = new System.Collections.Generic.List<CombineInstance>();
                foreach (Part part in hand.Parts)
                    if (part.Texture == texture)
                        pieces.Add(new CombineInstance { mesh = part.Mesh, transform = part.Node < 0 ? Matrix4x4.identity : rest[part.Node] });
                if (pieces.Count == 0) continue;

                Mesh merged = new Mesh { indexFormat = IndexFormat.UInt32 };
                merged.CombineMeshes(pieces.ToArray(), true, true);
                submeshes.Add(new CombineInstance { mesh = merged, transform = Matrix4x4.identity });
                materials.Add(model.Materials[texture]);
            }

            hand.Rest = new Mesh { name = "iiMenu_NetworkedController", indexFormat = IndexFormat.UInt32 };
            hand.Rest.CombineMeshes(submeshes.ToArray(), false, false);
            hand.RestMaterials = materials.ToArray();

            foreach (CombineInstance submesh in submeshes)
                Object.Destroy(submesh.mesh);
        }

        private static Vector3 Vector(BinaryReader reader) =>
            new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());

        private static Quaternion Rotation(BinaryReader reader) =>
            new Quaternion(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
    }
}
