/*
 * ii's Stupid Menu  Modules/Classes/Gore/GoreRip.cs
 * A mod menu for Gorilla Tag with over 2000+ mods
 *
 * Copyright (C) 2027  Goldentrophy Software
 * https://tianjo.cc/goldentrophy/iis.Stupid.Menu
 *
 * Ported from MonkeRip, Copyright (C) 2026 itsreallyhex, GPL-3.0
 * https://github.com/itsreallyhex/MonkeRip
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
using System.Collections.Generic;
using System;
using UnityEngine;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Controls;
using GorillaLocomotion;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Gore
{
    public sealed class Rip : IDisposable
    {
        public static Rip Instance;

        const float PieceWait = 2f;

        sealed class Victim { public VRRig Rig; public readonly BodyState State = new BodyState(); }

        sealed class Grab
        {
            public int Actor; public Part Part; public string Shape;
            public Transform Bone; public Vector3 Local;
            public bool Palm; public float Time;
            public Vector3 Hand, Real;
        }

        sealed class Pair
        {
            public Grab A, B; public bool Outer;
            public int Actor, Puller; public Part Part;
            public float DrawnStart, RealStart, Time;
            public Vector3 Axis;
            public readonly Tension Tension = new Tension();
        }

        sealed class Keep { public int Actor; public Part Part; public bool Palm; public Vector3 At; public float Time; public Rigidbody Piece; public Vector3 PieceAt; }

        public static bool RealPlayers;
        readonly Dictionary<int, Victim> victims = new Dictionary<int, Victim>();
        readonly List<int> restored = new List<int>();
        readonly Dictionary<int, byte> seen = new Dictionary<int, byte>();
        readonly Grab[] grabs = new Grab[2];
        readonly Keep[] keeps = new Keep[2];
        readonly bool[] holdingPiece = new bool[2], wasGripping = new bool[2];
        readonly float[] pressedAt = { -10f, -10f }, smearAt = new float[2];
        readonly List<int> candidates = new List<int>();
        Pair pair, fading;
        int? popped;

        sealed class PiecePull { public Rigidbody Part; public int Puller; public float DrawnStart, RealStart, Time; public readonly Tension Tension = new Tension(); }
        PiecePull piecePull;
        readonly Hits hits = new Hits();
        readonly bool[] gripNow = new bool[2], holdNow = new bool[2];
        readonly int?[] heldActor = new int?[2];
        readonly Vector3[] realNow = new Vector3[2];

        public Rip()
        {
            Instance = this;
            Application.onBeforeRender += DrawStretch;
        }

        public void Tick()
        {
            float now = Time.time;
            restored.Clear();
            foreach (var kv in victims)
            {
                kv.Value.State.Tick(now);
                if (!RealPlayers || ArmUtilities.RigOf(kv.Key) != kv.Value.Rig) restored.Add(kv.Key);
            }
            foreach (int actor in restored) Restore(actor);
            Candidates();
            DetectGrabs(now);
            PullApart(now);
            PullPiece(now);
            for (int h = 0; h < 2; h++)
            {
                gripNow[h] = wasGripping[h];
                holdNow[h] = grabs[h] != null || holdingPiece[h];
                heldActor[h] = grabs[h] != null ? grabs[h].Actor : (int?)null;
                realNow[h] = RealHand(h == 0);
            }
            hits.Tick(ArmUtilities.LocalRig, now, Time.deltaTime, gripNow, holdNow, heldActor, realNow);
        }

        public void LateTick()
        {
            restored.Clear();
            foreach (var kv in victims)
            {
                Apply(kv.Value.Rig, kv.Key, kv.Value.State.Flags);
                if (kv.Value.State.Flags == 0) restored.Add(kv.Key);
            }
            foreach (int actor in restored) Restore(actor);
            foreach (var kv in ArmUtilities.StandIns) Apply(kv.Value, kv.Key, Dummies.FlagsOf(kv.Key));
        }

        void Restore(int actor)
        {
            VRRig rig = victims[actor].Rig;
            victims.Remove(actor);
            seen.Remove(actor);
            for (int h = 0; h < 2; h++) if (grabs[h] != null && grabs[h].Actor == actor) Drop(h, false);
            if (pair != null && pair.Actor == actor) pair = null;
            fading = null;
            BoneNudge.ReleaseAll();
            Wounds.Clear(actor, null);
            if (rig == null) return;
            ArmUtilities.Forget(rig);
            Pieces.SetBodyHidden(rig, false);
            Stains.Forget(rig);
        }

        public void Remove(int actor, Part part, Vector3 at, Vector3 push, bool pulled = false)
        {
            Feel.Torn(at, part, pulled);
            if (part == Part.Body) Pieces.CutAt(ArmUtilities.RigOf(actor), at, push);
            if (Dummies.Is(actor)) Dummies.Lose(actor, part);
            else if (RealPlayers)
            {
                if (!victims.TryGetValue(actor, out Victim victim))
                {
                    VRRig rig = ArmUtilities.RigOf(actor);
                    if (rig == null || rig.isOfflineVRRig || TagRip.Has(rig)) return;
                    victims[actor] = victim = new Victim { Rig = rig };
                }
                seen[actor] = victim.State.Flags;
                victim.State.Lose(part, Time.time);
            }
        }

        void Apply(VRRig rig, int actor, byte flags)
        {
            byte before;
            bool known = seen.TryGetValue(actor, out before);
            byte lost = known ? (byte)(flags & ~before) : (byte)0, back = known ? (byte)(before & ~flags) : (byte)0;
            seen[actor] = flags;
            if (lost != 0) BoneNudge.ReleaseAll();
            Vector3 left = UpperArm(rig, true), right = UpperArm(rig, false);
            for (int p = 0; p < BodyState.PartCount; p++)
            {
                if ((lost & (1 << p)) == 0) continue;
                GameObject[] made = Pieces.Spawn(rig, (Part)p);
                if (p == (int)Part.Head && popped == actor)
                {
                    popped = null;
                    foreach (GameObject piece in made) Object.Destroy(piece);
                }
                else TakePiece(actor, (Part)p, made);
                Blood.Torn(rig, (Part)p, made);
            }
            if (BodyState.Dead(back)) { Wounds.Clear(actor, null); Stains.Clean(rig); }
            else for (int p = 0; p < BodyState.PartCount; p++) if ((back & (1 << p)) != 0) { Wounds.Clear(actor, (Part)p); Stains.CleanPart(rig, (Part)p); }

            bool halved = (flags & BodyState.Halved) != 0, headless = (flags & BodyState.Headless) != 0;
            ArmUtilities.SetHeadShown(rig, !headless);
            ArmUtilities.SetArmShown(rig, true, !BodyState.ArmGone(flags, true), !BodyState.HandGone(flags, true));
            ArmUtilities.SetArmShown(rig, false, !BodyState.ArmGone(flags, false), !BodyState.HandGone(flags, false));
            Pieces.SetBodyHidden(rig, halved);
            if (halved) return;
            if ((lost & BodyState.LeftGone) != 0) Socket(rig, actor, Part.Left, left);
            if ((lost & BodyState.RightGone) != 0) Socket(rig, actor, Part.Right, right);
        }

        static Vector3 UpperArm(VRRig rig, bool left)
        {
            ArmUtilities.ArmBones(rig, left, out Transform upper, out Transform fore, out _);
            return upper != null && fore != null ? Vector3.Lerp(upper.position, fore.position, Tuning.ShoulderCut) : ArmUtilities.Shoulder(rig, left);
        }

        static void Socket(VRRig rig, int actor, Part part, Vector3 at)
        {
            Transform body = ArmUtilities.BodyLeaf(rig);
            if (body == null) return;
            Stains.Repose(rig);
            Wounds.Hit(body, at, at - rig.mainSkin.bounds.center, Tuning.ShoulderWound * ArmUtilities.Scale(rig), actor, part, rig.mainSkin.gameObject.layer);
        }

        void Candidates()
        {
            candidates.Clear();
            candidates.AddRange(Dummies.Actors);
            if (!RealPlayers) return;
            foreach (VRRig rig in Players.ActiveRigs)
                if (rig != null && !rig.isOfflineVRRig && rig.Creator != null && rig.mainSkin != null && !TagRip.Has(rig)) candidates.Add(rig.Creator.ActorNumber);
        }

        public byte FlagsOf(int actor) =>
            Dummies.Is(actor) ? Dummies.FlagsOf(actor) : victims.TryGetValue(actor, out Victim victim) ? victim.State.Flags : (byte)0;

        void DetectGrabs(float now)
        {
            VRRig mine = ArmUtilities.LocalRig;
            if (mine == null) return;
            for (int h = 0; h < 2; h++)
            {
                bool left = h == 0;
                bool gripping = left ? Controllers.leftGrab : Controllers.rightGrab;
                if (gripping && !wasGripping[h]) pressedAt[h] = now;
                wasGripping[h] = gripping;
                if (!gripping) { Drop(h, true); LetGoOfPiece(h); continue; }
                Grab g = grabs[h];
                if (g == null)
                {
                    if (holdingPiece[h]) { HoldPiece(mine, left, h); continue; }
                    if (keeps[h] != null && keeps[h].Piece != null)
                    {
                        HandHold.Hold(left, keeps[h].Piece, keeps[h].PieceAt, HandPoint(mine, left, keeps[h].Palm), Pieces.MassOf(keeps[h].Piece), Pieces.BodiesOf(keeps[h].Piece));
                        holdingPiece[h] = true;
                        continue;
                    }
                    if (keeps[h] != null) { if (now - keeps[h].Time > PieceWait) keeps[h] = null; continue; }
                    if (now - pressedAt[h] <= Tuning.GrabGrace)
                    {
                        grabs[h] = StartGrab(mine, left, now, h);
                        if (grabs[h] == null) PickUp(mine, left, h, now);
                    }
                    continue;
                }
                if (g.Bone == null || ArmUtilities.RigOf(g.Actor) == null || !BodyState.On(FlagsOf(g.Actor), g.Part)) { Drop(h, true); continue; }
                g.Hand = HandPoint(mine, left, g.Palm);
                g.Real = RealHand(left);
                HandHold.Move(left, g.Hand);
            }
        }

        void PullApart(float now)
        {
            float dt = Time.deltaTime;
            Grab a = grabs[0], b = grabs[1];
            Part part = Part.Body; int puller = 1;
            bool same = pair != null && pair.A == a && pair.B == b;
            bool outer = same ? pair.Outer : a != null && b != null && Outer(a, b);
            if (a == null || b == null || a.Actor != b.Actor || !Tension.Pulls(a.Part, b.Part, outer, out part, out puller) || !BodyState.CanLose(FlagsOf(a.Actor), part))
            {
                if (pair != null)
                {
                    fading = pair;
                    pair = null;
                }
                if (fading != null) fading.Tension.Fall(dt);
                return;
            }
            if (!same || pair.Part != part || pair.Puller != puller)
            {
                pair = new Pair
                {
                    A = a, B = b, Outer = outer, Actor = a.Actor, Part = part, Puller = puller, Time = now,
                    DrawnStart = Vector3.Distance(a.Hand, b.Hand), RealStart = Vector3.Distance(a.Real, b.Real)
                };
                fading = null;
                Feel.PullStarted(puller == 0, part == Part.Body);
            }
            Grab pull = grabs[puller], hold = grabs[1 - puller];
            float drawn = Vector3.Distance(a.Hand, b.Hand), real = Vector3.Distance(a.Real, b.Real);
            bool torn = pair.Tension.Step(Tension.Spread(drawn, pair.DrawnStart, real, pair.RealStart, ArmUtilities.Scale(ArmUtilities.LocalRig)), dt);
            pair.Axis = pull.Hand - hold.Hand;
            Feel.Strain(true, pair.Tension.Value);
            Feel.Strain(false, pair.Tension.Value);
            if (!torn) return;

            Vector3 at = Latch(pull), axis = pair.Axis;
            if (part == Part.Body) { Vector3 p = Latch(a), q = Latch(b); at = (p + q) * 0.5f; axis = q - p; }
            Feel.TearPulse(true);
            Feel.TearPulse(false);
            TearOff(pair.Actor, part, at, axis, true);
        }

        void PullPiece(float now)
        {
            Rigidbody a = holdingPiece[0] ? HandHold.Body(true) : null, b = holdingPiece[1] ? HandHold.Body(false) : null;
            int puller = Pieces.LimbPull(a, b);
            if (puller < 0)
            {
                piecePull = null;
                return;
            }
            VRRig mine = ArmUtilities.LocalRig;
            if (mine == null) return;
            Vector3 ha = HandPoint(mine, true, keeps[0] != null && keeps[0].Palm), hb = HandPoint(mine, false, keeps[1] != null && keeps[1].Palm);
            float drawn = Vector3.Distance(ha, hb), real = Vector3.Distance(RealHand(true), RealHand(false));
            Rigidbody part = puller == 0 ? a : b;
            if (piecePull == null || piecePull.Part != part)
            {
                piecePull = new PiecePull { Part = part, Puller = puller, DrawnStart = drawn, RealStart = real, Time = now };
                Feel.PullStarted(puller == 0, false);
            }
            bool torn = piecePull.Tension.Step(Tension.Spread(drawn, piecePull.DrawnStart, real, piecePull.RealStart, ArmUtilities.Scale(mine)), Time.deltaTime);
            Feel.Strain(true, piecePull.Tension.Value);
            Feel.Strain(false, piecePull.Tension.Value);
            if (!torn) return;
            Vector3 at; Part what;
            if (Pieces.TearLimb(part, out at, out what))
            {
                Feel.TearPulse(true);
                Feel.TearPulse(false);
                Feel.Torn(at, what, true);
            }
            piecePull = null;
        }

        public void TearOff(int actor, Part part, Vector3 at, Vector3 axis, bool pulled = false)
        {
            float now = Time.time;
            if (pair != null && pair.Actor == actor) pair = null;
            fading = null;
            for (int i = 0; i < 2; i++)
            {
                Grab held = grabs[i];
                if (held == null || held.Actor != actor || !Tension.Loses(held.Part, part)) continue;
                keeps[i] = new Keep { Actor = held.Actor, Part = part, Palm = held.Palm, At = Latch(held), Time = now };
                Drop(i, false);
            }
            Remove(actor, part, at, axis, pulled);
        }

        /// <summary>Takes a head off without leaving it behind.</summary>
        public void Pop(int actor, Vector3 at, Vector3 axis)
        {
            popped = actor;
            TearOff(actor, Part.Head, at, axis);
        }

        public void TearAt(RaycastHit hit)
        {
            Vector3 push = hit.normal;
            Impact mark = hit.rigidbody != null ? hit.rigidbody.GetComponent<Impact>() : null;
            if (mark != null && mark.Piece != null)
            {
                if (!Pieces.TearLimb(hit.rigidbody, out Vector3 from, out Part limb)) return;
                Feel.Torn(from, limb, true);
                return;
            }

            VRRig rig = mark == null && RealPlayers && hit.collider != null ? hit.collider.GetComponentInParent<VRRig>() : null;
            if (mark == null && (rig == null || rig.isOfflineVRRig || rig.Creator == null || TagRip.Has(rig))) return;
            int actor = mark != null ? mark.Actor : rig.Creator.ActorNumber;
            rig = ArmUtilities.RigOf(actor);
            if (rig == null || !ArmUtilities.Nearest(hit.point, rig, FlagsOf(actor), out ArmUtilities.Hit best)) return;
            TearOff(actor, best.Part, hit.point, best.Part == Part.Body ? rig.transform.up : push, true);
        }

        public void RestoreAll()
        {
            foreach (int actor in new List<int>(victims.Keys)) Restore(actor);
        }

        static bool Outer(Grab a, Grab b)
        {
            if (a.Part == Part.Body || b.Part == Part.Body || a.Bone == null || b.Bone == null) return false;
            VRRig rig = ArmUtilities.RigOf(a.Actor);
            if (rig == null) return false;
            Vector3 root = ArmUtilities.Root(rig, a.Part);
            return Vector3.Distance(a.Bone.TransformPoint(a.Local), root) > Vector3.Distance(b.Bone.TransformPoint(b.Local), root);
        }

        void TakePiece(int actor, Part part, GameObject[] pieces)
        {
            VRRig mine = ArmUtilities.LocalRig;
            var taken = new List<Rigidbody>();
            for (int h = 0; h < 2 && mine != null; h++)
            {
                Keep keep = keeps[h];
                if (keep == null || keep.Actor != actor || keep.Part != part || holdingPiece[h] || keep.Piece != null) continue;
                Rigidbody best = null;
                Vector3 bestAt = keep.At;
                float bestDistance = float.MaxValue, bestScore = float.MaxValue;
                foreach (var piece in pieces)
                {
                    var body = piece != null ? piece.GetComponent<Rigidbody>() : null;
                    if (body == null || (pieces.Length > 1 && taken.Contains(body))) continue;
                    Vector3 at = piece.GetComponent<Collider>().ClosestPoint(keep.At);
                    float d = Vector3.Distance(at, keep.At);
                    float score = part == Part.Body ? Vector3.Distance(piece.GetComponent<Collider>().bounds.center, keep.At) : d;
                    if (score < bestScore) { bestScore = score; bestDistance = d; best = body; bestAt = at; }
                }
                if (best == null) continue;
                taken.Add(best);
                bool left = h == 0;
                keep.Piece = best;
                keep.PieceAt = bestAt;
                Stains.Hit(mine, ArmUtilities.Palm(mine, left), Tuning.PalmStain * ArmUtilities.Scale(mine), 0.7f);
            }
        }

        void HoldPiece(VRRig mine, bool left, int h)
        {
            Vector3 hand = HandPoint(mine, left, keeps[h] != null && keeps[h].Palm);
            HandHold.Move(left, hand);
            Rigidbody held = HandHold.Body(left);
            if (held == null) { LetGoOfPiece(h); return; }
            if (Time.time >= smearAt[h]) { smearAt[h] = Time.time + 1.5f; Stains.Hit(mine, ArmUtilities.Palm(mine, left), Tuning.PalmStain * ArmUtilities.Scale(mine), 0.12f); }
            float far = Vector3.Distance(held.worldCenterOfMass, hand);
            if (far <= Tuning.DropDistance * ArmUtilities.Scale(mine)) return;
            LetGoOfPiece(h);
        }

        void PickUp(VRRig mine, bool left, int h, float now)
        {
            Vector3 wrist = ArmUtilities.Hand(mine, left), palm = ArmUtilities.Palm(mine, left);
            Rigidbody body; Vector3 at; bool byPalm;
            if (!Pieces.Nearest(wrist, palm, Tuning.GrabReach * ArmUtilities.Scale(mine), out body, out at, out byPalm)) return;
            Pieces.Wake(body);
            HandHold.Hold(left, body, at, byPalm ? palm : wrist, Pieces.MassOf(body), Pieces.BodiesOf(body));
            holdingPiece[h] = true;
            keeps[h] = new Keep { Palm = byPalm, At = at, Time = now };
            Feel.PickedUp(left, at);
        }

        void LetGoOfPiece(int h)
        {
            keeps[h] = null;
            if (!holdingPiece[h]) return;
            bool left = h == 0;
            holdingPiece[h] = false;
            Rigidbody held = HandHold.Body(left);
            VRRig mine = ArmUtilities.LocalRig;
            HandHold.Release(left);
            if (held != null && mine != null)
            {
                Pieces.Throw(held, ArmUtilities.Hand(mine, left));
                Feel.PutDown(left, held.worldCenterOfMass);
            }
            else Feel.Released(left);
        }

        Vector3 Latch(Grab g)
        {
            Vector3 p = g.Bone.TransformPoint(g.Local);
            VRRig rig = g.Part == Part.Body ? null : ArmUtilities.RigOf(g.Actor);
            return rig == null ? p : p - BoneNudge.Applied(ArmUtilities.TearBone(rig, g.Part));
        }

        static Vector3 HandPoint(VRRig rig, bool left, bool palm) => palm ? ArmUtilities.Palm(rig, left) : ArmUtilities.Hand(rig, left);

        static Vector3 RealHand(bool left)
        {
            if (!ToyPlayer.Ready) return Vector3.zero;
            GTPlayer player = References.Player;
            Transform c = player.GetControllerTransform(left);
            return c == null ? Vector3.zero : c.position + c.rotation * player.GetHandOffset(left) * player.scale;
        }

        void Drop(int h, bool sound)
        {
            Grab g = grabs[h];
            if (g == null) return;
            grabs[h] = null;
            HandHold.Release(h == 0);
            if (sound) Feel.Released(h == 0);
        }

        Grab StartGrab(VRRig mine, bool left, float now, int h)
        {
            Vector3 wrist = ArmUtilities.Hand(mine, left), palm = ArmUtilities.Palm(mine, left);
            var best = new ArmUtilities.Hit { Distance = float.MaxValue, Rank = float.MaxValue };
            int bestActor = 0;
            bool bestPalm = false;
            float reach = 0f;
            foreach (int actor in candidates)
            {
                VRRig rig = ArmUtilities.RigOf(actor);
                if (rig == null) continue;
                byte flags = FlagsOf(actor);
                for (int i = 0; i < 2; i++)
                {
                    ArmUtilities.Hit hit;
                    if (!ArmUtilities.Nearest(i == 0 ? wrist : palm, rig, flags, out hit) || hit.Rank >= best.Rank) continue;
                    best = hit; bestActor = actor; bestPalm = i == 1;
                    reach = Tuning.GrabReach * ArmUtilities.Scale(rig);
                }
            }
            if (best.Bone == null || best.Distance >= reach)
            {
                return null;
            }
            Vector3 hand = bestPalm ? palm : wrist;
            var g = new Grab
            {
                Actor = bestActor, Part = best.Part, Shape = best.Shape, Bone = best.Bone, Palm = bestPalm, Time = now,
                Local = best.Bone.InverseTransformPoint(best.Point), Hand = hand, Real = RealHand(left)
            };
            Feel.Grabbed(left, hand);
            if (Dummies.Is(bestActor)) Dummies.Grab(bestActor, best, left, hand);
            return g;
        }

        void DrawStretch()
        {
            try
            {
                Pair p = pair ?? fading;
                if (p != null && p.Tension.Value > 0f) Draw(p);
                else fading = null;
                BoneNudge.ReleaseUntouched();
            }
            catch (Exception e) { Logs.LogError($"Gore stretch: {e.Message}"); fading = pair = null; }
        }

        static void Draw(Pair p)
        {
            VRRig rig = ArmUtilities.RigOf(p.Actor);
            if (rig == null || p.Axis.sqrMagnitude < 1e-8f) return;
            float s = p.Tension.Value, k = Tuning.ArmStretch * s;
            if (p.Part == Part.Body) { BoneNudge.Stretch(ArmUtilities.BodyLeaf(rig), p.Axis, Tuning.BodyStretch * s); return; }
            if (p.Part == Part.Head) { BoneNudge.Nudge(ArmUtilities.HeadBone(rig), p.Axis.normalized * (Tuning.NeckOut * ArmUtilities.Scale(rig) * s)); return; }
            bool left = BodyState.IsLeft(p.Part), elbow = BodyState.IsForearm(p.Part);
            Transform upper, fore, hand, upperSkin, foreSkin;
            ArmUtilities.ArmBones(rig, left, out upper, out fore, out hand);
            ArmUtilities.ArmLeaves(rig, left, out upperSkin, out foreSkin);
            if (upper == null || fore == null || hand == null) return;
            Vector3 upperLength = fore.position - upper.position, foreLength = hand.position - fore.position;
            Vector3 joint = p.Axis.normalized * (Tuning.ShoulderOut * (upperLength.magnitude + foreLength.magnitude) * s);
            BoneNudge.Nudge(ArmUtilities.TearBone(rig, p.Part), joint);
            if (!elbow)
            {
                BoneNudge.Stretch(upperSkin, upperLength, k);
                BoneNudge.Nudge(fore, upperLength * k);
            }
            BoneNudge.Stretch(foreSkin, foreLength, k);
            BoneNudge.Nudge(hand, joint + foreLength * k + (elbow ? Vector3.zero : upperLength * k));
        }

        public void Dispose()
        {
            Application.onBeforeRender -= DrawStretch;
            RestoreAll();
            HandHold.Release(true);
            HandHold.Release(false);
            BoneNudge.ReleaseAll();
            Wounds.ClearAll();
            Pieces.Clear();
            Hits.Instance = null;
            ArmUtilities.ShowAll();
            Instance = null;
        }
    }

    public sealed class Tension
    {
        public float Value { get; private set; }
        public float Peak { get; private set; }
        public float SpreadPeak { get; private set; }

        public bool Step(float spread, float dt)
        {
            SpreadPeak = Math.Max(SpreadPeak, spread);
            float target = Math.Min(1f, Math.Max(0f, spread / Tuning.TearSpread));
            Value += (target - Value) * (1f - (float)Math.Exp(-Tuning.StrainRise * dt));
            Peak = Math.Max(Peak, Value);
            return spread >= Tuning.TearSpread;
        }

        public void Fall(float dt) => Value = Math.Max(0f, Value - Tuning.StrainFall * dt);

        public static float Spread(float drawnNow, float drawnStart, float realNow, float realStart, float scale) =>
            Math.Max(0f, Math.Max(drawnNow - drawnStart, realNow - realStart)) / Math.Max(1e-4f, scale);

        public static bool Pulls(Part a, Part b, bool aOuter, out Part pulled, out int puller)
        {
            pulled = Part.Body;
            puller = 1;
            if (a == Part.Body) { pulled = b; puller = 1; return true; }
            if (b == Part.Body) { pulled = a; puller = 0; return true; }
            if (a == Part.Head || b == Part.Head)
            {
                if (a != b) return false;
                pulled = Part.Head;
                puller = aOuter ? 0 : 1;
                return true;
            }
            if (BodyState.IsLeft(a) != BodyState.IsLeft(b)) return false;
            if (a != b) { puller = BodyState.IsForearm(a) ? 0 : 1; pulled = puller == 0 ? a : b; return true; }
            pulled = a;
            puller = aOuter ? 0 : 1;
            return true;
        }

        public static bool Loses(Part held, Part torn) =>
            torn == Part.Body || held == torn
            || (BodyState.IsArm(torn) && !BodyState.IsForearm(torn) && BodyState.IsForearm(held) && BodyState.IsLeft(held) == BodyState.IsLeft(torn));
    }

    public static class HandHold
    {
        sealed class Grip
        {
            public Rigidbody Anchor, Body; public Rigidbody[] All; public ConfigurableJoint Joint; public float Since;
            public Vector3 Target, Before; public Quaternion Turn, TurnBefore; public float At, BeforeAt;
        }

        static readonly Grip[] holds = new Grip[2];

        public static bool Holding(bool left) { Grip h = holds[left ? 0 : 1]; return h != null && h.Body != null; }

        public static Rigidbody Body(bool left) { Grip h = holds[left ? 0 : 1]; return h != null ? h.Body : null; }

        public static float HeldFor(bool left) { Grip h = holds[left ? 0 : 1]; return h != null ? Time.time - h.Since : 0f; }

        public static bool Holds(Rigidbody body) => body != null && ((holds[0] != null && holds[0].Body == body) || (holds[1] != null && holds[1].Body == body));

        public static void Hold(bool left, Rigidbody body, Vector3 at, Vector3 hand, float mass, Rigidbody[] all)
        {
            Release(left);
            Ground.Held(all, true);
            Quaternion turn = Turn(left);
            var go = new GameObject("iiMenu_Gore hand anchor");
            go.transform.SetPositionAndRotation(hand, turn);
            var anchor = go.AddComponent<Rigidbody>();
            anchor.isKinematic = true;
            body.isKinematic = false;
            var joint = body.gameObject.AddComponent<ConfigurableJoint>();
            joint.autoConfigureConnectedAnchor = false;
            joint.connectedBody = anchor;
            joint.anchor = body.transform.InverseTransformPoint(at);
            joint.connectedAnchor = Quaternion.Inverse(turn) * (at - hand);
            float m = Mathf.Max(0.1f, mass), w = Tuning.HoldRate;
            var drive = new JointDrive { positionSpring = m * w * w, positionDamper = 2f * m * w * Tuning.HoldDamping, maximumForce = m * Tuning.HoldMaxAccel };
            joint.xDrive = joint.yDrive = joint.zDrive = drive;
            float r = Mathf.Max(Tuning.HoldTurnArm, Vector3.Distance(at, body.worldCenterOfMass)), wt = Tuning.HoldTurnRate, inertia = m * r * r;
            joint.rotationDriveMode = RotationDriveMode.Slerp;
            joint.slerpDrive = new JointDrive { positionSpring = inertia * wt * wt, positionDamper = 2f * inertia * wt * Tuning.HoldTurnDamping, maximumForce = inertia * wt * wt };
            holds[left ? 0 : 1] = new Grip { Anchor = anchor, Body = body, All = all, Joint = joint, Since = Time.time,
                Target = hand, Before = hand, Turn = turn, TurnBefore = turn, At = Time.time, BeforeAt = Time.time };
        }

        static Quaternion Turn(bool left)
        {
            VRRig mine = ArmUtilities.LocalRig;
            return mine != null ? ArmUtilities.HandTurn(mine, left) : Quaternion.identity;
        }

        public static void Move(bool left, Vector3 hand)
        {
            Grip h = holds[left ? 0 : 1];
            if (h == null || Time.time <= h.At) return;
            h.Before = h.Target; h.TurnBefore = h.Turn; h.BeforeAt = h.At;
            h.Target = hand; h.Turn = Turn(left); h.At = Time.time;
        }

        static float Ahead(Grip h)
        {
            float span = h.At - h.BeforeAt;
            if (span < 1e-4f) return 1f;
            if ((h.Target - h.Before).magnitude / span > 15f || Quaternion.Angle(h.TurnBefore, h.Turn) * Mathf.Deg2Rad / span > 20f) return 1f;
            return Mathf.Clamp(1f + (Time.fixedTime - h.At) / span, 1f, 2f);
        }

        public static void Release(bool left)
        {
            Grip h = holds[left ? 0 : 1];
            if (h == null) return;
            if (h.Joint != null) Object.Destroy(h.Joint);
            if (h.Anchor != null) Object.Destroy(h.Anchor.gameObject);
            holds[left ? 0 : 1] = null;
            Grip other = holds[left ? 1 : 0];
            bool stillHeld = false;
            if (other != null) foreach (var b in h.All) stillHeld |= b != null && System.Array.IndexOf(other.All, b) >= 0;
            if (!stillHeld) Ground.Held(h.All, false);
        }

        public static void FixedTick()
        {
            float glide = Mathf.Exp(-Tuning.GlideRate * Time.fixedDeltaTime);
            for (int i = 0; i < 2; i++)
            {
                Grip h = holds[i];
                if (h == null || h.Anchor == null) continue;
                float k = Ahead(h);
                h.Anchor.MovePosition(Vector3.LerpUnclamped(h.Before, h.Target, k));
                h.Anchor.MoveRotation(Quaternion.SlerpUnclamped(h.TurnBefore, h.Turn, k));
                if (h.Joint != null) h.Joint.connectedAnchor *= glide;
            }
        }
    }
}
