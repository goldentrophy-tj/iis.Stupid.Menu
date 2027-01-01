/*
 * ii's Stupid Menu  Modules/Categories/Regional/GhostReactorMods.cs
 * A mod menu for Gorilla Tag with over 2000+ mods
 *
 * Copyright (C) 2026  Goldentrophy Software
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

using Photon.Pun;
using iiMenu.Core;
using iiMenu.Libraries.Networking;
using iiMenu.Modules.Classes;
using System.Linq;
using UnityEngine;
using static iiMenu.Libraries.Networking.GameModes;
using Security = iiMenu.Core.Security;

namespace iiMenu.Modules.Categories.Regional
{
    public static class GhostReactorMods
    {
        public static void DestroyEntityGun()
        {
            GunLibrary.Point(NewPointer =>
            {
                if (Time.time > Overpowered.destroyDelay)
                {
                    GameEntity gameEntity = null;
                    float closestDist = float.MaxValue;

                    foreach (GameEntity entity in ManagerRegistry.GameEntityManager.entities)
                    {
                        if (entity != null)
                        {
                            float distance = Vector3.Distance(NewPointer.transform.position, entity.transform.position);
                            if (distance < 0.75f && distance < closestDist)
                            {
                                gameEntity = entity;
                                closestDist = distance;
                            }
                        }
                    }

                    if (gameEntity != null)
                    {
                        Overpowered.destroyDelay = Time.time + 0.02f;
                        if (Networking.IsMasterClient)
                        {
                            ManagerRegistry.GameEntityManager.photonView.RPC("DestroyItemRPC", RpcTarget.All, new[] { gameEntity.GetNetId() });
                            Security.RPCProtection();
                        }
                        else
                        {
                            gameEntity.RequestGrab(true, Vector3.zero, Quaternion.identity);
                            gameEntity.RequestThrow(true, References.BodyCollider.transform.position - (Vector3.up * 14f), Quaternion.identity, Vector3.zero, Vector3.zero);
                        }
                    }
                }
            });
        }

        public static void DestroyAllEnemies()
        {
            GameEntityManager manager = ManagerRegistry.GameEntityManager;
            if (manager == null)
                return;

            int[] enemyIds = manager.entities
                .Where(entity => entity != null && entity.GetComponent<GREnemy>() != null)
                .Select(entity => entity.GetNetId())
                .ToArray();

            if (enemyIds.Length > 0)
            {
                manager.photonView.RPC("DestroyItemRPC", RpcTarget.All, enemyIds);
                Security.RPCProtection();
            }
        }
    }
}
