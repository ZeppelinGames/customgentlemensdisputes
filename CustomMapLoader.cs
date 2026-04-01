using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Core;
using DisputeLib;
using FishNet;
using Game;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Tables;
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using customgentlemensdisputes.maps;

namespace customgentlemensdisputes.Maps {
   
    public static class CustomMapRegistry {
        private static readonly List<CustomMap> _maps = new();
        public static IReadOnlyList<CustomMap> Maps => _maps;

        public static void RegisterAll() {
            foreach (var map in Constants.MAPS_TO_LOAD) {
                RegisterMap(map);
            }
        }

        public static void RegisterMap(CustomMap map) {
            if (_maps.Any(m => m.SceneName == map.SceneName)) {
                Plugin.Log.LogWarning(
                    $"[MapRegistry] '{map.SceneName}' already registered, skipping.");
                return;
            }
            _maps.Add(map);
            Plugin.Log.LogInfo(
                $"[MapRegistry] Queued map: '{map.DisplayName}' (scene: {map.SceneName})");
        }

        // Call from GameSingleton Awake postfix
        public static void InjectQueuedMaps() {
            foreach (var map in CustomMapRegistry.Maps) {
                var levels = GameSingleton.Instance.gameDesignData.levels;

                if (levels.Any(e => e.scenes != null && e.scenes.Contains(map.SceneName)))
                    continue;

                var entry = new GameDesignData.MapEntry {
                    scenes = new[] { map.SceneName },
                    availability = GameDesignData.Availability.FullVersion,
                    maxItemSpawnMultiplier = map.MaxItemSpawnMultiplier,
                    icon = CustomMapLoader.GetCachedIcon(map.SceneName)
                };

                // Wire up localized title from existing map's table
                var existingTitle = levels
                    .FirstOrDefault(e => e?.levelTitle != null &&
                        !string.IsNullOrEmpty(e.levelTitle.TableReference.ToString()))
                    ?.levelTitle;

                if (existingTitle != null) {
                    string key = $"CustomMap_{map.SceneName}_Title";
                    InjectLocalizedString(existingTitle.TableReference, key, map.DisplayName);
                    entry.levelTitle = new LocalizedString(
                        existingTitle.TableReference, key);
                }

                levels.Add(entry);
                Plugin.Log.LogInfo(
                    $"[MapRegistry] Injected '{map.DisplayName}' at index {levels.Count - 1}.");
            }
        }

        private static void InjectLocalizedString(TableReference tableRef, string key, string value) {
            try {
                var op = LocalizationSettings.StringDatabase.GetTableAsync(tableRef);
                op.WaitForCompletion();
                if (!op.IsDone || op.Result == null) return;
                var table = op.Result;
                if (table.GetEntry(key) == null) table.AddEntry(key, value);
                else table.GetEntry(key).Value = value;
            } catch (Exception e) {
                Plugin.Log.LogWarning($"[MapRegistry] Localization failed for '{key}': {e.Message}");
            }
        }

        public static CustomMap GetBySceneName(string sceneName)
            => _maps.FirstOrDefault(m => m.SceneName == sceneName);
    }

    [HarmonyPatch(typeof(GameDesignData), nameof(GameDesignData.Init))]
    public static class Patch_GameDesignData_Init_RegisterMaps {
        static void Postfix(GameDesignData __instance) {
            if (CustomMapRegistry.Maps.Count == 0) return;

            // Discover localization table from existing map entries
            TableReference? tableRef = null;
            foreach (var existingEntry in __instance.levels) {
                if (existingEntry?.levelTitle != null &&
                    !string.IsNullOrEmpty(
                        existingEntry.levelTitle.TableReference.ToString())) {
                    tableRef = existingEntry.levelTitle.TableReference;
                    break;
                }
            }

            foreach (var map in CustomMapRegistry.Maps) {
                // Guard against double-registration on Init() re-calls
                if (__instance.levels.Any(
                        e => e.scenes != null && e.scenes.Contains(map.SceneName)))
                    continue;

                var entry = new GameDesignData.MapEntry {
                    scenes = new[] { map.SceneName },
                    availability = GameDesignData.Availability.FullVersion,
                    maxItemSpawnMultiplier = map.MaxItemSpawnMultiplier,
                    // Icon loaded from bundle - may be null if bundle not loaded yet
                    icon = CustomMapLoader.GetCachedIcon(map.SceneName)
                };

                // Wire up localised title
                if (tableRef.HasValue) {
                    string key = $"CustomMap_{map.SceneName}_Title";
                    InjectLocalizedString(tableRef.Value, key, map.DisplayName);
                    entry.levelTitle = new LocalizedString(tableRef.Value, key);
                }

                __instance.levels.Add(entry);

                Plugin.Log.LogInfo(
                    $"[MapRegistry] Injected '{map.DisplayName}' at index " +
                    $"{__instance.levels.Count - 1}.");
            }
        }

        private static void InjectLocalizedString(
            TableReference tableRef, string key, string value) {
            try {
                var op = LocalizationSettings.StringDatabase.GetTableAsync(tableRef);
                op.WaitForCompletion();
                if (!op.IsDone || op.Result == null) return;

                var table = op.Result;
                if (table.GetEntry(key) == null) table.AddEntry(key, value);
                else table.GetEntry(key).Value = value;
            } catch (Exception e) {
                Plugin.Log.LogWarning(
                    $"[MapRegistry] Could not inject localized string '{key}': {e.Message}");
            }
        }
    }

    public static class CustomMapLoader {
        public static AssetBundle CustomMapsBundle { get; private set; }

        // Tag names - must match tags assigned in shadow Unity project
        public const string TAG_PLAYER_SPAWN = "MGD_PlayerSpawn";
        public const string TAG_ITEM_SPAWN = "MGD_ItemSpawn";

        // Minimum counts - warnings logged if under these
        private const int MIN_PLAYER_SPAWNS = 8;
        private const int MIN_ITEM_SPAWNS = 18;

        // Loaded bundles - kept resident so scenes can be loaded by name
        private static readonly Dictionary<string, AssetBundle> _bundles = new();

        // Icon sprites extracted from bundles at load time
        // keyed by SceneName - consumed by Patch_GameDesignData_Init_RegisterMaps
        private static readonly Dictionary<string, Sprite> _iconCache = new();

        public static Sprite GetCachedIcon(string sceneName)
            => _iconCache.TryGetValue(sceneName, out var s) ? s : null;

        public static void Init(BepInEx.PluginInfo Info) {
            SceneManager.sceneLoaded += OnSceneLoaded;

            string bundlePath = Path.Combine(Path.GetDirectoryName(Info.Location), Constants.MAP_ASSET_BUNDLE_NAME);

            CustomMapsBundle = AssetBundle.LoadFromFile(bundlePath);
            if (CustomMapsBundle == null) {
                Plugin.Log.LogError($"[MapLoader] LoadFromFile returned null at: {bundlePath}");
                return;
            }

            foreach (var map in CustomMapRegistry.Maps)
                LoadBundleForMap(map);
        }

        public static void Shutdown() {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private static void LoadBundleForMap(CustomMap map) {
            Plugin.Log.LogInfo(
                $"[MapLoader] Looking for bundle at: " +
                $"{Path.Combine(Constants.MAP_ASSET_PATH, map.SceneName)}");

            var scenes = CustomMapsBundle.GetAllScenePaths();
            Plugin.Log.LogInfo(
                $"[MapLoader] Bundle loaded. Scenes inside: " +
                string.Join(", ", scenes));

            _bundles[map.SceneName] = CustomMapsBundle;
        }
        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) {
            var map = CustomMapRegistry.GetBySceneName(scene.name);
            if (map == null) return;

            Plugin.Log.LogInfo(
                $"[MapLoader] Custom map scene loaded: '{scene.name}'. " +
                $"Injecting required objects...");

            CoroutineRunner.Run(InjectMapObjects(map));
        }

        private static IEnumerator InjectMapObjects(CustomMap map) {
            yield return null;

            TryInject("PlayerSpawns", () => InjectPlayerSpawns(map));
            TryInject("ItemSpawns", () => InjectItemSpawns(map));

            if (InstanceFinder.IsServerStarted) {
                yield return null; // extra frame - ensure SessionManager ready
                TryInject("LoadMarker", SpawnLoadMarker);
            }

            Plugin.Log.LogInfo(
                $"[MapLoader] Injection complete for '{map.SceneName}'.");
        }

        private static void TryInject(string name, Action action) {
            try {
                action();
            } catch (Exception e) {
                Plugin.Log.LogError($"[MapLoader] Failed to inject {name}: {e}");
            }
        }

        private static void InjectPlayerSpawns(CustomMap map) {
            var parent = GameObject.Find(TAG_PLAYER_SPAWN);

            if (parent == null) {
                Plugin.Log.LogError(
                    $"[MapLoader] No GameObject named 'MGD_PlayerSpawns' found in " +
                    $"'{map.SceneName}'. Create a parent GameObject with this name " +
                    $"and place spawn points as children.");
                return;
            }

            int count = parent.transform.childCount;
            if (count == 0) {
                Plugin.Log.LogError(
                    $"[MapLoader] 'MGD_PlayerSpawns' has no children in '{map.SceneName}'.");
                return;
            }

            if (count < MIN_PLAYER_SPAWNS)
                Plugin.Log.LogWarning(
                    $"[MapLoader] Only {count} player spawns (recommend {MIN_PLAYER_SPAWNS}+).");

            var spawnParent = new GameObject("PlayerSpawns");
            for (int i = 0; i < count; i++) {
                var spawn = new GameObject($"Spawns ({i})");
                spawn.transform.SetParent(spawnParent.transform, false);
                spawn.transform.position = parent.transform.GetChild(i).position;
                spawn.AddComponent<SpawnPoint>(); // required by StartRound
            }

            Plugin.Log.LogInfo($"[MapLoader] Injected {count} player spawns.");
        }

        private static void InjectItemSpawns(CustomMap map) {
            var parent = GameObject.Find(TAG_ITEM_SPAWN);

            if (parent == null) {
                Plugin.Log.LogError(
                    $"[MapLoader] No GameObject named 'MGD_ItemSpawns' found in '{map.SceneName}'.");
                return;
            }

            int count = parent.transform.childCount;
            if (count == 0) {
                Plugin.Log.LogError($"[MapLoader] 'MGD_ItemSpawns' has no children.");
                return;
            }

            if (count < MIN_ITEM_SPAWNS)
                Plugin.Log.LogWarning(
                    $"[MapLoader] Only {count} item spawns (recommend {MIN_ITEM_SPAWNS}+).");

            var spawnParent = new GameObject("ItemSpawns");
            for (int i = 0; i < count; i++) {
                var spawn = new GameObject($"Spawns ({i})");
                spawn.transform.SetParent(spawnParent.transform, false);
                spawn.transform.position = parent.transform.GetChild(i).position;

                var spawnPoint = spawn.AddComponent<ItemSpawnPoint>();
                spawnPoint.itemSpawnType = ItemSpawnPoint.ItemSpawnType.Both;
            }

            Plugin.Log.LogInfo($"[MapLoader] Injected {count} item spawns.");
        }

        private static void SpawnLoadMarker() {
            var nm = InstanceFinder.NetworkManager;
            if (nm == null) return;

            FishNet.Object.NetworkObject prefab = null;

            // Cast to SinglePrefabObjects to access Prefabs list directly
            var singlePrefabs = nm.SpawnablePrefabs as FishNet.Managing.Object.SinglePrefabObjects;
            if (singlePrefabs != null) {
                foreach (var p in singlePrefabs.Prefabs) {
                    if (p != null && p.GetComponent<LoadMarker>() != null) {
                        prefab = p;
                        break;
                    }
                }
            } else {
                // Fallback - works on any PrefabObjects implementation
                int count = nm.SpawnablePrefabs.GetObjectCount();
                for (int i = 0; i < count; i++) {
                    var obj = nm.SpawnablePrefabs.GetObject(true, i);
                    if (obj != null && obj.GetComponent<LoadMarker>() != null) {
                        prefab = obj;
                        break;
                    }
                }
            }

            if (prefab == null) {
                Plugin.Log.LogError(
                    "[MapLoader] LoadMarker not found in SpawnablePrefabs. " +
                    "Loading screen will hang. Verify FishNet version matches game.");
                return;
            }

            var go = Object.Instantiate(prefab.gameObject);
            InstanceFinder.ServerManager.Spawn(go);
            Plugin.Log.LogInfo("[MapLoader] LoadMarker spawned.");
        }
    }

    internal class CoroutineRunner : MonoBehaviour {
        private static CoroutineRunner _instance;

        internal static void Run(IEnumerator routine) {
            if (_instance == null) {
                var go = new GameObject("__MapLoaderCoroutineRunner");
                Object.DontDestroyOnLoad(go);
                _instance = go.AddComponent<CoroutineRunner>();
            }
            _instance.StartCoroutine(routine);
        }
    }

    [HarmonyPatch(typeof(GameSingleton), "Awake")]
    public static class Patch_RegisterCustomMaps {
        static void Postfix() {
            if (GameSingleton.Instance == null) return;
            CustomMapRegistry.RegisterAll();
            CustomMapRegistry.InjectQueuedMaps();
        }
    }
}