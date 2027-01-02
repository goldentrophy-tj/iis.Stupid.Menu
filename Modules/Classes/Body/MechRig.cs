/*
 * ii's Stupid Menu  Modules/Classes/Body/MechRig.cs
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
using iiMenu.Libraries.Interface;
using iiMenu.Libraries.Networking;
using iiMenu.Modules.Categories;
using UnityEngine;
using UnityEngine.InputSystem;
using static iiMenu.Frontend.Settings;
using static iiMenu.Libraries.Controls.Controllers;

namespace iiMenu.Modules.Classes.Body
{
    /// <summary>
    /// Makes you the head of a mech. Its chest and its two arms are gorillas too, either your own rig sent from every
    /// place in turn, or three photon bots.
    /// </summary>
    public static class MechRig
    {
        public static readonly string[] ModeNames = { "Double Rig", "Photon Bots" };
        public static int Mode;

        public static bool Enabled { get; private set; }

        private const float PlayerReach = 0.7f;
        private static readonly Vector3 PlayerShoulder = new Vector3(0.13f, -0.026f, -0.027f);
        private static readonly Vector3 Rest = new Vector3(0.75f, -0.75f, 0.45f);

        private static bool UsesBots => Mode == 1;

        private static readonly HumanRig.Part[] shown = { new HumanRig.Part(), new HumanRig.Part(), new HumanRig.Part() };
        private static readonly HumanBody.Rig[] parts = new HumanBody.Rig[3];
        private static readonly Vector3[] hands = new Vector3[2];
        private static readonly float[] grips = new float[2];
        private static float nextSend;
        private static int turn;
        private static bool warned;

        public static void Enable()
        {
            if (Manager.GetIndex("Human Rig").enabled)
                Manager.Toggle("Human Rig");

            Enabled = true;
            warned = false;
            hands[0] = Mirror(Rest);
            hands[1] = Rest;
            HumanRig.HoldUp();
        }

        public static void Disable()
        {
            Enabled = false;
            foreach (HumanRig.Part part in shown)
                part.Remove();
            HumanRig.LetGo();
        }

        public static void Update()
        {
            VRRig rig = References.LocalRig;
            if (rig == null) return;

            HumanRig.Look();
            rig.enabled = false;

            Animator dancer = HumanRig.Emoting ? Categories.Movement.FortniteEmotes.Body : null;
            Quaternion look = References.HeadCollider.transform.rotation;
            HumanBody.Rig pilot = dancer != null ? HumanBody.Top(dancer) : new HumanBody.Rig
            {
                position = References.HeadCollider.transform.position + Vector3.down * HumanRig.EyeHeight,
                rotation = Quaternion.Euler(0f, HumanRig.TurnBody(), 0f)
            };
            if (dancer == null)
                pilot.head = Quaternion.Inverse(pilot.rotation) * look;

            parts[0] = MechBody.Chest(pilot.position, pilot.rotation);
            for (int i = 0; i < 2; i++)
            {
                bool left = i == 0;
                Vector3 target = Target(pilot, left, dancer != null, out Quaternion wrist);
                parts[i + 1] = MechBody.Limb(parts[0], left, target, wrist, grips[i]);
            }

            MechBody.HoldOn(ref pilot, pilot.rotation);
            HumanRig.Pose(rig, pilot);
            Send(rig);

            for (int i = 0; i < parts.Length; i++)
                shown[i].Show(rig, parts[i], UsesBots, shown);
        }

        private static Vector3 Mirror(Vector3 point) => new Vector3(-point.x, point.y, point.z);

        // The arms do what your own arms do, only bigger. On PC they hang until you punch with the mouse.
        private static Vector3 Target(HumanBody.Rig pilot, bool left, bool dancing, out Quaternion wrist)
        {
            int i = left ? 0 : 1;
            float blend = 1f - Mathf.Exp(-14f * Time.deltaTime);
            wrist = pilot.rotation;

            if (dancing || HumanRig.InVR)
            {
                Vector3 hand;
                float grip = 0f;
                if (dancing)
                {
                    HumanBody.Arm arm = left ? pilot.left : pilot.right;
                    hand = pilot.position + pilot.rotation * arm.position;
                }
                else
                {
                    Transform controller = References.Player.GetControllerTransform(left);
                    hand = controller.position;
                    wrist = controller.rotation;
                    grip = Mathf.Max((left ? leftGrab : rightGrab) ? 1f : 0f, left ? leftTrigger : rightTrigger);
                }

                grips[i] = Mathf.Lerp(grips[i], grip, blend);
                Vector3 shoulder = pilot.position + pilot.rotation * (left ? Mirror(PlayerShoulder) : PlayerShoulder);
                Vector3 target = MechBody.Socket(parts[0], left) + (hand - shoulder) * (MechBody.Reach / PlayerReach);
                hands[i] = Quaternion.Inverse(pilot.rotation) * (target - pilot.position);
                return target;
            }

            bool punch = !menu && Mouse.current != null && (left ? Mouse.current.leftButton : Mouse.current.rightButton).isPressed;
            Transform head = References.HeadCollider.transform;
            Vector3 rest = left ? Mirror(Rest) : Rest;
            Vector3 wanted = punch ? Quaternion.Inverse(pilot.rotation) * (head.position + head.forward * 3f - pilot.position) : rest;
            if (punch)
                wanted = Vector3.ClampMagnitude(wanted, 1.6f);

            hands[i] = Vector3.Lerp(hands[i], wanted, blend);
            grips[i] = Mathf.Lerp(grips[i], punch ? 1f : 0f, blend);
            return pilot.position + pilot.rotation * hands[i];
        }

        private static void Send(VRRig rig)
        {
            if (Time.unscaledTime < nextSend) return;
            nextSend = Time.unscaledTime + 1f / Mathf.Max(1f, UsesBots ? HumanRig.BotRate : HumanRig.DoubleRigRate);

            if (UsesBots)
            {
                WarnAboutBots();
                for (int i = 0; i < parts.Length; i++)
                    HumanRig.SendToBot(HumanRig.Pack(rig, parts[i], i));

                if (Core.Networking.InRoom)
                    Serialization.SendSerialize(rig.GetPhotonView());
                return;
            }

            if (!Core.Networking.InRoom) return;
            turn = (turn + 1) % (parts.Length + 1);
            HumanRig.SendFrom(rig, turn == 0 ? (HumanBody.Rig?)null : parts[turn - 1], false);
        }

        private static void WarnAboutBots()
        {
            if (warned) return;
            warned = true;

            int bots = PhotonBots.Enabled && PhotonBots.ConnectedCount > 0 ? PhotonBots.ConnectedCount : ExternalPhotonBots.Enabled ? ExternalPhotonBots.BotCount : 0;
            if (bots < parts.Length)
                Notifications.SendFormat("yellow", "MECH", $"The mech needs {parts.Length} Internal or External Photon Bots, one for the body and two for the arms. You have {bots}.");
        }
    }
}
