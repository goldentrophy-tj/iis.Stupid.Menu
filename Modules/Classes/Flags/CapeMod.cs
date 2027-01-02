/*
 * ii's Stupid Menu  Modules/Classes/Flags/CapeMod.cs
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
using iiMenu.Modules.Classes.Toys;
using Photon.Pun;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace iiMenu.Modules.Classes.Flags
{
    /// <summary>Your drawing as a cape on your back, and the capes of others who have this on.</summary>
    public static class CapeMod
    {
        public const string User = "Cape";
        private const int Most = 8;
        private const float SeenFrom = 40f;

        private static readonly Dictionary<int, Cape> others = new Dictionary<int, Cape>();
        private static readonly List<(float away, int actor, VRRig rig)> near = new List<(float, int, VRRig)>();
        private static Cape own;
        private static bool on;
        private static float sortAt;

        public static bool Wearing => on && ToyWorld.Exists && ToyWorld.Uses(User);

        public static void Enable() => on = true;

        public static void Disable()
        {
            on = false;
            if (!ToyWorld.Uses(User))
                return;
            own?.Remove();
            own = null;
            foreach (Cape cape in others.Values)
                cape.Remove();
            others.Clear();
            near.Clear();
            ArtNet.Drop(User);
            ArtStore.Close();
            ToyWorld.Drop(User);
        }

        public static void Left(int actor)
        {
            if (!others.TryGetValue(actor, out Cape cape))
                return;
            cape.Remove();
            others.Remove(actor);
        }

        public static void Update()
        {
            if (!on || !ToyPlayer.Ready)
                return;
            if (!ToyWorld.Uses(User))
            {
                ToyWorld.Use(User);
                ArtStore.Open();
                ArtNet.Use(User);
                ArtStore.Show();
            }
            ArtNet.Update();
            if (Time.deltaTime <= 0f || ArtStore.Material == null)
                return;

            own ??= new Cape();
            own.Update(References.LocalRig, ArtStore.Drawn, Time.deltaTime, 0f);
            if (Time.unscaledTime > sortAt)
            {
                sortAt = Time.unscaledTime + 0.5f;
                Sort();
            }
            foreach ((float away, int actor, VRRig rig) in near)
            {
                if (rig == null || !ArtNet.Looks.TryGetValue(actor, out ArtNet.Look look) || (look.mode & FlagArt.AsCape) == 0)
                {
                    Left(actor);
                    continue;
                }
                if (!others.TryGetValue(actor, out Cape cape))
                    others[actor] = cape = new Cape();
                cape.Update(rig, look.Kind, Time.deltaTime, away);
            }
        }

        private static void Sort()
        {
            near.Clear();
            if (PhotonNetwork.InRoom)
                foreach (KeyValuePair<int, ArtNet.Look> look in ArtNet.Looks)
                {
                    if ((look.Value.mode & FlagArt.AsCape) == 0)
                        continue;
                    Photon.Realtime.Player player = PhotonNetwork.CurrentRoom.GetPlayer(look.Key);
                    VRRig rig = player == null ? null : Players.GetVRRigFromPlayer(player);
                    float away = rig == null ? float.MaxValue : Vector3.Distance(rig.transform.position, ToyPlayer.Camera.position);
                    if (away < SeenFrom * Mathf.Max(1f, rig == null ? 1f : rig.scaleFactor))
                        near.Add((away, look.Key, rig));
                }
            near.Sort((one, two) => one.away.CompareTo(two.away));
            if (near.Count > Most)
                near.RemoveRange(Most, near.Count - Most);
            foreach (int actor in others.Keys.ToArray())
                if (near.All(one => one.actor != actor))
                    Left(actor);
        }
    }
}
