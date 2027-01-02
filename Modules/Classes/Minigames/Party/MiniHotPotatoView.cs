/*
 * ii's Stupid Menu  Modules/Classes/Minigames/Party/MiniHotPotatoView.cs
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

using UnityEngine;

namespace iiMenu.Modules.Classes
{
    public sealed class HotPotatoView : PartyView
    {
        private readonly MiniHotPotato mode;
        private GameObject bomb;
        private int booms, held;
        private float tickAt;

        public HotPotatoView(MiniHotPotato mode) => this.mode = mode;

        public static GameObject MakeBomb(Transform parent)
        {
            Color32 dark = new Color32(44, 46, 58, 255), steel = new Color32(120, 126, 142, 255), cord = new Color32(206, 176, 120, 255), red = new Color32(232, 62, 48, 255);
            return new ToyMesh()
                .Ball(Vector3.zero, Vector3.one * 0.13f, dark, 12, 18)
                .Ball(new Vector3(-0.05f, 0.055f, -0.082f), new Vector3(0.03f, 0.024f, 0.014f), new Color32(214, 220, 236, 255), 5, 8, true)
                .Tube(new Vector3(0f, 0.11f, 0f), new Vector3(0f, 0.16f, 0f), 0.05f, 0.045f, steel, 12)
                .Tube(new Vector3(0f, -0.018f, 0f), new Vector3(0f, 0.018f, 0f), 0.134f, 0.134f, red, 20)
                .Tube(new Vector3(0f, 0.15f, 0f), new Vector3(0.022f, 0.2f, 0f), 0.011f, 0.011f, cord, 6)
                .Tube(new Vector3(0.022f, 0.2f, 0f), new Vector3(0.062f, 0.225f, 0f), 0.011f, 0.009f, cord, 6)
                .Make("Bomb", parent);
        }

        protected override void Build()
        {
            ToyKit.Warm("explosion");
            bomb = MakeBomb(root);
            booms = mode.Booms;
        }

        protected override void Update()
        {
            if (mode.Booms != booms)
            {
                booms = mode.Booms;
                ToyWorld.Flames(match.Origin + mode.BoomAt, 2.2f, false, null);
            }
            MiniPlayer holder = match.Find(mode.Holder);
            Vector3 hand = default;
            float scale = 1f;
            bool shown = Playing && holder != null && RightHand(holder, out hand) && Head(holder, out _, out scale);
            if (bomb.activeSelf != shown)
                bomb.SetActive(shown);
            if (!shown)
                return;
            Vector3 at = hand + Vector3.up * (0.14f * scale);
            Transform place = bomb.transform;
            // Flies over to the next one
            place.position = held == holder.actor || held == 0 || (place.position - at).sqrMagnitude > 25f ? at : Vector3.MoveTowards(place.position, at, Time.deltaTime * 12f);
            if ((place.position - at).sqrMagnitude < 0.0025f || held == 0)
                held = holder.actor;
            place.rotation = Quaternion.Euler(0f, Time.time * 40f, 0f);
            place.localScale = Vector3.one * (scale * (1f + 0.05f * Mathf.Sin(Time.time * 9f)));
            if (Random.value < Time.deltaTime * 25f)
                ToyWorld.Sparks(place.TransformPoint(new Vector3(0.062f, 0.235f, 0f)), Vector3.up, new Color(1f, 0.75f, 0.3f), 1, 0.9f * scale, 0.012f * scale, 0.3f);
            if (Time.time < tickAt)
                return;
            // Always as fast, so it gives nothing away
            tickAt = Time.time + 0.5f;
            ToyWorld.PlayOn(place, "click", 0.5f, 0.8f, null);
            if (holder.actor == match.world.Me)
                ToyPlayer.Vibrate(false, 0.4f, 0.04f);
        }
    }
}
