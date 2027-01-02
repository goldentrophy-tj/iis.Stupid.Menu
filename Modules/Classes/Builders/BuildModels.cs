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

using UnityEngine;

namespace iiMenu.Modules.Classes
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
                nail = new ToyMesh().Tube(new Vector3(0f, 0f, -0.05f), new Vector3(0f, 0f, 0.13f), 0.016f, 0.016f, steel, 6).Tube(new Vector3(0f, 0f, 0.13f), new Vector3(0f, 0f, 0.143f), 0.045f, 0.045f, steel, 10).Build();
                OwnedAssets.Track(Builds.Root.gameObject, nail);
            }
            MeshRenderer renderer = ToyKit.Quad("Nail", parent, ToyKit.Solid);
            renderer.GetComponent<MeshFilter>().sharedMesh = nail;
            return renderer.gameObject;
        }

        public static void Cable(Transform parent, Vector3[] points, float size)
        {
            ToyMesh mesh = new ToyMesh();
            for (int i = 0; i + 1 < points.Length; i++)
                mesh.Tube(points[i], points[i + 1], 0.016f * size, 0.016f * size, cable, 5, caps: false);
            foreach (Vector3 end in new[] { points[0], points[points.Length - 1] })
                mesh.Ball(end, Vector3.one * (0.085f * size), dark, 5, 8);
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
            ToyMesh cart = new ToyMesh();
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 0.44f;
                cart.Box(new Vector3(x, 0.42f, -0.12f), new Vector3(0.08f, 0.5f, 0.66f), wood).Box(new Vector3(x, 0.16f, -0.5f), new Vector3(0.08f, 0.2f, 0.9f), wood);
                Vector3 hub = new Vector3(side * 0.56f, 0.4f, 0.1f);
                cart.Tube(hub - Vector3.right * 0.05f, hub + Vector3.right * 0.05f, 0.4f, 0.4f, red, 16).Tube(hub - Vector3.right * 0.06f, hub + Vector3.right * 0.06f, 0.33f, 0.33f, gold, 16).Tube(hub - Vector3.right * 0.09f, hub + Vector3.right * 0.09f, 0.08f, 0.08f, dark);
                for (int i = 0; i < 4; i++)
                    cart.At(hub, new Vector3(45f * i, 0f, 0f)).Box(Vector3.zero, new Vector3(0.13f, 0.66f, 0.06f), white).At(Vector3.zero);
            }
            cart.Box(new Vector3(0f, 0.16f, -0.8f), new Vector3(0.96f, 0.12f, 0.12f), wood).Tube(new Vector3(-0.56f, 0.4f, 0.1f), new Vector3(0.56f, 0.4f, 0.1f), 0.04f, 0.04f, dark).Make("Cart", parent);

            Transform pivot = new GameObject("Barrel").transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = Vector3.up * PivotHeight;
            Vector3 Z(float z) => new Vector3(0f, 0f, z);
            ToyMesh barrel = new ToyMesh().Tube(Z(-0.5f), Z(-0.38f), 0.2f, 0.37f, blue, 18).Tube(Z(-0.38f), Z(BarrelLength), 0.39f, 0.36f, red, 18, caps: false)
                .Tube(Z(-0.4f), Z(BarrelLength), 0.33f, 0.31f, dark, 18, caps: false);
            foreach (float band in new[] { -0.36f, 0.3f, 0.86f })
                barrel.Tube(Z(band), Z(band + 0.07f), 0.415f, 0.415f, gold, 18, caps: false);
            barrel.Tube(Z(BarrelLength - 0.1f), Z(BarrelLength + 0.02f), 0.43f, 0.43f, gold, 18, caps: false);
            // The flat end of the wall of the barrel
            for (int i = 0; i < 18; i++)
            {
                Vector3 R(int j, float r) => new Vector3(Mathf.Cos((j + 0.5f) * Mathf.PI / 9f) * r, Mathf.Sin((j + 0.5f) * Mathf.PI / 9f) * r, BarrelLength + 0.02f);
                barrel.Quad(R(i, 0.3f), R(i, 0.43f), R(i + 1, 0.43f), R(i + 1, 0.3f), gold);
            }
            for (int i = 0; i < 6; i++)
            {
                Quaternion turn = Quaternion.Euler(0f, 0f, i * 60f);
                Star(barrel, turn * Vector3.up, turn * Vector3.right, 0.386f, 0.62f);
            }
            barrel.Tube(new Vector3(-0.22f, 0f, -0.62f), new Vector3(0.22f, 0f, -0.62f), 0.028f, 0.028f, gold).Box(new Vector3(-0.15f, 0f, -0.53f), new Vector3(0.03f, 0.03f, 0.18f), dark).Box(new Vector3(0.15f, 0f, -0.53f), new Vector3(0.03f, 0.03f, 0.18f), dark)
                .Tube(new Vector3(0f, 0.34f, -0.28f), FuseSpot, 0.018f, 0.01f, white, 6).Tube(new Vector3(0.36f, 0.05f, -0.3f), PegSpot + Vector3.right * 0.02f, 0.022f, 0.022f, dark, 6);
            barrel.Make("Tube", pivot);
            return pivot;
        }

        private static void Star(ToyMesh mesh, Vector3 up, Vector3 right, float high, float z)
        {
            Vector3 P(int i)
            {
                float angle = i * Mathf.PI / 5f, r = i % 2 == 0 ? 0.11f : 0.045f;
                return up * high + right * (Mathf.Sin(angle) * r) + Vector3.forward * (z + Mathf.Cos(angle) * r);
            }
            for (int i = 0; i < 10; i++)
                mesh.Tri(up * high + Vector3.forward * z, P(i), P(i + 1), white, true);
        }

        public static GameObject Cord(Transform parent) => new ToyMesh().Ball(Vector3.zero, Vector3.one * 0.055f, yellow, 6, 10).Make("Cord", parent);

        /// <summary>A line of length 1 along +Z.</summary>
        public static GameObject String(Transform parent) => new ToyMesh().Tube(Vector3.zero, Vector3.forward, 0.008f, 0.008f, white, 5, caps: false).Make("String", parent);

        public static void Target(Transform parent)
        {
            ToyMesh mesh = new ToyMesh();
            for (int ring = 5; ring > 0; ring--)
            {
                float high = 0.012f * (6 - ring), wide = TargetRadius * ring * 0.2f;
                mesh.Tube(Vector3.zero, Vector3.up * high, wide, wide, ring == 1 ? gold : ring % 2 == 0 ? white : red, 28);
            }
            mesh.Make("Target", parent);
        }

        public static GameObject NailGun(Transform parent) => new ToyMesh().Box(new Vector3(0f, 0.03f, 0.05f), new Vector3(0.055f, 0.075f, 0.2f), yellow).Box(new Vector3(0f, -0.045f, -0.01f), new Vector3(0.04f, 0.1f, 0.05f), dark).Box(new Vector3(0f, -0.1f, 0.03f), new Vector3(0.048f, 0.03f, 0.13f), dark)
            .Box(new Vector3(0f, -0.03f, 0.11f), new Vector3(0.03f, 0.13f, 0.035f), steel).Tube(new Vector3(0f, 0.03f, 0.15f), new Vector3(0f, 0.03f, 0.22f), 0.016f, 0.012f, steel).Tube(new Vector3(0f, 0.07f, -0.04f), new Vector3(0f, 0.07f, 0.13f), 0.022f, 0.022f, dark).Make("NailGun", parent);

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
