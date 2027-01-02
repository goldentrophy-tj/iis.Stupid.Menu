/*
 * ii's Stupid Menu  Libraries/Audio/SpeechListener.cs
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
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Interface;
using iiMenu.Libraries.QuickVoskWS;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Windows.Speech;
using static iiMenu.Frontend.Prompts;
using static iiMenu.Libraries.Core.Assets;

namespace iiMenu.Libraries.Audio
{
    /// <summary>
    /// The only speech recognizer in the menu. Mods hook onto it, and it runs only while something is hooked.
    /// </summary>
    public static class SpeechListener
    {
        public sealed class Hook
        {
            public string[] Phrases; // null listens for free speech
            public Action<string> Heard;
            public Action<string> Hypothesis;
            public Action Ready;
            public Action Failed;
            public bool Alone; // every other hook hears nothing until this one stops
            public Action Finished;
        }

        private static readonly Dictionary<string, Hook> hooks = new Dictionary<string, Hook>();
        private static readonly List<Hook> waiting = new List<Hook>();

        private static KeywordRecognizer keywords;
        private static DictationRecognizer dictation;
        private static LocalSpeech localSpeech;
        private static string[] activePhrases;
        private static Coroutine loop;
        private static bool restart;
        private static bool hooksChanged;
        private static int playedUndos;

        private const float FinishTime = 15f;
        private static Hook served;
        private static bool finishing;
        private static float finishBy;
        private static bool ownsServer;

        private static Hook Alone => hooks.Values.FirstOrDefault(hook => hook.Alone);
        public static bool Paused => Alone != null;

        // Windows dictation instead of QuickVosk for free speech
        public static bool legacyDictation;

        public static void Listen(string key, Hook hook)
        {
            if (!PhraseRecognitionSystem.isSupported)
            {
                Notifications.SendFormat("red", "ERROR", "Voice recognition is not supported on this device.", 4000);
                hook.Failed?.Invoke();
                return;
            }

            hooks[key] = hook;
            hooksChanged = true;
            waiting.Add(hook);

            if (loop == null)
                loop = Coroutines.instance.StartCoroutine(Run());
        }

        public static void Stop(string key)
        {
            if (hooks.TryGetValue(key, out Hook hook) && hook.Alone)
                finishing = false;

            hooksChanged |= hooks.Remove(key);
        }

        /// <summary>Stops recording, waits for the last words, then removes the hook and calls Finished.</summary>
        public static void Finish(string key)
        {
            if (finishing || !hooks.TryGetValue(key, out Hook hook))
                return;

            finishing = true;
            finishBy = Time.unscaledTime + (served == hook && (localSpeech != null || dictation != null) ? FinishTime : 0f);

            if (served != hook)
                return;

            localSpeech?.Finish();
            dictation?.Stop();
        }

        public static void Restart() =>
            restart = true;

        // Recognizers are only created and disposed here, never from inside one of their own events.
        private static IEnumerator Run()
        {
            bool free = false, legacy = false;
            Hook alone = null;
            string[] phrases = null;
            hooksChanged = true;

            while (hooks.Count > 0)
            {
                if (hooksChanged || legacy != (free && legacyDictation))
                {
                    hooksChanged = false;
                    alone = Alone;
                    IEnumerable<Hook> heard = alone != null ? new[] { alone } : (IEnumerable<Hook>)hooks.Values;
                    free = heard.Any(hook => hook.Phrases == null);
                    legacy = free && legacyDictation;
                    phrases = legacy ? null : heard
                        .Where(hook => hook.Phrases != null)
                        .SelectMany(hook => hook.Phrases)
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .OrderBy(phrase => phrase, StringComparer.OrdinalIgnoreCase)
                        .ToArray();
                }

                bool current = served == alone && (legacy
                    ? dictation != null
                    : dictation == null && activePhrases != null && (activePhrases == phrases || activePhrases.SequenceEqual(phrases)) && localSpeech != null == free);

                if (!current || restart && Application.isFocused && !finishing)
                {
                    restart = false;
                    Dispose();
                    yield return null;

                    if (legacy)
                    {
                        PhraseRecognitionSystem.Shutdown();
                        while (PhraseRecognitionSystem.Status == SpeechSystemStatus.Running)
                            yield return null;
                    }

                    // The hooks can change while waiting, so work out what is needed again.
                    if (hooksChanged || legacy != (free && legacyDictation))
                        continue;

                    served = alone;
                    Start(phrases, free && !legacy);
                }
                else
                {
                    if (waiting.Count > 0)
                    {
                        foreach (Hook hook in waiting.ToArray())
                        {
                            if (hooks.ContainsValue(hook))
                            {
                                if (alone != null && hook != alone)
                                    continue;

                                hook.Ready?.Invoke();
                            }
                            waiting.Remove(hook);
                        }
                    }
                    localSpeech?.Poll(Partial, Result);
                }

                if (finishing && (Time.unscaledTime >= finishBy || localSpeech?.Finished == true))
                {
                    Hook finished = Alone;
                    foreach (string key in hooks.Where(pair => pair.Value == finished).Select(pair => pair.Key).ToArray())
                        Stop(key);
                    finished?.Finished?.Invoke();
                }

                yield return null;
            }

            Dispose();
            served = null;
            waiting.Clear();
            restart = false;
            PhraseRecognitionSystem.Shutdown();
            loop = null;
        }

        private static void Start(string[] phrases, bool local)
        {
            try
            {
                if (phrases != null)
                {
                    activePhrases = phrases;
                    if (phrases.Length > 0)
                    {
                        keywords = new KeywordRecognizer(phrases);
                        keywords.OnPhraseRecognized += args => Dispatch(args.text);
                        keywords.Start();
                    }

                    if (local)
                        StartLocal();

                    return;
                }

                DictationRecognizer recognizer = new DictationRecognizer();
                dictation = recognizer;
                playedUndos = 0;

                recognizer.DictationResult += (text, confidence) =>
                {
                    if (dictation != recognizer)
                        return;

                    Result(text);
                };

                recognizer.DictationHypothesis += text =>
                {
                    if (dictation != recognizer)
                        return;

                    Partial(text);
                };

                recognizer.DictationComplete += cause =>
                {
                    if (dictation != recognizer)
                        return;

                    Log($"Completion cause: {cause}");
                    if (finishing)
                    {
                        finishBy = 0f;
                        return;
                    }

                    if (cause == DictationCompletionCause.MicrophoneUnavailable)
                        Fail("Speech recognition cannot use your microphone.");
                    else if (cause == DictationCompletionCause.NetworkFailure || cause == DictationCompletionCause.UnknownError)
                        Fail("Speech recognition was lost. Check your internet connection.");
                    else
                        restart = true;
                };

                recognizer.DictationError += (error, hresult) =>
                {
                    if (dictation != recognizer)
                        return;

                    Logs.LogError($"Dictation error: {error}; HResult = {hresult}.");
                    if (served != null)
                        Fail("Turn on Online speech recognition in the Windows Settings under Privacy, Speech.");
                    else if (error.Contains("Dictation support is not enabled on this device"))
                    {
                        Fail("Online Speech Recognition is not enabled on this device.");
                        Prompt("Online Speech Recognition is not enabled on your device. Would you like to open the Settings page to enable it?",
                            ("Yes", () => { Files.Start("ms-settings:privacy-speech"); Prompt("Once you enable Online Speech Recognition, turn the mod back on!", ("Ok", null)); }),
                            ("No", () => Prompt("Voice mods that transcribe speech will not work until you enable Online Speech Recognition.", ("Ok", null))));
                    }
                };

                recognizer.Start();
            }
            catch (Exception exc)
            {
                Logs.LogError($"Could not start speech recognition: {exc}");
                Fail(served != null ? "Could not use your microphone. Connect one or allow it in the Windows Settings." : "Could not start listening.");
            }
        }

        private static void StartLocal()
        {
            if (!QuickVosk.ProgramExists)
            {
                if (served != null)
                {
                    Fail("Speech recognition needs QuickVosk. Turn on Legacy Dictation to use Windows instead.");
                    return;
                }

                Fail("Speech recognition needs QuickVosk.");
                Prompt("This mod requires the \"QuickVosk\" library. Would you like to automatically download it? (100mb) Turn the mod back on once it has downloaded.",
                    ("Yes", () => Coroutines.instance.StartCoroutine(QuickVosk.DownloadProgram())), ("No", null));
                return;
            }

            playedUndos = 0;
            ownsServer |= served != null && !QuickVosk.Running;
            QuickVosk.EnsureServer();
            localSpeech = new LocalSpeech(QuickVosk.TranscribeAudio);
        }

        private static void Partial(string text)
        {
            Log($"Hypothesis: {text}");
            if (served != Alone)
                return;

            if (served != null)
            {
                served.Hypothesis?.Invoke(ApplyUndo(text));
                return;
            }

            PlayUndos(text);
            string edited = ApplyUndo(text);
            foreach (Hook hook in hooks.Values.ToArray())
                hook.Hypothesis?.Invoke(edited);
        }

        private static void Result(string text)
        {
            Log($"Dictation result: {text}");
            if (served != Alone)
                return;

            if (served != null)
            {
                served.Heard?.Invoke(ApplyUndo(text));
                return;
            }

            PlayUndos(text);
            playedUndos = 0;

            // QuickVosk punctuates, which would stop "cancel." from matching
            Dispatch(text.TrimEnd('.', '!', '?'), true);
        }

        private static void Dispose()
        {
            localSpeech?.Dispose();
            localSpeech = null;
            activePhrases = null;

            if (ownsServer && served != Alone)
            {
                ownsServer = false;
                QuickVosk.StopServer();
            }

            KeywordRecognizer oldKeywords = keywords;
            DictationRecognizer oldDictation = dictation;
            keywords = null;
            dictation = null;

            if (oldKeywords != null)
            {
                try { if (oldKeywords.IsRunning) oldKeywords.Stop(); } catch (Exception swallowed) { Logs.Debug(swallowed); }
                try { oldKeywords.Dispose(); } catch (Exception swallowed) { Logs.Debug(swallowed); }
            }

            if (oldDictation != null)
            {
                try { oldDictation.Stop(); } catch (Exception swallowed) { Logs.Debug(swallowed); }
                try { oldDictation.Dispose(); } catch (Exception swallowed) { Logs.Debug(swallowed); }
            }
        }

        // A failed dictation leaves the phrase-only hooks alone, since those work without it.
        private static void Fail(string reason)
        {
            Hook alone = Alone;
            finishing &= alone == null;
            bool free = alone != null || hooks.Values.Any(hook => hook.Phrases == null);
            Notifications.SendFormat("red", "ERROR", reason, 4000);

            foreach (KeyValuePair<string, Hook> pair in hooks.ToArray())
            {
                if (free && pair.Value.Phrases != null || alone != null && pair.Value != alone)
                    continue;

                hooks.Remove(pair.Key);
                hooksChanged = true;
                pair.Value.Failed?.Invoke();
            }
        }

        // fromSpeech marks a free speech transcript, as opposed to a phrase the keyword recognizer heard
        private static void Dispatch(string text, bool fromSpeech = false)
        {
            if (served != Alone)
                return;

            bool free = dictation != null || localSpeech != null;
            if (free)
                text = ApplyUndo(text);

            if (text.Length == 0)
                return;

            KeyValuePair<string, Hook>[] snapshot = hooks.ToArray();
            string spoken = Normalize(text);
            bool claimed = false;

            foreach (KeyValuePair<string, Hook> pair in snapshot)
            {
                string match = pair.Value.Phrases?.FirstOrDefault(phrase => Normalize(phrase) == spoken);
                if (match == null)
                    continue;

                claimed = true;
                // With QuickVosk the keyword recognizer is still running and has already reported this one
                if (!fromSpeech || dictation != null)
                    Invoke(pair, match);
            }

            // A wake word or command said on its own is not passed on as speech.
            if (free && !claimed && (fromSpeech || dictation != null))
                foreach (KeyValuePair<string, Hook> pair in snapshot)
                    if (pair.Value.Phrases == null)
                        Invoke(pair, text);
        }

        private static void Invoke(KeyValuePair<string, Hook> pair, string text)
        {
            if (hooks.TryGetValue(pair.Key, out Hook hook) && hook == pair.Value)
                hook.Heard?.Invoke(text);
        }

        private static string Normalize(string text) =>
            Regex.Replace(text.ToLowerInvariant(), @"[^a-z0-9 ]", "").Trim();

        public static string ApplyUndo(string text)
        {
            List<string> words = new List<string>();
            foreach (string word in text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (!IsUndo(word))
                    words.Add(word);
                else if (words.Count > 0)
                    words.RemoveAt(words.Count - 1);
            }

            return string.Join(" ", words);
        }

        private static bool IsUndo(string word) =>
            word.Trim('.', ',', '!', '?').Equals("undo", StringComparison.OrdinalIgnoreCase);

        private static void PlayUndos(string text)
        {
            int undos = text.Split(' ').Count(IsUndo);
            if (undos <= playedUndos)
                return;

            playedUndos = undos;
            if (!Frontend.Settings.dynamicSounds)
                return;

            int sound = UnityEngine.Random.Range(1, 21);
            LoadServerSound($"Audio/Mods/Undo/{sound}.ogg",
                clip => Modules.Categories.Settings.DictationPlay(clip, Frontend.Settings.buttonClickVolume / 10f));
        }

        private static void Log(string message)
        {
            if (Modules.Categories.Settings.debugDictation)
                Logs.Log(message);
        }
    }
}
