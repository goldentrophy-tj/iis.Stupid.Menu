/*
 * ii's Stupid Menu  Modules/Classes/Tables/TableArmiesView.cs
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
using iiMenu.Modules.Classes.Toys;
using iiMenu.Libraries.Audio;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Tables
{
    public static class ArmyArt
    {
        public const float Cell = 0.06f;
        private static readonly Color32 metal = ToyKit.Rgb(176, 184, 194), wood = ToyKit.Rgb(128, 84, 48), dark = ToyKit.Rgb(40, 38, 42), skin = ToyKit.Rgb(206, 170, 140), fur = ToyKit.Rgb(96, 70, 54);

        public static Vector3 Spot(int x, int y) => new Vector3(x * Cell / ArmyBattle.Cell - 6f * Cell, 0.003f, y * Cell / ArmyBattle.Cell - 6f * Cell);

        public static ToyMesh Field(ToyMesh mesh)
        {
            const float half = Cell * 6f;
            mesh.Box(Vector3.down * 0.002f, new Vector3(half * 2f + 0.02f, 0.006f, half * 2f + 0.02f), wood);
            for (int i = 0; i < 144; i++)
            {
                int x = i % 12, z = i / 12;
                bool light = (x + z) % 2 == 0;
                Color32 color = z < 5 ? light ? ToyKit.Rgb(132, 168, 84) : ToyKit.Rgb(120, 156, 76) : z > 6 ? light ? ToyKit.Rgb(112, 160, 92) : ToyKit.Rgb(102, 148, 84) : light ? ToyKit.Rgb(178, 156, 108) : ToyKit.Rgb(168, 146, 100);
                Vector3 a = new Vector3(x * Cell - half, 0.0025f, z * Cell - half);
                mesh.Quad(a, a + Vector3.forward * Cell, a + new Vector3(Cell, 0f, Cell), a + Vector3.right * Cell, color);
            }
            return mesh;
        }

        private static void Monke(ToyMesh mesh, Vector3 at, float size, Color32 shirt)
        {
            mesh.At(at);
            mesh.Ball(new Vector3(0f, 0.017f, 0f) * size, new Vector3(0.0105f, 0.012f, 0.0085f) * size, fur, 6, 10);
            mesh.Tube(new Vector3(0f, 0.012f, 0f) * size, new Vector3(0f, 0.022f, 0f) * size, 0.0112f * size, 0.0104f * size, shirt, 10, caps: false);
            mesh.Ball(new Vector3(0f, 0.034f, 0.001f) * size, new Vector3(0.0085f, 0.0085f, 0.008f) * size, fur, 6, 10);
            mesh.Ball(new Vector3(0f, 0.032f, 0.0062f) * size, new Vector3(0.006f, 0.0052f, 0.0038f) * size, skin, 5, 8);
            foreach (float side in new[] { -1f, 1f })
            {
                mesh.Ball(new Vector3(side * 0.0028f, 0.0362f, 0.0076f) * size, Vector3.one * 0.0014f * size, dark, 4, 6);
                mesh.Tube(new Vector3(side * 0.01f, 0.023f, 0f) * size, new Vector3(side * 0.0165f, 0.012f, 0.005f) * size, 0.0042f * size, 0.0036f * size, fur, 6);
                mesh.Tube(new Vector3(side * 0.0055f, 0.009f, 0f) * size, new Vector3(side * 0.006f, 0f, 0.001f) * size, 0.0045f * size, 0.005f * size, fur, 6);
            }
        }

        public static ToyMesh Soldier(ToyMesh mesh, int kind, int side)
        {
            Color32 shirt = side == 0 ? ToyKit.Rgb(220, 58, 52) : ToyKit.Rgb(56, 118, 226);
            Vector3 hand = new Vector3(0.0165f, 0.012f, 0.006f);
            switch (kind)
            {
                case ArmyBattle.Clubber:
                    Monke(mesh, Vector3.zero, 1f, shirt);
                    return mesh.Tube(hand, hand + new Vector3(0.004f, 0.02f, 0.008f), 0.0016f, 0.0045f, wood, 7);
                case ArmyBattle.Spear:
                    Monke(mesh, Vector3.zero, 1f, shirt);
                    mesh.Tube(hand + new Vector3(0f, 0f, -0.018f), hand + new Vector3(0f, 0.006f, 0.036f), 0.0012f, 0.0012f, wood, 6);
                    return mesh.Tube(hand + new Vector3(0f, 0.006f, 0.036f), hand + new Vector3(0f, 0.0075f, 0.047f), 0.003f, 0.0002f, metal, 5);
                case ArmyBattle.Shield:
                    Monke(mesh, Vector3.zero, 1.08f, shirt);
                    mesh.At(new Vector3(-0.003f, 0.0175f, 0.0155f)).Box(Vector3.zero, new Vector3(0.027f, 0.032f, 0.003f), shirt).Box(Vector3.forward * 0.0015f, new Vector3(0.005f, 0.026f, 0.003f), metal).Box(Vector3.forward * 0.0015f, new Vector3(0.021f, 0.005f, 0.003f), metal);
                    return mesh.At(Vector3.zero).Box(hand + new Vector3(0.002f, 0.008f, 0.004f), new Vector3(0.0022f, 0.02f, 0.0034f), metal);
                case ArmyBattle.Archer:
                    Monke(mesh, Vector3.zero, 0.94f, shirt);
                    mesh.At(new Vector3(-0.015f, 0.014f, 0.009f));
                    for (int i = 0; i < 6; i++)
                    {
                        Vector3 Bow(int at) => new Vector3(0f, Mathf.Sin((at - 3) * 0.42f) * 0.018f, Mathf.Cos((at - 3) * 0.42f) * 0.012f - 0.005f);
                        mesh.Tube(Bow(i), Bow(i + 1), 0.0013f, 0.0013f, wood, 5);
                        if (i == 0)
                            mesh.Tube(Bow(0), Bow(6), 0.0004f, 0.0004f, metal, 4);
                    }
                    return mesh.At(new Vector3(0.002f, 0.02f, -0.0105f), new Vector3(0f, 0f, -18f)).Tube(Vector3.down * 0.01f, Vector3.up * 0.01f, 0.0035f, 0.0035f, wood, 7);
                case ArmyBattle.Bomber:
                    Monke(mesh, Vector3.zero, 0.94f, shirt);
                    mesh.At(new Vector3(0f, 0.052f, 0.001f)).Ball(Vector3.zero, Vector3.one * 0.0115f, dark, 7, 10).Tube(Vector3.up * 0.01f, Vector3.up * 0.015f, 0.003f, 0.003f, metal, 6);
                    return mesh.Ball(Vector3.up * 0.0175f, Vector3.one * 0.002f, ToyKit.Rgb(255, 190, 60), 4, 6, true);
                case ArmyBattle.Rider:
                    Monke(mesh, new Vector3(0f, 0.019f, -0.002f), 0.9f, shirt);
                    mesh.At(Vector3.zero).Ball(new Vector3(0f, 0.019f, 0f), new Vector3(0.0095f, 0.009f, 0.021f), ToyKit.Rgb(236, 176, 168), 6, 10).Ball(new Vector3(0f, 0.023f, 0.022f), new Vector3(0.0075f, 0.0075f, 0.0085f), ToyKit.Rgb(236, 176, 168), 6, 10).Tube(new Vector3(0f, 0.022f, 0.029f), new Vector3(0f, 0.022f, 0.032f), 0.0032f, 0.0032f, ToyKit.Rgb(214, 138, 134), 7);
                    foreach (float x in new[] { -0.006f, 0.006f })
                        foreach (float z in new[] { -0.012f, 0.012f })
                            mesh.Tube(new Vector3(x, 0.014f, z), new Vector3(x, 0f, z), 0.0032f, 0.0026f, ToyKit.Rgb(214, 138, 134), 6);
                    return mesh.Tube(new Vector3(0.014f, 0.03f, -0.006f), new Vector3(0.014f, 0.032f, 0.05f), 0.0016f, 0.0006f, metal, 6);
                case ArmyBattle.Catapult:
                    mesh.Box(new Vector3(0f, 0.01f, 0f), new Vector3(0.026f, 0.005f, 0.05f), wood);
                    foreach (float x in new[] { -0.0155f, 0.0155f })
                    {
                        foreach (float z in new[] { -0.018f, 0.018f })
                            mesh.Tube(new Vector3(x - 0.002f, 0.009f, z), new Vector3(x + 0.002f, 0.009f, z), 0.009f, 0.009f, ToyKit.Rgb(96, 62, 36), 10);
                        mesh.Tube(new Vector3(x * 0.7f, 0.011f, 0.006f), new Vector3(x * 0.7f, 0.032f, 0.01f), 0.002f, 0.002f, wood, 5);
                    }
                    mesh.Tube(new Vector3(-0.012f, 0.031f, 0.01f), new Vector3(0.012f, 0.031f, 0.01f), 0.0022f, 0.0022f, shirt, 6);
                    mesh.Tube(new Vector3(0f, 0.014f, 0.014f), new Vector3(0f, 0.036f, -0.022f), 0.0024f, 0.0018f, wood, 6);
                    return mesh.Ball(new Vector3(0f, 0.041f, -0.0235f), Vector3.one * 0.0065f, ToyKit.Rgb(120, 120, 124), 5, 8);
                default:
                    Monke(mesh, Vector3.zero, 2.1f, shirt);
                    return mesh.At(Vector3.zero).Tube(hand * 2.1f, hand * 2.1f + new Vector3(0.01f, 0.034f, 0.014f), 0.004f, 0.0095f, wood, 8).Ball(new Vector3(0f, 0.085f, 0f), new Vector3(0.0165f, 0.008f, 0.0155f), metal, 5, 10);
            }
        }
    }

    /// <summary>Shows a battle. It works the fight out again from the two armies, nothing of it is sent.</summary>
    public sealed class ArmyView
    {
        private const int Lying = 24;

        private sealed class Man
        {
            public Transform transform;
            public Vector3 from, to;
            public float turn, wanted;
            public int died = -1;
        }

        private readonly Transform root;
        private readonly List<Man> men = new List<Man>();
        private readonly List<Transform> shots = new List<Transform>();
        private ArmyBattle battle;
        private int round, seed;
        private float time, soundAt;

        public ArmyView(Transform table)
        {
            root = new GameObject("Armies").transform;
            root.SetParent(table, false);
        }

        public void Remove() => Object.Destroy(root.gameObject);

        private Transform Make(string look)
        {
            GameObject made = new GameObject(look);
            made.transform.SetParent(root, false);
            made.AddComponent<MeshFilter>().sharedMesh = TableArt.MeshOf(look);
            MeshRenderer renderer = made.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = ToyKit.Solid;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return made.transform;
        }

        private void Begin(ArmyRules rules)
        {
            foreach (Man man in men)
                Object.Destroy(man.transform.gameObject);
            men.Clear();
            round = rules.Round;
            seed = rules.Seed;
            time = 0f;
            battle = new ArmyBattle(rules.Army, seed);
            foreach (ArmyBattle.Unit unit in battle.Units)
            {
                Man man = new Man { transform = Make("army" + (unit.side * 10 + unit.kind)), turn = unit.side * 180f, wanted = unit.side * 180f };
                man.from = man.to = ArmyArt.Spot(unit.x, unit.y);
                men.Add(man);
            }
        }

        private void Step()
        {
            battle.Step();
            for (int i = 0; i < men.Count; i++)
            {
                ArmyBattle.Unit unit = battle.Units[i];
                Man man = men[i];
                man.from = man.to;
                man.to = ArmyArt.Spot(unit.x, unit.y);
                if (unit.health <= 0)
                {
                    if (man.died < 0)
                    {
                        man.died = battle.Tick;
                        if (unit.kind == ArmyBattle.Bomber && unit.struck == battle.Tick)
                            Boom(man.to, 1f);
                    }
                    continue;
                }
                if (unit.target >= 0)
                {
                    ArmyBattle.Unit enemy = battle.Units[unit.target];
                    if (enemy.x != unit.x || enemy.y != unit.y)
                        man.wanted = Mathf.Atan2(enemy.x - unit.x, enemy.y - unit.y) * Mathf.Rad2Deg;
                }
                if (unit.struck == battle.Tick && Time.unscaledTime > soundAt)
                {
                    soundAt = Time.unscaledTime + 0.09f;
                    bool bow = unit.kind == ArmyBattle.Archer, thrown = unit.kind == ArmyBattle.Catapult;
                    ToyWorld.Play(bow ? "twang" : thrown ? "swing" : unit.kind == ArmyBattle.Clubber || unit.kind == ArmyBattle.Giant ? "thud" : "clang", root.TransformPoint(man.to), unit.kind == ArmyBattle.Giant ? 0.3f : 0.14f, bow || thrown ? 1.3f : 1.5f, SharedSounds.Tables);
                }
            }
            foreach (ArmyBattle.Shot shot in battle.Shots)
                if (shot.kind == ArmyBattle.Catapult && shot.land == battle.Tick + 1)
                    Boom(ArmyArt.Spot(shot.toX, shot.toY), 0.8f);
        }

        private void Boom(Vector3 at, float size)
        {
            Vector3 world = root.TransformPoint(at);
            float scale = root.lossyScale.x * size;
            for (int i = 0; i < 6; i++)
                ToyWorld.Puff(world + UnityEngine.Random.insideUnitSphere * (0.03f * scale), Vector3.up * (0.12f * scale), i < 3 ? new Color(1f, 0.6f, 0.2f, 0.8f) : new Color(0.5f, 0.46f, 0.42f, 0.6f), 0.09f * scale, 0.5f);
            ToyWorld.Play("explosion", world, 0.16f, 1.7f, SharedSounds.Tables);
        }

        public void Update(ArmyRules rules)
        {
            bool show = rules.Phase != ArmyRules.Placing;
            if (root.gameObject.activeSelf != show)
                root.gameObject.SetActive(show);
            if (!show)
            {
                battle = null;
                return;
            }
            if (battle == null || round != rules.Round || seed != rules.Seed)
                Begin(rules);

            const float step = 1f / ArmyBattle.PerSecond;
            time += Mathf.Min(Time.deltaTime, 0.25f);
            // Whoever came late runs through what they missed
            int behind = rules.Clock - battle.Tick, most = behind > 20 ? 60 : 6;
            while (most-- > 0 && !battle.Over && (time >= step || behind > 20 && battle.Tick < rules.Clock))
            {
                time = Mathf.Max(0f, time - step);
                Step();
            }
            if (battle.Over && time >= step)
            {
                time = 0f;
                battle.Tick++;
                foreach (Man man in men)
                    man.from = man.to;
            }

            float part = Mathf.Clamp01(time / step), now = battle.Tick + part, blend = 1f - Mathf.Exp(-10f * Time.deltaTime);
            for (int i = 0; i < men.Count; i++)
            {
                Man man = men[i];
                ArmyBattle.Unit unit = battle.Units[i];
                float down = man.died < 0 ? 0f : now - man.died;
                if (down > Lying)
                {
                    if (man.transform.gameObject.activeSelf)
                        man.transform.gameObject.SetActive(false);
                    continue;
                }
                man.turn = Mathf.LerpAngle(man.turn, man.wanted, blend);
                Vector3 at = Vector3.Lerp(man.from, man.to, part);
                if (man.died >= 0)
                {
                    man.transform.SetLocalPositionAndRotation(at + Vector3.up * (0.006f - Mathf.Max(0f, down - 16f) * 0.003f), Quaternion.Euler(0f, man.turn, 0f) * Quaternion.Euler(Mathf.Min(1f, down / 5f) * -88f, 0f, 0f));
                    continue;
                }
                bool walking = (man.to - man.from).sqrMagnitude > 1e-7f, won = battle.Over && battle.Winner == unit.side;
                float hit = Mathf.Clamp01(1f - (now - unit.struck) / 7f), beat = now * 0.9f + i * 1.7f;
                at.y += won ? Mathf.Abs(Mathf.Sin(beat * 0.5f)) * 0.014f : walking ? Mathf.Abs(Mathf.Sin(beat)) * 0.004f : 0f;
                man.transform.SetLocalPositionAndRotation(at, Quaternion.Euler(0f, man.turn, 0f) * Quaternion.Euler(Mathf.Sin(hit * Mathf.PI) * (unit.kind == ArmyBattle.Catapult ? -12f : 32f), 0f, walking ? Mathf.Sin(beat) * 9f : 0f));
            }

            for (int i = 0; i < Mathf.Max(shots.Count, battle.Shots.Count); i++)
            {
                if (i == shots.Count)
                    shots.Add(Make("arrow"));
                bool used = i < battle.Shots.Count;
                if (shots[i].gameObject.activeSelf != used)
                    shots[i].gameObject.SetActive(used);
                if (!used)
                    continue;
                ArmyBattle.Shot shot = battle.Shots[i];
                bool rock = shot.kind == ArmyBattle.Catapult;
                shots[i].GetComponent<MeshFilter>().sharedMesh = TableArt.MeshOf(rock ? "rock" : "arrow");
                float way = Mathf.Clamp01((now - shot.start) / (shot.land - shot.start));
                Vector3 from = ArmyArt.Spot(shot.fromX, shot.fromY), to = ArmyArt.Spot(shot.toX, shot.toY);
                float high = (to - from).magnitude * (rock ? 0.45f : 0.22f);
                Vector3 flat = to - from, slope = flat + Vector3.up * (high * 4f * (1f - 2f * way));
                shots[i].SetLocalPositionAndRotation(Vector3.Lerp(from, to, way) + Vector3.up * (0.022f * (1f - way) + 0.008f + high * 4f * way * (1f - way)), slope.sqrMagnitude > 1e-8f ? Quaternion.LookRotation(slope) : Quaternion.identity);
            }
        }
    }

    public sealed partial class GameTable
    {
        private const int Shelf = 100;
        private ArmyView armies;
        private int soldier;

        private void MoveArmies()
        {
            if (playing && shown is ArmyRules rules)
                (armies ??= new ArmyView(root.transform)).Update(rules);
            else if (armies != null)
            {
                armies.Remove();
                armies = null;
            }
        }

        private static Vector3 ArmyCell(int cell, int seat)
        {
            ArmyBattle.Place(seat, cell, out int x, out int y);
            return ArmyArt.Spot(x, y);
        }

        private string DrawArmies(ArmyRules game)
        {
            view.Put(900, "field", Vector3.zero);
            GiveUp();
            int seat = Seat;
            if (game.Phase != ArmyRules.Placing || game.Over)
                return null;
            if (seat < 0)
                return "The players are placing their armies";

            Quaternion side = SeatTurn(seat);
            bool open = !game.Ready[seat];
            int left = game.Left(seat);
            for (int cell = 0; cell < ArmyBattle.Cells; cell++)
            {
                Vector3 at = ArmyCell(cell, seat);
                int thing = game.Army[seat][cell];
                if (thing > 0)
                    view.Put(cell, "army" + (seat * 10 + thing - 1), at, side, open ? 0.035f : 0f);
                else if (open && left >= ArmyRules.Price(soldier + 1))
                    view.Spot(cell, at, new Vector3(ArmyArt.Cell * 0.42f, 0.012f, ArmyArt.Cell * 0.42f), true);
            }
            Button(0, open ? "Ready" : "Not Ready", () => Act(6), left < game.Coins);
            if (!open)
                return $"Waiting for {Name(1 - seat)}";

            for (int i = 0; i < ArmyBattle.Kinds.Length; i++)
            {
                Vector3 at = side * new Vector3((i - 3.5f) * 0.069f, 0.003f, -0.44f);
                bool can = left >= ArmyBattle.Kinds[i].price;
                view.Put(Shelf + i, "army" + (seat * 10 + i), at, side, can ? 0.035f : 0f, can ? 1f : 0.7f);
                if (i == soldier)
                    view.Put(Shelf + 50, "glowring", at + Vector3.up * 0.001f, size: 0.6f);
                view.Label(at + side * new Vector3(0f, 0.004f, -0.042f), $"{ArmyBattle.Kinds[i].name}\n{ArmyBattle.Kinds[i].price}", 0.12f, can ? Color.white : new Color(0.7f, 0.7f, 0.7f));
            }
            Button(1, "Random", () => Act(5, UnityEngine.Random.Range(0, int.MaxValue)));
            Button(2, "Clear", () => Act(4));
            return $"Round {game.Round}, {left} coins left. Carry soldiers onto your half with trigger,\nor touch a square for another {ArmyBattle.Kinds[soldier].name}. Then press Ready";
        }

        private void DropArmy(ArmyRules game, int id, Vector3 at)
        {
            int seat = Seat;
            if (seat < 0 || game.Phase != ArmyRules.Placing)
                return;
            Vector3 local = Quaternion.Inverse(SeatTurn(seat)) * at;
            int column = Mathf.FloorToInt(local.x / ArmyArt.Cell + 6f), row = -1 - Mathf.FloorToInt(local.z / ArmyArt.Cell + 1f);
            bool inside = column >= 0 && column < ArmyBattle.Wide && row >= 0 && row < ArmyBattle.Rows;
            int cell = row * ArmyBattle.Wide + column;
            if (id >= Shelf)
            {
                soldier = Mathf.Clamp(id - Shelf, 0, ArmyBattle.Kinds.Length - 1);
                dirty = true;
                if (inside)
                    Act(0, cell, soldier + 1);
            }
            else if (inside)
                Act(2, id, cell);
            else
                Act(3, id);
        }
    }
}
