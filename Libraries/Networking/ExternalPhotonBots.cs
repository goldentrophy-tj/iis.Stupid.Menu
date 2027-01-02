/*
 * ii's Stupid Menu  Libraries/Networking/ExternalPhotonBots.cs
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
using iiMenu.Modules.Classes.Body;
using iiMenu.Core;
using iiMenu.Libraries.Audio;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Interface;
using iiMenu.Libraries.Networking.Bots;
using iiMenu.Modules;
using iiMenu.Modules.Classes;
using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using GorillaNetworking;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;
using UnityEngine.Networking;
using Valve.Newtonsoft.Json.Linq;
using static iiMenu.Frontend.Prompts;
using FortniteEmotes = iiMenu.Modules.Categories.Movement.FortniteEmotes;
using Logs = iiMenu.Core.Logs;

namespace iiMenu.Libraries.Networking
{
    /// <summary>
    /// External Photon Bots: real external bot clients (the PhotonBots node engine) driven from this menu.
    /// The engine downloads on first use from the menu's server resources (with a prompt), then lives under
    /// [BaseDir]/PhotonBots/External/. The game client hosts a control socket on 127.0.0.1:17322; the engine
    /// connects, receives the live game state and authenticates its own accounts through the real auth chain.
    /// </summary>
    public static class ExternalPhotonBots
    {
        public const int Port = 17322;

        public static readonly string[] ModeNames = { "Idle", "Follow", "Orbit", "Walk Towards", "Swarm" };
        public static readonly string[] RegionNames = { "Auto", "us", "usw", "eu" };

        public static int Mode;
        public static int Radius = 3;
        public static int OrbitSpeed = 3;
        public static int WalkSpeed = 4;
        public static int SwarmRange = 30;
        public static int BotCount = 1;
        public static int Region;

        public static string Room = "";
        public static string Nickname = "gorilla{RAND(4)}";
        public static bool JoinMyRoom = true;

        // Phantom accounts: the bots run on pooled accounts the Phantom auth server logs in,
        // instead of local account files. The player links their Phantom plan once (a code
        // typed on the dashboard) and the token is cached; the plan's amount is the bot cap.
        public const string PhantomAuthBase = "https://relay.phantomalts.site";
        public static bool UsePhantom;
        public static string PhantomToken { get; private set; }
        public static int PhantomPlan;

        public static bool CopyMicrophone;
        public static bool PlaySoundboard;
        public static bool HideHands;
        public static bool HighQualityMicrophone;
        public static bool MicVisualizer;
        public static int VisualizerStrength = 5;
        public static string Emote;
        public static int EmoteVolume = 5;
        public static int SerializationRate = 10;
        public static bool SnappySerialization;
        public static bool InstantTeleport;
        // How the bots report ping/fps/target-fps in their body: 0 = match mine, 1 = all zero, 2 = random.
        public static readonly string[] StatsModeNames = { "Match Mine", "Zero", "Random" };
        public static int StatsMode;
        // Bot color: 0 = default grey, 1 = copy my color, 2 = theme gradient (spread across bots).
        public static readonly string[] ColorModeNames = { "Default", "Copy My Color", "Theme Gradient" };
        public static int ColorMode;
        public static bool CopyMyName;

        // Bumping RefreshSeq tells the engine to re-push color/nickname to bots that are already in
        // the room (via the instant-teleport re-serialize), instead of only applying at spawn.
        public static int RefreshSeq;
        public static void RefreshAppearance() => RefreshSeq++;

        private static int cachedColorRpcIndex = -2;
        public static int ColorRpcIndex
        {
            get
            {
                if (cachedColorRpcIndex != -2) return cachedColorRpcIndex;
                try { cachedColorRpcIndex = Photon.Pun.PhotonNetwork.PhotonServerSettings.RpcList.IndexOf("RPC_InitializeNoobMaterial"); }
                catch { cachedColorRpcIndex = -1; }
                return cachedColorRpcIndex;
            }
        }
        private static int cachedTapRpcIndex = -2;
        private static int TapRpcIndex
        {
            get
            {
                if (cachedTapRpcIndex != -2) return cachedTapRpcIndex;
                try { cachedTapRpcIndex = Photon.Pun.PhotonNetwork.PhotonServerSettings.RpcList.IndexOf("RPC_PlayHandTap"); }
                catch { cachedTapRpcIndex = -1; }
                return cachedTapRpcIndex;
            }
        }

        public static bool TakeTurns;
        public static bool HumanPairs;
        public static bool SpamHandTaps;
        public static int TapDelay = 2;
        public static bool JoinSoundSpam;
        private static string botRoom;
        private static int botCount;
        public static int RoomBots => CanSendShots && Photon.Pun.PhotonNetwork.InRoom && botRoom == Photon.Pun.PhotonNetwork.CurrentRoom.Name ? botCount : 0;

        public static bool SpinBot;
        public static int SpinSpeed = 10;
        public static bool CopyMovement;
        public static bool CopyMovementTrail;
        public static int TrailDelay = 5;

        // Per-slot overrides used by BotApi (IBot.MoveTo / LookAt), sent to the engine.
        public static readonly Dictionary<int, Vector3> SlotTargets = new Dictionary<int, Vector3>();
        public static readonly Dictionary<int, Quaternion> SlotRotations = new Dictionary<int, Quaternion>();

        private static int tpSeq;
        private static volatile float currentMicLevel;

        private const string LevelProcessor = "ExtBotsLevel";

        private static readonly BotMicrophone microphone = new BotMicrophone("ExtBotsMic");
        private static FortniteEmotes.BotEmote emote;
        private static int emoteRequest;

        public static void PlayEmote()
        {
            StopEmote();
            int request = emoteRequest;
            FortniteEmotes.Need(() => FortniteEmotes.BotEmote.Start(Emote ?? FortniteEmotes.SelectedId, EmoteVolume / 20f, started =>
            {
                if (request == emoteRequest)
                    emote = started;
                else
                    started.Stop();
            }));
        }

        public static void StopEmote()
        {
            emoteRequest++;
            emote?.Stop();
            emote = null;
        }

        public static void SetEmoteVolume(int volume)
        {
            EmoteVolume = volume;
            emote?.SetVolume(volume / 20f);
        }

        public static void TeleportBotsToMe() => tpSeq++;

        private static string lastRoom;
        private static string lastRegion;
        private static bool lastRoomPublic;

        private static readonly ConcurrentQueue<string> incoming = new ConcurrentQueue<string>();

        private static Process engine;
        private static float engineStartTime;
        private static volatile bool engineExitPending;

        private static bool downloadAsked;
        private static bool updatingEngine;

        #region Game values (fetched live from the running game, never hardcoded)
        [Serializable]
        private class EngineConfig
        {
            public string photonAppId;
            public string photonVoiceAppId;
            public string photonAppVersion;
            public string photonVoiceAppVersion;
            public string photonAuthAppVersion;
            public string playfabTitleId;
            public string authApiBase;
            public string mothershipBase;
            public string mothershipEnvId;
            public string mothershipDeploymentId;
            public string steamAppId;
            public string unityVersion;
            public string[] regions;
            public string customServer;
            public bool phantomEnabled;
            public string phantomAuthBase;
            public string phantomToken;
        }

        /// <summary>Every constant the engine needs, read from the game itself at runtime.</summary>
        private static EngineConfig BuildConfig()
        {
            string appId = PhotonAuthenticatorSettings.PunAppId;
            string appVersion = NetworkSystemConfig.AppVersion;

            // pun sticks its own version on the end of what it matchmakes with, voice and the auth post dont
            string punVersion = $"{appVersion}_{Photon.Pun.PhotonNetwork.PunVersion}";
            string voiceVersion = appVersion;

            try
            {
                var lbc = Photon.Pun.PhotonNetwork.NetworkingClient;
                if (lbc != null)
                {
                    if (!string.IsNullOrEmpty(lbc.AppId))
                        appId = lbc.AppId;

                    if (!string.IsNullOrEmpty(lbc.AppVersion))
                        punVersion = lbc.AppVersion;
                }

                var voice = ManagerRegistry.PhotonVoiceNetwork?.Client;
                if (voice != null && !string.IsNullOrEmpty(voice.AppVersion))
                    voiceVersion = voice.AppVersion;
            }
            catch { }

            return new EngineConfig
            {
                photonAppId = appId,
                photonVoiceAppId = PhotonAuthenticatorSettings.VoiceAppId,
                photonAppVersion = punVersion,
                photonVoiceAppVersion = voiceVersion,
                photonAuthAppVersion = appVersion,
                playfabTitleId = PlayFabAuthenticatorSettings.TitleId,
                authApiBase = PlayFabAuthenticatorSettings.AuthApiBaseUrl,
                mothershipBase = MothershipClientApiUnity.MothershipBaseUrl,
                mothershipEnvId = MothershipClientApiUnity.EnvironmentId,
                mothershipDeploymentId = MothershipClientApiUnity.DeploymentId,
                steamAppId = SteamAppId,
                unityVersion = Application.unityVersion,
                regions = GetLiveRegions(),
                customServer = CustomServers.Enabled ? CustomServers.Address : null,
                phantomEnabled = UsePhantom && !string.IsNullOrEmpty(PhantomToken),
                phantomAuthBase = PhantomAuthBase,
                phantomToken = PhantomToken
            };
        }

        /// <summary>The region names the running game actually uses, so the engine walks the same
        /// region set instead of a stale hardcoded us/usw/eu list. Cached only until the game
        /// reports a non-empty list.</summary>
        private static string[] cachedRegions;
        private static string[] GetLiveRegions()
        {
            try
            {
                var ns = NetworkSystem.Instance;
                if (ns != null && ns.regionNames != null && ns.regionNames.Length > 0)
                    cachedRegions = ns.regionNames;
            }
            catch { }
            return cachedRegions;
        }

        private static string cachedSteamAppId;
        private static string SteamAppId
        {
            get
            {
                if (cachedSteamAppId != null) return cachedSteamAppId;
                cachedSteamAppId = "1533390";
                try
                {
                    // steam_appid.txt shipped next to the game executable
                    string exeDir = Path.GetDirectoryName(UnityEngine.Application.dataPath);
                    string idFile = exeDir != null ? Path.Combine(exeDir, "steam_appid.txt") : null;
                    if (idFile != null && File.Exists(idFile))
                    {
                        string v = File.ReadAllText(idFile).Trim();
                        if (!string.IsNullOrEmpty(v)) cachedSteamAppId = v;
                    }
                }
                catch { }
                return cachedSteamAppId;
            }
        }
        #endregion

        #region Files
        // Bump this whenever the engine changes. build.ps1 bakes the same value into the zip
        // as engine.version; the menu re-downloads an installed engine whose stamp is stale,
        // so fixes actually reach players who already have an older engine on disk.
        private const string EngineVersion = "40";

        private static string ExternalDir => Path.GetFullPath($"{PluginInfo.BaseDirectory}/PhotonBots/External");
        private static string AccountsDir => Path.Combine(ExternalDir, "Accounts");
        private static string EngineScript => Path.Combine(ExternalDir, "BotEngine.exe");
        private static string EngineZipPath => Libraries.Core.Assets.ServerFile(EngineZip);
        private static string EngineVersionPath => Path.Combine(ExternalDir, "engine.version");
        private const string EngineZip = "PhotonBots/BotEngine.zip";

        private static void EnsureUserFiles()
        {
            try
            {
                Directory.CreateDirectory(ExternalDir);
                Directory.CreateDirectory(AccountsDir);

                string readme = $"{AccountsDir}/readme.txt";
                if (!File.Exists(readme))
                    File.WriteAllText(readme,
                        "Drop bot accounts here. Supported files:\n" +
                        "  name.txt / name.list : user:pass or user:pass:sharedSecret (one per line)\n" +
                        "  name.json            : { \"username\": \"...\", \"password\": \"...\", \"sharedSecret\": \"...\" }\n" +
                        "  name.maFile          : Steam Desktop Authenticator maFile (add \"password\" key for login)\n");
            }
            catch (Exception e)
            {
                Logs.LogError($"External Photon Bots: could not create {ExternalDir}: {e.Message}");
            }
        }
        #endregion

        #region Engine download (prompt first, like the sound/video assets)
        public static bool EngineInstalled => File.Exists(EngineScript);

        private static bool EngineUpToDate
        {
            get
            {
                try
                {
                    return File.Exists(EngineVersionPath) &&
                           File.ReadAllText(EngineVersionPath).Trim() == EngineVersion;
                }
                catch { return false; }
            }
        }

        private static void EnsureEngine(Action onReady)
        {
            if (EngineInstalled && EngineUpToDate)
            {
                onReady();
                return;
            }

            // Installed but stale: update silently, no prompt. A missing engine prompts first.
            if (EngineInstalled)
            {
                if (!updatingEngine)
                {
                    updatingEngine = true;
                    Coroutines.instance.StartCoroutine(DownloadEngine(onReady));
                }
                return;
            }

            if (downloadAsked)
                return;

            downloadAsked = true;

            Prompt($"External Photon Bots needs to download the bot engine (~2 MB) from the menu server. Download it now?", ("Download", () => Coroutines.instance.StartCoroutine(DownloadEngine(onReady))), ("No", () =>
                {
                    downloadAsked = false;
                    SetStatus("Engine not downloaded");
                }));
        }

        private static IEnumerator DownloadEngine(Action onReady)
        {
            SetStatus(EngineInstalled ? "Updating engine..." : "Downloading engine...");

            EnsureUserFiles();
            Directory.CreateDirectory(ExternalDir);

            yield return Libraries.Core.Assets.DownloadServerFile(EngineZip, 120);

            if (!File.Exists(EngineZipPath))
            {
                SetStatus("Engine download failed");
                downloadAsked = false;
                updatingEngine = false;
                yield break;
            }

            SetStatus("Extracting engine...");

            bool finished = false;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    using (ZipArchive archive = ZipFile.OpenRead(EngineZipPath))
                    {
                        foreach (ZipArchiveEntry entry in archive.Entries)
                        {
                            if (string.IsNullOrEmpty(entry.Name))
                                continue; // directory entry
                            string dest = Path.GetFullPath(Path.Combine(ExternalDir, entry.FullName));
                            if (!dest.StartsWith(ExternalDir + Path.DirectorySeparatorChar) && dest != ExternalDir)
                                continue; // zip-slip guard
                            Directory.CreateDirectory(Path.GetDirectoryName(dest));
                            entry.ExtractToFile(dest, true); // overwrite the old engine in place
                        }
                    }
                }
                catch (Exception e)
                {
                    Logs.LogError($"External Photon Bots: extract failed: {e.Message}");
                }
                finished = true;
            });

            while (!finished)
                yield return null;

            try { File.Delete(EngineZipPath); } catch { }
            updatingEngine = false;

            if (!File.Exists(EngineScript))
            {
                SetStatus("Engine extract failed");
                downloadAsked = false;
                yield break;
            }

            SetStatus("Engine ready");
            onReady();
        }
        #endregion

        #region Game state push
        [Serializable]
        private class State
        {
            public Vector3 pos;
            public Vector3 forward;
            public int mode, radius, orbitSpeed, walkSpeed, swarmRange;
            public string room;
            public string regionName;
            public string zoneName;
            public int botCount, region;
            public string nickname;
            public bool hideHands;
            public bool emoting;
            public Vector3 emotePos;
            public Quaternion emoteRot, emoteHead;
            public Vector3 emoteLeftPos;
            public Quaternion emoteLeftRot;
            public Vector3 emoteRightPos;
            public Quaternion emoteRightRot;
            public int visualizer;
            public float micLevel;
            public int[] grabModes;
            public Vector3[] grabPoses;
            public Quaternion[] grabRots;
            public int serializationRate;
            public bool snappy;
            public int statsMode;
            public int myPing;
            public int myFps;
            public int myTargetFps;
            public bool spin;
            public int spinSpeed;
            public int micRate, micBitrate, micFrameUs;
            public bool copyMovement;
            public bool copyMovementTrail;
            public int trailDelay;
            public int tpSeq;
            public Vector3[] slotTargets;
            public Quaternion[] slotRotations;
            public bool hold;
            public bool joinOnly;
            public bool roomPublic;
            public bool poseValid;
            public Vector3 bodyPos;
            public Quaternion bodyRot;
            public Quaternion headRot;
            public Vector3 lHandPos;
            public Quaternion lHandRot;
            public Vector3 rHandPos;
            public Quaternion rHandRot;
            public float colorR;
            public float colorG;
            public float colorB;
            public float[] colorGradient;
            public int colorMode;
            public int refreshSeq;
            public int colorRpcIndex;
            public bool hasWardrobe;
            public Vector3 wardrobe;
            public int colorReturnFrames;
            public bool takeTurns, tap, instantTeleport;
            public int tapDelay, tapSound, tapRpcIndex;
            public float tapCooldown;
            public bool humanPairs;
            public int pairBody;
            public float floorY;
        }

        private static string CurrentState()
        {
            Vector3 forward = References.HeadCollider.transform.forward;
            forward.y = 0f;

            // A room that was typed in wins over following the player
            bool follow = JoinMyRoom && string.IsNullOrEmpty(Room);
            string room = string.IsNullOrEmpty(Room) ? "MOD" : Room;
            string regionName = null;
            bool roomPublic = false;
            bool hold = false;
            if (follow)
            {
                if (Photon.Pun.PhotonNetwork.InRoom)
                {
                    room = Photon.Pun.PhotonNetwork.CurrentRoom.Name;
                    // The bot must join the same region as us or the identical room name lands in
                    // a different room instance. CloudRegion comes back like "us/*" (region/zone),
                    // so send just the region part.
                    regionName = NormalizeRegion(Photon.Pun.PhotonNetwork.CloudRegion);
                    lastRegion = regionName;
                    roomPublic = Photon.Pun.PhotonNetwork.CurrentRoom.IsVisible;
                }
                else if (lastRoom != null && lastRegion != null)
                {
                    // Momentarily out of the room (zone load / between rooms): keep the bots on the
                    // last known room AND region. Sending the room without its region used to make
                    // the bot fall back to a default region and CREATE a duplicate room with the
                    // same name. Region is captured whenever we are actually in a room.
                    room = lastRoom;
                    regionName = lastRegion;
                    roomPublic = lastRoomPublic;
                }
                else
                    hold = true; // no room/region seen yet: don't spawn into the placeholder room
            }
            if (Photon.Pun.PhotonNetwork.InRoom)
            {
                lastRoom = Photon.Pun.PhotonNetwork.CurrentRoom.Name;
                lastRegion = NormalizeRegion(Photon.Pun.PhotonNetwork.CloudRegion);
                lastRoomPublic = Photon.Pun.PhotonNetwork.CurrentRoom.IsVisible;
            }

            VRRig rig = References.LocalRig;
            bool poseValid = rig != null;
            Vector3 bodyPos = rig != null ? rig.transform.position : References.BodyCollider.transform.position;
            Quaternion bodyRot = rig != null ? rig.transform.rotation : Quaternion.identity;
            Quaternion headRot = rig != null ? rig.head.rigTarget.localRotation : Quaternion.identity;
            Vector3 lHandPos = rig != null ? rig.leftHand.rigTarget.localPosition : new Vector3(-0.18f, 0.9f, 0.15f);
            Quaternion lHandRot = rig != null ? rig.leftHand.rigTarget.localRotation : Quaternion.identity;
            Vector3 rHandPos = rig != null ? rig.rightHand.rigTarget.localPosition : new Vector3(0.18f, 0.9f, 0.15f);
            Quaternion rHandRot = rig != null ? rig.rightHand.rigTarget.localRotation : Quaternion.identity;

            string nick = Nickname;
            if (CopyMyName && Photon.Pun.PhotonNetwork.LocalPlayer != null && !string.IsNullOrEmpty(Photon.Pun.PhotonNetwork.LocalPlayer.NickName))
                nick = Photon.Pun.PhotonNetwork.LocalPlayer.NickName;

            Color myColor = rig != null ? rig.playerColor : new Color(0.5f, 0.6f, 0.7f);
            float[] gradient = null;
            if (ColorMode == 2)
            {
                GradientColorKey[] keys = iiMenu.Frontend.Settings.buttonColors[1].colors;
                if (keys != null && keys.Length > 0)
                {
                    gradient = new float[keys.Length * 4];
                    for (int i = 0; i < keys.Length; i++)
                    {
                        gradient[i * 4 + 0] = keys[i].time;
                        gradient[i * 4 + 1] = keys[i].color.r;
                        gradient[i * 4 + 2] = keys[i].color.g;
                        gradient[i * 4 + 3] = keys[i].color.b;
                    }
                }
            }

            SphereCollider wardrobe = CosmeticWardrobeProximityDetector.wardrobeNearbyDetection
                .Where(x => x != null)
                .OrderBy(x => (bodyPos - x.transform.position).sqrMagnitude)
                .FirstOrDefault();

            SO_NetworkVoiceSettings voice = NetworkSystem.Instance.VoiceSettingsSO;
            HumanBody.Rig dance = emote != null ? emote.Pose() : default;

            return JsonUtility.ToJson(new State
            {
                pos = bodyPos,
                forward = forward.sqrMagnitude > 0.001f ? forward.normalized : Vector3.forward,
                mode = Mode, radius = Radius, orbitSpeed = OrbitSpeed, walkSpeed = WalkSpeed, swarmRange = SwarmRange,
                room = room,
                regionName = regionName,
                zoneName = CurrentZoneName(),
                botCount = UsePhantom && PhantomPlan > 0 ? Mathf.Min(BotCount, PhantomPlan) : BotCount, region = Region,
                nickname = nick,
                hideHands = HideHands,
                emoting = emote != null,
                emotePos = dance.position, emoteRot = dance.rotation, emoteHead = dance.head,
                emoteLeftPos = dance.left.position, emoteLeftRot = dance.left.rotation,
                emoteRightPos = dance.right.position, emoteRightRot = dance.right.rotation,
                visualizer = MicVisualizer ? VisualizerStrength : 0,
                micLevel = currentMicLevel,
                grabModes = BotGrab.External.Modes(),
                grabPoses = BotGrab.External.Positions(),
                grabRots = BotGrab.External.Rotations(),
                serializationRate = SerializationRate,
                snappy = SnappySerialization,
                instantTeleport = InstantTeleport,
                statsMode = StatsMode,
                myPing = Photon.Pun.PhotonNetwork.GetPing(),
                myFps = Mathf.RoundToInt(1f / Mathf.Max(0.0001f, Time.smoothDeltaTime)),
                myTargetFps = Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value),
                spin = SpinBot,
                spinSpeed = SpinSpeed,
                micRate = (int)(HighQualityMicrophone ? voice.SubsSamplingRate : voice.SamplingRate),
                micBitrate = HighQualityMicrophone ? voice.SubsBitrate : voice.Bitrate,
                micFrameUs = (int)voice.FrameDuration,
                copyMovement = CopyMovement,
                copyMovementTrail = CopyMovementTrail,
                trailDelay = TrailDelay,
                tpSeq = tpSeq,
                slotTargets = BuildSlotArray(SlotTargets),
                slotRotations = BuildRotArray(SlotRotations),
                hold = hold,
                joinOnly = follow,
                roomPublic = roomPublic,
                poseValid = poseValid,
                bodyPos = bodyPos,
                bodyRot = bodyRot,
                headRot = headRot,
                lHandPos = lHandPos,
                lHandRot = lHandRot,
                rHandPos = rHandPos,
                rHandRot = rHandRot,
                colorR = myColor.r, colorG = myColor.g, colorB = myColor.b,
                colorGradient = gradient,
                colorMode = ColorMode,
                refreshSeq = RefreshSeq,
                colorRpcIndex = ColorRpcIndex,
                hasWardrobe = wardrobe != null,
                wardrobe = wardrobe != null ? wardrobe.transform.position : Vector3.zero,
                colorReturnFrames = LocalPlayer.colorReturnFrames,
                takeTurns = TakeTurns,
                tap = SpamHandTaps, tapDelay = TapDelay, tapSound = iiMenu.Modules.Categories.Sound.Audio.soundId, tapCooldown = iiMenu.Modules.Categories.Sound.Audio.SoundSpamDelay, tapRpcIndex = TapRpcIndex,
                humanPairs = HumanPairs,
                pairBody = HumanPairs && rig != null ? BitPackUtils.PackQuaternionForNetwork(rig.GetComponent<GorillaIK>().bodyInitialRot) : 0,
                floorY = !HumanPairs ? 0f : Physics.Raycast(bodyPos, Vector3.down, out RaycastHit floor, 10f, References.Player.locomotionEnabledLayers, QueryTriggerInteraction.Ignore) ? floor.point.y : bodyPos.y - HumanBody.TorsoLength
            });
        }

        /// <summary>CloudRegion is "us/*" (region/zone); the bot needs just the region ("us").</summary>
        private static string NormalizeRegion(string region)
        {
            if (string.IsNullOrEmpty(region)) return region;
            int slash = region.IndexOf('/');
            return slash > 0 ? region.Substring(0, slash) : region;
        }

        /// <summary>Current active zone name (e.g. "forest", "city"); the bot must authenticate on the
        /// same zone cluster as us or the identical room name resolves to a different room.</summary>
        private static string CurrentZoneName()
        {
            try
            {
                var zm = ZoneManagement.instance;
                if (zm != null && zm.activeZones != null && zm.activeZones.Count > 0)
                    return zm.activeZones[0].ToString();
            }
            catch { }
            return null;
        }

        private static Vector3[] BuildSlotArray(Dictionary<int, Vector3> source)
        {
            if (source.Count == 0) return null;
            int max = 0;
            foreach (int k in source.Keys) if (k > max) max = k;
            Vector3[] arr = new Vector3[max + 1];
            for (int i = 0; i <= max; i++)
                arr[i] = source.TryGetValue(i, out Vector3 v) ? v : new Vector3(float.NaN, 0f, 0f);
            return arr;
        }

        private static Quaternion[] BuildRotArray(Dictionary<int, Quaternion> source)
        {
            if (source.Count == 0) return null;
            int max = 0;
            foreach (int k in source.Keys) if (k > max) max = k;
            Quaternion[] arr = new Quaternion[max + 1];
            for (int i = 0; i <= max; i++)
                arr[i] = source.TryGetValue(i, out Quaternion q) ? q : Quaternion.identity;
            return arr;
        }
        #endregion

        #region Host socket
        private static TcpListener listener;
        private static CancellationTokenSource cts;
        private static readonly List<TcpClient> clients = new List<TcpClient>();
        private static float nextSend;

        public static bool Enabled { get; private set; }

        public static void Enable()
        {
            if (Enabled) return;
            Enabled = true;

            LoadPhantomToken();
            EnsureUserFiles();

            EnsureEngine(() =>
            {
                if (!Enabled) return; // user disabled while downloading

                StartHost();
                LaunchEngine();
            });
        }

        private static string ResolveRoom()
        {
            if (JoinMyRoom && string.IsNullOrEmpty(Room) && Photon.Pun.PhotonNetwork.InRoom)
                return Photon.Pun.PhotonNetwork.CurrentRoom.Name;
            return string.IsNullOrEmpty(Room) ? "MOD" : Room;
        }

        private static string ResolveRegion()
        {
            int idx = Mathf.Clamp(Region, 0, RegionNames.Length - 1);
            string r = RegionNames[idx];
            return r == "Auto" ? "us" : r;
        }

        #region node.js check
        private static bool? nodeAvailable;
        private static bool nodeCheckRunning;

        /// <summary>Runs `node --version` to confirm node.js exists and executes. Prompts the user when it does not.</summary>
        private static void EnsureNode(Action onReady)
        {
            if (nodeAvailable == true)
            {
                onReady();
                return;
            }

            if (nodeCheckRunning)
                return;

            nodeCheckRunning = true;
            Coroutines.instance.StartCoroutine(CheckNode(onReady));
        }

        private static IEnumerator CheckNode(Action onReady)
        {
            // probe node off the main thread
            string version = null;
            string error = null;
            bool finished = false;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    using (Process probe = Process.Start(new ProcessStartInfo
                    {
                        FileName = "node",
                        Arguments = "--version",
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true
                    }))
                    {
                        version = probe.StandardOutput.ReadToEnd().Trim();
                        probe.WaitForExit(10000);
                    }
                }
                catch (Exception e)
                {
                    error = e.Message;
                }
                finished = true;
            });

            while (!finished)
                yield return null;

            nodeCheckRunning = false;

            bool ok = version != null && version.StartsWith("v");
            if (ok)
            {
                Logs.Log($"External Photon Bots: node.js {version} found");
                nodeAvailable = true;
                onReady();
                yield break;
            }

            // not usable: log why, prompt + open node.org when accepted
            nodeAvailable = false;
            Logs.LogError($"External Photon Bots: node.js is not usable ({(error != null ? error : "no version output")})");

            Prompt("External Photon Bots needs Node.js to run the bot engine, and it could not be executed on this PC. Open node.org to install it, then restart the game.", ("Open node.org", () => Files.OpenURL("https://nodejs.org")));
        }
        #endregion

        private static void StartHost()
        {
            cts = new CancellationTokenSource();
            listener = new TcpListener(IPAddress.Loopback, Port);
            listener.Start(4);
            _ = AcceptLoop(cts.Token);
            Logs.Log($"External Photon Bots: listening on 127.0.0.1:{Port}");
        }

        public static void Disable()
        {
            if (!Enabled) return;
            Shutdown();
        }

        // Unconditional teardown: stops the host and the engine even when Enabled is already false,
        // so a lingering engine process can never outlive the game.
        public static void Shutdown()
        {
            Enabled = false;

            try { cts?.Cancel(); } catch { }
            try { listener?.Stop(); } catch { }
            listener = null;

            lock (clients)
            {
                foreach (TcpClient client in clients)
                    try { client.Close(); } catch { }
                clients.Clear();
            }

            StopEngine();
            StopEmote();
            RemoveProcessors();
            BotGrab.External.Clear();
            botCount = 0;
            while (incoming.TryDequeue(out _)) { }
            SetStatus(null);
        }

        private static void RemoveProcessors()
        {
            Voices voices = Voices.Get();
            Voices.OutputProcessors.Remove(LevelProcessor);
            currentMicLevel = 0f;
            microphone.Stop();
        }

        // Feeds the microphone visualizer: smoothed loudness of the local player's mic.
        private static void SampleMicLevel(float[] buffer, float[] botsOnly)
        {
            float sum = 0f;
            for (int i = 0; i < buffer.Length; i++) sum += buffer[i] * buffer[i];
            float rms = buffer.Length > 0 ? Mathf.Sqrt(sum / buffer.Length) : 0f;
            currentMicLevel = Mathf.Lerp(currentMicLevel, Mathf.Clamp01(rms * 4f), 0.4f);
        }

        private static void LaunchEngine()
        {
            if (engine != null && !engine.HasExited) return;

            if (!EngineInstalled)
            {
                SetStatus("Engine not downloaded");
                return;
            }

            engineExitPending = false;

            try
            {
                Process proc = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = EngineScript,
                        Arguments = $"--external {Port} --accounts \"{AccountsDir}\"",
                        WorkingDirectory = ExternalDir,
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true
                    },
                    EnableRaisingEvents = true
                };
                proc.OutputDataReceived += delegate (object _, DataReceivedEventArgs e) { if (!string.IsNullOrEmpty(e.Data)) Logs.Log($"[ExtBots] {e.Data}"); };
                proc.ErrorDataReceived += delegate (object _, DataReceivedEventArgs e) { if (!string.IsNullOrEmpty(e.Data)) Logs.LogError($"[ExtBots] {e.Data}"); };
                proc.Exited += delegate
                {
                    // Fires on a .NET thread, never touch Unity APIs here. Tick() handles it on the main thread.
                    // Ignore an old engine exiting after a restart replaced it, or we'd falsely prompt.
                    if (ReferenceEquals(engine, proc)) engineExitPending = true;
                };
                engine = proc;
                engineStartTime = Time.realtimeSinceStartup;
                engine.Start();
                engine.BeginOutputReadLine();
                engine.BeginErrorReadLine();
            }
            catch (Exception e)
            {
                Logs.LogError($"External Photon Bots: could not start engine: {e.Message}");
                SetStatus("Engine not found");
                engine = null;
            }
        }

        #region npm dependencies
        /// <summary>Runs `npm install` once per engine build (stamped in node/.deps-ok). Fast no-op when the bundled node_modules are complete, repairs missing packages when they are not.</summary>
        private static IEnumerator InstallDependencies(Action onReady)
        {
            // stamp from package.json mtime: changes whenever the engine zip is re-extracted
            string packageJson = $"{ExternalDir}/node/package.json";
            string stamp = null;
            try { stamp = File.GetLastWriteTimeUtc(packageJson).Ticks.ToString(); } catch { }

            string markerFile = $"{ExternalDir}/node/.deps-ok";
            string marker = null;
            try { marker = File.ReadAllText(markerFile); } catch { }

            if (stamp != null && stamp == marker)
            {
                onReady();
                yield break;
            }

            SetStatus("Installing dependencies...");
            Logs.Log("External Photon Bots: running npm install (first run after engine download/update)");

            bool finished = false;
            int exitCode = -1;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    using (Process npm = Process.Start(new ProcessStartInfo
                    {
                        FileName = "cmd.exe",
                        Arguments = "/c npm install --omit=dev --no-audit --no-fund --loglevel=error",
                        WorkingDirectory = ExternalDir,
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true
                    }))
                    {
                        npm.OutputDataReceived += delegate (object _, DataReceivedEventArgs e) { if (!string.IsNullOrEmpty(e.Data)) Logs.Log($"[ExtBots/npm] {e.Data}"); };
                        npm.ErrorDataReceived += delegate (object _, DataReceivedEventArgs e) { if (!string.IsNullOrEmpty(e.Data)) Logs.Log($"[ExtBots/npm] {e.Data}"); };
                        npm.Start();
                        npm.BeginOutputReadLine();
                        npm.BeginErrorReadLine();
                        npm.WaitForExit(300000); // 5 minute cap
                        exitCode = npm.HasExited ? npm.ExitCode : -1;
                    }
                }
                catch (Exception e)
                {
                    Logs.LogError($"External Photon Bots: npm install failed to run: {e.Message}");
                }
                finished = true;
            });

            while (!finished)
                yield return null;

            if (exitCode == 0)
            {
                try { File.WriteAllText(markerFile, stamp ?? ""); } catch { }
                Logs.Log("External Photon Bots: dependencies ready");
            }
            else
            {
                // engine ships with bundled node_modules: only a hard failure matters, and then we try the bundled set
                Logs.LogError($"External Photon Bots: npm install exited with {exitCode}, trying the bundled modules");
                SetStatus("npm failed, trying bundled deps");
            }

            onReady();
        }
        #endregion

        private static void StopEngine()
        {
            try
            {
                if (engine != null && !engine.HasExited)
                {
                    Broadcast("{\"t\":\"shutdown\"}");
                    Thread.Sleep(300);
                    if (engine != null && !engine.HasExited)
                        try { engine.Kill(); } catch { }
                }
            }
            catch { }
            engine = null;
        }

        public static void RestartEngine()
        {
            StopEngine();
            EnsureEngine(LaunchEngine);
        }

        public static void OpenAccountsFolder()
        {
            Directory.CreateDirectory(AccountsDir);
            Files.Start(AccountsDir);
        }

        public static void ReloadAccounts() => RestartEngine();

        private static async System.Threading.Tasks.Task AcceptLoop(CancellationToken token)
        {
            try
            {
                while (!token.IsCancellationRequested)
                {
                    TcpClient client = await listener.AcceptTcpClientAsync();
                    client.NoDelay = true;
                    lock (clients) clients.Add(client);
                    _ = Pump(client, token);
                }
            }
            catch (Exception) { }
        }

        private static async System.Threading.Tasks.Task Pump(TcpClient client, CancellationToken token)
        {
            byte[] buffer = new byte[8192];
            try
            {
                NetworkStream stream = client.GetStream();
                while (!token.IsCancellationRequested && client.Connected)
                {
                    int read = await stream.ReadAsync(buffer, 0, buffer.Length, token);
                    if (read <= 0) break;

                    // newline-delimited JSON from the engine
                    string text = Encoding.UTF8.GetString(buffer, 0, read);
                    foreach (string line in text.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries))
                        incoming.Enqueue(line.Trim());
                }
            }
            catch (Exception) { }
            finally
            {
                lock (clients) clients.Remove(client);
                try { client.Close(); } catch { }
            }
        }

        public static bool CanSendShots
        {
            get { lock (clients) return clients.Count > 0; }
        }

        // The engine knows which bots are in the room, so it picks the one that launches this
        public static void SendShot(BotShot shot) =>
            Broadcast("{\"t\":\"fire\",\"d\":" + JsonUtility.ToJson(shot) + "}");

        private static readonly Queue<float> busyUntil = new Queue<float>();
        /// <summary>How many bots in the room can play a hand tap right now.</summary>
        public static int FreeTaps
        {
            get
            {
                while (busyUntil.Count > 0 && Time.time >= busyUntil.Peek()) busyUntil.Dequeue();
                return RoomBots - busyUntil.Count;
            }
        }

        // The engine picks the bot that has been quiet the longest
        public static void SendTap(int sound, float volume)
        {
            float delay = iiMenu.Modules.Categories.Sound.Audio.SoundSpamDelay;
            busyUntil.Enqueue(Time.time + delay);
            Broadcast("{\"t\":\"tap\",\"d\":" + JsonUtility.ToJson(new BotTap
            {
                sound = sound,
                volume = volume,
                rpcIndex = TapRpcIndex,
                delay = delay
            }) + "}");
        }

        public static void SendLegs(HumanRig.LegsPacket legs) =>
            Broadcast("{\"t\":\"legs\",\"d\":" + Files.ToJson(legs) + "}");

        private static void Broadcast(string json)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(json + "\n");

            TcpClient[] snapshot;
            lock (clients) snapshot = clients.ToArray();

            foreach (TcpClient client in snapshot)
            {
                try
                {
                    NetworkStream stream = client.GetStream();
                    if (client.Connected)
                        stream.Write(bytes, 0, bytes.Length);
                }
                catch (Exception)
                {
                    lock (clients) clients.Remove(client);
                    try { client.Close(); } catch { }
                }
            }
        }

        private static void SetStatus(string text)
        {
            Module status = Manager.GetIndex("External Photon Bots Status");
            if (status != null)
                status.displayName = text ?? "External Photon Bots are off";
        }
        #endregion

        #region Phantom link
        private static bool tokenLoaded;
        private static bool linking;
        private static string PhantomTokenFile => $"{PluginInfo.BaseDirectory}/iiMenu_PhantomKey.txt";

        public static void LoadPhantomToken()
        {
            if (tokenLoaded) return;
            tokenLoaded = true;
            try { if (File.Exists(PhantomTokenFile)) PhantomToken = File.ReadAllText(PhantomTokenFile).Trim(); } catch { }
            if (!string.IsNullOrEmpty(PhantomToken))
                Coroutines.instance.StartCoroutine(FetchPhantomStatus());
        }

        public static void LinkPhantom()
        {
            if (linking)
            {
                Notifications.SendFormat("yellow", "PHANTOM", "Already waiting for you to enter the code on the dashboard.");
                return;
            }
            linking = true;
            Coroutines.instance.StartCoroutine(DoLink());
        }

        private static IEnumerator DoLink()
        {
            string code = null, linkId = null;
            using (UnityWebRequest req = new UnityWebRequest($"{PhantomAuthBase}/phantom/link/start", "POST") { downloadHandler = new DownloadHandlerBuffer() })
            {
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success)
                {
                    try { JObject j = JObject.Parse(req.downloadHandler.text); code = (string)j["code"]; linkId = (string)j["linkId"]; }
                    catch (Exception e) { Logs.LogError($"Phantom link parse failed: {e.Message}"); }
                }
            }

            if (string.IsNullOrEmpty(code) || string.IsNullOrEmpty(linkId))
            {
                Notifications.SendFormat("red", "PHANTOM", "Could not start linking, try again later.");
                linking = false;
                yield break;
            }

            Prompt($"Log in at phantomalts.site, open your dashboard and enter this code to link your menu:\n\n{code}\n\nWaiting for you to enter it...", ("Cancel", () => linking = false));
            PromptData prompt = prompts[prompts.Count - 1];
            Notifications.SendFormat("green", "PHANTOM", $"Enter {code} on your Phantom dashboard to link.");

            for (int i = 0; i < 200 && linking; i++)
            {
                yield return new WaitForSecondsRealtime(3f);
                if (!linking) yield break;

                string status = null;
                using (UnityWebRequest poll = UnityWebRequest.Get($"{PhantomAuthBase}/phantom/link/poll?linkId={UnityWebRequest.EscapeURL(linkId)}"))
                {
                    yield return poll.SendWebRequest();
                    if (poll.result != UnityWebRequest.Result.Success) continue;
                    try
                    {
                        JObject j = JObject.Parse(poll.downloadHandler.text);
                        status = (string)j["status"];
                        if (status == "linked")
                        {
                            PhantomToken = (string)j["token"];
                            try { File.WriteAllText(PhantomTokenFile, PhantomToken); } catch { }
                        }
                    }
                    catch { continue; }
                }

                if (status == "linked")
                {
                    linking = false;
                    ClosePrompt(prompt);
                    yield return FetchPhantomStatus();
                    Notifications.SendFormat("green", "PHANTOM", "Menu linked to your Phantom account.");
                    yield break;
                }
                if (status == "expired")
                {
                    linking = false;
                    ClosePrompt(prompt);
                    Notifications.SendFormat("red", "PHANTOM", "Link code expired, try linking again.");
                    yield break;
                }
            }
            linking = false;
            ClosePrompt(prompt);
        }

        public static IEnumerator FetchPhantomStatus()
        {
            if (string.IsNullOrEmpty(PhantomToken)) yield break;
            using UnityWebRequest req = UnityWebRequest.Get($"{PhantomAuthBase}/phantom/lite-status?token={UnityWebRequest.EscapeURL(PhantomToken)}");
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success) yield break;
            try
            {
                JObject j = JObject.Parse(req.downloadHandler.text);
                PhantomPlan = (int?)j["limit"] ?? 0;
                string tier = (string)j["tier"] ?? "none";
                int remaining = (int?)j["remaining"] ?? PhantomPlan;
                Notifications.SendFormat("green", "PHANTOM", PhantomPlan > 0
                    ? $"Phantom plan: {tier}, up to {PhantomPlan} bots ({remaining} accounts left this month)."
                    : "No active Phantom plan on this account.");
            }
            catch (Exception e) { Logs.Debug(e); }
        }
        #endregion

        #region Tick
        public static void Tick()
        {
            if (!Enabled) { BotManager.Refresh(); return; }

            BotGrab.Tick();

            Voices voices = Voices.Get();
            if (MicVisualizer || CopyMicrophone)
                Voices.OutputProcessors[LevelProcessor] = SampleMicLevel;
            else
            {
                Voices.OutputProcessors.Remove(LevelProcessor);
                currentMicLevel = 0f;
            }

            if (emote != null && emote.Finished)
                StopEmote();

            if (CopyMicrophone || PlaySoundboard || emote != null)
            {
                SO_NetworkVoiceSettings settings = NetworkSystem.Instance.VoiceSettingsSO;
                byte[] chunk = microphone.Listen((int)(HighQualityMicrophone ? settings.SubsSamplingRate : settings.SamplingRate), CopyMicrophone);
                if (chunk != null)
                    Broadcast("{\"t\":\"mic\",\"d\":\"" + Convert.ToBase64String(chunk) + "\"}");
            }
            else
                microphone.Stop();

            while (incoming.TryDequeue(out string message))
                Handle(message);

            if (engineExitPending)
            {
                engineExitPending = false;
                if (Enabled)
                {
                    if (Time.realtimeSinceStartup < engineStartTime + 5f)
                    {
                        Logs.LogError("External Photon Bots: engine exited immediately (is the .NET 8 runtime installed?)");
                        Prompt("External Photon Bots: the bot engine exited immediately. It needs the .NET 8 Desktop Runtime. Install it from dotnet.microsoft.com, then restart the game.", ("Open .NET download", () => Files.OpenURL("https://dotnet.microsoft.com/download/dotnet/8.0")));
                        SetStatus("Engine failed to start (.NET 8?)");
                    }
                    else
                        SetStatus("Engine exited, restart it");
                }
            }

            if (Time.unscaledTime < nextSend) return;
            bool moving = CopyMovement || CopyMovementTrail || MicVisualizer || emote != null || BotGrab.External.Moving;
            nextSend = Time.unscaledTime + 1f / (moving ? 30f : 10f);

            int count;
            lock (clients) count = clients.Count;

            bool running = engine != null && !engine.HasExited;

            SetStatus(!EngineInstalled
                ? "Engine not downloaded, enable to get it"
                : !running
                    ? "Engine not running, restart it"
                    : count == 0 ? "Engine running, waiting for bots" : $"{count} bot{(count == 1 ? "" : "s")} connected");

            Broadcast("{\"t\":\"state\",\"d\":" + CurrentState()[..^1] + ",\"config\":" + Files.ToJson(BuildConfig()) + "}}");
        }

        private static void Handle(string text)
        {
            try
            {
                if (text.Contains("\"t\":\"bots\""))
                {
                    JToken data = JObject.Parse(text)["d"];
                    botRoom = (string)data["room"];
                    botCount = (int)data["count"];
                    BotGrab.External.SetBots(botRoom, data["actors"].ToObject<int[]>());
                }
                else if (text.Contains("\"t\":\"log\""))
                {
                    int start = text.IndexOf("\"msg\":\"") + 6;
                    if (start > 6)
                        Logs.Log($"[ExtBots] {text.Substring(start, text.LastIndexOf('"') - start)}");
                }
            }
            catch (Exception e) { Logs.Debug(e); }
        }
        #endregion
    }
}
