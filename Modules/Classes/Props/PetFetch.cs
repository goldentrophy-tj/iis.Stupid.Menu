/*
 * ii's Stupid Menu  Modules/Classes/Props/PetFetch.cs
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
using iiMenu.Modules.Classes.Toys;
using iiMenu.Modules.Categories;
using System.Collections.Generic;
using UnityEngine;
using static iiMenu.Modules.Classes.Toys.ToyKit;

namespace iiMenu.Modules.Classes.Props
{
    /// <summary>A ball to throw and a dot to shine. Your own Anime Pet goes after both, and after those of the others around you.</summary>
    public static class PetFetch
    {
        private const string User = "Pet Fetch";
        private const float Radius = 0.033f, Sees = 20f, DotSees = 12f;
        /// <summary>The state of a ball as others hear it. The rest of the number is who carries it.</summary>
        private const ushort Thrown = 1;

        private static GameObject ball, dot, pointer;
        private static PropThing ballThing, dotThing;
        private static AnimeThing ballSeen, dotSeen;
        private static readonly ToyGrab grab = new ToyGrab { half = Vector3.one * 0.05f };
        private static Vector3 position, velocity, lastHand, handSpeed, spin;
        private static bool on, summoned, resting, thrown, held;
        private static float carriedUntil, pounceAt, tiredUntil, dotAt;
        private static int carrier;

        // What your pet is after. A ball of somebody else is a thing of PropNet, and your own one is null
        private static bool carrying;
        private static PropThing target;
        private static float since, tellAt;
        private static Vector3 mouth;

        private static float Scale => ToyPlayer.Scale;
        private static ushort Mine => (ushort)(PropNet.Me & 0x3FFF);

        /// <summary>Your pet is on the way for something, so it is not called back to you.</summary>
        public static bool Busy { get; private set; }

        /// <summary>How many packets of the prop mods go out next to the one of the anime mods.</summary>
        public static int Streams => ((ball != null || dot != null) && PropNet.Peers.Count > 0 ? 1 : 0) + (carrying && target != null ? 1 : 0);

        #region Looks

        public static GameObject BallModel() => ToyModels.TennisBall(Radius).Make("iiMenu_Ball", ToyWorld.Root);

        public static GameObject DotModel()
        {
            GameObject made = new ToyMesh().Tube(Vector3.zero, Vector3.back * 0.001f, 0.009f, 0.009f, Rgb(255, 60, 60), 14, true).Make("iiMenu_Dot", ToyWorld.Root);
            MeshRenderer halo = Quad("Halo", made.transform, Glow);
            halo.transform.localPosition = Vector3.back * 0.004f;
            halo.transform.localScale = Vector3.one * 0.11f;
            MaterialPropertyBlock tint = new MaterialPropertyBlock();
            tint.SetColor("_BaseColor", new Color(1f, 0.1f, 0.1f, 0.9f));
            halo.SetPropertyBlock(tint);
            return made;
        }

        private static GameObject PointerModel() => new ToyMesh().Tube(new Vector3(0f, 0f, -0.05f), new Vector3(0f, 0f, 0.06f), 0.009f, 0.009f, Rgb(44, 46, 52), 12).Tube(new Vector3(0f, 0f, 0.06f), new Vector3(0f, 0f, 0.072f), 0.0075f, 0.006f, Rgb(206, 170, 84), 12)
            .Tube(new Vector3(0f, 0f, -0.056f), new Vector3(0f, 0f, -0.05f), 0.0095f, 0.0095f, Rgb(206, 170, 84), 12).Box(new Vector3(0f, 0.01f, 0.02f), new Vector3(0.006f, 0.004f, 0.016f), Rgb(222, 62, 52)).Make("iiMenu_Pointer", ToyWorld.Root);

        #endregion

        public static void Enable()
        {
            on = true;
            PropNet.Use(User);
            Warm("bounce", "pat", "click", "swing");
        }

        public static void Disable()
        {
            on = false;
            RemoveBall();
            RemoveDot();
            if (pointer != null)
                Object.Destroy(pointer);
            pointer = null;
            carrying = Busy = false;
            target = null;
            PropNet.Drop(User);
        }

        private static void RemoveBall()
        {
            if (ball != null)
                Object.Destroy(ball);
            ball = null;
            PropNet.Remove(ballThing);
            ballThing = null;
            AnimeFx.Remove(ref ballSeen);
            thrown = held = summoned = false;
            carrier = 0;
            grab.Release();
        }

        private static void RemoveDot()
        {
            if (dot != null)
                Object.Destroy(dot);
            dot = null;
            PropNet.Remove(dotThing);
            dotThing = null;
            AnimeFx.Remove(ref dotSeen);
        }

        public static void Update()
        {
            PropNet.Update();
            if (!ToyPlayer.Ready || !ToyWorld.Exists)
                return;
            MoveBall(Mathf.Min(Time.deltaTime, 0.05f));
            Shine();
            // Nobody asks it where to go while it is held, falls or sits on you
            if (Time.time > askedAt + 0.3f)
            {
                if (carrying)
                    LetGo(mouth == Vector3.zero ? position : mouth);
                Busy = false;
            }
        }

        #region Ball

        private static void MoveBall(float delta)
        {
            ToyPlayer.Hand(true, out Vector3 hand, out Quaternion turn);
            bool summon = ToyPlayer.Primary(true) && !ToyGrab.Busy[0];
            handSpeed = Vector3.Lerp(handSpeed, (hand - lastHand) / Mathf.Max(delta, 0.001f), 0.4f);
            lastHand = hand;
            if (summon)
            {
                if (ball == null)
                {
                    ball = BallModel();
                    ballThing = PropNet.Add(PropKind.Ball, hand, Quaternion.identity, Scale);
                    ballSeen = AnimeFx.Spawn(AnimeKind.Ball, hand, Quaternion.identity, Scale);
                }
                if (!summoned)
                {
                    ToyPlayer.Vibrate(true, 0.4f, 0.05f);
                    if (carrying && target == null)
                        carrying = false;
                    carrier = 0;
                    thrown = false;
                }
                summoned = true;
                velocity = Vector3.zero;
                position = hand + turn * Vector3.forward * (0.05f * Scale);
            }
            else if (summoned)
            {
                summoned = false;
                Toss(handSpeed * 1.35f);
            }
            if (ball == null)
                return;

            Transform look = ball.transform;
            look.localScale = Vector3.one * Scale;
            bool carriedHere = carrying && target == null, carriedAway = carrier != 0;
            if (carriedAway && Time.time > carriedUntil)
                carrier = 0;
            if (!summon && !carriedAway)
            {
                look.position = position;
                grab.Update(look);
                if (grab.Hand >= 0)
                {
                    held = true;
                    thrown = false;
                    if (carriedHere)
                        carrying = carriedHere = false;
                    position = look.position;
                }
                else if (held)
                {
                    held = false;
                    Toss(grab.Velocity * 1.35f);
                }
                else if (!resting && !carriedHere)
                    Roll(delta);
            }
            look.position = position;
            look.Rotate(spin * (delta * Mathf.Rad2Deg), Space.World);
            ballThing.position = position;
            ballThing.rotation = look.rotation;
            ballThing.size = look.localScale.x;
            ballSeen.Set(position, ballThing.rotation, ballThing.size);
            ballThing.extra = (ushort)((thrown ? Thrown : 0) | (carriedAway ? carrier : carriedHere ? Mine : 0) << 1);
            if ((position - ToyPlayer.Head).sqrMagnitude > 6400f)
                RemoveBall();
        }

        private static void Toss(Vector3 speed)
        {
            velocity = Vector3.ClampMagnitude(speed, 20f);
            thrown = velocity.magnitude > 0.8f * Scale;
            resting = false;
            tiredUntil = 0f;
            if (thrown)
                ToyWorld.Play("swing", position, 0.3f, 1.3f);
        }

        private static void Roll(float delta)
        {
            velocity += Physics.gravity * delta;
            Vector3 move = velocity * delta;
            float far = move.magnitude, radius = Radius * Scale;
            if (far < 0.00001f)
                return;
            if (!Physics.SphereCast(position, radius * 0.95f, move / far, out RaycastHit hit, far + 0.002f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
            {
                position += move;
                return;
            }
            position += move / far * Mathf.Max(0f, hit.distance - 0.002f);
            float into = -Vector3.Dot(velocity, hit.normal);
            Vector3 along = velocity + hit.normal * into;
            bool hops = into > 0.9f;
            velocity = hops ? along * 0.82f + hit.normal * (into * 0.62f) : along * Mathf.Exp(-1.1f * delta);
            position += hit.normal * 0.001f;
            spin = Vector3.Cross(hit.normal, velocity) / radius;
            if (hops)
                ToyWorld.Play("bounce", position, Mathf.Clamp01(into * 0.07f), 1.5f);
            else if (velocity.magnitude < 0.12f && hit.normal.y > 0.8f)
            {
                resting = true;
                velocity = spin = Vector3.zero;
            }
        }

        /// <summary>The pet of somebody else brings your ball. The first one that gets there has it.</summary>
        public static void CarriedBy(PropNet.Peer peer, ushort id, Vector3 at, bool let)
        {
            int actor = peer.actor & 0x3FFF;
            if (!on || ballThing == null || ballThing.id != id || (at - ToyPlayer.Head).sqrMagnitude > 1600f || !PropNet.Near(peer, at))
                return;
            if (carrier != actor && (let || carrier != 0 || carrying && target == null || !thrown || summoned || held || (at - position).sqrMagnitude > 2.25f * Mathf.Max(1f, Scale)))
                return;
            position = at;
            if (let)
            {
                carrier = 0;
                thrown = resting = false;
                velocity = spin = Vector3.zero;
                return;
            }
            carrier = actor;
            carriedUntil = Time.time + 1.5f;
        }

        #endregion

        #region Dot

        private static void Shine()
        {
            int side = ToyPlayer.Trigger(false) && !ToyGrab.Busy[1] ? 1 : ToyPlayer.Trigger(true) && !ToyGrab.Busy[0] ? 0 : -1;
            if (pointer == null && side >= 0)
                pointer = PointerModel();
            if (pointer != null && pointer.activeSelf != side >= 0)
                pointer.SetActive(side >= 0);
            RaycastHit hit = default;
            Vector3 hand = Vector3.zero;
            Quaternion turn = Quaternion.identity;
            if (side >= 0)
            {
                ToyPlayer.Hand(side == 0, out hand, out turn);
                pointer.transform.SetPositionAndRotation(hand, turn);
                pointer.transform.localScale = Vector3.one * Scale;
            }
            if (side < 0 || !Physics.Raycast(hand, turn * Vector3.forward, out hit, 40f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
            {
                if (dot != null)
                    RemoveDot();
                return;
            }
            if (dot == null)
            {
                dot = DotModel();
                dotThing = PropNet.Add(PropKind.Dot, hit.point, Quaternion.identity);
                dotSeen = AnimeFx.Spawn(AnimeKind.Dot, hit.point, Quaternion.identity);
            }
            dotThing.position = hit.point + hit.normal * 0.003f;
            dotThing.rotation = Quaternion.LookRotation(-hit.normal);
            dot.transform.SetPositionAndRotation(dotThing.position, dotThing.rotation);
            dotSeen.Set(dotThing.position, dotThing.rotation, 1f);
            dotAt = Time.time;
        }

        #endregion

        #region The pet

        private static float askedAt = -99f;

        private static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        /// <summary>Where your pet wants to go, or null when nothing is going on. Called once a frame by the pet.</summary>
        public static Vector3? Goal(AnimeThing pet, float size, bool stuck)
        {
            Busy = false;
            askedAt = Time.time;
            if (!on || pet.Pet == null)
                return null;
            Vector3 at = pet.Position;
            float near = Mathf.Max(Scale, size);
            mouth = pet.Pet.Mouth(out _);

            if (stuck && Time.time > tiredUntil)
            {
                // It can not get there, so it leaves this throw alone
                if (carrying)
                    LetGo(at + Vector3.up * (Radius * Scale));
                tiredUntil = Time.time + 6f;
                return null;
            }
            if (carrying)
                return Bring(pet, size, near);

            if (Time.time < tiredUntil)
                return null;
            if (Dot(at, near, out Vector3 spot))
            {
                Busy = true;
                if (Flat(spot, at) < 0.3f * size + 0.05f && Time.time > pounceAt)
                {
                    pounceAt = Time.time + Random.Range(0.7f, 1.3f);
                    pet.Pet.Happy();
                    ToyWorld.Play("pat", at, 0.2f * AnimeFx.PetVolume, 1.6f);
                }
                return spot;
            }

            PropThing other = null;
            float best = Sees * near;
            bool own = ball != null && thrown && carrier == 0 && !summoned && !held && Vector3.Distance(position, at) < best;
            if (own)
                best = Vector3.Distance(position, at);
            foreach (PropNet.Peer peer in PropNet.Peers.Values)
                foreach (PropThing thing in peer.things)
                    if (thing.kind == PropKind.Ball && thing.extra == Thrown && thing.model != null && Vector3.Distance(thing.model.transform.position, at) < best && Vector3.Distance(thing.model.transform.position, ToyPlayer.Head) < Sees * near)
                        (other, best) = (thing, Vector3.Distance(thing.model.transform.position, at));
            if (!own && other == null)
                return null;

            Busy = true;
            Vector3 goal = other != null ? other.model.transform.position : position;
            if (Flat(goal, at) > 0.22f * size + 0.08f * Scale || Mathf.Abs(goal.y - at.y) > 0.45f * near)
                return goal;
            carrying = true;
            target = other;
            since = Time.time;
            tellAt = 0f;
            pet.Pet.Happy();
            ToyWorld.Play("pat", goal, 0.3f * AnimeFx.PetVolume, 1.5f);
            return Bring(pet, size, near);
        }

        private static Vector3? Bring(AnimeThing pet, float size, float near)
        {
            Busy = true;
            Vector3 thrower = ToyPlayer.Head, forward = ToyPlayer.Forward;
            if (target != null)
            {
                bool lost = target.model == null || !PropNet.Peers.TryGetValue(target.actor, out PropNet.Peer owner) || owner.rig == null;
                if (lost || Time.time > since + 1.5f && target.extra >> 1 != Mine)
                {
                    carrying = false;
                    target = null;
                    return null;
                }
                Transform head = PropNet.Peers[target.actor].rig.headMesh.transform;
                (thrower, forward) = (head.position, head.forward);
            }

            if (target != null && Time.time > tellAt)
            {
                tellAt = Time.time + AnimeNet.Pace;
                Vector3 now = mouth;
                ushort id = target.id;
                PropNet.Tell(PropNet.Part.Carry, writer =>
                {
                    writer.Write(id);
                    ToyNet.Write(writer, now);
                }, false, target.actor);
            }

            Vector3 front = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
            Vector3 goal = thrower + front * (0.55f * Scale + 0.25f * size);
            if (Flat(goal, pet.Position) > 0.35f * near)
                return goal;
            LetGo(mouth);
            pet.Pet.Happy();
            AnimeFx.Play(AnimeMoment.Love, pet.Position + Vector3.up * (0.45f * size), Quaternion.identity, near);
            return null;
        }

        /// <summary>Puts the ball in the mouth, after the pet moved.</summary>
        public static void Follow(AnimeThing pet, float size)
        {
            if (!carrying || pet.Pet == null)
                return;
            mouth = pet.Pet.Mouth(out Quaternion way);
            Transform look = target == null ? ball.transform : target.model.transform;
            if (target == null)
                position = mouth;
            else
                target.ledFrame = Time.frameCount;
            // A small one would not be seen behind the ball
            look.localScale = Vector3.one * Mathf.Min(Scale, size * 1.15f);
            look.SetPositionAndRotation(mouth, way);
        }

        private static void LetGo(Vector3 at)
        {
            carrying = false;
            if (target == null)
            {
                position = at;
                velocity = spin = Vector3.zero;
                thrown = resting = false;
                return;
            }
            ushort id = target.id;
            // It falls out of the mouth, and the one who owns it does not know how high that is
            if (Physics.Raycast(at, Vector3.down, out RaycastHit floor, 2f * Scale, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                at = floor.point + Vector3.up * (Radius * Scale);
            PropNet.Tell(PropNet.Part.Release, writer =>
            {
                writer.Write(id);
                ToyNet.Write(writer, at);
            }, true, target.actor);
            target = null;
        }

        /// <summary>The closest dot on something it can walk to.</summary>
        private static bool Dot(Vector3 at, float near, out Vector3 spot)
        {
            spot = Vector3.zero;
            float best = DotSees * near;
            if (dot != null && Time.time < dotAt + 0.2f)
                Closer(dotThing.position, ref spot, ref best, at, near);
            foreach (PropNet.Peer peer in PropNet.Peers.Values)
                foreach (PropThing thing in peer.things)
                    if (thing.kind == PropKind.Dot && thing.model != null)
                        Closer(thing.model.transform.position, ref spot, ref best, at, near);
            return best < DotSees * near;
        }

        private static void Closer(Vector3 dot, ref Vector3 spot, ref float best, Vector3 at, float near)
        {
            float far = Vector3.Distance(dot, at);
            if (far < best && Mathf.Abs(dot.y - at.y) < 1.2f * near && (dot - ToyPlayer.Head).sqrMagnitude < 400f * near * near)
                (spot, best) = (dot, far);
        }

        #endregion
    }
}
