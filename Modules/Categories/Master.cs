/*
 * ii's Stupid Menu  Modules/Categories/Master.cs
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

using GorillaGameModes;
using GorillaTagScripts.Builder;
using GorillaTagScripts.VirtualStumpCustomMaps;
using Photon.Pun;
using Photon.Realtime;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Entities;
using iiMenu.Libraries.Interface;
using iiMenu.Libraries.Networking;
using iiMenu.Modules.Categories.Gamemode;
using iiMenu.Modules.Classes;
using iiMenu.Patches.Netcode;
using iiMenu.Patches.Tagging;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static iiMenu.Core.Security;
using static iiMenu.Extensions.GameObj;
using static iiMenu.Extensions.Players;
using static iiMenu.Extensions.Random;
using static iiMenu.Frontend.Prompts;
using static iiMenu.Libraries.Controls.Controllers;
using static iiMenu.Libraries.Networking.GameModes;
using static iiMenu.Libraries.Networking.Serialization;
using static iiMenu.Modules.Classes.GunLibrary;
using static iiMenu.Modules.Manager;
using Audio = iiMenu.Modules.Categories.Sound.Audio;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Categories
{
    public static class Master
    {
        #region Settings
        public static float materialDelay;
        #endregion

        #region Methods
        public static void UntagAll()
        {
            if (!Networking.IsMasterClient)
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
            else
            {
                foreach (Player v in PhotonNetwork.PlayerList)
                    RemoveInfected(v);
            }
        }

        /// <summary>
        /// Untags everyone besides you.
        /// </summary>
        public static void UntagOthers()
        {
            if (!Networking.IsMasterClient)
            {
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
                return;
            }

            foreach (NetPlayer v in ManagerRegistry.NetworkSystem.PlayerListOthers)
                RemoveInfected(v);
        }

        /// <summary>
        /// Untags whoever gets near you when holding grip.
        /// </summary>
        public static void UntagAura()
        {
            if (!Networking.IsMasterClient || !rightGrab)
                return;

            foreach (VRRig rig in Players.ActiveRigs.Where(rig => !rig.isLocal && rig.IsTagged() && Vector3.Distance(rig.transform.position, References.LocalRig.transform.position) < 3f))
                RemoveInfected(GetPlayerFromVRRig(rig));
        }

        /// <summary>
        /// Tags everyone besides you.
        /// </summary>
        public static void TagOthers()
        {
            if (!Networking.IsMasterClient)
            {
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
                return;
            }

                foreach (NetPlayer v in ManagerRegistry.NetworkSystem.PlayerListOthers.Where(v => !InfectedList().Contains(v)))
                    AddInfected(v);
        }

        /// <summary>
        /// Tags everyone besides whoever your hand desires.
        /// </summary>
        public static void TagAllExceptGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                if (!Networking.IsMasterClient)
                {
                    Notifications.SendFormat("red", "ERROR", "You are not master client.");
                    return;
                }

                NetPlayer except = GetPlayerFromVRRig(gunTarget);
                foreach (NetPlayer v in ManagerRegistry.NetworkSystem.PlayerListOthers.Where(v => v != except && !InfectedList().Contains(v)))
                    AddInfected(v);
            }, new GunLibrary.GunSettings { locks = true });
        }

        /// <summary>
        /// Spams tag and untag on whoever your hand desires.
        /// </summary>
        public static void MatGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                if (!Networking.IsMasterClient)
                    return;

                if (!(Time.time > Tag.spamTagDelay)) return;
                Tag.spamTagDelay = Time.time + 0.1f;

                NetPlayer target = GetPlayerFromVRRig(gunTarget);
                if (InfectedList().Contains(target))
                    RemoveInfected(target);
                else
                    AddInfected(target);
            }, new GunLibrary.GunSettings { locks = true });
        }

        /// <summary>
        /// Hold grip and spam tag and untag everyone nearby.
        /// </summary>
        public static void MatAura()
        {
            if (!Networking.IsMasterClient || !rightGrab)
                return;

            if (!(Time.time > Tag.spamTagDelay)) return;
            Tag.spamTagDelay = Time.time + 0.1f;

            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (!(!rig.isLocal && Vector3.Distance(rig.transform.position, References.LocalRig.transform.position) < 3f))
                    continue;

                NetPlayer target = GetPlayerFromVRRig(rig);
                if (InfectedList().Contains(target))
                    RemoveInfected(target);
                else
                    AddInfected(target);
            }
        }
        public static void SpamTagSelf()
        {
            if (!Networking.IsMasterClient)
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
            else
            {
                if (!(Time.time > Tag.spamTagDelay)) return;
                Tag.spamTagDelay = Time.time + 0.1f;
                if (InfectedList().Contains(PhotonNetwork.LocalPlayer))
                    RemoveInfected(PhotonNetwork.LocalPlayer);
                else
                    AddInfected(PhotonNetwork.LocalPlayer);
            }
        }

        public static void SpamTagGun()
        {
            GunLibrary.Aim(GunData =>
            {
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    if (!Networking.IsMasterClient)
                        Notifications.SendFormat("red", "ERROR", "You are not master client.");
                    else
                    {
                        if (Time.time > Tag.spamTagDelay)
                        {
                            Tag.spamTagDelay = Time.time + 0.1f;
                            if (InfectedList().Contains(lockTarget.GetPlayer()))
                                RemoveInfected(lockTarget.GetPlayer());
                            else
                                AddInfected(lockTarget.GetPlayer());
                        }
                    }
                }

                if (!GetGunInput(true)) return;
                VRRig gunTarget = Ray.collider?.GetComponentInParent<VRRig>();
                if (!gunTarget || gunTarget.IsLocal()) return;
                if (!PhotonNetwork.IsMasterClient) return;
                gunLocked = true;
                lockTarget = gunTarget;
            }, new GunLibrary.GunSettings
            {
                onIdle = () =>
                {
                    if (gunLocked)
                        gunLocked = false;
                }
            });
        }

        public static void SpamTagAll()
        {
            if (!Networking.IsMasterClient)
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
            else
            {
                if (!(Time.time > Tag.spamTagDelay)) return;
                Tag.spamTagDelay = Time.time + 0.1f;
                foreach (Player v in PhotonNetwork.PlayerList)
                {
                    if (InfectedList().Contains(v))
                        AddInfected(v);
                    else
                        RemoveInfected(v);
                }
            }
        }

        public static void TagLagGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                if (PhotonNetwork.IsMasterClient)
                {
                    if (lockTarget != null)
                        TagReports.blacklistedPlayers.Remove(lockTarget.GetPlayer());

                    gunLocked = true;
                    lockTarget = gunTarget;

                    TagReports.blacklistedPlayers.Add(GetPlayerFromVRRig(gunTarget));
                }
                else
                    Notifications.SendFormat("red", "ERROR", "You are not master client.");
            }, new GunLibrary.GunSettings
            {
                onIdle = () =>
                {
                    if (gunLocked)
                    {
                        gunLocked = false;
                        TagReports.blacklistedPlayers.Remove(lockTarget.GetPlayer());
                    }
                }
            });
        }

        public static void GiveTagLagGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                if (PhotonNetwork.IsMasterClient)
                {
                    if (lockTarget != null)
                        TagReports.invinciblePlayers.Remove(lockTarget.GetPlayer());

                    gunLocked = true;
                    lockTarget = gunTarget;

                    TagReports.invinciblePlayers.Add(GetPlayerFromVRRig(gunTarget));
                }
                else
                    Notifications.SendFormat("red", "ERROR", "You are not master client.");
            }, new GunLibrary.GunSettings
            {
                onIdle = () =>
                {
                    if (gunLocked)
                    {
                        gunLocked = false;
                        TagReports.invinciblePlayers.Remove(lockTarget.GetPlayer());
                    }
                }
            });
        }

        public static void SetTagCooldown(float value)
        {
            if (!Networking.InRoom)
            {
                Notifications.SendFormat("red", "ERROR", "You are not in a room.");
                return;
            }
            if (!Networking.IsMasterClient)
            {
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
                return;
            }
            GorillaTagManager tagman = ManagerRegistry.GorillaTagManager;
            tagman.tagCoolDown = value;
        }

        public static void UntagGun()
        {
            GunLibrary.Aim(GunData =>
            {
                RaycastHit Ray = GunData.Ray;

                if (GetGunInput(true))
                {
                    VRRig gunTarget = Ray.collider?.GetComponentInParent<VRRig>();
                    if (gunTarget && !gunTarget.IsLocal() && gunTarget.IsTagged())
                    {
                        if (PhotonNetwork.IsMasterClient)
                            RemoveInfected(GetPlayerFromVRRig(gunTarget));
                        else
                            Notifications.SendFormat("red", "ERROR", "You are not master client.");
                    }
                }
            });
        }

        public static void PaintbrawlStartGame()
        {
            if (!Networking.IsMasterClient)
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
            else
            {
                GameModes.StartPaintbrawl();
            }
        }

        public static void PaintbrawlEndGame()
        {
            if (!Networking.IsMasterClient)
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
            else
            {
                GameModes.EndPaintbrawl();
            }
        }

        public static void PaintbrawlRestartGame()
        {
            if (!Networking.IsMasterClient)
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
            else
            {
                GameModes.EndPaintbrawl();
                GameModes.StartPaintbrawl();
            }
        }
        public static void PaintbrawlBalloonSpamSelf()
        {
            if (Time.time < Paintbrawl.paintbrawlSpamDelay)
                return;

            Paintbrawl.paintbrawlSpamDelay = Time.time + 0.1f;

            if (!Networking.IsMasterClient)
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
            else
            {
                GameModes.SetPaintbrawlHealth(PhotonNetwork.LocalPlayer.ActorNumber, Random.Range(0, 4));
            }
        }

        public static void PaintbrawlBalloonSpamGun()
        {
            GunLibrary.Aim(GunData =>
            {
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    if (!Networking.IsMasterClient)
                        Notifications.SendFormat("red", "ERROR", "You are not master client.");
                    else
                    {
                        if (Time.time > Paintbrawl.paintbrawlSpamDelay)
                        {
                            Paintbrawl.paintbrawlSpamDelay = Time.time + 0.1f;

                            if (!Networking.IsMasterClient)
                                Notifications.SendFormat("red", "ERROR", "You are not master client.");
                            else
                            {
                                GameModes.SetPaintbrawlHealth(PhotonNetwork.LocalPlayer.ActorNumber, Random.Range(0, 4));
                            }
                        }
                    }
                }
                if (GetGunInput(true))
                {
                    VRRig gunTarget = Ray.collider?.GetComponentInParent<VRRig>();
                    if (gunTarget && !gunTarget.IsLocal())
                    {
                        if (PhotonNetwork.IsMasterClient)
                        {
                            gunLocked = true;
                            lockTarget = gunTarget;
                        }
                    }
                }
            }, new GunLibrary.GunSettings
            {
                onIdle = () =>
                {
                    if (gunLocked)
                        gunLocked = false;
                }
            });
        }

        public static void PaintbrawlBalloonSpam()
        {
            if (Time.time < Paintbrawl.paintbrawlSpamDelay)
                return;

            Paintbrawl.paintbrawlSpamDelay = Time.time + 0.1f;

            if (!Networking.IsMasterClient)
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
            else
            {
                foreach (Player player in PhotonNetwork.PlayerList)
                    GameModes.SetPaintbrawlHealth(player.ActorNumber, Random.Range(0, 4));
            }
        }

        public static void PaintbrawlReviveGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                NetPlayer owner = GetPlayerFromVRRig(gunTarget);
                if (!Networking.IsMasterClient)
                    Notifications.SendFormat("red", "ERROR", "You are not master client.");
                else
                {
                    GameModes.SetPaintbrawlHealth(owner.ActorNumber, 4);
                }
            });
        }

        public static void PaintbrawlReviveSelf()
        {
            if (!Networking.IsMasterClient)
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
            else
            {
                GameModes.SetPaintbrawlHealth(PhotonNetwork.LocalPlayer.ActorNumber, 4);
            }
        }

        public static void PaintbrawlReviveAll()
        {
            if (!Networking.IsMasterClient)
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
            else
            {
                foreach (Player player in PhotonNetwork.PlayerList)
                    GameModes.SetPaintbrawlHealth(player.ActorNumber, 4);
            }
        }

        public static void PaintbrawlNoDelay()
        {
            if (!Networking.IsMasterClient)
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
            else
            {
                GameModes.SetPaintbrawlCooldowns(0f, 0f, 0f);
            }
        }

        public static void DisablePaintbrawlNoDelay()
        {
            GameModes.SetPaintbrawlCooldowns(3f, 5f, 2f);
        }

        public static void PaintbrawlGodMode()
        {
            if (!Networking.IsMasterClient)
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
            else
            {
                GameModes.SetPaintbrawlHealth(PhotonNetwork.LocalPlayer.ActorNumber, 4);
                References.Player.disableMovement = false;
            }
        }

        public static void SetCurrencySelf(int currency = 0)
        {
            if (!Networking.IsMasterClient) { return; }
            GRPlayer.Get(PhotonNetwork.LocalPlayer.ActorNumber).shiftCreditCache = currency;
        }

        public static void SetCurrencyGun(int currency = 0)
        {
            GunLibrary.Target(gunTarget =>
            {
                if (PhotonNetwork.IsMasterClient)
                    GRPlayer.Get(GetPlayerFromVRRig(gunTarget).ActorNumber).shiftCreditCache = currency;
                else
                    Notifications.SendFormat("red", "ERROR", "You are not master client.");
            });
        }

        public static void SetCurrencyAll(int currency = 0)
        {
            if (!Networking.IsMasterClient) { Notifications.SendFormat("red", "ERROR", "You are not master client."); return; }

            foreach (Player target in PhotonNetwork.PlayerList)
            {
                GRPlayer plr = GRPlayer.Get(target.ActorNumber);
                plr.shiftCreditCache = currency;
            }
        }

        public static void AddCurrencySelf(int currency = 0)
        {
            if (!Networking.IsMasterClient) { return; }
            GRPlayer.Get(PhotonNetwork.LocalPlayer.ActorNumber).shiftCreditCache += currency;
        }

        public static void AddCurrencyGun(int currency = 0)
        {
            GunLibrary.Target(gunTarget =>
            {
                if (PhotonNetwork.IsMasterClient)
                    GRPlayer.Get(GetPlayerFromVRRig(gunTarget).ActorNumber).shiftCreditCache += currency;
                else
                    Notifications.SendFormat("red", "ERROR", "You are not master client.");
            });
        }

        public static void AddCurrencyAll(int currency = 0)
        {
            if (!Networking.IsMasterClient) { Notifications.SendFormat("red", "ERROR", "You are not master client."); return; }

            foreach (Player target in PhotonNetwork.PlayerList)
            {
                GRPlayer plr = GRPlayer.Get(target.ActorNumber);
                plr.shiftCreditCache += currency;
            }
        }

        public static void Invincibility()
        {
            if (!Networking.IsMasterClient) { Notifications.SendFormat("red", "ERROR", "You are not master client."); return; }

            GRPlayer plr = GRPlayer.Get(PhotonNetwork.LocalPlayer.ActorNumber);

            if (plr.State == GRPlayer.GRPlayerState.Ghost)
                ManagerRegistry.GhostReactor.GhostReactorManager.RequestPlayerStateChange(plr, GRPlayer.GRPlayerState.Alive);

            plr.hp = plr.maxHp;
        }

        public static void StartShift()
        {
            if (!Networking.IsMasterClient) { Notifications.SendFormat("red", "ERROR", "You are not master client."); return; }
            ManagerRegistry.GhostReactor.GhostReactorManager.RequestShiftStartAuthority(ManagerRegistry.GhostReactor.Instance.shiftManager.ShiftState == GhostReactorShiftManager.State.WaitingForFirstShiftStart);
            RPCProtection();
        }

        public static void EndShift()
        {
            if (!Networking.IsMasterClient) { Notifications.SendFormat("red", "ERROR", "You are not master client."); return; }
            ManagerRegistry.GhostReactor.GhostReactorManager.RequestShiftEnd();
            RPCProtection();
        }

        public static void SetQuota()
        {
            if (!Networking.IsMasterClient) { Notifications.SendFormat("red", "ERROR", "You are not master client."); return; }
            ManagerRegistry.GhostReactor.Instance.shiftManager.shiftStats.SetShiftStat(GRShiftStatType.CoresCollected, ManagerRegistry.GhostReactor.Instance.shiftManager.coresRequiredToDelveDeeper);
            RPCProtection();
        }

        public static void GhostReactorFreezeGun()
        {
            GunLibrary.Target(lockTarget =>
            {
                GameEntities.CreateItem(lockTarget.GetPlayer(), Fun.ObjectByName["GhostReactorEnergyCostGate"], lockTarget.headMesh.transform.position + RandomVector3(), RandomQuaternion(), Vector3.zero, Vector3.zero);
            }, new GunLibrary.GunSettings { locks = true });
        }

        public static void GhostReactorFreezeAll()
        {
            VRRig randomPlayer = GetRandomVRRig();
            GameEntities.CreateItem(randomPlayer.GetPlayer(), Fun.ObjectByName["GhostReactorEnergyCostGate"], randomPlayer.headMesh.transform.position + RandomVector3(), RandomQuaternion(), Vector3.zero, Vector3.zero);
        }
        public static void SetStateSelf(int state) =>
            Fun.SetPlayerState(PhotonNetwork.LocalPlayer, (GRPlayer.GRPlayerState)state);

        public static void SetStateAll(int state)
        {
            foreach (Player target in PhotonNetwork.PlayerList)
                Fun.SetPlayerState(target, (GRPlayer.GRPlayerState)state);
        }

        public static void SetStateGun(int state)
        {
            GunLibrary.Target(gunTarget =>
            {
                Fun.SetPlayerState(gunTarget, (GRPlayer.GRPlayerState)state);
            });
        }

        public static void SpazKillSelf()
        {
            if (Time.time > Fun.killDelay)
            {
                Fun.killDelay = Time.time + 0.1f;

                GRPlayer plr = GRPlayer.Get(PhotonNetwork.LocalPlayer.ActorNumber);
                Fun.SetPlayerState(PhotonNetwork.LocalPlayer, plr.State == GRPlayer.GRPlayerState.Alive ? GRPlayer.GRPlayerState.Ghost : GRPlayer.GRPlayerState.Alive);
            }
        }

        public static void SpazKillGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                Fun.killDelay = Time.time + 0.1f;
                GRPlayer plr = GRPlayer.Get(GetPlayerFromVRRig(gunTarget).ActorNumber);
                Fun.SetPlayerState(gunTarget, plr.State == GRPlayer.GRPlayerState.Alive ? GRPlayer.GRPlayerState.Ghost : GRPlayer.GRPlayerState.Alive);
            }, new GunLibrary.GunSettings { when = () => Time.time > Fun.killDelay });
        }

        public static void SpazKillAll()
        {
            if (Time.time > Fun.killDelay)
            {
                foreach (Player target in PhotonNetwork.PlayerList)
                {
                    Fun.killDelay = Time.time + 0.1f;

                    GRPlayer plr = GRPlayer.Get(target.ActorNumber);
                    Fun.SetPlayerState(target, plr.State == GRPlayer.GRPlayerState.Alive ? GRPlayer.GRPlayerState.Ghost : GRPlayer.GRPlayerState.Alive);
                }
            }
        }
        public static void EnableAtticAntiReport() =>
            Blocks.startTimeBuilding = Time.time + 5f;

        public static void AtticAntiReport()
        {
            if (Time.time > Blocks.startTimeBuilding)
                return;

            foreach (var line in GorillaScoreboardTotalUpdater.allScoreboardLines.Where(line => line.linePlayer == Networking.LocalPlayer))
            {
                Blocks.CreatePiece(-566818631, line.reportButton.transform.position + RandomVector3(0.3f), RandomQuaternion(), 0, null, true);
                RPCProtection();
            }
        }

        public static void AtticDrawGun()
        {
            GunLibrary.Point(NewPointer =>
            {
                if (!PhotonNetwork.IsMasterClient)
                    Notifications.SendFormat("red", "ERROR", "You are not master client.");
                else
                    Coroutines.instance.StartCoroutine(Fun.DrawSmallDelay(NewPointer.transform.position));
            });
        }

        public static void AtticBuildGun()
        {
            GunLibrary.Point(NewPointer =>
            {
                if (!PhotonNetwork.IsMasterClient)
                    Notifications.SendFormat("red", "ERROR", "You are not master client.");
                else
                {
                    Blocks.CreatePiece(Blocks.pieceIdSet, NewPointer.transform.position, RandomQuaternion(), 0, null, true);
                    RPCProtection();
                }
            });
        }

        public static void AtticFreezeGun()
        {
            GunLibrary.Target(lockTarget =>
            {
                if (!PhotonNetwork.IsMasterClient)
                    Notifications.SendFormat("red", "ERROR", "You are not master client.");
                else
                {
                    Player target = NetPlayerToPlayer(lockTarget.GetPlayer());
                    Blocks.CreatePiece(-566818631, lockTarget.headMesh.transform.position + RandomVector3(0.4f), RandomQuaternion(), 0, target, true);
                    Blocks.CreatePiece(-566818631, lockTarget.leftHandTransform.position + RandomVector3(0.4f), RandomQuaternion(), 0, target, true);
                    Blocks.CreatePiece(-566818631, lockTarget.rightHandTransform.position + RandomVector3(0.4f), RandomQuaternion(), 0, target, true);
                    RPCProtection();
                }
            }, new GunLibrary.GunSettings { locks = true });
        }

        public static void AtticFreezeAll()
        {
            if (rightTrigger > 0.5f)
            {
                Player target = GetRandomPlayer(false);

                if (!PhotonNetwork.IsMasterClient)
                    Notifications.SendFormat("red", "ERROR", "You are not master client.");
                else
                {
                    GetVRRigFromPlayer(target);
                    Blocks.CreatePiece(-566818631, lockTarget.headMesh.transform.position + RandomVector3(0.4f), RandomQuaternion(), 0, target, true);
                    Blocks.CreatePiece(-566818631, lockTarget.leftHandTransform.position + RandomVector3(0.4f), RandomQuaternion(), 0, target, true);
                    Blocks.CreatePiece(-566818631, lockTarget.rightHandTransform.position + RandomVector3(0.4f), RandomQuaternion(), 0, target, true);
                    RPCProtection();
                }
            }
        }
        public static void AtticFloatGun()
        {
            GunLibrary.Aim(GunData =>
            {
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    if (!PhotonNetwork.IsMasterClient)
                        Notifications.SendFormat("red", "ERROR", "You are not master client.");
                    else
                    {
                        Fun.floatPower += (0.3f - Fun.floatPower) * 0.05f;
                        Blocks.CreatePiece(-566818631, lockTarget.transform.position + Vector3.down * Fun.floatPower, Quaternion.Euler(0f, Random.Range(0f, 350f), 0f), 0, NetPlayerToPlayer(lockTarget.GetPlayer()), true);
                        RPCProtection();
                    }
                }
                if (GetGunInput(true))
                {
                    VRRig gunTarget = Ray.collider?.GetComponentInParent<VRRig>();
                    if (gunTarget && !gunTarget.IsLocal())
                    {
                        gunLocked = true;
                        lockTarget = gunTarget;
                    }
                }
            }, new GunLibrary.GunSettings
            {
                onIdle = () =>
                {
                    Fun.floatPower = 0.35f;
                    if (gunLocked)
                        gunLocked = false;
                }
            });
        }

        public static void AtticFlingGun()
        {
            GunLibrary.Aim(GunData =>
            {
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    if (!PhotonNetwork.IsMasterClient)
                        Notifications.SendFormat("red", "ERROR", "You are not master client.");
                    else
                    {
                        Blocks.CreatePiece(-566818631, lockTarget.transform.position + Vector3.down * 0.35f, Quaternion.Euler(0f, Random.Range(0f, 350f), 0f), 0, NetPlayerToPlayer(lockTarget.GetPlayer()), false, true, Vector3.up * 50f);
                        RPCProtection();
                    }
                }
                if (GetGunInput(true))
                {
                    VRRig gunTarget = Ray.collider?.GetComponentInParent<VRRig>();
                    if (gunTarget && !gunTarget.IsLocal())
                    {
                        gunLocked = true;
                        lockTarget = gunTarget;
                    }
                }
            }, new GunLibrary.GunSettings
            {
                onIdle = () =>
                {
                    Fun.floatPower = 0.35f;
                    if (gunLocked)
                        gunLocked = false;
                }
            });
        }

        public static void AtticBringGun()
        {
            GunLibrary.Aim(GunData =>
            {
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    if (!PhotonNetwork.IsMasterClient)
                        Notifications.SendFormat("red", "ERROR", "You are not master client.");
                    else
                    {
                        Blocks.CreatePiece(-566818631, lockTarget.transform.position, Quaternion.Euler(0f, Random.Range(0f, 350f), 0f), 0, NetPlayerToPlayer(lockTarget.GetPlayer()), false, true, (References.HeadCollider.transform.position - lockTarget.transform.position).normalized * 50f);
                        RPCProtection();
                    }
                }
                if (GetGunInput(true))
                {
                    VRRig gunTarget = Ray.collider?.GetComponentInParent<VRRig>();
                    if (gunTarget && !gunTarget.IsLocal())
                    {
                        gunLocked = true;
                        lockTarget = gunTarget;
                    }
                }
            }, new GunLibrary.GunSettings
            {
                onIdle = () =>
                {
                    Fun.floatPower = 0.35f;
                    if (gunLocked)
                        gunLocked = false;
                }
            });
        }

        public static void AtticPushGun()
        {
            GunLibrary.Aim(GunData =>
            {
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    if (!PhotonNetwork.IsMasterClient)
                        Notifications.SendFormat("red", "ERROR", "You are not master client.");
                    else
                    {
                        Blocks.CreatePiece(-566818631, lockTarget.transform.position, Quaternion.Euler(0f, Random.Range(0f, 350f), 0f), 0, NetPlayerToPlayer(lockTarget.GetPlayer()), false, true, (lockTarget.transform.position - References.HeadCollider.transform.position).normalized * 50f);
                        RPCProtection();
                    }
                }
                if (GetGunInput(true))
                {
                    VRRig gunTarget = Ray.collider?.GetComponentInParent<VRRig>();
                    if (gunTarget && !gunTarget.IsLocal())
                    {
                        gunLocked = true;
                        lockTarget = gunTarget;
                    }
                }
            }, new GunLibrary.GunSettings
            {
                onIdle = () =>
                {
                    Fun.floatPower = 0.35f;
                    if (gunLocked)
                        gunLocked = false;
                }
            });
        }
        public static void AtticTowerGun()
        {
            GunLibrary.Aim(GunData =>
            {
                GameObject NewPointer = GunData.NewPointer;

                if (Fun.position != Vector3.zero)
                {
                    Blocks.CreatePiece(Blocks.pieceIdSet, Fun.position, Quaternion.Euler(0f, Time.frameCount % 360, 0f), 0, null, true);
                    RPCProtection();

                    Fun.position += new Vector3(0f, 0.1f, 0f);
                }

                if (GetGunInput(true))
                    Fun.position = NewPointer.transform.position;
            }, new GunLibrary.GunSettings { onIdle = () => { Fun.position = Vector3.zero; } });
        }
        public static void Shotgun()
        {
            if (Fun.isFiring)
                References.InputPoller.leftControllerGripFloat = 1f;

            if (rightGrab && !Fun.previousGripDown)
                Coroutines.instance.StartCoroutine(Blocks.CreateShotgun());

            if (rightGrab && rightTrigger > 0.5f && !Fun.previousTriggerDown)
                Coroutines.instance.StartCoroutine(Fun.FireShotgun());

            Fun.previousGripDown = rightGrab;
            Fun.previousTriggerDown = rightTrigger > 0.5f;
        }



        public static void VIMBlockGun()
        {
            if (!References.LocalRig.IsVIMSubscriber())
            {
                PromptSingle("You are not a VIM subscriber, so this mod will not function.");
                Manager.GetIndex("VIM Block Gun").SetEnabled(false);
                return;
            }
            GunLibrary.Target(gunTarget =>
            {
                RoomControls.KickAndBlockPlayer(gunTarget.GetPlayer().ActorNumber);
            });
        }

        public static void VIMBlockAll()
        {
            if (!References.LocalRig.IsVIMSubscriber())
            {
                PromptSingle("You are not a VIM subscriber, so this mod will not function.");
                return;
            }
            ManagerRegistry.NetworkSystem.PlayerListOthers.ForEach(p => RoomControls.KickAndBlockPlayer(p.ActorNumber));
        }

        public static void VIMMuteGun()
        {
            if (!References.LocalRig.IsVIMSubscriber())
            {
                PromptSingle("You are not a VIM subscriber, so this mod will not function.");
                Manager.GetIndex("VIM Mute Gun").SetEnabled(false);
                return;
            }
            GunLibrary.Aim(GunData =>
            {
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null && !RoomControls.MutedPlayers.ContainsKey(lockTarget.GetPlayer().UserId))
                    RoomControls.MutePlayer(lockTarget.GetPlayer().ActorNumber);
                if (GetGunInput(true))
                {
                    VRRig gunTarget = Ray.collider?.GetComponentInParent<VRRig>();
                    if (gunTarget && !gunTarget.IsLocal() && !gunTarget.IsTagged())
                    {
                        if (PhotonNetwork.IsMasterClient)
                        {
                            gunLocked = true;
                            lockTarget = gunTarget;
                        }
                    }
                }
            }, new GunLibrary.GunSettings
            {
                onIdle = () =>
                {
                    if (gunLocked)
                        gunLocked = false;
                }
            });
        }

        public static void VIMMuteAll()
        {
            if (!References.LocalRig.IsVIMSubscriber())
            {
                PromptSingle("You are not a VIM subscriber, so this mod will not function.");
                return;
            }
            ManagerRegistry.NetworkSystem.PlayerListOthers.ForEach(p => RoomControls.MutePlayer(p.ActorNumber));
        }
        public static void VIMUnmuteAll() =>
            ManagerRegistry.NetworkSystem.PlayerListOthers.ForEach(p => RoomControls.UnmutePlayer(p.UserId));

        public static void GuardianSelf() =>
            GameModes.SetGuardian(PhotonNetwork.LocalPlayer);
        public static void GuardianGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                GameModes.SetGuardian(GetPlayerFromVRRig(gunTarget));
                Overpowered.guardianDelay = Time.time + 0.1f;
            }, new GunLibrary.GunSettings { when = () => Time.time > Overpowered.guardianDelay });
        }

        public static void GuardianAll()
        {
            if (Networking.IsMasterClient)
            {
                int i = 0;
                foreach (var gorillaGuardianZoneManager in GorillaGuardianZoneManager.zoneManagers.Where(gorillaGuardianZoneManager => gorillaGuardianZoneManager.enabled && gorillaGuardianZoneManager.IsZoneValid()))
                {
                    gorillaGuardianZoneManager.SetGuardian(PhotonNetwork.PlayerList[i]);
                    i++;
                }
            }
            else Notifications.SendFormat("red", "ERROR", "You are not master client.");
        }

        public static void UnguardianSelf()
        {
            if (Networking.IsMasterClient)
            {
                foreach (var gorillaGuardianZoneManager in GorillaGuardianZoneManager.zoneManagers.Where(gorillaGuardianZoneManager => gorillaGuardianZoneManager.enabled && gorillaGuardianZoneManager.IsZoneValid()).Where(gorillaGuardianZoneManager => gorillaGuardianZoneManager.CurrentGuardian == Networking.LocalPlayer))
                    gorillaGuardianZoneManager.SetGuardian(null);
            }
            else Notifications.SendFormat("red", "ERROR", "You are not master client.");
        }

        public static void UnguardianGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                if (Networking.IsMasterClient)
                {
                    foreach (var gorillaGuardianZoneManager in GorillaGuardianZoneManager.zoneManagers.Where(gorillaGuardianZoneManager => gorillaGuardianZoneManager.enabled && gorillaGuardianZoneManager.IsZoneValid()).Where(gorillaGuardianZoneManager => gorillaGuardianZoneManager.CurrentGuardian == GetPlayerFromVRRig(gunTarget)))
                        gorillaGuardianZoneManager.SetGuardian(null);
                }
                else Notifications.SendFormat("red", "ERROR", "You are not master client.");
                Overpowered.guardianDelay = Time.time + 0.1f;
            }, new GunLibrary.GunSettings { when = () => Time.time > Overpowered.guardianDelay });
        }

        public static void UnguardianAll()
        {
            if (Networking.IsMasterClient)
            {
                foreach (var gorillaGuardianZoneManager in GorillaGuardianZoneManager.zoneManagers.Where(gorillaGuardianZoneManager => gorillaGuardianZoneManager.enabled && gorillaGuardianZoneManager.IsZoneValid()))
                    gorillaGuardianZoneManager.SetGuardian(null);
            }
            else Notifications.SendFormat("red", "ERROR", "You are not master client.");
        }
        public static void MaterialTarget(VRRig rig)
        {
            if (!Networking.IsMasterClient)
            {
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
                return;
            }

            NetPlayer player = rig.GetPlayer();
            Overpowered.materialState.TryGetValue(rig, out var state);

            state++;
            state %= 6;

            if (ManagerRegistry.GorillaGameManager.GameType() == GameModeType.Casual)
            {
                if (state < 4)
                    state = 4;
            }

            Overpowered.materialState[rig] = state;

            switch (state)
            {
                case 0:
                    AddInfected(player);
                    break;
                case 1:
                    RemoveInfected(player);
                    break;
                case 2:
                    AddRock(player);
                    break;
                case 3:
                    RemoveRock(player);
                    break;
                case 4:
                    GameModes.SetMonkeBallTeams(new Dictionary<int, int> { { player.ActorNumber, 0 } });
                    break;
                case 5:
                    GameModes.SetMonkeBallTeams(new Dictionary<int, int> { { player.ActorNumber, 1 } });
                    break;
            }
        }

        public static void MaterialGun()
        {
            GunLibrary.Aim(GunData =>
            {
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    if (!Networking.IsMasterClient)
                        Notifications.SendFormat("red", "ERROR", "You are not master client.");
                    else
                    {
                        if (Time.time > materialDelay)
                        {
                            materialDelay = Time.time + 0.1f;
                            MaterialTarget(lockTarget);
                        }
                    }
                }
                if (GetGunInput(true))
                {
                    VRRig gunTarget = Ray.collider?.GetComponentInParent<VRRig>();
                    if (gunTarget && !gunTarget.IsLocal() && !gunTarget.IsTagged())
                    {
                        if (PhotonNetwork.IsMasterClient)
                        {
                            gunLocked = true;
                            lockTarget = gunTarget;
                        }
                    }
                }
            }, new GunLibrary.GunSettings
            {
                onIdle = () =>
                {
                    if (gunLocked)
                        gunLocked = false;
                }
            });
        }

        public static void MaterialAll()
        {
            if (Time.time > materialDelay)
            {
                materialDelay = Time.time + 0.1f;
                foreach (VRRig rig in Players.ActiveRigs)
                    MaterialTarget(rig);
            }
        }
        public static void GuardianSpaz()
        {
            if (Time.time > Overpowered.guardianSpazDelay)
            {
                Overpowered.guardianSpazDelay = Time.time + 0.1f;
                Overpowered.guardianSpazToggle = !Overpowered.guardianSpazToggle;
                if (Overpowered.guardianSpazToggle)
                    GuardianAll();
                else
                    UnguardianAll();
            }
        }

        public static void DriverStatus(bool locked)
        {
            if (PhotonNetwork.IsMasterClient)
                ManagerRegistry.VirtualStumpSerializer.SendRPC("SetTerminalControlStatus_RPC", true, locked, PhotonNetwork.LocalPlayer.ActorNumber);
            else
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
        }
        public static void SpazDriver()
        {
            if (PhotonNetwork.IsMasterClient)
            {
                if (Time.time > Overpowered.spazDriverDelay)
                {
                    Overpowered.spazDriverDelay = Time.time + 0.1f;
                    ManagerRegistry.VirtualStumpSerializer.SendRPC("SetTerminalControlStatus_RPC", true, true, PhotonNetwork.LocalPlayer.ActorNumber);
                    ManagerRegistry.VirtualStumpSerializer.SendRPC("SetTerminalControlStatus_RPC", true, false, PhotonNetwork.LocalPlayer.ActorNumber);
                }
            }
        }

        public static void DriverStatusGun(bool locked)
        {
            GunLibrary.Target(lockTarget =>
            {
                if (PhotonNetwork.IsMasterClient)
                    ManagerRegistry.VirtualStumpSerializer.SendRPC("SetTerminalControlStatus_RPC", true, locked, lockTarget.GetPlayer().ActorNumber);
            }, new GunLibrary.GunSettings { locks = true });
        }

        public static void SpazDriverStatusGun()
        {
            GunLibrary.Target(lockTarget =>
            {
                if (PhotonNetwork.IsMasterClient)
                {
                    if (Time.time > Overpowered.spazDriverDelay)
                    {
                        Overpowered.spazDriverDelay = Time.time + 0.1f;
                        ManagerRegistry.VirtualStumpSerializer.SendRPC("SetTerminalControlStatus_RPC", true, true, lockTarget.GetPlayer().ActorNumber);
                        ManagerRegistry.VirtualStumpSerializer.SendRPC("SetTerminalControlStatus_RPC", true, false, lockTarget.GetPlayer().ActorNumber);
                    }
                }
            }, new GunLibrary.GunSettings { locks = true });
        }

        public static void MasterVirtualStumpCrashGun()
        {
            GunLibrary.Target(lockTarget =>
            {
                GameEntities.GameEntityCrash(ManagerRegistry.GameEntityManager, lockTarget.GetPhotonPlayer(), lockTarget.transform.position);
            }, new GunLibrary.GunSettings { locks = true });
        }

        public static void MasterVirtualStumpCrashAll() =>
            GameEntities.GameEntityCrash(ManagerRegistry.GameEntityManager, RpcTarget.Others);

        public static void GhostReactorCrashGun()
        {
            GunLibrary.Target(lockTarget =>
            {
                GameEntities.GameEntityCrash(ManagerRegistry.GameEntityManager, lockTarget.GetPhotonPlayer(), lockTarget.transform.position);
            }, new GunLibrary.GunSettings { locks = true });
        }

        public static void GhostReactorCrashAll() =>
            GameEntities.GameEntityCrash(ManagerRegistry.GameEntityManager, RpcTarget.Others);

        public static void SuperInfectionCrashGun()
        {
            GunLibrary.Target(lockTarget =>
            {
                GameEntities.GameEntityCrash(ManagerRegistry.GameEntityManager, lockTarget.GetPhotonPlayer(), lockTarget.transform.position);
            }, new GunLibrary.GunSettings { locks = true });
        }

        public static void SuperInfectionCrashAll() =>
            GameEntities.GameEntityCrash(ManagerRegistry.GameEntityManager, RpcTarget.Others);

        // Credits to Malachi_New <@1276116949893517363>
        public static void SuperInfectionBreakAudioGun()
        {
            GunLibrary.Target(lockTarget =>
            {
                GameEntities.CreateItem(lockTarget.GetPlayer(), Gadgets.GadgetByName["WristJetGadgetPropellor"], lockTarget.transform.position, RandomQuaternion(), Vector3.zero, Vector3.zero, 0L, ManagerRegistry.GameEntityManager);
            }, new GunLibrary.GunSettings { locks = true });
        }

        // Credits to Malachi_New <@1276116949893517363>
        public static void SuperInfectionBreakAudioAll() =>
            GameEntities.CreateItem(RpcTarget.Others, Gadgets.GadgetByName["WristJetGadgetPropellor"], References.BodyCollider.transform.position, RandomQuaternion(), Vector3.zero, Vector3.zero, 0L, ManagerRegistry.GameEntityManager);
        public static void SpazPropHuntObjects()
        {
            if (Time.time > Overpowered.propHuntSpazDelay)
            {
                Overpowered.propHuntSpazDelay = Time.time + 0.1f;
                Overpowered.propHuntSpazMode = !Overpowered.propHuntSpazMode;

                if (!Networking.IsMasterClient) { Notifications.SendFormat("red", "ERROR", "You are not master client."); return; }

                if (Networking.InRoom && ManagerRegistry.GorillaGameManager.GameType() == GameModeType.PropHunt)
                {
                    GameModes.SetPropHuntRoundStart(Overpowered.propHuntSpazMode ? 1 : 2);
                    GameModes.RandomizePropHuntSeed();
                }
            }
        }

        public static void SpazPropHunt()
        {
            if (Time.time > Overpowered.propHuntSpazDelay)
            {
                Overpowered.propHuntSpazDelay = Time.time + 0.1f;
                Overpowered.propHuntSpazMode = !Overpowered.propHuntSpazMode;

                if (!Networking.IsMasterClient) { Notifications.SendFormat("red", "ERROR", "You are not master client."); return; }

                if (Networking.InRoom && ManagerRegistry.GorillaGameManager.GameType() == GameModeType.PropHunt)
                {
                    GameModes.SetPropHuntRoundStart(Overpowered.propHuntSpazMode ? 0 : 1);
                }
            }
        }
        public static void ActivateGreyZoneGun(bool status)
        {
            GunLibrary.Target(gunTarget =>
            {
                Overpowered.greyZoneDelay = Time.time + 0.1f;
                ActivateGreyZone(status, gunTarget.GetPhotonPlayer());
            }, new GunLibrary.GunSettings { when = () => Time.time > Overpowered.greyZoneDelay });
        }

        public static void ActivateGreyZone(bool status, Player target)
        {
            if (!Networking.IsMasterClient)
            {
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
                return;
            }

            ViewSerialization.OverrideSerialization = () =>
            {
                MassSerialize(true, new[] { ManagerRegistry.GreyZoneManager.photonView });
                ViewSerialization.OverrideSerialization = null;
                return false;
            };

            Overpowered.wipeOverride ??= Coroutines.instance.StartCoroutine(Overpowered.ClearOverride());

            ManagerRegistry.GreyZoneManager.greyZoneActive = status;
            ManagerRegistry.GreyZoneManager.photonConnectedDuringActivation = Networking.InRoom;
            ManagerRegistry.GreyZoneManager.greyZoneActivationTime = (ManagerRegistry.GreyZoneManager.photonConnectedDuringActivation ? PhotonNetwork.Time : ((double)Time.time));

            SendSerialize(ManagerRegistry.GreyZoneManager.photonView, new RaiseEventOptions { TargetActors = new[] { target.ActorNumber } });
        }

        public static void ActivateGreyZone(bool status)
        {
            if (Networking.InRoom)
            {
                if (!Networking.IsMasterClient)
                {
                    Notifications.SendFormat("red", "ERROR", "You are not master client.");
                    return;
                }

                if (status)
                {
                    ManagerRegistry.GreyZoneManager.ActivateGreyZoneAuthority();
                }

                else if (!status)
                    ManagerRegistry.GreyZoneManager.DeactivateGreyZoneAuthority();
            }
        }
        public static void SpazGreyZoneGun()
        {
            if (Time.time > Overpowered.spazGreyDelay)
            {
                Overpowered.greyState = !Overpowered.greyState;
                Overpowered.spazGreyDelay = Time.time + 0.1f;
            }

            ActivateGreyZoneGun(Overpowered.greyState);
        }

        public static void SpazGreyZone()
        {
            if (Time.time > Overpowered.spazGreyDelay)
            {
                Overpowered.greyState = !Overpowered.greyState;
                ActivateGreyZone(Overpowered.greyState);
                Overpowered.spazGreyDelay = Time.time + 0.1f;
            }
        }

        private const int GreyZoneNormalGravityOption = 1;

        /// <summary>
        /// Keeps the grey zone event running forever, at night, with its normal gravity option.
        /// </summary>
        public static void GreyZoneLock()
        {
            if (!Networking.InRoom)
                return;

            if (!Networking.IsMasterClient)
            {
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
                return;
            }

            GreyZoneManager manager = ManagerRegistry.GreyZoneManager;

            if (!manager.GreyZoneActive)
                manager.ActivateGreyZoneAuthority();
            else // refresh the start time so the event's duration never runs out
                manager.greyZoneActivationTime = manager.photonConnectedDuringActivation ? PhotonNetwork.Time : Time.time;

            HarmonyLib.Traverse.Create(manager).Field("gravityFactorOptionSelection").SetValue(GreyZoneNormalGravityOption);
            ManagerRegistry.BetterDayNightManager.SetTimeOfDay(0);
        }

        public static void DisableGreyZoneLock()
        {
            if (!Networking.InRoom || !Networking.IsMasterClient)
                return;

            ManagerRegistry.GreyZoneManager.DeactivateGreyZoneAuthority();
            ManagerRegistry.GreyZoneManager.ForceStopGreyZone(); // cuts the ambience right away instead of fading it
        }

        private static Coroutine guardianSpamRoutine;

        public static void EnableGuardianSpam()
        {
            if (guardianSpamRoutine != null)
                Coroutines.instance.StopCoroutine(guardianSpamRoutine);

            guardianSpamRoutine = Coroutines.instance.StartCoroutine(GuardianSpamCoroutine());
        }

        public static void DisableGuardianSpam()
        {
            if (guardianSpamRoutine != null)
                Coroutines.instance.StopCoroutine(guardianSpamRoutine);

            guardianSpamRoutine = null;

            if (Networking.IsMasterClient)
            {
                foreach (GorillaGuardianZoneManager zone in GorillaGuardianZoneManager.zoneManagers.Where(zone => zone.enabled && zone.IsZoneValid()))
                    zone.SetGuardian(null);
            }
        }

        private static IEnumerator GuardianSpamCoroutine()
        {
            while (true)
            {
                if (!Networking.IsMasterClient)
                {
                    Notifications.SendFormat("red", "ERROR", "You are not master client.");
                    guardianSpamRoutine = null;
                    yield break;
                }

                List<GorillaGuardianZoneManager> zones = GorillaGuardianZoneManager.zoneManagers
                    .Where(zone => zone.enabled && zone.IsZoneValid())
                    .ToList();
                List<NetPlayer> players = ManagerRegistry.NetworkSystem.PlayerListOthers.ToList();

                if (ManagerRegistry.GorillaGameManager?.GameType() != GameModeType.Guardian || zones.Count == 0 || players.Count == 0)
                {
                    yield return new WaitForSeconds(1f);
                    continue;
                }

                GorillaGuardianZoneManager zone = zones[UnityEngine.Random.Range(0, zones.Count)];
                zone.SetGuardian(players[UnityEngine.Random.Range(0, players.Count)]);

                yield return new WaitForSeconds(0.5f);

                zone.SetGuardian(null);

                yield return new WaitForSeconds(0.1f);
            }
        }

        public static void ChangeLavaState(InfectionLavaController.RisingLavaState state)
        {
            InfectionLavaController controller = InfectionLavaController.ActiveControllers.FirstOrDefault();

            if (controller != null)
            {
                controller.JumpToState(state);
                controller.reliableState.stateStartTime = Networking.InRoom ? ManagerRegistry.NetworkSystem.SimTime : Time.timeAsDouble;
            }
        }

        public static bool spazLavaState;

        public static void SpazLava()
        {
            ChangeLavaState(spazLavaState ? InfectionLavaController.RisingLavaState.Full : InfectionLavaController.RisingLavaState.Drained);
            spazLavaState = !spazLavaState;
        }

        private static SharedBlocksTerminal GetTerminal() => GetAllType<SharedBlocksTerminal>().FirstOrDefault();

        public static void StealTerminal()
        {
            SharedBlocksTerminal terminal = GetTerminal();
            terminal?.SetTerminalDriver(PhotonNetwork.LocalPlayer.ActorNumber);
        }

        public static void LockTerminal()
        {
            SharedBlocksTerminal terminal = GetTerminal();
            terminal?.OnTerminalControlPressed();
        }

        public static void ClearTerminal()
        {
            SharedBlocksTerminal terminal = GetTerminal();
            terminal?.OnDeleteButtonPressed();
        }

        private static float terminalSpazDelay;
        public static void SpazTerminalMaps()
        {
            if (Time.time < terminalSpazDelay) return;
            terminalSpazDelay = Time.time + 0.025f;

            GetTerminal()?.OnRandomizeButtonPressed();
        }

        public static void SpazTerminalSearches()
        {
            if (Time.time < terminalSpazDelay) return;
            terminalSpazDelay = Time.time + 0.025f;

            GetTerminal()?.SelectMapIDAndOpenInfo("AAAAAAAA");
        }


        #region Beach / Sports Scoreboard

        /// <summary>
        /// Sports scoreboard control. Team 0 is blue, team 1 is orange, team 2 resets.
        /// </summary>
        // Credits to Malachi_New <@1276116949893517363>
        public static void BeachScore(int team)
        {
            if (!Networking.InRoom || Networking.IsMasterClient)
            {
                if (References.LocalRig.zoneEntity.currentZone == GTZone.beach)
                {
                    if (team == 2)
                        GorillaTag.Sports.SportScoreboard.Instance.ResetScores();
                    else
                        GorillaTag.Sports.SportScoreboard.Instance.TeamScored(team);
                }
                else
                    Notifications.SendFormat("red", "ERROR", "You must be in beach.");
            }
            else
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
        }

        private static float beachSpazDelay;
        // Credits to Malachi_New <@1276116949893517363>
        public static void BeachScoreSpaz()
        {
            if (Time.time < beachSpazDelay) return;
            beachSpazDelay = Time.time + 0.1f;

            BeachScore(Random.Range(0, 3));
        }

        #endregion

        #region Fossil Hunt

        /// <summary>
        /// Fossil hunt deposit control. Sets the fossil count on the deposit in the fossil hunt map.
        /// </summary>
        // Credits to Malachi_New <@1276116949893517363>
        public static void SetFossils(int value, string mode = null)
        {
            if (!Networking.IsMasterClient)
            {
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
                return;
            }

            if (References.LocalRig.zoneEntity.currentZone != GTZone.VIMExperience3)
            {
                Notifications.SendFormat("red", "ERROR", "You must be in the fossil hunt map.");
                return;
            }

            Voxels.VoxelSpawnableDeposit deposit = GetAllType<Voxels.VoxelSpawnableDeposit>().FirstOrDefault();
            if (deposit == null)
                return;

            GameEntity entity = deposit.GetComponent<GameEntity>();
            if (entity == null)
                return;

            long newState = mode switch
            {
                "Add 1" => entity.GetState() + 1,
                "Remove 1" => entity.GetState() - 1,
                "Spaz" => Random.Range(0, 100),
                _ => value
            };
            entity.RequestState(newState);
        }

        // Credits to Malachi_New <@1276116949893517363>
        public static void FossilSpaz() => SetFossils(0, "Spaz");

        // Credits to Malachi_New <@1276116949893517363>
        public static void BreakFossilHunt()
        {
            if (!Networking.IsMasterClient)
            {
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
                return;
            }

            foreach (Voxels.VoxelSpawnableDeposit deposit in GetAllType<Voxels.VoxelSpawnableDeposit>())
            {
                GameEntity entity = deposit.GetComponent<GameEntity>();
                entity?.RequestState(int.MinValue);
            }
        }

        #endregion

        #region Ranked

        /// <summary>
        /// Ranked control. Sets the ranked countdown threshold: 0.001e9 to break, 3 to fix, -67 to force start.
        /// </summary>
        // Credits to Malachi_New <@1276116949893517363>
        public static void SetRankedThreshold(float value)
        {
            if (!Networking.InRoom || Networking.IsMasterClient)
            {
                if (ManagerRegistry.GorillaGameManager.GameType() == GameModeType.InfectionCompetitive || References.LocalRig.zoneEntity.currentZone == GTZone.ranked)
                {
                    GorillaTagManager tagManager = ManagerRegistry.GorillaTagManager;
                    if (value != -67f)
                        tagManager.infectedModeThreshold = (int)value;
                    else if (tagManager.isCurrentlyTag)
                        tagManager.infectedModeThreshold = 0;
                    else
                        Notifications.SendFormat("red", "ERROR", "Ranked is already started.");
                }
                else
                    Notifications.SendFormat("red", "ERROR", "You must be in a ranked lobby.");
            }
            else
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
        }

        private static float rankedSpazDelay;
        // Credits to Malachi_New <@1276116949893517363>
        public static void SpazRankedCountdown()
        {
            if (Time.time < rankedSpazDelay) return;
            rankedSpazDelay = Time.time + 0.149f;

            SetRankedThreshold(Random.Range(3f, 1e9f));
        }

        #endregion

        #region Break Movement

        private const int BreakMovementEntityHash = 1517967647;

        private static bool InGhostReactor(VRRig rig) =>
            rig.zoneEntity.currentZone == GTZone.ghostReactor || rig.zoneEntity.currentZone == GTZone.ghostReactorDrill;

        /// <summary>
        /// Breaks the movement of a player by spawning the break movement entity on them.
        /// Locked to the ghost reactor map, where the game allows these entities.
        /// </summary>
        // Credits to Malachi_New <@1276116949893517363>
        public static void BreakMovementPlayer(VRRig target)
        {
            if (!Networking.IsMasterClient)
            {
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
                return;
            }

            if (!InGhostReactor(target))
            {
                Notifications.SendFormat("red", "ERROR", "This player must be in ghost reactor.");
                return;
            }

            GameEntityManager manager = GameEntityManager.GetManagerForZone(target.zoneEntity.currentZone);
            if (manager == null)
                return;

            iiMenu.Libraries.Entities.GameEntities.CreateItem(
                GetPlayerFromVRRig(target),
                BreakMovementEntityHash,
                target.transform.position,
                Quaternion.Euler(90f, 0f, 0f),
                Vector3.zero, Vector3.zero, manager: manager);
            iiMenu.Core.Security.RPCProtection();
        }

        // Credits to Malachi_New <@1276116949893517363>
        public static void BreakMovementGun()
        {
            GunLibrary.Target(gunTarget => BreakMovementPlayer(gunTarget), new GunLibrary.GunSettings { locks = true });
        }

        // Credits to Malachi_New <@1276116949893517363>
        public static void BreakMovementAll()
        {
            if (!Networking.IsMasterClient)
            {
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
                return;
            }

            foreach (VRRig rig in Players.ActiveRigs.Where(rig => !rig.isLocal && InGhostReactor(rig)))
                BreakMovementPlayer(rig);
        }

        // Credits to Malachi_New <@1276116949893517363>
        public static void BreakMovementAllExceptGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                if (!Networking.IsMasterClient)
                {
                    Notifications.SendFormat("red", "ERROR", "You are not master client.");
                    return;
                }

                foreach (VRRig rig in Players.ActiveRigs.Where(rig => !rig.isLocal && rig != gunTarget && InGhostReactor(rig)))
                    BreakMovementPlayer(rig);
            }, new GunLibrary.GunSettings { locks = true });
        }

        /// <summary>
        /// Breaks the movement of whoever you touch.
        /// </summary>
        // Credits to Malachi_New <@1276116949893517363>
        public static void BreakMovementTouch()
        {
            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (!(!rig.isLocal && InGhostReactor(rig)))
                    continue;

                if (Vector3.Distance(References.LocalRig.rightHandTransform.position, rig.transform.position) < 0.35f ||
                    Vector3.Distance(References.LocalRig.leftHandTransform.position, rig.transform.position) < 0.35f)
                    BreakMovementPlayer(rig);
            }
        }

        /// <summary>
        /// Breaks the movement of whoever touches you.
        /// </summary>
        // Credits to Malachi_New <@1276116949893517363>
        public static void BreakMovementOnTouch()
        {
            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (!(!rig.isLocal && InGhostReactor(rig)))
                    continue;

                if (Vector3.Distance(rig.rightHandTransform.position, References.LocalRig.transform.position) < 0.35f ||
                    Vector3.Distance(rig.leftHandTransform.position, References.LocalRig.transform.position) < 0.35f)
                    BreakMovementPlayer(rig);
            }
        }

        /// <summary>
        /// Fixes everyone's movement by destroying all float and break movement entities. Requires master client.
        /// </summary>
        public static void FixMovementAll()
        {
            if (!Networking.IsMasterClient)
            {
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
                return;
            }

            GameEntityManager manager = GameEntityManager.GetManagerForZone(References.LocalRig.zoneEntity.currentZone);
            if (manager == null)
                return;

            List<int> netIds = new List<int>();
            foreach (GameEntity entity in manager.entities)
            {
                if (entity == null || (entity.typeId != FloatEntityHash && entity.typeId != BreakMovementEntityHash))
                    continue;

                entity.gameObject.SetActive(true);
                int netId = entity.GetNetId();
                if (!netIds.Contains(netId))
                    netIds.Add(netId);
            }

            if (netIds.Count > 0)
            {
                manager.photonView.RPC("DestroyItemRPC", RpcTarget.All, new object[] { netIds.ToArray() });
                iiMenu.Core.Security.RPCProtection();
            }
        }

        private const int FloatEntityHash = 544609760;

        #endregion


        #region Player Visibility / Computer Kick

        /// <summary>
        /// Removes a player's cached instantiation from the room, so new joiners won't see them.
        /// </summary>
        public static void DestroyPlayer(VRRig target)
        {
            PhotonNetwork.OpRemoveCompleteCacheOfPlayer(Players.GetPlayerFromVRRig(target).ActorNumber);
        }

        public static void DestroyPlayerGun()
        {
            GunLibrary.Target(gunTarget => DestroyPlayer(gunTarget), new GunLibrary.GunSettings { locks = true });
        }

        public static void DestroyAllPlayers()
        {
            foreach (VRRig rig in Players.ActiveRigs.Where(rig => !rig.isLocal))
                DestroyPlayer(rig);
        }
        #endregion

        #region Cover (MonkeBlocks griefing)

        private const int CoverPieceType = 1858470402;
        private const string MonkeBlocksPath = "Environment Objects/MonkeBlocksRoomPersistent/";

        private static readonly Dictionary<int, Vector3> coverPositions = new Dictionary<int, Vector3>();

        /// <summary>Removes the cover blocks placed by <see cref="CoverObject"/> for that slot.</summary>
        // Credits to Malachi_New <@1276116949893517363>
        public static void UncoverObject(int n)
        {
            if (!coverPositions.TryGetValue(n, out Vector3 position))
                return;

            coverPositions.Remove(n);

            foreach (BuilderPiece piece in GetAllType<BuilderPiece>()
                .Where(piece => piece.gameObject.activeInHierarchy && !piece.isBuiltIntoTable && piece.pieceType == CoverPieceType)
                .Where(piece => Vector3.Distance(piece.transform.position, position) < 1.5f)
                .ToArray())
                Blocks.RecyclePiece(piece, true, 2);
        }

        /// <summary>
        /// Drops a frozen block over a monke blocks location, blocking it off. 0 entrance, 1 board,
        /// 2 computer, 3 gamemode changer, 4 size changers, 5 private plots, 6 elevator, 7 ShareMyBlocks.
        /// </summary>
        // Credits to Malachi_New <@1276116949893517363>
        public static void CoverObject(int n)
        {
            Vector3 position;
            Quaternion rotation;
            switch (n)
            {
                case 0:
                    position = GetObject(MonkeBlocksPath + "DropZones/DropZone_Hallway").transform.position + new Vector3(Random.Range(-1.13f, 1.2f), Random.Range(-0.8f, 1.248f), Random.Range(-0.35f, 0.65f));
                    rotation = Quaternion.Euler(180f, 120f, 90f);
                    break;
                case 1:
                    position = GetObject(MonkeBlocksPath + "AtticScoreBoard").transform.position + new Vector3(Random.Range(1.7f, 2.2f), Random.Range(0f, 0.8f), Random.Range(0.9f, 1.72f));
                    rotation = Quaternion.Euler(180f, 53f, 90f);
                    break;
                case 2:
                    position = GetObject(MonkeBlocksPath + "MonkeBlocksComputer/GorillaComputerObject/ComputerUI").transform.position + new Vector3(Random.Range(-0.4f, 0.75f), Random.Range(0.06f, 0.26f), Random.Range(-0.44f, 0.21f));
                    rotation = Quaternion.Euler(180f, 90f, 180f);
                    break;
                case 3:
                    position = GetObject("MonkeBlocksRoomScene/GameModeSelector_MonkeBlocks (prefab)").transform.position + new Vector3(Random.Range(-0.007f, 0.08f), Random.Range(0.34f, 0.73f), Random.Range(-0.49f, -0.2f));
                    rotation = Quaternion.Euler(180f, 100f, 90f);
                    break;
                case 4:
                    {
                        string shrinkPath = MonkeBlocksPath + "ShrinkStations/SnapPieceShrink01";
                        string glassPath = "/ScaleRoot/Builder_ShrinkStation/Builder_ShrinkStation_Glass";
                        GameObject[] stations =
                        {
                            GetObject(shrinkPath + glassPath),
                            GetObject(shrinkPath + " (1)" + glassPath),
                            GetObject(shrinkPath + " (2)" + glassPath),
                            GetObject(shrinkPath + " (3)" + glassPath)
                        };
                        GameObject station = stations[Random.Range(0, stations.Length)];
                        position = station.transform.position + new Vector3(Random.Range(-0.1f, 0.1f), Random.Range(-0.1f, 0.5f), Random.Range(-0.1f, 0.1f));
                        rotation = station.transform.rotation;
                        break;
                    }
                case 5:
                    {
                        var table = ManagerRegistry.GetBuilderTable();
                        if (table == null || table.allPrivatePlots.Count == 0)
                            return;

                        position = table.allPrivatePlots[Random.Range(0, table.allPrivatePlots.Count)].transform.position + new Vector3(Random.Range(-0.45f, 0.45f), Random.Range(0f, 1.2f), Random.Range(-0.45f, 0.45f));
                        rotation = Quaternion.identity;
                        break;
                    }
                case 6:
                    position = GetObject("Environment Objects/05Maze_PersistentObjects/GhostReactorElevatorManager/MonkeBlocksElevator/HasVisualComponents/GhostReactor_Elevator/GhostReactor_Elevator_Door_Top").transform.position + new Vector3(Random.Range(0.6f, 0.7f), Random.Range(-0.62f, 0.91f), Random.Range(-1.3f, 0.1f));
                    rotation = Quaternion.Euler(0f, 355f, 85f);
                    break;
                case 7:
                    position = new Vector3(Random.Range(-123.9f, -121.48f), Random.Range(18.8016f, 20.8f), -233.4f);
                    rotation = Quaternion.Euler(0f, 75f, 85f);
                    break;
                default:
                    return;
            }

            coverPositions[n] = position;
            iiMenu.Libraries.Entities.Blocks.CreatePiece(CoverPieceType, position, rotation, 0, overrideFreeze: true);
        }

        #endregion


        public static void InfectionToTag()
        {
            if (!Networking.IsMasterClient)
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
            else
            {
                GorillaTagManager gorillaTagManager = ManagerRegistry.GorillaTagManager;
                gorillaTagManager.infectedModeThreshold = PhotonNetwork.CurrentRoom.MaxPlayers + 1;
            }
        }

        public static void TagToInfection()
        {
            if (!Networking.IsMasterClient)
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
            else
            {
                GorillaTagManager gorillaTagManager = ManagerRegistry.GorillaTagManager;
                gorillaTagManager.infectedModeThreshold = 1;
            }
        }

        public static void FixThreshold()
        {
            GorillaTagManager gorillaTagManager = ManagerRegistry.GorillaTagManager;
            gorillaTagManager.infectedModeThreshold = 4;
        }
        public static void RockSelf()
        {
            if (PhotonNetwork.IsMasterClient)
                AddRock(Networking.LocalPlayer);
            else
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
        }

        public static void RockGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                Overpowered.rockDebounce = Time.time + 0.1f;
                if (PhotonNetwork.IsMasterClient)
                    AddRock(GetPlayerFromVRRig(gunTarget));
                else
                    Notifications.SendFormat("red", "ERROR", "You are not master client.");
            }, new GunLibrary.GunSettings { when = () => Time.time > Overpowered.rockDebounce });
        }

        public static void RockAura()
        {
            if (!Networking.InRoom) return;
            List<VRRig> nearbyPlayers = new List<VRRig>();

            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                if (Vector3.Distance(vrrig.transform.position, References.LocalRig.transform.position) < 4 && !vrrig.IsLocal())
                    nearbyPlayers.Add(vrrig);
                else if (nearbyPlayers.Contains(vrrig))
                    nearbyPlayers.Remove(vrrig);
            }

            if (nearbyPlayers.Count > 0)
            {
                foreach (VRRig nearbyPlayer in nearbyPlayers)
                {
                    if (Time.time > Overpowered.rockDebounce)
                    {
                        Overpowered.rockDebounce = Time.time + 0.1f;
                        if (PhotonNetwork.IsMasterClient)
                            AddRock(GetPlayerFromVRRig(nearbyPlayer));
                        else
                            Notifications.SendFormat("red", "ERROR", "You are not master client.");
                    }
                }
            }
        }

        public static void RockOnTouch()
        {
            if (!Networking.InRoom) return;

            List<VRRig> touchedPlayers = new List<VRRig>();

            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (!rig.IsLocal())
                {
                    if (rig.IsBeingTouched())
                    {
                        touchedPlayers.Add(rig);
                    }
                }
            }

            if (touchedPlayers.Count > 0)
            {
                foreach (VRRig rig in touchedPlayers)
                {
                    if (Time.time > Overpowered.rockDebounce)
                    {
                        Overpowered.rockDebounce = Time.time + 0.1f;
                        if (PhotonNetwork.IsMasterClient)
                            AddRock(rig.GetPlayer());
                        else
                            Notifications.SendFormat("red", "ERROR", "You are not master client.");
                    }
                }
            }
        }

        public static void RockAll()
        {
            if (Time.time > Overpowered.rockDebounce)
            {
                Overpowered.rockDebounce = Time.time + 0.1f;
                if (PhotonNetwork.IsMasterClient)
                    AddRock(GetRandomPlayer(true));
                else
                    Notifications.SendFormat("red", "ERROR", "You are not master client.");
            }
        }

        public static void SlowSelf()
        {
            NetPlayer player = PhotonNetwork.LocalPlayer;
            Overpowered.SetStatus(RoomSystem.StatusEffects.TaggedTime, new RaiseEventOptions { TargetActors = new[] { player.ActorNumber } });
            RPCProtection();
        }
        public static void SlowGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                NetPlayer player = GetPlayerFromVRRig(gunTarget);
                Overpowered.SetStatus(RoomSystem.StatusEffects.TaggedTime, new RaiseEventOptions { TargetActors = new[] { player.ActorNumber } });
                RPCProtection();
                Overpowered.slowDelay = Time.time + 1f;
            }, new GunLibrary.GunSettings { when = () => Time.time > Overpowered.slowDelay });
        }

        public static void SlowAura()
        {
            if (!Networking.InRoom) return;
            List<VRRig> nearbyPlayers = new List<VRRig>();

            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                if (Vector3.Distance(vrrig.transform.position, References.LocalRig.transform.position) < 4 && !vrrig.IsLocal())
                    nearbyPlayers.Add(vrrig);
                else if (nearbyPlayers.Contains(vrrig))
                    nearbyPlayers.Remove(vrrig);
            }

            if (nearbyPlayers.Count > 0)
            {
                foreach (VRRig nearbyPlayer in nearbyPlayers)
                {
                    NetPlayer player = GetPlayerFromVRRig(nearbyPlayer);
                    Overpowered.SetStatus(RoomSystem.StatusEffects.TaggedTime, new RaiseEventOptions { TargetActors = new[] { player.ActorNumber } });
                    RPCProtection();
                }
            }
        }

        public static void SlowOnTouch()
        {
            if (!Networking.InRoom) return;

            List<VRRig> touchedPlayers = new List<VRRig>();

            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (!rig.IsLocal())
                {
                    if (rig.IsBeingTouched())
                    {
                        touchedPlayers.Add(rig);
                    }
                }
            }

            if (touchedPlayers.Count > 0)
            {
                foreach (VRRig rig in touchedPlayers)
                {
                    NetPlayer player = rig.GetPlayer();
                    Overpowered.SetStatus(RoomSystem.StatusEffects.TaggedTime, new RaiseEventOptions { TargetActors = new[] { player.ActorNumber } });
                    RPCProtection();
                }
            }
        }

        public static void SlowAll()
        {
            if (Time.time > Overpowered.slowDelay)
            {
                Overpowered.SetStatus(RoomSystem.StatusEffects.TaggedTime, new RaiseEventOptions { Receivers = ReceiverGroup.Others });
                RPCProtection();
                Overpowered.slowDelay = Time.time + 1f;
            }
        }

        public static void VibrateSelf()
        {
            NetPlayer owner = PhotonNetwork.LocalPlayer;
            Overpowered.SetStatus(RoomSystem.StatusEffects.JoinedTaggedTime, new RaiseEventOptions { TargetActors = new[] { owner.ActorNumber } });
            RPCProtection();
        }
        public static void VibrateGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                NetPlayer owner = GetPlayerFromVRRig(gunTarget);
                Overpowered.SetStatus(RoomSystem.StatusEffects.JoinedTaggedTime, new RaiseEventOptions { TargetActors = new[] { owner.ActorNumber } });
                RPCProtection();
                Overpowered.vibrateDelay = Time.time + 0.5f;
            }, new GunLibrary.GunSettings { when = () => Time.time > Overpowered.vibrateDelay });
        }

        public static void VibrateAura()
        {
            if (!Networking.InRoom) return;
            List<VRRig> nearbyPlayers = new List<VRRig>();

            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                if (Vector3.Distance(vrrig.transform.position, References.LocalRig.transform.position) < 4 && !vrrig.IsLocal())
                    nearbyPlayers.Add(vrrig);
                else if (nearbyPlayers.Contains(vrrig))
                    nearbyPlayers.Remove(vrrig);
            }

            if (nearbyPlayers.Count > 0)
            {
                foreach (VRRig nearbyPlayer in nearbyPlayers)
                {
                    NetPlayer owner = GetPlayerFromVRRig(nearbyPlayer);
                    Overpowered.SetStatus(RoomSystem.StatusEffects.JoinedTaggedTime, new RaiseEventOptions { TargetActors = new[] { owner.ActorNumber } });
                    RPCProtection();
                }
            }
        }

        public static void VibrateOnTouch()
        {
            if (!Networking.InRoom) return;

            List<VRRig> touchedPlayers = new List<VRRig>();

            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (!rig.IsLocal())
                {
                    if (rig.IsBeingTouched())
                    {
                        touchedPlayers.Add(rig);
                    }
                }
            }

            if (touchedPlayers.Count > 0)
            {
                foreach (VRRig rig in touchedPlayers)
                {
                    NetPlayer owner = rig.GetPlayer();
                    Overpowered.SetStatus(RoomSystem.StatusEffects.JoinedTaggedTime, new RaiseEventOptions { TargetActors = new[] { owner.ActorNumber } });
                    RPCProtection();
                }
            }
        }

        public static void VibrateAll()
        {
            if (Time.time > Overpowered.vibrateDelay)
            {
                Overpowered.SetStatus(RoomSystem.StatusEffects.JoinedTaggedTime, new RaiseEventOptions { Receivers = ReceiverGroup.Others });
                RPCProtection();
                Overpowered.vibrateDelay = Time.time + 0.5f;
            }
        }

        public static void SoundSpam(int id)
        {
            if (rightGrab)
                Audio.PlayTag(id, 999999f);
        }

        public static void UpdateMasterLabel()
        {
            Module label = Manager.GetIndex("MasterLabel");
            if (label != null)
                label.displayName = Networking.IsMasterClient ? "You are master client." : "You are not master client.";
        }

        #region Variant Mods

        public static void PaintbrawlGodModeGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                if (!Networking.IsMasterClient)
                {
                    Notifications.SendFormat("red", "ERROR", "You are not master client.");
                    return;
                }

                GameModes.SetPaintbrawlHealth(GetPlayerFromVRRig(gunTarget), 4);
                materialDelay = Time.time + 0.1f;
            }, new GunLibrary.GunSettings { when = () => Time.time > materialDelay });
        }

        public static void PaintbrawlGodModeAll()
        {
            if (!Networking.IsMasterClient)
            {
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
                return;
            }

            foreach (Player player in PhotonNetwork.PlayerList)
                GameModes.SetPaintbrawlHealth(player.ActorNumber, 4);
        }

        public static void PaintbrawlHitGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                GameModes.ReportPaintbrawlHit(GetPlayerFromVRRig(gunTarget));
                materialDelay = Time.time + 0.3f;
            }, new GunLibrary.GunSettings { when = () => Time.time > materialDelay });
        }

        public static void PaintbrawlHitAll()
        {
            foreach (NetPlayer player in ManagerRegistry.NetworkSystem.PlayerListOthers)
                GameModes.ReportPaintbrawlHit(player);
        }

        public static void TakeoverAllTerminals()
        {
            if (!Networking.IsMasterClient)
            {
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
                return;
            }

            foreach (Player player in PhotonNetwork.PlayerListOthers)
                ManagerRegistry.VirtualStumpSerializer.SendRPC("SetTerminalControlStatus_RPC", true, false, player.ActorNumber);

            ManagerRegistry.VirtualStumpSerializer.SendRPC("SetTerminalControlStatus_RPC", true, true, PhotonNetwork.LocalPlayer.ActorNumber);
        }

        public static void MovePlayer(VRRig target, Vector3 velocity)
        {
            NetworkView view = GetNetworkViewFromVRRig(target);
            ViewSerialization.OverrideSerialization = () => { view.SendRPC("GuardianLaunchPlayer", RpcTarget.Others, velocity); RPCProtection(); return true; };
        }

        public static void MovePlayerGun(Vector3 velocity)
        {
            GunLibrary.Target(gunTarget =>
            {
                MovePlayer(gunTarget, velocity);
                Overpowered.guardianDelay = Time.time + 0.1f;
            }, new GunLibrary.GunSettings { when = () => Time.time > Overpowered.guardianDelay });
        }

        public static void MovePlayerForwardsGun() => MovePlayerGun(References.Player.headCollider.transform.forward * 20f);
        public static void MovePlayerBackwardsGun() => MovePlayerGun(-References.Player.headCollider.transform.forward * 20f);
        public static void MovePlayerUpwardsGun() => MovePlayerGun(Vector3.up * 20f);
        public static void MovePlayerRandomGun() => MovePlayerGun(RandomVector3(20f));

        public static void MovePlayerControllable()
        {
            if (rightTrigger > 0.5f && Time.time > Overpowered.guardianDelay)
            {
                Overpowered.guardianDelay = Time.time + 0.1f;
                VRRig target = GetClosestVRRig();
                if (target != null && !target.isLocal)
                    MovePlayer(target, new Vector3(rightJoystick.x, 0f, rightJoystick.y) * 20f);
            }
        }

        #endregion


        #region Zone Kick / App Quit / Auth

        private const int KickEntityHash = -20887423;
        private const int KickEntityCount = 101;

        /// <summary>
        /// Kicks a target from the lobby by burying them in invalid crash items and
        /// handing them the zone guard. Their client dies on the invalid entity hash.
        /// </summary>
        public static void ZoneKick(VRRig target)
        {
            GameEntityManager manager = GameEntityManager.GetManagerForZone(References.LocalRig.zoneEntity.currentZone);
            if (manager == null)
                return;

            VRRig rig = target;
            if (rig != null && InGRZone(rig) && InGRZone(References.LocalRig))
            {
                Vector3[] positions = Enumerable.Repeat(References.LocalRig.transform.position - new Vector3(0f, 2f, 0f), KickEntityCount).ToArray();
                Quaternion[] rotations = Enumerable.Repeat(Quaternion.identity, KickEntityCount).ToArray();
                int[] hashes = Enumerable.Repeat(KickEntityHash, KickEntityCount).ToArray();
                GameEntities.CreateItems(GetPlayerFromVRRig(rig), hashes, positions, rotations);
                if (manager.guard.isTrulyMine)
                    manager.guard.TransferOwnership(GetPlayerFromVRRig(rig));
                RPCProtection();
            }
            else
                Notifications.SendFormat("red", "ERROR", "Selected player and you must be in ghost reactor.");
        }

        private static bool InGRZone(VRRig rig) =>
            rig != null && (rig.zoneEntity.currentZone == GTZone.ghostReactor || rig.zoneEntity.currentZone == GTZone.ghostReactorDrill);

        // Credits to Malachi_New <@1276116949893517363>
        public static void ZoneKickAll()
        {
            foreach (VRRig rig in Players.ActiveRigs.Where(r => r != null && !r.IsLocal() && InGRZone(r)))
                ZoneKick(rig);
        }

        public static void ZoneKickGun()
        {
            GunLibrary.Target(gunTarget => ZoneKick(gunTarget), new GunLibrary.GunSettings { locks = true });
        }

        /// <summary>
        /// Touch someone to kick them from the lobby.
        /// </summary>
        public static void ZoneKickTouch()
        {
            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (!(rig != null && !rig.IsLocal()))
                    continue;

                if (Vector3.Distance(References.RightHand.position, rig.transform.position) < 0.35f || Vector3.Distance(References.LeftHand.position, rig.transform.position) < 0.35f)
                    ZoneKick(rig);
            }
        }

        /// <summary>
        /// When someone touches you, they get kicked from the lobby.
        /// </summary>
        public static void ZoneKickOnTouch()
        {
            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (!(rig != null && !rig.IsLocal()))
                    continue;

                if (Vector3.Distance(rig.rightHandTransform.position, References.LocalRig.transform.position) < 0.35f || Vector3.Distance(rig.leftHandTransform.position, References.LocalRig.transform.position) < 0.35f)
                    ZoneKick(rig);
            }
        }

        /// <summary>
        /// App quits a target with a poisoned zone table: serialized zone components,
        /// then an int.MaxValue entity count, a -2 type id, a garbage packed position
        /// and 0xFFFFFF7F filler padded to the 15360 buffer before compression.
        /// </summary>
        public static void ZoneAppQuit(VRRig target)
        {
            GameEntityManager manager = GameEntityManager.GetManagerForZone(target.zoneEntity.currentZone);
            if (manager == null)
                return;

            byte[] poisoned;
            using (System.IO.MemoryStream stream = new System.IO.MemoryStream(1024))
            {
                using (System.IO.BinaryWriter writer = new System.IO.BinaryWriter(stream, System.Text.Encoding.UTF8, true))
                {
                    List<IGameEntityZoneComponent> components = manager.zoneComponents;
                    if (components != null)
                    {
                        foreach (IGameEntityZoneComponent component in components)
                            component.SerializeZoneData(writer);
                    }

                    long garbage = 1048576L;
                    writer.Write(int.MaxValue);
                    writer.Write(-2);
                    writer.Write(0);
                    writer.Write(garbage | (garbage << 21) | (garbage << 42));
                    writer.Write(0);
                    writer.Flush();
                }

                byte[] raw = stream.ToArray();
                byte[] padded = new byte[15360];
                int used = Math.Min(raw.Length, padded.Length);
                Buffer.BlockCopy(raw, 0, padded, 0, used);

                // 0xFFFFFF7F filler to the end of the buffer: deserializer reads NaN-ish floats forever.
                for (int i = used; i + 4 <= padded.Length; i += 4)
                {
                    padded[i] = 255;
                    padded[i + 1] = 255;
                    padded[i + 2] = 255;
                    padded[i + 3] = 127;
                }

                poisoned = Ionic.Zlib.GZipStream.CompressBuffer(padded);
            }

            manager.photonView.RPC("SendTableDataRPC", GetPlayerFromVRRig(target), 0, poisoned.Length, poisoned);
            RPCProtection();
        }

        public static void ZoneAppQuitAll()
        {
            foreach (VRRig rig in Players.ActiveRigs.Where(r => r != null && !r.IsLocal() && InGRZone(r)))
                ZoneAppQuit(rig);
        }

        public static void ZoneAppQuitGun()
        {
            GunLibrary.Target(gunTarget => ZoneAppQuit(gunTarget), new GunLibrary.GunSettings { locks = true });
        }

        /// <summary>
        /// Touch someone to app quit them.
        /// </summary>
        public static void ZoneAppQuitTouch()
        {
            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (!(rig != null && !rig.IsLocal()))
                    continue;

                if (Vector3.Distance(References.RightHand.position, rig.transform.position) < 0.35f || Vector3.Distance(References.LeftHand.position, rig.transform.position) < 0.35f)
                    ZoneAppQuit(rig);
            }
        }

        /// <summary>
        /// When someone touches you, they get app quitted.
        /// </summary>
        public static void ZoneAppQuitOnTouch()
        {
            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (!(rig != null && !rig.IsLocal()))
                    continue;

                if (Vector3.Distance(rig.rightHandTransform.position, References.LocalRig.transform.position) < 0.35f || Vector3.Distance(rig.leftHandTransform.position, References.LocalRig.transform.position) < 0.35f)
                    ZoneAppQuit(rig);
            }
        }

        /// <summary>
        /// Kicks everyone that comes near you.
        /// </summary>
        public static void ZoneKickAura()
        {
            if (!Networking.IsMasterClient)
                return;

            foreach (VRRig rig in Players.ActiveRigs.Where(r => r != null && !r.IsLocal() && Vector3.Distance(r.transform.position, References.LocalRig.transform.position) < 3f))
                ZoneKick(rig);
        }

        /// <summary>
        /// Instantly crashes everyone that comes near you.
        /// </summary>
        public static void InstantCrashAura()
        {
            foreach (VRRig rig in Players.ActiveRigs.Where(r => r != null && !r.IsLocal() && Vector3.Distance(r.transform.position, References.LocalRig.transform.position) < 3f))
                ZoneAppQuit(rig);
        }


        #endregion

        #endregion
    }
}
