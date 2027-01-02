/*
 * ii's Stupid Menu  Modules/Classes/Pets/PetPerch.cs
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

using iiMenu.Modules.Classes.Anime;
using iiMenu.Modules.Classes.Toys;
using iiMenu.Core;
using System.Collections.Generic;
using UnityEngine;

namespace iiMenu.Modules.Classes.Pets
{
    /// <summary>Puts pets on the shoulders and the head of a rig. A spot is 0 for none, 1 for the left shoulder, 2 for the right one and 3 for the head.</summary>
    public static class PetPerch
    {
        private sealed class Rider
        {
            public AnimeThing pet;
            public VRRig rig;
            public Transform body;
            public int spot, frame;
            public float size, on;
            public Vector3 from;
            public Quaternion turned;
        }

        public const float HopSeconds = 0.35f;

        public static readonly string[] Spots = { "Floor", "Left Shoulder", "Right Shoulder", "Head" };
        /// <summary>Where the setting puts your pet, and where it is now.</summary>
        public static int Wanted, Spot;

        private static readonly List<Rider> riders = new List<Rider>();
        private static Vector3 eye;
        private static int over;

        /// <summary>The size of a pet on a player of size 1. It has to leave room for the head and the view.</summary>
        public static float Fit(int spot, float size) => spot == 0 ? size : Mathf.Min(size, spot == 3 ? 0.75f : 0.62f);

        /// <summary>Goes from the size it has to the one that fits where it is.</summary>
        public static float Grow(float size, float full) =>
            Mathf.MoveTowards(Mathf.Lerp(size, Fit(Spot, full), 1f - Mathf.Exp(-9f * Time.deltaTime)), Fit(Spot, full), 0.1f * Time.deltaTime);

        private static void Seat(VRRig rig, Transform body, int spot, out Vector3 position, out Quaternion rotation)
        {
            Transform bone = spot == 3 ? rig.headMesh.transform : body;
            float side = spot == 1 ? -1f : 1f;
            rotation = bone.rotation * (spot == 3 ? Quaternion.Euler(7.6f, 0f, 0f) : Quaternion.Euler(7.6f, side * 12f, side * -9f));
            position = bone.position + bone.rotation * (spot == 3 ? new Vector3(0f, 0.248f, -0.01f) : new Vector3(side * 0.21f, -0.02f, -0.065f)) * rig.scaleFactor;
        }

        private static Transform BodyOf(VRRig rig)
        {
            GorillaIK arms = rig.GetComponent<GorillaIK>();
            return arms != null && arms.bodyBone != null ? arms.bodyBone : rig.transform;
        }

        /// <summary>Keeps a pet on a rig for this frame. Call it every frame, it is let go when you stop.</summary>
        public static void Put(AnimeThing pet, VRRig rig, int spot, float size)
        {
            if (pet?.Pet == null || rig == null || rig.headMesh == null || spot < 1 || spot > 3)
                return;
            Rider rider = riders.Find(one => one.pet == pet);
            if (rider == null)
            {
                if (riders.Count == 0)
                    Application.onBeforeRender += Place;
                riders.Add(rider = new Rider { pet = pet });
            }
            if (rider.rig != rig || rider.spot != spot)
            {
                (rider.rig, rider.spot, rider.body, rider.on) = (rig, spot, BodyOf(rig), 0f);
                Seat(rig, rider.body, spot, out Vector3 seat, out Quaternion turn);
                rider.from = Quaternion.Inverse(turn) * (pet.Position - seat);
                rider.turned = Quaternion.Inverse(turn) * pet.Rotation;
            }
            rider.on = Mathf.MoveTowards(rider.on, 1f, Time.deltaTime / HopSeconds);
            rider.size = Fit(spot, size / Mathf.Max(rig.scaleFactor, 0.01f)) * rig.scaleFactor;
            rider.frame = Time.frameCount;
            pet.Pet.Perch = spot;
        }

        // The rig only gets where it is drawn at the end of the frame
        [BeforeRenderOrder(-100)]
        private static void Place()
        {
            for (int i = riders.Count - 1; i >= 0; i--)
            {
                Rider rider = riders[i];
                bool gone = !rider.pet.Alive || rider.rig == null || rider.body == null;
                if (gone || rider.frame < Time.frameCount)
                {
                    rider.pet.Pet.Perch = 0;
                    riders.RemoveAt(i);
                    continue;
                }
                Seat(rider.rig, rider.body, rider.spot, out Vector3 seat, out Quaternion turn);
                float on = Mathf.SmoothStep(0f, 1f, rider.on), hop = Mathf.Sin(on * Mathf.PI) * 0.12f * rider.rig.scaleFactor;
                Move(rider.pet, seat + turn * (rider.from * (1f - on)) + Vector3.up * hop, turn * Quaternion.Slerp(rider.turned, Quaternion.identity, on), rider.size);
            }
            if (riders.Count == 0)
                Application.onBeforeRender -= Place;
            eye = ToyPlayer.Camera.position;
        }

        private static void Move(AnimeThing pet, Vector3 position, Quaternion rotation, float size)
        {
            if (pet.Guest)
                pet.Lead(position, rotation, size);
            else
                pet.Set(position, rotation, size);
        }

        /// <summary>A pet on four legs lies on its belly, with the front legs down in front and the back legs down behind.</summary>
        public static void Drape(float on, float sleep, float age, Transform body, Vector3 belly, Transform head, Transform[] legs)
        {
            float awake = on * (1f - sleep);
            body.localPosition = Vector3.Lerp(body.localPosition, belly + Vector3.down * 0.02f, on);
            head.localRotation *= Quaternion.Euler(-6f * awake, Mathf.Sin(age * 0.37f) * Mathf.Sin(age * 0.9f) * 38f * awake, 0f);
            for (int i = 0; i < 4; i++)
            {
                bool front = i < 2;
                Quaternion hang = Quaternion.Euler((front ? -46f : 22f) + Mathf.Sin(age * 1.4f + i * 1.9f) * 4f * (1f - sleep), 0f, (i % 2 == 0 ? -1f : 1f) * 6f);
                legs[i].localRotation = Quaternion.Slerp(legs[i].localRotation, hang, on);
            }
        }

        /// <summary>Your hands have moved since your pet was placed, so it has to come along before they can grab or rub it.</summary>
        public static void Keep(AnimeThing pet)
        {
            if (pet.Pet != null && pet.Pet.Perch != 0)
                pet.Set(pet.Position + ToyPlayer.Camera.position - eye, pet.Rotation, pet.Size);
        }

        /// <summary>Which of your spots a pet in your hands is at.</summary>
        public static int At(AnimeThing pet, Vector3 hand)
        {
            VRRig rig = References.LocalRig;
            if (pet.Pet == null || rig == null || rig.headMesh == null)
                return 0;
            Transform body = BodyOf(rig);
            Vector3 middle = pet.Pet.HasHandles ? new Vector3(0f, 0.2f, 0f) : pet.Pet.Ribs, held = pet.Position + pet.Rotation * middle * pet.Size;
            float scale = rig.scaleFactor, reach = 0.17f * scale + 0.05f * Mathf.Min(pet.Size, 1.5f * scale);
            int best = 0;
            for (int spot = 1; spot < 4; spot++)
            {
                Seat(rig, body, spot, out Vector3 seat, out Quaternion turn);
                seat += turn * middle * (Fit(spot, pet.Size / scale) * scale);
                float away = Mathf.Min(Vector3.Distance(held, seat), Vector3.Distance(hand, seat));
                if (away > reach)
                    continue;
                reach = away;
                best = spot;
            }
            return best;
        }

        /// <summary>Your hands tick when the pet they hold comes to a spot. Mode is 0 for both hands, 1 for the left and 2 for the right.</summary>
        public static void Carry(AnimeThing pet, Vector3 hand, int mode)
        {
            Spot = 0;
            int at = At(pet, hand);
            if (at != 0 && at != over)
                for (int i = 1; i < 3; i++)
                    if (mode == 0 || mode == i)
                        ToyPlayer.Vibrate(i == 1, 0.3f, 0.05f);
            over = at;
        }

        /// <summary>You let go of your pet. It only stays if it was put there and not thrown.</summary>
        public static bool Release(AnimeThing pet, Vector3 hand, float speed)
        {
            over = 0;
            Spot = speed < 1.5f ? At(pet, hand) : 0;
            return Spot != 0;
        }
    }
}
