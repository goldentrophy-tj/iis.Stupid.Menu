/*
 * ii's Stupid Menu  Modules/Classes/Movement/BranchClimber.cs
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

using System;
using UnityEngine;

namespace iiMenu.Modules.Classes.Movement
{
    /// <summary>Works out where two hands have to go to climb and swing through trees. It only ever moves hands, the game's own locomotion does the rest.</summary>
    public sealed class BranchClimber
    {
        public struct Body
        {
            public Vector3 head, velocity, gravity, left, right;
            public Quaternion view;
            public Vector2 steer;
            public float scale, maxSpeed, multiplier, ahead, delta;
            public bool leftTouching, rightTouching;
        }

        private struct Hand
        {
            public Vector3 at, speed;
            public Quaternion turn;
        }

        private struct Hold
        {
            public Vector3 point, normal;
            public float seen;
        }

        private struct Plan
        {
            public bool found, left;
            public Hold hold;
            public Vector3 arrive, launch;
            public float time, worth;
        }

        private const int HoldCount = 160, SideCount = 24, RecentCount = 5, LooksPerFrame = 6, OptionCount = 6;
        private const float Radius = 0.03f, Reach = 0.7f, Longest = 0.86f, Stroke = 0.55f, SlowPush = 34f, FastPush = 120f, HandAcceleration = 95f, HandSpeed = 9f, Gap = 0.74f, TrunkSize = 0.8f;

        private readonly Hold[] holds = new Hold[HoldCount];
        private readonly Vector3[] recent = new Vector3[RecentCount];
        private readonly Plan[] options = new Plan[OptionCount], single = new Plan[1];
        private readonly Hand[] hands = new Hand[2];
        private readonly Vector3[] grip = new Vector3[2], sent = new Vector3[2];
        private readonly bool[] sides = new bool[SideCount];
        private readonly float[] caught = new float[2], snagged = new float[2];
        private readonly bool[] gripping = new bool[2];
        private readonly Func<RaycastHit, bool> holdable;
        private readonly int mask;
        private readonly Quaternion grasp;
        private uint random;
        private int nextHold, nextRecent, option;

        private Body body;
        private Quaternion facing, unface;
        private Plan next, after;
        private Vector3 flat, trunk, lane, corner, push, leftShoulder, rightShoulder;
        private float clock, frame, climb, floor, still, trunkLow, trunkHigh, trunkSeen, laneUntil, scaleAgain, arriveAt, late, thinkAt, since, untouched, travelled, strength;
        private bool grounded, hasTrunk, scaling, pulling, pushing, held, torn, lastLeft;
        private int probe;

        public int Casts { get; private set; }
        public bool Pushing => pushing;
        public bool HasHold => next.found;
        public Vector3 Trunk => trunk;

        public BranchClimber(int mask, Quaternion handTurn, Func<RaycastHit, bool> holdable, uint seed)
        {
            this.mask = mask;
            this.holdable = holdable;
            grasp = Quaternion.Inverse(handTurn);
            random = seed | 1;
        }

        public void Begin(in Body now, Vector3 left, Quaternion leftTurn, Vector3 right, Quaternion rightTurn)
        {
            body = now;
            hands[0] = new Hand { at = left - now.head, turn = leftTurn };
            hands[1] = new Hand { at = right - now.head, turn = rightTurn };
            (sent[0], sent[1]) = (now.left, now.right);
            caught[0] = caught[1] = snagged[0] = snagged[1] = still = 0f;
            gripping[0] = gripping[1] = false;
            facing = Yaw(now.view);
            Array.Clear(holds, 0, HoldCount);
            for (int i = 0; i < RecentCount; i++)
                recent[i] = Vector3.positiveInfinity;
            next = after = default;
            pushing = hasTrunk = false;
            scaling = false;
            probe = 0;
            clock = thinkAt = climb = laneUntil = scaleAgain = 0f;
            lane = Vector3.zero;
            frame = now.delta;
        }

        public void Get(bool left, out Vector3 position, out Quaternion rotation)
        {
            Hand hand = hands[left ? 0 : 1];
            position = body.head + hand.at;
            rotation = hand.turn;
        }

        public void Step(in Body now)
        {
            body = now;
            Casts = 0;
            float delta = now.delta, scale = now.scale;
            clock += delta;
            frame = Mathf.Lerp(frame, delta, 0.1f);
            facing = Quaternion.Slerp(facing, Yaw(now.view), 1f - Mathf.Exp(-10f * delta));
            unface = Quaternion.Inverse(facing);
            leftShoulder = facing * new Vector3(-0.17f, -0.15f, -0.02f) * scale;
            rightShoulder = facing * new Vector3(0.17f, -0.15f, -0.02f) * scale;
            Vector3 look = now.view * Vector3.forward;
            flat = Yaw(now.view) * (now.steer.sqrMagnitude > 0.09f ? new Vector3(now.steer.x, 0f, now.steer.y).normalized : Vector3.forward);

            grounded = Cast(now.head, Vector3.down, 12f * scale, out RaycastHit below) && below.distance < 0.63f * scale;
            still = pushing || now.velocity.sqrMagnitude > 0.15f * 0.15f * scale * scale ? 0f : still + delta;
            grounded |= still > 0.15f;
            floor = below.collider != null ? below.distance / scale : 12f;
            float up = Mathf.Asin(Mathf.Clamp(look.y, -1f, 1f)) * Mathf.Rad2Deg;
            bool nearTrunk = hasTrunk && Flat(trunk - now.head).magnitude < 2.4f * scale;
            float wanted = Mathf.InverseLerp(12f, 32f, up);
            if (up > -25f && nearTrunk && floor < (climb > 0.5f ? 6f : 3f))
                wanted = Mathf.Max(wanted, 0.8f);
            climb = Mathf.MoveTowards(climb, wanted, delta * 2.5f);

            for (int i = 0; i < 2; i++)
            {
                // The game stops a hand at a surface, so this has to carry on from where the hand really is
                Vector3 off = (i == 0 ? now.left : now.right) - sent[i];
                bool apart = off.sqrMagnitude > 0.03f * 0.03f * scale * scale;
                caught[i] = apart ? 0.15f : Mathf.Max(0f, caught[i] - delta);
                snagged[i] = caught[i] > 0f ? snagged[i] + delta : 0f;
                if (snagged[i] > 0.4f && next.found && next.left == (i == 0) && !pushing)
                    next = default;
                torn |= gripping[i] && off.sqrMagnitude > 0.1f * 0.1f * scale * scale;
                if (!apart || gripping[i])
                    continue;
                hands[i].at += off;
                hands[i].speed = Vector3.zero;
            }

            for (int i = 0; i < LooksPerFrame; i++)
                LookAround(i);

            scaling = climb > 0.5f && hasTrunk && clock > scaleAgain && Flat(trunk - now.head).sqrMagnitude < 1.5f * 1.5f * scale * scale && now.head.y < trunkHigh + 1f * scale;
            if (scaling)
                LookUp();
            else
                lane = Vector3.zero;

            if (pushing)
                Push();
            if (!pushing)
                Fly();
            for (int i = 0; i < 2; i++)
            {
                Turn(i);
                sent[i] = now.head + hands[i].at;
            }
        }

        // ---- finding holds ----

        private void LookAround(int kind)
        {
            float scale = body.scale;
            Vector3 eye = body.head + body.velocity * body.ahead;
            if (scaling && !pushing)
                eye.y += Mathf.Clamp(body.velocity.y * 0.15f, -0.5f * scale, 0.5f * scale);
            if (!pushing && !grounded)
                eye += body.velocity * (0.25f * Roll());
            RaycastHit hit;
            if (kind == 0 && grounded)
            {
                if (Cast(eye, (flat * (0.6f * Roll()) + Vector3.Cross(Vector3.up, flat) * (0.9f * Roll() - 0.45f) + Vector3.down * 0.6f).normalized, scale, out hit))
                    Remember(hit);
            }
            else if (kind == 1 && body.velocity.y < -2f * scale)
            {
                if (Cast(eye, (body.velocity.normalized + new Vector3(Roll() - 0.5f, Roll() - 0.5f, Roll() - 0.5f) * 0.9f).normalized, 8f * scale, out hit))
                    Remember(hit);
            }
            else if (kind < 2)
            {
                Vector3 way = Quaternion.AngleAxis((Roll() + Roll() - 1f) * 110f, Vector3.up) * flat;
                way = (way + Vector3.up * Mathf.Lerp(-1.1f, 0.9f + climb, Roll())).normalized;
                if (Cast(eye, way, 5f * scale, out hit))
                    Remember(hit);
            }
            else if (kind < (scaling ? 2 : climb > 0.5f ? 3 : 5) || !hasTrunk)
            {
                Vector3 way = Quaternion.AngleAxis((Roll() + Roll() - 1f) * 100f, Vector3.up) * flat * (Mathf.Lerp(0.5f, 4.6f - climb * 1.5f, Roll()) * scale);
                way += Vector3.up * (Mathf.Lerp(0.2f, 2.6f, Roll()) * scale);
                float far = way.magnitude;
                if (Cast(eye, way / far, far, out hit))
                    Remember(hit);
                else if (Cast(eye + way, Vector3.down, 4f * scale, out hit))
                    Remember(hit);
            }
            else
            {
                Vector3 away = Flat(body.head - trunk).normalized;
                away = Quaternion.AngleAxis((Roll() - 0.5f) * (pushing || !grounded ? 190f : 250f), Vector3.up) * away;
                Vector3 from = new Vector3(trunk.x, eye.y + (scaling ? Mathf.Lerp(-0.2f, 1f, Roll()) : Mathf.Lerp(-0.3f, 1.9f, Roll())) * scale, trunk.z) + away * (1.15f * scale), way = from - eye;
                float far = way.magnitude;
                if (Cast(eye, way.normalized, far, out hit) || Cast(from, -away, 1.1f * scale, out hit))
                    Remember(hit);
            }
        }

        private void Remember(in RaycastHit hit)
        {
            if (hit.collider == null || hit.collider.attachedRigidbody != null || hit.normal.y < -0.35f || holdable != null && !holdable(hit))
                return;
            int slot = nextHold;
            float apart = 0.22f * body.scale;
            for (int i = 0; i < HoldCount; i++)
                if ((holds[i].point - hit.point).sqrMagnitude < apart * apart && Vector3.Dot(holds[i].normal, hit.normal) > 0.9f)
                {
                    slot = i;
                    break;
                }
            holds[slot] = new Hold { point = hit.point, normal = hit.normal, seen = clock };
            if (slot == nextHold)
                nextHold = (nextHold + 1) % HoldCount;

            // A trunk is something upright that keeps showing up above itself
            if (Mathf.Abs(hit.normal.y) > 0.3f)
                return;
            Vector3 middle = hit.point - Flat(hit.normal).normalized * (0.5f * body.scale);
            if (Flat(middle - trunk).magnitude < 0.9f * body.scale && clock - trunkSeen < 2f)
            {
                Vector3 moved = Vector3.Lerp(trunk, middle, 0.15f);
                trunk = new Vector3(moved.x, 0f, moved.z);
                trunkLow = Mathf.Min(trunkLow, hit.point.y);
                trunkHigh = Mathf.Max(trunkHigh, hit.point.y);
                trunkSeen = clock;
                hasTrunk = trunkHigh - trunkLow > 1.6f * body.scale;
            }
            else if (!hasTrunk || clock - trunkSeen > 0.7f || Flat(middle - body.head).magnitude + 1f * body.scale < Flat(trunk - body.head).magnitude)
            {
                trunk = new Vector3(middle.x, 0f, middle.z);
                trunkLow = trunkHigh = hit.point.y;
                trunkSeen = clock;
                hasTrunk = false;
            }
        }

        // Keeps the way up clear, and goes round the trunk when a branch is above
        private void LookUp()
        {
            float scale = body.scale;
            Vector3 away = Flat(body.head - trunk).normalized;
            if (lane == Vector3.zero)
                lane = away;
            if (probe == 1 && clock < laneUntil)
                probe = 0;
            Vector3 way = Quaternion.AngleAxis(((probe & 1) == 0 ? 1f : -1f) * ((probe + 1) >> 1) * 24f, Vector3.up) * away;
            Vector3 from = probe == 0 ? body.head : new Vector3(trunk.x, body.head.y, trunk.z) + way * (Gap * scale);
            Casts++;
            bool blocked = Physics.SphereCast(from, 0.18f * scale, Vector3.up, out _, 1.9f * scale, mask, QueryTriggerInteraction.Ignore);
            if (!blocked)
            {
                lane = way;
                laneUntil = clock + (probe == 0 ? 0f : 0.8f);
            }
            probe = blocked ? probe + 1 : 0;
            if (probe <= 12)
                return;
            probe = 0;
            lane = Vector3.zero;
            scaleAgain = clock + 2f;
            scaling = false;
        }

        private bool Cast(Vector3 from, Vector3 way, float far, out RaycastHit hit)
        {
            Casts++;
            return Physics.Raycast(from, way, out hit, far, mask, QueryTriggerInteraction.Ignore);
        }

        // ---- choosing ----

        private Vector3 Heading(Vector3 normal)
        {
            Vector3 way = Vector3.Lerp(flat * 0.8f + Vector3.up * 0.6f, Vector3.up + flat * 0.1f, climb).normalized;
            float into = Vector3.Dot(way, normal);
            return (way + normal * (0.2f - Mathf.Min(0f, into))).normalized;
        }

        private Vector3 Shoulder(bool left) => left ? leftShoulder : rightShoulder;

        private Vector3 Standoff(in Hold hold, bool left, float gap)
        {
            Vector3 hand = Heading(hold.normal) * 0.28f - hold.normal * Mathf.Lerp(gap, 0.5f, hold.normal.y);
            return hold.point + (hold.normal * Radius - hand) * body.scale - Shoulder(left);
        }

        // Stays close in front of a trunk and reaches round its side, which is what keeps a climb from drifting off
        private Vector3 Hug(in Hold hold, Vector3 from, Vector3 normal, int kind)
        {
            Vector3 middle = Flat(trunk - from).normalized, sideways = Flat(normal);
            sideways = (sideways - middle * Vector3.Dot(sideways, middle)).normalized;
            Vector3 at = from + (sideways * ((kind & 2) == 0 ? 0.1f : 0.22f) + middle * ((kind & 4) == 0 ? 0.02f : 0.12f)) * body.scale;
            at.y = hold.point.y - 0.13f * body.scale;
            return at;
        }

        private bool Comfortable(Vector3 head, Vector3 point, bool left, float reach, float across = 0.28f)
        {
            Vector3 arm = point - head - Shoulder(left);
            if (arm.sqrMagnitude > reach * reach * body.scale * body.scale)
                return false;
            arm = unface * arm / body.scale;
            return arm.z > -0.05f - across && (left ? -arm.x : arm.x) > -across;
        }

        private float Worth(Vector3 from, Vector3 arrive, float time, bool again)
        {
            float scale = body.scale;
            Vector3 gain = (arrive - from) / scale;
            float along = Vector3.Dot(gain, flat), side = (Flat(gain) - flat * along).magnitude;
            float value = (along * Mathf.Lerp(1.25f, 0.1f, climb) - side * Mathf.Lerp(0.45f, 0.1f, climb) + gain.y * Mathf.Lerp(floor < 4f ? 0.8f : 0.4f, 1.5f, climb)) / (time + 0.25f);
            if (hasTrunk)
            {
                float before = Flat(from - trunk).magnitude / scale, now = Flat(arrive - trunk).magnitude / scale;
                value += (Mathf.Max(before, 0.78f) - Mathf.Max(now, 0.78f)) * climb * 4f;
            }
            return value - (again ? 1.4f : 0f) + Roll() * 0.5f;
        }

        private float Liking(in Hold hold)
        {
            float value = Vector3.Dot(hold.normal, Heading(hold.normal)) * 1.2f;
            for (int i = 0; i < RecentCount; i++)
                if ((recent[i] - hold.point).sqrMagnitude < 0.16f * body.scale * body.scale)
                    value -= 1.6f;
            return value;
        }

        // How far the body can go this way before the arm is straight
        private float Room(Vector3 arm, Vector3 way)
        {
            float along = Vector3.Dot(arm, way), longest = Longest * body.scale;
            return along + Mathf.Sqrt(Mathf.Max(0f, along * along + longest * longest - arm.sqrMagnitude));
        }

        // The best places to fly to when this hand pushes off at a point with this normal
        private void Scan(Vector3 head, Vector3 speed, Vector3 point, Vector3 normal, bool hand, Plan[] into)
        {
            Vector3 arm = point - head - Shoulder(hand), from = Leave(head, arm, normal);
            float scale = body.scale, limit = Mathf.Min(body.maxSpeed, 7f * scale) * 0.97f;
            // While a hand pushes the game only ever adds to the speed away from the surface
            float outward = Vector3.Dot(speed, normal) * 1.5f + 0.1f * scale;
            // The game averages the last six frames, so an arm's length is only worth so much speed
            float power = body.multiplier * 0.9f / (6f * frame);
            int count = into.Length, stride = count > 1 ? 1 : 2;
            for (int i = 0; i < count; i++)
                into[i] = new Plan { worth = -1.5f };
            for (int i = 0; i < HoldCount; i++)
            {
                Hold hold = holds[i];
                if (hold.seen <= 0f || clock - hold.seen > 2.5f || (hold.point - from).sqrMagnitude > 25f * scale * scale || (hold.point - point).sqrMagnitude < 0.02f * scale * scale)
                    continue;
                Plan best = new Plan { worth = into[count - 1].worth };
                bool upright = Mathf.Abs(hold.normal.y) < 0.5f, hug = upright && hasTrunk && Flat(hold.point - trunk).sqrMagnitude < 0.8f * scale * scale;
                float liking = Liking(hold);
                int sides = hug ? 14 : upright ? 6 : 2;
                for (int side = 0; side < sides; side++)
                {
                    bool left = (side & 1) == 0;
                    if (stride > 1 && (side & 2) != 0)
                        continue;
                    Vector3 arrive = side < 6 ? Standoff(hold, left, 0.27f + (side >> 1) * 0.13f) : Hug(hold, from, normal, side), way = arrive - from;
                    if (way.sqrMagnitude < 0.09f * scale * scale || way.sqrMagnitude > limit * limit || Vector3.Dot(arrive - hold.point, hold.normal) < (side < 6 ? 0.25f : 0.14f) * scale || !Comfortable(arrive, hold.point, left, Reach - 0.08f))
                        continue;
                    float shortest = way.magnitude / limit;
                    for (int step = stride - 1; step < 4; step += stride)
                    {
                        float time = Mathf.Max(left == hand ? 0.34f : 0.18f, shortest * 1.02f) + step * 0.13f;
                        Vector3 launch = way / time - body.gravity * (time * 0.5f), land = launch + body.gravity * time;
                        float size = launch.magnitude, start = Mathf.Max(0f, Vector3.Dot(speed, launch) / size);
                        if (size > limit || size < 1.3f * scale || Vector3.Dot(launch, normal) < Mathf.Max(0.07f * size, outward) || size > start * 0.3f + power * Mathf.Min(Room(arm, launch / size), Stroke * scale) || Vector3.Dot(land, hold.normal) > 0.3f * scale || land.y < -6f * scale)
                            continue;
                        float worth = liking + Worth(from, arrive, time, left == hand) - Mathf.Max(0f, -Vector3.Dot(land, hold.normal) / scale - 2.5f) * 0.4f;
                        if (worth > best.worth)
                            best = new Plan { found = true, left = left, hold = hold, arrive = arrive, launch = launch, time = time, worth = worth };
                    }
                }
                if (!best.found)
                    continue;
                int slot = count - 1;
                for (; slot > 0 && into[slot - 1].worth < best.worth; slot--)
                    into[slot] = into[slot - 1];
                into[slot] = best;
            }
        }

        private Vector3 Leave(Vector3 head, Vector3 arm, Vector3 normal)
        {
            Vector3 way = Heading(normal);
            return head + way * Mathf.Min(0.35f * body.scale, Room(arm, way) * 0.7f);
        }

        // Looks one move further, a little every frame, so there is a plan by the time the hand lands
        private void Think(Vector3 head, Vector3 speed)
        {
            Vector3 point = next.hold.point, normal = next.hold.normal;
            if (option == 0)
                Scan(head, speed, point, normal, next.left, options);
            else
            {
                Plan plan = options[option - 1];
                if (plan.found && Clear(head, Leave(head, point - head - Shoulder(next.left), normal), plan))
                {
                    Scan(plan.arrive, plan.launch + body.gravity * plan.time, plan.hold.point, plan.hold.normal, plan.left, single);
                    plan.worth += single[0].found ? single[0].worth * 0.8f : -3f;
                    if (!after.found || plan.worth > after.worth)
                        after = plan;
                }
            }
            option = (option + 1) % (OptionCount + 1);
        }

        private void Aim(Plan plan)
        {
            next = plan;
            after = default;
            option = 0;
            late = 0f;
            arriveAt = clock + plan.time;
        }

        private bool Clear(Vector3 head, Vector3 from, in Plan plan)
        {
            Vector3 last = head, low = Vector3.down * (0.36f * body.scale);
            for (int i = 1; i <= 3; i++)
            {
                float time = plan.time * i / 3f;
                Vector3 at = from + plan.launch * time + body.gravity * (time * time * 0.5f), way = at - last;
                float far = way.magnitude;
                Casts++;
                if (far > 0.001f && Physics.CapsuleCast(last, last + low, 0.13f * body.scale, way / far, far, mask, QueryTriggerInteraction.Ignore))
                    return false;
                last = at;
            }
            return true;
        }

        // Something the hands can get to on the way the body is already going
        private Plan Catch()
        {
            Plan first = default, second = default, third = default;
            first.worth = second.worth = third.worth = float.MinValue;
            Vector3 start = Ahead(0.14f), end = Ahead(0.74f), middle = (start + end) * 0.5f;
            float far = (end - start).magnitude * 0.5f + 1.3f * body.scale;
            for (int i = 0; i < HoldCount; i++)
            {
                Hold hold = holds[i];
                if (hold.seen <= 0f || clock - hold.seen > 2.5f || (hold.point - middle).sqrMagnitude > far * far)
                    continue;
                float liking = Liking(hold);
                for (int side = 0; side < 2; side++)
                    for (float time = 0.14f; time < 0.75f; time += 0.1f)
                    {
                        bool left = side == 0;
                        if (snagged[side] > 0.4f)
                            break;
                        Vector3 head = Ahead(time), ideal = Standoff(hold, left, 0.38f);
                        if (!Comfortable(head, hold.point, left, Reach) || Vector3.Dot(head - hold.point, hold.normal) < 0.12f * body.scale)
                            continue;
                        float worth = liking + Worth(body.head, head, 0.5f, left == lastLeft) - (head - ideal).magnitude / body.scale * 2f - time * 1.5f - Mathf.Max(0f, 0.4f - Room(hold.point - head - Shoulder(left), Heading(hold.normal)) / body.scale) * 6f;
                        if (worth <= third.worth)
                            continue;
                        Plan plan = new Plan { found = true, left = left, hold = hold, arrive = head, time = time, worth = worth };
                        if (worth > first.worth)
                            (first, second, third) = (plan, first, second);
                        else if (worth > second.worth)
                            (second, third) = (plan, second);
                        else
                            third = plan;
                    }
            }
            Plan best = first;
            float most = float.MinValue;
            for (int i = 0; i < 3; i++)
            {
                Plan plan = i == 0 ? first : i == 1 ? second : third;
                if (!plan.found)
                    continue;
                Scan(plan.arrive, grounded ? Vector3.zero : body.velocity + body.gravity * plan.time, plan.hold.point, plan.hold.normal, plan.left, single);
                float worth = plan.worth * 0.5f + (single[0].found ? single[0].worth : grounded ? -20f : -3f);
                if (worth > most)
                    (best, most) = (plan, worth);
            }
            return best;
        }

        // The next place for a hand on the trunk being climbed, round its side so the arms can pull in as well as up
        private Plan Grab()
        {
            float scale = body.scale;
            Plan best = new Plan { worth = float.MinValue };
            Vector3 across = facing * Vector3.right;
            Corner();
            for (int i = 0; i < HoldCount; i++)
            {
                Hold hold = holds[i];
                if (hold.seen <= 0f || clock - hold.seen > 2f || Flat(hold.point - trunk).sqrMagnitude > TrunkSize * TrunkSize * scale * scale || Mathf.Abs(hold.point.y - body.head.y - body.velocity.y * 0.2f) > 1.5f * scale)
                    continue;
                for (int side = 0; side < 2; side++)
                    for (float time = 0.1f; time < 0.45f; time += 0.05f)
                    {
                        bool left = side == 0;
                        if (snagged[side] > 0.4f)
                            break;
                        Vector3 head = Ahead(time), arm = hold.point - head;
                        if (!Comfortable(head, hold.point, left, Reach - 0.02f, 0.1f) || Vector3.Dot(arm, hold.normal) > -0.05f * scale)
                            continue;
                        // A hand can only push away from the trunk, so the side faces that send the body back in are best
                        float toward = Vector3.Dot(body.velocity, hold.normal), away = (toward > 0f ? toward * 1.5f : toward) - Vector3.Dot(Wanted(head), hold.normal);
                        float worth = Mathf.Max(0f, away) / scale * -2.5f + Mathf.Min(0f, hold.normal.y + 0.1f) * 6f + Vector3.Dot(hold.normal, across) * (left ? -0.7f : 0.7f) - Mathf.Abs(arm.y / scale - 0.22f) * 2.5f - Mathf.Abs(time - 0.2f) * 2f - (left == lastLeft ? 1.8f : 0f) + Roll() * 0.25f;
                        if (worth > best.worth)
                            best = new Plan { found = true, left = left, hold = hold, arrive = head, time = time, worth = worth };
                    }
            }
            return best;
        }

        // Facing an edge of the trunk, each hand has a side that pulls the body in when it is dragged back
        private void Corner()
        {
            float scale = body.scale;
            Vector3 away = Flat(body.head - trunk).normalized;
            Array.Clear(sides, 0, SideCount);
            for (int i = 0; i < HoldCount; i++)
            {
                Hold hold = holds[i];
                if (hold.seen <= 0f || clock - hold.seen > 3f || Mathf.Abs(hold.normal.y) > 0.5f || Flat(hold.point - trunk).sqrMagnitude > TrunkSize * TrunkSize * scale * scale || Mathf.Abs(hold.point.y - body.head.y) > 1.6f * scale)
                    continue;
                float turn = Vector3.SignedAngle(away, Flat(hold.normal), Vector3.up);
                sides[Mathf.Clamp((int)((turn + 180f) * SideCount / 360f), 0, SideCount - 1)] = true;
            }
            float least = 70f, middle = 0f;
            for (int i = 0; i < SideCount; i++)
                for (int j = i + 5; sides[i] && j < SideCount && j <= i + 9; j++)
                {
                    float turn = (i + j + 1) * 180f / SideCount - 180f, cost = Mathf.Abs(turn) + Mathf.Abs(j - i - 7) * 8f;
                    if (sides[j] && cost < least)
                        (least, middle) = (cost, turn);
                }
            corner = Quaternion.AngleAxis(middle, Vector3.up) * away;
        }

        private Vector3 Wanted(Vector3 head)
        {
            Vector3 away = clock < laneUntil ? Vector3.RotateTowards(Flat(head - trunk).normalized, lane, 0.7f, 0f) : corner;
            return Vector3.ClampMagnitude((Flat(trunk - head) + away * (Gap * body.scale)) * 5f, 2.5f * body.scale);
        }

        // The speed that keeps the body close to the trunk and on the clear side of it
        private Vector3 Pull(Vector3 normal)
        {
            float scale = body.scale;
            Vector3 launch = Wanted(body.head);
            launch += Vector3.up * ((clock < laneUntil ? 0.75f : 1f) * strength * scale);
            float outward = Vector3.Dot(launch, normal);
            float least = Mathf.Min(0.15f * scale, Vector3.Dot(body.velocity, normal));
            return outward < least ? launch + normal * (least - outward) : launch;
        }

        // ---- moving ----

        private Vector3 Ahead(float time) => grounded && body.velocity.y < 0.5f * body.scale ? body.head : body.head + body.velocity * (time + body.ahead) + body.gravity * (time * time * 0.5f);

        private void Fly()
        {
            float scale = body.scale, left = arriveAt - clock;
            if (next.found)
            {
                // The flight is never quite the planned one, so the hand lands when the body passes the hold best
                float most = float.MaxValue, when = left;
                for (int i = -3; i <= 4; i++)
                {
                    float time = left + i * 0.04f;
                    if (time < 0f && i != 0 || time > 0f && left < 0.05f && i > 0)
                        continue;
                    Vector3 head = Ahead(Mathf.Max(time, 0f));
                    float miss = (head - next.arrive).magnitude / scale + Mathf.Abs(i) * 0.02f;
                    if (miss < most && Comfortable(head, next.hold.point, next.left, Reach + 0.08f, 0.45f) && Vector3.Dot(head - next.hold.point, next.hold.normal) > 0.08f * scale)
                        (most, when) = (miss, time);
                }
                late = most < float.MaxValue ? 0f : late + body.delta;
                arriveAt += Mathf.Clamp(when - left, -body.delta, body.delta);
                left = arriveAt - clock;
                if (late > 0.06f || left < -0.12f)
                    next = default;
            }
            if (!next.found && clock >= thinkAt)
            {
                thinkAt = clock + 0.05f;
                Plan plan = scaling ? Grab() : default;
                if (!plan.found)
                    plan = Catch();
                if (plan.found)
                    Aim(plan);
                left = plan.time;
            }
            bool pull = scaling && Mine();
            if (next.found && !pull)
                Think(Ahead(Mathf.Max(left, 0f)), grounded ? Vector3.zero : body.velocity + body.gravity * Mathf.Max(left, 0f));

            for (int i = 0; i < 2; i++)
            {
                bool mine = next.found && next.left == (i == 0);
                if (mine)
                {
                    Vector3 head = Ahead(Mathf.Max(left, 0f)), contact = next.hold.point + next.hold.normal * (Radius * scale) - head;
                    // The hand comes down onto the hold already moving, a slap is what a push is made of
                    Vector3 swing = Vector3.ClampMagnitude(pull ? Pull(next.hold.normal) : after.found ? after.launch : body.velocity, 5f * scale);
                    swing = Vector3.ProjectOnPlane(swing, next.hold.normal) * (grounded ? 0.3f : 0.7f);
                    if (left > 0.12f)
                        Guide(i, contact + next.hold.normal * (0.12f * scale) + swing * 0.035f, -swing * 0.3f, left - 0.07f);
                    else
                    {
                        Vector3 ready = contact + next.hold.normal * (0.055f * scale);
                        Guide(i, ready, -swing, Mathf.Max(left, body.delta));
                        if (left <= body.delta * 1.5f && (left < -0.08f || (hands[i].at - ready).magnitude < 0.09f * scale))
                            Strike();
                    }
                }
                else
                {
                    float side = i == 0 ? -1f : 1f, fall = Mathf.Clamp(-body.velocity.y / scale * 0.035f, -0.12f, 0.22f);
                    Vector3 idle = facing * new Vector3(side * 0.16f, -0.16f + fall, 0.3f) * scale + Shoulder(i == 0);
                    Guide(i, idle, Vector3.zero, 0.3f);
                }
            }
        }

        private bool Mine() => next.found && Mathf.Abs(next.hold.normal.y) < 0.5f && Flat(next.hold.point - trunk).sqrMagnitude < TrunkSize * TrunkSize * body.scale * body.scale;

        // The speed the body keeps when a hand takes hold
        private Vector3 Start(Vector3 normal)
        {
            Vector3 speed = Vector3.ClampMagnitude(body.velocity, 4.5f * body.scale);
            float into = Vector3.Dot(speed, normal), least = 0.35f * body.scale;
            return into < least ? speed + normal * (least - into) : speed;
        }

        private void Strike()
        {
            Vector3 normal = next.hold.normal;
            pulling = scaling && Mine();
            strength = Mathf.Lerp(4.3f, 5.2f, Roll()) * Mathf.Min(1f, body.maxSpeed / (6.5f * body.scale));
            for (int i = 0; i < 3 && !after.found && !pulling; i++)
                Think(body.head, body.velocity);
            if (pulling)
                after = default;
            else if (!after.found)
            {
                // Nothing in reach, a hop buys time to look again
                Vector3 hop = flat * (2.2f - climb * (grounded ? 0f : 1.7f)) + Vector3.up * (grounded ? 3.2f : 4.4f);
                hop = (hop + normal * (0.4f - Mathf.Min(0f, Vector3.Dot(hop, normal)))) * body.scale;
                after = new Plan { launch = hop, time = 0f };
            }
            pushing = true;
            held = torn = false;
            since = untouched = travelled = 0f;
            int main = next.left ? 0 : 1, other = 1 - main;
            push = Start(normal);
            Vector3 way = (pulling ? Pull(normal) : after.launch).normalized;
            push = Vector3.Lerp(push, way * Mathf.Max(0f, -Vector3.Dot(hands[main].speed, way)), 0.6f);
            push = Vector3.ProjectOnPlane(push, normal) + normal * Vector3.Dot(pulling ? body.velocity : push, normal);
            gripping[main] = true;
            Vector3 hand = body.head + hands[main].at;
            grip[main] = hand - normal * (Vector3.Dot(hand - next.hold.point, normal) - Radius * body.scale);
            gripping[other] = false;
            recent[nextRecent] = next.hold.point;
            nextRecent = (nextRecent + 1) % RecentCount;
            lastLeft = next.left;
        }

        private void Push()
        {
            float delta = body.delta, scale = body.scale;
            Vector3 normal = next.hold.normal;
            since += delta;
            bool touching = gripping[0] && body.leftTouching || gripping[1] && body.rightTouching;
            untouched = touching ? 0f : untouched + delta;

            Vector3 launch = pulling ? Pull(normal) : after.launch;
            int main = next.left ? 0 : 1;
            float rest = Mathf.Min(Mathf.Max(0f, Stroke * scale - travelled), Room(hands[main].at - Shoulder(next.left), launch.normalized));
            if (after.found)
            {
                Vector3 from = body.head + launch.normalized * (rest * 0.7f);
                launch = (after.arrive - from) / after.time - body.gravity * (after.time * 0.5f);
                launch = Vector3.ClampMagnitude(launch, Mathf.Min(body.maxSpeed, 7f * scale));
                float outward = Vector3.Dot(launch, normal), least = launch.magnitude * 0.07f;
                if (outward < least)
                    launch += normal * (least - outward);
            }
            float speed = launch.magnitude;
            bool fast = held && pulling ? body.velocity.y >= 0.94f * launch.y : held && Vector3.Dot(body.velocity, launch) >= 0.985f * speed * speed && (body.velocity - launch).magnitude < 0.25f * speed + 0.3f * scale;

            Vector3 goal = launch * (1.25f / Mathf.Max(body.multiplier, 0.5f));
            goal = Vector3.ClampMagnitude(goal, HandSpeed * scale);
            float force = Mathf.Clamp(goal.sqrMagnitude / Mathf.Max(0.9f * rest, 0.01f * scale), SlowPush * scale, FastPush * scale);
            if (held)
                push = Vector3.MoveTowards(push, goal, force * delta);
            else if (touching)
                held = true;
            travelled += push.magnitude * delta;

            bool stretched = true;
            for (int i = 0; i < 2; i++)
            {
                if (!gripping[i])
                {
                    float side = i == 0 ? -1f : 1f;
                    Vector3 idle = facing * new Vector3(side * 0.14f, -0.05f, 0.32f) * scale + Shoulder(i == 0);
                    Guide(i, idle, Vector3.zero, 0.28f);
                    continue;
                }
                Vector3 hand = i == 0 ? body.left : body.right, before = hand - hands[i].at;
                bool on = i == 0 ? body.leftTouching : body.rightTouching;
                if (on)
                    grip[i] = hand;
                Casts++;
                if (Physics.SphereCast(hand + normal * (0.1f * scale), (Radius - 0.002f) * scale, -normal, out RaycastHit face, 0.25f * scale, mask, QueryTriggerInteraction.Ignore))
                    next.hold.normal = normal = face.normal;
                Vector3 from = on ? grip[i] : held ? hand : next.hold.point + normal * (Radius * scale);
                Vector3 at = from - before - (on ? push : body.velocity) * delta;
                at -= normal * Mathf.Max(0f, Vector3.Dot(body.head + at - from, normal) + 0.0012f * scale);
                // A shove into the surface would throw the body off it, so the hand goes exactly as deep as it has to
                Casts++;
                if (Physics.SphereCast(body.head + at + normal * (0.15f * scale), Radius * scale, -normal, out face, 0.4f * scale, mask, QueryTriggerInteraction.Ignore))
                    at -= normal * Mathf.Max(0f, face.distance - 0.1488f * scale);
                if ((at - Shoulder(i == 0)).magnitude < Longest * scale)
                    stretched = false;
                hands[i].speed = Vector3.ClampMagnitude((at - hands[i].at) / delta, HandSpeed * scale);
                hands[i].at += Vector3.ClampMagnitude(at - hands[i].at, HandSpeed * scale * delta);
            }

            if (!torn && !fast && !stretched && since < 0.45f && untouched < (held ? 0.08f : 0.16f))
                return;
            pushing = false;
            for (int i = 0; i < 2; i++)
                if (gripping[i])
                {
                    gripping[i] = false;
                    hands[i].speed = Vector3.ProjectOnPlane(hands[i].speed, normal) * 0.7f + normal * (1.2f * scale);
                    hands[i].at += normal * (0.012f * scale);
                }
            if (after.found)
                Aim(after);
            else
                next = default;
            thinkAt = clock + (pulling ? 0.03f : 0.12f);
        }

        // Gets a hand somewhere at a set time the way an arm does it, with even acceleration and no jumps
        private void Guide(int i, Vector3 to, Vector3 arriving, float time)
        {
            float delta = body.delta, scale = body.scale;
            if (caught[i] > 0f && !(next.found && next.left == (i == 0) && arriveAt - clock < 0.1f))
                (to, arriving, time) = (facing * new Vector3(i == 0 ? -0.05f : 0.05f, -0.1f, 0.15f) * scale + Shoulder(i == 0), Vector3.zero, 0.15f);
            else if (!(next.found && next.left == (i == 0) && arriveAt - clock < 0.13f))
            {
                // A hand about to be dragged into something is tucked in early, like you would
                Vector3 drift = body.velocity * 0.16f;
                float far = drift.magnitude;
                Casts++;
                if (far > 0.05f * scale && Physics.SphereCast(body.head + hands[i].at - drift * 0.1f, 0.05f * scale, drift / far, out _, far * 1.1f, mask, QueryTriggerInteraction.Ignore))
                    (to, arriving, time) = (facing * new Vector3(i == 0 ? 0.04f : -0.04f, -0.12f, 0.16f) * scale + Shoulder(i == 0), Vector3.zero, 0.13f);
            }
            ref Hand hand = ref hands[i];
            time = Mathf.Max(time, delta);
            Vector3 force = ((to - hand.at) * 6f - (hand.speed * 2f + arriving) * (2f * time)) / (time * time);
            if (time <= delta * 1.01f)
                force = ((to - hand.at) / delta - hand.speed) / delta;
            hand.speed += Vector3.ClampMagnitude(force, HandAcceleration * scale) * delta;
            hand.speed = Vector3.ClampMagnitude(hand.speed, HandSpeed * scale);
            Vector3 at = hand.at + hand.speed * delta, shoulder = Shoulder(i == 0), arm = at - shoulder;
            if (arm.magnitude > (Reach + 0.05f) * scale)
                at = shoulder + arm.normalized * ((Reach + 0.05f) * scale);

            // Hands stay on this side of everything until they mean to touch it
            Keep(ref hand, ref at, body.head + shoulder * 0.6f, false);
            Keep(ref hand, ref at, i == 0 ? body.left : body.right, true);
            at = hand.at + Vector3.ClampMagnitude(at - hand.at, HandSpeed * scale * delta);
            hand.at = at;
        }

        private void Keep(ref Hand hand, ref Vector3 at, Vector3 from, bool slide)
        {
            float skin = 0.05f * body.scale;
            for (int i = 0; i < (slide ? 2 : 1); i++)
            {
                Vector3 way = body.head + at - from;
                float far = way.magnitude;
                if (far < 0.001f)
                    return;
                Casts++;
                if (!Physics.SphereCast(from, skin, way / far, out RaycastHit hit, far, mask, QueryTriggerInteraction.Ignore))
                    return;
                Vector3 stop = way / far * Mathf.Max(0f, hit.distance - 0.005f * body.scale);
                from += stop;
                at = from - body.head;
                if (slide && i == 0)
                    at += Vector3.ProjectOnPlane(way - stop, hit.normal);
                float into = Vector3.Dot(hand.speed + body.velocity, hit.normal);
                if (into < 0f)
                    hand.speed -= hit.normal * into;
            }
        }

        private void Turn(int i)
        {
            bool left = i == 0, mine = gripping[i] && pushing || next.found && next.left == left && arriveAt - clock < 0.3f;
            Vector3 palm, fingers;
            if (mine)
            {
                palm = -next.hold.normal;
                Vector3 arm = (hands[i].at - Shoulder(left)).normalized;
                fingers = Vector3.ProjectOnPlane(arm * 0.6f + facing * Vector3.forward * 0.5f + Vector3.up * 0.5f, palm);
            }
            else
            {
                palm = facing * new Vector3(left ? 0.75f : -0.75f, -0.65f, 0f);
                fingers = Vector3.ProjectOnPlane(facing * new Vector3(0f, -0.25f, 1f), palm);
            }
            if (fingers.sqrMagnitude < 0.0001f)
                return;
            Vector3 side = left ? palm : -palm;
            Quaternion follower = Quaternion.LookRotation(fingers, Vector3.Cross(fingers, side));
            hands[i].turn = Quaternion.Slerp(hands[i].turn, follower * grasp, 1f - Mathf.Exp(-11f * body.delta));
        }

        private static Vector3 Flat(Vector3 value) => new Vector3(value.x, 0f, value.z);

        private static Quaternion Yaw(Quaternion view)
        {
            Vector3 way = Flat(view * Vector3.forward);
            if (way.sqrMagnitude < 0.01f)
                way = Flat(view * ((view * Vector3.forward).y > 0f ? Vector3.down : Vector3.up));
            return Quaternion.LookRotation(way.sqrMagnitude < 0.0001f ? Vector3.forward : way);
        }

        private float Roll()
        {
            random ^= random << 13;
            random ^= random >> 17;
            random ^= random << 5;
            return (random & 0xFFFFFF) / 16777216f;
        }
    }
}
