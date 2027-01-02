/*
 * ii's Stupid Menu  Modules/Classes/Trials/TrialEditor.cs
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

using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Controls;
using iiMenu.Libraries.Interface;
using System.Linq;
using UnityEngine;
using static iiMenu.Frontend.Keyboard;
using static iiMenu.Frontend.Prompts;
using static iiMenu.Frontend.Settings;

namespace iiMenu.Modules.Classes.Trials
{
    /// <summary>Makes trials in the game: the right hand places, moves, turns, resizes and deletes checkpoints.</summary>
    public static class TrialEditor
    {
        private const string Tag = "TRIAL EDITOR";

        public static readonly string[] SizeNames = { "Small Box", "Box", "Big Box", "Gate", "Zone", "Big Zone" };
        private static readonly Vector3[] sizes = { Vector3.one * 0.3f, Vector3.one * 0.6f, Vector3.one * 1.2f, new Vector3(3f, 3f, 0.5f), new Vector3(3f, 2.5f, 3f), new Vector3(6f, 4f, 6f) };
        public static readonly string[] TouchNames = { "Hand Or Body", "Hand", "Body" };
        private static readonly string[] touches = { "any", "hand", "body" };

        public static int size = 1, touch;

        private static Trial draft = new Trial();
        private static int selected = -1;
        private static bool triggerHeld, deleteHeld, grabbing, scaling;
        private static Vector3 grabOffset, grabSize;
        private static float grabTurn, grabApart;

        public static bool On { get; private set; }

        public static void Enable() => On = true;

        public static void Disable()
        {
            On = grabbing = false;
            if (Testing(null))
                Trials.Stop();
            if (Manager.GetIndex("Parkour Trials")?.enabled != true)
                TrialView.Remove();
        }

        private static Trial tested;

        /// <summary>True while this is the course being tested. Null asks whether any is.</summary>
        public static bool Testing(Trial trial) => tested != null && (trial == null || trial == tested);

        public static void Update()
        {
            if (!On || References.Player == null || References.MainCamera == null)
                return;
            if (menu == null && !Testing(null))
                Hands();

            // With Parkour Trials on, it draws for both
            if (Manager.GetIndex("Parkour Trials")?.enabled == true)
                return;
            TrialView.Begin();
            Draw();
            TrialView.End();
        }

        private static void Hands()
        {
            Transform hand = References.RightHand;
            bool trigger = Controllers.rightTrigger > 0.5f, grip = Controllers.rightGrab, delete = Controllers.rightPrimary;

            if (!grabbing)
            {
                int over = Nearest(hand.position);
                if (over >= 0)
                    selected = over;
                if (grip && over >= 0)
                {
                    TrialPoint point = draft.points[over];
                    grabbing = true;
                    scaling = false;
                    grabOffset = Quaternion.Inverse(hand.rotation) * (point.Position - hand.position);
                    grabTurn = Mathf.DeltaAngle(hand.eulerAngles.y, point.turn);
                }
                else if (trigger && !triggerHeld)
                    Place(hand.position);
                else if (delete && !deleteHeld && over >= 0)
                    Delete();
            }
            else if (!grip || selected < 0 || selected >= draft.points.Count)
                grabbing = false;
            else
            {
                TrialPoint point = draft.points[selected];
                if (Controllers.leftGrab)
                {
                    float apart = Mathf.Max(0.05f, Vector3.Distance(References.LeftHand.position, hand.position));
                    if (!scaling)
                    {
                        scaling = true;
                        grabApart = apart;
                        grabSize = point.Size;
                    }
                    Vector3 bigger = grabSize * (apart / grabApart);
                    for (int axis = 0; axis < 3; axis++)
                        point.size[axis] = Round(Mathf.Clamp(bigger[axis], 0.1f, 50f));
                }
                else
                {
                    scaling = false;
                    Set(point, hand.position + hand.rotation * grabOffset);
                    point.turn = Mathf.Round(Mathf.Repeat(hand.eulerAngles.y + grabTurn, 360f));
                }
            }
            triggerHeld = trigger;
            deleteHeld = delete;
        }

        private static int Nearest(Vector3 hand)
        {
            int nearest = -1;
            float away = float.MaxValue;
            for (int i = 0; i < draft.points.Count; i++)
            {
                TrialPoint point = draft.points[i];
                float distance = Vector3.Distance(point.Position, hand);
                if (distance < away && (distance < 0.35f || new TrialZone(point).Cross(hand, hand, 0.05f, out _, out _)))
                {
                    nearest = i;
                    away = distance;
                }
            }
            return nearest;
        }

        private static float Round(float value) => Mathf.Round(value * 100f) / 100f;

        private static void Set(TrialPoint point, Vector3 position) => point.position = new[] { Round(position.x), Round(position.y), Round(position.z) };

        private static void Place(Vector3 position)
        {
            if (draft.points.Count >= Trial.MostPoints)
            {
                Notifications.SendFormat("red", Tag, $"A trial can have {Trial.MostPoints} checkpoints at most.");
                return;
            }
            // The start is stepped into with the whole body, so it starts out bigger
            Vector3 big = draft.points.Count == 0 && size < 2 ? sizes[2] : sizes[size];
            TrialPoint point = new TrialPoint { size = new[] { big.x, big.y, big.z }, turn = Mathf.Round(References.MainCamera.transform.eulerAngles.y), touch = touches[touch] };
            Set(point, position);
            draft.points.Add(point);
            selected = draft.points.Count - 1;
            TrialView.Sound(3);
        }

        public static void PlaceHere()
        {
            if (TurnedOn())
                Place(References.BodyCollider.transform.position);
        }

        public static void MoveHere()
        {
            if (TurnedOn() && Picked())
                Set(draft.points[selected], References.BodyCollider.transform.position);
        }

        public static void Delete()
        {
            if (!Picked())
                return;
            draft.points.RemoveAt(selected);
            selected = Mathf.Min(selected, draft.points.Count - 1);
        }

        public static void Select(int step)
        {
            if (draft.points.Count > 0)
                selected = (selected + step + draft.points.Count) % draft.points.Count;
        }

        public static void SetSize(int index)
        {
            size = index;
            if (On && selected >= 0 && selected < draft.points.Count)
                draft.points[selected].size = new[] { sizes[index].x, sizes[index].y, sizes[index].z };
        }

        public static void SetTouch(int index)
        {
            touch = index;
            if (On && selected >= 0 && selected < draft.points.Count)
                draft.points[selected].touch = touches[index];
        }

        private static bool TurnedOn()
        {
            if (On)
                return true;
            Notifications.SendFormat("red", Tag, "Turn on Trial Editor first.");
            return false;
        }

        private static bool Picked()
        {
            if (selected >= 0 && selected < draft.points.Count)
                return true;
            Notifications.SendFormat("red", Tag, "There is no checkpoint picked.");
            return false;
        }

        public static void AskClear() =>
            Prompt("Remove all checkpoints of the trial in the editor? Saved trials stay.", ("Remove", () =>
            {
                EndTest();
                draft = new Trial();
                selected = -1;
            }), ("Cancel", null));

        public static void Edit(Trial trial)
        {
            void Open()
            {
                EndTest();
                draft = Copy(trial);
                selected = draft.points.Count - 1;
                if (!On)
                    Manager.Toggle("Trial Editor");
                Trials.OpenPage();
                Notifications.SendFormat("green", Tag, $"Opened {trial.name}.");
            }
            if (draft.points.Count > 0 && draft.Id() != trial.Id())
                Prompt("The editor has another trial in it. Replace it?", ("Replace", Open), ("Cancel", null));
            else
                Open();
        }

        private static Trial Copy(Trial trial) => TrialStore.Read(TrialStore.Write(trial), new System.Collections.Generic.List<string>()).First();

        #region Testing and saving

        public static void Test()
        {
            if (!TurnedOn())
                return;
            if (draft.points.Count < 2)
            {
                Notifications.SendFormat("red", Tag, "Place a start and a finish first.");
                return;
            }
            string name = draft.name;
            if (string.IsNullOrEmpty(name))
                draft.name = "Test";
            tested = Copy(draft);
            draft.name = name;
            Trials.Test(tested);
        }

        private static void EndTest()
        {
            if (tested == null)
                return;
            Trials.Stop();
        }

        public static void Tested(int milliseconds)
        {
            float time = milliseconds / 1000f;
            draft.gold = Mathf.Round(time * 10.5f) / 10f;
            draft.silver = Mathf.Round(time * 13f) / 10f;
            draft.bronze = Mathf.Round(time * 18f) / 10f;
            tested = null;
            Notifications.SendFormat("green", Tag, $"Medals from your run: gold {draft.gold:0.0}s, silver {draft.silver:0.0}s, bronze {draft.bronze:0.0}s.");
        }

        public static void Cancel() => tested = null;

        public static void CycleDifficulty()
        {
            int next = (System.Array.IndexOf(Trial.Difficulties, draft.difficulty) + 1) % Trial.Difficulties.Length;
            draft.difficulty = Trial.Difficulties[next];
            Notifications.SendFormat("green", Tag, $"The difficulty is {draft.difficulty}.");
        }

        public static void AskMedals() =>
            Prompt($"How many seconds for gold? Silver and bronze follow from it. It is {draft.gold:0.0} now.", true, ("Done", () =>
            {
                if (float.TryParse(keyboardInput, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float seconds) && float.IsFinite(seconds) && seconds > 0f && seconds < 1800f)
                    Tested((int)(seconds / 1.05f * 1000f));
            }), ("Cancel", null));

        public static void AskSave()
        {
            if (draft.points.Count < 2)
            {
                Notifications.SendFormat("red", Tag, "Place a start and a finish first.");
                return;
            }
            Prompt("What should the trial be called?", true, ("Done", () =>
            {
                string name = Trial.Clean(keyboardInput, 32);
                if (name.Length == 0)
                    return;
                if (System.IO.File.Exists(TrialStore.PathOf(name)))
                    Prompt($"Replace the trial {name}?", ("Replace", () => Save(name)), ("Cancel", null));
                else
                    Save(name);
            }), ("Cancel", null));
        }

        private static void Save(string name)
        {
            draft.name = name;
            draft.author = Trial.Clean(iiMenu.Core.Networking.LocalPlayer?.NickName, 32);
            draft.map = Trials.MapName();
            draft.customMap = Trials.CustomMapName();
            string problem = Trial.Check(draft);
            if (problem != null)
            {
                Notifications.SendFormat("red", Tag, $"Could not save: {problem}.");
                return;
            }
            if (!TrialStore.Save(draft))
            {
                Notifications.SendFormat("red", Tag, "Could not save the trial.");
                return;
            }
            Notifications.SendFormat("green", Tag, $"Saved {name}.");
            Trials.Reload();
        }

        #endregion

        public static void Draw()
        {
            if (!On || Testing(null))
                return;
            for (int i = 0; i < draft.points.Count; i++)
            {
                bool last = i == draft.points.Count - 1 && i > 0;
                string touchName = draft.points[i].touch == "hand" ? "\n<size=60%>Hand</size>" : draft.points[i].touch == "body" ? "\n<size=60%>Body</size>" : "";
                TrialView.Box(draft.points[i], i == selected ? TrialView.White : i == 0 ? TrialView.Green : last ? TrialView.Yellow : TrialView.Blue, i == selected ? 1f : 0.6f, (i == 0 ? "Start" : last ? "Finish" : i.ToString()) + touchName);
            }
        }
    }
}
