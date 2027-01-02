/*
 * ii's Stupid Menu  Modules/Classes/Phone/PhoneApps.cs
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
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using iiMenu.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Phone
{
    /// <summary>One app of the phone. Its page is built the first time it opens, and only the open one updates.</summary>
    public abstract class PhoneApp
    {
        protected const float Wide = ToyPhone.Wide;
        protected static readonly Color white = Color.white, faint = ToyPhone.faint, gray = ToyPhone.gray;

        public ToyPhone phone;
        public Transform page;
        public int id;

        protected ToyPanel Panel => phone.Panel;
        protected PhoneLink Link => phone.Link;

        public abstract void Build();
        public virtual void Open() { }
        public virtual void Close() { }
        public virtual void Update() { }
        public virtual void Clean() { }

        public static PhoneApp Make(int id)
        {
            switch (id)
            {
                case PhoneIcons.Photos: return new PhoneInbox();
                case PhoneIcons.People: return new PhonePeople();
                case PhoneIcons.Games: return new PhoneArcade();
                case PhoneIcons.Calculator: return new PhoneCalculator();
                case PhoneIcons.Notes: return new PhoneNotes();
                case PhoneIcons.Paint: return new PhonePaint();
                case PhoneIcons.Find: return new PhoneFinder();
                case PhoneIcons.Weather: return new PhoneWeather();
                case PhoneIcons.Room: return new PhoneRoom();
                case PhoneIcons.Settings: return new PhoneSettings();
                case PhoneIcons.Call: return new PhoneCaller();
                case PhoneIcons.Snake: return new PhoneSnake();
                case PhoneIcons.Flappy: return new PhoneFlappy();
                case PhoneIcons.Merge: return new PhoneMerge();
                case PhoneIcons.Blocks: return new PhoneBlocks();
                case PhoneIcons.Mines: return new PhoneMines();
                case PhoneIcons.Breakout: return new PhoneBreakout();
                default: return new PhoneDuel(id == PhoneIcons.ConnectFour);
            }
        }

        protected static void Show(TMP_Text text, string content) => ToyPlayer.StyleText(text, content, false);

        /// <summary>Text someone typed: more than one line, and never read as tags.</summary>
        protected TextMeshProUGUI Typed(Transform on, Rect area, float height, TextAlignmentOptions align = TextAlignmentOptions.TopLeft)
        {
            TextMeshProUGUI text = Panel.Text(on, area, "", height, align, white);
            text.richText = false;
            text.enableAutoSizing = false;
            text.fontSize = height;
            text.textWrappingMode = TextWrappingModes.Normal;
            return text;
        }

        protected Transform Part(string name)
        {
            Transform part = Panel.Page(name);
            part.SetParent(page, false);
            return part;
        }

        protected static void Swap(Transform part, bool on)
        {
            if (part.gameObject.activeSelf != on)
                part.gameObject.SetActive(on);
        }

        /// <summary>Which way someone is from where you look, 0 is ahead and 90 is right of you.</summary>
        protected static float Bearing(Vector3 target)
        {
            Vector3 ahead = Vector3.ProjectOnPlane(ToyPlayer.Forward, Vector3.up), way = Vector3.ProjectOnPlane(target - ToyPlayer.Head, Vector3.up);
            return Vector3.SignedAngle(ahead, way, Vector3.up);
        }

        protected static bool Where(int actor, out Vector3 position)
        {
            VRRig rig = PhoneNet.RigOf(actor);
            position = rig != null ? rig.headMesh.transform.position : default;
            return rig != null;
        }
    }

    /// <summary>Keys to type with a finger. The whole area counts, so a finger between two keys still types the nearest.</summary>
    public sealed class PhoneKeyboard
    {
        private static readonly string[] letters = { "qwertyuiop", "asdfghjkl'", "zxcvbnm,.?" }, signs = { "1234567890", "@#$%&*+-=/", "():;!\"_~,." };
        private const float Key = 42f, RowHigh = 62f, Left = 10f;

        private readonly ToyPhone phone;
        private readonly float top;
        private readonly TextMeshProUGUI[] labels = new TextMeshProUGUI[30];
        private readonly Image[] backs = new Image[30];
        private readonly Transform holder;
        private bool upper, numbers;
        private int lit = -1;
        private float litUntil;

        public readonly StringBuilder text = new StringBuilder();
        public int most = PhoneLink.MostText;
        public Action enter;

        public PhoneKeyboard(ToyPhone phone, Transform holder, float top, string enterName)
        {
            this.phone = phone;
            this.holder = holder;
            this.top = top;
            ToyPanel panel = phone.Panel;
            for (int i = 0; i < 30; i++)
            {
                Rect area = new Rect(Left + i % 10 * Key + 2f, top + i / 10 * RowHigh + 2f, Key - 4f, RowHigh - 4f);
                backs[i] = panel.Box(holder, area, ToyPhone.gray, 8f);
                labels[i] = panel.Text(holder, area, "", 34f, color: Color.white);
                labels[i].richText = false;
            }
            float y = top + 3f * RowHigh + 2f;
            panel.Button(holder, new Rect(12f, y, 70f, 64f), "Aa", () => { upper = !upper; Label(); }, () => upper, 28f);
            panel.Button(holder, new Rect(88f, y, 70f, 64f), "123", () => { numbers = !numbers; Label(); }, () => numbers, 28f);
            panel.Button(holder, new Rect(164f, y, 104f, 64f), "Space", () => Type(' '), height: 26f);
            panel.Button(holder, new Rect(274f, y, 70f, 64f), "Del", () =>
            {
                if (text.Length > 0)
                    text.Length--;
                Changed = true;
            }, height: 28f);
            panel.Button(holder, new Rect(350f, y, 78f, 64f), enterName, () => enter?.Invoke(), height: 26f, color: ToyPhone.green);
            Label();
        }

        public bool Changed { get; set; } = true;

        private void Type(char letter)
        {
            if (text.Length < most)
                text.Append(letter);
            Changed = true;
            if (upper && letter != ' ')
            {
                upper = false;
                Label();
            }
        }

        private void Label()
        {
            string[] rows = numbers ? signs : letters;
            for (int i = 0; i < 30; i++)
                ToyPlayer.StyleText(labels[i], (upper ? char.ToUpper(rows[i / 10][i % 10]) : rows[i / 10][i % 10]).ToString(), false);
        }

        public void Update()
        {
            if (lit >= 0 && Time.unscaledTime > litUntil)
            {
                backs[lit].color = ToyPhone.gray;
                lit = -1;
            }
            if (!holder.gameObject.activeInHierarchy || !phone.Finger(out Vector2 spot, out bool began) || !began || spot.y < top || spot.y >= top + 3f * RowHigh)
                return;
            int key = (int)((spot.y - top) / RowHigh) * 10 + Mathf.Clamp((int)((spot.x - Left) / Key), 0, 9);
            if (lit >= 0)
                backs[lit].color = ToyPhone.gray;
            backs[lit = key].color = ToyPhone.green;
            litUntil = Time.unscaledTime + 0.15f;
            phone.Tap();
            char letter = (numbers ? signs : letters)[key / 10][key % 10];
            Type(upper ? char.ToUpper(letter) : letter);
        }
    }

    /// <summary>Who has a phone, what you can do with them, and the texts.</summary>
    public sealed class PhonePeople : PhoneApp
    {
        private const int Rows = 7, Bubbles = 8;
        private static readonly string[] replies = { "Hey!", "Yes", "No", "On my way", "Where are you?", "Wait for me", "LOL", "GG" };

        private Transform list, card, chat, quick, typing, more;
        private TextMeshProUGUI empty, cardName, cardLetter, cardFar, chatName, draft, block;
        private readonly TextMeshProUGUI[] rows = new TextMeshProUGUI[Rows];
        private readonly Transform[] rowHolders = new Transform[Rows];
        private readonly Image[] bubbles = new Image[Bubbles];
        private readonly TextMeshProUGUI[] words = new TextMeshProUGUI[Bubbles];
        private readonly List<int> shown = new List<int>();
        private PhoneKeyboard keyboard;
        private int actor, seen = -1, first;
        private float farAt;
        private Action<int> pick;

        public bool Reading(int who) => page != null && chat.gameObject.activeInHierarchy && actor == who;

        public override void Build()
        {
            list = Part("List");
            Panel.Text(list, new Rect(20f, 64f, 400f, 56f), "People", 44f, color: white);
            empty = Panel.Text(list, new Rect(40f, 260f, 360f, 260f), "", 30f, color: faint);
            empty.textWrappingMode = TextWrappingModes.Normal;
            for (int i = 0; i < Rows; i++)
            {
                int row = i;
                rowHolders[i] = Part($"Row {i}");
                rowHolders[i].SetParent(list, false);
                rows[i] = Panel.Button(rowHolders[i], new Rect(20f, 136f + i * 86f, 400f, 76f), "", () => Choose(row), height: 34f);
                rows[i].richText = false;
            }
            more = Part("More");
            more.SetParent(list, false);
            Panel.Button(more, new Rect(20f, 748f, 400f, 66f), "More", () =>
            {
                first += Rows;
                seen = -1;
            }, height: 28f);

            card = Part("Card");
            Panel.Box(card, new Rect(150f, 76f, 140f, 140f), PhoneIcons.All[PhoneIcons.People].color, 70f);
            cardLetter = Panel.Text(card, new Rect(150f, 76f, 140f, 140f), "", 80f, color: white);
            cardName = Panel.Text(card, new Rect(20f, 226f, 400f, 56f), "", 44f, color: white);
            cardName.richText = cardLetter.richText = false;
            cardFar = Panel.Text(card, new Rect(20f, 282f, 400f, 38f), "", 26f, color: faint);
            Panel.Button(card, new Rect(20f, 340f, 194f, 96f), "Message", () => Chat(actor), height: 32f);
            Panel.Button(card, new Rect(226f, 340f, 194f, 96f), "Call", () =>
            {
                Link.Ring(actor);
                phone.Open(PhoneIcons.Call);
            }, height: 32f, color: ToyPhone.green);
            Panel.Button(card, new Rect(20f, 450f, 400f, 82f), "Send Photo", () => phone.PickPhoto(actor), height: 32f);
            Panel.Button(card, new Rect(20f, 546f, 194f, 96f), "Tic Tac Toe", () => Play(PhoneIcons.TicTacToe), height: 30f);
            Panel.Button(card, new Rect(226f, 546f, 194f, 96f), "Four in a Row", () => Play(PhoneIcons.ConnectFour), height: 30f);
            block = Panel.Button(card, new Rect(20f, 656f, 194f, 82f), "Block", () =>
            {
                PhoneNet.Block(actor, !Link.Shunned.Contains(actor));
                Back();
            }, height: 30f, color: ToyPhone.red);
            Panel.Button(card, new Rect(226f, 656f, 194f, 82f), "Back", Back, height: 30f);

            chat = Part("Chat");
            Panel.Button(chat, new Rect(20f, 60f, 92f, 58f), "Back", () => Card(actor), height: 26f);
            chatName = Panel.Text(chat, new Rect(124f, 60f, 296f, 58f), "", 36f, TextAlignmentOptions.Left, white);
            chatName.richText = false;
            for (int i = 0; i < Bubbles; i++)
            {
                bubbles[i] = Panel.Box(chat, new Rect(0f, 0f, 10f, 10f), gray, 18f);
                words[i] = Typed(chat, new Rect(0f, 0f, 10f, 10f), 28f, TextAlignmentOptions.Left);
            }
            quick = Part("Quick");
            quick.SetParent(chat, false);
            for (int i = 0; i < replies.Length; i++)
            {
                string reply = replies[i];
                Panel.Button(quick, new Rect(20f + i % 2 * 206f, 480f + i / 2 * 68f, 194f, 60f), reply, () => Link.Text(actor, reply), height: 27f);
            }
            Panel.Button(quick, new Rect(20f, 756f, 400f, 66f), "Keyboard", () => Typing(true), height: 28f, color: ToyPhone.green);

            typing = Part("Typing");
            typing.SetParent(chat, false);
            Panel.Box(typing, new Rect(12f, 480f, 326f, 82f), new Color(0.13f, 0.14f, 0.17f), 12f);
            draft = Typed(typing, new Rect(24f, 484f, 302f, 74f), 26f, TextAlignmentOptions.BottomLeft);
            draft.overflowMode = TextOverflowModes.Truncate;
            Panel.Button(typing, new Rect(346f, 480f, 82f, 82f), "Quick", () => Typing(false), height: 24f);
            keyboard = new PhoneKeyboard(phone, typing, 570f, "Send");
            keyboard.enter = () =>
            {
                if (!Link.Text(actor, keyboard.text.ToString()))
                    return;
                keyboard.text.Clear();
                keyboard.Changed = true;
            };
        }

        public override void Open()
        {
            if (pick == null && Link.Find(actor) != null && chat.gameObject.activeSelf)
                Chat(actor);
            else
                Back();
        }

        public override void Close() => pick = null;

        private void View(Transform view)
        {
            Swap(list, view == list);
            Swap(card, view == card);
            Swap(chat, view == chat);
            seen = -1;
        }

        private void Back()
        {
            View(list);
            first = 0;
        }

        /// <summary>Opens the list to choose someone for something.</summary>
        public void Pick(Action<int> then)
        {
            phone.Open(this);
            Back();
            pick = then;
        }

        private void Choose(int row)
        {
            if (first + row >= shown.Count)
                return;
            int who = shown[first + row];
            if (pick == null)
            {
                Card(who);
                return;
            }
            if (Link.Find(who) == null)
                return;
            Action<int> then = pick;
            pick = null;
            then(who);
        }

        private void Card(int who)
        {
            actor = who;
            View(card);
            string name = PhoneNet.NameOf(who);
            Show(cardName, name);
            Show(cardLetter, name.Substring(0, 1).ToUpperInvariant());
            ToyPlayer.StyleText(block, Link.Shunned.Contains(who) ? "Unblock" : "Block");
            farAt = 0f;
        }

        public void Chat(int who)
        {
            PhonePerson person = Link.Find(who);
            if (person == null)
                return;
            if (actor != who)
                keyboard?.text.Clear();
            actor = who;
            if (page == null || !page.gameObject.activeSelf)
            {
                phone.Open(this);
                if (chat.gameObject.activeSelf)
                    return;
            }
            View(chat);
            Show(chatName, person.name);
            Typing(false);
        }

        private void Typing(bool on)
        {
            Swap(typing, on);
            Swap(quick, !on);
            keyboard.Changed = true;
        }

        private void Play(int game)
        {
            if (Link.Find(actor) == null)
                return;
            phone.App<PhoneDuel>(game).Against(actor);
        }

        public override void Update()
        {
            if (typing.gameObject.activeInHierarchy)
            {
                keyboard.Update();
                if (keyboard.Changed)
                {
                    keyboard.Changed = false;
                    Show(draft, keyboard.text + "_");
                }
            }
            if (card.gameObject.activeSelf && Time.unscaledTime > farAt)
            {
                farAt = Time.unscaledTime + 0.5f;
                Show(cardFar, Link.Shunned.Contains(actor) ? "Blocked" : Where(actor, out Vector3 at) ? $"{Vector3.Distance(at, ToyPlayer.Head):0} m away" : "");
            }
            if (seen == Link.Changes)
                return;
            seen = Link.Changes;
            if (!list.gameObject.activeSelf && Link.Find(actor) == null && !Link.Shunned.Contains(actor))
                Back();
            if (list.gameObject.activeSelf)
                ShowList();
            else if (chat.gameObject.activeSelf)
                ShowChat();
        }

        private void ShowList()
        {
            shown.Clear();
            shown.AddRange(Link.People.Select(person => person.actor));
            if (pick == null)
                shown.AddRange(Link.Shunned);
            if (first >= shown.Count)
                first = 0;
            ToyPlayer.StyleText(empty, shown.Count > 0 ? "" : PhoneNet.Off ? "Phone networking is turned off in the Phone Settings." : "Nobody in this room has a phone yet.\n\nPeople with Phone turned on show up here.");
            Swap(more, shown.Count > Rows);
            for (int i = 0; i < Rows; i++)
            {
                bool used = first + i < shown.Count;
                Swap(rowHolders[i], used);
                if (!used)
                    continue;
                PhonePerson person = Link.Find(shown[first + i]);
                Show(rows[i], person == null ? $"{PhoneNet.NameOf(shown[first + i])} (blocked)" : person.unread > 0 ? $"{person.name} ({person.unread})" : person.name);
            }
        }

        // Fills the page from the bottom up, newest first
        private void ShowChat()
        {
            PhonePerson person = Link.Find(actor);
            if (person == null)
                return;
            Link.Seen(person);
            seen = Link.Changes;
            float bottom = 470f;
            int left = person.messages.Count;
            for (int i = 0; i < Bubbles; i++)
            {
                (bool mine, string text) = left > 0 ? person.messages[--left] : default;
                bool used = text != null;
                if (used)
                {
                    Show(words[i], text);
                    Vector2 size = words[i].GetPreferredValues(words[i].text, 290f, 0f);
                    size.x = Mathf.Min(size.x, 290f) + 2f;
                    used = bottom - size.y - 20f > 126f;
                    if (used)
                    {
                        Rect area = new Rect(mine ? 420f - size.x - 28f : 20f, bottom - size.y - 20f, size.x + 28f, size.y + 20f);
                        Put(bubbles[i].rectTransform, area);
                        Put(words[i].rectTransform, new Rect(area.x + 14f, area.y + 10f, size.x, size.y));
                        bubbles[i].color = mine ? new Color(0.16f, 0.42f, 0.78f) : gray;
                        bottom = area.y - 8f;
                    }
                    else
                        left = 0;
                }
                bubbles[i].enabled = words[i].enabled = used;
            }
        }

        private static void Put(RectTransform what, Rect area)
        {
            what.sizeDelta = area.size;
            what.anchoredPosition = new Vector2(area.center.x, -area.center.y);
        }
    }

    /// <summary>A call with someone. It rings on both sides and then shows you the way to each other.</summary>
    public sealed class PhoneCaller : PhoneApp
    {
        private TextMeshProUGUI name, state, far, hang;
        private RectTransform arrow;
        private int with, shownSecond;
        private float farAt;

        public override void Build()
        {
            Panel.Box(page, new Rect(70f, 260f, 300f, 300f), new Color(1f, 1f, 1f, 0.12f), 150f);
            arrow = (RectTransform)Part("Arrow");
            Panel.Box(arrow, new Rect(208f, 330f, 24f, 170f), white, 12f);
            Panel.Box(arrow, new Rect(148f, 346f, 90f, 24f), white, 12f, 45f);
            Panel.Box(arrow, new Rect(202f, 346f, 90f, 24f), white, 12f, -45f);
            arrow.pivot = new Vector2(0.5f, 1f - 410f / ToyPhone.Tall);
            arrow.anchoredPosition = new Vector2(Wide * 0.5f, -410f);
            name = Panel.Text(page, new Rect(20f, 90f, 400f, 80f), "", 60f, color: white);
            name.richText = false;
            state = Panel.Text(page, new Rect(20f, 176f, 400f, 50f), "", 32f, color: faint);
            far = Panel.Text(page, new Rect(20f, 580f, 400f, 50f), "", 34f, color: white);
            hang = Panel.Button(page, new Rect(95f, 670f, 250f, 110f), "", () =>
            {
                if (Link.Call == PhoneCall.None)
                    phone.Open(PhoneIcons.People);
                else
                    Link.HangUp();
            }, height: 38f, color: ToyPhone.red);
        }

        public override void Open() => Changed();

        public void Changed()
        {
            if (page == null)
                return;
            if (Link.Call != PhoneCall.None)
                with = Link.CallWith;
            Show(name, PhoneNet.NameOf(with));
            ToyPlayer.StyleText(hang, Link.Call == PhoneCall.None ? "Back" : "Hang Up");
            ToyPlayer.StyleText(state, Link.Call == PhoneCall.None ? "Call ended" : Link.Call == PhoneCall.Calling ? "Calling..." : "");
            shownSecond = -1;
            farAt = 0f;
        }

        public override void Update()
        {
            if (Link.Call == PhoneCall.Talking)
            {
                int second = (int)(Time.unscaledTime - Link.CallSince);
                if (second != shownSecond)
                {
                    shownSecond = second;
                    state.SetText("{0:00}:{1:00}", second / 60, second % 60);
                }
            }
            bool here = Where(with, out Vector3 at) && Link.Call == PhoneCall.Talking;
            Swap(arrow, here);
            if (!here || Time.unscaledTime < farAt)
            {
                if (!here && farAt >= 0f)
                {
                    farAt = -1f;
                    Show(far, "");
                }
                return;
            }
            farAt = Time.unscaledTime + 0.05f;
            float turn = -Bearing(at);
            if (Mathf.Abs(Mathf.DeltaAngle(arrow.localEulerAngles.z, turn)) > 1.5f)
                arrow.localRotation = Quaternion.Euler(0f, 0f, turn);
            float high = at.y - ToyPlayer.Head.y;
            far.SetText(high > 2f ? "{0:0} m away, above you" : high < -2f ? "{0:0} m away, below you" : "{0:0} m away", Vector3.Distance(at, ToyPlayer.Head));
        }
    }

    /// <summary>A photo someone sent you.</summary>
    public sealed class PhoneInbox : PhoneApp
    {
        private Texture2D texture;
        private byte[] file;
        private string from;
        private RawImage image;
        private TextMeshProUGUI label, save;

        public void Take(string from, byte[] file)
        {
            this.from = from;
            this.file = file;
        }

        public override void Build()
        {
            Panel.Box(page, new Rect(20f, 70f, 400f, 533f), Color.black, 4f);
            image = Panel.Picture(page, new Rect(20f, 70f, 400f, 533f), null);
            label = Panel.Text(page, new Rect(20f, 612f, 400f, 44f), "", 30f, color: white);
            label.richText = false;
            save = Panel.Button(page, new Rect(20f, 670f, 194f, 90f), "", Save, height: 34f, color: ToyPhone.green);
            Panel.Button(page, new Rect(226f, 670f, 194f, 90f), "Close", phone.GoHome, height: 34f);
        }

        public override void Open()
        {
            if (texture == null)
                texture = new Texture2D(2, 2, TextureFormat.RGB24, false);
            image.enabled = file != null && texture.LoadImage(file, false);
            image.texture = texture;
            float fit = Mathf.Min(400f / texture.width, 533f / texture.height);
            image.rectTransform.sizeDelta = new Vector2(texture.width, texture.height) * fit;
            Show(label, image.enabled ? $"From {from}" : "Could not open this photo");
            ToyPlayer.StyleText(save, "Save");
        }

        private void Save()
        {
            if (file == null || !image.enabled)
                return;
            byte[] keep = file;
            file = null;
            ToyPlayer.StyleText(save, "Saved");
            Keep(() => keep);
        }

        public static void Keep(Func<byte[]> encode)
        {
            string folder = Path.GetFullPath(ToyPhone.Folder);
            Task.Run(() =>
            {
                Directory.CreateDirectory(folder);
                File.WriteAllBytes(Path.Combine(folder, $"Phone {DateTime.Now:yyyy-MM-dd HH-mm-ss-fff}.jpg"), encode());
            }).ContinueWith(saved =>
            {
                if (saved.IsFaulted)
                    Logs.LogError($"Could not save the phone photo: {saved.Exception?.GetBaseException().Message}");
            });
        }

        public override void Clean()
        {
            if (texture != null)
                Object.Destroy(texture);
        }
    }

    public sealed class PhoneCalculator : PhoneApp
    {
        private static readonly string[] keys = { "C", "+/-", "%", "/", "7", "8", "9", "x", "4", "5", "6", "-", "1", "2", "3", "+", "0", ".", "Del", "=" };

        private TextMeshProUGUI screen, before;
        private string entry = "0";
        private double kept;
        private char sign;
        private bool fresh = true;

        public string Shown => entry;

        public override void Build()
        {
            before = Panel.Text(page, new Rect(24f, 76f, 392f, 44f), "", 30f, TextAlignmentOptions.Right, faint);
            screen = Panel.Text(page, new Rect(24f, 120f, 392f, 110f), "0", 90f, TextAlignmentOptions.Right, white);
            for (int i = 0; i < keys.Length; i++)
            {
                string key = keys[i];
                Color? color = i % 4 == 3 ? PhoneIcons.All[PhoneIcons.Calculator].color : i < 3 ? new Color(0.36f, 0.38f, 0.44f) : gray;
                Panel.Button(page, new Rect(20f + i % 4 * 102f, 254f + i / 4 * 112f, 94f, 104f), key, () =>
                {
                    Press(key);
                    Show(screen, entry);
                    Show(before, sign == 0 ? "" : $"{Write(kept)} {sign}");
                }, height: 44f, color: color);
            }
        }

        private static string Write(double value) =>
            double.IsNaN(value) || double.IsInfinity(value) ? "Error" : Math.Abs(value) >= 1e10 || value != 0d && Math.Abs(value) < 1e-6 ? value.ToString("0.####e0", CultureInfo.InvariantCulture) : value.ToString("0.########", CultureInfo.InvariantCulture);

        private double Entry => double.TryParse(entry, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ? value : 0d;

        public void Press(string key)
        {
            if (entry == "Error")
                (entry, sign, fresh) = ("0", '\0', true);
            switch (key)
            {
                case "C":
                    (entry, kept, sign, fresh) = ("0", 0d, '\0', true);
                    break;
                case "Del":
                    entry = fresh || entry.Length < 2 || entry.Length == 2 && entry[0] == '-' ? "0" : entry.Substring(0, entry.Length - 1);
                    break;
                case "+/-":
                    entry = Write(-Entry);
                    break;
                case "%":
                    entry = Write(Entry / 100d);
                    fresh = true;
                    break;
                case ".":
                    if (fresh)
                        entry = "0";
                    fresh = false;
                    if (!entry.Contains("."))
                        entry += ".";
                    break;
                case "=":
                    if (sign != 0)
                        entry = Write(Work());
                    sign = '\0';
                    fresh = true;
                    break;
                case "/":
                case "x":
                case "-":
                case "+":
                    if (sign != 0 && !fresh)
                        entry = Write(Work());
                    kept = Entry;
                    sign = entry == "Error" ? '\0' : key[0];
                    fresh = true;
                    break;
                default:
                    if (fresh || entry == "0")
                        entry = "";
                    fresh = false;
                    if (entry.Length < 11)
                        entry += key;
                    break;
            }
        }

        private double Work() => sign == '+' ? kept + Entry : sign == '-' ? kept - Entry : sign == 'x' ? kept * Entry : kept / Entry;
    }

    public sealed class PhoneNotes : PhoneApp
    {
        private const int Count = 9;

        private TextMeshProUGUI title, body;
        private PhoneKeyboard keyboard;
        private int note;
        private bool dirty;
        private float saveAt;

        public override void Build()
        {
            Panel.Button(page, new Rect(20f, 62f, 76f, 60f), "<", () => Turn(-1), height: 34f);
            title = Panel.Text(page, new Rect(104f, 62f, 232f, 60f), "", 36f, color: white);
            Panel.Button(page, new Rect(344f, 62f, 76f, 60f), ">", () => Turn(1), height: 34f);
            Panel.Box(page, new Rect(20f, 134f, 400f, 422f), new Color(0.98f, 0.93f, 0.72f), 14f);
            body = Typed(page, new Rect(36f, 146f, 368f, 398f), 30f);
            body.color = new Color(0.2f, 0.17f, 0.1f);
            body.enableAutoSizing = true;
            body.fontSizeMax = 30f;
            body.fontSizeMin = 16f;
            keyboard = new PhoneKeyboard(phone, page, 570f, "Line") { most = 400 };
            keyboard.enter = () =>
            {
                if (keyboard.text.Length < keyboard.most)
                    keyboard.text.Append('\n');
                keyboard.Changed = true;
            };
            Load();
        }

        private string File => $"Note {note + 1}.txt";

        private void Load()
        {
            keyboard.text.Clear();
            string saved = ToyPhone.Stored(File).Replace("\r", "");
            keyboard.text.Append(saved, 0, Math.Min(saved.Length, keyboard.most));
            keyboard.Changed = false;
            Write();
            title.SetText("Note {0} / {1}", note + 1, Count);
        }

        private void Write() => Show(body, keyboard.text + "_");

        private void Turn(int way)
        {
            Save();
            note = (note + way + Count) % Count;
            Load();
        }

        private void Save()
        {
            if (dirty)
                ToyPhone.Store(File, keyboard.text.ToString());
            dirty = false;
        }

        public override void Update()
        {
            keyboard.Update();
            if (keyboard.Changed)
            {
                keyboard.Changed = false;
                dirty = true;
                saveAt = Time.unscaledTime + 2f;
                Write();
            }
            if (dirty && Time.unscaledTime > saveAt)
                Save();
        }

        public override void Close() => Save();

        public override void Clean() => Save();
    }

    public sealed class PhonePaint : PhoneApp
    {
        private static readonly Color32[] colors =
        {
            ToyKit.Rgb(26, 28, 34), ToyKit.Rgb(226, 58, 52), ToyKit.Rgb(240, 138, 44), ToyKit.Rgb(246, 206, 62), ToyKit.Rgb(80, 180, 92), ToyKit.Rgb(54, 122, 226), ToyKit.Rgb(140, 84, 212), ToyKit.Rgb(255, 255, 255)
        };
        private static readonly float[] sizes = { 3f, 7f, 16f };

        private PhoneCanvas canvas;
        private Image ring;
        private int color, size = 1;
        private Vector2? last;
        private TextMeshProUGUI save;

        public override void Build()
        {
            canvas = new PhoneCanvas(PhoneGame.FieldWidth, PhoneGame.FieldHeight);
            canvas.Fill(ToyKit.Rgb(255, 255, 255));
            canvas.Apply();
            canvas.Show(Panel, page, new Rect(20f, 64f, 400f, 560f));
            Panel.Box(page, new Rect(21f, 639f, 48f, 60f), new Color(0.42f, 0.44f, 0.5f), 15f);
            ring = Panel.Box(page, new Rect(0f, 0f, 50f, 62f), white, 16f);
            for (int i = 0; i < colors.Length; i++)
            {
                int choice = i;
                Panel.Button(page, new Rect(23f + i * 50f, 641f, 44f, 56f), "", () => Choose(choice), color: colors[i]);
            }
            Choose(0);
            Panel.Button(page, new Rect(20f, 716f, 194f, 52f), "Brush size", () => size = (size + 1) % sizes.Length, height: 26f);
            save = Panel.Button(page, new Rect(20f, 776f, 194f, 52f), "Save", Save, height: 26f);
            Panel.Button(page, new Rect(226f, 716f, 194f, 112f), "Clear", () =>
            {
                canvas.Fill(ToyKit.Rgb(255, 255, 255));
                canvas.Apply();
            }, height: 30f);
        }

        public override void Open() => ToyPlayer.StyleText(save, "Save");

        private void Choose(int choice)
        {
            color = choice;
            ring.rectTransform.anchoredPosition = new Vector2(45f + choice * 50f, -669f);
        }

        public override void Update()
        {
            if (!phone.Finger(out Vector2 spot, out _) || spot.x < 20f || spot.x > 420f || spot.y < 64f || spot.y > 624f)
            {
                last = null;
                return;
            }
            Vector2 at = new Vector2((spot.x - 20f) * 0.75f, (spot.y - 64f) * 0.75f), from = last ?? at;
            if (last.HasValue && (at - from).sqrMagnitude < 1f)
                return;
            canvas.Line(from.x, from.y, at.x, at.y, sizes[size], colors[color]);
            canvas.Apply();
            last = at;
        }

        private void Save()
        {
            byte[] pixels = canvas.Upright();
            ToyPlayer.StyleText(save, "Saved to Photos");
            PhoneInbox.Keep(() => ImageConversion.EncodeArrayToJPG(pixels, UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_SRGB, PhoneGame.FieldWidth, PhoneGame.FieldHeight, 0, 92));
        }

        public override void Clean() => canvas?.Free();
    }

    /// <summary>The way to everyone who has a phone.</summary>
    public sealed class PhoneFinder : PhoneApp
    {
        private const float Reach = 40f, Radius = 168f;
        private const int Most = 12;

        private readonly RectTransform[] dots = new RectTransform[Most];
        private readonly TextMeshProUGUI[] names = new TextMeshProUGUI[Most];
        private readonly int[] named = new int[Most];
        private TextMeshProUGUI nearest;
        private float at;

        public override void Build()
        {
            Panel.Text(page, new Rect(20f, 64f, 400f, 56f), "Find", 44f, color: white);
            Color line = new Color(0.4f, 0.85f, 0.55f);
            for (int i = 3; i > 0; i--)
            {
                float size = 2f * Radius * i / 3f;
                Panel.Box(page, new Rect(220f - size * 0.5f - 2f, 330f - size * 0.5f - 2f, size + 4f, size + 4f), line * new Color(0.6f, 0.6f, 0.6f), size * 0.5f + 2f);
                Panel.Box(page, new Rect(220f - size * 0.5f, 330f - size * 0.5f, size, size), new Color(0.07f, 0.15f, 0.11f), size * 0.5f);
            }
            Panel.Box(page, new Rect(213f, 316f, 14f, 28f), white, 7f);
            for (int i = 0; i < Most; i++)
            {
                Transform holder = Part("Dot");
                dots[i] = (RectTransform)holder;
                Panel.Box(holder, new Rect(208f, 448f, 24f, 24f), line, 12f);
                names[i] = Panel.Text(holder, new Rect(130f, 474f, 180f, 34f), "", 26f, color: white);
                names[i].richText = false;
                holder.gameObject.SetActive(false);
            }
            nearest = Panel.Text(page, new Rect(20f, 560f, 400f, 180f), "", 30f, color: faint);
            nearest.textWrappingMode = TextWrappingModes.Normal;
            nearest.richText = false;
        }

        public override void Open() => at = 0f;

        public override void Update()
        {
            if (Time.unscaledTime < at)
                return;
            at = Time.unscaledTime + 0.1f;
            int used = 0;
            float close = float.MaxValue;
            PhonePerson closest = null;
            for (int i = 0; i < Link.People.Count && used < Most; i++)
            {
                PhonePerson person = Link.People[i];
                if (!Where(person.actor, out Vector3 there))
                    continue;
                Vector3 way = Vector3.ProjectOnPlane(there - ToyPlayer.Head, Vector3.up);
                float far = way.magnitude, turn = Bearing(there) * Mathf.Deg2Rad, along = Mathf.Sqrt(Mathf.Clamp01(far / Reach)) * (Radius - 14f);
                if (far < close)
                    (close, closest) = (far, person);
                Swap(dots[used], true);
                dots[used].anchoredPosition = new Vector2(220f + Mathf.Sin(turn) * along, -330f + Mathf.Cos(turn) * along);
                if (named[used] != person.actor)
                {
                    named[used] = person.actor;
                    Show(names[used], person.name);
                }
                used++;
            }
            for (int i = used; i < Most; i++)
                Swap(dots[i], false);
            string text = closest == null ? "Shows the way to people in this room who have a phone. Nobody is here yet." : $"{closest.name} is closest\n{close:0} m away";
            if (text != shownText)
                Show(nearest, shownText = text);
        }

        private string shownText;
    }

    public sealed class PhoneWeather : PhoneApp
    {
        private TextMeshProUGUI title, note;
        private Transform sun, moon, rain;
        private Image sky;
        private float at;
        private string shown;

        public override void Build()
        {
            sky = Panel.Box(page, new Rect(20f, 70f, 400f, 460f), white, 30f);
            sun = Part("Sun");
            Panel.Box(sun, new Rect(145f, 130f, 150f, 150f), new Color(1f, 0.86f, 0.35f), 75f);
            moon = Part("Moon");
            Panel.Box(moon, new Rect(145f, 130f, 150f, 150f), new Color(0.92f, 0.93f, 1f), 75f);
            Panel.Box(moon, new Rect(170f, 170f, 34f, 34f), new Color(0.78f, 0.8f, 0.9f), 17f);
            Panel.Box(moon, new Rect(225f, 215f, 26f, 26f), new Color(0.78f, 0.8f, 0.9f), 13f);
            for (int i = 0; i < 9; i++)
                Panel.Box(moon, new Rect(50f + i * 73 % 330, 96f + i * 131 % 250, 7f, 7f), white, 3.5f);
            rain = Part("Rain");
            Panel.Box(rain, new Rect(100f, 220f, 240f, 90f), new Color(0.86f, 0.89f, 0.94f), 45f);
            Panel.Box(rain, new Rect(150f, 170f, 120f, 120f), new Color(0.86f, 0.89f, 0.94f), 60f);
            for (int i = 0; i < 7; i++)
                Panel.Box(rain, new Rect(118f + i * 30f, 326f + i % 2 * 24f, 7f, 30f), new Color(0.6f, 0.8f, 1f), 3.5f, -12f);
            title = Panel.Text(page, new Rect(30f, 400f, 380f, 70f), "", 58f, color: white);
            note = Panel.Text(page, new Rect(30f, 468f, 380f, 44f), "", 30f, color: white);
            Panel.Text(page, new Rect(20f, 560f, 400f, 44f), "The weather in the map around you", 26f, color: faint);
        }

        public override void Open() => at = 0f;

        public override void Update()
        {
            if (Time.unscaledTime < at)
                return;
            at = Time.unscaledTime + 1f;
            string time = ToyPlayer.TimeOfDay(out bool raining), now = time + raining;
            if (now == shown)
                return;
            shown = now;
            bool night = time.IndexOf("night", StringComparison.OrdinalIgnoreCase) >= 0, low = !night && time.Length > 0 && time.IndexOf("day", StringComparison.OrdinalIgnoreCase) < 0;
            Swap(sun, !night);
            Swap(moon, night);
            Swap(rain, raining);
            sky.color = night ? new Color(0.1f, 0.12f, 0.28f) : raining ? new Color(0.38f, 0.46f, 0.56f) : low ? new Color(0.86f, 0.5f, 0.38f) : new Color(0.32f, 0.62f, 0.92f);
            ToyPlayer.StyleText(title, time.Length == 0 ? "Unknown" : CultureInfo.InvariantCulture.TextInfo.ToTitleCase(time));
            ToyPlayer.StyleText(note, raining ? "Raining" : night ? "Clear sky" : "Dry");
        }
    }

    public sealed class PhoneRoom : PhoneApp
    {
        private readonly TextMeshProUGUI[] values = new TextMeshProUGUI[5];
        private readonly string[] shown = new string[5];
        private float at;

        public override void Build()
        {
            Panel.Text(page, new Rect(20f, 64f, 400f, 56f), "Room", 44f, color: white);
            string[] names = { "Code", "Players", "With a phone", "Region", "Ping" };
            for (int i = 0; i < names.Length; i++)
            {
                Panel.Box(page, new Rect(20f, 140f + i * 116f, 400f, 104f), gray, 16f);
                Panel.Text(page, new Rect(40f, 148f + i * 116f, 360f, 34f), names[i], 25f, TextAlignmentOptions.Left, faint);
                values[i] = Panel.Text(page, new Rect(40f, 182f + i * 116f, 360f, 54f), "", 44f, TextAlignmentOptions.Left, white);
                values[i].richText = false;
            }
        }

        public override void Open() => at = 0f;

        public override void Update()
        {
            if (Time.unscaledTime < at)
                return;
            at = Time.unscaledTime + 1f;
            bool inside = ToyPlayer.Room(out string code, out string region, out int people, out int most, out int ping);
            Set(0, inside ? code : "Not in a room");
            Set(1, inside ? most > 0 ? $"{people} of {most}" : people.ToString() : "-");
            Set(2, inside ? (Link.People.Count + 1).ToString() : "-");
            Set(3, inside ? region.ToUpperInvariant() : "-");
            Set(4, inside ? $"{ping} ms" : "-");
        }

        private void Set(int row, string value)
        {
            if (shown[row] != value)
                Show(values[row], shown[row] = value);
        }
    }

    /// <summary>The settings of the menu for the phone, on the phone.</summary>
    public sealed class PhoneSettings : PhoneApp
    {
        private static readonly (string name, string setting, Func<string> value)[] rows =
        {
            ("Size", "Change Phone Scale", () => PhoneLook.Scale * 10 + "%"),
            ("Case", "Change Phone Color", () => PhoneLook.CaseNames[PhoneLook.Case]),
            ("Wallpaper", "Change Phone Wallpaper", () => PhoneLook.WallpaperNames[PhoneLook.Wallpaper]),
            ("Brightness", "Change Phone Brightness", () => Mathf.RoundToInt(PhoneLook.Brightness * 100f) + "%"),
            ("Volume", "Change Phone Volume", () => PhoneLook.Volume <= 0f ? "Off" : Mathf.RoundToInt(PhoneLook.Volume * 100f) + "%"),
            ("Ringtone", "Change Phone Ringtone", () => PhoneLook.RingtoneNames[PhoneLook.Ringtone]),
            ("Comes back", "Change Phone Spot", () => PhoneLook.SpotNames[PhoneLook.Spot])
        };

        private readonly TextMeshProUGUI[] values = new TextMeshProUGUI[rows.Length];

        public override void Build()
        {
            Panel.Text(page, new Rect(20f, 62f, 400f, 52f), "Settings", 42f, color: white);
            for (int i = 0; i < rows.Length; i++)
            {
                int row = i;
                float y = 124f + i * 100f;
                Panel.Box(page, new Rect(104f, y, 232f, 90f), gray, 14f);
                Panel.Text(page, new Rect(112f, y + 6f, 216f, 32f), rows[i].name, 24f, color: faint);
                values[i] = Panel.Text(page, new Rect(112f, y + 38f, 216f, 44f), "", 34f, color: white);
                Panel.Button(page, new Rect(20f, y, 76f, 90f), "<", () => Turn(row, false), height: 40f);
                Panel.Button(page, new Rect(344f, y, 76f, 90f), ">", () => Turn(row, true), height: 40f);
            }
        }

        public override void Open()
        {
            for (int i = 0; i < rows.Length; i++)
                ToyPlayer.StyleText(values[i], rows[i].value());
        }

        private void Turn(int row, bool up)
        {
            ToyPlayer.Cycle(rows[row].setting, up);
            Open();
            if (rows[row].setting == "Change Phone Ringtone")
                phone.Sound($"ring{PhoneLook.Ringtone}");
        }
    }

    /// <summary>A timer and an alarm. They keep going when the phone shows something else.</summary>
    public sealed class PhoneTimer : PhoneApp
    {
        private TextMeshProUGUI left, alarm;
        private float set = 300f, endsAt;
        private int minute = 480, rungDay = -1, shownSecond = -1;
        private bool runs, alarmOn;
        private float checkAt;

        public override void Build()
        {
            Panel.Text(page, new Rect(20f, 62f, 400f, 50f), "Timer", 36f, color: faint);
            left = Panel.Text(page, new Rect(20f, 112f, 400f, 110f), "", 100f, color: white);
            Panel.Button(page, new Rect(20f, 236f, 126f, 72f), "+10 s", () => Add(10f), height: 28f);
            Panel.Button(page, new Rect(157f, 236f, 126f, 72f), "+1 min", () => Add(60f), height: 28f);
            Panel.Button(page, new Rect(294f, 236f, 126f, 72f), "+10 min", () => Add(600f), height: 28f);
            Panel.Button(page, new Rect(20f, 320f, 194f, 80f), "Start / Stop", () =>
            {
                if (runs)
                    set = Mathf.Max(0f, endsAt - Time.realtimeSinceStartup);
                runs = !runs && set > 0f;
                endsAt = Time.realtimeSinceStartup + set;
            }, () => runs, 26f);
            Panel.Button(page, new Rect(226f, 320f, 194f, 80f), "Reset", () => { set = 0f; runs = false; }, height: 26f);

            Panel.Box(page, new Rect(20f, 430f, 400f, 3f), new Color(1f, 1f, 1f, 0.2f), 1f);
            Panel.Text(page, new Rect(20f, 450f, 400f, 50f), "Alarm", 36f, color: faint);
            alarm = Panel.Text(page, new Rect(20f, 500f, 400f, 110f), "", 90f, color: white);
            Panel.Button(page, new Rect(20f, 624f, 97f, 72f), "-1 h", () => Shift(-60), height: 28f);
            Panel.Button(page, new Rect(121f, 624f, 97f, 72f), "+1 h", () => Shift(60), height: 28f);
            Panel.Button(page, new Rect(222f, 624f, 97f, 72f), "-5 min", () => Shift(-5), height: 26f);
            Panel.Button(page, new Rect(323f, 624f, 97f, 72f), "+5 min", () => Shift(5), height: 26f);
            Panel.Button(page, new Rect(20f, 708f, 400f, 80f), "Alarm On / Off", () =>
            {
                alarmOn = !alarmOn;
                rungDay = -1;
                startedAt = DateTime.Now;
            }, () => alarmOn, 30f);
            Shift(0);
        }

        private DateTime startedAt;

        public override void Open() => shownSecond = -1;

        private void Add(float seconds)
        {
            set = Mathf.Min(set + seconds, 35999f);
            endsAt += seconds;
        }

        private void Shift(int minutes)
        {
            minute = (minute + minutes + 1440) % 1440;
            rungDay = -1;
            startedAt = DateTime.Now;
            Show(alarm, DateTime.Today.AddMinutes(minute).ToShortTimeString());
        }

        public override void Update()
        {
            int second = Mathf.CeilToInt(runs ? Mathf.Max(0f, endsAt - Time.realtimeSinceStartup) : set);
            if (second == shownSecond)
                return;
            shownSecond = second;
            if (second >= 3600)
                left.SetText("{0}:{1:00}:{2:00}", second / 3600, second / 60 % 60, second % 60);
            else
                left.SetText("{0:00}:{1:00}", second / 60, second % 60);
        }

        public void Tick()
        {
            if (runs && Time.realtimeSinceStartup >= endsAt)
            {
                runs = false;
                set = 0f;
                phone.Ask("timer", "Timer", "Time is up!", "Stop", null, "+1 min", () => { set = 60f; runs = true; endsAt = Time.realtimeSinceStartup + 60f; }, true);
            }
            if (!alarmOn || Time.unscaledTime < checkAt)
                return;
            checkAt = Time.unscaledTime + 1f;
            DateTime now = DateTime.Now, due = now.Date.AddMinutes(minute);
            if (now.DayOfYear == rungDay || now < due || startedAt >= due || now > due.AddMinutes(5))
                return;
            rungDay = now.DayOfYear;
            phone.Ask("alarm", "Alarm", now.ToShortTimeString(), "Stop", null, "+5 min", () => Shift(5 + (int)(DateTime.Now - due).TotalMinutes), true);
        }
    }
}
