/*
 * ii's Stupid Menu  Modules/Classes/Access/MenuReader.cs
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
using iiMenu.Frontend;
using iiMenu.Frontend.Classes;
using iiMenu.Libraries.Audio;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Language;
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Security;
using System.Threading;
using UnityEngine;
using UnityEngine.InputSystem;
using static iiMenu.Frontend.Core;
using static iiMenu.Frontend.Settings;

namespace iiMenu.Modules.Classes.Access
{
    /// <summary>Says the name, state and tooltip of the button you point at, and what it became after a press.</summary>
    public static class MenuReader
    {
        private const float Dwell = 0.25f, FingerReach = 0.05f;

        public static readonly string[] VoiceNames = { "Computer", "Narrator" };
        public static int VoiceKind;
        public static int Speed = 5;
        public static bool NamesOnly;

        private static readonly List<ButtonCollider> buttons = new List<ButtonCollider>();
        private static bool on, waiting;
        private static Transform listed;
        private static string pointed, spoken;
        private static float since;
        private static Prompts.PromptData prompt;
        private static GameObject player;
        private static int asked;

        public static void Enable() => on = true;

        public static void Disable()
        {
            on = false;
            asked++;
            buttons.Clear();
            listed = null;
            pointed = spoken = null;
            prompt = null;
            SystemVoice.Stop();
            if (player != null)
                UnityEngine.Object.Destroy(player);
            player = null;
        }

        public static void Update()
        {
            if (menu == null)
            {
                pointed = spoken = null;
                prompt = null;
                return;
            }
            if (Prompts.CurrentPrompt != prompt)
            {
                prompt = Prompts.CurrentPrompt;
                if (prompt != null)
                {
                    spoken = null;
                    Say(Plain(prompt.Message));
                    return;
                }
            }

            string now = Pointed(out ButtonCollider button);
            if (now != pointed)
            {
                pointed = now;
                since = Time.unscaledTime;
                waiting = now != null;
            }
            if (!waiting || Time.unscaledTime < since + Dwell)
                return;
            waiting = false;
            if (now == spoken)
                return;
            spoken = now;
            string words = Describe(now, button);
            if (!string.IsNullOrEmpty(words))
                Say(words);
        }

        /// <summary>Called after a button of the menu was pressed.</summary>
        public static void Pressed(string name)
        {
            if (!on)
                return;
            Module module = Manager.GetIndex(name);
            if (module == null || module.label)
                return;
            waiting = false;
            if (module.incremental)
                Say(Plain(module.RenderName));
            else if (module.isTogglable)
                Say(module.enabled ? "On" : "Off");
        }

        #region What you point at
        private static string Pointed(out ButtonCollider button)
        {
            button = null;
            if (clickGUI)
                return null;
            if (joystickMenu)
            {
                if (Prompts.CurrentPrompt != null)
                    return "PromptOption" + joystickButtonSelected;
                return lastRenderButtons != null && joystickButtonSelected >= 0 && joystickButtonSelected < lastRenderButtons.Length ? lastRenderButtons[joystickButtonSelected]?.name : null;
            }

            if (menuLayout != listed || buttons.Count == 0 || buttons[0] == null)
            {
                listed = menuLayout;
                buttons.Clear();
                buttons.AddRange(menu.GetComponentsInChildren<ButtonCollider>());
            }

            if (isOnPC)
            {
                if (TPC != null && Mouse.current != null)
                    button = Hit(TPC.ScreenPointToRay(Mouse.current.position.ReadValue()));
            }
            else if (Manager.GetIndex("Menu Pointer")?.enabled == true)
                button = Categories.Settings.menuPointerHovered;
            else if (reference != null)
                button = Nearest(reference.transform.position, FingerReach * References.Player.scale);

            return button == null ? null : button.relatedText + "|" + button.settingsFor + "|" + button.favoriteFor + "|" + button.bindFor + "|" + button.dropdownFor + (button.incremental ? button.positive ? "+" : "-" : "");
        }

        private static ButtonCollider Hit(Ray ray)
        {
            ButtonCollider found = null;
            float distance = 50f;
            foreach (ButtonCollider button in buttons)
                if (button != null && button.isActiveAndEnabled && button.TryGetComponent(out Collider collider) && collider.Raycast(ray, out RaycastHit hit, distance))
                    (found, distance) = (button, hit.distance);
            return found;
        }

        private static ButtonCollider Nearest(Vector3 finger, float distance)
        {
            ButtonCollider found = null;
            foreach (ButtonCollider button in buttons)
            {
                if (button == null || !button.isActiveAndEnabled || !button.TryGetComponent(out Collider collider))
                    continue;
                float away = Vector3.Distance(collider.ClosestPoint(finger), finger);
                if (away < distance)
                    (found, distance) = (button, away);
            }
            return found;
        }

        private static string Describe(string key, ButtonCollider button)
        {
            if (key == null)
                return null;
            string name = button != null ? button.relatedText : key;
            if (button != null)
            {
                if (!string.IsNullOrEmpty(button.settingsFor)) return "Settings of " + NameOf(button.settingsFor);
                if (!string.IsNullOrEmpty(button.favoriteFor)) return (favorites.Contains(button.favoriteFor) ? "Remove favorite " : "Favorite ") + NameOf(button.favoriteFor);
                if (!string.IsNullOrEmpty(button.bindFor)) return "Bind " + NameOf(button.bindFor);
                if (!string.IsNullOrEmpty(button.dropdownFor)) return "List of " + NameOf(button.dropdownFor);
                if (button.dropdownClose) return "Close list";
                if (button.incremental) return (button.positive ? "Next, " : "Previous, ") + NameOf(name);
            }
            if (string.IsNullOrEmpty(name))
                return null;
            if (name.StartsWith("PromptOption"))
                return int.TryParse(name.Substring("PromptOption".Length), out int option) && prompt?.Options != null && option < prompt.Options.Length ? Plain(prompt.Options[option].Text) : null;

            Module module = Manager.GetIndex(name);
            if (module == null)
                return name switch
                {
                    "PreviousPage" => "Previous page",
                    "NextPage" => "Next page",
                    _ => name.StartsWith("Global ") ? name.Substring("Global ".Length) : name
                };
            string words = Plain(module.RenderName);
            if (module.label)
                return words;
            if (module.isTogglable && !module.incremental)
                words += module.enabled ? ", on" : ", off";
            return NamesOnly || string.IsNullOrEmpty(module.toolTip) ? words : words + ". " + Plain(module.toolTip);
        }

        private static string NameOf(string name) => Plain(Manager.GetIndex(name)?.RenderName ?? name);

        private static string Plain(string text) => text == null ? "" : Strings.NoRichtextTags(text).Replace("[", ", ").Replace("]", "").Trim();
        #endregion

        #region Saying it
        private static void Say(string words)
        {
            int number = ++asked;
            if (translate)
            {
                string other = Translations.TranslateText(words, done => { if (on && number == asked) Speak(done, number); });
                if (Translations.translateCache.ContainsKey(words))
                    Speak(other, number);
                return;
            }
            Speak(words, number);
        }

        private static void Speak(string words, int number)
        {
            if (VoiceKind == 0 && SystemVoice.Say(words, translate ? Translations.language : "en", Speed))
                return;
            Coroutines.instance.StartCoroutine(Transcription.TranscribeText(words, clip =>
            {
                if (clip == null || !on || number != asked)
                    return;
                if (player == null)
                {
                    player = new GameObject("iiMenu_MenuReader");
                    UnityEngine.Object.DontDestroyOnLoad(player);
                    player.AddComponent<AudioSource>().spatialBlend = 0f;
                }
                AudioSource source = player.GetComponent<AudioSource>();
                source.Stop();
                source.clip = clip;
                source.Play();
            }));
        }
        #endregion
    }

    /// <summary>The voice that comes with Windows. It needs no internet and answers at once.</summary>
    internal static class SystemVoice
    {
        private const int SpeakSlot = 20, RateSlot = 28, VolumeSlot = 30;
        private const uint Async = 1, Purge = 2, Xml = 8;
        private const int NotInitialized = unchecked((int)0x800401F0);

        [DllImport("ole32.dll")] private static extern int CoCreateInstance(ref Guid type, IntPtr outer, uint context, ref Guid wanted, out IntPtr made);
        [DllImport("ole32.dll")] private static extern int CoInitializeEx(IntPtr reserved, uint kind);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int SpeakCall(IntPtr self, [MarshalAs(UnmanagedType.LPWStr)] string words, uint flags, IntPtr number);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int RateCall(IntPtr self, int rate);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int VolumeCall(IntPtr self, ushort volume);

        // Language ids of Windows for the codes of the menu. A voice of that language is only used when it is installed
        private static readonly Dictionary<string, string> ids = new Dictionary<string, string>
        {
            ["en"] = "409", ["es"] = "C0A", ["fr"] = "40C", ["de"] = "407", ["ja"] = "411", ["it"] = "410", ["pt"] = "416", ["nl"] = "413", ["ru"] = "419", ["pl"] = "415", ["ar"] = "401", ["fa"] = "429", ["iw"] = "40D"
        };

        private static IntPtr voice;
        private static volatile bool failed;
        internal static ushort Volume = 100;

        private static T Call<T>(int slot) where T : Delegate =>
            Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(voice), slot * IntPtr.Size));

        private static bool Open()
        {
            if (voice != IntPtr.Zero)
                return true;
            try
            {
                Guid type = new Guid("96749377-3391-11D2-9EE3-00C04F797396"), wanted = new Guid("6C44DF74-72B9-4992-A1EC-EF996E0422D4");
                int result = CoCreateInstance(ref type, IntPtr.Zero, 23, ref wanted, out voice);
                if (result == NotInitialized && CoInitializeEx(IntPtr.Zero, 0) >= 0)
                    result = CoCreateInstance(ref type, IntPtr.Zero, 23, ref wanted, out voice);
                if (result < 0)
                    voice = IntPtr.Zero;
            }
            catch (Exception e)
            {
                voice = IntPtr.Zero;
                Logs.Debug(e);
            }
            failed = voice == IntPtr.Zero;
            return !failed;
        }

        private sealed class Order
        {
            public string words, language;
            public int speed;
        }

        private static readonly AutoResetEvent wake = new AutoResetEvent(false);
        private static Order next;
        private static Thread thread;

        /// <summary>Stops what is being said and says this. False when this computer has no voice. Windows can take half a second to start, so a thread talks to it.</summary>
        public static bool Say(string words, string language, int speed)
        {
            if (failed)
                return false;
            Interlocked.Exchange(ref next, new Order { words = words, language = language ?? "en", speed = speed });
            if (thread == null)
            {
                thread = new Thread(Work) { IsBackground = true, Name = "iiMenu_MenuReader" };
                thread.Start();
            }
            wake.Set();
            return true;
        }

        /// <summary>Goes quiet. The voice stays open for the next time.</summary>
        public static void Stop()
        {
            if (thread != null)
                Say("", "en", 5);
        }

        private static void Work()
        {
            while (wake.WaitOne())
            {
                Order order = Interlocked.Exchange(ref next, null);
                if (order == null)
                    continue;
                if (!Open())
                    return;
                try
                {
                    Speak(order);
                }
                catch (Exception e) { Logs.Debug(e); }
            }
        }

        private static void Speak(Order order)
        {
            Call<RateCall>(RateSlot)(voice, Mathf.Clamp(order.speed * 2 - 10, -10, 10));
            Call<VolumeCall>(VolumeSlot)(voice, Volume);
            string safe = SecurityElement.Escape(order.words);
            if (!ids.TryGetValue(order.language, out string id) || Call<SpeakCall>(SpeakSlot)(voice, $"<lang langid=\"{id}\">{safe}</lang>", Async | Purge | Xml, IntPtr.Zero) < 0)
                Call<SpeakCall>(SpeakSlot)(voice, safe, Async | Purge | Xml, IntPtr.Zero);
        }
    }
}
