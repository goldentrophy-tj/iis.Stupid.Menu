/*
 * ii's Stupid Menu  Libraries/Holdables/Gliders.cs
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
using iiMenu.Extensions;
using iiMenu.Modules.Classes;
using System;
using System.Linq;
using UnityEngine;
using static iiMenu.Extensions.GameObj;
using static iiMenu.Extensions.Players;
using static iiMenu.Extensions.Random;
using static iiMenu.Libraries.Controls.Controllers;
using static iiMenu.Modules.Classes.GunLibrary;
using Random = UnityEngine.Random;

namespace iiMenu.Libraries.Holdables
{
    public static class Gliders
    {
        public static void GliderGun()
        {
            GunLibrary.Point(NewPointer =>
            {
                foreach (GliderHoldable glider in GetAllType<GliderHoldable>())
                {
                    if (glider.GetView.Owner == PhotonNetwork.LocalPlayer)
                        glider.gameObject.transform.position = NewPointer.transform.position + Vector3.up;
                    else
                        glider.OnHover(null, null);
                }
            });
        }

        /// <summary>
        /// Shoot someone and annoy them with gliders, spawning gliders at their face repeatedly.
        /// </summary>
        public static void GliderAnnoyGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                foreach (GliderHoldable glider in GetAllType<GliderHoldable>())
                {
                    if (glider.GetView.Owner == PhotonNetwork.LocalPlayer)
                        glider.gameObject.transform.position = gunTarget.transform.position + new Vector3(0f, 1.6f, 0f);
                    else
                        glider.OnHover(null, null);
                }
            }, new GunLibrary.GunSettings { locks = true });
        }

        /// <summary>
        /// Shoot gliders like a minigun from your hand when holding grip.
        /// </summary>
        public static void GliderMinigun()
        {
            if (!rightGrab)
                return;

            if (Time.time > gliderMinigunDelay)
            {
                gliderMinigunDelay = Time.time + 0.1f;

                GliderHoldable[] gliders = GetAllType<GliderHoldable>();
                if (gliders.Length == 0)
                    return;

                gliderMinigunIndex++;
                if (gliderMinigunIndex >= gliders.Length)
                    gliderMinigunIndex = 0;

                GliderHoldable glider = gliders[gliderMinigunIndex];
                if (glider.GetView.Owner == PhotonNetwork.LocalPlayer || glider.GetView.Controller == PhotonNetwork.LocalPlayer)
                {
                    glider.gameObject.transform.position = References.RightHand.position + new Vector3(0f, 0.5f, 0f);
                    glider.gameObject.transform.rotation = References.RightHand.rotation;

                    Rigidbody rigidbody = glider.gameObject.GetComponent<Rigidbody>();
                    rigidbody.isKinematic = false;
                    rigidbody.useGravity = true;
                    rigidbody.linearVelocity = References.RightHand.rotation * Vector3.forward * -35f;
                }
                else
                    glider.OnHover(null, null);
            }
        }

        private static int gliderMinigunIndex;
        private static float gliderMinigunDelay;

        public static void ModifyGliderSpeed(float pullUpLiftBonus, float dragVsSpeedDragFactor)
        {
            foreach (GliderHoldable glider in GetAllType<GliderHoldable>())
            {
                glider.pullUpLiftBonus = pullUpLiftBonus;
                glider.dragVsSpeedDragFactor = dragVsSpeedDragFactor;
            }
        }

        public static void FixGliderSpeed()
        {
            foreach (GliderHoldable glider in GetAllType<GliderHoldable>())
            {
                glider.pullUpLiftBonus = 0.1f;
                glider.dragVsSpeedDragFactor = 0.2f;
            }
        }

        private static float[] visualizerHeights = Array.Empty<float>();

        /// <summary>
        /// Rings every glider around your head, rising and falling with your microphone volume.
        /// </summary>
        public static void GliderAudioVisualizer()
        {
            GliderHoldable[] gliders = GetAllType<GliderHoldable>();
            if (visualizerHeights.Length != gliders.Length)
                visualizerHeights = new float[gliders.Length];

            // GetRecorderLoudness is 0 when the rig has no loudness component
            float loudness = References.LocalRig.GetRecorderLoudness();
            Vector3 center = References.HeadCollider.transform.position;
            float spin = Time.time * 0.3f;

            for (int i = 0; i < gliders.Length; i++)
            {
                GliderHoldable glider = gliders[i];
                if (glider.GetView.Owner != PhotonNetwork.LocalPlayer)
                {
                    glider.OnHover(null, null);
                    continue;
                }

                visualizerHeights[i] = Mathf.Lerp(visualizerHeights[i], loudness * 5f, Time.deltaTime * 10f);

                float angle = spin + Mathf.PI * 2f / gliders.Length * i;
                Vector3 outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));

                glider.gameObject.transform.position = center + outward * 6f + Vector3.up * (visualizerHeights[i] - 1f);
                glider.gameObject.transform.rotation = Quaternion.LookRotation(outward);
            }
        }

        public static void GrabGliders()
        {
            if (rightGrab)
            {
                foreach (GliderHoldable glider in GetAllType<GliderHoldable>())
                {
                    if (glider.GetView.Owner == PhotonNetwork.LocalPlayer)
                    {
                        glider.gameObject.transform.position = References.RightHand.position;
                        glider.gameObject.transform.rotation = References.RightHand.rotation;
                    }
                    else
                        glider.OnHover(null, null);
                }
            }
        }

        public static void RespawnGliders()
        {
            foreach (GliderHoldable glider in GetAllType<GliderHoldable>())
            {
                if (glider.GetView.Owner == PhotonNetwork.LocalPlayer)
                    glider.Respawn();
                else
                    glider.OnHover(null, null);
            }
        }

        public static void SpazGliders()
        {
            foreach (GliderHoldable glider in GetAllType<GliderHoldable>())
            {
                if (glider.GetView.Owner == PhotonNetwork.LocalPlayer)
                    glider.gameObject.transform.rotation = RandomQuaternion();
                else
                    glider.OnHover(null, null);
            }
        }

        public static void GliderAura()
        {
            foreach (GliderHoldable glider in GetAllType<GliderHoldable>())
            {
                if (glider.GetView.Owner == PhotonNetwork.LocalPlayer)
                {
                    glider.gameObject.transform.position = References.HeadCollider.transform.position + RandomVector3();
                    glider.gameObject.transform.rotation = RandomQuaternion();
                }
                else
                    glider.OnHover(null, null);
            }
        }

        public static void OrbitGliders()
        {
            GliderHoldable[] them = GetAllType<GliderHoldable>();
            int index = 0;
            foreach (GliderHoldable glider in them)
            {
                if (glider.GetView.Owner == PhotonNetwork.LocalPlayer)
                {
                    float offset = 360f / them.Length * index;
                    glider.gameObject.transform.position = References.HeadCollider.transform.position + new Vector3(MathF.Cos(offset + (float)Time.frameCount / 30) * 5f, 2, MathF.Sin(offset + (float)Time.frameCount / 30) * 5f);
                }
                else
                    glider.OnHover(null, null);

                index++;
            }
        }

        public static void DestroyGliders()
        {
            foreach (GliderHoldable glider in GetAllType<GliderHoldable>())
            {
                if (glider.GetView.Owner == PhotonNetwork.LocalPlayer)
                    glider.gameObject.transform.position = new Vector3(99999f, 99999f, 99999f);
                else
                    glider.OnHover(null, null);
            }
        }

        public static void GliderBlindGun()
        {
            GunLibrary.Aim(GunData =>
            {
                RaycastHit Ray = GunData.Ray;

                if (GetGunInput(true))
                {
                    VRRig gunTarget = Ray.collider?.GetComponentInParent<VRRig>();
                    if (gunTarget && !gunTarget.IsLocal())
                    {
                        gunLocked = true;
                        lockTarget = gunTarget;
                    }
                }

                if (gunLocked)
                {
                    foreach (GliderHoldable glider in GetAllType<GliderHoldable>())
                    {
                        if (glider.GetView.Owner == PhotonNetwork.LocalPlayer)
                        {
                            glider.gameObject.transform.position = lockTarget.headMesh.transform.position;
                            glider.gameObject.transform.rotation = Quaternion.Euler(new Vector3(Random.Range(0, 360), Random.Range(0, 360), Random.Range(0, 360)));
                        }
                        else
                            glider.OnHover(null, null);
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

        public static void GliderBlindAll()
        {
            GliderHoldable[] those = GetAllType<GliderHoldable>();
            int index = 0;
            foreach (var vrrig in Players.ActiveRigs)
            {
                if (!(!vrrig.isLocal))
                    continue;

                try
                {
                    GliderHoldable glider = those[index];
                    if (glider.GetView.Owner == PhotonNetwork.LocalPlayer)
                    {
                        glider.gameObject.transform.position = vrrig.headMesh.transform.position;
                        glider.gameObject.transform.rotation = Quaternion.Euler(new Vector3(Random.Range(0, 360), Random.Range(0, 360), Random.Range(0, 360)));
                    }
                    else
                        glider.OnHover(null, null);
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
                index++;
            }
        }
    }
}
