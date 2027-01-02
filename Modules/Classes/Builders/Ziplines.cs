/*
 * ii's Stupid Menu  Modules/Classes/Builders/Ziplines.cs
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
using GorillaLocomotion.Gameplay;
using iiMenu.Core;
using UnityEngine;

namespace iiMenu.Modules.Classes.Builders
{
    /// <summary>Puts up cables and rails: one shot for each end.</summary>
    public sealed class Ziplines
    {
        private const string ZiplineUser = "Zipline Builder", RailUser = "Rail Builder";
        private static readonly Ziplines cables = new Ziplines(BuildKind.Zipline), rails = new Ziplines(BuildKind.Rail);
        private static GorillaZiplineSettings settings;
        private static float speed = 12f;

        private readonly BuildKind kind;
        private Vector3? first;
        private GameObject preview;
        private bool pressed;

        private Ziplines(BuildKind kind) => this.kind = kind;

        public static float Speed
        {
            set
            {
                speed = value;
                if (settings != null)
                    settings.maxSpeed = settings.maxFrictionSpeed = value;
            }
        }

        public static GorillaZiplineSettings Settings
        {
            get
            {
                if (settings == null)
                {
                    settings = ScriptableObject.CreateInstance<GorillaZiplineSettings>();
                    settings.hideFlags = HideFlags.HideAndDontSave;
                    settings.maxSlideVolume = 0.5f;
                    Speed = speed;
                }
                return settings;
            }
        }

        public static void EnableZiplines()
        {
            Builds.Use(ZiplineUser);
            ToyKit.Warm("builderszip");
        }

        public static void UpdateZiplines() => cables.Aim();

        public static void DisableZiplines()
        {
            cables.Cancel();
            Builds.Drop(ZiplineUser, BuildKind.Zipline);
        }

        public static void EnableRails() => Builds.Use(RailUser);
        public static void UpdateRails() => rails.Aim();

        public static void DisableRails()
        {
            rails.Cancel();
            Builds.Drop(RailUser, BuildKind.Rail);
        }

        private void Cancel()
        {
            first = null;
            pressed = false;
            if (preview != null)
                Object.Destroy(preview);
        }

        private void Aim()
        {
            if (!ToyPlayer.Ready || !Builds.On)
                return;
            if (Builds.Riding || References.Player.isClimbing || !DesktopHands.InVR && Builds.Moving || DesktopHands.InVR && PhoneMount.HandBusy(GunLibrary.SwapGunHand))
            {
                if (preview != null)
                    preview.SetActive(false);
                return;
            }
            GunLibrary.Aim(gun => Point(gun.Ray), new GunLibrary.GunSettings { layerMask = ToyPlayer.MapMask, onRelease = Cancel });
        }

        private void Point(RaycastHit hit)
        {
            bool trigger = GunLibrary.GetGunInput(true), shoot = trigger && !pressed;
            pressed = trigger;
            if (hit.collider == null)
                return;
            float scale = Mathf.Clamp(ToyPlayer.Scale, BuildRecord.Smallest, BuildRecord.Biggest);
            Vector3 end = hit.point + hit.normal * ((kind == BuildKind.Rail && hit.normal.y > 0.5f ? BuildModels.RailHeight : 0.03f) * scale);
            if (first.HasValue)
            {
                if (preview == null)
                    preview = BuildModels.String(Builds.Root);
                Vector3 line = end - first.Value;
                preview.SetActive(line.sqrMagnitude > 0.0001f);
                if (line.sqrMagnitude > 0.0001f)
                    preview.transform.SetPositionAndRotation(first.Value, Quaternion.LookRotation(line));
                preview.transform.localScale = new Vector3(scale, scale, line.magnitude);
            }
            if (!shoot)
                return;

            if (hit.collider.attachedRigidbody != null)
            {
                ToyPlayer.Error("That moves, so nothing can hang on it.");
                return;
            }
            ToyWorld.Play("clang", hit.point, 0.5f);
            ToyPlayer.Vibrate(GunLibrary.SwapGunHand, 1f, 0.06f);
            if (!first.HasValue)
            {
                first = end;
                return;
            }
            float length = Vector3.Distance(first.Value, end), most = BuildRecord.Longest(kind);
            if (length > most)
            {
                ToyPlayer.Error($"That is {length:0} m. The most is {most:0} m.");
                return;
            }
            if (length < BuildRecord.ShortestLine * scale)
                return;
            Builds.Place(kind, first.Value, end);
            Cancel();
            pressed = true;
        }
    }
}
