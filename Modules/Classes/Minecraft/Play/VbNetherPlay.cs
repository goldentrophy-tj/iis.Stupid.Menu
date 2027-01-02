/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Play/VbNetherPlay.cs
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
using iiMenu.Modules.Classes.Toys;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes.Minecraft.Play
{
    /// <summary>What you see of a portal and how it takes you along.</summary>
    internal static class VbNetherPlay
    {
        private const float Stand = 4f, StandCreative = 1f, Patience = 8f, See = 12f;

        private static readonly List<Vector3Int> near = new List<Vector3Int>();
        private static float held, lookAt, sparkAt, humAt;
        private static bool ready;
        private static ParticleSystem sparks;
        private static GameObject swirl;
        private static Material film;

        internal static void Update()
        {
            Sparkle();
            Vector3 head = ToyPlayer.Head;
            Vector3Int cell = VbWorld.CellAt(head);
            if (!Portal(cell))
                cell = VbWorld.CellAt(head + Vector3.down * (0.4f * ToyPlayer.Scale));
            if (!Portal(cell) || !VbPlayer.Alive)
            {
                ready = true;
                Stop();
                return;
            }
            if (!ready || VbTravel.Going)
                return;
            while (Portal(cell + Vector3Int.down))
                cell += Vector3Int.down;
            if (held == 0f)
            {
                VbSounds.Play("portal_trigger", head, 0.4f);
                // The host makes the other side if it is not there yet
                if (VbTravel.In == null)
                    VbWorld.Do(new VbAction { kind = VbAct.Apply, cell = cell, point = VbWorld.Middle(cell) });
            }
            held += Time.deltaTime;
            float stand = VbPlayer.IsCreative ? StandCreative : Stand;
            Swirl(Mathf.Clamp01(held / stand));
            if (held < stand)
                return;
            if (VbNether.It.Linked(cell) is Vector3Int to)
                VbTravel.Go(Out(to));
            else if (VbTravel.In != null)
                VbTravel.Home();
            else if (held < stand + Patience)
                return;
            else
                VbHud.Say("The portal leads nowhere");
            ready = false;
            Stop();
        }

        private static bool Portal(Vector3Int cell) => VbWorld.Block(VbWorld.Get(cell)) == VbData.Portal;

        /// <summary>In the middle of the portal with this bottom cell, as high as your head is.</summary>
        private static Vector3 Out(Vector3Int cell)
        {
            Vector3Int way = (VbWorld.Meta(VbWorld.Get(cell)) & 1) == 0 ? Vector3Int.right : new Vector3Int(0, 0, 1);
            Vector3Int first = cell, last = cell;
            while (Portal(first - way))
                first -= way;
            while (Portal(last + way))
                last += way;
            Vector3 middle = (VbWorld.Middle(first) + VbWorld.Middle(last)) * 0.5f;
            return new Vector3(middle.x, cell.y * VbWorld.Cell + 0.7f * ToyPlayer.Scale, middle.z);
        }

        private static void Swirl(float much)
        {
            if (swirl == null)
            {
                if (!VbTiles.Ready)
                    return;
                const int many = 4;
                Color32[] tile = VbTiles.Pixels(VbNether.PortalFilm);
                Texture2D picture = new Texture2D(VbTiles.Size * many * 2, VbTiles.Size * many, TextureFormat.RGBA32, false) { name = "iiMenu_VbSwirl", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
                for (int i = 0; i < many * many * 2; i++)
                    picture.SetPixels32(i % (many * 2) * VbTiles.Size, i / (many * 2) * VbTiles.Size, VbTiles.Size, VbTiles.Size, tile);
                picture.Apply(false, true);
                film = new Material(ToyPlayer.SpriteShader) { name = "iiMenu_VbSwirl", mainTexture = picture, renderQueue = 4000 };
                swirl = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                swirl.name = "iiMenu_VbSwirl";
                Object.DestroyImmediate(swirl.GetComponent<Collider>());
                swirl.transform.SetParent(ToyWorld.Root, false);
                swirl.GetComponent<Renderer>().sharedMaterial = film;
            }
            film.color = new Color(1f, 1f, 1f, much * 0.7f);
            swirl.transform.SetPositionAndRotation(ToyPlayer.Camera.position, Quaternion.Euler(Mathf.Sin(Time.time) * 20f * much, Time.time * 40f, Mathf.Cos(Time.time * 0.8f) * 20f * much));
            swirl.transform.localScale = Vector3.one * (0.5f * ToyPlayer.Scale);
        }

        private static void Stop()
        {
            held = 0f;
            if (swirl == null)
                return;
            Object.Destroy(film.mainTexture);
            Object.Destroy(film);
            Object.Destroy(swirl);
            swirl = null;
        }

        private static void Sparkle()
        {
            Vector3 head = ToyPlayer.Head;
            if (Time.time > lookAt)
            {
                lookAt = Time.time + 1.5f;
                near.Clear();
                Vector3Int at = VbWorld.ChunkOf(VbWorld.CellAt(head));
                for (int i = 0; i < 27; i++)
                    if (VbWorld.Chunks.TryGetValue(at + new Vector3Int(i % 3 - 1, i / 3 % 3 - 1, i / 9 - 1), out VbChunk chunk))
                        for (int n = 0; n < VbChunk.Cells; n++)
                            if ((byte)chunk.cells[n] == VbData.Portal && (VbWorld.Middle(chunk.CellOf(n)) - head).sqrMagnitude < See * See)
                                near.Add(chunk.CellOf(n));
            }
            if (near.Count == 0 || Time.time < sparkAt || !VbTiles.Ready)
                return;
            sparkAt = Time.time + Mathf.Max(0.03f, 0.6f / near.Count);
            Vector3Int cell = near[Random.Range(0, near.Count)];
            if (!Portal(cell))
                return;
            Vector3 middle = VbWorld.Middle(cell), along = (VbWorld.Meta(VbWorld.Get(cell)) & 1) == 0 ? Vector3.forward : Vector3.right;
            float bright = Random.Range(0.4f, 1f), side = Random.value < 0.5f ? -1f : 1f;
            // They come from around it and are pulled in
            VbMusicPlay.Puff(ref sparks, VbGear.SparkPicture, 200).Emit(new ParticleSystem.EmitParams
            {
                position = middle + along * (side * Random.Range(0.3f, 0.6f)) + Random.insideUnitSphere * 0.3f, velocity = along * (-side * 0.4f) + Random.insideUnitSphere * 0.15f,
                startLifetime = Random.Range(0.8f, 1.4f), startSize = Random.Range(0.03f, 0.06f), startColor = new Color(0.9f * bright, 0.3f * bright, bright)
            }, 1);
            if (Time.time < humAt)
                return;
            humAt = Time.time + Random.Range(6f, 12f);
            VbSounds.Play("portal", middle, 0.15f);
        }

        internal static void Disable()
        {
            Stop();
            near.Clear();
            ready = false;
            VbMusicPlay.Drop(sparks);
            sparks = null;
        }
    }
}
