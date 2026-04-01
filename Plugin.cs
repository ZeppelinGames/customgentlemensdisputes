using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using customgentlemensdisputes.Maps;

namespace customgentlemensdisputes;

public static class PluginInfo {
    public const string PLUGIN_GUID = "com.YOUR_PLUGIN_NAME.plugins.moregentlemandisputes";
    public const string PLUGIN_NAME = "Custom Gentlemens Disputes";
    public const string PLUGIN_VERSION = "1.0.0.0";
}

[BepInPlugin(PluginInfo.PLUGIN_GUID, PluginInfo.PLUGIN_NAME, PluginInfo.PLUGIN_VERSION)]
public class Plugin : BaseUnityPlugin {
    internal static ManualLogSource Log;
    private Harmony _harmony;

    private void Awake() {
        Log = Logger;
        _harmony = new Harmony(PluginInfo.PLUGIN_GUID);
        _harmony.PatchAll();
        Log.LogInfo($"{PluginInfo.PLUGIN_NAME} loaded!");

        PerkAssetBundleLoader.Init(Info);
        CustomMapLoader.Init(Info);
    }
}