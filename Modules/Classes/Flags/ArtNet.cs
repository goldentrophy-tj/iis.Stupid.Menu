/*
 * ii's Stupid Menu  Modules/Classes/Flags/ArtNet.cs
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

using ExitGames.Client.Photon;
using iiMenu.Core;
using iiMenu.Libraries.Networking;
using iiMenu.Modules.Classes.Toys;
using Photon.Pun;
using Photon.Realtime;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Hashtable = ExitGames.Client.Photon.Hashtable;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Flags
{
    /// <summary>Shares your drawing as one text in your player properties, so people who join later have it too. Where a property is not wanted the same text goes to the room as an event.</summary>
    public static class ArtNet
    {
        public const string PropertyKey = "iiFlag";
        private const string Command = "flagart", Ask = "?";
        private const float SendInterval = 3f, SettleTime = 2f, ReadInterval = 2f;
        private const int MostLooks = 24, MostPackets = 6;

        /// <summary>What someone else has drawn.</summary>
        public sealed class Look
        {
            public string text;
            public FlagArt art;
            public int mode;
            public float readAt;
            private FlagKind kind;

            public FlagKind Kind
            {
                get
                {
                    if (kind == null && art != null)
                        ArtStore.Paint(kind = new FlagKind { code = ArtStore.Drawn.code }, art);
                    return kind;
                }
            }

            public void Free()
            {
                if (kind?.picture != null)
                    Object.Destroy(kind.picture);
                kind = null;
            }
        }

        private static readonly HashSet<string> uses = new HashSet<string>();
        private static readonly Dictionary<int, Look> looks = new Dictionary<int, Look>();
        private static readonly Dictionary<int, string> told = new Dictionary<int, string>();
        private static readonly Dictionary<int, (float since, int count)> counts = new Dictionary<int, (float, int)>();
        private static readonly Dictionary<int, float> answered = new Dictionary<int, float>();
        private static string room, text, announced;
        private static int textMode, textVersion, frame;
        private static float syncAt, scanAt, setAt, tellAt;
        private static bool placed, hidden, wasFriendsOnly;

        public static bool NoProperty;
        public static bool Hidden
        {
            set
            {
                hidden = value;
                if (value)
                    ForgetAll();
            }
        }

        private static bool InRoom => ManagerRegistry.NetworkSystem.InRoom && PhotonNetwork.InRoom;
        private static bool ByProperty => !NoProperty && !FlagNet.FriendsOnly && !Patches.Netcode.PropertyOverrides.enabled;

        public static IReadOnlyDictionary<int, Look> Looks => looks;
        public static FlagKind KindOf(int actor) => looks.TryGetValue(actor, out Look look) && (look.mode & FlagArt.AsFlag) != 0 ? look.Kind : null;

        public static void Use(string user)
        {
            if (!uses.Add(user) || uses.Count > 1)
                return;
            room = null;
            ManagerRegistry.NetworkingClient.EventReceived += Receive;
        }

        public static void Drop(string user)
        {
            if (!uses.Remove(user) || uses.Count > 0)
                return;
            ManagerRegistry.NetworkingClient.EventReceived -= Receive;
            if (placed)
                Place(null);
            Announce(null);
            ForgetAll();
            told.Clear();
            text = null;
            textMode = 0;
            ArtStore.Free();
        }

        private static int Mode()
        {
            bool flag = false;
            foreach (PoleFlag one in FlagMod.Own)
                flag |= one.kind == ArtStore.Drawn;
            return (flag ? FlagArt.AsFlag : 0) | (CapeMod.Wearing ? FlagArt.AsCape : 0);
        }

        /// <summary>Flags and capes both call this, and it runs once.</summary>
        public static void Update()
        {
            if (frame == Time.frameCount)
                return;
            frame = Time.frameCount;
            string now = InRoom ? PhotonNetwork.CurrentRoom.Name : "";
            if (now != room)
            {
                room = now;
                ForgetAll();
                told.Clear();
                counts.Clear();
                answered.Clear();
                announced = null;
                wasFriendsOnly = FlagNet.FriendsOnly;
                if (InRoom && ToyNet.Enabled)
                    Raise(Ask, null);
            }
            if (!InRoom)
                return;
            if (Time.unscaledTime > syncAt)
            {
                syncAt = Time.unscaledTime + 0.25f;
                Sync();
            }
            if (Time.unscaledTime > scanAt)
            {
                scanAt = Time.unscaledTime + 0.5f;
                Scan();
            }
        }

        #region Yours

        private static void Sync()
        {
            int mode = Mode();
            if (mode == 0)
                text = null;
            else if (text == null || mode != textMode || ArtStore.Version != textVersion && Time.unscaledTime > ArtStore.ChangedAt + SettleTime)
            {
                text = ArtStore.Mine.Encode(mode, out _);
                textVersion = ArtStore.Version;
            }
            textMode = mode;

            string share = ToyNet.Enabled ? text : null, property = ByProperty ? share : null, said = ByProperty ? null : share;
            PhotonNetwork.LocalPlayer.CustomProperties.TryGetValue(PropertyKey, out object current);
            if (!Equals(current, property) && Time.unscaledTime > setAt)
                Place(property);

            if (wasFriendsOnly != FlagNet.FriendsOnly)
            {
                // Everyone who was told before has to forget it first
                if (announced != null)
                    Raise("", new RaiseEventOptions { Receivers = ReceiverGroup.Others });
                announced = null;
                wasFriendsOnly = FlagNet.FriendsOnly;
            }
            if (said != announced && Time.unscaledTime > tellAt)
                Announce(said);
        }

        private static void Place(string value)
        {
            setAt = Time.unscaledTime + SendInterval;
            placed = value != null;
            PhotonNetwork.LocalPlayer.SetCustomProperties(new Hashtable { { PropertyKey, value } });
        }

        private static void Announce(string value)
        {
            if (value == announced)
                return;
            tellAt = Time.unscaledTime + SendInterval;
            announced = value;
            if (InRoom)
                Raise(value ?? "", null);
        }

        private static void Raise(string value, RaiseEventOptions options)
        {
            if (options == null)
                options = FlagNet.FriendsOnly ? new RaiseEventOptions { TargetActors = Friends.GetAllNetworkActorNumbers() } : new RaiseEventOptions { Receivers = ReceiverGroup.Others };
            if (options.TargetActors == null || options.TargetActors.Length > 0)
                PhotonNetwork.RaiseEvent(Friends.FriendByte, new object[] { Command, value }, options, SendOptions.SendReliable);
        }

        #endregion

        #region Others

        private static void Receive(EventData data)
        {
            if (data.Code != Friends.FriendByte || !InRoom || room != PhotonNetwork.CurrentRoom.Name || !ToyNet.Enabled || !(data.CustomData is object[] args) || args.Length < 2 || !(args[0] is string command) || command != Command || !(args[1] is string value))
                return;
            int sender = data.Sender;
            if (value.Length > FlagArt.Longest || sender == PhotonNetwork.LocalPlayer.ActorNumber || PhotonNetwork.CurrentRoom.GetPlayer(sender) == null || !FlagNet.Allowed(sender))
                return;
            (float since, int count) = counts.TryGetValue(sender, out (float, int) before) ? before : (Time.unscaledTime, 0);
            if (Time.unscaledTime > since + SendInterval)
                (since, count) = (Time.unscaledTime, 0);
            counts[sender] = (since, count + 1);
            if (count >= MostPackets)
                return;

            if (value == Ask)
            {
                if (announced == null || answered.TryGetValue(sender, out float last) && Time.unscaledTime < last + SendInterval)
                    return;
                answered[sender] = Time.unscaledTime;
                Raise(announced, new RaiseEventOptions { TargetActors = new[] { sender } });
            }
            else if (value.Length == 0)
                told.Remove(sender);
            else
                told[sender] = value;
        }

        private static string TextOf(Player player)
        {
            if (player.CustomProperties != null && player.CustomProperties.TryGetValue(PropertyKey, out object value) && value is string property && property.Length <= FlagArt.Longest)
                return property;
            return told.TryGetValue(player.ActorNumber, out string said) ? said : null;
        }

        private static void Scan()
        {
            foreach (int actor in looks.Keys.ToArray())
                if (PhotonNetwork.CurrentRoom.GetPlayer(actor) == null)
                    Forget(actor);
            foreach (int actor in told.Keys.ToArray())
                if (PhotonNetwork.CurrentRoom.GetPlayer(actor) == null)
                    told.Remove(actor);

            int read = 0;
            foreach (Player player in PhotonNetwork.PlayerListOthers)
            {
                int actor = player.ActorNumber;
                string now = hidden || !ToyNet.Enabled || !FlagNet.Allowed(actor) ? null : TextOf(player);
                looks.TryGetValue(actor, out Look look);
                if (now == null)
                {
                    if (look != null)
                        Forget(actor);
                    continue;
                }
                if (look != null ? look.text == now || Time.unscaledTime < look.readAt + ReadInterval : looks.Count >= MostLooks)
                    continue;
                if (read++ == 3)
                    return;
                Look next = new Look { text = now, readAt = Time.unscaledTime };
                FlagArt.Decode(now, out next.art, out next.mode);
                looks[actor] = next;
                FlagMod.RedrawTheirs(actor);
                look?.Free();
            }
        }

        private static void Forget(int actor)
        {
            if (!looks.TryGetValue(actor, out Look look))
                return;
            looks.Remove(actor);
            FlagMod.RedrawTheirs(actor);
            CapeMod.Left(actor);
            look.Free();
        }

        private static void ForgetAll()
        {
            foreach (int actor in looks.Keys.ToArray())
                Forget(actor);
        }

        #endregion
    }
}
