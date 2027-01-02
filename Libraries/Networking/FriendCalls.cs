/*
 * ii's Stupid Menu  Libraries/Networking/FriendCalls.cs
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
using iiMenu.Extensions;
using iiMenu.Libraries.Audio;
using iiMenu.Libraries.Interface;
using iiMenu.Modules;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Valve.Newtonsoft.Json;
using Valve.Newtonsoft.Json.Linq;
using static iiMenu.Extensions.Colors;
using static iiMenu.Extensions.Players;
using static iiMenu.Frontend.Core;
using static iiMenu.Frontend.Prompts;
using static iiMenu.Frontend.Settings;
using static iiMenu.Libraries.Audio.Sounds;
using Console = iiMenu.Backend.Console;
using Payload = System.Collections.Generic.Dictionary<string, object>;

namespace iiMenu.Libraries.Networking
{
    /// <summary>Voice calls between friends through the friend server, so they work from any lobby.</summary>
    public static class FriendCalls
    {
        private class Member
        {
            public int place;
            public string name, color;
            public bool away;
            public CallVoice voice;
        }

        private class Ring
        {
            public string caller, name;
            public PromptData prompt;
            public float until;
        }

        public const string Category = "Friend Call";
        private const float RingTime = 35f, DingDelay = 3f, ReplyTime = 6f, ReconnectTime = 90f;

        private static readonly Dictionary<int, Member> members = new Dictionary<int, Member>();
        private static readonly Dictionary<string, Ring> rings = new Dictionary<string, Ring>();
        private static readonly List<string> lines = new List<string>();
        private static string call, lastCall, sentColor;
        private static int ownPlace, ringing;
        private static bool calling, muted, rejoin;
        private static float replyBy, lostAt, nextDing, nextLook, nextLeave, nextColor;

        public static bool Active => call != null || calling;
        private static bool Connected => Friends.FriendWebSocket.Instance != null && Friends.FriendWebSocket.Instance.connected;
        private static string OwnColor => ColorToHex(References.LocalRig.playerColor);

        private static bool disabled;
        public static bool Disabled
        {
            get => disabled;
            set
            {
                disabled = value;
                foreach (string id in rings.Keys.ToArray())
                    Decline(id, true);
                // Tells the server whether friends can call us
                Friends.SendPresence();
            }
        }

        private static void Send(string command, Payload data)
        {
            data["command"] = command;
            _ = Friends.FriendWebSocket.Instance.Send(JsonConvert.SerializeObject(data));
        }

        private static void Notify(string color, string text) =>
            Console.SendNotification($"{Strings.Bracket(color, "CALL")} {text}", 5000);

        private static string FriendName(string id) =>
            Friends.instance.List.friends.TryGetValue(id, out Friends.FriendData.Friend friend) ? CleanName(friend.currentName) : "Your friend";

        private static string CleanName(string name) =>
            CleanPlayerName(name ?? "", 20).Replace("<", "").Replace(">", "");

        #region Actions
        public static void Call(string friend)
        {
            Backend.Telemetry.RecordFeature("friends_interacted");
            if (!Connected)
            {
                Notify("red", "You are not connected to the friend server.");
                return;
            }

            Ring back = rings.Values.FirstOrDefault(ring => ring.caller == friend);
            if (back != null)
            {
                Accept(rings.First(ring => ring.Value == back).Key);
                return;
            }

            if (call == null)
            {
                calling = true;
                replyBy = Time.unscaledTime + ReplyTime;
            }
            Send("call", new Payload { ["target"] = friend, ["color"] = sentColor = OwnColor });
            Show();
        }

        private static void Accept(string id)
        {
            if (!rings.ContainsKey(id))
                return;

            StopRing(id);
            End();
            call = id;
            replyBy = Time.unscaledTime + ReplyTime;
            Send("callaccept", new Payload { ["call"] = id, ["color"] = sentColor = OwnColor });
            Show();
        }

        private static void Decline(string id, bool unavailable = false)
        {
            if (!rings.ContainsKey(id))
                return;

            StopRing(id);
            Send("calldecline", new Payload { ["call"] = id, ["unavailable"] = unavailable });
            Refresh();
        }

        public static void HangUp()
        {
            if (!Active)
                return;

            Send("callleave", new Payload());
            End();
            Refresh();
        }

        private static void ToggleMute()
        {
            muted = !muted;
            nextLook = 0f;
            Show();
        }
        #endregion

        #region Server
        public static void Handle(string command, JObject data)
        {
            string id = (string)data["call"];
            switch (command)
            {
                case "callring":
                    Rung(id, (string)data["caller"], (int)data["others"]);
                    break;
                case "callend":
                    if (rings.TryGetValue(id, out Ring ring))
                    {
                        StopRing(id);
                        Notify("red", $"You missed a call from {ring.name}.");
                        Refresh();
                    }
                    break;
                case "callreply":
                    Replied(FriendName((string)data["target"]), (string)data["reason"]);
                    break;
                case "callstate":
                    Changed(id, data);
                    break;
                case "callover":
                    if (id != call)
                        break;
                    End();
                    Notify("red", "The call ended.");
                    Refresh();
                    break;
            }
        }

        private static void Rung(string id, string caller, int others)
        {
            if (rings.ContainsKey(id))
                return;

            Ring ring = new Ring { caller = caller, name = FriendName(caller), until = Time.unscaledTime + RingTime };
            rings[id] = ring;
            if (disabled)
            {
                Decline(id, true);
                return;
            }

            string who = others > 0 ? $"{ring.name} and {others} other{(others > 1 ? "s" : "")}" : ring.name;
            Notify("green", $"{ring.name} is calling you.");
            Prompt($"{who} {(others > 0 ? "are" : "is")} calling you, would you like to answer?", ("Yes", () => Accept(id)), ("No", () => Decline(id)));
            ring.prompt = prompts[prompts.Count - 1];
            nextDing = Mathf.Min(nextDing, Time.unscaledTime);
            Refresh();
        }

        private static void Replied(string name, string reason)
        {
            if (reason == "ringing")
            {
                Notify("green", $"Calling {name}.");
                return;
            }

            Notify("red", reason switch
            {
                "declined" => $"{name} declined your call.",
                "timeout" => $"{name} did not answer.",
                "busy" => $"{name} is busy.",
                "offline" => $"{name} is offline.",
                "old" => $"{name} has to update their menu to get calls.",
                "already" => $"{name} is already in the call or being called.",
                "full" => "The call is full.",
                "crowded" => "There are too many calls right now, try again later.",
                "limit" => "You are calling too often, try again in a minute or two.",
                _ => $"{name} is unavailable."
            });

            if (call == null && calling)
            {
                End();
                Refresh();
            }
        }

        private static void Changed(string id, JObject data)
        {
            if (id != call)
            {
                if (call != null || calling && id == lastCall)
                    return;

                // We hung up before the server knew about the call
                if (!calling)
                {
                    if (Time.unscaledTime < nextLeave) return;
                    nextLeave = Time.unscaledTime + 2f;
                    Send("callleave", new Payload());
                    return;
                }
            }

            // Both called each other at once, which the server takes as an answer
            if (rings.ContainsKey(id))
                StopRing(id);

            bool joined = id != call || members.Count == 0;
            call = id;
            calling = false;
            rejoin = false;
            replyBy = lostAt = 0f;
            ownPlace = (int)data["you"];
            ringing = (int)data["ringing"];

            HashSet<int> left = new HashSet<int>(members.Keys);
            foreach (JToken entry in (JArray)data["members"])
            {
                int key = (int)entry["key"];
                left.Remove(key);

                if (!members.TryGetValue(key, out Member member))
                {
                    members[key] = member = new Member { place = (int)entry["slot"] };
                    if (member.place != ownPlace && !joined)
                        Notify("green", $"{CleanName((string)entry["name"])} joined the call.");
                }

                member.name = CleanName((string)entry["name"]);
                if (member.name.Length == 0)
                    member.name = "Unknown";
                member.color = (string)entry["color"];
                member.away = (bool)entry["away"];
            }

            foreach (int key in left)
            {
                Member member = members[key];
                members.Remove(key);
                CallAudio.RemoveVoice(member.place, member.voice);
                Notify("red", $"{member.name} left the call.");
            }

            foreach (Member member in members.Values)
                if (member.voice == null && member.place != ownPlace && member.place >= 0 && member.place < CallAudio.Places)
                    member.voice = CallAudio.AddVoice(member.place);

            nextLook = 0f;
            Refresh();
        }
        #endregion

        /// <summary>Called every frame, and does nothing without a call or someone ringing.</summary>
        public static void Update()
        {
            if (rings.Count > 0)
                UpdateRings();

            if (!Active)
                return;

            if (Connected)
            {
                if (rejoin)
                {
                    rejoin = false;
                    lostAt = 0f;
                    replyBy = Time.unscaledTime + ReplyTime;
                    Send("callrejoin", new Payload { ["call"] = call });
                }
                else if (replyBy > 0f && Time.unscaledTime > replyBy)
                {
                    HangUp();
                    Notify("red", "The friend server does not answer, try again later.");
                    return;
                }
            }
            else if (call == null)
            {
                End();
                Notify("red", "The connection to the friend server was lost.");
                Refresh();
                return;
            }
            else if (!rejoin)
            {
                rejoin = true;
                replyBy = 0f;
                lostAt = Time.unscaledTime;
            }
            else if (Time.unscaledTime > lostAt + ReconnectTime)
            {
                End();
                Notify("red", "The call ended because the connection was lost.");
                Refresh();
                return;
            }

            // Only now someone else can hear us
            bool open = true;
            if (Connected && members.Values.Any(member => member.place != ownPlace && !member.away))
                open = CallAudio.Listen(muted);
            else
                CallAudio.Stop();

            if (Time.unscaledTime < nextLook)
                return;
            nextLook = Time.unscaledTime + 0.2f;
            DrawLines(open);

            if (call != null && Connected && Time.unscaledTime > nextColor && sentColor != OwnColor)
            {
                nextColor = Time.unscaledTime + 5f;
                Send("callcolor", new Payload { ["color"] = sentColor = OwnColor });
            }
        }

        private static void UpdateRings()
        {
            if (!Connected)
            {
                foreach (string id in rings.Keys.ToArray())
                    StopRing(id);
                Refresh();
                return;
            }

            foreach (KeyValuePair<string, Ring> ring in rings.ToArray())
            {
                // Closing the prompt without an answer is a no
                if (!prompts.Contains(ring.Value.prompt) || Time.unscaledTime > ring.Value.until)
                    Decline(ring.Key);
            }

            if (rings.Count == 0 || Time.unscaledTime < nextDing)
                return;
            nextDing = Time.unscaledTime + DingDelay;
            if (Friends.SoundEffects)
                Core.Assets.LoadServerSound("Audio/Menu/Notifications/ding.ogg", clip => Play2DAudio(clip, buttonClickVolume / 10f));
        }

        private static void StopRing(string id)
        {
            Ring ring = rings[id];
            rings.Remove(id);
            if (ring.prompt != null)
                ClosePrompt(ring.prompt);
        }

        private static void End()
        {
            lastCall = call ?? lastCall;
            call = null;
            calling = muted = rejoin = false;
            replyBy = 0f;
            ringing = 0;

            CallAudio.Stop();
            foreach (Member member in members.Values)
                CallAudio.RemoveVoice(member.place, member.voice);
            members.Clear();
            ClearLines();
        }

        private static void ClearLines()
        {
            foreach (string line in lines)
            {
                Notifications.information.Remove(line);
                Notifications.informationColors.Remove(line);
            }
            lines.Clear();
        }

        private static void DrawLines(bool open)
        {
            ClearLines();
            if (ringing > 0 || calling)
                AddLine("Call", "ringing");

            foreach (Member member in members.Values)
            {
                string line = AddLine(member.name, member.away || rejoin ? "reconnecting"
                    : member.place == ownPlace ? muted || !open ? "muted" : "you"
                    : member.voice != null && member.voice.Talking ? "talking" : "in call");
                Notifications.informationColors[line] = member.color;
            }
        }

        private static string AddLine(string name, string state)
        {
            // Two people can have the same name
            while (Notifications.information.ContainsKey(name))
                name += " ";
            Notifications.information[name] = state;
            lines.Add(name);
            return name;
        }

        #region Menu
        private static Module Button(string name, string text, System.Action method, string toolTip) =>
            new Module { name = name, displayName = text, method = method, isTogglable = false, toolTip = toolTip, legal = true };

        /// <summary>The buttons on top of the friends page while there is a call or someone is ringing.</summary>
        public static IEnumerable<Module> Buttons()
        {
            if (Active)
                yield return Button("OpenFriendCall", $"Open Call {Strings.Bracket("green", members.Count.ToString())}", Show, "Opens the call you are in.");

            foreach (KeyValuePair<string, Ring> ring in rings)
                yield return Button("AnswerFriendCall" + ring.Key, $"Answer {ring.Value.name}", () => Accept(ring.Key), $"Answers the call from {ring.Value.name}.");
        }

        public static void Show()
        {
            List<Module> buttons = new List<Module>
            {
                new Module { name = "Return to Friends", method = () => Manager.CurrentCategoryName = "Friends", isTogglable = false, toolTip = "Returns you back to the friends page.", legal = true }
            };

            if (Active)
            {
                buttons.Add(Button("HangUpFriendCall", "Hang Up", HangUp, "Leaves the call."));
                buttons.Add(Button("MuteFriendCall", muted ? "Unmute Yourself" : "Mute Yourself", ToggleMute, "Changes if the others in the call hear you. Your lobby still does."));
            }

            buttons.AddRange(members.Select(member => new Module { name = "FriendCallMember" + member.Key, displayName = $"<color=#{member.Value.color}>{member.Value.name}</color>", label = true, legal = true }));

            if (call != null)
                buttons.AddRange(Friends.instance.List.friends.Where(friend => friend.Value.online).OrderBy(friend => friend.Value.currentName)
                    .Select(friend => Button("AddToFriendCall" + friend.Key, $"Add {CleanName(friend.Value.currentName)}", () => Call(friend.Key), $"Calls {CleanName(friend.Value.currentName)} into this call.")));

            Manager.modules[Category] = buttons.ToArray();
            Manager.CurrentCategoryName = Category;
        }

        private static void Refresh()
        {
            Friends.FriendsListUpdated();
            if (Manager.CurrentCategoryName == Category)
            {
                if (Active) Show();
                else Manager.CurrentCategoryName = "Friends";
            }
            else if (Manager.CurrentCategoryName != "Friends")
                return;

            ReloadMenu();
        }
        #endregion
    }
}
