# Building Chartroom at Sea

## Requirements

- Windows with PowerShell 7 and the .NET 10 SDK (the tests target .NET 10).
- A local Sailwind installation with BepInEx 5.
- Node.js and a checkout of [sailwind-chartroom](https://github.com/Skeptic043/sailwind-chartroom), only to regenerate the island library.

Game and loader assemblies are build references only. They are not included in this repository or its packages.

Two MSBuild properties point at those folders:

- `SailwindManaged` is the game's `Sailwind_Data\Managed` folder. Default: `C:\Steam Games\steamapps\common\Sailwind\Sailwind_Data\Managed`
- `BepInExCore` is the `BepInEx\core` folder. Default: `%LOCALAPPDATA%\SailwindModSynchronizer\packs\default\instance\BepInEx\core`

## Build

From the repository folder:

```powershell
dotnet build src -c Release -p:SailwindManaged='C:\Games\Sailwind\Sailwind_Data\Managed' -p:BepInExCore='C:\Games\Sailwind\BepInEx\core'
```

Use the paths for your own installation or mod profile. The output is `src/bin/Release/netstandard2.0/ChartroomAtSea.dll`.

## Test

```powershell
dotnet run --project tests -c Release
```

The checks cover saving and reloading charts, rolling back to an older save, the chart's pan and zoom, the side panel's layout and buttons, and filling every island outline. Any failure makes the command fail.

## Drawing and artwork

The project embeds the six `assets/brushes/deevad-*.png` tips in the plugin DLL. Keep the filenames intact. No separate brush folder is needed at installation. `src/Brush.cs` defines the brush IDs used in chart files. A stroke with a single coordinate pair is a dot.

The offline tests cover brush selection, hit testing and saved chart data. Check the texture atlas, colour, transparency and stroke previews in Sailwind.

## Island library

`src/IslandCatalog.generated.cs` is generated from desktop Chartroom's island library, so both apps offer the same islands. After Chartroom's islands change, regenerate it from a sibling `sailwind-chartroom` checkout (or pass its path):

```powershell
node tools/generate-island-catalog.mjs ../SailwindChartroom
```

## Package

```powershell
pwsh -File ./Package.ps1 -SailwindManaged 'C:\Games\Sailwind\Sailwind_Data\Managed' -BepInExCore 'C:\Games\Sailwind\BepInEx\core'
```

This builds the mod and writes `artifacts/release/ChartroomAtSea-<version>.zip` with `BepInEx/plugins/ChartroomAtSea/`, `manifest.json`, `icon.png`, `README.md`, `CHANGELOG.md`, `LICENSE` and `THIRD-PARTY-NOTICES.md`.

Run `./tools/Render-Icon.ps1` to regenerate the 256×256 icon.
