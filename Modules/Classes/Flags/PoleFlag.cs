/*
 * ii's Stupid Menu  Modules/Classes/Flags/PoleFlag.cs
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
using GorillaLocomotion.Climbing;
using iiMenu.Core;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Flags
{
    /// <summary>A flag on a pole. It starts at the foot of the pole and goes along up.</summary>
    public sealed class PoleFlag
    {
        public const float ClothHeight = 0.42f, PoleLength = 1.25f, Thick = 0.0145f;
        private const float AnimatedFrom = 40f, SeenFrom = 120f;

        private static readonly int sizeId = Shader.PropertyToID("_Size"), nearId = Shader.PropertyToID("_Near"), farId = Shader.PropertyToID("_Far"), waveId = Shader.PropertyToID("_Wave"), groundId = Shader.PropertyToID("_Ground");

        public readonly ushort id;
        public readonly Transform root;
        public FlagKind kind;
        public FlagState state;
        public bool left;
        public float size, length, since;
        /// <summary>Measured from the hand or the body while held or worn.</summary>
        public Vector3 offset, normal = Vector3.up, velocity, spin;
        public Quaternion turn = Quaternion.identity;
        public int bounces;
        /// <summary>Where it landed, while it may still be on its way there.</summary>
        public (Vector3 foot, Quaternion turn) resting;

        private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        private readonly Transform cloth, pole, top;
        private readonly MeshRenderer clothRenderer;
        private GameObject climb;
        private GorillaClimbable climbable;
        private Vector3 near, far, nearSpeed, farSpeed, lastTop, moving, goal;
        private Quaternion goalTurn;
        private float phase;
        private int version = -1;
        private bool gliding, fresh = true;

        public PoleFlag(ushort id, FlagKind kind, float size, float length)
        {
            this.id = id;
            this.kind = kind;
            root = new GameObject("iiMenu_Flag").transform;
            root.SetParent(ToyWorld.Root, false);
            pole = Part("Pole", FlagStore.PoleMesh, ToyKit.Solid).transform;
            top = Part("Top", FlagStore.TopMesh, ToyKit.Solid).transform;
            clothRenderer = Part("Cloth", FlagStore.ClothMesh, FlagStore.Cloth);
            cloth = clothRenderer.transform;
            Resize(size, length);
        }

        private MeshRenderer Part(string name, Mesh mesh, Material material)
        {
            GameObject part = new GameObject(name);
            part.transform.SetParent(root, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        public float High => ClothHeight * size;

        public void Resize(float size, float length)
        {
            this.size = size;
            this.length = length;
            pole.localScale = new Vector3(size, length, size);
            top.localPosition = Vector3.up * length;
            top.localScale = Vector3.one * size;
            cloth.localPosition = Vector3.up * (length - 0.02f * size);
            version = -1;
        }

        public void Show(FlagKind kind)
        {
            this.kind = kind;
            version = -1;
        }

        private void Paint()
        {
            version = FlagStore.Version;
            clothRenderer.sharedMaterial = FlagStore.Cloth;
            FlagStore.Paint(block, kind);
            float wide = High * kind.aspect, reach = (wide + High) * 2.4f;
            cloth.localScale = new Vector3(wide, High, High);
            // The shader moves the cloth around the pole, so this has to hold every way it can hang
            clothRenderer.localBounds = new Bounds(Vector3.zero, new Vector3(reach / wide, reach / High, reach / High));
            block.SetVector(sizeId, new Vector4(wide, High));
            clothRenderer.SetPropertyBlock(block);
        }

        public void Place(Vector3 foot, Quaternion rotation, bool glide = false)
        {
            gliding = glide && (foot - root.position).sqrMagnitude < 9f;
            goal = foot;
            goalTurn = rotation;
            if (!gliding)
                root.SetPositionAndRotation(foot, rotation);
        }

        /// <summary>Keeps the flag where it is, seen from the thing that carries it from now on.</summary>
        public void Attach(Vector3 position, Quaternion rotation)
        {
            gliding = false;
            offset = Quaternion.Inverse(rotation) * (root.position - position);
            turn = Quaternion.Inverse(rotation) * root.rotation;
        }

        public void Carry(Vector3 position, Quaternion rotation) => Place(position + rotation * offset, rotation * turn);

        /// <summary>For when nobody is there to carry it.</summary>
        public void Hide()
        {
            if (root.gameObject.activeSelf)
                root.gameObject.SetActive(false);
        }

        public float Away(Vector3 point) => FlagMotion.Distance(point, root.position, root.up, length);

        public void Update(float delta, float wind)
        {
            since += delta;
            if (gliding)
            {
                float step = 1f - Mathf.Exp(-14f * delta);
                root.SetPositionAndRotation(Vector3.Lerp(root.position, goal, step), Quaternion.Slerp(root.rotation, goalTurn, step));
                gliding = (root.position - goal).sqrMagnitude > 0.000001f || Quaternion.Angle(root.rotation, goalTurn) > 0.1f;
            }

            float away = Vector3.Distance(root.position, ToyPlayer.Camera.position);
            bool seen = away < SeenFrom * Mathf.Max(1f, size);
            if (root.gameObject.activeSelf != seen)
                root.gameObject.SetActive(seen);
            if (!seen)
                return;
            if (version != FlagStore.Version)
                Paint();
            if (!fresh && (away > AnimatedFrom * Mathf.Max(1f, size) || !clothRenderer.isVisible))
            {
                lastTop = cloth.position;
                return;
            }
            Wave(delta, wind);
        }

        public static Vector3 Wind(Vector3 position, float strength, float time)
        {
            float way = Mathf.PerlinNoise(time * 0.013f, 3.7f) * 720f;
            float gust = 0.55f + 0.9f * Mathf.PerlinNoise(time * 0.4f + position.x * 0.07f, position.z * 0.07f);
            return Quaternion.Euler(0f, way, 0f) * Vector3.forward * (strength * gust);
        }

        public void Wave(float delta, float wind) => Wave(delta, Wind(root.position, wind, Time.time));

        public void Wave(float delta, Vector3 wind)
        {
            delta = Mathf.Clamp(delta, 0.0001f, 0.04f);
            Vector3 up = root.up, place = cloth.position;
            if (fresh)
            {
                lastTop = place;
                near = far = root.right;
                fresh = false;
            }
            Vector3 speed = (place - lastTop) / delta;
            lastTop = place;
            moving = Vector3.Lerp(moving, speed.sqrMagnitude < 2500f ? speed : Vector3.zero, 1f - Mathf.Exp(-18f * delta));

            bool flat = state == FlagState.Lying;
            Vector3 air = Vector3.ProjectOnPlane(wind - moving, up), wayNear, wayFar;
            float blow = air.magnitude, lift = blow / (blow + 1.1f * Mathf.Sqrt(size)), height = 0.05f + 0.11f * lift;
            if (flat)
            {
                wayNear = wayFar = Vector3.Cross(normal, up).normalized;
                blow = Mathf.Min(blow, 2f);
                height = 0.02f;
            }
            else
            {
                Vector3 across = blow > 0.05f ? air / blow : Vector3.ProjectOnPlane(near, up).normalized;
                if (across == Vector3.zero)
                    across = root.right;
                // Cloth on an upright pole cannot fall straight down, it bunches up next to the pole instead
                float least = 0.38f * Mathf.Abs(up.y);
                wayNear = Vector3.Lerp(Vector3.down, across, Mathf.Max(least + 0.22f, lift + 0.12f)).normalized;
                wayFar = Vector3.Lerp(Vector3.down, across, Mathf.Max(least, lift - 0.06f)).normalized;
            }
            Spring(ref near, ref nearSpeed, wayNear, 110f, 15f, delta);
            Spring(ref far, ref farSpeed, wayFar, 42f, 6.5f, delta);
            // All three ripples repeat after 100 rounds
            phase = (phase + delta * (1.2f + blow * 2.1f) / Mathf.Sqrt(size)) % (Mathf.PI * 200f);

            block.SetVector(nearId, near);
            block.SetVector(farId, far);
            block.SetVector(waveId, new Vector4(height, phase, (4.2f + 2.2f * lift) * kind.aspect, 0f));
            bool ground = state >= FlagState.Planted;
            block.SetVector(groundId, ground ? new Vector4(normal.x, normal.y, normal.z, Vector3.Dot(normal, goal) - (flat ? Thick * size : 0f)) : new Vector4(0f, 1f, 0f, -100000f));
            clothRenderer.SetPropertyBlock(block);
        }

        private static void Spring(ref Vector3 value, ref Vector3 speed, Vector3 goal, float pull, float drag, float delta)
        {
            speed += ((goal - value) * pull - speed * drag) * delta;
            value = Vector3.ClampMagnitude(value + speed * delta, 1.15f);
        }

        #region Climbing

        /// <summary>Lets the game itself climb the pole, like a rope or a ladder.</summary>
        public void Climb(bool on)
        {
            if (!on)
            {
                if (climb != null)
                    LetGo();
                if (climb != null && climb.activeSelf)
                    climb.SetActive(false);
                return;
            }
            if (climb != null && climb.activeSelf)
                return;
            if (climb == null)
            {
                climb = new GameObject("Climb") { layer = LayerMask.NameToLayer("GorillaInteractable") };
                climb.transform.SetParent(root, false);
                CapsuleCollider shape = climb.AddComponent<CapsuleCollider>();
                shape.isTrigger = true;
                shape.radius = Mathf.Max(0.05f, Thick * size);
                shape.height = length;
                shape.center = Vector3.up * (length * 0.5f);
                climbable = climb.AddComponent<GorillaClimbable>();
                climbable.snapX = climbable.snapZ = true;
                climbable.maxDistanceSnap = 0.02f;
            }
            climb.SetActive(true);
        }

        private void LetGo()
        {
            if (climbable.isBeingClimbed && References.Player != null)
                References.Player.EndClimbing(References.Player.CurrentClimber, false);
        }

        #endregion

        public void Remove()
        {
            if (climb != null)
                LetGo();
            if (root != null)
                Object.Destroy(root.gameObject);
        }
    }
}
