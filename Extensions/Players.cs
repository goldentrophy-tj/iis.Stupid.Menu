/*
 * ii's Stupid Menu  Extensions/Players.cs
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

using GorillaGameModes;
using Photon.Pun;
using Photon.Realtime;
using PlayFab;
using PlayFab.ClientModels;
using iiMenu.Core;
using iiMenu.Modules;
using iiMenu.Modules.Classes;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static iiMenu.Extensions.Strings;
using static iiMenu.Frontend.Settings;
using static iiMenu.Libraries.Networking.GameModes;
using static iiMenu.Libraries.Networking.Serialization;
using Hashtable = ExitGames.Client.Photon.Hashtable;

namespace iiMenu.Extensions
{
    public static class Players
    {
        #region Scoreboard
        private static readonly Dictionary<string, List<GorillaPlayerScoreboardLine>> linesByPlayer = new Dictionary<string, List<GorillaPlayerScoreboardLine>>();
        private static readonly List<GorillaPlayerScoreboardLine> noLines = new List<GorillaPlayerScoreboardLine>();
        private static int linesFrame = -1;

        /// <summary>A player's line on every scoreboard. The game only keeps one flat list, so it is sorted by player once a frame.</summary>
        public static List<GorillaPlayerScoreboardLine> GetScoreboardLines(string userId)
        {
            if (linesFrame != Time.frameCount)
            {
                linesFrame = Time.frameCount;
                foreach (List<GorillaPlayerScoreboardLine> lines in linesByPlayer.Values)
                    lines.Clear();

                foreach (GorillaPlayerScoreboardLine line in GorillaScoreboardTotalUpdater.allScoreboardLines)
                {
                    string owner = line != null ? line.linePlayer?.UserId : null;
                    if (owner == null)
                        continue;

                    if (!linesByPlayer.TryGetValue(owner, out List<GorillaPlayerScoreboardLine> lines))
                        linesByPlayer[owner] = lines = new List<GorillaPlayerScoreboardLine>();
                    lines.Add(line);
                }
            }

            return userId != null && linesByPlayer.TryGetValue(userId, out List<GorillaPlayerScoreboardLine> found) ? found : noLines;
        }

        public static List<GorillaPlayerScoreboardLine> GetScoreboardLines(this NetPlayer player) =>
            GetScoreboardLines(player?.UserId);
        #endregion

        #region NetPlayer
        public static Player GetPlayer(this NetPlayer self) =>
            Players.NetPlayerToPlayer(self);

        public static VRRig VRRig(this NetPlayer self) =>
            Players.GetVRRigFromPlayer(self);

        public static bool InRoom(this NetPlayer self) =>
            ManagerRegistry.NetworkSystem.AllNetPlayers.Contains(self);

        public static Hashtable GetCustomProperties(this NetPlayer self) =>
            self.GetPlayer().CustomProperties;
        #endregion

        #region Player
        public static NetPlayer GetNetPlayer(this Player self) =>
            Players.PlayerToNetPlayer(self);

        public static VRRig VRRig(this Player self) =>
            Players.GetVRRigFromPlayer(self);

        public static bool InRoom(this Player self) =>
            PhotonNetwork.PlayerList.Contains(self);

        #endregion

        #region GorillaTagger
        public static bool IsGrounded(this GorillaTagger tagger, float maxDistance = 0.15f) =>
                Physics.Raycast(tagger.bodyCollider.transform.position - new Vector3(0f, 0.2f, 0f), Vector3.down, maxDistance, References.Player.locomotionEnabledLayers);
        #endregion

        public static VRRig GetVRRigFromPlayer(NetPlayer p) =>
            DummyRig.Of(p)?.Rig ?? GorillaGameManager.StaticFindRigForPlayer(p);

        public static NetPlayer GetPlayerFromVRRig(VRRig p)
        {
            if (p == null)
                return null;

            if (p.Creator != null)
                return p.Creator;

            return p.rigSerializer == null ? null : ManagerRegistry.NetworkSystem.GetPlayer(ManagerRegistry.NetworkSystem.GetOwningPlayerID(p.rigSerializer.gameObject));
        }

        public static NetPlayer GetPlayerFromID(string id) =>
            ManagerRegistry.NetworkSystem.AllNetPlayers.FirstOrDefault(player => player.UserId == id);

        public static Player NetPlayerToPlayer(NetPlayer p) =>
            p.GetPlayerRef();

        public static NetPlayer PlayerToNetPlayer(Player p) =>
            ManagerRegistry.NetworkSystem.GetPlayer(p.ActorNumber);

        public static Player GetRandomPlayer(bool includeSelf = false)
        {
            Player[] list = includeSelf ? PhotonNetwork.PlayerList : PhotonNetwork.PlayerListOthers;
            return list == null || list.Length == 0
                ? null
                : list[UnityEngine.Random.Range(0, list.Length)];
        }

        private static VRRig rigTarget;
        private static float rigTargetChange;
        public static VRRig GetTargetPlayer(float targetChangeDelay = 1f)
        {
            if (!(Time.time > rigTargetChange) && rigTarget.Active()) return rigTarget;
            rigTargetChange = Time.time + targetChangeDelay;
            rigTarget = GetRandomVRRig();

            return rigTarget;
        }

        public static VRRig GetRandomVRRig(bool includeSelf = false)
        {
            Player player = GetRandomPlayer(includeSelf);
            return player == null ? null : GetVRRigFromPlayer(player);
        }

        public static NetworkView GetNetworkViewFromVRRig(VRRig p) =>
            p.netView;

        public static PhotonView GetPhotonViewFromVRRig(VRRig p) =>
            GetNetworkViewFromVRRig(p).GetView;

        public static VRRig GetClosestVRRig() =>
            References.LocalRig.GetClosest();

        public static readonly Dictionary<string, float> waitingForCreationDate = new Dictionary<string, float>();
        public static readonly Dictionary<string, string> creationDateCache = new Dictionary<string, string>();
        public static string GetCreationDate(string input, Action<string> onTranslated = null, string format = "MMMM dd, yyyy h:mm tt")
        {
            if (creationDateCache.TryGetValue(input, out string date))
                return date;
            if (!waitingForCreationDate.ContainsKey(input))
            {
                waitingForCreationDate[input] = Time.time + 10f;
                GetCreationCoroutine(input, onTranslated, format);
            }
            else
            {
                if (!(Time.time > waitingForCreationDate[input])) return "Loading...";
                waitingForCreationDate[input] = Time.time + 10f;
                GetCreationCoroutine(input, onTranslated, format);
            }

            return "Loading...";
        }

        public static void GetCreationCoroutine(string userId, Action<string> onTranslated = null, string format = "MMMM dd, yyyy h:mm tt")
        {
            if (creationDateCache.TryGetValue(userId, out string date))
            {
                onTranslated?.Invoke(date);
                return;
            }

            PlayFabClientAPI.GetPlayerProfile(
                new GetPlayerProfileRequest
                {
                    PlayFabId = userId,
                    ProfileConstraints = new PlayerProfileViewConstraints
                    { ShowCreated = true }
                }, delegate (GetPlayerProfileResult result)
            {
                string creationDate = result.PlayerProfile?.Created?.ToString(format) ?? "Unknown";
                creationDateCache[userId] = creationDate;

                onTranslated?.Invoke(creationDate);
            }, delegate { creationDateCache[userId] = "Error"; onTranslated?.Invoke("Error"); });
        }

        public static bool IsLocal(this VRRig rig, bool ghostRig = true) =>
            rig != null && (rig.isLocal || (GhostRig != null && rig == GhostRig));

        public static bool IsBeingHeld(this VRRig rig, VRRig remoteRig = null) =>
            rig != null && (
                (!rig.IsLeftHandGrabbable() && (remoteRig == null || rig.leftHandLink.grabbedPlayer == remoteRig.GetPlayer())) ||
                (!rig.IsRightHandGrabbable() && (remoteRig == null || rig.rightHandLink.grabbedPlayer == remoteRig.GetPlayer()))
            );

        public static bool IsLeftHandGrabbable(this VRRig rig) =>
            rig != null && rig.leftHandLink.CanBeGrabbed();

        public static bool IsRightHandGrabbable(this VRRig rig) =>
           rig != null && rig.rightHandLink.CanBeGrabbed();

        public static bool IsHoldingLeftIndex(this VRRig rig) =>
            rig != null && rig.leftIndex.calcT > 0.8f;

        public static bool IsHoldingRightIndex(this VRRig rig) =>
              rig != null && rig.rightIndex.calcT > 0.8f;

        public static bool IsHoldingLeftGrip(this VRRig rig) =>
            rig != null && rig.leftMiddle.calcT > 0.8f;

        public static bool IsHoldingRightGrip(this VRRig rig) =>
           rig != null && rig.rightMiddle.calcT > 0.8f;

        public static float GetRecorderLoudness(this VRRig rig)
        {
            GorillaSpeakerLoudness recorder = rig.GetComponent<GorillaSpeakerLoudness>();
            return recorder != null ? recorder.Loudness * 3f : 0f;
        }
        public static bool IsBeingTouched(this VRRig rig, VRRig otherRig = null, float distance = 0.35f)
        {
            if (rig == null) return false;
            VRRig targetRig = otherRig ?? References.LocalRig;
            return rig.Distance(targetRig.leftHand.rigTarget.position) <= distance || rig.Distance(targetRig.rightHand.rigTarget.position) <= distance;
        }

        public static bool IsNear(this VRRig rig, VRRig otherRig = null, float distance = 3f)
        {
            if (rig == null) return false;
            VRRig targetRig = otherRig ?? References.LocalRig;
            return rig.Distance(targetRig.transform.position) <= distance;
        }

        public static bool IsTouchingMe(this VRRig rig, float distance = 0.35f)
        {
            return rig == null
                ? false
                : rig.Distance(References.LocalRig.leftHand.rigTarget.position) <= distance || rig.Distance(References.LocalRig.rightHand.rigTarget.position) <= distance;
        }

        public static bool IsTagged(this VRRig rig)
        {
            if (rig == null) return false;
            if (TestDummy.Of(rig) is TestDummy dummy) return dummy.Tagged;

            return IsInfected(rig.GetPlayer());
        }

        private static bool IsInfected(NetPlayer player)
        {
            GorillaGameManager manager = ManagerRegistry.GorillaGameManager;
            if (player == null || manager == null || !iiMenu.Core.Networking.InRoom)
                return false;

            if (manager is GorillaTagManager tagManager)
                switch (manager.GameType())
                {
                    case GameModeType.Infection:
                    case GameModeType.InfectionCompetitive:
                    case GameModeType.SuperInfect:
                    case GameModeType.FreezeTag:
                    case GameModeType.PropHunt:
                    case GameModeType.Ghost:
                    case GameModeType.Ambush:
                        return tagManager.isCurrentlyTag
                            ? player == tagManager.currentIt
                            : tagManager.currentInfected != null && tagManager.currentInfected.Contains(player);
                }

            return InfectedList().Contains(player);
        }

        public enum PlatformType
        {
            Steam,
            Quest,
            Rift,
            PC,
            Unknown
        }

        public static bool IsSteam(this VRRig rig) =>
            rig != null && rig.GetPlatform() is PlatformType.Steam;

        public static bool IsKIDRestricted(this VRRig rig) =>
            rig != null && !rig.IsMicEnabled && rig.GetName().ToLower().StartsWith("gorilla");

        public static PlatformType GetPlatform(this VRRig rig)
        {
            if (rig == null) return PlatformType.Unknown;
            string platform = ManagerRegistry.NetworkSystem.GetPlayerPlatform(rig.GetPlayer().ActorNumber);

            if (!string.IsNullOrEmpty(platform) && Enum.TryParse(platform, out PlatformType result))
                return result;

            int suspiciouslySteam = 0;
            int suspiciouslyPC = 0;
            int suspiciouslyQuest = 0;
            OwnedCosmetics owned = rig.Owned();

            if (owned.steamLogin)
                suspiciouslySteam++;

            if (owned.firstLogin || rig.GetPhotonPlayer().CustomProperties.Count >= 3)
                suspiciouslyPC++;

            /*
            if (rig.currentRankedSubTierPC > 0)
                suspiciouslyPC++;
            else if (rig.currentRankedSubTierQuest > 0)
                suspiciouslyQuest++;
            */
            int max = Math.Max(suspiciouslySteam, Math.Max(suspiciouslyPC, suspiciouslyQuest));

            return suspiciouslySteam == max
                ? PlatformType.Steam
                : suspiciouslyQuest == max ? PlatformType.Quest : suspiciouslyPC == max ? PlatformType.PC : PlatformType.Unknown;
        }

        public static string GetCreationDate(this VRRig rig, Action<string> onTranslated = null, string format = "MMMM dd, yyyy h:mm tt") =>
            Players.GetCreationDate(rig.Creator.UserId, onTranslated, format);

        // Legacy cosmetics are named like "LBAAD." (L + 4 letters + "."); a handful of owned items
        // (e.g. "Early Access Supporter Pack") don't follow this format and are excluded by the regex.
        private static readonly System.Text.RegularExpressions.Regex LegacyCosmeticCodeRegex = new System.Text.RegularExpressions.Regex(@"L([A-Z]{4})\.");
        private static readonly System.Text.RegularExpressions.Regex LegacyCosmeticCodeExactRegex = new System.Text.RegularExpressions.Regex(@"^L([A-Z]{4})\.$");

        public static readonly DateTime CosmeticDateMinValue = new DateTime(2021, 4, 1);

        private static long CosmeticCodeToBase26(string code)
        {
            long value = 0;
            foreach (char c in code)
                value = value * 26 + (c - 'A');
            return value;
        }

        private static int legacyCodeCount = -1;
        private static long smallestLegacyCode, largestLegacyCode;

        private static void FindLegacyCosmeticCodeRange()
        {
            int count = ManagerRegistry.CosmeticsController.allCosmetics.Count;
            if (count == legacyCodeCount)
                return;

            smallestLegacyCode = long.MaxValue;
            largestLegacyCode = long.MinValue;
            foreach (var item in ManagerRegistry.CosmeticsController.allCosmetics)
            {
                var match = LegacyCosmeticCodeExactRegex.Match(item.itemName);
                if (!match.Success) continue;

                long value = CosmeticCodeToBase26(match.Groups[1].Value);
                if (value < smallestLegacyCode) smallestLegacyCode = value;
                if (value > largestLegacyCode) largestLegacyCode = value;
            }

            legacyCodeCount = count;
        }

        public static string GetCosmeticBasedCreationDate(this VRRig rig, string format = "MMMM dd, yyyy")
        {
            OwnedCosmetics owned = rig.Owned();
            if (owned.legacyCode < 0) return "Error";

            FindLegacyCosmeticCodeRange();
            long minValue = smallestLegacyCode;
            long maxValue = largestLegacyCode;
            long value = owned.legacyCode;

            DateTime now = DateTime.Now;
            DateTime maxDate = new DateTime(now.Year, now.Month, 1);

            double fraction = Math.Clamp((double)(value - minValue) / (maxValue - minValue), 0d, 1d);
            DateTime estimatedDate = CosmeticDateMinValue + TimeSpan.FromTicks((long)((maxDate - CosmeticDateMinValue).Ticks * fraction));

            return estimatedDate.ToString(format);
        }

        public static Color GetColor(this VRRig rig)
        {
            if (Manager.GetIndex("Follow Player Colors").enabled)
                return rig.playerColor;

            if (rig.bodyRenderer.cosmeticBodyType == GorillaBodyType.Skeleton)
                return Color.green;

            switch (rig.setMatIndex)
            {
                case 1:
                    return Color.red;
                case 2:
                case 11:
                    return new Color32(255, 128, 0, 255);
                case 3:
                case 7:
                    return Color.blue;
                case 12:
                    return Color.green;
                default:
                    return rig.playerColor;
            }
        }

        public static bool Active(this VRRig rig) =>
            IsActiveRig(rig);

        public static bool IsActiveRig(VRRig rig)
        {
            if (rig == null) return false;
            _ = ActiveRigs;
            return _rigSet.Contains(rig) || TestDummy.Of(rig) != null;
        }

        public static float Distance(this VRRig rig, Vector3 position) =>
            Vector3.Distance(rig.transform.position, position);

        public static float Distance(this VRRig rig, VRRig otherRig) =>
            rig.Distance(otherRig.transform.position);

        public static float Distance(this VRRig rig) =>
            rig.Distance(References.BodyCollider.transform.position);

        public static VRRig GetClosest(this VRRig rig) =>
            ClosestActiveRig(rig, null);

        public static VRRig GetClosestUntagged(this VRRig rig) =>
            ClosestActiveRig(rig, InfectedList());

        private static VRRig ClosestActiveRig(VRRig rig, List<NetPlayer> excluded)
        {
            VRRig closest = null;
            float closestDistance = float.MaxValue;

            foreach (VRRig targetRig in ActiveRigs)
            {
                if (targetRig == null || targetRig == rig)
                    continue;

                if (excluded != null && excluded.Contains(targetRig.GetPlayer()))
                    continue;

                float distance = rig.Distance(targetRig);
                if (closest != null && !(distance < closestDistance))
                    continue;

                closest = targetRig;
                closestDistance = distance;
            }

            return closest;
        }

        public static int GetFPS(this VRRig rig) =>
            Mathf.Max(rig.rigContainer.PlayerStats.FPS, rig.fps);

        public static int GetTargetFPS(this VRRig rig) =>
            rig.rigContainer.PlayerStats.TargetFPS;
        public static bool usePlayerStatsPing;
        public static int GetPing(this VRRig rig) =>
            usePlayerStatsPing
                ? rig.rigContainer.PlayerStats.Ping
                : Mathf.Max(rig.rigContainer.PlayerStats.Ping, playerPing.TryGetValue(rig, out int ping) ? ping : PhotonNetwork.GetPing());

        public static int GetTruePing(this VRRig rig)
        {
            if (rig.velocityHistoryList.Count == 0)
                return 0;

            double ping = Math.Abs((rig.velocityHistoryList[0].time - PhotonNetwork.Time) * 1000);
            int safePing = (int)Math.Clamp(Math.Round(ping), 0, int.MaxValue);

            return safePing;
        }

        public static string GetName(this VRRig rig) =>
            Players.GetPlayerFromVRRig(rig)?.NickName ?? string.Empty;

        public static NetPlayer GetPlayer(this VRRig rig) =>
           Players.GetPlayerFromVRRig(rig);

        public static Photon.Realtime.Player GetPhotonPlayer(this VRRig rig) =>
            Players.NetPlayerToPlayer(Players.GetPlayerFromVRRig(rig));

        public static NetworkView GetNetView(this VRRig rig) =>
            rig.netView;

        public static PhotonView GetPhotonView(this VRRig rig) =>
            rig?.netView?.GetView;

        public static ProjectileWeapon GetSlingshot(this VRRig rig) =>
            rig.projectileWeapon;

        public static float[] GetSpeed(this VRRig rig)
        {
            NetPlayer player = rig.GetPlayer();
            switch (ManagerRegistry.GorillaGameManager.GameType())
            {
                case GameModeType.Infection:
                case GameModeType.InfectionCompetitive:
                case GameModeType.FreezeTag:
                case GameModeType.PropHunt:
                    GorillaTagManager tagManager = ManagerRegistry.GorillaTagManager;
                    return tagManager.isCurrentlyTag
                        ? player == tagManager.currentIt
                            ? (new[]
                            {
                                tagManager.fastJumpLimit,
                                tagManager.fastJumpMultiplier
                            })
                            : (new[]
                        {
                            tagManager.slowJumpLimit,
                            tagManager.slowJumpMultiplier
                        })
                        : tagManager.currentInfected.Contains(player)
                            ? (new[]
                            {
                                tagManager.InterpolatedInfectedJumpSpeed(tagManager.currentInfected.Count),
                                tagManager.InterpolatedInfectedJumpMultiplier(tagManager.currentInfected.Count)
                            })
                            : (new[]
                        {
                            tagManager.InterpolatedNoobJumpSpeed(tagManager.currentInfected.Count),
                            tagManager.InterpolatedNoobJumpMultiplier(tagManager.currentInfected.Count)
                        });
                default:
                    return new[] { 6.5f, 1.1f };
            }
        }

        public static float GetMaxSpeed(this VRRig rig) =>
            rig.GetSpeed()[0];

        public static float GetSpeedMultiplier(this VRRig rig) =>
            rig.GetSpeed()[1];

        public static string Cosmetics(this VRRig rig) =>
            rig.Owned().all;

        private class OwnedCosmetics
        {
            public int version = -1;
            public int count;
            public string all;
            public bool steamLogin;
            public bool firstLogin;
            public long legacyCode;
        }

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<VRRig, OwnedCosmetics> ownedCosmetics =
            new System.Runtime.CompilerServices.ConditionalWeakTable<VRRig, OwnedCosmetics>();

        private static readonly HarmonyLib.AccessTools.FieldRef<HashSet<string>, int> setVersion = HarmonyLib.AccessTools.FieldRefAccess<HashSet<string>, int>("_version");

        private static OwnedCosmetics Owned(this VRRig rig)
        {
            HashSet<string> set = rig._playerOwnedCosmetics;
            OwnedCosmetics owned = ownedCosmetics.GetOrCreateValue(rig);
            int version = setVersion(set);
            if (owned.version == version && owned.count == set.Count)
                return owned;

            owned.all = set.Concat();
            owned.steamLogin = owned.all.Contains("S. FIRST LOGIN");
            owned.firstLogin = owned.all.Contains("FIRST LOGIN");

            var match = LegacyCosmeticCodeRegex.Match(owned.all);
            owned.legacyCode = match.Success ? CosmeticCodeToBase26(match.Groups[1].Value) : -1;

            owned.version = version;
            owned.count = set.Count;
            return owned;
        }

        private struct CosmeticPrice
        {
            public int cost;
            public string[] bundled;
        }

        private static Dictionary<string, CosmeticPrice> cosmeticPrices;
        private static int cosmeticPriceVersion;
        private static float nextCosmeticPriceRetry;

        private class ShinyRockEntry
        {
            public int ownedVersion = -1;
            public int version = -1;
            public int rocks;
        }

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<VRRig, ShinyRockEntry> shinyRockCache =
            new System.Runtime.CompilerServices.ConditionalWeakTable<VRRig, ShinyRockEntry>();

        private static bool EnsureCosmeticPrices()
        {
            if (cosmeticPrices != null && (cosmeticPrices.Count > 0 && cosmeticPriceVersion > 0 || Time.time < nextCosmeticPriceRetry))
                return cosmeticPrices.Count > 0;

            nextCosmeticPriceRetry = Time.time + 5f;

            var table = new Dictionary<string, CosmeticPrice>();
            bool priced = false;
            foreach (var item in ManagerRegistry.CosmeticsController.allCosmetics)
            {
                if (string.IsNullOrEmpty(item.itemName))
                    continue;

                table[item.itemName] = new CosmeticPrice { cost = item.cost, bundled = item.bundledItems };
                priced |= item.cost > 0;
            }

            cosmeticPrices = table;
            if (priced)
                cosmeticPriceVersion++;

            return table.Count > 0;
        }

        public static int GetShinyRocks(this VRRig rig)
        {
            if (rig == null || !EnsureCosmeticPrices())
                return 0;

            var owned = rig._playerOwnedCosmetics;
            ShinyRockEntry entry = shinyRockCache.GetOrCreateValue(rig);
            if (entry.ownedVersion == setVersion(owned) && entry.version == cosmeticPriceVersion)
                return entry.rocks;

            HashSet<string> covered = null;
            foreach (string id in owned)
                if (cosmeticPrices.TryGetValue(id, out CosmeticPrice price) && price.bundled != null)
                    foreach (string bundledItem in price.bundled)
                        (covered ??= new HashSet<string>()).Add(bundledItem);

            long total = 0;
            foreach (string id in owned)
            {
                if (covered != null && covered.Contains(id))
                    continue;

                if (cosmeticPrices.TryGetValue(id, out CosmeticPrice price))
                    total += price.cost;
            }

            entry.ownedVersion = setVersion(owned);
            entry.version = cosmeticPriceVersion;
            entry.rocks = (int)Math.Min(total, int.MaxValue);
            return entry.rocks;
        }

        public static bool IsVIMSubscriber(this VRRig rig)
        {
            NetPlayer player = rig.GetPlayer();
            return player != null && ManagerRegistry.SubscriptionManager.subData.TryGetValue(player, out var data) && data.active;
        }

        private static readonly List<VRRig> _rigs = new List<VRRig>();
        private static readonly HashSet<VRRig> _rigSet = new HashSet<VRRig>();
        private static int _lastFrame = -1;
        private static readonly object _lock = new object();
        public static List<VRRig> ActiveRigs
        {
            get
            {
                int frame = Time.frameCount;
                if (frame == _lastFrame)
                    return _rigs;

                lock (_lock)
                {
                    if (frame == _lastFrame)
                        return _rigs;

                    _lastFrame = frame;
                    _rigs.Clear();
                    _rigSet.Clear();

                    IReadOnlyList<VRRig> active = VRRigCache.ActiveRigs;
                    for (int i = 0; i < active.Count; i++)
                    {
                        VRRig rig = active[i];
                        if (rig != null && !Modules.Categories.Settings.Blocked.Contains(rig) && _rigSet.Add(rig))
                            _rigs.Add(rig);
                    }
                }

                return _rigs;
            }
        }

        private static readonly List<VRRig> _seen = new List<VRRig>();
        private static int _seenFrame = -1;

        /// <summary>Every active rig and every test dummy, for things that only this client sees.</summary>
        public static List<VRRig> SeenRigs
        {
            get
            {
                if (TestDummy.Standing.Count == 0)
                    return ActiveRigs;
                if (_seenFrame == Time.frameCount)
                    return _seen;
                _seenFrame = Time.frameCount;
                _seen.Clear();
                _seen.AddRange(ActiveRigs);
                for (int i = 0; i < TestDummy.Standing.Count; i++)
                    _seen.Add(TestDummy.Standing[i].Rig);
                return _seen;
            }
        }

        public static string CleanPlayerName(string input, int length = 12)
        {
            input = NoRichtextTags(input);

            if (input.Length > length)
                input = input[..(length - 1)];

            return input;
        }
    }
}
