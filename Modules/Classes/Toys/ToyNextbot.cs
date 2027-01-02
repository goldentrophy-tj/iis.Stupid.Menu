/*
 * ii's Stupid Menu  Modules/Classes/Toys/ToyNextbot.cs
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

using iiMenu.Libraries.Audio;
using iiMenu.Core;
using iiMenu.Libraries.Core;
using MenuAssets = iiMenu.Libraries.Core.Assets;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes.Toys
{
    /// <summary>A picture that hunts you. Any PNG, JPG or GIF in the Nextbots folder works, with a sound of the same name if there is one.</summary>
    public sealed class ToyNextbot : ToyHunter
    {
        private sealed class Look
        {
            public string name, imagePath, soundFile, sound;
            public Texture texture;
            public GifImage gif;
            public Material material;
            public int users, updated = -1;
        }

        public const string FolderName = "Nextbots";
        public static string Folder => $"{PluginInfo.BaseDirectory}/{FolderName}";
        private static readonly string[] builtIn = { "Grinner", "Hollow", "Cyclops" };
        private static readonly string[] sounds = { "drone", "wail", "engine" };
        private static readonly Dictionary<string, Look> faces = new Dictionary<string, Look>();

        public static float Speed = 7.5f;
        public static int Chosen;

        private Look face;
        private Transform picture;
        private AudioSource voice;
        private float size = 1.7f, hop;

        public override Texture Portrait => face.texture;
        public override string CatchSound => "screech";

        private static string[] names;
        private static float namesAt = -99f;

        public static string[] Names()
        {
            if (names != null && Time.unscaledTime - namesAt < 2f)
                return names;
            namesAt = Time.unscaledTime;
            IEnumerable<string> files = Enumerable.Empty<string>();
            try
            {
                if (Directory.Exists(Folder))
                    files = Directory.GetFiles(Folder).Where(IsImage).Select(Path.GetFileName).OrderBy(file => file);
            }
            catch (Exception exception) { Logs.LogError($"Could not read the nextbots folder: {exception.Message}"); }
            return names = builtIn.Concat(files).ToArray();
        }

        private static bool IsImage(string file)
        {
            string extension = Path.GetExtension(file).ToLowerInvariant();
            return extension == ".png" || extension == ".jpg" || extension == ".jpeg" || extension == ".gif";
        }

        public static void OpenFolder()
        {
            Directory.CreateDirectory(Folder);
            Files.Start(Path.GetFullPath(Folder));
        }

        public static void SpawnChosen()
        {
            string[] all = Names();
            SpawnOrTell(all[Mathf.Clamp(Chosen, 0, all.Length - 1)]);
        }

        public static void SpawnRandom()
        {
            string[] all = Names();
            SpawnOrTell(all[Random.Range(0, all.Length)]);
        }

        private static void SpawnOrTell(string name)
        {
            string problem = Spawn(name);
            if (problem != null)
                ToyPlayer.Error(problem);
        }

        public static string Spawn(string name)
        {
            if (!ToyPlayer.Ready)
                return null;
            if (ToyHunters.Full)
                return $"You already have {ToyHunters.MostHunters} hunters.";

            ToyHunters.Use();
            Look loaded = null;
            try { loaded = Load(name); }
            catch (Exception exception) { Logs.LogError($"Could not load nextbot {name}: {exception.Message}"); }

            ToyHunter.Budget(80);
            if (loaded == null || !FindSpot(7f, 15f, 1.7f, 0.35f, out Vector3 spot))
            {
                if (ToyHunters.Count == 0)
                    ToyWorld.Drop(ToyHunters.User);
                return loaded == null ? $"Could not load {name}." : "There is no room for it here.";
            }

            ToyNextbot bot = Create(loaded);
            bot.Place(spot);
            ToyHunters.Add(bot);
            return null;
        }

        private static ToyNextbot Create(Look loaded)
        {
            GameObject holder = new GameObject("iiMenu_Nextbot") { layer = ToyPlayer.PropLayer };
            holder.transform.SetParent(ToyWorld.Root, false);
            ToyNextbot bot = holder.AddComponent<ToyNextbot>();
            bot.Build(loaded);
            return bot;
        }

        public const byte GuestKind = 10;
        public override byte NetKind => GuestKind;
        public override int NetName => Hash(face.name);

        private static int Hash(string name)
        {
            uint hash = 2166136261;
            foreach (char letter in name.ToLowerInvariant())
                hash = (hash ^ letter) * 16777619;
            return (int)hash;
        }

        // Friends only send which picture it is, so one you do not have in your own folder shows as a built in face
        public static ToyNextbot SpawnGuest(int name)
        {
            string found = Names().FirstOrDefault(file => Hash(file) == name) ?? builtIn[(name & 0x7fffffff) % builtIn.Length];
            Look loaded;
            try { loaded = Load(found); }
            catch (Exception exception)
            {
                Logs.LogError($"Could not load nextbot {found}: {exception.Message}");
                loaded = Load(builtIn[0]);
            }
            return Create(loaded);
        }

        private static Look Load(string name)
        {
            if (faces.TryGetValue(name, out Look face))
                return face;

            face = new Look { name = name };
            int own = Array.IndexOf(builtIn, name);
            if (own >= 0)
            {
                face.texture = Draw(own);
                face.sound = sounds[own];
            }
            else
            {
                face.imagePath = $"{FolderName}/{name}";
                string path = $"{Folder}/{name}";
                if (GifImage.IsGif(path))
                {
                    face.gif = new GifImage(path);
                    face.texture = face.gif.Texture;
                }
                else
                    face.texture = MenuAssets.LoadTextureFromFile(face.imagePath);

                foreach (string extension in new[] { ".ogg", ".wav", ".mp3" })
                {
                    string sound = Path.GetFileNameWithoutExtension(name) + extension;
                    if (!File.Exists($"{Folder}/{sound}"))
                        continue;
                    face.soundFile = $"{FolderName}/{sound}";
                    break;
                }
                if (face.soundFile == null)
                    face.sound = "drone";
            }

            face.material = ToyKit.Blended(face.texture, false);
            face.material.SetFloat("_ZWrite", 1f);
            face.material.SetFloat("_AlphaClip", 1f);
            face.material.SetFloat("_Cutoff", 0.05f);
            face.material.EnableKeyword("_ALPHATEST_ON");
            faces[name] = face;
            return face;
        }

        private void Build(Look loaded)
        {
            face = loaded;
            face.users++;
            speed = Speed * ToyHunters.SpeedScale * Random.Range(0.92f, 1.08f);
            Flank = ToyHunters.Count % 3 == 0 ? 0f : ToyHunters.Count % 3 == 1 ? 1f : -1f;
            health = 150f;
            height = size;
            CapsuleCollider body = gameObject.AddComponent<CapsuleCollider>();
            body.isTrigger = false;
            body.radius = 0.5f;
            body.height = size;
            body.center = Vector3.up * size * 0.5f;
            Rigidbody still = gameObject.AddComponent<Rigidbody>();
            still.isKinematic = true;

            picture = ToyKit.Quad("Picture", transform, face.material).transform;
            float aspect = face.texture.height > 0 ? face.texture.width / (float)face.texture.height : 1f;
            picture.localScale = aspect >= 1f ? new Vector3(size, size / aspect, 1f) : new Vector3(size * aspect, size, 1f);

            voice = ToyWorld.Speaker("Voice", transform);
            voice.loop = true;
            voice.minDistance = 1.5f;
            voice.maxDistance = 30f;
            voice.rolloffMode = AudioRolloffMode.Linear;
            voice.dopplerLevel = 0.6f;
            if (face.sound != null)
                StartVoice(face.sound);
            else
                MenuAssets.LoadSoundFromFile(face.soundFile, clip =>
                {
                    if (this == null)
                        return;
                    if (clip != null)
                        StartVoice(clip);
                    else
                        StartVoice("drone");
                });
        }

        private void StartVoice(string sound)
        {
            ToyKit.Loop(voice, sound);
            SharedSounds.Share(voice, Share);
        }

        private void StartVoice(AudioClip clip)
        {
            voice.clip = clip;
            voice.time = Random.Range(0f, clip.length * 0.9f);
            voice.Play();
            SharedSounds.Share(voice, Share);
        }

        public override void Animate(float delta)
        {
            if (face.gif != null && face.updated != Time.frameCount)
            {
                face.updated = Time.frameCount;
                face.gif.Update();
            }
            speed = Speed * ToyHunters.SpeedScale;
            voice.volume = ToyWorld.Volume * (ToyHunters.Safe ? 0.25f : 1f);
            hop += velocity.magnitude * delta * 2.2f;
            Vector3 way = Vector3.ProjectOnPlane(transform.position - ToyPlayer.Camera.position, Vector3.up);
            if (way.sqrMagnitude > 0.001f)
                picture.rotation = Quaternion.LookRotation(way) * Quaternion.Euler(0f, 0f, Mathf.Sin(hop) * 4f);
            picture.position = transform.position + Vector3.up * (picture.localScale.y * 0.5f + Mathf.Abs(Mathf.Sin(hop)) * 0.08f);
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (face == null || --face.users > 0)
                return;

            faces.Remove(face.name);
            if (face.material != null)
                Destroy(face.material);
            if (face.texture != null)
                Destroy(face.texture);
            if (face.imagePath != null)
                MenuAssets.textureFileDirectory.Remove(face.imagePath);
            if (face.soundFile != null && MenuAssets.audioFilePool.TryGetValue(face.soundFile, out AudioClip clip))
            {
                MenuAssets.audioFilePool.Remove(face.soundFile);
                Destroy(clip);
            }
        }

        #region Built in pictures

        public static Texture2D Draw(int which)
        {
            const int size = 256;
            Color32[] pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                Vector2 p = new Vector2((i % size + 0.5f) / size * 2f - 1f, (i / size + 0.5f) / size * 2f - 1f);
                Color color = which == 0 ? Grinner(p) : which == 1 ? Hollow(p) : Cyclops(p);
                pixels[i] = color;
            }
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        private static float Oval(Vector2 p, float x, float y, float w, float h) => (new Vector2((p.x - x) / w, (p.y - y) / h).magnitude - 1f) * Mathf.Min(w, h);
        private static float Edge(float distance, float soft = 0.012f) => Mathf.Clamp01(0.5f - distance / soft);
        private static Color Over(Color under, Color paint, float amount) => new Color(Mathf.Lerp(under.r, paint.r, amount), Mathf.Lerp(under.g, paint.g, amount), Mathf.Lerp(under.b, paint.b, amount), Mathf.Max(under.a, amount * paint.a));
        private static float Grain(Vector2 p, float scale) => Mathf.PerlinNoise(p.x * scale + 40f, p.y * scale + 40f);

        private static Color Grinner(Vector2 p)
        {
            float wobble = (Grain(p, 5f) - 0.5f) * 0.07f;
            float head = Oval(p, 0f, 0f, 0.93f, 0.95f) + wobble;
            Color skin = Color.Lerp(new Color(0.78f, 0.1f, 0.08f), new Color(0.2f, 0.01f, 0.03f), Mathf.Clamp01(p.magnitude * 0.85f + Grain(p, 9f) * 0.3f - 0.15f));
            Color c = Over(new Color(0.12f, 0f, 0.01f, 0f), skin, Edge(head));
            foreach (float side in new[] { -1f, 1f })
            {
                Vector2 eye = new Vector2(p.x * side, p.y);
                float socket = Oval(eye, 0.38f, 0.28f, 0.27f, 0.2f);
                float brow = eye.y - 0.32f - (eye.x - 0.2f) * 0.65f;
                c = Over(c, new Color(0.06f, 0f, 0.01f), Edge(Mathf.Max(socket - 0.05f, brow - 0.05f), 0.06f));
                c = Over(c, new Color(1f, 0.92f, 0.45f), Edge(Mathf.Max(socket, brow)));
                c = Over(c, new Color(0.05f, 0f, 0f), Edge(Mathf.Max(Oval(eye, 0.34f, 0.24f, 0.05f, 0.13f), brow)));
            }
            float mouth = Mathf.Max(Oval(p, 0f, -0.08f, 0.74f, 0.66f), -Oval(p, 0f, 0.3f, 0.86f, 0.55f));
            c = Over(c, new Color(0.04f, 0f, 0f), Edge(mouth - 0.025f, 0.03f));
            float tooth = Mathf.Abs(Mathf.Repeat(p.x * 7f, 1f) - 0.5f) * 0.32f;
            float middle = -0.44f + 0.52f * p.x * p.x;
            float teeth = Mathf.Max(mouth + 0.03f, 0.03f + tooth * 0.75f - Mathf.Abs(p.y - middle));
            return Over(c, new Color(0.96f, 0.9f, 0.72f), Edge(teeth, 0.02f));
        }

        private static Color Hollow(Vector2 p)
        {
            float jaw = p.y < 0f ? 1f + p.y * 0.28f : 1f;
            float head = Oval(new Vector2(p.x / jaw, p.y), 0f, 0.02f, 0.68f, 0.95f) + (Grain(p, 4f) - 0.5f) * 0.03f;
            float hair = Oval(p, 0f, 0.12f, 0.86f, 0.87f) + (Grain(new Vector2(p.x * 6f, p.y * 0.6f), 5f) - 0.5f) * 0.3f;
            Color c = Over(new Color(0f, 0f, 0f, 0f), new Color(0.03f, 0.03f, 0.04f), Edge(hair, 0.05f));
            float shade = Mathf.Clamp01(0.55f + p.y * 0.25f - Mathf.Abs(p.x) * 0.6f + (Grain(p, 12f) - 0.5f) * 0.3f + 0.25f);
            c = Over(c, Color.Lerp(new Color(0.32f, 0.36f, 0.38f), new Color(0.88f, 0.9f, 0.86f), shade), Edge(head));
            foreach (float side in new[] { -1f, 1f })
            {
                Vector2 eye = new Vector2(p.x * side, p.y);
                c = Over(c, new Color(0.02f, 0.02f, 0.03f), Edge(Oval(eye, 0.27f, 0.25f, 0.19f, 0.24f) + (Grain(p, 10f) - 0.5f) * 0.05f, 0.09f));
                float drip = Mathf.Max(Mathf.Abs(eye.x - 0.27f - Mathf.Sin(p.y * 14f) * 0.02f) - 0.035f, Mathf.Abs(p.y + 0.12f) - 0.3f);
                c = Over(c, new Color(0.05f, 0.05f, 0.07f), Edge(drip, 0.05f) * 0.85f);
                c = Over(c, Color.white, Edge(Oval(eye, 0.27f, 0.22f, 0.032f, 0.032f), 0.03f));
            }
            return Over(c, new Color(0.01f, 0.01f, 0.02f), Edge(Oval(p, 0f, -0.47f, 0.2f, 0.33f) + (Grain(p, 8f) - 0.5f) * 0.05f, 0.05f));
        }

        private static Color Cyclops(Vector2 p)
        {
            float angle = Mathf.Atan2(p.y, p.x), reach = p.magnitude;
            float spikes = 0.84f + 0.1f * Mathf.Sin(angle * 11f) + 0.03f * Mathf.Sin(angle * 23f + 1f);
            Color c = Over(new Color(0.1f, 0f, 0.2f, 0f), Color.Lerp(new Color(0.42f, 0.16f, 0.72f), new Color(0.08f, 0.02f, 0.2f), Mathf.Clamp01(reach * 1.05f + (Grain(p, 7f) - 0.5f) * 0.4f)), Edge((reach - spikes) * 0.8f));
            c = Over(c, new Color(0.04f, 0f, 0.08f), Edge(Oval(p, 0f, 0.16f, 0.52f, 0.46f), 0.06f));
            c = Over(c, new Color(0.96f, 0.97f, 0.9f), Edge(Oval(p, 0f, 0.16f, 0.46f, 0.4f)));
            float vein = Mathf.Abs(Mathf.Sin(angle * 9f + reach * 9f + Grain(p, 6f) * 5f));
            c = Over(c, new Color(0.85f, 0.2f, 0.25f), Edge(Oval(p, 0f, 0.16f, 0.44f, 0.38f)) * Mathf.Clamp01(1f - vein * 9f) * 0.8f);
            c = Over(c, Color.Lerp(new Color(0.5f, 1f, 0.2f), new Color(0.05f, 0.4f, 0.1f), Mathf.Clamp01(new Vector2(p.x, p.y - 0.14f).magnitude * 4f)), Edge(Oval(p, 0f, 0.14f, 0.21f, 0.21f)));
            c = Over(c, Color.black, Edge(Oval(p, 0f, 0.14f, 0.055f, 0.17f)));
            c = Over(c, Color.white, Edge(Oval(p, 0.07f, 0.22f, 0.035f, 0.035f)));
            float mouth = Mathf.Max(Mathf.Abs(p.y + 0.52f + 0.05f * Mathf.Cos(p.x * 5f)) - 0.09f, Mathf.Abs(p.x) - 0.42f);
            float tooth = Mathf.Abs(Mathf.Repeat(p.x * 8f, 1f) - 0.5f) * 0.16f - 0.02f;
            c = Over(c, new Color(0.03f, 0f, 0.05f), Edge(mouth));
            return Over(c, new Color(0.9f, 1f, 0.7f), Edge(Mathf.Max(mouth + 0.012f, tooth - Mathf.Abs(p.y + 0.52f + 0.05f * Mathf.Cos(p.x * 5f)))));
        }

        #endregion
    }
}
