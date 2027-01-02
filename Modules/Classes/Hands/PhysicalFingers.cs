/*
 * ii's Stupid Menu  Modules/Classes/Hands/PhysicalFingers.cs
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
using HarmonyLib;
using iiMenu.Core;
using UnityEngine;

namespace iiMenu.Modules.Classes.Hands
{
    /// <summary>Your fingers stop at what they touch. Only the bones change, so others get the same finger values as always.</summary>
    public static class PhysicalFingers
    {
        private const float Thick = 0.011f, Near = 0.17f;
        private const int Steps = 8;
        private static readonly Collider[] found = new Collider[1];
        private static readonly bool[] near = new bool[2];
        private static readonly int[] checkedFrame = { -1, -1 };

        public static bool On;

        /// <summary>One finger as the game bends it, from the palm to the tip.</summary>
        public struct Finger
        {
            public Transform bone1, bone2, bone3;
            public Quaternion open1, open2, open3, closed1, closed2, closed3;
            public float tip;
        }

        private static int Mask => ToyPlayer.MapMask | ToyPlayer.PropMask;

        /// <summary>How far each bone may bend, from 0 to 1. The whole finger closes until it touches, then the outer bones go on around the thing.</summary>
        public static Vector3 Fit(in Finger finger, float wanted, float scale, int mask)
        {
            int goal = Mathf.CeilToInt(wanted * Steps), start = 0;
            // A hand that lies on something already starts touching, and a finger opens no further than that
            while (start < Steps && Blocked(finger, Curl(start, wanted), Curl(start, wanted), Curl(start, wanted), scale, mask, 1))
                start++;
            if (start == Steps)
                return Vector3.one * wanted;

            int first = start;
            while (first < goal && !Blocked(finger, Curl(first + 1, wanted), Curl(first + 1, wanted), Curl(first + 1, wanted), scale, mask, 1))
                first++;
            int second = first, third = first;
            while (second < goal && !Blocked(finger, Curl(first, wanted), Curl(second + 1, wanted), Curl(third + 1, wanted), scale, mask, 2))
                third = ++second;
            while (third < goal && !Blocked(finger, Curl(first, wanted), Curl(second, wanted), Curl(third + 1, wanted), scale, mask, 3))
                third++;
            return new Vector3(Curl(first, wanted), Curl(second, wanted), Curl(third, wanted));
        }

        private static float Curl(int step, float wanted) => step == Mathf.CeilToInt(wanted * Steps) ? wanted : step / (float)Steps;

        private static bool Blocked(in Finger finger, float curl1, float curl2, float curl3, float scale, int mask, int from)
        {
            Transform palm = finger.bone1.parent;
            Quaternion turn = palm.rotation * Quaternion.Lerp(finger.open1, finger.closed1, curl1);
            Vector3 at = finger.bone1.position, next = at + turn * finger.bone2.localPosition * scale;
            float thick = Thick * scale;
            if (from <= 1 && Touches(at, next, thick, mask))
                return true;
            at = next;
            turn *= Quaternion.Lerp(finger.open2, finger.closed2, curl2);
            if (finger.bone3 == null)
                return Touches(at, at + turn * Vector3.up * (finger.tip * scale), thick, mask);
            next = at + turn * finger.bone3.localPosition * scale;
            if (from <= 2 && Touches(at, next, thick, mask))
                return true;
            at = next;
            turn *= Quaternion.Lerp(finger.open3, finger.closed3, curl3);
            return Touches(at, at + turn * Vector3.up * (finger.tip * scale), thick, mask);
        }

        private static bool Touches(Vector3 from, Vector3 to, float thick, int mask) =>
            Physics.CheckCapsule(from, to, thick, mask, QueryTriggerInteraction.Ignore);

        private static bool IsNear(bool left, Transform palm, float scale)
        {
            int side = left ? 0 : 1;
            if (checkedFrame[side] == Time.frameCount)
                return near[side];
            checkedFrame[side] = Time.frameCount;
            return near[side] = Physics.OverlapSphereNonAlloc(palm.position, Near * scale, found, Mask, QueryTriggerInteraction.Ignore) > 0;
        }

        private static bool Bend(VRMap map, in Finger finger, float lerp, bool other)
        {
            VRRig rig = References.LocalRig;
            if (other || rig == null || finger.bone1 == null || finger.bone2 == null)
                return true;
            bool left = map == rig.leftIndex || map == rig.leftMiddle || map == rig.leftThumb;
            if (!left && map != rig.rightIndex && map != rig.rightMiddle && map != rig.rightThumb)
                return true;
            Transform palm = finger.bone1.parent;
            float scale = palm.lossyScale.x;
            if (!IsNear(left, palm, scale))
                return true;

            Vector3 curl = Fit(finger, Mathf.Clamp01(map.calcT), scale, Mask);
            finger.bone1.localRotation = Quaternion.Lerp(finger.bone1.localRotation, Quaternion.Lerp(finger.open1, finger.closed1, curl.x), lerp);
            finger.bone2.localRotation = Quaternion.Lerp(finger.bone2.localRotation, Quaternion.Lerp(finger.open2, finger.closed2, curl.y), lerp);
            if (finger.bone3 != null)
                finger.bone3.localRotation = Quaternion.Lerp(finger.bone3.localRotation, Quaternion.Lerp(finger.open3, finger.closed3, curl.z), lerp);
            return false;
        }

        [HarmonyPatch(typeof(VRMapIndex), nameof(VRMapIndex.LerpFinger))]
        public static class Index
        {
            private static bool Prefix(VRMapIndex __instance, float lerpValue, bool isOther) => !On || Bend(__instance, new Finger
            {
                bone1 = __instance.fingerBone1, bone2 = __instance.fingerBone2, bone3 = __instance.fingerBone3,
                open1 = __instance.startingAngle1Quat, open2 = __instance.startingAngle2Quat, open3 = __instance.startingAngle3Quat,
                closed1 = __instance.closedAngle1Quat, closed2 = __instance.closedAngle2Quat, closed3 = __instance.closedAngle3Quat,
                tip = 0.03f
            }, lerpValue, isOther);
        }

        [HarmonyPatch(typeof(VRMapMiddle), nameof(VRMapMiddle.LerpFinger))]
        public static class Middle
        {
            private static bool Prefix(VRMapMiddle __instance, float lerpValue, bool isOther) => !On || Bend(__instance, new Finger
            {
                bone1 = __instance.fingerBone1, bone2 = __instance.fingerBone2, bone3 = __instance.fingerBone3,
                open1 = __instance.startingAngle1Quat, open2 = __instance.startingAngle2Quat, open3 = __instance.startingAngle3Quat,
                closed1 = __instance.closedAngle1Quat, closed2 = __instance.closedAngle2Quat, closed3 = __instance.closedAngle3Quat,
                tip = 0.032f
            }, lerpValue, isOther);
        }

        [HarmonyPatch(typeof(VRMapThumb), nameof(VRMapThumb.LerpFinger))]
        public static class Thumb
        {
            private static bool Prefix(VRMapThumb __instance, float lerpValue, bool isOther) => !On || Bend(__instance, new Finger
            {
                bone1 = __instance.fingerBone1, bone2 = __instance.fingerBone2,
                open1 = __instance.startingAngle1Quat, open2 = __instance.startingAngle2Quat,
                closed1 = __instance.closedAngle1Quat, closed2 = __instance.closedAngle2Quat,
                tip = 0.025f
            }, lerpValue, isOther);
        }
    }
}
