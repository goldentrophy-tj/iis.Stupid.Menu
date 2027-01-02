/*
 * ii's Stupid Menu  Modules/Classes/Computer/CustomComputer.cs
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

using BepInEx;
using BepInEx.Bootstrap;
using GorillaNetworking;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Audio;
using iiMenu.Libraries.Networking;
using Photon.Pun;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static iiMenu.Frontend.Core;
using static iiMenu.Frontend.Keyboard;
using static iiMenu.Frontend.Prompts;
using static iiMenu.Frontend.Settings;
using ComputerState = GorillaNetworking.GorillaComputer.ComputerState;
using LocalPlayer = iiMenu.Libraries.Networking.LocalPlayer;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Computer
{
    /// <summary>Puts the menu's own computer over every computer in the game. They all show the same page.</summary>
    public static class CustomComputer
    {
        private const float Range = 12f;
        private const float RefreshDelay = 0.1f;

        private static readonly List<ComputerTerminal> terminals = new List<ComputerTerminal>();
        private static readonly Stack<Page> pages = new Stack<Page>();
        private static readonly ComputerView view = new ComputerView();

        private static bool active;
        private static string look;
        private static float nextLookCheck;
        private static float nextRefresh;

        public static void Enable()
        {
            active = true;
            look = MenuLookSignature();
            GoHome();
            foreach (GorillaComputerTerminal terminal in Object.FindObjectsByType<GorillaComputerTerminal>(FindObjectsSortMode.None))
                Add(terminal);
        }

        public static void Disable()
        {
            active = false;
            GoHome();
            foreach (ComputerTerminal terminal in terminals)
                terminal.Remove();
            terminals.Clear();
        }

        public static void Add(GorillaComputerTerminal game)
        {
            if (active && ComputerTerminal.Fits(game) && terminals.All(terminal => terminal.Game != game))
                terminals.Add(new ComputerTerminal(game, Press));
        }

        public static void Update()
        {
            if (Time.unscaledTime > nextLookCheck)
            {
                nextLookCheck = Time.unscaledTime + 0.5f;
                string current = MenuLookSignature();
                if (current != look)
                {
                    look = current;
                    foreach (ComputerTerminal terminal in terminals)
                        terminal.Remove();
                }
            }

            Vector3 head = References.HeadCollider.transform.position;
            bool refresh = Time.unscaledTime > nextRefresh;
            bool anyShown = false;
            for (int i = terminals.Count - 1; i >= 0; i--)
            {
                ComputerTerminal terminal = terminals[i];
                if (terminal.Game == null)
                {
                    terminal.Remove();
                    terminals.RemoveAt(i);
                    continue;
                }

                refresh |= terminal.Show(terminal.Game.isActiveAndEnabled && (terminal.Game.transform.position - head).sqrMagnitude < Range * Range);
                if (!terminal.Shown) continue;

                anyShown = true;
                terminal.Follow();
            }

            if (refresh && anyShown)
                Refresh();
        }

        private static void Refresh()
        {
            nextRefresh = Time.unscaledTime + RefreshDelay;

            view.Rows.Clear();
            view.Body = "";
            view.BodyFont = null;
            view.FirstRow = 0;
            view.Selected = -1;
            view.Status = PhotonNetwork.InRoom ? $"{PhotonNetwork.CurrentRoom.Name}  {PhotonNetwork.CurrentRoom.PlayerCount}/{PhotonNetwork.CurrentRoom.MaxPlayers}"
                : References.Computer != null && References.Computer.screenText.IsFailed ? "No connection" : "Not in a room";

            Page page = pages.Peek();
            view.Title = page.Title;
            view.Footer = page.Hint;
            page.Draw(view);

            view.Title = Strings.FollowMenuSettings(view.Title);
            view.Footer = Strings.FollowMenuSettings(view.Footer);
            for (int i = 0; i < view.Rows.Count; i++)
            {
                ComputerView.Row row = view.Rows[i];
                view.Rows[i] = new ComputerView.Row(Strings.FollowMenuSettings(row.Text), row.Value, row.On);
            }

            foreach (ComputerTerminal terminal in terminals.Where(terminal => terminal.Shown))
                terminal.Render(view);
        }

        private static void Press(string key, bool leftHand)
        {
            Sounds.Play(Sounds.DefaultSounds["Button"], overlapHand: true, leftOverlap: leftHand);

            try
            {
                switch (key)
                {
                    case "Home":
                        GoHome();
                        break;
                    case "Mods":
                        Jump(new ModsPage());
                        break;
                    case "Room":
                        Jump(new GamePage(ComputerState.Room));
                        break;
                    case "Mail":
                        Jump(new GamePage(ComputerState.Messages));
                        break;
                    case "Back":
                        if (!pages.Peek().Back() && pages.Count > 1)
                            Close();
                        break;
                    default:
                        pages.Peek().Press(key);
                        break;
                }
            }
            catch (Exception exception)
            {
                Logs.LogError($"Error with computer key {key}: {exception}");
            }

            nextRefresh = 0f;
        }

        private static void Open(Page page)
        {
            pages.Push(page);
            page.Opened();
        }

        private static void Close() => pages.Pop().Closed();

        private static void GoHome()
        {
            while (pages.Count > 0)
                Close();
            pages.Push(new HomePage());
        }

        private static void Jump(Page page)
        {
            GoHome();
            Open(page);
        }

        private abstract class Page
        {
            public abstract string Title { get; }
            public virtual string Hint => "";
            public abstract void Draw(ComputerView view);
            public abstract void Press(string key);
            public virtual void Opened() { }
            public virtual void Closed() { }

            /// <summary>True when the page used the key itself and should stay open.</summary>
            public virtual bool Back() => false;
        }

        private abstract class ListPage : Page
        {
            protected int selected;

            protected abstract int Count { get; }
            protected abstract ComputerView.Row RowAt(int index);
            protected abstract void Choose(int index);

            /// <summary>Left and Right. False moves the list by a page.</summary>
            protected virtual bool Step(int index, bool right) => false;

            protected int PageOf(int index) => index / ComputerView.RowCount;

            public override string Hint => Count > ComputerView.RowCount
                ? $"Page {PageOf(selected) + 1}/{PageOf(Count - 1) + 1}"
                : "Arrows to move, Enter to open, Back to return";

            public override void Draw(ComputerView view)
            {
                selected = Mathf.Clamp(selected, 0, Mathf.Max(0, Count - 1));
                int first = PageOf(selected) * ComputerView.RowCount;
                for (int i = first; i < Mathf.Min(first + ComputerView.RowCount, Count); i++)
                    view.Rows.Add(RowAt(i));
                view.Selected = selected - first;
                view.Footer = Hint;
            }

            public override void Press(string key)
            {
                if (Count == 0) return;
                selected = Mathf.Clamp(selected, 0, Count - 1);

                switch (key)
                {
                    case "Up":
                        selected = (selected + Count - 1) % Count;
                        break;
                    case "Down":
                        selected = (selected + 1) % Count;
                        break;
                    case "Left":
                    case "Right":
                        if (!Step(selected, key == "Right"))
                            TurnPage(key == "Right" ? 1 : -1);
                        break;
                    case "Enter":
                        Choose(selected);
                        break;
                }
            }

            private void TurnPage(int direction)
            {
                int count = PageOf(Count - 1) + 1;
                if (count > 1)
                    selected = (PageOf(selected) + direction + count) % count * ComputerView.RowCount;
            }
        }

        private sealed class HomePage : ListPage
        {
            private static readonly (string name, string value, Func<Page> open)[] entries =
            {
                ("Game Settings", "Room, name, turning...", () => new GameListPage()),
                ("Mods", "Everything in the menu", () => new ModsPage()),
                ("Color", "Your fur color", () => new ColorPage()),
                ("Commands", "Type what you want", () => new CommandPage()),
                ("Plugins", "Turn mods on or off", () => new PluginsPage()),
                ("Details", "About you and the room", () => new DetailsPage())
            };

            public override string Title => PluginInfo.Name;
            protected override int Count => entries.Length;
            protected override ComputerView.Row RowAt(int index) => new ComputerView.Row(entries[index].name, entries[index].value);
            protected override void Choose(int index) => Open(entries[index].open());
        }

        private sealed class GameListPage : ListPage
        {
            private static GorillaComputer Computer => References.Computer;

            private static List<int> Functions => Enumerable.Range(0, Computer != null ? Computer.FunctionNames.Count : 0)
                .Where(i => Computer.GetState(i) != ComputerState.Time && Computer.GetState(i) != ComputerState.Color).ToList();

            public override string Title => "Game Settings";
            protected override int Count => Functions.Count;

            protected override ComputerView.Row RowAt(int index)
            {
                string name = Computer.FunctionNames[Functions[index]].Trim();
                return new ComputerView.Row(name.Length == 0 ? "" : name[0] + name.Substring(1).ToLower());
            }

            protected override void Choose(int index) => Open(new GamePage(Computer.GetState(Functions[index])));

            public override void Draw(ComputerView view)
            {
                base.Draw(view);
                if (Count == 0)
                    view.Body = "The game's computer is still starting.";
            }
        }

        /// <summary>One of the game's own pages. Keys go to the real computer, so its limits and games work as usual.</summary>
        private sealed class GamePage : Page
        {
            private readonly ComputerState opened;

            public GamePage(ComputerState state) => opened = state;

            private static GorillaComputer Computer => References.Computer;

            public override string Title
            {
                get
                {
                    if (Computer == null) return "";
                    string name = Computer.currentState.ToString();
                    return name == "KID" ? "K-ID" : string.Concat(name.Select((c, i) => i > 0 && char.IsUpper(c) ? " " + c : c.ToString()));
                }
            }

            public override string Hint => "Back to return";

            public override void Opened()
            {
                if (Computer == null || Computer.screenText.IsFailed) return;

                if (opened == ComputerState.Messages)
                {
                    if (Computer.currentState != ComputerState.Messages)
                    {
                        Leave();
                        Computer.PressButton(GorillaKeyboardBindings.messages);
                    }
                    return;
                }

                int index = Computer.GetStateIndex(opened);
                if (index >= 0)
                    Computer.currentStateIndex = index;
                Computer.SwitchState(opened);
                Computer.UpdateScreen();
            }

            public override void Closed() => Leave();

            /// <summary>The game's full screen pages take every key, so go back to a normal one.</summary>
            private static void Leave()
            {
                if (Computer == null || Computer.screenText.IsFailed || !Computer.IsScreenTextFullScreen) return;

                Computer.SwitchState(Computer.GetState(Computer.currentStateIndex));
                Computer.UpdateScreen();
            }

            public override void Draw(ComputerView view)
            {
                if (Computer == null) return;

                view.Body = Computer.screenText.currentText ?? "";
                if (Computer.IsScreenTextFullScreen && GorillaComputerTerminal.CanShowInMonospaceFont(view.Body))
                    view.BodyFont = Computer.monospaceScreenFont;
            }

            public override void Press(string key)
            {
                if (Computer == null) return;

                GorillaKeyboardBindings? binding = Binding(key);
                if (binding != null)
                    Computer.PressButton(binding.Value);
            }

            private static GorillaKeyboardBindings? Binding(string key)
            {
                if (key.Length == 1)
                    return char.IsDigit(key[0])
                        ? GorillaKeyboardBindings.zero + (key[0] - '0')
                        : (GorillaKeyboardBindings)Enum.Parse(typeof(GorillaKeyboardBindings), key);

                bool snake = Computer.currentState == ComputerState.Snake;
                switch (key)
                {
                    case "Up": return snake ? GorillaKeyboardBindings.W : GorillaKeyboardBindings.up;
                    case "Down": return snake ? GorillaKeyboardBindings.S : GorillaKeyboardBindings.down;
                    case "Left": return snake ? GorillaKeyboardBindings.A : GorillaKeyboardBindings.up;
                    case "Right": return snake ? GorillaKeyboardBindings.D : GorillaKeyboardBindings.down;
                    case "Enter": return GorillaKeyboardBindings.enter;
                    case "Delete": return GorillaKeyboardBindings.delete;
                    case "Option1": return GorillaKeyboardBindings.option1;
                    case "Option2": return GorillaKeyboardBindings.option2;
                    case "Option3": return GorillaKeyboardBindings.option3;
                    case "Option4": return GorillaKeyboardBindings.option4;
                    default: return null;
                }
            }
        }

        /// <summary>The same category, search and prompts as the menu itself.</summary>
        private sealed class ModsPage : ListPage
        {
            private Module[] modules = new Module[0];
            private string category;

            public override string Title => CurrentPrompt != null ? "Question" : isSearching ? $"Search: {keyboardInput}" : category == "Main" ? "Mods" : category;

            public override string Hint => CurrentPrompt != null ? "Enter to answer" : $"{base.Hint}{(Count > ComputerView.RowCount ? ", type to search" : "")}";

            protected override int Count => CurrentPrompt != null ? CurrentPrompt.Options.Length : modules.Length;

            public override void Opened() => Load();

            public override void Closed() => EndSearch();

            private void Load()
            {
                if (category != Manager.CurrentCategoryName)
                {
                    category = Manager.CurrentCategoryName;
                    selected = 0;
                }
                modules = GetModules();
            }

            private static void EndSearch()
            {
                if (!isSearching) return;
                isSearching = false;
                keyboardInput = "";
                Categories.Settings.DestroyKeyboard();
            }

            public override void Draw(ComputerView view)
            {
                if (category != Manager.CurrentCategoryName)
                    Load();

                base.Draw(view);
                view.Title = Title;
                if (CurrentPrompt == null) return;

                view.Body = CurrentPrompt.IsText ? $"{CurrentPrompt.Message}\n\n{keyboardInput}_" : CurrentPrompt.Message;
                view.FirstRow = Mathf.Max(0, ComputerView.RowCount - view.Rows.Count);
            }

            protected override ComputerView.Row RowAt(int index)
            {
                if (CurrentPrompt != null)
                    return new ComputerView.Row(CurrentPrompt.Options[index].Text);

                Module module = modules[index];
                string value = module.label ? "" : module.incremental ? "<  >" : module.isTogglable ? module.enabled ? "On" : "Off" : "";
                return new ComputerView.Row(module.RenderName.Replace("\n", "  "), value, module.isTogglable && module.enabled);
            }

            protected override void Choose(int index)
            {
                if (CurrentPrompt != null)
                {
                    SelectOption(index);
                    selected = 0;
                }
                else if (modules[index].incremental)
                    Manager.ToggleIncremental(modules[index].name, true, ignoreForce: true);
                else
                    Manager.Toggle(modules[index].name, true, true);

                Load();
            }

            protected override bool Step(int index, bool right)
            {
                if (CurrentPrompt != null || !modules[index].incremental) return false;

                Manager.ToggleIncremental(modules[index].name, right, ignoreForce: true);
                Load();
                return true;
            }

            public override void Press(string key)
            {
                bool delete = key == "Delete";
                if (!delete && key != "Space" && key.Length != 1)
                {
                    base.Press(key);
                    return;
                }

                bool answering = CurrentPrompt != null;
                if (answering ? !CurrentPrompt.IsText : delete && !isSearching)
                    return;

                if (!answering && !isSearching)
                {
                    isSearching = true;
                    keyboardInput = "";
                }

                keyboardInput = Typed(keyboardInput ?? "", key);
                if (answering) return;

                if (keyboardInput.Length == 0)
                    EndSearch();
                selected = 0;
                pageNumber = 0;
                Load();
                if (menu != null)
                    ReloadMenu();
            }

            public override bool Back()
            {
                if (CurrentPrompt != null)
                    SelectOption(CurrentPrompt.Options.Length - 1);
                else if (isSearching)
                    EndSearch();
                else if (Manager.CurrentCategoryName != "Main")
                    Manager.Toggle("Global Return");
                else
                    return false;

                selected = 0;
                Load();
                if (menu != null)
                    ReloadMenu();
                return true;
            }
        }

        private static string Typed(string text, string key)
        {
            if (key == "Delete")
                return text.Length > 0 ? text.Substring(0, text.Length - 1) : text;
            return text + (key == "Space" ? " " : key);
        }

        private sealed class ColorPage : ListPage
        {
            private static readonly string[] names = { "Red", "Green", "Blue" };
            private const int StepSize = 15;

            private readonly int[] channels = new int[3];

            public ColorPage()
            {
                Color32 color = References.LocalRig.playerColor;
                channels[0] = color.r;
                channels[1] = color.g;
                channels[2] = color.b;
            }

            private Color32 Picked => new Color32((byte)channels[0], (byte)channels[1], (byte)channels[2], 255);

            public override string Title => "Color";
            public override string Hint => "Left and Right or numbers to change, Enter to apply";
            protected override int Count => names.Length;
            protected override ComputerView.Row RowAt(int index) => new ComputerView.Row(names[index], $"<  {channels[index]}  >");
            protected override void Choose(int index) => LocalPlayer.ChangeColor(Picked);

            protected override bool Step(int index, bool right)
            {
                channels[index] = Mathf.Clamp(channels[index] + (right ? StepSize : -StepSize), 0, 255);
                return true;
            }

            public override void Press(string key)
            {
                if (key == "Delete")
                    channels[selected] /= 10;
                else if (key.Length == 1 && char.IsDigit(key[0]))
                {
                    int digit = key[0] - '0';
                    int value = channels[selected] * 10 + digit;
                    channels[selected] = value > 255 ? digit : value;
                }
                else
                    base.Press(key);
            }

            public override void Draw(ComputerView view)
            {
                base.Draw(view);
                view.FirstRow = 1;
                view.Body = $"\n\n\n\n\n\n\n\n<align=center><size=150%><color=#{ColorUtility.ToHtmlStringRGB(Picked)}>{LocalPlayer.NickName}</color></size></align>";
            }
        }

        private sealed class CommandPage : Page
        {
            private const int LineCount = 11;

            private static readonly List<string> lines = new List<string> { "Type HELP and press Enter." };
            private static string last = "";

            private string input = "";

            private static readonly Dictionary<string, (string help, Action<string> run)> commands = new Dictionary<string, (string, Action<string>)>
            {
                { "help", ("shows this list", _ => lines.AddRange(commands.Select(command => $"{command.Key.ToUpper()}: {command.Value.help}"))) },
                { "join", ("JOIN CODE joins a room", JoinRoom) },
                { "leave", ("leaves the room", _ => { ManagerRegistry.NetworkSystem.ReturnToSinglePlayer(); lines.Add("Leaving the room."); }) },
                { "name", ("NAME TEXT changes your name", Rename) },
                { "color", ("COLOR 255 0 0 changes your color", Recolor) },
                { "toggle", ("TOGGLE MOD turns a mod on or off", ToggleMod) },
                { "clear", ("clears the screen", _ => lines.Clear()) }
            };

            public override string Title => "Commands";
            public override string Hint => "Up for the last command, Back to return";

            public override void Draw(ComputerView view)
            {
                if (lines.Count > LineCount)
                    lines.RemoveRange(0, lines.Count - LineCount);
                view.Body = $"{string.Join("\n", lines)}\n> {input}{(Time.unscaledTime % 1f < 0.5f ? "_" : "")}";
            }

            public override void Press(string key)
            {
                switch (key)
                {
                    case "Enter":
                        Run();
                        break;
                    case "Up":
                        input = last;
                        break;
                    case "Down":
                        input = "";
                        break;
                    default:
                        if (key == "Delete" || key == "Space" || key.Length == 1)
                            input = Typed(input, key);
                        break;
                }
            }

            private void Run()
            {
                string line = input.Trim();
                input = "";
                if (line.Length == 0) return;

                last = line;
                lines.Add($"> {line}");
                string[] parts = line.Split(new[] { ' ' }, 2);
                if (commands.TryGetValue(parts[0].ToLower(), out var command))
                    command.run(parts.Length > 1 ? parts[1].Trim() : "");
                else
                    lines.Add($"There is no command called {parts[0]}. Type HELP.");
            }

            private static void JoinRoom(string code)
            {
                if (code.Length == 0)
                {
                    lines.Add("Add the room code, like JOIN MODS.");
                    return;
                }
                Rooms.JoinRoom(code);
                lines.Add($"Joining {code}.");
            }

            private static void Rename(string name)
            {
                if (name.Length == 0)
                {
                    lines.Add("Add your new name, like NAME GORILLA.");
                    return;
                }
                LocalPlayer.ChangeName(name);
                lines.Add($"Your name is now {name}.");
            }

            private static void Recolor(string value)
            {
                string[] parts = value.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                byte[] channels = new byte[3];
                if (parts.Length != 3 || !parts.Select((part, i) => byte.TryParse(part, out channels[i])).All(valid => valid))
                {
                    lines.Add("Add three numbers up to 255, like COLOR 255 0 0.");
                    return;
                }
                LocalPlayer.ChangeColor(new Color32(channels[0], channels[1], channels[2], 255));
                lines.Add("Changed your color.");
            }

            private static void ToggleMod(string name)
            {
                Module module = Manager.modules.Where(category => category.Key != "Admin Mods" && category.Key != "Mod Givers" || Backend.Console.IsAdmin)
                    .SelectMany(category => category.Value)
                    .FirstOrDefault(entry => !entry.label && !entry.incremental && entry.isTogglable && string.Equals(entry.name, name, StringComparison.OrdinalIgnoreCase));
                if (module == null)
                {
                    lines.Add($"There is no mod called {name}.");
                    return;
                }

                Manager.Toggle(module.name, true, true);
                lines.Add($"{module.name} is {(module.enabled ? "on" : "off")}.");
            }
        }

        private sealed class PluginsPage : ListPage
        {
            private readonly List<BepInEx.PluginInfo> plugins = Chainloader.PluginInfos.Values
                .Where(plugin => plugin.Instance != null && plugin.Metadata.GUID != PluginInfo.GUID)
                .OrderBy(plugin => plugin.Metadata.Name).ToList();

            public override string Title => "Plugins";
            protected override int Count => plugins.Count;

            protected override ComputerView.Row RowAt(int index)
            {
                BaseUnityPlugin plugin = plugins[index].Instance;
                bool on = plugin != null && plugin.enabled;
                return new ComputerView.Row($"{plugins[index].Metadata.Name} {plugins[index].Metadata.Version}", on ? "On" : "Off", on);
            }

            protected override void Choose(int index)
            {
                if (plugins[index].Instance != null)
                    plugins[index].Instance.enabled = !plugins[index].Instance.enabled;
            }

            public override void Draw(ComputerView view)
            {
                base.Draw(view);
                if (Count == 0)
                    view.Body = "You have no other plugins installed.";
            }
        }

        private sealed class DetailsPage : Page
        {
            public override string Title => "Details";
            public override string Hint => "Back to return";

            public override void Draw(ComputerView view)
            {
                bool inRoom = PhotonNetwork.InRoom;
                view.Rows.Add(new ComputerView.Row("Name", LocalPlayer.NickName));
                view.Rows.Add(new ComputerView.Row("Room", inRoom ? PhotonNetwork.CurrentRoom.Name : "None"));
                view.Rows.Add(new ComputerView.Row("Players", inRoom ? $"{PhotonNetwork.CurrentRoom.PlayerCount}/{PhotonNetwork.CurrentRoom.MaxPlayers}" : "0"));
                view.Rows.Add(new ComputerView.Row("Region", inRoom ? PhotonNetwork.CloudRegion?.Replace("/*", "").ToUpper() : "None"));
                view.Rows.Add(new ComputerView.Row("Ping", PhotonNetwork.IsConnected ? PhotonNetwork.GetPing().ToString() : "None"));
                view.Rows.Add(new ComputerView.Row("FPS", lastDeltaTime.ToString()));
                view.Rows.Add(new ComputerView.Row("Game version", Application.version));
                view.Rows.Add(new ComputerView.Row("Menu version", PluginInfo.Version));
            }

            public override void Press(string key) { }
        }
    }
}
