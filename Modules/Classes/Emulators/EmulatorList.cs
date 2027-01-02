/*
 * ii's Stupid Menu  Modules/Classes/Emulators/EmulatorList.cs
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

using System;
using System.Linq;

namespace iiMenu.Modules.Classes.Emulators
{
    public enum GameConsole : byte
    {
        Nes, Snes, N64, GameCube, Wii, WiiU, Switch, GameBoy, GameBoyAdvance, Ds, ThreeDs,
        MasterSystem, Genesis, Saturn, Dreamcast, PlayStation, PlayStation2, PlayStation3, PlayStation4, Psp, Vita, Xbox, Xbox360, Atari2600, Arcade
    }

    /// <summary>An emulator somebody may have on their PC. None of them come with the menu.</summary>
    public sealed class Emulator
    {
        public readonly GameConsole console;
        public readonly string title, name;
        /// <summary>What its exe is called in lower case without the .exe. A star at the end is for anything after it.</summary>
        public readonly string[] files;

        private Emulator(GameConsole console, string title, string name, string[] files) => (this.console, this.title, this.name, this.files) = (console, title, name, files);

        private static Emulator[] On(GameConsole console, string title, params string[] emulators) => emulators.Select(line =>
        {
            string[] parts = line.Split('=');
            return new Emulator(console, title, parts[0], parts[1].Split(','));
        }).ToArray();

        private const string RetroArch = "RetroArch=retroarch", Ares = "ares=ares", BizHawk = "BizHawk=emuhawk", Mednafen = "Mednafen=mednafen";

        // The setting is saved by its text, so the order can change
        public static readonly Emulator[] All = new[]
        {
            On(GameConsole.Nes, "NES", "Mesen=mesen", "FCEUX=fceux,fceux64,qfceux", "Nestopia=nestopia", "puNES=punes,punes64", RetroArch, BizHawk, Ares),
            On(GameConsole.Snes, "SNES", "Snes9x=snes9x,snes9x-x64", "bsnes=bsnes", "higan=higan", "Mesen=mesen", "ZSNES=zsnesw", RetroArch, BizHawk, Ares),
            On(GameConsole.N64, "Nintendo 64", "Project64=project64", "simple64=simple64-gui", "RMG=rmg", "mupen64plus=mupen64plus*", RetroArch, BizHawk, Ares),
            On(GameConsole.GameCube, "GameCube", "Dolphin=dolphin", RetroArch),
            On(GameConsole.Wii, "Wii", "Dolphin=dolphin", RetroArch),
            On(GameConsole.WiiU, "Wii U", "Cemu=cemu", "Decaf=decaf-qt"),
            On(GameConsole.Switch, "Switch", "Ryujinx=ryujinx,ryujinx.ava", "yuzu=yuzu", "Eden=eden", "Citron=citron", "Sudachi=sudachi", "suyu=suyu"),
            On(GameConsole.GameBoy, "Game Boy", "mGBA=mgba", "SameBoy=sameboy", "BGB=bgb,bgb64", "VisualBoyAdvance-M=visualboyadvance-m", "Gambatte=gambatte_qt", RetroArch, BizHawk, Ares),
            On(GameConsole.GameBoyAdvance, "Game Boy Advance", "mGBA=mgba", "VisualBoyAdvance-M=visualboyadvance-m", "NanoBoyAdvance=nanoboyadvance", "NO$GBA=no$gba", RetroArch, BizHawk, Ares),
            On(GameConsole.Ds, "Nintendo DS", "melonDS=melonds", "DeSmuME=desmume*", "NO$GBA=no$gba", RetroArch, BizHawk),
            On(GameConsole.ThreeDs, "Nintendo 3DS", "Azahar=azahar", "Citra=citra-qt", "Lime3DS=lime3ds*", "Panda3DS=alber,panda3ds", RetroArch),
            On(GameConsole.MasterSystem, "Master System", "Kega Fusion=fusion", "MEKA=meka,mekaw", "Emulicious=emulicious", RetroArch, BizHawk, Ares),
            On(GameConsole.Genesis, "Sega Genesis", "Kega Fusion=fusion", "BlastEm=blastem", "Gens=gens", RetroArch, BizHawk, Ares),
            On(GameConsole.Saturn, "Sega Saturn", "Ymir=ymir*", "SSF=ssf", "Kronos=kronos", "Yaba Sanshiro=yabasanshiro*", Mednafen, RetroArch, BizHawk),
            On(GameConsole.Dreamcast, "Dreamcast", "Flycast=flycast", "redream=redream", "Demul=demul", "NullDC=nulldc*", RetroArch),
            On(GameConsole.PlayStation, "PlayStation", "DuckStation=duckstation*", "ePSXe=epsxe", "PCSX-Redux=pcsx-redux*", "PCSX-R=pcsxr*", Mednafen, RetroArch, BizHawk),
            On(GameConsole.PlayStation2, "PlayStation 2", "PCSX2=pcsx2*", "Play!=play", RetroArch),
            On(GameConsole.PlayStation3, "PlayStation 3", "RPCS3=rpcs3"),
            On(GameConsole.PlayStation4, "PlayStation 4", "shadPS4=shadps4*", "Kyty=kyty*"),
            On(GameConsole.Psp, "PSP", "PPSSPP=ppssppwindows64,ppssppwindows,ppssppwindowsarm64", "JPCSP=jpcsp", RetroArch),
            On(GameConsole.Vita, "PS Vita", "Vita3K=vita3k"),
            On(GameConsole.Xbox, "Xbox", "xemu=xemu", "Cxbx-Reloaded=cxbx,cxbxr*"),
            On(GameConsole.Xbox360, "Xbox 360", "Xenia=xenia", "Xenia Canary=xenia_canary*", "Xenia Edge=xenia_edge*"),
            On(GameConsole.Atari2600, "Atari 2600", "Stella=stella", RetroArch, BizHawk, Ares),
            On(GameConsole.Arcade, "Arcade", "MAME=mame,mame64", "FinalBurn Neo=fbneo*", "Model 2 Emulator=emulator,emulator_multicpu", "Supermodel=supermodel", "TeknoParrot=teknoparrotui", RetroArch)
        }.SelectMany(list => list).ToArray();

        public static readonly string[] Names = All.Select(one => $"{one.title} - {one.name}").ToArray();

        /// <summary>If a file is this emulator. Takes a name or a whole path.</summary>
        public bool Is(string path)
        {
            string file = path.Substring(path.LastIndexOfAny(new[] { '\\', '/' }) + 1).ToLowerInvariant();
            if (!file.EndsWith(".exe", StringComparison.Ordinal))
                return false;
            file = file.Substring(0, file.Length - 4);
            return Array.Exists(files, name => name.EndsWith("*", StringComparison.Ordinal) ? file.StartsWith(name.Substring(0, name.Length - 1), StringComparison.Ordinal) : file == name);
        }
    }
}
