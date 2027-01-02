/*
 * ii's Stupid Menu  Modules/Classes/Cars/CarShared.cs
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

using iiMenu.Modules.Classes.Fortnite;
using iiMenu.Modules.Classes.Toys;
using iiMenu.Modules.Classes.Trials;
using iiMenu.Core;
using iiMenu.Extensions;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;
using TextMeshPro = TMPro.TextMeshPro;

namespace iiMenu.Modules.Classes.Cars
{
    /// <summary>Your car and your seat in a car game. It turns on the mods that cars need, and turns them off again when it was the one who did.</summary>
    public static class CarSeat
    {
        private static readonly List<string> turnedOn = new List<string>();
        private static Vector3 cameFrom;
        private static bool pressed, seated;

        public static FortCar Car { get; private set; }
        public static bool Driving => Car != null && FortCars.Riding == Car && FortCars.Seat == 0;

        /// <summary>A new car at that place with you at the wheel.</summary>
        public static bool Take(int kind, Vector3 position, Quaternion rotation, string buttonA)
        {
            Remove();
            if (!seated)
                cameFrom = References.BodyCollider.transform.position;
            seated = true;
            foreach (string mod in new[] { "Cars", "Fortnite Networking" })
                if (Manager.GetIndex(mod)?.enabled == false)
                {
                    Manager.Toggle(mod);
                    turnedOn.Add(mod);
                }
            if (!Fort.Car || !Fort.Alive)
                return false;
            int before = FortCars.kind;
            FortCars.kind = kind;
            FortCars.Spawn();
            FortCars.kind = before;
            Car = FortCars.All.Count > 0 ? FortCars.All[FortCars.All.Count - 1] : null;
            if (Car == null || !Car.Mine)
            {
                Car = null;
                return false;
            }
            Car.unbreakable = true;
            FortCars.ButtonA = buttonA;
            Put(position, rotation);
            FortCars.Enter(Car, 0);
            pressed = true;
            return true;
        }

        public static void Put(Vector3 position, Quaternion rotation)
        {
            Car.Body.position = position;
            Car.Body.rotation = rotation;
            Car.transform.SetPositionAndRotation(position, rotation);
            Stop();
        }

        public static void Stop()
        {
            Car.Body.linearVelocity = new Vector3(0f, Mathf.Min(0f, Car.Body.linearVelocity.y), 0f);
            Car.Body.angularVelocity = Vector3.zero;
        }

        /// <summary>True once for each press of A at the wheel. It no longer honks.</summary>
        public static bool Press()
        {
            bool held = ToyPlayer.Primary(false), now = held && !pressed;
            pressed = held;
            Car.input.horn = false;
            return now;
        }

        private static void Remove()
        {
            FortCars.ButtonA = "Horn";
            if (Car != null)
                FortCars.RemoveMine(Car);
            Car = null;
        }

        /// <summary>Takes the car away. back also brings you to where you got in.</summary>
        public static void Leave(bool back)
        {
            Remove();
            if (back && seated && ToyPlayer.Ready)
                ToyPlayer.Carry(cameFrom, Vector3.zero);
            seated = false;
            foreach (string mod in turnedOn)
                ToyPlayer.TurnOff(mod);
            turnedOn.Clear();
        }

        /// <summary>The car someone else drives, or null while nothing of it came in yet.</summary>
        public static FortCar Of(int actor)
        {
            if (actor == CarNet.Me)
                return Car;
            FortCar own = null;
            foreach (FortCar car in FortCars.All)
                if (car.Others[0] == actor)
                    return car;
                else if (car.Owner == actor)
                    own = car;
            return own;
        }
    }

    /// <summary>The lines of text at the top of your view.</summary>
    public static class CarHud
    {
        private static TextMeshPro text;

        public static void Show(string content)
        {
            if (string.IsNullOrEmpty(content))
            {
                if (text != null && text.gameObject.activeSelf)
                    text.gameObject.SetActive(false);
                return;
            }
            Transform camera = ToyPlayer.Camera;
            if (text == null)
            {
                text = TrialView.Text("iiMenu_CarHud", camera, 0.55f);
                text.alignment = TextAlignmentOptions.Top;
                text.rectTransform.pivot = new Vector2(0.5f, 1f);
                OverEverything(text);
            }
            if (text.transform.parent != camera)
                text.transform.SetParent(camera, false);
            text.transform.localPosition = new Vector3(0f, 0.36f, 1f);
            if (!text.gameObject.activeSelf)
                text.gameObject.SetActive(true);
            text.SafeSetText(content);
        }

        public static void OverEverything(TextMeshPro label)
        {
            Material over = label.fontMaterial;
            over.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
            OwnedAssets.Track(label.gameObject, over);
        }

        public static void Remove()
        {
            if (text != null)
                Object.Destroy(text.gameObject);
            text = null;
        }
    }
}
