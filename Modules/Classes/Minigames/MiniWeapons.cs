/*
 * ii's Stupid Menu  Modules/Classes/Minigames/MiniWeapons.cs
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
using System;
using System.Collections.Generic;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minigames
{
    /// <summary>Puts the weapon of a round in your hand through the Weapon Sandbox, and gives back what you had after it.</summary>
    public static class MiniWeapons
    {
        private static int[] indexes;
        private static bool on, leftHand;
        private static int right, left;
        private static bool endless, push;
        private static ushort shotId;

        /// <summary>Where a weapon of MiniArms is in the Weapon Sandbox, or -1.</summary>
        public static int IndexOf(byte weapon)
        {
            if (indexes == null)
            {
                indexes = new int[MiniArms.Count];
                for (byte i = 0; i < indexes.Length; i++)
                    indexes[i] = i == MiniArms.None ? -1 : Array.FindIndex(ToyArsenal.All, one => one.name == MiniArms.Of(i).name);
            }
            return weapon < indexes.Length ? indexes[weapon] : -1;
        }

        private static bool SandboxOn => Manager.GetIndex(ToyHolder.User)?.enabled == true;

        /// <summary>Call every frame of a round, with None for empty hands.</summary>
        public static void Hold(MiniMatch match, byte weapon)
        {
            if (!on)
            {
                on = true;
                (right, left, endless, push) = (ToyHolder.RightWeapon, ToyHolder.LeftWeapon, ToyHolder.EndlessAmmo, ToyWorld.PushPlayer);
                ToyHolder.Locked = true;
                ToyHolder.EndlessAmmo = ToyWorld.PushPlayer = false;
                ToyNet.Round = (shot, from, to) => Shot(match, shot, from, to);
                ToyNet.RoundHit = match.HitMob;
            }
            if (!ToyHolder.Running)
                ToyHolder.Enable();

            bool leftGrip = ToyPlayer.Grip(true), rightGrip = ToyPlayer.Grip(false);
            if (leftGrip != rightGrip)
                leftHand = leftGrip;
            int index = IndexOf(weapon) + 1;
            ToyHolder.RightWeapon = leftHand ? 0 : index;
            ToyHolder.LeftWeapon = leftHand ? index : 0;
            if (!SandboxOn)
                ToyHolder.Update();
        }

        public static void Release()
        {
            if (!on)
                return;
            on = false;
            ToyNet.Round = null;
            ToyNet.RoundHit = null;
            ToyHolder.Locked = false;
            (ToyHolder.RightWeapon, ToyHolder.LeftWeapon, ToyHolder.EndlessAmmo, ToyWorld.PushPlayer) = (right, left, endless, push);
            if (!SandboxOn && ToyHolder.Running)
                ToyHolder.Disable();
            foreach (int owner in shooters)
                ToyShots.RemoveFrom(owner);
            shooters.Clear();
        }

        private static readonly HashSet<int> shooters = new HashSet<int>();

        private static void Shot(MiniMatch match, ToyWeapon shot, Vector3 from, Vector3 to)
        {
            for (byte weapon = 1; weapon < MiniArms.Count; weapon++)
                if (IndexOf(weapon) >= 0 && ToyArsenal.All[IndexOf(weapon)] == shot)
                {
                    match.Shoot(weapon, from - match.Origin, to - match.Origin);
                    return;
                }
        }

        /// <summary>The look of a shot of someone else in the round.</summary>
        public static void Show(int actor, byte weapon, Vector3 from, Vector3 to)
        {
            int index = IndexOf(weapon);
            if (index < 0)
                return;
            ToyWeapon shot = ToyArsenal.All[index];
            if (shot.fire != ToyFire.Shot)
            {
                ToyNet.ShowFired(shot, true, true, from, to);
                return;
            }
            Vector3 velocity = Vector3.ClampMagnitude(to - from, 90f);
            if (velocity.sqrMagnitude < 0.01f || ToyShots.CountOf(-actor) >= 12)
                return;
            // A bot only says where it aims
            if (actor >= MiniMatch.FirstBot)
                velocity = velocity.normalized * shot.shot.speed;
            shooters.Add(-actor);
            ToyShots.Launch(shot, from, Quaternion.LookRotation(velocity), velocity, 1f, -actor, ++shotId);
            ToyWorld.Play(shot.sound, from, 0.8f, shot.pitch, share: null);
        }
    }
}
