/*
 * ii's Stupid Menu  Libraries/Core/NeuralAssist.cs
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
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using static iiMenu.Libraries.Controls.Controllers;
using Random = System.Random;

namespace iiMenu.Libraries.Core
{
    /// <summary>
    /// A small network that predicts where players put their hands next, given where they end up heading.
    /// Everything is measured in the frame of that heading, so it works facing any way on any map.
    /// </summary>
    public static class NeuralAssist
    {
        // goal height, velocity, hands, hand movement, surfaces, tagged
        private const int Inputs = 1 + 3 + 6 + 6 + MovementRecorder.Probes * MovementRecorder.ProbeSize + 1;
        private const int Outputs = 6;
        private const int Horizon = 10;
        private static readonly int[] Layers = { Inputs, 128, 128, Outputs };

        private static string ModelPath => $"{PluginInfo.BaseDirectory}/NeuralAssist.model";

        private static float[] Features(float yaw, float goalY, Vector3 velocity, Vector3 left, Vector3 right, Vector3 lastLeft, Vector3 lastRight, byte[] rays, bool tagged)
        {
            Quaternion toFrame = Quaternion.Euler(0f, -yaw, 0f);
            float[] input = new float[Inputs];
            int index = 0;
            input[index++] = goalY;

            void Add(Vector3 value, float scale)
            {
                value = toFrame * value * scale;
                input[index++] = value.x;
                input[index++] = value.y;
                input[index++] = value.z;
            }

            Add(velocity, 1f / 8f);
            Add(left, 1f);
            Add(right, 1f);
            Add(left - lastLeft, 3f);
            Add(right - lastRight, 3f);

            Vector3 Normal(int at) => new Vector3(rays[at + 1] - 128, rays[at + 2] - 128, rays[at + 3] - 128) / 127f;

            void Probe(int first, int second, float blend)
            {
                int a = first * MovementRecorder.ProbeSize, b = second * MovementRecorder.ProbeSize;
                input[index++] = Mathf.Lerp(rays[a], rays[b], blend) / 255f;
                Add(Vector3.Lerp(Normal(a), Normal(b), blend), 1f);
                input[index++] = Mathf.Lerp(rays[a + 4], rays[b + 4], blend) / 255f;
            }

            // Rings are turned to the heading by blending the two nearest directions
            void Ring(int start, int count)
            {
                float turn = Mathf.Repeat(yaw, 360f) / 360f * count;
                for (int i = 0; i < count; i++)
                {
                    float at = turn + i;
                    int low = (int)at;
                    Probe(start + low % count, start + (low + 1) % count, at - low);
                }
            }

            int probe = 0;
            void Around(int rings, int count)
            {
                for (int ring = 0; ring < rings; ring++, probe += count)
                    Ring(probe, count);

                Probe(probe, probe, 0f);
                Probe(probe + 1, probe + 1, 0f);
                probe += 2;
            }

            Around(3, MovementRecorder.Azimuths);
            Around(1, MovementRecorder.HandAzimuths);
            Around(1, MovementRecorder.HandAzimuths);

            input[index] = tagged ? 1f : 0f;
            return input;
        }

        private class Network
        {
            public readonly float[][] weights = new float[Layers.Length - 1][];
            private readonly float[][] gradients = new float[Layers.Length - 1][];
            private readonly float[][] first = new float[Layers.Length - 1][];
            private readonly float[][] second = new float[Layers.Length - 1][];
            private readonly float[][] values = new float[Layers.Length][];
            private readonly float[][] errors = new float[Layers.Length][];
            private int steps;

            public Network(Random random)
            {
                for (int layer = 0; layer < Layers.Length; layer++)
                {
                    values[layer] = new float[Layers[layer]];
                    errors[layer] = new float[Layers[layer]];
                }

                for (int layer = 0; layer < weights.Length; layer++)
                {
                    int count = (Layers[layer] + 1) * Layers[layer + 1];
                    weights[layer] = new float[count];
                    gradients[layer] = new float[count];
                    first[layer] = new float[count];
                    second[layer] = new float[count];

                    float range = (float)Math.Sqrt(6.0 / (Layers[layer] + Layers[layer + 1]));
                    for (int i = 0; i < count; i++)
                        weights[layer][i] = ((float)random.NextDouble() * 2f - 1f) * range;
                }
            }

            // A worker reads the same weights and collects its own gradients, so a batch can be split across threads
            public Network(Network shared)
            {
                weights = shared.weights;
                for (int layer = 0; layer < Layers.Length; layer++)
                {
                    values[layer] = new float[Layers[layer]];
                    errors[layer] = new float[Layers[layer]];
                }

                for (int layer = 0; layer < weights.Length; layer++)
                    gradients[layer] = new float[weights[layer].Length];
            }

            public void Take(Network worker)
            {
                for (int layer = 0; layer < weights.Length; layer++)
                    for (int i = 0; i < gradients[layer].Length; i++)
                    {
                        gradients[layer][i] += worker.gradients[layer][i];
                        worker.gradients[layer][i] = 0f;
                    }
            }

            public float[] Forward(float[] input)
            {
                Array.Copy(input, values[0], input.Length);
                for (int layer = 0; layer < weights.Length; layer++)
                {
                    float[] from = values[layer], to = values[layer + 1], w = weights[layer];
                    int stride = from.Length + 1;
                    for (int o = 0; o < to.Length; o++)
                    {
                        float sum = w[o * stride + from.Length];
                        for (int i = 0; i < from.Length; i++)
                            sum += w[o * stride + i] * from[i];
                        to[o] = layer == weights.Length - 1 || sum > 0f ? sum : sum * 0.05f;
                    }
                }
                return values[Layers.Length - 1];
            }

            // Returns the squared error of this sample
            public float Backward(float[] input, float[] target, float weight)
            {
                float[] output = Forward(input);
                float total = 0f;
                for (int o = 0; o < Outputs; o++)
                {
                    float difference = output[o] - target[o];
                    total += difference * difference;
                    errors[Layers.Length - 1][o] = difference * weight;
                }

                for (int layer = weights.Length - 1; layer >= 0; layer--)
                {
                    float[] from = values[layer], error = errors[layer + 1], w = weights[layer], g = gradients[layer], back = errors[layer];
                    int stride = from.Length + 1;
                    Array.Clear(back, 0, back.Length);
                    for (int o = 0; o < error.Length; o++)
                    {
                        float e = error[o];
                        for (int i = 0; i < from.Length; i++)
                        {
                            g[o * stride + i] += e * from[i];
                            back[i] += e * w[o * stride + i];
                        }
                        g[o * stride + from.Length] += e;
                    }

                    if (layer > 0)
                        for (int i = 0; i < from.Length; i++)
                            if (from[i] <= 0f)
                                back[i] *= 0.05f;
                }
                return total;
            }

            // Adam
            public void Apply(int batch)
            {
                steps++;
                float correction = (float)(Math.Sqrt(1.0 - Math.Pow(0.999, steps)) / (1.0 - Math.Pow(0.9, steps)));
                for (int layer = 0; layer < weights.Length; layer++)
                    for (int i = 0; i < weights[layer].Length; i++)
                    {
                        float gradient = gradients[layer][i] / batch;
                        first[layer][i] = 0.9f * first[layer][i] + 0.1f * gradient;
                        second[layer][i] = 0.999f * second[layer][i] + 0.001f * gradient * gradient;
                        weights[layer][i] -= 0.001f * correction * first[layer][i] / ((float)Math.Sqrt(second[layer][i]) + 1e-8f);
                        gradients[layer][i] = 0f;
                    }
            }

            public void Save(string path)
            {
                // Written beside the model and swapped in, so a crash part way never leaves half a model
                string temporary = path + ".tmp";
                using (BinaryWriter writer = new BinaryWriter(File.Create(temporary)))
                {
                    writer.Write(Inputs);
                    foreach (float[] layer in weights)
                        foreach (float value in layer)
                            writer.Write(value);
                }

                if (File.Exists(path))
                    File.Replace(temporary, path, null);
                else
                    File.Move(temporary, path);
            }

            public static Network Load(string path)
            {
                if (!File.Exists(path))
                    return null;

                using BinaryReader reader = new BinaryReader(File.OpenRead(path));
                if (reader.ReadInt32() != Inputs)
                    return null;

                Network network = new Network(new Random(0));
                foreach (float[] layer in network.weights)
                    for (int i = 0; i < layer.Length; i++)
                        layer[i] = reader.ReadSingle();
                return network;
            }
        }

        #region Training
        private struct Sample
        {
            public float time, yaw;
            public bool tagged;
            public Vector3 head, left, right;
            public byte[] rays;
        }

        private struct Example
        {
            public float[] input, target;
            public float weight;
        }

        public static volatile int Threads = DefaultThreads;
        public static int DefaultThreads => Math.Max(1, Environment.ProcessorCount / 4);

        private static Thread trainer;
        private static volatile bool training;
        private static volatile string status;
        private static string shown;
        private static Network model;

        public static void StartTraining()
        {
            if (trainer != null && trainer.IsAlive)
                return;

            string folder = MovementRecorder.Folder, path = ModelPath;
            training = true;
            trainer = new Thread(() => Train(folder, path)) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal };
            trainer.Start();
        }

        public static void StopTraining() =>
            training = false;

        public static void TrainingStatus()
        {
            if (status == null || status == shown)
                return;

            shown = status;
            Logs.Log(shown);
            Notifications.SendLive("Training", $"{"TRAINING".FormatTag("grey")} {shown}");
        }

        private static List<Example> Load(string folder)
        {
            List<Example> examples = new List<Example>();
            if (!Directory.Exists(folder))
                return examples;

            // shortcut: newest recordings only past 500k moments (about 750MB), stream from disk if more is ever needed
            foreach (string path in Directory.GetFiles(folder, "*.mv2").OrderByDescending(path => path))
            {
                if (examples.Count >= 500000)
                    break;

                try
                {
                    using BinaryReader reader = new BinaryReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite));
                    Vector3 Read() => new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());

                    while (reader.BaseStream.Position < reader.BaseStream.Length)
                    {
                        bool keep = reader.ReadBoolean();
                        Sample[] track = new Sample[reader.ReadInt32()];
                        for (int i = 0; i < track.Length; i++)
                            track[i] = new Sample
                            {
                                time = reader.ReadSingle(),
                                tagged = reader.ReadByte() == 1,
                                head = Read(),
                                yaw = reader.ReadSingle(),
                                left = Read(),
                                right = Read(),
                                rays = reader.ReadBytes(MovementRecorder.Rays)
                            };

                        if (keep)
                            Extract(track, examples);
                    }
                }
                catch (Exception e) { status = $"Skipped part of {Path.GetFileName(path)}: {e.Message}"; }
            }
            return examples;
        }

        private static bool Follows(Sample[] track, int later, int earlier)
        {
            float gap = track[later].time - track[earlier].time;
            return gap > 0.04f && gap < 0.25f;
        }

        private static void Extract(Sample[] track, List<Example> examples)
        {
            for (int i = 1; i + Horizon < track.Length; i++)
            {
                Sample now = track[i], last = track[i - 1], next = track[i + 1], goal = track[i + Horizon];
                float ahead = goal.time - now.time;
                if (!Follows(track, i, i - 1) || !Follows(track, i + 1, i) || ahead < 0.6f || ahead > 1.6f)
                    continue;

                Vector3 travel = goal.head - now.head;
                if (travel.magnitude < 1f && travel.y < 0.5f)
                    continue;

                float yaw = new Vector2(travel.x, travel.z).magnitude > 0.5f ? Mathf.Atan2(travel.x, travel.z) * Mathf.Rad2Deg : now.yaw;
                Quaternion toFrame = Quaternion.Euler(0f, -yaw, 0f);
                Vector3 left = toFrame * next.left, right = toFrame * next.right;
                float speed = travel.magnitude / ahead;

                examples.Add(new Example
                {
                    input = Features(yaw, travel.normalized.y, (now.head - last.head) / (now.time - last.time), now.left, now.right, last.left, last.right, now.rays, now.tagged),
                    target = new[] { left.x, left.y, left.z, right.x, right.y, right.z },
                    // Fast movement counts for more, so the model prefers it. Climbing is slow, so it gets its own share.
                    weight = Mathf.Clamp(speed * speed / 36f + Mathf.Max(0f, travel.y / ahead), 0.05f, 2f)
                });
            }
        }

        private static void Train(string folder, string path)
        {
            try
            {
                status = "Loading movement data...";
                List<Example> examples = Load(folder);
                if (examples.Count < 1000)
                {
                    status = $"Not enough movement yet ({examples.Count} moments, needs 1000). Record more.";
                    return;
                }

                Random random = new Random();
                Network network = Network.Load(path) ?? new Network(random);

                DateTime saved = DateTime.UtcNow;
                void Keep()
                {
                    network.Save(path);
                    model = Network.Load(path);
                    saved = DateTime.UtcNow;
                }

                const int batch = 256;
                List<Network> workers = new List<Network>();

                for (int pass = 1; training; pass++)
                {
                    double error = 0;
                    int done = 0;
                    for (; done + batch <= examples.Count && training; done += batch)
                    {
                        for (int i = done; i < done + batch; i++)
                        {
                            int pick = random.Next(i, examples.Count);
                            (examples[i], examples[pick]) = (examples[pick], examples[i]);
                        }

                        int threads = Threads, start = done;
                        while (workers.Count < threads)
                            workers.Add(new Network(network));

                        double[] errors = new double[threads];
                        Parallel.For(0, threads, new ParallelOptions { MaxDegreeOfParallelism = threads }, thread =>
                        {
                            for (int i = start + thread; i < start + batch; i += threads)
                                errors[thread] += workers[thread].Backward(examples[i].input, examples[i].target, examples[i].weight);
                        });

                        for (int thread = 0; thread < threads; thread++)
                        {
                            network.Take(workers[thread]);
                            error += errors[thread];
                        }

                        network.Apply(batch);
                        if ((DateTime.UtcNow - saved).TotalSeconds > 30)
                            Keep();
                    }

                    Keep();
                    if (!training)
                        break;

                    status = $"Pass {pass} over {examples.Count} moments, hands off by {Math.Sqrt(error / done / 2) * 100:F1}cm.";
                }
            }
            catch (Exception e) { status = $"Failed: {e.Message}"; }
        }
        #endregion

        #region Driving
        /// <summary>Turns a head position and a wanted direction into hand positions, one set per player driven.</summary>
        public class Driver
        {
            private Vector3 left, right, lastLeft, lastRight, nextLeft, nextRight, lastHead;
            private float lastUpdate = -1f;
            private readonly byte[] rays = new byte[MovementRecorder.Rays];

            public bool Step(Vector3 head, Vector3 look, bool tagged, Vector3 currentLeft, Vector3 currentRight, out Vector3 leftHand, out Vector3 rightHand)
            {
                leftHand = currentLeft;
                rightHand = currentRight;

                model ??= Network.Load(ModelPath);
                if (model == null)
                    return false;

                if (lastUpdate < 0f || Time.time - lastUpdate > 0.3f)
                {
                    left = lastLeft = nextLeft = currentLeft;
                    right = lastRight = nextRight = currentRight;
                    lastHead = head;
                    lastUpdate = Time.time - MovementRecorder.Interval;
                }

                float since = Time.time - lastUpdate;
                if (since >= MovementRecorder.Interval)
                {
                    lastLeft = left;
                    lastRight = right;
                    left = nextLeft;
                    right = nextRight;

                    float yaw = Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg;
                    MovementRecorder.Sense(head, head + left, head + right, rays);
                    float[] output = model.Forward(Features(yaw, look.normalized.y, (head - lastHead) / since, left, right, lastLeft, lastRight, rays, tagged));

                    Quaternion fromFrame = Quaternion.Euler(0f, yaw, 0f);
                    nextLeft = fromFrame * Vector3.ClampMagnitude(new Vector3(output[0], output[1], output[2]), 1f);
                    nextRight = fromFrame * Vector3.ClampMagnitude(new Vector3(output[3], output[4], output[5]), 1f);

                    lastHead = head;
                    lastUpdate = Time.time;
                    since = 0f;
                }

                leftHand = Vector3.Lerp(left, nextLeft, since / MovementRecorder.Interval);
                rightHand = Vector3.Lerp(right, nextRight, since / MovementRecorder.Interval);
                return true;
            }
        }

        private static Driver own = new Driver();
        private static Driver puppet;

        public static void Assist()
        {
            if (!rightPrimary)
                return;

            GTPlayer player = GTPlayer.Instance;
            Vector3 head = player.headCollider.transform.position;

            if (!own.Step(head, player.headCollider.transform.forward, VRRig.LocalRig.IsTagged(),
                    player.leftHand.GetCurrentHandPosition() - head, player.rightHand.GetCurrentHandPosition() - head,
                    out Vector3 left, out Vector3 right))
            {
                Notifications.SendLive("Training", $"{"TRAINING".FormatTag("grey")} Train the model first.");
                return;
            }

            Move(player, player.leftHand, head + left);
            Move(player, player.rightHand, head + right);
        }

        private static void Move(GTPlayer player, GTPlayer.HandState hand, Vector3 target)
        {
            Transform controller = hand.controllerTransform;
            controller.position = target - controller.rotation * hand.handOffset * player.scale;
        }

        public static void SpawnDummy()
        {
            MovementDummy.Spawn();
            MovementDummy dummy = MovementDummy.instance;
            puppet = new Driver();

            MovementDummy.Pose start = dummy.source();
            Vector3 left = start.leftHand, right = start.rightHand;

            // It runs where you look, and keeps its own head height
            dummy.source = () =>
            {
                Transform view = GTPlayer.Instance.headCollider.transform;
                puppet.Step(dummy.HeadPosition, view.forward, false, left, right, out left, out right);
                Quaternion facing = Quaternion.Euler(0f, view.eulerAngles.y, 0f);

                return new MovementDummy.Pose
                {
                    headLocal = new Vector3(0f, start.headLocal.y, 0f),
                    rootRotation = Quaternion.identity,
                    headRotation = facing,
                    leftHand = left,
                    rightHand = right,
                    leftForward = facing * Vector3.forward,
                    rightForward = facing * Vector3.forward
                };
            };
        }
        #endregion
    }
}
