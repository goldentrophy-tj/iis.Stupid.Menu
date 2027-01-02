/*
 * ii's Stupid Menu  Modules/Classes/Stream/StreamChat.cs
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
using iiMenu.Libraries.Interface;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TMPro;
using UnityEngine;
using static iiMenu.Frontend.Keyboard;
using static iiMenu.Frontend.Prompts;

namespace iiMenu.Modules.Classes.Stream
{
    public static class StreamChat
    {
        private static readonly string ChannelsPath = $"{PluginInfo.BaseDirectory}/iiMenu_StreamChat.txt";

        public static int Place = HeadsetPanel.Front;
        public static float Size = 1f;
        public static float Opacity = 0.6f;
        public static float TextSize = 32f;
        public static bool OnDesktop;

        private static readonly List<StreamChatClient.Message> shown = new List<StreamChatClient.Message>();
        private static readonly StringBuilder builder = new StringBuilder();
        private static string twitch, youTube;
        private static StreamChatClient client;
        private static HeadsetPanel panel;
        private static TextMeshProUGUI label;
        private static int drawn = -1;
        private static float nextDraw;
        private static Action<StreamChatClient.Message> listener;
        private static bool panelOn;

        private static void LoadChannels()
        {
            if (twitch != null) return;
            twitch = youTube = "";
            try
            {
                if (!File.Exists(ChannelsPath)) return;
                string[] lines = File.ReadAllLines(ChannelsPath);
                twitch = lines.Length > 0 && StreamChatClient.TwitchName(lines[0]) != null ? lines[0].Trim() : "";
                youTube = lines.Length > 1 && StreamChatClient.YouTubePath(lines[1]) != null ? lines[1].Trim() : "";
            }
            catch (IOException e) { Logs.LogError($"Could not read the stream chat channels: {e.Message}"); }
        }

        public static void AskTwitch()
        {
            LoadChannels();
            Prompt($"What Twitch channel do you want to read? Leave it empty for none. Currently {(twitch.Length > 0 ? twitch : "none")}", true, ("Done", () => SetChannel(true, keyboardInput)), ("Cancel", null));
        }

        public static void AskYouTube()
        {
            LoadChannels();
            Prompt($"What YouTube channel or live video link do you want to read? Leave it empty for none. Currently {(youTube.Length > 0 ? $"<noparse>{youTube.Replace("<", "")}</noparse>" : "none")}", true, ("Done", () => SetChannel(false, keyboardInput)), ("Cancel", null));
        }

        private static void SetChannel(bool isTwitch, string input)
        {
            input = (input ?? "").Trim();
            if (input.Length > 0 && (isTwitch ? StreamChatClient.TwitchName(input) : StreamChatClient.YouTubePath(input)) == null)
            {
                Notifications.SendFormat("red", "STREAM CHAT", $"That is not a {(isTwitch ? "Twitch" : "YouTube")} channel.");
                return;
            }

            if (isTwitch) twitch = input.Length > 0 ? StreamChatClient.TwitchName(input) : "";
            else youTube = input;

            try { File.WriteAllLines(ChannelsPath, new[] { twitch, youTube }); }
            catch (IOException e) { Logs.LogError($"Could not save the stream chat channels: {e.Message}"); }

            if (client != null) Connect();
        }

        private static void Connect()
        {
            client?.Stop();
            client = new StreamChatClient { Heard = message => listener?.Invoke(message) };
            client.Start(StreamChatClient.TwitchName(twitch), StreamChatClient.YouTubePath(youTube));
            drawn = -1;
        }

        /// <summary>Gives every new chat message to a mod, from another thread, with or without the panel. Null stops it.</summary>
        public static void Listen(Action<StreamChatClient.Message> heard)
        {
            listener = heard;
            if (heard == null && !panelOn) Stop();
        }

        /// <summary>Why no chat comes in, or null.</summary>
        public static string Problem
        {
            get
            {
                if (client == null || twitch.Length + youTube.Length == 0) return "No chat channel is set.";
                string problem = twitch.Length > 0 ? client.Status(StreamChatClient.Source.Twitch) : null;
                if (problem != null) return $"Twitch: {problem}";
                problem = youTube.Length > 0 ? client.Status(StreamChatClient.Source.YouTube) : null;
                return problem != null ? $"YouTube: {problem}" : null;
            }
        }

        public static void Keep()
        {
            if (client == null)
            {
                LoadChannels();
                Connect();
                if (twitch.Length + youTube.Length == 0)
                    Notifications.SendFormat("yellow", "STREAM CHAT", "Set a channel with Twitch Chat Channel or YouTube Chat Channel in the visual settings.");
            }

            string notice = client.NextNotice();
            if (notice != null)
                Notifications.SendFormat("yellow", "STREAM CHAT", notice, 6000);
        }

        public static void Update()
        {
            if (References.MainCamera == null) return;
            panelOn = true;
            Keep();

            if (panel == null || !panel.Alive)
            {
                panel = new HeadsetPanel("iiMenu_StreamChat", new Vector2(760f, 900f), new Vector2(-0.5f, -0.15f));
                label = panel.AddText(TextAlignmentOptions.BottomLeft, true);
                drawn = -1;
            }

            panel.Update(Place, Size, Opacity, HeadsetPanel.InHeadset && !OnDesktop);

            int version = client.Version;
            if (version == drawn || Time.unscaledTime < nextDraw) return;
            drawn = version;
            nextDraw = Time.unscaledTime + 0.25f;
            Draw();
        }

        private static void Draw()
        {
            HeadsetPanel.StyleText(label);
            label.fontSize = TextSize;

            bool both = twitch.Length > 0 && youTube.Length > 0;
            client.CopyTo(shown, 40);
            builder.Clear();
            foreach (StreamChatClient.Message message in shown)
                builder.Append(StreamChatClient.Format(message, both)).Append('\n');

            if (twitch.Length + youTube.Length == 0)
                builder.Append("<color=#A0A0A0>No channel is set.</color>\n");
            AppendStatus(StreamChatClient.Source.Twitch);
            AppendStatus(StreamChatClient.Source.YouTube);
            if (builder.Length == 0)
                builder.Append("<color=#A0A0A0>Connected. No messages yet.</color>");

            string text = builder.ToString().TrimEnd('\n');
            label.text = lowercaseMode ? text.ToLower() : uppercaseMode ? text.ToUpper() : text;
        }

        private static void AppendStatus(StreamChatClient.Source source)
        {
            string status = client.Status(source);
            if (status != null)
                builder.Append("<color=#FFC857>").Append(source).Append(": ").Append(StreamChatClient.Escape(status)).Append("</color>\n");
        }

        public static void Redraw() => drawn = -1;

        public static void MoveHere() => panel?.ToFront();

        private static void Stop()
        {
            client?.Stop();
            client = null;
        }

        public static void Disable()
        {
            panelOn = false;
            if (listener == null) Stop();
            panel?.Destroy();
            panel = null;
            label = null;
            shown.Clear();
        }
    }
}
