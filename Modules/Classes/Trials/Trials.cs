/*
 * ii's Stupid Menu  Modules/Classes/Trials/Trials.cs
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

using iiMenu.Modules.Classes.Cars;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Controls;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Interface;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.XR;
using static iiMenu.Frontend.Keyboard;
using static iiMenu.Frontend.Prompts;
using static iiMenu.Frontend.Settings;
using LocalPlayer = iiMenu.Libraries.Networking.LocalPlayer;

namespace iiMenu.Modules.Classes.Trials
{
    /// <summary>Timed courses through the maps: finds the ones around you, runs the clock, and keeps times and ghosts.</summary>
    public static class Trials
    {
        private const float SeenFrom = 70f, HoldToRestart = 0.6f;
        private const int LongestRun = 590000;
        private const string Tag = "TRIAL";

        public enum GhostKind { MyBest, FastestInRoom, SharedFile, Off }

        public static GhostKind ghostKind;
        public static bool teleport = true;

        private sealed class Course
        {
            public Trial trial;
            public uint id;
            public string file, title;
            public TrialRun start;
        }

        private static readonly List<Course> courses = new List<Course>();
        private static readonly List<Course> near = new List<Course>();
        private static readonly Vector3[] was = new Vector3[TrialRun.Parts], now = new Vector3[TrialRun.Parts];
        private static readonly StringBuilder text = new StringBuilder();

        private static bool on, loaded, hadFrame;
        private static double lastTime;
        private static float nearAt, heldSince = -1f, hudUntil, splitUntil, otherSince = -1f;
        private static string map;

        private static Course active;
        private static TrialRun run;
        private static TrialTime best;
        private static TrialGhost recording, ghost;
        private static string modded, splitText = "", resultText, board;
        private static float boardAt;
        private static Course boardFor;
        private static int modState = -1;
        private static string modName;

        #region On and off

        public static void Enable()
        {
            on = true;
            hadFrame = false;
            LoadCourses();
            TrialNet.Arrived = GhostArrived;
            TrialNet.Enable();
            // The server copy is newer when courses were added since the last time
            iiMenu.Core.Security.GetHttp($"{PluginInfo.ServerResourcePath}/Trials/courses.json", json =>
            {
                List<string> problems = new List<string>();
                if (TrialStore.Read(json, problems).Count == 0)
                    return;
                TrialStore.KeepBuiltIn(json);
                if (run == null || run.State != TrialRun.Stage.Running)
                    LoadCourses();
            }, error => Logs.LogWarning($"Could not get the newest trials: {error.Message}"));
        }

        public static void Disable()
        {
            on = false;
            Stop();
            TrialNet.Disable();
            TrialNet.Arrived = null;
            near.Clear();
            if (!TrialEditor.On)
                TrialView.Remove();
        }

        public static void LoadCourses()
        {
            loaded = true;
            uint running = active?.id ?? 0;
            courses.Clear();
            near.Clear();
            nearAt = 0f;
            List<string> problems = new List<string>();
            HashSet<uint> known = new HashSet<uint>();
            foreach ((string file, Trial trial) in TrialStore.Own(problems).Concat(TrialStore.BuiltIn().Select(trial => ((string)null, trial))))
            {
                uint id = trial.Id();
                if (trial.kind != CarRaces.Kind && known.Add(id))
                    courses.Add(new Course { trial = trial, id = id, file = file, title = Title(trial), start = new TrialRun(trial) });
            }
            if (problems.Count > 0)
                Notifications.SendFormat("red", Tag, problems.Count == 1 ? $"Skipped {Trial.Clean(problems[0], 120)}." : $"Skipped {problems.Count} broken trials. The first is {Trial.Clean(problems[0], 120)}.");
            if (active != null && !known.Contains(running) && !TrialEditor.Testing(active.trial))
                Stop();
        }

        private static string CustomMap
        {
            get
            {
                if (References.LocalRig.zoneEntity == null || References.LocalRig.zoneEntity.currentZone != GTZone.customMaps)
                    return "";
                return GorillaTagScripts.VirtualStumpCustomMaps.CustomMapManager.GetRoomMapId()._id.ToString();
            }
        }

        private static bool Ready => References.Player != null && References.Tagger != null && References.MainCamera != null && References.LocalRig != null;

        #endregion

        #region Each frame

        public static void Update()
        {
            if (!on || !Ready)
                return;

            TrialNet.Update();
            double time = Time.unscaledTimeAsDouble;
            Track();
            bool jumped = hadFrame && Vector3.Distance(was[2], now[2]) > 2f + 40f * (float)(time - lastTime);
            if (!hadFrame || jumped)
                Array.Copy(now, was, now.Length);
            if (jumped && run != null && run.State == TrialRun.Stage.Running)
            {
                Notifications.SendFormat("red", Tag, "You were moved, so the run was stopped.");
                Stop();
            }

            if (Time.unscaledTime > nearAt)
                FindNear();

            Gesture();
            if (!TrialEditor.On || active != null)
                Run(time);
            Draw(time);

            Array.Copy(now, was, now.Length);
            lastTime = time;
            hadFrame = true;
        }

        private static void Track()
        {
            now[0] = References.LeftHand.position;
            now[1] = References.RightHand.position;
            now[2] = References.BodyCollider.transform.position;
            now[3] = References.HeadCollider.transform.position;
        }

        private static void FindNear()
        {
            nearAt = Time.unscaledTime + 0.5f;
            map = CustomMap;
            near.Clear();
            foreach (Course course in courses)
                if ((course.trial.customMap ?? "") == map && Vector3.Distance(course.trial.points[0].Position, now[2]) < SeenFrom)
                    near.Add(course);
            near.Sort((a, b) => Away(a).CompareTo(Away(b)));
            if (near.Count > 12)
                near.RemoveRange(12, near.Count - 12);
        }

        private static bool IsActive(Course course) => active != null && active.id == course.id;

        private static float Away(Course course) => (course.trial.points[0].Position - now[2]).sqrMagnitude;

        private static void Gesture()
        {
            bool held = XRSettings.isDeviceActive
                ? Controllers.leftGrab && Controllers.rightGrab && Controllers.leftTrigger > 0.5f && Controllers.rightTrigger > 0.5f
                : !inTextInput && !isSearching && UnityInput.GetKey(UnityEngine.InputSystem.Key.R);
            if (!held || active == null)
            {
                heldSince = -1f;
                return;
            }
            if (heldSince < 0f)
                heldSince = Time.unscaledTime;
            else if (heldSince < float.MaxValue && Time.unscaledTime - heldSince > HoldToRestart)
            {
                heldSince = float.MaxValue;
                Restart();
            }
        }

        private static void Run(double time)
        {
            // Another start: right away when you are not running, after a second when you are
            Course other = null;
            foreach (Course course in near)
                if (!IsActive(course) && course.start.InStart(now[2]))
                {
                    other = course;
                    break;
                }
            if (other == null || active != null && run.State == TrialRun.Stage.Ready && run.InStart(now[2]))
                otherSince = -1f;
            else if (active == null || run.State != TrialRun.Stage.Running)
                Choose(other);
            else if (otherSince < 0f)
                otherSince = Time.unscaledTime;
            else if (Time.unscaledTime - otherSince > 1f)
                Choose(other);

            if (active == null)
                return;
            if (run.State == TrialRun.Stage.Done && run.InStart(now[2]) && Time.unscaledTime > hudUntil - 4f)
                Choose(active);

            TrialRun.Stage before = run.State;
            int next = run.Next;
            bool happened = run.Step(was, now, lastTime, time);

            if (run.State == TrialRun.Stage.Running)
            {
                if (before != TrialRun.Stage.Running)
                    Started();
                modded ??= Modded();
                recording?.Record(time - run.Started, TrialView.Pose());
                if (run.Elapsed(time) > LongestRun)
                {
                    Notifications.SendFormat("red", Tag, "The run was stopped, it took too long.");
                    Stop();
                    return;
                }
                float way = Vector3.Distance(active.trial.points[run.Next].Position, active.trial.points[run.Next - 1].Position);
                if (Vector3.Distance(now[2], active.trial.points[run.Next].Position) > way + 120f)
                {
                    Notifications.SendFormat("red", Tag, "You left the trial.");
                    Stop();
                    return;
                }
            }
            else if (run.State == TrialRun.Stage.Away && Vector3.Distance(now[2], active.trial.points[0].Position) > 120f)
            {
                Stop();
                return;
            }
            else if (run.State == TrialRun.Stage.Ready && happened)
            {
                TrialView.Sound(0);
                splitUntil = 0f;
                if (before == TrialRun.Stage.Running)
                    TrialNet.SendLive(active.id, 0, 0);
            }

            if (run.Next > next || run.State == TrialRun.Stage.Done && before != TrialRun.Stage.Done)
                Passed(time, before);
        }

        private static void Choose(Course course)
        {
            if (active != null && run.State == TrialRun.Stage.Running)
                TrialNet.SendLive(active.id, 0, 0);
            active = course;
            run = new TrialRun(course.trial);
            otherSince = -1f;
            splitUntil = hudUntil = 0f;
            resultText = null;
            recording = null;
            modded = null;
            best = TrialStore.Record(course.id)?.Best(false);
            LoadGhost();
        }

        private static void Started()
        {
            modded = null;
            resultText = null;
            best = TrialStore.Record(active.id)?.Best(false);
            recording = new TrialGhost { course = active.id, name = Trial.Clean(PlayerName(), 32) };
            TrialView.Sound(7);
            TrialNet.SendLive(active.id, 1, 0);
        }

        private static string PlayerName() => iiMenu.Core.Networking.LocalPlayer?.NickName ?? "Me";

        private static void Passed(double time, TrialRun.Stage before)
        {
            if (before != TrialRun.Stage.Running && run.State == TrialRun.Stage.Done)
                Started();
            int index = run.splits.Count - 1, split = run.splits[index];
            splitText = "";
            if (best != null && best.splits.Count == active.trial.points.Count - 1)
            {
                splitText = Difference(split - best.splits[index]);
                splitUntil = Time.unscaledTime + 2.5f;
            }

            if (run.State != TrialRun.Stage.Done)
            {
                TrialView.Sound(Mathf.RoundToInt(12f * index / Mathf.Max(1, active.trial.points.Count - 2)) + 3);
                TrialNet.SendLive(active.id, run.Next, split);
                return;
            }
            Finish(time);
        }

        private static void Finish(double time)
        {
            int milliseconds = run.Milliseconds;
            modded ??= Modded();
            recording?.Record(time - run.Started, TrialView.Pose());
            TrialNet.SendLive(active.id, 0, 0);
            hudUntil = Time.unscaledTime + 8f;

            if (milliseconds < active.trial.Fastest() || milliseconds < 200)
            {
                resultText = $"{Clock(milliseconds)}\n<size=60%><color=red>Too fast to count</color></size>";
                return;
            }
            if (TrialEditor.Testing(active.trial))
            {
                TrialEditor.Tested(milliseconds);
                resultText = $"{Clock(milliseconds)}\n<size=60%>Test run</size>";
                TrialView.Sound(7, 12);
                return;
            }

            bool dirty = modded != null;
            TrialTime old = TrialStore.Record(active.id)?.Best(dirty);
            bool first = TrialStore.Add(active.trial, active.id, milliseconds, run.splits, dirty);
            if (first && recording != null)
            {
                recording.milliseconds = milliseconds;
                recording.modded = dirty;
                TrialStore.SaveGhost(recording);
            }
            if (first)
                TrialNet.SendTime(active.id, milliseconds, dirty);

            int medal = dirty ? 3 : active.trial.Medal(milliseconds);
            string extra = old == null ? "First time" : first ? $"New best {Difference(milliseconds - old.milliseconds)}" : Difference(milliseconds - old.milliseconds);
            resultText = $"{Clock(milliseconds)}{(medal < 3 ? $"  <color={MedalColor(medal)}>{Trial.Medals[medal]}</color>" : "")}\n<size=60%>{extra}{(dirty ? $"\n<color=red>Modded: {modded}</color>" : "")}</size>";
            if (first || medal < 3)
                TrialView.Sound(0, 4, 7, 12);
            else
                TrialView.Sound(7, 12);
            recording = null;
            boardAt = 0f;
        }

        #endregion

        #region Starting over

        public static void Stop()
        {
            if (active != null && run.State == TrialRun.Stage.Running)
                TrialNet.SendLive(active.id, 0, 0);
            active = null;
            run = null;
            recording = ghost = null;
            resultText = null;
            TrialEditor.Cancel();
            TrialView.Hud(null);
            TrialView.Ghost(null, 0.0);
        }

        public static void Restart()
        {
            if (active == null)
            {
                Notifications.SendFormat("red", Tag, "Step into the green box of a trial first.");
                return;
            }
            Course course = active;
            if (run.State == TrialRun.Stage.Running)
                TrialNet.SendLive(course.id, 0, 0);
            Choose(course);
#if !LEGAL && !LEGAL_DEBUG
            if (teleport)
                GoTo(course.trial);
#endif
        }

        public static void GoTo(Trial trial)
        {
            Vector3 start = trial.points[0].Position, way = trial.points[1].Position - start;
            LocalPlayer.TeleportPlayer(start);
            References.Rigidbody.linearVelocity = Vector3.zero;
            if (new Vector2(way.x, way.z).sqrMagnitude > 0.25f)
                LocalPlayer.SetRotation(Quaternion.LookRotation(new Vector3(way.x, 0f, way.z)).eulerAngles.y);
            hadFrame = false;
        }

        /// <summary>Runs a course that is not in any file yet.</summary>
        public static void Test(Trial trial)
        {
            if (!on)
                Manager.Toggle("Parkour Trials");
            Choose(new Course { trial = trial, id = trial.Id(), start = new TrialRun(trial) });
#if !LEGAL && !LEGAL_DEBUG
            if (teleport)
                GoTo(trial);
#endif
        }

        #endregion

        #region Modded runs

        private static readonly string[] movement =
        {
            "Movement Mods", "Rig Mods", "Rope Mods", "Super Infection Mods", "Detected Mods", "Legacy Mods", "Experimental Mods", "Overpowered Mods", "Holdable Mods", "Building Block Mods",
            "Entity Mods", "Gamemode Mods", "Infection & Tag Mods", "Guardian Mods", "Custom Map Mods", "Fortnite Mods", "Anime Mods", "City Mods", "Misc Map Mods", "Neural Assist", "Macros"
        };

        /// <summary>What makes this run a modded one, or null. Mods that are in the legal build do not move you, so they are fine.</summary>
        private static string Modded()
        {
            if (modState != Module.StateVersion)
            {
                modState = Module.StateVersion;
                modName = movement.Where(Manager.modules.ContainsKey).SelectMany(category => Manager.modules[category]).FirstOrDefault(module => module.enabled && module.isTogglable && !module.legal && !module.label)?.RenderName;
            }
            if (modName != null)
                return modName;
            if (Time.timeScale < 0.99f || Time.timeScale > 1.01f)
                return "game speed";
            return Mathf.Abs(References.Player.scale - 1f) > 0.05f ? "size" : null;
        }

        #endregion

        #region Ghosts

        private static void LoadGhost()
        {
            ghost = null;
            if (active == null || ghostKind == GhostKind.Off)
                return;
            if (ghostKind == GhostKind.SharedFile)
                ghost = TrialStore.Shared(active.trial, active.id);
            else if (ghostKind == GhostKind.FastestInRoom && TrialNet.AskGhost(active.id))
                return;
            if (ghost == null)
                OwnGhost();
        }

        private static void OwnGhost()
        {
            ghost = TrialStore.Ghost(active.id, false) ?? TrialStore.Ghost(active.id, true);
            if (ghost != null && !ghost.Fits(active.trial, active.id))
                ghost = null;
            if (ghost != null)
                ghost.name = ghost.modded ? "My best (modded)" : "My best";
        }

        private static void GhostArrived(TrialGhost arrived)
        {
            if (active == null || ghostKind != GhostKind.FastestInRoom)
                return;
            if (arrived != null && arrived.Fits(active.trial, active.id))
                ghost = arrived;
            else if (ghost == null)
                OwnGhost();
        }

        public static void SetGhost(int kind)
        {
            ghostKind = (GhostKind)kind;
            LoadGhost();
        }

        #endregion

        #region Looks

        private static void Draw(double time)
        {
            TrialView.Begin();
            if (active != null && run.State != TrialRun.Stage.Done)
            {
                List<TrialPoint> points = active.trial.points;
                int next = run.State == TrialRun.Stage.Running ? run.Next : 0;
                for (int i = next; i < Math.Min(next + 4, points.Count); i++)
                {
                    bool finish = i == points.Count - 1;
                    TrialView.Box(points[i], i == 0 ? TrialView.Green : finish ? TrialView.Yellow : TrialView.Blue, i == next ? 1f : 0.5f / (i - next + 1), i == next && finish ? "Finish" : null);
                }
                if (next + 1 < points.Count)
                    TrialView.Line(points[next].Position, points[next + 1].Position, TrialView.Blue);
            }
            if (!TrialEditor.On && (active == null || run.State != TrialRun.Stage.Running))
                for (int i = 0; i < near.Count; i++)
                    if (!IsActive(near[i]) || run.State == TrialRun.Stage.Done)
                        TrialView.Box(near[i].trial.points[0], TrialView.Green, 0.7f, i == 0 && Away(near[0]) < 100f ? Board(near[0]) : near[i].title);
            TrialEditor.Draw();
            TrialView.End();

            TrialView.Hud(Hud(time));
            bool show = active != null && ghost != null && run.State != TrialRun.Stage.Done && !TrialEditor.Testing(active.trial);
            double at = show && run.State == TrialRun.Stage.Running ? time - run.Started : 0.0;
            TrialView.Ghost(show && at < ghost.milliseconds / 1000.0 + 1.0 ? ghost : null, at);
        }

        private static string Hud(double time)
        {
            if (active == null)
                return null;
            if (run.State == TrialRun.Stage.Done)
            {
                if (Time.unscaledTime < hudUntil)
                    return resultText;
                Stop();
                return null;
            }
            text.Clear();
            if (run.State != TrialRun.Stage.Running)
                return text.Append(active.trial.name).Append("\n<size=60%>").Append(run.State == TrialRun.Stage.Ready ? "Go when you are ready" : "Go to the green box").Append("</size>").ToString();
            text.Append(Clock(run.Elapsed(time)));
            if (Time.unscaledTime < splitUntil)
                text.Append("  <size=80%>").Append(splitText).Append("</size>");
            text.Append("\n<size=60%>").Append(run.Next - 1).Append('/').Append(active.trial.points.Count - 1);
            if (modded != null)
                text.Append("  <color=red>Modded</color>");
            return text.Append("</size>").ToString();
        }

        private static string Title(Trial trial) => $"{trial.name}\n<size=60%><color={DifficultyColor(trial)}>{trial.difficulty}</color></size>";

        private static string Board(Course course)
        {
            if (boardFor == course && Time.unscaledTime < boardAt)
                return board;
            boardFor = course;
            boardAt = Time.unscaledTime + 0.5f;

            Trial trial = course.trial;
            StringBuilder lines = new StringBuilder(course.title).Append("<size=60%>");
            if (trial.gold > 0f && trial.silver > 0f && trial.bronze > 0f)
                lines.Append($"\n<color={MedalColor(0)}>{Clock((int)(trial.gold * 1000f))}</color>  <color={MedalColor(1)}>{Clock((int)(trial.silver * 1000f))}</color>  <color={MedalColor(2)}>{Clock((int)(trial.bronze * 1000f))}</color>");
            foreach ((string name, int milliseconds, bool mine) in Standings(course.id).Take(6))
                lines.Append(mine ? $"\n<color=green>{name}  {Clock(milliseconds)}</color>" : $"\n{name}  {Clock(milliseconds)}");
            foreach (string runner in Running(course).Take(4))
                lines.Append($"\n<color=grey>{runner}</color>");
            return board = lines.Append("</size>").ToString();
        }

        /// <summary>Clean times of you and the others in the room, the fastest first.</summary>
        private static IEnumerable<(string name, int milliseconds, bool mine)> Standings(uint id)
        {
            List<(string, int, bool)> all = TrialNet.Runners.Where(pair => pair.Value.clean.ContainsKey(id)).Select(pair => (Trial.Clean(TrialNet.NameOf(pair.Key), 20), pair.Value.clean[id], false)).ToList();
            if (TrialStore.Record(id)?.Best(false) is TrialTime mine)
                all.Add(("You", mine.milliseconds, true));
            return all.OrderBy(entry => entry.Item2);
        }

        private static IEnumerable<string> Running(Course course) =>
            TrialNet.Runners.Where(pair => pair.Value.course == course.id && pair.Value.next > 0 && Time.unscaledTime < pair.Value.heardAt + 60f)
                .Select(pair => $"{Trial.Clean(TrialNet.NameOf(pair.Key), 20)} is at {Math.Min(pair.Value.next - 1, course.trial.points.Count - 1)}/{course.trial.points.Count - 1}, {Clock(pair.Value.milliseconds)}");

        public static string Clock(int milliseconds) => $"{milliseconds / 60000}:{milliseconds / 1000 % 60:00}.{milliseconds / 10 % 100:00}";

        private static string Difference(int milliseconds) =>
            $"<color={(milliseconds <= 0 ? "green" : "red")}>{(milliseconds <= 0 ? "-" : "+")}{(Math.Abs(milliseconds) / 1000f).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)}</color>";

        private static string MedalColor(int medal) => medal == 0 ? "#FFD24A" : medal == 1 ? "#D5DCE4" : "#D9955B";

        private static string DifficultyColor(Trial trial)
        {
            switch (trial.difficulty)
            {
                case "Medium": return "#FDFA72";
                case "Hard": return "#FF9A3C";
                case "Insane": return "#EE61BD";
                case "Extreme": return "#FF474D";
                default: return "#90EE90";
            }
        }

        #endregion

        #region Menu pages

        private const string Page = "Trial Category", CoursePage = "Trial Course Category";
        private static Module[] controls;
        private static uint opened;

        public static void OpenPage()
        {
            if (!loaded)
                LoadCourses();
            FillPage();
            Manager.CurrentCategoryName = Page;
        }

        public static void RefreshPage()
        {
            FillPage();
            if (menu != null && Manager.CurrentCategoryName == Page)
                Frontend.Core.ReloadMenu();
        }

        private static void FillPage()
        {
            controls ??= Manager.modules[Page];
            Vector3 here = Ready ? References.BodyCollider.transform.position : Vector3.zero;
            Manager.modules[Page] = controls.Take(1).Append(Manager.GetIndex("Parkour Trials")).Concat(controls.Skip(1)).Concat(courses.OrderBy(course => Vector3.Distance(course.trial.points[0].Position, here)).Select(course =>
            {
                int? time = TrialStore.Record(course.id)?.Best(false)?.milliseconds;
                uint id = course.id;
                return new Module
                {
                    name = $"OpenTrial{id:x8}", displayName = $"{course.trial.name} {Strings.Bracket("green", time.HasValue ? Clock(time.Value) : course.trial.map ?? "")}",
                    method = () => OpenCourse(id), isTogglable = false, excludeFromSave = true, toolTip = "Opens the times and options of this trial.", legal = true
                };
            })).ToArray();
        }

        private static void OpenCourse(uint id)
        {
            Course course = courses.FirstOrDefault(known => known.id == id);
            if (course == null)
                return;
            opened = id;
            Trial trial = course.trial;

            List<Module> page = new List<Module>
            {
                new Module { name = "Exit Trial", method = OpenPage, isTogglable = false, toolTip = "Returns you back to the trials.", legal = true },
                new Module { name = "TrialInfoName", displayName = $"{trial.name} {Strings.Bracket("green", trial.difficulty)}", label = true },
                new Module { name = "TrialInfoMap", displayName = $"{trial.map}, {trial.points.Count - 1} checkpoints, {trial.Length():0} m", label = true }
            };
            if (trial.gold > 0f)
                page.Add(new Module { name = "TrialInfoMedals", displayName = $"<color={MedalColor(0)}>{Clock((int)(trial.gold * 1000f))}</color> <color={MedalColor(1)}>{Clock((int)(trial.silver * 1000f))}</color> <color={MedalColor(2)}>{Clock((int)(trial.bronze * 1000f))}</color>", label = true });
            if (!string.IsNullOrEmpty(trial.author))
                page.Add(new Module { name = "TrialInfoAuthor", displayName = $"Made by {trial.author}", label = true });

            page.Add(new Module { name = "Go To Trial Start", method = () => Near(trial), isTogglable = false, toolTip = "Teleports you to the start. You have to be in the right map." });
            page.Add(new Module { name = "Edit Trial", method = () => TrialEditor.Edit(trial), isTogglable = false, toolTip = "Opens a copy of this trial in the editor.", legal = true });
            page.Add(new Module { name = "Export Trial", method = () => Export(trial), isTogglable = false, toolTip = "Copies this trial as text, to send to someone.", legal = true });
            page.Add(new Module { name = "Export Trial Ghost", method = () => ExportGhost(course), isTogglable = false, toolTip = "Saves your clean ghost as a file to send to someone. They put it in their Shared Ghosts folder.", legal = true });
            page.Add(new Module { name = "Delete Trial Times", method = () => AskForget(course), isTogglable = false, toolTip = "Deletes your times and ghosts of this trial.", legal = true });
            if (course.file != null)
                page.Add(new Module { name = "Delete Trial", method = () => AskDelete(course), isTogglable = false, toolTip = "Deletes this trial. Your times stay.", legal = true });

            TrialRecord record = TrialStore.Record(id);
            int line = 0;
            void Lines(string title, IEnumerable<string> entries)
            {
                string[] all = entries.ToArray();
                if (all.Length == 0)
                    return;
                page.Add(new Module { name = $"TrialLine{line++}", displayName = $"<color=grey>{title}</color>", label = true });
                foreach (string entry in all)
                    page.Add(new Module { name = $"TrialLine{line++}", displayName = entry, label = true });
            }
            Lines("Your clean times", record?.clean.Select(time => $"{Clock(time.milliseconds)} {Strings.Bracket("grey", Trial.Clean(time.date, 10))}") ?? new string[0]);
            Lines("Your modded times", record?.modded.Select(time => $"{Clock(time.milliseconds)} {Strings.Bracket("grey", Trial.Clean(time.date, 10))}") ?? new string[0]);
            Lines("In this room", on ? Standings(id).Where(entry => !entry.mine).Select(entry => $"{entry.name} {Clock(entry.milliseconds)}") : new string[0]);
            Lines("In this room, modded", on ? TrialNet.Runners.Where(pair => pair.Value.modded.ContainsKey(id)).OrderBy(pair => pair.Value.modded[id]).Select(pair => $"{Trial.Clean(TrialNet.NameOf(pair.Key), 20)} {Clock(pair.Value.modded[id])}") : new string[0]);

            Manager.modules[CoursePage] = page.ToArray();
            Manager.CurrentCategoryName = CoursePage;
        }

        private static void Near(Trial trial)
        {
            if (!Ready || (trial.customMap ?? "") != CustomMap)
            {
                Notifications.SendFormat("red", Tag, "Go to the map of this trial first.");
                return;
            }
            // The ground there is only loaded while you are close to the map
            if (!Physics.CheckSphere(trial.points[0].Position, 3f, References.Player.locomotionEnabledLayers, QueryTriggerInteraction.Ignore))
            {
                Notifications.SendFormat("red", Tag, $"{trial.map} is not loaded. Go there first.");
                return;
            }
            GoTo(trial);
        }

        private static void Export(Trial trial)
        {
            GUIUtility.systemCopyBuffer = TrialStore.Write(trial);
            Notifications.SendFormat("green", Tag, $"Copied {trial.name}.");
        }

        private static void ExportGhost(Course course)
        {
            string path = TrialStore.ExportGhost(course.trial, course.id);
            Notifications.SendFormat(path == null ? "red" : "green", Tag, path == null ? "You have no clean ghost of this trial yet." : "Saved your ghost in the Exported Ghosts folder.");
        }

        private static void AskForget(Course course) =>
            Prompt($"Delete your times and ghosts of {course.trial.name}?", ("Delete", () =>
            {
                TrialStore.Forget(course.id);
                if (active?.id == course.id)
                    Choose(active);
                OpenCourse(course.id);
            }), ("Cancel", null));

        private static void AskDelete(Course course) =>
            Prompt($"Delete the trial {course.trial.name}?", ("Delete", () =>
            {
                try { System.IO.File.Delete(course.file); }
                catch (Exception exception) { Logs.LogError($"Could not delete the trial: {exception.Message}"); }
                LoadCourses();
                OpenPage();
            }), ("Cancel", null));

        public static void Import()
        {
            List<string> problems = new List<string>();
            List<Trial> read = TrialStore.Read(GUIUtility.systemCopyBuffer, problems);
            int saved = 0;
            foreach (Trial trial in read.Take(100))
            {
                string name = trial.name;
                for (int i = 2; System.IO.File.Exists(TrialStore.PathOf(trial.name)); i++)
                    trial.name = $"{Trial.Clean(name, 28)} {i}";
                if (TrialStore.Save(trial))
                    saved++;
            }
            if (saved == 0)
            {
                Notifications.SendFormat("red", Tag, problems.Count > 0 ? $"Could not import what you copied: {problems[0]}." : "Could not save the trial.");
                return;
            }
            LoadCourses();
            RefreshPage();
            Notifications.SendFormat("green", Tag, saved == 1 ? $"Added {read[0].name}." : $"Added {saved} trials.");
        }

        public static void Reload()
        {
            LoadCourses();
            RefreshPage();
        }

        public static void OpenFolder()
        {
            TrialStore.MakeFolders();
            Files.Start(System.IO.Path.GetFullPath(TrialStore.Folder));
        }

        public static string MapName()
        {
            if (!Ready || References.LocalRig.zoneEntity == null)
                return "";
            return Trial.Clean(iiMenu.Modules.Categories.Movement.GetRigMapName(References.LocalRig), 32);
        }

        public static string CustomMapName() => Ready ? CustomMap : "";

        #endregion
    }
}
