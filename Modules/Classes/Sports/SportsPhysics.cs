/*
 * ii's Stupid Menu  Modules/Classes/Sports/SportsPhysics.cs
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
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace iiMenu.Modules.Classes.Sports
{
    /// <summary>A physics world of its own. Nothing in the game can touch it, and it only moves when it is told to.</summary>
    public sealed class SportsPhysics
    {
        private readonly string name;
        private readonly float step, gravity;
        private GameObject root;
        private PhysicsScene physics;
        private readonly Dictionary<(float, float), PhysicsMaterial> materials = new Dictionary<(float, float), PhysicsMaterial>();
        private Rigidbody[] bodies = new Rigidbody[0];
        private float time;

        public SportsPhysics(string name, float step, float gravity) => (this.name, this.step, this.gravity) = (name, step, gravity);

        public bool Running => root != null;
        public Transform Root => root.transform;

        public void Start(int count)
        {
            Stop();
            // The empty scene stays, unloading it would wake up everything in the game that listens for that
            Scene scene = SceneManager.GetSceneByName(name);
            if (!scene.IsValid())
                scene = SceneManager.CreateScene(name, new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            physics = scene.GetPhysicsScene();
            root = new GameObject(name);
            SceneManager.MoveGameObjectToScene(root, scene);
            bodies = new Rigidbody[count];
            time = 0f;
        }

        public void Stop()
        {
            if (root != null)
            {
                // Out of the physics right now and not only at the end of the frame
                root.SetActive(false);
                Object.Destroy(root);
            }
            foreach (PhysicsMaterial material in materials.Values)
                Object.Destroy(material);
            materials.Clear();
            root = null;
            bodies = new Rigidbody[0];
        }

        public T Shape<T>(Transform on, float offset, float friction, float bounce = 0f) where T : Collider
        {
            if (!materials.TryGetValue((friction, bounce), out PhysicsMaterial material))
                materials[(friction, bounce)] = material = new PhysicsMaterial { dynamicFriction = friction, staticFriction = friction * 1.1f, bounciness = bounce, frictionCombine = PhysicsMaterialCombine.Average, bounceCombine = PhysicsMaterialCombine.Maximum };
            T shape = on.gameObject.AddComponent<T>();
            shape.sharedMaterial = material;
            shape.contactOffset = offset;
            return shape;
        }

        public Transform Child(string name, Vector3 place, Quaternion turn)
        {
            Transform child = new GameObject(name).transform;
            child.SetParent(root.transform, false);
            child.SetPositionAndRotation(place, turn);
            return child;
        }

        public Rigidbody Body(int index, Transform on, float mass, float sleep)
        {
            Rigidbody body = on.gameObject.AddComponent<Rigidbody>();
            body.mass = mass;
            body.useGravity = false;
            body.solverIterations = 24;
            body.solverVelocityIterations = 8;
            body.sleepThreshold = sleep;
            body.maxAngularVelocity = 40f;
            return bodies[index] = body;
        }

        /// <summary>Catches up with the clock. before runs ahead of every step.</summary>
        public void Run(float delta, System.Action<float> before)
        {
            time = Mathf.Min(time + delta, step * 8f);
            while (time >= step && root != null)
            {
                time -= step;
                before?.Invoke(step);
                foreach (Rigidbody body in bodies)
                    if (body != null && !body.isKinematic && !body.IsSleeping())
                        body.AddForce(Vector3.down * gravity, ForceMode.Acceleration);
                physics.Simulate(step);
            }
        }
    }
}
