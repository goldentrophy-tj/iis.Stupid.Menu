/*
 * ii's Stupid Menu  Modules/Classes/Builders/NailGun.cs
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
using iiMenu.Modules.Classes.Phone;
using iiMenu.Modules.Classes.Toys;
using iiMenu.Core;
using iiMenu.Frontend;
using UnityEngine;

namespace iiMenu.Modules.Classes.Builders
{
    /// <summary>Shoots nails into the map that the game itself can climb.</summary>
    public sealed class NailGun : MonoBehaviour
    {
        private const string User = "Nail Gun";
        private const float Far = 40f, ShotGap = 0.16f;
        private static readonly Vector3 muzzle = new Vector3(0f, 0.03f, 0.22f);
        private static NailGun instance;

        private readonly Transform[] guns = new Transform[2];
        private readonly bool[] pressed = new bool[2], shown = new bool[2];
        private readonly float[] readyAt = new float[2], kick = new float[2];

        public static void Enable()
        {
            Builds.Use(User);
            ToyKit.Warm("buildersnail");
            instance = new GameObject("NailGun").AddComponent<NailGun>();
            instance.transform.SetParent(Builds.Root, false);
        }

        public static void Disable()
        {
            BuildNet.Show(BuildNet.NailLeft | BuildNet.NailRight, false);
            if (instance != null)
                DestroyImmediate(instance.gameObject);
            instance = null;
            Builds.Drop(User, BuildKind.Nail);
        }

        public static void Pose(Transform gun, Vector3 position, Quaternion rotation, float scale)
        {
            gun.SetPositionAndRotation(position, rotation);
            gun.localScale = Vector3.one * scale;
        }

        private void LateUpdate()
        {
            if (!ToyPlayer.Ready)
                return;
            bool desktop = !DesktopHands.InVR;
            for (int i = 0; i < 2; i++)
            {
                bool left = i == 0, free = !Builds.Riding && !ToyGrab.Busy[i] && !PhoneMount.HandBusy(left);
                bool show = free && (ToyPlayer.Grip(left) || desktop && !left && UI.IsMouseGripping());
                if (show != shown[i])
                {
                    shown[i] = show;
                    BuildNet.Show(left ? BuildNet.NailLeft : BuildNet.NailRight, show);
                    if (guns[i] == null)
                        guns[i] = BuildModels.NailGun(transform).transform;
                    guns[i].gameObject.SetActive(show);
                }
                bool trigger = ToyPlayer.Trigger(left) || desktop && !left && UI.IsMouseShooting(), shoot = trigger && !pressed[i];
                pressed[i] = trigger;
                if (!show)
                    continue;

                float scale = ToyPlayer.Scale;
                ToyPlayer.Hand(left, out Vector3 position, out Quaternion rotation);
                RaycastHit hit = default;
                Vector3 way = rotation * Vector3.forward;
                if (desktop)
                {
                    UI.AimGunAtMouse(out hit, ref way, ToyPlayer.MapMask);
                    if (hit.collider != null)
                        way = (hit.point - position).normalized;
                    rotation = Quaternion.LookRotation(way);
                }
                kick[i] = Mathf.MoveTowards(kick[i], 0f, Time.deltaTime * 6f);
                Pose(guns[i], position - way * (kick[i] * 0.05f * scale), rotation * Quaternion.Euler(-kick[i] * 14f, 0f, 0f), scale);
                if (!shoot || Time.time < readyAt[i])
                    continue;
                readyAt[i] = Time.time + ShotGap;
                kick[i] = 1f;
                Vector3 tip = position + rotation * muzzle * scale;
                if (!desktop)
                    Physics.Raycast(tip - way * (0.15f * scale), way, out hit, Far * scale, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore);
                Shoot(left, tip, way, hit, scale);
            }
        }

        private static void Shoot(bool left, Vector3 tip, Vector3 way, RaycastHit hit, float scale)
        {
            ToyWorld.Play("buildersnail", tip, 0.7f);
            ToyPlayer.Vibrate(left, 1.6f, 0.06f);
            ToyWorld.Puff(tip, way * (0.8f * scale), new Color(0.9f, 0.9f, 0.9f, 0.35f), 0.07f * scale, 0.25f);
            // Nothing holds a nail in the air or in something that drives away
            bool stuck = hit.collider != null && hit.collider.attachedRigidbody == null && hit.distance < Far * scale;
            ToyWorld.Trace(tip, hit.collider != null ? hit.point : tip + way * (Far * scale), new Color(1f, 0.9f, 0.6f, 0.5f), 0.01f, 0.06f);
            if (!stuck)
                return;
            Builds.Place(BuildKind.Nail, hit.point, Vector3.Slerp(hit.normal, -way, 0.4f).normalized);
            ToyWorld.Play("click", hit.point, 0.7f, 0.7f);
            ToyWorld.Sparks(hit.point, hit.normal, new Color(1f, 0.8f, 0.4f), 5, 1.6f * scale, 0.012f * scale, 0.25f);
        }
    }
}
