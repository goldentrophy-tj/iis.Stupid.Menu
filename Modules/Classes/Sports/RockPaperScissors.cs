/*
 * ii's Stupid Menu  Modules/Classes/Sports/RockPaperScissors.cs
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
using iiMenu.Extensions;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.XR;

namespace iiMenu.Modules.Classes.Sports
{
    /// <summary>Counts the strokes of a fist going up and down.</summary>
    public sealed class FistShake
    {
        private const float Down = 0.06f, Up = 0.03f;
        private float high, low, still;
        private bool falling;

        public int Count { get; private set; }

        public void Start(float height)
        {
            high = low = height;
            falling = false;
            Count = 0;
        }

        /// <summary>height is in the size of a normal gorilla. True at the bottom of a stroke.</summary>
        public bool Move(float height, float delta)
        {
            if (!falling)
            {
                high = Mathf.Max(high, height);
                if (height > high - Down)
                    return false;
                falling = true;
                low = height;
                still = 0f;
                return false;
            }
            // The last stroke often just stops down there
            still = height < low - 0.004f ? 0f : still + delta;
            low = Mathf.Min(low, height);
            if (height < low + Up && still < 0.12f)
                return false;
            falling = false;
            high = height;
            Count++;
            return true;
        }
    }

    public static class RockPaperScissors
    {
        public const byte Shown = 20;
        private const string User = "Rock Paper Scissors";
        private const byte Hand = 1, Result = 2;
        private const float Together = 0.28f, Apart = 1.3f;
        private static readonly string[] names = { "Rock", "Paper", "Scissors" };

        private enum Stage { Waiting, Shaking, Showing }

        private static readonly Dictionary<int, (int hand, float at)> told = new Dictionary<int, (int, float)>();
        private static readonly Dictionary<int, (int mine, int theirs)> scores = new Dictionary<int, (int, int)>();
        private static readonly Dictionary<int, float> heard = new Dictionary<int, float>();
        private static readonly FistShake shake = new FistShake();
        private static Stage stage;
        private static VRRig other;
        private static int opponent;
        private static bool left, theirLeft;
        private static float since, restUntil;
        private static int shown;

        public static void Enable() => SportsNet.Use(User);

        public static void Disable()
        {
            SportsNet.Drop(User);
            stage = Stage.Waiting;
            other = null;
            told.Clear();
            scores.Clear();
            heard.Clear();
            ToyWorld.Drop(User);
        }

        /// <summary>Two fingers in is rock, both out is paper, and both out with the thumb in or only one out is scissors.</summary>
        public static int Read(float index, float middle, float thumb)
        {
            bool first = index > 0.5f, second = middle > 0.5f;
            return first && second ? 0 : first || second || thumb > 0.45f ? 2 : 1;
        }

        /// <summary>0 for a draw, 1 when a wins and 2 when b does.</summary>
        public static int Winner(int a, int b) => (a - b + 3) % 3;

        private static int HandOf(VRRig rig, bool left)
        {
            float index = left ? rig.leftIndex.calcT : rig.rightIndex.calcT, middle = left ? rig.leftMiddle.calcT : rig.rightMiddle.calcT, thumb = left ? rig.leftThumb.calcT : rig.rightThumb.calcT;
            if (rig.IsLocal())
            {
                // Keys on a keyboard do not move the fingers of the rig
                index = Mathf.Max(index, ToyPlayer.Trigger(left) ? 1f : 0f);
                middle = Mathf.Max(middle, ToyPlayer.Grip(left) ? 1f : 0f);
                thumb = Mathf.Max(thumb, ToyPlayer.Primary(left) || ToyPlayer.Secondary(left) ? 1f : 0f);
            }
            return Read(index, middle, thumb);
        }

        private static bool Places(out Vector3 mine, out Vector3 theirs)
        {
            theirs = default;
            ToyPlayer.Hand(left, out mine, out _);
            return other != null && other.gameObject.activeInHierarchy && ToyPlayer.RigHand(other, theirLeft, out theirs, out _);
        }

        public static void Update()
        {
            if (!ToyPlayer.Ready)
                return;
            ToyWorld.Use(User);
            SportsNet.Update();
            float scale = ToyPlayer.Scale;
            bool desktop = !XRSettings.isDeviceActive;

            if (stage == Stage.Waiting)
            {
                if (Time.time < restUntil || !Find(desktop, scale))
                {
                    if (Time.time >= restUntil)
                        since = Time.time;
                    return;
                }
                if (Time.time < since + 0.35f)
                    return;
                Begin();
                return;
            }

            if (!Places(out Vector3 mine, out Vector3 theirs) || (mine - theirs).magnitude > (desktop ? 2.5f : Apart) * scale || Time.time > since + 8f)
            {
                stage = Stage.Waiting;
                since = Time.time;
                return;
            }
            Vector3 middle = (mine + theirs) * 0.5f + Vector3.up * (0.25f * scale);
            if (stage == Stage.Shaking)
            {
                // Somebody at a keyboard has no fist to shake, so the other one sets the pace
                float height = desktop ? (theirs.y - other.headMesh.transform.position.y) / other.scaleFactor : (mine.y - ToyPlayer.Head.y) / scale;
                if (!shake.Move(height, Time.deltaTime))
                    return;
                ToyPlayer.Vibrate(left, 0.7f, 0.05f);
                ToyWorld.Say(middle, shake.Count.ToString(), Color.white, 1.2f * scale);
                ToyWorld.Play("click", middle, 0.4f, 0.8f + shake.Count * 0.15f);
                since = Time.time;
                if (shake.Count < 3)
                    return;
                stage = Stage.Showing;
                shown = -1;
                return;
            }

            if (shown < 0 && Time.time > since + 0.45f)
            {
                shown = HandOf(References.LocalRig, left);
                SportsNet.Send(-1, Shown, true, writer =>
                {
                    writer.Write(Hand);
                    writer.Write(opponent);
                    writer.Write((byte)shown);
                });
            }
            if (shown < 0)
                return;
            // Someone who has this on too says what they showed. For everyone else the fingers arrive a bit late.
            bool said = told.TryGetValue(opponent, out (int hand, float at) answer) && answer.at > since - 1f;
            if (!said && Time.time < since + (SportsNet.Present(opponent) ? 1.6f : 0.85f))
                return;
            Finish(said ? answer.hand : HandOf(other, theirLeft), middle, scale);
        }

        private static bool Find(bool desktop, float scale)
        {
            VRRig before = other;
            bool same = false;
            other = null;
            float nearest = (desktop ? 1.5f : Together) * scale;
            foreach ((VRRig rig, string _) in ToyPlayer.Others())
                for (int i = 0; i < 4; i++)
                {
                    bool mine = i < 2, theirs = i % 2 == 0;
                    if (desktop && mine || !ToyPlayer.RigHand(rig, theirs, out Vector3 at, out _))
                        continue;
                    ToyPlayer.Hand(mine, out Vector3 hand, out _);
                    float away = desktop ? Mathf.Min((at - hand).magnitude, (at - ToyPlayer.Head).magnitude) : (at - hand).magnitude;
                    if (away >= nearest || HandOf(rig, theirs) != 0 || !desktop && HandOf(References.LocalRig, mine) != 0)
                        continue;
                    nearest = away;
                    same = rig == before && left == mine && theirLeft == theirs;
                    other = rig;
                    left = mine;
                    theirLeft = theirs;
                }
            if (other != null && !same)
                since = Time.time;
            return other != null;
        }

        private static void Begin()
        {
            NetPlayer player = other.GetPlayer();
            if (player == null || !Places(out Vector3 mine, out Vector3 theirs))
                return;
            opponent = player.ActorNumber;
            stage = Stage.Shaking;
            since = Time.time;
            bool desktop = !XRSettings.isDeviceActive;
            shake.Start(desktop ? (theirs.y - other.headMesh.transform.position.y) / other.scaleFactor : (mine.y - ToyPlayer.Head.y) / ToyPlayer.Scale);
            ToyPlayer.Vibrate(left, 0.5f, 0.1f);
            ToyWorld.Say((mine + theirs) * 0.5f + Vector3.up * (0.25f * ToyPlayer.Scale), desktop ? "Hold your keys" : "Shake 3 times", Color.white, ToyPlayer.Scale);
            ToyWorld.Play("click", mine, 0.4f, 0.8f);
        }

        private static string Say(int a, int b, string nameA, string nameB) =>
            Winner(a, b) == 0 ? $"Both {names[a].ToLowerInvariant()}" : Winner(a, b) == 1 ? $"{names[a]} beats {names[b].ToLowerInvariant()}\n{nameA}" : $"{names[b]} beats {names[a].ToLowerInvariant()}\n{nameB}";

        private static void Finish(int theirs, Vector3 middle, float scale)
        {
            (int mine, int them) score = scores.TryGetValue(opponent, out (int, int) before) ? before : (0, 0);
            int won = Winner(shown, theirs);
            if (won == 1)
                score.mine++;
            if (won == 2)
                score.them++;
            scores[opponent] = score;
            ToyWorld.Say(middle, Say(shown, theirs, "You win", $"{SportsNet.NameOf(opponent)} wins") + $"\n{score.mine} : {score.them}", won == 0 ? Color.white : won == 1 ? new Color(0.4f, 1f, 0.5f) : new Color(1f, 0.5f, 0.45f), 1.2f * scale, 1.5f);
            ToyWorld.Play("beep", middle, 0.4f, won == 1 ? 1.4f : won == 2 ? 0.7f : 1f);
            ToyPlayer.Vibrate(left, won == 1 ? 1f : 0.4f, won == 1 ? 0.3f : 0.1f);
            int hand = shown;
            SportsNet.Send(-1, Shown, true, writer =>
            {
                writer.Write(Result);
                writer.Write(opponent);
                writer.Write((byte)hand);
                writer.Write((byte)theirs);
            });
            stage = Stage.Waiting;
            restUntil = since = Time.time + 1.2f;
        }

        public static void Receive(int sender, BinaryReader reader)
        {
            if (!ToyWorld.Uses(User))
                return;
            byte kind = reader.ReadByte();
            int against = reader.ReadInt32(), hand = reader.ReadByte(), theirs = kind == Result ? reader.ReadByte() : 0;
            if (hand > 2 || theirs > 2)
                return;
            if (kind == Hand)
            {
                if (against == SportsNet.Me)
                    told[sender] = (hand, Time.time);
                return;
            }
            // Both players may tell about the same round
            if (kind != Result || against == SportsNet.Me || heard.TryGetValue(sender, out float last) && Time.time < last + 2f || heard.TryGetValue(against, out last) && Time.time < last + 2f)
                return;
            foreach ((VRRig rig, string name) in ToyPlayer.Others())
                if (rig.GetPlayer()?.ActorNumber == sender && (rig.headMesh.transform.position - ToyPlayer.Head).sqrMagnitude < 225f)
                {
                    heard[sender] = Time.time;
                    ToyWorld.Say(rig.headMesh.transform.position + Vector3.up * (0.4f * rig.scaleFactor), Say(hand, theirs, $"{name} wins", $"{SportsNet.NameOf(against)} wins"), Color.white, rig.scaleFactor, 1.5f);
                }
        }
    }
}
