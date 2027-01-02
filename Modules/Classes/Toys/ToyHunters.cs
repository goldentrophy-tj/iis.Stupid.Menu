/*
 * ii's Stupid Menu  Modules/Classes/Toys/ToyHunters.cs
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

using iiMenu.Modules.Classes.Haptics;
using iiMenu.Libraries.Audio;
using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes.Toys
{
    /// <summary>Runs every nextbot and monster under one ray budget, and handles being caught.</summary>
    public static class ToyHunters
    {
        public const string User = "Hunters";
        private const int RaysPerFrame = 70;
        public const float SafeSeconds = 7f;

        private static readonly List<ToyHunter> all = new List<ToyHunter>(), guests = new List<ToyHunter>();
        private static int turn;
        private static GameObject screen;
        private static Material screenPicture, screenTint;
        private static float screenAge;
        private static bool screenShows;

        public static int MostHunters = 12;
        public static float SpeedScale = 1f;
        public static bool CatchRagdoll;

        public static bool Safe => ToyPrey.Local.Safe;
        public static int Count => all.Count;
        public static IReadOnlyList<ToyHunter> All => all;
        public static bool Full => all.Count >= MostHunters;

        public static void Use()
        {
            ToyWorld.Use(User);
            ToyKit.Warm("growl", "roar", "screech", "static", "stone", "step", "explosion", "break", "clang");
        }

        public static void Add(ToyHunter hunter)
        {
            if (all.Count == 0)
            {
                foreach (ToyPrey prey in ToyPrey.All)
                {
                    prey.Trail.Clear();
                    prey.KeepSafe(1.5f);
                }
            }
            hunter.Id = ToyNet.NextId();
            Begin(hunter, all);
        }

        public static void AddGuest(ToyHunter hunter) => Begin(hunter, guests);

        private static void Begin(ToyHunter hunter, List<ToyHunter> list)
        {
            if (all.Count + guests.Count == 0)
                ToyWorld.Tick += Update;
            list.Add(hunter);
            ToyWorld.Targets.Add(hunter);
        }

        public static void Remove(ToyHunter hunter)
        {
            Forget(hunter);
            if (hunter != null)
                Object.Destroy(hunter.gameObject);
        }

        public static void Forget(ToyHunter hunter)
        {
            if (all.Remove(hunter))
                ToyNet.HunterGone(hunter.Id, hunter.Dead);
            else if (!guests.Remove(hunter))
                return;
            ToyWorld.Targets.Remove(hunter);
            if (all.Count + guests.Count > 0)
                return;
            ToyWorld.Tick -= Update;
            if (screenShows)
                ToyWorld.Later(1.6f, () => { if (all.Count + guests.Count == 0) Finish(); });
            else
                Finish();
        }

        public static void RemoveAll<T>() where T : ToyHunter
        {
            foreach (ToyHunter hunter in all.ToArray())
                if (hunter is T)
                    Remove(hunter);
        }

        private static void Finish()
        {
            HideScreen();
            if (ToyWorld.Exists)
                ToyWorld.Drop(User);
        }

        private static void Update(float delta)
        {
            delta = Mathf.Min(delta, 0.05f);
            if (all.Count > 0)
                foreach (ToyPrey prey in ToyPrey.All)
                    prey.Record(delta);
            ToyHunter.Budget(RaysPerFrame);

            for (int i = 0; i < all.Count; i++)
            {
                all[i].Move(delta);
                all[i].Animate(delta);
            }

            for (int i = 0; i < all.Count && ToyHunter.RaysLeft > 0; i++)
            {
                turn = (turn + 1) % all.Count;
                all[turn].Think();
            }

            for (int a = 0; a < all.Count; a++)
                for (int b = a + 1; b < all.Count; b++)
                {
                    Vector3 apart = all[a].Position - all[b].Position;
                    apart.y = 0f;
                    if (apart.sqrMagnitude > 1.2f)
                        continue;
                    Vector3 push = (apart.sqrMagnitude < 0.001f ? Random.insideUnitSphere : apart.normalized) * (6f * delta);
                    push.y = 0f;
                    all[a].Nudge(push);
                    all[b].Nudge(-push);
                }

            for (int i = 0; i < guests.Count; i++)
            {
                guests[i].Follow(delta);
                guests[i].Animate(delta);
            }

            UpdateScreen(delta);

            if (!Safe && !CatchFrom(all) && ToyNet.HuntMe)
                CatchFrom(guests);
        }

        private static bool CatchFrom(List<ToyHunter> hunters)
        {
            foreach (ToyHunter hunter in hunters)
            {
                if (hunter.Owner == ToyNet.RoundOwner || !hunter.Catches())
                    continue;
                if (ToyHolder.ShieldBlocks(hunter.Center))
                {
                    hunter.Hit(new ToyHit { point = hunter.Center, push = (hunter.Position - ToyPlayer.Head).normalized * 10f, damage = 1f, melee = true });
                    ToyWorld.Play("clang", hunter.Center, share: hunter.Share);
                    return true;
                }
                Caught(hunter);
                return true;
            }
            return false;
        }

        private static void Caught(ToyHunter hunter)
        {
            ToyPrey.Local.KeepSafe(SafeSeconds);
            ToyNet.Caught();
            ToyWorld.Play(hunter.CatchSound, ToyPlayer.Head, 1f, 1f, share: hunter.Share);
            ToyWorld.Shake(ToyPlayer.Head, 1.2f, 5f);
            ToyPlayer.Vibrate(true, 2f, 0.4f);
            ToyPlayer.Vibrate(false, 2f, 0.4f);
            HapticSuit.Caught();
            ShowScreen(hunter);
            if (CatchRagdoll && !ToyTank.Driving)
                ToyPlayer.Fall(3.5f);
        }

        private static void ShowScreen(ToyHunter hunter)
        {
            HideScreen();
            screen = new GameObject("iiMenu_Caught");
            screen.transform.SetParent(ToyPlayer.Camera, false);
            screenTint = ToyKit.Blended(null, false);
            screenTint.color = hunter.CatchColor;
            screenTint.renderQueue = 4000;
            screenTint.SetFloat("_ZTest", 8f);
            MeshRenderer tint = ToyKit.Quad("Tint", screen.transform, screenTint);
            tint.transform.localPosition = Vector3.forward * 0.7f;
            tint.transform.localScale = new Vector3(8f, 8f, 1f);
            if (hunter.Portrait != null)
            {
                screenPicture = ToyKit.Blended(hunter.Portrait, false);
                screenPicture.renderQueue = 4001;
                MeshRenderer picture = ToyKit.Quad("Picture", screen.transform, screenPicture);
                picture.transform.localPosition = Vector3.forward * 0.6f;
            }
            screenAge = 0f;
            screenShows = true;
        }

        private static void UpdateScreen(float delta)
        {
            if (!screenShows)
                return;
            screenAge += delta;
            if (screen == null || screenAge > 1.5f)
            {
                HideScreen();
                return;
            }
            float fade = Mathf.Clamp01((1.5f - screenAge) * 1.4f);
            Color tint = screenTint.color;
            tint.a = 0.75f * fade;
            screenTint.color = tint;
            if (screenPicture == null)
                return;
            screenPicture.color = new Color(1f, 1f, 1f, fade);
            Transform picture = screen.transform.GetChild(1);
            picture.localScale = Vector3.one * Mathf.Lerp(0.25f, 0.85f, 1f - Mathf.Exp(-screenAge * 9f));
            picture.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(screenAge * 45f) * 5f * fade);
        }

        private static void HideScreen()
        {
            screenShows = false;
            foreach (Object asset in new Object[] { screen, screenPicture, screenTint })
                if (asset != null)
                    Object.Destroy(asset);
            screen = null;
            screenPicture = screenTint = null;
        }
    }

    /// <summary>A held light. The monsters ask it whether they are being lit.</summary>
    public sealed class ToyLamp
    {
        private static readonly List<ToyLamp> lit = new List<ToyLamp>();
        public const float Reach = 16f, HalfAngle = 17f;

        private readonly Transform holder;
        private readonly MeshRenderer spot, cone;
        private readonly Mesh coneMesh;
        private readonly Material coneMaterial;
        private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        private bool on;

        public ToyLamp(Transform holder, Vector3 at)
        {
            this.holder = holder;
            spot = ToyKit.Quad("Spot", ToyWorld.Root, ToyKit.Glow);
            spot.enabled = false;

            const int sides = 14;
            Vector3[] points = new Vector3[sides * 2];
            Vector2[] uvs = new Vector2[sides * 2];
            int[] triangles = new int[sides * 6];
            for (int i = 0; i < sides; i++)
            {
                float angle = i * Mathf.PI * 2f / sides;
                Vector3 way = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                points[i] = way * 0.02f;
                points[i + sides] = way * 0.75f + Vector3.forward * 2.6f;
                uvs[i] = new Vector2(0.5f, 0.55f);
                uvs[i + sides] = new Vector2(0.5f, 0.99f);
                int next = (i + 1) % sides;
                int[] face = { i, i + sides, next, next, i + sides, next + sides };
                Array.Copy(face, 0, triangles, i * 6, 6);
            }
            coneMesh = new Mesh { vertices = points, uv = uvs, triangles = triangles };
            coneMaterial = ToyKit.Blended(ToyKit.Dot, true);
            coneMaterial.color = new Color(1f, 0.96f, 0.82f, 0.1f);
            cone = ToyKit.Quad("Beam", holder, coneMaterial);
            cone.GetComponent<MeshFilter>().sharedMesh = coneMesh;
            cone.transform.localPosition = at;
            cone.enabled = false;
        }

        public bool On
        {
            get => on;
            set
            {
                on = value;
                cone.enabled = value;
                if (!value)
                {
                    spot.enabled = false;
                    lit.Remove(this);
                }
                else if (!lit.Contains(this))
                    lit.Add(this);
            }
        }

        public void Update()
        {
            if (!on)
                return;
            Transform beam = cone.transform;
            bool any = Physics.Raycast(beam.position, beam.forward, out RaycastHit hit, Reach, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore);
            spot.enabled = any;
            if (!any)
                return;
            spot.transform.SetPositionAndRotation(hit.point + hit.normal * 0.02f, Quaternion.LookRotation(-hit.normal));
            float size = 0.3f + hit.distance * 0.75f;
            spot.transform.localScale = Vector3.one * size;
            block.SetColor("_BaseColor", new Color(1f, 0.96f, 0.82f, Mathf.Clamp(1.1f - hit.distance / Reach, 0.15f, 0.8f)));
            spot.SetPropertyBlock(block);
        }

        public static bool Lights(Vector3 point)
        {
            foreach (ToyLamp lamp in lit)
            {
                if (lamp.cone == null || !lamp.holder.gameObject.activeInHierarchy)
                    continue;
                Transform beam = lamp.cone.transform;
                Vector3 way = point - beam.position;
                if (way.magnitude < Reach && Vector3.Angle(beam.forward, way) < HalfAngle && !Physics.Linecast(beam.position, point, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                    return true;
            }
            return false;
        }

        public void Remove()
        {
            lit.Remove(this);
            if (spot != null)
                Object.Destroy(spot.gameObject);
            if (cone != null)
                Object.Destroy(cone.gameObject);
            Object.Destroy(coneMesh);
            Object.Destroy(coneMaterial);
        }
    }

    /// <summary>The flashlight you carry against the monsters.</summary>
    public static class ToyFlashlight
    {
        private const string User = "Flashlight";
        private static GameObject model;
        private static ToyLamp lamp;
        private static bool triggerHeld, wasOn = true;

        public static void Enable()
        {
            ToyWorld.Use(User);
            ToyKit.Warm("click");
        }

        public static GameObject Model() => new ToyMesh().Tube(new Vector3(0f, 0f, -0.09f), new Vector3(0f, 0f, 0.07f), 0.017f, 0.017f, ToyKit.Rgb(44, 46, 52), 10).Tube(new Vector3(0f, 0f, 0.07f), new Vector3(0f, 0f, 0.12f), 0.018f, 0.032f, ToyKit.Rgb(230, 170, 40), 12)
                .Tube(new Vector3(0f, 0f, 0.12f), new Vector3(0f, 0f, 0.122f), 0.027f, 0.027f, ToyKit.Rgb(255, 250, 225), 12, true).Box(new Vector3(0f, 0.018f, 0.03f), new Vector3(0.01f, 0.006f, 0.02f), ToyKit.Rgb(214, 52, 46)).Make("iiMenu_Flashlight", ToyWorld.Root);

        public static void Update()
        {
            if (!ToyPlayer.Ready || !ToyWorld.Exists)
                return;

            if (model == null)
            {
                model = Model();
                lamp = new ToyLamp(model.transform, new Vector3(0f, 0f, 0.12f)) { On = wasOn };
            }

            ToyPlayer.Hand(true, out Vector3 hand, out Quaternion rotation);
            model.transform.SetPositionAndRotation(hand, rotation);
            model.transform.localScale = Vector3.one * ToyPlayer.Scale;

            bool trigger = ToyPlayer.Trigger(true);
            if (trigger && !triggerHeld)
            {
                wasOn = lamp.On = !lamp.On;
                ToyWorld.Play("click", hand, 0.5f, 1.3f, share: SharedSounds.Monsters);
            }
            triggerHeld = trigger;
            lamp.Update();
            ToyNet.Hold(2, ToyNet.Lamp, model.transform, lamp.On);
        }

        public static void Disable()
        {
            lamp?.Remove();
            lamp = null;
            if (model != null)
                Object.Destroy(model);
            model = null;
            ToyWorld.Drop(User);
        }
    }
}
