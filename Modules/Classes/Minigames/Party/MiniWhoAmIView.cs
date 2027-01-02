/*
 * ii's Stupid Menu  Modules/Classes/Minigames/Party/MiniWhoAmIView.cs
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

using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

namespace iiMenu.Modules.Classes
{
    public sealed class WhoAmIView : PartyView
    {
        private const int Names = 12;

        private sealed class Card
        {
            public ToyPanel panel;
            public TextMeshProUGUI text;
            public string word;
        }

        private readonly MiniWhoAmI mode;
        private readonly Dictionary<int, Card> cards = new Dictionary<int, Card>();
        private readonly TextMeshProUGUI[] names = new TextMeshProUGUI[Names];
        private readonly int[] named = new int[Names];
        private PartyPanel screen;
        private PartyPad pad;
        private TextMeshProUGUI reply;
        private float refreshAt;

        public WhoAmIView(MiniWhoAmI mode) => this.mode = mode;

        protected override void Build()
        {
            screen = new PartyPanel("Guess", root, new Vector2(900f, 640f), 0.5f, 0.32f, 32f);
            ToyPanel panel = screen.panel;
            Transform page = panel.Page("Guess");
            reply = panel.Text(page, new Rect(30f, 14f, 620f, 54f), "", 32f, TextAlignmentOptions.MidlineLeft);
            panel.Button(page, new Rect(666f, 16f, 210f, 52f), "New card", mode.SkipCard, height: 26f);
            pad = new PartyPad(panel, page, 82f, MiniWhoAmI.MostLetters, mode.Say);
            panel.Text(page, new Rect(30f, 366f, 840f, 40f), "Press a name when that player said the right answer out loud", 24f, TextAlignmentOptions.MidlineLeft);
            for (int i = 0; i < Names; i++)
            {
                int choice = i;
                names[i] = panel.Button(page, new Rect(24f + i % 4 * 214f, 414f + i / 4 * 70f, 206f, 62f), "", () => mode.SayYes(named[choice]), height: 25f);
            }
        }

        public static ToyPanel MakeCard(Transform parent, out TextMeshProUGUI text)
        {
            ToyPanel card = new ToyPanel("Card", parent, new Vector2(460f, 170f), 0.46f);
            card.Box(card.root, new Rect(0f, 0f, 460f, 170f), new Color32(206, 74, 70, 255), 30f);
            card.Box(card.root, new Rect(10f, 10f, 440f, 150f), new Color32(252, 246, 230, 255), 22f);
            text = card.Text(card.root, new Rect(28f, 22f, 404f, 126f), "", 70f, color: new Color32(40, 38, 48, 255));
            text.textWrappingMode = TextWrappingModes.Normal;
            return card;
        }

        protected override void Update()
        {
            bool shown = Playing && match.Mine?.In == true;
            screen.Update(shown);
            pad.Update(shown);
            Vector3 eye = ToyPlayer.Camera.position;
            foreach (MiniPlayer player in match.Roster)
            {
                Vector3 head = default;
                float scale = 1f;
                string word = Playing && player.In ? mode.CardOf(player.actor) : null;
                bool seen = word != null && Head(player, out head, out scale);
                if (!cards.TryGetValue(player.actor, out Card card))
                {
                    if (!seen)
                        continue;
                    card = cards[player.actor] = new Card();
                    card.panel = MakeCard(root, out card.text);
                }
                if (card.panel.root.gameObject.activeSelf != seen)
                    card.panel.root.gameObject.SetActive(seen);
                if (!seen)
                    continue;
                if (card.word != word)
                {
                    card.word = word;
                    ToyPlayer.StyleText(card.text, word, false);
                    card.text.color = new Color32(40, 38, 48, 255);
                }
                float big = Mathf.Clamp((head - eye).magnitude / 2.5f, 1f, 3f);
                Vector3 at = head + Vector3.up * ((0.185f + 0.085f * big) * scale), way = at - eye;
                card.panel.root.SetPositionAndRotation(at, way.sqrMagnitude > 0.001f ? Quaternion.LookRotation(way) : Quaternion.identity);
                card.panel.root.localScale = Vector3.one * (0.001f * scale * big);
            }
            if (cards.Count > 0 && cards.Keys.Any(actor => match.Find(actor) == null))
                foreach (int actor in cards.Keys.Where(actor => match.Find(actor) == null).ToArray())
                {
                    cards[actor].panel.Remove();
                    cards.Remove(actor);
                }

            if (!shown || Time.unscaledTime < refreshAt)
                return;
            refreshAt = Time.unscaledTime + 0.25f;
            ToyPlayer.StyleText(reply, Time.unscaledTime < mode.RepliedAt + 4f && mode.RepliedAt > 0f ? mode.Reply : mode.Charades ? "Watch the others, then guess" : "Who or what are you?");
            int count = 0;
            foreach (MiniPlayer player in match.Roster)
                if (player.In && player.actor != match.world.Me && count < Names)
                {
                    named[count] = player.actor;
                    ToyPlayer.StyleText(names[count++], MiniHud.Name(player.actor), false);
                }
            for (int i = 0; i < Names; i++)
                if (names[i].transform.parent.gameObject.activeSelf != i < count)
                    names[i].transform.parent.gameObject.SetActive(i < count);
        }

        protected override void Clean()
        {
            pad.Stop();
            screen.Remove();
        }
    }
}
