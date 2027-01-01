/*
 * ii's Stupid Menu  Patches/PatchHandler.cs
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

using HarmonyLib;
using iiMenu.Core;
using iiMenu.Libraries.Interface;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;

namespace iiMenu.Patches
{
    public class PatchHandler
    {
        public static bool IsPatched { get; internal set; }
        public static int PatchErrors { get; internal set; }

        public static bool CriticalPatchFailed { get; internal set; }

        [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
        public class SecurityPatch : Attribute { }

        [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
        public class PatchOnAwake : Attribute { }

        private static readonly HashSet<MethodBase> ProtectedMethods = new HashSet<MethodBase>();
        private static readonly Dictionary<Type, HashSet<MethodBase>> PatchClassOriginals = new Dictionary<Type, HashSet<MethodBase>>();
        private static readonly object protectedLock = new object();

        public static void PatchAll(bool awake = false)
        {
            if (IsPatched && !awake) return;

            instance ??= new HarmonyLib.Harmony(PluginInfo.GUID);

            Type[] types;
            try
            {
                types = Assembly.GetExecutingAssembly().GetTypes();
            }
            catch (ReflectionTypeLoadException e)
            {
                types = e.Types.Where(t => t != null).ToArray();
            }

            List<Type> patchTypes = types
                .Where(t => t != null && t.IsClass && t.IsDefined(typeof(HarmonyPatch), true) && t.IsDefined(typeof(PatchOnAwake), true) == awake)
                .ToList();

            FindSecurityTargets(patchTypes);

            foreach (var type in patchTypes)
            {
                try
                {
                    PatchClass(instance, type);

                    if (type.GetCustomAttribute<SecurityPatch>() != null)
                    {
                        var originals = FindOriginals(type);

                        lock (protectedLock)
                        {
                            if (!PatchClassOriginals.TryGetValue(type, out var set))
                            {
                                set = new HashSet<MethodBase>();
                                PatchClassOriginals[type] = set;
                            }

                            foreach (var m in originals)
                            {
                                if (m == null) continue;
                                ProtectedMethods.Add(m);
                                set.Add(m);
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    PatchErrors++;
                    Backend.Telemetry.RecordPatchFailure(type.Name);

                    if (type.GetCustomAttribute<SecurityPatch>() != null)
                        CriticalPatchFailed = true;

                    Logs.LogError($"Failed to patch {type.FullName}: {ex}");
                }
            }

            AddFinalizers();

            Logs.Log($"Patched with {PatchErrors} errors");

            if (!awake)
                IsPatched = true;
        }

        private static bool IsSafetyPatch(Type type) =>
            type.IsDefined(typeof(SecurityPatch), false) || (type.Namespace ?? "").StartsWith("iiMenu.Patches.Safety", StringComparison.Ordinal);

        private static readonly HashSet<MethodBase> securityTargets = new HashSet<MethodBase>();
        private static readonly MethodInfo getOriginalMethod = typeof(PatchClassProcessor).Assembly.GetType("HarmonyLib.PatchTools")?.GetMethod("GetOriginalMethod", BindingFlags.Static | BindingFlags.NonPublic);

        private static IEnumerable<(HarmonyMethod info, HarmonyPatchType? kind)> PatchMethods(PatchClassProcessor processor)
        {
            foreach (object patch in (System.Collections.IEnumerable)AccessTools.Field(typeof(PatchClassProcessor), "patchMethods").GetValue(processor))
                yield return ((HarmonyMethod)AccessTools.Field(patch.GetType(), "info").GetValue(patch), (HarmonyPatchType?)AccessTools.Field(patch.GetType(), "type").GetValue(patch));
        }

        private static MethodBase OriginalOf(HarmonyMethod info) =>
            (MethodBase)getOriginalMethod?.Invoke(null, new object[] { info });

        private static void FindSecurityTargets(List<Type> patchTypes)
        {
            foreach (Type type in patchTypes.Where(t => t.IsDefined(typeof(SecurityPatch), true)))
            {
                try
                {
                    foreach (var (info, _) in PatchMethods(instance.CreateClassProcessor(type)))
                        securityTargets.Add(OriginalOf(info));
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
            }
        }

        // Adding the finalizer before the class is patched saves building every patched method twice
        private static void AddFinalizer(HarmonyMethod info)
        {
            MethodBase original = OriginalOf(info);
            if (original == null || securityTargets.Contains(original))
                return;

            PatchInfo patchInfo = HarmonyLib.Public.Patching.PatchManager.ToPatchInfo(original);
            if (!ContainsOwner(patchInfo.finalizers, instance.Id))
                patchInfo.finalizers = patchInfo.finalizers.Append(new Patch(patchFinalizer, patchInfo.finalizers.Length, instance.Id, -1, null, null, false)).ToArray();
        }

        /// <summary>
        /// Patches a class, putting safety patches ahead of every other mod's. Blocks run before anything else.
        /// Patches that change a value run after everything else, because the last one to write it wins.
        /// </summary>
        private static void PatchClass(HarmonyLib.Harmony harmony, Type type)
        {
            PatchClassProcessor processor = harmony.CreateClassProcessor(type);
            if (!type.IsDefined(typeof(SecurityPatch), true))
            {
                foreach (var (info, kind) in PatchMethods(processor))
                    if (kind == HarmonyPatchType.Prefix || kind == HarmonyPatchType.Postfix)
                        AddFinalizer(info);
            }

            if (IsSafetyPatch(type))
            {
                foreach (var (info, kind) in PatchMethods(processor))
                {
                    bool changesValue = kind == HarmonyPatchType.Postfix || info.method.GetParameters().Any(parameter => parameter.ParameterType.IsByRef);
                    info.priority = changesValue ? int.MinValue : int.MaxValue;
                }
            }

            processor.Patch();
        }

        private static readonly Assembly MenuAssembly = typeof(PatchHandler).Assembly;
        private static readonly MethodInfo patchFinalizer = AccessTools.Method(typeof(PatchHandler), nameof(PatchFinalizer));

        /// <summary>
        /// Shared Harmony finalizer. If the exception came out of one of the menu's patches (or code they called),
        /// it is logged and swallowed so it cannot break the game method it patched. Exceptions from the game's own
        /// code pass through unchanged.
        /// This runs on every call of every patched method, and asking for __originalMethod makes each one 40 times slower.
        /// </summary>
        public static Exception PatchFinalizer(Exception __exception)
        {
            if (__exception == null)
                return null;

            StackFrame[] frames = new StackTrace(__exception, false).GetFrames();
            MethodBase patch = frames?.Select(frame => frame.GetMethod()).LastOrDefault(method => method?.DeclaringType?.Assembly == MenuAssembly);
            if (patch == null)
                return __exception;

            if (Logs.ShouldLogRepeated(patch, out int count))
            {
                MethodBase original = FindOriginal(patch) ?? patch;
                Logs.LogError($"Patch on {original.DeclaringType?.Name}.{original.Name} threw (x{count}), continuing: {__exception}");
            }

            return null;
        }

        private static MethodBase FindOriginal(MethodBase patchMethod) =>
            HarmonyLib.Harmony.GetAllPatchedMethods().FirstOrDefault(method =>
            {
                var info = HarmonyLib.Harmony.GetPatchInfo(method);
                return info != null && info.Prefixes.Concat(info.Postfixes).Any(patch => patch.PatchMethod == patchMethod);
            });

        // Security patches are left alone: swallowing there could hide a failed block.
        private static void AddFinalizers()
        {
            if (instance == null) return;

            var finalizer = new HarmonyMethod(patchFinalizer);

            foreach (MethodBase method in HarmonyLib.Harmony.GetAllPatchedMethods().ToList())
            {
                try
                {
                    lock (protectedLock)
                    {
                        if (ProtectedMethods.Contains(method))
                            continue;
                    }

                    var info = HarmonyLib.Harmony.GetPatchInfo(method);
                    if (info == null)
                        continue;

                    if (!ContainsOwner(info.Prefixes, instance.Id) && !ContainsOwner(info.Postfixes, instance.Id))
                        continue;

                    if (ContainsOwner(info.Finalizers, instance.Id))
                        continue;

                    instance.Patch(method, finalizer: finalizer);
                }
                catch (Exception ex)
                {
                    Logs.LogError($"Failed to add finalizer to {method?.Name}: {ex}");
                }
            }
        }

        public static void UnpatchAll()
        {
            if (instance == null || !IsPatched) return;

            var securityTypes = GetTypes()
                .Where(t => t?.GetCustomAttribute<SecurityPatch>() != null)
                .ToArray();

            instance.UnpatchSelf();
            IsPatched = false;

            if (securityTypes.Length > 0)
            {
                var reinit = new HarmonyLib.Harmony(PluginInfo.GUID);
                foreach (var type in securityTypes)
                {
                    try
                    {
                        PatchClass(reinit, type);
                    }
                    catch (Exception ex)
                    {
                        Logs.LogError($"Failed to restore security patch {type.FullName} after UnpatchAll: {ex}");
                        CriticalPatchFailed = true;
                    }
                }
                instance = reinit;
                IsPatched = true;
            }
            else
            {
                instance = null;
            }
        }

        internal static void ApplyPatch(Type targetClass, string methodName, MethodInfo prefix = null, MethodInfo postfix = null, Type[] parameterTypes = null)
        {
            if (targetClass == null)
                throw new ArgumentNullException(nameof(targetClass));

            if (string.IsNullOrWhiteSpace(methodName))
                throw new ArgumentException("Method name cannot be null or empty.", nameof(methodName));

            instance ??= new HarmonyLib.Harmony(PluginInfo.GUID);

            var original =
                (parameterTypes == null ?
                targetClass.GetMethod(methodName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static) :
                targetClass.GetMethod(methodName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static, null, parameterTypes, null)) ?? throw new Exception($"Method '{methodName}' not found on {targetClass.FullName}");

            instance.Patch(original,
                prefix: prefix != null ? new HarmonyMethod(prefix) : null,
                postfix: postfix != null ? new HarmonyMethod(postfix) : null);
        }

        internal static void RemovePatch(Type targetClass, string methodName, Type[] parameterTypes = null)
        {
            if (instance == null)
                return;

            if (targetClass == null)
                throw new ArgumentNullException(nameof(targetClass));

            if (string.IsNullOrWhiteSpace(methodName))
                throw new ArgumentException("Method name cannot be null or empty.", nameof(methodName));

            var original =
                (parameterTypes == null ?
                targetClass.GetMethod(methodName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static) :
                targetClass.GetMethod(methodName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static, null, parameterTypes, null)) ?? throw new Exception($"Method '{methodName}' not found on {targetClass.FullName}");

            lock (protectedLock)
            {
                if (ProtectedMethods.Contains(original))
                {
                    Logs.LogError($"Refused to remove protected patch: {targetClass.FullName}.{methodName}");
                    return;
                }
            }

            instance.Unpatch(original, HarmonyPatchType.All, instance.Id);
        }

        private static Type[] GetTypes()
        {
            try
            {
                return Assembly.GetExecutingAssembly().GetTypes();
            }
            catch (ReflectionTypeLoadException e)
            {
                return e.Types.Where(t => t != null).ToArray();
            }
        }

        public static void PatchIntegrityCheck()
        {
            if (instance == null) return;

            List<MethodBase> protectedSnapshot;
            lock (protectedLock)
            {
                protectedSnapshot = ProtectedMethods.ToList();
            }

            var infoCache = new Dictionary<MethodBase, HarmonyLib.Patches>(protectedSnapshot.Count);
            var missingByType = new HashSet<Type>();

            foreach (var method in protectedSnapshot)
            {
                var info = HarmonyLib.Harmony.GetPatchInfo(method);
                infoCache[method] = info;

                if (info == null)
                {
                    CriticalPatchFailed = true;
                    continue;
                }

                bool owned = false;
                if (!ContainsOwner(info.Prefixes, instance.Id) &&
                    !ContainsOwner(info.Postfixes, instance.Id) &&
                    !ContainsOwner(info.Transpilers, instance.Id) &&
                    !ContainsOwner(info.Finalizers, instance.Id))
                {
                    RemoveForeignOwners(method, info);
                    owned = false;
                }
                else
                {
                    owned = true;
                }

                if (!owned)
                    CriticalPatchFailed = true;
            }

            List<Type> securityTypes;
            lock (protectedLock)
                securityTypes = PatchClassOriginals.Keys.ToList();

            foreach (var type in securityTypes)
            {
                bool stillMissing = protectedSnapshot
                    .Where(m => ProtectedMethodBelongsToPatchClass(type, m))
                    .Any(m => !infoCache.TryGetValue(m, out var info) || info == null ||
                              !ContainsOwner(info.Prefixes, instance.Id) &&
                              !ContainsOwner(info.Postfixes, instance.Id) &&
                              !ContainsOwner(info.Transpilers, instance.Id) &&
                              !ContainsOwner(info.Finalizers, instance.Id));

                if (!stillMissing) continue;
                ReapplySecurityPatch(type);
            }
        }

        private static void ReapplySecurityPatch(Type type)
        {
            try
            {
                PatchClass(instance, type);
                var reapplied = FindOriginals(type);
                if (reapplied != null)
                {
                    lock (protectedLock)
                    {
                        if (!PatchClassOriginals.TryGetValue(type, out var set))
                        {
                            set = new HashSet<MethodBase>();
                            PatchClassOriginals[type] = set;
                        }

                        foreach (var m in reapplied)
                        {
                            if (m == null) continue;
                            ProtectedMethods.Add(m);
                            set.Add(m);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logs.LogError($"Failed to reapply security patch on {type.FullName}: {ex}");
            }
        }

        private static List<MethodBase> FindOriginals(Type patchClass)
        {
            return HarmonyLib.Harmony.GetAllPatchedMethods().Where(method =>
            {
                var info = HarmonyLib.Harmony.GetPatchInfo(method);
                return info != null && info.Prefixes.Concat(info.Postfixes)
                    .Concat(info.Transpilers).Concat(info.Finalizers)
                    .Any(patch => patch.owner == instance.Id && patch.PatchMethod.DeclaringType == patchClass);
            }).ToList();
        }
        private static bool ContainsOwner(IEnumerable<Patch> patches, string ownerId)
        {
            foreach (var p in patches)
                if (p.owner == ownerId) return true;
            return false;
        }

        private static void RemoveForeignOwners(MethodBase method, HarmonyLib.Patches info)
        {
            var foreignOwners = new HashSet<string>();
            CollectOwners(info.Prefixes, instance.Id, foreignOwners);
            CollectOwners(info.Postfixes, instance.Id, foreignOwners);
            CollectOwners(info.Transpilers, instance.Id, foreignOwners);
            CollectOwners(info.Finalizers, instance.Id, foreignOwners);

            foreach (var owner in foreignOwners)
            {
                try { instance.Unpatch(method, HarmonyPatchType.All, owner); }
                catch (Exception ex) { Logs.LogError($"Failed to remove patch from {method.Name}: {ex}"); }
            }
        }

        private static void CollectOwners(IEnumerable<Patch> patches, string excludeId, HashSet<string> into)
        {
            foreach (var p in patches)
                if (!string.IsNullOrEmpty(p.owner) && p.owner != excludeId)
                    into.Add(p.owner);
        }

        private static bool ProtectedMethodBelongsToPatchClass(Type patchClass, MethodBase original)
        {
            lock (protectedLock)
            {
                return PatchClassOriginals.TryGetValue(patchClass, out var known) && known.Contains(original);
            }
        }

        internal static HarmonyLib.Harmony instance;
        public const string InstanceId = PluginInfo.GUID;

        [RunOnLaunch(LaunchPriority.PatchReport)]
        public static void ReportErrors()
        {
            if (PatchErrors > 0)
            {
                if (CriticalPatchFailed)
                {
                    string message = "A critical patch has failed, and you have been blocked from joining rooms for safety reasons. Please report this as an issue to the GitHub repository.";
                    Notifications.SendFormat("red", "ERROR", $"{message}", 10000);
                    References.Computer.GeneralFailureMessage(message);
                    if (Networking.InRoom)
                        ManagerRegistry.NetworkSystem.ReturnToSinglePlayer();
                }
                else
                    Notifications.SendFormat("red", "ERROR", $"{PatchErrors} patch{(PatchErrors > 1 ? "es" : "")} failed to initialize. Please report this as an issue to the GitHub repository.", 10000);
            }
        }
    }
}