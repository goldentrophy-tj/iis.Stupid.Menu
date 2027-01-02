/*
 * ii's Stupid Menu  Modules/Classes/Music/KaraokeScreen.cs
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
using iiMenu.Libraries.Audio;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.QuickSongWS;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes
{
    /// <summary>
    /// The lines of the song that plays on a big screen, a mark for the note you sing and points. Lyrics are never sent:
    /// everyone looks up their own for the boombox or their own player, and others only get a hash of the song, your note and your points.
    /// </summary>
    public sealed class KaraokeScreen : MusicPart
    {
        private const string User = "Karaoke Screen";
        private const byte State = 1, Voice = 2;
        private const float Width = 1.7f, MicDelay = 0.12f, Lowest = 38f, Highest = 78f;
        private static readonly Vector2 size = new Vector2(1600f, 900f);
        private static readonly Rect lanes = new Rect(60f, 120f, 1480f, 300f);
        private static readonly Color[] colors = { new Color(1f, 0.68f, 0.2f), new Color(0.3f, 0.8f, 1f), new Color(0.55f, 1f, 0.45f), new Color(1f, 0.45f, 0.75f) };

        public static readonly KaraokeScreen Instance = new KaraokeScreen();
        private static bool on;
        private static float decideAt;
        private static Screen mine;
        private static readonly Dictionary<int, Screen> others = new Dictionary<int, Screen>();
        private static readonly Dictionary<int, Singer> singers = new Dictionary<int, Singer>();

        public override byte Bit => 4;

        private sealed class Singer
        {
            public string name;
            public ulong song;
            public float note, heardAt = -100f;
            public int points, line;
            public readonly List<Vector3> marks = new List<Vector3>();
        }

        private sealed class Screen
        {
            public readonly MusicThing thing;
            private readonly ToyPanel panel;
            private readonly TextMeshProUGUI title, now, next, scores;
            private readonly LineRenderer[] trails = new LineRenderer[colors.Length];
            private readonly Transform[] dots = new Transform[colors.Length];
            private readonly string[] shown = new string[4];

            public Screen(bool own)
            {
                float high = Width * size.y / size.x;
                thing = new MusicThing("iiMenu_Karaoke", own, false, new Vector3(0f, -high * 0.5f - 0.05f, 0f), new Vector3(0.5f, 0.02f, 0.02f), 0.3f, 8f);
                ToyMesh frame = new ToyMesh().Box(new Vector3(0f, 0f, 0.03f), new Vector3(Width + 0.06f, high + 0.06f, 0.04f), ToyKit.Rgb(30, 31, 38)).Tube(new Vector3(-0.5f, -high * 0.5f - 0.05f, 0f), new Vector3(0.5f, -high * 0.5f - 0.05f, 0f), 0.014f, 0.014f, ToyKit.Rgb(244, 140, 44), 10);
                foreach (float x in new[] { -1f, 1f })
                {
                    frame.Box(new Vector3(x * (Width * 0.5f + 0.13f), -0.05f, 0.03f), new Vector3(0.16f, high * 0.9f, 0.12f), ToyKit.Rgb(36, 38, 46));
                    for (int i = 0; i < 3; i++)
                        frame.Tube(new Vector3(x * (Width * 0.5f + 0.13f), -0.3f + i * 0.25f, -0.03f), new Vector3(x * (Width * 0.5f + 0.13f), -0.3f + i * 0.25f, -0.036f), 0.065f, 0.06f, ToyKit.Rgb(70, 74, 88), 20);
                }
                frame.Make("Frame", thing.root);

                panel = new ToyPanel("Screen", thing.root, size, Width);
                Transform page = panel.Page("Screen");
                panel.Box(page, new Rect(Vector2.zero, size), new Color(0.06f, 0.05f, 0.1f), 24f);
                panel.Box(page, new Rect(lanes.x, lanes.y, lanes.width, lanes.height), new Color(0.11f, 0.1f, 0.17f), 16f);
                for (int i = 1; i < 6; i++)
                    panel.Box(page, new Rect(lanes.x + 10f, lanes.y + i * lanes.height / 6f - 3f, lanes.width - 20f, 6f), new Color(0.22f, 0.2f, 0.32f), 1f);
                title = panel.Text(page, new Rect(60f, 24f, 1480f, 80f), "", 48f, color: new Color(0.75f, 0.75f, 0.85f));
                now = panel.Text(page, new Rect(50f, 440f, 1500f, 150f), "", 92f, color: Color.white);
                next = panel.Text(page, new Rect(50f, 590f, 1500f, 90f), "", 54f, color: new Color(0.55f, 0.55f, 0.66f));
                scores = panel.Text(page, new Rect(50f, 700f, 1500f, 170f), "", 52f, color: Color.white);
                MaterialPropertyBlock tint = new MaterialPropertyBlock();
                for (int i = 0; i < trails.Length; i++)
                {
                    LineRenderer trail = trails[i] = new GameObject("Voice").AddComponent<LineRenderer>();
                    trail.transform.SetParent(panel.root, false);
                    trail.transform.localPosition = Vector3.back * 3f;
                    trail.useWorldSpace = false;
                    trail.sharedMaterial = ToyKit.Painted;
                    trail.alignment = LineAlignment.TransformZ;
                    trail.shadowCastingMode = ShadowCastingMode.Off;
                    trail.textureMode = LineTextureMode.Stretch;
                    // Without this the far ends of the screen are drawn under the panel
                    trail.sortingOrder = 1;
                    trail.widthMultiplier = 14f;
                    trail.positionCount = 0;
                    trail.startColor = trail.endColor = colors[i];
                    MeshRenderer dot = ToyKit.Quad("Mark", panel.root, ToyKit.Painted);
                    dot.sortingOrder = 1;
                    tint.SetColor("_Color", colors[i]);
                    dot.SetPropertyBlock(tint);
                    dots[i] = dot.transform;
                    dots[i].localScale = Vector3.one * 64f;
                    dot.gameObject.SetActive(false);
                }
            }

            private static void Set(TextMeshProUGUI label, ref string before, string text)
            {
                if (before == text)
                    return;
                before = text;
                ToyPlayer.StyleText(label, text, false);
            }

            public void Show(string top, string line, string after, string points)
            {
                Set(title, ref shown[0], top);
                Set(now, ref shown[1], line);
                Set(next, ref shown[2], after);
                Set(scores, ref shown[3], points);
            }

            public void Draw(List<Singer> active)
            {
                for (int i = 0; i < trails.Length; i++)
                {
                    List<Vector3> marks = i < active.Count ? active[i].marks : null;
                    int count = marks?.Count ?? 0;
                    if (trails[i].positionCount != count)
                    {
                        trails[i].positionCount = count;
                        for (int point = 0; point < count; point++)
                            trails[i].SetPosition(point, marks[point]);
                    }
                    bool sings = count > 0 && active[i].note > 0f && Time.unscaledTime < active[i].heardAt + 0.4f;
                    if (dots[i].gameObject.activeSelf != sings)
                        dots[i].gameObject.SetActive(sings);
                    if (sings)
                        dots[i].localPosition = Vector3.Lerp(dots[i].localPosition, marks[count - 1] + Vector3.back * 5f, 1f - Mathf.Exp(-18f * Time.deltaTime));
                }
            }

            public void Remove() => thing.Remove();
        }

        #region Song

        private static ulong song, askedFor;
        private static string songTitle;
        private static List<Lyrics.Line> lines = new List<Lyrics.Line>();
        private static float at;
        private static bool paused, usedPlayer;
        private static int line = -1;
        private static SingScore score = new SingScore();
        private static string finale;
        private static float finaleUntil;

        private static ulong HashOf(string artist, string title)
        {
            using (SHA256 sha = SHA256.Create())
                return BitConverter.ToUInt64(sha.ComputeHash(Encoding.UTF8.GetBytes($"{artist}\n{title}".ToLowerInvariant())), 0) | 1;
        }

        private static string heardArtist, heardTitle;
        private static ulong heardHash;

        private static void Listen()
        {
            if (Boombox.Nearest(25f, out ulong hash, out string name, out float moment, out float length))
            {
                Change(hash, name);
                at = moment;
                paused = false;
                if (askedFor == hash)
                    return;
                askedFor = hash;
                // Names like "03 Artist - Song" or "Artist_-_Song" are common for files
                string clean = name.Replace('_', ' ').TrimStart('0', '1', '2', '3', '4', '5', '6', '7', '8', '9', '.', ' ');
                Coroutines.instance.StartCoroutine(Lyrics.Fetch("", clean.Length == 0 ? name : clean, length, () => on && song == hash, found => lines = found));
                return;
            }

            if (!File.Exists($"{PluginInfo.BaseDirectory}/QuickSong.exe"))
            {
                Change(0, null);
                return;
            }
            usedPlayer = true;
            List<Lyrics.Line> playing = Lyrics.Playing(out string artist, out string title, out at, out paused);
            if (string.IsNullOrEmpty(title) || title == "Unknown")
            {
                Change(0, null);
                return;
            }
            if (artist != heardArtist || title != heardTitle)
            {
                heardArtist = artist;
                heardTitle = title;
                heardHash = HashOf(artist, title);
            }
            Change(heardHash, string.IsNullOrEmpty(artist) ? title : $"{artist} - {title}");
            askedFor = 0;
            lines = playing;
        }

        private static void Change(ulong hash, string title)
        {
            if (hash == song)
                return;
            score.Finish();
            if (score.Lines > 2)
            {
                finale = Ranking(true);
                finaleUntil = Time.unscaledTime + 10f;
            }
            score = new SingScore();
            lines = new List<Lyrics.Line>();
            song = hash;
            songTitle = title;
            askedFor = 0;
            line = -1;
            foreach (Singer singer in singers.Values)
                singer.marks.Clear();
        }

        private static float EndOf(int index)
        {
            Lyrics.Line one = lines[index];
            float after = index + 1 < lines.Count ? lines[index + 1].Start : one.Start + 5f;
            return one.End > one.Start ? Mathf.Min(one.End, after) : after;
        }

        private static void FollowLines()
        {
            int index = line;
            if (index >= lines.Count || index >= 0 && lines[index].Start > at)
                index = -1;
            while (index + 1 < lines.Count && lines[index + 1].Start <= at)
                index++;
            if (index == line)
                return;
            line = index;
            foreach (Singer singer in singers.Values)
                singer.marks.Clear();
            if (index < 0 || lines[index].Text.Length == 0)
                score.Finish();
            else if (at - lines[index].Start < 0.6f)
                score.Begin(lines[index].Start, EndOf(index), lines[index].Text.Split(' ').Length);
        }

        // The words that were reached already light up
        private static string Lit()
        {
            if (line < 0)
                return lines.Count > 0 && lines[0].Start - at < 4f && lines[0].Start > at ? new string('.', Mathf.CeilToInt(lines[0].Start - at)) : "";
            Lyrics.Line one = lines[line];
            if (one.Text.Length == 0 || at > EndOf(line) + 3f)
                return "";
            string Safe(string text) => text.Replace('<', '(').Replace('>', ')');
            int reached = 0;
            if (one.Words.Count > 0)
            {
                while (reached < one.Words.Count && one.Words[reached].Start <= at)
                    reached++;
                if (litLine == line && litWord == reached)
                    return lit;
                lit = "<color=#FFB03A>" + Safe(string.Join(" ", one.Words.Take(reached).Select(word => word.Text))) + "</color> " + Safe(string.Join(" ", one.Words.Skip(reached).Select(word => word.Text)));
            }
            else
            {
                if (litLine == line && litWord == -1)
                    return lit;
                reached = -1;
                lit = Safe(one.Text);
            }
            litLine = line;
            litWord = reached;
            return lit;
        }

        private static string lit;
        private static int litLine = -2, litWord;

        #endregion

        #region Your voice

        private static LocalSpeech microphone;
        private static readonly SingPitch pitch = new SingPitch();
        private static bool noMicrophone;
        private static float quietSince;

        private static void Hear()
        {
            bool needed = song != 0 && !paused && lines.Count > 0;
            if (needed)
                quietSince = Time.unscaledTime;
            if (microphone == null)
            {
                if (!needed || noMicrophone)
                    return;
                try
                {
                    microphone = new LocalSpeech(null) { Listen = samples => pitch.Feed(samples, Sung) };
                }
                catch (Exception e)
                {
                    Logs.LogWarning($"Karaoke could not open the microphone: {e.Message}");
                    noMicrophone = true;
                }
                return;
            }
            microphone.Poll(null, null);
            if (Time.unscaledTime > quietSince + 5f)
                CloseMicrophone();
        }

        private static void CloseMicrophone()
        {
            microphone?.Dispose();
            microphone = null;
        }

        private static void Sung(float note)
        {
            if (paused || song == 0)
                return;
            score.Hear(at - MicDelay, note);
            Singer me = Of(0);
            me.name = "You";
            me.song = song;
            me.points = score.Points;
            me.line = score.LastLine;
            Mark(me, note);
        }

        private static void Mark(Singer singer, float note)
        {
            singer.note = note;
            singer.heardAt = Time.unscaledTime;
            if (note <= 0f || singer.marks.Count >= 200)
                return;
            float start = line >= 0 ? lines[line].Start : 0f, end = line >= 0 ? EndOf(line) : 0f;
            float along = end > start ? Mathf.Clamp01((at - MicDelay - start) / (end - start)) : (Time.unscaledTime * 0.2f) % 1f;
            float up = Mathf.Clamp01((note - Lowest) / (Highest - Lowest));
            Vector3 spot = new Vector3(lanes.x + 20f + along * (lanes.width - 40f) - size.x * 0.5f, size.y * 0.5f - lanes.yMax + 15f + up * (lanes.height - 30f), 0f);
            if (singer.marks.Count > 0 && spot.x < singer.marks[singer.marks.Count - 1].x)
                singer.marks.Clear();
            singer.marks.Add(spot);
        }

        private static Singer Of(int actor)
        {
            if (!singers.TryGetValue(actor, out Singer singer))
                singers[actor] = singer = new Singer();
            return singer;
        }

        #endregion

        private static readonly List<Singer> active = new List<Singer>();

        private static void FindActive()
        {
            active.Clear();
            // Without a song of your own you see whoever sings
            ulong wanted = song;
            foreach (Singer singer in singers.Values)
                if (wanted == 0 && Time.unscaledTime < singer.heardAt + 5f)
                    wanted = singer.song;
            foreach (Singer singer in singers.Values)
                if (singer.song == wanted && wanted != 0 && Time.unscaledTime < singer.heardAt + 30f && active.Count < colors.Length)
                    active.Add(singer);
        }

        private static string Ranking(bool final)
        {
            FindActive();
            StringBuilder text = new StringBuilder(final ? "<size=70%>Final points</size>\n" : "");
            IEnumerable<Singer> order = final ? (IEnumerable<Singer>)active.OrderByDescending(singer => singer.points) : active;
            bool first = true;
            foreach (Singer singer in order)
            {
                Color color = colors[active.IndexOf(singer)];
                text.Append(first ? "" : "     ").Append($"<color=#{ColorUtility.ToHtmlStringRGB(color)}>{singer.name.Replace('<', '(').Replace('>', ')')}</color>  {singer.points:N0}");
                if (!final && singer.points > 0)
                    text.Append($"  <size=65%>{SingScore.Word(singer.line)}</size>");
                first = false;
            }
            return text.ToString();
        }

        public static void Enable()
        {
            ToyWorld.Use(User);
            QuickSong.EnsureInstalled(null);
            MusicNet.Use(Instance);
            decideAt = Time.unscaledTime + 1.5f;
            noMicrophone = false;
            on = true;
        }

        public static void Disable()
        {
            on = false;
            CloseMicrophone();
            MusicNet.Drop(Instance);
            foreach (Screen screen in others.Values)
                screen.Remove();
            others.Clear();
            singers.Clear();
            active.Clear();
            mine?.Remove();
            mine = null;
            song = askedFor = 0;
            line = -1;
            litLine = -2;
            lines = new List<Lyrics.Line>();
            score = new SingScore();
            finale = null;
            if (usedPlayer)
                Lyrics.Release();
            usedPlayer = false;
            ToyWorld.Drop(User);
        }

        public static void Summon()
        {
            if (!on)
                ToyPlayer.TurnOn(User);
            if (!ToyPlayer.Ready || !ToyWorld.Exists)
                return;
            if (mine == null)
                mine = new Screen(true);
            mine.thing.Summon(2f, 0.15f);
            SendState(-1);
        }

        private static float rankAt, tellAt;
        private static string ranking = "";

        public static void Update()
        {
            if (!on || !ToyPlayer.Ready || !ToyWorld.Exists)
                return;
            MusicNet.Update();
            if (decideAt > 0f && Time.unscaledTime > decideAt)
            {
                decideAt = 0f;
                // A friend's screen close by is shared instead of standing a second one next to it
                if (mine == null && !others.Values.Any(screen => Vector3.Distance(screen.thing.root.position, ToyPlayer.Head) < 20f))
                    Summon();
            }

            Listen();
            FollowLines();
            Hear();
            Tell();

            FindActive();
            if (Time.unscaledTime > rankAt)
            {
                rankAt = Time.unscaledTime + 0.25f;
                ranking = finale != null && Time.unscaledTime < finaleUntil ? finale : Ranking(false);
            }
            string top = song != 0 ? songTitle.Replace('<', '(').Replace('>', ')') : active.Count > 0 ? "Play the same song to see the words" : "Play a song on the Boombox or your music player";
            string current = song == 0 ? "" : lines.Count == 0 ? "No lyrics for this song" : Lit();
            string after = "";
            for (int i = line + 1; i < lines.Count && after.Length == 0; i++)
                after = lines[i].Text;
            if (noMicrophone && song != 0)
                top = "No microphone found";

            if (mine != null)
            {
                if (mine.thing.Update(true, out bool settled))
                    MusicNet.Send(Instance, -1, settled, State, mine.thing.Place.Write);
                mine.Show(top, current, after, ranking);
                mine.Draw(active);
            }
            foreach (Screen screen in others.Values)
            {
                screen.thing.Update(false, out _);
                screen.Show(top, current, after, ranking);
                screen.Draw(active);
            }
        }

        #region Others

        private static void Tell()
        {
            if (Time.unscaledTime < tellAt || microphone == null || song == 0 || paused)
                return;
            tellAt = Time.unscaledTime + 0.15f;
            Singer me = Of(0);
            MusicNet.Send(Instance, -1, false, Voice, writer =>
            {
                writer.Write(song);
                writer.Write((byte)(me.note <= 0f ? 0 : Mathf.Clamp(Mathf.RoundToInt((me.note - 30f) * 4f), 1, 255)));
                writer.Write((ushort)score.Points);
                writer.Write((byte)score.LastLine);
            });
        }

        private static void SendState(int target)
        {
            if (mine != null)
                MusicNet.Send(Instance, target, true, State, mine.thing.Place.Write);
        }

        public override void Joined(int actor) => SendState(actor);

        public override void Left(int actor)
        {
            if (others.TryGetValue(actor, out Screen screen))
                screen.Remove();
            others.Remove(actor);
            singers.Remove(actor);
        }

        public override void Receive(int sender, byte kind, BinaryReader reader)
        {
            if (!ToyWorld.Exists || !ToyPlayer.Ready)
                return;
            if (kind == State)
            {
                MusicPlace place = MusicPlace.Read(reader);
                if (!others.TryGetValue(sender, out Screen screen))
                {
                    others[sender] = screen = new Screen(false);
                    screen.thing.Place = place;
                    screen.thing.Snap();
                }
                else if (MusicNet.CanReach(sender, place.position))
                    screen.thing.Place = place;
                return;
            }
            if (kind != Voice)
                return;
            ulong hash = reader.ReadUInt64();
            byte note = reader.ReadByte();
            int points = reader.ReadUInt16(), lastLine = reader.ReadByte();
            if (hash == 0 || points > 10000 || lastLine > 100)
                return;
            Singer singer = Of(sender);
            singer.name ??= MusicNet.NameOf(sender);
            if (singer.song != hash)
                singer.marks.Clear();
            singer.song = hash;
            singer.points = points;
            singer.line = lastLine;
            Mark(singer, note == 0 ? 0f : note / 4f + 30f);
        }

        #endregion
    }
}
