/*
 * ii's Stupid Menu  Libraries/Interface/BoardFinder.cs
 * A mod menu for Gorilla Tag with over 2000+ mods
 *
 * Copyright (C) 2026  Goldentrophy Software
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

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using Valve.Newtonsoft.Json;
using Logs = iiMenu.Core.Logs;

namespace iiMenu.Libraries.Interface
{
    /// <summary>
    /// Finds the forest and stump leaderboard boards by geometry fingerprint instead of
    /// child index, since rebuilds rename and reorder the UnityTempFile objects. Baked
    /// default first, then a verified user store, then the legacy index (never saved).
    /// </summary>
    public static class BoardFinder
    {
        [Serializable]
        public class Fingerprint
        {
            public float cx, cy, cz;
            public float sx, sy, sz;
            public int vertexCount;
            public float uvMinX, uvMinY, uvMaxX, uvMaxY;
            public bool valid;
        }

        // Baked from the live game; update from LogCandidates output after a game update.
        private static readonly Fingerprint BakedForest = new Fingerprint
        {
            cx = -61.309f, cy = 3.692f, cz = -60.696f,
            sx = 2.256f, sy = 2.251f, sz = 1.514f,
            vertexCount = 532,
            uvMinX = 0f, uvMinY = 0f, uvMaxX = 0f, uvMaxY = 0f,
            valid = true
        };

        private static readonly Fingerprint BakedStump = new Fingerprint
        {
            cx = -68.455f, cy = 11.956f, cz = -80.947f,
            sx = 2.189f, sy = 1.053f, sz = 1.682f,
            vertexCount = 39,
            uvMinX = 0f, uvMinY = 0f, uvMaxX = 0f, uvMaxY = 0f,
            valid = true
        };

        [Serializable]
        private class Store
        {
            public Fingerprint forest;
            public Fingerprint stump;
        }

        private static string FilePath => $"{PluginInfo.BaseDirectory}/BoardFingerprints.json";

        private static Store store;

        private static Store Load()
        {
            if (store != null)
                return store;

            try
            {
                if (File.Exists(FilePath))
                    store = JsonConvert.DeserializeObject<Store>(File.ReadAllText(FilePath));
            }
            catch (Exception e)
            {
                Logs.LogWarning($"Could not read board fingerprints: {e.Message}");
            }

            return store ?? (store = new Store());
        }

        private static void Save()
        {
            try
            {
                Directory.CreateDirectory(PluginInfo.BaseDirectory);
                File.WriteAllText(FilePath, JsonConvert.SerializeObject(store ?? new Store(), Formatting.Indented));
            }
            catch (Exception e)
            {
                Logs.LogWarning($"Could not save board fingerprints: {e.Message}");
            }
        }

        private static Fingerprint Baked(string scene) => scene == "forest" ? BakedForest : BakedStump;

        /// <summary>Builds a fingerprint from a board object's renderer bounds and mesh.</summary>
        public static Fingerprint Capture(GameObject board)
        {
            Fingerprint fp = new Fingerprint();
            if (board == null)
                return fp;

            Renderer renderer = board.GetComponent<Renderer>();
            if (renderer != null)
            {
                Bounds b = renderer.bounds;
                fp.cx = b.center.x; fp.cy = b.center.y; fp.cz = b.center.z;
                fp.sx = b.size.x; fp.sy = b.size.y; fp.sz = b.size.z;
            }

            Mesh mesh = null;
            MeshFilter filter = board.GetComponent<MeshFilter>();
            if (filter != null)
                mesh = filter.sharedMesh;
            else
            {
                SkinnedMeshRenderer skinned = board.GetComponent<SkinnedMeshRenderer>();
                if (skinned != null)
                    mesh = skinned.sharedMesh;
            }

            if (mesh != null)
            {
                fp.vertexCount = mesh.vertexCount;
                Vector2[] uvs = mesh.uv;
                if (uvs != null && uvs.Length > 0)
                {
                    float minX = float.MaxValue, minY = float.MaxValue;
                    float maxX = float.MinValue, maxY = float.MinValue;
                    for (int i = 0; i < uvs.Length; i++)
                    {
                        if (uvs[i].x < minX) minX = uvs[i].x;
                        if (uvs[i].y < minY) minY = uvs[i].y;
                        if (uvs[i].x > maxX) maxX = uvs[i].x;
                        if (uvs[i].y > maxY) maxY = uvs[i].y;
                    }
                    fp.uvMinX = minX; fp.uvMinY = minY;
                    fp.uvMaxX = maxX; fp.uvMaxY = maxY;
                }
            }

            fp.valid = true;
            return fp;
        }

        /// <summary>Scores a candidate against a fingerprint; lower is better.</summary>
        private static float Score(Fingerprint want, Fingerprint got)
        {
            float centerDist = Mathf.Sqrt(
                (want.cx - got.cx) * (want.cx - got.cx) +
                (want.cy - got.cy) * (want.cy - got.cy) +
                (want.cz - got.cz) * (want.cz - got.cz));

            float sizeDist = Mathf.Sqrt(
                (want.sx - got.sx) * (want.sx - got.sx) +
                (want.sy - got.sy) * (want.sy - got.sy) +
                (want.sz - got.sz) * (want.sz - got.sz));

            float vertexDist = Mathf.Abs(want.vertexCount - got.vertexCount) / 1000f;

            float uvDist = Mathf.Sqrt(
                (want.uvMinX - got.uvMinX) * (want.uvMinX - got.uvMinX) +
                (want.uvMinY - got.uvMinY) * (want.uvMinY - got.uvMinY) +
                (want.uvMaxX - got.uvMaxX) * (want.uvMaxX - got.uvMaxX) +
                (want.uvMaxY - got.uvMaxY) * (want.uvMaxY - got.uvMaxY));

            return centerDist * 4f + sizeDist * 2f + vertexDist + uvDist * 0.5f;
        }

        // Below this distance a match counts as "not found" and the caller falls back.
        private const float MatchThreshold = 3f;

        private static GameObject Best(List<GameObject> candidates, Fingerprint want, out float bestScore)
        {
            GameObject best = null;
            bestScore = float.MaxValue;

            if (want == null || !want.valid)
                return null;

            for (int i = 0; i < candidates.Count; i++)
            {
                GameObject candidate = candidates[i];
                if (candidate == null)
                    continue;

                float score = Score(want, Capture(candidate));
                if (score < bestScore)
                {
                    bestScore = score;
                    best = candidate;
                }
            }

            return best;
        }

        /// <summary>Returns the best-matching candidate for the scene, or null.</summary>
        public static GameObject Match(List<GameObject> candidates, string scene)
        {
            if (candidates == null || candidates.Count == 0)
                return null;

            GameObject best = Best(candidates, Baked(scene), out float bakedScore);
            if (best != null && bakedScore <= MatchThreshold)
                return best;

            Fingerprint user = scene == "forest" ? Load().forest : Load().stump;
            best = Best(candidates, user, out float userScore);
            if (best != null && userScore <= MatchThreshold)
                return best;

            return null;
        }

        /// <summary>Saves the board only if it agrees with the baked default; returns whether saved.</summary>
        public static bool RememberVerified(GameObject board, string scene)
        {
            if (board == null)
                return false;

            Fingerprint baked = Baked(scene);
            if (baked == null || !baked.valid)
                return false;

            Fingerprint fp = Capture(board);
            if (!fp.valid || Score(baked, fp) > MatchThreshold)
                return false;

            Store s = Load();
            if (scene == "forest") s.forest = fp;
            else s.stump = fp;
            Save();
            return true;
        }

        /// <summary>Logs every candidate's fingerprint so new values can be baked in.</summary>
        public static void LogCandidates(List<GameObject> candidates, string scene)
        {
            if (candidates == null)
                return;

            StringBuilder sb = new StringBuilder();
            sb.AppendLine($"BoardFinder: {scene} has {candidates.Count} UnityTempFile candidates");

            for (int i = 0; i < candidates.Count; i++)
            {
                GameObject c = candidates[i];
                if (c == null)
                {
                    sb.AppendLine($"  [{i}] null");
                    continue;
                }

                Fingerprint fp = Capture(c);
                sb.AppendLine($"  [{i}] {c.name}");
                sb.AppendLine($"      center=({fp.cx:0.###},{fp.cy:0.###},{fp.cz:0.###}) size=({fp.sx:0.###},{fp.sy:0.###},{fp.sz:0.###})");
                sb.AppendLine($"      verts={fp.vertexCount} uv=({fp.uvMinX:0.###},{fp.uvMinY:0.###})-({fp.uvMaxX:0.###},{fp.uvMaxY:0.###})");
            }

            Logs.Log(sb.ToString());
        }
    }
}
