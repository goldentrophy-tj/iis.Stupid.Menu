/*
 * ii's Stupid Menu  Modules/Classes/Hands/HandShortcuts.cs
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
using iiMenu.Core;
using iiMenu.Libraries.Controls;
using iiMenu.Libraries.Interface;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace iiMenu.Modules.Classes.Hands
{
    /// <summary>Shapes you draw and signs you make with your hands, as buttons for the keybinds of the menu.</summary>
    public static class HandShortcuts
    {
        private const string User = "HandShortcuts";
        public static readonly string[] Codes = { "Circle", "Zigzag", "Spiral", "Check Mark", "Thumbs Up", "Thumbs Down", "Point Up" }, DrawButtons = { "Grip And Trigger", "Trigger", "Primary", "Secondary" };
        private const int Shapes = 4;
        public static int DrawButton;
        public static float HoldTime = 0.6f;

        private sealed class Hand
        {
            public HandDrawing drawing;
            public HandSign sign;
            public Vector3 last;
            public float since, speed, lostAt;
            public bool counted;
        }

        private static readonly Hand[] hands = { new Hand(), new Hand() };
        private static readonly bool[] active = new bool[Codes.Length];
        private static bool known, live = true;

        public static bool On { get; private set; }

        public static void Enable()
        {
            ToyWorld.Use(User);
            foreach (Hand hand in hands)
            {
                hand.drawing = new HandDrawing(new Color(1f, 0.8f, 0.35f, 0.9f));
                hand.sign = HandSign.None;
                hand.counted = false;
            }
            On = true;
        }

        public static void Disable()
        {
            On = false;
            foreach (Hand hand in hands)
                hand.drawing?.Remove();
            System.Array.Clear(active, 0, active.Length);
            ToyWorld.Drop(User);
        }

        /// <summary>Called by the keybinds. They have to know the names even while this is off, because binds are saved with them.</summary>
        public static void Read(Dictionary<string, bool> inputs, Dictionary<string, bool> states)
        {
            if (!known)
                foreach (string code in Codes)
                    states[code] = false;
            known = true;
            if (!On && !live)
                return;
            live = On;
            for (int i = 0; i < Codes.Length; i++)
            {
                inputs[Codes[i]] = On && active[i];
                // A shape is only there for one frame. In hold mode it stays on until you draw it again.
                if (i < Shapes && Frontend.Settings.ToggleBindings)
                    active[i] = false;
            }
        }

        private static void Fire(int code, bool left)
        {
            active[code] = code >= Shapes || Frontend.Settings.ToggleBindings || !active[code];
            ToyPlayer.Vibrate(left, 1.5f, 0.1f);
            if (!Frontend.Settings.ModBindings.TryGetValue(Codes[code], out List<string> bound) || bound.Count == 0)
                Notifications.SendFormat("purple", "SHORTCUT", $"Nothing is bound to <color=green>{Codes[code]}</color>. Pick it in the Keybind Settings.");
        }

        public static void Update()
        {
            if (!ToyPlayer.Ready)
                return;
            bool free = Frontend.Settings.menu == null && !References.Player.isClimbing;
            for (int i = 0; i < 2; i++)
            {
                bool left = i == 0;
                Hand hand = hands[i];
                bool draws = free && !Spells.Uses(left) && (DesktopHands.InVR ? Draws(left) : !left && !Spells.On && DesktopHands.Key(Key.J));
                Vector3 tip = ToyPlayer.Finger(left);
                if (draws && !DesktopHands.InVR && !HandDrawing.MouseTip(out tip))
                    draws = false;
                if (hand.drawing.Step(draws, tip, out HandShape shape))
                {
                    if (shape != HandShape.None)
                        Fire((int)shape - 1, left);
                    else
                        ToyPlayer.Vibrate(left, 0.3f, 0.04f);
                }
                hand.drawing.Keep();
                if (DesktopHands.InVR)
                    Sign(hand, left, free);
            }
        }

        private static bool Draws(bool left) => DrawButton switch
        {
            0 => ToyPlayer.Grip(left) && ToyPlayer.Trigger(left) && !References.Player.IsHandTouching(left),
            1 => ToyPlayer.Trigger(left),
            2 => ToyPlayer.Primary(left),
            _ => ToyPlayer.Secondary(left)
        };

        private static void Sign(Hand hand, bool left, bool free)
        {
            ToyPlayer.Hand(left, out Vector3 at, out _);
            Vector3 beside = (at - ToyPlayer.Head) / ToyPlayer.Scale;
            hand.speed = Mathf.Lerp(hand.speed, (beside - hand.last).magnitude / Mathf.Max(Time.deltaTime, 0.001f), 0.25f);
            hand.last = beside;

            VRRig rig = References.LocalRig;
            ControllerInputPoller poller = References.InputPoller;
            HandSign sign = HandSign.None;
            if (free && rig.enabled && poller != null && !References.Player.IsHandTouching(left))
            {
                bool thumb = left ? poller.leftControllerPrimaryButtonTouch || poller.leftControllerSecondaryButtonTouch || poller.leftControllerPrimaryButton || poller.leftControllerSecondaryButton
                    : poller.rightControllerPrimaryButtonTouch || poller.rightControllerSecondaryButtonTouch || poller.rightControllerPrimaryButton || poller.rightControllerSecondaryButton;
                // The bones of the fingers point along their up
                sign = StrokeReader.Sign(thumb ? 1f : 0f, left ? poller.leftControllerIndexFloat : poller.rightControllerIndexFloat, left ? poller.leftControllerGripFloat : poller.rightControllerGripFloat,
                    (left ? rig.leftThumb : rig.rightThumb).fingerBone2.up.y, (left ? rig.leftIndex : rig.rightIndex).fingerBone3.up.y, hand.speed);
            }

            if (sign == hand.sign && sign != HandSign.None)
            {
                hand.lostAt = Time.time + 0.15f;
                if (hand.counted || Time.time < hand.since + HoldTime)
                    return;
                hand.counted = true;
                Fire(Shapes + (int)sign - 1, left);
                return;
            }
            // A short slip does not end a sign that counted
            if (hand.counted && Time.time < hand.lostAt)
                return;
            if (hand.counted)
                active[Shapes + (int)hand.sign - 1] = false;
            hand.counted = false;
            hand.sign = sign;
            hand.since = Time.time;
        }
    }
}
