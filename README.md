# Custom Gentlemen's Disputes
Setup for modding custom maps and perks into "A Gentlemen's Dispute" (AGD)

Requires [BepInEx](https://docs.bepinex.dev/index.html)

### Required Lib References
- BepInEx.dll
- AGD.dll
- FishNet.Runtime.dll
- Unity.Localisation.dll
- Unity.ResourceManager.dll
- Unity.TextMeshPro.dll
- UnityEngine.UI.dll

### Creating Proxy Unity Project
- Create new Unity project matching current Unity version of AGD
- Install matching version of Addressables

### Creating Custom Perks
- Create new class inheriting `CustomPerk`

```cs
public class MyCustomPerk : CustomPerk {
    public override string displayTitle => "My Perk";
    public override string displayDesc => "This is a new custom perk";
    public override string perkIconKey => "perk_icon"; // This will match the asset bundle

    // Implement perk mod here
}
```
- Add custom class to perks list
```cs
public static class Constants {
    // Should all inherit CustomPerk
    public static Type[] PERKS_TO_LOAD = [
        typeof(MyCustomPerk)
    ];
}
```

#### Adding perk icons
Perk icons are 179x256 pngs. In proxy Unity project:
- Create folder `Assets/CustomPerkIcons/` (matching `Constants.PERK_ICON_PATH`)
- Import image and set `Texture Type` as `Sprite`
- Mark asset as Addressable
- Create Addressables Group (if one does not already exist), named `perkicons` (matching `Constants.PERK_ASSET_BUNDLE_NAME`)
- Build asset bundle and copy into root of BepInEx plugin directory. Make sure name matches `Constants.PERK_ASSET_BUNDLE_NAME` 
- In your custom perk class set `perkIconKey` to the name of the asset in the Unity project (no file extension, `.png` assumed)

### Creating Custom Maps
- Create folder `Assets/CustomMaps/` (matching `Constants.MAP_ASSET_PATH`)
- Create new scene for custom map
- Mark scene as Addressable
- Create Addressables Group (if one does not already exist), named `custommaps` (matching `Constants.MAP_ASSET_BUNDLE_NAME`)
- Build asset bundle and copy into root of BepInEx plugin directory. Make sure name matches `Constants.MAP_ASSET_BUNDLE_NAME`
- Create new class inheriting CustomMap
```cs
public class MyMap : CustomMapDefinition {
    public override string SceneName => "my_map"; // Must match bundled scene name
    public override string DisplayName => "My Map";

    public override float MaxItemSpawnMultiplier => 1f;

    public override string IconAssetPath => null; // set when you have an icon. must be in same bundle as scene
}
```
- Add custom map to maps list
```cs
public static class Constants {
    public static CustomMap[] MAPS_TO_LOAD = [
        new MyMaps()
    ];
}
```

The `CustomMapLoader` requires a few **parent** objects in the Unity scene to be explicitly named to inject the correct components onto them at runtime.
| Name | Component | Desc |
| --- | --- | --- |
| MGD_PlayerSpawn | SpawnPoint | Place where players spawn |
| MGD_ItemSpawn | ItemSpawnPoint | Place where items spawn |

Scene Hierarchy
```
├── MGD_PlayerSpawn
|   ├── Spawn Point 1
|   └── Spawn Point 2
└── MGD_ItemSpawn
    ├── Item spawn 1
    └── Item spawn 2
```

All **children** of the objects named above will have the required component added to them 