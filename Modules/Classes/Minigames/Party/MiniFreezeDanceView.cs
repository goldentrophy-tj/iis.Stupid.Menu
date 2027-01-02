/*
 * ii's Stupid Menu  Modules/Classes/Minigames/Party/MiniFreezeDanceView.cs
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
using iiMenu.Core;
using System.Threading.Tasks;
using UnityEngine;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Minigames.Party
{
    public sealed class FreezeDanceView : PartyView
    {
        private readonly MiniFreezeDance mode;
        private AudioSource speaker;
        private AudioClip clip;
        private byte[] song;
        private Task<float[]> making;

        public FreezeDanceView(MiniFreezeDance mode) => this.mode = mode;

        protected override void Build()
        {
            speaker = ToyWorld.Speaker("Music", root);
            speaker.spatialBlend = 0f;
            speaker.loop = true;
        }

        protected override void Update()
        {
            if (mode.Song != song && mode.Song != null && making == null)
            {
                byte[] notes = song = mode.Song;
                making = Task.Run(() => PartySong.Render(notes));
            }
            if (making != null && making.IsCompleted)
            {
                if (making.IsFaulted)
                    Logs.LogError($"Could not make the music: {making.Exception?.GetBaseException().Message}");
                else
                {
                    speaker.Stop();
                    if (clip != null)
                        Object.Destroy(clip);
                    clip = AudioClip.Create("iiMenu_Dance", making.Result.Length, 1, PartySong.Rate, false);
                    clip.SetData(making.Result, 0);
                    speaker.clip = clip;
                }
                making = null;
            }
            if (clip == null)
                return;
            if (!mode.Playing)
            {
                if (speaker.isPlaying)
                    speaker.Stop();
                return;
            }
            speaker.volume = Mathf.Clamp01(ToyWorld.Volume);
            float at = mode.At % clip.length;
            if (!speaker.isPlaying)
            {
                speaker.Play();
                speaker.time = at;
                return;
            }
            float off = Mathf.Abs(speaker.time - at);
            if (Mathf.Min(off, clip.length - off) > 0.15f)
                speaker.time = at;
        }

        protected override void Clean()
        {
            if (clip != null)
                Object.Destroy(clip);
        }
    }
}
