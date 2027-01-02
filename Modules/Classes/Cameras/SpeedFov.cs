/*
 * ii's Stupid Menu  Modules/Classes/Camera/SpeedFov.cs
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
using iiMenu.Libraries.Core;
using iiMenu.Modules.Categories;
using UnityEngine;
using static iiMenu.Frontend.Settings;

namespace iiMenu.Modules.Classes.Cameras
{
    /// <summary>Widens the cameras on the computer while you move fast. The view other mods set is the minimum.</summary>
    public static class SpeedFov
    {
        private const float MaxFov = 130f;
        private const float MaxSpeed = 100f;

        public static int strength = 25, start = 5, full = 15, smoothness = 4;

        public static bool Enabled { get; private set; }

        /// <summary>Degrees added for your own speed, 0 when off.</summary>
        public static float Extra => Enabled ? own.Extra : 0f;

        /// <summary>Your own speed in meters per second at normal size, smoothed.</summary>
        public static float Speed => Enabled ? own.Speed : 0f;

        private static readonly SpeedEase own = new SpeedEase(), watched = new SpeedEase();
        private static readonly TeleportFilter teleports = new TeleportFilter();
        private static readonly Widened screen = new Widened(), held = new Widened();
        private static int tickedFrame = -1;

        public static void Enable()
        {
            own.Reset();
            watched.Reset();
            teleports.Reset();
            Application.onBeforeRender -= Show;
            Application.onBeforeRender += Show;
            Enabled = true;
        }

        public static void Disable()
        {
            Application.onBeforeRender -= Show;
            Restore();
            Enabled = false;
        }

        /// <summary>Gives the cameras back the view the other mods set, before those mods run.</summary>
        public static void Restore()
        {
            if (!Enabled) return;
            screen.Restore();
            held.Restore();
        }

        /// <summary>Runs after every mod that moves a camera.</summary>
        public static void Update()
        {
            if (!Enabled) return;
            if (tickedFrame != Time.frameCount)
            {
                tickedFrame = Time.frameCount;
                Tick();
            }
            Show();
        }

        private static void Tick()
        {
            // A hitch would otherwise finish the whole change in one frame
            float delta = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float mine = References.Player == null ? 0f
                : teleports.Filter(Clean(References.Player.AveragedVelocity, References.Player.scale), References.Player.velocityHistorySize);

            own.Step(mine, delta, strength, start, full, smoothness);

            if (Casting.Active && Casting.config.view == Casting.View.Path)
                watched.Reset();
            else
                watched.Step(WatchedSpeed(mine), delta, strength, start, full, smoothness);
        }

        // Cameras that stand still or fly on their own get nothing
        private static float WatchedSpeed(float mine)
        {
            // The mouse has to keep hitting the buttons of a menu on the computer
            if (menu != null && isOnPC) return 0f;
            if (!Casting.Active) return Important.CameraFollowsYou ? mine : 0f;

            switch (Casting.config.view)
            {
                case Casting.View.Selfie:
                    return mine;
                case Casting.View.FirstPerson:
                case Casting.View.ThirdPerson:
                    VRRig rig = Casting.Target;
                    return rig == null ? 0f : rig == References.LocalRig ? mine : Clean(rig.LatestVelocity(), rig.scaleFactor);
                default:
                    return 0f;
            }
        }

        private static float Clean(Vector3 velocity, float scale)
        {
            float speed = velocity.magnitude / Mathf.Max(scale, 0.01f);
            return float.IsFinite(speed) ? Mathf.Min(speed, MaxSpeed) : 0f;
        }

        // Again right before drawing, because the game's own camera can set its view after the mods
        [BeforeRenderOrder(-1000)]
        private static void Show()
        {
            screen.Show(TPC);
            held.Show(Important.HeldCamera);
        }

        public static float Widen(float fov) => Enabled ? Widen(fov, watched.Extra) : fov;

        // A zoomed in view gets less, or the zoom would be gone
        private static float Widen(float fov, float extra) =>
            Mathf.Max(fov, Mathf.Min(fov + extra * Mathf.Clamp01(fov / 60f), MaxFov));

        private class Widened
        {
            private Camera camera;
            private float normal, shown;

            public void Show(Camera target)
            {
                if (!ReferenceEquals(camera, target))
                {
                    Restore();
                    camera = target;
                    shown = float.NaN;
                }
                if (camera == null) return;

                if (camera.fieldOfView != shown)
                    normal = camera.fieldOfView;
                float wanted = Widen(normal, watched.Extra);
                if (camera.fieldOfView != wanted)
                    camera.fieldOfView = wanted;
                shown = camera.fieldOfView;
            }

            // A different value means that something else has set the view since
            public void Restore()
            {
                if (camera != null && camera.fieldOfView == shown)
                    camera.fieldOfView = normal;
                shown = float.NaN;
            }
        }
    }
}
