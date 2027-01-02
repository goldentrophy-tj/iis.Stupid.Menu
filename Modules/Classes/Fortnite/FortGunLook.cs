/*
 * ii's Stupid Menu  Modules/Classes/Fortnite/FortGunLook.cs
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
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace iiMenu.Modules.Classes.Fortnite
{
    /// <summary>A gun you can see, in a hand or on the ground, with its moving parts.</summary>
    public sealed class FortGunLook : MonoBehaviour
    {
        private enum Part { Body, Magazine, Slide, Pump, Bolt, Round, Drum, Barrels }
        private const int Parts = 8;
        /// <summary>Hands of a gorilla are bigger next to its body than those of a Fortnite character.</summary>
        public const float Size = 0.7f;

        private sealed class Cut
        {
            public readonly Mesh[] meshes = new Mesh[Parts];
            public readonly Vector3[] pivots = new Vector3[Parts];
            public Material[] materials;
        }

        private static readonly Dictionary<string, Cut> cuts = new Dictionary<string, Cut>();

        private readonly Transform[] parts = new Transform[Parts];
        private readonly Vector3[] rest = new Vector3[Parts];
        private Transform model;
        private FortGun gun;
        private FortRarity rarity;
        private AudioSource loop;
        private float back, pumpAt = -10f, reloadAt = -10f, reloadFor = 1f, drum, drumTo;
        private bool settled, wasLoaded;

        /// <summary>From 0 to 1, how fast the barrels of the minigun turn.</summary>
        [NonSerialized] public float spin;
        [NonSerialized] public bool loaded = true;
        /// <summary>For guns of others, where every shot keeps the loop going a little longer.</summary>
        [NonSerialized] public float loopUntil;

        public Transform Model => model;
        public Vector3 Muzzle => model.TransformPoint(gun.Muzzle(rarity));

        public static FortGunLook Make(FortGun gun, FortRarity rarity, Transform parent)
        {
            GameObject holder = new GameObject(gun.name) { layer = ToyPlayer.PropLayer };
            holder.transform.SetParent(parent, false);
            FortGunLook look = holder.AddComponent<FortGunLook>();
            look.gun = gun;
            look.rarity = rarity;
            look.model = new GameObject("Model").transform;
            look.model.SetParent(holder.transform, false);
            look.model.localScale = Vector3.one * Size;
            string file = $"Guns/{gun.File(rarity)}.fnm";
            FortAssets.Model(file, model =>
            {
                if (look != null)
                    look.Fill(Split(file, model));
            });
            return look;
        }

        private void Fill(Cut cut)
        {
            for (int i = 0; i < Parts; i++)
            {
                if (cut.meshes[i] == null)
                    continue;
                GameObject part = new GameObject(((Part)i).ToString()) { layer = ToyPlayer.PropLayer };
                part.transform.SetParent(model, false);
                part.transform.localPosition = rest[i] = cut.pivots[i];
                part.AddComponent<MeshFilter>().sharedMesh = cut.meshes[i];
                MeshRenderer renderer = part.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = cut.materials;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                parts[i] = part.transform;
            }
            settled = false;
        }

        private static Part PartOf(string bone)
        {
            switch (bone)
            {
                case "Magazine":
                case "P90_Magazine":
                    return Part.Magazine;
                case "Eject":
                case "P90_Eject":
                case "Slide":
                    return Part.Slide;
                case "PumpAction":
                case "Pump":
                    return Part.Pump;
                case "Bolt":
                    return Part.Bolt;
                case "Rocket":
                    return Part.Round;
                case "Drum":
                    return Part.Drum;
                case "Mini_Gun_Anim":
                    return Part.Barrels;
                default:
                    return Part.Body;
            }
        }

        // Weapons lie along +X in their files
        private static Vector3 Turn(Vector3 v) => new Vector3(-v.z, v.y, v.x);

        private static Cut Split(string file, FortModel source)
        {
            if (cuts.TryGetValue(file, out Cut cut) && cut.meshes[0] != null)
                return cut;
            cut = new Cut { materials = source.materials };

            Vector3 grip = Vector3.zero;
            Part[] partOf = new Part[source.bones.Length];
            for (int i = 0; i < source.bones.Length; i++)
            {
                if (source.bones[i].name.EndsWith("Handle") && grip == Vector3.zero)
                    grip = source.bones[i].position;
                partOf[i] = PartOf(source.bones[i].name);
            }
            for (int i = 0; i < source.bones.Length; i++)
                if (partOf[i] >= Part.Bolt && partOf[i] != Part.Round)
                    cut.pivots[(int)partOf[i]] = Turn(source.bones[i].position - grip);

            Vector3[] vertices = source.mesh.vertices, normals = source.mesh.normals;
            Vector2[] uvs = source.mesh.uv;
            int[][] triangles = new int[source.mesh.subMeshCount][];
            for (int i = 0; i < triangles.Length; i++)
                triangles[i] = source.mesh.GetTriangles(i);

            int[] moved = new int[vertices.Length];
            for (int part = 0; part < Parts; part++)
            {
                for (int i = 0; i < moved.Length; i++)
                    moved[i] = -1;
                List<Vector3> points = new List<Vector3>(), ways = new List<Vector3>();
                List<Vector2> places = new List<Vector2>();
                List<int>[] faces = new List<int>[triangles.Length];
                for (int sub = 0; sub < triangles.Length; sub++)
                {
                    faces[sub] = new List<int>();
                    for (int i = 0; i < triangles[sub].Length; i += 3)
                    {
                        if ((int)partOf[source.boneOf[triangles[sub][i]]] != part)
                            continue;
                        for (int corner = 0; corner < 3; corner++)
                        {
                            int from = triangles[sub][i + corner];
                            if (moved[from] < 0)
                            {
                                moved[from] = points.Count;
                                points.Add(Turn(vertices[from] - grip) - cut.pivots[part]);
                                ways.Add(Turn(normals[from]));
                                places.Add(uvs[from]);
                            }
                            faces[sub].Add(moved[from]);
                        }
                    }
                }
                if (points.Count == 0)
                    continue;

                Mesh mesh = new Mesh { name = "iiMenu_FortGun" };
                mesh.SetVertices(points);
                mesh.SetNormals(ways);
                mesh.SetUVs(0, places);
                mesh.subMeshCount = faces.Length;
                for (int sub = 0; sub < faces.Length; sub++)
                    mesh.SetTriangles(faces[sub], sub);
                mesh.RecalculateBounds();
                cut.meshes[part] = mesh;
            }
            return cuts[file] = cut;
        }

        public void Shoot()
        {
            back = 1f;
            drumTo += 360f / Mathf.Max(1, gun.magazine);
            if (gun.pumps)
                pumpAt = Time.time + 0.2f;
        }

        public void Pump() => pumpAt = Time.time;

        public void Reload(float seconds)
        {
            reloadAt = Time.time;
            reloadFor = seconds;
        }

        public void StopReload() => reloadAt = -10f;

        public void Loop(bool on)
        {
            if (on && loop == null)
            {
                loop = ToyWorld.Speaker("Loop", transform);
                loop.loop = true;
                loop.volume = ToyWorld.Volume;
                AudioSource made = loop;
                FortAssets.Sound($"Guns/{gun.id}_loop.ogg", clip =>
                {
                    if (made != null)
                        made.clip = clip;
                });
            }
            if (loop == null || loop.clip == null || loop.isPlaying == on)
                return;
            if (on)
            {
                loop.volume = ToyWorld.Volume;
                loop.Play();
                iiMenu.Libraries.Audio.SharedSounds.Share(loop, Fort.Shared);
            }
            else
                loop.Stop();
        }

        private void Move(Part part, Vector3 offset)
        {
            Transform moved = parts[(int)part];
            if (moved != null)
                moved.localPosition = rest[(int)part] + offset;
        }

        // 0 to 1 and back to 0 while the time goes over the window
        private static float Bump(float time, float from, float to) => time <= from || time >= to ? 0f : Mathf.Sin((time - from) / (to - from) * Mathf.PI);

        private void Update()
        {
            if (loopUntil > 0f && Time.time > loopUntil)
            {
                loopUntil = spin = 0f;
                Loop(false);
            }
            back = Mathf.MoveTowards(back, 0f, Time.deltaTime * 12f);
            float reload = (Time.time - reloadAt) / reloadFor;
            bool reloading = reload >= 0f && reload < 1f;
            bool still = back <= 0f && !reloading && Time.time - pumpAt >= 0.32f && drum == drumTo && spin <= 0f && loaded == wasLoaded;
            if (still && settled)
                return;
            settled = still;
            wasLoaded = loaded;

            Move(Part.Slide, new Vector3(0f, 0f, -0.035f * Mathf.Max(back, reloading ? Bump(reload, 0.78f, 0.98f) : 0f)));
            Move(Part.Pump, new Vector3(0f, 0f, -0.09f * Bump(Time.time - pumpAt, 0f, 0.32f)));

            Transform bolt = parts[(int)Part.Bolt];
            if (bolt != null)
            {
                float open = reloading ? Mathf.Clamp01(Mathf.Min(reload, 1f - reload) * 7f) : 0f;
                Move(Part.Bolt, new Vector3(0f, 0f, -0.1f * Mathf.Clamp01(open * 2f - 1f)));
                bolt.localRotation = Quaternion.Euler(0f, 0f, -70f * Mathf.Clamp01(open * 2f));
            }

            Transform magazine = parts[(int)Part.Magazine];
            if (magazine != null)
            {
                float gone = !reloading ? 0f : reload < 0.3f ? Mathf.Clamp01((reload - 0.12f) / 0.12f) : Mathf.Clamp01((0.6f - reload) / 0.15f);
                // The other submachine gun has it on top
                Move(Part.Magazine, new Vector3(0f, gun.IsTop(rarity) ? 0.25f * gone : -0.25f * gone, 0f));
                magazine.localScale = gone >= 1f ? Vector3.zero : Vector3.one;
            }

            Transform round = parts[(int)Part.Round];
            if (round != null)
            {
                round.localScale = loaded || reloading && reload > 0.45f ? Vector3.one : Vector3.zero;
                Move(Part.Round, new Vector3(0f, 0f, loaded || !reloading ? 0f : 0.25f * Mathf.Clamp01((0.6f - reload) / 0.15f)));
            }

            drum = Mathf.MoveTowards(drum, drumTo, Time.deltaTime * 360f);
            if (parts[(int)Part.Drum] != null)
                parts[(int)Part.Drum].localRotation = Quaternion.Euler(0f, 0f, drum % 360f);
            if (parts[(int)Part.Barrels] != null && spin > 0f)
                parts[(int)Part.Barrels].Rotate(0f, 0f, spin * 1400f * Time.deltaTime, Space.Self);
        }
    }
}
