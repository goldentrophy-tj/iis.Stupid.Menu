/*
 * ii's Stupid Menu  Modules/Classes/Minigames/Modes/MiniHiddenKiller.cs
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
    /// <summary>
    /// Only the host knows who is who, in roles. Everyone else knows their own role, in role, which comes with Match.Tell.
    /// Nothing about a role may go into Write, a note or the points before the round is over.
    /// </summary>
    public sealed class MiniHiddenKiller : MiniMode
    {
        private enum Role : byte { Unknown, Innocent, Killer, Armed }
        private enum Word : byte { Role = 1, Clue, WhoAreYou, Draw }

        private const byte GunTaken = MiniMatch.OwnNotes, GunLies = MiniMatch.OwnNotes + 1, KillerLeft = MiniMatch.OwnNotes + 2, NotKiller = MiniMatch.OwnNotes + 3, NoClue = MiniMatch.OwnNotes + 4;
        private const int PartsOut = 10;
        private static readonly int[] needed = { 2, 3, 4, 5 };
        private static readonly float[] times = { 240f, 360f, 480f };
        private static readonly MiniOption[] options =
        {
            new MiniOption("Time", 1, "4 min", "6 min", "8 min"),
            new MiniOption("Parts for a clue", 1, "2", "3", "4", "5"),
            new MiniOption("Gun after a mistake", 0, "Falls down", "Is gone")
        };
        private static readonly Color32 brass = new Color32(226, 178, 74, 255), gray = new Color32(150, 156, 168, 255);

        public override string Name => "Hidden Killer";
        public override string Rules => "One of you is the killer and one has a pistol, but only they know. Collect parts to find out who it is not.";
        public override MiniOption[] Options => options;
        public override int Least => 3;
        public override bool OnMap => true;
        public override int MapSpots => 24;
        public override float Length => times[Option(0)];

        // Everyone gets these. parts are where they lie, or NaN, and ends is only filled when the round is over
        private readonly Vector3[] parts = new Vector3[PartsOut];
        private readonly List<Vector3> graves = new List<Vector3>();
        private Vector3? gun;
        private bool dealt;
        private readonly Dictionary<int, Role> ends = new Dictionary<int, Role>();

        // Only yours
        private Role role;
        private readonly List<int> cleared = new List<int>();

        // Only the host uses these
        private readonly Dictionary<int, Role> roles = new Dictionary<int, Role>();
        private readonly Dictionary<int, HashSet<int>> told = new Dictionary<int, HashSet<int>>();
        private readonly HashSet<int> banned = new HashSet<int>();
        private readonly float[] partAt = new float[PartsOut];
        private float askedAt = -1f, drawAt;

        private Role RoleOf(MiniPlayer player) => roles.TryGetValue(player.actor, out Role found) ? found : Role.Innocent;

        public override MiniArena Build(System.Random random, int players) => MiniRooms.Build(random, players > 9 ? 5 : 4, false);

        private void Forget()
        {
            role = Role.Unknown;
            cleared.Clear();
            ends.Clear();
            roles.Clear();
            told.Clear();
            banned.Clear();
            askedAt = -1f;
        }

        #region Host
        public override void Begin()
        {
            Forget();
            graves.Clear();
            gun = null;
            dealt = false;
            for (int i = 0; i < PartsOut; i++)
            {
                parts[i] = Vector3.zero;
                partAt[i] = -1f;
            }
        }

        private void Deal()
        {
            List<MiniPlayer> left = Match.Roster.FindAll(player => player.In);
            if (left.Count < 2)
                return;
            dealt = true;
            roles.Clear();
            for (int i = 0; i < 2; i++)
            {
                MiniPlayer picked = left[Match.Random.Next(left.Count)];
                left.Remove(picked);
                roles[picked.actor] = i == 0 ? Role.Killer : Role.Armed;
            }
            foreach (MiniPlayer player in Match.Roster)
                if (player.playing)
                    TellRole(player);
            for (int i = 0; i < PartsOut; i++)
                Lay(i);
            Match.Changed();
        }

        private void TellRole(MiniPlayer player)
        {
            Role what = RoleOf(player);
            Match.Tell(player, writer =>
            {
                writer.Write((byte)Word.Role);
                writer.Write((byte)what);
            });
        }

        private Vector3 Spot() => Match.OnMap ? Match.SpawnOf(Match.Random.Next(1000)) : Arena.spots[Match.Random.Next(Arena.spots.Count)] + new Vector3((float)Match.Random.NextDouble() - 0.5f, 0f, (float)Match.Random.NextDouble() - 0.5f);

        private void Lay(int part)
        {
            Vector3 best = Spot();
            float most = -1f;
            for (int i = 0; i < 6; i++)
            {
                Vector3 spot = Spot();
                float near = 99f;
                for (int other = 0; other < PartsOut; other++)
                    if (other != part && partAt[other] == 0f)
                        near = Mathf.Min(near, (parts[other] - spot).magnitude);
                if (near <= most)
                    continue;
                most = near;
                best = spot;
            }
            parts[part] = best;
            partAt[part] = 0f;
            Match.Changed();
        }

        public override bool CanHit(MiniPlayer target, MiniPlayer from) => from.weapon == MiniArms.Knife || from.weapon == MiniArms.Pistol;

        public override void Hurt(MiniPlayer target, MiniPlayer from, float damage)
        {
            Role by = RoleOf(from);
            if (!dealt || by != (from.weapon == MiniArms.Knife ? Role.Killer : Role.Armed))
                return;
            // Who did it is not said
            Die(target);
            if (by != Role.Armed || RoleOf(target) == Role.Killer || Match.Phase != MiniPhase.Playing)
                return;
            banned.Add(from.actor);
            Disarm(from);
            TellRole(from);
        }

        public override void Killed(MiniPlayer target, MiniPlayer from) => Die(target);

        private void Die(MiniPlayer player)
        {
            if (!player.In)
                return;
            if (graves.Count < MiniMatch.MostPlayers)
                graves.Add(Match.Floor(player));
            bool lost = RoleOf(player) == Role.Armed;
            if (lost)
                Disarm(player, true);
            Match.Out(player);
            Judge();
        }

        private void Disarm(MiniPlayer player, bool always = false)
        {
            roles[player.actor] = Role.Innocent;
            Match.Arm(player, MiniArms.None);
            if (!always && Option(2) == 1)
                return;
            gun = player.placed ? Match.Floor(player) : Spot();
            Match.Note(GunLies);
            Match.Changed();
        }

        public override void Fell(MiniPlayer player) => Match.Put(player, Match.FarSpawn(player));

        public override void Gone(MiniPlayer player)
        {
            // A new host does not know anyone yet, TakeOver asks
            if (!dealt || roles.Count == 0 || askedAt >= 0f || Match.Phase != MiniPhase.Playing)
                return;
            if (RoleOf(player) == Role.Killer)
                Match.Note(KillerLeft);
            else if (RoleOf(player) == Role.Armed && player.alive)
                Disarm(player, true);
            Judge();
        }

        private void Judge()
        {
            if (Match.Phase != MiniPhase.Playing)
                return;
            bool killer = false, others = false;
            foreach (MiniPlayer player in Match.Roster)
                if (player.In)
                    if (RoleOf(player) == Role.Killer)
                        killer = true;
                    else
                        others = true;
            if (!killer)
                End(false);
            else if (!others)
                End(true);
        }

        private void End(bool killerWon)
        {
            foreach (MiniPlayer player in Match.Roster)
                if (player.playing)
                    ends[player.actor] = RoleOf(player);
            Match.EndRound(Match.Where(player => player.playing && RoleOf(player) == Role.Killer == killerWon));
        }

        public override void TimeUp() => End(false);

        public override void TakeOver()
        {
            roles.Clear();
            told.Clear();
            banned.Clear();
            for (int i = 0; i < PartsOut; i++)
                partAt[i] = float.IsNaN(parts[i].x) ? Match.Clock + 5f : 0f;
            if (!dealt || Match.Phase != MiniPhase.Playing)
                return;
            // The last host was the only one who knew, so everyone is asked what they are
            askedAt = Match.Clock;
            if (role != Role.Unknown)
                roles[Match.world.Me] = role;
            foreach (MiniPlayer player in Match.Roster)
                if (player.playing && player.actor != Match.world.Me)
                    Match.Tell(player, writer => writer.Write((byte)Word.WhoAreYou));
        }

        private bool Has(Role wanted)
        {
            foreach (MiniPlayer player in Match.Roster)
                if (player.In && RoleOf(player) == wanted)
                    return true;
            return false;
        }

        public override void Asked(MiniPlayer from, BinaryReader reader)
        {
            Word word = (Word)reader.ReadByte();
            byte value = reader.ReadByte();
            if (Match.Phase != MiniPhase.Playing || !dealt)
                return;
            if (word == Word.WhoAreYou)
            {
                MiniMatch.Check(value <= (byte)Role.Armed);
                // The first one who says so is believed, and only right after the host left
                if (askedAt >= 0f && !roles.ContainsKey(from.actor) && (value == (byte)Role.Innocent || value > (byte)Role.Innocent && !Has((Role)value)))
                    roles[from.actor] = (Role)value;
                return;
            }
            MiniMatch.Check(word == Word.Draw && value <= 1);
            if (!from.In || Match.world.Now < from.actAt)
                return;
            from.actAt = Match.world.Now + 0.25f;
            Draw(from, value == 1);
        }

        private void Draw(MiniPlayer player, bool drawn)
        {
            Role what = RoleOf(player);
            Match.Arm(player, !drawn || what < Role.Killer ? MiniArms.None : what == Role.Killer ? MiniArms.Knife : MiniArms.Pistol);
        }

        private static bool Close(MiniPlayer player, Vector3 spot)
        {
            float reach = 0.75f * Mathf.Max(player.body.scale, 0.5f);
            Vector3 up = spot + Vector3.up * 0.3f;
            return (player.body.head - up).magnitude < reach + 0.2f || (player.body.left - up).magnitude < reach || (player.body.right - up).magnitude < reach;
        }

        public override void Tick(float delta)
        {
            if (!dealt)
            {
                Deal();
                return;
            }
            if (askedAt >= 0f)
            {
                if (Match.Clock < askedAt + 3f)
                    return;
                askedAt = -1f;
                if (!Has(Role.Killer))
                {
                    Match.Note(KillerLeft);
                    End(false);
                    return;
                }
                if (!Has(Role.Armed) && gun == null)
                {
                    gun = Spot();
                    Match.Note(GunLies);
                }
                foreach (MiniPlayer player in Match.Roster)
                    if (player.playing)
                        TellRole(player);
                Match.Changed();
            }

            for (int i = 0; i < PartsOut; i++)
                if (partAt[i] != 0f)
                {
                    if (Match.Clock > partAt[i])
                        Lay(i);
                }
                else
                    foreach (MiniPlayer player in Match.Roster)
                        if (player.In && player.placed && Close(player, parts[i]))
                        {
                            Took(player, i);
                            break;
                        }

            if (gun.HasValue)
                foreach (MiniPlayer player in Match.Roster)
                    // The killer walks over it and nothing happens, which others can notice
                    if (player.In && player.placed && RoleOf(player) == Role.Innocent && !banned.Contains(player.actor) && Close(player, gun.Value))
                    {
                        gun = null;
                        roles[player.actor] = Role.Armed;
                        TellRole(player);
                        Match.Note(GunTaken);
                        Match.Changed();
                        break;
                    }

            foreach (MiniPlayer bot in Match.Roster.ToArray())
                if (bot.Bot && bot.In && Match.Phase == MiniPhase.Playing)
                    Steer(bot, delta);
            if (Match.Phase == MiniPhase.Playing)
                Judge();
        }

        public override void Took(MiniPlayer player, int part)
        {
            parts[part] = new Vector3(float.NaN, 0f, 0f);
            partAt[part] = Match.Clock + 6f + (float)Match.Random.NextDouble() * 10f;
            Match.Score(player, 1);
            if (player.points % needed[Option(1)] != 0)
                return;
            // The killer is told nothing of use, but the parts count the same for everyone to see
            int clue = 0;
            if (RoleOf(player) != Role.Killer)
            {
                if (!told.TryGetValue(player.actor, out HashSet<int> known))
                    told[player.actor] = known = new HashSet<int>();
                List<MiniPlayer> could = Match.Roster.FindAll(other => other.In && other != player && RoleOf(other) != Role.Killer && !known.Contains(other.actor));
                if (could.Count > 0)
                    known.Add(clue = could[Match.Random.Next(could.Count)].actor);
            }
            Match.Tell(player, writer =>
            {
                writer.Write((byte)Word.Clue);
                writer.Write((ushort)clue);
            });
        }
        #endregion

        #region Bots
        private MiniPlayer Seen(MiniPlayer bot, float reach, System.Func<MiniPlayer, bool> which, out int count)
        {
            MiniPlayer best = null;
            count = 0;
            float near = reach;
            foreach (MiniPlayer other in Match.Roster)
            {
                if (other == bot || !other.In || !other.placed || !which(other))
                    continue;
                float away = (other.body.head - bot.body.head).magnitude;
                if (away >= reach || !Arena.Clear(bot.body.head, other.body.head))
                    continue;
                count++;
                if (away >= near)
                    continue;
                near = away;
                best = other;
            }
            return best;
        }

        private void Steer(MiniPlayer bot, float delta)
        {
            float now = Match.world.Now;
            Role what = RoleOf(bot);
            Vector3 feet = MiniMatch.FeetOf(bot);
            if (now > bot.thinkAt)
            {
                bot.thinkAt = now + 0.5f;
                bot.own[0] = 0f;
                if (what == Role.Killer && Match.Clock > 12f)
                {
                    // Only when nobody else can see it, or when the time runs out
                    MiniPlayer victim = Seen(bot, 9f, other => true, out int count);
                    if (victim != null && (count == 1 || Match.Left < 60f) && now > bot.aimAt)
                        bot.own[0] = victim.actor;
                }
                else if (what != Role.Killer && Seen(bot, 12f, other => other.weapon == MiniArms.Knife, out _) is MiniPlayer danger)
                    bot.own[0] = danger.actor;
                Draw(bot, bot.own[0] != 0f);

                Vector3 flat = bot.goal - feet;
                flat.y = 0f;
                // own[1] is how long it has not got any closer
                bot.own[1] = flat.magnitude > bot.own[2] - 0.3f ? bot.own[1] + 0.5f : 0f;
                bot.own[2] = flat.magnitude;
                if (flat.magnitude < 0.5f || bot.own[1] > 1.5f || Match.Clock < 1f)
                    Wander(bot, feet);
            }

            MiniPlayer other = bot.own[0] == 0f ? null : Match.Find((int)bot.own[0]);
            if (other == null || !other.In)
            {
                Match.Walk(bot, bot.goal, 2.8f, delta);
                return;
            }
            Vector3 way = other.body.head - bot.body.head;
            if (what == Role.Killer)
            {
                Match.Walk(bot, other.body.head, 4.2f, delta, other.body.head);
                if (way.magnitude > 1.4f || now < bot.actAt)
                    return;
                bot.actAt = now + 1f;
                bot.aimAt = now + 8f;
                Match.BotShot(bot, other, true, 60f);
            }
            else if (what == Role.Armed)
            {
                Match.Walk(bot, feet - way, 1.5f, delta, other.body.head);
                if (now < bot.actAt)
                    return;
                bot.actAt = now + 1.1f;
                Match.BotShot(bot, other, Match.Random.NextDouble() < 0.18f, 24f);
            }
            else
                Match.Walk(bot, feet - way * 3f, 3.8f, delta);
        }

        private void Wander(MiniPlayer bot, Vector3 feet)
        {
            bot.own[1] = 0f;
            bot.own[2] = 99f;
            Vector3 eye = feet + Vector3.up * 0.4f;
            List<Vector3> seen = new List<Vector3>();
            foreach (Vector3 part in parts)
                if (!float.IsNaN(part.x) && Arena.Clear(eye, part + Vector3.up * 0.4f, 0.1f))
                    seen.Add(part);
            if (seen.Count == 0 || Match.Random.Next(3) == 0)
                foreach (Vector3 spot in Arena.spots)
                    if ((spot - feet).magnitude > 1.5f && Arena.Clear(eye, spot + Vector3.up * 0.4f, 0.25f))
                        seen.Add(spot);
            bot.goal = seen.Count > 0 ? seen[Match.Random.Next(seen.Count)] : Arena.spots[Match.Random.Next(Arena.spots.Count)];
        }
        #endregion

        #region Everyone
        public override void Told(BinaryReader reader)
        {
            Word word = (Word)reader.ReadByte();
            switch (word)
            {
                case Word.Role:
                    byte sent = reader.ReadByte();
                    MiniMatch.Check(sent > 0 && sent <= (byte)Role.Armed);
                    role = (Role)sent;
                    roleAt = Match.Clock;
                    return;
                case Word.Clue:
                    int actor = reader.ReadUInt16();
                    if (actor != 0 && Match.Find(actor) != null && !cleared.Contains(actor))
                        cleared.Add(actor);
                    Match.world.Noted(actor != 0 ? NotKiller : NoClue, actor, 0, 0);
                    return;
                case Word.WhoAreYou:
                    Match.Ask(writer =>
                    {
                        writer.Write((byte)Word.WhoAreYou);
                        writer.Write((byte)role);
                    });
                    return;
                default:
                    MiniMatch.Check(false);
                    return;
            }
        }

        public override void Pressed()
        {
            MiniPlayer me = Match.Mine;
            if (me == null || !me.In || role < Role.Killer || Match.Phase != MiniPhase.Playing || Match.world.Now < drawAt)
                return;
            drawAt = Match.world.Now + 0.3f;
            bool draw = me.weapon == MiniArms.None;
            Match.Ask(writer =>
            {
                writer.Write((byte)Word.Draw);
                writer.Write(draw ? (byte)1 : (byte)0);
            });
        }

        public override void Follow(float delta)
        {
            Props.Clear();
            for (int i = 0; i < PartsOut; i++)
                Props.Add(new MiniProp { kind = MiniThing.Part, shown = dealt && !float.IsNaN(parts[i].x), at = float.IsNaN(parts[i].x) ? Vector3.zero : parts[i], color = brass });
            Props.Add(new MiniProp { kind = MiniThing.Gun, shown = gun.HasValue, at = gun ?? Vector3.zero, color = brass });
            foreach (Vector3 grave in graves)
                Props.Add(new MiniProp { kind = MiniThing.Grave, shown = true, at = grave, color = gray });
        }

        public override void Write(BinaryWriter writer)
        {
            writer.Write((byte)((dealt ? 1 : 0) | (gun.HasValue ? 2 : 0)));
            int lying = 0;
            for (int i = 0; i < PartsOut; i++)
                if (!float.IsNaN(parts[i].x))
                    lying |= 1 << i;
            writer.Write((ushort)lying);
            for (int i = 0; i < PartsOut; i++)
                if (!float.IsNaN(parts[i].x))
                    MiniMatch.WritePoint(writer, parts[i]);
            if (gun.HasValue)
                MiniMatch.WritePoint(writer, gun.Value);
            writer.Write((byte)graves.Count);
            foreach (Vector3 grave in graves)
                MiniMatch.WritePoint(writer, grave);
            bool over = Match.Phase >= MiniPhase.RoundOver;
            writer.Write((byte)(over ? ends.Count : 0));
            if (!over)
                return;
            foreach (KeyValuePair<int, Role> end in ends)
            {
                writer.Write((ushort)end.Key);
                writer.Write((byte)end.Value);
            }
        }

        public override void Read(BinaryReader reader)
        {
            byte flags = reader.ReadByte();
            int lying = reader.ReadUInt16();
            MiniMatch.Check(flags <= 3 && lying < 1 << PartsOut);
            for (int i = 0; i < PartsOut; i++)
                parts[i] = (lying >> i & 1) != 0 ? MiniMatch.ReadPoint(reader) : new Vector3(float.NaN, 0f, 0f);
            gun = (flags & 2) != 0 ? MiniMatch.ReadPoint(reader) : (Vector3?)null;
            int count = reader.ReadByte();
            MiniMatch.Check(count <= MiniMatch.MostPlayers);
            graves.Clear();
            for (int i = 0; i < count; i++)
                graves.Add(MiniMatch.ReadPoint(reader));
            int over = reader.ReadByte();
            MiniMatch.Check(over <= MiniMatch.MostPlayers + MiniMatch.MostBots);
            if (Match.Phase == MiniPhase.Countdown)
                Forget();
            dealt = (flags & 1) != 0;
            ends.Clear();
            for (int i = 0; i < over; i++)
            {
                int actor = reader.ReadUInt16();
                byte was = reader.ReadByte();
                MiniMatch.Check(was <= (byte)Role.Armed);
                ends[actor] = (Role)was;
            }
        }

        private (Role, int, int, bool, int) said = (Role.Unknown, -1, 0, false, 0);
        private string line;
        private float roleAt;

        public override string Status(MiniPlayer me)
        {
            if (me == null || !me.In)
                return "";
            int need = needed[Option(1)], ruled = 0;
            foreach (int actor in cleared)
                if (Match.Find(actor)?.In == true)
                    ruled++;
            (Role, int, int, bool, int) now = (role, me.points, need, me.weapon != MiniArms.None, ruled);
            if (now == said)
                return line;
            said = now;
            string drawn = me.weapon != MiniArms.None ? "hold grip to use it, A or X hides it" : "A or X takes it out";
            string what = role == Role.Killer ? $"You are the killer, {drawn}" : role == Role.Armed ? $"You have the pistol, {drawn}" : role == Role.Innocent ? "You are innocent" : "Nobody knows who is who yet";
            return line = what + (role == Role.Killer || role == Role.Unknown ? "" : $", {me.points % need}/{need} parts" + (ruled > 0 ? $", {ruled} ruled out" : ""));
        }

        public override string Shout(MiniPlayer me)
        {
            if (me == null || !me.In || role == Role.Unknown || Match.Clock > roleAt + 5f)
                return null;
            return role == Role.Killer ? "You are the killer" : role == Role.Armed ? "You have the pistol, find the killer" : "You are innocent, collect parts";
        }

        public override string Note(byte code, string a, string b, int number)
        {
            switch (code)
            {
                case GunTaken: return "Someone picked up the pistol";
                case GunLies: return "The pistol lies on the ground";
                case KillerLeft: return "The killer left";
                case NotKiller: return $"{a} {(a == "You" ? "are" : "is")} not the killer";
                case NoClue: return role == Role.Killer ? "Killers get no clue from parts" : "There is nobody left to rule out";
                default: return null;
            }
        }
        public override string NoteSound(byte code) => code == NotKiller ? "beep" : "click";

        public override string Points(MiniPlayer player) => ends.TryGetValue(player.actor, out Role was) ? was == Role.Killer ? "Killer" : was == Role.Armed ? "Pistol" : "Innocent" : player.points.ToString();

        public override string Result => ends.Count == 0 ? null : ends.TryGetValue(Match.Winner, out Role was) && was == Role.Killer ? "The killer wins" : "The killer lost";
        #endregion
    }
}