/*
 * ii's Stupid Menu  Modules/Classes/Camera/CameraPaths.cs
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

using iiMenu.Modules.Classes.Lighting;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Interface;
using TMPro;
using UnityEngine;
using UnityEngine.XR;
using Valve.Newtonsoft.Json;
using static iiMenu.Frontend.Prompts;
using static iiMenu.Frontend.Keyboard;
using static iiMenu.Frontend.Resources.Fonts;
using static iiMenu.Frontend.Settings;
using Object = UnityEngine.Object;
using TextMeshPro = TMPro.TextMeshPro;

namespace iiMenu.Modules.Classes.Cameras
{
    /// <summary>Points the casting camera flies through, on its own clock or on the clock of a replay.</summary>
    public static class CameraPaths
    {
        private class SavedPoint
        {
            public float time;
            public float[] position;
            public float[] rotation;
            public float fov;
        }

        private class SavedPath
        {
            public int version = 1;
            public string map;
            public List<SavedPoint> points;
        }

        public static readonly float[] Speeds = { 0.1f, 0.25f, 0.5f, 0.75f, 1f, 1.5f, 2f, 3f, 4f };

        public static bool loop, ease = true, withReplay, showOnScreen;
        public static int speed = 4;
        public static int gap = 3;

        public static readonly List<CameraCurve.Key> Points = new List<CameraCurve.Key>();
        public static int Selected { get; private set; } = -1;
        private static bool playing;
        public static bool Playing => playing && Casting.Active && Casting.config.view == Casting.View.Path;
        public static string Name { get; private set; }
        public static List<string> Saved { get; private set; } = new List<string>();
        /// <summary>Changes whenever the points or the saved paths do.</summary>
        public static int Version { get; private set; }

        public static float Length => CameraCurve.Length(Points, loop && !withReplay, gap);
        public static float Fov { get; private set; }

        private static float clock;
        private static bool replayStarted;
        private static Casting.View viewBefore = Casting.View.ThirdPerson;

        private static string Folder => $"{PluginInfo.BaseDirectory}/CameraPaths";

        private static void Changed()
        {
            Version++;
            Selected = Mathf.Clamp(Selected, -1, Points.Count - 1);
        }

        #region Points

        public static void Drop()
        {
            if (!Casting.Open()) return;

            CameraCurve.Key point = Here();
            if (withReplay && Replays.Playing)
            {
                point.time = Replays.PlaybackTime;
                int at = Points.FindIndex(entry => Mathf.Abs(entry.time - point.time) < 0.1f);
                if (at >= 0)
                {
                    Points[at] = point;
                    Notifications.SendFormat("yellow", "CAMERA PATH", $"Replaced the point at {point.time:0.0} seconds. Move the replay to another moment for a new one.");
                }
                else
                {
                    at = Points.FindIndex(entry => entry.time > point.time);
                    if (at < 0) at = Points.Count;
                    Points.Insert(at, point);
                }
                Selected = at;
            }
            else
            {
                point.time = Points.Count == 0 ? 0f : Points[Points.Count - 1].time + gap;
                Points.Add(point);
                Selected = Points.Count - 1;
            }
            Changed();
        }

        // The casting camera has no place yet in the frame it is turned on
        private static CameraCurve.Key Here() => new CameraCurve.Key
        {
            position = Casting.Placed ? Casting.Position : TPC.transform.position,
            rotation = Casting.Placed ? Casting.Rotation : TPC.transform.rotation,
            fov = Casting.Fov
        };

        public static void Replace()
        {
            if (Selected < 0 || !Casting.Active) return;
            CameraCurve.Key point = Here();
            point.time = Points[Selected].time;
            Points[Selected] = point;
            Changed();
        }

        public static void Delete()
        {
            if (Selected < 0) return;
            Points.RemoveAt(Selected);
            Changed();
        }

        public static void Select(int step)
        {
            if (Points.Count == 0) return;
            Selected = Selected < 0 ? 0 : (Selected + step + Points.Count) % Points.Count;
            Version++;
        }

        public static void Clear()
        {
            if (Casting.Active && Casting.config.view == Casting.View.Path) Stop();
            Points.Clear();
            Name = null;
            Changed();
        }

        public static void EvenOut()
        {
            CameraCurve.EvenOut(Points);
            Changed();
        }

        public static void SetLength(float seconds)
        {
            CameraCurve.SetLength(Points, Mathf.Clamp(seconds, 0.5f, 600f));
            Changed();
        }

        #endregion

        #region Playing

        public static void Toggle()
        {
            if (Playing) Stop();
            else Play();
        }

        public static void Play()
        {
            if (Points.Count < 2)
            {
                Notifications.SendFormat("red", "CAMERA PATH", "Drop at least two points first.");
                return;
            }
            if (!Casting.Open()) return;

            if (Casting.config.view != Casting.View.Path) viewBefore = Casting.config.view;
            Casting.config.view = Casting.View.Path;
            clock = 0f;
            playing = true;
            replayStarted = Replays.Playing;

            if (!withReplay) return;
            if (Replays.Playing) Replays.Restart();
            else Notifications.SendFormat("yellow", "CAMERA PATH", "The camera waits at the first point and starts with the next replay you play.");
        }

        public static void Stop()
        {
            playing = false;
            if (Casting.Active && Casting.config.view == Casting.View.Path)
                Casting.config.view = viewBefore;
        }

        /// <summary>Moves the camera along the path. It stays at the last point after the end, until you stop it or pick another view.</summary>
        public static void Follow(ref Vector3 position, ref Quaternion rotation)
        {
            if (Points.Count == 0)
            {
                Stop();
                return;
            }

            float length = Length;
            if (Playing && withReplay)
            {
                if (Replays.Playing)
                {
                    replayStarted = true;
                    clock = Replays.PlaybackTime - Points[0].time;
                }
                else if (replayStarted)
                    playing = false;
            }
            else if (Playing)
            {
                clock += Time.unscaledDeltaTime * Speeds[speed];
                if (!loop && clock >= length)
                {
                    clock = length;
                    playing = false;
                }
            }

            CameraCurve.Key point = At(Points, clock, loop && !withReplay, ease && !withReplay, gap);
            position = point.position;
            rotation = point.rotation;
            Fov = point.fov;
        }

        /// <summary>The path as it is now, by seconds from its start. Later changes to the points do not reach it.</summary>
        public static Func<float, CameraCurve.Key> Copy()
        {
            List<CameraCurve.Key> points = new List<CameraCurve.Key>(Points);
            bool repeat = loop && !withReplay, soft = ease && !withReplay;
            int last = gap;
            return seconds => At(points, seconds, repeat, soft, last);
        }

        private static CameraCurve.Key At(List<CameraCurve.Key> points, float seconds, bool repeat, bool soft, int gap)
        {
            float length = CameraCurve.Length(points, repeat, gap);
            float time = soft && !repeat && length > 0f ? CameraCurve.Ease(seconds / length) * length : seconds;
            return CameraCurve.Evaluate(points, points[0].time + time, repeat, gap);
        }

        #endregion

        #region Files

        public static void RefreshSaved()
        {
            try
            {
                Saved = Directory.Exists(Folder)
                    ? Directory.GetFiles(Folder, "*.json").Select(Path.GetFileNameWithoutExtension).OrderBy(name => name, StringComparer.OrdinalIgnoreCase).ToList()
                    : new List<string>();
            }
            catch (Exception exception) { Logs.LogError($"Could not list the camera paths: {exception.Message}"); }
            Version++;
        }

        public static bool Exists(string name) => File.Exists($"{Folder}/{Files.SanitizeFileName(name)}.json");

        public static void AskSave()
        {
            if (Points.Count == 0)
            {
                Notifications.SendFormat("red", "CAMERA PATH", "There are no points to save.");
                return;
            }

            Prompt("What should the camera path be called?", true, ("Done", () =>
            {
                string name = keyboardInput;
                if (string.IsNullOrWhiteSpace(name)) return;
                if (Exists(name))
                    Prompt($"Replace the camera path {Files.SanitizeFileName(name)}?", ("Replace", () => { if (Save(name)) RefreshPage(); }), ("Cancel", null));
                else if (Save(name))
                    RefreshPage();
            }), ("Cancel", null));
        }

        public static bool Save(string name)
        {
            if (Points.Count == 0 || string.IsNullOrWhiteSpace(name)) return false;

            name = Files.SanitizeFileName(name);
            SavedPath path = new SavedPath
            {
                map = GorillaNetworking.PhotonNetworkController.Instance?.currentJoinTrigger?.networkZone,
                points = Points.Select(point => new SavedPoint
                {
                    time = point.time,
                    position = new[] { point.position.x, point.position.y, point.position.z },
                    rotation = new[] { point.rotation.x, point.rotation.y, point.rotation.z, point.rotation.w },
                    fov = point.fov
                }).ToList()
            };

            try
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllText($"{Folder}/{name}.json", JsonConvert.SerializeObject(path, Formatting.Indented));
            }
            catch (Exception exception)
            {
                Logs.LogError($"Could not save the camera path: {exception.Message}");
                Notifications.SendFormat("red", "CAMERA PATH", "Could not save the path.");
                return false;
            }

            Name = name;
            RefreshSaved();
            Notifications.SendFormat("green", "CAMERA PATH", $"Saved {name}.");
            return true;
        }

        public static void Load(string name)
        {
            List<CameraCurve.Key> loaded = new List<CameraCurve.Key>();
            string map = null;
            try
            {
                SavedPath path = JsonConvert.DeserializeObject<SavedPath>(File.ReadAllText($"{Folder}/{name}.json"));
                map = path.map;
                foreach (SavedPoint point in path.points.OrderBy(point => point.time))
                {
                    if (point.position.Length != 3 || point.rotation.Length != 4 || !point.position.Concat(point.rotation).Append(point.time).Append(point.fov).All(float.IsFinite))
                        throw new InvalidDataException("A point has broken numbers.");

                    loaded.Add(new CameraCurve.Key
                    {
                        time = point.time,
                        position = new Vector3(point.position[0], point.position[1], point.position[2]),
                        rotation = new Quaternion(point.rotation[0], point.rotation[1], point.rotation[2], point.rotation[3]).normalized,
                        fov = Mathf.Clamp(point.fov, 1f, 179f)
                    });
                }
            }
            catch (Exception exception)
            {
                Logs.LogError($"Could not load the camera path: {exception.Message}");
                Notifications.SendFormat("red", "CAMERA PATH", "Could not load that path.");
                return;
            }

            Clear();
            Points.AddRange(loaded);
            Selected = Points.Count - 1;
            Name = name;
            Changed();
            Notifications.SendFormat("green", "CAMERA PATH", $"Loaded {name}, {loaded.Count} points{(string.IsNullOrEmpty(map) ? "" : $", made in {map}")}.");
        }

        public static void AskDeleteSaved()
        {
            string name = Name;
            if (name == null || !Exists(name))
            {
                Notifications.SendFormat("red", "CAMERA PATH", "Load the path you want to delete first.");
                return;
            }

            Prompt($"Delete the camera path {name}?", ("Delete", () =>
            {
                try { File.Delete($"{Folder}/{name}.json"); }
                catch (Exception exception) { Logs.LogError($"Could not delete the camera path: {exception.Message}"); }
                Clear();
                RefreshPage();
            }), ("Cancel", null));
        }

        public static void AskLength() =>
            Prompt($"How many seconds should the path take? It takes {CameraCurve.Length(Points, false, 0f):0.#} now.", true, ("Done", () =>
            {
                if (float.TryParse(keyboardInput, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float seconds) && float.IsFinite(seconds) && seconds > 0f)
                    SetLength(seconds);
            }), ("Cancel", null));

        public static void OpenFolder()
        {
            Directory.CreateDirectory(Folder);
            Files.Start(Path.GetFullPath(Folder));
        }

        private const string Page = "Camera Path Category";
        private static Module[] controls;

        public static void OpenPage()
        {
            FillPage();
            Manager.CurrentCategoryName = Page;
        }

        private static void RefreshPage()
        {
            FillPage();
            if (menu != null && Manager.CurrentCategoryName == Page)
                Frontend.Core.ReloadMenu();
        }

        private static void FillPage()
        {
            RefreshSaved();
            controls ??= Manager.modules[Page];
            Manager.modules[Page] = controls.Concat(Saved.Select(name => new Module
            {
                name = "LoadCameraPath" + name, displayName = name, method = () => Load(name), isTogglable = false, excludeFromSave = true, toolTip = "Loads this camera path.", legal = true
            })).ToArray();
        }

        #endregion

        #region Markers

        /// <summary>The points and the line. Only the player sees them, the casting camera skips them while it draws.</summary>
        public static Renderer[] Markers { get; private set; } = Array.Empty<Renderer>();

        // Without a headset the computer screen is the only place to see the points while placing them
        public static bool OnScreen => !Playing && (showOnScreen || !XRSettings.isDeviceActive);

        private static GameObject holder;
        private static readonly List<Transform> labels = new List<Transform>();
        private static int shownVersion = -1;
        private static bool shownLoop;

        public static void UpdateMarkers()
        {
            if (Points.Count == 0)
            {
                if (holder != null) RemoveMarkers();
                return;
            }

            if (holder == null || shownVersion != Version || shownLoop != (loop && !withReplay))
                BuildMarkers();

            Vector3 eyes = XRSettings.isDeviceActive ? References.HeadCollider.transform.position : Casting.Position;
            foreach (Transform label in labels)
            {
                Vector3 away = label.position - eyes;
                if (away.sqrMagnitude > 0.0001f) label.rotation = Quaternion.LookRotation(away);
            }
        }

        public static void RemoveMarkers()
        {
            if (holder != null) Object.Destroy(holder);
            holder = null;
            labels.Clear();
            Markers = Array.Empty<Renderer>();
        }

        private static Material Paint(Color color)
        {
            Material material = new Material(GameObj.FindShader("GUI/Text Shader")) { color = color };
            OwnedAssets.Track(holder, material);
            return material;
        }

        private static void BuildMarkers()
        {
            RemoveMarkers();
            shownVersion = Version;
            shownLoop = loop && !withReplay;
            holder = new GameObject("iiMenu_CameraPath");

            Color accent = buttonColors[1].GetCurrentColor();
            accent.a = 0.9f;
            Material plain = Paint(accent), picked = Paint(new Color32(90, 220, 120, 255));
            float size = References.Player.scale;

            for (int i = 0; i < Points.Count; i++)
            {
                Transform point = new GameObject("Point").transform;
                point.SetParent(holder.transform, false);
                point.SetPositionAndRotation(Points[i].position, Points[i].rotation);
                point.localScale = Vector3.one * size;
                Material material = i == Selected ? picked : plain;
                Block(point, Vector3.zero, new Vector3(0.08f, 0.06f, 0.1f), material);
                Block(point, new Vector3(0f, 0f, 0.09f), new Vector3(0.03f, 0.03f, 0.08f), material);

                TextMeshPro label = new GameObject("Number").AddComponent<TextMeshPro>();
                label.transform.SetParent(holder.transform, false);
                label.transform.position = Points[i].position + Vector3.up * (0.13f * size);
                label.transform.localScale = Vector3.one * size;
                label.SafeSetFont(activeFont);
                label.SafeSetFontStyle(activeFontStyle);
                label.fontSize = 1f;
                label.alignment = TextAlignmentOptions.Center;
                label.color = i == Selected ? picked.color : textColors[1].GetCurrentColor();
                label.text = Strings.FollowMenuSettings($"{i + 1}\n<size=50%>{Points[i].time:0.0}s</size>", false);
                label.rectTransform.sizeDelta = new Vector2(1f, 0.3f);
                labels.Add(label.transform);
            }

            if (Points.Count > 1)
            {
                int parts = Points.Count - (shownLoop ? 0 : 1);
                int samples = Mathf.Clamp(600 / parts, 4, 24);
                Vector3[] line = new Vector3[parts * samples + 1];
                for (int i = 0; i < parts; i++)
                {
                    float from = Points[i].time, to = i + 1 < Points.Count ? Points[i + 1].time : from + gap;
                    for (int s = 0; s < samples; s++)
                        line[i * samples + s] = CameraCurve.Evaluate(Points, Mathf.Lerp(from, to, s / (float)samples), shownLoop, gap).position;
                }
                line[line.Length - 1] = shownLoop ? Points[0].position : Points[Points.Count - 1].position;

                LineRenderer path = holder.AddComponent<LineRenderer>();
                path.sharedMaterial = plain;
                path.startWidth = path.endWidth = 0.015f * size;
                path.positionCount = line.Length;
                path.SetPositions(line);
            }

            foreach (Transform part in holder.GetComponentsInChildren<Transform>())
                part.gameObject.layer = LightingPass.OverlayLayer;
            Markers = holder.GetComponentsInChildren<Renderer>();
        }

        private static void Block(Transform parent, Vector3 position, Vector3 size, Material material)
        {
            GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(block.GetComponent<Collider>());
            block.transform.SetParent(parent, false);
            block.transform.localPosition = position;
            block.transform.localScale = size;
            block.GetComponent<Renderer>().sharedMaterial = material;
        }

        #endregion
    }
}
