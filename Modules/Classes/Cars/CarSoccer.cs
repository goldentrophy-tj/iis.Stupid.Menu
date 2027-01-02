/*
 * ii's Stupid Menu  Modules/Classes/Cars/CarSoccer.cs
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

using iiMenu.Modules.Classes.Fortnite;
using iiMenu.Modules.Classes.Toys;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Interface;
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace iiMenu.Modules.Classes.Cars
{
    /// <summary>Two teams of cars, a huge ball and two goals. Whoever started it keeps the score, and the one who is in it the longest takes over when they leave.</summary>
    public static class CarSoccer
    {
        private const byte State = CarNet.Soccer, Join = CarNet.Soccer + 1, Quit = CarNet.Soccer + 2, Ball = CarNet.Soccer + 3, Closed = CarNet.Soccer + 4;
        private const string Tag = "CAR SOCCER";
        private const int PerTeam = 4, Ready = 3000, Celebrate = 3500, Podium = 10000, Gather = 4000, Sure = 300;
        private const float BoostUse = 30f, JumpSpeed = 4.6f;

        private enum Phase : byte { Warmup, Countdown, Play, Goal, Over }

        private struct Player
        {
            public int actor;
            public bool orange;
            public byte slot;
        }

        private sealed class Match
        {
            public int host, started, phaseAt, left, ballAt, scorer;
            public Vector3 place;
            public float turn;
            public byte size, ball, blue, orange, minutes;
            public bool overtime;
            public Phase phase;
            public ushort kickoff;
            public readonly List<Player> players = new List<Player>();

            public Quaternion Facing => Quaternion.Euler(0f, turn, 0f);
            public int Remaining(int now) => phase == Phase.Play && !overtime ? Mathf.Max(0, left - (now - phaseAt)) : left;
        }

        public static readonly string[] Teams = { "Auto", "Blue", "Orange" }, BallNames = { "Normal", "Big", "Huge" };
        private static readonly float[] balls = { 1.1f, 1.4f, 1.8f };
        public static int team, size = 1, ballSize, minutes = 5;

        private static bool on;
        private static Match match;
        private static CarBall ball;
        private static CarPitchView view;
        private static Phase seenPhase;
        private static ushort seenKickoff;
        private static int seenBlue, goalSince, jumps, boostShown = -1;
        private static float stateAt, jumpedAt, boost, touchedAt, joinAt, hudAt, rejoinAt;
        private static bool wantsIn;
        private static string hud;
        private static readonly Dictionary<int, float> askedAt = new Dictionary<int, float>();

        #region On and off
        public static void Enable()
        {
            on = true;
            ToyWorld.Use("Car Soccer");
            CarNet.Set(CarGame.Soccer, true);
        }

        public static void Disable()
        {
            on = false;
            CarNet.Set(CarGame.Soccer, false);
            Forget();
            ToyWorld.Drop("Car Soccer");
        }

        public static void NewRoom() => Forget();

        private static void Forget()
        {
            bool driving = wantsIn;
            match = null;
            ball = null;
            wantsIn = false;
            askedAt.Clear();
            view?.Remove();
            view = null;
            if (!driving)
                return;
            CarSeat.Leave(true);
            CarHud.Remove();
        }

        private static bool Host => match != null && match.host == CarNet.Me;

        private static int Find(int actor) => match == null ? -1 : match.players.FindIndex(player => player.actor == actor);

        private static void Say(string color, string text) => Notifications.SendFormat(color, Tag, text);

        private static bool TurnedOn()
        {
            if (!on)
                ToyPlayer.Error("Turn on Car Soccer first.");
            return on && ToyPlayer.Ready && ToyWorld.Exists;
        }
        #endregion

        #region Buttons
        public static void Start()
        {
            if (!TurnedOn())
                return;
            if (match != null)
            {
                ToyPlayer.Error(Host ? "You already have a pitch." : $"{CarNet.NameOf(match.host)} already has a pitch. Press Join Car Soccer.");
                return;
            }
            Vector3 way = Vector3.ProjectOnPlane(ToyPlayer.Forward, Vector3.up);
            float turn = way.sqrMagnitude > 0.001f ? Quaternion.LookRotation(way).eulerAngles.y : 0f;
            if (!Room(CarPitch.All[size], turn, out Vector3 place))
            {
                ToyPlayer.Error("There is no room for the pitch here. Try a smaller one or go outside.");
                return;
            }
            int now = CarNet.Now;
            match = new Match { host = CarNet.Me, started = now, phaseAt = now, ballAt = now, kickoff = 1, place = place, turn = turn, size = (byte)size, ball = (byte)ballSize, minutes = (byte)minutes, left = minutes * 60000 };
            Say("green", "Your pitch is ready. Others with Car Soccer on can join.");
            wantsIn = true;
            Add(CarNet.Me, team);
            Applied();
        }

        // Straight up from where you are, until nothing of the map is in the way
        private static bool Room(CarPitch pitch, float turn, out Vector3 place)
        {
            place = ToyPlayer.Head;
            if (Physics.Raycast(place, Vector3.down, out RaycastHit floor, 50f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                place = floor.point;
            // High enough to stand under it, because that is where you are again when you leave
            place.y += 2.6f;
            Vector3 half = new Vector3(pitch.halfWidth + 1f, CarPitch.Height * 0.5f, pitch.halfLength + CarPitch.GoalDepth + 1f);
            Quaternion facing = Quaternion.Euler(0f, turn, 0f);
            for (int i = 0; i < 75; i++, place.y += 2f)
                if (!Physics.CheckBox(place + Vector3.up * half.y, half, facing, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                    return true;
            return false;
        }

        public static void JoinMatch()
        {
            if (!TurnedOn())
                return;
            if (match == null)
            {
                ToyPlayer.Error("There is no pitch yet. Press Start Car Soccer.");
                return;
            }
            if (Find(CarNet.Me) >= 0)
            {
                LeaveMatch();
                return;
            }
            wantsIn = true;
            joinAt = Time.unscaledTime;
            if (Host)
            {
                Add(CarNet.Me, team);
                Applied();
            }
            else
                CarNet.Send(Join, writer => writer.Write((byte)team), true, match.host);
        }

        public static void LeaveMatch()
        {
            if (match == null || !wantsIn)
                return;
            wantsIn = false;
            CarSeat.Leave(true);
            CarHud.Remove();
            if (Host)
            {
                match.players.RemoveAll(player => player.actor == CarNet.Me);
                Applied();
            }
            else
                CarNet.Send(Quit, writer => { }, true, match.host);
        }

        public static void Stop()
        {
            if (match == null)
                return;
            if (!Host)
            {
                ToyPlayer.Error("Only the one who started it can remove the pitch.");
                return;
            }
            CarNet.Send(Closed, writer => { }, true);
            Forget();
        }

        /// <summary>The host starts over with a score of 0 : 0.</summary>
        public static void Restart()
        {
            if (Host)
                Begin();
            else
                ToyPlayer.Error("Only the one who started it can start a new match.");
        }
        #endregion

        #region The host
        private static void Add(int actor, int wish)
        {
            if (Find(actor) >= 0)
                return;
            int blue = 0, orange = 0;
            foreach (Player player in match.players)
                if (player.orange)
                    orange++;
                else
                    blue++;
            if (blue + orange >= PerTeam * 2)
                return;
            bool side = wish == 0 ? orange < blue : wish == 2;
            if ((side ? orange : blue) >= PerTeam)
                side = !side;
            byte slot = 0;
            while (match.players.Exists(player => player.orange == side && player.slot == slot))
                slot++;
            match.players.Add(new Player { actor = actor, orange = side, slot = slot });
            if (match.phase == Phase.Warmup)
                match.phaseAt = CarNet.Now;
        }

        private static void Begin()
        {
            match.blue = match.orange = 0;
            match.minutes = (byte)minutes;
            match.left = minutes * 60000;
            match.overtime = false;
            Kickoff();
        }

        private static void Kickoff()
        {
            match.phase = Phase.Countdown;
            match.phaseAt = CarNet.Now;
            match.ballAt = match.phaseAt + Ready;
            match.kickoff++;
            Applied();
        }

        private static void To(Phase phase, int now)
        {
            match.left = match.Remaining(now);
            match.phase = phase;
            match.phaseAt = now;
            Applied();
        }

        private static bool BothTeams => match.players.Exists(player => player.orange) && match.players.Exists(player => !player.orange);

        private static void Judge(int now)
        {
            int since = now - match.phaseAt, goal = ball.Goal;
            if (goal == 0)
                goalSince = 0;
            else if (goalSince == 0)
                goalSince = now == 0 ? 1 : now;
            // Someone may have got to it in time, and that takes a moment to arrive
            bool scored = goal != 0 && now - goalSince > Sure;
            switch (match.phase)
            {
                case Phase.Warmup:
                    if (BothTeams && since > Gather)
                        Begin();
                    else if (scored)
                    {
                        match.kickoff++;
                        match.ballAt = now + 1000;
                        Applied();
                    }
                    return;
                case Phase.Countdown:
                    if (since >= Ready)
                        To(Phase.Play, now);
                    return;
                case Phase.Play:
                    if (scored)
                    {
                        if (goal > 0)
                            match.blue = (byte)Mathf.Min(99, match.blue + 1);
                        else
                            match.orange = (byte)Mathf.Min(99, match.orange + 1);
                        match.scorer = ball.state.owner;
                        To(Phase.Goal, now);
                    }
                    else if (match.minutes > 0 && !match.overtime && match.Remaining(now) == 0 && goal == 0)
                    {
                        if (match.blue != match.orange)
                            To(Phase.Over, now);
                        else
                        {
                            match.left = 0;
                            match.overtime = true;
                            Kickoff();
                        }
                    }
                    return;
                case Phase.Goal:
                    if (since < Celebrate)
                        return;
                    if (match.overtime || match.left == 0 && match.minutes > 0)
                        To(Phase.Over, now);
                    else
                        Kickoff();
                    return;
                case Phase.Over:
                    if (since < Podium)
                        return;
                    match.kickoff++;
                    match.ballAt = now;
                    match.left = minutes * 60000;
                    match.overtime = false;
                    To(Phase.Warmup, now);
                    return;
            }
        }

        private static int Successor()
        {
            int next = int.MaxValue;
            foreach (Player player in match.players)
                if (CarNet.Has(player.actor, CarGame.Soccer) && CarNet.Here(player.actor))
                    next = Mathf.Min(next, player.actor);
            return next;
        }

        public static void Left(int actor)
        {
            askedAt.Remove(actor);
            if (match == null)
                return;
            bool was = match.players.RemoveAll(player => player.actor == actor) > 0;
            if (match.host == actor)
            {
                int next = Successor();
                if (next == int.MaxValue)
                {
                    Forget();
                    return;
                }
                match.host = next;
                was = true;
            }
            if (was && Host)
                Applied();
        }

        public static void Met(int actor)
        {
            if (Host)
                SendState(actor);
        }
        #endregion

        #region Network
        private static void SendState(int to, bool certain = true)
        {
            Match m = match;
            CarNet.Send(State, writer =>
            {
                CarNet.Write(writer, m.place);
                writer.Write(m.turn);
                writer.Write(m.size);
                writer.Write(m.ball);
                writer.Write(m.minutes);
                writer.Write(m.started);
                writer.Write((byte)m.phase);
                writer.Write(m.phaseAt);
                writer.Write(m.left);
                writer.Write(m.overtime);
                writer.Write(m.kickoff);
                writer.Write(m.ballAt);
                writer.Write(m.blue);
                writer.Write(m.orange);
                writer.Write(m.scorer);
                writer.Write((byte)m.players.Count);
                foreach (Player player in m.players)
                {
                    writer.Write(player.actor);
                    writer.Write((byte)(player.slot | (player.orange ? 128 : 0)));
                }
            }, certain, to);
        }

        private static Match ReadState(int sender, BinaryReader reader)
        {
            Match m = new Match { host = sender, place = CarNet.ReadPoint(reader), turn = reader.ReadSingle(), size = reader.ReadByte(), ball = reader.ReadByte(), minutes = reader.ReadByte(), started = reader.ReadInt32(), phase = (Phase)reader.ReadByte(), phaseAt = reader.ReadInt32(), left = reader.ReadInt32(), overtime = reader.ReadBoolean(), kickoff = reader.ReadUInt16(), ballAt = reader.ReadInt32(), blue = reader.ReadByte(), orange = reader.ReadByte(), scorer = reader.ReadInt32() };
            int count = reader.ReadByte(), now = CarNet.Now;
            if (!float.IsFinite(m.turn) || Mathf.Abs(m.turn) > 720f || m.size >= CarPitch.All.Length || m.ball >= balls.Length || m.phase > Phase.Over || m.left < 0 || m.left > 3600000 || count > PerTeam * 2 || m.ballAt - now > 8000 || Mathf.Abs(now - m.phaseAt) > 7200000)
                return null;
            for (int i = 0; i < count; i++)
            {
                int actor = reader.ReadInt32();
                byte flags = reader.ReadByte();
                if ((flags & 127) < PerTeam && !m.players.Exists(player => player.actor == actor || player.orange == flags > 127 && player.slot == (flags & 127)))
                    m.players.Add(new Player { actor = actor, orange = flags > 127, slot = (byte)(flags & 127) });
            }
            return m;
        }

        public static void Read(int sender, byte kind, BinaryReader reader)
        {
            switch (kind)
            {
                case State:
                {
                    Match heard = ReadState(sender, reader);
                    if (heard == null)
                        return;
                    if (match != null && match.host != sender)
                    {
                        // Two at the same moment: everybody keeps the one that was first
                        bool same = Mathf.Abs(heard.started - match.started) < 4000 && Mathf.Abs(CarNet.Now - match.started) < 8000, first = heard.started != match.started ? heard.started - match.started < 0 : sender < match.host;
                        bool takesOver = heard.started == match.started && !CarNet.Here(match.host) && sender == Successor();
                        if (!(same && first) && !takesOver)
                            return;
                        if (!takesOver)
                            Forget();
                    }
                    bool isNew = match == null;
                    if (!isNew && (heard.size != match.size || heard.ball != match.ball || heard.place != match.place || heard.turn != match.turn))
                    {
                        // The pitch itself never changes, so this is another one
                        Forget();
                        isNew = true;
                    }
                    match = heard;
                    if (isNew)
                        Say("green", $"{CarNet.NameOf(sender)} has a pitch for Car Soccer. Press <color=green>Join Car Soccer</color> to play.");
                    Applied(false);
                    return;
                }
                case Join:
                    int wish = reader.ReadByte();
                    if (!Host || wish > 2 || askedAt.TryGetValue(sender, out float asked) && Time.unscaledTime < asked + 0.5f)
                        return;
                    askedAt[sender] = Time.unscaledTime;
                    Add(sender, wish);
                    Applied();
                    return;
                case Quit:
                    if (Host && match.players.RemoveAll(player => player.actor == sender) > 0)
                        Applied();
                    return;
                case Closed:
                    if (match == null || match.host != sender)
                        return;
                    if (wantsIn)
                        Say("grey", $"{CarNet.NameOf(sender)} removed the pitch.");
                    Forget();
                    return;
                case Ball:
                    ReadBall(sender, reader);
                    return;
            }
        }

        private static void SendBall(bool certain)
        {
            CarBallState s = ball.state;
            CarNet.Send(Ball, writer =>
            {
                writer.Write(s.kickoff);
                writer.Write(s.touch);
                writer.Write(s.pushes);
                writer.Write(s.owner);
                writer.Write(s.claimed);
                writer.Write(s.time);
                CarNet.Small(writer, s.position, 64f);
                CarNet.Small(writer, s.velocity, 32f);
                CarNet.Small(writer, s.spin, 128f);
            }, certain);
        }

        private static void ReadBall(int sender, BinaryReader reader)
        {
            CarBallState s = new CarBallState { kickoff = reader.ReadUInt16(), touch = reader.ReadUInt16(), pushes = reader.ReadUInt16(), owner = reader.ReadInt32(), claimed = reader.ReadInt32(), time = reader.ReadInt32(), position = CarNet.ReadSmall(reader, 64f), velocity = CarNet.ReadSmall(reader, 32f), spin = CarNet.ReadSmall(reader, 128f) };
            int now = CarNet.Now;
            if (match == null || ball == null || s.kickoff != match.kickoff || !ball.Possible(s, now))
                return;
            bool player = s.owner == sender && Find(sender) >= 0, keeper = sender == match.host && (s.owner == 0 || Find(s.owner) < 0);
            if (!player && !keeper)
                return;
            // Nobody can hit a ball on the other side of the pitch
            FortCar car = player ? CarSeat.Of(sender) : null;
            if (car != null && Vector3.Distance(Local(car.transform.position), s.position) > 7f + 0.04f * Mathf.Abs(now - s.claimed))
                return;
            ball.Advance(now);
            int had = ball.state.owner;
            if (ball.Take(s, now) && (had != s.owner || now - s.claimed < 300))
                Bump(s.velocity.magnitude);
        }
        #endregion

        #region Each frame
        private static Vector3 Local(Vector3 world) => Quaternion.Inverse(match.Facing) * (world - match.place);
        private static Vector3 World(Vector3 local) => match.place + match.Facing * local;

        // Everything that follows from a new state, no matter who it is from
        private static void Applied(bool send = true)
        {
            if (send && Host)
            {
                stateAt = Time.unscaledTime + 2f;
                SendState(0);
            }
            hudAt = 0f;
            if (ball == null)
            {
                ball = new CarBall(CarPitch.All[match.size], balls[match.ball]);
                ball.Kickoff(match.kickoff, match.ballAt);
                view = new CarPitchView(CarPitch.All[match.size], balls[match.ball], match.place, match.Facing);
                seenKickoff = (ushort)(match.kickoff - 1);
                seenPhase = match.phase;
                seenBlue = match.blue;
                boost = 34f;
            }
            if (ball.state.kickoff != match.kickoff)
                ball.Kickoff(match.kickoff, match.ballAt);
            if (wantsIn && Find(CarNet.Me) < 0 && (Host || Time.unscaledTime > joinAt + 4f))
            {
                Say("red", "Both teams are full.");
                LeaveMatch();
            }

            if (seenPhase != match.phase)
            {
                seenPhase = match.phase;
                if (match.phase == Phase.Goal)
                    Celebration(match.blue > seenBlue);
                else if (match.phase == Phase.Over && wantsIn)
                    ToyWorld.Play("beep", ToyPlayer.Head, 0.8f, 0.5f, null);
            }
            seenBlue = match.blue;
        }

        private static void Celebration(bool byBlue)
        {
            Vector3 at = World(new Vector3(0f, 2f, (byBlue ? 1f : -1f) * (CarPitch.All[match.size].halfLength + 1f)));
            Color32 color = byBlue ? CarPitchView.Blue : CarPitchView.Orange;
            ToyWorld.Flames(at, 3.5f, false, null);
            ToyWorld.Sparks(at, Vector3.up, color, 40, 11f, 0.12f, 1.6f);
            ToyWorld.Light(at, Vector3.zero, color, 16f, 1.2f, true);
        }

        private static void Bump(float speed)
        {
            if (Time.time < touchedAt + 0.12f || speed < 1f)
                return;
            touchedAt = Time.time;
            ToyWorld.Play("bounce", World(ball.Shown), Mathf.Clamp(speed * 0.08f, 0.15f, 1f), 0.55f, null);
        }

        public static void Update()
        {
            CarNet.Update();
            if (match == null || !ToyPlayer.Ready || !ToyWorld.Exists)
                return;

            int now = CarNet.Now;
            ball.Advance(now);
            ball.Fade(Time.deltaTime);
            int mine = Find(CarNet.Me);
            if (mine >= 0 && wantsIn)
                Drive(match.players[mine], now);
            if (match == null)
                return;
            if (mine >= 0)
                Hits(now);
            if (Host)
            {
                Judge(now);
                if (Time.unscaledTime > stateAt)
                {
                    stateAt = Time.unscaledTime + 2f;
                    SendState(0, false);
                }
            }
            bool keeper = Host && (ball.state.owner == 0 || Find(ball.state.owner) < 0);
            if (ball.Due(ball.state.owner == CarNet.Me || keeper, now, out bool certain))
                SendBall(certain);

            view.Ball(ball.Shown, ball.state.spin, now >= ball.state.time ? Time.deltaTime : 0f);
            for (int i = 0; i < PerTeam * 2; i++)
            {
                FortCar car = i < match.players.Count ? CarSeat.Of(match.players[i].actor) : null;
                view.Marker(i, car == null ? null : car.transform, i < match.players.Count && match.players[i].orange, i == mine);
            }
            view.Score(match.blue, match.orange, Clock(now));
            Hud(now, mine);
        }

        private static void Spot(Player player, out Vector3 position, out Quaternion rotation)
        {
            CarPitch pitch = CarPitch.All[match.size];
            float side = player.orange ? 1f : -1f, across = new[] { 0f, -0.45f, 0.45f, 0f }[player.slot], back = new[] { 0.5f, 0.55f, 0.55f, 0.85f }[player.slot];
            Vector3 local = new Vector3(across * pitch.halfWidth * side, 0.15f, back * pitch.halfLength * side);
            position = World(local);
            rotation = match.Facing * Quaternion.LookRotation(new Vector3(-local.x, 0f, -local.z));
        }

        private static void Drive(Player me, int now)
        {
            bool kickoff = seenKickoff != match.kickoff && match.phase == Phase.Countdown;
            if (CarSeat.Car == null || kickoff && !CarSeat.Driving)
            {
                if (!Fort.Alive || Time.unscaledTime < rejoinAt)
                    return;
                rejoinAt = Time.unscaledTime + 1f;
                Spot(me, out Vector3 position, out Quaternion rotation);
                if (!CarSeat.Take(1, position, rotation, "Jump"))
                {
                    LeaveMatch();
                    ToyPlayer.Error("Could not get you a car.");
                    return;
                }
                kickoff = false;
                boost = 34f;
            }
            else if (kickoff)
            {
                Spot(me, out Vector3 position, out Quaternion rotation);
                CarSeat.Put(position, rotation);
                boost = 34f;
            }
            seenKickoff = match.kickoff;
            FortCar car = CarSeat.Car;
            car.Drive.fuel = 100f;
            if (!CarSeat.Driving)
                return;

            bool jump = CarSeat.Press();
            if (match.phase == Phase.Countdown && now < match.ballAt)
            {
                car.input = default;
                CarSeat.Stop();
                return;
            }
            Vector3 local = Local(car.transform.position);
            CarPitch pitch = CarPitch.All[match.size];
            if (local.y < -3f || local.y > 40f || Mathf.Abs(local.x) > pitch.halfWidth + 3f || Mathf.Abs(local.z) > pitch.halfLength + 8f)
            {
                Spot(me, out Vector3 position, out Quaternion rotation);
                CarSeat.Put(position, rotation);
                return;
            }

            boost = Mathf.Min(100f, boost + view.Pads(local));
            car.input.boost &= boost > 0f;
            if (car.input.boost)
            {
                boost = Mathf.Max(0f, boost - BoostUse * Time.deltaTime);
                if (car.Drive.grounded == 0)
                    car.Body.linearVelocity = Vector3.ClampMagnitude(car.Body.linearVelocity + car.transform.forward * (7f * Time.deltaTime), 12f);
            }
            if (car.Drive.grounded > 2 && Time.time > jumpedAt + 0.15f)
                jumps = 0;
            if (!jump || jumps > 1 || jumps == 1 && Time.time > jumpedAt + 1.5f)
                return;
            jumps = Mathf.Max(jumps + 1, car.Drive.grounded > 0 ? 1 : 2);
            jumpedAt = Time.time;
            Vector2 stick = ToyPlayer.Stick(true);
            Vector3 flat = Vector3.ProjectOnPlane(car.transform.forward * stick.y + car.transform.right * stick.x, Vector3.up);
            car.Body.linearVelocity += jumps == 2 && stick.sqrMagnitude > 0.2f ? flat.normalized * 5f + Vector3.up : (jumps == 1 ? car.transform.up : Vector3.up) * JumpSpeed;
            ToyWorld.Play("swing", car.transform.position, 0.6f, 0.6f, null);
        }

        private static void Hits(int now)
        {
            Quaternion back = Quaternion.Inverse(match.Facing);
            foreach (FortCar car in FortCars.All)
            {
                if (!car.Mine)
                    continue;
                FortCarKind kind = car.Drive.kind;
                Quaternion turn = back * car.Body.rotation;
                CarBox box = new CarBox
                {
                    center = Local(car.Body.position + car.Body.rotation * new Vector3(0f, 0.6f, 0f)), right = turn * Vector3.right, up = turn * Vector3.up, forward = turn * Vector3.forward,
                    half = new Vector3(kind.halfWidth, 0.38f, kind.halfLength), velocity = back * car.Body.linearVelocity, turning = back * car.Body.angularVelocity
                };
                Vector3 before = ball.state.velocity;
                if (!ball.Hit(box, CarNet.Me, now, out Vector3 stop))
                    continue;
                car.Body.linearVelocity += match.Facing * stop;
                float hard = (ball.state.velocity - before).magnitude;
                if (hard > 1.5f)
                {
                    Bump(hard);
                    if (CarSeat.Driving)
                        ToyPlayer.Vibrate(false, Mathf.Min(2f, hard * 0.15f), 0.1f);
                }
            }
        }

        private static string Clock(int now)
        {
            if (match.overtime)
                return "Overtime";
            if (match.phase == Phase.Warmup)
                return "Warm up";
            int left = match.Remaining(now);
            if (match.minutes == 0)
                return "No limit";
            left = (left + 999) / 1000;
            return $"{left / 60}:{left % 60:00}";
        }

        private static void Hud(int now, int mine)
        {
            if (mine < 0 || !wantsIn)
                return;
            if (Time.unscaledTime < hudAt && boostShown == (int)boost)
                return;
            hudAt = Time.unscaledTime + 0.1f;
            boostShown = (int)boost;
            string line = "";
            switch (match.phase)
            {
                case Phase.Warmup:
                    line = BothTeams ? "Starting soon" : "Waiting for the other team";
                    break;
                case Phase.Countdown:
                    line = $"<size=160%>{Mathf.Clamp((match.ballAt - now + 999) / 1000, 1, 3)}</size>";
                    break;
                case Phase.Goal:
                    line = $"<size=140%>Goal!</size>\n{(match.scorer == CarNet.Me ? "You scored" : match.scorer == 0 ? "" : $"{CarNet.NameOf(match.scorer)} scored")}";
                    break;
                case Phase.Over:
                    line = match.blue == match.orange ? "<size=140%>Draw</size>" : match.blue > match.orange ? "<size=140%><color=#4FA3FF>Blue wins</color></size>" : "<size=140%><color=#FF9A3C>Orange wins</color></size>";
                    break;
            }
            hud = $"<color=#4FA3FF>{match.blue}</color>   {Clock(now)}   <color=#FF9A3C>{match.orange}</color>\n<size=70%>Boost {boostShown}</size>\n{line}";
            CarHud.Show(hud);
        }
        #endregion
    }
}
