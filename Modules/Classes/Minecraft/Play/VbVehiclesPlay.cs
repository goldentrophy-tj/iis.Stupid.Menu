/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Play/VbVehiclesPlay.cs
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

using iiMenu.Modules.Classes.Minecraft.Blocks;
using iiMenu.Modules.Classes.Minecraft.Mobs;
using iiMenu.Modules.Classes.Toys;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Core;
using Photon.Pun;
using Photon.Realtime;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes.Minecraft.Play
{
    public static partial class VbMobModels
    {
        // Measured in Java Edition's model, which is upside down with its front at the left: a point x, y, z of it is at -x, 6 - y, -z here
        private static VbMobLook cart;
        private static readonly VbMobLook[] boats = new VbMobLook[7];
        private static readonly string[] woods = { "oak", "birch", "spruce", "jungle", "acacia", "dark_oak", "cherry" };
        private static readonly Color32[] tones = { new Color32(162, 130, 78, 255), new Color32(192, 175, 121, 255), new Color32(114, 84, 48, 255), new Color32(160, 115, 80, 255), new Color32(168, 90, 50, 255), new Color32(66, 43, 20, 255), new Color32(226, 178, 172, 255) };

        private static void Plank(Shape m, int u, int v, Vector3 corner, Vector3 size, Vector3 at, Vector3 turn) =>
            m.Box(u, v, new Vector3(0f, 6f, 0f) - at - Quaternion.Euler(turn) * (corner + size * 0.5f) - size * 0.5f, size, turn: turn);

        private static void BuildCart(Shape m)
        {
            m.Bone("cart", 0f, 0f, 0f);
            Plank(m, 0, 10, new Vector3(-10f, -8f, -1f), new Vector3(20f, 16f, 2f), new Vector3(0f, 4f, 0f), new Vector3(90f, 0f, 0f));
            Vector3 corner = new Vector3(-8f, -9f, -1f), size = new Vector3(16f, 8f, 2f);
            Plank(m, 0, 0, corner, size, new Vector3(-9f, 4f, 0f), new Vector3(0f, 270f, 0f));
            Plank(m, 0, 0, corner, size, new Vector3(9f, 4f, 0f), new Vector3(0f, 90f, 0f));
            Plank(m, 0, 0, corner, size, new Vector3(0f, 4f, -7f), new Vector3(0f, 180f, 0f));
            Plank(m, 0, 0, corner, size, new Vector3(0f, 4f, 7f), Vector3.zero);
        }

        private static void BuildBoat(Shape m)
        {
            m.Bone("boat", 0f, 0f, 0f);
            Plank(m, 0, 0, new Vector3(-14f, -9f, -3f), new Vector3(28f, 16f, 3f), new Vector3(0f, 3f, 1f), new Vector3(90f, 0f, 0f));
            Plank(m, 0, 19, new Vector3(-13f, -7f, -1f), new Vector3(18f, 6f, 2f), new Vector3(-15f, 4f, 4f), new Vector3(0f, 270f, 0f));
            Plank(m, 0, 27, new Vector3(-8f, -7f, -1f), new Vector3(16f, 6f, 2f), new Vector3(15f, 4f, 0f), new Vector3(0f, 90f, 0f));
            Plank(m, 0, 35, new Vector3(-14f, -7f, -1f), new Vector3(28f, 6f, 2f), new Vector3(0f, 4f, -9f), new Vector3(0f, 180f, 0f));
            Plank(m, 0, 43, new Vector3(-14f, -7f, -1f), new Vector3(28f, 6f, 2f), new Vector3(0f, 4f, 9f), Vector3.zero);
            for (int side = 0; side < 2; side++)
            {
                Vector3 at = new Vector3(3f, -5f, side == 0 ? 9f : -9f);
                m.Bone(side == 0 ? "left oar" : "right oar", -at.x, 6f - at.y, -at.z, 0);
                Plank(m, 62, side * 20, new Vector3(-1f, 0f, -5f), new Vector3(2f, 2f, 18f), at, Vector3.zero);
                Plank(m, 62, side * 20, new Vector3(side == 0 ? -1.001f : 0.001f, -3f, 8f), new Vector3(1f, 6f, 7f), at, Vector3.zero);
            }
        }

        /// <summary>A minecart or a boat on bones of its own.</summary>
        internal static Transform[] MakeVehicle(VbRideKind kind, out SkinnedMeshRenderer skin)
        {
            int wood = (int)kind - (int)VbRideKind.OakBoat;
            VbMobLook look = wood < 0
                ? cart ??= new VbMobLook { build = BuildCart, skin = "minecart", wide = 64, tall = 32, plain = new Color32(120, 124, 130, 255) }
                : boats[wood] ??= new VbMobLook { build = BuildBoat, skin = "boat_" + woods[wood], wide = 128, tall = 64, plain = tones[wood] };
            if (holder == null)
                Give(Take(VbMobKind.Arrow));
            Shape shape = ShapeOf(look, VbMobKind.Arrow);
            GameObject made = new GameObject(kind.ToString());
            made.transform.SetParent(holder, false);
            Transform[] bones = new Transform[shape.joints.Count];
            for (int i = 0; i < bones.Length; i++)
            {
                (Vector3 at, int parent, string name) = shape.joints[i];
                bones[i] = new GameObject(name).transform;
                bones[i].SetParent(parent < 0 ? made.transform : bones[parent], false);
                bones[i].localPosition = parent < 0 ? at : at - shape.joints[parent].at;
            }
            skin = Skin(made, shape, bones);
            return bones;
        }
    }

    /// <summary>What you see and hear of minecarts and boats, and riding them.</summary>
    public static class VbVehiclesPlay
    {
        private const float SeatHigh = 0.6f, Lost = 1.5f, HitEvery = 0.2f, Hop = 2.5f;

        private sealed class Model
        {
            public Transform root;
            public Transform[] bones;
            public SkinnedMeshRenderer skin;
            public GameObject cargo, mask;
            public Vector3 at, way;
            public Quaternion facing = Quaternion.identity;
            public float harm, shakeAt = -9f, shaken, ahead, rigAt, litAt;
            public readonly float[] rowed = new float[2];
            public bool fresh = true, lit, white;
            public VRRig rig;
        }

        private static readonly Dictionary<VbVehicle, Model> models = new Dictionary<VbVehicle, Model>();
        private static readonly List<VbVehicle> old = new List<VbVehicle>();
        private static readonly AudioSource[] wheels = new AudioSource[3];
        private static readonly Vector3[] hands = new Vector3[2];
        private static Transform root;
        private static Material maskPaint;
        private static Mesh maskMesh;
        private static double clock;
        private static VbVehicle riding;
        private static Vector3 offset, seat, aimFrom, aimWay;
        private static Vector2 steered;
        private static int leftId;
        private static float leftUntil, yaw, steerAt, nextHit;
        private static bool busy, hadSpace;

        public static bool Riding => riding != null;

        #region On and off
        public static void Enable()
        {
            root = new GameObject("iiMenu_VbVehicles").transform;
            root.SetParent(ToyWorld.Root, false);
            VbVehicles.Floor = VbMobs.Floor;
            VbVehicles.Wall = Wall;
            VbVehicles.Near = Near;
            VbVehicles.Launch = Launch;
        }

        public static void Disable()
        {
            if (riding != null)
                GetOff();
            Free();
            VbVehicles.Reset();
            foreach (Model model in models.Values)
                if (model.root != null)
                    Object.Destroy(model.root.gameObject);
            models.Clear();
            if (maskPaint != null)
                Object.Destroy(maskPaint);
            if (maskMesh != null)
                Object.Destroy(maskMesh);
            if (root != null)
                Object.Destroy(root.gameObject);
            root = null;
            leftId = 0;
        }

        private static bool Wall(Vector3 from, Vector3 to, float half)
        {
            Vector3 way = to - from;
            float far = way.magnitude;
            way /= far;
            return VbMobs.Full(VbWorld.CellAt(to + way * half + Vector3.up * 0.16f)) || VbMobs.Map(from + Vector3.up * 0.25f, way, far + half, 0.1f, out _, out Vector3 normal) && Mathf.Abs(normal.y) < 0.7f;
        }

        private static bool Near(int actor, Vector3 at)
        {
            bool near = actor == VbWorld.Me() && VbPlayer.Alive && (ToyPlayer.Head - at).sqrMagnitude < 16f;
            VbNet.Rigs((who, _, head, __) => near |= who == actor && (head - at).sqrMagnitude < 16f);
            return near;
        }
        #endregion

        public static void Update()
        {
            if (root == null || !ToyPlayer.Ready)
                return;
            if (!VbWorld.Hosting)
                VbVehicles.Tidy(Time.unscaledTime);
            // A steady clock a bit behind the newest places, so uneven packets do not shake you
            float off = (float)(VbVehicles.Stamp - (VbWorld.Hosting ? 1.0 : 2.5) - clock);
            clock += Mathf.Abs(off) > 6f ? off : Time.deltaTime * 10f * (1f + Mathf.Clamp(off * 0.05f, -0.15f, 0.15f));

            foreach (VbVehicle one in VbVehicles.All)
                Draw(one, Time.deltaTime);
            old.Clear();
            // Everything that is there was just drawn, so more models than that means some are gone
            if (models.Count > VbVehicles.All.Count)
                old.AddRange(models.Keys.Where(one => !VbVehicles.All.Contains(one)));
            foreach (VbVehicle one in old)
            {
                if (models[one].root != null)
                    Object.Destroy(models[one].root.gameObject);
                models.Remove(one);
            }
            Ride(Time.deltaTime);
            Hear();
        }

        #region Riding
        private static Vector3 SeatOf(VbVehicle one, Model model)
        {
            int place = one.SeatOf(VbWorld.Me());
            float ahead = one.riders.Length < 2 || one.riders[1] < 0 ? 0f : place == 0 ? 0.2f : -0.6f;
            return model.at + (SeatHigh * ToyPlayer.Scale * Vector3.up + model.facing * Vector3.forward * (ahead * VbWorld.Cell));
        }

        private static Transform Body => References.Player.transform;

        private static void Ride(float delta)
        {
            VbVehicle mine = VbVehicles.RiddenBy(VbWorld.Me());
            if (mine != null && mine.id == leftId && Time.time < leftUntil)
                mine = null;
            if (mine != riding)
            {
                Free();
                if (mine != null)
                    SitDown(mine);
            }
            if (riding == null)
                return;
            Model model = models[riding];
            Vector3 before = seat;
            seat = SeatOf(riding, model);
            if (!VbPlayer.Alive || Jumped(delta))
            {
                GetOff();
                return;
            }
            // Turning yourself goes around your head, so the play space moves under it
            float turned = Mathf.DeltaAngle(yaw, Body.eulerAngles.y);
            if (Mathf.Abs(turned) > 0.05f)
            {
                yaw = Body.eulerAngles.y;
                Vector3 head = ToyPlayer.Head - Body.position;
                offset += Quaternion.Euler(0f, -turned, 0f) * head - head;
            }
            Vector3 miss = seat + offset - Body.position;
            if (miss.sqrMagnitude > Lost * Lost || (seat - before).sqrMagnitude > Lost * Lost)
            {
                GetOff();
                return;
            }
            References.Player.disableMovement = true;
            References.Rigidbody.linearVelocity = (seat - before) / Mathf.Max(delta, 0.001f) + miss * 10f;
            Steer();
        }

        private static void SitDown(VbVehicle one)
        {
            if (!models.TryGetValue(one, out Model model))
                return;
            riding = one;
            seat = SeatOf(one, model);
            Vector3 head = ToyPlayer.Head;
            References.Player.TeleportTo(Body.position + seat - head, Body.rotation);
            offset = Body.position - seat;
            yaw = Body.eulerAngles.y;
            References.Player.SetGravityOverride(root, _ => { });
            steered = default;
            hadSpace = true;
            ToyPlayer.Vibrate(false, 0.5f, 0.06f);
        }

        /// <summary>Gives you your body back.</summary>
        private static void Free()
        {
            if (riding == null)
                return;
            riding = null;
            if (References.Player == null)
                return;
            References.Player.UnsetGravityOverride(root);
            References.Player.disableMovement = false;
        }

        private static void GetOff()
        {
            VbVehicle one = riding;
            Free();
            leftId = one.id;
            leftUntil = Time.time + 2f;
            VbWorld.Do(new VbAction { kind = VbAct.Vehicle, value = (int)VbRideAct.Out, id = one.id });
            if (ToyPlayer.Ready && VbPlayer.Alive)
                References.Rigidbody.linearVelocity = Vector3.ClampMagnitude(models.TryGetValue(one, out Model model) ? model.way : Vector3.zero, 5f) + Vector3.up * Hop;
        }

        /// <summary>Space, or both hands down fast like for a jump off the ground.</summary>
        private static bool Jumped(float delta)
        {
            bool space = !VbPlayer.Vr && !Casting.Typing && Keyboard.current?.spaceKey.isPressed == true, now = space && !hadSpace, down = VbPlayer.Vr;
            hadSpace = space;
            for (int i = 0; i < 2; i++)
            {
                ToyPlayer.Hand(i == 0, out Vector3 hand, out _);
                hand -= ToyPlayer.Head;
                down &= hands[i] != default && (hand.y - hands[i].y) / Mathf.Max(delta, 0.005f) < -3f * ToyPlayer.Scale;
                hands[i] = hand;
            }
            return now || down;
        }

        private static void Steer()
        {
            Vector2 stick = ToyPlayer.Stick(true);
            if (!VbPlayer.Vr && !Casting.Typing && Keyboard.current is Keyboard keys)
                stick += new Vector2((keys.dKey.isPressed ? 1f : 0f) - (keys.aKey.isPressed ? 1f : 0f), (keys.wKey.isPressed ? 1f : 0f) - (keys.sKey.isPressed ? 1f : 0f));
            if (riding.SeatOf(VbWorld.Me()) != 0)
                return;
            if (Mathf.Abs(stick.x) < 0.15f)
                stick.x = 0f;
            if (Mathf.Abs(stick.y) < 0.15f)
                stick.y = 0f;
            if (!riding.Boat)
            {
                Vector3 way = Quaternion.Euler(0f, ToyPlayer.Camera.eulerAngles.y, 0f) * new Vector3(stick.x, 0f, stick.y);
                stick = new Vector2(way.x, way.z);
            }
            bool same = (stick - steered).sqrMagnitude < 0.01f && stick == default == (steered == default);
            if (Time.time < steerAt + (same ? stick == default ? float.MaxValue : 0.5f : 0.1f))
                return;
            steerAt = Time.time;
            steered = stick;
            VbWorld.Do(new VbAction { kind = VbAct.Vehicle, value = (int)VbRideAct.Steer, id = riding.id, point = new Vector3(stick.x, 0f, stick.y) });
        }
        #endregion

        #region Your hands
        internal static VbVehicle Aimed(Vector3 from, Vector3 way, float far)
        {
            VbVehicle one = VbVehicles.Aim(from, way, Mathf.Min(far, VbPlayer.MobReach * Mathf.Max(1f, ToyPlayer.Scale)), out _);
            return one == riding ? null : one;
        }

        private static bool Burns(VbVehicle one) => one.kind == VbRideKind.FurnaceCart && VbBag.HeldItem?.id == VbData.Ember;

        /// <summary>What the right grip would do, or null when that is not about a vehicle.</summary>
        public static string Hint(Vector3 from, Vector3 way, float far) =>
            riding != null ? "Get out" : !(Aimed(from, way, far) is VbVehicle one) ? null : one.kind == VbRideKind.ChestCart ? "Open" : Burns(one) ? "Add coal" : one.riders.Contains(-1) ? "Ride" : null;

        /// <summary>The right grip gets in and out. True while it is pressed for that.</summary>
        public static bool Grip(bool grip, bool pressed, Vector3 from, Vector3 way, float far)
        {
            aimFrom = from;
            aimWay = way;
            if (!grip)
                busy = false;
            else if (pressed)
                busy = Use(Aimed(from, way, far));
            return busy;
        }

        private static bool Use(VbVehicle one)
        {
            if (riding != null)
            {
                GetOff();
                return true;
            }
            if (one == null)
                return false;
            if (one.kind == VbRideKind.ChestCart)
                VbHud.OpenBox(one.Box);
            else if (Burns(one))
                VbWorld.Do(new VbAction { kind = VbAct.Vehicle, value = (int)VbRideAct.Fuel, id = one.id, stack = VbPlayer.IsCreative ? default : VbBag.TakeHeld(), push = one.Position - ToyPlayer.Head });
            else if (one.riders.Contains(-1))
            {
                leftId = 0;
                VbWorld.Do(new VbAction { kind = VbAct.Vehicle, value = (int)VbRideAct.In, id = one.id });
            }
            else
                return false;
            return true;
        }

        /// <summary>Hits the vehicle on this line. True when there is one.</summary>
        public static bool Hit(Vector3 from, Vector3 way, float far)
        {
            VbVehicle one = Aimed(from, way, far);
            if (one == null)
                return false;
            if (Time.time < nextHit)
                return true;
            nextHit = Time.time + HitEvery;
            VbItem held = VbBag.HeldItem;
            VbSounds.Play("swing", one.Position, 0.5f);
            ToyPlayer.Vibrate(false, 1f, 0.06f);
            VbWorld.Do(new VbAction { kind = VbAct.Vehicle, value = (ushort)((int)VbRideAct.Hit | (held?.id ?? 0) << 3), id = one.id, amount = held?.damage ?? 1f });
            return true;
        }

        /// <summary>Puts a boat on the first water or ground you point at.</summary>
        private static bool Launch(ushort id)
        {
            float reach = VbPlayer.Reach * Mathf.Max(1f, ToyPlayer.Scale);
            Vector3Int? cell = null;
            if (Physics.Raycast(aimFrom, aimWay, out RaycastHit hit, reach, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
            {
                reach = hit.distance;
                cell = VbWorld.CellAt(hit.point + hit.normal * 0.05f);
            }
            for (float far = 0f; far < reach; far += 0.05f)
                if (VbWorld.Block(VbWorld.Get(VbWorld.CellAt(aimFrom + aimWay * far))) == VbData.Water)
                {
                    cell = VbWorld.CellAt(aimFrom + aimWay * far);
                    break;
                }
            if (!cell.HasValue || VbVehicles.All.Count >= VbVehicles.Most)
                return false;
            int turn = Mathf.RoundToInt(ToyPlayer.Camera.eulerAngles.y / 90f) & 3;
            VbWorld.Do(new VbAction { kind = VbAct.Apply, cell = cell.Value, value = id, stack = VbPlayer.IsCreative ? default : VbBag.TakeHeld(), id = turn == 0 ? 4 : turn == 1 ? 0 : turn == 2 ? 5 : 1, point = VbWorld.Middle(cell.Value) });
            return true;
        }
        #endregion

        #region What you see
        private static Model Make(VbVehicle one)
        {
            Model model = new Model { harm = one.Harm, lit = one.lit, litAt = Time.time };
            model.bones = VbMobModels.MakeVehicle(one.kind, out model.skin);
            model.root = model.skin.transform;
            ushort inside = one.kind == VbRideKind.ChestCart ? VbData.Crate : one.kind == VbRideKind.TntCart ? VbData.BlastKeg : one.kind == VbRideKind.FurnaceCart ? VbData.Kiln : (ushort)0;
            if (inside != 0)
            {
                model.cargo = VbMesh.ItemModel(inside, model.root);
                model.cargo.transform.localPosition = new Vector3(0f, (inside == VbData.Crate ? 0.75f : 0.656f) * VbWorld.Cell, 0f);
                model.cargo.transform.localScale = Vector3.one * 0.75f;
            }
            if (one.Boat)
                model.mask = Mask(model.root);
            return model;
        }

        /// <summary>A lid that nobody sees, so the water behind it is not drawn inside of the boat.</summary>
        private static GameObject Mask(Transform on)
        {
            if (maskMesh == null)
            {
                const float x = 14f / 16f * VbWorld.Cell, y = 8.5f / 16f * VbWorld.Cell, z = 8f / 16f * VbWorld.Cell;
                maskMesh = new Mesh { name = "iiMenu_VbBoatMask", vertices = new[] { new Vector3(-x, y, -z), new Vector3(-x, y, z), new Vector3(x, y, z), new Vector3(x, y, -z) }, triangles = new[] { 0, 1, 2, 0, 2, 3 } };
                maskPaint = new Material(ToyPlayer.UnlitShader) { name = "iiMenu_VbBoatMask", renderQueue = 2990 };
                maskPaint.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.Zero);
                maskPaint.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                maskPaint.SetFloat("_ZWrite", 1f);
                maskPaint.SetFloat("_Cull", 0f);
            }
            GameObject mask = new GameObject("lid");
            mask.transform.SetParent(on, false);
            mask.AddComponent<MeshFilter>().sharedMesh = maskMesh;
            MeshRenderer renderer = mask.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = maskPaint;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return mask;
        }

        private static void Draw(VbVehicle one, float delta)
        {
            if (!models.TryGetValue(one, out Model model) || model.root == null)
                models[one] = model = Make(one);
            one.Look(clock, out Vector3 at, out float facing);
            one.Look(clock - 1.0, out Vector3 back, out _);
            Vector3 way = (at - back) * 10f;
            at += Keep(one, model, at, way, delta);
            Quaternion turn = Quaternion.Euler(0f, facing, 0f);
            if (!one.Boat)
                turn = OnRails(ref at, turn, model);
            model.facing = model.fresh ? turn : Quaternion.Slerp(model.facing, turn, 1f - Mathf.Exp(-18f * delta));
            model.fresh = false;
            model.at = at;
            model.way = way;

            if (one.Harm > model.harm + 0.5f)
            {
                model.shakeAt = Time.time;
                model.shaken = -model.shaken >= 0f ? 1f : -1f;
            }
            model.harm = one.Harm;
            float left = Mathf.Max(0f, 10f - (Time.time - model.shakeAt) * 20f), tilt = Mathf.Sin(left) * left * Mathf.Max(one.Harm, 10f) / 10f * model.shaken;
            model.root.SetPositionAndRotation(at, model.facing * (one.Boat ? Quaternion.Euler(tilt, 90f, 0f) : Quaternion.Euler(0f, 90f, 0f) * Quaternion.Euler(tilt, 0f, 0f)));
            if (one.lit && !model.lit && one.kind == VbRideKind.TntCart)
            {
                VbSounds.Play("fuse", at, 0.8f);
                model.litAt = Time.time;
            }
            model.lit = one.lit;
            bool white = one.lit && one.kind == VbRideKind.TntCart && VbTnt.White(VbTnt.Fuse - (Time.time - model.litAt) * 20f);
            if (model.white != white)
                VbMesh.Flash(model.cargo, model.white = white);
            if (one.Boat)
                Row(one, model, delta);
        }

        /// <summary>The direction of the rails there, and the place exactly on them.</summary>
        private static Quaternion OnRails(ref Vector3 at, Quaternion turn, Model model)
        {
            Vector3 point = at / VbWorld.Cell + Vector3.up * 0.1f;
            if (!(VbRails.Along(point, 0f) is Vector3 on))
                return turn;
            Vector3 front = VbRails.Along(point, 0.3f) ?? on, rear = VbRails.Along(point, -0.3f) ?? on, way = front - rear;
            at = new Vector3(on.x, (front.y + rear.y) * 0.5f, on.z) * VbWorld.Cell;
            if (way.sqrMagnitude < 0.01f)
                return turn;
            // Both ends look the same, so it takes the shorter way around
            return Quaternion.LookRotation(Vector3.Dot(way, (model.fresh ? turn : model.facing) * Vector3.forward) < 0f ? -way : way);
        }

        /// <summary>The body of someone else comes over another way than their vehicle, so that one is drawn where they are along its path.</summary>
        private static Vector3 Keep(VbVehicle one, Model model, Vector3 at, Vector3 way, float delta)
        {
            int rider = one.riders.Length > 0 ? one.riders[0] : -1;
            float wanted = 0f;
            if (rider > 0 && rider != VbWorld.Me() && PhotonNetwork.InRoom)
            {
                if (model.rig == null || Time.time > model.rigAt)
                {
                    model.rigAt = Time.time + 1f;
                    Player player = PhotonNetwork.CurrentRoom.GetPlayer(rider);
                    model.rig = player == null ? null : Players.GetVRRigFromPlayer(player);
                }
                if (model.rig != null && model.rig.headMesh != null && way.sqrMagnitude > 0.25f)
                    wanted = Mathf.Clamp(Vector3.Dot(model.rig.headMesh.transform.position - at - Vector3.up * SeatHigh, way.normalized), -1f, 1f);
            }
            model.ahead = Mathf.Lerp(model.ahead, wanted, 1f - Mathf.Exp(-4f * delta));
            return way.normalized * model.ahead;
        }

        private static void Row(VbVehicle one, Model model, float delta)
        {
            for (int side = 0; side < 2; side++)
            {
                bool rows = side == 0 ? one.left : one.right;
                float before = model.rowed[side], now = model.rowed[side] = rows ? before + Mathf.PI / 8f * 20f * delta : 0f;
                if (rows && Mathf.FloorToInt((before - Mathf.PI * 0.25f) / (Mathf.PI * 2f)) != Mathf.FloorToInt((now - Mathf.PI * 0.25f) / (Mathf.PI * 2f)) && (model.at - ToyPlayer.Head).sqrMagnitude < 200f)
                    VbSounds.Play(VbWorld.Block(VbWorld.Get(VbWorld.CellAt(model.at + Vector3.up * 0.1f))) == VbData.Water ? "paddle_water" : "paddle_land", model.at, 0.8f);
                float x = Mathf.Lerp(-60f, -15f, (Mathf.Sin(-now) + 1f) * 0.5f), y = Mathf.Lerp(-45f, 45f, (Mathf.Sin(1f - now) + 1f) * 0.5f);
                model.bones[1 + side].localRotation = Quaternion.AngleAxis(11.25f, Vector3.forward) * Quaternion.AngleAxis(side == 0 ? y : 180f - y, Vector3.up) * Quaternion.AngleAxis(x, Vector3.right);
            }
        }

        /// <summary>The wheels of the nearest carts that roll.</summary>
        private static void Hear()
        {
            AudioClip clip = models.Count == 0 ? null : VbSounds.Clip("minecart");
            int used = 0;
            if (clip != null)
                foreach (KeyValuePair<VbVehicle, Model> pair in models.Where(one => !one.Key.Boat && one.Value.way.sqrMagnitude > 0.04f && (one.Value.at - ToyPlayer.Head).sqrMagnitude < 144f).OrderBy(one => (one.Value.at - ToyPlayer.Head).sqrMagnitude).Take(wheels.Length))
                {
                    AudioSource wheel = wheels[used] != null ? wheels[used] : wheels[used] = ToyWorld.Speaker("Minecart", root);
                    used++;
                    wheel.transform.position = pair.Value.at;
                    wheel.volume = Mathf.Clamp01(pair.Value.way.magnitude / 4f) * 0.7f * VbSounds.Volume;
                    if (wheel.isPlaying && wheel.clip == clip)
                        continue;
                    wheel.clip = clip;
                    wheel.loop = true;
                    wheel.time = Random.Range(0f, clip.length * 0.9f);
                    wheel.Play();
                }
            for (; used < wheels.Length; used++)
                if (wheels[used] != null && wheels[used].isPlaying)
                    wheels[used].Stop();
        }
        #endregion
    }
}
