/*
 * ii's Stupid Menu  Patches/SIGadgetPatches.cs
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

using HarmonyLib;
using GorillaGameModes;
using System.Collections.Generic;

namespace iiMenu.Patches
{
    /// <summary>
    /// Gadget stat modifiers for super infection gadgets. Each toggle is driven by
    /// its matching module; the patches apply the stat changes every authority update.
    /// </summary>
    public static class GadgetPatches
    {
        // Thrusters
        public static bool infiniteThrusterFuel;
        public static int thrusterSpeedMode; // 0 normal, 1 fast, 2 super fast, 3 slow
        private static readonly float[] ThrusterSpeeds = { 0f, 25f, 50f, 6.5f };
        private static float thrusterOgForce, thrusterOgHorizontal, thrusterOgVertical;

        [HarmonyPatch(typeof(SIGadgetWristJet), nameof(SIGadgetWristJet.OnUpdateAuthority))]
        private static class ThrusterPatch
        {
            private static void Postfix(SIGadgetWristJet __instance, float dt)
            {
                if (iiMenu.Core.ManagerRegistry.GorillaGameManager.GameType() != GameModeType.SuperInfect)
                    return;

                if (thrusterOgVertical == 0f)
                {
                    thrusterOgForce = __instance.jetForce;
                    thrusterOgHorizontal = __instance.maxHorizontalSpeed;
                    thrusterOgVertical = __instance.maxVerticalSpeed;
                }

                if (infiniteThrusterFuel)
                    __instance.fuelSpendRate = 0f;

                bool normal = ThrusterSpeeds[thrusterSpeedMode] == 0f;
                __instance.jetForce = normal ? thrusterOgForce : ThrusterSpeeds[thrusterSpeedMode];
                __instance.maxHorizontalSpeed = normal ? thrusterOgHorizontal : ThrusterSpeeds[thrusterSpeedMode];
                __instance.maxVerticalSpeed = normal ? thrusterOgVertical : ThrusterSpeeds[thrusterSpeedMode];
            }
        }

        // Yo-Yo
        public static bool noYoyoCooldown;
        public static int yoyoStrengthMode; // 0 normal, 1 strong, 2 super strong
        public static int yoyoDistanceMode; // 0 normal, 1 far, 2 super far
        private static readonly float[] YoyoYankSpeeds = { 11f, 18f, 45f };
        private static readonly float[] YoyoThrowMultipliers = { 1.5f, 3f, 6.7f };
        private static readonly Dictionary<SIGadgetDashYoyo, float[]> yoyoOriginals = new Dictionary<SIGadgetDashYoyo, float[]>();

        [HarmonyPatch(typeof(SIGadgetDashYoyo), nameof(SIGadgetDashYoyo.OnUpdateAuthority))]
        private static class YoyoPatch
        {
            // Credits to Malachi_New <@1276116949893517363>
            private static void Postfix(SIGadgetDashYoyo __instance, float dt)
            {
                if (iiMenu.Core.ManagerRegistry.GorillaGameManager.GameType() != GameModeType.SuperInfect)
                    return;
                bool modded = noYoyoCooldown || yoyoStrengthMode > 0 || yoyoDistanceMode > 0;
                if (!yoyoOriginals.TryGetValue(__instance, out float[] og))
                {
                    if (!modded)
                        return;

                    og = new[]
                    {
                        __instance.m_postYankCooldown,
                        __instance.m_waitBeforeAutoReturn,
                        __instance.m_maxYankRecheckTime,
                        __instance.m_yankMinDistance,
                        __instance.m_minThrowSpeed,
                        __instance.m_yankMinSpeed,
                        __instance.m_yankMaxSpeed,
                        __instance.m_throwMultiplierDefault,
                        __instance.m_throwMultiplierUpgrade
                    };
                    yoyoOriginals.Add(__instance, og);
                }

                bool strong = yoyoStrengthMode > 0, far = yoyoDistanceMode > 0;
                __instance.m_postYankCooldown = noYoyoCooldown ? 0f : og[0];
                __instance.m_waitBeforeAutoReturn = noYoyoCooldown ? 0f : og[1];
                __instance.m_maxYankRecheckTime = far || noYoyoCooldown ? YoyoThrowMultipliers[yoyoDistanceMode] : og[2];
                __instance.m_yankMinDistance = noYoyoCooldown ? 0f : og[3];
                __instance.m_minThrowSpeed = strong ? YoyoYankSpeeds[yoyoStrengthMode] : og[4];
                __instance.m_yankMinSpeed = strong ? YoyoYankSpeeds[yoyoStrengthMode] : og[5];
                __instance.m_yankMaxSpeed = strong ? YoyoYankSpeeds[yoyoStrengthMode] : og[6];
                __instance.m_throwMultiplierDefault = far ? YoyoThrowMultipliers[yoyoDistanceMode] : og[7];
                __instance.m_throwMultiplierUpgrade = far ? YoyoThrowMultipliers[yoyoDistanceMode] : og[8];

                if (!modded)
                    yoyoOriginals.Remove(__instance);
            }
        }

        // Stilts
        public static int stiltLengthMode; // 0 normal, 1 long, 2 super long, 3 max
        public static bool fastStiltExtension;
        public static bool fastMotorizedStilt;
        private static readonly Dictionary<SIGadgetStilt, float[]> stiltOriginals = new Dictionary<SIGadgetStilt, float[]>();
        private static readonly float[][] StiltLengths = { new[] { 4f, 4f, 4f }, new[] { 8f, 8f, 8f }, new[] { 20f, 20f, 20f } };

        [HarmonyPatch(typeof(SIGadgetStilt), nameof(SIGadgetStilt.OnUpdateAuthority))]
        private static class StiltPatch
        {
            // Credits to Malachi_New <@1276116949893517363>
            private static void Postfix(SIGadgetStilt __instance, float dt)
            {
                if (iiMenu.Core.ManagerRegistry.GorillaGameManager.GameType() != GameModeType.SuperInfect)
                    return;
                if (!stiltOriginals.TryGetValue(__instance, out float[] og))
                {
                    og = new[]
                    {
                        __instance.maxLengthNormal,
                        __instance.extendSpeedNormal,
                        __instance.retractSpeedNormal,
                        __instance.maxLengthUpgraded,
                        __instance.extendSpeedUpgraded,
                        __instance.retractSpeedUpgraded,
                        __instance.rotateSpeedFactor,
                        __instance.maxArmLength
                    };
                    stiltOriginals.Add(__instance, og);
                }

                if (stiltLengthMode > 0)
                {
                    float[] lengths = StiltLengths[stiltLengthMode - 1];
                    __instance.maxLengthNormal = lengths[0];
                    __instance.maxLengthUpgraded = lengths[1];
                    __instance.maxArmLength = lengths[2];
                }
                else
                {
                    __instance.maxLengthNormal = og[0];
                    __instance.maxLengthUpgraded = og[3];
                    __instance.maxArmLength = og[7];
                }

                __instance.extendSpeedNormal = fastStiltExtension ? 100f : og[1];
                __instance.retractSpeedNormal = fastStiltExtension ? 100f : og[2];
                __instance.rotateSpeedFactor = fastMotorizedStilt ? 5555f : og[6];
            }
        }

        // Blasters
        public static bool noBlasterCooldown;

        [HarmonyPatch(typeof(SIGadgetChargeBlaster), nameof(SIGadgetChargeBlaster.OnUpdateAuthority))]
        private static class ChargeBlasterPatch
        {
            // Credits to Malachi_New <@1276116949893517363>
            private static void Postfix(SIGadgetChargeBlaster __instance, float dt)
            {
                if (iiMenu.Core.ManagerRegistry.GorillaGameManager.GameType() == GameModeType.SuperInfect)
                    __instance.fireCooldown = noBlasterCooldown ? 0.0001f : 0.2f;
            }
        }

        [HarmonyPatch(typeof(SIGadgetCooldownBlaster), nameof(SIGadgetCooldownBlaster.OnUpdateAuthority))]
        private static class CooldownBlasterPatch
        {
            // Credits to Malachi_New <@1276116949893517363>
            private static void Postfix(SIGadgetCooldownBlaster __instance, float dt)
            {
                if (iiMenu.Core.ManagerRegistry.GorillaGameManager.GameType() == GameModeType.SuperInfect)
                    __instance.fireCooldown = noBlasterCooldown ? 0.0001f : 0.5f;
            }
        }

        [HarmonyPatch(typeof(SIPlayer), nameof(SIPlayer.PlayerKnockback))]
        private static class AntiBlasterKnockbackPatch
        {
            public static bool enabled;

            private static bool Prefix()
            {
                return !enabled;
            }
        }

        public static bool antiBlasterKnockback
        {
            get => AntiBlasterKnockbackPatch.enabled;
            set => AntiBlasterKnockbackPatch.enabled = value;
        }

        // Zipline
        public static bool fastZipline;
        public static bool infiniteZiplineUses;
        private static readonly Dictionary<SIGadgetLaserZipline, object[]> ziplineOriginals = new Dictionary<SIGadgetLaserZipline, object[]>();
        private static bool ziplineRestored;

        [HarmonyPatch(typeof(SIGadgetLaserZipline), nameof(SIGadgetLaserZipline.OnUpdateAuthority))]
        private static class ZiplinePatch
        {
            // Credits to Malachi_New <@1276116949893517363>
            private static void Postfix(SIGadgetLaserZipline __instance, float dt)
            {
                if (iiMenu.Core.ManagerRegistry.GorillaGameManager.GameType() != GameModeType.SuperInfect)
                    return;
                if (!ziplineOriginals.TryGetValue(__instance, out object[] og))
                {
                    og = new object[]
                    {
                        __instance.upgradedSpeedBoost,
                        __instance.groundedCooldown
                    };
                    ziplineOriginals.Add(__instance, og);
                }

                if (infiniteZiplineUses)
                {
                    __instance.groundedCooldown = new ResettableUseCounter(int.MaxValue, int.MaxValue, null);
                    ziplineRestored = false;
                }
                else if (!ziplineRestored)
                {
                    __instance.groundedCooldown = (ResettableUseCounter)og[1];
                    ziplineRestored = true;
                }

                __instance.upgradedSpeedBoost = fastZipline ? 30f : (float)og[0];
            }
        }

        // AirGrab
        public static bool infiniteAirGrabUses;
        public static bool noAirGrabDecay;
        private static readonly Dictionary<SIGadgetAirGrab, object[]> airGrabOriginals = new Dictionary<SIGadgetAirGrab, object[]>();
        private static bool airGrabRestored;

        [HarmonyPatch(typeof(SIGadgetAirGrab), nameof(SIGadgetAirGrab.FixedUpdate))]
        private static class AirGrabPatch
        {
            // Credits to Malachi_New <@1276116949893517363>
            private static void Postfix(SIGadgetAirGrab __instance)
            {
                if (iiMenu.Core.ManagerRegistry.GorillaGameManager.GameType() != GameModeType.SuperInfect)
                    return;
                if (!airGrabOriginals.TryGetValue(__instance, out object[] og))
                {
                    og = new object[]
                    {
                        __instance.m_maxHoldTimeUpgraded,
                        __instance._groundedUseCounter
                    };
                    airGrabOriginals.Add(__instance, og);
                }

                if (infiniteAirGrabUses)
                {
                    __instance._groundedUseCounter = new ResettableUseCounter(int.MaxValue, int.MaxValue, null);
                    airGrabRestored = false;
                }
                else if (!airGrabRestored)
                {
                    __instance._groundedUseCounter = (ResettableUseCounter)og[1];
                    airGrabRestored = true;
                }

                __instance.m_maxHoldTimeUpgraded = noAirGrabDecay ? float.MaxValue : (float)og[0];
            }
        }

        // AirJuke
        public static bool infiniteAirJukeUses;
        public static bool strongerAirJuke;
        private static readonly Dictionary<SIGadgetAirJuke, object[]> airJukeOriginals = new Dictionary<SIGadgetAirJuke, object[]>();
        private static bool airJukeRestored;

        [HarmonyPatch(typeof(SIGadgetAirJuke), nameof(SIGadgetAirJuke.FixedUpdate))]
        private static class AirJukePatch
        {
            // Credits to Malachi_New <@1276116949893517363>
            private static void Postfix(SIGadgetAirJuke __instance)
            {
                if (iiMenu.Core.ManagerRegistry.GorillaGameManager.GameType() != GameModeType.SuperInfect)
                    return;
                if (!airJukeOriginals.TryGetValue(__instance, out object[] og))
                {
                    og = new object[]
                    {
                        __instance.m_maxDashSpeedUpgraded,
                        __instance.m_handMaxSpeed,
                        __instance._groundedUseCounter
                    };
                    airJukeOriginals.Add(__instance, og);
                }

                if (infiniteAirJukeUses)
                {
                    __instance._groundedUseCounter = new ResettableUseCounter(int.MaxValue, int.MaxValue, null);
                    airJukeRestored = false;
                }
                else if (!airJukeRestored)
                {
                    __instance._groundedUseCounter = (ResettableUseCounter)og[2];
                    airJukeRestored = true;
                }

                if (strongerAirJuke)
                {
                    __instance.m_maxDashSpeedUpgraded = 25f;
                    __instance.m_maxDashSpeedDefault = 25f;
                    __instance.m_handMaxSpeed = 24f;
                }
                else
                {
                    __instance.m_maxDashSpeedUpgraded = (float)og[0];
                    __instance.m_handMaxSpeed = (float)og[1];
                }
            }
        }

        // Tentacles
        public static bool infiniteTentacleFuel;
        public static int tentacleLengthMode; // 0 normal .. 4 max
        public static int tentacleSpeedMode; // 0 normal, 1 fast, 2 super fast
        private static readonly float[] TentacleLengths = { 1.5f, 5f, 10f, 15f, 20f };
        private static readonly float[] TentacleSpeeds = { 0f, 10f, 20f };
        private static readonly Dictionary<SIGadgetTentacleArm, float[]> tentacleOriginals = new Dictionary<SIGadgetTentacleArm, float[]>();

        [HarmonyPatch(typeof(SIGadgetTentacleArm), nameof(SIGadgetTentacleArm.OnUpdateAuthority))]
        private static class TentaclePatch
        {
            // Credits to Malachi_New <@1276116949893517363>
            private static void Postfix(SIGadgetTentacleArm __instance, float dt)
            {
                if (iiMenu.Core.ManagerRegistry.GorillaGameManager.GameType() != GameModeType.SuperInfect)
                    return;
                bool modded = infiniteTentacleFuel || tentacleLengthMode > 0 || tentacleSpeedMode > 0;
                if (!tentacleOriginals.TryGetValue(__instance, out float[] og))
                {
                    if (!modded)
                        return;

                    og = new[]
                    {
                        __instance.MaxTentacleJumpSpeed,
                        __instance.LengthFactor,
                        __instance.MaxGrabAngle,
                        __instance.FuelPerSecond_Holding,
                        __instance.FuelCost_Grab,
                        __instance.FuelCost_JumpSpeed
                    };
                    tentacleOriginals.Add(__instance, og);
                }

                __instance.MaxTentacleJumpSpeed = tentacleSpeedMode > 0 ? TentacleSpeeds[tentacleSpeedMode] : og[0];
                __instance.LengthFactor = tentacleLengthMode > 0 ? TentacleLengths[tentacleLengthMode] : og[1];
                __instance.MaxGrabAngle = tentacleLengthMode > 0 ? 180f : og[2];
                __instance.FuelPerSecond_Holding = infiniteTentacleFuel ? 0f : og[3];
                __instance.FuelCost_Grab = infiniteTentacleFuel ? 0f : og[4];
                __instance.FuelCost_JumpSpeed = infiniteTentacleFuel ? 0f : og[5];

                if (!modded)
                    tentacleOriginals.Remove(__instance);
            }
        }

        // Platform deployer
        public static bool infinitePlatforms;
        private static readonly Dictionary<SIGadgetPlatformDeployer, int> platformOriginals = new Dictionary<SIGadgetPlatformDeployer, int>();

        [HarmonyPatch(typeof(SIGadgetPlatformDeployer), nameof(SIGadgetPlatformDeployer.OnUpdateAuthority))]
        private static class PlatformPatch
        {
            private static void Postfix(SIGadgetPlatformDeployer __instance, float dt)
            {
                if (iiMenu.Core.ManagerRegistry.GorillaGameManager.GameType() != GameModeType.SuperInfect)
                    return;
                if (!platformOriginals.TryGetValue(__instance, out int ogUses))
                {
                    ogUses = __instance.maxCharges;
                    platformOriginals.Add(__instance, ogUses);
                }

                __instance.maxCharges = infinitePlatforms ? ogUses * 1000 : ogUses;
            }
        }
    }
}
