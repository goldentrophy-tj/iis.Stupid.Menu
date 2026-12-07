/*
 * ii's Stupid Menu  Modules/Categories/RigColorFX.cs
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

using UnityEngine;
using iiMenu.Core;

namespace iiMenu.Modules.Categories
{
    /// <summary>
    /// Client-side rig color effects: extreme "cursed" color combos (NaN, ±infinity,
    /// min/max) and neon (normal color times a multiplier).
    ///
    /// STRICTLY CLIENT SIDE. Only the local rig's body material is touched through
    /// GorillaBodyRenderer.UpdateColor, which sets the material instance directly.
    /// playerColor is never sent through RPC_InitializeNoobMaterial and nothing is
    /// pushed to Photon — an uncapped color send is what flags accounts, so these
    /// must never network.
    /// </summary>
    public static class RigColorFX
    {
        private const float PInf = float.PositiveInfinity;
        private const float NInf = float.NegativeInfinity;
        private const float NotANumber = float.NaN;
        private const float Max = float.MaxValue;
        private const float Min = float.MinValue;

        public static readonly string[] PresetNames =
        {
            "Black Red Outline",
            "Black Green Outline",
            "Black Blue Outline",
            "Black Red Glow",
            "Black Green Glow",
            "Black Blue Glow",
            "Void (NaN)",
            "Pitch Black",
            "Negative Max",
            "Blinding White",
            "Positive Max",
            "Red Void",
            "Green Void",
            "Blue Void"
        };

        private static readonly Color[] Presets =
        {
            new Color(NInf, 0f, 0f, 1f),
            new Color(0f, NInf, 0f, 1f),
            new Color(0f, 0f, NInf, 1f),
            new Color(PInf, 0f, 0f, 1f),
            new Color(0f, PInf, 0f, 1f),
            new Color(0f, 0f, PInf, 1f),
            new Color(NotANumber, NotANumber, NotANumber, 1f),
            new Color(NInf, NInf, NInf, 1f),
            new Color(Min, Min, Min, 1f),
            new Color(PInf, PInf, PInf, 1f),
            new Color(Max, Max, Max, 1f),
            new Color(PInf, NInf, NInf, 1f),
            new Color(NInf, PInf, NInf, 1f),
            new Color(NInf, NInf, PInf, 1f)
        };

        public static int PresetIndex;
        public static bool PresetActive;
        public static bool NeonActive;
        public static int NeonMultiplier = 10;

        private static Color baseColor = Color.white;

        // Runs each frame while the "Rig Color Exploit" module is enabled.
        public static void ApplyPreset()
        {
            if (!PresetActive)
                return;
            int index = Mathf.Clamp(PresetIndex, 0, Presets.Length - 1);
            SetLocal(Presets[index]);
        }

        public static void StopPreset()
        {
            PresetActive = false;
            Restore();
        }

        // Runs each frame while the "Neon Rig Color" module is enabled.
        public static void ApplyNeon()
        {
            if (!NeonActive)
                return;

            float m = Mathf.Max(1, NeonMultiplier);
            SetLocal(new Color(baseColor.r * m, baseColor.g * m, baseColor.b * m, 1f));
        }

        public static void StartNeon()
        {
            CaptureBaseColor();
            NeonActive = true;
            ApplyNeon();
        }

        public static void StopNeon()
        {
            NeonActive = false;
            Restore();
        }

        // Captures the player's real color so neon scales from it, not from a prior effect.
        public static void CaptureBaseColor()
        {
            baseColor = References.LocalRig != null ? References.LocalRig.playerColor : Color.white;
        }

        private static void SetLocal(Color color)
        {
            VRRig rig = References.LocalRig;
            if (rig == null)
                return;

            // Write ONLY the local body material instance color. This never touches
            // playerColor, SetColor, or anything InitializeNoobMaterial re-reads, so
            // the effect can't leak into a networked send.
            if (rig.bodyRenderer != null)
            {
                rig.bodyRenderer.EnsureInstantiatedMaterial();
                Material mat = rig.bodyRenderer.myDefaultSkinMaterialInstance;
                if (mat != null)
                {
                    mat.color = color;
                    return;
                }
            }

            if (rig.mainSkin != null && rig.mainSkin.material != null)
                rig.mainSkin.material.color = color;
        }

        public static void Restore()
        {
            VRRig rig = References.LocalRig;
            if (rig == null)
                return;
            SetLocal(rig.playerColor);
        }
    }
}
