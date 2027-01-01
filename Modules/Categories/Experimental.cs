/*
 * ii's Stupid Menu  Modules/Categories/Experimental.cs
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

using GorillaLocomotion;
using GorillaTagScripts.VirtualStumpCustomMaps;
using Photon.Pun;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Interface;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using ExitGames.Client.Photon;
using Photon.Realtime;
using Unity.Mathematics;
using Voxels;
using System.Reflection;
using iiMenu.Modules.Classes;
using static iiMenu.Extensions.Players;
using static iiMenu.Frontend.Keyboard;
using static iiMenu.Frontend.Prompts;
using static iiMenu.Frontend.Settings;
using static iiMenu.Libraries.Networking.LocalPlayer;

namespace iiMenu.Modules.Categories
{
    public static class Experimental
    {
        #region Settings
        private static readonly Dictionary<Renderer, (Material old, Material replacement)> oldMats = new Dictionary<Renderer, (Material, Material)>();

        public static int restartIndex;
        public static float restartDelay;
        public static Vector3 restartPosition;
        public static string restartRoom;

        public static List<string> platExcluded = new List<string>();

        public static bool AdminPlatformsLastLeft;
        public static bool AdminPlatformsLastRight;

        public static Vector3 speedLastVel;

        public static bool muted;


        public static bool userTagHooked;

        public static bool tracerTagHooked;


        public static string targetRoom;

        public static string targetNotification;
        public static int[] oldTryOn;
        #endregion

        #region Methods
        public static void FixDuplicateButtons()
        {
            int duplicateButtons = 0;
            List<string> previousNames = new List<string>();
            foreach (Module[] buttonn in Manager.modules.Values)
            {
                foreach (Module button in buttonn)
                {
                    if (previousNames.Contains(button.name))
                    {
                        string buttonText = button.RenderName;
                        button.displayName = buttonText;
                        button.name += "X";
                        duplicateButtons++;
                    }
                    previousNames.Add(button.name);
                }
            }
            Notifications.SendFormat("green", "SUCCESS", "Successfully fixed " + duplicateButtons + " broken buttons.");
        }
        public static void BetterFPSBoost()
        {
            foreach (Renderer v in Resources.FindObjectsOfTypeAll<Renderer>())
            {
                try
                {
                    Material old = v.sharedMaterial;
                    if (old != null && v.gameObject.scene.IsValid() && !oldMats.ContainsKey(v) && old.shader.name == "GorillaTag/UberShader")
                    {
                        Material replacement = new Material(GameObj.FindShader("GorillaTag/UberShader"))
                        {
                            color = old.color
                        };
                        oldMats.Add(v, (old, replacement));
                        v.sharedMaterial = replacement;
                    }
                }
                catch (Exception exception) { Logs.LogError(string.Format("mat error {1} - {0}", exception.Message, exception.StackTrace)); }
            }
        }

        public static void DisableBetterFPSBoost()
        {
            foreach (KeyValuePair<Renderer, (Material old, Material replacement)> v in oldMats)
            {
                if (v.Key != null)
                    v.Key.sharedMaterial = v.Value.old;

                UnityEngine.Object.Destroy(v.Value.replacement);
            }

            oldMats.Clear();
        }

        public static void DumpSoundData()
        {
            string text = "Handtap Sound Data\n(from GorillaLocomotion.GTPlayer.Instance.materialData)";
            int i = 0;
            foreach (GTPlayer.MaterialData oneshot in References.Player.materialData)
            {
                try
                {
                    text += "\n====================================\n";
                    text += i + " ; " + oneshot.matName + " ; " + oneshot.slidePercent + "% ; " + (oneshot.audio == null ? "none" : oneshot.audio.name);
                }
                catch { Logs.Log("Failed to log sound"); }
                i++;
            }
            text += "\n====================================\n";
            text += PluginInfo.GeneratedFileFooter;
            string fileName = $"{PluginInfo.BaseDirectory}/SoundData.txt";

            File.WriteAllText(fileName, text);

            string filePath = Files.GetGamePath() + "/" + fileName;
            Files.Start(filePath);
        }

        public static void DumpRPCData()
        {
            string text = "RPC Data\n(from PhotonNetwork.PhotonServerSettings.RpcList)";
            int i = 0;
            foreach (string name in PhotonNetwork.PhotonServerSettings.RpcList)
            {
                try
                {
                    text += "\n====================================\n";
                    text += i + " ; " + name;
                }
                catch { Logs.Log("Failed to log RPC"); }
                i++;
            }
            text += "\n====================================\n";
            text += PluginInfo.GeneratedFileFooter;
            string fileName = $"{PluginInfo.BaseDirectory}/RPCData.txt";

            File.WriteAllText(fileName, text);

            string filePath = Files.GetGamePath() + "/" + fileName;
            Files.Start(filePath);
        }

        public static void BlankPage()
        {
            Manager.modules["Temporary Category"] = Array.Empty<Module>();
            Manager.CurrentCategoryName = "Temporary Category";
        }

        public static void CopyCustomGamemodeScript()
        {
            string script = CustomGameMode.LuaScript;

            if (string.IsNullOrEmpty(script))
                Notifications.SendFormat("yellow", "WARNING", "This map does not have a Lua script.", 5000);
            else
            {
                Notifications.SendFormat("green", "SUCCESS", "Copied map script to your clipboard.", 5000);
                GUIUtility.systemCopyBuffer = script;
            }
        }

        public static void CopyCustomMapID()
        {
            string id = CustomMapManager.currentRoomMapModId._id.ToString();
            Notifications.SendFormat("green", "SUCCESS", "" + id, 5000);
            GUIUtility.systemCopyBuffer = id;
        }
        public static void SafeRestartGame()
        {
            string restartDataPath = $"{PluginInfo.BaseDirectory}/RestartData.txt";
            switch (restartIndex)
            {
                case 0:
                    if (File.Exists(restartDataPath))
                    {
                        string data = File.ReadAllText(restartDataPath);
                        restartRoom = data.Split(";")[0];
                        List<string> positionData = data.Split(";")[1].Split(",").ToList();
                        restartPosition = new Vector3(float.Parse(positionData[0]), float.Parse(positionData[1]), float.Parse(positionData[2]));
                        restartIndex = 3;
                    }
                    else
                    {
                        restartRoom = Networking.InRoom ? PhotonNetwork.CurrentRoom.Name : "";
                        restartPosition = References.Player.transform.position;
                        restartIndex = 1;
                    }
                    restartDelay = Time.time + 6f;
                    break;
                case 1:
                    File.WriteAllText(restartDataPath, restartRoom + $";{restartPosition.x},{restartPosition.y},{restartPosition.z}");
                    restartIndex = 2;
                    break;
                case 2:
                    if (File.Exists(restartDataPath) && Time.time > restartDelay)
                    {
                        Important.RestartGame();
                        restartIndex = 4;
                    }
                    break;
                case 3:
                    if (!Networking.InRoom && restartRoom != "")
                    {
                        if (Important.queueCoroutine == null && Time.time > restartDelay)
                            Room.QueueRoom(restartRoom);
                    }
                    else
                    {
                        TeleportPlayer(restartPosition);
                        File.Delete(restartDataPath);
                        Notifications.SendFormat("green", "SUCCESS", "Restarted game with information.");
                        restartIndex = 4;
                        Manager.GetIndex("Safe Restart Game").SetEnabled(false);
                    }
                    break;
            }
        }
        public static void GetTargetRoom() =>
            Prompt("What room would you like the users to join?", true, ("Done", () => targetRoom = keyboardInput), ("Cancel", null));

        // Snapshot of the original category layout, taken before disorganizing so it can be restored.
        private static Dictionary<string, Module[]> disorganizeBackup;

        public static void DisorganizeMenu()
        {
            if (disorganized)
                return;

            disorganizeBackup = new Dictionary<string, Module[]>();
            foreach (KeyValuePair<string, Module[]> category in Manager.modules)
                disorganizeBackup[category.Key] = (Module[])category.Value.Clone();

            disorganized = true;

            List<Module> everything = new List<Module>();
            foreach (Module[] buttonArray in disorganizeBackup.Values)
                everything.AddRange(buttonArray);

            foreach (string category in disorganizeBackup.Keys)
                Manager.modules[category] = new Module[0];

            Manager.modules["Main"] = everything.ToArray();

            Manager.CurrentCategoryName = "Main";
            Frontend.Core.ReloadMenu();
        }

        public static void ReorganizeMenu()
        {
            if (!disorganized)
                return;

            if (disorganizeBackup != null)
            {
                foreach (KeyValuePair<string, Module[]> category in disorganizeBackup)
                    Manager.modules[category.Key] = category.Value;

                disorganizeBackup = null;
            }

            disorganized = false;

            Manager.CurrentCategoryName = "Main";
            Frontend.Core.ReloadMenu();
        }
        #endregion

        #region Networked crash methods
        private static float _tableCrashNext;
        private static float _voxelChunkCrashNext;
        private static float _voxelDensityCrashNext;
        private static readonly byte[] _tableCrashBytes = new byte[15000];
        private static MethodInfo _lz4Pickle;

        private static GameEntityManager GetEntityManager()
        {
            foreach (GameEntityManager manager in UnityEngine.Object.FindObjectsByType<GameEntityManager>(FindObjectsSortMode.None))
                if (manager != null && manager.GetComponent<PhotonView>() != null)
                    return manager;
            return null;
        }

        private static VoxelWorld GetVoxelWorld()
        {
            VoxelWorld[] worlds = UnityEngine.Object.FindObjectsByType<VoxelWorld>(FindObjectsSortMode.None);
            return worlds.Length > 0 ? worlds[0] : null;
        }

        private static void SendRoomEvent(byte key, object[] args, int[] targets)
        {
            if (!PhotonNetwork.InRoom)
                return;

            object[] payload = new object[3];
            payload[0] = NetworkSystem.Instance.ServerTimestamp;
            payload[1] = key;
            payload[2] = args;

            RaiseEventOptions options = new RaiseEventOptions();
            if (targets == null)
                options.Receivers = ReceiverGroup.Others;
            else
                options.TargetActors = targets;

            PhotonNetwork.RaiseEvent(3, payload, options, SendOptions.SendReliable);
        }

        private static byte[] Lz4Pickle(byte[] data)
        {
            if (_lz4Pickle == null)
            {
                Type pickler = Type.GetType("K4os.Compression.LZ4.LZ4Pickler, K4os.Compression.LZ4");
                if (pickler != null)
                    _lz4Pickle = pickler.GetMethod("Pickle", new[] { typeof(byte[]) });
            }
            return _lz4Pickle != null ? (byte[])_lz4Pickle.Invoke(null, new object[] { data }) : null;
        }

        private static void EntityTableCrash(VRRig target)
        {
            if (!PhotonNetwork.IsMasterClient || Time.time < _tableCrashNext)
                return;

            GameEntityManager manager = GetEntityManager();
            if (manager == null)
                return;
            PhotonView view = manager.GetComponent<PhotonView>();
            if (view == null)
                return;

            _tableCrashNext = Time.time + 0.3f;
            const int totalBytes = 30000;

            if (target != null)
            {
                Player player = PhotonNetwork.CurrentRoom.GetPlayer(GetPlayerFromVRRig(target).ActorNumber);
                if (player == null)
                    return;
                view.RPC("SendTableDataRPC", player, 0, totalBytes, _tableCrashBytes);
                view.RPC("SendTableDataRPC", player, 1, totalBytes, _tableCrashBytes);
            }
            else
            {
                view.RPC("SendTableDataRPC", RpcTarget.Others, 0, totalBytes, _tableCrashBytes);
                view.RPC("SendTableDataRPC", RpcTarget.Others, 1, totalBytes, _tableCrashBytes);
            }
        }

        public static void EntityTableCrashGun() =>
            GunLibrary.Target(EntityTableCrash, new GunLibrary.GunSettings { locks = true });
        public static void EntityTableCrashAll() => EntityTableCrash(null);

        private static void VoxelChunkCrash(VRRig target)
        {
            if (!PhotonNetwork.IsMasterClient || Time.time < _voxelChunkCrashNext)
                return;

            VoxelWorld world = GetVoxelWorld();
            if (world == null)
                return;

            _voxelChunkCrashNext = Time.time + 0.5f;
            int3 chunkId = world.chunks.Count > 0 ? world.chunks.Keys.First() : new int3(0, 0, 0);
            object[] args = new object[] { world.Id, chunkId, UnityEngine.Random.Range(int.MinValue, int.MaxValue), 300000000 };
            SendRoomEvent(103, args, target != null ? new[] { GetPlayerFromVRRig(target).ActorNumber } : null);
        }

        public static void VoxelChunkCrashGun() =>
            GunLibrary.Target(VoxelChunkCrash, new GunLibrary.GunSettings { locks = true });
        public static void VoxelChunkCrashAll() => VoxelChunkCrash(null);

        private static void VoxelDensityCrash(VRRig target)
        {
            if (!PhotonNetwork.IsMasterClient || Time.time < _voxelDensityCrashNext)
                return;

            VoxelWorld world = GetVoxelWorld();
            if (world == null)
                return;

            byte[] data = Lz4Pickle(new byte[2000]);
            if (data == null)
                return;

            _voxelDensityCrashNext = Time.time + 0.5f;
            BoundsInt bounds = new BoundsInt(Vector3Int.zero, new Vector3Int(222, 3920, 4911));
            object[] args = new object[] { world.Id, bounds, data };
            SendRoomEvent(105, args, target != null ? new[] { GetPlayerFromVRRig(target).ActorNumber } : null);
        }

        public static void VoxelDensityCrashGun() =>
            GunLibrary.Target(VoxelDensityCrash, new GunLibrary.GunSettings { locks = true });
        public static void VoxelDensityCrashAll() => VoxelDensityCrash(null);

        private static void EventFloodKick(VRRig target)
        {
            if (!PhotonNetwork.InRoom)
                return;

            int[] targets = target != null ? new[] { GetPlayerFromVRRig(target).ActorNumber } : null;
            object[] args = new object[] { 0, 1f, false };
            for (int i = 0; i < 2; i++)
                SendRoomEvent(3, args, targets);
        }

        public static void EventFloodKickGun() =>
            GunLibrary.Target(EventFloodKick, new GunLibrary.GunSettings { locks = true });

        public static void EventFloodKickAll() => EventFloodKick(null);

        private static readonly float[] _lagDebounce = new float[4];
        private static byte[] _voxelLagData;

        private static int LagAmount => Overpowered.lagAmount > 0 ? Overpowered.lagAmount : Overpowered.LagAmounts[Overpowered.lagIndex];
        private static float LagDelay => Overpowered.lagDelay > 0f ? Overpowered.lagDelay : Overpowered.LagDelays[Overpowered.lagIndex];

        private static RaiseEventOptions LagTargets(VRRig target)
        {
            RaiseEventOptions options = new RaiseEventOptions();
            if (target != null)
                options.TargetActors = new[] { target.GetPlayer().ActorNumber };
            else
                options.Receivers = ReceiverGroup.Others;
            return options;
        }

        private static void Pump(byte code, object data, RaiseEventOptions options)
        {
            if (!PhotonNetwork.InRoom)
                return;
            for (int i = 0; i < LagAmount; i++)
                PhotonNetwork.RaiseEvent(code, data, options, SendOptions.SendUnreliable);
        }

        private static void PumpRoom(byte key, object[] args, RaiseEventOptions options)
        {
            if (!PhotonNetwork.InRoom)
                return;
            object[] payload = new object[3];
            payload[0] = NetworkSystem.Instance.ServerTimestamp;
            payload[1] = key;
            payload[2] = args;
            for (int i = 0; i < LagAmount; i++)
                PhotonNetwork.RaiseEvent(3, payload, options, SendOptions.SendUnreliable);
        }

        private static void HitLag(VRRig target)
        {
            if (!PhotonNetwork.InRoom || Time.time < _lagDebounce[0])
                return;
            _lagDebounce[0] = Time.time + LagDelay;

            if (target != null)
                PumpRoom(9, new object[] { new Vector3(0f, 1f, 0f), 10f, target.GetPlayer().ActorNumber }, LagTargets(target));
            else
                foreach (VRRig rig in ActiveRigs)
                    if (rig && !rig.IsLocal())
                        PumpRoom(9, new object[] { new Vector3(0f, 1f, 0f), 10f, rig.GetPlayer().ActorNumber }, LagTargets(rig));
        }

        public static void HitLagGun() => GunLibrary.Target(HitLag, new GunLibrary.GunSettings { locks = true });
        public static void HitLagAll() => HitLag(null);

        private static void EffectLag(VRRig target)
        {
            if (!PhotonNetwork.InRoom || Time.time < _lagDebounce[1])
                return;
            if (RoomSystem.s_effects.Count == 0)
                return;
            int id = RoomSystem.s_effects.Keys.First();
            _lagDebounce[1] = Time.time + LagDelay;
            PumpRoom(14, new object[] { id }, LagTargets(target));
        }

        public static void EffectLagGun() => GunLibrary.Target(EffectLag, new GunLibrary.GunSettings { locks = true });
        public static void EffectLagAll() => EffectLag(null);

        private static void LuauLag(VRRig target)
        {
            if (!PhotonNetwork.InRoom || Time.time < _lagDebounce[2])
                return;
            _lagDebounce[2] = Time.time + LagDelay;
            Pump(180, new object[] { "x" }, LagTargets(target));
        }

        public static void LuauLagGun() => GunLibrary.Target(LuauLag, new GunLibrary.GunSettings { locks = true });
        public static void LuauLagAll() => LuauLag(null);

        private static void VoxelLag(VRRig target)
        {
            if (!PhotonNetwork.IsMasterClient || Time.time < _lagDebounce[3])
                return;
            VoxelWorld world = GetVoxelWorld();
            if (world == null)
                return;
            if (_voxelLagData == null)
            {
                _voxelLagData = Lz4Pickle(new byte[1728]);
                if (_voxelLagData == null)
                    return;
            }
            _lagDebounce[3] = Time.time + LagDelay;
            BoundsInt bounds = new BoundsInt(Vector3Int.zero, new Vector3Int(11, 11, 11));
            PumpRoom(105, new object[] { world.Id, bounds, _voxelLagData }, LagTargets(target));
        }

        public static void VoxelLagGun() => GunLibrary.Target(VoxelLag, new GunLibrary.GunSettings { locks = true });
        public static void VoxelLagAll() => VoxelLag(null);

        private static PhotonView _cycleRpc;
        private static int _cycleNetA;
        private static int _cycleNetB;
        private static int _cyclePhase;
        private static float _cycleNext;
        private static bool _cycleHasPair;

        private static void ResetAttachCycle()
        {
            _cycleHasPair = false;
            _cyclePhase = 0;
            _cycleRpc = null;
        }

        private static void SetAttachPair(GameEntityManager manager, GameEntity attach, GameEntity onto)
        {
            if (_cycleHasPair || manager == null || attach == null || onto == null || attach == onto)
                return;

            int netAttach = manager.GetNetIdFromEntityId(attach.id);
            int netOnto = manager.GetNetIdFromEntityId(onto.id);
            if (!manager.IsValidNetId(netAttach) || !manager.IsValidNetId(netOnto))
                return;

            PhotonView view = manager.GetComponent<PhotonView>();
            if (view == null)
                return;

            _cycleRpc = view;
            _cycleNetA = netAttach;
            _cycleNetB = netOnto;
            _cyclePhase = 0;
            _cycleHasPair = true;
        }

        private static void PumpAttachCycle()
        {
            if (!PhotonNetwork.IsMasterClient || _cycleRpc == null || Time.time < _cycleNext)
                return;

            _cycleNext = Time.time + 0.5f;

            if (_cyclePhase == 0)
            {
                _cycleRpc.RPC("AttachEntityRPC", RpcTarget.All, _cycleNetA, _cycleNetB, 0, Vector3.zero, Quaternion.identity, null, PhotonNetwork.Time);
                _cyclePhase = 1;
            }
            else
            {
                _cycleRpc.RPC("AttachEntityRPC", RpcTarget.All, _cycleNetB, _cycleNetA, 0, Vector3.zero, Quaternion.identity, null, PhotonNetwork.Time);
                _cyclePhase = 0;
                _cycleHasPair = false;
            }
        }

        private static GameEntity NearestEntity(GameEntityManager manager, Vector3 point, GameEntity skip)
        {
            GameEntity best = null;
            float bestSqr = 100f;
            foreach (GameEntity entity in manager.GetGameEntities())
            {
                if (entity == null || entity == skip)
                    continue;
                float sqr = (entity.transform.position - point).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = entity;
                }
            }
            return best;
        }

        public static void AttachCycleGun()
        {
            GunLibrary.Aim(gunData =>
            {
                GameEntity aimed = gunData.Ray.collider != null ? gunData.Ray.collider.GetComponentInParent<GameEntity>() : null;
                if (aimed != null && aimed.manager != null)
                    SetAttachPair(aimed.manager, aimed, NearestEntity(aimed.manager, aimed.transform.position, aimed));
                PumpAttachCycle();
            }, new GunLibrary.GunSettings { onIdle = ResetAttachCycle });
        }

        public static void AttachCycleAll()
        {
            GameEntityManager manager = GetEntityManager();
            if (manager != null)
            {
                Vector3 origin = References.LocalRig != null ? References.LocalRig.transform.position : Vector3.zero;
                GameEntity first = NearestEntity(manager, origin, null);
                if (first != null)
                    SetAttachPair(manager, first, NearestEntity(manager, first.transform.position, first));
            }
            PumpAttachCycle();
        }
        #endregion
    }
}
