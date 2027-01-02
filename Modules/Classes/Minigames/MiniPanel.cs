/*
 * ii's Stupid Menu  Modules/Classes/Minigames/MiniPanel.cs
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
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Minigames
{
    /// <summary>The lobby: who is in, what is played and the buttons to join and start. Everyone has their own copy of it.</summary>
    public sealed class MiniPanel
    {
        private const float Width = 900f, Height = 660f;
        private static readonly Color32 green = new Color32(62, 158, 84, 255), red = new Color32(176, 62, 62, 255);

        private sealed class Row
        {
            public TextMeshProUGUI name, value;
            public GameObject less, more;
            public Func<string> title, text;
            public Action<int> change;
            public Func<bool> shown;
        }

        private readonly MiniMatch match;
        private readonly Transform holder;
        private readonly ToyPanel panel;
        private readonly Transform page;
        private readonly ToyGrab grab = new ToyGrab { smallest = 0.4f, biggest = 2.5f, center = Vector3.zero, half = new Vector3(0.36f, 0.27f, 0.03f) };
        private readonly List<Row> rows = new List<Row>();
        private readonly TextMeshProUGUI title, rules, players, join, ready, start, hint;
        private float refreshAt;

        public MiniPanel(MiniMatch match, Action join, Action ready, Action start, Action close)
        {
            this.match = match;
            holder = new GameObject("iiMenu_MinigameLobby").transform;
            holder.SetParent(ToyWorld.Root, false);
            panel = new ToyPanel("Lobby", holder, new Vector2(Width, Height), 0.72f);
            page = panel.Page("Lobby");
            panel.Box(page, new Rect(0f, 0f, Width, Height), corner: 30f);
            title = panel.Text(page, new Rect(30f, 18f, 720f, 50f), "", 38f, TextAlignmentOptions.MidlineLeft);
            panel.Button(page, new Rect(Width - 78f, 18f, 54f, 50f), "X", close, height: 28f, color: red);

            panel.Box(page, new Rect(28f, 84f, 356f, 456f), new Color32(0, 0, 0, 90), 18f);
            players = panel.Text(page, new Rect(46f, 98f, 320f, 428f), "", 24f, TextAlignmentOptions.TopLeft);

            Add(0, () => "Game", () => match.Mode.Name, way => match.Choose(match.ModeIndex + way), () => true);
            rules = panel.Text(page, new Rect(404f, 136f, 468f, 74f), "", 21f, TextAlignmentOptions.Center);
            rules.textWrappingMode = TextWrappingModes.Normal;
            for (int i = 0; i < 4; i++)
            {
                int index = i;
                Add(i + 1, () => match.Mode.Options[index].name, () => match.Mode.Options[index].values[match.ModeOption(index)], way => match.SetOption(index, match.ModeOption(index) + way), () => index < match.Mode.Options.Length);
            }
            Add(5, () => "Rounds", () => match.Rounds.ToString(), way => match.SetRounds(match.RoundsIndex + way), () => true);
            Add(6, () => "Bots", () => match.BotCount.ToString(), way => match.SetBots(match.BotCount + way), () => match.Mode.Bots && !match.OnMap);
            Add(7, () => "Place", () => MiniMatch.Places[match.OnMap ? 1 : 0], way => match.SetPlace(!match.OnMap), () => match.Mode.OnMap);

            this.join = panel.Button(page, new Rect(28f, 560f, 200f, 72f), "", join, height: 30f);
            this.ready = panel.Button(page, new Rect(244f, 560f, 200f, 72f), "", ready, () => match.Mine?.ready == true, 30f);
            this.start = panel.Button(page, new Rect(460f, 560f, 200f, 72f), "", start, height: 30f, color: green);
            panel.Button(page, new Rect(676f, 560f, 196f, 72f), "Next Lobby", match.NextLobby, height: 26f);
            hint = panel.Text(page, new Rect(404f, 528f, 468f, 26f), "", 18f);
            Summon();
        }

        private void Add(int index, Func<string> title, Func<string> text, Action<int> change, Func<bool> shown)
        {
            float y = index == 0 ? 84f : 170f + index * 45f;
            Row row = new Row { title = title, text = text, change = change, shown = shown };
            row.name = panel.Text(page, new Rect(404f, y, 168f, 42f), "", 23f, TextAlignmentOptions.MidlineLeft);
            row.less = panel.Button(page, new Rect(578f, y, 44f, 42f), "<", () => Press(row, -1), height: 26f).transform.parent.gameObject;
            row.value = panel.Text(page, new Rect(626f, y, 196f, 42f), "", 24f);
            row.more = panel.Button(page, new Rect(828f, y, 44f, 42f), ">", () => Press(row, 1), height: 26f).transform.parent.gameObject;
            rows.Add(row);
        }

        private void Press(Row row, int way)
        {
            row.change(way);
            refreshAt = 0f;
        }

        public void Summon()
        {
            if (!ToyPlayer.Ready)
                return;
            Vector3 forward = Vector3.ProjectOnPlane(ToyPlayer.Forward, Vector3.up);
            forward = forward.sqrMagnitude > 0.001f ? forward.normalized : Vector3.forward;
            float scale = ToyPlayer.Scale;
            grab.Release();
            holder.SetPositionAndRotation(ToyPlayer.Head + forward * (0.55f * scale) + Vector3.down * (0.06f * scale), Quaternion.LookRotation(forward));
            holder.localScale = Vector3.one * scale;
        }

        public void Update(bool shown)
        {
            if (holder.gameObject.activeSelf != shown)
            {
                holder.gameObject.SetActive(shown);
                grab.Release();
                if (shown)
                    Summon();
            }
            if (!shown)
                return;
            grab.Update(holder);
            panel.Update(grab.Hand);
            if (!XRSettings.isDeviceActive && Frontend.Settings.menu == null && Frontend.Settings.TPC != null && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                panel.Click(Frontend.Settings.TPC.ScreenPointToRay(Mouse.current.position.ReadValue()));
            if (Time.unscaledTime < refreshAt)
                return;
            refreshAt = Time.unscaledTime + 0.25f;
            Refresh();
        }

        private static void Show(GameObject part, bool shown)
        {
            if (part.activeSelf != shown)
                part.SetActive(shown);
        }

        private void Refresh()
        {
            bool lobby = match.Host != 0, hosting = match.Hosting, editable = hosting && match.Phase == MiniPhase.Lobby;
            ToyPlayer.StyleText(title, !lobby ? "Minigames" : hosting ? "Your lobby" : $"Lobby of {MiniHud.Name(match.Host)}");
            foreach (Row row in rows)
            {
                bool shown = lobby && row.shown();
                Show(row.name.gameObject, shown);
                Show(row.value.gameObject, shown);
                Show(row.less, shown && editable);
                Show(row.more, shown && editable);
                if (!shown)
                    continue;
                ToyPlayer.StyleText(row.name, row.title());
                ToyPlayer.StyleText(row.value, row.text());
            }
            ToyPlayer.StyleText(rules, lobby ? match.Mode.Rules : "");

            ToyPlayer.StyleText(players, !lobby ? "Nobody in this room has a lobby yet.\nOpen one and play alone, with\nbots, or with others who have\nMinigames on." :
                string.Join("\n", match.Roster.Where(player => !player.Bot).Take(16).Select(player =>
                    $"{MiniHud.Name(player.actor)}{(player.actor == match.Host ? " (host)" : "")}{(player.modded ? " (mods)" : "")}<pos=72%>{(player.playing ? "<color=#FFD054>Playing" : player.ready ? "<color=#68D66E>Ready" : "<color=#8A93A5>Waiting")}</color>")));

            ToyPlayer.StyleText(join, !lobby ? "Host" : match.Joined ? "Leave" : "Join");
            Show(ready.transform.parent.gameObject, match.Mine != null && !hosting);
            ToyPlayer.StyleText(ready, "Ready");
            Show(start.transform.parent.gameObject, hosting);
            ToyPlayer.StyleText(start, match.Running ? "Stop" : "Start");
            ToyPlayer.StyleText(hint, !lobby ? "" : match.Running ? match.Mode.JoinsLate ? "A round is on. Get ready to drop in." : "A round is on. You can play in the next one." :
                hosting ? match.Missing() ?? "Everyone who is ready will play." : match.Mine == null ? "Joining does nothing until you are ready." : "The host starts the round.");
        }

        public void Remove()
        {
            grab.Release();
            panel.Remove();
            if (holder != null)
                Object.Destroy(holder.gameObject);
        }
    }
}
