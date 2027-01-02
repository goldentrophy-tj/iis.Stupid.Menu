/*
 * ii's Stupid Menu  Modules/Classes/Training/HitMarks.cs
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

using iiMenu.Modules.Classes.Lighting;
using iiMenu.Modules.Classes.Toys;
using iiMenu.Core;
using iiMenu.Extensions;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using TextMeshPro = TMPro.TextMeshPro;

namespace iiMenu.Modules.Classes.Training
{
    /// <summary>A cross and a tick where your toy weapons hit, and a text for several tags in a row.</summary>
    public sealed class HitMarks : MonoBehaviour
    {
        private const float Life = 0.35f, Strong = 60f, Together = 0.7f, Again = 2f, StreakLife = 2.2f;
        private static readonly string[] names = { "Double Tag", "Triple Tag", "Quad Tag", "Five In A Row" };
        private static HitMarks instance;

        public static float StreakSeconds = 12f;
        public static bool Marks = true, Streaks = true, Sounds = true;
        /// <summary>Set while a hit is handled that isn't yours, or that already has its mark.</summary>
        public static bool Skip;

        private sealed class Mark
        {
            public Transform transform;
            public MeshRenderer renderer;
            public float age = Life, damage;
            public Vector3 point;
            public bool number, fresh;
        }

        private readonly Mark[] marks = new Mark[12];
        private readonly Dictionary<int, float> tagged = new Dictionary<int, float>();
        private MaterialPropertyBlock paint;
        private TextMeshPro streakText;
        private int next, streak;
        private float lastTag = -99f, streakAge = StreakLife, soundAt;

        public static void Enable()
        {
            TrainingKit.Warm("hit", "hitstrong", "streak2", "streak3", "streak4", "streak5", "streak6");
            instance = new GameObject("iiMenu_HitMarks").AddComponent<HitMarks>();
            DontDestroyOnLoad(instance.gameObject);
        }

        public static void Disable()
        {
            if (instance != null)
                DestroyImmediate(instance.gameObject);
            instance = null;
        }

        private void Awake()
        {
            paint = new MaterialPropertyBlock();
            Mesh mesh = Cross();
            // Shows through what it hit, and multiplies with the colors of the mesh
            Material material = new Material(GameObj.FindShader("GUI/Text Shader"));
            OwnedAssets.Track(gameObject, mesh);
            OwnedAssets.Track(gameObject, material);
            for (int i = 0; i < marks.Length; i++)
            {
                GameObject holder = new GameObject("Mark") { layer = LightingPass.OverlayLayer };
                holder.transform.SetParent(transform, false);
                holder.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer renderer = holder.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.enabled = false;
                marks[i] = new Mark { transform = holder.transform, renderer = renderer };
            }
        }

        private void OnDestroy()
        {
            if (streakText != null)
                Destroy(streakText.gameObject);
        }

        private static Mesh Cross()
        {
            List<Vector3> points = new List<Vector3>();
            List<Color32> colors = new List<Color32>();
            List<int> triangles = new List<int>();
            for (int layer = 0; layer < 2; layer++)
                for (int arm = 0; arm < 4; arm++)
                {
                    float edge = layer == 0 ? 0.05f : 0f, half = 0.045f + edge;
                    Vector3 way = Quaternion.Euler(0f, 0f, 45f + arm * 90f) * Vector3.right, side = new Vector3(-way.y, way.x) * half;
                    Vector3 from = way * (0.24f - edge), to = way * (0.7f + edge);
                    int start = points.Count;
                    points.AddRange(new[] { from - side, from + side, to + side, to - side });
                    for (int i = 0; i < 4; i++)
                        colors.Add(layer == 0 ? new Color32(0, 0, 0, 190) : new Color32(255, 255, 255, 255));
                    triangles.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
                }
            Mesh mesh = new Mesh { name = "iiMenu_HitMark" };
            mesh.SetVertices(points);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <param name="number">Also shows the damage, for targets that don't do so themselves.</param>
        public static void Hit(Vector3 point, float damage, bool number = false)
        {
            if (instance == null || !Marks || Skip || !(damage > 0f) || !ToyPlayer.Ready)
                return;
            // The pellets of one shot share a mark
            foreach (Mark one in instance.marks)
                if (one.fresh && (one.point - point).sqrMagnitude < Together * Together)
                {
                    one.damage += damage;
                    one.number &= number;
                    return;
                }
            Mark mark = instance.marks[instance.next++ % instance.marks.Length];
            (mark.point, mark.damage, mark.number, mark.fresh, mark.age) = (point, damage, number, true, 0f);
        }

        /// <summary>Call when you tagged someone, or a test dummy with an actor number of its own.</summary>
        public static void Tagged(int actor)
        {
            if (instance != null && Streaks)
                instance.AddTag(actor);
        }

        private void AddTag(int actor)
        {
            float now = Time.time;
            if (tagged.TryGetValue(actor, out float before) && now < before + Again)
                return;
            tagged[actor] = now;
            streak = now > lastTag + StreakSeconds ? 1 : streak + 1;
            lastTag = now;
            if (streak < 2 || !ToyPlayer.Ready)
                return;
            if (streakText == null)
                streakText = TrainingKit.Hud("iiMenu_TagStreak", new Vector3(0f, 0.16f, 1f), 1.3f);
            streakText.SafeSetText(streak - 2 < names.Length ? names[streak - 2] : $"{streak} In A Row");
            streakText.gameObject.SetActive(true);
            streakAge = 0f;
            if (Sounds)
                TrainingKit.Play("streak" + Mathf.Min(streak, 6), 0.5f);
        }

        private void LateUpdate()
        {
            if (!ToyPlayer.Ready)
                return;
            Transform eye = ToyPlayer.Camera;
            foreach (Mark mark in marks)
            {
                if (mark.age >= Life)
                    continue;
                if (mark.fresh)
                    Begin(mark);
                mark.age += Time.deltaTime;
                mark.renderer.enabled = mark.age < Life;
                if (mark.age >= Life)
                    continue;
                float done = mark.age / Life;
                Vector3 away = mark.point - eye.position;
                // The same size in your view at any distance
                mark.transform.SetPositionAndRotation(mark.point, Quaternion.LookRotation(away.sqrMagnitude > 0.0001f ? away : eye.forward, eye.up));
                mark.transform.localScale = Vector3.one * (Mathf.Max(away.magnitude, 0.3f * ToyPlayer.Scale) * 0.045f * (1f + 0.5f * Mathf.Clamp01(1f - done * 4f)));
                Color color = mark.damage >= Strong ? new Color32(255, 90, 60, 255) : new Color32(255, 255, 255, 255);
                color.a = Mathf.Clamp01((1f - done) * 2.5f);
                paint.SetColor("_Color", color);
                mark.renderer.SetPropertyBlock(paint);
            }

            if (streakAge >= StreakLife || streakText == null)
                return;
            streakAge += Time.deltaTime;
            if (streakAge >= StreakLife)
            {
                streakText.gameObject.SetActive(false);
                return;
            }
            streakText.transform.localScale = Vector3.one * (1f + 0.6f * Mathf.Clamp01(1f - streakAge * 6f));
            streakText.alpha = Mathf.Clamp01((StreakLife - streakAge) * 2f);
        }

        private void Begin(Mark mark)
        {
            mark.fresh = false;
            if (mark.number && ToyWorld.Exists)
                ToyWorld.Say(mark.point + Vector3.up * 0.2f, Mathf.Max(1, Mathf.RoundToInt(mark.damage)).ToString(), Color.white);
            if (!Sounds || Time.time < soundAt)
                return;
            soundAt = Time.time + 0.05f;
            TrainingKit.Play(mark.damage >= Strong ? "hitstrong" : "hit", 0.35f);
        }
    }
}
