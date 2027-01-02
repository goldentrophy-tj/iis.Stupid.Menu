/*
 * ii's Stupid Menu  Modules/Classes/Making/TierBoard.cs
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

using GorillaNetworking;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Interface;
using Photon.Pun;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static iiMenu.Frontend.Settings;
using Object = UnityEngine.Object;
using UI = iiMenu.Frontend.UI;

namespace iiMenu.Modules.Classes
{
    /// <summary>A board with rows from S to F and cards to drag into them. Yours is run by you, the ones of others are run by them.</summary>
    public sealed class TierBoard : IMaker
    {
        public static readonly TierBoard Maker = new TierBoard();
        private const string Name = "Tier List Board";

        private static readonly Dictionary<int, TierPanel> others = new Dictionary<int, TierPanel>();
        private static TierPanel mine;
        private static List<(string name, Func<List<TierCard>> cards)> lists;
        private static int list;
        private static float orderAt;
        private static bool on, ordered;

        public static bool Locked;

        private static string Folder => $"{PluginInfo.BaseDirectory}/Tier Lists";

        public bool On => on;
        public bool HasOthers => others.Count > 0;
        public bool HasFrom(int actor) => others.ContainsKey(actor);

        public static void Enable() => on = true;

        public static void Disable()
        {
            on = false;
            if (mine != null)
            {
                mine.Remove();
                Making.Link.Send(MakeKind.BoardPlace, writer => writer.Write((byte)0));
            }
            mine = null;
            lists = null;
            ToyWorld.Drop(Name);
        }

        public static void Update()
        {
            if (!on || !ToyPlayer.Ready || mine != null)
                return;
            ToyWorld.Use(Name);
            ToyKit.Warm("click");
            FindLists();
            mine = new TierPanel(0);
            mine.Summon();
            Pick(0);
        }

        public static void Summon()
        {
            ToyPlayer.TurnOn(Name);
            if (on && ToyPlayer.Ready)
                Update();
            mine?.Summon();
        }

        public static bool Near(Vector3 position) => mine != null && mine.Near(position) || others.Count > 0 && others.Values.Any(board => board.Near(position));

        #region Lists

        private static void FindLists()
        {
            lists = new List<(string, Func<List<TierCard>>)>
            {
                ("Maps", () => Categories.Movement.mapData.Keys.Select(map => new TierCard { name = map }).ToList())
            };
            try
            {
                if (Directory.Exists(Folder))
                {
                    foreach (string path in Directory.GetFiles(Folder, "*.txt").OrderBy(path => path).Take(100))
                    {
                        string file = path;
                        lists.Add((Making.Clean(Path.GetFileNameWithoutExtension(file), 40), () => new FileInfo(file).Length > 200000 ? new List<TierCard>() : TierList.Lines(File.ReadAllText(file), Making.Clean)));
                    }
                    foreach (string path in Directory.GetDirectories(Folder).OrderBy(path => path).Take(100))
                    {
                        string folder = path;
                        lists.Add((Making.Clean(Path.GetFileName(folder), 40), () => Directory.GetFiles(folder).Where(file => file.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || file.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)).OrderBy(file => file)
                            .Take(TierList.MostCards).Select(file => new TierCard { name = Making.Clean(Path.GetFileNameWithoutExtension(file), TierList.MostName), file = file }).ToList()));
                    }
                }
            }
            catch (IOException exception) { Logs.LogError($"Could not read your tier lists: {exception.Message}"); }
            foreach ((string name, CosmeticsController.CosmeticCategory kind) in new[] { ("Hats", CosmeticsController.CosmeticCategory.Hat), ("Faces", CosmeticsController.CosmeticCategory.Face), ("Badges", CosmeticsController.CosmeticCategory.Badge), ("Held Cosmetics", CosmeticsController.CosmeticCategory.Paw), ("Furs", CosmeticsController.CosmeticCategory.Fur), ("Shirts", CosmeticsController.CosmeticCategory.Shirt) })
                lists.Add((name, () => Cosmetics(kind)));
        }

        // Other ones each time, because there are hundreds
        private static List<TierCard> Cosmetics(CosmeticsController.CosmeticCategory kind) =>
            ManagerRegistry.CosmeticsController == null ? new List<TierCard>() : ManagerRegistry.CosmeticsController.allCosmetics.Where(item => item.itemCategory == kind && !item.isNullItem && item.itemPicture != null && item.itemName.Length <= TierList.MostId).OrderBy(item => UnityEngine.Random.value).Take(30)
                .Select(item => new TierCard { name = Making.Clean(Strings.ToTitleCase(string.IsNullOrEmpty(item.overrideDisplayName) ? item.displayName ?? "" : item.overrideDisplayName), TierList.MostName), cosmetic = item.itemName }).ToList();

        public static void Pick(int way)
        {
            if (way != 0)
            {
                int before = lists.Count;
                string name = lists[list].name;
                FindLists();
                list = before == lists.Count ? list : Mathf.Max(0, lists.FindIndex(one => one.name == name));
            }
            list = (list + way + lists.Count) % lists.Count;
            List<TierCard> cards = new List<TierCard>();
            try { cards = lists[list].cards(); }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                Logs.LogError($"Could not open a tier list: {exception.Message}");
                ToyPlayer.Error("Could not open that list.");
            }
            mine.list.Fill(lists[list].name, cards);
            mine.Show(true);
            foreach ((MakeKind kind, Action<BinaryWriter> write) in Pack())
                Making.Link.Send(kind, write);
        }

        public static void ResetCards()
        {
            mine.list.Reset();
            Ordered();
        }

        private static void Ordered()
        {
            mine.Show(false);
            ordered = true;
        }

        public static void OpenFolder()
        {
            Directory.CreateDirectory(Folder);
            ToyPlayer.OpenFolder(Folder);
        }

        #endregion

        /// <summary>A card was let go. On the board of someone else this only asks for it.</summary>
        public static void Moved(TierPanel board, int card, int row, int place)
        {
            if (board == mine)
            {
                mine.list.Move(card, row, place);
                Ordered();
                return;
            }
            board.list.Move(card, row, place);
            board.Show(false);
            byte serial = board.list.serial;
            Making.Link.Send(MakeKind.CardAsk, writer =>
            {
                writer.Write(serial);
                writer.Write((byte)card);
                writer.Write((byte)row);
                writer.Write((byte)place);
            }, board.owner);
        }

        public static void Placed(bool certain)
        {
            if (certain)
                Making.Link.Send(MakeKind.BoardPlace, mine.WritePlace);
            else
                Making.Link.SendNow(MakeKind.BoardPlace, mine.WritePlace);
        }

        #region Others

        private static IEnumerable<(MakeKind, Action<BinaryWriter>)> Pack()
        {
            yield return (MakeKind.BoardPlace, mine.WritePlace);
            foreach ((MakeKind, Action<BinaryWriter>) part in mine.list.Pack())
                yield return part;
        }

        public void Tell(int actor)
        {
            if (mine == null)
                return;
            foreach ((MakeKind kind, Action<BinaryWriter> write) in Pack())
                Making.Link.Send(kind, write, actor);
        }

        public void Hear(int actor, MakeKind kind, BinaryReader reader)
        {
            if (kind == MakeKind.CardAsk)
            {
                if (mine == null || Locked || reader.ReadByte() != mine.list.serial)
                    return;
                if (mine.list.Move(reader.ReadByte(), reader.ReadByte(), reader.ReadByte()))
                    Ordered();
                return;
            }
            others.TryGetValue(actor, out TierPanel board);
            if (kind == MakeKind.BoardPlace)
            {
                if (reader.BaseStream.Length == 1)
                {
                    Forget(actor);
                    return;
                }
                Vector3 position = MakeLink.ReadPlace(reader);
                Quaternion turn = MakeLink.ReadTurn(reader);
                float size = MakeLink.ReadSize(reader, TierPanel.Smallest, TierPanel.Biggest);
                if (board == null)
                    others[actor] = board = new TierPanel(actor);
                board.Put(position, turn, size);
            }
            else if (kind == MakeKind.Board && board != null)
            {
                if (board.list.Read(reader, Making.Filtered) && board.list.Whole)
                    board.Show(true);
            }
            else if (kind == MakeKind.BoardOrder && board != null && board.list.ReadOrder(reader))
                board.Show(false);
        }

        public void Forget(int actor)
        {
            if (!others.TryGetValue(actor, out TierPanel board))
                return;
            board.Remove();
            others.Remove(actor);
        }

        public void Show()
        {
            mine?.Update();
            if (ordered && mine != null && Time.unscaledTime > orderAt)
            {
                ordered = false;
                orderAt = Time.unscaledTime + 0.2f;
                Making.Link.Send(MakeKind.BoardOrder, mine.list.WriteOrder);
            }
            foreach (TierPanel board in others.Values)
                board.Update();
        }

        public void NewRoom() { }

        #endregion
    }

    /// <summary>What you see and touch of a tier list board.</summary>
    public sealed class TierPanel
    {
        public const float Smallest = 0.05f, Biggest = 8f;
        private const float Wide = 1400f, High = 1120f, Head = 92f, RowHigh = 126f, Label = 126f, Width = 1.3f;
        private static readonly Color32[] tints =
        {
            new Color32(232, 92, 92, 255), new Color32(236, 156, 84, 255), new Color32(232, 206, 92, 255), new Color32(150, 204, 98, 255), new Color32(96, 168, 222, 255), new Color32(158, 124, 212, 255)
        };

        private sealed class View
        {
            public RectTransform root;
            public TextMeshProUGUI name;
            public RawImage picture;
            public Rect spot;
            public Texture2D own;
        }

        public readonly int owner;
        public readonly TierList list = new TierList();
        private readonly Transform holder;
        private readonly ToyPanel panel;
        private readonly Transform page;
        private readonly TextMeshProUGUI title;
        private readonly List<View> views = new List<View>();
        private readonly ToyGrab grab = new ToyGrab { smallest = Smallest, biggest = Biggest };
        private readonly int[] dragged = { -1, -1, -1 };
        private readonly Vector2[] drag = new Vector2[3];
        private Vector3 toPlace;
        private Quaternion toTurn = Quaternion.identity;
        private float toSize = 1f, sendAt;
        private bool mouseHeld, placed;

        public TierPanel(int owner)
        {
            this.owner = owner;
            holder = new GameObject("iiMenu_TierList").transform;
            holder.SetParent(ToyWorld.Root, false);
            panel = new ToyPanel("Panel", holder, new Vector2(Wide, High), Width);
            page = panel.Page("Page");
            panel.Box(page, new Rect(0f, 0f, Wide, High), new Color32(26, 27, 31, 255), 26f);
            bool own = owner == 0;
            title = panel.Text(page, new Rect(own ? 120f : 24f, 10f, own ? 560f : Wide - 48f, 74f), "", 50f, color: Color.white);
            title.richText = false;
            if (own)
            {
                panel.Button(page, new Rect(20f, 12f, 92f, 70f), "<", () => TierBoard.Pick(-1), height: 44f);
                panel.Button(page, new Rect(688f, 12f, 92f, 70f), ">", () => TierBoard.Pick(1), height: 44f);
                panel.Button(page, new Rect(800f, 12f, 180f, 70f), "Reset", TierBoard.ResetCards, height: 34f);
                panel.Button(page, new Rect(992f, 12f, 388f, 70f), "Only I Move Cards", () => Manager.Toggle("Only I Move Tier Cards"), () => TierBoard.Locked, 34f);
            }
            for (int row = 0; row < TierList.Tray; row++)
            {
                Rect area = RowArea(row);
                panel.Box(page, new Rect(Label + 4f, area.y, Wide - Label - 16f, area.height), new Color32(44, 46, 52, 255), 8f);
                panel.Box(page, new Rect(12f, area.y, Label - 12f, area.height), tints[row], 8f);
                panel.Text(page, new Rect(12f, area.y, Label - 12f, area.height), TierList.RowNames[row], 64f, color: new Color(0.1f, 0.1f, 0.1f));
            }
            panel.Box(page, RowArea(TierList.Tray), new Color32(36, 37, 42, 255), 8f);
            grab.half = new Vector3(Width * 0.5f, Width * 0.5f * High / Wide, 0.01f);
        }

        private static Rect RowArea(int row) => row < TierList.Tray ? new Rect(Label + 8f, Head + row * (RowHigh + 4f), Wide - Label - 24f, RowHigh) : new Rect(12f, Head + 6f * (RowHigh + 4f) + 4f, Wide - 24f, High - Head - 6f * (RowHigh + 4f) - 16f);

        public void Remove()
        {
            grab.Release();
            foreach (View view in views)
                if (view.own != null)
                    Object.Destroy(view.own);
            if (holder != null)
                Object.Destroy(holder.gameObject);
        }

        public void Summon()
        {
            holder.SetPositionAndRotation(ToyPlayer.Head + (Making.Ahead * 0.75f + Vector3.down * 0.1f) * ToyPlayer.Scale, Quaternion.LookRotation(Making.Ahead));
            holder.localScale = Vector3.one * Mathf.Clamp(ToyPlayer.Scale * 0.75f, Smallest, Biggest);
            TierBoard.Placed(true);
        }

        public void WritePlace(BinaryWriter writer)
        {
            MakeLink.Write(writer, holder.position);
            MakeLink.Write(writer, holder.rotation);
            writer.Write(holder.localScale.x);
        }

        public void Put(Vector3 position, Quaternion turn, float size)
        {
            (toPlace, toTurn, toSize) = (position, turn, size);
            if (placed)
                return;
            placed = true;
            holder.SetPositionAndRotation(position, turn);
            holder.localScale = Vector3.one * size;
        }

        public bool Near(Vector3 position)
        {
            if (holder == null)
                return false;
            Vector3 local = holder.InverseTransformPoint(position);
            return Mathf.Abs(local.x) < grab.half.x + 0.12f && Mathf.Abs(local.y) < grab.half.y + 0.12f && Mathf.Abs(local.z) * holder.localScale.x < 0.14f * ToyPlayer.Scale;
        }

        #region Cards

        private View Make(int index)
        {
            TierCard card = list.cards[index];
            View view = new View { root = panel.Box(page, new Rect(0f, 0f, 116f, 116f), new Color32(232, 230, 224, 255), 10f).rectTransform };
            Sprite sprite = null;
            if (card.cosmetic.Length > 0 && ManagerRegistry.CosmeticsController != null)
                sprite = ManagerRegistry.CosmeticsController.GetItemFromDict(card.cosmetic).itemPicture;
            bool pictured = sprite != null || card.file != null;
            if (pictured)
            {
                view.picture = panel.Picture(view.root, new Rect(16f, 4f, 84f, 84f), sprite != null ? sprite.texture : null);
                if (sprite != null)
                {
                    Rect area = sprite.textureRect;
                    view.picture.uvRect = new Rect(area.x / sprite.texture.width, area.y / sprite.texture.height, area.width / sprite.texture.width, area.height / sprite.texture.height);
                }
            }
            view.name = panel.Text(view.root, pictured ? new Rect(3f, 88f, 110f, 26f) : new Rect(5f, 5f, 106f, 106f), "", pictured ? 20f : 30f, color: new Color(0.1f, 0.1f, 0.1f));
            view.name.richText = false;
            if (!pictured)
                view.name.textWrappingMode = TextWrappingModes.Normal;
            view.name.fontSizeMin = 10f;
            ToyPlayer.StyleText(view.name, card.name, false);
            return view;
        }

        /// <summary>Puts every card in its place. All is true when the cards are other ones.</summary>
        public void Show(bool all)
        {
            if (all)
            {
                foreach (View view in views)
                {
                    if (view.own != null)
                        Object.Destroy(view.own);
                    Object.Destroy(view.root.gameObject);
                }
                views.Clear();
                for (int i = 0; i < dragged.Length; i++)
                    dragged[i] = -1;
                for (int i = 0; i < list.cards.Count; i++)
                    views.Add(Make(i));
            }
            ToyPlayer.StyleText(title, owner == 0 ? list.title : $"{list.title} ({Making.NameOf(owner)})", false);
            if (views.Count != list.cards.Count)
                return;
            for (int row = 0; row < TierList.Rows; row++)
            {
                Rect area = RowArea(row);
                float size = TierList.Fit(area.size, list.rows[row].Count, RowHigh);
                for (int i = 0; i < list.rows[row].Count; i++)
                {
                    View view = views[list.rows[row][i]];
                    view.spot = TierList.Spot(area, size, i);
                    Lay(view, view.spot.center, size / 122f);
                }
            }
        }

        private static void Lay(View view, Vector2 center, float scale)
        {
            view.root.anchoredPosition = new Vector2(center.x, -center.y);
            view.root.localScale = new Vector3(scale, scale, 1f);
        }

        // One picture a frame, so a folder full of them does not freeze the game
        private void LoadPicture()
        {
            for (int i = 0; i < views.Count; i++)
            {
                TierCard card = list.cards[i];
                View view = views[i];
                if (card.file == null || view.own != null || view.picture == null || !view.picture.enabled)
                    continue;
                try
                {
                    Texture2D whole = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (new FileInfo(card.file).Length < 20000000 && whole.LoadImage(File.ReadAllBytes(card.file), false))
                    {
                        float fit = 192f / Mathf.Max(whole.width, whole.height);
                        view.own = Making.Fit(whole, Mathf.Max(1, (int)(whole.width * fit)), Mathf.Max(1, (int)(whole.height * fit)));
                        view.own.Apply(false, true);
                        view.picture.texture = view.own;
                        view.picture.rectTransform.sizeDelta = new Vector2(whole.width, whole.height) * (84f / Mathf.Max(whole.width, whole.height));
                    }
                    else
                        view.picture.enabled = false;
                    Object.Destroy(whole);
                }
                catch (IOException exception)
                {
                    view.picture.enabled = false;
                    Logs.LogError($"Could not open a picture for the tier list: {exception.Message}");
                }
                return;
            }
        }

        #endregion

        public void Update()
        {
            if (holder == null)
                return;
            if (owner == 0)
            {
                Carry();
                LoadPicture();
            }
            else
            {
                float blend = 1f - Mathf.Exp(-12f * Time.deltaTime);
                holder.SetPositionAndRotation(Vector3.Lerp(holder.position, toPlace, blend), Quaternion.Slerp(holder.rotation, toTurn, blend));
                holder.localScale = Vector3.one * Mathf.Lerp(holder.localScale.x, toSize, blend);
            }
            if ((holder.position - ToyPlayer.Head).magnitude > 3f * Mathf.Max(ToyPlayer.Scale, holder.localScale.x) + 3f)
            {
                for (int i = 0; i < 3; i++)
                    Drag(i, false, false, drag[i]);
                return;
            }
            panel.Update();
            for (int hand = 0; hand < 2; hand++)
            {
                bool touch = panel.Touch(hand, out Vector2 spot, out bool began);
                Drag(hand, touch, began, touch ? spot : drag[hand]);
            }
            if (Making.Desktop)
                Mouse();
        }

        private void Mouse()
        {
            if (!Making.MouseFree)
            {
                Drag(2, false, false, drag[2]);
                return;
            }
            bool held = UnityEngine.InputSystem.Mouse.current.leftButton.isPressed, began = held && !mouseHeld;
            mouseHeld = held;
            Ray ray = UI.GetMouseRay();
            if (!new Plane(panel.root.forward, panel.root.position).Raycast(ray, out float away) || away > 12f * ToyPlayer.Scale + Vector3.Distance(ray.origin, ToyPlayer.Head))
            {
                Drag(2, false, false, drag[2]);
                return;
            }
            Vector3 local = panel.root.InverseTransformPoint(ray.GetPoint(away));
            if (began)
                panel.Click(ray);
            Drag(2, held, began, new Vector2(local.x + Wide * 0.5f, High * 0.5f - local.y));
        }

        private void Drag(int hand, bool touch, bool began, Vector2 spot)
        {
            int card = dragged[hand];
            drag[hand] = spot;
            if (card < 0)
            {
                if (!began || !list.Whole)
                    return;
                for (int i = 0; i < views.Count; i++)
                    if (views[i].spot.Contains(spot) && Array.IndexOf(dragged, i) < 0)
                    {
                        dragged[hand] = i;
                        views[i].root.SetAsLastSibling();
                        if (hand < 2)
                            ToyPlayer.Vibrate(hand == 0, 0.5f, 0.04f);
                        return;
                    }
                return;
            }
            if (touch)
            {
                Lay(views[card], spot, 1.1f);
                return;
            }
            dragged[hand] = -1;
            int row = 0;
            while (row < TierList.Tray && spot.y > RowArea(row).yMax + 2f)
                row++;
            Rect area = RowArea(row);
            int count = list.rows[row].Count - (list.rows[row].Contains((byte)card) ? 1 : 0);
            TierBoard.Moved(this, card, row, TierList.PlaceAt(area, TierList.Fit(area.size, Mathf.Max(1, list.rows[row].Count), RowHigh), count, spot - Vector2.right * (views[card].spot.width * 0.5f)));
            if (ToyWorld.Exists)
                ToyWorld.Play("click", panel.root.position, 0.3f, 0.7f);
        }

        private void Carry()
        {
            bool was = grab.Hand >= 0;
            grab.Update(holder);
            if (grab.Hand >= 0 && Time.unscaledTime > sendAt)
            {
                sendAt = Time.unscaledTime + 0.1f;
                TierBoard.Placed(false);
            }
            else if (was && grab.Hand < 0)
                TierBoard.Placed(true);
        }
    }
}
