/*
 * ii's Stupid Menu  Modules/Classes/Minigames/Party/PartyView.cs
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
using iiMenu.Libraries.Audio;
using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Minigames.Party
{
    /// <summary>What a party game shows on top of its arena.</summary>
    public abstract class PartyView
    {
        private static PartyView view;
        private static MiniMode shown;
        private static int built;

        protected MiniMatch match;
        protected Transform root;
        private Func<int, VRRig> rigOf;

        #region Which one
        public static void Show(MiniMatch match, Func<int, VRRig> rigOf)
        {
            if (shown != match.Mode || built != match.Built)
            {
                Hide();
                shown = match.Mode;
                built = match.Built;
                view = For(match.Mode);
                if (view != null)
                {
                    view.match = match;
                    view.rigOf = rigOf;
                    view.root = new GameObject("iiMenu_Party").transform;
                    view.root.SetParent(ToyWorld.Root, false);
                    view.root.position = match.Origin;
                    view.Build();
                }
            }
            if (view == null)
                return;
            view.Update();
            ToyKit.Flush();
        }

        public static void Hide()
        {
            if (view != null)
            {
                view.Clean();
                if (view.root != null)
                    Object.Destroy(view.root.gameObject);
            }
            view = null;
            shown = null;
        }

        private static PartyView For(MiniMode mode)
        {
            switch (mode)
            {
                case MiniHotPotato potato: return new HotPotatoView(potato);
                case MiniFreezeDance dance: return new FreezeDanceView(dance);
                case MiniWhoAmI who: return new WhoAmIView(who);
                case MiniBingo bingo: return new BingoView(bingo);
                case MiniDrawAndGuess draw: return new DrawView(draw);
                case MiniDefuse defuse: return new DefuseView(defuse);
                default: return null;
            }
        }
        #endregion

        protected abstract void Build();
        protected abstract void Update();
        protected virtual void Clean() { }

        protected bool Playing => match.Phase == MiniPhase.Playing;
        protected static bool MenuClosed => Frontend.Settings.menu == null;
        public static bool Desktop => !XRSettings.isDeviceActive;

        /// <summary>Where the mouse points and whether it is down. False in VR.</summary>
        public static bool Mouse(out Ray ray, out bool down, out bool pressed)
        {
            ray = default;
            down = pressed = false;
            if (!Desktop || !MenuClosed || Frontend.Settings.TPC == null || UnityEngine.InputSystem.Mouse.current == null)
                return false;
            ray = Frontend.Settings.TPC.ScreenPointToRay(UnityEngine.InputSystem.Mouse.current.position.ReadValue());
            down = UnityEngine.InputSystem.Mouse.current.leftButton.isPressed;
            pressed = UnityEngine.InputSystem.Mouse.current.leftButton.wasPressedThisFrame;
            return true;
        }

        protected bool Head(MiniPlayer player, out Vector3 position, out float scale)
        {
            position = match.Origin + player.body.head;
            scale = 1f;
            if (player.Bot)
                return player.placed;
            if (player.actor == match.world.Me)
            {
                position = ToyPlayer.Head;
                scale = ToyPlayer.Scale;
                return true;
            }
            VRRig rig = rigOf(player.actor);
            if (rig == null)
                return false;
            position = rig.headMesh.transform.position;
            scale = rig.scaleFactor;
            return true;
        }

        protected bool RightHand(MiniPlayer player, out Vector3 position)
        {
            position = match.Origin + player.body.right;
            if (player.Bot)
                return player.placed;
            if (player.actor != match.world.Me)
                return ToyPlayer.RigHand(rigOf(player.actor), false, out position, out _);
            ToyPlayer.Hand(false, out position, out _);
            return true;
        }
    }

    /// <summary>A screen that floats in front of you. Grip moves it.</summary>
    public sealed class PartyPanel
    {
        private readonly Transform holder;
        private readonly ToyGrab grab;
        private readonly float down, tilt;
        public readonly ToyPanel panel;

        public bool Shown => holder.gameObject.activeSelf;

        public PartyPanel(string name, Transform parent, Vector2 size, float width, float down = 0.06f, float tilt = 0f)
        {
            this.down = down;
            this.tilt = tilt;
            holder = new GameObject(name).transform;
            holder.SetParent(parent, false);
            panel = new ToyPanel(name, holder, size, width);
            panel.Box(panel.root, new Rect(Vector2.zero, size), corner: 28f);
            grab = new ToyGrab { smallest = 0.4f, biggest = 2.5f, half = new Vector3(width * 0.5f, width * 0.5f * size.y / size.x, 0.03f) };
            Summon();
            holder.gameObject.SetActive(false);
        }

        private void Summon()
        {
            Vector3 forward = Vector3.ProjectOnPlane(ToyPlayer.Forward, Vector3.up);
            forward = forward.sqrMagnitude > 0.001f ? forward.normalized : Vector3.forward;
            float scale = ToyPlayer.Scale;
            grab.Release();
            holder.SetPositionAndRotation(ToyPlayer.Head + (forward * 0.52f + Vector3.down * down) * scale, Quaternion.LookRotation(forward) * Quaternion.Euler(tilt, 0f, 0f));
            holder.localScale = Vector3.one * scale;
        }

        public void Update(bool shown)
        {
            shown &= Frontend.Settings.menu == null;
            if (Shown != shown)
            {
                holder.gameObject.SetActive(shown);
                grab.Release();
                if (shown)
                    Summon();
            }
            if (!shown)
                return;
            // It comes along when you walk away from it
            if (grab.Hand < 0 && (holder.position - ToyPlayer.Head).magnitude > 1.6f * ToyPlayer.Scale)
                Summon();
            grab.Update(holder);
            panel.Update(grab.Hand);
            if (PartyView.Mouse(out Ray ray, out _, out bool pressed) && pressed)
                panel.Click(ray);
        }

        public void Remove()
        {
            grab.Release();
            panel.Remove();
            if (holder != null)
                Object.Destroy(holder.gameObject);
        }
    }

    /// <summary>Keys to type an answer with, and a button to say it.</summary>
    public sealed class PartyPad
    {
        private const string Hook = "Minigame answer";
        private const float ListenTime = 15f;
        private static readonly string[] rows = { "qwertyuiop", "asdfghjkl", "zxcvbnm" };

        private readonly StringBuilder typed = new StringBuilder();
        private readonly TextMeshProUGUI field, speak;
        private readonly Action<string> say;
        private readonly int most;
        private bool listening;
        private float until;

        /// <summary>Needs 900 by 330 pixels, from top down.</summary>
        public PartyPad(ToyPanel panel, Transform page, float top, int most, Action<string> say)
        {
            this.say = say;
            this.most = most;
            panel.Box(page, new Rect(24f, top, 556f, 62f), new Color32(0, 0, 0, 110), 14f);
            field = panel.Text(page, new Rect(42f, top, 520f, 62f), "", 32f, TextAlignmentOptions.MidlineLeft);
            field.richText = false;
            speak = panel.Button(page, new Rect(594f, top, 282f, 62f), "", Speak, () => listening, 26f);
            for (int row = 0; row < 3; row++)
                for (int i = 0; i < rows[row].Length; i++)
                {
                    char letter = rows[row][i];
                    panel.Button(page, new Rect(24f + row * 30f + i * 72f, top + 76f + row * 64f, 66f, 58f), letter.ToString().ToUpper(), () => Type(letter), height: 30f);
                }
            panel.Button(page, new Rect(746f, top + 76f, 130f, 58f), "Back", () => Type('\b'), height: 24f);
            panel.Button(page, new Rect(704f, top + 140f, 172f, 58f), "Space", () => Type(' '), height: 24f);
            panel.Button(page, new Rect(590f, top + 204f, 286f, 58f), "Send", Send, height: 28f, color: new Color32(62, 158, 84, 255));
            Refresh();
        }

        private void Type(char letter)
        {
            if (letter == '\b')
                typed.Length = Mathf.Max(0, typed.Length - 1);
            else if (typed.Length < most)
                typed.Append(letter);
            Refresh();
        }

        private void Send()
        {
            if (typed.Length > 0)
                say(typed.ToString());
            typed.Clear();
            Refresh();
        }

        private void Refresh()
        {
            ToyPlayer.StyleText(field, typed.ToString().ToUpper() + "_", false);
            ToyPlayer.StyleText(speak, listening ? "Listening" : "Say it");
        }

        private void Speak()
        {
            if (listening)
            {
                Stop();
                return;
            }
            listening = true;
            until = Time.unscaledTime + ListenTime;
            SpeechListener.Listen(Hook, new SpeechListener.Hook
            {
                Heard = text => say(text),
                // Getting the speech reader ready does not count as time to talk
                Ready = () => until = Time.unscaledTime + ListenTime,
                Failed = Stop
            });
            Refresh();
        }

        public void Update(bool shown)
        {
            if (listening && (!shown || Time.unscaledTime > until))
                Stop();
        }

        public void Stop()
        {
            if (!listening)
                return;
            listening = false;
            SpeechListener.Stop(Hook);
            if (speak != null)
                Refresh();
        }
    }
}
