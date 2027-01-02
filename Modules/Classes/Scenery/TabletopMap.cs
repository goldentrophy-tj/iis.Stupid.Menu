/*
 * ii's Stupid Menu  Modules/Classes/Scenery/TabletopMap.cs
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

using iiMenu.Modules.Classes.Movement;
using iiMenu.Modules.Classes.Toys;
using iiMenu.Extensions;
using iiMenu.Libraries.Interface;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using TextMeshPro = TMPro.TextMeshPro;

namespace iiMenu.Modules.Classes.Scenery
{
    /// <summary>A small live copy of the map you hold in your hands, with everyone on it and markers your friends see too.</summary>
    public sealed class TabletopMap : MonoBehaviour
    {
        private const string User = "Tabletop Map";
        private const float Plate = 0.24f, Least = 8f, Most = 160f;
        public static bool noShare, noBeacons;
        private static TabletopMap instance;

        private sealed class Doll
        {
            public Transform place;
            public MeshRenderer body;
        }

        private sealed class Flag
        {
            public GameObject pin, beacon;
        }

        private TinyMap map;
        private Transform table, world, land;
        private MeshRenderer landRenderer;
        private TextMeshPro note;
        private GameObject dot;
        private Vector3 middle, cutAt, pan;
        private Vector3? mine;
        private float radius = 24f, cutRadius, cutDepth, ceiling, depth = 8f, ground = 8f, nextLook, scanAt, turned;
        private int count, sceneCount = -1;
        private bool placed;
        private readonly bool[] holding = new bool[2], pressed = new bool[2];
        private Vector3 heldAt;
        private Quaternion heldTurn;
        private float apart, angle;
        private readonly List<Doll> dolls = new List<Doll>();
        private readonly List<Flag> flags = new List<Flag>();
        private readonly List<MeshRenderer> found = new List<MeshRenderer>();
        private MaterialPropertyBlock block;

        private float Zoom => Plate / radius;

        public static void Enable()
        {
            ToyWorld.Use(User);
            SceneryFiles.Load("Tabletop Map", () =>
            {
                if (instance != null || !ToyWorld.Uses(User))
                    return;
                instance = new GameObject("Tabletop Map").AddComponent<TabletopMap>();
                instance.transform.SetParent(ToyWorld.Root, false);
            });
        }

        public static void Disable()
        {
            if (instance != null)
            {
                if (instance.mine != null)
                    SceneryNet.SendMark(null);
                Destroy(instance.gameObject);
            }
            instance = null;
            ToyWorld.Drop(User);
        }

        /// <summary>Puts the map back in front of you.</summary>
        public static void Recall()
        {
            if (instance == null)
                return;
            instance.placed = false;
            instance.pan = Vector3.zero;
        }

        private void OnDestroy() => map?.Dispose();

        private void Awake()
        {
            block = new MaterialPropertyBlock();
            table = new GameObject("Table").transform;
            table.SetParent(transform, false);
            Color32 wood = ToyKit.Rgb(74, 52, 38), edge = ToyKit.Rgb(196, 152, 84);
            const int sides = 48;
            ToyMesh shape = new ToyMesh().Tube(new Vector3(0f, -0.022f, 0f), new Vector3(0f, -0.004f, 0f), Plate * 0.94f, Plate * 1.03f, wood, sides);
            for (int i = 0; i < sides; i++)
            {
                Vector3 a = Quaternion.Euler(0f, 360f * i / sides, 0f) * Vector3.forward, b = Quaternion.Euler(0f, 360f * (i + 1) / sides, 0f) * Vector3.forward;
                Vector3 up = Vector3.up * 0.005f, down = Vector3.down * 0.012f;
                shape.Quad(a * Plate + up, b * Plate + up, b * (Plate * 1.045f) + up, a * (Plate * 1.045f) + up, edge);
                shape.Quad(a * (Plate * 1.045f) + up, b * (Plate * 1.045f) + up, b * (Plate * 1.045f) + down, a * (Plate * 1.045f) + down, edge);
                shape.Quad(b * Plate + up, a * Plate + up, a * Plate + down, b * Plate + down, edge);
            }
            // Shows which way is north, so the map can be turned without getting lost
            shape.Box(new Vector3(0f, 0.006f, Plate * 1.06f), new Vector3(0.022f, 0.008f, 0.03f), ToyKit.Rgb(214, 62, 52), 0.1f);
            shape.Make("Plate", table);

            world = new GameObject("World").transform;
            world.SetParent(table, false);
            land = new GameObject("Land").transform;
            land.SetParent(world, false);
            land.gameObject.AddComponent<MeshFilter>();
            landRenderer = land.gameObject.AddComponent<MeshRenderer>();
            landRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            landRenderer.enabled = false;

            note = new GameObject("Note").AddComponent<TextMeshPro>();
            note.transform.SetParent(table, false);
            note.transform.localPosition = new Vector3(0f, 0.05f, 0f);
            note.rectTransform.sizeDelta = new Vector2(0.5f, 0.1f);
            note.alignment = TextAlignmentOptions.Center;
            note.fontSize = 0.3f;

            dot = new ToyMesh().Ball(Vector3.zero, Vector3.one * 0.004f, ToyKit.Rgb(255, 255, 255), 4, 6, true).Make("Dot", transform);
            ToyKit.Flush();
            SceneManager.sceneLoaded += Changed;
            SceneManager.sceneUnloaded += Left;
        }

        private void Changed(Scene scene, LoadSceneMode mode) => scanAt = Time.unscaledTime + 2f;
        private void Left(Scene scene) => scanAt = Time.unscaledTime + 2f;

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= Changed;
            SceneManager.sceneUnloaded -= Left;
        }

        private void LateUpdate()
        {
            if (ToyPlayer.Ready)
                Step();
        }

        internal void Step()
        {
            Scan();
            map?.Update();
            float scale = ToyPlayer.Scale;
            table.localScale = Vector3.one * scale;
            if (!placed)
                Place(scale);
            bool touching = DesktopHands.InVR ? Hands(scale) : Desk(scale);

            Vector3 head = ToyPlayer.Head;
            if (Time.time >= nextLook)
            {
                nextLook = Time.time + 0.5f;
                // Under a roof the map is cut open at the ceiling
                bool roof = Physics.Raycast(head, Vector3.up, out RaycastHit hit, 9f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore);
                // You may sit on a branch, so the ground is looked for around you too
                ground = 2f;
                for (int i = 0; i < 9; i++)
                    if (Physics.Raycast(head + Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * (i == 8 ? 0f : Mathf.Min(radius * 0.25f, 8f)), Vector3.down, out RaycastHit floor, 60f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                        ground = Mathf.Max(ground, floor.distance + 2f);
                ceiling = roof ? Mathf.Max(hit.distance - 0.4f, 0.4f) : Mathf.Max(radius * 0.45f, 5f);
            }
            middle = head + pan;
            // Deep enough to show the ground below you, even when you sit in a tree
            depth = Mathf.Lerp(depth, Mathf.Clamp(ground, radius * 0.3f, radius * 0.8f), 1f - Mathf.Exp(-3f * Time.deltaTime));
            Cut(head);
            land.localPosition = cutAt - middle;
            world.localScale = Vector3.one * Zoom;
            world.localPosition = Vector3.up * (depth * Zoom);
            world.localRotation = Quaternion.Euler(0f, turned, 0f);
            People(scale);
            Marks(scale);
            if (!touching && dot.activeSelf)
                dot.SetActive(false);
        }

        #region The land

        private void Scan()
        {
            if (Time.unscaledTime < scanAt || map != null && !map.Ready)
                return;
            scanAt = Time.unscaledTime + 15f;
            found.Clear();
            int mask = ToyPlayer.Camera.GetComponent<Camera>().cullingMask;
            foreach (MeshRenderer renderer in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!renderer.enabled || (mask & 1 << renderer.gameObject.layer) == 0 || renderer.forceRenderingOff)
                    continue;
                Vector3 size = renderer.bounds.size;
                float big = Mathf.Max(size.x, size.y, size.z);
                // Small things would vanish anyway, and skies are bigger than any map
                if (big < 0.7f || big > 700f || renderer.transform.IsChildOf(ToyWorld.Root) || renderer.GetComponentInParent<Rigidbody>() != null || renderer.GetComponentInParent<VRRig>() != null || renderer.TryGetComponent(out TMP_Text _))
                    continue;
                found.Add(renderer);
            }
            if (map != null && SceneManager.sceneCount == sceneCount && Mathf.Abs(found.Count - count) < Mathf.Max(6, count / 50))
                return;
            (count, sceneCount) = (found.Count, SceneManager.sceneCount);
            map?.Dispose();
            map = new TinyMap(found);
            found.Clear();
            land.GetComponent<MeshFilter>().sharedMesh = map.mesh;
            landRenderer.sharedMaterial = map.Material;
            landRenderer.enabled = false;
            cutRadius = 0f;
            ToyPlayer.StyleText(note, "Drawing the map");
            note.gameObject.SetActive(true);
        }

        private void Cut(Vector3 head)
        {
            if (map == null || !map.Ready || map.Busy)
                return;
            if (cutRadius == radius && Mathf.Abs(cutDepth - depth) < radius * 0.02f && (middle - cutAt).sqrMagnitude < radius * radius * 0.0006f)
                return;
            Vector3 at = middle;
            float wide = radius, deep = depth;
            map.Cut(at, wide, deep, pan.sqrMagnitude > 4f ? Mathf.Max(ceiling, wide * 0.45f) : ceiling, () =>
            {
                (cutAt, cutRadius, cutDepth) = (at, wide, deep);
                landRenderer.enabled = true;
                note.gameObject.SetActive(false);
            });
        }

        #endregion

        #region Holding it

        private void Place(float scale)
        {
            placed = true;
            Vector3 forward = Vector3.ProjectOnPlane(ToyPlayer.Forward, Vector3.up).normalized;
            table.position = ToyPlayer.Head + (forward * 0.42f + Vector3.down * 0.3f) * scale;
            table.rotation = Quaternion.identity;
            turned = 0f;
        }

        private bool Hands(float scale)
        {
            bool touching = false;
            if ((table.position - ToyPlayer.Head).sqrMagnitude > 9f * scale * scale && !holding[0] && !holding[1])
                placed = false;
            bool before0 = holding[0], before1 = holding[1];
            Vector3[] at = spots;
            Quaternion turn = Quaternion.identity;
            for (int i = 0; i < 2; i++)
            {
                bool left = i == 0;
                ToyPlayer.Hand(left, out at[i], out Quaternion rotation);
                Vector3 local = table.InverseTransformPoint(at[i]);
                bool near = new Vector2(local.x, local.z).magnitude < Plate + 0.09f && Mathf.Abs(local.y) < 0.13f;
                bool grip = ToyPlayer.Grip(left);
                if (!grip)
                    holding[i] = false;
                else if (near && !pressed[i])
                {
                    holding[i] = true;
                    ToyPlayer.Vibrate(left, 0.3f, 0.05f);
                }
                pressed[i] = grip;
                if (holding[i])
                {
                    turn = rotation;
                    Vector2 stick = ToyPlayer.Stick(left);
                    if (stick.magnitude > 0.2f)
                        Pan(stick);
                    if (ToyPlayer.Primary(left))
                        pan = Vector3.zero;
                }
                else if (!holding[1 - i] || i == 1)
                    touching |= Point(ToyPlayer.Finger(left), ToyPlayer.Trigger(left), i);
            }

            bool same = before0 == holding[0] && before1 == holding[1];
            if (holding[0] && holding[1])
            {
                Vector3 between = at[1] - at[0];
                float now = Mathf.Max(new Vector2(between.x, between.z).magnitude, 0.05f * scale), yaw = Mathf.Atan2(between.x, between.z) * Mathf.Rad2Deg;
                if (same)
                {
                    radius = Mathf.Clamp(radius * apart / now, Least, Most);
                    turned += Mathf.DeltaAngle(angle, yaw);
                    table.position += (at[0] + at[1]) * 0.5f - heldAt;
                }
                (apart, angle, heldAt) = (now, yaw, (at[0] + at[1]) * 0.5f);
            }
            else if (holding[0] || holding[1])
            {
                Vector3 hand = at[holding[0] ? 0 : 1];
                if (same)
                {
                    Quaternion moved = turn * Quaternion.Inverse(heldTurn);
                    Vector3 away = table.position - heldAt;
                    table.rotation = Quaternion.Slerp(table.rotation, moved * table.rotation, 1f);
                    table.position = hand + moved * away;
                }
                (heldAt, heldTurn) = (hand, turn);
            }
            return touching;
        }

        private readonly Vector3[] spots = new Vector3[2];

        // On a screen it hangs at the bottom of your view. The wheel zooms, the arrow keys move it and the middle button puts a marker.
        private bool Desk(float scale)
        {
            Transform camera = ToyPlayer.Camera;
            table.position = camera.position + camera.rotation * new Vector3(0f, -0.2f, 0.62f) * scale;
            table.rotation = Quaternion.Euler(camera.eulerAngles.x * 0.6f - 24f, 0f, 0f);
            table.rotation = Quaternion.AngleAxis(camera.eulerAngles.y, Vector3.up) * table.rotation;
            turned = -camera.eulerAngles.y;
            if (Mouse.current == null || Frontend.Settings.menu != null)
                return false;
            float wheel = Mouse.current.scroll.y.ReadValue();
            if (wheel != 0f)
                radius = Mathf.Clamp(radius * (wheel > 0f ? 0.87f : 1.15f), Least, Most);
            Vector2 way = new Vector2((DesktopHands.Key(Key.RightArrow) ? 1f : 0f) - (DesktopHands.Key(Key.LeftArrow) ? 1f : 0f), (DesktopHands.Key(Key.UpArrow) ? 1f : 0f) - (DesktopHands.Key(Key.DownArrow) ? 1f : 0f));
            if (way != Vector2.zero)
                Pan(way);
            if (DesktopHands.Key(Key.Home))
                pan = Vector3.zero;
            if (!Mouse.current.middleButton.isPressed)
            {
                pressed[0] = false;
                return false;
            }
            Ray ray = camera.GetComponent<Camera>().ScreenPointToRay(Mouse.current.position.ReadValue());
            Plane plane = new Plane(table.up, table.position);
            return plane.Raycast(ray, out float far) && Point(ray.GetPoint(far), true, 0);
        }

        private void Pan(Vector2 stick)
        {
            Transform camera = ToyPlayer.Camera;
            Vector3 way = Quaternion.Euler(0f, camera.eulerAngles.y - table.eulerAngles.y - turned, 0f) * new Vector3(stick.x, 0f, stick.y);
            pan = Vector3.ClampMagnitude(pan + way * (radius * 0.9f * Time.deltaTime), 400f);
        }

        #endregion

        #region Markers and people

        private readonly bool[] clicked = new bool[2];

        private bool Point(Vector3 finger, bool press, int hand)
        {
            Vector3 local = table.InverseTransformPoint(finger);
            bool over = new Vector2(local.x, local.z).magnitude < Plate && local.y > -0.03f && local.y < 0.16f;
            bool click = press && !(DesktopHands.InVR ? clicked[hand] : pressed[0]);
            clicked[hand] = press;
            if (!DesktopHands.InVR)
                pressed[0] = true;
            if (!over)
                return false;
            dot.SetActive(true);
            dot.transform.position = finger;
            dot.transform.localScale = Vector3.one * ToyPlayer.Scale;
            if (!click || map == null || !map.Ready)
                return true;

            Vector3 spot = world.InverseTransformPoint(finger) + middle;
            if (mine != null && (new Vector2(mine.Value.x, mine.Value.z) - new Vector2(spot.x, spot.z)).magnitude < 0.02f / Zoom)
                mine = null;
            else
            {
                // The marker stands on the ground of the real map
                float high = Mathf.Min(spot.y + depth, middle.y + ceiling);
                if (Physics.Raycast(new Vector3(spot.x, high, spot.z), Vector3.down, out RaycastHit hit, radius, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                    spot = hit.point;
                mine = spot;
            }
            if (!noShare || mine == null)
                SceneryNet.SendMark(mine);
            ToyPlayer.Vibrate(hand == 0, 0.4f, 0.06f);
            return true;
        }

        private void People(float scale)
        {
            int used = 0;
            foreach (VRRig rig in Players.ActiveRigs)
            {
                Vector3 at = rig.transform.position - middle;
                if (at.x * at.x + at.z * at.z > radius * radius || at.y < -depth || at.y > radius)
                    continue;
                if (used == dolls.Count)
                    dolls.Add(MakeDoll());
                Doll doll = dolls[used++];
                if (!doll.place.gameObject.activeSelf)
                    doll.place.gameObject.SetActive(true);
                doll.place.localPosition = at;
                doll.place.localRotation = Quaternion.Euler(0f, rig.transform.eulerAngles.y, 0f);
                // Never smaller than can be seen
                float size = Mathf.Max(rig.scaleFactor, 0.016f / Zoom);
                doll.place.localScale = Vector3.one * size;
                block.SetColor("_BaseColor", Color.Lerp(rig.playerColor, Color.white, 0.12f));
                doll.body.SetPropertyBlock(block);
            }
            for (int i = used; i < dolls.Count; i++)
                if (dolls[i].place.gameObject.activeSelf)
                    dolls[i].place.gameObject.SetActive(false);
        }

        // A little gorilla about as tall as one, standing on its hands
        private Doll MakeDoll()
        {
            Color32 white = ToyKit.Rgb(255, 255, 255), face = ToyKit.Rgb(150, 150, 150);
            ToyMesh shape = new ToyMesh();
            shape.Ball(new Vector3(0f, 0.05f, 0f), new Vector3(0.2f, 0.26f, 0.16f), white, 5, 8).Ball(new Vector3(0f, 0.36f, 0.05f), new Vector3(0.14f, 0.15f, 0.14f), white, 5, 8).Ball(new Vector3(0f, 0.34f, 0.15f), new Vector3(0.1f, 0.1f, 0.07f), face, 4, 7);
            for (int side = -1; side < 2; side += 2)
                shape.Tube(new Vector3(side * 0.18f, 0.18f, 0f), new Vector3(side * 0.3f, -0.1f, 0.1f), 0.07f, 0.06f, white, 6).Tube(new Vector3(side * 0.3f, -0.1f, 0.1f), new Vector3(side * 0.28f, -0.4f, 0.16f), 0.06f, 0.08f, white, 6);
            GameObject made = shape.Make("Gorilla", world);
            ToyKit.Flush();
            return new Doll { place = made.transform, body = made.GetComponent<MeshRenderer>() };
        }

        private void Marks(float scale)
        {
            int used = 0;
            if (mine != null)
                Mark(used++, mine.Value, VRRig.LocalRig.playerColor, scale);
            foreach (KeyValuePair<int, SceneryNet.Peer> pair in SceneryNet.Peers)
                if (pair.Value.marked)
                {
                    VRRig rig = RigOf(pair.Key);
                    if (rig != null)
                        Mark(used++, pair.Value.mark, rig.playerColor, scale);
                }
            for (int i = used; i < flags.Count; i++)
                if (flags[i].pin.activeSelf || flags[i].beacon.activeSelf)
                {
                    flags[i].pin.SetActive(false);
                    flags[i].beacon.SetActive(false);
                }
        }

        private static VRRig RigOf(int actor)
        {
            foreach (VRRig rig in Players.ActiveRigs)
                if (rig.Creator != null && rig.Creator.ActorNumber == actor)
                    return rig;
            return null;
        }

        private void Mark(int index, Vector3 spot, Color color, float scale)
        {
            while (flags.Count <= index)
                flags.Add(MakeFlag());
            Flag flag = flags[index];
            Vector3 at = spot - middle;
            float away = new Vector2(at.x, at.z).magnitude;
            // Off the map it waits at the edge in the right direction
            if (away > radius)
                at = new Vector3(at.x * radius / away, 0f, at.z * radius / away);
            at.y = Mathf.Clamp(at.y, -depth, radius * 0.5f);
            flag.pin.SetActive(true);
            flag.pin.transform.localPosition = at;
            flag.pin.transform.localScale = Vector3.one / Zoom;
            block.SetColor("_BaseColor", Color.Lerp(color, Color.white, 0.2f));
            flag.pin.GetComponent<MeshRenderer>().SetPropertyBlock(block);

            bool shown = !noBeacons;
            if (flag.beacon.activeSelf != shown)
                flag.beacon.SetActive(shown);
            if (!shown)
                return;
            float far = Vector3.Distance(spot, ToyPlayer.Camera.position);
            float wide = Mathf.Max(0.03f, far * 0.0035f);
            flag.beacon.transform.position = spot + Vector3.up * (1.5f + Mathf.Sin(Time.time * 2f) * 0.08f);
            flag.beacon.transform.localScale = new Vector3(wide, 1.5f, wide);
            flag.beacon.GetComponent<MeshRenderer>().SetPropertyBlock(block);
        }

        private Flag MakeFlag()
        {
            Color32 white = ToyKit.Rgb(255, 255, 255);
            GameObject pin = new ToyMesh().Tube(Vector3.zero, new Vector3(0f, 0.022f, 0f), 0.0006f, 0.0014f, white, 5).Ball(new Vector3(0f, 0.027f, 0f), Vector3.one * 0.0062f, white, 5, 8).Make("Pin", world);
            GameObject beacon = new ToyMesh().Tube(Vector3.down, Vector3.up, 0.2f, 1f, white, 8, true).Make("Beacon", transform);
            ToyKit.Flush();
            return new Flag { pin = pin, beacon = beacon };
        }

        #endregion
    }
}
