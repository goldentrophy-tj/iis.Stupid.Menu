/*
 * ii's Stupid Menu  Libraries/Audio/LocalSpeech.cs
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
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace iiMenu.Libraries.Audio
{
    /// <summary>
    /// Records the default microphone and turns each thing said into text with QuickVosk.
    /// Recording goes through Windows, because Unity's recorder would take the microphone away from voice chat.
    /// </summary>
    public sealed class LocalSpeech : IDisposable
    {
        private const int SampleRate = 16000;
        private const int BufferSamples = SampleRate / 10;
        private const int BufferCount = 20;
        private const float MinLevel = 0.012f;
        private const int PreRoll = SampleRate * 3 / 10;
        private const int EndSilence = SampleRate;
        private const int MaxSamples = SampleRate * 15;
        private const int PartialStep = SampleRate * 3 / 10;
        private const int DoneFlag = 1;

        [StructLayout(LayoutKind.Sequential)]
        private struct WaveFormat
        {
            public short FormatTag;
            public short Channels;
            public int SamplesPerSecond;
            public int BytesPerSecond;
            public short BlockAlign;
            public short BitsPerSample;
            public short Size;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WaveHeader
        {
            public IntPtr Data;
            public int BufferLength;
            public int BytesRecorded;
            public IntPtr User;
            public int Flags;
            public int Loops;
            public IntPtr Next;
            public IntPtr Reserved;
        }

        [DllImport("winmm.dll")]
        private static extern int waveInOpen(out IntPtr handle, int device, ref WaveFormat format, IntPtr callback, IntPtr instance, int flags);

        [DllImport("winmm.dll")]
        private static extern int waveInPrepareHeader(IntPtr handle, IntPtr header, int size);

        [DllImport("winmm.dll")]
        private static extern int waveInUnprepareHeader(IntPtr handle, IntPtr header, int size);

        [DllImport("winmm.dll")]
        private static extern int waveInAddBuffer(IntPtr handle, IntPtr header, int size);

        [DllImport("winmm.dll")]
        private static extern int waveInStart(IntPtr handle);

        [DllImport("winmm.dll")]
        private static extern int waveInReset(IntPtr handle);

        [DllImport("winmm.dll")]
        private static extern int waveInClose(IntPtr handle);

        private static readonly int HeaderSize = Marshal.SizeOf<WaveHeader>();
        private static readonly int FlagsOffset = (int)Marshal.OffsetOf<WaveHeader>(nameof(WaveHeader.Flags));

        private readonly Func<float[], int, Task<string>> transcribe;
        private readonly IntPtr[] headers = new IntPtr[BufferCount];
        private readonly List<float> samples = new List<float>();
        private IntPtr handle;
        private int next;
        private bool speaking;
        private int silence;
        private int sentLength;
        private Task<string> partial;
        private Task<string> final;
        private bool finishing;

        /// <summary>Takes the samples instead of turning them into text.</summary>
        public Action<short[]> Listen;

        public LocalSpeech(Func<float[], int, Task<string>> transcribe)
        {
            this.transcribe = transcribe;

            WaveFormat format = new WaveFormat
            {
                FormatTag = 1,
                Channels = 1,
                SamplesPerSecond = SampleRate,
                BytesPerSecond = SampleRate * 2,
                BlockAlign = 2,
                BitsPerSample = 16
            };

            int result = waveInOpen(out handle, -1, ref format, IntPtr.Zero, IntPtr.Zero, 0);
            if (result != 0)
                throw new InvalidOperationException($"The microphone could not be opened (error {result})");

            for (int i = 0; i < BufferCount; i++)
            {
                headers[i] = Marshal.AllocHGlobal(HeaderSize);
                Marshal.StructureToPtr(new WaveHeader { Data = Marshal.AllocHGlobal(BufferSamples * 2), BufferLength = BufferSamples * 2 }, headers[i], false);
                waveInPrepareHeader(handle, headers[i], HeaderSize);
                waveInAddBuffer(handle, headers[i], HeaderSize);
            }

            waveInStart(handle);
        }

        public void Poll(Action<string> onPartial, Action<string> onFinal)
        {
            for (int i = 0; i < BufferCount; i++)
            {
                if ((Marshal.ReadInt32(headers[next], FlagsOffset) & DoneFlag) == 0)
                    break;

                WaveHeader header = Marshal.PtrToStructure<WaveHeader>(headers[next]);
                short[] chunk = new short[header.BytesRecorded / 2];
                Marshal.Copy(header.Data, chunk, 0, chunk.Length);
                waveInAddBuffer(handle, headers[next], HeaderSize);
                next = (next + 1) % BufferCount;

                if (Listen != null)
                    Listen(chunk);
                else
                    Hear(chunk);
            }

            if (partial != null && partial.IsCompleted)
            {
                string text = partial.Status == TaskStatus.RanToCompletion ? partial.Result : null;
                partial = null;
                if (speaking && !string.IsNullOrEmpty(text))
                    onPartial(text);
            }

            if (final != null && final.IsCompleted)
            {
                string text = final.Status == TaskStatus.RanToCompletion ? final.Result : null;
                final = null;
                if (!string.IsNullOrEmpty(text))
                    onFinal(text);
            }

            if (finishing && speaking && final == null)
                SendFinal();

            if (speaking && partial == null && final == null && samples.Count - sentLength >= PartialStep)
            {
                sentLength = samples.Count;
                partial = transcribe(samples.ToArray(), SampleRate);
            }
        }

        private void Hear(short[] chunk)
        {
            if (chunk.Length == 0)
                return;

            float energy = 0f;
            foreach (short sample in chunk)
            {
                float value = sample / 32768f;
                samples.Add(value);
                energy += value * value;
            }

            bool loud = Math.Sqrt(energy / chunk.Length) >= MinLevel;
            silence = loud ? 0 : silence + chunk.Length;

            if (!speaking)
            {
                if (loud)
                    speaking = true;
                else if (samples.Count > PreRoll)
                    samples.RemoveRange(0, samples.Count - PreRoll);

                return;
            }

            if (final != null || silence < EndSilence && samples.Count < MaxSamples)
                return;

            SendFinal();
        }

        private void SendFinal()
        {
            final = transcribe(samples.ToArray(), SampleRate);
            samples.Clear();
            speaking = false;
            sentLength = 0;
        }

        /// <summary>Stops recording. Poll still has to run until everything said so far is text.</summary>
        public void Finish()
        {
            finishing = true;
            waveInReset(handle);
        }

        public bool Finished => finishing && !speaking && final == null;

        public void Dispose()
        {
            if (handle == IntPtr.Zero)
                return;

            waveInReset(handle);
            foreach (IntPtr pointer in headers)
            {
                waveInUnprepareHeader(handle, pointer, HeaderSize);
                Marshal.FreeHGlobal(Marshal.PtrToStructure<WaveHeader>(pointer).Data);
                Marshal.FreeHGlobal(pointer);
            }

            waveInClose(handle);
            handle = IntPtr.Zero;
        }
    }
}
