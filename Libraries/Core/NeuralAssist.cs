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
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using UnityEngine;
using static iiMenu.Libraries.Controls.Controllers;
using Random = System.Random;
using Vector4 = System.Numerics.Vector4;

namespace iiMenu.Libraries.Core
{
    /// <summary>
    /// A small network that predicts where players put their hands next, given where they end up heading.
    /// Everything is measured in the frame of that heading, so it works facing any way on any map.
    /// </summary>
    public static unsafe class NeuralAssist
    {
        // goal height, velocity, hands, hand movement, surfaces, tagged
        private const int Inputs = 1 + 3 + 6 + 6 + MovementRecorder.Probes * MovementRecorder.ProbeSize + 1;
        private const int Outputs = 6;
        private const int Horizon = 10;
        private static readonly int[] Layers = { Inputs, 128, 128, Outputs };

        private static string ModelPath => $"{PluginInfo.BaseDirectory}/NeuralAssist.model";

        private static void Features(float* input, float yaw, float goalY, Vector3 velocity, Vector3 left, Vector3 right, Vector3 lastLeft, Vector3 lastRight, byte* rays, bool tagged)
        {
            float sin = Mathf.Sin(yaw * Mathf.Deg2Rad), cos = Mathf.Cos(yaw * Mathf.Deg2Rad);
            float turn = Mathf.Repeat(yaw, 360f) / 360f;
            *input++ = goalY;

            void Add(float x, float y, float z, float scale)
            {
                input[0] = (x * cos - z * sin) * scale;
                input[1] = y * scale;
                input[2] = (x * sin + z * cos) * scale;
                input += 3;
            }

            Add(velocity.x, velocity.y, velocity.z, 1f / 8f);
            Add(left.x, left.y, left.z, 1f);
            Add(right.x, right.y, right.z, 1f);
            Add(left.x - lastLeft.x, left.y - lastLeft.y, left.z - lastLeft.z, 3f);
            Add(right.x - lastRight.x, right.y - lastRight.y, right.z - lastRight.z, 3f);

            void Probe(int first, int second, float blend)
            {
                byte* a = rays + first * MovementRecorder.ProbeSize, b = rays + second * MovementRecorder.ProbeSize;
                float keep = 1f - blend;
                *input++ = (a[0] * keep + b[0] * blend) * (1f / 255f);
                Add(a[1] * keep + b[1] * blend - 128f, a[2] * keep + b[2] * blend - 128f, a[3] * keep + b[3] * blend - 128f, 1f / 127f);
                *input++ = (a[4] * keep + b[4] * blend) * (1f / 255f);
            }

            int probe = 0;
            void Around(int rings, int count)
            {
                // Rings are turned to the heading by blending the two nearest directions
                int low = (int)(turn * count);
                float blend = turn * count - low;
                for (int ring = 0; ring < rings; ring++, probe += count)
                    for (int i = 0; i < count; i++)
                        Probe(probe + (low + i) % count, probe + (low + i + 1) % count, blend);

                Probe(probe, probe, 0f);
                Probe(probe + 1, probe + 1, 0f);
                probe += 2;
            }

            Around(3, MovementRecorder.Azimuths);
            Around(1, MovementRecorder.HandAzimuths);
            Around(1, MovementRecorder.HandAzimuths);

            input[0] = tagged ? 1f : 0f;
            input[1] = 1f;
        }

        #region Network
        // Only System.Numerics.Vector4 is fast in Unity's Mono. Vector<T> is slower there than plain floats, and a Vector4
        // kept in a local goes through the stack, which is why the kernels are long expressions.
        //
        // Weights are stored in panels of 16 outputs, one row of 16 per input. The bias is one more input that is always 1,
        // and inputs are padded to a multiple of 4. Every row of values or errors is RowSize floats wide.
        private const int RowSize = 384;
        private const int RowBytes = RowSize * sizeof(float);
        private const int Panel = 16;
        private static readonly int Last = Layers.Length - 1;
        private static readonly int WeightCount = Start(Last);
        private static readonly int SavedCount = Enumerable.Range(0, Last).Sum(layer => (Layers[layer] + 1) * Layers[layer + 1]);

        private static int Depth(int layer) =>
            Layers[layer] / 4 * 4 + 4;

        private static int Panels(int layer) =>
            (Layers[layer + 1] + Panel - 1) / Panel;

        private static int Start(int layer)
        {
            int start = 0;
            for (int i = 0; i < layer; i++)
                start += Depth(i) * Panels(i) * Panel;
            return start;
        }

        // A saved model has the weights of each output in a row, with its bias at the end
        private static void Convert(float* saved, float[] weights, bool saving)
        {
            for (int layer = 0; layer < Last; layer++)
            {
                int start = Start(layer), depth = Depth(layer), inputs = Layers[layer], outputs = Layers[layer + 1];
                for (int o = 0; o < outputs; o++)
                {
                    int at = start + o / Panel * depth * Panel + o % Panel;
                    for (int i = 0; i <= inputs; i++, at += Panel, saved++)
                        if (saving)
                            *saved = weights[at];
                        else
                            weights[at] = *saved;
                }
            }
        }

        private static float[] NewModel(Random random)
        {
            float[] weights = new float[WeightCount], saved = new float[SavedCount];
            int index = 0;
            for (int layer = 0; layer < Last; layer++)
            {
                float range = (float)Math.Sqrt(6.0 / (Layers[layer] + Layers[layer + 1]));
                for (int i = 0; i < (Layers[layer] + 1) * Layers[layer + 1]; i++)
                    saved[index++] = ((float)random.NextDouble() * 2f - 1f) * range;
            }

            fixed (float* data = saved)
                Convert(data, weights, false);
            return weights;
        }

        private static float[] LoadModel(string path)
        {
            if (!File.Exists(path))
                return null;

            byte[] bytes = File.ReadAllBytes(path);
            if (bytes.Length != (SavedCount + 1) * sizeof(float) || BitConverter.ToInt32(bytes, 0) != Inputs)
                return null;

            float[] weights = new float[WeightCount];
            fixed (byte* data = bytes)
                Convert((float*)data + 1, weights, false);
            return weights;
        }

        private static void Save(string path, float[] weights)
        {
            byte[] bytes = new byte[(SavedCount + 1) * sizeof(float)];
            fixed (byte* data = bytes)
            {
                *(int*)data = Inputs;
                Convert((float*)data + 1, weights, true);
            }

            // Written beside the model and swapped in, so a crash part way never leaves half a model
            string temporary = path + ".tmp";
            File.WriteAllBytes(temporary, bytes);

            if (File.Exists(path))
                File.Replace(temporary, path, null);
            else
                File.Move(temporary, path);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static Vector4 At(void* data, int offset) =>
            *(Vector4*)((byte*)data + offset);

        // One panel of outputs for one sample
        private static void Multiply(float* x, byte* w, byte* y, int depth)
        {
            *(Vector4*)y = *(Vector4*)(y + 16) = *(Vector4*)(y + 32) = *(Vector4*)(y + 48) = default;
            for (float* end = x + depth; x < end; x += 4, w += 256)
            {
                Vector4 a = new Vector4(x[0]), b = new Vector4(x[1]), c = new Vector4(x[2]), d = new Vector4(x[3]);
                *(Vector4*)y = At(y, 0) + At(w, 0) * a + At(w, 64) * b + At(w, 128) * c + At(w, 192) * d;
                *(Vector4*)(y + 16) = At(y, 16) + At(w, 16) * a + At(w, 80) * b + At(w, 144) * c + At(w, 208) * d;
                *(Vector4*)(y + 32) = At(y, 32) + At(w, 32) * a + At(w, 96) * b + At(w, 160) * c + At(w, 224) * d;
                *(Vector4*)(y + 48) = At(y, 48) + At(w, 48) * a + At(w, 112) * b + At(w, 176) * c + At(w, 240) * d;
            }
        }

        // Adds what four samples say about one panel of weights
        private static void Collect(byte* x, byte* g, byte* e, int depth)
        {
            for (byte* end = x + depth * sizeof(float); x < end; x += sizeof(float), g += 64)
            {
                Vector4 a = new Vector4(*(float*)x), b = new Vector4(*(float*)(x + RowBytes)), c = new Vector4(*(float*)(x + 2 * RowBytes)), d = new Vector4(*(float*)(x + 3 * RowBytes));
                *(Vector4*)g = At(g, 0) + At(e, 0) * a + At(e, RowBytes) * b + At(e, 2 * RowBytes) * c + At(e, 3 * RowBytes) * d;
                *(Vector4*)(g + 16) = At(g, 16) + At(e, 16) * a + At(e, RowBytes + 16) * b + At(e, 2 * RowBytes + 16) * c + At(e, 3 * RowBytes + 16) * d;
                *(Vector4*)(g + 32) = At(g, 32) + At(e, 32) * a + At(e, RowBytes + 32) * b + At(e, 2 * RowBytes + 32) * c + At(e, 3 * RowBytes + 32) * d;
                *(Vector4*)(g + 48) = At(g, 48) + At(e, 48) * a + At(e, RowBytes + 48) * b + At(e, 2 * RowBytes + 48) * c + At(e, 3 * RowBytes + 48) * d;
            }
        }

        // Passes one panel of errors back to the inputs, leaving four parts per input to add up
        private static void Return(byte* e, byte* w, byte* parts, int depth)
        {
            for (byte* end = w + depth * 64; w < end; w += 256, parts += 64)
            {
                *(Vector4*)parts = At(parts, 0) + At(w, 0) * At(e, 0) + At(w, 16) * At(e, 16) + At(w, 32) * At(e, 32) + At(w, 48) * At(e, 48);
                *(Vector4*)(parts + 16) = At(parts, 16) + At(w, 64) * At(e, 0) + At(w, 80) * At(e, 16) + At(w, 96) * At(e, 32) + At(w, 112) * At(e, 48);
                *(Vector4*)(parts + 32) = At(parts, 32) + At(w, 128) * At(e, 0) + At(w, 144) * At(e, 16) + At(w, 160) * At(e, 32) + At(w, 176) * At(e, 48);
                *(Vector4*)(parts + 48) = At(parts, 48) + At(w, 192) * At(e, 0) + At(w, 208) * At(e, 16) + At(w, 224) * At(e, 32) + At(w, 240) * At(e, 48);
            }
        }

        // Values hold the input rows, then the rows of each layer. The output is in the last ones.
        private static void Forward(float* weights, float* values, int rows)
        {
            Vector4 leak = new Vector4(0.05f);
            for (int layer = 0; layer < Last; layer++)
            {
                float* x = values + layer * rows * RowSize, y = x + rows * RowSize;
                int depth = Depth(layer), panels = Panels(layer);
                for (int panel = 0; panel < panels; panel++, weights += depth * Panel)
                    for (int row = 0; row < rows; row++)
                        Multiply(x + row * RowSize, (byte*)weights, (byte*)(y + row * RowSize + panel * Panel), depth);

                if (layer == Last - 1)
                    return;

                for (int row = 0; row < rows; row++, y += RowSize)
                {
                    for (int o = 0; o < panels * Panel; o += 4)
                        *(Vector4*)(y + o) = Vector4.Max(*(Vector4*)(y + o), *(Vector4*)(y + o) * leak);
                    *(Vector4*)(y + Layers[layer + 1]) = Vector4.UnitX;
                }
            }
        }

        // Errors are laid out like the values, with the last rows filled in. Rows must be a multiple of four.
        private static void Backward(float* weights, float* gradients, float* values, float* errors, int rows)
        {
            Vector4 steep = new Vector4(1e30f), leak = new Vector4(0.05f), one = Vector4.One;
            Vector4* parts = stackalloc Vector4[RowSize];
            for (int layer = Last - 1; layer >= 0; layer--)
            {
                float* x = values + layer * rows * RowSize, back = errors + layer * rows * RowSize, e = back + rows * RowSize;
                int depth = Depth(layer), panels = Panels(layer), start = Start(layer);
                for (int panel = 0; panel < panels; panel++)
                    for (int row = 0; row < rows; row += 4)
                        Collect((byte*)(x + row * RowSize), (byte*)(gradients + start + panel * depth * Panel), (byte*)(e + row * RowSize + panel * Panel), depth);

                if (layer == 0)
                    return;

                for (int row = 0; row < rows; row++, x += RowSize, back += RowSize, e += RowSize)
                {
                    for (int i = 0; i < depth; i++)
                        parts[i] = default;
                    for (int panel = 0; panel < panels; panel++)
                        Return((byte*)(e + panel * Panel), (byte*)(weights + start + panel * depth * Panel), (byte*)parts, depth);

                    float* part = (float*)parts;
                    for (int i = 0; i < Layers[layer]; i++, part += 4)
                        back[i] = part[0] + part[1] + part[2] + part[3];

                    // Times 1 where the unit was on and 0.05 where it was off
                    for (int i = 0; i < Layers[layer]; i += 4)
                        *(Vector4*)(back + i) = *(Vector4*)(back + i) * Vector4.Min(Vector4.Max(*(Vector4*)(x + i) * steep, leak), one);
                }
            }
        }
        #endregion

        #region Training
        // As the recorder writes them
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct Sample
        {
            public float time;
            public byte tagged;
            public Vector3 head;
            public float yaw;
            public Vector3 left, right;
            public fixed byte rays[MovementRecorder.Rays];
        }

        // One row per example: the input and its bias, then the target and the weight, which fit in the padding.
        // Kept outside the managed heap, which never gives memory back to the game.
        private const int Target = Inputs + 1;
        private const int Weight = Target + Outputs;

        private class Examples
        {
            private const int BlockRows = 4096;
            private readonly List<IntPtr> blocks = new List<IntPtr>();
            public int Count;

            public float* this[int index] => (float*)blocks[index / BlockRows] + index % BlockRows * RowSize;

            public float* Add()
            {
                if (Count == blocks.Count * BlockRows)
                    blocks.Add(Marshal.AllocHGlobal(BlockRows * RowBytes));
                return this[Count++];
            }

            public void Free()
            {
                foreach (IntPtr block in blocks)
                    Marshal.FreeHGlobal(block);
                blocks.Clear();
            }
        }

        public static volatile int Threads = DefaultThreads;
        public static int DefaultThreads => Math.Max(1, Environment.ProcessorCount / 4);

        private static Thread trainer;
        private static volatile bool training;
        private static volatile string status;
        private static string shown;
        private static volatile float[] model;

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

        private static void Load(string folder, Examples examples)
        {
            if (!Directory.Exists(folder))
                return;

            byte[] buffer = new byte[0];
            // shortcut: newest recordings only past 500k moments (about 750MB), stream from disk if more is ever needed
            foreach (string path in Directory.GetFiles(folder, "*.mv2").OrderByDescending(path => path))
            {
                if (examples.Count >= 500000)
                    break;

                try
                {
                    using FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                    using BinaryReader reader = new BinaryReader(stream);

                    while (stream.Position < stream.Length)
                    {
                        bool keep = reader.ReadBoolean();
                        int count = reader.ReadInt32();
                        long size = (long)count * sizeof(Sample);
                        if (size < 0 || size > stream.Length - stream.Position)
                            throw new EndOfStreamException();

                        if (!keep)
                        {
                            stream.Position += size;
                            continue;
                        }

                        if (buffer.Length < size)
                            buffer = new byte[size];
                        for (int done = 0, read; done < size; done += read)
                            if ((read = reader.Read(buffer, done, (int)size - done)) == 0)
                                throw new EndOfStreamException();

                        fixed (byte* track = buffer)
                            Extract((Sample*)track, count, examples);
                    }
                }
                catch (Exception e) { status = $"Skipped part of {Path.GetFileName(path)}: {e.Message}"; }
            }
        }

        private static bool Follows(Sample* track, int later, int earlier)
        {
            float gap = track[later].time - track[earlier].time;
            return gap > 0.04f && gap < 0.25f;
        }

        private static void Extract(Sample* track, int count, Examples examples)
        {
            for (int i = 1; i + Horizon < count; i++)
            {
                Sample* now = track + i, last = now - 1, next = now + 1, goal = now + Horizon;
                float ahead = goal->time - now->time;
                if (!Follows(track, i, i - 1) || !Follows(track, i + 1, i) || ahead < 0.6f || ahead > 1.6f)
                    continue;

                Vector3 travel = goal->head - now->head;
                if (travel.magnitude < 1f && travel.y < 0.5f)
                    continue;

                float yaw = new Vector2(travel.x, travel.z).magnitude > 0.5f ? Mathf.Atan2(travel.x, travel.z) * Mathf.Rad2Deg : now->yaw;
                Quaternion toFrame = Quaternion.Euler(0f, -yaw, 0f);
                float speed = travel.magnitude / ahead;

                float* row = examples.Add();
                Features(row, yaw, travel.normalized.y, (now->head - last->head) / (now->time - last->time), now->left, now->right, last->left, last->right, now->rays, now->tagged == 1);
                *(Vector3*)(row + Target) = toFrame * next->left;
                *(Vector3*)(row + Target + 3) = toFrame * next->right;
                // Fast movement counts for more, so the model prefers it. Climbing is slow, so it gets its own share.
                row[Weight] = Mathf.Clamp(speed * speed / 36f + Mathf.Max(0f, travel.y / ahead), 0.05f, 2f);
            }
        }

        private const int Batch = 256;
        private const int BatchPart = 16;
        private const int WeightPart = 4096;

        /// <summary>Everything one training run works on. Threads take parts of a batch until it is done, then parts of the weights.</summary>
        private class Trainer
        {
            private class Worker
            {
                public readonly float[] gradients = new float[WeightCount];
                public readonly float[] values = new float[BatchPart * (Last + 1) * RowSize];
                public readonly float[] errors = new float[BatchPart * (Last + 1) * RowSize];
                public double error;
            }

            private readonly float[] weights;
            private readonly float[] first = new float[WeightCount];
            private readonly float[] second = new float[WeightCount];
            private readonly Worker[] workers;
            private readonly Examples examples;
            private readonly int[] order;
            private readonly List<Thread> crew = new List<Thread>();
            private Barrier barrier;
            private volatile bool stopping;
            private int start, steps, threads, batchPart, weightPart;

            public Trainer(float[] weights, Examples examples, int[] order)
            {
                this.weights = weights;
                this.examples = examples;
                this.order = order;
                workers = new Worker[Math.Max(Threads, Environment.ProcessorCount)];
            }

            public void Begin(int count)
            {
                threads = count;
                stopping = false;
                barrier = new Barrier(threads);
                for (int thread = 0; thread < threads; thread++)
                    workers[thread] ??= new Worker();

                for (int thread = 1; thread < threads; thread++)
                {
                    int index = thread;
                    Thread worker = new Thread(() => Work(index)) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal };
                    crew.Add(worker);
                    worker.Start();
                }
            }

            public void End()
            {
                stopping = true;
                barrier.SignalAndWait();
                foreach (Thread worker in crew)
                    worker.Join();
                crew.Clear();
                barrier.Dispose();
            }

            // Returns the summed squared error of this batch
            public double Run(int from)
            {
                start = from;
                steps++;
                batchPart = weightPart = 0;
                barrier.SignalAndWait();
                Learn(workers[0]);
                barrier.SignalAndWait();
                Apply();
                barrier.SignalAndWait();

                double error = 0;
                for (int thread = 0; thread < threads; thread++)
                    error += workers[thread].error;
                return error;
            }

            private void Work(int thread)
            {
                while (true)
                {
                    barrier.SignalAndWait();
                    if (stopping)
                        return;

                    Learn(workers[thread]);
                    barrier.SignalAndWait();
                    Apply();
                    barrier.SignalAndWait();
                }
            }

            private void Learn(Worker worker)
            {
                const int rows = BatchPart;
                worker.error = 0;
                fixed (float* w = weights, g = worker.gradients, values = worker.values, errors = worker.errors)
                    for (int part; (part = Interlocked.Increment(ref batchPart) - 1) < Batch / rows;)
                    {
                        for (int row = 0; row < rows; row++)
                            Buffer.MemoryCopy(examples[order[start + part * rows + row]], values + row * RowSize, RowBytes, RowBytes);

                        Forward(w, values, rows);

                        for (int row = 0; row < rows; row++)
                        {
                            float* input = values + row * RowSize, output = input + Last * rows * RowSize, error = errors + (Last * rows + row) * RowSize;
                            for (int o = 0; o < Outputs; o++)
                            {
                                float difference = output[o] - input[Target + o];
                                worker.error += difference * difference;
                                error[o] = difference * input[Weight];
                            }
                        }

                        Backward(w, g, values, errors, rows);
                    }
            }

            // Adam
            private void Apply()
            {
                double correction = Math.Sqrt(1.0 - Math.Pow(0.999, steps)) / (1.0 - Math.Pow(0.9, steps));
                Vector4 rate = new Vector4((float)(0.001 * correction)), tiny = new Vector4(1e-8f), share = new Vector4(1f / Batch);
                Vector4 keepFirst = new Vector4(0.9f), addFirst = new Vector4(0.1f), keepSecond = new Vector4(0.999f), addSecond = new Vector4(0.001f);

                fixed (float* w = weights, m = first, v = second, total = workers[0].gradients)
                    for (int from; (from = Interlocked.Add(ref weightPart, WeightPart) - WeightPart) < WeightCount;)
                    {
                        int to = Math.Min(from + WeightPart, WeightCount);
                        for (int other = 1; other < threads; other++)
                            fixed (float* g = workers[other].gradients)
                                for (int i = from; i < to; i += 4)
                                {
                                    *(Vector4*)(total + i) = *(Vector4*)(total + i) + *(Vector4*)(g + i);
                                    *(Vector4*)(g + i) = default;
                                }

                        for (int i = from; i < to; i += 4)
                        {
                            Vector4 gradient = *(Vector4*)(total + i) * share;
                            *(Vector4*)(total + i) = default;
                            *(Vector4*)(m + i) = *(Vector4*)(m + i) * keepFirst + gradient * addFirst;
                            *(Vector4*)(v + i) = *(Vector4*)(v + i) * keepSecond + gradient * gradient * addSecond;
                            *(Vector4*)(w + i) = *(Vector4*)(w + i) - *(Vector4*)(m + i) * rate / (Vector4.SquareRoot(*(Vector4*)(v + i)) + tiny);
                        }
                    }
            }
        }

        private static void Train(string folder, string path)
        {
            Examples examples = new Examples();
            try
            {
                status = "Loading movement data...";
                Load(folder, examples);
                if (examples.Count < 1000)
                {
                    status = $"Not enough movement yet ({examples.Count} moments, needs 1000). Record more.";
                    return;
                }

                Random random = new Random();
                float[] weights = LoadModel(path) ?? NewModel(random);
                int[] order = Enumerable.Range(0, examples.Count).ToArray();
                Trainer trainer = new Trainer(weights, examples, order);

                DateTime saved = DateTime.UtcNow;
                void Keep()
                {
                    Save(path, weights);
                    model = (float[])weights.Clone();
                    saved = DateTime.UtcNow;
                }

                int pass = 1, done = 0;
                double error = 0;
                while (training)
                {
                    int threads = Threads;
                    trainer.Begin(threads);
                    try
                    {
                        while (training && Threads == threads)
                        {
                            for (int i = done; i < done + Batch; i++)
                            {
                                int pick = random.Next(i, order.Length);
                                (order[i], order[pick]) = (order[pick], order[i]);
                            }

                            error += trainer.Run(done);
                            done += Batch;
                            if ((DateTime.UtcNow - saved).TotalSeconds > 30)
                                Keep();

                            if (done + Batch <= order.Length)
                                continue;

                            if (pass == 1)
                                Keep();
                            else
                                model = (float[])weights.Clone();

                            status = $"Pass {pass} over {examples.Count} moments, hands off by {Math.Sqrt(error / done / 2) * 100:F1}cm.";
                            pass++;
                            done = 0;
                            error = 0;
                        }
                    }
                    finally { trainer.End(); }
                }

                Keep();
            }
            catch (Exception e) { status = $"Failed: {e.Message}"; }
            finally { examples.Free(); }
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

                float[] weights = model ??= LoadModel(ModelPath);
                if (weights == null)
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

                    float* values = stackalloc float[(Last + 1) * RowSize];
                    fixed (byte* seen = rays)
                        Features(values, yaw, look.normalized.y, (head - lastHead) / since, left, right, lastLeft, lastRight, seen, tagged);
                    fixed (float* w = weights)
                        Forward(w, values, 1);
                    float* output = values + Last * RowSize;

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
