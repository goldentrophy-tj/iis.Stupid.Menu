/*
 * ii's Stupid Menu  Core/Logs.cs
 * A mod menu for Gorilla Tag with over 2000+ mods
 *
 * Copyright (C) 2026  Goldentrophy Software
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
using System.Runtime.CompilerServices;

namespace iiMenu.Core
{
    public enum Level
    {
        Info,
        Warning,
        Error,
        Debug
    }

    public static class Logs
    {
        private static Action<Level, string> _sink;

        public static void SetLogger(Action<Level, string> sink) => _sink = sink;

        private static void Write(Level level, object log)
        {
            string msg = log?.ToString() ?? string.Empty;

            if (_sink is null)
            {
                UnityEngine.Debug.Log($"[{level}] {msg}");
                return;
            }

            _sink(level, msg);
        }

        public static void Log(object log) => Write(Level.Info, log);

        public static void Log(object log, object[] args) =>
            Write(Level.Info, string.Format(log?.ToString() ?? "", args));

        public static void LogError(object log)
        {
            Backend.Telemetry.RecordError(log?.ToString());
            Write(Level.Error, log);
        }

        public static void LogError(object log, object[] args)
        {
            Backend.Telemetry.RecordError(log?.ToString());
            Write(Level.Error, string.Format(log?.ToString() ?? "", args));
        }

        public static void LogWarning(object log) => Write(Level.Warning, log);

        public static void LogWarning(object log, object[] args) =>
            Write(Level.Warning, string.Format(log?.ToString() ?? "", args));

        private static readonly Dictionary<object, int> repeatCounts = new Dictionary<object, int>();

        /// <summary>
        /// Returns true on the 1st, 10th, 100th... call for a key, so repeating errors do not flood the log.
        /// </summary>
        public static bool ShouldLogRepeated(object key, out int count)
        {
            lock (repeatCounts)
            {
                repeatCounts.TryGetValue(key, out count);
                repeatCounts[key] = ++count;
            }

            return count == 1 || IsPowerOfTen(count);
        }

        /// <summary>
        /// Records an exception that was deliberately swallowed. Each call site logs on its
        /// 1st, 10th, 100th... occurrence so a catch that fires every frame cannot flood the log.
        /// </summary>
        public static void Debug(Exception exception, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        {
            Backend.Telemetry.RecordError(exception, file, line);

            if (!ShouldLogRepeated((file, line), out int count))
                return;

            LogDebug($"Swallowed {exception.GetType().Name} at {Path.GetFileName(file)}:{line} (x{count}): {exception.Message}\n{exception.StackTrace}");
        }

        private static bool IsPowerOfTen(int value)
        {
            while (value >= 10 && value % 10 == 0)
                value /= 10;

            return value == 1;
        }

        public static void LogDebug(object log) => Write(Level.Debug, log);

        public static void LogDebug(object log, object[] args) =>
            Write(Level.Debug, string.Format(log?.ToString() ?? "", args));
    }
}
