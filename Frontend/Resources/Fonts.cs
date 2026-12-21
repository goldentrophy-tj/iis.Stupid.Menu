/*
 * ii's Stupid Menu  Frontend/Resources/Fonts.cs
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
using TMPro;
using UnityEngine;
using static iiMenu.Libraries.Core.Assets;
using static iiMenu.Modules.Categories.Settings;

namespace iiMenu.Frontend.Resources
{
    public static class Fonts
    {
        public static void Apply(GameObject root)
        {
            foreach (var text in root.GetComponentsInChildren<TMP_Text>(true))
            {
                text.font = activeFont;
                text.fontSharedMaterial = text.font.material;
                text.fontStyle = activeFontStyle;
                text.extraPadding = true;
                text.UpdateMeshPadding();
                text.SetAllDirty();
            }
        }

        public static TMP_FontAsset activeFont = LiberationSans;
        public static FontStyles activeFontStyle = FontStyles.Italic;

        public static TMP_FontAsset AgencyFB;
        public static TMP_FontAsset FreeSans;
        public static TMP_FontAsset Candara;
        public static TMP_FontAsset Comfortaa;
        public static TMP_FontAsset TF2Build;
        public static TMP_FontAsset ComicSans;
        public static TMP_FontAsset CascadiaMono;
        public static TMP_FontAsset Anton;
        public static TMP_FontAsset Minecraft;
        public static TMP_FontAsset MSGothic;
        public static TMP_FontAsset OpenDyslexic;
        public static TMP_FontAsset SimSun;
        public static TMP_FontAsset Taiko;
        public static TMP_FontAsset JetBrainsMonoMedium;
        public static TMP_FontAsset JetBrainsMonoExtraBold;
        public static TMP_FontAsset JetBrainsMonoLight;
        public static TMP_FontAsset OrientalChicken;
        public static TMP_FontAsset DiloWorld;
        public static TMP_FontAsset BartKey;
        public static TMP_FontAsset Terminal;
        public static TMP_FontAsset Utopium;
        public static TMP_FontAsset DejaVuSans;
        public static TMP_FontAsset LiberationSans = UnityEngine.Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");

        public static int fontCycle;

        public static TMP_FontAsset GetFont(int index) => index switch
        {
            0 => AgencyFB,
            1 => FreeSans,
            2 => DejaVuSans,
            3 => Utopium,
            4 => ComicSans,
            5 => CascadiaMono,
            6 => Candara,
            7 => MSGothic,
            8 => Anton,
            9 => SimSun,
            10 => Minecraft,
            11 => Terminal,
            12 => OpenDyslexic,
            13 => Taiko,
            14 => LiberationSans,
            15 => JetBrainsMonoMedium ?? CascadiaMono,
            16 => JetBrainsMonoExtraBold ?? CascadiaMono,
            17 => JetBrainsMonoLight ?? CascadiaMono,
            18 => OrientalChicken ?? Taiko,
            19 => DiloWorld ?? AgencyFB,
            20 => BartKey ?? AgencyFB,
            21 => Comfortaa ?? AgencyFB,
            22 => TF2Build ?? AgencyFB,
            _ => null
        };

        public static void ApplyFontType(int index)
        {
            fontCycle = index;

            TMP_FontAsset font = GetFont(index);
            if (font != null)
                activeFont = font;

            if (Frontend.Settings.menu != null) Apply(Frontend.Settings.menu);
            if (Keyboard.VRKeyboard != null) Apply(Keyboard.VRKeyboard);
        }
        public static FontStyles GetFontStyle(int index) => index switch
        {
            0 => FontStyles.Normal,
            1 => FontStyles.Bold,
            2 => FontStyles.Italic,
            3 => FontStyles.Bold | FontStyles.Italic,
            _ => FontStyles.Normal
        };

        public static void ApplyFontStyleType(int index)
        {
            fontStyleType = index;
            activeFontStyle = GetFontStyle(index);
        }

        [RunOnLaunch(LaunchPriority.Fonts)]
        public static void Initialize()
        {
            InitializeFonts();
            ApplyFontType(0);
        }

        public static void InitializeFonts()
        {
            AgencyFB ??= LoadAsset<TMP_FontAsset>("Agency");
            FreeSans ??= LoadAsset<TMP_FontAsset>("FreeSans");
            Candara ??= LoadAsset<TMP_FontAsset>("Candara");
            ComicSans ??= LoadAsset<TMP_FontAsset>("ComicSans");
            CascadiaMono ??= LoadAsset<TMP_FontAsset>("CascadiaMono");
            Anton ??= LoadAsset<TMP_FontAsset>("Anton");
            Minecraft ??= LoadAsset<TMP_FontAsset>("Minecraft");
            MSGothic ??= LoadAsset<TMP_FontAsset>("MSGothic");
            OpenDyslexic ??= LoadAsset<TMP_FontAsset>("OpenDyslexic");
            SimSun ??= LoadAsset<TMP_FontAsset>("SimSun");
            Taiko ??= LoadAsset<TMP_FontAsset>("Taiko");
            JetBrainsMonoMedium ??= LoadAsset<TMP_FontAsset>("JetBrainsMono-Medium SDF");
            JetBrainsMonoExtraBold ??= LoadAsset<TMP_FontAsset>("JetBrainsMono-ExtraBold SDF");
            JetBrainsMonoLight ??= LoadAsset<TMP_FontAsset>("JetBrainsMono-Light SDF");
            OrientalChicken ??= LoadAsset<TMP_FontAsset>("Oriental Chicken SDF");
            DiloWorld ??= LoadAsset<TMP_FontAsset>("DiloWorld SDF");
            BartKey ??= LoadAsset<TMP_FontAsset>("bartkey-8m0ya SDF");
            Comfortaa ??= LoadAsset<TMP_FontAsset>("Comfortaa");
            TF2Build ??= LoadAsset<TMP_FontAsset>("TF2Build");
            Terminal ??= LoadAsset<TMP_FontAsset>("Terminal");
            Utopium ??= LoadAsset<TMP_FontAsset>("Utopium");
            DejaVuSans ??= LoadAsset<TMP_FontAsset>("DejaVuSans");

            foreach (TMP_FontAsset font in new[] { AgencyFB, FreeSans, Candara, ComicSans,
                CascadiaMono, Anton, Minecraft, MSGothic, OpenDyslexic, SimSun, Taiko,
                Terminal, Utopium, DejaVuSans, JetBrainsMonoMedium, JetBrainsMonoExtraBold, JetBrainsMonoLight, OrientalChicken, DiloWorld, BartKey, Comfortaa, TF2Build })
                font?.fallbackFontAssetTable.Add(LiberationSans);
        }
    }
}
