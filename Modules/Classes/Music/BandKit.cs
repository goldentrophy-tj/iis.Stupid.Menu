/*
 * ii's Stupid Menu  Modules/Classes/Music/BandKit.cs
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

using iiMenu.Core;
using iiMenu.Modules.Categories.Sound;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes
{
    /// <summary>Drums, a theremin and a guitar to play by hand. All sounds are made by MusicSynth.</summary>
    public sealed class BandKit : MusicPart
    {
        public const int Drums = 0, Theremin = 1, Guitar = 2;
        private const string User = "Band Kit";
        private const byte State = 1, Moved = 2, Notes = 3, Wave = 4;
        private const int FirstString = 32, MostAtOnce = 24, LowestNote = 36, HighestNote = 90, ThereminClip = 1000;
        private const float StickLength = 0.34f, Batch = 0.1f, NeckStart = 0.26f, NeckEnd = 0.74f;

        public static readonly string[] Names = { "Drums", "Theremin", "Guitar" };
        public static readonly string[] KeyNames = { "C", "C#", "D", "Eb", "E", "F", "F#", "G", "Ab", "A", "Bb", "B" };
        public static readonly BandKit Instance = new BandKit();
        public static float Volume = 0.7f;
        public static bool HandTaps, LeftHanded;
        private static int instrument, key = 7;
        private static bool on;
        private static Unit mine;
        private static readonly Dictionary<int, Unit> others = new Dictionary<int, Unit>();

        public override byte Bit => 2;

        private struct Pad
        {
            public MusicSynth.Drum drum, edge;
            public Vector3 at, tilt;
            public float radius;
            public bool metal;

            public Pad(MusicSynth.Drum drum, MusicSynth.Drum edge, Vector3 at, Vector3 tilt, float radius, bool metal)
            {
                this.drum = drum;
                this.edge = edge;
                this.at = at;
                this.tilt = tilt;
                this.radius = radius;
                this.metal = metal;
            }
        }

        private static readonly Pad[] pads =
        {
            new Pad(MusicSynth.Drum.Snare, MusicSynth.Drum.Snare, new Vector3(-0.13f, 0f, -0.1f), new Vector3(-6f, 0f, 0f), 0.13f, false),
            new Pad(MusicSynth.Drum.HighTom, MusicSynth.Drum.HighTom, new Vector3(-0.125f, 0.13f, 0.16f), new Vector3(-24f, 0f, 0f), 0.11f, false),
            new Pad(MusicSynth.Drum.MiddleTom, MusicSynth.Drum.MiddleTom, new Vector3(0.125f, 0.13f, 0.16f), new Vector3(-24f, 0f, 0f), 0.115f, false),
            new Pad(MusicSynth.Drum.FloorTom, MusicSynth.Drum.FloorTom, new Vector3(0.36f, -0.03f, -0.04f), new Vector3(-8f, 0f, 6f), 0.15f, false),
            new Pad(MusicSynth.Drum.Kick, MusicSynth.Drum.Kick, new Vector3(0.1f, -0.02f, -0.12f), new Vector3(-10f, 0f, 0f), 0.075f, false),
            new Pad(MusicSynth.Drum.Hat, MusicSynth.Drum.OpenHat, new Vector3(-0.4f, 0.1f, -0.02f), new Vector3(-6f, 0f, -6f), 0.13f, true),
            new Pad(MusicSynth.Drum.Crash, MusicSynth.Drum.Crash, new Vector3(-0.35f, 0.32f, 0.24f), new Vector3(-20f, 0f, -10f), 0.17f, true),
            new Pad(MusicSynth.Drum.Ride, MusicSynth.Drum.Ride, new Vector3(0.38f, 0.28f, 0.2f), new Vector3(-18f, 0f, 10f), 0.18f, true)
        };

        private static readonly Color32 red = ToyKit.Rgb(176, 36, 44), skin = ToyKit.Rgb(238, 234, 224), steel = ToyKit.Rgb(178, 184, 194), dark = ToyKit.Rgb(34, 35, 41), brass = ToyKit.Rgb(226, 178, 74), wood = ToyKit.Rgb(206, 158, 98), brown = ToyKit.Rgb(112, 62, 34), orange = ToyKit.Rgb(244, 140, 44);

        #region Sounds

        private static readonly Dictionary<int, AudioClip> clips = new Dictionary<int, AudioClip>();
        private static readonly Dictionary<int, Task<float[]>> making = new Dictionary<int, Task<float[]>>();

        /// <summary>Null until it is made, which takes a few frames the first time.</summary>
        private static AudioClip Clip(int sound)
        {
            if (clips.TryGetValue(sound, out AudioClip clip))
                return clip;
            if (!making.ContainsKey(sound))
                making[sound] = Task.Run(() => sound == ThereminClip ? MusicSynth.ThereminLoop() : sound >= FirstString ? MusicSynth.Pluck(sound) : MusicSynth.Hit((MusicSynth.Drum)sound));
            return null;
        }

        // One clip per frame, so making all of them never stops the game
        private static void FinishOne()
        {
            foreach (KeyValuePair<int, Task<float[]>> one in making)
            {
                if (!one.Value.IsCompleted)
                    continue;
                making.Remove(one.Key);
                if (one.Value.IsFaulted)
                    return;
                float[] samples = one.Value.Result;
                AudioClip clip = AudioClip.Create("iiMenu_Band", samples.Length, 1, MusicSynth.Rate, false);
                clip.SetData(samples, 0);
                clips[one.Key] = clip;
                return;
            }
        }

        private static void Warm()
        {
            if (instrument == Drums)
                for (int i = 0; i < MusicSynth.Drums; i++)
                    Clip(i);
            else if (instrument == Theremin)
                Clip(ThereminClip);
            else
                for (int chord = 0; chord < Chords.Length; chord++)
                    foreach (int note in Strings(chord))
                        if (note > 0)
                            Clip(note);
        }

        #endregion

        #region Chords

        // Steps above the key, and if it is a minor chord. The first is at the end of the neck.
        private static readonly (int step, bool minor)[] Chords = { (0, false), (5, false), (7, false), (9, true), (2, true), (4, true), (10, false) };
        private static readonly int[] open = { 40, 45, 50, 55, 59, 64 };
        private static readonly int[][] shapes = { new[] { 0, 2, 2, 1, 0, 0 }, new[] { 0, 2, 2, 0, 0, 0 }, new[] { -1, 0, 2, 2, 2, 0 }, new[] { -1, 0, 2, 2, 1, 0 } };

        public static string ChordName(int chord) => KeyNames[(key + Chords[chord].step) % 12] + (Chords[chord].minor ? "m" : "");

        /// <summary>The notes of the six strings from the lowest one, 0 for a string that is left out.</summary>
        public static int[] Strings(int chord)
        {
            int root = (key + Chords[chord].step) % 12;
            int onLow = (root + 8) % 12, onNext = (root + 3) % 12;
            bool low = onLow <= onNext;
            int[] shape = shapes[(low ? 0 : 2) + (Chords[chord].minor ? 1 : 0)], notes = new int[6];
            for (int i = 0; i < 6; i++)
                notes[i] = shape[i] < 0 ? 0 : open[i] + shape[i] + (low ? onLow : onNext);
            return notes;
        }

        #endregion

        private sealed class Unit
        {
            public readonly int kind;
            public readonly MusicThing thing;
            private readonly bool own;
            private readonly Transform[] parts = new Transform[pads.Length], sticks = new Transform[2], strings = new Transform[6];
            private readonly float[] wobble = new float[pads.Length], ringing = new float[6];
            private readonly AudioSource[] hits = new AudioSource[8], plucks = new AudioSource[6];
            private readonly AudioSource wave;
            private readonly TextMeshPro[] labels = new TextMeshPro[7];
            private int nextHit;
            private Quaternion facing = Quaternion.identity;
            private bool faced;
            public readonly List<(float at, byte kind, byte note, byte strength)> later = new List<(float, byte, byte, byte)>();
            public float closeness, loudness, heardAt, builtAt;

            public Unit(int kind, bool own)
            {
                this.kind = kind;
                this.own = own;
                Vector3 handle = kind == Drums ? new Vector3(0f, -0.2f, -0.2f) : new Vector3(0f, -0.1f, -0.09f);
                thing = new MusicThing("iiMenu_" + Names[kind], own, false, handle, new Vector3(0.05f, 0.01f, 0.01f), 0.6f, 2.5f);
                if (kind == Drums)
                    BuildDrums(handle);
                else if (kind == Theremin)
                    BuildTheremin(handle);
                else
                    BuildGuitar();

                int count = kind == Drums ? hits.Length : kind == Guitar ? 6 : 1;
                for (int i = 0; i < count; i++)
                {
                    AudioSource source = ToyWorld.Speaker("Sound", thing.root);
                    if (kind == Drums)
                        hits[i] = source;
                    else if (kind == Guitar)
                        plucks[i] = source;
                    else
                    {
                        wave = source;
                        wave.loop = true;
                        wave.volume = 0f;
                    }
                }
            }

            #region Models

            private void BuildDrums(Vector3 handle)
            {
                ToyMesh stand = new ToyMesh();
                stand.Tube(new Vector3(0f, -0.14f, 0.12f), new Vector3(0f, -0.14f, 0.36f), 0.2f, 0.2f, red, 24).Tube(new Vector3(0f, -0.14f, 0.11f), new Vector3(0f, -0.14f, 0.13f), 0.21f, 0.21f, steel, 24).Tube(new Vector3(0f, -0.14f, 0.35f), new Vector3(0f, -0.14f, 0.37f), 0.21f, 0.21f, steel, 24)
                    .Tube(new Vector3(0f, -0.14f, 0.1f), new Vector3(0f, -0.14f, 0.112f), 0.19f, 0.19f, skin, 24);
                foreach (Pad pad in pads)
                    stand.Tube(pad.at + new Vector3(0f, pad.metal ? -0.004f : -0.05f, 0.01f), new Vector3(pad.at.x * 0.96f, -0.36f, pad.at.z + 0.02f), 0.008f, 0.008f, steel, 6);
                Handle(stand, handle).Make("Stand", thing.root);

                for (int i = 0; i < pads.Length; i++)
                {
                    Pad pad = pads[i];
                    ToyMesh mesh = new ToyMesh();
                    if (pad.metal)
                    {
                        mesh.Tube(Vector3.zero, Vector3.up * 0.012f, pad.radius, pad.radius * 0.3f, brass, 28, caps: false).Tube(Vector3.up * 0.012f, Vector3.up * 0.026f, pad.radius * 0.28f, pad.radius * 0.08f, brass, 20).Ball(Vector3.up * 0.032f, Vector3.one * 0.01f, dark, 5, 8);
                        if (pad.drum == MusicSynth.Drum.Hat)
                            mesh.Tube(Vector3.down * 0.02f, Vector3.down * 0.008f, pad.radius * 0.3f, pad.radius, ToyKit.Rgb(200, 152, 58), 28, caps: false);
                    }
                    else
                    {
                        float deep = pad.drum == MusicSynth.Drum.FloorTom ? 0.2f : pad.drum == MusicSynth.Drum.Snare ? 0.075f : pad.drum == MusicSynth.Drum.Kick ? 0.03f : 0.12f;
                        mesh.Tube(Vector3.down * deep, Vector3.zero, pad.radius, pad.radius, pad.drum == MusicSynth.Drum.Kick ? dark : red, 24).Tube(Vector3.down * 0.012f, Vector3.up * 0.003f, pad.radius * 1.04f, pad.radius * 1.04f, steel, 24)
                            .Tube(Vector3.up * 0.002f, Vector3.up * 0.005f, pad.radius * 0.96f, pad.radius * 0.96f, pad.drum == MusicSynth.Drum.Kick ? orange : skin, 24);
                    }
                    parts[i] = mesh.Make(pad.drum.ToString(), thing.root).transform;
                    parts[i].localPosition = pad.at;
                    parts[i].localRotation = Quaternion.Euler(pad.tilt);
                }

                for (int i = 0; i < 2; i++)
                {
                    sticks[i] = new ToyMesh().Tube(Vector3.back * 0.06f, Vector3.forward * (StickLength - 0.05f), 0.009f, 0.007f, wood, 8).Tube(Vector3.forward * (StickLength - 0.05f), Vector3.forward * (StickLength - 0.02f), 0.007f, 0.004f, wood, 8)
                        .Ball(Vector3.forward * (StickLength - 0.01f), new Vector3(0.008f, 0.008f, 0.013f), skin, 5, 8).Make("Stick", ToyWorld.Root).transform;
                    sticks[i].gameObject.SetActive(false);
                }
            }

            private static ToyMesh Handle(ToyMesh mesh, Vector3 at) =>
                mesh.Tube(at + Vector3.left * 0.06f, at + Vector3.right * 0.06f, 0.013f, 0.013f, orange, 10).Box(at + new Vector3(-0.06f, 0f, 0.02f), new Vector3(0.012f, 0.012f, 0.04f), dark).Box(at + new Vector3(0.06f, 0f, 0.02f), new Vector3(0.012f, 0.012f, 0.04f), dark);

            private static readonly Vector3 rodFrom = new Vector3(0.24f, 0f, 0f), rodTo = new Vector3(0.24f, 0.46f, 0f), loopAt = new Vector3(-0.34f, 0.02f, 0f);

            private void BuildTheremin(Vector3 handle)
            {
                ToyMesh mesh = new ToyMesh().Box(new Vector3(0f, -0.02f, 0f), new Vector3(0.44f, 0.11f, 0.17f), brown).Box(new Vector3(0f, 0.037f, 0f), new Vector3(0.45f, 0.008f, 0.18f), ToyKit.Rgb(82, 44, 24)).Box(new Vector3(0f, -0.02f, -0.086f), new Vector3(0.36f, 0.07f, 0.004f), ToyKit.Rgb(214, 178, 120));
                for (int i = 0; i < 4; i++)
                    mesh.Tube(new Vector3(-0.12f + i * 0.08f, -0.02f, -0.088f), new Vector3(-0.12f + i * 0.08f, -0.02f, -0.102f), 0.014f, 0.012f, dark, 12);
                mesh.Tube(rodFrom, rodTo, 0.006f, 0.006f, steel, 8).Ball(rodTo, Vector3.one * 0.009f, steel, 5, 8).Tube(new Vector3(0.2f, 0f, 0f), rodFrom, 0.008f, 0.008f, steel, 8);
                Vector3 Ring(int i) => loopAt + new Vector3(Mathf.Cos(i * Mathf.PI / 8f) * 0.1f, 0f, Mathf.Sin(i * Mathf.PI / 8f) * 0.06f);
                for (int i = 0; i < 16; i++)
                    mesh.Tube(Ring(i), Ring(i + 1), 0.006f, 0.006f, steel, 6);
                mesh.Tube(new Vector3(0f, -0.08f, 0f), new Vector3(0f, -0.5f, 0f), 0.016f, 0.016f, steel, 10);
                for (int i = 0; i < 3; i++)
                    mesh.Tube(new Vector3(0f, -0.46f, 0f), new Vector3(Mathf.Sin(i * 2.094f) * 0.2f, -0.56f, Mathf.Cos(i * 2.094f) * 0.2f), 0.01f, 0.008f, steel, 8);
                Transform body = Handle(mesh, handle).Make("Body", thing.root).transform;
                if (LeftHanded && own)
                    body.localScale = new Vector3(-1f, 1f, 1f);
            }

            // Along +Z is the neck, +Y is where the strings are and +X is the side of the low string of a right handed player
            private void BuildGuitar()
            {
                ToyMesh mesh = new ToyMesh().Ball(new Vector3(0f, -0.02f, -0.12f), new Vector3(0.15f, 0.028f, 0.13f), red, 8, 24).Ball(new Vector3(0f, -0.02f, 0.06f), new Vector3(0.115f, 0.027f, 0.11f), red, 8, 24).Box(new Vector3(0f, -0.008f, -0.02f), new Vector3(0.16f, 0.026f, 0.16f), red)
                    .Box(new Vector3(0f, 0.008f, -0.02f), new Vector3(0.1f, 0.006f, 0.24f), ToyKit.Rgb(240, 236, 226)).Box(new Vector3(0f, 0.013f, -0.14f), new Vector3(0.085f, 0.014f, 0.022f), steel)
                    .Box(new Vector3(0f, 0.004f, 0.44f), new Vector3(0.05f, 0.022f, 0.66f), brown, 0.86f).Box(new Vector3(0f, 0f, 0.84f), new Vector3(0.06f, 0.018f, 0.14f), red, 1.1f);
                foreach (float z in new[] { -0.07f, 0.03f })
                    mesh.Box(new Vector3(0f, 0.012f, z), new Vector3(0.082f, 0.01f, 0.026f), dark);
                for (int i = 0; i < 7; i++)
                    mesh.Box(new Vector3(0f, 0.016f, Zone(i) + (NeckEnd - NeckStart) / 14f), new Vector3(0.05f, 0.003f, 0.004f), steel);
                for (int i = 0; i < 6; i++)
                    mesh.Tube(new Vector3(i % 2 == 0 ? 0.028f : -0.028f, 0f, 0.8f + i * 0.02f), new Vector3(i % 2 == 0 ? 0.05f : -0.05f, 0f, 0.8f + i * 0.02f), 0.006f, 0.006f, steel, 6);
                mesh.Make("Body", thing.root);
                for (int i = 0; i < 6; i++)
                {
                    strings[i] = new ToyMesh().Box(Vector3.zero, new Vector3(0.0022f - i * 0.0002f, 0.0022f, 0.9f), ToyKit.Rgb(226, 228, 234)).Make("String", thing.root).transform;
                    strings[i].localPosition = new Vector3(StringAt(i), 0.022f, 0.31f);
                }
                if (!own)
                    return;
                for (int i = 0; i < 7; i++)
                {
                    GameObject holder = new GameObject("Chord");
                    holder.transform.SetParent(thing.root, false);
                    labels[i] = holder.AddComponent<TextMeshPro>();
                    labels[i].rectTransform.sizeDelta = new Vector2(0.14f, 0.06f);
                    labels[i].alignment = TextAlignmentOptions.Center;
                    labels[i].fontSize = 0.4f;
                }
                NameChords();
            }

            public void NameChords()
            {
                for (int i = 0; i < labels.Length; i++)
                    if (labels[i] != null)
                        ToyPlayer.StyleText(labels[i], ChordName(i), false);
            }

            private static float Zone(int chord) => Mathf.Lerp(NeckEnd, NeckStart, (chord + 0.5f) / 7f);
            private float StringAt(int i) => (i - 2.5f) * 0.0125f * (own && LeftHanded ? 1f : -1f);

            #endregion

            #region Sound

            public void Hear(byte sound, byte note, byte strength)
            {
                AudioClip clip = Clip(sound >= FirstString ? note : sound);
                float loud = Mathf.Lerp(0.12f, 1f, strength / 255f);
                if (kind == Drums && sound < MusicSynth.Drums)
                {
                    for (int i = 0; i < pads.Length; i++)
                        if ((byte)pads[i].drum == sound || (byte)pads[i].edge == sound)
                            wobble[i] = loud;
                    Play(hits[nextHit++ % hits.Length], clip, loud, 1f);
                }
                else if (kind == Guitar && sound >= FirstString && sound < FirstString + 6)
                {
                    ringing[sound - FirstString] = loud;
                    Play(plucks[sound - FirstString], clip, loud, 1f);
                }
            }

            private void Play(AudioSource source, AudioClip clip, float loud, float pitch)
            {
                source.minDistance = 1.5f * thing.root.localScale.x;
                source.volume = loud * Volume;
                source.pitch = pitch;
                source.clip = clip;
                if (clip != null)
                    source.Play();
            }

            public void Hush()
            {
                for (int i = 0; i < 6; i++)
                {
                    plucks[i].Stop();
                    ringing[i] = 0f;
                }
            }

            private void Sing()
            {
                if (wave.clip == null)
                    wave.clip = Clip(ThereminClip);
                if (wave.clip == null)
                    return;
                float blend = 1f - Mathf.Exp(-25f * Time.deltaTime);
                wave.volume = Mathf.Lerp(wave.volume, loudness * 0.55f * Volume, blend);
                wave.pitch = Mathf.Lerp(wave.pitch, MusicSynth.ThereminPitch(closeness) / MusicSynth.ThereminLoopPitch, blend);
                bool sounds = loudness > 0f || wave.volume > 0.002f;
                if (sounds && !wave.isPlaying)
                {
                    wave.pitch = MusicSynth.ThereminPitch(closeness) / MusicSynth.ThereminLoopPitch;
                    wave.minDistance = 1.5f * thing.root.localScale.x;
                    wave.Play();
                }
                else if (!sounds && wave.isPlaying)
                    wave.Stop();
            }

            #endregion

            /// <summary>Everything that moves by itself. The rig is null for your own.</summary>
            public void Animate(VRRig rig)
            {
                for (int i = later.Count - 1; i >= 0; i--)
                    if (Time.unscaledTime >= later[i].at)
                    {
                        Hear(later[i].kind, later[i].note, later[i].strength);
                        later.RemoveAt(i);
                    }

                if (kind == Drums)
                {
                    for (int i = 0; i < pads.Length; i++)
                    {
                        if (wobble[i] <= 0f)
                            continue;
                        wobble[i] = wobble[i] < 0.01f ? 0f : wobble[i] * Mathf.Exp(-(pads[i].metal ? 2.5f : 14f) * Time.deltaTime);
                        float swing = Mathf.Sin(Time.time * (pads[i].metal ? 17f : 60f)) * wobble[i];
                        if (pads[i].metal)
                            parts[i].localRotation = Quaternion.Euler(pads[i].tilt) * Quaternion.Euler(swing * 11f, 0f, 0f);
                        else
                            parts[i].localPosition = pads[i].at + Vector3.up * (swing * 0.006f);
                    }
                    for (int i = 0; i < 2; i++)
                    {
                        bool shown = Stick(i, rig, out Vector3 at, out Quaternion turn, out float size);
                        if (sticks[i].gameObject.activeSelf != shown)
                            sticks[i].gameObject.SetActive(shown);
                        if (!shown)
                            continue;
                        sticks[i].SetPositionAndRotation(at, turn);
                        sticks[i].localScale = Vector3.one * size;
                    }
                }
                else if (kind == Theremin)
                {
                    if (!own && Time.unscaledTime > heardAt + 0.7f)
                        loudness = 0f;
                    Sing();
                }
                else
                {
                    Carry(rig);
                    for (int i = 0; i < 6; i++)
                    {
                        if (ringing[i] <= 0f)
                            continue;
                        ringing[i] = ringing[i] < 0.02f ? 0f : ringing[i] * Mathf.Exp(-2.4f * Time.deltaTime);
                        strings[i].localPosition = new Vector3(StringAt(i) + Mathf.Sin(Time.time * 90f + i) * 0.0035f * ringing[i], 0.022f, 0.31f);
                    }
                }
            }

            public bool Stick(int hand, VRRig rig, out Vector3 at, out Quaternion turn, out float size)
            {
                size = own ? ToyPlayer.Scale : rig == null ? 1f : rig.scaleFactor;
                at = default;
                turn = default;
                if (own)
                    ToyPlayer.Hand(hand == 0, out at, out turn);
                else if (!ToyPlayer.RigHand(rig, hand == 0, out at, out turn))
                    return false;
                turn *= Quaternion.Euler(-22f, 0f, 0f);
                return (!own || DesktopHands.InVR) && Vector3.Distance(at, thing.root.position) < 1.1f * thing.root.localScale.x;
            }

            // The guitar hangs in front of the chest and its neck follows the hand that holds the chords
            private void Carry(VRRig rig)
            {
                if (!own && rig == null)
                    return;
                Transform head = own ? References.HeadCollider.transform : rig.headMesh.transform;
                float size = own ? ToyPlayer.Scale : Mathf.Clamp(rig.scaleFactor, 0.05f, 10f);
                Vector3 flat = Vector3.ProjectOnPlane(head.forward, Vector3.up);
                if (flat.sqrMagnitude > 0.02f)
                {
                    Quaternion wanted = Quaternion.LookRotation(flat);
                    facing = faced ? Quaternion.Slerp(facing, wanted, 1f - Mathf.Exp(-7f * Time.deltaTime)) : wanted;
                    faced = true;
                }
                bool lefty = own && LeftHanded;
                float side = lefty ? -1f : 1f;
                Vector3 chest = head.position + facing * new Vector3(0.1f * side, -0.34f, 0.2f) * size;
                Vector3 neck = facing * new Vector3(-side, 0.18f, 0.25f);
                Vector3 hand = default;
                bool held = own ? DesktopHands.InVR : ToyPlayer.RigHand(rig, !lefty, out hand, out _);
                if (own && held)
                    ToyPlayer.Hand(!lefty, out hand, out _);
                if (held && (hand - chest).sqrMagnitude > 0.04f * size * size && Vector3.Dot(hand - chest, facing * Vector3.left * side) > 0f)
                    neck = hand - chest;
                thing.root.localScale = Vector3.one * size;
                thing.root.SetPositionAndRotation(chest, Quaternion.LookRotation(neck, facing * new Vector3(0f, 0.35f, 1f)));
            }

            public void Point(int chord)
            {
                Transform head = ToyPlayer.Camera;
                for (int i = 0; i < labels.Length; i++)
                {
                    Transform label = labels[i].transform;
                    Vector3 on = thing.root.TransformPoint(new Vector3(0f, 0f, Zone(i)));
                    label.position = on + Vector3.up * (0.055f * thing.root.localScale.x);
                    label.rotation = Quaternion.LookRotation(label.position - head.position);
                    label.localScale = Vector3.one * (i == chord ? 1.5f : 1f);
                    labels[i].color = i == chord ? new Color(1f, 0.72f, 0.25f) : Color.white;
                }
            }

            public void Remove()
            {
                foreach (Transform stick in sticks)
                    if (stick != null)
                        Object.Destroy(stick.gameObject);
                thing.Remove();
            }

            /// <summary>0 far away from the rod and 1 at it, and how loud the other hand makes it. False when nobody stands there.</summary>
            public bool Feel(Vector3 pitchHand, Vector3 volumeHand, bool bothHands, out float close, out float loud)
            {
                Vector3 side = new Vector3(LeftHanded ? -1f : 1f, 1f, 1f);
                Vector3 pitch = Vector3.Scale(thing.root.InverseTransformPoint(pitchHand), side), volume = Vector3.Scale(thing.root.InverseTransformPoint(volumeHand), side);
                float away = Vector3.Distance(pitch, new Vector3(rodFrom.x, Mathf.Clamp(pitch.y, rodFrom.y, rodTo.y), 0f));
                close = 1f - Mathf.Clamp01((away - 0.03f) / 0.5f);
                loud = bothHands ? Mathf.Clamp01((Vector3.Distance(volume, loopAt) - 0.05f) / 0.28f) : 0.8f;
                return away < 0.6f;
            }
        }

        #region Your hands

        private static readonly Vector3[] lastTip = new Vector3[2];
        private static readonly bool[] tipKnown = new bool[2], kicked = new bool[2];
        private static readonly List<(float at, byte kind, byte note, byte strength)> waiting = new List<(float, byte, byte, byte)>();
        private static float sendAt, tellAt, lastStrum, waveAt, tapAt;
        private static int chord, lastTap;
        private static bool strumKnown, sang;

        private static void Note(byte kind, int note, float strength)
        {
            byte strong = (byte)Mathf.RoundToInt(Mathf.Clamp01(strength) * 255f);
            mine.Hear(kind, (byte)note, strong);
            if (waiting.Count < MostAtOnce)
                waiting.Add((Time.unscaledTime, kind, (byte)note, strong));
            if (HandTaps)
                MidiPlayer.SendBandNote(kind < FirstString ? drumNotes[kind] : note, kind < FirstString, strength * 0.1f);
        }

        // The General MIDI notes of the drums, in the order of MusicSynth.Drum
        private static readonly int[] drumNotes = { 35, 38, 42, 59, 48, 45, 41, 57, 59, 76 };

        private static void PlayDrums()
        {
            Transform root = mine.thing.root;
            float size = root.localScale.x;
            for (int hand = 0; hand < 2; hand++)
            {
                if (!mine.Stick(hand, null, out Vector3 at, out Quaternion turn, out float scale))
                {
                    tipKnown[hand] = false;
                    continue;
                }
                bool trigger = ToyPlayer.Trigger(hand == 0);
                if (trigger && !kicked[hand])
                    Note((byte)MusicSynth.Drum.Kick, 0, 0.8f);
                kicked[hand] = trigger;

                Vector3 tip = root.InverseTransformPoint(at + turn * Vector3.forward * (StickLength * scale));
                if (tipKnown[hand] && !mine.thing.Held)
                    for (int i = 0; i < pads.Length; i++)
                    {
                        Quaternion flat = Quaternion.Inverse(Quaternion.Euler(pads[i].tilt));
                        Vector3 before = flat * (lastTip[hand] - pads[i].at), now = flat * (tip - pads[i].at);
                        if (before.y <= 0.008f || now.y > 0.008f)
                            continue;
                        Vector3 cross = Vector3.Lerp(before, now, (before.y - 0.008f) / (before.y - now.y));
                        float off = new Vector2(cross.x, cross.z).magnitude, speed = (before.y - now.y) * size / Mathf.Max(Time.deltaTime, 0.001f);
                        if (off > pads[i].radius + 0.012f || speed < 0.35f)
                            continue;
                        float strength = Mathf.Clamp01(speed / 4.5f);
                        Note((byte)(off > pads[i].radius * 0.62f ? pads[i].edge : pads[i].drum), 0, strength);
                        ToyPlayer.Vibrate(hand == 0, 0.3f + strength, 0.04f);
                    }
                lastTip[hand] = tip;
                tipKnown[hand] = true;
            }

            if (!MusicThing.Clicked(out Ray ray))
                return;
            float nearest = float.MaxValue;
            int chosen = -1;
            bool edge = false;
            for (int i = 0; i < pads.Length; i++)
            {
                Vector3 middle = root.TransformPoint(pads[i].at);
                if (!new Plane(root.rotation * Quaternion.Euler(pads[i].tilt) * Vector3.up, middle).Raycast(ray, out float away) || away > nearest)
                    continue;
                float off = Vector3.Distance(ray.GetPoint(away), middle) / size;
                if (off > pads[i].radius)
                    continue;
                nearest = away;
                chosen = i;
                edge = off > pads[i].radius * 0.62f;
            }
            if (chosen >= 0)
                Note((byte)(edge ? pads[chosen].edge : pads[chosen].drum), 0, 0.75f);
        }

        private static void PlayTheremin()
        {
            bool heard;
            float close = 0f, loud = 0f;
            if (DesktopHands.InVR)
            {
                ToyPlayer.Hand(LeftHanded, out Vector3 pitch, out _);
                ToyPlayer.Hand(!LeftHanded, out Vector3 volume, out _);
                heard = mine.Feel(pitch, volume, true, out close, out loud) && !mine.thing.Held;
            }
            else
                heard = MusicThing.Pressed(out Ray ray) && new Plane(mine.thing.root.forward, mine.thing.root.position).Raycast(ray, out float away) && mine.Feel(ray.GetPoint(away), default, false, out close, out loud);

            mine.closeness = close;
            mine.loudness = heard ? loud : 0f;
            bool sings = mine.loudness > 0.01f;
            if (sings && HandTaps && Time.unscaledTime > tapAt)
            {
                int note = Mathf.RoundToInt(69f + 12f * Mathf.Log(MusicSynth.ThereminPitch(close) / 440f, 2f));
                if (note != lastTap)
                {
                    lastTap = note;
                    tapAt = Time.unscaledTime + 0.2f;
                    MidiPlayer.SendBandNote(note, false, loud * 0.1f);
                }
            }
            if (!sings && !sang || sings && Time.unscaledTime < waveAt)
                return;
            waveAt = Time.unscaledTime + 0.085f;
            MusicNet.Send(Instance, -1, !sings, Wave, writer =>
            {
                writer.Write((ushort)Mathf.RoundToInt(mine.closeness * 65535f));
                writer.Write((byte)Mathf.RoundToInt(mine.loudness * 255f));
            });
            sang = sings;
        }

        private static void PlayGuitar()
        {
            Transform root = mine.thing.root;
            float size = root.localScale.x;
            Vector3 strum = default;
            bool strums;
            if (DesktopHands.InVR)
            {
                ToyPlayer.Hand(!LeftHanded, out Vector3 neck, out _);
                float along = Vector3.Distance(neck, root.position) / size, zone = (NeckEnd - along) / (NeckEnd - NeckStart) * 7f - 0.5f;
                // The last chord keeps the hand a bit longer, so it never flickers between two
                if (Mathf.Abs(zone - chord) > 0.62f)
                    chord = Mathf.Clamp(Mathf.RoundToInt(zone), 0, 6);
                if (ToyPlayer.Trigger(!LeftHanded))
                    mine.Hush();
                strum = ToyPlayer.Finger(LeftHanded);
                strums = true;
            }
            else
            {
                for (int i = 0; i < 7; i++)
                    if (DesktopHands.Key(Key.Digit1 + i))
                        chord = i;
                float away = 0f;
                strums = MusicThing.Pressed(out Ray ray) && new Plane(root.up, root.position).Raycast(ray, out away);
                if (strums)
                    strum = ray.GetPoint(away);
            }
            mine.Point(chord);

            Vector3 local = root.InverseTransformPoint(strum);
            strums &= Mathf.Abs(local.y) < 0.13f && local.z > -0.24f && local.z < 0.22f && Mathf.Abs(local.x) < 0.2f;
            if (strums && strumKnown)
            {
                float speed = Mathf.Abs(local.x - lastStrum) * size / Mathf.Max(Time.deltaTime, 0.001f);
                int[] notes = null;
                for (int i = 0; i < 6; i++)
                {
                    float at = (i - 2.5f) * 0.0125f * (LeftHanded ? 1f : -1f);
                    if (at > lastStrum == at > local.x)
                        continue;
                    notes ??= Strings(chord);
                    if (notes[i] == 0)
                        continue;
                    Note((byte)(FirstString + i), notes[i], Mathf.Clamp(speed / 2.5f, 0.2f, 1f));
                    ToyPlayer.Vibrate(LeftHanded, 0.25f, 0.02f);
                }
            }
            lastStrum = local.x;
            strumKnown = strums;
        }

        #endregion

        public static void ChangeInstrument(int index)
        {
            if (instrument == index)
                return;
            instrument = index;
            if (on)
                Rebuild();
        }

        public static void ChangeKey(int index)
        {
            key = index;
            if (on && mine != null && instrument == Guitar)
            {
                Warm();
                mine.NameChords();
            }
        }

        public static void ChangeSide(bool left)
        {
            LeftHanded = left;
            if (on)
                Rebuild();
        }

        private static void Rebuild()
        {
            mine?.Remove();
            mine = null;
            waiting.Clear();
            tipKnown[0] = tipKnown[1] = strumKnown = sang = false;
        }

        public static void Enable()
        {
            ToyWorld.Use(User);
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
            Rebuild();
            making.Clear();
            foreach (AudioClip clip in clips.Values)
                Object.Destroy(clip);
            clips.Clear();
            ToyWorld.Drop(User);
        }

        public static void Summon()
        {
            if (!on)
                ToyPlayer.TurnOn(User);
            mine?.thing.Summon(0.55f, instrument == Drums ? -0.42f : -0.34f);
        }

        public static void Update()
        {
            if (!on || !ToyPlayer.Ready || !ToyWorld.Exists)
                return;
            MusicNet.Update();
            FinishOne();
            if (mine == null)
            {
                Warm();
                mine = new Unit(instrument, true);
                Summon();
                SendState(-1);
                tellAt = Time.unscaledTime + 1f;
            }
            // Others leave out changes that come too fast, so the last one is sent again
            if (tellAt > 0f && Time.unscaledTime > tellAt)
            {
                tellAt = 0f;
                SendState(-1);
            }

            if (instrument != Guitar && mine.thing.Update(true, out bool settled))
                MusicNet.Send(Instance, -1, settled, Moved, mine.thing.Place.Write);
            mine.Animate(null);
            if (instrument == Drums)
                PlayDrums();
            else if (instrument == Theremin)
                PlayTheremin();
            else
                PlayGuitar();
            SendNotes();

            foreach (KeyValuePair<int, Unit> other in others)
            {
                if (other.Value.kind != Guitar)
                    other.Value.thing.Update(false, out _);
                other.Value.Animate(MusicNet.RigOf(other.Key));
            }
        }

        #region Others

        private static void SendNotes()
        {
            if (waiting.Count == 0 || Time.unscaledTime < sendAt)
                return;
            sendAt = Time.unscaledTime + Batch;
            MusicNet.Send(Instance, -1, false, Notes, writer =>
            {
                writer.Write((byte)waiting.Count);
                foreach ((float at, byte kind, byte note, byte strength) in waiting)
                {
                    writer.Write((byte)Mathf.Clamp(Mathf.RoundToInt((at - waiting[0].at) * 250f), 0, 255));
                    writer.Write(kind);
                    writer.Write(note);
                    writer.Write(strength);
                }
            });
            waiting.Clear();
        }

        private static void SendState(int target) => MusicNet.Send(Instance, target, true, State, writer =>
        {
            writer.Write((byte)mine.kind);
            mine.thing.Place.Write(writer);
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
            others.TryGetValue(sender, out Unit unit);
            switch (kind)
            {
                case State:
                    byte what = reader.ReadByte();
                    MusicPlace place = MusicPlace.Read(reader);
                    if (what > Guitar || unit != null && unit.kind == what && !MusicNet.CanReach(sender, place.position))
                        return;
                    if (unit == null || unit.kind != what)
                    {
                        // Building one takes a moment, so nobody can make you do it all the time
                        if (unit != null && Time.unscaledTime < unit.builtAt + 0.5f)
                            return;
                        Left(sender);
                        others[sender] = unit = new Unit(what, false) { builtAt = Time.unscaledTime };
                        unit.thing.Place = place;
                        unit.thing.Snap();
                    }
                    else
                        unit.thing.Place = place;
                    return;
                case Moved:
                    MusicPlace moved = MusicPlace.Read(reader);
                    if (unit != null && MusicNet.CanReach(sender, moved.position))
                        unit.thing.Place = moved;
                    return;
                case Notes:
                    int count = reader.ReadByte();
                    if (unit == null || count > MostAtOnce)
                        return;
                    for (int i = 0; i < count; i++)
                    {
                        float at = Time.unscaledTime + reader.ReadByte() / 250f;
                        byte sound = reader.ReadByte(), note = reader.ReadByte(), strength = reader.ReadByte();
                        bool drum = unit.kind == Drums && sound < MusicSynth.Drums, pluck = unit.kind == Guitar && sound >= FirstString && sound < FirstString + 6 && note >= LowestNote && note <= HighestNote;
                        if ((drum || pluck) && unit.later.Count < 48)
                            unit.later.Add((at, sound, note, strength));
                    }
                    return;
                case Wave:
                    float closeness = reader.ReadUInt16() / 65535f, loudness = reader.ReadByte() / 255f;
                    if (unit == null || unit.kind != Theremin)
                        return;
                    unit.closeness = closeness;
                    unit.loudness = loudness;
                    unit.heardAt = Time.unscaledTime;
                    return;
            }
        }

        #endregion
    }
}
