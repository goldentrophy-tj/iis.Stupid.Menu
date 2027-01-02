/*
 * ii's Stupid Menu  Modules/Classes/Minigames/Party/MiniDrawAndGuess.cs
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
    public sealed class MiniDrawAndGuess : PartyMode
    {
        public enum Step : byte { Wait, Pick, Draw, Show }

        private const byte ActPick = 1, ActInk = 2, ActWipe = 3, ActGuess = 4, Choices = 1, Word = 2, Ink = 3, Answer = 4;
        private const byte NoteTurn = MiniMatch.OwnNotes, NoteKnew = MiniMatch.OwnNotes + 1, NoteGone = MiniMatch.OwnNotes + 2;
        private const float PickTime = 12f, ShowTime = 6f, WaitTime = 2f;
        public const int MostLetters = 40, MostInk = 6000, Wide = 800, High = 600;
        private const int PerPacket = 180, PerSecond = 500;
        public static readonly Vector3 BoardAt = new Vector3(0f, 2.75f, 7.6f), BoardSize = new Vector3(4.8f, 3.6f, 0.1f);

        private static readonly Color32 floor = new Color32(146, 108, 78, 255), stage = new Color32(96, 66, 52, 255), curtain = new Color32(160, 44, 56, 255), fold = new Color32(128, 32, 46, 255), gold = new Color32(232, 184, 84, 255), seat = new Color32(70, 96, 132, 255), wall = new Color32(54, 52, 72, 255), pale = new Color32(238, 234, 224, 255);

        private static readonly MiniOption[] choices =
        {
            new MiniOption("Drawing time", 1, "50 sec", "80 sec", "120 sec"),
            new MiniOption("Turns each", 0, "1", "2", "3"),
            new MiniOption("Words", 0, "Mixed", "Animals", "Food", "People", "Things"),
            new MiniOption("Hints", 0, "Some letters", "Only the length", "None")
        };

        private readonly Dictionary<int, int> turns = new Dictionary<int, int>();
        private readonly HashSet<int> knew = new HashSet<int>();
        private readonly Dictionary<int, float> guessed = new Dictionary<int, float>();
        private readonly List<int> used = new List<int>();
        private readonly List<uint> ink = new List<uint>();
        private readonly int[] offers = new int[3];
        private readonly Queue<(int target, int at)> resend = new Queue<(int, int)>();
        private byte turn, sheet, wordTurn, letters;
        private ushort shownWord;
        private int word = -1, sent, total, wordIn;
        private float until, began, sendAt, budget;
        private string hint = "";

        public int Drawer { get; private set; }
        public Step Now { get; private set; }
        public bool Drawing => Drawer == Match.world.Me && Now == Step.Draw;
        /// <summary>The lines of this drawing so far. See Pack.</summary>
        public IReadOnlyList<uint> Lines => ink;
        /// <summary>Another number means the board was wiped.</summary>
        public int Sheet => turn << 8 | sheet;
        public string Hint => hint;
        public float TimeLeft => Mathf.Max(0f, until - Match.Clock);
        public string Reply { get; private set; } = "";
        public float RepliedAt { get; private set; }
        private bool Knows => wordTurn == turn && wordIn == Match.Built;
        private bool KnowsWord(int actor) => actor == Drawer || knew.Contains(actor);

        /// <summary>The three words to pick from, or null when it is not your turn to pick.</summary>
        public string[] Offers => Drawer == Match.world.Me && Now == Step.Pick && Knows ? offers.Select(PartyWords.Of).ToArray() : null;
        /// <summary>The word when you may know it, or null.</summary>
        public string WordForYou => Now == Step.Show && shownWord > 0 ? PartyWords.Of(shownWord - 1) : Now == Step.Draw && Knows && KnowsWord(Match.world.Me) && word >= 0 ? PartyWords.Of(word) : null;

        public override string Name => "Draw and Guess";
        public override string Rules => "One player draws a secret word. Say or type what it is. The faster you are, the more points you get.";
        public override MiniOption[] Options => choices;
        public override int Least => 2;
        public override bool Bots => false;
        public override bool JoinsLate => true;
        private float DrawTime => new[] { 50f, 80f, 120f }[Option(0)];
        // Enough for some more players who come in late
        public override float Length => (Match.CountPlaying + 4) * (Option(1) + 1) * (DrawTime + PickTime + ShowTime + WaitTime);

        #region Ink
        /// <summary>A point on the board in one number. start means no line from the point before.</summary>
        public static uint Pack(int x, int y, int color, int size, bool start) => (uint)(Mathf.Clamp(x, 0, Wide - 1) | Mathf.Clamp(y, 0, High - 1) << 10 | (color & 15) << 20 | (size & 3) << 24) | (start ? 1u << 26 : 0u);

        public static void Unpack(uint point, out int x, out int y, out int color, out int size, out bool start)
        {
            x = (int)(point & 1023);
            y = (int)(point >> 10 & 1023);
            color = (int)(point >> 20 & 15);
            size = (int)(point >> 24 & 3);
            start = (point >> 26 & 1) != 0;
        }

        private static List<uint> ReadInk(BinaryReader reader)
        {
            int count = reader.ReadByte();
            MiniMatch.Check(count <= PerPacket);
            List<uint> points = new List<uint>(count);
            for (int i = 0; i < count; i++)
            {
                uint point = reader.ReadUInt32();
                Unpack(point, out int x, out int y, out int color, out _, out _);
                MiniMatch.Check(point < 1u << 27 && x < Wide && y < High && color < Colors.Length);
                points.Add(point);
            }
            return points;
        }

        public static readonly Color32[] Colors =
        {
            new Color32(28, 28, 34, 255), new Color32(226, 54, 52, 255), new Color32(244, 142, 42, 255), new Color32(250, 212, 60, 255), new Color32(74, 176, 84, 255), new Color32(40, 112, 58, 255), new Color32(92, 190, 240, 255), new Color32(46, 86, 204, 255),
            new Color32(146, 82, 206, 255), new Color32(244, 130, 180, 255), new Color32(138, 88, 52, 255), new Color32(244, 196, 156, 255), new Color32(136, 142, 154, 255), new Color32(250, 250, 248, 255)
        };
        public static readonly float[] Sizes = { 3f, 7f, 14f, 32f };
        #endregion

        #region Arena
        public override MiniArena Build(System.Random random, int players)
        {
            MiniArena arena = new MiniArena { reach = 16f, height = 9f, floor = -6f, look = BoardAt };
            arena.Box(new Vector3(0f, -0.5f, -2f), new Vector3(18f, 1f, 16f), floor);
            arena.Box(new Vector3(0f, -0.2f, 7f), new Vector3(18f, 1.6f, 4f), stage);
            arena.Box(new Vector3(0f, 0.5f, 5.05f), new Vector3(18f, 0.2f, 0.16f), gold, 0f, true);
            arena.Box(new Vector3(0f, 3.4f, 9.1f), new Vector3(18f, 7.6f, 0.3f), wall);
            for (int i = -1; i < 2; i += 2)
            {
                arena.Box(new Vector3(i * 9.1f, 2.4f, -0.5f), new Vector3(0.3f, 5.6f, 19.4f), wall);
                for (int n = 0; n < 6; n++)
                    arena.Box(new Vector3(i * (4.1f + n * 0.85f), 3.5f, 8.5f - n % 2 * 0.2f), new Vector3(0.86f, 6f, 0.5f), n % 2 == 0 ? curtain : fold);
                arena.Box(new Vector3(i * (BoardSize.x * 0.5f + 0.1f), BoardAt.y, BoardAt.z + 0.03f), new Vector3(0.2f, BoardSize.y + 0.4f, 0.24f), gold);
                arena.Box(new Vector3(0f, BoardAt.y + i * (BoardSize.y * 0.5f + 0.1f), BoardAt.z + 0.03f), new Vector3(BoardSize.x + 0.4f, 0.2f, 0.24f), gold);
                arena.Box(new Vector3(i * 1.8f, 1.05f, BoardAt.z + 0.4f), new Vector3(0.2f, 1.6f, 0.2f), stage);
                arena.Box(new Vector3(i * 7f, 0.2f, 4.6f), new Vector3(2f, 0.4f, 0.9f), stage);
            }
            arena.Box(new Vector3(0f, 6.9f, 8f), new Vector3(17.6f, 1f, 0.9f), curtain);
            arena.Box(BoardAt + Vector3.forward * 0.06f, new Vector3(BoardSize.x, BoardSize.y, 0.08f), pale);
            arena.Box(new Vector3(0f, 1.6f, -10f), new Vector3(18.4f, 4.2f, 0.3f), wall);

            for (int row = 0; row < 3; row++)
            {
                float z = -1.6f - row * 2.6f, high = row * 0.4f;
                if (row > 0)
                    arena.Box(new Vector3(0f, high * 0.5f, z - 0.2f), new Vector3(17.8f, high, 2.6f), row == 1 ? stage : floor);
                for (int i = 0; i < 7; i++)
                {
                    float x = (i - 3) * 2.2f;
                    arena.Box(new Vector3(x, high + 0.18f, z - 0.55f), new Vector3(1.3f, 0.36f, 0.7f), seat).Box(new Vector3(x, high + 0.55f, z - 0.95f), new Vector3(1.3f, 0.75f, 0.16f), seat);
                    arena.spawns.Add(new Vector3(x, high, z + 0.35f));
                }
            }
            return arena.Stand(new Vector3(0f, 4.6f, -12.4f), 10f, 3.6f);
        }

        private static readonly Vector3 drawSpot = new Vector3(0f, 0.6f, 5.9f);
        #endregion

        #region Host
        public override void Begin()
        {
            turns.Clear();
            used.Clear();
            foreach (MiniPlayer player in Match.Roster)
                if (player.playing)
                    turns[player.actor] = 0;
            Reply = "";
            turn = 0;
            Clean();
            Drawer = 0;
            Now = Step.Wait;
            until = 1f;
        }

        private void Clean()
        {
            knew.Clear();
            guessed.Clear();
            ink.Clear();
            resend.Clear();
            sent = total = shownWord = 0;
            sheet = letters = 0;
            hint = "";
            word = -1;
        }

        private int Turns(MiniPlayer player) => turns.TryGetValue(player.actor, out int taken) ? taken : 0;

        private void NextTurn()
        {
            MiniPlayer next = null;
            foreach (MiniPlayer player in Match.Roster)
                if (player.In && Turns(player) <= Option(1) && (next == null || Turns(player) < Turns(next) || Turns(player) == Turns(next) && player.number < next.number))
                    next = player;
            if (next == null)
            {
                Match.EndRound(Top());
                return;
            }
            Clean();
            turn++;
            turns[next.actor] = Turns(next) + 1;
            Drawer = next.actor;
            int[] left = Words.Where(one => !used.Contains(one)).ToArray();
            if (left.Length < 3)
            {
                used.Clear();
                left = Words.ToArray();
            }
            for (int i = 0; i < 3; i++)
            {
                offers[i] = Pick(left);
                left = left.Where(one => one != offers[i]).ToArray();
            }
            used.AddRange(offers);
            (wordTurn, wordIn) = (turn, Match.Built);
            Go(Step.Pick, PickTime);
            Renew();
            Match.Put(next, drawSpot);
            Match.Note(NoteTurn, next.actor);
        }

        private IEnumerable<int> Words => Option(2) == 0 ? Enumerable.Range(0, 4).SelectMany(PartyWords.Set) : PartyWords.Set(Option(2) - 1);

        private void Go(Step step, float time)
        {
            Now = step;
            began = Match.Clock;
            until = Match.Clock + time;
            Match.Changed();
        }

        private void Choose(int choice)
        {
            word = offers[choice];
            hint = Option(3) == 2 ? "" : PartyWords.Hint(word, 0, 0);
            Go(Step.Draw, DrawTime);
            Renew();
        }

        private void Reveal()
        {
            shownWord = (ushort)(word + 1);
            Go(Step.Show, ShowTime);
            if (Match.Find(Drawer) is MiniPlayer drawer && drawer.In)
                Match.Put(drawer, Match.SpawnOf(drawer.number));
        }

        public override void Tick(float delta)
        {
            if (Match.CountPlaying < 2)
            {
                Match.EndRound(Top());
                return;
            }
            budget = Mathf.Min(budget + PerSecond * delta, PerSecond);
            bool over = Match.Clock >= until;
            switch (Now)
            {
                case Step.Wait when over:
                    NextTurn();
                    return;
                case Step.Pick when over:
                    Choose(Match.Random.Next(3));
                    break;
                case Step.Draw:
                    if (over || In.All(player => KnowsWord(player.actor)))
                    {
                        Reveal();
                        break;
                    }
                    int open = Option(3) != 0 ? 0 : (int)((Match.Clock - began) / (DrawTime * 0.28f));
                    if (open != letters)
                    {
                        letters = (byte)open;
                        hint = PartyWords.Hint(word, letters, turn * 31 + 7);
                        Match.Changed();
                    }
                    break;
                case Step.Show when over:
                    Go(Step.Wait, WaitTime);
                    break;
            }
            TellSecrets();
            SendInk();
        }

        protected override void TellSecret(MiniPlayer player)
        {
            if (player.actor == Match.world.Me)
                return;
            if (player.actor == Drawer && Now == Step.Pick)
                Match.Tell(player.actor, writer =>
                {
                    writer.Write(Choices);
                    writer.Write(turn);
                    foreach (int offer in offers)
                        writer.Write((ushort)offer);
                });
            else if (Now == Step.Draw && KnowsWord(player.actor))
                Match.Tell(player.actor, writer =>
                {
                    writer.Write(Word);
                    writer.Write(turn);
                    writer.Write((ushort)word);
                });
        }

        protected override void Asked(MiniPlayer player)
        {
            base.Asked(player);
            if (player.actor == Match.world.Me || resend.Any(one => one.target == player.actor))
                return;
            for (int at = 0; at < sent; at += PerPacket)
                resend.Enqueue((player.actor, at));
        }

        private void SendInk()
        {
            if (Match.world.Now < sendAt || sent >= ink.Count && resend.Count == 0)
                return;
            sendAt = Match.world.Now + 0.1f;
            bool old = resend.Count > 0;
            (int target, int at) = old ? resend.Dequeue() : (0, sent);
            int count = Mathf.Min(PerPacket, (old ? sent : ink.Count) - at);
            if (count <= 0)
                return;
            Match.Tell(target, writer =>
            {
                writer.Write(Ink);
                writer.Write(turn);
                writer.Write(sheet);
                writer.Write((ushort)at);
                writer.Write((byte)count);
                for (int i = 0; i < count; i++)
                    writer.Write(ink[at + i]);
            });
            if (old)
                return;
            sent = total = at + count;
        }

        protected override void Did(MiniPlayer from, byte what, BinaryReader reader)
        {
            if (!from.In || reader.ReadByte() != turn)
                return;
            bool draws = from.actor == Drawer;
            switch (what)
            {
                case ActPick when draws && Now == Step.Pick:
                    int choice = reader.ReadByte();
                    MiniMatch.Check(choice < 3);
                    Choose(choice);
                    return;
                case ActInk when draws && Now == Step.Draw:
                    if (reader.ReadByte() != sheet)
                        return;
                    List<uint> points = ReadInk(reader);
                    // What is drawn here already is only added once
                    if (from.actor == Match.world.Me || points.Count > budget || ink.Count + points.Count > MostInk)
                        return;
                    budget -= points.Count;
                    ink.AddRange(points);
                    return;
                case ActWipe when draws && Now == Step.Draw:
                    if (from.actor == Match.world.Me || reader.ReadByte() != (byte)(sheet + 1))
                        return;
                    WipeHere();
                    Match.Changed();
                    return;
                case ActGuess when !draws && Now == Step.Draw && !knew.Contains(from.actor):
                    string text = ReadText(reader);
                    if (text.Length > MostLetters || guessed.TryGetValue(from.actor, out float last) && Match.Clock < last + 0.8f)
                        return;
                    guessed[from.actor] = Match.Clock;
                    int right = PartyWords.Judge(text, word);
                    if (right == 2)
                        Knew(from);
                    Match.Tell(from.actor, writer =>
                    {
                        writer.Write(Answer);
                        writer.Write((byte)right);
                    });
                    return;
            }
        }

        private void Knew(MiniPlayer player)
        {
            Match.Score(player, 50 + Mathf.RoundToInt(50f * Mathf.Clamp01(TimeLeft / DrawTime)) + (knew.Count == 0 ? 20 : 0));
            if (Match.Find(Drawer) is MiniPlayer drawer)
                Match.Score(drawer, Mathf.RoundToInt(100f / Mathf.Max(1, Match.CountIn - 1)));
            knew.Add(player.actor);
            Renew();
            Match.Note(NoteKnew, player.actor);
        }

        public override void Spawned(MiniPlayer player)
        {
            base.Spawned(player);
            turns[player.actor] = Match.Roster.Where(other => other.In && other != player).Select(Turns).DefaultIfEmpty().Min();
        }

        public override void Gone(MiniPlayer player)
        {
            base.Gone(player);
            turns.Remove(player.actor);
            if (player.actor != Drawer || Now != Step.Pick && Now != Step.Draw || !Match.Hosting)
                return;
            Match.Note(NoteGone, player.actor);
            if (Now == Step.Draw)
                Reveal();
            else
                Go(Step.Wait, WaitTime);
        }

        // The word went away with the old host, so the next one draws. Who was drawing gets his turn back.
        public override void TakeOver()
        {
            if ((Now == Step.Pick || Now == Step.Draw) && Match.Find(Drawer) is MiniPlayer drawer)
            {
                turns[Drawer] = Mathf.Max(0, Turns(drawer) - 1);
                Match.Put(drawer, Match.SpawnOf(drawer.number));
            }
            Clean();
            Drawer = 0;
            turn++;
            Go(Step.Wait, WaitTime);
        }
        #endregion

        #region Everyone
        protected override bool Missing => Drawer == Match.world.Me && Now == Step.Pick && !Knows || Now == Step.Draw && KnowsWord(Match.world.Me) && (!Knows || word < 0) || (Now == Step.Draw || Now == Step.Show) && Drawer != Match.world.Me && ink.Count < total;

        private void WipeHere()
        {
            sheet++;
            ink.Clear();
            resend.Clear();
            sent = total = 0;
        }

        public void ChooseWord(int choice) => Match.Act(writer =>
        {
            writer.Write(ActPick);
            writer.Write(turn);
            writer.Write((byte)choice);
        });

        /// <summary>Puts new points of yours on the board and sends them. At most 60 at a time.</summary>
        public void Draw(List<uint> points)
        {
            if (!Drawing || points.Count == 0 || ink.Count + points.Count > MostInk)
                return;
            ink.AddRange(points);
            Match.Act(writer =>
            {
                writer.Write(ActInk);
                writer.Write(turn);
                writer.Write(sheet);
                writer.Write((byte)points.Count);
                foreach (uint point in points)
                    writer.Write(point);
            });
        }

        public void Wipe()
        {
            if (!Drawing || ink.Count == 0)
                return;
            WipeHere();
            Match.Changed();
            Match.Act(writer =>
            {
                writer.Write(ActWipe);
                writer.Write(turn);
                writer.Write(sheet);
            });
        }

        public void Say(string text)
        {
            text = text.Trim();
            if (text.Length > 0)
                Match.Act(writer =>
                {
                    writer.Write(ActGuess);
                    writer.Write(turn);
                    WriteText(writer, text.Length > MostLetters ? text.Substring(0, MostLetters) : text);
                });
        }

        public override void Told(BinaryReader reader)
        {
            byte kind = reader.ReadByte();
            if (kind == Answer)
            {
                int how = reader.ReadByte();
                MiniMatch.Check(how < 3);
                Reply = how == 0 ? "No, that is not it" : how == 1 ? "Close" : "Yes";
                RepliedAt = Match.world.Now;
                return;
            }
            byte of = reader.ReadByte();
            if (Match.Hosting)
                return;
            switch (kind)
            {
                case Choices:
                case Word:
                    int[] words = new int[kind == Word ? 1 : 3];
                    for (int i = 0; i < words.Length; i++)
                    {
                        words[i] = reader.ReadUInt16();
                        MiniMatch.Check(words[i] < PartyWords.All.Length);
                    }
                    if (kind == Word)
                        word = words[0];
                    else
                        words.CopyTo(offers, 0);
                    (wordTurn, wordIn) = (of, Match.Built);
                    return;
                case Ink:
                    byte on = reader.ReadByte();
                    int at = reader.ReadUInt16();
                    List<uint> points = ReadInk(reader);
                    MiniMatch.Check(at + points.Count <= MostInk);
                    // You see your own lines before the host does
                    if (of != turn || Drawer == Match.world.Me)
                        return;
                    if (on == (byte)(sheet + 1))
                        WipeHere();
                    // What is missing in between comes again later
                    if (on != sheet || at > ink.Count)
                        return;
                    ink.AddRange(points.Skip(ink.Count - at));
                    return;
                default:
                    MiniMatch.Check(false);
                    return;
            }
        }

        public override void Write(BinaryWriter writer)
        {
            writer.Write(turn);
            writer.Write(sheet);
            writer.Write((byte)Now);
            writer.Write((ushort)Drawer);
            writer.Write(until);
            writer.Write(shownWord);
            writer.Write((ushort)total);
            WriteText(writer, hint);
            MiniPlayer[] playing = Match.Roster.Where(player => player.playing).ToArray();
            writer.Write((byte)playing.Length);
            foreach (MiniPlayer player in playing)
            {
                writer.Write((ushort)player.actor);
                writer.Write((byte)(Turns(player) << 1 | (knew.Contains(player.actor) ? 1 : 0)));
            }
        }

        public override void Read(BinaryReader reader)
        {
            byte sentTurn = reader.ReadByte(), sentSheet = reader.ReadByte(), step = reader.ReadByte();
            int drawer = reader.ReadUInt16();
            float sentUntil = reader.ReadSingle();
            ushort shown = reader.ReadUInt16();
            int sentTotal = reader.ReadUInt16();
            string sentHint = ReadText(reader);
            int count = reader.ReadByte();
            MiniMatch.Check(step <= (byte)Step.Show && sentUntil >= 0f && sentUntil < 36000f && shown <= PartyWords.All.Length && sentTotal <= MostInk && sentHint.Length <= MostLetters && sentHint.IndexOf('<') < 0 && count <= MiniMatch.MostPlayers + MiniMatch.MostBots);
            Dictionary<int, int> flags = new Dictionary<int, int>();
            for (int i = 0; i < count; i++)
                flags[reader.ReadUInt16()] = reader.ReadByte();

            bool mine = drawer == Match.world.Me && sentTurn == turn && wordIn == Match.Built;
            if (sentTurn != turn || sentSheet != sheet && !(mine && (byte)(sheet - sentSheet) < 100))
            {
                if (sentTurn != turn)
                    word = -1;
                ink.Clear();
                sheet = sentSheet;
            }
            turn = sentTurn;
            (Now, Drawer, until, shownWord, total, hint) = ((Step)step, drawer, sentUntil, shown, sentTotal, sentHint);
            turns.Clear();
            knew.Clear();
            foreach (KeyValuePair<int, int> flag in flags)
            {
                turns[flag.Key] = flag.Value >> 1;
                if ((flag.Value & 1) != 0)
                    knew.Add(flag.Key);
            }
        }
        #endregion

        public override string Status(MiniPlayer me)
        {
            string time = $"  {Mathf.CeilToInt(TimeLeft)}";
            switch (Now)
            {
                case Step.Pick: return (Drawer == Match.world.Me ? "Pick a word" : "A word is being picked") + time;
                case Step.Draw: return WordForYou is string known ? (Drawing ? $"Draw: {known}" : $"It is {known}") + time : (hint == "" ? "What is it?" : Spaced(hint)) + time;
                case Step.Show: return WordForYou is string shown ? $"It was {shown}" : "";
                default: return "";
            }
        }

        /// <summary>A hint with room between the letters.</summary>
        public static string Spaced(string hint) => string.Join(" ", hint.Select(letter => letter == ' ' ? " " : letter.ToString()));

        public override string Shout(MiniPlayer me) => me == null ? null : Match.world.Now < RepliedAt + 1.5f && RepliedAt > 0f && Now != Step.Pick ? Reply : Now == Step.Pick && Drawer == Match.world.Me ? "Your turn to draw" : null;
        public override string Note(byte code, string a, string b, int number) => code == NoteTurn ? $"{a} will draw now" : code == NoteKnew ? $"{a} got it" : code == NoteGone ? $"{a} left while drawing" : null;
        public override string NoteSound(byte code) => code == NoteKnew ? "clang" : code == NoteTurn ? "beep" : null;
    }
}
