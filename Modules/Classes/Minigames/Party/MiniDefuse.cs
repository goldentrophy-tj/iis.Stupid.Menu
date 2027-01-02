/*
 * ii's Stupid Menu  Modules/Classes/Minigames/Party/MiniDefuse.cs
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

namespace iiMenu.Modules.Classes.Minigames.Party
{
    public sealed class MiniDefuse : PartyMode
    {
        private const byte Press = 1, Bomb = 1, Manual = 2;
        private const byte NoteMistake = MiniMatch.OwnNotes, NoteSolved = MiniMatch.OwnNotes + 1, NoteNext = MiniMatch.OwnNotes + 2, NoteBoom = MiniMatch.OwnNotes + 3, NoteSafe = MiniMatch.OwnNotes + 4;
        private const float Reach = 4.5f;

        /// <summary>The middle of the front of the bomb.</summary>
        public static readonly Vector3 BombAt = new Vector3(0f, 0.78f, 3.2f);
        private static readonly Vector3 spot = new Vector3(0f, 0f, 2.35f);

        private static readonly Color32 concrete = new Color32(112, 116, 124, 255), slab = new Color32(84, 88, 98, 255), warning = new Color32(246, 196, 54, 255), black = new Color32(32, 34, 40, 255), steel = new Color32(138, 146, 160, 255), desk = new Color32(142, 100, 70, 255), teal = new Color32(50, 112, 122, 255), paper = new Color32(238, 232, 214, 255), red = new Color32(232, 58, 50, 255), green = new Color32(70, 220, 110, 255);

        private static readonly int[] partCounts = { 2, 3, 4, 6 };
        private static readonly MiniOption[] choices =
        {
            new MiniOption("Puzzles", 1, "2", "3", "4", "6"),
            new MiniOption("Time", 2, "1.5 min", "2 min", "3 min", "5 min", "8 min"),
            new MiniOption("Mistakes", 0, "3 is too many", "1 is too many", "Cost nothing")
        };

        private int bombSeed, manualSeed, strikes, solved, boxIn, bookIn;
        private byte version, boxVersion, bookVersion;
        private PartyBomb box;
        private PartyManual book;
        private int[] states = new int[0];

        public override string Name => "Defuse Together";
        public override string Rules => "One player stands at a bomb. Only the others can read the manual. Talk it through before the time runs out.";
        public override MiniOption[] Options => choices;
        public override int Least => 2;
        public override bool Bots => false;
        public override bool JoinsLate => true;
        public override float Length => new[] { 90f, 120f, 180f, 300f, 480f }[Option(1)];

        public int Defuser { get; private set; }
        public int Count => partCounts[Option(0)];
        public int Strikes => strikes;
        public int Boom { get; private set; }
        public bool Solved(int part) => (solved & 1 << part) != 0;
        /// <summary>Goes up when there is another bomb or manual to show, or something on the bomb changed.</summary>
        public int Shown { get; private set; }

        /// <summary>The bomb, if you are the one in front of it. The host has it too, so this is what keeps it from him.</summary>
        public PartyBomb Box => Defuser == Match.world.Me && boxVersion == version && boxIn == Match.Built ? box : null;
        /// <summary>The manual, if you are not at the bomb.</summary>
        public PartyManual Book => Defuser != Match.world.Me && Match.Mine?.playing == true && bookVersion == version && bookIn == Match.Built ? book : null;
        public int StateOf(int part) => part < states.Length ? states[part] : 0;

        public override MiniArena Build(System.Random random, int players)
        {
            MiniArena arena = new MiniArena { reach = 14f, height = 8f, floor = -6f, look = BombAt };
            arena.Of(MiniStuff.Concrete).Box(new Vector3(0f, -0.5f, 0f), new Vector3(16f, 1f, 14f), concrete);
            for (int i = -1; i < 2; i += 2)
            {
                arena.Of(MiniStuff.Concrete).Box(new Vector3(i * 8.1f, 1.9f, 0f), new Vector3(0.3f, 3.8f, 14f), slab);
                arena.Box(new Vector3(0f, 1.9f, i * 7.1f), new Vector3(16.5f, 3.8f, 0.3f), slab);
                arena.Of(MiniStuff.Hazard).Box(new Vector3(i * 7.94f, 1.25f, 0f), new Vector3(0.02f, 0.22f, 13.96f), warning, 0f, true).Of(MiniStuff.Metal, 0.02f).Box(new Vector3(i * 7.92f, 0.12f, 0f), new Vector3(0.1f, 0.24f, 13.9f), steel, 0f, true).Box(new Vector3(i * 8.1f, 3.84f, 0f), new Vector3(0.42f, 0.14f, 14.4f), steel, 0f, true).Box(new Vector3(0f, 3.84f, i * 7.1f), new Vector3(16.6f, 0.14f, 0.42f), steel, 0f, true);
                Color32 paint = i < 0 ? teal : new Color32(176, 96, 52, 255);
                arena.Model("pipes" + i, () => MiniFurniture.Pipes(13.6f, paint, steel), new Vector3(i * 7.95f, 2.9f, 0f), i * 90f);
                foreach (float z in new[] { -4.4f, 4.4f })
                {
                    arena.Model("hall lamp", () => MiniFurniture.HangingLamp(0.55f), new Vector3(i * 4.2f, 3.1f, z));
                    arena.lamps.Add((new Vector3(i * 4.2f, 3f, z), 6f));
                    if (i > 0)
                        arena.Box(new Vector3(0f, 4.02f, z), new Vector3(16.6f, 0.22f, 0.2f), steel, 0f, true);
                }
                arena.Of(MiniStuff.Hidden).Round(new Vector3(i * 7.4f, 0.45f, 6.4f), 0.6f, 0.9f, teal).Model("drum" + i, () => MiniFurniture.Drum(paint), new Vector3(i * 7.4f, 0f, 6.4f), i * -40f);
                arena.Of(MiniStuff.Metal, 0.02f);
                // Two pillars of light show how it goes
                arena.Tile(new Vector3(i * 2.4f, 1.3f, 4.2f), new Vector3(0.3f, 2.6f, 0.3f), green, glow: true);
                arena.Of(MiniStuff.Hidden).Box(new Vector3(i * 5.2f, 0.55f, 5f), new Vector3(2.4f, 1.1f, 1.6f), teal, i * 9f);
                arena.Model("console", () => MiniFurniture.Console(new Color32(86, 96, 114, 255)), new Vector3(i * 5.2f, 0f, 5f), i * 9f);
                arena.Box(new Vector3(i * 5.2f, 1.14f, 5f), new Vector3(2.5f, 0.08f, 1.7f), steel, i * 9f);
            }

            // The wall between the bomb and the manual lets voices through, but no looks at the front of the bomb
            arena.Of(MiniStuff.Concrete).Box(new Vector3(0f, 1f, 0.6f), new Vector3(16f, 2f, 0.3f), slab);
            arena.Of(MiniStuff.Hazard).Box(new Vector3(0f, 2.05f, 0.6f), new Vector3(16f, 0.12f, 0.5f), warning);
            arena.Of(MiniStuff.Concrete).Box(new Vector3(0f, 3.5f, 0.6f), new Vector3(16f, 0.5f, 0.3f), slab);
            arena.Of(MiniStuff.Metal);
            for (int i = 0; i < 9; i++)
                arena.Round(new Vector3(-7.2f + i * 1.8f, 2.7f, 0.6f), 0.1f, 1.3f, steel);

            arena.Of(MiniStuff.Metal, 0.04f).Box(new Vector3(0f, 0.19f, BombAt.z + 0.45f), new Vector3(1.9f, 0.38f, 1.1f), steel);
            arena.Of(MiniStuff.Hazard).Box(new Vector3(0f, 0.01f, 2.3f), new Vector3(3f, 0.03f, 1.6f), warning, 0f, true);
            arena.Of(MiniStuff.Concrete).Box(new Vector3(0f, 0.015f, 2.3f), new Vector3(2.7f, 0.03f, 1.3f), concrete, 0f, true);
            for (int i = 0; i < 3; i++)
            {
                float x = (i - 1) * 4.6f;
                arena.Of(MiniStuff.Hidden).Box(new Vector3(x, 0.72f, -2.6f), new Vector3(2.8f, 0.1f, 1.1f), desk);
                arena.Box(new Vector3(x - 1.2f, 0.34f, -2.6f), new Vector3(0.14f, 0.68f, 0.9f), black).Box(new Vector3(x + 1.2f, 0.34f, -2.6f), new Vector3(0.14f, 0.68f, 0.9f), black);
                arena.Model("desk", () => MiniFurniture.Desk(2.8f, 1.1f, desk), new Vector3(x, 0f, -2.6f));
            }
            for (int i = 0; i < 12; i++)
                arena.spawns.Add(new Vector3((i % 6 - 2.5f) * 2.3f, 0f, -1.1f - i / 6 * 3.2f));
            return arena.Of(MiniStuff.Metal, 0.03f).Stand(new Vector3(0f, 4.9f, -9.4f), 9f, 3.6f);
        }

        #region Host
        public override void Begin()
        {
            MiniPlayer[] playing = Match.Roster.Where(player => player.playing).OrderBy(player => player.actor).ToArray();
            // Goes around, and starts at a number that comes from the players, so it is not always the host
            Make(playing[(Match.Round + playing.Sum(player => player.actor)) % playing.Length]);
        }

        private void Make(MiniPlayer defuser)
        {
            strikes = solved = Boom = 0;
            Defuser = defuser.actor;
            manualSeed = Match.Random.Next();
            book = new PartyManual(manualSeed);
            do
                box = new PartyBomb(bombSeed = Match.Random.Next(), Count);
            while (!book.Fits(box));
            states = new int[Count];
            version++;
            (boxVersion, bookVersion, boxIn, bookIn) = (version, version, Match.Built, Match.Built);
            Shown++;
            Renew();
            Match.Put(defuser, spot);
            Match.Changed();
        }

        protected override void TellSecret(MiniPlayer player)
        {
            if (player.actor == Match.world.Me)
                return;
            bool defuses = player.actor == Defuser;
            Match.Tell(player.actor, writer =>
            {
                writer.Write(defuses ? Bomb : Manual);
                writer.Write(version);
                writer.Write(defuses ? bombSeed : manualSeed);
                if (defuses)
                    foreach (int state in states)
                        writer.Write((byte)state);
            });
        }

        protected override void Did(MiniPlayer from, byte what, BinaryReader reader)
        {
            byte of = reader.ReadByte();
            int part = reader.ReadByte(), control = reader.ReadByte();
            if (what != Press || from.actor != Defuser || of != version || part >= Count || Solved(part) || from.placed && (from.body.head - BombAt).magnitude > Reach)
                return;
            int before = states[part], result = book.Use(box, part, control, ref states[part]);
            if (result == 0 && states[part] == before)
                return;
            Shown++;
            Asked(from);
            if (result == 1)
            {
                solved |= 1 << part;
                foreach (MiniPlayer player in Match.Roster)
                    if (player.playing)
                        Match.Score(player, 1);
                Match.Note(NoteSolved, 0, 0, Enumerable.Range(0, Count).Count(Solved));
                if (Enumerable.Range(0, Count).All(Solved))
                {
                    Match.Note(NoteSafe);
                    Match.EndRound(In.ToArray());
                }
            }
            else if (result == 2)
            {
                strikes = Mathf.Min(strikes + 1, 255);
                Match.Changed();
                Match.Note(NoteMistake, 0, 0, strikes);
                if (Option(2) == 1 || Option(2) == 0 && strikes >= 3)
                    Blow();
            }
        }

        private void Blow()
        {
            Boom++;
            Match.Note(NoteBoom);
            Match.EndRound();
        }

        public override void Fell(MiniPlayer player) => Match.Put(player, player.actor == Defuser ? spot : Match.SpawnOf(player.number));

        public override void Tick(float delta)
        {
            if (Match.CountPlaying < 2)
            {
                Match.EndRound();
                return;
            }
            if (Match.Find(Defuser)?.In != true)
            {
                MiniPlayer next = Pick(In.ToArray());
                Match.Note(NoteNext, next.actor);
                Make(next);
            }
            TellSecrets();
        }

        // Half of what there is to know left with the old host
        public override void TakeOver()
        {
            MiniPlayer defuser = Match.Find(Defuser);
            int before = strikes;
            if (defuser?.In != true)
                defuser = In.FirstOrDefault();
            if (defuser == null)
                return;
            Make(defuser);
            strikes = before;
            Match.Note(NoteNext, defuser.actor);
        }

        public override void TimeUp() => Blow();
        #endregion

        #region Everyone
        protected override bool Missing => Defuser == Match.world.Me ? Box == null : Book == null;

        public void Use(int part, int control) => Match.Act(writer =>
        {
            writer.Write(Press);
            writer.Write(version);
            writer.Write((byte)part);
            writer.Write((byte)control);
        });

        public override void Told(BinaryReader reader)
        {
            byte kind = reader.ReadByte(), of = reader.ReadByte();
            int seed = reader.ReadInt32();
            MiniMatch.Check(kind == Bomb || kind == Manual);
            if (Match.Hosting)
                return;
            if (kind == Manual)
            {
                book = new PartyManual(seed);
                (bookVersion, bookIn) = (of, Match.Built);
                box = null;
                boxIn = 0;
            }
            else
            {
                int[] sent = new int[Count];
                for (int i = 0; i < sent.Length; i++)
                    sent[i] = reader.ReadByte();
                box = new PartyBomb(seed, Count);
                states = sent;
                (boxVersion, boxIn) = (of, Match.Built);
                book = null;
                bookIn = 0;
            }
            Shown++;
        }

        public override void Write(BinaryWriter writer)
        {
            writer.Write(version);
            writer.Write((ushort)Defuser);
            writer.Write((byte)strikes);
            writer.Write((byte)solved);
            writer.Write((byte)Boom);
        }

        public override void Read(BinaryReader reader)
        {
            byte sentVersion = reader.ReadByte();
            int defuser = reader.ReadUInt16(), sentStrikes = reader.ReadByte(), sentSolved = reader.ReadByte(), boom = reader.ReadByte();
            MiniMatch.Check(sentSolved < 1 << Count);
            if (version != sentVersion || Defuser != defuser || solved != sentSolved || strikes != sentStrikes)
                Shown++;
            (version, Defuser, strikes, solved, Boom) = (sentVersion, defuser, sentStrikes, sentSolved, boom);
        }
        #endregion

        #region Looks
        public override Color32 TileColor(int tile) => Boom > 0 ? red : Match.Phase == MiniPhase.Playing && Match.Left < 30f ? (int)(Match.Left * 2f) % 2 == 0 ? red : black : strikes == 0 ? green : strikes == 1 ? warning : red;

        public override string Status(MiniPlayer me)
        {
            string done = $"{Enumerable.Range(0, Count).Count(Solved)} of {Count} solved";
            string wrong = Option(2) == 1 ? "" : strikes == 1 ? ", 1 mistake" : $", {strikes} mistakes";
            return (me == null ? "" : me.actor == Defuser ? "Say what you see. " : "Read the manual to them. ") + done + wrong;
        }

        public override string Result => Boom > 0 ? "The bomb went off" : Enumerable.Range(0, Count).All(Solved) ? "The bomb is safe, well done" : "Not enough players are left";
        public override string Shout(MiniPlayer me) => me != null && me.actor == Defuser && Match.Clock < 3f ? "You are at the bomb" : null;
        public override string Note(byte code, string a, string b, int number) => code == NoteMistake ? "That was a mistake" : code == NoteSolved ? $"Puzzle {number} is solved" : code == NoteNext ? $"{a} {(a == "You" ? "are" : "is")} at the bomb now, and it is a new one" : code == NoteBoom ? "The bomb went off" : code == NoteSafe ? "The bomb is safe" : null;
        public override string NoteSound(byte code) => code == NoteMistake ? "thud" : code == NoteSolved || code == NoteSafe ? "clang" : code == NoteNext ? "beep" : null;
        public override string Points(MiniPlayer player) => player.points == 1 ? "1 puzzle" : $"{player.points} puzzles";
        #endregion
    }
}
