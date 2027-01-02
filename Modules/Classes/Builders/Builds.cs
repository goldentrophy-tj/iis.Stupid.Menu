/*
 * ii's Stupid Menu  Modules/Classes/Builders/Builds.cs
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

using iiMenu.Modules.Classes.Flags;
using iiMenu.Modules.Classes.Movement;
using iiMenu.Modules.Classes.Toys;
using iiMenu.Core;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Builders
{
    /// <summary>Everything Nail Gun, Zipline Builder, Rail Builder and Human Cannon put in the map, yours and that of others. It exists only while one of the builders mods is on.</summary>
    public static class Builds
    {
        private const string User = "Builders";
        private const float HangReach = 2.2f, HangTime = 0.4f, PullSpeed = 8f, ThrownFor = 8f;

        public static readonly List<BuildThing> All = new List<BuildThing>();
        /// <summary>How many of each kind you can have out.</summary>
        private static readonly int[] limits = { 20, 6, 12, 1, 1 };
        private static readonly HashSet<string> mods = new HashSet<string>();
        private static BuildRunner runner;
        private static ushort nextId;
        private static float thrownAt = -99f;
        private static bool thrown, pressed;

        public static bool On => runner != null;
        public static Transform Root => runner.transform;

        /// <summary>True while a rail, a cannon or a pogo stick has you. Your hands don't catch on the map then.</summary>
        public static bool Riding => RailGrind.Grinding || HumanCannon.Inside || PogoStick.Riding;

        /// <summary>True while one of these mods decides where you go, so the keyboard fly mods have to wait.</summary>
        public static bool Moving => Riding || thrown || On && !DesktopHands.InVR && References.Player != null && References.Player.isClimbing;

        /// <summary>Lets the mods for playing without a headset wait until you land.</summary>
        public static void Thrown()
        {
            thrown = true;
            thrownAt = Time.time;
        }

        #region On and off

        public static void Use(string mod)
        {
            mods.Add(mod);
            if (runner != null)
                return;
            ToyWorld.Use(User);
            ToyKit.Warm("clang", "click", "thud");
            runner = new GameObject("Builders").AddComponent<BuildRunner>();
            runner.transform.SetParent(ToyWorld.Root, false);
            BuildNet.Enable();
        }

        public static void Drop(string mod, params BuildKind[] kinds)
        {
            mods.Remove(mod);
            for (int i = All.Count - 1; i >= 0; i--)
                if (All[i].Mine && System.Array.IndexOf(kinds, All[i].record.kind) >= 0)
                    Remove(All[i]);
            if (mods.Count > 0 || runner == null)
                return;
            BuildNet.Disable();
            while (All.Count > 0)
                Forget(All[All.Count - 1]);
            StopHanging();
            BuildLooks.Clear();
            thrown = false;
            Object.DestroyImmediate(runner.gameObject);
            runner = null;
            ToyWorld.Drop(User);
        }

        #endregion

        #region Placing

        public static int Limit(BuildKind kind) => limits[(int)kind];

        public static void SetLimit(BuildKind kind, int most)
        {
            limits[(int)kind] = Mathf.Min(most, BuildRecord.Most(kind));
            MakeRoom(0, kind, limits[(int)kind]);
        }

        // The list is in the order they were placed, so the first one is the oldest
        private static void MakeRoom(int owner, BuildKind kind, int most)
        {
            int count = 0;
            for (int i = All.Count - 1; i >= 0; i--)
                if (All[i].owner == owner && All[i].record.kind == kind && ++count > most)
                    Remove(All[i]);
        }

        public static BuildThing Place(BuildKind kind, Vector3 from, Vector3 to)
        {
            MakeRoom(0, kind, limits[(int)kind] - 1);
            BuildThing thing = new BuildThing(0, new BuildRecord { kind = kind, id = nextId++, size = Mathf.Clamp(ToyPlayer.Scale, BuildRecord.Smallest, BuildRecord.Biggest), from = from, to = to });
            All.Add(thing);
            BuildNet.Changed(thing);
            return thing;
        }

        /// <summary>Something of someone else. Their oldest one makes room, in case their menu forgot to.</summary>
        public static void Seen(int owner, BuildRecord record)
        {
            BuildThing before = Find(owner, record.id);
            if (before != null)
            {
                if (before.record.kind == BuildKind.Cannon && record.kind == BuildKind.Cannon && before.record.from == record.from && Mathf.Approximately(before.record.size, record.size))
                {
                    before.cannon.Turn(record.to);
                    return;
                }
                Forget(before);
            }
            MakeRoom(owner, record.kind, BuildRecord.Most(record.kind) - 1);
            All.Add(new BuildThing(owner, record));
        }

        public static BuildThing Find(int owner, ushort id)
        {
            foreach (BuildThing thing in All)
                if (thing.owner == owner && thing.record.id == id)
                    return thing;
            return null;
        }

        public static void Lost(int owner, ushort id)
        {
            BuildThing thing = Find(owner, id);
            if (thing != null)
                Forget(thing);
        }

        public static void Left(int owner)
        {
            for (int i = All.Count - 1; i >= 0; i--)
                if (All[i].owner == owner)
                    Forget(All[i]);
        }

        private static void Forget(BuildThing thing)
        {
            All.Remove(thing);
            thing.Remove();
        }

        public static void Remove(BuildThing thing)
        {
            if (thing.Mine)
                BuildNet.Removed(thing);
            Forget(thing);
        }

        public static void RemoveAll()
        {
            for (int i = All.Count - 1; i >= 0; i--)
                if (All[i].Mine)
                    Remove(All[i]);
        }

        public static void RemoveGun() => GunLibrary.Aim(gun =>
        {
            if (!GunLibrary.GetGunInput(true))
                return;
            BuildThing nearest = null;
            float best = 0.6f * ToyPlayer.Scale;
            Vector3 start = ToyPlayer.HandTransform(GunLibrary.SwapGunHand).position, end = gun.NewPointer.transform.position;
            foreach (BuildThing thing in All)
            {
                if (!thing.Mine)
                    continue;
                float away = Away(thing, start, end);
                if (away < best)
                    (best, nearest) = (away, thing);
            }
            if (nearest == null)
                return;
            ToyWorld.Play("click", end, 0.6f);
            Remove(nearest);
        });

        // Cables hang in the air, where the pointer itself never stops
        private static float Away(BuildThing thing, Vector3 start, Vector3 end)
        {
            if (thing.points == null)
                return FlagMotion.Distance(thing.record.from + (thing.cannon == null ? Vector3.zero : Vector3.up * (0.5f * thing.record.size)), start, (end - start).normalized, Vector3.Distance(start, end)) / (thing.cannon == null ? 1f : 2f);
            float best = float.MaxValue;
            for (int i = 0; i + 1 < thing.points.Length; i++)
                best = Mathf.Min(best, Between(start, end, thing.points[i], thing.points[i + 1]));
            return best;
        }

        private static float Between(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            Vector3 one = b - a, two = d - c, apart = a - c;
            float aa = one.sqrMagnitude, bb = Vector3.Dot(one, two), cc = two.sqrMagnitude, dd = Vector3.Dot(one, apart), ee = Vector3.Dot(two, apart), under = aa * cc - bb * bb;
            float s = under < 0.0001f ? 0f : Mathf.Clamp01((bb * ee - cc * dd) / under), t = cc < 0.0001f ? 0f : Mathf.Clamp01((bb * s + ee) / cc);
            s = aa < 0.0001f ? 0f : Mathf.Clamp01((bb * t - dd) / aa);
            return Vector3.Distance(a + one * s, c + two * t);
        }

        #endregion

        #region Every frame

        public static void Update(float delta)
        {
            BuildNet.Update();
            if (!ToyPlayer.Ready)
                return;
            if (!DesktopHands.InVR)
                Hang();
            if (thrown && Time.time > thrownAt + 0.3f && (Time.time > thrownAt + ThrownFor || Riding || References.Player.isClimbing || References.Player.InWater || Landed(0.15f)))
                thrown = false;
            foreach (BuildThing thing in All)
                thing.cannon?.Update(delta);
        }

        public static float Feet => References.BodyCollider.bounds.extents.y;

        public static bool Landed(float extra) => References.Player.IsHandTouching(true) || References.Player.IsHandTouching(false)
            || Physics.Raycast(References.BodyCollider.transform.position, Vector3.down, Feet + extra * ToyPlayer.Scale, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore);

        private static bool hanging;
        private static float hangAt;

        // Without a headset the game has no grip, so a button takes the closest nail or cable
        private static void Hang()
        {
            bool press = ToyPlayer.Primary(false) && Frontend.Settings.menu == null, down = press && !pressed;
            pressed = press;
            if (hanging && !References.Player.isClimbing)
            {
                StopHanging();
                Thrown();
                return;
            }
            if (hanging)
            {
                if (!down)
                {
                    Transform head = References.HeadCollider.transform, held = References.Player.climbHelper;
                    Vector3 wanted = head.position + Quaternion.Euler(0f, head.eulerAngles.y, 0f) * new Vector3(0.18f, 0.5f, 0.22f) * ToyPlayer.Scale;
                    // The game moves you by how far your hand is from what it holds, and lets go when that is too far
                    DesktopHands.Hold(false, held.position + Vector3.ClampMagnitude(wanted - held.position, PullSpeed * Time.deltaTime), head.rotation);
                    return;
                }
                References.Player.EndClimbing(References.Player.CurrentClimber, false);
                StopHanging();
                Thrown();
                return;
            }
            if (!down || Riding || References.Player.isClimbing || Time.time < hangAt || HumanCannon.Takes)
                return;
            BuildThing nearest = null;
            float best = HangReach * ToyPlayer.Scale;
            Vector3 spot = default;
            foreach (BuildThing thing in All)
            {
                float away = thing.Away(ToyPlayer.Head, out Vector3 place);
                if (away < best)
                    (best, nearest, spot) = (away, thing, place);
            }
            if (nearest == null)
                return;
            hangAt = Time.time + HangTime;
            hanging = true;
            DesktopHands.Hold(false, spot, ToyPlayer.Camera.rotation);
            nearest.Hold(ManagerRegistry.EquipmentInteractor.RightClimber);
        }

        private static void StopHanging()
        {
            if (hanging)
                DesktopHands.Release(false);
            hanging = false;
        }

        #endregion
    }

    public sealed class BuildRunner : MonoBehaviour
    {
        private void Update() => Builds.Update(Time.deltaTime);

        private void LateUpdate() => BuildLooks.Update();
    }
}
