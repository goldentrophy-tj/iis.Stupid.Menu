/*
 * ii's Stupid Menu  Modules/Module.cs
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
using iiMenu.Backend;
using System;

namespace iiMenu.Modules
{
    public class Module
    {
        public string name = "-";
        public string displayName;

        public string RenderName => displayName ?? name;

        public string[] aliases;

        public int searchPriority;

        public bool excludeFromSearch;

        public string toolTip = "This button doesn't have a tooltip/tutorial.";

        public Action method;
        public Action postMethod;

        public Action enableMethod;
        public Action disableMethod;

        internal static int StateVersion;

        /// <summary>Turned on for a moment by an effect and not by you, so it is not saved as on.</summary>
        internal bool borrowed;

        private bool _enabled;
        public bool enabled
        {
            get => _enabled;
            set
            {
                if (_enabled == value) return;
                _enabled = value;
                borrowed = false;
                StateVersion++;
            }
        }

        private bool _label;
        public bool label
        {
            get => _label;
            set
            {
                if (_label == value) return;
                _label = value;
                StateVersion++;
            }
        }

        public bool isTogglable = true;

        public bool hideFromArraylist;
        public bool incremental;
        public bool dropdownUp;
        public bool detected;
        public bool warning;
        public bool legacy;
        public bool graphic;
        public bool legal;
        public bool master;
        public bool clientSided;
        public bool patreon;

        public string customBind;
        public string rebindKey;

        public bool isSetting;
        public string settings;
        public bool subscription;
        public object value;

        public Action onValueChanged;
        public Action<bool> cycleValue;
        public Func<(int min, int max, int value)> getSlider;
        public Action<int> setSlider;
        public Func<string[]> getOptions;

        public bool excludeFromSave;

        internal bool firstFrame = true;

        public T GetValue<T>()
        {
            if (value == null)
                return default;

            Type targetType = typeof(T);

            try
            {
                return targetType.IsEnum
                    ? value is string s
                        ? (T)Enum.Parse(targetType, s, ignoreCase: true)
                        : (T)Enum.ToObject(targetType, value)
                    : (T)Convert.ChangeType(value, targetType);
            }
            catch (Exception e)
            {
                Logs.Log($"GetValue<{targetType.Name}> failed: value was '{value}' (actual type: {value.GetType().Name}). {e.Message}");
                throw;
            }
        }
        public void SetValue<T>(T v) => value = v;

        public void SetEnabled(bool value, bool save = true)
        {
            enabled = value;

            if (save && !excludeFromSave)
                Preferences.SaveButton(this);
        }
    }
}