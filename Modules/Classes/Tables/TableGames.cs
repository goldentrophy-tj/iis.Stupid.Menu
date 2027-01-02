/*
 * ii's Stupid Menu  Modules/Classes/Tables/TableGames.cs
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
using iiMenu.Libraries.Audio;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Tables
{
    /// <summary>Tables to play board and card games on. Yours is run by you, the ones of others are run by them.</summary>
    public static class TableGames
    {
        private const string User = "Table Games";
        private static readonly Dictionary<int, GameTable> tables = new Dictionary<int, GameTable>();
        private static bool on;

        public static GameTable Own { get; private set; }

        public static void Enable()
        {
            on = true;
            DigitalRules.Reset();
            DigitalArt.Warm();
            TableNet.Enable();
        }

        public static void Disable()
        {
            on = false;
            TableNet.Disable();
            foreach (GameTable table in tables.Values)
                table.Remove();
            tables.Clear();
            Own?.Remove();
            Own = null;
            if (ToyWorld.Exists)
                TableArt.Free();
            ToyWorld.Drop(User);
        }

        public static void Update()
        {
            if (!on || !ToyPlayer.Ready)
                return;
            ToyWorld.Use(User);
            TableNet.Update();
            if (Own == null)
            {
                ToyKit.Warm("click", "beep");
                Own = new GameTable(TableNet.Me, true);
                Own.Summon();
            }

            // Only the closest table listens to your hands
            GameTable nearest = Own;
            foreach (GameTable table in tables.Values)
                if (table.Away < nearest.Away)
                    nearest = table;
            Own.Update(nearest == Own);
            foreach (GameTable table in tables.Values)
                table.Update(nearest == table);
        }

        public static void Summon()
        {
            ToyPlayer.TurnOn(User);
            Own?.Summon();
        }

        public static void NewRoom()
        {
            foreach (GameTable table in tables.Values)
                table.Remove();
            tables.Clear();
            Own?.NewRoom(TableNet.Me);
        }

        public static void Joined(int user) => Own?.Tell(user);

        public static void Left(int user)
        {
            if (tables.TryGetValue(user, out GameTable table))
            {
                table.Remove();
                tables.Remove(user);
            }
            Own?.Left(user);
        }

        public static void Receive(int sender, BinaryReader reader)
        {
            byte kind = reader.ReadByte();
            if (kind == GameTable.Whole)
            {
                if (!ToyWorld.Exists)
                    return;
                if (!tables.TryGetValue(sender, out GameTable table))
                    tables[sender] = table = new GameTable(sender, false);
                table.Read(reader);
                return;
            }
            int owner = kind == GameTable.Moved ? sender : reader.ReadInt32();
            if (owner == TableNet.Me && Own != null)
                Own.Receive(sender, kind, reader);
            else if (tables.TryGetValue(owner, out GameTable other))
                other.Receive(sender, kind, reader);
        }
    }

    public sealed partial class GameTable
    {
        public const byte Whole = 10, Moved = 11, Asked = 12, Held = 13, Stacked = 14;
        private const byte Sit = 200;
        private const float Rim = 0.56f;

        private sealed class Grip
        {
            public int id = -1, hover = -1;
            public bool pile, trigger, grab, primary, clear = true;
            public Vector3 at;
        }

        // The actor number of who sits there, -1 for nobody, and from -2 down for Bot 1, Bot 2 and so on
        private readonly int[] seats = { -1, -1, -1, -1, -1, -1 };
        private readonly bool mine;
        private int owner;
        private GameObject root;
        private TableView view;
        private ToyPanel panel;
        private TextMeshProUGUI status;
        private readonly TextMeshProUGUI[] labels = new TextMeshProUGUI[12];
        private readonly Action[] presses = new Action[12];
        private readonly bool[] lit = new bool[12];
        private readonly ToyGrab grab = new ToyGrab { smallest = 0.35f, biggest = 4f };
        private readonly Grip[] grips = { new Grip(), new Grip() };
        private readonly Dictionary<int, (int id, Vector3 at, float until)> theirs = new Dictionary<int, (int, Vector3, float)>();
        private readonly Dictionary<int, (float since, int count)> asks = new Dictionary<int, (float, int)>();

        private TableRules truth, shown;
        private int kind = -1, panelSeat = -1, sure = -1;
        private bool playing, locked, changed, dirty = true;
        private int waiting = -1, moves;
        private float idleAt, sendAt, heldAt, sureUntil, scale = 1f;
        private Vector3 place;
        private Quaternion facing = Quaternion.identity;

        public GameTable(int owner, bool mine)
        {
            this.owner = owner;
            this.mine = mine;
            root = new GameObject("iiMenu_Table");
            root.transform.SetParent(ToyWorld.Root, false);
            view = new TableView(root.transform);
            grab.center = Vector3.up * 0.02f;
            grab.half = new Vector3(Rim * 0.8f, 0.03f, Rim * 0.8f);

            panel = new ToyPanel("Panel", root.transform, new Vector2(1000f, 480f), 0.5f);
            Transform page = panel.Page("Page");
            panel.Box(page, new Rect(0f, 0f, 1000f, 480f), corner: 26f);
            status = panel.Text(page, new Rect(30f, 8f, 940f, 92f), "", 40f);
            status.textWrappingMode = TextWrappingModes.Normal;
            status.fontSizeMax = status.fontSize;
            status.fontSizeMin = 18f;
            status.enableAutoSizing = true;
            for (int i = 0; i < 12; i++)
            {
                int button = i;
                labels[i] = panel.Button(page, new Rect(16f + i % 4 * 244f, 106f + i / 4 * 122f, 236f, 114f), "", () => presses[button]?.Invoke(), () => lit[button], 40f);
            }
        }

        public void Remove()
        {
            grab.Release();
            for (int hand = 0; hand < 2; hand++)
                Release(hand);
            if (root != null)
                Object.Destroy(root);
            root = null;
            tower?.Remove();
            tower = null;
            armies = null;
        }

        public float Away => root == null ? float.MaxValue : Vector3.Distance(ToyPlayer.Head, root.transform.position) / Mathf.Max(0.1f, scale);

        public void Summon()
        {
            Vector3 ahead = Vector3.ProjectOnPlane(ToyPlayer.Forward, Vector3.up).normalized;
            if (ahead == Vector3.zero)
                ahead = Vector3.forward;
            scale = Mathf.Clamp(ToyPlayer.Scale, 0.35f, 4f);
            place = ToyPlayer.Head + ahead * (0.8f * scale) + Vector3.down * (0.42f * scale);
            facing = Quaternion.LookRotation(ahead);
            // Whoever calls the table over ends up at their own seat
            int seat = Array.IndexOf(seats, TableNet.Me);
            if (seat >= 0 && shown != null)
                facing *= Quaternion.Inverse(SeatTurn(seat));
            root.transform.SetPositionAndRotation(place, facing);
            root.transform.localScale = Vector3.one * scale;
            locked = false;
            changed = dirty = true;
        }

        #region Seats

        private int SeatCount => shown?.Seats ?? 2;
        private Quaternion SeatTurn(int seat) => Quaternion.Euler(0f, seat * 360f / SeatCount, 0f);
        private int Seat => Array.IndexOf(seats, TableNet.Me, 0, SeatCount);

        /// <summary>The seat you can move for. With nothing hidden and nobody across from you that is both.</summary>
        private int Playing => For(shown, TableNet.Me);

        private int For(TableRules rules, int actor)
        {
            if (rules == null)
                return -1;
            int seat = Array.IndexOf(seats, actor, 0, rules.Seats);
            return seat >= 0 && rules.Open && seats[1 - seat] == -1 && rules.Turn >= 0 ? rules.Turn : seat;
        }

        private int NearestSeat()
        {
            Vector3 head = root.transform.InverseTransformPoint(ToyPlayer.Head);
            float angle = Mathf.Atan2(-head.x, -head.z) * Mathf.Rad2Deg;
            return Mathf.RoundToInt(Mathf.Repeat(angle, 360f) * SeatCount / 360f) % SeatCount;
        }

        private string Name(int seat) => seats[seat] >= 0 ? TableNet.NameOf(seats[seat]) : seats[seat] < -1 ? $"Bot {-1 - seats[seat]}" : $"Seat {seat + 1}";
        private string Fill(string note) => Regex.Replace(note, @"\{([0-5])\}", match => Name(match.Groups[1].Value[0] - '0'));

        public void NewRoom(int me)
        {
            for (int i = 0; i < seats.Length; i++)
                seats[i] = seats[i] == owner ? me : Math.Min(-1, seats[i]);
            owner = me;
            theirs.Clear();
            changed = dirty = true;
        }

        public void Left(int user)
        {
            for (int i = 0; i < seats.Length; i++)
                if (seats[i] == user)
                {
                    seats[i] = -1;
                    changed = dirty = true;
                }
            theirs.Remove(user);
            asks.Remove(user);
        }

        private void Take(int actor, int seat)
        {
            int had = Array.IndexOf(seats, actor);
            if (seat >= SeatCount || seat >= 0 && seats[seat] >= 0)
                return;
            if (had >= 0)
                seats[had] = -1;
            if (seat >= 0)
            {
                seats[seat] = actor;
                if (playing && truth.Betting && !truth.In[seat])
                    truth.Welcome(seat);
            }
            changed = dirty = true;
        }

        private int Bots => seats.Count(actor => actor < -1);
        private int People => seats.Count(actor => actor >= 0);

        /// <summary>Bots sit as far away from you as they can, and around the table in order.</summary>
        private void SeatBots(int bots)
        {
            int from = Mathf.Max(0, Seat);
            for (int i = 0; i < seats.Length; i++)
                seats[i] = Mathf.Max(-1, seats[i]);
            int[] free = Enumerable.Range(0, SeatCount).Select(i => (from + i) % SeatCount).Where(seat => seats[seat] == -1).OrderBy(seat => Mathf.Abs((seat - from + SeatCount) % SeatCount * 2 - SeatCount)).Take(bots).ToArray();
            int bot = -2;
            foreach (int seat in free.OrderBy(seat => (seat - from + SeatCount) % SeatCount))
                seats[seat] = bot--;
            changed = dirty = true;
        }

        #endregion

        #region Running the game

        private void Pick(int game)
        {
            kind = game;
            playing = false;
            truth = TableRules.Make(kind);
            shown = TableRules.Make(kind);
            int bots = Bots;
            for (int i = 0; i < seats.Length; i++)
                seats[i] = i < SeatCount ? Mathf.Max(-1, seats[i]) : -1;
            if (Seat < 0)
            {
                int seat = Enumerable.Range(0, SeatCount).Where(i => seats[i] < 0).DefaultIfEmpty(-1).First();
                if (seat >= 0)
                    seats[seat] = TableNet.Me;
            }
            SeatBots(Mathf.Min(bots, MostBots));
        }

        /// <summary>One seat always stays free for a person.</summary>
        private int MostBots => shown is DeckRules ? 0 : SeatCount - Mathf.Max(1, People);

        private void Begin()
        {
            if (seats.Take(truth.Seats).Count(actor => actor != -1) < truth.Least)
                return;
            for (int i = 0; i < truth.Seats; i++)
                truth.In[i] = seats[i] != -1;
            truth.Pause = 0f;
            truth.Start();
            playing = locked = true;
            waiting = -1;
            Forget();
            changed = true;
        }

        private void Run()
        {
            if (playing && truth.Pause > 0f)
            {
                waiting = -1;
                truth.Pause -= Time.deltaTime;
                if (truth.Pause <= 0f)
                {
                    // Anyone who sat down in the meantime is in for the next round
                    for (int i = 0; i < truth.Seats; i++)
                        if (seats[i] != -1 && !truth.In[i])
                            truth.Welcome(i);
                    truth.Next();
                    changed = true;
                }
            }
            else if (playing && !truth.Over)
                Move();

            if (playing && truth.Tick(Time.unscaledDeltaTime))
                changed = true;

            if (!changed || Time.unscaledTime < sendAt)
                return;
            changed = false;
            sendAt = Time.unscaledTime + 0.1f;
            foreach (int user in TableNet.Users)
                Tell(user);
            Show(Copy());
        }

        // Moves for bots, and for seats somebody left, as long as there is a person to play with
        private void Move()
        {
            bool alone = true;
            int next = -1;
            for (int i = truth.Seats - 1; i >= 0; i--)
            {
                alone &= seats[i] < 0;
                if (seats[i] < 0 && truth.In[i] && (seats[i] < -1 || !truth.Open) && truth.Waiting(i))
                    next = i;
            }
            if (alone)
                next = -1;
            if (next != waiting)
            {
                waiting = next;
                moves = 0;
                Rest();
            }
            if (next < 0 || Time.unscaledTime < idleAt)
                return;

            // Nobody needs this many moves in a row
            if (seats[next] == -1 || moves > 80)
                truth.Idle(next);
            else
                try
                {
                    truth.Think(next);
                    if (truth.Thinking)
                        return;
                }
                catch (Exception e)
                {
                    Logs.LogError($"A table bot could not move: {e}");
                    truth.Idle(next);
                }
            moves++;
            Rest();
            changed = true;
        }

        private void Rest() => idleAt = Time.unscaledTime + (waiting < 0 || seats[waiting] >= -1 ? 1.5f : truth.Betting ? UnityEngine.Random.Range(0.2f, 0.5f) : UnityEngine.Random.Range(0.8f, 1.6f));

        private byte[] Copy()
        {
            if (!playing)
                return null;
            using (MemoryStream stream = new MemoryStream())
            using (BinaryWriter writer = new BinaryWriter(stream))
            {
                truth.Pack(new TablePack(writer), Array.IndexOf(seats, TableNet.Me));
                return stream.ToArray();
            }
        }

        // Even the owner only looks at what their seat may see, so their screen shows the same as everyone's
        private void Show(byte[] state)
        {
            if (state != null)
                using (MemoryStream stream = new MemoryStream(state, false))
                using (BinaryReader reader = new BinaryReader(stream))
                    shown.Pack(new TablePack(reader), Seat);
            Heard();
        }

        private void Heard()
        {
            string note = shown?.Note ?? "";
            if (playing && note != lastNote)
                ToyWorld.Play(shown.Over ? "beep" : "click", root.transform.position, shown.Over ? 0.5f : 0.3f, shown.Over ? 1f : 0.55f, share: SharedSounds.Tables);
            lastNote = note;
            dirty = true;
        }

        private string lastNote;

        public void Tell(int user) => TableNet.Send(user, true, writer =>
        {
            writer.Write(Whole);
            writer.Write(place.x);
            writer.Write(place.y);
            writer.Write(place.z);
            writer.Write(facing.eulerAngles.y);
            writer.Write(scale);
            writer.Write((byte)(kind + 1));
            foreach (int seat in seats)
                writer.Write(seat);
            writer.Write(playing);
            if (playing)
                truth.Pack(new TablePack(writer), Array.IndexOf(seats, user));
        });

        public void Read(BinaryReader reader)
        {
            ReadPlace(reader);
            int game = reader.ReadByte() - 1;
            if (game < -1 || game >= TableRules.Names.Length)
                throw new InvalidDataException("Unknown table game");
            if (game != kind)
            {
                shown = TableRules.Make(game);
                Forget();
            }
            kind = game;
            for (int i = 0; i < seats.Length; i++)
                seats[i] = reader.ReadInt32();
            playing = false;
            bool started = reader.ReadBoolean();
            if (started && shown != null)
            {
                TableRules next = TableRules.Make(kind);
                next.Pack(new TablePack(reader), Seat);
                shown = next;
                playing = true;
            }
            Heard();
        }

        private void ReadPlace(BinaryReader reader)
        {
            Vector3 at = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            float yaw = reader.ReadSingle(), size = reader.ReadSingle();
            if (!(at.sqrMagnitude < 1e10f) || !(Mathf.Abs(yaw) < 1000f) || !(size > 0f))
                throw new InvalidDataException("Bad table position");
            bool first = place == Vector3.zero;
            place = at;
            facing = Quaternion.Euler(0f, yaw, 0f);
            scale = Mathf.Clamp(size, 0.35f, 4f);
            if (!first)
                return;
            root.transform.SetPositionAndRotation(place, facing);
            root.transform.localScale = Vector3.one * scale;
        }

        public void Receive(int sender, byte what, BinaryReader reader)
        {
            if (what == Moved && !mine && sender == owner)
                ReadPlace(reader);
            else if (what == Held && Array.IndexOf(seats, sender) >= 0)
            {
                int id = reader.ReadInt32();
                Vector3 at = new Vector3(Mathf.HalfToFloat(reader.ReadUInt16()), Mathf.HalfToFloat(reader.ReadUInt16()), Mathf.HalfToFloat(reader.ReadUInt16()));
                if (!theirs.TryGetValue(sender, out (int id, Vector3 at, float until) before) || before.id != id || Time.unscaledTime > before.until)
                    dirty = true;
                if (at.sqrMagnitude < 9f)
                    theirs[sender] = (id, at, Time.unscaledTime + 0.4f);
            }
            else if (what == Stacked)
                HearTower(sender, reader);
            else if (what == Asked && mine)
            {
                int action = reader.ReadByte(), a = reader.ReadInt32(), b = reader.ReadInt32();
                (float since, int count) = asks.TryGetValue(sender, out (float, int) before) ? before : (Time.unscaledTime, 0);
                if (Time.unscaledTime > since + 1f)
                    (since, count) = (Time.unscaledTime, 0);
                asks[sender] = (since, count + 1);
                if (count < 20)
                    Do(sender, action, a, b);
            }
        }

        private void Do(int actor, int action, int a, int b)
        {
            if (action == Sit)
            {
                Take(actor, a);
                return;
            }
            if (!playing)
                return;
            int seat = For(truth, actor);
            if (seat < 0 || !truth.In[seat])
                return;
            if (truth is DeckRules && action == 4)
                b = Enumerable.Range(0, truth.Seats).Where(i => seats[i] >= 0).Sum(i => 1 << i);
            if (truth.Act(seat, action, a, b))
                changed = true;
        }

        private void Act(int action, int a = 0, int b = 0)
        {
            if (mine)
            {
                Do(TableNet.Me, action, a, b);
                sendAt = Mathf.Min(sendAt, Time.unscaledTime);
                return;
            }
            TableNet.Send(owner, true, writer =>
            {
                writer.Write(Asked);
                writer.Write(owner);
                writer.Write((byte)action);
                writer.Write(a);
                writer.Write(b);
            });
        }

        #endregion

        #region Hands

        public void Update(bool near)
        {
            if (mine)
            {
                Run();
                Carry();
            }
            else
            {
                float blend = 1f - Mathf.Exp(-12f * Time.deltaTime);
                root.transform.SetPositionAndRotation(Vector3.Lerp(root.transform.position, place, blend), Quaternion.Slerp(root.transform.rotation, facing, blend));
                root.transform.localScale = Vector3.one * Mathf.Lerp(root.transform.localScale.x, scale, blend);
            }

            int side = Seat >= 0 ? Seat : NearestSeat();
            if (side != panelSeat || dirty)
            {
                panelSeat = side;
                panel.root.localPosition = SeatTurn(side) * new Vector3(0f, -0.045f, -0.665f);
                panel.root.localRotation = SeatTurn(side) * Quaternion.Euler(48f, 0f, 0f);
                Redraw();
            }
            if (sure >= 0 && Time.unscaledTime > sureUntil)
            {
                sure = -1;
                dirty = true;
            }

            bool close = near && Away < 2.2f;
            if (close)
                panel.Update(grips[0].id >= 0 ? 0 : grips[1].id >= 0 ? 1 : -1);
            for (int hand = 0; hand < 2; hand++)
                if (close && playing && !(mine && !locked))
                    Reach(hand);
                else
                    Release(hand);

            foreach (KeyValuePair<int, (int id, Vector3 at, float until)> pair in theirs)
                if (Time.unscaledTime < pair.Value.until && pair.Value.id != grips[0].id && pair.Value.id != grips[1].id && view.Find(pair.Value.id) is TableView.Thing thing)
                    thing.transform.localPosition = Vector3.Lerp(thing.transform.localPosition, pair.Value.at, 1f - Mathf.Exp(-12f * Time.deltaTime));
            view.Glide(busy ??= Busy, grips[0].hover, grips[1].hover);
            MoveScreen();
            MoveTower();
            MoveArmies();
            Cast();
        }

        private Func<int, bool> busy;

        private bool Busy(int id)
        {
            if (id == grips[0].id || id == grips[1].id)
                return true;
            foreach ((int held, Vector3 _, float until) in theirs.Values)
                if (held == id && Time.unscaledTime < until)
                    return true;
            return false;
        }

        private void Carry()
        {
            bool was = grab.Hand >= 0;
            grab.Update(root.transform, !locked);
            if (grab.Hand < 0)
            {
                if (was)
                    changed = true;
                return;
            }
            Vector3 ahead = Vector3.ProjectOnPlane(root.transform.forward, Vector3.up);
            if (ahead.sqrMagnitude > 0.01f)
                facing = Quaternion.LookRotation(ahead);
            place = root.transform.position;
            scale = root.transform.localScale.x;
            root.transform.rotation = facing;
            if (Time.unscaledTime < heldAt)
                return;
            heldAt = Time.unscaledTime + 0.1f;
            TableNet.Send(-1, false, writer =>
            {
                writer.Write(Moved);
                writer.Write(place.x);
                writer.Write(place.y);
                writer.Write(place.z);
                writer.Write(facing.eulerAngles.y);
                writer.Write(scale);
            });
        }

        private void Reach(int hand)
        {
            Grip grip = grips[hand];
            bool left = hand == 0, trigger = ToyPlayer.Trigger(left), grabbing = ToyPlayer.Grip(left), primary = ToyPlayer.Primary(left);
            Vector3 finger = root.transform.InverseTransformPoint(ToyPlayer.Finger(left));
            bool pressed = trigger && !grip.trigger, squeezed = grabbing && !grip.grab, turned = primary && !grip.primary;
            grip.trigger = trigger;
            grip.grab = grabbing;
            grip.primary = primary;

            if (grip.id < 0)
            {
                TableView.Thing near = ToyGrab.Busy[hand] || panel.Touch(hand, out _, out _) ? null : view.Nearest(finger);
                if (near != null && near.id == grips[1 - hand].id)
                    near = null;
                int hover = near?.id ?? -1;
                if (hover >= 0 && hover != grip.hover)
                    ToyPlayer.Vibrate(left, 0.2f, 0.02f);
                grip.hover = hover;
                if (near != null && (pressed || squeezed))
                {
                    grip.id = near.id;
                    grip.pile = !pressed;
                    grip.at = near.transform.localPosition - finger;
                    ToyGrab.Busy[hand] = true;
                    ToyPlayer.Vibrate(left, 0.6f, 0.04f);
                    dirty = true;
                }
                else if (near != null && turned)
                    Turn(near.id, false);

                // One touch is one press, no matter how far the finger slides
                bool touching = view.Touched(finger, grip.clear ? 0f : 0.015f, out int spot);
                if (touching && grip.clear && near == null)
                {
                    ToyPlayer.Vibrate(left, 0.7f, 0.04f);
                    Tap(spot);
                }
                grip.clear = !touching;
                return;
            }

            TableView.Thing held = view.Find(grip.id);
            if (held == null || !held.take)
            {
                Release(hand);
                return;
            }
            if (turned)
                Turn(grip.id, grip.pile);
            if (grip.pile ? grabbing : trigger)
            {
                grip.at = Vector3.Lerp(grip.at, Vector3.zero, 1f - Mathf.Exp(-10f * Time.deltaTime));
                Vector3 at = finger + grip.at;
                held.transform.localPosition = at;
                foreach (int other in Follow(grip))
                    if (view.Find(other) is TableView.Thing with && other != grip.id)
                    {
                        with.transform.localPosition = at + (with.place - held.place);
                        with.waitUntil = Time.unscaledTime + 0.35f;
                    }
                if (Shares && Time.unscaledTime > heldAt)
                {
                    heldAt = Time.unscaledTime + 0.1f;
                    TableNet.Send(-1, false, writer =>
                    {
                        writer.Write(Held);
                        writer.Write(owner);
                        writer.Write(grip.id);
                        writer.Write(Mathf.FloatToHalf(at.x));
                        writer.Write(Mathf.FloatToHalf(at.y));
                        writer.Write(Mathf.FloatToHalf(at.z));
                    });
                }
                return;
            }

            int id = grip.id;
            bool pile = grip.pile;
            // Stays where it was let go until the answer is back
            held.waitUntil = Time.unscaledTime + 0.35f;
            Vector3 drop = held.transform.localPosition;
            int under = view.Under(drop);
            Release(hand);
            Drop(id, pile, drop, under);
        }

        private void Release(int hand)
        {
            Grip grip = grips[hand];
            grip.hover = -1;
            if (grip.id < 0)
                return;
            grip.id = -1;
            ToyGrab.Busy[hand] = false;
            dirty = true;
        }

        #endregion

        #region Panel

        private void Button(int spot, string text, Action press, bool on = false)
        {
            presses[spot] = press;
            lit[spot] = on;
            labels[spot].transform.parent.gameObject.SetActive(true);
            ToyPlayer.StyleText(labels[spot], text);
        }

        private void Careful(int spot, string text, Action press)
        {
            if (!playing || shown.Over || sure == spot)
                Button(spot, sure == spot ? "Sure?" : text, () => { sure = -1; dirty = true; press(); }, sure == spot);
            else
                Button(spot, text, () => { sure = spot; sureUntil = Time.unscaledTime + 3f; dirty = true; });
        }

        private void Redraw()
        {
            dirty = false;
            for (int i = 0; i < presses.Length; i++)
            {
                presses[i] = null;
                lit[i] = false;
            }

            view.Begin();
            view.Put(1000000, "table", Vector3.zero);
            string text;
            if (kind < 0)
                text = Picker();
            else
            {
                int seated = seats.Take(SeatCount).Count(actor => actor != -1);
                text = playing ? Fill(shown.Note) : $"{TableRules.Names[kind]}: {seated} of {SeatCount} seats taken" + (seated < shown.Least ? $", needs {shown.Least}" : "");
                int seat = Seat, near = NearestSeat();
                if (playing)
                {
                    text = Draw(text) ?? text;
                    if (seat >= 0 && shown.In[seat] && Extra(seat).Length > 0)
                        text += "\nYou: " + Extra(seat).Trim().Replace("\n", ", ");
                }
                else if (mine)
                {
                    Button(0, "Start", Begin, seated >= shown.Least);
                    int bots = Bots, most = MostBots;
                    if (most > 0 && (bots > 0 || People - (seat >= 0 ? 1 : 0) == 0))
                        Button(1, $"Bots: {bots}", () => SeatBots(bots < most ? bots + 1 : 0), bots > 0);
                }

                if (seat >= 0)
                    Careful(8, "Stand Up", () => Act(Sit, -1));
                else if (seats[near] < 0)
                    Button(8, "Sit Here", () => Act(Sit, NearestSeat()), true);
                if (mine)
                {
                    LockButton(9);
                    if (playing)
                        Careful(10, "New Game", Begin);
                    Careful(11, "Games", () => { kind = -1; playing = false; shown = truth = null; changed = dirty = true; });
                }
                for (int i = 0; i < SeatCount; i++)
                    if (i != seat && (seats[i] != -1 || playing && shown.In[i] && !(shown is DeckRules)))
                        view.Label(SeatTurn(i) * new Vector3(0f, shown is ConnectRules ? 0.4f : 0.2f, -Rim), Name(i) + (playing ? Extra(i) : ""), 0.28f, playing && shown.Waiting(i) ? new Color(1f, 0.9f, 0.35f) : Color.white);
            }
            if (mine && playing && !locked)
                text = "Lock the table to play. Hold grip to move it, use both hands to resize it.";
            view.End();
            // A finger that is already resting on something has to leave it before it can press again
            grips[0].clear = grips[1].clear = false;
            ToyPlayer.StyleText(status, text);
            for (int i = 0; i < presses.Length; i++)
                if (presses[i] == null)
                    labels[i].transform.parent.gameObject.SetActive(false);
        }

        private void LockButton(int spot) => Button(spot, locked ? "Locked" : "Lock", () => { locked = !locked; dirty = true; }, locked);

        #endregion
    }
}
