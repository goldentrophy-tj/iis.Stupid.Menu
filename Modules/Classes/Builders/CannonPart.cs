/*
 * ii's Stupid Menu  Modules/Classes/Builders/CannonPart.cs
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
using iiMenu.Core;
using UnityEngine;

namespace iiMenu.Modules.Classes.Builders
{
    /// <summary>The moving parts of one cannon.</summary>
    public sealed class CannonPart
    {
        public const float LongFuse = 3f, ShortFuse = 0.5f;
        private const float TurnSpeed = 150f, Cooldown = 1.2f;

        private readonly BuildThing thing;
        private readonly Transform pivot, cord, line, fuse;
        private float yaw, pitch, boomAt, readyAt, sparkAt;

        public CannonPart(BuildThing thing)
        {
            this.thing = thing;
            pivot = BuildModels.Cannon(thing.root);
            cord = BuildModels.Cord(thing.root).transform;
            line = BuildModels.String(thing.root).transform;
            fuse = new GameObject("Fuse").transform;
            fuse.SetParent(pivot, false);
            fuse.localPosition = BuildModels.FuseSpot;
            cord.localPosition = BuildModels.CordSpot;
            (yaw, pitch) = (thing.record.to.x, thing.record.to.y);
            Pose();
        }

        private float Size => thing.record.size;
        public bool Lit => boomAt > 0f;
        public Vector3 Way => pivot.forward;
        public Vector3 Pivot => pivot.position;
        public Vector3 Muzzle => pivot.position + Way * (BuildModels.BarrelLength * Size);
        public Vector3 Handle => pivot.TransformPoint(BuildModels.HandleSpot);
        public Vector3 CordRest => thing.root.TransformPoint(BuildModels.CordSpot);

        public void Turn(Vector3 aim) => thing.record.to = aim;

        public void Light(float seconds)
        {
            if (Lit || Time.time < readyAt)
                return;
            boomAt = Time.time + Mathf.Max(seconds, 0.05f);
            ToyWorld.PlayOn(fuse, "buildersfuse", 0.7f);
        }

        /// <summary>Hangs the cord where a hand pulls it.</summary>
        public void Pull(Vector3 place) => cord.position = place;

        public void Update(float delta)
        {
            float oldYaw = yaw, oldPitch = pitch;
            yaw = Mathf.MoveTowardsAngle(yaw, thing.record.to.x, TurnSpeed * delta);
            pitch = Mathf.MoveTowards(pitch, thing.record.to.y, TurnSpeed * delta);
            if (yaw != oldYaw || pitch != oldPitch)
                Pose();
            if (HumanCannon.Pulled != thing)
                cord.localPosition = Vector3.Lerp(cord.localPosition, BuildModels.CordSpot, 1f - Mathf.Exp(-14f * delta));
            Vector3 top = pivot.TransformPoint(BuildModels.PegSpot), down = cord.position - top;
            if (down.sqrMagnitude > 0.000001f)
                line.SetPositionAndRotation(top, Quaternion.LookRotation(down));
            line.localScale = new Vector3(1f, 1f, down.magnitude / Size);

            if (!Lit)
                return;
            if (Time.time > sparkAt)
            {
                sparkAt = Time.time + 0.03f;
                ToyWorld.Sparks(fuse.position, Vector3.up, new Color(1f, 0.85f, 0.4f), 2, 1.3f * Size, 0.016f * Size, 0.3f);
            }
            if (Time.time >= boomAt)
                Boom();
        }

        private void Pose()
        {
            thing.root.rotation = Quaternion.Euler(0f, yaw, 0f);
            pivot.localRotation = Quaternion.Euler(-pitch, 0f, 0f);
        }

        private void Boom()
        {
            boomAt = 0f;
            readyAt = Time.time + Cooldown;
            ToyWorld.Hush(fuse);
            Vector3 muzzle = Muzzle, way = Way;
            ToyWorld.Play("explosion", muzzle, 0.9f, 0.8f);
            ToyWorld.Shake(muzzle, 0.5f, 14f * Size);
            Color smoke = new Color(0.85f, 0.83f, 0.8f, 0.7f), fire = new Color(1f, 0.7f, 0.3f, 0.9f);
            for (int i = 0; i < 18; i++)
                ToyWorld.Puff(muzzle, (way * Random.Range(1.5f, 7f) + Random.insideUnitSphere * 1.4f) * Size, smoke, Random.Range(0.35f, 0.9f) * Size, Random.Range(0.9f, 2f));
            for (int i = 0; i < 5; i++)
                ToyWorld.Puff(muzzle, (way * 3f + Random.insideUnitSphere) * Size, fire, 0.6f * Size, 0.18f);
            ToyWorld.Sparks(muzzle, way, new Color(1f, 0.8f, 0.4f), 20, 7f * Size, 0.03f * Size, 0.6f);
            HumanCannon.Boomed(thing);
        }

        public void Remove()
        {
            ToyWorld.Hush(fuse);
            HumanCannon.Gone(thing);
        }
    }
}
