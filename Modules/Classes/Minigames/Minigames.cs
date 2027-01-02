/*
 * ii's Stupid Menu  Modules/Classes/Minigames/Minigames.cs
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
using iiMenu.Modules.Classes.Minigames.Modes;
using iiMenu.Modules.Classes.Minigames.Party;
using iiMenu.Modules.Classes.Toys;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Interface;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes.Minigames
{
    /// <summary>Connects the minigames to the game: the room, where you are, what you see and where you are put.</summary>
    public static class Minigames
    {
        public const string User = "Minigames";
        public static bool Invites = true;

        private static readonly Func<MiniMode>[] modes =
        {
            () => new MiniCaptureTheFlag(), () => new MiniHiddenKiller(), () => new MiniCamo(),
            () => new MiniBattleRoyale(), () => new MiniGunGame(), () => new MiniKingOfTheHill(), () => new MiniJuggernaut(), () => new MiniDuel(), () => new MiniHorde(),
            () => new MiniRedLight(), () => new MiniFallingFloor(), () => new MiniOnlyUp(), () => new MiniLavaRising(), () => new MiniSimonSays(), () => new MiniHideAndSeek(),
            () => new MiniHotPotato(), () => new MiniFreezeDance(), () => new MiniWhoAmI(), () => new MiniBingo(), () => new MiniDrawAndGuess(), () => new MiniDefuse()
        };

        private static MiniMatch match;
        private static MiniPanel panel;
        private static MiniStage stage;
        private static MiniHud hud;
        private static Vector3? home;
        private static int spawnSeen = -1, builtSeen;
        private static bool panelOpen, holding, wasPlaying, primaryHeld;
        private static float healthSeen, moddedAt, countSeen;
        private static int invitedBy;
        private static readonly Dictionary<int, VRRig> rigs = new Dictionary<int, VRRig>();
        private static float rigsAt;

        #region On and off

        public static void Enable()
        {
            ToyWorld.Use(User);
            ToyKit.Warm("click", "beep", "clang", "thud");
            match = new MiniMatch(new World(), modes.Select(make => make()).ToArray());
            MiniNet.Got = match.Receive;
            MiniNet.RoomChanged = NewRoom;
            MiniNet.Enable();
            panelOpen = true;
        }

        public static void Disable()
        {
            if (match == null)
                return;
            match.Leave();
            match.Reset();
            EndStage();
            MiniBases.Clear();
            MiniBases.Update(false);
            panel?.Remove();
            panel = null;
            MiniNet.Disable();
            match = null;
            rigs.Clear();
            invitedBy = 0;
            ToyWorld.Drop(User);
        }

        private static void NewRoom()
        {
            match.NewRoom();
            MiniBases.Clear();
            rigs.Clear();
            invitedBy = 0;
        }

        private static bool On
        {
            get
            {
                ToyPlayer.TurnOn(User);
                return match != null && ToyPlayer.Ready;
            }
        }

        public static void Update()
        {
            if (match == null || !ToyPlayer.Ready || !ToyWorld.Exists)
                return;

            MiniNet.Update();
            match.Tick();
            match.FlushHits();
            if (Invites && !match.Joined && match.Host != 0 && match.Host != invitedBy && match.Roster.Count > 0)
            {
                invitedBy = match.Host;
                Notifications.SendFormat("purple", "MINIGAMES", $"{MiniHud.Name(match.Host)} has a lobby for {match.Mode.Name}. Join it at the lobby screen if you want to play.");
            }

            bool playing = match.Joined && match.Running && match.Arena != null && match.Mine?.playing == true;
            if (playing)
                Play();
            else if (wasPlaying)
                EndStage();
            wasPlaying = playing;
            MiniBases.Update(match.Hosting && !playing && match.OnMap && match.Mode is MiniCaptureTheFlag);

            if (panel == null && panelOpen)
                panel = new MiniPanel(match, JoinOrLeave, Ready, StartOrStop, () => panelOpen = false);
            panel?.Update(panelOpen && !playing);
        }

        #endregion

        #region A round

        private static void Play()
        {
            MiniPlayer me = match.Mine;
            if (stage == null || builtSeen != match.Built)
            {
                stage?.Remove();
                builtSeen = match.Built;
                stage = new MiniStage(match, RigOf);
                spawnSeen = -1;
            }
            if (hud == null)
            {
                hud = new MiniHud();
                healthSeen = me.health;
            }
            if (me.spawn != spawnSeen && !Put(me))
                return;

            if (!match.Mode.Stays)
                MiniPause.Hold();
            if (Time.unscaledTime > moddedAt)
            {
                moddedAt = Time.unscaledTime + 1f;
                if (me.modded != MiniPause.Modded)
                    match.SetReady(me.ready, MiniPause.Modded);
            }

            bool running = match.Phase == MiniPhase.Playing, held = match.Phase == MiniPhase.Countdown && !match.Mode.Stays || running && match.Mode.Held(me);
            if (held)
            {
                holding = true;
                References.Player.disableMovement = true;
                Vector3 velocity = References.Rigidbody.linearVelocity;
                References.Rigidbody.linearVelocity = new Vector3(0f, Mathf.Min(velocity.y, 0f), 0f);
            }
            else
                LetGo();

            MiniWeapons.Hold(match, running && me.In ? me.weapon : MiniArms.None);
            bool primary = ToyPlayer.Primary(true) || ToyPlayer.Primary(false);
            if (running && primary && !primaryHeld)
                match.Mode.Pressed();
            primaryHeld = primary;
            stage.Update(running);
            MiniCamoView.Update(match, RigOf);
            PartyView.Show(match, RigOf);
            if (me.health + me.shield < healthSeen - 0.5f && me.In)
            {
                hud.Hurt();
                FortAssets.Play("Health/hurt.ogg", ToyPlayer.Head, 0.7f);
                ToyPlayer.Vibrate(true, 1f, 0.1f);
                ToyPlayer.Vibrate(false, 1f, 0.1f);
            }
            healthSeen = me.health + me.shield;
            if (match.Phase == MiniPhase.Countdown && match.Left <= 3f && Mathf.CeilToInt(match.Left) != countSeen)
            {
                countSeen = Mathf.CeilToInt(match.Left);
                ToyWorld.Play("beep", ToyPlayer.Head, 0.5f, 1f, null);
            }
            hud.Update(match, running && match.Mode.Blind(me));
        }

        /// <summary>Moves you where the host put you. False when that is not a place to go to, and then you leave.</summary>
        private static bool Put(MiniPlayer me)
        {
            if (!match.Mode.Stays && !match.world.AllowSpot(match.Origin, me.place, match.OnMap))
            {
                Notifications.SendFormat("red", "MINIGAMES", match.OnMap ? "You left the minigame, since it is on another map. Go to the host first." : "You left the minigame, since its arena is too far away.");
                match.Leave();
                return false;
            }
            spawnSeen = me.spawn;
            if (match.Mode.Stays)
                return true;
            if (!match.OnMap && home == null)
                home = ToyPlayer.Head;
            ToyPlayer.Carry(match.Origin + me.place + Vector3.up * (0.7f * ToyPlayer.Scale), Vector3.zero);
            return true;
        }

        private static void LetGo()
        {
            if (!holding)
                return;
            holding = false;
            References.Player.disableMovement = false;
        }

        private static void EndStage()
        {
            LetGo();
            PartyView.Hide();
            MiniWeapons.Release();
            MiniCamoView.Remove();
            stage?.Remove();
            hud?.Remove();
            stage = null;
            hud = null;
            spawnSeen = -1;
            wasPlaying = false;
            if (home.HasValue && ToyPlayer.Ready)
                ToyPlayer.Carry(home.Value, Vector3.zero);
            home = null;
            MiniPause.Release();
        }

        private static VRRig RigOf(int actor)
        {
            if (Time.unscaledTime > rigsAt)
            {
                rigsAt = Time.unscaledTime + 0.5f;
                rigs.Clear();
                foreach (VRRig rig in Players.ActiveRigs)
                    if (rig != null && !rig.IsLocal() && rig.creator != null)
                        rigs[rig.creator.ActorNumber] = rig;
            }
            return rigs.TryGetValue(actor, out VRRig found) && found != null ? found : null;
        }

        #endregion

        #region Buttons

        public static void Summon()
        {
            if (!On)
                return;
            panelOpen = true;
            panel?.Summon();
        }

        public static void JoinOrLeave()
        {
            if (!On)
                return;
            if (match.Joined)
                match.Leave();
            else if (match.Host == 0)
                match.Open(0);
            else
                match.Join();
        }

        public static void Ready()
        {
            if (!On)
                return;
            if (match.Mine == null)
                ToyPlayer.Error("Join a lobby first.");
            else if (!match.Hosting)
                match.SetReady(!match.Mine.ready, MiniPause.Modded);
        }

        public static void StartOrStop()
        {
            if (!On)
                return;
            if (!match.Hosting)
                ToyPlayer.Error("Only the host can do that.");
            else if (match.Running)
                match.Stop();
            else
                match.Start();
        }

        /// <summary>Opens a lobby for this game, or changes yours to it.</summary>
        public static void Host(string name)
        {
            if (!On)
                return;
            int index = Array.FindIndex(match.Modes, mode => mode.Name == name);
            if (!match.Joined)
                match.Open(index);
            else if (match.Hosting && match.Phase == MiniPhase.Lobby)
                match.Choose(index);
            else
            {
                ToyPlayer.Error(match.Hosting ? "Stop the round first." : "Leave the lobby you are in first.");
                return;
            }
            panelOpen = true;
        }

        /// <summary>Puts one of the two bases of Capture the Flag where you stand, for a round on the map.</summary>
        public static void PlantBase(int team)
        {
            if (!On)
                return;
            MiniBases.Plant(team);
        }

        #endregion

        private sealed class World : IMiniWorld
        {
            public float Now => Time.unscaledTime;
            public int Me => MiniNet.Me;
            public bool Present(int actor) => MiniNet.Present(actor);
            public void Send(int target, bool certain, byte[] packet) => MiniNet.Send(target, certain, packet);

            public bool Body(int actor, out MiniBody body)
            {
                body = default;
                Vector3 head, forward, left, right;
                float scale;
                if (actor == Me)
                {
                    head = ToyPlayer.Head;
                    forward = ToyPlayer.Forward;
                    scale = ToyPlayer.Scale;
                    ToyPlayer.Hand(true, out left, out _);
                    ToyPlayer.Hand(false, out right, out _);
                }
                else
                {
                    VRRig rig = RigOf(actor);
                    if (rig == null)
                        return false;
                    head = rig.headMesh.transform.position;
                    forward = rig.headMesh.transform.forward;
                    scale = rig.scaleFactor;
                    if (!ToyPlayer.RigHand(rig, true, out left, out _) || !ToyPlayer.RigHand(rig, false, out right, out _))
                        return false;
                }
                Vector3 origin = match.Origin;
                body = new MiniBody { head = head - origin, forward = forward, left = left - origin, right = right - origin, scale = scale };
                return true;
            }

            public bool FindRoom(bool onMap, float reach, float height, int count, out Vector3 origin, List<Vector3> places)
            {
                Vector3 head = ToyPlayer.Head;
                origin = onMap ? head : default;
                if (onMap)
                {
                    FindSpots(head, count, places);
                    return places.Count > 0;
                }
                // Over the map you are on, so everybody in the room can see who is up there
                for (float up = 70f; up <= 700f; up += 35f)
                {
                    origin = new Vector3(head.x, head.y + up, head.z);
                    if (!Physics.CheckBox(origin + Vector3.up * (height * 0.5f - 6f), new Vector3(reach + 8f, height * 0.5f + 14f, reach + 8f), Quaternion.identity, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                        return true;
                }
                return false;
            }

            // Walks from found spot to found spot, so everywhere it finds can be reached
            private static void FindSpots(Vector3 head, int count, List<Vector3> places)
            {
                List<Vector3> open = new List<Vector3> { head };
                int mask = ToyPlayer.MapMask;
                for (int i = 0; i < 600 && open.Count < count * 3 + 1; i++)
                {
                    Vector3 from = open[Random.Range(0, open.Count)], to = from + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(2.5f, 8f) + Vector3.up * 0.8f;
                    if (Physics.Linecast(from, to, mask, QueryTriggerInteraction.Ignore) || !Physics.Raycast(to, Vector3.down, out RaycastHit floor, 5f, mask, QueryTriggerInteraction.Ignore) || floor.normal.y < 0.75f)
                        continue;
                    Vector3 spot = floor.point + Vector3.up * 0.7f;
                    if (Physics.CheckSphere(spot, 0.35f, mask, QueryTriggerInteraction.Ignore) || (spot - head).magnitude > 60f || open.Any(other => (other - spot).sqrMagnitude < 4f))
                        continue;
                    open.Add(spot);
                }
                foreach (Vector3 spot in open.Skip(1).OrderBy(_ => Random.value).Take(count))
                    places.Add(spot + Vector3.down * 0.7f - head);
            }

            public bool AllowSpot(Vector3 origin, Vector3 place, bool onMap)
            {
                Vector3 spot = origin + place, from = home ?? ToyPlayer.Head;
                if (!onMap)
                    return (spot - from).sqrMagnitude < 1500f * 1500f;
                return (spot - from).sqrMagnitude < 120f * 120f && Physics.Raycast(spot + Vector3.up, Vector3.down, 4f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore);
            }

            public void Shot(int actor, byte weapon, Vector3 from, Vector3 to)
            {
                if (stage == null)
                    return;
                from += match.Origin;
                to += match.Origin;
                stage.ShotFrom(actor, from);
                MiniWeapons.Show(actor, weapon, from, to);
            }

            public void Told(string text) => Notifications.SendFormat("yellow", "MINIGAMES", text);

            public void Noted(byte code, int a, int b, int number)
            {
                string one = a == 0 ? "" : MiniHud.Name(a), two = b == 0 ? "" : MiniHud.Name(b);
                string line;
                switch (code)
                {
                    case MiniMatch.NoteKilled: line = $"{two} got {(a == Me ? "you" : one)}"; break;
                    case MiniMatch.NoteOut: line = $"{one} {(a == Me ? "are" : "is")} out"; break;
                    case MiniMatch.NoteJoined: line = $"{one} joined the lobby"; break;
                    case MiniMatch.NoteLeft: line = $"{one} left"; break;
                    case MiniMatch.NoteHost: line = $"{one} {(a == Me ? "are" : "is")} the host now"; break;
                    case MiniMatch.NoteBack: line = $"{one} dropped in"; break;
                    case MiniMatch.NoteWonRound:
                    case MiniMatch.NoteWon:
                    case MiniMatch.NoteNobody:
                        FortAssets.Play(a == Me ? "Health/slurp_done.ogg" : "Health/beam_out.ogg", ToyPlayer.Head, 0.7f);
                        return;
                    default:
                        line = code >= MiniMatch.OwnNotes ? match.Mode.Note(code, one, two, number) : null;
                        if (code >= MiniMatch.OwnNotes && match.Mode.NoteSound(code) is string sound && stage != null)
                            ToyWorld.Play(sound, ToyPlayer.Head, 0.6f, 1f, null);
                        break;
                }
                if (code == MiniMatch.NoteKilled && (b == Me || a == Me) || code == MiniMatch.NoteOut && a == Me)
                    FortAssets.Play(a == Me ? "Health/eliminated.ogg" : "Health/shield_break.ogg", ToyPlayer.Head, 0.8f);
                if (hud != null)
                    hud.Say(line);
                else if (line != null && match.Joined && a != Me)
                    Notifications.SendFormat("purple", "MINIGAMES", line);
            }
        }
    }
}
