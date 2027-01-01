/*
 * ii's Stupid Menu  Libraries/Entities/ThrowableProjectiles.cs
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

using GorillaLocomotion;
using GorillaTag.CosmeticSystem;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Core;
using iiMenu.Modules;
using iiMenu.Modules.Categories;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace iiMenu.Libraries.Entities
{
    /// <summary>
    /// The projectile cache and lookup system shared by the projectile mods,.
    /// </summary>
    public static class ThrowableProjectiles
    {
        public class ProjectileEntry
        {
            public string Name;
            public SnowballThrowable ThrowableLeft;
            public SnowballThrowable ThrowableRight;
            public int ThrowableIndex;
            public int Model = -1;
            public string CosmeticId;
            private float nextResolve;

            public SnowballThrowable Throwable
            {
                get
                {
                    Resolve();
                    return ThrowableRight ?? ThrowableLeft;
                }
            }

            public void Resolve()
            {
                if (ThrowableLeft == null) ThrowableLeft = FindByThrowableIndex(SnowballMaker.leftHandInstance, ThrowableIndex);
                if (ThrowableRight == null) ThrowableRight = FindByThrowableIndex(SnowballMaker.rightHandInstance, ThrowableIndex);
                if (ThrowableLeft != null) ThrowableLeft.velocityEstimator = SnowballMaker.leftHandInstance?.velocityEstimator;
                if (ThrowableRight != null) ThrowableRight.velocityEstimator = SnowballMaker.rightHandInstance?.velocityEstimator;
                if ((ThrowableLeft != null && ThrowableRight != null) || Time.unscaledTime < nextResolve || !EnsureProjectileSystem()) return;
                var registry = References.LocalRig?.cosmeticsObjectRegistry;
                if (registry == null || string.IsNullOrEmpty(CosmeticId)) return;
                nextResolve = Time.unscaledTime + 5f;
                try
                {
                    bool hasLeft = CosmeticsV2Spawner_Dirty.GetPlayfabIdFromThrowableIndex(true, ThrowableIndex, out string leftId);
                    bool hasRight = CosmeticsV2Spawner_Dirty.GetPlayfabIdFromThrowableIndex(false, ThrowableIndex, out string rightId);
                    string requested = null;
                    if (hasLeft && ThrowableLeft == null) { registry.Cosmetic(leftId); requested = leftId; }
                    if (hasRight && ThrowableRight == null && rightId != requested) registry.Cosmetic(rightId);
                    if (!hasLeft && !hasRight) registry.Cosmetic(CosmeticId);
                }
                catch (Exception ex) { Logs.LogError($"Loading projectile {Name} failed: {ex}"); }
            }
        }

        public enum ThrowableHand
        {
            Left,
            Right,
            Both,
            Dynamic
        }

        internal static List<ProjectileEntry> _cachedProjectileEntries;
        private static float _nextCacheAttempt;
        private static bool splittingModels;
        private static float nextPrepareAttempt;

        private static bool EnsureProjectileSystem()
        {
            if (CosmeticsV2Spawner_Dirty.isPrepared) return true;
            if (ManagerRegistry.CosmeticsController == null || !ManagerRegistry.CosmeticsController.v2_allCosmeticsInfoAssetRef_isLoaded ||
                !GTPlayer.hasInstance || References.LocalRig == null || VRRigCache.Instance == null ||
                CosmeticsV2Spawner_Dirty._gVRRigDatas.Count > 0 || Time.unscaledTime < nextPrepareAttempt) return false;
            nextPrepareAttempt = Time.unscaledTime + 5f;
            try
            {
                Logs.LogWarning("Projectile cosmetics loader has not started; preparing it now");
                CosmeticsV2Spawner_Dirty.PrepareLoadOpInfos();
            }
            catch (Exception ex) { Logs.LogError($"Preparing projectile cosmetics failed: {ex}"); }
            return CosmeticsV2Spawner_Dirty.isPrepared;
        }

        public static void BuildProjectileCache(Action onComplete = null)
        {
            if (_cachedProjectileEntries != null)
            {
                onComplete?.Invoke();
                return;
            }
            if (splittingModels || Time.unscaledTime < _nextCacheAttempt || ManagerRegistry.CosmeticsController == null)
                return;

            try
            {
                var entries = new List<ProjectileEntry>();
                var parts = new Dictionary<int, CosmeticPart[]>();
                var asset = ManagerRegistry.CosmeticsController.v2_allCosmeticsInfoAssetRef.Asset as AllCosmeticsArraySO;
                IEnumerable<CosmeticInfoV2> cosmetics = asset != null
                    ? asset.sturdyAssetRefs.Where(item => item.obj != null).Select(item => item.obj.info)
                    : ManagerRegistry.CosmeticsController.v2_allCosmetics;
                if (cosmetics == null) return;
                foreach (CosmeticInfoV2 info in cosmetics)
                {
                    if (!info.isThrowable || entries.Exists(entry => entry.ThrowableIndex == info.throwableIndex))
                        continue;
                    string name = CleanProjectileName(info.displayName);
                    if (name == "Firework Mortar")
                        continue;
                    entries.Add(new ProjectileEntry { Name = name, ThrowableIndex = info.throwableIndex, CosmeticId = info.playFabID });
                    parts[info.throwableIndex] = info.holdableParts ?? Array.Empty<CosmeticPart>();
                }
                if (entries.Count == 0)
                {
                    _nextCacheAttempt = Time.unscaledTime + 1f;
                    return;
                }
                entries = entries.OrderBy(entry => entry.Name, StringComparer.Ordinal).ThenBy(entry => entry.ThrowableIndex).ToList();
                foreach (var duplicates in entries.GroupBy(entry => entry.Name).Where(group => group.Count() > 1).ToList())
                {
                    int number = 1;
                    foreach (ProjectileEntry entry in duplicates.Skip(1))
                        entry.Name = $"{entry.Name} {++number}";
                }
                splittingModels = true;
                Coroutines.instance.StartCoroutine(SplitModels(entries, parts, onComplete));
            }
            catch (Exception ex)
            {
                Logs.LogError($"BuildProjectileCache failed: {ex}");
                splittingModels = false;
                _nextCacheAttempt = Time.unscaledTime + 5f;
            }
        }

        private static IEnumerator SplitModels(List<ProjectileEntry> entries, Dictionary<int, CosmeticPart[]> parts, Action onComplete)
        {
            var split = new List<ProjectileEntry>();
            float deadline = Time.unscaledTime + 20f;

            foreach (ProjectileEntry entry in entries)
            {
                string[] names = null;
                foreach (CosmeticPart part in parts[entry.ThrowableIndex])
                {
                    if (names != null || Time.unscaledTime > deadline || part.prefabAssetRef == null || !part.prefabAssetRef.RuntimeKeyIsValid())
                        continue;

                    AsyncOperationHandle<GameObject> handle = Addressables.LoadAssetAsync<GameObject>(part.prefabAssetRef.RuntimeKey);
                    while (!handle.IsDone && Time.unscaledTime < deadline)
                        yield return null;

                    try
                    {
                        if (handle.IsDone && handle.Status == AsyncOperationStatus.Succeeded)
                            names = GetModelNames(entry.Name, handle.Result.GetComponentInChildren<SnowballThrowable>(true));
                    }
                    catch (Exception ex) { Logs.LogError($"Reading the models of {entry.Name} failed: {ex}"); }

                    Addressables.Release(handle);
                }

                if (names == null || names.Length < 2)
                {
                    split.Add(entry);
                    continue;
                }

                for (int i = 0; i < names.Length; i++)
                    split.Add(new ProjectileEntry { Name = names[i], ThrowableIndex = entry.ThrowableIndex, CosmeticId = entry.CosmeticId, Model = i });
            }

            _cachedProjectileEntries = split;
            splittingModels = false;
            Logs.Log($"Loaded {split.Count} projectile choices from {entries.Count} projectiles");
            if (Manager.modules != null) Manager.GetIndex("Change Projectile")?.onValueChanged?.Invoke();
            onComplete?.Invoke();
        }

        private static string[] GetModelNames(string baseName, SnowballThrowable throwable)
        {
            if (throwable == null)
                return null;
            if (!throwable.randomModelSelection || throwable.localModels == null)
                return Array.Empty<string>();

            return NameModels(baseName,
                throwable.localModels.Select(model => model.projectilePrefab.name).ToArray(),
                throwable.localModels.Select(model => model.name).ToArray());
        }

        // Names each model after what is different between the asset names
        private static string[] NameModels(string baseName, string[] projectiles, string[] models)
        {
            string[] names = null;
            foreach (string[] assets in new[] { projectiles, models })
            {
                string[][] words = assets.Select(asset => Regex.Replace(Regex.Replace(asset, "([a-z])([A-Z0-9])", "$1 $2"), "[^A-Za-z0-9]+", " ").Trim().Split(' ')).ToArray();
                int shortest = words.Min(list => list.Length), start = 0, end = 0;
                while (start < shortest && words.All(list => list[start].Equals(words[0][start], StringComparison.OrdinalIgnoreCase)))
                    start++;
                while (end < shortest - start && words.All(list => list[list.Length - 1 - end].Equals(words[0][words[0].Length - 1 - end], StringComparison.OrdinalIgnoreCase)))
                    end++;

                string[] different = words.Select(list => string.Join(" ", list.Skip(start).Take(list.Length - start - end).Select(word => word.TrimStart('0')))).ToArray();
                if (start > 0)
                    different = different.Select(name => $"{baseName} {name}".Trim()).ToArray();
                if (different.Distinct().Count() != different.Length || different.Any(string.IsNullOrWhiteSpace))
                    continue;

                names ??= different;
                if (start > 0)
                    return different;
            }

            return names ?? projectiles.Select((_, i) => $"{baseName} {i + 1}").ToArray();
        }

        public static void LoadProjectileCache()
        {
            if (_cachedProjectileEntries == null)
                BuildProjectileCache();
        }

        private static SnowballThrowable FindByThrowableIndex(SnowballMaker maker, int throwableIndex)
        {
            if (maker == null || maker.snowballs == null)
                return null;
            foreach (var sb in maker.snowballs)
            {
                if (sb != null && sb.throwableMakerIndex == throwableIndex)
                    return sb;
            }
            return null;
        }

        public static IReadOnlyList<ProjectileEntry> GetAll()
        {
            if (_cachedProjectileEntries == null)
                BuildProjectileCache();
            return (IReadOnlyList<ProjectileEntry>)_cachedProjectileEntries ?? Array.Empty<ProjectileEntry>();
        }

        public static ProjectileEntry GetPreferredProjectileEntry()
        {
            IReadOnlyList<ProjectileEntry> all = GetAll();
            if (all.Count == 0)
                return null;
            int index = Projectile.ProjectileMode;
            if (index < 0 || index >= all.Count)
            {
                index = 0;
                Projectile.ProjectileMode = index;
            }
            all[index].Resolve();
            return all[index];
        }

        public static ProjectileEntry GetGrowingSnowballProjectileEntry()
        {
            ProjectileEntry entry = GetPreferredProjectileEntry();
            return entry?.Throwable is GrowingSnowballThrowable ? entry : FindProjectile("Growing Snowball");
        }

        private static readonly Dictionary<string, ProjectileEntry> found = new Dictionary<string, ProjectileEntry>();
        private static IReadOnlyList<ProjectileEntry> foundIn;

        public static ProjectileEntry FindProjectile(string name)
        {
            IReadOnlyList<ProjectileEntry> all = GetAll();
            if (foundIn != all)
            {
                found.Clear();
                foundIn = all;
            }

            if (!found.TryGetValue(name, out ProjectileEntry entry))
                found[name] = entry = all.FirstOrDefault(e => e.Name.Contains(name, StringComparison.OrdinalIgnoreCase));

            return entry;
        }

        public static string CleanProjectileName(string name)
        {
            name = name.Trim().TrimEnd('.');

            name = Regex.Replace(name, "([a-z])([A-Z])", "$1 $2");
            name = Regex.Replace(name, @"\s+", " ").Trim();

            name = Regex.Replace(name, @"^Throwable\s+", "", RegexOptions.IgnoreCase);
            name = Regex.Replace(
                name,
                @"(\s+(Right Hand|Left Hand|Right|Left|Projectile|Throwable|R|L))+$",
                "",
                RegexOptions.IgnoreCase);

            name = name.Trim();
            name = Regex.Replace(name, @"\s+", " ");
            name = Strings.ToTitleCase(name);

            switch (name)
            {
                case "Layerdip":
                    return "Layer Dip";
                case "Icecreamscoop":
                    return "Ice Cream Scoop";
                case "Portable Bonfire Stick":
                    return "Bonfire Stick";
                case "Tricktreat Piece":
                    return "Trick or Treat";
                default:
                    break;
            }
            return name;
        }
    }
}
