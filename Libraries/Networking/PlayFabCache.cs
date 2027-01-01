/*
 * ii's Stupid Menu  Libraries/Networking/PlayFabCache.cs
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

using iiMenu.Core;
using iiMenu.Libraries.Core;
using PlayFab.ClientModels;
using System;
using System.IO;
using System.Threading.Tasks;
using Valve.Newtonsoft.Json;

namespace iiMenu.Libraries.Networking
{
    public static class PlayFabCache
    {
        public class AccountInfo
        {
            public string PlayFabId;
            public DateTime Created;
            public DateTime Saved;
        }

        private static readonly string Folder = $"{PluginInfo.BaseDirectory}/PlayFabCache";
        private static readonly object fileLock = new object();
        private static readonly JsonSerializerSettings settings = new JsonSerializerSettings { NullValueHandling = NullValueHandling.Ignore };

        // Results are copied field by field because Request can hold the session ticket
        public static void SaveInventory(GetUserInventoryResult result)
        {
            if (result?.Inventory == null)
                return;

            Save("Inventory", new GetUserInventoryResult
            {
                Inventory = result.Inventory,
                VirtualCurrency = result.VirtualCurrency,
                VirtualCurrencyRechargeTimes = result.VirtualCurrencyRechargeTimes
            });

            var authenticator = ManagerRegistry.PlayFabAuthenticator;
            if (authenticator != null)
                Save("Account", new AccountInfo
                {
                    PlayFabId = authenticator.GetPlayFabPlayerId(),
                    Created = authenticator._playFabAccountCreationDateCache,
                    Saved = DateTime.UtcNow
                });
        }

        public static GetUserInventoryResult LoadInventory()
        {
            try
            {
                string path = $"{Folder}/Inventory.json";
                lock (fileLock)
                    return File.Exists(path) ? JsonConvert.DeserializeObject<GetUserInventoryResult>(File.ReadAllText(path)) : null;
            }
            catch (Exception e)
            {
                Logs.LogError($"Failed to load PlayFab Inventory: {e}");
                return null;
            }
        }

        public static void SaveCatalog(string version, GetCatalogItemsResult result)
        {
            if (result?.Catalog != null)
                Save($"Catalog {version}", new GetCatalogItemsResult { Catalog = result.Catalog });
        }

        private static void Save(string name, object data) => Task.Run(() =>
        {
            try
            {
                string json = JsonConvert.SerializeObject(data, settings);
                string path = $"{Folder}/{Files.SanitizeFileName(name)}.json";
                lock (fileLock)
                {
                    Directory.CreateDirectory(Folder);
                    File.WriteAllText(path + ".tmp", json);
                    if (File.Exists(path))
                        File.Replace(path + ".tmp", path, null);
                    else
                        File.Move(path + ".tmp", path);
                }
            }
            catch (Exception e)
            {
                Logs.LogError($"Failed to save PlayFab {name}: {e}");
            }
        });
    }
}
