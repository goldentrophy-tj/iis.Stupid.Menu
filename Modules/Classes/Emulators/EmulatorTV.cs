/*
 * ii's Stupid Menu  Modules/Classes/Emulators/EmulatorTV.cs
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

using GorillaLocomotion;
using HarmonyLib;
using iiMenu.Core;
using iiMenu.Libraries.Controls;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Interface;
using iiMenu.Modules.Classes.Cameras;
using iiMenu.Modules.Classes.Toys;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Emulators
{
    /// <summary>A TV that shows an emulator of your PC, with its console on the floor and a controller you play with.</summary>
    public static class EmulatorTV
    {
        private const string User = "Emulator TV", Setting = "Change Emulator";
        private const float Wide = 1600f, High = 900f, Bar = 130f, Edge = 24f, Width = 1.5f;
        private const float ModelScale = 0.0015f, Reach = 0.3f, CableLength = 2.2f;

        private static readonly string pathFile = $"{PluginInfo.BaseDirectory}/Emulators.txt";
        private static Dictionary<string, string> paths;

        private static readonly ToyGrab grab = new ToyGrab { smallest = 0.35f, biggest = 4f };
        private static int chosen, shownConsole = -1;
        private static bool on, locked, looking, moved;
        private static string message = "", shownNotice;

        private static GameObject stand, floor;
        private static Transform console, pad;
        private static Mesh frameMesh;
        private static ToyPanel panel;
        private static Transform playPage, consolePage, emulatorPage;
        private static TextMeshProUGUI notice;
        private static MeshRenderer screen;
        private static LineRenderer cable;
        private static Texture2D upload;
        private static RenderTexture picture;
        private static Material screenMaterial;
        private static EmulatorModels.Design design;
        private static Task<(ToyMesh console, ToyMesh pad)> models;
        private static float lowest;

        private static EmulatorProgram program;
        private static DesktopCapture capture;
        private static VirtualPad virtualPad;
        private static readonly ConcurrentQueue<Action> finished = new ConcurrentQueue<Action>();
        private static BlockingCollection<Action> jobs;

        private static Emulator Current => Emulator.All[chosen];

        #region Emulator

        public static void Choose(int index)
        {
            if (index == chosen && program != null)
                return;
            chosen = Mathf.Clamp(index, 0, Emulator.All.Length - 1);
            if (on)
                Watch();
        }

        private static void Pick(Emulator emulator)
        {
            Show(playPage);
            Manager.GetIndex(Setting)?.setSlider(Array.IndexOf(Emulator.All, emulator));
        }

        private static void Watch()
        {
            ReleaseMouse();
            program?.Stop();
            capture?.Stop();
            EmulatorProgram now = program = new EmulatorProgram(Current, SavedPath());
            capture = new DesktopCapture(() => now.Window, 60, 1920);
            message = "";
        }

        private static string SavedPath()
        {
            if (paths == null)
            {
                paths = new Dictionary<string, string>();
                if (File.Exists(pathFile))
                    foreach (string line in File.ReadAllLines(pathFile))
                    {
                        int at = line.IndexOf('=');
                        if (at > 0)
                            paths[line.Substring(0, at)] = line.Substring(at + 1);
                    }
            }
            return paths.TryGetValue(Current.name, out string path) && File.Exists(path) ? path : null;
        }

        /// <summary>Things that can take a moment, in order, away from the game.</summary>
        private static void Work(Action job)
        {
            if (jobs == null)
            {
                BlockingCollection<Action> line = jobs = new BlockingCollection<Action>();
                new Thread(() =>
                {
                    foreach (Action next in line.GetConsumingEnumerable())
                        try { next(); }
                        catch (Exception exception) { Logs.LogError($"Emulator TV: {exception}"); }
                }) { IsBackground = true, Name = "iiMenu Emulator Jobs" }.Start();
            }
            jobs.Add(job);
        }

        public static void StartEmulator()
        {
            if (!Check())
                return;
            EmulatorProgram wanted = program;
            if (wanted.Window != IntPtr.Zero)
            {
                Work(() => EmulatorProgram.Focus(wanted.Window));
                return;
            }
            if (looking)
                return;
            looking = true;
            string saved = SavedPath(), name = wanted.emulator.name;
            message = $"Looking for {name}";
            Work(() =>
            {
                string path = null, problem = null;
                try
                {
                    path = saved ?? EmulatorProgram.Find(wanted.emulator);
                    if (path == null)
                    {
                        EmulatorProgram.Forget();
                        problem = $"{name} was not found on this PC\n<size=60%>Press Find File and pick its exe</size>";
                    }
                    else
                        Files.Start(new ProcessStartInfo(path) { WorkingDirectory = Path.GetDirectoryName(path), UseShellExecute = true });
                }
                catch (Exception exception)
                {
                    Logs.LogError($"Emulator TV: {exception}");
                    problem = $"{name} did not start\n<size=60%>{exception.Message}</size>";
                }
                finished.Enqueue(() =>
                {
                    looking = false;
                    if (program == wanted)
                        message = problem ?? $"Starting {name}";
                });
            });
        }

        public static void FindFile()
        {
            if (!Check() || looking)
                return;
            looking = true;
            string name = Current.name;
            message = "Pick the exe on your PC screen";
            Thread ask = new Thread(() =>
            {
                string path = null;
                try { path = EmulatorProgram.Ask($"Where is {name}?"); }
                catch (Exception exception) { Logs.LogError($"Emulator TV: {exception}"); }
                finished.Enqueue(() =>
                {
                    looking = false;
                    message = "";
                    if (path == null || !path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                        return;
                    SavedPath();
                    paths[name] = path;
                    File.WriteAllLines(pathFile, paths.Select(pair => $"{pair.Key}={pair.Value}"));
                    if (Current.name != name)
                        return;
                    Watch();
                    StartEmulator();
                });
            }) { IsBackground = true, Name = "iiMenu Emulator File" };
            ask.SetApartmentState(ApartmentState.STA);
            ask.Start();
        }

        public static void NextWindow()
        {
            if (Check())
                program.Next();
        }

        public static void CloseEmulator()
        {
            if (Check())
                program.Close();
        }

        private static bool Check()
        {
            if (on && program != null)
                return true;
            ToyPlayer.Error("Turn on Emulator TV first.");
            return false;
        }

        #endregion

        #region TV

        public static void Enable()
        {
            on = true;
            ToyWorld.Use(User);
            ToyKit.Warm("click");
            Watch();
            Work(() =>
            {
                VirtualPad made = new VirtualPad();
                if (!on)
                {
                    made.Dispose();
                    return;
                }
                finished.Enqueue(() =>
                {
                    if (on && virtualPad == null)
                        virtualPad = made;
                    else
                        made.Dispose();
                });
            });
        }

        private static void Build()
        {
            stand = new GameObject("iiMenu_EmulatorTV");
            stand.transform.SetParent(ToyWorld.Root, false);
            stand.transform.localScale = Vector3.one * ToyPlayer.Scale;
            floor = new GameObject("iiMenu_Console");
            floor.transform.SetParent(ToyWorld.Root, false);
            console = new GameObject("Console").transform;
            pad = new GameObject("Controller").transform;
            console.SetParent(floor.transform, false);
            pad.SetParent(floor.transform, false);

            cable = new GameObject("Cable").AddComponent<LineRenderer>();
            cable.transform.SetParent(floor.transform, false);
            cable.sharedMaterial = ToyKit.Painted;
            cable.startColor = cable.endColor = new Color32(34, 35, 39, 255);
            cable.positionCount = 24;
            cable.numCornerVertices = 2;
            cable.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            float pixel = Width / (Wide + Edge * 2f), full = High + Bar + Edge * 2f;
            screenMaterial = new Material(ToyPlayer.UnlitShader) { color = Color.white };
            screen = Model(stand.transform, screenMaterial, out _);
            frameMesh = screen.transform.parent.GetComponent<MeshFilter>().sharedMesh;

            panel = new ToyPanel("Controls", stand.transform, new Vector2(Wide + Edge * 2f, full), Width);
            panel.root.localPosition = Vector3.back * 0.001f;
            playPage = panel.Page("Play");
            consolePage = panel.Page("Consoles");
            emulatorPage = null;
            notice = panel.Text(playPage, new Rect(Edge + 60f, Edge + High * 0.3f, Wide - 120f, High * 0.4f), "", 70f, color: Color.white);
            notice.textWrappingMode = TextWrappingModes.Normal;
            shownNotice = null;

            const int columns = 5;
            Emulator[] consoles = Emulator.All.GroupBy(one => one.console).Select(group => group.First()).ToArray();
            panel.Text(consolePage, new Rect(Edge, Edge, Wide, 90f), "What do you want to play?", 56f, color: Color.white);
            for (int i = 0; i < consoles.Length; i++)
            {
                GameConsole one = consoles[i].console;
                panel.Button(consolePage, Cell(i, columns, 5), consoles[i].title, () => OpenEmulators(one), () => Current.console == one, 44f);
            }

            Transform bar = panel.Page("Bar");
            (string name, Action press, Func<bool> lit)[] buttons =
            {
                ("Console", () => Show(playPage.gameObject.activeSelf ? consolePage : playPage), () => !playPage.gameObject.activeSelf),
                ("Start", () => { Show(playPage); StartEmulator(); }, null), ("Find File", () => { Show(playPage); FindFile(); }, null), ("Next Window", NextWindow, null),
                ("Lock", () => { locked = !locked; }, () => locked), ("Come Here", ComeHere, null), ("Quit", CloseEmulator, null), ("Close TV", () => ToyPlayer.TurnOff(User), null)
            };
            float each = Wide / buttons.Length;
            for (int i = 0; i < buttons.Length; i++)
                panel.Button(bar, new Rect(Edge + i * each + 5f, Edge + High + 20f, each - 10f, Bar - 24f), buttons[i].name, buttons[i].press, buttons[i].lit, 38f, i == buttons.Length - 1 ? new Color(0.72f, 0.18f, 0.18f) : (Color?)null);

            grab.center = Vector3.zero;
            grab.half = new Vector3(Width * 0.5f, full * pixel * 0.5f, 0.04f);
            Fit(screen.transform, 16f, 9f);
            Show(program.Window == IntPtr.Zero ? consolePage : playPage);
            ComeHere();
        }

        /// <summary>The TV without anything to press, for friends too. Bar is the middle of the part under the screen.</summary>
        internal static MeshRenderer Model(Transform stand, Material material, out float bar)
        {
            float pixel = Width / (Wide + Edge * 2f), full = High + Bar + Edge * 2f;
            GameObject body = new ToyMesh().With(ToyFinish.Satin, 0.0012f).Block(new Vector3(0f, 0f, 0.021f), new Vector3(Width + 0.02f, full * pixel + 0.02f, 0.036f), 0.01f, ToyKit.Rgb(30, 31, 36))
                .Block(new Vector3(0f, 0f, 0.05f), new Vector3(Width * 0.7f, full * pixel * 0.6f, 0.04f), 0.014f, ToyKit.Rgb(20, 21, 25)).Make("Body", stand);
            bar = High * -0.5f * pixel;
            return ToyKit.Quad("Screen", body.transform, material);
        }

        private static Rect Cell(int index, int columns, int rows)
        {
            float wide = Wide / columns, high = (High - 100f) / rows;
            return new Rect(Edge + index % columns * wide + 8f, Edge + 100f + index / columns * high + 8f, wide - 16f, high - 16f);
        }

        private static void OpenEmulators(GameConsole wanted)
        {
            if (emulatorPage != null)
                Object.Destroy(emulatorPage.gameObject);
            emulatorPage = panel.Page("Emulators");
            Emulator[] list = Array.FindAll(Emulator.All, one => one.console == wanted);
            panel.Text(emulatorPage, new Rect(Edge, Edge, Wide, 90f), list[0].title, 56f, color: Color.white);
            for (int i = 0; i < list.Length; i++)
            {
                Emulator one = list[i];
                panel.Button(emulatorPage, Cell(i, 3, 4), one.name, () => Pick(one), () => Current == one, 56f);
            }
            panel.Button(emulatorPage, Cell(11, 3, 4), "Back", () => Show(consolePage), null, 56f);
            Show(emulatorPage);
        }

        private static void Show(Transform page)
        {
            ReleaseMouse();
            foreach (Transform one in new[] { playPage, consolePage, emulatorPage })
                if (one != null)
                    one.gameObject.SetActive(one == page);
        }

        public static void ComeHere()
        {
            if (stand == null)
                return;
            Vector3 ahead = Vector3.ProjectOnPlane(ToyPlayer.Forward, Vector3.up).normalized;
            if (ahead == Vector3.zero)
                ahead = Vector3.forward;
            float scale = stand.transform.localScale.x;
            stand.transform.SetPositionAndRotation(ToyPlayer.Head + ahead * (1.3f * scale) + Vector3.up * (0.1f * scale), Quaternion.LookRotation(ahead));
            PutDown();
        }

        /// <summary>The console goes on the floor in front of the TV, and the controller in front of the console.</summary>
        private static void PutDown()
        {
            Transform tv = stand.transform;
            float scale = ToyPlayer.Scale;
            Vector3 ahead = Vector3.ProjectOnPlane(tv.forward, Vector3.up).normalized;
            if (ahead == Vector3.zero)
                ahead = Vector3.forward;
            Vector3 over = tv.position - ahead * (0.45f * scale);
            Vector3 down = Physics.Raycast(over, Vector3.down, out RaycastHit hit, 6f * scale, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) ? hit.point : over + Vector3.down * (0.8f * scale);
            floor.transform.SetPositionAndRotation(down, Quaternion.LookRotation(ahead));
            floor.transform.localScale = Vector3.one * scale;
            Rest();
        }

        private static void Rest()
        {
            pad.localPosition = new Vector3(0f, lowest * ModelScale + 0.002f, -0.46f);
            pad.localRotation = Quaternion.Euler(90f, 0f, 0f);
        }

        private static void Models()
        {
            int wanted = (int)Current.console;
            if (wanted != shownConsole && models == null)
            {
                shownConsole = wanted;
                _ = ToyKit.Solid;
                EmulatorModels.Design next = EmulatorModels.All[Current.console];
                models = Task.Run(() => (next.console().Prepare(), next.pad().Prepare()));
            }
            if (models == null || !models.IsCompleted)
                return;

            Task<(ToyMesh console, ToyMesh pad)> made = models;
            models = null;
            if (made.IsFaulted)
            {
                Logs.LogError($"Emulator TV: {made.Exception}");
                return;
            }
            design = EmulatorModels.All[(GameConsole)shownConsole];
            foreach ((Transform holder, ToyMesh mesh) in new[] { (console, made.Result.console), (pad, made.Result.pad) })
            {
                foreach (Transform old in holder)
                    Object.Destroy(old.gameObject);
                GameObject model = mesh.Make("Model", holder);
                model.transform.localScale = Vector3.one * ModelScale;
                lowest = model.GetComponent<MeshFilter>().sharedMesh.bounds.max.z;
            }
            if (!holding)
                Rest();
        }

        internal static void Fit(Transform screen, float width, float height)
        {
            float pixel = Width / (Wide + Edge * 2f), size = Mathf.Min(Wide / width, High / height) * pixel;
            screen.localPosition = new Vector3(0f, Bar * 0.5f * pixel, 0f);
            screen.localScale = new Vector3(width * size, height * size, 1f);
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
                Fit(screen.transform, width, height);
            }
            upload.LoadRawTextureData(pixels);
            upload.Apply(false);
            Graphics.Blit(upload, picture, new Vector2(1f, -1f), new Vector2(0f, 1f));
        }

        public static void Update()
        {
            while (finished.TryDequeue(out Action done))
                done();
            if (!ToyPlayer.Ready || !ToyWorld.Exists)
            {
                LetGo();
                return;
            }
            if (stand == null)
                Build();
            Models();

            grab.Update(stand.transform, !locked && !holding);
            if (grab.Hand >= 0)
            {
                ReleaseMouse();
                moved = true;
            }
            else if (moved)
            {
                moved = false;
                if (!holding)
                    PutDown();
            }

            bool running = program.Window != IntPtr.Zero;
            if (running && !looking)
                message = "";
            bool play = playPage.gameObject.activeSelf;
            capture.Paused = !play || !running;
            if (play && capture.TryTake(out byte[] pixels, out int width, out int height))
                Show(pixels, width, height);

            string text = message.Length > 0 ? message : running ? "" : $"{Current.name} is not running\n<size=60%>Press Start, or open it on your PC</size>";
            if (text != shownNotice)
            {
                shownNotice = text;
                ToyPlayer.StyleText(notice, text);
            }
            bool lit = play && text.Length == 0 && picture != null;
            screenMaterial.color = lit ? Color.white : new Color(0.05f, 0.05f, 0.06f);
            TvNet.Show(TvKind.Emulator, stand.transform, picture != null ? picture.width / (float)picture.height : 16f / 9f, lit ? picture : null);

            panel.Update();
            if (stand == null)
                return;
            Touch();
            Hold();
            Cable();
        }

        #endregion

        #region Touch

        private static int finger = -1;
        private static Vector2 lastSpot;

        private static void Touch()
        {
            if (!playPage.gameObject.activeSelf || shownNotice != "" || grab.Hand >= 0 || holding)
            {
                ReleaseMouse();
                return;
            }
            EmulatorProgram now = program;
            for (int i = 0; i < 2; i++)
            {
                if (finger >= 0 && finger != i || !panel.Touch(i, out Vector2 at, out bool justNow))
                    continue;
                Vector3 local = screen.transform.InverseTransformPoint(panel.root.TransformPoint(new Vector3(at.x - panel.size.x * 0.5f, panel.size.y * 0.5f - at.y, 0f)));
                Vector2 spot = new Vector2(local.x + 0.5f, 0.5f - local.y);
                if (finger < 0)
                {
                    if (!justNow || spot.x < 0f || spot.y < 0f || spot.x > 1f || spot.y > 1f)
                        continue;
                    finger = i;
                    lastSpot = spot;
                    ToyPlayer.Vibrate(i == 0, 0.5f, 0.03f);
                    Work(() =>
                    {
                        EmulatorProgram.Focus(now.Window);
                        MoveMouse(now, spot);
                        DesktopInput.Button(false, true);
                    });
                }
                else if ((spot - lastSpot).sqrMagnitude > 0.00003f)
                {
                    lastSpot = spot;
                    Vector2 inside = new Vector2(Mathf.Clamp01(spot.x), Mathf.Clamp01(spot.y));
                    Work(() => MoveMouse(now, inside));
                }
                return;
            }
            ReleaseMouse();
        }

        private static void MoveMouse(EmulatorProgram now, Vector2 spot)
        {
            if (EmulatorProgram.Place(now.Window, out DesktopCapture.Monitor place))
                DesktopInput.MoveTo(place, spot.x, spot.y);
        }

        private static void ReleaseMouse()
        {
            if (finger >= 0)
                Work(() => DesktopInput.Button(false, false));
            finger = -1;
        }

        #endregion

        #region Controller

        private static readonly DroneCamera.TurnLock turnLock = new DroneCamera.TurnLock();
        private static GorillaSnapTurn lockedTurn;
        private static bool holding, gripsUsed, taking;
        private static PadRules rules;
        private static PadRules.Hands hands;
        private static readonly Quaternion[] handTurn = new Quaternion[2];
        private static readonly bool[] handKnown = new bool[2];

        /// <summary>While you hold the controller, all buttons are only for the emulator.</summary>
        public static bool Holding => holding;

        public static void TakeInput()
        {
            bool pressed = Controllers.leftJoystickClick || Controllers.rightJoystickClick || Controllers.leftGrab || Controllers.rightGrab || Controllers.leftTrigger > 0.3f || Controllers.rightTrigger > 0.3f
                || Controllers.leftPrimary || Controllers.leftSecondary || Controllers.rightPrimary || Controllers.rightSecondary;
            // After letting go too, until nothing is pressed anymore
            taking = holding || taking && pressed;
            if (!taking)
                return;

            hands = new PadRules.Hands
            {
                a = Controllers.rightPrimary, b = Controllers.rightSecondary, x = Controllers.leftPrimary, y = Controllers.leftSecondary, leftGrip = Controllers.leftGrab, rightGrip = Controllers.rightGrab,
                leftClick = Controllers.leftJoystickClick, rightClick = Controllers.rightJoystickClick, leftTrigger = Controllers.leftTrigger, rightTrigger = Controllers.rightTrigger,
                leftX = Controllers.leftJoystick.x, leftY = Controllers.leftJoystick.y, rightX = Controllers.rightJoystick.x, rightY = Controllers.rightJoystick.y
            };
            Controllers.leftPrimary = Controllers.leftSecondary = Controllers.rightPrimary = Controllers.rightSecondary = Controllers.leftGrab = Controllers.rightGrab = false;
            Controllers.leftJoystickClick = Controllers.rightJoystickClick = Controllers.leftTriggerPressed = Controllers.rightTriggerPressed = false;
            Controllers.leftTrigger = Controllers.rightTrigger = 0f;
            Controllers.leftJoystick = Controllers.rightJoystick = Vector2.zero;
        }

        private static void LockTurning(bool locked)
        {
            GorillaSnapTurn wanted = locked ? GorillaSnapTurn.CachedSnapTurnRef : null;
            if (lockedTurn == wanted)
                return;
            if (lockedTurn != null)
                lockedTurn.UnsetTurningOverride(turnLock);
            if (wanted != null)
                wanted.SetTurningOverride(turnLock);
            lockedTurn = wanted;
        }

        private static void Hold()
        {
            if (!holding)
            {
                if (design == null || !ToyPlayer.Grip(true) || !ToyPlayer.Grip(false) || ToyGrab.Busy[0] || ToyGrab.Busy[1] || !Near(true) || !Near(false))
                    return;
                holding = true;
                gripsUsed = false;
                handKnown[0] = handKnown[1] = false;
                rules = new PadRules();
                hands = new PadRules.Hands { leftGrip = true, rightGrip = true };
                ToyGrab.Busy[0] = ToyGrab.Busy[1] = true;
                ToyPlayer.Vibrate(true, 0.7f, 0.06f);
                ToyPlayer.Vibrate(false, 0.7f, 0.06f);
                Show(playPage);
                Notifications.SendFormat("green", "CONTROLLER", "Hold both joysticks in to let go.");
                if (virtualPad != null && !virtualPad.Real)
                    Notifications.SendFormat("yellow", "CONTROLLER", "The ViGEmBus driver is not installed, so this presses keys on your keyboard: the arrows, Z, X, A, S, Q, W, Enter and right Shift.", 9000);
                // Most emulators only listen to a controller while their window is in front
                EmulatorProgram now = program;
                if (XRSettings.isDeviceActive)
                    Work(() => EmulatorProgram.Focus(now.Window));
            }

            LockTurning(true);
            // The grips that picked it up are not a button press yet
            gripsUsed |= !hands.leftGrip && !hands.rightGrip;
            PadRules.Hands pressed = hands;
            if (!gripsUsed)
                pressed.leftGrip = pressed.rightGrip = false;
            if (rules.Step(pressed, design.sticks, Time.unscaledDeltaTime, out PadState state))
            {
                LetGo();
                return;
            }
            virtualPad?.Send(state, program.Window);

            ToyPlayer.Hand(true, out Vector3 left, out Quaternion leftTurn);
            ToyPlayer.Hand(false, out Vector3 right, out Quaternion rightTurn);
            Vector3 across = right - left, ahead = leftTurn * Vector3.forward + rightTurn * Vector3.forward;
            across = across.sqrMagnitude > 0.0004f && Vector3.Dot(across, ToyPlayer.Camera.right) > 0f ? across.normalized : ToyPlayer.Camera.right;
            ahead = Vector3.ProjectOnPlane(ahead, across);
            if (ahead.sqrMagnitude < 0.01f)
                ahead = Vector3.ProjectOnPlane(ToyPlayer.Camera.forward, across);
            // Flat in the hands with its buttons up, and a bit to the face
            Quaternion turn = Quaternion.AngleAxis(-25f, across) * Quaternion.LookRotation(Vector3.Cross(across, ahead), ahead);
            pad.rotation = Quaternion.Slerp(pad.rotation, turn, 1f - Mathf.Exp(-25f * Time.unscaledDeltaTime));
            pad.position = (left + right) * 0.5f - pad.rotation * (new Vector3(0f, design.grip.y, design.grip.z) * (ModelScale * ToyPlayer.Scale));
        }

        private static bool Near(bool left)
        {
            ToyPlayer.Hand(left, out Vector3 hand, out _);
            return Vector3.Distance(hand, pad.position) < (XRSettings.isDeviceActive ? Reach : 3f) * ToyPlayer.Scale;
        }

        private static void LetGo()
        {
            if (!holding)
                return;
            holding = false;
            taking = true;
            ToyGrab.Busy[0] = ToyGrab.Busy[1] = false;
            LockTurning(false);
            virtualPad?.Send(default, IntPtr.Zero);
            if (pad != null)
                PutDown();
        }

        /// <summary>Keeps your hands on the controller, however far apart the real ones are.</summary>
        internal static void HoldHands(VRRig rig)
        {
            if (pad == null || design == null)
                return;
            for (int i = 0; i < 2; i++)
            {
                VRMap hand = i == 0 ? rig.leftHand : rig.rightHand;
                if (!handKnown[i])
                {
                    handKnown[i] = true;
                    handTurn[i] = Quaternion.Inverse(pad.rotation) * hand.rigTarget.rotation;
                }
                ToyPlayer.Hand(i == 0, out Vector3 real, out _);
                Vector3 spot = pad.position + pad.rotation * (Vector3.Scale(design.grip, new Vector3(i == 0 ? -1f : 1f, 1f, 1f)) * (ModelScale * ToyPlayer.Scale));
                hand.rigTarget.SetPositionAndRotation(hand.rigTarget.position + spot - real, pad.rotation * handTurn[i]);
            }
        }

        private static void Cable()
        {
            if (design == null)
                return;
            float scale = ToyPlayer.Scale;
            Vector3 from = console.TransformPoint(design.port * ModelScale), to = pad.TransformPoint(design.plug * ModelScale), side = floor.transform.right;
            float slack = Mathf.Max(0f, CableLength * scale - Vector3.Distance(from, to)), ground = floor.transform.position.y + 0.005f * scale;
            int count = cable.positionCount;
            cable.widthMultiplier = 0.009f * scale;
            for (int i = 0; i < count; i++)
            {
                float t = i / (count - 1f), loose = 4f * t * (1f - t);
                Vector3 at = Vector3.Lerp(from, to, t) + Vector3.down * (slack * 0.45f * loose) + side * (Mathf.Sin(t * Mathf.PI * 2f) * slack * 0.07f);
                at.y = Mathf.Max(at.y, Mathf.Min(ground, Mathf.Min(from.y, to.y)));
                cable.SetPosition(i, at);
            }
        }

        #endregion

        public static void Disable()
        {
            on = false;
            TvNet.Hide(TvKind.Emulator);
            ReleaseMouse();
            LetGo();
            taking = false;
            LockTurning(false);
            grab.Release();
            program?.Stop();
            capture?.Stop();
            program = null;
            capture = null;
            if (virtualPad != null)
            {
                VirtualPad old = virtualPad;
                virtualPad = null;
                Work(old.Dispose);
            }
            foreach (Object asset in new Object[] { stand, floor, frameMesh, upload, picture, screenMaterial })
                if (asset != null)
                    Object.Destroy(asset);
            stand = floor = null;
            console = pad = null;
            frameMesh = null;
            upload = null;
            picture = null;
            screenMaterial = null;
            screen = null;
            cable = null;
            panel = null;
            notice = null;
            playPage = consolePage = emulatorPage = null;
            models = null;
            design = null;
            shownConsole = -1;
            moved = false;
            message = "";
            ToyWorld.Drop(User);
        }
    }

    [HarmonyPatch(typeof(VRRig), nameof(VRRig.PostTick))]
    public class EmulatorHands
    {
        public static void Postfix(VRRig __instance)
        {
            if (EmulatorTV.Holding && __instance.isOfflineVRRig)
                EmulatorTV.HoldHands(__instance);
        }
    }
}
