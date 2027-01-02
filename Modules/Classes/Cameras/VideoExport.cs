/*
 * ii's Stupid Menu  Modules/Classes/Camera/VideoExport.cs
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
using iiMenu.Modules.Classes.Scenery;
using iiMenu.Modules.Classes.Toys;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Interface;
using iiMenu.Libraries.YtDlp;
using iiMenu.Modules.Categories;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR;
using static iiMenu.Frontend.Prompts;
using static iiMenu.Frontend.Settings;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Cameras
{
    /// <summary>Saves a replay or a camera path as a video, one exact step at a time, with its own hidden camera.</summary>
    public static class VideoExport
    {
        public enum View { Behind, Eyes, Path, Screen }
        public static readonly string[] ViewNames = { "Behind Player", "Player's Eyes", "Camera Path", "Screen Camera" };
        public static readonly string[] SizeNames = { "720p", "1080p", "1440p", "4K" };
        private static readonly int[] sizes = { 720, 1080, 1440, 2160 };
        public static readonly string[] RateNames = { "30", "60", "120" };
        private static readonly int[] rates = { 30, 60, 120 };
        public static readonly string[] ShapeNames = { "16:9", "9:16", "1:1", "360", "3D", "3D 180" };
        public static readonly string[] QualityNames = { "Small", "Good", "Best" };
        public static readonly string[] BlurNames = { "Off", "Light", "Smooth" };
        private static readonly int[] blurs = { 1, 4, 8 };

        public static int view, size = 1, rate = 1, shape, quality = 1, blur;
        public static bool pictures, showMenu, hideNames, noSound, software;
        private static string playerName;

        private const string Button = "Export Video";
        private const long Gigabyte = 1L << 30;

        private static float rangeStart, rangeEnd = -1f;

        /// <summary>The hidden camera, or null while nothing is exported.</summary>
        public static Camera Camera { get; private set; }
        /// <summary>The progress, for the replay's panel.</summary>
        public static string Status { get; private set; }

        private static string Folder => Path.GetFullPath($"{PluginInfo.BaseDirectory}/Videos/Exports");

        private static bool running;
        private static CancellationTokenSource stop;
        private static VideoRecorder recorder;
        private static readonly List<string> leftovers = new List<string>();

        private static void Say(string color, string message) => Notifications.SendFormat(color, "VIDEO", message);

        #region Settings

        public static void ResetRange()
        {
            rangeStart = 0f;
            rangeEnd = -1f;
        }

        public static void ClearRange()
        {
            ResetRange();
            Say("green", "The whole replay will be exported.");
        }

        public static void SetRange(bool end)
        {
            if (!Replays.Playing || running)
            {
                Say("red", "Play a replay first, and press this at the right moment.");
                return;
            }

            float now = Replays.PlaybackTime, length = Replays.Current.length;
            if (end) rangeEnd = now;
            else rangeStart = now;
            if (rangeEnd >= 0f && rangeEnd <= rangeStart)
            {
                if (end) rangeStart = 0f;
                else rangeEnd = -1f;
            }
            Say("green", $"Exports from {rangeStart:0.0} to {(rangeEnd < 0f ? length : rangeEnd):0.0} seconds.");
        }

        private static List<Replays.PlayerState> People() =>
            Replays.Current?.states.SelectMany(state => state.players).GroupBy(player => player.actor).Select(group => group.First()).ToList() ?? new List<Replays.PlayerState>();

        public static string[] PlayerNames() =>
            new[] { "Who Recorded It" }.Concat(People().Select(player => Strings.NoRichtextTags(player.name ?? "")).Where(name => name != "").Distinct()).ToArray();

        public static void PickPlayer(int index) => playerName = index == 0 ? null : PlayerNames()[index];

        public static void OpenFolder()
        {
            Directory.CreateDirectory(Folder);
            Files.Start(Folder);
        }

        #endregion

        #region Running

        public static void Begin()
        {
            if (running) return;
            if (!Prepare(out string problem))
            {
                if (problem != null) Say("red", problem);
                Coroutines.instance.StartCoroutine(TurnOff());
                return;
            }

            running = true;
            stop = new CancellationTokenSource();
            Status = "Getting ready";
            Coroutines.instance.StartCoroutine(Guard(Run(stop.Token)));
        }

        /// <summary>Stops at once and removes the unfinished video. Pictures that are done stay.</summary>
        public static void Cancel()
        {
            if (!running) return;
            Say("yellow", "Stopped the export.");
            Clean();
        }

        private static bool Prepare(out string problem)
        {
            problem = null;
            if (TPC == null) problem = "Your computer's camera is not ready yet.";
            else if (view == (int)View.Path && CameraPaths.Points.Count < 2) problem = "Drop at least two path points, or pick another export camera.";
            if (problem != null) return false;

            bool pathOnly = view == (int)View.Path && !CameraPaths.withReplay;
            if (!Replays.Playing && !pathOnly)
            {
                if (!Replays.PlayedBefore)
                {
                    problem = "Play the replay you want to export first.";
                    return false;
                }
                Replays.PlayLast();
                if (!Replays.Playing) return false;
            }

            try
            {
                Directory.CreateDirectory(Folder);
                if (FreeSpace() < Gigabyte) problem = "There is less than 1 GB free on this disk.";
            }
            catch (Exception exception)
            {
                Logs.LogError($"Could not use the video folder: {exception}");
                problem = "Could not use the video folder.";
            }
            if (problem != null) return false;

            if (File.Exists(YtDlp.FfmpegPath)) return true;
            Prompt("Exporting needs ffmpeg, a free program that makes the video. Download it from gyan.dev? It is about 100 MB.",
                ("Download", () => Coroutines.instance.StartCoroutine(YtDlp.DownloadFfmpeg(ok =>
                {
                    if (ok) Say("green", "ffmpeg is ready. Turn on Export Video again.");
                }))), ("Cancel", null));
            return false;
        }

        private static long FreeSpace() => new DriveInfo(Path.GetPathRoot(Folder)).AvailableFreeSpace;

        // A mod can't turn itself off while it is being turned on
        private static IEnumerator TurnOff()
        {
            yield return null;
            if (Manager.GetIndex(Button).enabled) Manager.Toggle(Button);
        }

        private static IEnumerator Guard(IEnumerator work)
        {
            CancellationToken token = stop.Token;
            while (!token.IsCancellationRequested)
            {
                object current;
                try
                {
                    if (!work.MoveNext()) break;
                    current = work.Current;
                }
                catch (Exception exception)
                {
                    Logs.LogError($"Could not export the video: {exception}");
                    Say("red", "The export failed. The log has the details.");
                    break;
                }
                yield return current;
            }

            if (token.IsCancellationRequested) yield break;
            Clean();
            if (Manager.GetIndex(Button).enabled) Manager.Toggle(Button);
        }

        private static void Clean()
        {
            running = false;
            stop?.Cancel();
            recorder?.Dispose();
            recorder = null;
            faces = null;

            RenderPipelineManager.beginCameraRendering -= BeforeCamera;
            RenderPipelineManager.endCameraRendering -= AfterCamera;
            ShowHidden();
            if (Camera != null) Object.Destroy(Camera.gameObject);
            Camera = null;
            if (panel != null) Object.Destroy(panel);
            panel = null;
            replay = null;
            path = null;
            liveParts.Clear();
            panelParts = headParts = Array.Empty<Renderer>();
            Replays.Release();
            Status = null;

            string[] files = leftovers.ToArray();
            leftovers.Clear();
            if (files.Length > 0) Task.Run(() => Delete(files));
        }

        // The sound and the last step may still hold these for a moment after they were told to stop
        private static void Delete(string[] files)
        {
            foreach (string file in files)
            {
                for (int tries = 0; tries < 20 && File.Exists(file); tries++)
                {
                    try { File.Delete(file); }
                    catch (Exception exception)
                    {
                        Logs.Debug(exception);
                        Thread.Sleep(250);
                    }
                }
            }
        }

        /// <summary>For when the menu or the game closes.</summary>
        public static void Shutdown()
        {
            if (running) Clean();
        }

        private static IEnumerator Wait(Task task)
        {
            while (!task.IsCompleted) yield return null;
            if (task.IsFaulted) throw task.Exception.GetBaseException();
        }

        private static IEnumerator Run(CancellationToken token)
        {
            string ffmpeg = YtDlp.FfmpegPath;
            bool images = pictures, silent = noSound;
            int width = shape == 0 ? sizes[size] * 16 / 9 : sizes[size], height = shape == 1 ? sizes[size] * 16 / 9 : sizes[size], fps = rates[rate];
            PhotoKind kind = (PhotoKind)Mathf.Max(0, shape - 2);
            if (kind != PhotoKind.Flat)
            {
                width = sizes[size] * 16 / 9 / 32 * 32;
                height = kind == PhotoKind.Stereo ? width / 2 * 9 / 16 : width / 2;
            }
            if (PhotoFaces.NeedsShader(kind))
            {
                float until = Time.realtimeSinceStartup + 30f;
                SceneryFiles.Load("The video", () => { });
                while (SceneryFiles.Shader == null && Time.realtimeSinceStartup < until) yield return null;
                if (SceneryFiles.Shader == null) throw new IOException("The files for round videos did not load");
            }

            replay = Replays.Current;
            start = replay == null ? 0f : Mathf.Clamp(rangeStart, 0f, replay.length);
            float length = replay == null ? CameraPaths.Length / CameraPaths.Speeds[CameraPaths.speed] : (rangeEnd < 0f ? replay.length : Mathf.Min(rangeEnd, replay.length)) - start;
            int frames = Mathf.Max(1, Mathf.RoundToInt(length * fps));
            shownView = (View)view;
            shownRate = fps;
            namesHidden = hideNames;
            if (shownView == View.Path)
            {
                path = CameraPaths.Copy();
                pathFollows = replay != null && CameraPaths.withReplay;
                pathStart = CameraPaths.Points[0].time;
                pathSpeed = CameraPaths.Speeds[CameraPaths.speed];
            }
            seen = new (Vector3, Quaternion)[frames];
            if (replay != null) PickTarget();

            string name = VideoFile.Unused($"{Folder}{Path.DirectorySeparatorChar}{DateTime.Now:yyyy-MM-dd_HH-mm-ss}{PhotoFaces.Ending(kind)}{(images ? "" : ".mp4")}");
            string video = VideoFile.Unused(name + ".part"), sound = VideoFile.Unused(images ? Path.Combine(name, "sound.wav") : name + ".wav");

            BuildCamera(width, height);
            BuildPanel();
            List<Replays.Tap> taps = silent || replay == null ? new List<Replays.Tap>() : replay.taps.Where(tap => tap.time >= start - 1f && tap.time < start + length).ToList();
            foreach (Replays.Tap tap in taps) ClipOf(tap)?.LoadAudioData();

            string encoder = null;
            if (!images)
            {
                bool hardware = !software;
                int level = quality;
                Task<string> find = Task.Run(() => VideoFile.FindEncoder(ffmpeg, width, height, fps, level, hardware, token));
                IEnumerator finding = Wait(find);
                while (finding.MoveNext()) yield return null;
                encoder = find.Result;
                leftovers.Add(video);
            }
            else Directory.CreateDirectory(name);

            VideoFile file = new VideoFile(ffmpeg, images ? VideoFile.PictureArguments(width, height, fps, name) : VideoFile.VideoArguments(width, height, fps, encoder, video));
            recorder = new VideoRecorder(Camera, width, height, fps, blurs[blur], file, GameObj.FindShader("UI/Default"), GameObj.FindShader("Hidden/Internal-Colored"), faces = kind == PhotoKind.Flat ? null : new PhotoFaces(kind, Camera, width, height, true));
            RenderPipelineManager.beginCameraRendering += BeforeCamera;
            RenderPipelineManager.endCameraRendering += AfterCamera;

            bool withReplay = replay != null;
            void Show(double time)
            {
                if (withReplay && Replays.Current == replay) Replays.Hold(start + (float)time);
            }

            IEnumerator warming = recorder.WarmUp(1.5f, Show);
            while (warming.MoveNext()) yield return warming.Current;

            float began = Time.realtimeSinceStartup, nextLook = 0f;
            bool full = false;
            IEnumerator recording = recorder.Record(frames, Show, () => full);
            while (recording.MoveNext())
            {
                if (withReplay && Replays.Current != replay)
                {
                    Say("red", "The replay was closed, so the export stopped.");
                    yield break;
                }

                float now = Time.realtimeSinceStartup;
                if (now >= nextLook)
                {
                    nextLook = now + 0.5f;
                    bool low = FreeSpace() < Gigabyte * (full ? 3 : 2) / 2;
                    if (low && !full) Say("red", "The disk is nearly full. The export waits until there is more space.");
                    full = low;

                    int done = file.Written;
                    float left = done > 0 ? (now - began) / done * (frames - done) : 0f;
                    Status = $"{(full ? "WAITING FOR DISK SPACE" : "EXPORTING")} {done * 100L / frames}%\n<size=60%>{done} / {frames} pictures{(done > fps / 2 ? $"\n{Clock(left)} left" : "")}\nTurn off Export Video to stop</size>";
                    RefreshPanel();
                }
                yield return recording.Current;
            }

            if (file.Error != null) throw new IOException(file.Error);
            if (file.Written != frames) throw new IOException($"Only {file.Written} of {frames} pictures were written");
            Status = "FINISHING";
            RefreshPanel();

            List<VideoSound.Source> sources = withReplay && !silent ? Sounds(taps) : new List<VideoSound.Source>();
            bool heard = sources.Count > 0;
            (Vector3, Quaternion)[] ears = seen;
            double seconds = frames / (double)fps;
            if (heard && !images) leftovers.Add(sound);
            if (!images) leftovers.Add(name);

            string problem = null;
            IEnumerator joining = Wait(Task.Run(() =>
            {
                if (heard) VideoSound.SaveWav(sound, VideoSound.Mix(sources, seconds, time => ears[Mathf.Clamp((int)(time * fps), 0, ears.Length - 1)]));
                if (!images) problem = VideoFile.Run(ffmpeg, VideoFile.JoinArguments(video, heard ? sound : null, name), 600, token);
            }));
            while (joining.MoveNext()) yield return null;
            if (problem != null) throw new IOException(problem);

            leftovers.Remove(name);
            Say("green", $"Saved {Path.GetFileName(name)}{(withReplay && !silent && !heard ? ". The replay has no sound in this part" : "")}.");
            Files.Start(images ? name : Folder);
        }

        private static string Clock(float seconds) => $"{(int)seconds / 60}:{(int)seconds % 60:00}";

        #endregion

        #region Camera

        private static Replays.Replay replay;
        private static float start;
        private static (Vector3 position, Quaternion rotation)[] seen;
        private static int targetActor;
        private static double lastTime;
        private static bool placed;
        private static PhotoFaces faces;
        private static View shownView;
        private static int shownRate;
        private static bool namesHidden;
        private static Func<float, CameraCurve.Key> path;
        private static bool pathFollows;
        private static float pathStart, pathSpeed;

        private static void PickTarget()
        {
            List<Replays.PlayerState> people = People();
            targetActor = people.FirstOrDefault(player => playerName != null && Strings.NoRichtextTags(player.name ?? "") == playerName)?.actor ?? replay.localActor;
            if (Replays.RigOf(targetActor) == null)
                targetActor = people.FirstOrDefault(player => Replays.RigOf(player.actor) != null)?.actor ?? targetActor;
        }

        private static void BuildCamera(int width, int height)
        {
            Camera = new GameObject("iiMenu_VideoCamera").AddComponent<Camera>();
            Camera.CopyFrom(TPC);
            Camera.enabled = false;
            Camera.stereoTargetEye = StereoTargetEyeMask.None;
            Camera.rect = new Rect(0f, 0f, 1f, 1f);
            Camera.aspect = width / (float)height;
            if (!showMenu) Camera.cullingMask &= ~LightingPass.OverlayMask;

            UniversalAdditionalCameraData from = TPC.GetUniversalAdditionalCameraData(), to = Camera.GetUniversalAdditionalCameraData();
            to.renderPostProcessing = from.renderPostProcessing;
            to.renderShadows = from.renderShadows;
            to.volumeLayerMask = from.volumeLayerMask;
            to.allowXRRendering = false;
            placed = false;
        }

        // The arms and heads of this moment are only ready once the cameras start to draw
        private static void BeforeCamera(ScriptableRenderContext context, Camera camera)
        {
            if (recorder == null) return;
            if (camera != Camera)
            {
                if (faces?.Has(camera) == true) HideParts();
                return;
            }
            ShowHidden();
            if (!showMenu) LightingOverlay.Refresh();

            double time = recorder.Time;
            Place(time);
            int frame = Mathf.Clamp((int)(time * shownRate + 0.001), 0, seen.Length - 1);
            seen[frame] = (Camera.transform.position, Camera.transform.rotation);
            lastTime = time;
            HideParts();
        }

        private static void Place(double time)
        {
            Important.CameraPose(out Vector3 position, out Quaternion rotation, out float fov, out float nearClip);
            VRRig rig = replay == null ? null : Replays.RigOf(targetActor);

            if (shownView == View.Path)
            {
                CameraCurve.Key point = path(pathFollows ? start + (float)time - pathStart : (float)time * pathSpeed);
                position = point.position;
                rotation = point.rotation;
                fov = point.fov;
            }
            else if (shownView != View.Screen && rig != null)
            {
                Transform head = rig.headMesh.transform;
                if (shownView == View.Eyes)
                {
                    position = head.TransformPoint(new Vector3(0f, 0.25f, 0.25f));
                    rotation = head.rotation;
                    nearClip = 0.01f;
                }
                else
                {
                    Vector3 ahead = Vector3.ProjectOnPlane(head.forward, Vector3.up);
                    Quaternion facing = ahead.sqrMagnitude > 0.001f ? Quaternion.LookRotation(ahead) : Quaternion.identity;
                    Vector3 goal = head.position + facing * new Vector3(0f, 0.3f, -2f) * rig.scaleFactor;
                    Vector3 from = Camera.transform.position;
                    position = placed && Vector3.Distance(from, goal) < 10f ? Vector3.Lerp(from, goal, 1f - Mathf.Exp(-8f * (float)Math.Max(0.0, time - lastTime))) : goal;
                    rotation = Quaternion.LookRotation(head.position - position);
                }
            }

            Camera.transform.SetPositionAndRotation(position, rotation);
            Camera.fieldOfView = fov;
            Camera.nearClipPlane = nearClip;
            faces?.Place(Camera, ToyPlayer.Ready ? ToyPlayer.Scale : 1f);
            placed = true;
        }

        private static readonly List<Renderer> hidden = new List<Renderer>();
        private static readonly Dictionary<VRRig, Renderer[]> liveParts = new Dictionary<VRRig, Renderer[]>();
        private static Renderer[] panelParts = Array.Empty<Renderer>(), headParts = Array.Empty<Renderer>();
        private static readonly List<VRRig> shownRigs = new List<VRRig>();
        private static int turn;

        // Only off while the hidden camera draws, so the headset and the computer's screen keep everything
        private static void HideParts()
        {
            Hide(panelParts);

            shownRigs.Clear();
            shownRigs.AddRange(Players.ActiveRigs);
            if (!shownRigs.Contains(References.LocalRig)) shownRigs.Add(References.LocalRig);
            if (replay != null)
            {
                // One player a frame gets looked at again, for new cosmetics
                VRRig next = shownRigs[turn++ % shownRigs.Count];
                foreach (VRRig rig in shownRigs)
                {
                    if (rig == next || !liveParts.ContainsKey(rig)) liveParts[rig] = rig.GetComponentsInChildren<Renderer>(true);
                    Hide(liveParts[rig]);
                }
                shownRigs.Clear();
                Replays.AddPlaybackRigs(shownRigs);

                VRRig target = shownView == View.Eyes ? Replays.RigOf(targetActor) : null;
                if (target != null)
                {
                    if (headParts.Length == 0 || turn % 90 == 0) headParts = target.headMesh.GetComponentsInChildren<Renderer>(true);
                    Hide(headParts);
                }
            }

            if (!namesHidden) return;
            foreach (VRRig rig in shownRigs)
                if (rig.playerText1 != null && rig.playerText1.TryGetComponent(out Renderer text)) Hide(text);
        }

        private static void Hide(Renderer[] parts)
        {
            foreach (Renderer part in parts) Hide(part);
        }

        private static void Hide(Renderer part)
        {
            if (part == null || part.forceRenderingOff) return;
            part.forceRenderingOff = true;
            hidden.Add(part);
        }

        private static void AfterCamera(ScriptableRenderContext context, Camera camera) => ShowHidden();

        private static void ShowHidden()
        {
            foreach (Renderer part in hidden)
                if (part != null) part.forceRenderingOff = false;
            hidden.Clear();
        }

        #endregion

        #region Progress

        private static GameObject panel;
        private static TMP_Text panelText;

        // A replay already has a panel in front of you
        private static void BuildPanel()
        {
            if (XRSettings.isDeviceActive)
            {
                if (replay != null) return;
                panel = new GameObject("iiMenu_VideoProgress");
                panelText = Replays.CreateText(panel.transform, 1.2f);
                Transform head = References.HeadCollider.transform;
                panel.transform.position = head.position + Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized * 1.5f + Vector3.up * 0.3f;
            }
            else
            {
                panel = Important.DesktopCanvas("iiMenu_VideoProgress");
                TextMeshProUGUI text = new GameObject("Text").AddComponent<TextMeshProUGUI>();
                text.transform.SetParent(panel.transform, false);
                text.SafeSetFont(Frontend.Resources.Fonts.activeFont);
                text.SafeSetFontStyle(Frontend.Resources.Fonts.activeFontStyle);
                text.fontSize = 30f;
                text.alignment = TextAlignmentOptions.Bottom;
                text.raycastTarget = false;
                text.rectTransform.anchorMin = Vector2.zero;
                text.rectTransform.anchorMax = Vector2.one;
                text.rectTransform.offsetMin = new Vector2(0f, 40f);
                text.rectTransform.offsetMax = Vector2.zero;
                panelText = text;
            }
            RefreshPanel();
        }

        private static void RefreshPanel()
        {
            if (panel != null)
            {
                panelText.text = Status;
                if (XRSettings.isDeviceActive)
                    panel.transform.rotation = Quaternion.LookRotation(panel.transform.position - References.HeadCollider.transform.position);
            }
            panelParts = (panel != null ? panel.GetComponentsInChildren<Renderer>() : Array.Empty<Renderer>()).Concat(Replays.PanelParts).ToArray();
        }

        #endregion

        #region Sound

        private static AudioClip ClipOf(Replays.Tap tap)
        {
            List<GorillaLocomotion.GTPlayer.MaterialData> surfaces = References.Player.materialData;
            if (tap.clip < 0 || tap.clip >= surfaces.Count) return null;
            return surfaces[tap.clip].overrideAudio ? surfaces[tap.clip].audio : surfaces[0].audio;
        }

        private static List<VideoSound.Source> Sounds(List<Replays.Tap> taps)
        {
            double begin = start;
            Dictionary<int, List<Replays.Frame>> moves = replay.frames.GroupBy(frame => frame.actor).ToDictionary(group => group.Key, group => group.ToList());
            List<VideoSound.Source> sources = new List<VideoSound.Source>();

            foreach (KeyValuePair<int, List<Replays.Frame>> player in moves)
            {
                float[] voice = Replays.VoiceOf(player.Key);
                if (voice != null)
                    sources.Add(new VideoSound.Source { samples = voice, rate = Replays.VoiceRate, start = -begin, place = time => PlaceOf(player.Value, (float)(time + begin)) });
            }

            Dictionary<AudioClip, float[]> read = new Dictionary<AudioClip, float[]>();
            foreach (Replays.Tap tap in taps)
            {
                AudioClip clip = ClipOf(tap);
                if (clip == null || !moves.TryGetValue(tap.actor, out List<Replays.Frame> frames)) continue;
                if (!read.TryGetValue(clip, out float[] samples))
                {
                    read[clip] = samples = Read(clip);
                    if (samples == null) Logs.LogWarning($"The sound {clip.name} can't be read and is missing from the video");
                }
                if (samples == null) continue;

                Vector3 place = PlaceOf(frames, tap.time);
                sources.Add(new VideoSound.Source { samples = samples, rate = clip.frequency, start = tap.time - begin, volume = tap.volume, place = time => place });
            }
            return sources;
        }

        private static float[] Read(AudioClip clip)
        {
            float[] data = new float[clip.samples * clip.channels];
            if (data.Length == 0 || !clip.GetData(data, 0)) return null;
            if (clip.channels == 1) return data;

            float[] mono = new float[clip.samples];
            for (int i = 0; i < data.Length; i++)
                mono[i / clip.channels] += data[i] / clip.channels;
            return mono;
        }

        private static Vector3 PlaceOf(List<Replays.Frame> frames, float time)
        {
            int at = Replays.IndexAt(frames, time);
            Replays.Frame a = frames[at], b = frames[Mathf.Min(at + 1, frames.Count - 1)];
            return Vector3.Lerp(new Vector3(a.pose[0], a.pose[1], a.pose[2]), new Vector3(b.pose[0], b.pose[1], b.pose[2]), Mathf.InverseLerp(a.time, b.time, time));
        }

        #endregion
    }
}
