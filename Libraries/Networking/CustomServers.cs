/*
 * ii's Stupid Menu  Libraries/Networking/CustomServers.cs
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

using GorillaNetworking;
using GorillaTag.CosmeticSystem;
using HarmonyLib;
using iiMenu.Core;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Interface;
using iiMenu.Modules;
using Photon.Pun;
using Photon.Realtime;
using PlayFab;
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using static iiMenu.Frontend.Prompts;

namespace iiMenu.Libraries.Networking
{
    public static class CustomServers
    {
        public const string DefaultHost = "ph.iidk.online";
        public const int DefaultPort = 5058;

        private static readonly string AddressPath = $"{PluginInfo.BaseDirectory}/iiMenu_CustomServer.txt";
        private static readonly string KeyPath = $"{PluginInfo.BaseDirectory}/iiMenu_CustomServerKey.txt";

        public static bool Enabled { get; private set; }

        private static string address;
        public static string Address
        {
            get => address ??= File.Exists(AddressPath) ? Normalize(File.ReadAllText(AddressPath)) : $"{DefaultHost}:{DefaultPort}";
            set
            {
                address = Normalize(value);
                File.WriteAllText(AddressPath, address);
                if (Enabled)
                    Leave();
            }
        }

        private static string key;
        public static string Key
        {
            get
            {
                if (key != null)
                    return key;

                string saved = File.Exists(KeyPath) ? File.ReadAllText(KeyPath).Trim() : "";
                if (saved.Length < 32)
                {
                    saved = NewKey();
                    File.WriteAllText(KeyPath, saved);
                }

                return key = saved;
            }
        }

        private static string NewKey()
        {
            byte[] random = new byte[32];
            using (RandomNumberGenerator generator = RandomNumberGenerator.Create())
                generator.GetBytes(random);
            return BitConverter.ToString(random).Replace("-", "").ToLowerInvariant();
        }

        private static bool following;
        private static bool enabledBefore;

        /// <summary>Moves a bot client to the server its main client is on. True when it had to switch.</summary>
        public static bool Follow(string server)
        {
            bool wanted = !string.IsNullOrEmpty(server);
            if (wanted ? following && address == server : !following && !Enabled)
                return false;

            if (!wanted)
            {
                if (following)
                    StopFollowing();
                if (Enabled)
                    Manager.Toggle("Custom Servers", true);
                return true;
            }

            if (!following)
                enabledBefore = Enabled;

            // The main client runs from the same folder, and its key would make both the same player
            following = true;
            key = NewKey();
            address = server;
            if (Enabled)
                Leave();
            else
                Manager.Toggle("Custom Servers", true);
            return true;
        }

        public static void StopFollowing()
        {
            if (!following)
                return;

            following = false;
            key = address = null;
            if (Enabled != enabledBefore)
                Manager.Toggle("Custom Servers", true);
        }

        private static string Normalize(string input)
        {
            input = input.Trim();
            if (input.Length == 0)
                input = DefaultHost;
            return input.Contains(":") ? input : $"{input}:{DefaultPort}";
        }

        public static void Enable()
        {
            var login = HarmonyLib.Harmony.GetPatchInfo(AccessTools.Method(typeof(LoadBalancingPeer), nameof(LoadBalancingPeer.OpAuthenticate)));
            if (login == null || login.Prefixes.All(p => p.owner != PluginInfo.GUID))
            {
                Manager.GetIndex("Custom Servers").enabled = false;
                Notifications.SendFormat("red", "ERROR", "Custom Servers can't hide your game login on this game version, so it stayed off.");
                return;
            }

            Enabled = true;
            offered = true;
            Leave();
            UpdatePlayerCount();

            GorillaComputer computer = References.Computer;
            if (computer != null && computer.generalFailureText != null && !menuBlocked)
            {
                failure = (computer.generalFailureText, computer.generalFailureScreen);
                ClearFailure();
            }
        }

        public static void Disable()
        {
            if (!Enabled)
                return;

            Enabled = false;
            Leave();

            string realId = ManagerRegistry.PlayFabAuthenticator?.GetPlayFabPlayerId();
            if (PhotonNetwork.AuthValues != null && !string.IsNullOrEmpty(realId))
                PhotonNetwork.AuthValues.UserId = realId;

            RestorePlayerCount();

            if (failure.text == null)
                return;

            var (text, screen) = failure;
            failure = default;
            References.Computer.GeneralFailureMessage(text, screen);
        }

        public static int PlayerCount { get; private set; }
        private static int countRun;

        private static async void UpdatePlayerCount()
        {
            int run = ++countRun;
            while (Enabled && run == countRun)
            {
                string server = Address;
                int? count = await Task.Run(() => AskPlayerCount(server));
                if (!Enabled || run != countRun)
                    return;

                if (count.HasValue)
                    PlayerCount = count.Value;

                ShowPlayerCount(PlayerCount);
                await Task.Delay(15000);
            }
        }

        private static async void RestorePlayerCount()
        {
            HowManyMonke counter = UnityEngine.Object.FindFirstObjectByType<HowManyMonke>(FindObjectsInactive.Include);
            if (counter == null)
                return;

            int count = await counter.FetchThisMany();
            if (!Enabled)
                ShowPlayerCount(count);
        }

        private static void ShowPlayerCount(int count)
        {
            HowManyMonke.ThisMany = count;
            HowManyMonke.OnCheck?.Invoke(count);
        }

        private static int? AskPlayerCount(string server)
        {
            try
            {
                int split = server.LastIndexOf(':');
                using UdpClient client = new UdpClient(server[..split], int.Parse(server[(split + 1)..]));
                client.Client.ReceiveTimeout = 3000;
                client.Send(Encoding.ASCII.GetBytes("LPCOUNT?"), 8);

                System.Net.IPEndPoint from = null;
                byte[] reply = client.Receive(ref from);
                if (reply.Length == 8 && Encoding.ASCII.GetString(reply, 0, 4) == "LPUN")
                    return (reply[4] << 24) | (reply[5] << 16) | (reply[6] << 8) | reply[7];
            }
            catch (Exception e) when (e is SocketException || e is FormatException) { }

            return null;
        }

        private static (string text, GorillaComputer.FailureScreen screen) failure;
        private static bool menuBlocked;
        private static bool offered;

        public static bool ShouldShowFailure(string message, GorillaComputer.FailureScreen screen)
        {
            if (message.Contains("blocked from joining rooms"))
                menuBlocked = true;

            if (menuBlocked)
                return true;

            if (Enabled)
            {
                failure = (message, screen);
                ClearFailure();
                return false;
            }

            if (!offered && message.ToLower().Contains("banned"))
            {
                offered = true;
                Prompt("You are banned from Gorilla Tag's servers. Would you like to turn on Custom Servers? You can still play there with other menu users.", ("Yes", () => Manager.Toggle("Custom Servers", true)), ("No", null));
            }

            return true;
        }

        private static void ClearFailure()
        {
            GorillaComputer computer = References.Computer;
            computer.generalFailureText = null;
            computer.isConnectedToMaster = true;

            if (ManagerRegistry.NetworkSystem is NetworkSystemPUN network)
            {
                network.isWrongVersion = false;
                if (network.internalState == NetworkSystemPUN.InternalState.AwaitingAuth)
                    network.internalState = NetworkSystemPUN.InternalState.Authenticated;
            }

            // Quits the game an hour in once a failure has been shown
            foreach (GorillaVRConstraint constraint in UnityEngine.Object.FindObjectsByType<GorillaVRConstraint>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                constraint.isConstrained = false;

            if (computer.startupMillis == 0L)
                computer.OnGetTimeFailure(new PlayFabError());

            computer.RestoreFromFailureState();
            computer.UpdateScreen();

            cosmeticsLoad ??= Coroutines.instance.StartCoroutine(LoadCosmetics());
        }

        private static Coroutine cosmeticsLoad;

        // The game only fills its cosmetic list after a PlayFab login, which banned players never get
        private static IEnumerator LoadCosmetics()
        {
            while (!CosmeticsController.hasInstance || !CosmeticsController.instance.v2_allCosmeticsInfoAssetRef_isLoaded)
                yield return new WaitForSeconds(1f);

            cosmeticsLoad = null;

            CosmeticsController controller = CosmeticsController.instance;
            if (!Enabled || controller.allCosmeticsDict_isInitialized || PlayFabClientAPI.IsClientLoggedIn())
                yield break;

            for (int i = 0; i < controller._allCosmetics.Count; i++)
            {
                CosmeticsController.CosmeticItem item = controller._allCosmetics[i];
                CosmeticInfoV2 info = controller.v2_allCosmetics[i];
                item.isThrowable = item.itemCategory == CosmeticsController.CosmeticCategory.Paw && info.isThrowable && !info.hasWardrobeParts;
                if (item.itemCategory == CosmeticsController.CosmeticCategory.Set)
                    item.bundledItems = info.setCosmetics?.Select(part => part.info.playFabID).ToArray() ?? Array.Empty<string>();

                controller._allCosmetics[i] = item;
                controller._allCosmeticsDict[item.itemName] = item;
                controller._allCosmeticsItemIDsfromDisplayNamesDict[item.displayName] = item.itemName;
                if (!string.IsNullOrEmpty(item.overrideDisplayName))
                    controller._allCosmeticsItemIDsfromDisplayNamesDict[item.overrideDisplayName] = item.itemName;
            }

            controller.allCosmeticsDict_isInitialized = true;
            controller.allCosmeticsItemIDsfromDisplayNamesDict_isInitialized = true;

            var inventory = PlayFabCache.LoadInventory()?.Inventory;
            if (inventory != null)
            {
                foreach (string id in inventory.Select(owned => owned.ItemId).Distinct())
                    controller.UnlockItem(id);
            }

            controller.currentWornSet.LoadFromPlayerPreferences(controller);
            controller.v2_isCosmeticPlayFabCatalogDataLoaded = true;
            controller.V2_OnGetCosmeticsPlayFabCatalogData_PostSuccess?.Invoke();
            CosmeticsV2Spawner_Dirty.PrepareLoadOpInfos();

            // Cosmetx unlocks everything when this is called
            controller.CompleteGetCosmeticsPlayFabCatalogData();

            References.LocalRig.InitializedCosmetics = true;
            controller.OnCosmeticsUpdated?.Invoke();
            controller.UpdateWornCosmetics(true);
        }

        private static void Leave() =>
            ManagerRegistry.NetworkSystem?.ReturnToSinglePlayer();
    }
}
