/*
 * ii's Stupid Menu  Modules/Classes/Gore/GoreBody.cs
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
using UnityEngine;
using iiMenu.Core;
using iiMenu.Extensions;

namespace iiMenu.Modules.Classes.Gore
{
    public enum Part : byte { Left, Right, Body, LeftForearm, RightForearm, Head }

    public sealed class BodyState
    {
        public const byte LeftGone = 1, RightGone = 2, Halved = 4, LeftForearm = 8, RightForearm = 16, Headless = 32, All = 63;
        public const byte PartCount = 6;
        public const float RegrowSeconds = 15f, RespawnSeconds = 5f;

        readonly float[] back = new float[PartCount];

        public byte Flags { get; private set; }

        public bool Has(byte flag) => (Flags & flag) != 0;

        public bool CanLose(Part part) => CanLose(Flags, part);

        public static byte FlagOf(Part p) => (byte)(1 << (int)p);
        public static Part Arm(bool left) => left ? Part.Left : Part.Right;
        public static Part Forearm(bool left) => left ? Part.LeftForearm : Part.RightForearm;
        public static bool IsForearm(Part p) => p == Part.LeftForearm || p == Part.RightForearm;
        public static bool IsLeft(Part p) => p == Part.Left || p == Part.LeftForearm;
        public static bool IsArm(Part p) => p != Part.Body && p != Part.Head;

        public static bool Dead(byte f) => (f & (Halved | Headless)) != 0;

        public static bool ArmGone(byte f, bool left) => (f & (Halved | FlagOf(Arm(left)))) != 0;

        public static bool HandGone(byte f, bool left) => ArmGone(f, left) || (f & FlagOf(Forearm(left))) != 0;

        public static bool On(byte flags, Part part)
        {
            if (part == Part.Body) return (flags & Halved) == 0;
            if (part == Part.Head) return !Dead(flags);
            bool left = IsLeft(part);
            return IsForearm(part) ? !HandGone(flags, left) : !ArmGone(flags, left);
        }

        public static bool CanLose(byte flags, Part part) => (flags & Halved) == 0 && On(flags, part);

        public bool Lose(Part part, float now)
        {
            if (!CanLose(part)) return false;
            Flags |= FlagOf(part);
            back[(int)part] = now + (IsArm(part) ? RegrowSeconds : RespawnSeconds);
            if (part == Part.Left || part == Part.Right) Flags &= (byte)~FlagOf(Forearm(part == Part.Left));
            return true;
        }

        public bool Tick(float now)
        {
            byte before = Flags;
            if (Dead(Flags))
            {
                Part killed = Has(Halved) ? Part.Body : Part.Head;
                if (now >= back[(int)killed]) Flags = 0;
            }
            else
                for (int p = 0; p < PartCount; p++)
                    if (IsArm((Part)p) && (Flags & (1 << p)) != 0 && now >= back[p]) Flags &= (byte)~(1 << p);
            return Flags != before;
        }

    }

    public static class Shapes
    {
        public static Vector3 ClosestOnSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float t = ab.sqrMagnitude < 1e-6f ? 0f : Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude);
            return a + ab * t;
        }

        public static float CapsuleDistance(Vector3 p, Vector3 a, Vector3 b, float radius) =>
            Vector3.Distance(p, ClosestOnSegment(p, a, b)) - radius;

        public static float Rank(float distance, float radius) => distance < 0f ? distance / Mathf.Max(1e-4f, radius) : distance;

        public static Vector3 CapsuleSurface(Vector3 p, Vector3 a, Vector3 b, float radius)
        {
            Vector3 c = ClosestOnSegment(p, a, b), outward = p - c;
            return outward.magnitude <= radius ? p : c + outward.normalized * radius;
        }
    }

    public static class ArmUtilities
    {
        const float HiddenScale = 0.0001f;

        sealed class Limbs
        {
            public Transform ShoulderL, UpperL, ForeL, HandL, ShoulderR, UpperR, ForeR, HandR, BodyLeaf, UpperLeafL, ForeLeafL, UpperLeafR, ForeLeafR, Head, HeadLeaf;
            public Vector3 HeadCenter; public float HeadRadius;
            public float HeadWorldScale = 1f;
        }

        static readonly Dictionary<VRRig, Limbs> limbs = new Dictionary<VRRig, Limbs>();
        static readonly Dictionary<Transform, Vector3> hidden = new Dictionary<Transform, Vector3>();

        public static readonly Dictionary<int, VRRig> StandIns = new Dictionary<int, VRRig>();

        public static int LocalActor => NetworkSystem.Instance != null ? NetworkSystem.Instance.LocalPlayerID : -1;

        public static VRRig LocalRig => ToyPlayer.Ready ? References.LocalRig : null;

        public static VRRig RigOf(int actor)
        {
            if (actor == LocalActor) return LocalRig;
            VRRig standIn;
            if (StandIns.TryGetValue(actor, out standIn)) return standIn;
            foreach (VRRig rig in Players.ActiveRigs)
                if (rig != null && !rig.isOfflineVRRig && rig.Creator != null && rig.Creator.ActorNumber == actor)
                    return rig;
            return null;
        }

        public static int ActorOf(VRRig rig) => rig == LocalRig ? LocalActor : rig.Creator != null ? rig.Creator.ActorNumber : -1;

        public static float Scale(VRRig rig) => Mathf.Max(0.2f, rig.scaleFactor);

        public static Vector3 Hand(VRRig rig, bool left) => (left ? rig.leftHand : rig.rightHand).rigTarget.position;

        public static Quaternion HandTurn(VRRig rig, bool left) => (left ? rig.leftHand : rig.rightHand).rigTarget.rotation;

        public static Transform ShoulderBone(VRRig rig, bool left) => left ? Of(rig).ShoulderL : Of(rig).ShoulderR;

        public static Vector3 Shoulder(VRRig rig, bool left)
        {
            Transform s = ShoulderBone(rig, left);
            return s != null ? s.position : rig.transform.position;
        }

        public static Transform HandBone(VRRig rig, bool left) => left ? Of(rig).HandL : Of(rig).HandR;

        public static Transform ForearmBone(VRRig rig, bool left) => left ? Of(rig).ForeL : Of(rig).ForeR;

        public static Transform BodyLeaf(VRRig rig) => Of(rig).BodyLeaf;

        public static Transform HeadBone(VRRig rig) => Of(rig).Head;

        public static bool HeadShape(VRRig rig, out Vector3 center, out float radius)
        {
            Limbs l = Of(rig);
            center = Vector3.zero; radius = 0f;
            if (l.HeadLeaf == null || l.HeadRadius <= 0f) return false;
            center = l.HeadLeaf.TransformPoint(l.HeadCenter);
            radius = l.HeadRadius * l.HeadLeaf.lossyScale.x;
            if (!hidden.ContainsKey(l.Head)) l.HeadWorldScale = l.HeadLeaf.lossyScale.x;
            return true;
        }

        public static Transform TearBone(VRRig rig, Part part) =>
            part == Part.Body ? null : part == Part.Head ? HeadBone(rig)
            : BodyState.IsForearm(part) ? ForearmBone(rig, BodyState.IsLeft(part)) : ShoulderBone(rig, BodyState.IsLeft(part));

        public static Vector3 Neck(VRRig rig)
        {
            Limbs l = Of(rig);
            if (l.Head != null && l.HeadLeaf != null && l.HeadRadius > 0f && hidden.ContainsKey(l.Head))
                return Unhidden(l.Head, l.HeadLeaf, l.HeadCenter) - rig.transform.up * (l.HeadRadius * l.HeadWorldScale);
            Vector3 c; float r;
            return HeadShape(rig, out c, out r) ? c - rig.transform.up * r : rig.transform.position;
        }

        public static float HeadSize(VRRig rig) { Limbs l = Of(rig); return l.HeadRadius * l.HeadWorldScale; }

        public static Vector3 ArmRoot(VRRig rig, bool left)
        {
            Limbs l = Of(rig);
            Transform s = left ? l.ShoulderL : l.ShoulderR, u = left ? l.UpperL : l.UpperR;
            return u == null ? Shoulder(rig, left) : Unhidden(s, u, Vector3.zero);
        }

        static Vector3 Unhidden(Transform bone, Transform under, Vector3 local)
        {
            Vector3 scale;
            if (bone == null || bone.parent == null || !hidden.TryGetValue(bone, out scale)) return under.TransformPoint(local);
            Vector3 p = local;
            Transform t = under;
            for (; t != null && t != bone; t = t.parent) p = t.localPosition + t.localRotation * Vector3.Scale(t.localScale, p);
            if (t == null) return under.TransformPoint(local);
            return bone.parent.TransformPoint(bone.localPosition + bone.localRotation * Vector3.Scale(scale, p));
        }

        public static Vector3 Root(VRRig rig, Part part) => part == Part.Head ? Neck(rig) : Shoulder(rig, BodyState.IsLeft(part));

        public static void ArmBones(VRRig rig, bool left, out Transform upper, out Transform fore, out Transform hand)
        {
            Limbs l = Of(rig);
            upper = left ? l.UpperL : l.UpperR;
            fore = left ? l.ForeL : l.ForeR;
            hand = left ? l.HandL : l.HandR;
        }

        public static void ArmLeaves(VRRig rig, bool left, out Transform upper, out Transform fore)
        {
            Limbs l = Of(rig);
            upper = left ? l.UpperLeafL : l.UpperLeafR;
            fore = left ? l.ForeLeafL : l.ForeLeafR;
        }

        public static Vector3 Palm(VRRig rig, bool left)
        {
            Transform t = (left ? rig.leftHand : rig.rightHand).rigTarget;
            return t.position + t.up * (Tuning.PalmOffset * Scale(rig));
        }

        public struct Hit { public Part Part; public string Shape; public Transform Bone; public Vector3 Point; public float Distance, Rank; }

        public static bool Nearest(Vector3 p, VRRig rig, byte flags, out Hit best)
        {
            best = new Hit { Distance = float.MaxValue, Rank = float.MaxValue };
            for (byte i = 0; i < BodyState.PartCount; i++)
                if (BodyState.On(flags, (Part)i)) NearestOn(p, rig, (Part)i, ref best);
            return best.Bone != null;
        }

        static void NearestOn(Vector3 p, VRRig rig, Part part, ref Hit best)
        {
            float k = Scale(rig);
            Limbs l = Of(rig);
            if (part == Part.Head)
            {
                Vector3 hc; float hr;
                if (l.Head != null && HeadShape(rig, out hc, out hr)) Consider(ref best, p, part, "head", l.Head, hc, hc, hr);
                return;
            }
            if (part == Part.Body)
            {
                if (rig.mainSkin == null || rig.mainSkin.sharedMesh == null) return;
                Vector3 c; float r, h;
                Torso(rig.mainSkin, out c, out r, out h);
                Vector3 up = rig.transform.up, half = up * Mathf.Max(0f, h * 0.5f - r), top = c + half;
                if (l.Head != null && l.HeadRadius > 0f) top = c + up * Mathf.Clamp(Vector3.Dot(Neck(rig) - c, up) - r, -half.magnitude, half.magnitude);
                Consider(ref best, p, part, "torso", rig.mainSkin.transform, c - half, top, r);
                return;
            }
            bool left = BodyState.IsLeft(part);
            Transform upper = left ? l.UpperL : l.UpperR, fore = left ? l.ForeL : l.ForeR, hand = left ? l.HandL : l.HandR;
            if (upper == null || fore == null || hand == null) return;
            if (!BodyState.IsForearm(part)) { Consider(ref best, p, part, "upper arm", upper, upper.position, fore.position, Tuning.UpperArmRadius * k); return; }
            Vector3 fingers = hand.position + (hand.position - fore.position).normalized * (Tuning.HandLength * k);
            Consider(ref best, p, part, "forearm", fore, fore.position, fingers, Tuning.ForearmRadius * k);
        }

        static void Consider(ref Hit best, Vector3 p, Part part, string shape, Transform bone, Vector3 a, Vector3 b, float r)
        {
            float d = Shapes.CapsuleDistance(p, a, b, r), rank = Shapes.Rank(d, r);
            if (rank < best.Rank)
                best = new Hit { Part = part, Shape = shape, Bone = bone, Point = Shapes.CapsuleSurface(p, a, b, r), Distance = d, Rank = rank };
        }

        public static void Torso(SkinnedMeshRenderer skin, out Vector3 center, out float radius, out float height)
        {
            Bounds mb = skin.sharedMesh.bounds;
            Vector3 size = Vector3.Scale(mb.size, skin.transform.lossyScale);
            center = skin.transform.TransformPoint(mb.center);
            radius = Mathf.Clamp(Mathf.Min(size.x, size.z) * 0.35f, 0.1f, 0.3f);
            height = Mathf.Clamp(size.y * 0.9f, 0.4f, 1.2f);
        }

        public static void SetArmShown(VRRig rig, bool left, bool arm, bool forearm)
        {
            Limbs l = Of(rig);
            SetShown(left ? l.ShoulderL : l.ShoulderR, arm);
            SetShown(left ? l.ForeL : l.ForeR, forearm);
            SetShown(left ? l.HandL : l.HandR, arm && forearm);
        }

        public static void SetHeadShown(VRRig rig, bool shown) => SetShown(Of(rig).Head, shown);

        public static void ShowHidden(bool show)
        {
            foreach (var kv in hidden) if (kv.Key != null) kv.Key.localScale = show ? kv.Value : Vector3.one * HiddenScale;
        }

        public static bool Gone(Transform bone)
        {
            for (Transform t = bone; t != null; t = t.parent) if (hidden.ContainsKey(t)) return true;
            return false;
        }

        public static void Forget(VRRig rig)
        {
            if (rig != null)
            {
                SetHeadShown(rig, true);
                SetArmShown(rig, true, true, true);
                SetArmShown(rig, false, true, true);
            }
            limbs.Remove(rig);
        }

        public static void ShowAll()
        {
            foreach (var kv in hidden) if (kv.Key != null) kv.Key.localScale = kv.Value;
            hidden.Clear();
            limbs.Clear();
        }

        static void SetShown(Transform t, bool shown)
        {
            if (t == null) return;
            Vector3 scale;
            bool isHidden = hidden.TryGetValue(t, out scale);
            if (shown && isHidden) { t.localScale = scale; hidden.Remove(t); }
            else if (!shown && !isHidden) { hidden[t] = t.localScale; t.localScale = Vector3.one * HiddenScale; }
        }

        static Limbs Of(VRRig rig)
        {
            Limbs l;
            if (limbs.TryGetValue(rig, out l) && l.ShoulderL != null) return l;
            l = new Limbs();
            if (rig.mainSkin != null)
                foreach (Transform b in rig.mainSkin.bones)
                {
                    if (b == null || b.parent == null) continue;
                    switch (b.name)
                    {
                        case "shoulder.L_new": l.ShoulderL = b.parent; break;
                        case "upper_arm.L_new": l.UpperL = b.parent; l.UpperLeafL = b; break;
                        case "forearm.L_new": l.ForeL = b.parent; l.ForeLeafL = b; break;
                        case "hand.L_new": l.HandL = b.parent; break;
                        case "shoulder.R_new": l.ShoulderR = b.parent; break;
                        case "upper_arm.R_new": l.UpperR = b.parent; l.UpperLeafR = b; break;
                        case "forearm.R_new": l.ForeR = b.parent; l.ForeLeafR = b; break;
                        case "hand.R_new": l.HandR = b.parent; break;
                        case "body_new": l.BodyLeaf = b; break;
                        case "head_new": l.Head = b.parent; l.HeadLeaf = b; break;
                    }
                }
            MeasureHead(rig.mainSkin, l);
            limbs[rig] = l;
            return l;
        }

        static void MeasureHead(SkinnedMeshRenderer skin, Limbs l)
        {
            Mesh mesh = skin != null ? skin.sharedMesh : null;
            if (mesh == null || !mesh.isReadable || l.HeadLeaf == null) return;
            int head = System.Array.IndexOf(skin.bones, l.HeadLeaf);
            Matrix4x4[] binds = mesh.bindposes;
            if (head < 0 || head >= binds.Length) return;
            Vector3[] v = mesh.vertices;
            BoneWeight[] w = mesh.boneWeights;
            var points = new List<Vector3>();
            for (int i = 0; i < v.Length && i < w.Length; i++)
                if (Heaviest(w[i]) == head) points.Add(binds[head].MultiplyPoint3x4(v[i]));
            if (points.Count < 8) return;
            Vector3 sum = Vector3.zero;
            foreach (var p in points) sum += p;
            l.HeadCenter = sum / points.Count;
            float d = 0f;
            foreach (var p in points) d += Vector3.Distance(p, l.HeadCenter);
            l.HeadRadius = d / points.Count;
        }

        public static int Heaviest(BoneWeight w)
        {
            int best = w.boneIndex0; float bw = w.weight0;
            if (w.weight1 > bw) { best = w.boneIndex1; bw = w.weight1; }
            if (w.weight2 > bw) { best = w.boneIndex2; bw = w.weight2; }
            if (w.weight3 > bw) best = w.boneIndex3;
            return best;
        }
    }

    public static class BoneNudge
    {
        sealed class Entry { public Vector3 Rest, Written; public bool Touched; }

        static readonly Dictionary<Transform, Entry> moved = new Dictionary<Transform, Entry>(), scaled = new Dictionary<Transform, Entry>();
        static readonly List<Transform> done = new List<Transform>();

        public static void Nudge(Transform t, Vector3 worldOffset)
        {
            if (t == null || t.parent == null) return;
            Vector3 rest = Rest(moved, t, t.localPosition);
            t.localPosition = rest + t.parent.InverseTransformVector(worldOffset);
            Wrote(moved, t, t.localPosition);
        }

        public static void Stretch(Transform t, Vector3 worldAxis, float amount)
        {
            if (t == null || worldAxis.sqrMagnitude < 1e-8f) return;
            Vector3 rest = Rest(scaled, t, t.localScale), v = t.InverseTransformDirection(worldAxis), s = rest;
            float ax = Mathf.Abs(v.x), ay = Mathf.Abs(v.y), az = Mathf.Abs(v.z);
            if (ax >= ay && ax >= az) s.x *= 1f + amount; else if (ay >= az) s.y *= 1f + amount; else s.z *= 1f + amount;
            t.localScale = s;
            Wrote(scaled, t, s);
        }

        public static Vector3 Applied(Transform t)
        {
            Entry e;
            if (t == null || !moved.TryGetValue(t, out e) || !Same(t.localPosition, e.Written)) return Vector3.zero;
            return t.parent.TransformVector(e.Written - e.Rest);
        }

        public static void ReleaseUntouched()
        {
            Sweep(moved, false);
            Sweep(scaled, true);
        }

        public static void ReleaseAll()
        {
            foreach (var kv in moved) Restore(kv.Key, kv.Value, false);
            foreach (var kv in scaled) Restore(kv.Key, kv.Value, true);
            moved.Clear();
            scaled.Clear();
        }

        static Vector3 Rest(Dictionary<Transform, Entry> map, Transform t, Vector3 now)
        {
            Entry e;
            if (!map.TryGetValue(t, out e)) { e = new Entry { Rest = now }; map[t] = e; }
            else if (!Same(now, e.Written)) e.Rest = now;
            return e.Rest;
        }

        static void Wrote(Dictionary<Transform, Entry> map, Transform t, Vector3 value)
        {
            Entry e = map[t];
            e.Written = value;
            e.Touched = true;
        }

        static void Sweep(Dictionary<Transform, Entry> map, bool scale)
        {
            done.Clear();
            foreach (var kv in map)
            {
                if (kv.Value.Touched) { kv.Value.Touched = false; continue; }
                Restore(kv.Key, kv.Value, scale);
                done.Add(kv.Key);
            }
            foreach (var t in done) map.Remove(t);
        }

        static void Restore(Transform t, Entry e, bool scale)
        {
            if (t == null) return;
            if (scale) { if (Same(t.localScale, e.Written)) t.localScale = e.Rest; }
            else if (Same(t.localPosition, e.Written)) t.localPosition = e.Rest;
        }

        static bool Same(Vector3 a, Vector3 b) => (a - b).sqrMagnitude < 1e-10f;
    }
}
