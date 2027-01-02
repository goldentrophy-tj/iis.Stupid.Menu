/*
 * ii's Stupid Menu  Modules/Classes/Props/PropSandbox.cs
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

using iiMenu.Modules.Classes.Social;
using iiMenu.Modules.Classes.Toys;
using iiMenu.Core;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using static iiMenu.Modules.Classes.Toys.ToyKit;

namespace iiMenu.Modules.Classes.Props
{
    /// <summary>A saved set of props and where they stand.</summary>
    public static class PropScene
    {
        public struct Item
        {
            public byte kind, flags;
            public Vector3 position;
            public Quaternion rotation;
        }

        public const byte Frozen = 1, Lit = 2;
        private const byte Version = 1;
        private const int LargestSize = 4000;
        private static readonly byte[] mark = { (byte)'i', (byte)'i', (byte)'P', (byte)'S' };

        public static byte[] ToFile(IReadOnlyList<Item> items)
        {
            using (MemoryStream stream = new MemoryStream())
            using (BinaryWriter writer = new BinaryWriter(stream))
            {
                writer.Write(mark);
                writer.Write(Version);
                writer.Write((byte)items.Count);
                foreach (Item item in items)
                {
                    writer.Write(item.kind);
                    writer.Write(item.flags);
                    ToyNet.Write(writer, item.position);
                    ToyNet.Write(writer, item.rotation);
                }
                return stream.ToArray();
            }
        }

        /// <summary>Throws when anything in it can not be.</summary>
        public static List<Item> FromFile(byte[] file)
        {
            if (file.Length < 6 || file.Length > LargestSize || !file.Take(4).SequenceEqual(mark) || file[4] != Version || file[5] > SandboxProp.MostAnywhere)
                throw new InvalidDataException("This is not a prop scene");
            List<Item> items = new List<Item>();
            using (MemoryStream stream = new MemoryStream(file, 6, file.Length - 6, false))
            using (BinaryReader reader = new BinaryReader(stream))
                for (int i = 0; i < file[5]; i++)
                {
                    Item item = new Item { kind = reader.ReadByte(), flags = reader.ReadByte(), position = ToyNet.ReadPoint(reader), rotation = ToyNet.ReadRotation(reader) };
                    if (item.kind >= PropDesign.All.Length)
                        throw new InvalidDataException("Unknown prop in a scene");
                    items.Add(item);
                }
            return items;
        }
    }

    /// <summary>Props to play with: picks, places, freezes, removes and saves them.</summary>
    public static class PropSandbox
    {
        private const string User = "Prop Sandbox";
        private const float Near = 30f;
        public static readonly int[] Limits = { 10, 20, 30, 40, SandboxProp.MostAnywhere };
        public static readonly string[] Names = PropDesign.All.Select(design => design.name).ToArray();

        public static int Chosen, Slot;
        private static int most = 30;
        private static bool placeHeld, removeHeld;
        public static bool On { get; private set; }
        private static List<SandboxProp> Mine => SandboxProp.Mine;

        public static int Most
        {
            set
            {
                most = value;
                MakeRoom(0);
            }
        }

        public static void Enable()
        {
            PropNet.Use(User);
            On = true;
            Warm("thud", "clang", "click", "break", "bounce", "pat", "explosion");
        }

        public static void Disable()
        {
            On = false;
            PropMenu.Close();
            Clear();
            PropNet.Drop(User);
        }

        public static void Update()
        {
            PropNet.Update();
            if (ToyPlayer.Ready && ToyWorld.Exists)
                PropMenu.Update();
        }

        /// <summary>Turns the sandbox on if needed, then puts something in it.</summary>
        public static void Use(Action action)
        {
            if (!ToyPlayer.Ready)
                return;
            if (ToyHolder.Locked)
            {
                ToyPlayer.Error("You can not do that during a minigame.");
                return;
            }
            ToyPlayer.TurnOn(User);
            if (On && ToyWorld.Exists)
                action();
        }

        private static void MakeRoom(int more)
        {
            while (Mine.Count > 0 && Mine.Count + more > most)
                Mine[0].Remove();
        }

        private static void Place(Vector3 spot, Quaternion turn)
        {
            MakeRoom(1);
            SandboxProp.Spawn(Chosen, spot, turn);
            ToyWorld.Play("thud", spot, 0.4f);
        }

        public static void Spawn() => Use(() =>
        {
            Bounds size = SandboxProp.Shape(Chosen).bounds;
            Vector3 spot = ToyProp.Ahead(0f, 1.1f + size.extents.z, out Vector3 forward) + Vector3.up * 0.02f;
            Quaternion turn = Quaternion.LookRotation(forward);
            // On top of what already stands there
            for (int i = 0; i < 12 && Physics.CheckBox(spot + turn * size.center, size.extents * 0.9f, turn, ToyPlayer.PropMask, QueryTriggerInteraction.Ignore); i++)
                spot += Vector3.up * 0.25f;
            Place(spot, turn);
        });

        public static void PlaceGun() => GunLibrary.Aim(gun =>
        {
            bool trigger = GunLibrary.GetGunInput(true), place = trigger && !placeHeld;
            placeHeld = trigger;
            if (!place || gun.Ray.collider == null)
                return;
            Use(() =>
            {
                Vector3 away = Vector3.ProjectOnPlane(gun.Ray.point - ToyPlayer.Head, Vector3.up), normal = gun.Ray.normal;
                Quaternion turn = Quaternion.LookRotation(away.sqrMagnitude > 0.001f ? away : Vector3.forward);
                Vector3 spot = gun.Ray.point + Vector3.up * 0.02f;
                if (normal.y < 0.6f)
                {
                    // Against a wall or under a ceiling it moves out until it fits
                    Bounds size = SandboxProp.Shape(Chosen).bounds;
                    Vector3 local = Quaternion.Inverse(turn) * normal;
                    float reach = Mathf.Abs(local.x) * size.extents.x + Mathf.Abs(local.y) * size.extents.y + Mathf.Abs(local.z) * size.extents.z;
                    spot = gun.Ray.point + normal * (reach + 0.02f) - turn * size.center;
                }
                Place(spot, turn);
            });
        }, new GunLibrary.GunSettings { layerMask = ToyPlayer.MapMask | ToyPlayer.PropMask });

        public static void RemoveGun() => GunLibrary.Aim(gun =>
        {
            bool trigger = GunLibrary.GetGunInput(true), remove = trigger && !removeHeld;
            removeHeld = trigger;
            if (!remove || gun.Ray.collider == null)
                return;
            SandboxProp prop = gun.Ray.collider.GetComponentInParent<SandboxProp>();
            ToyProp target = gun.Ray.collider.GetComponentInParent<ToyProp>();
            if (prop != null && !Mine.Contains(prop) || target != null && target.Guest)
            {
                ToyPlayer.Error("That prop belongs to someone else.");
                return;
            }
            if (prop != null)
                prop.Remove();
            else if (target != null)
                target.RemoveGuest(false);
            else
                return;
            ToyWorld.Play("click", gun.Ray.point, 0.6f);
        }, new GunLibrary.GunSettings { layerMask = ToyPlayer.MapMask | ToyPlayer.PropMask });

        public static void Undo()
        {
            if (Mine.Count == 0)
                return;
            Mine[Mine.Count - 1].Remove();
            ToyWorld.Play("click", ToyPlayer.Head, 0.3f);
        }

        public static void Freeze(bool on)
        {
            foreach (SandboxProp prop in Mine)
                prop.Freeze(on);
            if (Mine.Count > 0)
                ToyWorld.Play("click", ToyPlayer.Head, 0.4f, on ? 0.8f : 1.2f);
        }

        public static void Clear()
        {
            while (Mine.Count > 0)
                Mine[Mine.Count - 1].Remove();
        }

        #region Scenes

        private static string Folder => $"{PluginInfo.BaseDirectory}/PropScenes";
        private static string FilePath => $"{Folder}/Scene{Slot + 1}.props";

        public static void Save()
        {
            if (Mine.Count == 0)
            {
                ToyPlayer.Error("Spawn some props first.");
                return;
            }
            try
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllBytes(FilePath, PropScene.ToFile(Mine.Select(prop => prop.ToItem()).ToList()));
                Libraries.Interface.Notifications.SendFormat("green", "SUCCESS", $"Saved your props to slot {Slot + 1}.");
            }
            catch (Exception exception)
            {
                Logs.LogError($"Could not save a prop scene: {exception.Message}");
                ToyPlayer.Error("Could not save the props.");
            }
        }

        public static void Load()
        {
            List<PropScene.Item> items;
            try
            {
                if (!File.Exists(FilePath))
                {
                    ToyPlayer.Error($"There are no props in slot {Slot + 1}.");
                    return;
                }
                items = PropScene.FromFile(File.ReadAllBytes(FilePath));
            }
            catch (Exception exception) when (exception is IOException || exception is InvalidDataException || exception is UnauthorizedAccessException)
            {
                Logs.LogError($"Could not load a prop scene: {exception.Message}");
                ToyPlayer.Error("This prop file is broken.");
                return;
            }
            if (items.Count > 0)
                Use(() => Show(items));
        }

        private static void Show(List<PropScene.Item> items)
        {
            Clear();
            int count = Mathf.Min(items.Count, most);
            Vector3 middle = Vector3.zero, shift = Vector3.zero;
            float low = float.MaxValue, wide = 0f;
            foreach (PropScene.Item item in items)
            {
                middle += item.position / items.Count;
                low = Mathf.Min(low, item.position.y);
            }
            foreach (PropScene.Item item in items)
                wide = Mathf.Max(wide, Vector3.ProjectOnPlane(item.position - middle, Vector3.up).magnitude);
            // Back where they were, or in front of you when that is far away
            if ((middle - ToyPlayer.Head).sqrMagnitude > Near * Near)
                shift = ToyProp.Ahead(0f, 1.4f + Mathf.Min(wide, 6f), out _) + Vector3.up * 0.05f - new Vector3(middle.x, low, middle.z);
            foreach (PropScene.Item item in items.Take(count))
                SandboxProp.Spawn(item.kind, item.position + shift, item.rotation, (item.flags & PropScene.Frozen) != 0, (item.flags & PropScene.Lit) != 0);
            ToyWorld.Play("teleport", middle + shift, 0.4f);
            if (count < items.Count)
                ToyPlayer.Error($"Only {count} of {items.Count} props fit your prop limit.");
        }

        #endregion
    }

    /// <summary>The panel to pick props from.</summary>
    public static class PropMenu
    {
        private const float Wide = 1040f, High = 820f, CellWide = 250f, CellHigh = 236f, Top = 176f;
        private const string Setting = "Change Prop";

        private static SocialPanel panel;
        private static int group;
        private static bool dirty;
        private static readonly List<(int kind, Transform cell)> waiting = new List<(int, Transform)>();

        public static void Toggle()
        {
            if (panel != null)
                Close();
            else
                PropSandbox.Use(() =>
                {
                    panel = new SocialPanel("PropMenu", new Vector2(Wide, High), 0.66f);
                    group = Array.IndexOf(PropDesign.Groups, PropDesign.All[PropSandbox.Chosen].group);
                    Build();
                    panel.Summon();
                });
        }

        public static void Close()
        {
            panel?.Remove();
            panel = null;
            waiting.Clear();
        }

        public static void Update()
        {
            if (panel == null)
                return;
            if (dirty)
                Build();
            if (waiting.Count > 0)
            {
                (int kind, Transform cell) = waiting[0];
                Mesh mesh = SandboxProp.ShapeSoon(kind);
                if (mesh != null)
                {
                    waiting.RemoveAt(0);
                    Picture(cell, mesh);
                }
            }
            if (panel.Away > 3f)
                Close();
            else
                panel.Update();
        }

        private static void Picture(Transform cell, Mesh mesh)
        {
            Transform picture = new GameObject("Picture").transform;
            picture.SetParent(cell, false);
            picture.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            picture.gameObject.AddComponent<MeshRenderer>().sharedMaterials = Lined;
            Bounds size = mesh.bounds;
            float scale = 150f / Mathf.Max(size.size.y, new Vector2(size.size.x, size.size.z).magnitude);
            Quaternion turn = Quaternion.Euler(-16f, 0f, 0f) * Quaternion.Euler(0f, 32f, 0f);
            picture.localScale = Vector3.one * scale;
            picture.localRotation = turn;
            picture.localPosition = new Vector3(0f, 18f, -12f - size.extents.magnitude * scale) - turn * (size.center * scale);
        }

        private static void Build()
        {
            dirty = false;
            waiting.Clear();
            Transform page = panel.Clear();
            ToyPanel board = panel.Panel;
            board.Text(page, new Rect(28f, 14f, 700f, 66f), "Props", 48f, TextAlignmentOptions.Left);
            board.Button(page, new Rect(Wide - 220f, 16f, 196f, 62f), "Close", Close);
            float tab = (Wide - 40f) / PropDesign.Groups.Length;
            for (int i = 0; i < PropDesign.Groups.Length; i++)
            {
                int index = i;
                board.Button(page, new Rect(20f + i * tab + 5f, 96f, tab - 10f, 66f), PropDesign.Groups[i], () => { group = index; dirty = true; }, () => group == index, 32f);
            }

            int place = 0;
            for (int i = 0; i < PropDesign.All.Length; i++)
            {
                if (PropDesign.All[i].group != PropDesign.Groups[group])
                    continue;
                int kind = i;
                Rect area = new Rect(20f + place % 4 * CellWide + 5f, Top + place / 4 * CellHigh + 5f, CellWide - 10f, CellHigh - 10f);
                Transform cell = board.Button(page, area, "", () => Manager.GetIndex(Setting)?.setSlider?.Invoke(kind), () => PropSandbox.Chosen == kind).transform.parent;
                board.Text(cell, new Rect(6f, area.height - 46f, area.width - 12f, 42f), PropDesign.All[i].name, 29f);
                waiting.Add((kind, cell));
                place++;
            }

            (string name, Action press)[] buttons = { ("Spawn", PropSandbox.Spawn), ("Undo", PropSandbox.Undo), ("Freeze", () => PropSandbox.Freeze(true)), ("Unfreeze", () => PropSandbox.Freeze(false)), ("Clear", PropSandbox.Clear) };
            float each = (Wide - 40f) / buttons.Length;
            for (int i = 0; i < buttons.Length; i++)
                board.Button(page, new Rect(20f + i * each + 5f, High - 104f, each - 10f, 80f), buttons[i].name, buttons[i].press, height: 36f);
        }
    }
}
