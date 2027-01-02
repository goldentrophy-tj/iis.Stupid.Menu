/*
 * ii's Stupid Menu  Modules/Classes/Making/AirPen.cs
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
using iiMenu.Libraries.Interface;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using Valve.Newtonsoft.Json;
using Object = UnityEngine.Object;
using UI = iiMenu.Frontend.UI;

namespace iiMenu.Modules.Classes.Making
{
    /// <summary>Draws lines in the air that stay there.</summary>
    public sealed class AirPen : IMaker
    {
        public static readonly AirPen Maker = new AirPen();
        public static readonly string[] Tools = { "Pen", "Ruler", "Eraser" };
        private const string Name = "Air Pen";
        private const float SendGap = 0.2f, Tip = 0.1f, Extent = 50f;

        private sealed class Hand
        {
            public bool left, trigger, primary, secondary, held, live;
            public GameObject model;
            public int look = -1;
            public PenStroke stroke;
            public Vector3 smooth;
            public float away = 1f;
        }

        private static readonly Hand[] hands = { new Hand { left = true }, new Hand() };
        private static readonly PenDrawing mine = new PenDrawing();
        private static readonly Dictionary<int, PenDrawing> others = new Dictionary<int, PenDrawing>();
        private static readonly MakePanel panel = new MakePanel(760f, 430f, 0.42f);
        private static TextMeshPro length;
        private static ushort nextId;
        private static float sendAt, fullAt;
        private static bool on;

        public static int Color = 4, Width = 4, Tool;

        private static string Folder => $"{PluginInfo.BaseDirectory}/Drawings";

        public bool On => on;
        public bool HasOthers => others.Count > 0;
        public bool HasFrom(int actor) => others.ContainsKey(actor);

        public static void Enable() => on = true;

        public static void Disable()
        {
            on = false;
            if (!ToyWorld.Uses(Name))
                return;
            foreach (Hand hand in hands)
                Put(hand);
            // So nothing is lost by turning it off
            if (mine.strokes.Count > 0)
                Write("Last Drawing");
            panel.Close();
            ClearMine();
            if (length != null)
                Object.Destroy(length.gameObject);
            length = null;
            ToyWorld.Drop(Name);
        }

        public static void Update()
        {
            if (!on || !ToyPlayer.Ready)
                return;
            if (!ToyWorld.Uses(Name))
                ToyWorld.Use(Name);
            bool measuring = false;
            foreach (Hand hand in hands)
            {
                Use(hand);
                measuring |= hand.stroke != null && Tool == 1;
            }
            if (length != null && length.gameObject.activeSelf != measuring)
                length.gameObject.SetActive(measuring);
            panel.Update(hands[0].held && hands[0].trigger ? 0 : hands[1].held && hands[1].trigger ? 1 : -1);
            mine.Draw();
            if (Time.unscaledTime < sendAt)
                return;
            sendAt = Time.unscaledTime + SendGap;
            foreach (Hand hand in hands)
                if (hand.stroke != null && Tool != 1)
                    Share(hand.stroke, 0);
        }

        #region Drawing

        private static float Radius => Mathf.Clamp(Width * Width * 0.00025f * ToyPlayer.Scale, PenStroke.Thinnest, PenStroke.Thickest);

        private static void Use(Hand hand)
        {
            bool mouse = !hand.left && Making.MouseFree && UI.IsMouseGripping();
            bool grip = ToyPlayer.Grip(hand.left) || mouse, trigger = ToyPlayer.Trigger(hand.left) || mouse && UI.IsMouseShooting() && !panel.Covers(UI.GetMouseRay());
            bool primary = ToyPlayer.Primary(hand.left), secondary = ToyPlayer.Secondary(hand.left);
            bool pressed = trigger && !hand.trigger, undo = primary && !hand.primary, open = secondary && !hand.secondary;
            hand.trigger = trigger;
            hand.primary = primary;
            hand.secondary = secondary;
            if (!grip)
            {
                hand.live = true;
                Put(hand);
                return;
            }
            if (!hand.held)
            {
                // Only a fresh press takes the pen, so letting go of a branch does not
                if (!hand.live)
                    return;
                hand.live = false;
                if (!mouse && Making.HandTaken(hand.left))
                    return;
                hand.held = true;
                ToyGrab.Busy[hand.left ? 0 : 1] = true;
            }
            if (open)
                panel.Toggle(Build);
            if (undo)
                Undo();

            float scale = ToyPlayer.Scale;
            ToyPlayer.Hand(hand.left, out Vector3 position, out Quaternion rotation);
            Vector3 tip = position + rotation * Vector3.forward * (Tip * scale);
            if (mouse)
            {
                Ray ray = UI.GetMouseRay();
                if (hand.stroke == null)
                    hand.away = (Physics.Raycast(ray, out RaycastHit hit, 12f * scale, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) ? Mathf.Min(hit.distance - Radius, Near(ray, scale)) : Near(ray, scale));
                tip = ray.GetPoint(hand.away);
                rotation = Quaternion.LookRotation(ray.direction + Vector3.down * 0.7f);
                position = tip - rotation * Vector3.forward * (Tip * scale);
            }
            Look(hand, position, rotation, scale);

            if (Tool == 2)
            {
                if (trigger)
                    Erase(tip, 0.02f * scale, hand.left);
                return;
            }
            if (pressed)
                Begin(hand, tip);
            else if (trigger)
                Continue(hand, tip);
            else
                End(hand);
        }

        private static float Near(Ray ray, float scale) => Vector3.Distance(ray.origin, ToyPlayer.Head) + 1.2f * scale;

        private static void Begin(Hand hand, Vector3 tip)
        {
            End(hand);
            if (mine.Full)
            {
                if (Time.unscaledTime > fullAt)
                    Notifications.SendFormat("red", "AIR PEN", "Your drawing is full. Undo or clear something first.");
                fullAt = Time.unscaledTime + 5f;
                return;
            }
            hand.stroke = new PenStroke { id = nextId++, color = (byte)Color, radius = Radius };
            hand.stroke.points.Add(tip);
            hand.smooth = tip;
            mine.Begin(hand.stroke);
            ToyPlayer.Vibrate(hand.left, 0.2f, 0.03f);
        }

        private static void Continue(Hand hand, Vector3 tip)
        {
            PenStroke stroke = hand.stroke;
            if (stroke == null)
                return;
            if (Tool == 1)
            {
                if (stroke.points.Count > 1)
                    stroke.points[1] = tip;
                else
                    mine.Add(stroke, tip);
                stroke.piece.dirty = true;
                Measure(stroke, tip);
                return;
            }
            // A little smoothing takes the shake out of the hand
            hand.smooth = Vector3.Lerp(hand.smooth, tip, 1f - Mathf.Exp(-35f * Time.deltaTime));
            Vector3 last = stroke.points[stroke.points.Count - 1];
            if ((hand.smooth - last).magnitude < Mathf.Max(0.006f * ToyPlayer.Scale, stroke.radius * 0.7f))
                return;
            bool far = (hand.smooth - stroke.points[0]).magnitude > Extent;
            if (!far && mine.Add(stroke, hand.smooth))
                return;
            // A long line goes on as the next one
            End(hand);
            if (!far)
                Begin(hand, last);
        }

        private static void End(Hand hand)
        {
            PenStroke stroke = hand.stroke;
            if (stroke == null)
                return;
            hand.stroke = null;
            mine.Finish(stroke);
            Share(stroke, 0);
        }

        private static void Measure(PenStroke stroke, Vector3 tip)
        {
            if (length == null)
            {
                length = Making.Label(ToyWorld.Root, new Vector2(0.4f, 0.08f), 0.05f, UnityEngine.Color.white);
                length.name = "iiMenu_RulerLength";
            }
            length.transform.position = tip + Vector3.up * (0.06f * ToyPlayer.Scale);
            length.transform.rotation = Quaternion.LookRotation(length.transform.position - ToyPlayer.Camera.position);
            length.transform.localScale = Vector3.one * ToyPlayer.Scale;
            length.SetText("{0:2} m", (tip - stroke.points[0]).magnitude);
        }

        private static void Erase(Vector3 at, float reach, bool left)
        {
            for (int i = mine.strokes.Count - 1; i >= 0; i--)
                if (mine.strokes[i].Touches(at, reach))
                {
                    Remove(mine.strokes[i]);
                    ToyPlayer.Vibrate(left, 0.3f, 0.03f);
                }
        }

        private static void Remove(PenStroke stroke)
        {
            mine.Remove(stroke);
            Making.Link.Send(MakeKind.StrokeGone, writer => writer.Write(stroke.id));
        }

        public static void Undo()
        {
            foreach (Hand hand in hands)
                End(hand);
            if (mine.strokes.Count > 0)
                Remove(mine.strokes[mine.strokes.Count - 1]);
        }

        public static void ClearMine()
        {
            foreach (Hand hand in hands)
                hand.stroke = null;
            if (mine.strokes.Count == 0)
                return;
            mine.Clear();
            Making.Link.Send(MakeKind.PenClear);
        }

        private static void Put(Hand hand)
        {
            End(hand);
            if (hand.held)
                ToyGrab.Busy[hand.left ? 0 : 1] = false;
            hand.held = false;
            if (hand.model != null)
                Object.Destroy(hand.model);
            hand.model = null;
        }

        private static void Look(Hand hand, Vector3 position, Quaternion rotation, float scale)
        {
            int look = Tool == 2 ? -2 : Color;
            if (hand.model == null || hand.look != look)
            {
                if (hand.model != null)
                    Object.Destroy(hand.model);
                hand.look = look;
                Color32 ink = Tool == 2 ? ToyKit.Rgb(255, 150, 160) : Making.Colors[Color];
                ToyMesh mesh = new ToyMesh().Tube(new Vector3(0f, 0f, -0.07f), new Vector3(0f, 0f, 0.06f), 0.0085f, 0.0085f, ToyKit.Rgb(46, 48, 54), 10)
                    .Tube(new Vector3(0f, 0f, -0.078f), new Vector3(0f, 0f, -0.07f), 0.006f, 0.0085f, ink, 10)
                    .Tube(new Vector3(0f, 0f, 0.052f), new Vector3(0f, 0f, 0.064f), 0.0092f, 0.0092f, ink, 10);
                hand.model = (Tool == 2 ? mesh.Tube(new Vector3(0f, 0f, 0.064f), new Vector3(0f, 0f, Tip), 0.011f, 0.01f, ink, 10)
                    : mesh.Tube(new Vector3(0f, 0f, 0.064f), new Vector3(0f, 0f, 0.088f), 0.008f, 0.004f, ToyKit.Rgb(210, 212, 216), 10).Tube(new Vector3(0f, 0f, 0.088f), new Vector3(0f, 0f, Tip), 0.004f, 0.0012f, ink, 10, true)).Make("iiMenu_AirPen", ToyWorld.Root);
            }
            hand.model.transform.SetPositionAndRotation(position, rotation);
            hand.model.transform.localScale = Vector3.one * scale;
        }

        private static void Set(string setting, int value) => Manager.GetIndex(setting)?.setSlider?.Invoke(value);

        public static void OpenPanel()
        {
            ToyPlayer.TurnOn(Name);
            if (ToyWorld.Uses(Name))
                panel.Toggle(Build);
        }

        private static void Build(ToyPanel board, Transform page)
        {
            MakePanel.Colors(board, page, new Rect(16f, 14f, 728f, 182f), () => Color, index => Set("Change Air Pen Color", index));
            for (int i = 0; i < Tools.Length; i++)
            {
                int tool = i;
                board.Button(page, new Rect(20f + i * 146f, 212f, 138f, 88f), Tools[i], () => Set("Change Air Pen Tool", tool), () => Tool == tool, 34f);
            }
            board.Button(page, new Rect(470f, 212f, 82f, 88f), "-", () => Set("Change Air Pen Width", Mathf.Max(1, Width - 1)), height: 50f);
            TextMeshProUGUI width = board.Text(page, new Rect(556f, 212f, 94f, 88f), Width.ToString(), 44f);
            board.Button(page, new Rect(654f, 212f, 82f, 88f), "+", () => Set("Change Air Pen Width", Mathf.Min(20, Width + 1)), height: 50f);
            widthLabel = width;
            string[] names = { "Undo", "Clear", "Save", "Close" };
            Action[] presses = { Undo, ClearMine, AskSave, panel.Close };
            for (int i = 0; i < names.Length; i++)
                board.Button(page, new Rect(20f + i * 180f, 318f, 172f, 92f), names[i], presses[i], height: 36f);
        }

        private static TextMeshProUGUI widthLabel;

        public static void SetTool(int tool)
        {
            foreach (Hand hand in hands)
                End(hand);
            Tool = tool;
        }

        public static void SetWidth(int width)
        {
            Width = width;
            if (panel.Open && widthLabel != null)
                ToyPlayer.StyleText(widthLabel, width.ToString(), false);
        }

        #endregion

        #region Files

        private sealed class Saved
        {
            public int version = 1;
            public List<SavedStroke> strokes = new List<SavedStroke>();
        }

        private sealed class SavedStroke
        {
            public int color;
            public float radius;
            public float[] points;
        }

        /// <summary>Lines from a file, with everything wrong left out. Places are seen from where you stood.</summary>
        public static List<PenStroke> Read(string json)
        {
            List<PenStroke> strokes = new List<PenStroke>();
            Saved saved = JsonConvert.DeserializeObject<Saved>(json);
            foreach (SavedStroke one in saved?.strokes ?? new List<SavedStroke>())
            {
                if (one?.points == null || one.points.Length < 3 || one.points.Length % 3 != 0 || one.points.Length > PenStroke.MostPoints * 3 || one.color < 0 || one.color >= Making.Colors.Length
                    || !(one.radius >= PenStroke.Thinnest) || !(one.radius <= PenStroke.Thickest) || one.points.Any(number => !(Mathf.Abs(number) < 200f)))
                    continue;
                PenStroke stroke = new PenStroke { color = (byte)one.color, radius = one.radius };
                for (int i = 0; i < one.points.Length; i += 3)
                    stroke.points.Add(new Vector3(one.points[i], one.points[i + 1], one.points[i + 2]));
                if (stroke.points.All(point => (point - stroke.points[0]).magnitude < Extent * 1.1f))
                    strokes.Add(stroke);
            }
            return strokes;
        }

        public static string Text(IEnumerable<PenStroke> strokes, Vector3 from, Quaternion turn)
        {
            Quaternion back = Quaternion.Inverse(turn);
            return JsonConvert.SerializeObject(new Saved
            {
                strokes = strokes.Select(stroke => new SavedStroke
                {
                    color = stroke.color, radius = stroke.radius, points = stroke.points.SelectMany(point =>
                    {
                        Vector3 local = back * (point - from);
                        return new[] { (float)Math.Round(local.x, 4), (float)Math.Round(local.y, 4), (float)Math.Round(local.z, 4) };
                    }).ToArray()
                }).ToList()
            });
        }

        private static bool Write(string name)
        {
            try
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllText($"{Folder}/{name}.json", Text(mine.strokes, ToyPlayer.Head, Quaternion.LookRotation(Making.Ahead)));
                return true;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException || exception is ArgumentException || exception is NotSupportedException)
            {
                Logs.LogError($"Could not save a drawing: {exception.Message}");
                return false;
            }
        }

        public static void AskSave()
        {
            if (mine.strokes.Count == 0)
            {
                ToyPlayer.Error("You have not drawn anything yet.");
                return;
            }
            Making.Ask("What should the drawing be called?", 40, false, name =>
            {
                name = string.Concat(name.Split(Path.GetInvalidFileNameChars())).Trim(' ', '.');
                if (name.Length == 0)
                    name = $"Drawing {DateTime.Now:yyyy-MM-dd HH-mm-ss}";
                if (Write(name))
                    Notifications.SendFormat("green", "AIR PEN", $"Saved {name}.");
                else
                    ToyPlayer.Error("Could not save the drawing.");
            });
        }

        public static void OpenSaved()
        {
            List<Module> page = new List<Module> { new Module { name = "Exit Saved Drawings", method = () => Manager.CurrentCategoryName = "Making Mods", isTogglable = false, toolTip = "Returns you back to the making mods.", legal = true } };
            if (Directory.Exists(Folder))
                foreach (FileInfo file in new DirectoryInfo(Folder).GetFiles("*.json").OrderByDescending(file => file.LastWriteTimeUtc).Take(200))
                {
                    string path = file.FullName, name = Making.Clean(Path.GetFileNameWithoutExtension(file.Name), 40);
                    page.Add(new Module { name = $"Load Drawing {page.Count}", displayName = name, method = () => Load(path), isTogglable = false, excludeFromSave = true, toolTip = $"Puts the drawing {name} in front of you.", legal = true });
                }
            Manager.modules["Temporary Category"] = page.ToArray();
            Manager.CurrentCategoryName = "Temporary Category";
        }

        private static void Load(string path)
        {
            ToyPlayer.TurnOn(Name);
            if (!ToyPlayer.Ready)
                return;
            ToyWorld.Use(Name);
            List<PenStroke> strokes;
            try
            {
                if (new FileInfo(path).Length > 20000000)
                    throw new IOException("It is too big");
                strokes = Read(File.ReadAllText(path));
            }
            catch (Exception exception) when (exception is IOException || exception is JsonException || exception is UnauthorizedAccessException)
            {
                Logs.LogError($"Could not open a drawing: {exception.Message}");
                ToyPlayer.Error("Could not open that drawing.");
                return;
            }
            Vector3 from = ToyPlayer.Head;
            Quaternion turn = Quaternion.LookRotation(Making.Ahead);
            int left = 0;
            foreach (PenStroke stroke in strokes)
            {
                if (mine.Full || mine.Points + stroke.points.Count > PenDrawing.MostPoints)
                {
                    left++;
                    continue;
                }
                stroke.id = nextId++;
                for (int i = 0; i < stroke.points.Count; i++)
                    stroke.points[i] = from + turn * stroke.points[i];
                mine.Begin(stroke);
                mine.Finish(stroke);
                Share(stroke, 0);
            }
            if (left > 0)
                Notifications.SendFormat("yellow", "AIR PEN", $"{left} lines did not fit anymore.");
        }

        public static void OpenFolder()
        {
            Directory.CreateDirectory(Folder);
            ToyPlayer.OpenFolder(Folder);
        }

        #endregion

        #region Others

        private const int PerRecord = 150;

        private static void Share(PenStroke stroke, int to)
        {
            // Someone new gets a growing line up to where everybody else is, the rest follows for all of them
            int from = to == 0 ? stroke.sent : 0, end = to == 0 || stroke.done ? stroke.points.Count : stroke.sent;
            if (from == end && !(stroke.done && from > 0))
                return;
            do
            {
                int first = from, count = Mathf.Min(PerRecord, end - first);
                from += count;
                bool last = stroke.done && from == stroke.points.Count;
                Making.Link.Send(MakeKind.Stroke, writer => WriteStroke(writer, stroke, first, count, last), to);
            }
            while (from < end);
            if (to == 0)
                stroke.sent = from;
        }

        public static void WriteStroke(BinaryWriter writer, PenStroke stroke, int first, int count, bool last)
        {
            writer.Write(stroke.id);
            writer.Write((byte)(stroke.color | (last ? 128 : 0)));
            writer.Write(stroke.radius);
            MakeLink.Write(writer, stroke.points[0]);
            writer.Write((ushort)first);
            writer.Write((byte)count);
            for (int i = 0; i < count; i++)
                MakeLink.WriteNear(writer, stroke.points[first + i], stroke.points[0]);
        }

        public static void ReadStroke(PenDrawing drawing, BinaryReader reader)
        {
            ushort id = reader.ReadUInt16();
            byte look = reader.ReadByte();
            float radius = MakeLink.ReadSize(reader, PenStroke.Thinnest, PenStroke.Thickest);
            Vector3 start = MakeLink.ReadPlace(reader);
            int first = reader.ReadUInt16(), count = reader.ReadByte(), color = look & 127;
            if (color >= Making.Colors.Length || count > reader.BaseStream.Length / 6)
                return;
            PenStroke stroke = drawing.Find(id);
            if (first == 0)
            {
                if (stroke != null)
                    drawing.Remove(stroke);
                if (drawing.Full || count == 0)
                    return;
                stroke = new PenStroke { id = id, color = (byte)color, radius = radius };
                // Nobody has more than two hands, so older lines are finished
                int live = 0;
                for (int i = drawing.strokes.Count - 1; i >= 0; i--)
                    if (!drawing.strokes[i].done && ++live > 1)
                        drawing.Finish(drawing.strokes[i]);
                drawing.Begin(stroke);
            }
            else if (stroke == null || stroke.done || first != stroke.points.Count)
                return;
            for (int i = 0; i < count; i++)
                if (!drawing.Add(stroke, MakeLink.ReadNear(reader, start)))
                    break;
            if ((look & 128) != 0)
                drawing.Finish(stroke);
        }

        public void Tell(int actor)
        {
            if (mine.strokes.Count == 0)
                return;
            Making.Link.Send(MakeKind.PenClear, null, actor);
            foreach (PenStroke stroke in mine.strokes)
                Share(stroke, actor);
        }

        public void Hear(int actor, MakeKind kind, BinaryReader reader)
        {
            if (kind == MakeKind.PenClear)
            {
                Forget(actor);
                return;
            }
            if (!others.TryGetValue(actor, out PenDrawing drawing))
            {
                if (kind != MakeKind.Stroke)
                    return;
                others[actor] = drawing = new PenDrawing();
            }
            if (kind == MakeKind.Stroke)
                ReadStroke(drawing, reader);
            else if (kind == MakeKind.StrokeGone && drawing.Find(reader.ReadUInt16()) is PenStroke stroke)
                drawing.Remove(stroke);
        }

        public void Forget(int actor)
        {
            if (!others.TryGetValue(actor, out PenDrawing drawing))
                return;
            drawing.Clear();
            others.Remove(actor);
        }

        public void Show()
        {
            foreach (PenDrawing drawing in others.Values)
                drawing.Draw();
        }

        public void NewRoom()
        {
            foreach (PenStroke stroke in mine.strokes)
                stroke.sent = 0;
        }

        #endregion
    }
}
