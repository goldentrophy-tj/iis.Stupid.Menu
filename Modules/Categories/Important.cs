/*
 * ii's Stupid Menu  Modules/Categories/Important.cs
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

using iiMenu.Modules.Classes.Cameras;
using iiMenu.Modules.Classes.Lighting;
using iiMenu.Modules.Classes.Movement;
using iiMenu.Modules.Classes.Textures;
using GorillaExtensions;
using HarmonyLib;
using Photon.Pun;
using iiMenu.Backend;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Audio;
using iiMenu.Libraries.Controls;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.DiscordRPC;
using iiMenu.Libraries.DiscordRPC.Entities;
using iiMenu.Libraries.Interface;
using iiMenu.Libraries.Networking;
using iiMenu.Modules.Classes;
using iiMenu.Patches.Events;
using iiMenu.Patches.Terms;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit;
using Valve.Newtonsoft.Json;
using iiMenu.Libraries.QuickSongWS;
using static iiMenu.Extensions.Strings;
using static iiMenu.Extensions.GameObj;
using static iiMenu.Frontend.Core;
using static iiMenu.Frontend.Resources.Fonts;
using static iiMenu.Frontend.Settings;
using static iiMenu.Libraries.Controls.Controllers;
using ExtGradient = iiMenu.Frontend.Colors.ExtGradient;
using CanvasScaler = UnityEngine.UI.CanvasScaler;
using Graphic = UnityEngine.UI.Graphic;
using Image = UnityEngine.UI.Image;
using Object = UnityEngine.Object;
using ObjectColors = iiMenu.Frontend.Colors.ObjectColors;
using RawImage = UnityEngine.UI.RawImage;
using TextMeshPro = TMPro.TextMeshPro;

namespace iiMenu.Modules.Categories
{
    public static class Important
    {
        #region Types
        public class CustomRoomConfig
        {
            public string name;
            public bool isPublic;
            public byte size;
        }

        internal enum VirtualKeyCodes : uint
        {
            NEXT_TRACK = 0xB0,
            PREVIOUS_TRACK = 0xB1,
            PLAY_PAUSE = 0xB3,
        }
        #endregion

        #region Settings
        public static string oldId = "";

        public static Coroutine queueCoroutine;
        public static int reconnectDelay = 1;

        private static DiscordRpcClient discord;
        private static DateTime? startTime;
        private static DateTime? endTime;
        private static float updateTime;

        private static float updateDataDelay;
        private static float inputDelay;

        private static GameObject mediaIcon;
        private static Material mediaIconMaterial;

        private static TextMeshPro mediaText;
        private static (string, string, bool, float, float) mediaShown;

        private static TMP_SpriteAsset _mediaSpriteSheet;

        // The sheet packs the image once, so it is only built after the image has downloaded.
        private static bool MediaSpriteImagesReady()
        {
            const string file = "Images/Mods/Important/pause.png";
            Libraries.Core.Assets.LoadServerTexture(file);
            return Libraries.Core.Assets.IsTextureReady(Libraries.Core.Assets.ServerUrl(file));
        }
        public static TMP_SpriteAsset MediaSpriteSheet
        {
            get
            {
                if (_mediaSpriteSheet == null && MediaSpriteImagesReady())
                {
                    _mediaSpriteSheet = ScriptableObject.CreateInstance<TMP_SpriteAsset>();
                    _mediaSpriteSheet.name = "iiMenu_SpriteSheet";

                    var textureList = new List<Texture2D>();
                    var spriteDataList = new List<(string name, int index)>();

                    void AddSprite(string name, Texture2D tex)
                    {
                        spriteDataList.Add((name, textureList.Count));
                        textureList.Add(tex);
                    }

                    AddSprite("Pause", Libraries.Core.Assets.LoadServerTexture("Images/Mods/Important/pause.png"));

                    int maxSize = 512;
                    Texture2D spriteSheet = new Texture2D(maxSize, maxSize);
                    Rect[] rects = spriteSheet.PackTextures(textureList.ToArray(), 2, maxSize);

                    _mediaSpriteSheet.spriteSheet = spriteSheet;
                    _mediaSpriteSheet.material = new Material(GameObj.FindShader("TextMeshPro/Sprite"))
                    {
                        mainTexture = spriteSheet
                    };

                    _mediaSpriteSheet.spriteInfoList = new List<TMP_Sprite>();
                    Traverse.Create(_mediaSpriteSheet).Field("m_Version").SetValue("1.1.0");

                    _mediaSpriteSheet.spriteGlyphTable.Clear();
                    for (int i = 0; i < spriteDataList.Count; i++)
                    {
                        var rect = rects[i];

                        var glyph = new TMP_SpriteGlyph
                        {
                            index = (uint)i,
                            metrics = new GlyphMetrics(
                                width: rect.width * spriteSheet.width,
                                height: rect.height * spriteSheet.height,
                                bearingX: -(rect.width * spriteSheet.width) / 2f,
                                bearingY: rect.height * spriteSheet.height * 0.8f,
                                advance: rect.width * spriteSheet.width
                            ),
                            glyphRect = new GlyphRect(
                                x: (int)(rect.x * spriteSheet.width),
                                y: (int)(rect.y * spriteSheet.height),
                                width: (int)(rect.width * spriteSheet.width),
                                height: (int)(rect.height * spriteSheet.height)
                            ),
                            scale = 1f,
                            atlasIndex = 0
                        };
                        _mediaSpriteSheet.spriteGlyphTable.Add(glyph);
                    }

                    _mediaSpriteSheet.spriteCharacterTable.Clear();
                    for (int i = 0; i < spriteDataList.Count; i++)
                    {
                        var (name, _) = spriteDataList[i];

                        var character = new TMP_SpriteCharacter(0xFFFE, _mediaSpriteSheet.spriteGlyphTable[i])
                        {
                            name = name,
                            scale = 1f,
                            glyphIndex = (uint)i
                        };
                        _mediaSpriteSheet.spriteCharacterTable.Add(character);
                    }

                    _mediaSpriteSheet.UpdateLookupTables();
                }
                return _mediaSpriteSheet;
            }
        }

#pragma warning disable CS0618 // Type or member is obsolete
        private static bool wasenabled = true;
        private static CinemachineVirtualCamera screenCamera;
        private static Camera screenCameraOwner;

        private static CinemachineVirtualCamera ScreenCamera()
        {
            if (!ReferenceEquals(screenCameraOwner, TPC) || screenCamera == null)
            {
                screenCamera = TPC.transform.Find("CM vcam1").GetComponent<CinemachineVirtualCamera>();
                screenCameraOwner = TPC;
            }

            return screenCamera;
        }

        public static float zoomFOV = 35f;
        public static bool disableCameraZoom;
        public static bool removeCameraRoll;
        public static float cameraFOV = 90f;
        private static bool CameraZooming => !disableCameraZoom && UnityEngine.InputSystem.Keyboard.current?.cKey.isPressed == true;
        public static float FirstPersonFOV => CameraZooming ? zoomFOV : cameraFOV;
        public static float CameraModFOV => cameraConfig?.fov ?? 90f;
        public static int cameraSmoothing = 6;
        public static readonly float[] CameraSmoothingSteps = { 1f, 0.5f, 0.3f, 0.2f, 0.15f, 0.1f, 0.075f, 0.05f, 0.035f, 0.02f, 0.01f };

        private static bool reportMenuToggle;

        private static bool acceptedTOS;

        public static GameObject physicalQuitBox;

        private static float lastTime;

        private static Vector3? oldLocalPosition;

        public static bool lastTagLag;

        public static bool lastSteam;
        #endregion

        #region Methods
        public async static void CheckNewAcc()
        {
            await Task.Delay(10000);

            if (PhotonNetwork.LocalPlayer.UserId != oldId)
                playTime = 0f;
        }

        public static void RestartGame()
        {
            Preferences.Save();
            string logoLines = PluginInfo.Logo.Split(@"
")
                .Aggregate("", (current, line) => current + (Environment.NewLine + "echo      " + line));

            string restartScript = @"@echo off
title ii's Stupid Menu^^2 - Restarting Gorilla Tag
color 5

cls
echo." + logoLines + @"
echo.

echo Your game is restarting, please wait...
echo.

:WAIT_LOOP
tasklist /FI ""IMAGENAME eq Gorilla Tag.exe"" | find /I ""Gorilla Tag.exe"" >nul
if %ERRORLEVEL%==0 (
    timeout /t 1 >nul
    goto WAIT_LOOP
)

start steam://run/1533390
exit";

            string fileName = $"{PluginInfo.BaseDirectory}/RestartScript.bat";

            File.WriteAllText(fileName, restartScript);

            string filePath = Files.GetGamePath() + "/" + fileName;
            Files.Start(filePath);
            Application.Quit();
        }

        public static void OpenGorillaTagFolder()
        {
            string filePath = Assembly.GetExecutingAssembly().Location.Split("BepInEx\\")[0];
            Files.Start(filePath);
        }
        public static void DiscordRPC()
        {
            if (discord == null)
            {
                discord = new DiscordRpcClient("1436519874368114850")
                {
                    Logger = new Libraries.DiscordRPC.Logging.DiscordLogManager()
                };

                discord.Initialize();
            }

            if (Networking.InRoom)
            {
                endTime = null;

                if (startTime == null)
                    startTime = DateTime.UtcNow;
            }
            else
            {
                startTime = null;

                if (endTime == null)
                    endTime = DateTime.UtcNow;
            }

            if (Time.time > updateTime)
            {
                updateTime = Time.time + 1f;
                bool inRoom = Networking.InRoom;
                string roomName = inRoom ? Libraries.Networking.Rooms.DisplayRoomName(ManagerRegistry.NetworkSystem.RoomName) : "-";

                discord.SetPresence(new RichPresence
                {
                    Details = inRoom ? $"Playing {ManagerRegistry.GorillaGameManager.GameType().ToString().ToLower()}" : "Playing alone",
                    State = inRoom ? $"Room: {roomName} ({PhotonNetwork.PlayerList.Length}/{PhotonNetwork.CurrentRoom.MaxPlayers})" : "Not in a room",
                    Assets = new Libraries.DiscordRPC.Entities.Assets
                    {
                        LargeImageKey = "cone",
                        LargeImageText = "ii's Stupid Menu",
                        SmallImageKey = inRoom ? "online" : "offline",
                        SmallImageText = inRoom ? "Online" : "Offline"
                    },
                    Timestamps = inRoom ? new Timestamps
                    {
                        Start = startTime ?? endTime ?? DateTime.UtcNow
                    } : null,
                    Buttons = new[]
                    {
                        new Button
                        {
                            Label = "Discord Server",
                            Url = PluginInfo.DiscordInvite
                        },
                        new Button
                        {
                            Label = "Download",
                            Url = PluginInfo.GitMaster + "/"
                        }
                    }
                });
            }
        }

        public static void DisableDiscordRPC()
        {
            if (discord != null)
            {
                discord.ClearPresence();
                discord.Dispose();
                discord = null;
            }
        }
        [DllImport("user32.dll", CharSet = CharSet.Auto, CallingConvention = CallingConvention.StdCall)]
        internal static extern void keybd_event(uint bVk, uint bScan, uint dwFlags, uint dwExtraInfo);
        internal static void SendKey(VirtualKeyCodes virtualKeyCode) => keybd_event((uint)virtualKeyCode, 0, 0, 0);

        public static void RedeemAllShinyRocks() =>
            Coroutines.instance.StartCoroutine(RedeemShinyRocks());

        public static void PreviousTrack()
        {
            Coroutines.instance.StartCoroutine(QuickSong.UpdateDataCoroutine(0.1f));
            QuickSong.ElapsedTime = 0f;
            SendKey(VirtualKeyCodes.PREVIOUS_TRACK);
        }

        public static void PauseTrack()
        {
            QuickSong.Paused = !QuickSong.Paused;
            SendKey(VirtualKeyCodes.PLAY_PAUSE);
        }

        public static void SkipTrack()
        {
            Coroutines.instance.StartCoroutine(QuickSong.UpdateDataCoroutine(0.1f));
            QuickSong.ElapsedTime = 0f;
            SendKey(VirtualKeyCodes.NEXT_TRACK);
        }

        public static void MediaIntegration()
        {
            if (QuickSong.Installed)
            {
                if (!QuickSong.Running)
                {
                    QuickSong.StartServer();
                    updateDataDelay = Time.time + 1f;
                }

                if (mediaIcon == null)
                {
                    mediaIcon = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Object.Destroy(mediaIcon.GetComponent<Collider>());

                    if (mediaIconMaterial == null)
                        mediaIconMaterial = new Material(Libraries.Core.Assets.LoadAsset<Shader>("Chams"));

                    mediaIcon.GetComponent<Renderer>().sharedMaterial = mediaIconMaterial;
                }

                mediaIcon.transform.localScale = new Vector3(0.25f, 0.25f, 0.01f) * References.LocalRig.scaleFactor;
                mediaIcon.transform.position = References.HeadCollider.transform.TransformPoint(new Vector3(-0.5f, 0.2f, 1f));
                mediaIcon.transform.LookAt(References.HeadCollider.transform.position);

                if (mediaText == null)
                {
                    GameObject textHolder = new GameObject("iiMenu_MediaText");

                    TextMeshPro text = textHolder.GetOrAddComponent<TextMeshPro>();
                    text.color = Color.white;
                    text.fontSize = 0.75f;
                    text.fontStyle = activeFontStyle;
                    text.font = activeFont;
                    text.alignment = TextAlignmentOptions.Left;
                    text.spriteAsset = MediaSpriteSheet;
                    text.margin = new Vector4(0.5f, 0, 0, 0);

                    if (text != null && text.fontMaterial != null)
                    {
                        text.fontMaterial.shader = Extensions.TextMeshPro.TmpShader;
                        OwnedAssets.Track(textHolder, text.fontMaterial);
                    }

                    mediaText = text;
                }

                mediaText.transform.localScale = Vector3.one * References.LocalRig.scaleFactor;
                mediaText.transform.position = References.HeadCollider.transform.TransformPoint(new Vector3(-0.35f, 0.2f, 1f));
                mediaText.transform.LookAt(References.MainCamera.transform.position);
                mediaText.transform.Rotate(0f, 180f, 0f);
                mediaText.transform.position += mediaText.transform.right * mediaText.bounds.size.x;

                FollowMenuSettings(mediaText);

                float clampedElapsed = Mathf.Clamp(QuickSong.ElapsedTime, QuickSong.StartTime, QuickSong.EndTime);
                var shown = (QuickSong.Artist, QuickSong.Title, QuickSong.Paused, Mathf.Floor(clampedElapsed), QuickSong.EndTime);
                if (string.IsNullOrEmpty(mediaText.text) || !shown.Equals(mediaShown))
                {
                    mediaShown = shown;
                    mediaText.text =
                    $@"{QuickSong.Artist} - {QuickSong.Title}
{(QuickSong.Paused ? "  <sprite name=\"Pause\"> " : "")}{Mathf.Floor(clampedElapsed / 60)}:{Mathf.Floor(clampedElapsed % 60):00} - {Mathf.Floor(QuickSong.EndTime / 60)}:{Mathf.Floor(QuickSong.EndTime % 60):00}";
                }

                if (Time.time > updateDataDelay)
                {
                    updateDataDelay = Time.time + 5f;
                    Coroutines.instance.StartCoroutine(QuickSong.UpdateDataCoroutine());
                }

                if (!QuickSong.Paused)
                    QuickSong.ElapsedTime += Time.deltaTime;

                if (Time.time > inputDelay)
                {
                    if (Mathf.Abs(leftJoystick.x) > 0.5f)
                    {
                        inputDelay = Time.time + 0.5f;
                        Sounds.Play(Sounds.DefaultSounds["Button"]);

                        if (leftJoystick.x > 0f)
                            SkipTrack();
                        else
                            PreviousTrack();
                    }

                    if (leftJoystickClick)
                    {
                        inputDelay = Time.time + 0.5f;
                        Sounds.Play(Sounds.DefaultSounds["Button"]);

                        PauseTrack();
                    }
                }

                Texture2D targetIcon = QuickSong.Icon == null || !QuickSong.ValidData ? null : QuickSong.Icon;

                if (mediaIconMaterial.GetTexture("_MainTex") != targetIcon)
                    mediaIconMaterial.SetTexture("_MainTex", targetIcon);
            }
        }

        public static void DisableMediaIntegration()
        {
            QuickSong.StopServer();

            if (mediaIcon != null)
                Object.Destroy(mediaIcon);

            if (mediaText != null)
                Object.Destroy(mediaText.gameObject);

            mediaIcon = null;
            mediaText = null;
        }

        private class CameraModConfig
        {
            public bool firstPerson;
            public bool follow;
            public bool lockPosition;
            public bool lockRotation;
            public bool lockRoll;
            public bool flipped;
            public bool followHeadRotation = true;
            public int followMode;
            public float[] anchorPosition;
            public float[] anchorRotation;
            public int smoothing = 3;
            public int fov = 90;
            public int clipping = 5;
            public float scale = 1f;
            public float minDistance = 2f;
            public int followSpeed = 1;
            public bool obs;
        }

        private static readonly string[] CameraFollowModes = { "Follow", "Back", "Front", "Orbit", "Body", "Head", "Tripod" };
        private const float CameraPixel = 0.3f / 485f;
        private const float CameraLeft = 201f, CameraRight = 670f;

        private static CameraModConfig cameraConfig;
        private static GameObject cameraDevice;
        private static Camera previewCamera;
        public static Camera HeldCamera => previewCamera;
        internal static int CameraHand => grabbingHand;
        /// <summary>False while the Camera Mod's camera stands somewhere on its own.</summary>
        public static bool CameraFollowsYou => cameraConfig == null || (!cameraConfig.lockPosition && (cameraConfig.firstPerson || grabbingHand >= 0 || (cameraConfig.follow && cameraConfig.followMode != CameraTripod)));
        private static RenderTexture previewTexture;
        private static RectTransform previewScreen;
        private static int previewSeen;
        private static readonly Plane[] previewPlanes = new Plane[6];
        private static RectTransform cameraCone;
        private static string cameraSignature;
        private static float cameraSignatureCheck;
        private static bool cameraSettingsPage;
        private static float cameraPressDelay;
        private static bool cameraResetHeld;
        private static float cameraNearClip;
        private static Vector3 cameraPosition;
        private static Quaternion cameraRotation;
        private static Vector3 cameraVelocity;
        private static int grabbingHand = -1;
        private static Vector3 grabPosition;
        private static Quaternion grabRotation;
        private static readonly bool[] gripHeld = new bool[2];
        private static readonly bool[] fingerInside = new bool[2];
        private static readonly Vector3[] fingerLast = new Vector3[2];
        private static readonly float[] handTouched = new float[2];
        private static readonly List<(Rect area, Action press)> cameraButtons = new List<(Rect, Action)>();
        private static readonly List<Graphic> cameraTinted = new List<Graphic>();

        private static string CameraConfigPath => $"{PluginInfo.BaseDirectory}/CameraMod.json";

        public static void EnableCameraMod()
        {
            if (Manager.GetIndex("First Person Camera")?.enabled == true)
                Manager.Toggle("First Person Camera");
            if (Manager.GetIndex("Casting Mod")?.enabled == true)
                Manager.Toggle("Casting Mod");

            cameraConfig = null;
            try
            {
                if (File.Exists(CameraConfigPath))
                    cameraConfig = JsonConvert.DeserializeObject<CameraModConfig>(File.ReadAllText(CameraConfigPath));
            }
            catch (Exception exc) { Logs.LogError($"Could not read camera config: {exc.Message}"); }

            cameraConfig ??= new CameraModConfig();
            cameraConfig.smoothing = Mathf.Clamp(cameraConfig.smoothing, 0, 9);
            cameraConfig.followMode = Mathf.Clamp(cameraConfig.followMode, 0, CameraFollowModes.Length - 1);
            cameraSettingsPage = false;
            obsStreamConfirm = 0f;
            ObsRemote.ShowMeters(cameraConfig.obs);
            if (cameraConfig.obs)
                ObsRemote.Start();
        }

        private static void SaveCameraConfig()
        {
            if (Casting.Active)
            {
                Casting.Save();
                return;
            }

            try { File.WriteAllText(CameraConfigPath, JsonConvert.SerializeObject(cameraConfig, Formatting.Indented)); }
            catch (Exception exc) { Logs.LogError($"Could not save camera config: {exc.Message}"); }
        }

        public static void DisableCameraMod()
        {
            if (cameraDevice != null)
                Object.Destroy(cameraDevice);
            if (previewCamera != null)
                Object.Destroy(previewCamera.gameObject);
            if (previewTexture != null)
                Object.Destroy(previewTexture);

            RenderPipelineManager.beginCameraRendering -= WatchPreview;
            ObsRemote.Stop();
            CameraPhotos.Cancel();
            CameraFrame.Clear();
            cameraDevice = null;
            previewCamera = null;
            previewTexture = null;
            cameraConfig = null;
            grabbingHand = -1;

            if (TPC != null && cameraNearClip > 0f)
            {
                TPC.nearClipPlane = cameraNearClip;
                cameraNearClip = 0f;
                DisableFPC();
            }
        }

        public static void CameraModUpdate()
        {
            if (TPC == null || cameraConfig == null)
                return;

            if (cameraNearClip <= 0f)
            {
                cameraNearClip = TPC.nearClipPlane;
                wasenabled = TPC.transform.Find("CM vcam1").GetComponent<CinemachineVirtualCamera>().enabled;
                cameraPosition = TPC.transform.position;
                cameraRotation = TPC.transform.rotation;
            }

            Transform head = References.HeadCollider.transform;
            float playerScale = References.Player.scale;

            if (cameraDevice == null)
            {
                RenderPipelineManager.beginCameraRendering -= WatchPreview;
                RenderPipelineManager.beginCameraRendering += WatchPreview;
                previewCamera = new GameObject("iiMenu_CameraPreview").AddComponent<Camera>();
                cameraDevice = new GameObject("iiMenu_CameraMod");
                PlaceCameraDevice(head, playerScale);
                BuildCameraDevice();
            }
            else if (Time.time > cameraSignatureCheck)
            {
                cameraSignatureCheck = Time.time + (cameraConfig.obs ? 0.1f : 0.5f);
                if (CameraMenuSignature() != cameraSignature)
                    BuildCameraDevice();
            }

            previewCamera.enabled = Time.frameCount - previewSeen <= 1;
            cameraDevice.transform.localScale = Vector3.one * (cameraConfig.scale * 1.5f * playerScale);

            bool reset = leftPrimary && leftSecondary && rightJoystick.y < -0.8f;
            if (reset && !cameraResetHeld)
                PlaceCameraDevice(head, playerScale);
            cameraResetHeld = reset;

            UpdateCameraGrab();
            UpdateCameraPress();

            MoveCameraMod(head, playerScale);

            Color textColor = textColors[1].GetCurrentColor();
            foreach (Graphic graphic in cameraTinted)
                if (graphic != null)
                    graphic.color = textColor;

            UpdateObsPanel();
            UpdateCountdown();

            if (cameraCone != null)
                cameraCone.localRotation = Quaternion.Euler(0f, 0f, rockWatermark ? Mathf.Sin(Time.time * 2f) * 10f : 0f);
        }

        // The preview draws the whole map again, so it only runs while its screen is in view of another camera
        private static void WatchPreview(ScriptableRenderContext context, Camera camera)
        {
            if (previewScreen == null || cameraDevice == null || previewSeen == Time.frameCount || camera == previewCamera || camera == minimapCamera)
                return;

            float size = cameraDevice.transform.localScale.x;
            Vector3 way = previewScreen.position - camera.transform.position;
            bool seen;
            if (camera.stereoEnabled)
                seen = way.magnitude < size || Vector3.Angle(camera.transform.forward, way) < 80f;
            else
            {
                GeometryUtility.CalculateFrustumPlanes(camera, previewPlanes);
                seen = GeometryUtility.TestPlanesAABB(previewPlanes, new Bounds(previewScreen.position, Vector3.one * size));
            }

            if (seen)
                previewSeen = Time.frameCount;
        }

        private static void PlaceCameraDevice(Transform head, float playerScale)
        {
            Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
            cameraDevice.transform.SetPositionAndRotation(head.position + forward * (0.5f * playerScale), Quaternion.LookRotation(forward));
            if (cameraConfig != null)
                cameraConfig.anchorPosition = null;
            grabbingHand = -1;
        }

        private static void MoveCameraMod(Transform head, float playerScale)
        {
            Transform device = cameraDevice.transform;
            bool following = cameraConfig.follow;
            bool driftFollow = following && cameraConfig.followMode == 0;
            bool anchored = following && (cameraConfig.followMode == 4 || cameraConfig.followMode == 5);
            bool tripod = following && cameraConfig.followMode == CameraTripod;
            Vector3 watched = tripod ? Casting.HeadOf(Casting.Target) : head.position;

            if (anchored)
                AnchorCameraDevice(cameraConfig.followMode == 4 ? References.BodyCollider.transform : head, playerScale);

            if (driftFollow && grabbingHand < 0 && Vector3.Distance(device.position, head.position) > cameraConfig.minDistance * playerScale)
            {
                if (!cameraConfig.lockPosition)
                    device.position = Vector3.Lerp(device.position, head.position, cameraConfig.followSpeed * 0.01f);
            }

            if (driftFollow && grabbingHand < 0 && !cameraConfig.lockRotation)
                device.rotation = Quaternion.Slerp(device.rotation, Quaternion.LookRotation(device.position - head.position), 0.1f);

            if (tripod && grabbingHand < 0 && !cameraConfig.lockRotation && (device.position - watched).sqrMagnitude > 0.01f)
                device.rotation = Quaternion.Slerp(device.rotation, Quaternion.LookRotation(device.position - watched), 1f - Mathf.Exp(-6f * Time.unscaledDeltaTime));

            float depth = (0.005f * menuThickness + 0.002f) * device.localScale.x;
            Vector3 targetPosition = device.position + device.forward * (cameraConfig.flipped ? -depth * 2f : depth);
            Quaternion targetRotation = cameraConfig.flipped ? device.rotation * Quaternion.Euler(0f, 180f, 0f) : device.rotation;

            if (driftFollow || (tripod && (watched - targetPosition).sqrMagnitude > 0.01f))
                targetRotation = Quaternion.LookRotation(watched - targetPosition);

            if (cameraConfig.firstPerson)
            {
                targetPosition = head.position;
                targetRotation = head.rotation;
            }
            else if (following && !driftFollow && !anchored && !tripod)
            {
                Transform body = cameraConfig.followHeadRotation ? head : References.BodyCollider.transform;
                Vector3 goal = cameraConfig.followMode switch
                {
                    1 => body.TransformPoint(new Vector3(0.3f, 0.1f, -1.5f)),
                    2 => body.TransformPoint(new Vector3(0.1f, 0.3f, 2.5f)),
                    _ => head.position + new Vector3(Mathf.Cos(Time.time), 0.5f, Mathf.Sin(Time.time)) * playerScale
                };
                targetPosition = Vector3.SmoothDamp(cameraPosition, goal, ref cameraVelocity, 0.1f);
                targetRotation = Quaternion.LookRotation(head.position - targetPosition);
            }

            if (!cameraConfig.lockPosition)
                cameraPosition = targetPosition;
            if (!cameraConfig.lockRotation)
                cameraRotation = Quaternion.Slerp(cameraRotation, targetRotation, CameraSmoothingSteps[cameraConfig.smoothing]);
            if (cameraConfig.lockRoll)
                cameraRotation = Quaternion.Euler(cameraRotation.eulerAngles.x, cameraRotation.eulerAngles.y, 0f);

            float fov = Mathf.Min(cameraConfig.fov, 179);
            float nearClip = cameraConfig.clipping * 0.02f * playerScale;

            previewCamera.transform.SetPositionAndRotation(cameraPosition, cameraRotation);
            previewCamera.fieldOfView = fov;
            previewCamera.nearClipPlane = nearClip;

            if (menu != null && !XRSettings.isDeviceActive)
            {
                CameraFrame.Pause();
                return;
            }

            CameraFrame.Apply();
            ScreenCamera().enabled = false;
            TPC.transform.SetPositionAndRotation(cameraPosition, cameraRotation);
            TPC.fieldOfView = fov;
            TPC.nearClipPlane = nearClip;
        }

        private static void AnchorCameraDevice(Transform anchor, float playerScale)
        {
            Transform device = cameraDevice.transform;
            bool unset = cameraConfig.anchorPosition?.Length != 3 || cameraConfig.anchorRotation?.Length != 4;

            if (unset || grabbingHand >= 0)
            {
                Vector3 offset = Quaternion.Inverse(anchor.rotation) * (device.position - anchor.position) / playerScale;
                Quaternion turn = Quaternion.Inverse(anchor.rotation) * device.rotation;
                cameraConfig.anchorPosition = new[] { offset.x, offset.y, offset.z };
                cameraConfig.anchorRotation = new[] { turn.x, turn.y, turn.z, turn.w };

                if (grabbingHand < 0)
                    SaveCameraConfig();
                return;
            }

            float[] p = cameraConfig.anchorPosition;
            float[] r = cameraConfig.anchorRotation;
            device.SetPositionAndRotation(anchor.position + anchor.rotation * new Vector3(p[0], p[1], p[2]) * playerScale, anchor.rotation * new Quaternion(r[0], r[1], r[2], r[3]));
        }

        private static void UpdateCameraGrab()
        {
            Transform device = cameraDevice.transform;
            for (int i = 0; i < 2; i++)
            {
                Transform hand = i == 0 ? References.LeftHand : References.RightHand;
                bool grip = i == 0
                    ? leftGrab || References.InputPoller.leftControllerGripFloat > 0.5f
                    : rightGrab || References.InputPoller.rightControllerGripFloat > 0.5f;

                if (grip && !gripHeld[i])
                {
                    Vector3 local = device.InverseTransformPoint(hand.position);
                    float x = Mathf.Abs(local.x) / CameraPixel;
                    float y = Mathf.Abs(local.y) / CameraPixel;
                    if (x > 220f && x < 360f && y < 160f && Mathf.Abs(local.z) < 0.08f)
                    {
                        grabbingHand = i;
                        grabPosition = hand.InverseTransformPoint(device.position);
                        grabRotation = Quaternion.Inverse(hand.rotation) * device.rotation;
                        References.Tagger.StartVibration(i == 0, References.Tagger.tagHapticStrength / 2f, 0.05f);
                    }
                }

                gripHeld[i] = grip;

                if (grabbingHand != i)
                    continue;

                if (!grip)
                {
                    grabbingHand = -1;
                    cameraPressDelay = Time.time + 0.3f;
                    SaveCameraConfig();
                }
                else
                    device.SetPositionAndRotation(hand.TransformPoint(grabPosition), hand.rotation * grabRotation);
            }
        }

        // A swing while running is fast, sideways, out of view or right after touching the ground. A press is a slow push from the front while looking at it
        internal static bool MeantPress(int hand, Transform device, Vector3 finger, Vector3 move)
        {
            if (References.Player.IsHandTouching(hand == 0))
                handTouched[hand] = Time.time;
            if (!XRSettings.isDeviceActive)
                return true;

            Transform head = References.HeadCollider.transform;
            float speed = move.magnitude * device.lossyScale.x / References.Player.scale / Mathf.Max(Time.unscaledDeltaTime, 0.001f);
            return Time.time - handTouched[hand] > 0.4f
                && speed < 1.5f
                && move.z > move.magnitude * 0.4f
                && Vector3.Angle(head.forward, finger - head.position) < 45f;
        }

        private static void UpdateCameraPress()
        {
            for (int i = 0; i < 2; i++)
            {
                Transform finger = (i == 0 ? References.Tagger.leftHandTriggerCollider : References.Tagger.rightHandTriggerCollider).transform;
                Vector3 local = cameraDevice.transform.InverseTransformPoint(finger.position);
                bool inside = local.z < 0f && local.z > -0.012f - 0.005f * menuThickness;
                Vector2 point = new Vector2(local.x, local.y) / CameraPixel;

                bool meant = MeantPress(i, cameraDevice.transform, finger.position, local - fingerLast[i]);
                fingerLast[i] = local;

                if (inside && !fingerInside[i] && meant && grabbingHand != i && Time.time > cameraPressDelay)
                {
                    foreach (var (area, press) in cameraButtons)
                    {
                        if (!area.Contains(point))
                            continue;

                        cameraPressDelay = Time.time + 0.2f;
                        Sounds.Play(Sounds.DefaultSounds["Button"]);
                        References.Tagger.StartVibration(i == 0, References.Tagger.tagHapticStrength / 2f, 0.05f);
                        press();
                        SaveCameraConfig();
                        BuildCameraDevice();
                        return;
                    }
                }

                fingerInside[i] = inside;
            }
        }

        private static string CameraMenuSignature() => string.Join("|", MenuLookSignature(), $"{CameraFrame.mode} {CameraPhotos.timer} {GreenScreen.Active}",
            Casting.Active ? $"{AutoDirector.enabled} {CameraPaths.Version} {CameraPaths.Playing} {Casting.config.view} {Casting.config.fov} {Casting.config.smoothing} {Casting.config.nearClip} {Casting.DeviceLocked} {Casting.NameOf(Casting.Target)}" : $"{(cameraSettingsPage ? CameraModStates() + Casting.NameOf(Casting.Target) : null)} {(cameraConfig.obs || ObsRemote.Running ? $"{ObsRemote.Version} {Time.time < obsStreamConfirm}" : null)}");

        private static Vector2 CameraPoint(float x, float y) => new Vector2(x - 435.5f, 252f - y);

        private static void CameraBox(float left, float top, float right, float bottom, float z, float depth, bool on, ExtGradient color = null, float outlineRoom = float.MaxValue)
        {
            Vector2 center = CameraPoint((left + right) / 2f, (top + bottom) / 2f) * CameraPixel;
            ThemedBox(cameraDevice.transform, new Vector3(center.x, center.y, z), new Vector2(right - left, bottom - top) * CameraPixel, depth, on, color, outlineRoom * CameraPixel);
        }

        private static Transform CameraCanvas(float z, float angle)
        {
            GameObject canvas = new GameObject("Canvas", typeof(RectTransform));
            canvas.transform.SetParent(cameraDevice.transform, false);
            canvas.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            RectTransform rect = canvas.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(485f, 320f);
            rect.localPosition = new Vector3(0f, 0f, z);
            rect.localRotation = Quaternion.Euler(0f, angle, 0f);
            rect.localScale = Vector3.one * CameraPixel;
            return rect;
        }

        private static T CameraElement<T>(Transform parent, Vector2 position, Vector2 size) where T : Graphic
        {
            GameObject element = new GameObject(typeof(T).Name, typeof(RectTransform));
            element.transform.SetParent(parent, false);
            T graphic = element.AddComponent<T>();
            graphic.rectTransform.anchoredPosition = position;
            graphic.rectTransform.sizeDelta = size;
            return graphic;
        }

        private static TextMeshProUGUI CameraText(Transform canvas, string text, float x, float y, float width, float size)
        {
            TextMeshProUGUI label = CameraElement<TextMeshProUGUI>(canvas, CameraPoint(x, y), new Vector2(width, size * 1.5f));
            label.SafeSetFont(activeFont);
            label.SafeSetFontStyle(activeFontStyle);
            label.richText = true;
            label.text = Strings.FollowMenuSettings(text);
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.enableAutoSizing = true;
            label.fontSizeMin = 1f;
            label.fontSizeMax = size;
            FollowMenuSettings(label);
            cameraTinted.Add(label);
            return label;
        }

        private static void CameraIcon(Transform canvas, string icon, Vector2 position, float size, Vector2 pivot, out RectTransform rect)
        {
            RawImage image = CameraElement<RawImage>(canvas, position, Vector2.one * size);
            image.texture = iiMenu.Libraries.Core.Assets.LoadIconTexture(icon);
            image.rectTransform.pivot = pivot;
            rect = image.rectTransform;
            cameraTinted.Add(image);
        }

        private static void CameraButton(Transform canvas, float left, float top, float right, float bottom, string text, bool on, float textSize, Action press)
        {
            float t = 0.01f * menuThickness;
            // Buttons sit 3px apart: wider outlines overlap on the same plane and z-fight.
            CameraBox(left, top, right, bottom, -t / 2f, t * 0.6f, on, outlineRoom: 3f);
            if (text != null)
                CameraText(canvas, text, (left + right) / 2f, (top + bottom) / 2f, right - left - 6f, textSize);

            Vector2 min = CameraPoint(left, bottom);
            cameraButtons.Add((new Rect(min.x, min.y, right - left, bottom - top), press));
        }

        private static void CameraStepper(Transform canvas, string name, int column, string value, Action<int> change)
        {
            float left = CameraLeft + column * 120f;
            CameraText(canvas, name + (value == null ? "" : $" {Bracket(iiMenu.Frontend.Keyboard.inputTextColor, value)}"), left + 54.5f, 338f, 109f, 19f);
            CameraButton(canvas, left, 354f, left + 53f, 402f, "-", false, 44f, () => change(-1));
            CameraButton(canvas, left + 56f, 354f, left + 109f, 402f, "+", false, 44f, () => change(1));
        }

        private static void CameraInlineStepper(Transform canvas, string name, float left, float top, string value, Action<int> change)
        {
            CameraButton(canvas, left, top, left + 41f, top + 41f, "-", false, 34f, () => change(-1));
            CameraText(canvas, $"{name} {Bracket(iiMenu.Frontend.Keyboard.inputTextColor, value)}", left + 105f, top + 20.5f, 122f, 22f);
            CameraButton(canvas, left + 169f, top, left + 210f, top + 41f, "+", false, 34f, () => change(1));
        }

        private static readonly (string title, (string label, string module)[] mods)[] CameraModRows =
        {
            ("Time", new[] { ("Dawn", "Morning Time"), ("Day", "Day Time"), ("Noon", "Noon Time"), ("Sunset", "Evening Time"), ("Night", "Night Time") }),
            ("Weather", new[] { ("Rain", "Rainy Weather"), ("Clear", "Clear Weather"), ("Snow", "Enable Snow"), ("Fog", "Enable Fog"), ("No Fog", "Disable Fog") }),
            ("Overlays", new[] { ("Name Tags", "Sakuraa Name Tags"), ("Minimap", "Minimap"), ("Scoreboard", "Casting Scoreboard"), ("Killfeed", "TF2 Killfeed"), ("Speech", "TF2 Speech Bubble") })
        };

        private static readonly string[][] CameraExclusive =
        {
            CameraModRows[0].mods.Select(mod => mod.module).ToArray(),
            new[] { "Rainy Weather", "Clear Weather" },
            new[] { "Enable Fog", "Disable Fog" }
        };

        private static bool ModOn(string module) => Manager.GetIndex(module)?.enabled == true;

        private static string CameraModStates() => string.Concat(CameraModRows.SelectMany(row => row.mods).Select(mod => ModOn(mod.module) ? '1' : '0'));

        private static void PressCameraMod(string module)
        {
            foreach (string other in CameraExclusive.Where(group => group.Contains(module)).SelectMany(group => group))
                if (other != module && ModOn(other))
                    Manager.Toggle(other);

            Manager.Toggle(module);
            if (CameraExclusive[0].Contains(module) && !ModOn(module))
                ManagerRegistry.BetterDayNightManager.currentSetting = TimeSettings.Normal;
        }

        private static void BuildCameraSettings(Transform front)
        {
            CameraModConfig config = cameraConfig;
            CameraButton(front, CameraLeft, 104f, 411f, 145f, $"Follow Mode {Bracket(iiMenu.Frontend.Keyboard.inputTextColor, CameraFollowModes[config.followMode])}", false, 24f, () =>
            {
                config.followMode = (config.followMode + 1) % CameraFollowModes.Length;
                config.anchorPosition = null;
            });
            if (config.followMode == CameraTripod)
                CameraButton(front, 415f, 104f, 625f, 145f, $"Watch {Bracket(iiMenu.Frontend.Keyboard.inputTextColor, PlainText(Casting.NameOf(Casting.Target)))}", false, 24f, () => Casting.Cycle(1));
            else
                CameraButton(front, 415f, 104f, 625f, 145f, $"Head Rotation {Bracket(iiMenu.Frontend.Keyboard.inputTextColor, config.followHeadRotation ? "ON" : "OFF")}", config.followHeadRotation, 24f, () => config.followHeadRotation ^= true);
            CameraInlineStepper(front, "Distance", CameraLeft, 148f, config.minDistance.ToString("0.#"), step => config.minDistance = Mathf.Clamp(config.minDistance + step * 0.5f, 0.5f, 10f));
            CameraInlineStepper(front, "Speed", 415f, 148f, config.followSpeed.ToString(), step => config.followSpeed = Mathf.Clamp(config.followSpeed + step, 1, 10));

            float width = (CameraRight - CameraLeft - 12f) / 5f;
            for (int row = 0; row < CameraModRows.Length; row++)
            {
                float top = 214f + row * 70f;
                CameraText(front, CameraModRows[row].title, 435.5f, top - 11f, 300f, 19f);
                for (int i = 0; i < CameraModRows[row].mods.Length; i++)
                {
                    (string label, string module) = CameraModRows[row].mods[i];
                    Module mod = Manager.GetIndex(module);
#if LEGAL || LEGAL_DEBUG
                    if (mod?.legal != true)
                        continue;
#endif
                    if (mod == null)
                        continue;

                    float left = CameraLeft + i * (width + 3f);
                    CameraButton(front, left, top, left + width, top + 41f, label, mod.enabled, 22f, () => PressCameraMod(module));
                }
            }
        }

        private class ObsMeter
        {
            public ObsRemote.AudioInput input;
            public int channel;
            public RectTransform[] zones;
            public RectTransform peak;
            public float level = MeterBottom, held = MeterBottom, heldUntil;
        }

        private const float MeterBottom = -60f;
        private const float MeterPixels = 306f;
        private const int ObsMaxInputs = 6;
        private static readonly Color ObsRed = new Color32(230, 50, 50, 255);
        private static readonly (float start, float end, Color color)[] MeterZones =
        {
            (MeterBottom, -20f, new Color32(70, 210, 80, 255)),
            (-20f, -9f, new Color32(230, 200, 50, 255)),
            (-9f, 0f, new Color32(230, 50, 50, 255))
        };

        private static readonly List<ObsMeter> obsMeters = new List<ObsMeter>();
        private static TextMeshProUGUI obsStatus;
        private static Image obsDot;
        private static float obsStreamConfirm;
        private static float obsStatusDelay;

        private static float MeterX(float db) => (Mathf.Clamp(db, MeterBottom, 0f) - MeterBottom) / -MeterBottom * MeterPixels;

        private static string ObsStatusText() => ObsRemote.State switch
        {
            ObsRemote.Link.Ready => ObsRemote.MessageShown ? ObsRemote.Message : string.Join("   ", new[]
            {
                ObsRemote.Recording ? $"{(ObsRemote.Paused ? "PAUSED" : "REC")} {ObsRemote.RecordTime:hh\\:mm\\:ss}" : "Not recording",
                ObsRemote.Streaming ? $"LIVE {ObsRemote.StreamTime:hh\\:mm\\:ss}" : null
            }.Where(part => part != null)),
            ObsRemote.Link.ServerOff => "In OBS, open Tools > WebSocket Server Settings and enable it",
            ObsRemote.Link.WrongPassword => "OBS did not accept the password",
            ObsRemote.Link.NoAnswer => "Waiting for OBS to open",
            _ => "Connecting to OBS"
        };

        private static Image MeterBar(Transform canvas, float x, float y, float width, float height, Color color)
        {
            Image bar = CameraElement<Image>(canvas, CameraPoint(x, y), new Vector2(width, height));
            bar.rectTransform.pivot = new Vector2(0f, 0.5f);
            bar.color = color;
            return bar;
        }

        private static void BuildObsPanel(Transform front, float t)
        {
            bool ready = ObsRemote.State == ObsRemote.Link.Ready;
            ObsRemote.AudioInput[] inputs = ObsRemote.Inputs.Take(ObsMaxInputs).ToArray();

            CameraBox(193f, 423f, 678f, ready ? 547f + inputs.Length * 47f : 469f, 0f, t, false, backgroundColor);
            obsStatus = CameraText(front, "", 435.5f, ready ? 486f : 446f, 460f, 20f);
            if (!ready)
                return;

            bool confirm = Time.time < obsStreamConfirm;
            CameraButton(front, 201f, 431f, 316f, 471f, ObsRemote.Recording ? "Stop" : "Record", ObsRemote.Recording, 26f, ObsRemote.ToggleRecord);
            CameraButton(front, 319f, 431f, 434f, 471f, ObsRemote.Paused ? "Resume" : "Pause", ObsRemote.Paused, 26f, ObsRemote.TogglePause);
            CameraButton(front, 437f, 431f, 552f, 471f, "Save Clip", false, 26f, ObsRemote.SaveReplay);
            CameraButton(front, 555f, 431f, 670f, 471f, confirm ? "Sure?" : ObsRemote.Streaming ? "End Live" : "Go Live", ObsRemote.Streaming || confirm, 26f, () =>
            {
                if (Time.time < obsStreamConfirm)
                {
                    obsStreamConfirm = 0f;
                    ObsRemote.ToggleStream();
                }
                else
                    obsStreamConfirm = Time.time + 3f;
            });

            CameraButton(front, 201f, 501f, 241f, 537f, "<", false, 30f, () => ObsRemote.ChangeScene(-1));
            CameraText(front, $"Scene {Bracket(iiMenu.Frontend.Keyboard.inputTextColor, PlainText(ObsRemote.Scene))}", 435.5f, 519f, 370f, 24f);
            CameraButton(front, 630f, 501f, 670f, 537f, ">", false, 30f, () => ObsRemote.ChangeScene(1));

            for (int i = 0; i < inputs.Length; i++)
            {
                ObsRemote.AudioInput input = inputs[i];
                float top = 545f + i * 47f;

                CameraText(front, PlainText(input.name), 201f + MeterPixels / 2f - 40f, top + 10f, MeterPixels - 80f, 19f).alignment = TextAlignmentOptions.Left;
                CameraText(front, input.volume <= ObsRemote.SilentDb ? "-inf dB" : $"{input.volume:0.0} dB", 201f + MeterPixels - 40f, top + 10f, 80f, 17f).alignment = TextAlignmentOptions.Right;

                int channels = Mathf.Clamp(input.peaks.Length, 1, 2);
                float height = channels == 1 ? 16f : 7f;
                for (int channel = 0; channel < channels; channel++)
                {
                    float y = top + (channels == 1 ? 30f : 25.5f + channel * 9f);
                    ObsMeter meter = new ObsMeter { input = input, channel = channel, zones = new RectTransform[MeterZones.Length] };
                    foreach (var (start, end, color) in MeterZones)
                        MeterBar(front, 201f + MeterX(start), y, MeterX(end) - MeterX(start), height, Color.Lerp(Color.black, input.muted ? Color.gray : color, 0.35f));
                    for (int zone = 0; zone < MeterZones.Length; zone++)
                        meter.zones[zone] = MeterBar(front, 201f + MeterX(MeterZones[zone].start), y, 0f, height, input.muted ? Color.gray : MeterZones[zone].color).rectTransform;
                    meter.peak = MeterBar(front, 201f, y, 2f, height, Color.white).rectTransform;
                    obsMeters.Add(meter);
                }

                CameraButton(front, 514f, top, 551f, top + 40f, "-", false, 34f, () => ObsRemote.ChangeVolume(input, -3f));
                CameraButton(front, 554f, top, 591f, top + 40f, "+", false, 34f, () => ObsRemote.ChangeVolume(input, 3f));
                CameraButton(front, 594f, top, 670f, top + 40f, input.muted ? "Muted" : "Mute", input.muted, 24f, () => ObsRemote.ToggleMute(input));
            }
        }

        private static string PlainText(string text) => $"<noparse>{text.Replace("</noparse>", "")}</noparse>";

        private static void UpdateObsPanel()
        {
            if (obsDot != null)
                obsDot.enabled = !ObsRemote.Recording || ObsRemote.Paused || Time.time % 1f < 0.6f;

            if (obsStatus != null && Time.unscaledTime >= obsStatusDelay)
            {
                obsStatusDelay = Time.unscaledTime + 0.1f;
                obsStatus.SafeSetText(Strings.FollowMenuSettings(ObsStatusText()));
            }

            foreach (ObsMeter meter in obsMeters)
            {
                float[] peaks = meter.input.peaks;
                float peak = meter.channel < peaks.Length && peaks[meter.channel] > 0f ? Mathf.Clamp(20f * Mathf.Log10(peaks[meter.channel]), MeterBottom, 0f) : MeterBottom;

                meter.level = Mathf.Max(peak, meter.level - 24f * Time.deltaTime);
                if (meter.level >= meter.held || Time.time > meter.heldUntil)
                {
                    meter.held = meter.level;
                    meter.heldUntil = Time.time + 1.5f;
                }

                for (int zone = 0; zone < MeterZones.Length; zone++)
                    meter.zones[zone].sizeDelta = new Vector2(Mathf.Clamp(MeterX(meter.level), MeterX(MeterZones[zone].start), MeterX(MeterZones[zone].end)) - MeterX(MeterZones[zone].start), meter.zones[zone].sizeDelta.y);
                meter.peak.anchoredPosition = new Vector2(CameraPoint(201f + MeterX(meter.held) - 2f, 0f).x, meter.peak.anchoredPosition.y);
            }
        }

        private static void BuildCameraDevice()
        {
            foreach (Transform child in cameraDevice.transform)
                Object.Destroy(child.gameObject);

            cameraButtons.Clear();
            cameraTinted.Clear();
            obsMeters.Clear();
            obsStatus = null;
            obsStatusDelay = 0f;
            obsDot = null;
            cameraCountdowns.Clear();
            cameraSignature = CameraMenuSignature();
            previewScreen = null;
            previewSeen = Time.frameCount;
            SizePreview();

            float t = 0.01f * menuThickness;
            Transform front = CameraCanvas(-t * 0.8f - 0.0005f, 0f);
            CameraModConfig config = cameraConfig;
            bool casting = Casting.Active;

            CameraBox(193f, 92f, 678f, 412f, 0f, t, false, backgroundColor);
            foreach (float left in new[] { 118f, 689f })
                CameraBox(left, 132f, left + 64f, 370f, 0f, t, false);

            if (casting)
                BuildCastingButtons(front, t);
            else if (cameraSettingsPage)
            {
                BuildCameraSettings(front);
            }
            else
            {
                CameraButton(front, 201f, 101f, 298f, 140f, "1st Person", config.firstPerson, 26f, () =>
                {
                    config.firstPerson ^= true;
                    config.follow = false;
                });
                CameraButton(front, 201f, 143f, 298f, 182f, $"Follow {Bracket(iiMenu.Frontend.Keyboard.inputTextColor, config.follow ? "ON" : "OFF")}", config.follow, 26f, () =>
                {
                    config.follow ^= true;
                    config.firstPerson = false;
                    config.anchorPosition = null;
                });
                CameraButton(front, 201f, 187f, 298f, 226f, "Lock Pos.", config.lockPosition, 26f, () => config.lockPosition ^= true);
                CameraButton(front, 201f, 231f, 298f, 270f, "Lock Rot.", config.lockRotation, 26f, () => config.lockRotation ^= true);
                CameraButton(front, 201f, 275f, 298f, 314f, "Lock Roll", config.lockRoll, 26f, () => config.lockRoll ^= true);

                CameraBox(305f, 103f, CameraRight, 312f, -t / 2f, t * 0.06f, false);
                BuildPreview(t);

                CameraButton(front, 306f, 105f, 346f, 145f, null, false, 0f, () => config.flipped ^= true);
                CameraIcon(front, "camflip", CameraPoint(326f, 125f), 40f, new Vector2(0.5f, 0.5f), out _);

                CameraStepper(front, "Smoothing", 0, config.smoothing == 0 ? "Off" : config.smoothing.ToString(), step => config.smoothing = Mathf.Clamp(config.smoothing + step, 0, 9));
                CameraStepper(front, "FOV", 1, config.fov.ToString(), step => config.fov = Mathf.Clamp(config.fov + step * 10, 30, 180));
                CameraStepper(front, "Clipping", 2, config.clipping.ToString(), step => config.clipping = Mathf.Clamp(config.clipping + step, 1, 10));
                CameraStepper(front, "Scale", 3, config.scale.ToString("0.0"), step => config.scale = Mathf.Clamp(Mathf.Round(config.scale * 10f + step) / 10f, 0.5f, 8f));
            }

            if (!casting)
            {
                CameraButton(front, 629f, 104f, CameraRight, 145f, null, cameraSettingsPage, 0f, () => cameraSettingsPage ^= true);
                CameraIcon(front, "settings", CameraPoint(649.5f, 124.5f), 34f, new Vector2(0.5f, 0.5f), out _);

                float recordTop = cameraSettingsPage ? 148f : 270f;
                CameraButton(front, 629f, recordTop, CameraRight, recordTop + 41f, null, config.obs, 0f, () =>
                {
                    config.obs ^= true;
                    ObsRemote.ShowMeters(config.obs);
                    if (config.obs)
                        ObsRemote.Start();
                });
                obsDot = CameraElement<Image>(front, CameraPoint(649.5f, recordTop + 20.5f), Vector2.one * 24f);
                obsDot.sprite = ProfilePicture.Circle;
                obsDot.color = ObsRed;

                if (config.obs)
                    BuildObsPanel(front, t);
            }

            BuildToolsPanel(front, t, casting);

            Transform back = CameraCanvas(t / 2f + 0.0005f, 180f);
            CameraIcon(back, "icon", new Vector2(0f, -78f), 160f, new Vector2(0.5f, 0f), out cameraCone);

            foreach ((float size, ExtGradient color) in new[] { (22f, buttonColors[0]), (10f, backgroundColor) })
            {
                Image lens = CameraElement<Image>(back, Vector2.zero, Vector2.one * size);
                lens.sprite = ProfilePicture.Circle;
                lens.color = color.GetColor(0);
            }

            foreach (Transform side in new[] { front, back })
            {
                TextMeshProUGUI number = CameraText(side, "", 435.5f, 207.5f, 300f, 150f);
                cameraTinted.Remove(number);
                number.color = Color.white;
                number.enabled = false;
                cameraCountdowns.Add(number);
            }

            previewCamera.CopyFrom(TPC);
            previewCamera.rect = new Rect(0f, 0f, 1f, 1f);
            previewCamera.targetTexture = previewTexture;
            previewCamera.ResetAspect();
            previewCamera.stereoTargetEye = StereoTargetEyeMask.None;
        }

        private const int CameraTripod = 6;
        private static readonly List<TextMeshProUGUI> cameraCountdowns = new List<TextMeshProUGUI>();

        private static void SizePreview()
        {
            int height = 418, width = CameraFrame.mode == 0 ? 726 : Mathf.RoundToInt(height * CameraFrame.Aspect);
            if (previewTexture != null && previewTexture.width == width)
                return;

            if (previewTexture != null)
            {
                previewCamera.targetTexture = null;
                previewTexture.Release();
                Object.Destroy(previewTexture);
            }
            previewTexture = new RenderTexture(width, height, 24);
        }

        private static void BuildPreview(float t)
        {
            float width = CameraFrame.mode == 0 ? 357f : 201f * CameraFrame.Aspect;
            RawImage screen = CameraElement<RawImage>(CameraCanvas(-t * 0.55f, 0f), CameraPoint(487.5f, 207.5f), new Vector2(width, 201f));
            screen.texture = previewTexture;
            previewScreen = screen.rectTransform;
        }

        private static void UpdateCountdown()
        {
            foreach (TextMeshProUGUI number in cameraCountdowns)
            {
                if (number == null) continue;
                bool shown = CameraPhotos.Countdown > 0;
                if (number.enabled != shown) number.enabled = shown;
                if (shown) number.SafeSetText(CameraPhotos.Countdown.ToString());
            }
        }

        /// <summary>The view the computer screen should have now, also while the menu is borrowing the screen's camera.</summary>
        public static void CameraPose(out Vector3 position, out Quaternion rotation, out float fov, out float nearClip)
        {
            position = TPC.transform.position;
            rotation = TPC.transform.rotation;
            fov = TPC.fieldOfView;
            nearClip = TPC.nearClipPlane;

            if (Casting.Placed)
            {
                position = Casting.Position;
                rotation = Casting.Rotation;
                fov = SpeedFov.Widen(Casting.Fov);
                nearClip = Casting.NearClip * References.Player.scale;
            }
            else if (previewCamera != null)
            {
                previewCamera.transform.GetPositionAndRotation(out position, out rotation);
                fov = previewCamera.fieldOfView;
                nearClip = previewCamera.nearClipPlane;
            }
        }

        // The rows above the camera, from the bottom up
        private static void BuildToolsPanel(Transform front, float t, bool casting)
        {
            string tint = iiMenu.Frontend.Keyboard.inputTextColor;
            List<(string text, bool on, Action press)[]> rows = new List<(string, bool, Action)[]>
            {
                new (string, bool, Action)[]
                {
                    ("Photo", false, CameraPhotos.Take),
                    ($"Timer {Bracket(tint, CameraPhotos.TimerNames[CameraPhotos.timer])}", CameraPhotos.timer > 0, () => Manager.GetIndex("Change Photo Timer").cycleValue(true)),
                    ($"Frame {Bracket(tint, CameraFrame.Names[CameraFrame.mode])}", CameraFrame.mode > 0, () => Manager.GetIndex("Change Camera Frame").cycleValue(true)),
                    ("Green Screen", GreenScreen.Active, () => Manager.Toggle("Green Screen"))
                }
            };

            if (casting)
            {
                Casting.View view = Casting.config.view;
                rows.Add(new (string, bool, Action)[]
                {
                    ("Drop", false, CameraPaths.Drop),
                    ("Replace", false, CameraPaths.Replace),
                    ("Delete", false, CameraPaths.Delete),
                    ("<", false, () => CameraPaths.Select(-1)),
                    ($"{CameraPaths.Selected + 1}/{CameraPaths.Points.Count}", false, () => { }),
                    (">", false, () => CameraPaths.Select(1))
                });
                rows.Add(new (string, bool, Action)[]
                {
                    ("Tripod", view == Casting.View.Tripod, () => Casting.Open(Casting.View.Tripod)),
                    ("Drone", view == Casting.View.Drone, () => Casting.Open(Casting.View.Drone)),
                    (CameraPaths.Playing ? "Stop Path" : "Play Path", view == Casting.View.Path, CameraPaths.Toggle),
                    ("Director", AutoDirector.enabled, () => Manager.Toggle("Auto Director"))
                });
            }

            CameraBox(193f, 73f - rows.Count * 43f, 678f, 81f, 0f, t, false, backgroundColor);
            for (int row = 0; row < rows.Count; row++)
            {
                float top = 34f - row * 43f, width = (CameraRight - CameraLeft - 3f * (rows[row].Length - 1)) / rows[row].Length;
                for (int i = 0; i < rows[row].Length; i++)
                {
                    (string text, bool on, Action press) = rows[row][i];
                    float left = CameraLeft + i * (width + 3f);
                    CameraButton(front, left, top, left + width, top + 40f, text, on, 24f, press);
                }
            }
        }

        public static bool minimapOnLeft, minimapPerspective;
        public static float minimapSize = 200f, minimapRange = 10f, minimapHeight = 10f;

        private static GameObject minimapCanvas;
        private static Image minimapFrame;
        private static Camera minimapCamera;
        private static RenderTexture minimapTexture;
        private static float minimapDelay;

        // How far down the top right corner of the screen is taken up
        public static float MinimapSpace => minimapCanvas != null && !minimapOnLeft ? minimapSize + 28f : 0f;

        public static void Minimap()
        {
            if (TPC == null)
                return;

            if (minimapCanvas == null)
                BuildMinimap();

            RectTransform frame = minimapFrame.rectTransform;
            float side = minimapOnLeft ? 0f : 1f;
            frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(side, 1f);
            frame.anchoredPosition = new Vector2(minimapOnLeft ? 20f : -20f, -20f);
            frame.sizeDelta = Vector2.one * minimapSize;
            minimapFrame.color = backgroundColor.GetCurrentColor();

            if (Time.unscaledTime < minimapDelay)
                return;
            minimapDelay = Time.unscaledTime + 1f / 20f;

            minimapCamera.orthographic = !minimapPerspective;
            minimapCamera.orthographicSize = minimapRange;
            minimapCamera.cullingMask = TPC.cullingMask & ~(1 << 19);
            minimapCamera.transform.SetPositionAndRotation(References.HeadCollider.transform.position + Vector3.up * minimapHeight, Quaternion.Euler(90f, 0f, 0f));
            minimapCamera.Render();
        }

        private static void BuildMinimap()
        {
            minimapTexture = new RenderTexture(512, 512, 24);

            minimapCamera = new GameObject("iiMenu_MinimapCamera").AddComponent<Camera>();
            minimapCamera.enabled = false;
            LightingPass.plainCameras.Add(minimapCamera);
            minimapCamera.fieldOfView = 60f;
            minimapCamera.nearClipPlane = 0.1f;
            minimapCamera.farClipPlane = 150f;
            minimapCamera.clearFlags = CameraClearFlags.SolidColor;
            minimapCamera.backgroundColor = Color.black;
            minimapCamera.stereoTargetEye = StereoTargetEyeMask.None;
            minimapCamera.targetTexture = minimapTexture;
            UniversalAdditionalCameraData data = minimapCamera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            data.allowXRRendering = false;

            minimapCanvas = DesktopCanvas("iiMenu_Minimap");
            minimapFrame = CameraElement<Image>(minimapCanvas.transform, Vector2.zero, Vector2.zero);
            RawImage picture = CameraElement<RawImage>(minimapFrame.transform, Vector2.zero, Vector2.one * -6f);
            picture.rectTransform.anchorMin = Vector2.zero;
            picture.rectTransform.anchorMax = Vector2.one;
            picture.texture = minimapTexture;
            minimapFrame.raycastTarget = picture.raycastTarget = false;
        }

        // Drawn on the computer screen only, never in the headset
        public static GameObject DesktopCanvas(string name)
        {
            GameObject holder = new GameObject(name);
            Canvas canvas = holder.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = -1;
            CanvasScaler scaler = holder.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            LightingOverlay.Track(holder);
            return holder;
        }

        public static void DisableMinimap()
        {
            if (minimapCanvas != null)
                Object.Destroy(minimapCanvas);
            if (minimapCamera != null)
            {
                LightingPass.plainCameras.Remove(minimapCamera);
                Object.Destroy(minimapCamera.gameObject);
            }
            if (minimapTexture != null)
                Object.Destroy(minimapTexture);

            minimapCanvas = null;
            minimapCamera = null;
            minimapTexture = null;
        }

        private static CastingUI castingUI;
        private static Transform castingModel;
        private static bool castingDeviceOpen;
        private static bool castingButtonHeld;

        public static void EnableCastingMod()
        {
            foreach (string other in new[] { "Camera Mod", "First Person Camera" })
                if (Manager.GetIndex(other)?.enabled == true)
                    Manager.Toggle(other);

            castingDeviceOpen = false;
            Casting.Enable();
        }

        public static void DisableCastingMod()
        {
            if (castingUI != null)
            {
                castingUI.SavePositions();
                castingUI.gameObject.SetActive(false);
                Object.Destroy(castingUI.gameObject);
            }
            if (castingModel != null)
                Object.Destroy(castingModel.gameObject);

            castingUI = null;
            castingModel = null;

            Casting.Disable();
            DisableCameraMod();
        }

        public static void CastingModUpdate()
        {
            if (TPC == null || !Casting.Active || References.LocalRig == null)
                return;

            if (cameraNearClip <= 0f)
            {
                cameraNearClip = TPC.nearClipPlane;
                wasenabled = TPC.transform.Find("CM vcam1").GetComponent<CinemachineVirtualCamera>().enabled;
            }

            UpdateCastingDevice();
            Casting.Update();

            if (castingUI == null)
                castingUI = new GameObject("iiMenu_CastingUI").AddComponent<CastingUI>();

            float nearClip = Casting.NearClip * References.Player.scale;
            if (previewCamera != null)
            {
                previewCamera.transform.SetPositionAndRotation(Casting.Position, Casting.Rotation);
                previewCamera.fieldOfView = Casting.Fov;
                previewCamera.nearClipPlane = nearClip;
            }

            UpdateCastingModel();
            UpdateCountdown();

            if (menu != null && !XRSettings.isDeviceActive)
            {
                CameraFrame.Pause();
                return;
            }

            CameraFrame.Apply();
            ScreenCamera().enabled = false;
            TPC.transform.SetPositionAndRotation(Casting.Position, Casting.Rotation);
            TPC.fieldOfView = Casting.Fov;
            TPC.nearClipPlane = nearClip;
        }

        private static void UpdateCastingDevice()
        {
            if (leftPrimary && !castingButtonHeld)
                castingDeviceOpen = !castingDeviceOpen;
            castingButtonHeld = leftPrimary;

            if (!castingDeviceOpen || !XRSettings.isDeviceActive)
            {
                if (cameraDevice != null)
                {
                    Object.Destroy(cameraDevice);
                    Object.Destroy(previewCamera.gameObject);
                    Object.Destroy(previewTexture);
                    cameraDevice = null;
                    previewCamera = null;
                    previewTexture = null;
                    grabbingHand = -1;
                }
                Casting.Device = null;
                Casting.DeviceHeld = false;
                return;
            }

            float playerScale = References.Player.scale;
            if (cameraDevice == null)
            {
                previewCamera = new GameObject("iiMenu_CameraPreview").AddComponent<Camera>();
                cameraDevice = new GameObject("iiMenu_CameraMod");
                PlaceCameraDevice(References.HeadCollider.transform, playerScale);
                BuildCameraDevice();
            }
            else if (Time.time > cameraSignatureCheck)
            {
                cameraSignatureCheck = Time.time + 0.5f;
                if (CameraMenuSignature() != cameraSignature)
                    BuildCameraDevice();
            }

            cameraDevice.transform.localScale = Vector3.one * (1.5f * playerScale);
            UpdateCameraGrab();
            UpdateCameraPress();

            Casting.Device = cameraDevice.transform;
            Casting.DeviceHeld = grabbingHand >= 0;

            Color textColor = textColors[1].GetCurrentColor();
            foreach (Graphic graphic in cameraTinted)
                if (graphic != null)
                    graphic.color = textColor;
        }

        private static void UpdateCastingModel()
        {
            if (castingModel == null)
            {
                castingModel = new GameObject("iiMenu_CastingCamera").transform;
                foreach ((PrimitiveType shape, Vector3 position, Vector3 size, ExtGradient color) in new[]
                {
                    (PrimitiveType.Cube, new Vector3(0f, 0f, -0.06f), new Vector3(0.1f, 0.08f, 0.14f), backgroundColor),
                    (PrimitiveType.Cylinder, new Vector3(0f, 0f, 0.03f), new Vector3(0.06f, 0.03f, 0.06f), buttonColors[1])
                })
                {
                    GameObject piece = GameObject.CreatePrimitive(shape);
                    Object.Destroy(piece.GetComponent<Collider>());
                    piece.layer = 19;
                    piece.transform.SetParent(castingModel, false);
                    piece.transform.localPosition = position;
                    piece.transform.localScale = size;
                    if (shape == PrimitiveType.Cylinder)
                        piece.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    _ = piece.GetComponent<Renderer>().material;
                    piece.AddComponent<ObjectColors>().colors = color;
                }
                Casting.Model = castingModel.GetComponentsInChildren<Renderer>();
            }

            bool shown = XRSettings.isDeviceActive && !Casting.DeviceHeld && Casting.config.view != Casting.View.FirstPerson && Casting.config.view != Casting.View.Selfie && (Casting.config.view != Casting.View.Tripod || Casting.Device == null);
            if (castingModel.gameObject.activeSelf != shown)
                castingModel.gameObject.SetActive(shown);
            castingModel.SetPositionAndRotation(Casting.Position, Casting.Rotation);
            castingModel.localScale = Vector3.one * References.Player.scale;
        }

        private static void BuildCastingButtons(Transform front, float t)
        {
            Casting.Config config = Casting.config;
            for (int i = 0; i <= (int)Casting.View.FreeCam; i++)
            {
                Casting.View view = (Casting.View)i;
                CameraButton(front, 201f, 101f + i * 43f, 298f, 140f + i * 43f, Casting.ViewNames[i], config.view == view, 24f, () =>
                {
                    config.view = view;
                    Casting.DeviceLocked = false;
                });
            }
            CameraButton(front, 201f, 273f, 298f, 312f, "Hand Cam", Casting.DeviceLocked, 24f, () =>
            {
                Casting.DeviceLocked ^= true;
                if (Casting.DeviceLocked)
                    config.view = Casting.View.FreeCam;
            });

            CameraBox(305f, 103f, CameraRight, 312f, -t / 2f, t * 0.06f, false);
            BuildPreview(t);

            CameraStepper(front, "Smoothing", 0, config.smoothing.ToString(), step => config.smoothing = Mathf.Clamp(config.smoothing + step, 0, Casting.MaxSmoothing));
            CameraStepper(front, "FOV", 1, config.fov.ToString(), step => config.fov = Mathf.Clamp(config.fov + step * 5, Casting.MinFov, Casting.MaxFov));
            CameraStepper(front, "Clip", 2, config.nearClip.ToString(), step => config.nearClip = Mathf.Clamp(config.nearClip + step, Casting.MinNearClip, Casting.MaxNearClip));
            CameraStepper(front, Bracket(iiMenu.Frontend.Keyboard.inputTextColor, Casting.NameOf(Casting.Target)), 3, null, step => Casting.Cycle(step));
        }

        private static Quaternion firstPersonRotation;

        public static void EnableFPC()
        {
            if (Manager.GetIndex("Camera Mod")?.enabled == true)
                Manager.Toggle("Camera Mod");
            if (Manager.GetIndex("Casting Mod")?.enabled == true)
                Manager.Toggle("Casting Mod");

            if (TPC != null)
            {
                wasenabled = TPC.gameObject.transform.Find("CM vcam1").GetComponent<CinemachineVirtualCamera>().enabled;
                firstPersonRotation = TPC.transform.rotation;
            }
        }
        public static void MoveFPC()
        {
            if (TPC != null)
            {
                if (menu != null && !XRSettings.isDeviceActive)
                {
                    CameraFrame.Pause();
                    return;
                }

                CameraFrame.Apply();
                bool zooming = CameraZooming;
                if (zooming)
                {
                    Vector2 scroll = Mouse.current.scroll.ReadValue();
                    zoomFOV += -scroll.y * 5f;
                    zoomFOV = Mathf.Clamp(zoomFOV, 10f, cameraFOV);
                    TPC.fieldOfView = Mathf.Lerp(TPC.fieldOfView, zoomFOV, 0.1f);
                }
                else
                {
                    zoomFOV = 35f;
                    TPC.fieldOfView = Mathf.Lerp(TPC.fieldOfView, cameraFOV, 0.1f);
                }
                ScreenCamera().enabled = false;

                TPC.gameObject.transform.position = zooming ? Vector3.Lerp(TPC.transform.position, References.HeadCollider.transform.position, 0.1f) : References.HeadCollider.transform.position;
                firstPersonRotation = Quaternion.Lerp(firstPersonRotation, References.HeadCollider.transform.rotation, CameraSmoothingSteps[cameraSmoothing]);
                Quaternion rotation = firstPersonRotation;
                if (removeCameraRoll)
                    rotation = Quaternion.Euler(rotation.eulerAngles.x, rotation.eulerAngles.y, 0f);

                TPC.gameObject.transform.rotation = rotation;
            }
        }

        public static void DisableFPC()
        {
            CameraFrame.Clear();
            if (TPC != null)
            {
                TPC.GetComponent<Camera>().fieldOfView = 60f;
                TPC.gameObject.transform.Find("CM vcam1").GetComponent<CinemachineVirtualCamera>().enabled = wasenabled;
            }
        }
#pragma warning restore CS0618 // Type or member is obsolete

        public static void ForceEnableHands(bool enabled = true)
        {
            if (!XRSettings.isDeviceActive)
                return;

            ManagerRegistry.ConnectedControllerHandler.overrideLeftEnable = enabled;
            ManagerRegistry.ConnectedControllerHandler.overrideRightEnable = enabled;
            ManagerRegistry.ConnectedControllerHandler.UpdateControllerStates();
        }
        public static void OculusReportMenu()
        {
            if (leftPrimary && !reportMenuToggle)
            {
                GorillaMetaReport metaReporting = GetObject("Miscellaneous Scripts").transform.Find("MetaReporting").GetComponent<GorillaMetaReport>();
                metaReporting.gameObject.SetActive(true);
                metaReporting.enabled = true;

                metaReporting.StartOverlay();
            }
            reportMenuToggle = leftPrimary;
        }
        public static void AcceptTOS()
        {
            try
            {
                GameObject RoomObject = GetObject("Miscellaneous Scripts/PrivateUIRoom_HandRays");
                if (RoomObject == null)
                    return;

                PrivateUIRoom PrivateUIRoom = acceptedTOS ? null : RoomObject.GetComponent<PrivateUIRoom>();

                if (!acceptedTOS && PrivateUIRoom.inOverlay)
                {
                    HandRayController HandRayController = RoomObject.GetComponent<HandRayController>();
                    HandRayController.DisableHandRays();

                    PrivateUIRoom.StopOverlay();
                    PrivateUIRoom.overlayForcedSources = 0;
                    if (!TermsOfService.enabled)
                    {
                        References.Tagger.tapHapticStrength = 0.5f;
                        GorillaSnapTurn.LoadSettingsFromCache();
                        TermsOfService.enabled = true;
                    }

                    acceptedTOS = true;
                }

                if (RoomObject.activeSelf)
                    RoomObject.SetActive(false);
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }

        public static IEnumerator RedeemShinyRocks()
        {
            Task<GetPlayerData_Data> newSessionDataTask = KIDManager.TryGetPlayerData(true);

            while (!newSessionDataTask.IsCompleted)
                yield return null;
            if (newSessionDataTask.IsFaulted)
                Notifications.SendFormat("red", "ERROR", "Failed to redeem shiny rocks.");

            GetPlayerData_Data newSessionData = newSessionDataTask.Result;
            if (newSessionData.responseType == GetSessionResponseType.NOT_FOUND)
            {
                Task optInTask = KIDManager.Server_OptIn();

                while (!optInTask.IsCompleted)
                    yield return null;
                if (optInTask.IsFaulted)
                    Notifications.SendFormat("red", "ERROR", "Failed to redeem shiny rocks.");

                Notifications.SendFormat("green", "SUCCESS", "Successfully redeemed shiny rocks!");
                ManagerRegistry.CosmeticsController.GetCurrencyBalance();
            }
            else
                Notifications.SendFormat("red", "ERROR", "You have already redeemed the shiny rocks.");
            yield break;
        }

        public static void JoinDiscord() =>
            Files.OpenURL(PluginInfo.DiscordInvite);

        public static void CopyPlayerPosition()
        {
            string text = "Body\n";
            Transform p = References.BodyCollider.transform;
            text += $"new Vector3({p.position.x}f, {p.position.y}f, {p.position.z}f);";
            text += $"new Quaternion({p.rotation.x}f, {p.rotation.y}f, {p.rotation.z}f, {p.rotation.w}f);\n\n";

            text += "Head\n";
            p = References.HeadCollider.transform;
            text += $"new Vector3({p.position.x}f, {p.position.y}f, {p.position.z}f);";
            text += $"new Quaternion({p.rotation.x}f, {p.rotation.y}f, {p.rotation.z}f, {p.rotation.w}f);\n\n";

            text += "Left Hand\n";
            p = References.LocalRig.leftHand.rigTarget.transform;
            text += $"new Vector3({p.position.x}f, {p.position.y}f, {p.position.z}f);";
            text += $"new Quaternion({p.rotation.x}f, {p.rotation.y}f, {p.rotation.z}f, {p.rotation.w}f);\n\n";

            text += "Right Hand\n";
            p = References.LocalRig.rightHand.rigTarget.transform;
            text += $"new Vector3({p.position.x}f, {p.position.y}f, {p.position.z}f);";
            text += $"new Quaternion({p.rotation.x}f, {p.rotation.y}f, {p.rotation.z}f, {p.rotation.w}f);";

            GUIUtility.systemCopyBuffer = text;
        }
        public static void PhysicalQuitbox()
        {
            GameObject quitBox = GetObject("Environment Objects/TriggerZones_Prefab/ZoneTransitions_Prefab/QuitBox");
            physicalQuitBox = GameObject.CreatePrimitive(PrimitiveType.Cube);
            physicalQuitBox.transform.position = quitBox.transform.position;
            physicalQuitBox.transform.rotation = quitBox.transform.rotation;
            physicalQuitBox.transform.localScale = quitBox.transform.localScale;
            physicalQuitBox.GetComponent<Renderer>().material = CustomBoards.BoardMaterial;

            quitBox.SetActive(false);
        }

        public static void DisablePhysicalQuitbox()
        {
            Object.Destroy(physicalQuitBox);
            GetObject("Environment Objects/TriggerZones_Prefab/ZoneTransitions_Prefab/QuitBox").SetActive(true);
        }

        public static void BlockOnMute()
        {
            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (!rig.IsLocal() && rig.rigContainer.IsMuted)
                    Settings.BlockPlayer(rig);
                else
                    if (Settings.Blocked.Contains(rig))
                    Settings.UnblockPlayer(rig);
            }
        }
        public static void CapFPS(int fps)
        {
            float targetDelta = 1f / fps;
            float elapsed = Time.realtimeSinceStartup - lastTime;

            if (elapsed < targetDelta)
            {
                int sleepMs = Mathf.FloorToInt((targetDelta - elapsed) * 1000);
                if (sleepMs > 0)
                    Thread.Sleep(sleepMs);
            }

            lastTime = Time.realtimeSinceStartup;
        }

        public static void UncapFPS()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = int.MaxValue;
        }
        public static bool movePCHandsWithClick;

        public static void PCButtonClick()
        {
            if (Mouse.current.leftButton.isPressed && !MouseHands.Holding)
            {
                Ray ray = TPC.ScreenPointToRay(Mouse.current.position.ReadValue());
                bool hit = Physics.Raycast(ray, out var Ray, 512f, NoInvisLayerMask());

                oldLocalPosition ??= References.Tagger.rightHandTriggerCollider.transform.localPosition;
                References.Tagger.rightHandTriggerCollider.GetComponent<TransformFollow>().enabled = false;
                References.Tagger.rightHandTriggerCollider.transform.position = Ray.point;

                if (movePCHandsWithClick && hit)
                    References.LocalRig.rightHand.rigTarget.position = Ray.point;
            }
            else
            {
                if (oldLocalPosition != null)
                {
                    References.Tagger.rightHandTriggerCollider.transform.localPosition = oldLocalPosition.Value;
                    oldLocalPosition = null;
                }
                References.Tagger.rightHandTriggerCollider.GetComponent<TransformFollow>().enabled = true;
            }
        }

        public static void DisablePCButtonClick()
        {
            if (oldLocalPosition != null)
            {
                References.Tagger.rightHandTriggerCollider.transform.localPosition = oldLocalPosition.Value;
                oldLocalPosition = null;
            }
        }

        public static void PCControllerEmulation()
        {
            bool rightPrimary = UnityInput.GetKey(Modules.Categories.Settings.pcBindings[Modules.Categories.Settings.ControllerBinding.RightPrimaryButton]);
            bool rightSecondary = UnityInput.GetKey(Modules.Categories.Settings.pcBindings[Modules.Categories.Settings.ControllerBinding.RightSecondaryButton]);
            bool leftPrimary = UnityInput.GetKey(Modules.Categories.Settings.pcBindings[Modules.Categories.Settings.ControllerBinding.LeftPrimaryButton]);
            bool leftSecondary = UnityInput.GetKey(Modules.Categories.Settings.pcBindings[Modules.Categories.Settings.ControllerBinding.LeftSecondaryButton]);
            bool leftGrip = UnityInput.GetKey(Modules.Categories.Settings.pcBindings[Modules.Categories.Settings.ControllerBinding.LeftGrip]);
            bool rightGrip = UnityInput.GetKey(Modules.Categories.Settings.pcBindings[Modules.Categories.Settings.ControllerBinding.RightGrip]);
            bool leftTrigger = UnityInput.GetKey(Modules.Categories.Settings.pcBindings[Modules.Categories.Settings.ControllerBinding.LeftTrigger]);
            bool rightTrigger = UnityInput.GetKey(Modules.Categories.Settings.pcBindings[Modules.Categories.Settings.ControllerBinding.RightTrigger]);

            References.InputPoller.rightControllerPrimaryButton |= rightPrimary;
            References.InputPoller.rightControllerSecondaryButton |= rightSecondary;
            References.InputPoller.leftControllerPrimaryButton |= leftPrimary;
            References.InputPoller.leftControllerSecondaryButton |= leftSecondary;
            References.InputPoller.leftGrab |= leftGrip;
            References.InputPoller.leftControllerGripFloat += leftGrip ? 1f : 0f;
            References.InputPoller.rightGrab |= rightGrip;
            References.InputPoller.rightControllerGripFloat += rightGrip ? 1f : 0f;
            References.InputPoller.leftControllerTriggerButton |= leftTrigger;
            References.InputPoller.leftControllerIndexFloat += leftTrigger ? 1f : 0f;
            References.InputPoller.rightControllerTriggerButton |= rightTrigger;
            References.InputPoller.rightControllerIndexFloat += rightTrigger ? 1f : 0f;
        }

        private static readonly List<Renderer> hiddenChristmasLights = new List<Renderer>();
        private static readonly Dictionary<MeshFilter, (Mesh Original, Mesh Cut)> cutChristmasLights = new Dictionary<MeshFilter, (Mesh Original, Mesh Cut)>();
        private static bool christmasLightsDisabled;
        private static Material christmasWire;

        // The game merges the lights into bigger meshes with made up names, but how their colors blink stays in the material
        private static bool IsChristmasLight(Material material)
        {
            if (material.name.StartsWith("HolidayLightString")) return true;
            if (!material.HasProperty("_UvShiftSteps") || !material.HasProperty("_UvShiftOffset")) return false;

            Vector2 steps = material.GetVector("_UvShiftSteps"), offset = material.GetVector("_UvShiftOffset");
            return steps == new Vector2(100f, 100f) || steps == new Vector2(4f, 1f) && offset == new Vector2(0.25f, 0f);
        }

        private static void HideChristmasLight(Renderer renderer)
        {
            if (renderer.forceRenderingOff) return;
            renderer.forceRenderingOff = true;
            hiddenChristmasLights.Add(renderer);
        }

        private static void HideChristmasLights(IEnumerable<MeshRenderer> renderers)
        {
            Dictionary<Material, bool> lights = new Dictionary<Material, bool>();
            HashSet<Transform> parents = new HashSet<Transform>();
            foreach (MeshRenderer renderer in renderers)
            {
                Material material = PotatoMaterials.Original(renderer);
                if (material == null) continue;

                if (!lights.TryGetValue(material, out bool light))
                {
                    lights[material] = light = IsChristmasLight(material);
                    if (material.name.StartsWith("dullgreen")) christmasWire = material;
                }

                if (light)
                {
                    HideChristmasLight(renderer);
                    if (renderer.transform.parent != null) parents.Add(renderer.transform.parent);
                }
                else if (material == christmasWire && (renderer.name.StartsWith("lightstring") || renderer.name.StartsWith("dullgreen")))
                    HideChristmasLight(renderer);
            }

            if (christmasWire == null) return;
            var wire = RealisticTextures.MapTexture(christmasWire);

            foreach (Transform child in parents.SelectMany(parent => parent.Children()).Select(child => child.transform))
            {
                if (!child.TryGetComponent(out MeshRenderer renderer) || renderer.forceRenderingOff || renderer.isPartOfStaticBatch || !child.TryGetComponent(out MeshFilter filter)) continue;

                Material material = PotatoMaterials.Original(renderer);
                if (material != null && material.HasProperty("_BaseMap_Atlas") && RealisticTextures.MapTexture(material).Atlas == wire.Atlas)
                    CutChristmasWires(renderer, filter, filter.sharedMesh, (int)wire.Slice);
            }
        }

        // The wires share a mesh with other things, where every corner knows which texture it has
        private static void CutChristmasWires(Renderer renderer, MeshFilter filter, Mesh mesh, int slice)
        {
            if (mesh == null || mesh.vertexCount == 0 || mesh.GetVertexAttributeDimension(VertexAttribute.TexCoord0) < 3) return;

            bool half = mesh.GetVertexAttributeFormat(VertexAttribute.TexCoord0) == VertexAttributeFormat.Float16;
            int offset = mesh.GetVertexAttributeOffset(VertexAttribute.TexCoord0) + (half ? 4 : 8), stream = mesh.GetVertexAttributeStream(VertexAttribute.TexCoord0), stride = mesh.GetVertexBufferStride(stream);
            GraphicsBuffer buffer = mesh.GetVertexBuffer(stream);
            AsyncGPUReadback.Request(buffer, request =>
            {
                buffer.Dispose();
                if (request.hasError || !christmasLightsDisabled || renderer == null || renderer.forceRenderingOff || filter.sharedMesh != mesh) return;

                byte[] data = request.GetData<byte>().ToArray();
                bool IsWire(int vertex) => Mathf.RoundToInt(half ? Mathf.HalfToFloat(BitConverter.ToUInt16(data, vertex * stride + offset)) : BitConverter.ToSingle(data, vertex * stride + offset)) == slice;

                int wires = Enumerable.Range(0, mesh.vertexCount).Count(IsWire);
                if (wires == mesh.vertexCount) HideChristmasLight(renderer);
                if (wires == 0 || wires == mesh.vertexCount) return;

                Mesh cut = new Mesh { name = mesh.name, indexFormat = mesh.indexFormat };
                cut.SetVertexBufferParams(mesh.vertexCount, mesh.GetVertexAttributes());
                for (int i = 0; i < mesh.vertexBufferCount; i++)
                {
                    using GraphicsBuffer source = mesh.GetVertexBuffer(i);
                    byte[] bytes = new byte[source.count * source.stride];
                    source.GetData(bytes);
                    cut.SetVertexBufferData(bytes, 0, 0, bytes.Length, i);
                }

                int[][] parts = Rig.ReadSurfaceFromGpu(mesh).SubMeshes;
                cut.subMeshCount = parts.Length;
                for (int i = 0; i < parts.Length; i++)
                    cut.SetTriangles(parts[i].Where((_, corner) => !IsWire(parts[i][corner - corner % 3])).ToArray(), i, false);
                cut.bounds = mesh.bounds;
                cut.UploadMeshData(true);

                filter.sharedMesh = cut;
                cutChristmasLights[filter] = (mesh, cut);
            });
        }

        private static void OnChristmasSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            hiddenChristmasLights.RemoveAll(renderer => renderer == null);
            foreach (MeshFilter gone in cutChristmasLights.Keys.Where(filter => filter == null).ToArray())
            {
                Object.Destroy(cutChristmasLights[gone].Cut);
                cutChristmasLights.Remove(gone);
            }

            HideChristmasLights(scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MeshRenderer>(true)));
        }

        public static void DisableChristmasLights()
        {
            EnableChristmasLights();
            christmasLightsDisabled = true;
            SceneManager.sceneLoaded += OnChristmasSceneLoaded;
            HideChristmasLights(Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None));
        }

        public static void EnableChristmasLights()
        {
            christmasLightsDisabled = false;
            SceneManager.sceneLoaded -= OnChristmasSceneLoaded;

            foreach (Renderer renderer in hiddenChristmasLights)
            {
                if (renderer != null)
                    renderer.forceRenderingOff = false;
            }

            foreach (var pair in cutChristmasLights)
            {
                if (pair.Key != null && pair.Key.sharedMesh == pair.Value.Cut)
                    pair.Key.sharedMesh = pair.Value.Original;
                Object.Destroy(pair.Value.Cut);
            }

            hiddenChristmasLights.Clear();
            cutChristmasLights.Clear();
        }

        public static void DisableAprilFoolsFX()
        {
            try
            {
                AprilFoolsGravityFX[] gravityFxManagerThingies = GetAllType<AprilFoolsGravityFX>();

                foreach (AprilFoolsGravityFX gravityFxManager in gravityFxManagerThingies)
                {
                    gravityFxManager.BackToNormal();
                    gravityFxManager.Destroy();
                }

                GravityFXToggle.enabled = true;
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }

        public static void EnableAprilFoolsFX()
        {
            try
            {
                GravityFXToggle.enabled = false;
                new GameObject().AddComponent<AprilFoolsGravityFX>().Start();
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }

        public static void ConnectToRegion(string region)
        {
            string currentRegion = PhotonNetwork.CloudRegion;
            if (!string.IsNullOrEmpty(currentRegion))
                currentRegion = currentRegion.Replace("/*", "");

            if (currentRegion != region)
                PhotonNetwork.ConnectToRegion(region);

            ManagerRegistry.NetworkSystem.currentRegionIndex = Array.IndexOf(ManagerRegistry.NetworkSystem.regionNames, region);

            NetworkSystemPUN punNetwork = (NetworkSystemPUN)ManagerRegistry.NetworkSystem;
            for (int i = 0; i < punNetwork.regionData.Length; i++)
            {
                NetworkRegionInfo regionInfo = punNetwork.regionData[i];
                regionInfo.pingToRegion = Array.IndexOf(ManagerRegistry.NetworkSystem.regionNames, region) == i ? 0 : 9999;
            }
        }
        #endregion
    }
}
