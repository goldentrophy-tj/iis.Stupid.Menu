/*
 * ii's Stupid Menu  Modules/Classes/Music/MusicDuck.cs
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

using iiMenu.Modules.Classes.Toys;
using iiMenu.Libraries.Audio;
using UnityEngine;

namespace iiMenu.Modules.Classes.Music
{
    /// <summary>Turns your music down while someone near you talks.</summary>
    public static class MusicDuck
    {
        private const float Talking = 0.06f, Hold = 0.9f;
        private static readonly string file = $"{PluginInfo.BaseDirectory}/DuckedVolumes.txt";
        private static bool on;
        private static float talkedAt = -10f;
        private static int frame = -1;

        public static float Quiet = 0.3f, Range = 10f;

        /// <summary>What the boombox and the other music of the menu multiply their volume with. 1 while the mod is off.</summary>
        public static float Level { get; private set; } = 1f;

        public static void Enable()
        {
            on = true;
            talkedAt = -10f;
            Application.quitting -= Quit;
            Application.quitting += Quit;
            ProgramVolumes.Start(file, MediaCapture.Players);
        }

        public static void Recover() => ProgramVolumes.Recover(file, MediaCapture.Players);

        public static void Update()
        {
            if (!on || frame == Time.frameCount)
                return;
            frame = Time.frameCount;
            if (SomeoneTalks())
                talkedAt = Time.unscaledTime;
            bool quiet = Time.unscaledTime < talkedAt + Hold;
            Level = Mathf.MoveTowards(Level, quiet ? Quiet : 1f, Time.unscaledDeltaTime * (quiet ? 6f : 1.2f));
            ProgramVolumes.Target = quiet ? Quiet : 1f;
        }

        private static bool SomeoneTalks()
        {
            if (!ToyPlayer.Ready)
                return false;
            float reach = Range * Mathf.Max(1f, ToyPlayer.Scale);
            Vector3 head = ToyPlayer.Head;
            foreach ((VRRig rig, string _) in ToyPlayer.Others())
                if (rig != null && (rig.transform.position - head).sqrMagnitude < reach * reach && rig.TryGetComponent(out GorillaSpeakerLoudness voice) && voice.IsSpeaking && voice.LoudnessNormalized > Talking)
                    return true;
            return false;
        }

        public static void Disable()
        {
            on = false;
            Level = 1f;
            Application.quitting -= Quit;
            ProgramVolumes.Stop(false);
        }

        private static void Quit() => ProgramVolumes.Stop(true);
    }
}
