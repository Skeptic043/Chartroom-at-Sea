# Changelog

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
