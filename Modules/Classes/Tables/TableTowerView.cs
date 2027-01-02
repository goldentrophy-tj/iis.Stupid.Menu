/*
 * ii's Stupid Menu  Modules/Classes/Tables/TableTowerView.cs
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
using iiMenu.Modules.Classes.Sports;
using iiMenu.Modules.Classes.Toys;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes.Tables
{
    /// <summary>The blocks of one tower. They follow the packets, or the physics when the turn is yours to run.</summary>
    public sealed class TowerView
    {
        // Ten times the size, because small things shake in the physics
        private const float Big = 10f, Gravity = 9.81f * Big, Reach = 0.022f, Friction = 0.42f;
        private static readonly SportsPhysics physics = new SportsPhysics("iiMenu_Tower", 1f / 240f, Gravity);
        private static TowerView runner;
        private static readonly Vector3 size = new Vector3(TowerRules.Wide, TowerRules.High, TowerRules.Long);

        private readonly GameObject root;
        private readonly Transform[] blocks = new Transform[TowerRules.Blocks];
        private readonly Vector3[] places = new Vector3[TowerRules.Blocks], sent = new Vector3[TowerRules.Blocks], homes = new Vector3[TowerRules.Blocks], rested = new Vector3[TowerRules.Blocks];
        private readonly Quaternion[] turns = new Quaternion[TowerRules.Blocks];
        private readonly Rigidbody[] bodies = new Rigidbody[TowerRules.Blocks];
        private readonly Rigidbody[] tips = new Rigidbody[2];
        private readonly Transform ghost;
        private int round = -1, done = -1;
        private float sendAt, calm, fallen;

        private int held = -1, taken = -1, hand = -1, hovered = -1;
        private Vector3 goal, grabAt;
        private Quaternion goalTurn, grabTurn;
        private readonly bool[] had = new bool[2];
        private readonly List<int> tried = new List<int>();
        private int stage, way;
        private float stageTime;

        public TowerView(Transform table)
        {
            root = new GameObject("Tower");
            root.transform.SetParent(table, false);
            for (int i = 0; i < blocks.Length; i++)
            {
                GameObject block = new GameObject("Block");
                block.transform.SetParent(root.transform, false);
                block.AddComponent<MeshFilter>().sharedMesh = TableArt.MeshOf("plank" + i % 6);
                MeshRenderer renderer = block.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = ToyKit.Solid;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                blocks[i] = block.transform;
            }
            ghost = new GameObject("Spot").transform;
            ghost.SetParent(root.transform, false);
            ghost.gameObject.AddComponent<MeshFilter>().sharedMesh = TableArt.MeshOf("plank0");
            ghost.gameObject.AddComponent<MeshRenderer>().sharedMaterial = TableArt.MaterialOf("glowmove");
            ghost.gameObject.SetActive(false);
        }

        public void Remove()
        {
            StopRunning();
            Object.Destroy(root);
        }

        private void StopRunning()
        {
            Let();
            if (runner != this)
                return;
            runner = null;
            physics.Stop();
        }

        private void Let()
        {
            if (hand >= 0)
                ToyGrab.Busy[hand] = false;
            held = hand = -1;
            if (ghost != null)
                ghost.gameObject.SetActive(false);
        }

        /// <summary>mine is true when this computer runs the physics, bot when it also moves the hand.</summary>
        public void Update(TowerRules rules, GameTable table, bool mine, bool bot, bool near)
        {
            if (round != rules.Round)
            {
                bool first = round < 0 || rules.Loser < 0 && rules.Placed[0] + rules.Placed[1] + rules.Placed[2] + rules.Placed[3] == 0;
                round = rules.Round;
                StopRunning();
                for (int i = 0; i < blocks.Length; i++)
                {
                    Read(rules, i, out places[i], out turns[i]);
                    homes[i] = places[i];
                    if (first)
                        blocks[i].SetLocalPositionAndRotation(places[i], turns[i]);
                }
            }
            if (mine && done != round && !rules.Over && (runner == null || runner == this))
            {
                if (runner == null)
                    Begin(rules);
                Run(rules, table, bot, near);
                return;
            }
            if (runner == this)
                StopRunning();
            float blend = 1f - Mathf.Exp(-14f * Time.deltaTime);
            for (int i = 0; i < blocks.Length; i++)
                if ((blocks[i].localPosition - places[i]).sqrMagnitude > 1e-10f || Quaternion.Dot(blocks[i].localRotation, turns[i]) < 0.999999f)
                    blocks[i].SetLocalPositionAndRotation(Vector3.Lerp(blocks[i].localPosition, places[i], blend), Quaternion.Slerp(blocks[i].localRotation, turns[i], blend));
        }

        private static void Read(TowerRules rules, int block, out Vector3 place, out Quaternion turn)
        {
            int at = block * TowerRules.Parts;
            int[] poses = rules.Poses;
            place = new Vector3(poses[at], poses[at + 1], poses[at + 2]) / TowerRules.Fine;
            turn = new Quaternion(poses[at + 3], poses[at + 4], poses[at + 5], poses[at + 6]).normalized;
        }

        #region Physics

        private void Begin(TowerRules rules)
        {
            runner = this;
            physics.Start(TowerRules.Blocks + 2);
            BoxCollider floor = physics.Shape<BoxCollider>(physics.Child("Felt", Vector3.down * 0.5f, Quaternion.identity), 0.01f, Friction);
            floor.size = new Vector3(8f, 1f, 8f);
            for (int i = 0; i < 2; i++)
            {
                BoxCollider wood = physics.Shape<BoxCollider>(physics.Child("Felt", Vector3.down * 0.5f, Quaternion.Euler(0f, i * 90f + 45f, 0f)), 0.01f, Friction);
                wood.size = new Vector3(9.8f, 1f, 4f);
            }
            for (int i = 0; i < blocks.Length; i++)
            {
                Transform body = physics.Child("Block", places[i] * Big, turns[i]);
                BoxCollider box = physics.Shape<BoxCollider>(body, 0.01f, Friction);
                // Some middle blocks are a little thinner and slide out easily, the others carry the tower. A thin one on the side would make it lean
                box.size = new Vector3(size.x - 0.0002f, size.y * (1f - (i % 3 == 1 ? 0.006f * (i * 37 % 11) / 10f : 0f)), size.z) * Big;
                bodies[i] = physics.Body(i, body, 1f, 0.05f);
                // With less than this the whole tower leans and sways like rubber
                bodies[i].solverIterations = 60;
                bodies[i].linearDamping = 0.05f;
                bodies[i].angularDamping = 0.3f;
                bodies[i].maxDepenetrationVelocity = 2f;
            }
            for (int i = 0; i < 2; i++)
            {
                Transform tip = physics.Child("Finger", Vector3.up * 50f, Quaternion.identity);
                physics.Shape<SphereCollider>(tip, 0.01f, Friction).radius = 0.006f * Big;
                tips[i] = physics.Body(TowerRules.Blocks + i, tip, 1f, 0f);
                tips[i].isKinematic = true;
                tips[i].gameObject.SetActive(false);
            }
            taken = -1;
            calm = fallen = sendAt = 0f;
            stage = 0;
            stageTime = 0f;
            tried.Clear();
            for (int i = 0; i < sent.Length; i++)
                sent[i] = places[i];
        }

        private void Run(TowerRules rules, GameTable table, bool bot, bool near)
        {
            if (fallen <= 0f)
            {
                if (bot)
                    Bot(rules);
                else
                    Hands(rules, near);
            }
            physics.Run(Time.deltaTime, Carry);

            bool still = held < 0;
            int lost = -1;
            float top = (rules.Top + 1) * TowerRules.High;
            for (int i = 0; i < blocks.Length; i++)
            {
                Transform body = bodies[i].transform;
                places[i] = body.position / Big;
                turns[i] = body.rotation;
                blocks[i].SetLocalPositionAndRotation(places[i], turns[i]);
                if (places[i].y < -0.3f)
                    bodies[i].isKinematic = true;
                // Squeezed blocks report a speed without going anywhere, so only where they are counts
                else if ((places[i] - rested[i]).sqrMagnitude > 1e-6f)
                {
                    rested[i] = places[i];
                    still = false;
                }
                if (i == held || i == taken)
                    continue;
                Vector3 off = places[i] - homes[i];
                bool dropped = off.y <= -TowerRules.High * 0.6f;
                if (!dropped && new Vector2(off.x, off.z).sqrMagnitude < 0.25f * size.z * size.z)
                    continue;
                // The first one out is the one being played, whether it was pulled or pushed. Floors that only slid sideways still stand
                if (taken < 0 && held < 0 && rules.Floor[i] < rules.Top)
                    taken = i;
                else if (dropped)
                    lost = i;
            }
            if (held >= 0 && taken < 0 && (places[held] - homes[held]).sqrMagnitude > 0.2f * size.z * size.z)
                taken = held;
            calm = still ? calm + Time.deltaTime : 0f;

            if (fallen > 0f || lost >= 0)
            {
                if (fallen <= 0f)
                {
                    Let();
                    ToyWorld.Play("break", root.transform.position, 0.5f, 0.7f, Libraries.Audio.SharedSounds.Tables);
                }
                fallen += Time.deltaTime;
                if (fallen > 3f)
                {
                    Finish(table, 2, -1, 0, 0);
                    return;
                }
            }
            else if (taken >= 0 && held < 0 && calm > 1.2f)
            {
                if (Free(rules, places[taken], out int floor, out int spot, out Vector3 place, out _) && Mathf.Abs(places[taken].y - place.y) < TowerRules.High * 0.5f)
                {
                    Finish(table, 1, taken, floor, spot);
                    return;
                }
            }
            if (Time.unscaledTime < sendAt)
                return;
            sendAt = Time.unscaledTime + 0.1f;
            table.TellTower(round, 0, 0, 0, 0, Moved());
        }

        private readonly List<int> moved = new List<int>();

        private List<int> Moved(bool all = false)
        {
            moved.Clear();
            for (int i = 0; i < blocks.Length; i++)
                if (all || (sent[i] - places[i]).sqrMagnitude > 1e-7f)
                {
                    moved.Add(i);
                    sent[i] = places[i];
                }
            return moved;
        }

        private void Finish(GameTable table, byte how, int block, int floor, int spot)
        {
            done = round;
            StopRunning();
            table.TellTower(round, how, block, floor, spot, Moved(true));
        }

        public void Write(BinaryWriter writer, int block)
        {
            writer.Write((byte)block);
            for (int axis = 0; axis < 3; axis++)
                writer.Write((short)Mathf.Clamp(Mathf.RoundToInt(places[block][axis] * TowerRules.Fine), short.MinValue, short.MaxValue));
            for (int axis = 0; axis < 4; axis++)
                writer.Write((short)Mathf.RoundToInt(turns[block][axis] * 32767f));
        }

        /// <summary>Poses from whoever has the turn. The table also keeps them for people who come later.</summary>
        public void Receive(int from, int block, int[] pose)
        {
            if (from != round || runner == this)
                return;
            places[block] = new Vector3(pose[0], pose[1], pose[2]) / TowerRules.Fine;
            turns[block] = new Quaternion(pose[3], pose[4], pose[5], pose[6]).normalized;
        }

        // Pulls the held block along with limited strength, so a block that carries the tower does not come out as if it was loose
        private void Carry(float step)
        {
            if (held < 0)
                return;
            Rigidbody body = bodies[held];
            Vector3 want = Vector3.ClampMagnitude((goal * Big - body.position) * 14f, 7f), change = Vector3.ClampMagnitude(want - body.linearVelocity, Gravity * 24f * step);
            // A block that is still inside may not lift or twist what lies on it
            bool free = taken == held;
            if (!free)
                change.y = Mathf.Clamp(change.y, -Gravity * step, Gravity * step);
            body.AddForce(change + Vector3.up * (Gravity * step), ForceMode.VelocityChange);
            (goalTurn * Quaternion.Inverse(body.rotation)).ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180f)
                angle -= 360f;
            if (float.IsInfinity(axis.x) || Mathf.Abs(angle) < 0.01f)
                axis = Vector3.zero;
            Vector3 spin = Vector3.ClampMagnitude(axis * (angle * Mathf.Deg2Rad * 12f), 8f);
            body.AddTorque(Vector3.ClampMagnitude(spin - body.angularVelocity, free ? 1.5f : 0.015f), ForceMode.VelocityChange);
        }

        #endregion

        #region Hands

        private bool MayTake(TowerRules rules, int block) => taken >= 0 ? block == taken : rules.Floor[block] < rules.Top;

        private float Distance(int block, Vector3 point)
        {
            Vector3 inside = Quaternion.Inverse(turns[block]) * (point - places[block]);
            for (int axis = 0; axis < 3; axis++)
                inside[axis] = Mathf.Max(0f, Mathf.Abs(inside[axis]) - size[axis] * 0.5f);
            return inside.magnitude;
        }

        private void Hands(TowerRules rules, bool near)
        {
            int hover = -1;
            for (int i = 0; i < 2; i++)
            {
                bool left = i == 0, trigger = near && ToyPlayer.Trigger(left), grip = near && ToyPlayer.Grip(left);
                Vector3 finger = root.transform.InverseTransformPoint(ToyPlayer.Finger(left));
                ToyPlayer.Hand(left, out _, out Quaternion world);
                Quaternion turn = Quaternion.Inverse(root.transform.rotation) * world;
                bool pressed = trigger && !had[i];
                had[i] = trigger;

                // Pointing with the grip held pushes blocks, so that a hand that only comes close never does
                bool poke = grip && !trigger && held < 0;
                GameObject tip = tips[i].gameObject;
                if (poke != tip.activeSelf)
                {
                    tip.SetActive(poke);
                    if (poke)
                        tips[i].position = tip.transform.position = finger * Big;
                }
                if (poke)
                    tips[i].MovePosition(Vector3.MoveTowards(tips[i].position, finger * Big, 6f * Time.deltaTime));

                if (held >= 0 && hand == i)
                {
                    if (!trigger)
                    {
                        Drop(rules);
                        continue;
                    }
                    goal = finger + turn * grabAt;
                    goalTurn = turn * grabTurn;
                    if (taken == held && Free(rules, goal, out _, out _, out Vector3 spot, out Quaternion lie))
                    {
                        ghost.gameObject.SetActive(true);
                        ghost.SetLocalPositionAndRotation(spot, lie);
                    }
                    else
                        ghost.gameObject.SetActive(false);
                    // You feel how tight it sits
                    float pull = (goal - places[held]).magnitude;
                    if (pull > 0.01f && Time.frameCount % 6 == 0)
                        ToyPlayer.Vibrate(left, Mathf.Clamp01(pull * 8f), 0.03f);
                    continue;
                }
                if (held >= 0 || !near || ToyGrab.Busy[i])
                    continue;
                int best = -1;
                float closest = Reach;
                for (int block = 0; block < blocks.Length; block++)
                {
                    float away = Distance(block, finger);
                    if (away >= closest || !MayTake(rules, block))
                        continue;
                    closest = away;
                    best = block;
                }
                if (best < 0)
                    continue;
                hover = best;
                if (hovered != best)
                    ToyPlayer.Vibrate(left, 0.15f, 0.02f);
                if (!pressed)
                    continue;
                held = best;
                hand = i;
                ToyGrab.Busy[i] = true;
                grabAt = Quaternion.Inverse(turn) * (places[best] - finger);
                grabTurn = Quaternion.Inverse(turn) * turns[best];
                goal = places[best];
                goalTurn = turns[best];
                ToyPlayer.Vibrate(left, 0.6f, 0.04f);
                WakeAll();
            }
            if (hover != hovered)
            {
                if (hovered >= 0)
                    blocks[hovered].localScale = Vector3.one;
                if (hover >= 0)
                    blocks[hover].localScale = new Vector3(1.03f, 1.03f, 1.02f);
                hovered = hover;
            }
        }

        private void WakeAll()
        {
            foreach (Rigidbody body in bodies)
                body.WakeUp();
        }

        private void Drop(TowerRules rules)
        {
            int block = held;
            Let();
            if (block != taken || !Free(rules, places[block], out _, out _, out Vector3 place, out Quaternion lie))
                return;
            // Lies down straight when it was let go close to a free place
            if (Mathf.Abs(Quaternion.Dot(lie * Quaternion.Euler(0f, 180f, 0f), turns[block])) > Mathf.Abs(Quaternion.Dot(lie, turns[block])))
                lie *= Quaternion.Euler(0f, 180f, 0f);
            bodies[block].position = bodies[block].transform.position = (place + Vector3.up * 0.0004f) * Big;
            bodies[block].rotation = bodies[block].transform.rotation = lie;
            bodies[block].linearVelocity = bodies[block].angularVelocity = Vector3.zero;
            ToyWorld.Play("click", root.transform.TransformPoint(place), 0.4f, 0.5f, Libraries.Audio.SharedSounds.Tables);
        }

        /// <summary>The closest free place on top, worked out from where the floor under it really is.</summary>
        private bool Free(TowerRules rules, Vector3 from, out int floor, out int spot, out Vector3 place, out Quaternion lie)
        {
            floor = rules.Top + 1;
            spot = -1;
            place = default;
            lie = Quaternion.identity;
            Vector3 middle = Vector3.zero, along = Vector3.zero;
            int used = 0;
            for (int i = 0; i < blocks.Length; i++)
            {
                if (rules.Floor[i] == floor && i != taken)
                    used |= 1 << rules.Spot[i];
                if (rules.Floor[i] != floor - 1)
                    continue;
                middle += places[i] / 3f;
                Vector3 forward = Vector3.ProjectOnPlane(turns[i] * Vector3.forward, Vector3.up);
                along += Vector3.Dot(forward, along) < 0f ? -forward : forward;
            }
            if (along.sqrMagnitude < 0.01f)
                return false;
            lie = Quaternion.LookRotation(Vector3.Cross(Vector3.up, along.normalized));
            Vector3 side = along.normalized * (floor % 2 == 0 ? 1f : -1f);
            if (Vector3.Dot(side, floor % 2 == 0 ? Vector3.right : Vector3.forward) < 0f)
                side = -side;
            float closest = 0.035f;
            for (int i = 0; i < 3; i++)
            {
                if ((used & 1 << i) != 0)
                    continue;
                Vector3 here = middle + Vector3.up * TowerRules.High + side * ((i - 1) * TowerRules.Wide);
                float away = (here - from).magnitude;
                if (away >= closest)
                    continue;
                closest = away;
                spot = i;
                place = here;
            }
            return spot >= 0;
        }

        #endregion

        #region Bot

        private int Pick(TowerRules rules)
        {
            int best = -1;
            float most = float.MinValue;
            for (int i = 0; i < blocks.Length; i++)
            {
                if (rules.Floor[i] >= rules.Top || tried.Contains(i))
                    continue;
                int others = 0;
                for (int other = 0; other < blocks.Length; other++)
                    if (other != i && rules.Floor[other] == rules.Floor[i])
                        others |= 1 << rules.Spot[other];
                // What is left has to carry everything above
                bool safe = rules.Spot[i] == 1 ? others == 5 : (others & 2) != 0;
                float worth = Random.value + (safe ? 10f : 0f) + (rules.Spot[i] == 1 ? 0.5f : 0f) + rules.Floor[i] * 0.01f;
                if (worth <= most)
                    continue;
                most = worth;
                best = i;
            }
            return best;
        }

        private void Bot(TowerRules rules)
        {
            stageTime += Time.deltaTime;
            if (stage == 0)
            {
                if (stageTime < 0.8f)
                    return;
                held = Pick(rules);
                if (held < 0)
                    return;
                tried.Add(held);
                way = Random.value < 0.5f ? 1 : -1;
                goalTurn = turns[held];
                WakeAll();
                Next(1);
                return;
            }
            Vector3 home = homes[held >= 0 ? held : taken >= 0 ? taken : 0];
            switch (stage)
            {
                case 1:
                    Vector3 pull = Vector3.ProjectOnPlane(goalTurn * Vector3.forward, Vector3.up).normalized * way;
                    goal = home + pull * Mathf.Min(0.14f, stageTime * 0.045f) + Vector3.up * 0.0001f;
                    if ((goal - places[held]).magnitude > 0.018f && taken < 0 && tried.Count < 12)
                    {
                        // Too tight, so it tries another one
                        Let();
                        Next(0);
                    }
                    else if (stageTime > 3.3f)
                        Next(2);
                    break;
                case 2:
                    Vector3 up = places[held];
                    up.y = (rules.Top + 2.6f) * TowerRules.High;
                    goal = new Vector3(goal.x, Mathf.MoveTowards(goal.y, up.y, Time.deltaTime * 0.3f), goal.z);
                    if (goal.y >= up.y - 0.0001f && stageTime > 0.5f)
                        Next(3);
                    break;
                case 3:
                    if (!Spare(rules, out Vector3 over, out Quaternion lie))
                        break;
                    if (Mathf.Abs(Quaternion.Dot(lie * Quaternion.Euler(0f, 180f, 0f), turns[held])) > Mathf.Abs(Quaternion.Dot(lie, turns[held])))
                        lie *= Quaternion.Euler(0f, 180f, 0f);
                    goalTurn = lie;
                    bool lower = new Vector2(places[held].x - over.x, places[held].z - over.z).magnitude < 0.002f && Quaternion.Angle(turns[held], lie) < 2f;
                    Vector3 next = lower ? over + Vector3.up * 0.0006f : new Vector3(over.x, goal.y, over.z);
                    goal = Vector3.MoveTowards(goal, next, Time.deltaTime * (lower ? 0.06f : 0.2f));
                    if (lower && places[held].y - over.y < 0.002f || stageTime > 8f)
                    {
                        Drop(rules);
                        Next(4);
                    }
                    break;
                case 4:
                    // It slid off again
                    if (stageTime > 4f && taken >= 0)
                    {
                        held = taken;
                        goal = places[held];
                        goalTurn = turns[held];
                        Next(2);
                    }
                    break;
            }
        }

        private void Next(int to) => (stage, stageTime) = (to, 0f);

        private bool Spare(TowerRules rules, out Vector3 place, out Quaternion lie)
        {
            Vector3 middle = Vector3.zero;
            for (int i = 0; i < blocks.Length; i++)
                if (rules.Floor[i] == rules.Top)
                    middle += places[i] / 3f;
            middle.y += TowerRules.High;
            // The middle first would leave no room to hold the other two
            for (int way = 0; way < 3; way++)
            {
                Vector3 side = (rules.Top + 1) % 2 == 0 ? Vector3.right : Vector3.forward;
                if (Free(rules, middle + side * ((way - 1) * TowerRules.Wide), out _, out _, out place, out lie))
                    return true;
            }
            place = default;
            lie = Quaternion.identity;
            return false;
        }

        #endregion
    }

    public sealed partial class GameTable
    {
        private TowerView tower;

        private void MoveTower()
        {
            if (playing && shown is TowerRules rules)
            {
                int turn = rules.Turn;
                bool bot = turn >= 0 && mine && seats[turn] < -1;
                (tower ??= new TowerView(root.transform)).Update(rules, this, turn >= 0 && turn == Seat || bot, bot, grips[0].id < 0 && Away < 2.2f && ToyWorld.Exists && !(mine && !locked) && !bot);
            }
            else if (tower != null)
            {
                tower.Remove();
                tower = null;
            }
        }

        private string DrawTower(TowerRules game)
        {
            GiveUp();
            return game.Over || game.Turn != Seat || Seat < 0 ? null : "Your turn. Pull a block out with trigger and put it on top\nHold grip and point to push one";
        }

        /// <summary>how is 0 while it goes on, 1 when a block was placed and 2 when the tower fell.</summary>
        public void TellTower(int round, byte how, int block, int floor, int spot, List<int> moved)
        {
            if (moved.Count == 0 && how == 0)
                return;
            void Write(BinaryWriter writer)
            {
                writer.Write(round);
                writer.Write(how);
                writer.Write((byte)Mathf.Max(0, block));
                writer.Write((byte)floor);
                writer.Write((byte)spot);
                writer.Write((byte)moved.Count);
                foreach (int one in moved)
                    tower.Write(writer, one);
            }
            TableNet.Send(-1, how != 0, writer =>
            {
                writer.Write(Stacked);
                writer.Write(owner);
                Write(writer);
            });
            if (!mine)
                return;
            using (MemoryStream stream = new MemoryStream())
            using (BinaryWriter writer = new BinaryWriter(stream))
            {
                Write(writer);
                stream.Position = 0;
                using (BinaryReader reader = new BinaryReader(stream))
                    Stack(truth.Turn, reader);
            }
        }

        private void HearTower(int sender, BinaryReader reader)
        {
            TowerRules rules = (mine ? truth : shown) as TowerRules;
            if (playing && rules != null && rules.Turn >= 0 && seats[rules.Turn] == sender || sender == owner && !mine)
                Stack(rules?.Turn ?? -1, reader);
        }

        private void Stack(int seat, BinaryReader reader)
        {
            if (!playing || !(shown is TowerRules))
                return;
            int round = reader.ReadInt32();
            byte how = reader.ReadByte(), block = reader.ReadByte(), floor = reader.ReadByte(), spot = reader.ReadByte(), count = reader.ReadByte();
            TowerRules rules = mine ? (TowerRules)truth : null;
            if (count > TowerRules.Blocks || rules != null && round != rules.Round)
                return;
            int[] pose = new int[TowerRules.Parts];
            for (int i = 0; i < count; i++)
            {
                int one = reader.ReadByte();
                if (one >= TowerRules.Blocks)
                    throw new InvalidDataException("Unknown block");
                for (int part = 0; part < pose.Length; part++)
                {
                    pose[part] = reader.ReadInt16();
                    if (rules != null)
                        rules.Poses[one * TowerRules.Parts + part] = pose[part];
                }
                tower?.Receive(round, one, pose);
            }
            if (rules != null && (how == 1 ? rules.Put(seat, block, floor, spot) : how == 2 && rules.Fall(seat)))
                changed = true;
        }
    }
}
