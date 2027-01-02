/*
 * ii's Stupid Menu  Modules/Classes/Stream/Teleprompter.cs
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
using iiMenu.Libraries.Interface;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using static iiMenu.Frontend.Settings;
using static iiMenu.Libraries.Controls.Controllers;

namespace iiMenu.Modules.Classes.Stream
{
    public static class Teleprompter
    {
        private static readonly string Folder = $"{PluginInfo.BaseDirectory}/Teleprompter";
        private const string NoScripts = "None";
        private const int MaxCharacters = 100000;
        private const int BlockCharacters = 1200;
        private const float LineHeight = 1.25f;
        private const string Example = "Welcome to the teleprompter.\n\n" +
            "Only you can see this text. It is not on your computer screen, so your recording stays clean.\n\n" +
            "Every text file in the Teleprompter folder is a script. Use Open Teleprompter Folder to add your own, and Change Teleprompter Script to pick one.\n\n" +
            "With the default controls, click the left joystick to start or pause.\n\n" +
            "Push it up to step back, down to step forward, left to go slower and right to go faster.\n\n" +
            "That is all. Good luck with your video.";

        public static int Place = HeadsetPanel.Front;
        public static float Size = 1f;
        public static float Opacity = 0.5f;
        public static float TextSize = 48f;
        public static int Speed = 5;
        public static int Joystick = 1;

        private static readonly List<TextMeshProUGUI> blocks = new List<TextMeshProUGUI>();
        private static string[] names;
        private static float nextScan;
        private static string script;
        private static string shownScript;
        private static Task<string> loading;
        private static HeadsetPanel panel;
        private static float offset, length, laidOutSize;
        private static bool playing, stickHeld, clickHeld;
        private static float nextRepeat;

        public static string[] ScriptNames()
        {
            if (names != null && Time.realtimeSinceStartup < nextScan) return names;
            nextScan = Time.realtimeSinceStartup + 3f;
            try
            {
                names = Directory.Exists(Folder) ? Directory.GetFiles(Folder, "*.txt").Select(Path.GetFileNameWithoutExtension).OrderBy(name => name, StringComparer.OrdinalIgnoreCase).ToArray() : Array.Empty<string>();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { names = Array.Empty<string>(); }
            if (names.Length == 0) names = new[] { NoScripts };
            return names;
        }

        public static void SetScript(int index)
        {
            string[] list = ScriptNames();
            script = index >= 0 && index < list.Length ? list[index] : null;
        }

        private static void CreateFolder()
        {
            if (Directory.Exists(Folder)) return;
            Directory.CreateDirectory(Folder);
            File.WriteAllText($"{Folder}/Example.txt", Example);
            nextScan = 0f;
        }

        public static void OpenFolder()
        {
            CreateFolder();
            Files.Start(Files.GetGamePath() + $"/{Folder}");
        }

        public static void Enable()
        {
            try { CreateFolder(); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Logs.LogError($"Teleprompter: could not create its folder: {e.Message}"); }

            shownScript = null;
            playing = false;
            if (!HeadsetPanel.InHeadset)
                Notifications.SendFormat("yellow", "TELEPROMPTER", "The teleprompter only shows inside a VR headset.");
        }

        public static void Update()
        {
            if (References.MainCamera == null) return;
            if (panel == null || !panel.Alive)
            {
                blocks.Clear();
                panel = new HeadsetPanel("iiMenu_Teleprompter", new Vector2(1000f, 560f), new Vector2(0f, -0.12f));
                shownScript = null;
            }

            if (script == null || script == NoScripts)
                SetScript(0);
            if (script != shownScript)
            {
                shownScript = script;
                string path = $"{Folder}/{script}.txt";
                loading = Task.Run(() => Read(path));
            }
            if (loading is { IsCompleted: true })
            {
                Build(loading.IsFaulted ? "The script could not be read." : loading.Result);
                loading = null;
            }

            panel.Update(Place, Size, Opacity, true);
            ReadJoystick();

            if (laidOutSize != TextSize) Layout();
            if (playing)
            {
                offset += Speed * 0.07f * TextSize * LineHeight * Time.unscaledDeltaTime;
                if (offset >= length)
                {
                    offset = length;
                    playing = false;
                }
            }
            Scroll();
        }

        private static string Read(string path)
        {
            if (!File.Exists(path)) return "Put a text file in the Teleprompter folder.";
            using StreamReader reader = new StreamReader(path);
            char[] buffer = new char[MaxCharacters];
            int count = reader.ReadBlock(buffer, 0, buffer.Length);
            return new string(buffer, 0, count).Replace("\r\n", "\n").Replace('\r', '\n').Replace("\0", "");
        }

        // One text mesh only fits about sixteen thousand characters, and only the blocks on screen have to be drawn
        public static List<string> Split(string text, int limit)
        {
            List<string> parts = new List<string>();
            int at = 0;
            while (at < text.Length)
            {
                int end = Math.Min(at + limit, text.Length);
                if (end < text.Length)
                {
                    int cut = text.LastIndexOf('\n', end - 1, end - at);
                    if (cut <= at) cut = text.LastIndexOf(". ", end - 1, end - at, StringComparison.Ordinal);
                    if (cut <= at) cut = text.LastIndexOf(' ', end - 1, end - at);
                    if (cut > at) end = cut + 1;
                }
                string part = text.Substring(at, end - at);
                parts.Add(part.EndsWith("\n") ? part.Substring(0, part.Length - 1) : part);
                at = end;
            }
            return parts;
        }

        private static void Build(string text)
        {
            foreach (TextMeshProUGUI block in blocks)
                if (block != null) UnityEngine.Object.Destroy(block.gameObject);
            blocks.Clear();

            foreach (string part in Split(text, BlockCharacters))
            {
                TextMeshProUGUI block = panel.AddText(TextAlignmentOptions.TopLeft, false);
                block.text = part;
                blocks.Add(block);
            }
            offset = 0f;
            playing = false;
            Layout();
        }

        private static void Layout()
        {
            laidOutSize = TextSize;
            float progress = length > 0f ? offset / length : 0f;
            float width = panel.view.rect.width;
            float top = 0f;
            foreach (TextMeshProUGUI block in blocks)
            {
                HeadsetPanel.StyleText(block);
                block.fontSize = TextSize;
                float height = Mathf.Max(TextSize * LineHeight, block.GetPreferredValues(block.text, width, 0f).y);
                RectTransform rect = block.rectTransform;
                rect.anchorMin = new Vector2(0f, 1f);
                rect.anchorMax = Vector2.one;
                rect.pivot = new Vector2(0.5f, 1f);
                rect.sizeDelta = new Vector2(0f, height);
                rect.anchoredPosition = new Vector2(0f, -top);
                top += height;
            }
            length = top;
            offset = progress * length;
        }

        // The line being read is kept near the top third
        private static void Scroll()
        {
            float window = panel.view.rect.height;
            float shift = offset - window * 0.3f;
            float top = 0f;
            foreach (TextMeshProUGUI block in blocks)
            {
                RectTransform rect = block.rectTransform;
                float height = rect.sizeDelta.y;
                float position = shift - top;
                bool visible = position > -window && position < height;
                if (block.gameObject.activeSelf != visible) block.gameObject.SetActive(visible);
                if (visible) rect.anchoredPosition = new Vector2(0f, position);
                top += height;
            }
        }

        private static void ReadJoystick()
        {
            if (Joystick == 0 || menu != null)
            {
                clickHeld = stickHeld = true;
                return;
            }

            bool click = Joystick == 1 ? leftJoystickClick : rightJoystickClick;
            if (click && !clickHeld) TogglePlay();
            clickHeld = click;

            Vector2 stick = Joystick == 1 ? leftJoystick : rightJoystick;
            bool pushed = stick.sqrMagnitude > 0.5f;
            if (!pushed)
            {
                if (stick.sqrMagnitude < 0.2f) stickHeld = false;
                return;
            }
            if (stickHeld && Time.unscaledTime < nextRepeat) return;
            nextRepeat = Time.unscaledTime + (stickHeld ? 0.25f : 0.5f);
            stickHeld = true;

            if (Mathf.Abs(stick.y) > Mathf.Abs(stick.x)) Step(stick.y > 0f ? -2 : 2);
            else Manager.GetIndex("Change Teleprompter Speed")?.setSlider(Mathf.Clamp(Speed + (stick.x > 0f ? 1 : -1), 1, 20));
        }

        public static void TogglePlay()
        {
            if (!playing && offset >= length) offset = 0f;
            playing = !playing && length > 0f;
        }

        public static void Restart() => offset = 0f;

        public static void Step(int lines) => offset = Mathf.Clamp(offset + lines * TextSize * LineHeight, 0f, length);

        public static void MoveHere() => panel?.ToFront();

        public static void Disable()
        {
            panel?.Destroy();
            panel = null;
            blocks.Clear();
            loading = null;
            playing = false;
        }
    }
}
