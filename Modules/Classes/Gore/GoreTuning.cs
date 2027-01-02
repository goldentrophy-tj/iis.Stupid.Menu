/*
 * ii's Stupid Menu  Modules/Classes/Gore/GoreTuning.cs
 * A mod menu for Gorilla Tag with over 2000+ mods
 *
 * Copyright (C) 2027  Goldentrophy Software
 * https://tianjo.cc/goldentrophy/iis.Stupid.Menu
 *
 * Ported from MonkeRip, Copyright (C) 2026 itsreallyhex, GPL-3.0
 * https://github.com/itsreallyhex/MonkeRip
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

using UnityEngine;
using iiMenu.Core;

namespace iiMenu.Modules.Classes.Gore
{
    public static class Tuning
    {
        public const float GrabReach = 0.10f;
        public const float GrabGrace = 0.25f;
        public const float PalmOffset = 0.07f;
        public const float UpperArmRadius = 0.06f, ForearmRadius = 0.05f, HandLength = 0.08f;

        public const float GlideRate = 28f;
        public const float HoldRate = 30f;
        public const float HoldMaxAccel = 80f;
        public const float HoldDamping = 1.5f;
        public const float DropDistance = 1.5f;
        public const float HoldTurnRate = 8f;
        public const float HoldTurnDamping = 1f;
        public const float HoldTurnArm = 0.2f;

        public const float TearSpread = 0.2f;
        public const float StrainRise = 18f;
        public const float StrainFall = 4f;

        public const float CutLow = 0.3f, CutHigh = 0.7f;
        public const float LostBelow = 150f;
        public const float BodyMass = 60f;
        public const float ArmMass = 0.05f, ForearmMass = 0.022f, HalfMass = 0.5f, HeadMass = 0.081f;
        public const float ArmCenterOfMass = 0.44f;
        public const float MaxPieceSpeed = 2f;
        public const float FlatSeconds = 1.5f, FlatRate = 6f, MaxFlatSpin = 5f;
        public const float UpperShare = 0.5f, ForeShare = 0.35f, HandShare = 0.15f;
        public const float ElbowMax = 140f;
        public const float WristSwing = 40f, WristTwist = 30f;
        public const float MaxThrow = 9f, MaxSpin = 25f;
        public const float WallGap = 0.05f;
        public const float SettleDistance = 0.02f, SettleAngle = 3f, SettleSeconds = 1.5f;
        public const float HeadBox = 0.85f;
        public const int SolverIterations = 20, SolverVelocityIterations = 8;
        public const float GroundFriction = 0.9f, RollDrag = 6f, SettleSpeed = 0.4f, SettleSpin = 1.5f, SettleDrag = 3f;
        public const float HeldFriction = 0.1f;

        public const float DummyTorsoMass = 20f, DummyUpperArmMass = 2.5f, DummyForearmMass = 2f, DummyHeadMass = 4f;
        public const float DummyArmDamping = 5f;
        public const float NeckTwist = 25f, NeckSwing = 40f;
        public const float PoseRate = 35f;
        public const float PoseDamping = 1f;
        public const float PoseMaxAngle = 30f;
        public const float PoseLooseSpeed = 3f;
        public const float PoseStillSpeed = 0.15f, PoseStillSpin = 0.6f, PoseStillSeconds = 0.5f;
        public const float ImpactTear = 9f;
        public const float ImpactSplit = 14f;
        public const float ImpactGrace = 2f;
        public const float ImpactGap = 0.5f;


        public const float ShoulderOut = 0.08f;
        public const float ArmStretch = 0.15f;
        public const float BodyStretch = 0.15f;
        public const float NeckOut = 0.06f;

        public const float PunchSpeed = 3f;
        public const float FreePunchSpeed = 4f;
        public const float PunchPeakSeconds = 0.2f;
        public const float PunchReach = 0.05f;
        public const float PunchGap = 0.35f;
        public const float FreeHandSeconds = 0.4f;
        public const float PushMin = 2.5f, PushMax = 4.5f, PushCap = 5f, PushUp = 0.5f;
        public const float SlamSpeed = 2.5f, SlamMaxSpeed = 30f, SlamAfter = 0.2f;
        public const float WoundTorso = 0.035f, WoundHead = 0.032f, WoundArm = 0.024f;
        public const float WoundGrow = 1.25f, WoundMaxGrow = 1.8f, WoundNear = 0.7f;
        public const float WoundDepth = 0.7f;
        public const float ShoulderCut = 0.3f, ShoulderWound = 0.07f;
        public const float WetSeconds = 60f;
        public const float SplashReach = 2.4f;
        public const int SplashDrops = 14;
        public const float PunchImpulse = 0.6f;

        public const int SprayDrops = 160;
        public const float SprayCone = 62f, SpraySlow = 1.4f, SprayFast = 7f;
        public const float BloodGravity = 1.2f;
        public static readonly float[] FleshMeat = { 0.30f, 0.03f, 0.025f }, FleshClot = { 0.16f, 0.012f, 0.01f };
        public const float FleshWet = 0.6f;
        public const float FleshNoise = 110f;
        public const float StumpSeconds = 4f, PieceSeconds = 2f, BeatFade = 0.78f;
        public const int StumpBeats = 6, PieceBeats = 3;
        public const float StumpDrips = 20f;
        public const float BurstStrength = 0.5f;
        public const int BurstChunks = 11, BurstChips = 5;
        public const int ShotStreaks = 28;
        public const float ShotSlow = 4f, ShotFast = 15f, ShotStretch = 0.03f;
        public const int BloodBudget = 3000, SprayMax = 600;
        public const float BudgetRefill = 1.2f;
        public const float SplatMin = 0.012f, SplatMax = 0.035f, SplatStreak = 3f;
        public const int SplatsPerFrame = 40;
        public const float SplatFade = 10f;
        public const float StumpStain = 0.07f, DropStain = 0.35f;
        public const float WoundStain = 0.03f, PalmStain = 0.035f;
        public const float PoolStump = 0.14f, PoolHalf = 0.22f, PoolSeconds = 4f;

        public const float LandQuiet = 0.7f, LandFull = 4f, LandMin = 0.25f, LandGap = 0.15f, LandRun = 1.5f;
        public const int LandMax = 3;

        public const float GrabTick = 0.25f, ReleaseTick = 0.12f, TickLength = 0.04f;
        public const float PullTick = 0.4f, PullTickLength = 0.08f;
        public const float MiddleTick = 0.8f, MiddleTickLength = 0.15f;
        public const float StrainBuzz = 0.5f, StrainBuzzFrom = 0.05f;
        public const float TearPulse = 1f, TearPulseLength = 0.3f;
        public const float PunchPulse = 1f, PunchPulseLength = 0.2f, PunchHoldPulse = 0.5f, PunchHoldLength = 0.1f;
        public const float SlamPulse = 1f, SlamPulseLength = 0.3f;
    }
}
