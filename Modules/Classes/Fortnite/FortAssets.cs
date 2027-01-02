/*
 * ii's Stupid Menu  Modules/Classes/Fortnite/FortAssets.cs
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
using iiMenu.Libraries.Core;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace iiMenu.Modules.Classes.Fortnite
{
    /// <summary>A model from the FortniteEmoteExtractor. Meters, +Z forward, in the real Fortnite size.</summary>
    public sealed class FortModel
    {
        public struct Bone
        {
            public string name;
            public int parent;
            public Vector3 position;
            public Quaternion rotation;
        }

        public Mesh mesh;
        public Material[] materials;
        public Bone[] bones;
        /// <summary>Which bone moves each vertex. Null when there are no bones.</summary>
        public ushort[] boneOf;
    }

    /// <summary>Models, pictures and sounds of the Fortnite mods. They come from Resources/Server/Fortnite on the server and stay on disk.</summary>
    public static class FortAssets
    {
        private static readonly Dictionary<string, FortModel> models = new Dictionary<string, FortModel>();
        private static readonly Dictionary<string, List<Action<FortModel>>> waiting = new Dictionary<string, List<Action<FortModel>>>();
        internal static readonly Dictionary<string, AudioClip> sounds = new Dictionary<string, AudioClip>();
        private static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();

        private static string Server(string file) => $"Fortnite/{file}";

        /// <summary>file is the path under Resources/Server/Fortnite, like "Guns/scar.fnm". Not called when the download fails.</summary>
        public static void Model(string file, Action<FortModel> ready)
        {
            if (models.TryGetValue(file, out FortModel done))
            {
                ready(done);
                return;
            }
            if (waiting.TryGetValue(file, out List<Action<FortModel>> others))
            {
                others.Add(ready);
                return;
            }
            waiting[file] = new List<Action<FortModel>> { ready };
            Coroutines.instance.StartCoroutine(Load(file));
        }

        private static IEnumerator Load(string file)
        {
            string path = iiMenu.Libraries.Core.Assets.ServerFile(Server(file));
            if (!File.Exists(path))
                yield return iiMenu.Libraries.Core.Assets.DownloadServerFile(Server(file));

            Task<Func<FortModel>> reading = Task.Run(() => Read(File.ReadAllBytes(path), file.Contains("/") ? file[..(file.LastIndexOf('/') + 1)] : ""));
            do
                yield return null;
            while (!reading.IsCompleted);

            FortModel model = null;
            try
            {
                model = reading.GetAwaiter().GetResult()();
                models[file] = model;
            }
            catch (Exception e) { iiMenu.Core.Logs.LogError($"Could not read {file}: {e.Message}"); }

            List<Action<FortModel>> callbacks = waiting[file];
            waiting.Remove(file);
            if (model != null)
                foreach (Action<FortModel> ready in callbacks)
                    ready(model);
        }

        /// <summary>Runs on any thread. What it gives back makes the model, and only the main thread can do that.</summary>
        private static Func<FortModel> Read(byte[] data, string folder)
        {
            using BinaryReader reader = new BinaryReader(new MemoryStream(data), Encoding.UTF8);
            if (reader.ReadUInt32() != 0x314D4E46)
                throw new InvalidDataException("not a model");

            int count = reader.ReadInt32();
            Vector3[] vertices = new Vector3[count], normals = new Vector3[count];
            Vector2[] uvs = new Vector2[count];
            Vector3 V() => new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            for (int i = 0; i < count; i++)
            {
                vertices[i] = V();
                normals[i] = V();
                uvs[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
            }

            FortModel model = new FortModel();
            (string picture, Color tint, int[] indices)[] parts = new (string, Color, int[])[reader.ReadInt32()];
            for (int part = 0; part < parts.Length; part++)
            {
                string picture = reader.ReadString();
                Color tint = new Color(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                int[] indices = new int[reader.ReadInt32()];
                for (int i = 0; i < indices.Length; i++)
                    indices[i] = reader.ReadInt32();
                parts[part] = (picture == "" ? "" : folder + picture, tint, indices);
            }

            model.bones = new FortModel.Bone[reader.ReadInt32()];
            for (int i = 0; i < model.bones.Length; i++)
                model.bones[i] = new FortModel.Bone { name = reader.ReadString(), parent = reader.ReadInt32(), position = V(), rotation = new Quaternion(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()) };
            if (model.bones.Length > 0)
            {
                model.boneOf = new ushort[count];
                for (int i = 0; i < count; i++)
                    model.boneOf[i] = reader.ReadUInt16();
            }

            return () =>
            {
                Mesh mesh = new Mesh { name = "Fortnite", indexFormat = count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
                mesh.vertices = vertices;
                mesh.normals = normals;
                mesh.uv = uvs;
                mesh.subMeshCount = parts.Length;
                model.mesh = mesh;
                model.materials = new Material[parts.Length];
                for (int part = 0; part < parts.Length; part++)
                {
                    model.materials[part] = Look(parts[part].picture, parts[part].tint);
                    mesh.SetTriangles(parts[part].indices, part);
                }
                mesh.RecalculateBounds();
                return model;
            };
        }

        private static Material Look(string picture, Color tint)
        {
            string key = picture + tint;
            if (materials.TryGetValue(key, out Material made) && made != null)
                return made;
            made = new Material(ToyPlayer.UnlitShader) { color = tint };
            if (picture != "")
                made.mainTexture = Picture(picture);
            return materials[key] = made;
        }

        private static readonly Dictionary<string, string> pictures = new Dictionary<string, string>();

        public static Texture2D Picture(string file)
        {
            if (!pictures.TryGetValue(file, out string path))
                pictures[file] = path = Server(file);
            return iiMenu.Libraries.Core.Assets.LoadServerTexture(path);
        }

        /// <summary>An empty object right away that gets its mesh when the download is done. No collider.</summary>
        public static GameObject Spawn(string file, Transform parent, float size = Fort.World)
        {
            GameObject thing = new GameObject(Path.GetFileNameWithoutExtension(file)) { layer = ToyPlayer.PropLayer };
            thing.transform.SetParent(parent, false);
            thing.transform.localScale = Vector3.one * size;
            Model(file, model =>
            {
                if (thing == null)
                    return;
                thing.AddComponent<MeshFilter>().sharedMesh = model.mesh;
                thing.AddComponent<MeshRenderer>().sharedMaterials = model.materials;
            });
            return thing;
        }

        /// <summary>Plays a sound where something happens. The first time it plays as soon as it is downloaded.</summary>
        public static void Play(string file, Vector3 position, float volume = 1f, float pitch = 1f)
        {
            string share = Fort.Shared;
            Sound(file, clip =>
            {
                if (ToyWorld.Exists)
                    ToyWorld.Play(clip, position, volume, pitch, share);
            });
        }

        public static void Sound(string file, Action<AudioClip> ready)
        {
            if (sounds.TryGetValue(file, out AudioClip clip) && clip != null)
            {
                ready(clip);
                return;
            }
            iiMenu.Libraries.Core.Assets.LoadServerSound(Server(file), loaded =>
            {
                if (loaded == null)
                    return;
                sounds[file] = loaded;
                ready(loaded);
            });
        }

        /// <summary>Loads files ahead of time, so the first shot is not silent.</summary>
        public static void Warm(params string[] files)
        {
            foreach (string file in files)
                if (file.EndsWith(".fnm"))
                    Model(file, _ => { });
                else if (file.EndsWith(".ogg"))
                    Sound(file, _ => { });
                else
                    Picture(file);
        }
    }
}
