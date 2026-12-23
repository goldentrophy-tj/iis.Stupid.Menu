/*
 * ii's Stupid Menu  Libraries/Entities/Cosmetics.cs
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

using GorillaNetworking;
using Photon.Pun;
using PlayFab;
using PlayFab.ClientModels;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Interface;
using iiMenu.Patches.Economics;
using iiMenu.Patches.Rigs;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using static iiMenu.Extensions.Players;
using static iiMenu.Frontend.Prompts;
using static iiMenu.Frontend.Settings;
using static iiMenu.Libraries.Controls.Controllers;
using static iiMenu.Modules.Categories.Fun;
using Manager = iiMenu.Modules.Manager;
using Module = iiMenu.Modules.Module;
using Random = UnityEngine.Random;
using Security = iiMenu.Core.Security;
using Settings = iiMenu.Modules.Categories.Settings;

namespace iiMenu.Libraries.Entities
{
    public static class Cosmetics
    {
        public static void EquipCosmetic(string cosmeticName)
        {
            ManagerRegistry.CosmeticsController.ApplyCosmeticItemToSet(ManagerRegistry.CosmeticsController.currentWornSet, ManagerRegistry.CosmeticsController.GetItemFromDict(cosmeticName), true, false);
            ManagerRegistry.CosmeticsController.ApplyCosmeticItemToSet(References.LocalRig.tryOnSet, ManagerRegistry.CosmeticsController.GetItemFromDict(cosmeticName), true, false);
            ManagerRegistry.CosmeticsController.UpdateWornCosmetics(iiMenu.Core.Networking.InRoom);
            Security.RPCProtection();
        }

        public static void CheckOwnedCosmetic(string cosmeticName)
        {
            if (Time.frameCount == Settings.loadingPreferencesFrame)
                return;

            CosmeticsController.CosmeticItem cosmetic = ManagerRegistry.CosmeticsController.GetItemFromDict(cosmeticName);
            if (!CosmeticsOwned.Contains(cosmeticName))
            {
                if (!cosmetic.canTryOn)
                {
                    Prompt($"Looks like you don't own the cosmetic required for this mod ({Strings.ToTitleCase(cosmetic.overrideDisplayName)}), but this cosmetic is currently offsale. This mod will only work for people with cosmetic giving mods.", ("Ok", null));
                }
                else if (ManagerRegistry.CosmeticsController.CurrencyBalance >= cosmetic.cost)
                    Prompt($"Looks like you don't own the cosmetic required for this mod ({Strings.ToTitleCase(cosmetic.overrideDisplayName)}), meaning it will only work in city. Would you like to purchase the cosmetic? ({cosmetic.cost}SR)", ("Yes", () => PurchaseCosmetic(cosmetic.itemName)), ("No", null));
                else
                    Prompt($"Looks like you don't own the cosmetic required for this mod ({Strings.ToTitleCase(cosmetic.overrideDisplayName)}), meaning it will only work in city.", ("Ok", null));
            }
        }
        public static int[] PackCosmetics(string[] unpackedCosmetics)
        {
            if (cachePacked.TryGetValue(unpackedCosmetics, out var cosmetics))
                return cosmetics;

            CosmeticsController.CosmeticSet Set = new CosmeticsController.CosmeticSet(unpackedCosmetics, ManagerRegistry.CosmeticsController);
            int[] packedIDs = Set.ToPackedIDArray();
            cachePacked.Add(unpackedCosmetics, packedIDs);
            return packedIDs;
        }
        private static string[] GetOwnedCosmetics()
        {
            if (ownedArchive != null) return ownedArchive.ToArray();
            ownedArchive = new List<string>();
            foreach (var cosmeticItem in ManagerRegistry.CosmeticsController.allCosmetics.Where(cosmeticItem => References.LocalRig._playerOwnedCosmetics.Contains(cosmeticItem.itemName)))
                ownedArchive.Add(cosmeticItem.itemName);

            return ownedArchive.ToArray();
        }
        private static string[] GetTryOnCosmetics()
        {
            if (tryOnCosmetics != null) return tryOnCosmetics.ToArray();
            tryOnCosmetics = new List<string>();
            foreach (var cosmeticItem in ManagerRegistry.CosmeticsController.allCosmetics.Where(cosmeticItem => cosmeticItem.canTryOn))
                tryOnCosmetics.Add(cosmeticItem.itemName);
            return tryOnCosmetics.ToArray();
        }

        private static string[] GetTryOnBalloons()
        {
            if (tryOnCosmetics != null) return tryOnCosmetics.ToArray();
            tryOnCosmetics = new List<string>();
            foreach (var cosmeticItem in ManagerRegistry.CosmeticsController.allCosmetics.Where(cosmeticItem => cosmeticItem.canTryOn && cosmeticItem.overrideDisplayName.ToLower().Contains("balloon")))
                tryOnCosmetics.Add(cosmeticItem.itemName);

            return tryOnCosmetics.ToArray();
        }

        private static string[] GetOwnedBalloons()
        {
            if (ownedArchive == null)
            {
                ownedArchive = new List<string>();
                foreach (var cosmeticItem in ManagerRegistry.CosmeticsController.allCosmetics.Where(cosmeticItem => References.LocalRig._playerOwnedCosmetics.Contains(cosmeticItem.itemName) && cosmeticItem.overrideDisplayName.ToLower().Contains("balloon")))
                    ownedArchive.Add(cosmeticItem.itemName);
            }
            return ownedArchive.ToArray();
        }
        public static void SpazAccessories()
        {
            if (rightTrigger > 0.5f && Time.time > delay)
            {
                delay = Time.time + 0.05f;
                string[] owned = References.LocalRig.inTryOnRoom ? GetTryOnCosmetics() : GetOwnedCosmetics();
                int amnt = Math.Clamp(owned.Length, 0, 15);
                if (amnt > 0)
                {
                    List<string> randomCosmetics = new List<string>();
                    for (int i = 0; i <= amnt; i++)
                        randomCosmetics.Add(owned[Random.Range(0, owned.Length)]);

                    if (References.LocalRig.inTryOnRoom)
                    {
                        ManagerRegistry.CosmeticsController.tryOnSet = new CosmeticsController.CosmeticSet(randomCosmetics.ToArray(), ManagerRegistry.CosmeticsController);
                        References.LocalRig.tryOnSet = new CosmeticsController.CosmeticSet(randomCosmetics.ToArray(), ManagerRegistry.CosmeticsController);
                    }
                    else
                    {
                        ManagerRegistry.CosmeticsController.currentWornSet = new CosmeticsController.CosmeticSet(randomCosmetics.ToArray(), ManagerRegistry.CosmeticsController);
                        References.LocalRig.cosmeticSet = new CosmeticsController.CosmeticSet(randomCosmetics.ToArray(), ManagerRegistry.CosmeticsController);
                    }
                    References.MyRigView?.SendRPC("RPC_UpdateCosmeticsWithTryonPacked", RpcTarget.All, PackCosmetics(randomCosmetics.ToArray()), PackCosmetics(randomCosmetics.ToArray()), false);
                    Security.RPCProtection();
                }
            }
        }

        public static void SpazAccessoriesBalloon()
        {
            if (rightTrigger > 0.5f && Time.time > delay)
            {
                delay = Time.time + 0.05f;
                string[] owned = References.LocalRig.inTryOnRoom ? GetTryOnBalloons() : GetOwnedBalloons();
                int amnt = Math.Clamp(owned.Length, 0, 15);
                if (amnt > 0)
                {
                    List<string> randomCosmetics = new List<string>();
                    for (int i = 0; i <= amnt; i++)
                        randomCosmetics.Add(owned[Random.Range(0, owned.Length)]);

                    if (References.LocalRig.inTryOnRoom)
                    {
                        ManagerRegistry.CosmeticsController.tryOnSet = new CosmeticsController.CosmeticSet(randomCosmetics.ToArray(), ManagerRegistry.CosmeticsController);
                        References.LocalRig.tryOnSet = new CosmeticsController.CosmeticSet(randomCosmetics.ToArray(), ManagerRegistry.CosmeticsController);
                    }
                    else
                    {
                        ManagerRegistry.CosmeticsController.currentWornSet = new CosmeticsController.CosmeticSet(randomCosmetics.ToArray(), ManagerRegistry.CosmeticsController);
                        References.LocalRig.cosmeticSet = new CosmeticsController.CosmeticSet(randomCosmetics.ToArray(), ManagerRegistry.CosmeticsController);
                    }
                    References.MyRigView?.SendRPC("RPC_UpdateCosmeticsWithTryonPacked", RpcTarget.All, PackCosmetics(randomCosmetics.ToArray()), PackCosmetics(randomCosmetics.ToArray()), false);
                    Security.RPCProtection();
                }
            }
        }

        public static void SpazAccessoriesOthers()
        {
            if (rightTrigger > 0.5f && Time.time > delay)
            {
                delay = Time.time + 0.05f;
                string[] owned = References.LocalRig.inTryOnRoom ? GetTryOnCosmetics() : GetOwnedCosmetics();
                int amnt = Math.Clamp(owned.Length, 0, 15);
                if (amnt > 0)
                {
                    List<string> randomCosmetics = new List<string>();
                    for (int i = 0; i <= amnt; i++)
                        randomCosmetics.Add(owned[Random.Range(0, owned.Length)]);
                    if (References.LocalRig.inTryOnRoom)
                    {
                        ManagerRegistry.CosmeticsController.tryOnSet = new CosmeticsController.CosmeticSet(randomCosmetics.ToArray(), ManagerRegistry.CosmeticsController);
                        References.LocalRig.tryOnSet = new CosmeticsController.CosmeticSet(randomCosmetics.ToArray(), ManagerRegistry.CosmeticsController);
                    }
                    else
                    {
                        ManagerRegistry.CosmeticsController.currentWornSet = new CosmeticsController.CosmeticSet(randomCosmetics.ToArray(), ManagerRegistry.CosmeticsController);
                        References.LocalRig.cosmeticSet = new CosmeticsController.CosmeticSet(randomCosmetics.ToArray(), ManagerRegistry.CosmeticsController);
                    }
                    References.MyRigView?.SendRPC("RPC_UpdateCosmeticsWithTryonPacked", RpcTarget.All, PackCosmetics(randomCosmetics.ToArray()), PackCosmetics(randomCosmetics.ToArray()), false);
                    Security.RPCProtection();
                }
            }
        }
        public static void EquipAllHats()
        {
            string[] hats = ManagerRegistry.CosmeticsController.allCosmetics
                .Where(cosmeticItem => cosmeticItem.itemCategory == CosmeticsController.CosmeticCategory.Hat && cosmeticItem.canTryOn)
                .Select(cosmeticItem => cosmeticItem.itemName)
                .Take(16)
                .ToArray();

            if (hats.Length == 0) return;

            if (References.LocalRig.inTryOnRoom)
            {
                ManagerRegistry.CosmeticsController.tryOnSet = new CosmeticsController.CosmeticSet(hats, ManagerRegistry.CosmeticsController);
                References.LocalRig.tryOnSet = new CosmeticsController.CosmeticSet(hats, ManagerRegistry.CosmeticsController);
            }
            else
            {
                ManagerRegistry.CosmeticsController.currentWornSet = new CosmeticsController.CosmeticSet(hats, ManagerRegistry.CosmeticsController);
                References.LocalRig.cosmeticSet = new CosmeticsController.CosmeticSet(hats, ManagerRegistry.CosmeticsController);
            }
            References.MyRigView?.SendRPC("RPC_UpdateCosmeticsWithTryonPacked", RpcTarget.All, PackCosmetics(hats), PackCosmetics(hats), false);
            Security.RPCProtection();
        }

        public static void TryOnAnywhere()
        {
            string[] cosmeticArray = { "LMAJU.", "LMAJU.", "LMAJU.", "LMAJU.", "LMAJU.", "LMAJU.", "LMAJU.", "LMAJU.", "LMAJU.", "LMAJU.", "LMAJU.", "LMAJU.", "LMAJU.", "LMAJU.", "LMAJU.", "LMAJU." };

            archiveCosmetics = ManagerRegistry.CosmeticsController.currentWornSet.ToPackedIDArray();
            ManagerRegistry.CosmeticsController.currentWornSet = new CosmeticsController.CosmeticSet(cosmeticArray, ManagerRegistry.CosmeticsController);
            References.LocalRig.cosmeticSet = new CosmeticsController.CosmeticSet(cosmeticArray, ManagerRegistry.CosmeticsController);
            References.MyRigView?.SendRPC("RPC_UpdateCosmeticsWithTryonPacked", RpcTarget.All, PackCosmetics(cosmeticArray), ManagerRegistry.CosmeticsController.tryOnSet.ToPackedIDArray(), false);
            Security.RPCProtection();
        }

        public static void TryOffAnywhere()
        {
            ManagerRegistry.CosmeticsController.currentWornSet = new CosmeticsController.CosmeticSet(archiveCosmetics, ManagerRegistry.CosmeticsController);
            References.LocalRig.cosmeticSet = new CosmeticsController.CosmeticSet(archiveCosmetics, ManagerRegistry.CosmeticsController);
            References.MyRigView?.SendRPC("RPC_UpdateCosmeticsWithTryonPacked", RpcTarget.All, archiveCosmetics, ManagerRegistry.CosmeticsController.tryOnSet.ToPackedIDArray(), false);
            Security.RPCProtection();
        }

        public static void AddCosmeticToCart(string cosmetic)
        {
            ManagerRegistry.CosmeticsController.currentCart.Insert(0, ManagerRegistry.CosmeticsController.GetItemFromDict(cosmetic));
            ManagerRegistry.CosmeticsController.UpdateShoppingCart();
        }

        private static readonly HashSet<string> unpurchasable = new HashSet<string>();
        private static readonly HashSet<string> purchaseQueued = new HashSet<string>();
        private static readonly Queue<string> purchaseQueue = new Queue<string>();
        private static int purchasesInFlight;
        private static int purchasesDone;
        private static float nextPurchase;

        private static bool IsTransientError(PlayFabErrorCode code) =>
            code == PlayFabErrorCode.ConnectionError ||
            code == PlayFabErrorCode.APIClientRequestRateLimitExceeded ||
            code == PlayFabErrorCode.ServiceUnavailable ||
            code == PlayFabErrorCode.InsufficientFunds ||
            code == PlayFabErrorCode.NotAuthenticated ||
            code == PlayFabErrorCode.InvalidSessionTicket;

        private static bool CanAutoPurchase(CosmeticsController.CosmeticItem item)
        {
            CosmeticsController controller = ManagerRegistry.CosmeticsController;

            return !item.isNullItem && item.canTryOn && !string.IsNullOrEmpty(item.itemName) &&
                   item.itemCategory != CosmeticsController.CosmeticCategory.Set &&
                   item.itemCategory != CosmeticsController.CosmeticCategory.Collectable &&
                   !unpurchasable.Contains(item.itemName) && !purchaseQueued.Contains(item.itemName) &&
                   !controller.IsOwnedByPlayFabID(item.itemName) &&
                   !controller.IsGlobalCosmeticAutoGrant(item.itemName) &&
                   controller.CanPurchaseCollectable(item.itemName);
        }

        private static void EnqueuePurchase(string itemName)
        {
            if (purchaseQueued.Add(itemName))
                purchaseQueue.Enqueue(itemName);
        }

        private static void PumpPurchases()
        {
            if (purchasesInFlight > 0 || Time.time < nextPurchase)
                return;

            if (purchaseQueue.Count == 0)
            {
                if (purchasesDone > 0)
                {
                    Notifications.SendFormat("green", "SUCCESS", $"Purchased {purchasesDone} cosmetic{(purchasesDone == 1 ? "" : "s")}.", 5000);
                    purchasesDone = 0;
                }
                return;
            }

            nextPurchase = Time.time + 0.75f;
            PurchaseCosmetic(purchaseQueue.Dequeue(), true);
        }

        public static void PurchaseCosmetic(string cosmetic) =>
            PurchaseCosmetic(cosmetic, false);

        private static void PurchaseCosmetic(string cosmetic, bool batched)
        {
            CosmeticsController.CosmeticItem hat = ManagerRegistry.CosmeticsController.GetItemFromDict(cosmetic);
            purchasesInFlight++;
            PlayFabClientAPI.PurchaseItem(new PurchaseItemRequest
            {
                ItemId = hat.itemName,
                Price = hat.cost,
                VirtualCurrency = ManagerRegistry.CosmeticsController.currencyName,
                CatalogVersion = ManagerRegistry.CosmeticsController.catalog
            }, delegate
            {
                purchasesInFlight--;
                purchaseQueued.Remove(hat.itemName);

                if (batched)
                    purchasesDone++;
                else
                    Notifications.SendFormat("green", "SUCCESS", "Item \"" + Strings.ToTitleCase(hat.overrideDisplayName) + "\" has been purchased.", 5000);

                ManagerRegistry.CosmeticsController.ProcessExternalUnlock(hat.itemName, false, false);
                ManagerRegistry.CosmeticsController.currencyBalance -= hat.cost;
                CosmeticsOwned += hat.itemName;
            }, error =>
            {
                purchasesInFlight--;
                purchaseQueued.Remove(hat.itemName);

                if (!IsTransientError(error.Error))
                {
                    unpurchasable.Add(hat.itemName);
                    Logs.Log($"Cannot purchase {hat.itemName}: {error.Error}");
                }
            });
        }
        public static void CosmeticBrowser()
        {
            rememberdirectory = pageNumber;

            List<Module> cosmeticbuttons = new List<Module> { new Module { name = "Exit Cosmetic Browser", method = () => { pageNumber = rememberdirectory; Manager.CurrentCategoryName = "Identity & Cosmetic Mods"; }, isTogglable = false, toolTip = "Returns you back to the identity and cosmetic mods." } };
            foreach (CosmeticsController.CosmeticItem hat in ManagerRegistry.CosmeticsController.allCosmetics)
            {
                if (hat.canTryOn)
                    cosmeticbuttons.Add(new Module { name = Strings.ToTitleCase(hat.overrideDisplayName), method = () => AddCosmeticToCart(hat.itemName), isTogglable = false, toolTip = "Adds the " + hat.overrideDisplayName.ToLower() + "to your cart." });
            }
            Manager.modules["Temporary Category"] = cosmeticbuttons.ToArray();

            Manager.CurrentCategoryName = "Temporary Category";
        }
        public static void AutoPurchaseCosmetics()
        {
            if (!References.Computer.isConnectedToMaster)
                lastTimeCosmeticsChecked = Time.time + 120f;

            if (Time.time > lastTimeCosmeticsChecked)
            {
                lastTimeCosmeticsChecked = Time.time + 120f;
                foreach (var hat in ManagerRegistry.CosmeticsController.allCosmetics.Where(hat => hat.cost == 0 && CanAutoPurchase(hat)).ToList())
                    EnqueuePurchase(hat.itemName);
            }

            PumpPurchases();
        }
        public static void AutoPurchasePaidCosmetics()
        {
            if (!References.Computer.isConnectedToMaster)
                lastTimePaidCosmeticsChecked = Time.time + 120f;

            if (Time.time > lastTimePaidCosmeticsChecked)
            {
                lastTimePaidCosmeticsChecked = Time.time + 120f;

                CosmeticsController.CosmeticItem[] items = ManagerRegistry.CosmeticsController.currentWornSet.items;
                int allocatedShinyRocks = ManagerRegistry.CosmeticsController.CurrencyBalance;

                foreach (CosmeticsController.CosmeticItem item in items
                    .OrderByDescending(i => i.itemCategory == CosmeticsController.CosmeticCategory.Hat)
                    .ThenBy(i => i.itemCategory == CosmeticsController.CosmeticCategory.Hat ? i.itemName : null))
                {
                    if (allocatedShinyRocks < item.cost || !CanAutoPurchase(item)) continue;
                    EnqueuePurchase(item.itemName);
                    allocatedShinyRocks -= item.cost;
                }
            }

            PumpPurchases();
        }
        public static void DisableCosmeticsOnTag()
        {
            if (!lasttagged && References.LocalRig.IsTagged())
            {
                string[] cosmetics = { "null", "null", "null", "null", "null", "null", "null", "null", "null", "null", "null", "null", "null", "null", "null", "null" };
                SendConsoleCosmetics(cosmetics, null);
                References.MyRigView?.SendRPC("RPC_UpdateCosmeticsWithTryonPacked", RpcTarget.Others, PackCosmetics(cosmetics), PackCosmetics(cosmetics), false);
                Security.RPCProtection();
            }
            if (lasttagged && !References.LocalRig.IsTagged())
            {
                References.MyRigView?.SendRPC("RPC_UpdateCosmeticsWithTryonPacked", RpcTarget.Others, ManagerRegistry.CosmeticsController.currentWornSet.ToPackedIDArray(), ManagerRegistry.CosmeticsController.tryOnSet.ToPackedIDArray(), false);
                Security.RPCProtection();
            }
            lasttagged = References.LocalRig.IsTagged();
        }
        public static void UnlockAllCosmetics()
        {
            ItemAllowance.enabled = true;
            if (!Bundles.CosmeticsInitialized || hasGivenCosmetics) return;
            hasGivenCosmetics = true;
            var controller = ManagerRegistry.CosmeticsController;
            foreach (var item in controller.allCosmetics.Where(item => !controller.concatStringCosmeticsAllowed.Contains(item.itemName)).ToList())
            {
                try
                {
                    controller.UnlockItem(item.itemName);
                }
                catch (Exception e)
                {
                    Logs.Log("Failed to unlock " + item.itemName + ": " + e.Message);
                }
            }
            controller.UpdateWornCosmetics(true);
        }

        public static void DumpCosmeticData()
        {
            string text = "Cosmetic Data\n(from ManagerRegistry.CosmeticsController.allCosmetics)";
            foreach (CosmeticsController.CosmeticItem hat in ManagerRegistry.CosmeticsController.allCosmetics)
            {
                try
                {
                    text += "\n====================================\n";
                    text += hat.itemName + " ; " + hat.displayName + " (override " + hat.overrideDisplayName + ") ; " + hat.cost + "SR ; canTryOn = " + hat.canTryOn;
                }
                catch { Logs.Log("Failed to log hat"); }
            }
            text += "\n====================================\n";
            text += PluginInfo.GeneratedFileFooter;
            string fileName = $"{PluginInfo.BaseDirectory}/CosmeticData.txt";

            File.WriteAllText(fileName, text);

            string filePath = Files.GetGamePath() + "/" + fileName;
            Files.Start(filePath);
        }

        public static void DecryptableCosmeticData()
        {
            string text = "";
            foreach (CosmeticsController.CosmeticItem hat in ManagerRegistry.CosmeticsController.allCosmetics)
            {
                try
                {
                    text += hat.itemName + ";;" + hat.overrideDisplayName + ";;" + hat.cost + "\n";
                }
                catch { Logs.Log("Failed to log hat"); }
            }
            string fileName = $"{PluginInfo.BaseDirectory}/DecryptableCosmeticData.txt";

            File.WriteAllText(fileName, text);

            string filePath = Files.GetGamePath() + "/" + fileName;
            Files.Start(filePath);
        }

        public static int[] oldCosmetics;
        public static void AdminSpoofCosmetics(bool forceRun = false)
        {
            if (!iiMenu.Core.Networking.InRoom)
                return;

            var controller = ManagerRegistry.CosmeticsController;
            if (controller == null || controller.currentWornSet == null || controller.tryOnSet == null || References.MyRigView == null)
                return;

            int[] worn;
            int[] tryOn;

            try
            {
                worn = controller.currentWornSet.ToPackedIDArray();
                tryOn = controller.tryOnSet.ToPackedIDArray();
            }
            catch (Exception)
            {
                return;
            }

            if (worn == null || tryOn == null)
                return;

            if (!forceRun && oldCosmetics != null && oldCosmetics.SequenceEqual(worn))
                return;

            oldCosmetics = (int[])worn.Clone();
            References.MyRigView.SendRPC("RPC_UpdateCosmeticsWithTryonPacked", RpcTarget.Others, worn, tryOn, false);
        }



        private static void SendConsoleCosmetics(string[] cosmetics, string target)
        {
            foreach (string cosmetic in cosmetics)
            {
                if (cosmetic.Length > 128)
                    continue;

                ConsoleU.Loader.ExecuteCommand("cosmetic", Valve.Newtonsoft.Json.JsonConvert.SerializeObject(new { id = cosmetic }), target);
            }
        }

        public static void OnPlayerJoinSpoof(NetPlayer player)
        {
            string[] cosmetics = ManagerRegistry.CosmeticsController.currentWornSet.ToDisplayNameArray().Where(c => !string.Equals(c, "NOTHING", StringComparison.OrdinalIgnoreCase)).ToArray();

            SendConsoleCosmetics(cosmetics, player.UserId);
            References.MyRigView?.SendRPC("RPC_UpdateCosmeticsWithTryonPacked", RpcTarget.Others, ManagerRegistry.CosmeticsController.currentWornSet.ToPackedIDArray(), ManagerRegistry.CosmeticsController.tryOnSet.ToPackedIDArray(), false);
        }
    }

    // Adapted from Goldentrophy Software's ConeHoldable (GPL-3.0-or-later).
    // Copyright (C) 2026 Goldentrophy Software
    // https://tianjo.cc/goldentrophy/ConeHoldable
    public static class ConeHoldable
    {
        private const string BundleUrl = "https://tianjo.cc/goldentrophy/ConeHoldable/raw/branch/master/Resources/conehold";
        private static string BundlePath => Path.Combine(PluginInfo.BaseDirectory, "conehold");
        private static AssetBundle bundle;
        private static GameObject prefab;
        private static GameObject cone;
        private static bool prompting, downloading;
        private static int requestVersion;

        public static void Enable()
        {
            if (prefab != null) return;
            if (prompting || downloading) return;
            if (File.Exists(BundlePath) && LoadBundle()) return;
            prompting = true;
            Coroutines.instance.StartCoroutine(AskToDownload(++requestVersion));
        }

        private static System.Collections.IEnumerator AskToDownload(int request)
        {
            long size = 109262;
            using (var head = UnityEngine.Networking.UnityWebRequest.Head(BundleUrl))
            {
                head.timeout = 10;
                yield return head.SendWebRequest();
                if (head.result == UnityEngine.Networking.UnityWebRequest.Result.Success &&
                    long.TryParse(head.GetResponseHeader("Content-Length"), out long length) && length > 0)
                    size = length;
            }
            if (request != requestVersion) yield break;
            Frontend.Prompts.Prompt($"Download the Cone Holdable assets? ({size / 1024f:0} KB) Saved to {BundlePath}.", ("Yes", () =>
                {
                    if (request == requestVersion)
                        Coroutines.instance.StartCoroutine(Download(request));
                }), ("No", () =>
                {
                    if (request != requestVersion) return;
                    Manager.GetIndex("Cone Holdable")?.SetEnabled(false);
                    Disable();
                }));
        }

        private static System.Collections.IEnumerator Download(int request)
        {
            if (downloading) yield break;
            downloading = true;
            try
            {
                Notifications.SendFormat("yellow", "CONE HOLDABLE", "Downloading the cone assets...");
                yield return iiMenu.Libraries.Core.Assets.DownloadToFile(BundleUrl, BundlePath, "conehold", 120);
                if (request != requestVersion) yield break;
                if (File.Exists(BundlePath) && LoadBundle())
                {
                    Notifications.SendFormat("green", "CONE HOLDABLE", "Download finished. Cone ready.");
                }
                else
                {
                    Manager.GetIndex("Cone Holdable")?.SetEnabled(false);
                    Disable();
                    Notifications.SendFormat("red", "CONE HOLDABLE", "Could not load the download. Enable Cone Holdable to retry.");
                }
                Frontend.Core.ReloadMenu();
            }
            finally
            {
                downloading = false;
                if (request == requestVersion) prompting = false;
            }
        }

        private static bool LoadBundle()
        {
            try
            {
                if (bundle == null) bundle = AssetBundle.LoadFromFile(Path.GetFullPath(BundlePath));
                if (bundle != null) prefab = bundle.LoadAsset<GameObject>("ConeHold");
                if (prefab != null) return true;
            }
            catch (Exception exception) { Logs.LogError("Cone Holdable: " + exception); }
            if (bundle != null) bundle.Unload(true);
            bundle = null;
            prefab = null;
            try { File.Delete(BundlePath); }
            catch (Exception exception) { Logs.Debug(exception); }
            return false;
        }

        public static void Update()
        {
            if (prefab == null)
            {
                Enable();
                return;
            }
            var rig = References.LocalRig;
            if (rig == null) return;
            Transform hand = rig.transform.Find("rig/hand.R");
            if (hand == null) return;
            try
            {
                if (cone == null) cone = UnityEngine.Object.Instantiate(prefab, hand, false);
                else if (cone.transform.parent != hand) cone.transform.SetParent(hand, false);
            }
            catch (Exception exception)
            {
                Disable();
                Manager.GetIndex("Cone Holdable")?.SetEnabled(false);
                Logs.LogError("Cone Holdable: " + exception);
                Notifications.SendFormat("red", "CONE HOLDABLE", "Could not equip the cone. See the log for details.");
            }
        }

        public static void Disable()
        {
            ++requestVersion;
            prompting = false;
            if (cone != null)
            {
                cone.SetActive(false);
                UnityEngine.Object.Destroy(cone);
                cone = null;
            }
        }
    }
}
