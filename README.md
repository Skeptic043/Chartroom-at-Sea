![Chartroom at Sea icon](https://raw.githubusercontent.com/Skeptic043/Chartroom-at-Sea/main/icon.png)

# Chartroom at Sea

Chartroom at Sea adds a fully functioning chart in Sailwind. It also optionally integrates with desktop [Sailwind Chartroom](https://github.com/Skeptic043/sailwind-chartroom) and [Voyage Recorder](https://github.com/Skeptic043/sailwind-voyage-recorder), though neither is required.

![A sea chart in use](https://raw.githubusercontent.com/Skeptic043/Chartroom-at-Sea/main/assets/chart.webp)

## Install

### Mod managers

Install Chartroom at Sea through [Sailwind Mod Synchronizer](https://github.com/foxyv/SailwindModSynchronizer/releases/latest), r2modman or Thunderstore Mod Manager, then launch Sailwind through your manager. Dependencies are installed automatically.

### Manual installation

1. Install [BepInEx 5](https://github.com/BepInEx/BepInEx/releases) in your Sailwind game folder, following its installation instructions.
2. Download and extract the [Chartroom at Sea ZIP](https://github.com/Skeptic043/Chartroom-at-Sea/releases/latest). Copy its `BepInEx/plugins/ChartroomAtSea` folder into `BepInEx/plugins` in your Sailwind folder.
3. Launch Sailwind normally.

## How it works

The charts are sold at the navigation vendors in the 3 capital cities as well as 4 other locations.

![A sea chart for sale at the Gold Rock City navigation vendor](https://raw.githubusercontent.com/Skeptic043/Chartroom-at-Sea/main/assets/shop-gold-rock-city.jpg)

![A sea chart for sale at the Fort Aestrin navigation vendor](https://raw.githubusercontent.com/Skeptic043/Chartroom-at-Sea/main/assets/shop-fort-aestrin.jpg)

![A sea chart for sale at the Dragon Cliffs navigation vendor](https://raw.githubusercontent.com/Skeptic043/Chartroom-at-Sea/main/assets/shop-dragon-cliffs.jpg)

Press `E` to open an unrolled chart, either in your hands or while looking at it on a surface. The chart is laid out with chart tools and the selected item's details on the left, chart items on the right, and other menus along the top (including `?` for the built-in `Tutorial` and `Controls` reference). See the [visual guide](https://github.com/Skeptic043/Chartroom-at-Sea/blob/main/GUIDE.md) for a quick walkthrough. Double-click can be used to add a location, and various tools can be rebound to RMB in the config. Holding `Shift` and dragging allows you to select several items at once. Multiple items stacked on top of each other can be selected by clicking the same spot to cycle through them. Each chart saves independently, allowing multiple charts to be kept per save. 

To connect with [Voyage Recorder](https://github.com/Skeptic043/sailwind-voyage-recorder), open the `Voyage` menu and turn on `Follow live (Voyage Recorder)`. 

[Desktop Chartroom](https://github.com/Skeptic043/sailwind-chartroom) can be synced with in order to edit your charts from the Chartroom desktop app or from paired devices. In game, open the chart's `Sync` menu and turn on `Sync with desktop app`, then connect to the chart in desktop Chartroom through its `Game Link` menu. 

## Sharing charts and drawings

The `File` menu saves and looks for PNGs in these folders under your active BepInEx profile.

- Charts go in `BepInEx/config/ChartroomAtSea/Charts`
- Drawings go in `BepInEx/config/ChartroomAtSea/Drawings`

Put a shared PNG directly in the matching folder and choose `Import chart` or `Import drawing`. Use `Refresh` if the list is already open. Importing a chart replaces the contents of the open chart and stops live following. You can undo the import.

Select the strokes you want to share and choose `File` > `Export drawing`. The PNG contains only those strokes on a transparent background. Use `Edit` > `Group drawings` to move them together and `Ungroup drawing` to edit individual strokes again.

Editable PNGs open in both Chartroom at Sea and desktop Chartroom. Send the original file, as some sites remove the editable data. A full editable chart includes hidden items, notes and voyage data. Choose `Image only` to share just the visible layers.

## Found charts

With [Message in a Bottle](https://github.com/Viking-D-Mike/MessageInABottle) installed, a shipwreck may carry a chart in a bottle, and with [Books & Paints](https://github.com/Viking-D-Mike/BooksAndPaints) installed, a castaway barrel may hold a sea chart beside its book. Chartroom at Sea ships with 48 premade charts across five types. To add your own or charts other players share, put editable chart PNGs or desktop Chartroom JSON exports in `BepInEx/config/ChartroomAtSea/Found`.

## Configuration

Settings are in `BepInEx/config/com.skeptic043.sailwind.chartroomatsea.cfg` after the first launch, or in game with [BepInEx Configuration Manager](https://github.com/BepInEx/BepInEx.ConfigurationManager).

| Setting | Default | Options |
| --- | --- | --- |
| `Chart key` | `E` | Opens and closes the chart, whether it is in your hands or lying unrolled (`Shift + 1-5` pulls an inventory chart straight into chart mode, and `1-5` closes and stows a held open chart in an empty slot outside text fields) |
| `Inventory open modifier` | `Shift` | Under `Controls`, modifier key held with `1-5` to open an inventory chart straight into chart mode: `Shift`, `Ctrl` or `Alt` (matches left or right key) |
| `Inventory open includes game charts` | Off | Under `Controls`, lets the inventory open modifier + `1-5` also open vanilla game charts and [Climate mod](https://github.com/bryon82/SailwindClimate) wind charts |
| `Right click tool` | `Measure` | The chart tool right click uses: `Measure`, `Add location`, `Select & pan`, `Add note`, `Encounter`, `Plot route`, `Rough area`, `Search area` or `Add wind` |
| `Show prompt when locked` | On | Shows the prompt and highlight on a chart locked with a hammer |
| `Compass points` | `16` | Under `Tools`, choose 8, 16 or 32 directions for `Search area` to snap to |
| `Navigator fixes per tool` | `0` | Under `Tools`, show the latest 1 to 50 fixes from each instrument. Zero shows all fixes |
| `Sort chart items` | `Oldest first` | Under `Tools`, the order within each group of `Chart items`: `Oldest first`, `A to Z` or `Newest first` |
| `Favourite brushes` | Empty | Under `Tools`, stores the brushes you pin in `Draw` |
| `Picture folders` | Empty | Under `Artwork`, folders to choose pictures from separated by `\|` (subfolders included; PNG, JPEG, GIF, BMP everywhere; WebP on Windows only) |
| `Line outlines` | On | Gives lines, arrows and marks a thin black edge so they stand out from the paper |
| `Tools on game charts` | On | Lets the chart key open vanilla game charts for custom charting |
| `Enable map menu` | Off | Adds the `Map` menu, which reveals auto-detected vanilla, [Scrambled Seas](https://github.com/NANDbrew/scrambled-seas), and [Terra Incognita](https://github.com/FluffyJesus/Terra_Incognita) islands, plus `Show boats` (including [Ship Shuffle](https://github.com/Skeptic043/ship-shuffle) placements), `Trade winds`, `Border Expander winds`, and `Climate winds` |
| `Map shows purchased boats` | On | Includes boats already bought when `Show boats` is on in the `Map` menu |
| `Enable voyage menu` | On | Shows or hides the `Voyage` menu on the chart |
| `Season calendar` | Climate | Choose `Climate` (day 0 is Winter 1) or `Realistic Skies` (day 0 is Autumn 1) for the Climate winds panel and recorded wind colours and filters. The panel keeps Climate dates for 365-day years |
| `Climate winds colourblind` | Off | Draws `Climate winds` in ink opacity and thickness instead of the blue-to-red colour ramp |
| `Tutorial seen` | Off | Set once the first-run tutorial prompt has been seen or dismissed (turn off to show it again) |
| `Highlight color` | Dark red | The colour of selected items on the chart |
| `Text and ink color` | Dark ink | Color of chart text and general ink |
| `Grid color` | Dark slate | Color of latitude and longitude grid lines |
| `Panel color` | Warm parchment | Tints the panels, popout menus and overlays |
| `Chart background` | `Paper` | Background texture for sea charts: `Aestrin`, `Al'Ankh`, `Emerald`, `Lagoon` or `Paper` (reuses Sailwind's own map washes locally) |
| `Parchment color` | White | Tints the sea chart paper, ocean background and open-chart panel fills (darken to reduce glare) |
| `Route line color` | Dark gray | Color of plotted and saved routes |
| `Wind arrow color` | Teal | Color of placed wind arrows |
| `Encounter color` | Dark brown | Color of encounter icons |
| `Boat color` | Dark ink | Color of boat markers |
| `Track day color` | Deep navy | The colour of Voyage Recorder track lines, day dots and latest position |
| `Track night color` | Slate blue | The colour of Voyage Recorder night position rings |
| `Track wind color` | Forest green | Wind arrows without a recorded game time |
| `Winter track wind color` | Blue | Recorded wind arrows in midwinter |
| `Spring track wind color` | Green | Recorded wind arrows in mid-spring |
| `Summer track wind color` | Ochre | Recorded wind arrows in midsummer |
| `Autumn track wind color` | Orange | Recorded wind arrows in mid-autumn |
| `Navigator fix color` | Purple | The colour of Voyage Recorder navigator fixes and the navigator's track |
| `Hide coordinates` | Off | Hides latitude and longitude coordinates on the grid and in inspectors |
| `Hide time readouts` | Off | Hides estimated passage time readouts on measure lines, kept lines, and routes |
| `Hide distances` | Off | Hides distance readouts (`nm`) on measure lines, kept lines, and routes while leaving bearings visible |
| `Chance` | `50` | Under `Found charts`, the percent chance that a shipwreck or castaway barrel brings a chart |
| `Premade charts` | On | Under `Found charts`, lets the charts that come with Chartroom at Sea be found |
| `Custom charts` | On | Under `Found charts`, lets the charts in the `Found` folder be found |
| `Sailor charts` | On | Under `Found charts`, includes premade sailor's charts with routes, finds and searches |
| `Regional surveys` | On | Under `Found charts`, includes premade surveys with anchorages, winds and distances |
| `Trade routes` | On | Under `Found charts`, includes premade merchant routes with bearings and dead reckoning |
| `Voyage logs` | On | Under `Found charts`, includes premade voyage logs with tracks and notes |
| `Unknown lands` | On | Under `Found charts`, includes premade charts of lands not in Sailwind (drawn coastlines only) |
| `Sync with desktop Chartroom` | On | Under `Sync`, allows opted-in charts to connect live to desktop Chartroom on `127.0.0.1` |
| `Desktop Chartroom port` | `47821` | Under `Sync`, local port used to connect to desktop Chartroom |

## Companion tools

![Sailwind Chartroom ecosystem](https://raw.githubusercontent.com/Skeptic043/Chartroom-at-Sea/main/assets/ecosystem.png)

[Voyage Recorder](https://github.com/Skeptic043/sailwind-voyage-recorder) · [Sailwind Chartroom](https://github.com/Skeptic043/sailwind-chartroom) · [Chartroom Voyages](https://skeptic043.github.io/sailwind-chartroom-voyages/)

## Compatibility

No known incompatibilities.

> [!WARNING]
> In order to remove Chartroom at Sea from an existing save, install [Save Cleaner](https://github.com/NANDbrew/SaveCleaner) or [Keevi Fixes](https://github.com/KeeviDev/SailwindKeeviFixes) and load your game once Chartroom at Sea has been uninstalled.

## Credits

- Island outlines and large amounts of inspiration come from the [Sailwind Web Map](https://github.com/MoffKalast/Sailwind-Map) by MoffKalast and Sycosys/Fizzygig, used under the MIT License. See [THIRD-PARTY-NOTICES.md](https://github.com/Skeptic043/Chartroom-at-Sea/blob/main/THIRD-PARTY-NOTICES.md).
- FluffyJesus provided the 42 island maps from [Terra Incognita](https://github.com/FluffyJesus/Terra_Incognita) for Chartroom's placeable outlines.
- The Bottleneck Isle outline is traced from [Better Ports](https://github.com/winterspices/BetterPorts) by winterspices.
- The Cape Mercy outline is traced from [Cape Mercy](https://github.com/UnpaidNPC-SD/cape-mercy) by UnpaidNPC-SD, used under the MIT License. See [THIRD-PARTY-NOTICES.md](https://github.com/Skeptic043/Chartroom-at-Sea/blob/main/THIRD-PARTY-NOTICES.md).
- The Huelva outline is traced from [Age of Exploration](https://thunderstore.io/c/sailwind/p/WinterSpicesEnterprises/AgeOfExploration/) by winterspices.
- Boat markers include boats from [Age of Exploration](https://thunderstore.io/c/sailwind/p/WinterSpicesEnterprises/AgeOfExploration/) and [HMS Leopard](https://github.com/winterspices/HMSLeopard) by winterspices, [Dinghies](https://thunderstore.io/c/sailwind/p/Pr0SkyNesis/Dinghies/) and [Paraw](https://github.com/alesparise/FFLParaw-Sailwind-Mod) by Pr0SkyNesis/alesparise, [Old Chronian](https://github.com/Aquilarts/OldChronian) by Aquilartz, Happy Bay Boat by jazzpirat, [San Juan](https://github.com/FluffyJesus/San_Juan) and [Harun al-Rashid](https://github.com/FluffyJesus/Harun-Al-Rashid) by FluffyJesus, Shattered Seas by [TheOriginOfAllEvil](https://github.com/TheOriginOfAllEvil), and [Swan](https://github.com/Regnion/Swan-class_Sloop-of-War) by Regnion, and [The Starling](https://github.com/Dixiecapt/The-Starling) by Dixiecapt.

## AI Use

AI was used to write all of the code in this project. The original concept, design direction, testing, debugging, and release decisions are my own. If you prefer not to use mods developed with AI assistance, I understand and respect that choice.

## Links

[Report an issue](https://github.com/Skeptic043/Chartroom-at-Sea/issues) · [Source code](https://github.com/Skeptic043/Chartroom-at-Sea) · [Release notes](https://github.com/Skeptic043/Chartroom-at-Sea/blob/main/CHANGELOG.md) · [Build instructions](https://github.com/Skeptic043/Chartroom-at-Sea/blob/main/BUILDING.md) · [License](https://github.com/Skeptic043/Chartroom-at-Sea/blob/main/LICENSE) · [Support on Ko-fi](https://ko-fi.com/skeptic043) · skeptic043
