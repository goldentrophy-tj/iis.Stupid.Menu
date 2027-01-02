/*
 * ii's Stupid Menu  Modules/Classes/Music/Boombox.cs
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
using TMPro;
using UnityEngine;

namespace iiMenu.Modules.Classes
{
    /// <summary>A radio you carry or put down that plays your music from where it is. Friends hear it too when they have the same file.</summary>
    public sealed class Boombox : MusicPart
    {
        private const string User = "Boombox";
        private const byte State = 1, Moved = 2;
        private const int Rows = 7;
        public const float Width = 0.44f, Height = 0.25f, Depth = 0.13f;

        public static readonly Boombox Instance = new Boombox();
        public static float Volume = 0.6f;
        public static bool MuteOthers;

        private static Unit mine;
        private static readonly Dictionary<int, Unit> others = new Dictionary<int, Unit>();
        private static bool on;
        private static int track = -1, page, shownVersion = -1;
        private static bool listOpen;

        public override byte Bit => 1;

        private sealed class Unit
        {
            public readonly MusicThing thing;
            public readonly AudioSource speaker;
            public readonly ToyPanel panel;
            public ToyPanel list;
            public MusicSong song;
            public ulong hash;
            public bool playing, heard;
            /// <summary>The moment the song was at its start, while it plays.</summary>
            public int started;
            public float at;
            private readonly TextMeshProUGUI title, clock;
            private readonly Transform[] cones = new Transform[2];
            private string shownTitle;
            private int shownSecond = -1, triedVersion = -1;
            private float fixAt, lastAt, beat, loadAt;

            public Unit(bool own)
            {
                thing = new MusicThing("iiMenu_Boombox", own, true, new Vector3(0f, Height * 0.5f + 0.02f, 0f), new Vector3(Width * 0.5f, Height * 0.5f + 0.04f, Depth * 0.5f), 0.5f, 4f);
                Model().Make("Body", thing.root);
                for (int i = 0; i < 2; i++)
                {
                    cones[i] = new ToyMesh().Tube(Vector3.zero, new Vector3(0f, 0f, 0.012f), 0.058f, 0.03f, ToyKit.Rgb(58, 62, 72), 20, caps: false).Ball(new Vector3(0f, 0f, 0.01f), new Vector3(0.024f, 0.024f, 0.012f), ToyKit.Rgb(200, 205, 214), 6, 14).Make("Cone", thing.root).transform;
                    cones[i].localPosition = new Vector3(i == 0 ? -0.145f : 0.145f, 0.085f, -Depth * 0.5f - 0.005f);
                }
                speaker = ToyWorld.Speaker("Music", thing.root);
                speaker.transform.localPosition = Vector3.up * Height * 0.5f;
                speaker.maxDistance = 80f;

                panel = new ToyPanel("Front", thing.root, new Vector2(880f, 500f), Width);
                panel.root.localPosition = new Vector3(0f, Height * 0.5f, -Depth * 0.5f - 0.004f);
                Transform front = panel.Page("Front");
                panel.Box(front, new Rect(40f, 34f, 800f, 130f), new Color(0.05f, 0.1f, 0.09f), 12f);
                title = panel.Text(front, new Rect(64f, 42f, 620f, 114f), "", 46f, TextAlignmentOptions.Left, new Color(0.55f, 1f, 0.75f));
                clock = panel.Text(front, new Rect(690f, 42f, 130f, 114f), "", 40f, TextAlignmentOptions.Right, new Color(0.55f, 1f, 0.75f));
                if (!own)
                    return;
                string[] names = { "Back", "Play", "Next", "Songs" };
                Action[] presses = { () => Skip(-1), PlayPause, () => Skip(1), () => OpenList(!listOpen) };
                Func<bool>[] lights = { null, () => playing, null, () => listOpen };
                for (int i = 0; i < 4; i++)
                    panel.Button(front, new Rect(292f + i % 2 * 152f, 190f + i / 2 * 134f, 144f, 124f), names[i], presses[i], lights[i], 42f);
                panel.volume = 0.5f;
            }

            public static ToyMesh Model()
            {
                Color32 body = ToyKit.Rgb(44, 47, 56), trim = ToyKit.Rgb(226, 84, 52), metal = ToyKit.Rgb(186, 192, 202), dark = ToyKit.Rgb(24, 25, 30);
                ToyMesh mesh = new ToyMesh().Box(new Vector3(0f, Height * 0.5f, 0f), new Vector3(Width, Height, Depth), body).Box(new Vector3(0f, Height * 0.5f, 0f), new Vector3(Width + 0.008f, 0.012f, Depth + 0.004f), trim)
                    .Box(new Vector3(0f, 0.008f, 0f), new Vector3(Width + 0.006f, 0.016f, Depth + 0.006f), dark).Box(new Vector3(0f, Height - 0.008f, 0f), new Vector3(Width + 0.006f, 0.016f, Depth + 0.006f), dark);
                foreach (float x in new[] { -0.145f, 0.145f })
                    mesh.Tube(new Vector3(x, 0.085f, -Depth * 0.5f), new Vector3(x, 0.085f, -Depth * 0.5f - 0.006f), 0.072f, 0.068f, metal, 24).Tube(new Vector3(x, 0.085f, -Depth * 0.5f - 0.005f), new Vector3(x, 0.085f, -Depth * 0.5f - 0.0065f), 0.06f, 0.06f, dark, 24);
                foreach (float x in new[] { -0.17f, 0.17f })
                    mesh.Box(new Vector3(x, Height + 0.025f, 0f), new Vector3(0.018f, 0.055f, 0.026f), metal);
                return mesh.Tube(new Vector3(-0.178f, Height + 0.05f, 0f), new Vector3(0.178f, Height + 0.05f, 0f), 0.012f, 0.012f, metal, 10)
                    .Tube(new Vector3(0.19f, Height, 0.04f), new Vector3(0.26f, Height + 0.26f, 0.04f), 0.003f, 0.002f, metal, 6).Ball(new Vector3(0.26f, Height + 0.26f, 0.04f), Vector3.one * 0.006f, metal, 5, 6);
            }

            /// <summary>Takes the song with this hash when it is on this PC.</summary>
            public void Load(ulong wanted, bool own)
            {
                if (wanted == hash && (song != null || wanted == 0 || triedVersion == MusicFiles.Version))
                    return;
                triedVersion = MusicFiles.Version;
                if (wanted != hash)
                {
                    speaker.Stop();
                    speaker.clip = null;
                    MusicFiles.Return(song);
                    song = null;
                    heard = false;
                }
                hash = wanted;
                if (!own && Time.unscaledTime < loadAt)
                {
                    triedVersion = -1;
                    return;
                }
                MusicTrack found = wanted == 0 ? null : MusicFiles.ByHash(wanted);
                if (found == null)
                    return;
                song = MusicFiles.Take(found);
                loadAt = Time.unscaledTime + 1.5f;
            }

            public void Play(bool own)
            {
                AudioClip clip = song?.clip;
                if (clip == null)
                    return;
                float away = Vector3.Distance(speaker.transform.position, ToyPlayer.Head) / Mathf.Max(1f, ToyPlayer.Scale, thing.root.localScale.x);
                speaker.volume = own || !MuteOthers ? Volume * MusicDuck.Level * Mathf.Clamp01((60f - away) / 20f) : 0f;
                speaker.minDistance = 1.4f * thing.root.localScale.x;
                if (speaker.clip != clip)
                    speaker.clip = clip;
                if (!playing)
                {
                    if (speaker.isPlaying)
                        speaker.Stop();
                    heard = false;
                    return;
                }

                if (own)
                {
                    if (!heard)
                    {
                        Begin(at);
                        started = unchecked(MusicNet.Clock - (int)(at * 1000f));
                        SendState(-1);
                    }
                    else if (!speaker.isPlaying)
                    {
                        if (lastAt > clip.length - 1.5f)
                            Skip(1);
                        else
                            Begin(lastAt);
                        return;
                    }
                    at = lastAt = speaker.time;
                    // Joining a room changes the clock, so what you hear decides
                    if (Mathf.Abs(MusicNet.Since(started) - at) > 0.1f && Time.unscaledTime > fixAt)
                    {
                        fixAt = Time.unscaledTime + 2f;
                        started = unchecked(MusicNet.Clock - (int)(at * 1000f));
                        SendState(-1);
                    }
                    return;
                }

                at = MusicNet.Since(started);
                if (at < 0f || at > clip.length - 0.05f)
                {
                    if (speaker.isPlaying)
                        speaker.Stop();
                }
                else if (!speaker.isPlaying || Mathf.Abs(speaker.time - at) > 0.12f && Time.unscaledTime > fixAt)
                {
                    fixAt = Time.unscaledTime + 2f;
                    Begin(at);
                }
            }

            private void Begin(float from)
            {
                speaker.time = Mathf.Clamp(from, 0f, speaker.clip.length - 0.05f);
                speaker.Play();
                heard = true;
                lastAt = from;
            }

            public void Show(bool own)
            {
                string text = own && MusicFiles.Tracks.Count == 0 ? "Put songs in your Music folder" : hash == 0 ? own ? "Press Play" : "Nothing plays" :
                    song == null ? "You don't have this song" : song.failed ? "This file can't be played" : song.clip == null ? "Loading" : song.track.name;
                if (text != shownTitle)
                {
                    shownTitle = text;
                    ToyPlayer.StyleText(title, song?.clip != null ? text.Replace('<', '(').Replace('>', ')') : text, song?.clip == null);
                }
                int second = hash == 0 ? -2 : Mathf.Max(0, (int)at);
                if (second != shownSecond)
                {
                    shownSecond = second;
                    clock.text = second < 0 ? "" : $"{second / 60}:{second % 60:00}";
                }

                float loud = 0f;
                if (speaker.isPlaying)
                {
                    speaker.GetOutputData(wave, 0);
                    foreach (float one in wave)
                        loud = Mathf.Max(loud, Mathf.Abs(one));
                    loud = Mathf.Clamp01(loud / Mathf.Max(0.05f, speaker.volume));
                }
                beat = Mathf.Max(loud, beat - Time.deltaTime * 5f);
                foreach (Transform cone in cones)
                    cone.localScale = new Vector3(1f, 1f, 1f + beat * 0.9f);
            }

            public void Remove()
            {
                MusicFiles.Return(song);
                thing.Remove();
            }
        }

        private static readonly float[] wave = new float[256];

        public static void Enable()
        {
            ToyWorld.Use(User);
            ToyKit.Warm("click", "thud");
            MusicFiles.Use();
            MusicNet.Use(Instance);
            on = true;
        }

        public static void Disable()
        {
            on = false;
            MusicNet.Drop(Instance);
            foreach (Unit unit in others.Values)
                unit.Remove();
            others.Clear();
            mine?.Remove();
            mine = null;
            listOpen = false;
            MusicFiles.Drop();
            ToyWorld.Drop(User);
        }

        public static void Summon()
        {
            if (!on)
                ToyPlayer.TurnOn(User);
            mine?.thing.Summon(0.6f, -0.4f);
        }

        public static void Update()
        {
            if (!on || !ToyPlayer.Ready || !ToyWorld.Exists)
                return;
            MusicNet.Update();
            MusicDuck.Update();
            if (mine == null)
            {
                mine = new Unit(true);
                mine.thing.Summon(0.6f, -0.4f);
                SendState(-1);
            }

            if (mine.thing.Update(true, out bool settled))
                MusicNet.Send(Instance, -1, settled, Moved, mine.thing.Place.Write);
            if (!mine.thing.Held)
                mine.panel.Update();
            if (listOpen)
            {
                if (shownVersion != MusicFiles.Version)
                    OpenList(true);
                mine.list.Update();
            }
            if (MusicThing.Clicked(out Ray ray))
            {
                mine.panel.Click(ray);
                if (listOpen)
                    mine.list.Click(ray);
            }
            mine.Play(true);
            mine.Show(true);

            foreach (Unit unit in others.Values)
            {
                unit.thing.Update(false, out _);
                unit.Load(unit.hash, false);
                unit.Play(false);
                unit.panel.Refresh();
                unit.Show(false);
            }
        }

        #region Songs

        private static void Choose(int index)
        {
            List<MusicTrack> tracks = MusicFiles.Tracks;
            if (tracks.Count == 0)
            {
                MusicFiles.Scan();
                return;
            }
            track = (index % tracks.Count + tracks.Count) % tracks.Count;
            mine.Load(tracks[track].hash, true);
            mine.at = 0f;
            mine.heard = false;
            mine.playing = true;
            SendState(-1);
        }

        private static int Current()
        {
            int found = MusicFiles.Tracks.FindIndex(one => one.hash == mine.hash);
            return found >= 0 ? found : track;
        }

        private static void Skip(int way)
        {
            // A song that only just started goes back to the one before it
            if (way < 0 && mine.at > 4f)
                way = 0;
            Choose(Mathf.Max(Current(), 0) + (mine.hash == 0 ? 0 : way));
        }

        private static void PlayPause()
        {
            if (mine.hash == 0)
            {
                Choose(0);
                return;
            }
            mine.playing = !mine.playing;
            SendState(-1);
        }

        private static void OpenList(bool open)
        {
            listOpen = open;
            mine.list?.Remove();
            mine.list = null;
            if (!open)
                return;
            shownVersion = MusicFiles.Version;
            List<MusicTrack> tracks = MusicFiles.Tracks;
            int pages = Mathf.Max(1, (tracks.Count + Rows - 1) / Rows);
            page = (page % pages + pages) % pages;
            ToyPanel list = mine.list = new ToyPanel("Songs", mine.thing.root, new Vector2(880f, 110f * (Rows + 1)), Width * 1.15f) { volume = 0.5f };
            list.root.localPosition = new Vector3(0f, Height + 0.36f, 0f);
            Transform sheet = list.Page("Songs");
            list.Box(sheet, new Rect(Vector2.zero, list.size), corner: 24f);
            for (int i = 0; i < Rows && page * Rows + i < tracks.Count; i++)
            {
                MusicTrack one = tracks[page * Rows + i];
                int index = page * Rows + i;
                list.Button(sheet, new Rect(16f, 12f + i * 110f, 848f, 98f), "", () => Choose(index), () => mine.hash == one.hash, 40f);
                TextMeshProUGUI name = list.Text(sheet, new Rect(44f, 12f + i * 110f, 792f, 98f), "", 40f, TextAlignmentOptions.Left);
                ToyPlayer.StyleText(name, one.name.Replace('<', '(').Replace('>', ')'), false);
            }
            if (tracks.Count == 0)
                list.Text(sheet, new Rect(40f, 200f, 800f, 300f), "No songs yet.\nPut mp3, ogg, wav or MIDI files\nin iisStupidMenu/Music.", 50f);
            float y = 12f + Rows * 110f;
            list.Button(sheet, new Rect(16f, y, 200f, 86f), "Up", () => Turn(-1), height: 40f);
            list.Text(sheet, new Rect(226f, y, 428f, 86f), $"{page + 1} / {pages}", 40f);
            list.Button(sheet, new Rect(664f, y, 200f, 86f), "Down", () => Turn(1), height: 40f);
        }

        private static void Turn(int way)
        {
            page += way;
            shownVersion = -1;
        }

        /// <summary>What plays closest to you, for the other music mods. False when it is quiet.</summary>
        public static bool Nearest(float reach, out ulong hash, out string name, out float at, out float length)
        {
            hash = 0;
            name = null;
            at = length = 0f;
            if (!on || !ToyPlayer.Ready)
                return false;
            Unit best = null;
            float closest = reach * Mathf.Max(1f, ToyPlayer.Scale);
            Check(mine);
            foreach (Unit unit in others.Values)
                Check(unit);
            if (best == null)
                return false;
            hash = best.hash;
            name = best.song.track.name;
            at = best.at;
            length = best.song.clip.length;
            return true;

            void Check(Unit unit)
            {
                if (unit?.song?.clip == null || !unit.playing || !unit.speaker.isPlaying)
                    return;
                float away = Vector3.Distance(unit.thing.root.position, ToyPlayer.Head);
                if (away >= closest)
                    return;
                closest = away;
                best = unit;
            }
        }

        #endregion

        #region Others

        private static void SendState(int target) => MusicNet.Send(Instance, target, true, State, writer =>
        {
            mine.thing.Place.Write(writer);
            writer.Write(mine.hash);
            writer.Write(mine.playing && mine.heard);
            writer.Write(mine.started);
        });

        public override void Joined(int actor)
        {
            if (mine != null)
                SendState(actor);
        }

        public override void Left(int actor)
        {
            if (others.TryGetValue(actor, out Unit unit))
                unit.Remove();
            others.Remove(actor);
        }

        public override void Receive(int sender, byte kind, BinaryReader reader)
        {
            if (!ToyWorld.Exists || !ToyPlayer.Ready)
                return;
            MusicPlace place = MusicPlace.Read(reader);
            others.TryGetValue(sender, out Unit unit);
            if (kind == Moved)
            {
                if (unit != null && MusicNet.CanReach(sender, place.position))
                    unit.thing.Place = place;
                return;
            }
            if (kind != State)
                return;
            ulong hash = reader.ReadUInt64();
            bool playing = reader.ReadBoolean();
            int started = reader.ReadInt32();
            if (unit == null)
            {
                others[sender] = unit = new Unit(false);
                unit.thing.Place = place;
                unit.thing.Snap();
            }
            else if (MusicNet.CanReach(sender, place.position))
                unit.thing.Place = place;
            unit.Load(hash, false);
            unit.playing = playing;
            unit.started = started;
        }

        #endregion
    }
}
