/*
 * ii's Stupid Menu  Modules/Classes/Making/Making.cs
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

using iiMenu.Modules.Classes.Phone;
using iiMenu.Modules.Classes.Toys;
using ExitGames.Client.Photon;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Interface;
using iiMenu.Libraries.Networking;
using iiMenu.Patches.Safety.AntiBan;
using Photon.Pun;
using Photon.Realtime;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using Valve.Newtonsoft.Json;
using static iiMenu.Frontend.Settings;
using TextMeshPro = TMPro.TextMeshPro;
using UI = iiMenu.Frontend.UI;

namespace iiMenu.Modules.Classes.Making
{
    /// <summary>One of the making mods, as far as other people are concerned.</summary>
    public interface IMaker
    {
        bool On { get; }
        bool HasOthers { get; }
        bool HasFrom(int actor);
        /// <summary>Sends everything you have to someone who just came. It replaces what they had from you.</summary>
        void Tell(int actor);
        void Forget(int actor);
        void Hear(int actor, MakeKind kind, BinaryReader reader);
        void Show();
        void NewRoom();
    }

    /// <summary>What the making mods share: who sees them, colors, text, places and how you point at things.</summary>
    public static class Making
    {
        private const string Command = "making", User = "Making";

        public static readonly string[] ColorNames = { "White", "Light Gray", "Gray", "Black", "Red", "Orange", "Yellow", "Lime", "Green", "Cyan", "Blue", "Navy", "Purple", "Magenta", "Pink", "Brown" };
        public static readonly Color32[] Colors =
        {
            new Color32(255, 255, 255, 255), new Color32(190, 190, 190, 255), new Color32(110, 110, 110, 255), new Color32(20, 20, 20, 255),
            new Color32(226, 38, 38, 255), new Color32(245, 130, 32, 255), new Color32(252, 218, 50, 255), new Color32(150, 226, 50, 255),
            new Color32(38, 150, 62, 255), new Color32(50, 214, 226, 255), new Color32(44, 104, 232, 255), new Color32(28, 42, 110, 255),
            new Color32(128, 60, 200, 255), new Color32(226, 50, 186, 255), new Color32(255, 160, 196, 255), new Color32(120, 74, 40, 255)
        };

        // Not in a field initializer: the makers use the colors and names above, in whatever order they are first touched
        private static IMaker[] makers;
        private static IMaker[] Makers => makers ??= new IMaker[] { AirPen.Maker, Graffiti.Maker, PhotoWall.Maker, SignBoard.Maker, TierBoard.Maker, StickyNotes.Maker };
        public static readonly MakeLink Link = new MakeLink(Raise, Allowed, () => Time.unscaledTime, Tell, Forget, Hear);
        private static readonly List<int> room = new List<int>();
        private static string roomName = "";
        private static float meetAt;
        private static bool everyone, off, active;
        private static HashSet<string> hidden;

        private static string Folder => $"{PluginInfo.BaseDirectory}/Making";
        private static string HiddenFile => $"{Folder}/Hidden.txt";

        /// <summary>Strangers see yours, and you see theirs. Only works when both have it on.</summary>
        public static bool Everyone
        {
            set
            {
                everyone = value;
                meetAt = 0f;
            }
        }

        public static bool Off
        {
            set
            {
                off = value;
                meetAt = 0f;
            }
        }

        private static bool InRoom => ManagerRegistry.NetworkSystem.InRoom && PhotonNetwork.InRoom;
        public static bool Desktop => !XRSettings.isDeviceActive;
        public static bool MouseFree => Desktop && TPC != null && Mouse.current != null && !(menu != null && isOnPC);

        #region People

        private static Player PlayerOf(int actor) => InRoom ? PhotonNetwork.CurrentRoom.GetPlayer(actor) : null;

        public static VRRig RigOf(int actor)
        {
            Player player = PlayerOf(actor);
            return player == null ? null : Players.GetVRRigFromPlayer(player);
        }

        public static string NameOf(int actor)
        {
            Player player = PlayerOf(actor);
            string name = player == null ? "" : Filtered(player.NickName, 12);
            return name.Length == 0 ? "Someone" : name;
        }

        public static bool Allowed(int actor)
        {
            Player player = PlayerOf(actor);
            return player != null && !player.IsLocal && active && !off && (everyone || Friends.IsPlayerFriend(player)) && !Hidden.Contains(player.UserId ?? "");
        }

        private static HashSet<string> Hidden
        {
            get
            {
                if (hidden != null)
                    return hidden;
                hidden = new HashSet<string>();
                try
                {
                    if (File.Exists(HiddenFile))
                        hidden.UnionWith(File.ReadAllLines(HiddenFile).Where(line => line.Length > 0));
                }
                catch (IOException exception) { Logs.LogError($"Could not read whose creations are hidden: {exception.Message}"); }
                return hidden;
            }
        }

        private static void Hide(int actor)
        {
            string id = PlayerOf(actor)?.UserId;
            if (string.IsNullOrEmpty(id))
                return;
            if (!Hidden.Remove(id))
                Hidden.Add(id);
            else
                Link.Again(actor);
            try
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllLines(HiddenFile, Hidden);
            }
            catch (IOException exception) { Logs.LogError($"Could not save whose creations are hidden: {exception.Message}"); }
            Meet(active);
            OpenPeople();
        }

        public static void OpenPeople()
        {
            List<Module> page = new List<Module> { new Module { name = "Exit People Who Make Things", method = () => Manager.CurrentCategoryName = "Making Mods", isTogglable = false, toolTip = "Returns you back to the making mods.", legal = true } };
            if (InRoom)
                foreach (Player player in PhotonNetwork.PlayerListOthers)
                {
                    int actor = player.ActorNumber;
                    bool isHidden = Hidden.Contains(player.UserId ?? "");
                    if (!isHidden && !Link.People.Contains(actor) && !Friends.IsPlayerFriend(player))
                        continue;
                    string name = NameOf(actor);
                    page.Add(new Module { name = $"Hide Creations {actor}", displayName = $"{(isHidden ? "Show" : "Hide")} {name}", method = () => Hide(actor), isTogglable = false, excludeFromSave = true, toolTip = isHidden ? $"Shows what {name} makes again." : $"Hides everything {name} makes, in every room from now on.", legal = true });
                    if (!isHidden && Makers.Any(maker => maker.HasFrom(actor)))
                        page.Add(new Module { name = $"Clear Creations {actor}", displayName = $"Clear {name}", method = () => { Forget(actor); OpenPeople(); }, isTogglable = false, excludeFromSave = true, toolTip = $"Removes what {name} made so far, only for you.", legal = true });
                }
            if (page.Count == 1)
                page.Add(new Module { name = "NobodyMakes", displayName = "No friends in this room", label = true });
            Manager.modules["Temporary Category"] = page.ToArray();
            Manager.CurrentCategoryName = "Temporary Category";
        }

        public static void ClearOthers()
        {
            foreach (int actor in Link.People)
                Forget(actor);
        }

        private static void Tell(int actor)
        {
            foreach (IMaker maker in Makers)
                maker.Tell(actor);
        }

        private static void Forget(int actor)
        {
            foreach (IMaker maker in Makers)
                maker.Forget(actor);
        }

        #endregion

        #region Network

        private static void Raise(int[] targets, byte[] packet, bool certain)
        {
            if (InRoom && targets.Length > 0)
                PhotonNetwork.RaiseEvent(Friends.FriendByte, new object[] { Command, packet }, new RaiseEventOptions { TargetActors = targets }, certain ? SendOptions.SendReliable : SendOptions.SendUnreliable);
        }

        public static void Receive(EventData data)
        {
            if (data.Code != Friends.FriendByte || !active || off || !InRoom || !(data.CustomData is object[] args) || args.Length != 2 || !(args[0] is string command) || command != Command || !(args[1] is byte[] packet) || !ToyPlayer.Ready)
                return;
            Enter();
            Link.Receive(data.Sender, packet);
        }

        private static void Hear(int actor, MakeKind kind, BinaryReader reader)
        {
            int group = (byte)kind / 10 - 1;
            if (group < 0 || group >= Makers.Length)
                return;
            ToyWorld.Use(User);
            Makers[group].Hear(actor, kind, reader);
        }

        private static void Enter()
        {
            string now = InRoom ? PhotonNetwork.CurrentRoom.Name : "";
            if (now == roomName)
                return;
            roomName = now;
            meetAt = 0f;
            Link.Reset();
            foreach (IMaker maker in Makers)
                maker.NewRoom();
        }

        private static void Meet(bool greet)
        {
            room.Clear();
            if (InRoom)
                foreach (Player player in PhotonNetwork.PlayerListOthers)
                    room.Add(player.ActorNumber);
            Link.Meet(room, greet);
        }

        /// <summary>Runs all the time, so it can say goodbye and clean up after the last mod is off.</summary>
        public static void Update()
        {
            bool on = false, others = false;
            foreach (IMaker maker in Makers)
            {
                on |= maker.On;
                others |= maker.HasOthers;
            }
            if (on != active)
            {
                active = on;
                meetAt = 0f;
            }
            if (!active && !others && Link.People.Count == 0)
            {
                if (ToyWorld.Exists && ToyWorld.Uses(User))
                    ToyWorld.Drop(User);
                return;
            }
            Enter();
            if (Time.unscaledTime > meetAt)
            {
                meetAt = Time.unscaledTime + 1f;
                Meet(active);
            }
            Link.Update();
            if (!ToyPlayer.Ready || !ToyWorld.Exists)
                return;
            foreach (IMaker maker in Makers)
                if (maker.On || maker.HasOthers)
                    maker.Show();
            if (!others && ToyWorld.Uses(User))
                ToyWorld.Drop(User);
        }

        #endregion

        #region Text

        /// <summary>One line without rich text tags or anything that can not be shown.</summary>
        public static string Clean(string text, int most)
        {
            StringBuilder clean = new StringBuilder();
            foreach (char letter in Strings.NoRichtextTags((text ?? "").Length > 2000 ? text.Substring(0, 2000) : text ?? ""))
                if (clean.Length < most && !char.IsSurrogate(letter))
                    if (char.IsControl(letter))
                        clean.Append(' ');
                    else if (letter != '<' && letter != '>')
                        clean.Append(letter);
            return clean.ToString().Trim();
        }

        /// <summary>False when the name filter of the game would not let it through.</summary>
        public static bool Fine(string text) => CheckAutoBanListForName.CheckBanList(text);

        /// <summary>Text of someone else, or nothing when the game would not allow it as a name.</summary>
        public static string Filtered(string text, int most)
        {
            string clean = Clean(text, most);
            return Fine(clean) ? clean : "";
        }

        public static void Ask(string question, int most, bool others, Action<string> done) =>
            Frontend.Prompts.Prompt(question, true, ("Done", () =>
            {
                string text = Clean(Frontend.Keyboard.keyboardInput, most);
                if (others && !Fine(text))
                    ToyPlayer.Error("The name filter of the game does not allow that text.");
                else
                    done(text);
            }), ("Cancel", null));

        public static TextMeshPro Label(Transform parent, Vector2 size, float height, Color color, TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            GameObject holder = new GameObject("Text");
            holder.transform.SetParent(parent, false);
            TextMeshPro label = holder.AddComponent<TextMeshPro>();
            label.rectTransform.sizeDelta = size;
            label.alignment = align;
            label.enableAutoSizing = true;
            label.fontSizeMax = height * 10f;
            label.fontSizeMin = height;
            label.color = color;
            return label;
        }

        public static void Write(TMP_Text label, string text)
        {
            Color color = label.color;
            ToyPlayer.StyleText(label, text, false);
            label.richText = false;
            label.color = color;
        }

        #endregion

        #region Pointing

        public static bool Look(float reach, out RaycastHit hit)
        {
            Ray ray = MouseFree ? UI.GetMouseRay() : new Ray(ToyPlayer.Camera.position, ToyPlayer.Camera.forward);
            return Physics.Raycast(ray, out hit, reach * ToyPlayer.Scale + (MouseFree ? Vector3.Distance(ray.origin, ToyPlayer.Head) : 0f), ToyPlayer.MapMask, QueryTriggerInteraction.Ignore);
        }

        /// <summary>Flat against a surface, with its top up. On a floor the top is away from you.</summary>
        public static Quaternion Against(Vector3 normal)
        {
            Vector3 up = Vector3.ProjectOnPlane(Mathf.Abs(normal.y) > 0.9f ? Vector3.ProjectOnPlane(ToyPlayer.Camera.forward, Vector3.up) * Mathf.Sign(normal.y) : Vector3.up, normal);
            return Quaternion.LookRotation(-normal, up.sqrMagnitude < 0.0001f ? Vector3.Cross(normal, Vector3.right) : up);
        }

        /// <summary>A hand that is close to something you can pick up does not take a tool.</summary>
        public static bool HandTaken(bool left)
        {
            if (ToyGrab.Busy[left ? 0 : 1] || PhoneMount.HandBusy(left))
                return true;
            ToyPlayer.Hand(left, out Vector3 position, out _);
            return PhotoWall.Near(position) || StickyNotes.Near(position) || TierBoard.Near(position);
        }

        public static Vector3 Ahead
        {
            get
            {
                Vector3 ahead = Vector3.ProjectOnPlane(ToyPlayer.Forward, Vector3.up).normalized;
                return ahead == Vector3.zero ? Vector3.forward : ahead;
            }
        }

        #endregion

        /// <summary>A copy of a picture in another size that can be read.</summary>
        public static Texture2D Fit(Texture texture, int wide, int high)
        {
            RenderTexture target = RenderTexture.GetTemporary(wide, high, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB), before = RenderTexture.active;
            Graphics.Blit(texture, target);
            RenderTexture.active = target;
            Texture2D fitted = new Texture2D(wide, high, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            fitted.ReadPixels(new Rect(0f, 0f, wide, high), 0, 0);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(target);
            return fitted;
        }

        /// <summary>The picture with all stencils, or nothing while it is not loaded.</summary>
        public static Texture2D Stencils
        {
            get
            {
                Texture2D texture = Libraries.Core.Assets.LoadServerTexture("Images/Mods/Making/stencils.png");
                return texture != null && texture.width >= 256 ? texture : null;
            }
        }

        public static readonly string[] StencilNames = { "Banana", "Heart", "Star", "Crown", "Lightning", "Arrow", "Smiley", "Skull", "Paw", "Question Mark", "Check Mark", "Cross", "Flame", "Ghost", "Gorilla", "Music Note" };

        /// <summary>Where a stencil is in the picture. The first one is at the top left.</summary>
        public static Rect StencilArea(int index) => new Rect(index % 4 * 0.25f, 0.75f - index / 4 * 0.25f, 0.25f, 0.25f);
    }

    /// <summary>A place in a map that is still right when you come back, also when the map changed a bit.</summary>
    [JsonObject(MemberSerialization.Fields)]
    public sealed class MakePlace
    {
        public string map = "", custom = "";
        public float[] at, turn, from;

        public static MakePlace Of(Vector3 at, Quaternion turn) => new MakePlace
        {
            map = Trials.Trials.MapName(), custom = Trials.Trials.CustomMapName(), at = new[] { at.x, at.y, at.z }, turn = new[] { turn.x, turn.y, turn.z, turn.w },
            from = new[] { ToyPlayer.Head.x, ToyPlayer.Head.y, ToyPlayer.Head.z }
        };

        private static bool Good(float[] numbers, int count, float most)
        {
            if (numbers == null || numbers.Length != count)
                return false;
            foreach (float number in numbers)
                if (!(Mathf.Abs(number) <= most))
                    return false;
            return true;
        }

        public bool Valid => map != null && custom != null && Good(at, 3, MakeLink.Farthest) && Good(from, 3, MakeLink.Farthest) && Good(turn, 4, 1.01f) && Turn.x * Turn.x + Turn.y * Turn.y + Turn.z * Turn.z + Turn.w * Turn.w > 0.5f;
        public Vector3 At => new Vector3(at[0], at[1], at[2]);
        public Vector3 From => new Vector3(from[0], from[1], from[2]);
        public Quaternion Turn => new Quaternion(turn[0], turn[1], turn[2], turn[3]);
        public bool Here => custom == Trials.Trials.CustomMapName() && (At - ToyPlayer.Head).sqrMagnitude < 60f * 60f;

        /// <summary>
        /// Looks at the place again from where you stood when you made it. That spot was air, so the first wall on the way is the one you could see.
        /// False while the map is not there yet.
        /// </summary>
        public bool Settle(float gap, out Vector3 position, out Quaternion rotation)
        {
            position = At;
            rotation = Turn;
            Vector3 way = At - From;
            if (!Physics.Raycast(From + Vector3.up * 0.2f, Vector3.down, 60f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) && !Physics.Raycast(At - rotation * Vector3.forward * 0.3f, rotation * Vector3.forward, 1f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                return false;
            if (way.sqrMagnitude > 0.0001f && Physics.Raycast(From, way, out RaycastHit hit, way.magnitude + 0.25f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) && (hit.point - At).sqrMagnitude > 0.05f * 0.05f)
            {
                // A note in the air stays in the air, unless the wall is in front of it now
                if (hit.distance > way.magnitude && !Physics.CheckSphere(At, gap * 2f + 0.01f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) && hit.distance - way.magnitude > 0.1f)
                    return true;
                position = hit.point + hit.normal * gap;
                rotation = Quaternion.FromToRotation(rotation * Vector3.back, hit.normal) * rotation;
            }
            return true;
        }
    }

    /// <summary>A small board in front of you with buttons. On desktop it is in front of the camera and works with the mouse.</summary>
    public sealed class MakePanel
    {
        private readonly float wide, high, width;
        private bool mouseHeld;

        public ToyPanel Panel { get; private set; }
        public bool Open => Panel != null;

        public MakePanel(float wide, float high, float width) => (this.wide, this.high, this.width) = (wide, high, width);

        public void Toggle(Action<ToyPanel, Transform> build)
        {
            if (Open)
            {
                Close();
                return;
            }
            Panel = new ToyPanel("iiMenu_MakePanel", ToyWorld.Root, new Vector2(wide, high), width);
            Transform page = Panel.Page("Page");
            Panel.Box(page, new Rect(0f, 0f, wide, high), corner: 26f);
            build(Panel, page);
            Panel.root.SetPositionAndRotation(ToyPlayer.Head + (Making.Ahead * 0.5f + Vector3.down * 0.12f) * ToyPlayer.Scale, Quaternion.LookRotation(Making.Ahead) * Quaternion.Euler(14f, 0f, 0f));
            Panel.root.localScale = Vector3.one * (width / wide * ToyPlayer.Scale);
        }

        public static void Colors(ToyPanel panel, Transform page, Rect area, Func<int> chosen, Action<int> choose)
        {
            float cell = area.width / 8f;
            for (int i = 0; i < Making.Colors.Length; i++)
            {
                int index = i;
                Rect spot = new Rect(area.x + i % 8 * cell + 5f, area.y + i / 8 * cell + 5f, cell - 10f, cell - 10f);
                panel.Button(page, spot, "", () => choose(index), color: Making.Colors[i]);
            }
        }

        public void Update(int busyHand = -1)
        {
            if (!Open)
                return;
            if (Making.Desktop)
            {
                if (TPC == null || Mouse.current == null)
                    return;
                float tall = 2f * Mathf.Tan(TPC.fieldOfView * 0.5f * Mathf.Deg2Rad) * 0.5f;
                Panel.root.SetPositionAndRotation(TPC.transform.position + TPC.transform.forward * 0.5f - TPC.transform.up * (tall * 0.2f), TPC.transform.rotation);
                Panel.root.localScale = Vector3.one * (tall * 0.5f / high);
                bool held = Mouse.current.leftButton.isPressed;
                if (held && !mouseHeld && Making.MouseFree)
                    Panel.Click(UI.GetMouseRay());
                mouseHeld = held;
                Panel?.Refresh();
                return;
            }
            if (Vector3.Distance(Panel.root.position, ToyPlayer.Head) > 2f * ToyPlayer.Scale)
                Close();
            else
                Panel.Update(busyHand);
        }

        /// <summary>A click on the board is not one for what is behind it.</summary>
        public bool Covers(Ray ray)
        {
            if (!Open || !new Plane(Panel.root.forward, Panel.root.position).Raycast(ray, out float away))
                return false;
            Vector3 spot = Panel.root.InverseTransformPoint(ray.GetPoint(away));
            return Mathf.Abs(spot.x) < wide * 0.5f && Mathf.Abs(spot.y) < high * 0.5f;
        }

        public void Close()
        {
            Panel?.Remove();
            Panel = null;
        }
    }
}
