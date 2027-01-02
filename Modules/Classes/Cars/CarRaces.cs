/*
 * ii's Stupid Menu  Modules/Classes/Cars/CarRaces.cs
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
using iiMenu.Modules.Classes.Trials;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Controls;
using iiMenu.Libraries.Interface;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using static iiMenu.Frontend.Keyboard;
using static iiMenu.Frontend.Prompts;
using static iiMenu.Frontend.Settings;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes.Cars
{
    /// <summary>Drive a track once to record it, then race on it with laps, items and a minimap. Everyone drives their own car and says what gates they passed.</summary>
    public static class CarRaces
    {
        public const string Kind = "car";
        private const byte State = CarNet.Races, Track = CarNet.Races + 1, Join = CarNet.Races + 2, Quit = CarNet.Races + 3, Gate = CarNet.Races + 4, Done = CarNet.Races + 5, Took = CarNet.Races + 6, Used = CarNet.Races + 7, Struck = CarNet.Races + 8, Closed = CarNet.Races + 9, Want = CarNet.Races + 10;
        private const string Tag = "CAR RACE";
        private const int Most = 8, LobbyTime = 20000, AloneTime = 1000, Ready = 4000, LastOnes = 60000, Podium = 15000;

        private enum Phase : byte { Lobby, Countdown, Race, Over }
        public enum Item : byte { None, Boost, Shield, Oil, Rocket }

        private sealed class Racer
        {
            public int actor;
            public byte slot, lap, next;
            public int finished, best;
            public float shieldUntil, usedAt = -10f, progress;
            public int ranked;
        }

        private sealed class Race
        {
            public int host, started, phaseAt;
            public byte laps;
            public bool items;
            public Phase phase;
            public CarTrack track;
            public uint trackId;
            public readonly List<Racer> racers = new List<Racer>();
            public int GoAt => phaseAt + Ready;
        }

        private sealed class Thing
        {
            public int owner;
            public ushort id;
            public Item what;
            public float until, safeUntil;
            public CarRocket rocket;
            public Transform look;
        }

        public static int laps = 3, carKind = 1;
        public static bool items = true, minimap = true;

        private static bool on;
        private static Race race;
        private static CarTrack heardTrack;
        private static CarRaceView view;
        private static readonly List<CarTrack> tracks = new List<CarTrack>();
        private static readonly List<Thing> things = new List<Thing>();
        private static readonly Dictionary<int, float> askedAt = new Dictionary<int, float>();
        private static CarTrackRecorder recorder;
        private static CarTrack chosen;
        private static bool wantsIn, clicked;
        private static Phase seenPhase;
        private static Vector3 was;
        private static Item held;
        private static ushort lastId;
        private static float stateAt, joinAt, rejoinAt, tellAt, boostUntil, spinUntil, clickedAt, lowAt;
        private static int lapAt, lastBeep, passed;
        private static float[] boxes = new float[0];
        private static string results = "";

        #region On and off
        public static void Enable()
        {
            on = true;
            ToyWorld.Use("Car Races");
            CarNet.Set(CarGame.Races, true);
            TrialNet.Enable();
            LoadTracks();
        }

        public static void Disable()
        {
            on = false;
            CarNet.Set(CarGame.Races, false);
            TrialNet.Disable();
            Forget();
            EndRecording();
            ToyWorld.Drop("Car Races");
        }

        public static void NewRoom()
        {
            Forget();
            heardTrack = null;
        }

        private static void Forget()
        {
            bool driving = wantsIn;
            race = null;
            wantsIn = false;
            askedAt.Clear();
            foreach (Thing thing in things)
                CarRaceView.Hide(thing.look);
            things.Clear();
            view?.Remove();
            view = null;
            if (!driving)
                return;
            CarSeat.Leave(true);
            CarHud.Remove();
        }

        private static void EndRecording()
        {
            recorder = null;
            CarRaceView.RemoveRecording();
        }

        private static bool Host => race != null && race.host == CarNet.Me;
        private static Racer Find(int actor)
        {
            if (race != null)
                foreach (Racer racer in race.racers)
                    if (racer.actor == actor)
                        return racer;
            return null;
        }

        private static void Say(string color, string text) => Notifications.SendFormat(color, Tag, text);

        private static bool TurnedOn()
        {
            if (!on)
                ToyPlayer.Error("Turn on Car Races first.");
            return on && ToyPlayer.Ready && ToyWorld.Exists;
        }

        private static void LoadTracks()
        {
            tracks.Clear();
            foreach ((string _, Trial trial) in TrialStore.Own(new List<string>()))
                if (trial.kind == Kind)
                    tracks.Add(new CarTrack(trial));
            if (chosen != null && !tracks.Exists(track => track.id == chosen.id))
                chosen = null;
        }
        #endregion

        #region Recording
        public static void Record()
        {
            if (!TurnedOn())
                return;
            if (recorder != null)
            {
                FortCar car = FortCars.Riding;
                if (car == null)
                {
                    EndRecording();
                    Say("grey", "Stopped the recording, you were not in the car any more.");
                    return;
                }
                Beside(car, out float left, out float right);
                Recorded(recorder.Finish(car.transform.position, car.transform.eulerAngles.y, left, right));
                return;
            }
            if (race != null)
            {
                ToyPlayer.Error("Finish the race first.");
                return;
            }
            if (FortCars.Riding == null || FortCars.Seat != 0)
            {
                ToyPlayer.Error("Get in a car first. Turn on Cars and press Spawn Car.");
                return;
            }
            recorder = new CarTrackRecorder();
            Say("green", "Recording. Drive the whole track and come back to the start, or press Record Car Track again at the finish.");
        }

        private static void Beside(FortCar car, out float left, out float right)
        {
            Vector3 from = car.transform.position + Vector3.up * 0.6f, side = Vector3.ProjectOnPlane(car.transform.right, Vector3.up).normalized;
            left = Physics.Raycast(from, -side, out RaycastHit wall, 5f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) ? wall.distance : 5f;
            right = Physics.Raycast(from, side, out wall, 5f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) ? wall.distance : 5f;
        }

        private static void Recorded(bool enough)
        {
            if (!enough)
            {
                EndRecording();
                Say("red", "That is too short for a track.");
                return;
            }
            Trial trial = new Trial { name = "Car Track", kind = Kind, points = recorder.points, map = Trials.Trials.MapName(), customMap = Trials.Trials.CustomMapName(), author = Trial.Clean(iiMenu.Core.Networking.LocalPlayer?.NickName, 32) };
            EndRecording();
            bool round = new CarTrack(trial).loop;
            Say("green", round ? $"That is a lap of {trial.Length():0} m." : $"That is a track of {trial.Length():0} m from start to finish.");
            Prompt("What should the track be called?", true, ("Done", () =>
            {
                string name = Trial.Clean(keyboardInput, 28);
                Save(trial, name.Length == 0 ? "Car Track" : name);
            }), ("Throw Away", null));
        }

        private static void Save(Trial trial, string name)
        {
            trial.name = name;
            for (int i = 2; File.Exists(TrialStore.PathOf(trial.name)); i++)
                trial.name = $"{name} {i}";
            string problem = Trial.Check(trial);
            if (problem != null || !TrialStore.Save(trial))
            {
                Say("red", $"Could not save the track{(problem == null ? "" : $": {problem}")}.");
                return;
            }
            LoadTracks();
            chosen = tracks.Find(track => track.trial.name == trial.name);
            RefreshPage();
            Say("green", $"Saved {trial.name}. Press Start Car Race to race on it.");
        }
        #endregion

        #region Buttons
        public static void Start()
        {
            if (!TurnedOn())
                return;
            if (race != null)
            {
                if (Host && (race.phase == Phase.Lobby || race.phase == Phase.Over))
                {
                    if (race.phase == Phase.Over)
                        Again();
                    To(Phase.Countdown);
                }
                else
                    ToyPlayer.Error(Host ? "The race is on already." : $"{CarNet.NameOf(race.host)} already has a race. Press Join Car Race.");
                return;
            }
            if (chosen == null || !Loaded(chosen))
                chosen = tracks.Where(Ours).OrderBy(track => (track.points[0] - ToyPlayer.Head).sqrMagnitude).FirstOrDefault();
            if (chosen == null)
            {
                ToyPlayer.Error("There is no track for this map yet. Get in a car and press Record Car Track.");
                return;
            }
            if (!There(chosen))
                return;
            int now = CarNet.Now;
            race = new Race { host = CarNet.Me, started = now, phaseAt = now, laps = (byte)(chosen.loop ? laps : 1), items = items, track = chosen, trackId = chosen.id };
            wantsIn = true;
            Add(CarNet.Me);
            CarNet.Send(Track, writer => CarTrack.Write(writer, race.track.trial), true);
            Applied();
            Say("green", $"Race on {chosen.trial.name}. Press Start Car Race again to begin right away.");
        }

        private static bool Ours(CarTrack track) => (track.trial.customMap ?? "") == Trials.Trials.CustomMapName();

        // The ground is only loaded while you are close to the map
        private static bool Loaded(CarTrack track) => Ours(track) && Physics.Raycast(track.points[0], Vector3.down, 5f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore);

        private static bool There(CarTrack track)
        {
            if (Loaded(track))
                return true;
            ToyPlayer.Error($"Go to {(string.IsNullOrEmpty(track.trial.map) ? "the map of this track" : track.trial.map)} first.");
            return false;
        }

        public static void JoinRace()
        {
            if (!TurnedOn())
                return;
            if (race == null)
            {
                ToyPlayer.Error("There is no race yet. Press Start Car Race.");
                return;
            }
            if (Find(CarNet.Me) != null)
            {
                LeaveRace();
                return;
            }
            if (race.track == null || !There(race.track))
                return;
            wantsIn = true;
            joinAt = Time.unscaledTime;
            if (Host)
            {
                Add(CarNet.Me);
                Applied();
            }
            else
                CarNet.Send(Join, writer => { }, true, race.host);
            if (race.phase == Phase.Race)
                Say("green", "You are in the next race.");
        }

        public static void LeaveRace()
        {
            if (race == null || !wantsIn)
                return;
            wantsIn = false;
            CarSeat.Leave(true);
            CarHud.Remove();
            if (Host)
            {
                race.racers.RemoveAll(racer => racer.actor == CarNet.Me);
                Applied();
            }
            else
                CarNet.Send(Quit, writer => { }, true, race.host);
        }

        public static void Stop()
        {
            if (race == null)
                return;
            if (!Host)
            {
                ToyPlayer.Error("Only the one who started it can stop the race.");
                return;
            }
            CarNet.Send(Closed, writer => { }, true);
            Forget();
        }

        /// <summary>Back to the last gate you passed.</summary>
        public static void Reset()
        {
            Racer me = Find(CarNet.Me);
            if (me == null || CarSeat.Car == null || race.phase != Phase.Race)
                return;
            Vector3 place = race.track.points[passed], way;
            if (passed == race.track.Last && !race.track.loop)
                way = place - race.track.points[passed - 1];
            else
                way = race.track.points[passed == race.track.Last ? 1 : passed + 1] - place;
            CarSeat.Put(Floor(place), Facing(way));
            was = CarSeat.Car.transform.position;
            spinUntil = boostUntil = 0f;
        }
        #endregion

        #region The host
        private static void Add(int actor)
        {
            if (Find(actor) != null || race.racers.Count >= Most)
                return;
            byte slot = 0;
            while (race.racers.Exists(racer => racer.slot == slot))
                slot++;
            // Who comes in the middle of a race waits for the next one
            race.racers.Add(new Racer { actor = actor, slot = slot, finished = race.phase == Phase.Race ? -1 : 0 });
        }

        private static void Again()
        {
            byte slot = 0;
            foreach (Racer racer in race.racers.OrderBy(racer => racer.finished > 0 ? racer.finished : int.MaxValue))
            {
                racer.slot = slot++;
                racer.finished = racer.best = 0;
                racer.lap = racer.next = 0;
            }
        }

        private static void To(Phase phase)
        {
            race.phase = phase;
            race.phaseAt = CarNet.Now;
            Applied();
        }

        private static void Judge(int now)
        {
            int since = now - race.phaseAt;
            switch (race.phase)
            {
                case Phase.Lobby:
                    bool alone = race.racers.Count == 1 && !CarNet.Any(CarGame.Races);
                    if (race.racers.Count > 0 && since > (alone ? AloneTime : LobbyTime))
                        To(Phase.Countdown);
                    return;
                case Phase.Countdown:
                    if (since >= Ready)
                    {
                        // The clock of the race goes on from here, so the phase starts at the green light and not when this runs
                        race.phase = Phase.Race;
                        race.phaseAt += Ready;
                        Applied();
                    }
                    return;
                case Phase.Race:
                    int first = int.MaxValue;
                    bool all = true;
                    foreach (Racer racer in race.racers)
                        if (racer.finished > 0)
                            first = Mathf.Min(first, racer.finished);
                        else if (racer.finished == 0)
                            all = false;
                    if (all || first != int.MaxValue && since > first + LastOnes || since > 1800000)
                        To(Phase.Over);
                    return;
                case Phase.Over:
                    if (since < Podium)
                        return;
                    Again();
                    To(Phase.Lobby);
                    return;
            }
        }

        private static int Successor()
        {
            int next = int.MaxValue;
            foreach (Racer racer in race.racers)
                if (CarNet.Has(racer.actor, CarGame.Races) && CarNet.Here(racer.actor))
                    next = Mathf.Min(next, racer.actor);
            return next;
        }

        public static void Left(int actor)
        {
            askedAt.Remove(actor);
            if (race == null)
                return;
            bool was = race.racers.RemoveAll(racer => racer.actor == actor) > 0;
            if (race.host == actor)
            {
                int next = race.track == null ? int.MaxValue : Successor();
                if (next == int.MaxValue)
                {
                    Forget();
                    return;
                }
                race.host = next;
                was = true;
            }
            if (was && Host)
                Applied();
        }

        public static void Met(int actor)
        {
            if (!Host)
                return;
            CarNet.Send(Track, writer => CarTrack.Write(writer, race.track.trial), true, actor);
            SendState(actor);
        }
        #endregion

        #region Network
        private static void SendState(int to, bool certain = true)
        {
            Race r = race;
            CarNet.Send(State, writer =>
            {
                writer.Write(r.trackId);
                writer.Write(r.started);
                writer.Write((byte)r.phase);
                writer.Write(r.phaseAt);
                writer.Write(r.laps);
                writer.Write(r.items);
                writer.Write((byte)r.racers.Count);
                foreach (Racer racer in r.racers)
                {
                    writer.Write(racer.actor);
                    writer.Write(racer.slot);
                    writer.Write(racer.finished);
                    writer.Write(racer.best);
                }
            }, certain, to);
        }

        private static void ReadState(int sender, BinaryReader reader)
        {
            Race heard = new Race { host = sender, trackId = reader.ReadUInt32(), started = reader.ReadInt32(), phase = (Phase)reader.ReadByte(), phaseAt = reader.ReadInt32(), laps = reader.ReadByte(), items = reader.ReadBoolean() };
            int count = reader.ReadByte(), now = CarNet.Now;
            if (heard.phase > Phase.Over || count > Most || heard.laps < 1 || heard.laps > 20 || heard.phaseAt - now > 5000 || now - heard.phaseAt > 7200000)
                return;
            for (int i = 0; i < count; i++)
            {
                Racer racer = new Racer { actor = reader.ReadInt32(), slot = reader.ReadByte(), finished = reader.ReadInt32(), best = reader.ReadInt32() };
                if (racer.slot >= Most || racer.finished < -1 || racer.best < 0 || heard.racers.Exists(other => other.actor == racer.actor || other.slot == racer.slot))
                    return;
                heard.racers.Add(racer);
            }

            if (race != null && race.host != sender)
            {
                // Two at the same moment: everybody keeps the one that was first
                bool same = Mathf.Abs(heard.started - race.started) < 4000 && Mathf.Abs(now - race.started) < 8000, first = heard.started != race.started ? heard.started - race.started < 0 : sender < race.host;
                bool takesOver = heard.started == race.started && !CarNet.Here(race.host) && sender == Successor();
                if (!(same && first) && !takesOver)
                    return;
                if (!takesOver)
                    Forget();
            }
            if (race != null && race.trackId != heard.trackId)
                Forget();
            bool isNew = race == null;
            heard.track = isNew ? tracks.Find(track => track.id == heard.trackId) ?? (heardTrack?.id == heard.trackId ? heardTrack : null) : race.track;
            if (heard.track == null)
            {
                CarNet.Send(Want, writer => { }, true, sender);
                return;
            }
            if (!isNew)
                foreach (Racer racer in heard.racers)
                    if (Find(racer.actor) is Racer known)
                    {
                        // What they said themselves is newer
                        racer.lap = known.lap;
                        racer.next = known.next;
                        racer.shieldUntil = known.shieldUntil;
                        racer.usedAt = known.usedAt;
                        if (heard.phase == race.phase && racer.finished == 0)
                        {
                            racer.finished = known.finished;
                            racer.best = known.best;
                        }
                    }
            race = heard;
            if (isNew)
                Say("green", $"{CarNet.NameOf(sender)} has a race on {race.track.trial.name}. Press <color=green>Join Car Race</color> to drive along.");
            Applied(false);
        }

        private static bool Asks(int sender, float every)
        {
            if (askedAt.TryGetValue(sender, out float asked) && Time.unscaledTime < asked + every)
                return false;
            askedAt[sender] = Time.unscaledTime;
            return true;
        }

        public static void Read(int sender, byte kind, BinaryReader reader)
        {
            if (kind == State)
            {
                ReadState(sender, reader);
                return;
            }
            if (kind == Track)
            {
                // Nobody can change the track under you while their race is on
                if (race != null && race.host == sender || !Asks(sender, 1f) || !(CarTrack.Read(reader) is Trial trial))
                    return;
                heardTrack = new CarTrack(trial);
                return;
            }
            if (race == null)
                return;
            Racer racer = Find(sender);
            switch (kind)
            {
                case Want:
                    if (Asks(sender, 1f))
                        Met(sender);
                    return;
                case Join:
                    if (!Host || !Asks(sender, 0.5f))
                        return;
                    Add(sender);
                    Applied();
                    return;
                case Quit:
                    if (Host && race.racers.RemoveAll(other => other.actor == sender) > 0)
                        Applied();
                    return;
                case Closed:
                    if (race.host != sender)
                        return;
                    if (wantsIn)
                        Say("grey", $"{CarNet.NameOf(sender)} stopped the race.");
                    Forget();
                    return;
            }
            if (racer == null || race.phase != Phase.Race)
                return;
            switch (kind)
            {
                case Gate:
                    byte lap = reader.ReadByte(), next = reader.ReadByte();
                    if (lap <= race.laps && next <= race.track.Last)
                    {
                        racer.lap = lap;
                        racer.next = next;
                    }
                    return;
                case Done:
                    int time = reader.ReadInt32(), best = reader.ReadInt32();
                    // Nobody drives that fast, and nobody finishes later than now
                    if (racer.finished != 0 || best < 0 || time < race.track.Length * race.laps / 25f * 1000f || time > CarNet.Now - race.phaseAt + 2000)
                        return;
                    racer.finished = time;
                    racer.best = best;
                    Finished(racer);
                    if (Host)
                        Applied();
                    return;
                case Took:
                    int box = reader.ReadUInt16();
                    if (box < boxes.Length)
                        boxes[box] = Time.time + 5f;
                    return;
                case Used:
                    Item what = (Item)reader.ReadByte();
                    ushort id = reader.ReadUInt16();
                    Vector3 position = CarNet.ReadPoint(reader);
                    if (!race.items || Time.time < racer.usedAt + 0.6f)
                        return;
                    FortCar car = CarSeat.Of(sender);
                    if (car == null || (car.transform.position - position).sqrMagnitude > 400f)
                        return;
                    racer.usedAt = Time.time;
                    Use(racer, what, id, position, car.transform.forward);
                    return;
                case Struck:
                    int owner = reader.ReadInt32();
                    ushort which = reader.ReadUInt16();
                    Thing thing = things.Find(one => one.owner == owner && one.id == which);
                    if (thing != null)
                        Burst(thing);
                    return;
            }
        }
        #endregion

        #region Each frame
        private static Vector3 Floor(Vector3 place) =>
            Physics.Raycast(place + Vector3.up * 0.3f, Vector3.down, out RaycastHit floor, 6f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) ? floor.point + Vector3.up * 0.15f : place + Vector3.down * 1.2f;

        private static Quaternion Facing(Vector3 way)
        {
            way.y = 0f;
            return way.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(way) : Quaternion.identity;
        }

        private static void Applied(bool send = true)
        {
            if (send && Host)
            {
                stateAt = Time.unscaledTime + 2f;
                SendState(0);
            }
            if (view == null)
            {
                view = new CarRaceView(race.track, race.items);
                boxes = new float[view.BoxCount];
                seenPhase = Phase.Lobby;
                if (race.phase == Phase.Lobby || race.phase == Phase.Countdown)
                    Line();
            }
            if (wantsIn && Find(CarNet.Me) == null && Time.unscaledTime > joinAt + 4f && !Host)
            {
                Say("red", "The race is full.");
                LeaveRace();
                return;
            }
            if (seenPhase == race.phase)
                return;
            Phase before = seenPhase;
            seenPhase = race.phase;
            if (race.phase == Phase.Over)
                results = Results();
            else if (race.phase == Phase.Countdown || race.phase == Phase.Lobby && before == Phase.Over)
                Line();
        }

        // Everything back to the start
        private static void Line()
        {
            held = Item.None;
            boostUntil = spinUntil = 0f;
            lastBeep = 0;
            Array.Clear(boxes, 0, boxes.Length);
            foreach (Thing thing in things)
                CarRaceView.Hide(thing.look);
            things.Clear();
            foreach (Racer racer in race.racers)
            {
                racer.shieldUntil = 0f;
                race.track.Slot(racer.slot, out _, out _, out int first);
                racer.next = (byte)first;
                racer.lap = (byte)(race.track.loop ? 0 : 1);
            }
            if (wantsIn && CarSeat.Car != null && Find(CarNet.Me) is Racer me)
                PutAtStart(me);
        }

        private static void PutAtStart(Racer me)
        {
            StartPlace(me, out Vector3 position, out Quaternion rotation);
            CarSeat.Put(position, rotation);
            was = position;
        }

        private static void StartPlace(Racer me, out Vector3 position, out Quaternion rotation)
        {
            race.track.Slot(me.slot, out position, out Vector3 way, out int first);
            position = Floor(position);
            rotation = Facing(way);
            me.next = (byte)first;
            me.lap = (byte)(race.track.loop ? 0 : 1);
            passed = Mathf.Max(0, first - 1);
        }

        public static void Update()
        {
            CarNet.Update();
            TrialNet.Update();
            if (!ToyPlayer.Ready || !ToyWorld.Exists)
                return;
            if (recorder != null)
                Recording();
            if (race == null)
                return;

            int now = CarNet.Now;
            Racer me = Find(CarNet.Me);
            if (me != null && wantsIn)
                Drive(me, now);
            if (race == null)
                return;
            if (Host)
            {
                Judge(now);
                if (Time.unscaledTime > stateAt)
                {
                    stateAt = Time.unscaledTime + 2f;
                    SendState(0, false);
                }
            }
            foreach (Racer racer in race.racers)
            {
                FortCar car = CarSeat.Of(racer.actor);
                if (car != null)
                    racer.progress = racer.finished > 0 ? 1e9f - racer.finished : race.track.Progress(racer.lap, racer.next, car.transform.position);
                view.Racer(racer.slot, car, racer == me, Time.time < racer.shieldUntil, minimap && wantsIn);
            }
            view.Unused(race.racers.Count, slot => race.racers.Exists(racer => racer.slot == slot));
            Things();
            view.Show(me != null && wantsIn ? me.next : 0, boxes, minimap && wantsIn);
            if (me != null && wantsIn)
                CarHud.Show(Hud(me, now));
        }

        private static void Recording()
        {
            FortCar car = FortCars.Riding;
            if (car == null || FortCars.Seat != 0)
            {
                Record();
                return;
            }
            if (car.Mine && car.Drive.grounded < 2)
                return;
            Beside(car, out float left, out float right);
            bool closed = recorder.Add(car.transform.position, car.transform.eulerAngles.y, left, right);
            CarRaceView.Recording(recorder.points);
            if (closed)
                Recorded(true);
        }

        private static void Drive(Racer me, int now)
        {
            if (CarSeat.Car == null || race.phase == Phase.Countdown && !CarSeat.Driving)
            {
                if (!Fort.Alive || Time.unscaledTime < rejoinAt)
                    return;
                rejoinAt = Time.unscaledTime + 1f;
                bool middle = CarSeat.Car == null && race.phase == Phase.Race && me.lap > 0;
                int lap = me.lap, next = me.next, last = passed;
                StartPlace(me, out Vector3 position, out Quaternion rotation);
                if (!CarSeat.Take(carKind, position, rotation, "Use Item"))
                {
                    LeaveRace();
                    ToyPlayer.Error("Could not get you a car.");
                    return;
                }
                was = position;
                if (middle)
                {
                    me.lap = (byte)lap;
                    me.next = (byte)next;
                    passed = last;
                    Reset();
                }
            }
            FortCar car = CarSeat.Car;
            car.Drive.fuel = 100f;
            if (!CarSeat.Driving)
                return;

            bool use = CarSeat.Press();
            if (race.phase == Phase.Lobby || race.phase == Phase.Countdown && now < race.GoAt)
            {
                car.input = default;
                CarSeat.Stop();
                int count = race.phase == Phase.Countdown ? Mathf.Clamp((race.GoAt - now + 999) / 1000, 1, 4) : 0;
                if (count != lastBeep)
                {
                    lastBeep = count;
                    if (count > 0 && count < 4)
                        ToyWorld.Play("beep", car.transform.position, 0.7f, 0.8f, null);
                }
                was = car.transform.position;
                return;
            }
            if (lastBeep > 0)
            {
                lastBeep = 0;
                lapAt = race.phase == Phase.Race ? race.phaseAt : race.GoAt;
                ToyWorld.Play("beep", car.transform.position, 0.9f, 1.6f, null);
            }

            if (Time.time < spinUntil)
            {
                car.input = default;
                car.Body.angularVelocity = new Vector3(0f, 9f, 0f);
            }
            else if (Time.time < boostUntil && car.Drive.grounded > 1)
                car.Body.linearVelocity = Vector3.ClampMagnitude(car.Body.linearVelocity + car.transform.forward * (16f * Time.deltaTime), Mathf.Max(14f, car.Body.linearVelocity.magnitude));

            Vector3 here = car.transform.position;
            if (me.finished == 0)
            {
                // A car that was put somewhere else did not drive through what is in between
                if ((here - was).sqrMagnitude < 25f)
                    Gates(me, was, here, now);
                Boxes(here);
                if (use && race.phase != Phase.Over && held != Item.None)
                    UseMine(me, car);
                Stuck(here);
            }
            was = here;
        }

        private static void Stuck(Vector3 here)
        {
            bool click = Controllers.rightJoystickClick;
            if (!click)
                clicked = false;
            else if (!clicked)
            {
                clicked = true;
                clickedAt = Time.time;
            }
            bool low = here.y < race.track.points[passed].y - 12f && here.y < race.track.points[Mathf.Min(race.track.Last, passed + 1)].y - 12f;
            lowAt = low ? lowAt + Time.deltaTime : 0f;
            if (lowAt < 0.5f && !(clicked && Time.time > clickedAt + 0.6f))
                return;
            lowAt = 0f;
            clickedAt = float.MaxValue;
            Reset();
        }

        private static void Gates(Racer me, Vector3 from, Vector3 to, int now)
        {
            bool happened = false;
            while (me.finished == 0 && race.track.Crossed(me.next, from, to))
            {
                happened = true;
                passed = me.next;
                if (me.next < race.track.Last)
                {
                    if (me.next == 0)
                    {
                        me.lap = 1;
                        lapAt = now;
                    }
                    me.next++;
                    continue;
                }
                int lap = now - lapAt;
                lapAt = now;
                if (me.best == 0 || lap < me.best)
                    me.best = lap;
                // On a way from A to B only the one at the very front drove all of it
                if (race.track.loop || me.slot == 0)
                    Keep(lap);
                if (me.lap >= race.laps)
                {
                    me.finished = Mathf.Max(1, now - race.phaseAt);
                    int time = me.finished, best = me.best;
                    CarNet.Send(Done, writer =>
                    {
                        writer.Write(time);
                        writer.Write(best);
                    }, true);
                    Finished(me);
                    if (Host)
                        Applied();
                    return;
                }
                me.lap++;
                me.next = 1;
                passed = 0;
            }
            if (happened)
                ToyWorld.Play("click", to, 0.8f, 1.5f, null);
            if (!happened && Time.unscaledTime < tellAt)
                return;
            tellAt = Time.unscaledTime + 1f;
            byte round = me.lap, next = me.next;
            CarNet.Send(Gate, writer =>
            {
                writer.Write(round);
                writer.Write(next);
            }, happened);
        }

        private static void Keep(int milliseconds)
        {
            Trial trial = race.track.trial;
            if (milliseconds < race.track.Length / 25f * 1000f)
                return;
            bool first = TrialStore.Record(race.track.id)?.Best(false) is TrialTime old ? milliseconds < old.milliseconds : true;
            TrialStore.Add(trial, race.track.id, milliseconds, new int[0], false);
            if (!first)
                return;
            TrialNet.SendTime(race.track.id, milliseconds, false);
            Say("green", $"Your best lap here: {Trials.Trials.Clock(milliseconds)}");
        }

        private static void Finished(Racer racer)
        {
            if (!wantsIn)
                return;
            int place = race.racers.Count(other => other.finished > 0 && other.finished <= racer.finished);
            ToyWorld.Play("beep", ToyPlayer.Head, 0.7f, racer.actor == CarNet.Me ? 1.2f : 0.9f, null);
            Say("green", $"{(racer.actor == CarNet.Me ? "You" : CarNet.NameOf(racer.actor))} finished at place {place}, {Trials.Trials.Clock(racer.finished)}");
        }

        private static IEnumerable<Racer> Order()
        {
            foreach (Racer racer in race.racers)
                racer.ranked = 1 + race.racers.Count(other => other.progress > racer.progress);
            return race.racers.OrderBy(racer => racer.ranked);
        }

        private static string Results()
        {
            string text = "<size=130%>Results</size>";
            foreach (Racer racer in race.racers.Where(racer => racer.finished >= 0).OrderBy(racer => racer.finished > 0 ? racer.finished : int.MaxValue))
                text += $"\n<size=80%>{(racer.actor == CarNet.Me ? "<color=green>You</color>" : CarNet.NameOf(racer.actor))}  {(racer.finished > 0 ? Trials.Trials.Clock(racer.finished) : "Did not finish")}{(racer.best > 0 ? $"  <color=grey>lap {Trials.Trials.Clock(racer.best)}</color>" : "")}</size>";
            return text;
        }

        private static float hudAt;
        private static string hud = "";

        private static string Hud(Racer me, int now)
        {
            if (Time.unscaledTime < hudAt)
                return hud;
            hudAt = Time.unscaledTime + 0.1f;
            if (race.phase == Phase.Over)
                return hud = results;
            if (race.phase == Phase.Lobby)
                return hud = $"{race.track.trial.name}\n<size=70%>{race.racers.Count} in the race, starts in {Mathf.Max(0, (LobbyTime - now + race.phaseAt) / 1000)}</size>";
            if (race.phase == Phase.Countdown && now < race.GoAt)
            {
                int count = Mathf.Clamp((race.GoAt - now + 999) / 1000, 1, 4);
                return hud = count > 3 ? "Get ready" : $"<size=170%>{count}</size>";
            }
            if (me.finished < 0)
                return hud = "You are in the next race";
            foreach (Racer racer in Order())
                if (racer == me)
                    break;
            int gone = now - (race.phase == Phase.Race ? race.phaseAt : race.GoAt);
            return hud = $"<size=130%>{me.ranked}/{race.racers.Count(racer => racer.finished >= 0)}</size>   Lap {Mathf.Max(1, me.lap)}/{race.laps}\n<size=70%>{Trials.Trials.Clock(me.finished > 0 ? me.finished : gone)}{(held == Item.None ? "" : $"   <color=#FFD24A>{Names[(int)held]}</color>")}</size>{(gone < 1000 ? "\n<size=170%>Go!</size>" : "")}";
        }

        private static readonly string[] Names = { "", "Boost", "Shield", "Oil", "Rocket" };
        #endregion

        #region Items
        private static void Boxes(Vector3 here)
        {
            if (!race.items || held != Item.None || race.phase != Phase.Race)
                return;
            int box = view.BoxAt(here + Vector3.up * 0.6f, 1.5f);
            if (box < 0 || Time.time < boxes[box])
                return;
            boxes[box] = Time.time + 5f;
            CarNet.Send(Took, writer => writer.Write((ushort)box), true);
            // The ones behind get what helps to catch up
            Racer me = Order().First(racer => racer.actor == CarNet.Me);
            bool ahead = me.ranked == 1 && race.racers.Count > 1, last = me.ranked == race.racers.Count && race.racers.Count > 1;
            int roll = Random.Range(0, 100);
            held = race.racers.Count == 1 ? roll < 70 ? Item.Boost : Item.Oil
                : ahead ? roll < 45 ? Item.Oil : roll < 80 ? Item.Shield : Item.Boost
                : last ? roll < 45 ? Item.Rocket : roll < 90 ? Item.Boost : Item.Shield
                : roll < 30 ? Item.Rocket : roll < 60 ? Item.Boost : roll < 80 ? Item.Oil : Item.Shield;
            ToyWorld.Play("charge", here, 0.6f, 1.4f, null);
        }

        private static void UseMine(Racer me, FortCar car)
        {
            Item what = held;
            held = Item.None;
            Transform at = car.transform;
            float half = car.Drive.kind.halfLength;
            Vector3 place = what == Item.Oil ? at.position - at.forward * (half + 1.2f) : what == Item.Rocket ? at.position + at.forward * (half + 0.6f) + Vector3.up * 0.6f : at.position;
            ushort id = ++lastId;
            CarNet.Send(Used, writer =>
            {
                writer.Write((byte)what);
                writer.Write(id);
                CarNet.Write(writer, place);
            }, true);
            Use(me, what, id, place, at.forward);
        }

        private static void Use(Racer racer, Item what, ushort id, Vector3 place, Vector3 forward)
        {
            bool mine = racer.actor == CarNet.Me;
            switch (what)
            {
                case Item.Boost:
                    if (mine)
                        boostUntil = Time.time + 1.6f;
                    ToyWorld.Play("blast", place, 0.5f, 1.5f, null);
                    return;
                case Item.Shield:
                    racer.shieldUntil = Time.time + 7f;
                    ToyWorld.Play("hum", place, 0.6f, 1.4f, null);
                    return;
                case Item.Oil:
                case Item.Rocket:
                    Thing oldest = things.Find(thing => thing.owner == racer.actor);
                    if (oldest != null && things.Count(thing => thing.owner == racer.actor) > 3)
                        Drop(oldest);
                    Thing made = new Thing { owner = racer.actor, id = id, what = what, until = Time.time + (what == Item.Oil ? 40f : CarRocket.Life), safeUntil = mine ? Time.time + 1.5f : 0f };
                    if (what == Item.Oil)
                        place = Floor(place + Vector3.up) + Vector3.down * 0.11f;
                    else
                    {
                        int next = racer.next;
                        if (next > 0 && Vector3.Dot(race.track.points[next] - place, forward) < 0f)
                            next = next < race.track.Last ? next + 1 : race.track.loop ? 1 : next;
                        made.rocket = new CarRocket { position = place, way = forward, next = next };
                        ToyWorld.Play("launcher", place, 0.8f, 1.1f, null);
                    }
                    made.look = view.Spawn(what, place, forward);
                    things.Add(made);
                    return;
            }
        }

        private static void Things()
        {
            FortCar car = wantsIn && CarSeat.Driving ? CarSeat.Car : null;
            for (int i = things.Count - 1; i >= 0; i--)
            {
                if (i >= things.Count)
                    continue;
                Thing thing = things[i];
                if (Time.time > thing.until)
                {
                    if (thing.what == Item.Rocket)
                        Burst(thing);
                    else
                        Drop(thing);
                    continue;
                }
                if (thing.what == Item.Rocket)
                {
                    thing.rocket.Move(race.track, Prey(thing), Time.deltaTime);
                    thing.look.SetPositionAndRotation(thing.rocket.position, Quaternion.LookRotation(thing.rocket.way));
                    if (Time.frameCount % 3 == 0)
                        ToyWorld.Puff(thing.rocket.position - thing.rocket.way * 0.4f, Vector3.zero, new Color(1f, 0.7f, 0.3f, 0.8f), 0.3f, 0.35f);
                }
                if (car == null || Time.time < thing.safeUntil)
                    continue;
                // Everyone looks only after their own car, so nobody is hit by something they already got past
                Vector3 local = car.transform.InverseTransformPoint(thing.look.position);
                float extra = thing.what == Item.Oil ? 0.5f : 0.35f;
                if (Mathf.Abs(local.x) > car.Drive.kind.halfWidth + extra || Mathf.Abs(local.z) > car.Drive.kind.halfLength + extra || local.y < -0.8f || local.y > 1.6f)
                    continue;
                int owner = thing.owner;
                ushort id = thing.id;
                CarNet.Send(Struck, writer =>
                {
                    writer.Write(owner);
                    writer.Write(id);
                }, true);
                Burst(thing);
                Racer me = Find(CarNet.Me);
                if (me == null || Time.time < me.shieldUntil || me.finished != 0)
                    continue;
                spinUntil = Time.time + 1.1f;
                boostUntil = 0f;
                car.Body.linearVelocity *= 0.3f;
                ToyPlayer.Vibrate(true, 2f, 0.3f);
                ToyPlayer.Vibrate(false, 2f, 0.3f);
            }
        }

        private static Vector3? Prey(Thing thing)
        {
            Vector3? closest = null;
            float far = 100f;
            foreach (Racer racer in race.racers)
            {
                if (racer.actor == thing.owner || racer.finished != 0)
                    continue;
                FortCar car = CarSeat.Of(racer.actor);
                if (car == null)
                    continue;
                Vector3 to = car.Center - thing.rocket.position;
                if (to.sqrMagnitude < far && Vector3.Dot(to, thing.rocket.way) > 0f)
                {
                    far = to.sqrMagnitude;
                    closest = car.Center;
                }
            }
            return closest;
        }

        private static void Burst(Thing thing)
        {
            Vector3 at = thing.look.position;
            if (thing.what == Item.Rocket)
                ToyWorld.Flames(at, 1.4f, false, null);
            else
                ToyWorld.Play("water", at, 0.9f, 0.7f, null);
            Drop(thing);
        }

        private static void Drop(Thing thing)
        {
            CarRaceView.Hide(thing.look);
            things.Remove(thing);
        }
        #endregion

        #region Menu page
        private const string Page = "Car Track Category", TrackPage = "Car Track Page";
        private static Module[] controls;

        public static void OpenPage()
        {
            LoadTracks();
            FillPage();
            Manager.CurrentCategoryName = Page;
        }

        private static void RefreshPage()
        {
            if (controls == null)
                return;
            FillPage();
            if (menu != null && Manager.CurrentCategoryName == Page)
                Frontend.Core.ReloadMenu();
        }

        private static void FillPage()
        {
            controls ??= Manager.modules[Page];
            Vector3 here = ToyPlayer.Ready ? ToyPlayer.Head : Vector3.zero;
            Manager.modules[Page] = controls.Concat(tracks.OrderBy(track => (track.points[0] - here).sqrMagnitude).Select(track => new Module
            {
                name = $"OpenCarTrack{track.id:x8}", displayName = $"{track.trial.name} {Strings.Bracket("green", TrialStore.Record(track.id)?.Best(false) is TrialTime time ? Trials.Trials.Clock(time.milliseconds) : track.trial.map ?? "")}",
                method = () => OpenTrack(track), isTogglable = false, excludeFromSave = true, toolTip = "Opens the best laps and options of this track."
            })).ToArray();
        }

        private static void OpenTrack(CarTrack track)
        {
            List<Module> page = new List<Module>
            {
                new Module { name = "Exit Car Track", method = OpenPage, isTogglable = false, toolTip = "Returns you back to the car tracks." },
                new Module { name = "CarTrackInfo", displayName = $"{track.trial.name}, {track.trial.map}, {track.Length:0} m{(track.loop ? "" : ", no laps")}", label = true },
                new Module { name = "Race On This Track", method = () => { if (race == null) { chosen = track; Start(); } else ToyPlayer.Error("Finish the race first."); }, isTogglable = false, toolTip = "Starts a race on this track. You have to be in the right map." },
                new Module { name = "Export Car Track", method = () => { GUIUtility.systemCopyBuffer = TrialStore.Write(track.trial); Say("green", $"Copied {track.trial.name}."); }, isTogglable = false, toolTip = "Copies this track as text, to send to someone. Import Trial in the trials adds it." },
                new Module { name = "Delete Car Track", method = () => Delete(track), isTogglable = false, toolTip = "Deletes this track. Your best laps stay." }
            };
            int line = 0;
            foreach (TrialTime time in TrialStore.Record(track.id)?.clean ?? new List<TrialTime>())
                page.Add(new Module { name = $"CarTrackLine{line++}", displayName = $"You {Trials.Trials.Clock(time.milliseconds)} {Strings.Bracket("grey", Trial.Clean(time.date, 10))}", label = true });
            foreach ((string name, int milliseconds) in TrialNet.Runners.Where(pair => pair.Value.clean.ContainsKey(track.id)).Select(pair => (Trial.Clean(TrialNet.NameOf(pair.Key), 20), pair.Value.clean[track.id])).OrderBy(entry => entry.Item2))
                page.Add(new Module { name = $"CarTrackLine{line++}", displayName = $"{name} {Trials.Trials.Clock(milliseconds)}", label = true });
            Manager.modules[TrackPage] = page.ToArray();
            Manager.CurrentCategoryName = TrackPage;
        }

        private static void Delete(CarTrack track) =>
            Prompt($"Delete the track {track.trial.name}?", ("Delete", () =>
            {
                List<(string file, Trial trial)> own = TrialStore.Own(new List<string>());
                foreach ((string file, Trial trial) in own)
                    if (trial.kind == Kind && trial.Id() == track.id && own.Count(other => other.file == file) == 1)
                        try { File.Delete(file); }
                        catch (Exception exception) { Logs.LogError($"Could not delete the track: {exception.Message}"); }
                OpenPage();
            }), ("Cancel", null));
        #endregion
    }
}
