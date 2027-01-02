/*
 * ii's Stupid Menu  Modules/Classes/Hands/ToggleGrip.cs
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

using iiMenu.Modules.Classes.Toys;
using iiMenu.Core;
using UnityEngine;

namespace iiMenu.Modules.Classes.Hands
{
    /// <summary>A button that stays pressed after you let go of it, until you press it again.</summary>
    public struct HoldButton
    {
        private enum Phase : byte { Free, Pressed, Kept, Ending }
        private Phase phase;

        public bool Held => phase == Phase.Pressed || phase == Phase.Kept;

        public float Step(float value, float press, float release)
        {
            switch (phase)
            {
                case Phase.Free when value >= press: phase = Phase.Pressed; break;
                case Phase.Pressed when value <= release: phase = Phase.Kept; break;
                case Phase.Kept when value >= press: phase = Phase.Ending; break;
                case Phase.Ending when value <= release: phase = Phase.Free; break;
            }
            return phase == Phase.Free ? value : phase == Phase.Ending ? 0f : 1f;
        }
    }

    public static class ToggleGrip
    {
        private const string User = "ToggleGrip";
        public static readonly string[] Choices = { "Grip", "Trigger", "Grip And Trigger", "Off" };
        public static readonly int[] Choice = new int[2];

        // Left grip, right grip, left trigger, right trigger
        private static readonly HoldButton[] buttons = new HoldButton[4];
        private static readonly float[] squeezed = new float[4];
        private static readonly GameObject[] icons = new GameObject[4];

        public static bool On { get; private set; }

        public static void Enable()
        {
            System.Array.Clear(buttons, 0, 4);
            System.Array.Clear(squeezed, 0, 4);
            ToyWorld.Use(User);
            On = true;
        }

        public static void Disable()
        {
            On = false;
            foreach (GameObject icon in icons)
                if (icon != null)
                    Object.DestroyImmediate(icon);
            ToyWorld.Drop(User);
        }

        public static void Read(ControllerInputPoller poller)
        {
            bool index = poller.controllerType == GorillaControllerType.INDEX;
            Step(0, ref poller.leftControllerGripFloat, index);
            Step(1, ref poller.rightControllerGripFloat, index);
            Step(2, ref poller.leftControllerIndexFloat, false);
            Step(3, ref poller.rightControllerIndexFloat, false);
        }

        // The same limits the game uses
        private static void Step(int button, ref float value, bool light)
        {
            squeezed[button] = value;
            int choice = Choice[button % 2];
            if (choice == 2 || choice == button / 2)
                value = light ? buttons[button].Step(value, 0.1f, 0.01f) : buttons[button].Step(value, 0.75f, 0.65f);
            else
                buttons[button] = default;
        }

        /// <summary>The menu uses grip and trigger for other things, so there only a real press counts.</summary>
        public static void OnlyReal(ref bool leftGrip, ref bool rightGrip, ref float leftTrigger, ref float rightTrigger)
        {
            leftGrip &= squeezed[0] > 0.65f || !buttons[0].Held;
            rightGrip &= squeezed[1] > 0.65f || !buttons[1].Held;
            if (buttons[2].Held)
                leftTrigger = squeezed[2];
            if (buttons[3].Held)
                rightTrigger = squeezed[3];
        }

        public static void Update()
        {
            if (!ToyPlayer.Ready)
                return;
            for (int i = 0; i < 4; i++)
            {
                bool show = buttons[i].Held;
                if (icons[i] == null)
                {
                    if (!show)
                        continue;
                    icons[i] = Icon(i >= 2);
                }
                if (icons[i].activeSelf != show)
                    icons[i].SetActive(show);
                if (!show)
                    continue;
                bool left = i % 2 == 0;
                ToyPlayer.Hand(left, out Vector3 hand, out _);
                Vector3 look = hand - ToyPlayer.Camera.position;
                if (look == Vector3.zero)
                    continue;
                Quaternion turn = Quaternion.LookRotation(look);
                float scale = ToyPlayer.Scale;
                icons[i].transform.SetPositionAndRotation(hand + (Vector3.up * 0.13f + turn * Vector3.right * (i < 2 ? -0.025f : 0.025f)) * scale, turn);
                icons[i].transform.localScale = Vector3.one * scale;
            }
        }

        // A closed fist for the grip, and one with a finger on a trigger for the trigger
        private static GameObject Icon(bool trigger)
        {
            Color32 skin = trigger ? ToyKit.Rgb(90, 190, 255) : ToyKit.Rgb(255, 170, 60), dark = trigger ? ToyKit.Rgb(30, 90, 140) : ToyKit.Rgb(140, 80, 20);
            ToyMesh mesh = new ToyMesh().Box(Vector3.zero, new Vector3(0.034f, 0.03f, 0.008f), dark, glow: true);
            for (int i = 0; i < 4; i++)
                mesh.Box(new Vector3(-0.0125f + i * 0.0083f, trigger && i == 0 ? 0.012f : 0.004f, -0.006f), new Vector3(0.0068f, trigger && i == 0 ? 0.034f : 0.02f, 0.008f), skin, glow: true);
            mesh.Box(new Vector3(-0.004f, -0.011f, -0.011f), new Vector3(0.024f, 0.007f, 0.007f), skin, glow: true);
            return mesh.Make("iiMenu_HeldButton", ToyWorld.Root);
        }
    }
}
