/*
 * ii's Stupid Menu  Modules/Classes/Training/TrickScore.cs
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
using GorillaLocomotion;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Modules.Categories;
using System;
using TMPro;
using UnityEngine;
using TextMeshPro = TMPro.TextMeshPro;

namespace iiMenu.Modules.Classes.Training
{
    /// <summary>Shows the combo that TrickRules counts, and the ranks of others.</summary>
    public sealed class TrickScore : MonoBehaviour
    {
        private const string Tag = "TrickRank";
        private const float EndFor = 3f, TrickFor = 2f;
        public static readonly Color[] Colors = { new Color32(170, 180, 190, 255), new Color32(120, 200, 140, 255), new Color32(90, 170, 245, 255), new Color32(185, 120, 245, 255), new Color32(255, 190, 60, 255), new Color32(255, 120, 50, 255), new Color32(255, 70, 70, 255) };
        private static readonly Func<VRRig, string> textOf = TrickNet.TextOf;
        private static readonly Func<VRRig, Color> colorOf = TrickNet.ColorOf;
        private static readonly string[] sounds = { "trick", "rankup", "comboend" };
        private static TrickScore instance;

        public static bool Sounds = true;

        private readonly TrickRules rules = new TrickRules();
        private TextMeshPro rankText, scoreText;
        private string trickLine = "";
        private float trickUntil, endUntil, pop, above, aboveAt;
        private int rank = -1, best;
        private bool redraw, paused;

        public static void Enable()
        {
            TrainingKit.Warm(sounds);
            TrickNet.Enable();
            instance = new GameObject("iiMenu_TrickScore").AddComponent<TrickScore>();
            DontDestroyOnLoad(instance.gameObject);
        }

        public static void Disable()
        {
            TrickNet.Disable();
            Visual.DisableRigTags(Tag);
            if (instance != null)
                DestroyImmediate(instance.gameObject);
            instance = null;
        }

        private void OnDestroy()
        {
            if (rankText != null)
                Destroy(rankText.gameObject);
            if (scoreText != null)
                Destroy(scoreText.gameObject);
        }

        private void FixedUpdate()
        {
            if (!ToyPlayer.Ready)
                return;
            GTPlayer player = References.Player;
            float scale = Mathf.Max(ToyPlayer.Scale, 0.01f);
            Transform head = References.HeadCollider.transform;
            bool left = player.IsHandTouching(true), right = player.IsHandTouching(false);
            Vector3 body = References.BodyCollider.transform.position;
            float feet = References.BodyCollider.bounds.extents.y;
            if (Time.time > aboveAt)
            {
                aboveAt = Time.time + 0.06f;
                above = Physics.Raycast(head.position, Vector3.down, out RaycastHit ground, 40f * scale, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) ? ground.distance / scale : 40f;
            }
            bool ended = rules.Add(new TrickSample
            {
                time = Time.fixedTime, above = above, head = head.position / scale, velocity = ToyPlayer.Velocity / scale, forward = head.forward, up = head.up,
                left = left, right = right, leftNormal = Normal(player, true), rightNormal = Normal(player, false),
                standing = Physics.Raycast(body, Vector3.down, feet + 0.06f * scale, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore),
                pause = player.isClimbing || player.InWater || player.enableHoverMode || player.GravityOverrideCount > 0 || player.disableMovement
            });

            foreach (Trick trick in rules.tricks)
            {
                trickLine = $"{trick.name}  +{trick.points}";
                trickUntil = Time.time + TrickFor;
                redraw = true;
            }
            if (rules.tricks.Count > 0)
            {
                endUntil = 0f;
                if (Sounds)
                    TrainingKit.Play(rules.Rank > rank ? "rankup" : "trick", 0.4f);
                if (rules.Rank > rank)
                    pop = 1f;
                rank = rules.Rank;
                rules.tricks.Clear();
            }
            if (!ended)
                return;
            best = Mathf.Max(best, rules.Score);
            trickLine = $"{rules.Count} {(rules.Count == 1 ? "trick" : "tricks")}, best {best}";
            endUntil = Time.time + EndFor;
            Draw(rules.Score, "");
            if (Sounds)
                TrainingKit.Play("comboend", 0.35f);
            rules.EndCombo();
            rank = -1;
        }

        private static Vector3 Normal(GTPlayer player, bool left)
        {
            player.GetHandTapData(left, StiltID.None, out _, out _, out _, out _, out RaycastHit hit, out _, out _);
            return hit.normal;
        }

        private void LateUpdate()
        {
            if (!ToyPlayer.Ready)
                return;
            TrickNet.Tell(rules.Rank, rules.Score);
            Visual.RigTags(Tag, textOf, colorOf);

            bool show = rules.Count > 0 || Time.time < endUntil;
            if (!show)
            {
                if (rankText != null && rankText.gameObject.activeSelf)
                {
                    rankText.gameObject.SetActive(false);
                    scoreText.gameObject.SetActive(false);
                }
                return;
            }
            if (rules.Count > 0)
            {
                if (trickLine.Length > 0 && Time.time > trickUntil)
                {
                    trickLine = "";
                    redraw = true;
                }
                if (redraw || paused != rules.Paused)
                {
                    redraw = false;
                    paused = rules.Paused;
                    Draw(rules.Score, paused ? "Paused" : "");
                }
            }
            if (pop > 0f && rankText != null)
            {
                pop = Mathf.Max(0f, pop - Time.deltaTime * 5f);
                rankText.transform.localScale = Vector3.one * (1f + pop * 0.7f);
            }
        }

        private void Draw(int score, string note)
        {
            if (rankText == null || scoreText == null)
            {
                OnDestroy();
                rankText = TrainingKit.Hud("iiMenu_TrickRank", new Vector3(0.36f, 0.06f, 1f), 2.6f);
                scoreText = TrainingKit.Hud("iiMenu_TrickText", new Vector3(0.36f, -0.06f, 1f), 0.6f);
                scoreText.alignment = TextAlignmentOptions.Top;
            }
            rankText.gameObject.SetActive(true);
            scoreText.gameObject.SetActive(true);
            int now = TrickRules.RankOf(score);
            rankText.color = Colors[now];
            rankText.SafeSetText(TrickRules.Ranks[now]);
            scoreText.SafeSetText($"{score}\n{(note == "" ? trickLine : note)}");
        }
    }
}
