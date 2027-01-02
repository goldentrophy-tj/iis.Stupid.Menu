/*
 * ii's Stupid Menu  Modules/Classes/Minigames/Modes/MiniCaptureTheFlag.cs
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
using System.IO;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minigames.Modes
{
    public sealed class MiniCaptureTheFlag : MiniMode
    {
        private const byte Red = 1, Blue = 2, Stole = MiniMatch.OwnNotes, Scored = MiniMatch.OwnNotes + 1, Returned = MiniMatch.OwnNotes + 2, Lost = MiniMatch.OwnNotes + 3, TooFast = MiniMatch.OwnNotes + 4;
        private const float Long = 24f, Wide = 15f, Reach = 1.2f, Base = 2f, TopSpeed = 13f;
        private static readonly int[] goals = { 1, 3, 5, 10 };
        private static readonly float[] waits = { 10f, 20f, 40f }, times = { 300f, 600f, 900f };
        private static readonly string[] teams = { "", "Red", "Blue" };
        private static readonly MiniOption[] options =
        {
            new MiniOption("Flags to win", 1, "1", "3", "5", "10"),
            new MiniOption("Time", 1, "5 min", "10 min", "15 min"),
            new MiniOption("Dropped flag", 1, "Back in 10 s", "Back in 20 s", "Back in 40 s"),
            new MiniOption("To score", 0, "Own flag home", "Any time")
        };
        private static readonly Color32 red = new Color32(226, 62, 54, 255), blue = new Color32(56, 120, 236, 255);

        private enum At : byte { Home, Carried, Down }
        private sealed class Flag
        {
            public At state;
            public int carrier;
            public Vector3 place;
            public float wait;
            // Only the host uses these
            public Vector3 mark;
            public float markAt;
            public bool fast;
        }

        /// <summary>Where the host planted the bases on the map, in the world. Only used on the map.</summary>
        public static readonly Vector3?[] Planted = new Vector3?[2];

        private readonly Flag[] flags = { new Flag(), new Flag() };
        private readonly Vector3[] bases = new Vector3[2];
        private readonly int[] scores = new int[2];

        public override string Name => "Capture the Flag";
        public override string Rules => "Take the flag of the other team to your base. Touch someone who has your flag to send it home.";
        public override MiniOption[] Options => options;
        public override int Least => 2;
        public override bool OnMap => true;
        public override int MapSpots => 24;
        public override bool JoinsLate => true;
        public override float Length => times[Option(1)];

        public static Color32 ColorOf(int team) => team == Red ? red : blue;

        #region Field
        private static Vector3 HomeOf(int side) => new Vector3(0f, 0.3f, side == 0 ? 3f - Long : Long - 3f);

        public override MiniArena Build(System.Random random, int players)
        {
            MiniArena arena = new MiniArena { floor = -5f, reach = Long + 5f, height = 14f };
            Color32 grass = new Color32(86, 140, 78, 255), dirt = new Color32(122, 92, 62, 255), stone = new Color32(142, 148, 156, 255), cap = new Color32(184, 190, 196, 255), wood = new Color32(150, 106, 64, 255), line = new Color32(236, 240, 230, 255);
            arena.Of(MiniStuff.Grass).Box(Vector3.down * 0.5f, new Vector3(Wide * 2f, 1f, Long * 2f), new Color32(112, 176, 88, 255)).Of(MiniStuff.Dirt).Box(Vector3.down * 1.5f, new Vector3(Wide * 2f - 1f, 1f, Long * 2f - 1f), dirt).Of(MiniStuff.Plaster).Box(Vector3.up * 0.01f, new Vector3(Wide * 2f, 0.02f, 0.25f), line, 0f, true);
            foreach (float side in new[] { -1f, 1f })
            {
                arena.Of(MiniStuff.Stone).Box(new Vector3(side * (Wide + 0.25f), 1.5f, 0f), new Vector3(0.5f, 5f, Long * 2f + 1f), stone).Of(MiniStuff.Rock, 0.04f).Box(new Vector3(side * (Wide + 0.25f), 4.1f, 0f), new Vector3(0.8f, 0.2f, Long * 2f + 1.2f), cap)
                    .Of(MiniStuff.Stone).Box(new Vector3(0f, 1.5f, side * (Long + 0.25f)), new Vector3(Wide * 2f, 5f, 0.5f), stone).Of(MiniStuff.Rock, 0.04f).Box(new Vector3(0f, 4.1f, side * (Long + 0.25f)), new Vector3(Wide * 2f, 0.2f, 0.8f), side < 0f ? red : blue);
                Color32 team = side < 0f ? red : blue, dark = Color32.Lerp(team, new Color32(20, 22, 28, 255), 0.5f);
                Vector3 home = HomeOf(side < 0f ? 0 : 1);
                for (float z = -Long + 0.6f; z < Long; z += 1.6f)
                    arena.Box(new Vector3(side * (Wide + 0.25f), 4.5f, z), new Vector3(0.62f, 0.65f, 0.85f), stone, 0f, true);
                for (float x = -Wide + 0.9f; x < Wide; x += 1.6f)
                    arena.Box(new Vector3(x, 4.5f, side * (Long + 0.25f)), new Vector3(0.85f, 0.65f, 0.62f), Color32.Lerp(stone, team, 0.45f), 0f, true);
                string name = side < 0f ? "red" : "blue";
                foreach (float x in new[] { -10.5f, -5f, 5f, 10.5f })
                    arena.Model("banner " + name, () => MiniFurniture.Banner(team, 1.5f, 2.4f), new Vector3(x, 3.5f, side * Long), side > 0f ? 0f : 180f);
                foreach (float x in new[] { -1f, 1f })
                    for (int i = 0; i < 4; i++)
                    {
                        int seed = i;
                        arena.Model(i % 2 == 0 ? "bush" + i : "rocks" + i, i % 2 == 0 ? (System.Func<ToyMesh>)(() => MiniFurniture.Bush(seed)) : () => MiniFurniture.Clutter(seed), new Vector3(x * (Wide - 0.45f - i % 2 * 0.15f), 0f, side * (3f + i * 5.2f + (x > 0f ? 1.4f : 0f))), i * 70f);
                    }
                arena.Of(MiniStuff.Rock, 0.05f).Round(home + Vector3.down * 0.15f, Base * 2f + 0.6f, 0.3f, dark).Of(MiniStuff.Metal, 0.03f).Round(home + Vector3.down * 0.13f, Base * 2f, 0.3f, team, MiniShape.Round, true);
                // A fort with a way in on three sides
                foreach (float end in new[] { -1f, 1f })
                    arena.Of(MiniStuff.Planks, 0.03f).Box(new Vector3(end * 4.6f, 1.1f, home.z - side * 1.6f), new Vector3(0.5f, 2.2f, 3.4f), dark).Box(new Vector3(end * 3.4f, 1.1f, home.z - side * 4.4f), new Vector3(2.9f, 2.2f, 0.5f), team).Of(MiniStuff.Rock, 0.04f).Box(new Vector3(end * 3.4f, 2.3f, home.z - side * 4.4f), new Vector3(3.1f, 0.2f, 0.7f), cap);
                arena.Of(MiniStuff.Planks, 0.04f).Box(new Vector3(0f, 0.55f, home.z - side * 7f), new Vector3(3f, 1.1f, 0.5f), wood);
            }

            // Half of the field is made up and turned around for the other team, so both have the same way to go
            for (int row = 0; row < 3; row++)
                for (int column = 0; column < 4; column++)
                {
                    float x = -11f + column * 7.3f + ((float)random.NextDouble() - 0.5f) * 3f, z = -2.6f - row * 4.1f - (float)random.NextDouble() * 1.4f, yaw = random.Next(4) * 45f;
                    int kind = random.Next(5);
                    if (kind == 4 || Mathf.Abs(x) < 6.5f && z < -9f)
                        continue;
                    for (int turn = -1; turn < 2; turn += 2)
                    {
                        Vector3 at = new Vector3(x * turn, 0f, z * turn);
                        if (kind == 0)
                            arena.Of(MiniStuff.Stone).Box(at + Vector3.up * 0.55f, new Vector3(2.6f, 1.1f, 0.5f), stone, yaw).Of(MiniStuff.Rock, 0.035f).Box(at + Vector3.up * 1.15f, new Vector3(2.7f, 0.1f, 0.6f), cap, yaw);
                        else if (kind == 1)
                            arena.Of(MiniStuff.Hidden).Box(at + Vector3.up * 0.5f, Vector3.one, wood, yaw).Box(at + Vector3.up * 1.3f, Vector3.one * 0.6f, wood, yaw + 20f).Model("crate", () => MiniFurniture.Crate(1f, wood), at, yaw).Model("box", () => MiniFurniture.Crate(0.6f, wood), at + Vector3.up, yaw + 20f);
                        else if (kind == 2)
                            arena.Of(MiniStuff.Hidden).Round(at + Vector3.up * 1.6f, 0.9f, 3.2f, stone).Round(at + Vector3.up * 3.3f, 1.2f, 0.2f, cap).Model("column", () => MiniFurniture.Column(0.45f, 3.4f, stone), at);
                        else
                            arena.Of(MiniStuff.Dirt, 0.18f).Round(at + Vector3.up * 0.25f, 3f, 0.5f, dirt).Of(MiniStuff.Grass, 0.2f).Round(at + Vector3.up * 0.5f, 2.2f, 0.5f, new Color32(112, 176, 88, 255));
                    }
                }

            // The even ones are red, see Begin
            for (int i = 0; i < 24; i++)
                arena.spawns.Add(HomeOf(i % 2) + new Vector3((i / 2 % 6 - 2.5f) * 1.2f, -0.3f, (i / 12 + 2.6f) * (i % 2 == 0 ? 1f : -1f)));
            return arena.Of(MiniStuff.Wood, 0.03f).Stand(new Vector3(Wide + 4.5f, 4.5f, 0f), 5f, 14f);
        }
        #endregion

        #region Host
        public override void Begin()
        {
            for (int i = 0; i < 2; i++)
            {
                flags[i].state = At.Home;
                flags[i].carrier = scores[i] = 0;
                flags[i].fast = false;
                bases[i] = HomeOf(i);
            }
            if (Match.OnMap)
                FindBases();
            foreach (MiniPlayer player in Match.Roster)
                if (player.playing)
                {
                    player.team = player.number % 2 == 0 ? Red : Blue;
                    Home(player, player.number);
                }
        }

        private void Home(MiniPlayer player, int number) =>
            Match.Put(player, Match.OnMap ? bases[player.team - 1] : Match.SpawnOf(number / 2 % 12 * 2 + player.team - 1));

        private void FindBases()
        {
            float most = -1f;
            Vector3 one = Match.SpawnOf(0), two = one;
            for (int i = 0; i < MapSpots; i++)
                for (int j = 0; j < i; j++)
                {
                    float apart = (Match.SpawnOf(i) - Match.SpawnOf(j)).magnitude;
                    if (apart <= most)
                        continue;
                    most = apart;
                    (one, two) = (Match.SpawnOf(i), Match.SpawnOf(j));
                }
            Vector3?[] planted = new Vector3?[2];
            for (int i = 0; i < 2; i++)
                if (Planted[i].HasValue && (Planted[i].Value - Match.Origin).magnitude < 110f)
                    planted[i] = Planted[i].Value - Match.Origin;
            if (planted[0].HasValue && planted[1].HasValue && (planted[0].Value - planted[1].Value).magnitude < Base * 4f)
            {
                Match.world.Told("The two bases are too close together, so new ones were picked.");
                planted[0] = planted[1] = null;
            }
            for (int i = 0; i < 2; i++)
                if (planted[i].HasValue && !planted[1 - i].HasValue)
                    planted[1 - i] = (one - planted[i].Value).magnitude > (two - planted[i].Value).magnitude ? one : two;
            bases[0] = planted[0] ?? one;
            bases[1] = planted[1] ?? two;
        }

        private int CountOf(int team)
        {
            int count = 0;
            foreach (MiniPlayer player in Match.Roster)
                if (player.In && player.team == team)
                    count++;
            return count;
        }

        public override void Spawned(MiniPlayer player)
        {
            player.team = CountOf(Red) - (player.team == Red ? 1 : 0) <= CountOf(Blue) - (player.team == Blue ? 1 : 0) ? Red : Blue;
            Home(player, player.number);
        }

        public override bool CanHit(MiniPlayer target, MiniPlayer from) => false;

        public override void Fell(MiniPlayer player)
        {
            foreach (Flag flag in flags)
                if (flag.state == At.Carried && flag.carrier == player.actor)
                    Back(flag, null);
            Home(player, player.number);
        }

        public override void Gone(MiniPlayer player)
        {
            foreach (Flag flag in flags)
                if (flag.state == At.Carried && flag.carrier == player.actor)
                    Drop(flag, player, Lost);
        }

        private void Drop(Flag flag, MiniPlayer from, byte note)
        {
            if (from == null || !from.placed)
            {
                Back(flag, null);
                return;
            }
            flag.state = At.Down;
            flag.place = Match.Floor(from);
            flag.wait = waits[Option(2)];
            flag.carrier = 0;
            Match.Note(note, from.actor, 0, flag == flags[0] ? Red : Blue);
            Match.Changed();
        }

        private void Back(Flag flag, MiniPlayer by)
        {
            flag.state = At.Home;
            flag.carrier = 0;
            Match.Note(Returned, by?.actor ?? 0, 0, flag == flags[0] ? Red : Blue);
            Match.Changed();
        }

        private bool IsAt(MiniPlayer player, Vector3 spot, float reach)
        {
            Vector3 way = player.body.head - spot;
            return way.y > -1f && way.y < 2.6f && way.x * way.x + way.z * way.z < reach * reach;
        }

        public override void Tick(float delta)
        {
            foreach (MiniPlayer bot in Match.Roster)
                if (bot.Bot && bot.In)
                    Steer(bot, delta);

            for (int i = 0; i < 2 && Match.Phase == MiniPhase.Playing; i++)
                if (flags[i].state == At.Carried)
                    Carried(i);
                else
                    Free(i, delta);

            if (Match.Phase != MiniPhase.Playing)
                return;
            int reds = CountOf(Red), blues = CountOf(Blue);
            if (reds + blues > 0 && (reds == 0 || blues == 0))
                Win(reds == 0 ? Blue : Red);
        }

        private void Free(int index, float delta)
        {
            Flag flag = flags[index];
            int team = index + 1;
            Vector3 spot = flag.state == At.Home ? bases[index] : flag.place;
            foreach (MiniPlayer player in Match.Roster)
            {
                if (!player.In || !player.placed || player.team == team && flag.state == At.Home || !IsAt(player, spot, Reach * Mathf.Clamp(player.body.scale, 0.7f, 2f)))
                    continue;
                if (player.team == team)
                {
                    Match.Score(player, 1);
                    Back(flag, player);
                    return;
                }
                if (flags[1 - index].carrier == player.actor || Match.world.Now < player.own[0])
                    continue;
                flag.state = At.Carried;
                flag.carrier = player.actor;
                flag.mark = player.body.head;
                flag.markAt = Match.world.Now;
                flag.fast = false;
                Match.Note(Stole, player.actor, 0, team);
                Match.Changed();
                return;
            }
            if (flag.state == At.Down && (flag.wait -= delta) <= 0f)
                Back(flag, null);
        }

        private void Carried(int index)
        {
            Flag flag = flags[index];
            int team = index + 1;
            MiniPlayer carrier = Match.Find(flag.carrier);
            if (carrier == null || !carrier.In)
            {
                Drop(flag, carrier, Lost);
                return;
            }
            if (!carrier.placed)
                return;

            foreach (MiniPlayer other in Match.Roster)
                if (other.In && other.team == team && Match.Touches(other, carrier))
                {
                    Match.Score(other, 2);
                    carrier.own[0] = Match.world.Now + 5f;
                    Back(flag, other);
                    return;
                }

            // Nobody gets this fast by themselves for a second, so this stops every mod that helps, also on a changed menu
            float now = Match.world.Now;
            if (flag.markAt == 0f)
            {
                flag.mark = carrier.body.head;
                flag.markAt = now;
            }
            if (now > flag.markAt + 1f)
            {
                Vector3 way = carrier.body.head - flag.mark;
                bool fast = new Vector2(way.x, way.z).magnitude / (now - flag.markAt) > TopSpeed * Mathf.Max(1f, carrier.body.scale);
                flag.mark = carrier.body.head;
                flag.markAt = now;
                if (fast && (flag.fast || way.magnitude > TopSpeed * 2f))
                {
                    carrier.own[0] = now + 3f;
                    Drop(flag, carrier, TooFast);
                    return;
                }
                flag.fast = fast;
            }

            if (Option(3) == 0 && flags[1 - index].state != At.Home || flag.fast || !IsAt(carrier, bases[carrier.team - 1], Base))
                return;
            // Still moving too fast is only known after a second, so a jump right to the base is looked at here
            Vector3 jump = carrier.body.head - flag.mark;
            if (new Vector2(jump.x, jump.z).magnitude > TopSpeed * Mathf.Max(1f, carrier.body.scale) * (now - flag.markAt) + 3f)
                return;
            flag.state = At.Home;
            flag.carrier = 0;
            scores[carrier.team - 1]++;
            Match.Score(carrier, 5);
            Match.Note(Scored, carrier.actor, 0, carrier.team);
            Match.Changed();
            if (scores[carrier.team - 1] >= goals[Option(0)])
                Win(carrier.team);
        }

        private void Win(int team) => Match.EndRound(Match.Where(player => player.playing && player.team == team));

        public override void TimeUp()
        {
            if (scores[0] == scores[1])
                Match.EndRound();
            else
                Win(scores[0] > scores[1] ? Red : Blue);
        }

        public override void TakeOver()
        {
            foreach (Flag flag in flags)
            {
                flag.markAt = 0f;
                flag.fast = false;
                if (flag.state == At.Carried && Match.Find(flag.carrier) == null)
                    Back(flag, null);
            }
        }

        private void Steer(MiniPlayer bot, float delta)
        {
            Flag mine = flags[bot.team - 1], theirs = flags[2 - bot.team];
            bool defends = bot.number / 2 % 3 == 1;
            Vector3 goal;
            if (theirs.state == At.Carried && theirs.carrier == bot.actor)
                goal = bases[bot.team - 1];
            else if (mine.state == At.Down || mine.state == At.Carried && (defends || Option(3) == 0 && theirs.state == At.Carried))
                goal = PlaceOf(bot.team - 1);
            else if (defends)
                goal = bases[bot.team - 1] + new Vector3(Mathf.Sin(Match.Clock * 0.5f + bot.number) * 7f, 0f, (bot.team == Red ? 8f : -8f) + Mathf.Cos(Match.Clock * 0.5f + bot.number) * 2f);
            else if (theirs.state == At.Carried)
                goal = PlaceOf(2 - bot.team) + Vector3.right * (bot.number % 2 == 0 ? 2f : -2f);
            else
                goal = PlaceOf(2 - bot.team);

            // Around what is in the way for a moment when it does not get on
            float now = Match.world.Now;
            if (now > bot.thinkAt)
            {
                bot.thinkAt = now + 1.2f;
                Vector3 feet = MiniMatch.FeetOf(bot);
                bot.own[1] = (feet - bot.goal).magnitude < 1f && (goal - feet).magnitude > 2f ? now + 1f : 0f;
                bot.goal = feet;
                bot.own[2] = (float)Match.Random.NextDouble() * 6.28f;
            }
            if (now < bot.own[1])
                goal = MiniMatch.FeetOf(bot) + new Vector3(Mathf.Sin(bot.own[2]), 0f, Mathf.Cos(bot.own[2])) * 4f;
            Match.Walk(bot, goal, theirs.carrier == bot.actor ? 4.2f : 4f, delta);
        }
        #endregion

        #region Everyone
        private Vector3 PlaceOf(int index)
        {
            Flag flag = flags[index];
            return flag.state == At.Home ? bases[index] : flag.state == At.Carried && Match.Find(flag.carrier) is MiniPlayer carrier ? carrier.body.head + Vector3.down * MiniMatch.BotHeight : flag.place;
        }

        public override void Follow(float delta)
        {
            Props.Clear();
            for (int i = 0; i < 2; i++)
                Props.Add(new MiniProp { kind = MiniThing.Flag, shown = true, color = ColorOf(i + 1), at = flags[i].state == At.Down ? flags[i].place : bases[i], carrier = flags[i].state == At.Carried ? flags[i].carrier : 0 });
        }

        public override void Write(BinaryWriter writer)
        {
            for (int i = 0; i < 2; i++)
            {
                MiniMatch.WritePoint(writer, bases[i]);
                writer.Write((byte)scores[i]);
                writer.Write((byte)flags[i].state);
                writer.Write((ushort)flags[i].carrier);
                MiniMatch.WritePoint(writer, flags[i].place);
                writer.Write((byte)Mathf.Clamp(Mathf.CeilToInt(flags[i].wait), 0, 255));
            }
        }

        public override void Read(BinaryReader reader)
        {
            for (int i = 0; i < 2; i++)
            {
                Vector3 at = MiniMatch.ReadPoint(reader);
                byte score = reader.ReadByte(), state = reader.ReadByte();
                ushort carrier = reader.ReadUInt16();
                Vector3 place = MiniMatch.ReadPoint(reader);
                byte wait = reader.ReadByte();
                MiniMatch.Check(score <= goals[goals.Length - 1] && state <= (byte)At.Down && (state == (byte)At.Carried) == (carrier != 0) && wait <= 40);
                bases[i] = at;
                scores[i] = score;
                flags[i].state = (At)state;
                flags[i].carrier = carrier;
                flags[i].place = place;
                flags[i].wait = wait;
            }
            foreach (MiniPlayer player in Match.Roster)
                MiniMatch.Check(player.team <= Blue);
        }

        public override bool Mark(MiniPlayer player, out Color32 color)
        {
            color = ColorOf(player.team);
            return player.In && player.team != 0;
        }

        private (int, int, int, int) said = (-1, 0, 0, 0);
        private string line;

        public override string Status(MiniPlayer me)
        {
            int team = me?.team ?? 0, mine = team == 0 ? 0 : (int)flags[team - 1].state, theirs = team == 0 ? 0 : flags[2 - team].state == At.Carried && flags[2 - team].carrier == me.actor ? 9 : (int)flags[2 - team].state;
            if (said == (scores[0] * 100 + scores[1], team, mine, theirs))
                return line;
            said = (scores[0] * 100 + scores[1], team, mine, theirs);
            string what = team == 0 ? "" : theirs == 9 ? mine == (int)At.Home || Option(3) == 1 ? "bring their flag home" : "get your flag back first" : mine == (int)At.Carried ? "they have your flag" : mine == (int)At.Down ? "your flag lies around" : "get their flag";
            return line = $"Red {scores[0]} : {scores[1]} Blue" + (team == 0 ? "" : $", you are {teams[team]}, {what}");
        }

        public override string Shout(MiniPlayer me) => Match.Clock < 3f && me != null && me.In ? me.team == Red ? "You are on the red team" : "You are on the blue team" : null;

        public override string Note(byte code, string a, string b, int number)
        {
            string flag = number == Red ? "the red flag" : "the blue flag";
            switch (code)
            {
                case Stole: return $"{a} took {flag}";
                case Scored: return $"{a} scored for {(number == Red ? "red" : "blue")}";
                case Returned: return a == "" ? $"{flag.Replace("the", "The")} is back home" : $"{a} sent {flag} home";
                case Lost: return $"{a} dropped {flag}";
                case TooFast: return $"{a} went too fast and dropped {flag}";
                default: return null;
            }
        }
        public override string NoteSound(byte code) => code == Scored ? "clang" : code == Stole ? "beep" : "click";

        public override string Result => Match.Winner == 0 || !(Match.Find(Match.Winner) is MiniPlayer winner) || winner.team == 0 ? null : $"{teams[winner.team]} wins{(Match.Rounds > 1 ? " the round" : "")}, {scores[0]} : {scores[1]}";
        #endregion
    }
}