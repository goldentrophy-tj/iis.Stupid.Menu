/*
 * ii's Stupid Menu  Modules/Classes/Challenge/ChallengeMode.cs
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
using System.Collections.Generic;
using System.Linq;
using System.Text;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Interface;
using UnityEngine;

namespace iiMenu.Modules.Classes.Challenge
{
    /// <summary>Changes one more thing every time you are tagged, jump, die, or a minute goes by.</summary>
    public static class ChallengeMode
    {
        private const string Owner = "challenge";
        private const int RandomAtOnce = 5;
        // Someone who joins an infection round is made a tagger, and that is not a tag
        private const float JoinGrace = 3f;

        public static readonly string[] StyleNames = { "Faster", "More Realistic", "Smaller", "Bigger", "Random" };
        public static readonly string[] TriggerNames = { "Tag", "Jump", "Minute", "Death" };
        private static readonly string[] counted = { "Tags", "Jumps", "Minutes", "Deaths" };

        private static int style, trigger;
        public static bool On { get; private set; }
        private static int count;
        // One entry for every step, null when a step could not change anything
        private static readonly List<Effect> steps = new List<Effect>();

        public static void SetStyle(int index)
        {
            if (style == index) return;
            style = index;
            Reset(false);
        }

        public static void SetTrigger(int index)
        {
            if (trigger == index) return;
            trigger = index;
            Reset(false);
        }

        public static void Enable()
        {
            On = true;
            Reset(false);
        }

        public static void Update()
        {
            ChallengeEffects.Update();
            if (Triggered()) Step();
            EffectBoard.Update();
        }

        public static void Disable()
        {
            Reset(false);
            On = false;
            EffectBoard.Changed();
        }

        #region Steps

        private static Effect Grower => style switch { 0 => ChallengeEffects.Faster, 2 => ChallengeEffects.Smaller, 3 => ChallengeEffects.Bigger, _ => null };

        private static float Strength => style switch
        {
            0 => Mathf.Min(1f + 0.1f * count, 2f),
            2 => Mathf.Max(Mathf.Pow(0.88f, count), 0.2f),
            _ => Mathf.Min(Mathf.Pow(1.12f, count), 3f)
        };

        private static void Step()
        {
            count++;
            if (Grower == null)
            {
                // What you turned off by hand stays off
                for (int i = 0; i < steps.Count; i++)
                    if (Wanted(i) && steps[i] != null && !steps[i].HeldBy(Owner)) steps[i] = null;

                steps.Add(style == 1
                    ? ChallengeEffects.Realistic.FirstOrDefault(effect => effect.Ready(ChallengeEffects.Runner.all, Time.unscaledTime))
                    : ChallengeEffects.Pick(steps.Skip(steps.Count - RandomAtOnce).ToList()));
            }
            Apply();
        }

        private static bool Wanted(int step) => style == 1 || step >= steps.Count - RandomAtOnce;

        private static void Apply()
        {
            float now = Time.unscaledTime;
            EffectRunner runner = ChallengeEffects.Runner;
            EffectBoard.Changed();

            if (Grower is Effect grower)
            {
                grower.amount = count > 0 ? Strength : grower.normal;
                if (count == 0) runner.Stop(grower, Owner, now);
                else if (!grower.HeldBy(Owner)) runner.Start(grower, Owner, now);
                return;
            }

            foreach (Effect effect in runner.all)
                if (effect.HeldBy(Owner) && !Enumerable.Range(0, steps.Count).Any(i => Wanted(i) && steps[i] == effect))
                    runner.Stop(effect, Owner, now);
            for (int i = 0; i < steps.Count; i++)
                if (Wanted(i) && steps[i] != null && !steps[i].HeldBy(Owner))
                    runner.Start(steps[i], Owner, now);
        }

        public static void Undo()
        {
            if (!On || count == 0)
            {
                Notifications.SendFormat("red", "CHALLENGE", On ? "There is nothing to undo." : "Turn on Challenge Mode first.");
                return;
            }

            count--;
            if (steps.Count > 0) steps.RemoveAt(steps.Count - 1);
            Apply();
        }

        public static void Reset() => Reset(true);

        public static void Reset(bool tell)
        {
            count = 0;
            steps.Clear();
            foreach (Effect effect in new[] { ChallengeEffects.Faster, ChallengeEffects.Smaller, ChallengeEffects.Bigger })
                effect.amount = effect.normal;
            ChallengeEffects.Release(Owner);

            nextMinute = Time.unscaledTime + 60f;
            quietUntil = Time.unscaledTime + JoinGrace;
            EffectBoard.Changed();
            if (tell) Notifications.SendFormat("green", "CHALLENGE", "Started again from zero.");
        }

        #endregion

        #region Triggers

        private static bool wasTagged, wasGrounded, wasAlive, wasInRoom;
        private static float nextMinute, quietUntil, nextJump;

        private static bool Triggered()
        {
            float now = Time.unscaledTime;
            bool inRoom = Networking.InRoom;
            if (inRoom && !wasInRoom) quietUntil = now + JoinGrace;
            wasInRoom = inRoom;

            switch (trigger)
            {
                case 0:
                    bool tagged = inRoom && References.LocalRig.IsTagged();
                    bool caught = tagged && !wasTagged && now >= quietUntil;
                    wasTagged = tagged;
                    return caught;
                case 1:
                    bool grounded = References.Player.IsHandTouching(true) || References.Player.IsHandTouching(false) || References.Tagger.IsGrounded();
                    bool jumped = wasGrounded && !grounded && now >= nextJump && References.Rigidbody.linearVelocity.y > 1.5f * References.Player.scale;
                    wasGrounded = grounded;
                    if (jumped) nextJump = now + 0.4f;
                    return jumped;
                case 2:
                    if (now < nextMinute) return false;
                    nextMinute = now + 60f;
                    return true;
                default:
                    bool alive = !Fort.Health || Fort.Alive;
                    bool died = wasAlive && !alive;
                    wasAlive = alive;
                    return died;
            }
        }

        #endregion

        public static void Describe(StringBuilder text)
        {
            text.Append("<b>Challenge</b>  ").Append(counted[trigger]).Append(": ").Append(count);
            if (count > 0 && Grower != null)
                text.Append("  ").Append(style == 0 ? "Speed" : "Size").Append(": ").Append(Mathf.RoundToInt(Strength * 100f)).Append('%');
            text.Append('\n');
        }
    }
}
