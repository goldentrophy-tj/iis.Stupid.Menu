/*
 * ii's Stupid Menu  Modules/Classes/Phone/PhoneMount.cs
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
using GorillaLocomotion;
using GorillaLocomotion.Climbing;
using UnityEngine;
using UnityEngine.XR;

namespace iiMenu.Modules.Classes.Phone
{
    /// <summary>The clip on the waist that holds a phone. Sides are 0 for none, 1 for left and 2 for right.</summary>
    public sealed class PhoneMount
    {
        // Between the spots the game keeps its own items in: the chest, the back and the forearms
        private const float Turn = 38f, Tilt = 32f, Out = 0.151f, Up = 0.07f;
        private const float Near = 0.3f, ThrownAt = 2.5f;
        private static readonly Vector3 bodyRest = new Vector3(0f, -0.389f, -0.006f), hinge = new Vector3(0f, -0.1f, 0.019f), paddle = hinge + Quaternion.Euler(180f + Tilt, 0f, 0f) * new Vector3(0f, -0.022f, 0.009f);
        public static readonly Quaternion InHand = Quaternion.Euler(35f, 0f, 0f);

        private GameObject clip;
        private bool near;
        private float looseFor;
        private int lastSide;

        /// <summary>The middle of someone's body and which way it faces.</summary>
        public static void Waist(VRRig rig, out Vector3 position, out Quaternion rotation, out float scale)
        {
            Transform root = rig.transform, body = root.Find("rig/body_pivot/body");
            Vector3 middle = body == null ? bodyRest : root.InverseTransformPoint(body.position), from = root.position;
            Quaternion lean = body == null ? Quaternion.identity : Quaternion.Inverse(root.rotation) * body.rotation, facing = root.rotation;
            scale = rig.scaleFactor;
            if (rig == References.LocalRig)
            {
                // Your own rig moves later in the frame, and some mods leave it behind, so this works out where it will be
                scale = ToyPlayer.Scale;
                facing = GTPlayerTransform.BodyRotation;
                from = ToyPlayer.Camera.position + ToyPlayer.Camera.rotation * rig.head.trackingPositionOffset * scale;
            }

            position = from + facing * middle * scale;
            rotation = facing * lean;
        }

        /// <summary>Where a phone hangs on this player. Size is how big the phone is in the world.</summary>
        public static void Place(VRRig rig, int side, float size, out Vector3 position, out Quaternion rotation)
        {
            Waist(rig, out Vector3 waist, out Quaternion facing, out float scale);
            Quaternion turned = facing * Quaternion.Euler(0f, side == 1 ? -Turn : Turn, 0f);
            // The bottom of the phone points up, so it is the right way around when you look down at it
            rotation = turned * Quaternion.LookRotation(Quaternion.Euler(-Tilt, 0f, 0f) * Vector3.back, Vector3.down);
            position = waist + turned * new Vector3(0f, Up, Out) * scale - rotation * paddle * size;
        }

        /// <summary>The game is already using this hand, or would climb with it.</summary>
        public static bool HandBusy(bool left)
        {
            EquipmentInteractor hands = ManagerRegistry.EquipmentInteractor;
            if (hands == null)
                return false;
            XRNode node = left ? XRNode.LeftHand : XRNode.RightHand;
            GorillaHandClimber climber = left ? hands.LeftClimber : hands.RightClimber;
            return hands.GetIsHolding(node) || hands.builderPieceInteractor.GetIsHolding(node) || GamePlayerLocal.IsHandHolding(node) || climber.isClimbingOrGrabbing || climber.GetClosestClimbable() != null;
        }

        /// <summary>True when a phone that is not on the mount should go back to it.</summary>
        public bool Takes(Transform phone, int hand, int letGoBy, Vector3 velocity)
        {
            int side = PhoneLook.Spot;
            bool changed = side != lastSide;
            lastSide = side;
            if (side == 0)
                return false;

            float scale = ToyPlayer.Scale;
            Place(References.LocalRig, side, phone.localScale.x, out Vector3 spot, out _);
            float away = Vector3.Distance(phone.position, spot) / scale;
            if (hand >= 0)
            {
                bool was = near;
                near = away < (near ? Near * 1.2f : Near);
                if (near && !was)
                    Buzz(hand, 0.3f);
                looseFor = 0f;
                return false;
            }
            if (letGoBy >= 0 && away < Near * 1.2f && (velocity - ToyPlayer.Velocity).magnitude < ThrownAt * scale)
            {
                Buzz(letGoBy, 0.7f);
                return Click(spot);
            }

            looseFor += Time.deltaTime;
            // Someone may still be using it where it lies
            for (int i = 0; i < 2; i++)
            {
                ToyPlayer.Hand(i == 0, out Vector3 at, out _);
                if (Vector3.Distance(at, phone.position) < 0.35f * scale)
                    looseFor = 0f;
            }
            if (!changed && looseFor < 5f && away < 20f)
                return false;
            Buzz(side - 1, 0.4f);
            return Click(spot);
        }

        /// <summary>The phone was just taken, so it is still in range.</summary>
        public void Taken() => near = true;

        private static void Buzz(int hand, float strength)
        {
            if (PhoneLook.Vibrate)
                ToyPlayer.Vibrate(hand == 0, strength, 0.05f);
        }

        private bool Click(Vector3 spot)
        {
            looseFor = 0f;
            if (PhoneLook.Volume > 0f)
                ToyWorld.Play("click", spot, 0.5f * PhoneLook.Volume, 0.9f);
            return true;
        }

        /// <summary>Puts the clip on a player, and the phone too when there is one. Side 0 hides the clip.</summary>
        public void Show(VRRig rig, int side, float size, Transform phone)
        {
            bool shown = side > 0 && rig != null;
            if (clip == null && shown)
                clip = Build();
            if (clip != null && clip.activeSelf != shown)
                clip.SetActive(shown);
            if (!shown)
                return;
            Place(rig, side, size, out Vector3 position, out Quaternion rotation);
            clip.transform.localScale = Vector3.one * size;
            clip.transform.SetPositionAndRotation(position, rotation);
            if (phone != null)
                phone.SetPositionAndRotation(position, rotation);
        }

        private static GameObject Build()
        {
            const float wide = PhoneCase.Width * 0.5f, thick = PhoneCase.Thick * 0.5f;
            Color32 black = ToyKit.Rgb(24, 25, 29), rim = ToyKit.Rgb(72, 76, 86), metal = ToyKit.Rgb(150, 154, 164);
            ToyMesh mesh = new ToyMesh().Box(new Vector3(0f, -0.03f, thick + 0.0035f), new Vector3(0.07f, 0.155f, 0.004f), black, 0.9f, 0.96f)
                .Box(new Vector3(0f, -0.035f, thick + 0.0045f), new Vector3(PhoneCase.Width + 0.012f, 0.05f, 0.005f), black);
            for (int side = -1; side < 2; side += 2)
                mesh.Box(new Vector3(side * (wide + 0.0035f), -0.035f, 0.0005f), new Vector3(0.005f, 0.05f, thick * 2f + 0.007f), rim)
                    .Box(new Vector3(side * (wide + 0.0015f), -0.035f, -thick - 0.0025f), new Vector3(0.009f, 0.044f, 0.0025f), rim)
                    .Box(new Vector3(side * 0.017f, hinge.y, thick + 0.009f), new Vector3(0.007f, 0.018f, 0.012f), rim);
            return mesh.Tube(hinge + Vector3.left * 0.024f, hinge + Vector3.right * 0.024f, 0.0055f, 0.0055f, metal, 10)
                .At(hinge, new Vector3(180f + Tilt, 0f, 0f)).Box(new Vector3(0f, -0.022f, 0.0065f), new Vector3(0.05f, 0.062f, 0.005f), rim, 0.94f, 0.95f)
                .Make("iiMenu_PhoneClip", ToyWorld.Root);
        }

        public void Free()
        {
            if (clip != null)
                Object.Destroy(clip);
        }
    }
}
