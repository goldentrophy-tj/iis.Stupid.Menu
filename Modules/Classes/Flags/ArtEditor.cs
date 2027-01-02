/*
 * ii's Stupid Menu  Modules/Classes/Flags/ArtEditor.cs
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

using iiMenu.Core;
using iiMenu.Libraries.Controls;
using iiMenu.Libraries.Interface;
using iiMenu.Modules.Classes.Toys;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR;
using static iiMenu.Frontend.Settings;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Flags
{
    /// <summary>The board you draw your flag or cape on. Draw with a finger, with trigger from further away, or with the mouse.</summary>
    public static class ArtEditor
    {
        public const string User = "Flag Editor";
        private const float Wide = 1000f, High = 850f, Width = 0.66f, Right = 690f;
        private const int MostUndo = 40, FileRows = 8;
        private static readonly Rect space = new Rect(24f, 94f, 640f, 640f);
        private static readonly string[] images = { ".png", ".jpg", ".jpeg" };

        private enum Tool { Pencil, Fill, Eraser, Pick }

        private sealed class Step
        {
            public bool tall;
            public int[] palette;
            public byte[] cells;
        }

        private static readonly List<Step> steps = new List<Step>();
        private static readonly List<string> files = new List<string>();
        private static readonly TextMeshProUGUI[] rows = new TextMeshProUGUI[FileRows];
        private static readonly Image[] swatches = new Image[FlagArt.Colors];
        private static readonly RectTransform[] knobs = new RectTransform[3];
        private static readonly Texture2D[] bars = new Texture2D[3];
        private static readonly float[] shade = new float[3];
        private static ToyPanel panel;
        private static GameObject drawPage, filePage;
        private static RawImage canvas;
        private static RectTransform cursor, chosen;
        private static TextMeshProUGUI title, size;
        private static Texture2D picture;
        private static Tool tool;
        private static int color, filePage0, lastX, lastY, slider, keptVersion, sizeVersion;
        private static bool on, mirror, stroke, held, dirty, fileDelete, cursorUsed;
        private static readonly bool[] triggers = new bool[2];
        private static string note;
        private static float noteUntil;

        private static FlagArt Art => ArtStore.Mine;
        private static float CellSize => 640f / 64f;
        private static Rect Canvas => new Rect(space.center.x - Art.Wide * CellSize * 0.5f, space.center.y - Art.High * CellSize * 0.5f, Art.Wide * CellSize, Art.High * CellSize);

        public static void Enable() => on = true;

        public static void Disable()
        {
            on = false;
            if (panel == null)
                return;
            ArtStore.Keep();
            panel.Remove();
            panel = null;
            Object.Destroy(picture);
            foreach (Texture2D bar in bars)
                Object.Destroy(bar);
            steps.Clear();
            stroke = held = false;
            ToyWorld.Drop(User);
        }

        private static void Close() => ToyPlayer.TurnOff(User);

        private static void Open()
        {
            ToyWorld.Use(User);
            panel = new ToyPanel("iiMenu_FlagEditor", ToyWorld.Root, new Vector2(Wide, High), Width);
            Transform back = panel.Page("Back");
            panel.Box(back, new Rect(0f, 0f, Wide, High), corner: 26f);
            title = panel.Text(back, new Rect(28f, 14f, Wide - 260f, 64f), "", 44f, TextAlignmentOptions.Left);
            panel.Button(back, new Rect(Wide - 212f, 16f, 188f, 62f), "Close", Close, color: new Color(0.72f, 0.18f, 0.18f));
            BuildDrawing();
            BuildFiles();
            filePage.SetActive(false);
            Pick(Mathf.Max(color, 1));
            keptVersion = ArtStore.Version;
            sizeVersion = -1;
            dirty = true;
            ComeHere();
        }

        private static void BuildDrawing()
        {
            Transform page = panel.Page("Draw");
            drawPage = page.gameObject;
            canvas = panel.Picture(page, space, null);
            cursor = (RectTransform)panel.Box(page, new Rect(0f, 0f, CellSize, CellSize), new Color(1f, 1f, 1f, 0.55f), 2f).transform;

            void Button(int column, int row, string name, Action press, Func<bool> lit = null) =>
                panel.Button(page, new Rect(Right + column * 145f, 94f + row * 62f, 137f, 54f), name, press, lit, 27f);
            void ToolButton(int column, int row, Tool which) => Button(column, row, which.ToString(), () => tool = which, () => tool == which);
            ToolButton(0, 0, Tool.Pencil);
            ToolButton(1, 0, Tool.Fill);
            ToolButton(0, 1, Tool.Eraser);
            ToolButton(1, 1, Tool.Pick);
            Button(0, 2, "Undo", Undo);
            Button(1, 2, "Clear", () => { Remember(); Array.Clear(Art.cells, 0, FlagArt.Cells); ArtStore.Changed(); });
            Button(0, 3, "Mirror", () => mirror = !mirror, () => mirror);
            Button(1, 3, "Tall", Turn, () => Art.tall);

            const float top = 352f, each = 56.4f;
            chosen = (RectTransform)panel.Box(page, new Rect(0f, 0f, each - 1f, each - 1f), Color.white, 14f).transform;
            for (int i = 0; i < swatches.Length; i++)
            {
                int index = i + 1;
                swatches[i] = panel.Button(page, new Rect(Right + i % 5 * each + 4f, top + i / 5 * each + 4f, each - 9f, each - 9f), "", () => Pick(index), color: Color.white).transform.parent.GetComponent<Image>();
            }
            for (int i = 0; i < 3; i++)
            {
                bars[i] = new Texture2D(48, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                Rect area = Bar(i);
                panel.Picture(page, area, bars[i]);
                knobs[i] = (RectTransform)panel.Box(page, new Rect(area.x, area.y - 3f, 12f, area.height + 6f), Color.white, 5f).transform;
            }
            size = panel.Text(page, new Rect(Right, 652f, 286f, 82f), "", 25f, TextAlignmentOptions.Left);
            size.textWrappingMode = TextWrappingModes.Normal;

            (string name, Action press, Func<bool> lit)[] low =
            {
                ("Hold Flag", Hold, () => FlagMod.HoldsDrawing),
                ("Wear Cape", Wear, () => CapeMod.Wearing),
                ("Save", Save, null),
                ("Saved", ShowFiles, null),
                ("Copy Code", Copy, null),
                ("Paste Code", Paste, null)
            };
            for (int i = 0; i < low.Length; i++)
                panel.Button(page, new Rect(24f + i * 159f, 758f, 151f, 68f), low[i].name, low[i].press, low[i].lit, 27f);
        }

        private static Rect Bar(int index) => new Rect(Right + 4f, 534f + index * 39f, 274f, 28f);

        private static void BuildFiles()
        {
            Transform page = panel.Page("Files");
            filePage = page.gameObject;
            for (int i = 0; i < FileRows; i++)
            {
                int row = i;
                rows[i] = panel.Button(page, new Rect(24f, 94f + i * 80f, Wide - 48f, 72f), "", () => Open(filePage0 * FileRows + row), height: 34f);
            }
            panel.Button(page, new Rect(24f, 758f, 110f, 68f), "<", () => TurnFiles(-1));
            panel.Button(page, new Rect(142f, 758f, 110f, 68f), ">", () => TurnFiles(1));
            panel.Button(page, new Rect(300f, 758f, 200f, 68f), "Delete", () => { fileDelete = !fileDelete; FillFiles(); }, () => fileDelete, 30f);
            panel.Button(page, new Rect(508f, 758f, 200f, 68f), "Folder", () => { Directory.CreateDirectory(ArtStore.Folder); ToyPlayer.OpenFolder(ArtStore.Folder); }, height: 30f);
            panel.Button(page, new Rect(776f, 758f, 200f, 68f), "Back", HideFiles, height: 30f);
        }

        #region Drawing

        private static void Remember()
        {
            steps.Add(new Step { tall = Art.tall, palette = (int[])Art.palette.Clone(), cells = (byte[])Art.cells.Clone() });
            if (steps.Count > MostUndo)
                steps.RemoveAt(0);
        }

        private static void Undo()
        {
            if (steps.Count == 0)
                return;
            Step last = steps[steps.Count - 1];
            steps.RemoveAt(steps.Count - 1);
            Art.tall = last.tall;
            Array.Copy(last.palette, Art.palette, FlagArt.Colors);
            Array.Copy(last.cells, Art.cells, FlagArt.Cells);
            Mix();
            ArtStore.Changed();
        }

        private static void Turn()
        {
            Remember();
            byte[] before = (byte[])Art.cells.Clone();
            int wide = Art.Wide, high = Art.High;
            Art.tall = !Art.tall;
            int left = (Art.Wide - wide) / 2, top = (Art.High - high) / 2;
            for (int i = 0; i < FlagArt.Cells; i++)
            {
                // The new parts at the edge continue what was there
                int x = Mathf.Clamp(i % Art.Wide - left, 0, wide - 1), y = Mathf.Clamp(i / Art.Wide - top, 0, high - 1);
                Art.cells[i] = before[y * wide + x];
            }
            ArtStore.Changed();
        }

        private static void Mix() => Color.RGBToHSV(ArtStore.ToColor(Art.palette[color - 1]), out shade[0], out shade[1], out shade[2]);

        private static void Pick(int index)
        {
            color = index;
            Mix();
            if (tool == Tool.Eraser || tool == Tool.Pick)
                tool = Tool.Pencil;
            dirty = true;
        }

        private static void Dot(int x, int y)
        {
            byte cell = (byte)(tool == Tool.Eraser ? 0 : color);
            Art.cells[y * Art.Wide + x] = cell;
            if (mirror)
                Art.cells[y * Art.Wide + Art.Wide - 1 - x] = cell;
        }

        private static void Line(int x, int y)
        {
            int count = Mathf.Max(Mathf.Abs(x - lastX), Mathf.Abs(y - lastY), 1);
            for (int i = 0; i <= count; i++)
                Dot(Mathf.RoundToInt(Mathf.Lerp(lastX, x, i / (float)count)), Mathf.RoundToInt(Mathf.Lerp(lastY, y, i / (float)count)));
            (lastX, lastY) = (x, y);
        }

        private static void Fill(int x, int y)
        {
            int wide = Art.Wide;
            byte from = Art.cells[y * wide + x];
            if (from == color)
                return;
            Stack<int> open = new Stack<int>();
            open.Push(y * wide + x);
            while (open.Count > 0)
            {
                int at = open.Pop();
                if (Art.cells[at] != from)
                    continue;
                Art.cells[at] = (byte)color;
                if (at % wide > 0)
                    open.Push(at - 1);
                if (at % wide < wide - 1)
                    open.Push(at + 1);
                if (at >= wide)
                    open.Push(at - wide);
                if (at + wide < FlagArt.Cells)
                    open.Push(at + wide);
            }
        }

        /// <summary>What a finger, a hand or the mouse does at a place on the board. False when there is nothing to draw on.</summary>
        private static bool Draw(Vector2 spot, bool began)
        {
            if (!drawPage.activeSelf)
                return false;
            if (began)
            {
                slider = -1;
                for (int i = 0; i < 3; i++)
                    if (Bar(i).Contains(spot))
                        slider = i;
                stroke = Canvas.Contains(spot);
                if (stroke || slider >= 0)
                    Remember();
            }
            if (slider >= 0)
            {
                Rect area = Bar(slider);
                shade[slider] = Mathf.Clamp01((spot.x - area.x) / area.width);
                Color32 mixed = Color.HSVToRGB(Mathf.Min(shade[0], 0.999f), shade[1], shade[2]);
                Art.palette[color - 1] = mixed.r << 16 | mixed.g << 8 | mixed.b;
                dirty = true;
                return true;
            }
            if (!stroke || !Canvas.Contains(spot))
                return stroke;

            int x = Mathf.Clamp((int)((spot.x - Canvas.x) / CellSize), 0, Art.Wide - 1), y = Mathf.Clamp((int)((spot.y - Canvas.y) / CellSize), 0, Art.High - 1);
            if (began)
                (lastX, lastY) = (x, y);
            if (tool == Tool.Pick)
            {
                steps.RemoveAt(steps.Count - 1);
                stroke = false;
                int cell = Art.cells[y * Art.Wide + x];
                if (cell > 0)
                    Pick(cell);
                else
                    tool = Tool.Eraser;
                return true;
            }
            if (tool != Tool.Fill)
                Line(x, y);
            else if (began)
            {
                Fill(x, y);
                if (mirror)
                    Fill(Art.Wide - 1 - x, y);
            }
            dirty = true;
            return true;
        }

        private static void Lift()
        {
            if (stroke || slider >= 0)
                ArtStore.Changed();
            stroke = false;
            slider = -1;
        }

        private static void Aim(Vector2 spot)
        {
            Rect area = Canvas;
            if (!drawPage.activeSelf || !area.Contains(spot))
                return;
            cursorUsed = true;
            cursor.anchoredPosition = new Vector2(area.x + (Mathf.Floor((spot.x - area.x) / CellSize) + 0.5f) * CellSize, -(area.y + (Mathf.Floor((spot.y - area.y) / CellSize) + 0.5f) * CellSize));
        }

        private static void Paint()
        {
            dirty = false;
            int wide = Art.Wide, high = Art.High;
            if (picture == null || picture.width != wide)
            {
                if (picture != null)
                    Object.Destroy(picture);
                picture = new Texture2D(wide, high, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                canvas.texture = picture;
                canvas.rectTransform.sizeDelta = Canvas.size;
            }
            Color32[] pixels = new Color32[FlagArt.Cells];
            for (int i = 0; i < pixels.Length; i++)
            {
                int x = i % wide, y = high - 1 - i / wide, cell = Art.cells[y * wide + x];
                byte gray = (byte)((x / 2 + y / 2) % 2 == 0 ? 74 : 92);
                pixels[i] = cell == 0 ? new Color32(gray, gray, gray, 255) : ArtStore.ToColor(Art.palette[cell - 1]);
            }
            picture.SetPixels32(pixels);
            picture.Apply();

            for (int i = 0; i < swatches.Length; i++)
                swatches[i].color = ArtStore.ToColor(Art.palette[i]);
            chosen.anchoredPosition = ((RectTransform)swatches[color - 1].transform).anchoredPosition;
            for (int i = 0; i < 3; i++)
            {
                Color32[] bar = new Color32[48];
                for (int j = 0; j < bar.Length; j++)
                {
                    float along = j / 47f;
                    bar[j] = i == 0 ? Color.HSVToRGB(Mathf.Min(along, 0.999f), 1f, 1f) : Color.HSVToRGB(Mathf.Min(shade[0], 0.999f), i == 1 ? along : shade[1], i == 2 ? along : Mathf.Max(shade[2], 0.35f));
                }
                bars[i].SetPixels32(bar);
                bars[i].Apply();
                Rect area = Bar(i);
                knobs[i].anchoredPosition = new Vector2(area.x + area.width * shade[i], -area.center.y);
            }
        }

        #endregion

        #region Buttons

        private static void Say(string text)
        {
            note = text;
            noteUntil = Time.unscaledTime + 3f;
        }

        private static void Hold()
        {
            ArtStore.Keep();
            FlagMod.HoldDrawing();
        }

        private static void Wear()
        {
            ArtStore.Keep();
            if (CapeMod.Wearing)
                ToyPlayer.TurnOff(CapeMod.User);
            else
                ToyPlayer.TurnOn(CapeMod.User);
        }

        private static void Use(FlagArt art, string name)
        {
            Remember();
            ArtStore.Set(art);
            Pick(1);
            Say(name);
        }

        private static void Save()
        {
            ArtStore.Keep();
            Making.Making.Ask("What should the flag drawing be called?", 40, false, name =>
            {
                name = string.Concat(name.Split(Path.GetInvalidFileNameChars())).Trim(' ', '.');
                if (name.Length == 0)
                    name = $"Drawing {DateTime.Now:yyyy-MM-dd HH-mm-ss}";
                if (ArtStore.Write($"{ArtStore.Folder}/{name}.txt", Art))
                    Notifications.SendFormat("green", "FLAG EDITOR", $"Saved {name}.");
                else
                    ToyPlayer.Error("Could not save the drawing.");
            });
        }

        private static void Copy()
        {
            GUIUtility.systemCopyBuffer = Art.Encode(0, out _);
            Say("Code copied");
        }

        private static void Paste()
        {
            if (FlagArt.Decode((GUIUtility.systemCopyBuffer ?? "").Trim(), out FlagArt art, out _))
                Use(art, "Code pasted");
            else
                Say("You have not copied a code");
        }

        private static void ShowFiles()
        {
            files.Clear();
            try
            {
                foreach (string folder in new[] { ArtStore.Folder, FlagStore.Folder })
                    if (Directory.Exists(folder))
                        files.AddRange(Directory.GetFiles(folder).Where(file => folder == ArtStore.Folder && file.EndsWith(".txt") || images.Contains(Path.GetExtension(file).ToLowerInvariant())).OrderBy(file => file));
            }
            catch (Exception exception) { Logs.LogError($"Could not read the flag drawings: {exception.Message}"); }
            filePage0 = 0;
            fileDelete = false;
            drawPage.SetActive(false);
            filePage.SetActive(true);
            FillFiles();
        }

        private static void HideFiles()
        {
            drawPage.SetActive(true);
            filePage.SetActive(false);
        }

        private static void TurnFiles(int way)
        {
            int pages = Mathf.Max(1, (files.Count + FileRows - 1) / FileRows);
            filePage0 = (filePage0 + way + pages) % pages;
            FillFiles();
        }

        private static void FillFiles()
        {
            for (int i = 0; i < FileRows; i++)
            {
                int place = filePage0 * FileRows + i;
                rows[i].transform.parent.gameObject.SetActive(place < files.Count);
                if (place < files.Count)
                    ToyPlayer.StyleText(rows[i], (fileDelete && files[place].EndsWith(".txt") ? "Delete " : "") + Making.Making.Clean(Path.GetFileNameWithoutExtension(files[place]), 40) + (files[place].EndsWith(".txt") ? "" : " (image)"), false);
            }
        }

        private static void Open(int place)
        {
            if (place >= files.Count)
                return;
            string file = files[place];
            if (fileDelete)
            {
                // Images are not from here
                if (!file.EndsWith(".txt"))
                    return;
                try { File.Delete(file); }
                catch (Exception exception) { ToyPlayer.Error($"Could not delete it: {exception.Message}"); }
                files.Remove(file);
                filePage0 = Mathf.Min(filePage0, Mathf.Max(0, files.Count - 1) / FileRows);
                FillFiles();
                return;
            }
            if (!(file.EndsWith(".txt") ? ArtStore.Read(file, out FlagArt art) : ArtStore.Import(file, out art)))
            {
                Say("Could not load it");
                return;
            }
            Use(art, "Loaded " + Making.Making.Clean(Path.GetFileNameWithoutExtension(file), 24));
            HideFiles();
        }

        #endregion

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
            if (!on || !ToyPlayer.Ready)
                return;
            if (panel == null)
                Open();

            cursorUsed = false;
            bool draws;
            if (!XRSettings.isDeviceActive && TPC != null && Mouse.current != null)
            {
                // In front of the camera the desktop shows, like the menu
                float tall = Mathf.Tan(TPC.fieldOfView * 0.5f * Mathf.Deg2Rad);
                panel.root.SetPositionAndRotation(TPC.transform.position + TPC.transform.forward * 0.5f, TPC.transform.rotation);
                panel.root.localScale = Vector3.one * (tall * 0.84f / High);
                draws = Mouse.current.leftButton.isPressed && !(menu != null && isOnPC);
                Point(TPC.ScreenPointToRay(Mouse.current.position.ReadValue()), draws, draws && !held, false);
                panel?.Refresh();
            }
            else
            {
                if (Vector3.Distance(panel.root.position, ToyPlayer.Head) > 3f * ToyPlayer.Scale)
                    ComeHere();
                panel.Update();
                draws = UseHands();
            }
            if (panel == null)
                return;
            if (!draws && held)
                Lift();
            held = draws;
            if (cursor.gameObject.activeSelf != cursorUsed)
                cursor.gameObject.SetActive(cursorUsed);

            if (ArtStore.Version != sizeVersion)
            {
                sizeVersion = ArtStore.Version;
                int letters = Art.Encode(0, out int lost).Length;
                ToyPlayer.StyleText(size, lost > 0 ? $"Too much detail to share. Others see it with {lost} {(lost == 1 ? "color" : "colors")} less." : $"{Art.Wide} x {Art.High}, {letters} of {FlagArt.Longest} letters", false);
                dirty = true;
            }
            string head = Time.unscaledTime < noteUntil ? note : filePage.activeSelf ? files.Count == 0 ? "Nothing saved yet" : "Saved Drawings" : User;
            if (title.text != head)
                ToyPlayer.StyleText(title, head, false);
            if (dirty)
                Paint();
            if (keptVersion != ArtStore.Version && Time.unscaledTime > ArtStore.ChangedAt + 2f)
            {
                keptVersion = ArtStore.Version;
                ArtStore.Keep();
            }
        }

        private static bool UseHands()
        {
            for (int i = 0; i < 2 && panel != null; i++)
                if (panel.Touch(i, out Vector2 spot, out bool justNow))
                {
                    Aim(spot);
                    Draw(spot, justNow);
                    return true;
                }
            for (int i = 1; i >= 0 && panel != null; i--)
            {
                bool trigger = ToyPlayer.Trigger(i == 0), pressed = trigger && !triggers[i];
                triggers[i] = trigger;
                if (ToyGrab.Busy[i])
                    continue;
                var hand = Controllers.GetTrueHandPosition(i == 0);
                if (Point(new Ray(hand.position, hand.forward), trigger, pressed, i == 0) && trigger)
                    return true;
            }
            return false;
        }

        private static bool Point(Ray ray, bool down, bool began, bool left)
        {
            if (!panel.Aim(ray, out Vector2 spot))
                return down && held;
            Aim(spot);
            ToyPanel.clickedFrame = Time.frameCount;
            if (began)
                panel.Press(spot, left);
            if (down && (began || held) && panel != null)
                Draw(spot, began);
            return true;
        }
    }
}
