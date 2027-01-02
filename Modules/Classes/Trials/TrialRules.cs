/*
 * ii's Stupid Menu  Modules/Classes/Trials/TrialRules.cs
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
using System.Linq;
using UnityEngine;

namespace iiMenu.Modules.Classes.Trials
{
    /// <summary>One checkpoint as it is in a file. Touch is "any", "hand" or "body".</summary>
    public sealed class TrialPoint
    {
        public float[] position;
        public float[] size;
        public float turn;
        public string touch = "any";

        // Internal, so they do not end up in the files
        internal Vector3 Position => new Vector3(position[0], position[1], position[2]);
        internal Vector3 Size => new Vector3(size[0], size[1], size[2]);
    }

    /// <summary>A course: the first point is the start, the last is the finish. Times are in seconds.</summary>
    public sealed class Trial
    {
        public const int MostPoints = 100;
        public static readonly string[] Difficulties = { "Easy", "Medium", "Hard", "Insane", "Extreme" };
        public static readonly string[] Medals = { "Gold", "Silver", "Bronze" };

        public int version = 1;
        public string name;
        public string author;
        public string map;
        public string customMap;
        /// <summary>"car" for a track of Car Races, which Parkour Trials leaves out.</summary>
        public string kind;
        public string difficulty = "Easy";
        public float gold, silver, bronze;
        public List<TrialPoint> points = new List<TrialPoint>();

        /// <summary>The same for everybody who has the same checkpoints, whatever they call the course.</summary>
        public uint Id()
        {
            uint hash = 2166136261;
            void Add(double value)
            {
                int whole = (int)Math.Round(value);
                for (int i = 0; i < 4; i++)
                    hash = (hash ^ (byte)(whole >> (i * 8))) * 16777619;
            }
            foreach (TrialPoint point in points)
            {
                foreach (float value in point.position)
                    Add(value * 100.0);
                foreach (float value in point.size)
                    Add(value * 100.0);
                Add(point.turn * 10.0);
                Add(point.touch == "hand" ? 1 : point.touch == "body" ? 2 : 0);
            }
            return hash;
        }

        public float Length()
        {
            float length = 0f;
            for (int i = 1; i < points.Count; i++)
                length += Vector3.Distance(points[i - 1].Position, points[i].Position);
            return length;
        }

        /// <summary>Nobody gets through a course faster than this without cheating, hoverboards included.</summary>
        public int Fastest() => (int)(Length() / 45f * 1000f);

        /// <summary>0 gold, 1 silver, 2 bronze, 3 none.</summary>
        public int Medal(int milliseconds) =>
            gold > 0f && milliseconds <= gold * 1000f ? 0 : silver > 0f && milliseconds <= silver * 1000f ? 1 : bronze > 0f && milliseconds <= bronze * 1000f ? 2 : 3;

        /// <summary>What is wrong with a course from a file, or null. Small things are put right.</summary>
        public static string Check(Trial trial)
        {
            if (trial == null)
                return "it is empty";
            if (trial.version != 1)
                return "it was made by a newer version of the menu";
            trial.name = Clean(trial.name, 32);
            if (trial.name.Length == 0)
                return "it has no name";
            trial.author = Clean(trial.author, 32);
            trial.map = Clean(trial.map, 32);
            trial.customMap = Clean(trial.customMap, 32);
            trial.difficulty = Difficulties.FirstOrDefault(known => string.Equals(known, trial.difficulty, StringComparison.OrdinalIgnoreCase)) ?? "Easy";
            if (trial.points == null || trial.points.Count < 2)
                return "it needs a start and a finish";
            if (trial.points.Count > MostPoints)
                return $"it has more than {MostPoints} checkpoints";

            for (int i = 0; i < trial.points.Count; i++)
            {
                TrialPoint point = trial.points[i];
                if (point?.position == null || point.position.Length != 3 || point.position.Any(value => !float.IsFinite(value) || Math.Abs(value) > 20000f))
                    return $"checkpoint {i + 1} has a broken position";
                if (point.size == null || point.size.Length != 3 || point.size.Any(value => !float.IsFinite(value) || value < 0.05f || value > 100f))
                    return $"checkpoint {i + 1} has a broken size";
                if (!float.IsFinite(point.turn) || Math.Abs(point.turn) > 3600f)
                    return $"checkpoint {i + 1} has a broken rotation";
                if (point.touch != "hand" && point.touch != "body")
                    point.touch = "any";
                if (i > 0 && Vector3.Distance(point.Position, trial.points[i - 1].Position) > 1000f)
                    return $"checkpoint {i + 1} is too far from the one before";
            }

            bool Bad(float time) => !float.IsFinite(time) || time < 0f || time > 3600f;
            if (Bad(trial.gold) || Bad(trial.silver) || Bad(trial.bronze))
                return "it has broken medal times";
            float[] times = { trial.gold, trial.silver, trial.bronze };
            if (times.All(time => time > 0f))
            {
                Array.Sort(times);
                (trial.gold, trial.silver, trial.bronze) = (times[0], times[1], times[2]);
            }
            return null;
        }

        /// <summary>Without tags and line breaks, so a name from someone else cannot change how the menu looks.</summary>
        public static string Clean(string text, int longest)
        {
            if (text == null)
                return "";
            text = new string(text.Where(letter => !char.IsControl(letter) && letter != '<' && letter != '>').ToArray()).Trim();
            return text.Length > longest ? text.Substring(0, longest).Trim() : text;
        }
    }

    /// <summary>A checkpoint made ready to test against.</summary>
    public readonly struct TrialZone
    {
        public readonly Vector3 center, half;
        public readonly bool hands, body;
        private readonly float cos, sin;

        public TrialZone(TrialPoint point)
        {
            center = point.Position;
            half = point.Size * 0.5f;
            hands = point.touch != "body";
            body = point.touch != "hand";
            cos = Mathf.Cos(point.turn * Mathf.Deg2Rad);
            sin = Mathf.Sin(point.turn * Mathf.Deg2Rad);
        }

        private Vector3 Local(Vector3 world)
        {
            world -= center;
            return new Vector3(cos * world.x - sin * world.z, world.y, sin * world.x + cos * world.z);
        }

        /// <summary>The part of the way from one place to the next that is inside, so nothing falls through between two frames.</summary>
        public bool Cross(Vector3 from, Vector3 to, float radius, out float enter, out float leave)
        {
            Vector3 start = Local(from), way = Local(to) - start;
            enter = 0f;
            leave = 1f;
            for (int axis = 0; axis < 3; axis++)
            {
                float edge = half[axis] + radius;
                if (Mathf.Abs(way[axis]) < 1e-6f)
                {
                    if (Mathf.Abs(start[axis]) > edge)
                        return false;
                    continue;
                }
                float one = (-edge - start[axis]) / way[axis], two = (edge - start[axis]) / way[axis];
                enter = Mathf.Max(enter, Mathf.Min(one, two));
                leave = Mathf.Min(leave, Mathf.Max(one, two));
            }
            return enter <= leave;
        }
    }

    /// <summary>The clock and the checkpoints of one try. It knows nothing about the game, only where the player was and is.</summary>
    public sealed class TrialRun
    {
        public enum Stage { Away, Ready, Running, Done }

        /// <summary>Left hand, right hand, body, head.</summary>
        public const int Parts = 4;
        private const int Body = 2;
        private const double Return = 1.0;
        private static readonly float[] radius = { 0.1f, 0.1f, 0.2f, 0.2f };

        public readonly Trial trial;
        private readonly TrialZone[] zones;
        private readonly bool loop;
        private double backAt = -1.0;

        public Stage State { get; private set; }
        /// <summary>The checkpoint to go to next. The start is 0.</summary>
        public int Next { get; private set; } = 1;
        public double Started { get; private set; }
        public int Milliseconds { get; private set; }
        /// <summary>Milliseconds at each checkpoint after the start.</summary>
        public readonly List<int> splits = new List<int>();

        public TrialRun(Trial trial)
        {
            this.trial = trial;
            zones = trial.points.Select(point => new TrialZone(point)).ToArray();
            TrialZone start = zones[0], finish = zones[zones.Length - 1];
            loop = (start.center - finish.center).magnitude < start.half.magnitude + finish.half.magnitude;
        }

        public void Reset()
        {
            State = Stage.Away;
            Next = 1;
            Milliseconds = 0;
            backAt = -1.0;
            splits.Clear();
        }

        public int Elapsed(double now) => State == Stage.Done ? Milliseconds : State == Stage.Running ? (int)((now - Started) * 1000.0) : 0;

        public bool InStart(Vector3 body) => zones[0].Cross(body, body, radius[Body], out _, out _);

        /// <summary>Moves the run on by one frame. True when something happened.</summary>
        public bool Step(Vector3[] from, Vector3[] to, double before, double now)
        {
            if (State == Stage.Done)
                return false;

            float since = 0f;
            bool happened = false, inside = zones[0].Cross(from[Body], to[Body], radius[Body], out _, out float leave);
            bool still = inside && leave >= 1f;

            if (State == Stage.Running && still)
            {
                // Coming back right away starts over. Further on the course may lead through the start again.
                if (Next == 1 && !loop)
                {
                    Reset();
                    State = Stage.Ready;
                    return true;
                }
                if (backAt < 0.0)
                    backAt = now;
                else if (now - backAt > Return && !(loop && Next == zones.Length - 1))
                {
                    Reset();
                    State = Stage.Ready;
                    return true;
                }
            }
            else
                backAt = -1.0;

            if (State != Stage.Running)
            {
                if (still)
                {
                    happened = State != Stage.Ready;
                    State = Stage.Ready;
                    return happened;
                }
                if (!inside && State != Stage.Ready)
                    return false;

                since = inside ? leave : 0f;
                Started = before + (now - before) * since;
                State = Stage.Running;
                Next = 1;
                splits.Clear();
                happened = true;
            }

            while (Next < zones.Length)
            {
                float first = float.MaxValue;
                for (int part = 0; part < Parts; part++)
                    if ((part < Body ? zones[Next].hands : zones[Next].body)
                        && zones[Next].Cross(from[part], to[part], radius[part], out float enter, out float exit) && exit >= since)
                        first = Mathf.Min(first, Mathf.Max(enter, since));
                if (first > 1f)
                    break;

                since = first;
                happened = true;
                splits.Add((int)Math.Round((before + (now - before) * since - Started) * 1000.0));
                Next++;
            }

            if (Next == zones.Length)
            {
                Milliseconds = splits[splits.Count - 1];
                State = Stage.Done;
            }
            return happened;
        }
    }
}
