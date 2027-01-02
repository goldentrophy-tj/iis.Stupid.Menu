/*
 * ii's Stupid Menu  Modules/Classes/Sound/VoiceVolume.cs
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

using System.Collections.Generic;
using UnityEngine;

namespace iiMenu.Modules.Classes.Sound
{
    public enum VoiceLayer { Blocked, Player, Focus, Proximity, Walls, Count }

    /// <summary>Every mod that changes how loud someone's voice is has its own layer here, and the layers are multiplied.</summary>
    public static class VoiceVolume
    {
        private class Entry
        {
            public AudioSource source;
            public VoiceBoost boost;
            public readonly float[] levels = new float[(int)VoiceLayer.Count];
            public float normal, applied;
        }

        private static readonly Dictionary<VRRig, Entry> entries = new Dictionary<VRRig, Entry>();
        private static readonly List<VRRig> finished = new List<VRRig>();

        public static void Set(VRRig rig, VoiceLayer layer, float level)
        {
            if (rig == null || rig.voiceAudio == null) return;

            if (!entries.TryGetValue(rig, out Entry entry))
            {
                if (level == 1f) return;
                entries[rig] = entry = new Entry();
            }

            // The speaker comes with the player, so another one means someone new has this rig
            if (entry.source != rig.voiceAudio)
            {
                RemoveBoost(entry);
                entry.source = rig.voiceAudio;
                entry.normal = entry.applied = entry.source.volume;
                for (int i = 0; i < entry.levels.Length; i++)
                    entry.levels[i] = 1f;
            }

            entry.levels[(int)layer] = level;
            Apply(entry);
        }

        public static void Clear(VoiceLayer layer)
        {
            foreach (KeyValuePair<VRRig, Entry> pair in entries)
            {
                Entry entry = pair.Value;
                entry.levels[(int)layer] = 1f;
                if (entry.source != null)
                    Apply(entry);
                if (entry.source == null || IsNormal(entry))
                    finished.Add(pair.Key);
            }

            foreach (VRRig rig in finished)
                entries.Remove(rig);
            finished.Clear();
        }

        private static bool IsNormal(Entry entry)
        {
            foreach (float level in entry.levels)
                if (level != 1f)
                    return false;
            return true;
        }

        private static void Apply(Entry entry)
        {
            // Cosmetics that change a voice write the volume too
            if (entry.source.volume != entry.applied)
                entry.normal = entry.source.volume;

            float level = entry.normal;
            foreach (float part in entry.levels)
                level *= part;

            float volume = Mathf.Min(level, 1f);
            if (entry.source.volume != volume)
                entry.source.volume = volume;
            entry.applied = entry.source.volume;

            if (level > 1f)
            {
                if (entry.boost == null)
                    entry.boost = entry.source.gameObject.AddComponent<VoiceBoost>();
                entry.boost.gain = level;
            }
            else
                RemoveBoost(entry);
        }

        private static void RemoveBoost(Entry entry)
        {
            if (entry.boost != null)
                Object.Destroy(entry.boost);
            entry.boost = null;
        }
    }

    /// <summary>Unity stops at a volume of 1, this goes past it and rounds off the peaks instead of clipping them.</summary>
    public class VoiceBoost : MonoBehaviour
    {
        private const float Knee = 0.6f;

        public volatile float gain = 1f;
        private float current = 1f;

        private void OnAudioFilterRead(float[] data, int channels) =>
            current = Process(data, current, gain);

        public static float Process(float[] data, float from, float to)
        {
            float step = (to - from) / data.Length;
            for (int i = 0; i < data.Length; i++)
            {
                float sample = data[i] * (from + step * i);
                float size = sample < 0f ? -sample : sample;
                if (size > Knee)
                {
                    float over = (size - Knee) / (1f - Knee);
                    size = Knee + (1f - Knee) * over / (1f + over);
                    sample = sample < 0f ? -size : size;
                }
                data[i] = sample;
            }
            return to;
        }
    }
}
