/*
 * ii's Stupid Menu  Modules/Classes/Toys/ToyHolder.cs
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

using iiMenu.Libraries.Audio;
using System;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes.Toys
{
    /// <summary>The weapon in one hand: how it is held, fired, reloaded and swung.</summary>
    public sealed class ToyHolder
    {
        public const string User = "Weapon Sandbox";
        private static readonly ToyHolder left = new ToyHolder(true), right = new ToyHolder(false);

        public static int RightWeapon = 1, LeftWeapon;
        public static bool EndlessAmmo;
        /// <summary>A minigame decides what you hold.</summary>
        public static bool Locked;
        private static bool running;
        public static bool Running => running;

        private readonly bool isLeft;
        private int built = -1;
        private ToyWeapon weapon;
        private GameObject model, spinner;
        private TextMeshPro counter;
        private TrailRenderer trail;
        private AudioSource loop;
        private Camera scopeCamera;
        private RenderTexture scopeTexture;
        private Material scopeMaterial;
        private float kick, nextShot, reloadUntil, spin, warm, scopeAt, thrownAt = -1f;
        private bool triggerHeld, primaryHeld, secondaryHeld, gripHeld, armed;
        private int ammo;
        private Vector3 lastStart, lastEnd, handVelocity, lastHand;
        private readonly float[] struck = new float[8];
        private readonly IToyTarget[] struckTargets = new IToyTarget[8];
        private int nextStruck;
        private float clangAt, swingAt, beamSentAt;

        private readonly ToyFlight flight;
        private readonly ToyBow.Draw draw;
        private ToyBow bow;

        private ToyHolder(bool isLeft)
        {
            this.isLeft = isLeft;
            flight = new ToyFlight(isLeft);
            draw = new ToyBow.Draw(isLeft);
        }

        /// <summary>True when a shield is held between a point and the player.</summary>
        public static bool ShieldBlocks(Vector3 from) => left.Blocks(from) || right.Blocks(from);

        private bool Blocks(Vector3 from)
        {
            if (model == null || !model.activeSelf || weapon.fire != ToyFire.Shield)
                return false;
            Vector3 shield = model.transform.position;
            return Vector3.Dot(model.transform.forward, (from - shield).normalized) > 0.35f && Vector3.Distance(from, shield) < 2.2f * ToyPlayer.Scale;
        }

        public static void Enable()
        {
            running = true;
            ToyWorld.Use(User);
            Warm();
        }

        public static void Warm()
        {
            foreach (ToyWeapon weapon in ToyArsenal.All)
                ToyKit.Warm(weapon.sound);
            ToyKit.Warm("explosion", "nuke", "blackhole", "charge", "beep", "thud", "bounce", "break", "glass", "engine");
        }

        /// <summary>Turns the sandbox on if needed, then puts something in it.</summary>
        public static void Place(Action place)
        {
            if (!ToyPlayer.Ready)
                return;
            if (Locked)
            {
                ToyPlayer.Error("You can not do that during a minigame.");
                return;
            }
            if (!running)
                ToyPlayer.TurnOn(User);
            if (ToyWorld.Exists)
                place();
        }

        public static void Disable()
        {
            running = false;
            left.Remove();
            right.Remove();
            ToyProp.Clear();
            ToyTank.Remove();
            ToyShots.Disable();
            ToyRopes.Forget();
            ToyWorld.Drop(User);
        }

        public static void Update()
        {
            if (!running || !ToyPlayer.Ready || !ToyWorld.Exists)
                return;

            left.Frame(LeftWeapon - 1, chosen => LeftWeapon = chosen + 1);
            right.Frame(RightWeapon - 1, chosen => RightWeapon = chosen + 1);
            ToyTank.Update();
            ToyRopes.Update();
        }

        private void Remove()
        {
            flight.Remove();
            draw.Stop();
            bow = null;
            built = -1;
            armed = false;
            warm = spin = 0f;
            if (model != null)
                Object.Destroy(model);
            ToyPlayer.RemoveCamera(scopeCamera);
            if (scopeTexture != null)
                Object.Destroy(scopeTexture);
            if (scopeMaterial != null)
                Object.Destroy(scopeMaterial);
            model = spinner = null;
            scopeCamera = null;
            scopeTexture = null;
            scopeMaterial = null;
            counter = null;
            trail = null;
            loop = null;
        }

        /// <summary>The look of a weapon, with the sound it keeps making if it has one.</summary>
        public static void MakeModel(ToyWeapon weapon, out GameObject model, out GameObject spinner, out AudioSource loop)
        {
            ToyMesh mesh = new ToyMesh();
            weapon.build(mesh);
            model = mesh.Make("iiMenu_Weapon", ToyWorld.Root);
            spinner = null;
            loop = null;

            if (weapon.spin != null)
            {
                ToyMesh turning = new ToyMesh();
                weapon.spin(turning);
                spinner = turning.Make("Spin", model.transform);
                spinner.transform.localPosition = weapon.spinAt;
            }
            if (weapon.fire == ToyFire.Bow)
                ToyBow.Dress(model);

            if (weapon.fire != ToyFire.Beam && weapon.sound != "hum")
                return;
            loop = ToyWorld.Speaker("Loop", model.transform);
            ToyKit.Loop(loop, weapon.sound, weapon.fire == ToyFire.Melee);
            SharedSounds.Share(loop, SharedSounds.Toys);
        }

        private void Build(int index)
        {
            Remove();
            built = index;
            weapon = ToyArsenal.All[index];
            ammo = weapon.magazine;
            reloadUntil = 0f;
            thrownAt = -1f;

            MakeModel(weapon, out model, out spinner, out loop);
            model.TryGetComponent(out bow);

            if (weapon.magazine > 0)
            {
                GameObject holder = new GameObject("Ammo");
                holder.transform.SetParent(model.transform, false);
                holder.transform.localPosition = new Vector3(0.048f, 0.075f, -0.05f);
                holder.transform.localRotation = Quaternion.Euler(25f, 0f, 0f);
                counter = holder.AddComponent<TextMeshPro>();
                counter.rectTransform.sizeDelta = new Vector2(0.2f, 0.05f);
                counter.alignment = TextAlignmentOptions.Center;
                counter.fontSize = 0.24f;
                counter.color = weapon.color;
            }

            if (weapon.fire == ToyFire.Melee || weapon.fire == ToyFire.Return)
            {
                GameObject tip = new GameObject("Trail");
                tip.transform.SetParent(model.transform, false);
                tip.transform.localPosition = Vector3.Lerp(weapon.bladeStart, weapon.bladeEnd, 0.8f);
                trail = tip.AddComponent<TrailRenderer>();
                trail.sharedMaterial = ToyKit.Painted;
                trail.time = 0.12f;
                trail.minVertexDistance = 0.03f;
                trail.startWidth = Vector3.Distance(weapon.bladeStart, weapon.bladeEnd) * 0.5f;
                trail.endWidth = 0f;
                trail.startColor = weapon.color;
                trail.endColor = new Color(weapon.color.r, weapon.color.g, weapon.color.b, 0f);
            }

            if (weapon.scopeAt != Vector3.zero)
                BuildScope();
        }

        private void BuildScope()
        {
            scopeTexture = new RenderTexture(384, 384, 24);
            scopeCamera = ToyPlayer.MakeCamera("iiMenu_Scope", ToyWorld.Root, scopeTexture);
            scopeCamera.fieldOfView = 7f;
            scopeMaterial = new Material(ToyPlayer.UnlitShader) { color = Color.white, mainTexture = scopeTexture };
            scopeMaterial.SetFloat("_Cull", 0f);

            const int sides = 24;
            const float radius = 0.027f;
            Vector3[] points = new Vector3[sides + 1];
            Vector2[] uvs = new Vector2[sides + 1];
            int[] triangles = new int[sides * 3];
            uvs[0] = Vector2.one * 0.5f;
            for (int i = 0; i < sides; i++)
            {
                float angle = i * Mathf.PI * 2f / sides;
                Vector2 way = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                points[i + 1] = way * radius;
                uvs[i + 1] = Vector2.one * 0.5f + way * 0.5f;
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = (i + 1) % sides + 1;
                triangles[i * 3 + 2] = i + 1;
            }
            Mesh mesh = new Mesh { vertices = points, uv = uvs, triangles = triangles };
            MeshRenderer lens = ToyKit.Quad("Lens", model.transform, scopeMaterial);
            lens.GetComponent<MeshFilter>().sharedMesh = mesh;
            lens.transform.localPosition = weapon.scopeAt;
            OwnedAssets.Track(lens.gameObject, mesh);

            Color32 line = ToyKit.Rgb(20, 20, 20);
            GameObject cross = new ToyMesh().Box(new Vector3(0f, 0f, -0.0006f), new Vector3(radius * 2f, 0.0004f, 0.0001f), line).Box(new Vector3(0f, 0f, -0.0006f), new Vector3(0.0004f, radius * 2f, 0.0001f), line)
                .Box(new Vector3(0f, 0f, -0.0008f), new Vector3(0.0009f, 0.0009f, 0.0001f), ToyKit.Rgb(255, 40, 30), glow: true).Make("Cross", model.transform);
            cross.transform.localPosition = weapon.scopeAt;
        }

        private void Frame(int index, Action<int> choose)
        {
            ToyPlayer.Hand(isLeft, out Vector3 hand, out Quaternion rotation);
            float delta = Mathf.Max(Time.deltaTime, 0.001f), scale = ToyPlayer.Scale;
            handVelocity = Vector3.Lerp(handVelocity, (hand - lastHand) / delta, 0.4f);
            lastHand = hand;

            bool holding = ToyPlayer.Grip(isLeft) && !ToyGrab.Busy[isLeft ? 0 : 1] && index >= 0 && !ToyTank.Driving;
            bool trigger = ToyPlayer.Trigger(isLeft), primary = ToyPlayer.Primary(isLeft), secondary = ToyPlayer.Secondary(isLeft);
            bool pressed = trigger && !triggerHeld, released = !trigger && triggerHeld;
            bool primaryPressed = primary && !primaryHeld, secondaryPressed = secondary && !secondaryHeld;
            triggerHeld = trigger;
            primaryHeld = primary;
            secondaryHeld = secondary;

            if (flight.Out)
            {
                if (built != index && index >= 0 || index < 0)
                    flight.Remove();
                else
                {
                    FlyBack(hand, rotation, scale, delta, pressed || holding && !gripHeld);
                    gripHeld = holding;
                    return;
                }
            }
            gripHeld = holding;

            if (!holding)
            {
                if (draw.Drawn)
                    draw.Stop();
                if (model != null && model.activeSelf)
                {
                    if (armed)
                        Throw(hand, rotation, scale);
                    model.SetActive(false);
                }
                armed = false;
                warm = 0f;
                return;
            }

            if (secondaryPressed && !Locked)
            {
                index = (index + 1) % ToyArsenal.All.Length;
                choose(index);
                ToyWorld.Say(hand + Vector3.up * 0.16f * scale, ToyArsenal.All[index].name, Color.white, 0.35f);
                ToyWorld.Play("click", hand, 0.5f);
            }

            if (built != index || model == null)
                Build(index);

            bool drawn = !model.activeSelf;
            model.SetActive(true);

            bool reloading = Time.time < reloadUntil;
            float dip = reloading ? Mathf.Sin(Mathf.PI * Mathf.Clamp01((reloadUntil - Time.time) / weapon.reload)) * 38f : 0f;
            kick = Mathf.Lerp(kick, 0f, 1f - Mathf.Exp(-14f * delta));
            float tilt = weapon.fire == ToyFire.Melee || weapon.fire == ToyFire.Return && !weapon.comesBack ? -48f : 0f;
            model.transform.localScale = Vector3.one * scale;
            model.transform.SetPositionAndRotation(hand - rotation * Vector3.forward * (kick * 0.022f * scale), rotation * Quaternion.Euler(tilt + dip - kick * 5f, 0f, 0f));

            if (drawn)
            {
                lastStart = model.transform.TransformPoint(weapon.bladeStart);
                lastEnd = model.transform.TransformPoint(weapon.bladeEnd);
                if (trail != null)
                    trail.Clear();
                if (loop != null && weapon.fire == ToyFire.Melee)
                    loop.Play();
            }

            if (weapon.magazine > 0 && !reloading && ammo < weapon.magazine && (ammo <= 0 || primaryPressed))
            {
                ammo = weapon.magazine;
                reloadUntil = Time.time + weapon.reload;
                reloading = true;
                ToyWorld.Play("click", hand, 0.6f, 0.7f);
            }

            switch (weapon.fire)
            {
                case ToyFire.Melee:
                case ToyFire.Shield:
                    Swing(delta, scale);
                    break;
                case ToyFire.Return:
                    armed |= pressed;
                    if (released && armed)
                    {
                        Throw(hand, rotation, scale);
                        model.SetActive(false);
                        return;
                    }
                    Swing(delta, scale);
                    break;
                case ToyFire.Bow:
                    draw.Update(bow, hand, rotation, trigger, primaryPressed, scale, delta);
                    break;
                case ToyFire.Throw:
                    HoldThrowable(hand, rotation, scale, pressed, released, primaryPressed);
                    break;
                default:
                    Shoot(hand, trigger, pressed, reloading, delta, scale);
                    break;
            }

            if (spinner != null)
            {
                spin = Mathf.MoveTowards(spin, trigger && !reloading ? 1f : 0f, delta * 1.6f);
                spinner.transform.Rotate(0f, 0f, (weapon.warmup > 0f ? spin * 1400f : kick * 160f) * delta);
            }

            if (counter != null)
                ToyPlayer.StyleText(counter, reloading ? "..." : ammo.ToString());

            RenderScope();
            if (model.transform.localScale.x > 0.001f)
                ToyNet.Hold(isLeft ? 0 : 1, (byte)index, model.transform, loop != null ? loop.isPlaying : weapon.fire == ToyFire.Bow ? draw.Drawn : trigger && !reloading);
        }

        private void RenderScope()
        {
            if (scopeCamera == null || Time.unscaledTime < scopeAt)
                return;

            Vector3 lens = model.transform.TransformPoint(weapon.scopeAt), eye = ToyPlayer.Camera.position;
            Vector3 toLens = lens - eye;
            if (toLens.magnitude > 0.7f * ToyPlayer.Scale || Vector3.Dot(toLens.normalized, model.transform.forward) < 0.6f)
                return;

            scopeAt = Time.unscaledTime + 1f / 45f;
            scopeCamera.transform.SetPositionAndRotation(model.transform.TransformPoint(weapon.muzzle), model.transform.rotation);
            scopeCamera.Render();
        }

        private void Kick(float strength)
        {
            kick = Mathf.Min(kick + strength, 4f);
            ToyPlayer.Vibrate(isLeft, Mathf.Clamp(0.4f + strength * 0.5f, 0.4f, 2f), 0.05f);
        }

        private void Shoot(Vector3 hand, bool trigger, bool pressed, bool reloading, float delta, float scale)
        {
            Vector3 muzzle = model.transform.TransformPoint(weapon.muzzle), forward = model.transform.forward;

            if (weapon.warmup > 0f)
            {
                bool charging = trigger && !reloading;
                if (weapon.fire == ToyFire.Rail)
                {
                    if (charging && Time.time > nextShot)
                    {
                        if (warm <= 0f)
                            ToyWorld.Play("charge", muzzle, 0.35f);
                        warm += delta / weapon.warmup;
                        ToyWorld.Puff(muzzle + Random.insideUnitSphere * (0.12f * scale), Vector3.zero, weapon.color, 0.08f * scale * (1f + warm), 0.08f);
                        ToyPlayer.Vibrate(isLeft, warm * 0.4f, 0.03f);
                    }
                    else
                        warm = 0f;
                    if (warm < 1f)
                        return;
                    warm = 0f;
                }
                else
                {
                    warm = Mathf.MoveTowards(warm, charging ? 1f : 0f, delta / weapon.warmup);
                    if (warm < 1f)
                        return;
                }
            }

            if (loop != null && (!trigger || reloading) && loop.isPlaying)
                loop.Stop();

            if (reloading || Time.time < nextShot || !(weapon.auto || weapon.fire == ToyFire.Rail ? trigger : pressed))
                return;

            nextShot = Mathf.Max(nextShot + 1f / weapon.rate, Time.time + 1f / weapon.rate - delta);
            if (!EndlessAmmo)
                ammo--;

            // Starts at the hand so a barrel pushed through a wall does not shoot through it
            Vector3 start = muzzle - forward * Vector3.Dot(muzzle - hand, forward);
            Kick(weapon.kick);

            switch (weapon.fire)
            {
                case ToyFire.Bullet:
                    Flash(muzzle, forward, scale);
                    ToyWorld.Play(weapon.sound, muzzle, 0.8f, weapon.pitch > 0f ? weapon.pitch * Random.Range(0.95f, 1.05f) : 0f);
                    for (int i = 0; i < weapon.pellets; i++)
                        Bullet(start, muzzle, Quaternion.LookRotation(forward) * Quaternion.Euler(Random.insideUnitCircle * weapon.spread) * Vector3.forward, scale, i < 4, i == 0);
                    break;
                case ToyFire.Shot:
                    Flash(muzzle, forward, scale);
                    ToyWorld.Play(weapon.sound, muzzle, 0.8f, weapon.pitch);
                    ToyShots.Launch(weapon, Physics.Linecast(start, muzzle, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) ? start : muzzle, model.transform.rotation, forward * weapon.shot.speed + ToyPlayer.Velocity * 0.5f, scale);
                    break;
                case ToyFire.Beam:
                    Beam(start, muzzle, forward, scale);
                    break;
                case ToyFire.Rail:
                    ToyWorld.Play(weapon.sound, muzzle);
                    ToyWorld.Shake(muzzle, 0.35f, 5f);
                    Rail(start, muzzle, forward, scale);
                    break;
                case ToyFire.Arc:
                    Arc(muzzle, forward, scale);
                    break;
            }
        }

        private void Flash(Vector3 muzzle, Vector3 forward, float scale)
        {
            float size = Mathf.Clamp(0.12f + weapon.kick * 0.07f, 0.12f, 0.35f) * scale;
            Color hot = Color.Lerp(weapon.color, Color.white, 0.5f);
            ToyWorld.Puff(muzzle + forward * size * 0.3f, Vector3.zero, hot, size, 0.05f);
            ToyWorld.Puff(muzzle + forward * size * 0.7f, forward, weapon.color, size * 0.6f, 0.05f);
            if (weapon.kick > 1.2f)
                ToyWorld.Puff(muzzle, forward * 1.5f, new Color(0.7f, 0.7f, 0.7f, 0.35f), size, 0.5f);
        }

        private static readonly RaycastHit[] pierced = new RaycastHit[16];

        private void Bullet(Vector3 start, Vector3 muzzle, Vector3 way, float scale, bool shown, bool first)
        {
            const float range = 200f;
            bool any = Physics.Raycast(start, way, out RaycastHit hit, range, ToyPlayer.MapMask | ToyPlayer.PropMask, QueryTriggerInteraction.Ignore);
            Vector3 end = any ? hit.point : start + way * range;
            if (shown)
            {
                ToyWorld.Trace(muzzle, end, new Color(weapon.color.r, weapon.color.g, weapon.color.b, 0.8f), 0.008f, 0.07f);
                ToyNet.Fired((byte)built, first, any && ToyWorld.TargetOf(hit.collider) == null, muzzle, end);
            }
            if (any)
                Impact(hit, way, weapon.damage, 3f, 0.07f * scale);
        }

        private static void Impact(RaycastHit hit, Vector3 way, float damage, float push, float mark)
        {
            IToyTarget target = ToyWorld.TargetOf(hit.collider);
            if (target != null)
            {
                target.Hit(new ToyHit { point = hit.point, push = way * push, damage = damage });
                ToyWorld.Sparks(hit.point, hit.normal, new Color(1f, 0.85f, 0.5f), 3, 2f);
                return;
            }
            ToyWorld.Mark(hit.point, hit.normal, mark);
            ToyWorld.Sparks(hit.point, hit.normal, new Color(1f, 0.8f, 0.45f), 4, 2.5f, 0.014f, 0.3f);
            ToyWorld.Puff(hit.point, hit.normal * 0.6f, new Color(0.7f, 0.67f, 0.62f, 0.45f), mark * 2f, 0.35f);
        }

        private void Beam(Vector3 start, Vector3 muzzle, Vector3 forward, float scale)
        {
            if (!loop.isPlaying)
                loop.Play();
            loop.volume = 0.5f * ToyWorld.Volume;

            bool any = Physics.Raycast(start, forward, out RaycastHit hit, 200f, ToyPlayer.MapMask | ToyPlayer.PropMask, QueryTriggerInteraction.Ignore);
            Vector3 end = any ? hit.point : start + forward * 200f;
            ToyWorld.Trace(muzzle, end, weapon.color, 0.022f, 0.09f);
            ToyWorld.Trace(muzzle, end, Color.white, 0.008f, 0.09f);
            ToyWorld.Puff(muzzle, Vector3.zero, weapon.color, 0.1f * scale, 0.05f);
            if (Time.time > beamSentAt + 0.09f)
            {
                beamSentAt = Time.time;
                ToyNet.Fired((byte)built, true, any, muzzle, end);
            }
            if (!any)
                return;
            ToyWorld.Light(hit.point, hit.normal, weapon.color, 0.7f, 0.1f);
            Impact(hit, forward, weapon.damage / weapon.rate, 0.25f, 0.045f * scale);
        }

        private void Rail(Vector3 start, Vector3 muzzle, Vector3 forward, float scale)
        {
            float reach = 300f;
            if (Physics.Raycast(start, forward, out RaycastHit wall, reach, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
            {
                reach = wall.distance;
                Impact(wall, forward, 0f, 0f, 0.2f * scale);
                ToyWorld.Light(wall.point, wall.normal, weapon.color, 2f, 0.35f, true);
            }

            int count = Physics.SphereCastNonAlloc(start, 0.05f, forward, pierced, reach, ToyPlayer.PropMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (ToyWorld.TargetOf(pierced[i].collider) != null)
                    Impact(new RaycastHit { point = pierced[i].point == Vector3.zero ? start : pierced[i].point, normal = pierced[i].normal }, pierced[i].collider, forward, weapon.damage);

            Vector3 end = start + forward * reach;
            ToyWorld.Trace(muzzle, end, weapon.color, 0.06f, 0.4f);
            ToyWorld.Trace(muzzle, end, Color.white, 0.02f, 0.25f);
            ToyNet.Fired((byte)built, true, reach < 300f, muzzle, end);
            Vector3 side = Vector3.Cross(forward, Vector3.up).normalized;
            for (int i = 0; i < 30; i++)
                ToyWorld.Puff(muzzle + forward * (Mathf.Min(reach, 24f) * i / 30f) + Quaternion.AngleAxis(i * 40f, forward) * side * 0.08f, Vector3.zero, weapon.color, 0.07f, 0.5f);
        }

        private static void Impact(RaycastHit at, Collider collider, Vector3 way, float damage)
        {
            ToyWorld.TargetOf(collider).Hit(new ToyHit { point = at.point, push = way * 7f, damage = damage });
            ToyWorld.Sparks(at.point, way, new Color(0.6f, 0.85f, 1f), 8, 4f);
        }

        private void Arc(Vector3 muzzle, Vector3 forward, float scale)
        {
            ToyWorld.Play(weapon.sound, muzzle, 0.45f);
            const float range = 9f;
            Vector3 from = muzzle;
            IToyTarget last = null, before = null;
            int jumps = 0;
            for (; jumps < 4; jumps++)
            {
                IToyTarget best = null;
                float bestScore = float.MaxValue;
                foreach (IToyTarget target in ToyWorld.Targets)
                {
                    if (target == last || target == before)
                        continue;
                    Vector3 way = target.Center - from;
                    float distance = way.magnitude, angle = Vector3.Angle(forward, way);
                    if (distance > (jumps == 0 ? range : 4.5f) || jumps == 0 && angle > 28f)
                        continue;
                    float score = distance + (jumps == 0 ? angle * 0.15f : 0f);
                    if (score < bestScore && !Physics.Linecast(from, target.Center, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                    {
                        best = target;
                        bestScore = score;
                    }
                }
                if (best == null)
                    break;
                Vector3 to = best.Center;
                ToyWorld.Bolt(from, to, weapon.color, 0.018f, 0.1f);
                ToyNet.Fired((byte)built, jumps == 0, false, from, to);
                ToyWorld.Sparks(to, Vector3.zero, weapon.color, 3, 2f);
                before = last;
                last = best;
                best.Hit(new ToyHit { point = to, push = (to - from).normalized * 0.4f, damage = weapon.damage * (1f - jumps * 0.2f) });
                from = to;
            }

            if (jumps > 0)
                return;
            Vector3 stray = Quaternion.LookRotation(forward) * Quaternion.Euler(Random.insideUnitCircle * 14f) * Vector3.forward;
            bool any = Physics.Raycast(muzzle, stray, out RaycastHit hit, range * 0.6f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore);
            Vector3 strayEnd = any ? hit.point : muzzle + stray * (range * 0.4f);
            ToyWorld.Bolt(muzzle, strayEnd, weapon.color, 0.014f, 0.08f);
            ToyNet.Fired((byte)built, true, false, muzzle, strayEnd);
            if (any)
                ToyWorld.Light(hit.point, hit.normal, weapon.color, 0.8f, 0.12f);
        }

        private void HoldThrowable(Vector3 hand, Quaternion rotation, float scale, bool pressed, bool released, bool primaryPressed)
        {
            if (weapon.shot.remote && primaryPressed && ToyShots.Charges > 0)
            {
                ToyWorld.Play("beep", hand);
                ToyShots.Detonate();
            }

            bool empty = Time.time < thrownAt + 0.45f && thrownAt >= 0f;
            model.transform.localScale = Vector3.one * (empty ? 0.0001f : scale);
            if (empty)
                return;

            if (pressed)
            {
                armed = true;
                ToyWorld.Play(weapon.sound, hand, 0.6f);
                ToyPlayer.Vibrate(isLeft, 0.6f, 0.05f);
            }
            if (released && armed)
                Throw(hand, rotation, scale);
        }

        private void Throw(Vector3 hand, Quaternion rotation, float scale)
        {
            armed = false;
            thrownAt = Time.time;
            ToyWorld.Play("swing", hand, 0.4f);
            if (weapon.fire == ToyFire.Return)
            {
                flight.Throw(weapon, model.transform, handVelocity, scale);
                return;
            }
            ToyShots.Launch(weapon, hand, rotation, Vector3.ClampMagnitude(handVelocity * 1.35f, 26f), scale);
        }

        private void FlyBack(Vector3 hand, Quaternion rotation, float scale, float delta, bool calls)
        {
            if (model.activeSelf)
                model.SetActive(false);
            if (calls && !flight.Returning)
            {
                flight.Call();
                ToyPlayer.Vibrate(isLeft, 0.5f, 0.08f);
            }
            if (!flight.Fly(hand, rotation, scale, delta))
            {
                ToyNet.Flying(isLeft ? 0 : 1, (byte)built, flight.Model);
                return;
            }
            kick = 1.5f;
            ToyWorld.Play("pat", hand, 0.9f, 0.7f);
            ToyPlayer.Vibrate(isLeft, 1.8f, 0.09f);
        }

        private void Swing(float delta, float scale)
        {
            Vector3 start = model.transform.TransformPoint(weapon.bladeStart), end = model.transform.TransformPoint(weapon.bladeEnd);
            Vector3 move = end - lastEnd;
            float speed = (move / delta - ToyPlayer.Velocity).magnitude;
            Vector3 way = move.sqrMagnitude > 0f ? move.normalized : model.transform.forward;

            if (loop != null)
            {
                loop.volume = Mathf.Clamp01(0.15f + speed * 0.05f) * ToyWorld.Volume;
                loop.pitch = 1f + Mathf.Clamp(speed * 0.04f, 0f, 0.7f);
            }
            else if (speed > 5f && Time.time > swingAt && weapon.fire != ToyFire.Shield)
            {
                swingAt = Time.time + 0.35f;
                ToyWorld.Play("swing", end, Mathf.Clamp01(speed * 0.05f), weapon.pitch);
            }

            if (trail != null)
                trail.emitting = speed > 2.5f;

            if (speed > 1.4f)
            {
                float radius = weapon.bladeRadius * scale;
                Vector3 middleStart = (start + lastStart) * 0.5f, middleEnd = (end + lastEnd) * 0.5f;
                for (int pass = 0; pass < 2; pass++)
                {
                    Vector3 a = pass == 0 ? middleStart : start, b = pass == 0 ? middleEnd : end;
                    int count = Physics.OverlapCapsuleNonAlloc(a, b, radius, touched, ToyPlayer.PropMask, QueryTriggerInteraction.Ignore);
                    for (int i = 0; i < count; i++)
                    {
                        IToyTarget target = ToyWorld.TargetOf(touched[i]);
                        if (target == null || RecentlyStruck(target))
                            continue;
                        Vector3 point = touched[i].ClosestPoint(Vector3.Lerp(a, b, 0.7f));
                        float power = Mathf.Clamp(speed / 6f, 0.35f, 1.6f);
                        target.Hit(new ToyHit { point = point, push = way * (power * (weapon.fire == ToyFire.Shield ? 9f : 5f)), damage = weapon.damage * power, melee = true });
                        ToyWorld.Sparks(point, way * 0.5f, new Color(1f, 0.95f, 0.8f), 6, 3f);
                        bool clang = weapon.name == "Frying Pan" || weapon.fire == ToyFire.Shield;
                        ToyWorld.Play(clang ? "clang" : "thud", point, 0.8f);
                        ToyNet.Struck(clang, point);
                        ToyPlayer.Vibrate(isLeft, 1.2f, 0.07f);
                    }
                }

                if (weapon.fire != ToyFire.Shield && speed > 3f && Time.time > clangAt && Physics.Linecast(start, end, out RaycastHit wall, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                {
                    clangAt = Time.time + 0.3f;
                    ToyWorld.Play(weapon.name == "Bat" ? "thud" : "clang", wall.point, 0.45f, weapon.name == "Frying Pan" ? 0.8f : 1.4f);
                    ToyWorld.Sparks(wall.point, wall.normal, new Color(1f, 0.8f, 0.4f), 10, 3f, 0.014f, 0.35f);
                    ToyWorld.Mark(wall.point, wall.normal, 0.1f * scale);
                    ToyNet.Struck(weapon.name != "Bat", wall.point);
                    ToyPlayer.Vibrate(isLeft, 0.8f, 0.04f);
                }
            }

            lastStart = start;
            lastEnd = end;
        }

        private static readonly Collider[] touched = new Collider[16];

        private bool RecentlyStruck(IToyTarget target)
        {
            for (int i = 0; i < struck.Length; i++)
                if (struckTargets[i] == target && Time.time < struck[i])
                    return true;
            struckTargets[nextStruck] = target;
            struck[nextStruck] = Time.time + 0.3f;
            nextStruck = (nextStruck + 1) % struck.Length;
            return false;
        }
    }
}
