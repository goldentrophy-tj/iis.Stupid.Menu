/*
 * ii's Stupid Menu  Modules/Categories/Fun.Monsters.cs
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

using GorillaTag;
using GorillaTagScripts;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Interface;
using iiMenu.Modules.Classes;
using System;
using System.Linq;
using UnityEngine;
using static iiMenu.Extensions.GameObj;
using static iiMenu.Extensions.Players;
using static iiMenu.Libraries.Controls.Controllers;
using static iiMenu.Modules.Classes.GunLibrary;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Categories
{
    public static partial class Fun
    {
        public static void SlowMonsters()
        {
            foreach (MonkeyeAI monkeyeAI in GetAllType<MonkeyeAI>())
            {
                if (!Networking.IsMasterClient) { Notifications.SendFormat("red", "ERROR", "You are not master client."); return; }
                monkeyeAI.speed = 0.02f;
            }
        }

        public static void FastMonsters()
        {
            foreach (MonkeyeAI monkeyeAI in GetAllType<MonkeyeAI>())
            {
                if (!Networking.IsMasterClient) { Notifications.SendFormat("red", "ERROR", "You are not master client."); return; }
                monkeyeAI.speed = 0.5f;
            }
        }

        public static void FixMonsters()
        {
            foreach (MonkeyeAI monkeyeAI in GetAllType<MonkeyeAI>())
            {
                if (!Networking.IsMasterClient) { Notifications.SendFormat("red", "ERROR", "You are not master client."); return; }
                monkeyeAI.speed = 0.1f;
            }
        }

        public static void GrabMonsters()
        {
            if (rightGrab)
            {
                foreach (MonkeyeAI monkeyeAI in GetAllType<MonkeyeAI>())
                {
                    if (!Networking.IsMasterClient) { Notifications.SendFormat("red", "ERROR", "You are not master client."); return; }
                    monkeyeAI.gameObject.transform.position = References.RightHand.position;
                }
            }
        }

        public static void MonsterGun()
        {
            GunLibrary.Point(NewPointer =>
            {
                foreach (MonkeyeAI monkeyeAI in GetAllType<MonkeyeAI>())
                {
                    if (!Networking.IsMasterClient) { Notifications.SendFormat("red", "ERROR", "You are not master client."); return; }
                    monkeyeAI.gameObject.transform.position = NewPointer.transform.position + Vector3.up;
                }
            });
        }

        public static void SpazMonsters()
        {
            foreach (MonkeyeAI monkeyeAI in GetAllType<MonkeyeAI>())
            {
                if (!Networking.IsMasterClient) { Notifications.SendFormat("red", "ERROR", "You are not master client."); return; }
                monkeyeAI.transform.rotation = Quaternion.Euler(new Vector3(Random.Range(0, 360), Random.Range(0, 360), Random.Range(0, 360)));
            }
        }

        // Credits to Malachi_New <@1276116949893517363>
        public static void OrbitMonsters()
        {
            MonkeyeAI[] them = GetAllType<MonkeyeAI>();
            int index = 0;
            foreach (MonkeyeAI monkeyeAI in GetAllType<MonkeyeAI>())
            {
                if (!Networking.IsMasterClient) { Notifications.SendFormat("red", "ERROR", "You are not master client."); return; }
                float offset = 360f / them.Length * index;
                monkeyeAI.transform.position = References.HeadCollider.transform.position + new Vector3(MathF.Cos(offset + (float)Time.frameCount / 30) * 2f, 1f, MathF.Sin(offset + (float)Time.frameCount / 30) * 2f);
                index++;
            }
        }

        public static void DestroyMonsters()
        {
            foreach (MonkeyeAI monkeyeAI in GetAllType<MonkeyeAI>())
            {
                if (!Networking.IsMasterClient) { Notifications.SendFormat("red", "ERROR", "You are not master client."); return; }
                monkeyeAI.gameObject.transform.position = new Vector3(99999f, 99999f, 99999f);
            }
        }

        #region OG Basement Monsters

        private static readonly Vector3 MonsterHome = new Vector3(-375.5306f, -2.886f, 355.0327f);

        private static bool InOGBasement() =>
            References.LocalRig.zoneEntity.currentZone == GTZone.VIMExperience2;

        public static void MoveMonsters(Vector3[] positions, int index = -1)
        {
            if (!Networking.IsMasterClient)
            {
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
                return;
            }

            if (!InOGBasement())
            {
                Notifications.SendFormat("red", "ERROR", "You must be in the OG basement.");
                return;
            }

            if (positions.Any(p => Vector3.Distance(MonsterHome, p) > 4.3f))
            {
                Notifications.SendFormat("red", "ERROR", "Monsters can't move that far away.");
                return;
            }

            string path = "Environment Objects/05Maze_PersistentObjects/BasementMaze/Monkeye_Prefab_";
            string[] names = { "Angry", "Tweaky", "Sleepy", "Keen" };
            for (int i = 0; i < names.Length; i++)
            {
                if (index != -1 && index != i) continue;

                GameObject monster = GetObject(path + names[i]);
                if (monster != null)
                    monster.transform.position = positions[i];
            }
        }

        // Credits to Malachi_New <@1276116949893517363>
        public static void ResetMonsters()
        {
            MoveMonsters(new[] { MonsterHome, MonsterHome, MonsterHome, MonsterHome });
        }

        // Credits to Malachi_New <@1276116949893517363>
        public static void MonsterStackGun()
        {
            GunLibrary.Point(NewPointer =>
            {
                Vector3 basePosition = NewPointer.transform.position;
                MoveMonsters(new[]
                {
                    basePosition + new Vector3(0f, 0.05f, 0f),
                    basePosition + new Vector3(0f, 0.1f, 0f),
                    basePosition + new Vector3(0f, 0.15f, 0f),
                    basePosition + new Vector3(0f, 0.2f, 0f)
                });
            });
        }

        // Credits to Malachi_New <@1276116949893517363>
        public static void MonsterFloatGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                Transform target = gunTarget.transform;
                MoveMonsters(new[]
                {
                    target.position + target.right * 0.07f + target.up * -0.42f,
                    target.position + target.right * -0.07f + target.up * -0.42f,
                    target.position + target.forward * 0.07f + target.up * -0.42f,
                    target.position + target.forward * -0.07f + target.up * -0.42f
                });
            }, new GunLibrary.GunSettings { locks = true });
        }

        public static void MonsterReplaceGun(VRRig target, bool freeze)
        {
            if (!Networking.IsMasterClient)
            {
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
                return;
            }

            if (!InOGBasement())
            {
                Notifications.SendFormat("red", "ERROR", "You must be in the OG basement.");
                return;
            }

            if (target.scaleFactor != 0.03f)
            {
                Notifications.SendFormat("red", "ERROR", "This player must be in the maze.");
                return;
            }

            foreach (MonkeyeAI monster in GetAllType<MonkeyeAI>())
            {
                Vector3 originalPosition = monster.transform.position;
                monster.transform.position = target.transform.position;
                monster.SetState((MonkeyeAI_ReplState.EStates)5);
                monster.replState.userId = Players.GetPlayerFromVRRig(target).UserId;
                monster.replState.timer = freeze ? 1f : 0.01f;
                monster.replState.freezePlayer = freeze;
                monster.replState.floorEnabled = freeze;
                monster.replState.attackPos = target.transform.position;
                monster.targetRig = target;

                if (!freeze)
                    monster.transform.position = originalPosition;
            }
        }

        // Credits to Malachi_New <@1276116949893517363>
        public static void MonsterBreakMovementGun() =>
            GunLibrary.Target(gunTarget => MonsterReplaceGun(gunTarget, true), new GunLibrary.GunSettings { locks = true });

        // Credits to Malachi_New <@1276116949893517363>
        public static void DropPlayerGun() =>
            GunLibrary.Target(gunTarget => MonsterReplaceGun(gunTarget, false), new GunLibrary.GunSettings { locks = true });

        #endregion
    }
}