/*
 * ii's Stupid Menu  Modules/Classes/Gore/GoreGuns.cs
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

using iiMenu.Modules.Classes.Fortnite;
using iiMenu.Modules.Classes.Toys;
using System.Collections.Generic;
using UnityEngine;

namespace iiMenu.Modules.Classes.Gore
{
    /// <summary>Makes the guns of the Fortnite mods bloody. Everything here only shows on this client.</summary>
    public static class GunGore
    {
        /// <summary>What someone without Fortnite Health can take, what one hit has to do to take a head or arm off, and how long until they are fine again.</summary>
        public const float Most = 100f, Loose = 40f, HealSeconds = 10f;
        private const float DiedLate = 2f;

        private sealed class Mark
        {
            public int Actor;
            public VRRig Rig;
            public float Taken, At;
            public DeadlyShot Last;
        }

        private static readonly List<Mark> marks = new List<Mark>();
        private static bool on;

        public static bool On
        {
            get => on;
            set
            {
                if (on == value) return;
                on = value;
                if (on) Fort.Hurt += Hurt;
                else Fort.Hurt -= Hurt;
            }
        }

        /// <summary>If a hit takes someone down, or an arm of a dummy off.</summary>
        public static bool Kills(ref float taken, float damage, bool loose)
        {
            taken += damage;
            return taken >= Most || loose && damage >= Loose;
        }

        /// <summary>What the health of Fortnite says, or null for someone without it.</summary>
        public static bool? Alive(VRRig rig)
        {
            if (rig.isOfflineVRRig) return Fort.Health ? Fort.Alive : (bool?)null;
            return rig.creator != null && Fort.Players.TryGetValue(rig.creator.ActorNumber, out FortPlayer player) && player.healthOn ? player.alive : (bool?)null;
        }

        private static bool Ready => on && GoreDriver.Running && ToyPlayer.Ready;

        private static Vector3 Way(FortHit hit) => hit.push.sqrMagnitude > 1e-6f ? hit.push.normalized : Vector3.down;

        #region Hits

        private static void Hurt(FortHit hit)
        {
            bool own = hit.from == Fort.Me;
            if (own && !FortGuns.FriendlyFire || !ToyPlayer.Ready) return;
            // The networking only knows that it hit, so the point is always the head
            if (!own && !hit.head) hit.point += Vector3.down * (0.3f * ToyPlayer.Scale);
            Hit(ArmUtilities.LocalRig, hit);
        }

        public static void Hit(VRRig rig, FortHit hit)
        {
            FortGun gun = FortGuns.GunOf(hit.weapon, out _);
            if (!Ready || gun == null || rig == null || rig.mainSkin == null || TagRip.Has(rig)) return;
            int actor = ArmUtilities.ActorOf(rig);
            byte flags = Rip.Instance.FlagsOf(actor);
            float k = ArmUtilities.Scale(rig);
            Vector3 way = Way(hit), from = hit.blast ? hit.point - way * (0.2f * k) : hit.point;
            if (!ArmUtilities.Nearest(from, rig, flags, out ArmUtilities.Hit at)) return;

            // One stray pellet does not make it a headshot
            bool head = hit.head && !hit.blast && BodyState.On(flags, Part.Head) && (gun.pellets == 1 || at.Part == Part.Head);
            if (head && at.Part != Part.Head && ArmUtilities.HeadShape(rig, out Vector3 middle, out float radius))
                at = new ArmUtilities.Hit { Part = Part.Head, Bone = ArmUtilities.HeadBone(rig), Point = middle + (from - middle).normalized * radius };
            Bleed(rig, actor, at, way, hit.damage, k);

            Mark mark = Of(rig, actor);
            mark.Last = new DeadlyShot { At = at.Point, Way = way, Push = Push(hit, way, k), Pop = head && !rig.isOfflineVRRig, Blast = hit.blast };
            bool? alive = Alive(rig);
            if (alive.HasValue ? !alive.Value : Kills(ref mark.Taken, hit.damage, head)) Down(mark);
        }

        /// <summary>The same for dummies and for what was torn off, which are not players.</summary>
        public static void Hit(Collider collider, FortHit hit)
        {
            FortGun gun = FortGuns.GunOf(hit.weapon, out _);
            Impact body = Ready && gun != null ? ImpactOf(collider) : null;
            if (body == null) return;
            Vector3 way = Way(hit);
            if (body.Piece != null)
            {
                Shred(body, hit, way);
                return;
            }

            VRRig rig = ArmUtilities.RigOf(body.Actor);
            if (rig == null || !ArmUtilities.Nearest(hit.point, rig, Dummies.FlagsOf(body.Actor), out ArmUtilities.Hit at)) return;
            // The colliders of the chest and the head overlap, so the point says what it was
            Part part = hit.blast ? Part.Body : at.Part;
            float damage = hit.damage * (part == Part.Head ? gun.head : 1f);
            Bleed(rig, body.Actor, at, way, damage, ArmUtilities.Scale(rig));
            Dummies.Push(body.Actor, hit.point, hit.blast ? hit.push * Tuning.DummyTorsoMass : way * (damage * 0.2f));

            Mark mark = Of(rig, body.Actor);
            if (!Kills(ref mark.Taken, damage, part != Part.Body)) return;
            mark.Taken = 0f;
            if (!BodyState.CanLose(Dummies.FlagsOf(body.Actor), part)) return;
            if (part == Part.Head) Popped(rig, body.Actor, way);
            else if (part != Part.Body) Rip.Instance.TearOff(body.Actor, part, at.Point, way);
            else if (hit.blast) Rip.Instance.TearOff(body.Actor, part, at.Point, rig.transform.up);
        }

        private static void Popped(VRRig rig, int actor, Vector3 way)
        {
            float k = ArmUtilities.Scale(rig);
            Vector3 neck = ArmUtilities.Neck(rig), middle = neck + rig.transform.up * ArmUtilities.HeadSize(rig);
            Rip.Instance.Pop(actor, neck, way);
            Blood.Pop(middle, way, k);
        }

        private static Impact ImpactOf(Collider collider) =>
            collider != null && collider.attachedRigidbody != null && collider.attachedRigidbody.TryGetComponent(out Impact body) ? body : null;

        /// <summary>The same for every part of one dummy or piece, so an explosion only counts once. Null for anything else.</summary>
        public static object BodyOf(Collider collider)
        {
            Impact body = Ready ? ImpactOf(collider) : null;
            return body == null ? null : body.Piece != null ? body.Piece : (object)body.Actor;
        }

        private static Vector3 Push(FortHit hit, Vector3 way, float k) =>
            hit.blast ? Vector3.ClampMagnitude(hit.push, Tuning.MaxThrow) : way * (Mathf.Lerp(0.8f, 2.2f, hit.damage / 150f) * k);

        private static float Strength(float damage) => Mathf.Clamp(damage / 60f, 0.3f, 1.2f);

        private static void Bleed(VRRig rig, int actor, ArmUtilities.Hit at, Vector3 way, float damage, float k)
        {
            float thick = at.Part == Part.Head ? 2f * ArmUtilities.HeadSize(rig) : (at.Part == Part.Body ? 0.3f : 0.1f) * k;
            if (DummyRig.Of(actor) == null)
                Wounds.Hit(at.Bone, at.Point, -way, Wounds.SizeOf(at.Part) * k, actor, at.Part, rig.mainSkin.gameObject.layer);
            Stains.Hit(rig, at.Point, Tuning.WoundStain * k, 0.7f);
            Blood.Burst(at.Point, -way, 0.4f * Strength(damage), k);
            Blood.Streak(at.Point + way * thick, way, 0.5f * Strength(damage), 30f, k);
        }

        private static void Shred(Impact body, FortHit hit, Vector3 way)
        {
            Rigidbody part = body.GetComponent<Rigidbody>();
            Pieces.Wake(part);
            part.AddForceAtPosition(hit.blast ? hit.push : way * Mathf.Min(hit.damage * 0.03f, 2f), hit.point, ForceMode.VelocityChange);
            Wounds.Hit(body.transform, hit.point, -way, Tuning.WoundTorso, 0, Part.Body, body.gameObject.layer);
            Stains.HitPiece(body.gameObject, hit.point, Tuning.WoundStain, 0.7f);
            Blood.Burst(hit.point, -way, 0.4f * Strength(hit.damage), 1f);
            Blood.Streak(hit.point, way, 0.3f * Strength(hit.damage), 40f, 1f);
        }

        #endregion

        #region Who was hit

        private static VRRig RigOf(int actor) => DummyRig.Of(actor) is TestDummy dummy ? dummy.Rig : ArmUtilities.RigOf(actor);

        private static Mark Of(VRRig rig, int actor)
        {
            Mark mark = marks.Find(m => m.Rig == rig && m.Actor == actor);
            if (mark == null) marks.Add(mark = new Mark { Rig = rig, Actor = actor });
            mark.At = Time.time;
            return mark;
        }

        private static void Down(Mark mark)
        {
            TagRip.Shoot(mark.Rig, mark.Last);
            mark.Taken = 0f;
            mark.Last = null;
        }

        public static void Tick()
        {
            for (int i = marks.Count - 1; i >= 0; i--)
            {
                Mark mark = marks[i];
                float passed = Time.time - mark.At;
                if (!Ready || mark.Rig == null || RigOf(mark.Actor) != mark.Rig || passed > HealSeconds)
                {
                    marks.RemoveAt(i);
                    if (Dummies.Is(mark.Actor)) continue;
                    Wounds.Clear(mark.Actor, null);
                    if (mark.Rig != null && !mark.Rig.isOfflineVRRig && (Rip.Instance == null || Rip.Instance.FlagsOf(mark.Actor) == 0)) Stains.Forget(mark.Rig);
                }
                // Their own game decides when they are dead, and that takes a moment to get here
                else if (mark.Last != null && passed < DiedLate && Alive(mark.Rig) == false) Down(mark);
            }
        }

        public static void Heal(VRRig rig)
        {
            if (rig != null) Wounds.Clear(ArmUtilities.ActorOf(rig), null);
        }

        public static void Clear() => marks.Clear();

        #endregion
    }
}
