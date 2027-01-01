/*
 * ii's Stupid Menu  Modules/Classes/VoxelBlocks/VoxelBlocks.cs
 * A mod menu for Gorilla Tag with over 2000+ mods
 *
 * Copyright (C) 2026  Goldentrophy Software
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

using UnityEngine;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes
{
    /// <summary>Turns the parts of VoxelBlocks on and off together and runs the world while this PC hosts it.</summary>
    public static class VoxelBlocks
    {
        private const string User = "VoxelBlocks";
        private const float Step = 0.1f;
        private static float ticked;

        public static bool On { get; private set; }

        public static void Enable()
        {
            On = true;
            ticked = Time.time;
            ToyWorld.Use(User);
            VbWorld.MapSolid = VbMesh.MapSolid;
            VbWorld.MakeDeposit = Deposit;
            VbMesh.Enable();
            VbPlayer.Enable();
            VbHud.Enable();
            VbMobs.Enable();
            VbSave.Enable();
            if (!VbNet.Off)
                VbNet.Enable();
        }

        public static void Disable()
        {
            VbNet.Disable();
            VbSave.Disable();
            On = false;
            VbMobs.Disable();
            VbHud.Disable();
            VbPlayer.Disable();
            VbWorld.Clear();
            VbMesh.Disable();
            VbWorld.MapSolid = _ => false;
            VbWorld.MakeDeposit = (_, __) => false;
            ToyWorld.Drop(User);
        }

        public static void Update()
        {
            if (!ToyPlayer.Ready || !ToyWorld.Exists)
                return;
            // After a hitch it goes on from now instead of catching up
            ticked = Mathf.Max(ticked, Time.time - Step * 3f);
            while (Time.time >= ticked + Step)
            {
                ticked += Step;
                if (VbWorld.Hosting)
                    VbWorld.Tick(Step);
            }
            VbMobs.Update();
            VbPlayer.Update();
            VbMesh.Update();
            VbHud.Update();
            VbSave.Update();
            VbNet.Update();
        }

        private static bool Ready()
        {
            ToyPlayer.TurnOn(User);
            return On && ToyPlayer.Ready;
        }

        private static bool Ahead(float far, out Vector3 point)
        {
            Vector3 way = Vector3.ProjectOnPlane(ToyPlayer.Forward, Vector3.up).normalized;
            Vector3 from = ToyPlayer.Head + Vector3.up;
            Vector3 to = from + way * far;
            if (Physics.Linecast(from, to, out RaycastHit wall, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                to = wall.point - way * 0.5f;
            bool hit = Physics.Raycast(to, Vector3.down, out RaycastHit ground, 20f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore);
            point = ground.point;
            return hit;
        }

        public static void SpawnMob(VbMobKind kind)
        {
            if (!Ready())
                return;
            if (Ahead(kind >= VbMobKind.Rootmother ? 8f : 4f, out Vector3 point))
                VbWorld.Do(new VbAction { kind = VbAct.SpawnMob, id = (int)kind, point = point });
            else
                ToyPlayer.Error("There is no ground in front of you.");
        }

        public static void Grow()
        {
            if (!Ready())
                return;
            if (Ahead(5f, out Vector3 point))
                VbWorld.Do(new VbAction { kind = VbAct.Deposit, point = point });
            else
                ToyPlayer.Error("There is no ground in front of you.");
        }

        public static void ClearWorld()
        {
            if (!On)
                return;
            if (!VbWorld.Hosting)
                ToyPlayer.Error("Only the host can clear the world.");
            else
            {
                VbMobs.Clear();
                VbWorld.Clear();
            }
        }

        /// <summary>A few root trees and boulders with veins on the ground around a point, so a bare map has something to gather.</summary>
        private static bool Deposit(VbAction action, int actor)
        {
            int made = 0;
            for (int i = 0; i < 24 && made < 7; i++)
            {
                Vector2 off = Random.insideUnitCircle * 9f;
                Vector3 above = action.point + new Vector3(off.x, 4f, off.y);
                if (!Physics.Raycast(above, Vector3.down, out RaycastHit ground, 12f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) || ground.normal.y < 0.75f || ToyWorld.TargetOf(ground.collider) != null)
                    continue;
                Vector3Int at = VbWorld.CellAt(ground.point + Vector3.up * (VbWorld.Cell * 0.6f));
                if (VbWorld.Get(at) != 0 || NearPlayer(at))
                    continue;
                if (made % 2 == 0)
                    Tree(at);
                else
                    Boulder(at);
                made++;
            }
            return made > 0;
        }

        private static bool NearPlayer(Vector3Int at)
        {
            Vector3 middle = VbWorld.Middle(at);
            foreach ((VRRig rig, string _) in ToyPlayer.Others())
                if ((rig.transform.position - middle).sqrMagnitude < 9f)
                    return true;
            return (ToyPlayer.Head - middle).sqrMagnitude < 9f;
        }

        private static void Put(Vector3Int cell, byte block)
        {
            if (VbWorld.Get(cell) == 0 && !VbWorld.MapSolid(cell))
                VbWorld.Set(cell, block);
        }

        // Leaning trunk on root feet, with flat shelves of fronds instead of one crown
        private static void Tree(Vector3Int at)
        {
            Vector3Int lean = VbWorld.Sides[new[] { 0, 1, 4, 5 }[Random.Range(0, 4)]];
            int tall = Random.Range(6, 10);
            foreach (Vector3Int side in VbWorld.Sides)
                if (side.y == 0 && side != lean)
                    Put(at + side, VbData.Heartwood);
            Vector3Int top = at;
            for (int y = 0; y < tall; y++)
            {
                Put(top, VbData.Heartwood);
                if (y % 3 == 2)
                {
                    Put(top + lean, VbData.Heartwood);
                    Shelf(top + lean, 1 + y / 3);
                    top += lean;
                }
                top += Vector3Int.up;
            }
            Shelf(top, 2);
            Put(top + Vector3Int.down - lean, VbData.Glowcap);
        }

        private static void Shelf(Vector3Int middle, int reach)
        {
            for (int x = -reach; x <= reach; x++)
                for (int z = -reach; z <= reach; z++)
                    if (x * x + z * z <= reach * reach + 1)
                        Put(middle + new Vector3Int(x, 0, z), VbData.Fronds);
        }

        private static void Boulder(Vector3Int at)
        {
            int reach = Random.Range(2, 4);
            for (int x = -reach; x <= reach; x++)
                for (int y = 0; y <= reach; y++)
                    for (int z = -reach; z <= reach; z++)
                    {
                        float far = x * x + y * y * 1.6f + z * z;
                        if (far > reach * reach + 0.5f)
                            continue;
                        float luck = Random.value;
                        bool core = far < reach * reach * 0.35f;
                        byte block = far > reach * reach * 0.8f && luck < 0.25f ? VbData.MossLoam
                            : core && luck < 0.05f ? VbData.SunstoneVein
                            : core && luck < 0.25f ? VbData.IronVein
                            : luck < 0.1f ? VbData.CopperVein
                            : luck < 0.22f ? VbData.EmberSeam
                            : luck < 0.3f ? VbData.Silt
                            : core ? VbData.Basalt : VbData.Shale;
                        Put(at + new Vector3Int(x, y, z), block);
                    }
        }
    }
}
