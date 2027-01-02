/*
 * ii's Stupid Menu  Libraries/Core/MovementRecorder.cs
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

using GorillaLocomotion;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Interface;
using iiMenu.Patches.Netcode;
using Photon.Pun;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace iiMenu.Libraries.Core
{
    /// <summary>
    /// Records how players move, for training. No names or IDs are written to disk.
    /// Other players are sampled as their data arrives (about ten times a second), and you at the same rate.
    ///
    /// File: repeated chunks of (bool keep, int samples, samples). A sample is float time, byte flags (1 tagged),
    /// Vector3 head, float yaw, Vector3 leftHand and rightHand relative to the head, then the surface probes.
    /// </summary>
    public static class MovementRecorder
    {
        public const float Interval = 0.1f;
        public const float RayLength = 10f;
        public const int Azimuths = 16;
        public const int HandAzimuths = 8;
        public const float HandRayLength = 2f;
        public const int ProbeSize = 5;
        public const int Probes = Azimuths * 3 + 2 + (HandAzimuths + 2) * 2;
        public const int Rays = Probes * ProbeSize;
        private const float ImpossibleSpeed = 20f;

        public static string Folder => $"{PluginInfo.BaseDirectory}/MovementData";

        private static readonly HashSet<string> Flagged = new HashSet<string>();

        private class Track
        {
            public readonly MemoryStream data = new MemoryStream();
            public BinaryWriter writer;
            public int samples, jumps;
            public Vector3 lastHead;
            public float lastTime;
        }

        private static readonly Dictionary<string, Track> tracks = new Dictionary<string, Track>();
        private static readonly Dictionary<string, List<(string file, long position)>> written = new Dictionary<string, List<(string, long)>>();

        private static string file;
        private static string room;
        private static float nextSample;
        private static float nextSave;
        private static float nextReport;
        private const int SampleBytes = 4 + 1 + 12 + 4 + 12 + 12 + Rays;
        private static bool recording;
        public static bool excludeSelf;

        public static void Start()
        {
            Directory.CreateDirectory(Folder);
            file = $"{Folder}/{DateTime.Now:yyyyMMdd-HHmmss}.mv2";
            if (!recording)
            {
                recording = true;
                RigSerialization.OnPlayerSerialize += Received;
                Application.quitting += Save;
            }
        }

        public static void Stop()
        {
            if (!recording)
                return;

            recording = false;
            RigSerialization.OnPlayerSerialize -= Received;
            Application.quitting -= Save;
            Save();
        }

        // Someone the anticheat flags loses everything recorded of them, including earlier rooms this session
        public static void Flag(string id)
        {
            if (string.IsNullOrEmpty(id) || id == PhotonNetwork.LocalPlayer?.UserId)
                return;

            Flagged.Add(id);
            tracks.Remove(id);

            if (!written.TryGetValue(id, out var chunks))
                return;

            written.Remove(id);
            foreach ((string path, long position) in chunks)
            {
                try
                {
                    using FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Write);
                    stream.Position = position;
                    stream.WriteByte(0);
                    counted.Remove(Path.GetFileName(path));
                }
                catch (Exception e) { Logs.LogError($"Could not remove movement data: {e.Message}"); }
            }
        }

        // Called every frame for your own movement and to save when the room changes
        public static void Record()
        {
            string current = PhotonNetwork.InRoom ? PhotonNetwork.CurrentRoom.Name : null;
            if (current != room)
            {
                Save();
                room = current;
            }

            // Saved as you go, so a crash loses a minute at most
            if (Time.time > nextSave)
            {
                nextSave = Time.time + 60f;
                Save(false);
            }

            if (room != null && Time.time > nextReport)
            {
                nextReport = Time.time + 10f;
                Notifications.SendLive("Recording", $"{"RECORDING".FormatTag("grey")} {Total()} of player data.");
            }

            if (excludeSelf || room == null || Time.time < nextSample)
                return;
            nextSample = Mathf.Max(nextSample + Interval, Time.time);

            GTPlayer player = GTPlayer.Instance;
            Transform head = player.headCollider.transform;
            Add(PhotonNetwork.LocalPlayer.UserId, VRRig.LocalRig.IsTagged(), head.position, head.eulerAngles.y,
                player.leftHand.GetCurrentHandPosition(), player.rightHand.GetCurrentHandPosition());
        }

        private static void Received(VRRig rig)
        {
            if (room == null || rig.IsLocal() || rig.Creator == null)
                return;

            Quaternion inverse = Quaternion.Inverse(rig.transform.rotation);
            Vector3 position = rig.syncPos;
            Quaternion rotation = rig.syncRotation;

            Vector3 World(Vector3 current) =>
                position + rotation * (inverse * (current - rig.transform.position));

            Add(rig.Creator.UserId, rig.IsTagged(), World(rig.headMesh.transform.position), rig.headMesh.transform.eulerAngles.y,
                World(rig.leftHand.rigTarget.parent.TransformPoint(rig.leftHand.syncPos)),
                World(rig.rightHand.rigTarget.parent.TransformPoint(rig.rightHand.syncPos)));
        }

        private static void Add(string id, bool tagged, Vector3 head, float yaw, Vector3 left, Vector3 right)
        {
            if (string.IsNullOrEmpty(id) || Flagged.Contains(id))
                return;

            if (!tracks.TryGetValue(id, out Track track))
            {
                track = tracks[id] = new Track { lastHead = head, lastTime = Time.time };
                track.writer = new BinaryWriter(track.data);
            }

            // One jump is a map teleport, many are someone moving faster than the game allows
            bool jumped = Vector3.Distance(head, track.lastHead) > ImpossibleSpeed * Mathf.Max(Time.time - track.lastTime, Interval);
            track.lastHead = head;
            track.lastTime = Time.time;
            if (jumped)
            {
                if (++track.jumps >= 5)
                    Flag(id);
                return;
            }

            BinaryWriter writer = track.writer;
            writer.Write(Time.time);
            writer.Write((byte)(tagged ? 1 : 0));
            Write(writer, head);
            writer.Write(yaw);
            Write(writer, left - head);
            Write(writer, right - head);

            Sense(head, left, right, sensed);
            writer.Write(sensed);

            track.samples++;
        }

        private static readonly byte[] sensed = new byte[Rays];
        private static readonly Vector3[] HeadDirections = Directions(Azimuths, 45f, 0f, -35f);
        private static readonly Vector3[] HandDirections = Directions(HandAzimuths, 0f);

        private static Vector3[] Directions(int count, params float[] pitches)
        {
            List<Vector3> directions = new List<Vector3>();
            foreach (float pitch in pitches)
                for (int i = 0; i < count; i++)
                    directions.Add(Quaternion.Euler(pitch, i * 360f / count, 0f) * Vector3.forward);

            directions.Add(Vector3.up);
            directions.Add(Vector3.down);
            return directions.ToArray();
        }

        // What the hands can push off, seen from the head and from each hand, in fixed world directions so they can be turned later.
        // Each probe is a distance, the surface normal and how slippery it is.
        public static void Sense(Vector3 head, Vector3 leftHand, Vector3 rightHand, byte[] rays)
        {
            GTPlayer player = GTPlayer.Instance;
            int mask = player.locomotionEnabledLayers.value;
            int index = 0;

            void Cast(Vector3 origin, Vector3 direction, float length)
            {
                bool found = Physics.Raycast(origin, direction, out RaycastHit hit, length, mask, QueryTriggerInteraction.Ignore);
                Vector3 normal = found ? hit.normal : Vector3.zero;

                rays[index++] = (byte)(found ? hit.distance / length * 254f : 255f);
                rays[index++] = (byte)(normal.x * 127f + 128f);
                rays[index++] = (byte)(normal.y * 127f + 128f);
                rays[index++] = (byte)(normal.z * 127f + 128f);
                rays[index++] = found ? Slip(player, hit) : (byte)0;
            }

            foreach (Vector3 direction in HeadDirections)
                Cast(head, direction, RayLength);
            foreach (Vector3 direction in HandDirections)
                Cast(leftHand, direction, HandRayLength);
            foreach (Vector3 direction in HandDirections)
                Cast(rightHand, direction, HandRayLength);
        }

        private static readonly Dictionary<(Collider, int), byte> slips = new Dictionary<(Collider, int), byte>();

        private static byte Slip(GTPlayer player, RaycastHit hit)
        {
            (Collider, int) key = (hit.collider, hit.triangleIndex);
            if (slips.TryGetValue(key, out byte slip))
                return slip;

            // The game's own lookup, which writes these and reads them back for the real player
            var platform = player.currentPlatform;
            var surface = player.currentOverride;
            int material = player.currentMaterialIndex;
            try { slip = (byte)(Mathf.Clamp01(player.GetSlidePercentage(hit)) * 255f); }
            finally
            {
                player.currentPlatform = platform;
                player.currentOverride = surface;
                player.currentMaterialIndex = material;
            }

            if (!player.IsFrozen)
                slips[key] = slip;

            return slip;
        }

        private static void Write(BinaryWriter writer, Vector3 value)
        {
            writer.Write(value.x);
            writer.Write(value.y);
            writer.Write(value.z);
        }

        private static readonly Dictionary<string, long> counted = new Dictionary<string, long>();

        // Everything on disk plus what has not been saved yet, leaving out removed cheaters
        private static string Total()
        {
            long samples = tracks.Values.Sum(track => (long)track.samples);
            try
            {
                foreach (string path in Directory.GetFiles(Folder, "*.mv2"))
                {
                    string name = Path.GetFileName(path);
                    if (counted.TryGetValue(name, out long known))
                    {
                        samples += known;
                        continue;
                    }

                    long kept = 0;
                    using BinaryReader reader = new BinaryReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite));
                    while (reader.BaseStream.Position + 5 <= reader.BaseStream.Length)
                    {
                        bool keep = reader.ReadBoolean();
                        int count = reader.ReadInt32();
                        reader.BaseStream.Seek((long)count * SampleBytes, SeekOrigin.Current);
                        if (keep)
                            kept += count;
                    }
                    counted[name] = kept;
                    samples += kept;
                }
            }
            catch (Exception e) { Logs.LogError($"Could not count movement data: {e.Message}"); }

            int minutes = (int)(samples * Interval / 60f);
            return minutes < 60 ? $"{minutes}m" : $"{minutes / 60}h {minutes % 60}m";
        }

        private static void Save() =>
            Save(true);

        private static void Save(bool announce)
        {
            if (file == null || tracks.Count == 0)
                return;

            // Only read back again if the save fails part way
            string name = Path.GetFileName(file);
            bool known = counted.Remove(name, out long samples);
            try
            {
                using BinaryWriter writer = new BinaryWriter(new FileStream(file, FileMode.Append));
                foreach (KeyValuePair<string, Track> pair in tracks.Where(pair => pair.Value.samples > 0))
                {
                    if (!written.TryGetValue(pair.Key, out var chunks))
                        chunks = written[pair.Key] = new List<(string, long)>();
                    chunks.Add((file, writer.BaseStream.Position));

                    writer.Write(true);
                    writer.Write(pair.Value.samples);
                    pair.Value.data.WriteTo(writer.BaseStream);
                    samples += pair.Value.samples;
                }

                tracks.Clear();
                if (known)
                    counted[name] = samples;
            }
            catch (Exception e)
            {
                Logs.LogError($"Could not save movement data: {e.Message}");
                return;
            }

            if (announce)
                Notifications.SendFormat("green", "MOVEMENT", $"Saved. {Total()} of player data in total.");
        }
    }
}
