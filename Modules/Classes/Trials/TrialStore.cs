/*
 * ii's Stupid Menu  Modules/Classes/Trials/TrialStore.cs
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
using System.Linq;
using iiMenu.Core;
using iiMenu.Libraries.Core;
using Valve.Newtonsoft.Json;

namespace iiMenu.Modules.Classes.Trials
{
    public sealed class TrialTime
    {
        public int milliseconds;
        public string date;
        public List<int> splits = new List<int>();
    }

    public sealed class TrialRecord
    {
        public string name;
        public List<TrialTime> clean = new List<TrialTime>();
        public List<TrialTime> modded = new List<TrialTime>();

        public TrialTime Best(bool withMods) => (withMods ? modded : clean).FirstOrDefault();
    }

    /// <summary>The files: your courses, your best times and your ghosts. A broken file is skipped or put aside, never thrown over.</summary>
    public static class TrialStore
    {
        private const int LargestCourse = 256 * 1024, KeptTimes = 5;

        public sealed class CourseList
        {
            public List<Trial> trials;
        }

        public static string Folder = $"{PluginInfo.BaseDirectory}/Trials";
        private static string Data => $"{Folder}/Data";
        private static string TimesFile => $"{Data}/Times.json";
        private static string CoursesFile => $"{Data}/Courses.json";
        private static string SharedFolder => $"{Folder}/Shared Ghosts";

        private static Dictionary<string, TrialRecord> records;
        // The file could not be read and not be copied either, so this session does not write over it
        private static bool keepTimesFile;

        #region Courses

        /// <summary>Courses from text, with what is wrong with the ones left out.</summary>
        public static List<Trial> Read(string json, List<string> problems)
        {
            List<Trial> read;
            try
            {
                if (json == null || json.Length > LargestCourse * 4)
                    throw new InvalidDataException("It is too big.");
                json = json.Trim();
                read = json.Contains("\"trials\"") ? JsonConvert.DeserializeObject<CourseList>(json)?.trials : new List<Trial> { JsonConvert.DeserializeObject<Trial>(json) };
            }
            catch (Exception exception)
            {
                Logs.LogWarning($"Could not read a trial: {exception.Message}");
                problems.Add("it is not a trial file");
                return new List<Trial>();
            }

            List<Trial> good = new List<Trial>();
            foreach (Trial trial in read ?? new List<Trial>())
            {
                string problem = Trial.Check(trial);
                if (problem == null)
                    good.Add(trial);
                else
                    problems.Add(problem);
            }
            return good;
        }

        public static string Write(Trial trial) => JsonConvert.SerializeObject(trial, Formatting.Indented);

        /// <summary>Your own courses by file name.</summary>
        public static List<(string file, Trial trial)> Own(List<string> problems)
        {
            List<(string, Trial)> own = new List<(string, Trial)>();
            try
            {
                if (!Directory.Exists(Folder))
                    return own;
                foreach (string path in Directory.GetFiles(Folder, "*.json").OrderBy(path => path, StringComparer.OrdinalIgnoreCase).Take(500))
                {
                    List<string> wrong = new List<string>();
                    string json = null;
                    try
                    {
                        if (new FileInfo(path).Length > LargestCourse)
                            wrong.Add("it is too big");
                        else
                            json = File.ReadAllText(path);
                    }
                    catch (Exception exception) { wrong.Add(exception.Message); }

                    if (json != null)
                        foreach (Trial trial in Read(json, wrong))
                            own.Add((path, trial));
                    problems.AddRange(wrong.Select(problem => $"{Path.GetFileName(path)}: {problem}"));
                }
            }
            catch (Exception exception) { Logs.LogError($"Could not list the trials: {exception.Message}"); }
            return own;
        }

        public static string PathOf(string name) => $"{Folder}/{Files.SanitizeFileName(name)}.json";

        public static bool Save(Trial trial) => WriteSafely(PathOf(trial.name), path => File.WriteAllText(path, Write(trial)));

        public static List<Trial> BuiltIn()
        {
            try { return File.Exists(CoursesFile) ? Read(File.ReadAllText(CoursesFile), new List<string>()) : new List<Trial>(); }
            catch (Exception exception)
            {
                Logs.LogError($"Could not read the trials: {exception.Message}");
                return new List<Trial>();
            }
        }

        public static void KeepBuiltIn(string json) => WriteSafely(CoursesFile, path => File.WriteAllText(path, json));

        #endregion

        #region Times

        private static string Key(uint id) => id.ToString("x8");

        private static void LoadTimes()
        {
            if (records != null)
                return;
            records = new Dictionary<string, TrialRecord>();
            try
            {
                if (!File.Exists(TimesFile))
                    return;
                foreach (KeyValuePair<string, TrialRecord> pair in JsonConvert.DeserializeObject<Dictionary<string, TrialRecord>>(File.ReadAllText(TimesFile)) ?? new Dictionary<string, TrialRecord>())
                {
                    if (pair.Value == null)
                        continue;
                    pair.Value.clean = Sorted(pair.Value.clean);
                    pair.Value.modded = Sorted(pair.Value.modded);
                    records[pair.Key] = pair.Value;
                }
            }
            catch (Exception exception)
            {
                Logs.LogError($"Could not read the trial times: {exception.Message}");
                try { File.Copy(TimesFile, $"{Data}/Times broken {DateTime.Now:yyyyMMdd-HHmmss}.json", true); }
                catch (Exception failed)
                {
                    Logs.LogError($"Could not put the broken trial times aside: {failed.Message}");
                    keepTimesFile = true;
                }
                records = new Dictionary<string, TrialRecord>();
            }
        }

        private static List<TrialTime> Sorted(List<TrialTime> times) =>
            (times ?? new List<TrialTime>()).Where(time => time != null && time.milliseconds > 0 && time.splits != null).OrderBy(time => time.milliseconds).Take(KeptTimes).ToList();

        public static TrialRecord Record(uint id)
        {
            LoadTimes();
            return records.TryGetValue(Key(id), out TrialRecord record) ? record : null;
        }

        public static IEnumerable<(uint id, TrialRecord record)> Records()
        {
            LoadTimes();
            foreach (KeyValuePair<string, TrialRecord> pair in records)
                if (uint.TryParse(pair.Key, System.Globalization.NumberStyles.HexNumber, null, out uint id))
                    yield return (id, pair.Value);
        }

        /// <summary>True when it is the best of its kind. Clean and modded runs never meet.</summary>
        public static bool Add(Trial trial, uint id, int milliseconds, IEnumerable<int> splits, bool modded)
        {
            LoadTimes();
            if (!records.TryGetValue(Key(id), out TrialRecord record))
                records[Key(id)] = record = new TrialRecord();
            record.name = trial.name;
            TrialTime time = new TrialTime { milliseconds = milliseconds, date = DateTime.Now.ToString("yyyy-MM-dd"), splits = splits.ToList() };
            List<TrialTime> times = Sorted((modded ? record.modded : record.clean).Append(time).ToList());
            if (modded)
                record.modded = times;
            else
                record.clean = times;
            SaveTimes();
            return times[0] == time;
        }

        public static void Forget(uint id)
        {
            LoadTimes();
            records.Remove(Key(id));
            SaveTimes();
            foreach (bool modded in new[] { false, true })
                try { File.Delete(GhostFile(id, modded)); }
                catch (Exception exception) { Logs.LogError($"Could not delete a ghost: {exception.Message}"); }
        }

        private static void SaveTimes()
        {
            if (!keepTimesFile)
                WriteSafely(TimesFile, path => File.WriteAllText(path, JsonConvert.SerializeObject(records, Formatting.Indented)));
        }

        #endregion

        #region Ghosts

        private static string GhostFile(uint id, bool modded) => $"{Data}/{Key(id)}{(modded ? " modded" : "")}.ghost";

        public static void SaveGhost(TrialGhost ghost)
        {
            byte[] bytes = ghost.Save();
            WriteSafely(GhostFile(ghost.course, ghost.modded), path => File.WriteAllBytes(path, bytes));
        }

        public static TrialGhost Ghost(uint id, bool modded) => ReadGhost(GhostFile(id, modded));

        /// <summary>The bytes of your clean ghost, to hand to a friend.</summary>
        public static byte[] GhostBytes(uint id)
        {
            try { return File.Exists(GhostFile(id, false)) ? File.ReadAllBytes(GhostFile(id, false)) : null; }
            catch (Exception exception)
            {
                Logs.LogError($"Could not read a ghost: {exception.Message}");
                return null;
            }
        }

        private static TrialGhost ReadGhost(string path)
        {
            try
            {
                FileInfo file = new FileInfo(path);
                return file.Exists && file.Length <= TrialGhost.LargestFile ? TrialGhost.Load(File.ReadAllBytes(path)) : null;
            }
            catch (Exception exception)
            {
                Logs.LogError($"Could not read a ghost: {exception.Message}");
                return null;
            }
        }

        /// <summary>The fastest ghost for this course that somebody gave you as a file.</summary>
        public static TrialGhost Shared(Trial trial, uint id)
        {
            try
            {
                if (!Directory.Exists(SharedFolder))
                    return null;
                return Directory.GetFiles(SharedFolder, "*.ghost").Take(200).Select(ReadGhost).Where(ghost => ghost != null && ghost.Fits(trial, id)).OrderBy(ghost => ghost.milliseconds).FirstOrDefault();
            }
            catch (Exception exception)
            {
                Logs.LogError($"Could not list the shared ghosts: {exception.Message}");
                return null;
            }
        }

        /// <summary>Copies your ghost next to your courses, under a name you can send to someone.</summary>
        public static string ExportGhost(Trial trial, uint id)
        {
            byte[] bytes = GhostBytes(id);
            string path = $"{Folder}/Exported Ghosts/{Files.SanitizeFileName(trial.name)} {id:x8}.ghost";
            return bytes != null && WriteSafely(path, file => File.WriteAllBytes(file, bytes)) ? path : null;
        }

        public static void MakeFolders()
        {
            Directory.CreateDirectory(Folder);
            Directory.CreateDirectory(SharedFolder);
        }

        #endregion

        // Written next to the real file first, so a crash halfway never leaves a broken one
        private static bool WriteSafely(string path, Action<string> write)
        {
            string part = path + ".part";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                write(part);
                if (File.Exists(path))
                    File.Replace(part, path, null);
                else
                    File.Move(part, path);
                return true;
            }
            catch (Exception exception)
            {
                Logs.LogError($"Could not write {Path.GetFileName(path)}: {exception.Message}");
                try { File.Delete(part); }
                catch (Exception failed) { Logs.Debug(failed); }
                return false;
            }
        }
    }
}
