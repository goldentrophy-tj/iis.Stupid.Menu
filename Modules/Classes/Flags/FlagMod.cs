/*
 * ii's Stupid Menu  Modules/Classes/Flags/FlagMod.cs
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
using iiMenu.Core;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.XR;

namespace iiMenu.Modules.Classes.Flags
{
    /// <summary>Flags you carry, wear, plant and throw.</summary>
    public static class FlagMod
    {
        public const string User = "Flags";
        private const float ThrownAt = 1.7f, PlantReach = 0.12f, PullBy = 0.07f, LostAfter = 12f;
        private static readonly Vector3 backSpot = new Vector3(0f, 0.2f, -0.2f);

        private sealed class Hand
        {
            public readonly bool left;
            public PoleFlag flag, pulled;
            public bool grip, primary, stays, near;
            public Vector3 position, velocity, spin, pulledFrom;
            public Quaternion rotation = Quaternion.identity;

            public Hand(bool left) => this.left = left;
        }

        public static readonly List<PoleFlag> Own = new List<PoleFlag>();
        private static readonly Dictionary<int, List<PoleFlag>> others = new Dictionary<int, List<PoleFlag>>();
        private static readonly Hand[] hands = { new Hand(true), new Hand(false) };
        private static ushort nextId;
        private static bool on;
        private static float resizeAt;
        private static int most = 12;

        public static float Size = 1f, Length = 1f, WindStrength = 3f;
        public static int Most
        {
            get => most;
            set
            {
                most = value;
                MakeRoom();
            }
        }
        public static bool Climbable;

        private static bool Desktop => !XRSettings.isDeviceActive;
        private static float WantedSize => Mathf.Clamp(Size * ToyPlayer.Scale, FlagRecord.Smallest, FlagRecord.Biggest);
        private static float WantedLength => Mathf.Min(PoleFlag.PoleLength * Length * WantedSize, FlagRecord.Longest);

        public static void Enable() => on = true;

        private static void Start()
        {
            ToyWorld.Use(User);
            ToyKit.Warm("swing", "thud", "click");
            FlagStore.Open();
            ArtNet.Use(User);
            FlagNet.Enable();
            Wear(Make());
        }

        public static void Disable()
        {
            on = false;
            if (!ToyWorld.Uses(User))
                return;
            FlagPicker.Close();
            RemoveAll();
            FlagNet.Disable();
            foreach (List<PoleFlag> flags in others.Values)
                foreach (PoleFlag flag in flags)
                    flag.Remove();
            others.Clear();
            ArtNet.Drop(User);
            foreach (Hand hand in hands)
                hand.grip = hand.primary = false;
            FlagStore.Close();
            ToyWorld.Drop(User);
        }

        public static void Update()
        {
            if (!on || !ToyPlayer.Ready)
                return;
            if (!ToyWorld.Uses(User))
                Start();
            FlagNet.Update();
            ArtNet.Update();

            float delta = Time.deltaTime;
            if (delta <= 0f)
                return;
            foreach (Hand hand in hands)
                Use(hand, delta);
            Resize();

            bool climb = Climbable && !ToyPlayer.Trigger(true) && !ToyPlayer.Trigger(false);
            for (int i = Own.Count - 1; i >= 0; i--)
            {
                PoleFlag flag = Own[i];
                if (flag.state == FlagState.Worn)
                {
                    PhoneMount.Waist(References.LocalRig, out Vector3 position, out Quaternion rotation, out _);
                    flag.Carry(position, rotation);
                }
                else if (flag.state == FlagState.Flying && !Fly(flag, delta, true))
                {
                    Remove(flag);
                    continue;
                }
                flag.Climb(climb && flag.state == FlagState.Planted);
                flag.Update(delta, WindStrength);
            }
            foreach (KeyValuePair<int, List<PoleFlag>> user in others)
                if (user.Value.Count > 0)
                    Follow(user.Key, user.Value, delta, climb);
            FlagPicker.Update();
        }

        #region Your own

        private static PoleFlag Make()
        {
            PoleFlag flag = new PoleFlag(nextId++, FlagStore.Chosen, WantedSize, WantedLength);
            Own.Add(flag);
            return flag;
        }

        // The one that has been out the longest goes first
        private static void MakeRoom()
        {
            int standing = 0;
            foreach (PoleFlag flag in Own)
                if (flag.state >= FlagState.Flying)
                    standing++;
            for (int i = 0; i < Own.Count && standing > Most; i++)
                if (Own[i].state >= FlagState.Flying)
                {
                    Remove(Own[i--]);
                    standing--;
                }
        }

        private static void Set(PoleFlag flag, FlagState state)
        {
            flag.state = state;
            flag.since = 0f;
            flag.bounces = 0;
            if (state >= FlagState.Flying)
            {
                // Goes to the end, because the list is also how long they have been out
                Own.Remove(flag);
                Own.Add(flag);
                MakeRoom();
            }
            FlagNet.Changed(flag);
        }

        private static void Remove(PoleFlag flag)
        {
            foreach (Hand hand in hands)
            {
                if (hand.flag == flag)
                    Empty(hand);
                if (hand.pulled == flag)
                    hand.pulled = null;
            }
            Own.Remove(flag);
            flag.Remove();
            FlagNet.Removed(flag);
        }

        public static void RemoveAll()
        {
            while (Own.Count > 0)
                Remove(Own[Own.Count - 1]);
        }

        private static PoleFlag Worn()
        {
            foreach (PoleFlag flag in Own)
                if (flag.state == FlagState.Worn)
                    return flag;
            return null;
        }

        private static void Wear(PoleFlag flag)
        {
            PoleFlag before = Worn();
            if (before != null && before != flag)
                Remove(before);
            // The pole goes up past the right shoulder, with its foot at the left hip
            flag.offset = new Vector3(-0.1f, -0.3f, -0.17f) * ToyPlayer.Scale;
            flag.turn = Quaternion.Euler(-9f, 0f, -17f);
            Set(flag, FlagState.Worn);
        }

        private static void Take(Hand hand, PoleFlag flag, bool keep)
        {
            foreach (Hand other in hands)
            {
                if (other.flag == flag)
                    Empty(other);
                if (other.pulled == flag)
                    other.pulled = null;
            }
            if (hand.flag != null)
                Drop(hand);
            hand.flag = flag;
            ToyGrab.Busy[hand.left ? 0 : 1] = true;
            flag.left = hand.left;
            if (keep)
                flag.Attach(hand.position, hand.rotation);
            else
            {
                flag.turn = Quaternion.Euler(18f, 0f, 0f);
                flag.offset = flag.turn * Vector3.up * (-0.34f * flag.length);
            }
            Set(flag, FlagState.Held);
            ToyPlayer.Vibrate(hand.left, 0.5f, 0.05f);
        }

        private static void Empty(Hand hand)
        {
            hand.flag = null;
            hand.stays = hand.near = false;
            ToyGrab.Busy[hand.left ? 0 : 1] = false;
        }

        private static void Use(Hand hand, float delta)
        {
            ToyPlayer.Hand(hand.left, out Vector3 position, out Quaternion rotation);
            float scale = ToyPlayer.Scale, follow = 1f - Mathf.Exp(-22f * delta);
            Vector3 speed = (position - hand.position) / delta;
            (rotation * Quaternion.Inverse(hand.rotation)).ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180f)
                angle -= 360f;
            if (speed.sqrMagnitude < 2500f && !float.IsInfinity(axis.x))
            {
                hand.velocity = Vector3.Lerp(hand.velocity, speed, follow);
                hand.spin = Vector3.Lerp(hand.spin, axis * (angle * Mathf.Deg2Rad / delta), follow);
            }
            hand.position = position;
            hand.rotation = rotation;

            bool grip = ToyPlayer.Grip(hand.left), pressed = grip && !hand.grip;
            bool primary = ToyPlayer.Primary(hand.left), opened = primary && !hand.primary;
            hand.grip = grip;
            hand.primary = primary;

            if (hand.flag != null)
            {
                if (hand.stays && pressed)
                    hand.stays = false;
                else if (!hand.stays && !grip)
                {
                    Release(hand, scale);
                    return;
                }
                hand.flag.Carry(position, rotation);
                bool near = NearBack(position, scale) || FlagMotion.Plant(hand.flag.root.position, hand.flag.root.rotation, hand.flag.length, PlantReach * scale, ToyPlayer.MapMask, out _, out _, out _);
                if (near && !hand.near)
                    ToyPlayer.Vibrate(hand.left, 0.25f, 0.03f);
                hand.near = near;
                if (opened)
                    FlagPicker.Toggle();
                return;
            }

            if (hand.pulled != null)
            {
                if (!grip)
                    hand.pulled = null;
                else if (Desktop || Vector3.Distance(position, hand.pulledFrom) > PullBy * scale)
                {
                    ToyWorld.Play("thud", hand.pulled.root.position, 0.35f, 1.4f);
                    Take(hand, hand.pulled, true);
                }
                return;
            }
            if (!pressed || ToyGrab.Busy[hand.left ? 0 : 1])
                return;

            PoleFlag nearest = Nearest(position, scale);
            bool rooted = nearest != null && nearest.state == FlagState.Planted;
            if (rooted && Climbable ? !ToyPlayer.Trigger(hand.left) : PhoneMount.HandBusy(hand.left))
                return;
            if (rooted)
            {
                hand.pulled = nearest;
                hand.pulledFrom = position;
                ToyPlayer.Vibrate(hand.left, 0.2f, 0.04f);
            }
            else if (nearest != null)
                Take(hand, nearest, nearest.state != FlagState.Worn);
            else if (NearBack(position, scale))
                Take(hand, Worn() ?? Make(), false);
        }

        private static PoleFlag Nearest(Vector3 position, float scale)
        {
            PoleFlag nearest = null;
            float best = 1f;
            foreach (PoleFlag flag in Own)
            {
                float reach = (flag.state == FlagState.Flying ? 0.3f : flag.state == FlagState.Worn ? 0.08f : 0.12f) * scale + PoleFlag.Thick * flag.size;
                float away = flag.Away(position) / reach;
                if (away >= best)
                    continue;
                best = away;
                nearest = flag;
            }
            return nearest;
        }

        private static bool NearBack(Vector3 position, float scale)
        {
            PhoneMount.Waist(References.LocalRig, out Vector3 body, out Quaternion facing, out _);
            Vector3 local = Quaternion.Inverse(facing) * (position - body) / scale - backSpot;
            return local.z < 0.12f && local.sqrMagnitude < 0.09f;
        }

        private static void Release(Hand hand, float scale)
        {
            PoleFlag flag = hand.flag;
            Vector3 velocity = hand.velocity, spin = hand.spin;
            bool fast = (velocity - ToyPlayer.Velocity).magnitude > ThrownAt * scale;
            Empty(hand);
            if (!fast && NearBack(hand.position, scale))
            {
                Wear(flag);
                ToyWorld.Play("click", hand.position, 0.4f);
                return;
            }
            if (!fast || Vector3.Dot(velocity.normalized, -flag.root.up) > 0.6f)
                if (Stick(flag, PlantReach * scale))
                    return;
            Throw(flag, fast ? velocity * 1.3f : velocity, spin);
            if (fast)
                ToyWorld.Play("swing", hand.position, 0.5f, 0.9f);
        }

        private static void Drop(Hand hand)
        {
            PoleFlag flag = hand.flag;
            Empty(hand);
            Throw(flag, hand.velocity, Vector3.zero);
        }

        private static void Throw(PoleFlag flag, Vector3 velocity, Vector3 spin)
        {
            flag.velocity = Vector3.ClampMagnitude(velocity, 40f);
            flag.spin = Vector3.ClampMagnitude(spin, 20f);
            Set(flag, FlagState.Flying);
        }

        private static bool Stick(PoleFlag flag, float reach)
        {
            if (!FlagMotion.Plant(flag.root.position, flag.root.rotation, flag.length, reach, ToyPlayer.MapMask, out Vector3 foot, out Quaternion rotation, out flag.normal))
                return false;
            Land(flag, FlagState.Planted, foot, rotation);
            return true;
        }

        private static void Land(PoleFlag flag, FlagState state, Vector3 foot, Quaternion rotation)
        {
            flag.Place(foot, rotation, true);
            flag.resting = (foot, rotation);
            ToyWorld.Play("thud", foot, state == FlagState.Planted ? 0.6f : 0.35f, state == FlagState.Planted ? 1f : 1.3f);
            Set(flag, state);
        }

        // For others this only guesses: how it really landed comes from the one who threw it
        private static bool Fly(PoleFlag flag, float delta, bool mine)
        {
            Vector3 foot = flag.root.position;
            Quaternion rotation = flag.root.rotation;
            FlagMotion.Landing landing = FlagMotion.Fly(ref foot, ref rotation, ref flag.velocity, ref flag.spin, ref flag.bounces, delta, flag.length, ToyPlayer.MapMask, out Vector3 normal);
            flag.Place(foot, rotation);
            if (landing == FlagMotion.Landing.None)
                return flag.since < LostAfter;
            if (landing == FlagMotion.Landing.Down)
            {
                if (!FlagMotion.Lie(foot, rotation, flag.length, PoleFlag.Thick * flag.size, ToyPlayer.MapMask, out foot, out rotation, out normal))
                    return flag.since < LostAfter;
            }
            flag.normal = normal;
            FlagState state = landing == FlagMotion.Landing.Stuck ? FlagState.Planted : FlagState.Lying;
            if (mine)
                Land(flag, state, foot, rotation);
            else
            {
                flag.Place(foot, rotation, true);
                flag.state = state;
            }
            return true;
        }

        private static void Resize()
        {
            if (Time.unscaledTime < resizeAt)
                return;
            resizeAt = Time.unscaledTime + 0.3f;
            float size = WantedSize, length = WantedLength;
            foreach (PoleFlag flag in Own)
            {
                if (flag.state > FlagState.Worn || Mathf.Abs(flag.size - size) < 0.01f * size && Mathf.Abs(flag.length - length) < 0.01f * length)
                    continue;
                flag.offset *= flag.state == FlagState.Held ? length / flag.length : size / flag.size;
                flag.Resize(size, length);
                FlagNet.Changed(flag);
            }
        }

        #endregion

        #region Buttons

        private static bool Get()
        {
            ToyPlayer.TurnOn(User);
            if (!on || !ToyPlayer.Ready)
                return false;
            if (!ToyWorld.Uses(User))
                Start();
            return true;
        }

        public static void TakeOut()
        {
            if (!Get())
                return;
            Hand hand = hands[hands[1].flag == null || hands[0].flag != null ? 1 : 0];
            if (hand.flag != null)
                return;
            Take(hand, Worn() ?? Make(), false);
            // Stays in the hand until grip is pressed and let go, or one of the other buttons is used
            hand.stays = true;
        }

        public static bool HoldsDrawing => hands[0].flag?.kind == ArtStore.Drawn || hands[1].flag?.kind == ArtStore.Drawn;

        public static void HoldDrawing()
        {
            if (!Get())
                return;
            FlagStore.AddDrawing();
            Choose(ArtStore.Drawn);
            TakeOut();
        }

        private static PoleFlag Loose()
        {
            foreach (Hand hand in hands)
                if (hand.flag != null)
                {
                    PoleFlag flag = hand.flag;
                    Empty(hand);
                    return flag;
                }
            return Worn() ?? Make();
        }

        public static void WearOne()
        {
            if (Get())
                Wear(Loose());
        }

        public static void PlantAhead()
        {
            if (!Get())
                return;
            Vector3 head = ToyPlayer.Head, ahead = ToyPlayer.Camera.forward;
            float scale = ToyPlayer.Scale;
            if (!Physics.Raycast(head, ahead, out RaycastHit hit, 8f * scale, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) &&
                !Physics.Raycast(head + Vector3.ProjectOnPlane(ahead, Vector3.up).normalized * scale, Vector3.down, out hit, 8f * scale, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
            {
                ToyPlayer.Error("There is nothing to plant a flag in there.");
                return;
            }
            PoleFlag flag = Loose();
            // Straight up where it can stand, and slanted out of a wall
            Vector3 up = hit.normal.y > 0.5f ? Vector3.up : (hit.normal + Vector3.up * 0.8f).normalized;
            Vector3 side = Vector3.ProjectOnPlane(ToyPlayer.Camera.right, up);
            flag.Place(hit.point, Quaternion.LookRotation(Vector3.Cross(side, up), up));
            if (!Stick(flag, 0.1f * flag.length))
                Throw(flag, Vector3.zero, Vector3.zero);
        }

        public static void ThrowAhead()
        {
            if (!Get())
                return;
            PoleFlag flag = Loose();
            Transform eyes = ToyPlayer.Camera;
            Quaternion aim = Quaternion.LookRotation(-eyes.up, -eyes.forward);
            flag.Place(ToyPlayer.Head + (eyes.forward * 0.6f + eyes.right * 0.15f) * ToyPlayer.Scale - aim * Vector3.up * flag.length * 0.4f, aim);
            Throw(flag, ToyPlayer.Velocity + (eyes.forward * 9f + Vector3.up * 1.5f) * Mathf.Sqrt(ToyPlayer.Scale), eyes.right * 4f);
            ToyWorld.Play("swing", flag.root.position, 0.5f, 0.9f);
        }

        public static void OpenPicker()
        {
            if (Get())
                FlagPicker.Toggle();
        }

        public static void OpenFolder()
        {
            Directory.CreateDirectory(FlagStore.Folder);
            ToyPlayer.OpenFolder(FlagStore.Folder);
        }

        /// <summary>What you carry becomes the flag you picked, and so does every one you take out next.</summary>
        public static void Choose(FlagKind kind)
        {
            FlagStore.Choose(kind);
            bool held = false;
            foreach (Hand hand in hands)
                if (hand.flag != null)
                {
                    held = true;
                    Change(hand.flag, kind);
                }
            if (!held && Worn() != null)
                Change(Worn(), kind);
        }

        private static void Change(PoleFlag flag, FlagKind kind)
        {
            FlagStore.LoadOwn(kind);
            flag.Show(kind);
            FlagNet.Changed(flag);
        }

        /// <summary>The pictures just came in. Flags made before that only knew their color.</summary>
        public static void Redraw()
        {
            foreach (PoleFlag flag in Own)
                if (flag.kind.file == null)
                    Change(flag, FlagStore.Find(flag.kind.code) ?? FlagStore.Chosen);
            foreach (List<PoleFlag> flags in others.Values)
                foreach (PoleFlag flag in flags)
                    if (flag.kind.code != ArtStore.Drawn.code)
                        flag.Show(FlagStore.Find(flag.kind.code) ?? flag.kind);
        }

        public static void RedrawMine()
        {
            foreach (PoleFlag flag in Own)
                if (flag.kind == ArtStore.Drawn)
                    Change(flag, flag.kind);
        }

        public static void RedrawTheirs(int user)
        {
            if (!others.TryGetValue(user, out List<PoleFlag> flags))
                return;
            foreach (PoleFlag flag in flags)
                if (flag.kind.code == ArtStore.Drawn.code)
                    flag.Show(ArtNet.KindOf(user) ?? new FlagKind { code = flag.kind.code, aspect = flag.kind.aspect, color = flag.kind.color });
        }

        #endregion

        #region Others

        public static FlagRecord Describe(PoleFlag flag)
        {
            bool carried = flag.state <= FlagState.Worn;
            bool rests = flag.state >= FlagState.Planted;
            return new FlagRecord
            {
                id = flag.id, state = flag.state, left = flag.left, code = flag.kind.code, color = flag.kind.color, aspect = flag.kind.aspect, size = flag.size, length = flag.length,
                foot = carried ? flag.offset : rests ? flag.resting.foot : flag.root.position, turn = carried ? flag.turn : rests ? flag.resting.turn : flag.root.rotation,
                normal = flag.normal, velocity = flag.velocity, spin = flag.spin
            };
        }

        public static void Seen(int user, FlagRecord record)
        {
            if (!others.TryGetValue(user, out List<PoleFlag> flags))
                others[user] = flags = new List<PoleFlag>();
            PoleFlag flag = null;
            foreach (PoleFlag one in flags)
                if (one.id == record.id)
                    flag = one;
            bool made = flag == null;
            if (made)
            {
                if (flags.Count >= FlagRecord.MostFlags + 3)
                    return;
                flags.Add(flag = new PoleFlag(record.id, FlagStore.Theirs(user, record), record.size, record.length));
            }
            else
            {
                if (flag.size != record.size || flag.length != record.length)
                    flag.Resize(record.size, record.length);
                if (flag.kind.code != record.code || record.code.Length == 0)
                    flag.Show(FlagStore.Theirs(user, record));
            }

            bool landed = !made && record.state >= FlagState.Planted && flag.resting.foot != record.foot;
            flag.state = record.state;
            flag.left = record.left;
            flag.normal = record.normal;
            flag.since = 0f;
            flag.bounces = 0;
            flag.velocity = record.velocity;
            flag.spin = record.spin;
            if (record.state <= FlagState.Worn)
            {
                flag.offset = record.foot;
                flag.turn = record.turn;
                return;
            }
            flag.resting = (record.foot, record.turn);
            flag.Place(record.foot, record.turn, !made && record.state >= FlagState.Planted);
            if (landed && Vector3.Distance(record.foot, ToyPlayer.Head) < 30f)
                ToyWorld.Play("thud", record.foot, 0.5f);
        }

        public static void Lost(int user, ushort id)
        {
            if (!others.TryGetValue(user, out List<PoleFlag> flags))
                return;
            for (int i = flags.Count - 1; i >= 0; i--)
                if (flags[i].id == id)
                {
                    flags[i].Remove();
                    flags.RemoveAt(i);
                }
        }

        public static void Left(int user)
        {
            if (!others.TryGetValue(user, out List<PoleFlag> flags))
                return;
            foreach (PoleFlag flag in flags)
                flag.Remove();
            others.Remove(user);
        }

        private static void Follow(int user, List<PoleFlag> flags, float delta, bool climb)
        {
            Photon.Realtime.Player player = Photon.Pun.PhotonNetwork.InRoom ? Photon.Pun.PhotonNetwork.CurrentRoom.GetPlayer(user) : null;
            VRRig rig = player == null ? null : Extensions.Players.GetVRRigFromPlayer(player);
            foreach (PoleFlag flag in flags)
            {
                if (flag.state <= FlagState.Worn)
                {
                    Vector3 position = default;
                    Quaternion rotation = default;
                    bool there = rig != null;
                    if (there && flag.state == FlagState.Worn)
                        PhoneMount.Waist(rig, out position, out rotation, out _);
                    else if (there)
                        there = ToyPlayer.RigHand(rig, flag.left, out position, out rotation);
                    if (!there)
                    {
                        flag.Hide();
                        continue;
                    }
                    flag.Carry(position, rotation);
                }
                else if (flag.state == FlagState.Flying && flag.since < LostAfter)
                    Fly(flag, delta, false);
                flag.Climb(climb && flag.state == FlagState.Planted);
                flag.Update(delta, WindStrength);
            }
        }

        #endregion
    }
}
