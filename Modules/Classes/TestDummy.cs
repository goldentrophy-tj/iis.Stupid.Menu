/*
 * ii's Stupid Menu  Modules/Classes/TestDummy.cs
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
using iiMenu.Modules.Classes.Toys;
using iiMenu.Modules.Classes.Training;
using System.Collections.Generic;
using UnityEngine;

namespace iiMenu.Modules.Classes
{
    /// <summary>How a hit or a tag shows on a test dummy. Only this client ever sees it.</summary>
    public enum DummyRules { None, Tag, It, Ambush, Freeze, Hunt, Brawl }

    /// <summary>A gorilla on a stick that wobbles, falls over and can be aimed at like a player.</summary>
    public sealed class TestDummy : MonoBehaviour, IToyTarget
    {
        public const int MostEver = 10;
        private const string User = "TestDummy";
        private const float StickTop = 0.44f, HeadHeight = 1.02f, Reach = 0.09f;
        private const float Spring = 190f, Damping = 2.6f, LooseCenter = 0.45f;
        private const int Hunted = 3, Frozen = 3, FrozenInfected = 14, BrawlHit = 5, BrawlStunned = 6, BrawlOut = 7;

        public static int Limit = 5;
        public static bool TagsBack = true;

        private static readonly List<TestDummy> made = new List<TestDummy>();
        private static readonly List<TestDummy> standing = new List<TestDummy>();
        public static IReadOnlyList<TestDummy> Standing => standing;

        private static Material cloth, chest, wood;
        private static Shader gameShader, flat;
        private static Texture2D light;
        private static int sampledFrame = -1;
        private static readonly Vector3[] handAt = new Vector3[2], handSpeed = new Vector3[2];

        public VRRig Rig { get; private set; }
        public int Number { get; private set; }
        public bool Tagged { get; private set; }
        public int Lives { get; private set; } = 3;

        private Rigidbody body;
        private Transform stick, gorilla;
        private SkinnedMeshRenderer skin;
        private Mesh plain, detailed;
        private CapsuleCollider torso;
        private SphereCollider skull;
        private readonly bool[] touching = new bool[2];
        private Vector3 lean, leanSpeed, home;
        private float twist, twistSpeed, looseUntil, frozenUntil, stunnedUntil, taggedBackAt;
        private int shown = -1;
        private DummyRules rules;

        public Vector3 Center => torso.bounds.center;

        #region Spawning

        public static TestDummy Spawn(Vector3 position, Quaternion rotation)
        {
            while (standing.Count > 0 && standing.Count >= Limit)
                standing[0].Remove();

            ToyWorld.Use(User);
            ToyKit.Warm("thud");
            TestDummy dummy = made.Find(old => !standing.Contains(old));
            if (dummy == null)
                dummy = Make();

            dummy.home = position;
            dummy.shown = -1;
            dummy.Clear();
            dummy.Place(position, rotation);
            standing.Add(dummy);
            ToyWorld.Targets.Add(dummy);
            DummyRig.Prepare(dummy.Rig);
            dummy.gameObject.SetActive(true);
            dummy.Paint();
            ToyWorld.Play("thud", position, 0.4f);
            return dummy;
        }

        public static void SpawnAhead()
        {
            Vector3 spot = ToyProp.Ahead(0f, 1.6f, out Vector3 forward);
            Spawn(spot + Vector3.up * 0.02f, Quaternion.LookRotation(-forward));
        }

        public static void ClearAll(bool remove)
        {
            for (int i = standing.Count - 1; i >= 0; i--)
                if (remove)
                    standing[i].Remove();
                else
                    standing[i].Clear();
        }

        public static TestDummy Of(VRRig rig)
        {
            foreach (TestDummy dummy in standing)
                if (dummy.Rig == rig)
                    return dummy;
            return null;
        }

        /// <summary>Also finds a removed dummy, so a mod that still holds one never reaches the real game mode.</summary>
        public static TestDummy Numbered(int number) => number > 0 && number <= made.Count ? made[number - 1] : null;

        // Mods keep the rig they aimed at, so a dummy is put away and used again instead of being destroyed
        public void Remove()
        {
            if (!standing.Remove(this))
                return;
            DummyRig.Release(Rig);
            ToyWorld.Targets.Remove(this);
            gameObject.SetActive(false);
            if (standing.Count == 0)
                ToyWorld.Drop(User);
        }

        public void Clear()
        {
            Tagged = false;
            Lives = 3;
            frozenUntil = stunnedUntil = 0f;
        }

        private void Place(Vector3 position, Quaternion rotation)
        {
            transform.SetPositionAndRotation(position, rotation);
            body.position = position;
            body.rotation = rotation;
            body.linearVelocity = body.angularVelocity = lean = leanSpeed = Vector3.zero;
            twist = twistSpeed = looseUntil = 0f;
            touching[0] = touching[1] = true;
        }

        private static TestDummy Make()
        {
            if (cloth == null)
            {
                light = new Texture2D(1, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int i = 0; i < 32; i++)
                    light.SetPixel(0, i, Color.white * Mathf.Lerp(0.45f, 1f, i / 31f));
                light.Apply(false);
                flat = ToyPlayer.UnlitShader;
                cloth = Flat();
                chest = Flat();
                wood = Flat();
                gameShader = DummyRig.GameShader;
            }

            GameObject root = new GameObject("iiMenu_TestDummy") { layer = ToyPlayer.PropLayer };
            root.SetActive(false);
            DontDestroyOnLoad(root);

            TestDummy dummy = root.AddComponent<TestDummy>();
            dummy.Number = made.Count + 1;

            dummy.stick = Child("Stick", root.transform, Vector3.up * 0.06f);
            dummy.gorilla = Child("Gorilla", dummy.stick, Vector3.up * (StickTop - 0.06f));
            Color32 white = Color.white;
            Part("Base", root.transform, new ToyMesh().Tube(Vector3.zero, Vector3.up * 0.045f, 0.3f, 0.27f, white, 28)
                .Tube(Vector3.up * 0.045f, Vector3.up * 0.075f, 0.09f, 0.055f, white, 16));
            Part("Pole", dummy.stick, new ToyMesh().Tube(Vector3.zero, Vector3.up * (StickTop + 0.12f), 0.03f, 0.03f, white, 14));

            Transform rig = Child(DummyRig.Name, dummy.gorilla, Vector3.up * (HeadHeight - StickTop));
            dummy.Rig = DummyRig.Build(rig.gameObject, dummy.Number, cloth);
            dummy.skin = dummy.Rig.mainSkin;
            dummy.detailed = Faceless(dummy.skin.sharedMesh);
            dummy.plain = Shaded(dummy.detailed);
            dummy.skin.sharedMaterials = new[] { cloth, chest };

            // The game's own rigs keep their hitbox in a child, and slingshots look for this layer
            dummy.torso = Hitbox(rig, ToyPlayer.PropLayer, false);
            Hitbox(rig, DummyRig.SlingshotLayer, true);
            dummy.skull = Child("Head", rig, Vector3.up * 0.09f).gameObject.AddComponent<SphereCollider>();
            dummy.skull.gameObject.layer = ToyPlayer.PropLayer;
            dummy.skull.radius = 0.17f;

            BoxCollider foot = root.AddComponent<BoxCollider>();
            foot.center = Vector3.up * 0.03f;
            foot.size = new Vector3(0.5f, 0.06f, 0.5f);

            Rigidbody body = dummy.body = root.AddComponent<Rigidbody>();
            body.mass = 8f;
            body.linearDamping = 0.8f;
            body.angularDamping = 0.6f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.Continuous;
            body.centerOfMass = Vector3.up * 0.05f;
            body.inertiaTensor = new Vector3(2.4f, 1.2f, 2.4f);
            body.inertiaTensorRotation = Quaternion.identity;
            made.Add(dummy);
            return dummy;
        }

        private static void Part(string name, Transform parent, ToyMesh shape)
        {
            GameObject part = Child(name, parent, Vector3.zero).gameObject;
            part.AddComponent<MeshFilter>().sharedMesh = shape.Build();
            part.AddComponent<MeshRenderer>().sharedMaterial = wood;
        }

        private static Transform Child(string name, Transform parent, Vector3 position)
        {
            Transform child = new GameObject(name).transform;
            child.SetParent(parent, false);
            child.localPosition = position;
            return child;
        }

        private static CapsuleCollider Hitbox(Transform rig, int layer, bool trigger)
        {
            CapsuleCollider capsule = Child("Body", rig, Vector3.down * 0.3f).gameObject.AddComponent<CapsuleCollider>();
            capsule.gameObject.layer = layer;
            capsule.isTrigger = trigger;
            capsule.radius = trigger ? 0.2f : 0.17f;
            capsule.height = trigger ? 0.96f : 0.66f;
            capsule.center = trigger ? Vector3.up * 0.13f : Vector3.zero;
            return capsule;
        }

        private static Material Flat() =>
            new Material(flat) { color = Color.white, mainTexture = light };

        // The body, the chest with the ears, and the face are separate parts. This joins the face to the body
        private static Mesh Faceless(Mesh source)
        {
            Mesh mesh = Instantiate(source);
            List<int> skinned = new List<int>(source.GetTriangles(0));
            for (int part = 2; part < source.subMeshCount; part++)
                skinned.AddRange(source.GetTriangles(part));
            mesh.SetTriangles(skinned, 0);
            mesh.subMeshCount = 2;
            return mesh;
        }

        // One color with light baked in from the direction each part faces, so the shape still reads without a texture
        private static Mesh Shaded(Mesh source)
        {
            Mesh mesh = Instantiate(source);
            Vector3[] normals = mesh.normals;
            Vector2[] uv = new Vector2[normals.Length];
            Vector3 sun = new Vector3(0.35f, 0.8f, 0.5f).normalized;
            for (int i = 0; i < uv.Length; i++)
                uv[i] = new Vector2(0.5f, 0.5f + 0.5f * Vector3.Dot(normals[i], sun));
            mesh.uv = uv;
            return mesh;
        }

        /// <summary>Puts every bone at its rest pose with the arms held out, no matter how the copied gorilla was standing.</summary>
        public static void Pose(Transform rig, SkinnedMeshRenderer skin)
        {
            Transform[] bones = skin.bones;
            Matrix4x4[] rest = skin.sharedMesh.bindposes;
            Matrix4x4 toWorld = rig.localToWorldMatrix * Matrix4x4.Translate(new Vector3(0f, -0.167f, 0f));
            int[] order = new int[bones.Length], depth = new int[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                order[i] = i;
                for (Transform up = bones[i]; up != rig && up != null; up = up.parent)
                    depth[i]++;
            }
            System.Array.Sort(depth, order);

            foreach (int i in order)
            {
                // Every bone has a holder that the game turns, and the bone sits at its center
                Matrix4x4 at = toWorld * rest[i].inverse;
                bones[i].parent.SetPositionAndRotation(at.GetColumn(3), at.rotation);
                bones[i].localPosition = Vector3.zero;
                bones[i].localRotation = Quaternion.identity;
            }

            foreach (string side in new[] { ".L_new", ".R_new" })
            {
                Transform upper = Holder(bones, "upper_arm" + side), lower = Holder(bones, "forearm" + side), hand = Holder(bones, "hand" + side);
                float turn = side == ".L_new" ? -1f : 1f;
                Vector3 at = lower.InverseTransformPoint(hand.position);
                Quaternion facing = Quaternion.Inverse(lower.rotation) * hand.rotation;
                upper.rotation = Quaternion.AngleAxis(58f * turn, rig.forward) * upper.rotation;
                lower.rotation = Quaternion.AngleAxis(12f * turn, rig.forward) * lower.rotation;
                // The hands hang on the rig itself and not on the arms
                hand.SetPositionAndRotation(lower.TransformPoint(at), lower.rotation * facing);
            }
        }

        private static Transform Holder(Transform[] bones, string name) => System.Array.Find(bones, bone => bone.name == name).parent;

        #endregion

        #region Hits

        public void Hit(ToyHit hit)
        {
            Knock(hit.point, hit.push);
            ToyWorld.Sparks(hit.point, hit.push * 0.1f, wood.color, 5, 2f, 0.03f);
            HitMarks.Hit(hit.point, hit.damage, true);
            if (hit.damage > 0f)
                Shot();
        }

        public void Knock(Vector3 point, Vector3 push)
        {
            Vector3 flat = Vector3.ProjectOnPlane(push, Vector3.up);
            float strength = flat.magnitude;
            Vector3 way = strength > 0.01f ? flat / strength : Vector3.zero;
            float height = Mathf.Clamp(transform.InverseTransformPoint(point).y / HeadHeight, 0.35f, 1.15f);

            leanSpeed = Vector3.ClampMagnitude(leanSpeed + transform.InverseTransformDirection(flat) * (4f * height), 10f);
            twistSpeed = Mathf.Clamp(twistSpeed + Vector3.Cross(point - Center, flat).y * 14f, -9f, 9f);

            float shove = Mathf.Min(Mathf.Max(0f, strength - 1.2f) * 0.8f, 9f);
            body.linearVelocity += way * shove + Vector3.up * (shove * 0.15f + Mathf.Clamp(push.y, 0f, 8f) * 0.5f);
            if (strength < 3f)
                return;
            // It turns around a point halfway up, so the foot would kick forward if that point did not move along
            float topple = Mathf.Min(strength * 1.6f, 7f);
            looseUntil = Time.time + 2.2f;
            body.angularVelocity += Vector3.Cross(Vector3.up, way) * topple;
            body.linearVelocity += way * (topple * LooseCenter);
        }

        /// <summary>A small wobble when a mod did something to it that only a real player could receive.</summary>
        private void Nudge()
        {
            if (leanSpeed.sqrMagnitude < 0.5f && lean.sqrMagnitude < 0.004f)
                Knock(Center + Vector3.up * 0.3f, -transform.forward * 0.6f);
        }

        private static void SampleHands()
        {
            if (sampledFrame == Time.frameCount)
                return;
            bool fresh = sampledFrame == Time.frameCount - 1;
            sampledFrame = Time.frameCount;
            for (int i = 0; i < 2; i++)
            {
                ToyPlayer.Hand(i == 0, out Vector3 at, out _);
                Vector3 speed = fresh && Time.deltaTime > 0f ? Vector3.ClampMagnitude((at - handAt[i]) / Time.deltaTime, 15f) : Vector3.zero;
                handSpeed[i] = Vector3.Lerp(handSpeed[i], speed, 0.6f);
                handAt[i] = at;
            }
        }

        private void Touch(int hand)
        {
            Vector3 at = handAt[hand];
            Vector3 point = torso.ClosestPoint(at), other = skull.ClosestPoint(at);
            if ((other - at).sqrMagnitude < (point - at).sqrMagnitude)
                point = other;

            float gap = (point - at).magnitude, reach = Reach * ToyPlayer.Scale;
            bool touch = gap < (touching[hand] ? reach * 1.7f : reach);
            if (touch && !touching[hand])
            {
                float speed = handSpeed[hand].magnitude;
                Knock(point, handSpeed[hand] * (0.55f * DummyRig.HandStrength));
                ToyPlayer.Vibrate(hand == 0, Mathf.Clamp(speed * 0.3f, 0.3f, 2f), 0.06f);
                ToyWorld.Play("thud", point, Mathf.Clamp01(0.15f + speed * 0.12f), Mathf.Lerp(1.5f, 0.9f, speed / 6f));
                TouchedByHand(hand == 0);
            }
            touching[hand] = touch;
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (collision.rigidbody != null)
                Knock(collision.GetContact(0).point, collision.relativeVelocity * 0.3f);
        }

        private void OnTriggerEnter(Collider other)
        {
            Rigidbody thrown = other.attachedRigidbody;
            if (thrown == null || thrown.isKinematic || thrown.linearVelocity.sqrMagnitude < 1f)
                return;
            Vector3 point = torso.ClosestPoint(thrown.position);
            Knock(point, thrown.linearVelocity * 0.12f);
            ToyWorld.Play("thud", point, 0.5f, 1.3f);
            Shot();
        }

        #endregion

        #region Game modes

        private int Look => rules switch
        {
            DummyRules.Tag => Tagged ? 2 : 0,
            DummyRules.It => Tagged ? 1 : 0,
            DummyRules.Ambush => Tagged ? 13 : 0,
            DummyRules.Freeze => !Tagged ? 0 : Time.time < frozenUntil ? Frozen : FrozenInfected,
            DummyRules.Hunt => Tagged ? Hunted : 0,
            DummyRules.Brawl => Lives <= 0 ? BrawlOut : Time.time < stunnedUntil - 2f ? BrawlHit : Time.time < stunnedUntil ? BrawlStunned : 0,
            _ => 0
        };

        public void Tag()
        {
            if (rules == DummyRules.Brawl)
                Shot();
            if (rules == DummyRules.None || rules == DummyRules.Brawl || Tagged || !gameObject.activeSelf)
                return;
            Tagged = true;
            frozenUntil = Time.time + DummyRig.FreezeSeconds;
            DummyRig.TagSound();
            HitMarks.Tagged(Rig.creator.ActorNumber);
            Tell("Tagged");
        }

        public void SetLives(int lives)
        {
            Lives = Mathf.Clamp(lives, 0, 3);
            stunnedUntil = 0f;
        }

        private void Shot()
        {
            if (rules != DummyRules.Brawl || !gameObject.activeSelf || Lives <= 0 || Time.time < stunnedUntil)
                return;
            Lives--;
            stunnedUntil = Time.time + 3f;
            Tell(Lives > 0 ? Lives + " left" : "Out");
        }

        private void TouchedByHand(bool left)
        {
            if (rules == DummyRules.Hunt || !Tagged && DummyRig.LocalTagged)
            {
                Tag();
                return;
            }
            if (!Tagged || DummyRig.LocalTagged)
                return;
            if (rules == DummyRules.Freeze && Time.time < frozenUntil)
            {
                Clear();
                Tell("Unfrozen");
            }
            else if (TagsBack && Time.time > taggedBackAt + 1f)
            {
                taggedBackAt = Time.time;
                DummyRig.TagSound();
                ToyPlayer.Vibrate(left, 2f, 0.2f);
                Tell("Tagged you");
            }
        }

        private void Tell(string text) => ToyWorld.Say(skull.bounds.center + Vector3.up * 0.3f, text, Color.white, 1.2f);

        #endregion

        private void Update()
        {
            DummyRules now = DummyRig.Rules;
            if (now != rules)
            {
                Clear();
                rules = now;
            }

            if (DummyRig.TakeReached(Number))
                Nudge();

            SampleHands();
            Touch(0);
            Touch(1);
            Swing(Mathf.Min(Time.deltaTime, 0.1f));

            Rig.transform.SetLocalPositionAndRotation(Vector3.up * (HeadHeight - StickTop), Quaternion.identity);
            if (transform.position.y < home.y - 30f)
                Place(home, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
        }

        // Mods paint rigs in Update, so this has the last word
        private void LateUpdate() => Paint();

        private void Swing(float time)
        {
            if (lean.sqrMagnitude < 0.00001f && leanSpeed.sqrMagnitude < 0.0001f && Mathf.Abs(twist) < 0.002f && Mathf.Abs(twistSpeed) < 0.01f)
                return;

            int steps = Mathf.CeilToInt(time / 0.007f);
            float step = time / Mathf.Max(1, steps);
            for (int i = 0; i < steps; i++)
            {
                leanSpeed += (-Spring * lean - Damping * leanSpeed) * step;
                lean += leanSpeed * step;
                twistSpeed += (-Spring * 0.7f * twist - Damping * twistSpeed) * step;
                twist += twistSpeed * step;
            }

            Vector3 axis = new Vector3(lean.z, 0f, -lean.x);
            float angle = lean.magnitude * Mathf.Rad2Deg;
            stick.localRotation = Quaternion.AngleAxis(angle * 0.55f, axis);
            gorilla.localRotation = Quaternion.AngleAxis(angle * 0.45f, axis) * Quaternion.Euler(0f, twist * Mathf.Rad2Deg, 0f);
        }

        private void FixedUpdate()
        {
            bool loose = Time.time < looseUntil;
            float center = loose ? LooseCenter : 0.05f;
            if (body.centerOfMass.y != center)
                body.centerOfMass = Vector3.up * center;
            if (loose)
                return;

            Vector3 axis = Vector3.Cross(transform.up, Vector3.up);
            float angle = Mathf.Atan2(axis.magnitude, transform.up.y);
            if (angle < 0.01f)
                return;
            axis = axis.sqrMagnitude > 0.0001f ? axis.normalized : transform.right;
            Vector3 spin = Vector3.ProjectOnPlane(body.angularVelocity, Vector3.up);
            body.AddTorque(axis * (angle * 55f) - spin * 11f, ForceMode.Acceleration);
        }

        private void Paint()
        {
            cloth.color = ToyPlayer.PanelColor;
            chest.color = ToyPlayer.ButtonColor(true);
            wood.color = ToyPlayer.ButtonColor(false);
            Rig.playerColor = cloth.color;

            int look = Look;
            if (look != shown)
            {
                shown = look;
                Material[] looks = Rig.materialsToChangeTo;
                skin.sharedMesh = look == 0 ? plain : detailed;
                skin.sharedMaterial = look < looks.Length ? looks[look] : cloth;
                Rig.setMatIndex = look;
            }

            if (look != 0)
                return;
            // Chams leave their own copy of the material behind, with the game's shader on it
            Material worn = skin.sharedMaterial;
            if (worn.shader == gameShader)
                worn.shader = flat;
            if (worn.shader == flat)
                worn.color = cloth.color;
        }
    }
}
