/*
 * ii's Stupid Menu  Modules/Classes/Sound/RoomAcoustics.cs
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

using GorillaLocomotion.Swimming;
using iiMenu.Core;
using iiMenu.Extensions;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace iiMenu.Modules.Classes.Sound
{
    /// <summary>Echo, walls and water for the voices and hand taps of the players around you.</summary>
    public static class RoomAcoustics
    {
        private const int Directions = 24;
        private const int RaysPerFrame = 3;
        private const float Reach = 30f;
        private const float WallReach = 40f;
        private const float EchoReach = 25f;
        private const float Open = 22000f;
        private const float BehindWall = 2200f;
        private const float UnderWater = 1300f;

        public static readonly string[] StrengthNames = { "Light", "Normal", "Strong" };
        private static float strength = 1f;
        public static void ApplyStrength(int index) => strength = 0.5f + index * 0.5f;

        private class Speaker
        {
            public AudioSource source;
            private AudioLowPassFilter walls;
            private EchoSend echo;

            public void Apply(float cutoff, float loudness)
            {
                if (source == null) return;

                bool dull = cutoff < Open * 0.95f;
                if (dull && walls == null)
                    walls = source.gameObject.AddComponent<AudioLowPassFilter>();
                if (walls != null)
                {
                    walls.enabled = dull;
                    if (dull) walls.cutoffFrequency = cutoff;
                }

                bool echoes = loudness > 0.02f;
                if (echoes && echo == null)
                    echo = source.gameObject.AddComponent<EchoSend>();
                if (echo == null) return;
                echo.enabled = echoes;
                echo.level = loudness;
            }

            public void Remove()
            {
                if (walls != null) Object.Destroy(walls);
                if (echo != null) Object.Destroy(echo);
                walls = null;
                echo = null;
            }
        }

        private class Ear
        {
            public readonly Speaker voice = new Speaker(), left = new Speaker(), right = new Speaker();
            public float wallGoal, wall, cutoff = Open, loudness;
            public float far = 1f;
            public bool wet;

            public void Remove()
            {
                voice.Remove();
                left.Remove();
                right.Remove();
            }
        }

        private static readonly Dictionary<VRRig, Ear> ears = new Dictionary<VRRig, Ear>();
        private static readonly List<VRRig> gone = new List<VRRig>();
        private static readonly float[] hits = new float[Directions];
        private static WaterVolume[] waters;
        private static AudioReverbFilter room;
        private static int ray, turn;
        private static float echoGoal, sizeGoal, echoes, size, nextApply, findWaterAt;

        public static void Enable()
        {
            for (int i = 0; i < Directions; i++)
                hits[i] = Reach;
            echoes = echoGoal = 0f;
            size = sizeGoal = 5f;
            waters = null;
            findWaterAt = 0f;
            SceneManager.sceneLoaded += OnScene;
        }

        private static void OnScene(Scene scene, LoadSceneMode mode) => findWaterAt = Time.time + 1f;

        public static void Update()
        {
            if (waters == null || findWaterAt > 0f && Time.time > findWaterAt)
            {
                waters = Object.FindObjectsByType<WaterVolume>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                findWaterAt = 0f;
            }

            Vector3 head = References.HeadCollider.transform.position;
            MeasureRoom(head);

            List<VRRig> rigs = Players.ActiveRigs;
            if (rigs.Count > 0)
            {
                VRRig rig = rigs[++turn % rigs.Count];
                if (!rig.IsLocal())
                    Listen(rig, head);
            }

            if (Time.time < nextApply) return;
            float passed = Mathf.Min(Time.time - nextApply + 0.05f, 0.2f);
            nextApply = Time.time + 0.05f;

            float follow = 1f - Mathf.Exp(-passed * 3f);
            echoes = Mathf.Lerp(echoes, echoGoal, follow);
            size = Mathf.Lerp(size, sizeGoal, follow);

            bool headWet = References.Player.HeadInWater;
            SetRoom(echoes > 0.02f);
            foreach (VRRig rig in rigs)
                Apply(rig, headWet, passed);

            foreach (KeyValuePair<VRRig, Ear> pair in ears)
                if (pair.Key == null || !rigs.Contains(pair.Key))
                    gone.Add(pair.Key);
            foreach (VRRig rig in gone)
            {
                ears[rig].Remove();
                ears.Remove(rig);
            }
            gone.Clear();
        }

        private static void SetRoom(bool on)
        {
            if (on && room == null)
            {
                GameObject holder = new GameObject("iiMenu_RoomEcho");
                Object.DontDestroyOnLoad(holder);
                AudioSource source = holder.AddComponent<AudioSource>();
                source.spatialBlend = 0f;
                holder.AddComponent<EchoRoom>();
                room = holder.AddComponent<AudioReverbFilter>();
                room.reverbPreset = AudioReverbPreset.User;
                room.dryLevel = -10000f;
                room.room = 0f;
                room.roomHF = -600f;
                room.decayHFRatio = 0.6f;
                room.reverbLevel = 400f;
                room.reflectionsLevel = -600f;
                room.diffusion = room.density = 100f;
                source.Play();
            }
            if (room == null) return;
            if (!on)
            {
                Object.Destroy(room.gameObject);
                room = null;
                return;
            }

            room.decayTime = Mathf.Clamp(0.25f + size * 0.16f, 0.3f, 3f);
            room.reflectionsDelay = Mathf.Clamp(size / 170f, 0.005f, 0.1f);
            room.reverbDelay = Mathf.Clamp(size / 340f, 0.005f, 0.1f);
        }

        private static void MeasureRoom(Vector3 head)
        {
            for (int i = 0; i < RaysPerFrame; i++)
            {
                float up = 1f - 2f * (ray + 0.5f) / Directions, flat = Mathf.Sqrt(1f - up * up), angle = ray * 2.39996f;
                Vector3 way = new Vector3(Mathf.Cos(angle) * flat, up, Mathf.Sin(angle) * flat);
                hits[ray] = Physics.Raycast(head, way, out RaycastHit hit, Reach, References.Player.locomotionEnabledLayers, QueryTriggerInteraction.Ignore) ? hit.distance : Reach;
                if (++ray < Directions) continue;
                ray = 0;
                (echoGoal, sizeGoal) = Room(hits, Reach);
            }
        }

        /// <summary>How much a place echoes, from 0 outside to 1 when walls are all around, and how big it is.</summary>
        public static (float echo, float size) Room(float[] distances, float reach)
        {
            int walls = 0;
            float sum = 0f;
            foreach (float distance in distances)
            {
                if (distance >= reach) continue;
                walls++;
                sum += distance;
            }
            float closed = Mathf.InverseLerp(0.65f, 1f, walls / (float)distances.Length);
            float middle = walls == 0 ? 0f : sum / walls;
            // A tiny room has walls all around too, but nothing you could call an echo
            return (closed * closed * Mathf.InverseLerp(0.5f, 5f, middle), Mathf.Max(middle, 1f));
        }

        private static void Listen(VRRig rig, Vector3 head)
        {
            Ear ear = EarOf(rig);
            Vector3 mouth = rig.headMesh.transform.position;
            Vector3 way = mouth - head;
            float distance = way.magnitude;

            ear.far = Mathf.InverseLerp(EchoReach, 2f, distance);
            ear.wet = InWater(mouth);

            if (distance > WallReach || distance < 0.5f)
            {
                ear.wallGoal = 0f;
                return;
            }

            Vector3 side = Vector3.Cross(way, Vector3.up).normalized * 0.4f;
            int blocked = Blocked(head, mouth) + Blocked(head, mouth + side) + Blocked(head, mouth - side);
            ear.wallGoal = blocked / 3f;
        }

        private static int Blocked(Vector3 from, Vector3 to) =>
            Physics.Linecast(from, to, References.Player.locomotionEnabledLayers, QueryTriggerInteraction.Ignore) ? 1 : 0;

        private static bool InWater(Vector3 position)
        {
            foreach (WaterVolume water in waters)
            {
                if (water == null || !water.isActiveAndEnabled) continue;
                foreach (Collider part in water.volumeColliders)
                    if (part != null && part.enabled && part.bounds.Contains(position))
                        return true;
            }
            return false;
        }

        private static Ear EarOf(VRRig rig)
        {
            if (!ears.TryGetValue(rig, out Ear ear))
                ears[rig] = ear = new Ear();
            return ear;
        }

        private static void Apply(VRRig rig, bool headWet, float passed)
        {
            bool local = rig.IsLocal();
            Ear ear = EarOf(rig);

            ear.wall = Mathf.MoveTowards(ear.wall, ear.wallGoal, passed * 4f);
            float echo = headWet ? 0f : echoes * strength * 0.8f * ear.far * (1f - 0.5f * ear.wall);
            ear.loudness = Mathf.MoveTowards(ear.loudness, Mathf.Min(echo, 1f), passed * 2f);

            float goal = Cutoff(ear.wall, headWet || ear.wet, strength);
            ear.cutoff *= Mathf.Pow(goal / ear.cutoff, 1f - Mathf.Exp(-passed * 12f));

            if (!local)
            {
                if (ear.voice.source != rig.voiceAudio)
                {
                    ear.voice.Remove();
                    ear.voice.source = rig.voiceAudio;
                }
                ear.voice.Apply(ear.cutoff, ear.loudness);
                VoiceVolume.Set(rig, VoiceLayer.Walls, 1f - 0.35f * ear.wall * Mathf.Min(strength, 1f));
            }

            ear.left.source = rig.leftHandPlayer;
            ear.right.source = rig.rightHandPlayer;
            ear.left.Apply(ear.cutoff, ear.loudness);
            ear.right.Apply(ear.cutoff, ear.loudness);
        }

        /// <summary>The highest frequency that gets through. Words need what is below 2 kHz, so walls never take that at normal strength.</summary>
        public static float Cutoff(float wall, bool wet, float strength)
        {
            float cutoff = Open * Mathf.Pow(BehindWall / Open, wall * (0.6f + 0.4f * strength));
            return wet ? Mathf.Min(cutoff, UnderWater * Mathf.Pow(2f, 1f - strength)) : cutoff;
        }

        public static void Disable()
        {
            SceneManager.sceneLoaded -= OnScene;
            foreach (Ear ear in ears.Values)
                ear.Remove();
            ears.Clear();
            waters = null;
            SetRoom(false);
            VoiceVolume.Clear(VoiceLayer.Walls);
        }
    }

    /// <summary>Copies what a sound plays into the one echo that all of them share, since an echo for each costs too much.</summary>
    public class EchoSend : MonoBehaviour
    {
        // Only the audio thread touches this
        public static readonly float[] Mix = new float[8192];

        public volatile float level;

        private void OnAudioFilterRead(float[] data, int channels)
        {
            float share = level / channels;
            for (int i = 0, frame = 0; i + channels <= data.Length && frame < Mix.Length; i += channels, frame++)
                for (int c = 0; c < channels; c++)
                    Mix[frame] += data[i + c] * share;
        }
    }

    public class EchoRoom : MonoBehaviour
    {
        private void OnAudioFilterRead(float[] data, int channels)
        {
            float[] mix = EchoSend.Mix;
            for (int i = 0, frame = 0; i + channels <= data.Length && frame < mix.Length; i += channels, frame++)
            {
                for (int c = 0; c < channels; c++)
                    data[i + c] = mix[frame];
                mix[frame] = 0f;
            }
        }
    }
}
