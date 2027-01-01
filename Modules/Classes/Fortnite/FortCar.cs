/*
 * ii's Stupid Menu  Modules/Classes/Fortnite/FortCar.cs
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

using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Audio;
using iiMenu.Libraries.Controls;
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;
using TextMeshPro = TMPro.TextMeshPro;

namespace iiMenu.Modules.Classes
{
    /// <summary>Everything others need to show a car. The owner sends it, FortCars.SetState takes it.</summary>
    public struct FortCarState
    {
        public Vector3 position, velocity;
        public Quaternion rotation;
        public float steer, rpm, fuel, health;
        public byte gear;
        public bool running, boosting, braking, skidding, horn;
    }

    /// <summary>One car. Whoever owns it works out how it drives, for everybody else it only follows.</summary>
    public sealed class FortCar : MonoBehaviour, IFortTarget, IToyTarget, IFortMined
    {
        public FortMat Mined => FortMat.Metal;
        public ushort Id { get; private set; }
        public int Kind { get; private set; }
        public bool Mine { get; private set; }
        public int Owner => Mine ? Fort.Me : owner;
        public float Health { get; private set; }
        public FortCarDrive Drive { get; private set; }
        public Rigidbody Body { get; private set; }
        /// <summary>Actor numbers of the others in each seat, -1 when there is nobody. You are not in here, see FortCars.Riding.</summary>
        public int[] Others { get; private set; }
        public FortCarInput input;

        public Vector3 Center => transform.TransformPoint(new Vector3(0f, 0.6f, 0f));
        private FortCarKind Spec => Drive.kind;
        private string Shared => Mine ? Fort.Shared : null;
        private bool Mounted => FortCars.Riding == this;
        private bool Driven => Others[0] >= 0 || Mounted && FortCars.Seat == 0;

        private int owner, lastGear;
        private FortCarState target;
        private Vector3 restPlace;
        private Quaternion restTurn;
        private bool horn, skidding, wasRunning, gone;
        private float heardAt, restAt, flippedFor, nextTouch, nextSmoke, nextText, nextWarning;
        private GameObject climb;
        private Transform wheelSteer;
        private readonly Transform[] wheels = new Transform[4];
        private MeshRenderer beam, brakeLight;
        private Light lamp;
        private TextMeshPro dash;
        private AudioSource engine, tires, honk;
        private FortCarDrive.Ground ground;
        private readonly List<Collider> colliders = new List<Collider>();
        private readonly Dictionary<Object, float> touched = new Dictionary<Object, float>();
        private static readonly Collider[] found = new Collider[32];
        private static readonly RaycastHit[] floors = new RaycastHit[16];
        private static PhysicsMaterial slick;

        public static FortCar Make(int owner, bool mine, ushort id, int kind, Vector3 position, Quaternion rotation)
        {
            GameObject made = FortCarModel.Body(kind).Make("iiMenu_Car", ToyWorld.Root);
            made.layer = ToyPlayer.PropLayer;
            made.transform.SetPositionAndRotation(position, rotation);
            FortCar car = made.AddComponent<FortCar>();
            car.owner = owner;
            car.Mine = mine;
            car.Id = id;
            car.Kind = kind;
            car.Build(FortCarKind.All[kind]);
            return car;
        }

        private void Build(FortCarKind kind)
        {
            Drive = new FortCarDrive(kind);
            Health = kind.health;
            Others = new int[kind.eyes.Length];
            for (int i = 0; i < Others.Length; i++)
                Others[i] = -1;
            target = new FortCarState { position = transform.position, rotation = transform.rotation, health = Health, fuel = 100f };
            ground = Touches;
            if (slick == null)
                slick = new PhysicsMaterial("iiMenu_Car") { dynamicFriction = 0.1f, staticFriction = 0.1f, bounciness = 0.05f, frictionCombine = PhysicsMaterialCombine.Minimum };

            climb = new GameObject("Climb") { layer = LayerMask.NameToLayer("BuilderProp") };
            climb.transform.SetParent(transform, false);
            AddBox(new Vector3(0f, kind.bottom + 0.14f, 0f), new Vector3(kind.halfWidth * 1.9f, 0.28f, kind.halfLength * 1.96f));
            if (Kind != 1)
                AddBox(new Vector3(0f, Kind == 0 ? 1.44f : 1.64f, Kind == 0 ? -0.28f : 0.12f), new Vector3(kind.halfWidth * 1.65f, 0.08f, Kind == 0 ? 1.05f : 0.95f));

            Body = gameObject.AddComponent<Rigidbody>();
            Body.mass = kind.mass;
            Body.interpolation = Mine ? RigidbodyInterpolation.Interpolate : RigidbodyInterpolation.None;
            Body.collisionDetectionMode = Mine ? CollisionDetectionMode.ContinuousDynamic : CollisionDetectionMode.Discrete;
            Body.isKinematic = !Mine;
            Body.linearDamping = 0.02f;
            Body.angularDamping = 0.05f;
            Body.automaticCenterOfMass = Body.automaticInertiaTensor = false;
            Body.centerOfMass = new Vector3(0f, 0.3f, 0f);
            float x = kind.halfWidth * 2f, z = kind.halfLength * 2f, part = kind.mass / 12f;
            Body.inertiaTensor = new Vector3(part * (0.49f + z * z), part * (x * x + z * z), part * (x * x + 0.49f));

            for (int i = 0; i < 4; i++)
                wheels[i] = FortCarModel.Wheel(Kind).Make("Wheel", transform).transform;
            FortCarModel.Glass(Kind).Make("Glass", transform).GetComponent<MeshRenderer>().sharedMaterial = FortCarModel.Pane;
            wheelSteer = FortCarModel.SteeringWheel().Make("Steering Wheel", transform).transform;
            wheelSteer.localPosition = new Vector3(kind.eyes[0].x, kind.bottom + 0.42f, kind.eyes[0].z + 0.33f);

            GameObject text = new GameObject("Dash");
            text.transform.SetParent(transform, false);
            text.transform.localPosition = new Vector3(0.06f, kind.bottom + 0.38f, (Kind == 2 ? 0.62f : 0.5f) - 0.13f);
            dash = text.AddComponent<TextMeshPro>();
            dash.rectTransform.sizeDelta = new Vector2(0.34f, 0.16f);
            dash.alignment = TextAlignmentOptions.Center;
            dash.fontSize = 0.42f;
            dash.color = new Color32(255, 214, 140, 255);

            beam = ToyKit.Quad("Beam", transform, ToyKit.Glow);
            beam.transform.localPosition = new Vector3(0f, 0.04f, kind.halfLength + 1.8f);
            beam.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            beam.transform.localScale = new Vector3(2.4f, 4f, 1f);
            brakeLight = ToyKit.Quad("Brake Light", transform, ToyKit.Glow);
            brakeLight.transform.localPosition = new Vector3(0f, kind.bottom + 0.2f, -kind.halfLength - 0.05f);
            brakeLight.transform.localScale = new Vector3(kind.halfWidth * 2.2f, 0.3f, 1f);
            MaterialPropertyBlock block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", new Color32(255, 236, 190, 120));
            beam.SetPropertyBlock(block);
            block.SetColor("_BaseColor", new Color32(255, 30, 20, 220));
            brakeLight.SetPropertyBlock(block);
            beam.enabled = brakeLight.enabled = false;

            GameObject light = new GameObject("Lamp");
            light.SetActive(false);
            light.transform.SetParent(transform, false);
            light.transform.localPosition = new Vector3(0f, 0.7f, kind.halfLength + 0.8f);
            lamp = light.AddComponent<Light>();
            lamp.color = new Color32(255, 236, 190, 255);
            lamp.range = 7f;
            lamp.intensity = 3f;
            ToyPlayer.AddGameLight(lamp);

            engine = Speaker("Engine", "engine" + (Kind + 1));
            tires = Speaker("Tires", "skid");
            honk = Speaker("Horn", "horn" + (Kind + 1));
            ToyWorld.Targets.Add(this);
        }

        private AudioSource Speaker(string name, string file)
        {
            AudioSource source = ToyWorld.Speaker(name, transform);
            source.loop = true;
            FortAssets.Sound($"Car/{file}.ogg", clip => { if (source != null) source.clip = clip; });
            return source;
        }

        // Once for the map to bump into, and once on the layer that hands can hold on to
        private void AddBox(Vector3 center, Vector3 size)
        {
            foreach (GameObject place in new[] { gameObject, climb })
            {
                BoxCollider box = place.AddComponent<BoxCollider>();
                box.center = center;
                box.size = size;
                box.sharedMaterial = slick;
                if (place == gameObject)
                    colliders.Add(box);
            }
        }

        private bool Touches(Vector3 from, Vector3 way, float reach, out Vector3 point, out Vector3 normal)
        {
            RaycastHit floor = new RaycastHit { distance = float.MaxValue };
            int count = Physics.RaycastNonAlloc(from, way, floors, reach, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (floors[i].distance < floor.distance && floors[i].rigidbody != Body)
                    floor = floors[i];
            point = floor.point;
            normal = floor.normal;
            return floor.distance <= reach;
        }

        /// <summary>While you are in it, neither its colliders nor your own push the other away.</summary>
        public void SetMounted(bool mounted)
        {
            climb.SetActive(!mounted);
            foreach (Collider box in colliders)
            {
                Physics.IgnoreCollision(box, References.BodyCollider, mounted);
                Physics.IgnoreCollision(box, References.HeadCollider, mounted);
            }
        }

        private void FixedUpdate()
        {
            if (!Mine || gone || !ToyPlayer.Ready)
                return;

            Transform at = transform;
            Vector3 up = Body.rotation * Vector3.up;
            Drive.Step(input, Driven, Body.position, Body.worldCenterOfMass, Body.rotation * Vector3.right, up, Body.rotation * Vector3.forward, Body.linearVelocity, Body.angularVelocity, Time.fixedDeltaTime, ground, out Vector3 force, out Vector3 torque);
            Body.AddForce(force);
            Body.AddTorque(torque);
            skidding = Drive.grounded > 0 && (Drive.slide > 1.6f || input.drift && Mathf.Abs(Drive.speed) > 2f);

            flippedFor = up.y < 0.35f && Body.linearVelocity.sqrMagnitude < 1f ? flippedFor + Time.fixedDeltaTime : 0f;
            if (flippedFor > 1.2f)
            {
                flippedFor = 0f;
                Vector3 axis = Vector3.Cross(up, Vector3.up);
                if (axis.sqrMagnitude < 0.01f)
                    axis = at.forward;
                Body.linearVelocity = Vector3.up * 3.6f;
                Body.angularVelocity = axis.normalized * (Vector3.Angle(up, Vector3.up) * Mathf.Deg2Rad / 0.6f);
            }

            if (Time.time > nextTouch && Mathf.Abs(Drive.speed) > 2.5f)
            {
                nextTouch = Time.time + 0.06f;
                FortCars.HitDriver = Mounted && FortCars.Seat == 0 ? Fort.Me : Mathf.Max(0, Others[0]);
                RunInto();
                FortCars.HitDriver = 0;
            }
        }

        private void RunInto()
        {
            float speed = Drive.speed, fast = Mathf.InverseLerp(2.5f, 11f, Mathf.Abs(speed)), way = Mathf.Sign(speed);
            Vector3 half = new Vector3(Spec.halfWidth, 0.35f, 0.15f + Mathf.Abs(speed) * 0.05f);
            Vector3 middle = new Vector3(0f, Spec.bottom + 0.3f, way * (Spec.halfLength + half.z));
            FortHit hit = new FortHit { damage = Mathf.Lerp(15f, 80f, fast), structure = Mathf.Lerp(60f, 400f, fast), push = transform.forward * speed + Vector3.up * 2f, weapon = Spec.name };

            int count = Physics.OverlapBoxNonAlloc(transform.TransformPoint(middle), half, found, transform.rotation, ToyPlayer.MapMask | ToyPlayer.PropMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (found[i].attachedRigidbody == Body || touched.TryGetValue(found[i], out float at) && Time.time < at)
                    continue;
                touched[found[i]] = Time.time + 0.5f;
                hit.point = found[i].bounds.center;
                Fort.HitCollider(found[i], hit);
            }

            foreach ((VRRig rig, string _) in ToyPlayer.Others())
            {
                Vector3 local = transform.InverseTransformPoint(rig.transform.position);
                if (Mathf.Abs(local.x) > Spec.halfWidth + 0.2f || local.y < -0.3f || local.y > 1.3f || local.z * way < 0f || local.z * way > Spec.halfLength + 0.4f)
                    continue;
                if (touched.TryGetValue(rig, out float at) && Time.time < at || Array.IndexOf(Others, Players.GetPlayerFromVRRig(rig)?.ActorNumber ?? -2) >= 0)
                    continue;
                touched[rig] = Time.time + 1f;
                hit.point = rig.transform.position;
                Fort.HitPlayer(rig, hit);
                ToyWorld.Play("thud", hit.point, 0.8f, share: Shared);
            }
            if (touched.Count > 64)
                touched.Clear();
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!Mine || gone || collision.contactCount == 0)
                return;
            ContactPoint contact = collision.GetContact(0);
            float impact = Mathf.Abs(Vector3.Dot(collision.relativeVelocity, contact.normal));
            if (impact < 2.5f)
                return;
            ToyWorld.Play(impact > 5f ? "clang" : "thud", contact.point, Mathf.Clamp01(impact * 0.12f), impact > 5f ? 0.55f : 0.8f, Shared);
            ToyWorld.Sparks(contact.point, contact.normal, new Color32(255, 200, 110, 255), 6, 3f);
            if (Mounted)
                ToyPlayer.Vibrate(true, Mathf.Min(impact * 0.3f, 2f), 0.12f);
            if (impact > 5f)
                Hurt((impact - 5f) * 14f);
        }

        /// <summary>A hit from this PC. Cars of others are only told about it, their owner decides.</summary>
        public void Hit(FortHit hit)
        {
            if (gone)
                return;
            ToyWorld.Sparks(hit.point, Vector3.up, new Color32(255, 200, 110, 255), 4, 2.5f);
            if (Mine)
                TakeHit(hit);
            else
                FortCars.TellHit(this, hit);
        }

        void IToyTarget.Hit(ToyHit hit) => Hit(new FortHit { damage = hit.damage, structure = hit.damage, point = hit.point, push = hit.push, blast = hit.blast, pickaxe = hit.melee, from = Fort.Me });

        public void TakeHit(FortHit hit)
        {
            if (!Mine || gone)
                return;
            Body.AddForceAtPosition(Vector3.ClampMagnitude(hit.push, 12f) * (Spec.mass * (hit.blast ? 0.35f : 0.03f)), hit.point, ForceMode.Impulse);
            Hurt(hit.structure);
        }

        private void Hurt(float damage)
        {
            Health -= damage;
            if (Health <= 0f)
                FortCars.Explode(this);
        }

        public void Fill()
        {
            Drive.fuel = 100f;
            Health = Mathf.Max(Health, Spec.health * 0.3f);
            ToyWorld.Play("water", transform.position, 0.7f, 0.8f, Shared);
        }

        public FortCarState State => new FortCarState
        {
            position = Body.position, rotation = Body.rotation, velocity = Body.linearVelocity, steer = Drive.steer, rpm = Drive.rpm, fuel = Drive.fuel, health = Health, gear = (byte)Drive.gear,
            running = Drive.running, boosting = Drive.boosting, braking = Drive.braking, skidding = skidding, horn = Driven && input.horn
        };

        public void Follow(FortCarState state)
        {
            target = state;
            heardAt = Time.time;
            Health = state.health;
            Drive.fuel = state.fuel;
            Drive.gear = Mathf.Clamp(state.gear, 0, Spec.gears.Length - 1);
            Drive.running = state.running;
            Drive.boosting = state.boosting;
            Drive.braking = state.braking;
            skidding = state.skidding;
            horn = state.horn;
        }

        public void Tick(float delta)
        {
            Transform at = transform;
            if (Mine)
                horn = Driven && input.horn;
            else
            {
                float close = 1f - Mathf.Exp(-14f * delta);
                Vector3 goal = target.position + target.velocity * Mathf.Min(Time.time - heardAt, 0.3f);
                Vector3 place = Vector3.Distance(at.position, goal) > 5f ? goal : Vector3.Lerp(at.position + target.velocity * delta, goal, close);
                at.SetPositionAndRotation(place, Quaternion.Slerp(at.rotation, target.rotation, close));
                Drive.speed = Vector3.Dot(target.velocity, at.forward);
                Drive.steer = Mathf.Lerp(Drive.steer, target.steer, close);
                Drive.rpm = Mathf.Lerp(Drive.rpm, target.rpm, close);
                Vector3 position = at.position;
                Quaternion rotation = at.rotation;
                // A parked car only looks now and then if the ground below it is still there
                bool rest = Time.time >= restAt || (position - restPlace).sqrMagnitude > 0.000001f || Mathf.Abs(Quaternion.Dot(rotation, restTurn)) < 0.999999f;
                bool settled = true;
                for (int i = 0; i < 4; i++)
                {
                    Drive.spin[i] = (Drive.spin[i] + Drive.speed / Spec.wheel * Mathf.Rad2Deg * delta) % 360f;
                    if (!rest)
                        continue;
                    float drop = Drive.drop[i];
                    Drive.Rest(i, position, rotation * Vector3.right, rotation * Vector3.up, rotation * Vector3.forward, delta, ground, out _, out _);
                    settled &= Mathf.Abs(Drive.drop[i] - drop) < 0.0001f;
                }
                if (rest)
                {
                    restAt = settled ? Time.time + 0.25f : 0f;
                    restPlace = position;
                    restTurn = rotation;
                }
            }

            for (int i = 0; i < 4; i++)
            {
                Vector3 local = Spec.Hub(i);
                local.y += Mathf.Min(Drive.drop[i], FortCarDrive.Bump);
                wheels[i].localPosition = local;
                wheels[i].localRotation = Quaternion.Euler(0f, i < 2 ? Drive.steer : 0f, 0f) * Quaternion.Euler(Drive.spin[i], 0f, 0f);
            }
            wheelSteer.localRotation = Quaternion.Euler(25f, 0f, 0f) * Quaternion.Euler(0f, 0f, -Drive.steer * 4f);

            bool running = Drive.running;
            if (running != wasRunning)
            {
                wasRunning = running;
                beam.enabled = running;
                lamp.gameObject.SetActive(running);
                if (running)
                    FortAssets.Sound($"Car/start{Kind + 1}.ogg", clip => { if (this != null) ToyWorld.Play(clip, transform.position, 0.8f, 1f, Shared); });
            }
            if (Drive.gear != lastGear)
            {
                if (running && Drive.gear > lastGear)
                    ToyWorld.Play("click", at.position, 0.7f, 0.4f, Shared);
                lastGear = Drive.gear;
            }
            brakeLight.enabled = running && Drive.braking;
            Loop(engine, running, 0.45f + Drive.rpm * 0.25f, 0.75f + Drive.rpm * 1.5f + (Drive.boosting ? 0.2f : 0f));
            Loop(tires, skidding, 0.3f, 0.9f + Mathf.Abs(Drive.speed) * 0.02f);
            Loop(honk, horn, 0.8f, 1f);
            Effects(at);

            if (Mounted && Time.time > nextText)
            {
                nextText = Time.time + 0.2f;
                float shown = Mathf.Abs(Drive.speed) * 3.6f / Fort.World;
                string gear = Drive.speed < -0.5f ? "R" : (Drive.gear + 1).ToString();
                ToyPlayer.StyleText(dash, $"{shown:0} km/h  {gear}\nFuel {Drive.fuel:0}%\nHealth {Mathf.Max(0f, Health):0}");
            }
            dash.enabled = Mounted;
        }

        private void Loop(AudioSource source, bool on, float volume, float pitch)
        {
            if (on && source.clip != null)
            {
                source.volume = volume * ToyWorld.Volume;
                source.pitch = pitch;
                if (source.isPlaying)
                    return;
                source.Play();
                SharedSounds.Share(source, Shared);
            }
            else if (source.isPlaying)
                source.Stop();
        }

        private void Effects(Transform at)
        {
            float left = Health / Spec.health;
            if (Mine && left < 0.2f)
                Hurt(10f * Time.deltaTime);
            if (gone)
                return;
            if (Mounted && Drive.fuel < 15f && Drive.fuel > 0f && Time.time > nextWarning)
            {
                nextWarning = Time.time + 6f;
                ToyWorld.Play("beep", at.position, 0.4f, 0.8f, Shared);
            }
            if (Time.time < nextSmoke)
                return;
            nextSmoke = Time.time + 0.06f;

            if (left < 0.45f)
            {
                Vector3 hood = at.TransformPoint(new Vector3(Random.Range(-0.2f, 0.2f), Spec.bottom + 0.4f, Spec.halfLength * 0.65f));
                ToyWorld.Puff(hood, Vector3.up * 1.2f, new Color(0.2f, 0.2f, 0.2f, 0.5f), 0.35f, 0.9f);
                if (left < 0.2f)
                    ToyWorld.Puff(hood, Vector3.up * 0.9f, new Color(1f, 0.55f, 0.15f, 0.9f), 0.3f, 0.3f);
            }
            if (Drive.boosting)
                for (int i = -1; i < 2; i += 2)
                    ToyWorld.Puff(at.TransformPoint(new Vector3(i * 0.29f, Spec.bottom + 0.06f, -Spec.halfLength - 0.1f)), -at.forward * 2f, new Color(0.4f, 0.75f, 1f, 0.9f), 0.22f, 0.16f);
            if (skidding)
                for (int i = 2; i < 4; i++)
                    ToyWorld.Puff(wheels[i].position + Vector3.down * (Spec.wheel * 0.8f), Vector3.up * 0.4f, new Color(0.85f, 0.85f, 0.85f, 0.35f), 0.35f, 0.7f);
        }

        /// <summary>What everyone sees. Only the PC of the owner also hurts what is near.</summary>
        public void Blow()
        {
            if (gone)
                return;
            gone = true;
            Vector3 middle = Center;
            ToyWorld.Explode(middle, 3f, 0f, guest: true);
            ToyWorld.Sparks(middle, Vector3.up, new Color32(90, 90, 96, 255), 20, 7f, 0.09f, 1.4f);
            if (!Mine)
                return;

            // Not the shared list, since this can set off the next car
            HashSet<object> blasted = new HashSet<object> { this };
            foreach (Collider near in Physics.OverlapSphere(middle, 3f, ToyPlayer.MapMask | ToyPlayer.PropMask, QueryTriggerInteraction.Ignore))
            {
                object hurt = (object)near.GetComponentInParent<IFortTarget>() ?? ToyWorld.TargetOf(near);
                if (hurt != null && blasted.Add(hurt))
                    Fort.HitCollider(near, Blast(middle, near.bounds.center));
            }
            foreach ((VRRig rig, string _) in ToyPlayer.Others())
                if (Vector3.Distance(rig.transform.position, middle) < 3f)
                    Fort.HitPlayer(rig, Blast(middle, rig.transform.position));
            if (Vector3.Distance(ToyPlayer.Head, middle) < 3f)
            {
                FortHit hit = Blast(middle, ToyPlayer.Head);
                hit.from = Fort.Me;
                Fort.HurtMe(hit);
                ToyPlayer.Push(hit.push);
            }
        }

        private FortHit Blast(Vector3 middle, Vector3 point)
        {
            float strength = 1f - Vector3.Distance(middle, point) / 3f * 0.75f;
            return new FortHit { damage = 75f * strength, structure = 200f * strength, point = point, push = ((point - middle).normalized + Vector3.up * 0.6f) * (5f * strength), blast = true, weapon = Spec.name };
        }

        private void OnDestroy()
        {
            gone = true;
            ToyWorld.Targets.Remove(this);
            FortCars.Forget(this);
        }
    }

    /// <summary>All cars, and you in one of them. A car is known by the actor number of its owner together with its id.</summary>
    public static class FortCars
    {
        private const int Most = 4;
        private const float DoorReach = 0.45f;

        public static readonly List<FortCar> All = new List<FortCar>();
        public static int kind;

        public static FortCar Riding { get; private set; }
        public static int Seat { get; private set; } = -1;

        /// <summary>Things done on this PC, for the networking. Methods that take an owner never raise them.</summary>
        public static event Action<FortCar> Spawned, Removed, Exploded, Refueled;
        /// <summary>You got into that seat (true) or out of it (false), also in cars of others.</summary>
        public static event Action<FortCar, int, bool> Seated;
        /// <summary>You hit a car of someone else.</summary>
        public static event Action<FortCar, FortHit> HitOther;

        /// <summary>Actor number of who drives the car that is running into something right now. Fort puts the owner in FortHit.from, so read this in Fort.PlayerHit.</summary>
        public static int HitDriver { get; internal set; }

        private static bool gripHeld;
        private static float turned, placedTurn;
        private static Vector3 offset;

        public static void Enable()
        {
            Fort.Set("Car", true);
            Fort.Died += Leave;
        }

        public static void Disable()
        {
            Fort.Died -= Leave;
            Leave();
            for (int i = All.Count - 1; i >= 0; i--)
                Destroy(All[i]);
            Fort.Set("Car", false);
        }

        public static void Update()
        {
            Fort.Tick();
            if (!ToyPlayer.Ready || !ToyWorld.Exists)
                return;

            float delta = Time.deltaTime;
            FortCarInput input = Riding != null && Seat == 0 ? Read() : default;
            if (Riding != null && Seat == 0 && Riding.Mine)
                Riding.input = input;
            for (int i = All.Count - 1; i >= 0; i--)
            {
                FortCar car = All[i];
                car.Tick(delta);
                if (i < All.Count && All[i] == car && car.Mine && car != Riding && car.transform.position.y < ToyPlayer.Head.y - 80f)
                    RemoveMine(car);
            }

            bool grip = ToyPlayer.Grip(true), pressed = grip && !gripHeld;
            gripHeld = grip;
            if (Riding != null)
            {
                Ride();
                if (pressed && Near(Riding, Seat) && Fort.TakeGrip("Car"))
                    Leave();
            }
            else if (pressed && Fort.Alive && Fort.Mode == FortMode.Combat)
                TryEnter();
        }

        /// <summary>What you do at the wheel. In a car of someone else the networking sends it to the owner.</summary>
        public static FortCarInput Read()
        {
            Vector2 stick = ToyPlayer.Stick(true);
            float pedals = Controllers.rightTrigger - Controllers.leftTrigger;
            return new FortCarInput
            {
                steer = Mathf.Abs(stick.x) < 0.12f ? 0f : stick.x,
                gas = Mathf.Abs(pedals) > 0.08f ? pedals : Mathf.Abs(stick.y) > 0.35f ? stick.y : 0f,
                drift = ToyPlayer.Primary(true),
                boost = ToyPlayer.Grip(false),
                horn = ToyPlayer.Primary(false)
            };
        }

        #region Getting in and out
        public static bool Near(FortCar car, int seat)
        {
            ToyPlayer.Hand(true, out Vector3 hand, out _);
            return Vector3.Distance(hand, car.transform.TransformPoint(car.Drive.kind.doors[seat])) < DoorReach;
        }

        private static void TryEnter()
        {
            foreach (FortCar car in All)
                for (int seat = 0; seat < car.Others.Length; seat++)
                    if (car.Others[seat] < 0 && Near(car, seat) && Fort.TakeGrip("Car"))
                    {
                        Enter(car, seat);
                        return;
                    }
        }

        public static void Enter(FortCar car, int seat)
        {
            Leave();
            Riding = car;
            Seat = seat;
            car.SetMounted(true);
            if (seat == 0)
                Fort.Mode = FortMode.Drive;

            Transform player = References.Player.transform;
            turned = Mathf.DeltaAngle(References.HeadCollider.transform.eulerAngles.y, player.eulerAngles.y);
            offset = -(Quaternion.Euler(0f, turned, 0f) * HeadInRig());
            placedTurn = player.eulerAngles.y;
            ToyWorld.Play("clang", car.transform.position, 0.4f, 0.5f, Fort.Shared);
            ToyPlayer.Vibrate(true, 1f, 0.1f);
            Seated?.Invoke(car, seat, true);
            Ride();
        }

        public static void Leave()
        {
            if (Riding == null)
                return;
            FortCar car = Riding;
            int seat = Seat;
            Vector3 velocity = car.Body.isKinematic ? Vector3.zero : car.Body.linearVelocity;
            Vector3 spot = Outside(car, seat);
            Unseat(car, seat);
            ToyPlayer.Carry(spot, velocity);
            ToyWorld.Play("clang", car.transform.position, 0.4f, 0.45f, Fort.Shared);
            Seated?.Invoke(car, seat, false);
        }

        private static void Unseat(FortCar car, int seat)
        {
            Riding = null;
            Seat = -1;
            if (seat == 0)
            {
                car.input = default;
                if (Fort.Mode == FortMode.Drive)
                    Fort.Mode = FortMode.Combat;
            }
            car.SetMounted(false);
        }

        private static Vector3 Outside(FortCar car, int seat)
        {
            Quaternion facing = Facing(car);
            Vector3 middle = car.transform.position;
            float side = Mathf.Sign(car.Drive.kind.doors[seat].x), wide = car.Drive.kind.halfWidth + 0.5f;
            foreach (float way in new[] { side, -side })
            {
                Vector3 spot = middle + facing * new Vector3(way * wide, 0.8f, car.Drive.kind.doors[seat].z);
                if (!Physics.CheckSphere(spot, 0.3f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) && !Physics.Linecast(middle + Vector3.up * 0.8f, spot, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                    return spot;
            }
            return middle + Vector3.up * 2.3f;
        }

        private static Quaternion Facing(FortCar car)
        {
            Vector3 forward = car.transform.forward;
            // On its nose or tail the car has no heading, the roof then points where the hood did
            if (Mathf.Abs(forward.y) > 0.9f)
                forward = car.transform.up * -Mathf.Sign(forward.y);
            return Quaternion.LookRotation(new Vector3(forward.x, 0f, forward.z), Vector3.up);
        }

        private static Vector3 HeadInRig()
        {
            Transform player = References.Player.transform;
            return Quaternion.Inverse(player.rotation) * (References.HeadCollider.transform.position - player.position);
        }

        // The play space sticks to the seat, not the head, so you can still lean and look around
        private static void Ride()
        {
            FortCar car = Riding;
            float extra = Mathf.DeltaAngle(placedTurn, References.Player.transform.eulerAngles.y);
            if (Mathf.Abs(extra) > 0.05f)
            {
                // Snap turning goes around the head
                Vector3 head = HeadInRig(), kept = offset + Quaternion.Euler(0f, turned, 0f) * head;
                turned += extra;
                offset = kept - Quaternion.Euler(0f, turned, 0f) * head;
            }

            Quaternion facing = Facing(car);
            Vector3 eye = car.transform.TransformPoint(car.Drive.kind.eyes[Seat]);
            eye.y = Mathf.Max(eye.y, car.transform.position.y + 0.5f);
            Quaternion turn = facing * Quaternion.Euler(0f, turned, 0f);
            placedTurn = turn.eulerAngles.y;
            VRRig rig = References.LocalRig;
            Vector3 stood = rig.transform.position;
            Quaternion turning = turn * Quaternion.Inverse(References.Player.transform.rotation);
            References.Player.TeleportTo(eye + facing * offset, turn);
            // TeleportTo drops the rig to the floor of the play space, and Photon can send it before the game puts it back
            if (rig.enabled)
            {
                rig.transform.rotation = turning * rig.transform.rotation;
                rig.transform.position = ToyPlayer.Camera.position + (rig.headConstraint.rotation * rig.head.trackingPositionOffset + rig.transform.rotation * rig.headBodyOffset) * rig.lastScaleFactor;
            }
            else
                rig.transform.position = stood;
        }
        #endregion

        #region Your own cars
        public static void Spawn()
        {
            if (!ToyPlayer.Ready || !ToyWorld.Exists)
            {
                ToyPlayer.Error("Turn on Cars first.");
                return;
            }
            int mine = 0;
            FortCar oldest = null;
            foreach (FortCar car in All)
                if (car.Mine && ++mine > 0 && oldest == null && car != Riding)
                    oldest = car;
            if (mine >= Most && oldest != null)
                RemoveMine(oldest);

            Vector3 way = Vector3.ProjectOnPlane(ToyPlayer.Forward, Vector3.up);
            way = way.sqrMagnitude > 0.001f ? way.normalized : Vector3.forward;
            Vector3 spot = ToyPlayer.Head + way * 2.2f;
            Vector3 up = Vector3.up;
            if (Physics.Raycast(spot + Vector3.up, Vector3.down, out RaycastHit floor, 20f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
            {
                spot = floor.point;
                if (floor.normal.y > 0.5f)
                    up = floor.normal;
            }
            // Sideways, with the door of the driver toward you
            FortCar made = FortCar.Make(Fort.Me, true, Fort.NextId(), kind, spot + up * 0.3f, Quaternion.LookRotation(Vector3.Cross(way, up), up));
            All.Add(made);
            Spawned?.Invoke(made);
        }

        private static void RemoveMine(FortCar car)
        {
            if (Riding == car)
                Leave();
            Removed?.Invoke(car);
            Destroy(car);
        }

        public static void RemoveAll()
        {
            for (int i = All.Count - 1; i >= 0; i--)
                if (All[i].Mine)
                    RemoveMine(All[i]);
        }

        public static void Refuel()
        {
            for (int i = 0; i < All.Count; i++)
                if (All[i].Mine)
                    All[i].Fill();
                else if (All[i] == Riding)
                    Refueled?.Invoke(All[i]);
        }

        public static void Explode(FortCar car)
        {
            if (Riding == car)
                Leave();
            car.Blow();
            Exploded?.Invoke(car);
            Destroy(car);
        }

        public static void TellHit(FortCar car, FortHit hit) => HitOther?.Invoke(car, hit);

        private static void Destroy(FortCar car)
        {
            Forget(car);
            if (car != null)
                Object.Destroy(car.gameObject);
        }

        public static void Forget(FortCar car)
        {
            All.Remove(car);
            if (ReferenceEquals(Riding, car))
            {
                Riding = null;
                Seat = -1;
                if (Fort.Mode == FortMode.Drive)
                    Fort.Mode = FortMode.Combat;
            }
        }
        #endregion

        #region From the networking
        public static FortCar Find(int owner, ushort id)
        {
            foreach (FortCar car in All)
                if (car.Id == id && car.Owner == owner)
                    return car;
            return null;
        }

        public static void Place(int owner, ushort id, int kind, Vector3 position, Quaternion rotation)
        {
            if (!ToyWorld.Exists || kind < 0 || kind >= FortCarKind.All.Length || Find(owner, id) != null)
                return;
            int count = 0;
            foreach (FortCar car in All)
                if (car.Owner == owner)
                    count++;
            if (count < Most)
                All.Add(FortCar.Make(owner, false, id, kind, position, rotation));
        }

        public static void SetState(int owner, ushort id, FortCarState state)
        {
            FortCar car = Find(owner, id);
            if (car != null && !car.Mine)
                car.Follow(state);
        }

        /// <summary>Someone else sat down. If you were in that seat you get out.</summary>
        public static void Sit(int owner, ushort id, int seat, int actor)
        {
            FortCar car = Find(owner, id);
            if (car == null || seat < 0 || seat >= car.Others.Length)
                return;
            if (Riding == car && Seat == seat)
                Leave();
            Stand(actor);
            car.Others[seat] = actor;
        }

        /// <summary>Someone else got out of whatever car they were in.</summary>
        public static void Stand(int actor)
        {
            foreach (FortCar car in All)
                for (int i = 0; i < car.Others.Length; i++)
                    if (car.Others[i] == actor)
                    {
                        car.Others[i] = -1;
                        if (i == 0)
                            car.input = default;
                    }
        }

        /// <summary>The driver of one of your cars moved the wheel. Ignored from anyone who is not at it.</summary>
        public static void Steer(ushort id, int actor, FortCarInput input)
        {
            FortCar car = Find(Fort.Me, id);
            if (car != null && car.Mine && car.Others[0] == actor)
                car.input = input;
        }

        public static void Hurt(ushort id, FortHit hit)
        {
            FortCar car = Find(Fort.Me, id);
            if (car != null && car.Mine)
                car.TakeHit(hit);
        }

        public static void Fill(ushort id)
        {
            FortCar car = Find(Fort.Me, id);
            if (car != null && car.Mine)
                car.Fill();
        }

        public static void Explode(int owner, ushort id)
        {
            FortCar car = Find(owner, id);
            if (car == null || car.Mine)
                return;
            if (Riding == car)
                Leave();
            car.Blow();
            Destroy(car);
        }

        public static void Remove(int owner, ushort id)
        {
            FortCar car = Find(owner, id);
            if (car == null || car.Mine)
                return;
            if (Riding == car)
                Leave();
            Destroy(car);
        }

        public static void RemoveFrom(int owner)
        {
            Stand(owner);
            for (int i = All.Count - 1; i >= 0; i--)
                if (!All[i].Mine && All[i].Owner == owner)
                    Remove(owner, All[i].Id);
        }
        #endregion
    }
}
