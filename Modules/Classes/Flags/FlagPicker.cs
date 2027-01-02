/*
 * ii's Stupid Menu  Modules/Classes/Flags/FlagPicker.cs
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
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR;
using static iiMenu.Frontend.Settings;

namespace iiMenu.Modules.Classes.Flags
{
    /// <summary>A board with every flag on it. Press it with a finger, or click it on desktop.</summary>
    public static class FlagPicker
    {
        private const float Wide = 1000f, High = 860f, Width = 0.62f, Top = 176f, CellWide = 158f, CellHigh = 142f;
        private const int Columns = 6, Rows = 4, RowsWhileTyping = 2;
        private static readonly string[] groups = { "All", "Favorites", "Countries", "Organizations", "Pride", "Special", "Mine" };
        private static readonly string[] keys = { "qwertyuiop", "asdfghjkl", "zxcvbnm" };
        private static readonly int wave = Shader.PropertyToID("_Wave");

        private sealed class Cell
        {
            public GameObject root, star;
            public Transform picture;
            public MeshRenderer renderer;
            public TextMeshProUGUI name;
            public FlagKind kind;
            public int version;
        }

        private static readonly List<Cell> cells = new List<Cell>();
        private static readonly List<FlagKind> shown = new List<FlagKind>();
        private static ToyPanel panel;
        private static GameObject keyPage;
        private static TextMeshProUGUI title, pageLabel;
        private static MaterialPropertyBlock block;
        private static string search = "";
        private static int group, page, version;
        private static bool typing, dirty, mouseHeld;

        private static int PageSize => Columns * (typing ? RowsWhileTyping : Rows);
        private static int Pages => Mathf.Max(1, (shown.Count + PageSize - 1) / PageSize);

        public static void Toggle()
        {
            if (panel != null)
                Close();
            else
                Open();
        }

        private static void Open()
        {
            FlagStore.ReadFolder();
            block ??= new MaterialPropertyBlock();
            search = "";
            typing = false;
            panel = new ToyPanel("iiMenu_FlagPicker", ToyWorld.Root, new Vector2(Wide, High), Width);
            Transform back = panel.Page("Back");
            panel.Box(back, new Rect(0f, 0f, Wide, High), corner: 26f);
            title = panel.Text(back, new Rect(24f, 14f, Wide - 250f, 64f), "", 46f, TextAlignmentOptions.Left);
            panel.Button(back, new Rect(Wide - 212f, 16f, 192f, 62f), "Close", Close, color: new Color(0.72f, 0.18f, 0.18f));
            float tab = (Wide - 40f) / groups.Length;
            for (int i = 0; i < groups.Length; i++)
            {
                int index = i;
                panel.Button(back, new Rect(20f + i * tab + 4f, 94f, tab - 8f, 62f), groups[i], () => { group = index; Show(); }, () => group == index, 26f);
            }

            cells.Clear();
            for (int i = 0; i < Columns * Rows; i++)
                cells.Add(Build(back, i));

            const float low = High - 88f;
            panel.Button(back, new Rect(24f, low, 120f, 68f), "<", () => Turn(-1));
            pageLabel = panel.Text(back, new Rect(150f, low, 150f, 68f), "", 34f);
            panel.Button(back, new Rect(306f, low, 120f, 68f), ">", () => Turn(1));
            panel.Button(back, new Rect(470f, low, 230f, 68f), "Search", () => { typing = !typing; Show(); }, () => typing);
            panel.Button(back, new Rect(716f, low, 260f, 68f), "Favorite", () => { FlagStore.Star(FlagStore.Chosen); dirty = true; }, () => FlagStore.Favorites.Contains(FlagStore.Chosen.Key));
            BuildKeys();
            Show();
            ComeHere();
        }

        private static Cell Build(Transform back, int index)
        {
            Cell cell = new Cell();
            Rect area = new Rect(24f + index % Columns * CellWide + 4f, Top + index / Columns * CellHigh + 4f, CellWide - 8f, CellHigh - 8f);
            Transform button = panel.Button(back, area, "", () => { if (cell.kind != null) FlagMod.Choose(cell.kind); dirty = true; }, () => cell.kind != null && cell.kind == FlagStore.Chosen).transform.parent;
            cell.root = button.gameObject;
            cell.name = panel.Text(button, new Rect(5f, area.height - 33f, area.width - 10f, 30f), "", 21f);
            cell.star = panel.Box(button, new Rect(area.width - 24f, 8f, 15f, 15f), new Color(1f, 0.82f, 0.2f), 2f, 45f).gameObject;

            GameObject picture = new GameObject("Flag");
            picture.transform.SetParent(button, false);
            picture.AddComponent<MeshFilter>().sharedMesh = FlagStore.ClothMesh;
            cell.renderer = picture.AddComponent<MeshRenderer>();
            cell.renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            cell.picture = picture.transform;
            return cell;
        }

        private static void BuildKeys()
        {
            keyPage = panel.Page("Keys").gameObject;
            const float size = 88f, top = Top + CellHigh * RowsWhileTyping + 8f;
            for (int row = 0; row < keys.Length; row++)
                for (int i = 0; i < keys[row].Length; i++)
                {
                    char letter = keys[row][i];
                    panel.Button(keyPage.transform, new Rect(60f + (i + row * 0.5f) * size + 4f, top + row * size * 0.93f + 4f, size - 8f, size * 0.93f - 8f), letter.ToString(), () => Type(search + letter), height: 40f);
                }
            const float last = top + size * 0.93f * 2f + 4f;
            panel.Button(keyPage.transform, new Rect(60f + 8f * size + 4f, last, size * 2f - 8f, size * 0.93f - 8f), "Back", () => Type(search.Length > 0 ? search.Substring(0, search.Length - 1) : ""), height: 32f);
        }

        private static void Type(string text)
        {
            if (text.Length <= 24)
                search = text;
            page = 0;
            Show();
        }

        private static void Turn(int way)
        {
            page = (page + way + Pages) % Pages;
            dirty = true;
        }

        /// <summary>How well a flag fits what was typed: 0 is not at all.</summary>
        public static int Fits(FlagKind kind, string text)
        {
            if (text.Length == 0)
                return 1;
            if (kind.words.StartsWith(text, StringComparison.Ordinal))
                return 3;
            return kind.words.Contains(" " + text) ? 2 : kind.words.Contains(text) && text.Length > 2 ? 1 : 0;
        }

        private static void Show()
        {
            shown.Clear();
            string name = groups[group];
            for (int good = search.Length == 0 ? 1 : 3; good > 0; good--)
                foreach (FlagKind kind in FlagStore.Kinds)
                    if (Fits(kind, search) == good && (group == 0 || (group == 1 ? FlagStore.Favorites.Contains(kind.Key) : kind.group == name)))
                        shown.Add(kind);
            keyPage.SetActive(typing);
            page = Mathf.Min(page, Pages - 1);
            dirty = true;
        }

        private static void Fill()
        {
            dirty = false;
            version = FlagStore.Version;
            string head = !FlagStore.Ready ? FlagStore.Failed ? "Could not load the flags" : "The flags are still loading" : typing || search.Length > 0 ? (search.Length == 0 ? "Type a name" : "\"" + search + "\"") : groups[group] == "Mine" && shown.Count == 0 ? "Put images in the Flags folder" : FlagStore.Chosen.name;
            ToyPlayer.StyleText(title, head, false);
            ToyPlayer.StyleText(pageLabel, $"{page + 1} / {Pages}", false);
            for (int i = 0; i < cells.Count; i++)
            {
                Cell cell = cells[i];
                int place = page * PageSize + i;
                bool used = i < PageSize && place < shown.Count;
                cell.root.SetActive(used);
                FlagKind kind = used ? shown[place] : null;
                if (kind != cell.kind)
                    cell.version = -1;
                cell.kind = kind;
                if (!used)
                    continue;
                ToyPlayer.StyleText(cell.name, kind.name, false);
                cell.star.SetActive(FlagStore.Favorites.Contains(kind.Key));
            }
        }

        private static void Paint()
        {
            foreach (Cell cell in cells)
            {
                if (cell.kind == null || cell.version == version)
                    continue;
                bool worked = FlagStore.LoadOwn(cell.kind);
                cell.version = version;
                block.Clear();
                FlagStore.Paint(block, cell.kind);
                block.SetVector(wave, new Vector4(0f, 0f, 0f, 1f));
                cell.renderer.sharedMaterial = FlagStore.Cloth;
                cell.renderer.SetPropertyBlock(block);
                float high = Mathf.Min(88f, 132f / cell.kind.aspect), wide = high * cell.kind.aspect;
                cell.picture.localScale = new Vector3(wide, high, 1f);
                cell.picture.localPosition = new Vector3(-wide * 0.5f, high * 0.5f + 14f, -4f);
                if (worked)
                    return;
            }
        }

        private static void ComeHere()
        {
            Vector3 ahead = Vector3.ProjectOnPlane(ToyPlayer.Forward, Vector3.up).normalized;
            if (ahead == Vector3.zero)
                ahead = Vector3.forward;
            panel.root.SetPositionAndRotation(ToyPlayer.Head + (ahead * 0.52f + Vector3.down * 0.06f) * ToyPlayer.Scale, Quaternion.LookRotation(ahead) * Quaternion.Euler(12f, 0f, 0f));
            panel.root.localScale = Vector3.one * (Width / Wide * ToyPlayer.Scale);
        }

        public static void Update()
        {
            if (panel == null)
                return;
            if (version != FlagStore.Version)
                Show();
            if (dirty)
                Fill();
            Paint();

            bool desktop = !XRSettings.isDeviceActive && TPC != null && Mouse.current != null;
            if (desktop)
            {
                // In front of the camera the desktop shows, like the menu
                float tall = 2f * Mathf.Tan(TPC.fieldOfView * 0.5f * Mathf.Deg2Rad) * 0.5f;
                panel.root.SetPositionAndRotation(TPC.transform.position + TPC.transform.forward * 0.5f, TPC.transform.rotation);
                panel.root.localScale = Vector3.one * (tall * 0.8f / High);
                bool held = Mouse.current.leftButton.isPressed;
                if (held && !mouseHeld && !(menu != null && isOnPC))
                    panel.Click(TPC.ScreenPointToRay(Mouse.current.position.ReadValue()));
                mouseHeld = held;
                panel?.Refresh();
                return;
            }
            if (Vector3.Distance(panel.root.position, ToyPlayer.Head) > 2.5f * ToyPlayer.Scale)
                Close();
            else
                panel.Update();
        }

        public static void Close()
        {
            panel?.Remove();
            panel = null;
            cells.Clear();
            shown.Clear();
        }
    }
}
