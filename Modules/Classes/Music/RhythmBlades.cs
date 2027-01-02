/*
 * ii's Stupid Menu  Modules/Classes/Music/RhythmBlades.cs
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

using iiMenu.Core;
using iiMenu.Libraries.Core;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes
{
    /// <summary>Blocks fly at you in time with a MIDI song, to be cut in the direction of their arrow. Friends with the same song can watch.</summary>
    public sealed class RhythmBlades : MusicPart
    {
        private const string User = "Rhythm Blades", ScoreFile = PluginInfo.BaseDirectory + "/RhythmScores.json";
        private const byte State = 1, Results = 2, Missed = 1, WasCut = 2;
        private const int Rows = 6, FewestBlocks = 10, MostWatched = 3;
        private const float HitAt = 0.6f, Speed = 7f, Ahead = 2f, LeadIn = 3f, Half = 0.12f, Reach = 0.165f, Slowest = 1.5f, WatchDelay = 1f;

        public static readonly RhythmBlades Instance = new RhythmBlades();
        public static float Volume = 0.6f, Offset;
        private static int difficulty = 1, blade;
        private static bool on;
        private static Stage mine;
        private static readonly Dictionary<int, Stage> others = new Dictionary<int, Stage>();
        private static Dictionary<string, int> best;

        public static readonly string[] BladeNames = ToyArsenal.All.Where(weapon => weapon.fire == ToyFire.Melee).Select(weapon => weapon.name).OrderBy(name => name != "Energy Sword").ToArray();
        private static readonly Color32[] handColors = { ToyKit.Rgb(255, 122, 36), ToyKit.Rgb(58, 156, 255) };

        public override byte Bit => 8;

        private static float LaneAt(int lane) => (lane - 1.5f) * 0.3f;
        private static float RowAt(int row) => -0.58f + row * 0.27f;

        #region Looks

        private static readonly Mesh[] whole = new Mesh[2], left = new Mesh[2], right = new Mesh[2];

        private static void MakeMeshes()
        {
            if (whole[0] != null)
                return;
            Color32 white = ToyKit.Rgb(255, 255, 255), dark = ToyKit.Rgb(26, 28, 34);
            for (int i = 0; i < 2; i++)
            {
                ToyMesh block = new ToyMesh().Box(Vector3.zero, Vector3.one * (Half * 2f - 0.02f), handColors[i]);
                foreach (float x in new[] { -1f, 1f })
                    foreach (float y in new[] { -1f, 1f })
                        block.Box(new Vector3(x * Half, y * Half, 0f) * 0.95f, new Vector3(0.022f, 0.022f, Half * 2f), dark).Box(new Vector3(x * Half, 0f, y * Half) * 0.95f, new Vector3(0.022f, Half * 2f, 0.022f), dark).Box(new Vector3(0f, x * Half, y * Half) * 0.95f, new Vector3(Half * 2f, 0.022f, 0.022f), dark);
                // The arrow points the way to cut
                float front = -Half - 0.004f;
                whole[i] = block.Tri(new Vector3(-0.075f, 0.01f, front), new Vector3(0f, 0.085f, front), new Vector3(0.075f, 0.01f, front), white, true).Box(new Vector3(0f, -0.035f, front), new Vector3(0.034f, 0.09f, 0.002f), white, glow: true).Build();
                left[i] = new ToyMesh().Box(new Vector3(-Half * 0.5f, 0f, 0f), new Vector3(Half - 0.01f, Half * 2f, Half * 2f), handColors[i]).Box(new Vector3(-0.003f, 0f, 0f), new Vector3(0.006f, Half * 2f, Half * 2f), white, glow: true).Build();
                right[i] = new ToyMesh().Box(new Vector3(Half * 0.5f, 0f, 0f), new Vector3(Half - 0.01f, Half * 2f, Half * 2f), handColors[i]).Box(new Vector3(0.003f, 0f, 0f), new Vector3(0.006f, Half * 2f, Half * 2f), white, glow: true).Build();
            }
        }

        private static Transform Copy(string name, Mesh mesh, Transform parent)
        {
            MeshRenderer renderer = ToyKit.Quad(name, parent, ToyKit.Solid);
            renderer.GetComponent<MeshFilter>().sharedMesh = mesh;
            return renderer.transform;
        }

        private sealed class Block
        {
            public Transform root, full, one, two;
            public int index, hand;
            public float cutAt;
            public Vector3 throwWay;
            public bool inUse;
        }

        private sealed class Blade
        {
            public GameObject model;
            public AudioSource loop;
            public TrailRenderer trail;
            public ToyWeapon weapon;
            public Vector3 lastStart, lastEnd;
            public bool known;

            public Blade(int hand, Transform root)
            {
                weapon = ToyArsenal.All.First(one => one.name == BladeNames[blade]);
                ToyHolder.MakeModel(weapon, out model, out _, out loop);
                model.transform.SetParent(root, true);
                Color32 color = handColors[hand];
                bool energy = weapon.name == "Energy Sword";
                new ToyMesh().Tube(energy ? weapon.bladeStart : Vector3.forward * 0.055f, energy ? weapon.bladeEnd : Vector3.forward * 0.085f, energy ? 0.022f : 0.032f, energy ? 0.019f : 0.032f, color, 10, true).Make("Color", model.transform);
                GameObject tip = new GameObject("Trail");
                tip.transform.SetParent(model.transform, false);
                tip.transform.localPosition = Vector3.Lerp(weapon.bladeStart, weapon.bladeEnd, 0.85f);
                trail = tip.AddComponent<TrailRenderer>();
                trail.sharedMaterial = ToyKit.Painted;
                trail.time = 0.12f;
                trail.minVertexDistance = 0.02f;
                trail.startWidth = 0.16f;
                trail.endWidth = 0.02f;
                trail.startColor = new Color(color.r / 255f, color.g / 255f, color.b / 255f, 0.55f);
                trail.endColor = new Color(color.r / 255f, color.g / 255f, color.b / 255f, 0f);
                model.SetActive(false);
            }

            public void Show(bool shown)
            {
                if (model.activeSelf == shown)
                    return;
                model.SetActive(shown);
                trail.Clear();
                known = false;
                if (shown && loop != null && loop.clip != null)
                    loop.Play();
            }

            public void Hold(Vector3 at, Quaternion turn, float size)
            {
                model.transform.localScale = Vector3.one * size;
                model.transform.SetPositionAndRotation(at, turn * Quaternion.Euler(-40f, 0f, 0f));
                if (loop != null)
                    loop.volume = 0.12f * ToyWorld.Volume;
            }
        }

        #endregion

        private sealed class Stage
        {
            public readonly MusicThing thing;
            public readonly Transform root;
            private readonly AudioSource speaker;
            private readonly bool own;
            private readonly List<Block> blocks = new List<Block>();
            private readonly TextMeshPro text;
            private readonly Transform track;
            private Blade[] blades;
            private int bladeMade = -1;
            public MusicSong song;
            public RhythmBlock[] map;
            public ulong hash;
            public int level, started, next, answered;
            public bool playing;
            public float time, loadAt;
            private int triedVersion = -1;
            private double startsAt;
            private float fixAt;
            public RhythmRun run = new RhythmRun();
            public byte[] results = new byte[0];
            public string shown;

            public Stage(bool own)
            {
                this.own = own;
                MakeMeshes();
                thing = new MusicThing("iiMenu_RhythmBlades", own, false, new Vector3(0f, -0.52f, 0.5f), new Vector3(0.06f, 0.01f, 0.01f), 0.5f, 2f);
                root = thing.root;
                ToyMesh mesh = new ToyMesh();
                Color32 rail = ToyKit.Rgb(74, 80, 96), line = ToyKit.Rgb(122, 132, 156);
                const float floor = -0.82f, end = HitAt + Speed * Ahead;
                mesh.Box(new Vector3(0f, floor - 0.02f, (HitAt + end) * 0.5f), new Vector3(1.3f, 0.02f, end - HitAt + 0.4f), ToyKit.Rgb(24, 26, 33));
                for (int i = 0; i < 2; i++)
                    mesh.Box(new Vector3(i == 0 ? -0.67f : 0.67f, floor, (HitAt + end) * 0.5f), new Vector3(0.03f, 0.05f, end - HitAt + 0.4f), handColors[i], glow: true);
                for (int i = 1; i < 4; i++)
                    mesh.Box(new Vector3((i - 2) * 0.3f, floor - 0.008f, (HitAt + end) * 0.5f), new Vector3(0.008f, 0.006f, end - HitAt), rail);
                mesh.Box(new Vector3(0f, floor, HitAt), new Vector3(1.3f, 0.012f, 0.03f), line, glow: true);
                track = mesh.Make("Track", root).transform;
                track.gameObject.SetActive(false);
                speaker = ToyWorld.Speaker("Song", root);
                speaker.transform.localPosition = new Vector3(0f, 0f, 1.5f);
                speaker.minDistance = 3f;
                text = new GameObject("Score").AddComponent<TextMeshPro>();
                text.transform.SetParent(root, false);
                text.transform.localPosition = new Vector3(0f, 0.62f, 3.4f);
                text.rectTransform.sizeDelta = new Vector2(4f, 1.2f);
                text.alignment = TextAlignmentOptions.Center;
                text.fontSize = 2.6f;
            }

            public void Say(string line)
            {
                if (line == shown)
                    return;
                shown = line;
                ToyPlayer.StyleText(text, line, false);
            }

            public void Load(ulong wanted, int wantedLevel)
            {
                if (wanted == hash && wantedLevel == level && (song != null || wanted == 0 || triedVersion == MusicFiles.Version))
                    return;
                if (wanted != hash || wantedLevel != level)
                {
                    Halt();
                    MusicFiles.Return(song);
                    song = null;
                    map = null;
                }
                hash = wanted;
                level = wantedLevel;
                triedVersion = MusicFiles.Version;
                if (wanted == 0)
                    return;
                if (!own && (Time.unscaledTime < loadAt || others.Values.Count(stage => stage.song != null) >= MostWatched))
                {
                    triedVersion = -1;
                    return;
                }
                MusicTrack found = MusicFiles.ByHash(wanted);
                if (found == null || !found.midi)
                    return;
                loadAt = Time.unscaledTime + 1.5f;
                song = MusicFiles.Take(found);
            }

            public bool Ready()
            {
                if (song?.clip == null || song.notes == null)
                    return false;
                if (map == null)
                {
                    map = RhythmMap.Make(song.notes, level);
                    next = 0;
                }
                return map.Length >= FewestBlocks;
            }

            /// <summary>Starts the song in three seconds.</summary>
            public void Begin()
            {
                run = new RhythmRun();
                results = new byte[map.Length];
                next = answered = 0;
                time = -LeadIn;
                startsAt = AudioSettings.dspTime + LeadIn;
                started = unchecked(MusicNet.Clock + (int)(LeadIn * 1000f));
                speaker.clip = song.clip;
                speaker.time = 0f;
                speaker.PlayScheduled(startsAt);
                playing = true;
                track.gameObject.SetActive(true);
            }

            public bool TooShort => song != null && (song.failed || map != null && map.Length < FewestBlocks);

            public void Halt()
            {
                playing = false;
                speaker.Stop();
                track.gameObject.SetActive(false);
                foreach (Block block in blocks)
                    Free(block);
                if (blades != null)
                    foreach (Blade one in blades)
                        one.Show(false);
            }

            private static void Free(Block block)
            {
                block.inUse = false;
                block.root.gameObject.SetActive(false);
            }

            private void Keep()
            {
                // The sound card only tells its time in steps, so the frames fill what is between them
                double real = AudioSettings.dspTime - startsAt;
                time += Time.unscaledDeltaTime;
                float off = (float)(real - time);
                time += Mathf.Abs(off) > 0.08f ? off : off * Mathf.Min(1f, Time.unscaledDeltaTime * 5f);
            }

            private void Follow()
            {
                time = MusicNet.Since(started) - WatchDelay;
                if (time < 0f || time > song.clip.length - 0.1f)
                    return;
                if (speaker.isPlaying && (Mathf.Abs(speaker.time - time) < 0.15f || Time.unscaledTime < fixAt))
                    return;
                fixAt = Time.unscaledTime + 2f;
                speaker.clip = song.clip;
                speaker.time = time;
                speaker.Play();
            }

            /// <summary>Moves the blocks. True when the song is over.</summary>
            public bool Update(VRRig rig)
            {
                thing.Update(own && !playing, out _);
                MoveHalves();
                if (!playing)
                    return false;
                if (!own && !Ready())
                    return false;
                speaker.volume = Volume * (own ? 1f : MusicDuck.Level * Mathf.Clamp01((50f - Vector3.Distance(root.position, ToyPlayer.Head)) / 15f));
                if (own)
                    Keep();
                else
                {
                    Follow();
                    if (!track.gameObject.activeSelf)
                        track.gameObject.SetActive(true);
                }

                float now = time - (own ? Offset : 0f);
                while (!own && next < map.Length && map[next].time < now - 0.1f)
                    next++;
                while (next < map.Length && map[next].time - now < Ahead)
                    Spawn(next++);

                HoldBlades(rig);
                foreach (Block block in blocks)
                {
                    if (!block.inUse || block.cutAt > 0f)
                        continue;
                    float left = map[block.index].time - now;
                    Vector3 spot = block.root.localPosition;
                    spot.z = HitAt + left * Speed;
                    block.root.localPosition = spot;
                    if (!own)
                    {
                        if (left <= 0f && results[block.index] == WasCut)
                            Cut(block, Vector3.zero);
                        else if (left < -0.5f)
                            Free(block);
                        continue;
                    }
                    if (spot.z < HitAt + 0.9f && Struck(block, left))
                        continue;
                    if (spot.z < HitAt - 0.55f)
                    {
                        Free(block);
                        Answer(block.index, 0);
                    }
                }
                if (own)
                    foreach (Blade one in blades)
                        Remember(one);

                float last = map[map.Length - 1].time;
                return now > last + 1.5f;
            }

            private void Spawn(int index)
            {
                RhythmBlock made = map[index];
                Block block = blocks.Find(one => !one.inUse && one.hand == made.hand);
                if (block == null)
                {
                    block = new Block { root = new GameObject("Block").transform, hand = made.hand };
                    block.root.SetParent(root, false);
                    block.full = Copy("Whole", whole[made.hand], block.root);
                    block.one = Copy("Left", left[made.hand], block.root);
                    block.two = Copy("Right", right[made.hand], block.root);
                    blocks.Add(block);
                }
                block.inUse = true;
                block.index = index;
                block.cutAt = 0f;
                block.root.localPosition = new Vector3(LaneAt(made.lane), RowAt(made.row), HitAt + Ahead * Speed);
                block.root.localRotation = Quaternion.Euler(0f, 0f, -45f * made.turn);
                block.full.gameObject.SetActive(true);
                block.one.gameObject.SetActive(false);
                block.two.gameObject.SetActive(false);
                block.root.gameObject.SetActive(true);
            }

            private void Answer(int index, int points)
            {
                if (points > 0)
                    run.Hit(points);
                else
                    run.Miss();
                results[index] = points > 0 ? WasCut : Missed;
            }

            private void Cut(Block block, Vector3 way)
            {
                block.cutAt = Time.time;
                block.throwWay = way;
                block.full.gameObject.SetActive(false);
                block.one.gameObject.SetActive(true);
                block.two.gameObject.SetActive(true);
                ToyWorld.Play("slice", block.root.position, 0.45f, share: null);
                Color32 color = handColors[block.hand];
                ToyWorld.Sparks(block.root.position, root.TransformDirection(way) * 0.3f, color, 10, 3f, 0.025f, 0.4f);
            }

            private void MoveHalves()
            {
                foreach (Block block in blocks)
                {
                    if (!block.inUse || block.cutAt <= 0f)
                        continue;
                    float age = Time.time - block.cutAt;
                    if (age > 0.6f)
                    {
                        Free(block);
                        continue;
                    }
                    Vector3 down = Quaternion.Inverse(block.root.localRotation) * (block.throwWay * age * 0.5f + Vector3.down * (4f * age * age));
                    block.one.localPosition = down + Vector3.left * (age * 1.3f);
                    block.two.localPosition = down + Vector3.right * (age * 1.3f);
                    block.one.localRotation = Quaternion.Euler(0f, 0f, age * 200f);
                    block.two.localRotation = Quaternion.Euler(0f, 0f, age * -200f);
                }
            }

            #region Blades

            private void HoldBlades(VRRig rig)
            {
                if (blades == null || bladeMade != blade)
                {
                    DropBlades();
                    blades = new[] { new Blade(0, ToyWorld.Root), new Blade(1, ToyWorld.Root) };
                    bladeMade = blade;
                }
                if (own && !DesktopHands.InVR)
                {
                    bool points = MusicThing.MouseRay(out Ray ray);
                    float away = 0f;
                    points &= new Plane(-root.forward, root.TransformPoint(new Vector3(0f, 0f, HitAt))).Raycast(ray, out away);
                    blades[0].Show(false);
                    blades[1].Show(points);
                    if (!points)
                        return;
                    Vector3 hilt = root.TransformPoint(new Vector3(0f, -0.35f, 0.02f)), way = ray.GetPoint(away) - hilt;
                    float size = root.localScale.x;
                    blades[1].Hold(hilt, Quaternion.LookRotation(way, root.up) * Quaternion.Euler(40f, 0f, 0f), Mathf.Max(size, (way.magnitude + 0.25f * size) / blades[1].weapon.bladeEnd.magnitude));
                    return;
                }
                for (int i = 0; i < 2; i++)
                {
                    Vector3 at;
                    Quaternion turn;
                    bool shown = true;
                    if (own)
                        ToyPlayer.Hand(i == 0, out at, out turn);
                    else
                        shown = ToyPlayer.RigHand(rig, i == 0, out at, out turn);
                    blades[i].Show(shown);
                    if (shown)
                        blades[i].Hold(at, turn, own ? ToyPlayer.Scale : Mathf.Clamp(rig.scaleFactor, 0.05f, 10f));
                }
            }

            private void Ends(Blade one, out Vector3 start, out Vector3 end)
            {
                start = root.InverseTransformPoint(one.model.transform.TransformPoint(one.weapon.bladeStart));
                end = root.InverseTransformPoint(one.model.transform.TransformPoint(one.weapon.bladeEnd));
            }

            private void Remember(Blade one)
            {
                if (!one.model.activeSelf)
                    return;
                Ends(one, out one.lastStart, out one.lastEnd);
                one.known = true;
            }

            private bool Struck(Block block, float late)
            {
                RhythmBlock made = map[block.index];
                Vector3 middle = block.root.localPosition;
                for (int hand = 0; hand < 2; hand++)
                {
                    Blade one = blades[hand];
                    if (!one.known || !one.model.activeSelf)
                        continue;
                    Ends(one, out Vector3 start, out Vector3 end);
                    bool touched = false;
                    for (int step = 1; step <= 5 && !touched; step++)
                        touched = Crosses(Vector3.Lerp(one.lastStart, start, step / 5f) - middle, Vector3.Lerp(one.lastEnd, end, step / 5f) - middle, Reach);
                    if (!touched)
                        continue;
                    Vector3 move = end - one.lastEnd;
                    if (new Vector2(move.x, move.y).magnitude / Mathf.Max(Time.deltaTime, 0.001f) < Slowest)
                        continue;
                    float wanted = made.turn * 45f, went = Mathf.Atan2(move.x, move.y) * Mathf.Rad2Deg, off = Mathf.Abs(Mathf.DeltaAngle(wanted, went));
                    bool mouse = !DesktopHands.InVR, good = (mouse || hand == made.hand) && off <= RhythmMap.WidestCut;
                    Cut(block, Vector3.ClampMagnitude(move / Mathf.Max(Time.deltaTime, 0.001f), 4f));
                    int points = good ? RhythmMap.Points(off, late) : 0;
                    Answer(block.index, points);
                    ToyWorld.Say(block.root.position + root.forward * 0.3f, good ? points.ToString() : hand == made.hand || mouse ? "Wrong way" : "Wrong hand", good ? Color.white : new Color(1f, 0.35f, 0.3f), 0.55f);
                    if (!good)
                        ToyWorld.Play("thud", block.root.position, 0.6f, share: null);
                    if (!mouse)
                        ToyPlayer.Vibrate(hand == 0, good ? 1f : 0.4f, 0.05f);
                    return true;
                }
                return false;
            }

            private void DropBlades()
            {
                if (blades == null)
                    return;
                foreach (Blade one in blades)
                    Object.Destroy(one.model);
                blades = null;
            }

            #endregion

            public void Remove()
            {
                DropBlades();
                MusicFiles.Return(song);
                thing.Remove();
            }
        }

        /// <summary>If a line goes through a box around zero.</summary>
        public static bool Crosses(Vector3 from, Vector3 to, float half)
        {
            float first = 0f, last = 1f;
            for (int i = 0; i < 3; i++)
            {
                float way = to[i] - from[i];
                if (Mathf.Abs(way) < 1e-6f)
                {
                    if (Mathf.Abs(from[i]) > half)
                        return false;
                    continue;
                }
                float a = (-half - from[i]) / way, b = (half - from[i]) / way;
                first = Mathf.Max(first, Mathf.Min(a, b));
                last = Mathf.Min(last, Mathf.Max(a, b));
            }
            return first <= last;
        }

        #region Panel

        private static ToyPanel panel, stop;
        private static TextMeshProUGUI head;
        private static int page, shownVersion = -1;
        private static ulong chosen;
        private static bool starting;
        private static string headline;

        private static List<MusicTrack> Songs => MusicFiles.Tracks.FindAll(track => track.midi);

        private static void BuildPanel()
        {
            panel?.Remove();
            shownVersion = MusicFiles.Version;
            List<MusicTrack> songs = Songs;
            int pages = Mathf.Max(1, (songs.Count + Rows - 1) / Rows);
            page = (page % pages + pages) % pages;
            panel = new ToyPanel("Songs", mine.root, new Vector2(1000f, 960f), 0.62f);
            panel.root.localPosition = new Vector3(0f, -0.15f, 0.5f);
            Transform sheet = panel.Page("Songs");
            panel.Box(sheet, new Rect(Vector2.zero, panel.size), corner: 30f);
            head = panel.Text(sheet, new Rect(40f, 16f, 920f, 110f), headline ?? "Rhythm Blades", 56f);
            for (int i = 0; i < Rows && page * Rows + i < songs.Count; i++)
            {
                MusicTrack one = songs[page * Rows + i];
                Rect row = new Rect(30f, 136f + i * 108f, 940f, 98f);
                panel.Button(sheet, row, "", () => chosen = one.hash, () => chosen == one.hash);
                ToyPlayer.StyleText(panel.Text(sheet, new Rect(60f, row.y, 640f, 98f), "", 42f, TextAlignmentOptions.Left), one.name.Replace('<', '(').Replace('>', ')'), false);
                int score = Best(one.hash);
                if (score > 0)
                    panel.Text(sheet, new Rect(710f, row.y, 230f, 98f), score.ToString("N0"), 38f, TextAlignmentOptions.Right);
            }
            if (songs.Count == 0)
                panel.Text(sheet, new Rect(60f, 300f, 880f, 300f), "No MIDI songs yet.\nGet some from the MIDI Player\nor put files in iisStupidMenu/MIDI.", 50f);
            panel.Button(sheet, new Rect(30f, 836f, 130f, 98f), "Up", () => Turn(-1), height: 40f);
            panel.Button(sheet, new Rect(170f, 836f, 150f, 98f), "Down", () => Turn(1), height: 40f);
            panel.Button(sheet, new Rect(340f, 836f, 300f, 98f), RhythmMap.Names[difficulty], () => ToyPlayer.Cycle("Change Rhythm Difficulty", true), height: 44f);
            panel.Button(sheet, new Rect(660f, 836f, 310f, 98f), "Start", Start, () => starting, 48f);
        }

        private static void Turn(int way)
        {
            page += way;
            shownVersion = -1;
        }

        private static void Headline(string text)
        {
            if (headline == text)
                return;
            headline = text;
            if (head != null)
                ToyPlayer.StyleText(head, text ?? "Rhythm Blades");
        }

        private static void Start()
        {
            if (chosen == 0)
            {
                Headline("Pick a song first");
                return;
            }
            mine.Load(chosen, difficulty);
            starting = true;
            Headline("Getting the song ready");
        }

        private static void TryStart()
        {
            bool ready = mine.Ready();
            if (mine.TooShort)
            {
                starting = false;
                Headline("This song has too few notes");
                return;
            }
            if (mine.song == null)
                starting = false;
            if (!ready)
                return;
            // Where you stand now is where the blocks go
            mine.thing.Summon(0.01f, 0f);
            mine.Begin();
            starting = false;
            panel.Remove();
            panel = null;
            stop = new ToyPanel("Stop", mine.root, new Vector2(300f, 130f), 0.18f);
            stop.root.localPosition = new Vector3(-0.72f, -0.45f, 0.25f);
            stop.root.localRotation = Quaternion.Euler(20f, -60f, 0f);
            stop.Button(stop.Page("Stop"), new Rect(0f, 0f, 300f, 130f), "Stop", () => End(false), color: new Color(0.72f, 0.18f, 0.18f));
            SendState(-1);
        }

        private static void End(bool finished)
        {
            if (!mine.playing)
                return;
            sendAt = 0f;
            SendResults();
            RhythmRun run = mine.run;
            mine.Halt();
            stop?.Remove();
            stop = null;
            if (finished)
            {
                string key = Key(mine.hash);
                bool record = run.Score > Best(mine.hash);
                if (record)
                {
                    best[key] = run.Score;
                    try { File.WriteAllText(ScoreFile, Files.ToJson(best)); }
                    catch (Exception e) { Logs.LogWarning($"Could not save the scores of Rhythm Blades: {e.Message}"); }
                }
                headline = $"{RhythmMap.Rank(run.Share)}   {run.Score:N0}{(record ? "   New best" : "")}\n<size=60%>{run.Cut} of {run.Done} cut, longest row {run.BestCombo}</size>";
            }
            else
                headline = null;
            mine.Say("");
            shownVersion = -1;
            SendState(-1);
        }

        private static string Key(ulong hash) => $"{hash:X16}{difficulty}";

        private static int Best(ulong hash)
        {
            if (best == null)
                try { best = File.Exists(ScoreFile) ? Files.FromJson<Dictionary<string, int>>(File.ReadAllText(ScoreFile)) : null; }
                catch (Exception e) { Logs.LogWarning($"Could not read the scores of Rhythm Blades: {e.Message}"); }
            best ??= new Dictionary<string, int>();
            return best.TryGetValue(Key(hash), out int score) ? score : 0;
        }

        #endregion

        public static void ChangeDifficulty(int index)
        {
            difficulty = index;
            shownVersion = -1;
        }

        public static void ChangeBlade(int index) => blade = index;

        public static void Enable()
        {
            ToyWorld.Use(User);
            ToyKit.Warm("slice", "thud", "click", "hum");
            MusicFiles.Use();
            MusicNet.Use(Instance);
            on = true;
        }

        public static void Disable()
        {
            on = false;
            MusicNet.Drop(Instance);
            foreach (Stage stage in others.Values)
                stage.Remove();
            others.Clear();
            mine?.Remove();
            mine = null;
            panel = stop = null;
            head = null;
            headline = null;
            starting = false;
            shownVersion = -1;
            foreach (Mesh[] meshes in new[] { whole, left, right })
                for (int i = 0; i < 2; i++)
                {
                    if (meshes[i] != null)
                        Object.Destroy(meshes[i]);
                    meshes[i] = null;
                }
            MusicFiles.Drop();
            ToyWorld.Drop(User);
        }

        public static void Summon()
        {
            if (!on)
                ToyPlayer.TurnOn(User);
            if (mine != null && !mine.playing)
                mine.thing.Summon(0.01f, 0f);
        }

        public static void Update()
        {
            if (!on || !ToyPlayer.Ready || !ToyWorld.Exists)
                return;
            MusicNet.Update();
            MusicDuck.Update();
            if (mine == null)
            {
                mine = new Stage(true);
                Summon();
            }

            if (starting)
                TryStart();
            if (!mine.playing)
            {
                if (shownVersion != MusicFiles.Version)
                    BuildPanel();
                panel.Update();
            }
            else
                stop.Update();
            if (MusicThing.Clicked(out Ray ray))
                (mine.playing ? stop : panel)?.Click(ray);

            bool over = mine.Update(null);
            if (mine.playing)
            {
                RhythmRun run = mine.run;
                mine.Say(mine.time < 0f ? Mathf.CeilToInt(-mine.time).ToString() : Line(run.Score, run.Combo, run.Share));
                SendResults();
                if (over)
                    End(true);
            }

            foreach (KeyValuePair<int, Stage> other in others)
            {
                other.Value.Load(other.Value.hash, other.Value.level);
                other.Value.Update(MusicNet.RigOf(other.Key));
            }
        }

        private static string Line(int score, int combo, float share) => $"{score:N0}\n<size=55%>x{RhythmMap.Multiplier(combo)}   {combo}   {share * 100f:0}%</size>";

        #region Others

        private static float sendAt;

        private static void SendState(int target) => MusicNet.Send(Instance, target, true, State, writer =>
        {
            mine.thing.Place.Write(writer);
            writer.Write(mine.playing);
            writer.Write(mine.hash);
            writer.Write((byte)mine.level);
            writer.Write(mine.started);
        });

        // Only what became of each block since the last time
        private static void SendResults()
        {
            byte[] results = mine.results;
            if (Time.unscaledTime < sendAt || mine.answered >= results.Length)
                return;
            int first = mine.answered, count = 0;
            while (first + count < results.Length && count < 60 && results[first + count] != 0)
                count++;
            if (count == 0)
                return;
            sendAt = Time.unscaledTime + 0.3f;
            mine.answered += count;
            MusicNet.Send(Instance, -1, true, Results, writer =>
            {
                // The song can drift away from the clock of the room, so what you hear decides
                writer.Write(unchecked(MusicNet.Clock - (int)(mine.time * 1000f)));
                writer.Write(mine.run.Score);
                writer.Write((ushort)mine.run.Combo);
                writer.Write((byte)Mathf.RoundToInt(mine.run.Share * 100f));
                writer.Write((ushort)first);
                writer.Write((byte)count);
                writer.Write(results, first, count);
            });
        }

        public override void Joined(int actor)
        {
            if (mine != null)
                SendState(actor);
        }

        public override void Left(int actor)
        {
            if (others.TryGetValue(actor, out Stage stage))
                stage.Remove();
            others.Remove(actor);
        }

        public override void Receive(int sender, byte kind, BinaryReader reader)
        {
            if (!ToyWorld.Exists || !ToyPlayer.Ready)
                return;
            others.TryGetValue(sender, out Stage stage);
            if (kind == State)
            {
                MusicPlace place = MusicPlace.Read(reader);
                bool playing = reader.ReadBoolean();
                ulong hash = reader.ReadUInt64();
                byte level = reader.ReadByte();
                int started = reader.ReadInt32();
                if (level >= RhythmMap.Names.Length)
                    return;
                if (stage == null)
                {
                    others[sender] = stage = new Stage(false);
                    stage.thing.Place = place;
                    stage.thing.Snap();
                }
                else if (MusicNet.CanReach(sender, place.position))
                    stage.thing.Place = place;
                stage.Load(hash, level);
                stage.Halt();
                stage.playing = playing;
                stage.started = started;
                stage.next = 0;
                stage.results = new byte[RhythmMap.Most];
                stage.Say(playing ? MusicNet.NameOf(sender) : stage.shown ?? "");
                return;
            }
            if (kind != Results || stage == null)
                return;
            int start = reader.ReadInt32(), score = reader.ReadInt32(), combo = reader.ReadUInt16(), share = reader.ReadByte(), first = reader.ReadUInt16(), count = reader.ReadByte();
            byte[] results = reader.ReadBytes(count);
            if (score < 0 || share > 100 || results.Length != count || first + count > stage.results.Length)
                return;
            if (Mathf.Abs(unchecked(start - stage.started) / 1000f) < 5f)
                stage.started = start;
            Array.Copy(results, 0, stage.results, first, count);
            stage.Say($"<size=60%>{MusicNet.NameOf(sender).Replace('<', '(')}</size>\n{Line(score, combo, share / 100f)}");
        }

        #endregion
    }
}
