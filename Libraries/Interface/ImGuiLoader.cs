/*
 * ii's Stupid Menu  Libraries/Interface/ImGuiLoader.cs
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

using iiMenu.Core;
using iiMenu.Libraries.Core;
using iiMenu.Modules;
using System;
using System.Collections;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using UnityEngine;
using UnityEngine.Networking;
using static iiMenu.Frontend.Prompts;
using static iiMenu.Frontend.Settings;

namespace iiMenu.Libraries.Interface
{
    // Dear ImGui is never shipped with the menu: the pinned ImGui.NET package is downloaded from nuget.org on first use,
    // checked against a SHA-256, and only its managed DLL and cimgui.dll are extracted next to the menu.
    public static class ImGuiLoader
    {
        private const string PackageUrl = "https://www.nuget.org/api/v2/package/ImGui.NET/1.91.6.1";
        private const string PackageSha256 = "57d4056932835b9a9cb517bfbe8579bcc5106551347f63ad7123cdef470b2a82";
        private const string ManagedEntry = "lib/netstandard2.0/ImGui.NET.dll";
        private const string NativeEntry = "runtimes/win-x64/native/cimgui.dll";

        public static bool Loaded { get; private set; }

        private static bool downloading;
        private static Assembly managedAssembly;

        private static string Directory =>
            Path.Combine(Files.GetGamePath(), PluginInfo.BaseDirectory, "ImGui");

        private static string ManagedPath => Path.Combine(Directory, "ImGui.NET.dll");
        private static string NativePath => Path.Combine(Directory, "cimgui.dll");

        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibraryW(string path);

        public static void Enable()
        {
            if (Loaded || TryLoad())
            {
                Activate();
                return;
            }

            if (downloading)
                return;

            Prompt("This mod needs Dear ImGui (ImGui.NET and cimgui, 4.4mb from nuget.org). Would you like to automatically download it?", ("Yes", () =>
            {
                downloading = true;
                Coroutines.instance.StartCoroutine(Download(success =>
                {
                    downloading = false;
                    if (success && TryLoad())
                        Activate();
                    else
                        Cancel();
                }));
            }), ("No", Cancel));
        }

        public static void Disable()
        {
            imGuiMenu = false;

            if (Manager.GetIndex("Click GUI")?.enabled != true)
                clickGUI = false;

            Frontend.Core.ReloadMenu();
        }

        private static void Cancel()
        {
            if (Manager.GetIndex("ImGui Menu").enabled)
                Manager.Toggle("ImGui Menu");
        }

        private static void Activate()
        {
            if (Manager.GetIndex("Click GUI").enabled)
                Manager.Toggle("Click GUI");

            if (Manager.GetIndex("Xbox Guide Menu").enabled)
                Manager.Toggle("Xbox Guide Menu");

            if (Manager.GetIndex("Dropdown Menu").enabled)
                Manager.Toggle("Dropdown Menu");

            if (Manager.GetIndex("LMAOBOX UI")?.enabled == true)
                Manager.Toggle("LMAOBOX UI");

            imGuiMenu = true;
            clickGUI = true;
            Frontend.Core.ReloadMenu();
        }

        public static GameObject CreateMenuObject() =>
            new GameObject("iiMenu_ImGui").AddComponent<ImGuiRenderer>().gameObject;

        private static bool TryLoad()
        {
            if (!File.Exists(ManagedPath) || !File.Exists(NativePath))
                return false;

            try
            {
                if (managedAssembly == null)
                {
                    managedAssembly = Assembly.LoadFrom(ManagedPath);
                    AppDomain.CurrentDomain.AssemblyResolve += (_, args) =>
                    {
                        string requested = new AssemblyName(args.Name).Name;
                        if (requested == "ImGui.NET")
                            return managedAssembly;

                        return requested == "System.Numerics.Vectors" ? Assembly.Load("System.Numerics") : null;
                    };
                }

                if (LoadLibraryW(NativePath) == IntPtr.Zero)
                    throw new DllNotFoundException($"cimgui.dll failed to load (error {Marshal.GetLastWin32Error()})");

                Loaded = Probe();
            }
            catch (Exception e)
            {
                Logs.LogError($"Could not load ImGui: {e}");
                Notifications.SendFormat("red", "ERROR", "Could not load ImGui. Delete the ImGui folder next to the menu to download it again.");
                Loaded = false;
            }

            return Loaded;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool Probe() =>
            !string.IsNullOrEmpty(ImGuiNET.ImGui.GetVersion());

        private static IEnumerator Download(Action<bool> done)
        {
            using UnityWebRequest request = UnityWebRequest.Get(PackageUrl);
            request.timeout = 120;
            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                Notifications.SendFormat("red", "ERROR", $"Could not download ImGui: {(string.IsNullOrEmpty(request.error) ? "Unknown error" : request.error)}");
                done(false);
                yield break;
            }

            done(Extract(request.downloadHandler.data));
        }

        private static bool Extract(byte[] package)
        {
            try
            {
                using SHA256 sha = SHA256.Create();
                string hash = BitConverter.ToString(sha.ComputeHash(package)).Replace("-", "");
                if (!string.Equals(hash, PackageSha256, StringComparison.OrdinalIgnoreCase))
                {
                    Notifications.SendFormat("red", "ERROR", "The downloaded ImGui package did not match the expected checksum, so it was discarded.");
                    return false;
                }

                System.IO.Directory.CreateDirectory(Directory);

                using ZipArchive zip = new ZipArchive(new MemoryStream(package), ZipArchiveMode.Read);
                ExtractEntry(zip, ManagedEntry, ManagedPath);
                ExtractEntry(zip, NativeEntry, NativePath);

                Notifications.SendFormat("green", "SUCCESS", "Successfully downloaded ImGui.");
                return true;
            }
            catch (Exception e)
            {
                Logs.LogError($"Could not extract ImGui: {e}");
                Notifications.SendFormat("red", "ERROR", "Could not extract the downloaded ImGui package.");
                return false;
            }
        }

        private static void ExtractEntry(ZipArchive zip, string entryName, string destination)
        {
            ZipArchiveEntry entry = zip.GetEntry(entryName) ?? throw new FileNotFoundException(entryName);

            using Stream source = entry.Open();
            using FileStream target = File.Create(destination);
            source.CopyTo(target);
        }
    }
}
