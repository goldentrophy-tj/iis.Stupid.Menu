/*
 * ii's Stupid Menu  Modules/Categories/Anime.cs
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

using iiMenu.Modules.Classes.Anime;
using iiMenu.Modules.Classes.Pets;
using iiMenu.Modules.Classes.Props;
using iiMenu.Modules.Classes.Toys;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Audio;
using iiMenu.Libraries.Networking;
using iiMenu.Modules.Classes;
using iiMenu.Patches.Tagging;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using Random = UnityEngine.Random;
using TextMeshPro = TMPro.TextMeshPro;

namespace iiMenu.Modules.Categories
{
    public static class Anime
    {
        #region Shared

        private static bool Ready => ToyPlayer.Ready && ToyWorld.Exists;
        private static float Scale => ToyPlayer.Scale;

        private static Vector3 HandAt(bool left)
        {
            ToyPlayer.Hand(left, out Vector3 position, out _);
            return position;
        }

        private static float Gap => Vector3.Distance(HandAt(true), HandAt(false)) / Scale;
        private static Vector3 Middle => (HandAt(true) + HandAt(false)) * 0.5f;
        private static bool BothGrips => ToyPlayer.Grip(true) && ToyPlayer.Grip(false);
        private static bool BothTriggers => ToyPlayer.Trigger(true) && ToyPlayer.Trigger(false);

        private static void Buzz(float strength, float seconds = 0.05f)
        {
            ToyPlayer.Vibrate(true, strength, seconds);
            ToyPlayer.Vibrate(false, strength, seconds);
        }

        private static void HurtLine(Vector3 from, Vector3 way, float length, float radius, float damage)
        {
            GunLibrary.ForceAlong(from, way * length, radius);
            for (int i = ToyWorld.Targets.Count - 1; i >= 0; i--)
            {
                if (i >= ToyWorld.Targets.Count)
                    continue;
                IToyTarget target = ToyWorld.Targets[i];
                float along = Vector3.Dot(target.Center - from, way);
                if (along > 0f && along < length && Vector3.Distance(from + way * along, target.Center) < radius)
                    target.Hit(new ToyHit { point = target.Center, push = way * 5f, damage = damage, blast = true });
            }
        }

        /// <summary>Hits everything around a point. A negative push pulls.</summary>
        private static bool HurtBall(Vector3 center, float radius, float damage, float push = 4f)
        {
            bool any = GunLibrary.ForceAlong(center, Vector3.zero, radius);
            for (int i = ToyWorld.Targets.Count - 1; i >= 0; i--)
            {
                if (i >= ToyWorld.Targets.Count)
                    continue;
                IToyTarget target = ToyWorld.Targets[i];
                Vector3 away = target.Center - center;
                if (away.magnitude > radius)
                    continue;
                any = true;
                target.Hit(new ToyHit { point = target.Center, push = away.normalized * push, damage = damage, blast = true });
            }
            return any;
        }

        private static void Explode(Vector3 center, float radius, float damage, bool big = false)
        {
            GunLibrary.ForceAlong(center, Vector3.zero, radius);
            ToyWorld.Explode(center, radius, damage, big, share: SharedSounds.Anime);
            AnimeNet.Blast(center, radius, big);
        }

        private static bool HitsMap(Vector3 from, Vector3 to, float radius, out RaycastHit hit)
        {
            Vector3 way = to - from;
            return Physics.SphereCast(from, radius, way, out hit, way.magnitude + 0.01f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore);
        }

        // How fast the hands move compared to the head, so running does not count as a punch
        internal sealed class Swing
        {
            private readonly bool left;
            private Vector3 last;
            private int frame = -9;
            public Vector3 Velocity { get; private set; }

            public Swing(bool left) => this.left = left;

            public float Speed => Velocity.magnitude / Scale;

            public void Track()
            {
                Vector3 now = HandAt(left) - ToyPlayer.Head;
                Velocity = Time.frameCount > frame + 1 ? Vector3.zero : Vector3.Lerp(Velocity, (now - last) / Mathf.Max(Time.deltaTime, 0.001f), 0.4f);
                last = now;
                frame = Time.frameCount;
            }
        }

        public static void ToggleMusic(bool on) => AnimeFx.Music = on;

        #endregion

        #region Dragon Ball

        public static readonly string[] AuraNames = { "Super Saiyan Blue", "Beast", "Super Saiyan God", "God Blue", "Super Saiyan 4" };
        private static AnimeThing aura;
        private static int auraIndex;

        public static void ChangeAura(int index)
        {
            auraIndex = index;
            AnimeFx.Remove(ref aura);
        }

        public static void AuraEnable()
        {
            ToyWorld.Use("Aura");
            ToyKit.Warm("explosion");
            AnimeFx.Prepare(AnimeKind.AuraBlue);
        }

        public static void Aura()
        {
            if (!Ready)
                return;
            Vector3 body = ToyPlayer.Head + Vector3.down * (0.3f * Scale);
            if (aura == null || !aura.Alive)
            {
                aura = AnimeFx.Spawn(AnimeKind.AuraBlue + (byte)auraIndex, body, Quaternion.identity, Scale);
                AnimeFx.Play(AnimeMoment.Burst, body, Quaternion.identity, Scale);
                Buzz(0.8f, 0.2f);
            }
            aura.Set(body, Quaternion.identity, Scale);
        }

        public static void AuraDisable()
        {
            AnimeFx.Remove(ref aura);
            ToyWorld.Drop("Aura");
        }

        public static readonly string[] AttackNames = { "Kamehameha", "Black Kamehameha", "Special Beam Cannon" };
        private static readonly float[] attackSeconds = { 6f, 6f, 2.2f };
        private static AnimeThing charge, beam;
        private static float chargedAt, beamUntil, beamHurtAt;
        public static int attackIndex;

        public static void AttackEnable()
        {
            ToyWorld.Use("Attack");
            AnimeFx.Prepare(AnimeKind.KameBeam);
        }

        public static void Attack()
        {
            if (!Ready)
                return;
            Vector3 way = ToyPlayer.Forward, from = Middle + way * (0.2f * Scale);
            Quaternion turn = Quaternion.LookRotation(way);

            if (beam != null)
            {
                beam.Set(from, turn, Scale);
                Buzz(0.7f);
                if (Time.time > beamHurtAt)
                {
                    beamHurtAt = Time.time + 0.2f;
                    HurtLine(from, way, 60f, 1.6f * Scale, 55f);
                    ToyWorld.Shake(from, 0.35f, 6f);
                }
                if (Time.time > beamUntil)
                    AnimeFx.Remove(ref beam);
                return;
            }

            if (BothGrips && (charge != null || Gap < 0.4f))
            {
                if (charge == null)
                {
                    chargedAt = Time.time;
                    charge = AnimeFx.Spawn(AnimeKind.KameCharge + (byte)(attackIndex * 2), from, turn, Scale);
                }
                charge.Set(from, turn, Scale);
                Buzz(Mathf.Clamp01((Time.time - chargedAt) * 0.3f));
                return;
            }

            if (charge == null)
                return;
            AnimeFx.Remove(ref charge);
            if (Time.time < chargedAt + 0.6f)
                return;
            beam = AnimeFx.Spawn(AnimeKind.KameBeam + (byte)(attackIndex * 2), from, turn, Scale);
            beamUntil = Time.time + attackSeconds[attackIndex];
        }

        public static void AttackDisable()
        {
            AnimeFx.Remove(ref charge);
            AnimeFx.Remove(ref beam);
            ToyWorld.Drop("Attack");
        }

        private static AnimeThing bomb;
        private static bool bombFlies;
        private static float bombSize, bombUntil;
        private static Vector3 bombWay;

        public static void BombEnable()
        {
            ToyWorld.Use("SpiritBomb");
            ToyKit.Warm("genki", "launcher");
        }

        public static void SpiritBomb()
        {
            if (!Ready)
                return;
            if (bombFlies)
            {
                Vector3 next = bomb.Position + bombWay * (16f * Time.deltaTime);
                bool ends = Time.time > bombUntil || HitsMap(bomb.Position, next, 0.3f, out _) || GunLibrary.ForceAlong(bomb.Position, next - bomb.Position, bombSize * 0.5f + 0.5f);
                bomb.Set(next, bomb.Rotation, bombSize);
                if (!ends)
                    return;
                Explode(next, Mathf.Clamp(bombSize * 3f, 2f, 20f), 120f + bombSize * 120f, bombSize > 3.5f);
                AnimeFx.Remove(ref bomb);
                bombFlies = false;
                return;
            }

            float over = Mathf.Min(HandAt(true).y, HandAt(false).y) - ToyPlayer.Head.y;
            if (BothGrips && over > (bomb == null ? 0.15f : 0f) * Scale)
            {
                bombSize = bomb == null ? 0.2f : Mathf.Min(6f, bombSize + Time.deltaTime * 0.6f);
                Vector3 at = Middle + Vector3.up * (0.4f * Scale + bombSize * 0.65f);
                if (bomb == null)
                    bomb = AnimeFx.Spawn(AnimeKind.SpiritBomb, at, Quaternion.identity, bombSize);
                bomb.Set(at, Quaternion.identity, bombSize);
                Vector3 from = at + Random.onUnitSphere * (bombSize + 4f);
                ToyWorld.Puff(from, (at - from) * 1.6f, new Color(0.6f, 0.9f, 1f, 0.9f), 0.18f, 0.6f);
                Buzz(bombSize * 0.12f);
                return;
            }

            if (bomb == null)
                return;
            if (bombSize < 0.7f)
            {
                AnimeFx.Remove(ref bomb);
                return;
            }
            bombFlies = true;
            bombWay = ToyPlayer.Forward;
            bombUntil = Time.time + 8f;
            AnimeNet.Share(AnimeSight.Throw, bomb.Position);
        }

        public static void BombDisable()
        {
            AnimeFx.Remove(ref bomb);
            bombFlies = false;
            ToyWorld.Drop("SpiritBomb");
        }

        private static bool jumpAimed;
        private static Vector3 jumpSpot;

        public static void JumpEnable()
        {
            ToyWorld.Use("InstantTransmission");
            ToyKit.Warm("teleport");
        }

        public static void InstantTransmission()
        {
            if (!Ready)
                return;
            Vector3 head = ToyPlayer.Head, way = ToyPlayer.Forward;
            bool touching = Vector3.Distance(HandAt(false), head + way * (0.12f * Scale)) < 0.24f * Scale;
            if (ToyPlayer.Trigger(false) && (touching || jumpAimed))
            {
                jumpAimed = touching && Physics.Raycast(head + way * (0.3f * Scale), way, out RaycastHit hit, 150f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore);
                if (!jumpAimed)
                    return;
                Physics.Raycast(head + way * (0.3f * Scale), way, out hit, 150f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore);
                jumpSpot = hit.point + hit.normal * (0.5f * Scale) + Vector3.up * (0.6f * Scale);
                ToyWorld.Light(hit.point, hit.normal, new Color(0.5f, 0.85f, 1f, 0.8f), 0.8f, 0.05f);
                ToyPlayer.Vibrate(false, 0.2f, 0.05f);
                return;
            }
            if (!jumpAimed)
                return;
            jumpAimed = false;
            AnimeFx.Play(AnimeMoment.Vanish, head, Quaternion.identity, 1f);
            ToyPlayer.Carry(jumpSpot, Vector3.zero);
            AnimeFx.Play(AnimeMoment.Vanish, jumpSpot, Quaternion.identity, 1f);
        }

        public static void JumpDisable()
        {
            jumpAimed = false;
            ToyWorld.Drop("InstantTransmission");
        }

        #endregion

        #region Jujutsu Kaisen

        public static readonly string[] DomainNames = { "Infinite Void", "Malevolent Shrine", "Self-Embodiment of Perfection" };
        public static int domainIndex;
        private const float DomainSeconds = 40f;
        private static AnimeThing domain;
        private static bool domainHeld, domainOpens;
        private static float domainHeldAt, domainAt, domainHurtAt;
        private static Vector3 domainSpot;
        private static Quaternion domainTurn;

        public static void DomainEnable()
        {
            ToyWorld.Use("Domain");
            ToyKit.Warm("slice", "glass");
            AnimeFx.Prepare(AnimeKind.Void + (byte)domainIndex);
        }

        public static void Domain()
        {
            if (!Ready)
                return;
            bool sign = ToyPlayer.Primary(true) && ToyPlayer.Primary(false) && Gap < 0.35f;
            if (!sign)
            {
                domainHeld = false;
                domainHeldAt = Time.time;
            }
            else if (!domainHeld)
            {
                Buzz(0.4f);
                if (Time.time > domainHeldAt + 0.5f)
                {
                    domainHeld = true;
                    if (domain != null)
                        CloseDomain();
                    else if (!domainOpens)
                        OpenDomain();
                }
            }

            if (domainOpens && Time.time > domainAt)
            {
                domainOpens = false;
                domain = AnimeFx.Spawn(AnimeKind.Void + (byte)domainIndex, domainSpot, domainTurn);
                domainAt = Time.time;
            }

            if (domain == null)
                return;
            if (Time.time > domainAt + DomainSeconds || Vector3.Distance(domainSpot, ToyPlayer.Head) > 45f)
            {
                CloseDomain();
                return;
            }
            if (Time.time < domainHurtAt)
                return;
            domainHurtAt = Time.time + 0.4f;
            HurtBall(domainSpot, 45f, domain.Kind == AnimeKind.Shrine ? 40f : 12f, 0.5f);
        }

        private static void OpenDomain()
        {
            Vector3 head = ToyPlayer.Head;
            domainSpot = Physics.Raycast(head, Vector3.down, out RaycastHit floor, 12f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) ? floor.point : head + Vector3.down * (0.8f * Scale);
            Vector3 way = Vector3.ProjectOnPlane(ToyPlayer.Forward, Vector3.up);
            domainTurn = way.sqrMagnitude > 0.01f ? Quaternion.LookRotation(way) : Quaternion.identity;
            domainOpens = true;
            domainAt = Time.time + 1.4f;
            AnimeFx.Prepare(AnimeKind.Void + (byte)domainIndex);
            AnimeFx.Play(AnimeMoment.DomainOpen, domainSpot, domainTurn, 1f);
            ToyWorld.Say(head + ToyPlayer.Forward * 1.5f, "Domain Expansion", Color.white);
            AnimeNet.Say(DomainLine);
            ToyWorld.Later(0.5f, () =>
            {
                ToyWorld.Say(ToyPlayer.Head + ToyPlayer.Forward * 1.5f, DomainNames[domainIndex], Color.white);
                AnimeNet.Say(DomainLine + 1 + domainIndex);
            });
        }

        private static void CloseDomain()
        {
            AnimeFx.Remove(ref domain);
            AnimeFx.Play(AnimeMoment.DomainClose, domainSpot, domainTurn, 1f);
        }

        public static void DomainDisable()
        {
            domainOpens = false;
            AnimeFx.Remove(ref domain);
            ToyWorld.Drop("Domain");
        }

        private sealed class Orb
        {
            public AnimeThing thing;
            public Vector3 way;
            public float until, hurtAt;
        }

        private static AnimeThing blue, red, purple;
        private static float purpleAt;
        private static readonly List<Orb> orbs = new List<Orb>();

        public static void PurpleEnable()
        {
            ToyWorld.Use("Purple");
            foreach (AnimeKind kind in new[] { AnimeKind.Blue, AnimeKind.Red, AnimeKind.Purple, AnimeKind.PurpleShot })
                AnimeFx.Prepare(kind);
        }

        public static void HollowPurple()
        {
            if (!Ready)
                return;
            MoveOrbs();

            Vector3 way = ToyPlayer.Forward;
            bool left = ToyPlayer.Trigger(true), right = ToyPlayer.Trigger(false);
            if (purple != null)
            {
                float grown = Mathf.Clamp01((Time.time - purpleAt) / 1.5f);
                Vector3 at = Middle + way * ((0.35f + grown * 0.35f) * Scale);
                purple.Set(at, Quaternion.identity, (0.06f + grown * 0.14f) * Scale);
                Buzz(0.3f + grown * 0.6f);
                if (left && right)
                    return;
                AnimeFx.Remove(ref purple);
                if (grown > 0.3f)
                    Throw(AnimeKind.PurpleShot, at, way * 20f, 0.9f * Scale, 6f);
                return;
            }

            if (left && right && blue != null && red != null && Gap < 0.25f)
            {
                AnimeFx.Remove(ref blue);
                AnimeFx.Remove(ref red);
                purpleAt = Time.time;
                purple = AnimeFx.Spawn(AnimeKind.Purple, Middle + way * (0.35f * Scale), Quaternion.identity, 0.06f * Scale);
                ToyWorld.Shake(Middle, 0.6f, 6f);
                return;
            }

            HoldOrb(ref blue, true, left, AnimeKind.Blue, 9f);
            HoldOrb(ref red, false, right, AnimeKind.Red, 26f);
        }

        private static void HoldOrb(ref AnimeThing orb, bool isLeft, bool held, AnimeKind kind, float speed)
        {
            float size = (kind == AnimeKind.Blue ? 0.12f : 1.1f) * Scale;
            Vector3 at = HandAt(isLeft) + ToyPlayer.Forward * (0.18f * Scale);
            if (held)
            {
                if (orb == null)
                    orb = AnimeFx.Spawn(kind, at, Quaternion.identity, size);
                orb.Set(at, Quaternion.identity, size);
                ToyPlayer.Vibrate(isLeft, 0.2f, 0.05f);
                return;
            }
            if (orb == null)
                return;
            AnimeFx.Remove(ref orb);
            Throw(kind, at, ToyPlayer.Forward * speed, size * 2f, 3f);
        }

        private static void Throw(AnimeKind kind, Vector3 from, Vector3 way, float size, float seconds)
        {
            if (orbs.Count >= 5)
                EndOrb(0);
            orbs.Add(new Orb { thing = AnimeFx.Spawn(kind, from, Quaternion.LookRotation(way), size), way = way, until = Time.time + seconds });
            ToyWorld.Shake(from, 0.7f, 8f);
        }

        private static void MoveOrbs()
        {
            for (int i = orbs.Count - 1; i >= 0; i--)
            {
                Orb orb = orbs[i];
                AnimeKind kind = orb.thing.Kind;
                Vector3 from = orb.thing.Position, to = from + orb.way * Time.deltaTime;
                bool wall = kind != AnimeKind.PurpleShot && HitsMap(from, to, 0.1f, out _), stays = kind == AnimeKind.Blue && wall;
                if (stays)
                    orb.way = Vector3.zero;
                else
                    orb.thing.Set(to, orb.thing.Rotation, orb.thing.Size);

                if (Time.time > orb.until || wall && kind == AnimeKind.Red)
                {
                    EndOrb(i);
                    continue;
                }
                if (Time.time < orb.hurtAt)
                    continue;
                orb.hurtAt = Time.time + 0.15f;
                if (kind == AnimeKind.Blue)
                    HurtBall(to, 9f, 8f, -7f);
                else if (kind == AnimeKind.PurpleShot)
                    HurtBall(to, 3.5f * Scale, 260f, 2f);
                else if (HurtBall(to, 1.2f, 40f, 12f))
                    EndOrb(i);
            }
        }

        private static void EndOrb(int index)
        {
            Orb orb = orbs[index];
            orbs.RemoveAt(index);
            Vector3 at = orb.thing.Position;
            AnimeKind kind = orb.thing.Kind;
            AnimeFx.Remove(ref orb.thing);
            if (kind != AnimeKind.Blue)
                Explode(at, kind == AnimeKind.Red ? 5f : 7f, kind == AnimeKind.Red ? 180f : 400f);
        }

        public static void PurpleDisable()
        {
            AnimeFx.Remove(ref blue);
            AnimeFx.Remove(ref red);
            AnimeFx.Remove(ref purple);
            foreach (Orb orb in orbs)
                AnimeFx.Remove(ref orb.thing);
            orbs.Clear();
            ToyWorld.Drop("Purple");
        }

        private static readonly Swing[] flashSwings = { new Swing(true), new Swing(false) };
        private static float flashAt;

        public static void FlashEnable()
        {
            ToyWorld.Use("BlackFlash");
            ToyKit.Warm("blackflash", "thud");
        }

        public static void BlackFlash()
        {
            if (!Ready)
                return;
            for (int i = 0; i < 2; i++)
            {
                bool left = i == 0;
                Swing swing = flashSwings[i];
                swing.Track();
                if (!ToyPlayer.Grip(left) || swing.Speed < 2.6f || Time.time < flashAt)
                    continue;
                Vector3 fist = HandAt(left), way = swing.Velocity.normalized;
                bool hits = HitsMap(fist - way * (0.25f * Scale), fist + way * (0.06f * Scale), 0.05f * Scale, out _) || HurtBall(fist, 0.75f * Scale, 280f, 12f);
                foreach ((VRRig rig, string _) in ToyPlayer.Others())
                    hits |= Vector3.Distance(rig.headMesh.transform.position + Vector3.down * 0.15f, fist) < 0.5f * Scale;
                if (!hits)
                    continue;
                flashAt = Time.time + 0.6f;
                GunLibrary.ForceAlong(fist, Vector3.zero, 0.75f * Scale);
                AnimeFx.Play(AnimeMoment.BlackFlash, fist, Quaternion.LookRotation(way), Scale);
                ToyPlayer.Vibrate(left, 2f, 0.3f);
            }
        }

        public static void FlashDisable() => ToyWorld.Drop("BlackFlash");

        private static readonly Swing[] slashSwings = { new Swing(true), new Swing(false) };
        private static readonly float[] slashAt = new float[2];

        public static void SlashEnable()
        {
            ToyWorld.Use("Slashes");
            ToyKit.Warm("slice", "stone");
        }

        public static void Slashes()
        {
            if (!Ready)
                return;
            for (int i = 0; i < 2; i++)
            {
                bool left = i == 0;
                Swing swing = slashSwings[i];
                swing.Track();
                if (!ToyPlayer.Trigger(left) || swing.Speed < 2.4f || Time.time < slashAt[i])
                    continue;
                slashAt[i] = Time.time + 0.28f;
                Vector3 way = ToyPlayer.Forward, up = Vector3.Cross(way, swing.Velocity.normalized);
                Quaternion turn = Quaternion.LookRotation(way, up.sqrMagnitude > 0.05f ? up : Vector3.up);
                AnimeFx.Play(AnimeMoment.Slash, HandAt(left) + way * (0.3f * Scale), turn, Mathf.Clamp(swing.Speed * 0.28f, 0.7f, 2.2f) * Scale);
                ToyPlayer.Vibrate(left, 0.7f, 0.08f);
            }
        }

        public static void SlashDisable() => ToyWorld.Drop("Slashes");

        #endregion

        #region Naruto

        private static readonly AnimeThing[] ninja = new AnimeThing[2];
        private static readonly float[] ninjaSize = new float[2], ninjaHurtAt = new float[2];

        public static void NinjaEnable()
        {
            ToyWorld.Use("Ninja");
            ToyKit.Warm("rasengan", "chidori");
        }

        public static void Ninja()
        {
            if (!Ready)
                return;
            for (int i = 0; i < 2; i++)
            {
                bool left = i == 0;
                if (!ToyPlayer.Grip(left))
                {
                    AnimeFx.Remove(ref ninja[i]);
                    continue;
                }

                ToyPlayer.Hand(left, out Vector3 hand, out Quaternion turn);
                if (ninja[i] == null)
                    ninjaSize[i] = 0f;
                ninjaSize[i] = Mathf.Min(1f, ninjaSize[i] + Time.deltaTime * 1.2f);
                Vector3 at = left ? hand : hand + turn * Vector3.forward * (0.16f * Scale);
                float size = ninjaSize[i] * (left ? 0.9f : 0.09f) * Scale;
                if (ninja[i] == null)
                    ninja[i] = AnimeFx.Spawn(left ? AnimeKind.Chidori : AnimeKind.Rasengan, at, Quaternion.identity, size);
                ninja[i].Set(at, Quaternion.identity, size);
                ToyPlayer.Vibrate(left, ninjaSize[i] * 0.3f, 0.05f);
                if (ninjaSize[i] < 1f || Time.time < ninjaHurtAt[i])
                    continue;

                if (left)
                {
                    ninjaHurtAt[i] = Time.time + 0.2f;
                    if (HurtBall(at, 0.9f * Scale, 70f, 5f))
                        ToyWorld.Sparks(at, Vector3.zero, new Color(0.7f, 0.95f, 1f), 16, 6f);
                    continue;
                }
                bool hits = Physics.CheckSphere(at, 0.12f * Scale, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) || GunLibrary.ForceAlong(at, Vector3.zero, 0.9f * Scale);
                for (int target = 0; target < ToyWorld.Targets.Count && !hits; target++)
                    hits = Vector3.Distance(ToyWorld.Targets[target].Center, at) < 0.9f * Scale;
                if (!hits)
                    continue;
                ninjaHurtAt[i] = Time.time + 0.5f;
                AnimeFx.Remove(ref ninja[i]);
                Explode(at, 3f, 320f);
            }
        }

        public static void NinjaDisable()
        {
            AnimeFx.Remove(ref ninja[0]);
            AnimeFx.Remove(ref ninja[1]);
            ToyWorld.Drop("Ninja");
        }

        #endregion

        #region One Piece

        private sealed class Arm
        {
            public AnimeThing thing;
            public Vector3 way, anchor;
            public float length;
            public int state;
        }

        private static readonly Swing[] armSwings = { new Swing(true), new Swing(false) };
        private static readonly Arm[] arms = { new Arm(), new Arm() };

        public static void RubberEnable()
        {
            ToyWorld.Use("Rubber");
            ToyKit.Warm("stretch", "thud", "twang");
        }

        public static void Rubber()
        {
            if (!Ready)
                return;
            for (int i = 0; i < 2; i++)
            {
                bool left = i == 0;
                Arm arm = arms[i];
                Vector3 hand = HandAt(left);
                armSwings[i].Track();

                if (arm.state == 0)
                {
                    if (!ToyPlayer.Trigger(left) || armSwings[i].Speed < 2.2f || Vector3.Dot(armSwings[i].Velocity, ToyPlayer.Forward) <= 0f)
                        continue;
                    arm.way = Vector3.Slerp(armSwings[i].Velocity.normalized, ToyPlayer.Forward, 0.5f);
                    arm.length = 0.1f;
                    arm.state = 1;
                    AnimeNet.Share(AnimeSight.Stretch, hand, arm.way, Scale);
                }

                Vector3 fist = hand + arm.way * arm.length;
                switch (arm.state)
                {
                    case 1:
                        float step = 55f * Scale * Time.deltaTime;
                        bool wall = HitsMap(fist, fist + arm.way * step, 0.08f * Scale, out RaycastHit hit);
                        arm.length += wall ? hit.distance : step;
                        fist = hand + arm.way * arm.length;
                        bool body = HurtBall(fist, 0.8f * Scale, 130f, 13f);
                        if (wall || body)
                        {
                            AnimeNet.Share(AnimeSight.Punch, fist, arm.way);
                            ToyPlayer.Vibrate(left, 1f, 0.12f);
                        }
                        arm.anchor = fist;
                        arm.state = wall && ToyPlayer.Grip(left) ? 2 : wall || body || arm.length > 18f * Scale ? 3 : 1;
                        break;
                    case 2:
                        Vector3 pull = arm.anchor - hand;
                        arm.way = pull.normalized;
                        arm.length = pull.magnitude;
                        fist = arm.anchor;
                        if (ToyPlayer.Grip(left) && arm.length < 30f * Scale)
                            break;
                        ToyPlayer.Push(arm.way * Mathf.Clamp(arm.length * 1.6f, 4f, 18f) + Vector3.up * 2f);
                        AnimeNet.Share(AnimeSight.Launch, hand);
                        arm.state = 3;
                        break;
                    case 3:
                        arm.length -= 70f * Scale * Time.deltaTime;
                        fist = hand + arm.way * arm.length;
                        if (arm.length > 0.1f)
                            break;
                        arm.state = 0;
                        AnimeFx.Remove(ref arm.thing);
                        AnimeNet.Share(AnimeSight.Snap, hand, size: Scale);
                        continue;
                }

                Quaternion turn = Quaternion.LookRotation(arm.way);
                if (arm.thing == null)
                    arm.thing = AnimeFx.Spawn(AnimeKind.Rubber, fist, turn, arm.length);
                arm.thing.Set(fist, turn, arm.length);
            }
        }

        public static void RubberDisable()
        {
            foreach (Arm arm in arms)
            {
                arm.state = 0;
                AnimeFx.Remove(ref arm.thing);
            }
            ToyWorld.Drop("Rubber");
        }

        private static float hakiHeld, hakiAt;

        public static void HakiEnable()
        {
            ToyWorld.Use("Haki");
            ToyKit.Warm("haki", "blast");
        }

        public static void Haki()
        {
            if (!Ready)
                return;
            if (!BothGrips || !BothTriggers || Gap < 0.45f || Time.time < hakiAt)
            {
                hakiHeld = 0f;
                return;
            }
            hakiHeld += Time.deltaTime;
            Buzz(hakiHeld);
            if (Random.value < 0.3f)
                ToyWorld.Puff(ToyPlayer.Head + Random.insideUnitSphere * 1.2f + Vector3.down * 0.5f, Vector3.up * 1.5f, new Color(0.35f, 0.02f, 0.1f, 0.5f), 0.4f, 0.6f);
            if (hakiHeld < 0.8f)
                return;
            hakiHeld = 0f;
            hakiAt = Time.time + 2f;
            Vector3 body = ToyPlayer.Head + Vector3.down * (0.4f * Scale);
            AnimeFx.Play(AnimeMoment.Haki, body, Quaternion.identity, 12f);
            HurtBall(body, 16f, 110f, 14f);
        }

        public static void HakiDisable() => ToyWorld.Drop("Haki");

        #endregion

        #region Konosuba

        private static readonly string[] chant = { "Darkness blacker than black", "Answer my call", "The hour has come", "EXPLOSION!" };
        private const int DomainLine = 4;
        /// <summary>What others can see you say: the chant, and what is said when a domain opens. Only the number is sent.</summary>
        internal static readonly string[] Spoken = chant.Append("Domain Expansion").Concat(DomainNames).ToArray();
        public static bool CollapseAfter = true;
        private static AnimeThing circles, staff;
        private static Vector3 blastSpot;
        private static float blastCharge, blastPower, blastAge = -1f;
        private static int chantLine;

        public static void ExplosionEnable()
        {
            ToyWorld.Use("Explosion");
            ExplosionFx.Prepare();
            if (CollapseAfter)
                Ragdoll.PrepareFall();
        }

        public static void Explosion()
        {
            if (!Ready)
                return;
            bool held = ToyPlayer.Primary(false);
            ExplosionFx.Prepare();
            Detonate();
            if (held && circles == null && (blastAge < 0f || blastAge > 3f))
            {
                ToyPlayer.Hand(false, out Vector3 hand, out Quaternion turn);
                if (!Physics.Raycast(hand, turn * Vector3.forward, out RaycastHit hit, 200f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                    return;
                blastSpot = hit.point;
                blastCharge = 0f;
                chantLine = 0;
                circles = AnimeFx.Spawn(AnimeKind.Circles, blastSpot, ExplosionFx.Pack(Scale), 0f);
                AnimeFx.Remove(ref staff);
                staff = AnimeFx.Spawn(AnimeKind.Staff, hand, turn, Scale);
            }
            if (staff != null)
            {
                ToyPlayer.Hand(false, out Vector3 grip, out Quaternion aim);
                staff.Set(grip, aim, Scale);
            }
            if (circles == null)
                return;

            if (held)
            {
                blastCharge = Mathf.Min(1f, blastCharge + Time.deltaTime / ExplosionFx.BuildUp);
                circles.Set(blastSpot, ExplosionFx.Pack(Scale), blastCharge);
                Buzz(blastCharge * 0.8f);
                if (blastCharge * 3f >= chantLine && chantLine < 3)
                {
                    AnimeNet.Say(chantLine);
                    ToyWorld.Say(ToyPlayer.Head + ToyPlayer.Forward * 1.6f + Vector3.down * 0.1f, chant[chantLine++], new Color(1f, 0.55f, 0.25f));
                }
                return;
            }

            float power = blastCharge;
            AnimeFx.Remove(ref circles);
            if (power < 0.25f)
            {
                AnimeFx.Remove(ref staff);
                return;
            }
            ToyWorld.Say(ToyPlayer.Head + ToyPlayer.Forward * 1.6f, chant[3], new Color(1f, 0.3f, 0.1f), 1.6f);
            AnimeNet.Say(3);
            AnimeFx.Play(AnimeMoment.Explosion, blastSpot, ExplosionFx.Pack(Scale), power);
            blastPower = power;
            blastAge = 0f;
        }

        // The beam needs a moment to come down before anything gets hurt, and after it she has no strength left
        private static void Detonate()
        {
            if (blastAge < 0f)
                return;
            float before = blastAge;
            blastAge += Time.deltaTime;
            bool At(float seconds) => before < seconds && blastAge >= seconds;
            if (At(ExplosionFx.Fuse))
                Explode(blastSpot + Vector3.up * (0.5f * Scale), ExplosionFx.Reach * blastPower * Scale, 900f * blastPower, blastPower > 0.6f);
            if (At(ExplosionFx.Fuse + 1.7f))
            {
                AnimeFx.Remove(ref staff);
                if (blastPower >= 1f && CollapseAfter)
                    ToyPlayer.Fall(5f);
            }
        }

        public static void ExplosionDisable()
        {
            AnimeFx.Remove(ref circles);
            AnimeFx.Remove(ref staff);
            ExplosionFx.Stop();
            blastAge = -1f;
            ToyWorld.Drop("Explosion");
        }

        #endregion

        #region Death Note

        private const float DeathSeconds = 40f;
        private const int Rows = 10;
        private static readonly Vector2 page = new Vector2(0.2f, 0.28f);
        private static readonly Dictionary<VRRig, float> victims = new Dictionary<VRRig, float>();
        private static readonly Dictionary<VRRig, Label> labels = new Dictionary<VRRig, Label>();
        private static readonly List<VRRig> listed = new List<VRRig>(), done = new List<VRRig>();
        private static readonly TextMeshPro[] rows = new TextMeshPro[Rows];
        private static readonly string[] written = new string[Rows];
        private const float RowTall = 0.0238f;
        private static GameObject book;
        private static AnimeThing note, glare;
        private static Transform sheet;
        private static float bookAt, wroteAt;
        private static bool eyes;

        private sealed class Label
        {
            public TextMeshPro text;
            public string name;
            public long number;
            public bool dead;
            public Material material;
        }

        private static TextMeshPro Text(string name, Transform parent, float size, Vector2 area)
        {
            GameObject holder = new GameObject(name);
            holder.transform.SetParent(parent, false);
            TextMeshPro text = holder.AddComponent<TextMeshPro>();
            text.fontSize = size;
            text.rectTransform.sizeDelta = area;
            text.alignment = TextAlignmentOptions.Center;
            return text;
        }

        public static void NoteEnable()
        {
            ToyWorld.Use("DeathNote");
            ToyKit.Warm("scribble", "heartbeat", "growl");
        }

        public static void DeathNote()
        {
            if (!Ready)
                return;
            if (book == null)
                MakeBook();

            ToyPlayer.Hand(true, out Vector3 hand, out _);
            Vector3 at = hand + Vector3.up * (0.16f * Scale);
            book.transform.SetPositionAndRotation(at, Quaternion.LookRotation(at - ToyPlayer.Camera.position));
            book.transform.localScale = Vector3.one * Scale;
            if (note == null || !note.Alive)
                note = AnimeFx.Spawn(AnimeKind.Note, at, book.transform.rotation, Scale);
            note.Set(at, book.transform.rotation, Scale);

            List<(VRRig rig, string name)> others = ToyPlayer.Others();
            if (Time.time > bookAt)
            {
                bookAt = Time.time + 0.2f;
                listed.Clear();
                foreach ((VRRig rig, string _) in others)
                    if (listed.Count < Rows)
                        listed.Add(rig);
                for (int i = 0; i < Rows; i++)
                {
                    bool used = i < listed.Count;
                    string name = used ? others[i].name : i == 0 ? "Nobody is here" : "";
                    float due = 0f;
                    bool chosen = used && victims.TryGetValue(listed[i], out due);
                    string row = !chosen ? name : Time.time < due ? $"{name}  <color=#A01010>{Mathf.CeilToInt(due - Time.time)}</color>" : $"<s>{name}</s>";
                    if (written[i] == row)
                        continue;
                    written[i] = row;
                    Write(rows[i], row, chosen ? AnimeArt.Rgb(16, 16, 22) : AnimeArt.Rgb(122, 122, 134), 0.75f);
                }
            }

            Vector3 finger = sheet.InverseTransformPoint(ToyPlayer.Finger(false));
            int touched = Mathf.RoundToInt((rows[0].transform.localPosition.y - finger.y) / RowTall);
            if (Mathf.Abs(finger.z) < 0.03f && Mathf.Abs(finger.x) < page.x * 0.5f && touched >= 0 && touched < listed.Count && Time.time > wroteAt && !victims.ContainsKey(listed[touched]))
            {
                victims[listed[touched]] = Time.time + DeathSeconds;
                wroteAt = Time.time + 0.8f;
                bookAt = 0f;
                AnimeNet.Share(AnimeSight.Write, ToyPlayer.Finger(false));
                ToyPlayer.Vibrate(false, 0.6f, 0.15f);
            }

            done.Clear();
            foreach (KeyValuePair<VRRig, float> pair in victims)
            {
                bool here = pair.Key != null && others.Exists(other => other.rig == pair.Key);
                float left = pair.Value - Time.time;
                if (!here || left < -60f)
                    done.Add(pair.Key);
                else if (left <= 0f && left + Time.deltaTime > 0f)
                {
                    Vector3 chest = pair.Key.headMesh.transform.position + Vector3.down * 0.2f;
                    AnimeFx.Play(AnimeMoment.Death, chest, Quaternion.identity, 1f);
                    GunLibrary.ForceTarget(pair.Key);
                    AnimeNet.Share(AnimeSight.HeartAttack, chest + Vector3.up * 1.5f);
                }
                else if (left < 5f && left > 0f && Mathf.Repeat(left, 1f) < Time.deltaTime)
                    AnimeNet.Share(AnimeSight.Heartbeat, pair.Key.headMesh.transform.position);
            }
            foreach (VRRig rig in done)
                victims.Remove(rig);
            Labels(others);
        }

        private static void Write(TextMeshPro text, string content, Color color, float mess)
        {
            float size = text.fontSize;
            ToyPlayer.StyleText(text, content);
            text.fontSize = size;
            text.color = color;
            text.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            AnimeArt.Scrawl(text, mess);
        }

        // Open like a notebook: the black inside of the cover on the left, a lined page on the right and the title on the outside
        private static void MakeBook()
        {
            book = new GameObject("iiMenu_DeathNote");
            book.transform.SetParent(ToyWorld.Root, false);
            sheet = MakeCover(book.transform);
            float top = page.y * 0.5f - 0.032f;
            for (int i = 0; i < Rows; i++)
            {
                rows[i] = Text("Row", sheet, 0.17f, new Vector2(page.x * 0.88f, RowTall));
                rows[i].alignment = TextAlignmentOptions.Left;
                rows[i].transform.localPosition = new Vector3(0f, top - i * RowTall, -0.0022f);
                written[i] = null;
            }
            bookAt = 0f;
        }

        /// <summary>The book without any names in it, which is what others see too. Gives back the page.</summary>
        internal static Transform MakeCover(Transform holder)
        {
            Color32 cover = ToyKit.Rgb(16, 16, 18), paper = ToyKit.Rgb(240, 240, 236), rule = ToyKit.Rgb(166, 170, 180);
            Transform left = new GameObject("Cover").transform;
            left.SetParent(holder, false);
            left.localPosition = new Vector3(-page.x * 0.52f, 0f, -0.012f);
            left.localRotation = Quaternion.Euler(0f, -12f, 0f);
            new ToyMesh().Box(new Vector3(0f, 0f, 0.004f), new Vector3(page.x + 0.014f, page.y + 0.016f, 0.004f), cover).Make("Leather", left);

            Transform lines = new GameObject("Page").transform;
            lines.SetParent(holder, false);
            lines.localPosition = new Vector3(page.x * 0.52f, 0f, -0.012f);
            lines.localRotation = Quaternion.Euler(0f, 12f, 0f);
            float top = page.y * 0.5f - 0.032f;
            ToyMesh lined = new ToyMesh().Box(new Vector3(0f, 0f, 0.01f), new Vector3(page.x + 0.014f, page.y + 0.016f, 0.004f), cover).Box(new Vector3(0f, 0f, 0.0035f), new Vector3(page.x, page.y, 0.009f), paper);
            for (int i = 0; i < Rows; i++)
                lined.Box(new Vector3(0f, top - i * RowTall - RowTall * 0.42f, -0.0012f), new Vector3(page.x * 0.94f, 0.0007f, 0.0004f), rule, glow: true);
            lined.Make("Paper", lines);

            TextMeshPro how = Text("Rules", left, 0.12f, page * 0.88f);
            how.transform.localPosition = new Vector3(0f, 0f, 0.0012f);
            how.alignment = TextAlignmentOptions.Top;
            Write(how, "<size=160%>HOW TO USE</size>\n\nThe human whose name\nis written in this note\nshall die.\n\nTouch a name to write it.", AnimeArt.Rgb(232, 232, 236), 0.7f);
            TextMeshPro title = Text("Title", left, 0.34f, page * 0.95f);
            title.transform.localPosition = new Vector3(0f, 0f, 0.0072f);
            title.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            title.alignment = TextAlignmentOptions.Top;
            Write(title, "\nDEATH\nNOTE", AnimeArt.Rgb(236, 236, 240), 1f);
            return lines;
        }

        public static void NoteDisable()
        {
            AnimeFx.Remove(ref note);
            if (book != null)
                Object.Destroy(book);
            victims.Clear();
            if (!eyes)
                ClearLabels();
            ToyWorld.Drop("DeathNote");
        }

        public static void EyesEnable()
        {
            eyes = true;
            ToyWorld.Use("ShinigamiEyes");
        }

        public static void ShinigamiEyes()
        {
            if (!Ready)
                return;
            AnimeArt.Tint(AnimeArt.Rgb(205, 78, 82));
            Quaternion look = Quaternion.LookRotation(ToyPlayer.Forward);
            if (glare == null || !glare.Alive)
                glare = AnimeFx.Spawn(AnimeKind.Eyes, ToyPlayer.Head, look, Scale);
            glare.Set(ToyPlayer.Head, look, Scale);
            Labels(ToyPlayer.Others());
        }

        public static void EyesDisable()
        {
            eyes = false;
            AnimeFx.Remove(ref glare);
            AnimeArt.NoTint();
            ClearLabels();
            ToyWorld.Drop("ShinigamiEyes");
        }

        private static int labelFrame;
        private static readonly HashSet<VRRig> present = new HashSet<VRRig>();

        private static void Labels(List<(VRRig rig, string name)> others)
        {
            if (labelFrame == Time.frameCount)
                return;
            labelFrame = Time.frameCount;

            present.Clear();
            foreach ((VRRig rig, string _) in others)
                present.Add(rig);

            done.Clear();
            foreach (KeyValuePair<VRRig, Label> pair in labels)
                if (pair.Key == null || pair.Value.text == null || !present.Contains(pair.Key) || !eyes && !Dead(pair.Key))
                    done.Add(pair.Key);
            foreach (VRRig rig in done)
            {
                if (labels[rig].text != null)
                    Object.Destroy(labels[rig].text.gameObject);
                labels.Remove(rig);
            }

            int writes = 0;
            foreach ((VRRig rig, string name) in others)
            {
                bool dead = Dead(rig);
                if (!eyes && !dead)
                    continue;
                if (!labels.TryGetValue(rig, out Label label))
                {
                    labels[rig] = label = new Label { text = Text("Lifespan", ToyWorld.Root, 2.1f, new Vector2(3f, 1f)) };
                    MeshRenderer glow = ToyKit.Quad("Glow", label.text.transform, AnimeArt.EyeGlow);
                    glow.transform.localPosition = new Vector3(0f, 0f, 0.02f);
                    glow.transform.localScale = new Vector3(1.7f, 0.5f, 1f);
                }
                Transform place = label.text.transform;
                place.position = rig.headMesh.transform.position + Vector3.up * (0.55f * rig.scaleFactor);
                place.rotation = Quaternion.LookRotation(place.position - ToyPlayer.Camera.position);
                place.localScale = Vector3.one * rig.scaleFactor;
                long number = dead ? 0 : Lifespan(rig, name);
                if (label.name == name && label.dead == dead && label.number == number)
                    continue;
                // All numbers change at once, so a few are written each frame
                if (label.name != null && ++writes > 3)
                    continue;
                label.name = name;
                label.dead = dead;
                label.number = number;
                string shown = dead ? $"{name}\n<size=58%>DEAD</size>" : $"{name}\n<size=58%>{number:000000}</size>";
                Write(label.text, shown, AnimeArt.Rgb(255, 190, 190), 0f);
                AnimeArt.Scrawl(label.text, 1f, 0.75f);
                if (label.material != label.text.fontMaterial)
                {
                    label.material = label.text.fontMaterial;
                    OwnedAssets.Track(label.text.gameObject, label.material);
                }
                // Drawn after the red of the eyes, so the letters keep their own color
                label.material.renderQueue = AnimeArt.OverTint;
            }
        }

        private static bool Dead(VRRig rig) => victims.TryGetValue(rig, out float due) && Time.time >= due;

        // Always the same number for the same name, counting down like the real one
        private static long Lifespan(VRRig rig, string name)
        {
            if (victims.TryGetValue(rig, out float due))
                return Mathf.CeilToInt(due - Time.time);
            uint hash = 2166136261;
            foreach (char letter in name)
                hash = (hash ^ letter) * 16777619;
            return hash % 900000 + 100000 - (uint)(Time.time * 3f) % 100000;
        }

        private static void ClearLabels()
        {
            foreach (Label label in labels.Values)
                if (label.text != null)
                    Object.Destroy(label.text.gameObject);
            labels.Clear();
        }

        #endregion

        #region Fabulous Beasts

        public static readonly string[] PetNames = { "Tianlu", "Bixie", "Chomusuke", "Wheatley", "Space Core",
            "Blocky", "Noob", "Pichu", "Pikachu", "Cubone", "Vulpix", "Minccino", "Emolga", "Poipole", "Squirtle", "Cubchoo",
            "Dedenne", "Buneary", "Sprigatito", "Riolu", "Mimikyu", "Eevee", "Sylveon", "Jigglypuff", "Garfield", "Perry the Platypus", "Jake the Dog", "Gary",
            "Luna", "Jiji", "Happy", "Kirara", "Pochita", "Akamaru", "Appa", "Totoro", "Chopper", "Ranga", "Ryo-Ohki", "Ein" };
        internal static readonly AnimeKind[] petKinds = { AnimeKind.Tianlu, AnimeKind.Bixie, AnimeKind.Chomusuke, AnimeKind.Wheatley, AnimeKind.SpaceCore,
            AnimeKind.Blocky, AnimeKind.Noob, AnimeKind.Pichu, AnimeKind.Pikachu, AnimeKind.Cubone, AnimeKind.Vulpix, AnimeKind.Minccino, AnimeKind.Emolga,
            AnimeKind.Poipole, AnimeKind.Squirtle, AnimeKind.Cubchoo, AnimeKind.Dedenne, AnimeKind.Buneary, AnimeKind.Sprigatito, AnimeKind.Riolu, AnimeKind.Mimikyu,
            AnimeKind.Eevee, AnimeKind.Sylveon, AnimeKind.Jigglypuff, AnimeKind.Garfield, AnimeKind.Perry, AnimeKind.Jake, AnimeKind.Gary,
            AnimeKind.Luna, AnimeKind.Jiji, AnimeKind.Happy, AnimeKind.Kirara, AnimeKind.Pochita, AnimeKind.Akamaru, AnimeKind.Appa, AnimeKind.Totoro,
            AnimeKind.Chopper, AnimeKind.Ranga, AnimeKind.RyoOhki, AnimeKind.Ein };
        public static string PetName(AnimeKind kind) => PetNames[System.Array.IndexOf(petKinds, kind)];
        private static AnimeThing pet, gold;
        private static int petIndex;
        private static float petStuck, petLoveAt, petFacing, petGrip;
        private static Vector3 goldWay, petWay, petSwing;

        public static readonly string[] PetHabits = { "Follow", "Wander", "Stay" };
        public static readonly (string name, Color color)[] PetColors =
        {
            ("Normal", Color.white), ("Red", new Color32(255, 120, 110, 255)), ("Orange", new Color32(255, 180, 100, 255)), ("Yellow", new Color32(255, 240, 120, 255)),
            ("Green", new Color32(140, 255, 140, 255)), ("Blue", new Color32(120, 180, 255, 255)), ("Purple", new Color32(200, 140, 255, 255)), ("Pink", new Color32(255, 160, 220, 255)),
            ("Dark", new Color32(110, 110, 110, 255)), ("Rainbow", Color.white), ("Menu Theme", Color.white)
        };
        public static float PetScale = 1f, PetSpeed = 1f, PetDistance = 1f;
        public static int PetHabit, PetColor;
        public static bool PetNaps = true;
        private static float PetSize => Scale * petGrown;
        private static float petGrown = 1f;
        private static float petRoamAt;
        private static Vector3 petRoam;
        private static int petScruff;
        private static Quaternion petTurn, petHand;
        private static readonly bool[] petGrips = new bool[2];

        public static void ChangePet(int index)
        {
            petIndex = index;
            AnimeFx.Remove(ref pet);
            AnimeFx.Remove(ref gold);
        }

        public static void PetEnable()
        {
            ToyWorld.Use("Pixiu");
            ToyKit.Warm("purr", "step", "clang", "click");
            PetPerch.Spot = PetPerch.Wanted;
        }

        public static void ChangePetSpot(int spot)
        {
            if (pet != null && spot == 0 && PetPerch.Spot != 0)
                PetLetGo(Vector3.zero);
            PetPerch.Wanted = PetPerch.Spot = spot;
        }

        private static bool Ground(Vector3 from, float depth, out Vector3 floor)
        {
            bool hits = Physics.Raycast(from, Vector3.down, out RaycastHit hit, depth, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) && hit.normal.y > 0.5f;
            floor = hit.point;
            return hits;
        }

        public static void Pet()
        {
            if (!Ready)
                return;
            Vector3 head = ToyPlayer.Head, way = Vector3.ProjectOnPlane(ToyPlayer.Forward, Vector3.up).normalized;
            petGrown = pet == null || !pet.Alive ? PetPerch.Fit(PetPerch.Spot, PetScale) : PetPerch.Grow(petGrown, PetScale);
            float size = PetSize, near = Mathf.Max(Scale, size);
            Vector3 beside = head + (way * 0.8f + Vector3.Cross(Vector3.up, way) * 0.6f) * (PetDistance * Scale + near - Scale);
            if (pet == null || !pet.Alive || !petHeld && !AnimeNet.Lent && PetPerch.Spot == 0 && PetHabit != 2 && !PetFetch.Busy && PetAway(head) > (10f + 2f * PetDistance) * near || petStuck > 1.5f)
            {
                petStuck = 0f;
                if (!Ground(beside, 8f * Scale, out Vector3 spot) && !Ground(head, 8f * Scale, out spot))
                {
                    if (PetPerch.Spot == 0)
                        return;
                    spot = head;
                }
                if (pet == null || !pet.Alive)
                    pet = AnimeFx.Spawn(petKinds[petIndex], spot, Quaternion.LookRotation(-way + Vector3.forward * 0.001f), size);
                pet.Set(spot, pet.Rotation, size);
                ToyWorld.Puff(spot + Vector3.up * (0.15f * size), Vector3.zero, new Color(1f, 1f, 1f, 0.7f), 0.4f * size, 0.4f);
            }

            if (pet.Pet != null)
            {
                pet.Pet.Naps = PetNaps;
                pet.Pet.Paint(PetTint);
            }

            if (PetCalled() && !petHeld)
                BringPet(head, way, size, near);

            PetPerch.Keep(pet);
            petHands[0].Track();
            petHands[1].Track();
            ThrowGold();
            WatchPlayer();
            if (KnockedOut())
                return;
            CallFromAbove(head);
            CallAfter(head);
            bool wasHeld = petHeld, carried = CarryPet();
            if (AnimeNet.Lent)
            {
                if (!carried)
                {
                    PetPerch.Spot = 0;
                    petStuck = 0f;
                    AnimeNet.FollowHolder(pet, size);
                    return;
                }
                AnimeNet.TakeBack();
            }
            Vector3 hold = petScruff == 0 ? (HandAt(true) + HandAt(false)) * 0.5f : HandAt(petScruff == 1);
            if (carried)
                PetPerch.Carry(pet, hold, petScruff);
            else if (wasHeld && PetPerch.Release(pet, hold, petHands[petScruff == 2 ? 1 : 0].Speed))
                ToyWorld.Play("step", pet.Position, 0.25f * AnimeFx.PetVolume, 2f, share: SharedSounds.Anime);
            if (PetPerch.Spot != 0)
            {
                petFalls = petMoves = petTossed = false;
                petStuck = 0f;
                PetPerch.Put(pet, References.LocalRig, PetPerch.Spot, size);
                RubPet(size);
                return;
            }
            if (carried || DropPet())
                return;

            bool hungry = gold != null && goldWay == Vector3.zero;
            if (PetHabit == 1 && (Time.time > petRoamAt || petStuck > 0.4f))
            {
                Vector2 roam = Random.insideUnitCircle * (3.5f * PetDistance * Scale);
                petRoam = head + new Vector3(roam.x, 0f, roam.y);
                petRoamAt = Time.time + Random.Range(4f, 10f);
                petStuck = 0f;
            }
            Vector3? chase = hungry ? (Vector3?)null : PetFetch.Goal(pet, size, petStuck > 0.6f);
            Vector3 goal = hungry ? gold.Position : chase ?? (PetHabit == 2 ? pet.Position : PetHabit == 1 ? petRoam : beside);
            Portals.Portal portal = Portals.Shortcut(pet.Position, goal, out _);
            if (portal != null)
                goal = portal.position;
            Vector3 flat = Vector3.ProjectOnPlane(goal - pet.Position, Vector3.up);
            float away = flat.magnitude / Scale;
            Vector3 at = pet.Position, middle = at + Vector3.up * (0.2f * size);
            bool reached = !hungry && !chase.HasValue && Mathf.Min(Vector3.Distance(HandAt(true), middle), Vector3.Distance(HandAt(false), middle)) < 0.45f * near;
            Vector3 look = Vector3.ProjectOnPlane(head - at, Vector3.up);
            if (hungry && portal == null && away < 0.22f)
            {
                AnimeFx.Play(AnimeMoment.Love, at + Vector3.up * (0.45f * size), Quaternion.identity, near);
                AnimeFx.Remove(ref gold);
            }
            else if (!reached && (portal != null || away > (hungry || chase.HasValue ? 0.2f : 1.1f) || petMoves && away > 0.25f))
            {
                petMoves = true;
                look = flat;
                Vector3 step = flat.normalized * (Mathf.Min(away * 1.6f + 0.8f, PetHabit == 1 && !hungry && !chase.HasValue ? 1.2f : 7f) * PetSpeed * Scale * Time.deltaTime);
                petWay = step / Mathf.Max(Time.deltaTime, 0.001f);
                if (PetThroughPortal(step + Vector3.down * 0.01f, 0.25f * size, portal != null && away < 0.35f * size / Scale ? portal : null))
                    return;
                bool wall = Physics.Raycast(at + Vector3.up * (0.25f * size), step, 0.2f * size, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore);
                if (!wall && Ground(at + step + Vector3.up * (0.5f * near), 2.5f * near, out Vector3 floor))
                {
                    at = new Vector3(floor.x, Mathf.MoveTowards(at.y, floor.y, 4f * Scale * PetSpeed * Time.deltaTime), floor.z);
                    petStuck = 0f;
                }
                else
                    petStuck += Time.deltaTime;
            }
            else
                petMoves = false;

            Quaternion turn = look.sqrMagnitude > 0.001f ? Quaternion.Slerp(pet.Rotation, Quaternion.LookRotation(look), 1f - Mathf.Exp(-8f * Time.deltaTime)) : pet.Rotation;
            pet.Set(at, turn, size);
            PetFetch.Follow(pet, size);
            RubPet(size);
        }

        private static void RubPet(float size)
        {
            float near = Mathf.Max(Scale, size);
            Vector3 at = pet.Position;
            Quaternion turn = pet.Rotation;
            Vector3 top = at + turn * new Vector3(0f, 0.32f, 0.1f) * size, rump = at + turn * new Vector3(0f, 0.17f, -0.13f) * size;
            for (int i = 0; i < 2; i++)
            {
                bool left = i == 0;
                Vector3 hand = HandAt(left), back = top - rump;
                Vector3 fur = rump + back * Mathf.Clamp01(Vector3.Dot(hand - rump, back) / back.sqrMagnitude);
                if (Vector3.Distance(hand, fur) > Mathf.Max(0.22f * size, 0.1f * Scale) || petHands[i].Speed < 0.12f)
                    continue;
                pet.Pet?.Touch(hand);
                AnimeNet.Touched(pet, hand);
                ToyPlayer.Vibrate(left, 0.15f, 0.05f);
                if (Time.time < petLoveAt)
                    continue;
                petLoveAt = Time.time + 1.2f;
                AnimeFx.Play(AnimeMoment.Love, top + Vector3.up * (0.2f * size), Quaternion.identity, near);
            }
        }

        #region Shared pets

        internal static AnimeThing OwnPet => pet;
        internal static bool PetHeld => petHeld;
        internal static bool PetBusy => petHeld || Time.time < petWakeAt;
        internal static Color PetTint => PetColors[PetColor].name switch
        {
            "Rainbow" => Color.HSVToRGB(Mathf.Repeat(Time.time * 0.15f, 1f), 0.6f, 1f),
            "Menu Theme" => ToyPlayer.PanelColor,
            _ => PetColors[PetColor].color
        };

        /// <summary>Somebody else rubbed your pet.</summary>
        internal static void PetStroked(Vector3 hand)
        {
            pet.Pet?.Touch(hand);
            AnimeNet.Touched(pet, hand);
            if (Time.time < petLoveAt)
                return;
            petLoveAt = Time.time + 1.2f;
            AnimeFx.Play(AnimeMoment.Love, pet.Position + pet.Rotation * new Vector3(0f, 0.32f, 0.1f) * pet.Size + Vector3.up * (0.2f * pet.Size), Quaternion.identity, Mathf.Max(Scale, pet.Size));
        }

        /// <summary>Somebody else picked your pet up.</summary>
        internal static void PetLent()
        {
            petFalls = petMoves = petTossed = false;
            petStuck = 0f;
            if (pet.Pet == null || !pet.Pet.HasHandles)
                return;
            petCallAt = Time.time + 5f;
            AnimeFx.Play(AnimeMoment.CoreHello, pet.Position, pet.Rotation, pet.Size);
        }

        /// <summary>Whoever carried your pet let go of it, so it falls and walks back to you.</summary>
        internal static void PetLetGo(Vector3 way)
        {
            petFalls = true;
            petStuck = 0f;
            petWay = Vector3.ClampMagnitude(way, 6f * Scale);
            petTossed = pet.Pet != null && pet.Pet.HasHandles && petWay.y > 1.5f * Scale;
            petScreams = false;
            if (petTossed && pet.Kind == AnimeKind.SpaceCore)
                AnimeFx.Play(AnimeMoment.CoreThrown, pet.Position, pet.Rotation, pet.Size);
        }

        #endregion

        private static int petTaps;
        private static float petTapAt;
        private static bool petTapped;

        private static bool PetCalled()
        {
            bool trigger = ToyPlayer.Trigger(false), tap = trigger && !petTapped;
            petTapped = trigger;
            if (!ToyPlayer.Grip(false) || Time.time > petTapAt + 0.4f)
                petTaps = 0;
            if (!tap || !ToyPlayer.Grip(false))
                return false;
            petTapAt = Time.time;
            if (++petTaps < 3)
                return false;
            petTaps = 0;
            return true;
        }

        private static void BringPet(Vector3 head, Vector3 way, float size, float near)
        {
            if (AnimeNet.Lent)
                AnimeNet.TakeBack();
            PetPerch.Spot = 0;
            petMoves = petTossed = false;
            petStuck = 0f;
            petWay = Vector3.zero;

            float ahead = 1.1f * near;
            if (HitsMap(head, head + way * ahead, 0.1f * Scale, out RaycastHit wall))
                ahead = Mathf.Max(0f, wall.distance - 0.2f * size);
            Vector3 spot = head + way * ahead;
            petFalls = !Ground(spot, 8f * Scale, out Vector3 floor);
            spot = petFalls ? spot : floor;
            petRoam = spot;
            petRoamAt = Time.time + 4f;
            pet.Set(spot, Quaternion.LookRotation(-way + Vector3.forward * 0.001f), size);
            ToyWorld.Puff(spot + Vector3.up * (0.15f * size), Vector3.zero, new Color(1f, 1f, 1f, 0.7f), 0.4f * size, 0.4f);
        }

        private static float PetAway(Vector3 head)
        {
            Portals.Shortcut(pet.Position, head, out float distance);
            return distance;
        }

        private static bool PetThroughPortal(Vector3 step, float radius, Portals.Portal into = null)
        {
            float size = PetSize;
            Vector3 up = Vector3.up * (0.13f * size), middle = pet.Position + up;
            Portals.Portal entry = into ?? Portals.Entered(middle, middle + step, radius);
            if (entry == null)
                return false;
            bool fainted = Time.time < petWakeAt;
            Vector3 at = Portals.Carry(entry, middle, 0.16f * size, ref petWay);
            // Straight up out of a floor would drop right back in
            if (!petTossed && !fainted && entry.other.Normal.y > 0.7f)
                petWay += Vector3.ProjectOnPlane(ToyPlayer.Head - at, Vector3.up).normalized * (1.6f * entry.other.scale);
            petWay = Vector3.ClampMagnitude(petWay, 14f * Scale);
            Vector3 way = Vector3.ProjectOnPlane(entry.Turn * pet.Rotation * Vector3.forward, Vector3.up);
            pet.Set(at - up, way.sqrMagnitude > 0.01f ? Quaternion.LookRotation(way) : pet.Rotation, size);
            petStuck = 0f;
            petMoves = false;
            petFalls = !fainted;
            petScreams &= petWay.y <= 0f;
            return true;
        }

        private static bool petTossed, petScreams;
        private static float petWakeAt, petHidden, petSearched, petCallAt, petFled;
        private static Vector3 petLooked;

        private static void KnockOut(Vector3 floor, float size)
        {
            petTossed = false;
            petWakeAt = Time.time + Wheatley.FaintSeconds;
            Vector3 normal = Physics.Raycast(floor + Vector3.up * (0.1f * size), Vector3.down, out RaycastHit hit, 0.3f * size, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) ? hit.normal : Vector3.up;
            AnimeFx.Play(AnimeMoment.CoreLand, floor, Quaternion.FromToRotation(Vector3.up, normal), size);
            Vector3 flat = Vector3.ProjectOnPlane(petWay, Vector3.up), any = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
            petWay = (flat.magnitude < 0.8f * Scale ? any * Random.Range(0.8f, 1.4f) * Scale : flat * 0.8f) - Vector3.up * (petWay.y * 0.25f);
        }

        private static bool KnockedOut()
        {
            if (Time.time > petWakeAt)
                return false;
            float size = PetSize, delta = Time.deltaTime;
            for (int i = 0; i < 2; i++)
                petGrips[i] = ToyPlayer.Grip(i == 0);
            petStuck = 0f;
            petWay += Physics.gravity * delta;
            if (PetThroughPortal(petWay * delta, 0.16f * size))
                return true;
            Vector3 at = pet.Position, middle = at + Vector3.up * (0.13f * size), flat = Vector3.ProjectOnPlane(petWay, Vector3.up) * delta;
            if (HitsMap(middle, middle + flat, 0.09f * size, out RaycastHit wall) && wall.normal.y < 0.5f)
            {
                petWay = Vector3.Reflect(petWay, Vector3.ProjectOnPlane(wall.normal, Vector3.up).normalized) * 0.5f;
                flat = Vector3.zero;
            }
            at += flat;
            if (petWay.y <= 0f && Physics.Raycast(at + Vector3.up * (0.3f * size), Vector3.down, out RaycastHit floor, 0.33f * size - petWay.y * delta, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) && floor.normal.y > 0.3f)
            {
                at = floor.point;
                petWay = Vector3.ProjectOnPlane(petWay, floor.normal) * Mathf.Exp(-0.7f * delta);
            }
            else
                at += Vector3.up * (petWay.y * delta);
            Vector3 way = Vector3.ProjectOnPlane(petWay, Vector3.up);
            pet.Set(at, way.magnitude > 0.1f * Scale ? Quaternion.Slerp(pet.Rotation, Quaternion.LookRotation(way), 1f - Mathf.Exp(-6f * delta)) : pet.Rotation, size);
            return true;
        }

        private static bool? petSawTagged;
        private static float petDrop, petFellAt = float.MaxValue, petChased, petLookAt;
        private static bool petThreat;

        private static void Call(AnimeMoment moment, float quiet)
        {
            if (petKinds[petIndex] != AnimeKind.Wheatley || Time.time < petWakeAt)
                return;
            petCallAt = Time.time + quiet;
            AnimeFx.Play(moment, pet.Position, pet.Rotation, PetSize);
        }

        private static void WatchPlayer()
        {
            float speed = ToyPlayer.Velocity.y;
            petDrop = Mathf.Min(petDrop, speed);
            if (speed > -2f * Scale)
            {
                if (petDrop < -10f * Scale && Portals.Passing == null && Ground(ToyPlayer.Head, 2.5f * Scale, out _))
                    petFellAt = Time.time + 0.35f;
                petDrop = 0f;
            }
            if (Time.time > petFellAt)
            {
                petFellAt = float.MaxValue;
                Call(AnimeMoment.CoreFell, 5f);
            }

            bool tagged = References.LocalRig.IsTagged();
            if (tagged && petSawTagged == false)
                Call(AnimeMoment.CoreTagged, 6f);
            petSawTagged = tagged;

            if (GameModeTagging.lastTagged != null && GameModes.InfectedList().Contains(GameModeTagging.lastTagged))
            {
                if (Time.time < GameModeTagging.lastTaggedAt + 2f)
                    Call(AnimeMoment.CoreTag, 6f);
                GameModeTagging.lastTagged = null;
            }

            if (Time.time > petLookAt)
            {
                petLookAt = Time.time + 0.2f;
                petThreat = !tagged && Players.ActiveRigs.Any(Chases);
            }
            petChased = petThreat ? petChased + Time.deltaTime : 0f;
            if (petChased < 0.6f || Time.time < petCallAt)
                return;
            petChased = 0f;
            Call(AnimeMoment.CoreChased, Random.Range(8f, 13f));

            static bool Chases(VRRig rig)
            {
                if (rig == null || rig.IsLocal() || !rig.IsTagged())
                    return false;
                Vector3 way = ToyPlayer.Head - rig.transform.position;
                return way.magnitude < 9f * Scale && Vector3.Dot(rig.LatestVelocity(), way.normalized) > 1.5f * Scale;
            }
        }

        private static void CallAfter(Vector3 head)
        {
            Vector3 way = Vector3.ProjectOnPlane(head - pet.Position, Vector3.up);
            bool flees = petKinds[petIndex] == AnimeKind.Wheatley && !petHeld && !petFalls && way.magnitude > 2.5f * Scale && Vector3.Dot(ToyPlayer.Velocity, way.normalized) > 2f * Scale;
            petFled = Mathf.Clamp(petFled + (flees ? Time.deltaTime : -Time.deltaTime), 0f, 1.5f);
            if (petFled < 1f || Time.time < petCallAt)
                return;
            petFled = 0f;
            petCallAt = Time.time + Random.Range(9f, 14f);
            AnimeFx.Play(AnimeMoment.CoreNag, pet.Position, pet.Rotation, PetSize);
        }

        // He calls when he is above you, out of sight for 10 seconds, and you turned your head a lot in that time
        private static void CallFromAbove(Vector3 head)
        {
            Vector3 middle = pet.Position + Vector3.up * (0.13f * PetSize), way = middle - head;
            bool seen = Vector3.Angle(ToyPlayer.Forward, way) < 40f && !Physics.Linecast(head, middle, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore);
            if (petKinds[petIndex] != AnimeKind.Wheatley || petHeld || petFalls || seen || way.y < Scale)
            {
                petHidden = petSearched = 0f;
                petLooked = ToyPlayer.Forward;
                return;
            }
            petHidden += Time.deltaTime;
            petSearched = Mathf.Max(0f, petSearched - 12f * Time.deltaTime);
            float turned = Vector3.Angle(petLooked, ToyPlayer.Forward);
            if (turned > 15f)
            {
                petSearched += turned;
                petLooked = ToyPlayer.Forward;
            }
            if (petHidden < 10f || petSearched < 180f || Time.time < petCallAt)
                return;
            petCallAt = Time.time + 20f;
            petHidden = petSearched = 0f;
            AnimeFx.Play(AnimeMoment.CoreLookUp, pet.Position, pet.Rotation, PetSize);
        }

        private static readonly bool[] petHolding = new bool[2];
        private static readonly Vector3[] petHolds = new Vector3[2];
        private static readonly Quaternion[] petWrists = new Quaternion[2];

        private static readonly Vector3[] petSpots = new Vector3[2];
        private static readonly Quaternion[] petTurns = new Quaternion[2];

        private static bool CarryHandles()
        {
            float size = PetSize;
            bool changed = false;
            Vector3[] spots = petSpots;
            Quaternion[] turns = petTurns;
            for (int i = 0; i < 2; i++)
            {
                bool isLeft = i == 0, grip = ToyPlayer.Grip(isLeft), pressed = grip && !petGrips[i];
                petGrips[i] = grip;
                ToyPlayer.Hand(isLeft, out spots[i], out turns[i]);
                if (petHolding[i] && !grip)
                {
                    petHolding[i] = false;
                    changed = true;
                }
                else if (pressed && pet.Pet.Grab(spots[i], petFalls ? Mathf.Max(0.16f * size, 0.18f * Scale) : Mathf.Max(0.07f * size, 0.1f * Scale), out Vector3 held, out Quaternion pose))
                {
                    if (!petHeld)
                    {
                        PickUp(i + 1);
                        petTurn = pose;
                        petTossed = false;
                        petCallAt = Time.time + 5f;
                        AnimeFx.Play(AnimeMoment.CoreHello, pet.Position, pet.Rotation, size);
                    }
                    else
                        ToyPlayer.Vibrate(isLeft, 0.4f, 0.08f);
                    petHolding[i] = changed = true;
                    petHolds[i] = held;
                }
            }
            if (!petHeld)
                return false;
            bool both = petHolding[0] && petHolding[1];
            int one = petHolding[0] ? 0 : 1;
            if (!petHolding[one])
            {
                petHeld = false;
                petFalls = true;
                petStuck = 0f;
                petWay = Vector3.ClampMagnitude(petSwing, 6f * Scale);
                petTossed = petWay.y > 1.5f * Scale;
                petScreams = false;
                if (petTossed && petKinds[petIndex] == AnimeKind.SpaceCore)
                    AnimeFx.Play(AnimeMoment.CoreThrown, pet.Position, pet.Rotation, size);
                return false;
            }
            if (changed)
                for (int i = 0; i < 2; i++)
                    petWrists[i] = Quaternion.Inverse(turns[i]) * petTurn;

            petSwing = (both ? (petHands[0].Velocity + petHands[1].Velocity) * 0.5f : petHands[one].Velocity) + ToyPlayer.Velocity;
            petGrip = Mathf.MoveTowards(petGrip, 1f, Time.deltaTime * 5f);
            Vector3 spot = both ? (spots[0] + spots[1]) * 0.5f : spots[one], hold = both ? (petHolds[0] + petHolds[1]) * 0.5f : petHolds[one];
            petTurn = turns[one] * petWrists[one];
            if (both)
            {
                petTurn = Quaternion.Slerp(petTurn, turns[1] * petWrists[1], 0.5f);
                Vector3 bar = petHolds[1] - petHolds[0], between = spots[1] - spots[0];
                if (bar.magnitude > 0.04f && between.magnitude > 0.04f * Scale)
                    petTurn = Quaternion.FromToRotation(petTurn * bar, between) * petTurn;
            }

            // Always tipped a bit, that is how other players see that it is held
            Vector3 up = petTurn * Vector3.up, axis = Vector3.Cross(Vector3.up, up);
            float tilt = Vector3.Angle(Vector3.up, up);
            Quaternion turn = tilt < 9f ? Quaternion.AngleAxis(9f - tilt, axis.sqrMagnitude > 0.0001f ? axis : petTurn * Vector3.left) * petTurn : petTurn;
            turn = Quaternion.Slerp(pet.Rotation, turn, 1f - Mathf.Exp(-24f * Time.deltaTime));
            pet.Set(Vector3.Lerp(pet.Position, spot - turn * hold * size, petGrip), turn, size);
            petStuck = 0f;
            return true;
        }

        private static bool CarryPet()
        {
            if (pet.Pet != null && pet.Pet.HasHandles)
                return CarryHandles();
            Vector3 left = HandAt(true), right = HandAt(false), between = right - left;
            bool leftGrip = ToyPlayer.Grip(true), rightGrip = ToyPlayer.Grip(false);
            float size = PetSize, near = Mathf.Max(Scale, size);
            Vector3 moving = (petScruff == 1 ? petHands[0].Velocity : petScruff == 2 ? petHands[1].Velocity : (petHands[0].Velocity + petHands[1].Velocity) * 0.5f) + ToyPlayer.Velocity;
            if (petHeld && (petScruff == 1 ? !leftGrip : petScruff == 2 ? !rightGrip : !leftGrip || !rightGrip || between.magnitude > 0.65f * near))
            {
                petHeld = false;
                petFalls = true;
                petStuck = 0f;
                petWay = Vector3.ClampMagnitude(moving, 6f * Scale);
            }
            else if ((!petHeld || petScruff != 0) && leftGrip && rightGrip && pet.Pet != null)
            {
                Vector3 ribs = pet.Position + pet.Rotation * pet.Pet.Ribs * size, across = pet.Rotation * Vector3.right;
                float leftSide = Vector3.Dot(left - ribs, across), rightSide = Vector3.Dot(right - ribs, across);
                if (leftSide * rightSide < 0f && Mathf.Max(Vector3.Distance(left, ribs), Vector3.Distance(right, ribs)) < Mathf.Max(0.28f * size, 0.14f * Scale))
                {
                    petFacing = Mathf.Sign(rightSide);
                    PickUp(0);
                }
            }
            for (int i = 0; i < 2; i++)
            {
                bool isLeft = i == 0, grip = isLeft ? leftGrip : rightGrip, pressed = grip && !petGrips[i];
                petGrips[i] = grip;
                if (!pressed || petHeld || pet.Pet == null)
                    continue;
                ToyPlayer.Hand(isLeft, out Vector3 hand, out Quaternion turned);
                Vector3 scruff = pet.Pet.Scruff;
                if (Vector3.Distance(hand, scruff) > Mathf.Max(0.16f * size, 0.13f * Scale) || PetPerch.Spot == 0 && hand.y < scruff.y - 0.03f * size)
                    continue;
                Vector3 facing = Vector3.ProjectOnPlane(pet.Rotation * Vector3.forward, Vector3.up);
                petTurn = facing.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(facing) : Quaternion.identity;
                petHand = Quaternion.Inverse(turned);
                PickUp(i + 1);
            }
            if (!petHeld)
                return false;

            petGrip = Mathf.MoveTowards(petGrip, 1f, Time.deltaTime * 5f);
            petSwing = Vector3.Lerp(petSwing, Vector3.ClampMagnitude(Vector3.ProjectOnPlane(moving, Vector3.up) / Scale * 0.25f, petScruff == 0 ? 0.8f : 0.3f), 1f - Mathf.Exp(-6f * Time.deltaTime));
            Quaternion turn;
            Vector3 spot, hold;
            if (petScruff == 0)
            {
                Vector3 side = between.sqrMagnitude > 0.0001f ? between.normalized * petFacing : pet.Rotation * Vector3.right;
                Vector3 spine = Vector3.ProjectOnPlane(Vector3.up + petSwing, side);
                if (spine.sqrMagnitude < 0.01f)
                    spine = Vector3.ProjectOnPlane(pet.Rotation * new Vector3(0f, 0.56f, 0.83f), side);
                turn = Quaternion.LookRotation(Vector3.Cross(side, spine), spine) * Quaternion.Euler(pet.Pet.RibsTilt, 0f, 0f);
                spot = (left + right) * 0.5f;
                hold = pet.Pet.Ribs;
            }
            else
            {
                ToyPlayer.Hand(petScruff == 1, out spot, out Quaternion wrist);
                wrist *= petHand;
                float spin = 2f * Mathf.Atan2(wrist.y, wrist.w) * Mathf.Rad2Deg;
                turn = Quaternion.FromToRotation(Vector3.up, Vector3.up + petSwing) * Quaternion.Euler(0f, spin, 0f) * petTurn * Quaternion.Euler(pet.Pet.ScruffTilt, 0f, 0f);
                hold = pet.Pet.ScruffPoint;
            }
            turn = Quaternion.Slerp(pet.Rotation, turn, 1f - Mathf.Exp(-16f * Time.deltaTime));
            pet.Set(Vector3.Lerp(pet.Position, spot - turn * hold * size, petGrip), turn, size);
            petStuck = 0f;

            if (petScruff != 0 || Time.time < petLoveAt || moving.magnitude > 0.5f * Scale)
                return true;
            petLoveAt = Time.time + 4f;
            AnimeFx.Play(AnimeMoment.Love, pet.Position + turn * new Vector3(0f, 0.3f, 0.25f) * size, Quaternion.identity, near);
            return true;
        }

        private static void PickUp(int scruff)
        {
            petHeld = true;
            petFalls = petMoves = false;
            petScruff = scruff;
            petGrip = 0f;
            petSwing = Vector3.zero;
            petLoveAt = Time.time + 1.5f;
            if (scruff != 2)
                ToyPlayer.Vibrate(true, 0.4f, 0.08f);
            if (scruff != 1)
                ToyPlayer.Vibrate(false, 0.4f, 0.08f);
        }

        private static bool DropPet()
        {
            if (!petFalls)
                return false;
            float size = PetSize;
            petWay += Physics.gravity * Time.deltaTime;
            if (petTossed && !petScreams && petWay.y <= 0f)
            {
                petScreams = true;
                AnimeFx.Play(AnimeMoment.CoreFall, pet.Position, pet.Rotation, size);
            }
            petStuck += Time.deltaTime * 0.4f;
            if (PetThroughPortal(petWay * Time.deltaTime, 0.16f * size))
                return true;
            Vector3 at = pet.Position, step = petWay * Time.deltaTime, lift = Vector3.up * (0.2f * size);
            Vector3 way = Vector3.ProjectOnPlane(pet.Rotation * Vector3.forward, Vector3.up);
            Quaternion turn = Quaternion.Slerp(pet.Rotation, Quaternion.LookRotation(way.sqrMagnitude > 0.0001f ? way : Vector3.forward), 1f - Mathf.Exp(-10f * Time.deltaTime));
            if (petWay.y <= 0f && Ground(at + Vector3.up * (0.5f * size), 0.5f * size - step.y, out Vector3 floor))
            {
                petFalls = false;
                petStuck = 0f;
                at = floor;
                if (petTossed)
                    KnockOut(floor, size);
                else
                    ToyWorld.Play("step", floor, 0.25f * AnimeFx.PetVolume, 2f, share: SharedSounds.Anime);
            }
            else if (HitsMap(at + lift, at + lift + step, 0.08f * size, out RaycastHit hit))
                petWay = Vector3.ProjectOnPlane(petWay, hit.normal);
            else
                at += step;
            pet.Set(at, turn, size);
            return true;
        }

        private static readonly Swing[] petHands = { new Swing(true), new Swing(false) };
        private static bool petMoves, petHeld, petFalls, goldHeld;

        private static void ThrowGold()
        {
            bool held = ToyPlayer.Secondary(false);
            Vector3 hand = HandAt(false);
            if (held)
            {
                if (gold == null)
                    gold = AnimeFx.Spawn(petKinds[petIndex] switch
                    {
                        AnimeKind.Tianlu => AnimeKind.Gold,
                        AnimeKind.Bixie => AnimeKind.Gold,
                        AnimeKind.Blocky => AnimeKind.Gold,
                        AnimeKind.Noob => AnimeKind.Gold,
                        AnimeKind.Wheatley => AnimeKind.Battery,
                        AnimeKind.SpaceCore => AnimeKind.Battery,
                        _ => AnimeKind.Fish
                    }, hand, Quaternion.identity, Scale);
                gold.Set(hand, gold.Rotation, Scale);
                goldWay = Vector3.up;
            }
            else if (goldHeld && gold != null)
                goldWay = petHands[1].Velocity * 1.3f + Vector3.up * 0.5f;
            goldHeld = held;
            if (held || gold == null || goldWay == Vector3.zero)
                return;

            goldWay += Physics.gravity * Time.deltaTime;
            Vector3 next = gold.Position + goldWay * Time.deltaTime;
            if (HitsMap(gold.Position, next, 0.03f * Scale, out RaycastHit hit))
            {
                ToyWorld.Play(gold.Kind == AnimeKind.Fish ? "step" : "clang", hit.point, 0.3f, 2.2f, share: SharedSounds.Anime);
                next = hit.point + hit.normal * (0.035f * Scale);
                goldWay = hit.normal.y > 0.5f ? Vector3.zero : Vector3.Reflect(goldWay, hit.normal) * 0.4f;
            }
            gold.Set(next, gold.Rotation, Scale);
            if (Vector3.Distance(next, ToyPlayer.Head) > 25f * Scale)
                AnimeFx.Remove(ref gold);
        }

        public static void PetDisable()
        {
            AnimeFx.Remove(ref pet);
            AnimeFx.Remove(ref gold);
            PetPerch.Spot = 0;
            goldHeld = petMoves = petHeld = petFalls = petHolding[0] = petHolding[1] = petTossed = false;
            petWakeAt = petHidden = petSearched = petDrop = petChased = 0f;
            petFellAt = float.MaxValue;
            petSawTagged = null;
            petStuck = 0f;
            ToyWorld.Drop("Pixiu");
        }

        #endregion

        #region JoJo and Demon Slayer

        private static AnimeThing menacing;

        public static void MenacingEnable()
        {
            ToyWorld.Use("Menacing");
            ToyKit.Warm("menace");
        }

        public static void Menacing()
        {
            if (!Ready)
                return;
            Vector3 body = ToyPlayer.Head + Vector3.down * (0.2f * Scale), way = Vector3.ProjectOnPlane(ToyPlayer.Forward, Vector3.up);
            Quaternion turn = way.sqrMagnitude > 0.01f ? Quaternion.LookRotation(way) : menacing?.Rotation ?? Quaternion.identity;
            if (menacing == null || !menacing.Alive)
                menacing = AnimeFx.Spawn(AnimeKind.Menacing, body, turn, Scale);
            menacing.Set(body, Quaternion.Slerp(menacing.Rotation, turn, 1f - Mathf.Exp(-4f * Time.deltaTime)), Scale);
        }

        public static void MenacingDisable()
        {
            AnimeFx.Remove(ref menacing);
            ToyWorld.Drop("Menacing");
        }

        private static readonly AnimeThing[] water = new AnimeThing[2];
        private static readonly Swing[] waterSwings = { new Swing(true), new Swing(false) };
        private static readonly float[] waterUntil = new float[2], waterHurtAt = new float[2];

        public static void WaterEnable()
        {
            ToyWorld.Use("Water");
            ToyKit.Warm("water");
        }

        public static void WaterBreathing()
        {
            if (!Ready)
                return;
            for (int i = 0; i < 2; i++)
            {
                bool left = i == 0;
                waterSwings[i].Track();
                if (ToyPlayer.Trigger(left))
                    waterUntil[i] = Time.time + 0.45f;
                else if (Time.time > waterUntil[i])
                {
                    AnimeFx.Remove(ref water[i]);
                    continue;
                }

                ToyPlayer.Hand(left, out Vector3 hand, out Quaternion turn);
                Vector3 at = hand + turn * Vector3.forward * (0.25f * Scale);
                if (water[i] == null)
                    water[i] = AnimeFx.Spawn(AnimeKind.Water, at, turn, Scale);
                water[i].Set(at, turn, Scale);
                if (waterSwings[i].Speed < 2f || Time.time < waterHurtAt[i])
                    continue;
                waterHurtAt[i] = Time.time + 0.12f;
                ToyWorld.Sparks(at, waterSwings[i].Velocity.normalized, new Color(0.6f, 0.85f, 1f), 5, 3f, 0.03f, 0.6f);
                HurtBall(at, 0.8f * Scale, 45f, 5f);
            }
        }

        public static void WaterDisable()
        {
            AnimeFx.Remove(ref water[0]);
            AnimeFx.Remove(ref water[1]);
            ToyWorld.Drop("Water");
        }

        #endregion
    }
}
