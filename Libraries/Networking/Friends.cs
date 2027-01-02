/*
 * ii's Stupid Menu  Libraries/Networking/Friends.cs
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

using iiMenu.Modules.Classes.Anime;
using iiMenu.Modules.Classes.Hands;
using iiMenu.Modules.Classes.Making;
using iiMenu.Modules.Classes.Movement;
using iiMenu.Modules.Classes.Scenery;
using iiMenu.Modules.Classes.Toys;
using ExitGames.Client.Photon;
using GorillaExtensions;
using Photon.Pun;
using Photon.Realtime;
using iiMenu.Backend;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Controls;
using iiMenu.Libraries.Core;
using iiMenu.Modules.Categories;
using iiMenu.Modules.Classes;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Rendering;
using Valve.Newtonsoft.Json;
using Valve.Newtonsoft.Json.Linq;
using static iiMenu.Extensions.Colors;
using static iiMenu.Extensions.Players;
using static iiMenu.Frontend.Core;
using static iiMenu.Frontend.Keyboard;
using static iiMenu.Frontend.Prompts;
using static iiMenu.Frontend.Resources.Fonts;
using static iiMenu.Frontend.Settings;
using static iiMenu.Libraries.Audio.Sounds;
using Console = iiMenu.Backend.Console;
using JoinType = GorillaNetworking.JoinType;
using Manager = iiMenu.Modules.Manager;
using Module = iiMenu.Modules.Module;
using Settings = iiMenu.Modules.Categories.Settings;
using TextMeshPro = TMPro.TextMeshPro;
using Payload = System.Collections.Generic.Dictionary<string, object>;

namespace iiMenu.Libraries.Networking
{
    [AddOnStart(AttachTo = typeof(ServerData))]
    public class Friends : MonoBehaviour
    {
        #region Friend Manager Code

        private struct GameObjectData
        {
            public GameObject AssociatedGameObject;
            public Vector3 TargetPosition;
            public Vector3 OldTargetPosition;
            public Quaternion TargetRotation;
            public Quaternion OldTargetRotation;

            public readonly void InterpolateBetween(float t)
            {
                AssociatedGameObject.transform.position = Vector3.Lerp(OldTargetPosition, TargetPosition, t);
                AssociatedGameObject.transform.rotation = Quaternion.Lerp(OldTargetRotation, TargetRotation, t);
            }
        }

        public static Friends instance = null;

        private readonly Dictionary<VRRig, (float, GameObjectData[], GameObject)> rigDatas = new Dictionary<VRRig, (float, GameObjectData[], GameObject)>();
        private readonly Dictionary<VRRig, float> rigUpdateDelays = new Dictionary<VRRig, float>();

        private float UpdateTime;
        private string FriendResponse;
        public const byte FriendByte = 75;
        public const byte OldFriendByte = Constants.Network.SUBSCRIPTION_GIFT_CLAIMED;
        private const float RigDespawnTime = 0.5f;

        public FriendData List = new FriendData { friends = new Dictionary<string, FriendData.Friend>(), incoming = new Dictionary<string, FriendData.PendingFriend>(), outgoing = new Dictionary<string, FriendData.PendingFriend>() };

        public void Awake()
        {
            instance = this;

            if (!ServerData.ServerDataEnabled)
            {
                enabled = false;
                return;
            }

            UpdateTime = Time.time + 5f;

            gameObject.AddComponent<FriendWebSocket>();

            ManagerRegistry.NetworkSystem.OnJoinedRoomEvent += CheckAllPlayersFriends;
            ManagerRegistry.NetworkSystem.OnJoinedRoomEvent += SendPresence;
            ManagerRegistry.NetworkSystem.OnReturnedToSinglePlayer += SendPresence;
            ManagerRegistry.NetworkSystem.OnPlayerJoined += CheckPlayerFriends;

            ManagerRegistry.NetworkingClient.EventReceived += EventReceived;
            ManagerRegistry.NetworkingClient.EventReceived += AnimeNet.Receive;
            ManagerRegistry.NetworkingClient.EventReceived += MoveNet.Receive;
            ManagerRegistry.NetworkingClient.EventReceived += TvNet.Receive;
            ManagerRegistry.NetworkingClient.EventReceived += SpellNet.Receive;
            ManagerRegistry.NetworkingClient.EventReceived += Making.Receive;
            ManagerRegistry.NetworkingClient.EventReceived += SceneryNet.Receive;
        }

        private static Material starMaterial;
        private static Texture2D starTexture;

        private static float updateRigDelay;
        private static bool pingingState;

        private static GameObject pingObject;
        private static readonly Dictionary<VRRig, GameObject> starPool = new Dictionary<VRRig, GameObject>();

        public static bool RigNetworking = true;
        public static bool SizeNetworking = true;
        public static bool PlatformNetworking = true;
        public static bool GunNetworking;
        public static bool Pinging = true;

        public static bool InviteNotifications = true;
        public static bool PreferenceSharing = true;
        public static bool ThemeSharing = true;
        public static bool MacroSharing = true;

        public static bool SoundEffects = true;
        public static bool Messaging = true;

        public static bool PhysicalPlatforms;

        public void Update()
        {
            if (Time.time > UpdateTime)
            {
                UpdateTime = Time.time + 30f;
                instance.StartCoroutine(UpdateFriendsList());
            }

            UpdateGuns();
            UpdateSizes();
            ToyNet.Update();
            TvNet.Update();
            AnimeNet.Update();
            MoveNet.Update();
            Making.Update();
            SceneryNet.Update();

            if (starPool.Count > 0)
            {
                staleRigs.Clear();
                foreach (KeyValuePair<VRRig, GameObject> star in starPool)
                {
                    if (Players.ActiveRigs.Contains(star.Key) && IsPlayerFriend(GetPlayerFromVRRig(star.Key)))
                        continue;

                    staleRigs.Add(star.Key);
                    Destroy(star.Value);
                }

                foreach (VRRig rig in staleRigs)
                    starPool.Remove(rig);
            }

            staleRigs.Clear();

            foreach ((VRRig rig, (float lastRigUpdate, GameObjectData[] gameObjectDatas, GameObject nametag)) in rigDatas)
            {
                float timeSinceLastRigUpdate = Time.time - lastRigUpdate;

                if (timeSinceLastRigUpdate > RigDespawnTime)
                {
                    staleRigs.Add(rig);
                    continue;
                }

                float delay = rigUpdateDelays.GetValueOrDefault(rig, 0.1f);
                float t = timeSinceLastRigUpdate / delay;
                foreach (GameObjectData gameObjectData in gameObjectDatas)
                    gameObjectData.InterpolateBetween(t);

                nametag.transform.LookAt(References.MainCamera.transform.position);
                nametag.transform.Rotate(0f, 180f, 0f);
            }

            foreach (VRRig rig in staleRigs)
            {
                (_, GameObjectData[] gameObjectDatas, GameObject nametag) = rigDatas[rig];
                rigDatas.Remove(rig);
                foreach (GameObjectData gameObjectData in gameObjectDatas)
                    Destroy(gameObjectData.AssociatedGameObject);

                Destroy(nametag);
            }

            if (ManagerRegistry.NetworkSystem.InRoom)
            {
                NetPlayer[] allFriends = GetAllFriendsInRoom();
                foreach (NetPlayer player in allFriends)
                {
                    VRRig playerRig = GetVRRigFromPlayer(player);
                    if (playerRig == null) continue;
                    if (!starPool.TryGetValue(playerRig, out GameObject playerStar))
                    {
                        playerStar = Modules.Classes.GlobalScale.Register(GameObject.CreatePrimitive(PrimitiveType.Cube));
                        Destroy(playerStar.GetComponent<Collider>());

                        if (starMaterial == null)
                        {
                            if (starTexture == null)
                                starTexture = Core.Assets.LoadTextureFromResource($"{PluginInfo.ClientResourcePath}.star.png");

                            starMaterial = new Material(GameObj.FindShader("Universal Render Pipeline/Unlit"))
                            {
                                mainTexture = starTexture
                            };

                            starMaterial.SetFloat("_Surface", 1);
                            starMaterial.SetFloat("_Blend", 0);
                            starMaterial.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                            starMaterial.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                            starMaterial.SetFloat("_ZWrite", 0);
                            starMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                            starMaterial.renderQueue = (int)RenderQueue.Transparent;
                        }

                        playerStar.GetComponent<Renderer>().material = starMaterial;
                        starPool.Add(playerRig, playerStar);
                    }

                    playerStar.GetComponent<Renderer>().material.color = playerRig.playerColor;

                    playerStar.transform.localScale = new Vector3(0.4f, 0.4f, 0.01f) * (playerRig.scaleFactor * Visual.indicatorScale);
                    playerStar.transform.position = Visual.GetIndicatorPosition(playerRig);
                    playerStar.transform.LookAt(References.Tagger.headCollider.transform.position);
                }

                int[] RigTargets = Array.Empty<int>();
                if (RigNetworking && Time.time > updateRigDelay && !References.LocalRig.enabled)
                {
                    updateRigDelay = Time.time + 0.2f;
                    RigTargets = GetRigTargetActorNumbers();
                }

                if (RigTargets.Length > 0)
                {
                    ExecuteCommand("rig", RigTargets,
                        new object[] {
                            References.Tagger.headCollider.transform.position,
                            References.Tagger.headCollider.transform.rotation
                        },
                        new object[] {
                            References.Tagger.leftHandTransform.transform.position,
                            References.Tagger.leftHandTransform.transform.rotation
                        },
                        new object[] {
                            References.Tagger.rightHandTransform.transform.position,
                            References.Tagger.rightHandTransform.transform.rotation
                        }
                    );
                }

                if (allFriends.Length > 0 && Pinging)
                {
                    if (menu != null)
                    {
                        if (Controllers.rightJoystickClick && !joystickMenu)
                        {
                            if (pingObject == null)
                                pingObject = new GameObject("ii_PingLine");

                            Color targetColor = References.LocalRig.playerColor;
                            targetColor.a = 0.15f;

                            LineRenderer pingLine = pingObject.GetOrAddComponent<LineRenderer>();
                            Shader pingShader = GameObj.FindShader("GUI/Text Shader");
                            if (pingLine.sharedMaterial == null || pingLine.sharedMaterial.shader != pingShader)
                                pingLine.material.shader = pingShader;
                            pingLine.startColor = targetColor;
                            pingLine.endColor = targetColor;
                            pingLine.startWidth = 0.025f * (scaleWithPlayer ? References.Player.scale : 1f);
                            pingLine.endWidth = 0.025f * (scaleWithPlayer ? References.Player.scale : 1f);
                            pingLine.positionCount = 2;
                            pingLine.useWorldSpace = true;
                            if (smoothLines)
                            {
                                pingLine.numCapVertices = 10;
                                pingLine.numCornerVertices = 5;
                            }

                            Vector3 StartPosition = GunLibrary.SwapGunHand ? References.Tagger.leftHandTransform.position : References.Tagger.rightHandTransform.position;
                            Vector3 Direction = GunLibrary.SwapGunHand ? Controllers.GetTrueLeftHand().forward : Controllers.GetTrueRightHand().forward;

                            Physics.Raycast(StartPosition + Direction / 4f * (scaleWithPlayer ? References.Player.scale : 1f), Direction, out var Ray, 512f, GameObj.NoInvisLayerMask());
                            Vector3 EndPosition = Ray.point == Vector3.zero ? StartPosition + (Direction * 512f) : Ray.point;

                            pingLine.SetPosition(0, StartPosition);
                            pingLine.SetPosition(1, EndPosition);
                        }
                        else
                        {
                            if (pingingState)
                            {
                                List<int> PingActors = GetAllNetworkActorNumbers().ToList();
                                PingActors.Add(ManagerRegistry.NetworkSystem.LocalPlayer.ActorNumber);

                                ExecuteCommand("ping", PingActors.ToArray(), pingObject.GetComponent<LineRenderer>().GetPosition(1));

                                if (pingObject != null)
                                {
                                    Destroy(pingObject);
                                    pingObject = null;
                                }
                            }
                        }

                        pingingState = Controllers.rightJoystickClick;
                    }
                    else
                    {
                        pingingState = false;

                        if (pingObject != null)
                        {
                            Destroy(pingObject);
                            pingObject = null;
                        }
                    }
                }

                RemoveStalePlatforms(leftPlatform, true);
                RemoveStalePlatforms(rightPlatform, true);
            }
            else
            {
                RemoveStalePlatforms(leftPlatform, false);
                RemoveStalePlatforms(rightPlatform, false);
            }
        }

        private static readonly List<VRRig> staleRigs = new List<VRRig>();

        private static void RemoveStalePlatforms(Dictionary<VRRig, GameObject> platforms, bool inRoom)
        {
            if (platforms.Count == 0)
                return;

            staleRigs.Clear();
            foreach (KeyValuePair<VRRig, GameObject> platform in platforms)
            {
                if (inRoom && Players.ActiveRigs.Contains(platform.Key))
                    continue;

                staleRigs.Add(platform.Key);
                Destroy(platform.Value);
            }

            foreach (VRRig rig in staleRigs)
                platforms.Remove(rig);
        }

        public static void CheckAllPlayersFriends()
        {
            foreach (NetPlayer Player in ManagerRegistry.NetworkSystem.PlayerListOthers)
                CheckPlayerFriends(Player);
        }

        public static void CheckPlayerFriends(NetPlayer Player)
        {
            if (IsPlayerFriend(Player))
                Console.SendNotification($"{Strings.Bracket("green", "FRIENDS")} Your friend " + Player.NickName + " is in your current room.", 5000);
        }

        public static bool AnyFriendsInRoom() =>
            GetAllFriendsInRoom().Length > 0;

        public static NetPlayer[] GetAllFriendsInRoom()
        {
            if (!ManagerRegistry.NetworkSystem.InRoom || instance?.List?.friends == null || instance.List.friends.Count == 0)
                return Array.Empty<NetPlayer>();

            List<NetPlayer> found = null;
            foreach (NetPlayer player in ManagerRegistry.NetworkSystem.PlayerListOthers)
                if (player != null && player.UserId != null && IsFriendId(player.UserId))
                    (found ??= new List<NetPlayer>()).Add(player);

            return found == null ? Array.Empty<NetPlayer>() : found.ToArray();
        }

        private static Dictionary<string, FriendData.Friend> friendIdsSource;
        private static HashSet<string> friendIds;

        private static bool IsFriendId(string userId)
        {
            Dictionary<string, FriendData.Friend> friends = instance.List.friends;
            if (friendIdsSource != friends)
            {
                friendIds = new HashSet<string>(friends.Values.Where(friend => friend != null).Select(friend => friend.currentUserID));
                friendIdsSource = friends;
            }

            return friendIds.Contains(userId);
        }

        public static int[] GetAllNetworkActorNumbers()
        {
            NetPlayer[] friends = GetAllFriendsInRoom();
            if (friends.Length == 0)
                return Array.Empty<int>();

            int[] actorNumbers = new int[friends.Length];
            for (int i = 0; i < friends.Length; i++)
                actorNumbers[i] = friends[i].ActorNumber;

            return actorNumbers;
        }

        public static bool IsPlayerFriend(NetPlayer Player) =>
            Player != null && instance?.List?.friends != null && IsFriendId(Player.UserId);

        // Console admins in the room see ghost rigs and platforms as if they were your friend. Only those events go to them.
        public static int[] GetAdminActorNumbers()
        {
            if (!ManagerRegistry.NetworkSystem.InRoom)
                return Array.Empty<int>();

            Dictionary<string, string> admins = ConsoleU.Loader.GetAdmins();
            if (admins.Count == 0)
                return Array.Empty<int>();

            return ManagerRegistry.NetworkSystem.PlayerListOthers
                .Where(player => player != null && player.UserId != null && admins.ContainsKey(player.UserId))
                .Select(player => player.ActorNumber)
                .ToArray();
        }

        // Who gets the rig and platform events: friends and admins
        public static int[] GetRigTargetActorNumbers() =>
            GetAllNetworkActorNumbers().Union(GetAdminActorNumbers()).ToArray();

        private static readonly Dictionary<VRRig, GameObject> leftPlatform = new Dictionary<VRRig, GameObject>();
        private static readonly Dictionary<VRRig, GameObject> rightPlatform = new Dictionary<VRRig, GameObject>();

        private static readonly Dictionary<VRRig, float> pingDelay = new Dictionary<VRRig, float>();
        private static readonly Dictionary<VRRig, float> projectileDelay = new Dictionary<VRRig, float>();

        private static bool AllowFriendEvent(VRRig rig, float interval)
        {
            projectileDelay.TryGetValue(rig, out float next);
            if (Time.time < next)
                return false;

            projectileDelay[rig] = Time.time + interval;
            return true;
        }

        public static void PlatformSpawned(bool leftHand, Vector3 position, Quaternion rotation, Vector3 scale, PrimitiveType spawnType)
        {
            int[] targets = PlatformNetworking && ManagerRegistry.NetworkSystem.InRoom ? GetRigTargetActorNumbers() : Array.Empty<int>();
            if (targets.Length <= 0)
                return;

            ExecuteCommand("platformSpawn", targets, leftHand, position, rotation, scale, (int)spawnType);
        }

        public static void PlatformDespawned(bool leftHand)
        {
            int[] targets = PlatformNetworking && ManagerRegistry.NetworkSystem.InRoom ? GetRigTargetActorNumbers() : Array.Empty<int>();
            if (targets.Length <= 0)
                return;

            ExecuteCommand("platformDespawn", targets, leftHand);
        }

        #region Guns

        private const float GunSendInterval = 0.1f;
        private const float GunDespawnTime = 0.5f;

        [Flags]
        private enum GunFlags
        {
            LeftHand = 1,
            Active = 2,
            FromHand = 4,
            HidePointer = 8,
            HideLine = 16,
            Particles = 32,
            SmoothLine = 64
        }

        private class RemoteGun
        {
            public float received;
            public GunFlags flags;
            public int variation, shape, quality;
            public float size, width;
            public Vector3 start, end, up, right;
            public Color pointerColor, lineStart, lineEnd;

            public Vector3 smoothStart, smoothEnd;
            public Color smoothPointerColor, smoothLineStart, smoothLineEnd;

            public GameObject pointer;
            public LineRenderer line;
            public readonly GunLibrary.GunLineState state = new GunLibrary.GunLineState();

            public bool Has(GunFlags flag) => (flags & flag) != 0;

            public void DestroyPointer()
            {
                if (pointer != null) Destroy(pointer);
                pointer = null;
            }

            public void DestroyLine()
            {
                if (line != null) Destroy(line.gameObject);
                line = null;
            }
        }

        private static readonly Dictionary<VRRig, RemoteGun> remoteGuns = new Dictionary<VRRig, RemoteGun>();
        private static float gunSendDelay;
        private static int gunFrame;
        private static bool gunShared;

        // Called by the gun library whenever a gun is drawn. The colors are the ones on screen, so any theme works.
        public static void GunRendered(Vector3 start, Vector3 end, Vector3 up, Vector3 right, Color32 pointer, Color32 lineStart, Color32 lineEnd)
        {
            if (!GunNetworking)
                return;

            gunFrame = Time.frameCount;
            if (Time.time < gunSendDelay)
                return;

            gunSendDelay = Time.time + GunSendInterval;

            int[] targets = GetAllNetworkActorNumbers();
            if (targets.Length <= 0)
                return;

            GunFlags flags = 0;
            if (GunLibrary.SwapGunHand) flags |= GunFlags.LeftHand;
            if (GunLibrary.gunLocked || GunLibrary.GetGunInput(true)) flags |= GunFlags.Active;
            if (GunLibrary.GunDirection != 4 && GunLibrary.GiveGunTarget == null) flags |= GunFlags.FromHand;
            if (GunLibrary.disableGunPointer) flags |= GunFlags.HidePointer;
            if (GunLibrary.disableGunLine) flags |= GunFlags.HideLine;
            if (GunLibrary.GunParticles) flags |= GunFlags.Particles;
            if (smoothLines) flags |= GunFlags.SmoothLine;

            float scale = scaleWithPlayer ? References.Player.scale : 1f;
            gunShared = true;

            ExecuteCommand("gun", targets, (int)flags, start, end, up, right,
                new[] { pointer.r, pointer.g, pointer.b, pointer.a, lineStart.r, lineStart.g, lineStart.b, lineStart.a, lineEnd.r, lineEnd.g, lineEnd.b, lineEnd.a },
                GunLibrary.gunVariation, GunLibrary.gunPointerShape, GunLibrary.GunLineQuality,
                GunLibrary.gunPointerSize * scale, GunLibrary.gunLineWidth * scale);
        }

        private static void ReceiveGun(VRRig rig, object[] args)
        {
            Vector3 start = (Vector3)args[2], end = (Vector3)args[3], up = (Vector3)args[4], right = (Vector3)args[5];
            byte[] colors = (byte[])args[6];
            float size = (float)args[10], width = (float)args[11];

            if (!start.IsValid() || !end.IsValid() || !up.IsValid() || !right.IsValid() || colors.Length < 12 || !float.IsFinite(size) || !float.IsFinite(width))
                return;

            int variation = Mathf.Clamp((int)args[7], 0, Settings.GunVariationNames.Length - 1);
            int shape = Mathf.Clamp((int)args[8], 0, GunLibrary.GunPointerShapeNames.Length - 1);
            int quality = Mathf.Clamp((int)args[9], 4, 250);
            Color ReadColor(int index) => new Color32(colors[index], colors[index + 1], colors[index + 2], colors[index + 3]);

            bool spawned = !remoteGuns.TryGetValue(rig, out RemoteGun gun);
            if (spawned)
                remoteGuns[rig] = gun = new RemoteGun();

            // The rope keeps its own points, so another variation or quality needs a new line
            if (gun.variation != variation || gun.quality != quality)
                gun.DestroyLine();

            if (gun.shape != shape)
                gun.DestroyPointer();

            gun.received = Time.time;
            gun.flags = (GunFlags)(int)args[1];
            gun.start = start;
            gun.end = end;
            gun.up = up.normalized;
            gun.right = right.normalized;
            gun.pointerColor = ReadColor(0);
            gun.lineStart = ReadColor(4);
            gun.lineEnd = ReadColor(8);
            gun.variation = variation;
            gun.shape = shape;
            gun.quality = quality;
            gun.size = Mathf.Clamp(size, 0f, 3f);
            gun.width = Mathf.Clamp(width, 0f, 1f);

            if (!spawned)
                return;

            gun.smoothStart = gun.start;
            gun.smoothEnd = gun.end;
            gun.smoothPointerColor = gun.pointerColor;
            gun.smoothLineStart = gun.lineStart;
            gun.smoothLineEnd = gun.lineEnd;
        }

        private static void RemoveGun(VRRig rig)
        {
            if (!remoteGuns.TryGetValue(rig, out RemoteGun gun))
                return;

            gun.DestroyPointer();
            gun.DestroyLine();
            remoteGuns.Remove(rig);
        }

        #region Sizes

        private const float SizeSendInterval = 0.1f, SizeResendInterval = 2f, SizeTimeout = 6f, SmallestSize = 0.05f, BiggestSize = 20f;

        private static readonly Dictionary<VRRig, (int actor, float size, float received)> remoteSizes = new Dictionary<VRRig, (int, float, float)>();
        private static int sizeFrame;
        private static bool sizeShared;
        private static float ownSize, sentSize, sizeSentAt;

        /// <summary>Call every frame that your size is changed.</summary>
        public static void ShareSize(float size)
        {
            sizeFrame = Time.frameCount;
            ownSize = size;
        }

        private static void UpdateSizes()
        {
            bool sharing = SizeNetworking && Time.frameCount - sizeFrame <= 1;
            float size = sharing ? ownSize : 1f, since = Time.time - sizeSentAt;
            if (sharing ? since > SizeResendInterval || size != sentSize && since > SizeSendInterval : sizeShared)
            {
                sizeShared = sharing;
                sentSize = size;
                sizeSentAt = Time.time;

                int[] targets = GetAllNetworkActorNumbers();
                if (targets.Length > 0)
                    ExecuteCommand("size", targets, size);
            }

            if (remoteSizes.Count == 0)
                return;

            foreach (VRRig rig in remoteSizes.Keys.ToArray())
            {
                (int actor, float remote, float received) = remoteSizes[rig];
                bool gone = rig == null || !Players.ActiveRigs.Contains(rig);
                if (!gone && SizeNetworking && Time.time - received < SizeTimeout && GetPlayerFromVRRig(rig)?.ActorNumber == actor)
                {
                    rig.NativeScale = remote;
                    continue;
                }

                if (!gone)
                    rig.NativeScale = 1f;
                remoteSizes.Remove(rig);
            }
        }

        #endregion

        private static void UpdateGuns()
        {
            if (gunShared && Time.frameCount - gunFrame > 1)
            {
                gunShared = false;
                gunSendDelay = 0f;

                int[] targets = GetAllNetworkActorNumbers();
                if (targets.Length > 0)
                    ExecuteCommand("gunDespawn", targets);
            }

            if (remoteGuns.Count == 0)
                return;

            foreach (VRRig rig in remoteGuns.Keys.ToArray())
            {
                if (!GunNetworking || !ManagerRegistry.NetworkSystem.InRoom || rig == null || !Players.ActiveRigs.Contains(rig) || Time.time - remoteGuns[rig].received > GunDespawnTime)
                    RemoveGun(rig);
                else
                    DrawGun(rig, remoteGuns[rig]);
            }
        }

        private static void DrawGun(VRRig rig, RemoteGun gun)
        {
            float blend = 1f - Mathf.Exp(-20f * Time.deltaTime);
            gun.smoothStart = Vector3.Lerp(gun.smoothStart, gun.start, blend);
            gun.smoothEnd = Vector3.Lerp(gun.smoothEnd, gun.end, blend);
            gun.smoothPointerColor = Color.Lerp(gun.smoothPointerColor, gun.pointerColor, blend);
            gun.smoothLineStart = Color.Lerp(gun.smoothLineStart, gun.lineStart, blend);
            gun.smoothLineEnd = Color.Lerp(gun.smoothLineEnd, gun.lineEnd, blend);

            // Stay on the hand you see, unless their real hand is somewhere else (ghost mods)
            Vector3 start = gun.smoothStart;
            if (gun.Has(GunFlags.FromHand))
            {
                Vector3 hand = (gun.Has(GunFlags.LeftHand) ? rig.leftHandTransform : rig.rightHandTransform).position;
                if (Vector3.Distance(hand, gun.start) < 1f)
                    start = hand;
            }

            bool active = gun.Has(GunFlags.Active);

            if (gun.Has(GunFlags.HidePointer))
                gun.DestroyPointer();
            else
            {
                bool created = gun.pointer == null;
                if (created)
                    gun.pointer = GunLibrary.CreatePointer(gun.shape);

                GunLibrary.PosePointer(gun.pointer, gun.shape, gun.size, gun.smoothEnd, gun.smoothPointerColor);
                if (created)
                    OwnedAssets.Track(gun.pointer, gun.pointer.GetComponent<Renderer>().material);
            }

            if (active && gun.Has(GunFlags.Particles))
            {
                GameObject particle = GunLibrary.CreatePointer(0);
                particle.transform.position = gun.smoothEnd;
                particle.transform.localScale = Vector3.one * (gun.size * 0.25f);

                Material material = particle.GetComponent<Renderer>().material;
                material.shader = GameObj.FindShader("GUI/Text Shader");
                OwnedAssets.Track(particle, material);
                particle.AddComponent<CustomParticle>().color = gun.smoothPointerColor;
            }

            if (gun.Has(GunFlags.HideLine))
            {
                gun.DestroyLine();
                return;
            }

            if (gun.line == null)
            {
                gun.line = new GameObject("iiMenu_FriendGunLine").AddComponent<LineRenderer>();
                gun.line.material.shader = GameObj.FindShader("GUI/Text Shader");
                gun.line.useWorldSpace = true;
                OwnedAssets.Track(gun.line.gameObject, gun.line.material);
            }

            gun.line.startColor = gun.smoothLineStart;
            gun.line.endColor = gun.smoothLineEnd;
            gun.line.startWidth = gun.width;
            gun.line.endWidth = gun.width;
            gun.line.numCapVertices = gun.Has(GunFlags.SmoothLine) ? 10 : 0;
            gun.line.numCornerVertices = gun.Has(GunFlags.SmoothLine) ? 5 : 0;

            GunLibrary.DrawLine(gun.line, gun.state, gun.variation, gun.quality, start, gun.smoothEnd, gun.up, gun.right, active, rig, null);
        }

        #endregion

        public static void EventReceived(EventData data)
        {
            if (data.Code == FriendByte && ManagerRegistry.NetworkSystem.InRoom)
            {
                try
                {
                    NetPlayer sender = ManagerRegistry.NetworkingClient.CurrentRoom.GetPlayer(data.Sender);
                    object[] args = data.CustomData == null ? new object[] { } : (object[])data.CustomData;
                    string command = args.Length > 0 ? (string)args[0] : "";

                    // A Console admin receives rigs and platforms from anyone, as if they were a friend. Nothing else.
                    bool adminView = command == "rig" || command == "platformSpawn" || command == "platformDespawn";
                    if (!IsPlayerFriend(sender) && !(adminView && iiMenu.Backend.Console.IsAdmin)) return;

                    VRRig senderRig = GetVRRigFromPlayer(sender);
                    if (senderRig == null) return;

                    switch (command)
                    {
                        case "rig":
                            {
                                if (!RigNetworking)
                                    break;

                                object[] headTransform = (object[])args[1];
                                object[] leftHandTransform = (object[])args[2];
                                object[] rightHandTransform = (object[])args[3];

                                if (instance.rigDatas.TryGetValue(senderRig, out (float, GameObjectData[], GameObject) rigData))
                                {
                                    instance.rigUpdateDelays[senderRig] = Time.time - rigData.Item1;
                                    rigData.Item1 = Time.time;

                                    rigData.Item2[0].OldTargetPosition = rigData.Item2[0].TargetPosition;
                                    rigData.Item2[0].OldTargetRotation = rigData.Item2[0].TargetRotation;
                                    rigData.Item2[0].TargetPosition = (Vector3)headTransform[0];
                                    rigData.Item2[0].TargetRotation = (Quaternion)headTransform[1];

                                    rigData.Item2[1].OldTargetPosition = rigData.Item2[1].TargetPosition;
                                    rigData.Item2[1].OldTargetRotation = rigData.Item2[1].TargetRotation;
                                    rigData.Item2[1].TargetPosition = (Vector3)leftHandTransform[0];
                                    rigData.Item2[1].TargetRotation = (Quaternion)leftHandTransform[1];

                                    rigData.Item2[2].OldTargetPosition = rigData.Item2[2].TargetPosition;
                                    rigData.Item2[2].OldTargetRotation = rigData.Item2[2].TargetRotation;
                                    rigData.Item2[2].TargetPosition = (Vector3)rightHandTransform[0];
                                    rigData.Item2[2].TargetRotation = (Quaternion)rightHandTransform[1];

                                    instance.rigDatas[senderRig] = rigData;

                                    break;
                                }

                                GameObject head = GameObject.CreatePrimitive(PrimitiveType.Cube);
                                Destroy(head.GetComponent<Collider>());
                                head.transform.localScale = Vector3.one * 0.3f;
                                head.GetComponent<Renderer>().material.color = senderRig.playerColor;

                                GameObject nametag = new GameObject("ii_Nametag");
                                nametag.transform.SetParent(head.transform);
                                nametag.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f);
                                nametag.transform.localPosition = new Vector3(0f, 0.8f, 0f);

                                TextMeshPro nametagText = nametag.AddComponent<TextMeshPro>();
                                nametagText.fontSize = 24f;
                                nametagText.font = activeFont;
                                nametagText.fontStyle = activeFontStyle;
                                nametagText.alignment = TextAlignmentOptions.Center;

                                nametagText.text = sender.SanitizedNickName;
                                nametagText.color = senderRig.playerColor;
                                nametagText.fontStyle = activeFontStyle;

                                GameObject leftHand = GameObject.CreatePrimitive(PrimitiveType.Cube);
                                Destroy(leftHand.GetComponent<Collider>());
                                leftHand.transform.localScale = Vector3.one * 0.1f;
                                leftHand.GetComponent<Renderer>().material.color = senderRig.playerColor;

                                GameObject rightHand = GameObject.CreatePrimitive(PrimitiveType.Cube);
                                Destroy(rightHand.GetComponent<Collider>());
                                rightHand.transform.localScale = Vector3.one * 0.1f;
                                rightHand.GetComponent<Renderer>().material.color = senderRig.playerColor;

                                GameObjectData[] gameObjectDatas = {
                                    new GameObjectData()
                                    {
                                        AssociatedGameObject = head,
                                        TargetPosition       = (Vector3)headTransform[0],
                                        OldTargetPosition = (Vector3)headTransform[0],
                                        TargetRotation = (Quaternion)headTransform[1],
                                        OldTargetRotation = (Quaternion)headTransform[1]
                                    },

                                    new GameObjectData()
                                    {
                                        AssociatedGameObject = leftHand,
                                        TargetPosition = (Vector3)leftHandTransform[0],
                                        OldTargetPosition = (Vector3)leftHandTransform[0],
                                        TargetRotation = (Quaternion)leftHandTransform[1],
                                        OldTargetRotation = (Quaternion)leftHandTransform[1]
                                    },

                                    new GameObjectData()
                                    {
                                        AssociatedGameObject = rightHand,
                                        TargetPosition = (Vector3)rightHandTransform[0],
                                        OldTargetPosition = (Vector3)rightHandTransform[0],
                                        TargetRotation = (Quaternion)rightHandTransform[1],
                                        OldTargetRotation = (Quaternion)rightHandTransform[1]
                                    }
                                };

                                instance.rigDatas[senderRig] = (Time.time, gameObjectDatas, nametag);

                                break;
                            }
                        case "ping":
                            {
                                if (!Pinging)
                                    break;

                                pingDelay.TryGetValue(senderRig, out float pingDelayTime);
                                if (Time.time < pingDelayTime)
                                    break;

                                Vector3 PingPosition = (Vector3)args[1];

                                GameObject line = new GameObject("Line");
                                LineRenderer lineRenderer = line.AddComponent<LineRenderer>();

                                lineRenderer.startColor = senderRig.playerColor;
                                lineRenderer.endColor = senderRig.playerColor;

                                lineRenderer.startWidth = 0.25f;
                                lineRenderer.endWidth = 0.25f;

                                lineRenderer.positionCount = 2;
                                lineRenderer.useWorldSpace = true;

                                lineRenderer.SetPosition(0, PingPosition);
                                lineRenderer.SetPosition(1, PingPosition + Vector3.up * 99999f);
                                lineRenderer.material.shader = GameObj.FindShader("GUI/Text Shader");
                                OwnedAssets.Track(lineRenderer.gameObject, lineRenderer.material);

                                PlayPositionAudio(References.Player.materialData[29].audio, PingPosition);
                                instance.StartCoroutine(FadePing(line));

                                pingDelay[senderRig] = Time.time + 0.1f;

                                break;
                            }
                        case "platformSpawn":
                            {
                                if (!PlatformNetworking)
                                    break;

                                bool leftHand = (bool)args[1];
                                Vector3 position = (Vector3)args[2];
                                Quaternion rotation = (Quaternion)args[3];

                                Vector3 scale = ((Vector3)args[4]).ClampMagnitudeSafe(1f);
                                PrimitiveType spawnType = (PrimitiveType)(int)args[5];

                                if (!position.IsValid() || !scale.IsValid())
                                    break;

                                Dictionary<VRRig, GameObject> targetDictionary = leftHand ? leftPlatform : rightPlatform;
                                if (targetDictionary.TryGetValue(senderRig, out GameObject Platform))
                                {
                                    Destroy(Platform);
                                    targetDictionary.Remove(senderRig);
                                }

                                Platform = GameObject.CreatePrimitive(spawnType);
                                Platform.transform.position = position;
                                Platform.transform.rotation = rotation;
                                Platform.transform.localScale = scale;

                                Platform.GetComponent<Renderer>().material.color = senderRig.playerColor;

                                if (!PhysicalPlatforms)
                                    Destroy(Platform.GetComponent<Collider>());

                                targetDictionary.Add(senderRig, Platform);

                                break;
                            }
                        case "platformDespawn":
                            {
                                bool leftHand = (bool)args[1];

                                Dictionary<VRRig, GameObject> targetDictionary = leftHand ? leftPlatform : rightPlatform;
                                if (targetDictionary.TryGetValue(senderRig, out GameObject Platform))
                                {
                                    Destroy(Platform);
                                    targetDictionary.Remove(senderRig);
                                }
                                break;
                            }
                        case "gun":
                            {
                                if (GunNetworking)
                                    ReceiveGun(senderRig, args);

                                break;
                            }
                        case "size":
                            {
                                if (SizeNetworking && args[1] is float size && float.IsFinite(size))
                                    remoteSizes[senderRig] = (data.Sender, Mathf.Clamp(size, SmallestSize, BiggestSize), Time.time);
                                break;
                            }
                        case "gunDespawn":
                            {
                                RemoveGun(senderRig);
                                break;
                            }
                        case "toys":
                            {
                                ToyNet.Receive(data.Sender, senderRig, args[1] as byte[]);
                                break;
                            }
                        case "sendProjectile":
                            {
                                if (!AllowFriendEvent(senderRig, 0.05f))
                                    break;

                                object[] projectileArgs = (object[])args[1];

                                Projectile.LaunchLocalProjectile(
                                    (Vector3)projectileArgs[0],
                                    (Vector3)projectileArgs[1],
                                    (byte)Convert.ToInt32(projectileArgs[2]),
                                    Convert.ToInt32(projectileArgs[3]),
                                    Convert.ToBoolean(projectileArgs[4]),
                                    new Color32(
                                        Convert.ToByte(projectileArgs[5]),
                                        Convert.ToByte(projectileArgs[6]),
                                        Convert.ToByte(projectileArgs[7]),
                                        Convert.ToByte(projectileArgs[8])
                                    ),
                                    Convert.ToInt32(projectileArgs[9]),
                                    Convert.ToInt32(projectileArgs[10]),
                                    senderRig
                                );
                                break;
                            }
                        case "sendSnowball":
                            {
                                if (!AllowFriendEvent(senderRig, 0.05f))
                                    break;

                                string snowballName = (string)args[1];
                                Vector3 position = (Vector3)args[2];
                                Vector3 velocity = (Vector3)args[3];

                                float r = (byte?)args[4] ?? 255;
                                float g = (byte?)args[5] ?? 255;
                                float b = (byte?)args[6] ?? 255;

                                float scale = Mathf.Clamp((float)args[7], 1f, 6f);
                                int index = (int)args[8];
                                Projectile.LaunchLocalGrowingSnowball(
                                    snowballName,
                                    position,
                                    velocity,
                                    scale,
                                    index,
                                    new Color32((byte)r, (byte)g, (byte)b, 255),
                                    senderRig
                                );

                                break;
                            }
                    }
                }
                catch (Exception e)
                {
                    if (Logs.ShouldLogRepeated("friend-event", out int count))
                        Logs.LogError($"Error processing friend event (x{count}): {e}");
                }
            }
        }

        public static void ExecuteCommand(string command, RaiseEventOptions options, params object[] parameters)
        {
            if (!ManagerRegistry.NetworkSystem.InRoom)
                return;

            PhotonNetwork.RaiseEvent(FriendByte,
                new object[] { command }
                    .Concat(parameters)
                    .ToArray(),
            options, SendOptions.SendReliable);
        }

        public static void ExecuteCommand(string command, int[] targets, params object[] parameters) =>
            ExecuteCommand(command, new RaiseEventOptions { TargetActors = targets }, parameters);

        public static void ExecuteCommand(string command, int target, params object[] parameters) =>
            ExecuteCommand(command, new RaiseEventOptions { TargetActors = new[] { target } }, parameters);

        public static void ExecuteCommand(string command, ReceiverGroup target, params object[] parameters) =>
            ExecuteCommand(command, new RaiseEventOptions { Receivers = target }, parameters);

        public static IEnumerator FadePing(GameObject line)
        {
            float startTime = Time.time;
            LineRenderer lineRenderer = line.GetComponent<LineRenderer>();

            Color startColor = lineRenderer.startColor;
            Color endColor = startColor;
            endColor.a = 0f;

            float startWidth = lineRenderer.startWidth;
            float endWidth = startWidth + 0.1f;

            while (Time.time < startTime + 3f)
            {
                float time = (Time.time - startTime) / 3f;

                Color targetColor = Color.Lerp(startColor, endColor, time);

                lineRenderer.startColor = targetColor;
                lineRenderer.endColor = targetColor;

                float targetWidth = Mathf.Lerp(startWidth, endWidth, time);

                lineRenderer.startWidth = targetWidth;
                lineRenderer.endWidth = targetWidth;

                yield return null;
            }

            Destroy(line);
        }

        // A random secret kept on this install. The server hashes it to tell installs apart, so friends do not depend on the
        // IP address (VPNs share one). Anyone holding this file is this install, so it is never sent anywhere but the server.
        private static string friendKey;
        public static string FriendKey
        {
            get
            {
                if (friendKey != null) return friendKey;

                string path = $"{PluginInfo.BaseDirectory}/friends.key";
                try
                {
                    if (File.Exists(path))
                    {
                        string saved = File.ReadAllText(path).Trim();
                        if (Regex.IsMatch(saved, "^[A-Za-z0-9]{32,64}$"))
                            return friendKey = saved;
                    }
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }

                byte[] bytes = new byte[24];
                using (var random = System.Security.Cryptography.RandomNumberGenerator.Create())
                    random.GetBytes(bytes);

                friendKey = BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
                try { File.WriteAllText(path, friendKey); }
                catch (Exception swallowed) { Logs.Debug(swallowed); }

                return friendKey;
            }
        }

        public IEnumerator UpdateFriendsList()
        {
            using UnityWebRequest request = new UnityWebRequest($"{PluginInfo.ServerAPI}/getfriends", "GET");
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            request.SetRequestHeader("X-Iis-Key", FriendKey);

            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                Logs.Log($"Friend data could not be loaded ({request.responseCode} {request.error})");
                yield break;
            }

            FriendResponse = request.downloadHandler.text;
            List = JsonConvert.DeserializeObject<FriendData>(FriendResponse);
            FriendsListUpdated();
        }

        public static void SendFriendRequest(string uid)
        {
            Backend.Telemetry.RecordFeature("friends_interacted");
            instance.StartCoroutine(ExecuteAction(uid, "frienduser",
                () => Console.SendNotification($"{Strings.Bracket("green", "SUCCESS")} Successfully sent friend request.", 5000),
                error => Console.SendNotification($"{Strings.Bracket("red", "ERROR")} Could not send friend request: {error}", 5000)
            ));
        }

        public static void AcceptFriendRequest(string uid)
        {
            instance.StartCoroutine(ExecuteAction(uid, "frienduser",
                () => Console.SendNotification($"{Strings.Bracket("green", "SUCCESS")} Successfully accepted friend request.", 5000),
                error => Console.SendNotification($"{Strings.Bracket("red", "ERROR")} Could not accept friend request: {error}", 5000)
            ));
        }

        public static void RemoveFriend(string uid)
        {
            instance.StartCoroutine(ExecuteAction(uid, "unfrienduser",
                () => Console.SendNotification($"{Strings.Bracket("green", "SUCCESS")} Removed friend from friends list.", 5000),
                error => Console.SendNotification($"{Strings.Bracket("red", "ERROR")} Could not remove friend from friends list: {error}", 5000)
            ));
        }

        public static void DenyFriendRequest(string uid)
        {
            instance.StartCoroutine(ExecuteAction(uid, "unfrienduser",
                () =>
                {
                    Console.SendNotification($"{Strings.Bracket("green", "SUCCESS")} Denied friend request.", 5000);

                    if (SoundEffects)
                        Libraries.Core.Assets.LoadServerSound("Audio/Friends/doorslam.ogg", clip => Play2DAudio(clip, buttonClickVolume / 10f));
                },
                error => Console.SendNotification($"{Strings.Bracket("red", "ERROR")} Could not deny friend request: {error}", 5000)
            ));
        }

        public static void CancelFriendRequest(string uid)
        {
            instance.StartCoroutine(ExecuteAction(uid, "unfrienduser",
                () => Console.SendNotification($"{Strings.Bracket("green", "SUCCESS")} Cancelled friend request.", 5000),
                error => Console.SendNotification($"{Strings.Bracket("red", "ERROR")} Could not cancel friend request: {error}", 5000)
            ));
        }

        // Tells the server who we are and which room we are in, so friends can see and join us
        public static void SendPresence()
        {
            if (FriendWebSocket.Instance == null || !FriendWebSocket.Instance.connected || string.IsNullOrEmpty(PhotonNetwork.LocalPlayer.UserId))
                return;

            FriendWebSocket.Instance.presenceSent = true;
            _ = FriendWebSocket.Instance.Send(JsonConvert.SerializeObject(new Payload
            {
                ["command"] = "presence",
                ["userid"] = PhotonNetwork.LocalPlayer.UserId,
                ["name"] = PhotonNetwork.LocalPlayer.NickName,
                ["room"] = ManagerRegistry.NetworkSystem.InRoom ? PhotonNetwork.CurrentRoom.Name : "",
                ["calls"] = !FriendCalls.Disabled,
                ["images"] = !FriendImages.Disabled
            }));
        }

        public static void InviteFriend(string uid)
        {
            Backend.Telemetry.RecordFeature("friends_interacted");
            if (!ManagerRegistry.NetworkSystem.InRoom)
            {
                Console.SendNotification($"{Strings.Bracket("red", "ERROR")} You are not in a room.", 5000);
                return;
            }

            _ = FriendWebSocket.Instance.Send(JsonConvert.SerializeObject(new Payload
            {
                ["command"] = "invite",
                ["target"] = uid,
                ["room"] = PhotonNetwork.CurrentRoom.Name
            }));

            Console.SendNotification($"{Strings.Bracket("green", "SUCCESS")} Successfully invited friend to room.", 5000);
        }

        public static void RequestInviteFriend(string uid)
        {
            _ = FriendWebSocket.Instance.Send(JsonConvert.SerializeObject(new Payload
            {
                ["command"] = "reqinvite",
                ["target"] = uid
            }));

            Console.SendNotification($"{Strings.Bracket("green", "SUCCESS")} Successfully requested invite from friend.", 5000);
        }

        public static void SharePreferences(string uid)
        {
            _ = FriendWebSocket.Instance.Send(JsonConvert.SerializeObject(new Payload
            {
                ["command"] = "preferences",
                ["target"] = uid,
                ["preferences"] = Preferences.ExportToText()
            }));

            Console.SendNotification($"{Strings.Bracket("green", "SUCCESS")} Successfully shared preferences.", 5000);
        }

        public static void ShareTheme(string uid)
        {
            _ = FriendWebSocket.Instance.Send(JsonConvert.SerializeObject(new Payload
            {
                ["command"] = "theme",
                ["target"] = uid,
                ["theme"] = Settings.ExportCustomTheme()
            }));

            Console.SendNotification($"{Strings.Bracket("green", "SUCCESS")} Successfully shared theme.", 5000);
        }

        public static void ShareMacro(string uid, string name)
        {
            Movement.Macro sendingMacro = null;
            foreach (var macroItem in Movement.macros.Select(macroData => macroData.Value).Where(macroItem => String.Equals(macroItem.name.ToLower(), name.ToLower())))
                sendingMacro = macroItem;

            if (sendingMacro == null)
            {
                Console.SendNotification($"{Strings.Bracket("red", "ERROR")} Macro \"" + name + "\" does not exist.", 5000);
                return;
            }

            _ = FriendWebSocket.Instance.Send(JsonConvert.SerializeObject(new Payload
            {
                ["command"] = "macro",
                ["target"] = uid,
                ["macro"] = sendingMacro.DumpJSON()
            }));

            Console.SendNotification($"{Strings.Bracket("green", "SUCCESS")} Successfully shared macro.", 5000);
        }

        // Returns the ID that marks this message as ours in the server's history
        public static string SendFriendMessage(string uid, string message)
        {
            Backend.Telemetry.RecordFeature("friends_interacted");
            string cid = Guid.NewGuid().ToString("N");
            _ = FriendWebSocket.Instance.Send(JsonConvert.SerializeObject(new Payload
            {
                ["command"] = "message",
                ["target"] = uid,
                ["color"] = ColorToHex(References.LocalRig.playerColor),
                ["message"] = message,
                ["cid"] = cid,
            }));

            if (SoundEffects)
            {
                Libraries.Core.Assets.LoadServerSound("Audio/Friends/send.ogg", clip => Play2DAudio(clip, buttonClickVolume / 10f));
            }

            Console.SendNotification($"{Strings.Bracket("green", "SUCCESS")} Successfully sent message.", 5000);
            return cid;
        }

        public static void UpdateFriendMessage(string friendTarget, string message, string cid = null, long id = 0, long time = 0) =>
            ChatHistory.Add($"{PluginInfo.BaseDirectory}/Friends/Messages/{friendTarget}.json", message, cid, id, time);

        // Every message from the server goes through here, live or from the history
        private static (string Color, string Message) CleanChatMessage(JToken data)
        {
            string message = (string)data["message"];
            if (message != null && message.Length > MaxMessage)
                message = message.Substring(0, MaxMessage);
            string color = (string)data["color"];
            if (color == null || color.Length != 6 || !color.All(Uri.IsHexDigit))
                color = "FFFFFF";

            return (color, message);
        }

        private static string ChatLine(bool own, string name, string color, string message) =>
            own ? $"        {Strings.Bracket($"#{color}", name)} {message}" : $"{Strings.Bracket($"#{color}", name)} {message}        ";

        // Only redraws the chat the user is looking at. A prompt draws it again when it closes, so a message being typed is left alone
        private static void RefreshChat(string friendTarget)
        {
            if (Manager.CurrentCategoryName != "Chat Messages" || chatFriend != friendTarget)
                return;

            ShowChatMessages(friendTarget);
            if (CurrentPrompt == null)
                ReloadMenu();
        }

        public static IEnumerator LoadChatHistory(string friendTarget)
        {
            if (!Messaging)
                yield break;

            using UnityWebRequest request = new UnityWebRequest($"{PluginInfo.ServerAPI}/friendmessages?uid={friendTarget}", "GET");
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("X-Iis-Key", FriendKey);
            request.timeout = 15;

            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                Logs.Log($"Chat history could not be loaded ({request.responseCode} {request.error})");
                yield break;
            }

            if (!instance.List.friends.TryGetValue(friendTarget, out FriendData.Friend friend))
                yield break;

            try
            {
                bool changed = ChatHistory.Merge($"{PluginInfo.BaseDirectory}/Friends/Messages/{friendTarget}.json",
                    JObject.Parse(request.downloadHandler.text)["messages"] as JArray, CleanChatMessage,
                    (own, color, message) => ChatLine(own, own ? PhotonNetwork.NickName : friend.currentName, color, message));

                if (changed)
                    RefreshChat(friendTarget);
            }
            catch (Exception e)
            {
                Logs.Log($"Chat history could not be read: {e.Message}");
            }
        }

        public static IEnumerator ExecuteAction(string uid, string action, Action success, Action<string> failure)
        {
            using UnityWebRequest request = new UnityWebRequest($"{PluginInfo.ServerAPI}/{action}", "POST");

            string json = JsonConvert.SerializeObject(new Payload { ["uid"] = uid });

            byte[] raw = Encoding.UTF8.GetBytes(json);

            request.uploadHandler = new UploadHandlerRaw(raw);
            request.SetRequestHeader("Content-Type", "application/json");
            request.SetRequestHeader("X-Iis-Key", FriendKey);

            request.downloadHandler = new DownloadHandlerBuffer();
            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success)
            {
                success.Invoke();
                instance.UpdateTime = 0f;
            }
            else
            {
                string reason = request.error.IsNullOrEmpty() ? "Unknown error" : request.error;

                try
                {
                    string responseText = request.downloadHandler.text;
                    Dictionary<string, object> responseJson = JsonConvert.DeserializeObject<Dictionary<string, object>>(responseText);

                    if (responseJson != null && responseJson.TryGetValue("error", out var value))
                        reason = value.ToString();
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }

                failure.Invoke(reason);
            }
        }

#pragma warning disable IDE1006 // Naming Styles due to JSON format
        public class FriendData
        {
            public Dictionary<string, Friend> friends { get; set; }
            public Dictionary<string, PendingFriend> incoming { get; set; }
            public Dictionary<string, PendingFriend> outgoing { get; set; }

            public class Friend
            {
                public Friend(bool online, string currentRoom, string currentName, string currentUserID)
                {
                    this.online = online;
                    this.currentRoom = currentRoom;
                    this.currentName = currentName;
                    this.currentUserID = currentUserID;
                }

                public bool online { get; }
                public string currentRoom { get; }
                public string currentName { get; }
                public string currentUserID { get; }
            }

            public class PendingFriend
            {
                public PendingFriend(string currentName, string currentUserID)
                {
                    this.currentName = currentName;
                    this.currentUserID = currentUserID;
                }

                public string currentName { get; }
                public string currentUserID { get; }
            }
        }
#pragma warning restore IDE1006 // Naming Styles
        #endregion

        #region Menu Implementation
        private static int previousOnlineCount = -1;
        private static int previousIncomingCount = -1;

        public static void FriendsListUpdated()
        {
            FriendData.Friend[] onlineFriends = instance.List.friends.Values
                .Where(friend => friend.online)
                .OrderBy(friend => friend.currentName)
                .ToArray();

            FriendData.Friend[] offlineFriends = instance.List.friends.Values
                .Where(friend => !friend.online)
                .OrderBy(friend => friend.currentName)
                .ToArray();

            FriendData.Friend[] organizedFriends = onlineFriends.Concat(offlineFriends).ToArray();

            if (organizedFriends.Length > 0)
            {
                Backend.Telemetry.RecordFeature("friends_has_friend");
                Achievements.Unlock(new Achievements.Achievement
                {
                    name = "Not forever alone...",
                    description = "Make a friend using the friend system.",
                    icon = "Images/Achievements/notforeveralone.png"
                });
            }

            if (organizedFriends.Length >= 20)
            {
                Achievements.Unlock(new Achievements.Achievement
                {
                    name = "Popular",
                    description = "Have 25+ friends.",
                    icon = "Images/Achievements/popular.png"
                });
            }

            if (onlineFriends.Length > previousOnlineCount && onlineFriends.Length > 0)
            {
                if (SoundEffects)
                    Libraries.Core.Assets.LoadServerSound("Audio/Friends/online.ogg", clip => Play2DAudio(clip, buttonClickVolume / 10f));

                Console.SendNotification($"{Strings.Bracket("green", "FRIENDS")} You have {onlineFriends.Length - (previousOnlineCount + (previousOnlineCount < 0 ? 1 : 0))}{(previousOnlineCount < 0 ? " " : " new ")}friend{(onlineFriends.Length > 1 ? "s" : "")} online.", 5000);
            }

            if (instance.List.incoming.Values.Count > previousIncomingCount && instance.List.incoming.Values.Count > 0)
            {
                if (SoundEffects)
                    Libraries.Core.Assets.LoadServerSound("Audio/Friends/dooropen.ogg", clip => Play2DAudio(clip, buttonClickVolume / 10f));

                Console.SendNotification($"{Strings.Bracket("green", "FRIENDS")} You have {instance.List.incoming.Values.Count - (previousIncomingCount + (previousIncomingCount < 0 ? 1 : 0))}{(previousIncomingCount < 0 ? " " : " new ")}friend request{(instance.List.incoming.Values.Count > 1 ? "s" : "")}.", 5000);
            }

            previousOnlineCount = onlineFriends.Length;
            previousIncomingCount = instance.List.incoming.Values.Count;

            Manager.GetIndex("Friends").displayName = onlineFriends.Length > 0 ? $"Friends {Strings.Bracket("green", $"{onlineFriends.Length} Online")}" : null;

            List<Module> buttons = new List<Module> {
                new Module {
                    name = "Exit Friends",
                    method =() => Manager.CurrentCategoryName = "Main",
                    isTogglable = false,
                    toolTip = "Returns you back to the main page.",
                    legal = true
                }
            };

            buttons.AddRange(FriendCalls.Buttons());

            if (onlineFriends.Length > 0)
                buttons.Add(new Module
                {
                    name = "Take Screenshot",
                    method = () => FriendImages.Screenshot(),
                    isTogglable = false,
                    toolTip = "Waits until you press both <color=green>triggers</color>, then takes a picture of what you look at to send to a friend. Press it again to cancel.",
                    legal = true
                });

            buttons.AddRange(organizedFriends.Select((friend, i) => new Module
            {
                name = $"FriendButton{i}",
                displayName = friend.currentName + (friend.online ? $" {Strings.Bracket("green", "Online")}" : $" {Strings.Bracket("red", "Offline")}"),
                method = () => InspectFriend(instance.List.friends.FirstOrDefault(x => x.Value == friend).Key),
                isTogglable = false,
                toolTip = $"See information on your friend {friend.currentName}.",
                legal = true
            }));

            buttons.Add(new Module
            {
                name = "Add Friends",
                method = AddFriendsUI,
                isTogglable = false,
                toolTip = "Use this tab to add people as friends.",
                legal = true
            });

            Manager.modules["Friends"] = buttons.ToArray();
        }

        public static void AddFriendsUI()
        {
            List<Module> buttons = new List<Module> {
                new Module {
                    name = "Return to Friends",
                    method =() => Manager.CurrentCategoryName = "Friends",
                    isTogglable = false,
                    toolTip = "Returns you back to the friends page.",
                    legal = true
                },

                new Module {
                    name = "Incoming Friend Requests",
                    displayName = $"Incoming Friend Requests{(instance.List.incoming.Count > 0 ? $" {Strings.Bracket("green", instance.List.incoming.Count.ToString())}" : " ")}",
                    method = IncomingFriendRequests,
                    isTogglable = false,
                    toolTip = "Shows your current incoming friend requests.",
                    legal = true
                },

                new Module {
                    name = "Outgoing Friend Requests",
                    displayName = $"Outgoing Friend Requests{(instance.List.outgoing.Count > 0 ? $" {Strings.Bracket("green", instance.List.outgoing.Count.ToString())}" : " ")}",
                    method = OutgoingFriendRequests,
                    isTogglable = false,
                    toolTip = "Shows your current outgoing friend requests.",
                    legal = true
                }
            };

            if (ManagerRegistry.NetworkSystem.InRoom)
                buttons.AddRange(from Player in ManagerRegistry.NetworkSystem.PlayerListOthers where !IsPlayerFriend(Player) select new Module { name = $"Friend <color=#{ColorToHex(GetVRRigFromPlayer(Player).playerColor)}>{Player.NickName}</color>", method = () => SendFriendRequest(Player.UserId), isTogglable = false, toolTip = $"Sends a friend request to {Player.NickName}." });
            else
                buttons.Add(new Module
                {
                    name = "Not in a Room",
                    label = true,
                    legal = true
                });

            Manager.modules["Temporary Category"] = buttons.ToArray();

            Manager.CurrentCategoryName = "Temporary Category";
        }

        public static void IncomingFriendRequests()
        {
            List<Module> buttons = new List<Module> {
                new Module {
                    name = "Return to Add Friends",
                    method = AddFriendsUI,
                    isTogglable = false,
                    toolTip = "Returns you back to the add friends page.",
                    legal = true
                }
            };

            FriendData.PendingFriend[] organizedFriends = instance.List.incoming.Values
               .OrderBy(friend => friend.currentName)
               .ToArray();

            buttons.AddRange(organizedFriends.Select((friend, i) => new Module
            {
                name = $"PendingFriend{i}",
                displayName = friend.currentName,
                method = () => InspectPendingFriend(instance.List.incoming.FirstOrDefault(x => x.Value == friend).Key),
                isTogglable = false,
                toolTip = $"Inspect {friend.currentName}'s friend request.",
                legal = true
            }));

            Manager.modules["Temporary Category"] = buttons.ToArray();

            Manager.CurrentCategoryName = "Temporary Category";
        }

        public static void OutgoingFriendRequests()
        {
            List<Module> buttons = new List<Module> {
                new Module {
                    name = "Return to Add Friends",
                    method = AddFriendsUI,
                    isTogglable = false,
                    toolTip = "Returns you back to the add friends page.",
                    legal = true
                }
            };

            FriendData.PendingFriend[] organizedFriends = instance.List.outgoing.Values
               .OrderBy(friend => friend.currentName)
               .ToArray();

            buttons.AddRange(organizedFriends.Select((friend, i) => new Module
            {
                name = $"CancelFriend{i}",
                displayName = friend.currentName,
                method = () => CancelFriendRequest(instance.List.outgoing.FirstOrDefault(x => x.Value == friend).Key),
                isTogglable = false,
                toolTip = $"Cancels {friend.currentName}'s friend request.",
                legal = true
            }));

            Manager.modules["Temporary Category"] = buttons.ToArray();

            Manager.CurrentCategoryName = "Temporary Category";
        }

        public static void InspectFriend(string friendTarget)
        {
            FriendData.Friend friend = instance.List.friends[friendTarget];
            List<Module> buttons = new List<Module> {
                new Module {
                    name = "Return to Friends",
                    method =() => Manager.CurrentCategoryName = "Friends",
                    isTogglable = false,
                    toolTip = "Returns you back to the friends page.",
                    legal = true
                }
            };

            if (friend.online && !string.IsNullOrEmpty(friend.currentRoom))
            {
                buttons.Add(new Module
                {
                    name = $"JoinFriend{friendTarget}",
                    displayName = "Join Friend",
                    method = () => Rooms.JoinRoom(instance.List.friends[friendTarget].currentRoom, JoinType.Solo),
                    isTogglable = false,
                    toolTip = $"Joins the user {friend.currentName}'s current room.",
                    legal = true
                });
            }

            if (friend.online)
            {
                buttons.AddRange(new[]
                {
                    new Module
                    {
                        name = $"CallFriend{friendTarget}",
                        displayName = FriendCalls.Active ? "Add to Call" : "Call",
                        method = () => FriendCalls.Call(friendTarget),
                        isTogglable = false,
                        toolTip = $"Calls {friend.currentName}, so you can talk to each other from any lobby.",
                        legal = true
                    },
                    new Module
                    {
                        name = $"InviteFriend{friendTarget}",
                        displayName = "Invite Friend",
                        method = () => InviteFriend(friendTarget),
                        isTogglable = false,
                        toolTip = $"Invites the user {friend.currentName} to your current room.",
                        legal = true
                    },
                    new Module
                    {
                        name = $"RequestInviteFriend{friendTarget}",
                        displayName = "Request Invite",
                        method = () => RequestInviteFriend(friendTarget),
                        isTogglable = false,
                        toolTip = $"Requests an invite from the user {friend.currentName}.",
                        legal = true
                    },
                    new Module
                    {
                        name = $"SendImage{friendTarget}",
                        displayName = "Send Image",
                        method = () => FriendImages.SendFile(friendTarget),
                        isTogglable = false,
                        toolTip = $"Asks {friend.currentName} if they want an image from your PC. A window opens on your PC screen to pick it.",
                        legal = true
                    },
                    new Module
                    {
                        name = $"SendScreenshot{friendTarget}",
                        displayName = "Send Screenshot",
                        method = () => FriendImages.Screenshot(friendTarget),
                        isTogglable = false,
                        toolTip = $"Waits until you press both <color=green>triggers</color>, then takes a picture of what you look at for {friend.currentName}. Press it again to cancel.",
                        legal = true
                    },
                    new Module
                    {
                        name = $"SharePreferences{friendTarget}",
                        displayName = "Share Preferences",
                        method = () => SharePreferences(friendTarget),
                        isTogglable = false,
                        toolTip = $"Sends your preferences to {friend.currentName}.",
                        legal = true
                    },
                    new Module
                    {
                        name = $"ShareTheme{friendTarget}",
                        displayName = "Share Theme",
                        method = () => ShareTheme(friendTarget),
                        isTogglable = false,
                        toolTip = $"Sends your theme to {friend.currentName}.",
                        legal = true
                    },
                    new Module
                    {
                        name = $"ShareMacro{friendTarget}",
                        displayName = "Share Macro",
                        method = () => Prompt("What is the name of the macro you would like to send?", true, ("Done", () => { ShareMacro(friendTarget, keyboardInput); }), ("Cancel", null)),
                        isTogglable = false,
                        toolTip = $"Sends a macro to {friend.currentName}.",
                        legal = true
                    },
                });
            }

            buttons.Add(new Module
            {
                name = $"MessageLogs{friendTarget}",
                displayName = "Message",
                method = () => { ShowChatMessages(friendTarget); instance.StartCoroutine(LoadChatHistory(friendTarget)); },
                isTogglable = false,
                toolTip = $"Opens the chat menu for {friend.currentName}.",
                legal = true
            });

            buttons.Add(new Module
            {
                name = $"RemoveFriend{friendTarget}",
                displayName = "Remove Friend",
                method = () => RemoveFriend(friendTarget),
                isTogglable = false,
                toolTip = $"Removes the user {friend.currentName} from your friends list.",
                legal = true
            });

            if (friend.online && !string.IsNullOrEmpty(friend.currentRoom))
            {
                buttons.Add(new Module
                {
                    name = $"FriendRoom{friendTarget}",
                    displayName = $"Current Room: {friend.currentRoom}",
                    label = true,
                    legal = true
                });
            }

            buttons.Add(new Module
            {
                name = $"FriendName{friendTarget}",
                displayName = $"Current Name: {friend.currentName}",
                label = true,
                legal = true
            });

            Manager.modules["Temporary Category"] = buttons.ToArray();

            Manager.CurrentCategoryName = "Temporary Category";
        }

        public static void InspectPendingFriend(string friendTarget)
        {
            FriendData.PendingFriend friend = instance.List.incoming[friendTarget];
            List<Module> buttons = new List<Module> {
                new Module {
                    name = "Return to Incoming Friend Requests",
                    method = IncomingFriendRequests,
                    isTogglable = false,
                    toolTip = "Returns you back to the incoming friend requests page.",
                    legal = true
                },
                new Module {
                    name = "Accept Friend Request",
                    method =() => AcceptFriendRequest(friend.currentUserID),
                    isTogglable = false,
                    toolTip = $"Accept {friend.currentName}'s friend request.",
                    legal = true
                },
                new Module {
                    name = "Deny Friend Request",
                    method =() => DenyFriendRequest(friendTarget),
                    isTogglable = false,
                    toolTip = $"Deny {friend.currentName}'s friend request.",
                    legal = true
                },
                new Module
                {
                    name = $"FriendName{friendTarget}",
                    displayName = $"Current Name: {friend.currentName}",
                    label = true,
                    legal = true
                }
            };

            Manager.modules["Temporary Category"] = buttons.ToArray();

            Manager.CurrentCategoryName = "Temporary Category";
        }

        public static void ShowChatMessages(string friendTarget)
        {
            FriendData.Friend friend = instance.List.friends[friendTarget];

            List<Module> buttons = new List<Module> {
                new Module {
                    name = "Return to Friend Page",
                    method =() => InspectFriend(friendTarget),
                    isTogglable = false,
                    toolTip = "Returns you back to the page of your friend.",
                    legal = true
                }
            };

            List<string> messages = new List<string>();
            int messageCount = PageSize - 3;

            chatFriend = friendTarget;
            ForumEmojis.Load(RefreshChat);

            string messageDataPath = $"{PluginInfo.BaseDirectory}/Friends/Messages/{friendTarget}.json";
            if (!File.Exists(messageDataPath))
                File.WriteAllText(messageDataPath, @"{""messages"":[]}");
            else
            {
                JObject json = JObject.Parse(File.ReadAllText(messageDataPath));
                messages = json["messages"]?.ToObject<List<string>>() ?? new List<string>();

                if (messages.Count > messageCount)
                    messages = messages.Skip(messages.Count - messageCount).ToList();
            }

            while (messages.Count < messageCount)
                messages.Insert(0, "");

            for (int i = 0; i < messages.Count; i++)
            {
                string message = messages[i];
                string link = ExtractPromptImage(message);
                string text = DrawChat(link != null ? message.Replace($"<{link}>", "[Media]") : message);

                buttons.Add(link != null
                    ? new Module
                    {
                        name = $"FriendMessage{i}",
                        displayName = text,
                        isTogglable = false,
                        excludeFromSearch = true,
                        method = () =>
                            Prompt($"<{link}>", ("Done", null), ("Copy", () => GUIUtility.systemCopyBuffer = link)),
                        legal = true
                    }
                    : new Module { name = $"FriendMessage{i}", displayName = text, label = true, excludeFromSearch = true, legal = true });
            }

            buttons.Add(new Module
            {
                name = $"Message{friendTarget}",
                displayName = "Message",
                method = () => WriteMessage(friendTarget),
                isTogglable = false,
                toolTip = $"Sends a message to {friend.currentName}.",
                legal = true
            });

            buttons.Add(new Module
            {
                name = $"Emojis{friendTarget}",
                displayName = "Emojis",
                method = () => ShowEmojiPacks(friendTarget),
                isTogglable = false,
                toolTip = $"Picks emojis for a message to {friend.currentName}.",
                legal = true
            });

            Manager.modules["Chat Messages"] = buttons.ToArray();
            Manager.CurrentCategoryName = "Chat Messages";
        }

        public const string EmojiPrefix = "ChatEmoji";
        private const string EmojiPackCategory = "Emoji Packs";
        private const int MaxMessage = 500;

        private static string chatFriend;
        private static string chatDraft = "";
        private static string chatDraftFriend;
        private static int chatDraftCaret;
        private static readonly Module chatDraftLabel = new Module { name = "ChatDraft", label = true, legal = true, excludeFromSearch = true };

        // The name at the start of a chat line, the way Strings.Bracket writes it
        private static readonly Regex chatName = new Regex(@"^ *(?:<color=grey>\[</color>.*?<color=grey>\]</color>|(?:<color=#[0-9A-Fa-f]+>.</color>)+) ", RegexOptions.Compiled);

        // These menus drop every tag, so the code itself is more useful there
        private static bool DrawsEmojis => !clickGUI || !(imGuiMenu || xboxGuideMenu || dropdownMenu || lmaoboxMenu || gamesenseMenu);

        private static string DrawChat(string line) =>
            DrawsEmojis ? ForumEmojis.Draw(line, chatName.Match(line).Length) : line;

        private static void RefreshChat()
        {
            if (chatFriend == null || !instance.List.friends.ContainsKey(chatFriend))
                return;

            if (Manager.CurrentCategoryName == EmojiPackCategory)
                ShowEmojiPacks(chatFriend);
            else if (Manager.CurrentCategoryName == "Chat Messages" && ForumEmojis.Loaded)
                ShowChatMessages(chatFriend);
            else
                return;

            ReloadMenu();
        }

        private static void SendChat(string friendTarget, string message)
        {
            chatDraft = "";
            string cid = SendFriendMessage(friendTarget, message);
            UpdateFriendMessage(friendTarget, ChatLine(true, PhotonNetwork.NickName, ColorToHex(References.LocalRig.playerColor), message), cid);
            ShowChatMessages(friendTarget);
            ReloadMenu();
        }

        private static void OpenDraft(string friendTarget)
        {
            if (chatDraftFriend == friendTarget)
                return;

            chatDraftFriend = friendTarget;
            chatDraft = "";
        }

        private static void WriteMessage(string friendTarget)
        {
            OpenDraft(friendTarget);
            Prompt("What would you like to send?", chatDraft,
                ("Done", () => SendChat(friendTarget, keyboardInput)),
                ("Emojis", () => { chatDraft = keyboardInput; chatDraftCaret = Caret; ShowEmojiPacks(friendTarget); }),
                ("Cancel", () => chatDraft = ""));
        }

        private static void UpdateDraftLabel()
        {
            string shown = chatDraft.Length > 60 ? "..." + chatDraft[^60..] : chatDraft;
            chatDraftLabel.displayName = shown.Length == 0 ? "Pick an emoji" : DrawsEmojis ? ForumEmojis.Draw(shown) : shown;

            if (clickGUI)
                Settings.RefreshClickGUIButtons(chatDraftLabel);
        }

        private static List<Module> EmojiHeader(string friendTarget, string returnText, string returnName, Action back)
        {
            OpenDraft(friendTarget);
            chatFriend = friendTarget;
            chatDraftCaret = Mathf.Clamp(chatDraftCaret, 0, chatDraft.Length);
            UpdateDraftLabel();

            return new List<Module> {
                new Module { name = returnName, displayName = returnText, method = back, isTogglable = false, toolTip = "Returns you back to the previous page. What you typed is kept.", legal = true, excludeFromSearch = true },
                new Module { name = $"KeepTyping{friendTarget}", displayName = "Type", method = () => WriteMessage(friendTarget), isTogglable = false, toolTip = "Opens the keyboard with your message.", legal = true, excludeFromSearch = true },
                new Module { name = $"SendDraft{friendTarget}", displayName = "Send", method = () => { if (chatDraft.Trim().Length > 0) SendChat(friendTarget, chatDraft); }, isTogglable = false, toolTip = "Sends your message.", legal = true, excludeFromSearch = true },
                chatDraftLabel
            };
        }

        private static void ShowEmojiPacks(string friendTarget)
        {
            ForumEmojis.Load(RefreshChat);
            List<Module> buttons = EmojiHeader(friendTarget, "Return to Chat", "Return to Chat", () => ShowChatMessages(friendTarget));

            void AddPack(string title, List<ForumEmojis.Emoji> emojis) =>
                buttons.Add(new Module
                {
                    name = $"EmojiPack{title}",
                    displayName = DrawsEmojis ? $"{title}  {string.Concat(emojis.Take(3).Select(emoji => emoji.Tag))}" : title,
                    method = () => ShowEmojis(friendTarget, emojis),
                    isTogglable = false,
                    toolTip = $"Shows {emojis.Count} emojis.",
                    legal = true,
                    excludeFromSearch = true
                });

            if (!ForumEmojis.Loaded)
                buttons.Add(new Module { name = "EmojiStatus", displayName = ForumEmojis.Loading ? "Loading emojis..." : "The emojis could not be loaded", label = true, legal = true, excludeFromSearch = true });

            List<ForumEmojis.Emoji> recent = ForumEmojis.Recent();
            if (recent.Count > 0)
                AddPack("Recently Used", recent);

            foreach (ForumEmojis.Pack pack in ForumEmojis.Packs)
                AddPack(pack.Name, pack.Emojis);

            Manager.modules[EmojiPackCategory] = buttons.ToArray();
            Manager.CurrentCategoryName = EmojiPackCategory;
        }

        private static void ShowEmojis(string friendTarget, List<ForumEmojis.Emoji> emojis)
        {
            List<Module> buttons = EmojiHeader(friendTarget, "Packs", "Return to Emoji Packs", () => ShowEmojiPacks(friendTarget));
            buttons.AddRange(emojis.Select(emoji => new Module
            {
                name = EmojiPrefix + emoji.Name,
                displayName = !DrawsEmojis ? emoji.Code : TilesFit ? emoji.Tile : $"{emoji.Tag}  <noparse>{emoji.Code}</noparse>",
                method = () => AddEmoji(emoji),
                isTogglable = false,
                toolTip = $"Adds <noparse>{emoji.Code}</noparse> to your message.",
                legal = true,
                excludeFromSearch = true
            }));

            Manager.modules[TileCategory] = buttons.ToArray();
            Manager.CurrentCategoryName = TileCategory;
        }

        private static void AddEmoji(ForumEmojis.Emoji emoji)
        {
            string added = (chatDraftCaret == 0 || char.IsWhiteSpace(chatDraft[chatDraftCaret - 1]) ? "" : " ") + emoji.Code + " ";
            if (chatDraft.Length + added.Length > MaxMessage)
            {
                Console.SendNotification($"{Strings.Bracket("red", "ERROR")} Your message is full.", 5000);
                return;
            }

            chatDraft = chatDraft.Insert(chatDraftCaret, added);
            chatDraftCaret += added.Length;
            ForumEmojis.Use(emoji);
            UpdateDraftLabel();
        }

        private static IEnumerator NotifyMessage(string sender, string message)
        {
            if (!Interface.Notifications.noRichText && ForumEmojis.MayHaveCode(message))
            {
                ForumEmojis.Load();
                for (float giveUp = Time.time + 3f; ForumEmojis.Loading && Time.time < giveUp;)
                    yield return null;

                message = ForumEmojis.Draw(message);
            }

            Console.SendNotification($"{sender} {message}", 5000);
        }

        public class FriendWebSocket : MonoBehaviour
        {
            // Read dynamically so a mirror switch is picked up on the next reconnect.
            public string FriendWebsocket => ServerData.ServerWebsocket;

            public ClientWebSocket ws;
            public CancellationTokenSource cts;

            public bool connected;
            public bool presenceSent;
            public float reconnectTime = 14f;

            public static FriendWebSocket Instance { get; private set; }
            public void Awake() =>
                Instance = this;

            public void Start() =>
                cts = new CancellationTokenSource();

            public void OnDestroy() =>
                FriendCalls.HangUp();

            public void Update()
            {
                while (mainThread.TryDequeue(out Action action))
                {
                    try { action(); }
                    catch (Exception e) { Logs.LogError("Friend socket dispatch: " + e.Message); }
                }

                FriendCalls.Update();

                if (connected)
                {
                    // The user ID may not exist yet when the socket opens, so send presence once it does
                    if (!presenceSent)
                        SendPresence();
                    return;
                }

                presenceSent = false;
                reconnectTime += Time.unscaledDeltaTime;
                if (!(reconnectTime >= 15f)) return;
                reconnectTime = 0f;
                _ = Task.Run(Connect);
            }

            public async Task Connect()
            {
                if (ws != null && (ws.State == WebSocketState.Open || ws.State == WebSocketState.Connecting))
                    return;

                try
                {
                    ws?.Dispose();
                    ws = new ClientWebSocket();
                    ws.Options.KeepAliveInterval = TimeSpan.FromSeconds(20);
                    ws.Options.SetRequestHeader("X-Iis-Key", FriendKey);
                    await ws.ConnectAsync(new Uri(FriendWebsocket), cts.Token).ConfigureAwait(false);

                    if (ws.State == WebSocketState.Open)
                    {
                        connected = true;
                        Logs.Log("Connected to friends websocket");
                        _ = Receive();
                    }
                }
                catch (Exception e)
                {
                    connected = false;
                    Logs.LogError($"Could not connect to friends websocket: {e.Message}");
                }
            }

            public async Task Receive()
            {
                try
                {
                    var buffer = new byte[4096];
                    StringBuilder messageBuilder = new StringBuilder();
                    while (ws.State == WebSocketState.Open)
                    {
                        messageBuilder.Clear();
                        WebSocketReceiveResult result;
                        int audio = 0;

                        do
                        {
                            result = await ws.ReceiveAsync(new ArraySegment<byte>(buffer, audio, buffer.Length - audio), cts.Token).ConfigureAwait(false);

                            if (result.MessageType == WebSocketMessageType.Close)
                            {
                                Logs.Log("Server closed");
                                connected = false;
                                await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "Closing", CancellationToken.None).ConfigureAwait(false);
                                return;
                            }

                            if (result.MessageType == WebSocketMessageType.Binary)
                            {
                                audio += result.Count;
                                continue;
                            }

                            messageBuilder.Append(Encoding.UTF8.GetString(buffer, 0, result.Count));

                        } while (!result.EndOfMessage && messageBuilder.Length <= MaxSocketMessage && audio < buffer.Length);

                        if (!result.EndOfMessage)
                        {
                            // Too big to be anything real: stop reading it and let the next message start clean
                            while (!(await ws.ReceiveAsync(new ArraySegment<byte>(buffer), cts.Token).ConfigureAwait(false)).EndOfMessage) { }
                            continue;
                        }

                        if (audio > 0)
                        {
                            Audio.CallAudio.Receive(buffer, audio);
                            continue;
                        }

                        string message = messageBuilder.ToString();
                        try { HandleJSON(message); }
                        catch (Exception ex)
                        {
                            // A bad message from one friend must not drop the connection for everyone
                            if (Logs.ShouldLogRepeated("friend-socket", out int count))
                                Logs.LogError($"Bad friend message (x{count}): {ex.Message}");
                        }
                    }
                }
                catch (Exception ex)
                {
                    Logs.LogError("WebSocket error: " + ex.Message);
                    connected = false;
                }
            }

            public Task Send(string message)
            {
                if (ws != null && ws.State == WebSocketState.Open)
                {
                    outgoing.Enqueue((new ArraySegment<byte>(Encoding.UTF8.GetBytes(message)), WebSocketMessageType.Text));
                    return SendQueue();
                }

                if (Logs.ShouldLogRepeated("friend-send", out int count))
                    Logs.LogError($"WebSocket not connected (x{count})");
                return Task.CompletedTask;
            }

            private const int MaxWaitingAudio = 6;
            private readonly ConcurrentQueue<(ArraySegment<byte> Data, WebSocketMessageType Type)> outgoing = new ConcurrentQueue<(ArraySegment<byte>, WebSocketMessageType)>();
            private readonly ConcurrentQueue<byte[]> audioPackets = new ConcurrentQueue<byte[]>();
            private int sending, waitingAudio;

            // Called from the microphone thread of a call. Audio that cannot leave in time is dropped
            public void SendAudio(byte kind, byte loudness, ushort sequence, ArraySegment<byte> opus)
            {
                if (!connected || Volatile.Read(ref waitingAudio) >= MaxWaitingAudio)
                    return;

                if (!audioPackets.TryDequeue(out byte[] packet))
                    packet = new byte[Audio.CallFrame.MaxSize];
                Interlocked.Increment(ref waitingAudio);
                outgoing.Enqueue((new ArraySegment<byte>(packet, 0, Audio.CallFrame.Write(packet, kind, loudness, sequence, opus)), WebSocketMessageType.Binary));
                _ = SendQueue();
            }

            // A socket can only send one message at a time
            private async Task SendQueue()
            {
                while (!outgoing.IsEmpty && Interlocked.CompareExchange(ref sending, 1, 0) == 0)
                {
                    try
                    {
                        while (outgoing.TryDequeue(out var next))
                        {
                            try
                            {
                                if (ws.State == WebSocketState.Open)
                                    await ws.SendAsync(next.Data, next.Type, true, cts.Token).ConfigureAwait(false);
                            }
                            catch (Exception e)
                            {
                                if (Logs.ShouldLogRepeated("friend-send", out int count))
                                    Logs.LogError($"Could not send to friends websocket (x{count}): {e.Message}");
                            }

                            if (next.Type != WebSocketMessageType.Binary)
                                continue;
                            audioPackets.Enqueue(next.Data.Array);
                            Interlocked.Decrement(ref waitingAudio);
                        }
                    }
                    finally { Volatile.Write(ref sending, 0); }
                }
            }

            private const int MaxSocketMessage = 262144;
            private static readonly Dictionary<string, float> friendCommandDelay = new Dictionary<string, float>();
            private static readonly ConcurrentQueue<Action> mainThread = new ConcurrentQueue<Action>();

            public static void HandleJSON(string json)
            {
                JObject obj = JObject.Parse(json);

                string command = (string)obj["command"];
                string from = (string)obj["from"];
                if (command == null || from == null)
                    return;

                mainThread.Enqueue(() => HandleCommand(obj, command, from));
            }

            private static void HandleCommand(JObject obj, string command, string from)
            {
                if (command.StartsWith("call"))
                {
                    if (from == "Server")
                        FriendCalls.Handle(command, obj);
                    return;
                }

                if (command == "image" || command == "imagereply")
                {
                    FriendImages.Handle(command, from, obj);
                    return;
                }

                // Each command opens a prompt, sound or notification, so one friend cannot fire them faster than this
                string limitKey = from + "|" + command;
                friendCommandDelay.TryGetValue(limitKey, out float nextAllowed);
                if (Time.unscaledTime < nextAllowed)
                    return;
                friendCommandDelay[limitKey] = Time.unscaledTime + 0.5f;

                bool exists = instance.List.friends.TryGetValue(from, out FriendData.Friend friend);
                string friendName = exists ? friend.currentName : from;

                if (from != "Server" && !exists) return;
                switch (command)
                {
                    case "invite":
                        {
                            if (!InviteNotifications)
                                break;

                            string to = (string)obj["to"];
                            if (ManagerRegistry.NetworkSystem.InRoom && PhotonNetwork.CurrentRoom.Name == to)
                                break;

                            if (SoundEffects)
                            {
                                Libraries.Core.Assets.LoadServerSound("Audio/Friends/alert.ogg", clip => Play2DAudio(clip, buttonClickVolume / 10f));
                            }

                            Console.SendNotification($"{Strings.Bracket("green", "FRIENDS")} {friendName} has invited you to join them.", 5000);

                            Prompt($"{friendName} has invited you to the room {to}, would you like to join them?", ("Yes", () => Rooms.JoinRoom(to)), ("No", null));
                            break;
                        }
                    case "reqinvite":
                        {
                            if (!InviteNotifications)
                                break;

                            if (!ManagerRegistry.NetworkSystem.InRoom)
                                break;

                            if (SoundEffects)
                                Libraries.Core.Assets.LoadServerSound("Audio/Friends/alert.ogg", clip => Play2DAudio(clip, buttonClickVolume / 10f));

                            Console.SendNotification($"{Strings.Bracket("green", "FRIENDS")} {friendName} has requested an invite from you.", 5000);

                            Prompt($"{friendName} has requested an invite from you, would you like to invite them?", ("Yes", () => InviteFriend(from)), ("No", null));
                            break;
                        }
                    case "preferences":
                        {
                            if (!PreferenceSharing)
                                break;

                            if (SoundEffects)
                                Libraries.Core.Assets.LoadServerSound("Audio/Friends/alert.ogg", clip => Play2DAudio(clip, buttonClickVolume / 10f));

                            Console.SendNotification($"{Strings.Bracket("green", "FRIENDS")} {friendName} has shared their preferences with you.", 5000);

                            string preferences = (string)obj["data"];
                            Prompt($"{friendName} has shared their preferences with you, would you like to use them?", ("Yes", () => { Preferences.ImportFromText(preferences); }), ("No", null));
                            break;
                        }
                    case "imageoffer":
                        {
                            if (SoundEffects && !FriendImages.Disabled)
                                Libraries.Core.Assets.LoadServerSound("Audio/Friends/alert.ogg", clip => Play2DAudio(clip, buttonClickVolume / 10f));

                            FriendImages.Offered(from, friendName, (string)obj["id"]);
                            break;
                        }
                    case "patreonroom":
                        {
                            if (from == "Server" && obj["rooms"] is JArray patreonRooms)
                                Patreon.AddRooms(patreonRooms, (float)obj["ttl"], true);
                            break;
                        }
                    case "theme":
                        {
                            if (!ThemeSharing)
                                break;

                            Preferences.CustomThemeData theme;
                            try
                            {
                                theme = obj["data"]?.ToObject<Preferences.CustomThemeData>();
                            }
                            catch (Exception e)
                            {
                                if (Logs.ShouldLogRepeated("friend-theme", out int count))
                                    Logs.Log($"Error parsing shared theme (x{count}): {e.Message}");
                                break;
                            }

                            if (theme == null)
                                break;

                            if (SoundEffects)
                                Libraries.Core.Assets.LoadServerSound("Audio/Friends/alert.ogg", clip => Play2DAudio(clip, buttonClickVolume / 10f));

                            Console.SendNotification($"{Strings.Bracket("green", "FRIENDS")} {friendName} has shared their theme with you.", 5000);

                            Prompt($"{friendName} has shared their theme with you, would you like to use it?", ("Yes", () =>
                            {
                                Module customMenuTheme = Manager.GetIndex("Custom Menu Theme");
                                if (!customMenuTheme.enabled)
                                    Manager.Toggle(customMenuTheme);
                                Settings.ImportCustomTheme(theme);
                            }), ("No", null));
                            break;
                        }
                    case "macro":
                        {
                            if (!MacroSharing)
                                break;

                            if (SoundEffects)
                                Libraries.Core.Assets.LoadServerSound("Audio/Friends/alert.ogg", clip => Play2DAudio(clip, buttonClickVolume / 10f));

                            Movement.Macro macro = Movement.Macro.LoadJSON((string)obj["data"]);
                            Console.SendNotification($"{Strings.Bracket("green", "FRIENDS")} {friendName} has shared their macro " + macro.name + " with you.", 5000);
                            Prompt($"{friendName} has shared their macro " + macro.name + " with you, would you like to use it?", ("Yes", () => { Movement.macros[Movement.FormatMacroName(macro.name)] = macro; }), ("No", null));
                            break;
                        }
                    case "notification":
                        {
                            string message = (string)obj["message"];
                            int time = Mathf.Clamp((int)obj["time"], 500, 15000);

                            if (SoundEffects)
                                Libraries.Core.Assets.LoadServerSound("Audio/Friends/alert.ogg", clip => Play2DAudio(clip, buttonClickVolume / 10f));

                            Console.SendNotification(message, time);
                            break;
                        }
                    case "message":
                        {
                            if (!Messaging)
                                break;

                            if (SoundEffects)
                                Libraries.Core.Assets.LoadServerSound("Audio/Friends/receive.ogg", clip => Play2DAudio(clip, buttonClickVolume / 10f));

                            (string color, string message) = CleanChatMessage(obj);
                            message ??= "";

                            instance.StartCoroutine(NotifyMessage(Strings.Bracket($"#{color}", friendName), Regex.Replace(message, @"<\s*https?://[^\s>]+\s*>", "[Media]")));
                            UpdateFriendMessage(from, ChatLine(false, friendName, color, message), null, (long?)obj["id"] ?? 0, (long?)obj["time"] ?? 0);
                            RefreshChat(from);

                            break;
                        }
                }
            }
        }
        #endregion
    }
}
