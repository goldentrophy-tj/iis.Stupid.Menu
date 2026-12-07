/*
 * ii's Stupid Menu  Modules/Categories/Sound/Piano.cs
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

using iiMenu.Frontend.Classes;
using System.Collections.Generic;

namespace iiMenu.Modules.Categories.Sound
{
    /// <summary>
    /// A playable piano: one button per note, played through the same
    /// networked sound banks the MIDI player uses.
    /// </summary>
    public static class Piano
    {
        private const int LowNote = 48;   // C3
        private const int HighNote = 84;  // C6

        public static int instrumentIndex = 0;
        public static int volumePercent = 100; // 0..100 -> 0..0.1
        public static int transpose = 0;       // -12..12 semitones

        public static void LoadPiano()
        {
            List<Module> modules = new List<Module>
            {
                new Module { name = "Exit Piano", method = () => Manager.CurrentCategoryName = "Sound Mods", isTogglable = false, toolTip = "Returns you back to the sound mods.", legal = true }
            };

            modules.Add(ButtonHelper.Create("Piano Instrument", () => MidiPlayer.InstrumentNames, instrumentIndex,
                i => instrumentIndex = i, "Changes which sound bank the piano uses."));
            modules.Add(ButtonHelper.CreateNumeric("Piano Volume", 0, 100, volumePercent, v => volumePercent = v,
                v => (v / 100f).ToString("0.##"), "Changes the volume of the piano (0 to 1, max 0.1 in game)."));
            modules.Add(ButtonHelper.CreateNumeric("Piano Transpose", -12, 12, transpose, v => transpose = v,
                v => v.ToString(), "Transposes the piano up or down by semitones."));

            for (int note = LowNote; note <= HighNote; note++)
            {
                int captured = note;
                modules.Add(new Module
                {
                    name = "PianoNote_" + note,
                    displayName = MidiPlayer.NoteName(note),
                    method = () => MidiPlayer.PlayNote(captured + transpose, instrumentIndex, volumePercent / 1000f),
                    isTogglable = false,
                    toolTip = "Plays " + MidiPlayer.NoteName(note) + "."
                });
            }

            Manager.modules["Piano"] = modules.ToArray();
            Manager.CurrentCategoryName = "Piano";
        }
    }
}
