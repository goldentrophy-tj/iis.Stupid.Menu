/*
 * ii's Stupid Menu  Modules/Classes/Gore/GoreTags.cs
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
using GorillaGameModes;
using iiMenu.Core;
using iiMenu.Extensions;
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes.Gore
{
    /// <summary>How long a tagged player may stay hidden.</summary>
    public sealed class TagClock
    {
        public const float Seconds = 8f, Near = 2f, CameBack = 1f;

        private readonly float until;
        private float farthest;

        public TagClock(float now) => until = now + Seconds;

        public bool Running(float now) => now < until;

        public bool Over(float now, float distance)
        {
            farthest = Math.Max(farthest, distance);
            return !Running(now) || distance < Near && farthest - distance > CameBack;
        }
    }

    public static class TagRip
    {
        private const int Most = 4;
        private const float ReportSeconds = 3f, LookEvery = 0.25f, FarHand = 2f;

        private sealed class Report
        {
            public NetPlayer Player;
            public VRRig Rig;
            public Material[] Fur;
            public float Until;
        }

        private sealed class Gone
        {
            public int Id;
            public NetPlayer Player;
            public VRRig Rig;
            public TagClock Clock;
            public float LookAt;
            public readonly List<Renderer> Parts = new List<Renderer>();
        }

        public static bool On;

        private static readonly List<Report> reports = new List<Report>();
        private static readonly List<Gone> all = new List<Gone>();
        private static readonly List<Renderer> off = new List<Renderer>();
        private static int lastId;
        private static bool hooked;

        public static bool Has(VRRig rig)
        {
            foreach (Gone gone in all)
                if (gone.Rig == rig) return true;
            return false;
        }

        /// <summary>You reported a tag. The game decides if it counts, so the rip waits until they are tagged.</summary>
        public static void Reported(NetPlayer player)
        {
            if (!On || !GoreDriver.Running || player == null || player.IsLocal || Tagged(player))
                return;
            TestDummy dummy = DummyRig.Of(player);
            VRRig rig = dummy != null ? dummy.Rig : ArmUtilities.RigOf(player.ActorNumber);
            if (rig == null || rig.isOfflineVRRig || rig.mainSkin == null || Has(rig))
                return;
            Report report = reports.Find(r => r.Rig == rig);
            if (report == null)
                reports.Add(report = new Report { Rig = rig });
            report.Player = player;
            report.Fur = rig.mainSkin.sharedMaterials;
            report.Until = Time.unscaledTime + ReportSeconds;
        }

        private static bool Tagged(NetPlayer player)
        {
            TestDummy dummy = DummyRig.Of(player);
            return dummy != null ? dummy.Tagged : GameMode.LocalIsTagged(player);
        }

        private static bool Here(VRRig rig, NetPlayer player) =>
            rig != null && rig.gameObject.activeInHierarchy && rig.mainSkin != null && rig.Creator?.ActorNumber == player.ActorNumber && (DummyRig.Of(player) != null || Networking.InRoom);

        public static void Tick()
        {
            if (reports.Count == 0 && all.Count == 0)
                return;
            float now = Time.unscaledTime;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                Gone gone = all[i];
                try
                {
                    if (!On || !ToyPlayer.Ready || !Here(gone.Rig, gone.Player)
                        || gone.Clock.Over(now, Vector3.Distance(ToyPlayer.Head, gone.Rig.mainSkin.bounds.center) / Mathf.Max(0.01f, ToyPlayer.Scale)))
                        End(gone);
                    else if (now >= gone.LookAt)
                        Look(gone, now);
                }
                catch (Exception e)
                {
                    Logs.LogError($"Gore tag: {e.Message}");
                    End(gone);
                }
            }
            for (int i = 0; i < reports.Count; i++)
            {
                Report report = reports[i];
                bool keep = On && ToyPlayer.Ready && now < report.Until && Here(report.Rig, report.Player);
                if (keep && !Tagged(report.Player))
                    continue;
                reports.RemoveAt(i--);
                if (!keep)
                    continue;
                Start(report, now);
                // Cutting a body up is slow, so a second one waits for the next frame
                return;
            }
        }

        private static void Start(Report report, float now)
        {
            VRRig rig = report.Rig;
            SkinnedMeshRenderer skin = rig.mainSkin;
            if (Has(rig) || Rip.Instance == null || Rip.Instance.FlagsOf(report.Player.ActorNumber) != 0 || !skin.enabled || skin.forceRenderingOff || !skin.gameObject.activeInHierarchy)
                return;
            while (all.Count >= Most)
                End(all[0]);

            var gone = new Gone { Id = ++lastId, Player = report.Player, Rig = rig, Clock = new TagClock(now) };
            try
            {
                if (!Tear(gone, report.Fur))
                    return;
                Look(gone, now);
                all.Add(gone);
                Hook(true);
            }
            catch (Exception e)
            {
                Logs.LogError($"Gore tag: {e}");
                End(gone);
            }
        }

        private static bool Tear(Gone gone, Material[] fur)
        {
            VRRig rig = gone.Rig;
            SkinnedMeshRenderer skin = rig.mainSkin;
            Vector3 neck = ArmUtilities.Neck(rig), up = rig.transform.up;
            float k = ArmUtilities.Scale(rig);

            // The game has already changed them to the tagged look by now
            Material[] tagged = skin.sharedMaterials;
            GameObject[] made;
            try
            {
                if (fur.Length == tagged.Length && Array.TrueForAll(fur, m => m != null)) skin.sharedMaterials = fur;
                made = Pieces.Spawn(rig, Part.Head, true);
            }
            finally { skin.sharedMaterials = tagged; }
            foreach (GameObject piece in made) Pieces.Own(piece, gone.Id);
            if (made.Length < 2)
            {
                Pieces.ClearOf(gone.Id);
                return false;
            }

            GameObject head = made[0], body = made[1];
            PieceLife life = body.GetComponentInParent<PieceLife>();
            Dress(rig, head.transform, body.transform, life);

            bool left = (ArmUtilities.Hand(ArmUtilities.LocalRig, true) - neck).sqrMagnitude < (ArmUtilities.Hand(ArmUtilities.LocalRig, false) - neck).sqrMagnitude;
            Vector3 hand = ArmUtilities.Hand(ArmUtilities.LocalRig, left), swing = Vector3.zero;
            if (Vector3.Distance(hand, neck) < FarHand * k)
                swing = (left ? References.Player.LeftHand : References.Player.RightHand).velocityTracker.GetAverageVelocity(true, 0);
            Vector3 pull = swing.magnitude > 1f ? swing : hand - neck;
            pull = Vector3.ProjectOnPlane(pull, Vector3.up).normalized;
            Vector3 own = Vector3.ClampMagnitude(rig.LatestVelocity(), Tuning.MaxPieceSpeed);

            var ball = head.GetComponent<Rigidbody>();
            ball.angularDamping = 1.5f;
            ball.linearVelocity = own + pull * (Mathf.Clamp(swing.magnitude, 2f, 5f) * k) + Vector3.up * (2.8f * k);
            ball.angularVelocity = Vector3.Cross(Vector3.up, pull) * Random.Range(6f, 10f) + Random.insideUnitSphere * 2f;
            foreach (Rigidbody part in life.Bodies) part.linearVelocity = own + pull * (0.8f * k);
            life.FallFlat(own + pull);

            Feel.Torn(neck, Part.Head, true);
            Feel.TearPulse(left);
            Blood.TornLoose(body.transform, head.transform, neck, up, k);
            return true;
        }

        #region Cosmetics

        private static void Dress(VRRig rig, Transform head, Transform body, PieceLife life)
        {
            var copies = new Dictionary<Transform, Transform>();
            Transform headBone = ArmUtilities.HeadBone(rig);
            Transform Under(Transform from)
            {
                if (from.IsChildOf(headBone)) return head;
                foreach (Pieces.Limb limb in life.Limbs)
                {
                    ArmUtilities.ArmBones(rig, limb.Left, out Transform upper, out Transform fore, out Transform hand);
                    if (from.IsChildOf(hand)) return limb.Links[2].transform;
                    if (from.IsChildOf(fore)) return limb.Links[1].transform;
                    if (from.IsChildOf(upper)) return limb.Links[0].transform;
                }
                return body;
            }
            Transform Copy(Transform from)
            {
                if (from == null) return null;
                if (copies.TryGetValue(from, out Transform to)) return to;
                to = new GameObject("iiMenu_Gore worn") { layer = ToyPlayer.PropLayer }.transform;
                to.SetPositionAndRotation(from.position, from.rotation);
                to.localScale = from.lossyScale;
                to.SetParent(Under(from), true);
                return copies[from] = to;
            }

            Camera eyes = References.MainCamera;
            foreach (Renderer worn in rig.GetComponentsInChildren<Renderer>(false))
            {
                if (!worn.enabled || worn.forceRenderingOff || worn == rig.mainSkin || worn == rig.faceSkin || Label(rig, worn)
                    || worn.name.StartsWith("iiMenu") || (eyes.cullingMask & (1 << worn.gameObject.layer)) == 0) continue;
                if (worn is SkinnedMeshRenderer soft)
                {
                    if (soft.sharedMesh == null) continue;
                    Transform at = Copy(soft.transform);
                    var copy = at.gameObject.AddComponent<SkinnedMeshRenderer>();
                    copy.sharedMesh = soft.sharedMesh;
                    copy.bones = Array.ConvertAll(soft.bones, Copy);
                    copy.rootBone = Copy(soft.rootBone);
                    copy.localBounds = soft.localBounds;
                    for (int i = 0; i < soft.sharedMesh.blendShapeCount; i++) copy.SetBlendShapeWeight(i, soft.GetBlendShapeWeight(i));
                    Paint(soft, copy);
                }
                else if (worn is MeshRenderer && worn.TryGetComponent(out MeshFilter filter) && filter.sharedMesh != null)
                {
                    Transform at = Copy(worn.transform);
                    at.gameObject.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                    Paint(worn, at.gameObject.AddComponent<MeshRenderer>());
                }
            }
        }

        private static void Paint(Renderer from, Renderer to)
        {
            to.sharedMaterials = from.sharedMaterials;
            if (!from.HasPropertyBlock()) return;
            var block = new MaterialPropertyBlock();
            from.GetPropertyBlock(block);
            to.SetPropertyBlock(block);
            Pieces.Tint(from, to);
        }

        private static bool Label(VRRig rig, Renderer part) =>
            rig.nameTagAnchor != null && part.transform.IsChildOf(rig.nameTagAnchor.transform) || part.TryGetComponent(out TMP_Text _);

        #endregion

        #region Hiding

        private static void Look(Gone gone, float now)
        {
            gone.LookAt = now + LookEvery;
            gone.Rig.GetComponentsInChildren(true, gone.Parts);
            gone.Parts.RemoveAll(part => Label(gone.Rig, part));
        }

        private static void Hook(bool on)
        {
            if (hooked == on) return;
            hooked = on;
            if (on)
            {
                RenderPipelineManager.beginContextRendering += Hide;
                RenderPipelineManager.endContextRendering += Show;
                SceneManager.sceneLoaded += Loaded;
                SceneManager.sceneUnloaded += Unloaded;
                return;
            }
            RenderPipelineManager.beginContextRendering -= Hide;
            RenderPipelineManager.endContextRendering -= Show;
            SceneManager.sceneLoaded -= Loaded;
            SceneManager.sceneUnloaded -= Unloaded;
            ShowParts();
        }

        // Only off while the cameras draw, so other mods never see or save a player as hidden
        private static void Hide(ScriptableRenderContext context, List<Camera> cameras)
        {
            ShowParts();
            float now = Time.unscaledTime;
            foreach (Gone gone in all)
            {
                if (!gone.Clock.Running(now)) continue;
                foreach (Renderer part in gone.Parts)
                {
                    if (part == null || part.forceRenderingOff) continue;
                    part.forceRenderingOff = true;
                    off.Add(part);
                }
            }
        }

        private static void Show(ScriptableRenderContext context, List<Camera> cameras) => ShowParts();

        private static void ShowParts()
        {
            foreach (Renderer part in off)
                if (part != null) part.forceRenderingOff = false;
            off.Clear();
        }

        private static void Loaded(Scene scene, LoadSceneMode mode) => EndAll();
        private static void Unloaded(Scene scene) => EndAll();

        #endregion

        private static void End(Gone gone)
        {
            all.Remove(gone);
            if (all.Count == 0) Hook(false);
            Pieces.ClearOf(gone.Id);
            Stains.Forget(gone.Rig);
        }

        public static void EndAll()
        {
            reports.Clear();
            while (all.Count > 0) End(all[0]);
        }
    }
}
