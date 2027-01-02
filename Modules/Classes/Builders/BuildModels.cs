/*
 * ii's Stupid Menu  Modules/Classes/Builders/BuildModels.cs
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
using UnityEngine;

namespace iiMenu.Modules.Classes.Builders
{
    /// <summary>What the builders mods look like.</summary>
    public static class BuildModels
    {
        public const float TargetRadius = 1.5f, PivotHeight = 0.62f, BarrelLength = 1.3f, RailHeight = 0.32f;
        public static readonly Vector3 CordSpot = new Vector3(0.62f, 0.24f, -0.42f), PegSpot = new Vector3(0.6f, 0.05f, -0.3f), HandleSpot = new Vector3(0f, 0f, -0.62f), FuseSpot = new Vector3(0f, 0.42f, -0.28f);

        private static readonly Color32 steel = ToyKit.Rgb(176, 182, 190), dark = ToyKit.Rgb(46, 48, 54), cable = ToyKit.Rgb(92, 96, 104), red = ToyKit.Rgb(206, 44, 44), gold = ToyKit.Rgb(238, 186, 62), white = ToyKit.Rgb(240, 238, 230), wood = ToyKit.Rgb(122, 78, 44), yellow = ToyKit.Rgb(250, 190, 40), blue = ToyKit.Rgb(48, 98, 200);

        private static Mesh nail;

        public static GameObject Nail(Transform parent)
        {
            if (nail == null)
            {
                nail = ToyModels.Nail().Build();
                OwnedAssets.Track(Builds.Root.gameObject, nail);
            }
            MeshRenderer renderer = ToyKit.Quad("Nail", parent, ToyKit.Solid);
            renderer.sharedMaterials = ToyKit.Lined;
            renderer.GetComponent<MeshFilter>().sharedMesh = nail;
            return renderer.gameObject;
        }

        public static void Cable(Transform parent, Vector3[] points, float size)
        {
            ToyMesh mesh = ToyModels.Cable(points, size);
            mesh.Make("Cable", parent);
        }

        public static void Rail(Transform parent, Vector3 from, Vector3 to, float size)
        {
            ToyMesh mesh = new ToyMesh().Tube(from, to, 0.035f * size, 0.035f * size, yellow).Ball(from, Vector3.one * (0.05f * size), dark, 5, 8).Ball(to, Vector3.one * (0.05f * size), dark, 5, 8);
            int posts = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(from, to) / (3f * size)));
            for (int i = 0; i <= posts; i++)
            {
                Vector3 top = Vector3.Lerp(from, to, i / (float)posts);
                if (!Physics.Raycast(top, Vector3.down, out RaycastHit ground, 1.6f * size, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                    continue;
                mesh.Tube(ground.point, top, 0.022f * size, 0.022f * size, dark, 6).Tube(ground.point, ground.point + Vector3.up * (0.02f * size), 0.09f * size, 0.09f * size, dark);
            }
            mesh.Make("Rail", parent);
        }

        /// <summary>+Z is where it points, before it is raised.</summary>
        public static Transform Cannon(Transform parent)
        {
            ToyModels.CannonCart().Make("Cart", parent);

            Transform pivot = new GameObject("Barrel").transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = Vector3.up * PivotHeight;
            ToyModels.CannonBarrel().Make("Tube", pivot);
            return pivot;
        }

        public static GameObject Cord(Transform parent) => new ToyMesh().Ball(Vector3.zero, Vector3.one * 0.055f, yellow, 6, 10).Make("Cord", parent);

        /// <summary>A line of length 1 along +Z.</summary>
        public static GameObject String(Transform parent) => new ToyMesh().Tube(Vector3.zero, Vector3.forward, 0.008f, 0.008f, white, 5, caps: false).Make("String", parent);

        public static void Target(Transform parent)
        {
            ToyModels.Target().Make("Target", parent);
        }

        public static GameObject NailGun(Transform parent) => ToyModels.NailGun().Make("NailGun", parent);

        /// <summary>Handles and shaft hang on the hands, the spring goes down to the foot.</summary>
        public static Transform[] Pogo(Transform parent)
        {
            GameObject handles = new ToyMesh().Tube(new Vector3(-0.2f, 0f, 0f), new Vector3(0.2f, 0f, 0f), 0.016f, 0.016f, steel).Tube(new Vector3(-0.23f, 0f, 0f), new Vector3(-0.1f, 0f, 0f), 0.024f, 0.024f, dark).Tube(new Vector3(0.1f, 0f, 0f), new Vector3(0.23f, 0f, 0f), 0.024f, 0.024f, dark).Make("Handles", parent);
            GameObject shaft = new ToyMesh().Tube(Vector3.zero, Vector3.forward, 0.026f, 0.026f, red, 10).Make("Shaft", parent);
            ToyMesh coil = new ToyMesh().Tube(Vector3.zero, Vector3.forward, 0.012f, 0.012f, steel, 6);
            const int turns = 40;
            Vector3 C(int i) => new Vector3(Mathf.Cos(i * Mathf.PI / 4f) * 0.04f, Mathf.Sin(i * Mathf.PI / 4f) * 0.04f, i / (float)turns);
            for (int i = 0; i < turns; i++)
                coil.Tube(C(i), C(i + 1), 0.007f, 0.007f, steel, 4, caps: false);
            GameObject spring = coil.Make("Spring", parent);
            GameObject foot = new ToyMesh().Tube(new Vector3(0f, 0f, -0.08f), Vector3.zero, 0.03f, 0.042f, dark, 10).Box(new Vector3(0f, 0f, -0.3f), new Vector3(0.34f, 0.07f, 0.025f), dark).Make("Foot", parent);
            return new[] { handles.transform, shaft.transform, spring.transform, foot.transform };
        }

        /// <summary>Stands the stick between two hands and its foot.</summary>
        public static void PosePogo(Transform[] parts, Vector3 left, Vector3 right, Vector3 foot, float scale)
        {
            Vector3 top = (left + right) * 0.5f, down = foot - top, side = right - left;
            float length = Mathf.Max(down.magnitude, 0.1f * scale), coil = Mathf.Min(0.32f * scale, length * 0.5f);
            down = down.sqrMagnitude > 0.0001f ? down.normalized : Vector3.down;
            side = Vector3.ProjectOnPlane(side, down);
            side = side.sqrMagnitude > 0.0001f ? side.normalized : Vector3.Cross(down, Vector3.forward).normalized;
            Quaternion turn = Quaternion.LookRotation(down, Vector3.Cross(down, side));
            Vector3 knee = top + down * (length - coil);
            parts[0].SetPositionAndRotation(top, turn);
            parts[1].SetPositionAndRotation(top, turn);
            parts[2].SetPositionAndRotation(knee, turn);
            parts[3].SetPositionAndRotation(top + down * length, turn);
            parts[0].localScale = parts[3].localScale = Vector3.one * scale;
            parts[1].localScale = new Vector3(scale, scale, length - coil);
            parts[2].localScale = new Vector3(scale, scale, coil);
        }
    }
}
