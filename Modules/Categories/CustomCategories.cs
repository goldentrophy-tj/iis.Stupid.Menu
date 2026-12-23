/*
 * ii's Stupid Menu  Modules/Categories/CustomCategories.cs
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

using iiMenu.Backend;
using iiMenu.Extensions;
using iiMenu.Libraries.Interface;
using System.Collections.Generic;
using System.Linq;
using static iiMenu.Frontend.Core;
using static iiMenu.Frontend.Keyboard;
using static iiMenu.Frontend.Prompts;

namespace iiMenu.Modules.Categories
{
    public static class CustomCategories
    {
        private const string MainCategory = "Main";
        private const string TemporaryCategory = "Temporary Category";
        private const string NavPrefix = "CustomNav:";
        private const string ExitPrefix = "CustomExit:";
        private const string EditPrefix = "CustomEdit:";
        private const string AddPrefix = "CustomAdd:";
        private const string RemovePrefix = "CustomRemove:";

        private static readonly Dictionary<string, List<string>> categories = new Dictionary<string, List<string>>();
        private static readonly HashSet<string> registered = new HashSet<string>();

        public static Dictionary<string, List<string>> Export() =>
            categories.ToDictionary(pair => pair.Key, pair => pair.Value.ToList());

        public static void Import(Dictionary<string, List<string>> data)
        {
            categories.Clear();

            if (data != null)
            {
                foreach (var pair in data)
                {
                    if (string.IsNullOrWhiteSpace(pair.Key) || pair.Key == TemporaryCategory || categories.ContainsKey(pair.Key))
                        continue;
                    if (Manager.modules.ContainsKey(pair.Key) && !registered.Contains(pair.Key))
                        continue;

                    categories[pair.Key] = (pair.Value ?? new List<string>())
                        .Where(name => !string.IsNullOrEmpty(name))
                        .Distinct()
                        .ToList();
                }
            }

            Refresh();
        }

        public static void Refresh()
        {
            foreach (string key in registered.ToList())
            {
                if (!categories.ContainsKey(key))
                {
                    Manager.modules.Remove(key);
                    registered.Remove(key);
                }
            }

            Manager.modules[MainCategory] = Manager.modules[MainCategory]
                .Where(module => !module.name.StartsWith(NavPrefix))
                .ToArray();

            foreach (string key in categories.Keys.ToList())
            {
                List<Module> content = new List<Module>
                {
                    new Module { name = ExitPrefix + key.Hash(), displayName = "Exit " + key, method = () => Manager.CurrentCategoryName = MainCategory, isTogglable = false, toolTip = "Returns you back to the main page.", legal = true },
                    new Module { name = EditPrefix + key.Hash(), displayName = "Edit " + key, method = () => OpenEditor(key), isTogglable = false, toolTip = "Add or remove mods in this category.", legal = true }
                };

                content.AddRange(categories[key].Select(Manager.GetIndex).Where(module => module != null));
                Manager.modules[key] = content.ToArray();
                registered.Add(key);
            }

            List<Module> main = Manager.modules[MainCategory].ToList();
            foreach (string key in categories.Keys.OrderBy(key => key, System.StringComparer.OrdinalIgnoreCase))
            {
                main.Add(new Module
                {
                    name = NavPrefix + key.Hash(),
                    displayName = key,
                    method = () => Manager.CurrentCategoryName = key,
                    isTogglable = false,
                    toolTip = "Opens your custom category " + key + ".",
                    legal = true
                });
            }
            Manager.modules[MainCategory] = main.ToArray();

            if (!Manager.modules.ContainsKey(Manager.CurrentCategoryName))
                Manager.CurrentCategoryName = MainCategory;
        }

        public static void Create(string name)
        {
            name = (name ?? string.Empty).Trim().EnforceLength(32);
            if (name.Length == 0)
            {
                Notifications.SendFormat("red", "CUSTOM CATEGORIES", "Category name cannot be empty.");
                return;
            }

            string unique = name;
            int suffix = 2;
            while (Manager.modules.ContainsKey(unique) || categories.ContainsKey(unique) || unique == TemporaryCategory)
                unique = name + " (" + suffix++ + ")";

            categories[unique] = new List<string>();
            Refresh();
            Preferences.Save();
            OpenEditor(unique);
        }

        public static void Delete(string key)
        {
            if (!categories.Remove(key))
                return;

            Refresh();
            Preferences.Save();
            OpenList();
        }

        public static void OpenList()
        {
            List<Module> buttons = new List<Module>
            {
                new Module { name = "Exit Custom Categories", method = Settings.CategorySettings, isTogglable = false, toolTip = "Returns you back to the category settings.", legal = true },
                new Module { name = "Create Custom Category", method = () => Prompt("What should the category be called?", true, ("Done", () => Create(keyboardInput)), ("Cancel", null)), isTogglable = false, toolTip = "Creates a category you can put any mods inside.", legal = true }
            };

            foreach (string key in categories.Keys.OrderBy(key => key, System.StringComparer.OrdinalIgnoreCase))
            {
                string category = key;
                buttons.Add(new Module
                {
                    name = EditPrefix + category.Hash(),
                    displayName = category,
                    method = () => OpenEditor(category),
                    isTogglable = false,
                    toolTip = "Opens the mods in this custom category.",
                    legal = true
                });
                buttons.Add(new Module
                {
                    name = RemovePrefix + category.Hash(),
                    displayName = "Delete " + category,
                    method = () => Prompt("Delete the custom category " + category + "?", ("Delete", () => Delete(category)), ("Cancel", null)),
                    isTogglable = false,
                    toolTip = "Deletes this custom category. The mods inside are not changed.",
                    legal = true
                });
            }

            ShowTemporary(buttons);
        }

        public static void OpenEditor(string key)
        {
            if (!categories.TryGetValue(key, out List<string> members))
            {
                OpenList();
                return;
            }

            List<Module> buttons = new List<Module>
            {
                new Module { name = "Exit Custom Category Editor", displayName = "Exit " + key, method = OpenList, isTogglable = false, toolTip = "Returns you back to your custom categories.", legal = true },
                new Module { name = "Add Custom Category Mods", method = () => OpenAddMods(key), isTogglable = false, toolTip = "Opens every mod. Click a mod to add or remove it from this category.", legal = true }
            };

            foreach (string member in members.ToList())
            {
                Module module = Manager.GetIndex(member);
                if (module == null)
                    continue;

                string name = member;
                buttons.Add(new Module
                {
                    name = RemovePrefix + key.Hash() + ":" + name.Hash(),
                    displayName = "Remove " + module.RenderName,
                    method = () => { ToggleMember(key, name); OpenEditor(key); },
                    isTogglable = false,
                    toolTip = "Removes this mod from the category.",
                    legal = true
                });
            }

            ShowTemporary(buttons);
        }

        private static void OpenAddMods(string key)
        {
            if (!categories.TryGetValue(key, out List<string> members))
            {
                OpenList();
                return;
            }

            List<Module> buttons = new List<Module>
            {
                new Module { name = "Exit Add Custom Category Mods", displayName = "Exit " + key, method = () => OpenEditor(key), isTogglable = false, toolTip = "Returns you back to the category editor.", legal = true }
            };

            HashSet<string> seen = new HashSet<string>();
            foreach (var category in Manager.modules)
            {
                if (category.Key == TemporaryCategory)
                    continue;

                foreach (Module module in category.Value)
                {
                    if (module == null || module.label || string.IsNullOrEmpty(module.name))
                        continue;
                    if (module.name.StartsWith(NavPrefix) || module.name.StartsWith(ExitPrefix) ||
                        module.name.StartsWith(EditPrefix) || module.name.StartsWith(AddPrefix) ||
                        module.name.StartsWith(RemovePrefix))
                        continue;
                    if (!seen.Add(module.name))
                        continue;

                    Module source = module;
                    Module wrapper = new Module
                    {
                        name = AddPrefix + key.Hash() + ":" + source.name.Hash(),
                        displayName = RowLabel(key, source),
                        method = null,
                        isTogglable = false,
                        toolTip = "Adds or removes this mod from the custom category.",
                        legal = true
                    };
                    wrapper.method = () =>
                    {
                        ToggleMember(key, source.name);
                        wrapper.displayName = RowLabel(key, source);
                        ReloadMenu();
                    };
                    buttons.Add(wrapper);
                }
            }

            ShowTemporary(buttons);
        }

        private static string RowLabel(string key, Module module) =>
            (categories.TryGetValue(key, out List<string> members) && members.Contains(module.name) ? "[Added] " : "[Add] ") + module.RenderName;

        private static void ToggleMember(string key, string member)
        {
            if (!categories.TryGetValue(key, out List<string> members))
                return;

            if (!members.Remove(member))
                members.Add(member);

            Refresh();
            Preferences.Save();
        }

        private static void ShowTemporary(List<Module> buttons)
        {
            Manager.modules[TemporaryCategory] = buttons.ToArray();
            Manager.CurrentCategoryName = TemporaryCategory;
        }
    }
}
