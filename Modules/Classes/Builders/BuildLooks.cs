/*
 * ii's Stupid Menu  Modules/Classes/Builders/BuildLooks.cs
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
using iiMenu.Extensions;
using Photon.Pun;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Builders
{
    /// <summary>Shows the pogo sticks, nail guns and sparks of others.</summary>
    public static class BuildLooks
    {
        private const float Below = 0.7f, SparkGap = 0.05f;

        private sealed class Held
        {
            public GameObject pogo;
            public Transform[] parts;
            public readonly GameObject[] guns = new GameObject[2];
            public float sparkAt;

            public void Remove()
            {
                Object.Destroy(pogo);
                Object.Destroy(guns[0]);
                Object.Destroy(guns[1]);
            }
        }

        private static readonly Dictionary<int, Held> all = new Dictionary<int, Held>();
        private static readonly List<int> left = new List<int>();

        public static void Update()
        {
            if (BuildNet.Users.Count == 0 && all.Count == 0 || !ToyPlayer.Ready)
                return;
            left.Clear();
            foreach (int actor in all.Keys)
                if (!BuildNet.Users.TryGetValue(actor, out byte now) || now == 0)
                    left.Add(actor);
            foreach (int actor in left)
            {
                all[actor].Remove();
                all.Remove(actor);
            }
            foreach (KeyValuePair<int, byte> user in BuildNet.Users)
            {
                if (user.Value == 0)
                    continue;
                if (!all.TryGetValue(user.Key, out Held held))
                    all[user.Key] = held = new Held();
                VRRig rig = PhotonNetwork.InRoom ? Players.GetVRRigFromPlayer(PhotonNetwork.CurrentRoom.GetPlayer(user.Key)) : null;
                Show(held, rig, rig == null ? (byte)0 : user.Value);
            }
        }

        private static void Show(Held held, VRRig rig, byte look)
        {
            bool pogo = (look & BuildNet.HasPogo) != 0;
            if (pogo && held.pogo == null)
            {
                held.pogo = new GameObject("Pogo");
                held.pogo.transform.SetParent(Builds.Root, false);
                held.parts = BuildModels.Pogo(held.pogo.transform);
            }
            if (held.pogo != null && held.pogo.activeSelf != pogo)
                held.pogo.SetActive(pogo);
            for (int i = 0; i < 2; i++)
            {
                bool gun = (look & (i == 0 ? BuildNet.NailLeft : BuildNet.NailRight)) != 0;
                if (gun && held.guns[i] == null)
                    held.guns[i] = BuildModels.NailGun(Builds.Root);
                if (held.guns[i] == null)
                    continue;
                if (held.guns[i].activeSelf != gun)
                    held.guns[i].SetActive(gun);
                if (gun && ToyPlayer.RigHand(rig, i == 0, out Vector3 position, out Quaternion rotation))
                    NailGun.Pose(held.guns[i].transform, position, rotation, rig.scaleFactor);
            }
            if (rig == null)
                return;
            float scale = Mathf.Clamp(rig.scaleFactor, BuildRecord.Smallest, BuildRecord.Biggest);
            Vector3 body = rig.transform.position, foot = body + Vector3.down * (Below * scale);
            if (pogo && ToyPlayer.RigHand(rig, true, out Vector3 one, out _) && ToyPlayer.RigHand(rig, false, out Vector3 two, out _))
            {
                if (Physics.Raycast(body, Vector3.down, out RaycastHit ground, Below * scale, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                    foot = ground.point;
                BuildModels.PosePogo(held.parts, one, two, foot, scale);
            }
            if ((look & BuildNet.Grinds) == 0 || Time.time < held.sparkAt)
                return;
            held.sparkAt = Time.time + SparkGap;
            RailGrind.Sparks(body + Vector3.down * (0.35f * scale), rig.transform.forward, scale);
        }

        public static void Clear()
        {
            foreach (Held held in all.Values)
                held.Remove();
            all.Clear();
        }
    }
}
