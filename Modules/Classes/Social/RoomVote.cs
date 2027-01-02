/*
 * ii's Stupid Menu  Modules/Classes/Social/RoomVote.cs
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

using iiMenu.Modules.Classes.Toys;
using iiMenu.Core;
using iiMenu.Libraries.Interface;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using static iiMenu.Frontend.Keyboard;
using static iiMenu.Frontend.Prompts;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes.Social
{
    /// <summary>Asks everyone in the room who has this on a question, and counts their answers.</summary>
    public static class RoomVote
    {
        public const string User = "Room Vote";
        private const byte Ask = 0, Answer = 1, End = 2;
        private const float Width = 760f, ShowResult = 7f, Linger = 2f;

        public static int Seconds = 30;

        private static readonly string[] maps = { "Forest", "City", "Canyons", "Caves", "Mountains", "Beach", "Clouds", "Basement", "Metropolis", "Bayou" };
        private static readonly Color32 green = new Color32(62, 158, 84, 255), red = new Color32(176, 62, 62, 255), dark = new Color32(0, 0, 0, 90), fill = new Color32(86, 156, 255, 110);

        private static readonly Part part = new Part();
        private static VoteRules rules = new VoteRules();
        private static bool on;
        private static byte nextId;
        private static float pickAt, overAt;

        private static SocialPanel panel;
        private static TextMeshProUGUI timer, note;
        private static TextMeshProUGUI[] counts;
        private static RectTransform[] bars;
        private static float drawAt;

        public static void Enable()
        {
            on = true;
            SocialNet.Enable(SocialNet.Vote, part);
        }

        public static void Disable()
        {
            on = false;
            if (Mine)
                SendEnd();
            SocialNet.Disable(SocialNet.Vote);
            rules.Drop();
            Close();
        }

        private static bool Mine => rules.Running && rules.Current.Owner == SocialNet.Me;

        public static void Update()
        {
            SocialNet.Update();
            Ballot ballot = rules.Current;
            if (ballot == null || !ToyPlayer.Ready)
                return;

            float now = Time.unscaledTime;
            if (!ballot.Over)
            {
                bool mine = ballot.Owner == SocialNet.Me;
                if (now >= ballot.Ends + (mine ? 0f : Linger) || mine && Waiting().Count == 0)
                {
                    if (mine)
                        SendEnd();
                    Finish();
                }
            }
            else if (now >= overAt)
            {
                rules.Drop();
                Close();
                return;
            }

            if (panel == null)
                return;
            if (panel.Away > 1.5f)
                Place();
            panel.Update();
            if (panel != null && now >= drawAt)
                Refresh();
        }

        private static List<int> Waiting()
        {
            List<int> waiting = SocialNet.Users(SocialNet.Vote).Where(user => !rules.Current.Picks.ContainsKey(user)).ToList();
            if (!rules.Current.Picks.ContainsKey(SocialNet.Me))
                waiting.Insert(0, SocialNet.Me);
            return waiting;
        }

        private static void Finish()
        {
            rules.Finish();
            overAt = Time.unscaledTime + ShowResult;
            drawAt = 0f;
            Notifications.SendFormat("purple", "VOTE", $"{rules.Current.Question} {rules.Current.Result()}");
            if (panel != null)
                ToyWorld.Play("beep", ToyPlayer.Head, 0.4f, 1.3f, null);
        }

        private static void SendEnd() => SocialNet.Send(SocialNet.Vote, 0, End, packet => packet.Write(rules.Current.Id));

        #region Asking

        private static bool CanAsk()
        {
            ToyPlayer.TurnOn(User);
            if (!SocialNet.InRoom)
                ToyPlayer.Error("You are not in a room.");
            else if (rules.Running)
                ToyPlayer.Error("There is a vote already.");
            else if (rules.Wait(SocialNet.IdOf(SocialNet.Me), Time.unscaledTime) is float wait && wait > 0f)
                ToyPlayer.Error($"You can ask again in {Mathf.CeilToInt(wait)} seconds.");
            else if (!SocialNet.Users(SocialNet.Vote).Any())
                ToyPlayer.Error("Nobody else in this room has Room Vote on.");
            else
                return on;
            return false;
        }

        private static void Start(string question, string[] answers, bool ready = false)
        {
            question = SocialText.Clean(question, Ballot.QuestionLength);
            if (question.Length == 0 || answers == null)
            {
                ToyPlayer.Error(answers == null ? $"Give two to {Ballot.MostAnswers} different answers with commas between them." : "The question is empty.");
                return;
            }
            if (!CanAsk())
                return;
            float now = Time.unscaledTime;
            Ballot ballot = new Ballot { Owner = SocialNet.Me, Id = ++nextId, ReadyCheck = ready, Question = question, Answers = answers, Started = now, Ends = now + Seconds };
            if (ready)
                ballot.Pick(ballot.Owner, 0);
            if (!rules.Take(ballot, SocialNet.IdOf(ballot.Owner), now))
            {
                ToyPlayer.Error("There was a vote a moment ago. Try again in a few seconds.");
                return;
            }
            SocialNet.Send(SocialNet.Vote, 0, Ask, packet => ballot.Write(packet, now));
            Build();
        }

        public static void AskRoom()
        {
            if (CanAsk())
                Prompt("What do you want to ask the room?", true, ("Next", () =>
                {
                    string question = keyboardInput;
                    Prompt("What can they answer? Write two to four answers with commas between them.", true, ("Ask", () => Start(question, Ballot.Split(keyboardInput))), ("Cancel", null));
                }), ("Cancel", null));
        }

        public static void AskMap() => Start("Which map next?", maps.OrderBy(_ => Random.value).Take(4).ToArray());

        public static void AskMinigame() =>
            Start("Which minigame next?", Manager.modules["Minigames"].Where(module => module.name.StartsWith("Host ")).Select(module => SocialText.Clean(module.name.Substring(5), Ballot.AnswerLength)).OrderBy(_ => Random.value).Take(4).ToArray());

        public static void ReadyCheck() => Start("Are you ready?", new[] { "Ready", "Not ready" }, true);

        public static void EndVote()
        {
            if (!Mine)
            {
                ToyPlayer.Error("You have no vote that is still going.");
                return;
            }
            SendEnd();
            Finish();
        }

        private static void Choose(int answer)
        {
            Ballot ballot = rules.Current;
            if (!rules.Running || Time.unscaledTime < pickAt || ballot.Picks.TryGetValue(SocialNet.Me, out int before) && before == answer)
                return;
            pickAt = Time.unscaledTime + 0.3f;
            ballot.Pick(SocialNet.Me, answer);
            drawAt = 0f;
            SocialNet.Send(SocialNet.Vote, 0, Answer, packet =>
            {
                packet.Write(ballot.Owner);
                packet.Write(ballot.Id);
                packet.Write((byte)answer);
            });
        }

        #endregion

        private sealed class Part : ISocialPart
        {
            public void Joined(int actor)
            {
                if (Mine)
                    SocialNet.Send(SocialNet.Vote, actor, Ask, packet => rules.Current.Write(packet, Time.unscaledTime));
            }

            public void Left(int actor)
            {
                drawAt = 0f;
                if (rules.Running && rules.Current.Owner == actor)
                    Finish();
            }

            public void NewRoom()
            {
                rules.Drop();
                Close();
            }

            public void Receive(int sender, byte kind, BinaryReader packet)
            {
                float now = Time.unscaledTime;
                switch (kind)
                {
                    case Ask:
                        Ballot asked = Ballot.Read(packet, sender, now, SocialNet.Present);
                        if (!ToyPlayer.Ready || !rules.Take(asked, SocialNet.IdOf(sender), now))
                            return;
                        Build();
                        ToyWorld.Play("beep", ToyPlayer.Head, 0.4f, 1f, null);
                        Notifications.SendFormat("purple", "VOTE", $"{SocialNet.NameOf(sender)} asks: {asked.Question}");
                        return;
                    case Answer:
                        int owner = packet.ReadInt32();
                        byte id = packet.ReadByte(), answer = packet.ReadByte();
                        if (rules.Running && rules.Current.Owner == owner && rules.Current.Id == id)
                        {
                            rules.Current.Pick(sender, answer);
                            drawAt = 0f;
                        }
                        return;
                    case End:
                        if (rules.Running && rules.Current.Owner == sender && rules.Current.Id == packet.ReadByte())
                            Finish();
                        return;
                }
            }
        }

        #region Panel

        private static void Place() => panel.Summon(0.55f, 0.22f);

        public static void Close()
        {
            if (panel == null)
                return;
            panel.Remove();
            panel = null;
            ToyWorld.Drop(User);
        }

        private static void Build()
        {
            Close();
            ToyWorld.Use(User);
            Ballot ballot = rules.Current;
            int rows = ballot.Answers.Length;
            Vector2 size = new Vector2(Width, 226f + rows * 84f);
            panel = new SocialPanel("RoomVote", size, 0.5f);
            Transform page = panel.Clear();
            ToyPanel board = panel.Panel;
            timer = board.Text(page, new Rect(30f, 18f, 560f, 40f), "", 24f, TextAlignmentOptions.MidlineLeft);
            board.Button(page, new Rect(Width - 78f, 16f, 54f, 48f), "X", Close, height: 28f, color: red);
            TextMeshProUGUI question = board.Text(page, new Rect(30f, 66f, Width - 60f, 92f), ballot.Question, 38f);
            question.textWrappingMode = TextWrappingModes.Normal;

            counts = new TextMeshProUGUI[rows];
            bars = new RectTransform[rows];
            for (int i = 0; i < rows; i++)
            {
                int answer = i;
                float y = 168f + i * 84f;
                board.Button(page, new Rect(30f, y, Width - 60f, 74f), "", () => Choose(answer), color: dark);
                bars[i] = board.Box(page, new Rect(30f, y, Width - 60f, 74f), fill).rectTransform;
                board.Text(page, new Rect(54f, y, 520f, 74f), ballot.Answers[i], 32f, TextAlignmentOptions.MidlineLeft);
                counts[i] = board.Text(page, new Rect(Width - 180f, y, 126f, 74f), "", 30f, TextAlignmentOptions.MidlineRight);
            }
            note = board.Text(page, new Rect(30f, size.y - 52f, Width - 60f, 36f), "", 22f);
            Place();
            Refresh();
        }

        private static void Refresh()
        {
            drawAt = Time.unscaledTime + 0.5f;
            Ballot ballot = rules.Current;
            string from = ballot.Owner == SocialNet.Me ? "You ask" : $"{SocialNet.NameOf(ballot.Owner)} asks";
            ToyPlayer.StyleText(timer, ballot.Over ? "The vote is over" : $"{from}, {Mathf.CeilToInt(Mathf.Max(0f, ballot.Ends - Time.unscaledTime))}s left");
            int mine = ballot.Picks.TryGetValue(SocialNet.Me, out int pick) ? pick : -1, all = Mathf.Max(1, ballot.Picks.Count);
            for (int i = 0; i < counts.Length; i++)
            {
                int count = ballot.Count(i);
                bars[i].gameObject.SetActive(count > 0);
                float wide = (Width - 60f) * count / all;
                bars[i].sizeDelta = new Vector2(wide, 74f);
                bars[i].anchoredPosition = new Vector2(30f + wide * 0.5f, bars[i].anchoredPosition.y);
                bars[i].GetComponent<UnityEngine.UI.Image>().color = mine == i ? (Color)new Color32(green.r, green.g, green.b, 170) : (Color)fill;
                ToyPlayer.StyleText(counts[i], count.ToString());
            }

            List<int> waiting = ballot.Over ? null : Waiting();
            ToyPlayer.StyleText(note, ballot.Over ? ballot.Result() : mine < 0 ? "Press an answer." :
                ballot.ReadyCheck && waiting.Count > 0 ? $"Waiting for {string.Join(", ", waiting.Take(4).Select(SocialNet.NameOf))}{(waiting.Count > 4 ? $" and {waiting.Count - 4} more" : "")}" : "You can still change your answer.", false);
        }

        #endregion
    }
}
