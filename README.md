# ArchDandara

ArchDandara is a MelonLoader mod and Archipelago world for **Dandara: Trials of Fear Edition**.

The mod connects Dandara to an Archipelago server, turns chests/NPCs/altars/bosses/shop buys into Archipelago checks, applies received AP items back into the game, and includes a bridge helper for hosted `archipelago.gg` rooms.

![ArchDandara banner](./Banner.png)

## Download

For normal players, use the latest GitHub Release, not the source zip.

The release package includes:

- `Mods/ArchDandara.dll`
- required mod dependency DLLs
- `UserData/ArchDandaraData/Tools/ArchipelagoWssBridge.exe`
- bridge dependency DLLs
- `dandara.apworld`
- the PopTracker pack and example YAML
- `TrialsOfArchipelagoTitle.png`
- `INSTALL.md`

## Install

See [INSTALL.md](./INSTALL.md) for the full setup steps.

Short version:

1. Install MelonLoader for Dandara.
2. Copy the release `Mods` files into your Dandara `Mods` folder.
3. Copy the release `UserData` files into your Dandara folder.
4. Install `dandara.apworld` into Archipelago's custom worlds folder.
5. Generate a Dandara seed.
6. Edit `APDandaraConfig.cfg` or use the in-game ArchSetting menu.
7. Press `F3` in game to connect.

## Building From Source

This repository contains the mod source and APWorld source. It does not intentionally package Dandara's game assemblies in release downloads.

Requirements:

- Windows
- .NET Framework build tools / MSBuild
- NuGet package restore support
- Dandara: Trials of Fear Edition installed
- MelonLoader installed for Dandara
- local game/MelonLoader reference DLLs available where the project file expects them

Restore NuGet packages first if this is a fresh clone:

```powershell
nuget restore .\ArchDandara.sln
```

Build the release package:

```powershell
.\Tools\BuildReleasePackage.ps1
```

The script builds:

- `ArchDandara.csproj`
- `Tools/ArchipelagoWssBridge/ArchipelagoWssBridge.csproj`
- `dist/ArchDandara-release.zip`
- `dist/ArchDandara.apworld`

## Repository Layout

- `Archipelago/` - AP client, slot settings, bridge routing, DeathLink, hint/cache logic.
- `Config/` - config files, install checks, and MelonLoader log filtering.
- `Game/` - game-facing services for item grants, saves, shop visuals, HUD refreshes, and world object changes.
- `Patches/` - Harmony patches into Dandara game classes.
- `DandaraAPWorld/` - Archipelago world source and template YAML.
- `Tools/ArchipelagoWssBridge/` - local websocket bridge used for hosted AP rooms.
- `Banner.png` - project/release image asset.

## Runtime Notes

Hosted Archipelago rooms use secure websocket connections. Dandara's old Unity/Mono runtime cannot reliably connect to hosted `wss://` rooms directly, so ArchDandara routes hosted connections through the included local bridge helper.

The mod checks for required files on startup and logs clear missing-file messages when dependencies are not installed in the expected folders.

## License / Third-Party Files

This project depends on Dandara, MelonLoader, Archipelago.MultiClient.Net, websocket-sharp, Newtonsoft.Json, and HarmonyX. Those projects keep their own licenses.

Do not redistribute Dandara game files. Release packages should contain only this mod, its redistributable dependencies, the APWorld, the bridge helper, and project assets.

# Release 0.0.2.0

## Camp checks

Enable either shuffle independently. For all 199 checks, add both options under your existing Dandara section before generating a new seed with Archipelago 0.6.8.

```yaml
Dandara:
  camp_checks: true
  soul_checks: true
```

Discovering a camp sends a check. Saving, upgrades and outbound travel remain available. Receiving the matching camp unlocks health and potion recovery and lets you travel there, even before visiting, once you have camp teleportation. The destination menu distinguishes visited, locked and received camps.

Eldarian Gates is included. The True Ending route stays unchanged. Both shuffles default to off. Use a fresh save and connect before playing.

## PopTracker 0.0.27

The Settings camp icon and 17 camp markers follow your slot settings. Receiving a destination and discovering the camp are tracked separately. Map positions are approximate.
## Soul checks

Set `soul_checks: true` under `Dandara` before generating a new seed with Archipelago 0.6.8. Connect before starting a fresh save. Leaving the option off keeps vanilla drops.

The shuffle adds 17 Salt Ghost locations across the Overworld (11) and Fear World (6). Each ghost sends a check. Receiving its useful item grants the base salt reward. Progression items stay out of these locations.

## PopTracker 0.0.26

The Settings soul icon is gray for vanilla and colored for shuffled souls. Soul markers follow that setting. Fear World markers now follow room positions. True Ending appears only for that goal, and Pain Sanctuary’s TimeFlag tracks separately from its chest.

## Compatibility

Generation and simulated checks passed. Live gameplay and PopTracker display verification are pending.
