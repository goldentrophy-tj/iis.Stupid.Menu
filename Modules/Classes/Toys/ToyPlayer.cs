/*
 * ii's Stupid Menu  Modules/Classes/Toys/ToyPlayer.cs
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

using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Controls;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Interface;
using iiMenu.Libraries.QuickSongWS;
using iiMenu.Modules.Categories;
using Photon.Pun;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using static iiMenu.Frontend.Core;
using static iiMenu.Frontend.Resources.Fonts;
using static iiMenu.Frontend.Settings;

namespace iiMenu.Modules.Classes
{
    /// <summary>Everything the toys (weapons, monsters, TV, phone) need from the game, in one place.</summary>
    public static class ToyPlayer
    {
        public static bool Ready => References.Player != null && References.Tagger != null && References.MainCamera != null && References.LocalRig != null;
        public static float Scale => References.Player.scale;
        public static Transform Camera => References.MainCamera.transform;
        public static Vector3 Head => References.HeadCollider.transform.position;
        public static Vector3 Forward => References.HeadCollider.transform.forward;
        public static Vector3 Velocity => References.Rigidbody.linearVelocity;
        public static bool InSpace => References.LocalRig.zoneEntity != null && References.LocalRig.zoneEntity.currentZone == GTZone.spaceMap;
        public static int MapMask => References.Player.locomotionEnabledLayers.value & ~(1 << PropLayer);
        public static int PropLayer => References.PhysicsLayer;
        public static int PropMask => 1 << PropLayer;

        public static Transform HandTransform(bool left) => left ? References.LeftHand : References.RightHand;
        public static bool Grip(bool left) => left ? Controllers.leftGrab : Controllers.rightGrab;
        public static bool Trigger(bool left) => (left ? Controllers.leftTrigger : Controllers.rightTrigger) > 0.5f;
        public static bool Primary(bool left) => left ? Controllers.leftPrimary : Controllers.rightPrimary;
        public static bool Secondary(bool left) => left ? Controllers.leftSecondary : Controllers.rightSecondary;
        public static Vector2 Stick(bool left) => left ? Controllers.leftJoystick : Controllers.rightJoystick;

        public static void Hand(bool left, out Vector3 position, out Quaternion rotation)
        {
            var hand = Controllers.GetTrueHandPosition(left);
            position = hand.position;
            rotation = hand.rotation;
        }

        /// <summary>Where Hand is for someone else, worked out from the rig everybody can see.</summary>
        public static bool RigHand(VRRig rig, bool left, out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = Quaternion.identity;
            VRMap hand = rig == null ? null : left ? rig.leftHand : rig.rightHand;
            if (hand == null || hand.rigTarget == null)
                return false;
            GorillaLocomotion.GTPlayer.HandState mine = left ? References.Player.LeftHand : References.Player.RightHand;
            Quaternion controller = hand.rigTarget.rotation * Quaternion.Inverse(Quaternion.Euler(hand.trackingRotationOffset));
            position = hand.GetExtrapolatedControllerPosition() + controller * (mine.handOffset * rig.scaleFactor);
            rotation = controller * mine.handRotOffset;
            return true;
        }

        public static Vector3 Finger(bool left) =>
            (left ? References.Tagger.leftHandTriggerCollider : References.Tagger.rightHandTriggerCollider).transform.position;

        public static void Vibrate(bool left, float strength, float seconds)
        {
            References.Tagger.StartVibration(left, References.Tagger.tagHapticStrength * strength, seconds);
            HapticSuit.Weapon(left, strength, seconds);
        }

        public static void Push(Vector3 velocity) => References.Rigidbody.linearVelocity += velocity;

        public static void Carry(Vector3 body, Vector3 velocity)
        {
            References.Player.TeleportTo(Vectors.World2Player(body), References.Player.transform.rotation);
            References.Rigidbody.linearVelocity = velocity;
        }

        public static void Fall(float seconds) => Ragdoll.Fall(seconds);

        private static readonly List<(VRRig, string)> others = new List<(VRRig, string)>();
        private static int othersFrame = -1;

        /// <summary>Everyone else in the room with their name.</summary>
        public static List<(VRRig rig, string name)> Others()
        {
            if (othersFrame == Time.frameCount)
                return others;
            othersFrame = Time.frameCount;
            others.Clear();
            foreach (VRRig rig in Players.ActiveRigs)
                if (!rig.IsLocal())
                    others.Add((rig, Players.CleanPlayerName(rig.GetName())));
            return others;
        }

        public static Color PanelColor => backgroundColor.GetCurrentColor();
        public static Color TextColor => textColors[1].GetCurrentColor();
        public static Color ButtonColor(bool lit) => buttonColors[lit ? 1 : 0].GetCurrentColor();

        public static void OpenLink(string link) => Files.OpenURL(link);
        public static void OpenFolder(string folder) => Files.Start(System.IO.Path.GetFullPath(folder));
        public static void Error(string text) => Notifications.SendFormat("red", "ERROR", text);

        public static void TurnOn(string mod)
        {
            if (Manager.GetIndex(mod)?.enabled == false)
                Manager.Toggle(mod);
        }

        public static void TurnOff(string mod)
        {
            if (Manager.GetIndex(mod)?.enabled == true)
                Manager.Toggle(mod);
        }

        /// <summary>The same as pressing the arrows of a setting in the menu, so it is saved too.</summary>
        public static void Cycle(string setting, bool up) => Manager.GetIndex(setting)?.cycleValue?.Invoke(up);

        /// <summary>The time of day the game has right now, or an empty text when it has none.</summary>
        public static string TimeOfDay(out bool raining)
        {
            BetterDayNightManager clock = ManagerRegistry.BetterDayNightManager;
            raining = clock != null && clock.CurrentWeather() == BetterDayNightManager.WeatherType.Raining;
            return clock == null ? "" : clock.currentTimeOfDay ?? "";
        }

        /// <summary>False when you are not in a room.</summary>
        public static bool Room(out string code, out string region, out int people, out int most, out int ping)
        {
            code = region = "";
            people = most = ping = 0;
            if (!ManagerRegistry.NetworkSystem.InRoom || !PhotonNetwork.InRoom)
                return false;
            code = PhotonNetwork.CurrentRoom.Name ?? "";
            region = PhotonNetwork.CloudRegion ?? "";
            people = PhotonNetwork.CurrentRoom.PlayerCount;
            most = PhotonNetwork.CurrentRoom.MaxPlayers;
            ping = PhotonNetwork.GetPing();
            return true;
        }

        #region Music

        private static bool startedMusic;
        private static float songAt;

        public static void Track(int way)
        {
            if (way < 0)
                Important.PreviousTrack();
            else if (way > 0)
                Important.SkipTrack();
            else
                Important.PauseTrack();
        }

        /// <summary>False when nothing on this PC can tell the song, so only the buttons work.</summary>
        public static bool Song(out string title, out string artist, out float at, out float length, out bool paused, out Texture picture)
        {
            title = QuickSong.Title;
            artist = QuickSong.Artist;
            paused = QuickSong.Paused;
            at = Mathf.Max(0f, QuickSong.ElapsedTime - QuickSong.StartTime);
            length = Mathf.Max(0f, QuickSong.EndTime - QuickSong.StartTime);
            picture = QuickSong.ValidData ? QuickSong.Icon : null;
            if (Time.unscaledTime > songAt)
            {
                songAt = Time.unscaledTime + 1f;
                bool wasRunning = QuickSong.Running;
                if (!QuickSong.EnsureServer())
                    return false;
                startedMusic |= !wasRunning;
                _ = QuickSong.UpdateDataAsync();
            }
            return QuickSong.Running && title != "Unknown";
        }

        public static void StopSong()
        {
            if (startedMusic && Manager.GetIndex("Media Integration")?.enabled != true)
                QuickSong.StopServer();
            startedMusic = false;
        }

        #endregion

        public static Shader UnlitShader => GameObj.FindShader("Universal Render Pipeline/Unlit");
        public static Shader SpriteShader => GameObj.FindShader("Sprites/Default");

        public static Texture2D TableTexture(string name) => iiMenu.Libraries.Core.Assets.LoadTextureFromURL($"{PluginInfo.ServerResourcePath}/Images/Tables/{name}.png", $"Images/Tables/{name}.png");

        // The maps only react to lights in zones where the game turned its own lights on
        public static void AddGameLight(Light light)
        {
            if (ManagerRegistry.GameLightingManager == null || !ManagerRegistry.GameLightingManager.IsDynamicLightingEnabled)
                return;

            GameLight gameLight = light.gameObject.AddComponent<GameLight>();
            gameLight.light = light;
        }

        public static Camera MakeCamera(string name, Transform parent, RenderTexture target)
        {
            Camera camera = new GameObject(name).AddComponent<Camera>();
            camera.enabled = false;
            LightingPass.plainCameras.Add(camera);
            Camera source = Frontend.Settings.TPC;
            if (source != null)
                camera.CopyFrom(source);
            camera.enabled = false;
            camera.transform.SetParent(parent, false);
            camera.transform.localPosition = Vector3.zero;
            camera.transform.localRotation = Quaternion.identity;
            camera.rect = new Rect(0f, 0f, 1f, 1f);
            camera.nearClipPlane = 0.02f;
            camera.stereoTargetEye = StereoTargetEyeMask.None;
            camera.targetTexture = target;
            UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            data.allowXRRendering = false;
            return camera;
        }

        public static void RemoveCamera(Camera camera)
        {
            if (camera == null)
                return;
            LightingPass.plainCameras.Remove(camera);
            Object.Destroy(camera.gameObject);
        }

        public static void StyleText(TMP_Text text, string content, bool translateText = true)
        {
            text.SafeSetFont(activeFont);
            text.SafeSetFontStyle(activeFontStyle);
            text.SafeSetText(Strings.FollowMenuSettings(content, translateText));
            FollowMenuSettings(text);
        }
    }
}
