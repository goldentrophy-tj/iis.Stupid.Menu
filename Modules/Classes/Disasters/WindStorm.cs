/*
 * ii's Stupid Menu  Modules/Classes/Disasters/WindStorm.cs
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

using iiMenu.Modules.Classes.Gore;
using UnityEngine;

namespace iiMenu.Modules.Classes.Disasters
{
    /// <summary>What the blizzard and the sandstorm share: gusts that come and go, what lies on the map and streams over its floor, and the sheets of it that fly past.</summary>
    public abstract class WindStorm : Disaster
    {
        private const float Beat = 8f;
        private static readonly int drift = Shader.PropertyToID("_Drift"), amount = Shader.PropertyToID("_Amount"), tint = Shader.PropertyToID("_Tint"), sheetsId = Shader.PropertyToID("_Sheets");

        private Material ground, sheets;
        private MeshRenderer groundView, sheetsView;
        private float went;
        private int shoved;
        protected Mesh view;
        /// <summary>How long it was meant to last. Length gets shorter when someone stops it.</summary>
        protected float planned;

        protected abstract Vector3 Blows { get; }

        /// <summary>When a gust starts, how long it holds and how strong it is. There is one in every beat, and about every second one is a big one.</summary>
        private (float start, float hold, float power) Blow(int beat) =>
            (beat * Beat + Roll(beat * 4 + 100, 0f, 3f), Roll(beat * 4 + 101, 1.2f, 3.2f), Roll(beat * 4 + 102) < 0.55f ? Roll(beat * 4 + 103, 0.85f, 1f) : Roll(beat * 4 + 103, 0.35f, 0.65f));

        /// <summary>From about 0.1 between the gusts to 1 in the strongest ones. Everything follows this: the force, the sound and the looks.</summary>
        protected float Gust(float time)
        {
            float calm = 0.12f + 0.08f * Drift(time * 0.3f, 1), most = 0f;
            int beat = (int)(time / Beat);
            for (int i = Mathf.Max(0, beat - 1); i <= beat; i++)
            {
                (float start, float hold, float power) = Blow(i);
                float into = time - start;
                most = Mathf.Max(most, power * Mathf.SmoothStep(0f, 1f, into / 0.9f) * (1f - Mathf.SmoothStep(0f, 1f, (into - 0.9f - hold) / 2.2f)));
            }
            return Mathf.Clamp01(Mathf.Max(calm, most * (0.93f + 0.07f * Drift(time * 1.4f, 2))));
        }

        /// <summary>The wind turns a little all the time, and more in the gusts.</summary>
        protected Vector3 Way(float time) => Quaternion.Euler(0f, 14f * Drift(time * 0.05f, 3) + 20f * Drift(time * 0.45f, 4) * Gust(time), 0f) * Blows;

        protected float Pull => Mathf.Pow(Mathf.Max(strength, 0.01f), 0.7f);

        /// <summary>The start of a big gust hits once, like a shove.</summary>
        protected void Shove(float speed, float share)
        {
            int beat = (int)(age / Beat);
            (float start, _, float power) = Blow(beat);
            if (shoved >= beat || age < start + 0.4f)
                return;
            shoved = beat;
            if (power > 0.8f && share > 0.3f && age < start + 1f)
                DisasterPlayer.Kick((Way(age) + Vector3.up * 0.3f) * (speed * Pull * share * DisasterPlayer.Exposed), 0.5f);
        }

        public override void Begin()
        {
            planned = length;
            shoved = (int)(age / Beat) - 1;
            view = Own(new Mesh { name = "iiMenu_Drift", vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(0.5f, 0.5f), new Vector3(-0.5f, 0.5f) }, triangles = new[] { 0, 2, 1, 0, 3, 2 } });
            groundView = DisasterFx.Renderer("Ground", root, view, ground = DisasterFx.Make("DisasterDrift"), true);
            sheetsView = DisasterFx.Renderer("Sheets", root, view, sheets = DisasterFx.Make("DisasterDrift"), true);
            sheets.SetFloat(sheetsId, 1f);
            sheets.renderQueue = 3010;
        }

        /// <summary>Lies is how much is on the ground, cover how well you see its color, streams and flying how much moves.</summary>
        protected void Drive(float delta, Color color, float bright, float lies, float cover, float streams, float flying)
        {
            went = Mathf.Repeat(went + (6f + 15f * Gust(age)) * delta, 2000f);
            Vector4 moved = new Vector4(Blows.x, went, Blows.z, 2 + DisasterFx.Quality);
            color = color.linear;
            color.a = bright;
            Set(ground);
            Set(sheets);

            void Set(Material one)
            {
                one.SetVector(drift, moved);
                one.SetVector(amount, new Vector4(lies, streams, flying, cover));
                one.SetVector(tint, color);
            }
            groundView.enabled = lies + streams > 0.01f;
            sheetsView.enabled = flying > 0.01f;
        }

        public override void End()
        {
            DisasterFx.Forget(ground);
            DisasterFx.Forget(sheets);
        }
    }
}
