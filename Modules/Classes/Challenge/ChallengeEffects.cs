/*
 * ii's Stupid Menu  Modules/Classes/Challenge/ChallengeEffects.cs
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

using iiMenu.Modules.Classes.Stream;
using System.Collections.Generic;
using System.Linq;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Modules.Categories;
using GorillaTagScripts;
using GorillaTag.Rendering;
using UnityEngine;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes.Challenge
{
    /// <summary>The fixed list of effects that Challenge Mode and Stream Chat Control pick from. All of them only change your own screen or body.</summary>
    public static class ChallengeEffects
    {
        private static readonly string[] timeMods = { "Morning Time", "Day Time", "Noon Time", "Evening Time", "Night Time" };
        private static readonly string[] fogMods = { "Enable Fog", "Disable Fog", "LSD" };
        private static readonly string[] shapeMods = { "Wide Monkes", "Tall Monkes", "Short Monkes", "Thin Monkes", "Long Monkes", "Flat Monkes", "2D Monkes", "Size Changer" };
        private static readonly string[] gravityMods = { "Low Gravity", "High Gravity", "Zero Gravity", "Reverse Gravity", "Feather Falling" };
        private static readonly string[] cameraMods = { "Flip Camera", "Nausea", "Third Person Camera", "Spectate Gun", $"Free Camera {Strings.Bracket("green", "J")}" };

        public static readonly Effect Faster = new Effect { name = "Faster", group = "speed", normal = 1.3f, amount = 1.3f, moves = true };
        public static readonly Effect Slower = new Effect { name = "Slower", group = "speed", normal = 0.75f, amount = 0.75f, moves = true };
        public static readonly Effect Bigger = new Effect { name = "Bigger", group = "shape", clashes = shapeMods, normal = 1.6f, amount = 1.6f, moves = true };
        public static readonly Effect Smaller = new Effect { name = "Smaller", group = "shape", clashes = shapeMods, normal = 0.5f, amount = 0.5f, moves = true };

        /// <summary>What the realistic challenge turns on, in this order.</summary>
        public static readonly Effect[] Realistic =
        {
            new Effect { name = "Realistic Textures", module = "Realistic Textures" },
            new Effect { name = "Shaders", module = "Shaders" },
            new Effect { name = "Wet World", module = "Wet World" },
            new Effect { name = "Realistic Fur", module = "Realistic Fur" },
            new Effect { name = "Rain", module = "Rainy Weather", clashes = new[] { "Clear Weather" } },
            new Effect { name = "Evening", group = "time", clashes = timeMods, allowed = CanSetTime, begin =() => BeginTime(7), tick = KeepTime, end = EndTime },
            new Effect { name = "Fog", group = "fog", clashes = fogMods, allowed = HasZone, tick =() => SetFog(new Color32(200, 205, 215, 110), 60f, 20f, 40f), end = EndFog }
        };

        private static readonly Effect[] others =
        {
            new Effect { name = "Old Textures", module = "OG Textures", clashes = new[] { "Realistic Textures", "Realistic Fur", "Wet World" } },
            new Effect { name = "Glowing Gorillas", module = "Rig Glow" },
            new Effect { name = "Snow", module = "Enable Snow" },
            new Effect { name = "Night", group = "time", clashes = timeMods, allowed = CanSetTime, begin =() => BeginTime(0), tick = KeepTime, end = EndTime },
            new Effect { name = "Rainbow Tint", group = "fog", clashes = fogMods, allowed = HasZone, tick = Rainbow, end = EndFog },
            new Effect { name = "Legs", module = "Legs", clashes = new[] { "Human Rig", "Mech" } },
            new Effect { name = "Wide Gorillas", module = "Wide Monkes", group = "shape", clashes = shapeMods },
            new Effect { name = "Tall Gorillas", module = "Tall Monkes", group = "shape", clashes = shapeMods },
            new Effect { name = "Short Gorillas", module = "Short Monkes", group = "shape", clashes = shapeMods },
            new Effect { name = "Flat Gorillas", module = "Flat Monkes", group = "shape", clashes = shapeMods },
            new Effect { name = "Stretched Screen", module = "Stretchres" },
            new Effect { name = "Low Resolution", module = "Low Resolution" },
            new Effect { name = "Third Person", module = "Third Person Camera", clashes = cameraMods },
            Faster, Slower, Bigger, Smaller,
            new Effect { name = "Low Gravity", module = "Low Gravity", group = "gravity", clashes = gravityMods, moves = true },
            new Effect { name = "High Gravity", module = "High Gravity", group = "gravity", clashes = gravityMods, moves = true },
            new Effect { name = "Bouncy", module = "Bouncy", moves = true },
            new Effect { name = "Slippery", module = "Slippery Hands", clashes = new[] { "Grippy Hands" }, moves = true }
        };

        public static readonly EffectRunner Runner = new EffectRunner(Realistic.Concat(others).ToArray());

        /// <summary>A setting for every effect that takes it off the list.</summary>
        public static Module[] Switches() => Runner.all.Select(effect => new Module
        {
            name = $"Disable {effect.name} Effect",
            enableMethod = () => effect.off = true,
            disableMethod = () => effect.off = false,
            toolTip = $"Takes {effect.name} off the list, so it is never picked."
        }).ToArray();

        /// <summary>Tag games in public rooms, where other people should not decide how you move.</summary>
        public static bool PublicGame => Networking.InRoom && !ManagerRegistry.NetworkSystem.SessionIsPrivate && !Overpowered.IsModded(false);

        private static readonly List<Effect> ready = new List<Effect>();

        /// <summary>A random effect that can start now and is not in the list, or null.</summary>
        public static Effect Pick(ICollection<Effect> except = null)
        {
            bool still = PublicGame;
            ready.Clear();
            foreach (Effect effect in Runner.all)
                if (!(still && effect.moves) && except?.Contains(effect) != true && effect.Ready(Runner.all, Time.unscaledTime))
                    ready.Add(effect);
            return ready.Count > 0 ? ready[Random.Range(0, ready.Count)] : null;
        }

        #region Update

        private static int lastFrame;
        private static string room;

        /// <summary>Both mods call this every frame, and it runs once.</summary>
        public static void Update()
        {
            if (lastFrame == Time.frameCount) return;
            lastFrame = Time.frameCount;

            string now = Networking.InRoom ? Networking.RoomName : null;
            if (room != null && now != room)
            {
                Runner.StopEverything(Time.unscaledTime);
                ChallengeMode.Reset(false);
                ChatControl.Restart();
            }
            room = now;

            Runner.Tick(Time.unscaledTime);
            Scale();
        }

        /// <summary>Lets go of everything one of the two mods started, right away.</summary>
        public static void Release(string owner)
        {
            Runner.StopAll(owner, Time.unscaledTime);
            Scale();
        }

        private static Scaled speed, jump, size;
        private static bool speedOn, sizeOn;

        private static void Scale()
        {
            if (References.Player == null) return;

            bool speeds = Faster.Running || Slower.Running;
            if (speeds)
            {
                float factor = Faster.Running ? Faster.amount : Slower.amount;
                References.Player.maxJumpSpeed = speed.Times(References.Player.maxJumpSpeed, factor);
                References.Player.jumpMultiplier = jump.Times(References.Player.jumpMultiplier, factor);
            }
            else if (speedOn)
            {
                References.Player.maxJumpSpeed = speed.Back(References.Player.maxJumpSpeed);
                References.Player.jumpMultiplier = jump.Back(References.Player.jumpMultiplier);
            }
            speedOn = speeds;

            bool sizes = Bigger.Running || Smaller.Running;
            if (sizes)
                References.Player.nativeScale = size.Times(References.Player.nativeScale, Bigger.Running ? Bigger.amount : Smaller.amount);
            else if (sizeOn)
                References.Player.nativeScale = size.Back(References.Player.nativeScale);
            sizeOn = sizes;
        }

        #endregion

        #region Time of day

        private static int hour, oldHour;
        private static bool oldFixed;

        // The game tells new players the time of a subscribed host, so then it would not only be yours
        private static bool CanSetTime() =>
            ManagerRegistry.BetterDayNightManager != null && !(Networking.InRoom && ManagerRegistry.NetworkSystem.IsMasterClient && SubscriptionManager.IsLocalSubscribed());

        private static void BeginTime(int index)
        {
            BetterDayNightManager clock = ManagerRegistry.BetterDayNightManager;
            oldFixed = clock.currentSetting != TimeSettings.Normal;
            oldHour = clock.lastSentTimeIndex;
            hour = index;
            clock.SetTimeOfDay(hour, true);
        }

        private static void KeepTime()
        {
            BetterDayNightManager clock = ManagerRegistry.BetterDayNightManager;
            if (clock.currentSetting != TimeSettings.Normal) return;
            // Joining a room puts the clock back to normal
            oldFixed = false;
            clock.SetTimeOfDay(hour, true);
        }

        private static void EndTime()
        {
            BetterDayNightManager clock = ManagerRegistry.BetterDayNightManager;
            if (oldFixed && oldHour >= 0) clock.SetTimeOfDay(oldHour, true);
            else clock.ClearTimeOfDay(true);
        }

        #endregion

        #region Fog

        private static readonly Dictionary<ZoneShaderSettings, System.Action> zones = new Dictionary<ZoneShaderSettings, System.Action>();

        private static bool HasZone() => ManagerRegistry.ZoneShaderSettings != null;

        private static void Rainbow()
        {
            Color color = Color.HSVToRGB(Time.unscaledTime / 15f % 1f, 0.8f, 1f);
            color.a = 0.12f;
            SetFog(color, 0f, float.MaxValue, 0f);
        }

        // The fog is written into the settings of the map part you are in, so each one gets its own back
        private static void SetFog(Color color, float depth, float height, float fade)
        {
            ZoneShaderSettings zone = ManagerRegistry.ZoneShaderSettings;
            if (zone == null) return;

            if (!zones.ContainsKey(zone))
            {
                var (colorMode, oldColor, depthMode, oldDepth) = (zone.groundFogColor_overrideMode, zone.groundFogColor, zone.groundFogDepthFade_overrideMode, zone._groundFogDepthFadeSize);
                var (heightMode, oldHeight, fadeMode, oldFade) = (zone.groundFogHeight_overrideMode, zone.groundFogHeight, zone.groundFogHeightFade_overrideMode, zone._groundFogHeightFadeSize);
                zones[zone] = () =>
                {
                    (zone.groundFogColor_overrideMode, zone.groundFogColor, zone.groundFogDepthFade_overrideMode, zone._groundFogDepthFadeSize) = (colorMode, oldColor, depthMode, oldDepth);
                    (zone.groundFogHeight_overrideMode, zone.groundFogHeight, zone.groundFogHeightFade_overrideMode, zone._groundFogHeightFadeSize) = (heightMode, oldHeight, fadeMode, oldFade);
                };
            }
            else if (zone.groundFogColor == color) return;
            zone.SetGroundFogValue(color, depth, height, fade);
        }

        private static void EndFog()
        {
            foreach (KeyValuePair<ZoneShaderSettings, System.Action> zone in zones)
                if (zone.Key != null) zone.Value();
            zones.Clear();
            if (HasZone()) ManagerRegistry.ZoneShaderSettings.BecomeActiveInstance(true);
        }

        #endregion
    }
}
