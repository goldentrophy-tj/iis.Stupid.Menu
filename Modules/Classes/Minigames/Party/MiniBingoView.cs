/*
 * ii's Stupid Menu  Modules/Classes/Minigames/Party/MiniBingoView.cs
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

using iiMenu.Core;
using iiMenu.Extensions;
using Photon.Pun;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace iiMenu.Modules.Classes
{
    public sealed class BingoView : PartyView
    {
        private const float Side = 760f, Top = 92f;

        private readonly MiniBingo mode;
        private readonly PartyEyes eyes = new PartyEyes();
        private ToyPanel card;
        private int[] squares;
        private Image[] cells;
        private int marks = -1;
        private bool shown;

        public BingoView(MiniBingo mode) => this.mode = mode;

        protected override void Build() { }

        /// <summary>The card itself. Blue ones are marked by the menu and the others are yours to tap.</summary>
        public static ToyPanel MakeCard(MiniBingo mode, int[] squares, Transform parent, out Image[] cells)
        {
            ToyPanel card = new ToyPanel("Bingo", parent, new Vector2(Side + 40f, Side + Top + 24f), 0.36f);
            card.Box(card.root, new Rect(0f, 0f, Side + 40f, Side + Top + 24f), new Color32(40, 46, 66, 255), 34f);
            card.Text(card.root, new Rect(28f, 12f, 260f, 68f), "Bingo", 54f, TextAlignmentOptions.MidlineLeft, new Color32(255, 208, 84, 255));
            card.Text(card.root, new Rect(300f, 12f, Side - 288f, 68f), "Blue squares mark themselves, tap the others", 26f, TextAlignmentOptions.MidlineRight, new Color32(206, 214, 232, 255));
            cells = new Image[squares.Length];
            float size = Side / mode.Size;
            for (int i = 0; i < squares.Length; i++)
            {
                int place = i;
                bool free = mode.Free(i), sight = MiniBingo.SeenByMenu(squares[i]);
                TextMeshProUGUI label = card.Button(card.root, new Rect(20f + i % mode.Size * size + 4f, Top + i / mode.Size * size + 4f, size - 8f, size - 8f), free ? "Free" : MiniBingo.Square(squares[i]), () =>
                {
                    if (!free && !sight)
                        mode.Press(place);
                }, height: Mathf.Min(size * 0.16f, 30f), color: Shade(free, sight));
                label.textWrappingMode = TextWrappingModes.Normal;
                label.color = new Color32(36, 40, 54, 255);
                cells[i] = label.transform.parent.GetComponent<Image>();
            }
            return card;
        }

        public static Color Shade(bool marked, bool sight) => marked ? new Color32(255, 196, 70, 255) : sight ? new Color32(176, 208, 250, 255) : new Color32(244, 240, 228, 255);

        protected override void Update()
        {
            if (match.Hosting && Playing)
                eyes.Look(mode.Saw);
            bool playing = Playing && match.Mine?.In == true;
            if (playing)
            {
                int[] now = mode.CardOf(match.world.Me);
                if (now != squares)
                {
                    card?.Remove();
                    squares = now;
                    card = MakeCard(mode, squares, root, out cells);
                    marks = -1;
                }
                if (marks != mode.MarksOf(match.Mine))
                {
                    marks = mode.MarksOf(match.Mine);
                    for (int i = 0; i < cells.Length; i++)
                        cells[i].color = Shade(mode.Free(i) || (marks & 1 << i) != 0, MiniBingo.SeenByMenu(squares[i]));
                }
            }
            if (card == null)
                return;
            shown = playing && MenuClosed && Place();
            if (card.root.gameObject.activeSelf != shown)
                card.root.gameObject.SetActive(shown);
            if (!shown)
                return;
            card.Update(0);
            if (Mouse(out Ray ray, out _, out bool pressed) && pressed)
                card.Click(ray);
        }

        // In VR it is above your left hand while you hold that in front of you, so it is never in the way
        private bool Place()
        {
            Transform place = card.root;
            float scale = ToyPlayer.Scale, pixel = 0.36f / (Side + 40f);
            if (Desktop)
            {
                Camera view = Frontend.Settings.TPC;
                if (view == null)
                    return false;
                float high = Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad) * 0.5f, size = high * 1.1f / (Side + Top + 24f);
                place.SetPositionAndRotation(view.transform.position + view.transform.rotation * new Vector3(-high * view.aspect + size * (Side * 0.5f + 40f), -high * 0.1f, 0.5f), view.transform.rotation);
                place.localScale = Vector3.one * size;
                return true;
            }
            ToyPlayer.Hand(true, out Vector3 hand, out _);
            Transform eye = ToyPlayer.Camera;
            Vector3 at = hand + (Vector3.up * 0.24f + eye.right * 0.06f) * scale, way = at - eye.position;
            if (way.magnitude > (shown ? 0.75f : 0.62f) * scale || Vector3.Dot(way.normalized, eye.forward) < (shown ? 0.6f : 0.8f) || hand.y < eye.position.y - (shown ? 0.5f : 0.36f) * scale)
                return false;
            place.SetPositionAndRotation(at, Quaternion.LookRotation(way));
            place.localScale = Vector3.one * (pixel * scale);
            return true;
        }

        protected override void Clean() => card?.Remove();
    }

    /// <summary>Looks at the room a few times a second and tells what happens in it. Only the host of a bingo round runs it.</summary>
    public sealed class PartyEyes
    {
        private const float Pause = 0.2f;

        private sealed class Seen
        {
            public Vector3 head, still;
            public float top, stillSince, turned, yaw, talkSince, quietAt, waved, wavedFrom, upSince;
            public int waves, side;
            public bool tagged, talking, fell;
            public Color paint;
            public GorillaSpeakerLoudness voice;
            public float joined;
        }

        private readonly Dictionary<int, Seen> seen = new Dictionary<int, Seen>();
        private readonly List<(VRRig rig, int actor, Seen seen)> here = new List<(VRRig, int, Seen)>();
        private readonly Dictionary<int, float> joined = new Dictionary<int, float>();
        private readonly HashSet<int> people = new HashSet<int>();
        private float lookAt, tagAt = -99f, quietSince, started = -1f;
        private bool allTagged;
        private int tagged;

        public void Look(System.Action<MiniBingo.Sight> saw)
        {
            float now = Time.unscaledTime;
            if (now < lookAt || !PhotonNetwork.InRoom)
                return;
            float delta = started < 0f ? Pause : Mathf.Max(Pause, now - lookAt + Pause);
            lookAt = now + Pause;
            bool first = started < 0f;
            if (first)
            {
                started = now;
                quietSince = now;
            }
            People(now, first, saw);

            here.Clear();
            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (rig == null || rig.creator == null || rig.headMesh == null)
                    continue;
                int actor = rig.creator.ActorNumber;
                if (!people.Contains(actor))
                    continue;
                if (!seen.TryGetValue(actor, out Seen one))
                {
                    Vector3 at = rig.headMesh.transform.position;
                    seen[actor] = one = new Seen { head = at, still = at, top = at.y, stillSince = now, tagged = rig.IsTagged(), paint = rig.playerColor, yaw = rig.headMesh.transform.eulerAngles.y, joined = now, voice = rig.GetComponent<GorillaSpeakerLoudness>() };
                }
                here.Add((rig, actor, one));
            }

            int talking = 0, infected = 0;
            foreach ((VRRig rig, int actor, Seen one) in here)
            {
                // A player who has just come in still gets his color and his place
                bool settled = now > one.joined + 3f;
                Watch(rig, one, now, delta, settled, saw);
                if (one.talking)
                    talking++;
                if (one.tagged)
                    infected++;
            }
            if (talking > 0)
                quietSince = now;
            else if (now > quietSince + 20f)
            {
                quietSince = now;
                saw(MiniBingo.Sight.Quiet);
            }
            if (talking >= 3)
                saw(MiniBingo.Sight.ThreeTalk);

            bool all = here.Count > 2 && infected == here.Count;
            if (all && !allTagged)
                saw(MiniBingo.Sight.Everyone);
            if (tagged > 3 && infected <= 1)
                saw(MiniBingo.Sight.NewRound);
            allTagged = all;
            tagged = infected;
            Together(saw);
        }

        private void People(float now, bool first, System.Action<MiniBingo.Sight> saw)
        {
            foreach (Photon.Realtime.Player player in PhotonNetwork.PlayerList)
                if (people.Add(player.ActorNumber) && !first)
                {
                    joined[player.ActorNumber] = now;
                    saw(MiniBingo.Sight.Join);
                }
            foreach (int actor in people.Where(actor => PhotonNetwork.CurrentRoom.GetPlayer(actor) == null).ToArray())
            {
                people.Remove(actor);
                seen.Remove(actor);
                saw(MiniBingo.Sight.Leave);
                if (joined.TryGetValue(actor, out float since) && now < since + 60f)
                    saw(MiniBingo.Sight.JoinLeave);
                joined.Remove(actor);
            }
        }

        private void Watch(VRRig rig, Seen one, float now, float delta, bool settled, System.Action<MiniBingo.Sight> saw)
        {
            Transform face = rig.headMesh.transform;
            Vector3 head = face.position, moved = head - one.head;
            float size = Mathf.Max(rig.scaleFactor, 0.2f);
            one.head = head;
            // Teleports and maps that load do not count
            bool jumped = moved.magnitude > 30f * delta;

            bool isTagged = rig.IsTagged();
            if (isTagged && !one.tagged && settled)
            {
                saw(MiniBingo.Sight.Tag);
                if (now < tagAt + 5f)
                    saw(MiniBingo.Sight.TagTwo);
                tagAt = now;
            }
            one.tagged = isTagged;

            if (jumped || moved.y > 0f)
            {
                one.top = head.y;
                one.fell = false;
            }
            else if (!one.fell && one.top - head.y > 9f && settled)
            {
                one.fell = true;
                saw(MiniBingo.Sight.BigFall);
            }
            else if (moved.y > -0.5f * delta)
                one.top = head.y;
            if (settled && !jumped && moved.magnitude > 11f * delta)
                saw(MiniBingo.Sight.Fast);

            if ((head - one.still).magnitude > 0.4f * size)
                (one.still, one.stillSince) = (head, now);
            else if (now > one.stillSince + 30f)
            {
                one.stillSince = now;
                saw(MiniBingo.Sight.Still);
            }

            one.talking = one.voice != null && one.voice.IsSpeaking;
            if (one.talking)
                one.quietAt = now;
            // Short breaths are part of talking
            if (now > one.quietAt + 1.2f || one.talkSince == 0f)
                one.talkSince = now;
            else if (now > one.talkSince + 10f)
            {
                one.talkSince = now;
                saw(MiniBingo.Sight.Talk);
            }

            float turn = Mathf.DeltaAngle(one.yaw, face.eulerAngles.y);
            one.yaw = face.eulerAngles.y;
            one.turned = Mathf.Abs(turn) < 20f * delta ? 0f : turn * one.turned < 0f ? turn : one.turned + turn;
            if (Mathf.Abs(one.turned) > 540f)
            {
                one.turned = 0f;
                saw(MiniBingo.Sight.Spin);
            }

            Color paint = rig.playerColor;
            if (settled && Mathf.Abs(paint.r - one.paint.r) + Mathf.Abs(paint.g - one.paint.g) + Mathf.Abs(paint.b - one.paint.b) > 0.15f)
                saw(MiniBingo.Sight.Color);
            one.paint = paint;

            if (Physics.Raycast(head, Vector3.down, out RaycastHit ground, 60f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) && ground.distance > 14f)
                saw(MiniBingo.Sight.High);
            if (face.forward.y < -0.85f && moved.magnitude < 0.5f * delta)
                saw(MiniBingo.Sight.Bow);
            if (face.forward.y > 0.8f && moved.magnitude < 0.5f * delta)
                saw(MiniBingo.Sight.Sky);
            Hands(rig, one, head, face, size, now, saw);
        }

        private static void Hands(VRRig rig, Seen one, Vector3 head, Transform face, float size, float now, System.Action<MiniBingo.Sight> saw)
        {
            if (!ToyPlayer.RigHand(rig, true, out Vector3 left, out _) || !ToyPlayer.RigHand(rig, false, out Vector3 right, out _))
                return;
            bool leftUp = left.y > head.y + 0.12f * size, rightUp = right.y > head.y + 0.12f * size;
            if (!leftUp || !rightUp)
                one.upSince = now;
            else if (now > one.upSince + 0.9f)
                saw(MiniBingo.Sight.BothHands);

            if (leftUp == rightUp)
            {
                one.waves = 0;
                return;
            }
            // From one side to the other four times with one hand up
            float across = Vector3.Dot((leftUp ? left : right) - head, face.right) / size;
            if (one.waves == 0 || now > one.waved + 1.2f)
                (one.wavedFrom, one.waves, one.side, one.waved) = (across, 1, 0, now);
            else if (Mathf.Abs(across - one.wavedFrom) > 0.12f && System.Math.Sign(across - one.wavedFrom) != one.side)
            {
                one.side = System.Math.Sign(across - one.wavedFrom);
                one.wavedFrom = across;
                one.waved = now;
                if (++one.waves > 4)
                {
                    one.waves = 0;
                    saw(MiniBingo.Sight.Wave);
                }
            }
        }

        private void Together(System.Action<MiniBingo.Sight> saw)
        {
            for (int i = 0; i < here.Count; i++)
            {
                int near = 0;
                float nearest = 999f;
                for (int n = 0; n < here.Count; n++)
                {
                    if (n == i)
                        continue;
                    float away = (here[i].seen.head - here[n].seen.head).magnitude;
                    nearest = Mathf.Min(nearest, away);
                    if (away < 2.5f)
                        near++;
                    if (n < i || away > 1.6f)
                        continue;
                    if (away < 0.32f)
                        saw(MiniBingo.Sight.Huddle);
                    if (Clap(here[i].rig, here[n].rig))
                        saw(MiniBingo.Sight.HighFive);
                }
                if (near >= 4)
                    saw(MiniBingo.Sight.Group);
                if (here.Count > 2 && nearest > 40f)
                    saw(MiniBingo.Sight.Alone);
            }
        }

        private static bool Clap(VRRig one, VRRig two)
        {
            for (int i = 0; i < 4; i++)
                if (ToyPlayer.RigHand(one, i < 2, out Vector3 a, out _) && ToyPlayer.RigHand(two, i % 2 == 0, out Vector3 b, out _) && (a - b).magnitude < 0.17f && a.y > one.headMesh.transform.position.y - 0.1f)
                    return true;
            return false;
        }
    }
}
