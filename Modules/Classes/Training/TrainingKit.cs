/*
 * ii's Stupid Menu  Modules/Classes/Training/TrainingKit.cs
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

using iiMenu.Modules.Classes.Trials;
using iiMenu.Core;
using iiMenu.Libraries.Audio;
using TMPro;
using UnityEngine;
using static iiMenu.Libraries.Core.Assets;

namespace iiMenu.Modules.Classes.Training
{
    /// <summary>What the training mods share: their sounds and the text in front of your eyes.</summary>
    internal static class TrainingKit
    {
        public static void Warm(params string[] names)
        {
            foreach (string name in names)
                LoadServerSound($"Audio/Mods/Training/{name}.ogg");
        }

        public static void Play(string name, float volume)
        {
            LoadServerSound($"Audio/Mods/Training/{name}.ogg", clip =>
            {
                if (clip != null)
                    Sounds.Play2DAudio(clip, volume);
            });
        }

        /// <summary>Text that stays at one place in your view and shows through everything.</summary>
        public static TextMeshPro Hud(string name, Vector3 at, float size)
        {
            TextMeshPro text = TrialView.Text(name, References.MainCamera.transform, size);
            Material over = text.fontMaterial;
            over.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
            OwnedAssets.Track(text.gameObject, over);
            text.transform.localPosition = at;
            return text;
        }
    }
}
