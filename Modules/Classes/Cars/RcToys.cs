/*
 * ii's Stupid Menu  Modules/Classes/Cars/RcToys.cs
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

using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Controls;
using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using static iiMenu.Frontend.Settings;
using Object = UnityEngine.Object;
using TextMeshPro = TMPro.TextMeshPro;

namespace iiMenu.Modules.Classes
{
    /// <summary>A small car or plane. Whoever owns it works out how it moves, for everybody else it only follows.</summary>
    public sealed class RcToy : MonoBehaviour
    {
        /// <summary>The real car model at this size, so it is about as long as your arm.</summary>
        public const float CarSize = 0.18f;
        private const float Weight = 2f, PlaneTop = 8f, PlaneLift = 3f, Gravity = 9.81f;
        // A small thing falls its own length faster, so everything of the big car runs this much faster too
        private static readonly float pace = 1f / Mathf.Sqrt(CarSize);

        public bool Plane { get; private set; }
        public bool Mine { get; private set; }
        public Rigidbody Body { get; private set; }
        public float Throttle { get; private set; }
        public float Steer => Plane ? steer : drive.steer;
        public float Speed => Mine ? Body.linearVelocity.magnitude : velocity.magnitude;
        public Transform Eye { get; private set; }
        public Vector3 Velocity => Mine ? Body.linearVelocity : velocity;
        public float HeardAt { get; private set; }

        private FortCarDrive drive;
        private FortCarModel look;
        private FortCarDrive.Ground ground;
        private Transform propeller;
        private AudioSource motor;
        private Vector2 stick;
        private FortCarInput input;
        private float steer, upsideDown, crashedAt = -10f;
        private Vector3 target, velocity;
        private Quaternion facing;
        private static PhysicsMaterial slick;
        private static readonly RaycastHit[] floors = new RaycastHit[8];

        public static RcToy Make(bool plane, bool mine, Vector3 position, Quaternion rotation)
        {
            GameObject made = new GameObject("iiMenu_RcToy") { layer = ToyPlayer.PropLayer };
            made.transform.SetParent(ToyWorld.Root, false);
            made.transform.SetPositionAndRotation(position, rotation);
            RcToy toy = made.AddComponent<RcToy>();
            toy.Plane = plane;
            toy.Mine = mine;
            toy.target = position;
            toy.facing = rotation;
            toy.HeardAt = Time.time;
            toy.Build();
            return toy;
        }

        private void Build()
        {
            FortCarKind kind = FortCarKind.All[1];
            Eye = new GameObject("Eye").transform;
            Eye.SetParent(transform, false);
            motor = ToyWorld.Speaker("Motor", transform);
            motor.minDistance = 0.6f;
            motor.maxDistance = 25f;
            if (Plane)
            {
                PlaneLook();
                Eye.localPosition = new Vector3(0f, 0.03f, 0.37f);
                ToyKit.Loop(motor, "drone", false);
            }
            else
            {
                drive = new FortCarDrive(kind);
                ground = Touches;
                Transform small = new GameObject("Small").transform;
                small.SetParent(transform, false);
                small.localScale = Vector3.one * CarSize;
                look = new FortCarModel(1, small);
                Eye.localPosition = new Vector3(0f, 1.15f, 0.2f) * CarSize;
                motor.loop = true;
                FortAssets.Sound("Car/engine2.ogg", clip => { if (motor != null) motor.clip = clip; });
            }
            if (!Mine)
                return;

            if (slick == null)
                slick = new PhysicsMaterial("iiMenu_RcToy") { dynamicFriction = 0.1f, staticFriction = 0.1f, bounciness = 0.1f, frictionCombine = PhysicsMaterialCombine.Minimum };
            void Box(Vector3 center, Vector3 size)
            {
                BoxCollider box = gameObject.AddComponent<BoxCollider>();
                box.center = center;
                box.size = size;
                box.sharedMaterial = slick;
            }
            Body = gameObject.AddComponent<Rigidbody>();
            Body.mass = Plane ? 0.5f : Weight;
            Body.interpolation = RigidbodyInterpolation.Interpolate;
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            Body.linearDamping = 0.02f;
            Body.excludeLayers = 1 << References.BodyCollider.gameObject.layer | 1 << References.HeadCollider.gameObject.layer;
            if (Plane)
            {
                Box(new Vector3(0f, 0.02f, -0.02f), new Vector3(0.1f, 0.13f, 0.62f));
                Box(new Vector3(0f, 0.11f, 0.06f), new Vector3(0.86f, 0.03f, 0.14f));
                Box(new Vector3(0f, -0.1f, 0.1f), new Vector3(0.2f, 0.06f, 0.08f));
                Body.automaticInertiaTensor = Body.automaticCenterOfMass = false;
                Body.centerOfMass = Vector3.zero;
                Body.inertiaTensor = Vector3.one * 0.02f;
                Body.angularDamping = 1f;
                return;
            }
            Box(kind.floor * CarSize, kind.floorSize * CarSize);
            Box(kind.roof * CarSize, kind.roofSize * CarSize);
            Body.angularDamping = 0.05f;
            Body.automaticCenterOfMass = Body.automaticInertiaTensor = false;
            Body.centerOfMass = new Vector3(0f, 0.3f, 0f) * CarSize;
            float x = kind.halfWidth * 2f, z = kind.halfLength * 2f, part = Weight / 12f * CarSize * CarSize;
            Body.inertiaTensor = new Vector3(part * (0.49f + z * z), part * (x * x + z * z), part * (x * x + 0.49f));
        }

        private void PlaneLook()
        {
            Color32 red = new Color32(214, 48, 42, 255), white = new Color32(242, 240, 232, 255), blue = new Color32(40, 78, 150, 255), dark = new Color32(40, 42, 48, 255), metal = new Color32(176, 182, 190, 255), glass = new Color32(120, 180, 205, 255);
            ToyMesh mesh = new ToyMesh()
                .Tube(new Vector3(0f, 0f, 0.14f), new Vector3(0f, 0.005f, 0.29f), 0.058f, 0.046f, red, 12)
                .Tube(new Vector3(0f, 0f, 0.14f), new Vector3(0f, 0.005f, -0.06f), 0.058f, 0.056f, white, 12)
                .Tube(new Vector3(0f, 0.005f, -0.06f), new Vector3(0f, 0.03f, -0.36f), 0.056f, 0.018f, white, 12)
                .Tube(new Vector3(0f, 0.005f, -0.062f), new Vector3(0f, 0.009f, -0.1f), 0.0575f, 0.0525f, red, 12)
                .Tube(new Vector3(0f, 0.005f, 0.29f), new Vector3(0f, 0.005f, 0.305f), 0.046f, 0.03f, dark, 12);
            // Cabin under the wing
            mesh.Box(new Vector3(0f, 0.07f, 0.055f), new Vector3(0.078f, 0.075f, 0.13f), glass, 0.86f, 0.55f);
            mesh.Box(new Vector3(0f, 0.07f, -0.025f), new Vector3(0.078f, 0.075f, 0.03f), white);
            // The wing in two halves that go up a little, with red tips and a stripe
            for (int side = -1; side < 2; side += 2)
            {
                float Up(float out_) => 0.11f + out_ * 0.05f;
                void Slice(float from, float to, float chordFrom, float chordTo, Color32 color)
                {
                    Vector3 P(float x, float chord, float along, float thick) => new Vector3(side * x, Up(x) + thick, 0.055f + chord * along);
                    Vector3[] outline = { new Vector3(0.5f, 0f), new Vector3(0.32f, 0.011f), new Vector3(0f, 0.013f), new Vector3(-0.5f, 0.001f), new Vector3(0f, -0.005f), new Vector3(0.35f, -0.006f) };
                    for (int i = 0; i < outline.Length; i++)
                    {
                        Vector3 a = outline[i], b = outline[(i + 1) % outline.Length];
                        Vector3 one = P(from, chordFrom, a.x, a.y), two = P(from, chordFrom, b.x, b.y), three = P(to, chordTo, b.x, b.y), four = P(to, chordTo, a.x, a.y);
                        if (side < 0)
                            mesh.Quad(one, two, three, four, color);
                        else
                            mesh.Quad(one, four, three, two, color);
                        if (to < 0.43f)
                            continue;
                        Vector3 tip = P(to, chordTo, 0f, 0.004f);
                        if (side < 0)
                            mesh.Tri(tip, four, three, color);
                        else
                            mesh.Tri(tip, three, four, color);
                    }
                }
                Slice(0f, 0.27f, 0.15f, 0.145f, white);
                Slice(0.27f, 0.3f, 0.145f, 0.143f, blue);
                Slice(0.3f, 0.43f, 0.143f, 0.11f, red);
                mesh.Tube(new Vector3(side * 0.045f, -0.02f, 0.06f), new Vector3(side * 0.2f, 0.115f, 0.06f), 0.005f, 0.005f, metal, 6);
                mesh.Tube(new Vector3(side * 0.03f, -0.045f, 0.1f), new Vector3(side * 0.09f, -0.105f, 0.11f), 0.006f, 0.006f, metal, 6);
                mesh.Tube(new Vector3(side * 0.078f, -0.105f, 0.11f), new Vector3(side * 0.104f, -0.105f, 0.11f), 0.032f, 0.032f, dark, 14);
                mesh.Tube(new Vector3(side * 0.077f, -0.105f, 0.11f), new Vector3(side * 0.1055f, -0.105f, 0.11f), 0.014f, 0.014f, metal, 10);
                // Tail wing
                Vector3 In(float z) => new Vector3(0f, 0.038f, z);
                Vector3 Out(float z) => new Vector3(side * 0.15f, 0.042f, z);
                for (int face = -1; face < 2; face += 2)
                {
                    Vector3 lift = Vector3.up * (face * 0.004f);
                    Vector3[] flat = { In(-0.25f) + lift, In(-0.37f) + lift, Out(-0.365f) + lift, Out(-0.29f) + lift };
                    if (face * side > 0)
                        mesh.Quad(flat[3], flat[2], flat[1], flat[0], red);
                    else
                        mesh.Quad(flat[0], flat[1], flat[2], flat[3], red);
                }
            }
            mesh.Plate(new[] { new Vector2(-0.25f, 0.03f), new Vector2(-0.37f, 0.03f), new Vector2(-0.385f, 0.15f), new Vector2(-0.33f, 0.155f) }, 0.008f, red);
            mesh.Tube(new Vector3(0f, 0.02f, -0.34f), new Vector3(0f, -0.03f, -0.36f), 0.004f, 0.004f, metal, 6).Tube(new Vector3(-0.006f, -0.035f, -0.36f), new Vector3(0.006f, -0.035f, -0.36f), 0.014f, 0.014f, dark, 10);
            mesh.Make("Plane", transform);

            propeller = new GameObject("Propeller").transform;
            propeller.SetParent(transform, false);
            propeller.localPosition = new Vector3(0f, 0.005f, 0.315f);
            new ToyMesh().Tube(new Vector3(0f, 0f, -0.012f), new Vector3(0f, 0f, 0.03f), 0.022f, 0.004f, red, 10)
                .Box(new Vector3(0f, 0.065f, 0f), new Vector3(0.022f, 0.12f, 0.006f), dark)
                .Box(new Vector3(0f, -0.065f, 0f), new Vector3(0.022f, 0.12f, 0.006f), dark).Make("Blades", propeller);
        }

        private bool Touches(Vector3 from, Vector3 way, float reach, out Vector3 point, out Vector3 normal)
        {
            RaycastHit floor = new RaycastHit { distance = float.MaxValue };
            int count = Physics.RaycastNonAlloc(from * CarSize, way, floors, reach * CarSize, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (floors[i].distance < floor.distance)
                    floor = floors[i];
            point = floor.point / CarSize;
            normal = floor.normal;
            return floor.distance <= reach * CarSize;
        }

        /// <summary>What the remote says right now.</summary>
        public void Control(Vector2 sticks, float pedals, bool drift, bool boost)
        {
            stick = sticks;
            input = new FortCarInput { steer = Mathf.Abs(sticks.x) < 0.12f ? 0f : sticks.x, gas = Mathf.Abs(pedals) > 0.08f ? pedals : Mathf.Abs(sticks.y) > 0.35f ? sticks.y : 0f, drift = drift, boost = boost };
            if (Plane)
                Throttle = Mathf.Clamp01(Throttle + pedals * 0.9f * Time.deltaTime);
            else
                Throttle = input.gas;
        }

        private void FixedUpdate()
        {
            if (!Mine || !ToyPlayer.Ready)
                return;
            if (Plane)
                Fly();
            else
                Roll();
            Vector3 up = transform.up;
            upsideDown = up.y < 0.35f && Body.linearVelocity.sqrMagnitude < 0.3f ? upsideDown + Time.fixedDeltaTime : 0f;
            if (upsideDown < 1f)
                return;
            upsideDown = 0f;
            Body.position += Vector3.up * 0.15f;
            Body.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            Body.linearVelocity = Body.angularVelocity = Vector3.zero;
        }

        // The big car drives in a world that is as much bigger as it is, and what comes out is made small again
        private void Roll()
        {
            drive.fuel = 100f;
            Quaternion turn = Body.rotation;
            drive.Step(input, true, Body.position / CarSize, Body.worldCenterOfMass / CarSize, turn * Vector3.right, turn * Vector3.up, turn * Vector3.forward, Body.linearVelocity / (CarSize * pace), Body.angularVelocity / pace, Time.fixedDeltaTime * pace, ground, out Vector3 force, out Vector3 torque);
            float lighter = Weight / drive.kind.mass;
            Body.AddForce(force * lighter);
            Body.AddTorque(torque * (CarSize * lighter));
        }

        private void Fly()
        {
            float delta = Time.fixedDeltaTime;
            Quaternion turn = Body.rotation;
            Vector3 forward = turn * Vector3.forward, up = turn * Vector3.up, moving = Body.linearVelocity;
            float speed = Vector3.Dot(moving, forward), share = Mathf.Clamp01(speed / PlaneLift);
            bool rolling = Physics.Raycast(Body.position, Vector3.down, 0.2f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore);
            bool crashed = Time.time < crashedAt + 0.8f;
            steer = stick.x;

            Vector3 push = forward * ((crashed ? 0f : Throttle * 7f) - 7f * (speed / PlaneTop) * Mathf.Abs(speed / PlaneTop));
            push += Vector3.up * (Gravity * share * share);
            // Wings keep it from sliding sideways or falling flat, so it goes where the nose points
            Vector3 astray = moving - forward * speed;
            push -= astray * (rolling ? 2f : 3.5f * share);
            Body.AddForce(push, ForceMode.Acceleration);
            if (crashed)
                return;

            float heading = turn.eulerAngles.y + stick.x * (rolling ? 120f * Mathf.Clamp01(Mathf.Abs(speed)) : 95f * share) * 0.25f;
            float nose = rolling && share < 0.7f ? 0f : RcToys.invertPitch ? -stick.y * 38f : stick.y * 38f;
            // Too slow to fly, and the nose goes down
            if (!rolling)
                nose += (1f - share) * 35f;
            Quaternion goal = Quaternion.Euler(nose, heading, rolling ? 0f : -stick.x * 50f * share);
            Quaternion way = goal * Quaternion.Inverse(turn);
            way.ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180f)
                angle -= 360f;
            if (!float.IsFinite(axis.x))
                return;
            float strength = Mathf.Lerp(0.25f, 1f, share);
            Body.AddTorque((axis * (angle * Mathf.Deg2Rad * 40f) - Body.angularVelocity * 10f) * strength, ForceMode.Acceleration);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!Mine || collision.contactCount == 0)
                return;
            ContactPoint contact = collision.GetContact(0);
            float impact = Mathf.Abs(Vector3.Dot(collision.relativeVelocity, contact.normal));
            if (impact < 1.2f)
                return;
            ToyWorld.Play("thud", contact.point, Mathf.Clamp01(impact * 0.12f), 1.5f, null);
            if (impact < 3f)
                return;
            ToyWorld.Sparks(contact.point, contact.normal, new Color32(255, 200, 110, 255), 4, 2f);
            ToyPlayer.Vibrate(true, 1f, 0.1f);
            if (!Plane)
                return;
            crashedAt = Time.time;
            Throttle = 0f;
        }

        public void Follow(Vector3 position, Quaternion rotation, Vector3 moving, float steering, float throttle)
        {
            target = position;
            facing = rotation;
            velocity = moving;
            steer = steering;
            Throttle = throttle;
            HeardAt = Time.time;
        }

        public void Tick(float delta)
        {
            Transform at = transform;
            if (!Mine)
            {
                float close = 1f - Mathf.Exp(-14f * delta);
                Vector3 goal = target + velocity * Mathf.Min(Time.time - HeardAt, 0.3f);
                at.SetPositionAndRotation(Vector3.Distance(at.position, goal) > 4f ? goal : Vector3.Lerp(at.position + velocity * delta, goal, close), Quaternion.Slerp(at.rotation, facing, close));
                if (!Plane)
                {
                    drive.steer = Mathf.Lerp(drive.steer, steer, close);
                    drive.speed = Vector3.Dot(velocity, at.forward) / (CarSize * pace);
                    for (int i = 0; i < 4; i++)
                        drive.spin[i] = (drive.spin[i] + drive.speed / drive.kind.wheel * Mathf.Rad2Deg * delta * pace) % 360f;
                }
            }
            if (Plane)
                propeller.Rotate(0f, 0f, (Throttle * 1900f + Speed * 60f) * delta, Space.Self);
            else
                look.Move(drive);

            float loud = Plane ? Throttle : Mathf.Clamp01(Speed / 3f);
            bool runs = loud > 0.02f && motor.clip != null;
            if (runs)
            {
                motor.volume = (0.12f + loud * 0.3f) * ToyWorld.Volume;
                motor.pitch = Plane ? 0.8f + loud * 0.7f : 1.6f + loud * 1.1f;
            }
            if (runs && !motor.isPlaying)
                motor.Play();
            else if (!runs && motor.isPlaying)
                motor.Stop();
        }
    }

    /// <summary>The remote in your hand, your toy and the toys of others.</summary>
    public static class RcToys
    {
        private const byte State = CarNet.Toys, Gone = CarNet.Toys + 1;
        private const float Range = 120f;
        private static readonly Vector3 Carried = new Vector3(0f, 0.05f, 0.1f);

        public static bool plane, rightHand, camera, invertPitch;

        private static bool on;
        private static RcToy mine;
        private static readonly Dictionary<int, RcToy> others = new Dictionary<int, RcToy>();
        private static readonly List<int> old = new List<int>();
        private static GameObject remote;
        private static readonly Transform[] sticks = new Transform[2];
        private static MeshRenderer screen;
        private static TextMeshPro text;
        private static RenderTexture view;
        private static Material viewMaterial;
        private static Camera lens;
        private static float sendAt, viewAt, textAt, sentAt;
        private static Vector3 sentPosition;
        private static Quaternion sentRotation;

        public static void Enable()
        {
            on = true;
            ToyWorld.Use("Remote Control Toys");
            CarNet.Set(CarGame.Toys, true);
        }

        public static void Disable()
        {
            on = false;
            CarNet.Send(Gone, writer => { }, true);
            CarNet.Set(CarGame.Toys, false);
            Remove();
            foreach (RcToy toy in others.Values)
                if (toy != null)
                    Object.Destroy(toy.gameObject);
            others.Clear();
            ToyWorld.Drop("Remote Control Toys");
        }

        private static void Remove()
        {
            NoCamera();
            if (mine != null)
                Object.Destroy(mine.gameObject);
            if (remote != null)
                Object.Destroy(remote);
            mine = null;
            remote = null;
        }

        private static void NoCamera()
        {
            ToyPlayer.RemoveCamera(lens);
            lens = null;
            if (view != null)
            {
                view.Release();
                Object.Destroy(view);
            }
            if (viewMaterial != null)
                Object.Destroy(viewMaterial);
            view = null;
            viewMaterial = null;
        }

        /// <summary>Puts the toy back in front of you.</summary>
        public static void Bring()
        {
            if (!on || !ToyPlayer.Ready || !ToyWorld.Exists)
            {
                ToyPlayer.Error("Turn on Remote Control Toys first.");
                return;
            }
            if (mine != null)
                Object.Destroy(mine.gameObject);
            Vector3 way = Vector3.ProjectOnPlane(ToyPlayer.Forward, Vector3.up);
            way = way.sqrMagnitude > 0.001f ? way.normalized : Vector3.forward;
            Vector3 spot = ToyPlayer.Head + way * 1.1f;
            if (Physics.Linecast(ToyPlayer.Head, spot, out RaycastHit wall, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                spot = wall.point - way * 0.4f;
            if (Physics.Raycast(spot, Vector3.down, out RaycastHit floor, 20f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                spot = floor.point + Vector3.up * 0.16f;
            mine = RcToy.Make(plane, true, spot, Quaternion.LookRotation(way));
            sendAt = sentAt = 0f;
        }

        public static void Update()
        {
            CarNet.Update();
            if (!ToyPlayer.Ready || !ToyWorld.Exists)
                return;
            if (mine == null || mine.Plane != plane || (mine.transform.position - ToyPlayer.Head).sqrMagnitude > Range * Range)
                Bring();
            if (remote == null)
                MakeRemote();

            bool busy = FortCars.Riding != null || menu != null;
            Vector2 stick = busy ? Vector2.zero : ToyPlayer.Stick(true);
            float pedals = busy ? 0f : Pedals();
            mine.Control(stick, pedals, !busy && ToyPlayer.Primary(true), !busy && ToyPlayer.Grip(false));
            mine.Tick(Time.deltaTime);
            Hold(stick, pedals);
            Show();

            old.Clear();
            foreach (KeyValuePair<int, RcToy> pair in others)
                if (pair.Value == null || Time.time > pair.Value.HeardAt + 6f)
                    old.Add(pair.Key);
                else
                    pair.Value.Tick(Time.deltaTime);
            foreach (int actor in old)
                Left(actor);
            Send();
        }

        private static float Pedals() => Controllers.rightTrigger - Controllers.leftTrigger;

        #region The remote
        private static void MakeRemote()
        {
            Color32 shell = new Color32(44, 48, 56, 255), edge = new Color32(28, 30, 36, 255), metal = new Color32(186, 192, 200, 255), red = new Color32(214, 48, 42, 255);
            ToyMesh mesh = new ToyMesh()
                .Box(Vector3.zero, new Vector3(0.2f, 0.17f, 0.034f), shell, 0.94f, 0.94f)
                .Box(new Vector3(0f, 0.035f, -0.018f), new Vector3(0.136f, 0.092f, 0.004f), edge)
                .Tube(new Vector3(-0.055f, -0.048f, -0.016f), new Vector3(-0.055f, -0.048f, -0.022f), 0.022f, 0.02f, edge, 14)
                .Tube(new Vector3(0.055f, -0.048f, -0.016f), new Vector3(0.055f, -0.048f, -0.022f), 0.022f, 0.02f, edge, 14)
                .Box(new Vector3(0f, -0.055f, -0.018f), new Vector3(0.014f, 0.024f, 0.006f), red)
                .Tube(new Vector3(0.075f, 0.085f, 0f), new Vector3(0.075f, 0.1f, 0f), 0.008f, 0.006f, edge, 8)
                .Tube(new Vector3(0.075f, 0.1f, 0f), new Vector3(0.082f, 0.24f, 0.01f), 0.0028f, 0.0018f, metal, 6)
                .Ball(new Vector3(0.082f, 0.242f, 0.01f), Vector3.one * 0.005f, red, 5, 8)
                .Tube(new Vector3(-0.1f, 0.03f, 0f), new Vector3(-0.1f, -0.06f, 0f), 0.017f, 0.02f, edge, 10)
                .Tube(new Vector3(0.1f, 0.03f, 0f), new Vector3(0.1f, -0.06f, 0f), 0.017f, 0.02f, edge, 10);
            remote = mesh.Make("iiMenu_Remote", ToyWorld.Root);
            for (int i = 0; i < 2; i++)
            {
                sticks[i] = new ToyMesh().Tube(Vector3.zero, new Vector3(0f, 0f, -0.02f), 0.004f, 0.004f, metal, 8).Tube(new Vector3(0f, 0f, -0.018f), new Vector3(0f, 0f, -0.026f), 0.011f, 0.009f, edge, 12).Make("Stick", remote.transform).transform;
                sticks[i].localPosition = new Vector3(i == 0 ? -0.055f : 0.055f, -0.048f, -0.02f);
            }
            screen = ToyKit.Quad("Screen", remote.transform, ToyKit.Solid);
            screen.transform.localPosition = new Vector3(0f, 0.035f, -0.0206f);
            screen.transform.localScale = new Vector3(0.124f, 0.08f, 1f);
            screen.enabled = false;
            GameObject words = new GameObject("Text");
            words.transform.SetParent(remote.transform, false);
            words.transform.localPosition = new Vector3(0f, 0.035f, -0.0212f);
            text = words.AddComponent<TextMeshPro>();
            text.rectTransform.sizeDelta = new Vector2(0.12f, 0.076f);
            text.alignment = TextAlignmentOptions.Center;
            text.fontSize = 0.13f;
            text.color = new Color32(150, 255, 190, 255);
        }

        private static void Hold(Vector2 stick, float pedals)
        {
            ToyPlayer.Hand(!rightHand, out Vector3 hand, out Quaternion turn);
            float scale = ToyPlayer.Scale;
            remote.transform.SetPositionAndRotation(hand + turn * (Carried * scale), turn * Quaternion.Euler(50f, 0f, 0f));
            remote.transform.localScale = Vector3.one * scale;
            sticks[0].localRotation = Quaternion.Euler(stick.y * 24f, stick.x * -24f, 0f);
            sticks[1].localRotation = Quaternion.Euler((mine.Plane ? mine.Throttle * 2f - 1f : pedals) * 24f, 0f, 0f);
        }

        private static void Show()
        {
            if (camera != (lens != null))
            {
                NoCamera();
                if (camera)
                {
                    view = new RenderTexture(310, 200, 16);
                    lens = ToyPlayer.MakeCamera("iiMenu_RcCamera", ToyWorld.Root, view);
                    lens.orthographic = false;
                    lens.ResetProjectionMatrix();
                    lens.ResetAspect();
                    lens.fieldOfView = 78f;
                    lens.cullingMask &= ~((1 << 5) | (1 << 19));
                    viewMaterial = new Material(ToyPlayer.UnlitShader) { color = Color.white, mainTexture = view };
                    screen.sharedMaterial = viewMaterial;
                }
                screen.enabled = camera;
            }
            if (camera)
            {
                if (text.enabled)
                    text.enabled = false;
                // Not while you look somewhere else
                if (Time.unscaledTime < viewAt || Vector3.Angle(ToyPlayer.Camera.forward, remote.transform.position - ToyPlayer.Camera.position) > 65f)
                    return;
                viewAt = Time.unscaledTime + 1f / 20f;
                lens.transform.SetPositionAndRotation(mine.Eye.position, mine.Eye.rotation);
                lens.Render();
                return;
            }
            if (!text.enabled)
                text.enabled = true;
            if (Time.unscaledTime < textAt)
                return;
            textAt = Time.unscaledTime + 0.2f;
            float far = Vector3.Distance(mine.transform.position, ToyPlayer.Head);
            ToyPlayer.StyleText(text, $"{(mine.Plane ? "Plane" : "Car")}\n{mine.Speed * 3.6f:0} km/h\n{(mine.Plane ? $"Power {mine.Throttle * 100f:0}%\n" : "")}{far:0} m away");
        }
        #endregion

        #region Network
        private static void Send()
        {
            if (Time.unscaledTime < sendAt || mine == null)
                return;
            sendAt = Time.unscaledTime + 0.1f;
            Transform at = mine.transform;
            if (Time.unscaledTime < sentAt + 1.5f && (at.position - sentPosition).sqrMagnitude < 0.0001f && Quaternion.Angle(at.rotation, sentRotation) < 1f)
                return;
            sentAt = Time.unscaledTime;
            sentPosition = at.position;
            sentRotation = at.rotation;
            CarNet.Send(State, writer =>
            {
                writer.Write(mine.Plane);
                CarNet.Write(writer, at.position);
                CarNet.Write(writer, at.rotation);
                CarNet.Small(writer, mine.Velocity, 30f);
                writer.Write((sbyte)Mathf.Clamp(mine.Steer, -90f, 90f));
                writer.Write((byte)(Mathf.Clamp01(Mathf.Abs(mine.Throttle)) * 255f));
            }, false);
        }

        public static void Read(int sender, byte kind, BinaryReader reader)
        {
            if (kind == Gone)
            {
                Left(sender);
                return;
            }
            if (kind != State)
                return;
            bool flies = reader.ReadBoolean();
            Vector3 position = CarNet.ReadPoint(reader);
            Quaternion rotation = CarNet.ReadTurn(reader);
            Vector3 moving = CarNet.ReadSmall(reader, 30f);
            float steering = Mathf.Clamp(reader.ReadSByte(), -45, 45), throttle = reader.ReadByte() / 255f;
            VRRig rig = Players.GetVRRigFromPlayer(Photon.Pun.PhotonNetwork.CurrentRoom.GetPlayer(sender));
            if (rig == null || (rig.transform.position - position).sqrMagnitude > (Range + 30f) * (Range + 30f))
                return;
            if (!others.TryGetValue(sender, out RcToy toy) || toy == null || toy.Plane != flies)
            {
                Left(sender);
                others[sender] = toy = RcToy.Make(flies, false, position, rotation);
            }
            toy.Follow(position, rotation, moving, steering, throttle);
        }

        public static void Left(int actor)
        {
            if (!others.TryGetValue(actor, out RcToy toy))
                return;
            if (toy != null)
                Object.Destroy(toy.gameObject);
            others.Remove(actor);
        }
        #endregion
    }
}
