/*
 * ii's Stupid Menu  Patches/Voice/VoiceSetup.cs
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
using iiMenu.Modules;

namespace iiMenu.Patches.Voice
{
    [HarmonyPatch(typeof(NetworkSystemPUN), nameof(NetworkSystemPUN.UpdateVoice))]
    public class VoiceSetup
    {
        public static void Postfix()
        {
            if (Manager.GetIndex("High Quality Microphone").enabled)
                Manager.GetIndex("High Quality Microphone").enableMethod.Invoke();
            if (Manager.GetIndex("Low Quality Microphone").enabled)
                Manager.GetIndex("Low Quality Microphone").enableMethod.Invoke();

            if (VoiceRecorder.enabled)
                return;

            foreach (string setting in new[] { "Microphone Gain", "Microphone Pitch" })
            {
                Module button = Manager.GetIndex(setting);
                if (button.GetValue<int>() != (setting == "Microphone Gain" ? 1 : 100))
                    button.onValueChanged.Invoke();
            }
        }
    }
}
