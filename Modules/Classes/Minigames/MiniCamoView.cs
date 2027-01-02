/*
 * ii's Stupid Menu  Modules/Classes/Minigames/MiniCamoView.cs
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

using iiMenu.Modules.Classes.Minigames.Modes;
using iiMenu.Modules.Classes.Toys;
using System;
using System.Collections.Generic;
using iiMenu.Core;
using iiMenu.Extensions;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.XR;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Minigames
{
    /// <summary>The paint on the gorillas of Camo Hide and Seek, and the brush and the pointer that go with it.</summary>
    public static class MiniCamoView
    {
        private const float DollSize = 0.62f, BoardWide = 0.34f, BoardHigh = 0.24f;
        private const int BoardX = 64, BoardY = 44;

        private sealed class Wearer
        {
            public VRRig rig;
            public SkinnedMeshRenderer skin;
            public Texture2D texture;
            public Material material;
            public Color32[] picture;
            public int fills = -1, dots;
            public readonly List<Renderer> hidden = new List<Renderer>();
            public float lookAt;
        }

        private static readonly Dictionary<int, Wearer> wearers = new Dictionary<int, Wearer>();
        private static readonly List<int> gone = new List<int>();
        private static readonly List<Renderer> found = new List<Renderer>();
        private static MiniPainter painter;
        private static Mesh body;
        private static bool failed;

        private static GameObject doll, board, pointer, tip;
        private static Material tipPaint, boardPaint;
        private static Texture2D boardPicture, sample;
        private static RenderTexture lens;
        private static Camera eye;
        private static readonly List<MiniDot> waiting = new List<MiniDot>();
        private static Color32 color;
        private static bool chosen, left, trigger, primary, grip, turning;
        private static float size = 0.045f, sendAt, pickAt, guessAt, fillAt, turn;
        private static Vector3? last;
        private static int uploaded;

        public static void Update(MiniMatch match, Func<int, VRRig> rigOf)
        {
            if (!(match.Mode is MiniCamo camo) || !GetMesh())
            {
                Remove();
                return;
            }
            Wear(match, camo, rigOf);
            bool paints = camo.CanPaint, guesses = camo.CanGuess;
            if (paints || guesses)
                Hold(match, camo, paints);
            else
                PutAway();
        }

        private static bool GetMesh()
        {
            if (body != null)
                return true;
            if (failed)
                return false;
            VRRig local = References.LocalRig;
            body = local.bodyRenderer != null && local.bodyRenderer.defaultBodyMesh != null ? local.bodyRenderer.defaultBodyMesh : local.mainSkin.sharedMesh;
            if (body == null || !body.isReadable || body.vertexCount == 0)
            {
                failed = true;
                body = null;
                Logs.LogError("The gorilla can not be painted, since its mesh can not be read.");
                return false;
            }
            painter = new MiniPainter(body.vertices, body.uv, body.triangles);
            return true;
        }

        #region Gorillas

        private static void Wear(MiniMatch match, MiniCamo camo, Func<int, VRRig> rigOf)
        {
            // One picture a frame is enough, since each of them is a megabyte
            uploaded = 0;
            foreach (MiniPlayer player in match.Roster)
            {
                if (player.Bot || !camo.Hides(player) || !camo.Coats.TryGetValue(player.actor, out MiniCoat coat))
                    continue;
                VRRig rig = player.actor == match.world.Me ? References.LocalRig : rigOf(player.actor);
                if (rig == null || rig.mainSkin == null)
                    continue;
                if (!wearers.TryGetValue(player.actor, out Wearer wearer) || wearer.rig != rig || wearer.skin == null)
                {
                    if (wearer != null)
                        Undress(wearer);
                    wearers[player.actor] = wearer = Dress(rig);
                }
                Paint(wearer, coat);
                if (Time.unscaledTime > wearer.lookAt)
                {
                    wearer.lookAt = Time.unscaledTime + 0.7f;
                    Hide(wearer);
                }
            }

            gone.Clear();
            foreach (KeyValuePair<int, Wearer> pair in wearers)
                if (!(match.Find(pair.Key) is MiniPlayer player) || !camo.Hides(player) || !camo.Coats.ContainsKey(pair.Key) || pair.Value.rig == null || !pair.Value.rig.gameObject.activeInHierarchy)
                    gone.Add(pair.Key);
            foreach (int actor in gone)
            {
                Undress(wearers[actor]);
                wearers.Remove(actor);
            }
        }

        private static Wearer Dress(VRRig rig)
        {
            SkinnedMeshRenderer from = rig.mainSkin;
            Wearer wearer = new Wearer
            {
                rig = rig, picture = new Color32[MiniPainter.Side * MiniPainter.Side],
                texture = new Texture2D(MiniPainter.Side, MiniPainter.Side, TextureFormat.RGBA32, false) { name = "iiMenu_Camo", wrapMode = TextureWrapMode.Clamp }
            };
            wearer.material = new Material(ToyPlayer.UnlitShader) { color = Color.white, mainTexture = wearer.texture, mainTextureScale = Vector2.one / MiniPainter.Span };
            GameObject made = new GameObject("iiMenu_Camo") { layer = from.gameObject.layer };
            made.transform.SetParent(from.transform.parent, false);
            made.transform.SetLocalPositionAndRotation(from.transform.localPosition, from.transform.localRotation);
            made.transform.localScale = from.transform.localScale;
            SkinnedMeshRenderer skin = wearer.skin = made.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh = body;
            skin.bones = from.bones;
            skin.rootBone = from.rootBone;
            skin.localBounds = from.localBounds;
            skin.updateWhenOffscreen = from.updateWhenOffscreen;
            skin.shadowCastingMode = ShadowCastingMode.Off;
            skin.receiveShadows = false;
            Material[] materials = new Material[body.subMeshCount];
            for (int i = 0; i < materials.Length; i++)
                materials[i] = wearer.material;
            skin.sharedMaterials = materials;
            return wearer;
        }

        private static void Paint(Wearer wearer, MiniCoat coat)
        {
            if (wearer.fills == coat.fills && wearer.dots == coat.dots.Count || uploaded > 0)
                return;
            uploaded++;
            if (wearer.fills != coat.fills || wearer.dots > coat.dots.Count)
            {
                MiniPainter.Fill(wearer.picture, coat.fill);
                wearer.fills = coat.fills;
                wearer.dots = 0;
            }
            for (int most = 8; most > 0 && wearer.dots < coat.dots.Count; most--)
                painter.Paint(wearer.picture, coat.dots[wearer.dots++]);
            wearer.texture.SetPixels32(wearer.picture);
            wearer.texture.Apply(false);
        }

        // Hats, badges and the name would give everyone away
        private static void Hide(Wearer wearer)
        {
            wearer.rig.GetComponentsInChildren(true, found);
            HideFound(wearer);
            if (wearer.rig.cosmetics == null)
                return;
            foreach (GameObject cosmetic in wearer.rig.cosmetics)
            {
                if (cosmetic == null || !cosmetic.activeInHierarchy || cosmetic.transform.IsChildOf(wearer.rig.transform))
                    continue;
                cosmetic.GetComponentsInChildren(true, found);
                HideFound(wearer);
            }
        }

        private static void HideFound(Wearer wearer)
        {
            foreach (Renderer part in found)
            {
                if (part == wearer.skin || part.forceRenderingOff)
                    continue;
                part.forceRenderingOff = true;
                wearer.hidden.Add(part);
            }
            found.Clear();
        }

        private static void Undress(Wearer wearer)
        {
            foreach (Renderer part in wearer.hidden)
                if (part != null)
                    part.forceRenderingOff = false;
            if (wearer.skin != null)
                Object.Destroy(wearer.skin.gameObject);
            Object.Destroy(wearer.material);
            Object.Destroy(wearer.texture);
        }

        #endregion

        #region Brush and pointer

        private static void Build()
        {
            if (pointer != null)
                return;
            pointer = new ToyMesh().Tube(Vector3.zero, Vector3.forward, 0.0025f, 0.0025f, new Color32(236, 240, 246, 255), 5, true).Make("iiMenu_CamoPointer", ToyWorld.Root);
            tip = new ToyMesh().Ball(Vector3.zero, Vector3.one * 0.5f, new Color32(255, 255, 255, 255), 8, 14, true).Make("iiMenu_CamoTip", ToyWorld.Root);
            tipPaint = new Material(ToyPlayer.UnlitShader);
            tip.GetComponent<MeshRenderer>().sharedMaterial = tipPaint;
        }

        private static void BuildDoll()
        {
            if (doll != null)
                return;
            doll = new GameObject("iiMenu_CamoDoll");
            doll.transform.SetParent(ToyWorld.Root, false);
            GameObject figure = new GameObject("Body");
            figure.transform.SetParent(doll.transform, false);
            figure.AddComponent<MeshFilter>().sharedMesh = body;
            MeshRenderer look = figure.AddComponent<MeshRenderer>();
            look.shadowCastingMode = ShadowCastingMode.Off;
            look.receiveShadows = false;

            boardPicture = new Texture2D(BoardX, BoardY, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < BoardX; x++)
                for (int y = 0; y < BoardY; y++)
                    boardPicture.SetPixel(x, y, ColorAt((x + 0.5f) / BoardX, (y + 0.5f) / BoardY));
            boardPicture.Apply(false);
            boardPaint = new Material(ToyPlayer.UnlitShader) { color = Color.white, mainTexture = boardPicture };
            boardPaint.SetFloat("_Cull", 0f);
            board = ToyKit.Quad("iiMenu_CamoColors", doll.transform, boardPaint).gameObject;
            board.transform.localPosition = new Vector3(0.48f, 0.05f, -0.1f);
            board.transform.localScale = new Vector3(BoardWide, BoardHigh, 1f);
            BringDoll();
        }

        // Grays at the bottom, the full colors in the middle and light ones on top
        private static Color ColorAt(float x, float y)
        {
            if (y < 0.12f)
                return Color.HSVToRGB(0f, 0f, x);
            y = (y - 0.12f) / 0.88f;
            return Color.HSVToRGB(x, Mathf.Clamp01(2f - y * 2f + 0.12f), Mathf.Clamp01(y * 2f + 0.15f));
        }

        private static void BringDoll()
        {
            Vector3 forward = Vector3.ProjectOnPlane(ToyPlayer.Forward, Vector3.up);
            forward = forward.sqrMagnitude > 0.001f ? forward.normalized : Vector3.forward;
            float scale = ToyPlayer.Scale;
            doll.transform.SetPositionAndRotation(ToyPlayer.Head + forward * (0.85f * scale) + Vector3.down * (0.05f * scale), Quaternion.LookRotation(forward));
            doll.transform.localScale = Vector3.one * scale;
            turn = 180f;
        }

        private static bool Aim(out Vector3 from, out Vector3 way, out Quaternion hand)
        {
            from = way = default;
            hand = Quaternion.identity;
            if (!XRSettings.isDeviceActive)
            {
                if (Frontend.Settings.TPC == null || Mouse.current == null || Frontend.Settings.menu != null)
                    return false;
                Ray ray = Frontend.Settings.TPC.ScreenPointToRay(Mouse.current.position.ReadValue());
                way = ray.direction;
                // The camera can be behind you, and the line starts at your head
                from = ray.origin + way * Mathf.Max(0f, Vector3.Dot(ToyPlayer.Head - ray.origin, way));
                return true;
            }
            if (ToyPlayer.Trigger(!left) && !ToyPlayer.Trigger(left) || ToyPlayer.Grip(!left) && !ToyPlayer.Grip(left))
                left = !left;
            ToyPlayer.Hand(left, out from, out hand);
            way = hand * Vector3.forward;
            return true;
        }

        private static void Hold(MiniMatch match, MiniCamo camo, bool paints)
        {
            Build();
            bool mouse = !XRSettings.isDeviceActive && Mouse.current != null, aims = Aim(out Vector3 from, out Vector3 way, out _);
            bool triggerNow = aims && (ToyPlayer.Trigger(left) || mouse && Mouse.current.leftButton.isPressed), gripNow = aims && (ToyPlayer.Grip(left) || mouse && Mouse.current.rightButton.isPressed);
            bool primaryNow = ToyPlayer.Primary(true) || ToyPlayer.Primary(false);
            bool pressed = triggerNow && !trigger, gripped = gripNow && !grip, asked = primaryNow && !primary;
            (trigger, grip, primary) = (triggerNow, gripNow, primaryNow);
            Show(pointer, aims);
            Show(tip, aims);
            float scale = ToyPlayer.Scale, reach = MiniCamo.GuessReach;
            if (aims && Physics.Raycast(from, way, out RaycastHit wall, reach, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                reach = wall.distance;

            if (!paints)
            {
                RemoveDoll();
                tipPaint.color = Time.unscaledTime < guessAt ? new Color(0.9f, 0.2f, 0.15f) : new Color(0.3f, 0.95f, 0.4f);
                Point(from, way, reach, 0.03f * scale);
                if (!pressed || Time.unscaledTime < guessAt)
                    return;
                guessAt = Time.unscaledTime + camo.Wait;
                camo.Guess(from - match.Origin, from + way * reach - match.Origin);
                ToyWorld.Trace(from, from + way * reach, new Color(1f, 0.85f, 0.3f), 0.02f * scale, 0.25f);
                ToyWorld.Play("click", from, 0.6f, 1.3f, null);
                ToyPlayer.Vibrate(left, 0.5f, 0.06f);
                return;
            }

            if (!chosen)
            {
                chosen = true;
                color = (Color32)References.LocalRig.playerColor;
            }
            if (!camo.Coats.ContainsKey(match.world.Me))
                camo.Fill(color);
            BuildDoll();
            if (wearers.TryGetValue(match.world.Me, out Wearer mine))
            {
                MeshRenderer look = doll.transform.GetChild(0).GetComponent<MeshRenderer>();
                if (look.sharedMaterial != mine.material)
                {
                    Material[] materials = new Material[body.subMeshCount];
                    for (int i = 0; i < materials.Length; i++)
                        materials[i] = mine.material;
                    look.sharedMaterials = materials;
                }
            }
            Transform figure = doll.transform.GetChild(0);
            figure.localRotation = Quaternion.Euler(0f, turn, 0f);
            figure.localScale = Vector3.one * DollSize;
            figure.localPosition = Vector3.up * 0.12f;

            float thick = Mathf.Clamp(size + ((XRSettings.isDeviceActive ? ToyPlayer.Stick(left).y * Time.deltaTime * 0.06f : 0f) + (mouse ? Mouse.current.scroll.ReadValue().y * 0.00004f : 0f)), MiniDot.Smallest * 0.001f, MiniDot.Biggest * 0.001f);
            if (Mathf.Abs(ToyPlayer.Stick(left).y) > 0.3f || mouse)
                size = thick;
            tipPaint.color = color;

            Vector3 point = default;
            bool onDoll = aims && painter.Hit(figure.InverseTransformPoint(from), figure.InverseTransformDirection(way), 4f / DollSize, out point);
            float away = reach;
            Vector2 spot = default;
            bool onBoard = aims && !onDoll && OnBoard(from, way, out spot, out away);
            if (onDoll)
                away = (figure.TransformPoint(point) - from).magnitude;
            Point(from, way, onDoll || onBoard ? away : reach, onDoll ? size * 2f * DollSize * scale : 0.03f * scale);

            if (asked && Time.unscaledTime > fillAt)
            {
                if (onDoll)
                {
                    fillAt = Time.unscaledTime + 0.5f;
                    waiting.Clear();
                    camo.Fill(color);
                    ToyWorld.Play("click", from, 0.6f, 0.8f, null);
                }
                else
                    BringDoll();
            }

            if (gripped)
                turning = onDoll;
            if (gripNow && turning)
                Turn(from, way, mouse);
            else if (gripNow && !onDoll && !onBoard && Time.unscaledTime > pickAt)
                Pick(from, way);
            if (!gripNow)
                hold = null;

            if (triggerNow && onBoard)
                color = (Color32)ColorAt(spot.x, spot.y);
            if (triggerNow && onDoll && !gripNow)
                Stroke(point);
            else
                last = null;
            if (waiting.Count > 0 && Time.unscaledTime > sendAt)
            {
                // Under what the others take from one player, see MiniCoat
                sendAt = Time.unscaledTime + 0.15f;
                camo.Dots(waiting);
                waiting.Clear();
            }
        }

        private static Vector3? hold;

        private static void Turn(Vector3 from, Vector3 way, bool mouse)
        {
            Vector3 now = mouse ? new Vector3(Mouse.current.position.ReadValue().x, 0f) : way;
            if (hold.HasValue)
                turn -= mouse ? (now.x - hold.Value.x) * 0.5f : Vector3.SignedAngle(Vector3.ProjectOnPlane(hold.Value, Vector3.up), Vector3.ProjectOnPlane(now, Vector3.up), Vector3.up) * 5f;
            hold = now;
        }

        private static void Stroke(Vector3 point)
        {
            float step = size * 0.45f;
            if (last.HasValue && (point - last.Value).magnitude < step)
                return;
            Vector3 start = last ?? point;
            float far = (point - start).magnitude;
            // A jump to another part of the body is not a stroke
            int steps = last.HasValue && far < 0.3f ? Mathf.Min(8, Mathf.CeilToInt(far / step)) : 1;
            if (waiting.Count > 0 && (waiting[0].size != MiniDot.At(point, size, color).size || waiting[0].color.r != color.r || waiting[0].color.g != color.g || waiting[0].color.b != color.b))
                return;
            last = point;
            for (int i = 1; i <= steps && waiting.Count < 18; i++)
                waiting.Add(MiniDot.At(Vector3.Lerp(start, point, (float)i / steps), size, color));
            ToyPlayer.Vibrate(left, 0.12f, 0.02f);
        }

        private static bool OnBoard(Vector3 from, Vector3 way, out Vector2 spot, out float away)
        {
            Transform place = board.transform;
            Vector3 normal = place.forward;
            float facing = Vector3.Dot(way, normal);
            away = Mathf.Abs(facing) < 0.01f ? -1f : Vector3.Dot(place.position - from, normal) / facing;
            Vector3 local = place.InverseTransformPoint(from + way * away);
            spot = new Vector2(local.x + 0.5f, local.y + 0.5f);
            return away > 0f && away < 4f && spot.x >= 0f && spot.y >= 0f && spot.x < 1f && spot.y < 1f;
        }

        /// <summary>Looks along the pointer with a tiny camera, so it gets the color the wall really has in your view.</summary>
        private static void Pick(Vector3 from, Vector3 way)
        {
            pickAt = Time.unscaledTime + 0.12f;
            if (eye == null)
            {
                lens = new RenderTexture(8, 8, 16, RenderTextureFormat.ARGB32);
                eye = ToyPlayer.MakeCamera("iiMenu_CamoEye", ToyWorld.Root, lens);
                eye.fieldOfView = 1.5f;
                eye.farClipPlane = 200f;
                sample = new Texture2D(8, 8, TextureFormat.RGBA32, false);
            }
            pointer.SetActive(false);
            tip.SetActive(false);
            eye.transform.SetPositionAndRotation(from + way * (0.12f * ToyPlayer.Scale), Quaternion.LookRotation(way));
            eye.Render();
            pointer.SetActive(true);
            tip.SetActive(true);
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = lens;
            sample.ReadPixels(new Rect(0f, 0f, 8f, 8f), 0, 0, false);
            RenderTexture.active = before;
            Vector3 sum = Vector3.zero;
            Color32[] pixels = sample.GetPixels32();
            foreach (Color32 pixel in pixels)
                sum += new Vector3(pixel.r, pixel.g, pixel.b);
            sum /= pixels.Length;
            color = new Color32((byte)Mathf.RoundToInt(sum.x), (byte)Mathf.RoundToInt(sum.y), (byte)Mathf.RoundToInt(sum.z), 255);
        }

        private static void Point(Vector3 from, Vector3 way, float reach, float wide)
        {
            pointer.transform.SetPositionAndRotation(from, Quaternion.LookRotation(way));
            pointer.transform.localScale = new Vector3(ToyPlayer.Scale, ToyPlayer.Scale, reach);
            tip.transform.position = from + way * reach;
            tip.transform.localScale = Vector3.one * wide;
        }

        private static void Show(GameObject part, bool shown)
        {
            if (part.activeSelf != shown)
                part.SetActive(shown);
        }

        private static void RemoveDoll()
        {
            if (doll == null)
                return;
            waiting.Clear();
            last = hold = null;
            foreach (Object asset in new Object[] { doll, boardPaint, boardPicture, sample })
                if (asset != null)
                    Object.Destroy(asset);
            doll = board = null;
            if (eye != null)
                ToyPlayer.RemoveCamera(eye);
            eye = null;
            if (lens != null)
            {
                lens.Release();
                Object.Destroy(lens);
            }
            lens = null;
        }

        private static void PutAway()
        {
            if (pointer == null)
                return;
            RemoveDoll();
            foreach (Object asset in new Object[] { pointer, tip, tipPaint })
                if (asset != null)
                    Object.Destroy(asset);
            pointer = tip = null;
            tipPaint = null;
            chosen = trigger = grip = primary = false;
        }

        #endregion

        public static void Remove()
        {
            if (wearers.Count == 0 && pointer == null && body == null)
                return;
            foreach (Wearer wearer in wearers.Values)
                Undress(wearer);
            wearers.Clear();
            PutAway();
            body = null;
            painter = null;
        }
    }
}