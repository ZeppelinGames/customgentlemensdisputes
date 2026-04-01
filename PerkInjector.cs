using Core;
using DisputeLib;
using Game;
using HarmonyLib;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

namespace customgentlemensdisputes {

    // AssetBundle Loading
    public static class PerkAssetBundleLoader {

        public static AssetBundle PerkIconBundle { get; private set; }

        public static Sprite LoadSprite(string name) {
            string path = Path.Combine(Constants.PERK_ICON_PATH, name) + ".png";

            var texture = PerkIconBundle.LoadAsset<Texture2D>(path);
            if (texture == null) {
                Plugin.Log.LogWarning($"[CustomPerkSystem] Texture not found at: {path}");
                return null;
            }

            // Create sprite from the full texture
            return Sprite.Create(
                texture,
                new Rect(0, 0, texture.width, texture.height),
                new Vector2(0.5f, 0.5f), // pivot center
                100f);                    // pixels per unit
        }

        public static void Init(BepInEx.PluginInfo info) {

            var bundlePath = Path.Combine(Path.GetDirectoryName(info.Location), Constants.PERK_ASSET_BUNDLE_NAME);

            PerkIconBundle = AssetBundle.LoadFromFile(bundlePath);

            if (PerkIconBundle == null)
                Debug.LogError("[MGD] Failed to load perk icon bundle.");
            else
                Debug.Log("[MGD] Perk icon bundle loaded.");
        }
    }

    public static class CustomPerkSystem
    {

        private static readonly List<CustomPerk> _customPerks = new();

        public static void RegisterAll()
        {
            foreach (var type in Constants.PERKS_TO_LOAD)
            {
                var perk = (CustomPerk)ScriptableObject.CreateInstance(type);
                Debug.Log($"[CustomPerkSystem] Registering {type.Name}");
                RegisterCustomPerk(perk);
            }
        }

        public static void RegisterCustomPerk(CustomPerk perk)
        {
            if (!_customPerks.Contains(perk))
            {
                _customPerks.Add(perk);
                AddToGameDesignData(perk);
            }
        }

        private static void AddToGameDesignData(CustomPerk perk)
        {
            if (GameSingleton.Instance == null)
            {
                Debug.LogError("[CustomPerkSystem] GameSingleton.Instance is null");
                return;
            }

            var perksArray = GameSingleton.Instance.gameDesignData.perks;
            if (perksArray.Contains(perk)) return;

            var newArray = new Perk[perksArray.Length + 1];
            Array.Copy(perksArray, newArray, perksArray.Length);
            newArray[newArray.Length - 1] = perk;
            GameSingleton.Instance.gameDesignData.perks = newArray;

            perk.availability = GameDesignData.Availability.FullVersion;
            perk.dontIncludeInPool = false;

            if (perk is CustomPerk customPerk)
            {
                SetupCustomPerk(customPerk);
            }
        }

        private static void SetupCustomPerk(CustomPerk perk)
        {
            if (!string.IsNullOrEmpty(perk.perkIconKey) && PerkAssetBundleLoader.PerkIconBundle != null)
            {
                Sprite sprite = PerkAssetBundleLoader.LoadSprite(perk.perkIconKey);
                if (sprite != null)
                    perk.icon = sprite;
                else
                    Plugin.Log.LogWarning(
                        $"[CustomPerkSystem] Sprite '{perk.perkIconKey}' not found in bundle. " +
                        $"Available assets: {string.Join(", ", PerkAssetBundleLoader.PerkIconBundle.GetAllAssetNames())}");
            }

            if (!string.IsNullOrEmpty(perk.displayTitle))
                InjectAndAssignStrings(perk);
        }

        private static void InjectAndAssignStrings(CustomPerk perk)
        {
            // Find the table from any existing perk
            LocalizedString existingTitle = null;
            foreach (var p in GameSingleton.GameDesignData.perks)
            {
                if (p == null || p is CustomPerk) continue;
                if (p.translatedTitle != null &&
                    !string.IsNullOrEmpty(p.translatedTitle.TableReference.ToString()))
                {
                    existingTitle = p.translatedTitle;
                    break;
                }
            }
            if (existingTitle == null) return;

            var tableRef = existingTitle.TableReference;
            var op = LocalizationSettings.StringDatabase.GetTableAsync(tableRef);
            op.WaitForCompletion();
            if (!op.IsDone || op.Result == null) return;

            var table = op.Result;

            table.AddOrUpdate(perk.displayTitleKey, perk.displayTitle);
            table.AddOrUpdate(perk.displayDescKey, perk.displayDesc);

            perk.translatedTitle = new LocalizedString(tableRef, perk.displayTitleKey);
            perk.translatedDesc = new LocalizedString(tableRef, perk.displayDescKey);
        }

        private static void AddOrUpdate(this StringTable table, string key, string value) {
            if (table.GetEntry(key) == null) table.AddEntry(key, value);
            else table.GetEntry(key).Value = value;
        }
    }

    [HarmonyPatch(typeof(GameSingleton), "Awake")]
    public static class Patch_RegisterCustomPerks {
        static void Postfix() {
            if (GameSingleton.Instance == null) return;
            CustomPerkSystem.RegisterAll();
        }
    }
}