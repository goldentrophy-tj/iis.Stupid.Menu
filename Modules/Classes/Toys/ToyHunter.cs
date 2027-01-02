/*
 * ii's Stupid Menu  Modules/Classes/Toys/ToyHunter.cs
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

using iiMenu.Modules.Classes.Training;
using iiMenu.Libraries.Audio;
using System.Collections.Generic;
using UnityEngine;

namespace iiMenu.Modules.Classes.Toys
{
    /// <summary>Where the player has been. The player fit through all of it, so it is a path that always works.</summary>
    public sealed class ToyTrail
    {
        private const int Size = 240;
        private const float Spacing = 0.8f;
        private readonly Vector3[] points = new Vector3[Size];
        private readonly bool[] onGround = new bool[Size];
        private float nextCheck;

        /// <summary>Counts up forever. Point i is still remembered while i is at least Oldest.</summary>
        public int Count { get; private set; }
        public int Oldest => Mathf.Max(0, Count - Size);
        public Vector3 Get(int index) => points[index % Size];
        public bool Ground(int index) => onGround[index % Size];

        public void Clear()
        {
            Count = 0;
            nextCheck = 0f;
        }

        public void Record(Vector3 head)
        {
            if (Time.time < nextCheck)
                return;
            nextCheck = Time.time + 0.08f;

            bool ground = Physics.Raycast(head, Vector3.down, out RaycastHit floor, 1.8f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore);
            Vector3 point = ground ? floor.point : head + Vector3.down * 0.4f;
            if (Count > 0)
            {
                float moved = (Get(Count - 1) - point).sqrMagnitude;
                if (moved < Spacing * Spacing)
                    return;
                if (moved > 900f)
                    Count = 0;
                else if (!ground && !Physics.CheckSphere(head + Vector3.down * 0.3f, 1f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                    return;
            }

            points[Count % Size] = point;
            onGround[Count % Size] = ground;
            Count++;
        }
    }

    /// <summary>Someone the monsters can go after: you, or a friend in the room who also has the toys.</summary>
    public sealed class ToyPrey
    {
        private const float Reach = 70f;
        public static readonly ToyPrey Local = new ToyPrey(null);
        public static readonly List<ToyPrey> All = new List<ToyPrey> { Local };

        public readonly ToyTrail Trail = new ToyTrail();
        private readonly VRRig rig;
        private Vector3 last, velocity;
        private float safeUntil;

        public ToyPrey(VRRig rig) => this.rig = rig;

        private bool Mine => this == Local;
        public bool Reachable => Mine || rig != null && rig.gameObject.activeInHierarchy && (Head - ToyPlayer.Head).sqrMagnitude < Reach * Reach;
        public Vector3 Head => Mine ? ToyPlayer.Head : rig != null ? rig.headMesh.transform.position : last;
        public Vector3 Forward => Mine ? ToyPlayer.Forward : Look;
        public Vector3 Eye => Mine ? ToyPlayer.Camera.position : Head;
        public Vector3 Look => Mine ? ToyPlayer.Camera.forward : rig != null ? rig.headMesh.transform.forward : Vector3.forward;
        public Vector3 Velocity => Mine ? ToyPlayer.Velocity : velocity;
        public bool Safe => Time.time < safeUntil;

        public void KeepSafe(float seconds) => safeUntil = Time.time + seconds;

        public void Record(float delta)
        {
            Vector3 head = Head;
            if (!Mine)
            {
                velocity = Vector3.Lerp(velocity, Vector3.ClampMagnitude((head - last) / Mathf.Max(delta, 0.001f), 30f), 0.15f);
                last = head;
            }
            Trail.Record(head);
        }
    }

    /// <summary>Something that hunts the player. It walks, climbs ledges, jumps gaps and falls back to the player's trail, all with a few rays.</summary>
    public abstract class ToyHunter : MonoBehaviour, IToyTarget
    {
        protected enum Mode { Wander, Chase, Search, Rest }

        public const float ClimbHeight = 3.6f, JumpLength = 7.5f;
        private const float StepHeight = 0.55f;
        private static readonly float[] turns = { 0f, 28f, -28f, 58f, -58f, 95f, -95f, 150f };
        private static int raysLeft;

        protected float speed = 6f, radius = 0.35f, height = 1.6f, health = 100f, catchReach = 0.95f, keepRange = 60f;
        protected bool followsScent = true;
        protected Mode mode = Mode.Wander;
        protected Vector3 velocity;
        protected float stunnedUntil, speedScale = 1f;
        protected bool frozen;
        protected ToyPrey prey = ToyPrey.Local;
        private float nextPrey;

        public float Facing { get; private set; }
        public float Flank;
        public Vector3 Position { get; protected set; }
        public Vector3 Center => Position + Vector3.up * (height * 0.55f);
        protected Vector3 Eye => Position + Vector3.up * (height * 0.85f);
        protected bool Grounded { get; private set; }
        public bool SeesPlayer { get; private set; }
        public bool Airborne => arcTime >= 0f;

        private Vector3 heading, goal, lastSeen, lastSeenVelocity, wanderPoint, arcFrom, arcTo, checkPosition;
        private float fall, arcTime = -1f, arcLength, arcHeight, nextThink, lastSeenAt = -99f, checkAt, sideUntil, sideTurn, waitUntil, nextPounce;
        private int trailIndex = -1, scentEnd, stuck, searched, detours;
        private float closest = 999f, closestAt;
        private bool wantsToMove;

        public int Relocations { get; private set; }

        public static void Budget(int rays) => raysLeft = rays;
        public static int RaysLeft => raysLeft;

        protected static bool Ray(Vector3 from, Vector3 way, out RaycastHit hit, float length)
        {
            raysLeft--;
            return Physics.Raycast(from, way, out hit, length, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore);
        }

        protected static bool Blocked(Vector3 from, Vector3 to)
        {
            raysLeft--;
            return Physics.Linecast(from, to, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore);
        }

        protected static bool Ball(Vector3 from, float radius, Vector3 way, out RaycastHit hit, float length)
        {
            raysLeft--;
            return Physics.SphereCast(from, radius, way, out hit, length, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore);
        }

        public void Place(Vector3 position)
        {
            Position = checkPosition = position;
            transform.position = position;
            velocity = Vector3.zero;
            fall = 0f;
            arcTime = -1f;
            trailIndex = -1;
            stuck = detours = 0;
            sideUntil = 0f;
            closest = 999f;
            closestAt = Time.time;
        }

        #region Finding places

        /// <summary>A spot on the ground some way off that the player is not looking at.</summary>
        public static bool FindSpot(float least, float most, float height, float radius, out Vector3 spot, bool hidden = true, ToyPrey prey = null)
        {
            prey = prey ?? ToyPrey.Local;
            Vector3 head = prey.Head;
            for (int attempt = 0; attempt < 14; attempt++)
            {
                spot = Vector3.zero;
                if (prey.Trail.Count > prey.Trail.Oldest + 6 && attempt < 7)
                {
                    int index = Random.Range(prey.Trail.Oldest, prey.Trail.Count);
                    if (!prey.Trail.Ground(index))
                        continue;
                    spot = prey.Trail.Get(index);
                    float away = Vector3.Distance(spot, head);
                    if (away < least || away > most * 1.6f)
                        continue;
                }
                else
                {
                    Vector3 way = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
                    float length = Random.Range(least, most);
                    if (Ray(head, way, out RaycastHit wall, length))
                    {
                        if (wall.distance < Mathf.Min(least, 4f))
                            continue;
                        length = wall.distance - radius - 0.2f;
                    }
                    if (!Ray(head + way * length, Vector3.down, out RaycastHit floor, 25f) || floor.normal.y < 0.6f)
                        continue;
                    spot = floor.point;
                }

                raysLeft--;
                if (Physics.CheckCapsule(spot + Vector3.up * (radius + 0.15f), spot + Vector3.up * Mathf.Max(radius + 0.2f, height - radius), radius * 0.9f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                    continue;
                if (hidden && attempt < 11 && Vector3.Dot(prey.Forward, (spot - head).normalized) > 0.35f && !Blocked(spot + Vector3.up * height * 0.8f, head))
                    continue;
                return true;
            }
            spot = head;
            return false;
        }

        protected void Relocate(float least = 9f, float most = 20f)
        {
            if (!FindSpot(least, most, height, radius, out Vector3 spot, true, prey))
                return;
            Relocations++;
            Place(spot);
        }

        /// <summary>True when anyone it could hunt has a clear view of it.</summary>
        protected bool Watched(float angle = 52f)
        {
            foreach (ToyPrey viewer in ToyPrey.All)
            {
                Vector3 eye = viewer.Eye, way = Center - eye;
                if (viewer.Reachable && Vector3.Angle(viewer.Look, way) <= angle && (!Blocked(eye, Center) || !Blocked(eye, Eye)))
                    return true;
            }
            return false;
        }

        // Stays on whoever it is after until someone else is clearly closer
        protected void PickPrey()
        {
            if (Time.time < nextPrey)
                return;
            nextPrey = Time.time + 1f;

            ToyPrey best = ToyPrey.Local;
            float bestScore = float.MaxValue;
            foreach (ToyPrey one in ToyPrey.All)
            {
                if (!one.Reachable)
                    continue;
                float score = Vector3.Distance(one.Head, Position) * (one == prey ? 0.7f : 1f) + (one.Safe ? 40f : 0f);
                if (score >= bestScore)
                    continue;
                best = one;
                bestScore = score;
            }
            if (best == prey)
                return;
            prey = best;
            trailIndex = -1;
            searched = detours = 0;
            scentEnd = prey.Trail.Count;
            lastSeen = prey.Head;
            closest = 999f;
            closestAt = Time.time;
        }

        #endregion

        #region Thinking

        public virtual void Think()
        {
            if (Time.time < nextThink || raysLeft <= 0)
                return;
            nextThink = Time.time + 0.18f;
            PickPrey();

            Vector3 head = prey.Head, toPlayer = head - Eye;
            float distance = toPlayer.magnitude;
            SeesPlayer = distance < keepRange && !Blocked(Eye, head);

            if (Position.y < head.y - 40f || distance > keepRange * 1.6f)
            {
                Relocate();
                return;
            }

            if (prey.Safe)
                mode = Mode.Rest;
            else if (SeesPlayer)
            {
                mode = Mode.Chase;
                lastSeen = head;
                lastSeenVelocity = prey.Velocity;
                lastSeenAt = Time.time;
                scentEnd = prey.Trail.Count;
                searched = 0;
            }
            else if (mode == Mode.Rest)
                mode = Mode.Wander;
            else if (mode == Mode.Chase)
                mode = Mode.Search;

            if (followsScent && !SeesPlayer && mode != Mode.Rest)
            {
                mode = Mode.Search;
                scentEnd = prey.Trail.Count;
            }

            if (Airborne)
                return;

            wantsToMove = PickGoal(head);
            clinging = false;
            if (Airborne)
                return;
            if (wantsToMove && Grounded)
                Steer(head);
            else if (!wantsToMove)
                heading = Vector3.zero;

            CheckProgress();
        }

        private bool PickGoal(Vector3 head)
        {
            if (mode == Mode.Rest)
            {
                Vector3 away = Vector3.ProjectOnPlane(Position - head, Vector3.up);
                goal = Position + (away.magnitude < 0.1f ? Vector3.forward : away.normalized) * 4f;
                return away.magnitude < 9f;
            }

            if (mode == Mode.Chase)
            {
                Vector3 flat = Vector3.ProjectOnPlane(head - Position, Vector3.up);
                float lead = Mathf.Clamp(flat.magnitude / Mathf.Max(speed, 1f), 0f, 1.4f);
                Vector3 run = Vector3.ProjectOnPlane(lastSeenVelocity, Vector3.up);
                Vector3 ahead = head + run * lead;
                if (Flank != 0f && flat.magnitude > 4f)
                    ahead += Vector3.Cross(Vector3.up, run.magnitude > 1.5f ? run.normalized : flat.normalized) * (Flank * Mathf.Min(flat.magnitude * 0.4f, 5f));
                goal = flat.magnitude > 2.5f && !Blocked(head, ahead) ? ahead : head;

                bool above = head.y - Position.y > height + 0.9f;
                if (!above)
                {
                    trailIndex = -1;
                    return true;
                }
                if (!Pounce(head))
                    FollowTrail(prey.Trail.Count);
                return true;
            }

            if (mode == Mode.Search)
            {
                if (FollowTrail(Mathf.Min(scentEnd + 2, prey.Trail.Count)))
                    return true;
                if (followsScent)
                {
                    goal = head;
                    return true;
                }
                Vector3 flat = Vector3.ProjectOnPlane(lastSeen - Position, Vector3.up);
                if (flat.magnitude > 1.2f && searched == 0 && Time.time - lastSeenAt < 12f)
                {
                    goal = lastSeen;
                    return true;
                }
                if (searched == 0 || Vector3.ProjectOnPlane(wanderPoint - Position, Vector3.up).magnitude < 1f || Time.time > waitUntil + 5f)
                {
                    if (searched++ > 0 && Time.time < waitUntil)
                        return false;
                    waitUntil = Time.time + 1.2f;
                    wanderPoint = lastSeen + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(2.5f, 6f);
                }
                if (searched > 5)
                    mode = Mode.Wander;
                goal = wanderPoint;
                return true;
            }

            if (Vector3.ProjectOnPlane(wanderPoint - Position, Vector3.up).magnitude < 1.2f || Time.time > waitUntil)
            {
                waitUntil = Time.time + Random.Range(4f, 7f);
                Vector3 drift = Vector3.ProjectOnPlane(head - Position, Vector3.up);
                wanderPoint = Position + Quaternion.Euler(0f, Random.Range(-110f, 110f), 0f) * (drift.magnitude > 0.1f ? drift.normalized : Vector3.forward) * Random.Range(4f, 9f);
            }
            goal = wanderPoint;
            return true;
        }

        private bool FollowTrail(int end)
        {
            int oldest = prey.Trail.Oldest;
            if (end - oldest < 2)
                return false;

            if (trailIndex < oldest || trailIndex >= end)
            {
                trailIndex = -1;
                float best = 14f;
                for (int i = end - 1; i >= oldest; i--)
                {
                    float away = Vector3.Distance(prey.Trail.Get(i), Position);
                    if (away >= best || away > 2f && (raysLeft < 4 || Blocked(Eye, prey.Trail.Get(i) + Vector3.up * 0.5f)))
                        continue;
                    best = away * 0.7f;
                    trailIndex = i;
                    if (away < 2f)
                        break;
                }
                if (trailIndex < 0)
                    return false;
            }

            while (trailIndex < end - 1 && Vector3.Distance(prey.Trail.Get(trailIndex), Position) < 0.9f)
                trailIndex++;

            Vector3 node = prey.Trail.Get(trailIndex);
            if (trailIndex >= end - 1 && Vector3.Distance(node, Position) < 0.9f)
            {
                trailIndex = -1;
                return false;
            }

            for (int skip = 4; skip > 0; skip--)
            {
                int ahead = trailIndex + skip;
                if (ahead >= end || !prey.Trail.Ground(ahead) || Mathf.Abs(prey.Trail.Get(ahead).y - Position.y) > StepHeight)
                    continue;
                if (Blocked(Position + Vector3.up * 0.7f, prey.Trail.Get(ahead) + Vector3.up * 0.7f))
                    continue;
                trailIndex = ahead;
                node = prey.Trail.Get(ahead);
                break;
            }

            goal = node;
            Vector3 way = node - Position;
            bool steep = Mathf.Abs(way.y) > StepHeight || !prey.Trail.Ground(trailIndex);
            if (steep && way.magnitude < 9f && !Airborne)
            {
                Leap(node, 0.3f, Mathf.Max(way.magnitude / Mathf.Max(speed, 3f), 0.18f));
                clings = !prey.Trail.Ground(trailIndex);
                trailIndex++;
            }
            return true;
        }

        private bool Pounce(Vector3 head)
        {
            float up = head.y - Position.y, flat = Vector3.ProjectOnPlane(head - Position, Vector3.up).magnitude;
            if (up > 6f || flat > 4f || Time.time < nextPounce)
                return false;
            Vector3 land = head + Vector3.down * (height * 0.5f);
            if (Blocked(Center, head))
                return false;
            nextPounce = Time.time + 2.5f;
            Leap(land, 0.5f, 0.35f + up * 0.09f);
            return true;
        }

        private void Steer(Vector3 head)
        {
            Vector3 want = Vector3.ProjectOnPlane(goal - Position, Vector3.up);
            if (want.magnitude < 0.25f)
            {
                heading = Vector3.zero;
                return;
            }
            float distance = want.magnitude;
            want /= distance;
            if (Time.time < sideUntil)
                want = Quaternion.Euler(0f, sideTurn, 0f) * want;

            float look = Mathf.Min(Mathf.Clamp(speed * 0.45f, 1.6f, 3.5f), Mathf.Max(distance, 1f));
            Vector3 best = Vector3.zero;
            float bestScore = 0f;
            Vector3 middle = Position + Vector3.up * (StepHeight + radius * 0.9f);
            for (int i = 0; i < turns.Length && (raysLeft > 0 || i == 0); i++)
            {
                Vector3 way = Quaternion.Euler(0f, turns[i], 0f) * want;
                float free = Ball(middle, radius * 0.85f, way, out RaycastHit wall, look) && wall.normal.y < 0.6f ? wall.distance : look;
                if (i == 0 && free < look && free < 1.6f && TryClimb(way, wall))
                    return;

                float score = free / look * (1.15f - Mathf.Abs(turns[i]) / 190f) + (heading != Vector3.zero ? 0.18f * Vector3.Dot(heading, way) : 0f);
                if (free < radius + 0.15f)
                    score *= 0.2f;
                if (score <= bestScore)
                    continue;

                float probe = Mathf.Min(free, 0.6f + speed * speedScale * 0.18f), rise = StepHeight + 0.2f + probe * 0.6f;
                if (goal.y > Position.y - 1.2f && !Ray(Position + way * probe + Vector3.up * rise, Vector3.down, out _, rise + 1.2f + probe * 0.6f))
                {
                    if (i < 3 && TryGap(way))
                        return;
                    score *= 0.15f;
                    if (score <= bestScore)
                        continue;
                }

                best = way;
                bestScore = score;
                if (i == 0 && free >= look * 0.98f && score > 0.9f)
                    break;
            }
            heading = best;
        }

        private bool TryClimb(Vector3 way, RaycastHit wall)
        {
            if (goal.y < Position.y - 1.5f && !SeesPlayer)
                return false;
            float reach = wall.distance + radius + 0.45f;
            float roof = Ray(Position + Vector3.up * 0.5f, Vector3.up, out RaycastHit ceiling, ClimbHeight + height) ? ceiling.point.y - height : Position.y + ClimbHeight;
            if (roof < Position.y + StepHeight)
                return false;
            float top = Mathf.Min(Position.y + ClimbHeight, roof);
            Vector3 over = new Vector3(Position.x, top + 0.15f, Position.z);
            if (Ray(over, way, out _, reach))
                return false;
            if (!Ray(over + way * reach, Vector3.down, out RaycastHit ledge, top - Position.y + 0.3f) || ledge.normal.y < 0.6f || ledge.point.y < Position.y + 0.3f)
                return false;
            float up = ledge.point.y - Position.y;
            Leap(ledge.point, 0.25f, 0.25f + up * 0.16f, true);
            return true;
        }

        private bool TryGap(Vector3 way)
        {
            for (float length = 2.5f; length <= JumpLength; length += 1.2f)
            {
                if (!Ray(Position + way * length + Vector3.up * 1.6f, Vector3.down, out RaycastHit land, 3.4f) || land.normal.y < 0.6f)
                    continue;
                if (Blocked(Position + Vector3.up * 1.4f, land.point + Vector3.up * 1.4f))
                    return false;
                Leap(land.point, 0.8f, length / Mathf.Max(speed, 6f));
                return true;
            }
            return false;
        }

        private bool climbing, clings, clinging;

        protected void Leap(Vector3 to, float arc, float seconds, bool climb = false)
        {
            arcFrom = Position;
            arcTo = to;
            arcHeight = arc;
            arcLength = Mathf.Max(seconds, 0.12f);
            arcTime = 0f;
            climbing = climb;
            clings = false;
            Vector3 flat = Vector3.ProjectOnPlane(to - Position, Vector3.up);
            if (flat.sqrMagnitude > 0.01f)
                heading = flat.normalized;
        }

        // Walking back and forth in front of a wall is not being stuck, but it does not get any closer either
        private void CheckApproach()
        {
            float away = Vector3.Distance(Position, prey.Head);
            bool hunting = mode == Mode.Chase || mode == Mode.Search && followsScent;
            if (!hunting || frozen || Time.time < stunnedUntil || away < closest - 1f || away < 3f || trailIndex >= 0 || away > closest + 8f)
            {
                closest = away;
                closestAt = Time.time;
                detours = 0;
                return;
            }

            if (Time.time < closestAt + 2.5f + detours * 1.7f)
                return;

            Vector3 head = prey.Head;
            float up = head.y + 0.5f - Position.y;
            if (up > ClimbHeight && up < 25f && Vector3.ProjectOnPlane(head - Position, Vector3.up).magnitude < 9f)
            {
                Vector3 apex = Position + Vector3.up * up;
                if (!Blocked(Center, apex) && !Blocked(apex, head))
                {
                    closestAt = Time.time;
                    Leap(head + Vector3.down * (height * 0.5f), 0f, 0.5f + up * 0.13f, true);
                    return;
                }
            }

            if (++detours <= 3)
            {
                sideTurn = detours == 1 ? (Random.value < 0.5f ? 95f : -95f) : -sideTurn;
                sideUntil = Time.time + 1f + detours * 0.6f;
                return;
            }

            detours = 0;
            closest = away;
            closestAt = Time.time;
            if (SeesPlayer && away < 16f)
                Leap(head + Vector3.down * (height * 0.5f), 1.2f, 0.5f + away * 0.07f);
            else if (!Watched())
                Relocate(7f, 16f);
        }

        private void CheckProgress()
        {
            CheckApproach();
            if (Time.time < checkAt)
                return;
            checkAt = Time.time + 1.4f;
            float moved = Vector3.Distance(Position, checkPosition);
            checkPosition = Position;
            bool close = Vector3.Distance(Position, prey.Head) < 2.5f && SeesPlayer;
            if (!wantsToMove || frozen || close || Time.time < stunnedUntil || moved > Mathf.Min(1.1f, speed * speedScale * 0.3f))
            {
                stuck = 0;
                return;
            }

            stuck++;
            sideTurn = stuck % 2 == 0 ? 80f : -80f;
            sideUntil = Time.time + 0.9f;
            trailIndex = -1;
            if (stuck < 4)
                return;
            stuck = 0;
            if (!Watched())
                Relocate(7f, 16f);
            else if (prey.Trail.Count > prey.Trail.Oldest)
                Leap(prey.Trail.Get(prey.Trail.Count - 1), 1.5f, 1f);
        }

        #endregion

        #region Moving

        public virtual void Move(float delta)
        {
            if (Airborne)
            {
                arcTime += delta;
                float t = Mathf.Clamp01(arcTime / arcLength);
                Vector3 next;
                if (climbing)
                {
                    // Up the wall first, then over the edge
                    float rise = Mathf.Clamp01(t * 1.5f), across = Mathf.Clamp01((t - 0.55f) / 0.45f);
                    next = Vector3.Lerp(new Vector3(arcFrom.x, 0f, arcFrom.z), new Vector3(arcTo.x, 0f, arcTo.z), across);
                    next.y = Mathf.Lerp(arcFrom.y, arcTo.y + 0.1f, rise);
                }
                else
                    next = Vector3.Lerp(arcFrom, arcTo, t) + Vector3.up * (arcHeight * 4f * t * (1f - t));
                Position = next;
                if (t >= 1f)
                {
                    arcTime = -1f;
                    Position = arcTo;
                    fall = 0f;
                    clinging = clings;
                    nextThink = 0f;
                }
                Face(heading, delta);
                transform.position = Position;
                return;
            }

            bool stunned = Time.time < stunnedUntil;
            Vector3 target = stunned || frozen ? Vector3.zero : heading * (speed * speedScale);
            velocity = Vector3.MoveTowards(velocity, target, (stunned ? 10f : speed * 5f) * delta);
            if (frozen)
                velocity = Vector3.zero;

            Vector3 step = velocity * delta;
            float length = step.magnitude;
            if (length > 0.0005f)
            {
                Vector3 middle = Position + Vector3.up * (StepHeight + radius * 0.9f);
                Vector3 way = step / length;
                if (Ball(middle, radius * 0.8f, way, out RaycastHit wall, length + 0.06f) && wall.normal.y < 0.6f)
                {
                    Vector3 slide = Vector3.ProjectOnPlane(step, new Vector3(wall.normal.x, 0f, wall.normal.z).normalized);
                    slide.y = 0f;
                    float along = slide.magnitude;
                    step = along > 0.0005f && !Ball(middle, radius * 0.8f, slide / along, out _, along + 0.04f) ? slide : Vector3.zero;
                }
                Position += step;
            }

            if (clinging)
            {
                Grounded = true;
                transform.position = Position;
                return;
            }

            float drop = fall * delta;
            if (Ray(Position + Vector3.up * StepHeight, Vector3.down, out RaycastHit floor, StepHeight + Mathf.Max(0.3f, drop + 0.05f)))
            {
                fall = 0f;
                Grounded = true;
                Vector3 at = Position;
                at.y = Mathf.MoveTowards(at.y, floor.point.y, Mathf.Max(6f, speed * 2f) * delta);
                Position = at;
            }
            else
            {
                Grounded = false;
                fall = Mathf.Min(fall + 14f * delta, 30f);
                Position += Vector3.down * drop;
            }

            Face(heading, delta);
            transform.position = Position;
        }

        protected void Face(Vector3 way, float delta)
        {
            if (frozen || way.sqrMagnitude < 0.01f)
                return;
            Facing = Mathf.MoveTowardsAngle(Facing, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, 420f * delta);
        }

        protected void FacePlayer(float delta) => Face(Vector3.ProjectOnPlane(prey.Head - Position, Vector3.up), delta);

        public void Nudge(Vector3 way)
        {
            if (!Airborne && !frozen)
                velocity += way;
        }

        #endregion

        #region Friends

        // A copy of a friend's hunter. The friend's game runs it, and this one only follows
        public int Owner;
        public ushort Id;
        public float SeenAt { get; private set; }
        public bool Guest => Owner != 0;
        public string Share => Guest ? null : SharedSounds.Monsters;
        public bool Dead { get; private set; }
        private Vector3 sentPosition, sentVelocity;
        private float sentFacing;

        public abstract byte NetKind { get; }
        public virtual int NetName => 0;
        public virtual byte NetSize => 0;
        public virtual byte NetPose { get => 0; set { } }
        public Vector3 NetVelocity => Airborne ? Vector3.zero : velocity;

        public void Receive(Vector3 position, Vector3 way, float facing, byte pose)
        {
            if (SeenAt == 0f)
            {
                Place(position);
                Facing = facing;
            }
            SeenAt = Time.unscaledTime;
            sentPosition = position;
            sentVelocity = way;
            sentFacing = facing;
            NetPose = pose;
        }

        public void Follow(float delta)
        {
            PickPrey();
            Vector3 at = sentPosition + sentVelocity * Mathf.Min(Time.unscaledTime - SeenAt, 0.25f);
            float away = Vector3.Distance(Position, at), blend = 1f - Mathf.Exp(-12f * delta);
            Position = away > 5f || away > 1.5f && sentVelocity.sqrMagnitude < 0.01f ? at : Vector3.Lerp(Position, at, blend);
            Facing = Mathf.LerpAngle(Facing, sentFacing, blend);
            velocity = sentVelocity;
            Grounded = true;
            transform.position = Position;
        }

        protected bool PassOn(ToyHit hit)
        {
            if (!Guest)
                return false;
            if (hit.damage >= 1f)
                ToyWorld.Say(Position + Vector3.up * (height + 0.15f), Mathf.RoundToInt(hit.damage).ToString(), Color.white);
            HitMarks.Hit(hit.point, hit.damage);
            ToyNet.Hit(Owner, false, Id, hit);
            return true;
        }

        public void Vanish()
        {
            ToyWorld.Play("break", Center, 0.8f, 0.7f, share: Share);
            for (int i = 0; i < 8; i++)
                ToyWorld.Puff(Center + Random.insideUnitSphere * radius, Random.insideUnitSphere * 2f, new Color(0.75f, 0.75f, 0.8f, 0.8f), height * 0.5f, 0.7f);
        }

        #endregion

        protected virtual bool CanCatch => true;
        public virtual Texture Portrait => null;
        public virtual Color CatchColor => new Color(0.5f, 0f, 0f, 0.75f);
        public abstract string CatchSound { get; }
        public abstract void Animate(float delta);

        public bool Catches()
        {
            if (!CanCatch || Time.time < stunnedUntil)
                return false;
            Vector3 way = ToyPlayer.Head - Position;
            float up = way.y;
            way.y = 0f;
            return way.magnitude < catchReach + radius && up > -1f && up < height + 0.7f && !Blocked(Center, ToyPlayer.Head);
        }

        public virtual void Hit(ToyHit hit)
        {
            if (PassOn(hit))
                return;
            HitMarks.Hit(hit.point, hit.damage);
            health -= hit.damage;
            Vector3 push = Vector3.ProjectOnPlane(hit.push, Vector3.up);
            velocity = Vector3.ClampMagnitude(velocity + push * 1.2f, 14f);
            if (hit.damage >= 25f || hit.melee)
                stunnedUntil = Mathf.Max(stunnedUntil, Time.time + Mathf.Clamp(hit.damage * 0.012f, 0.25f, 1.2f));
            if (hit.damage >= 1f)
                ToyWorld.Say(Position + Vector3.up * (height + 0.15f), Mathf.RoundToInt(hit.damage).ToString(), Color.white);
            if (health <= 0f)
                Die();
        }

        protected virtual void Die()
        {
            Dead = true;
            Vanish();
            ToyHunters.Remove(this);
        }

        protected virtual void OnDestroy() => ToyHunters.Forget(this);
    }
}
