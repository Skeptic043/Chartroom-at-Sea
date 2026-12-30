# Changelog

## 0.11.0

### New
- With `Trade winds` or `Climate winds` enabled, you can now see a breakdown of how much of your route / measure line is upwind, downwind or crosswind. `Climate winds` breaks down the average wind strength in knots expected, and accounts for the passage of time based on entered speed and [TimeScale](https://github.com/NANDbrew/TimeScale) (if installed) settings (thanks Trepnick on Discord for the suggestion)
- Moved the tools to a separate toolbar that stays available when the left panel is closed, with an expand toggle and delayed hover drawer
- Added `Tool bar position` under `[Tools]` in the config, and a `Tools` toggle button in the menu bar for horizontal positions (thanks Dixit on Discord for the suggestion)
- Added a `Winds` toggle button in the menu bar to hide or show the `Climate winds` panel while keeping the layer enabled

## 0.10.5

### New
- Added the `Season calendar` setting in the config under `Chart`, allowing you to swap between [Climate](https://github.com/bryon82/SailwindClimate) and [Realistic Skies (Fluffy's Fork)](https://github.com/FluffyJesus/Realistic-Skies) calendars (thanks to Trepnick on Discord for the suggestion)

## 0.10.4

### New
- Added `Show boats` to the `Map` menu, which shows current locations for boats
- Added `Map shows purchased boats` (on by default) to choose whether `Show boats` includes boats already bought
- Port and landfall locations now automatically detect boats at an island when you arrive. Needs [Voyage Recorder](https://github.com/Skeptic043/sailwind-voyage-recorder) 0.5.6 or newer
- Navigator fixes from [Virtual Crew](https://github.com/JohnGilb/SailwindVirtualCrew) 0.4.2 update in place as your navigator continues working
- Added `Heerenjacht` and `Lemsteraak` from Lowland Craft to the boat library
- Added `Cygnet`, `Ship's Cutter` and `Swan Cutter` from [Swan](https://github.com/Regnion/Swan-class_Sloop-of-War) to the boat library
- Added [Black Box](https://github.com/JohnGilb/SailwindBlackBox) support

### Fixed
- Fixed enlarged sea charts sometimes loading without a click box, so they couldn't be picked up or opened (thanks StormCleric on Discord for the report and @JohnGilb for the diagnosis)
- Trade wind arrows now use `Line outlines` so they stay visible against the chart background

## 0.9.20

### New
- Added [Cape Mercy](https://github.com/UnpaidNPC-SD/cape-mercy) to the island library and `Map` menu, with an `Ice sheet` subtoggle (thanks Cap'n Beaver on Discord for the suggestion)
- Added [The Starling](https://github.com/Dixiecapt/The-Starling) to the boat library

### Changed
- Mod islands on the `Map` menu (`Bottleneck Isle`, `Cape Mercy`, `Huelva`, and `Tamarack`) can now be switched on without enabling `Show map` first

## 0.9.17

### New
- Added [Harun al-Rashid](https://github.com/FluffyJesus/Harun-Al-Rashid) to the boat library

## 0.9.16

### New
- `Navigator's track` draws your Virtual Crew navigator's dead reckoning as a dashed line. Needs Voyage Recorder 0.5.3 with `Navigator fixes` on
- Click a leg of `Navigator's track` to name or delete it
- Added `Line outlines` (on by default), a thin black edge on lines, arrows and marks so they stand out from the paper
- Added a `Sort` button to `Chart items` with `Oldest first`, `A to Z` and `Newest first`

### Fixed
- Fixed charts flickering in inventory slots
- Fixed `Follow live` offering to import an earlier game's recording on a new save
- Fixed `Follow live` turning itself off on a new save
- Fixed recorded times sometimes showing a minute later than in desktop Chartroom

## 0.9.11

### New
- Added a configurable modifier + `1-5` shortcut (`Shift` by default) to withdraw a chart straight into chart mode (thanks Dixit on Discord for the suggestion)
- Pressing an inventory key with an empty inventory slot while a chart is open stows the chart
- Added `Inventory open includes game charts` (off by default) to include vanilla and [Climate mod](https://github.com/bryon82/SailwindClimate) charts
- Added `Chart background` (`Aestrin`, `Al'Ankh`, `Emerald`, `Lagoon` and `Paper`) and `Parchment color` (thanks Dixit and Vivi001 on Discord for the suggestions)
- Sea charts now hook into [RadRefinements](https://github.com/bryon82/SailwindRadRefinements)' quick map key

### Changed
- Opening a chart now eases the camera smoothly into place instead of snapping
- `Follow live` loads long recordings faster
- Removed the unused opacity slider from `Panel color`

### Fixed
- Fixed the mod reporting its version as `0.9.0`

## 0.9.2

### New
- Click a `Chart items` heading to collapse its group (thank you HerpDerp on Discord for the suggestion)
- Added `Hide from list`, which moves the selected items to a `Hidden from list` group
- Added Shift-click and Ctrl-click support In `Chart items`

## 0.9.0

### New
- Search areas with the same name now automatically hide redundant areas, matching desktop Chartroom. (thank you Dixit on Discord)
- Added `Resolve to location` for search areas and rough areas.
- Naming a location the same name as a search area clears the search area mark
- Select navigator fixes to see where their readings overlap and plot your position. Use `Navigator fixes per tool` in the config to limit how many readings each instrument shows
- Recorded wind arrows change color with the seasons. You can change each season's color under `Chart` in the config and hide individual seasons in the track key
- You can edit track positions, connect gaps and save selected positions as a route
- Added options to import a track, paste positions and save a voyage to a file under `Voyage`
- Added a scroll bar for long menus

### Changed
- Recorded mission and hint searches are hidden while the map shows their destination

## 0.8.4

### Fixed
- Synced charts now send the save's island positions (vanilla or [Scrambled Seas](https://github.com/NANDbrew/scrambled-seas)) to [Sailwind Chartroom](https://github.com/Skeptic043/sailwind-chartroom) once the world finishes loading, instead of relying on a recording or imported world file (thanks Trepnick on Discord for the report)

## 0.8.0

### New
- Charts can be found in bottles among [Message in a Bottle](https://github.com/Viking-D-Mike/MessageInABottle) shipwrecks and in [Books & Paints](https://github.com/Viking-D-Mike/BooksAndPaints) castaway barrels
- Added 48 premade charts to find. You can add your own editable PNGs or Chartroom JSON exports in `BepInEx/config/ChartroomAtSea/Found`
- Added `Chance`, `Premade charts`, `Custom charts`, `Sailor charts`, `Regional surveys`, `Trade routes`, `Voyage logs` and `Unknown lands` under `Found charts` in the config

## 0.7.6

### Fixed
- Search areas, distances and dead reckoning (should) now stay correct when playing with the [TimeScale mod](https://github.com/NANDbrew/TimeScale), including charts made with older versions (thank you Dixit on Discord for the report)

## 0.7.0

### New
- The chart tools now work on most vanilla and [Climate mod](https://github.com/bryon82/SailwindClimate) charts
- Added the `Tools on game charts` setting in the config to turn the chart tools off for vanilla and Climate charts
- Charts can be opened and edited while held (thank you Dixit on Discord for the suggestion)
- Added `Chart border` to `View` to hide the border around the chart
- Added `Paper size` to `View` to make a chart up to five times larger
- Route legs show the compass direction beside the bearing (thank you Dixit on Discord for the suggestion)
- Search areas named after an island show an island outline
- New locations, notes, encounters, areas and winds have their name box highlighted upon creation for quick text entry
- Added `Encounter color` to the config, and encounter icons are brown by default
- Added the [Swan](https://github.com/Regnion/Swan-class_Sloop-of-War) to the boat markers
- Added an `Oil` artwork style

### Changed
- The buttons that show and hide the side panels were changed
- Open charts are wider so the side panels sit beside the map instead of over it
- Panels, popouts and hints on the chart now all are closer to the color of the chart's paper
- Routes are now colored dark gray by default, adjustable in the config
- Wind arrows are now colored teal by default, adjustable in the config
- An encounter's type has its own row to allow reading the tags
- Chart items move as soon as you drag them instead of after a 0.1s delay
- Labels give way to icons and marks instead of covering them

### Fixed
- The `Thickness` slider for drawings is no longer invisible
- Writing in the route panel no longer shows through an open note or encounter
- Mission search areas, distances and measurements now automatically follow the game clock when the [TimeScale](https://github.com/NANDbrew/TimeScale) mod changes it (thank you Dixit on Discord for the report)

## 0.5.7

### New
- Added the `?` menu in the top-right bar with an interactive `Tutorial` and a `Controls` quick-reference card, plus a one-time first-run welcome prompt (`Tutorial seen` in config)
- Added `Trade winds`, `Border Expander winds`, and `Climate winds` to the `Map` menu, along with the `Climate winds` seasonal day slider, and strength key
- Added a visual [guide](https://github.com/Skeptic043/Chartroom-at-Sea/blob/main/GUIDE.md) covering locations, measuring, routing, search areas, and dead reckoning

### Fixed
- Raised the `Rough area`, `Search area`, and dead reckoning uncertainty distance caps to `252,000 nm` so large areas no longer snap back to `500 nm`

## 0.5.5

### New
- Added PNG import and export for charts and drawings to `File`, and editable PNGs open in both Chartroom and Chartroom at Sea
- Added `Group drawings` and `Ungroup drawing` to `Edit` so you can move and export groups of strokes together
- Drawing exports include only the selected strokes on a transparent background
- Importing a chart replaces the contents of the currently open parchment

## 0.5.3

### New
- Added the `Show prompt when locked` setting in the config to hide the prompt on charts locked with a hammer

### Changed
- Charts locked with a hammer can now be opened with the `Chart key`

## 0.5.2

### New
- Added the `Enable voyage menu` setting in the config to show or hide the `Voyage` menu (thanks Vivi001 on Discord for the suggestion)
- Added `Text and ink color`, `Grid color`, `Panel color`, `Route color`, `Wind color`, and `Boat color` settings under `Chart` in the config
- Added clipboard copy, cut, paste, and select-all (`Ctrl+C`, `Ctrl+X`, `Ctrl+V`, `Ctrl+A`) for notes and text fields on the chart

## 0.4.8

### New
- Sea charts are now also sold in 4 additional locations (thanks HerpDerp on Discord for the suggestion)

## 0.4.6

### New
- Live sync with desktop [Sailwind Chartroom](https://github.com/Skeptic043/sailwind-chartroom) via the `Sync` menu on each chart
- `Sync with desktop Chartroom` and `Desktop Chartroom port` settings under `Sync` in the config
- `Hide coordinates`, `Hide time readouts`, and `Hide distances` settings under `Chart` in the config (thanks Vivi001 on Discord for the suggestion)
- Confirmation prompt (`Import previous`, `Start from now`, or `Cancel`) when turning on `Follow live (Voyage Recorder)`
- Added a drag slider for `Thickness` in `Draw` and stylus pressure rendering for strokes synced from [Sailwind Chartroom](https://github.com/Skeptic043/sailwind-chartroom)

### Changed
- Clicking another top-bar menu while a menu is open now switches menus in one click instead of requiring a second click
- `Draw` brush thickness now always matches the current zoom level
- Renamed `Coordinate grid` in `View` to `Grid lines`

## 0.3.6

### New
- `Draw` tool with 16 different brushes
- `Add Art` tool to place PNG, JPEG, GIF, BMP, and WebP (WebP on Windows only) artwork from configured `Picture folders`, with `Original`, `Parchment`, and `Ink` styles
- `Voyage` menu for use with [Voyage Recorder](https://github.com/Skeptic043/sailwind-voyage-recorder)
- Several configurable color options under `Chart` in the config

### Changed
- Adjusted the Fort Aestrin shop chart placement
- Moved the `Compass points` adjustment for search area to the config
- Capital city names now take label priority over nearby islands
- Each parchment stores the last 10 edits made to allow you to undo changes

## 0.2.5

### Initial Release
- Added Chartroom at Sea charts, sold in Fort Aestrin, Dragon Cliffs and Gold Rock City
