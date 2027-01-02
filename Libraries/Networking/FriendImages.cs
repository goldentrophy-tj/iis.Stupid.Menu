/*
 * ii's Stupid Menu  Libraries/Networking/FriendImages.cs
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
using iiMenu.Extensions;
using iiMenu.Libraries.Core;
using iiMenu.Modules;
using iiMenu.Modules.Classes.Emulators;
using iiMenu.Modules.Classes.Phone;
using iiMenu.Modules.Classes.Toys;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using Valve.Newtonsoft.Json;
using Valve.Newtonsoft.Json.Linq;
using static iiMenu.Frontend.Prompts;
using Console = iiMenu.Backend.Console;
using Object = UnityEngine.Object;
using Payload = System.Collections.Generic.Dictionary<string, object>;

namespace iiMenu.Libraries.Networking
{
    /// <summary>Images between friends through the friend server. One is only sent after the other person said yes.</summary>
    public static class FriendImages
    {
        private const int Longest = 1024, MostBytes = 145000, ShotWidth = 1024, ShotHeight = 768;
        private const float AnswerTime = 60f, ShotTime = 60f;

        private static string Folder => $"{PluginInfo.BaseDirectory}/Friend Images";

        private static string sendId, sendTo, takeId, takeFrom;
        private static byte[] sending;
        private static Coroutine waiting;
        private static bool asking, disabled;

        public static bool Disabled
        {
            get => disabled;
            set
            {
                disabled = value;
                Friends.SendPresence();
            }
        }

        private static void Notify(string color, string text) =>
            Console.SendNotification($"{Strings.Bracket(color, "IMAGE")} {text}", 5000);

        private static string FriendName(string id) =>
            id != null && Friends.instance.List.friends.TryGetValue(id, out Friends.FriendData.Friend friend) ? friend.currentName : "Your friend";

        private static void Send(string command, string target, string id, string key = null, object value = null)
        {
            Payload data = new Payload { ["command"] = command, ["target"] = target, ["id"] = id };
            if (key != null)
                data[key] = value;
            _ = Friends.FriendWebSocket.Instance.Send(JsonConvert.SerializeObject(data));
        }

        #region Sending

        public static async void SendFile(string friend)
        {
            if (asking)
                return;
            asking = true;
            Notify("green", "Pick an image on your PC screen.");
            Texture2D picture = null;
            try
            {
                string path = await EmulatorProgram.AskLater("Pick an image to send", EmulatorProgram.Pictures);
                if (path == null)
                    return;
                byte[] file = await Task.Run(() => File.ReadAllBytes(path));
                picture = new Texture2D(2, 2);
                if (!picture.LoadImage(file))
                {
                    Notify("red", "Could not open that image.");
                    return;
                }
                await Offer(friend, picture);
            }
            catch (Exception exception)
            {
                Logs.LogError($"Could not send an image: {exception}");
                Notify("red", "Could not send that image.");
            }
            finally
            {
                asking = false;
                if (picture != null)
                    Object.Destroy(picture);
            }
        }

        private static async Task Offer(string friend, Texture picture)
        {
            byte[] file = await Encode(picture);
            if (file == null)
            {
                Notify("red", "Could not send that image.");
                return;
            }
            if (Friends.FriendWebSocket.Instance == null || !Friends.FriendWebSocket.Instance.connected)
            {
                Notify("red", "You are not connected to the friend server.");
                return;
            }

            Backend.Telemetry.RecordFeature("friends_interacted");
            sending = file;
            sendTo = friend;
            sendId = Guid.NewGuid().ToString("N");
            Send("imageoffer", sendTo, sendId);
            Notify("green", $"Asking {FriendName(friend)} if they want the image.");
        }

        private static async Task<byte[]> Encode(Texture picture)
        {
            float fit = Mathf.Min(1f, Longest / (float)Mathf.Max(picture.width, picture.height));
            int wide = Mathf.Max(1, (int)(picture.width * fit)), high = Mathf.Max(1, (int)(picture.height * fit));
            RenderTexture small = RenderTexture.GetTemporary(wide, high, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(picture, small);
            TaskCompletionSource<byte[]> read = new TaskCompletionSource<byte[]>();
            AsyncGPUReadback.Request(small, 0, TextureFormat.RGBA32, request =>
            {
                RenderTexture.ReleaseTemporary(small);
                read.SetResult(request.hasError ? null : request.GetData<byte>().ToArray());
            });
            byte[] pixels = await read.Task;
            return pixels == null ? null : await Task.Run(() =>
            {
                for (int quality = 85; quality > 5; quality -= 10)
                {
                    byte[] file = ImageConversion.EncodeArrayToJPG(pixels, GraphicsFormat.R8G8B8A8_SRGB, (uint)wide, (uint)high, 0, quality);
                    if (file.Length <= MostBytes)
                        return file;
                }
                return null;
            });
        }

        #endregion

        #region Screenshots

        /// <summary>Waits for both triggers and takes a picture of what you look at. Pressing it again stops waiting.</summary>
        public static void Screenshot(string friend = null)
        {
            if (waiting != null)
            {
                Coroutines.instance.StopCoroutine(waiting);
                waiting = null;
                Notify("red", "Screenshot cancelled.");
                return;
            }
            waiting = Coroutines.instance.StartCoroutine(WaitForShot(friend));
        }

        private static bool BothHeld =>
            ToyPlayer.Trigger(true) && ToyPlayer.Trigger(false) || Mouse.current != null && Mouse.current.leftButton.isPressed && Mouse.current.rightButton.isPressed;

        private static IEnumerator WaitForShot(string friend)
        {
            Notify("green", "Look at something, then press both triggers.");
            float end = Time.unscaledTime + ShotTime;
            while (BothHeld)
                yield return null;
            while (!BothHeld && Time.unscaledTime < end)
                yield return null;
            waiting = null;
            if (!BothHeld)
            {
                Notify("red", "Screenshot cancelled.");
                yield break;
            }

            RenderTexture shot = Shoot();
            if (shot == null)
            {
                Notify("red", "Your camera is not ready yet.");
                yield break;
            }
            Notify("green", "Screenshot taken. Open your menu to send it.");
            Prompt(friend == null ? "Send this screenshot to a friend?" : $"Send this screenshot to {FriendName(friend)}?", shot,
                ("Send", () =>
                {
                    if (friend == null) PickFriend(shot);
                    else SendShot(friend, shot);
                }),
                ("Retake", () =>
                {
                    Object.Destroy(shot);
                    if (waiting == null)
                        Screenshot(friend);
                }),
                ("Cancel", () => Object.Destroy(shot)));
        }

        private static RenderTexture Shoot()
        {
            Camera eyes = References.MainCamera;
            if (eyes == null)
                return null;
            RenderTexture shot = new RenderTexture(ShotWidth, ShotHeight, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            Camera camera = ToyPlayer.MakeCamera("iiMenu_ScreenshotCamera", null, shot);
            camera.transform.SetPositionAndRotation(eyes.transform.position, eyes.transform.rotation);
            camera.cullingMask = eyes.cullingMask;
            camera.nearClipPlane = eyes.nearClipPlane;
            camera.farClipPlane = eyes.farClipPlane;
            camera.fieldOfView = 75f;
            camera.Render();
            ToyPlayer.RemoveCamera(camera);
            return shot;
        }

        private static async void SendShot(string friend, RenderTexture shot)
        {
            try { await Offer(friend, shot); }
            catch (Exception exception)
            {
                Logs.LogError($"Could not send a screenshot: {exception}");
                Notify("red", "Could not send that screenshot.");
            }
            finally { Object.Destroy(shot); }
        }

        private static void PickFriend(RenderTexture shot)
        {
            KeyValuePair<string, Friends.FriendData.Friend>[] online = Friends.instance.List.friends.Where(friend => friend.Value.online).OrderBy(friend => friend.Value.currentName).ToArray();
            if (online.Length == 0)
            {
                Object.Destroy(shot);
                Notify("red", "None of your friends are online.");
                return;
            }

            List<Module> buttons = new List<Module>
            {
                new Module { name = "Cancel Screenshot", method =() => { Object.Destroy(shot); Manager.CurrentCategoryName = "Friends"; }, isTogglable = false, toolTip = "Goes back without sending the screenshot.", legal = true }
            };
            buttons.AddRange(online.Select((friend, i) => new Module
            {
                name = $"ScreenshotFriend{i}",
                displayName = friend.Value.currentName,
                method = () =>
                {
                    SendShot(friend.Key, shot);
                    Manager.CurrentCategoryName = "Friends";
                },
                isTogglable = false,
                toolTip = $"Sends the screenshot to {friend.Value.currentName}.",
                legal = true
            }));
            Manager.modules["Temporary Category"] = buttons.ToArray();
            Manager.CurrentCategoryName = "Temporary Category";
        }

        #endregion

        #region Getting

        /// <summary>What the server says about an image, on the main thread.</summary>
        public static void Handle(string command, string from, JObject data)
        {
            string id = (string)data["id"];
            if (command == "image")
            {
                if (id == null || id != takeId || from != takeFrom)
                    return;
                takeId = null;
                Came(from, (string)data["data"]);
                return;
            }

            if (from != "Server" || id == null)
                return;
            string reason = (string)data["reason"];
            if (id == takeId)
            {
                takeId = null;
                Notify("red", $"The image from {FriendName(takeFrom)} did not arrive.");
            }
            else if (id == sendId)
                Replied(reason);
        }

        private static void Replied(string reason)
        {
            string name = FriendName(sendTo);
            if (reason == "accepted")
            {
                Send("image", sendTo, sendId, "data", Convert.ToBase64String(sending));
                sending = null;
                return;
            }
            sending = null;
            sendId = null;
            if (reason == "sent")
                Notify("green", $"{name} got your image.");
            else
                Notify("red", reason switch
                {
                    "declined" => $"{name} does not want the image.",
                    "offline" => $"{name} is offline.",
                    "old" => $"{name} has to update their menu to get images.",
                    "limit" => "You sent too many images, wait a minute.",
                    "busy" => "The friend server is busy, try again in a minute.",
                    _ => "Could not send that image."
                });
        }

        public static void Offered(string from, string name, string id)
        {
            if (id == null)
                return;
            if (Disabled)
            {
                Send("imageanswer", from, id, "accept", false);
                return;
            }

            float until = Time.unscaledTime + AnswerTime;
            Notify("green", $"{name} wants to send you an image.");
            Prompt($"{name} wants to send you an image, would you like to see it?", ("Yes", () =>
            {
                if (Time.unscaledTime > until)
                {
                    Notify("red", $"You took too long, ask {name} to send it again.");
                    return;
                }
                takeId = id;
                takeFrom = from;
                Send("imageanswer", from, id, "accept", true);
            }), ("No", () => Send("imageanswer", from, id, "accept", false)));
        }

        private static void Came(string from, string data)
        {
            byte[] file = null;
            try { file = Convert.FromBase64String(data ?? ""); }
            catch (FormatException) { }
            Texture2D picture = new Texture2D(2, 2);
            if (!PhoneLink.SmallPicture(file, Longest) || !picture.LoadImage(file))
            {
                Object.Destroy(picture);
                Notify("red", "Could not open that image.");
                return;
            }

            string name = FriendName(from);
            Notify("green", $"{name} sent you an image.");
            Prompt($"Image from {name}", picture,
                ("Save", () =>
                {
                    Object.Destroy(picture);
                    try
                    {
                        Directory.CreateDirectory(Folder);
                        string path = $"{Folder}/{DateTime.Now:yyyy-MM-dd_HH-mm-ss-fff}.jpg";
                        File.WriteAllBytes(path, file);
                        Notify("green", $"Saved {Path.GetFileName(path)} in Friend Images.");
                    }
                    catch (Exception exception)
                    {
                        Logs.LogError($"Could not save an image: {exception}");
                        Notify("red", "Could not save that image.");
                    }
                }),
                ("Close", () => Object.Destroy(picture)));
        }

        #endregion
    }
}
