/*
 * ii's Stupid Menu  Modules/Classes/Disasters/Blizzard.cs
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
using UnityEngine;

namespace iiMenu.Modules.Classes.Disasters
{
    /// <summary>Snow that is driven sideways. In the gusts everything turns white and they push you over the slippery ground, in between you can see and walk.</summary>
    public sealed class Blizzard : WindStorm
    {
        private const int Flakes = 7000;
        private static readonly Vector3 area = new Vector3(20f, 9f, 20f);
        private static readonly int box = Shader.PropertyToID("_Box"), center = Shader.PropertyToID("_Center"), wentId = Shader.PropertyToID("_Went"), speedId = Shader.PropertyToID("_Speed"), shape = Shader.PropertyToID("_Shape"), tint = Shader.PropertyToID("_Tint");

        private Material driven;
        private MeshRenderer drivenView;
        private Vector3 went, speed;
        private DisasterLoop wind, howl, rush, hail;
        private float white;

        protected override float Rise => 8f;
        protected override float Fade => 12f;
        protected override Vector3 Blows => Facing;

        public override void Begin()
        {
            base.Begin();
            drivenView = DisasterFx.Renderer("Driven Snow", root, Own(DisasterFx.Quads(Flakes)), driven = DisasterFx.Make("DisasterFall"), true);
            driven.SetVector(box, area);
            driven.SetVector(shape, new Vector4(0.0065f, 0.014f, 0.05f, 2.6f));
            driven.SetVector(tint, new Color(0.95f, 0.97f, 1f, 0.8f).linear);
            wind = DisasterAudio.Loop("blizzard_wind");
            howl = DisasterAudio.Loop("wind_howl");
            rush = DisasterAudio.Loop("wind_gusts");
            hail = DisasterAudio.Loop("hail_near");
        }

        private float Hail(float gust) => Mathf.InverseLerp(0.82f, 0.95f, gust) * Life;

        public override void Tick(float delta)
        {
            float life = Life, gust = Gust(age), outside = Mathf.Lerp(0.35f, 1f, Mathf.Max(DisasterPlayer.Open, DisasterPlayer.Exposed * 0.7f));
            white = Mathf.Lerp(white, gust, 1f - Mathf.Exp(-delta * (gust > white ? 1.6f : 0.7f)));
            // It lies after a while and is gone again when the storm is over
            float lies = Mathf.Clamp01(age / Mathf.Min(30f, planned * 0.4f)) * Mathf.Clamp01((length - age) / 10f) * Close;
            Drive(delta, new Color32(236, 242, 250, 255), 1.75f, lies, 0.96f, life * (0.45f + 0.55f * gust), life * outside * (0.12f + 0.4f * white));
            Shove(4.5f, life);
            Snow(delta, life, gust);

            wind.volume = life * (0.45f + 0.5f * gust);
            wind.pitch = 0.94f + 0.12f * gust;
            howl.volume = life * Mathf.Lerp(0.05f, 0.75f, gust * gust);
            howl.pitch = 0.85f + 0.25f * gust;
            rush.volume = life * gust * gust * 0.8f;
            rush.pitch = 0.9f + 0.2f * gust;
            hail.volume = Hail(gust) * 0.7f;
        }

        // The snow that everyone draws falls in round flakes, this is what the wind tears along
        private void Snow(float delta, float life, float gust)
        {
            drivenView.enabled = life > 0.02f;
            speed = Vector3.Lerp(speed, Way(age) * Mathf.Lerp(6f, 21f, gust) + Vector3.down * 1.5f, 1f - Mathf.Exp(-delta * 3f));
            went += speed * delta;
            // Only so the numbers stay small
            went = new Vector3(Mathf.Repeat(went.x, area.x * 1000f), Mathf.Repeat(went.y, area.y * 1000f), Mathf.Repeat(went.z, area.z * 1000f));
            Vector3 head = ToyPlayer.Camera.position;
            float most = DisasterFx.Quality == 0 ? 0.35f : DisasterFx.Quality == 1 ? 0.7f : 1f;
            driven.SetVector(center, new Vector4(head.x, head.y, head.z, life * Mathf.Lerp(0.4f, 1f, gust) * most));
            driven.SetVector(wentId, went);
            driven.SetVector(speedId, speed);
        }

        public override Vector3 Wind(Vector3 point)
        {
            float gust = Gust(age);
            return (Way(age) + Vector3.up * (0.12f * gust)) * (Mathf.Lerp(3.5f, 20f, gust) * Pull * Life);
        }

        // Snow is slippery, so the open hand loses its hold earlier than it would on bare ground
        public override Vector3 Push(Vector3 velocity, float delta)
        {
            if (DisasterPlayer.Wind.magnitude * DisasterPlayer.Exposed > 11f && !ToyPlayer.Grip(true) && !ToyPlayer.Grip(false))
                DisasterPlayer.Slip(0.1f);
            return velocity;
        }

        public override void Paint(DisasterMood mood)
        {
            float life = Ease(7f, 11f) * Close, inside = Mathf.Lerp(0.3f, 1f, Mathf.Max(DisasterPlayer.Open, DisasterPlayer.Exposed * 0.7f));
            mood.AddDark(Mathf.Lerp(0.5f, 0.38f, white) * life, new Color32(206, 222, 246, 255));
            mood.AddHaze(Color.Lerp(new Color32(150, 168, 190, 255), new Color32(196, 208, 224, 255), white), Mathf.Lerp(0.014f, 0.15f, white * white) * life * inside);
            mood.AddSky(life, new Color32(146, 158, 176, 255), new Color32(184, 196, 212, 255), 2.5f, 0.3f);
            mood.snow = Mathf.Max(mood.snow, life * 0.6f);
            mood.hail = Mathf.Max(mood.hail, Hail(Gust(age)));
        }

        public override void End()
        {
            base.End();
            DisasterFx.Forget(driven);
            wind.End();
            howl.End();
            rush.End();
            hail.End();
        }
    }
}
