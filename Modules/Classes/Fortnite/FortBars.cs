/*
 * ii's Stupid Menu  Modules/Classes/Fortnite/FortBars.cs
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

using iiMenu.Modules.Classes.Lighting;
using iiMenu.Modules.Classes.Toys;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Modules.Categories;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace iiMenu.Modules.Classes.Fortnite
{
    /// <summary>Name, shield and health over the head of another player.</summary>
    public static class FortBars
    {
        private static readonly Dictionary<VRRig, FortBar> bars = new Dictionary<VRRig, FortBar>();

        /// <summary>Call it every frame, or at least once a second. The bar goes away by itself when the calls stop.</summary>
        public static void Show(VRRig rig, float health, float shield, bool alive)
        {
            if (rig == null)
                return;
            if (!bars.TryGetValue(rig, out FortBar bar) || bar == null)
            {
                bar = new GameObject("iiMenu_FortBar").AddComponent<FortBar>();
                bar.Make(rig);
                bars[rig] = bar;
            }
            bar.Set(health, shield, alive);
        }

        public static void Hide(VRRig rig)
        {
            if (rig != null && bars.TryGetValue(rig, out FortBar bar) && bar != null)
                Object.Destroy(bar.gameObject);
        }
    }

    public sealed class FortBar : MonoBehaviour
    {
        private const float Width = 180f;
        private VRRig owner;
        private Image health, shield;
        private TextMeshProUGUI title;
        private GameObject frame;
        private Material material;
        private float until, nameAt, lastHealth, lastShield;
        private bool lastAlive;

        public void Make(VRRig rig)
        {
            owner = rig;
            Canvas canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            LightingOverlay.Track(gameObject);
            material = new Material(GameObj.FindShader("UI/Default"));

            frame = new GameObject("Bars", typeof(RectTransform));
            frame.transform.SetParent(transform, false);
            Color32 dark = new Color32(12, 16, 22, 170);
            Box(0f, 6f, dark);
            shield = Box(0f, 6f, new Color32(67, 152, 235, 255));
            Box(-13f, 12f, dark);
            health = Box(-13f, 12f, new Color32(95, 208, 65, 255));

            title = new GameObject("Name", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            title.transform.SetParent(transform, false);
            title.rectTransform.sizeDelta = new Vector2(400f, 36f);
            title.rectTransform.anchoredPosition = new Vector2(0f, 24f);
            title.fontSize = 27f;
            title.alignment = TextAlignmentOptions.Center;
            title.textWrappingMode = TextWrappingModes.NoWrap;
            title.raycastTarget = false;
        }

        private Image Box(float y, float height, Color32 color)
        {
            Image image = new GameObject("Bar", typeof(RectTransform)).AddComponent<Image>();
            image.transform.SetParent(frame.transform, false);
            image.rectTransform.pivot = new Vector2(0f, 0.5f);
            image.rectTransform.anchoredPosition = new Vector2(-Width / 2f, y);
            image.rectTransform.sizeDelta = new Vector2(Width, height);
            image.material = material;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public void Set(float healthNow, float shieldNow, bool alive)
        {
            until = Time.time + 1f;
            if (Time.time < nameAt && healthNow == lastHealth && shieldNow == lastShield && alive == lastAlive)
                return;
            nameAt = Time.time + 1f;
            lastHealth = healthNow;
            lastShield = shieldNow;
            lastAlive = alive;
            health.rectTransform.sizeDelta = new Vector2(Width * Mathf.Clamp01(healthNow / 100f), 12f);
            shield.rectTransform.sizeDelta = new Vector2(Width * Mathf.Clamp01(shieldNow / 100f), 6f);
            frame.SetActive(alive);
            title.color = alive ? new Color32(255, 255, 255, 255) : new Color32(255, 70, 60, 255);
            string name = Players.CleanPlayerName(owner.GetName());
            ToyPlayer.StyleText(title, alive ? name : name + " (eliminated)");
        }

        private void LateUpdate()
        {
            if (owner == null || !owner.gameObject.activeInHierarchy || Time.time > until || !ToyPlayer.Ready)
            {
                Destroy(gameObject);
                return;
            }
            transform.position = Visual.GetNameTagPosition(owner);
            transform.rotation = Quaternion.LookRotation(transform.position - ToyPlayer.Camera.position);
            transform.localScale = Vector3.one * (0.0025f * owner.scaleFactor);
        }

        private void OnDestroy() => Destroy(material);
    }
}
