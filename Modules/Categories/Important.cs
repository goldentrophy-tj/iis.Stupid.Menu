/*
 * ii's Stupid Menu  Modules/Categories/Important.cs
 * A mod menu for Gorilla Tag with over 2000+ mods
 *
 * Copyright (C) 2026  Goldentrophy Software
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
using iiMenu.Patches.Events;
using iiMenu.Patches.Terms;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Networking;
using UnityEngine.TextCore;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit;
using Valve.Newtonsoft.Json;
using static iiMenu.Extensions.Strings;
using static iiMenu.Extensions.GameObj;
using static iiMenu.Frontend.Core;
using static iiMenu.Frontend.Prompts;
using static iiMenu.Frontend.Resources.Fonts;
using static iiMenu.Frontend.Settings;
using static iiMenu.Libraries.Controls.Controllers;
using static iiMenu.Modules.Manager;
using ExtGradient = iiMenu.Frontend.Colors.ExtGradient;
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

        private static bool quickSongExists;
        private static Process quickSongServer;
        private static ClientWebSocket quickSongSocket;
        private static int quickSongPort;
        private static bool quickSongQuerying;

        public static string Title { get; private set; } = "Unknown";
        public static string Artist { get; private set; } = "Unknown";
        public static Texture2D Icon { get; private set; } = new Texture2D(2, 2);
        public static bool Paused { get; private set; } = true;

        public static float StartTime { get; private set; }
        public static float EndTime { get; private set; }
        public static float ElapsedTime { get; private set; }

        public static bool ValidData { get; private set; }

        private static float updateDataDelay;
        private static float inputDelay;

        private static GameObject mediaIcon;
        private static Material mediaIconMaterial;

        private static TextMeshPro mediaText;

        private static TMP_SpriteAsset _mediaSpriteSheet;

        // The sheet packs the image once, so it is only built after the image has downloaded.
        private static bool MediaSpriteImagesReady()
        {
            string url = $"{PluginInfo.ServerResourcePath}/Images/Mods/Important/pause.png";
            Libraries.Core.Assets.LoadTextureFromURL(url, "Images/Mods/Important/pause.png");
            return Libraries.Core.Assets.IsTextureReady(url);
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

                    AddSprite("Pause", Libraries.Core.Assets.LoadTextureFromURL($"{PluginInfo.ServerResourcePath}/Images/Mods/Important/pause.png", $"Images/Mods/Important/pause.png"));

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

        public static float zoomFOV = 35f;
        public static bool disableCameraZoom;
        public static bool removeCameraRoll;
        public static float cameraFOV = 90f;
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
        public static void EnsureIntegrationProgram()
        {
            quickSongExists = File.Exists($"{PluginInfo.BaseDirectory}/QuickSong.exe");
            if (!quickSongExists)
                Prompt("This mod requires the \"QuickSong\" library. Would you like to automatically download it? (17.8mb)", ("Yes", () => iiMenu.Libraries.Core.Coroutines.instance.StartCoroutine(DownloadQuickSong())), ("No", () => Toggle("Media Integration")));
        }

        private static IEnumerator DownloadQuickSong()
        {
            using UnityWebRequest request = UnityWebRequest.Get(PluginInfo.GitMaster[..PluginInfo.GitMaster.LastIndexOf('/')] + "/QuickSongWS/releases/download/latest/QuickSong.exe");
            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success)
            {
                File.WriteAllBytes($"{PluginInfo.BaseDirectory}/QuickSong.exe", request.downloadHandler.data);
                Notifications.SendFormat("green", "SUCCESS", $"Successfully downloaded QuickSong to {PluginInfo.BaseDirectory}/QuickSong.exe.");
            }
            else
                Notifications.SendFormat("red", "ERROR", $"Could not download QuickSong: {(request.error.IsNullOrEmpty() ? "Unknown error" : request.error)}");

            quickSongExists = File.Exists($"{PluginInfo.BaseDirectory}/QuickSong.exe");
        }

        // Picks a random port from the dynamic range that is free and not a round number.
        private static int FindQuickSongPort()
        {
            System.Random random = new System.Random();
            for (int i = 0; i < 100; i++)
            {
                int port = random.Next(49152, 65536);
                if (port % 100 == 0)
                    continue;

                try
                {
                    TcpListener probe = new TcpListener(IPAddress.Loopback, port);
                    probe.Start();
                    probe.Stop();
                    return port;
                }
                catch (SocketException) { }
            }

            return 0;
        }

        public static void StartQuickSongServer()
        {
            StopQuickSongServer();

            quickSongPort = FindQuickSongPort();
            if (quickSongPort == 0)
            {
                Logs.LogError("Could not find a free port for QuickSong");
                return;
            }

            try
            {
                quickSongServer = Process.Start(new ProcessStartInfo
                {
                    FileName = $"{Files.GetGamePath()}/{PluginInfo.BaseDirectory}/QuickSong.exe",
                    Arguments = $"-server {quickSongPort}",
                    UseShellExecute = false,
                    CreateNoWindow = true
                });
            }
            catch (Exception e)
            {
                Logs.LogError($"Could not start QuickSong: {e.Message}");
            }
        }

        public static void StopQuickSongServer()
        {
            try { quickSongSocket?.Dispose(); } catch (Exception swallowed) { Logs.Debug(swallowed); }
            quickSongSocket = null;

            try
            {
                if (quickSongServer != null && !quickSongServer.HasExited)
                    quickSongServer.Kill();
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }

            quickSongServer = null;
        }

        private static async Task<string> QueryQuickSong(string option)
        {
            if (quickSongSocket == null || quickSongSocket.State != WebSocketState.Open)
            {
                quickSongSocket?.Dispose();
                quickSongSocket = new ClientWebSocket();
                await quickSongSocket.ConnectAsync(new Uri($"ws://localhost:{quickSongPort}/"), CancellationToken.None);
            }

            await quickSongSocket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(option)), WebSocketMessageType.Text, true, CancellationToken.None);

            byte[] buffer = new byte[16384];
            using MemoryStream reply = new MemoryStream();
            WebSocketReceiveResult result;
            do
            {
                result = await quickSongSocket.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None);
                reply.Write(buffer, 0, result.Count);
            } while (!result.EndOfMessage);

            return Encoding.UTF8.GetString(reply.ToArray());
        }

        public static async Task UpdateDataAsync()
        {
            if (quickSongQuerying)
                return;

            quickSongQuerying = true;

            try
            {
                string output = await QueryQuickSong("-all");

                Paused = true;
                Title = "Unknown";
                Artist = "Unknown";

                StartTime = 0f;
                EndTime = 0f;
                ElapsedTime = 0f;

                Dictionary<string, object> data = JsonConvert.DeserializeObject<Dictionary<string, object>>(output);
                Title = (string)data["Title"];
                Artist = (string)data["Artist"];

                StartTime = Convert.ToSingle(data["StartTime"]);
                EndTime = Convert.ToSingle(data["EndTime"]);
                ElapsedTime = Convert.ToSingle(data["ElapsedTime"]);

                Paused = (string)data["Status"] != "Playing";
                Icon.LoadImage(Convert.FromBase64String((string)data["ThumbnailBase64"]));

                ValidData = true;
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
            finally
            {
                quickSongQuerying = false;
            }
        }

        private static IEnumerator UpdateDataCoroutine(float delay = 0f)
        {
            yield return new WaitForSeconds(delay);

            _ = UpdateDataAsync();
            yield return null;
        }

        [DllImport("user32.dll", CharSet = CharSet.Auto, CallingConvention = CallingConvention.StdCall)]
        internal static extern void keybd_event(uint bVk, uint bScan, uint dwFlags, uint dwExtraInfo);
        internal static void SendKey(VirtualKeyCodes virtualKeyCode) => keybd_event((uint)virtualKeyCode, 0, 0, 0);

        public static void RedeemAllShinyRocks() =>
            Coroutines.instance.StartCoroutine(RedeemShinyRocks());

        public static void PreviousTrack()
        {
            Coroutines.instance.StartCoroutine(UpdateDataCoroutine(0.1f));
            ElapsedTime = 0f;
            SendKey(VirtualKeyCodes.PREVIOUS_TRACK);
        }

        public static void PauseTrack()
        {
            Paused = !Paused;
            SendKey(VirtualKeyCodes.PLAY_PAUSE);
        }

        public static void SkipTrack()
        {
            Coroutines.instance.StartCoroutine(UpdateDataCoroutine(0.1f));
            ElapsedTime = 0f;
            SendKey(VirtualKeyCodes.NEXT_TRACK);
        }

        public static void MediaIntegration()
        {
            if (quickSongExists)
            {
                if (quickSongServer == null || quickSongServer.HasExited)
                {
                    StartQuickSongServer();
                    updateDataDelay = Time.time + 1f;
                }

                if (mediaIcon == null)
                {
                    mediaIcon = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Object.Destroy(mediaIcon.GetComponent<Collider>());

                    if (mediaIconMaterial == null)
                        mediaIconMaterial = new Material(Libraries.Core.Assets.LoadAsset<Shader>("Chams"));

                    mediaIcon.GetComponent<Renderer>().material = mediaIconMaterial;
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
                        text.fontMaterial.shader = Extensions.TextMeshPro.TmpShader;

                    mediaText = text;
                }

                mediaText.transform.localScale = Vector3.one * References.LocalRig.scaleFactor;
                mediaText.transform.position = References.HeadCollider.transform.TransformPoint(new Vector3(-0.35f, 0.2f, 1f));
                mediaText.transform.LookAt(References.MainCamera.transform.position);
                mediaText.transform.Rotate(0f, 180f, 0f);
                mediaText.transform.position += mediaText.transform.right * mediaText.bounds.size.x;

                FollowMenuSettings(mediaText);

                float clampedElapsed = Mathf.Clamp(ElapsedTime, StartTime, EndTime);
                mediaText.text =
                    $@"{Artist} - {Title}
{(Paused ? "  <sprite name=\"Pause\"> " : "")}{Mathf.Floor(clampedElapsed / 60)}:{Mathf.Floor(clampedElapsed % 60):00} - {Mathf.Floor(EndTime / 60)}:{Mathf.Floor(EndTime % 60):00}";

                if (Time.time > updateDataDelay)
                {
                    updateDataDelay = Time.time + 5f;
                    Coroutines.instance.StartCoroutine(UpdateDataCoroutine());
                }

                if (!Paused)
                    ElapsedTime += Time.deltaTime;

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

                Texture2D targetIcon = Icon == null || !ValidData ? null : Icon;
                Renderer icon = mediaIcon.GetComponent<Renderer>();

                if (icon.material.GetTexture("_MainTex") != targetIcon)
                    icon.material.SetTexture("_MainTex", targetIcon);
            }
        }

        public static void DisableMediaIntegration()
        {
            quickSongExists = false;
            StopQuickSongServer();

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
        }

        private static readonly string[] CameraFollowModes = { "Follow", "Back", "Front", "Orbit", "Body", "Head" };
        private const float CameraPixel = 0.3f / 485f;

        private static CameraModConfig cameraConfig;
        private static GameObject cameraDevice;
        private static Camera previewCamera;
        private static RenderTexture previewTexture;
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
        private static readonly List<(Rect area, Action press)> cameraButtons = new List<(Rect, Action)>();
        private static readonly List<Graphic> cameraTinted = new List<Graphic>();

        private static string CameraConfigPath => $"{PluginInfo.BaseDirectory}/CameraMod.json";

        public static void EnableCameraMod()
        {
            if (Manager.GetIndex("First Person Camera")?.enabled == true)
                Manager.Toggle("First Person Camera");

            cameraConfig = null;
            try
            {
                if (File.Exists(CameraConfigPath))
                    cameraConfig = JsonConvert.DeserializeObject<CameraModConfig>(File.ReadAllText(CameraConfigPath));
            }
            catch (Exception exc) { Logs.LogError($"Could not read camera config: {exc.Message}"); }

            cameraConfig ??= new CameraModConfig();
            cameraConfig.smoothing = Mathf.Clamp(cameraConfig.smoothing, 1, 10);
            cameraConfig.followMode = Mathf.Clamp(cameraConfig.followMode, 0, CameraFollowModes.Length - 1);
            cameraSettingsPage = false;
        }

        private static void SaveCameraConfig()
        {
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
                previewTexture = new RenderTexture(726, 418, 24);
                previewCamera = new GameObject("iiMenu_CameraPreview").AddComponent<Camera>();
                cameraDevice = new GameObject("iiMenu_CameraMod");
                PlaceCameraDevice(head, playerScale);
                BuildCameraDevice();
            }
            else if (Time.time > cameraSignatureCheck)
            {
                cameraSignatureCheck = Time.time + 0.5f;
                if (CameraMenuSignature() != cameraSignature)
                    BuildCameraDevice();
            }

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

            if (cameraCone != null)
                cameraCone.localRotation = Quaternion.Euler(0f, 0f, rockWatermark ? Mathf.Sin(Time.time * 2f) * 10f : 0f);
        }

        private static void PlaceCameraDevice(Transform head, float playerScale)
        {
            Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
            cameraDevice.transform.SetPositionAndRotation(head.position + forward * (0.5f * playerScale), Quaternion.LookRotation(forward));
            cameraConfig.anchorPosition = null;
            grabbingHand = -1;
        }

        private static void MoveCameraMod(Transform head, float playerScale)
        {
            Transform device = cameraDevice.transform;
            bool following = cameraConfig.follow;
            bool driftFollow = following && cameraConfig.followMode == 0;
            bool anchored = following && cameraConfig.followMode >= 4;

            if (anchored)
                AnchorCameraDevice(cameraConfig.followMode == 4 ? References.BodyCollider.transform : head, playerScale);

            if (driftFollow && grabbingHand < 0 && Vector3.Distance(device.position, head.position) > cameraConfig.minDistance * playerScale)
            {
                if (!cameraConfig.lockPosition)
                    device.position = Vector3.Lerp(device.position, head.position, cameraConfig.followSpeed * 0.01f);
            }

            if (driftFollow && grabbingHand < 0 && !cameraConfig.lockRotation)
                device.rotation = Quaternion.Slerp(device.rotation, Quaternion.LookRotation(device.position - head.position), 0.1f);

            float depth = (0.005f * menuThickness + 0.002f) * device.localScale.x;
            Vector3 targetPosition = device.position + device.forward * (cameraConfig.flipped ? -depth * 2f : depth);
            Quaternion targetRotation = cameraConfig.flipped ? device.rotation * Quaternion.Euler(0f, 180f, 0f) : device.rotation;

            if (driftFollow)
                targetRotation = Quaternion.LookRotation(head.position - targetPosition);

            if (cameraConfig.firstPerson)
            {
                targetPosition = head.position;
                targetRotation = head.rotation;
            }
            else if (following && !driftFollow && !anchored)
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
                return;

            TPC.transform.Find("CM vcam1").GetComponent<CinemachineVirtualCamera>().enabled = false;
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
                    SaveCameraConfig();
                }
                else
                    device.SetPositionAndRotation(hand.TransformPoint(grabPosition), hand.rotation * grabRotation);
            }
        }

        private static void UpdateCameraPress()
        {
            for (int i = 0; i < 2; i++)
            {
                Transform finger = (i == 0 ? References.Tagger.leftHandTriggerCollider : References.Tagger.rightHandTriggerCollider).transform;
                Vector3 local = cameraDevice.transform.InverseTransformPoint(finger.position);
                bool inside = local.z < 0f && local.z > -0.012f - 0.005f * menuThickness;
                Vector2 point = new Vector2(local.x, local.y) / CameraPixel;

                if (inside && !fingerInside[i] && grabbingHand != i && Time.time > cameraPressDelay)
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

        private static string CameraMenuSignature() => string.Join("|",
            outlineMenu, outlineMenuColorEnabled, roundMenu, roundingAmount, menuThickness, menuOutlineAmount,
            outlineText, textOutlineAmount, activeFont?.GetInstanceID(), activeFontStyle, iiMenu.Frontend.Keyboard.inputTextColor,
            backgroundColor.GetColor(0), buttonColors[0].GetColor(0), buttonColors[1].GetColor(0),
            backgroundColor.transparent, buttonColors[0].transparent, buttonColors[1].transparent);

        private static Vector2 CameraPoint(float x, float y) => new Vector2(x - 435.5f, 252f - y);

        private static void CameraPiece(Vector2 center, Vector2 size, float z, float depth, ExtGradient color)
        {
            GameObject piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(piece.GetComponent<Collider>());
            piece.transform.SetParent(cameraDevice.transform, false);
            piece.transform.localPosition = new Vector3(center.x * CameraPixel, center.y * CameraPixel, z);

            Vector2 world = size * CameraPixel;
            if (roundMenu)
            {
                float radius = Mathf.Min(0.0075f * roundingAmount, Mathf.Min(world.x, world.y) * 0.45f);
                piece.transform.localRotation = Quaternion.LookRotation(Vector3.up, Vector3.right);
                piece.GetComponent<MeshFilter>().sharedMesh = GetRoundedMenuMesh(depth / 2f, world.x / 2f, world.y / 2f, radius, radius);
            }
            else
                piece.transform.localScale = new Vector3(world.x, world.y, depth);

            _ = piece.GetComponent<Renderer>().material;
            piece.AddComponent<ObjectColors>().colors = color;
        }

        private static void CameraBox(float left, float top, float right, float bottom, float z, float depth, bool on, ExtGradient color = null, float outlineRoom = float.MaxValue)
        {
            Vector2 center = CameraPoint((left + right) / 2f, (top + bottom) / 2f);
            Vector2 size = new Vector2(right - left, bottom - top);
            float outline = outlineMenu ? 7f * menuOutlineAmount : 0f;
            float grow = Mathf.Min(outline, outlineRoom);
            CameraPiece(center, size - Vector2.one * (outline - grow), z, depth, color ?? buttonColors[on ? 1 : 0]);

            if (outlineMenu)
                CameraPiece(center, size + Vector2.one * grow, z, depth * 0.8f, OutlineMenuColor ?? buttonColors[on ? 1 : 0]);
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

        private static void CameraText(Transform canvas, string text, float x, float y, float width, float size)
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

        private static void CameraStepper(Transform canvas, string name, float left, float top, string value, Action<int> change)
        {
            CameraText(canvas, $"{name} {Bracket(iiMenu.Frontend.Keyboard.inputTextColor, value.ToString())}", left + 51f, top - 16f, 104f, 19f);
            CameraButton(canvas, left, top, left + 48f, top + 48f, "-", false, 44f, () => change(-1));
            CameraButton(canvas, left + 53f, top, left + 101f, top + 48f, "+", false, 44f, () => change(1));
        }

        private static void BuildCameraDevice()
        {
            foreach (Transform child in cameraDevice.transform)
                Object.Destroy(child.gameObject);

            cameraButtons.Clear();
            cameraTinted.Clear();
            cameraSignature = CameraMenuSignature();

            float t = 0.01f * menuThickness;
            Transform front = CameraCanvas(-t * 0.8f - 0.0005f, 0f);
            CameraModConfig config = cameraConfig;

            CameraBox(193f, 92f, 678f, 412f, 0f, t, false, backgroundColor);
            foreach (float left in new[] { 118f, 689f })
                CameraBox(left, 132f, left + 64f, 370f, 0f, t, false);

            if (cameraSettingsPage)
            {
                CameraButton(front, 215f, 150f, 505f, 190f, $"Follow Mode {Bracket(iiMenu.Frontend.Keyboard.inputTextColor, CameraFollowModes[config.followMode])}", false, 26f, () =>
                {
                    config.followMode = (config.followMode + 1) % CameraFollowModes.Length;
                    config.anchorPosition = null;
                });
                CameraButton(front, 215f, 200f, 505f, 240f, $"Head Rotation {Bracket(iiMenu.Frontend.Keyboard.inputTextColor, config.followHeadRotation ? "ON" : "OFF")}", config.followHeadRotation, 26f, () => config.followHeadRotation ^= true);
                CameraStepper(front, "Distance", 222f, 340f, config.minDistance.ToString("0.#"), step => config.minDistance = Mathf.Clamp(config.minDistance + step * 0.5f, 0.5f, 10f));
                CameraStepper(front, "Speed", 340f, 340f, config.followSpeed.ToString(), step => config.followSpeed = Mathf.Clamp(config.followSpeed + step, 1, 10));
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

                CameraBox(305f, 103f, 668f, 312f, -t / 2f, t * 0.06f, false);
                RawImage preview = CameraElement<RawImage>(CameraCanvas(-t * 0.55f, 0f), CameraPoint(486.5f, 207.5f), new Vector2(355f, 201f));
                preview.texture = previewTexture;

                CameraButton(front, 306f, 105f, 346f, 145f, null, false, 0f, () => config.flipped ^= true);
                CameraIcon(front, "camflip", CameraPoint(326f, 125f), 40f, new Vector2(0.5f, 0.5f), out _);

                CameraStepper(front, "Smoothing", 207f, 352f, config.smoothing.ToString(), step => config.smoothing = Mathf.Clamp(config.smoothing + step, 1, 10));
                CameraStepper(front, "FOV", 324f, 352f, config.fov.ToString(), step => config.fov = Mathf.Clamp(config.fov + step * 10, 30, 180));
                CameraStepper(front, "Clipping", 442f, 352f, config.clipping.ToString(), step => config.clipping = Mathf.Clamp(config.clipping + step, 1, 10));
                CameraStepper(front, "Scale", 562f, 352f, config.scale.ToString("0.0"), step => config.scale = Mathf.Clamp(Mathf.Round(config.scale * 10f + step) / 10f, 0.5f, 8f));
            }

            CameraButton(front, 627f, 104f, 668f, 144f, null, cameraSettingsPage, 0f, () => cameraSettingsPage ^= true);
            CameraIcon(front, "settings", CameraPoint(647.5f, 124f), 34f, new Vector2(0.5f, 0.5f), out _);

            Transform back = CameraCanvas(t / 2f + 0.0005f, 180f);
            CameraIcon(back, "icon", new Vector2(0f, -78f), 160f, new Vector2(0.5f, 0f), out cameraCone);

            foreach ((float size, ExtGradient color) in new[] { (22f, buttonColors[0]), (10f, backgroundColor) })
            {
                Image lens = CameraElement<Image>(back, Vector2.zero, Vector2.one * size);
                lens.sprite = ProfilePicture.Circle;
                lens.color = color.GetColor(0);
            }

            previewCamera.CopyFrom(TPC);
            previewCamera.targetTexture = previewTexture;
            previewCamera.stereoTargetEye = StereoTargetEyeMask.None;
        }

        private static Quaternion firstPersonRotation;

        public static void EnableFPC()
        {
            if (Manager.GetIndex("Camera Mod")?.enabled == true)
                Manager.Toggle("Camera Mod");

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
                    return;

                bool zooming = !disableCameraZoom && UnityEngine.InputSystem.Keyboard.current.cKey.isPressed;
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
                TPC.gameObject.transform.Find("CM vcam1").GetComponent<CinemachineVirtualCamera>().enabled = false;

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

                HandRayController HandRayController = RoomObject.GetComponent<HandRayController>();
                PrivateUIRoom PrivateUIRoom = RoomObject.GetComponent<PrivateUIRoom>();

                if (!acceptedTOS && PrivateUIRoom.inOverlay)
                {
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
            if (Mouse.current.leftButton.isPressed)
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

        private static readonly int[] ChristmasLightIndexes = { 3, 4, 5, 18, 19, 28, 30 };

        private static void SetChristmasLights(bool active)
        {
            try
            {
                var lights = GetObject("Environment Objects/LocalObjects_Prefab/Forest").transform.Children()
                    .Where(child => child.name.StartsWith("UnityTempFile"))
                    .ToList();

                foreach (int index in ChristmasLightIndexes)
                    if (index < lights.Count)
                        lights[index].SetActive(active);
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }

        public static void DisableChristmasLights() => SetChristmasLights(false);

        public static void EnableChristmasLights() => SetChristmasLights(true);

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
                regionInfo.pingToRegion = Array.IndexOf(ManagerRegistry.NetworkSystem.regionNames, regionInfo) == i ? 0 : 9999;
            }
        }
        #endregion
    }
}
