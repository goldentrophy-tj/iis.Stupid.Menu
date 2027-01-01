/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Play/VbEnchantingPlay.cs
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

using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes
{
    /// <summary>The floating book of the enchanting table with the letters that fly into it, and who an anvil falls on.</summary>
    public static class VbEnchantingPlay
    {
        private const float See = 16f, Near = 3f * VbWorld.Cell, Pixel = VbWorld.Cell / 16f;

        private sealed class Tome
        {
            public GameObject model;
            public Transform[] covers, pages, flips;
            public float open, turn, toTurn, page, toPage, speed, nextTint, age;
        }

        private static readonly Dictionary<Vector3Int, Tome> tables = new Dictionary<Vector3Int, Tome>();
        private static readonly Mesh[] meshes = new Mesh[4];
        private static Transform root;
        private static ParticleSystem letters;
        private static float nextLetters;

        public static void Enable()
        {
            root = new GameObject("iiMenu_VbEnchanting").transform;
            root.SetParent(ToyWorld.Root, false);
            VbWorld.Changed += OnChanged;
            VbWorld.Cleared += OnCleared;
            VbMagic.Crush = Crush;
            VbHud.AddEnchanting();
        }

        public static void Disable()
        {
            if (root == null)
                return;
            VbWorld.Changed -= OnChanged;
            VbWorld.Cleared -= OnCleared;
            VbMagic.Crush = (_, __, ___) => { };
            OnCleared();
            if (letters != null)
            {
                Material paint = letters.GetComponent<ParticleSystemRenderer>().sharedMaterial;
                Object.Destroy(paint.mainTexture);
                Object.Destroy(paint);
            }
            Object.Destroy(root.gameObject);
            foreach (Mesh mesh in meshes)
                Object.Destroy(mesh);
            System.Array.Clear(meshes, 0, meshes.Length);
            letters = null;
            root = null;
        }

        private static void OnCleared()
        {
            foreach (Tome tome in tables.Values)
                if (tome?.model != null)
                    Object.Destroy(tome.model);
            tables.Clear();
        }

        private static void OnChanged(Vector3Int cell, ushort before, ushort now)
        {
            if (VbWorld.Block(now) == VbData.EnchantingTable)
                tables[cell] = new Tome { turn = Random.value * Mathf.PI * 2f };
            else if (VbWorld.Block(before) == VbData.EnchantingTable && tables.TryGetValue(cell, out Tome tome))
            {
                if (tome.model != null)
                    Object.Destroy(tome.model);
                tables.Remove(cell);
            }
        }

        public static void Update()
        {
            if (root == null || tables.Count == 0 || !VbTiles.Ready)
                return;
            float step = Mathf.Min(Time.deltaTime, 0.1f) * 20f;
            Vector3 head = ToyPlayer.Head;
            bool spell = Time.time >= nextLetters;
            if (spell)
                nextLetters = Time.time + 0.1f;
            foreach (KeyValuePair<Vector3Int, Tome> pair in tables)
            {
                Tome tome = pair.Value;
                bool seen = (VbWorld.Middle(pair.Key) - head).sqrMagnitude < See * See;
                if (tome.model != null && tome.model.activeSelf != seen)
                    tome.model.SetActive(seen);
                if (!seen)
                    continue;
                if (tome.model == null)
                    Build(tome);
                Turn(pair.Key, tome, step);
                if (spell)
                    Spell(pair.Key);
            }
        }

        #region The book
        private static Transform Piece(Transform parent, int which, VbPart part)
        {
            if (meshes[which] == null)
            {
                GameObject first = VbMesh.PartModel(parent, part);
                meshes[which] = first.GetComponent<MeshFilter>().sharedMesh;
                return first.transform;
            }
            GameObject piece = new GameObject("Root Parts");
            piece.transform.SetParent(parent, false);
            piece.AddComponent<MeshFilter>().sharedMesh = meshes[which];
            VbMesh.Renderer(piece).sharedMaterials = VbMesh.Materials(1);
            return piece.transform;
        }

        private static void Build(Tome tome)
        {
            tome.model = new GameObject("Book");
            tome.model.transform.SetParent(root, false);
            Transform at = tome.model.transform;
            Vector4 cover = new Vector4(0f, 0f, 6f, 10f), page = new Vector4(0f, 0f, 5f, 8f), rim = new Vector4(6f, 0f, 7f, 8f), spine = new Vector4(6f, 0f, 8f, 10f);
            VbPart Sheet(float wide, float high, float thick, int tile, Vector4 all, Vector4 side) =>
                new VbPart(8f, 8f - high * 0.5f, 8f - thick * 0.5f, 8f + wide, 8f + high * 0.5f, 8f + thick * 0.5f, tile) { uv = new[] { side, side, side, side, all, all } };
            VbPart lid = Sheet(6f, 10f, 0.2f, VbMagic.BookCover, cover, new Vector4(0f, 0f, 1f, 10f));
            tome.covers = new[] { Piece(at, 0, lid), Piece(at, 0, lid) };
            Piece(at, 1, new VbPart(7.9f, 3f, 7f, 8.1f, 13f, 9f, VbMagic.BookCover) { uv = new[] { spine, spine, spine, spine, spine, spine } });
            VbPart block = Sheet(5f, 8f, 0.99f, VbMagic.BookPage, page, rim), leaf = Sheet(5f, 8f, 0.05f, VbMagic.BookPage, page, rim);
            tome.pages = new[] { Piece(at, 2, block), Piece(at, 2, block) };
            tome.flips = new[] { Piece(at, 3, leaf), Piece(at, 3, leaf) };
        }

        /// <summary>The same numbers as Minecraft, a step of 1 is one of its ticks.</summary>
        private static void Turn(Vector3Int cell, Tome tome, float step)
        {
            Vector3 middle = VbWorld.Middle(cell), to = default;
            float best = Near * Mathf.Max(1f, ToyPlayer.Scale);
            bool near = false;
            void Look(Vector3 head)
            {
                float away = (head - middle).magnitude;
                if (away >= best)
                    return;
                best = away;
                to = head - middle;
                near = true;
            }
            Look(ToyPlayer.Head);
            foreach ((VRRig rig, string _) in ToyPlayer.Others())
                Look(rig.headMesh != null ? rig.headMesh.transform.position : rig.transform.position);
            if (near)
            {
                tome.toTurn = Mathf.Atan2(to.z, to.x);
                tome.open += 0.1f * step;
                if (tome.open < 0.5f || Random.value < step / 40f)
                    tome.toPage += Random.Range(0, 4) - Random.Range(0, 4);
            }
            else
            {
                tome.toTurn += 0.02f * step;
                tome.open -= 0.1f * step;
            }
            tome.open = Mathf.Clamp01(tome.open);
            tome.age += step;
            tome.turn = Mathf.LerpAngle(tome.turn * Mathf.Rad2Deg, tome.toTurn * Mathf.Rad2Deg, 1f - Mathf.Pow(0.6f, step)) * Mathf.Deg2Rad;
            tome.speed += (Mathf.Clamp((tome.toPage - tome.page) * 0.4f, -0.2f, 0.2f) - tome.speed) * Mathf.Min(1f, 0.9f * step);
            tome.page += tome.speed * step;

            Vector3 reader = new Vector3(Mathf.Cos(tome.turn), 0f, Mathf.Sin(tome.turn));
            const float lean = 80f * Mathf.Deg2Rad;
            Vector3 up = reader * Mathf.Cos(lean) + Vector3.up * Mathf.Sin(lean), spine = Vector3.up * Mathf.Cos(lean) - reader * Mathf.Sin(lean);
            tome.model.transform.SetPositionAndRotation(middle + Vector3.up * ((0.35f + Mathf.Sin(tome.age * 0.1f) * 0.01f) * VbWorld.Cell), Quaternion.LookRotation(Vector3.Cross(up, spine), spine));
            float wide = (Mathf.Sin(tome.age * 0.02f) * 0.1f + 1.25f) * tome.open, out1 = Mathf.Sin(wide) * Pixel, angle = wide * Mathf.Rad2Deg;
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? 1f : -1f, flip = Mathf.Clamp01(Mathf.Repeat(tome.page + 0.25f + i * 0.5f, 1f) * 1.6f - 0.3f);
                tome.covers[i].SetLocalPositionAndRotation(new Vector3(0f, 0f, side * -Pixel), Quaternion.Euler(0f, side * angle, 0f));
                tome.pages[i].SetLocalPositionAndRotation(new Vector3(out1, 0f, side * -0.5f * Pixel * Mathf.Cos(wide)), Quaternion.Euler(0f, side * angle, 0f));
                tome.flips[i].SetLocalPositionAndRotation(new Vector3(out1, 0f, 0f), Quaternion.Euler(0f, angle * (1f - 2f * flip), 0f));
            }
            if (Time.time < tome.nextTint)
                return;
            tome.nextTint = Time.time + 0.7f;
            foreach (Transform piece in tome.model.transform)
                VbMesh.Tint(piece.gameObject, middle + Vector3.up * VbWorld.Cell);
        }
        #endregion

        #region The letters
        // Every shelf sends about one in 34 seconds, which is how often Minecraft does it
        private const float Chance = 0.0029f;

        private static void Spell(Vector3Int cell)
        {
            foreach (Vector3Int off in VbMagic.ShelfPlaces)
            {
                if (Random.value >= Chance || !VbMagic.ShelfAt(cell, off))
                    continue;
                Vector3 to = VbWorld.Middle(cell) + Vector3.up * (1.2f * VbWorld.Cell), from = to + ((Vector3)off + new Vector3(Random.value - 0.5f, Random.value - 1f, Random.value - 0.5f)) * VbWorld.Cell;
                float life = Random.Range(1.5f, 2f), bright = Random.Range(0.4f, 1f);
                Letters().Emit(new ParticleSystem.EmitParams
                {
                    position = from,
                    velocity = (to - from) / life,
                    startLifetime = life,
                    startSize = Random.Range(0.04f, 0.14f) * VbWorld.Cell * 2f,
                    startColor = new Color(0.9f * bright, 0.9f * bright, bright)
                }, 1);
            }
        }

        private static ParticleSystem Letters()
        {
            if (letters != null)
                return letters;
            GameObject holder = new GameObject("Letters");
            holder.transform.SetParent(root, false);
            letters = holder.AddComponent<ParticleSystem>();
            letters.Stop();
            ParticleSystem.MainModule main = letters.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 100;
            main.playOnAwake = false;
            ParticleSystem.EmissionModule emission = letters.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = letters.shape;
            shape.enabled = false;
            ParticleSystem.TextureSheetAnimationModule sheet = letters.textureSheetAnimation;
            sheet.enabled = true;
            sheet.numTilesX = sheet.numTilesY = 2;
            sheet.frameOverTime = 0f;
            sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.999f);
            Texture2D picture = new Texture2D(VbTiles.Size, VbTiles.Size, TextureFormat.RGBA32, false) { name = "iiMenu_VbLetters", filterMode = FilterMode.Point };
            picture.SetPixels32(VbTiles.Pixels(VbMagic.Glyphs));
            picture.Apply(false, true);
            holder.GetComponent<ParticleSystemRenderer>().sharedMaterial = new Material(ToyPlayer.SpriteShader) { mainTexture = picture };
            letters.Play();
            return letters;
        }
        #endregion

        /// <summary>Host only. Everyone and every creature in the cells that an anvil fell through.</summary>
        private static void Crush(Vector3Int cell, int fell, float damage)
        {
            bool Under(Vector3 point)
            {
                Vector3Int at = VbWorld.CellAt(point);
                return at.x == cell.x && at.z == cell.z && at.y >= cell.y && at.y < cell.y + fell;
            }
            if (damage <= 0f)
                return;
            if (Under(ToyPlayer.Head))
                VbPlayer.Hurt(damage, "Anvil", Vector3.zero);
            foreach (VbTarget one in VbMobs.Targets.Where(one => one.actor != VbWorld.Me() && Under(one.head)).ToArray())
                VbMobs.Bite(one.actor, damage, "Anvil", Vector3.zero);
            foreach (VbMob mob in VbMobs.All.Where(mob => Under(mob.Center)).ToArray())
                mob.Hurt(damage, Vector3.zero, null);
        }
    }
}
