/*
 * ii's Stupid Menu  Modules/Classes/Making/Graffiti.cs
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
using Object = UnityEngine.Object;
using UI = iiMenu.Frontend.UI;

namespace iiMenu.Modules.Classes.Making
{
    /// <summary>A spray can for the walls of the maps.</summary>
    public sealed class Graffiti : IMaker
    {
        public static readonly Graffiti Maker = new Graffiti();
        private const string Name = "Graffiti";
        private const float Reach = 1.3f, Seconds = 16f, SendGap = 0.25f;
        private const int PerRecord = 60;

        private sealed class Hand
        {
            public bool left, trigger, primary, secondary, held, live, sprayed;
            public GameObject model;
            public int look = -1, shownPressure = -1;
            public TextMeshPro meter;
            public AudioSource hiss;
            public float pressure = 0.4f, rattleAt, dotAt;
            public Vector3 last, velocity, swing, lastFrom, lastWay, lastDot;
        }

        private static readonly Hand[] hands = { new Hand { left = true }, new Hand() };
        private static readonly PaintLayer mine = new PaintLayer();
        private static readonly Dictionary<int, PaintLayer> others = new Dictionary<int, PaintLayer>();
        private static readonly MakePanel panel = new MakePanel(760f, 430f, 0.42f);
        private static readonly Dictionary<string, Texture2D> pictures = new Dictionary<string, Texture2D>();
        private static string[] names;
        private static TextMeshProUGUI stencilLabel;
        private static PaintStencil ghost;
        private static float sendAt;
        private static int sent;
        private static bool on;

        public static int Color = 4, Stencil;
        public static float Cap = 1f, StencilSize = 0.4f;
        public static bool NoShaking;

        private static string Folder => $"{PluginInfo.BaseDirectory}/Stencils";

        public bool On => on;
        public bool HasOthers => others.Count > 0;
        public bool HasFrom(int actor) => others.ContainsKey(actor);

        /// <summary>None, the stencils that come with the menu, and your own pictures.</summary>
        public static string[] StencilNames
        {
            get
            {
                if (names != null)
                    return names;
                List<string> all = new List<string> { "None" };
                all.AddRange(Making.StencilNames);
                try
                {
                    if (Directory.Exists(Folder))
                        all.AddRange(new DirectoryInfo(Folder).GetFiles().Where(file => file.Length < 10000000 && (file.Extension.ToLower() == ".png" || file.Extension.ToLower() == ".jpg" || file.Extension.ToLower() == ".jpeg")).OrderBy(file => file.Name).Take(200).Select(file => file.Name));
                }
                catch (IOException exception) { Logs.LogError($"Could not read the stencil folder: {exception.Message}"); }
                return names = all.ToArray();
            }
        }

        public static void Enable()
        {
            on = true;
            names = null;
        }

        public static void Disable()
        {
            on = false;
            if (!ToyWorld.Uses(Name))
                return;
            foreach (Hand hand in hands)
                Put(hand);
            panel.Close();
            ClearMine();
            Hide();
            foreach (Texture2D picture in pictures.Values)
                if (picture != null)
                    Object.Destroy(picture);
            pictures.Clear();
            if (others.Count == 0)
                PaintLayer.Free();
            ToyWorld.Drop(Name);
        }

        public static void Update()
        {
            if (!on || !ToyPlayer.Ready)
                return;
            if (!ToyWorld.Uses(Name))
            {
                ToyWorld.Use(Name);
                ToyKit.Warm("canrattle", "canspray");
            }
            bool aiming = false;
            foreach (Hand hand in hands)
                aiming |= Use(hand);
            if (!aiming)
                Hide();
            panel.Update(hands[0].held && hands[0].trigger ? 0 : hands[1].held && hands[1].trigger ? 1 : -1);
            mine.Draw();
            if (Time.unscaledTime < sendAt)
                return;
            sendAt = Time.unscaledTime + SendGap;
            Share(0);
        }

        #region Spraying

        private static bool Use(Hand hand)
        {
            bool mouse = !hand.left && Making.MouseFree && UI.IsMouseGripping();
            bool grip = ToyPlayer.Grip(hand.left) || mouse, trigger = ToyPlayer.Trigger(hand.left) || mouse && UI.IsMouseShooting() && !panel.Covers(UI.GetMouseRay());
            bool primary = ToyPlayer.Primary(hand.left), secondary = ToyPlayer.Secondary(hand.left);
            bool pressed = trigger && !hand.trigger, shake = primary && !hand.primary, open = secondary && !hand.secondary;
            hand.trigger = trigger;
            hand.primary = primary;
            hand.secondary = secondary;
            if (!grip)
            {
                hand.live = true;
                Put(hand);
                return false;
            }
            ToyPlayer.Hand(hand.left, out Vector3 position, out Quaternion rotation);
            if (!hand.held)
            {
                if (!hand.live)
                    return false;
                hand.live = false;
                if (!mouse && Making.HandTaken(hand.left))
                    return false;
                hand.held = true;
                hand.last = position - ToyPlayer.Head;
                hand.velocity = hand.swing = Vector3.zero;
                ToyGrab.Busy[hand.left ? 0 : 1] = true;
            }
            if (open)
                panel.Toggle(Build);

            float scale = ToyPlayer.Scale;
            Shake(hand, position, scale, shake);
            Vector3 from = position + rotation * new Vector3(0f, 0.065f, 0.03f) * scale, way = rotation * Vector3.forward;
            float reach = Reach * scale;
            if (mouse)
            {
                Ray ray = UI.GetMouseRay();
                from = ray.origin;
                way = ray.direction;
                reach = Vector3.Distance(ray.origin, ToyPlayer.Head) + 4f * scale;
            }
            Look(hand, position, rotation, scale);

            bool spraying = trigger && Stencil == 0;
            if (hand.hiss.isPlaying != spraying)
                if (spraying)
                    hand.hiss.Play();
                else
                    hand.hiss.Pause();
            hand.hiss.volume = ToyWorld.Volume * (0.15f + 0.45f * hand.pressure);
            if (spraying)
                Spray(hand, from, way, reach, mouse, scale);
            else
                hand.sprayed = false;
            return Stencil > 0 && Aim(hand, from, way, reach, pressed, scale);
        }

        private static void Shake(Hand hand, Vector3 position, float scale, bool button)
        {
            Vector3 place = position - ToyPlayer.Head;
            hand.velocity = Vector3.Lerp(hand.velocity, (place - hand.last) / Mathf.Max(Time.deltaTime, 0.001f) / scale, 0.5f);
            hand.last = place;
            bool turned = hand.velocity.magnitude > 0.9f && Vector3.Dot(hand.velocity.normalized, hand.swing) < 0.2f;
            if (turned)
                hand.swing = hand.velocity.normalized;
            if (!turned && !button || Time.unscaledTime < hand.rattleAt)
                return;
            hand.rattleAt = Time.unscaledTime + 0.07f;
            hand.pressure = Mathf.Min(1f, hand.pressure + (button ? 0.3f : 0.12f));
            ToyPlayer.Vibrate(hand.left, 0.35f, 0.03f);
            ToyWorld.Play("canrattle", position, 0.6f);
        }

        private static void Spray(Hand hand, Vector3 from, Vector3 way, float reach, bool mouse, float scale)
        {
            float pressure = NoShaking ? 1f : hand.pressure;
            hand.pressure = Mathf.Max(0f, hand.pressure - Time.deltaTime / Seconds);
            if (Time.frameCount % 3 == 0)
                ToyWorld.Puff(hand.model.transform.position + hand.model.transform.rotation * new Vector3(0f, 0.065f, 0.05f) * scale, way * (2.5f * scale), (Color)Making.Colors[Color] * new Color(1f, 1f, 1f, 0.25f * pressure), 0.03f * scale, 0.2f);
            if (!hand.sprayed)
                (hand.lastFrom, hand.lastWay, hand.lastDot) = (from, way, Vector3.one * 1e6f);
            hand.sprayed = true;

            // Fast swings still leave a full line: the can is moved from where it was last frame in a few steps
            const int steps = 5;
            bool still = Time.time > hand.dotAt;
            for (int i = 1; i <= steps; i++)
            {
                float along = i / (float)steps;
                if (!Physics.Raycast(Vector3.Lerp(hand.lastFrom, from, along), Vector3.Slerp(hand.lastWay, way, along), out RaycastHit hit, reach, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                    continue;
                float far = mouse ? 0.4f : hit.distance / reach;
                float radius = Mathf.Clamp(Mathf.Lerp(0.025f, 0.15f, far) * Cap * scale, PaintLayer.Smallest, PaintLayer.Biggest);
                if ((hit.point - hand.lastDot).magnitude < radius * 0.3f && !(still && i == steps))
                    continue;
                hand.lastDot = hit.point;
                hand.dotAt = Time.time + 0.1f;
                float strength = Mathf.Lerp(0.08f, 1f, pressure) * Mathf.Lerp(0.75f, 0.35f, far);
                mine.Add(new PaintDot { at = hit.point, normal = hit.normal, radius = radius, color = (byte)Color, strength = (byte)(strength * 255f) });
            }
            (hand.lastFrom, hand.lastWay) = (from, way);
            if (Time.frameCount % 4 == 0)
                ToyPlayer.Vibrate(hand.left, 0.08f + 0.12f * pressure, 0.05f);
        }

        private static bool Aim(Hand hand, Vector3 from, Vector3 way, float reach, bool pressed, float scale)
        {
            Texture2D own = null;
            if (Stencil > Making.StencilNames.Length && (own = Picture()) == null || !Physics.Raycast(from, way, out RaycastHit hit, reach, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                return false;
            PaintStencil stencil = new PaintStencil
            {
                at = hit.point, turn = Making.Against(hit.normal), size = Mathf.Clamp(StencilSize * scale, PaintLayer.Smallest, PaintLayer.Biggest * 2f), color = (byte)Color, picture = (byte)(own != null ? 0 : Stencil - 1), own = own
            };
            if (pressed)
            {
                if (!NoShaking && hand.pressure < 0.12f)
                {
                    Notifications.SendFormat("yellow", "GRAFFITI", "The can is empty. Shake it.");
                    return true;
                }
                hand.pressure = Mathf.Max(0f, hand.pressure - 0.12f);
                mine.Add(stencil);
                ToyWorld.Play("canspray", hit.point, 0.6f);
                ToyPlayer.Vibrate(hand.left, 0.5f, 0.12f);
                if (own == null)
                    Making.Link.Send(MakeKind.Stencil, writer => WriteStencil(writer, stencil));
                else
                    // Your pictures stay with you. Others see a cloud of paint there.
                    Making.Link.Send(MakeKind.Spray, writer => WriteDots(writer, new[] { Cloud(stencil) }, 0, 1));
            }
            // The ghost only moves when it has to, because it lies on the wall
            if (ghost != null && ghost.made != null && (ghost.at - stencil.at).magnitude < 0.01f * scale && ghost.picture == stencil.picture && ghost.own == stencil.own && ghost.color == stencil.color && ghost.size == stencil.size && Quaternion.Angle(ghost.turn, stencil.turn) < 1f)
                return true;
            Hide();
            ghost = stencil.Copy();
            ghost.made = PaintLayer.Make(ghost);
            if (ghost.made != null)
                Fade(ghost.made.GetComponent<MeshFilter>().sharedMesh);
            return true;
        }

        private static void Fade(Mesh mesh)
        {
            Color32[] tints = mesh.colors32;
            for (int i = 0; i < tints.Length; i++)
                tints[i].a = 70;
            mesh.colors32 = tints;
        }

        private static PaintDot Cloud(PaintStencil stencil) => new PaintDot { at = stencil.at, normal = stencil.turn * Vector3.back, radius = Mathf.Min(stencil.size * 0.5f, PaintLayer.Biggest), color = stencil.color, strength = 200 };

        private static void Hide()
        {
            if (ghost?.made != null)
                Object.Destroy(ghost.made);
            ghost = null;
        }

        private static void Put(Hand hand)
        {
            if (hand.held)
                ToyGrab.Busy[hand.left ? 0 : 1] = false;
            hand.held = hand.sprayed = false;
            if (hand.model != null)
                Object.Destroy(hand.model);
            hand.model = null;
        }

        private static void Look(Hand hand, Vector3 position, Quaternion rotation, float scale)
        {
            if (hand.model == null || hand.look != Color)
            {
                if (hand.model != null)
                    Object.Destroy(hand.model);
                hand.look = Color;
                hand.shownPressure = -1;
                Color32 steel = ToyKit.Rgb(196, 200, 206), ink = Making.Colors[Color];
                hand.model = new ToyMesh().Tube(new Vector3(0f, -0.11f, 0f), new Vector3(0f, -0.1f, 0f), 0.031f, 0.031f, steel, 14)
                    .Tube(new Vector3(0f, -0.1f, 0f), new Vector3(0f, 0.03f, 0f), 0.03f, 0.03f, ToyKit.Rgb(238, 238, 234), 14).Tube(new Vector3(0f, -0.075f, 0f), new Vector3(0f, 0.005f, 0f), 0.0306f, 0.0306f, ink, 14)
                    .Tube(new Vector3(0f, 0.03f, 0f), new Vector3(0f, 0.05f, 0f), 0.031f, 0.014f, steel, 14).Tube(new Vector3(0f, 0.05f, 0f), new Vector3(0f, 0.072f, 0f), 0.011f, 0.01f, ink, 10)
                    .Box(new Vector3(0f, 0.065f, 0.011f), new Vector3(0.005f, 0.005f, 0.006f), ToyKit.Rgb(20, 20, 20)).Make("iiMenu_SprayCan", ToyWorld.Root);
                hand.meter = Making.Label(hand.model.transform, new Vector2(0.05f, 0.03f), 0.02f, Color == 0 || Color == 1 || Color == 6 || Color == 7 ? UnityEngine.Color.black : UnityEngine.Color.white);
                hand.meter.transform.localPosition = new Vector3(0f, -0.035f, -0.032f);
                hand.hiss = ToyWorld.Speaker("Hiss", hand.model.transform);
                ToyKit.Loop(hand.hiss, "canspray", false);
            }
            hand.model.transform.SetPositionAndRotation(position, rotation);
            hand.model.transform.localScale = Vector3.one * scale;
            int shown = NoShaking ? 100 : Mathf.CeilToInt(hand.pressure * 20f) * 5;
            if (shown == hand.shownPressure)
                return;
            hand.shownPressure = shown;
            hand.meter.SetText("{0}%", shown);
        }

        public static void ClearMine()
        {
            bool had = !mine.Empty;
            mine.Clear();
            sent = 0;
            if (had)
                Making.Link.Send(MakeKind.SprayClear);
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
            names = null;
            MakePanel.Colors(board, page, new Rect(16f, 14f, 728f, 182f), () => Color, index => Set("Change Spray Color", index));
            board.Button(page, new Rect(20f, 212f, 110f, 88f), "<", () => Turn(-1), height: 50f);
            stencilLabel = board.Text(page, new Rect(138f, 212f, 484f, 88f), "", 40f);
            stencilLabel.richText = false;
            ToyPlayer.StyleText(stencilLabel, StencilLabel, false);
            board.Button(page, new Rect(630f, 212f, 110f, 88f), ">", () => Turn(1), height: 50f);
            board.Button(page, new Rect(20f, 318f, 232f, 92f), "No Stencil", () => Set("Change Stencil", 0), () => Stencil == 0, 34f);
            board.Button(page, new Rect(264f, 318f, 232f, 92f), "Clear", ClearMine, height: 36f);
            board.Button(page, new Rect(508f, 318f, 232f, 92f), "Close", panel.Close, height: 36f);
        }

        private static string StencilLabel => Stencil > 0 && Stencil < StencilNames.Length ? $"Stencil: {StencilNames[Stencil]}" : "Stencil: None";
        private static void Turn(int way) => Set("Change Stencil", (Stencil + way + StencilNames.Length) % StencilNames.Length);

        public static void SetStencil(int stencil)
        {
            Stencil = stencil;
            if (panel.Open && stencilLabel != null)
                ToyPlayer.StyleText(stencilLabel, StencilLabel, false);
        }

        public static void OpenFolder()
        {
            Directory.CreateDirectory(Folder);
            ToyPlayer.OpenFolder(Folder);
            names = null;
        }

        /// <summary>Where paint goes through. See-through pictures use their shape, all others are painted where they are dark.</summary>
        public static void Cut(Color32[] pixels)
        {
            bool shape = false;
            foreach (Color32 pixel in pixels)
                shape |= pixel.a < 128;
            for (int i = 0; i < pixels.Length; i++)
            {
                Color32 pixel = pixels[i];
                pixels[i] = new Color32(255, 255, 255, shape ? pixel.a : (byte)(255 - (pixel.r * 77 + pixel.g * 150 + pixel.b * 29 >> 8)));
            }
        }

        private static Texture2D Picture()
        {
            if (Stencil >= StencilNames.Length)
                return null;
            string name = StencilNames[Stencil];
            if (pictures.TryGetValue(name, out Texture2D ready))
                return ready;
            Texture2D picture = null;
            try
            {
                picture = new Texture2D(2, 2, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
                if (picture.LoadImage(File.ReadAllBytes($"{Folder}/{name}"), false) && picture.width <= 4096 && picture.height <= 4096)
                {
                    Texture2D small = Square(picture);
                    Object.Destroy(picture);
                    return pictures[name] = small;
                }
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException) { Logs.LogError($"Could not open a stencil: {exception.Message}"); }
            if (picture != null)
                Object.Destroy(picture);
            ToyPlayer.Error($"Could not open {name}.");
            return pictures[name] = null;
        }

        // Every stencil is square, so a wide or tall picture gets empty room around it
        private static Texture2D Square(Texture2D picture)
        {
            const int size = 512;
            Texture2D read = Making.Fit(picture, size, size);
            Color32[] from = read.GetPixels32(), to = new Color32[size * size];
            Object.Destroy(read);
            Cut(from);
            float wide = Mathf.Min(1f, picture.width / (float)picture.height), high = Mathf.Min(1f, picture.height / (float)picture.width);
            for (int i = 0; i < to.Length; i++)
            {
                float x = ((i % size + 0.5f) / size - 0.5f) / wide + 0.5f, y = ((i / size + 0.5f) / size - 0.5f) / high + 0.5f;
                bool inside = x > 0.004f && y > 0.004f && x < 0.996f && y < 0.996f;
                to[i] = inside ? from[(int)(y * size) * size + (int)(x * size)] : new Color32(255, 255, 255, 0);
            }
            Texture2D made = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            made.SetPixels32(to);
            made.Apply(true, true);
            return made;
        }

        #endregion

        #region Others

        public static void WriteDots(BinaryWriter writer, IReadOnlyList<PaintDot> dots, int first, int count)
        {
            Vector3 from = dots[first % dots.Count].at;
            MakeLink.Write(writer, from);
            writer.Write((byte)count);
            for (int i = 0; i < count; i++)
            {
                PaintDot dot = dots[(first + i) % dots.Count];
                MakeLink.WriteNear(writer, dot.at, from);
                MakeLink.WriteWay(writer, dot.normal);
                writer.Write((ushort)Mathf.Clamp(Mathf.RoundToInt(dot.radius * 2000f), 1, 65535));
                writer.Write(dot.color);
                writer.Write(dot.strength);
            }
        }

        public static void ReadDots(PaintLayer layer, BinaryReader reader)
        {
            Vector3 from = MakeLink.ReadPlace(reader);
            int count = reader.ReadByte();
            for (int i = 0; i < count; i++)
            {
                PaintDot dot = new PaintDot { at = MakeLink.ReadNear(reader, from), normal = MakeLink.ReadWay(reader), radius = reader.ReadUInt16() / 2000f, color = reader.ReadByte(), strength = reader.ReadByte() };
                if (dot.color < Making.Colors.Length && dot.radius >= PaintLayer.Smallest * 0.8f && dot.radius <= PaintLayer.Biggest * 1.01f)
                    layer.Add(dot);
            }
        }

        public static void WriteStencil(BinaryWriter writer, PaintStencil stencil)
        {
            MakeLink.Write(writer, stencil.at);
            MakeLink.Write(writer, stencil.turn);
            writer.Write(stencil.size);
            writer.Write(stencil.color);
            writer.Write(stencil.picture);
        }

        public static PaintStencil ReadStencil(BinaryReader reader)
        {
            PaintStencil stencil = new PaintStencil { at = MakeLink.ReadPlace(reader), turn = MakeLink.ReadTurn(reader), size = MakeLink.ReadSize(reader, PaintLayer.Smallest, PaintLayer.Biggest * 2f), color = reader.ReadByte(), picture = reader.ReadByte() };
            return stencil.color < Making.Colors.Length && stencil.picture < Making.StencilNames.Length ? stencil : null;
        }

        private static void Share(int to)
        {
            int from = Mathf.Max(to == 0 ? sent : 0, mine.Count - PaintLayer.MostDots), end = to == 0 ? mine.Count : sent;
            while (from < end)
            {
                // Dots too far from each other go in their own pack
                int first = from, count = 1;
                while (count < PerRecord && first + count < end && Close(mine.dots[(first + count) % PaintLayer.MostDots].at, mine.dots[first % PaintLayer.MostDots].at))
                    count++;
                Making.Link.Send(MakeKind.Spray, writer => WriteDots(writer, mine.dots, first, count), to);
                from += count;
            }
            if (to == 0)
                sent = mine.Count;
        }

        private static bool Close(Vector3 a, Vector3 b) => Mathf.Abs(a.x - b.x) < MakeLink.Span && Mathf.Abs(a.y - b.y) < MakeLink.Span && Mathf.Abs(a.z - b.z) < MakeLink.Span;

        public void Tell(int actor)
        {
            if (mine.Empty)
                return;
            Making.Link.Send(MakeKind.SprayClear, null, actor);
            Share(actor);
            foreach (PaintStencil stencil in mine.stencils)
                if (stencil.own == null)
                    Making.Link.Send(MakeKind.Stencil, writer => WriteStencil(writer, stencil), actor);
                else
                    Making.Link.Send(MakeKind.Spray, writer => WriteDots(writer, new[] { Cloud(stencil) }, 0, 1), actor);
        }

        public void Hear(int actor, MakeKind kind, BinaryReader reader)
        {
            if (kind == MakeKind.SprayClear)
            {
                Forget(actor);
                return;
            }
            if (!others.TryGetValue(actor, out PaintLayer layer))
                others[actor] = layer = new PaintLayer();
            if (kind == MakeKind.Spray)
                ReadDots(layer, reader);
            else if (kind == MakeKind.Stencil && ReadStencil(reader) is PaintStencil stencil)
                layer.Add(stencil);
        }

        public void Forget(int actor)
        {
            if (!others.TryGetValue(actor, out PaintLayer layer))
                return;
            layer.Clear();
            others.Remove(actor);
            if (!on && others.Count == 0)
                PaintLayer.Free();
        }

        public void Show()
        {
            foreach (PaintLayer layer in others.Values)
                layer.Draw();
        }

        /// <summary>The walls are clean again once you leave.</summary>
        public void NewRoom() => ClearMine();

        #endregion
    }
}
