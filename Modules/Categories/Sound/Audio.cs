/*
 * ii's Stupid Menu  Modules/Categories/Sound/Audio.cs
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

using iiMenu.Modules.Classes.Anime;
using iiMenu.Modules.Classes.Fortnite;
using iiMenu.Modules.Classes.Toys;
using ExitGames.Client.Photon;
using Photon.Pun;
using Photon.Realtime;
using Photon.Voice.Unity;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Audio;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Interface;
using iiMenu.Libraries.Networking;
using iiMenu.Modules.Classes;
using iiMenu.Patches.Voice;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static iiMenu.Libraries.Controls.Controllers;
using static iiMenu.Libraries.Core.Assets;
using static iiMenu.Modules.Classes.GunLibrary;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;
using Security = iiMenu.Core.Security;

namespace iiMenu.Modules.Categories.Sound
{
    public static class Audio
    {
        #region Types
        public class SoundData
        {
            public Voices.Clip Clip;
            public AudioClip AudioClip;
        }
        #endregion

        #region Settings

        public static string Subdirectory = "";

        public static bool AudioIsPlaying;
        public static float RecoverTime = -1f;

        public static GameObject soundboardAudioManager;

        public static readonly Dictionary<string, SoundData> activeSounds = new Dictionary<string, SoundData>();





        public static float sendEffectDelay;

        private static float soundSpamDelay;

        // The receiver wants each send time past the previous one plus cooldown, stored as a float that gets coarse on long running servers
        public static float SoundSpamDelay
        {
            get
            {
                float cooldown = References.LocalRig != null && References.LocalRig.fxSettings != null ? References.LocalRig.fxSettings.GetCallLimiter((int)FXType.PlayHandTap).timeCooldown : 0.3f;
                float step = Mathf.Pow(2f, Mathf.Floor(Mathf.Log(Mathf.Max((float)PhotonNetwork.CurrentTime, 1f), 2f)) - 23f);
                return (Mathf.Round(cooldown / step) + 0.5f) * step + 0.02f;
            }
        }

        private static bool squeakToggle;

        private static bool sirenToggle;

        public static int soundId;
        #endregion

        #region Methods




        public static string librarySearchQuery = "";











        public static void StopAllSounds()
        {
            if (soundboardAudioManager != null)
            {
                soundboardAudioManager.GetComponent<AudioSource>().Stop();
                AudioIsPlaying = false;
                RecoverTime = -1f;
            }

            foreach (Module[] buttonArray in Soundboard.CachedButtons.Values)
            {
                foreach (Module button in buttonArray)
                {
                    if (button != null && button.enabled)
                        button.SetEnabled(false);
                }
            }

            if (Networking.InRoom)
            {
                if (VoiceRecorder.enabled)
                {
                    if (activeSounds != null)
                    {
                        var keys = new HashSet<string>(activeSounds.Keys);

                        foreach (var row in Manager.modules.Values)
                        {
                            foreach (var button in row)
                            {
                                if (keys.Contains(button.name))
                                    button.SetEnabled(false);
                            }
                        }

                        activeSounds.Clear();
                    }
                    Voices.Get().StopAudioClips();

                    ManagerRegistry.NetworkSystem.VoiceConnection.PrimaryRecorder.DebugEchoMode = false;
                }
                else
                {
                    ManagerRegistry.NetworkSystem.VoiceConnection.PrimaryRecorder.SourceType = Recorder.InputSourceType.Microphone;
                    ManagerRegistry.NetworkSystem.VoiceConnection.PrimaryRecorder.AudioClip = null;
                    ManagerRegistry.NetworkSystem.VoiceConnection.PrimaryRecorder.RestartRecording(true);
                    ManagerRegistry.NetworkSystem.VoiceConnection.PrimaryRecorder.DebugEchoMode = false;
                }
            }

            AudioIsPlaying = false;
            RecoverTime = -1f;
        }













        public static void PlayTag(int id, float volume)
        {
            if (!Networking.IsMasterClient)
                Notifications.SendFormat("red", "ERROR", "You are not master client.");
            else
            {
                if (Time.time > sendEffectDelay)
                {
                    object[] soundSendData = { id, volume, false };
                    object[] sendEventData = { PhotonNetwork.ServerTimestamp, Constants.Network.ROOM_SYSTEM, soundSendData };

                    try
                    {
                        PhotonNetwork.RaiseEvent(3, sendEventData, new RaiseEventOptions { Receivers = ReceiverGroup.All }, SendOptions.SendUnreliable);
                    }
                    catch (Exception swallowed) { Logs.Debug(swallowed); }
                    Security.RPCProtection();

                    sendEffectDelay = Time.time + 0.2f;
                }
            }
        }
        private static float botTurnStart;
        private static int botTurn;

        private static void SendBotTaps(int sound)
        {
            if (!Networking.InRoom)
                return;

            int internalBots = PhotonBots.JoinSoundSpam && PhotonBots.CanSendShots ? PhotonBots.ConnectedCount : 0;
            int bots = internalBots + (ExternalPhotonBots.JoinSoundSpam ? ExternalPhotonBots.RoomBots : 0);

            while (botTurn <= bots && Time.time >= botTurnStart + SoundSpamDelay * botTurn / (bots + 1))
            {
                if (botTurn <= internalBots)
                    PhotonBots.SendTap(sound, 0.1f);
                else
                    ExternalPhotonBots.SendTap(sound, 0.1f);
                botTurn++;
            }
        }

        public static void SoundSpam(int soundId, bool constant = false)
        {
            if (rightGrab || constant)
            {
                if (Time.time > soundSpamDelay)
                {
                    soundSpamDelay = Time.time + SoundSpamDelay;
                    botTurnStart = Time.time;
                    botTurn = 1;
                }
                else
                {
                    if (!constant)
                        SendBotTaps(soundId);
                    return;
                }

                if (Networking.InRoom)
                {
                    References.MyRigView?.SendRPC("RPC_PlayHandTap", RpcTarget.All, soundId, false, 0.1f);
                    Security.RPCProtection();
                }
                else
                    References.LocalRig.PlayHandTapLocal(soundId, false, 999999f);
            }
        }

        public static void JmancurlySoundSpam() =>
            SoundSpam(Random.Range(336, 338));

        public static void RandomSoundSpam() =>
            SoundSpam(Random.Range(0, References.Player.materialData.Count));

        public static void CrystalSoundSpam()
        {
            int[] sounds = {
                Random.Range(40,54),
                Random.Range(214,221)
            };
            SoundSpam(sounds[Random.Range(0, 1)]);
        }
        public static void SqueakSoundSpam()
        {
            if (Time.time > soundSpamDelay)
                squeakToggle = !squeakToggle;

            SoundSpam(squeakToggle ? 75 : 76);
        }
        public static void SirenSoundSpam()
        {
            if (Time.time > soundSpamDelay)
                sirenToggle = !sirenToggle;

            SoundSpam(sirenToggle ? 48 : 50);
        }

        public static void CustomSoundSpam() => SoundSpam(soundId);

        private static bool handTapActive;
        private static float handTapStart;

        public static void HandTapGun()
        {
            GunLibrary.Aim(GunData =>
            {
                if (GetGunInput(true))
                {
                    Vector3 target = GunData.NewPointer.transform.position;

                    if (!handTapActive)
                    {
                        handTapActive = true;
                        handTapStart = Time.time;
                    }

                    References.LocalRig.enabled = false;
                    References.LocalRig.transform.position = target + new Vector3(0f, -1f, 0f);
                    References.LocalRig.rightHand.rigTarget.transform.position = target;

                    // Gives the moved rig a moment to reach everyone before the sound plays
                    if (Time.time - handTapStart > 0.1f)
                        SoundSpam(soundId, true);
                }
                else
                    StopHandTapGun();
            }, new GunLibrary.GunSettings { onIdle = StopHandTapGun });
        }

        public static void StopHandTapGun()
        {
            if (!handTapActive)
                return;

            handTapActive = false;
            References.LocalRig.enabled = true;
        }

        /// <summary>Compares the clock of the sound engine with real time. When it runs slow, Windows plays the same bit of sound again until new sound is ready.</summary>
        public class AudioClock
        {
            private const double Window = 2d, LongestFrame = 0.25d, SlowSpeed = 0.85d;

            private double windowReal, windowDsp, lastDsp;
            private double lastReal = double.MinValue;
            private int slowWindows;

            public double Speed { get; private set; } = 1d;

            /// <summary>True once the sound has been slow for two windows in a row. A long frame or a restarted sound engine starts over.</summary>
            public bool Tick(double real, double dsp)
            {
                bool restart = real - lastReal > LongestFrame || dsp < lastDsp;
                lastReal = real;
                lastDsp = dsp;

                if (!restart && real - windowReal < Window)
                    return false;

                if (!restart)
                    Speed = (dsp - windowDsp) / (real - windowReal);
                slowWindows = !restart && Speed < SlowSpeed ? slowWindows + 1 : 0;
                windowReal = real;
                windowDsp = dsp;
                return slowWindows >= 2;
            }
        }

        private const int SafeBuffer = 512, LargestBuffer = 1024, MostRepairs = 3;
        private const float RepairCooldown = 30f, ForgetRepairs = 600f;

        private static AudioClock audioClock = new AudioClock();
        private static int gameBuffer;
        private static int repairs;
        private static float lastRepair;
        private static float lastDeviceChange = -1f;
        private static bool measuringAudio;

        public static void EnableAudioRepair()
        {
            audioClock = new AudioClock();
            repairs = 0;
            lastDeviceChange = -1f;
            AudioSettings.OnAudioConfigurationChanged -= AudioDeviceChanged;
            AudioSettings.OnAudioConfigurationChanged += AudioDeviceChanged;

            if (AudioSettings.GetConfiguration().dspBufferSize < SafeBuffer)
                RestartAudio("Fix Audio Doubling was turned on", SafeBuffer);
        }

        public static void AudioRepair()
        {
            // The clock stands still while the game pauses its sound
            if (AudioListener.pause)
            {
                audioClock = new AudioClock();
                return;
            }

            float now = Time.realtimeSinceStartup;
            if (!audioClock.Tick(Time.realtimeSinceStartupAsDouble, AudioSettings.dspTime))
                return;

            if (repairs > 0 && now - lastRepair > ForgetRepairs)
                repairs = 0;
            if (repairs > MostRepairs || repairs > 0 && now - lastRepair < RepairCooldown)
                return;

            lastRepair = now;
            if (++repairs > MostRepairs)
            {
                Logs.LogWarning($"Audio is still slow after {MostRepairs} restarts, giving up. {AudioState(audioClock.Speed)}");
                Notifications.SendFormat("red", "ERROR", "Restarting the audio did not fix it.");
                return;
            }

            string slow = $"{audioClock.Speed * 100d:0}% speed";
            if (RestartAudio($"Audio ran at {slow}", LargerBuffer(), audioClock.Speed))
                Notifications.SendFormat("green", "SUCCESS", $"Your audio was playing at {slow}, so it was restarted.");
            audioClock = new AudioClock();
        }

        public static void DisableAudioRepair()
        {
            AudioSettings.OnAudioConfigurationChanged -= AudioDeviceChanged;
            if (gameBuffer != 0 && AudioSettings.GetConfiguration().dspBufferSize != gameBuffer)
                RestartAudio("Fix Audio Doubling was turned off", gameBuffer);
        }

        public static void RestartAudioNow()
        {
            if (measuringAudio)
                return;

            measuringAudio = true;
            Coroutines.instance.StartCoroutine(Measure());

            IEnumerator Measure()
            {
                double real = Time.realtimeSinceStartupAsDouble, dsp = AudioSettings.dspTime;
                yield return new WaitForSecondsRealtime(1f);
                measuringAudio = false;
                double speed = (AudioSettings.dspTime - dsp) / (Time.realtimeSinceStartupAsDouble - real);
                if (RestartAudio("Restart Audio was pressed", LargerBuffer(), speed))
                    Notifications.SendFormat("green", "SUCCESS", "Restarted your audio.");
            }
        }

        private static void AudioDeviceChanged(bool deviceChanged)
        {
            if (deviceChanged)
                lastDeviceChange = Time.realtimeSinceStartup;
        }

        private static int LargerBuffer()
        {
            int buffer = AudioSettings.GetConfiguration().dspBufferSize;
            return Mathf.Clamp(buffer * 2, SafeBuffer, Mathf.Max(LargestBuffer, buffer));
        }

        private static string AudioState(double speed)
        {
            AudioConfiguration configuration = AudioSettings.GetConfiguration();
            int playing = Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Count(source => source.isPlaying);
            string device = lastDeviceChange < 0f ? "none seen" : $"{Time.realtimeSinceStartup - lastDeviceChange:0} s ago";
            return $"dsp speed {speed:0.00}, sample rate {AudioSettings.outputSampleRate}, buffer {configuration.dspBufferSize}, {playing} sources playing, {1f / Time.smoothDeltaTime:0} fps, device change {device}";
        }

        private static bool RestartAudio(string reason, int buffer, double speed = 1d)
        {
            Logs.Log($"{reason}, restarting audio with buffer {buffer}. {AudioState(speed)}");

            AudioConfiguration configuration = AudioSettings.GetConfiguration();
            if (gameBuffer == 0)
                gameBuffer = configuration.dspBufferSize;
            configuration.dspBufferSize = buffer;

            Dictionary<AudioClip, string> files = new Dictionary<AudioClip, string>();
            foreach (KeyValuePair<string, AudioClip> file in audioFilePool)
                if (file.Value != null)
                    files[file.Value] = file.Key;

            var sources = Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(source => source.clip != null && (source.isPlaying || files.ContainsKey(source.clip)))
                .Select(source => (source, source.clip, playing: source.isPlaying, source.time)).ToArray();
            bool recording = Voices.Instance != null && UnityEngine.Microphone.IsRecording(Voices.Instance.CurrentDevice);

            if (!AudioSettings.Reset(configuration))
            {
                Logs.LogError("Unity could not restart the audio");
                Notifications.SendFormat("red", "ERROR", "Your audio could not be restarted.");
                return false;
            }

            // Sounds that did not come with the game never play again after a reset, so they have to be loaded again
            audioFilePool.Clear();
            EmoteLibrary.sounds.Clear();
            FortAssets.sounds.Clear();
            ToyKit.ReloadSounds();
            AnimeFx.ReloadBundles();
            MicrophoneToggle.onSound = MicrophoneToggle.offSound = null;
            if (Overpowered.ZaWarudo_Start != null)
                Overpowered.ZaWarudo_enableMethod();
            Movement.RestartSourceMovement();

            foreach ((AudioSource source, AudioClip clip, bool playing, float time) in sources)
            {
                if (!files.TryGetValue(clip, out string file))
                {
                    Resume(source, playing, time);
                    continue;
                }

                LoadSoundFromFile(file, loaded =>
                {
                    if (loaded == null || source == null || source.clip != clip)
                        return;
                    source.clip = loaded;
                    Resume(source, playing, time);
                });
            }

            foreach (Speaker speaker in Object.FindObjectsByType<Speaker>(FindObjectsSortMode.None))
                if (speaker.PlaybackStarted)
                    speaker.RestartPlayback();

            if (Networking.InRoom)
                Microphone.ReloadMicrophone();
            else if (recording)
                Voices.Instance.RestartMicrophone();
            return true;
        }

        private static void Resume(AudioSource source, bool playing, float time)
        {
            if (!playing || !source.isActiveAndEnabled)
                return;
            source.time = time;
            source.Play();
        }

        /// <summary>Makes everything that reaches the ears louder. Peaks are turned down shortly before they play, so loud sounds stay clean.</summary>
        public class AudioBoostFilter : MonoBehaviour
        {
            private const int Block = 64, HoldBlocks = 20;
            private const float Ceiling = 0.95f, Release = 0.009f, Glide = 0.1f;

            public static volatile float strength = 1f;
            public static volatile bool running;

            private float[] delay = new float[0];
            private int channels, position, hold;
            private float boost = 1f, gain = 1f, nextGain = 1f, lastNeed = 1f, peak;

            private void OnAudioFilterRead(float[] data, int channelCount)
            {
                running = true;
                if (channels != channelCount)
                {
                    channels = channelCount;
                    delay = new float[Block * 2 * channels];
                    position = 0;
                    peak = 0f;
                }

                float[] buffer = delay;
                int blockLength = Block * channelCount, at = 0;
                while (at < data.Length)
                {
                    int end = Math.Min(data.Length, at + blockLength - position % blockLength);
                    float step = (nextGain - gain) / Block;
                    float level = gain + step * (position % blockLength / channelCount);
                    float highest = peak;
                    int slot = position;

                    while (at < end)
                    {
                        for (int c = 0; c < channelCount; c++, at++, slot++)
                        {
                            float sample = data[at];
                            if (!(sample < 1000f && sample > -1000f))
                                sample = 0f;
                            if (sample > highest)
                                highest = sample;
                            else if (-sample > highest)
                                highest = -sample;
                            data[at] = buffer[slot] * level;
                            buffer[slot] = sample;
                        }
                        level += step;
                    }

                    peak = highest;
                    position = slot % buffer.Length;
                    if (slot % blockLength == 0)
                        NextBlock();
                }
            }

            private void NextBlock()
            {
                boost += (strength - boost) * Glide;
                float need = peak * boost > Ceiling ? Ceiling / peak : boost;
                float wanted = Math.Min(need, lastNeed);
                lastNeed = need;
                peak = 0f;
                gain = nextGain;

                // Holding between the waves of a low sound keeps the gain from wobbling with them
                if (wanted < boost && wanted < gain * 1.02f)
                    hold = HoldBlocks;

                if (wanted < gain)
                    nextGain = wanted;
                else if (hold > 0)
                    hold--;
                else
                    nextGain += (wanted - gain) * Release;
            }
        }

        public static float audioBoost = 2f;
        private static float nextBoostCheck;

        public static void AudioBoost()
        {
            AudioBoostFilter.strength = audioBoost;
            if (Time.realtimeSinceStartup < nextBoostCheck)
                return;

            nextBoostCheck = Time.realtimeSinceStartup + 0.25f;
            if (!AudioBoostFilter.running)
            {
                // Filters of several enabled listeners stack, so only one may exist
                RemoveBoostFilters(0f);
                AudioListener listener = Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).FirstOrDefault(found => found.enabled);
                if (listener != null)
                    listener.gameObject.AddComponent<AudioBoostFilter>();
            }
            AudioBoostFilter.running = false;
        }

        public static void DisableAudioBoost()
        {
            AudioBoostFilter.strength = 1f;
            RemoveBoostFilters(0.25f);
        }

        private static void RemoveBoostFilters(float delay)
        {
            foreach (AudioBoostFilter filter in Object.FindObjectsByType<AudioBoostFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Object.Destroy(filter, delay);
        }

        [RunOnLaunch(LaunchPriority.Sound)]
        public static void Initialize()
        {
            try
            {
                Soundboard.LoadSoundboard(false);
            }
            catch (Exception exc)
            {
                Logs.LogError(
                $"Error with Sound.LoadSoundboard() at {exc.StackTrace}: {exc.Message}");
            }
        }
        #endregion
    }
}
