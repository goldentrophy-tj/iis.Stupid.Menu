/*
 * ii's Stupid Menu  Modules/Classes/Disasters/Thunderstorm.cs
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
    /// <summary>Dark clouds, heavy rain, gusts, and lightning that strikes around the spot. Thunder comes as late as it would for real.</summary>
    public sealed class Thunderstorm : Disaster
    {
        private DisasterBolts bolts;
        private DisasterSmoke smoke;
        private DisasterLoop rain, roof, gusts;
        private int strikes;
        private float strikeAt;

        protected override float Rise => 8f;
        protected override float Fade => 10f;

        public override void Begin()
        {
            bolts = new DisasterBolts(root);
            smoke = new DisasterSmoke(root, 60, 1.5f, 0.8f);
            rain = DisasterAudio.Loop("rain_heavy");
            roof = DisasterAudio.Loop("rain_roof");
            roof.muffle = 0f;
            gusts = DisasterAudio.Loop("wind_gusts");
            DisasterAudio.Warm("thunder_near1", "thunder_near2", "thunder_near3", "thunder_far1", "thunder_far2", "thunder_far3", "thunder_far4");
            strikeAt = 7f;
            // What someone who joins late has missed is not played again
            while (strikeAt < age)
                Skip();
        }

        private void Skip()
        {
            strikes++;
            strikeAt += Roll(strikes * 10, 1.5f, 6.5f) / Mathf.Lerp(0.6f, 1.6f, Mathf.InverseLerp(0.25f, 2f, strength));
        }

        private float Gust(float time) => 0.5f + 0.5f * Drift(time * 0.16f, 1);
        private Vector3 Way(float time) => Quaternion.Euler(0f, heading + 50f * Drift(time * 0.02f, 2), 0f) * Vector3.forward;

        public override void Tick(float delta)
        {
            float life = Life, gust = Gust(age);
            bolts.Tick(delta);
            rain.volume = life * (0.75f + 0.2f * gust);
            roof.volume = life * (1f - DisasterPlayer.Open) * 0.7f;
            gusts.volume = life * Mathf.Lerp(0.2f, 0.9f, gust);
            gusts.pitch = 0.9f + 0.2f * gust;
            if (age < strikeAt || age > length - 5f)
                return;
            if (Close > 0.5f)
                Strike(strikes * 10);
            Skip();
        }

        private void Strike(int roll)
        {
            float turn = Roll(roll + 1) * Mathf.PI * 2f, kindOf = Roll(roll + 2);
            Vector3 way = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn));
            if (kindOf < 0.3f)
            {
                // Far behind the clouds, you only see them light up
                float distance = Roll(roll + 3, 350f, 2400f);
                Vector3 place = spot + way * distance + Vector3.up * (distance * 0.25f + 60f);
                DisasterFx.Flash(place, 0.75f);
                float loud = Mathf.Lerp(0.75f, 0.35f, distance / 2400f);
                DisasterAudio.Play("thunder_far" + (1 + (int)(Roll(roll + 4) * 3.999f)), place, loud, near: 3000f, far: 6000f, late: true);
                return;
            }

            float out2 = (kindOf < 0.58f ? Mathf.Lerp(3f, 30f, Roll(roll + 3) * Roll(roll + 3)) : Roll(roll + 3, 30f, 130f)) * size;
            Vector3 hit = Ground(spot + way * out2, 70f, 120f), sky = hit + new Vector3(Roll(roll + 5, -22f, 22f), 95f, Roll(roll + 6, -22f, 22f));
            bolts.Strike(sky, hit, (int)(seed & 0xFFFFFF) + roll, 1f, 0.04f);
            DisasterFx.Flash(hit + Vector3.up * 25f, 1.25f);
            DisasterAudio.Play("thunder_near" + (1 + (int)(Roll(roll + 4) * 2.999f)), hit + Vector3.up * 4f, 1f, near: 25f, far: 420f, late: true);

            float hard = DisasterPlayer.Blast(hit + Vector3.up * 0.4f, 19f * strength, 18f, 2.5f);
            DisasterPlayer.Shake(hit, 0.9f, 45f);
            if (Vector3.Distance(hit, ToyPlayer.Head) > 90f)
                return;
            smoke.Burst(hit + Vector3.up * 0.2f, 12, 3.5f, new Color(0.5f, 0.5f, 0.5f, 0.55f), 1.1f, 2.6f);
            ToyWorld.Sparks(hit + Vector3.up * 0.1f, Vector3.up * 0.8f, new Color(1f, 0.86f, 0.55f), hard > 0f ? 30 : 16, 9f, 0.03f, 0.8f);
            ToyWorld.Mark(hit, Vector3.up, 1.6f);
        }

        public override Vector3 Wind(Vector3 point)
        {
            float gust = Gust(age);
            return Way(age) * (Mathf.Lerp(3f, 13f, gust * gust) * Mathf.Lerp(0.5f, 1f, strength * 0.5f) * strength * Life);
        }

        public override void Paint(DisasterMood mood)
        {
            float life = Ease(6f, 8f) * Close;
            mood.AddDark(0.78f * life, new Color32(196, 208, 226, 255));
            mood.AddHaze(new Color32(86, 94, 106, 255), 0.0075f * life);
            mood.AddSky(life, new Color32(30, 35, 44, 255), new Color32(112, 122, 138, 255), 1.3f, 0.9f);
            mood.rain = Mathf.Max(mood.rain, Life);
        }

        public override void End()
        {
            bolts.End();
            smoke.End();
            rain.End();
            roof.End();
            gusts.End();
        }
    }
}
