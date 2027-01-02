/*
 * ii's Stupid Menu  Modules/Classes/Cars/CarRaceView.cs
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

using iiMenu.Modules.Classes.Fortnite;
using iiMenu.Modules.Classes.Lighting;
using iiMenu.Modules.Classes.Scenery;
using iiMenu.Modules.Classes.Toys;
using iiMenu.Modules.Classes.Trials;
using iiMenu.Extensions;
using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Cars
{
    /// <summary>What you see of a race: the next gates, item boxes, oil, rockets, shields and the minimap.</summary>
    public sealed class CarRaceView
    {
        private const float MapSize = 0.24f;
        private static readonly Color32[] colors =
        {
            new Color32(80, 230, 120, 255), new Color32(255, 95, 85, 255), new Color32(70, 170, 255, 255), new Color32(255, 205, 60, 255),
            new Color32(190, 120, 255, 255), new Color32(255, 145, 50, 255), new Color32(90, 235, 235, 255), new Color32(255, 130, 200, 255)
        };
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        private readonly CarTrack track;
        private readonly GameObject root;
        private readonly TrialBox[] gates = new TrialBox[3];
        private readonly List<Vector3> boxes = new List<Vector3>();
        private readonly List<MeshRenderer> boxLooks = new List<MeshRenderer>();
        private readonly MeshRenderer[] shields = new MeshRenderer[8], dots = new MeshRenderer[8];
        private readonly Mesh oil, rocket;
        private readonly Vector2 middle;
        private readonly float scale;
        private Transform map, turning;

        public int BoxCount => boxes.Count;

        public CarRaceView(CarTrack track, bool items)
        {
            this.track = track;
            root = new GameObject("iiMenu_CarRace");
            root.transform.SetParent(ToyWorld.Root, false);
            for (int i = 0; i < gates.Length; i++)
                gates[i] = new TrialBox(root.transform);

            oil = new ToyMesh().Tube(Vector3.zero, Vector3.up * 0.03f, 1f, 0.9f, new Color32(18, 16, 22, 255), 14).Tube(Vector3.up * 0.031f, Vector3.up * 0.034f, 0.5f, 0.45f, new Color32(62, 52, 84, 255), 10).Build();
            rocket = new ToyMesh().Tube(new Vector3(0f, 0f, -0.35f), new Vector3(0f, 0f, 0.25f), 0.12f, 0.12f, new Color32(215, 60, 50, 255), 10).Tube(new Vector3(0f, 0f, 0.25f), new Vector3(0f, 0f, 0.5f), 0.12f, 0.01f, new Color32(240, 240, 240, 255), 10)
                .Box(new Vector3(0f, 0f, -0.28f), new Vector3(0.46f, 0.02f, 0.16f), new Color32(240, 240, 240, 255)).Box(new Vector3(0f, 0f, -0.28f), new Vector3(0.02f, 0.46f, 0.16f), new Color32(240, 240, 240, 255)).Build();
            OwnedAssets.Track(root, oil);
            OwnedAssets.Track(root, rocket);
            if (items)
                MakeBoxes();
            for (int i = 0; i < shields.Length; i++)
            {
                shields[i] = ToyKit.Quad("Shield", root.transform, ToyKit.Glow);
                shields[i].transform.localScale = Vector3.one * 5f;
                Paint(shields[i], new Color32(90, 190, 255, 255));
                shields[i].enabled = false;
            }

            Vector2 low = Vector2.one * float.MaxValue, high = -low;
            foreach (Vector3 point in track.points)
            {
                low = Vector2.Min(low, new Vector2(point.x, point.z));
                high = Vector2.Max(high, new Vector2(point.x, point.z));
            }
            middle = (low + high) * 0.5f;
            scale = MapSize / Mathf.Max(10f, (high - low).magnitude);
            MakeMap();
            ToyKit.Flush();
        }

        public void Remove()
        {
            if (root != null)
                Object.Destroy(root);
            if (map != null)
                Object.Destroy(map.gameObject);
        }

        private static void Paint(MeshRenderer renderer, Color color)
        {
            MaterialPropertyBlock block = new MaterialPropertyBlock();
            block.SetColor(BaseColor, color);
            renderer.SetPropertyBlock(block);
        }

        private void MakeBoxes()
        {
            Color32 gold = new Color32(255, 196, 40, 255), white = new Color32(255, 252, 235, 255);
            ToyMesh mesh = new ToyMesh().Box(Vector3.zero, Vector3.one * 0.8f, gold);
            // A question mark on all four sides
            for (int side = 0; side < 4; side++)
            {
                mesh.At(Vector3.zero, new Vector3(0f, side * 90f, 0f));
                void Dot(float x, float y, float wide, float high) => mesh.Box(new Vector3(x, y, -0.405f), new Vector3(wide, high, 0.02f), white, glow: true);
                Dot(0f, 0.24f, 0.28f, 0.08f);
                Dot(-0.14f, 0.16f, 0.08f, 0.14f);
                Dot(0.14f, 0.13f, 0.08f, 0.2f);
                Dot(0.05f, 0.03f, 0.2f, 0.08f);
                Dot(0f, -0.05f, 0.08f, 0.12f);
                Dot(0f, -0.23f, 0.09f, 0.09f);
            }
            Mesh built = mesh.Build();
            OwnedAssets.Track(root, built);
            foreach (int gate in track.BoxGates())
                foreach (Vector3 place in track.Boxes(gate))
                {
                    boxes.Add(place);
                    boxLooks.Add(Part("Item Box", built, place));
                }
        }

        private MeshRenderer Part(string name, Mesh mesh, Vector3 place)
        {
            GameObject made = new GameObject(name);
            made.transform.SetParent(root.transform, false);
            made.transform.position = place;
            made.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = made.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = ToyKit.Solid;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        /// <summary>The box at that place, or -1.</summary>
        public int BoxAt(Vector3 place, float reach)
        {
            for (int i = 0; i < boxes.Count; i++)
                if ((boxes[i] - place).sqrMagnitude < reach * reach)
                    return i;
            return -1;
        }

        public Transform Spawn(CarRaces.Item what, Vector3 place, Vector3 forward)
        {
            Transform made = Part(what.ToString(), what == CarRaces.Item.Oil ? oil : rocket, place).transform;
            made.rotation = what == CarRaces.Item.Oil ? Quaternion.identity : Quaternion.LookRotation(forward);
            return made;
        }

        public static void Hide(Transform look)
        {
            if (look != null)
                Object.Destroy(look.gameObject);
        }

        #region Minimap
        private static Vector2 Flat(Vector3 world) => new Vector2(world.x, world.z);

        private void MakeMap()
        {
            map = new GameObject("iiMenu_CarMap").transform;
            turning = new GameObject("Turning").transform;
            turning.SetParent(map, false);
            Material paint = new Material(GameObj.FindShader("GUI/Text Shader"));
            OwnedAssets.Track(map.gameObject, paint);
            Mesh way = MapMesh(0.004f, new Color32(235, 240, 250, 210));
            OwnedAssets.Track(map.gameObject, way);
            Flat(turning, "Way", way, paint);
            Mesh dot = Disc();
            OwnedAssets.Track(map.gameObject, dot);
            for (int i = 0; i < dots.Length; i++)
            {
                Material own = new Material(paint) { color = colors[i], renderQueue = paint.renderQueue + 1 };
                OwnedAssets.Track(map.gameObject, own);
                dots[i] = Flat(turning, "Dot", dot, own);
                dots[i].enabled = false;
            }
        }

        private static MeshRenderer Flat(Transform parent, string name, Mesh mesh, Material material)
        {
            GameObject made = new GameObject(name) { layer = LightingPass.OverlayLayer };
            made.transform.SetParent(parent, false);
            made.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = made.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return renderer;
        }

        // The way as a band, with a short line across at the start
        private Mesh MapMesh(float half, Color32 color)
        {
            List<Vector3> points = new List<Vector3>();
            List<Color32> tints = new List<Color32>();
            List<int> indices = new List<int>();
            void Band(Vector2 a, Vector2 b, float wide, Color32 tint)
            {
                Vector2 way = (b - a).normalized, side = new Vector2(-way.y, way.x) * wide;
                a -= way * (wide * 0.5f);
                b += way * (wide * 0.5f);
                int start = points.Count;
                points.AddRange(new Vector3[] { a - side, a + side, b + side, b - side });
                for (int i = 0; i < 4; i++)
                    tints.Add(tint);
                indices.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
            }
            Vector2 On(Vector3 world) => (Flat(world) - middle) * scale;
            for (int i = 1; i < track.points.Length; i++)
                if ((Flat(track.points[i]) - Flat(track.points[i - 1])).sqrMagnitude > 0.01f)
                    Band(On(track.points[i - 1]), On(track.points[i]), half, color);
            Vector2 first = On(track.points[0]), ahead = (On(track.points[1]) - first).normalized, across = new Vector2(-ahead.y, ahead.x) * 0.012f;
            Band(first - across, first + across, 0.0025f, new Color32(80, 230, 120, 255));
            Mesh mesh = new Mesh { name = "iiMenu_CarMap" };
            mesh.SetVertices(points);
            mesh.SetColors(tints);
            mesh.SetUVs(0, new Vector2[points.Count]);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh Disc()
        {
            Vector3[] points = new Vector3[17];
            Color32[] tints = new Color32[17];
            List<int> indices = new List<int>();
            for (int i = 0; i < 17; i++)
            {
                tints[i] = new Color32(255, 255, 255, 255);
                if (i == 16)
                    break;
                points[i + 1] = new Vector3(Mathf.Sin(i * Mathf.PI / 8f), Mathf.Cos(i * Mathf.PI / 8f)) * 0.007f;
                indices.AddRange(new[] { 0, i + 1, (i + 1) % 16 + 1 });
            }
            Mesh mesh = new Mesh { name = "iiMenu_CarDot", vertices = points, colors32 = tints, uv = new Vector2[17] };
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
        #endregion

        #region Each frame
        public void Racer(int slot, FortCar car, bool mine, bool shield, bool mapped)
        {
            bool covered = shield && car != null;
            if (shields[slot].enabled != covered)
                shields[slot].enabled = covered;
            if (covered)
            {
                Vector3 at = car.Center;
                shields[slot].transform.SetPositionAndRotation(at, Quaternion.LookRotation(at - ToyPlayer.Camera.position));
            }
            bool dot = mapped && car != null;
            if (dots[slot].enabled != dot)
                dots[slot].enabled = dot;
            if (!dot)
                return;
            Vector2 place = (Flat(car.transform.position) - middle) * scale;
            dots[slot].transform.localPosition = new Vector3(place.x, place.y, mine ? -0.002f : -0.001f);
            dots[slot].transform.localScale = Vector3.one * (mine ? 1.5f : 1f);
            if (mine)
                turning.localRotation = Quaternion.Euler(0f, 0f, car.transform.eulerAngles.y);
        }

        public void Unused(int count, Predicate<int> used)
        {
            for (int i = 0; i < dots.Length; i++)
                if (!used(i))
                    dots[i].enabled = shields[i].enabled = false;
        }

        public void Show(int next, float[] hidden, bool mapped)
        {
            List<TrialPoint> points = track.trial.points;
            for (int i = 0; i < gates.Length; i++)
            {
                int at = next + i;
                if (at > track.Last)
                    at = track.loop ? at - track.Last : -1;
                if (at < 0)
                {
                    gates[i].Hide();
                    continue;
                }
                bool finish = at == track.Last || at == 0;
                gates[i].Show(points[at], finish ? TrialView.Yellow : TrialView.Blue, i == 0 ? 0.9f : 0.35f / i, i == 0 && finish ? at == 0 || track.loop ? "Start" : "Finish" : null);
            }
            Quaternion spin = Quaternion.Euler(0f, Time.time * 70f % 360f, 0f);
            for (int i = 0; i < boxLooks.Count; i++)
            {
                bool there = Time.time >= hidden[i];
                if (boxLooks[i].enabled != there)
                    boxLooks[i].enabled = there;
                if (there)
                    boxLooks[i].transform.rotation = spin;
            }
            if (map.gameObject.activeSelf != mapped)
                map.gameObject.SetActive(mapped);
            if (!mapped)
                return;
            if (map.parent != ToyPlayer.Camera)
                map.SetParent(ToyPlayer.Camera, false);
            map.localPosition = new Vector3(0.36f, -0.26f, 1f);
        }
        #endregion

        #region Recording
        private static readonly List<TrialBox> recorded = new List<TrialBox>();
        private static GameObject recordRoot;
        private static int recordCount;

        public static void Recording(List<TrialPoint> points)
        {
            if (recordRoot == null)
            {
                recorded.Clear();
                recordCount = 0;
                recordRoot = new GameObject("iiMenu_CarRecording");
                recordRoot.transform.SetParent(ToyWorld.Root, false);
            }
            if (points.Count == recordCount)
                return;
            recordCount = points.Count;
            while (recorded.Count < points.Count)
                recorded.Add(new TrialBox(recordRoot.transform));
            for (int i = 0; i < recorded.Count; i++)
                if (i < points.Count)
                    recorded[i].Show(points[i], i == 0 ? TrialView.Green : TrialView.Blue, i == 0 ? 1f : 0.5f);
                else
                    recorded[i].Hide();
        }

        public static void RemoveRecording()
        {
            if (recordRoot != null)
                Object.Destroy(recordRoot);
            recordRoot = null;
            recorded.Clear();
        }
        #endregion
    }
}
