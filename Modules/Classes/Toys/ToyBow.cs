/*
 * ii's Stupid Menu  Modules/Classes/Toys/ToyBow.cs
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

using iiMenu.Modules.Classes.Minecraft;
using iiMenu.Core;
using System.Collections.Generic;
using UnityEngine;
using static iiMenu.Modules.Classes.Toys.ToyKit;

namespace iiMenu.Modules.Classes.Toys
{
    /// <summary>The bow of the Weapon Sandbox. Its limbs bend and the string follows the hand, with the same draw as the bow in Minecraft.</summary>
    public sealed class ToyBow : MonoBehaviour
    {
        /// <summary>How far the string is behind the fist when nobody pulls it. VbPlayer takes the string there.</summary>
        private const float Rest = VbPlayer.StringRest, TipHeight = 0.56f, LimbFrom = 0.11f, AutoDraw = 0.9f;
        public const int Plain = 0, Fire = 1, Rope = 2, FirstCode = 240;
        public const float ArrowLength = 0.62f;

        private static Color32 Shaft => Rgb(196, 164, 112);

        public static readonly ToyWeapon[] Arrows =
        {
            Arrow("Arrow", 1, Rgb(208, 214, 222)), Arrow("Fire Arrow", 2, Rgb(255, 132, 34)), Arrow("Rope Arrow", 3, Rgb(112, 176, 92))
        };

        private static ToyWeapon Arrow(string name, byte kind, Color32 tip) => new ToyWeapon
        {
            name = name, fire = ToyFire.Shot, sound = "twang", damage = 70, color = new Color(1f, 0.95f, 0.8f, 0.4f),
            shot = new ToyShotSpec { arrow = kind, sticky = true, gravity = 0.7f, size = 0.02f, fuse = kind == 3 ? 120f : 30f },
            build = mesh => Arrow(mesh, kind, tip)
        };

        /// <summary>The tip is at zero and the nock is behind it.</summary>
        private static void Arrow(ToyMesh mesh, byte kind, Color32 tip)
        {
            mesh.Tube(Vector3.back * ArrowLength, Vector3.back * 0.05f, 0.005f, 0.005f, Shaft, 7);
            if (kind == 2)
                mesh.Ball(Vector3.back * 0.06f, new Vector3(0.016f, 0.016f, 0.035f), Rgb(74, 54, 40), 6, 8).Ball(Vector3.back * 0.055f, new Vector3(0.012f, 0.0175f, 0.02f), tip, 6, 8, true);
            else if (kind == 3)
                for (int i = 0; i < 4; i++)
                    mesh.Tube(Vector3.back * (0.09f + i * 0.012f), Vector3.back * (0.1f + i * 0.012f), 0.014f, 0.014f, i % 2 == 0 ? tip : Rgb(84, 138, 70), 9);
            mesh.Tube(Vector3.back * 0.055f, Vector3.zero, 0.013f, 0.0005f, kind == 2 ? Rgb(120, 124, 130) : Rgb(208, 214, 222), 4);
            Color32 feather = kind == 1 ? Rgb(222, 74, 62) : tip;
            for (int i = 0; i < 3; i++)
                mesh.At(Vector3.zero, new Vector3(0f, 0f, i * 120f)).Plate(new[] { new Vector2(-ArrowLength + 0.02f, 0.004f), new Vector2(-ArrowLength + 0.01f, 0.026f), new Vector2(-ArrowLength + 0.04f, 0.028f), new Vector2(-ArrowLength + 0.12f, 0.004f) }, 0.0015f, feather);
            mesh.At(Vector3.zero);
        }

        /// <summary>The bow without its string. +Z is where it shoots and the fist is at zero.</summary>
        public static void Build(ToyMesh mesh)
        {
            Color32 wood = Rgb(132, 78, 44), light = Rgb(178, 118, 66), leather = Rgb(66, 44, 34), horn = Rgb(226, 212, 184);
            mesh.Tube(Vector3.down * 0.06f, Vector3.up * 0.06f, 0.018f, 0.018f, leather, 10);
            for (int i = 0; i < 5; i++)
                mesh.Tube(Vector3.up * (-0.05f + i * 0.025f), Vector3.up * (-0.046f + i * 0.025f), 0.0192f, 0.0192f, Rgb(98, 66, 48), 10);
            mesh.Box(new Vector3(0.019f, 0.063f, 0.004f), new Vector3(0.016f, 0.006f, 0.016f), horn);
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 last = Curve(0f);
                last.y *= side;
                for (int i = 1; i <= 9; i++)
                {
                    Vector3 next = Curve(i / 9f);
                    next.y *= side;
                    float thick = Mathf.Lerp(0.017f, 0.008f, (i - 1) / 8f), thin = Mathf.Lerp(0.017f, 0.008f, i / 9f);
                    mesh.Tube(last, next, thick, thin, i < 3 ? light : wood, 8);
                    last = next;
                }
                mesh.Ball(last, Vector3.one * 0.011f, horn, 5, 8);
                Vector3 band = Curve(0.32f);
                band.y *= side;
                mesh.Tube(band + Vector3.down * 0.008f, band + Vector3.up * 0.008f, 0.0165f, 0.0165f, leather, 9);
            }
        }

        /// <summary>The upper limb, from the grip to the tip that holds the string.</summary>
        private static Vector3 Curve(float along) => new Vector3(0f, Mathf.Lerp(0.055f, TipHeight, along), 0.05f * Mathf.Sin(along * Mathf.PI * 0.75f) - Rest * Mathf.Pow(along, 2.2f));

        private Mesh mesh;
        private Vector3[] straight, curved;
        private Transform[] strings;
        private GameObject[] arrows;
        private float shown = -1f;
        private Vector3 shownAt;
        private int shownArrow = -2;

        /// <summary>How far the string is back for someone who only hears that it is pulled.</summary>
        private float guessed;

        public static void Dress(GameObject model)
        {
            ToyBow bow = model.AddComponent<ToyBow>();
            ToyMesh look = new ToyMesh();
            Build(look);
            bow.mesh = look.Build(true);
            OwnedAssets.Track(model, bow.mesh);
            model.GetComponent<MeshFilter>().sharedMesh = bow.mesh;
            bow.straight = bow.mesh.vertices;
            bow.curved = new Vector3[bow.straight.Length];
            bow.strings = new Transform[2];
            bow.arrows = new GameObject[Arrows.Length];
            for (int i = 0; i < 2; i++)
                bow.strings[i] = new ToyMesh().Tube(Vector3.zero, Vector3.forward, 0.0022f, 0.0022f, Rgb(240, 236, 224), 5, caps: false).Make("String", model.transform).transform;
            for (int i = 0; i < Arrows.Length; i++)
            {
                ToyMesh arrow = new ToyMesh();
                Arrows[i].build(arrow);
                bow.arrows[i] = arrow.Make("Arrow", model.transform);
                bow.arrows[i].SetActive(false);
            }
            bow.Pull(0f, Vector3.back * Rest, -1);
        }

        private static Vector3 Limb(Vector3 point, float pull)
        {
            float far = Mathf.Abs(point.y) - LimbFrom;
            if (far <= 0f)
                return point;
            float turn = Mathf.Min(1f, far / 0.35f) * pull * 0.42f, sin = Mathf.Sin(turn), cos = Mathf.Cos(turn);
            return new Vector3(point.x, Mathf.Sign(point.y) * (LimbFrom + far * cos + point.z * sin), point.z * cos - far * sin);
        }

        /// <summary>Bends it. The point is where the string is held, in the space of the bow.</summary>
        public void Pull(float pull, Vector3 to, int arrow)
        {
            if (arrow != shownArrow)
            {
                shownArrow = arrow;
                for (int i = 0; i < arrows.Length; i++)
                    arrows[i].SetActive(i == arrow);
            }
            if (pull == shown && to == shownAt)
                return;
            (shown, shownAt) = (pull, to);
            for (int i = 0; i < straight.Length; i++)
                curved[i] = Limb(straight[i], pull);
            mesh.SetVertices(curved);
            Vector3 tip = Curve(1f);
            for (int i = 0; i < 2; i++)
            {
                Vector3 end = Limb(i == 0 ? tip : new Vector3(tip.x, -tip.y, tip.z), pull), way = end - to;
                strings[i].localPosition = to;
                strings[i].localRotation = Quaternion.LookRotation(way, Vector3.right);
                strings[i].localScale = new Vector3(1f, 1f, way.magnitude);
            }
            if (arrow >= 0)
            {
                arrows[arrow].transform.localPosition = to + Vector3.forward * ArrowLength;
                arrows[arrow].transform.localRotation = Quaternion.identity;
            }
        }

        /// <summary>The bow of somebody else, who only says whether it is drawn.</summary>
        public void Guess(bool drawn, float delta)
        {
            guessed = Mathf.MoveTowards(guessed, drawn ? 0.8f : 0f, delta * (drawn ? 2.5f : 12f));
            Pull(guessed, Vector3.back * Mathf.Lerp(Rest, VbPlayer.FullPull, guessed), drawn ? Plain : -1);
        }

        #region Drawing

        /// <summary>The draw of one hand that holds a bow.</summary>
        public sealed class Draw
        {
            private readonly bool left;
            private bool strung, auto, had;
            private float from, pulled;
            private int notch, arrow;

            public Draw(bool left) => this.left = left;

            public bool Drawn => strung || auto;

            public void Stop()
            {
                if (strung)
                    ToyGrab.Busy[left ? 1 : 0] = false;
                strung = auto = had = false;
                pulled = 0f;
            }

            /// <summary>The other hand takes the string with grip or trigger. Holding the trigger of the bow hand also pulls it, for one hand and for desktop.</summary>
            public void Update(ToyBow bow, Vector3 hand, Quaternion rotation, bool trigger, bool change, float scale, float delta)
            {
                ToyPlayer.Hand(!left, out Vector3 other, out _);
                bool hold = ToyPlayer.Grip(!left) || ToyPlayer.Trigger(!left), pressed = hold && !had;
                had = hold;
                Vector3 way = rotation * Vector3.forward;
                if (change && !Drawn)
                {
                    arrow = (arrow + 1) % Arrows.Length;
                    ToyWorld.Say(hand + Vector3.up * (0.16f * scale), Arrows[arrow].name, Color.white, 0.35f);
                    ToyWorld.Play("click", hand, 0.5f);
                }
                if (!Drawn && pressed && !ToyGrab.Busy[left ? 1 : 0] && VbPlayer.AtString(hand, rotation, other, scale, out from))
                {
                    strung = ToyGrab.Busy[left ? 1 : 0] = true;
                    Nock(hand);
                }
                else if (!Drawn && trigger)
                {
                    auto = true;
                    Nock(hand);
                }

                float before = pulled;
                bool let = false;
                if (strung)
                {
                    if (hold)
                        pulled = VbPlayer.Pull(hand, rotation, other, scale, from, out way);
                    else
                    {
                        VbPlayer.Pull(hand, rotation, other, scale, from, out way);
                        let = true;
                    }
                }
                else if (auto)
                {
                    if (trigger)
                        pulled = Mathf.Min(1f, pulled + delta / AutoDraw);
                    else
                        let = true;
                    other = hand - way * (Mathf.Lerp(Rest, VbPlayer.FullPull, pulled) * scale);
                }

                if (Drawn)
                    bow.transform.rotation = Quaternion.FromToRotation(rotation * Vector3.forward, way) * rotation;
                if ((int)(pulled * 8f) > notch)
                {
                    ToyPlayer.Vibrate(auto ? left : !left, 0.15f + 0.35f * pulled, 0.03f);
                    if (before < 0.5f && pulled >= 0.5f)
                        ToyWorld.Play("stretch", hand, 0.15f, 1.5f);
                }
                notch = (int)(pulled * 8f);

                if (let)
                {
                    float power = pulled;
                    Vector3 tip = bow.transform.TransformPoint(Vector3.forward * (ArrowLength - VbPlayer.FullPull * power));
                    Stop();
                    if (power >= VbPlayer.LeastPull)
                        Loose(hand, tip, way, power, scale);
                    notch = 0;
                }
                Vector3 to = Drawn ? Vector3.Lerp(Vector3.back * Rest, bow.transform.InverseTransformPoint(other), pulled / VbPlayer.LeastPull) : Vector3.back * Rest;
                bow.Pull(pulled, to, Drawn ? arrow : -1);
            }

            private void Nock(Vector3 hand)
            {
                pulled = 0f;
                notch = 0;
                ToyWorld.Play("click", hand, 0.3f, 1.5f);
                ToyPlayer.Vibrate(!left, 0.4f, 0.04f);
            }

            private void Loose(Vector3 hand, Vector3 tip, Vector3 way, float power, float scale)
            {
                if (Physics.Linecast(hand, tip, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                    tip = hand;
                ToyWorld.Play("twang", hand, 0.6f, 0.9f + power * 0.4f);
                ToyWorld.Play("swing", tip, 0.3f * power, 1.7f);
                ToyShots.Launch(Arrows[arrow], tip, Quaternion.LookRotation(way), way * (9f + 27f * power) * Mathf.Sqrt(Mathf.Max(0.2f, scale)) + ToyPlayer.Velocity * 0.5f, scale);
                ToyPlayer.Vibrate(true, 0.8f, 0.07f);
                ToyPlayer.Vibrate(false, 0.8f, 0.07f);
            }
        }

        #endregion
    }

    /// <summary>The ropes that hang from rope arrows. You climb one by holding it, and only your own hands can do that.</summary>
    public static class ToyRopes
    {
        private const float Longest = 14f;
        private static readonly List<(Transform top, float length)> ropes = new List<(Transform, float)>();
        private static readonly bool[] climbing = new bool[2], had = new bool[2];
        private static readonly Vector3[] grabbed = new Vector3[2];

        public static void Hang(GameObject arrow, Vector3 tail)
        {
            float length = Physics.Raycast(tail, Vector3.down, out RaycastHit floor, Longest, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) ? floor.distance - 0.05f : Longest;
            if (length < 0.5f)
                return;
            ToyMesh mesh = new ToyMesh();
            Color32 light = Rgb(206, 176, 120), dark = Rgb(168, 136, 86);
            int parts = Mathf.CeilToInt(length / 0.12f);
            for (int i = 0; i < parts; i++)
            {
                float from = length * i / parts, to = length * (i + 1) / parts;
                Vector3 Sway(float at) => Quaternion.Euler(0f, at * 420f, 0f) * Vector3.forward * 0.004f + Vector3.down * at;
                mesh.Tube(Sway(from), Sway(to), 0.016f, 0.016f, i % 2 == 0 ? light : dark, 6, caps: false);
            }
            mesh.Ball(Vector3.down * (length - 0.03f), new Vector3(0.03f, 0.035f, 0.03f), dark, 6, 8);
            GameObject rope = mesh.Make("Rope", ToyWorld.Root);
            rope.transform.position = tail;
            // It goes away with its arrow
            rope.transform.SetParent(arrow.transform, true);
            ropes.Add((rope.transform, length));
        }

        /// <summary>The closest place on a rope to a hand, or nothing when it is out of reach.</summary>
        private static bool At(Vector3 hand, float scale)
        {
            foreach ((Transform top, float length) in ropes)
            {
                if (top == null)
                    continue;
                Vector3 from = top.position;
                float down = Mathf.Clamp(from.y - hand.y, 0f, length);
                if ((from + Vector3.down * down - hand).sqrMagnitude < 0.0225f * Mathf.Max(1f, scale * scale))
                    return true;
            }
            return false;
        }

        public static void Update()
        {
            for (int i = ropes.Count - 1; i >= 0; i--)
                if (ropes[i].top == null)
                    ropes.RemoveAt(i);
            if (ropes.Count == 0)
            {
                Stop();
                return;
            }
            Vector3 pull = Vector3.zero;
            int holds = 0;
            for (int i = 0; i < 2; i++)
            {
                ToyPlayer.Hand(i == 0, out Vector3 hand, out _);
                bool grip = ToyPlayer.Grip(i == 0);
                if (!climbing[i] && grip && !had[i] && !ToyGrab.Busy[i] && At(hand, ToyPlayer.Scale))
                {
                    climbing[i] = ToyGrab.Busy[i] = true;
                    grabbed[i] = hand;
                    ToyPlayer.Vibrate(i == 0, 0.5f, 0.05f);
                }
                else if (climbing[i] && (!grip || (hand - grabbed[i]).sqrMagnitude > 1f))
                    climbing[i] = ToyGrab.Busy[i] = false;
                had[i] = grip;
                if (!climbing[i])
                    continue;
                // The body goes the other way, so the hand stays where it took hold
                pull += (grabbed[i] - hand) * 18f;
                holds++;
            }
            if (holds > 0)
                References.Rigidbody.linearVelocity = Vector3.ClampMagnitude(pull / holds, 7f);
        }

        public static void Stop()
        {
            for (int i = 0; i < 2; i++)
                if (climbing[i])
                    climbing[i] = ToyGrab.Busy[i] = false;
        }

        public static void Forget()
        {
            Stop();
            ropes.Clear();
        }
    }
}
