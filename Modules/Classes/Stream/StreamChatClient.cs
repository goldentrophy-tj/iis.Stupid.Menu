/*
 * ii's Stupid Menu  Modules/Classes/Stream/StreamChatClient.cs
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

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Net.WebSockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Valve.Newtonsoft.Json;
using Valve.Newtonsoft.Json.Linq;

namespace iiMenu.Modules.Classes.Stream
{
    /// <summary>Reads Twitch and YouTube live chat without an account. Everything here runs off the main thread and uses no Unity API.</summary>
    public sealed class StreamChatClient
    {
        public enum Source { Twitch, YouTube }

        public sealed class Message
        {
            public Source source;
            public string id, userId, name, color, badges, text;
            public bool system;
        }

        public const int MaxMessages = 100;
        private const int MaxText = 500;
        private const int MaxName = 40;
        private const int MaxFrame = 1 << 20;
        private const int MaxPage = 16 << 20;
        private const string Agent = "StreamChat/1.0";

        private static readonly HttpClient http = CreateHttp();

        private readonly LinkedList<Message> messages = new LinkedList<Message>();
        private readonly CancellationTokenSource stop = new CancellationTokenSource();
        private readonly string[] status = new string[2];
        private readonly Queue<string> notices = new Queue<string>();
        private readonly HashSet<string> noticed = new HashSet<string>();
        private int version;
        private bool backlog;

        /// <summary>Gets every chat message that is sent while we watch, off the main thread.</summary>
        public Action<Message> Heard;

        public int Version => Volatile.Read(ref version);

        private static HttpClient CreateHttp()
        {
            HttpClient client = new HttpClient(new HttpClientHandler { UseCookies = false }) { Timeout = TimeSpan.FromSeconds(20), MaxResponseContentBufferSize = MaxPage };
            client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", Agent);
            client.DefaultRequestHeaders.TryAddWithoutValidation("Accept-Language", "en-US,en");
            // Without this answer the site sends the cookie question instead of the page in some countries
            client.DefaultRequestHeaders.TryAddWithoutValidation("Cookie", "SOCS=CAI");
            return client;
        }

        public void Start(string twitch, string youTube)
        {
            if (!string.IsNullOrEmpty(twitch))
                Task.Run(() => Keep(Source.Twitch, token => ReadTwitch(twitch, token)));
            if (!string.IsNullOrEmpty(youTube))
                Task.Run(() => Keep(Source.YouTube, token => ReadYouTube(youTube, token)));
        }

        public void Stop() => stop.Cancel();

        public string Status(Source source)
        {
            lock (messages) return status[(int)source];
        }

        public string NextNotice()
        {
            lock (messages) return notices.Count > 0 ? notices.Dequeue() : null;
        }

        public void CopyTo(List<Message> target, int count)
        {
            target.Clear();
            lock (messages)
            {
                int skip = messages.Count - count;
                foreach (Message message in messages)
                    if (skip-- <= 0)
                        target.Add(message);
            }
        }

        #region Messages

        public void Add(Message message)
        {
            lock (messages)
            {
                if (stop.IsCancellationRequested) return;
                messages.AddLast(message);
                if (messages.Count > MaxMessages)
                    messages.RemoveFirst();
            }
            Interlocked.Increment(ref version);
        }

        private void Remove(Source source, Predicate<Message> match)
        {
            lock (messages)
            {
                LinkedListNode<Message> node = messages.First;
                while (node != null)
                {
                    LinkedListNode<Message> next = node.Next;
                    if (node.Value.source == source && match(node.Value))
                        messages.Remove(node);
                    node = next;
                }
            }
            Interlocked.Increment(ref version);
        }

        private void SetStatus(Source source, string text)
        {
            lock (messages)
            {
                if (status[(int)source] == text) return;
                status[(int)source] = text;
            }
            Interlocked.Increment(ref version);
        }

        private void Notice(string text)
        {
            lock (messages)
                if (noticed.Add(text))
                    notices.Enqueue(text);
        }

        #endregion

        #region Text

        // Pasted walls of accents would cover the rest of the panel, and control characters could turn the text around
        public static string Clean(string text, int limit)
        {
            StringBuilder result = new StringBuilder();
            int marks = 0;
            foreach (char c in text ?? "")
            {
                if (result.Length >= limit) break;

                switch (char.GetUnicodeCategory(c))
                {
                    case UnicodeCategory.Surrogate:
                    case UnicodeCategory.Format:
                    case UnicodeCategory.PrivateUse:
                    case UnicodeCategory.OtherNotAssigned:
                        continue;
                    case UnicodeCategory.Control:
                    case UnicodeCategory.LineSeparator:
                    case UnicodeCategory.ParagraphSeparator:
                        result.Append(' ');
                        continue;
                    case UnicodeCategory.NonSpacingMark:
                    case UnicodeCategory.EnclosingMark:
                        if (++marks > 2 || c >= '\uFE00' && c <= '\uFE0F') continue;
                        break;
                    default:
                        marks = 0;
                        break;
                }
                result.Append(c);
            }
            return result.ToString().Trim();
        }

        // A tag can not start right before another one, so every single opening bracket stays plain text
        public static string Escape(string text) => text.Replace("<", "<noparse><</noparse>");

        private static readonly string[] nameColors = { "FF7F50", "1E90FF", "5FCF80", "FF69B4", "DAA520", "9ACD32", "B58CFF", "40C8C8" };

        public static string NameColor(string color, string name)
        {
            if (color == null || !Regex.IsMatch(color, "^#[0-9a-fA-F]{6}$"))
            {
                int hash = 0;
                foreach (char c in name) hash = hash * 31 + c & 0xFFFFFF;
                return nameColors[hash % nameColors.Length];
            }

            int value = int.Parse(color.Substring(1), NumberStyles.HexNumber);
            float r = value >> 16, g = value >> 8 & 255, b = value & 255;
            // Dark names can not be read on the dark panel
            float light = 0.3f * r + 0.59f * g + 0.11f * b;
            if (light < 110f)
            {
                float mix = (110f - light) / (255f - light);
                r += (255f - r) * mix;
                g += (255f - g) * mix;
                b += (255f - b) * mix;
            }
            return $"{(int)r:X2}{(int)g:X2}{(int)b:X2}";
        }

        public static string Format(Message message, bool showSource)
        {
            StringBuilder line = new StringBuilder();
            if (showSource)
                line.Append(message.source == Source.Twitch ? "<color=#B58CFF>TW</color> " : "<color=#FF6060>YT</color> ");
            if (message.system)
                return line.Append("<color=#A0A0A0>").Append(Escape(message.text)).Append("</color>").ToString();
            if (!string.IsNullOrEmpty(message.badges))
                line.Append("<color=#A0A0A0>").Append(Escape(message.badges)).Append("</color> ");
            return line.Append("<color=#").Append(message.color).Append('>').Append(Escape(message.name)).Append("</color>: ").Append(Escape(message.text)).ToString();
        }

        #endregion

        private sealed class ChatException : Exception
        {
            public readonly int wait;
            public ChatException(string message, int wait = 0) : base(message) => this.wait = wait;
        }

        private async Task Keep(Source source, Func<CancellationToken, Task<bool>> read)
        {
            CancellationToken token = stop.Token;
            int delay = 1;
            while (!token.IsCancellationRequested)
            {
                int wait = 0;
                try
                {
                    SetStatus(source, "Connecting");
                    if (await read(token)) delay = 1;
                    SetStatus(source, "Reconnecting");
                }
                catch (ChatException e)
                {
                    wait = e.wait;
                    SetStatus(source, e.Message);
                    Notice($"{source}: {e.Message}");
                }
                catch (Exception e)
                {
                    if (token.IsCancellationRequested) return;
                    SetStatus(source, "No connection, trying again");
                    if (delay >= 8)
                        Notice($"{source} chat could not connect: {Clean(e.Message, 120)}");
                }

                try { await Task.Delay(TimeSpan.FromSeconds(Math.Max(wait, delay)), token); }
                catch (OperationCanceledException) { return; }
                delay = Math.Min(delay * 2, 60);
            }
        }

        #region Twitch

        public static string TwitchName(string input)
        {
            Match match = Regex.Match((input ?? "").Trim(), @"^(?:https?://)?(?:(?:www|m)\.)?(?:twitch\.tv/)?(?:popout/)?[@#]?([A-Za-z0-9_]{2,25})(?:[/?].*)?$", RegexOptions.IgnoreCase);
            return match.Success ? match.Groups[1].Value.ToLowerInvariant() : null;
        }

        private async Task<bool> ReadTwitch(string channel, CancellationToken token)
        {
            using ClientWebSocket socket = new ClientWebSocket();
            using CancellationTokenSource silence = CancellationTokenSource.CreateLinkedTokenSource(token);
            silence.CancelAfter(20000);
            await socket.ConnectAsync(new Uri("wss://irc-ws.chat.twitch.tv:443"), silence.Token);
            silence.CancelAfter(20000);
            await Send(socket, "CAP REQ :twitch.tv/tags twitch.tv/commands", silence.Token);
            await Send(socket, "NICK justinfan" + new Random().Next(10000, 99999), silence.Token);
            await Send(socket, "JOIN #" + channel, silence.Token);

            bool joined = false;
            byte[] buffer = new byte[16384];
            using MemoryStream frame = new MemoryStream();
            while (true)
            {
                frame.SetLength(0);
                WebSocketReceiveResult part;
                do
                {
                    try { part = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), silence.Token); }
                    catch (Exception) when (!joined && silence.IsCancellationRequested && !token.IsCancellationRequested)
                    {
                        throw new ChatException($"The channel {channel} was not found.", 60);
                    }
                    if (part.MessageType == WebSocketMessageType.Close) return joined;
                    frame.Write(buffer, 0, part.Count);
                    if (frame.Length > MaxFrame) throw new InvalidDataException("Message too long");
                } while (!part.EndOfMessage);

                foreach (string line in Encoding.UTF8.GetString(frame.GetBuffer(), 0, (int)frame.Length).Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries))
                {
                    if (line.StartsWith("PING"))
                    {
                        await Send(socket, "PONG" + line.Substring(4), silence.Token);
                        continue;
                    }

                    string command = HandleTwitch(line);
                    if (command == "RECONNECT") return true;
                    if (command == "ROOMSTATE")
                    {
                        joined = true;
                        SetStatus(Source.Twitch, null);
                    }
                }

                // The server pings about every five minutes, so a longer silence is a dead connection
                if (joined) silence.CancelAfter(TimeSpan.FromMinutes(6));
            }
        }

        private static Task Send(ClientWebSocket socket, string line, CancellationToken token) =>
            socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(line + "\r\n")), WebSocketMessageType.Text, true, token);

        private static string Unescape(string value) =>
            Regex.Replace(value, @"\\(.?)", match => match.Groups[1].Value switch { "s" => " ", ":" => ";", "r" => " ", "n" => " ", string other => other });

        private static string TwitchBadges(string badges)
        {
            List<string> shown = new List<string>();
            foreach (string badge in (badges ?? "").Split(','))
            {
                string text = badge.Split('/')[0] switch
                {
                    "broadcaster" => "HOST", "moderator" => "MOD", "lead_moderator" => "MOD", "vip" => "VIP", "staff" => "STAFF",
                    "subscriber" => "SUB", "founder" => "SUB", "partner" => "VERIFIED", _ => null
                };
                if (text != null && !shown.Contains(text)) shown.Add(text);
            }
            return string.Join(" ", shown);
        }

        /// <summary>Handles one line from the server and returns its command.</summary>
        public string HandleTwitch(string line)
        {
            Dictionary<string, string> tags = new Dictionary<string, string>();
            int at = 0;
            if (line.StartsWith("@"))
            {
                int end = line.IndexOf(' ');
                if (end < 0) return null;
                foreach (string tag in line.Substring(1, end - 1).Split(';'))
                {
                    int equals = tag.IndexOf('=');
                    if (equals > 0) tags[tag.Substring(0, equals)] = Unescape(tag.Substring(equals + 1));
                }
                at = end + 1;
            }

            string sender = "";
            if (at < line.Length && line[at] == ':')
            {
                int end = line.IndexOf(' ', at);
                if (end < 0) return null;
                sender = line.Substring(at + 1, end - at - 1).Split('!')[0];
                at = end + 1;
            }

            int colon = line.IndexOf(" :", at, StringComparison.Ordinal);
            string text = colon < 0 ? null : line.Substring(colon + 2);
            string command = (colon < 0 ? line.Substring(at) : line.Substring(at, colon - at)).Split(' ')[0];
            string Tag(string key) => tags.TryGetValue(key, out string value) ? value : "";

            switch (command)
            {
                case "PRIVMSG":
                    text ??= "";
                    if (text.StartsWith("\u0001ACTION "))
                        text = text.Substring(8).TrimEnd('\u0001');
                    AddChat(Source.Twitch, Tag("id"), Tag("user-id"), Tag("display-name").Trim().Length > 0 ? Tag("display-name") : sender, Tag("color"), TwitchBadges(Tag("badges")), text);
                    break;
                case "USERNOTICE":
                    string notice = Tag("system-msg") + (string.IsNullOrEmpty(text) ? "" : " " + text);
                    Add(new Message { source = Source.Twitch, id = Tag("id"), userId = Tag("user-id"), text = Clean(notice, MaxText), system = true });
                    break;
                case "CLEARMSG":
                    string removed = Tag("target-msg-id");
                    if (removed.Length > 0) Remove(Source.Twitch, message => message.id == removed);
                    break;
                case "CLEARCHAT":
                    string user = Tag("target-user-id");
                    Remove(Source.Twitch, message => user.Length == 0 && text == null || user.Length > 0 && message.userId == user);
                    break;
                case "NOTICE":
                    if (Tag("msg-id") == "msg_channel_suspended")
                        throw new ChatException("This channel is not available.", 60);
                    break;
            }
            return command;
        }

        private void AddChat(Source source, string id, string userId, string name, string color, string badges, string text)
        {
            name = Clean(name, MaxName);
            text = Clean(text, MaxText);
            Message message = new Message
            {
                source = source, id = id, userId = userId, name = name.Length > 0 ? name : "?", color = NameColor(color, name), badges = badges,
                text = text.Length > 0 ? text : "(emoji)"
            };
            Add(message);
            if (!(source == Source.YouTube && backlog)) Heard?.Invoke(message);
        }

        #endregion

        #region YouTube

        /// <summary>Turns a channel, a handle or a video link into the part of the address after youtube.com, or null.</summary>
        public static string YouTubePath(string input)
        {
            input = (input ?? "").Trim();
            Match video = Regex.Match(input, @"^(?:https?://)?(?:(?:www|m)\.)?(?:youtu\.be/|youtube\.com/(?:live/|shorts/|embed/|(?:watch|live_chat)\?(?:[^#\s]*&)?v=))([\w-]{11})(?:[^\w-].*)?$", RegexOptions.IgnoreCase);
            if (video.Success) return "watch?v=" + video.Groups[1].Value;

            Match channel = Regex.Match(input, @"^(?:https?://)?(?:(?:www|m)\.)?youtube\.com/((?:channel|c|user)/[\w.-]{1,100}|@[\w.\-]{1,100})(?:[/?].*)?$", RegexOptions.IgnoreCase);
            string path = channel.Success ? channel.Groups[1].Value : Regex.IsMatch(input, @"^UC[\w-]{22}$") ? "channel/" + input : Regex.IsMatch(input, @"^@?[\w.\-]{1,100}$") ? "@" + input.TrimStart('@') : null;
            return path == null ? null : path + "/live";
        }

        private async Task<bool> ReadYouTube(string path, CancellationToken token)
        {
            string page;
            using (HttpResponseMessage response = await http.GetAsync("https://www.youtube.com/" + path, token))
            {
                if ((int)response.StatusCode == 404) throw new ChatException("The channel or video was not found.", 300);
                if ((int)response.StatusCode == 403 || (int)response.StatusCode == 429 || response.RequestMessage?.RequestUri?.Host.StartsWith("consent.") == true)
                    throw new ChatException("YouTube is blocking chat from this connection.", 300);
                response.EnsureSuccessStatusCode();
                page = await response.Content.ReadAsStringAsync();
            }

            Match version = Regex.Match(page, "\"INNERTUBE_CLIENT_VERSION\":\"([0-9.]+)\"");
            Match start = Regex.Match(page, "\"liveChatRenderer\":\\{\"continuations\":\\[\\{\"\\w+\":\\{[^{}]*?\"continuation\":\"([^\"]+)\"");
            if (!version.Success || !start.Success)
            {
                if (page.Contains("\"LOGIN_REQUIRED\"")) throw new ChatException("YouTube is blocking chat from this connection.", 300);
                throw new ChatException(page.Contains("\"isLiveNow\":true") ? "This stream has no public chat." : "This channel is not live right now.", 60);
            }
            if (page.Contains("\"isReplay\":true")) throw new ChatException("This stream has ended.", 300);

            string continuation = start.Groups[1].Value;
            page = null;
            bool first = true, read = false;
            int answers = 0;
            string fallback = null;
            HashSet<string> seen = new HashSet<string>();
            Queue<string> order = new Queue<string>();

            while (true)
            {
                JObject body = new JObject
                {
                    ["context"] = new JObject { ["client"] = new JObject { ["clientName"] = "WEB", ["clientVersion"] = version.Groups[1].Value } },
                    ["continuation"] = continuation
                };
                JObject chat;
                using (StringContent content = new StringContent(body.ToString(Formatting.None), Encoding.UTF8, "application/json"))
                using (HttpResponseMessage response = await http.PostAsync("https://www.youtube.com/youtubei/v1/live_chat/get_live_chat?prettyPrint=false", content, token))
                {
                    if ((int)response.StatusCode == 403 || (int)response.StatusCode == 429) throw new ChatException("YouTube is blocking chat from this connection.", 300);
                    if (!response.IsSuccessStatusCode && fallback != null)
                    {
                        continuation = fallback;
                        fallback = null;
                        continue;
                    }
                    response.EnsureSuccessStatusCode();
                    chat = JObject.Parse(await response.Content.ReadAsStringAsync())["continuationContents"]?["liveChatContinuation"] as JObject;
                }
                fallback = null;
                if (chat == null) throw new ChatException("The stream or its chat has ended.", 60);

                SetStatus(Source.YouTube, null);
                read = true;
                // The first answer of each of the two chats holds messages from before we came
                backlog = ++answers <= 2;
                HandleYouTube(chat["actions"] as JArray, seen, order);

                JObject next = (chat["continuations"]?[0] as JObject)?.First?.First as JObject;
                continuation = next?.Value<string>("continuation");
                if (continuation == null) return read;

                int wait = Math.Max(1000, Math.Min(next.Value<int?>("timeoutMs") ?? 3000, 3000));
                if (first)
                {
                    first = false;
                    // The page starts on the filtered chat, the second entry of its menu is every message
                    string all = chat["header"]?["liveChatHeaderRenderer"]?["viewSelector"]?["sortFilterSubMenuRenderer"]?["subMenuItems"] is JArray menu && menu.Count > 1
                        ? menu[1]["continuation"]?["reloadContinuationData"]?.Value<string>("continuation") : null;
                    if (all != null)
                    {
                        fallback = continuation;
                        continuation = all;
                    }
                }
                await Task.Delay(wait, token);
            }
        }

        public void HandleYouTube(JArray actions, HashSet<string> seen, Queue<string> order)
        {
            if (actions == null) return;
            foreach (JToken entry in actions)
            {
                JObject action = entry as JObject;
                if (action?["addChatItemAction"]?["item"] is JObject item)
                {
                    if (!(item.First is JProperty { Value: JObject chat } kind)) continue;
                    string id = chat.Value<string>("id");
                    if (id == null || !seen.Add(id)) continue;
                    order.Enqueue(id);
                    if (order.Count > 1000) seen.Remove(order.Dequeue());

                    string text = Runs(chat["message"]);
                    switch (kind.Name)
                    {
                        case "liveChatTextMessageRenderer":
                            break;
                        case "liveChatPaidMessageRenderer":
                        case "liveChatPaidStickerRenderer":
                            text = $"[{Runs(chat["purchaseAmountText"])}] {text}";
                            break;
                        case "liveChatMembershipItemRenderer":
                            text = $"{Runs(chat["headerSubtext"])} {text}";
                            break;
                        default:
                            continue;
                    }
                    (string badges, string color) = YouTubeBadges(chat["authorBadges"] as JArray);
                    AddChat(Source.YouTube, id, chat.Value<string>("authorExternalChannelId"), Runs(chat["authorName"]), color, badges, text);
                }
                else if ((action?["markChatItemAsDeletedAction"] ?? action?["removeChatItemAction"]) is JObject deleted)
                {
                    string id = deleted.Value<string>("targetItemId");
                    Remove(Source.YouTube, message => message.id == id);
                }
                else if ((action?["markChatItemsByAuthorAsDeletedAction"] ?? action?["removeChatItemByAuthorAction"]) is JObject banned)
                {
                    string user = banned.Value<string>("externalChannelId");
                    Remove(Source.YouTube, message => message.userId == user);
                }
            }
        }

        private static (string, string) YouTubeBadges(JArray badges)
        {
            List<string> shown = new List<string>();
            string color = null;
            if (badges != null)
                foreach (JToken badge in badges)
                {
                    JToken data = badge["liveChatAuthorBadgeRenderer"];
                    switch (data?["icon"]?.Value<string>("iconType"))
                    {
                        case "OWNER": shown.Add("HOST"); color = "#FFD600"; break;
                        case "MODERATOR": shown.Add("MOD"); color ??= "#5E84F1"; break;
                        case "VERIFIED": shown.Add("VERIFIED"); break;
                        case null when data != null && data["customThumbnail"] != null: shown.Add("MEMBER"); color ??= "#2BA640"; break;
                    }
                }
            return (string.Join(" ", shown), color);
        }

        private static string Runs(JToken text)
        {
            if (text == null) return "";
            if (text["simpleText"] != null) return text.Value<string>("simpleText");
            StringBuilder result = new StringBuilder();
            if (text["runs"] is JArray runs)
                foreach (JToken run in runs)
                {
                    JToken emoji = run["emoji"];
                    result.Append(emoji == null ? run.Value<string>("text") : " " + (string)(emoji["shortcuts"]?.First ?? emoji["emojiId"]) + " ");
                }
            return result.ToString();
        }

        #endregion
    }
}
