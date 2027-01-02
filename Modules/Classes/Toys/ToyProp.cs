/*
 * ii's Stupid Menu  Modules/Classes/Toys/ToyProp.cs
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

using iiMenu.Modules.Classes.Training;
using iiMenu.Libraries.Audio;
using System.Collections.Generic;
using UnityEngine;
using static iiMenu.Modules.Classes.Toys.ToyKit;

namespace iiMenu.Modules.Classes.Toys
{
    /// <summary>Things to shoot at: crates, barrels, dummies and score targets.</summary>
    public sealed class ToyProp : MonoBehaviour, IToyTarget
    {
        public enum Kind { Crate, Barrel, Dummy, Target, Bottle }

        private const int Most = 40;
        private static readonly List<ToyProp> all = new List<ToyProp>();
        public static int Score { get; private set; }
        public static IReadOnlyList<ToyProp> Own => all;

        private Kind kind;
        private Rigidbody body;
        private float health, standUpAt, deadUntil;
        private Vector3 home;
        private Quaternion homeRotation;
        private bool broken;

        // A copy of a friend's prop. The friend's game moves it, and this one only follows
        public int Owner;
        public ushort Id;
        public float SeenAt, SentAt;
        public bool Guest => Owner != 0;
        public Kind What => kind;
        public bool Hidden { get; private set; }
        public bool SentHidden { get; private set; }
        private Vector3 sentPosition;
        private Quaternion sentRotation;

        public Vector3 Center => transform.TransformPoint(kind == Kind.Dummy ? Vector3.up * 0.55f : Vector3.zero);

        public static ToyProp Spawn(Kind kind, Vector3 position, Quaternion rotation, int owner = 0)
        {
            all.RemoveAll(prop => prop == null);
            if (owner == 0 && all.Count >= Most)
                all[0].Remove();

            ToyMesh mesh = new ToyMesh();
            Color32 wood = Rgb(176, 122, 68), dark = Rgb(120, 78, 40), steel = Rgb(120, 126, 134);
            switch (kind)
            {
                case Kind.Crate:
                    mesh.Box(Vector3.zero, Vector3.one * 0.46f, wood);
                    foreach (float x in new[] { -0.21f, 0.21f })
                        foreach (float y in new[] { -0.21f, 0.21f })
                            mesh.Box(new Vector3(x, y, 0f), new Vector3(0.08f, 0.08f, 0.5f), dark).Box(new Vector3(x, 0f, y), new Vector3(0.08f, 0.5f, 0.08f), dark)
                                .Box(new Vector3(0f, x, y), new Vector3(0.5f, 0.08f, 0.08f), dark);
                    break;
                case Kind.Barrel:
                    mesh.Tube(Vector3.down * 0.35f, Vector3.up * 0.35f, 0.22f, 0.22f, Rgb(205, 48, 38), 12);
                    foreach (float y in new[] { -0.33f, -0.11f, 0.11f, 0.33f })
                        mesh.Tube(Vector3.up * (y - 0.018f), Vector3.up * (y + 0.018f), 0.235f, 0.235f, Rgb(140, 28, 24), 12);
                    mesh.Box(new Vector3(0f, 0f, -0.216f), new Vector3(0.17f, 0.15f, 0.02f), Rgb(250, 200, 40));
                    mesh.Box(new Vector3(0f, 0.015f, -0.228f), new Vector3(0.025f, 0.07f, 0.01f), Rgb(30, 30, 30)).Box(new Vector3(0f, -0.045f, -0.228f), new Vector3(0.025f, 0.02f, 0.01f), Rgb(30, 30, 30));
                    break;
                case Kind.Dummy:
                    Color32 cloth = Rgb(222, 184, 130), seam = Rgb(150, 105, 62);
                    mesh.Tube(Vector3.zero, Vector3.up * 0.05f, 0.26f, 0.22f, steel, 12).Tube(Vector3.up * 0.05f, Vector3.up * 0.3f, 0.035f, 0.035f, steel);
                    mesh.Ball(new Vector3(0f, 0.55f, 0f), new Vector3(0.22f, 0.29f, 0.17f), cloth).Ball(new Vector3(0f, 0.97f, 0f), new Vector3(0.15f, 0.16f, 0.15f), cloth);
                    mesh.Tube(new Vector3(0.18f, 0.68f, 0f), new Vector3(0.46f, 0.36f, -0.05f), 0.065f, 0.055f, cloth).Tube(new Vector3(-0.18f, 0.68f, 0f), new Vector3(-0.46f, 0.36f, -0.05f), 0.065f, 0.055f, cloth);
                    mesh.Ball(new Vector3(0.48f, 0.33f, -0.05f), Vector3.one * 0.075f, seam).Ball(new Vector3(-0.48f, 0.33f, -0.05f), Vector3.one * 0.075f, seam);
                    mesh.Tube(new Vector3(0f, 0.56f, -0.165f), new Vector3(0f, 0.56f, -0.18f), 0.1f, 0.1f, Rgb(210, 50, 45), 14).Tube(new Vector3(0f, 0.56f, -0.176f), new Vector3(0f, 0.56f, -0.186f), 0.062f, 0.062f, Rgb(245, 245, 245), 14)
                        .Tube(new Vector3(0f, 0.56f, -0.184f), new Vector3(0f, 0.56f, -0.192f), 0.03f, 0.03f, Rgb(210, 50, 45), 14);
                    mesh.Box(new Vector3(-0.055f, 0.99f, -0.145f), new Vector3(0.03f, 0.045f, 0.02f), Rgb(40, 32, 28)).Box(new Vector3(0.055f, 0.99f, -0.145f), new Vector3(0.03f, 0.045f, 0.02f), Rgb(40, 32, 28));
                    break;
                case Kind.Target:
                    mesh.Tube(new Vector3(0f, 0f, 0.03f), Vector3.zero, 0.4f, 0.4f, Rgb(245, 245, 245), 24);
                    mesh.Tube(Vector3.zero, new Vector3(0f, 0f, -0.006f), 0.32f, 0.32f, Rgb(40, 120, 220), 24).Tube(Vector3.zero, new Vector3(0f, 0f, -0.012f), 0.24f, 0.24f, Rgb(245, 245, 245), 24)
                        .Tube(Vector3.zero, new Vector3(0f, 0f, -0.018f), 0.16f, 0.16f, Rgb(220, 45, 45), 24).Tube(Vector3.zero, new Vector3(0f, 0f, -0.024f), 0.07f, 0.07f, Rgb(250, 210, 50), 24);
                    mesh.Box(new Vector3(0f, -0.62f, 0.05f), new Vector3(0.06f, 1f, 0.04f), wood).Box(new Vector3(0f, -1.11f, 0.05f), new Vector3(0.5f, 0.05f, 0.35f), dark);
                    break;
                default:
                    mesh.Tube(Vector3.down * 0.12f, Vector3.up * 0.04f, 0.045f, 0.045f, Rgb(70, 160, 90), 9).Tube(Vector3.up * 0.04f, Vector3.up * 0.09f, 0.045f, 0.018f, Rgb(70, 160, 90), 9)
                        .Tube(Vector3.up * 0.09f, Vector3.up * 0.14f, 0.018f, 0.018f, Rgb(90, 180, 110), 9).Tube(Vector3.down * 0.07f, Vector3.up * 0.01f, 0.047f, 0.047f, Rgb(240, 225, 180), 9);
                    break;
            }

            GameObject made = mesh.Make("iiMenu_" + kind, ToyWorld.Root);
            made.layer = ToyPlayer.PropLayer;
            ToyProp prop = made.AddComponent<ToyProp>();
            prop.kind = kind;
            made.transform.SetPositionAndRotation(position, rotation);
            prop.body = made.AddComponent<Rigidbody>();
            prop.body.interpolation = RigidbodyInterpolation.Interpolate;
            prop.body.collisionDetectionMode = CollisionDetectionMode.Continuous;
            prop.body.includeLayers = ToyPlayer.PropMask;

            switch (kind)
            {
                case Kind.Crate:
                    made.AddComponent<BoxCollider>().size = Vector3.one * 0.5f;
                    prop.health = 45f;
                    prop.body.mass = 4f;
                    break;
                case Kind.Dummy:
                    CapsuleCollider capsule = made.AddComponent<CapsuleCollider>();
                    capsule.center = Vector3.up * 0.57f;
                    capsule.height = 1.14f;
                    capsule.radius = 0.23f;
                    BoxCollider foot = made.AddComponent<BoxCollider>();
                    foot.center = Vector3.up * 0.03f;
                    foot.size = new Vector3(0.5f, 0.06f, 0.5f);
                    prop.health = 100f;
                    prop.body.mass = 6f;
                    prop.body.centerOfMass = Vector3.up * 0.15f;
                    break;
                case Kind.Target:
                    BoxCollider board = made.AddComponent<BoxCollider>();
                    board.center = new Vector3(0f, 0f, 0.01f);
                    board.size = new Vector3(0.8f, 0.8f, 0.05f);
                    prop.health = 1f;
                    prop.body.isKinematic = true;
                    break;
                default:
                    CapsuleCollider round = made.AddComponent<CapsuleCollider>();
                    round.radius = kind == Kind.Barrel ? 0.22f : 0.045f;
                    round.height = kind == Kind.Barrel ? 0.72f : 0.27f;
                    if (kind == Kind.Barrel)
                    {
                        BoxCollider flat = made.AddComponent<BoxCollider>();
                        flat.size = new Vector3(0.3f, 0.7f, 0.3f);
                    }
                    prop.health = kind == Kind.Barrel ? 25f : 1f;
                    prop.body.mass = kind == Kind.Barrel ? 6f : 0.6f;
                    break;
            }

            prop.home = position;
            prop.homeRotation = rotation;
            prop.Owner = owner;
            if (owner == 0)
            {
                prop.Id = ToyNet.NextId();
                all.Add(prop);
            }
            else
            {
                prop.body.isKinematic = true;
                prop.body.interpolation = RigidbodyInterpolation.None;
                prop.sentPosition = position;
                prop.sentRotation = rotation;
            }
            ToyWorld.Targets.Add(prop);
            return prop;
        }

        /// <summary>A place on the ground in front of you that is not inside a wall.</summary>
        public static Vector3 Ahead(float side, float distance, out Vector3 forward)
        {
            forward = Vector3.ProjectOnPlane(ToyPlayer.Forward, Vector3.up).normalized;
            if (forward == Vector3.zero)
                forward = Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            Vector3 way = forward * distance + right * side;
            Vector3 head = ToyPlayer.Head;
            if (Physics.Raycast(head, way.normalized, out RaycastHit wall, way.magnitude, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                way = way.normalized * Mathf.Max(0.4f, wall.distance - 0.4f);

            Vector3 spot = head + way;
            if (Physics.Raycast(spot, Vector3.down, out RaycastHit floor, 12f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                spot = floor.point;
            return spot;
        }

        /// <summary>Puts a prop on the ground where you point, or two meters in front of you.</summary>
        public static void SpawnAhead(Kind kind, float side = 0f, float distance = 2f)
        {
            Vector3 spot = Ahead(side, distance, out Vector3 forward);
            float lift = kind == Kind.Crate ? 0.28f : kind == Kind.Barrel ? 0.38f : kind == Kind.Target ? 1.14f : kind == Kind.Bottle ? 0.15f : 0.02f;
            Spawn(kind, spot + Vector3.up * lift, Quaternion.LookRotation(forward));
            ToyWorld.Play("thud", spot, 0.4f);
        }

        public static void SpawnRange()
        {
            Score = 0;
            for (int i = 0; i < 5; i++)
                SpawnAhead(i % 2 == 0 ? Kind.Target : Kind.Dummy, (i - 2) * 1.4f, 7f + Mathf.Abs(i - 2) * 1.2f);
            SpawnAhead(Kind.Barrel, -2.2f, 5f);
            SpawnAhead(Kind.Crate, 2.2f, 5f);
            for (int i = 0; i < 4; i++)
                SpawnAhead(Kind.Bottle, -0.9f + i * 0.6f, 4f);
        }

        public static void Clear(Kind only)
        {
            foreach (ToyProp prop in all.ToArray())
                if (prop != null && prop.kind == only)
                    prop.Remove();
        }

        public static void Clear()
        {
            foreach (ToyProp prop in all.ToArray())
                if (prop != null)
                    prop.Remove();
            all.Clear();
            Score = 0;
        }

        /// <summary>The middle is worth 10 points and the outer ring 2.</summary>
        public static int PointsFor(float distanceFromMiddle)
        {
            float[] rings = { 0.07f, 0.16f, 0.24f, 0.32f };
            for (int i = 0; i < rings.Length; i++)
                if (distanceFromMiddle <= rings[i])
                    return 10 - i * 2;
            return 2;
        }

        /// <summary>True when it moved since the last time it was sent.</summary>
        public bool Moved => (transform.position - sentPosition).sqrMagnitude > 0.0004f || Quaternion.Angle(transform.rotation, sentRotation) > 1.5f;

        public void MarkSent()
        {
            SentAt = Time.unscaledTime;
            SentHidden = Hidden;
            sentPosition = transform.position;
            sentRotation = transform.rotation;
        }

        public void Receive(Vector3 position, Quaternion rotation, bool hidden)
        {
            SeenAt = Time.unscaledTime;
            sentPosition = position;
            sentRotation = rotation;
            if (hidden == Hidden)
                return;
            if (hidden)
                Break(Vector3.zero);
            Hide(hidden);
            transform.SetPositionAndRotation(position, rotation);
        }

        private void Follow()
        {
            float blend = (transform.position - sentPosition).sqrMagnitude > 9f ? 1f : 1f - Mathf.Exp(-14f * Time.deltaTime);
            transform.SetPositionAndRotation(Vector3.Lerp(transform.position, sentPosition, blend), Quaternion.Slerp(transform.rotation, sentRotation, blend));
        }

        private void Hide(bool hide)
        {
            Hidden = hide;
            GetComponent<Renderer>().enabled = !hide;
            foreach (Collider part in GetComponents<Collider>())
                part.enabled = !hide;
        }

        private void Break(Vector3 push)
        {
            if (kind == Kind.Barrel)
                return;
            if (kind == Kind.Dummy)
            {
                ToyWorld.Play("break", transform.position, share: Guest ? null : SharedSounds.Toys);
                ToyWorld.Sparks(Center, Vector3.up * 0.4f, new Color(0.9f, 0.78f, 0.55f), 24, 4f, 0.06f, 0.9f);
                ToyWorld.Puff(Center, Vector3.zero, new Color(0.9f, 0.82f, 0.65f, 0.7f), 0.9f, 0.6f);
                return;
            }
            bool glass = kind == Kind.Bottle;
            ToyWorld.Play(glass ? "glass" : "break", transform.position, 0.8f, share: Guest ? null : SharedSounds.Toys);
            ToyWorld.Sparks(transform.position, push * 0.06f, glass ? new Color(0.4f, 0.8f, 0.5f) : new Color(0.7f, 0.48f, 0.27f), glass ? 14 : 26, 3.5f, glass ? 0.03f : 0.08f, 1.1f);
        }

        public void RemoveGuest(bool broke)
        {
            if (broke)
                Break(Vector3.zero);
            Remove();
        }

        public void Hit(ToyHit hit)
        {
            if (!broken)
                HitMarks.Hit(hit.point, hit.damage);
            if (Guest)
            {
                if (!Hidden)
                    ToyNet.Hit(Owner, true, Id, hit);
                return;
            }
            if (broken || Time.time < deadUntil)
                return;

            if (kind == Kind.Target)
            {
                Vector3 local = transform.InverseTransformPoint(hit.point);
                int points = hit.blast ? 2 : PointsFor(new Vector2(local.x, local.y).magnitude);
                Score += points;
                ToyWorld.Say(transform.position + Vector3.up * 0.55f, $"+{points}  ({Score})", points == 10 ? new Color(1f, 0.85f, 0.2f) : Color.white, 1.3f);
                ToyWorld.Play(points == 10 ? "clang" : "thud", transform.position);
                deadUntil = Time.time + 0.05f;
                return;
            }

            if (!body.isKinematic)
                body.AddForceAtPosition(hit.push, hit.point, ForceMode.VelocityChange);
            health -= hit.damage;

            if (kind == Kind.Dummy)
            {
                bool head = transform.InverseTransformPoint(hit.point).y > 0.82f && !hit.blast;
                if (head)
                    health -= hit.damage;
                int shown = Mathf.Max(1, Mathf.RoundToInt(hit.damage * (head ? 2f : 1f)));
                ToyWorld.Say(hit.point + Vector3.up * 0.15f, shown.ToString(), head ? new Color(1f, 0.35f, 0.25f) : Color.white, head ? 1.3f : 1f);
                ToyWorld.Sparks(hit.point, Vector3.zero, new Color(0.95f, 0.88f, 0.7f), 5, 2f, 0.03f);
                if (health > 0f)
                {
                    standUpAt = Time.time + 4f;
                    return;
                }
            }

            if (health > 0f)
                return;

            switch (kind)
            {
                case Kind.Barrel:
                    broken = true;
                    Vector3 middle = transform.position;
                    ToyWorld.Later(0.08f, () => ToyWorld.Explode(middle, 3.5f, 90f));
                    Remove();
                    break;
                case Kind.Dummy:
                    Break(hit.push);
                    health = 100f;
                    deadUntil = Time.time + 2f;
                    standUpAt = deadUntil;
                    Hide(true);
                    body.isKinematic = true;
                    break;
                default:
                    broken = true;
                    Break(hit.push);
                    Remove();
                    break;
            }
        }

        private void Update()
        {
            if (!ToyPlayer.Ready)
                return;

            if (Guest)
            {
                Follow();
                return;
            }

            if (transform.position.y < ToyPlayer.Head.y - 80f || (transform.position - ToyPlayer.Head).sqrMagnitude > 62500f)
            {
                Remove();
                return;
            }

            if (standUpAt <= 0f || Time.time < standUpAt)
                return;

            standUpAt = 0f;
            health = 100f;
            transform.SetPositionAndRotation(home, homeRotation);
            body.position = home;
            body.rotation = homeRotation;
            Hide(false);
            body.isKinematic = false;
            body.linearVelocity = body.angularVelocity = Vector3.zero;
        }

        private void Remove()
        {
            Forget();
            Destroy(gameObject);
        }

        private void Forget()
        {
            if (all.Remove(this))
                ToyNet.PropGone(Id, broken);
            ToyWorld.Targets.Remove(this);
        }

        private void OnDestroy() => Forget();
    }
}
