/*
 * ii's Stupid Menu  Libraries/Holdables/Balls.cs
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

using iiMenu.Core;
using iiMenu.Libraries.Interface;
using iiMenu.Modules.Classes;
using UnityEngine;
using static iiMenu.Extensions.GameObj;
using static iiMenu.Extensions.Random;
using static iiMenu.Libraries.Controls.Controllers;
using static iiMenu.Libraries.Networking.LocalPlayer;

namespace iiMenu.Libraries.Holdables
{
    public static class Balls
    {
        public static float ballSizeScale = 1f;

        public static void BallGun()
        {
            GunLibrary.Point(NewPointer =>
            {
                foreach (TransferrableBall ball in GetAllType<TransferrableBall>())
                    ball.transform.position = NewPointer.transform.position + Vector3.up;
            });
        }

        public static void GrabBalls()
        {
            if (rightGrab)
            {
                foreach (TransferrableBall ball in GetAllType<TransferrableBall>())
                {
                    ball.transform.position = References.RightHand.position;
                    ball.transform.rotation = References.RightHand.rotation;
                }
            }
        }

        public static void StealBalls()
        {
            foreach (TransferrableBall ball in GetAllType<TransferrableBall>())
                if (!ball.IsMyItem())
                    ball.WorldShareableRequestOwnership();
        }

        public static void SpazBalls()
        {
            foreach (TransferrableBall ball in GetAllType<TransferrableBall>())
                ball.transform.rotation = RandomQuaternion();
        }

        public static void OrbitBalls()
        {
            TransferrableBall[] them = GetAllType<TransferrableBall>();
            int index = 0;
            foreach (TransferrableBall ball in them)
            {
                float offset = 360f / them.Length * index;
                ball.transform.position = References.HeadCollider.transform.position + new Vector3(Mathf.Cos(offset + (float)Time.frameCount / 30) * 2f, 1, Mathf.Sin(offset + (float)Time.frameCount / 30) * 2f);
                index++;
            }
        }

        public static void BallAura()
        {
            foreach (TransferrableBall ball in GetAllType<TransferrableBall>())
            {
                ball.transform.position = References.HeadCollider.transform.position + RandomVector3();
                ball.transform.rotation = RandomQuaternion();
            }
        }

        public static void DestroyBalls()
        {
            foreach (TransferrableBall ball in GetAllType<TransferrableBall>())
                ball.transform.position = new Vector3(99999f, 99999f, 99999f);
        }

        public static void BallSizeChanger()
        {
            if (rightTrigger > 0.5f)
                ballSizeScale += 0.1f;
            if (rightGrab)
                ballSizeScale -= 0.1f;

            ballSizeScale = Mathf.Max(ballSizeScale, 0.05f);

            foreach (TransferrableBall ball in GetAllType<TransferrableBall>())
                ball.transform.localScale = Vector3.one * ballSizeScale;
        }

        public static void BecomeBall()
        {
            References.LocalRig.enabled = false;
            References.LocalRig.transform.position = References.BodyCollider.transform.position - Vector3.up * 99999f;

            foreach (TransferrableBall ball in GetAllType<TransferrableBall>())
                ball.transform.position = References.BodyCollider.transform.position;
        }

        private static float nextBeachBallFind, nextBeachBallError;

        private static GameObject GetBeachBall()
        {
            if (!iiMenu.Core.Networking.IsMasterClient)
            {
                BeachBallError("You need to be the master client of the room to move the beach ball.");
                return null;
            }

            GameObject beachBall = GetObject("BeachBall");
            if (beachBall != null)
                return beachBall;

            if (Time.time >= nextBeachBallFind)
            {
                nextBeachBallFind = Time.time + 1f;
                BeachBallError("Couldn't find the beach ball in this room.");
            }
            return null;
        }

        private static void BeachBallError(string message)
        {
            if (Time.time < nextBeachBallError)
                return;

            nextBeachBallError = Time.time + 3f;
            Notifications.SendFormat("red", "ERROR", message);
        }

        public static void BeachBallGun()
        {
            GunLibrary.Point(NewPointer =>
            {
                GameObject beachBall = GetBeachBall();
                if (beachBall != null)
                    beachBall.transform.position = NewPointer.transform.position + Vector3.up / 2;
            });
        }

        public static void GrabBeachBall()
        {
            if (!rightGrab)
                return;

            GameObject beachBall = GetBeachBall();
            if (beachBall != null)
            {
                beachBall.transform.position = References.RightHand.position;
                beachBall.transform.rotation = References.RightHand.rotation;
            }
        }

        public static void SpazBeachBall()
        {
            GameObject beachBall = GetBeachBall();
            if (beachBall != null)
                beachBall.transform.rotation = RandomQuaternion();
        }

        public static void OrbitBeachBall()
        {
            GameObject beachBall = GetBeachBall();
            if (beachBall != null)
                beachBall.transform.position = References.HeadCollider.transform.position + new Vector3(Mathf.Cos((float)Time.frameCount / 30) * 2f, 1, Mathf.Sin((float)Time.frameCount / 30) * 2f);
        }

        public static void BeachBallAura()
        {
            GameObject beachBall = GetBeachBall();
            if (beachBall != null)
            {
                beachBall.transform.position = References.HeadCollider.transform.position + RandomVector3();
                beachBall.transform.rotation = RandomQuaternion();
            }
        }

        public static void RideBeachBall()
        {
            GameObject beachBall = GetBeachBall();
            if (beachBall == null)
                return;

            TeleportPlayer(beachBall.transform.position);
            References.Rigidbody.linearVelocity = Vector3.zero;
        }

        public static void BecomeBeachBall()
        {
            GameObject beachBall = GetBeachBall();
            if (beachBall == null)
                return;

            References.LocalRig.enabled = false;
            References.LocalRig.transform.position = References.BodyCollider.transform.position - Vector3.up * 99999f;

            beachBall.transform.position = References.BodyCollider.transform.position;
        }

        private static Vector3? frozenBeachBall;

        public static void FreezeBeachBall()
        {
            GameObject beachBall = GetBeachBall();
            if (beachBall == null)
                return;

            frozenBeachBall ??= beachBall.transform.position;
            beachBall.transform.position = frozenBeachBall.Value;

            if (beachBall.TryGetComponent(out Rigidbody rigidbody))
            {
                rigidbody.linearVelocity = Vector3.zero;
                rigidbody.angularVelocity = Vector3.zero;
            }
        }

        public static void UnfreezeBeachBall() => frozenBeachBall = null;

        public static void DestroyBeachBall()
        {
            GameObject beachBall = GetBeachBall();
            if (beachBall != null)
                beachBall.transform.position = new Vector3(99999f, 99999f, 99999f);
        }
    }
}
