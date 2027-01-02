/*
 * ii's Stupid Menu  Libraries/Core/Replays.cs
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


using iiMenu.Modules.Classes.Cameras;
using GorillaNetworking;
using HarmonyLib;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Audio;
using iiMenu.Libraries.Interface;
using iiMenu.Modules;
using iiMenu.Modules.Classes;
using Photon.Pun;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using Valve.Newtonsoft.Json;
using static iiMenu.Libraries.Controls.Controllers;
using Object = UnityEngine.Object;
using ReplayVoiceSource = iiMenu.Libraries.Audio.Voice;
using TextMeshPro = TMPro.TextMeshPro;

namespace iiMenu.Libraries.Core
{
    public static class Replays
    {
        private const float FrameRate = 30f;
        public const int VoiceRate = 16000;
        private const int Stride = 25;

        public class Frame
        {
            public float time;
            public int actor;
            public int material;
            public float[] pose;
        }

        public class Network
        {
            public float time;
            public int actor;
            public float[] position;
            public float[] rotation;
        }

        public class Tap
        {
            public float time;
            public int actor;
            public int clip;
            public bool left;
            public float volume;
        }

        public class VoiceChunk
        {
            public float time;
            public int actor;
            public byte[] pcm;
        }

        public class PlayerState
        {
            public int actor;
            public string name;
            public string userId;
            public float[] color;
            public int fps;
            public int ping;
            public string[] cosmetics;
        }

        public class State
        {
            public float time;
            public string mode;
            public bool isTag;
            public int it;
            public List<int> infected;
            public List<PlayerState> players;
        }

        public class Event
        {
            public float time;
            public int actor;
            public string name;
            public string userId;
            public bool joined;
        }

        public class Replay
        {
            public int version = 1;
            public string created;
            public string room;
            public string map;
            public int localActor;
            public float length;
            public List<Frame> frames = new List<Frame>();
            public List<Network> network = new List<Network>();
            public List<Tap> taps = new List<Tap>();
            public List<VoiceChunk> voice = new List<VoiceChunk>();
            public List<State> states = new List<State>();
            public List<Event> events = new List<Event>();
        }

        public static int clipLength = 30;
        private static bool loop;

        private static readonly Stopwatch clock = Stopwatch.StartNew();
        private static Replay buffer = new Replay();
        private static readonly object voiceLock = new object();
        private static bool recording;
        private static bool clickHeld;
        private static float nextFrame;
        private static float nextState;

        private static float Now => (float)clock.Elapsed.TotalSeconds;
        private static string Folder => $"{PluginInfo.BaseDirectory}/Replays";

        #region Recording

        public static void StartRecording()
        {
            if (recording)
                return;

            recording = true;
            buffer = new Replay();
            ReplayVoiceSource.OnVoiceFrame += RemoteVoice;
            ManagerRegistry.NetworkSystem.OnPlayerJoined += PlayerJoined;
            ManagerRegistry.NetworkSystem.OnPlayerLeft += PlayerLeft;
        }

        public static void StopRecording()
        {
            if (!recording)
                return;

            recording = false;
            ReplayVoiceSource.OnVoiceFrame -= RemoteVoice;
            ManagerRegistry.NetworkSystem.OnPlayerJoined -= PlayerJoined;
            ManagerRegistry.NetworkSystem.OnPlayerLeft -= PlayerLeft;
            Voices.Instance?.PostProcessors.Remove("Replay");
            buffer = new Replay();
        }

        public static void RecordUpdate()
        {
            if (!recording)
                return;

            if (Voices.Instance != null)
                Voices.Instance.PostProcessors["Replay"] = localVoice;

            bool click = rightJoystickClick;
            if (click && !clickHeld && ManagerRegistry.NetworkSystem.InRoom)
                Save();
            clickHeld = click;

            if (!ManagerRegistry.NetworkSystem.InRoom || Now < nextFrame)
                return;

            nextFrame = Now + 1f / FrameRate;

            foreach (VRRig rig in Rigs())
            {
                NetPlayer player = PlayerOf(rig);
                if (player == null)
                    continue;

                float[] pose = new float[Stride];
                Put(pose, 0, rig.transform);
                Put(pose, 7, rig.head.rigTarget.rotation);
                Put(pose, 11, rig.leftHand.rigTarget);
                Put(pose, 18, rig.rightHand.rigTarget);
                buffer.frames.Add(new Frame { time = Now, actor = player.ActorNumber, material = rig.setMatIndex, pose = pose });
            }

            if (Now >= nextState)
            {
                nextState = Now + 1f;
                buffer.states.Add(CaptureState());
                Trim();
            }
        }

        private static readonly List<VRRig> rigs = new List<VRRig>();

        private static List<VRRig> Rigs()
        {
            rigs.Clear();
            rigs.AddRange(Players.ActiveRigs);
            if (!rigs.Contains(References.LocalRig))
                rigs.Add(References.LocalRig);

            return rigs;
        }

        private static NetPlayer PlayerOf(VRRig rig)
        {
            if (rig == null)
                return null;

            if (rig.isLocal)
                return NetworkSystem.Instance.LocalPlayer;

            return rig.Creator;
        }

        private static State CaptureState()
        {
            State state = new State { time = Now, it = -1, infected = new List<int>(), players = new List<PlayerState>() };
            GorillaGameManager manager = GorillaGameManager.instance;
            if (manager != null)
                state.mode = manager.GameModeName();

            if (manager is GorillaTagManager tag)
            {
                state.isTag = tag.isCurrentlyTag;
                state.it = tag.currentIt?.ActorNumber ?? -1;
                state.infected = tag.currentInfected.Where(player => player != null).Select(player => player.ActorNumber).ToList();
            }

            foreach (VRRig rig in Rigs())
            {
                NetPlayer player = PlayerOf(rig);
                if (player == null)
                    continue;

                PlayerState info = new PlayerState
                {
                    actor = player.ActorNumber,
                    name = player.NickName,
                    userId = player.UserId,
                    color = new[] { rig.playerColor.r, rig.playerColor.g, rig.playerColor.b }
                };

                try
                {
                    info.fps = rig.GetFPS();
                    info.ping = rig.GetPing();
                    info.cosmetics = rig.cosmeticSet.items.Select(item => item.itemName).ToArray();
                }
                catch (Exception exception) { Logs.Debug(exception); }

                state.players.Add(info);
            }

            return state;
        }

        public static void RecordNetwork(VRRig rig)
        {
            if (!recording || rig.Creator == null)
                return;

            Vector3 position = rig.syncPos;
            Quaternion rotation = rig.syncRotation;
            buffer.network.Add(new Network
            {
                time = Now,
                actor = rig.Creator.ActorNumber,
                position = new[] { position.x, position.y, position.z },
                rotation = new[] { rotation.x, rotation.y, rotation.z, rotation.w }
            });
        }

        public static void RecordTap(VRRig rig, int clip, bool left, float volume)
        {
            if (!recording || !Rigs().Contains(rig))
                return;

            NetPlayer player = PlayerOf(rig);
            if (player != null)
                buffer.taps.Add(new Tap { time = Now, actor = player.ActorNumber, clip = clip, left = left, volume = volume });
        }

        private static void RemoteVoice(VRRig rig, float[] samples, int rate)
        {
            NetPlayer player = PlayerOf(rig);
            if (player != null)
                AddVoice(player.ActorNumber, samples, 1, rate);
        }

        private static readonly Action<float[]> localVoice = LocalVoice;

        private static void LocalVoice(float[] samples)
        {
            if (NetworkSystem.Instance.InRoom)
                AddVoice(NetworkSystem.Instance.LocalPlayer.ActorNumber, samples, 2, 48000);
        }

        private static void AddVoice(int actor, float[] samples, int channels, int rate)
        {
            float step = rate / (float)VoiceRate;
            int count = (int)(samples.Length / channels / step);
            byte[] pcm = new byte[count * 2];
            float peak = 0f;

            for (int i = 0; i < count; i++)
            {
                float sample = Mathf.Clamp(samples[(int)(i * step) * channels], -1f, 1f);
                peak = Mathf.Max(peak, Mathf.Abs(sample));
                short value = (short)(sample * short.MaxValue);
                pcm[i * 2] = (byte)value;
                pcm[i * 2 + 1] = (byte)(value >> 8);
            }

            if (peak < 0.005f)
                return;

            lock (voiceLock)
                buffer.voice.Add(new VoiceChunk { time = Now - count / (float)VoiceRate, actor = actor, pcm = pcm });
        }

        private static void PlayerJoined(NetPlayer player) => AddEvent(player, true);
        private static void PlayerLeft(NetPlayer player) => AddEvent(player, false);

        private static void AddEvent(NetPlayer player, bool joined) =>
            buffer.events.Add(new Event { time = Now, actor = player.ActorNumber, name = player.NickName, userId = player.UserId, joined = joined });

        private static void Trim()
        {
            float cutoff = Now - clipLength;
            buffer.frames.RemoveAll(entry => entry.time < cutoff);
            buffer.network.RemoveAll(entry => entry.time < cutoff);
            buffer.taps.RemoveAll(entry => entry.time < cutoff);
            buffer.events.RemoveAll(entry => entry.time < cutoff);
            buffer.states.RemoveAll(entry => entry.time < cutoff - 1f);
            lock (voiceLock)
                buffer.voice.RemoveAll(entry => entry.time < cutoff);
        }

        private static void Save()
        {
            Trim();
            if (buffer.frames.Count == 0)
                return;

            float start = buffer.frames[0].time;
            float Shift(float time) => Mathf.Max(0f, time - start);

            Replay clip = new Replay
            {
                created = DateTime.Now.ToString("s"),
                room = NetworkSystem.Instance.RoomName,
                map = PhotonNetworkController.Instance.currentJoinTrigger?.networkZone,
                localActor = NetworkSystem.Instance.LocalPlayer.ActorNumber,
                length = buffer.frames[buffer.frames.Count - 1].time - start,
                frames = buffer.frames.Select(e => new Frame { time = Shift(e.time), actor = e.actor, material = e.material, pose = e.pose }).ToList(),
                network = buffer.network.Select(e => new Network { time = Shift(e.time), actor = e.actor, position = e.position, rotation = e.rotation }).ToList(),
                taps = buffer.taps.Select(e => new Tap { time = Shift(e.time), actor = e.actor, clip = e.clip, left = e.left, volume = e.volume }).ToList(),
                states = buffer.states.Select(e => new State { time = Shift(e.time), mode = e.mode, isTag = e.isTag, it = e.it, infected = e.infected, players = e.players }).ToList(),
                events = buffer.events.Select(e => new Event { time = Shift(e.time), actor = e.actor, name = e.name, userId = e.userId, joined = e.joined }).ToList()
            };

            lock (voiceLock)
                clip.voice = buffer.voice.Select(e => new VoiceChunk { time = Shift(e.time), actor = e.actor, pcm = e.pcm }).ToList();

            string path = $"{Folder}/{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.replay";
            Directory.CreateDirectory(Folder);

            Task.Run(() =>
            {
                try
                {
                    using FileStream file = File.Create(path);
                    using GZipStream zip = new GZipStream(file, System.IO.Compression.CompressionLevel.Fastest);
                    using StreamWriter writer = new StreamWriter(zip);
                    new JsonSerializer().Serialize(writer, clip);
                }
                catch (Exception exception) { Logs.LogError($"Could not save replay: {exception.Message}"); }
            });

            Notifications.SendFormat("green", "REPLAY", $"Saved the last {Mathf.RoundToInt(clip.length)} seconds.");
        }

        private static void Put(float[] pose, int at, Transform part)
        {
            part.GetPositionAndRotation(out Vector3 position, out Quaternion rotation);
            pose[at] = position.x;
            pose[at + 1] = position.y;
            pose[at + 2] = position.z;
            Put(pose, at + 3, rotation);
        }

        private static void Put(float[] pose, int at, Quaternion rotation)
        {
            pose[at] = rotation.x;
            pose[at + 1] = rotation.y;
            pose[at + 2] = rotation.z;
            pose[at + 3] = rotation.w;
        }

        #endregion

        #region Playback

        public static void OpenReplays()
        {
            List<Module> buttons = new List<Module>
            {
                new Module { name = "Exit Replays", method = () => Manager.CurrentCategoryName = "Important Mods", isTogglable = false, toolTip = "Returns you back to the important mods." },
                Manager.GetIndex("Clip Recorder"),
                Manager.GetIndex("Change Clip Length"),
                new Module { name = "Pause Replay", method = () => ReplayPlayer.instance?.TogglePause(), isTogglable = false, toolTip = "Pauses or resumes the replay." },
                new Module { name = "Rewind Replay", method = () => ReplayPlayer.instance?.Seek(-5f), isTogglable = false, toolTip = "Goes back 5 seconds." },
                new Module { name = "Skip Replay", method = () => ReplayPlayer.instance?.Seek(5f), isTogglable = false, toolTip = "Goes forward 5 seconds." },
                new Module { name = "Change Replay Speed", method = () => ReplayPlayer.instance?.CycleSpeed(), isTogglable = false, toolTip = "Cycles the replay speed from 0.25x to 8x." },
                new Module { name = "Reverse Replay", method = () => ReplayPlayer.instance?.Reverse(), isTogglable = false, toolTip = "Switches between playing forward and backward." },
                new Module { name = "Loop Replay", enabled = loop, enableMethod = () => loop = true, disableMethod = () => loop = false, toolTip = "Restarts the replay when it reaches the end." },
                new Module { name = "Stop Replay", method = StopPlayback, isTogglable = false, toolTip = "Closes the replay." },
                new Module { name = "Save Replay As Video", method = () => Manager.CurrentCategoryName = "Video Export Category", isTogglable = false, toolTip = "Opens the video export. Play a replay first to pick which one." }
            };

            Directory.CreateDirectory(Folder);
            foreach (string path in Directory.GetFiles(Folder, "*.replay").OrderByDescending(path => path))
            {
                string file = path;
                buttons.Add(new Module { name = Path.GetFileNameWithoutExtension(file), method = () => Play(file), isTogglable = false, toolTip = "Plays this replay." });
            }

            Manager.modules["Replay Category"] = buttons.ToArray();
            Manager.CurrentCategoryName = "Replay Category";
        }

        public static void Play(string path)
        {
            StopPlayback();

            Replay replay;
            try
            {
                using FileStream file = File.OpenRead(path);
                using GZipStream zip = new GZipStream(file, CompressionMode.Decompress);
                using JsonTextReader reader = new JsonTextReader(new StreamReader(zip));
                replay = new JsonSerializer().Deserialize<Replay>(reader);
            }
            catch (Exception exception)
            {
                Logs.LogError($"Could not load replay: {exception.Message}");
                Notifications.SendFormat("red", "REPLAY", "Could not load that replay.");
                return;
            }

            if (replay?.frames == null || replay.frames.Count == 0)
                return;

            if (path != lastPath) VideoExport.ResetRange();
            lastPath = path;
            new GameObject("iiMenu_Replay").AddComponent<ReplayPlayer>().Load(replay);
        }

        public static bool Playing => ReplayPlayer.instance != null;
        private static string lastPath;
        public static bool PlayedBefore => lastPath != null && File.Exists(lastPath);
        public static void PlayLast() => Play(lastPath);

        /// <summary>The replay that is playing, or null.</summary>
        public static Replay Current => Playing ? ReplayPlayer.instance.Loaded : null;
        /// <summary>The player showing someone of the replay, or null.</summary>
        public static VRRig RigOf(int actor) => Playing ? ReplayPlayer.instance.RigOf(actor) : null;
        /// <summary>Everything someone said, at VoiceRate from the start of the replay, or null.</summary>
        public static float[] VoiceOf(int actor) => Playing ? ReplayPlayer.instance.VoiceOf(actor) : null;
        public static Renderer[] PanelParts => Playing ? ReplayPlayer.instance.GetComponentsInChildren<Renderer>() : Array.Empty<Renderer>();

        /// <summary>The last frame that is not after a time, or the first one.</summary>
        public static int IndexAt(List<Frame> frames, float time)
        {
            int low = 0, high = frames.Count - 1;
            while (low < high)
            {
                int middle = (low + high + 1) / 2;
                if (frames[middle].time <= time)
                    low = middle;
                else
                    high = middle - 1;
            }
            return low;
        }

        public static TextMeshPro CreateText(Transform parent, float size) => ReplayPlayer.CreateText(parent, size);

        /// <summary>Shows one moment without sound and keeps it there until the next call or Release.</summary>
        public static void Hold(float time) => ReplayPlayer.instance?.Hold(time);
        public static void Release() => ReplayPlayer.instance?.Release();

        public static float PlaybackTime => Playing ? ReplayPlayer.instance.CurrentTime : 0f;

        public static void Restart() => ReplayPlayer.instance?.Restart();

        public static void AddPlaybackRigs(List<VRRig> rigs)
        {
            if (Playing) ReplayPlayer.instance.AddRigs(rigs);
        }

        public static void StopPlayback()
        {
            if (ReplayPlayer.instance != null)
                Object.Destroy(ReplayPlayer.instance.gameObject);
            ReplayPlayer.instance = null;
        }

        private class ReplayPlayer : MonoBehaviour
        {
            public static ReplayPlayer instance;

            private class Actor
            {
                public RigContainer container;
                public VRRig rig;
                public bool enabled;
                public Vector3 position;
                public Quaternion rotation;
                public Color color;
                public string nametag;
                public string shownName;
                public readonly List<Collider> colliders = new List<Collider>();
                public AudioSource voice;
                public float[] samples;
                public GorillaSpeakerLoudness loudness;
                public List<Frame> frames;
                public int material = -1;
                public string cosmetics;
                public PlayerState dressed;
            }

            private readonly Dictionary<int, Actor> actors = new Dictionary<int, Actor>();
            private Replay replay;
            private TextMeshPro panel;
            private float nextPanel;
            private (bool, float, bool) shownControls;
            private float time;
            private float speed = 1f;
            private float direction = 1f;
            private bool paused;
            private bool held;

            public Replay Loaded => replay;
            public VRRig RigOf(int actor) => actors.TryGetValue(actor, out Actor found) ? found.rig : null;
            public float[] VoiceOf(int actor) => actors.TryGetValue(actor, out Actor found) ? found.samples : null;

            public void Hold(float at)
            {
                if (!held)
                {
                    held = paused = true;
                    SyncVoice();
                }
                time = at;
                Show();
            }

            public void Release() => held = false;

            public void Load(Replay loaded)
            {
                instance = this;
                replay = loaded;

                int reserved = NetworkSystem.Instance.InRoom ? Mathf.Max(0, PhotonNetwork.CurrentRoom.MaxPlayers - PhotonNetwork.CurrentRoom.PlayerCount) : 0;
                ManagerRegistry.NetworkSystem.OnJoinedRoomEvent += StopPlayback;

                foreach (IGrouping<int, Frame> group in replay.frames.GroupBy(frame => frame.actor))
                {
                    if (VRRigCache.freeRigs.Count <= reserved)
                    {
                        Notifications.SendFormat("yellow", "REPLAY", "Not enough free rigs to show everyone.");
                        break;
                    }

                    try { actors[group.Key] = CreateActor(group.Key, group.ToList()); }
                    catch (Exception exception) { Logs.LogError($"Could not create replay player: {exception}"); }
                }

                panel = CreateText(transform, 1.2f);
                Transform head = References.HeadCollider.transform;
                panel.transform.position = head.position + Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized * 1.5f + Vector3.up * 0.5f;
                SyncVoice();
            }

            public static TextMeshPro CreateText(Transform parent, float size)
            {
                TextMeshPro text = new GameObject("Text").AddComponent<TextMeshPro>();
                text.transform.SetParent(parent, false);
                text.SafeSetFont(iiMenu.Frontend.Resources.Fonts.activeFont);
                text.SafeSetFontStyle(iiMenu.Frontend.Resources.Fonts.activeFontStyle);
                text.fontSize = size;
                text.alignment = TextAlignmentOptions.Center;
                text.rectTransform.sizeDelta = new Vector2(3f, 1f);
                return text;
            }

            private Actor CreateActor(int number, List<Frame> frames)
            {
                RigContainer container = VRRigCache.freeRigs.Dequeue();
                VRRig rig = container.Rig;

                Actor actor = new Actor
                {
                    container = container,
                    rig = rig,
                    frames = frames,
                    enabled = rig.enabled,
                    position = rig.transform.position,
                    rotation = rig.transform.rotation
                };

                try
                {
                    rig.enabled = false;
                    container.gameObject.SetActive(true);
                    actor.color = rig.mainSkin.material.color;
                    actor.nametag = rig.playerText1.text;

                    foreach (Collider collider in rig.GetComponentsInChildren<Collider>(true))
                    {
                        if (!collider.enabled)
                            continue;

                        collider.enabled = false;
                        actor.colliders.Add(collider);
                    }

                    actor.voice = BuildVoice(number, rig.gameObject, out actor.samples);
                    actor.loudness = rig.GetComponent<GorillaSpeakerLoudness>();
                    if (actor.loudness != null)
                    {
                        actor.loudness.enabled = false;
                        actor.loudness.isMicEnabled = true;
                    }
                }
                catch
                {
                    Release(actor);
                    throw;
                }

                return actor;
            }

            private static void Release(Actor actor)
            {
                if (actor.voice != null)
                {
                    Destroy(actor.voice.clip);
                    Destroy(actor.voice.gameObject);
                }

                VRRig rig = actor.rig;
                if (rig == null || actor.container == null)
                    return;

                try
                {
                    rig.SetNameTagText(actor.nametag);
                    rig.mainSkin.material.color = actor.color;
                    if (actor.material > 0)
                        rig.ChangeMaterialLocal(0);
                    if (actor.cosmetics != null)
                        rig.LocalUpdateCosmeticsWithTryon(CosmeticsController.CosmeticSet.EmptySet, CosmeticsController.CosmeticSet.EmptySet, false);
                }
                catch (Exception exception) { Logs.Debug(exception); }

                if (actor.loudness != null)
                {
                    actor.loudness.isSpeaking = false;
                    actor.loudness.loudness = 0f;
                    actor.loudness.smoothedLoudness = 0f;
                    actor.loudness.enabled = true;
                }

                foreach (Collider collider in actor.colliders)
                    if (collider != null)
                        collider.enabled = true;

                rig.transform.SetPositionAndRotation(actor.position, actor.rotation);
                actor.container.gameObject.SetActive(false);
                rig.enabled = actor.enabled;

                if (!VRRigCache.freeRigs.Contains(actor.container))
                    VRRigCache.freeRigs.Enqueue(actor.container);
            }

            private void Speak(Actor actor)
            {
                if (actor.loudness == null)
                    return;

                float volume = 0f;
                if ((!paused || held) && actor.samples != null)
                {
                    int start = Mathf.Clamp((int)(time * VoiceRate), 0, actor.samples.Length);
                    int count = Mathf.Min(VoiceRate / 20, actor.samples.Length - start);
                    for (int i = 0; i < count; i++)
                        volume += Mathf.Abs(actor.samples[start + i]);

                    volume /= Mathf.Max(1, count);
                }

                actor.loudness.isSpeaking = volume > 0.005f;
                actor.loudness.loudness = volume;
                actor.loudness.smoothedLoudness = volume;
            }

            private AudioSource BuildVoice(int number, GameObject owner, out float[] voice)
            {
                voice = null;
                float[] samples = new float[Mathf.CeilToInt((replay.length + 1f) * VoiceRate)];
                int end = 0;
                bool any = false;

                foreach (VoiceChunk chunk in replay.voice.Where(chunk => chunk.actor == number))
                {
                    int start = (int)(chunk.time * VoiceRate);
                    if (start - end < VoiceRate / 5)
                        start = end;

                    int count = Mathf.Min(chunk.pcm.Length / 2, samples.Length - start);
                    for (int i = 0; i < count; i++)
                        samples[start + i] = (short)(chunk.pcm[i * 2] | chunk.pcm[i * 2 + 1] << 8) / (float)short.MaxValue;

                    end = start + Mathf.Max(0, count);
                    any = true;
                }

                if (!any)
                    return null;

                AudioClip clip = AudioClip.Create("ReplayVoice", samples.Length, 1, VoiceRate, false);
                clip.SetData(samples, 0);
                voice = samples;

                GameObject sound = new GameObject("ReplayVoice");
                sound.transform.SetParent(owner.transform, false);
                AudioSource source = sound.AddComponent<AudioSource>();
                source.clip = clip;
                source.spatialBlend = 1f;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.maxDistance = 30f;
                return source;
            }

            public float CurrentTime => time;

            public void Restart()
            {
                if (held) return;
                time = 0f;
                direction = 1f;
                paused = false;
                SyncVoice();
            }

            public void AddRigs(List<VRRig> rigs)
            {
                foreach (Actor actor in actors.Values)
                    if (actor.rig != null && !rigs.Contains(actor.rig)) rigs.Add(actor.rig);
            }

            public void TogglePause()
            {
                if (held) return;
                paused = !paused;
                if (!paused && time >= replay.length && direction > 0f)
                    time = 0f;
                else if (!paused && time <= 0f && direction < 0f)
                    time = replay.length;
                SyncVoice();
            }

            public void Seek(float amount)
            {
                if (held) return;
                time = Mathf.Clamp(time + amount, 0f, replay.length);
                SyncVoice();
            }

            public void CycleSpeed()
            {
                speed = speed >= 8f ? 0.25f : speed * 2f;
                SyncVoice();
            }

            public void Reverse()
            {
                direction = -direction;
                paused = true;
                TogglePause();
            }

            private void SyncVoice()
            {
                foreach (Actor actor in actors.Values)
                {
                    if (actor.voice == null)
                        continue;

                    actor.voice.Stop();
                    if (paused)
                        continue;

                    actor.voice.pitch = speed * direction;
                    actor.voice.time = Mathf.Clamp(time, 0f, actor.voice.clip.length - 0.05f);
                    actor.voice.Play();
                }
            }

            private void LateUpdate()
            {
                if (held)
                {
                    Face(panel.transform);
                    panel.text = VideoExport.Status;
                    return;
                }

                float previous = time;
                if (!paused)
                    time += Time.unscaledDeltaTime * speed * direction;

                if (!paused && (direction > 0f ? time >= replay.length : time <= 0f))
                {
                    if (loop)
                    {
                        time = direction > 0f ? 0f : replay.length;
                        previous = time;
                    }
                    else
                    {
                        StopPlayback();
                        return;
                    }

                    SyncVoice();
                }

                State state = Show();

                float from = Mathf.Min(previous, time), to = Mathf.Max(previous, time);
                foreach (Tap tap in replay.taps)
                {
                    if (tap.time <= from || tap.time > to || !actors.TryGetValue(tap.actor, out Actor actor) || !actor.rig.gameObject.activeSelf)
                        continue;

                    try { actor.rig.PlayHandTapLocal(tap.clip, tap.left, tap.volume); }
                    catch (Exception exception) { Logs.Debug(exception); }
                }

                UpdatePanel(state);
            }

            private State Show()
            {
                State state = replay.states.FirstOrDefault();
                for (int i = replay.states.Count - 1; i >= 0; i--)
                    if (replay.states[i].time <= time)
                    {
                        state = replay.states[i];
                        break;
                    }

                foreach (KeyValuePair<int, Actor> pair in actors)
                {
                    if (pair.Value.rig == null)
                        continue;

                    Pose(pair.Key, pair.Value, state);
                    Speak(pair.Value);
                }

                return state;
            }

            private void Pose(int number, Actor actor, State state)
            {
                int low = IndexAt(actor.frames, time);
                Frame a = actor.frames[low];
                Frame b = actor.frames[Mathf.Min(low + 1, actor.frames.Count - 1)];
                bool present = Mathf.Abs(a.time - time) < 0.5f;

                actor.rig.gameObject.SetActive(present);
                if (!present)
                    return;

                float blend = b.time > a.time ? Mathf.Clamp01((time - a.time) / (b.time - a.time)) : 0f;
                VRRig rig = actor.rig;

                rig.transform.SetPositionAndRotation(Position(a, b, 0, blend), Rotation(a, b, 3, blend));
                rig.head.rigTarget.rotation = Rotation(a, b, 7, blend);
                rig.leftHand.rigTarget.SetPositionAndRotation(Position(a, b, 11, blend), Rotation(a, b, 14, blend));
                rig.rightHand.rigTarget.SetPositionAndRotation(Position(a, b, 18, blend), Rotation(a, b, 21, blend));

                PlayerState info = null;
                if (state != null)
                    foreach (PlayerState player in state.players)
                        if (player.actor == number)
                        {
                            info = player;
                            break;
                        }

                if (info != null)
                    Dress(actor, info);

                if (actor.material != a.material)
                {
                    actor.material = a.material;
                    try { rig.ChangeMaterialLocal(a.material); }
                    catch (Exception exception) { Logs.Debug(exception); }
                }

                if (info != null && a.material == 0)
                    rig.mainSkin.material.color = new Color(info.color[0], info.color[1], info.color[2]);

                if (info != null && actor.shownName != info.name)
                {
                    actor.shownName = info.name;
                    rig.SetNameTagText(info.name);
                }
            }

            private static void Dress(Actor actor, PlayerState info)
            {
                if (info.cosmetics == null || actor.dressed == info)
                    return;

                actor.dressed = info;

                string worn = string.Join(",", info.cosmetics);
                if (actor.cosmetics == worn)
                    return;

                actor.cosmetics = worn;
                try
                {
                    CosmeticsController controller = CosmeticsController.instance;
                    actor.rig.LocalUpdateCosmeticsWithTryon(new CosmeticsController.CosmeticSet(info.cosmetics, controller), CosmeticsController.CosmeticSet.EmptySet, false);
                }
                catch (Exception exception) { Logs.Debug(exception); }
            }

            private void UpdatePanel(State state)
            {
                Face(panel.transform);

                (bool, float, bool) controls = (paused, speed * direction, loop);
                if (Time.unscaledTime < nextPanel && controls.Equals(shownControls))
                    return;

                nextPanel = Time.unscaledTime + 0.1f;
                shownControls = controls;

                string infected = state == null ? "" : string.Join(", ", state.players
                    .Where(player => state.infected.Contains(player.actor) || player.actor == state.it)
                    .Select(player => player.name));

                string recent = string.Join("\n", replay.events
                    .Where(entry => entry.time <= time && entry.time > time - 4f)
                    .Select(entry => $"{entry.name} {(entry.joined ? "joined" : "left")}"));

                string players = state == null ? "" : string.Join("\n", state.players.Select(player => $"{player.name}  {player.fps} FPS  {player.ping} ms  {player.userId}"));

                panel.text = $"{(paused ? "PAUSED " : "")}{time:0.0} / {replay.length:0.0}s  x{speed * direction}{(loop ? "  LOOP" : "")}\n" +
                             $"<size=60%>{replay.room}  {replay.map}  {state?.mode}\n{players}\nTagged: {infected}\n{recent}</size>";
            }

            private static void Face(Transform text) =>
                text.rotation = Quaternion.LookRotation(text.position - References.HeadCollider.transform.position);

            private static Vector3 Position(Frame a, Frame b, int at, float blend) =>
                Vector3.Lerp(new Vector3(a.pose[at], a.pose[at + 1], a.pose[at + 2]), new Vector3(b.pose[at], b.pose[at + 1], b.pose[at + 2]), blend);

            private static Quaternion Rotation(Frame a, Frame b, int at, float blend) =>
                Quaternion.Slerp(new Quaternion(a.pose[at], a.pose[at + 1], a.pose[at + 2], a.pose[at + 3]), new Quaternion(b.pose[at], b.pose[at + 1], b.pose[at + 2], b.pose[at + 3]), blend);

            private void OnDestroy()
            {
                ManagerRegistry.NetworkSystem.OnJoinedRoomEvent -= StopPlayback;

                foreach (Actor actor in actors.Values)
                    Release(actor);
            }
        }

        #endregion
    }

    [HarmonyPatch(typeof(VRRig), nameof(VRRig.SerializeReadShared))]
    public class ReplayNetworkPatch
    {
        public static void Postfix(VRRig __instance) =>
            Replays.RecordNetwork(__instance);
    }

    [HarmonyPatch(typeof(VRRig), "PlayHandTapLocal")]
    public class ReplayTapPatch
    {
        public static void Postfix(VRRig __instance, int audioClipIndex, bool isLeftHand, float tapVolume)
        {
            Replays.RecordTap(__instance, audioClipIndex, isLeftHand, tapVolume);
        }
    }
}
