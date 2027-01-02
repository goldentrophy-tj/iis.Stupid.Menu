/*
 * ii's Stupid Menu  Modules/Classes/Camera/VideoFile.cs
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
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using iiMenu.Core;
using iiMenu.Libraries.Core;
using Unity.Collections;

namespace iiMenu.Modules.Classes.Cameras
{
    /// <summary>A running ffmpeg that gets raw pictures on its own thread.</summary>
    public sealed class VideoFile
    {
        private readonly Process process;
        private readonly Thread thread;
        private readonly StringBuilder log = new StringBuilder();
        private readonly BlockingCollection<NativeArray<byte>> waiting = new BlockingCollection<NativeArray<byte>>();
        private volatile bool stopped;
        private volatile int written;
        private volatile string error;

        /// <summary>Pictures that are written and can be filled again.</summary>
        public readonly ConcurrentQueue<NativeArray<byte>> Free = new ConcurrentQueue<NativeArray<byte>>();
        public int Written => written;
        /// <summary>What went wrong, or null.</summary>
        public string Error => error;
        public bool Ended { get; private set; }

        public VideoFile(string ffmpeg, string arguments)
        {
            process = Launch(ffmpeg, arguments, true, log);
            thread = new Thread(Write) { IsBackground = true, Name = "iiMenu_VideoFile", Priority = ThreadPriority.BelowNormal };
            thread.Start();
        }

        public void Add(NativeArray<byte> picture) => waiting.Add(picture);

        /// <summary>No more pictures come. Ended turns true once the file is complete.</summary>
        public void Finish() => waiting.CompleteAdding();

        /// <summary>Ends ffmpeg now. True when its thread no longer uses any picture.</summary>
        public bool Stop()
        {
            stopped = true;
            if (!waiting.IsAddingCompleted) waiting.CompleteAdding();
            Kill(process);
            return thread.Join(5000);
        }

        private void Write()
        {
            try
            {
                System.IO.Stream stream = process.StandardInput.BaseStream;
                byte[] part = new byte[1 << 20];
                foreach (NativeArray<byte> picture in waiting.GetConsumingEnumerable())
                {
                    for (int at = 0; at < picture.Length && !stopped; at += part.Length)
                    {
                        int count = Math.Min(part.Length, picture.Length - at);
                        NativeArray<byte>.Copy(picture, at, part, 0, count);
                        stream.Write(part, 0, count);
                    }
                    if (stopped) return;
                    written++;
                    Free.Enqueue(picture);
                }
                stream.Close();

                if (!process.WaitForExit(120000)) throw new TimeoutException("ffmpeg did not finish");
                if (process.ExitCode != 0) throw new IOException($"ffmpeg stopped with {process.ExitCode}");
            }
            catch (Exception exception)
            {
                if (!stopped) error = $"{exception.Message}\n{Tail(log)}";
            }
            finally
            {
                Kill(process);
                process.Dispose();
                Ended = true;
            }
        }

        private static string Tail(StringBuilder log)
        {
            lock (log) return log.ToString(Math.Max(0, log.Length - 1500), Math.Min(log.Length, 1500)).Trim();
        }

        private static void Kill(Process process)
        {
            try { if (!process.HasExited) process.Kill(); }
            catch (Exception exception) { Logs.Debug(exception); }
        }

        /// <summary>One argument, written so that Windows programs read back exactly this text.</summary>
        public static string Quote(string text)
        {
            StringBuilder result = new StringBuilder("\"");
            int slashes = 0;
            foreach (char letter in text)
            {
                if (letter == '\\')
                {
                    slashes++;
                    continue;
                }
                result.Append('\\', letter == '"' ? slashes * 2 + 1 : slashes).Append(letter);
                slashes = 0;
            }
            return result.Append('\\', slashes * 2).Append('"').ToString();
        }

        private static Process Launch(string ffmpeg, string arguments, bool input, StringBuilder log)
        {
            Process process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = ffmpeg,
                    Arguments = "-hide_banner -nostdin -loglevel error " + arguments,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardInput = input,
                    RedirectStandardError = true
                }
            };
            process.ErrorDataReceived += (sender, line) =>
            {
                if (line.Data == null) return;
                lock (log) if (log.Length < 100000) log.AppendLine(line.Data);
            };
            process.Start();
            Files.CloseWithGame(process);
            try { process.PriorityClass = ProcessPriorityClass.BelowNormal; }
            catch (Exception exception) { Logs.Debug(exception); }
            process.BeginErrorReadLine();
            return process;
        }

        /// <summary>Runs ffmpeg until it is done. Gives null, or what went wrong.</summary>
        public static string Run(string ffmpeg, string arguments, int seconds, CancellationToken cancel)
        {
            StringBuilder log = new StringBuilder();
            using Process process = Launch(ffmpeg, arguments, false, log);
            Stopwatch time = Stopwatch.StartNew();
            while (!process.WaitForExit(50))
            {
                if (!cancel.IsCancellationRequested && time.Elapsed.TotalSeconds < seconds) continue;
                Kill(process);
                process.WaitForExit(2000);
                return cancel.IsCancellationRequested ? "Cancelled" : "ffmpeg took too long";
            }
            return process.ExitCode == 0 ? null : $"ffmpeg stopped with {process.ExitCode}\n{Tail(log)}";
        }

        // Lower is better, for every encoder. From small to best.
        private static readonly int[] levels = { 28, 21, 16 };

        private static string Settings(string encoder, int quality)
        {
            int level = levels[quality];
            return encoder switch
            {
                "h264_nvenc" => $"-c:v h264_nvenc -preset p4 -rc vbr -cq {level} -b:v 0",
                "h264_amf" => $"-c:v h264_amf -quality balanced -rc cqp -qp_i {level} -qp_p {level} -qp_b {level}",
                // What Windows itself offers. It also works with a driver that is too old for h264_nvenc.
                "h264_mf" => $"-c:v h264_mf -hw_encoding 1 -rate_control quality -quality {60 + quality * 15}",
                "h264_qsv" => $"-c:v h264_qsv -global_quality {level}",
                _ => $"-c:v libx264 -preset veryfast -crf {level}"
            };
        }

        /// <summary>The settings of the first encoder that works for this size and frame rate. The graphics card comes first.</summary>
        public static string FindEncoder(string ffmpeg, int width, int height, int fps, int quality, bool hardware, CancellationToken cancel)
        {
            if (hardware)
            {
                foreach (string encoder in new[] { "h264_nvenc", "h264_amf", "h264_qsv", "h264_mf" })
                {
                    string settings = Settings(encoder, quality);
                    if (Run(ffmpeg, $"-f lavfi -i color=black:s={width}x{height}:r={fps} -frames:v 5 -pix_fmt nv12 {settings} -f null -", 15, cancel) == null)
                        return settings;
                    if (cancel.IsCancellationRequested) break;
                }
            }
            return Settings("libx264", quality);
        }

        /// <summary>Unity hands over its pictures bottom row first.</summary>
        private static string Input(int width, int height, int fps) =>
            $"-f rawvideo -pix_fmt rgb0 -s {width}x{height} -framerate {fps} -i pipe:0 -an";

        // In fragments, so the part before a crash can still be played
        public static string VideoArguments(int width, int height, int fps, string encoder, string path) =>
            $"{Input(width, height, fps)} -vf vflip,scale=trunc(iw/2)*2:trunc(ih/2)*2:out_color_matrix=bt709:out_range=tv,format=nv12 {encoder} -g {fps * 2} " +
            $"-color_range tv -colorspace bt709 -color_primaries bt709 -color_trc bt709 " +
            // Windows' own encoder leaves these out
            $"-bsf:v h264_metadata=video_full_range_flag=0:colour_primaries=1:transfer_characteristics=1:matrix_coefficients=1 -movflags frag_keyframe+empty_moov -f mp4 -n {Quote(path)}";

        public static string PictureArguments(int width, int height, int fps, string folder) =>
            $"{Input(width, height, fps)} -vf vflip,format=rgb24 -c:v png -compression_level 3 -start_number 0 -n {Quote(Path.Combine(folder, "frame_").Replace("%", "%%") + "%06d.png")}";

        /// <summary>Puts the sound under the finished video without encoding the video again. Sound can be null.</summary>
        public static string JoinArguments(string video, string sound, string path) =>
            $"-i {Quote(video)} {(sound == null ? "" : $"-i {Quote(sound)} -map 0:v -map 1:a -c:a aac -b:a 192k ")}-c:v copy -movflags +faststart -f mp4 -n {Quote(path)}";

        /// <summary>A path nothing has yet.</summary>
        public static string Unused(string path)
        {
            string folder = Path.GetDirectoryName(path), name = Path.GetFileNameWithoutExtension(path), ending = Path.GetExtension(path);
            for (int i = 2; File.Exists(path) || Directory.Exists(path); i++)
                path = Path.Combine(folder, $"{name} ({i}){ending}");
            return path;
        }
    }
}
