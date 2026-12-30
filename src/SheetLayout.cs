using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ChartroomAtSea
{
    internal enum Ink { Wash, Shade, Line, Grid, GridFine, Text, Muted, Accent, Land, LandEdge, Town, Rock, Ice, IceEdge, Halo, Paper, LabelHalo, NoteRed, NoteBlue, NoteGreen, Disabled, Sheet, ChartPaper, ToolGold, ToolPurple, ToolGrey, Dim }

    /// <summary>Something drawn on the sheet: a filled box, a frame, a line of text, a button, a text box or a check box.</summary>
    internal sealed class SheetElement
    {
        public enum Kinds { Fill, Frame, Text, Button, Field, Check, Boat, Preview, Swatch, ClimateRamp }
        public Kinds Kind;
        public ArtAsset Preview;
        public ChartArt Sample;
        public Brush SampleBrush;
        public SheetRect Rect;
        public string Text;
        public float Size, Fraction;
        public Ink Ink;
        /// <summary>Text centred in its box, or (Right) set against the box's right edge; otherwise from the top left.</summary>
        public bool Center, Right;
        /// <summary>Buttons: shown pressed in (the current tool, an open menu). Checks: ticked. Fields: being typed in.</summary>
        public bool On;
        /// <summary>A button drawn as a plain row, without a frame: menu entries and list rows.</summary>
        public bool Frameless;
        /// <summary>Fields: wraps onto several lines.</summary>
        public bool Multiline;
        /// <summary>A text box whose whole text is selected: the first key typed replaces it.</summary>
        public bool AllSelected;
        /// <summary>Fields: grey text shown while empty.</summary>
        public string Placeholder;
        /// <summary>Drawn above the panels: menus, popouts and the libraries.</summary>
        public bool Overlay;
        /// <summary>Overlays: which one it belongs to, counted in drawing order, so a later overlay covers an
        /// earlier one's text as well as its fill.</summary>
        public int Tier;
        /// <summary>Visual-only overlay element (such as a tutorial dim backdrop) that lets clicks pass through.</summary>
        public bool PassThrough;
        /// <summary>What clicking it does. Fields: "field:name". Null for a button that does nothing right now.</summary>
        public string Action;
        public int WindSeason = -1;
    }

    /// <summary>What the open chart is doing that is not part of the chart itself.</summary>
    internal sealed class ChartUiState
    {
        public string Tool = "select";
        public readonly ChartArt Pen = new ChartArt { Style = "fountain", Color = "#337bc7", BaseZoom = 0 };
        public ChartArt Draft, Pending;
        public bool Eraser, HighQuality;
        public double EraserRadius = 5;
        public string BrushGroup = "Ink";
        public readonly List<string> Favourites = new List<string>();
        public string[] ArtFiles = Array.Empty<string>();
        public int ArtIndex;
        public string ArtMessage = "";
        public ArtAsset ArtPrev, ArtNext;
        /// <summary>Action of a button recently clicked, for brief visual press feedback.</summary>
        public string FlashAction;
        /// <summary>Current pointer position in sheet pixels while over the map, for cursor previews.</summary>
        public float? HoverX, HoverY;
        /// <summary>Tool id currently hovered on the vertical tool rail, for its tooltip.</summary>
        public string HoverTool;
        /// <summary>Whether the vertical tool rail is pinned open to show tool labels.</summary>
        public bool ToolsExpanded;
        /// <summary>Whether hovering over the collapsed tool rail has opened the label drawer.</summary>
        public bool RailHoverExpanded;
        /// <summary>Whether the horizontal (Top or Bottom) tool bar is hidden.</summary>
        public bool ToolbarHidden;
        /// <summary>Whether the Climate winds floating panel is hidden while the layer stays on.</summary>
        public bool ClimatePanelHidden;
        private string openMenu;
        public string OpenMenu
        {
            get => openMenu;
            set
            {
                if (openMenu != value) MenuScroll = 0;
                openMenu = value;
            }
        }
        public int MenuRowLimit = int.MaxValue, MenuScroll;
        public SheetRect MenuBounds, CompareBounds;

        public bool ScrollOverlay(double x, double y, int rows)
        {
            if (OpenMenu != null && MenuBounds.Contains(x, y)) MenuScroll += rows;
            else if (FileMode != null) FileScroll += rows;
            else if (CompareOpen && CompareBounds.Contains(x, y)) CompareScroll += rows;
            else return false;
            return true;
        }

        public string FocusedField, FieldText = "";
        /// <summary>The focused box's text is all selected, as for a location just placed.</summary>
        public bool FieldAllSelected;
        public bool LibraryOpen, LibrarySecrets;
        public string LibrarySearch = "", LibraryRegion;
        public int LibraryScroll;
        public string ItemsSearch = "", ItemsFilter = "all", ItemsSort = SheetLayout.SortOldest;
        /// <summary>The groups folded up in the chart items list: item kinds, or "hidden".</summary>
        public HashSet<string> CollapsedGroups = new HashSet<string>();
        public bool BoatsOpen;
        public string BoatSearch = "", BoatProvider;
        public int BoatScroll;
        public int ItemsScroll;
        /// <summary>The row a Shift-click in the chart items list extends from.</summary>
        public string ItemsAnchor;
        public bool MapMenu;
        public bool VoyageMenu = true;
        /// <summary>The drop-down list open under one of the panel's choice buttons, by name.</summary>
        public string OpenDropdown;
        /// <summary>How far the inspector is scrolled, in sheet pixels, and which item it was scrolled for.</summary>
        public float InspectorScroll;
        public string InspectorFor;
        /// <summary>Shift-drag selection box on the map, in sheet pixels, while dragging.</summary>
        public SheetRect? Marquee;
        /// <summary>A measurement being drawn: its first end, and where the pointer is now.</summary>
        public bool Measuring;
        public double MeasureLon, MeasureLat, MeasureEndLon, MeasureEndLat;
        /// <summary>Search areas are drawn on an 8, 16 or 32-point compass.</summary>
        /// <summary>A rough area, search or wind being dragged out, drawn as a preview.</summary>
        public ChartFeature AreaDraft;
        public ChartSearch SearchDraft;
        public bool SearchDraftSnapped;
        public ChartWind WindDraft;
        /// <summary>The saved route that Plot route adds waypoints to; null for the active route.</summary>
        public string ExtendingRoute;
        /// <summary>The note or encounter whose popout is open.</summary>
        public string OpenNote;
        // The Dead reckoning panel.
        public string DrCourse = "", DrSpeed = "", DrHours = "", DrPercent = "", DrDay = "", DrTime = "", DrMessage;
        /// <summary>A starting point clicked on the chart, or chosen from a DR position; null starts from the latest.</summary>
        public DrStart DrPicked;
        // Voyage Recorder and comparison overlays.
        public bool CompareOpen;
        public string FileMode, FileName, FileStatus;
        public VoyageReadResult ImportPreview;
        public string PasteText, ExportFirst, ExportLast, ExportRange;
        public string[] Files = Array.Empty<string>();
        public int FileScroll;
        public bool Editable = true;
        public ArtAsset FilePreview;
        public byte[] FilePixels;
        public ChartData FileContent, Placement;
        public double PlacementScale = 1;
        public bool FollowConfirmOpen;
        public string[] VoyageFiles = Array.Empty<string>();
        public int CompareScroll;
        public string CompareMessage = "";
        public bool CompareAlign;
        public double CompareElapsed;
        public bool MarkingTrack;
        public bool PlottingFixes;
        public string RouteTolerance = "1";
        public string Resolving;
        // Desktop Chartroom live sync state for this parchment.
        public bool DesktopSynced;
        /// <summary>A game chart's own print: it stays in the game, so it has no Sync menu.</summary>
        public bool PrintedChart;
        /// <summary>The parchment's paper size, one of ChartStore.Sizes; 0 for a chart whose paper is the game's.</summary>
        public float PaperSize;
        public string DesktopSyncStatus = "Not connected";
        // Climate winds key/slider and guided tutorial overlays.
        public bool ClimateColourblind;
        public bool TutorialWelcome;
        public int TutorialStep = -1;
        public bool ControlsOpen;
    }

    internal sealed class DrStart
    {
        public double Lat, Lon, SigmaNm;
        public double? T;
        public string Label;
    }

    /// <summary>
    /// Desktop Chartroom's layout on the parchment: a row of menus along the top, the Tools panel on the left with
    /// the selected item's inspector under the tools, the chart in the middle and the Chart items list on the right.
    /// The sheet is the same at every screen size: the camera frames the paper, not the screen.
    /// </summary>
    internal static class SheetLayout
    {
        public static bool HideCoordinates;
        public static string InventoryOpenModifier = "Shift";
        public static bool HideTimeReadouts;
        public static bool HideDistances;
        public const string ToolbarLeft = "Left", ToolbarTop = "Top", ToolbarBottom = "Bottom";
        public static readonly string[] ToolbarPositions = { ToolbarLeft, ToolbarTop, ToolbarBottom };
        public static string ToolbarPosition = ToolbarLeft;
        public static bool ToolbarHorizontal => ToolbarPosition == ToolbarTop || ToolbarPosition == ToolbarBottom;
        public static bool HorizontalToolbarHidden;

        public const int NormalWidth = 1536, Height = 1326;

        /// <summary>
        /// The sheet's width: NormalWidth over the paper, and OpenWidth while a chart is open, so the panels sit
        /// beside the map instead of over it.
        /// </summary>
        public static int Width = NormalWidth;

        /// <summary>An open sheet, whose map with both panels out is as wide as it is tall: a game chart's square
        /// print fits it snugly.</summary>
        public static int OpenWidth => (int)Math.Ceiling(Margin + RailWidth + Gap + LeftWidth + Gap + (Bar.Y - Gap - Margin) + Gap + RightWidth + Margin);
        public const float Margin = 44, BarHeight = 58, Gap = 16, RailWidth = 94, RailBarHeight = 94, ExpandedRailWidth = 240, LeftWidth = 420, RightWidth = 360;
        public const float TitleText = 40, TextSize = 34, SmallText = 30, MapLabel = 34, GridLabel = 28, HintText = 27, ToolText = 27;
        public const float Row = 52, ButtonHeight = 56, ToolHeight = 50, RailToggleHeight = 40, RailButton = 78, RailGap = 8;
        private const float CharWidth = 0.46f; // average glyph width as a share of the text size

        public static SheetRect Bar => new SheetRect(Margin, Height - Margin - BarHeight, Width - 2 * Margin, BarHeight);
        private static float BodyTop => Bar.Y - Gap;
        private static float MapTop => ToolbarPosition == ToolbarTop && !HorizontalToolbarHidden ? Bar.Y - Gap - RailBarHeight - Gap : Bar.Y - Gap;
        private static float MapBottom => ToolbarPosition == ToolbarBottom && !HorizontalToolbarHidden ? Margin + RailBarHeight + Gap : Margin;

        public static SheetRect Rail
        {
            get
            {
                if (ToolbarHorizontal)
                {
                    float barW = Tools.Length * RailButton + (Tools.Length - 1) * RailGap + 16;
                    float rx = Margin + LeftWidth + Gap;
                    rx = Math.Max(Margin, Math.Min(rx, Width - Margin - barW));
                    float ry = ToolbarPosition == ToolbarTop ? Bar.Y - Gap - RailBarHeight : Margin;
                    return new SheetRect(rx, ry, barW, RailBarHeight);
                }
                return new SheetRect(Margin, Margin, RailWidth, BodyTop - Margin);
            }
        }
        public static SheetRect RailFor(ChartUiState ui) =>
            ToolbarHorizontal ? Rail : new SheetRect(Margin, Margin, ui != null && ui.ToolsExpanded ? ExpandedRailWidth : RailWidth, BodyTop - Margin);
        public static SheetRect Left => new SheetRect(ToolbarHorizontal ? Margin : Rail.Right + Gap, Margin, LeftWidth, BodyTop - Margin);
        public static SheetRect LeftFor(ChartUiState ui) => new SheetRect(ToolbarHorizontal ? Margin : RailFor(ui).Right + Gap, Margin, LeftWidth, BodyTop - Margin);
        public static SheetRect Right => new SheetRect(Width - Margin - RightWidth, Margin, RightWidth, BodyTop - Margin);

        /// <summary>The map on a closed chart, with no panels or menus: the whole sheet inside its margin.</summary>
        public static SheetRect Closed => new SheetRect(Margin, Margin, Width - 2 * Margin, Height - 2 * Margin);

        /// <summary>
        /// A closed sheet's width. A game chart's closed sheet is square and covers its whole print, so whatever
        /// the open chart let the player put on the print still shows on the paper.
        /// </summary>
        public static int ClosedWidth(ChartData chart) => chart.Print != null ? Height : NormalWidth;

        /// <summary>The map on a closed chart: inside the margin on a sea chart, the whole print on a game chart.</summary>
        public static SheetRect ClosedMap(ChartData chart) => chart.Print != null ? new SheetRect(0, 0, Width, Height) : Closed;

        public static SheetRect Map(ChartData chart)
        {
            // The map keeps its place between the panels; closing them clears the space beside it, without
            // stretching the map off the paper.
            float left = Left.Right + Gap, right = Right.X - Gap;
            return new SheetRect(left, MapBottom, right - left, MapTop - MapBottom);
        }

        /// <summary>Desktop's chart tools, in its order.</summary>
        public static readonly string[] Tools = { "select", "location", "measure", "dr", "area", "route", "search", "encounter", "note", "wind", "draw", "art" };

        public static string ToolLabel(string tool)
        {
            switch (tool)
            {
                case "location": return "Add location";
                case "draw": return "Draw";
                case "art": return "Add Art";
                case "note": return "Add note";
                case "encounter": return "Encounter";
                case "route": return "Plot route";
                case "measure": return "Measure";
                case "dr": return "Add DR";
                case "area": return "Rough area";
                case "search": return "Search area";
                case "wind": return "Add wind";
                default: return "Select & pan";
            }
        }

        /// <summary>Desktop's tool hints, worded for the parchment.</summary>
        public static string ToolHint(string tool)
        {
            switch (tool)
            {
                case "location": return "Click anywhere to add a location. Double-click also works from Select & pan.";
                case "encounter": return "Click where you saw it, then choose what it was.";
                case "draw": return "Drag to draw. Select to edit a stroke.";
                case "art": return "Choose a picture and click the chart.";
                case "note": return "Click to add a note to the chart.";
                case "route": return "Click to add route waypoints. Press Escape when finished.";
                case "measure": return "Drag from one point to another, or click each end. Keep it as a chart line to measure another.";
                case "area": return "Press where the area is centred and drag out its radius. Drag the edge of an area to resize it.";
                case "search": return "Press on the port or position that gave the direction, drag toward the destination and let go at the distance. Snaps to compass points.";
                case "wind": return "Press where the regional wind belongs, then drag in the direction it is blowing toward.";
                case "dr": return "Click the chart to choose a starting position. Otherwise, dead reckoning starts from your latest position.";
                default: return "Drag the chart to pan. Shift-click or Shift-drag to select several chart items.";
            }
        }

        /// <summary>Everything drawn around and over the map while the chart is open, in drawing order.</summary>
        public static List<SheetElement> Build(ChartData chart, ChartUiState ui)
        {
            HorizontalToolbarHidden = ToolbarHorizontal && ui != null && ui.ToolbarHidden;
            var list = new List<SheetElement>();
            MenuBar(list, chart, ui);
            if (!HorizontalToolbarHidden) ToolRail(list, ui);
            if (chart.LeftOpen) ToolsPanel(list, chart, ui);
            if (chart.RightOpen) ItemsPanel(list, chart, ui);
            int tier = 0;
            // Each overlay lies on its own above the ones before it.
            void Stack(Action build)
            {
                int start = list.Count;
                build();
                bool added = false;
                for (int i = start; i < list.Count; i++)
                    if (list[i].Overlay) { list[i].Tier = tier; added = true; }
                if (added) tier++;
            }
            Stack(() => RouteSummary(list, chart, ui));
            Stack(() => ClimateWindsOverlay(list, chart, ui));
            Stack(() => TrackKeyOverlay(list, chart, ui));
            Stack(() => HotkeysOverlay(list, chart, ui));
            Stack(() => NotePopout(list, chart, ui));
            if (ui.LibraryOpen) Stack(() => IslandLibrary(list, chart, ui));
            if (ui.BoatsOpen) Stack(() => BoatLibrary(list, chart, ui));
            if (ui.FileMode != null) Stack(() => FileOverlay(list, ui));
            if (ui.CompareOpen) Stack(() => CompareOverlay(list, chart, ui));
            if (ui.FollowConfirmOpen) Stack(() => FollowConfirmOverlay(list, chart));
            if (ui.ControlsOpen) Stack(() => ControlsOverlay(list, chart));
            if (ui.OpenMenu != null) Stack(() => MenuPopout(list, chart, ui));
            if (ui.OpenDropdown != null) Stack(() => DropdownPopout(list, chart, ui));
            bool noModal = ui.OpenMenu == null && ui.OpenDropdown == null && !ui.LibraryOpen && !ui.BoatsOpen && ui.FileMode == null && !ui.CompareOpen && !ui.FollowConfirmOpen && !ui.ControlsOpen && !ui.TutorialWelcome && ui.TutorialStep < 0;
            if (noModal && !ToolbarHorizontal && !ui.ToolsExpanded && ui.RailHoverExpanded)
                Stack(() => ToolRailHoverDrawer(list, ui));
            else if (noModal && !HorizontalToolbarHidden && (ToolbarHorizontal || !ui.ToolsExpanded) && !string.IsNullOrEmpty(ui.HoverTool))
                Stack(() => ToolRailTooltip(list, ui.HoverTool));
            if (ui.TutorialWelcome) Stack(() => TutorialWelcomeOverlay(list, chart));
            else if (ui.TutorialStep >= 0) Stack(() => TutorialStepOverlay(list, chart, ui));
            return list;
        }

        // --- Menu bar: buttons that open small menus, as desktop's menu bar does, plus the two panel switches.

        private static readonly string[] Menus = { "File", "Edit", "Sync", "View", "Voyage", "Map" };

        // The menus start over the map's left edge.
        private static SheetRect MenuButton(int slot) => new SheetRect(Left.Right + Gap + slot * 124, Bar.Y, 116, BarHeight);
        // The panel and help buttons end over the map's right edge, as the menus start over its left.
        private static float BarEnd => Right.X - Gap;
        private static SheetRect HelpButton => new SheetRect(BarEnd - 64, Bar.Y, 64, BarHeight);
        private static SheetRect ItemsButton => new SheetRect(BarEnd - 136, Bar.Y, 64, BarHeight);
        private static SheetRect ToolsButton => new SheetRect(BarEnd - 208, Bar.Y, 64, BarHeight);

        private static int MenuSlot(string menu, ChartUiState ui)
        {
            int slot = 0;
            foreach (var m in Menus)
            {
                if (m == "Voyage" && !ui.VoyageMenu) continue;
                if (m == "Sync" && ui.PrintedChart) continue;
                if (m == "Map" && !ui.MapMenu) continue;
                if (m == menu) return slot;
                slot++;
            }
            return -1;
        }

        private static void MenuBar(List<SheetElement> list, ChartData chart, ChartUiState ui)
        {
            // The bar's buttons are filled in the chart's own paper colour, so they read over whatever lies behind
            // the sheet without standing out from the paper.
            void Bar(SheetRect rect, string text, string action, bool on)
            {
                list.Add(new SheetElement { Kind = SheetElement.Kinds.Fill, Rect = rect, Ink = Ink.ChartPaper });
                list.Add(Button(rect, text, action, on));
            }
            foreach (var menu in Menus)
            {
                int slot = MenuSlot(menu, ui);
                if (slot >= 0) Bar(MenuButton(slot), menu, "menu:" + menu, ui.OpenMenu == menu);
            }
            // As on desktop, the panel buttons show which side's panel they open, without words.
            float rightX = ToolsButton.X;
            if (ToolbarHorizontal)
            {
                rightX -= 116;
                Bar(new SheetRect(rightX, ToolsButton.Y, 108, BarHeight), "Tools", "toggle-toolbar", !ui.ToolbarHidden);
            }
            if (ChartMap.Enabled && chart.Layer("climateWinds"))
            {
                rightX -= 116;
                Bar(new SheetRect(rightX, ToolsButton.Y, 108, BarHeight), "Winds", "toggle-climate-panel", !ui.ClimatePanelHidden);
            }
            Bar(ToolsButton, "", "toggle-left", chart.LeftOpen);
            Bar(ItemsButton, "", "toggle-right", chart.RightOpen);
            Bar(HelpButton, "?", "menu:?", ui.OpenMenu == "?");
        }

        private const float SubIndent = 30;

        private static void MenuPopout(List<SheetElement> list, ChartData chart, ChartUiState ui)
        {
            int slot = ui.OpenMenu == "?" ? -1 : MenuSlot(ui.OpenMenu, ui);
            if (ui.OpenMenu != "?" && slot < 0) return;
            var entries = new List<SheetElement>();
            var subEntries = new HashSet<SheetElement>();
            void Layer(string label, string layer, bool sub = false)
            {
                var check = Check(label, "layer:" + layer, chart.Layer(layer));
                if (sub) subEntries.Add(check);
                entries.Add(check);
            }
            switch (ui.OpenMenu)
            {
                case "File":
                    entries.Add(Entry("Import chart...", "files:Import chart"));
                    entries.Add(Entry("Export chart...", "files:Export chart"));
                    entries.Add(Entry("Import drawing...", "files:Import drawing"));
                    entries.Add(Entry("Export drawing...", chart.SelectedStrokes().Count > 0 ? "files:Export drawing" : null));
                    break;
                case "Edit":
                    var strokes = chart.SelectedStrokes();
                    bool unlocked = !strokes.Exists(p => p.Locked);
                    entries.Add(Entry("Group drawings", unlocked && strokes.Count > 1 ? "group" : null));
                    entries.Add(Entry("Ungroup drawing", unlocked && strokes.Exists(p => p.GroupId != null) ? "ungroup" : null));
                    entries.Add(Entry("Undo", chart.CanUndo ? "undo" : null));
                    entries.Add(Entry("Redo", chart.CanRedo ? "redo" : null));
                    entries.Add(Entry("Lock selected", chart.Selection.Count > 0 ? "lock" : null));
                    entries.Add(Entry("Unlock selected", chart.Selection.Count > 0 ? "unlock" : null));
                    break;
                case "View":
                    // Desktop's View menu: each chart mark, with its own parts beneath it, then the chart display.
                    Layer("Locations", "locations");
                    Layer("Islands", "locationIslands", true);
                    Layer("Encounters", "encounters");
                    Layer("Routes", "routes");
                    Layer("Route distances", "routeDistances", true);
                    Layer("Saved routes", "savedRoutes", true);
                    Layer("Measure line", "measure");
                    Layer("Red lines", "redLines", true);
                    Layer("Blue lines", "blueLines", true);
                    Layer("Green lines", "greenLines", true);
                    Layer("Dead reckoning", "deadReckoning");
                    Layer("Rough areas", "areas");
                    Layer("Islands", "areaIslands", true);
                    Layer("Search areas", "searches");
                    Layer("Search lines", "searchLines", true);
                    Layer("Islands", "searchIslands", true);
                    Layer("Show redundant areas", "searchRedundantAreas", true);
                    Layer("Wind indicators", "winds");
                    Layer("Notes", "notes");
                    Layer("Artwork", "artwork");
                    Layer("Drawings", "drawings");
                    Layer("Grid lines", "grid");
                    Layer("Chart border", "chartBorder");
                    Layer("Chart labels", "labels");
                    Layer("Boat markers", "boats");
                    Layer("Island outlines", "islands");
                    entries.Add(Entry("Fit chart data", chart.HasItems && chart.Print == null ? "fit" : null));
                    if (ui.PaperSize > 0)
                        entries.Add(Entry("Paper size - " + (ui.PaperSize == 1f ? "Normal" : ui.PaperSize.ToString(CultureInfo.InvariantCulture) + "x"), "paper-size"));
                    break;
                case "Voyage":
                    entries.Add(Check("Follow live (Voyage Recorder)", "voyage-follow", chart.FollowLive));
                    Layer("Recorded track", "track");
                    Layer("Track lines", "trackLines", true);
                    Layer("Voyage Recorder", "trackVoyageRecorder", true);
                    Layer("Automatic locations", "trackVoyageAutomaticLocations", true);
                    Layer("Manual locations", "trackVoyageManualLocations", true);
                    Layer("Wind direction", "trackWinds", true);
                    Layer("Navigator fixes", "navigatorFixes", true);
                    Layer("Navigator's track", "navigatorTrack", true);
                    Layer("Track key", "trackKey", true);
                    Layer("Voyage Recorder hotkeys", "keyOverlay");
                    entries.Add(Entry("Import file...", "transfer:import"));
                    entries.Add(Entry("Paste positions...", "transfer:paste"));
                    entries.Add(Entry("Save voyage to file...", "transfer:export"));
                    entries.Add(Entry(ui.MarkingTrack ? "Cancel mark position" : "Mark position on track", "voyage-mark"));
                    entries.Add(Entry("Clear track", chart.Track.Count > 0 || chart.NavigatorFixes.Count > 0 || chart.NavigatorTrack.Count > 0 ? "voyage-clear" : null));
                    entries.Add(Entry(chart.Comparisons.Count > 0 ? "Compare a voyage (" + chart.Comparisons.Count + ")" : "Compare a voyage", "voyage-compare"));
                    break;
                case "Sync":
                    entries.Add(Check("Sync with desktop app", "sync-toggle", ui.DesktopSynced));
                    entries.Add(Entry(ui.DesktopSyncStatus ?? "Not connected", null));
                    break;
                case "Map":
                    // Desktop's Map menu, islands only: the game's map where this game has it (Scrambled Seas
                    // included), its secret islands, the mod islands, and Terra Incognita's.
                    Layer("Show map", "vanillaMap");
                    Layer("Secret islands", "secretIslands", true);
                    Layer("Bottleneck Isle", "modBottleneck");
                    Layer("Cape Mercy", "modCapeMercy");
                    Layer("Ice sheet", "modCapeMercyIce", true);
                    Layer("Huelva", "modHuelva");
                    Layer("Tamarack", "modTamarack");
                    // Only offered when this game has Terra Incognita islands to show.
                    if (ChartMap.TerraDetected) Layer("Terra Incognita islands", "terraIncognita");
                    else entries.Add(Check("Terra Incognita islands", null, false)); // drawn greyed, as it does nothing
                    Layer("Show boats", "mapBoats");
                    Layer("Trade winds", "tradeWinds");
                    Layer("Border Expander winds", "expandedWinds", true);
                    Layer("Climate winds", "climateWinds");
                    break;
                case "?":
                    entries.Add(Entry("Tutorial", "tutorial-start"));
                    entries.Add(Entry("Controls", "controls-open"));
                    break;
            }
            float width = ui.OpenMenu == "Voyage" ? 450 : ui.OpenMenu == "?" ? 250 : 380, top = Bar.Y - 6;
            float row = ui.OpenMenu == "View" ? Row * 0.80f : ui.OpenMenu == "Voyage" ? Row * 0.86f : Row;
            int visible = Math.Min(entries.Count, ui.MenuRowLimit);
            if (visible < entries.Count) row = Math.Min(Row, (top - Margin - 16) / visible);
            ui.MenuScroll = Math.Max(0, Math.Min(ui.MenuScroll, entries.Count - visible));
            float height = visible * row + 16;
            float boxX = ui.OpenMenu == "?" ? HelpButton.Right - width : MenuButton(slot).X;
            boxX = Math.Max(Margin, Math.Min(boxX, Width - Margin - width));
            var box = ui.MenuBounds = new SheetRect(boxX, top - height, width, height);
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Fill, Rect = box, Ink = Ink.Sheet, Overlay = true });
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Frame, Rect = box, Ink = Ink.Line, Overlay = true });
            float y = top - 8;
            var area = new SheetRect(box.X + 8, box.Y + 8, width - 16, height - 16);
            OverlayScrollBar(list, area, ui.MenuScroll, visible, entries.Count);
            if (visible < entries.Count) width -= ScrollBarWidth + 6;
            for (int i = ui.MenuScroll; i < ui.MenuScroll + visible; i++)
            {
                var entry = entries[i];
                bool sub = subEntries.Contains(entry);
                entry.Rect = new SheetRect(box.X + 8 + (sub ? SubIndent : 0), y - row, width - 16 - (sub ? SubIndent : 0), row);
                entry.Overlay = true;
                list.Add(entry);
                y -= row;
            }
        }

        // --- Tools panel: the tools, then the inspector for the selected item, as desktop lays them out.

        /// <summary>Where the inspector scrolls: under the tools and their hint, to the bottom of the panel.</summary>
        public static SheetRect InspectorArea(ChartUiState ui)
        {
            var panel = LeftFor(ui);
            float top = ToolsBottom(ui);
            return new SheetRect(panel.X, panel.Y + 8, panel.W, top - panel.Y - 8);
        }

        private static string PlacementHint(ChartUiState ui) =>
            ui.Resolving != null ? "Click the discovered location. Escape cancels." :
            ui.MarkingTrack ? "Click a position on the chart. Escape cancels." :
            ui.Placement == null ? ToolHint(ui.Tool) :
            ui.FileStatus ?? "Scroll to resize. Click to place or right-click to cancel.";

        private static SheetRect RailToggleRect(ChartUiState ui)
        {
            var rail = RailFor(ui);
            float pad = 8;
            return new SheetRect(rail.X + pad, rail.Top - 10 - RailToggleHeight, rail.W - pad * 2, RailToggleHeight);
        }

        private static SheetRect RailButtonRect(int index, ChartUiState ui = null)
        {
            var rail = RailFor(ui);
            if (ToolbarHorizontal)
            {
                float totalW = Tools.Length * RailButton + (Tools.Length - 1) * RailGap;
                float startX = rail.X + (rail.W - totalW) * 0.5f;
                return new SheetRect(startX + index * (RailButton + RailGap), rail.Y + (rail.H - RailButton) * 0.5f, RailButton, RailButton);
            }
            bool expanded = ui != null && ui.ToolsExpanded;
            float w = expanded ? rail.W - 16 : RailButton;
            float x = expanded ? rail.X + 8 : rail.X + (rail.W - RailButton) * 0.5f;
            float top = rail.Top - 10 - RailToggleHeight - RailGap - index * (RailButton + RailGap);
            return new SheetRect(x, top - RailButton, w, RailButton);
        }

        public static string HitToolRail(float x, float y, ChartUiState ui = null)
        {
            if (ToolbarHorizontal && (HorizontalToolbarHidden || (ui != null && ui.ToolbarHidden))) return null;
            if (!RailFor(ui).Contains(x, y)) return null;
            for (int i = 0; i < Tools.Length; i++)
                if (RailButtonRect(i, ui).Contains(x, y)) return Tools[i];
            return null;
        }

        private static void ToolRail(List<SheetElement> list, ChartUiState ui)
        {
            var rail = RailFor(ui);
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Fill, Rect = rail, Ink = Ink.ChartPaper });
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Frame, Rect = rail, Ink = Ink.Line });
            if (!ToolbarHorizontal)
            {
                var toggle = Button(RailToggleRect(ui), ui.ToolsExpanded ? "<<" : ">>", "toggle-tool-rail", ui.ToolsExpanded);
                toggle.Size = ToolText;
                list.Add(toggle);
            }
            for (int i = 0; i < Tools.Length; i++)
            {
                var tool = Button(RailButtonRect(i, ui), ToolLabel(Tools[i]), "tool:" + Tools[i], ui.Tool == Tools[i]);
                tool.Size = ToolText;
                list.Add(tool);
            }
        }

        private static void ToolRailHoverDrawer(List<SheetElement> list, ChartUiState ui)
        {
            float drawerW = ExpandedRailWidth - RailWidth + 16;
            float top = RailButtonRect(0).Top + 6;
            float bottom = RailButtonRect(Tools.Length - 1).Y - 6;
            var box = new SheetRect(Rail.Right + 4, bottom, drawerW, top - bottom);
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Fill, Rect = box, Ink = Ink.Sheet, Overlay = true, PassThrough = true });
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Frame, Rect = box, Ink = Ink.Line, Overlay = true, PassThrough = true });
            for (int i = 0; i < Tools.Length; i++)
            {
                var btn = RailButtonRect(i);
                var row = new SheetRect(box.X + 10, btn.Y, box.W - 20, btn.H);
                bool active = ui.Tool == Tools[i] || ui.HoverTool == Tools[i];
                if (active) list.Add(new SheetElement { Kind = SheetElement.Kinds.Fill, Rect = new SheetRect(box.X + 4, btn.Y + 4, box.W - 8, btn.H - 8), Ink = Ink.Shade, Overlay = true, PassThrough = true });
                list.Add(new SheetElement { Kind = SheetElement.Kinds.Text, Rect = new SheetRect(row.X, row.CenterY - ToolText * 0.65f, row.W, ToolText * 1.3f), Text = ToolLabel(Tools[i]), Size = ToolText, Ink = ui.Tool == Tools[i] ? Ink.Accent : Ink.Text, Overlay = true, PassThrough = true });
            }
        }

        private static void ToolRailTooltip(List<SheetElement> list, string toolId)
        {
            int index = Array.IndexOf(Tools, toolId);
            if (index < 0) return;
            var btn = RailButtonRect(index);
            string label = ToolLabel(toolId);
            float w = Math.Max(140, label.Length * SmallText * CharWidth + 32);
            float h = 46;
            SheetRect box;
            if (ToolbarHorizontal)
            {
                float bx = Math.Max(Margin, Math.Min(btn.CenterX - w * 0.5f, Width - Margin - w));
                float by = ToolbarPosition == ToolbarTop ? btn.Y - h - 10 : btn.Top + 10;
                box = new SheetRect(bx, by, w, h);
            }
            else
            {
                box = new SheetRect(Rail.Right + 10, btn.CenterY - h * 0.5f, w, h);
            }
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Fill, Rect = box, Ink = Ink.Sheet, Overlay = true, PassThrough = true });
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Frame, Rect = box, Ink = Ink.Accent, Overlay = true, PassThrough = true });
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Text, Rect = box, Text = label, Size = SmallText, Ink = Ink.Text, Center = true, Overlay = true, PassThrough = true });
        }

        private static float ToolsBottom(ChartUiState ui)
        {
            var panel = LeftFor(ui);
            float w = panel.W - 36;
            float top = panel.Top - 16 - (TitleText * 1.3f + 6);
            top -= Wrap(PlacementHint(ui), w, HintText).Count * HintText * 1.25f + 8;
            return top - 22;
        }

        private static void ToolsPanel(List<SheetElement> list, ChartData chart, ChartUiState ui)
        {
            var panel = LeftFor(ui);
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Fill, Rect = panel, Ink = Ink.ChartPaper });
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Frame, Rect = panel, Ink = Ink.Line });
            float x = panel.X + 18, w = panel.W - 36, top = panel.Top - 16;
            list.Add(Text(x, top, w, ToolLabel(ui.Tool), TitleText, Ink.Text));
            top -= TitleText * 1.3f + 6;
            foreach (var line in Wrap(PlacementHint(ui), w, HintText))
            {
                list.Add(Text(x, top, w, line, HintText, Ink.Muted));
                top -= HintText * 1.25f;
            }
            top -= 8;
            top -= 6;
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Fill, Rect = new SheetRect(x, top, w, 2), Ink = Ink.Shade });

            // The inspector scrolls inside the rest of the panel, as desktop's panel does.
            var area = InspectorArea(ui);
            if (ui.InspectorFor != chart.PrimaryId) { ui.InspectorFor = chart.PrimaryId; ui.InspectorScroll = 0; }
            var inner = new List<SheetElement>();
            float start = area.Top - 14, end = Inspector(inner, chart, ui, x, start, w);
            float overflow = Math.Max(0, area.Y + 8 - end);
            ui.InspectorScroll = Math.Max(0, Math.Min(ui.InspectorScroll, overflow));
            foreach (var e in inner)
            {
                e.Rect.Y += ui.InspectorScroll;
                if (e.Rect.Y >= area.Y - 0.5f && e.Rect.Top <= area.Top + 0.5f) list.Add(e);
            }
            if (overflow > 0)
            {
                // A thin bar at the panel's edge shows how much more there is.
                ScrollBar(list, panel.Right - 11, area.Top - 4, area.H - 8, area.H / (area.H + overflow), ui.InspectorScroll / overflow);
            }
        }

        /// <summary>The Dead reckoning panel while its tool is on, then the selected item's inspector. Returns the lowest y used.</summary>
        private static float Inspector(List<SheetElement> list, ChartData chart, ChartUiState ui, float x, float top, float w)
        {
            if (ui.Tool == "art") return Gallery(list, ui, x, top, w);
            if (ui.Tool == "draw") return ArtPanel(list, chart, ui, ui.Pen, x, top, w);
            if (ui.Tool == "dr") top = DrPanel(list, chart, ui, x, top, w) - 10;
            var item = chart.PrimaryItem;
            switch (item)
            {
                case ChartMeasure _: return MeasureInspector(list, chart, ui, x, top, w);
                case ChartFeature feature: return LocationInspector(list, chart, ui, feature, x, top, w);
                case ChartRoutePoint point: return WaypointInspector(list, chart, ui, point, x, top, w);
                case ChartSavedRoute route: return SavedRouteInspector(list, chart, ui, route, x, top, w);
                case ChartSearch search: return SearchInspector(list, chart, ui, search, x, top, w);
                case ChartWind wind: return WindInspector(list, chart, ui, wind, x, top, w);
                case ChartArt art: return ArtPanel(list, chart, ui, art, x, top, w);
                case ChartNote note: return NoteInspector(list, chart, ui, note, x, top, w);
                case ChartDr position: return DrInspector(list, chart, ui, position, x, top, w);
                case ChartTrackPoint trackPoint: return TrackInspector(list, chart, ui, trackPoint, x, top, w);
                case ChartNavigatorFix fix: return FixInspector(list, chart, ui, fix, x, top, w);
                case ChartNavigatorLeg leg: return LegInspector(list, chart, ui, leg, x, top, w);
                default:
                    if (ui.Tool == "dr") return top;
                    list.Add(Text(x, top, w, "Nothing selected", TitleText, Ink.Muted));
                    return top - TitleText * 1.3f;
            }
        }

        private static float InspectorHeading(List<SheetElement> list, ChartData chart, float x, float top, float w, string eyebrow, string title, bool locked, bool lockable = true)
        {
            bool many = chart.Selection.Count > 1;
            list.Add(Text(x, top, w, many ? chart.Selection.Count.ToString(CultureInfo.InvariantCulture) + " items selected" : eyebrow, SmallText, Ink.Muted));
            top -= SmallText * 1.3f + 4;
            list.Add(Text(x, top, w, Fit(title, w, TitleText), TitleText, Ink.Text));
            top -= TitleText * 1.3f + 8;
            float half = (w - 14) / 2;
            if (lockable) list.Add(Button(new SheetRect(x, top - ButtonHeight, half, ButtonHeight), locked ? "Unlock" : "Lock", locked ? "unlock" : "lock"));
            list.Add(Button(new SheetRect(lockable ? x + half + 14 : x, top - ButtonHeight, half, ButtonHeight), "Delete", locked && !many ? null : "delete"));
            return top - ButtonHeight - 12;
        }

        /// <summary>Two fields side by side, as desktop's two-column rows.</summary>
        private static float Pair(List<SheetElement> list, ChartUiState ui, float x, float top, float w, string label1, string field1, string value1, string label2, string field2, string value2)
        {
            float half = (w - 14) / 2;
            LabelledField(list, ui, x, top, half, label1, field1, value1);
            return LabelledField(list, ui, x + half + 14, top, half, label2, field2, value2);
        }

        /// <summary>A labelled button that opens a drop-down list, as desktop's select boxes do.</summary>
        private static float Choice(List<SheetElement> list, ChartUiState ui, float x, float top, float w, string label, string value, string dropdown)
        {
            list.Add(Text(x, top, w, label, SmallText, Ink.Muted));
            top -= SmallText * 1.3f + 4;
            list.Add(Button(new SheetRect(x, top - ButtonHeight, w, ButtonHeight), value, "dropdown:" + dropdown, ui.OpenDropdown == dropdown));
            return top - ButtonHeight - 12;
        }

        /// <summary>A drop-down's choices: what each says, what picking it does and whether it is the current one.</summary>
        private static List<KeyValuePair<string, string>> DropdownOptions(ChartData chart, ChartUiState ui, out string current)
        {
            var options = new List<KeyValuePair<string, string>>();
            current = null;
            var item = chart.PrimaryItem;
            switch (ui.OpenDropdown)
            {
                case "type":
                    var place = item as ChartFeature;
                    current = place != null && place.IsArea ? "set-type:area" : "set-type:location";
                    options.Add(new KeyValuePair<string, string>("Location", "set-type:location"));
                    options.Add(new KeyValuePair<string, string>("Rough area", "set-type:area"));
                    break;
                case "size":
                    current = "set-size:" + ((item as ChartFeature)?.Size ?? (item as ChartNote)?.Size ?? "");
                    foreach (var size in new[] { "", "tiny", "small", "normal", "large" })
                        options.Add(new KeyValuePair<string, string>(SizeLabel(size.Length == 0 ? null : size), "set-size:" + size));
                    break;
                case "icon":
                case "note-icon":
                    var encounter = (ui.OpenDropdown == "icon" ? item : chart.Item(ui.OpenNote)) as ChartFeature;
                    current = "set-icon:" + encounter?.Icon;
                    foreach (var id in ChartIcons.Ids) options.Add(new KeyValuePair<string, string>(ChartIcons.Label(id), "set-icon:" + id));
                    break;
                case "note-color":
                case "popout-color":
                    var note = (ui.OpenDropdown == "note-color" ? item : chart.Item(ui.OpenNote)) as ChartNote;
                    current = "set-color:" + note?.Color;
                    options.Add(new KeyValuePair<string, string>("Plain", "set-color:"));
                    foreach (var color in ChartData.Colors) options.Add(new KeyValuePair<string, string>(ColorLabel(color), "set-color:" + color));
                    break;
                case "line-color":
                    current = "set-color:" + (item as ChartLine)?.Color;
                    foreach (var color in ChartData.Colors) options.Add(new KeyValuePair<string, string>(ColorLabel(color), "set-color:" + color));
                    break;
            }
            return options;
        }

        /// <summary>The paper a note is written on: plain, or tinted red, blue or green.</summary>
        public static Ink NoteInk(string color) =>
            color == "red" ? Ink.NoteRed : color == "blue" ? Ink.NoteBlue : color == "green" ? Ink.NoteGreen : Ink.Sheet;

        public static string ColorLabel(string color) => color == null ? "Plain" : char.ToUpperInvariant(color[0]) + color.Substring(1);

        /// <summary>The open drop-down, under its button (or above it where the sheet runs out), over everything else.</summary>
        private static void DropdownPopout(List<SheetElement> list, ChartData chart, ChartUiState ui)
        {
            var anchor = list.Find(e => e.Action == "dropdown:" + ui.OpenDropdown);
            var options = DropdownOptions(chart, ui, out string current);
            if (anchor == null || options.Count == 0) { ui.OpenDropdown = null; return; }
            float row = Row * 0.9f, width = Math.Max(anchor.Rect.W, 150), height = options.Count * row + 12;
            float x = Math.Min(anchor.Rect.X, Width - Margin - width);
            float y = anchor.Rect.Y - 4 - height;
            if (y < Margin) y = anchor.Rect.Top + 4;
            var box = new SheetRect(x, y, width, height);
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Fill, Rect = box, Ink = Ink.Sheet, Overlay = true });
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Frame, Rect = box, Ink = Ink.Line, Overlay = true });
            float top = box.Top - 6;
            foreach (var option in options)
            {
                var entry = Entry(option.Key, option.Value);
                entry.Rect = new SheetRect(box.X + 6, top - row, width - 12, row);
                entry.On = option.Value == current;
                entry.Overlay = true;
                list.Add(entry);
                top -= row;
            }
        }

        private static float Lines(List<SheetElement> list, float x, float top, float w, IEnumerable<string> lines, float size = 0, Ink ink = Ink.Text)
        {
            if (size == 0) size = TextSize * 0.85f;
            foreach (var line in lines)
                foreach (var wrapped in Wrap(line, w, size))
                {
                    list.Add(Text(x, top, w, wrapped, size, ink));
                    top -= size * 1.3f + 2;
                }
            return top - 8;
        }

        public static string SizeLabel(string size) => size == null ? "Default" : char.ToUpperInvariant(size[0]) + size.Substring(1);

        private static float LocationInspector(List<SheetElement> list, ChartData chart, ChartUiState ui, ChartFeature feature, float x, float top, float w)
        {
            string eyebrow = feature.IsArea ? "Selected rough area" : feature.IsEncounter ? "Selected encounter" : "Selected location";
            top = InspectorHeading(list, chart, x, top, w, eyebrow, ItemName(chart, feature), feature.Locked);
            float half = (w - 14) / 2;
            if (feature.IsArea) top = ResolveButton(list, ui, feature, x, top, w);
            Choice(list, ui, x, top, half, "Location type", feature.IsArea ? "Rough area" : "Location", "type");
            top = feature.IsArea
                ? LabelledField(list, ui, x + half + 14, top, half, "Radius, nm", "range", FormatNumber(feature.RangeNm))
                : Choice(list, ui, x + half + 14, top, half, "Size", SizeLabel(feature.Size), "size");
            if (feature.IsEncounter) top = Choice(list, ui, x, top, w, "Encounter", ChartIcons.Label(feature.Icon), "icon");
            top = LabelledField(list, ui, x, top, w, "Name", "name", feature.Name);
            list.Add(Check("Show name on chart", "show-name", feature.ShowName, new SheetRect(x, top - Row, w, Row)));
            top -= Row + 8;
            if (!HideCoordinates) top = Pair(list, ui, x, top, w, "Latitude", "lat", FormatDegrees(feature.Lat), "Longitude", "lon", FormatDegrees(feature.Lon));
            top = Pair(list, ui, x, top, w, "Day", "day", feature.Day, "Time", "time", feature.Time);
            top = IslandAndBoats(list, chart, feature, IslandCatalog.Find(feature.IslandId) ?? IslandCatalog.ByName(feature.Name), feature.BoatIds, feature.ShowIsland, x, top, w);
            list.Add(Text(x, top, w, "Notes", SmallText, Ink.Muted));
            top -= SmallText * 1.3f + 4;
            list.Add(Field(ui, new SheetRect(x, top - 170, w, 170), "notes", feature.Notes, multiline: true));
            top -= 170 + 12;
            if (feature.IsEncounter)
            {
                list.Add(Button(new SheetRect(x, top - ButtonHeight, w, ButtonHeight), "Open note", "open-note"));
                top -= ButtonHeight + 12;
            }
            return top;
        }

        /// <summary>The island chosen and the boats there, each with its library button, as desktop's island controls.</summary>
        private static float IslandAndBoats(List<SheetElement> list, ChartData chart, ChartItem item, IslandCatalog.Island island, string[] boatIds, bool showIsland, float x, float top, float w)
        {
            float half = (w - 14) / 2;
            var boats = new List<string>();
            foreach (var id in boatIds) { var boat = BoatCatalog.Find(id); if (boat != null) boats.Add(boat.Name); }
            list.Add(Text(x, top, half, "Island", SmallText, Ink.Muted));
            list.Add(Text(x + half + 14, top, half, "Boats", SmallText, Ink.Muted));
            top -= SmallText * 1.3f + 4;
            list.Add(Button(new SheetRect(x, top - ButtonHeight, half, ButtonHeight), island?.Name ?? "Choose island", "library"));
            list.Add(Button(new SheetRect(x + half + 14, top - ButtonHeight, half, ButtonHeight),
                boats.Count == 0 ? "Choose boats" : boats.Count == 1 ? boats[0] : boats.Count + " boats", "boats"));
            top -= ButtonHeight + 6;
            if (island != null)
            {
                list.Add(Check("Show island outline", "show-island", showIsland, new SheetRect(x, top - Row, w, Row)));
                top -= Row;
            }
            return top - 8;
        }

        private static float MeasureInspector(List<SheetElement> list, ChartData chart, ChartUiState ui, float x, float top, float w)
        {
            var line = chart.PrimaryMeasure;
            var kept = line as ChartLine;
            top = InspectorHeading(list, chart, x, top, w, kept != null ? "Kept line" : "Measure line", kept != null ? ColorLabel(kept.Color) + " line" : "Measured distance", line.Locked);
            double nm = MeasureNm(line);
            var stats = new List<string>();
            if (!HideDistances) stats.Add("Distance  " + FormatNm(nm) + " nm");
            stats.Add("Bearing  " + FormatBearing(MeasureBearing(line)));
            if (!HideTimeReadouts)
                stats.Add("Time  " + FormatDuration(nm / chart.MeasureSpeedKn) + " at " + chart.MeasureSpeedKn.ToString("0.#", CultureInfo.InvariantCulture) + " kn");
            if (stats.Count > 0) top = Lines(list, x, top, w, stats, TextSize * 0.9f);
            var measureWind = ChartWinds.AnalyzeLeg(new GeoPoint(line.Lat, line.Lon), new GeoPoint(line.EndLat, line.EndLon), chart, chart.MeasureSpeedKn);
            if (measureWind != null) top = WindBreakdown(list, measureWind, x, top, w);
            float half = (w - 14) / 2;
            // A kept line has its colour; the measure line can be kept as one, as on desktop.
            if (!HideTimeReadouts)
            {
                if (kept != null) Choice(list, ui, x + half + 14, top, half, "Colour", ColorLabel(kept.Color), "line-color");
                top = LabelledField(list, ui, x, top, half, "Speed (kn)", "speed", chart.MeasureSpeedKn.ToString("0.#", CultureInfo.InvariantCulture));
            }
            else if (kept != null)
            {
                top = Choice(list, ui, x, top, w, "Colour", ColorLabel(kept.Color), "line-color");
            }
            if (kept == null)
            {
                list.Add(Button(new SheetRect(x, top - ButtonHeight, w, ButtonHeight), "Keep as a chart line", "keep-measure"));
                top -= ButtonHeight + 12;
            }
            return top;
        }

        private static float WaypointInspector(List<SheetElement> list, ChartData chart, ChartUiState ui, ChartRoutePoint point, float x, float top, float w)
        {
            var saved = chart.SavedRouteOf(point);
            var points = saved != null ? saved.Points : chart.Route;
            top = InspectorHeading(list, chart, x, top, w, saved != null ? "Saved route waypoint" : "Selected waypoint", "Edit route point", point.Locked);
            top = LabelledField(list, ui, x, top, w, "Label", "name", point.Name, "Optional");
            if (!HideCoordinates) top = Pair(list, ui, x, top, w, "Latitude", "lat", FormatDegrees(point.Lat), "Longitude", "lon", FormatDegrees(point.Lon));
            top = Pair(list, ui, x, top, w, "Day", "day", point.Day, "Time", "time", point.Time);
            list.Add(Text(x, top, w, "Notes", SmallText, Ink.Muted));
            top -= SmallText * 1.3f + 4;
            list.Add(Field(ui, new SheetRect(x, top - 130, w, 130), "notes", point.Notes, multiline: true, placeholder: "Landmarks, timing, hazards…"));
            top -= 130 + 12;
            // The legs either side of the waypoint, as desktop's leg detail.
            int index = points.IndexOf(point);
            var detail = new List<string> { "Waypoint " + (index + 1) + " of " + points.Count };
            if (index > 0) detail.Add("From waypoint " + index + ": " + LegText(points[index - 1].At, point.At));
            if (index >= 0 && index < points.Count - 1) detail.Add("To waypoint " + (index + 2) + ": " + LegText(point.At, points[index + 1].At));
            top = Lines(list, x, top, w, detail);
            double priorNm = 0;
            for (int i = 1; i < index; i++) priorNm += ChartGeometry.DistanceNm(points[i - 1].At, points[i].At);
            if (index > 0)
            {
                var prevWind = ChartWinds.AnalyzeLeg(points[index - 1].At, point.At, chart, chart.SpeedKn, priorNm);
                if (prevWind != null) top = WindBreakdown(list, prevWind, x, top, w, "From waypoint " + index);
            }
            double toPointNm = index > 0 ? priorNm + ChartGeometry.DistanceNm(points[index - 1].At, point.At) : 0;
            if (index >= 0 && index < points.Count - 1)
            {
                var nextWind = ChartWinds.AnalyzeLeg(point.At, points[index + 1].At, chart, chart.SpeedKn, toPointNm);
                if (nextWind != null) top = WindBreakdown(list, nextWind, x, top, w, "To waypoint " + (index + 2));
            }
            if (saved != null)
            {
                list.Add(Button(new SheetRect(x, top - ButtonHeight, w, ButtonHeight), "Select the whole route", "item:" + saved.Id));
                top -= ButtonHeight + 12;
            }
            return top;
        }

        private static string LegText(GeoPoint a, GeoPoint b) =>
            HideDistances ? FormatBearing(ChartGeometry.Bearing(a, b))
                : FormatNm(ChartGeometry.DistanceNm(a, b)) + " nm · " + FormatBearing(ChartGeometry.Bearing(a, b));

        private static List<GeoPoint> PointsOf(List<ChartRoutePoint> points) => points.ConvertAll(p => p.At);

        private static float SavedRouteInspector(List<SheetElement> list, ChartData chart, ChartUiState ui, ChartSavedRoute route, float x, float top, float w)
        {
            bool locked = route.Points.TrueForAll(p => p.Locked);
            top = InspectorHeading(list, chart, x, top, w, "Saved route", "Edit saved route", locked);
            top = LabelledField(list, ui, x, top, w, "Name", "name", route.Name);
            list.Add(Check("Show on chart", "route-visible", !route.Hidden, new SheetRect(x, top - Row, w, Row)));
            top -= Row + 8;
            double nm = ChartGeometry.TotalNm(PointsOf(route.Points));
            var summary = new List<string>
            {
                HideDistances ? route.Points.Count + " waypoints" : route.Points.Count + " waypoints · " + FormatNm(nm) + " nm"
            };
            if (!HideTimeReadouts)
                summary.Add("Passage " + FormatDuration(nm / chart.SpeedKn) + " at " + FormatNumber(chart.SpeedKn) + " kn");
            top = Lines(list, x, top, w, summary);
            var routeWind = ChartWinds.AnalyzeRoute(PointsOf(route.Points), chart);
            if (routeWind != null) top = WindBreakdown(list, routeWind, x, top, w);
            list.Add(Button(new SheetRect(x, top - ButtonHeight, w, ButtonHeight), "Add waypoints", "extend-route"));
            top -= ButtonHeight + 12;
            return Lines(list, x, top, w, new[] { "Drag the route to move it, or click one of its waypoints to edit that point. Add waypoints continues the route from its last one." }, HintText, Ink.Muted);
        }

        private static float ResolveButton(List<SheetElement> list, ChartUiState ui, ChartItem item, float x, float top, float w)
        {
            if (item.Locked) return top;
            list.Add(Button(new SheetRect(x, top - ButtonHeight, w, ButtonHeight),
                ui.Resolving == item.Id ? "Click the location on the chart" : "Resolve to location", "resolve"));
            return top - ButtonHeight - 6;
        }

        private static float SearchInspector(List<SheetElement> list, ChartData chart, ChartUiState ui, ChartSearch search, float x, float top, float w)
        {
            top = InspectorHeading(list, chart, x, top, w, "Selected search area", "Edit search area", search.Locked);
            top = ResolveButton(list, ui, search, x, top, w);
            top = LabelledField(list, ui, x, top, w, "Looking for", "name", search.Label, "Mission destination");
            // Where the direction was given from, under one heading so each field keeps a short label.
            if (!HideCoordinates)
            {
                list.Add(Text(x, top, w, "Given from", SmallText, Ink.Text));
                top -= SmallText * 1.3f + 6;
                top = Pair(list, ui, x, top, w, "Latitude", "lat", FormatDegrees(search.Lat), "Longitude", "lon", FormatDegrees(search.Lon));
            }
            top = Pair(list, ui, x, top, w, "Direction", "bearing", ChartGeometry.FormatDirection(search.Bearing), "Distance nm", "distance", FormatNumber(search.DistanceNm));
            top = Pair(list, ui, x, top, w, "Direction ± °", "spread", FormatNumber(search.SpreadDeg), "Distance ± %", "tolerance", FormatNumber(search.TolerancePct));
            top = IslandAndBoats(list, chart, search, IslandCatalog.Find(search.IslandId) ?? IslandCatalog.ByName(search.Label), search.BoatIds, search.ShowIsland, x, top, w);
            ChartGeometry.SearchExtent(search, out double near, out double far, out _, out double width);
            return Lines(list, x, top, w, new[]
            {
                ChartGeometry.FormatDirection(search.Bearing) + " · " + FormatNm(search.DistanceNm) + " nm",
                FormatNm(near) + " to " + FormatNm(far) + " nm out, up to " + FormatNm(width) + " nm wide"
            });
        }

        private static float WindInspector(List<SheetElement> list, ChartData chart, ChartUiState ui, ChartWind wind, float x, float top, float w)
        {
            top = InspectorHeading(list, chart, x, top, w, "Selected wind", "Edit wind indicator", wind.Locked);
            top = LabelledField(list, ui, x, top, w, "Label", "name", wind.Label);
            if (!HideCoordinates) top = Pair(list, ui, x, top, w, "Latitude", "lat", FormatDegrees(wind.Lat), "Longitude", "lon", FormatDegrees(wind.Lon));
            top = LabelledField(list, ui, x, top, w, "Wind flows toward", "bearing", ChartGeometry.FormatDirection(wind.Bearing), "E or 090");
            top = Pair(list, ui, x, top, w, "Day", "day", wind.Day, "Time", "time", wind.Time);
            return Lines(list, x, top, w, new[] { "The arrow points in the direction the wind is blowing toward." }, HintText, Ink.Muted);
        }

        private static float Gallery(List<SheetElement> list, ChartUiState ui, float x, float top, float w)
        {
            float half = (w - 10) / 2;
            top -= ButtonHeight;
            list.Add(Button(new SheetRect(x, top, half, ButtonHeight), "Refresh", "gallery:refresh", ui.FlashAction == "gallery:refresh"));
            list.Add(Button(new SheetRect(x+half+10, top, half, ButtonHeight), ui.HighQuality ? "1024 px" : "512 px", "gallery:quality"));
            if (ui.ArtFiles.Length > 1)
            {
                const float navH = 40;
                top -= navH + 8;
                var prev = Button(new SheetRect(x, top, half, navH), "Previous", "gallery:prev", ui.FlashAction == "gallery:prev");
                var next = Button(new SheetRect(x+half+10, top, half, navH), "Next", "gallery:next", ui.FlashAction == "gallery:next");
                prev.Size = next.Size = HintText;
                list.Add(prev);
                list.Add(next);
            }
            foreach (var line in Wrap(ui.ArtMessage, w, SmallText))
            {
                top -= Row;
                list.Add(Text(x, top + Row - 10, w, line, SmallText, Ink.Text));
            }
            if (ui.Pending != null)
            {
                const float gap = 8;
                if (ui.ArtPrev != null && ui.ArtNext != null)
                {
                    const float sideH = 96, mainH = 156;
                    top -= sideH + 10;
                    var topBox = new SheetRect(x, top, w, sideH);
                    list.Add(new SheetElement { Kind = SheetElement.Kinds.Preview, Rect = topBox, Preview = ui.ArtPrev, Ink = Ink.Muted, Action = "gallery:prev" });
                    list.Add(new SheetElement { Kind = SheetElement.Kinds.Frame, Rect = topBox, Ink = Ink.Line });

                    top -= mainH + gap;
                    var midBox = new SheetRect(x, top, w, mainH);
                    list.Add(new SheetElement { Kind = SheetElement.Kinds.Fill, Rect = midBox, Ink = Ink.Shade });
                    list.Add(new SheetElement { Kind = SheetElement.Kinds.Preview, Rect = midBox, Preview = ui.Pending.Asset });
                    list.Add(new SheetElement { Kind = SheetElement.Kinds.Frame, Rect = midBox, Ink = Ink.Accent });

                    top -= sideH + gap;
                    var botBox = new SheetRect(x, top, w, sideH);
                    list.Add(new SheetElement { Kind = SheetElement.Kinds.Preview, Rect = botBox, Preview = ui.ArtNext, Ink = Ink.Muted, Action = "gallery:next" });
                    list.Add(new SheetElement { Kind = SheetElement.Kinds.Frame, Rect = botBox, Ink = Ink.Line });
                }
                else if (ui.ArtNext != null)
                {
                    const float mainH = 165, sideH = 115;
                    top -= mainH + 10;
                    var mainBox = new SheetRect(x, top, w, mainH);
                    list.Add(new SheetElement { Kind = SheetElement.Kinds.Fill, Rect = mainBox, Ink = Ink.Shade });
                    list.Add(new SheetElement { Kind = SheetElement.Kinds.Preview, Rect = mainBox, Preview = ui.Pending.Asset });
                    list.Add(new SheetElement { Kind = SheetElement.Kinds.Frame, Rect = mainBox, Ink = Ink.Accent });

                    top -= sideH + gap;
                    var nextBox = new SheetRect(x, top, w, sideH);
                    list.Add(new SheetElement { Kind = SheetElement.Kinds.Preview, Rect = nextBox, Preview = ui.ArtNext, Ink = Ink.Muted, Action = "gallery:next" });
                    list.Add(new SheetElement { Kind = SheetElement.Kinds.Frame, Rect = nextBox, Ink = Ink.Line });
                }
                else
                {
                    const float mainH = 180;
                    top -= mainH + 10;
                    var box = new SheetRect(x, top, w, mainH);
                    list.Add(new SheetElement { Kind = SheetElement.Kinds.Fill, Rect = box, Ink = Ink.Shade });
                    list.Add(new SheetElement { Kind = SheetElement.Kinds.Preview, Rect = box, Preview = ui.Pending.Asset });
                    list.Add(new SheetElement { Kind = SheetElement.Kinds.Frame, Rect = box, Ink = Ink.Accent });
                }
            }
            return top;
        }

        private static float BrushLibrary(List<SheetElement> list, ChartUiState ui, ChartArt art, float x, float top, float w)
        {
            void RowFor(Brush brush)
            {
                top -= ButtonHeight;
                var row = Button(new SheetRect(x, top, w - 66, ButtonHeight), brush.Name, "brush:" + brush.Id, brush.Id == art.Style);
                row.Sample = art;
                row.SampleBrush = brush;
                list.Add(row);
                bool pinned = ui.Favourites.Contains(brush.Id);
                list.Add(Button(new SheetRect(x+w-56, top, 56, ButtonHeight), pinned ? "-" : "+", "favourite:" + brush.Id, pinned));
                top -= 8;
            }
            const string pinnedGroup = "Favourites";
            if (ui.Favourites.Count > 0)
            {
                top -= ButtonHeight;
                list.Add(Button(new SheetRect(x, top, w, ButtonHeight), pinnedGroup, "brush-group:" + pinnedGroup, ui.BrushGroup == pinnedGroup));
                top -= 8;
            }
            float half = (w - 8)/2;
            int column = 0;
            string group = null;
            foreach (var brush in Brush.All)
            {
                if (group == brush.Group) continue;
                group = brush.Group;
                if (column == 0) top -= ButtonHeight + 8;
                list.Add(Button(new SheetRect(x + column*(half+8), top+8, half, ButtonHeight), group, "brush-group:" + group, ui.BrushGroup == group));
                column = 1 - column;
            }
            if (ui.BrushGroup == pinnedGroup)
            {
                foreach (var id in ui.Favourites) RowFor(Brush.Find(id));
            }
            else foreach (var brush in Brush.All)
                if (ui.BrushGroup == brush.Group) RowFor(brush);
            return top;
        }

        private static float ArtPanel(List<SheetElement> list, ChartData chart, ChartUiState ui, ChartArt art, float x, float top, float w)
        {
            void Action(string title, string action, bool on = false)
            {
                top -= ButtonHeight;
                list.Add(Button(new SheetRect(x, top, w, ButtonHeight), title, action, on));
                top -= 10;
            }
            if (art.GroupId != null)
            {
                top = InspectorHeading(list, chart, x, top, w, "Drawing", chart.Art.FindAll(p => p.GroupId == art.GroupId).Count + " strokes", art.Locked);
                top = LabelledField(list, ui, x, top, w, "Name", "drawing-name", art.Name);
                if (!art.Locked) Action("Ungroup drawing", "ungroup");
                Action("Export drawing...", "files:Export drawing");
                return top;
            }
            if (art != ui.Pen && art.IsStroke && chart.SelectedStrokes().Count > 1) Action("Group drawings", "group");
            if (art == ui.Pen) Action(ui.Eraser ? "Eraser on - use pen" : "Erase strokes", "art:erase", ui.Eraser);
            else top = InspectorHeading(list, chart, x, top, w, "Selected", art.IsStroke ? "Stroke" : "Artwork", art.Locked);
            if (!art.IsStroke)
            {
                top = LabelledField(list, ui, x, top, w, "Name", "art-name", art.Name);
                Action("Style - " + art.Style, "art:style");
                Action(art.Fixed ? "Pinned to view" : "Pin to view", "art:fixed", art.Fixed);
            }
            if (art == ui.Pen && ui.Eraser)
                return LabelledField(list, ui, x, top, w, "Eraser radius (1-60)", "art-reach", FormatNumber(ui.EraserRadius));
            if (art.IsStroke || art.Style == "ink")
            {
                top = LabelledField(list, ui, x, top, w, "Colour (hex)", "art-color", art.Color);
                string[] colors = { "#382718", "#ba362a", "#d88024", "#267247", "#2360a6", "#7c488d", "#ffffff" };
                top -= 45;
                for (int i = 0; i < colors.Length; i++)
                    list.Add(new SheetElement { Kind = SheetElement.Kinds.Swatch, Text = colors[i], Action = "tint:" + colors[i],
                        Rect = new SheetRect(x+i*w/colors.Length, top, w/colors.Length-6, 40) });
                top -= 12;
            }
            if (art.IsStroke)
            {
                top = LabelledField(list, ui, x, top, w, "Thickness (1-40)", "art-width", FormatNumber(art.Width));
                if (!art.Locked)
                {
                    top -= 40;
                    var wSlider = Button(new SheetRect(x, top, w, 40), "", "thickness");
                    wSlider.Fraction = (float)((art.Width - 1) / 39.0);
                    list.Add(wSlider);
                    top -= 10;
                }
            }
            top = LabelledField(list, ui, x, top, w, "Opacity (%)", "art-opacity", FormatNumber(art.Opacity));
            if (!art.Locked)
            {
                top -= 40;
                var slider = Button(new SheetRect(x, top, w, 40), "", "opacity");
                slider.Fraction = (float)(art.Opacity / 100);
                list.Add(slider);
                top -= 10;
            }
            if (art.IsStroke)
            {
                var brush = Brush.Find(art.Style);
                top -= 82;
                var preview = Button(new SheetRect(x, top, w, 82), "Brush - " + (brush?.Name ?? art.Style), null);
                preview.Frameless = true;
                preview.Sample = art;
                list.Add(preview);
                top -= 10;
                if (!art.Locked) return BrushLibrary(list, ui, art, x, top, w);
            }
            if (!art.IsStroke)
            {
                top = LabelledField(list, ui, x, top, w, "Rotation (degrees)", "art-rotation", FormatNumber(art.Rotation));
                Action("Duplicate image", "art:copy");
            }
            return top;
        }

        private static float NoteInspector(List<SheetElement> list, ChartData chart, ChartUiState ui, ChartNote note, float x, float top, float w)
        {
            top = InspectorHeading(list, chart, x, top, w, "Selected note", "Note", note.Locked);
            top = LabelledField(list, ui, x, top, w, "Name", "name", note.Name, "Optional");
            Choice(list, ui, x, top, (w - 14) / 2, "Size", SizeLabel(note.Size), "size");
            top = Choice(list, ui, x + (w - 14) / 2 + 14, top, (w - 14) / 2, "Colour", ColorLabel(note.Color), "note-color");
            if (!HideCoordinates) top = Pair(list, ui, x, top, w, "Latitude", "lat", FormatDegrees(note.Lat), "Longitude", "lon", FormatDegrees(note.Lon));
            top = Pair(list, ui, x, top, w, "Day", "day", note.Day, "Time", "time", note.Time);
            list.Add(Button(new SheetRect(x, top - ButtonHeight, w, ButtonHeight), "Open note", "open-note"));
            return top - ButtonHeight - 12;
        }

        private static float DrInspector(List<SheetElement> list, ChartData chart, ChartUiState ui, ChartDr position, float x, float top, float w)
        {
            top = InspectorHeading(list, chart, x, top, w, "Dead reckoning", "DR position", false, lockable: false);
            top = LabelledField(list, ui, x, top, w, "Name", "name", position.Label, "Optional");
            var detail = new List<string>
            {
                FormatBearing(position.Course) + " at " + FormatNumber(position.SpeedKn) + " kn for " + FormatDuration(position.Hours),
                FormatNm(position.SpeedKn * position.Hours) + " nm from " + (position.FromLabel.Length > 0 ? position.FromLabel : "the start"),
                "May be off by " + FormatNm(position.SigmaNm) + " nm (" + FormatNumber(position.Percent) + "%)"
            };
            if (position.T != null) detail.Add(char.ToUpperInvariant(ChartGeometry.FormatGameTime(position.T)[0]) + ChartGeometry.FormatGameTime(position.T).Substring(1));
            top = Lines(list, x, top, w, detail);
            list.Add(Button(new SheetRect(x, top - ButtonHeight, w, ButtonHeight), "Start dead reckoning here", "reckon-from"));
            return top - ButtonHeight - 12;
        }

        // --- Dead reckoning panel (dead-reckoning-panel.mjs), shown while its tool is on.

        /// <summary>Where the next DR position starts: the point picked, or the latest DR position.</summary>
        public static DrStart ReckoningStart(ChartData chart, ChartUiState ui)
        {
            if (ui.DrPicked != null) return ui.DrPicked;
            ChartTrackPoint latestTrack = null;
            for (int i = chart.Track.Count - 1; i >= 0; i--)
                if (chart.Track[i].Source == "voyage" || chart.Track[i].Source == "manual" || chart.Track[i].Source == "plotted") { latestTrack = chart.Track[i]; break; }
            ChartDr latestDr = null;
            foreach (var position in chart.DrPositions)
                if (latestDr == null || position.T == null || latestDr.T == null || position.T >= latestDr.T) latestDr = position;
            if (latestTrack != null && (latestDr == null || !latestDr.T.HasValue || (latestTrack.HasTime && latestTrack.T.Value >= latestDr.T.Value)))
            {
                string when = latestTrack.HasTime ? ", " + ChartGeometry.FormatGameTime(latestTrack.T) : "";
                return new DrStart { Lat = latestTrack.Lat, Lon = latestTrack.Lon, T = latestTrack.T, Label = "Your latest recorded position" + when };
            }
            if (latestDr == null) return null;
            string drWhen = latestDr.T != null ? ", " + ChartGeometry.FormatGameTime(latestDr.T) : "";
            return new DrStart { Lat = latestDr.Lat, Lon = latestDr.Lon, SigmaNm = latestDr.SigmaNm, T = latestDr.T, Label = "Your latest DR position" + drWhen };
        }

        public static string TrackWindFrom(ChartTrackPoint pt) => pt.WindDeg.HasValue
            ? ChartGeometry.FormatDirection(ChartVoyage.NormalizeDeg(pt.WindDeg.Value + 180)) : "";

        private static float TrackInspector(List<SheetElement> list, ChartData chart, ChartUiState ui, ChartTrackPoint pt, float x, float top, float w)
        {
            string title = pt.Source == "plotted" ? "Plotted position" : pt.Source == "manual" ? "Manual position" : pt.IsManual ? "Recorded mark" : "Recorded position";
            top = InspectorHeading(list, chart, x, top, w, "Track", title, pt.Locked);
            var lines = new List<string>();
            if (chart.Selection.Count > 1)
            {
                var points = chart.SelectedTrack();
                if (points.Count == chart.Selection.Count)
                {
                    var stats = ChartVoyage.SailedStats(points);
                    lines.Add(FormatNm(stats.DistanceNm) + " nm sailed");
                    if (stats.AverageKn.HasValue) lines.Add($"{stats.MovingHours:0.##} h · {stats.AverageKn:0.##} kn average");
                    top = LabelledField(list, ui, x, top, w, "Maximum deviation, nm", "route-tolerance", ui.RouteTolerance);
                    Action("Save route", "track-route");
                    if (chart.CanConnect(points)) Action("Connect track", "track-connect");
                    return Lines(list, x, top, w, lines.ToArray());
                }
            }
            void Action(string titleText, string verb)
            {
                list.Add(Button(new SheetRect(x, top - ButtonHeight, w, ButtonHeight), titleText, verb));
                top -= ButtonHeight + 6;
            }
            top = LabelledField(list, ui, x, top, w, "Label", "name", pt.Name);
            if (!HideCoordinates) top = Pair(list, ui, x, top, w, "Latitude", "lat", FormatDegrees(pt.Lat), "Longitude", "lon", FormatDegrees(pt.Lon));
            top = Pair(list, ui, x, top, w, "Day", "day", pt.Day, "Time", "time", pt.Time);
            top = LabelledField(list, ui, x, top, w, "Wind from", "track-wind", TrackWindFrom(pt));
            if (pt.JoinPrevious) Action("Remove connection", "track-split");
            if (pt.Boat.Length > 0) lines.Add("Boat: " + pt.Boat);
            if (pt.Knots.HasValue || pt.Course.HasValue)
            {
                string sp = pt.Knots.HasValue ? "Spd: " + FormatNumber(pt.Knots.Value) + " kn" : "";
                string co = pt.Course.HasValue ? FormatBearing(pt.Course.Value) : "";
                lines.Add(sp.Length > 0 && co.Length > 0 ? sp + " · " + co : sp + co);
            }
            if (pt.WindDeg.HasValue)
            {
                string wk = pt.WindKnots.HasValue ? " · " + FormatNumber(pt.WindKnots.Value) + " kn" : "";
                lines.Add("Wind: " + ChartGeometry.FormatDirection(pt.WindDeg.Value) + wk);
            }
            if (pt.Hull.HasValue) lines.Add("Hull damage: " + FormatNumber(pt.Hull.Value) + "%");
            top = Lines(list, x, top, w, lines.ToArray());
            if (chart.Comparisons.Count > 0 && pt.Source == "voyage" && pt.HasTime)
            {
                bool isStart = chart.CompareStartId == pt.Id;
                list.Add(Button(new SheetRect(x, top - ButtonHeight, w, ButtonHeight), isStart ? "Elapsed time starts here" : "Count elapsed time from here", "voyage-compare-start", isStart));
                top -= ButtonHeight + 10;
            }
            return top;
        }

        private static float FixInspector(List<SheetElement> list, ChartData chart, ChartUiState ui, ChartNavigatorFix fix, float x, float top, float w)
        {
            string subtitle = fix.Session.Length > 0 ? fix.Session + " · " + fix.Tool : fix.Tool;
            top = InspectorHeading(list, chart, x, top, w, "Navigator fix", subtitle, false, lockable: false);
            if (chart.SelectedFixes().Count == chart.Selection.Count && chart.Selection.Count > 0)
            {
                if (chart.Selection.Count > 1)
                    top = Lines(list, x, top, w, new[] { chart.FixOverlap(out _, out _) ? "Shared area highlighted" : "No shared area" });
                list.Add(Button(new SheetRect(x, top - ButtonHeight, w, ButtonHeight), ui.PlottingFixes ? "Click the chart to plot" : "Plot location", "plot-fixes"));
                top -= ButtonHeight + 6;
            }
            var lines = new List<string>();
            if (!HideCoordinates)
            {
                if (fix.HasLat) lines.Add("Latitude: " + Math.Abs(fix.FixLat.Value).ToString("0.00", CultureInfo.InvariantCulture) + "° " + (fix.FixLat.Value < 0 ? "S" : "N"));
                if (fix.HasLon) lines.Add("Longitude: " + Math.Abs(fix.FixLon.Value).ToString("0.00", CultureInfo.InvariantCulture) + "° " + (fix.FixLon.Value < 0 ? "W" : "E"));
            }
            lines.Add("Error: ±" + FormatNumber(fix.Error) + "°");
            if (fix.Day.Length > 0 || fix.Time.Length > 0) lines.Add((fix.Day.Length > 0 ? "Day " + fix.Day : "") + (fix.Time.Length > 0 ? " · " + fix.Time : ""));
            if (fix.Navigator.Length > 0) lines.Add("Navigator: " + fix.Navigator);
            if (fix.Boat.Length > 0) lines.Add("Boat: " + fix.Boat);
            top = Lines(list, x, top, w, lines.ToArray());
            var showLabel = Check("Show label", "fix-label", fix.ShowLabel);
            showLabel.Rect = new SheetRect(x, top - Row, w, Row);
            list.Add(showLabel);
            top -= Row + 6;
            return top;
        }

        private static float LegInspector(List<SheetElement> list, ChartData chart, ChartUiState ui, ChartNavigatorLeg leg, float x, float top, float w)
        {
            top = InspectorHeading(list, chart, x, top, w, "Navigator's track", "Dead reckoning leg", false, lockable: false);
            top = LabelledField(list, ui, x, top, w, "Name", "name", leg.Name);
            var lines = new List<string>();
            if (leg.Day.Length > 0 || leg.Time.Length > 0) lines.Add((leg.Day.Length > 0 ? "Day " + leg.Day : "") + (leg.Time.Length > 0 ? " · " + leg.Time : ""));
            lines.Add(FormatBearing(leg.Heading) + " · " + FormatNumber(leg.Knots) + " kn");
            lines.Add("Sailed: " + leg.Hours.ToString("0.##", CultureInfo.InvariantCulture) + " h" + (HideDistances ? "" : " · " + FormatNm(leg.Knots * leg.Hours) + " nm"));
            if (!HideCoordinates) lines.Add("Ends: " + FormatDegrees(leg.Lat) + ", " + FormatDegrees(leg.Lon));
            if (leg.Navigator.Length > 0) lines.Add("Navigator: " + leg.Navigator);
            return Lines(list, x, top, w, lines.ToArray());
        }

        private static float DrPanel(List<SheetElement> list, ChartData chart, ChartUiState ui, float x, float top, float w)
        {
            list.Add(Text(x, top, w, "Dead reckoning", TitleText, Ink.Text));
            top -= TitleText * 1.3f + 4;
            top = Lines(list, x, top, w, new[] { "Find where you are now from a previous position, your compass course, chip log speed and time sailed." }, HintText, Ink.Muted);
            list.Add(Text(x, top, w, "Starting position", SmallText, Ink.Muted));
            top -= SmallText * 1.3f + 2;
            var start = ReckoningStart(chart, ui);
            top = Lines(list, x, top, w, new[] { start != null ? start.Label : "No position yet. Click the chart to choose where you are." });
            if (ui.DrPicked != null && chart.DrPositions.Count > 0)
            {
                list.Add(Button(new SheetRect(x, top - ButtonHeight, w, ButtonHeight), "Use your latest position", "dr-latest"));
                top -= ButtonHeight + 12;
            }
            top = Pair(list, ui, x, top, w, "Course", "dr-course", ui.DrCourse, "Speed, knots", "dr-speed", ui.DrSpeed);
            top = Pair(list, ui, x, top, w, "Hours sailed", "dr-hours", ui.DrHours, "Error, %", "dr-percent", ui.DrPercent);
            top = Pair(list, ui, x, top, w, "Start day", "dr-day", ui.DrDay, "Start time", "dr-time", ui.DrTime);
            list.Add(Button(new SheetRect(x, top - ButtonHeight, w, ButtonHeight), "Plot DR position", "dr-plot"));
            top -= ButtonHeight + 10;
            if (ui.DrMessage != null) top = Lines(list, x, top, w, new[] { ui.DrMessage }, HintText, Ink.Accent);
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Fill, Rect = new SheetRect(x, top, w, 2), Ink = Ink.Shade });
            return top - 14;
        }

        // --- Route summary: desktop's floating panel over the map while a route is being plotted.

        private static ChartSavedRoute SelectedSavedRoute(ChartData chart)
        {
            if (chart.PrimaryItem is ChartSavedRoute saved) return saved;
            if (chart.PrimaryItem is ChartRoutePoint point) return chart.SavedRouteOf(point);
            return null;
        }

        public static bool RouteSummaryShown(ChartData chart, ChartUiState ui) =>
            chart.Layer("routes") && (SelectedSavedRoute(chart) != null || chart.Route.Count > 0 || (ui.Tool == "route" && ui.ExtendingRoute == null));

        private static void FollowConfirmOverlay(List<SheetElement> list, ChartData chart)
        {
            var map = Map(chart);
            float w = Math.Min(740, map.W - 40), h = 340;
            var box = new SheetRect(map.CenterX - w / 2, map.CenterY - h / 2, w, h);
            int start = list.Count;
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Fill, Rect = box, Ink = Ink.Sheet });
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Frame, Rect = box, Ink = Ink.Line });
            float x = box.X + 24, iw = w - 48, top = box.Top - 24;
            list.Add(Text(x, top, iw, "Follow live (Voyage Recorder)", TitleText, Ink.Text));
            top -= TitleText * 1.3f + 14;
            top = Lines(list, x, top, iw, new[]
            {
                "Import previous positions from this save slot onto the chart, or only record new positions from now on?"
            }, SmallText, Ink.Muted);
            float gap = 12, cancelW = 130, actionW = (iw - cancelW - gap * 2) / 2;
            float by = box.Y + 24;
            list.Add(Button(new SheetRect(x, by, actionW, ButtonHeight), "Import previous", "voyage-follow-import"));
            list.Add(Button(new SheetRect(x + actionW + gap, by, actionW, ButtonHeight), "Start from now", "voyage-follow-live-only"));
            list.Add(Button(new SheetRect(x + (actionW + gap) * 2, by, cancelW, ButtonHeight), "Cancel", "voyage-follow-cancel"));
            for (int i = start; i < list.Count; i++) list[i].Overlay = true;
        }

        private static List<string> WindSummaryLines(ChartWinds.WindAnalysis analysis)
        {
            var lines = new List<string>();
            if (analysis.Mode == "trade")
            {
                if (analysis.Zones.Count == 0)
                {
                    lines.Add("No prevailing trade wind along this leg.");
                    return lines;
                }
                foreach (var z in analysis.Zones)
                    lines.Add(HideDistances
                        ? $"From {z.FromCompass} ({z.Pct}%)"
                        : $"From {z.FromCompass}  {FormatNm(z.Nm)} nm ({z.Pct}%)");
                if (analysis.NoWindPct > 0) lines.Add($"No prevailing wind ({analysis.NoWindPct}%)");
                return lines;
            }
            if (analysis.CoveredNm <= 1e-9)
            {
                lines.Add("Outside Climate wind coverage.");
                return lines;
            }
            if (!string.IsNullOrEmpty(analysis.AvgFromCompass)) lines.Add("Avg from " + analysis.AvgFromCompass);
            if (analysis.AvgSpeedKn.HasValue) lines.Add("Est. " + analysis.AvgSpeedKn.Value.ToString("0.0", CultureInfo.InvariantCulture) + " kn");
            if (analysis.OutsideCoveragePct > 0) lines.Add(analysis.OutsideCoveragePct + "% outside coverage");
            return lines;
        }

        private static float WindBreakdownHeight(ChartWinds.WindAnalysis analysis, float w, string heading = null)
        {
            float h = HintText * 1.3f + 2;
            bool hasSub = !string.IsNullOrEmpty(heading) || (analysis.Mode == "climate" && !string.IsNullOrEmpty(analysis.SeasonLabel));
            if (hasSub) h += (HintText * 0.85f) * 1.3f + 2;
            foreach (var line in WindSummaryLines(analysis))
                h += Wrap(line, w, HintText).Count * (HintText * 1.3f + 2);
            if (analysis.CoveredNm > 1e-9) h += 60;
            return h + 12;
        }

        private static float WindBreakdown(List<SheetElement> list, ChartWinds.WindAnalysis analysis, float x, float top, float w, string heading = null)
        {
            string title = !string.IsNullOrEmpty(heading) ? heading : (analysis.Mode == "climate" ? "Climate winds" : "Trade winds");
            string sub = !string.IsNullOrEmpty(heading)
                ? (analysis.Mode == "climate" ? (string.IsNullOrEmpty(analysis.SeasonLabel) ? "Climate winds" : "Climate winds - " + analysis.SeasonLabel) : "Trade winds")
                : (analysis.Mode == "climate" ? analysis.SeasonLabel : "");
            list.Add(Text(x, top, w, title, HintText, Ink.Accent));
            top -= HintText * 1.3f + 2;
            if (!string.IsNullOrEmpty(sub))
            {
                float subSize = HintText * 0.85f;
                list.Add(Text(x, top, w, sub, subSize, Ink.Muted));
                top -= subSize * 1.3f + 2;
            }
            top = Lines(list, x, top, w, WindSummaryLines(analysis), HintText, Ink.Text);
            if (analysis.CoveredNm > 1e-9)
            {
                float colW = (w - 12) / 3f;
                float boxH = 50;
                var sectors = new[] { ("Downwind", analysis.DownwindPct), ("Crosswind", analysis.CrosswindPct), ("Upwind", analysis.UpwindPct) };
                for (int i = 0; i < 3; i++)
                {
                    var box = new SheetRect(x + i * (colW + 6), top - boxH, colW, boxH);
                    list.Add(new SheetElement { Kind = SheetElement.Kinds.Fill, Rect = box, Ink = Ink.Wash });
                    list.Add(new SheetElement { Kind = SheetElement.Kinds.Text, Rect = new SheetRect(box.X, box.Y + boxH * 0.48f, box.W, boxH * 0.46f), Text = sectors[i].Item1, Size = HintText * 0.72f, Ink = Ink.Muted, Center = true });
                    list.Add(new SheetElement { Kind = SheetElement.Kinds.Text, Rect = new SheetRect(box.X, box.Y + 4, box.W, boxH * 0.46f), Text = sectors[i].Item2 + "%", Size = HintText * 0.9f, Ink = Ink.Text, Center = true });
                }
                top -= boxH + 10;
            }
            return top;
        }

        private static float MapOverlayLeft(ChartData chart, ChartUiState ui) =>
            Math.Max(Map(chart).X, (chart.LeftOpen ? LeftFor(ui).Right : (ToolbarHorizontal ? Margin : RailFor(ui).Right)) + Gap);

        private static void RouteSummary(List<SheetElement> list, ChartData chart, ChartUiState ui)
        {
            if (!RouteSummaryShown(chart, ui) || ui.LibraryOpen || ui.BoatsOpen || ui.CompareOpen) return;
            var map = Map(chart);
            var saved = SelectedSavedRoute(chart);
            var points = saved != null ? saved.Points : chart.Route;
            var routeWind = points.Count >= 2 ? ChartWinds.AnalyzeRoute(PointsOf(points), chart) : null;
            float w = 360;
            float iw = w - 28;
            float windHeight = routeWind != null ? WindBreakdownHeight(routeWind, iw) + 4 : 0;
            int rows = HideTimeReadouts ? 1 : 3;
            float buttonsHeight = saved == null ? ButtonHeight + 8 : 0;
            float h = rows * Row + buttonsHeight + 22 + windHeight;
            var box = new SheetRect(MapOverlayLeft(chart, ui) + 14, map.Y + 14, w, h);
            int start = list.Count;
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Fill, Rect = box, Ink = Ink.Sheet });
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Frame, Rect = box, Ink = Ink.Line });
            float x = box.X + 14, top = box.Top - 8;
            double nm = ChartGeometry.TotalNm(PointsOf(points));
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Text, Rect = new SheetRect(x, top - Row, iw, Row), Text = saved != null ? saved.Name : "Route", Size = SmallText, Ink = Ink.Muted, Center = false });
            list[list.Count - 1].Rect = new SheetRect(x, top - Row / 2 - SmallText * 0.65f, iw, SmallText * 1.3f);
            if (!HideDistances)
                list.Add(new SheetElement { Kind = SheetElement.Kinds.Text, Rect = new SheetRect(x, top - Row, iw, Row), Text = FormatNm(nm) + " nm", Size = SmallText, Ink = Ink.Text, Right = true });
            top -= Row;
            float half = (iw - 14) / 2;
            if (!HideTimeReadouts)
            {
                list.Add(new SheetElement { Kind = SheetElement.Kinds.Text, Rect = new SheetRect(x, top - Row / 2 - SmallText * 0.65f, half, SmallText * 1.3f), Text = "Speed kn", Size = SmallText, Ink = Ink.Muted });
                list.Add(Field(ui, new SheetRect(x + half + 14, top - Row + 4, half, Row - 8), "route-speed", FormatNumber(chart.SpeedKn), false));
                top -= Row;
                list.Add(new SheetElement { Kind = SheetElement.Kinds.Text, Rect = new SheetRect(x, top - Row / 2 - SmallText * 0.65f, half, SmallText * 1.3f), Text = "Passage", Size = SmallText, Ink = Ink.Muted });
                list.Add(new SheetElement { Kind = SheetElement.Kinds.Text, Rect = new SheetRect(x, top - Row, iw, Row), Text = FormatDuration(nm / chart.SpeedKn), Size = SmallText, Ink = Ink.Text, Right = true });
                top -= Row;
            }
            if (routeWind != null) top = WindBreakdown(list, routeWind, x, top - 4, iw);
            if (saved == null)
            {
                top -= 8;
                list.Add(Button(new SheetRect(x, top - ButtonHeight, half, ButtonHeight), "Save", chart.Route.Count > 0 ? "save-route" : null));
                list.Add(Button(new SheetRect(x + half + 14, top - ButtonHeight, half, ButtonHeight), "Clear", chart.Route.Count > 0 ? "clear-route" : null));
            }
            for (int i = start; i < list.Count; i++) list[i].Overlay = true;
        }

        // --- Note popout: desktop's note beside its icon, with the note's name and its text.

        public static SheetRect NoteBox(ChartData chart, ChartItem item)
        {
            var map = Map(chart);
            chart.ToSheet(map, item.Lon, item.Lat, out double px, out double py);
            float w = 500, h = 400;
            float x = (float)px + 34, y = (float)py - h / 2;
            if (x + w > map.Right - 10) x = (float)px - 34 - w;
            x = Math.Max(map.X + 10, Math.Min(x, map.Right - 10 - w));
            y = Math.Max(map.Y + 10, Math.Min(y, map.Top - 10 - h));
            return new SheetRect(x, y, w, h);
        }

        private static void NotePopout(List<SheetElement> list, ChartData chart, ChartUiState ui)
        {
            var item = chart.Item(ui.OpenNote);
            if (!(item is ChartNote) && !(item is ChartFeature) || ui.LibraryOpen || ui.BoatsOpen || ui.CompareOpen) return;
            var box = NoteBox(chart, item);
            int start = list.Count;
            // A coloured note opens on paper of its colour.
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Fill, Rect = box, Ink = NoteInk((item as ChartNote)?.Color) });
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Frame, Rect = box, Ink = Ink.Line });
            float x = box.X + 14, w = box.W - 28, top = box.Top - 14;
            string title = item is ChartNote n ? n.Name : ((ChartFeature)item).Name;
            // A note: its title, its colour beside it, then Close. An encounter: its title and Close, with what was
            // encountered on a row of its own under them.
            bool isNote = item is ChartNote;
            float choice = isNote ? 120 : 0, titleWidth = w - 116 - 10 - (isNote ? choice + 10 : 0);
            list.Add(Field(ui, new SheetRect(x, top - ButtonHeight, titleWidth, ButtonHeight), "note-title", title, false, "Note"));
            if (isNote)
                list.Add(Button(new SheetRect(x + titleWidth + 10, top - ButtonHeight, choice, ButtonHeight), ColorLabel(((ChartNote)item).Color),
                    "dropdown:popout-color", ui.OpenDropdown == "popout-color"));
            list.Add(Button(new SheetRect(x + w - 116, top - ButtonHeight, 116, ButtonHeight), "Close", "close-note"));
            top -= ButtonHeight + 12;
            if (!isNote)
            {
                list.Add(Button(new SheetRect(x, top - ButtonHeight, w, ButtonHeight), ChartIcons.Label(((ChartFeature)item).Icon) ?? "Location",
                    "dropdown:note-icon", ui.OpenDropdown == "note-icon"));
                top -= ButtonHeight + 12;
            }
            string text = item is ChartNote note ? note.Text : ((ChartFeature)item).Notes;
            list.Add(Field(ui, new SheetRect(x, box.Y + 14, w, top - box.Y - 14), "note-text", ui.OpenDropdown == "popout-color" || ui.OpenDropdown == "note-icon" ? "" : text, true));
            for (int i = start; i < list.Count; i++) list[i].Overlay = true;
        }

        // --- Chart items: desktop's list of everything on the chart.

        /// <summary>How an item is named in the chart items list and its inspector.</summary>
        public static string ItemName(ChartData chart, ChartItem item)
        {
            switch (item)
            {
                case ChartFeature f:
                    if (f.Name.Length > 0) return f.Name;
                    return f.IsArea ? "Rough area" : f.IsEncounter ? ChartIcons.Label(f.Icon) : "Unnamed location";
                case ChartRoutePoint p:
                    if (p.Name.Length > 0) return p.Name;
                    var points = chart.Route.Contains(p) ? chart.Route : chart.SavedRouteOf(p)?.Points;
                    return "Waypoint " + ((points?.IndexOf(p) ?? 0) + 1);
                case ChartSavedRoute r: return r.Name;
                case ChartLine l: return ColorLabel(l.Color) + " line";
                case ChartMeasure _: return "Measure line";
                case ChartWind w: return w.Label.Length > 0 ? w.Label : "Wind toward " + ChartGeometry.FormatDirection(w.Bearing);
                case ChartSearch s: return s.Label.Length > 0 ? s.Label : "Search area";
                case ChartArt a: return a.GroupId != null ? a.Name : a.IsStroke ? "Stroke " + a.Color : a.Name.Length > 0 ? a.Name : "Artwork";
                case ChartNote n:
                    if (n.Name.Length > 0) return n.Name;
                    string first = n.Text.Split('\n')[0].Trim();
                    return first.Length > 0 ? first : "Note";
                case ChartDr d: return d.Label.Length > 0 ? d.Label : "DR position";
                case ChartTrackPoint tp: return !string.IsNullOrEmpty(tp.Name) ? tp.Name : tp.Source == "plotted" ? "Plotted position" : tp.Source == "manual" ? "Manual position" : tp.Day.Length > 0 ? "Mark · Day " + tp.Day : "Recorded mark";
                case ChartNavigatorFix fix: return fix.Session.Length > 0 ? "Fix · " + fix.Session : "Fix · " + fix.Tool + (fix.Day.Length > 0 ? " D-" + fix.Day : "");
                case ChartNavigatorLeg leg: return leg.Name.Length > 0 ? leg.Name : "Leg · D-" + leg.Day + " " + leg.Time;
                default: return "";
            }
        }

        /// <summary>The list's groups by item kind, named and ordered as on desktop. The hidden group comes last.</summary>
        private static readonly KeyValuePair<string, string>[] ItemGroups =
        {
            Group("feature", "Locations"), Group("route", "Waypoints"), Group("saved-route", "Saved routes"), Group("search", "Search areas"),
            Group("measure", "Measure line"), Group("line", "Kept lines"), Group("wind", "Wind"), Group("dr", "Dead reckoning"),
            Group("note", "Notes"), Group("art", "Artwork"), Group("stroke", "Drawings"), Group("fix", "Navigator fixes"),
            Group("leg", "Navigator's track"), Group("track", "Track positions"), Group("hidden", "Hidden from list")
        };

        private static KeyValuePair<string, string> Group(string id, string label) => new KeyValuePair<string, string>(id, label);

        /// <summary>A row of the chart items list: a group's heading, which has no item ID, or an item.</summary>
        public struct ItemRow
        {
            public string Id, Text, Action;
            /// <summary>How many items a heading's group holds.</summary>
            public int Count;
        }

        public const string SortOldest = "Oldest first", SortNewest = "Newest first", SortNames = "A to Z";
        public static readonly string[] ItemSorts = { SortOldest, SortNames, SortNewest };

        /// <summary>Names in alphabetical order, with numbers in them counted: Waypoint 2 before Waypoint 10.</summary>
        private static int CompareNames(string a, string b)
        {
            int i = 0, j = 0;
            while (i < a.Length && j < b.Length)
            {
                int from = i, other = j;
                bool digits = char.IsDigit(a[i]);
                if (digits != char.IsDigit(b[j])) break;
                while (i < a.Length && char.IsDigit(a[i]) == digits) i++;
                while (j < b.Length && char.IsDigit(b[j]) == digits) j++;
                string x = a.Substring(from, i - from), y = b.Substring(other, j - other);
                if (digits)
                {
                    x = x.TrimStart('0'); y = y.TrimStart('0');
                    if (x.Length != y.Length) return x.Length - y.Length;
                }
                int order = string.Compare(x, y, StringComparison.CurrentCultureIgnoreCase);
                if (order != 0) return order;
            }
            return string.Compare(a.Substring(i), b.Substring(j), StringComparison.CurrentCultureIgnoreCase);
        }

        public static List<ItemRow> ItemRows(ChartData chart, ChartUiState ui)
        {
            var groups = new Dictionary<string, List<ItemRow>>();
            string search = ui.ItemsSearch.Trim();
            foreach (var item in ListedItems(chart))
            {
                if (ui.ItemsFilter != "all" && (!(item is ChartArt art) || art.Layer != ui.ItemsFilter)) continue;
                string name = ItemName(chart, item);
                if (search.Length > 0 && name.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0) continue;
                string group = item.Unlisted ? "hidden" : chart.KindOf(item);
                if (!groups.TryGetValue(group, out var members)) groups[group] = members = new List<ItemRow>();
                members.Add(new ItemRow { Id = item.Id, Text = name, Action = "item:" + item.Id });
            }
            var rows = new List<ItemRow>();
            foreach (var group in ItemGroups)
            {
                if (!groups.TryGetValue(group.Key, out var members)) continue;
                // Items are kept in the order they were added.
                if (ui.ItemsSort == SortNewest) members.Reverse();
                else if (ui.ItemsSort == SortNames)
                    members = members.OrderBy(m => m.Text, Comparer<string>.Create(CompareNames)).ToList();
                // Searching opens every group with a match, and filtering opens the filtered group.
                bool forced = search.Length > 0 || ui.ItemsFilter != "all" && group.Key != "hidden";
                bool open = forced || !ui.CollapsedGroups.Contains(group.Key);
                rows.Add(new ItemRow { Text = (open ? "- " : "+ ") + group.Value, Count = members.Count, Action = forced ? null : "items-group:" + group.Key });
                if (open) rows.AddRange(members);
            }
            return rows;
        }

        /// <summary>
        /// A click on an item's row: alone it selects the item, with Ctrl it adds or removes it, and with Shift it
        /// selects the rows from the last one clicked.
        /// </summary>
        public static void SelectRow(ChartData chart, ChartUiState ui, string id, bool shift, bool ctrl)
        {
            if (shift)
            {
                string anchor = ui.ItemsAnchor != null && chart.IsSelected(ui.ItemsAnchor) ? ui.ItemsAnchor : chart.PrimaryId;
                var rows = ItemRows(chart, ui).FindAll(r => r.Id != null);
                // A grouped drawing's row stands for whichever of its strokes was picked on the chart.
                string group = (chart.Item(anchor) as ChartArt)?.GroupId;
                int from = rows.FindIndex(r => r.Id == anchor || group != null && (chart.Item(r.Id) as ChartArt)?.GroupId == group), to = rows.FindIndex(r => r.Id == id);
                if (anchor != null && from >= 0 && to >= 0)
                {
                    chart.Select(null, false);
                    // The clicked row goes last, as the one the inspector shows.
                    for (int i = from; i != to; i += Math.Sign(to - from)) chart.Select(rows[i].Id, true);
                    chart.Select(id, true);
                    ui.ItemsAnchor = anchor;
                    return;
                }
            }
            chart.Select(id, ctrl);
            ui.ItemsAnchor = id;
        }

        /// <summary>Every item the list shows; a saved route stands for its own waypoints, and automatic track points stay off the list.</summary>
        private static IEnumerable<ChartItem> ListedItems(ChartData chart)
        {
            var groups = new HashSet<string>();
            foreach (var item in chart.AllItems())
            {
                if (item is ChartArt part && part.GroupId != null && !groups.Add(part.GroupId)) continue;
                if (chart.IsListed(item)) yield return item;
            }
        }

        private const float ItemsHeader = 220 + 2 * (ButtonHeight + 8);

        public static SheetRect ItemsList => new SheetRect(Right.X + 18, Right.Y + 16, Right.W - 36, Right.H - ItemsHeader - 32);

        public static int ItemsRows => Math.Max(1, (int)(ItemsList.H / Row));

        private static void ItemsPanel(List<SheetElement> list, ChartData chart, ChartUiState ui)
        {
            var panel = Right;
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Fill, Rect = panel, Ink = Ink.ChartPaper });
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Frame, Rect = panel, Ink = Ink.Line });
            float x = panel.X + 18, w = panel.W - 36, top = panel.Top - 16;
            var items = ItemRows(chart, ui);
            int total = 0;
            foreach (var _ in ListedItems(chart)) total++;
            list.Add(Text(x, top, w, "Chart items", TitleText, Ink.Text));
            list.Add(new SheetElement
            {
                Kind = SheetElement.Kinds.Text, Rect = new SheetRect(x, top - TitleText * 1.3f, w, TitleText * 1.3f), Size = SmallText, Ink = Ink.Muted, Right = true,
                Text = total.ToString(CultureInfo.InvariantCulture)
            });
            top -= TitleText * 1.3f + 14;
            list.Add(Field(ui, new SheetRect(x, top - ButtonHeight, w, ButtonHeight), "items-search", ui.ItemsSearch, false, "Search..."));

            top -= ButtonHeight + 8;
            string filter = ui.ItemsFilter == "artwork" ? "Artwork" : ui.ItemsFilter == "drawings" ? "Drawings" : "All";
            string next = ui.ItemsFilter == "all" ? "artwork" : ui.ItemsFilter == "artwork" ? "drawings" : "all";
            list.Add(Button(new SheetRect(x, top - ButtonHeight, w, ButtonHeight), "Filter - " + filter, "items-filter:" + next));
            top -= ButtonHeight + 8;
            string sort = ItemSorts[(Array.IndexOf(ItemSorts, ui.ItemsSort) + 1) % ItemSorts.Length];
            list.Add(Button(new SheetRect(x, top - ButtonHeight, w, ButtonHeight), "Sort - " + ui.ItemsSort, "items-sort:" + sort));
            top -= ButtonHeight + 8;
            var selected = chart.SelectedListed();
            list.Add(Button(new SheetRect(x, top - ButtonHeight, w, ButtonHeight), selected.Count > 0 && selected.TrueForAll(i => i.Unlisted) ? "Show in list" : "Hide from list",
                selected.Count > 0 ? "items-hide" : null));

            var area = ItemsList;
            int rows = ItemsRows;
            ui.ItemsScroll = Math.Max(0, Math.Min(ui.ItemsScroll, items.Count - rows));
            ListScrollBar(list, area, ui.ItemsScroll, rows, items.Count);
            if (items.Count > rows) area.W -= ScrollBarWidth + 6;
            float y = area.Top;
            for (int i = ui.ItemsScroll; i < items.Count && i < ui.ItemsScroll + rows; i++)
            {
                var row = items[i];
                float indent = row.Id == null ? 0 : 20;
                list.Add(new SheetElement
                {
                    Kind = SheetElement.Kinds.Button, Rect = new SheetRect(area.X + indent, y - Row, area.W - indent, Row), Text = Fit(row.Text, area.W - indent - 28, SmallText),
                    Size = SmallText, Ink = row.Id == null ? Ink.Muted : Ink.Text, Frameless = true, On = row.Id != null && chart.IsSelected(row.Id), Action = row.Action
                });
                if (row.Id == null)
                {
                    float line = SmallText * 1.3f;
                    list.Add(new SheetElement
                    {
                        Kind = SheetElement.Kinds.Text, Rect = new SheetRect(area.X, y - (Row + line) / 2, area.W - 8, line), Size = SmallText, Ink = Ink.Muted, Right = true,
                        Text = row.Count.ToString(CultureInfo.InvariantCulture)
                    });
                }
                y -= Row;
            }
            if (items.Count == 0)
                list.Add(Text(area.X, area.Top, area.W, total == 0 ? "Nothing charted yet." : "No items match.", SmallText, Ink.Muted));
        }

        private static float LabelledField(List<SheetElement> list, ChartUiState ui, float x, float top, float w, string label, string field, string value, string placeholder = null)
        {
            list.Add(Text(x, top, w, label, SmallText, Ink.Muted));
            top -= SmallText * 1.3f + 4;
            list.Add(Field(ui, new SheetRect(x, top - ButtonHeight, w, ButtonHeight), field, value, multiline: false, placeholder: placeholder));
            return top - ButtonHeight - 12;
        }

        // --- Island library: desktop's island dialog, over the map. It applies to a selected location or search.

        /// <summary>The selected item the island and boat libraries apply to: a location or a search area.</summary>
        public static ChartItem LibraryTarget(ChartData chart) => chart.PrimaryItem is ChartFeature || chart.PrimaryItem is ChartSearch ? chart.PrimaryItem : null;

        public static string[] BoatIdsOf(ChartItem item) => item is ChartFeature f ? f.BoatIds : item is ChartSearch s ? s.BoatIds : new string[0];

        /// <summary>The island an item shows: a location's chosen or named island, a search's island being looked for.</summary>
        public static IslandCatalog.Island IslandOf(ChartItem item) =>
            item is ChartFeature f ? IslandCatalog.Shown(f) : item is ChartSearch s && s.ShowIsland ? IslandCatalog.Find(s.IslandId) ?? IslandCatalog.ByName(s.Label) : null;

        public static SheetRect LibraryBox(ChartData chart)
        {
            var map = Map(chart);
            return new SheetRect(map.X + 16, map.Y + 16, map.W - 32, map.H - 32);
        }

        private const float LibraryHeader = 300;

        public static SheetRect LibraryList(ChartData chart)
        {
            var box = LibraryBox(chart);
            return new SheetRect(box.X + 20, box.Y + 20 + ButtonHeight + 14, box.W - 40, box.H - LibraryHeader - ButtonHeight - 34);
        }

        public static List<IslandCatalog.Island> LibraryIslands(ChartUiState ui)
        {
            var found = new List<IslandCatalog.Island>();
            string search = ui.LibrarySearch.Trim();
            foreach (var island in IslandCatalog.All)
            {
                if (island.Secret && !ui.LibrarySecrets) continue;
                if (ui.LibraryRegion != null && island.Group != ui.LibraryRegion) continue;
                if (search.Length > 0 && island.Name.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0 &&
                    island.Group.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0) continue;
                found.Add(island);
            }
            return found;
        }

        public static List<string> Regions()
        {
            var regions = new List<string>();
            foreach (var island in IslandCatalog.All)
                if (!regions.Contains(island.Group)) regions.Add(island.Group);
            return regions;
        }

        public static int LibraryRows(ChartData chart) => Math.Max(1, (int)(LibraryList(chart).H / Row));

        private static void IslandLibrary(List<SheetElement> list, ChartData chart, ChartUiState ui)
        {
            var box = LibraryBox(chart);
            int start = list.Count;
            var target = LibraryTarget(chart);
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Fill, Rect = box, Ink = Ink.Sheet });
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Frame, Rect = box, Ink = Ink.Line });
            float x = box.X + 20, w = box.W - 40, top = box.Top - 16;
            list.Add(Text(x, top, w, "Island library", SmallText, Ink.Muted));
            top -= SmallText * 1.3f;
            list.Add(Text(x, top, w, "Choose an island outline", TitleText, Ink.Text));
            top -= TitleText * 1.3f + 6;
            if (target == null) list.Add(Text(x, top, w, "Select a location first to apply an outline.", SmallText, Ink.Muted));
            top -= SmallText * 1.3f + 8;
            float half = (w - 14) / 2;
            list.Add(Field(ui, new SheetRect(x, top - ButtonHeight, half, ButtonHeight), "search", ui.LibrarySearch, false, "Search islands"));
            list.Add(Button(new SheetRect(x + half + 14, top - ButtonHeight, half, ButtonHeight), Fit(ui.LibraryRegion ?? "All regions", half - 20, SmallText), "region"));
            top -= ButtonHeight + 8;
            list.Add(Check("Show secret islands", "secrets", ui.LibrarySecrets, new SheetRect(x, top - Row, w, Row)));

            var area = LibraryList(chart);
            var islands = LibraryIslands(ui);
            int rows = LibraryRows(chart);
            ui.LibraryScroll = Math.Max(0, Math.Min(ui.LibraryScroll, islands.Count - rows));
            ListScrollBar(list, area, ui.LibraryScroll, rows, islands.Count);
            if (islands.Count > rows) area.W -= ScrollBarWidth + 6;
            float y = area.Top;
            // The island the item shows, chosen or named after, as desktop marks it.
            string current = IslandOf(target)?.Id;
            for (int i = ui.LibraryScroll; i < islands.Count && i < ui.LibraryScroll + rows; i++)
            {
                var island = islands[i];
                var row = new SheetRect(area.X, y - Row, area.W, Row);
                list.Add(new SheetElement { Kind = SheetElement.Kinds.Button, Rect = row, Text = Fit(island.Name, area.W - 40 - MeasureText(island.Group ?? "", SmallText * 0.8f), SmallText), Size = SmallText, Action = target != null ? "island:" + island.Id : null, On = island.Id == current, Frameless = true, Ink = Ink.Text });
                list.Add(new SheetElement { Kind = SheetElement.Kinds.Text, Rect = new SheetRect(area.X, y - Row, area.W - 12, Row), Text = island.Group, Size = SmallText * 0.8f, Ink = Ink.Muted, Right = true });
                y -= Row;
            }
            if (islands.Count == 0) list.Add(Text(area.X, area.Top, area.W, "No islands match.", SmallText, Ink.Muted));
            list.Add(Button(new SheetRect(x, box.Y + 20, 260, ButtonHeight), "Use no outline", current != null ? "island:" : null));
            list.Add(Button(new SheetRect(box.Right - 20 - 140, box.Y + 20, 140, ButtonHeight), "Close", "library-close"));
            for (int i = start; i < list.Count; i++) list[i].Overlay = true;
        }

        // --- Boat library: desktop's boat dialog, over the map. Clicking a boat adds or removes it.

        private const float BoatRow = 64, BoatHeader = 250;

        public static SheetRect BoatList(ChartData chart)
        {
            var box = LibraryBox(chart);
            return new SheetRect(box.X + 20, box.Y + 20 + ButtonHeight + 14, box.W - 40, box.H - BoatHeader - ButtonHeight - 34);
        }

        public static List<BoatCatalog.Boat> LibraryBoats(ChartUiState ui)
        {
            var found = new List<BoatCatalog.Boat>();
            string search = ui.BoatSearch.Trim();
            foreach (var boat in BoatCatalog.All)
            {
                if (ui.BoatProvider != null && boat.Provider != ui.BoatProvider) continue;
                if (search.Length > 0 && (boat.Name + " " + boat.Provider + " " + boat.Size).IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0) continue;
                found.Add(boat);
            }
            return found;
        }

        public static int BoatRows(ChartData chart) => Math.Max(1, (int)(BoatList(chart).H / BoatRow));

        private static void BoatLibrary(List<SheetElement> list, ChartData chart, ChartUiState ui)
        {
            var box = LibraryBox(chart);
            int start = list.Count;
            var target = LibraryTarget(chart);
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Fill, Rect = box, Ink = Ink.Sheet });
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Frame, Rect = box, Ink = Ink.Line });
            float x = box.X + 20, w = box.W - 40, top = box.Top - 16;
            list.Add(Text(x, top, w, "Boat library", SmallText, Ink.Muted));
            top -= SmallText * 1.3f;
            list.Add(Text(x, top, w, target is ChartSearch ? "Mark boats at the search centre" : "Mark boats at this location", TitleText, Ink.Text));
            top -= TitleText * 1.3f + 6;
            string name = target != null ? ItemName(chart, target) : null;
            list.Add(Text(x, top, w, target == null ? "Select a location first, then choose the boats that are there."
                : Fit("Mark the boats currently at " + (target is ChartSearch ? "the centre of " + name : name) + ".", w, SmallText), SmallText, Ink.Muted));
            top -= SmallText * 1.3f + 8;
            float half = (w - 14) / 2;
            list.Add(Field(ui, new SheetRect(x, top - ButtonHeight, half, ButtonHeight), "boat-search", ui.BoatSearch, false, "Search boats"));
            list.Add(Button(new SheetRect(x + half + 14, top - ButtonHeight, half, ButtonHeight), ui.BoatProvider ?? "All sources", "boat-provider"));

            var area = BoatList(chart);
            var boats = LibraryBoats(ui);
            int rows = BoatRows(chart);
            ui.BoatScroll = Math.Max(0, Math.Min(ui.BoatScroll, boats.Count - rows));
            ListScrollBar(list, area, ui.BoatScroll, rows, boats.Count);
            if (boats.Count > rows) area.W -= ScrollBarWidth + 6;
            float y = area.Top;
            var current = BoatIdsOf(target);
            for (int i = ui.BoatScroll; i < boats.Count && i < ui.BoatScroll + rows; i++)
            {
                var boat = boats[i];
                var row = new SheetRect(area.X, y - BoatRow, area.W, BoatRow);
                list.Add(new SheetElement { Kind = SheetElement.Kinds.Button, Rect = row, Text = "", Size = SmallText, Frameless = true, On = Array.IndexOf(current, boat.Id) >= 0, Action = target != null ? "boat:" + boat.Id : null, Ink = Ink.Text });
                list.Add(new SheetElement { Kind = SheetElement.Kinds.Boat, Rect = new SheetRect(row.X + 10, row.Y + 8, 100, 48), Text = boat.Id, Ink = Ink.Text });
                // Name over source and size, so the two never run into each other when both side panels narrow the list.
                list.Add(new SheetElement { Kind = SheetElement.Kinds.Text, Rect = new SheetRect(row.X + 126, row.CenterY, row.W - 138, SmallText * 1.05f), Text = boat.Name, Size = SmallText, Ink = Ink.Text });
                list.Add(new SheetElement { Kind = SheetElement.Kinds.Text, Rect = new SheetRect(row.X + 126, row.CenterY - SmallText * 0.9f, row.W - 138, SmallText * 0.9f), Text = boat.Provider + " · " + boat.Size, Size = SmallText * 0.75f, Ink = Ink.Muted });
                y -= BoatRow;
            }
            if (boats.Count == 0) list.Add(Text(area.X, area.Top, area.W, "No boats match these filters.", SmallText, Ink.Muted));
            list.Add(Button(new SheetRect(x, box.Y + 20, 300, ButtonHeight), "Remove all boats", current.Length > 0 ? "boats-clear" : null));
            list.Add(Button(new SheetRect(box.Right - 20 - 140, box.Y + 20, 140, ButtonHeight), "Done", "boats-close"));
            for (int i = start; i < list.Count; i++) list[i].Overlay = true;
        }

        // --- Voyage comparison overlay & floating Track key / Hotkeys overlays.

        public static bool IsVoyageDialog(string mode) =>
            mode == "Import track" || mode == "Paste positions" || mode == "Export voyage";

        private static void FileOverlay(List<SheetElement> list, ChartUiState ui)
        {
            var box = new SheetRect(270, 170, 996, 986);
            int start = list.Count;
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Fill, Rect = box, Ink = Ink.Sheet });
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Frame, Rect = box, Ink = Ink.Line });
            float x = box.X+30, w = box.W-60, top = box.Top-30;
            bool drawing = ui.FileMode.EndsWith("drawing"), saving = ui.FileMode.StartsWith("Export");
            bool voyage = IsVoyageDialog(ui.FileMode);
            string folder = voyage ? "Voyages" : drawing ? "Drawings" : "Charts";
            list.Add(Text(x,top,w,ui.FileMode,TitleText,Ink.Text));
            list.Add(Text(x,top-70,w,"BepInEx/config/ChartroomAtSea/" + folder,SmallText,Ink.Muted));
            if (voyage && saving)
            {
                float next = LabelledField(list, ui, x, top - 150, w, "Voyage name", "file-name", ui.FileName);
                list.Add(Text(x, next, w, ui.ExportRange, SmallText, Ink.Muted));
                next = Pair(list, ui, x, next - 58, w, "First position", "export-first", ui.ExportFirst, "Last position", "export-last", ui.ExportLast);
                list.Add(Text(x, next, w, "Includes recorded sailing data and port visits.", SmallText, Ink.Text));
                list.Add(Text(x, next - 48, w, "Real-world track timestamps are omitted.", SmallText, Ink.Muted));
                list.Add(Button(new SheetRect(x, box.Y+26, 320, ButtonHeight), "Export", "file-accept"));
            }
            else if (voyage && ui.ImportPreview != null)
            {
                var data = ui.ImportPreview;
                list.Add(Text(x, top - 180, w, $"{data.Points.Count} positions, {data.Fixes.Count} fixes, {data.Notes.Count} notes" + (data.Legs.Count > 0 ? $", {data.Legs.Count} navigator's track legs" : ""), SmallText, Ink.Text));
                list.Add(Text(x, top - 240, w, $"{data.Missions.Count} missions, {data.Ports.Count} ports, {data.Landfalls.Count} landfalls", SmallText, Ink.Text));
                list.Add(Text(x, top - 330, w, "Discoveries can clear matching areas. Undo restores them.", SmallText, Ink.Muted));
                list.Add(Button(new SheetRect(x, box.Y+26, 320, ButtonHeight), "Import", "file-accept"));
                list.Add(Button(new SheetRect(x+340, box.Y+26, 220, ButtonHeight), "Back", "file-refresh"));
            }
            else if (ui.FileMode == "Paste positions")
            {
                list.Add(Text(x, top-145, w, "Paste latitude longitude pairs or Voyage Recorder lines.", SmallText, Ink.Text));
                list.Add(Field(ui, new SheetRect(x, top-720, w, 510), "positions", ui.PasteText, multiline: true));
                list.Add(Button(new SheetRect(x, box.Y+26, 320, ButtonHeight), "Preview", "file-accept"));
            }
            else if (ui.FileContent == null && !saving)
            {
                ui.FileScroll = Math.Max(0,Math.Min(ui.FileScroll,ui.Files.Length-12));
                OverlayScrollBar(list, new SheetRect(x + w + 6, top - 788, ScrollBarWidth, 644), ui.FileScroll, 12, ui.Files.Length);
                for (int i=ui.FileScroll; i<Math.Min(ui.Files.Length,ui.FileScroll+12); i++)
                    list.Add(Button(new SheetRect(x,top-194-(i-ui.FileScroll)*54,w,50),
                        Fit(System.IO.Path.GetFileName(ui.Files[i]),w-32,SmallText),"file-pick:"+i));
                if (ui.Files.Length == 0) list.Add(Text(x,top-160,w,voyage ? "No .jsonl or .txt files found." : "No PNG files found.",SmallText,Ink.Muted));
                list.Add(Button(new SheetRect(x,box.Y+26,220,ButtonHeight),"Refresh","file-refresh"));
            }
            else if (ui.FileContent != null)
            {
                if (saving) list.Add(Field(ui,new SheetRect(x,top-196,w,ButtonHeight),"file-name",ui.FileName,false,"File name"));
                else list.Add(Text(x,top-140,w,Fit(ui.FileName,w,SmallText),SmallText,Ink.Text));
                if (ui.FilePreview != null) list.Add(new SheetElement { Kind = SheetElement.Kinds.Preview,
                    Rect = new SheetRect(x+218,top-622,500,400), Preview = ui.FilePreview, Overlay = true });
                if (saving)
                {
                    list.Add(Button(new SheetRect(x,top-700,w,ButtonHeight),ui.Editable ? "Editable PNG" : "Image only","file-toggle",ui.Editable));
                    list.Add(Text(x,top-724,w,ui.Editable ? drawing ? "Only selected strokes are included." : "Includes hidden items, notes and voyage data." : "Image only. Cannot be reimported as editable data.",SmallText,Ink.Muted));
                }
                else
                {
                    list.Add(Text(x,top-658,w,drawing ? ui.FileContent.Art.Count+" strokes. Scroll to resize before placing." :
                        ui.FileContent.Features.Count+" locations, "+ui.FileContent.Art.Count+" marks. Replaces this chart.",SmallText,Ink.Text));
                    if (!drawing) list.Add(Text(x,top-718,w,"Live following will stop. You can undo the import.",SmallText,Ink.Muted));
                }
                list.Add(Button(new SheetRect(x,box.Y+26,320,ButtonHeight),saving ? "Export" : drawing ? "Place drawing" : "Replace chart","file-accept"));
            }
            list.Add(Text(x,box.Y+150,w,Fit(ui.FileStatus ?? "",w,SmallText),SmallText,Ink.Accent));
            list.Add(Button(new SheetRect(box.Right-230,box.Y+26,200,ButtonHeight),"Close","file-close"));
            for (int i=start; i<list.Count; i++) list[i].Overlay=true;
        }

        private static void CompareOverlay(List<SheetElement> list, ChartData chart, ChartUiState ui)
        {
            var box = LibraryBox(chart);
            ui.CompareBounds = box;
            int start = list.Count;
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Fill, Rect = box, Ink = Ink.Sheet });
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Frame, Rect = box, Ink = Ink.Line });
            float x = box.X + 20, w = box.W - 40, top = box.Top - 16;
            list.Add(Text(x, top, w, "Voyage comparison", SmallText, Ink.Muted));
            top -= SmallText * 1.3f;
            list.Add(Text(x, top, w, "Compare .voyage.json files", TitleText, Ink.Text));
            top -= TitleText * 1.3f + 4;
            top = Lines(list, x, top, w, new[] { "Put .voyage.json files in:", "BepInEx/config/ChartroomAtSea/Voyages" }, HintText, Ink.Muted);
            top -= 4;

            if (chart.Comparisons.Count > 0)
            {
                var align = Check("Show position by elapsed time (" + FormatDuration(ui.CompareElapsed) + ")", "compare-align", ui.CompareAlign);
                align.Rect = new SheetRect(x, top - Row, w, Row);
                list.Add(align);
                top -= Row + 4;
                if (ui.CompareAlign)
                {
                    float bw = (w - 40) / 5f;
                    list.Add(Button(new SheetRect(x, top - ButtonHeight, bw, ButtonHeight), "Start", "compare-scrub:0"));
                    list.Add(Button(new SheetRect(x + (bw + 10) * 1, top - ButtonHeight, bw, ButtonHeight), "-6h", "compare-scrub:-6"));
                    list.Add(Button(new SheetRect(x + (bw + 10) * 2, top - ButtonHeight, bw, ButtonHeight), "-1h", "compare-scrub:-1"));
                    list.Add(Button(new SheetRect(x + (bw + 10) * 3, top - ButtonHeight, bw, ButtonHeight), "+1h", "compare-scrub:1"));
                    list.Add(Button(new SheetRect(x + (bw + 10) * 4, top - ButtonHeight, bw, ButtonHeight), "+6h", "compare-scrub:6"));
                    top -= ButtonHeight + 10;
                }
                foreach (var cmp in chart.Comparisons)
                {
                    if (top < box.Y + 240) break;
                    var stats = ChartVoyage.SailedStats(cmp.Points);
                    string label = Fit(cmp.Name + " · " + FormatNm(stats.DistanceNm) + " nm · " + FormatDuration(cmp.DurationHours), w - 240, SmallText);
                    list.Add(new SheetElement { Kind = SheetElement.Kinds.Swatch, Rect = new SheetRect(x, top - Row + 10, 32, Row - 20), Text = cmp.Color });
                    list.Add(new SheetElement { Kind = SheetElement.Kinds.Text, Rect = new SheetRect(x + 42, top - Row, w - 280, Row), Text = label, Size = SmallText, Ink = Ink.Text });
                    list.Add(Button(new SheetRect(x + w - 224, top - Row + 4, 106, Row - 8), cmp.Shown ? "Hide" : "Show", "compare-toggle:" + cmp.Id, cmp.Shown));
                    list.Add(Button(new SheetRect(x + w - 110, top - Row + 4, 110, Row - 8), "Remove", "compare-remove:" + cmp.Id));
                    top -= Row + 4;
                }
                top -= 8;
            }

            list.Add(Text(x, top, w - 150, "Voyages folder", SmallText, Ink.Muted));
            list.Add(Button(new SheetRect(x + w - 140, top - ButtonHeight + 8, 140, ButtonHeight - 8), "Refresh", "compare-refresh"));
            top -= ButtonHeight + 4;
            if (!string.IsNullOrEmpty(ui.CompareMessage))
            {
                list.Add(Text(x, top, w, Fit(ui.CompareMessage, w, HintText), HintText, Ink.Accent));
                top -= HintText * 1.3f + 4;
            }

            float listBottom = box.Y + 90;
            int rows = Math.Max(1, (int)((top - listBottom) / Row));
            ui.CompareScroll = Math.Max(0, Math.Min(ui.CompareScroll, ui.VoyageFiles.Length - rows));
            OverlayScrollBar(list, new SheetRect(x, top - rows * Row, w, rows * Row), ui.CompareScroll, rows, ui.VoyageFiles.Length);
            if (rows < ui.VoyageFiles.Length) w -= ScrollBarWidth + 6;
            float y = top;
            for (int i = ui.CompareScroll; i < ui.VoyageFiles.Length && i < ui.CompareScroll + rows; i++)
            {
                string fileName = System.IO.Path.GetFileName(ui.VoyageFiles[i]);
                var rowRect = new SheetRect(x, y - Row, w, Row);
                list.Add(new SheetElement { Kind = SheetElement.Kinds.Button, Rect = rowRect, Text = Fit(fileName, w - 24, SmallText), Size = SmallText, Frameless = true, Action = "compare-add:" + i, Ink = Ink.Text });
                y -= Row;
            }
            if (ui.VoyageFiles.Length == 0)
                list.Add(Text(x, top, w, "No .voyage.json files found in the Voyages folder.", SmallText, Ink.Muted));

            list.Add(Button(new SheetRect(box.Right - 20 - 140, box.Y + 20, 140, ButtonHeight), "Done", "compare-close"));
            for (int i = start; i < list.Count; i++) list[i].Overlay = true;
        }

        private static void TrackKeyOverlay(List<SheetElement> list, ChartData chart, ChartUiState ui)
        {
            if (!chart.Layer("trackKey") || ui.LibraryOpen || ui.BoatsOpen || ui.CompareOpen) return;
            var map = Map(chart);
            var rows = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("#2a5b84", "Recorded track"),
                new KeyValuePair<string, string>("#b55127", "Manual mark"),
                new KeyValuePair<string, string>("#5e438a", "Navigator fix")
            };
            foreach (var cmp in chart.Comparisons)
                if (cmp.Shown && rows.Count < 8) rows.Add(new KeyValuePair<string, string>(cmp.Color, cmp.Name));
            float w = 310, lineH = 34, h = (rows.Count + 4) * lineH + 54;
            var box = new SheetRect(map.Right - w - 14, map.Top - h - 14, w, h);
            int start = list.Count;
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Fill, Rect = box, Ink = Ink.Sheet });
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Frame, Rect = box, Ink = Ink.Line });
            float x = box.X + 14, y = box.Top - 12;
            list.Add(Text(x, y, w - 28, "Track key", SmallText, Ink.Muted));
            y -= SmallText * 1.2f + 4;
            foreach (var r in rows)
            {
                list.Add(new SheetElement { Kind = SheetElement.Kinds.Swatch, Rect = new SheetRect(x, y - lineH + 8, 24, lineH - 14), Text = r.Key });
                list.Add(new SheetElement { Kind = SheetElement.Kinds.Text, Rect = new SheetRect(x + 34, y - lineH, w - 62, lineH), Text = Fit(r.Value, w - 62, HintText), Size = HintText, Ink = Ink.Text });
                y -= lineH;
            }
            for (int i = 0; i < ChartData.Seasons.Length; i++)
            {
                string season = ChartData.Seasons[i];
                list.Add(new SheetElement { Kind = SheetElement.Kinds.Swatch, Rect = new SheetRect(x, y - lineH + 8, 24, lineH - 14), WindSeason = i });
                list.Add(Check(season + " wind", "layer:wind" + season, chart.Layer("wind" + season), new SheetRect(x + 34, y - lineH, w - 62, lineH)));
                y -= lineH;
            }
            for (int i = start; i < list.Count; i++) list[i].Overlay = true;
        }

        private static void HotkeysOverlay(List<SheetElement> list, ChartData chart, ChartUiState ui)
        {
            if (!chart.Layer("keyOverlay") || ui.LibraryOpen || ui.BoatsOpen || ui.CompareOpen) return;
            var map = Map(chart);
            var keys = chart.RecorderKeys;
            string rec = keys != null && keys.TryGetValue("record", out var rv) ? rv : "J";
            string loc = keys != null && keys.TryGetValue("location", out var lv) ? lv : "V";
            string mrk = keys != null && keys.TryGetValue("marker", out var mv) ? mv : "V + LeftShift";
            float w = 330, lineH = 34, h = 3 * lineH + 54;
            var box = new SheetRect(MapOverlayLeft(chart, ui) + 14, map.Top - h - 14, w, h);
            int start = list.Count;
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Fill, Rect = box, Ink = Ink.Sheet });
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Frame, Rect = box, Ink = Ink.Line });
            float x = box.X + 14, y = box.Top - 12;
            list.Add(Text(x, y, w - 28, "Voyage Recorder keys", SmallText, Ink.Muted));
            y -= SmallText * 1.2f + 4;
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Text, Rect = new SheetRect(x, y - lineH, w - 28, lineH), Text = Fit("Record: " + rec, w - 28, HintText), Size = HintText, Ink = Ink.Text });
            y -= lineH;
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Text, Rect = new SheetRect(x, y - lineH, w - 28, lineH), Text = Fit("Location: " + loc, w - 28, HintText), Size = HintText, Ink = Ink.Text });
            y -= lineH;
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Text, Rect = new SheetRect(x, y - lineH, w - 28, lineH), Text = Fit("Marker: " + mrk, w - 28, HintText), Size = HintText, Ink = Ink.Text });
            for (int i = start; i < list.Count; i++) list[i].Overlay = true;
        }

        private static void ClimateWindsOverlay(List<SheetElement> list, ChartData chart, ChartUiState ui)
        {
            if (!ChartMap.Enabled || !chart.Layer("climateWinds") || ui.ClimatePanelHidden || ui.LibraryOpen || ui.BoatsOpen || ui.CompareOpen || ui.FollowConfirmOpen || ui.FileMode != null) return;
            var map = Map(chart);
            var settings = ChartWinds.SettingsFor(chart);
            int day = ChartWinds.ClimateWindsDay(chart);
            var season = ChartWinds.SeasonAt(day, settings.YearLength);
            bool customOff = ChartWinds.CustomWindsFlag(chart) == false;
            string subtitle = "Day " + day + " · " + season.Label + " " + season.SeasonDay + "/" + season.SeasonLength + (customOff ? " (off)" : "");
            float w = Math.Min(420, map.W - 28), h = 236;
            var box = new SheetRect(map.Right - w - 14, map.Y + 14, w, h);
            int start = list.Count;
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Fill, Rect = box, Ink = Ink.Sheet });
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Frame, Rect = box, Ink = Ink.Line });
            float x = box.X + 14, iw = w - 28, top = box.Top - 12;
            float latestW = 110;
            list.Add(Text(x, top, iw - latestW - 8, "Climate winds", SmallText, Ink.Text));
            list.Add(Button(new SheetRect(box.Right - 14 - latestW, top - 38, latestW, 38), "Latest", chart.ClimateDay.HasValue ? "climate-latest" : null));
            top -= 42;
            list.Add(Text(x, top, iw, subtitle, HintText, Ink.Muted));
            top -= 36;
            var slider = Button(new SheetRect(x, top - 36, iw, 36), "", "climate-day");
            slider.Fraction = settings.YearLength > 1 ? (float)day / (settings.YearLength - 1) : 0f;
            list.Add(slider);
            top -= 44;
            list.Add(Check("Colourblind colours", "climate-colourblind", ui.ClimateColourblind, new SheetRect(x, top - 40, iw, 40)));
            top -= 48;
            float labelW = 74;
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Text, Rect = new SheetRect(x, top - 28, labelW, 28), Text = "Calm", Size = HintText, Ink = Ink.Muted });
            list.Add(new SheetElement { Kind = SheetElement.Kinds.ClimateRamp, Rect = new SheetRect(x + labelW + 6, top - 22, iw - labelW * 2 - 12, 16), On = ui.ClimateColourblind });
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Text, Rect = new SheetRect(box.Right - 14 - labelW, top - 28, labelW, 28), Text = "Strong", Size = HintText, Ink = Ink.Muted, Right = true });
            for (int i = start; i < list.Count; i++) list[i].Overlay = true;
        }

        private static void ControlsOverlay(List<SheetElement> list, ChartData chart)
        {
            var rows = new (string Key, string Desc)[]
            {
                ("E (default)", "Open or put down the chart"),
                ("Escape", "Step back (field, menu, overlay, tool, close)"),
                (InventoryOpenModifier + " + 1-5", "Open chart from inventory (modifier in config)"),
                ("1-5 (held open)", "Close and stow chart in an empty slot"),
                ("Left / Middle drag", "Pan the chart (middle-click always pans)"),
                ("Scroll wheel", "Zoom in/out"),
                ("Right click", "Quick tool (measure by default, adjustable in config)"),
                ("Double-click", "Add location while using Select & pan tool"),
                ("Shift + click and drag", "Select multiple items"),
                ("Click same spot", "Cycle through stacked items"),
                ("Ctrl + Z", "Undo"),
                ("Ctrl + Y", "Redo")
            };
            const string footer = "Other settings can be adjusted in the config file @ BepInEx/config/com.skeptic043.sailwind.chartroomatsea.cfg or in game using BepInEx Configuration Manager.";
            float w = Math.Min(980, Width - 2 * Margin - 40);
            float iw = w - 48;
            float rowH = 44;
            var footerLines = Wrap(footer, iw, HintText);
            float h = 92 + rows.Length * rowH + 22 + footerLines.Count * (HintText * 1.32f) + 28;
            var box = new SheetRect((Width - w) / 2, (Height - h) / 2, w, h);
            int start = list.Count;
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Fill, Rect = box, Ink = Ink.Sheet });
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Frame, Rect = box, Ink = Ink.Line });
            float x = box.X + 24, top = box.Top - 22;
            list.Add(Text(x, top, iw - 120, "Chart controls", TitleText, Ink.Text));
            list.Add(Button(new SheetRect(box.Right - 24 - 110, top - 46, 110, 46), "Close", "controls-close"));
            top -= TitleText * 1.3f + 18;
            float keyW = 290;
            foreach (var r in rows)
            {
                float rowY = top - rowH;
                list.Add(new SheetElement { Kind = SheetElement.Kinds.Text, Rect = new SheetRect(x, rowY, keyW, rowH - 9), Text = r.Key, Size = HintText, Ink = Ink.Text });
                list.Add(new SheetElement { Kind = SheetElement.Kinds.Text, Rect = new SheetRect(x + keyW + 12, rowY, iw - keyW - 12, rowH), Text = r.Desc, Size = HintText, Ink = Ink.Muted, Right = true });
                top -= rowH;
            }
            top -= 14;
            foreach (var line in footerLines)
            {
                list.Add(Text(x, top, iw, line, HintText, Ink.Muted));
                top -= HintText * 1.32f;
            }
            for (int i = start; i < list.Count; i++) list[i].Overlay = true;
        }

        public const int TutorialStepCount = 7;

        private static readonly (string Title, string Body)[] TutorialSteps =
        {
            ("The chart canvas", "Drag to pan, scroll to zoom, and middle-click to pan with any tool. Right-click measures by default, and double-click adds a location. Hold Shift and drag to select several items at once, or click stacked items to cycle through them."),
            ("Chart tools & inspector", "Give search areas the same name to see where they overlap. Select an area and choose Resolve to location when you find the island."),
            ("Routes and passage estimates", "Click waypoints with Plot route for a passage estimate. Shift-select track positions to save a route or navigator fixes to plot a location."),
            ("Chart items", "Everything on this chart is listed on the right by type. Click a heading to fold its group, or any item to inspect, hide or lock it. Sort changes the order within each group."),
            ("Sharing and desktop sync", "Use File to import or export editable chart and drawing PNGs. Use Sync to connect this chart live to desktop Chartroom."),
            ("View, Voyage and Map", "Open View to toggle chart layers. Use Voyage to follow, import or save a track. Filter seasonal winds in the track key. Map, when enabled in the BepInEx config, reveals island locations and trade winds."),
            ("You're ready to chart", "Press the '?' button anytime to replay this tutorial or view Controls. Change your chart key, right-click tool, chart colors and enable the 'Map' menu in the config file at BepInEx/config/com.skeptic043.sailwind.chartroomatsea.cfg or in game using BepInEx Configuration Manager.")
        };

        private static void TutorialWelcomeOverlay(List<SheetElement> list, ChartData chart)
        {
            float w = 680, h = 300;
            var box = new SheetRect((Width - w) / 2, (Height - h) / 2, w, h);
            int start = list.Count;
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Fill, Rect = new SheetRect(0, 0, Width, Height), Ink = Ink.Dim });
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Fill, Rect = box, Ink = Ink.Sheet });
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Frame, Rect = box, Ink = Ink.Line });
            float x = box.X + 26, iw = w - 52, top = box.Top - 24;
            list.Add(Text(x, top, iw, "Welcome to Chartroom at Sea", TitleText, Ink.Text));
            top -= TitleText * 1.3f + 14;
            Lines(list, x, top, iw, new[]
            {
                "Would you like a short tutorial on the basics? You can replay it anytime using the '?' button."
            }, SmallText, Ink.Muted);
            float by = box.Y + 24, bw = 200;
            list.Add(Button(new SheetRect(box.Right - 26 - bw, by, bw, ButtonHeight), "Start tutorial", "tutorial-start", on: true));
            list.Add(Button(new SheetRect(box.Right - 26 - bw * 2 - 14, by, bw, ButtonHeight), "Not now", "tutorial-dismiss"));
            for (int i = start; i < list.Count; i++) list[i].Overlay = true;
        }

        private static SheetRect TutorialTarget(int step, ChartData chart, ChartUiState ui)
        {
            switch (step)
            {
                case 0: return Map(chart);
                case 1: return Rail;
                case 2:
                    var drawRect = RailButtonRect(10);
                    var artRect = RailButtonRect(11);
                    return new SheetRect(Rail.X, artRect.Y - 6, Rail.W, drawRect.Top - artRect.Y + 12);
                case 3: return chart.RightOpen ? Right : ItemsButton;
                case 4:
                    int syncSlot = MenuSlot("Sync", ui);
                    var fRect = MenuButton(0);
                    var sRect = syncSlot >= 0 ? MenuButton(syncSlot) : fRect;
                    return new SheetRect(fRect.X, fRect.Y, sRect.Right - fRect.X, BarHeight);
                case 5:
                    int viewSlot = MenuSlot("View", ui);
                    int endSlot = MenuSlot("Map", ui);
                    if (endSlot < 0) endSlot = MenuSlot("Voyage", ui);
                    if (endSlot < 0) endSlot = viewSlot;
                    var vRect = MenuButton(Math.Max(0, viewSlot));
                    var eRect = MenuButton(Math.Max(0, endSlot));
                    return new SheetRect(vRect.X, vRect.Y, eRect.Right - vRect.X, BarHeight);
                default:
                    return HelpButton;
            }
        }

        private static void TutorialStepOverlay(List<SheetElement> list, ChartData chart, ChartUiState ui)
        {
            int step = Math.Max(0, Math.Min(TutorialStepCount - 1, ui.TutorialStep));
            var info = TutorialSteps[step];
            var target = TutorialTarget(step, chart, ui);
            float pad = step == 0 ? 0 : 8;
            float sx = Math.Max(0, target.X - pad), sy = Math.Max(0, target.Y - pad);
            float sr = Math.Min(Width, target.Right + pad), st = Math.Min(Height, target.Top + pad);
            var spot = new SheetRect(sx, sy, sr - sx, st - sy);

            int start = list.Count;
            // Four translucent dim bands surrounding the spotlight cutout (pass-through so players can test controls).
            if (st < Height) list.Add(new SheetElement { Kind = SheetElement.Kinds.Fill, Rect = new SheetRect(0, st, Width, Height - st), Ink = Ink.Dim, PassThrough = true });
            if (sy > 0) list.Add(new SheetElement { Kind = SheetElement.Kinds.Fill, Rect = new SheetRect(0, 0, Width, sy), Ink = Ink.Dim, PassThrough = true });
            if (sx > 0) list.Add(new SheetElement { Kind = SheetElement.Kinds.Fill, Rect = new SheetRect(0, sy, sx, st - sy), Ink = Ink.Dim, PassThrough = true });
            if (sr < Width) list.Add(new SheetElement { Kind = SheetElement.Kinds.Fill, Rect = new SheetRect(sr, sy, Width - sr, st - sy), Ink = Ink.Dim, PassThrough = true });
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Frame, Rect = spot, Ink = Ink.Accent, PassThrough = true });

            float cardW = 580;
            float iw = cardW - 44;
            var titleLines = Wrap(info.Title, iw, TitleText);
            var wrapped = Wrap(info.Body, iw, HintText);
            float cardH = 44 + titleLines.Count * (TitleText * 1.22f) + wrapped.Count * (HintText * 1.32f) + ButtonHeight + 58;
            float cx = (Width - cardW) / 2, cy = (Height - cardH) / 2;
            if (step == 0)
            {
                var map = Map(chart);
                cx = map.CenterX - cardW / 2;
                cy = map.CenterY - cardH / 2;
            }
            else if (step == 1 || step == 2)
            {
                cx = (chart.LeftOpen ? Left.Right : Rail.Right) + 24;
                cy = Math.Min((chart.LeftOpen ? Left.Top : Rail.Top) - cardH, target.Top - cardH);
            }
            else if (step == 3 && chart.RightOpen)
            {
                cx = Right.X - cardW - 24;
                cy = Right.Top - cardH;
            }
            else
            {
                cx = target.Right - cardW;
                if (cx < Margin) cx = target.X;
                cy = target.Y - cardH - 22;
            }
            cx = Math.Max(Margin, Math.Min(Width - Margin - cardW, cx));
            cy = Math.Max(Margin, Math.Min(Height - Margin - cardH, cy));
            var card = new SheetRect(cx, cy, cardW, cardH);

            list.Add(new SheetElement { Kind = SheetElement.Kinds.Fill, Rect = card, Ink = Ink.Sheet });
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Frame, Rect = card, Ink = Ink.Accent });
            float x = card.X + 22, top = card.Top - 16;
            list.Add(Text(x, top, iw - 100, "Step " + (step + 1) + " of " + TutorialStepCount, HintText, Ink.Muted));
            list.Add(Button(new SheetRect(card.Right - 22 - 92, top - 38, 92, 38), "Skip", "tutorial-skip"));
            top -= 44;
            foreach (var tLine in titleLines)
            {
                list.Add(Text(x, top, iw, tLine, TitleText, Ink.Text));
                top -= TitleText * 1.22f;
            }
            top -= 6;
            foreach (var line in wrapped)
            {
                list.Add(Text(x, top, iw, line, HintText, Ink.Muted));
                top -= HintText * 1.32f;
            }
            float by = card.Y + 18, bw = 130;
            list.Add(Button(new SheetRect(card.Right - 22 - bw, by, bw, ButtonHeight), step == TutorialStepCount - 1 ? "Done" : "Next", "tutorial-next", on: true));
            list.Add(Button(new SheetRect(card.Right - 22 - bw * 2 - 12, by, bw, ButtonHeight), "Back", step > 0 ? "tutorial-back" : null));
            for (int i = start; i < list.Count; i++) list[i].Overlay = true;
        }

        // --- Helpers

        /// <summary>To the nearest hundredth of a degree; anything finer is more than a navigator would chart.</summary>
        public static string FormatDegrees(double value) => value.ToString("0.00", CultureInfo.InvariantCulture);

        /// <summary>A number as typed back into a box: up to two decimals, without trailing zeros.</summary>
        public static string FormatNumber(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

        public static double MeasureNm(ChartMeasure line) =>
            Math.Sqrt((line.EndLon - line.Lon) * (line.EndLon - line.Lon) + (line.EndLat - line.Lat) * (line.EndLat - line.Lat)) * ChartData.MilesPerDegree;

        public static double MeasureBearing(ChartMeasure line) =>
            (Math.Atan2(line.EndLon - line.Lon, line.EndLat - line.Lat) * 180 / Math.PI + 360) % 360;

        /// <summary>Whole miles: a chart measured by hand is no finer than that.</summary>
        public static string FormatNm(double nm) => Math.Round(nm).ToString("#,0", CultureInfo.InvariantCulture);

        public static string FormatBearing(double degrees)
        {
            int rounded = (int)Math.Round(degrees) % 360;
            return rounded.ToString("000", CultureInfo.InvariantCulture) + "° " + ChartGeometry.CompassPoint(degrees);
        }

        /// <summary>
        /// A route leg's label: the distance with the heading under it, in degrees and compass point as Measure gives
        /// it (or the heading only when distances are hidden).
        /// </summary>
        public static string RouteLegLabel(double nm, double bearing) =>
            HideDistances ? FormatBearing(bearing) : FormatNm(nm) + " nm\n" + FormatBearing(bearing);

        public static string FormatDuration(double hours)
        {
            if (double.IsNaN(hours) || double.IsInfinity(hours) || hours <= 0) return "—";
            int minutes = (int)Math.Round(hours * 60), days = minutes / 1440, h = minutes % 1440 / 60, m = minutes % 60;
            return days > 0 ? days + "d " + h + "h" : h > 0 ? h + "h " + m.ToString("00", CultureInfo.InvariantCulture) + "m" : m + "m";
        }

        public static bool TryParseDegrees(string text, double limit, out double value) =>
            double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value) && Math.Abs(value) <= limit;

        /// <summary>Shortens text with an ellipsis to fit a width.</summary>
        /// <summary>
        /// A scroll bar: a shaded track with a dark thumb, plain enough to see in any light. Shown is the fraction
        /// of the list in view, position how far down it is scrolled (0 to 1).
        /// </summary>
        private static void ScrollBar(List<SheetElement> list, float x, float top, float height, float shown, float position)
        {
            float thumb = Math.Max(40, height * Math.Min(1, shown));
            float thumbTop = top - (height - thumb) * Math.Max(0, Math.Min(1, position));
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Fill, Rect = new SheetRect(x, top - height, ScrollBarWidth, height), Ink = Ink.Shade });
            list.Add(new SheetElement { Kind = SheetElement.Kinds.Fill, Rect = new SheetRect(x, thumbTop - thumb, ScrollBarWidth, thumb), Ink = Ink.Text });
        }

        private static void OverlayScrollBar(List<SheetElement> list, SheetRect area, int first, int rows, int total)
        {
            int start = list.Count;
            ListScrollBar(list, area, first, rows, total);
            for (int i = start; i < list.Count; i++) list[i].Overlay = true;
        }

        private const float ScrollBarWidth = 8;

        /// <summary>The bar beside a list of rows, when it has more rows than fit.</summary>
        private static void ListScrollBar(List<SheetElement> list, SheetRect area, int first, int rows, int total)
        {
            if (total <= rows) return;
            ScrollBar(list, area.Right - ScrollBarWidth, area.Top, area.H, (float)rows / total, (float)first / (total - rows));
        }

        public static string Fit(string text, float width, float size)
        {
            int max = Math.Max(1, (int)(width / (size * CharWidth)));
            return text.Length <= max ? text : text.Substring(0, Math.Max(0, max - 1)) + "…";
        }

        /// <summary>Breaks text into lines that fit a width, keeping words whole where it can.</summary>
        /// <summary>How wide text is at a size, in sheet pixels: the game's font once the chart has been drawn, an estimate before.</summary>
        public static Func<string, float, float> MeasureText
        {
            get => measureText;
            set { measureText = value; letterWidths.Clear(); }
        }
        private static Func<string, float, float> measureText = (text, size) => text.Length * size * CharWidth;

        private static readonly Dictionary<char, float> letterWidths = new Dictionary<char, float>();

        /// <summary>A letter's width at a size, measured once at size one (widths scale with size).</summary>
        private static float LetterWidth(char c, float size)
        {
            if (!letterWidths.TryGetValue(c, out float unit)) letterWidths[c] = unit = MeasureText(c.ToString(), 1);
            return unit * size;
        }

        public static List<string> Wrap(string text, float width, float size)
        {
            var lines = new List<string>();
            // One pass along each paragraph, adding up letter widths and breaking at the last space before the
            // width runs out, so long notes stay quick to wrap.
            foreach (var paragraph in text.Split('\n'))
            {
                int start = 0, space = -1;
                float run = 0;
                for (int i = 0; i < paragraph.Length; i++)
                {
                    if (paragraph[i] == ' ') space = i;
                    run += LetterWidth(paragraph[i], size);
                    if (run <= width || i == start) continue;
                    int cut = space > start ? space : i;
                    lines.Add(paragraph.Substring(start, cut - start));
                    start = cut;
                    while (start < paragraph.Length && paragraph[start] == ' ') start++;
                    space = -1;
                    run = 0;
                    for (int k = start; k <= i; k++) run += LetterWidth(paragraph[k], size);
                }
                lines.Add(paragraph.Substring(Math.Min(start, paragraph.Length)));
            }
            return lines;
        }

        /// <summary>
        /// The grid's spacing in degrees: whole degrees, as on Sailwind's own charts, at every zoom where a degree
        /// fits on the map; finer steps only once zoomed in past that. Lines never thin out as you zoom out.
        /// </summary>
        public static double GridStep(double zoom)
        {
            double[] steps = { 1, 0.5, 0.25, 0.1, 0.05, 0.02, 0.01 };
            foreach (double step in steps)
                if (step * zoom < 700) return step;
            return 0.01;
        }

        public static string FormatGridLabel(double degrees, bool latitude, double step)
        {
            string hemisphere = latitude ? (degrees >= 0 ? "N" : "S") : (degrees >= 0 ? "E" : "W");
            string format = step >= 1 ? "0" : step >= 0.1 ? "0.0#" : "0.0##";
            return Math.Abs(degrees).ToString(format, CultureInfo.InvariantCulture) + "°" + hemisphere;
        }

        private static SheetElement Text(float left, float top, float width, string text, float size, Ink ink) =>
            new SheetElement { Kind = SheetElement.Kinds.Text, Rect = new SheetRect(left, top - size * 1.3f, width, size * 1.3f), Text = text, Size = size, Ink = ink };

        private static SheetElement Button(SheetRect rect, string label, string action, bool on = false) =>
            new SheetElement { Kind = SheetElement.Kinds.Button, Rect = rect, Text = label, Size = SmallText, Ink = action == null ? Ink.Muted : Ink.Text, Center = true, Action = action, On = on };

        private static SheetElement Entry(string label, string action) =>
            new SheetElement { Kind = SheetElement.Kinds.Button, Text = label, Size = SmallText, Ink = action == null ? Ink.Muted : Ink.Text, Action = action, Frameless = true };

        private static SheetElement Check(string label, string action, bool on, SheetRect rect = default) =>
            new SheetElement { Kind = SheetElement.Kinds.Check, Rect = rect, Text = label, Size = SmallText, Ink = Ink.Text, Action = action, On = on };

        private static SheetElement Field(ChartUiState ui, SheetRect rect, string name, string value, bool multiline, string placeholder = null)
        {
            bool focused = ui.FocusedField == name;
            return new SheetElement
            {
                Kind = SheetElement.Kinds.Field, Rect = rect, Size = SmallText, Action = "field:" + name, On = focused,
                Text = focused ? ui.FieldText : value ?? "", Multiline = multiline, Placeholder = placeholder, Ink = Ink.Text,
                AllSelected = focused && ui.FieldAllSelected
            };
        }

        internal sealed class Label
        {
            public string Id, Text;
            public SheetRect Box;
            /// <summary>Selected labels are kept first, then names of places and waypoints, then the rest.</summary>
            public bool Selected, Name;
            /// <summary>The Map menu's island names, which give way to everything charted.</summary>
            public bool Faint;
            /// <summary>Among faint names, lower ranks are kept first (capitals, then standalone islands).</summary>
            public int Rank;
            /// <summary>Not a label: the place of an icon or mark, which labels other than selected ones give way to.</summary>
            public bool Mark;
        }

        /// <summary>
        /// Which map labels to draw: desktop's rule, selected labels first, then in chart order, each kept only if
        /// it does not cover one already kept. Gentler than desktop: labels may overlap by a fifth of their height
        /// and a little of their length before one gives way.
        /// </summary>
        public static HashSet<string> VisibleLabels(List<Label> labels)
        {
            var ranked = new List<Label>(labels.FindAll(l => l.Selected && !l.Mark));
            var marks = labels.FindAll(l => l.Mark);
            labels = labels.FindAll(l => !l.Mark);
            // Capitals always take precedence over nearby regular islands, whether charted or from the Map menu.
            ranked.AddRange(labels.FindAll(l => !l.Selected && l.Name && !l.Faint && l.Rank == 0));
            ranked.AddRange(labels.FindAll(l => !l.Selected && l.Faint && l.Rank == 0));
            for (int rank = 1; rank <= 2; rank++)
                ranked.AddRange(labels.FindAll(l => !l.Selected && l.Name && !l.Faint && Math.Min(l.Rank, 2) == rank));
            ranked.AddRange(labels.FindAll(l => !l.Selected && !l.Name && !l.Faint));
            for (int rank = 1; rank <= 2; rank++)
                ranked.AddRange(labels.FindAll(l => !l.Selected && l.Faint && Math.Min(l.Rank, 2) == rank));
            var kept = new List<Label>();
            var visible = new HashSet<string>();
            foreach (var label in ranked)
            {
                bool covered = kept.Exists(other =>
                    Math.Min(label.Box.Right, other.Box.Right) - Math.Max(label.Box.X, other.Box.X) > 16 &&
                    Math.Min(label.Box.Top, other.Box.Top) - Math.Max(label.Box.Y, other.Box.Y) > label.Box.H * 0.2f);
                // An icon is small, so any real overlap with one counts.
                covered = covered || !label.Selected && marks.Exists(mark =>
                    Math.Min(label.Box.Right, mark.Box.Right) - Math.Max(label.Box.X, mark.Box.X) > 2 &&
                    Math.Min(label.Box.Top, mark.Box.Top) - Math.Max(label.Box.Y, mark.Box.Y) > 2);
                if (covered) continue;
                kept.Add(label);
                visible.Add(label.Id);
            }
            return visible;
        }

        /// <summary>The top-most clickable element under the point, or null.</summary>
        public static SheetElement Hit(List<SheetElement> elements, double x, double y)
        {
            for (int i = elements.Count - 1; i >= 0; i--)
            {
                var e = elements[i];
                if (e.PassThrough || !e.Rect.Contains(x, y)) continue;
                if (e.Kind == SheetElement.Kinds.Swatch || e.Kind == SheetElement.Kinds.Button || e.Kind == SheetElement.Kinds.Field || e.Kind == SheetElement.Kinds.Check) return e;
                if (e.Overlay && e.Kind == SheetElement.Kinds.Fill) return null; // a menu's or the library's margin hides what lies under it
            }
            return null;
        }

        /// <summary>Whether the point is on the menu bar, a panel, a menu, a popout or a library rather than the map.</summary>
        public static bool OnInterface(List<SheetElement> elements, double x, double y)
        {
            if (Bar.Contains(x, y)) return true;
            foreach (var e in elements)
                if (!e.PassThrough && (e.Kind == SheetElement.Kinds.Fill || e.Overlay) && e.Rect.Contains(x, y)) return true;
            return false;
        }
    }
}
