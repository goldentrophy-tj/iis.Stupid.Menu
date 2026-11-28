/*
 * ii's Stupid Menu  Modules/Categories/FortniteEmotes.cs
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

using GorillaLocomotion;
using iiMenu.Core;
using iiMenu.Libraries.Controls;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Interface;
using Photon.Voice.Unity;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Networking;
using UnityEngine.XR;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Categories
{
    // The Fortnite emotes, ported from FortniteEmoteWheel. Each emote is a button in the Fortnite Emotes category. The assets
    // (rig, animations, music) live in a 20 MB asset bundle that is downloaded once into the menu folder.
    //
    // An emote button is on while that emote plays. Clicking it again, another emote, or Stop Emote ends it, and an emote
    // that does not loop turns its own button off when it ends.
    public static class FortniteEmotes
    {
        public const string Category = "Fortnite Emotes";

        private const string BundleUrl = "https://tianjo.cc/goldentrophy/FortniteEmoteWheel/raw/branch/master/Resources/fn";
        private const string BundleFile = "fn";
        private const long FallbackSize = 21457837;

        private static string BundlePath => $"{PluginInfo.BaseDirectory}/{BundleFile}";
        public static bool IsDownloaded => File.Exists(BundlePath);

        private enum Fingers { None, RightMiddle, BothMiddle, AllFour }

        private struct Emote
        {
            public string title, animation, sound;
            public bool loop;
            public Fingers fingers;
        }

        private static Emote E(string title, string animation, string sound, bool loop = true, Fingers fingers = Fingers.None) =>
            new Emote { title = title, animation = animation, sound = sound, loop = loop, fingers = fingers };

        // Slot order on every page: up, then counter-clockwise (selection 0, -1, -2, -3, -4, -5, -6/2, 1)
        private static readonly (string name, Emote?[] slots)[] Pages =
        {
            ("ORIGINAL 1", new Emote?[]
            {
                E("DANCE MOVES", "Dance Moves", "default", false),
                E("TAKE THE L", "TakeTheL", "takethel", true, Fingers.RightMiddle),
                E("REANIMATED", "Reanimated", "reanimated"),
                E("ELECTRO SHUFFLE", "ElectroShuffle", "electroshuffle"),
                E("ORANGE JUSTICE", "OrangeJustice", "oj"),
                E("RIDE THE PONY", "RideThePony", "ridethepony"),
                E("FRESH", "Emote_Fresh", "fresh"),
                E("ELECTRO SWING", "ElectroSwing", "swing")
            }),
            ("ORIGINAL 2", new Emote?[]
            {
                E("FLOSS", "Emote_FlossDance_CMM", "floss", true, Fingers.AllFour),
                E("DISCO FEVER", "DiscoFever", "discofever", true, Fingers.BothMiddle),
                E("BOOGIE DOWN", "BoogieDownLoop", "boogiedown", true, Fingers.AllFour),
                E("THE ROBOT", "Emote_RobotDance", "therobot"),
                E("BEST MATES", "BestMates", "bestmates", true, Fingers.AllFour),
                null, null, null
            }),
            ("NEW", new Emote?[]
            {
                E("PAWS & CLAWS", "Paws&Claws", "pawsclaws"),
                E("GET GRIDDY", "Get Griddy", "Emote_Griddles_Music_Loop_01"),
                E("PULL UP", "Pull Up", "Gas_Station_Loop"),
                E("POPULAR VIBE", "Popular Vibe", "Emote_SpeedDial_Loop"),
                E("LUCID DREAMS", "Lucid DreamsLoop", "Emote_KelpLinen_Music_Loop"),
                E("EMPTY OUT YOUR POCKETS", "Empty Out Your PocketsLoop", "eoyp"),
                E("WHAT YOU WANT", "WhatYouWant", "whatyouwant"),
                E("THE RENEGADE", "The Renegade", "Emote_Just_Home_Music_Loop")
            }),
            ("COMMISSIONS 1", new Emote?[]
            {
                E("JABBA SWITCHWAY", "Jabba Switchway Loop", "Emote_January_Bop_Loop"),
                E("INFINITE DAB", "InfinidabLoop", "infinitedab"),
                E("CELEBRATE ME", "Celebrate Me", "IP_Emote_Cottontail_Loop"),
                E("BILLY BOUNCE", "BillyBounce", "billybounce"),
                E("WINDMILL FLOSS", "WindmillFloss", "whirlfloss"),
                E("HYPE", "Hype", "hype"),
                E("ENTRANCED", "Entranced", "entranced"),
                E("LAUGH IT UP", "LaughItUp", "Emote_Laugh_01", false)
            }),
            ("COMMISSIONS 2", new Emote?[]
            {
                E("SNOOP WALK", "SnoopWalk", "snoopwalk"),
                E("SCENARIO", "Scenario", "scenario"),
                E("NIGHT OUT", "Night Out", "nightout"),
                E("POINT AND STRUT", "pointandstrut", "pointandstrut"),
                E("MOONGAZER", "moongazer", "moongazer"),
                E("ROLLIE", "Rollie", "Emote_Twist_Daytona_Music_Loop_01"),
                E("HEEL CLICK BREAKDOWN", "HEEL", "heelclickbreakdown"),
                E("SWITCHSTEP", "SwitchStep", "switchstep")
            }),
            ("COMMISSIONS 3", new Emote?[]
            {
                E("FREESTYLIN'", "Freestylin'", "freestylin"),
                E("GO MUFASA", "Go Mufasa", "Emote_Sandwich_Bop_Loop"),
                E("JUBI SLIDE", "jubislide", "Emote_GoodbyeUpbeat_Loop"),
                E("RUNNING MAN", "RunningMan", "Athena_Emote_Music_RunningMan"),
                E("ZANY", "Zany", "zany"),
                E("PUMPERNICKEL", "pumpernickel2", "Athena_Emotes_Music_PumpDance"),
                E("PONY UP", "RideThePony", "ponyup"),
                E("HULA", "HULA", "emote_hula_01")
            }),
            ("COMMISSIONS 4", new Emote?[]
            {
                E("NEVER GONNA'", "Never Gonna Loop", "Emote_NeverGonna_Loop_01", true, Fingers.AllFour),
                E("SAY SO", "Say So", "Emote_HotPink_Loop_258"),
                E("TAKE IT SLOW", "Takeitslow", "takeitslow"),
                E("MACARENA", "Macarena", "Emote_Macaroon_Music_Loop_01"),
                E("CUPID'S ARROW", "cupid", "cupid"),
                E("GANGNAM STYLE", "gangnam", "gangnam"),
                E("REAL SLIM SHADY", "realslimshady", "slim"),
                E("PARTY HIPS", "partyhips", "partyhips")
            }),
            ("COMMISSIONS 5", new Emote?[]
            {
                E("OUT WEST", "outwest", "outwest"),
                E("MY WORLD", "myworld", "Myworld"),
                E("JAKE BUG DANCE", "Jake", "jake"),
                E("MIKU MIKU BEAM", "miku", "miku"),
                null, null, null, null
            })
        };

        private static readonly List<Emote> AllEmotes = BuildEmoteList();

        private static List<Emote> BuildEmoteList()
        {
            List<Emote> list = new List<Emote>();
            foreach ((string _, Emote?[] slots) in Pages)
                foreach (Emote? slot in slots)
                    if (slot is Emote emote)
                        list.Add(emote);
            return list;
        }

        private static string EmoteModuleName(int index) => "Emote " + AllEmotes[index].title;

        private static string DisplayTitle(string title)
        {
            System.Text.StringBuilder builder = new System.Text.StringBuilder();
            bool start = true;
            foreach (char c in title.ToLowerInvariant())
            {
                builder.Append(start ? char.ToUpperInvariant(c) : c);
                start = c == ' ' || c == '&';
            }
            return builder.ToString();
        }

        // The modules of the Fortnite Emotes category
        public static Module[] BuildModules()
        {
            List<Module> modules = new List<Module>
            {
                new Module { name = "Exit Fortnite Emotes", method = () => Manager.CurrentCategoryName = "Movement Mods", isTogglable = false, toolTip = "Returns you back to the movement mods." },
                new Module { name = "Stop Emote", method = StopCurrent, isTogglable = false, toolTip = "Stops the emote that is playing." }
            };

            for (int i = 0; i < AllEmotes.Count; i++)
            {
                int index = i;
                modules.Add(new Module
                {
                    name = EmoteModuleName(i),
                    displayName = DisplayTitle(AllEmotes[i].title),
                    enableMethod = () => requested = index,
                    method = () => Run(index),
                    disableMethod = () => End(index),
                    excludeFromSave = true,
                    toolTip = AllEmotes[i].loop ? "Plays this emote until you stop it." : "Plays this emote once, then turns itself off."
                });
            }

            return modules.ToArray();
        }

        #region Download
        private static bool prompting, downloading;

        // The Fortnite Emotes button in Movement Mods. Opens the category, after offering the download the first time.
        public static void Open()
        {
            if (IsDownloaded)
            {
                Manager.CurrentCategoryName = Category;
                return;
            }

            if (!prompting && !downloading)
            {
                prompting = true;
                Coroutines.instance.StartCoroutine(AskToDownload());
            }
        }

        // Safety net for an emote started from somewhere else (search, enabled mods) while the assets are missing
        private static bool EnsureDownloaded(int index)
        {
            if (IsDownloaded)
                return true;

            Manager.Toggle(EmoteModuleName(index));
            Open();
            return false;
        }

        private static IEnumerator AskToDownload()
        {
            long size = FallbackSize;
            using (UnityWebRequest head = UnityWebRequest.Head(BundleUrl))
            {
                head.timeout = 10;
                yield return head.SendWebRequest();

                if (head.result == UnityWebRequest.Result.Success && long.TryParse(head.GetResponseHeader("Content-Length"), out long length) && length > 0)
                    size = length;
            }

            Frontend.Prompts.Prompt(
                $"Fortnite Emotes needs to download its assets ({FormatSize(size)}). It is saved once in the {PluginInfo.BaseDirectory} folder. Download it now?",
                () => Coroutines.instance.StartCoroutine(Download()),
                () => prompting = false);
        }

        private static string FormatSize(long bytes) =>
            bytes >= 1024 * 1024 ? $"{bytes / 1048576f:0.0} MB" : $"{bytes / 1024f:0} KB";

        private static IEnumerator Download()
        {
            downloading = true;
            Notifications.SendFormat("yellow", "FORTNITE EMOTES", "Downloading the emote assets, please wait.");

            yield return iiMenu.Libraries.Core.Assets.DownloadToFile(BundleUrl, BundlePath, BundleFile, 900);

            downloading = false;
            prompting = false;

            if (IsDownloaded)
            {
                Notifications.SendFormat("green", "FORTNITE EMOTES", "Download finished.");
                Manager.CurrentCategoryName = Category;
                Frontend.Core.ReloadMenu();
            }
            else
                Notifications.SendFormat("red", "FORTNITE EMOTES", "The download failed. Try again later.");
        }
        #endregion

        #region Assets
        private static AssetBundle bundle;
        private static readonly Dictionary<string, AudioClip> audioPool = new Dictionary<string, AudioClip>();

        private static bool LoadBundle()
        {
            if (bundle != null)
                return true;

            try
            {
                bundle = AssetBundle.LoadFromFile(Path.GetFullPath(BundlePath));
            }
            catch (Exception exception)
            {
                Logs.LogError("Could not load the emote assets: " + exception.Message);
            }

            if (bundle != null)
                return true;

            // A broken file would fail forever, so remove it and let the next try offer the download again
            try { File.Delete(BundlePath); } catch (Exception swallowed) { Logs.Debug(swallowed); }
            Notifications.SendFormat("red", "FORTNITE EMOTES", "The emote assets are broken and were removed. Open Fortnite Emotes again to download them.");
            return false;
        }

        private static GameObject LoadAsset(string assetName)
        {
            GameObject prefab = bundle.LoadAsset<GameObject>(assetName);
            return prefab == null ? null : Object.Instantiate(prefab);
        }

        private static AudioClip LoadSound(string assetName)
        {
            if (audioPool.TryGetValue(assetName, out AudioClip clip) && clip != null)
                return clip;

            clip = bundle.LoadAsset(assetName) as AudioClip;
            if (clip != null)
                audioPool[assetName] = clip;
            return clip;
        }

        private static GameObject audioHost;
        private static AudioSource AudioOut
        {
            get
            {
                if (audioHost == null)
                {
                    audioHost = new GameObject("iiMenu_EmoteAudio");
                    audioHost.AddComponent<AudioSource>().spatialBlend = 0f;
                }
                return audioHost.GetComponent<AudioSource>();
            }
        }

        private static void PlayUI(AudioClip clip, float volume)
        {
            if (clip == null) return;
            AudioSource source = AudioOut;
            source.volume = volume;
            source.PlayOneShot(clip);
        }
        #endregion

        #region Emote
        private static GameObject kyle;
        private static float emoteEnd;
        private static bool emoteLooping;
        private static Vector3 archivePosition;

        private static readonly List<GameObject> portedCosmetics = new List<GameObject>();

        private static void DisableCosmetics()
        {
            try
            {
                VRRig.LocalRig.transform.Find("rig/head/gorillaface").gameObject.layer = LayerMask.NameToLayer("Default");
                foreach (GameObject cosmetic in VRRig.LocalRig.cosmetics)
                {
                    if (!cosmetic.activeSelf || cosmetic.transform.parent != VRRig.LocalRig.mainCamera.transform.Find("HeadCosmetics"))
                        continue;

                    portedCosmetics.Add(cosmetic);
                    cosmetic.transform.SetParent(VRRig.LocalRig.headMesh.transform, false);
                    cosmetic.transform.localPosition += new Vector3(0f, 0.1333f, 0.1f);
                }
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }

        private static void EnableCosmetics()
        {
            try
            {
                VRRig.LocalRig.transform.Find("rig/head/gorillaface").gameObject.layer = LayerMask.NameToLayer("MirrorOnly");
                foreach (GameObject cosmetic in portedCosmetics)
                {
                    if (cosmetic == null) continue;
                    cosmetic.transform.SetParent(VRRig.LocalRig.mainCamera.transform.Find("HeadCosmetics"), false);
                    cosmetic.transform.localPosition -= new Vector3(0f, 0.1333f, 0.1f);
                }
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }

            portedCosmetics.Clear();
        }

        private static void CurlFingers(Fingers fingers)
        {
            VRRig rig = VRRig.LocalRig;
            if (fingers == Fingers.None) return;

            if (fingers == Fingers.RightMiddle || fingers == Fingers.BothMiddle || fingers == Fingers.AllFour)
            {
                rig.rightMiddle.calcT = 1f;
                rig.rightMiddle.LerpFinger(1f, false);
            }

            if (fingers == Fingers.BothMiddle || fingers == Fingers.AllFour)
            {
                rig.leftMiddle.calcT = 1f;
                rig.leftMiddle.LerpFinger(1f, false);
            }

            if (fingers == Fingers.AllFour)
            {
                rig.leftIndex.calcT = 1f;
                rig.rightIndex.calcT = 1f;
                rig.leftIndex.LerpFinger(1f, false);
                rig.rightIndex.LerpFinger(1f, false);
            }
        }

        private static bool StartEmote(Emote emote)
        {
            VRRig rig = VRRig.LocalRig;
            bool alreadyEmoting = kyle != null;

            if (alreadyEmoting)
                Object.Destroy(kyle);

            GameObject spawned = LoadAsset("Rig");
            if (spawned == null)
            {
                Notifications.SendFormat("red", "FORTNITE EMOTES", "The emote rig is missing from the assets.");
                return false;
            }

            Animator animator = spawned.transform.Find("KyleRobot")?.GetComponent<Animator>();
            AnimationClip animation = null;
            if (animator != null)
                foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
                    if (clip.name == emote.animation)
                    {
                        animation = clip;
                        break;
                    }

            if (animation == null)
            {
                Object.Destroy(spawned);
                Notifications.SendFormat("red", "FORTNITE EMOTES", $"The {emote.title.ToLower()} animation is missing.");
                return false;
            }

            rig.enabled = false;

            // Only the first emote of a session records where to put the player back
            if (!alreadyEmoting)
            {
                DisableCosmetics();
                archivePosition = GorillaTagger.Instance.transform.position;
                GTPlayer.Instance.GetControllerTransform(false).parent.rotation *= Quaternion.Euler(0f, 180f, 0f);
            }

            PlayUI(LoadSound("play"), 0.5f);

            kyle = spawned;
            kyle.transform.position = rig.transform.Find("rig/body_pivot").position - new Vector3(0f, 1.15f, 0f);
            kyle.transform.rotation = rig.transform.Find("rig/body_pivot").rotation;
            kyle.transform.Find("KyleRobot/RobotKile").gameObject.GetComponent<Renderer>().renderingLayerMask = 0;

            animator.enabled = true;
            animation.wrapMode = emote.loop ? WrapMode.Loop : WrapMode.Default;
            animator.Play(animation.name);

            CurlFingers(emote.fingers);

            AudioClip sound = LoadSound(emote.sound);
            AudioSource source = AudioOut;
            source.volume = 0.5f;
            source.loop = emote.loop;
            if (sound != null)
            {
                if (emote.loop)
                {
                    source.clip = sound;
                    source.Play();
                }
                else
                    source.PlayOneShot(sound);
            }

            Recorder recorder = GorillaTagger.Instance.myRecorder;
            if (recorder != null && sound != null)
            {
                recorder.SourceType = Recorder.InputSourceType.AudioClip;
                recorder.AudioClip = sound;
                recorder.RestartRecording(true);
            }

            emoteLooping = emote.loop;
            emoteEnd = Time.time + animation.length;
            return true;
        }

        private static void StopEmote()
        {
            if (kyle == null)
                return;

            Object.Destroy(kyle);
            kyle = null;

            AudioOut.Stop();

            if (VRRig.LocalRig != null)
            {
                VRRig.LocalRig.enabled = true;
                EnableCosmetics();
            }

            Recorder recorder = GorillaTagger.Instance.myRecorder;
            if (recorder != null)
            {
                recorder.SourceType = Recorder.InputSourceType.Microphone;
                recorder.AudioClip = null;
                recorder.RestartRecording(true);
            }

            GorillaTagger.Instance.transform.position = archivePosition;
            GTPlayer.Instance.GetControllerTransform(false).parent.rotation *= Quaternion.Euler(0f, 180f, 0f);
        }

        private static Vector3 World2Player(Vector3 world) =>
            world - GorillaTagger.Instance.bodyCollider.transform.position + GorillaTagger.Instance.transform.position;

        // Keeps the rig and the player on top of the dancing model
        private static void FollowEmote()
        {
            VRRig rig = VRRig.LocalRig;
            rig.enabled = false;

            Transform spine = kyle.transform.Find("KyleRobot/ROOT/Hips/Spine1/Spine2");
            Transform leftHand = spine.Find("LeftShoulder/LeftUpperArm/LeftArm/LeftHand");
            Transform rightHand = spine.Find("RightShoulder/RightUpperArm/RightArm/RightHand");

            GorillaTagger.Instance.transform.position = World2Player(kyle.transform.position + kyle.transform.forward * 1.5f + new Vector3(0f, 1.15f, 0f)) + new Vector3(0f, 0.5f, 0f);
            GorillaTagger.Instance.leftHandTransform.position = GorillaTagger.Instance.bodyCollider.transform.position;
            GorillaTagger.Instance.rightHandTransform.position = GorillaTagger.Instance.bodyCollider.transform.position;
            GorillaTagger.Instance.rigidbody.linearVelocity = Vector3.zero;

            rig.transform.position = spine.position - spine.right / 2.5f;
            rig.transform.rotation = Quaternion.Euler(0f, spine.rotation.eulerAngles.y, 0f);

            rig.leftHand.rigTarget.transform.position = leftHand.position;
            rig.rightHand.rigTarget.transform.position = rightHand.position;
            rig.leftHand.rigTarget.transform.rotation = leftHand.rotation * Quaternion.Euler(0, 0, 75);
            rig.rightHand.rigTarget.transform.rotation = rightHand.rotation * Quaternion.Euler(180, 0, -75);
            rig.head.rigTarget.transform.rotation = spine.Find("Neck/Head").rotation * Quaternion.Euler(0f, 0f, 90f);
        }
        #endregion

        #region Module
        private static int requested = -1, active = -1;

        private static bool PcStopHeld => !XRSettings.isDeviceActive && Keyboard.current != null && Keyboard.current.vKey.isPressed;

        public static void StopCurrent()
        {
            if (active >= 0)
                Manager.Toggle(EmoteModuleName(active));
        }

        // Button turned off: end the emote if it is the one playing
        private static void End(int index)
        {
            if (requested == index)
                requested = -1;

            if (active != index)
                return;

            active = -1;
            StopEmote();
        }

        // Runs every frame for each emote button that is on
        private static void Run(int index)
        {
            if (GTPlayer.Instance == null || VRRig.LocalRig == null || !EnsureDownloaded(index) || !LoadBundle())
                return;

            if (requested == index && active != index)
            {
                // Only one emote at a time: switching turns the old button off, which puts the player back first
                if (active >= 0)
                    Manager.Toggle(EmoteModuleName(active));

                requested = -1;
                if (!StartEmote(AllEmotes[index]))
                {
                    Manager.Toggle(EmoteModuleName(index));
                    return;
                }

                active = index;
            }

            if (active != index || kyle == null)
                return;

            // Left joystick click (V on PC) also stops it
            if (Controllers.leftJoystickClick || PcStopHeld)
            {
                Manager.Toggle(EmoteModuleName(index));
                return;
            }

            if (!emoteLooping && Time.time > emoteEnd)
            {
                Manager.Toggle(EmoteModuleName(index));
                return;
            }

            FollowEmote();
        }
        #endregion
    }
}
