/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/VbGame.cs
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
using iiMenu.Modules.Classes.Minecraft.Ground;
using iiMenu.Modules.Classes.Minecraft.Mobs;
using iiMenu.Modules.Classes.Minecraft.Play;
using iiMenu.Modules.Classes.Toys;
using iiMenu.Libraries.Interface;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minecraft
{
    /// <summary>Turns the parts of Minecraft on and off together and runs the world while this PC hosts it.</summary>
    public static class VbGame
    {
        private const string User = "Minecraft";
        private const float Step = 0.1f;
        private const float SignDelay = 0.5f, SignLeast = 1f;
        private static float ticked, busySince = float.MaxValue, signAt;
        private static bool opened, signed;
        /// <summary>Makes the long lists of blocks and items, which takes too long for the main thread. Nothing else of Minecraft is touched before that.</summary>
        private static Task lists;
        private static bool started;

        public static bool On { get; private set; }

        public static void Enable()
        {
            On = true;
            lists = Task.Run(() => RuntimeHelpers.RunClassConstructor(typeof(VbData).TypeHandle));
            ShowSign(true, 0f);
        }

        private static void Start()
        {
            lists.Wait();
            started = true;
            VbWorld.Full = what => ToyPlayer.Error($"Your Minecraft world is full, it has too many {what}.");
            VbWorld.Cleared += OnCleared;
            OnCleared();
            ticked = Time.time;
            ToyWorld.Use(User);
            VbWorld.MapSolid = VbMesh.MapSolid;
            VbMesh.Enable();
            VbGround.Enable();
            VbPlayer.Enable();
            VbPlantTouch.Enable();
            VbHud.Enable();
            VbEnchantingPlay.Enable();
            VbBrewingPlay.Enable();
            VbVillagePlay.Enable();
            VbRedstoneShow.Enable();
            VbMobs.Enable();
            VbEndPlay.Enable();
            VbVehiclesPlay.Enable();
            VbSave.Enable();
            if (!VbNet.Off)
                VbNet.Enable();
        }

        public static void Disable()
        {
            busySince = float.MaxValue;
            signed = false;
            Notifications.information.Remove(User);
            if (!started)
            {
                On = false;
                return;
            }
            started = false;
            VbWorld.Cleared -= OnCleared;
            VbNetherPlay.Disable();
            VbTravel.Disable();
            VbNet.Disable();
            VbSave.Disable();
            On = false;
            VbVehiclesPlay.Disable();
            VbEndPlay.Disable();
            VbMobs.Disable();
            VbRedstoneShow.Disable();
            VbVillagePlay.Disable();
            VbBrewingPlay.Disable();
            VbEnchantingPlay.Disable();
            VbHud.Disable();
            VbPlayer.Disable();
            VbPlantTouch.Disable();
            VbWorld.Clear();
            VbGround.Disable();
            VbMesh.Disable();
            VbWorld.MapSolid = _ => false;
            ToyWorld.Drop(User);
        }

        private static void OnCleared() => opened = true;

        /// <summary>A world or a map is still on its way. What changes while you play does not count.</summary>
        private static bool Loading
        {
            get
            {
                if (!ToyPlayer.Ready || !ToyWorld.Exists)
                    return false;
                bool coming = VbTiles.Loading || VbSave.Loading || VbNet.Joining || VbTravel.Going || VbGround.Reading;
                return opened = coming || opened && VbTiles.Ready && (VbMesh.Building || VbGround.Digging);
            }
        }

        /// <summary>If the sign is there now. It waits a moment first, and then stays long enough to be read.</summary>
        internal static bool Sign(bool loading, float now, float delay)
        {
            busySince = loading ? Mathf.Min(busySince, now) : float.MaxValue;
            if (signed)
                signed = loading || now < signAt + SignLeast;
            else if (loading && now >= busySince + delay)
            {
                signed = true;
                signAt = now;
            }
            return signed;
        }

        private static void ShowSign(bool loading, float delay)
        {
            if (Sign(loading, Time.unscaledTime, delay))
                Notifications.information[User] = "Loading terrain";
            else
                Notifications.information.Remove(User);
        }

        public static void Update()
        {
            if (!started)
            {
                if (!lists.IsCompleted)
                    return;
                Start();
            }
            ShowSign(Loading, SignDelay);
            if (!ToyPlayer.Ready || !ToyWorld.Exists)
                return;
            // After a hitch it goes on from now instead of catching up
            ticked = Mathf.Max(ticked, Time.time - Step * 3f);
            while (Time.time >= ticked + Step)
            {
                ticked += Step;
                if (VbWorld.Hosting)
                    VbWorld.Tick(Step);
                else
                {
                    VbWorld.Sleep();
                    VbTnt.Tick();
                }
            }
            VbMobs.Update();
            VbPlayer.Update();
            VbTravel.Update();
            VbNetherPlay.Update();
            VbEndPlay.Update();
            VbVehiclesPlay.Update();
            VbGround.Update();
            VbMesh.Update();
            VbEnchantingPlay.Update();
            VbBrewingPlay.Update();
            VbVillagePlay.Update();
            VbHud.Update();
            VbSave.Update();
            VbNet.Update();
            VbSounds.Update();
        }

        public static void Fly()
        {
            if (started)
                VbPlayer.Fly();
        }

        /// <summary>For buttons that are pressed while it is still starting.</summary>
        private static void Finish()
        {
            if (!started)
                Start();
            VbSave.Finish();
        }

        private static bool Ready()
        {
            ToyPlayer.TurnOn(User);
            if (On)
                Finish();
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
            if (Ahead(VbMobSort.All[(int)kind].side == VbMobSide.Boss ? 8f : 4f, out Vector3 point))
                VbWorld.Do(new VbAction { kind = VbAct.SpawnMob, id = (int)kind, point = point });
            else
                ToyPlayer.Error("There is no ground in front of you.");
        }

        public static void ClearWorld()
        {
            if (!On)
                return;
            Finish();
            if (!VbWorld.Hosting)
                ToyPlayer.Error("Only the host can clear the world.");
            else
            {
                VbMobs.Clear();
                VbWorld.Clear();
            }
        }
    }
}
