/*
 * ii's Stupid Menu  Modules/Classes/Toys/ToyTank.cs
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

using iiMenu.Libraries.Audio;
using UnityEngine;
using static iiMenu.Modules.Classes.Toys.ToyKit;

namespace iiMenu.Modules.Classes.Toys
{
    /// <summary>A small tank you climb into. Only you and your friends see it, but your own gorilla really rides along with it.</summary>
    public static class ToyTank
    {
        private const float TopSpeed = 7f, TurnSpeed = 75f, HalfWidth = 0.75f, HalfLength = 1.1f, StepHeight = 0.7f;
        private static readonly Vector3 Seat = new Vector3(0f, 1.5f, -0.15f), Pivot = new Vector3(0f, 0.92f, 0f);

        private static GameObject hull, turret, barrel;
        private static AudioSource engine;
        private static float speed, fallSpeed, yaw, turretYaw, barrelPitch, recoil, nextShell, nextBullet;
        private static Vector3 position, up = Vector3.up;
        private static bool gripHeld, exitHeld;

        public static bool Driving { get; private set; }

        public static readonly ToyWeapon Shell = new ToyWeapon { name = "Tank Shell", fire = ToyFire.Shot, damage = 160, color = new Color(1f, 0.7f, 0.3f), shot = new ToyShotSpec { speed = 45f, gravity = 0.5f, size = 0.09f, blast = 5.5f, trail = true, fuse = 6f } };

        public static void Spawn()
        {
            if (!ToyPlayer.Ready || !ToyWorld.Exists)
                return;

            Remove();
            MakeModel(out hull, out turret, out barrel);

            engine = ToyWorld.Speaker("Engine", hull.transform);
            Loop(engine, "engine", false);
            SharedSounds.Share(engine, SharedSounds.Toys);

            Vector3 forward = Vector3.ProjectOnPlane(ToyPlayer.Forward, Vector3.up);
            yaw = forward.sqrMagnitude > 0.001f ? Quaternion.LookRotation(forward).eulerAngles.y : 0f;
            Vector3 spot = ToyPlayer.Head + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * 2.6f;
            if (Physics.Raycast(spot + Vector3.up, Vector3.down, out RaycastHit floor, 20f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                spot = floor.point;
            position = spot;
            yaw += 90f;
            speed = fallSpeed = turretYaw = barrelPitch = recoil = 0f;
            up = Vector3.up;
            ToyWorld.Play("clang", spot, 0.7f, 0.5f);
        }

        public static void MakeModel(out GameObject hull, out GameObject turret, out GameObject barrel)
        {
            Color32 green = Rgb(96, 118, 62), dark = Rgb(66, 82, 44), black = Rgb(40, 42, 46), gray = Rgb(96, 100, 108);
            ToyMesh body = new ToyMesh().Box(new Vector3(0f, 0.55f, 0f), new Vector3(1.05f, 0.42f, 2f), green, 1f, 0.75f).Box(new Vector3(0f, 0.78f, -0.08f), new Vector3(1.4f, 0.12f, 1.75f), dark)
                .Box(new Vector3(0f, 0.62f, 1f), new Vector3(0.9f, 0.14f, 0.16f), dark).Box(new Vector3(-0.4f, 0.72f, 0.98f), Vector3.one * 0.1f, Rgb(255, 236, 170), glow: true).Box(new Vector3(0.4f, 0.72f, 0.98f), Vector3.one * 0.1f, Rgb(255, 236, 170), glow: true)
                .Tube(new Vector3(0.45f, 0.7f, -1.05f), new Vector3(0.45f, 0.7f, -1.2f), 0.06f, 0.06f, black).Tube(new Vector3(-0.45f, 0.7f, -1.05f), new Vector3(-0.45f, 0.7f, -1.2f), 0.06f, 0.06f, black);
            foreach (float side in new[] { -0.64f, 0.64f })
            {
                body.Box(new Vector3(side, 0.34f, 0f), new Vector3(0.26f, 0.4f, 1.8f), black).Box(new Vector3(side, 0.4f, 1f), new Vector3(0.26f, 0.28f, 0.3f), black, 1f, 0.5f).Box(new Vector3(side, 0.4f, -1f), new Vector3(0.26f, 0.2f, 0.3f), black);
                for (int i = 0; i < 5; i++)
                    body.Tube(new Vector3(side - 0.14f, 0.3f, -0.75f + i * 0.37f), new Vector3(side + 0.14f, 0.3f, -0.75f + i * 0.37f), 0.16f, 0.16f, gray, 10);
            }
            hull = body.Make("iiMenu_Tank", ToyWorld.Root);
            turret = new ToyMesh().Box(new Vector3(0f, 0.12f, -0.05f), new Vector3(0.95f, 0.3f, 1f), green, 0.75f, 0.85f).Box(new Vector3(0f, 0.29f, -0.1f), new Vector3(0.62f, 0.05f, 0.62f), dark).Tube(new Vector3(0f, 0.3f, -0.15f), new Vector3(0f, 0.33f, -0.15f), 0.24f, 0.24f, black, 14)
                .Box(new Vector3(0f, 0.12f, 0.46f), new Vector3(0.34f, 0.24f, 0.14f), dark).Tube(new Vector3(-0.38f, 0.26f, -0.4f), new Vector3(-0.38f, 1f, -0.46f), 0.008f, 0.005f, black).Make("Turret", hull.transform);
            turret.transform.localPosition = Pivot;
            barrel = new ToyMesh().Tube(Vector3.zero, new Vector3(0f, 0f, 1.15f), 0.075f, 0.06f, dark, 10).Tube(new Vector3(0f, 0f, 1.1f), new Vector3(0f, 0f, 1.32f), 0.09f, 0.09f, black, 10).Tube(new Vector3(0.17f, 0f, 0f), new Vector3(0.17f, 0f, 0.4f), 0.025f, 0.02f, black).Make("Barrel", turret.transform);
            barrel.transform.localPosition = new Vector3(0f, 0.12f, 0.45f);
        }

        public static bool State(out Transform body, out float turretTurn, out float barrelTurn)
        {
            body = hull != null ? hull.transform : null;
            turretTurn = turretYaw;
            barrelTurn = barrelPitch;
            return hull != null;
        }

        public static void Remove()
        {
            if (hull != null)
                Object.Destroy(hull);
            hull = turret = barrel = null;
            engine = null;
            Driving = false;
        }

        public static void Update()
        {
            if (hull == null)
                return;

            float delta = Mathf.Min(Time.deltaTime, 0.05f);
            bool grip = ToyPlayer.Grip(true) || ToyPlayer.Grip(false);
            bool exit = ToyPlayer.Secondary(false) || ToyPlayer.Secondary(true);

            if (!Driving && grip && !gripHeld && NearHatch())
            {
                Driving = true;
                ToyWorld.Play("clang", position, 0.6f, 0.6f);
            }
            else if (Driving && exit && !exitHeld)
            {
                Driving = false;
                speed = 0f;
                engine.Stop();
                ToyPlayer.Carry(hull.transform.TransformPoint(new Vector3(0f, 2.4f, -0.2f)), up * 2f);
            }
            gripHeld = grip;
            exitHeld = exit;

            Vector2 stick = Driving ? ToyPlayer.Stick(true) : Vector2.zero;
            speed = Mathf.MoveTowards(speed, stick.y * TopSpeed, delta * (Mathf.Abs(stick.y) > 0.1f ? 7f : 10f));
            yaw += stick.x * TurnSpeed * delta;
            Drive(delta);

            recoil = Mathf.Lerp(recoil, 0f, 1f - Mathf.Exp(-6f * delta));
            Quaternion facing = Quaternion.LookRotation(Vector3.ProjectOnPlane(Quaternion.Euler(0f, yaw, 0f) * Vector3.forward, up).normalized, up);
            hull.transform.SetPositionAndRotation(position, Quaternion.Slerp(hull.transform.rotation, facing, 1f - Mathf.Exp(-10f * delta)));

            if (Driving && !engine.isPlaying)
                engine.Play();
            if (engine.isPlaying)
            {
                engine.volume = 0.5f * ToyWorld.Volume;
                engine.pitch = 0.9f + Mathf.Abs(speed) / TopSpeed * 0.8f;
            }

            if (!Driving)
                return;

            ToyPlayer.Carry(hull.transform.TransformPoint(Seat), Vector3.zero);
            ToyPlayer.Hand(false, out _, out Quaternion aim);
            Vector3 local = Quaternion.Inverse(hull.transform.rotation) * (aim * Vector3.forward);
            turretYaw = Mathf.MoveTowardsAngle(turretYaw, Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, 130f * delta);
            barrelPitch = Mathf.MoveTowards(barrelPitch, Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(local.y, -1f, 1f)) * Mathf.Rad2Deg, -40f, 9f), 90f * delta);
            turret.transform.localRotation = Quaternion.Euler(0f, turretYaw, 0f);
            barrel.transform.localRotation = Quaternion.Euler(barrelPitch, 0f, 0f);
            barrel.transform.localPosition = new Vector3(0f, 0.12f, 0.45f - recoil * 0.3f);

            Vector3 way = barrel.transform.forward;
            if (ToyPlayer.Trigger(false) && Time.time > nextShell)
            {
                nextShell = Time.time + 1.3f;
                recoil = 1f;
                speed -= Vector3.Dot(way, facing * Vector3.forward) * 1.5f;
                Vector3 muzzle = barrel.transform.TransformPoint(new Vector3(0f, 0f, 1.4f));
                ToyWorld.Play("shotgun", muzzle, 1f, 0.6f);
                ToyWorld.Shake(muzzle, 0.5f, 8f);
                ToyWorld.Puff(muzzle, way * 2f, new Color(1f, 0.8f, 0.4f), 0.9f, 0.1f);
                for (int i = 0; i < 5; i++)
                    ToyWorld.Puff(muzzle, way * 3f + Random.insideUnitSphere, new Color(0.7f, 0.68f, 0.65f, 0.6f), 0.6f, 0.9f);
                ToyShots.Launch(Shell, barrel.transform.TransformPoint(new Vector3(0f, 0f, 1f)), barrel.transform.rotation, way * Shell.shot.speed, 1.6f);
                ToyPlayer.Vibrate(false, 2f, 0.15f);
            }

            if (ToyPlayer.Trigger(true) && Time.time > nextBullet)
            {
                nextBullet = Time.time + 0.09f;
                Vector3 muzzle = barrel.transform.TransformPoint(new Vector3(0.17f, 0f, 0.42f)), shotWay = Quaternion.Euler(Random.insideUnitSphere * 1.2f) * way;
                bool any = Physics.Raycast(muzzle, shotWay, out RaycastHit hit, 150f, ToyPlayer.MapMask | ToyPlayer.PropMask, QueryTriggerInteraction.Ignore);
                ToyWorld.Trace(muzzle, any ? hit.point : muzzle + shotWay * 150f, new Color(1f, 0.8f, 0.4f, 0.8f), 0.012f, 0.07f);
                ToyWorld.Puff(muzzle, Vector3.zero, new Color(1f, 0.85f, 0.5f), 0.2f, 0.05f);
                ToyWorld.Play("smg", muzzle, 0.6f, 0.8f);
                ToyPlayer.Vibrate(true, 0.5f, 0.04f);
                ToyNet.Fired(ToyNet.TankGun, true, any && ToyWorld.TargetOf(hit.collider) == null, muzzle, any ? hit.point : muzzle + shotWay * 150f);
                if (!any)
                    return;
                IToyTarget target = ToyWorld.TargetOf(hit.collider);
                if (target != null)
                    target.Hit(new ToyHit { point = hit.point, push = shotWay * 2f, damage = 14f });
                else
                    ToyWorld.Mark(hit.point, hit.normal, 0.08f);
                ToyWorld.Sparks(hit.point, hit.normal, new Color(1f, 0.8f, 0.45f), 3, 2.5f, 0.014f, 0.3f);
            }
        }

        private static bool NearHatch()
        {
            Vector3 hatch = hull.transform.TransformPoint(new Vector3(0f, 1.2f, -0.1f));
            foreach (bool left in new[] { true, false })
            {
                ToyPlayer.Hand(left, out Vector3 hand, out _);
                if (ToyPlayer.Grip(left) && Vector3.Distance(hand, hatch) < 1.3f)
                    return true;
            }
            return false;
        }

        private static void Drive(float delta)
        {
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            Vector3 way = turn * Vector3.forward * Mathf.Sign(speed);
            float step = Mathf.Abs(speed) * delta;
            if (step > 0.0001f)
            {
                Vector3 middle = position + Vector3.up * (StepHeight + 0.45f);
                if (Physics.BoxCast(middle, new Vector3(HalfWidth * 0.8f, 0.35f, 0.1f), way, out RaycastHit wall, turn, HalfLength + step, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) && wall.normal.y < 0.55f)
                {
                    if (Mathf.Abs(speed) > 3f)
                        ToyWorld.Shake(position, 0.3f, 6f);
                    speed = 0f;
                }
                else
                {
                    position += way * step;
                    int count = ToyWorld.Near(position + Vector3.up * 0.6f, 1.2f, out Collider[] found);
                    for (int i = 0; i < count && step > 0.01f; i++)
                        ToyWorld.TargetOf(found[i])?.Hit(new ToyHit { point = found[i].bounds.center, push = way * 2f + Vector3.up, damage = 8f, blast = true });
                }
            }

            int grounded = 0;
            Vector3 total = Vector3.zero;
            float highest = float.MinValue;
            Vector3 right = turn * Vector3.right * HalfWidth, front = turn * Vector3.forward * HalfLength * 0.8f;
            Vector3 frontLeft = Vector3.zero, frontRight = Vector3.zero, backLeft = Vector3.zero, backRight = Vector3.zero;
            for (int i = 0; i < 4; i++)
            {
                Vector3 corner = position + (i % 2 == 0 ? -right : right) + (i < 2 ? front : -front);
                bool hit = Physics.Raycast(corner + Vector3.up * StepHeight, Vector3.down, out RaycastHit floor, StepHeight + 0.6f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore);
                Vector3 point = hit ? floor.point : corner + Vector3.down * 0.35f;
                if (hit)
                {
                    grounded++;
                    highest = Mathf.Max(highest, point.y);
                }
                total += point;
                if (i == 0) frontLeft = point;
                else if (i == 1) frontRight = point;
                else if (i == 2) backLeft = point;
                else backRight = point;
            }

            if (grounded > 0)
            {
                fallSpeed = 0f;
                float target = Mathf.Max(total.y / 4f, highest - 0.35f);
                position.y = Mathf.Lerp(position.y, target, 1f - Mathf.Exp(-12f * delta));
                Vector3 slope = Vector3.Cross(frontRight - backLeft, frontLeft - backRight).normalized;
                if (slope.y < 0f)
                    slope = -slope;
                if (slope.y > 0.6f)
                    up = Vector3.Slerp(up, slope, 1f - Mathf.Exp(-8f * delta));
            }
            else
            {
                fallSpeed = Mathf.Min(fallSpeed + 9.8f * delta, 30f);
                float drop = fallSpeed * delta;
                position.y -= Physics.Raycast(position + Vector3.up * 0.3f, Vector3.down, out RaycastHit floor, drop + 0.3f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) ? Mathf.Max(0f, floor.distance - 0.3f) : drop;
                up = Vector3.Slerp(up, Vector3.up, 2f * delta);
                if (position.y < ToyPlayer.Head.y - 60f && !Driving)
                    Remove();
            }
        }
    }
}
