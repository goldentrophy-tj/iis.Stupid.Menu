/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Mobs/VbThrown.cs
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

using iiMenu.Modules.Classes.Minecraft.Blocks;
using iiMenu.Modules.Classes.Minecraft.Play;
using System;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minecraft.Mobs
{
    /// <summary>Everything a player throws: bobbers, snowballs, eggs, pearls and rockets, and what comes out of the water. The host flies them like arrows. Its health says what it is and its facing whose.</summary>
    internal static class VbThrown
    {
        private const float MostSpeed = 25f;

        /// <summary>It has no boxes of its own, VbGearPlay shows it.</summary>
        internal static readonly VbMobLook Look = new VbMobLook { build = m => m.Bone("thrown", 0f, 0f, 0f), skin = "arrow", plain = new Color32(255, 255, 255, 255), end = VbMobEnd.Pops };

        /// <summary>For drawing it at this place, for when its pose is another one, and for when it is gone.</summary>
        internal static Action<VbMob, Vector3> Show;
        internal static Action<VbMob> Changed, Hidden;
        /// <summary>Where the head of a player is, or null when they are not here.</summary>
        internal static Func<int, Vector3?> Head = actor =>
        {
            foreach (VbTarget one in VbMobs.Targets)
                if (one.actor == actor)
                    return one.head;
            return null;
        };

        internal static VbMob BobberOf(int actor)
        {
            foreach (VbMob mob in VbMobs.All)
                if (mob.Kind == VbMobKind.Thrown && !mob.Dying && !mob.Over && mob.Flown == VbGear.Bobber && mob.Owner == actor)
                    return mob;
            return null;
        }

        /// <summary>Id 1 is a rocket behind someone who glides, and for a rod that the line comes in. With 2 the rod is put away.</summary>
        internal static bool Throw(VbAction action, int actor)
        {
            if (!VbMobs.Fine(action.push) || !VbMobs.Fine(action.point))
                return false;
            if (action.value == VbData.EnderEye)
                return (VbWorld.Creative || !action.stack.Empty) && VbRealm.Of(action.point) == null && VbMobs.Spawn(VbMobKind.EnderEye, action.point) is VbMob eye && eye.Seek(VbEnd.Hold(action.point));
            int what = Array.IndexOf(VbGear.Flying, action.value, 1, VbGear.FirstCatch - 1);
            if (what < 0 || what != VbGear.Bobber && !VbWorld.Creative && action.stack.Empty)
                return false;
            if (what == VbGear.Bobber)
            {
                VbMob old = BobberOf(actor);
                if (action.id == 2)
                {
                    old?.End();
                    return true;
                }
                if (action.id == 1)
                    return old != null && old.Reel();
                old?.End();
            }
            return Spawn(what, actor, action.point, Vector3.ClampMagnitude(action.push, MostSpeed), default, what == VbGear.Rocket && action.id == 1) != null;
        }

        internal static VbMob Spawn(int what, int actor, Vector3 at, Vector3 speed, VbStack carries = default, bool behind = false)
        {
            VbMob mob = VbMobs.Spawn(VbMobKind.Thrown, at, actor * (360f / 65536f));
            mob?.Fling(what, speed, carries, behind);
            return mob;
        }
    }

    public sealed partial class VbMob
    {
        private VbStack carries;
        private VbMob hooked;
        private bool behind, wet, over;
        private int flown, ticks, lasts, lure, trail, nibble;
        private float layAt;

        /// <summary>A number of VbGear.Flying.</summary>
        internal int Flown
        {
            get
            {
                // It has no health any more when it is over
                if (Health > 0f)
                    flown = Mathf.CeilToInt(Health - 0.01f);
                return flown;
            }
        }
        internal int Owner => Mathf.RoundToInt(Mathf.Repeat(Facing, 360f) / 360f * 65536f) & 65535;

        internal void Fling(int what, Vector3 speed, VbStack stack, bool follows)
        {
            Health = what - 0.5f;
            velocity = speed;
            carries = stack;
            behind = follows;
            if (follows)
                Pose = VbMobPose.Windup;
            lasts = VbGear.BurnTime();
        }

        /// <summary>It stays a moment, so that everyone has heard of it before it is over.</summary>
        internal void End() => over = true;
        internal bool Over => over;

        /// <summary>Knocks it back without hurting it, at most once in half a second.</summary>
        internal void Shove(Vector3 push)
        {
            if (push == Vector3.zero || VbMobs.Now < pushUntil)
                return;
            pushUntil = VbMobs.Now + 0.45f;
            Knock(push, Flat(push).magnitude / VbGear.Unit);
        }

        private Vector3 Speed => Flies ? velocity : new Vector3(knock.x, -fall, knock.z);

        private void Knock(Vector3 way, float strength)
        {
            if (strength > 0f && Sort.resists < 1f)
                Send(VbGear.Knock(Speed, grounded && !Flies, way, strength * (1f - Sort.resists)));
        }

        /// <summary>Adds to its speed, like explosions and fishing lines do.</summary>
        internal void Toss(Vector3 speed)
        {
            if (speed != Vector3.zero && Sort.resists < 1f)
                Send(Speed + speed * (1f - Sort.resists));
        }

        private void Send(Vector3 speed)
        {
            if (Flies)
            {
                // Flying looks for walls one cell ahead
                velocity = Vector3.ClampMagnitude(speed, 5f);
                return;
            }
            if (stuckToWall)
                SetPose(VbMobPose.Calm);
            stuckToWall = leaping = false;
            knock = Vector3.ClampMagnitude(Flat(speed), 20f);
            fall = Mathf.Max(-speed.y, -20f);
            flung |= !grounded || fall < 0f;
        }

        /// <summary>Two ticks of Minecraft: gravity and the drag of the air or the ground.</summary>
        private void Tumble(float seconds, bool stood)
        {
            for (int i = 0; i < 2 && (flung || knock != Vector3.zero); i++)
            {
                if (flung)
                    Settle(0.05f);
                Slide(knock * 0.025f);
                Slide(knock * 0.025f);
                knock *= swims ? 0.8f : !stood ? 0.91f : VbWorld.Block(VbWorld.Get(VbWorld.CellAt(Position + Vector3.down * 0.1f))) == VbData.SlimeBlock ? 0.728f : 0.546f;
                if (knock.sqrMagnitude < 0.001f)
                    knock = Vector3.zero;
                stood = grounded;
            }
            if (!flung)
                Settle(seconds);
        }

        private void Slide(Vector3 way)
        {
            float length = way.magnitude;
            if (length < 0.0005f)
                return;
            if (VbPaths.Wall(Position, way / length, length + Sort.radius * 0.6f, Body))
            {
                knock = Vector3.zero;
                return;
            }
            bool free = Open(Position);
            for (int axis = 0; axis < 3; axis += 2)
            {
                Vector3 next = Position;
                next[axis] += way[axis];
                if (Open(next) || !free && VbMobs.Fits(next, Sort.height))
                    Position = next;
                else
                    knock[axis] = 0f;
            }
        }

        private float Body => Mathf.Min(Sort.radius * 0.8f, 0.25f);

        private bool Open(Vector3 feet)
        {
            float step = feet.y + (flung ? 0.02f : 0.3f);
            Vector3Int from = VbWorld.CellAt(feet + new Vector3(-Body, 0.02f, -Body)), to = VbWorld.CellAt(feet + new Vector3(Body, Mathf.Max(0.35f, Sort.height - 0.1f), Body));
            for (int x = from.x; x <= to.x; x++)
                for (int y = from.y; y <= to.y; y++)
                    for (int z = from.z; z <= to.z; z++)
                        if (new Vector3Int(x, y, z) is Vector3Int cell && VbMobs.Full(cell) && VbMobs.Top(cell) > step)
                            return false;
            return true;
        }

        /// <summary>Snowballs and eggs do no damage, but it feels like a hit.</summary>
        private void Bump(Vector3 push, int actor)
        {
            float before = Health;
            if (!Hurt(0.02f, push, actor) || Dying)
                return;
            Health = before;
        }

        /// <summary>Every 5 to 10 minutes.</summary>
        private void Lay()
        {
            if (layAt > 0f && VbMobs.Now >= layAt)
                VbWorld.AddDrop(new VbStack(VbData.Egg), Center);
            if (layAt <= VbMobs.Now)
                layAt = VbMobs.Now + VbMobs.Roll(300f, 600f);
        }

        // Two ticks of Minecraft in each of ours
        private void TickThrown()
        {
            for (int i = 0; i < 2 && !Dying; i++)
            {
                ticks++;
                if (over)
                {
                    if (ticks >= 6)
                        Die(false);
                    continue;
                }
                Vector3? owner = VbThrown.Head(Owner);
                switch (Flown)
                {
                    case VbGear.Bobber:
                        Fish(owner);
                        break;
                    case VbGear.Rocket:
                        if (behind && owner.HasValue)
                            Position = owner.Value + Vector3.down * 0.3f;
                        else
                        {
                            Go(velocity * 0.05f, out VbMob _);
                            if (!behind)
                                velocity = new Vector3(velocity.x * 1.15f, velocity.y + 0.04f * VbGear.Unit, velocity.z * 1.15f);
                        }
                        if (ticks >= lasts)
                            End();
                        break;
                    case int what when what >= VbGear.FirstCatch:
                        bool lands = Go(velocity * 0.05f, out VbMob _);
                        velocity = velocity * 0.98f + Vector3.down * (0.04f * VbGear.Unit);
                        if (!lands && ticks < 60 && owner.HasValue && (owner.Value - Position).sqrMagnitude > 0.36f)
                            break;
                        VbWorld.Give(Owner, carries);
                        End();
                        break;
                    default:
                        bool stops = Go(velocity * 0.05f, out VbMob struck) || ticks > 1200;
                        if (struck != null && Flown != VbGear.Pearl)
                        {
                            Vector3 push = Flat(velocity).normalized * VbGear.HitPush;
                            if (Flown == VbGear.Snow && struck.Kind == VbMobKind.Blaze)
                                struck.Hurt(3f, push, Owner);
                            else
                                struck.Bump(push, Owner);
                        }
                        velocity = velocity * (float.IsNaN(VbGear.Surface(Position)) ? 0.99f : 0.8f) + Vector3.down * (0.03f * VbGear.Unit);
                        if (stops)
                            End();
                        break;
                }
            }
        }

        /// <summary>Moves it until something is in the way. True when something was.</summary>
        private bool Go(Vector3 way, out VbMob struck)
        {
            struck = null;
            float length = way.magnitude;
            if (length < 0.0001f)
                return false;
            way /= length;
            float far = length;
            if (VbMobs.Aim(Position, way, length, 0.08f, out float near) is VbMob mob)
            {
                struck = mob;
                far = near;
            }
            foreach (VbTarget one in VbMobs.Targets)
            {
                Vector3 off = one.head + Vector3.down * 0.15f - Position;
                float along = Mathf.Clamp(Vector3.Dot(off, way), 0f, far);
                if (one.actor == Owner || (off - way * along).sqrMagnitude > 0.09f)
                    continue;
                far = along;
                struck = null;
            }
            bool stop = far < length || struck != null;
            for (float at = 0f; ; at = Mathf.Min(at + 0.05f, far))
            {
                if (VbMobs.Full(VbWorld.CellAt(Position + way * at)))
                {
                    VbRedstone.Hit(VbWorld.CellAt(Position + way * at), Position + way * at, false);
                    far = Mathf.Max(0f, at - 0.05f);
                    struck = null;
                    stop = true;
                    break;
                }
                if (at >= far)
                    break;
            }
            if (VbMobs.Map(Position, way, far, 0f, out Vector3 point, out _))
            {
                Position = point - way * 0.02f;
                struck = null;
                return true;
            }
            Position += way * far;
            return stop;
        }

        #region The bobber
        private void Fish(Vector3? owner)
        {
            if (!owner.HasValue || (owner.Value - Position).sqrMagnitude > VbGear.LineLength * VbGear.LineLength * VbWorld.Cell * VbWorld.Cell || Pose == VbMobPose.Rooted && ticks > 1200)
            {
                End();
                return;
            }
            if (hooked != null)
            {
                if (hooked.Gone || hooked.Dying)
                {
                    hooked = null;
                    velocity = Vector3.zero;
                    SetPose(VbMobPose.Calm);
                }
                else
                    Position = hooked.Position + Vector3.up * (hooked.Sort.height * 0.8f);
                return;
            }
            Vector3 speed = velocity / VbGear.Unit;
            float top = VbGear.Surface(Position);
            bool water = !float.IsNaN(top);
            if (!wet && water)
            {
                wet = true;
                ticks = 0;
                speed = new Vector3(speed.x * 0.3f, speed.y * 0.2f, speed.z * 0.3f);
            }
            else if (water)
            {
                float off = (Position.y - top) / VbWorld.Cell + speed.y;
                if (Mathf.Abs(off) < 0.01f)
                    off += Mathf.Sign(off) * 0.1f;
                speed = new Vector3(speed.x * 0.9f, speed.y - off * (float)VbMobs.Dice.NextDouble() * 0.2f, speed.z * 0.9f);
                if (nibble > 0)
                    speed.y -= 0.1f * (float)(VbMobs.Dice.NextDouble() * VbMobs.Dice.NextDouble());
                Wait();
            }
            else
            {
                speed.y -= 0.03f;
                if (wet)
                {
                    lure = trail = nibble = 0;
                    SetPose(VbMobPose.Calm);
                }
                wet = false;
            }
            if (Go(speed * VbWorld.Cell, out VbMob struck))
            {
                speed = Vector3.zero;
                if (struck != null && !wet)
                {
                    hooked = struck;
                    SetPose(VbMobPose.Climb);
                }
                else if (!wet)
                    SetPose(VbMobPose.Rooted);
            }
            else if (Pose == VbMobPose.Rooted)
                SetPose(VbMobPose.Calm);
            velocity = speed * (0.92f * VbGear.Unit);
        }

        /// <summary>5 to 30 seconds until something comes, 1 to 4 that it swims up, and 1 to 2 that it bites. Under a roof it takes twice as long.</summary>
        private void Wait()
        {
            int step = VbMobs.Dice.Next(2) == 0 && VbMobs.Covered(Position + Vector3.up * 0.3f) ? 0 : 1;
            // Fish come sooner in the rain
            if (VbRain.Raining && VbMobs.Dice.Next(4) == 0 && VbRain.Falls(VbWorld.CellAt(Position)))
                step++;
            if (nibble > 0)
            {
                if (--nibble == 0)
                    SetPose(VbMobPose.Calm);
            }
            else if (trail > 0)
            {
                if ((trail -= step) > 0)
                {
                    if (trail <= 20)
                        SetPose(VbMobPose.Feed);
                    return;
                }
                nibble = VbMobs.Dice.Next(20, 40);
                SetPose(VbMobPose.Strike);
            }
            else if (lure > 0)
            {
                if ((lure -= step) > 0)
                    return;
                trail = VbMobs.Dice.Next(20, 80);
                SetPose(VbMobPose.Windup);
            }
            else
                lure = VbMobs.Dice.Next(100, 600);
        }

        /// <summary>The line comes in, with what is on it.</summary>
        internal bool Reel()
        {
            if (VbThrown.Head(Owner) is Vector3 head)
            {
                Vector3 way = head - Position;
                if (hooked != null)
                    hooked.Toss(way * 2f);
                else if (nibble > 0)
                {
                    VbStack stack = VbGear.Catch(VbGear.OpenWater(VbWorld.CellAt(Position)));
                    Vector3 speed = (way * 0.1f / VbWorld.Cell + Vector3.up * (Mathf.Sqrt(way.magnitude / VbWorld.Cell) * 0.08f)) * VbGear.Unit;
                    if (VbThrown.Spawn(Array.IndexOf(VbGear.Flying, stack.id, VbGear.FirstCatch), Owner, Position + Vector3.up * 0.1f, speed, stack) == null)
                        VbWorld.Give(Owner, stack);
                }
            }
            End();
            return true;
        }
        #endregion
    }
}
