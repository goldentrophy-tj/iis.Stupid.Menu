/*
 * ii's Stupid Menu  Modules/Classes/Comfort/SessionCoach.cs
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

using iiMenu.Modules.Classes.Movement;
using iiMenu.Modules.Classes.Toys;
using iiMenu.Libraries.Interface;
using System;
using UnityEngine;
using UnityEngine.XR;
using CommonUsages = UnityEngine.XR.CommonUsages;

namespace iiMenu.Modules.Classes.Comfort
{
    /// <summary>Counts how far a real hand moves and how often it swings.</summary>
    public sealed class HandMeter
    {
        private const float Shake = 0.01f, TopSpeed = 12f, SwingStart = 1.8f, SwingEnd = 0.9f;

        public float Meters { get; private set; }
        public int Swings { get; private set; }
        public float Effort { get; private set; }

        private Vector3 counted, last;
        private float speed;
        private bool seen, swinging;

        public void Step(Vector3 hand, float delta)
        {
            // A controller without tracking is reported at zero
            if (hand == Vector3.zero || delta <= 0f)
            {
                seen = false;
                return;
            }

            float now = Vector3.Distance(hand, last) / delta;
            last = hand;
            if (!seen || now > TopSpeed)
            {
                seen = true;
                swinging = false;
                speed = 0f;
                counted = hand;
                return;
            }

            speed = Mathf.Lerp(speed, now, 1f - Mathf.Exp(-delta / 0.05f));
            if (!swinging && speed > SwingStart) Swings++;
            swinging = speed > (swinging ? SwingEnd : SwingStart);

            // Lying still is never quite still, so only real movement counts
            float moved = Vector3.Distance(hand, counted);
            if (moved < Shake) return;
            counted = hand;
            Meters += moved;
            Effort += moved * speed * 0.1f;
        }
    }

    public static class SessionCoach
    {
        private const float TookBreak = 120f;

        /// <summary>Minutes, 0 is never.</summary>
        public static int PlayTime = 60, Rest = 30, Drink = 20, Stretch = 25;
        public static bool ShowOverlay = true;

        private static readonly string[] keys = { "Session", "Hands", "Swings", "Effort" };
        private static readonly string[] actions = { "rest for a moment", "drink some water", "stretch your arms and neck" };
        private static readonly float[] since = new float[3];
        private static HandMeter left, right;
        private static float played, away, overTime, nextSecond, pace, lastEffort;
        private static bool running;

        public static void Enable()
        {
            running = true;
            Restart();
        }

        public static void Disable()
        {
            running = false;
            Hide();
        }

        public static void Restart()
        {
            left = new HandMeter();
            right = new HandMeter();
            played = away = overTime = nextSecond = pace = lastEffort = 0f;
            Array.Clear(since, 0, since.Length);
        }

        public static void Update()
        {
            float delta = Mathf.Min(Time.unscaledDeltaTime, 0.5f);
            bool vr = DesktopHands.InVR;
            if (vr)
            {
                left.Step(ControllerInputPoller.DevicePosition(XRNode.LeftHand), Time.unscaledDeltaTime);
                right.Step(ControllerInputPoller.DevicePosition(XRNode.RightHand), Time.unscaledDeltaTime);
            }

            nextSecond -= delta;
            if (nextSecond > 0f) return;
            float second = 1f - nextSecond;
            nextSecond = 1f;
            Second(second, vr && InputDevices.GetDeviceAtXRNode(XRNode.Head).TryGetFeatureValue(CommonUsages.userPresence, out bool worn) && !worn);
            if (ShowOverlay) Show(vr);
            else Hide();
        }

        private static void Second(float passed, bool resting)
        {
            if (resting)
            {
                away += passed;
                if (away >= TookBreak) Array.Clear(since, 0, since.Length);
                return;
            }

            away = 0f;
            played += passed;
            float effort = left.Effort + right.Effort;
            pace = Mathf.Lerp(pace, (effort - lastEffort) / passed * 60f, 1f - Mathf.Exp(-passed / 30f));
            lastEffort = effort;

            if (PlayTime > 0 && played >= PlayTime * 60f)
            {
                overTime -= passed;
                if (overTime <= 0f)
                {
                    overTime = 600f;
                    Remind($"You have played for {Clock(played)}. Your play time is over, take a long break.");
                    Array.Clear(since, 0, since.Length);
                    return;
                }
            }
            else overTime = 0f;

            string due = Due(since, passed, Rest, Drink, Stretch);
            if (due != null) Remind(due);
        }

        /// <summary>One message for everything that is due, or null.</summary>
        public static string Due(float[] since, float passed, int rest, int drink, int stretch)
        {
            string text = null;
            for (int i = 0; i < since.Length; i++)
            {
                int every = i == 0 ? rest : i == 1 ? drink : stretch;
                since[i] += passed;
                if (every <= 0 || since[i] < every * 60f) continue;
                since[i] = 0f;
                text = text == null ? actions[i] : $"{text}, {actions[i]}";
            }
            return text == null ? null : $"Time to {text}.";
        }

        private static void Remind(string text)
        {
            Notifications.SendFormat("green", "COACH", text, 10000);
            if (!DesktopHands.InVR || !ToyPlayer.Ready) return;
            ToyPlayer.Vibrate(true, 0.5f, 0.2f);
            ToyPlayer.Vibrate(false, 0.5f, 0.2f);
        }

        private static void Show(bool vr)
        {
            Notifications.information[keys[0]] = PlayTime > 0 ? $"{Clock(played)} / {Clock(PlayTime * 60f)}" : Clock(played);
            if (!vr) return;
            Notifications.information[keys[1]] = Length(left.Meters + right.Meters);
            Notifications.information[keys[2]] = (left.Swings + right.Swings).ToString();
            Notifications.information[keys[3]] = $"{Mathf.RoundToInt(left.Effort + right.Effort)} ({PaceName(pace)})";
        }

        private static void Hide()
        {
            foreach (string key in keys)
                Notifications.information.Remove(key);
        }

        public static void Summary()
        {
            if (!running)
            {
                Notifications.SendFormat("yellow", "COACH", "Turn on Session Coach first.");
                return;
            }
            Notifications.SendFormat("green", "COACH", $"You played for {Clock(played)}. Your left hand moved {Length(left.Meters)} with {left.Swings} swings, your right hand {Length(right.Meters)} with {right.Swings}. Effort score {Mathf.RoundToInt(left.Effort + right.Effort)}.", 10000);
        }

        public static string PaceName(float pace) => pace < 8f ? "Resting" : pace < 25f ? "Easy" : pace < 60f ? "Steady" : "Hard";
        public static string Length(float meters) => meters < 1000f ? $"{meters:0} m" : $"{meters / 1000f:0.00} km";
        public static string Clock(float seconds) => $"{(int)seconds / 3600}:{(int)seconds / 60 % 60:00}:{(int)seconds % 60:00}";
    }
}
