/*
 * ii's Stupid Menu  Libraries/Core/Files.cs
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
using Valve.Newtonsoft.Json;
using Valve.Newtonsoft.Json.Serialization;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using UnityEngine;

namespace iiMenu.Libraries.Core
{
    public static class Files
    {
        private class FieldResolver : DefaultContractResolver
        {
            protected override List<MemberInfo> GetSerializableMembers(Type type) =>
                type.GetFields(BindingFlags.Instance | BindingFlags.Public).ToList<MemberInfo>();
        }

        private static readonly JsonSerializerSettings fields = new JsonSerializerSettings { ContractResolver = new FieldResolver() };

        /// <summary>For objects made of other objects. JsonUtility leaves those out when the class comes from a plugin.</summary>
        public static string ToJson(object value) => JsonConvert.SerializeObject(value, fields);

        public static T FromJson<T>(string json) => JsonConvert.DeserializeObject<T>(json, fields);

        public static string GetFileExtension(string fileName)
        {
            if (string.IsNullOrEmpty(fileName))
                return string.Empty;

            var cleanName = fileName.Split('?')[0];
            return Path.GetExtension(cleanName).TrimStart('.').ToLowerInvariant();
        }

        public static string RemoveLastDirectory(string directory) =>
            string.IsNullOrEmpty(directory) || directory.LastIndexOf('/') <= 0
                ? string.Empty
                : directory[..directory.LastIndexOf('/')];

        public static string RemoveFileExtension(string file)
        {
            if (string.IsNullOrEmpty(file))
                return string.Empty;

            int index = 0;
            string output = "";
            string[] split = file.Split(".");
            foreach (string data in split)
            {
                index++;
                if (index == split.Length) continue;
                if (index > 1)
                    output += ".";

                output += data;
            }
            return output;
        }

        public static string GetFullPath(Transform transform)
        {
            if (transform == null)
                return string.Empty;

            string path = "";
            while (transform.parent != null)
            {
                transform = transform.parent;
                path = path == "" ? transform.name : transform.name + "/" + path;
            }
            return path;
        }

        public static string GetGamePath() =>
            AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;

        public static string SanitizeFileName(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
                return "file";

            input = input.Trim();
            char[] illegalChars = Path.GetInvalidFileNameChars();
            input = illegalChars.Aggregate(input, (current, c) => current.Replace(c, '_'));

            input = input.Replace("../", "")
                         .Replace("..\\", "")
                         .Replace("./", "")
                         .Replace(".\\", "");

            input = input.Replace(":", "")
                         .Replace("\\", "")
                         .Replace("/", "");

            if (input.Length > 64)
                input = input[..64];

            if (string.IsNullOrWhiteSpace(input))
                input = "file";

            return input;
        }

        public static Process Start(string fileName, string arguments = null) =>
            Start(arguments == null ? new ProcessStartInfo(fileName) : new ProcessStartInfo(fileName, arguments));

        public static Process Start(ProcessStartInfo startInfo) =>
            Process.Start(startInfo);

        [DllImport("kernel32.dll")]
        private static extern IntPtr CreateJobObject(IntPtr attributes, string name);

        [DllImport("kernel32.dll")]
        private static extern bool SetInformationJobObject(IntPtr job, int infoClass, byte[] info, int length);

        [DllImport("kernel32.dll")]
        private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);

        private static IntPtr childJob;

        // Ending the game's task runs no cleanup code, so Windows has to close the helper programs for us
        public static void CloseWithGame(Process process)
        {
            try
            {
                if (childJob == IntPtr.Zero)
                {
                    // JOBOBJECT_EXTENDED_LIMIT_INFORMATION with only the kill on close flag set
                    byte[] info = new byte[IntPtr.Size == 8 ? 144 : 112];
                    BitConverter.GetBytes(0x2000).CopyTo(info, 16);

                    childJob = CreateJobObject(IntPtr.Zero, null);
                    SetInformationJobObject(childJob, 9, info, info.Length);
                }

                if (!AssignProcessToJobObject(childJob, process.Handle))
                    Logs.LogWarning("A helper program could not be tied to the game and may outlive it");
            }
            catch (Exception e)
            {
                Logs.LogWarning("Could not tie a helper program to the game: " + e.Message);
            }
        }

        public static void OpenURL(string url) =>
            Application.OpenURL(url);
    }
}
