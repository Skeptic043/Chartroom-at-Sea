using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace ChartroomAtSea
{
    [BepInPlugin(Guid, Name, Version)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.skeptic043.sailwind.chartroomatsea";
        public const string Name = "Chartroom at Sea";
        public const string Version = "0.4.8";

        internal static ManualLogSource Log;
        // Sailwind plays one game per launch (quitting exits the game). A new game starts with no charts; loading
        // a save replaces them with the save's own in LoadModData, before any loaded parchment draws itself.
        internal static readonly ChartStore Store = new ChartStore();

        /// <summary>Opens and closes a parchment's chart. E is free by default: Sailwind binds it to nothing in use.</summary>
        internal static ConfigEntry<KeyboardShortcut> ChartKey;
        /// <summary>The chart tool right click uses, whichever tool is picked for left click.</summary>
        internal static ConfigEntry<string> RightClickTool;
        internal static ConfigEntry<int> SearchPoints;
        internal static ConfigEntry<string> FavouriteBrushes;
        internal static ConfigEntry<string> PictureFolders;
        /// <summary>Shows the Map menu, whose layers reveal where things really are. Off by default.</summary>
        internal static ConfigEntry<bool> MapMenu;
        /// <summary>Optional realism toggles to hide coordinates, passage times, or distance readouts.</summary>
        internal static ConfigEntry<bool> HideCoordinates;
        internal static ConfigEntry<bool> HideTimeReadouts;
        internal static ConfigEntry<bool> HideDistances;
        /// <summary>Connects locally to desktop Sailwind Chartroom for opted-in parchments.</summary>
        internal static ConfigEntry<bool> DesktopSyncEnabled;
        internal static ConfigEntry<int> DesktopSyncPort;
        /// <summary>The ink for selected items and switched-on options, as a hex colour.</summary>
        internal static ConfigEntry<UnityEngine.Color> HighlightColor;
        internal static ConfigEntry<UnityEngine.Color> TrackDayColor;
        internal static ConfigEntry<UnityEngine.Color> TrackNightColor;
        internal static ConfigEntry<UnityEngine.Color> TrackWindColor;
        internal static ConfigEntry<UnityEngine.Color> NavigatorFixColor;

        private void Awake()
        {
            Log = Logger;
            ChartKey = Config.Bind("Controls", "Chart key", new KeyboardShortcut(UnityEngine.KeyCode.E),
                "Opens the chart of the parchment you are looking at, and puts it down again.");
            RightClickTool = Config.Bind("Controls", "Right click tool", "Measure",
                new ConfigDescription("The chart tool right click uses while the chart is open. Middle click always moves the chart.",
                    new AcceptableValueList<string>("Measure", "Add location", "Select & pan", "Add note", "Encounter", "Plot route", "Rough area", "Search area", "Add wind")));
            FavouriteBrushes = Config.Bind("Tools", "Favourite brushes", "",
                "Brushes pinned in Draw. Use the favourite buttons on the parchment to change this list.");
            SearchPoints = Config.Bind("Tools", "Compass points", 16,
                new ConfigDescription("Number of compass points Search area snaps to.", new AcceptableValueList<int>(8, 16, 32)));
            PictureFolders = Config.Bind("Artwork", "Picture folders", "",
                "Folders to choose artwork from, separated by |. Subfolders are included. PNG, JPEG, GIF and BMP are supported everywhere; WebP is supported on Windows. Example: D:\\Art | E:\\Sailwind\\Charts");
            MapMenu = Config.Bind("Chart", "Enable map menu", false,
                "Adds the Map menu to the chart which shows options to display real map locations");
            HideCoordinates = Config.Bind("Chart", "Hide coordinates", false,
                "Hides latitude and longitude coordinates on the grid and in inspectors.");
            HideTimeReadouts = Config.Bind("Chart", "Hide time readouts", false,
                "Hides estimated passage time readouts on measure lines, kept lines, and routes.");
            HideDistances = Config.Bind("Chart", "Hide distances", false,
                "Hides distance readouts (nm) on measure lines, kept lines, and routes.");
            DesktopSyncEnabled = Config.Bind("Sync", "Sync with desktop Chartroom", true,
                "Allows opted-in parchments to connect live to desktop Sailwind Chartroom on this PC (127.0.0.1). Turn on Connect to Sailwind under File > Game link in desktop Chartroom as well.");
            DesktopSyncPort = Config.Bind("Sync", "Desktop Chartroom port", 47821,
                "Local port used to connect to desktop Sailwind Chartroom (default 47821).");
            HighlightColor = BindColor("Chart", "Highlight color", ChartRenderer.DefaultHighlight, "Changes highlight color", c => ChartRenderer.Highlight = c);
            TrackDayColor = BindColor("Chart", "Track day color", ChartRenderer.DefaultTrackDay, "Color of Voyage Recorder track lines, day dots, and latest position.", c => ChartRenderer.TrackDayColor = c);
            TrackNightColor = BindColor("Chart", "Track night color", ChartRenderer.DefaultTrackNight, "Color of Voyage Recorder night position rings.", c => ChartRenderer.TrackNightColor = c);
            TrackWindColor = BindColor("Chart", "Track wind color", ChartRenderer.DefaultTrackWind, "Color of Voyage Recorder wind arrows.", c => ChartRenderer.TrackWindColor = c);
            NavigatorFixColor = BindColor("Chart", "Navigator fix color", ChartRenderer.DefaultNavigatorFix, "Color of Voyage Recorder navigator fixes.", c => ChartRenderer.NavigatorFixColor = c);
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
            Patch(harmony, typeof(InventoryHotkeys), "Update", nameof(Patches.InventoryHotkeysPrefix), prefix: true);
        }

        private static void RedrawAllParchments()
        {
            foreach (var parchment in UnityEngine.Object.FindObjectsOfType<ChartParchment>()) parchment.Redraw();
        }

        private ConfigEntry<UnityEngine.Color> BindColor(string section, string key, UnityEngine.Color fallback, string description, Action<UnityEngine.Color> apply)
        {
            var entry = Config.Bind(section, key, fallback, description);
            apply(entry.Value);
            entry.SettingChanged += (_, __) =>
            {
                apply(entry.Value);
                foreach (var parchment in UnityEngine.Object.FindObjectsOfType<ChartParchment>()) parchment.Redraw();
            };
            return entry;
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
            internal static void DirectoryStartPrefix(PrefabsDirectory __instance) => Guard(() => { ParchmentTemplate.Register(__instance); ChartShops.StockLoaded(); });

            internal static void LoadModDataPostfix() => Guard(() =>
            {
                string text = null;
                GameState.modData?.TryGetValue(ChartStore.Key, out text);
                string error = Store.Load(text);
                if (error != null)
                    Log.LogError("Charts in this save could not be read (" + error + "). They are left untouched and new chart edits will not be saved.");
                else
                    DesktopSync.OnSaveLoaded();
            });

            internal static void SaveModDataPrefix() => Guard(() => Store.WriteTo(GameState.modData));

            // Escape at the chart puts it down; the settings menu opens only when no chart is open.
            internal static bool StartMenuLateUpdatePrefix()
            {
                try { return !ChartMode.ConsumeEscape(); }
                catch (Exception error) { Log.LogError(error); return true; }
            }

            // The number keys swap inventory slots even with the cursor out; while a chart is open they are typing.
            internal static bool InventoryHotkeysPrefix() => !ChartMode.Current;

            private static void Guard(Action action)
            {
                try { action(); }
                catch (Exception error) { Log.LogError(error); }
            }
        }
    }
}
