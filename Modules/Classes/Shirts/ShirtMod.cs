/*
 * ii's Stupid Menu  Modules/Classes/Shirts/ShirtMod.cs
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
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Shirts
{
    /// <summary>
    /// Works the real GorillaShirts mod when it is running. Two mods can't dress the same gorilla or open the same file twice,
    /// so then that mod does all of the wearing and sharing, and the wardrobe here only tells it what to do.
    /// </summary>
    public static class ShirtMod
    {
        private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        private static Assembly assembly;
        private static bool looked;

        /// <summary>True when GorillaShirts is loaded, even if it is still busy or too old to start.</summary>
        public static bool Here
        {
            get
            {
                if (!looked)
                {
                    looked = true;
                    assembly = ShirtScripts.Mod;
                }
                return assembly != null;
            }
        }

        /// <summary>Versions before 2.4 work another way.</summary>
        public static bool TooOld => assembly.GetType("GorillaShirts.Behaviours.ShirtManager")?.GetProperty("Instance", Any) == null;

        private static Type Named(string name) => assembly.GetType("GorillaShirts." + name, true);
        private static object Manager => Named("Behaviours.ShirtManager").GetProperty("Instance", Any).GetValue(null);

        private static object Read(object from, string name)
        {
            for (Type type = from.GetType(); type != null; type = type.BaseType)
            {
                if (type.GetField(name, Any) is FieldInfo field)
                    return field.GetValue(from);
                if (type.GetProperty(name, Any) is PropertyInfo property)
                    return property.GetValue(from);
            }
            throw new MissingMemberException(from.GetType().Name, name);
        }

        private static IDictionary Shirts => Manager is object manager ? (IDictionary)Read(manager, "Shirts") : null;
        private static object Wearer => Read(Manager, "LocalHumanoid");

        /// <summary>False while GorillaShirts is still reading its files.</summary>
        public static bool Ready => Manager is object manager && Read(manager, "Packs") != null && Read(manager, "LocalHumanoid") is object wearer && !wearer.Equals(null);

        public static List<Shirt> List()
        {
            List<Shirt> found = new List<Shirt>();
            foreach (object native in Shirts.Values)
            {
                object tag = Read(native, "Descriptor");
                if (tag == null || tag.Equals(null))
                    continue;
                FileInfo file = (FileInfo)Read(native, "FileInfo");
                found.Add(new Shirt(file.FullName)
                {
                    native = native,
                    info = new ShirtInfo
                    {
                        id = (string)Read(native, "ShirtId"),
                        name = ShirtScripts.Get(tag, "ShirtName", ""),
                        pack = ShirtScripts.Get(tag, "PackName", ""),
                        author = ShirtScripts.Get(tag, "Author", ""),
                        about = ShirtScripts.Get(tag, "Description", ""),
                        body = ShirtScripts.GetNumber(tag, "BodyType", 0),
                        fallback = ShirtScripts.GetNumber(tag, "Fallback", 0),
                        parts = Convert.ToInt32(Read(native, "Objects")),
                        features = (ShirtFeature)Convert.ToInt32(Read(native, "Features"))
                    }
                });
            }
            return found;
        }

        public static List<string> Worn() => ((IEnumerable)Read(Wearer, "Shirts")).Cast<object>().Select(native => (string)Read(native, "ShirtId")).ToList();

        /// <summary>Puts a shirt on, or takes it off. GorillaShirts saves and shares it.</summary>
        public static void Toggle(Shirt shirt) => Manager.GetType().GetMethod("HandleShirt", Any).Invoke(Manager, new[] { shirt.native });

        public static void Paint(Shirt shirt, int color) =>
            Manager.GetType().GetMethod("ColourShirt", Any).Invoke(Manager, new[] { shirt.native, color == -1 ? Color.white : ShirtWearer.Unpack(color), (object)(color == -1) });

        public static int ColorOf(Shirt shirt) => Read(shirt.native, "Colour") is object color ? (int)Read(color, "Data") : -1;

        /// <summary>Dresses the gorilla on the stand with the same component GorillaShirts uses for its own.</summary>
        public static Component Dress(GameObject holder, Transform[] bones, SkinnedMeshRenderer skin)
        {
            Type type = Named("Behaviours.Appearance.ShirtHumanoid");
            Component wearer = holder.AddComponent(type);
            string[] names = { "Body", "Head", "LeftUpper", "LeftLower", "LeftHand", "RightUpper", "RightLower", "RightHand" };
            for (int i = 0; i < names.Length; i++)
                type.GetField(names[i]).SetValue(wearer, bones[i]);
            type.GetField("Root").SetValue(wearer, holder);
            type.GetField("MainSkin").SetValue(wearer, skin);
            return wearer;
        }

        public static int Show(Component wearer, IEnumerable<ShirtPick> picks)
        {
            Type type = wearer.GetType();
            foreach (ShirtPick pick in picks)
                type.GetMethod("SetShirtColour").Invoke(wearer, new[] { pick.shirt.native, Read(pick.shirt.native, "Colour") });
            IList wanted = (IList)Activator.CreateInstance(type.GetField("Shirts").FieldType);
            foreach (ShirtPick pick in picks)
                wanted.Add(pick.shirt.native);
            type.GetMethod("SetShirts").Invoke(wearer, new object[] { wanted });
            return ShirtScripts.GetNumber(wearer, "BodyType", 0);
        }

        /// <summary>Gives GorillaShirts the shirts of our own folder that it doesn't have yet.</summary>
        public static IEnumerator Feed(List<string> paths, Action<string> broken)
        {
            HashSet<string> files = new HashSet<string>(Shirts.Values.Cast<object>().Select(native => (FileInfo)Read(native, "FileInfo")).Select(Key));
            Type packType = Named("Behaviours.Cosmetic.PackDescriptor");
            Dictionary<string, object> packs = new Dictionary<string, object>();
            foreach (string path in paths)
            {
                FileInfo file = new FileInfo(path);
                if (!files.Add(Key(file)))
                    continue;

                // The same checks as without the mod, so a broken file never gets to it
                Task check = Task.Run(() =>
                {
                    if (ShirtFiles.IsLegacy(path))
                        ShirtFiles.ReadLegacy(path, true, out _);
                    else
                        ShirtFiles.CheckBundle(path);
                });
                while (!check.IsCompleted)
                    yield return null;
                if (check.IsFaulted)
                {
                    broken(path);
                    continue;
                }

                object native = Activator.CreateInstance(Named(ShirtFiles.IsLegacy(path) ? "Models.Cosmetic.LegacyGorillaShirt" : "Models.Cosmetic.GorillaShirt"), true);
                Task reading = (Task)native.GetType().GetMethod("CreateShirt", Any).Invoke(native, new object[] { file });
                while (!reading.IsCompleted)
                    yield return null;
                object tag = Read(native, "Descriptor");
                if (reading.IsFaulted || tag == null || tag.Equals(null))
                {
                    broken(path);
                    continue;
                }

                string name = ShirtScripts.Get(tag, "PackName", ""), author = ShirtScripts.Get(tag, "Author", "");
                if (!packs.TryGetValue(name, out object pack))
                {
                    pack = packs[name] = ScriptableObject.CreateInstance(packType);
                    packType.GetField("PackName").SetValue(pack, name);
                    packType.GetField("Author").SetValue(pack, author);
                    packType.GetField("Description").SetValue(pack, "");
                }
                ((IList)packType.GetField("Shirts").GetValue(pack)).Add(native);
            }
            if (packs.Count == 0)
                yield break;

            IList list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(packType));
            foreach (object pack in packs.Values)
                list.Add(pack);
            Manager.GetType().GetMethod("OnPacksLoaded", Any).Invoke(Manager, new object[] { list });
        }

        private static string Key(FileInfo file) => $"{file.Name}|{(file.Exists ? file.Length : 0)}";
    }
}
