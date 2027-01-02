/*
 * ii's Stupid Menu  Modules/Classes/Minigames/Party/MiniFreezeDance.cs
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
using System.IO;
using System.Linq;
using UnityEngine;

namespace iiMenu.Modules.Classes
{
    public sealed class MiniFreezeDance : PartyMode
    {
        private const float Grace = 1f, Stiff = 0.7f, Warn = 0.3f;
        private const int Piece = 900, Floor = 8;
        private const byte NoteMoved = MiniMatch.OwnNotes, NoteStiff = MiniMatch.OwnNotes + 1, NoteNobody = MiniMatch.OwnNotes + 2;

        private static readonly Color32 dark = new Color32(28, 26, 44, 255), wall = new Color32(56, 44, 84, 255), ice = new Color32(150, 214, 255, 255), frost = new Color32(112, 170, 226, 255), steel = new Color32(96, 104, 128, 255), pale = new Color32(214, 220, 236, 255);
        private static readonly Color32[] lights = { new Color32(255, 84, 150, 255), new Color32(255, 190, 64, 255), new Color32(78, 220, 160, 255), new Color32(86, 150, 255, 255), new Color32(176, 104, 255, 255), new Color32(44, 40, 66, 255) };

        private static readonly MiniOption[] choices =
        {
            new MiniOption("Song", 0, PartySong.Names.Concat(new[] { "My MIDI" }).ToArray()),
            new MiniOption("Who is out", 0, "Last one moving", "Everyone moving"),
            new MiniOption("Dancing", 0, "You have to", "Only for points"),
            new MiniOption("Pace", 1, "Slow", "Normal", "Fast")
        };

        private sealed class Track
        {
            public Vector3 head, left, right, spotHead, spotLeft, spotRight;
            public float seenAt, danced, moved, moving;
            public bool known, held;
        }

        private readonly Dictionary<int, Track> tracks = new Dictionary<int, Track>();
        private readonly Queue<(int target, int at)> pieces = new Queue<(int, int)>();
        // When the music went on, when it stops, and when it goes on again
        private float start, stop, resume, played, pieceAt;
        private int length, check;
        private byte[] coming;
        private int come;

        /// <summary>The notes of the song, or null while they are still on their way.</summary>
        public byte[] Song { get; private set; }
        public bool Frozen => Match.Clock >= stop && Match.Clock < resume;
        public bool Playing => Match.Phase == MiniPhase.Playing && Match.Clock >= start && Match.Clock < stop;
        /// <summary>Where in the song the music is.</summary>
        public float At => played + Mathf.Max(0f, Mathf.Min(Match.Clock, stop) - start);

        public override string Name => "Freeze Dance";
        public override string Rules => "Dance while the music plays. When it stops, stand still like a statue.";
        public override MiniOption[] Options => choices;
        public override float Length => 480f;

        #region Arena
        public override MiniArena Build(System.Random random, int players)
        {
            MiniArena arena = new MiniArena { reach = 17f, height = 9f, floor = -6f, look = new Vector3(0f, 1.5f, 9f) };
            const float cell = 2f, side = Floor * cell * 0.5f;
            for (int x = 0; x < Floor; x++)
                for (int z = 0; z < Floor; z++)
                    arena.Tile(new Vector3((x + 0.5f) * cell - side, -0.25f, (z + 0.5f) * cell - side), new Vector3(cell - 0.06f, 0.5f, cell - 0.06f), dark, glow: true);
            arena.Box(new Vector3(0f, -0.6f, 0f), new Vector3(side * 2f + 0.4f, 1f, side * 2f + 0.4f), dark);
            for (int i = 0; i < 4; i++)
            {
                float turn = i * 90f, angle = turn * Mathf.Deg2Rad;
                Vector3 way = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)), across = new Vector3(way.z, 0f, -way.x);
                arena.Box(way * (side + 2f) + Vector3.down * 0.5f, new Vector3(side * 2f + 8f, 1f, 4f), wall, turn);
                arena.Box(way * (side + 4f) + Vector3.up * (i == 0 ? 2.6f : 1f), new Vector3(side * 2f + 8.4f, i == 0 ? 5.2f : 2f, 0.4f), wall, turn);
                arena.Box(way * (side + 3.76f) + Vector3.up * 1.7f, new Vector3(side * 2f + 7.6f, 0.12f, 0.1f), lights[i], turn, true, true);
                arena.Round(way * (side + 2.6f) + across * (side + 2.6f) + Vector3.up * 2.5f, 0.5f, 5f, steel);
                arena.Round(way * (side + 2.6f) + across * (side + 2.6f) + Vector3.up * 5.2f, 0.9f, 0.5f, lights[(i + 2) % 4], MiniShape.Round, true, true);
            }

            // The DJ desk and the speakers next to it
            arena.Box(new Vector3(0f, 0.3f, side + 2.4f), new Vector3(6f, 0.6f, 2.6f), steel);
            arena.Box(new Vector3(0f, 1.1f, side + 1.9f), new Vector3(3.4f, 1f, 0.9f), dark);
            arena.Box(new Vector3(0f, 1.1f, side + 1.42f), new Vector3(3.1f, 0.7f, 0.06f), lights[3], 0f, true, true);
            for (int i = -1; i < 2; i += 2)
            {
                arena.Round(new Vector3(i * 0.9f, 1.63f, side + 1.9f), 0.7f, 0.06f, pale, MiniShape.Round, true);
                arena.Round(new Vector3(i * 0.9f, 1.67f, side + 1.9f), 0.22f, 0.04f, lights[0], MiniShape.Round, true, true);
                for (int n = 0; n < 3; n++)
                {
                    Vector3 box = new Vector3(i * 5.2f, 0.75f + n * 1.5f, side + 2.5f);
                    arena.Box(box, new Vector3(2f, 1.46f, 1.5f), dark);
                    arena.Box(box + new Vector3(0f, -0.15f, -0.78f), new Vector3(1.1f, 1f, 0.08f), steel, 0f, true);
                    arena.Box(box + new Vector3(0f, -0.15f, -0.83f), new Vector3(0.5f, 0.45f, 0.06f), pale, 0f, true);
                    arena.Box(box + new Vector3(0f, 0.52f, -0.78f), new Vector3(1.5f, 0.12f, 0.08f), lights[n], 0f, true, true);
                }
            }
            arena.Ring(Mathf.Max(players, 6), 4.4f, 0f, 0.3f);
            for (int i = 0; i < 12; i++)
                arena.spots.Add(new Vector3((float)random.NextDouble() - 0.5f, 0f, (float)random.NextDouble() - 0.5f) * (side * 1.7f));
            return arena.Stand(new Vector3(0f, 3.2f, -side - 6.6f), 12f, 4f);
        }
        #endregion

        #region Host
        public override void Begin()
        {
            Renew();
            tracks.Clear();
            pieces.Clear();
            byte[] mine = Option(0) == PartySong.Names.Length ? PartySong.Mine?.Invoke() : null;
            if (Option(0) == PartySong.Names.Length && mine == null)
                Match.world.Told("Pick a song from your MIDI folder with Change Freeze Dance Song. This round uses another one.");
            Song = mine ?? PartySong.Own(Option(0) % PartySong.Names.Length);
            length = Song.Length;
            check = PartySong.Check(Song);
            coming = null;
            start = played = resume = 0f;
            Next(0f);
        }

        private void Next(float at)
        {
            float pace = Option(3) == 0 ? 1.4f : Option(3) == 1 ? 1f : 0.65f;
            if (stop > start && at > 0f)
                played = At % PartySong.LengthOf(Song ?? new byte[0]);
            start = at;
            stop = at + (5f + (float)Match.Random.NextDouble() * 9f) * pace;
            resume = stop + Grace + 2.2f + (float)Match.Random.NextDouble() * 1.8f;
            foreach (Track track in tracks.Values)
                track.danced = track.moved = track.moving = 0f;
            foreach (MiniPlayer bot in Match.Roster)
                if (bot.Bot)
                {
                    // Most of them stop in time
                    bot.actAt = stop + 0.15f + (float)Match.Random.NextDouble() * 0.5f + (Match.Random.Next(4) == 0 ? 0.6f + (float)Match.Random.NextDouble() * 1.5f : 0f);
                    bot.thinkAt = 0f;
                }
            Match.Changed();
        }

        public override void TakeOver()
        {
            pieces.Clear();
            foreach (Track track in tracks.Values)
                track.known = track.held = false;
            // A song that never got here in full can not be passed on
            if (Song != null)
                return;
            Song = PartySong.Own(0);
            length = Song.Length;
            check = PartySong.Check(Song);
            played = 0f;
            Renew();
            Match.Changed();
        }

        protected override void TellSecret(MiniPlayer player)
        {
            if (player.actor == Match.world.Me || PartySong.Check(PartySong.Own(Option(0) % PartySong.Names.Length)) == check)
                return;
            for (int at = 0; at < length; at += Piece)
                pieces.Enqueue((player.actor, at));
        }

        // Slow enough to leave room for everything else
        private void SendPiece()
        {
            if (pieces.Count == 0 || Match.world.Now < pieceAt)
                return;
            pieceAt = Match.world.Now + 0.04f;
            (int target, int at) = pieces.Dequeue();
            int count = Mathf.Min(Piece, Song.Length - at);
            Match.Tell(target, writer =>
            {
                writer.Write(check);
                writer.Write((ushort)at);
                writer.Write(Song, at, count);
            });
        }

        public override void Follow(float delta)
        {
            base.Follow(delta);
            if (!Match.Hosting || Match.Phase > MiniPhase.Playing)
                return;
            TellSecrets();
            SendPiece();
        }

        public override void Tick(float delta)
        {
            if (Match.LastOne())
                return;
            if (Match.Clock >= resume)
            {
                Judge();
                if (Match.Phase != MiniPhase.Playing || Match.LastOne())
                    return;
                Next(resume);
            }
            bool stopped = Match.Clock >= stop;
            foreach (MiniPlayer player in Match.Roster.ToArray())
            {
                if (!player.In)
                    continue;
                if (player.Bot)
                    Dance(player, delta);
                if (player.placed && Match.Phase == MiniPhase.Playing)
                    Watch(player, stopped);
            }
        }

        private void Watch(MiniPlayer player, bool stopped)
        {
            if (!tracks.TryGetValue(player.actor, out Track track))
                tracks[player.actor] = track = new Track();
            MiniBody body = player.body;
            if (!track.known || Match.world.Now < player.graceUntil)
            {
                (track.head, track.left, track.right, track.seenAt, track.known, track.held) = (body.head, body.left, body.right, Match.Clock, true, false);
                return;
            }
            float since = Match.Clock - track.seenAt, size = Mathf.Max(body.scale, 0.2f);
            if (since >= 0.1f)
            {
                // Hands that shake a little do not count as a dance
                float Far(Vector3 from, Vector3 to) => (to - from).magnitude / size is float far && far > 0.02f ? Mathf.Min(far, 0.6f) : 0f;
                float far3 = Far(track.head, body.head) + Far(track.left, body.left) + Far(track.right, body.right);
                if (!stopped)
                    track.danced += far3;
                (track.head, track.left, track.right, track.seenAt) = (body.head, body.left, body.right, Match.Clock);
            }
            if (!stopped)
            {
                track.held = false;
                return;
            }

            if (Match.Clock < stop + Grace || Match.Clock > resume - Warn)
                return;
            bool falling = player.velocity.y < -1.5f && Match.Clock < stop + Grace + 1.1f;
            bool moved = track.held && ((body.head - track.spotHead).magnitude > 0.16f * size || (body.left - track.spotLeft).magnitude > 0.24f * size || (body.right - track.spotRight).magnitude > 0.24f * size);
            if (track.held && !moved && !falling)
                return;
            (track.spotHead, track.spotLeft, track.spotRight, track.held) = (body.head, body.left, body.right, true);
            if (!moved || falling)
                return;
            track.moved = Match.Clock;
            track.moving++;
            if (Option(1) == 1)
                Caught(player);
        }

        private void Caught(MiniPlayer player)
        {
            Match.Note(NoteMoved, player.actor);
            Match.Out(player);
        }

        /// <summary>The pause is over, so who danced gets points and who has to go is picked.</summary>
        private void Judge()
        {
            float time = stop - start;
            List<MiniPlayer> stiff = new List<MiniPlayer>();
            MiniPlayer last = null;
            Track lastTrack = null;
            foreach (MiniPlayer player in Match.Roster)
            {
                if (!player.In || !tracks.TryGetValue(player.actor, out Track track) || !player.placed)
                    continue;
                float pace = track.danced / time;
                Match.Score(player, Mathf.Clamp(Mathf.RoundToInt(pace * 2f), 0, 12));
                if (Option(2) == 0 && pace < Stiff && time > 3f && Match.world.Now > player.graceUntil + time)
                    stiff.Add(player);
                if (track.moved > 0f && (lastTrack == null || track.moved > lastTrack.moved + 0.05f || track.moved > lastTrack.moved - 0.05f && track.moving > lastTrack.moving))
                    (last, lastTrack) = (player, track);
            }
            // When nobody dances they all stay, or there would be no one left to win
            if (stiff.Count < Match.CountIn || Match.CountPlaying == 1)
                foreach (MiniPlayer player in stiff)
                {
                    Match.Note(NoteStiff, player.actor);
                    Match.Out(player);
                }
            if (last != null && last.In)
                Caught(last);
            else if (stiff.Count == 0 && Option(1) == 0)
                Match.Note(NoteNobody);
        }

        private void Dance(MiniPlayer bot, float delta)
        {
            if (Match.Clock > bot.actAt)
                return;
            if (Match.Clock > bot.thinkAt)
            {
                bot.thinkAt = Match.Clock + 1f + (float)Match.Random.NextDouble() * 2f;
                bot.goal = Pick(Arena.spots);
            }
            Match.Walk(bot, bot.goal, 1.3f, delta, Arena.look);
            int step = (int)(Match.Clock * 2.2f + bot.number * 0.7f);
            MiniMatch.SetBot(bot, MiniMatch.FeetOf(bot), bot.body.forward, step % 2 == 0, step % 3 == 0);
        }

        public override void TimeUp()
        {
            int most = In.Select(player => player.points).DefaultIfEmpty().Max();
            Match.EndRound(In.Where(player => player.points == most).ToArray());
        }
        #endregion

        #region Everyone
        protected override bool Missing => Song == null;

        public override void Told(BinaryReader reader)
        {
            int sum = reader.ReadInt32(), at = reader.ReadUInt16();
            byte[] piece = reader.ReadBytes(Piece + 1);
            if (sum != check || Song != null)
                return;
            MiniMatch.Check(piece.Length > 0 && piece.Length <= Piece && at % Piece == 0 && at + piece.Length <= length);
            if (at == 0 || coming == null || coming.Length != length)
            {
                coming = new byte[length];
                come = 0;
            }
            // Pieces come in order, and a new try starts at the first one again
            if (at != come)
                return;
            Buffer.BlockCopy(piece, 0, coming, at, piece.Length);
            come += piece.Length;
            if (come == length && PartySong.Check(coming) == check)
                Song = coming;
        }

        public override void Write(BinaryWriter writer)
        {
            writer.Write(start);
            writer.Write(stop);
            writer.Write(resume);
            writer.Write(played);
            writer.Write((ushort)length);
            writer.Write(check);
        }

        public override void Read(BinaryReader reader)
        {
            float sentStart = reader.ReadSingle(), sentStop = reader.ReadSingle(), sentResume = reader.ReadSingle(), sentPlayed = reader.ReadSingle();
            int sentLength = reader.ReadUInt16(), sentCheck = reader.ReadInt32();
            MiniMatch.Check(sentStart >= 0f && sentStart <= sentStop && sentStop <= sentResume && sentResume < 36000f && sentPlayed >= 0f && sentPlayed < 1000f && sentLength <= PartySong.MostBytes);
            (start, stop, resume, played) = (sentStart, sentStop, sentResume, sentPlayed);
            if (sentCheck == check && sentLength == length && Song != null)
                return;
            if (sentCheck != check || sentLength != length)
            {
                (length, check, coming) = (sentLength, sentCheck, null);
                byte[] own = PartySong.Own(Option(0) % PartySong.Names.Length);
                Song = Option(0) < PartySong.Names.Length || PartySong.Check(own) == check ? own : null;
            }
        }
        #endregion

        #region Looks
        public override Color32 TileColor(int tile)
        {
            int x = tile / Floor, z = tile % Floor;
            if (Match.Phase != MiniPhase.Playing)
                return (x + z) % 2 == 0 ? lights[3] : dark;
            if (!Playing)
                return (x + z) % 2 == 0 ? ice : frost;
            int beat = (int)(At / (Option(0) < PartySong.Names.Length ? PartySong.Beat(Option(0)) : 0.5f));
            switch (beat / 8 % 4)
            {
                case 0: return (x + z + beat) % 2 == 0 ? lights[(x / 2 + z / 2 + beat) % 5] : lights[5];
                case 1: return lights[(x + beat) % 6];
                case 2: return lights[(Mathf.Max(Mathf.Abs(x * 2 - Floor + 1), Mathf.Abs(z * 2 - Floor + 1)) / 2 + 12 - beat % 6) % 6];
                default: return lights[(x + z + beat) % 6];
            }
        }

        public override string Status(MiniPlayer me) => Playing ? "Dance" : Frozen ? "Freeze" : "";
        public override string Shout(MiniPlayer me) => me == null || !me.In ? null : Frozen && Match.Clock < stop + Grace + 0.6f ? "Freeze" : Playing && Match.Clock < start + 1.2f ? "Dance" : null;
        public override string Note(byte code, string a, string b, int number) => code == NoteMoved ? $"{a} moved" : code == NoteStiff ? $"{a} did not dance" : code == NoteNobody ? "Nobody moved" : null;
        public override string NoteSound(byte code) => code == NoteNobody ? "clang" : "thud";
        public override string Points(MiniPlayer player) => $"{player.points} dance points";
        #endregion
    }
}
