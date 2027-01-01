/*
 * ii's Stupid Menu  Patches/Netcode/PlayFabCaching.cs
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

using HarmonyLib;
using iiMenu.Libraries.Networking;
using PlayFab;
using PlayFab.ClientModels;
using System;

namespace iiMenu.Patches.Netcode
{
    public class PlayFabCaching
    {
        [HarmonyPatch(typeof(PlayFabClientAPI), nameof(PlayFabClientAPI.GetUserInventory))]
        public class Inventory
        {
            public static void Prefix(ref Action<GetUserInventoryResult> resultCallback)
            {
                Action<GetUserInventoryResult> original = resultCallback;
                resultCallback = result =>
                {
                    PlayFabCache.SaveInventory(result);
                    original?.Invoke(result);
                };
            }
        }

        [HarmonyPatch(typeof(PlayFabClientAPI), nameof(PlayFabClientAPI.GetCatalogItems))]
        public class Catalog
        {
            public static void Prefix(GetCatalogItemsRequest request, ref Action<GetCatalogItemsResult> resultCallback)
            {
                Action<GetCatalogItemsResult> original = resultCallback;
                resultCallback = result =>
                {
                    PlayFabCache.SaveCatalog(request?.CatalogVersion, result);
                    original?.Invoke(result);
                };
            }
        }
    }
}
