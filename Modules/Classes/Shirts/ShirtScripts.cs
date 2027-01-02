/*
 * ii's Stupid Menu  Modules/Classes/Shirts/ShirtScripts.cs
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
using Mono.Cecil;
using Mono.Cecil.Cil;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using MethodAttributes = Mono.Cecil.MethodAttributes;
using TypeAttributes = Mono.Cecil.TypeAttributes;

namespace iiMenu.Modules.Classes.Shirts
{
    /// <summary>
    /// The newer shirt files hold scripts of an assembly named GorillaShirts. Unity looks that name up in the assemblies that were loaded from a file or from bytes.
    /// Without that mod there is none, so a small one is made here that only has the same names and fields, and runs nothing.
    /// </summary>
    public static class ShirtScripts
    {
        public const string Descriptor = "ShirtDescriptor", Color = "ShirtCustomColour", Material = "ShirtCustomMaterial", Billboard = "ShirtBillboard", Wobble = "ShirtWobbleRoot";
        private const string Name = "GorillaShirts";
        private static readonly string[] curves = { "AnimationBlend", "LengthStiffness", "PoseStiffness", "BendAngleCap", "SquashAndStretch" };

        // Tells our copy from the real one
        private static readonly Version version = new Version(0, 0, 0, 7);

        private static bool failed;

        /// <summary>The GorillaShirts mod itself, or null when it isn't installed.</summary>
        public static Assembly Mod => AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(assembly => assembly.GetName().Name == Name && assembly.GetName().Version != version);

        public static void Prepare()
        {
            if (failed || AppDomain.CurrentDomain.GetAssemblies().Any(assembly => assembly.GetName().Name == Name))
                return;
            try
            {
                Assembly.Load(Make());
            }
            catch (Exception exception)
            {
                failed = true;
                Logs.LogError($"Custom Shirts: could not make the scripts for new shirts: {exception}");
            }
        }

        public static byte[] Make()
        {
            using AssemblyDefinition assembly = AssemblyDefinition.CreateAssembly(new AssemblyNameDefinition(Name, version), Name + ".dll", ModuleKind.Dll);
            ModuleDefinition module = assembly.MainModule;
            TypeReference text = module.TypeSystem.String, number = module.TypeSystem.Int32, yes = module.TypeSystem.Boolean;
            TypeReference thing = module.ImportReference(typeof(GameObject)), clip = module.ImportReference(typeof(AudioClip)), curve = module.ImportReference(typeof(AnimationCurve));
            TypeReference places = module.ImportReference(typeof(Transform[])), numbers = module.ImportReference(typeof(int[]));
            MethodReference start = module.ImportReference(typeof(MonoBehaviour).GetConstructor(Type.EmptyTypes));

            void Script(string space, string name, params (string name, TypeReference type)[] fields)
            {
                TypeDefinition script = new TypeDefinition("GorillaShirts.Behaviours." + space, name, TypeAttributes.Public | TypeAttributes.Class | TypeAttributes.BeforeFieldInit, module.ImportReference(typeof(MonoBehaviour)));
                MethodDefinition constructor = new MethodDefinition(".ctor", MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.SpecialName | MethodAttributes.RTSpecialName, module.TypeSystem.Void);
                ILProcessor body = constructor.Body.GetILProcessor();
                body.Emit(OpCodes.Ldarg_0);
                body.Emit(OpCodes.Call, start);
                body.Emit(OpCodes.Ret);
                script.Methods.Add(constructor);
                foreach ((string field, TypeReference type) in fields)
                    script.Fields.Add(new FieldDefinition(field, Mono.Cecil.FieldAttributes.Public, type));
                module.Types.Add(script);
            }

            Script("Cosmetic", Descriptor, new[] { "ShirtName", "PackName", "Author", "Description" }.Select(name => (name, text))
                .Concat(new[] { "Head", "Body", "LeftUpperArm", "RightUpperArm", "LeftLowerArm", "RightLowerArm", "LeftHand", "RightHand" }.Select(name => (name, thing)))
                .Concat(new[] { ("BodyType", number), ("WearSound", clip), ("RemoveSound", clip), ("Fallback", number) }).ToArray());
            Script("Appearance", Billboard, ("Axis", number));
            Script("Appearance", Color, ("MaterialIndexes", numbers), ("ApplyValueChanges", yes));
            Script("Appearance", Material, ("Appearance", number), ("MaterialIndexes", numbers));
            Script("Appearance", Wobble, new[] { ("LockTranslationX", yes), ("LockTranslationY", yes), ("LockTranslationZ", yes), ("Exclusion", places), ("LooseRoot", yes) }
                .Concat(curves.SelectMany(name => new[] { (name + "CurveType", number), (name + "CustomCurve", curve) })).ToArray());

            using MemoryStream bytes = new MemoryStream();
            assembly.Write(bytes);
            return bytes.ToArray();
        }

        public static bool Is(Component component) => component.GetType().Assembly.GetName().Name == Name;

        public static Component Find(GameObject thing, string name) =>
            thing.GetComponents<Component>().FirstOrDefault(component => component != null && component.GetType().Name == name && Is(component));

        public static T Get<T>(object source, string name, T fallback) => source.GetType().GetField(name)?.GetValue(source) is T value ? value : fallback;

        public static int GetNumber(object source, string name, int fallback)
        {
            object value = source.GetType().GetField(name)?.GetValue(source);
            return value == null ? fallback : Convert.ToInt32(value);
        }
    }
}
