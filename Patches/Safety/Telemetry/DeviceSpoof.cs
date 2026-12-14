/*
 * ii's Stupid Menu  Patches/Safety/Telemetry/DeviceSpoof.cs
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
using iiMenu.Core;
using PlayFab.ClientModels;
using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace iiMenu.Patches.Safety.Telemetry
{
    /// <summary>
    /// Replaces the real device and hardware fingerprint with a stable fake profile seeded by the
    /// player's Steam account. One Steam account always maps to one device, a different account to a
    /// different device, so a single user cannot appear to swap machines between sessions.
    /// </summary>
    public static class DeviceSpoof
    {
        // When on, the device patches send nothing at all instead of the fake profile.
        public static bool disabled;

        private static readonly object gate = new object();

        private static string seedSource;
        private static string adId;
        private static Dictionary<string, object> profile;

        private static readonly string[] Models =
        {
            "System Product Name (ASUSTeK COMPUTER INC.)",
            "B450M DS3H V2 (Gigabyte Technology Co., Ltd.)",
            "B550M PRO-VDH WIFI (Micro-Star International Co., Ltd.)",
            "MPG B550 GAMING PLUS (Micro-Star International Co., Ltd.)",
            "Z690 AORUS ELITE (Gigabyte Technology Co., Ltd.)",
            "ROG STRIX B450-F GAMING (ASUSTeK COMPUTER INC.)",
            "PRIME B450M-A (ASUSTeK COMPUTER INC.)",
            "X570 AORUS ELITE (Gigabyte Technology Co., Ltd.)"
        };

        private static readonly string[] Systems =
        {
            "Windows 11  (10.0.26100) 64bit",
            "Windows 10  (10.0.19045) 64bit",
            "Windows 11  (10.0.22631) 64bit",
            "Windows 10  (10.0.19044) 64bit",
            "Windows 11  (10.0.26120) 64bit"
        };

        private static readonly string[] Cpus =
        {
            "AMD Ryzen 5 5600X 6-Core Processor",
            "AMD Ryzen 7 5800X 8-Core Processor",
            "AMD Ryzen 5 3600 6-Core Processor",
            "AMD Ryzen 7 3700X 8-Core Processor",
            "Intel(R) Core(TM) i5-10400F CPU @ 2.90GHz",
            "Intel(R) Core(TM) i7-10700K CPU @ 3.80GHz",
            "Intel(R) Core(TM) i7-9700F CPU @ 3.00GHz",
            "Intel(R) Core(TM) i5-9400F CPU @ 2.90GHz"
        };

        private static readonly string[] Gpus =
        {
            "NVIDIA GeForce RTX 3060",
            "NVIDIA GeForce RTX 3070",
            "NVIDIA GeForce RTX 2060",
            "NVIDIA GeForce GTX 1660 SUPER",
            "NVIDIA GeForce GTX 1650",
            "AMD Radeon RX 6600",
            "AMD Radeon RX 580",
            "Intel(R) UHD Graphics 630"
        };

        private static readonly int[] Vram = { 4096, 6144, 8192, 12288 };
        private static readonly int[] Ram = { 8192, 16384, 32768 };
        private static readonly int[] Cores = { 4, 6, 8, 12 };
        private static readonly int[] Freq = { 2900, 3600, 3700, 4200 };

        private static readonly string[] Roots =
        {
            "C:/Program Files (x86)/Steam/steamapps/common/Gorilla Tag",
            "D:/SteamLibrary/steamapps/common/Gorilla Tag",
            "C:/Program Files/Steam/steamapps/common/Gorilla Tag",
            "E:/SteamLibrary/steamapps/common/Gorilla Tag"
        };

        private static readonly string[] Users =
        {
            "Owner", "Admin", "User", "Gamer", "PC", "Home", "Default", "Player"
        };

        public static void Apply(Dictionary<string, object> info)
        {
            if (info == null || info.Count == 0)
                return;

            Dictionary<string, object> fake;
            lock (gate) { Ensure(); fake = profile; }

            foreach (KeyValuePair<string, object> entry in fake)
                if (info.ContainsKey(entry.Key))
                    info[entry.Key] = entry.Value;
        }

        public static void ApplyAdId(AttributeInstallRequest request)
        {
            if (request == null)
                return;

            string id;
            lock (gate) { Ensure(); id = adId; }

            if (request.Adid != null) request.Adid = id;
            if (request.Idfa != null) request.Idfa = id;
        }

        /// <summary>
        /// Rewrites the device fields PlayFab puts inside session/focus events (client_session_start).
        /// </summary>
        public static void ApplySessionPayload(Dictionary<string, object> payload)
        {
            if (payload == null)
                return;

            Dictionary<string, object> fake;
            lock (gate) { Ensure(); fake = profile; }

            if (payload.ContainsKey("DeviceModel")) payload["DeviceModel"] = fake["DeviceModel"];
            if (payload.ContainsKey("OS")) payload["OS"] = fake["OperatingSystem"];
            if (payload.ContainsKey("DeviceType")) payload["DeviceType"] = UnityEngine.DeviceType.Desktop;
        }

        public static string PersistentDataPath
        {
            get
            {
                lock (gate) { Ensure(); return (string)profile["PersistentDataPath"]; }
            }
        }

        public static string AdId
        {
            get
            {
                lock (gate) { Ensure(); return adId; }
            }
        }

        public static string DeviceUniqueId
        {
            get
            {
                lock (gate) { Ensure(); return (string)profile["DeviceUniqueId"]; }
            }
        }

        private static void Ensure()
        {
            string source = CurrentSource();
            if (profile != null && seedSource == source)
                return;

            seedSource = source;
            System.Random rng = new System.Random(SeedFrom(source));

            string root = Pick(rng, Roots);
            string dataPath = root + "/Gorilla Tag_Data";
            string user = Pick(rng, Users);

            profile = new Dictionary<string, object>
            {
                ["DeviceUniqueId"] = Hex(rng, 32),
                ["DeviceModel"] = Pick(rng, Models),
                ["OperatingSystem"] = Pick(rng, Systems),
                ["ProcessorType"] = Pick(rng, Cpus),
                ["GraphicsDeviceName"] = Pick(rng, Gpus),
                ["GraphicsMemorySize"] = (long)Pick(rng, Vram),
                ["SystemMemorySize"] = (long)Pick(rng, Ram),
                ["ProcessorCount"] = (long)Pick(rng, Cores),
                ["ProcessorFrequency"] = (long)Pick(rng, Freq),
                ["GraphicsDeviceId"] = (long)rng.Next(0x1000, 0x2800),
                ["GraphicsShaderLevel"] = 50L,
                ["DataPath"] = dataPath,
                ["PersistentDataPath"] = $"C:/Users/{user}/AppData/LocalLow/Another Axiom/Gorilla Tag",
                ["StreamingAssetsPath"] = dataPath + "/StreamingAssets"
            };

            adId = Hex(rng, 8) + "-" + Hex(rng, 4) + "-" + Hex(rng, 4) + "-" + Hex(rng, 4) + "-" + Hex(rng, 12);
        }

        private static string CurrentSource()
        {
            PlayFabAuthenticator auth = ManagerRegistry.PlayFabAuthenticator;

            if (auth != null)
            {
                if (!string.IsNullOrEmpty(auth.userID))
                    return "steam:" + auth.userID;

                string playFabId = auth.GetPlayFabPlayerId();
                if (!string.IsNullOrEmpty(playFabId))
                    return "playfab:" + playFabId;
            }

            return "device:" + SystemInfo.deviceUniqueIdentifier;
        }

        private static int SeedFrom(string source)
        {
            using SHA256 sha = SHA256.Create();
            byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(source));
            return BitConverter.ToInt32(hash, 0);
        }

        private static string Pick(System.Random rng, string[] pool) => pool[rng.Next(pool.Length)];
        private static int Pick(System.Random rng, int[] pool) => pool[rng.Next(pool.Length)];

        private static string Hex(System.Random rng, int length)
        {
            const string chars = "0123456789abcdef";
            StringBuilder sb = new StringBuilder(length);
            for (int i = 0; i < length; i++)
                sb.Append(chars[rng.Next(chars.Length)]);
            return sb.ToString();
        }
    }
}