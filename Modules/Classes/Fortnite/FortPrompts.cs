/*
 * ii's Stupid Menu  Modules/Classes/Fortnite/FortPrompts.cs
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
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static iiMenu.Frontend.Resources.Fonts;

namespace iiMenu.Modules.Classes.Fortnite
{
    public sealed class FortPrompts : MonoBehaviour
    {
        internal const float Range = 3f;
        private const float Tall = 56f, Cap = 42f;
        private static readonly Color32 dark = new Color32(12, 16, 22, 165), light = new Color32(238, 242, 248, 255), lit = new Color32(255, 224, 70, 255);
        private static readonly (string bind, string text)[] driving = { ("RT", "Gas"), ("LT", "Brake / Reverse"), ("LS", "Steer"), ("X", "Drift"), ("A", "Horn"), ("LG", "Get Out"), ("RG", "Boost") };

        private sealed class Row
        {
            public GameObject holder;
            public Image back, cap;
            public TextMeshProUGUI bind, text;
            public string shownBind, shownText;
            public TMP_FontAsset font;
        }

        private static FortPrompts instance;
        private static float closest;
        private static Vector3 spot;
        private static string wantBind, wantText;
        private static Color wantColor;
        private static bool wantReady;

        private Transform prompt, panel;
        private Row single;
        private readonly Row[] rows = new Row[driving.Length];

        internal static void Tick()
        {
            if (instance != null || !ToyWorld.Exists)
                return;
            GameObject made = new GameObject("Fortnite Prompts");
            made.transform.SetParent(ToyWorld.Root, false);
            instance = made.AddComponent<FortPrompts>();
        }

        /// <summary>Call it every frame while something can be used there. Only the closest one is shown, or the one your hand is at.</summary>
        public static void Show(Vector3 at, string bind, string text, bool ready, Color color)
        {
            if (Fort.Alive && (Fort.Mode == FortMode.Combat || Fort.Mode == FortMode.Drive))
                Want(at, bind, text, ready, color);
        }

        public static void Show(Vector3 at, string bind, string text, bool ready) => Show(at, bind, text, ready, Color.white);

        private static void Want(Vector3 at, string bind, string text, bool ready, Color color)
        {
            float range = Range * ToyPlayer.Scale, far = (at - ToyPlayer.Head).sqrMagnitude;
            if (far > range * range)
                return;
            if (ready)
                far -= range * range;
            if (wantText != null && far >= closest)
                return;
            closest = far;
            spot = at;
            wantBind = bind;
            wantText = text;
            wantReady = ready;
            wantColor = color;
        }

        private void Awake()
        {
            prompt = NewCanvas("Prompt");
            single = NewRow(prompt);
            panel = NewCanvas("Driving");
            for (int i = 0; i < rows.Length; i++)
                rows[i] = NewRow(panel);
        }

        private void LateUpdate()
        {
            Cars();
            Vector3 eyes = ToyPlayer.Camera.position;
            bool show = wantText != null;
            if (prompt.gameObject.activeSelf != show)
                prompt.gameObject.SetActive(show);
            if (show)
            {
                Vector3 at = Vector3.MoveTowards(spot, eyes, 0.12f * ToyPlayer.Scale);
                prompt.SetPositionAndRotation(at, Quaternion.LookRotation(at - eyes));
                prompt.localScale = Vector3.one * (0.0016f * ToyPlayer.Scale * Mathf.Max(1f, Vector3.Distance(at, eyes) / ToyPlayer.Scale));
                Fill(single, wantBind, wantText, wantColor, wantReady);
            }
            wantText = null;
            Driving();
        }

        private static void Cars()
        {
            if (FortCars.Riding != null || !Fort.Alive)
                return;
            bool building = Fort.Mode == FortMode.Build || Fort.Mode == FortMode.Edit;
            foreach (FortCar car in FortCars.All)
                for (int seat = 0; seat < car.Others.Length; seat++)
                    if (car.Others[seat] < 0)
                        Want(car.transform.TransformPoint(car.Drive.kind.doors[seat]) + Vector3.up * 0.15f, building ? "A" : "LG",
                            building ? "Stop Building" : seat == 0 ? "Drive" : "Get In", !building && FortCars.Near(car, seat), Color.white);
        }

        private void Driving()
        {
            FortCar car = FortCars.Riding;
            if (panel.gameObject.activeSelf != (car != null))
                panel.gameObject.SetActive(car != null);
            if (car == null)
                return;

            // Toward the middle of the car, and close enough to stay inside of the glass and the seats
            Vector3 eye = car.Drive.kind.eyes[FortCars.Seat], at = car.transform.TransformPoint(eye + new Vector3(Mathf.Sign(eye.x) * -0.18f, -0.05f, 0.19f));
            panel.SetPositionAndRotation(at, Quaternion.LookRotation(at - car.transform.TransformPoint(eye), car.transform.up));
            panel.localScale = Vector3.one * 0.0003f;
            float y = 0f;
            for (int i = rows.Length - 1; i >= 0; i--)
            {
                (string bind, string text) = driving[i];
                bool leave = bind == "LG", used = leave || FortCars.Seat == 0 && (bind != "RG" || car.Drive.kind.boost);
                if (rows[i].holder.activeSelf != used)
                    rows[i].holder.SetActive(used);
                if (!used)
                    continue;
                float wide = Fill(rows[i], bind, bind == "A" ? FortCars.ButtonA : text, Color.white, leave && FortCars.Near(car, FortCars.Seat));
                rows[i].holder.transform.localPosition = new Vector3(wide * 0.5f, y, 0f);
                y += Tall + 6f;
            }
        }

        private static float Fill(Row row, string bind, string text, Color color, bool ready)
        {
            row.cap.color = ready ? lit : light;
            row.text.color = color;
            if (row.shownText != text || row.shownBind != bind || row.font != activeFont)
            {
                row.shownText = text;
                row.shownBind = bind;
                row.font = activeFont;
                ToyPlayer.StyleText(row.bind, bind);
                ToyPlayer.StyleText(row.text, text);
                float cap = Mathf.Max(Cap, row.bind.preferredWidth + 20f), words = row.text.preferredWidth, wide = cap + words + 38f;
                row.back.rectTransform.sizeDelta = new Vector2(wide, Tall);
                row.cap.rectTransform.sizeDelta = new Vector2(cap, Cap);
                row.cap.rectTransform.anchoredPosition = row.bind.rectTransform.anchoredPosition = new Vector2(wide * -0.5f + 7f + cap * 0.5f, 0f);
                row.text.rectTransform.anchoredPosition = new Vector2(wide * 0.5f - 17f - words * 0.5f, 0f);
            }
            return row.back.rectTransform.sizeDelta.x;
        }

        private Transform NewCanvas(string name)
        {
            GameObject made = new GameObject(name);
            made.transform.SetParent(transform, false);
            made.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            LightingOverlay.Track(made);
            made.SetActive(false);
            return made.transform;
        }

        private static Row NewRow(Transform parent)
        {
            Row row = new Row { holder = new GameObject("Row", typeof(RectTransform)) };
            row.holder.transform.SetParent(parent, false);
            row.back = Box(row.holder.transform, dark, 12f);
            row.cap = Box(row.holder.transform, light, 9f);
            row.bind = Label(row.holder.transform, 25f);
            row.bind.color = new Color32(16, 20, 28, 255);
            row.text = Label(row.holder.transform, 30f);
            return row;
        }

        private static Image Box(Transform parent, Color32 color, float corner)
        {
            Image image = new GameObject("Box").AddComponent<Image>();
            image.transform.SetParent(parent, false);
            image.sprite = ToyKit.Rounded;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 88f / corner;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static TextMeshProUGUI Label(Transform parent, float size)
        {
            TextMeshProUGUI label = new GameObject("Text").AddComponent<TextMeshProUGUI>();
            label.transform.SetParent(parent, false);
            label.rectTransform.sizeDelta = new Vector2(600f, Tall);
            label.alignment = TextAlignmentOptions.Center;
            label.fontSize = size;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            return label;
        }
    }
}
