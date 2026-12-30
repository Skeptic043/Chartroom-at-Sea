using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace ChartroomAtSea
{
    [BepInPlugin(Guid, Name, Version)]
    [BepInDependency(FoundLoot.WrecksId, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(FoundLoot.BarrelsId, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(RadRefinementsCompat.PluginId, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("com.johngilb.blackbox", BepInDependency.DependencyFlags.SoftDependency)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.skeptic043.sailwind.chartroomatsea";
        public const string Name = "Chartroom at Sea";
        public const string Version = "0.11.0";

        internal static ManualLogSource Log;
        internal static Plugin Instance;
        // Sailwind plays one game per launch (quitting exits the game). A new game starts with no charts; loading
        // a save replaces them with the save's own in LoadModData, before any loaded parchment draws itself.
        internal static readonly ChartStore Store = new ChartStore();

        /// <summary>Opens and closes a parchment's chart. E is free by default: Sailwind binds it to nothing in use.</summary>
        internal static ConfigEntry<KeyboardShortcut> ChartKey;
        /// <summary>Modifier key held with 1-5 to open a chart straight into chart mode.</summary>
        internal static ConfigEntry<string> InventoryOpenModifier;
        /// <summary>Lets inventory quick-open also open vanilla game charts (and Climate wind charts).</summary>
        internal static ConfigEntry<bool> QuickMapGameCharts;
        /// <summary>The chart tool right click uses, whichever tool is picked for left click.</summary>
        internal static ConfigEntry<string> RightClickTool;
        /// <summary>Shows the prompt and highlight on a parchment nailed with a hammer. It opens either way.</summary>
        internal static ConfigEntry<bool> LockedPrompt;
        internal static ConfigEntry<string> ChartBackground;
        internal static ConfigEntry<UnityEngine.Color> ParchmentColor;
        internal static ConfigEntry<int> SearchPoints;
        internal static ConfigEntry<string> FavouriteBrushes;
        internal static ConfigEntry<string> CollapsedItemGroups;
        internal static ConfigEntry<string> ItemSort;
        internal static ConfigEntry<string> ToolbarPosition;
        internal static ConfigEntry<string> PictureFolders;
        /// <summary>Shows the Map menu, whose layers reveal where things really are. Off by default.</summary>
        internal static ConfigEntry<bool> MapMenu;
        /// <summary>Includes purchased boats when the Map menu's Show boats layer is on.</summary>
        internal static ConfigEntry<bool> MapIncludePurchasedBoats;
        internal static ConfigEntry<bool> GameCharts;
        /// <summary>Shows the Voyage menu for Voyage Recorder tracks and voyage comparisons. On by default.</summary>
        internal static ConfigEntry<bool> VoyageMenu;
        /// <summary>Uses ink strength instead of the colour ramp for the Climate winds layer.</summary>
        internal static ConfigEntry<bool> ClimateWindsColourblind;
        /// <summary>Whether the player has already seen or dismissed the first-run parchment tutorial prompt.</summary>
        internal static ConfigEntry<bool> TutorialSeen;
        /// <summary>Optional realism toggles to hide coordinates, passage times, or distance readouts.</summary>
        internal static ConfigEntry<bool> HideCoordinates;
        internal static ConfigEntry<bool> HideTimeReadouts;
        internal static ConfigEntry<bool> HideDistances;
        /// <summary>Connects locally to desktop Sailwind Chartroom for opted-in parchments.</summary>
        internal static ConfigEntry<bool> DesktopSyncEnabled;
        internal static ConfigEntry<int> DesktopSyncPort;
        /// <summary>The ink for selected items and switched-on options, as a hex colour.</summary>
        internal static ConfigEntry<UnityEngine.Color> HighlightColor;
        internal static ConfigEntry<UnityEngine.Color> InkColor;
        internal static ConfigEntry<UnityEngine.Color> GridColor;
        internal static ConfigEntry<UnityEngine.Color> PanelColor;
        internal static ConfigEntry<UnityEngine.Color> RouteColor;
        internal static ConfigEntry<UnityEngine.Color> WindColor;
        internal static ConfigEntry<UnityEngine.Color> EncounterColor;
        internal static ConfigEntry<UnityEngine.Color> BoatColor;
        internal static ConfigEntry<UnityEngine.Color> TrackDayColor;
        internal static ConfigEntry<UnityEngine.Color> TrackNightColor;
        internal static ConfigEntry<UnityEngine.Color> TrackWindColor;
        internal static ConfigEntry<UnityEngine.Color> NavigatorFixColor;

        // Sailwind's normal clock rate. TimeScale sets Sun.initialTimescale to its percentage of this, live.
        private const float NormalTimescale = 0.008f;

        private void Update()
        {
            QuickMap.Tick();
            if (ChartMode.Current != null) RadRefinementsCompat.UpdateWhileOpen();
            if (searchCheckDue && GameState.playing && Port.ports != null && FloatingOriginManager.instance != null) CheckSearchAreas();
            if (!ReadClock()) return;
            // Every chart takes the new clock's miles, so nothing moves; synced charts go to desktop with them.
            foreach (var chart in Store.All) chart.FollowClock();
            RedrawAllParchments();
        }

        // Set when a save's charts are read. Their search areas are checked against the ports once the game is playing,
        // after every mod has finished loading the save (Scrambled Seas moves the islands while it loads).
        private static bool searchCheckDue;
        internal static bool WorldReady => GameState.playing && !searchCheckDue;

        private static void CheckSearchAreas()
        {
            searchCheckDue = false;
            var ports = new System.Collections.Generic.Dictionary<string, GeoPoint>();
            foreach (Port port in Port.ports)
            {
                if (port == null) continue;
                UnityEngine.Vector3 globe = FloatingOriginManager.instance.GetGlobeCoords(port.transform);
                ports[IslandCatalog.NormalizeName(port.GetPortName())] = new GeoPoint(globe.z, globe.x);
            }
            int moved = 0;
            foreach (var chart in Store.All)
            {
                int changed = chart.CheckDrawnSearches(name =>
                    name != null && ports.TryGetValue(IslandCatalog.NormalizeName(name), out var at) ? at : (GeoPoint?)null);
                if (changed == 0) continue;
                chart.MarkSyncedDirty();
                moved += changed;
            }
            // Once per save at most: each chart is checked only once.
            if (moved > 0) Log.LogInfo(moved + " search area(s) moved to match the game clock.");
            RedrawAllParchments();
        }

        /// <summary>Takes the game clock from Sun, where TimeScale sets it. True when it changed.</summary>
        private static bool ReadClock()
        {
            if (!Sun.sun || Sun.sun.initialTimescale <= 0f) return false;
            double percent = Math.Round(Sun.sun.initialTimescale / NormalTimescale * 100, 2);
            percent = Math.Max(ChartData.MinClockPercent, Math.Min(ChartData.MaxClockPercent, percent));
            if (percent == ChartData.ClockPercent) return false;
            Log.LogInfo("The game clock runs at " + percent + "% of normal, so the chart counts " + ChartData.NormalMilesPerDegree * percent / 100 + " miles to a degree.");
            ChartData.ClockPercent = percent;
            return true;
        }

        private void RegisterBlackBox()
        {
            var box = BlackBoxReports.BlackBoxClient.Register(Guid);
            // Picture folders can contain local filesystem paths, so exclude them from public reports.
            box.IncludeConfig(Config, "Artwork.Picture folders");
            box.AddSummary(() =>
            {
                int count = 0, following = 0;
                foreach (var c in Store.All)
                {
                    count++;
                    if (c.FollowLive) following++;
                }
                return "version " + Version +
                    ", charts: " + count +
                    ", followLive: " + following +
                    ", chartOpen: " + (ChartMode.Current != null) +
                    ", mapMenu: " + (MapMenu != null && MapMenu.Value) +
                    ", mapPurchasedBoats: " + (MapIncludePurchasedBoats != null && MapIncludePurchasedBoats.Value) +
                    ", desktopSync: " + DesktopSync.IsEnabled + "/" + DesktopSync.IsConnected;
            });
            box.AddFile("state.txt", () =>
            {
                var sb = new System.Text.StringBuilder();
                sb.AppendLine("Chartroom at Sea " + Version);
                sb.AppendLine("Clock%: " + ChartData.ClockPercent.ToString("F2", System.Globalization.CultureInfo.InvariantCulture));
                sb.AppendLine("MapMenu: " + (MapMenu != null && MapMenu.Value));
                sb.AppendLine("MapIncludePurchasedBoats: " + (MapIncludePurchasedBoats != null && MapIncludePurchasedBoats.Value));
                sb.AppendLine("VoyageMenu: " + (VoyageMenu != null && VoyageMenu.Value));
                sb.AppendLine("DesktopSync: enabled=" + DesktopSync.IsEnabled + " connected=" + DesktopSync.IsConnected);
                sb.AppendLine("ChartOpen: " + (ChartMode.Current != null));
                int index = 0;
                foreach (var c in Store.All)
                {
                    sb.AppendLine("Chart[" + index + "]: features=" + c.Features.Count +
                        " searches=" + c.Searches.Count +
                        " track=" + c.Track.Count +
                        " fixes=" + c.NavigatorFixes.Count +
                        " legs=" + c.NavigatorTrack.Count +
                        " notes=" + c.Notes.Count +
                        " art=" + c.Art.Count +
                        " followLive=" + c.FollowLive +
                        " mapBoats=" + c.Layer("mapBoats") +
                        " clock=" + c.MilesClock.ToString("F2", System.Globalization.CultureInfo.InvariantCulture));
                    index++;
                }
                return sb.ToString();
            }, inSessions: true);
        }

        private void Awake()
        {
            Log = Logger;
            Instance = this;
            ChartKey = Config.Bind("Controls", "Chart key", new KeyboardShortcut(UnityEngine.KeyCode.E),
                "Opens the chart you are looking at, and puts it down again.");
            InventoryOpenModifier = Config.Bind("Controls", "Inventory open modifier", "Shift",
                new ConfigDescription("Modifier key held with 1-5 to withdraw a chart straight into chart mode (matches left or right key).",
                    new AcceptableValueList<string>("Shift", "Ctrl", "Alt")));
            SheetLayout.InventoryOpenModifier = InventoryOpenModifier.Value;
            InventoryOpenModifier.SettingChanged += (_, __) => { SheetLayout.InventoryOpenModifier = InventoryOpenModifier.Value; RedrawAllParchments(); };
            QuickMapGameCharts = Config.Bind("Controls", "Inventory open includes game charts", false,
                "Allows the inventory open modifier + 1-5 to also open vanilla game charts and Climate wind charts straight into chart mode.");
            RightClickTool = Config.Bind("Controls", "Right click tool", "Measure",
                new ConfigDescription("The chart tool right click uses while the chart is open. Middle click always moves the chart.",
                    new AcceptableValueList<string>("Measure", "Add location", "Select & pan", "Add note", "Encounter", "Plot route", "Rough area", "Search area", "Add wind")));
            LockedPrompt = Config.Bind("Controls", "Show prompt when locked", true,
                "Shows the open chart prompt and highlight on a chart locked with a hammer.");
            FavouriteBrushes = Config.Bind("Tools", "Favourite brushes", "",
                "Brushes pinned in Draw. Use the favourite buttons on the chart to change this list.");
            CollapsedItemGroups = Config.Bind("Tools", "Collapsed item groups", "hidden",
                "Groups folded up in Chart items. Click a group's heading on the chart to change this list.");
            CollapsedItemGroups.SettingChanged += (_, __) =>
            {
                if (ChartMode.Ui != null) ChartMode.Ui.CollapsedGroups = ReadItemGroups();
                RedrawAllParchments();
            };
            ItemSort = Config.Bind("Tools", "Sort chart items", SheetLayout.SortOldest,
                new ConfigDescription("Order of the items within each group of Chart items. The Sort button on the chart changes this too.",
                    new AcceptableValueList<string>(SheetLayout.ItemSorts)));
            ItemSort.SettingChanged += (_, __) =>
            {
                if (ChartMode.Ui != null) ChartMode.Ui.ItemsSort = ItemSort.Value;
                RedrawAllParchments();
            };
            var recent = Config.Bind("Tools", "Navigator fixes per tool", 0,
                new ConfigDescription("CREW MOD ONLY: Show only the latest readings from each instrument. Zero shows all readings.", new AcceptableValueRange<int>(0, 50)));
            ChartData.RecentFixLimit = recent.Value;
            recent.SettingChanged += (_, __) => { ChartData.RecentFixLimit = recent.Value; RedrawAllParchments(); };
            SearchPoints = Config.Bind("Tools", "Compass points", 16,
                new ConfigDescription("Number of compass points Search area snaps to.", new AcceptableValueList<int>(8, 16, 32)));
            ToolbarPosition = Config.Bind("Tools", "Tool bar position", SheetLayout.ToolbarLeft,
                new ConfigDescription("Where the chart tool bar sits on the parchment. Top and Bottom stay icon-only.",
                    new AcceptableValueList<string>(SheetLayout.ToolbarPositions)));
            SheetLayout.ToolbarPosition = ToolbarPosition.Value;
            ToolbarPosition.SettingChanged += (_, __) =>
            {
                SheetLayout.ToolbarPosition = ToolbarPosition.Value;
                if (ChartMode.Ui != null && SheetLayout.ToolbarHorizontal)
                {
                    ChartMode.Ui.ToolsExpanded = false;
                    ChartMode.Ui.RailHoverExpanded = false;
                }
                RedrawAllParchments();
            };
            PictureFolders = Config.Bind("Artwork", "Picture folders", "",
                "Folders to choose artwork from, separated by |. Subfolders are included. PNG, JPEG, GIF and BMP are supported everywhere; WebP is supported on Windows. Example: D:\\Art | E:\\Sailwind\\Charts");
            var outlines = Config.Bind("Chart", "Line outlines", true,
                "Gives lines, arrows and marks drawn on the chart a thin black outline so they stand out from the paper.");
            ChartRenderer.LineOutlines = outlines.Value;
            outlines.SettingChanged += (_, __) => { ChartRenderer.LineOutlines = outlines.Value; RedrawAllParchments(); };
            GameCharts = Config.Bind("Chart", "Tools on game charts", true,
                new ConfigDescription("Lets the chart key open vanilla game charts for custom charting", null, new ConfigurationManagerAttributes { Order = 101 }));
            GameCharts.SettingChanged += (_, __) =>
            {
                if (!GameCharts.Value && ChartMode.Current is GameChart) ChartMode.Close();
                RedrawAllParchments();
            };
            MapMenu = Config.Bind("Chart", "Enable map menu", false,
                new ConfigDescription("Adds the Map menu to the chart which shows options to display real map locations", null, new ConfigurationManagerAttributes { Order = 100 }));
            MapIncludePurchasedBoats = Config.Bind("Chart", "Map shows purchased boats", true,
                new ConfigDescription("Includes already-purchased boats on the Map menu's Show boats layer. Turn off to show only boats for sale.", null, new ConfigurationManagerAttributes { Order = 99 }));
            MapIncludePurchasedBoats.SettingChanged += (_, __) => { GameWorld.ClearBoatCache(); RedrawAllParchments(); };
            VoyageMenu = Config.Bind("Chart", "Enable voyage menu", true,
                new ConfigDescription("Shows the Voyage menu on the chart for Voyage Recorder tracks and voyage comparisons.", null, new ConfigurationManagerAttributes { Order = 99 }));
            const string realisticSkies = "Realistic Skies";
            var calendar = Config.Bind("Chart", "Season calendar", "Climate",
                new ConfigDescription("Choose season names and recorded wind colours. Day 0 is Winter 1 in Climate or Autumn 1 in Realistic Skies. The Climate winds panel keeps Climate dates for 365-day years.",
                    new AcceptableValueList<string>("Climate", realisticSkies), new ConfigurationManagerAttributes { Order = 98 }));
            ChartWinds.RealisticSkiesCalendar = calendar.Value == realisticSkies;
            calendar.SettingChanged += (_, __) =>
            {
                ChartWinds.RealisticSkiesCalendar = calendar.Value == realisticSkies;
                RedrawAllParchments();
            };
            ClimateWindsColourblind = Config.Bind("Chart", "Climate winds colourblind", false,
                new ConfigDescription("Draws Climate winds in ink opacity and thickness instead of the blue-to-red colour ramp.", null, new ConfigurationManagerAttributes { Order = 98 }));
            TutorialSeen = Config.Bind("Chart", "Tutorial seen", false,
                new ConfigDescription("Set once the first-run tutorial prompt has been seen or dismissed. Turn off to show the welcome prompt again on the next chart.", null, new ConfigurationManagerAttributes { Order = 97 }));
            HideCoordinates = Config.Bind("Chart", "Hide coordinates", false,
                new ConfigDescription("Hides latitude and longitude coordinates on the grid and in inspectors.", null, new ConfigurationManagerAttributes { Order = 90 }));
            HideTimeReadouts = Config.Bind("Chart", "Hide time readouts", false,
                new ConfigDescription("Hides estimated passage time readouts on measure lines, kept lines, and routes.", null, new ConfigurationManagerAttributes { Order = 89 }));
            HideDistances = Config.Bind("Chart", "Hide distances", false,
                new ConfigDescription("Hides distance readouts (nm) on measure lines, kept lines, and routes.", null, new ConfigurationManagerAttributes { Order = 88 }));
            DesktopSyncEnabled = Config.Bind("Sync", "Sync with desktop Chartroom", true,
                "Allows opted-in charts to connect live to desktop Chartroom on this PC (127.0.0.1). Turn on Connect to Sailwind under File > Game link in desktop Chartroom as well.");
            DesktopSyncPort = Config.Bind("Sync", "Desktop Chartroom port", 47821,
                "Local port used to connect to desktop Chartroom (default 47821).");
            HighlightColor = BindColor("Chart", "Highlight color", ChartRenderer.DefaultHighlight, "Changes highlight color", c => ChartRenderer.Highlight = c, order: 50);
            InkColor = BindColor("Chart", "Text and ink color", ChartRenderer.DefaultInk, "Color of chart text and general ink.", c => ChartRenderer.InkColor = c, order: 49);
            GridColor = BindColor("Chart", "Grid color", ChartRenderer.DefaultGrid, "Color of latitude and longitude grid lines.", c => ChartRenderer.GridColor = c, order: 48);
            PanelColor = BindColor("Chart", "Panel color", ChartRenderer.DefaultPanel, "Tints the panels, popout menus and overlays.", c => ChartRenderer.PanelColor = c, order: 47, useAlpha: false);
            ChartBackground = Config.Bind("Chart", "Chart background", PaperTheme.DefaultBackground,
                new ConfigDescription("Background texture for sea charts. Ocean options reuse Sailwind's own map textures locally as a painted wash inside the chart grid. Shown on both open and closed charts.",
                    new AcceptableValueList<string>(PaperTheme.Backgrounds), new ConfigurationManagerAttributes { Order = 52 }));
            PaperTheme.Background = ChartBackground.Value;
            ChartBackground.SettingChanged += (_, __) => { PaperTheme.Background = ChartBackground.Value; PaperTheme.Apply(); };
            ParchmentColor = BindColor("Chart", "Parchment color", ChartRenderer.DefaultParchment,
                "Tints the sea chart paper, ocean background, and open-chart panel fills. Darken to reduce glare in sunlight or lantern light.",
                c => { PaperTheme.ParchmentTint = c; PaperTheme.Apply(); }, order: 51, useAlpha: false);
            // Renamed from "Route color" and "Wind color" when they stopped being black by default, so existing
            // configs, which hold the old black, take the new colours.
            RouteColor = BindColor("Chart", "Route line color", ChartRenderer.DefaultRoute, "Color of plotted and saved routes.", c => ChartRenderer.RouteColor = c, order: 46);
            WindColor = BindColor("Chart", "Wind arrow color", ChartRenderer.DefaultWind, "Color of placed wind arrows.", c => ChartRenderer.WindColor = c, order: 45);
            EncounterColor = BindColor("Chart", "Encounter color", ChartRenderer.DefaultEncounter, "Color of encounter icons.", c => ChartRenderer.EncounterColor = c, order: 45);
            BoatColor = BindColor("Chart", "Boat color", ChartRenderer.DefaultBoat, "Color of boat markers.", c => ChartRenderer.BoatColor = c, order: 44);
            TrackDayColor = BindColor("Chart", "Track day color", ChartRenderer.DefaultTrackDay, "Color of Voyage Recorder track lines, day dots, and latest position.", c => ChartRenderer.TrackDayColor = c, order: 43);
            TrackNightColor = BindColor("Chart", "Track night color", ChartRenderer.DefaultTrackNight, "Color of Voyage Recorder night position rings.", c => ChartRenderer.TrackNightColor = c, order: 42);
            TrackWindColor = BindColor("Chart", "Track wind color", ChartRenderer.DefaultTrackWind, "Color of wind arrows without a recorded game time.", c => ChartRenderer.TrackWindColor = c, order: 41);
            for (int i = 0; i < ChartData.Seasons.Length; i++)
            {
                int index = i;
                string season = ChartData.Seasons[index];
                BindColor("Chart", season + " track wind color", ChartRenderer.SeasonalWind[index],
                    "Color of recorded wind arrows in the middle of " + season.ToLowerInvariant() + ". Colors blend between seasons.",
                    c => ChartRenderer.SeasonalWind[index] = c, order: 40 - index);
            }
            NavigatorFixColor = BindColor("Chart", "Navigator fix color", ChartRenderer.DefaultNavigatorFix, "CREW MOD ONLY: Color of Voyage Recorder navigator fixes and the navigator's track.", c => ChartRenderer.NavigatorFixColor = c, order: 36);
            RegisterBlackBox();
            GameWorld.Install();
            ChartShops.Install();
            VoyageFollower.Install(gameObject);
            DesktopSync.Install(gameObject);
            DesktopSyncEnabled.SettingChanged += (_, __) => DesktopSync.OnSettingsChanged();
            DesktopSyncPort.SettingChanged += (_, __) => DesktopSync.OnSettingsChanged();
            ChartMap.Enabled = MapMenu.Value;
            MapMenu.SettingChanged += (_, __) =>
            {
                ChartMap.Enabled = MapMenu.Value; // the map islands show only while the Map menu is on
                if (ChartMode.Ui != null)
                {
                    ChartMode.Ui.MapMenu = MapMenu.Value;
                    if (!MapMenu.Value && ChartMode.Ui.OpenMenu == "Map") ChartMode.Ui.OpenMenu = null;
                }
                RedrawAllParchments();
            };
            VoyageMenu.SettingChanged += (_, __) =>
            {
                if (ChartMode.Ui != null)
                {
                    ChartMode.Ui.VoyageMenu = VoyageMenu.Value;
                    if (!VoyageMenu.Value && ChartMode.Ui.OpenMenu == "Voyage") ChartMode.Ui.OpenMenu = null;
                }
                RedrawAllParchments();
            };
            ClimateWindsColourblind.SettingChanged += (_, __) =>
            {
                if (ChartMode.Ui != null) ChartMode.Ui.ClimateColourblind = ClimateWindsColourblind.Value;
                RedrawAllParchments();
            };
            SheetLayout.HideCoordinates = HideCoordinates.Value;
            SheetLayout.HideTimeReadouts = HideTimeReadouts.Value;
            SheetLayout.HideDistances = HideDistances.Value;
            HideCoordinates.SettingChanged += (_, __) => { SheetLayout.HideCoordinates = HideCoordinates.Value; RedrawAllParchments(); };
            HideTimeReadouts.SettingChanged += (_, __) => { SheetLayout.HideTimeReadouts = HideTimeReadouts.Value; RedrawAllParchments(); };
            HideDistances.SettingChanged += (_, __) => { SheetLayout.HideDistances = HideDistances.Value; RedrawAllParchments(); };
            var harmony = new Harmony(Guid);
            Patch(harmony, typeof(PrefabsDirectory), "Start", nameof(Patches.DirectoryStartPrefix), prefix: true);
            Patch(harmony, typeof(SaveLoadManager), "LoadModData", nameof(Patches.LoadModDataPostfix), prefix: false);
            Patch(harmony, typeof(SaveLoadManager), "SaveModData", nameof(Patches.SaveModDataPrefix), prefix: true);
            Patch(harmony, typeof(StartMenu), "LateUpdate", nameof(Patches.StartMenuLateUpdatePrefix), prefix: true);
            var hotkeys = AccessTools.DeclaredMethod(typeof(InventoryHotkeys), "Update");
            if (hotkeys != null)
                harmony.Patch(hotkeys,
                    prefix: new HarmonyMethod(AccessTools.Method(typeof(Patches), nameof(Patches.InventoryHotkeysPrefix))),
                    postfix: new HarmonyMethod(AccessTools.Method(typeof(Patches), nameof(Patches.InventoryHotkeysPostfix))));
            else
                Log.LogError("InventoryHotkeys.Update was not found, so part of Chartroom at Sea will not work.");
            Patch(harmony, typeof(GoPointer), "DoRaycast", nameof(Patches.DoRaycastPostfix), prefix: false);
            Patch(harmony, typeof(GoPointerTargeter), "DisplayTargeter", nameof(Patches.DisplayTargeterPostfix), prefix: false);
            Patch(harmony, typeof(ItemRigidbody), "LateUpdate", nameof(Patches.ItemLateUpdatePostfix), prefix: false);
            Patch(harmony, typeof(LookUI), "ShowLookText", nameof(Patches.ShowLookTextPostfix), prefix: false);
            Patch(harmony, typeof(ShipItemFoldable), "OnLoad", nameof(Patches.FoldableLoadPostfix), prefix: false);
            Patch(harmony, typeof(ShipItem), "UpdateLookText", nameof(Patches.UpdateLookTextPostfix), prefix: false);
            FoundLoot.Install(Config);
            RadRefinementsCompat.Install(harmony);
        }

        internal static HashSet<string> ReadItemGroups() =>
            new HashSet<string>(CollapsedItemGroups.Value.Split(',').Select(g => g.Trim()).Where(g => g.Length > 0));

        internal static void ToggleItemGroup(string group)
        {
            var groups = ReadItemGroups();
            if (!groups.Remove(group)) groups.Add(group);
            CollapsedItemGroups.Value = string.Join(",", groups);
        }

        /// <summary>Every sea chart and game chart, drawn again.</summary>
        internal static void RedrawAllParchments()
        {
            foreach (var parchment in UnityEngine.Object.FindObjectsOfType<ChartParchment>()) parchment.Redraw();
            foreach (var chart in GameChart.All()) chart.Redraw();
        }

        private ConfigEntry<UnityEngine.Color> BindColor(string section, string key, UnityEngine.Color fallback, string description, Action<UnityEngine.Color> apply, int order, bool useAlpha = true)
        {
            var desc = new ConfigDescription(description, null, new ConfigurationManagerAttributes
            {
                Order = order,
                CustomDrawer = useAlpha ? (Action<ConfigEntryBase>)DrawColor : DrawColorRgb
            });
            var entry = Config.Bind(section, key, fallback, desc);
            apply(entry.Value);
            entry.SettingChanged += (_, __) =>
            {
                apply(entry.Value);
                RedrawAllParchments();
            };
            return entry;
        }

        private static UnityEngine.Texture2D swatchTex, checkerTex;
        private static readonly System.Collections.Generic.Dictionary<ConfigEntryBase, (UnityEngine.Color Color, string Draft)> HexDrafts = new System.Collections.Generic.Dictionary<ConfigEntryBase, (UnityEngine.Color, string)>();

        private static void DrawColor(ConfigEntryBase entry) => DrawColorCore(entry, useAlpha: true);

        private static void DrawColorRgb(ConfigEntryBase entry) => DrawColorCore(entry, useAlpha: false);

        private static void DrawColorCore(ConfigEntryBase entry, bool useAlpha)
        {
            var c = (UnityEngine.Color)entry.BoxedValue;
            if (swatchTex == null)
            {
                swatchTex = new UnityEngine.Texture2D(1, 1);
                swatchTex.SetPixel(0, 0, UnityEngine.Color.white);
                swatchTex.Apply();
            }
            if (useAlpha && checkerTex == null)
            {
                checkerTex = new UnityEngine.Texture2D(12, 12) { filterMode = UnityEngine.FilterMode.Point, wrapMode = UnityEngine.TextureWrapMode.Repeat };
                var light = new UnityEngine.Color32(190, 190, 190, 255);
                var dark = new UnityEngine.Color32(115, 115, 115, 255);
                for (int y = 0; y < 12; y++)
                    for (int x = 0; x < 12; x++)
                        checkerTex.SetPixel(x, y, ((x / 6) + (y / 6)) % 2 == 0 ? light : dark);
                checkerTex.Apply();
            }

            UnityEngine.GUILayout.BeginVertical(UnityEngine.GUILayout.ExpandWidth(true));

            // Row 1: color preview box (checkerboard only when opacity is editable) + editable hex code.
            UnityEngine.GUILayout.BeginHorizontal(UnityEngine.GUILayout.ExpandWidth(true));
            var swatchRect = UnityEngine.GUILayoutUtility.GetRect(56, 22, UnityEngine.GUILayout.Width(56), UnityEngine.GUILayout.Height(22));
            var prev = UnityEngine.GUI.color;
            UnityEngine.GUI.color = new UnityEngine.Color(0.25f, 0.25f, 0.25f, 1f);
            UnityEngine.GUI.DrawTexture(swatchRect, swatchTex);
            var inner = new UnityEngine.Rect(swatchRect.x + 1, swatchRect.y + 1, swatchRect.width - 2, swatchRect.height - 2);
            if (useAlpha)
            {
                UnityEngine.GUI.color = UnityEngine.Color.white;
                UnityEngine.GUI.DrawTextureWithTexCoords(inner, checkerTex, new UnityEngine.Rect(0, 0, inner.width / 12f, inner.height / 12f));
            }
            UnityEngine.GUI.color = useAlpha ? c : new UnityEngine.Color(c.r, c.g, c.b, 1f);
            UnityEngine.GUI.DrawTexture(inner, swatchTex);
            UnityEngine.GUI.color = prev;

            UnityEngine.GUILayout.Space(6);
            string currentHex = "#" + (useAlpha ? UnityEngine.ColorUtility.ToHtmlStringRGBA(c) : UnityEngine.ColorUtility.ToHtmlStringRGB(c));
            string draft = HexDrafts.TryGetValue(entry, out var saved) && saved.Color == c ? saved.Draft : currentHex;
            string edited = UnityEngine.GUILayout.TextField(draft, useAlpha ? 9 : 7, UnityEngine.GUILayout.Width(useAlpha ? 86 : 72));
            if (edited != draft)
            {
                string candidate = edited.StartsWith("#") ? edited : "#" + edited;
                bool validLength = candidate.Length == 7 || (useAlpha && candidate.Length == 9);
                if (validLength && UnityEngine.ColorUtility.TryParseHtmlString(candidate, out var parsed))
                {
                    if (!useAlpha) parsed.a = c.a;
                    c = parsed;
                    entry.BoxedValue = c;
                    HexDrafts[entry] = (c, edited);
                }
                else
                {
                    HexDrafts[entry] = (c, edited);
                }
            }
            UnityEngine.GUILayout.FlexibleSpace();
            UnityEngine.GUILayout.EndHorizontal();

            // Row 2: R, G, B (and Opacity when used) sliders with clear labels.
            UnityEngine.GUILayout.BeginHorizontal(UnityEngine.GUILayout.ExpandWidth(true));
            float r = ChannelSlider("R", c.r, 14);
            float g = ChannelSlider("G", c.g, 14);
            float b = ChannelSlider("B", c.b, 14);
            float a = useAlpha ? ChannelSlider("Opacity", c.a, 48) : c.a;
            UnityEngine.GUILayout.EndHorizontal();

            UnityEngine.GUILayout.EndVertical();

            if (!UnityEngine.Mathf.Approximately(r, c.r) || !UnityEngine.Mathf.Approximately(g, c.g) ||
                !UnityEngine.Mathf.Approximately(b, c.b) || !UnityEngine.Mathf.Approximately(a, c.a))
            {
                var updated = new UnityEngine.Color(r, g, b, a);
                entry.BoxedValue = updated;
                HexDrafts[entry] = (updated, "#" + (useAlpha ? UnityEngine.ColorUtility.ToHtmlStringRGBA(updated) : UnityEngine.ColorUtility.ToHtmlStringRGB(updated)));
            }
        }

        private static float ChannelSlider(string label, float value, float labelWidth)
        {
            UnityEngine.GUILayout.Label(label, UnityEngine.GUILayout.Width(labelWidth));
            float next = UnityEngine.GUILayout.HorizontalSlider(value, 0f, 1f, UnityEngine.GUILayout.ExpandWidth(true));
            UnityEngine.GUILayout.Space(4);
            return next;
        }

        private static void Patch(Harmony harmony, Type type, string method, string patch, bool prefix)
        {
            var original = AccessTools.DeclaredMethod(type, method);
            if (original == null)
            {
                Log.LogError(type.Name + "." + method + " was not found, so part of Chartroom at Sea will not work.");
                return;
            }
            var hook = new HarmonyMethod(AccessTools.Method(typeof(Patches), patch));
            if (prefix) harmony.Patch(original, prefix: hook);
            else harmony.Patch(original, postfix: hook);
        }

        private static class Patches
        {
            internal static void DirectoryStartPrefix(PrefabsDirectory __instance) => Guard(() => { PaperTheme.CaptureSources(__instance); ParchmentTemplate.Register(__instance); ChartBottle.Register(__instance); ChartShops.StockLoaded(); });

            internal static void LoadModDataPostfix() => Guard(() =>
            {
                string text = null;
                GameState.modData?.TryGetValue(ChartStore.Key, out text);
                // Older charts are rescaled to the clock as they are read, so it is read first.
                ReadClock();
                string error = Store.Load(text);
                FoundLoot.Load(GameState.modData);
                searchCheckDue = error == null;
                if (error != null)
                    Log.LogError("Charts in this save could not be read (" + error + "). They are left untouched and new chart edits will not be saved.");
                else
                    DesktopSync.OnSaveLoaded();
                // The game builds its items before their charts are read, so they are drawn again now.
                RedrawAllParchments();
            });

            internal static void SaveModDataPrefix() => Guard(() =>
            {
                // Charts of items the game no longer has (sold, broken, or found at sea and left behind) go too.
                var items = new System.Collections.Generic.HashSet<int>();
                foreach (var saveable in SaveLoadManager.instance.GetCurrentPrefabs())
                    if (saveable) items.Add(saveable.instanceId);
                // Items on a boat out of range, in a house on an unloaded island or on a sunk boat are kept as data
                // only, and saved from there, as the game saves them.
                foreach (var owner in SaveLoadManager.instance.GetCurrentObjects())
                    if (owner && owner.localItems && owner.localItems.HasLocalItems())
                        foreach (var data in owner.localItems.GetCachedItems()) items.Add(data.instanceId);
                Store.Prune(items);
                Store.WriteTo(GameState.modData);
                FoundLoot.Bag.WriteTo(GameState.modData);
            });

            // Escape at the chart puts it down; the settings menu opens only when no chart is open.
            internal static bool StartMenuLateUpdatePrefix()
            {
                try { return !ChartMode.ConsumeEscape(); }
                catch (Exception error) { Log.LogError(error); return true; }
            }

            // The number keys swap inventory slots even with the cursor out; block them while typing, in file dialogs,
            // or when looking at a table/wall chart. Modifier + 1-5 withdraws a chart straight into chart mode, while
            // plain 1-5 withdraws it closed for placing. When holding an open chart outside text fields, 1-5 closes
            // it and lets Sailwind stow it if the pressed slot is empty.
            internal static bool InventoryHotkeysPrefix(InventoryHotkeys __instance, out bool __state)
            {
                __state = false;
                try
                {
                    var pointer = __instance ? __instance.GetComponent<GoPointer>() : null;
                    int slotIndex = PressedInventorySlot();
                    if (ChartMode.Current == null)
                    {
                        __state = slotIndex >= 0 && pointer && pointer.GetHeldItem() == null && OpenModifierDown();
                        return true;
                    }
                    if (slotIndex < 0) return false;
                    if (UnityEngine.Time.timeScale <= 0f || ChartMode.JustOpened || ChartMode.Ui?.FocusedField != null || ChartMode.Ui?.FileMode != null)
                        return false;
                    if (!QuickMap.IsHeldOpenChart(pointer)) return false;
                    var slots = GPButtonInventorySlot.inventorySlots;
                    if (slots == null || slotIndex >= slots.Length || !slots[slotIndex] || slots[slotIndex].currentItem)
                        return false; // target slot is full: keep the chart open
                    ChartMode.Close();
                    return true;
                }
                catch (Exception error) { Log.LogError(error); return ChartMode.Current == null; }
            }

            internal static void InventoryHotkeysPostfix(InventoryHotkeys __instance, bool __state) => Guard(() =>
            {
                if (!__state) return;
                if (ChartMode.Current != null || UnityEngine.Time.timeScale <= 0f || GameState.inCursorMenu || GameState.sleeping || GameState.inBed != null || BoatCamera.on)
                    return;
                var pointer = __instance ? __instance.GetComponent<GoPointer>() : null;
                var held = pointer ? pointer.GetHeldItem() : null;
                if (held) QuickMap.TryOpenHeldChart(held);
            });

            private static bool OpenModifierDown()
            {
                switch (InventoryOpenModifier?.Value)
                {
                    case "Ctrl":
                        return UnityEngine.Input.GetKey(UnityEngine.KeyCode.LeftControl)
                            || UnityEngine.Input.GetKey(UnityEngine.KeyCode.RightControl);
                    case "Alt":
                        return UnityEngine.Input.GetKey(UnityEngine.KeyCode.LeftAlt)
                            || UnityEngine.Input.GetKey(UnityEngine.KeyCode.RightAlt);
                    default:
                        return UnityEngine.Input.GetKey(UnityEngine.KeyCode.LeftShift)
                            || UnityEngine.Input.GetKey(UnityEngine.KeyCode.RightShift);
                }
            }

            private static int PressedInventorySlot()
            {
                if (UnityEngine.Input.GetKeyDown(UnityEngine.KeyCode.Alpha1)) return 0;
                if (UnityEngine.Input.GetKeyDown(UnityEngine.KeyCode.Alpha2)) return 1;
                if (UnityEngine.Input.GetKeyDown(UnityEngine.KeyCode.Alpha3)) return 2;
                if (UnityEngine.Input.GetKeyDown(UnityEngine.KeyCode.Alpha4)) return 3;
                if (UnityEngine.Input.GetKeyDown(UnityEngine.KeyCode.Alpha5)) return 4;
                return -1;
            }

            internal static void FoldableLoadPostfix(ShipItemFoldable __instance) => Guard(() => GameChart.Attach(__instance));

            internal static void UpdateLookTextPostfix(ShipItem __instance) => Guard(() => GameChart.UpdateLookText(__instance));

            internal static void DoRaycastPostfix(GoPointer __instance) => Guard(() => ChartParchment.TargetLocked(__instance));

            // Runs for every item every frame, so it is left out of Guard and its allocation.
            internal static void ItemLateUpdatePostfix(ItemRigidbody __instance)
            {
                if (__instance.GetShipItem() is ChartParchment parchment) parchment.StandOffSlot(__instance);
            }

            internal static void DisplayTargeterPostfix(GoPointerTargeter __instance) => Guard(() => ChartParchment.SizePreview(__instance));

            internal static void ShowLookTextPostfix(LookUI __instance, GoPointerButton button) =>
                Guard(() => ChartParchment.ClearLockedControls(__instance, button));

            private static void Guard(Action action)
            {
                try { action(); }
                catch (Exception error) { Log.LogError(error); }
            }
        }
    }
}
