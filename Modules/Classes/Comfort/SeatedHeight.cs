/*
 * ii's Stupid Menu  Modules/Classes/Comfort/SeatedHeight.cs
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
using GorillaLocomotion;
using HarmonyLib;
using iiMenu.Core;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Interface;
using System.Collections;
using UnityEngine;

namespace iiMenu.Modules.Classes.Comfort
{
    /// <summary>
    /// Puts your head higher above your hands. Raising the head and hands together does nothing, because you fall back until
    /// your hands or body touch the ground, so the hands go down instead. That ends up as the same pose, and the hands keep their speed.
    /// </summary>
    [HarmonyPatch(typeof(GTPlayer), nameof(GTPlayer.LateUpdate))]
    public static class SeatedHeight
    {
        public const int Limit = 30;
        // How far below the body the hands of someone standing go
        private const float Clearance = 0.18f;

        public static int Amount = 15;

        private static readonly Vector3[] tracked = new Vector3[2], written = new Vector3[2];
        private static bool enabled;
        private static float shown;
        private static Coroutine measuring;
        private static GameObject driver;

        // Right after the game has tracked the hands, so the menu and every mod see them where you do
        [DefaultExecutionOrder(-29000)]
        private sealed class Driver : MonoBehaviour
        {
            private void Update()
            {
                // A jump of the hands would throw you off the ground
                shown = Mathf.MoveTowards(shown, Amount * 0.01f, 0.25f * Time.deltaTime);
                Lower();
            }
        }

        public static void Enable()
        {
            enabled = true;
            shown = 0f;
            written[0] = written[1] = Vector3.positiveInfinity;
            if (driver == null)
            {
                driver = new GameObject("iiMenu_SeatedHeight", typeof(Driver));
                Object.DontDestroyOnLoad(driver);
            }
            Application.onBeforeRender -= Lower;
            Application.onBeforeRender += Lower;
        }

        public static void Disable()
        {
            enabled = false;
            Application.onBeforeRender -= Lower;
            if (driver != null) Object.Destroy(driver);
            driver = null;
            if (References.Player == null) return;
            for (int i = 0; i < 2; i++)
            {
                Transform hand = References.Player.GetControllerTransform(i == 0);
                if (hand != null && hand.localPosition.Equals(written[i])) hand.localPosition = tracked[i];
            }
        }

        // Before the long arm mods, in case the hands were tracked again since
        [HarmonyPriority(Priority.First)]
        private static void Prefix()
        {
            if (enabled) Lower();
        }

        // Also right before drawing, because the hands are tracked again there
        private static void Lower()
        {
            GTPlayer player = References.Player;
            if (player == null || !DesktopHands.InVR) return;
            for (int i = 0; i < 2; i++)
            {
                Transform hand = player.GetControllerTransform(i == 0);
                if (hand == null || hand.parent == null) continue;
                // Without tracking the hand still has what was written last, which already has the amount in it
                if (!hand.localPosition.Equals(written[i])) tracked[i] = hand.localPosition;
                hand.localPosition = tracked[i] + Offset(hand.parent, shown, player.scale);
                written[i] = hand.localPosition;
            }
        }

        /// <summary>In the space of the room. It grows with your size, but not with the longer arms of Steam Long Arms.</summary>
        public static Vector3 Offset(Transform room, float amount, float scale) => room.InverseTransformVector(room.up * (-Mathf.Min(amount, Limit * 0.01f) * scale));

        public static void Measure()
        {
            if (!DesktopHands.InVR)
            {
                Notifications.SendFormat("yellow", "SEATED", "You need a headset to measure your height.");
                return;
            }
            if (measuring == null) measuring = Coroutines.instance.StartCoroutine(Measuring());
        }

        private static IEnumerator Measuring()
        {
            Notifications.SendFormat("green", "SEATED", "Sit up straight and let both arms hang down. Measuring in 3 seconds.");
            yield return new WaitForSecondsRealtime(3f);

            float reach = 0f;
            int samples = 0;
            for (float end = Time.unscaledTime + 1f; Time.unscaledTime < end;)
            {
                yield return null;
                GTPlayer player = References.Player;
                if (player == null || References.MainCamera == null) continue;
                for (int i = 0; i < 2; i++)
                {
                    Transform hand = player.GetControllerTransform(i == 0);
                    Vector3 local = enabled && hand.localPosition.Equals(written[i]) ? tracked[i] : hand.localPosition;
                    local += hand.localRotation * (i == 0 ? player.LeftHandRef : player.RightHandRef).handOffset;
                    reach += (References.MainCamera.transform.localPosition.y - local.y) * hand.parent.lossyScale.y / Mathf.Max(player.scale, 0.01f);
                    samples++;
                }
            }
            measuring = null;
            if (samples == 0) yield break;

            reach /= samples;
            if (reach < 0.1f)
            {
                Notifications.SendFormat("yellow", "SEATED", "Your hands were too high. Let your arms hang down and try again.");
                yield break;
            }

            int amount = Needed(reach, References.Player._bodyInitialHeight - References.Player.bodyOffset.y);
            Manager.GetIndex("Change Seated Height").setSlider(amount);
            Notifications.SendFormat("green", "SEATED", amount == 0 ? "You already reach the ground, so nothing has to change." :
                $"Seated height is now {amount} cm.{(enabled ? "" : " Turn on Seated Height to use it.")}");
        }

        /// <summary>Centimeters missing between how far down your hands come and how far below the head the body ends.</summary>
        public static int Needed(float reach, float body) => Mathf.Clamp(Mathf.RoundToInt((body + Clearance - reach) * 100f), 0, Limit);
    }
}
