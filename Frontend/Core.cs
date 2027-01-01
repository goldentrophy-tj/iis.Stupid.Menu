/*
 * ii's Stupid Menu  Frontend/Core.cs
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
using iiMenu.Frontend.Colors;
using iiMenu.Libraries.Audio;
using iiMenu.Libraries.Controls;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Entities;
using iiMenu.Libraries.Interface;
using iiMenu.Modules;
using iiMenu.Modules.Categories;
using iiMenu.Modules.Classes;
using MenuCircleLayout = iiMenu.Frontend.Classes.MenuCircleLayout;
using MenuRetroTheme = iiMenu.Frontend.Classes.MenuRetroTheme;
using RetroStyle = iiMenu.Frontend.Classes.RetroStyle;
using iiMenu.Patches.Voice;
using System;
using System.Runtime.CompilerServices;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore;
using UnityEngine.UI;
using UnityEngine.XR;
using static iiMenu.Extensions.Colors;
using static iiMenu.Extensions.GameObj;
using static iiMenu.Extensions.Random;
using static iiMenu.Extensions.Strings;
using static iiMenu.Frontend.Keyboard;
using static iiMenu.Frontend.Prompts;
using static iiMenu.Frontend.Settings;
using static iiMenu.Libraries.Audio.Sounds;
using static iiMenu.Libraries.Controls.Controllers;
using static iiMenu.Libraries.Core.Assets;
using static iiMenu.Libraries.Networking.Serialization;
using static iiMenu.Modules.Categories.Overpowered;
using static iiMenu.Modules.Classes.GunLibrary;
using static iiMenu.Modules.Manager;
using Audio = iiMenu.Modules.Categories.Sound.Audio;
using Random = UnityEngine.Random;
using Soundboard = iiMenu.Modules.Categories.Sound.Soundboard;

namespace iiMenu.Frontend
{
    public class Core : MonoBehaviour
    {
        public static bool UpdateFrame()
        {
            #region Controls
            try
            {
                Controllers.Poll();

                if (adaptiveButtons)
                {
                    switch (Controllers.GetLeftControllerType())
                    {
                        case Controllers.ControllerType.ValveIndex:
                            leftGrab = References.InputPoller?.leftControllerGripFloat > 0.75f;
                            break;
                        case Controllers.ControllerType.VIVE:
                            leftPrimary = leftJoystickClick;
                            break;
                    }

                    switch (Controllers.GetRightControllerType())
                    {
                        case Controllers.ControllerType.ValveIndex:
                            rightGrab = References.InputPoller?.rightControllerGripFloat > 0.75f;
                            break;
                        case Controllers.ControllerType.VIVE:
                            rightPrimary = rightJoystickClick;
                            break;
                    }
                }

                shouldBePC = !XRSettings.isDeviceActive;
                Libraries.Interface.ActionMenu.TakeInput();
                Modules.Classes.FortEmoteWheel.TakeInput();
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
            #endregion

            try
            {
                #region Menu Spawn Condition
                try
                {
                bool isKeyboardCondition = UI.IsKeyboardCondition();
                bool buttonCondition = VR.GetMenuButtonCondition();
                bool ringMenuOpen = ringMenu && VR.UpdateRingMenu(buttonCondition);

                if (toggleButton)
                {
                    if ((buttonCondition || isKeyboardCondition) && !toggleButtonHeld)
                    {
                        toggleButtonActive = !toggleButtonActive;
                        keyboardWithToggleButton = isKeyboardCondition;
                    }

                    toggleButtonHeld = buttonCondition || isKeyboardCondition;
                    buttonCondition = toggleButtonActive;
                    isKeyboardCondition = toggleButtonActive && keyboardWithToggleButton;
                }

                UI.SyncMenuModes(isKeyboardCondition);

                buttonCondition |= isKeyboardCondition;
                buttonCondition |= inTextInput;
                buttonCondition &= !Lockdown;

                if (watchMenu)
                    buttonCondition = isKeyboardCondition;

                if (barkMenu)
                    buttonCondition = isKeyboardCondition || barkMenuOpen;

                if (ringMenu)
                    buttonCondition = isKeyboardCondition || ringMenuOpen;

                buttonCondition = Libraries.Interface.ActionMenu.KeepMenu(buttonCondition);

                isMenuButtonHeld = buttonCondition;
                switch (buttonCondition)
                {
                    case true when menu == null:
                        OpenMenu();
                        break;
                    case false when menu != null:
                        CloseMenu();
                        break;
                }

                if (buttonCondition && menu != null)
                {
                    UI.ClickMenuOnPC();
                    if (menu != null)
                        RecenterMenu();
                }
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
                #endregion

                #region Get Camera
                try
                {
                    if (TPC == null)
                    {
                        try
                        {
                            TPC = GetObject("Player Objects/Third Person Camera/Shoulder Camera").GetComponent<Camera>();
                        }
                        catch
                        {
                            TPC = GetObject("Shoulder Camera").GetComponent<Camera>();
                        }
                    }
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
                #endregion

                #region Menu Animations
                try
                {
                if (fpsCountAverage)
                {
                    fpsAverageNumber *= 99f;
                    fpsAverageNumber += 1f / Time.unscaledDeltaTime;
                    fpsAverageNumber /= 100f;
                }
                else
                    fpsAverageNumber = 1f / Time.unscaledDeltaTime;

                if (Time.time > fpsAvgTime || !fpsCountTimed)
                {
                    lastDeltaTime = Mathf.Ceil(fpsAverageNumber);
                    fpsAvgTime = Time.time + 1f;
                }

                if (fpsCount != null)
                {
                    string textToSet = FpsLabelText();
                    if (hideTitle && !noPageNumber) textToSet += "      ";
                    if (disableFpsCounter) textToSet = "";
                    if (hideTitle && !noPageNumber) textToSet += "Page " + (pageNumber + 1);

                    fpsCount.text = Strings.FollowMenuSettings(textToSet, false);
                    FollowMenuSettings(fpsCount);
                }

                Libraries.Interface.ProfilePicture.SetActive(quickClock != null);

                Menu.RefreshQuickText();

                if (templateTitle != null && templateTitleBase != null)
                    templateTitle.text = templateTitleBase.Replace(templateTitleToken, lastDeltaTime.ToString());

                if (potatoTime != null)
                {
                    if (1f / Time.unscaledDeltaTime < 15f)
                    {
                        potatoTime += Time.unscaledDeltaTime;
                        if (potatoTime > 60f)
                        {
                            potatoTime = null;
                            Achievements.Unlock(new Achievements.Achievement
                            {
                                name = "Potato",
                                description = "Have 15 FPS for over a minute.",
                                icon = "Images/Achievements/potato.png"
                            });
                        }
                    }
                    else
                        potatoTime = 0f;
                }

                if (watermarkImage != null)
                    watermarkImage.rectTransform.localRotation = Quaternion.Euler(new Vector3(0f, 90f, 90f - (rockWatermark ? (Mathf.Sin(Time.time * 2f) * 10f) : 0f)));

                // A custom name with {tokens} (fps, time...) has to be refreshed while the menu is open.
                if (doCustomName && !animatedTitle && !annoyingMode && title != null && customMenuName.IndexOf('{') >= 0 && Time.time > nextCustomTitleUpdate)
                {
                    nextCustomTitleUpdate = Time.time + 0.25f;

                    string customTitle = Strings.FollowMenuSettings(FormatMenuName(customMenuName), false, true);
                    if (!noPageNumber)
                        customTitle += $" {Strings.Bracket("white", ((pageScrolling ? pageOffset : pageNumber) + 1).ToString())}";

                    if (customTitle != lastCustomTitle)
                    {
                        lastCustomTitle = customTitle;
                        title.text = customTitle;
                    }
                }

                if (animatedTitle && title != null)
                {
                    string targetString = doCustomName ? NoRichtextTags(FormatMenuName(customMenuName)) : templateResolvedName ?? "ii's Stupid Menu";
                    int length = (int)Mathf.PingPong(Time.time / 0.25f, targetString.Length + 1);
                    title.text = length > 0 ? targetString[..length] : "";
                }

                if ((templateQuirks & QuirkTitleFade) != 0 && title != null)
                    title.text = $"<alpha=#{(int)(255f * (0.5f + 0.5f * Mathf.Sin(Time.time * 2f))):X2}>" + NoRichtextTags(title.text);

                if (gradientTitle && title != null)
                    title.text = RichtextGradient(NoRichtextTags(title.text),
                        new[]
                        {
                            new GradientColorKey(BrightenColor(buttonColors[0].GetColor(0)), 0f),
                            new GradientColorKey(BrightenColor(buttonColors[0].GetColor(0), 0.95f), 0.5f),
                            new GradientColorKey(BrightenColor(buttonColors[0].GetColor(0)), 1f)
                        });

                if (keyboardInputObject != null)
                    keyboardInputObject.text = InputText();
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
                #endregion

                #region Menu Features
                try
                {

                foreach (WatchInfo watch in Watches)
                    watch?.Update();

                // Load projectiles
                ThrowableProjectiles.LoadProjectileCache();

                if (disorganized && Manager.CurrentCategoryName != "Main")
                {
                    Manager.CurrentCategoryName = "Main";
                    ReloadMenu();
                }

                if (longMenu && pageNumber != 0)
                {
                    pageNumber = 0;
                    ReloadMenu();
                }

                VR.UpdatePhysicalReference();

                if (themeType == 61)
                {
                    if (menu != null)
                    {
                        badAppleTime += Time.deltaTime;
                        badAppleTime %= 203f;
                    }

                    if (videoPlayer != null)
                    {
                        if (videoPlayer.isPlaying && menu == null)
                            videoPlayer.Stop();

                        if (!videoPlayer.isPlaying && menu != null && !string.IsNullOrEmpty(videoPlayer.url))
                            videoPlayer.Play();
                    }
                }
                else
                {
                    if (videoPlayer != null)
                    {
                        Destroy(videoPlayer.gameObject);
                        videoPlayer = null;
                    }
                }

                try
                {
                    if (GunSounds)
                    {
                        if (GunSpawned)
                        {
                            if (!lastGunSpawned)
                            {
                                AudioSource audioSource = SwapGunHand ? References.LocalRig.leftHandPlayer : References.LocalRig.rightHandPlayer;
                                audioSource.volume = buttonClickVolume / 10f;
                                LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Guns/grip-press.ogg", "Audio/Guns/grip-press.ogg", clip => SharedSounds.PlayOneShot(audioSource, clip, SharedSounds.Guns));
                            }

                            if (GetGunInput(true) && (!lastGunTrigger || (handAudioManager != null && !handAudioManager.GetComponent<AudioSource>().isPlaying)))
                            {
                                AudioSource audioSource = SwapGunHand ? References.LocalRig.leftHandPlayer : References.LocalRig.rightHandPlayer;
                                audioSource.volume = buttonClickVolume / 10f;
                                LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Guns/trigger-press.ogg", "Audio/Guns/trigger-press.ogg", clip => SharedSounds.PlayOneShot(audioSource, clip, SharedSounds.Guns));

                                LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Guns/trigger-hold.ogg", "Audio/Guns/trigger-hold.ogg", clip => { PlayHandAudio(clip, buttonClickVolume / 10f, SwapGunHand); SharedSounds.Share(handAudioManager.GetComponent<AudioSource>(), SharedSounds.Guns); });
                            }

                            if (!GetGunInput(true) && lastGunTrigger)
                            {
                                AudioSource audioSource = SwapGunHand ? References.LocalRig.leftHandPlayer : References.LocalRig.rightHandPlayer;
                                audioSource.volume = buttonClickVolume / 10f;
                                LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Guns/trigger-release.ogg", "Audio/Guns/trigger-release.ogg", clip => SharedSounds.PlayOneShot(audioSource, clip, SharedSounds.Guns));

                                handAudioManager?.GetComponent<AudioSource>().Stop();
                            }
                        }
                        else
                        {
                            if (lastGunSpawned)
                            {
                                AudioSource audioSource = SwapGunHand ? References.LocalRig.leftHandPlayer : References.LocalRig.rightHandPlayer;
                                audioSource.volume = buttonClickVolume / 10f;
                                LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Guns/grip-release.ogg", "Audio/Guns/grip-release.ogg", clip => SharedSounds.PlayOneShot(audioSource, clip, SharedSounds.Guns));
                            }

                            if (handAudioManager != null && handAudioManager.GetComponent<AudioSource>().isPlaying)
                            {
                                handAudioManager.GetComponent<AudioSource>().Stop();

                                AudioSource audioSource = SwapGunHand ? References.LocalRig.leftHandPlayer : References.LocalRig.rightHandPlayer;
                                audioSource.volume = buttonClickVolume / 10f;
                                LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Guns/trigger-release.ogg", "Audio/Guns/trigger-release.ogg", clip => SharedSounds.PlayOneShot(audioSource, clip, SharedSounds.Guns));
                            }
                        }

                        lastGunSpawned = GunSpawned;
                        lastGunTrigger = GetGunInput(true);
                    }
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }

                try
                {
                    if (GunVibrations)
                    {
                        if (GunSpawned)
                        {
                            if (!lastGunSpawnedVibration)
                                References.Tagger.StartVibration(SwapGunHand, References.Tagger.tagHapticStrength / 2f, 0.05f);

                            if (GetGunInput(true))
                                References.Tagger.StartVibration(SwapGunHand, References.Tagger.tagHapticStrength / 2f, References.Tagger.tagHapticDuration / 2f);
                        }
                        else
                        {
                            if (lastGunSpawnedVibration)
                                References.Tagger.StartVibration(SwapGunHand, References.Tagger.tagHapticStrength / 2f, 0.015f);
                        }

                        lastGunSpawnedVibration = GunSpawned;
                    }
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }

                GunSpawned = false;

                UpdateKeyboard();

                if (annoyingMode)
                {
                    CustomBoards.BoardMaterial.color = new Color32(226, 74, 44, 255);
                    int randomChance = Random.Range(1, 400);
                    if (randomChance == 21)
                    {
                        References.LocalRig.PlayHandTapLocal(84, true, 0.4f);
                        References.LocalRig.PlayHandTapLocal(84, false, 0.4f);
                        Notifications.SendFormat("#FF00FF", "FUN FACT", "" + facts[Random.Range(0, facts.Length - 1)] + "");
                    }
                }

                if (Networking.InRoom)
                {
                    if (partyKickReconnecting)
                    {
                        partyLastCode = null;
                        partyKickReconnecting = false;
                        Notifications.SendFormat("green", "SUCCESS", "Successfully " + (waitForPlayerJoin ? "banned" : "kicked") + " " + amountPartying + " party member.");
                        ManagerRegistry.FriendshipGroupDetection.LeaveParty();
                    }
                    else
                    {
                        if (partyLastCode != null && Time.time > partyTime && (!waitForPlayerJoin || PhotonNetwork.PlayerListOthers.Length > 0))
                        {
                            if (Manager.GetIndex("Rejoin on Kick").enabled)
                            {
                                Logs.Log("Attempting rejoin");
                                ManagerRegistry.NetworkSystem.ReturnToSinglePlayer();
                                partyKickReconnecting = true;
                            }
                            else
                            {
                                Notifications.SendFormat("green", "SUCCESS", "Successfully " + (waitForPlayerJoin ? "banned" : "kicked") + " " + amountPartying + " party member.");
                                partyKickReconnecting = false;
                                partyLastCode = null;
                            }
                        }
                    }
                }
                else
                {
                    if (partyKickReconnecting)
                    {
                        if (partyLastCode != null && Time.time > partyTime && (!waitForPlayerJoin || PhotonNetwork.PlayerListOthers.Length > 0))
                        {
                            Logs.Log("Attempting rejoin");
                            Libraries.Networking.Rooms.JoinRoom(partyLastCode);
                            partyTime = Time.time + Important.reconnectDelay;
                        }
                    }
                }

                try
                {
                    // Set every frame since each room brings the game's value back, the setter ignores no change
                    var recorder = ManagerRegistry.NetworkSystem.VoiceConnection?.PrimaryRecorder;
                    if (recorder != null)
                        recorder.VoiceDetectionThreshold = Modules.Categories.Sound.Microphone.voiceThreshold;

                    if (!VoiceRecorder.enabled)
                    {
                        if (Audio.AudioIsPlaying)
                        {
                            if (Time.time > Audio.RecoverTime)
                            {
                                Audio.StopAllSounds();
                            }
                        }
                    }
                    else if (VoiceRecorder.enabled)
                    {
                        Voices voices = Voices.Get();
                        bool enabled = voices.Pitch != 1f;
                        foreach (string key in voices.PostProcessors.Keys)
                            enabled |= key != Modules.Categories.Sound.Microphone.VoiceJammerProcessor;
                        if (!Soundboard.disableLocalSoundboard)
                        {
                            var clips = voices.AudioClips;
                            for (int i = 0; i < clips.Count; i++)
                                enabled |= !clips[i].PlaysLocally && !clips[i].BotsOnly;
                        }

                        // Checked against the recorder, since other mods turn echo off behind our back
                        var primaryRecorder = ManagerRegistry.NetworkSystem.VoiceConnection?.PrimaryRecorder;
                        if (primaryRecorder != null && (enabled ? !primaryRecorder.DebugEchoMode : toggleDebugEchoMode))
                        {
                            primaryRecorder.DebugEchoMode = enabled;
                            toggleDebugEchoMode = enabled;
                        }

                        // Voice detection cuts out the quiet parts of music, and the game turns it back on with every room
                        bool media = Voices.Get().PostProcessors.ContainsKey("Media") || Modules.Categories.Sound.Microphone.FaceTracking.Sending;
                        if (primaryRecorder != null && (media ? primaryRecorder.VoiceDetection : voiceDetectionOff))
                        {
                            primaryRecorder.VoiceDetection = !media;
                            voiceDetectionOff = media;
                        }
                    }
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }

                if (CurrentPrompt != null && CurrentPrompt.IsText && !inTextInput)
                    Modules.Categories.Settings.SpawnKeyboard();

                // Yes/No prompts: Enter accepts, Escape declines (or accepts when there is only an OK button). Text prompts already read these keys in the keyboard.
                if (menu != null && CurrentPrompt != null && !CurrentPrompt.IsText && !inTextInput && Time.frameCount != Prompts.fieldClosedFrame)
                {
                    var pressed = UnityEngine.InputSystem.Keyboard.current;
                    if (pressed != null)
                    {
                        if (pressed.enterKey.wasPressedThisFrame || pressed.numpadEnterKey.wasPressedThisFrame)
                            Toggle("PromptOption0");
                        else if (pressed.escapeKey.wasPressedThisFrame)
                            Toggle("PromptOption" + (CurrentPrompt.Options.Length - 1));
                    }
                }
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
                #endregion

                #region Menu Navigation Features
                try
                {
                if (menu != null)
                {
                    if (pageButtonType == 3 || pageButtonType == 4)
                    {
                        bool previousButton = pageButtonType == 3 ? leftGrab : leftTrigger > 0.5f;
                        bool nextButton = pageButtonType == 3 ? rightGrab : rightTrigger > 0.5f;

                        if (Time.time > pageButtonChangeDelay)
                        {
                            if (previousButton)
                            {
                                pageButtonChangeDelay = Time.time + 0.2f;
                                if (exclusivePageSounds || (!string.IsNullOrEmpty(Sounds.DefaultSoundpack) && Sounds.DefaultSoundpack != "None"))
                                    Sounds.Play("Previous");
                                else
                                    Sounds.Play("Button");
                                Toggle("PreviousPage");
                            }

                            if (nextButton)
                            {
                                pageButtonChangeDelay = Time.time + 0.2f;
                                if (exclusivePageSounds || (!string.IsNullOrEmpty(Sounds.DefaultSoundpack) && Sounds.DefaultSoundpack != "None"))
                                    Sounds.Play("Next");
                                else
                                    Sounds.Play("Button");
                                Toggle("NextPage");
                            }
                        }

                        if (!previousButton && !nextButton)
                            pageButtonChangeDelay = -1f;
                    }
                }

                VR.UpdateJoystickMenu();

                VR.UpdateBarkMenu();

                if (pageScrolling)
                {
                    bool shouldReload = false;
                    if (pageNumber != 0)
                    {
                        pageNumber = 0;
                        shouldReload = true;
                    }

                    Vector2 js = rightHand ? leftJoystick : rightJoystick;
                    int scrollStep = TilesActive ? TileColumns : Menu.QuickActive ? DoubleMenuActive ? 6 : 3 : 1;
                    if (Time.time > scrollDelay)
                    {
                        if (js.y > 0.5f)
                        {
                            pageOffset = Mathf.Clamp(pageOffset - scrollStep, 0, DisplayedItemCount - MenuPageSpan);

                            shouldReload = true;
                            scrollDelay = Time.time + 0.1f;
                        }

                        if (js.y < -0.5f)
                        {
                            pageOffset = Mathf.Clamp(pageOffset + scrollStep, 0, DisplayedItemCount - MenuPageSpan);

                            shouldReload = true;
                            scrollDelay = Time.time + 0.1f;
                        }
                    }

                    if (shouldReload)
                        ReloadMenu();
                }

                VR.UpdateWatchMenu();
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
                #endregion

                #region Preferences
                try
                {
                Preferences.RetryLoad();

                Preferences.BackupPeriodically();
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
                #endregion

                #region Ghostview
                try
                {
                try
                {
                    if (!legacyGhostview && GhostRig == null)
                    {
                        GameObject ghostRigHolder = new GameObject("ghostRigHolder");
                        ghostRigHolder.SetActive(false);

                        GhostRig = Instantiate(References.LocalRig, References.Player.transform.position, References.Player.transform.rotation, ghostRigHolder.transform);
                        GhostRig.headBodyOffset = Vector3.zero;

                        GhostRig.gameObject.SetActive(false);
                        GhostRig.transform.SetParent(References.LocalRig.transform.parent);

                        Destroy(ghostRigHolder);

                        foreach (AudioSource slideAudio in GhostRig.GetComponentsInChildren<AudioSource>(true))
                        {
                            if (slideAudio.name == "SlideAudio")
                                slideAudio.gameObject.SetActive(false);
                        }

                        foreach (TagEffects.IHandEffectsTrigger highFive in GhostRig.GetComponentsInChildren<TagEffects.IHandEffectsTrigger>(true))
                        {
                            if (highFive is Behaviour trigger)
                                trigger.enabled = false;
                        }

                        if (GhostRig.TryGetComponent(out OwnershipGaurd ownershipGuard))
                            ownershipGuard.enabled = false;

                        Mesh ghostMesh = Instantiate(GhostRig.mainSkin.sharedMesh);
                        ghostMesh.colors32 = Enumerable.Repeat((Color32)Color.white, ghostMesh.vertexCount).ToArray();
                        GhostRig.mainSkin.sharedMesh = ghostMesh;

                        GhostRig.transform.position = Vector3.one * float.MaxValue;
                    }

                    if (GhostMaterial == null)
                        GhostMaterial = new Material(GameObj.FindShader("GUI/Text Shader"));

                    if (legacyGhostViewLeft == null)
                    {
                        legacyGhostViewLeft = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        Destroy(legacyGhostViewLeft.GetComponent<SphereCollider>());

                        legacyGhostViewLeft.transform.localScale = new Vector3(0.1f, 0.1f, 0.1f);
                    }

                    if (legacyGhostViewRight == null)
                    {
                        legacyGhostViewRight = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        Destroy(legacyGhostViewRight.GetComponent<SphereCollider>());

                        legacyGhostViewRight.transform.localScale = new Vector3(0.1f, 0.1f, 0.1f);
                    }

                    if ((!References.LocalRig.enabled || ghostException) && !disableGhostview && !HumanRig.HeldUp && !LucyGhost.Enabled)
                    {
                        Color color = Manager.GetIndex("Swap Ghostview Colors").enabled ? buttonColors[1].GetCurrentColor() : backgroundColor.GetCurrentColor();

                        if (legacyGhostview)
                        {
                            if (GhostRig != null && GhostRig.gameObject.activeSelf)
                            {
                                GhostRig.gameObject.SetActive(false);
                                GhostRig.transform.position = Vector3.one * float.MaxValue;
                            }

                            legacyGhostViewLeft.SetActive(true);
                            legacyGhostViewLeft.transform.position = Controllers.GetTrueLeftHand().position;
                            legacyGhostViewLeft.GetComponent<Renderer>().material.color = color;

                            legacyGhostViewRight.SetActive(true);
                            legacyGhostViewRight.transform.position = Controllers.GetTrueRightHand().position;
                            legacyGhostViewRight.GetComponent<Renderer>().material.color = color;
                        }
                        else
                        {
                            if (legacyGhostViewLeft != null && legacyGhostViewLeft.activeSelf)
                                legacyGhostViewLeft.SetActive(false);
                            if (legacyGhostViewRight != null && legacyGhostViewRight.activeSelf)
                                legacyGhostViewRight.SetActive(false);

                            GhostRig.gameObject.SetActive(true);

                            Color ghm = color;
                            ghm.a = 0.5f;

                            GhostMaterial.color = ghm;
                            GhostRig.mainSkin.material = GhostMaterial;
                        }
                    }
                    else
                    {
                        if (GhostRig != null && GhostRig.gameObject.activeSelf)
                        {
                            GhostRig.gameObject.SetActive(false);
                            GhostRig.transform.position = Vector3.one * float.MaxValue;
                        }

                        if (legacyGhostViewLeft != null)
                            legacyGhostViewLeft.SetActive(false);
                        if (legacyGhostViewRight != null)
                            legacyGhostViewRight.SetActive(false);
                    }
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
                #endregion

                #region Miscellaneous
                try
                {
                frameCount++;
                playTime += Time.unscaledDeltaTime;

                if (Modules.Categories.Settings.TutorialObject != null)
                    Modules.Categories.Settings.UpdateTutorial();

                ServerPos = ServerPos == Vector3.zero ? ServerSyncPos : Vector3.Lerp(ServerPos, References.LocalRig.SanitizeVector3(ServerSyncPos), References.LocalRig.lerpValueBody * 0.66f);
                ServerLeftHandPos = ServerLeftHandPos == Vector3.zero ? ServerSyncLeftHandPos : Vector3.Lerp(ServerLeftHandPos, References.LocalRig.SanitizeVector3(ServerSyncLeftHandPos), References.LocalRig.lerpValueBody);
                ServerRightHandPos = ServerRightHandPos == Vector3.zero ? ServerSyncRightHandPos : Vector3.Lerp(ServerRightHandPos, References.LocalRig.SanitizeVector3(ServerSyncRightHandPos), References.LocalRig.lerpValueBody);
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
                #endregion

                #region Mod Bindings
                try
                {
                try
                {
                    Inputs["A"] = rightPrimary;
                    Inputs["B"] = rightSecondary;
                    Inputs["X"] = leftPrimary;
                    Inputs["Y"] = leftSecondary;
                    Inputs["LG"] = leftGrab;
                    Inputs["RG"] = rightGrab;
                    Inputs["LT"] = leftTrigger > 0.5f;
                    Inputs["RT"] = rightTrigger > 0.5f;
                    Inputs["LJ"] = leftJoystickClick;
                    Inputs["RJ"] = rightJoystickClick;

                    foreach (KeyValuePair<string, List<string>> binding in ModBindings)
                    {
                        string bindInput = binding.Key;
                        List<string> boundMods = binding.Value;

                        if (boundMods.Count <= 0) continue;
                        bool bindValue = Inputs[bindInput];
                        Manager.toggledByBind = true;
                        foreach (string modName in boundMods)
                        {
                            Module buttonInfo = Manager.GetIndex(modName);
                            if (buttonInfo == null) continue;
                            buttonInfo.customBind = bindInput;

                            if (ToggleBindings || !buttonInfo.isTogglable)
                            {
                                if (bindValue && !BindStates[bindInput])
                                    Toggle(modName, true, true);
                            }

                            if (ToggleBindings) continue;
                            if ((bindValue && !buttonInfo.enabled) || (!bindValue && buttonInfo.enabled))
                                Toggle(modName, true, true);
                        }

                        Manager.toggledByBind = false;
                        BindStates[bindInput] = bindValue;
                    }
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
                #endregion

                #region Visual Clean Up
                try
                {
                try
                {
                    Visual.ClearLinePool();
                    Visual.ClearNameTagPool();

                    if (GunPointer != null)
                    {
                        if (!GunPointer.activeSelf)
                            Destroy(GunPointer);
                        else
                            GunPointer.SetActive(false);
                    }

                    if (GunLine != null)
                    {
                        if (!GunLine.gameObject.activeSelf)
                        {
                            Destroy(GunLine.gameObject);
                            GunLine = null;
                        }
                        else
                            GunLine.gameObject.SetActive(false);
                    }

                    List<(long, float, PrimitiveType)> toRemoveVisualize = null;
                    foreach (KeyValuePair<(long, float, PrimitiveType), GameObject> key in Visual.visualizePool)
                    {
                        if (!key.Value.activeSelf)
                        {
                            (toRemoveVisualize ??= new List<(long, float, PrimitiveType)>()).Add(key.Key);
                            Destroy(key.Value);
                        }
                        else
                            key.Value.SetActive(false);
                    }
                    if (toRemoveVisualize != null)
                        foreach (var item in toRemoveVisualize)
                            Visual.visualizePool.Remove(item);

                    List<string> toRemoveLabel = null;
                    foreach (KeyValuePair<string, GameObject> label in Visual.labelDictionary)
                    {
                        if (!label.Value.activeSelf)
                        {
                            (toRemoveLabel ??= new List<string>()).Add(label.Key);
                            Destroy(label.Value);
                        }
                        else
                            label.Value.SetActive(false);
                    }

                    if (toRemoveLabel != null)
                        foreach (string item in toRemoveLabel)
                            Visual.labelDictionary.Remove(item);
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
                #endregion

                return true;
            }
            catch (Exception exc)
            {
                Logs.LogError($"Error with prefix at {exc.StackTrace}: {exc.Message}");
                return false;
            }
        }

        private static Texture2D FlipHorizontally(Texture2D source)
        {
            int width = source.width, height = source.height;
            Color32[] pixels = source.GetPixels32();

            for (int y = 0; y < height; y++)
                System.Array.Reverse(pixels, y * width, width);

            Texture2D flipped = new Texture2D(width, height, source.format, false);
            flipped.SetPixels32(pixels);
            flipped.Apply();
            return flipped;
        }

        private static TMP_SpriteAsset buttonSpriteSheet;
        public static TMP_SpriteAsset ButtonSpriteSheet
        {
            get
            {
                if (buttonSpriteSheet != null) return buttonSpriteSheet;
                buttonSpriteSheet = ScriptableObject.CreateInstance<TMP_SpriteAsset>();
                buttonSpriteSheet.name = "iiMenu_SpriteSheet";

                var textureList = new List<Texture2D>();
                var spriteDataList = new List<(string name, int index)>();

                void AddSprite(string name, Texture2D tex)
                {
                    spriteDataList.Add((name, textureList.Count));
                    textureList.Add(tex);
                }

                AddSprite("Favorite", LoadTextureFromResource($"{PluginInfo.ClientResourcePath}.favorite.png"));
                AddSprite("Folder", LoadTextureFromResource($"{PluginInfo.ClientResourcePath}.folder.png"));

                for (int i = 1; i <= 3; i++)
                {
                    Texture2D arrow = LoadTextureFromResource($"{PluginInfo.ClientResourcePath}.page{i}.png");
                    AddSprite("Left" + i, arrow);
                    AddSprite("Right" + i, FlipHorizontally(arrow));
                }

                int maxSize = 512;
                Texture2D spriteSheet = new Texture2D(maxSize, maxSize);
                Rect[] rects = spriteSheet.PackTextures(textureList.ToArray(), 2, maxSize);

                buttonSpriteSheet.spriteSheet = spriteSheet;
                buttonSpriteSheet.material = new Material(GameObj.FindShader("TextMeshPro/Sprite"))
                {
                    mainTexture = spriteSheet
                };

                buttonSpriteSheet.spriteInfoList = new List<TMP_Sprite>();
                Traverse.Create(buttonSpriteSheet).Field("m_Version").SetValue("1.1.0");

                buttonSpriteSheet.spriteGlyphTable.Clear();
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
                    buttonSpriteSheet.spriteGlyphTable.Add(glyph);
                }

                buttonSpriteSheet.spriteCharacterTable.Clear();
                for (int i = 0; i < spriteDataList.Count; i++)
                {
                    var (name, _) = spriteDataList[i];

                    var character = new TMP_SpriteCharacter(0xFFFE, buttonSpriteSheet.spriteGlyphTable[i])
                    {
                        name = name,
                        scale = 1f,
                        glyphIndex = (uint)i
                    };
                    buttonSpriteSheet.spriteCharacterTable.Add(character);
                }

                buttonSpriteSheet.UpdateLookupTables();
                return buttonSpriteSheet;
            }
        }

        public static readonly string[] PointerShapeNames = { "Sphere", "Cube", "Capsule", "Cylinder" };
        private static readonly PrimitiveType[] PointerShapes = { PrimitiveType.Sphere, PrimitiveType.Cube, PrimitiveType.Capsule, PrimitiveType.Cylinder };
        private static readonly Mesh[] pointerMeshes = new Mesh[4];
        public static int pointerShape;
        public static float pointerSize = 1f;

        public static void ApplyPointerShape(int index)
        {
            pointerShape = Mathf.Clamp(index, 0, PointerShapes.Length - 1);
            ApplyPointerLook();
        }

        public static void ApplyPointerSize(int tenths)
        {
            pointerSize = tenths / 10f;
            ApplyPointerLook();
        }

        // The sphere collider stays so the trigger behaves the same, only the mesh and scale change
        private static void ApplyPointerLook()
        {
            if (reference == null) return;

            if (pointerMeshes[pointerShape] == null)
            {
                GameObject probe = GameObject.CreatePrimitive(PointerShapes[pointerShape]);
                pointerMeshes[pointerShape] = probe.GetComponent<MeshFilter>().sharedMesh;
                Destroy(probe);
            }

            reference.GetComponent<MeshFilter>().sharedMesh = pointerMeshes[pointerShape];
            reference.transform.localScale = (pointerShape >= 2 ? new Vector3(1f, 0.5f, 1f) : Vector3.one) * (0.01f * pointerSize);
        }

        public static void CreateReference(bool? rightHandOverride = null)
        {
            reference = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            reference.transform.parent = rightHandOverride ?? VR.UsesRightHand() ? References.LeftHand : References.RightHand;
            reference.transform.localPosition = pointerOffset;
            buttonCollider = reference.GetComponent<SphereCollider>();
            ApplyPointerLook();

            if (hidePointer)
                reference.GetComponent<Renderer>().enabled = false;
            else
            {
                ObjectColors colorChanger = reference.AddComponent<ObjectColors>();
                colorChanger.colors = backgroundColor;
            }
        }
        private static readonly System.Text.RegularExpressions.Regex menuNameToken = new System.Text.RegularExpressions.Regex(@"\{(\w+)\}");
        private static float nextCustomTitleUpdate;
        private static string lastCustomTitle;

        /// <summary>
        /// Fills the {tokens} in the Custom Menu Name: page, pages, fps, category, time, ping, players, room, mods, enabled, version, name.
        /// Unknown tokens are left as typed, so a stray brace never breaks the title (unlike string.Format).
        /// </summary>
        public static string FormatMenuName(string template)
        {
            if (string.IsNullOrEmpty(template) || template.IndexOf('{') < 0)
                return template;

            return menuNameToken.Replace(template, match =>
            {
                switch (match.Groups[1].Value.ToLowerInvariant())
                {
                    case "page": return ((pageScrolling ? pageOffset : pageNumber) + 1).ToString();
                    case "pages": return (Manager.LastPage + 1).ToString();
                    case "fps": return ((int)lastDeltaTime).ToString();
                    case "category": return Manager.CurrentCategoryName;
                    case "time": return DateTime.Now.ToString("h:mm tt");
                    case "ping": return PhotonNetwork.GetPing().ToString();
                    case "players": return (PhotonNetwork.InRoom ? PhotonNetwork.CurrentRoom.PlayerCount : 0).ToString();
                    case "room": return PhotonNetwork.InRoom ? PhotonNetwork.CurrentRoom.Name : "Offline";
                    case "mods": return (fullModAmount ?? 0).ToString();
                    case "enabled": return Manager.modules.Values.Sum(list => list.Count(mod => mod.enabled)).ToString();
                    case "version": return PluginInfo.Version;
                    case "name": return PhotonNetwork.LocalPlayer?.NickName ?? "";
                    default: return match.Value;
                }
            });
        }

        // The text of the FPS (or frametime) label, with the ping on its right when Ping Counter is on.
        public static string FpsLabelText()
        {
            string text = ftCount ? $"FT: {Mathf.Floor(1f / lastDeltaTime * 10000f) / 10f} ms" : $"FPS: {lastDeltaTime}";

            if (pingCount)
                text += $" | Ping: {(PhotonNetwork.IsConnected ? PhotonNetwork.GetPing().ToString() : "N/A")}";

            string beta = "";
            if ((templateQuirks & QuirkLeftRows) != 0)
            {
#if DEBUG
                bool isBeta = true;
#else
                bool isBeta = PluginInfo.BetaBuild;
#endif
                if (isBeta)
                    beta = "      " + SpanGradient("Beta", new[] { new GradientColorKey(new Color(1f, 0.1f, 0.1f), 0f), new GradientColorKey(new Color(1f, 0.75f, 0f), 0.34f), new GradientColorKey(new Color(0.2f, 1f, 0.3f), 0.67f), new GradientColorKey(new Color(0.2f, 0.7f, 1f), 1f) });
            }

            return templateSubtitle != null ? templateSubtitle.Replace("{fps}", text + beta).Replace("{p1}", ((pageScrolling ? pageOffset : pageNumber) + 1).ToString()) : text;
        }

        public static Module[] GetModules()
        {
            IEnumerable<Module> result;

            if (isSearching)
                result = SearchModules().Where(b => (!b.detected || allowDetected) && (!b.legacy || allowLegacy));
            else switch (Manager.CurrentCategoryName)
                {
                    case "Main": result = Manager.modules[Manager.CurrentCategoryName].Where(b => !skipButtons.Contains(b.name)); break;
                    case "Favorite Mods": result = Manager.FavoriteRows(); break;
                    case "New Mods":
                        string newIndicator = $" {Bracket("green", "New")}";
                        result = Manager.modules["New Mods"].Concat(
                            Manager.modules.Where(category => category.Key != "Main" && category.Key != "New Mods")
                                .SelectMany(category => category.Value)
                                .Where(b => !b.label && !b.name.StartsWith("Exit ") &&
                                    b.displayName != null && b.displayName.Contains(newIndicator) &&
                                    (!b.detected || allowDetected) && (!b.legacy || allowLegacy))
                                .Distinct());
                        break;
                    case "Enabled Mods":
                    case "Enabled Settings":
                        result = Manager.GetEnabledRows(Manager.CurrentCategoryName);
                        break;
                    default: result = Manager.modules[Manager.CurrentCategoryName]; break;
                }
            result = result.Where(b => b != null);
#if LEGAL || LEGAL_DEBUG
result = result.Where(b => b.legal || b.label);
#endif
            if (!isSearching && Manager.GetIndex("Alphabetize Menu")?.enabled == true)
                result = result.OrderBy(b => (b.RenderName).ClearTags());
            return result.ToArray();
        }

        private static Vector3? recenterPosition;
        private static Quaternion? recenterRotation;
        public static void RecenterMenu()
        {
            bool isKeyboardCondition = UI.IsKeyboardCondition() || UI.IsKeyboardToggled;
            GameObject placedMenu = menu;
            if (clickGUI)
            {
                if (recenterPosition == null || Vector3.Distance(recenterPosition.Value, References.BodyCollider.transform.TransformPoint(new Vector3(0f, 0f, 1.5f))) > 1f)
                {
                    menu.transform.position = References.BodyCollider.transform.TransformPoint(new Vector3(0f, 0f, 1.5f));
                    menu.transform.position = new Vector3(menu.transform.position.x, References.HeadCollider.transform.position.y + 0.15f, menu.transform.position.z);
                    menu.transform.LookAt(References.BodyCollider.transform);
                    menu.transform.rotation = Quaternion.Euler(0f, menu.transform.eulerAngles.y + 180f, 0f);

                    recenterPosition = menu.transform.position;
                    recenterRotation = menu.transform.rotation;
                }

                menu.transform.position = clickGUI && !XRSettings.isDeviceActive ? Vector3.zero : recenterPosition.Value;
                menu.transform.rotation = clickGUI && !XRSettings.isDeviceActive ? Quaternion.identity : (recenterRotation ?? menu.transform.rotation);
            }
            else
                VR.PositionMenu();
            try
            {
                VR.PositionMenuForKeyboard();
                UI.PositionMenuOnPC(isKeyboardCondition);

                VR.HoldPhysicalMenu();
            }
            catch (Exception e)
            {
                Logs.LogError($"Menu positioning failed: {e}");
            }

            if (menu != placedMenu || menu == null)
                return;

            if (smoothMenuPosition)
            {
                smoothTargetPosition = smoothTargetPosition == Vector3.zero ? menu.transform.position : Vector3.Lerp(smoothTargetPosition, menu.transform.position, Time.deltaTime * 10f);

                menu.transform.position = smoothTargetPosition;
            }

            if (smoothMenuRotation)
            {
                smoothTargetRotation = smoothTargetRotation == Quaternion.identity ? menu.transform.rotation : Quaternion.Lerp(smoothTargetRotation, menu.transform.rotation, Time.deltaTime * 10f);

                menu.transform.rotation = smoothTargetRotation;
            }

            // Swirl animation: spin the menu around the axis its face points along.
            if (menuSwirlAngle != 0f)
                menu.transform.rotation *= Quaternion.Euler(menuSwirlAngle, 0f, 0f);

            if (menuLayout != null)
                menu.transform.rotation *= Quaternion.Inverse(MenuLayoutRotation);

        }

        private static int menuOpenCount;

        public static event Action OnMenuOpened;
        public static void OpenMenu()
        {
            try
            {
                OnMenuOpened?.Invoke();
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }

            if (dynamicSounds)
                GuardedOpen(PlayOpenSound);

            if (Menu.CreateMenu() == null) return;

            GuardedOpen(PromptFirstLaunch);

            if (dynamicAnimations)
                GuardedOpen(StartGrow);

            if (particleSpawnEffect)
                GuardedOpen(SpawnOpenParticles);

            GuardedOpen(CountMenuOpen);

            if (!joystickMenu && reference == null)
                GuardedOpen(() => CreateReference());

            /*
             * whos is this
             * 
             * if (Random.Range(0, 1000) != 0 || prompts.Any(prompt => prompt.Message == TokenPromptMessage)) return;

            GameObject music = null;
            try
            {
                PromptSingle(TokenPromptMessage);
                PromptData tokenPrompt = prompts[prompts.Count - 1];
                if (CurrentPrompt != tokenPrompt)
                {
                    prompts.RemoveAt(prompts.Count - 1);
                    prompts.Insert(0, tokenPrompt);
                    ReloadMenu();
                }

                music = new GameObject("ii Token Carol");
                AudioSource source = music.AddComponent<AudioSource>();
                source.loop = true;
                source.volume = Mathf.Clamp01(buttonClickVolume / 10f);
                tokenPrompt.AcceptAction = source.Stop;

                const string clipPath = "Sounds/Carol.ogg";
                string path = System.IO.Path.Combine(Files.GetGamePath(), PluginInfo.BaseDirectory, clipPath);
                if (!System.IO.File.Exists(path))
                {
                    System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
                    using var stream = typeof(Core).Assembly.GetManifestResourceStream("iiMenu.Resources.Server.Audio.Mods.Fun.Soundboard.Sounds.carol.ogg");
                    using var file = System.IO.File.Create(path);
                    stream.CopyTo(file);
                }

                LoadSoundFromFile(clipPath, clip =>
                {
                    if (clip == null || source == null || CurrentPrompt != tokenPrompt) return;
                    source.clip = clip;
                    source.Play();
                });

                while (CurrentPrompt == tokenPrompt && music != null)
                    await System.Threading.Tasks.Task.Yield();
            }
            catch (Exception error) { Logs.Debug(error); }
            finally
            {
                if (music != null) Destroy(music);
            }*/
        }

        private static void GuardedOpen(Action step)
        {
            try { step(); }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void PlayOpenSound() =>
            Sounds.Play(Sounds.DefaultSounds["Open"], global: true, vibrate: false);

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void StartGrow() =>
            Coroutines.instance.StartCoroutine(GrowCoroutine());

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void PromptFirstLaunch()
        {
            if (!Bootstrapper.FirstLaunch || askedTutorial)
                return;

            askedTutorial = true;

            string[] otherMenus = Preferences.FindExternalMenus();
            if (otherMenus.Length > 0)
                Prompt($"Settings from {string.Join(" and ", otherMenus)} were found. Would you like to migrate your enabled mods and layout settings to this menu?", ("Yes", Preferences.ImportExternal), ("No", null));

            Prompt("Would you like to enable Menu Networking? Other menu users in your room will be able to see that you have the menu, its version, and a copy of your open menu (page, category, buttons, colors and layout) on your hand. You can turn it off any time in Menu Settings.", ("Yes", () => Manager.Toggle("Menu Networking", true)), ("No", null));
            Prompt("It seems like this is your first time using the menu. Would you like to watch a quick tutorial to get to know how to use it?", ("Yes", Modules.Categories.Settings.ShowTutorial), ("No", null));
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void SpawnOpenParticles()
        {
            for (int i = 0; i < 25; i++)
            {
                GameObject Particle = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Particle.transform.position = menu.transform.position;
                Particle.transform.localScale = Vector3.one * (0.025f * (scaleWithPlayer ? References.Player.scale : 1f));
                Particle.AddComponent<CustomParticle>();
                Destroy(Particle.GetComponent<Collider>());
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void CountMenuOpen()
        {
            menuOpenCount++;
            if (menuOpenCount == 100)
                Achievements.Unlock(new Achievements.Achievement
                {
                    name = "Persistent",
                    description = "Open the menu 100 times.",
                    icon = "Images/Achievements/persistent.png"
                });
        }

        public static event Action OnMenuClosed;
        private static bool askedTutorial;
        public static void CloseMenu()
        {
            try
            {
                OnMenuClosed?.Invoke();
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }

            GetObject("Shoulder Camera")?.transform.Find("CM vcam1").gameObject.SetActive(true);
            if (dynamicSounds)
                Sounds.Play(Sounds.DefaultSounds["Close"], global: true, vibrate: false);

            try
            {
                if ((isOnPC || keyboardWithToggleButton || isKeyboardPc) && TPC != null && TPC.transform.parent.gameObject.name.Contains("CameraTablet"))
                {
                    isOnPC = false;
                    TPC.transform.position = TPC.transform.parent.position;
                    TPC.transform.rotation = TPC.transform.parent.rotation;
                }
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }

            promptVideoPlayer?.Stop();

            smoothTargetPosition = Vector3.zero;
            smoothTargetRotation = Quaternion.identity;

            recenterPosition = null;

            if (!dynamicAnimations || explodeMenu)
            {
                if (!dropOnRemove || clickGUI)
                {
                    Destroy(menu);
                    menu = null;

                    Destroy(reference);
                    reference = null;

                    return;
                }

                if (explodeMenu)
                {
                    try
                    {
                        if (dynamicSounds)
                            LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Menu/explosion.ogg", "Audio/Menu/explosion.ogg", clip => Play2DAudio(clip, buttonClickVolume / 10f));

                        foreach (GameObject gameObject in menuLayout.Children().Select(transform => transform.gameObject))
                        {
                            gameObject.transform.SetParent(null, true);
                            Rigidbody comp = gameObject.GetOrAddComponent<Rigidbody>();

                            if (zeroGravityMenu)
                                comp.useGravity = false;

                            if (menuCollisions)
                            {
                                GameObject collision = new GameObject("Collision");
                                collision.transform.SetParent(gameObject.transform, false);
                                collision.layer = References.PhysicsLayer;
                                collision.AddComponent<BoxCollider>();
                            }

                            comp.linearVelocity = RandomVector3(5f);
                            comp.angularVelocity = RandomVector3(50f);

                            Destroy(gameObject, 5f);
                        }
                    }
                    catch (Exception swallowed) { Logs.Debug(swallowed); }
                }
                else
                {
                    try
                    {
                        Rigidbody comp = menu.GetOrAddComponent<Rigidbody>();

                        if (zeroGravityMenu)
                            comp.useGravity = false;

                        if (menuCollisions)
                        {
                            GameObject collision = new GameObject("Collision");
                            collision.transform.SetParent(menuBackground.transform, false);
                            collision.layer = References.PhysicsLayer;
                            collision.AddComponent<BoxCollider>();
                        }

                        if (rightHand || (bothHands && openedwithright))
                        {
                            comp.linearVelocity = References.Player.RightHand.velocityTracker.GetAverageVelocity(true, 0);
                            comp.angularVelocity = GetObject("Player Objects/Player VR Controller/GorillaPlayer/TurnParent/RightHand Controller").GetOrAddComponent<GorillaVelocityEstimator>().angularVelocity;
                        }
                        else
                        {
                            comp.linearVelocity = References.Player.LeftHand.velocityTracker.GetAverageVelocity(true, 0);
                            comp.angularVelocity = GetObject("Player Objects/Player VR Controller/GorillaPlayer/TurnParent/LeftHand Controller").GetOrAddComponent<GorillaVelocityEstimator>().angularVelocity;
                        }

                        if (annoyingMode)
                        {
                            comp.linearVelocity = RandomVector3(5f);
                            comp.angularVelocity = RandomVector3(50f);
                        }
                    }
                    catch (Exception swallowed) { Logs.Debug(swallowed); }

                    if (menuTrail)
                    {
                        try
                        {
                            TrailRenderer trail = menu.AddComponent<TrailRenderer>();

                            trail.startColor = backgroundColor.GetColor(0);
                            trail.endColor = backgroundColor.GetColor(1);
                            trail.startWidth = 0.025f;
                            trail.endWidth = 0f;
                            trail.minVertexDistance = 0.05f;

                            if (smoothLines)
                            {
                                trail.numCapVertices = 10;
                                trail.numCornerVertices = 5;
                            }

                            trail.material.shader = GameObj.FindShader("Sprites/Default");
                            trail.time = 2f;
                        }
                        catch (Exception swallowed) { Logs.Debug(swallowed); }
                    }
                }

                Destroy(menu, 5f);
                menu = null;

                Destroy(reference);
                reference = null;
            }
            else
            {
                Coroutines.instance.StartCoroutine(ShrinkCoroutine());

                Destroy(reference);
                reference = null;
            }
        }

        public static void OutlineMenuObject(GameObject toOut, bool shouldBeEnabled)
        {
            if (toOut.transform.parent != menuLayout)
            {
                OutlineObject(toOut, shouldBeEnabled);
                return;
            }

            GameObject gameObject = GameObject.CreatePrimitive(PrimitiveType.Cube);

            Destroy(gameObject.GetComponent<BoxCollider>());
            gameObject.transform.parent = menuLayout;
            gameObject.transform.localRotation = Quaternion.identity;
            gameObject.transform.localPosition = toOut.transform.localPosition;
            gameObject.transform.localScale = toOut.transform.localScale + new Vector3(-0.01f / Mathf.Max(menuThickness, 0.05f), 0.01f, 0.0075f) * menuOutlineAmount;

            // The background can be a sphere, cylinder etc. The outline has to be the same shape, not a cube
            if (toOut == menuBackground && (menuShape > 0 || templateBackdrop != null) && !roundMenu)
                gameObject.GetComponent<MeshFilter>().sharedMesh = toOut.GetComponent<MeshFilter>().sharedMesh;

            ObjectColors colorChanger = gameObject.AddComponent<ObjectColors>();
            colorChanger.colors = (toOut == menuBackground ? templateOutlineBackground : templateOutlineButtons) ?? OutlineMenuColor ?? buttonColors[shouldBeEnabled ? 1 : 0];

            if (roundMenu)
                RoundMenuObject(gameObject, 0.024f);
        }

        public static void OutlineObject(GameObject toOut, bool shouldBeEnabled)
        {
            GameObject gameObject = GameObject.CreatePrimitive(PrimitiveType.Cube);

            Destroy(gameObject.GetComponent<BoxCollider>());
            gameObject.transform.parent = toOut.transform.parent;
            gameObject.transform.parent = toOut.transform.parent;
            gameObject.transform.localRotation = toOut.transform.localRotation;
            gameObject.transform.localPosition = toOut.transform.localPosition;
            gameObject.transform.localScale = toOut.transform.localScale + new Vector3(0.005f / Mathf.Max(menuThickness, 0.05f), 0.005f, -0.001f) * menuOutlineAmount;

            ObjectColors colorChanger = gameObject.AddComponent<ObjectColors>();
            colorChanger.colors = templateOutlineButtons ?? OutlineMenuColor ?? buttonColors[shouldBeEnabled ? 1 : 0];
        }

        /// <summary>A slab in the menu's style for things that stand in the world. It faces the way its parent's back does.</summary>
        internal static void ThemedPiece(Transform parent, Vector3 position, Vector2 size, float depth, ExtGradient color)
        {
            GameObject piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(piece.GetComponent<Collider>());
            piece.transform.SetParent(parent, false);
            piece.transform.localPosition = position;

            if (roundMenu)
            {
                float radius = Mathf.Min(0.0075f * roundingAmount, Mathf.Min(size.x, size.y) * 0.45f);
                piece.transform.localRotation = Quaternion.LookRotation(Vector3.up, Vector3.right);
                piece.GetComponent<MeshFilter>().sharedMesh = GetRoundedMenuMesh(depth / 2f, size.x / 2f, size.y / 2f, radius, radius);
            }
            else
                piece.transform.localScale = new Vector3(size.x, size.y, depth);

            _ = piece.GetComponent<Renderer>().material;
            OwnedAssets.TrackPrimitive(piece);
            piece.AddComponent<ObjectColors>().colors = color;
        }

        /// <summary>A themed slab with the menu's outline around it. Give it a color to make it a background instead of a button.</summary>
        internal static void ThemedBox(Transform parent, Vector3 position, Vector2 size, float depth, bool on, ExtGradient color = null, float outlineRoom = float.MaxValue)
        {
            float outline = outlineMenu ? 0.003f * menuOutlineAmount : 0f;
            float grow = Mathf.Min(outline, outlineRoom);
            ThemedPiece(parent, position, size - Vector2.one * (outline - grow), depth, color ?? buttonColors[on ? 1 : 0]);

            if (outlineMenu)
                ThemedPiece(parent, position, size + Vector2.one * grow, depth * 0.8f, (color != null ? templateOutlineBackground : templateOutlineButtons) ?? OutlineMenuColor ?? buttonColors[on || color != null ? 0 : 1]);
        }

        internal static string MenuLookSignature() => string.Join("|",
            outlineMenu, outlineMenuColorEnabled, roundMenu, roundingAmount, menuThickness, menuOutlineAmount,
            outlineText, textOutlineAmount, iiMenu.Frontend.Resources.Fonts.activeFont?.GetInstanceID(), iiMenu.Frontend.Resources.Fonts.activeFontStyle, iiMenu.Frontend.Keyboard.inputTextColor,
            GradientSignature(backgroundColor), GradientSignature(buttonColors[0]), GradientSignature(buttonColors[1]), GradientSignature(textColors[1]),
            GradientSignature(OutlineMenuColor), GradientSignature(templateOutlineBackground), GradientSignature(templateOutlineButtons));

        // A moving gradient keeps the same signature, because ObjectColors already follows it
        private static string GradientSignature(ExtGradient gradient) => gradient == null ? "" : string.Join(",",
            gradient.transparent, gradient.rainbow, gradient.pastelRainbow, gradient.epileptic, gradient.copyRigColor, gradient.customColor?.Invoke(),
            string.Join(",", gradient.colors.Select(key => key.color)));

        public static void OutlineCanvasObject(MaskableGraphic canvasObject)
        {
            Outline outline = canvasObject.gameObject.AddComponent<Outline>();
            outline.effectColor = outlineColor;
            outline.effectDistance = new Vector2(0.001f, 0.001f) * textOutlineAmount;
            outline.useGraphicAlpha = true;
        }

        public static GameObject RoundMenuObject(GameObject toRound, float Bevel = 0.02f)
        {
            if (toRound.transform.parent != menuLayout)
            {
                RoundObject(toRound, Bevel);
                return null;
            }

            Bevel *= roundingAmount;

            Renderer ToRoundRenderer = toRound.GetComponent<Renderer>();

            GameObject rounded = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rounded.GetComponent<Renderer>().enabled = ToRoundRenderer.enabled;
            Destroy(rounded.GetComponent<Collider>());

            rounded.transform.parent = menuLayout;
            rounded.transform.localRotation = Quaternion.identity;
            rounded.transform.localPosition = toRound.transform.localPosition;
            rounded.transform.localScale = Vector3.one;

            Vector3 size = toRound.transform.localScale;
            rounded.GetComponent<MeshFilter>().sharedMesh = GetRoundedMenuMesh(size.x / 2f, size.y / 2f, size.z / 2f, Bevel * 1.275f, Bevel);

            ClampColor TargetChanger = rounded.AddComponent<ClampColor>();
            TargetChanger.targetRenderer = ToRoundRenderer;

            ToRoundRenderer.enabled = false;

            ObjectColors colorChanger = ToRoundRenderer.GetComponent<ObjectColors>();
            if (colorChanger)
                colorChanger.overrideTransparency = false;

            return rounded;
        }

        private static readonly Dictionary<string, Mesh> roundedMenuMeshes = new Dictionary<string, Mesh>();
        private static Vector2[] cubeFaceUV; // per X face (0 = +X, 1 = -X): uv at (y-, z-), then the uv step along y and along z

        // Reads how Unity's own cube maps its two menu-facing faces, so the rounded mesh shows textures the same way up
        private static void LoadCubeFaceUV()
        {
            if (cubeFaceUV != null) return;

            GameObject probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Mesh cube = probe.GetComponent<MeshFilter>().sharedMesh;
            Vector3[] vertices = cube.vertices;
            Vector2[] uvs = cube.uv;
            Vector3[] normals = cube.normals;
            Destroy(probe);

            Vector2 Find(float sign, float y, float z)
            {
                for (int i = 0; i < vertices.Length; i++)
                    // Every corner exists once per face it touches, so the normal picks the copy that belongs to the X face
                    if (normals[i].x * sign > 0.9f && Mathf.Abs(vertices[i].y - y) < 0.01f && Mathf.Abs(vertices[i].z - z) < 0.01f)
                        return uvs[i];
                return Vector2.zero;
            }

            cubeFaceUV = new Vector2[6];
            for (int face = 0; face < 2; face++)
            {
                float sign = face == 0 ? 1f : -1f;
                Vector2 origin = Find(sign, -0.5f, -0.5f);
                cubeFaceUV[face * 3] = origin;
                cubeFaceUV[face * 3 + 1] = Find(sign, 0.5f, -0.5f) - origin;
                cubeFaceUV[face * 3 + 2] = Find(sign, -0.5f, 0.5f) - origin;
            }
        }

        private static readonly Dictionary<string, Mesh> backdropCache = new Dictionary<string, Mesh>();

        public static Mesh LoadBackdropMesh(string name, bool flip = false)
        {
            string cacheKey = flip ? name + "#flip" : name;
            if (backdropCache.TryGetValue(cacheKey, out Mesh cached))
                return cached;

            Mesh source = iiMenu.Libraries.Core.Assets.LoadAsset<Mesh>(name);
            if (source == null)
            {
                GameObject model = iiMenu.Libraries.Core.Assets.LoadAsset<GameObject>(name);
                MeshFilter filter = model != null ? model.GetComponentInChildren<MeshFilter>() : null;
                source = filter != null ? filter.sharedMesh : null;
            }

            Mesh result = source != null && source.isReadable ? FitBackdropMesh(source, flip) : null;
            backdropCache[cacheKey] = result;
            return result;
        }

        private static Mesh FitBackdropMesh(Mesh source, bool flip)
        {
            Vector3[] vertices = source.vertices;
            Bounds bounds = source.bounds;
            Vector3 size = bounds.size;
            Vector3[] fitted = new Vector3[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 v = vertices[i] - bounds.center;
                fitted[i] = flip ? new Vector3(-v.z / size.z, -v.x / size.x, v.y / size.y) : new Vector3(v.z / size.z, v.x / size.x, v.y / size.y);
            }

            Mesh mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, vertices = fitted, subMeshCount = source.subMeshCount };
            Vector2[] uv = source.uv;
            if (uv.Length == fitted.Length)
                mesh.uv = uv;
            for (int i = 0; i < source.subMeshCount; i++)
            {
                int[] triangles = source.GetTriangles(i);
                mesh.SetTriangles(triangles, i);
            }
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        internal static Mesh GetRoundedMenuMesh(float halfX, float halfY, float halfZ, float radiusY, float radiusZ)
        {
            string key = $"{halfX:F4}|{halfY:F4}|{halfZ:F4}|{radiusY:F4}|{radiusZ:F4}";
            if (roundedMenuMeshes.TryGetValue(key, out Mesh cached) && cached != null)
                return cached;

            LoadCubeFaceUV();

            List<Vector2> loop = Menu.RoundedLoop(halfY, halfZ, radiusY, radiusZ);
            List<Vector3> vertices = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> triangles = new List<int>();

            Vector2 UV(int face, float y, float z)
            {
                float ty = Mathf.Clamp01(y / (2f * halfY) + 0.5f);
                float tz = Mathf.Clamp01(z / (2f * halfZ) + 0.5f);
                return cubeFaceUV[face * 3] + cubeFaceUV[face * 3 + 1] * ty + cubeFaceUV[face * 3 + 2] * tz;
            }

            int Add(float x, float y, float z, int face)
            {
                vertices.Add(new Vector3(x, y, z));
                uvs.Add(UV(face, y, z));
                return vertices.Count - 1;
            }

            // Single sided like the cube it replaces: a semi-transparent theme would show a second layer through a double sided slab

            for (int face = 0; face < 2; face++)
            {
                float x = face == 0 ? halfX : -halfX;
                int center = Add(x, 0f, 0f, face);
                int first = vertices.Count;
                foreach (Vector2 point in loop)
                    Add(x, point.x, point.y, face);

                for (int i = 0; i < loop.Count; i++)
                {
                    int a = first + i, b = first + (i + 1) % loop.Count;
                    // The loop runs counter-clockwise in (y, z): that faces +X as written and -X when reversed
                    triangles.AddRange(face == 0 ? new[] { center, a, b } : new[] { center, b, a });
                }
            }

            int wall = vertices.Count;
            foreach (Vector2 point in loop)
            {
                Add(halfX, point.x, point.y, 0);
                Add(-halfX, point.x, point.y, 1);
            }

            for (int i = 0; i < loop.Count; i++)
            {
                int j = (i + 1) % loop.Count;
                int a = wall + i * 2, b = wall + j * 2, c = wall + j * 2 + 1, d = wall + i * 2 + 1;
                triangles.AddRange(new[] { a, d, c, a, c, b }); // outward facing
            }

            Mesh mesh = new Mesh { name = "RoundedMenuPiece" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            // Never Destroy the old meshes: pieces of the live menu (including ones built a moment ago) still use them,
            // and Destroy would make those pieces vanish. Dropping the references is enough to keep the cache bounded.
            if (roundedMenuMeshes.Count > 200)
                roundedMenuMeshes.Clear();

            return roundedMenuMeshes[key] = mesh;
        }

        public static void RoundObject(GameObject toRound, float bevel = 0.02f)
        {
            static GameObject CreatePrimitive(PrimitiveType type, Transform parent, bool rendererEnabled)
            {
                GameObject obj = GameObject.CreatePrimitive(type);
                obj.GetComponent<Renderer>().enabled = rendererEnabled;

                Collider collider = obj.GetComponent<Collider>();
                if (collider != null)
                    Destroy(collider);

                obj.transform.SetParent(parent, false);
                return obj;
            }

            Renderer renderer = toRound.GetComponent<Renderer>();
            if (renderer == null) return;

            bevel *= roundingAmount;

            Transform parent = toRound.transform;
            Vector3 scale = parent.localScale;
            bool rendererEnabled = renderer.enabled;

            GameObject baseA = CreatePrimitive(PrimitiveType.Cube, parent, rendererEnabled);
            baseA.transform.localPosition = Vector3.zero;
            baseA.transform.localRotation = Quaternion.identity;
            baseA.transform.localScale = new Vector3(scale.x, scale.y - bevel * 2f, scale.z);

            GameObject baseB = CreatePrimitive(PrimitiveType.Cube, parent, rendererEnabled);
            baseB.transform.localPosition = Vector3.zero;
            baseB.transform.localRotation = Quaternion.identity;
            baseB.transform.localScale = new Vector3(scale.x, scale.y, scale.z - bevel * 2f);

            GameObject[] corners = new GameObject[4];
            Vector3[] cornerOffsets = {
                new Vector3(0f, scale.y / 2f - bevel, scale.z / 2f - bevel),
                new Vector3(0f, -scale.y / 2f + bevel, scale.z / 2f - bevel),
                new Vector3(0f, scale.y / 2f - bevel, -scale.z / 2f + bevel),
                new Vector3(0f, -scale.y / 2f + bevel, -scale.z / 2f + bevel)
            };

            for (int i = 0; i < 4; i++)
            {
                corners[i] = CreatePrimitive(PrimitiveType.Cylinder, parent, rendererEnabled);
                corners[i].transform.localPosition = cornerOffsets[i];
                corners[i].transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                corners[i].transform.localScale = new Vector3(bevel * 2f, scale.x / 2f, bevel * 2f);
            }

            GameObject[] allObjects = { baseA, baseB, corners[0], corners[1], corners[2], corners[3] };
            foreach (GameObject obj in allObjects)
            {
                ClampColor clampColor = obj.AddComponent<ClampColor>();
                clampColor.targetRenderer = renderer;
            }

            renderer.enabled = false;

            ObjectColors colorChanger = renderer.GetComponent<ObjectColors>();
            if (colorChanger != null)
                colorChanger.overrideTransparency = false;
        }


        // Length of a Dynamic Animations effect after the Dynamic Animation Speed setting is applied.
        private static float AnimationTime(float seconds) =>
            seconds / Mathf.Max(0.1f, animationSpeed);

        private const int SwirlAnimation = 5;

        // Angle the menu is turned by while it swirls in. RecenterMenu applies it, since it sets the rotation every frame.
        private static float menuSwirlAngle;

        // Longer than Linear for the eases that need time to show: Elastic and Bounce are invisible in 0.05 seconds.
        private static float AnimationLength() => animationType switch
        {
            1 => 0.12f,
            2 => 0.35f,
            3 => 0.3f,
            4 => 0.15f,
            5 => 0.25f,
            6 => 0.1f,
            7 => 0.12f,
            _ => 0.05f
        };

        // Eases t from 0 to 1. Elastic, Bounce and Back overshoot, so callers must not clamp the result.
        public static float Ease(int type, float t)
        {
            t = Mathf.Clamp01(t);
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            const float c4 = 2f * Mathf.PI / 3f;

            switch (type)
            {
                case 1: // Cubic
                case SwirlAnimation:
                    return 1f - Mathf.Pow(1f - t, 3f);
                case 2: // Elastic
                    if (t <= 0f) return 0f;
                    if (t >= 1f) return 1f;
                    return Mathf.Pow(2f, -10f * t) * Mathf.Sin((t * 10f - 0.75f) * c4) + 1f;
                case 3: // Bounce
                    const float n1 = 7.5625f;
                    const float d1 = 2.75f;
                    if (t < 1f / d1) return n1 * t * t;
                    if (t < 2f / d1) return n1 * (t -= 1.5f / d1) * t + 0.75f;
                    if (t < 2.5f / d1) return n1 * (t -= 2.25f / d1) * t + 0.9375f;
                    return n1 * (t -= 2.625f / d1) * t + 0.984375f;
                case 4: // Back
                    return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
                case 6: // Sine
                    return Mathf.Sin(t * Mathf.PI / 2f);
                case 7: // Expo
                    return t >= 1f ? 1f : 1f - Mathf.Pow(2f, -10f * t);
                default: // Linear
                    return t;
            }
        }

        public static IEnumerator GrowCoroutine()
        {
            GameObject menuObject = menu;

            float elapsedTime = 0f;
            float duration = AnimationTime(AnimationLength());
            Vector3 target = menu.transform.localScale;
            while (elapsedTime < duration)
            {
                if (menuObject == null)
                {
                    menuSwirlAngle = 0f;
                    yield break;
                }

                float eased = Ease(animationType, elapsedTime / duration);
                menuObject.transform.localScale = Vector3.LerpUnclamped(Vector3.zero, target, eased);
                menuSwirlAngle = animationType == SwirlAnimation ? (1f - eased) * 360f : 0f;

                elapsedTime += Time.deltaTime;
                yield return null;
            }

            menuSwirlAngle = 0f;

            if (menuObject == null)
                yield break;

            menuObject.transform.localScale = target;
        }

        public static IEnumerator ShrinkCoroutine()
        {
            Transform menuTransform = menu.transform;
            menu = null;

            Vector3 before = menuTransform.localScale;
            Quaternion beforeRotation = menuTransform.rotation;
            float elapsedTime = 0f;
            float duration = AnimationTime(AnimationLength());
            while (elapsedTime < duration)
            {
                // Closing plays the opening backwards.
                float eased = Ease(animationType, 1f - elapsedTime / duration);
                menuTransform.localScale = Vector3.LerpUnclamped(Vector3.zero, before, eased);

                if (animationType == SwirlAnimation)
                    menuTransform.rotation = beforeRotation * Quaternion.Euler((1f - eased) * 360f, 0f, 0f);

                elapsedTime += Time.deltaTime;
                yield return null;
            }

            Destroy(menuTransform.gameObject);
        }

        // Marks a button whose click animation is running. A newer click bumps it, which makes the older animation stop.
        public class ClickToken : MonoBehaviour
        {
            public int id;
            public bool active;
        }

        public static IEnumerator ButtonClick(int buttonIndex, Renderer render)
        {
            lastClickedName = "";

            ClickToken token = render != null ? render.gameObject.GetOrAddComponent<ClickToken>() : null;
            int clickId = 0;
            if (token != null)
            {
                clickId = ++token.id;
                token.active = true;
            }

            try
            {
                yield return ButtonClickRoutine(buttonIndex, render, token, clickId);
            }
            finally
            {
                if (token != null && token.id == clickId)
                    token.active = false;
            }
        }

        private static IEnumerator ButtonClickRoutine(int buttonIndex, Renderer render, ClickToken token, int clickId)
        {
            float elapsedTime = 0f;
            float duration = AnimationTime(0.1f);

            int from = buttonIndex < 0 && swapButtonColors ? 0 : 1;
            int to = 1 - from;

            // A fully transparent theme has nothing to fade between. Drawing the lerp would show the button as an opaque
            // (white) block until the click ends, so hand it straight to the normal colors, which keep it hidden.
            iiMenu.Frontend.Classes.ButtonCollider owner = render != null ? render.GetComponent<iiMenu.Frontend.Classes.ButtonCollider>() : null;
            ExtGradient restoreColors = owner != null ? owner.templateColors : null;
            ExtGradient toColors = restoreColors ?? buttonColors[to];

            if (render != null && buttonColors[from].transparent && toColors.transparent)
                duration = 0f;

            while (elapsedTime < duration && !iiMenu.Frontend.Classes.MenuGameSenseTheme.IsSkinned(render))
            {
                if (render == null || (token != null && token.id != clickId)) yield break;

                Color clickColor = Color.Lerp(
                    buttonColors[from].GetCurrentColor(),
                    toColors.GetCurrentColor(),
                    elapsedTime / duration
                );

                // Same half transparency ObjectColors gives the buttons, so the click does not flash fully opaque
                if (transparentMenu)
                    clickColor.a = menuAlpha;

                render.material.color = clickColor;

                elapsedTime += Time.deltaTime;
                yield return null;
            }

            if (render == null || (token != null && token.id != clickId)) yield break;

            ObjectColors colorChanger = render.gameObject.AddComponent<ObjectColors>();
            colorChanger.colors = restoreColors ?? buttonColors[buttonIndex < 0 && swapButtonColors ? 1 : 0];

            if (owner != null)
                owner.appliedColors = null; // forces the next refresh to apply the real state

            if (roundMenu)
            {
                render.enabled = false;
                colorChanger.overrideTransparency = false;
            }

            if (!joystickMenu || buttonIndex != joystickButtonSelected) yield break;
            ExtGradient gradient = colorChanger.colors.Clone();
            gradient.SetColor(0, Color.red);

            colorChanger.colors = gradient;
        }

        public static IEnumerator RedFade(Renderer render, ExtGradient normal, float startTime, float duration)
        {
            while (render != null && Time.time - startTime < duration)
            {
                render.material.color = Color.Lerp(Color.red, iiMenu.Frontend.Classes.MenuGameSenseTheme.IsSkinned(render) ? iiMenu.Frontend.Classes.MenuGameSenseTheme.Tint(normal) : normal.GetCurrentColor(), (Time.time - startTime) / duration);
                yield return null;
            }

            if (render == null) yield break;

            ObjectColors colorChanger = render.gameObject.AddComponent<ObjectColors>();
            colorChanger.colors = normal;

            if (!roundMenu) yield break;

            render.enabled = false;
            colorChanger.overrideTransparency = false;
        }

        public static void FollowMenuSettings(GameObject gameObject, bool shouldBeEnabled = true)
        {
            if (MenuRetroTheme.Active != RetroStyle.None)
                return;

            if (MenuCircleLayout.Active)
            {
                MenuCircleLayout.FinishLater(gameObject, shouldBeEnabled);
                return;
            }

            if (outlineMenu)
                OutlineMenuObject(gameObject, shouldBeEnabled);

            if (roundMenu)
                RoundMenuObject(gameObject);
        }

        public static void FollowMenuSettings(TMP_Text tmp, float? overlapTargetSpacing = null)
        {
            if (tmp == null)
                return;

            float targetSpacing = overlapTargetSpacing ?? (MenuRetroTheme.IsPixelStyle(MenuRetroTheme.Active) ? 0f : -8f + characterDistance);
            if (redactText)
                targetSpacing -= 3f;

            if (!Mathf.Approximately(tmp.characterSpacing, targetSpacing))
                tmp.characterSpacing = targetSpacing;

            Material fontMaterial = tmp.fontSharedMaterial;
            bool canOutline = fontMaterial != null
                && fontMaterial.HasProperty(ShaderUtilities.ID_OutlineWidth)
                && fontMaterial.HasProperty(ShaderUtilities.ID_OutlineColor);

            if (outlineText && canOutline)
            {
                float outlineWidth = 0.2f * textOutlineAmount;

                if (!Mathf.Approximately(tmp.outlineWidth, outlineWidth))
                {
                    tmp.outlineWidth = outlineWidth;
                    OwnedAssets.Track(tmp.gameObject, tmp.fontMaterial);
                }

                if (tmp.outlineColor != outlineColor)
                {
                    tmp.outlineColor = outlineColor;
                    OwnedAssets.Track(tmp.gameObject, tmp.fontMaterial);
                }
            }
            else if (canOutline && !Mathf.Approximately(tmp.outlineWidth, 0f))
                tmp.outlineWidth = 0f;

            FontStyles targetStyle = MenuRetroTheme.IsPixelStyle(MenuRetroTheme.Active) ? tmp.fontStyle & ~FontStyles.Italic : tmp.fontStyle;

            targetStyle = underlineText ? targetStyle | FontStyles.Underline : targetStyle & ~FontStyles.Underline;
            targetStyle = smallCapsText ? targetStyle | FontStyles.SmallCaps : targetStyle & ~FontStyles.SmallCaps;
            targetStyle = strikethroughText ? targetStyle | FontStyles.Strikethrough : targetStyle & ~FontStyles.Strikethrough;

            if (tmp.fontStyle != targetStyle)
                tmp.fontStyle = targetStyle;
        }

        public static void FollowMenuSettings(MaskableGraphic canvasObject)
        {
            if (outlineText)
                OutlineCanvasObject(canvasObject);
        }

        // Optimized Loading
        // A plain mod toggle only changes which buttons are lit, so recolor the buttons that are already there. The menu
        // is rebuilt from scratch whenever anything that shapes it (page, category, settings, prompts) differs from
        // when it was built. A wrong refresh leaves stale buttons on screen, so every doubt returns false.
        public static Module[] lastRenderButtons;
        public static string builtSignature;

        public static void SoftReloadMenu()
        {
            if (!legacyMenuLoading && TrySoftRefresh())
                return;

            ReloadMenu();
        }

        public static string MenuSignature()
        {
            int h = 17;
            void Add(int value) { unchecked { h = h * 31 + value; } }
            void AddRef(object value) => Add(value == null ? 0 : System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(value));
            void AddString(string value) => Add(value == null ? 0 : value.GetHashCode());

            string category = Manager.CurrentCategoryName;
            AddString(category);
            if (Manager.modules.TryGetValue(category, out Module[] list))
            {
                AddRef(list);
                foreach (Module module in list)
                    AddString(module?.name);
            }

            Add(pageNumber); Add(pageOffset); Add(PageSize); Add(buttonOffset);
            Add(isSearching ? 1 : 0); AddString(keyboardInput); Add(inTextInput ? 1 : 0);
            AddRef(CurrentPrompt);
            Add(quickActions.Count); Add(favorites.Count); Add(skipButtons.Count);
            Add(Manager.GetIndex("Alphabetize Menu")?.enabled == true ? 1 : 0);
            Add(ServerData.OutdatedVersion ? 1 : 0); Add(acceptedDonations ? 1 : 0);

            AddRef(backgroundColor); AddRef(menuBackgroundColor); AddRef(outlineMenuGradient);
            AddRef(buttonColors[0]); AddRef(buttonColors[1]);
            for (int i = 0; i < textColors.Length; i++) AddRef(textColors[i]);
            AddRef(customMenuBackgroundImage); AddRef(customWatermark); AddRef(iiMenu.Frontend.Resources.Fonts.activeFont);

            Add(themeType); Add(arrowType); Add(menuShape); Add(seasonalThemeIndex); Add(pageButtonType); Add(characterDistance); Add(pcBackgroundIndex);
            Add(menuThickness.GetHashCode()); Add(roundingAmount.GetHashCode()); Add(menuAlpha.GetHashCode()); Add(menuScale.GetHashCode());
            Add(menuWidth.GetHashCode()); Add(menuHeight.GetHashCode());
            Add(overflowTextScale.GetHashCode()); Add(ButtonDistance.GetHashCode()); Add(animationSpeed.GetHashCode());
            AddString(inputTextColor); AddString(customMenuName);

            bool[] flags =
            {
                thinMenu, longMenu, doubleMenu, stretchMenuSize, lockButtonSize, settingsButton, favoriteButton, hideTitle, flipMenu, shinyMenu,
                crystallizeMenu, outlineMenu, particleNetwork, menuSnow, topographic, outlineText, underlineText, strikethroughText, smallCapsText,
                innerOutline, smoothLines, roundMenu, noPageNumber, disablePageButtons, swapButtonColors, hideBrackets,
                rockWatermark, disableWatermark, noAutoSizeText, customMenuBackground, scaleWithPlayer, dynamicGradients,
                horizontalGradients, scrollingGradients, loopGradients, animatedTitle, gradientTitle, gradientText, rainbowText, searchBarMode, pageScrolling,
                incrementalButtons, incrementalSliders, incrementalDropdowns, disableDisconnectButton, disableFpsCounter, disableReturnButton, disableSearchButton,
                homeButton, leftHomeButton, leftExitButton, enableDebugButton, checkMode, doCustomName, translate, redactText, annoyingMode, hideTextOnCamera,
                adaptiveButtons, dynamicAnimations, joystickMenu, clickGUI, slowFadeColors, hideSettings, hideMacros, outlineMenuColorEnabled
            };
            foreach (bool flag in flags)
                Add(flag ? 1 : 0);

            return h.ToString();
        }

        private static bool TrySoftRefresh()
        {
            try
            {
                if (menu == null || menuLayout == null || lastRenderButtons == null || builtSignature == null) return false;
                if (MenuRetroTheme.Active != RetroStyle.None || MenuCircleLayout.Active || clickGUI || joystickMenu || annoyingMode || outlineMenu || Menu.QuickActive || CurrentPrompt != null || inTextInput || isSearching) return false;

                string category = Manager.CurrentCategoryName;
                if (category.Contains("Settings") || category == "Enabled Mods" || category == "Favorite Mods" || category == "New Mods") return false;

                // A round button built transparent stays hidden for good, and a dynamic gradient is baked into the material, so both states have to agree
                if (roundMenu && buttonColors[0].transparent != buttonColors[1].transparent) return false;
                if (dynamicGradients && (buttonColors[0].IsFlat() != buttonColors[1].IsFlat() || buttonColors[0].transparent != buttonColors[1].transparent)) return false;
                if (incrementalButtons && lastRenderButtons.Any(button => button != null && button.incremental)) return false;

                if (MenuSignature() != builtSignature) return false;

                // Check everything first so a refusal never leaves the menu half updated
                var buttons = new List<iiMenu.Frontend.Classes.ButtonCollider>();
                foreach (iiMenu.Frontend.Classes.ButtonCollider collider in menuLayout.GetComponentsInChildren<iiMenu.Frontend.Classes.ButtonCollider>(true))
                {
                    if (!collider.tracked) continue;

                    Module module = Manager.GetIndex(collider.relatedText);
                    if (module == null || collider.GetComponent<Renderer>() == null) return false;
                    if (Modules.Categories.Settings.IsPingedSetting(module.name)) return false;

                    buttons.Add(collider);
                }

                if (buttons.Count == 0) return false;

                foreach (iiMenu.Frontend.Classes.ButtonCollider collider in buttons)
                {
                    Module module = Manager.GetIndex(collider.relatedText);
                    Renderer render = collider.GetComponent<Renderer>();

                    ClickToken token = render.GetComponent<ClickToken>();
                    if (token != null && token.active) continue;

                    if (dynamicAnimations && lastClickedName == module.name)
                    {
                        // Same hand-off AddButton does for the button that was just pressed
                        ObjectColors running = render.GetComponent<ObjectColors>();
                        if (running != null)
                        {
                            running.enabled = false;
                            Destroy(running);
                        }

                        collider.appliedColors = null;
                        Coroutines.instance.StartCoroutine(ButtonClick(collider.buttonIndex, render));
                        continue;
                    }

                    bool shouldSwap = swapButtonColors && collider.buttonIndex < 0;
                    ExtGradient target = collider.templateColors ?? buttonColors[shouldSwap ^ module.enabled ? 1 : 0];
                    if (collider.appliedColors == target) continue;

                    ObjectColors colorChanger = render.GetComponent<ObjectColors>();
                    if (colorChanger == null)
                    {
                        colorChanger = render.gameObject.AddComponent<ObjectColors>();
                        colorChanger.colors = target;

                        if (roundMenu)
                        {
                            render.enabled = false;
                            colorChanger.overrideTransparency = false;
                        }
                    }
                    else
                        colorChanger.Rebind(target);

                    collider.appliedColors = target;
                }

                Libraries.Networking.MenuNetworking.CapturePage(lastRenderButtons);
                return true;
            }
            catch (Exception exception)
            {
                Logs.Debug(exception);
                return false;
            }
        }

        public static void ReloadMenu()
        {
            if (menu != null)
            {
                menu.SetActive(false);
                Destroy(menu);
                menu = null;

                if (CurrentPrompt != null && CurrentPrompt.IsText && !inTextInput)
                    Modules.Categories.Settings.SpawnKeyboard();

                if (Menu.CreateMenu() == null) return;
            }

            if (reference == null) return;
            Destroy(reference);
            reference = null;

            CreateReference();
        }
        public static float badAppleTime;

        public static int DisplayedItemCount
        {
            get
            {
                if (Manager.CurrentCategoryName == "New Mods" || Manager.IsEnabledCategory(Manager.CurrentCategoryName))
                    return GetModules().Length;

                Module[] list = Manager.modules[Manager.CurrentCategoryName];
                int count = list.Length - (TilesActive ? TileHeader : 0);

                if (Manager.CurrentCategoryName == "Favorite Mods")
                    count = Manager.FavoriteRows().Length;

                if (Manager.CurrentCategoryName == "Main")
                {
                    foreach (var button in Manager.modules[Manager.CurrentCategoryName])
                    {
                        if (skipButtons.Contains(button.name))
                            count--;
                    }
                }

#if LEGAL || LEGAL_DEBUG
                list = list.Where(b => b.legal || b.label).ToArray();
                count = list.Length;
#endif

                return isSearching ? SearchModules().Count : count;
            }
        }
        public static float pageButtonChangeDelay;
        public static bool toggleButtonHeld;
        public static Vector3 smoothTargetPosition = Vector3.zero;
        public static Quaternion smoothTargetRotation = Quaternion.identity;
        public static float scrollDelay;

        private static readonly Dictionary<string, bool> Inputs = new Dictionary<string, bool>
        {
            { "A", false }, { "B", false }, { "X", false }, { "Y", false },
            { "LG", false }, { "RG", false }, { "LT", false }, { "RT", false },
            { "LJ", false }, { "RJ", false }
        };

        public static readonly Dictionary<string, bool> BindStates = new Dictionary<string, bool> {
            { "A", false },
            { "B", false },
            { "X", false },
            { "Y", false },
            { "LG", false },
            { "RG", false },
            { "LT", false },
            { "RT", false },
            { "LJ", false },
            { "RJ", false },
        };
        private static float fpsAvgTime;
        private static float fpsAverageNumber;
        private static float? potatoTime = 0f;
        public static GameObject legacyGhostViewLeft;
        public static GameObject legacyGhostViewRight;
        public static Material GhostMaterial;

        public static bool toggleDebugEchoMode;
        private static bool voiceDetectionOff;
        public static readonly string[] facts = {
            "The honeybee is the only insect that produces food eaten by humans.",
            "Bananas are berries, but strawberries aren't.",
            "The Eiffel Tower can be 15 cm taller during the summer due to thermal expansion.",
            "A group of flamingos is called a 'flamboyance.'",
            "The shortest war in history was between Britain and Zanzibar on August 27, 1896 – Zanzibar surrendered after 38 minutes.",
            "Cows have best friends and can become stressed when they are separated.",
            "The first computer programmer was a woman named Ada Lovelace.",
            "A 'jiffy' is an actual unit of time, equivalent to 1/100th of a second.",
            "Octopuses have three hearts and blue blood.",
            "The world's largest desert is Antarctica.",
            "Honey never spoils. Archaeologists have found pots of honey in ancient Egyptian tombs that are over 3,000 years old and still perfectly edible.",
            "The smell of freshly-cut grass is actually a plant distress call.",
            "The average person spends six months of their life waiting for red lights to turn green.",
            "A group of owls is called a parliament.",
            "The longest word in the English language without a vowel is 'rhythms.'",
            "The Great Wall of China is not visible from the moon without aid.",
            "Venus rotates so slowly on its axis that a day on Venus (one full rotation) is longer than a year on Venus (orbit around the sun).",
            "The world's largest recorded snowflake was 15 inches wide.",
            "There are more possible iterations of a game of chess than there are atoms in the known universe.",
            "A newborn kangaroo is the size of a lima bean and is unable to hop until it's about 8 months old.",
            "The longest hiccuping spree lasted for 68 years!",
            "A single cloud can weigh more than 1 million pounds.",
            "Honeybees can recognize human faces.",
            "Cats have five toes on their front paws but only four on their back paws.",
            "The inventor of the frisbee was turned into a frisbee. Walter Morrison, the inventor, was cremated, and his ashes were turned into a frisbee after he passed away.",
            "Penguins give each other pebbles as a way of proposing.",
            "You need oxygen to live.",
            "You need to be nourished to live.",
            "The letter \"A\" is at the beginning of the alphabet. The letter \"T\" is at the beginning of both of these sentences. Why are you looking there? You're wasting your time. You're wasting even MORE time reading this. Ok bye. STOP READING!!!"
        };
    }
}
