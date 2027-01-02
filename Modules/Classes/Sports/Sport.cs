/*
 * ii's Stupid Menu  Modules/Classes/Sports/Sport.cs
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
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using static iiMenu.Frontend.Settings;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Sports
{
    /// <summary>One mod with something to play on that stands in the map. Yours is run by you, the ones of others are run by them.</summary>
    public sealed class Sport
    {
        public const byte Whole = 10, Gone = 11, Asked = 12, Live = 13;

        public static readonly Sport Bowling = new Sport(0, "Bowling", (sport, owner) => new BowlingLane(sport, owner));
        public static readonly Sport Darts = new Sport(1, "Darts", (sport, owner) => new DartBoard(sport, owner));
        public static readonly Sport Golf = new Sport(2, "Mini Golf", (sport, owner) => new GolfGreen(sport, owner));
        public static readonly Sport[] All = { Bowling, Darts, Golf };

        public readonly byte id;
        public readonly string name;
        private readonly Func<Sport, int, SportSpot> make;
        private readonly Dictionary<int, SportSpot> others = new Dictionary<int, SportSpot>();
        private bool on;

        public SportSpot Own { get; private set; }

        private Sport(byte id, string name, Func<Sport, int, SportSpot> make) => (this.id, this.name, this.make) = (id, name, make);

        public void Enable()
        {
            on = true;
            SportsNet.Use(name);
        }

        public void Disable()
        {
            on = false;
            SportsNet.Send(-1, Gone, true, writer => writer.Write(id));
            SportsNet.Drop(name);
            foreach (SportSpot spot in others.Values)
                spot.Remove();
            others.Clear();
            Own?.Remove();
            Own = null;
            ToyWorld.Drop(name);
        }

        public void Update()
        {
            if (!on || !ToyPlayer.Ready)
                return;
            ToyWorld.Use(name);
            SportsNet.Update();
            if (Own == null)
            {
                Own = make(this, SportsNet.Me);
                Own.Mine = true;
                Own.Summon();
            }

            // Only the closest one listens to your hands
            SportSpot nearest = Own;
            foreach (SportSpot spot in others.Values)
                if (spot.Away < nearest.Away)
                    nearest = spot;
            Own.Update(nearest == Own);
            foreach (SportSpot spot in others.Values)
                spot.Update(nearest == spot);
        }

        public void Bring()
        {
            ToyPlayer.TurnOn(name);
            Own?.Summon();
        }

        public void NewRoom()
        {
            foreach (SportSpot spot in others.Values)
                spot.Remove();
            others.Clear();
            Own?.NewRoom(SportsNet.Me);
        }

        public void Joined(int user)
        {
            if (on)
                Own?.Tell(user);
        }

        public void Left(int user)
        {
            if (others.TryGetValue(user, out SportSpot spot))
            {
                spot.Remove();
                others.Remove(user);
            }
            Own?.Left(user);
        }

        public static void Receive(int sender, byte kind, BinaryReader reader)
        {
            int id = reader.ReadByte();
            if (id >= All.Length || !All[id].on || !ToyWorld.Exists)
                return;
            Sport sport = All[id];
            switch (kind)
            {
                case Whole:
                    if (!sport.others.TryGetValue(sender, out SportSpot spot))
                        sport.others[sender] = spot = sport.make(sport, sender);
                    spot.Read(reader);
                    return;
                case Gone:
                    sport.Left(sender);
                    return;
                case Asked:
                    sport.Own?.Hear(sender, reader.ReadByte(), reader);
                    return;
                case Live:
                    int owner = reader.ReadInt32();
                    SportSpot played = owner == SportsNet.Me ? sport.Own : sport.others.TryGetValue(owner, out SportSpot other) ? other : null;
                    if (played != null && played.MayPlay(sender))
                        played.Watch(reader);
                    return;
            }
        }

        #region Desktop

        public static bool Desktop => !XRSettings.isDeviceActive && Mouse.current != null && TPC != null;
        public static Ray MouseRay => TPC.ScreenPointToRay(Mouse.current.position.ReadValue());

        private static float charge;
        private static bool pressed, blocked;

        /// <summary>Holding the left mouse button winds up, letting go is true once. strength goes from 0 to 1.</summary>
        public static bool Wind(out float strength)
        {
            bool held = Mouse.current.leftButton.isPressed;
            // A click on a button is not a throw, and neither is the rest of it
            blocked = held && (blocked || menu != null || ToyPanel.clickedFrame >= Time.frameCount - 1);
            strength = Mathf.Clamp01(charge);
            if (held && !blocked)
            {
                charge = pressed ? charge + Time.deltaTime / 1.2f : 0f;
                pressed = true;
                return false;
            }
            bool go = pressed && !blocked && charge > 0.05f;
            pressed = false;
            charge = 0f;
            return go;
        }

        #endregion
    }

    public abstract class SportSpot
    {
        public const byte Play = 1, Start = 2, Skip = 3, Quit = 4;
        private const int MostPlayers = 6;

        protected readonly Sport sport;
        protected GameObject root;
        protected ToyPanel panel;
        protected bool changed = true, dirty = true;
        public bool Mine;
        protected int owner;
        protected readonly List<int> players = new List<int>();
        protected int turn;
        private readonly Dictionary<int, (float since, int count)> asks = new Dictionary<int, (float, int)>();
        private Vector3 place;
        private float yaw, sendAt;
        private bool clicked;
        protected float scale = 1f;

        protected SportSpot(Sport sport, int owner)
        {
            this.sport = sport;
            this.owner = owner;
            root = new GameObject("iiMenu_" + sport.name);
            root.transform.SetParent(ToyWorld.Root, false);
        }

        /// <summary>Whoever may play now, or -1 when anybody can start.</summary>
        public int Current => players.Count == 0 ? SportsNet.Me : players[turn % players.Count];
        public bool MayPlay(int actor) => players.Count == 0 || Current == actor || CanJoin && players.Count < MostPlayers && !players.Contains(actor);
        protected bool MyTurn => MayPlay(SportsNet.Me);
        protected abstract bool CanJoin { get; }
        protected string Name(int player) => players[player] == SportsNet.Me ? "You" : SportsNet.NameOf(players[player]);
        public virtual float Away => root == null ? float.MaxValue : Vector3.Distance(ToyPlayer.Head, root.transform.position);

        public virtual void Remove()
        {
            if (root != null)
                Object.Destroy(root);
            root = null;
        }

        public void Summon()
        {
            PlaceAhead(out Vector3 at, out Vector3 forward);
            scale = Mathf.Clamp(ToyPlayer.Scale, 0.2f, 6f);
            Put(at, Quaternion.LookRotation(forward).eulerAngles.y);
            changed = true;
        }

        protected virtual void PlaceAhead(out Vector3 at, out Vector3 forward) => at = ToyProp.Ahead(0f, 1f, out forward);

        private void Put(Vector3 at, float turn)
        {
            place = at;
            yaw = turn;
            root.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, turn, 0f));
            root.transform.localScale = Vector3.one * scale;
        }

        public void NewRoom(int me)
        {
            owner = me;
            players.Clear();
            turn = 0;
            Restart();
            changed = dirty = true;
        }

        public void Left(int user)
        {
            asks.Remove(user);
            int at = players.IndexOf(user);
            if (at < 0 || !Mine)
                return;
            players.RemoveAt(at);
            bool playing = at == turn;
            if (at < turn)
                turn--;
            else if (turn >= players.Count)
                turn = 0;
            Dropped(at, playing);
            if (players.Count == 0)
                Restart();
            changed = dirty = true;
        }

        /// <summary>Back to nothing played.</summary>
        protected abstract void Restart();
        /// <summary>player left and turn already says who is next. playing is true when it was their turn.</summary>
        protected abstract void Dropped(int player, bool playing);
        /// <summary>Somebody played. Only the owner hears it, and only from whoever has the turn.</summary>
        protected abstract bool Played(int player, BinaryReader reader);
        protected abstract void Added();
        protected virtual void Skipped() => turn = (turn + 1) % players.Count;
        protected abstract void Pack(BinaryWriter writer);
        protected abstract void Unpack(BinaryReader reader);
        public abstract void Watch(BinaryReader reader);
        protected abstract void Frame(bool near);
        protected abstract void Draw();

        public void Tell(int user) => SportsNet.Send(user, Sport.Whole, true, writer =>
        {
            writer.Write(sport.id);
            writer.Write(place.x);
            writer.Write(place.y);
            writer.Write(place.z);
            writer.Write(yaw);
            writer.Write(scale);
            writer.Write((byte)players.Count);
            foreach (int player in players)
                writer.Write(player);
            writer.Write((byte)turn);
            Pack(writer);
        });

        protected static float Number(BinaryReader reader, float most)
        {
            float value = reader.ReadSingle();
            if (!(Mathf.Abs(value) <= most))
                throw new InvalidDataException("Bad number in a sports packet");
            return value;
        }

        protected static Vector3 Vector(BinaryReader reader, float most) => new Vector3(Number(reader, most), Number(reader, most), Number(reader, most));

        protected static void Write(BinaryWriter writer, Vector3 value)
        {
            writer.Write(value.x);
            writer.Write(value.y);
            writer.Write(value.z);
        }

        public void Read(BinaryReader reader)
        {
            Vector3 at = Vector(reader, 50000f);
            float turned = Number(reader, 1000f), size = Mathf.Clamp(Number(reader, 100f), 0.2f, 6f);
            int count = reader.ReadByte();
            if (count > MostPlayers)
                throw new InvalidDataException("Too many players");
            players.Clear();
            for (int i = 0; i < count; i++)
                players.Add(reader.ReadInt32());
            turn = count == 0 ? 0 : reader.ReadByte() % count;
            if (count == 0)
                reader.ReadByte();
            scale = size;
            Put(at, turned);
            Unpack(reader);
            dirty = true;
        }

        /// <summary>Asks the owner for something, or does it when that is you.</summary>
        protected void Ask(byte what, Action<BinaryWriter> write = null)
        {
            if (!Mine)
            {
                SportsNet.Send(owner, Sport.Asked, true, writer =>
                {
                    writer.Write(sport.id);
                    writer.Write(what);
                    write?.Invoke(writer);
                });
                return;
            }
            using (MemoryStream stream = new MemoryStream())
            using (BinaryWriter writer = new BinaryWriter(stream))
            using (BinaryReader reader = new BinaryReader(stream))
            {
                write?.Invoke(writer);
                stream.Position = 0;
                Hear(SportsNet.Me, what, reader);
            }
        }

        public void Hear(int sender, byte what, BinaryReader reader)
        {
            (float since, int count) = asks.TryGetValue(sender, out (float, int) before) ? before : (Time.unscaledTime, 0);
            if (Time.unscaledTime > since + 1f)
                (since, count) = (Time.unscaledTime, 0);
            asks[sender] = (since, count + 1);
            if (count > 10)
                return;

            if (what == Quit)
                Left(sender);
            else if (sender == SportsNet.Me && what == Start)
            {
                turn = 0;
                Restart();
            }
            else if (sender == SportsNet.Me && what == Skip && players.Count > 0)
                Skipped();
            else if (what == Play)
            {
                int player = players.IndexOf(sender);
                if (player < 0)
                {
                    if (!CanJoin || players.Count >= MostPlayers)
                        return;
                    // Whoever is new gets a place of their own in the order
                    player = players.Count;
                    players.Add(sender);
                    Added();
                    turn = player;
                }
                if (player != turn || !Played(player, reader))
                    return;
            }
            else
                return;
            changed = dirty = true;
        }

        protected void SendLive(Action<BinaryWriter> write) => SportsNet.Send(-1, Sport.Live, false, writer =>
        {
            writer.Write(sport.id);
            writer.Write(owner);
            write(writer);
        });

        public void Update(bool near)
        {
            if (root == null)
                return;
            if (Mine && changed && Time.unscaledTime > sendAt)
            {
                changed = false;
                sendAt = Time.unscaledTime + 0.2f;
                Tell(-1);
            }
            if (dirty)
            {
                dirty = false;
                Draw();
            }
            Frame(near);
            if (panel == null || !panel.root.gameObject.activeInHierarchy)
                return;
            if (near && (ToyPlayer.Head - panel.root.position).sqrMagnitude < 25f * scale * scale)
            {
                panel.Update();
                bool click = Sport.Desktop && Mouse.current.leftButton.isPressed;
                if (click && !clicked && menu == null)
                    panel.Click(Sport.MouseRay);
                clicked = click;
            }
            else
                panel.Refresh();
        }

        protected static MeshRenderer Part(string name, Transform parent, Mesh mesh, Material material)
        {
            GameObject made = new GameObject(name);
            made.transform.SetParent(parent, false);
            made.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = made.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }
    }
}
