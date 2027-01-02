/*
 * ii's Stupid Menu  Modules/Classes/Shirts/ShirtPacks.cs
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
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine.Networking;

namespace iiMenu.Modules.Classes.Shirts
{
    /// <summary>The packs GorillaShirts offers in the game, straight from its own repository.</summary>
    public static class ShirtPacks
    {
        [Serializable]
        public sealed class Pack
        {
            public string Title, Author, Description, PackArchiveLink;
            [NonSerialized] public long size;

            public string Folder => Path.Combine(CustomShirts.Folder, ShirtFiles.CleanName(Title));
            public bool Installed => Directory.Exists(Folder) && ShirtFiles.Find(Folder).Count > 0;
        }

        private const string List = "https://raw.githubusercontent.com/developer9998/GorillaShirts/main/Packs/Packs.json";
        private const long LargestDownload = 128L << 20;

        public static readonly List<Pack> All = new List<Pack>();
        public static bool Busy { get; private set; }

        /// <summary>Null when the link doesn't lead to a zip in the repository of GorillaShirts.</summary>
        public static string SafeLink(string link) =>
            Uri.TryCreate(link, UriKind.Absolute, out Uri uri) && uri.Scheme == Uri.UriSchemeHttps && uri.IsDefaultPort && uri.UserInfo.Length == 0 && uri.Host == "github.com"
            && uri.AbsolutePath.StartsWith("/developer9998/GorillaShirts/raw/", StringComparison.Ordinal) && uri.AbsolutePath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) && uri.Query.Length == 0
                ? uri.AbsoluteUri
                : null;

        public static void Refresh(Action<string> done)
        {
            if (Busy)
                return;
            Busy = true;
            Coroutines.instance.StartCoroutine(Fetch(done));
        }

        private static IEnumerator Fetch(Action<string> done)
        {
            string problem = null;
            using (UnityWebRequest request = UnityWebRequest.Get(List))
            {
                request.timeout = 20;
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success)
                    problem = "The list of packs could not be downloaded. Try again later.";
                else
                    try
                    {
                        All.Clear();
                        foreach (Pack pack in Files.FromJson<List<Pack>>(request.downloadHandler.text))
                        {
                            pack.PackArchiveLink = SafeLink(pack.PackArchiveLink);
                            if (pack.PackArchiveLink != null && ShirtFiles.CleanName(pack.Title) != null && All.Count < 50)
                                All.Add(pack);
                        }
                    }
                    catch (Exception exception)
                    {
                        Logs.LogWarning($"Custom Shirts: {exception.Message}");
                        problem = "The list of packs could not be read.";
                    }
            }

            foreach (Pack pack in All)
            {
                using UnityWebRequest request = UnityWebRequest.Head(pack.PackArchiveLink);
                request.timeout = 20;
                yield return request.SendWebRequest();
                if (request.result == UnityWebRequest.Result.Success && long.TryParse(request.GetResponseHeader("Content-Length"), out long size))
                    pack.size = size;
            }
            Busy = false;
            done(problem);
        }

        public static void Download(Pack pack, Action<int, string> done)
        {
            if (Busy)
                return;
            Busy = true;
            Coroutines.instance.StartCoroutine(Get(pack, done));
        }

        private static IEnumerator Get(Pack pack, Action<int, string> done)
        {
            string zip = Path.GetFullPath(Path.Combine(CustomShirts.Folder, "Download.zip"));
            int saved = 0;
            string problem = null;
            if (pack.size <= 0 || pack.size > LargestDownload)
                problem = "The size of the pack is unknown or too big.";
            else
            {
                if (File.Exists(zip))
                    File.Delete(zip);
                yield return Libraries.Core.Assets.DownloadToFile(pack.PackArchiveLink, zip, pack.Title, 600);
                if (!File.Exists(zip) || new FileInfo(zip).Length != pack.size)
                    problem = "The download did not finish. Try again later.";
                else
                {
                    Task<int> unpack = Task.Run(() => ShirtFiles.Unpack(zip, pack.Folder));
                    while (!unpack.IsCompleted)
                        yield return null;
                    if (unpack.IsFaulted)
                        problem = Explain(unpack.Exception.InnerException);
                    else
                        saved = unpack.Result;
                }
                if (File.Exists(zip))
                    File.Delete(zip);
            }
            Busy = false;
            done(saved, problem);
        }

        /// <summary>Only takes away shirt files, so anything else you keep in the folder stays.</summary>
        public static string Remove(Pack pack)
        {
            try
            {
                foreach (string path in ShirtFiles.Find(pack.Folder))
                    File.Delete(path);
                if (Directory.Exists(pack.Folder) && Directory.GetFileSystemEntries(pack.Folder).Length == 0)
                    Directory.Delete(pack.Folder);
                return null;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                return Explain(exception);
            }
        }

        private static string Explain(Exception exception)
        {
            Logs.LogWarning($"Custom Shirts: {exception.Message}");
            return exception is InvalidDataException ? exception.Message + "."
                : exception is IOException || exception is UnauthorizedAccessException ? "Somebody is wearing a shirt of this pack, or the files can't be written. Try again when it's off."
                : "The pack could not be read.";
        }
    }
}
