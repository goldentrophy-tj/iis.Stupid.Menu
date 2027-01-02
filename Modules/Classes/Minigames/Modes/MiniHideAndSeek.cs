/*
 * ii's Stupid Menu  Modules/Classes/Minigames/Modes/MiniHideAndSeek.cs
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
    public sealed class MiniHideAndSeek : MiniMode
    {
        private const byte Hider = 1, Seeker = 2, Found = MiniMatch.OwnNotes, Hint = MiniMatch.OwnNotes + 1, NewSeeker = MiniMatch.OwnNotes + 2;
        private const int Side = 7;
        private const float Cell = 4f, Half = Side * Cell * 0.5f, Upstairs = 3f, Corner = 1.35f;

        private static readonly int[] hideTimes = { 30, 45, 60 }, seekTimes = { 120, 180, 300 };
        private static readonly Vector3 den = new Vector3(0f, 0f, -Half - 2.6f);

        public override string Name => "Hide and Seek";
        public override string Rules => "Hide while the seekers can not see. They have to touch you to find you, and whoever is still hidden at the end wins.";
        private static readonly MiniOption[] options =
        {
            new MiniOption("Time to hide", 1, "30 s", "45 s", "60 s"),
            new MiniOption("Time to seek", 1, "2 min", "3 min", "5 min"),
            new MiniOption("Who is found", 0, "Seeks too", "Is out"),
            new MiniOption("Hints", 0, "On", "Off")
        };
        public override MiniOption[] Options => options;
        public override int Least => 2;
        public override bool OnMap => true;
        private float HideTime => hideTimes[Option(0)];
        public override float Length => HideTime + seekTimes[Option(1)];
        private bool Hiding => Match.Clock < HideTime;

        // Which cells are next to each other, the upper floor comes after the lower one
        private readonly List<int>[] ways = new List<int>[Side * Side * 2];
        private int door;

        // Only the host uses these. own[0] of a player is 1 for the ones who were seekers from the start, and is sent
        private sealed class Trip
        {
            public readonly List<Vector3> path = new List<Vector3>();
            public int next;
            public float moved;
            public bool chase;
        }
        private readonly Dictionary<int, Trip> trips = new Dictionary<int, Trip>();
        private readonly bool[] searched = new bool[Side * Side * 2];
        private float hintAt;

        #region Arena
        private static bool Stairs(int x, int z) => z == 3 && (x == 1 || x == 5);
        private static Vector3 Middle(int node) => new Vector3((node % Side + 0.5f) * Cell - Half, node >= Side * Side ? Upstairs : 0f, (node / Side % Side + 0.5f) * Cell - Half);

        public override MiniArena Build(System.Random random, int players)
        {
            MiniArena arena = new MiniArena { floor = -6f, reach = 24f, height = 13f };
            Color32 concrete = new Color32(96, 100, 104, 255), dark = new Color32(58, 62, 70, 255), deck = new Color32(122, 96, 70, 255), steel = new Color32(112, 120, 132, 255), yellow = new Color32(232, 186, 48, 255), lamp = new Color32(255, 238, 190, 255);
            Color32[] walls = { new Color32(62, 126, 128, 255), new Color32(186, 104, 58, 255), new Color32(118, 80, 132, 255), new Color32(168, 142, 66, 255) };
            Color32[] trims = { new Color32(38, 86, 92, 255), new Color32(130, 66, 38, 255), new Color32(80, 50, 94, 255), new Color32(116, 96, 42, 255) };

            arena.Box(Vector3.down * 0.5f, new Vector3(Half * 2f + 0.8f, 1f, Half * 2f + 0.8f), concrete);
            arena.Box(new Vector3(0f, Upstairs - 0.1f, (Half + 2f) * 0.5f), new Vector3(Half * 2f, 0.2f, Half - 2f), deck);
            foreach (float side in new[] { -1f, 1f })
            {
                arena.Box(new Vector3(side * (Half + 0.2f), 3f, 0f), new Vector3(0.4f, 6f, Half * 2f + 0.8f), dark).Box(new Vector3(side * (Half + 0.2f), 6.1f, 0f), new Vector3(0.6f, 0.2f, Half * 2f + 1f), yellow);
                arena.Box(new Vector3(side * (Half + 0.9f) * 0.5f, 3f, -Half - 0.2f), new Vector3(Half - 0.9f, 6f, 0.4f), dark).Box(new Vector3(0f, 6.1f, side * (Half + 0.2f)), new Vector3(Half * 2f, 0.2f, 0.6f), yellow);
            }
            arena.Box(new Vector3(0f, 3f, Half + 0.2f), new Vector3(Half * 2f, 6f, 0.4f), dark).Box(new Vector3(0f, 4.2f, -Half - 0.2f), new Vector3(1.8f, 3.6f, 0.4f), dark);
            // Where the seekers wait
            arena.Box(den + Vector3.down * 0.5f, new Vector3(8f, 1f, 4.4f), dark).Box(den + new Vector3(0f, 2.5f, 0f), new Vector3(8.4f, 0.2f, 4.6f), dark);
            arena.Box(den + new Vector3(0f, 1.2f, -2.2f), new Vector3(8f, 2.4f, 0.3f), steel).Box(den + new Vector3(-4f, 1.2f, 0f), new Vector3(0.3f, 2.4f, 4.4f), steel).Box(den + new Vector3(4f, 1.2f, 0f), new Vector3(0.3f, 2.4f, 4.4f), steel).Box(den + new Vector3(0f, 2.3f, 0f), new Vector3(3f, 0.1f, 0.4f), new Color32(255, 96, 70, 255), 0f, true, true);
            door = arena.Tile(new Vector3(0f, 1.2f, -Half - 0.2f), new Vector3(1.8f, 2.4f, 0.3f), yellow);

            for (int i = 0; i < ways.Length; i++)
                ways[i] = new List<int>();
            Carve(random, 0);
            Carve(random, 1);
            foreach (int x in new[] { 1, 5 })
            {
                Join(Side * 2 + x, Side * 4 + x + Side * Side);
                for (int step = 0; step < 6; step++)
                {
                    float top = (step + 1) * 0.5f;
                    arena.Box(new Vector3((x + 0.5f) * Cell - Half, top * 0.5f, -2f + (step + 0.5f) * Cell / 6f), new Vector3(3.8f, top, Cell / 6f), step % 2 == 0 ? deck : steel);
                }
            }

            for (int level = 0; level < 2; level++)
                for (int z = level * 4; z < Side; z++)
                    for (int x = 0; x < Side; x++)
                    {
                        int node = level * Side * Side + z * Side + x, zone = (x < 4 ? 0 : 1) + (z < 4 ? 0 : 2);
                        float high = level == 1 ? 1.8f : z > 3 ? Upstairs - 0.2f : 2.4f;
                        if (x < Side - 1)
                            Wall(arena, Middle(node) + Vector3.right * 2f, high, false, ways[node].Contains(node + 1), walls[zone], trims[zone]);
                        if (z < Side - 1 && !(level == 0 && z == 2 && Stairs(x, 3)))
                            Wall(arena, Middle(node) + Vector3.forward * 2f, level == 0 && z == 3 ? Upstairs - 0.2f : high, true, ways[node].Contains(node + Side), walls[zone], trims[zone]);
                        if (level == 1 && z == 4 && !Stairs(x, 3))
                            arena.Box(Middle(node) + new Vector3(0f, 0.35f, -1.95f), new Vector3(Cell, 0.7f, 0.1f), yellow);
                        if (level == 0 && Stairs(x, z))
                            continue;
                        foreach (float sx in new[] { -1f, 1f })
                            foreach (float sz in new[] { -1f, 1f })
                                Fill(arena, random, Middle(node), sx, sz, high, walls[zone], trims[zone]);
                        if (random.Next(3) == 0)
                            arena.Box(Middle(node) + Vector3.up * (level == 0 && z > 3 ? 2.72f : 4.4f - level), new Vector3(1.2f, 0.12f, 0.3f), lamp, 0f, true, true);
                    }

            List<int> free = new List<int>();
            for (int node = 0; node < Side * Side; node++)
                if (!Stairs(node % Side, node / Side))
                    free.Insert(random.Next(free.Count + 1), node);
            for (int i = 0; i < 24; i++)
                arena.spawns.Add(Middle(free[i]));
            return arena.Stand(new Vector3(0f, 7.5f, -Half - 5f), 14f, 6f);
        }

        private void Join(int one, int two)
        {
            ways[one].Add(two);
            ways[two].Add(one);
        }

        /// <summary>Every cell can be reached, and some more openings make ways around.</summary>
        private void Carve(System.Random random, int level)
        {
            int first = level * Side * Side, low = level * 4;
            bool[] seen = new bool[Side * Side];
            List<int> open = new List<int>();
            seen[Side * Side - 1] = true;
            open.Add(Side * Side - 1);
            while (open.Count > 0)
            {
                int at = random.Next(3) == 0 ? random.Next(open.Count) : open.Count - 1, cell = open[at], turn = random.Next(4);
                bool went = false;
                for (int i = 0; i < 4 && !went; i++)
                {
                    int next = Beside(cell, (turn + i) % 4);
                    if (next < 0 || next / Side < low || seen[next] || level == 0 && Stairs(next % Side, next / Side))
                        continue;
                    seen[next] = went = true;
                    Join(first + cell, first + next);
                    open.Add(next);
                }
                if (!went)
                    open.RemoveAt(at);
            }
            for (int cell = low * Side; cell < Side * Side; cell++)
                for (int way = 0; way < 2; way++)
                {
                    int next = Beside(cell, way);
                    if (next >= 0 && !(level == 0 && (Stairs(cell % Side, cell / Side) || Stairs(next % Side, next / Side))) && !ways[first + cell].Contains(first + next) && random.NextDouble() < 0.28)
                        Join(first + cell, first + next);
                }
        }

        private static int Beside(int cell, int way)
        {
            int x = cell % Side + (way == 0 ? 1 : way == 2 ? -1 : 0), z = cell / Side + (way == 1 ? 1 : way == 3 ? -1 : 0);
            return x < 0 || z < 0 || x >= Side || z >= Side ? -1 : z * Side + x;
        }

        private static void Wall(MiniArena arena, Vector3 at, float high, bool across, bool open, Color32 color, Color32 trim)
        {
            Vector3 Size(float wide, float tall, float deep) => across ? new Vector3(wide, tall, deep) : new Vector3(deep, tall, wide);
            Vector3 way = across ? Vector3.right : Vector3.forward, middle = at + Vector3.up * high * 0.5f;
            if (open)
                arena.Box(middle + way * 1.4f, Size(1.2f, high, 0.2f), color).Box(middle - way * 1.4f, Size(1.2f, high, 0.2f), color).Box(at + Vector3.up * (high - 0.06f), Size(Cell, 0.12f, 0.28f), trim);
            else
                arena.Box(middle, Size(Cell, high, 0.2f), color);
        }

        private static void Fill(MiniArena arena, System.Random random, Vector3 middle, float sx, float sz, float high, Color32 color, Color32 trim)
        {
            Vector3 At(float x, float y, float z) => middle + new Vector3(sx * x, y, sz * z);
            Color32 wood = new Color32(156, 116, 74, 255), woodDark = new Color32(112, 80, 50, 255), barrel = new Color32(62, 94, 148, 255), metal = new Color32(132, 140, 150, 255), copper = new Color32(178, 104, 66, 255);
            double roll = random.NextDouble();
            if (roll < 0.13)
            {
                arena.Box(At(1.3f, 0.5f, 1.3f), Vector3.one, wood).Box(At(1.3f, 0.5f, 1.3f), new Vector3(1.05f, 0.14f, 1.05f), woodDark);
                if (random.Next(2) == 0)
                    arena.Box(At(1.45f, 1.3f, 1.45f), Vector3.one * 0.6f, woodDark);
            }
            else if (roll < 0.2)
                arena.Round(At(1.45f, 0.5f, 1.45f), 0.7f, 1f, barrel).Round(At(1.45f, 0.72f, 1.45f), 0.74f, 0.08f, metal);
            else if (roll < 0.27)
                // A shelf with room to lie under it
                arena.Box(At(1.3f, 0.95f, 1.6f), new Vector3(1.2f, 0.08f, 0.6f), metal).Box(At(1.3f, 1.55f, 1.6f), new Vector3(1.2f, 0.08f, 0.6f), metal).Box(At(0.72f, 0.8f, 1.6f), new Vector3(0.08f, 1.6f, 0.6f), trim);
            else if (roll < 0.34)
                // A locker that is open to one side
                arena.Box(At(0.8f, 0.8f, 1.35f), new Vector3(0.1f, 1.6f, 1.1f), barrel).Box(At(1.35f, 1.65f, 1.35f), new Vector3(1.2f, 0.1f, 1.1f), trim);
            else if (roll < 0.62)
            {
                float tall = random.Next(3) == 0 ? 1.6f : 1.15f;
                arena.Box(At(0.78f, tall * 0.5f, 1.35f), new Vector3(0.14f, tall, 1.1f), random.Next(2) == 0 ? wood : color);
                arena.spots.Add(At(Corner, 0f, Corner));
            }
            else if (roll < 0.67)
                arena.Round(At(1.72f, high * 0.5f, 1.72f), 0.26f, high, copper);
        }
        #endregion

        #region Host
        public override void Begin()
        {
            trips.Clear();
            System.Array.Clear(searched, 0, searched.Length);
            hintAt = HideTime + 30f;
            int seekers = Mathf.Max(1, (Match.CountPlaying + 3) / 5), wait = 0;
            foreach (MiniPlayer player in Match.Roster)
            {
                if (!player.playing)
                    continue;
                player.team = player.number < seekers ? Seeker : Hider;
                player.own[0] = player.team == Seeker ? 1f : 0f;
                if (player.team == Seeker && !Match.OnMap)
                    Match.Put(player, den + Vector3.right * ((wait++ % 5 - 2) * 1.3f));
            }
        }

        public override void TakeOver()
        {
            trips.Clear();
            hintAt = Mathf.Max(HideTime, Match.Clock) + 30f;
        }

        public override bool CanHit(MiniPlayer target, MiniPlayer from) => false;
        public override void Fell(MiniPlayer player) => Match.Put(player, player.team == Seeker ? den : Match.SpawnOf(player.number));

        private int Left()
        {
            int count = 0;
            foreach (MiniPlayer player in Match.Roster)
                if (player.In && player.team == Hider)
                    count++;
            return count;
        }

        public override void Tick(float delta)
        {
            foreach (MiniPlayer bot in Match.Roster)
                if (bot.Bot && bot.In)
                    Steer(bot, delta);
            if (!Hiding)
                Touch();

            int hiders = Left();
            if (hiders == 0)
            {
                Match.EndRound(Match.Roster.FindAll(player => player.playing && player.own[0] == 1f).ToArray());
                return;
            }
            if (Match.CountIn == hiders)
            {
                // The seekers left
                if (hiders == 1)
                {
                    TimeUp();
                    return;
                }
                MiniPlayer next = Match.Roster.Find(player => player.In);
                next.team = Seeker;
                next.own[0] = 1f;
                trips.Remove(next.actor);
                Match.Note(NewSeeker, next.actor);
                Match.Changed();
            }
            if (Match.Clock < hintAt)
                return;
            hintAt = Match.Clock + 30f;
            GiveHint();
        }

        public override void TimeUp() => Match.EndRound(Match.Roster.FindAll(player => player.In && player.team == Hider).ToArray());

        private void GiveHint()
        {
            MiniPlayer close = null;
            float near = 999f;
            foreach (MiniPlayer hider in Match.Roster)
            {
                if (!hider.In || hider.team != Hider)
                    continue;
                Match.Score(hider, 1);
                foreach (MiniPlayer seeker in Match.Roster)
                    if (seeker.In && seeker.team == Seeker && seeker.placed && hider.placed && (seeker.body.head - hider.body.head).magnitude < near)
                    {
                        near = (seeker.body.head - hider.body.head).magnitude;
                        close = seeker;
                    }
            }
            if (close != null && Option(3) == 0)
                Match.Note(Hint, close.actor, 0, Mathf.Max(1, Mathf.RoundToInt(near)));
        }

        private void Touch()
        {
            for (int i = 0; i < Match.Roster.Count; i++)
            {
                MiniPlayer hider = Match.Roster[i];
                if (!hider.In || hider.team != Hider || !hider.placed)
                    continue;
                foreach (MiniPlayer seeker in Match.Roster)
                {
                    if (!seeker.In || seeker.team != Seeker || !seeker.placed || (seeker.body.head - hider.body.head).sqrMagnitude > 16f || !(seeker.Bot ? Reaches(seeker, hider) : Touches(seeker.body, hider)))
                        continue;
                    Match.Score(seeker, 1);
                    trips.Remove(hider.actor);
                    if (Option(2) == 1)
                        Match.Out(hider, seeker);
                    else
                    {
                        hider.team = Seeker;
                        Match.Note(Found, hider.actor, seeker.actor);
                        Match.Changed();
                    }
                    break;
                }
            }
        }

        private bool Touches(MiniBody seeker, MiniPlayer hider)
        {
            Vector3 head = hider.body.head, body = head + Vector3.down * 0.25f * hider.body.scale;
            // They see each other a bit late, so someone who runs is touched from further away
            float reach = 0.55f + Mathf.Min(hider.velocity.magnitude * 0.12f, 0.4f);
            return Near(seeker.head) || Near(seeker.left) || Near(seeker.right);

            bool Near(Vector3 point)
            {
                Vector3 at = (point - head).sqrMagnitude < (point - body).sqrMagnitude ? head : body;
                return (point - at).magnitude < reach && (Match.OnMap || Arena.Clear(point, at) || Arena.Clear(seeker.head, at));
            }
        }

        private bool Reaches(MiniPlayer bot, MiniPlayer hider)
        {
            Vector3 way = hider.body.head - bot.body.head;
            return way.x * way.x + way.z * way.z < 1.2f * 1.2f && way.y > -1.2f && way.y < 2.6f && (Arena.Clear(bot.body.head, hider.body.head) || Mathf.Abs(way.y) < 1.5f && Node(MiniMatch.FeetOf(bot)) == Node(MiniMatch.FeetOf(hider)));
        }
        #endregion

        #region Bots
        private static int Node(Vector3 feet)
        {
            // The door of the den leads here
            if (feet.z < -Half)
                return Side / 2;
            int x = Mathf.Clamp((int)((feet.x + Half) / Cell), 0, Side - 1), z = Mathf.Clamp((int)((feet.z + Half) / Cell), 0, Side - 1);
            bool up = feet.y > (Stairs(x, z) ? 1.5f : 2.6f);
            if (Stairs(x, z))
                z = up ? 4 : 2;
            return (up ? Side * Side + Mathf.Max(z, 4) * Side : z * Side) + x;
        }

        private static bool InCorner(Vector3 point, Vector3 middle) => Mathf.Abs(point.x - middle.x) > 0.6f && Mathf.Abs(point.z - middle.z) > 0.6f;
        private static Vector3 Beside(Vector3 point, Vector3 middle) => middle + Vector3.right * (point.x > middle.x ? Corner : -Corner);

        private Trip Plan(MiniPlayer bot, Vector3 goal)
        {
            if (!trips.TryGetValue(bot.actor, out Trip trip))
                trips[bot.actor] = trip = new Trip();
            trip.path.Clear();
            trip.next = 0;
            trip.chase = false;
            trip.moved = Match.Clock;
            Vector3 from = MiniMatch.FeetOf(bot), outside = new Vector3(0f, 0f, -Half - 1f);
            int start = Node(from), end = Node(goal);
            if (from.z < -Half - 0.1f)
                trip.path.Add(outside);
            else if (InCorner(from, Middle(start)))
                trip.path.Add(Beside(from, Middle(start)));
            if (start != end || goal.z < -Half || from.z < -Half)
            {
                int[] before = new int[ways.Length];
                Queue<int> open = new Queue<int>();
                open.Enqueue(end);
                before[end] = end + 1;
                while (open.Count > 0 && before[start] == 0)
                {
                    int cell = open.Dequeue();
                    foreach (int next in ways[cell])
                        if (before[next] == 0)
                        {
                            before[next] = cell + 1;
                            open.Enqueue(next);
                        }
                }
                Vector3 off = from - Middle(start);
                int first = before[start] - 1, away = Mathf.Abs(first - start);
                // No need to go back to the middle when it is already on the way to the next one
                if (first < 0 || trip.path.Count > 0 || start == end || (away == 1 ? Mathf.Abs(off.z) : Mathf.Abs(off.x)) > 0.4f)
                    trip.path.Add(Middle(start));
                for (int cell = start; cell != end && before[cell] > 0;)
                {
                    cell = before[cell] - 1;
                    trip.path.Add(Middle(cell));
                }
            }
            if (goal.z < -Half - 0.1f)
                trip.path.Add(outside);
            else if (InCorner(goal, Middle(end)))
                trip.path.Add(Beside(goal, Middle(end)));
            trip.path.Add(goal);
            return trip;
        }

        private void Steer(MiniPlayer bot, float delta)
        {
            bool seeks = bot.team == Seeker;
            if (seeks && Hiding)
                return;
            trips.TryGetValue(bot.actor, out Trip trip);
            if (trip == null && seeks)
                trip = Search(bot);
            else if (trip == null && Hiding)
                trip = Plan(bot, GoodCorner(bot));
            if (seeks && Match.world.Now > bot.thinkAt)
            {
                bot.thinkAt = Match.world.Now + 0.4f;
                MiniPlayer seen = Spotted(bot);
                if (seen != null)
                {
                    trip = Plan(bot, MiniMatch.FeetOf(seen));
                    trip.chase = true;
                }
            }
            if (trip == null || trip.next >= trip.path.Count)
            {
                if (seeks)
                    Search(bot);
                return;
            }

            Vector3 goal = trip.path[trip.next], feet = MiniMatch.FeetOf(bot);
            Match.Walk(bot, goal, seeks ? trip.chase ? 3.9f : 3.3f : 3.6f, delta);
            Vector3 now = MiniMatch.FeetOf(bot), step = now - feet, far = now - goal;
            step.y = far.y = 0f;
            if (step.magnitude > delta)
                trip.moved = Match.Clock;
            if (far.magnitude < 0.2f)
                trip.next++;
            else if (Match.Clock > trip.moved + 1f)
                trips.Remove(bot.actor);
        }

        /// <summary>The corner out of a few that is seen from the fewest places.</summary>
        private Vector3 GoodCorner(MiniPlayer bot)
        {
            Vector3 best = Arena.spawns[0];
            float least = float.MaxValue;
            for (int i = 0; i < 7 && Arena.spots.Count > 0; i++)
            {
                Vector3 spot = Arena.spots[Match.Random.Next(Arena.spots.Count)], eye = Vector3.up * MiniMatch.BotHeight;
                int node = Node(spot);
                float seen = (float)Match.Random.NextDouble() - Mathf.Min((spot - den).magnitude * 0.1f, 2f);
                if (Arena.Clear(Middle(node) + eye, spot + eye))
                    seen += 2f;
                foreach (int next in ways[node])
                    seen += Arena.Clear(Middle(next) + eye, spot + eye) ? 2f : 0.3f;
                foreach (MiniPlayer other in Match.Roster)
                    if (other != bot && other.In && trips.TryGetValue(other.actor, out Trip taken) && taken.path.Count > 0 && (taken.path[taken.path.Count - 1] - spot).magnitude < 1f)
                        seen += 10f;
                if (seen >= least)
                    continue;
                least = seen;
                best = spot;
            }
            return best;
        }

        private MiniPlayer Spotted(MiniPlayer bot)
        {
            MiniPlayer best = null;
            float near = 9f;
            foreach (MiniPlayer hider in Match.Roster)
            {
                if (!hider.In || hider.team != Hider || !hider.placed)
                    continue;
                Vector3 way = hider.body.head - bot.body.head;
                float away = way.magnitude;
                if (away >= near || away > 2f && Vector3.Dot(way, bot.body.forward) < away * 0.3f || !Arena.Clear(bot.body.head, hider.body.head))
                    continue;
                near = away;
                best = hider;
            }
            return best;
        }

        /// <summary>Goes to a cell close by where no seeker bot was yet, and looks into its corners.</summary>
        private Trip Search(MiniPlayer bot)
        {
            Vector3 feet = MiniMatch.FeetOf(bot);
            int best = -1;
            float near = float.MaxValue;
            for (int node = 0; node < ways.Length; node++)
            {
                if (searched[node] || ways[node].Count == 0)
                    continue;
                float away = (Middle(node) - feet).magnitude + Mathf.Abs(Middle(node).y - feet.y) * 2f + (float)Match.Random.NextDouble() * 9f;
                if (away >= near)
                    continue;
                near = away;
                best = node;
            }
            if (best < 0)
            {
                System.Array.Clear(searched, 0, searched.Length);
                return Plan(bot, den);
            }
            searched[best] = true;
            Trip trip = Plan(bot, Middle(best));
            trip.path.Add(Middle(best) + Vector3.right * 1.3f);
            trip.path.Add(Middle(best) + Vector3.left * 1.3f);
            return trip;
        }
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
            foreach (MiniPlayer player in Match.Roster)
                if (player.playing)
                {
                    MiniMatch.Check(player.team <= Seeker);
                    player.own[0] = reader.ReadBoolean() ? 1f : 0f;
                }
        }

        public override bool TileShown(int tile) => tile != door || Hiding;
        public override bool Held(MiniPlayer player) => Blind(player);
        public override bool Blind(MiniPlayer player) => player.In && player.team == Seeker && Hiding && Match.Phase <= MiniPhase.Playing;

        public override bool Mark(MiniPlayer player, out Color32 color)
        {
            color = new Color32(255, 92, 60, 255);
            return player.In && player.team == Seeker;
        }

        private int shownFor = -1, calledFor = -1;
        private string shown, called;
        private int Wait => Mathf.Clamp(Mathf.CeilToInt(HideTime - Match.Clock), 0, 99);

        public override string Status(MiniPlayer me)
        {
            int team = me != null && me.In ? me.team : 0, number = Hiding ? Wait : Left(), key = (number * 2 + (Hiding ? 1 : 0)) * 3 + team;
            if (key == shownFor)
                return shown;
            shownFor = key;
            return shown = Hiding ? team == Hider ? $"Hide, they come in {number} s" : $"Seekers start in {number} s" : $"{(team == Seeker ? "Find them, " : team == Hider ? "Stay hidden, " : "")}{number} still hidden";
        }

        public override string Shout(MiniPlayer me)
        {
            if (Match.Phase != MiniPhase.Playing || me == null || !me.In)
                return null;
            if (!Hiding)
                return Match.Clock > HideTime + 3f ? null : me.team == Seeker ? "Go and find them" : "They are coming";
            if (me.team == Hider)
                return Match.Clock < 3f ? "Go and hide" : null;
            if (calledFor != Wait)
            {
                calledFor = Wait;
                called = $"Wait {Wait} s";
            }
            return called;
        }

        public override string Note(byte code, string a, string b, int number)
        {
            switch (code)
            {
                case Found: return $"{b} found {a}";
                case Hint: return $"{a} is {number} m away from someone hidden";
                case NewSeeker: return $"{a} seeks now";
                default: return null;
            }
        }
        public override string NoteSound(byte code) => code == Found ? "click" : "beep";
        #endregion
    }
}
