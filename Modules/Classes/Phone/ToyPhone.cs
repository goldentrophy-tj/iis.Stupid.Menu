/*
 * ii's Stupid Menu  Modules/Classes/Phone/ToyPhone.cs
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

using iiMenu.Modules.Classes.Making;
using iiMenu.Modules.Classes.Toys;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using iiMenu.Core;
using iiMenu.Modules.Classes.Emulators;
using TMPro;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Phone
{
    /// <summary>A small phone you can hold, use and throw around.</summary>
    public sealed class ToyPhone : MonoBehaviour, IPhoneScreen
    {
        private const string User = "Phone";
        public const float Wide = 440f, Tall = 920f;
        private const float Width = PhoneCase.Width, High = PhoneCase.High, Thick = PhoneCase.Thick;
        private const int PhotoWidth = 1080, PhotoHeight = 1440;
        public static readonly Color dark = new Color(0.07f, 0.08f, 0.1f), red = new Color(0.8f, 0.22f, 0.2f), green = new Color(0.2f, 0.62f, 0.34f), gray = new Color(0.2f, 0.21f, 0.26f);
        public static readonly Color faint = new Color(1f, 1f, 1f, 0.7f);
        public static readonly Vector3 LampAt = new Vector3(0.015f, 0.087f, Thick * 0.5f + 0.005f);

        public static string Folder => $"{PluginInfo.BaseDirectory}/Phone Photos";

        public static string DataFolder => $"{PluginInfo.BaseDirectory}/Phone";

        private static ToyPhone phone;

        private readonly ToyGrab grab = new ToyGrab();
        private readonly bool[] triggerHeld = new bool[2];
        private Rigidbody body;
        private ToyPanel panel;
        private readonly PhoneCase shell = new PhoneCase();
        private readonly PhoneMount mount = new PhoneMount();
        private PhysicsMaterial bouncy;
        private ToyLamp lamp;
        private Transform home, cameraPage, photosPage, clockPage, musicPage, lightPage, page, top;
        private float fellFor, soundAt;

        private Camera lens;
        private RenderTexture view;
        private bool front, flash, shooting;
        private float viewAt;
        private Image shutterFlash;

        private RawImage photo;
        private Texture2D photoTexture;
        private TextMeshProUGUI photoLabel;
        private List<string> photos = new List<string>();
        private int photoIndex, loading;
        private float deleteUntil;

        private TextMeshProUGUI barTime, homeTime, homeDate, clockTime, clockDate, watch;
        private Transform hourHand, minuteHand, secondHand;
        private float watchStart, watchKept;
        private bool watchRuns;
        private int shownMinute = -1, shownSecond = -1;

        private RawImage cover;
        private TextMeshProUGUI song, artist, songTime, playLabel;
        private RectTransform progress;
        private string shownSong;
        private bool musicOpen;

        public static void Enable()
        {
            ToyWorld.Use(User);
            ToyKit.Warm("click", "shutter");
            PhoneNet.Enable();
            Application.onBeforeRender += Follow;
        }

        // Everybody has stopped moving by now, so a phone on a waist does not trail behind
        private static void Follow()
        {
            if (phone != null && ToyPlayer.Ready)
                phone.Hang();
            PhoneNet.Follow();
        }

        public static void UpdatePhone()
        {
            if (!ToyPlayer.Ready || !ToyWorld.Exists)
                return;
            if (phone == null)
            {
                phone = new GameObject("iiMenu_Phone").AddComponent<ToyPhone>();
                phone.transform.SetParent(ToyWorld.Root, false);
                phone.Build();
                phone.ComeBack();
            }
            phone.Run();
            PhoneNet.Update();
        }

        /// <summary>Puts the phone in front of you, or back on your hip.</summary>
        public static void Summon()
        {
            if (phone != null)
                phone.ComeBack();
        }

        public static void Disable()
        {
            Application.onBeforeRender -= Follow;
            PhoneNet.Disable();
            if (phone != null)
            {
                phone.Clean();
                Destroy(phone.gameObject);
            }
            phone = null;
            ToyWorld.Drop(User);
        }

        #region Body

        private void Build()
        {
            shell.Build(transform);

            gameObject.layer = ToyPlayer.PropLayer;
            BoxCollider box = gameObject.AddComponent<BoxCollider>();
            box.size = new Vector3(Width, High, Thick);
            box.material = bouncy = new PhysicsMaterial { bounciness = 0.55f, dynamicFriction = 0.5f, staticFriction = 0.5f, bounceCombine = PhysicsMaterialCombine.Maximum };
            body = gameObject.AddComponent<Rigidbody>();
            body.mass = 0.3f;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.isKinematic = true;
            grab.half = new Vector3(Width * 0.5f, High * 0.5f, Thick);
            grab.blocked = hand => onHip && PhoneMount.HandBusy(hand == 0);

            lamp = new ToyLamp(transform, LampAt);
            panel = MakePanel(transform);
            BuildPages();
            Link.screen = this;
        }

        public static ToyPanel MakePanel(Transform parent)
        {
            ToyPanel made = new ToyPanel("Screen", parent, new Vector2(Wide, Tall), Width * 0.93f);
            made.root.localPosition = Vector3.back * (Thick * 0.5f + 0.0012f);
            return made;
        }

        private static float Size => ToyPlayer.Scale * PhoneLook.Scale * 0.1f;

        private void Hang() => mount.Show(References.LocalRig, PhoneLook.Spot, Size, onHip ? transform : null);

        private void ComeBack()
        {
            Vector3 ahead = Vector3.ProjectOnPlane(ToyPlayer.Forward, Vector3.up).normalized;
            if (ahead == Vector3.zero)
                ahead = Vector3.forward;
            fellFor = 0f;
            grab.Release();
            Hold();
            onHip = PhoneLook.Spot > 0;
            if (onHip)
                return;
            transform.localScale = Vector3.one * Size;
            transform.SetPositionAndRotation(ToyPlayer.Head + (ahead * 0.4f + Vector3.down * 0.1f) * ToyPlayer.Scale, Quaternion.LookRotation(ahead));
        }

        // An interpolated body would pull the phone back to where the physics last had it
        private void Hold()
        {
            body.interpolation = RigidbodyInterpolation.None;
            body.isKinematic = true;
        }

        private void Run()
        {
            transform.localScale = Vector3.one * Size;
            if (onHip && PhoneLook.Spot == 0)
                ComeBack();
            Hang();
            int before = grab.Hand;
            bool wasHeld = before >= 0;
            grab.Update(transform);
            bool held = grab.Hand >= 0;
            if (onHip && held)
            {
                onHip = false;
                mount.Taken();
                grab.Hold(new Vector3(0f, 0.08f, 0.03f) * Size, PhoneMount.InHand);
            }
            if (!onHip && mount.Takes(transform, grab.Hand, before, grab.Velocity))
            {
                onHip = true;
                wasHeld = false;
                Hold();
                Hang();
            }
            body.detectCollisions = !onHip;
            if (held)
                Hold();
            else if (wasHeld)
            {
                body.position = transform.position;
                body.rotation = transform.rotation;
                body.isKinematic = false;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.linearVelocity = Vector3.ClampMagnitude(grab.Velocity * 1.25f, 25f);
                body.angularVelocity = Vector3.Cross(Vector3.up, grab.Velocity) * 1.5f;
            }

            fellFor = !held && !body.isKinematic && body.linearVelocity.y < -4f ? fellFor + Time.deltaTime : 0f;
            if (!held && (fellFor > 4f || Vector3.Distance(transform.position, ToyPlayer.Head) > 25f * ToyPlayer.Scale))
                ComeBack();

            panel.volume = PhoneLook.Volume;
            panel.vibrate = grab.vibrate = PhoneLook.Vibrate;
            triggerNow = false;
            // Hands swing past a hip all the time, so the screen only works once you take the phone
            if (!onHip)
                panel.Update(grab.Hand);
            if (panel.root == null)
                return;
            ReadStick();
            lifted |= !panel.Touch(0, out _, out _) && !panel.Touch(1, out _, out _);

            for (int i = 0; i < 2; i++)
            {
                bool trigger = ToyPlayer.Trigger(i == 0);
                if (trigger && !triggerHeld[i] && grab.Hand == i)
                    triggerNow = true;
                triggerHeld[i] = trigger;
            }

            if (triggerNow && page == cameraPage && !Covered)
                Shoot();
            PressSide();

            lamp.Update();
            ShowTime();
            ShowLook();
            ShowAlerts();
            timer.Tick();
            app?.Update();
            if (page == home && Flick % 2 == 1)
                TurnHome(Flick == 1 ? 1 : -1);
            Tell();
            if (page == cameraPage)
                ShowCamera();
            if (page == photosPage && deleteUntil > 0f && Time.unscaledTime > deleteUntil)
                deleteUntil = 0f;
            if (page == musicPage)
                ShowMusic();
        }

        private void OnCollisionEnter(Collision hit)
        {
            float speed = hit.relativeVelocity.magnitude;
            if (speed < 0.8f || Time.time < soundAt || !ToyWorld.Exists)
                return;
            soundAt = Time.time + 0.08f;
            if (PhoneLook.Volume > 0f)
                ToyWorld.Play("click", transform.position, Mathf.Clamp01(speed * 0.15f) * PhoneLook.Volume, 0.7f);
        }

        private void Clean()
        {
            grab.Release();
            lamp?.Remove();
            mount.Free();
            if (musicOpen)
                ToyPlayer.StopSong();
            ToyPlayer.RemoveCamera(lens);
            Link.screen = null;
            foreach (PhoneApp one in apps.Values)
                one.Clean();
            shell.Free();
            field?.Free();
            PhoneSounds.Free();
            foreach (Object asset in new Object[] { bouncy, view, photoTexture, wallpaper })
                if (asset != null)
                    Destroy(asset);
        }

        #endregion

        #region Pages

        private void BuildPages()
        {
            BuildAlerts();
            BuildHome();
            AppOf(PhoneIcons.Clock);

            cameraPage = panel.Page("Camera Page");
            panel.Button(cameraPage, new Rect(95f, 612f, 70f, 56f), "-", () => TurnZoom(false), height: 36f);
            zoomLabel = panel.Text(cameraPage, new Rect(170f, 612f, 100f, 56f), "", 30f, color: Color.white);
            panel.Button(cameraPage, new Rect(275f, 612f, 70f, 56f), "+", () => TurnZoom(true), height: 36f);
            panel.Button(cameraPage, new Rect(24f, 690f, 116f, 70f), "Flip", () => front = !front, () => front);
            panel.Button(cameraPage, new Rect(300f, 690f, 116f, 70f), "Flash", () => flash = !flash, () => flash);
            panel.Button(cameraPage, new Rect(165f, 675f, 110f, 110f), "", Shoot, color: dark);
            panel.Box(cameraPage, new Rect(165f, 675f, 110f, 110f), Color.white, 55f);
            panel.Box(cameraPage, new Rect(173f, 683f, 94f, 94f), dark, 47f);
            panel.Box(cameraPage, new Rect(179f, 689f, 82f, 82f), Color.white, 41f);
            panel.Text(cameraPage, new Rect(20f, 785f, Wide - 40f, 34f), "Or trigger on the hand holding it", 20f, color: new Color(1f, 1f, 1f, 0.5f));

            photosPage = panel.Page("Photos Page");
            panel.Box(photosPage, new Rect(20f, 70f, 400f, 533f), Color.black, 4f);
            photo = panel.Picture(photosPage, new Rect(20f, 70f, 400f, 533f), null);
            photoLabel = panel.Text(photosPage, new Rect(20f, 610f, Wide - 40f, 40f), "", 24f, color: Color.white);
            panel.Button(photosPage, new Rect(20f, 660f, 126f, 74f), "Newer", () => ShowPhoto(photoIndex - 1), height: 28f);
            panel.Button(photosPage, new Rect(157f, 660f, 126f, 74f), "From PC", AskPicture, () => asking, 28f);
            panel.Button(photosPage, new Rect(294f, 660f, 126f, 74f), "Older", () => ShowPhoto(photoIndex + 1), height: 28f);
            panel.Button(photosPage, new Rect(20f, 746f, 126f, 74f), "Folder", () => { Directory.CreateDirectory(Folder); ToyPlayer.OpenFolder(Folder); }, height: 28f);
            panel.Button(photosPage, new Rect(157f, 746f, 126f, 74f), "Delete", DeletePhoto, () => deleteUntil > 0f, 28f);
            panel.Button(photosPage, new Rect(294f, 746f, 126f, 74f), "Send", SendPhoto, height: 28f);

            clockPage = panel.Page("Clock Page");
            panel.Box(clockPage, new Rect(70f, 90f, 300f, 300f), Color.white, 150f);
            panel.Box(clockPage, new Rect(80f, 100f, 280f, 280f), new Color(0.13f, 0.14f, 0.17f), 140f);
            for (int i = 0; i < 12; i++)
            {
                float angle = i * 30f * Mathf.Deg2Rad;
                panel.Box(clockPage, new Rect(217f + Mathf.Sin(angle) * 122f, 232f - Mathf.Cos(angle) * 122f, 6f, i % 3 == 0 ? 22f : 12f), Color.white, 3f, -i * 30f);
            }
            Transform Pointer(float length, float wide, Color color)
            {
                RectTransform pointer = (RectTransform)panel.Box(clockPage, new Rect(220f - wide * 0.5f, 240f - length, wide, length), color, wide * 0.5f).transform;
                pointer.pivot = new Vector2(0.5f, 0f);
                pointer.anchoredPosition = new Vector2(220f, -240f);
                return pointer;
            }
            hourHand = Pointer(72f, 10f, Color.white);
            minuteHand = Pointer(108f, 7f, Color.white);
            secondHand = Pointer(116f, 3f, red);
            clockTime = panel.Text(clockPage, new Rect(20f, 410f, Wide - 40f, 80f), "", 68f, color: Color.white);
            clockDate = panel.Text(clockPage, new Rect(20f, 488f, Wide - 40f, 40f), "", 26f, color: new Color(1f, 1f, 1f, 0.7f));
            watch = panel.Text(clockPage, new Rect(20f, 580f, Wide - 40f, 80f), "00:00.0", 64f, color: Color.white);
            panel.Button(clockPage, new Rect(20f, 680f, 194f, 80f), "Start / Stop", () =>
            {
                if (watchRuns)
                    watchKept += Time.realtimeSinceStartup - watchStart;
                watchStart = Time.realtimeSinceStartup;
                watchRuns = !watchRuns;
            }, () => watchRuns, 26f);
            panel.Button(clockPage, new Rect(226f, 680f, 194f, 80f), "Reset", () => { watchKept = 0f; watchStart = Time.realtimeSinceStartup; ToyPlayer.StyleText(watch, "00:00.0"); });
            panel.Button(clockPage, new Rect(20f, 772f, 400f, 56f), "Timer and Alarm", () => Open(timer), height: 26f);

            musicPage = panel.Page("Music Page");
            panel.Box(musicPage, new Rect(60f, 90f, 320f, 320f), new Color(0.2f, 0.21f, 0.26f), 18f);
            cover = panel.Picture(musicPage, new Rect(70f, 100f, 300f, 300f), null);
            song = panel.Text(musicPage, new Rect(20f, 430f, Wide - 40f, 56f), "", 40f, color: Color.white);
            artist = panel.Text(musicPage, new Rect(20f, 486f, Wide - 40f, 44f), "", 28f, color: new Color(1f, 1f, 1f, 0.7f));
            panel.Box(musicPage, new Rect(40f, 552f, 360f, 10f), new Color(1f, 1f, 1f, 0.2f), 5f);
            progress = (RectTransform)panel.Box(musicPage, new Rect(40f, 552f, 360f, 10f), Color.white, 5f).transform;
            progress.pivot = new Vector2(0f, 0.5f);
            progress.anchoredPosition = new Vector2(40f, -557f);
            songTime = panel.Text(musicPage, new Rect(40f, 568f, 360f, 36f), "", 22f, color: new Color(1f, 1f, 1f, 0.7f));
            panel.Button(musicPage, new Rect(20f, 640f, 125f, 100f), "Back", () => ToyPlayer.Track(-1), height: 32f);
            playLabel = panel.Button(musicPage, new Rect(157f, 640f, 126f, 100f), "Play", () => ToyPlayer.Track(0), height: 32f);
            panel.Button(musicPage, new Rect(295f, 640f, 125f, 100f), "Next", () => ToyPlayer.Track(1), height: 32f);

            lightPage = panel.Page("Light Page");
            panel.Text(lightPage, new Rect(20f, 110f, Wide - 40f, 60f), "Flashlight", 44f, color: Color.white);
            panel.Button(lightPage, new Rect(95f, 300f, 250f, 250f), "On / Off", () => lamp.On = !lamp.On, () => lamp.On, 44f);

            top.SetAsLastSibling();
            foreach (Transform other in new[] { cameraPage, photosPage, clockPage, musicPage, lightPage })
                other.gameObject.SetActive(false);
            page = home;
        }

        private void Open(Transform next)
        {
            if (page == next)
                return;
            app?.Close();
            app = null;
            sendTo = 0;
            page.gameObject.SetActive(false);
            page = next;
            page.gameObject.SetActive(true);
            if (musicOpen && next != musicPage)
            {
                musicOpen = false;
                ToyPlayer.StopSong();
            }
            if (next == photosPage)
            {
                photos = Directory.Exists(Folder) ? new DirectoryInfo(Folder).GetFiles("*.jpg").OrderByDescending(file => file.LastWriteTimeUtc).Select(file => file.FullName).ToList() : new List<string>();
                ShowPhoto(0);
            }
            shownMinute = shownSecond = -1;
        }

        private void ShowTime()
        {
            if (watchRuns && page == clockPage)
            {
                float passed = watchKept + Time.realtimeSinceStartup - watchStart;
                watch.SetText("{0:00}:{1:00.0}", (int)(passed / 60f), passed % 60f);
            }
            Color white = shutterFlash.color;
            if (white.a > 0f)
                shutterFlash.color = new Color(1f, 1f, 1f, Mathf.Max(0f, white.a - Time.unscaledDeltaTime * 4f));
            shutterFlash.enabled = white.a > 0f;

            DateTime now = DateTime.Now;
            if (now.Second == shownSecond)
                return;
            shownSecond = now.Second;
            if (page == clockPage)
            {
                hourHand.localRotation = Quaternion.Euler(0f, 0f, -(now.Hour % 12 + now.Minute / 60f) * 30f);
                minuteHand.localRotation = Quaternion.Euler(0f, 0f, -(now.Minute + now.Second / 60f) * 6f);
                secondHand.localRotation = Quaternion.Euler(0f, 0f, -now.Second * 6f);
            }
            if (now.Minute == shownMinute)
                return;
            shownMinute = now.Minute;
            string time = now.ToShortTimeString(), date = now.ToString("dddd, MMMM d");
            ToyPlayer.StyleText(barTime, time);
            ToyPlayer.StyleText(homeTime, time);
            ToyPlayer.StyleText(clockTime, time);
            ToyPlayer.StyleText(homeDate, date);
            ToyPlayer.StyleText(clockDate, date);
        }

        #endregion

        #region Apps

        private readonly Dictionary<int, PhoneApp> apps = new Dictionary<int, PhoneApp>();
        private readonly Transform[] homePages = new Transform[2];
        private readonly Image[] homeDots = new Image[2];
        private readonly PhoneTimer timer = new PhoneTimer();
        private PhoneApp app;
        private PhoneCanvas field;
        private Image back, shade, badge;
        private TextMeshProUGUI badgeLabel;
        private GameObject turnLeft, turnRight;
        private RawImage paper;
        private Texture2D wallpaper;
        private bool onHip, triggerNow, stickBack = true, lifted;
        private int homePage, seenChanges = -1, shownWallpaper;
        private float shownBrightness = 1f;

        public ToyPanel Panel => panel;
        public PhoneLink Link => PhoneNet.Link;
        /// <summary>The picture games draw into. Only one game is open at a time, so they share it.</summary>
        public PhoneCanvas Field => field ??= new PhoneCanvas(PhoneGame.FieldWidth, PhoneGame.FieldHeight);
        /// <summary>The trigger of the hand that holds the phone was just pressed.</summary>
        public bool TriggerNow => triggerNow;
        /// <summary>The thumbstick of the hand that holds the phone.</summary>
        public Vector2 Stick { get; private set; }
        /// <summary>Which way that thumbstick was just pushed: 0 up, 1 right, 2 down, 3 left, or -1.</summary>
        public int Flick { get; private set; } = -1;
        /// <summary>Something is in front of the app, so it should wait.</summary>
        public bool Covered => alerts.Count > 0;

        private void ReadStick()
        {
            Stick = grab.Hand >= 0 ? ToyPlayer.Stick(grab.Hand == 0) : Vector2.zero;
            Flick = -1;
            float far = Mathf.Max(Mathf.Abs(Stick.x), Mathf.Abs(Stick.y));
            if (far < 0.4f)
                stickBack = true;
            if (far < 0.6f || !stickBack || Covered)
                return;
            stickBack = false;
            Flick = Mathf.Abs(Stick.y) > Mathf.Abs(Stick.x) ? Stick.y > 0f ? 0 : 2 : Stick.x > 0f ? 1 : 3;
        }

        /// <summary>A finger on the screen, unless something is in front of the app.</summary>
        public bool Finger(out Vector2 spot, out bool began)
        {
            spot = default;
            began = false;
            if (Covered || onHip || !lifted)
                return false;
            return panel.Touch(0, out spot, out began) || panel.Touch(1, out spot, out began);
        }

        private PhoneApp AppOf(int id)
        {
            if (apps.TryGetValue(id, out PhoneApp found))
                return found;
            found = id == PhoneIcons.Clock ? timer : PhoneApp.Make(id);
            found.phone = this;
            found.id = id;
            return apps[id] = found;
        }

        public T App<T>(int id) where T : PhoneApp => (T)AppOf(id);

        public void Open(int id) => Open(AppOf(id));

        public void Open(PhoneApp next)
        {
            if (next.page == null)
            {
                next.phone = this;
                next.page = panel.Page(PhoneIcons.All[next.id].name);
                next.Build();
                top.SetAsLastSibling();
            }
            if (page != next.page)
                Open(next.page);
            app = next;
            // The finger that pressed the icon must not press something in the app too
            lifted = false;
            next.Open();
        }

        public void GoHome() => Open(home);

        private int AppNow => app != null ? app.id : page == cameraPage ? PhoneIcons.Camera : page == photosPage ? PhoneIcons.Photos : page == clockPage ? PhoneIcons.Clock : page == musicPage ? PhoneIcons.Music : page == lightPage ? PhoneIcons.Light : PhoneIcons.Home;

        private void BuildHome()
        {
            Transform behind = panel.Page("Back");
            behind.SetAsFirstSibling();
            back = panel.Box(behind, new Rect(0f, 0f, Wide, Tall), dark, 34f);
            paper = panel.Picture(behind, new Rect(0f, 0f, Wide, Tall), null);
            paper.enabled = false;
            home = panel.Page("Home");
            homeTime = panel.Text(home, new Rect(20f, 90f, Wide - 40f, 120f), "", 110f, color: Color.white);
            homeDate = panel.Text(home, new Rect(20f, 205f, Wide - 40f, 44f), "", 30f, color: faint);

            Transform[] old = null;
            int[] slots =
            {
                PhoneIcons.Camera, PhoneIcons.Photos, PhoneIcons.Clock, PhoneIcons.Music, PhoneIcons.Light, PhoneIcons.People, PhoneIcons.Games, PhoneIcons.Calculator, PhoneIcons.Notes,
                PhoneIcons.Paint, PhoneIcons.Find, PhoneIcons.Weather, PhoneIcons.Room, PhoneIcons.Settings
            };
            for (int i = 0; i < 2; i++)
            {
                homePages[i] = panel.Page($"Home {i + 1}");
                homePages[i].SetParent(home, false);
                homeDots[i] = panel.Box(home, new Rect(205f + i * 20f, 822f, 10f, 10f), Color.white, 5f);
            }
            for (int i = 0; i < slots.Length; i++)
            {
                int id = slots[i];
                float x = 34f + i % 3 * 130f, y = 330f + i % 9 / 3 * 170f;
                panel.Button(homePages[i / 9], new Rect(x, y, 112f, 112f), "", () =>
                {
                    old ??= new[] { null, cameraPage, photosPage, clockPage, musicPage, lightPage };
                    if (id < old.Length)
                        Open(old[id]);
                    else
                        Open(id);
                }, color: PhoneIcons.All[id].color);
                panel.Text(homePages[i / 9], new Rect(x - 6f, y + 114f, 124f, 34f), PhoneIcons.All[id].name, 24f, color: Color.white);
                Transform icon = panel.Page(PhoneIcons.All[id].name);
                icon.SetParent(homePages[i / 9], false);
                ((RectTransform)icon).anchoredPosition += new Vector2(x, -y);
                PhoneIcons.Draw(panel, icon, id, false);
                if (id != PhoneIcons.People)
                    continue;
                badge = panel.Box(icon, new Rect(82f, -10f, 42f, 42f), red, 21f);
                badgeLabel = panel.Text(icon, new Rect(84f, -10f, 38f, 42f), "", 26f, color: Color.white);
            }
            turnLeft = Side(20f, "<", -1);
            turnRight = Side(344f, ">", 1);
            TurnHome(0);

            GameObject Side(float x, string sign, int way)
            {
                Transform holder = panel.Page("Turn");
                holder.SetParent(home, false);
                panel.Button(holder, new Rect(x, 838f, 76f, 60f), sign, () => TurnHome(way), height: 34f);
                return holder.gameObject;
            }
        }

        private void TurnHome(int way)
        {
            homePage = Mathf.Clamp(homePage + way, 0, 1);
            for (int i = 0; i < 2; i++)
            {
                homePages[i].gameObject.SetActive(i == homePage);
                homeDots[i].color = new Color(1f, 1f, 1f, i == homePage ? 1f : 0.35f);
            }
            turnLeft.SetActive(homePage == 1);
            turnRight.SetActive(homePage == 0);
        }

        /// <summary>Wear the look from the settings. It only changes something when a setting did.</summary>
        private void ShowLook()
        {
            shell.Paint(PhoneLook.StockCase, PhoneLook.StockCase ? Color.white : PhoneLook.CaseColor);
            float brightness = PhoneLook.Brightness * (onHip && !Covered && Time.unscaledTime > toastUntil ? 0.4f : 1f);
            if (shownBrightness != brightness)
            {
                shownBrightness = brightness;
                shade.enabled = shownBrightness < 1f;
                shade.color = new Color(0f, 0f, 0f, (1f - shownBrightness) * 0.9f);
            }
            if (shownWallpaper != PhoneLook.Wallpaper)
            {
                shownWallpaper = PhoneLook.Wallpaper;
                paper.enabled = false;
                FreePaper();
                if (shownWallpaper == PhoneLook.PhotoWallpaper)
                    PhotoPaper();
                else if (shownWallpaper > PhoneLook.ThemeWallpaper)
                {
                    wallpaper = new Texture2D(220, 460, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                    PhoneLook.DrawWallpaper(wallpaper, shownWallpaper);
                    ShowPaper(new Rect(0f, 0f, 1f, 1f));
                }
            }
            back.color = shownWallpaper == PhoneLook.ThemeWallpaper ? page == home ? ToyPlayer.PanelColor : ToyPlayer.PanelColor * new Color(0.45f, 0.45f, 0.45f, 1f) : dark;
            // Apps get a darker wallpaper, so their text stays readable
            paper.color = page == home ? shownWallpaper == PhoneLook.PhotoWallpaper ? new Color(0.62f, 0.62f, 0.62f) : Color.white : new Color(0.25f, 0.25f, 0.25f);

            if (seenChanges == Link.Changes)
                return;
            seenChanges = Link.Changes;
            int unread = 0;
            foreach (PhonePerson person in Link.People)
                unread += person.unread;
            badge.enabled = badgeLabel.enabled = unread > 0;
            badgeLabel.SetText("{0}", Mathf.Min(unread, 99));
        }

        private void FreePaper()
        {
            if (wallpaper != null)
                Destroy(wallpaper);
            wallpaper = null;
        }

        private void ShowPaper(Rect part)
        {
            paper.texture = wallpaper;
            paper.uvRect = part;
            paper.enabled = true;
        }

        private async void PhotoPaper()
        {
            byte[] file = null;
            string folder = Path.GetFullPath(Folder);
            try { file = await Task.Run(() => Directory.Exists(folder) ? new DirectoryInfo(folder).GetFiles("*.jpg").OrderByDescending(one => one.LastWriteTimeUtc).Select(one => File.ReadAllBytes(one.FullName)).FirstOrDefault() : null); }
            catch (Exception swallowed) { Logs.LogError($"Could not open the photo: {swallowed.Message}"); }
            if (this == null || phone != this || file == null || shownWallpaper != PhoneLook.PhotoWallpaper)
                return;
            FreePaper();
            wallpaper = new Texture2D(2, 2, TextureFormat.RGB24, true) { wrapMode = TextureWrapMode.Clamp };
            if (!wallpaper.LoadImage(file, true))
                return;
            float part = Wide / Tall * wallpaper.height / wallpaper.width;
            ShowPaper(part < 1f ? new Rect((1f - part) * 0.5f, 0f, part, 1f) : new Rect(0f, (1f - 1f / part) * 0.5f, 1f, 1f / part));
        }

        public void Sound(string name, float volume = 0.5f)
        {
            if (PhoneLook.Volume > 0f && ToyWorld.Exists)
                ToyWorld.Play(PhoneSounds.Get(name), transform.position, volume * PhoneLook.Volume, 1f, null);
        }

        /// <summary>A small click for things on the screen that are not buttons.</summary>
        public void Tap()
        {
            if (PhoneLook.Volume > 0f)
                ToyWorld.Play("click", transform.position, 0.3f * PhoneLook.Volume, 1.6f, null);
            for (int i = 0; i < 2; i++)
                if (PhoneLook.Vibrate && panel.Touch(i, out _, out _))
                    ToyPlayer.Vibrate(i == 0, 0.6f, 0.03f);
        }

        /// <summary>Writes a file of the phone without holding up the game.</summary>
        public static void Store(string file, string content)
        {
            string folder = Path.GetFullPath(DataFolder);
            stored = stored.ContinueWith(_ =>
            {
                try
                {
                    Directory.CreateDirectory(folder);
                    File.WriteAllText(Path.Combine(folder, file), content);
                }
                catch (Exception exception) { Logs.LogError($"Could not save {file} of the phone: {exception.Message}"); }
            });
        }

        // One after another, so an older version of a file never ends up on top of a newer one
        private static Task stored = Task.CompletedTask;

        public static string Stored(string file)
        {
            string path = Path.Combine(DataFolder, file);
            try { return File.Exists(path) ? File.ReadAllText(path) : ""; }
            catch (Exception exception)
            {
                Logs.LogError($"Could not open {file} of the phone: {exception.Message}");
                return "";
            }
        }

        #endregion

        #region Alerts

        private sealed class Alert
        {
            public string key, title, text, yes, no;
            public Action accept, decline;
            public bool rings;
        }

        private readonly List<Alert> alerts = new List<Alert>();
        private Transform alertPage, toastPage;
        private TextMeshProUGUI alertTitle, alertText, alertYes, alertNo, toastTitle, toastText;
        private Alert shownAlert;
        private Action toastOpen;
        private float ringAt, toastUntil;

        // Built before every other page, because the first button in the list gets the press
        private void BuildAlerts()
        {
            top = panel.Page("Top");
            barTime = panel.Text(top, new Rect(28f, 16f, 160f, 34f), "", 26f, TextAlignmentOptions.Left, Color.white);
            panel.Box(top, new Rect(372f, 22f, 36f, 20f), Color.white, 5f);
            panel.Box(top, new Rect(410f, 28f, 4f, 8f), Color.white, 2f);

            alertPage = panel.Page("Alert");
            Transform toastHolder = panel.Page("Toast");
            Transform homeButton = panel.Page("Home Button");
            homeButton.SetParent(top, false);
            alertPage.SetParent(top, false);
            toastPage = toastHolder;
            toastPage.SetParent(top, false);

            Image shield = panel.Box(alertPage, new Rect(0f, 0f, Wide, Tall), new Color(0f, 0f, 0f, 0.72f), 34f);
            shield.name = "Shield";
            panel.Box(alertPage, new Rect(24f, 270f, 392f, 330f), new Color(0.16f, 0.17f, 0.21f), 26f);
            alertTitle = panel.Text(alertPage, new Rect(44f, 294f, 352f, 60f), "", 42f, color: Color.white);
            alertText = panel.Text(alertPage, new Rect(44f, 360f, 352f, 90f), "", 28f, color: faint);
            alertText.textWrappingMode = TextWrappingModes.Normal;
            alertNo = panel.Button(alertPage, new Rect(44f, 480f, 168f, 96f), "", () => Finish(false), height: 32f, color: red);
            alertYes = panel.Button(alertPage, new Rect(228f, 480f, 168f, 96f), "", () => Finish(true), height: 32f, color: green);
            panel.Button(alertPage, new Rect(0f, 0f, Wide, Tall), "", () => { }, color: Color.clear);
            alertPage.gameObject.SetActive(false);

            panel.Button(toastPage, new Rect(12f, 10f, 416f, 96f), "", () =>
            {
                toastUntil = 0f;
                toastOpen?.Invoke();
            }, color: new Color(0.24f, 0.26f, 0.33f));
            toastTitle = panel.Text(toastPage, new Rect(34f, 18f, 372f, 36f), "", 28f, TextAlignmentOptions.Left, Color.white);
            toastText = panel.Text(toastPage, new Rect(34f, 54f, 372f, 40f), "", 26f, TextAlignmentOptions.Left, faint);
            toastTitle.richText = toastText.richText = alertTitle.richText = false;
            toastText.fontSizeMin = 20f;
            toastPage.gameObject.SetActive(false);

            panel.Button(homeButton, new Rect(110f, 838f, 220f, 60f), "Home", GoHome, height: 26f);
            shutterFlash = panel.Box(top, new Rect(0f, 0f, Wide, Tall), new Color(1f, 1f, 1f, 0f), 34f);
            shade = panel.Box(top, new Rect(0f, 0f, Wide, Tall), Color.clear, 34f);
            shade.enabled = false;
        }

        /// <summary>Asks something in front of everything else. One with the same key takes the place of the old one.</summary>
        public void Ask(string key, string title, string text, string yes, Action accept, string no, Action decline, bool rings)
        {
            Forget(key);
            alerts.Add(new Alert { key = key, title = title, text = text, yes = yes, no = no, accept = accept, decline = decline, rings = rings });
            if (!rings)
                Sound("text");
        }

        public void Forget(string key) => alerts.RemoveAll(alert => alert.key == key);

        private void Finish(bool yes)
        {
            if (alerts.Count == 0)
                return;
            Alert alert = alerts[0];
            alerts.RemoveAt(0);
            lifted = false;
            (yes ? alert.accept : alert.decline)?.Invoke();
        }

        public void Toast(string title, string text, Action open = null)
        {
            ToyPlayer.StyleText(toastTitle, title, false);
            ToyPlayer.StyleText(toastText, text, false);
            toastOpen = open;
            toastUntil = Time.unscaledTime + 4f;
        }

        private void ShowAlerts()
        {
            bool toast = Time.unscaledTime < toastUntil;
            if (toastPage.gameObject.activeSelf != toast)
                toastPage.gameObject.SetActive(toast);

            Alert alert = alerts.Count > 0 ? alerts[0] : null;
            if (alert != shownAlert)
            {
                shownAlert = alert;
                ringAt = 0f;
                alertPage.gameObject.SetActive(alert != null);
                if (alert != null)
                {
                    ToyPlayer.StyleText(alertTitle, alert.title, false);
                    ToyPlayer.StyleText(alertText, alert.text);
                    ToyPlayer.StyleText(alertYes, alert.yes);
                    ToyPlayer.StyleText(alertNo, alert.no);
                }
            }
            if (alert == null || !alert.rings || Time.unscaledTime < ringAt)
                return;
            ringAt = Time.unscaledTime + 2f;
            Sound($"ring{PhoneLook.Ringtone}", 0.8f);
            if (!PhoneLook.Vibrate)
                return;
            ToyPlayer.Vibrate(true, 0.8f, 0.4f);
            ToyPlayer.Vibrate(false, 0.8f, 0.4f);
        }

        #endregion

        #region Others

        private void Tell()
        {
            if (Link.People.Count == 0)
                return;
            PhoneShown shown = new PhoneShown
            {
                scale = (byte)PhoneLook.Scale, app = (byte)AppNow, stock = PhoneLook.StockCase, rainbow = PhoneLook.RainbowCase, lamp = lamp.On, ringing = shownAlert != null && shownAlert.rings, mount = (byte)PhoneLook.Spot,
                color = PhoneLook.StockCase || PhoneLook.RainbowCase ? new Color32(255, 255, 255, 255) : (Color32)PhoneLook.CaseColor
            };
            if (grab.Hand >= 0)
            {
                ToyPlayer.Hand(grab.Hand == 0, out Vector3 hand, out Quaternion turn);
                Quaternion inverse = Quaternion.Inverse(turn);
                Link.Tell(grab.Hand == 0 ? PhonePlace.LeftHand : PhonePlace.RightHand, inverse * (transform.position - hand) / Mathf.Max(ToyPlayer.Scale, 0.01f), inverse * transform.rotation, Vector3.zero, shown);
            }
            else if (onHip)
                Link.Tell(PhoneLook.Spot == 1 ? PhonePlace.LeftHip : PhonePlace.RightHip, Vector3.zero, Quaternion.identity, Vector3.zero, shown);
            else
                Link.Tell(PhonePlace.World, transform.position, transform.rotation, body.isKinematic ? Vector3.zero : body.linearVelocity, shown);
        }

        void IPhoneScreen.Left(PhonePerson person) => PhoneNet.Left(person.actor);

        void IPhoneScreen.Texted(PhonePerson person, string text)
        {
            PhonePeople people = App<PhonePeople>(PhoneIcons.People);
            if (app == people && people.Reading(person.actor))
                Link.Seen(person);
            else
                Toast(person.name, text, () => people.Chat(person.actor));
            Sound("text");
        }

        void IPhoneScreen.CallChanged(string note)
        {
            PhoneCaller caller = App<PhoneCaller>(PhoneIcons.Call);
            if (Link.Call == PhoneCall.Ringing)
                Ask("call", Link.Find(Link.CallWith)?.name, "is calling you", "Answer", () => { Link.Answer(); Open(caller); }, "Decline", () => Link.HangUp("Call declined"), true);
            else
                Forget("call");
            if (note != null)
                Toast("Phone", note);
            caller.Changed();
        }

        void IPhoneScreen.Offered(PhonePerson person) =>
            Ask("photo", person.name, "wants to send you a photo", "Accept", () => Link.TakePhoto(true), "Decline", () => Link.TakePhoto(false), false);

        void IPhoneScreen.PhotoStep(string note)
        {
            if (!Link.Offering)
                Forget("photo");
            if (note != null)
                Toast("Photos", note);
        }

        void IPhoneScreen.PhotoCame(PhonePerson person, byte[] picture)
        {
            PhoneInbox inbox = App<PhoneInbox>(PhoneIcons.Photos);
            inbox.Take(person.name, picture);
            Sound("good");
            Open(inbox);
        }

        void IPhoneScreen.Invited(PhonePerson person, bool drop) =>
            Ask("game", person.name, drop ? "wants to play Four in a Row" : "wants to play Tic Tac Toe", "Play", () => Link.AcceptInvite(true), "Decline", () => Link.AcceptInvite(false), false);

        void IPhoneScreen.DuelChanged(string note)
        {
            if (!Link.Asked)
                Forget("game");
            if (note != null)
                Toast("Games", note);
            foreach (int id in new[] { PhoneIcons.TicTacToe, PhoneIcons.ConnectFour })
                App<PhoneDuel>(id).Changed();
        }

        #endregion

        #region Camera

        private void PlaceLens()
        {
            lens.transform.localPosition = new Vector3(front ? 0f : 0.033f, front ? High * 0.47f : 0.086f, (front ? -1f : 1f) * (Thick * 0.5f + 0.008f));
            lens.transform.localRotation = Quaternion.Euler(0f, front ? 180f : 0f, 0f);
            lens.fieldOfView = PhoneLook.Fov(front ? 74f : 62f);
            lens.nearClipPlane = 0.02f * ToyPlayer.Scale;
        }

        private TextMeshProUGUI zoomLabel;
        private int shownZoom;

        private static void TurnZoom(bool up)
        {
            if (up ? PhoneLook.Zoom + 5 <= PhoneLook.MostZoom : PhoneLook.Zoom - 5 >= PhoneLook.LeastZoom)
                ToyPlayer.Cycle("Change Phone Camera Zoom", up);
        }

        private void ShowCamera()
        {
            if (shownZoom != PhoneLook.Zoom)
            {
                shownZoom = PhoneLook.Zoom;
                ToyPlayer.StyleText(zoomLabel, $"{shownZoom * 0.1f:0.#}x", false);
            }
            if (view == null)
            {
                view = new RenderTexture(360, 480, 24);
                lens = ToyPlayer.MakeCamera("iiMenu_PhoneCamera", transform, view);
                RawImage finder = panel.Picture(cameraPage, new Rect(20f, 70f, 400f, 533f), view);
                finder.name = "Finder";
            }
            Vector3 way = transform.position - ToyPlayer.Camera.position;
            if (Time.unscaledTime < viewAt || Vector3.Angle(ToyPlayer.Camera.forward, way) > 75f)
                return;
            viewAt = Time.unscaledTime + 1f / 24f;
            PlaceLens();
            lens.Render();
        }

        private void Shoot()
        {
            if (shooting || lens == null)
                return;
            shooting = true;
            bool lit = flash;
            Color white = Color.white;
            white.a = 0.9f;
            shutterFlash.color = white;
            if (PhoneLook.Volume > 0f)
                ToyWorld.Play("shutter", transform.position, 0.8f * PhoneLook.Volume, 1f);

            RenderTexture large = RenderTexture.GetTemporary(PhotoWidth, PhotoHeight, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 4);
            PlaceLens();
            lens.targetTexture = large;
            lens.Render();
            lens.targetTexture = view;
            if (lit)
                ToyWorld.Light(lens.transform.position + lens.transform.forward * 0.3f, -lens.transform.forward, new Color(1f, 0.98f, 0.92f), 3f, 0.18f, true);
            Keep(large, lit, true);
        }

        private readonly bool[] onSide = new bool[2];

        private void PressSide()
        {
            for (int i = 0; i < 2; i++)
            {
                Vector3 off = transform.InverseTransformPoint(ToyPlayer.Finger(i == 0)) - PhoneCase.ShotButton;
                bool on = !onHip && grab.Hand != i && !ToyGrab.Busy[i] && off.x > -0.002f && off.x < 0.014f && Mathf.Abs(off.y) < 0.014f && Mathf.Abs(off.z) < 0.011f;
                if (on && !onSide[i])
                {
                    if (PhoneLook.Vibrate)
                        ToyPlayer.Vibrate(i == 0, 0.7f, 0.04f);
                    Screenshot();
                }
                onSide[i] = on;
            }
        }

        /// <summary>A picture of the screen of the phone, kept with the photos.</summary>
        private void Screenshot()
        {
            if (shooting)
                return;
            shooting = true;
            RenderTexture large = RenderTexture.GetTemporary((int)Wide * 2, (int)Tall * 2, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 4);
            Camera eye = ToyPlayer.MakeCamera("iiMenu_PhoneScreenshot", null, large);
            eye.transform.SetPositionAndRotation(panel.root.position - panel.root.forward * (0.05f * Size), panel.root.rotation);
            eye.orthographic = true;
            eye.orthographicSize = Tall * 0.5f * panel.root.lossyScale.y;
            eye.nearClipPlane = 0.045f * Size;
            eye.farClipPlane = 0.055f * Size;
            eye.cullingMask = 1 << panel.root.gameObject.layer;
            eye.clearFlags = CameraClearFlags.SolidColor;
            eye.backgroundColor = Color.black;
            eye.Render();
            ToyPlayer.RemoveCamera(eye);

            shutterFlash.color = new Color(1f, 1f, 1f, 0.9f);
            if (PhoneLook.Volume > 0f)
                ToyWorld.Play("shutter", transform.position, 0.8f * PhoneLook.Volume, 1f);
            Toast("Screenshot", "Saved to Photos");
            Keep(large, false, false);
        }

        private void Keep(RenderTexture large, bool lit, bool print)
        {
            int width = large.width, height = large.height;
            string folder = Path.GetFullPath(Folder);
            AsyncGPUReadback.Request(large, 0, TextureFormat.RGBA32, request =>
            {
                RenderTexture.ReleaseTemporary(large);
                if (request.hasError)
                {
                    shooting = false;
                    ToyPlayer.Error("Could not take the photo.");
                    return;
                }
                byte[] pixels = request.GetData<byte>().ToArray();
                Task.Run(() => Save(pixels, width, height, lit, folder, print)).ContinueWith(saved =>
                {
                    shooting = false;
                    if (saved.IsFaulted)
                        Logs.LogError($"Could not save the phone photo: {saved.Exception?.GetBaseException().Message}");
                });
            });
        }

        public static string Save(byte[] pixels, int width, int height, bool lit, string folder, bool print = true)
        {
            if (lit)
                Brighten(pixels, width, height);
            for (int i = 3; i < pixels.Length; i += 4)
                pixels[i] = 255;
            byte[] encoded = ImageConversion.EncodeArrayToJPG(pixels, GraphicsFormat.R8G8B8A8_SRGB, (uint)width, (uint)height, 0, 92);
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, $"Phone {DateTime.Now:yyyy-MM-dd HH-mm-ss-fff}.jpg");
            File.WriteAllBytes(path, encoded);
            if (print)
                PhotoWall.Develop(pixels, width, height);
            return path;
        }

        // The maps do not react to a real light, so the flash is added to the picture. Strongest in the middle, like a small phone flash.
        private static void Brighten(byte[] pixels, int width, int height)
        {
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    float dx = (x - width * 0.5f) / height, dy = (y - height * 0.5f) / height;
                    float gain = 1.12f + 0.85f * Mathf.Exp(-(dx * dx + dy * dy) * 5f);
                    int at = (y * width + x) * 4;
                    for (int c = 0; c < 3; c++)
                    {
                        float value = pixels[at + c] / 255f * gain;
                        pixels[at + c] = (byte)(255f * Mathf.Min(1f, value > 0.8f ? 0.8f + (value - 0.8f) * 0.35f : value));
                    }
                }
        }

        #endregion

        #region Photos

        private void ShowPhoto(int index)
        {
            deleteUntil = 0f;
            fromPC = false;
            loading++;
            if (photos.Count == 0)
            {
                photoIndex = 0;
                photo.enabled = false;
                ToyPlayer.StyleText(photoLabel, "No photos yet");
                return;
            }
            photoIndex = Mathf.Clamp(index, 0, photos.Count - 1);
            ShowFile(photos[photoIndex], $"{photoIndex + 1} of {photos.Count}");
        }

        private static bool asking;
        private bool fromPC;

        private void AskPicture()
        {
            if (asking)
                return;
            asking = true;
            Toast("Photos", "Pick a picture on your PC screen");
            TaskCompletionSource<string> picked = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            Thread ask = new Thread(() =>
            {
                try { picked.SetResult(EmulatorProgram.Ask("Pick a picture to send", "Pictures (*.png;*.jpg;*.jpeg)\0*.png;*.jpg;*.jpeg\0\0")); }
                catch (Exception exception) { picked.SetException(exception); }
            }) { IsBackground = true, Name = "iiMenu Phone Picture" };
            ask.SetApartmentState(ApartmentState.STA);
            ask.Start();
            ShowPicked(picked.Task);
        }

        private async void ShowPicked(Task<string> picked)
        {
            string path = null;
            try { path = await picked; }
            catch (Exception exception) { Logs.LogError($"Could not ask for a picture: {exception.Message}"); }
            asking = false;
            if (this == null || phone != this || path == null)
                return;
            Open(photosPage);
            deleteUntil = 0f;
            fromPC = true;
            ShowFile(path, "Press Send to send it");
        }

        private async void ShowFile(string path, string label)
        {
            int ticket = ++loading;
            ToyPlayer.StyleText(photoLabel, label);
            byte[] encoded = null;
            try { encoded = await Task.Run(() => File.ReadAllBytes(path)); }
            catch (Exception swallowed) { Logs.LogError($"Could not open the photo: {swallowed.Message}"); }
            if (this == null || phone != this || ticket != loading)
                return;
            if (photoTexture == null)
                photoTexture = new Texture2D(2, 2, TextureFormat.RGB24, true) { filterMode = FilterMode.Trilinear };
            photo.enabled = encoded != null && photoTexture.LoadImage(encoded, false);
            photo.texture = photoTexture;
            if (!photo.enabled)
            {
                ToyPlayer.StyleText(photoLabel, "Could not open this photo");
                return;
            }
            float fit = Mathf.Min(400f / photoTexture.width, 533f / photoTexture.height);
            photo.rectTransform.sizeDelta = new Vector2(photoTexture.width, photoTexture.height) * fit;
        }

        private int sendTo;

        /// <summary>Opens the photos to pick one for someone.</summary>
        public void PickPhoto(int actor)
        {
            Open(photosPage);
            sendTo = actor;
            if (photos.Count > 0)
                ToyPlayer.StyleText(photoLabel, "Find the photo, then press Send");
        }

        private void SendPhoto()
        {
            if (!photo.enabled)
                return;
            int actor = sendTo;
            if (Link.Find(actor) != null)
                SendPhoto(actor);
            else
                App<PhonePeople>(PhoneIcons.People).Pick(SendPhoto);
        }

        // The photo on the screen, small enough to go through in a few seconds
        private void SendPhoto(int actor)
        {
            sendTo = 0;
            if (photoTexture == null)
                return;
            float fit = Mathf.Min(1f, 400f / Mathf.Max(photoTexture.width, photoTexture.height));
            int wide = Mathf.Max(1, (int)(photoTexture.width * fit)), high = Mathf.Max(1, (int)(photoTexture.height * fit));
            RenderTexture small = RenderTexture.GetTemporary(wide, high, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(photoTexture, small);
            AsyncGPUReadback.Request(small, 0, TextureFormat.RGBA32, async request =>
            {
                RenderTexture.ReleaseTemporary(small);
                if (request.hasError)
                    return;
                byte[] pixels = request.GetData<byte>().ToArray();
                byte[] file = await Task.Run(() => Shrink(pixels, wide, high));
                if (this == null || phone != this)
                    return;
                string problem = Link.Offer(actor, file);
                Toast("Photos", problem ?? $"Asking {Link.Find(actor)?.name}");
            });
        }

        public static byte[] Shrink(byte[] pixels, int wide, int high)
        {
            for (int quality = 70; quality > 5; quality -= 12)
            {
                byte[] file = ImageConversion.EncodeArrayToJPG(pixels, GraphicsFormat.R8G8B8A8_SRGB, (uint)wide, (uint)high, 0, quality);
                if (file.Length <= PhoneLink.MostPhoto)
                    return file;
            }
            return null;
        }

        private void DeletePhoto()
        {
            if (photos.Count == 0 || fromPC)
                return;
            if (deleteUntil <= 0f)
            {
                deleteUntil = Time.unscaledTime + 3f;
                ToyPlayer.StyleText(photoLabel, "Press Delete again to delete it");
                return;
            }
            try { File.Delete(photos[photoIndex]); }
            catch (Exception exception)
            {
                ToyPlayer.Error($"Could not delete the photo: {exception.Message}");
                return;
            }
            photos.RemoveAt(photoIndex);
            ShowPhoto(photoIndex);
        }

        #endregion

        private void ShowMusic()
        {
            musicOpen = true;
            bool known = ToyPlayer.Song(out string title, out string by, out float at, out float length, out bool paused, out Texture picture);
            string now = known ? $"{title}\n{by}\n{paused}" : "none";
            cover.enabled = known && picture != null;
            cover.texture = picture;
            progress.sizeDelta = new Vector2(length > 0f ? 360f * Mathf.Clamp01(at / length) : 0f, 10f);
            if (known)
                songTime.SetText("{0}:{1:00} / {2}:{3:00}", (int)(at / 60f), (int)(at % 60f), (int)(length / 60f), (int)(length % 60f));
            if (now == shownSong)
                return;
            shownSong = now;
            ToyPlayer.StyleText(song, known ? $"<noparse>{title}</noparse>" : "Music");
            ToyPlayer.StyleText(artist, known ? $"<noparse>{by}</noparse>" : "Turn on Media Integration once to see the song");
            ToyPlayer.StyleText(playLabel, known ? paused ? "Play" : "Pause" : "Play / Pause");
            if (!known)
                ToyPlayer.StyleText(songTime, "");
        }
    }
}
