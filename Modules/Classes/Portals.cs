/*
 * ii's Stupid Menu  Modules/Classes/Portals.cs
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

using iiMenu.Modules.Classes.Gore;
using iiMenu.Modules.Classes.Lighting;
using iiMenu.Modules.Classes.Toys;
using iiMenu.Libraries.Audio;
using GorillaLocomotion;
using HarmonyLib;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Modules.Categories;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes
{
    /// <summary>The portal gun and its two portals: placing them, walking through them, and the views through them.</summary>
    public static class Portals
    {
        private const string User = "portals";
        // Half of the opening for a player of normal size
        public const float HalfWidth = 0.5f, HalfHeight = 0.875f;
        private const float OpenTime = 0.35f, ShotSpeed = 70f, ShotDelay = 0.4f;
        private const float FloorExitSpeed = 5f;

        public static readonly Color32 Blue = new Color32(0, 120, 253, 255), Orange = new Color32(254, 150, 3, 255);

        public static bool HighQuality;

        /// <summary>Forward points out of the surface and up is the top of the oval.</summary>
        public sealed class Portal
        {
            public bool orange;
            public Vector3 position;
            public Quaternion rotation;
            public float scale, openedAt, linkedAt;
            public Collider surface;
            public GameObject root;
            public Portal other;
            public Matrix4x4 toWorld, toLocal;

            public Vector3 Normal => rotation * Vector3.forward;
            public Color Tint => orange ? Orange : Blue;
            public bool Linked => other != null;
            public bool Walkable => Linked && Opened >= 0.5f;
            public float Opened => Mathf.Clamp01((Time.time - openedAt) / OpenTime);

            public void Place(Vector3 at, Quaternion turned, float size)
            {
                position = at;
                rotation = turned;
                scale = size;
                toWorld = Matrix4x4.TRS(at, turned, Vector3.one);
                toLocal = toWorld.inverse;
            }

            public Vector3 Local(Vector3 world) => toLocal.MultiplyPoint3x4(world);

            public Quaternion Turn => other.rotation * Quaternion.Euler(0f, 180f, 0f) * Quaternion.Inverse(rotation);

            /// <summary>From this side to the other side.</summary>
            public Matrix4x4 Through => other.toWorld * Flip * toLocal;

            /// <summary>1 on the edge of the oval, less inside it.</summary>
            public float Edge(Vector3 local) => new Vector2(local.x / (HalfWidth * scale), local.y / (HalfHeight * scale)).magnitude;

            public bool InOpening(Vector3 local, float grow = 1f) =>
                Mathf.Abs(local.x) < HalfWidth * scale * grow && Mathf.Abs(local.y) < HalfHeight * scale * grow;
        }

        private static readonly Matrix4x4 Flip = Matrix4x4.Rotate(Quaternion.Euler(0f, 180f, 0f));

        private sealed class Shot
        {
            public bool orange, fits;
            public Vector3 from, to, normal;
            public Quaternion rotation;
            public Vector3 center;
            public Collider surface;
            public float at, scale;
        }

        // Blue, orange
        private static readonly Portal[] portals = new Portal[2];
        private static readonly Shot[] shots = new Shot[2];
        private static GameObject gun, runner;
        private static Transform muzzle, gunModel;
        private static Quaternion gunRest;
        private static Vector3 gunRestPosition;
        private static readonly Renderer[] glows = new Renderer[2];
        private static readonly MeshRenderer[] orbs = new MeshRenderer[2];
        private static readonly Transform[] brackets = new Transform[2];
        private static bool swapped, swapHeld, hooked;
        private static float nextShot, recoil, armedAt;

        public static Portal Get(bool orange) => portals[orange ? 1 : 0];
        private static Vector3 Up => References.Player.transform.up;

        #region Gun

        private sealed class Runner : MonoBehaviour
        {
            private void FixedUpdate() => Step();
        }

        public static void Update()
        {
            if (!ToyPlayer.Ready)
                return;
            if (!hooked)
                Enable();
            if (gun == null)
                TakeGun();

            Aim();
            MoveShots();
            Idle();
        }

        private static void Enable()
        {
            hooked = true;
            PreloadSounds();
            ToyWorld.Use(User);
            pass = new PortalPass();
            runner = new GameObject("iiMenu_Portals");
            Object.DontDestroyOnLoad(runner);
            runner.AddComponent<Runner>();
            MakeSolid();
            Application.onBeforeRender += BeforeRender;
            RenderPipelineManager.beginCameraRendering += OnCamera;

            for (int i = 0; i < 2; i++)
            {
                Color32 color = i == 1 ? Orange : Blue;
                Material glow = ToyKit.Blended(ToyKit.Dot, true);
                glow.color = color;
                OwnedAssets.Track(runner, glow);
                orbs[i] = ToyKit.Quad("Orb", runner.transform, glow);
                orbs[i].enabled = false;

                ToyMesh bracket = new ToyMesh();
                const int steps = 9;
                for (int s = 0; s < steps; s++)
                {
                    Vector3 Point(int step, float radius)
                    {
                        float angle = Mathf.Lerp(-58f, 58f, step / (float)steps) * Mathf.Deg2Rad;
                        return new Vector3(Mathf.Cos(angle) * radius * 0.62f * (i == 1 ? 1f : -1f), Mathf.Sin(angle) * radius);
                    }
                    bracket.Quad(Point(s, 0.72f), Point(s, 1f), Point(s + 1, 1f), Point(s + 1, 0.72f), color, true);
                }
                brackets[i] = bracket.Make("Bracket", runner.transform).transform;
            }
            ToyKit.Flush();
        }

        private static void TakeGun()
        {
            gun = Libraries.Core.Assets.LoadObject<GameObject>("PortalGun");
            gun.transform.SetParent(References.LocalRig.rightHandTransform.parent, false);
            gunModel = gun.transform.Find("PortalGun");
            gunRest = gunModel.localRotation;
            gunRestPosition = gunModel.localPosition;
            muzzle = gunModel.Find("Ray");
            glows[0] = gunModel.Find("Light").GetComponent<Renderer>();
            glows[1] = gunModel.Find("Light/Tube").GetComponent<Renderer>();
            foreach (Renderer glow in glows)
                OwnedAssets.Track(gun, glow.material);
            Glow(swapped);
            Play("portalgun_powerup", gun.transform.position, 0.7f);
        }

        private static void Glow(bool orange)
        {
            foreach (Renderer glow in glows)
                glow.material.color = orange ? Orange : Blue;
        }

        private static void Aim()
        {
            recoil = Mathf.MoveTowards(recoil * Mathf.Exp(-9f * Time.deltaTime), 0f, Time.deltaTime * 0.1f);
            // The model hangs off a hand that is scaled, so the kick is worked out in the world and put back
            Vector3 back = gun.transform.InverseTransformVector(-muzzle.forward * (0.05f * recoil * ToyPlayer.Scale));
            gunModel.localPosition = gunRestPosition + back;
            gunModel.localRotation = gunRest;
            Vector3 side = Vector3.Cross(Up, muzzle.forward);
            if (side.sqrMagnitude > 0.01f)
                gunModel.RotateAround(ToyPlayer.HandTransform(false).position, side, -7f * recoil);

            Vector3 from = muzzle.position, along = muzzle.forward;
            bool hit = Physics.Raycast(from, along, out RaycastHit seen, 512f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore);
            Crosshair(hit ? seen.point : from + along * 20f, hit ? seen.normal : -along, along);

            bool swap = ToyPlayer.Grip(false);
            if (swap && !swapHeld)
            {
                swapped = !swapped;
                Glow(swapped);
                Play("portalgun_fizzle", from, 0.4f);
            }
            swapHeld = swap;

            bool right = ToyPlayer.Trigger(false), left = ToyPlayer.Trigger(true);
            if ((right || left) && Time.time > nextShot)
            {
                nextShot = Time.time + ShotDelay;
                Fire(right ? swapped : !swapped, from, along, hit, seen);
            }

            if (ToyPlayer.Primary(false) && (portals[0] != null || portals[1] != null))
            {
                Close(portals[0]);
                Close(portals[1]);
            }
        }

        private static void Crosshair(Vector3 point, Vector3 normal, Vector3 along)
        {
            float size = Mathf.Clamp(Vector3.Distance(point, ToyPlayer.Head) * 0.045f, 0.015f * ToyPlayer.Scale, 0.9f);
            for (int i = 0; i < 2; i++)
            {
                // Thin until that portal is out, the way the game fills its crosshair in
                float width = portals[i] != null ? 1f : 0.55f;
                brackets[i].SetPositionAndRotation(point + normal * 0.02f - along * (size * 0.3f), ToyPlayer.Camera.rotation);
                brackets[i].localScale = new Vector3(size * width, size * width, size);
            }
        }

        public static void Fire(bool orange, Vector3 from, Vector3 along, bool hit, RaycastHit seen)
        {
            Glow(orange);
            recoil = 1f;
            ToyPlayer.Vibrate(false, 1f, 0.08f);
            Play(orange ? "portalgun_orange" : "portalgun_blue", from, 0.8f);
            Color color = orange ? Orange : Blue;
            ToyWorld.Puff(from, along * 0.4f, color, 0.14f * ToyPlayer.Scale, 0.12f);

            Shot shot = new Shot { orange = orange, from = from, to = hit ? seen.point : from + along * 60f, normal = hit ? seen.normal : -along, at = Time.time, scale = ToyPlayer.Scale };
            if (hit)
            {
                shot.surface = seen.collider;
                shot.fits = Fit(seen, along, Get(!orange), shot.scale, out shot.center, out shot.rotation);
            }
            shots[orange ? 1 : 0] = shot;
            orbs[orange ? 1 : 0].enabled = true;
        }

        private static void MoveShots()
        {
            for (int i = 0; i < 2; i++)
            {
                Shot shot = shots[i];
                if (shot == null)
                    continue;

                float length = Vector3.Distance(shot.from, shot.to), gone = (Time.time - shot.at) * ShotSpeed;
                Vector3 along = (shot.to - shot.from) / Mathf.Max(length, 0.001f);
                Vector3 last = shot.from + along * Mathf.Max(0f, gone - ShotSpeed * Time.deltaTime);
                Vector3 now = shot.from + along * Mathf.Min(gone, length);
                Color color = shot.orange ? Orange : Blue;
                orbs[i].transform.SetPositionAndRotation(now, Quaternion.LookRotation(now - ToyPlayer.Head));
                orbs[i].transform.localScale = Vector3.one * (0.3f * shot.scale * Random.Range(0.8f, 1.2f));
                ToyWorld.Trace(last, now, color, 0.035f, 0.16f);
                for (int s = 0; s < 3; s++)
                    ToyWorld.Puff(Vector3.Lerp(last, now, Random.value) + Random.insideUnitSphere * (0.04f * shot.scale), Random.insideUnitSphere * 0.4f, color, 0.05f * shot.scale, 0.3f);
                if (gone < length)
                    continue;

                orbs[i].enabled = false;
                shots[i] = null;
                // The other portal may have landed on the same spot while this one was in the air
                if (shot.fits && (Get(!shot.orange) == null || !Overlaps(Get(!shot.orange), shot.center, shot.rotation, shot.scale, out _)))
                    Open(shot.orange, shot.center, shot.rotation, shot.scale, shot.surface);
                else if (shot.surface != null)
                    Fail(shot.to, shot.normal, color, shot.scale);
            }
        }

        // The game sprays flat drops away from the spot and leaves a knot of light in the middle
        private static void Fail(Vector3 point, Vector3 normal, Color color, float scale)
        {
            Play("portal_invalid", point);
            Quaternion facing = Quaternion.LookRotation(normal);
            for (int i = 0; i < 90; i++)
            {
                Vector2 spread = Random.insideUnitCircle.normalized * Random.Range(0.6f, 3.4f);
                ToyWorld.Puff(point + normal * 0.03f, facing * new Vector3(spread.x, spread.y, Random.Range(0.1f, 0.9f)) * scale, color, Random.Range(0.04f, 0.1f) * scale, Random.Range(0.35f, 0.8f));
            }
            Color bright = Color.Lerp(color, Color.white, 0.35f);
            for (int i = 0; i < 5; i++)
                ToyWorld.Bolt(point + normal * 0.05f + Random.insideUnitSphere * (0.15f * scale), point + normal * 0.05f + Random.insideUnitSphere * (0.15f * scale), bright, 0.008f, 0.35f);
            ToyWorld.Light(point, normal, color, 1f * scale, 0.35f);
        }

        #endregion

        #region Placing

        private static readonly Vector2[] rim = MakeRim(20);

        private static Vector2[] MakeRim(int count)
        {
            Vector2[] points = new Vector2[count];
            for (int i = 0; i < count; i++)
                points[i] = new Vector2(Mathf.Cos(i * Mathf.PI * 2f / count), Mathf.Sin(i * Mathf.PI * 2f / count));
            return points;
        }

        /// <summary>Whether there is wall behind this point of the oval, and how far it sticks out in front of it.</summary>
        private static bool Backed(Vector3 point, Vector3 normal, float scale, out float height, out Vector3 facing)
        {
            float reach = 0.4f * scale;
            height = 0f;
            facing = normal;
            if (!Physics.Raycast(point + normal * reach, -normal, out RaycastHit hit, reach + 0.28f * scale, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                return false;
            height = reach - hit.distance;
            facing = hit.normal;
            return Vector3.Dot(hit.normal, normal) > 0.35f && height < 0.22f * scale;
        }

        private static bool Overlaps(Portal other, Vector3 center, Quaternion rotation, float scale, out Vector3 away)
        {
            away = Vector3.zero;
            if (Vector3.Dot(other.Normal, rotation * Vector3.forward) < 0.5f)
                return false;
            Vector3 local = other.Local(center);
            if (Mathf.Abs(local.z) > 0.6f * scale)
                return false;
            // Turned against each other the two ovals need more room
            float twist = Mathf.Abs(Vector3.Dot(other.rotation * Vector3.up, rotation * Vector3.up));
            float wide = Mathf.Lerp((HalfWidth + HalfHeight) * 0.5f, HalfWidth, twist) * (other.scale + scale), tall = HalfHeight * (other.scale + scale);
            Vector2 apart = new Vector2(local.x / wide, local.y / tall);
            if (apart.magnitude >= 1.06f)
                return false;
            Vector2 way = apart.magnitude < 0.05f ? Vector2.right : apart.normalized;
            away = other.rotation * new Vector3(way.x * wide, way.y * tall);
            return true;
        }

        /// <summary>Finds the closest spot to the hit where the whole oval has surface behind it. The maps are bumpy, so a few loose edges are fine.</summary>
        public static bool Fit(RaycastHit hit, Vector3 look, Portal other, float scale, out Vector3 center, out Quaternion rotation)
        {
            center = hit.point;
            rotation = Quaternion.identity;
            if (hit.rigidbody != null && !hit.rigidbody.isKinematic)
                return false;

            Vector3 up = Up, sum = hit.normal * 2f;
            Quaternion rough = Quaternion.LookRotation(hit.normal, Mathf.Abs(Vector3.Dot(hit.normal, up)) > 0.9f ? look : up);
            for (int i = 0; i < rim.Length; i += 2)
                if (Backed(hit.point + rough * new Vector3(rim[i].x, rim[i].y) * (0.45f * scale), hit.normal, scale, out _, out Vector3 facing))
                    sum += facing;
            Vector3 normal = sum.normalized;

            // Nearly straight walls and floors are made exactly straight, so walking through does not tilt the view
            float tilt = Vector3.Dot(normal, up);
            if (Mathf.Abs(tilt) < 0.1f)
                normal = Vector3.ProjectOnPlane(normal, up).normalized;
            else if (Mathf.Abs(tilt) > 0.98f)
                normal = up * Mathf.Sign(tilt);

            Vector3 top = Vector3.ProjectOnPlane(Mathf.Abs(tilt) > 0.7f ? look : up, normal);
            if (top.sqrMagnitude < 0.01f)
                top = Vector3.ProjectOnPlane(ToyPlayer.Camera.up, normal);
            rotation = Quaternion.LookRotation(normal, top);

            Vector3 spot = center, best = center;
            int bestLoose = int.MaxValue;
            float bestHeight = 0f;
            for (int step = 0; step < 48; step++)
            {
                Vector2 push = Vector2.zero;
                int loose = 0;
                float high = -1f;
                foreach (Vector2 point in rim)
                {
                    Vector3 at = spot + rotation * new Vector3(point.x * HalfWidth, point.y * HalfHeight) * scale;
                    if (Backed(at, normal, scale, out float height, out _) && !Physics.Linecast(spot + normal * (0.35f * scale), at + normal * (0.35f * scale), ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                        high = Mathf.Max(high, height);
                    else
                    {
                        loose++;
                        push -= point;
                    }
                    if (Backed(Vector3.Lerp(spot, at, 0.5f), normal, scale, out height, out _))
                        high = Mathf.Max(high, height);
                }

                bool taken = other != null && Overlaps(other, spot, rotation, scale, out Vector3 away);
                if (!taken && loose < bestLoose)
                {
                    bestLoose = loose;
                    best = spot;
                    bestHeight = high;
                }
                if (!taken && loose == 0)
                    break;

                Vector3 move = Vector3.zero;
                if (taken)
                {
                    Overlaps(other, spot, rotation, scale, out away);
                    move = Vector3.ProjectOnPlane(away, normal).normalized;
                }
                if (push.sqrMagnitude > 0.05f)
                    move += (rotation * new Vector3(push.x, push.y)).normalized;
                if (move.sqrMagnitude < 0.01f)
                    break;
                spot += move.normalized * (0.05f * scale);
                if (!Backed(spot, normal, scale, out float middle, out _))
                    break;
                spot += normal * middle;
            }

            if (bestLoose > rim.Length * 0.3f)
                return false;
            center = best + normal * (Mathf.Max(0f, bestHeight) + 0.012f * scale);
            return true;
        }

        public static void Open(bool orange, Vector3 center, Quaternion rotation, float scale, Collider surface)
        {
            int slot = orange ? 1 : 0;
            Burst(portals[slot], 26);
            Remove(portals[slot]);

            Portal portal = new Portal { orange = orange, surface = surface, openedAt = Time.time, other = portals[1 - slot] };
            portal.Place(center, rotation, scale);
            portal.root = new GameObject(orange ? "iiMenu_OrangePortal" : "iiMenu_BluePortal");
            portal.root.transform.SetParent(runner.transform, false);
            portal.root.transform.SetPositionAndRotation(center, rotation);

            portals[slot] = portal;
            if (portal.other != null)
            {
                portal.other.other = portal;
                portal.linkedAt = portal.other.linkedAt = Time.time + OpenTime * 0.5f;
            }
            Play("portal_open" + Random.Range(1, 4), center);
            ToyWorld.Light(center, portal.Normal, portal.Tint, 2.6f * scale, 0.5f);
            Burst(portal, 40);
        }

        private static void Close(Portal portal)
        {
            if (portal == null)
                return;
            Play("portal_close", portal.position);
            Burst(portal, 60);
            ToyWorld.Light(portal.position, portal.Normal, portal.Tint, 2f * portal.scale, 0.35f);
            Remove(portal);
        }

        private static void Remove(Portal portal)
        {
            if (portal == null)
                return;
            if (passing == portal || passing != null && passing.other == portal)
                SetPassing(null);
            if (portal.other != null)
                portal.other.other = null;
            Forget(portal);
            portals[portal.orange ? 1 : 0] = null;
            Object.Destroy(portal.root);
        }

        private static void Burst(Portal portal, int count)
        {
            for (int i = 0; portal != null && i < count; i++)
                RimSpark(portal, Random.Range(0.2f, 1.1f), 0.5f);
        }

        private static void RimSpark(Portal portal, float speed, float life)
        {
            float angle = Random.value * Mathf.PI * 2f;
            Vector3 edge = new Vector3(Mathf.Cos(angle) * HalfWidth, Mathf.Sin(angle) * HalfHeight) * portal.scale;
            Vector3 along = new Vector3(-Mathf.Sin(angle) * HalfWidth, Mathf.Cos(angle) * HalfHeight).normalized;
            ToyWorld.Puff(portal.toWorld.MultiplyPoint3x4(edge + Vector3.forward * 0.01f),
                portal.rotation * (along * 0.7f + edge.normalized * 0.35f + Vector3.forward * 0.5f) * (speed * portal.scale),
                Color.Lerp(portal.Tint, Color.white, Random.value * 0.3f), Random.Range(0.012f, 0.035f) * portal.scale, life * Random.Range(0.6f, 1.4f));
        }

        private static float nextSpark;

        private static void Idle()
        {
            foreach (Portal portal in portals)
            {
                // The map piece it was on is gone, so there is nothing to walk out of
                if (portal != null && (portal.surface == null || !portal.surface.enabled || !portal.surface.gameObject.activeInHierarchy))
                {
                    Close(portal);
                    return;
                }
            }
            if (Time.time < nextSpark)
                return;
            nextSpark = Time.time + 0.06f;
            foreach (Portal portal in portals)
                if (portal != null)
                    RimSpark(portal, 0.12f, 1f);
        }

        #endregion

        #region Going through

        // The portal the player is close enough to go through. The map does not stop the body while this is set.
        private static Portal passing;
        private static Transform solid, ground;
        private static readonly BoxCollider[] frame = new BoxCollider[4];
        private static LayerMask bodyExclude, headExclude;
        private static Vector3 lastHead;
        private static readonly Collider[] near = new Collider[48];
        private static readonly Dictionary<Rigidbody, float> sent = new Dictionary<Rigidbody, float>();

        public static Portal Passing => passing;

        // While the map is ignored, these four boxes are the wall around the opening and one more is the floor in front of it
        private static void MakeSolid()
        {
            solid = new GameObject("iiMenu_PortalFrame").transform;
            solid.SetParent(runner.transform, false);
            for (int i = 0; i < 4; i++)
                frame[i] = Box("Side");
            ground = Box("Ground").transform;
            solid.gameObject.SetActive(false);

            static BoxCollider Box(string name)
            {
                GameObject made = new GameObject(name) { layer = ToyPlayer.PropLayer };
                made.transform.SetParent(solid, false);
                BoxCollider box = made.AddComponent<BoxCollider>();
                int body = 1 << References.BodyCollider.gameObject.layer;
                box.includeLayers = body;
                box.excludeLayers = ~body;
                box.layerOverridePriority = 100;
                return box;
            }
        }

        private static Vector3 Feet()
        {
            Bounds body = References.BodyCollider.bounds;
            Vector3 head = ToyPlayer.Camera.position;
            float length = body.size.y > 0.05f ? Mathf.Clamp(Vector3.Dot(head - body.center, Up) + body.extents.y, 0.2f, 2f * ToyPlayer.Scale) : 0.7f * ToyPlayer.Scale;
            return head - Up * length;
        }

        private static void Step()
        {
            if (!ToyPlayer.Ready)
                return;
            SetPassing(FindPassing());
            if (passing != null)
                PlaceGround();
            foreach (Portal portal in portals)
                if (portal != null && portal.Walkable)
                    SendObjects(portal);
        }

        private static Portal FindPassing()
        {
            Vector3 head = ToyPlayer.Camera.position, feet = Feet(), velocity = References.Rigidbody.linearVelocity;
            Portal found = null;
            float closest = float.MaxValue;
            foreach (Portal portal in portals)
            {
                if (portal == null || !portal.Walkable)
                    continue;
                Vector3 up = portal.Local(head), down = portal.Local(feet);
                Vector3 first = down.z < up.z ? down : up;
                float reach = (0.4f + Mathf.Max(0f, -Vector3.Dot(velocity, portal.Normal)) * 0.07f) * portal.scale;
                bool flat = Mathf.Abs(Vector3.Dot(portal.Normal, Up)) > 0.7f;
                if (first.z > reach || up.z < -1f || !portal.InOpening(flat ? first : up, 1.12f))
                    continue;
                float distance = Mathf.Abs(up.z);
                if (distance >= closest)
                    continue;
                closest = distance;
                found = portal;
            }
            return found;
        }

        private static void SetPassing(Portal portal)
        {
            if (passing == portal)
                return;
            CapsuleCollider body = References.BodyCollider;
            SphereCollider head = References.HeadCollider;
            if (passing == null)
            {
                bodyExclude = body.excludeLayers;
                headExclude = head.excludeLayers;
                int map = References.Player.locomotionEnabledLayers.value;
                body.excludeLayers |= map;
                head.excludeLayers |= map;
            }
            else if (portal == null)
            {
                body.excludeLayers = bodyExclude;
                head.excludeLayers = headExclude;
            }
            passing = portal;
            solid.gameObject.SetActive(portal != null);
            if (portal == null)
                return;

            solid.SetPositionAndRotation(portal.position, portal.rotation);
            float wide = HalfWidth * portal.scale, tall = HalfHeight * portal.scale, thick = 1.2f * portal.scale, deep = 2f * portal.scale;
            for (int i = 0; i < 4; i++)
            {
                bool side = i < 2;
                float way = i % 2 == 0 ? 1f : -1f;
                frame[i].center = side ? new Vector3(way * (wide + thick / 2f), 0f, -deep / 2f) : new Vector3(0f, way * (tall + thick / 2f), -deep / 2f);
                frame[i].size = side ? new Vector3(thick, (tall + thick) * 2f, deep) : new Vector3((wide + thick) * 2f, thick, deep);
            }
        }

        private static void PlaceGround()
        {
            bool wall = Mathf.Abs(Vector3.Dot(passing.Normal, Up)) < 0.7f;
            Vector3 stand = ToyPlayer.Camera.position;
            float depth = passing.Local(stand).z, front = 0.2f * passing.scale;
            if (depth < front)
                stand += passing.Normal * (front - depth);
            bool found = Physics.Raycast(stand, -Up, out RaycastHit floor, 1.6f * passing.scale, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore);
            ground.gameObject.SetActive(wall && found);

            float bottom = -HalfHeight * passing.scale;
            if (wall && found)
            {
                const float thick = 0.4f;
                ground.SetPositionAndRotation(floor.point - floor.normal * (thick / 2f), Quaternion.FromToRotation(Vector3.up, floor.normal));
                ground.GetComponent<BoxCollider>().size = new Vector3(2f, thick, 2f);
                // No step to climb when the portal hangs a little above the floor
                float level = passing.Local(floor.point).y;
                if (level > bottom - 0.45f * passing.scale)
                    bottom = Mathf.Min(bottom, level - 0.02f);
            }
            Vector3 size = frame[3].size;
            frame[3].center = new Vector3(0f, bottom - size.y / 2f, frame[3].center.z);
        }

        /// <summary>Takes the player along when their eyes went through a portal since the last frame.</summary>
        private static void Cross()
        {
            Vector3 head = ToyPlayer.Camera.position;
            Vector3 before = lastHead;
            lastHead = head;
            foreach (Portal portal in portals)
            {
                if (portal == null || !portal.Walkable)
                    continue;
                Vector3 from = portal.Local(before), to = portal.Local(head);
                if (from.z <= 0f || to.z > 0f || from.z - to.z > 6f)
                    continue;
                if (!portal.InOpening(Vector3.Lerp(from, to, from.z / (from.z - to.z)), 1.05f))
                    continue;
                // Leaning back and forth over the edge right after coming out is not going back in
                if (Time.time < armedAt && to.z > -0.08f * portal.scale)
                {
                    lastHead = before;
                    return;
                }
                Send(portal);
                return;
            }
        }

        private static void Send(Portal entry)
        {
            Portal exit = entry.other;
            GTPlayer player = References.Player;
            Vector3 up = Up, head = ToyPlayer.Camera.position;
            float length = Vector3.Dot(head - Feet(), up);
            Quaternion turn = entry.Turn;
            Vector3 velocity = turn * References.Rigidbody.linearVelocity;
            Vector3 target = entry.Through.MultiplyPoint3x4(head);
            float yaw = Yaw(turn, up, ToyPlayer.Camera, exit);

            bool level = Vector3.Dot(turn * up, up) > 0.99f, wall = Mathf.Abs(Vector3.Dot(exit.Normal, up)) < 0.7f;
            if (!level)
                target += exit.Normal * (0.05f * exit.scale);
            if (wall)
            {
                // Not into the floor on the other side, which can be higher than here
                Vector3 front = target + exit.Normal * (0.25f * exit.scale);
                if (Physics.Raycast(front, -up, out RaycastHit floor, length, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                    target += up * (length - floor.distance);
                if (!level)
                {
                    float lowest = -HalfHeight * exit.scale + length, highest = HalfHeight * exit.scale * 0.8f, now = exit.Local(target).y;
                    target += exit.rotation * Vector3.up * (Mathf.Clamp(now, Mathf.Min(lowest, highest), highest) - now);
                }
            }
            // Slow exits out of a floor would fall straight back in, and the game gives them the same push
            if (Vector3.Dot(exit.Normal, up) > 0.7f)
            {
                float rise = Vector3.Dot(velocity, exit.Normal), least = FloorExitSpeed * Mathf.Sqrt(exit.scale);
                if (rise < least)
                    velocity += exit.Normal * (least - rise);
            }

            player.Turn(yaw);
            player.TeleportTo(player.transform.position + target - ToyPlayer.Camera.position, player.transform.rotation, true);
            player.SetPlayerVelocity(velocity);
            References.LocalRig.transform.rotation = Quaternion.AngleAxis(yaw, up) * References.LocalRig.transform.rotation;
            Categories.Movement.lastPosition = Vector3.zero;
            Frontend.Settings.closePosition = Vector3.zero;

            lastHead = ToyPlayer.Camera.position;
            armedAt = Time.time + 0.5f;
            SetPassing(FindPassing() ?? exit);
            PlaceGround();
            Play("portal_enter1", target, 0.8f);
            Play("portal_exit1", target, 0.8f);
            ToyPlayer.Vibrate(true, 0.6f, 0.08f);
            ToyPlayer.Vibrate(false, 0.6f, 0.08f);
        }

        /// <summary>How far to turn the player so what they looked at stays in front of them, while they stay upright.</summary>
        private static float Yaw(Quaternion turn, Vector3 up, Transform head, Portal exit)
        {
            Vector3 was = Vector3.ProjectOnPlane(head.forward, up);
            if (was.sqrMagnitude < 0.01f)
                was = Vector3.ProjectOnPlane(head.up, up);
            Vector3 look = Vector3.ProjectOnPlane(turn * head.forward, up);
            if (look.sqrMagnitude < 0.12f)
                look = Vector3.ProjectOnPlane(exit.Normal, up);
            if (look.sqrMagnitude < 0.12f)
                look = Vector3.ProjectOnPlane(turn * head.up, up);
            if (look.sqrMagnitude < 0.01f)
                return 0f;
            return Vector3.SignedAngle(was, look, up);
        }

        private static void SendObjects(Portal portal)
        {
            float depth = 0.6f * portal.scale;
            int found = Physics.OverlapBoxNonAlloc(portal.position + portal.Normal * (depth / 2f), new Vector3(HalfWidth * portal.scale, HalfHeight * portal.scale, depth / 2f), near, portal.rotation, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < found; i++)
            {
                Rigidbody body = near[i].attachedRigidbody;
                if (body == null || body == References.Rigidbody || sent.TryGetValue(body, out float at) && Time.time < at)
                    continue;
                bool thrown = near[i].GetComponent<ThrowableBug>() != null || near[i].GetComponent<SlingshotProjectile>() != null;
                if (body.isKinematic && !thrown || near[i].isTrigger && !thrown)
                    continue;

                Vector3 local = portal.Local(body.position), speed = body.linearVelocity;
                float inward = -Vector3.Dot(speed, portal.Normal), size = near[i].bounds.extents.magnitude;
                if (inward < 0.05f && !thrown || !portal.InOpening(local) || local.z > size + inward * Time.fixedDeltaTime * 2f)
                    continue;

                Quaternion turn = portal.Turn;
                Vector3 target = portal.Through.MultiplyPoint3x4(body.position);
                float ahead = portal.other.Local(target).z;
                target += portal.other.Normal * Mathf.Max(0f, size + 0.03f - ahead);
                body.transform.SetPositionAndRotation(target, turn * body.transform.rotation);
                body.position = target;
                body.rotation = body.transform.rotation;
                if (!body.isKinematic)
                {
                    body.linearVelocity = turn * speed;
                    body.angularVelocity = turn * body.angularVelocity;
                }
                if (sent.Count > 64)
                    sent.Clear();
                sent[body] = Time.time + 0.25f;
                Play("portal_exit1", target, 0.4f);
            }
        }

        /// <summary>The portal that something without physics moves into with this step.</summary>
        public static Portal Entered(Vector3 from, Vector3 to, float radius)
        {
            foreach (Portal portal in portals)
            {
                if (portal == null || !portal.Walkable)
                    continue;
                Vector3 before = portal.Local(from), after = portal.Local(to);
                if (after.z < before.z - 0.00001f && before.z > -radius && after.z < radius && portal.InOpening(after))
                    return portal;
            }
            return null;
        }

        /// <summary>The portal to walk into when that is a shorter way to the goal, and how far it is with it.</summary>
        public static Portal Shortcut(Vector3 from, Vector3 goal, out float distance)
        {
            distance = Vector3.Distance(from, goal);
            float most = distance * 0.8f;
            Portal best = null;
            foreach (Portal portal in portals)
            {
                if (portal == null || !portal.Walkable || Mathf.Abs(portal.position.y - from.y) > 1.4f * portal.scale)
                    continue;
                float way = Vector3.Distance(from, portal.position) + Vector3.Distance(portal.other.position, goal);
                if (way > most)
                    continue;
                most = distance = way;
                best = portal;
            }
            return best;
        }

        public static Vector3 Carry(Portal entry, Vector3 position, float radius, ref Vector3 velocity)
        {
            Portal exit = entry.other;
            Vector3 target = entry.Through.MultiplyPoint3x4(position), local = exit.Local(target);
            float wide = Mathf.Max(0f, HalfWidth * exit.scale - radius), tall = Mathf.Max(0f, HalfHeight * exit.scale - radius);
            target = exit.toWorld.MultiplyPoint3x4(new Vector3(Mathf.Clamp(local.x, -wide, wide), Mathf.Clamp(local.y, -tall, tall), Mathf.Max(local.z, radius + 0.03f)));
            velocity = entry.Turn * velocity;
            float speed = Vector3.Dot(velocity, exit.Normal), least = exit.Normal.y > 0.7f ? FloorExitSpeed * Mathf.Sqrt(exit.scale) : exit.scale;
            if (speed < least)
                velocity += exit.Normal * (least - speed);
            Play("portal_exit1", target, 0.4f);
            return target;
        }

        // 0 the map as it is, 1 nothing there, 2 what is on the other side
        private static int Where(Vector3 point, float radius)
        {
            Vector3 local = passing.Local(point);
            float skin = radius + 0.03f;
            if (local.z > skin)
                return 0;
            if (local.z > -skin)
                return passing.Edge(local) > 1.05f ? 0 : 1;
            // Past the opening an arm can reach further to the side than the opening is wide
            Vector3 eye = passing.Local(ToyPlayer.Camera.position);
            if (eye.z > 0f)
                local = Vector3.Lerp(eye, local, eye.z / (eye.z - local.z));
            return passing.Edge(local) > 1.1f ? 0 : 2;
        }

        // The game moves hands and head with sphere casts against the map, so those have to see the hole too.
        // Behind the opening they are cast on the other side, so a hand can push off the floor over there.
        [HarmonyPatch(typeof(GTPlayer), "CollisionsSphereCast")]
        public class SweepPatch
        {
            public static bool Prefix(ref Vector3 startPosition, float sphereRadius, ref Vector3 movementVector, ref Vector3 finalPosition, ref RaycastHit collisionsHitInfo, ref bool __result, out Portal __state)
            {
                __state = null;
                if (passing == null || !passing.Linked)
                    return true;
                int end = Where(startPosition + movementVector, sphereRadius), start = Where(startPosition, sphereRadius);
                if (end == 0 && start != 2)
                    return true;
                Vector3 from = passing.Local(startPosition), to = passing.Local(startPosition + movementVector);
                if (from.z > 0f && to.z < 0f && passing.Edge(Vector3.Lerp(from, to, from.z / (from.z - to.z))) > 1.05f)
                    return true;
                if (end == 2)
                {
                    __state = passing;
                    startPosition = passing.Through.MultiplyPoint3x4(startPosition);
                    movementVector = passing.Turn * movementVector;
                    return true;
                }
                finalPosition = startPosition + movementVector;
                collisionsHitInfo = default;
                __result = false;
                return false;
            }

            public static void Postfix(ref Vector3 finalPosition, ref RaycastHit collisionsHitInfo, Portal __state)
            {
                if (__state == null || !__state.Linked)
                    return;
                Matrix4x4 back = __state.other.Through;
                finalPosition = back.MultiplyPoint3x4(finalPosition);
                if (collisionsHitInfo.collider == null)
                    return;
                collisionsHitInfo.point = back.MultiplyPoint3x4(collisionsHitInfo.point);
                collisionsHitInfo.normal = __state.other.Turn * collisionsHitInfo.normal;
            }
        }

        [HarmonyPatch(typeof(GTPlayer), "MaxSphereSizeForNoOverlap")]
        public class RoomPatch
        {
            public static bool Prefix(float testRadius, ref Vector3 checkPosition, ref float overlapRadiusTest, ref bool __result)
            {
                if (passing == null || !passing.Linked)
                    return true;
                int where = Where(checkPosition, testRadius);
                if (where == 2)
                    checkPosition = passing.Through.MultiplyPoint3x4(checkPosition);
                if (where != 1)
                    return true;
                overlapRadiusTest = testRadius * 0.995f;
                __result = true;
                return false;
            }
        }

        [HarmonyPatch(typeof(GTPlayer), "CrazyCheck2")]
        public class StuckPatch
        {
            public static bool Prefix(float sphereSize, Vector3 startPosition, ref bool __result)
            {
                if (passing == null || Where(startPosition, sphereSize) == 0)
                    return true;
                __result = true;
                return false;
            }
        }

        #endregion

        #region Views

        // What one camera (or eye) sees in one portal. The picture covers only the part of the screen the portal is on.
        private sealed class View
        {
            public Camera camera;
            public int eye;
            public Portal portal;
            public RenderTexture picture;
            // World to screen of the camera this was made for, and which part of its screen the picture is
            public Matrix4x4 sight;
            public Rect window;
            public bool everything;
        }

        private const int OutlinePoints = 64;
        private static readonly Rect Screen = new Rect(-1f, -1f, 2f, 2f);
        private static readonly Matrix4x4 Backwards = Matrix4x4.Scale(new Vector3(1f, 1f, -1f));
        private static readonly List<View> views = new List<View>(), oldViews = new List<View>(), spare = new List<View>();
        private static readonly Vector3[] outline = MakeOutline();
        // Every cut can add one corner
        private static Vector4[] corners = new Vector4[OutlinePoints + 8], cornersCut = new Vector4[OutlinePoints + 8];
        private static Vector3[] places = new Vector3[OutlinePoints + 8], placesCut = new Vector3[OutlinePoints + 8];
        private static Camera[] cameras = new Camera[16];
        private static Camera lens;
        private static PortalPass pass;
        private static View deeper;
        private static Portal looking;
        private static Matrix4x4 bodySight;
        private static bool rendering, showBody;
        private static int fails, bodyLayers;
        private static readonly List<Renderer> body = new List<Renderer>();
        private static float bodyRead;

        /// <summary>How many extra pictures the last frame needed.</summary>
        public static int Pictures { get; private set; }

        private static Vector3[] MakeOutline()
        {
            Vector3[] points = new Vector3[OutlinePoints];
            for (int i = 0; i < OutlinePoints; i++)
                points[i] = new Vector3(Mathf.Cos(i * Mathf.PI * 2f / OutlinePoints), Mathf.Sin(i * Mathf.PI * 2f / OutlinePoints)) * 0.99f;
            return points;
        }

        private static float Grown(Portal portal)
        {
            float left = 1f - portal.Opened;
            return 1f - left * left * left + 0.35f * left * left * portal.Opened;
        }

        private static Matrix4x4 Shape(Portal portal) =>
            portal.toWorld * Matrix4x4.Scale(new Vector3(HalfWidth, HalfHeight, 1f) * (portal.scale * Grown(portal)));

        public static void BeforeRender()
        {
            if (rendering || !ToyPlayer.Ready)
                return;
            Cross();
            ShowLimbs();
            Release(oldViews);
            oldViews.AddRange(views);
            views.Clear();
            pass.NewFrame();
            Pictures = 0;
            if (fails >= 5 || portals[0] == null || !portals[0].Linked)
                return;

            rendering = true;
            try
            {
                Camera headset = References.MainCamera;
                if (cameras.Length < Camera.allCamerasCount)
                    cameras = new Camera[Camera.allCamerasCount * 2];
                int count = Camera.GetAllCameras(cameras), others = 0;
                for (int i = 0; i < count; i++)
                {
                    Camera camera = cameras[i];
                    if (camera == lens || camera.cameraType != CameraType.Game || camera.orthographic || camera.GetUniversalAdditionalCameraData().renderType != CameraRenderType.Base)
                        continue;
                    if (camera == headset && camera.stereoEnabled)
                        LookBothEyes(camera);
                    else if (camera == headset || others++ < 3)
                        Look(camera, 0, camera.worldToCameraMatrix, camera.projectionMatrix, camera.pixelWidth, camera.pixelHeight, HighQuality ? 1f : 0.75f);
                }
                fails = 0;
            }
            catch (Exception e)
            {
                fails++;
                Logs.LogError($"Portals: {e}");
            }
            finally
            {
                rendering = showBody = false;
                looking = null;
                deeper = null;
            }
        }

        // The stereo matrices still have the head of the last frame in them, so only how the eyes sit in the head is taken from them
        private static void LookBothEyes(Camera camera)
        {
            Matrix4x4 left = camera.GetStereoViewMatrix(Camera.StereoscopicEye.Left).inverse * Backwards, right = camera.GetStereoViewMatrix(Camera.StereoscopicEye.Right).inverse * Backwards;
            Matrix4x4 head = Matrix4x4.TRS((left.GetColumn(3) + right.GetColumn(3)) * 0.5f, Quaternion.Slerp(left.rotation, right.rotation, 0.5f), Vector3.one).inverse;
            Matrix4x4 now = Matrix4x4.TRS(camera.transform.position, camera.transform.rotation, Vector3.one);
            float quality = HighQuality ? 1f : 0.7f;
            Look(camera, 0, (now * head * left * Backwards).inverse, camera.GetStereoProjectionMatrix(Camera.StereoscopicEye.Left), XRSettings.eyeTextureWidth, XRSettings.eyeTextureHeight, quality);
            Look(camera, 1, (now * head * right * Backwards).inverse, camera.GetStereoProjectionMatrix(Camera.StereoscopicEye.Right), XRSettings.eyeTextureWidth, XRSettings.eyeTextureHeight, quality);
        }

        public static void Look(Camera camera, int eye, Matrix4x4 sight, Matrix4x4 projection, int wide, int tall, float quality)
        {
            foreach (Portal portal in portals)
            {
                View view = Chain(camera, eye, portal, sight, projection, Screen, new Vector2(wide, tall) * quality, 1);
                if (view != null)
                    views.Add(view);
            }
        }

        // Looking through a portal, the only portal that can face you is that same one again
        private static View Chain(Camera camera, int eye, Portal portal, Matrix4x4 sight, Matrix4x4 projection, Rect window, Vector2 pixels, int level)
        {
            Matrix4x4 screen = projection * sight;
            if (!Seen(portal, sight, screen, window, level, out Rect part, out bool everything))
                return null;

            int most = HighQuality ? 2048 : 1024;
            Vector2 texel = new Vector2(Mathf.Max(2f / pixels.x, part.width / (most - 2)), Mathf.Max(2f / pixels.y, part.height / (most - 2)));
            int wide = Size(part.width / texel.x, most), tall = Size(part.height / texel.y, most);
            // On the pixels of the screen, so the picture does not crawl when the portal moves on it
            Rect frame = new Rect(Mathf.Floor((part.xMin + 1f) / texel.x) * texel.x - 1f, Mathf.Floor((part.yMin + 1f) / texel.y) * texel.y - 1f, wide * texel.x, tall * texel.y);

            Matrix4x4 beyond = sight * portal.other.Through;
            View next = level < (HighQuality ? 3 : 2)
                ? Chain(camera, eye, portal, beyond, projection, Rect.MinMaxRect(Mathf.Max(-1f, frame.xMin), Mathf.Max(-1f, frame.yMin), Mathf.Min(1f, frame.xMax), Mathf.Min(1f, frame.yMax)), pixels * 0.8f, level + 1)
                : null;

            if (lens == null)
                MakeLens();
            Matrix4x4 pose = beyond.inverse;
            Vector3 stand = pose.GetColumn(3);
            lens.transform.SetPositionAndRotation(stand, Quaternion.LookRotation(-pose.GetColumn(2), pose.GetColumn(1)));
            Matrix4x4 cut = Matrix4x4.identity;
            cut.m00 = 2f / frame.width;
            cut.m11 = 2f / frame.height;
            cut.m03 = -frame.center.x * cut.m00;
            cut.m13 = -frame.center.y * cut.m11;
            Matrix4x4 seen = cut * projection;
            lens.nearClipPlane = camera.nearClipPlane;
            lens.farClipPlane = camera.farClipPlane;
            lens.cullingMatrix = seen * beyond;
            lens.projectionMatrix = everything ? seen : Slanted(seen, beyond, portal.other, -portal.other.Local(stand).z);
            lens.cullingMask = References.Tagger.MirrorCameraCullingMask.value;
            lens.clearFlags = camera.clearFlags == CameraClearFlags.Nothing ? CameraClearFlags.Skybox : camera.clearFlags;
            lens.backgroundColor = camera.backgroundColor;

            RenderTexture picture = RenderTexture.GetTemporary(wide, tall, 32, RenderTextureFormat.RGB111110Float, RenderTextureReadWrite.Default, HighQuality ? 4 : 2);
            picture.wrapMode = TextureWrapMode.Clamp;
            lens.targetTexture = picture;
            looking = portal;
            deeper = next;
            bodySight = sight;
            showBody = level == 1 && Reaching(portal);
            bodyLayers = camera.cullingMask;
            // That picture gets them drawn by the pass
            if (showBody)
                HideLimbs(true);
            try { lens.Render(); }
            finally
            {
                if (showBody)
                    HideLimbs(false);
                lens.targetTexture = null;
                Release(next);
            }
            Pictures++;

            View view = spare.Count > 0 ? spare[^1] : new View();
            if (spare.Count > 0)
                spare.RemoveAt(spare.Count - 1);
            view.camera = camera;
            view.eye = eye;
            view.portal = portal;
            view.picture = picture;
            view.sight = screen;
            view.window = frame;
            view.everything = everything;
            return view;
        }

        private static int Size(float pixels, int most)
        {
            int step = pixels > 512f ? 128 : 64;
            return Mathf.Min(most, Mathf.CeilToInt((pixels + 2f) / step) * step);
        }

        private static bool Seen(Portal portal, Matrix4x4 sight, Matrix4x4 screen, Rect window, int level, out Rect part, out bool everything)
        {
            part = window;
            everything = false;
            Matrix4x4 pose = sight.inverse;
            Vector3 eye = portal.Local(pose.GetColumn(3));
            if (eye.z <= 0f)
            {
                // One eye goes through before the other, and before the player is moved. It already sees the other side everywhere.
                everything = level == 1 && eye.z > -0.3f * portal.scale && portal.InOpening(eye, 1.1f) && Vector3.Dot(-(Vector3)pose.GetColumn(2), portal.Normal) < 0f;
                return everything;
            }

            int count = Outline(portal, screen, window);
            if (count < 3)
                return false;
            Vector2 low = Vector2.positiveInfinity, high = Vector2.negativeInfinity;
            for (int i = 0; i < count; i++)
            {
                Vector2 at = new Vector2(corners[i].x, corners[i].y) / corners[i].w;
                low = Vector2.Min(low, at);
                high = Vector2.Max(high, at);
            }
            part = Rect.MinMaxRect(low.x, low.y, high.x, high.y);
            return part.width > 0.002f && part.height > 0.002f;
        }

        /// <summary>The oval on the screen, cut off at the edges of the window. Done here so it never gets lost at the near plane when the eye is right at the portal.</summary>
        private static int Outline(Portal portal, Matrix4x4 screen, Rect window)
        {
            Matrix4x4 shape = Shape(portal);
            for (int i = 0; i < OutlinePoints; i++)
            {
                places[i] = shape.MultiplyPoint3x4(outline[i]);
                corners[i] = screen * new Vector4(places[i].x, places[i].y, places[i].z, 1f);
            }
            int count = Cut(OutlinePoints, new Vector4(0f, 0f, 0f, 1f), -0.0002f);
            count = Cut(count, new Vector4(1f, 0f, 0f, -window.xMin), 0f);
            count = Cut(count, new Vector4(-1f, 0f, 0f, window.xMax), 0f);
            count = Cut(count, new Vector4(0f, 1f, 0f, -window.yMin), 0f);
            return Cut(count, new Vector4(0f, -1f, 0f, window.yMax), 0f);
        }

        private static int Cut(int count, Vector4 side, float offset)
        {
            int kept = 0;
            for (int i = 0; i < count; i++)
            {
                int next = i + 1 == count ? 0 : i + 1;
                float here = Vector4.Dot(corners[i], side) + offset, there = Vector4.Dot(corners[next], side) + offset;
                if (here >= 0f)
                {
                    cornersCut[kept] = corners[i];
                    placesCut[kept++] = places[i];
                }
                if (here >= 0f == there >= 0f)
                    continue;
                float at = here / (here - there);
                cornersCut[kept] = Vector4.LerpUnclamped(corners[i], corners[next], at);
                placesCut[kept++] = Vector3.LerpUnclamped(places[i], places[next], at);
            }
            (corners, cornersCut) = (cornersCut, corners);
            (places, placesCut) = (placesCut, places);
            return kept;
        }

        // Moves the near plane onto the exit portal, so the wall it is on and everything behind it is gone.
        // Uses the corner of an endless view, or the slanted far plane cuts off the sky.
        private static Matrix4x4 Slanted(Matrix4x4 projection, Matrix4x4 sight, Portal exit, float behind)
        {
            Vector3 point = sight.MultiplyPoint3x4(exit.position + exit.Normal * Mathf.Max(0f, 0.01f - behind));
            Vector3 normal = sight.MultiplyVector(exit.Normal).normalized;
            float best = 0f;
            Vector4 plane = new Vector4(normal.x, normal.y, normal.z, -Vector3.Dot(point, normal));
            for (int i = 0; i < 4; i++)
            {
                float x = ((i & 1) == 0 ? -1f : 1f) + projection.m02, y = ((i & 2) == 0 ? -1f : 1f) + projection.m12;
                best = Mathf.Max(best, Vector3.Dot(normal, new Vector3(x / projection.m00, y / projection.m11, -1f)));
            }
            if (best < 0.0001f)
                return projection;
            plane *= 2f / best;
            projection.SetRow(2, plane - projection.GetRow(3));
            return projection;
        }

        // A part of you that is through a portal, standing at the other one for every camera to see
        private sealed class Limb
        {
            public MeshRenderer renderer;
            public MeshFilter filter;
            public Mesh mesh;
        }

        private static readonly List<Limb> limbs = new List<Limb>();
        private static readonly List<Vector3> limbPoints = new List<Vector3>();
        private static readonly List<int> limbCorners = new List<int>();
        private static readonly List<Material> limbMaterials = new List<Material>();
        private static MaterialPropertyBlock limbBlock;
        private static bool[] limbThrough = new bool[0];
        private static int limbsShown;

        private static void ShowLimbs()
        {
            int shown = 0;
            foreach (Portal portal in portals)
            {
                if (portal == null || !portal.Walkable || !Reaching(portal))
                    continue;
                ReadBody();
                foreach (Renderer part in body)
                    if (part != null && part.enabled && part.gameObject.activeInHierarchy && ShowLimb(portal, part, shown))
                        shown++;
            }
            for (int i = shown; i < limbsShown; i++)
                limbs[i].renderer.enabled = false;
            limbsShown = shown;
        }

        private static bool ShowLimb(Portal portal, Renderer part, int slot)
        {
            Transform from = part.transform;
            SkinnedMeshRenderer skin = part as SkinnedMeshRenderer;
            MeshFilter source = null;
            if (skin != null)
            {
                Bounds around = skin.bounds;
                Vector3 normal = portal.Normal;
                float reach = Mathf.Abs(normal.x) * around.extents.x + Mathf.Abs(normal.y) * around.extents.y + Mathf.Abs(normal.z) * around.extents.z;
                if (skin.sharedMesh == null || portal.Local(around.center).z > reach)
                    return false;
            }
            else if (!(part is MeshRenderer) || !part.TryGetComponent(out source) || source.sharedMesh == null || !Gone(portal, portal.Local(part.bounds.center)))
                return false;

            if (slot == limbs.Count)
            {
                GameObject made = new GameObject("iiMenu_PortalLimb");
                made.transform.SetParent(runner.transform, false);
                Limb added = new Limb { filter = made.AddComponent<MeshFilter>(), renderer = made.AddComponent<MeshRenderer>(), mesh = new Mesh { name = "iiMenu_PortalLimb" } };
                added.mesh.MarkDynamic();
                OwnedAssets.Track(made, added.mesh);
                limbs.Add(added);
            }
            Limb limb = limbs[slot];
            if (skin != null)
            {
                skin.BakeMesh(limb.mesh, true);
                if (!Trim(limb.mesh, portal.toLocal * from.localToWorldMatrix, portal))
                    return false;
            }

            limb.filter.sharedMesh = skin != null ? limb.mesh : source.sharedMesh;
            limb.renderer.transform.SetPositionAndRotation(portal.Through.MultiplyPoint3x4(from.position), portal.Turn * from.rotation);
            limb.renderer.transform.localScale = from.lossyScale;
            limb.renderer.gameObject.layer = part.gameObject.layer;
            limb.renderer.shadowCastingMode = part.shadowCastingMode;
            part.GetSharedMaterials(limbMaterials);
            limb.renderer.SetSharedMaterials(limbMaterials);
            limbBlock ??= new MaterialPropertyBlock();
            part.GetPropertyBlock(limbBlock);
            limb.renderer.SetPropertyBlock(limbBlock);
            limb.renderer.enabled = true;
            return true;
        }

        private static bool Gone(Portal portal, Vector3 local) => local.z < 0f && local.z > -1.5f * portal.scale && portal.InOpening(local, 2f);

        // Only what is past the opening, or the rest of you would stand in the wall over there
        private static bool Trim(Mesh mesh, Matrix4x4 toPortal, Portal portal)
        {
            mesh.GetVertices(limbPoints);
            if (limbThrough.Length < limbPoints.Count)
                limbThrough = new bool[limbPoints.Count];
            bool any = false;
            for (int i = 0; i < limbPoints.Count; i++)
                any |= limbThrough[i] = Gone(portal, toPortal.MultiplyPoint3x4(limbPoints[i]));
            if (!any)
                return false;
            for (int part = 0; part < mesh.subMeshCount; part++)
            {
                if (mesh.GetTopology(part) != MeshTopology.Triangles)
                    continue;
                mesh.GetTriangles(limbCorners, part);
                int kept = 0;
                for (int i = 0; i < limbCorners.Count; i += 3)
                {
                    int a = limbCorners[i], b = limbCorners[i + 1], c = limbCorners[i + 2];
                    if (!limbThrough[a] && !limbThrough[b] && !limbThrough[c])
                        continue;
                    limbCorners[kept++] = a;
                    limbCorners[kept++] = b;
                    limbCorners[kept++] = c;
                }
                limbCorners.RemoveRange(kept, limbCorners.Count - kept);
                mesh.SetTriangles(limbCorners, part, false);
            }
            mesh.RecalculateBounds();
            return true;
        }

        private static void HideLimbs(bool hide)
        {
            for (int i = 0; i < limbsShown; i++)
                limbs[i].renderer.forceRenderingOff = hide;
        }

        private static void ReadBody()
        {
            if (Time.time <= bodyRead)
                return;
            bodyRead = Time.time + 1f;
            References.LocalRig.GetComponentsInChildren(true, body);
        }

        // A hand, the gun or the head is about to go in, or already is
        private static bool Reaching(Portal portal)
        {
            return Into(ToyPlayer.Head) || Into(ToyPlayer.HandTransform(true).position) || Into(ToyPlayer.HandTransform(false).position) || muzzle != null && Into(muzzle.position);

            bool Into(Vector3 point)
            {
                Vector3 local = portal.Local(point);
                return local.z < 0.18f * portal.scale && local.z > -1.5f * portal.scale && portal.InOpening(local, 1.6f);
            }
        }

        private static void MakeLens()
        {
            lens = new GameObject("iiMenu_PortalLens").AddComponent<Camera>();
            Object.DontDestroyOnLoad(lens.gameObject);
            lens.enabled = false;
            lens.stereoTargetEye = StereoTargetEyeMask.None;
            lens.allowHDR = false;
            lens.useOcclusionCulling = false;
            UniversalAdditionalCameraData data = lens.GetUniversalAdditionalCameraData();
            data.renderShadows = false;
            data.renderPostProcessing = false;
            data.allowXRRendering = false;
            data.requiresColorOption = CameraOverrideOption.Off;
            data.requiresDepthOption = CameraOverrideOption.Off;
            LightingPass.skyCameras.Add(lens);
        }

        private static void Release(View view)
        {
            if (view == null)
                return;
            RenderTexture.ReleaseTemporary(view.picture);
            view.picture = null;
            view.camera = null;
            view.portal = null;
            spare.Add(view);
        }

        private static void Release(List<View> list)
        {
            foreach (View view in list)
                Release(view);
            list.Clear();
        }

        private static void Forget(Portal portal)
        {
            foreach (List<View> list in new[] { views, oldViews })
                for (int i = list.Count - 1; i >= 0; i--)
                    if (list[i].portal == portal || list[i].portal == portal.other)
                    {
                        Release(list[i]);
                        list.RemoveAt(i);
                    }
        }

        private static void OnCamera(ScriptableRenderContext context, Camera camera)
        {
            if (portals[0] == null && portals[1] == null || camera.cameraType != CameraType.Game)
                return;
            UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
            if (data.renderType != CameraRenderType.Base)
                return;
            // Straight into a smoothed texture, the renderer can't stop halfway for this pass
            pass.requiresIntermediateTexture = camera.targetTexture != null && camera.targetTexture.antiAliasing > 1;
            data.scriptableRenderer?.EnqueuePass(pass);
        }

        // Each eye has its own picture, which the game's shaders can't do, so the eyes are drawn one by one like the mirrors
        private sealed class PortalPass : ScriptableRenderPass
        {
            private static readonly int MainTex = Shader.PropertyToID("_MainTex"), MainTexST = Shader.PropertyToID("_MainTex_ST"), Tint = Shader.PropertyToID("_Color");
            private readonly Material material, front;
            private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
            private readonly List<Mesh> meshes = new List<Mesh>();
            private readonly List<Material> materials = new List<Material>();
            private readonly Dictionary<Shader, int> passes = new Dictionary<Shader, int>();
            private readonly Vector3[] points = new Vector3[OutlinePoints + 8];
            private readonly Vector2[] uvs = new Vector2[OutlinePoints + 8];
            private readonly Color32[] white = new Color32[OutlinePoints + 8];
            private readonly int[] fan = new int[(OutlinePoints + 8) * 3];
            private readonly PortalLook look = new PortalLook();
            private int used;

            private sealed class Data
            {
                public TextureHandle color, depth;
                public UniversalCameraData camera;
                public bool stereo;
                public int eye;
            }

            public PortalPass()
            {
                renderPassEvent = RenderPassEvent.AfterRenderingOpaques;
                material = new Material(GameObj.FindShader("UI/Default")) { hideFlags = HideFlags.HideAndDontSave };
                material.SetInt("unity_GUIZTestMode", (int)CompareFunction.LessEqual);
                front = new Material(material) { hideFlags = HideFlags.HideAndDontSave };
                front.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always);
                for (int i = 0; i < white.Length; i++)
                    white[i] = new Color32(255, 255, 255, 255);
                for (int i = 0; i < OutlinePoints + 6; i++)
                {
                    fan[i * 3 + 1] = i + 1;
                    fan[i * 3 + 2] = i + 2;
                }
            }

            public void NewFrame() => used = 0;

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                UniversalResourceData resources = frame.Get<UniversalResourceData>();
                UniversalCameraData camera = frame.Get<UniversalCameraData>();

                using IUnsafeRenderGraphBuilder builder = graph.AddUnsafePass("Portals", out Data data);
                data.color = resources.activeColorTexture;
                data.depth = resources.activeDepthTexture;
                data.camera = camera;
                data.stereo = camera.xr != null && camera.xr.singlePassEnabled;
                data.eye = camera.xr is { enabled: true, singlePassEnabled: false } ? camera.xr.multipassId : 0;
                builder.UseTexture(data.color, AccessFlags.ReadWrite);
                builder.UseTexture(data.depth, AccessFlags.ReadWrite);
                builder.AllowPassCulling(false);
                builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc((Data pass, UnsafeGraphContext context) => Render(CommandBufferHelpers.GetNativeCommandBuffer(context.cmd), pass));
            }

            private void Render(CommandBuffer cmd, Data data)
            {
                RTHandle color = data.color, depth = data.depth;
                bool flipped = data.camera.IsRenderTargetProjectionMatrixFlipped(color, depth);
                if (!data.stereo)
                {
                    cmd.SetRenderTarget(color, depth);
                    cmd.SetViewport(data.camera.camera.targetTexture == null && color.rt == null ? data.camera.camera.pixelRect : new Rect(0f, 0f, data.camera.cameraTargetDescriptor.width, data.camera.cameraTargetDescriptor.height));
                    Draw(cmd, data.camera.camera, data.eye, data.camera.GetViewMatrix(), data.camera.GetProjectionMatrix(), flipped);
                    return;
                }

                data.camera.xr.StopSinglePass(cmd);
                // The left eye goes last, because its matrices are the ones the rest of the frame expects
                for (int eye = 1; eye >= 0; eye--)
                {
                    cmd.SetRenderTarget(new RenderTargetIdentifier(color.nameID, 0, CubemapFace.Unknown, eye), new RenderTargetIdentifier(depth.nameID, 0, CubemapFace.Unknown, eye));
                    Draw(cmd, data.camera.camera, eye, data.camera.GetViewMatrix(eye), data.camera.GetProjectionMatrix(eye), flipped);
                }
                cmd.SetRenderTarget(new RenderTargetIdentifier(color.nameID, 0, CubemapFace.Unknown, -1), new RenderTargetIdentifier(depth.nameID, 0, CubemapFace.Unknown, -1));
                data.camera.xr.StartSinglePass(cmd);
            }

            private void Draw(CommandBuffer cmd, Camera camera, int eye, Matrix4x4 sight, Matrix4x4 projection, bool flipped)
            {
                Matrix4x4 device = GL.GetGPUProjectionMatrix(projection, flipped);
                Vector3 stand = sight.inverse.GetColumn(3);
                foreach (Portal portal in portals)
                {
                    if (portal == null || camera == lens && portal != looking)
                        continue;
                    View view = camera == lens ? deeper : Find(views, camera, eye, portal, true);
                    bool behind = portal.Local(stand).z <= 0f;
                    if (behind && (view == null || !view.everything))
                        continue;

                    float closed = 1f;
                    if (portal.Linked)
                    {
                        view ??= Find(oldViews, camera == lens ? null : camera, eye, portal, false) ?? Find(views, null, eye, portal, false);
                        RenderingUtils.SetViewAndProjectionMatrices(cmd, Matrix4x4.identity, GL.GetGPUProjectionMatrix(Matrix4x4.identity, flipped), false);
                        if (view != null && Hole(cmd, portal, view, projection * sight))
                            closed = 1f - Mathf.Clamp01((Time.time - portal.linkedAt) / 0.4f);
                    }
                    RenderingUtils.SetViewAndProjectionMatrices(cmd, sight, device, false);
                    if (!behind)
                        look.Draw(cmd, portal, Shape(portal), material, block, closed);
                }

                if (camera == lens && showBody)
                {
                    RenderingUtils.SetViewAndProjectionMatrices(cmd, bodySight, device, false);
                    Body(cmd);
                }
                RenderingUtils.SetViewAndProjectionMatrices(cmd, sight, device, false);
            }

            // Asked without a camera, any picture of the portal will do
            private static View Find(List<View> list, Camera camera, int eye, Portal portal, bool exact)
            {
                foreach (View view in list)
                    if (view.portal == portal && (camera == null || view.camera == camera) && (!exact || view.eye == eye) && (exact || !view.everything))
                        return view;
                return null;
            }

            private bool Hole(CommandBuffer cmd, Portal portal, View view, Matrix4x4 screen)
            {
                int count = 4;
                if (view.everything)
                {
                    for (int i = 0; i < 4; i++)
                    {
                        Vector2 corner = new Vector2(i == 1 || i == 2 ? 1f : -1f, i > 1 ? 1f : -1f);
                        points[i] = new Vector3(corner.x, corner.y, -0.5f);
                        uvs[i] = (corner - view.window.min) / view.window.size;
                    }
                }
                else
                {
                    count = Outline(portal, screen, Screen);
                    if (count < 3)
                        return true;
                    for (int i = 0; i < count; i++)
                    {
                        // Closer than the near plane still has to be drawn
                        points[i] = new Vector3(corners[i].x / corners[i].w, corners[i].y / corners[i].w, Mathf.Clamp(corners[i].z / corners[i].w, -0.99999f, 0.99999f));
                        Vector4 at = view.sight * new Vector4(places[i].x, places[i].y, places[i].z, 1f);
                        if (at.w < 0.0001f)
                            return false;
                        uvs[i] = (new Vector2(at.x, at.y) / at.w - view.window.min) / view.window.size;
                        if (uvs[i].x < -0.3f || uvs[i].x > 1.3f || uvs[i].y < -0.3f || uvs[i].y > 1.3f)
                            return false;
                    }
                }

                if (used == meshes.Count)
                {
                    Mesh made = new Mesh { name = "iiMenu_PortalHole", hideFlags = HideFlags.HideAndDontSave };
                    made.MarkDynamic();
                    meshes.Add(made);
                }
                Mesh mesh = meshes[used++];
                mesh.Clear();
                mesh.SetVertices(points, 0, count);
                mesh.SetUVs(0, uvs, 0, count);
                mesh.SetColors(white, 0, count);
                mesh.SetIndices(fan, 0, (count - 2) * 3, MeshTopology.Triangles, 0, false);
                block.Clear();
                block.SetTexture(MainTex, view.picture);
                cmd.DrawMesh(mesh, Matrix4x4.identity, view.everything ? front : material, 0, 0, block);
                return true;
            }

            // The parts of the player that already are through the portal, seen from this side of it
            private void Body(CommandBuffer cmd)
            {
                ReadBody();
                foreach (Renderer part in body)
                {
                    if (part == null || !part.enabled || !part.gameObject.activeInHierarchy || (bodyLayers & 1 << part.gameObject.layer) == 0 || !(part is MeshRenderer || part is SkinnedMeshRenderer))
                        continue;
                    part.GetSharedMaterials(materials);
                    for (int i = 0; i < materials.Count; i++)
                        if (materials[i] != null)
                            cmd.DrawRenderer(part, materials[i], i, Lit(materials[i].shader));
                }
            }

            private int Lit(Shader shader)
            {
                if (passes.TryGetValue(shader, out int found))
                    return found;
                for (int i = 0; i < shader.passCount; i++)
                {
                    string mode = shader.FindPassTagValue(i, new ShaderTagId("LightMode")).name;
                    if (mode == "UniversalForward" || mode == "UniversalForwardOnly" || mode == "SRPDefaultUnlit")
                        return passes[shader] = i;
                }
                return passes[shader] = 0;
            }

            public void Dispose()
            {
                Object.Destroy(material);
                Object.Destroy(front);
                foreach (Mesh mesh in meshes)
                    Object.Destroy(mesh);
                look.Dispose();
            }
        }

        #endregion

        #region Look

        // The burning rim and the swirl of a portal that leads nowhere. Everything moves by sliding textures, so it costs no work per frame.
        private sealed class PortalLook
        {
            private static readonly int MainTex = Shader.PropertyToID("_MainTex"), MainTexST = Shader.PropertyToID("_MainTex_ST"), Tint = Shader.PropertyToID("_Color");
            private const int Around = 96;

            private struct Heat
            {
                public Color bottom, middle, top;
                public Color At(float height) => height < 0f ? Color.Lerp(middle, bottom, Mathf.Pow(-height, 1.6f)) : Color.Lerp(middle, top, height);
            }

            private static Color Of(int r, int g, int b) => ((Color)new Color32((byte)r, (byte)g, (byte)b, 255)).linear;

            // Measured from screenshots of the game: the bottom of the rim burns brightest
            private static readonly Heat[] core =
            {
                new Heat { bottom = Of(0, 252, 254), middle = Of(0, 132, 253), top = Of(0, 105, 252) },
                new Heat { bottom = Of(254, 250, 0), middle = Of(254, 150, 3), top = Of(246, 104, 24) }
            };
            private static readonly Heat[] deep =
            {
                new Heat { bottom = Of(0, 110, 200), middle = Of(0, 70, 178), top = Of(0, 58, 160) },
                new Heat { bottom = Of(240, 112, 8), middle = Of(196, 84, 4), top = Of(176, 56, 12) }
            };

            private readonly Texture2D flame = Bake(512, 64, Flame), glow = Bake(256, 64, Smoulder), wisps = Bake(512, 128, Wisps), swirl = Bake(256, 256, Swirl);
            private readonly Mesh[] shadow = new Mesh[2], back = new Mesh[2], fire = new Mesh[2], tails = new Mesh[2], fill = new Mesh[2], clouds = new Mesh[2];

            public PortalLook()
            {
                for (int i = 0; i < 2; i++)
                {
                    Heat hot = core[i], dim = deep[i];
                    shadow[i] = Ring(0.995f, 1.05f, _ => new Color(0f, 0f, 0f, 1f), 2, 1);
                    back[i] = Ring(1.012f, 0.68f, dim.At, 1, 3);
                    fire[i] = Ring(1.012f, 0.78f, hot.At, 1, 3);
                    tails[i] = Ring(1f, 1.36f, height => Color.Lerp(hot.At(height), Color.white, 0.18f), 1, 3);
                    Color dark = dim.middle * 0.16f, light = Color.Lerp(dim.middle, hot.middle, 0.55f);
                    fill[i] = Ring(1f, 0f, _ => new Color(dark.r, dark.g, dark.b, 1f), 1, 1);
                    clouds[i] = Disc(light);
                }
            }

            public void Draw(CommandBuffer cmd, Portal portal, Matrix4x4 shape, Material material, MaterialPropertyBlock block, float closed)
            {
                int i = portal.orange ? 1 : 0;
                float time = Time.time + i * 7f, flash = 1f - Mathf.Clamp01((Time.time - portal.openedAt) / 0.6f);
                if (closed > 0f)
                {
                    Layer(fill[i], Texture2D.whiteTexture, closed, 1f, 1f, 0f, 0f, 0f);
                    Layer(clouds[i], swirl, closed * 0.9f, 1f, 1f, 0f, 0f, 0f, time * 34f);
                    Layer(clouds[i], swirl, closed * 0.7f, 1f, 1f, 0f, 0f, 0f, time * 55f + 130f);
                }
                Layer(shadow[i], glow, 0.55f, 1f, 1f, 0f, 0f, 0f);
                Layer(tails[i], wisps, 0.55f + flash * 0.5f, 2f, 1f, time * 0.05f, 0f, 0.003f);
                Layer(tails[i], wisps, 0.42f, 3f, 1f, time * 0.085f + 0.37f, 0f, 0.003f);
                Layer(back[i], glow, 0.95f, 4f, 1f, time * 0.07f, 0f, 0.001f);
                Layer(back[i], flame, 1f, 3f, 1f, -time * 0.05f, 0f, 0.001f);
                Layer(fire[i], flame, 1f, 4f, 1f, time * 0.11f, 0f, 0.002f);
                Layer(fire[i], flame, 0.9f, 5f, 1.35f, -time * 0.075f + 0.5f, 0f, 0.002f);

                void Layer(Mesh mesh, Texture texture, float alpha, float around, float inward, float slideAround, float slideIn, float lift, float turned = 0f)
                {
                    block.Clear();
                    block.SetTexture(MainTex, texture);
                    block.SetVector(MainTexST, new Vector4(around, inward, slideAround % 1f, slideIn % 1f));
                    block.SetColor(Tint, new Color(1f, 1f, 1f, alpha));
                    cmd.DrawMesh(mesh, shape * Matrix4x4.TRS(new Vector3(0f, 0f, lift * portal.scale), Quaternion.Euler(0f, 0f, turned), Vector3.one), material, 0, 0, block);
                }
            }

            private static Mesh Ring(float outer, float inner, Func<float, Color> tint, int repeat, int rows)
            {
                Vector3[] points = new Vector3[(Around + 1) * (rows + 1)];
                Vector2[] uvs = new Vector2[points.Length];
                Color[] colors = new Color[points.Length];
                int[] triangles = new int[Around * rows * 6];
                for (int row = 0, at = 0, corner = 0; row <= rows; row++)
                    for (int step = 0; step <= Around; step++, at++)
                    {
                        float angle = step * Mathf.PI * 2f / Around, radius = Mathf.Lerp(outer, inner, row / (float)rows);
                        points[at] = new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius);
                        uvs[at] = new Vector2(step * repeat / (float)Around, row / (float)rows);
                        colors[at] = tint(Mathf.Sin(angle));
                        if (row == rows || step == Around)
                            continue;
                        foreach (int offset in new[] { 0, 1, Around + 1, Around + 1, 1, Around + 2 })
                            triangles[corner++] = at + offset;
                    }
                Mesh mesh = new Mesh { name = "iiMenu_PortalRing", hideFlags = HideFlags.HideAndDontSave };
                mesh.SetVertices(points);
                mesh.SetUVs(0, uvs);
                mesh.SetColors(colors);
                mesh.SetTriangles(triangles, 0);
                mesh.UploadMeshData(true);
                return mesh;
            }

            private static Mesh Disc(Color color)
            {
                Vector3[] points = new Vector3[Around];
                Vector2[] uvs = new Vector2[Around];
                Color[] colors = new Color[Around];
                int[] triangles = new int[(Around - 2) * 3];
                for (int i = 0; i < Around; i++)
                {
                    points[i] = new Vector3(Mathf.Cos(i * Mathf.PI * 2f / Around), Mathf.Sin(i * Mathf.PI * 2f / Around)) * 0.995f;
                    uvs[i] = (Vector2)points[i] * 0.5f + Vector2.one * 0.5f;
                    colors[i] = color;
                    if (i > 1)
                        (triangles[i * 3 - 6], triangles[i * 3 - 5], triangles[i * 3 - 4]) = (0, i - 1, i);
                }
                Mesh mesh = new Mesh { name = "iiMenu_PortalDisc", hideFlags = HideFlags.HideAndDontSave, vertices = points, uv = uvs, colors = colors, triangles = triangles };
                mesh.UploadMeshData(true);
                return mesh;
            }

            private static Texture2D Bake(int wide, int tall, Func<float, float, float> alpha)
            {
                Texture2D texture = new Texture2D(wide, tall, TextureFormat.RGBA32, true) { wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4, hideFlags = HideFlags.HideAndDontSave };
                Color32[] pixels = new Color32[wide * tall];
                for (int y = 0; y < tall; y++)
                    for (int x = 0; x < wide; x++)
                        pixels[y * wide + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha((x + 0.5f) / wide, y / (tall - 1f))) * 255f));
                texture.SetPixels32(pixels);
                texture.Apply(true, true);
                return texture;
            }

            // Repeats after 1 to the side, and up as well when tall is a whole number
            private static float Noise(float u, float v, int wide, float tall, int seed)
            {
                float x = u * wide, y = v * tall, sum = 0f, size = 0.5f;
                int across = wide, down = Mathf.Max(1, Mathf.RoundToInt(tall));
                for (int octave = 0; octave < 4; octave++, x *= 2f, y *= 2f, across *= 2, down *= 2, size *= 0.5f)
                {
                    int left = Mathf.FloorToInt(x), low = Mathf.FloorToInt(y);
                    float a = Mathf.SmoothStep(0f, 1f, x - left), b = Mathf.SmoothStep(0f, 1f, y - low);
                    sum += size * Mathf.Lerp(Mathf.Lerp(Spot(left, low), Spot(left + 1, low), a), Mathf.Lerp(Spot(left, low + 1), Spot(left + 1, low + 1), a), b);

                    float Spot(int i, int j)
                    {
                        uint hash = (uint)(((i % across + across) % across) * 374761393 + ((j % down + down) % down) * 668265263 + (seed + octave) * 982451653);
                        hash = (hash ^ hash >> 13) * 1274126177;
                        return ((hash ^ hash >> 16) & 65535) / 65535f;
                    }
                }
                return sum / 0.9375f;
            }

            private static float Fade(float from, float to, float value) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, value));

            // v is 0 on the outer edge. Sharp outside, tongues that lean along the rim inside.
            private static float Flame(float u, float v)
            {
                float reach = 0.16f + 0.62f * Mathf.Pow(Noise(u + v * 0.06f, v * 0.35f, 11, 2f, 3), 1.9f);
                return Fade(0f, 0.05f, v) * (1f - Fade(reach * 0.5f, reach * 1.25f, v));
            }

            private static float Smoulder(float u, float v)
            {
                float reach = 0.5f + 0.5f * Noise(u, v * 0.5f, 5, 2f, 11);
                return Fade(0f, 0.12f, v) * Mathf.Pow(1f - Mathf.Clamp01(v / reach), 1.4f);
            }

            // v is 0 at the rim. Thin streaks that peel off along the turn.
            private static float Wisps(float u, float v)
            {
                float away = v, along = u + away * 0.34f;
                float streak = Noise(along, away * 0.35f, 16, 2f, 21), patch = Noise(along, away * 0.6f, 4, 2f, 33);
                return Fade(0.5f, 0.74f, streak) * Fade(0.34f, 0.6f, patch) * Mathf.Pow(1f - away, 1.3f) * Fade(0f, 0.06f, away);
            }

            // Smoke stirred around the middle
            private static float Swirl(float u, float v)
            {
                Vector2 at = new Vector2(u - 0.5f, v - 0.5f) * 2f;
                float radius = at.magnitude, angle = Mathf.Atan2(at.y, at.x) + (1f - radius) * 4.2f;
                Vector2 turned = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (radius * 0.5f) + Vector2.one * 0.5f;
                float bend = Noise(turned.x, turned.y, 3, 3f, 41);
                float smoke = Noise(turned.x + bend * 0.3f, turned.y + bend * 0.2f, 4, 4f, 57);
                return Fade(0.33f, 0.78f, smoke) * Mathf.Lerp(0.75f, 1f, radius);
            }

            public void Dispose()
            {
                foreach (Mesh[] set in new[] { shadow, back, fire, tails, fill, clouds })
                    foreach (Mesh mesh in set)
                        Object.Destroy(mesh);
                foreach (Texture2D texture in new[] { flame, glow, wisps, swirl })
                    Object.Destroy(texture);
            }
        }

        #endregion

        #region Sounds

        private static void Play(string sound, Vector3 position, float volume = 1f)
        {
            string file = $"Audio/Mods/Movement/PortalGun/{sound}.ogg";
            Libraries.Core.Assets.LoadServerSound(file, clip =>
            {
                if (hooked && clip != null)
                    ToyWorld.Play(clip, position, volume, 1f, share: SharedSounds.Portals);
            });
        }

        private static void PreloadSounds()
        {
            foreach (string sound in new[] { "portalgun_blue", "portalgun_orange", "portalgun_powerup", "portalgun_fizzle", "portal_open1", "portal_open2", "portal_open3", "portal_close", "portal_invalid", "portal_enter1", "portal_exit1" })
                Libraries.Core.Assets.LoadServerSound($"Audio/Mods/Movement/PortalGun/{sound}.ogg");
        }

        #endregion

        public static void Disable()
        {
            if (!hooked)
                return;
            hooked = false;
            Application.onBeforeRender -= BeforeRender;
            RenderPipelineManager.beginCameraRendering -= OnCamera;
            Remove(portals[0]);
            Remove(portals[1]);
            Release(views);
            Release(oldViews);
            shots[0] = shots[1] = null;
            Object.Destroy(gun);
            Object.Destroy(runner);
            if (lens != null)
            {
                LightingPass.skyCameras.Remove(lens);
                Object.Destroy(lens.gameObject);
            }
            lens = null;
            pass.Dispose();
            pass = null;
            limbs.Clear();
            limbsShown = 0;
            body.Clear();
            sent.Clear();
            ToyWorld.Drop(User);
        }
    }
}
