/*
 * ii's Stupid Menu  Modules/Classes/Gore/GoreMods.cs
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
using iiMenu.Extensions;
using iiMenu.Frontend;
using iiMenu.Libraries.Interface;
using iiMenu.Modules.Classes.Gore;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace iiMenu.Modules.Classes.Gore
{
    public static class GoreMods
    {
        public const string Category = "Gore Mods";
        private const string Engine = "Tear Dummies";

        #region Warning

        // Kept out of the menu's own settings, so sharing or importing those never answers for someone else
        private const string AcceptedKey = "iiMenu_GoreAccepted";

        private const string Warning = "<color=red>This is graphic.</color> It has blood and bodies being torn apart, and is meant for people 16 and older. Do you want to continue?";

        private static bool? accepted;
        public static bool Accepted
        {
            get => accepted ??= PlayerPrefs.GetInt(AcceptedKey, 0) == 1;
            private set
            {
                accepted = value;
                PlayerPrefs.SetInt(AcceptedKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        private static readonly Dictionary<string, Action> held = new Dictionary<string, Action>();
        private static Prompts.PromptData shown;

        public static bool Blocked(Module module) => module.graphic && !Accepted;

        /// <summary>Shows the warning, and runs this only after a Yes.</summary>
        public static void Ask(string name, Action then)
        {
            if (Accepted)
            {
                then();
                return;
            }

            // Leaving a room or closing a menu can drop a prompt without an answer
            bool asking = shown != null && Prompts.prompts.Contains(shown);
            if (!asking)
                held.Clear();
            held[name] = then;
            if (asking)
                return;

            Prompts.Prompt(Warning, ("Yes", () => Answer(true)), ("No", () => Answer(false)));
            shown = Prompts.prompts[^1];
            if (Frontend.Settings.menu == null)
                Notifications.SendFormat("yellow", "GORE", $"Open the menu to answer the warning for {name}.");
        }

        private static void Answer(bool yes)
        {
            Action[] actions = held.Values.ToArray();
            held.Clear();
            shown = null;
            if (!yes)
                return;

            Accepted = true;
            Manager.ReloadOnce(() =>
            {
                foreach (Action action in actions)
                    action();
            });
        }

        public static void AskAgain()
        {
            foreach (Module module in Manager.modules[Category])
                if (module.graphic && module.enabled)
                    Manager.Toggle(module.name);
            GoreDriver.End();
            Accepted = false;
            if (Manager.CurrentCategoryName == Category)
                Manager.CurrentCategoryName = "Fun Mods";
            Notifications.SendFormat("green", "SUCCESS", "The gore mods are off, and the warning shows again next time.");
        }

        #endregion

        #region Mods

        private static bool on;
        private static float delay;

        public static void Enable()
        {
            if (!Accepted)
                return;
            on = true;
            Looks.Load(() =>
            {
                if (on && Accepted)
                    GoreDriver.Begin();
            });
        }

        public static void Disable()
        {
            on = false;
            GoreDriver.End();
        }

        private static void Run(Action action)
        {
            if (!Accepted)
                return;
            ToyPlayer.TurnOn(Engine);
            Looks.Load(() =>
            {
                if (GoreDriver.Running && ToyPlayer.Ready)
                    action();
            });
        }

        public static void SpawnDummy() => Run(() =>
        {
            float side = (Dummies.Actors.Count % 3 + 1) % 3 * 0.9f - 0.9f;
            Vector3 spot = ToyProp.Ahead(side, 1.4f, out Vector3 forward);
            Dummies.Spawn(spot, -forward);
        });

        public static void SpawnDummyGun() =>
            GunLibrary.Aim(gunData =>
            {
                if (!Pulled(0.5f) || gunData.Ray.collider == null)
                    return;
                Vector3 spot = gunData.Ray.point, facing = Vector3.ProjectOnPlane(ToyPlayer.Head - spot, Vector3.up);
                Run(() => Dummies.Spawn(spot, facing == Vector3.zero ? Vector3.forward : facing));
            });

        public static void TearGun() =>
            GunLibrary.Aim(gunData =>
            {
                if (!Pulled(0.3f) || gunData.Ray.collider == null)
                    return;
                RaycastHit hit = gunData.Ray;
                Run(() => Rip.Instance.TearAt(hit));
            }, new GunLibrary.GunSettings { layerMask = GameObj.NoInvisLayerMask() | ToyPlayer.PropMask });

        private static bool Pulled(float wait)
        {
            if (!Accepted || !GunLibrary.GetGunInput(true) || Time.time < delay)
                return false;
            delay = Time.time + wait;
            return true;
        }

        public static void EnablePlayers()
        {
            if (Accepted)
                Run(() => { });
            Rip.RealPlayers = Accepted;
        }

        public static void DisablePlayers() => Rip.RealPlayers = false;

        public static void EnableTags()
        {
            if (Accepted)
                Run(() => { });
            TagRip.On = Accepted;
        }

        public static void DisableTags()
        {
            TagRip.On = false;
        }

        public static void EnableGuns()
        {
            if (Accepted)
                Run(() => { });
            GunGore.On = Accepted;
        }

        public static void DisableGuns() => GunGore.On = false;

        public static void ClearAll()
        {
            if (GoreDriver.Running)
                GoreDriver.ClearAll();
        }

        #endregion

        #region Settings

        private static readonly float[] amounts = { 0f, 0.4f, 1f, 1.6f, 2.5f };
        public static readonly string[] AmountNames = { "None", "Low", "Normal", "High", "Extreme" };
        private static readonly float[] times = { 10f, 30f, 60f, 120f, 300f, float.PositiveInfinity };
        public static readonly string[] TimeNames = { "10 Seconds", "30 Seconds", "1 Minute", "2 Minutes", "5 Minutes", "Forever" };

        public static void ApplyAmount(int index) => Blood.Amount = amounts[index];
        public static void ApplyTime(int index) => Splats.Life = times[index];
        public static void ApplyMost(int most) => Dummies.Most = most;

        #endregion
    }
}
