/*
 * ii's Stupid Menu  Modules/Categories/Sound/MidiPlayer.cs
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

using Photon.Pun;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Frontend.Classes;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Interface;
using iiMenu.Libraries.Networking;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace iiMenu.Modules.Categories.Sound
{
    /// <summary>
    /// A fully networked MIDI player that plays Standard MIDI Files through the
    /// game's own hand tap / crystal / piano / drum sounds (RPC_PlayHandTap).
    /// Drop .mid, .mod, .xm, .it, .mptm, .s3m or .med files into iisStupidMenu/MIDI and press Reload MIDIs.
    /// </summary>
    public static class MidiPlayer
    {
        #region Tables

        // Piano bank: a complete chromatic octave, F2(41)..F3(53) -> indices 295..307.
        private const int PianoLowNote = 41;
        private const int PianoHighNote = 53;
        private const int PianoLowIndex = 295;

        // Crystal bank, corrected to its HEARD pitch (dominant 3rd harmonic):
        // D# major, D#4(63)..D8(110) -> in-game index.
        private static readonly Dictionary<int, int> CrystalMap = new Dictionary<int, int>
        {
            {63,40},{65,41},{67,42},{68,221},{70,43},{72,44},{74,217},
            {75,45},{77,46},{79,47},{80,219},{82,48},{84,49},{86,216},
            {87,50},{89,51},{91,52},{92,218},{94,53},{96,54},{98,214},
            {99,224},{101,225},{103,226},{104,220},{106,227},{108,228},{110,215},
        };

        public enum Instrument { Piano, Auto, Crystal, Hybrid }
        public static readonly string[] InstrumentNames = { "Piano", "Auto", "Crystal", "Hybrid" };

        public static int instrumentIndex = 0;
        public static int volumePercent = 100; // 0..100 -> 0..0.1
        public static bool loopMidis;
        public static bool disableNetworkThrottle = false;
        public static bool externalBotsJoin;

        // The game's hand-tap pool floods above ~10 taps per second, and MonkeAgent
        // reports RPC floods past 50 calls/sec, so stay well under and give melody
        // priority over drums. Drums are capped so they can never starve the notes.
        private const float ThrottleWindow = 1f;
        private const int MaxTapsPerSecond = 10;
        private const int MaxDrumTapsPerSecond = 4;

        #endregion

        #region State

        public static string[] midiPaths = new string[0];
        private static readonly Dictionary<string, List<MidiNote>> cache = new Dictionary<string, List<MidiNote>>();
        private static Coroutine playCoroutine;
        public static bool IsPlaying => playCoroutine != null;
        public static string NowPlaying = "";

        private static string MidiDir => Path.Combine(PluginInfo.BaseDirectory, "MIDI");

        #endregion

        #region Pitch resolution

        private static int FoldPiano(int note)
        {
            while (note < PianoLowNote) note += 12;
            while (note > PianoHighNote) note -= 12;
            return note;
        }

        private static int ResolveCrystal(int note)
        {
            while (note < 63) note += 12;
            while (note > 110) note -= 12;
            if (CrystalMap.TryGetValue(note, out int idx))
                return idx;
            int best = -1, bestDist = int.MaxValue;
            foreach (var kv in CrystalMap)
            {
                int d = Math.Abs(kv.Key - note);
                if (d < bestDist) { bestDist = d; best = kv.Value; }
            }
            return best;
        }

        private static int Resolve(int note, Instrument inst)
        {
            switch (inst)
            {
                case Instrument.Crystal:
                    return ResolveCrystal(note);
                case Instrument.Auto:
                    return note >= 63 ? ResolveCrystal(note) : PianoLowIndex + (FoldPiano(note) - PianoLowNote);
                case Instrument.Hybrid:
                    return CrystalMap.ContainsKey(note) ? CrystalMap[note] : PianoLowIndex + (FoldPiano(note) - PianoLowNote);
                default:
                    return PianoLowIndex + (FoldPiano(note) - PianoLowNote);
            }
        }

        // General MIDI drum note -> in-game drum index (68-74).
        private static int DrumIndex(int note)
        {
            if (note <= 35) return 71; // kick
            if (note <= 40) return 69; // snare
            if (note <= 50) return 68; // rack tom
            if (note <= 59) return 72; // open hat
            if (note <= 81) return 74; // bongo high
            return 72;
        }

        // Silence before the attack, so we start the clip early and the
        // transient lands on the beat.
        private static float Lead(int index)
        {
            if (index >= 295 && index <= 307)
                return index <= 299 ? 0.020f : 0.010f;
            if (index == 68 || index == 69 || index == 70 || index == 71 || index == 72) return 0.051f;
            if (index == 73 || index == 74) return 0.026f;
            if (index == 224 || index == 225 || index == 226 || index == 227 || index == 228 || index == 215) return 0f;
            return 0.060f; // base crystals
        }

        #endregion

        #region Playback

        public static void Stop()
        {
            if (playCoroutine != null)
            {
                Coroutines.instance.StopCoroutine(playCoroutine);
                playCoroutine = null;
            }
            NowPlaying = "";
        }

        public static void Play(string name)
        {
            Stop();
            if (!cache.TryGetValue(name, out List<MidiNote> notes) || notes == null || notes.Count == 0)
            {
                Notifications.SendFormat("red", "MIDI", "No notes in " + name);
                return;
            }

            Instrument inst = (Instrument)Mathf.Clamp(instrumentIndex, 0, InstrumentNames.Length - 1);
            float volume = Mathf.Clamp(volumePercent / 1000f, 0f, 0.1f);

            var plan = new List<(double time, int index)>(notes.Count);
            foreach (MidiNote n in notes)
                plan.Add((n.time, n.drum ? DrumIndex(n.note) : Resolve(n.note, inst)));

            float maxLead = 0f;
            foreach (var p in plan)
            {
                float l = Lead(p.index);
                if (l > maxLead) maxLead = l;
            }

            NowPlaying = name;
            playCoroutine = Coroutines.instance.StartCoroutine(PlayRoutine(plan, volume, maxLead));
        }

        private static IEnumerator PlayRoutine(List<(double time, int index)> plan, float volume, float maxLead)
        {
            var sendTimes = new Queue<float>();
            var drumTimes = new Queue<float>();
            bool throttle = !disableNetworkThrottle && Networking.InRoom;

            do
            {
                float start = Time.time + maxLead;
                int i = 0;
                int count = plan.Count;
                while (i < count)
                {
                    var p = plan[i];
                    float target = start + (float)p.time - Lead(p.index);
                    while (Time.time < target)
                        yield return null;

                    if (!throttle)
                        SendNote(p.index, volume, false);
                    else if (externalBotsJoin && ExternalPhotonBots.RoomBots > 0)
                        SendShared(p.index, volume);
                    else if (AllowSend(p.index, sendTimes, drumTimes))
                        SendNote(p.index, volume, true);

                    i++;
                }

                if (loopMidis)
                    yield return null;
            } while (loopMidis);

            playCoroutine = null;
            NowPlaying = "";
        }

        // Keeps networked sends under the hand-tap budget. Melody always wins the
        // available slots; drums are capped so a drum fill cannot flood the melody.
        private static bool AllowSend(int index, Queue<float> sendTimes, Queue<float> drumTimes)
        {
            float now = Time.time;
            while (sendTimes.Count > 0 && sendTimes.Peek() < now - ThrottleWindow) sendTimes.Dequeue();
            while (drumTimes.Count > 0 && drumTimes.Peek() < now - ThrottleWindow) drumTimes.Dequeue();

            if (sendTimes.Count >= MaxTapsPerSecond)
                return false;

            bool drum = IsDrum(index);
            if (drum && drumTimes.Count >= MaxDrumTapsPerSecond)
                return false;

            sendTimes.Enqueue(now);
            if (drum)
                drumTimes.Enqueue(now);
            return true;
        }

        private static float nextOwnTap;

        // You and the bots share the notes, since the game only takes one tap per player every SoundSpamDelay. Drums leave half of the players free for the melody.
        private static void SendShared(int index, float volume)
        {
            bool own = Time.time >= nextOwnTap;
            int free = ExternalPhotonBots.FreeTaps + (own ? 1 : 0);
            if (free <= 0 || IsDrum(index) && free * 2 <= ExternalPhotonBots.RoomBots + 1)
                return;

            if (own)
            {
                nextOwnTap = Time.time + Audio.SoundSpamDelay;
                SendNote(index, volume, true);
            }
            else
                ExternalPhotonBots.SendTap(index, volume);
        }

        private static bool IsDrum(int index) => index >= 68 && index <= 74;

        private static void SendNote(int index, float volume, bool networked)
        {
            if (networked && Networking.InRoom)
            {
                References.MyRigView?.SendRPC("RPC_PlayHandTap", RpcTarget.All, index, false, volume);
                iiMenu.Core.Security.RPCProtection();
            }
            else
            {
                References.LocalRig?.PlayHandTapLocal(index, false, volume);
            }
        }

        private static readonly Queue<float> bandTimes = new Queue<float>(), bandDrumTimes = new Queue<float>();

        /// <summary>A note of the Band Kit for everyone else, as slow as the songs are. Notes that come too fast are left out.</summary>
        public static void SendBandNote(int note, bool drum, float volume)
        {
            int index = drum ? DrumIndex(note) : Resolve(note, Instrument.Auto);
            if (IsPlaying || !Networking.InRoom || !AllowSend(index, bandTimes, bandDrumTimes))
                return;
            References.MyRigView?.SendRPC("RPC_PlayHandTap", RpcTarget.Others, index, false, Mathf.Clamp(volume, 0f, 0.1f));
            iiMenu.Core.Security.RPCProtection();
        }

        // Plays a single MIDI note immediately, used by the Piano category.
        public static void PlayNote(int note, int instIndex, float volume)
        {
            Instrument inst = (Instrument)Mathf.Clamp(instIndex, 0, InstrumentNames.Length - 1);
            SendNote(Resolve(note, inst), Mathf.Clamp(volume, 0f, 0.1f), true);
        }

        public static string NoteName(int note)
        {
            string[] names = { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" };
            return names[note % 12] + (note / 12 - 1);
        }

        #endregion

        #region Loading / category

        public static void Reload()
        {
            cache.Clear();
            LoadMidiPlayer();
        }

        public static void LoadMidiPlayer()
        {
            List<Module> modules = new List<Module>
            {
                new Module { name = "Exit MIDI Player", method = () => Manager.CurrentCategoryName = "Sound Mods", isTogglable = false, toolTip = "Returns you back to the sound mods.", legal = true },
                new Module { name = "Stop MIDI", method = Stop, isTogglable = false, toolTip = "Stops the MIDI currently playing." },
                new Module { name = "Reload MIDIs", method = Reload, isTogglable = false, toolTip = "Reloads every MIDI and tracker (.mod/.xm/.it/.mptm/.s3m/.med) file in your MIDI folder." },
                new Module { name = "Open MIDI Folder", method = OpenMidiFolder, isTogglable = false, toolTip = "Opens the folder you drop .mid, .mod, .xm, .it, .mptm, .s3m and .med files into." },
                new Module { name = "Get More MIDIs", method = LoadMidiLibrary, isTogglable = false, toolTip = "Opens a public MIDI library you can download songs from." },
            };

            modules.Add(ButtonHelper.Create("MIDI Instrument", () => InstrumentNames, instrumentIndex,
                i => instrumentIndex = i, "Changes which sound bank the MIDI uses."));
            modules.Add(ButtonHelper.CreateNumeric("MIDI Volume", 0, 100, volumePercent, v => volumePercent = v,
                v => (v / 100f).ToString("0.##"), "Changes the volume of the MIDI (0 to 1, max 0.1 in game)."));
            modules.Add(new Module { name = "Loop MIDIs", enableMethod = () => loopMidis = true, disableMethod = () => loopMidis = false, toolTip = "Loops the MIDI when it reaches the end." });
            modules.Add(new Module { name = "Disable Network Throttle", enableMethod = () => disableNetworkThrottle = true, disableMethod = () => disableNetworkThrottle = false, toolTip = "Turns off the hand tap limit and plays every note locally only, so others won't hear it." });

            try
            {
                if (!Directory.Exists(MidiDir))
                    Directory.CreateDirectory(MidiDir);

                var found = new List<string>();
                foreach (string ext in new[] { "*.mid", "*.midi", "*.mod", "*.xm", "*.it", "*.mptm", "*.s3m", "*.med" })
                    found.AddRange(Directory.GetFiles(MidiDir, ext, SearchOption.AllDirectories));
                found.Sort(StringComparer.OrdinalIgnoreCase);
                midiPaths = found.ToArray();

                foreach (string path in midiPaths)
                {
                    string name = Path.GetFileNameWithoutExtension(path);
                    if (!cache.ContainsKey(name))
                    {
                        try
                        {
                            byte[] bytes = File.ReadAllBytes(path);
                            List<MidiNote> parsed = MidiFile.Parse(bytes);
                            if (parsed.Count == 0)
                                parsed = TrackerFile.Parse(bytes);
                            cache[name] = parsed;
                        }
                        catch (Exception e) { Logs.LogError($"MIDI parse failed for {name}: {e.Message}"); cache[name] = new List<MidiNote>(); }
                    }

                    int noteCount = cache[name].Count;
                    string captured = name;
                    modules.Add(new Module
                    {
                        name = "MidiPlayer_" + name.Hash(),
                        displayName = $"{name}  ({noteCount})",
                        method = () => Play(captured),
                        isTogglable = false,
                        toolTip = $"Plays {name} ({noteCount} notes)."
                    });
                }
            }
            catch (Exception e)
            {
                Notifications.SendFormat("red", "MIDI", "Failed to load MIDI folder: " + e.Message);
            }

            Manager.modules["MIDI Player"] = modules.ToArray();
            Manager.CurrentCategoryName = "MIDI Player";
        }

        private static void OpenMidiFolder()
        {
            try
            {
                if (!Directory.Exists(MidiDir))
                    Directory.CreateDirectory(MidiDir);
                Files.Start(Path.GetFullPath(MidiDir));
            }
            catch (Exception e) { Logs.LogError(e.Message); }
        }

        public static void LoadMidiLibrary()
        {
            List<Module> modules = new List<Module>
            {
                new Module { name = "Exit MIDI Library", method = LoadMidiPlayer, isTogglable = false, toolTip = "Returns you back to the MIDI player.", legal = true }
            };

            void Show()
            {
                Manager.modules["MIDI Library"] = modules.ToArray();
                Manager.CurrentCategoryName = "MIDI Library";
            }

            iiMenu.Core.Security.GetHttp($"{PluginInfo.ServerResourcePath}/MIDI/MidiLibrary.json", json =>
            {
                var library = Valve.Newtonsoft.Json.Linq.JArray.Parse(json);

                foreach (var entry in library)
                {
                    string title = (string)entry["name"];
                    string file = (string)entry["file"];
                    if (string.IsNullOrEmpty(title) || string.IsNullOrEmpty(file))
                        continue;

                    string capturedFile = file;
                    bool downloaded = File.Exists(Path.Combine(MidiDir, file));
                    modules.Add(new Module
                    {
                        name = "MidiDownload_" + title.Hash(),
                        displayName = downloaded ? $"{title}  (owned)" : title,
                        method = () => DownloadMidi(title, capturedFile),
                        isTogglable = false,
                        toolTip = $"Downloads {title} to your MIDI folder."
                    });
                }

                Show();
            }, e =>
            {
                Notifications.SendFormat("red", "MIDI", "Failed to load the MIDI library: " + e.Message);
                Show();
            });
        }

        public static void DownloadMidi(string name, string file)
        {
            if (name.Contains("..")) name = name.Replace("..", "");
            string serverFile = $"MIDI/{file}", filePath = iiMenu.Libraries.Core.Assets.ServerFile(serverFile);
            if (name.Contains(":") || filePath == null)
                return;

            string capturedName = name;

            Coroutines.instance.StartCoroutine(DownloadThenReload(serverFile, filePath, capturedName));
        }

        private static IEnumerator DownloadThenReload(string serverFile, string filePath, string displayName)
        {
            yield return iiMenu.Libraries.Core.Assets.DownloadServerFile(serverFile);
            if (File.Exists(filePath))
            {
                Notifications.SendFormat("green", "MIDI", "Downloaded " + displayName + ".");
                cache.Clear();
                LoadMidiLibrary();
            }
            else
            {
                Notifications.SendFormat("red", "MIDI", "Failed to download " + displayName + ".");
            }
        }

        #endregion
    }
}
