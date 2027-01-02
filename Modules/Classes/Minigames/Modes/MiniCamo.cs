/*
 * ii's Stupid Menu  Modules/Classes/Minigames/Modes/MiniCamo.cs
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
using UnityEngine;

namespace iiMenu.Modules.Classes.Minigames.Modes
{
    public sealed class MiniCamo : MiniMode
    {
        private const byte Hider = 1, Seeker = 2, Found = MiniMatch.OwnNotes, Wrong = MiniMatch.OwnNotes + 1, NewSeeker = MiniMatch.OwnNotes + 2, Left = MiniMatch.OwnNotes + 3;
        private const byte FillWord = 1, DotsWord = 2;
        public const int MostInPacket = 60;
        public const float GuessReach = 40f;
        private static readonly float[] paintTimes = { 45f, 75f, 120f, 180f }, seekTimes = { 120f, 180f, 300f }, waits = { 2f, 4f, 8f };
        private static readonly MiniOption[] options =
        {
            new MiniOption("Time to paint", 1, "45 s", "75 s", "2 min", "3 min"),
            new MiniOption("Time to seek", 1, "2 min", "3 min", "5 min"),
            new MiniOption("Between guesses", 1, "2 s", "4 s", "8 s"),
            new MiniOption("Who is found", 0, "Seeks too", "Is out")
        };

        public override string Name => "Camo Hide and Seek";
        public override string Rules => "Paint your gorilla like the wall behind you and hold still. Seekers point at you and pull the trigger to find you.";
        public override MiniOption[] Options => options;
        public override int Least => 2;
        // A bot can not see whether someone looks like the wall
        public override bool Bots => false;
        public override bool OnMap => true;
        public override int MapSpots => 8;
        private float PaintTime => paintTimes[Option(0)];
        public override float Length => PaintTime + seekTimes[Option(1)];
        public float Wait => waits[Option(2)];
        public bool Painting => Match.Phase == MiniPhase.Playing && Match.Clock < PaintTime;

        /// <summary>What everyone has painted on, by actor.</summary>
        public readonly Dictionary<int, MiniCoat> Coats = new Dictionary<int, MiniCoat>();
        private bool released;

        public bool Hides(MiniPlayer player) => player.In && player.team == Hider;
        public bool CanPaint => Painting && Match.Clock > 1f && Match.Mine is MiniPlayer me && Hides(me);
        public bool CanGuess => Match.Phase == MiniPhase.Playing && !Painting && Match.Mine is MiniPlayer me && me.In && me.team == Seeker;

        public override MiniArena Build(System.Random random, int players) => MiniRooms.Build(random, players > 9 ? 5 : players > 4 ? 4 : 3, true);

        #region Host
        public override void Begin()
        {
            Coats.Clear();
            released = false;
            int seekers = Mathf.Max(1, (Match.CountPlaying + 3) / 5);
            foreach (MiniPlayer player in Match.Roster)
            {
                if (!player.playing)
                    continue;
                player.team = player.number < seekers ? Seeker : Hider;
                player.own[0] = player.team == Seeker ? 1f : 0f;
                if (player.team == Seeker && !Match.OnMap)
                    Match.Put(player, Arena.stand);
            }
        }

        public override void TakeOver() => released = Match.Clock > PaintTime + 1f;
        public override bool CanHit(MiniPlayer target, MiniPlayer from) => false;
        public override void Fell(MiniPlayer player) => Match.Put(player, player.team == Seeker && Painting ? Arena.stand : Match.SpawnOf(player.number));

        private int Hidden()
        {
            int count = 0;
            foreach (MiniPlayer player in Match.Roster)
                if (Hides(player))
                    count++;
            return count;
        }

        public override void Tick(float delta)
        {
            if (!released && !Painting)
            {
                released = true;
                foreach (MiniPlayer player in Match.Roster)
                    if (player.In && player.team == Seeker && !Match.OnMap)
                        Match.Put(player, Match.SpawnOf(player.number));
            }
            int hidden = Hidden();
            if (hidden == 0)
            {
                Match.EndRound(Match.Where(player => player.playing && player.own[0] == 1f));
                return;
            }
            if (Match.CountIn > hidden)
                return;
            // The seekers left
            if (hidden == 1)
            {
                TimeUp();
                return;
            }
            MiniPlayer next = Match.Roster.Find(player => player.In);
            next.team = Seeker;
            next.own[0] = 1f;
            Match.Note(NewSeeker, next.actor);
            Match.Changed();
        }

        public override void TimeUp() => Match.EndRound(Match.Where(Hides));

        public override void Gone(MiniPlayer player)
        {
            if (player.team == Hider && Match.Phase == MiniPhase.Playing)
                Match.Note(Left, 0, 0, Hidden());
        }

        /// <summary>A seeker points at something and says that someone is there. The line ends at the first wall they see.</summary>
        public override void Asked(MiniPlayer from, BinaryReader reader)
        {
            Vector3 start = MiniMatch.ReadPoint(reader), end = MiniMatch.ReadPoint(reader);
            if (Match.Phase != MiniPhase.Playing || Painting || !from.In || from.team != Seeker || !from.placed || Match.world.Now < from.actAt)
                return;
            if ((start - from.body.head).magnitude > 2.5f * Mathf.Max(1f, from.body.scale) || (end - start).magnitude > GuessReach + 1f)
                return;
            // A bit less than what they wait themselves, for when packets bunch up
            from.actAt = Match.world.Now + Wait - 0.4f;

            MiniPlayer best = null;
            float near = float.MaxValue;
            foreach (MiniPlayer hider in Match.Roster)
            {
                if (!Hides(hider) || !hider.placed)
                    continue;
                Vector3 head = hider.body.head, body = head + Vector3.down * (0.35f * hider.body.scale);
                float size = 0.24f * hider.body.scale + 0.05f;
                foreach (Vector3 part in new[] { head, body })
                {
                    Vector3 way = end - start;
                    float along = way.sqrMagnitude < 1e-6f ? 0f : Mathf.Clamp01(Vector3.Dot(part - start, way) / way.sqrMagnitude);
                    Vector3 close = start + way * along;
                    if ((close - part).magnitude > size || along * way.magnitude >= near || !Match.OnMap && !Arena.Clear(start, close))
                        continue;
                    near = along * way.magnitude;
                    best = hider;
                }
            }
            if (best == null)
            {
                Match.Note(Wrong, from.actor);
                return;
            }
            Match.Score(from, 1);
            Match.Note(Found, best.actor, from.actor);
            if (Option(3) == 1)
                Match.Out(best);
            else
                best.team = Seeker;
            Match.Changed();
        }
        #endregion

        #region Paint
        public MiniCoat CoatOf(int actor)
        {
            if (!Coats.TryGetValue(actor, out MiniCoat coat))
                Coats[actor] = coat = new MiniCoat { budgetAt = Match.world.Now };
            return coat;
        }

        public void Fill(Color32 color)
        {
            if (!CanPaint)
                return;
            CoatOf(Match.world.Me).Fill(color);
            Match.Share(writer =>
            {
                writer.Write(FillWord);
                WriteColor(writer, color);
            });
        }

        /// <summary>All of them have the color and size of the first one. At most MostInPacket.</summary>
        public void Dots(List<MiniDot> dots)
        {
            MiniCoat coat = CoatOf(Match.world.Me);
            int count = Mathf.Min(dots.Count, Mathf.Min(MostInPacket, MiniCoat.Most - coat.dots.Count));
            if (!CanPaint || count <= 0)
                return;
            for (int i = 0; i < count; i++)
                coat.dots.Add(dots[i]);
            Match.Share(writer =>
            {
                writer.Write(DotsWord);
                WriteColor(writer, dots[0].color);
                writer.Write(dots[0].size);
                writer.Write((byte)count);
                for (int i = 0; i < count; i++)
                {
                    writer.Write(dots[i].x);
                    writer.Write(dots[i].y);
                    writer.Write(dots[i].z);
                }
            });
        }

        private static void WriteColor(BinaryWriter writer, Color32 color)
        {
            writer.Write(color.r);
            writer.Write(color.g);
            writer.Write(color.b);
        }

        public override void Shared(MiniPlayer from, BinaryReader reader)
        {
            byte word = reader.ReadByte();
            Color32 color = new Color32(reader.ReadByte(), reader.ReadByte(), reader.ReadByte(), 255);
            MiniMatch.Check(word == FillWord || word == DotsWord);
            // Their last strokes may come in a bit late
            if (!Hides(from) || Match.Phase != MiniPhase.Playing || Match.Clock > PaintTime + 3f)
                return;
            MiniCoat coat = CoatOf(from.actor);
            if (word == FillWord)
            {
                if (coat.Spend(Match.world.Now, 30f))
                    coat.Fill(color);
                return;
            }
            byte size = reader.ReadByte(), count = reader.ReadByte();
            MiniMatch.Check(size >= MiniDot.Smallest && size <= MiniDot.Biggest && count > 0 && count <= MostInPacket);
            byte[] places = reader.ReadBytes(count * 3);
            MiniMatch.Check(places.Length == count * 3);
            if (coat.dots.Count + count > MiniCoat.Most || !coat.Spend(Match.world.Now, count))
                return;
            for (int i = 0; i < count; i++)
                coat.dots.Add(new MiniDot { x = places[i * 3], y = places[i * 3 + 1], z = places[i * 3 + 2], size = size, color = color });
        }

        public void Guess(Vector3 from, Vector3 to) => Match.Ask(writer =>
        {
            MiniMatch.WritePoint(writer, from);
            MiniMatch.WritePoint(writer, to);
        });
        #endregion

        #region Everyone
        public override void Write(BinaryWriter writer)
        {
            foreach (MiniPlayer player in Match.Roster)
                if (player.playing)
                    writer.Write(player.own[0] == 1f);
        }

        public override void Read(BinaryReader reader)
        {
            if (Match.Phase == MiniPhase.Countdown)
                Coats.Clear();
            foreach (MiniPlayer player in Match.Roster)
                if (player.playing)
                {
                    MiniMatch.Check(player.team <= Seeker);
                    player.own[0] = reader.ReadBoolean() ? 1f : 0f;
                }
        }

        public override bool Held(MiniPlayer player) => Blind(player);
        public override bool Blind(MiniPlayer player) => player.In && player.team == Seeker && Match.Phase <= MiniPhase.Playing && Match.Clock < PaintTime;

        public override bool Mark(MiniPlayer player, out Color32 color)
        {
            color = new Color32(255, 92, 60, 255);
            return player.In && player.team == Seeker;
        }

        private (int, int, bool) said = (-1, 0, false);
        private string line, called;
        private int calledFor = -1;
        private int Seconds => Mathf.Clamp(Mathf.CeilToInt(PaintTime - Match.Clock), 0, 999);

        public override string Status(MiniPlayer me)
        {
            int team = me != null && me.In ? me.team : 0, number = Painting ? Seconds : Hidden();
            if (said == (number, team, Painting))
                return line;
            said = (number, team, Painting);
            if (Painting)
                return line = team == Hider ? $"Trigger paints, grip picks a color, A or X paints all of you, {number} s" : $"They paint for {number} s";
            return line = (team == Seeker ? "Point and pull the trigger, " : team == Hider ? "Hold still, " : "") + $"{number} still hidden";
        }

        public override string Shout(MiniPlayer me)
        {
            if (Match.Phase != MiniPhase.Playing || me == null || !me.In)
                return null;
            if (!Painting)
                return Match.Clock > PaintTime + 3f ? null : me.team == Seeker ? "Go and find them" : "Hold still";
            if (me.team == Hider)
                return Match.Clock < 4f ? "Find a wall and paint yourself like it" : null;
            if (calledFor != Seconds)
            {
                calledFor = Seconds;
                called = $"Wait {Seconds} s";
            }
            return called;
        }

        public override string Note(byte code, string a, string b, int number)
        {
            switch (code)
            {
                case Found: return $"{b} found {a}";
                case Wrong: return $"{a} guessed wrong";
                case NewSeeker: return $"{a} {(a == "You" ? "seek" : "seeks")} now";
                case Left: return $"Someone hidden left, {number} to go";
                default: return null;
            }
        }
        public override string NoteSound(byte code) => code == Found ? "clang" : "click";
        #endregion
    }
}