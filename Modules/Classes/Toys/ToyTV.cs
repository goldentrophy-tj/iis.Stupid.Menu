/*
 * ii's Stupid Menu  Modules/Classes/Toys/ToyTV.cs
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

using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Toys
{
    /// <summary>A screen in the world that shows your PC desktop. Touching it moves the real mouse.</summary>
    public static class ToyTV
    {
        private const string User = "Desktop TV";
        private const float Wide = 1600f, Bar = 230f, Edge = 24f, Width = 1.1f;

        private static readonly (string name, string link)[] sites =
        {
            ("YouTube", "https://www.youtube.com"), ("Netflix", "https://www.netflix.com"), ("Twitch", "https://www.twitch.tv"), ("Discord", "https://discord.com/app"), ("Spotify", "https://open.spotify.com")
        };
        private static readonly string[] modeNames = { "Click", "Right Click", "Scroll" };
        public static readonly string[] QualityNames = { "Low", "Normal", "Sharp" };
        private static readonly int[] qualityWidths = { 960, 1920, 3840 };

        private static readonly ToyGrab grab = new ToyGrab { smallest = 0.35f, biggest = 6f };
        private static GameObject stand;
        private static ToyPanel panel, keyboard;
        private static Transform letters, symbols;
        private static readonly List<(TextMeshProUGUI label, char key)> letterLabels = new List<(TextMeshProUGUI, char)>();
        private static TextMeshProUGUI notice, modeLabel;
        private static MeshRenderer screen, cursor;
        private static Mesh frameMesh;
        private static Texture2D upload;
        private static RenderTexture picture;
        private static Material screenMaterial, cursorMaterial;
        private static DesktopCapture capture;
        private static List<DesktopCapture.Monitor> monitors = new List<DesktopCapture.Monitor>();
        private static int chosen, mode, finger = -1, quality = 1, rate = 30;
        private static bool locked, shift, typing, pressed, pressedRight, dragging, rebuild;
        private static float checkAt, drawnAt;
        private static Vector2 startSpot, lastSpot;
        private static string shownNotice;
        private static string chosenDevice;

        public static void ApplyRate(int value)
        {
            rate = value;
            if (capture != null)
                capture.Rate = value;
        }

        public static void ApplyQuality(int index)
        {
            quality = Mathf.Clamp(index, 0, qualityWidths.Length - 1);
            if (capture != null)
                Capture();
        }

        public static void Enable()
        {
            ToyWorld.Use(User);
            ToyKit.Warm("click");
            typing = shift = false;
            mode = 0;
        }

        private static DesktopCapture.Monitor Current => monitors[chosen];

        private static void FindMonitors()
        {
            monitors = DesktopCapture.Monitors();
            chosen = Mathf.Max(0, monitors.FindIndex(monitor => monitor.device == chosenDevice));
        }

        private static void Capture()
        {
            capture?.Stop();
            capture = null;
            if (monitors.Count == 0)
                return;
            chosenDevice = Current.device;
            capture = new DesktopCapture(Current, rate, qualityWidths[quality]);
        }

        private static float ScreenHeight => monitors.Count == 0 ? 900f : Wide * Current.height / Mathf.Max(1, Current.width);

        private static void Build()
        {
            if (stand == null)
            {
                stand = new GameObject("iiMenu_TV");
                stand.transform.SetParent(ToyWorld.Root, false);
                Vector3 ahead = Vector3.ProjectOnPlane(ToyPlayer.Forward, Vector3.up).normalized;
                if (ahead == Vector3.zero)
                    ahead = Vector3.forward;
                stand.transform.localScale = Vector3.one * ToyPlayer.Scale;
                stand.transform.SetPositionAndRotation(ToyPlayer.Head + ahead * (0.75f * ToyPlayer.Scale), Quaternion.LookRotation(ahead));
            }
            ReleaseMouse();
            panel?.Remove();
            keyboard?.Remove();
            if (screen != null)
                Object.Destroy(screen.transform.parent.gameObject);
            if (frameMesh != null)
                Object.Destroy(frameMesh);

            float pixel = Width / (Wide + Edge * 2f), height = ScreenHeight, full = height + Bar + Edge * 2f;
            if (screenMaterial == null)
            {
                screenMaterial = new Material(ToyPlayer.UnlitShader) { color = Color.white };
                cursorMaterial = ToyKit.Blended(ToyKit.Dot, false);
                cursorMaterial.color = new Color(1f, 0.85f, 0.2f, 0.9f);
            }
            screenMaterial.mainTexture = picture;
            screen = Model(stand.transform, Wide / height, screenMaterial, out _);
            frameMesh = screen.transform.parent.GetComponent<MeshFilter>().sharedMesh;
            cursor = ToyKit.Quad("Cursor", screen.transform.parent, cursorMaterial);
            cursor.transform.localScale = Vector3.one * 0.016f;

            panel = new ToyPanel("Controls", stand.transform, new Vector2(Wide + Edge * 2f, full), Width);
            panel.root.localPosition = Vector3.back * 0.001f;
            Transform page = panel.Page("Bar");
            notice = panel.Text(page, new Rect(Edge, Edge + height * 0.4f, Wide, height * 0.2f), "", 60f, color: Color.white);
            shownNotice = null;

            float y = Edge + height + 18f;
            Rect Spot(int index, float count, float row) => new Rect(Edge + index * Wide / count + 6f, row, Wide / count - 12f, 92f);
            modeLabel = panel.Button(page, Spot(0, 6f, y), modeNames[mode], () => { mode = (mode + 1) % modeNames.Length; ToyPlayer.StyleText(modeLabel, modeNames[mode]); }, () => mode != 0);
            panel.Button(page, Spot(1, 6f, y), "Keyboard", () => { typing = !typing; keyboard.root.gameObject.SetActive(typing); }, () => typing);
            panel.Button(page, Spot(2, 6f, y), monitors.Count > 1 ? $"Screen {chosen + 1}/{monitors.Count}" : "Screen", NextMonitor);
            panel.Button(page, Spot(3, 6f, y), "Lock", () => { locked = !locked; }, () => locked);
            panel.Button(page, Spot(4, 6f, y), "Come Here", ComeHere);
            panel.Button(page, Spot(5, 6f, y), "Close", () => ToyPlayer.TurnOff(User), color: new Color(0.72f, 0.18f, 0.18f));
            for (int i = 0; i < sites.Length; i++)
            {
                string link = sites[i].link;
                panel.Button(page, Spot(i, sites.Length, y + 104f), sites[i].name, () => ToyPlayer.OpenLink(link));
            }

            grab.center = Vector3.zero;
            grab.half = new Vector3(Width * 0.5f, full * pixel * 0.5f, 0.03f);
            BuildKeyboard(full * pixel);
        }

        /// <summary>The TV without anything to press, for friends too. Bar is the middle of the part under the screen.</summary>
        internal static MeshRenderer Model(Transform stand, float aspect, Material material, out float bar)
        {
            float pixel = Width / (Wide + Edge * 2f), height = Wide / aspect, full = height + Bar + Edge * 2f;
            GameObject body = new ToyMesh().Box(new Vector3(0f, 0f, 0.02f), new Vector3(Width, full * pixel, 0.03f), ToyKit.Rgb(26, 27, 31))
                .Box(new Vector3(0f, 0f, 0.045f), new Vector3(Width * 0.7f, full * pixel * 0.6f, 0.03f), ToyKit.Rgb(18, 19, 22)).Make("Body", stand);
            MeshRenderer made = ToyKit.Quad("Screen", body.transform, material);
            made.transform.localPosition = new Vector3(0f, Bar * 0.5f * pixel, 0f);
            made.transform.localScale = new Vector3(Wide * pixel, height * pixel, 1f);
            bar = height * -0.5f * pixel;
            return made;
        }

        private static void BuildKeyboard(float tvHeight)
        {
            const float key = 100f, gap = 8f;
            Vector2 size = new Vector2(key * 11f + gap, key * 5f + gap);
            keyboard = new ToyPanel("Keyboard", stand.transform, size, Width * 0.8f);
            keyboard.root.localPosition = new Vector3(0f, -tvHeight * 0.5f - 0.17f, -0.1f);
            keyboard.root.localRotation = Quaternion.Euler(35f, 0f, 0f);
            Transform back = keyboard.Page("Back");
            keyboard.Box(back, new Rect(0f, 0f, size.x, size.y), corner: 20f);
            letters = keyboard.Page("Letters");
            symbols = keyboard.Page("Symbols");
            letterLabels.Clear();

            void Row(Transform page, string row, int line, float indent)
            {
                for (int i = 0; i < row.Length; i++)
                {
                    char letter = row[i];
                    TextMeshProUGUI label = keyboard.Button(page, new Rect(gap + (i + indent) * key, gap + line * key, key - gap, key - gap), letter == '<' ? "<noparse><</noparse>" : letter.ToString(), () => Type(letter), height: 46f);
                    if (char.IsLetter(letter))
                        letterLabels.Add((label, letter));
                }
            }
            void Special(Transform page, string name, float x, int line, float wide, Action press, Func<bool> lit = null) =>
                keyboard.Button(page, new Rect(gap + x * key, gap + line * key, wide * key - gap, key - gap), name, press, lit, 34f);

            Row(letters, "1234567890", 0, 0f);
            Row(letters, "qwertyuiop", 1, 0f);
            Row(letters, "asdfghjkl'", 2, 0.4f);
            Row(letters, "zxcvbnm", 3, 1.5f);
            Row(symbols, "!@#$%^&*()", 0, 0f);
            Row(symbols, "-_=+[]{}\\|", 1, 0f);
            Row(symbols, ";:'\"<>?/~`", 2, 0.4f);
            Special(letters, "Shift", 0f, 3, 1.5f, () => { shift = !shift; ShowCase(); }, () => shift);
            Special(symbols, "Tab", 0f, 3, 1.5f, () => DesktopInput.Key(0x09));
            Special(symbols, "Esc", 1.5f, 3, 1.5f, () => DesktopInput.Key(0x1B));
            Special(symbols, "F5", 3f, 3, 1.5f, () => DesktopInput.Key(0x74));
            Special(symbols, "F11", 4.5f, 3, 1.5f, () => DesktopInput.Key(0x7A));
            Special(back, "Back", 10f, 0, 1f, () => DesktopInput.Key(0x08));
            Special(back, "Enter", 8.5f, 3, 2.5f, () => DesktopInput.Key(0x0D));
            Special(back, "#+=", 0f, 4, 1.5f, () => { bool open = letters.gameObject.activeSelf; letters.gameObject.SetActive(!open); symbols.gameObject.SetActive(open); }, () => symbols != null && symbols.gameObject.activeSelf);
            Special(back, ",", 1.5f, 4, 0.9f, () => Type(','));
            Special(back, "Space", 2.4f, 4, 3.7f, () => Type(' '));
            Special(back, ".", 6.1f, 4, 0.9f, () => Type('.'));
            Special(back, "Left", 7f, 4, 1f, () => DesktopInput.Key(0x25, true));
            Special(back, "Down", 8f, 4, 1f, () => DesktopInput.Key(0x28, true));
            Special(back, "Up", 9f, 4, 1f, () => DesktopInput.Key(0x26, true));
            Special(back, "Right", 10f, 4, 1f, () => DesktopInput.Key(0x27, true));
            symbols.gameObject.SetActive(false);
            ShowCase();
            keyboard.root.gameObject.SetActive(typing);
        }

        private static void Type(char letter)
        {
            DesktopInput.Type(shift ? char.ToUpperInvariant(letter) : letter);
            if (!shift)
                return;
            shift = false;
            ShowCase();
        }

        private static void ShowCase()
        {
            foreach ((TextMeshProUGUI label, char key) in letterLabels)
                ToyPlayer.StyleText(label, (shift ? char.ToUpperInvariant(key) : key).ToString());
        }

        private static void NextMonitor()
        {
            FindMonitors();
            if (monitors.Count == 0)
                return;
            chosen = (chosen + 1) % monitors.Count;
            Capture();
            rebuild = true;
        }

        private static void ComeHere()
        {
            Vector3 ahead = Vector3.ProjectOnPlane(ToyPlayer.Forward, Vector3.up).normalized;
            if (ahead != Vector3.zero)
                stand.transform.SetPositionAndRotation(ToyPlayer.Head + ahead * (0.7f * stand.transform.localScale.x), Quaternion.LookRotation(ahead));
        }

        public static void Update()
        {
            if (!ToyPlayer.Ready || !ToyWorld.Exists)
            {
                ReleaseMouse();
                return;
            }

            if (stand == null)
            {
                FindMonitors();
                Build();
                Capture();
            }

            if (Time.unscaledTime > checkAt)
            {
                checkAt = Time.unscaledTime + 2f;
                CheckMonitors();
            }
            if (rebuild)
            {
                rebuild = false;
                Build();
            }

            grab.Update(stand.transform, !locked);
            if (grab.Hand >= 0)
                ReleaseMouse();

            Vector3 way = stand.transform.position - ToyPlayer.Camera.position;
            bool seen = way.magnitude < 3f * stand.transform.localScale.x || Vector3.Angle(ToyPlayer.Camera.forward, way) < 80f;
            bool watched = TvNet.Watched(TvKind.Desktop);
            if (capture != null)
            {
                capture.Paused = !seen && !watched;
                if ((seen || watched && Time.unscaledTime > drawnAt + 0.1f) && capture.TryTake(out byte[] pixels, out int width, out int height))
                    Show(pixels, width, height);
                else if (Time.unscaledTime > drawnAt + 1f)
                    Draw();
            }

            string text = monitors.Count == 0 ? "No screen found" : capture != null && capture.Status.Length > 0 ? "Waiting for the desktop\n<size=60%>" + capture.Status + "</size>" : "";
            if (text != shownNotice)
            {
                shownNotice = text;
                ToyPlayer.StyleText(notice, text);
                screenMaterial.color = text.Length > 0 ? new Color(0.12f, 0.12f, 0.14f) : Color.white;
            }
            TvNet.Show(TvKind.Desktop, stand.transform, Wide / ScreenHeight, text.Length == 0 ? picture : null);

            panel.Update();
            if (panel == null || rebuild)
                return;
            if (typing)
                keyboard.Update();
            Touch();
            ShowCursor();
        }

        private static void CheckMonitors()
        {
            List<DesktopCapture.Monitor> now = DesktopCapture.Monitors();
            bool same = now.Count == monitors.Count;
            for (int i = 0; same && i < now.Count; i++)
                same = now[i].Equals(monitors[i]);
            if (same)
                return;
            FindMonitors();
            Capture();
            rebuild = true;
        }

        private static void Show(byte[] pixels, int width, int height)
        {
            if (upload == null || upload.width != width || upload.height != height)
            {
                if (upload != null)
                    Object.Destroy(upload);
                if (picture != null)
                    Object.Destroy(picture);
                upload = new Texture2D(width, height, TextureFormat.BGRA32, false);
                picture = new RenderTexture(width, height, 0) { useMipMap = true, autoGenerateMips = true, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
                screenMaterial.mainTexture = picture;
            }
            upload.LoadRawTextureData(pixels);
            upload.Apply(false);
            Draw();
        }

        private static void Draw()
        {
            if (upload == null || picture == null)
                return;
            drawnAt = Time.unscaledTime;
            Graphics.Blit(upload, picture, new Vector2(1f, -1f), new Vector2(0f, 1f));
        }

        // Down on the first touch, but the mouse only starts to drag once the finger really moved
        private static void Touch()
        {
            if (monitors.Count == 0 || capture == null || capture.Status.Length > 0 || grab.Hand >= 0)
            {
                ReleaseMouse();
                return;
            }

            float height = ScreenHeight;
            if (finger < 0)
            {
                for (int i = 0; i < 2 && finger < 0; i++)
                    if (panel.Touch(i, out Vector2 at, out bool justNow) && justNow && at.x > Edge && at.x < Edge + Wide && at.y > Edge && at.y < Edge + height)
                    {
                        finger = i;
                        startSpot = lastSpot = Spot(at, height);
                        dragging = false;
                        DesktopInput.MoveTo(Current, startSpot.x, startSpot.y);
                        ToyPlayer.Vibrate(i == 0, 0.5f, 0.03f);
                        if (mode != 2)
                        {
                            DesktopInput.Button(mode == 1, true);
                            pressed = true;
                            pressedRight = mode == 1;
                        }
                    }
                return;
            }

            if (!panel.Touch(finger, out Vector2 now, out _))
            {
                bool wasRight = mode == 1;
                ReleaseMouse();
                if (wasRight)
                {
                    mode = 0;
                    ToyPlayer.StyleText(modeLabel, modeNames[mode]);
                }
                return;
            }

            Vector2 spot = Spot(now, height);
            if (mode == 2)
            {
                float moved = (spot.y - lastSpot.y) * 14f;
                if (Mathf.Abs(moved) < 0.15f)
                    return;
                DesktopInput.Scroll(moved);
                lastSpot = spot;
                return;
            }
            dragging |= Vector2.Distance(spot, startSpot) > 0.018f;
            if (!dragging || (spot - lastSpot).sqrMagnitude < 0.0000004f)
                return;
            DesktopInput.MoveTo(Current, spot.x, spot.y);
            lastSpot = spot;
        }

        private static Vector2 Spot(Vector2 at, float height) =>
            new Vector2(Mathf.Clamp01((at.x - Edge) / Wide), Mathf.Clamp01((at.y - Edge) / height));

        private static void ReleaseMouse()
        {
            if (pressed)
                DesktopInput.Button(pressedRight, false);
            pressed = false;
            finger = -1;
        }

        private static void ShowCursor()
        {
            float u = 0f, v = 0f;
            bool shown = monitors.Count > 0 && shownNotice == "" && DesktopInput.Cursor(Current, out u, out v);
            cursor.enabled = shown;
            if (!shown)
                return;
            Vector3 scale = screen.transform.localScale;
            cursor.transform.localPosition = screen.transform.localPosition + new Vector3((u - 0.5f) * scale.x, (0.5f - v) * scale.y, -0.002f);
        }

        public static void Disable()
        {
            TvNet.Hide(TvKind.Desktop);
            ReleaseMouse();
            capture?.Stop();
            capture = null;
            grab.Release();
            foreach (Object asset in new Object[] { stand, frameMesh, upload, picture, screenMaterial, cursorMaterial })
                if (asset != null)
                    Object.Destroy(asset);
            stand = null;
            frameMesh = null;
            upload = null;
            picture = null;
            screenMaterial = cursorMaterial = null;
            screen = cursor = null;
            panel = keyboard = null;
            notice = modeLabel = null;
            letters = symbols = null;
            letterLabels.Clear();
            rebuild = false;
            ToyWorld.Drop(User);
        }
    }
}
