/*
 * ii's Stupid Menu  Modules/Classes/Minigames/Party/MiniWhoAmI.cs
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

using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minigames.Party
{
    public sealed class MiniWhoAmI : PartyMode
    {
        private const byte Guess = 1, Skip = 2, Yes = 3, Cards = 1, Answer = 2;
        private const byte NoteKnew = MiniMatch.OwnNotes, NoteSkipped = MiniMatch.OwnNotes + 1, NoteSaidYes = MiniMatch.OwnNotes + 2;
        public const int MostLetters = 40;

        private static readonly Color32 wood = new Color32(150, 104, 72, 255), rug = new Color32(168, 62, 72, 255), rugLight = new Color32(236, 190, 120, 255), blue = new Color32(64, 98, 130, 255), cream = new Color32(240, 226, 200, 255), night = new Color32(40, 46, 66, 255), leaf = new Color32(84, 142, 92, 255);

        private static readonly MiniOption[] choices =
        {
            new MiniOption("Way", 0, "Ask questions", "Charades"),
            new MiniOption("Cards", 0, PartyWords.Kinds),
            new MiniOption("Time", 1, "3 min", "5 min", "8 min", "12 min")
        };

        // What is on whose head. Your own is never in here, unless you are the host and have to check your guesses.
        private readonly Dictionary<int, int> cards = new Dictionary<int, int>();
        private readonly Dictionary<int, float> since = new Dictionary<int, float>(), guessed = new Dictionary<int, float>();
        private readonly List<int> used = new List<int>();
        private ushort deal, known;
        private int knownIn;
        private bool Knows => known == deal && knownIn == Match.Built;

        /// <summary>What came of your last guess, and when, for the panel.</summary>
        public string Reply { get; private set; } = "";
        public float RepliedAt { get; private set; }

        public bool Charades => Option(0) == 1;

        /// <summary>What is on the head of someone else, or null. Never tells you your own.</summary>
        public string CardOf(int actor) => actor != Match.world.Me && Knows && cards.TryGetValue(actor, out int word) ? PartyWords.Of(word) : null;

        public override string Name => "Who Am I";
        public override string Rules => Charades ? "Everyone but you can read the card on your head. They act it out without a word, and you guess it." : "Everyone but you can read the card on your head. Ask yes or no questions until you know who or what you are.";
        public override MiniOption[] Options => choices;
        public override int Least => 2;
        public override bool Bots => false;
        public override bool OnMap => true;
        public override int MapSpots => 8;
        public override bool JoinsLate => true;
        public override float Length => new[] { 180f, 300f, 480f, 720f }[Option(2)];

        public override MiniArena Build(System.Random random, int players)
        {
            MiniArena arena = new MiniArena { reach = 15f, height = 8f, floor = -6f, look = new Vector3(0f, 1f, 0f) };
            arena.Of(MiniStuff.Planks).Round(new Vector3(0f, -0.5f, 0f), 20f, 1f, wood).Of(MiniStuff.Fabric, 0.01f);
            arena.Round(new Vector3(0f, 0.01f, 0f), 11f, 0.03f, rug, MiniShape.Round, true);
            arena.Round(new Vector3(0f, 0.02f, 0f), 9.6f, 0.03f, rugLight, MiniShape.Round, true);
            arena.Round(new Vector3(0f, 0.03f, 0f), 9f, 0.03f, rug, MiniShape.Round, true);
            const int sides = 16;
            for (int i = 0; i < sides; i++)
            {
                float angle = (i + 0.5f) * Mathf.PI * 2f / sides, turn = angle * Mathf.Rad2Deg;
                Vector3 way = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                arena.Of(MiniStuff.Paper).Box(way * 9.9f + Vector3.up * 1.7f, new Vector3(4.1f, 3.4f, 0.3f), i % 4 == 0 ? new Color32(70, 82, 112, 255) : blue, turn);
                arena.Of(MiniStuff.Wood, 0.015f).Box(way * 9.72f + Vector3.up * 0.5f, new Vector3(4f, 1f, 0.12f), wood, turn, true).Box(way * 9.7f + Vector3.up * 1.05f, new Vector3(4f, 0.1f, 0.18f), cream, turn, true).Box(way * 9.7f + Vector3.up * 0.1f, new Vector3(4f, 0.2f, 0.18f), cream, turn, true).Box(way * 9.72f + Vector3.up * 3.35f, new Vector3(4f, 0.16f, 0.24f), cream, turn, true);
                for (int n = -1; n < 2; n++)
                    arena.Box(way * 9.655f + Quaternion.Euler(0f, turn, 0f) * Vector3.right * (n * 1.25f) + Vector3.up * 0.6f, new Vector3(1.05f, 0.62f, 0.03f), wood, turn, true);
                if (i % 4 == 0)
                {
                    int scene = i / 4 % 3;
                    arena.Model("painting" + scene, () => MiniFurniture.Painting(2.1f, 1.45f, scene), way * 9.74f + Vector3.up * 2.2f, turn);
                }
                else if (i % 2 == 0)
                {
                    arena.Of(MiniStuff.Hidden).Round(way * 8.9f + Vector3.up * 0.9f, 0.12f, 1.8f, night).Model("floor lamp", () => MiniFurniture.FloorLamp(night), way * 8.9f);
                    arena.lamps.Add((way * 8.9f + Vector3.up * 1.9f, 4.2f));
                }
                else
                {
                    bool green = i % 3 == 0;
                    arena.Of(MiniStuff.Hidden).Box(way * 7.6f + Vector3.up * 0.3f, new Vector3(1.9f, 0.6f, 0.8f), rug, turn).Model(green ? "green sofa" : "red sofa", () => MiniFurniture.Sofa(1.95f, green ? leaf : rug, wood), way * 7.6f, turn);
                    arena.Model("plant" + green, () => MiniFurniture.Plant(green ? cream : blue), way * 9.1f, i * 50f);
                }
            }
            arena.Of(MiniStuff.Wood, 0.02f).Box(Vector3.up * 3.42f, new Vector3(19.4f, 0.24f, 0.26f), wood, 0f, true).Box(Vector3.up * 3.42f, new Vector3(0.26f, 0.23f, 19.4f), wood, 0f, true);
            arena.Model("big lamp", () => MiniFurniture.HangingLamp(0.35f), Vector3.up * 2.66f);
            arena.lamps.Add((Vector3.up * 2.6f, 7f));
            arena.Ring(Mathf.Max(players + 2, 8), 3.6f, 0f);
            return arena.Of(MiniStuff.Wood, 0.03f).Stand(new Vector3(0f, 4.4f, -12.6f), 9f, 4f);
        }

        #region Host
        public override void Begin()
        {
            cards.Clear();
            since.Clear();
            guessed.Clear();
            used.Clear();
            Reply = "";
            foreach (MiniPlayer player in Match.Roster)
                if (player.playing)
                    Deal(player);
        }

        private void Deal(MiniPlayer player)
        {
            int[] words = (Charades && Option(1) == 0 ? PartyWords.Set(5).Concat(PartyWords.Set(0)).Concat(PartyWords.Set(2)) :
                Option(1) == 0 ? Enumerable.Range(0, 5).SelectMany(PartyWords.Set) : PartyWords.Set(Option(1) - 1)).ToArray();
            int[] left = words.Where(word => !used.Contains(word)).ToArray();
            if (left.Length == 0)
            {
                used.RemoveAll(word => !cards.ContainsValue(word));
                left = words.Where(word => !used.Contains(word)).ToArray();
            }
            int dealt = Pick(left);
            used.Add(dealt);
            cards[player.actor] = dealt;
            since[player.actor] = Match.Clock;
            known = ++deal;
            knownIn = Match.Built;
            Renew();
            Match.Changed();
        }

        protected override void TellSecret(MiniPlayer player)
        {
            if (player.actor == Match.world.Me)
                return;
            KeyValuePair<int, int>[] others = cards.Where(card => card.Key != player.actor && Match.Find(card.Key)?.playing == true).ToArray();
            Match.Tell(player.actor, writer =>
            {
                writer.Write(Cards);
                writer.Write(deal);
                writer.Write((byte)others.Length);
                foreach (KeyValuePair<int, int> card in others)
                {
                    writer.Write((ushort)card.Key);
                    writer.Write((ushort)card.Value);
                }
            });
        }

        private void TellAnswer(MiniPlayer player, byte how, int word) => Match.Tell(player.actor, writer =>
        {
            writer.Write(Answer);
            writer.Write(how);
            writer.Write((ushort)word);
        });

        protected override void Did(MiniPlayer from, byte what, BinaryReader reader)
        {
            if (!from.In || !cards.TryGetValue(from.actor, out int word))
                return;
            switch (what)
            {
                case Guess:
                    string text = ReadText(reader);
                    if (text.Length > MostLetters || guessed.TryGetValue(from.actor, out float last) && Match.Clock < last + 1.2f)
                        return;
                    guessed[from.actor] = Match.Clock;
                    int right = PartyWords.Judge(text, word);
                    if (right == 2)
                        Knew(from, word, null);
                    else
                        TellAnswer(from, (byte)right, 0);
                    return;
                case Skip:
                    if (Match.Clock < since[from.actor] + 5f)
                        return;
                    TellAnswer(from, 3, word);
                    Match.Note(NoteSkipped, from.actor);
                    Deal(from);
                    return;
                case Yes:
                    MiniPlayer said = Match.Find(reader.ReadUInt16());
                    if (said == null || said == from || !said.In || !cards.TryGetValue(said.actor, out int theirs) || Match.Clock < since[said.actor] + 5f)
                        return;
                    Knew(said, theirs, from);
                    return;
            }
        }

        private void Knew(MiniPlayer player, int word, MiniPlayer from)
        {
            TellAnswer(player, 2, word);
            Match.Score(player, 1);
            Match.Note(from == null ? NoteKnew : NoteSaidYes, player.actor, from?.actor ?? 0);
            Deal(player);
        }

        public override void Spawned(MiniPlayer player)
        {
            base.Spawned(player);
            Deal(player);
        }

        public override void Gone(MiniPlayer player)
        {
            base.Gone(player);
            cards.Remove(player.actor);
        }

        // Nobody here knows what was on your own head, and a card that did not get here is dealt again too
        public override void TakeOver()
        {
            since.Clear();
            guessed.Clear();
            used.Clear();
            cards.Remove(Match.world.Me);
            used.AddRange(cards.Values);
            foreach (MiniPlayer player in Match.Roster)
                if (player.playing && !cards.ContainsKey(player.actor))
                    Deal(player);
                else
                    since[player.actor] = Match.Clock;
            Renew();
        }

        public override void Tick(float delta)
        {
            if (Match.CountPlaying < 2)
            {
                Match.EndRound(Top());
                return;
            }
            TellSecrets();
        }
        #endregion

        #region Everyone
        protected override bool Missing => !Knows;

        public void Say(string text)
        {
            text = text.Trim();
            if (text.Length > 0)
                Match.Act(writer =>
                {
                    writer.Write(Guess);
                    WriteText(writer, text.Length > MostLetters ? text.Substring(0, MostLetters) : text);
                });
        }

        public void SkipCard() => Match.Act(writer => writer.Write(Skip));

        /// <summary>Someone said out loud what is on his head, and was right.</summary>
        public void SayYes(int actor) => Match.Act(writer =>
        {
            writer.Write(Yes);
            writer.Write((ushort)actor);
        });

        public override void Told(BinaryReader reader)
        {
            byte kind = reader.ReadByte();
            if (kind == Answer)
            {
                int how = reader.ReadByte(), word = reader.ReadUInt16();
                MiniMatch.Check(how < 4 && word < PartyWords.All.Length);
                Reply = how == 0 ? "No, that is not it" : how == 1 ? "Close" : how == 2 ? $"Yes, {PartyWords.Of(word)}" : $"It was {PartyWords.Of(word)}";
                RepliedAt = Match.world.Now;
                return;
            }
            MiniMatch.Check(kind == Cards);
            ushort sent = reader.ReadUInt16();
            int count = reader.ReadByte();
            MiniMatch.Check(count <= MiniMatch.MostPlayers + MiniMatch.MostBots);
            Dictionary<int, int> got = new Dictionary<int, int>();
            for (int i = 0; i < count; i++)
            {
                int actor = reader.ReadUInt16(), word = reader.ReadUInt16();
                MiniMatch.Check(actor != Match.world.Me && word < PartyWords.All.Length);
                got[actor] = word;
            }
            if (Match.Hosting)
                return;
            cards.Clear();
            foreach (KeyValuePair<int, int> card in got)
                cards[card.Key] = card.Value;
            known = sent;
            knownIn = Match.Built;
        }

        public override void Write(BinaryWriter writer) => writer.Write(deal);
        public override void Read(BinaryReader reader) => deal = reader.ReadUInt16();
        #endregion

        public override string Status(MiniPlayer me) => me == null ? "" : Match.world.Now < RepliedAt + 3f && RepliedAt > 0f ? Reply : Charades ? "Act for the others, no talking" : "Ask what you are";
        public override string Shout(MiniPlayer me) => Reply.StartsWith("Yes") && Match.world.Now < RepliedAt + 2f ? Reply : null;
        public override string Note(byte code, string a, string b, int number) => code == NoteKnew ? $"{a} guessed right" : code == NoteSkipped ? $"{a} took another card" : code == NoteSaidYes ? $"{b} heard {a} get it right" : null;
        public override string NoteSound(byte code) => code == NoteSkipped ? "click" : "clang";
        public override string Points(MiniPlayer player) => player.points == 1 ? "1 card" : $"{player.points} cards";
    }
}
