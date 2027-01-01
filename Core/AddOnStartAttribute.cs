/*
 * ii's Stupid Menu  Core/AddOnStartAttribute.cs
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

using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;

namespace iiMenu.Core
{
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class AddOnStartAttribute : Attribute
    {
        public bool Condition { get; }
        public Type AttachTo { get; set; }

        public AddOnStartAttribute(bool condition = true) =>
            Condition = condition;

        private static Task<Type[]> marked;

        public static void Scan() =>
            marked ??= Task.Run(FindMarked);

        private static Type[] FindMarked()
        {
            Type[] types;
            try
            {
                types = typeof(AddOnStartAttribute).Assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException exception)
            {
                types = exception.Types.Where(type => type != null).ToArray();
            }

            return types.Where(IsMarked).ToArray();
        }

        private static bool IsMarked(Type type)
        {
            try
            {
                return type.IsDefined(typeof(AddOnStartAttribute), false);
            }
            catch (Exception ex)
            {
                iiMenu.Core.Logs.LogError($"Failed to add {type.FullName}: {ex}");
                return false;
            }
        }

        public static void Apply(GameObject host, bool attached)
        {
            Scan();

            foreach (Type type in marked.Result)
            {
                try
                {
                    AddOnStartAttribute attribute = type.GetCustomAttribute<AddOnStartAttribute>();
                    if (attribute == null || !attribute.Condition || (attribute.AttachTo != null) != attached)
                        continue;

                    GameObject target = attached
                        ? (UnityEngine.Object.FindFirstObjectByType(attribute.AttachTo) as Component)?.gameObject
                        : host;

                    if (target != null && target.GetComponent(type) == null)
                        target.AddComponent(type);
                }
                catch (Exception ex)
                {
                    iiMenu.Core.Logs.LogError($"Failed to add {type.FullName}: {ex}");
                }
            }
        }
    }
}
