/*
 * ii's Stupid Menu  Modules/Classes/Training/TagCam.cs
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

using iiMenu.Modules.Classes.Body;
using iiMenu.Modules.Classes.Lighting;
using iiMenu.Modules.Classes.Movement;
using iiMenu.Modules.Classes.Toys;
using iiMenu.Modules.Classes.Trials;
using GorillaGameModes;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Interface;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using TextMeshPro = TMPro.TextMeshPro;

namespace iiMenu.Modules.Classes.Training
{
    /// <summary>Records where everyone is, and plays the last seconds from the tagger's eyes on a small screen after someone tags you.</summary>
    public sealed class TagCam : MonoBehaviour
    {
        private const int Wide = 480, High = 270, MostGhosts = 6, NoOne = int.MinValue;
        private const float Before = 3.5f, After = 0.5f, Hold = 1f, PictureRate = 30f, View = 85f, ScreenWidth = 0.3f, TagsTogether = 10f, Again = 1f;
        private static TagCam instance;

        public static bool RightHand, BestTag;

        private sealed class Shot
        {
            public TagClip clip = new TagClip();
            public int tagger = NoOne, tagged;
            public float at, score;
            public string title;
        }

        private readonly TagClip live = new TagClip();
        private Shot mine = new Shot(), best = new Shot();
        private Shot waiting, playing;
        private readonly Dictionary<int, (int count, float at)> streaks = new Dictionary<int, (int, float)>();
        private readonly Dictionary<int, LagGhost.Ghost> ghosts = new Dictionary<int, LagGhost.Ghost>();
        private readonly Dictionary<int, VRRig> rigs = new Dictionary<int, VRRig>();
        private readonly List<Renderer> real = new List<Renderer>(), hidden = new List<Renderer>(), found = new List<Renderer>();
        private readonly int[] cast = new int[MostGhosts];

        private int castCount, built;
        private float recordAt, pictureAt, clock, roundAt, bestAt, queuedAt;
        private int queuedTagger = NoOne, queuedTagged;
        private bool roundOver, bestQueued;
        private string room = "";

        private RenderTexture picture;
        private Camera lens;
        private GameObject screen;
        private Material paint, frame;
        private TextMeshPro caption;

        public static void Enable()
        {
            instance = new GameObject("iiMenu_TagCam").AddComponent<TagCam>();
            DontDestroyOnLoad(instance.gameObject);
        }

        public static void Disable()
        {
            if (instance != null)
                DestroyImmediate(instance.gameObject);
            instance = null;
        }

        public static void PlayAgain()
        {
            if (instance == null || instance.mine.tagger == NoOne)
                Notifications.SendFormat("yellow", "TAG CAM", instance == null ? "Turn on Tag Cam first." : "Nobody tagged you yet.");
            else
                instance.waiting = instance.mine;
        }

        private void OnDestroy()
        {
            Stop();
            ToyPlayer.RemoveCamera(lens);
            if (picture != null)
                picture.Release();
            foreach (Object asset in new Object[] { picture, paint, frame, screen })
                if (asset != null)
                    Destroy(asset);
        }

        #region Recording

        private void Forget()
        {
            live.Clear();
            streaks.Clear();
            waiting = null;
            queuedTagger = NoOne;
            best.tagger = mine.tagger = NoOne;
            best.score = 0f;
            roundOver = bestQueued = false;
            Stop();
        }

        private void Record()
        {
            live.Begin(Time.time);
            bool own = false;
            foreach (VRRig rig in Players.ActiveRigs)
            {
                own |= rig != null && rig.isLocal;
                Add(rig);
            }
            if (!own)
                Add(References.LocalRig);
        }

        private void Add(VRRig rig)
        {
            NetPlayer player = rig == null ? null : rig.isLocal ? Networking.LocalPlayer : rig.Creator;
            if (player == null)
                return;
            Transform root = rig.transform;
            root.GetPositionAndRotation(out Vector3 position, out Quaternion rotation);
            Quaternion back = Quaternion.Inverse(rotation);
            float scale = Mathf.Max(rig.scaleFactor, 0.01f);
            TagClip.Pose pose = new TagClip.Pose { actor = player.ActorNumber, material = (byte)Mathf.Clamp(rig.setMatIndex, 0, 255), scale = scale };
            pose.rig.position = position;
            pose.rig.rotation = rotation;
            pose.rig.head = back * rig.head.rigTarget.rotation;
            pose.rig.left = Arm(rig.leftHand.rigTarget, position, back, scale);
            pose.rig.right = Arm(rig.rightHand.rigTarget, position, back, scale);
            live.Add(pose);
        }

        private static HumanBody.Arm Arm(Transform target, Vector3 position, Quaternion back, float scale)
        {
            target.GetPositionAndRotation(out Vector3 at, out Quaternion turn);
            return new HumanBody.Arm { position = back * (at - position) / scale, rotation = back * turn };
        }

        /// <summary>Call for every tag in the room.</summary>
        public static void Tagged(NetPlayer tagged, NetPlayer tagger)
        {
            if (instance != null && tagged.ActorNumber != tagger.ActorNumber)
                instance.AddTag(tagged, tagger);
        }

        private void AddTag(NetPlayer tagged, NetPlayer tagger)
        {
            float now = Time.time;
            int from = tagger.ActorNumber;
            if (tagged.IsLocal && !(queuedTagger != NoOne || mine.tagger != NoOne && now < mine.at + Again))
                (queuedTagger, queuedTagged, queuedAt) = (from, tagged.ActorNumber, now);
            if (!BestTag)
                return;
            int count = streaks.TryGetValue(from, out (int count, float at) streak) && now < streak.at + TagsTogether ? streak.count + 1 : 1;
            streaks[from] = (count, now);
            // The fastest tagger wins, and every tag shortly before it counts like 4 m/s more
            float score = live.Speed(from, now, 1.5f) + 4f * (count - 1);
            if (score <= best.score || roundOver || playing == best)
                return;
            Save(best, from, tagged.ActorNumber, now, $"Best tag: {Name(tagger)} got {Name(tagged)}");
            best.score = score;
        }

        private static string Name(NetPlayer player) => Players.CleanPlayerName(player.NickName);

        private void Save(Shot shot, int tagger, int tagged, float at, string title)
        {
            shot.clip.CopyFrom(live);
            (shot.tagger, shot.tagged, shot.at, shot.title) = (tagger, tagged, at, title);
        }

        private void WatchRound()
        {
            roundAt = Time.time + 0.5f;
            bool over = GorillaGameManager.instance is GorillaTagManager tag && !tag.isCurrentlyTag && GameMode.ParticipatingPlayers.Count > 1 && tag.currentInfected.Count >= GameMode.ParticipatingPlayers.Count;
            if (over && !roundOver && BestTag && best.tagger != NoOne)
            {
                bestQueued = true;
                bestAt = Time.time + After;
            }
            if (!over && roundOver && playing != best && waiting != best)
            {
                best.tagger = NoOne;
                best.score = 0f;
                streaks.Clear();
            }
            roundOver = over;
        }

        #endregion

        private void LateUpdate()
        {
            string now = Networking.InRoom ? ManagerRegistry.NetworkSystem.RoomName : "";
            if (now != room)
            {
                room = now;
                Forget();
            }
            if (now == null || now == "" || !ToyPlayer.Ready)
                return;

            float time = Time.time;
            if (time >= recordAt)
            {
                recordAt = Mathf.Max(recordAt + 1f / TagClip.Rate, time);
                Record();
            }
            if (queuedTagger != NoOne && time >= queuedAt + After)
            {
                if (playing == mine)
                    Stop();
                NetPlayer tagger = ManagerRegistry.NetworkSystem.GetPlayer(queuedTagger);
                Save(mine, queuedTagger, queuedTagged, queuedAt, tagger == null ? "Tagged" : Name(tagger) + " got you");
                queuedTagger = NoOne;
                waiting = mine;
            }
            if (BestTag && time >= roundAt)
                WatchRound();
            if (bestQueued && time >= bestAt && playing == null && waiting == null && queuedTagger == NoOne)
            {
                bestQueued = false;
                waiting = best;
            }

            if (waiting != null)
            {
                Shot shot = waiting;
                waiting = null;
                Stop();
                Begin(shot);
            }
            if (playing != null)
                Play();
        }

        #region Playing

        private void Begin(Shot shot)
        {
            castCount = shot.clip.Nearest(shot.at, shot.tagger, cast);
            if (castCount == 0)
                return;
            // Whoever was tagged has to be in it, also when others were closer
            if (System.Array.IndexOf(cast, shot.tagged, 0, castCount) < 0)
            {
                castCount = Mathf.Min(castCount + 1, MostGhosts);
                cast[castCount - 1] = shot.tagged;
            }
            playing = shot;
            built = 0;
            clock = Mathf.Max(shot.at - Before, shot.clip.Start);
            pictureAt = 0f;
        }

        private void Stop()
        {
            playing = null;
            foreach (LagGhost.Ghost ghost in ghosts.Values)
                if (ghost.Holder != null)
                    Destroy(ghost.Holder);
            ghosts.Clear();
            rigs.Clear();
            real.Clear();
            if (screen != null)
                screen.SetActive(false);
        }

        private static VRRig RigOf(int actor)
        {
            if (Networking.LocalPlayer != null && Networking.LocalPlayer.ActorNumber == actor)
                return References.LocalRig;
            NetPlayer player = ManagerRegistry.NetworkSystem.GetPlayer(actor);
            return player == null ? null : Players.GetVRRigFromPlayer(player);
        }

        private void Play()
        {
            // One copy each frame, so it never makes the game stutter
            if (built < castCount)
            {
                int actor = cast[built++];
                VRRig rig = RigOf(actor);
                if (rig == null || rig.mainSkin == null)
                    return;
                LagGhost.Ghost ghost = LagGhost.Create(rig, true);
                ghost.Holder.name = "iiMenu_TagCamGhost";
                ghost.Skin.updateWhenOffscreen = true;
                // It is drawn by hand right after it moves
                ghost.Skin.forceMatrixRecalculationPerRender = true;
                ghost.Skin.forceRenderingOff = true;
                ghosts[actor] = ghost;
                rigs[actor] = rig;
                if (built == castCount)
                    FindReal();
                return;
            }
            if (!ghosts.ContainsKey(playing.tagger))
            {
                Stop();
                return;
            }
            if (real.Count == 0)
                FindReal();

            clock += Time.deltaTime;
            float last = Mathf.Min(playing.at + After, playing.clip.End);
            if (clock > last + Hold)
            {
                Stop();
                return;
            }
            Place();
            if (Time.unscaledTime < pictureAt)
                return;
            pictureAt = Time.unscaledTime + 1f / PictureRate;
            Draw(Mathf.Min(clock, last));
        }

        // The real players are in the same place, and must not be in the picture of the past
        private void FindReal()
        {
            real.Clear();
            foreach (VRRig rig in Players.ActiveRigs)
                Find(rig);
            Find(References.LocalRig);
        }

        private void Find(VRRig rig)
        {
            if (rig == null)
                return;
            rig.GetComponentsInChildren(false, found);
            real.AddRange(found);
        }

        private void Draw(float time)
        {
            if (lens == null)
            {
                picture = new RenderTexture(Wide, High, 24);
                lens = ToyPlayer.MakeCamera("iiMenu_TagCamLens", transform, picture);
                lens.orthographic = false;
            }
            foreach (KeyValuePair<int, LagGhost.Ghost> pair in ghosts)
            {
                LagGhost.Ghost ghost = pair.Value;
                VRRig rig = rigs[pair.Key];
                bool there = playing.clip.Sample(time, pair.Key, out TagClip.Pose pose) && ghost.Holder != null && rig != null && rig.myIk != null;
                if (ghost.Holder != null)
                    ghost.Holder.SetActive(there);
                if (!there)
                    continue;
                LagGhost.Place(ghost, rig, pose.rig);
                ghost.Holder.transform.localScale = Vector3.one * pose.scale;
                if (rig.materialsToChangeTo != null && pose.material < rig.materialsToChangeTo.Length && rig.materialsToChangeTo[pose.material] != null)
                    ghost.Skin.sharedMaterial = rig.materialsToChangeTo[pose.material];
                if (pair.Key != playing.tagger)
                    continue;
                Quaternion look = pose.rig.rotation * pose.rig.head;
                lens.transform.SetPositionAndRotation(ghost.Head.position + look * new Vector3(0f, 0.08f, 0.1f) * pose.scale, look);
                lens.fieldOfView = View;
                lens.nearClipPlane = 0.02f * pose.scale;
                // You look out of this head, so only the arms may be in the way
                ghost.Head.localScale = Vector3.one * 0.001f;
            }

            foreach (Renderer part in real)
                if (part != null && !part.forceRenderingOff)
                {
                    part.forceRenderingOff = true;
                    hidden.Add(part);
                }
            bool showed = screen != null && screen.activeSelf;
            if (showed)
                screen.SetActive(false);
            foreach (LagGhost.Ghost ghost in ghosts.Values)
                if (ghost.Skin != null)
                    ghost.Skin.forceRenderingOff = false;
            try
            {
                lens.Render();
            }
            finally
            {
                foreach (LagGhost.Ghost ghost in ghosts.Values)
                    if (ghost.Skin != null)
                        ghost.Skin.forceRenderingOff = true;
                foreach (Renderer part in hidden)
                    if (part != null)
                        part.forceRenderingOff = false;
                hidden.Clear();
            }
            Screen();
        }

        private void Screen()
        {
            if (screen == null)
            {
                float high = ScreenWidth * High / Wide;
                screen = new GameObject("iiMenu_TagCamScreen");
                DontDestroyOnLoad(screen);
                frame = new Material(ToyPlayer.UnlitShader);
                paint = new Material(ToyPlayer.UnlitShader) { color = Color.white, mainTexture = picture };
                Quad("Frame", new Vector3(0f, 0.012f, 0.002f), new Vector3(ScreenWidth + 0.014f, high + 0.046f, 1f), frame);
                Quad("Picture", Vector3.zero, new Vector3(ScreenWidth, high, 1f), paint);
                caption = TrialView.Text("Caption", screen.transform, 0.17f);
                caption.transform.localPosition = new Vector3(0f, high * 0.5f + 0.005f, -0.001f);
                caption.rectTransform.sizeDelta = new Vector2(ScreenWidth, 0.03f);
                caption.overflowMode = TextOverflowModes.Ellipsis;
            }
            frame.color = ToyPlayer.PanelColor;
            caption.color = ToyPlayer.TextColor;
            caption.SafeSetText(playing.title);
            screen.SetActive(true);
            Place();
        }

        private void Quad(string name, Vector3 at, Vector3 size, Material material)
        {
            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            DestroyImmediate(quad.GetComponent<Collider>());
            quad.name = name;
            quad.layer = LightingPass.OverlayLayer;
            quad.transform.SetParent(screen.transform, false);
            quad.transform.localPosition = at;
            quad.transform.localScale = size;
            quad.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        private void Place()
        {
            if (screen == null || !screen.activeSelf)
                return;
            float scale = ToyPlayer.Scale;
            Transform eye = ToyPlayer.Camera;
            if (!DesktopHands.InVR)
            {
                screen.transform.SetPositionAndRotation(eye.TransformPoint(new Vector3(-0.36f, -0.2f, 0.6f) * scale), eye.rotation);
                screen.transform.localScale = Vector3.one * scale;
                return;
            }
            ToyPlayer.Hand(!RightHand, out Vector3 hand, out _);
            Vector3 at = hand + Vector3.up * (0.17f * scale), away = at - eye.position;
            screen.transform.SetPositionAndRotation(at, Quaternion.LookRotation(away.sqrMagnitude > 0.0001f ? away : eye.forward));
            screen.transform.localScale = Vector3.one * scale;
        }

        #endregion
    }
}
