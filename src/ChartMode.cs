using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace ChartroomAtSea
{
    /// <summary>
    /// An open parchment, held or lying anywhere. Borrows the game's own chart camera (already set up for Sailwind's rendering),
    /// frames the whole sheet, and turns the mouse and keyboard into chart actions the way desktop Chartroom does.
    /// The chart key or Escape puts it down again. The camera never moves while open: panning and zooming happen
    /// on the paper, so the menus and panels always stay in view.
    /// </summary>
    internal sealed partial class ChartMode : MonoBehaviour
    {
        public static IChartSheet Current { get; private set; }
        /// <summary>The open chart's menus, tool, text boxes and island library.</summary>
        public static ChartUiState Ui { get; private set; }
        /// <summary>True while the player is actively dragging a freehand stroke on the parchment.</summary>
        public static bool IsDrawingStroke => Current != null && Ui != null && Ui.Draft != null;
        /// <summary>True immediately after opening so the opening key press does not close it again.</summary>
        public static bool JustOpened => Current != null && instance && Time.unscaledTime - instance.openedAt < 0.25f;

        private const float FieldOfView = 40f;
        private const float DragThreshold = 6f; // sheet pixels before a press becomes a drag
        private const float DoubleClickTime = 0.4f, DoubleClickDistance = 16f;
        private const float CycleDistance = 8f; // repeated clicks this close step through stacked items

        private static ChartMode instance;
        private Camera cam;
        private Transform camParent;
        private Vector3 savedLocalPosition;
        private Quaternion savedLocalRotation;
        private float savedFov;
        private GameObject lookUI;
        private Color savedCrosshairColor;
        private bool mapPointerWasActive;
        private bool reportedReshown;
        private float openedAt;
        private const float EnterDuration = 0.22f;
        private bool hasEnterPose;
        private float enterElapsed;
        private Vector3 enterPos;
        private Quaternion enterRot;
        private float enterFov;
        private static int closedFrame = -1;

        private enum Drag { None, Pan, Move, Marquee, Measure, Area, Search, Wind, Resize, Draw, ArtSize, ArtRotate, Opacity, Thickness, ClimateDay }
        private SheetRect opacityTrack;
        private Drag drag;
        /// <summary>Where a press landed after snapping, and the mark or waypoint it snapped to.</summary>
        private GeoPoint pressPoint;
        private ChartItem pressAnchor;
        /// <summary>A press on a note or encounter that opens its popout if it is let go without dragging.</summary>
        private string pressOpens;
        private int pressButton = -1;
        private bool dragging;
        private Vector2 pressSheet, lastSheet;
        private float lastEmptyClickTime = -10f;
        private Vector2 lastEmptyClick;
        private string cycleSignature;
        private Vector2 cyclePoint;
        private int cycleIndex;
        private string fieldItemId;
        private float flashUntil;
        private float railHoverSince = -1f;
        private bool dirty;

        private bool Pressing => pressButton >= 0;

        public static void Open(IChartSheet parchment)
        {
            // The key press that closes a chart must not open it again in the same frame.
            if (Current != null || parchment == null || !parchment.Alive || Time.frameCount == closedFrame) return;
            var native = MapTableCamera.instance;
            if (!native || !native.cam || native.currentMap)
            {
                Plugin.Log.LogWarning("The chart camera is busy or missing, so the chart did not open.");
                return;
            }
            if (!instance) instance = new GameObject("Chartroom at Sea chart mode").AddComponent<ChartMode>();
            instance.Begin(parchment, native.cam);
        }

        public static void Close()
        {
            if (instance) instance.End();
        }

        /// <summary>
        /// Escape steps back one layer at a time, as in desktop Chartroom: out of a text box, then a measurement
        /// being drawn, then a menu, then the island library, then the boat library, then a note's popout, then
        /// back from another tool to Select &amp; pan (which finishes a route), then out of the chart. It never opens
        /// the settings menu while a chart is open.
        /// </summary>
        public static bool ConsumeEscape()
        {
            if (Current == null || Time.timeScale == 0f || !Input.GetKeyDown(KeyCode.Escape)) return false;
            // A note deleted or undone while open has no popout left to close.
            if (Ui.OpenNote != null && Current.Chart?.Item(Ui.OpenNote) == null) Ui.OpenNote = null;
            if (Ui.FocusedField != null) instance.CommitField();
            else if (Ui.TutorialWelcome) { Ui.TutorialWelcome = false; MarkTutorialSeen(); }
            else if (Ui.TutorialStep >= 0) { Ui.TutorialStep = -1; MarkTutorialSeen(); }
            else if (Ui.ControlsOpen) Ui.ControlsOpen = false;
            else if (Ui.FileMode != null) CloseFiles();
            else if (Ui.Placement != null) instance.SetTool("select");
            else if (Ui.Measuring) { Ui.Measuring = false; instance.pressButton = -1; }
            else if (Ui.OpenDropdown != null) Ui.OpenDropdown = null;
            else if (Ui.OpenMenu != null) Ui.OpenMenu = null;
            else if (Ui.LibraryOpen) Ui.LibraryOpen = false;
            else if (Ui.BoatsOpen) Ui.BoatsOpen = false;
            else if (Ui.CompareOpen) Ui.CompareOpen = false;
            else if (Ui.FollowConfirmOpen) Ui.FollowConfirmOpen = false;
            else if (Ui.Resolving != null) Ui.Resolving = null;
            else if (Ui.MarkingTrack) Ui.MarkingTrack = Ui.PlottingFixes = false;
            else if (Ui.OpenNote != null) Ui.OpenNote = null;
            else if (Ui.Tool != "select") instance.SetTool("select");
            else { Close(); return true; }
            instance.dirty = true;
            return true;
        }

        private void Begin(IChartSheet parchment, Camera nativeCam)
        {
            Current = parchment;
            // A large chart opens at its normal size, so it is framed as close as ever.
            parchment.Resize();
            // Open, the sheet widens so the panels sit beside a square map, past the paper's edges.
            SheetLayout.Width = SheetLayout.OpenWidth;
            parchment.Spread(true);
            var opened = parchment.Chart;
            // A game chart never syncs, so desktop keeps the last sea chart as the one in use.
            if (opened?.Print == null) DesktopSync.NotifyActiveParchment(parchment.ItemId);
            Ui = new ChartUiState
            {
                PrintedChart = opened?.Print != null,
                PaperSize = parchment is ChartParchment ? Plugin.Store.Size(parchment.ItemId) : 0f,
                MapMenu = Plugin.MapMenu.Value,
                VoyageMenu = Plugin.VoyageMenu.Value,
                ClimateColourblind = Plugin.ClimateWindsColourblind.Value,
                TutorialWelcome = !Plugin.TutorialSeen.Value,
                CollapsedGroups = Plugin.ReadItemGroups(),
                ItemsSort = Plugin.ItemSort.Value
            };
            foreach (string id in Plugin.FavouriteBrushes.Value.Split(','))
                if (Brush.Find(id) != null && !Ui.Favourites.Contains(id)) Ui.Favourites.Add(id);
            // A game chart opens on the middle of its print.
            opened?.OpenOnPrint(SheetLayout.Map(opened));
            cam = nativeCam;
            camParent = cam.transform.parent;
            savedLocalPosition = cam.transform.localPosition;
            savedLocalRotation = cam.transform.localRotation;
            savedFov = cam.fieldOfView;
            cam.fieldOfView = FieldOfView;
            var mainCam = Camera.main;
            if (mainCam)
            {
                hasEnterPose = true;
                enterElapsed = 0f;
                enterPos = mainCam.transform.position;
                enterRot = mainCam.transform.rotation;
                enterFov = mainCam.fieldOfView;
            }
            else hasEnterPose = false;
            Frame();
            cam.enabled = true;
            Refs.SetPlayerControl(false);
            MouseLook.ToggleMouseLook(false);
            MouseLook.ToggleMouseLookAndCursor(false);
            var look = FindObjectOfType<LookUI>();
            lookUI = look ? look.gameObject : null;
            if (Refs.mouseCrosshairMaterial) savedCrosshairColor = Refs.mouseCrosshairMaterial.color;
            var mapPointer = MapPointer;
            mapPointerWasActive = mapPointer && mapPointer.activeSelf;
            reportedReshown = false;
            HideWalkingAids();
            if (UISoundPlayer.instance) UISoundPlayer.instance.PlayParchmentSound();
            openedAt = Time.unscaledTime;
            pressButton = -1;
            dragging = false;
            drag = Drag.None;
            lastEmptyClickTime = -10f;
            cycleSignature = null;
            dirty = true;
        }

        private void End()
        {
            if (Current == null && !cam) return;
            if (Ui?.FocusedField != null) CommitField();
            var parchment = Current;
            Current = null;
            closedFrame = Time.frameCount;
            if (cam)
            {
                cam.enabled = false;
                if (cam.transform.parent != camParent) cam.transform.SetParent(camParent, false);
                cam.transform.localPosition = savedLocalPosition;
                cam.transform.localRotation = savedLocalRotation;
                cam.fieldOfView = savedFov;
            }
            cam = null;
            Refs.SetPlayerControl(true);
            MouseLook.ToggleMouseLook(true);
            MouseLook.ToggleMouseLookAndCursor(true);
            if (Refs.mouseCrosshairMaterial) Refs.mouseCrosshairMaterial.color = savedCrosshairColor;
            var mapPointer = MapPointer;
            if (mapPointer) mapPointer.SetActive(mapPointerWasActive);
            if (lookUI) lookUI.SetActive(true);
            lookUI = null;
            if (UISoundPlayer.instance) UISoundPlayer.instance.PlayParchmentSound();
            SheetLayout.Width = SheetLayout.NormalWidth;
            if (parchment != null && parchment.Alive)
            {
                parchment.Spread(false);
                parchment.Chart?.Selection.Clear();
                parchment.Redraw(); // without the menus and panels, now that it is closed
            }
            ChartRenderer.ReleaseArt();
            ArtGallery.ClearCache();
            Ui.Pending = Ui.Draft = null;
            Ui.ArtPrev = Ui.ArtNext = null;
            Ui.FlashAction = null;
            Ui.HoverX = Ui.HoverY = null;
        }

        /// <summary>
        /// The crosshair, the look text and the controller pointer belong to walking around. The crosshair is
        /// turned fully transparent the way Sailwind's crosshair opacity setting does it, and given back its colour
        /// when the chart closes; the setting itself is never changed. Something else can turn these back on while
        /// the chart is open, so they are checked every frame; the first time one comes back, the log says which.
        /// </summary>
        private void HideWalkingAids()
        {
            var crosshair = Refs.mouseCrosshairMaterial;
            if (crosshair && crosshair.color.a > 0f)
            {
                // Whatever turned it back on (the opacity slider, say) is the colour to give back on closing.
                savedCrosshairColor = crosshair.color;
                var clear = crosshair.color;
                clear.a = 0f;
                crosshair.color = clear;
            }
            // The chart camera's own pointer dot, which the game shows at the middle of the screen for gamepads.
            Hide(MapPointer, null);
            Hide(lookUI, "look text");
            if (MouseButtonPointer.instance && MouseButtonPointer.instance.controllerPointer)
                Hide(MouseButtonPointer.instance.controllerPointer.gameObject, null);
        }

        private void Hide(GameObject target, string name)
        {
            if (!target || !target.activeSelf) return;
            target.SetActive(false);
            if (name != null && Time.unscaledTime - openedAt > 0.1f && !reportedReshown)
            {
                reportedReshown = true;
                Plugin.Log.LogInfo("The " + name + " came back on while a chart was open, so it was hidden again.");
            }
        }

        private static GameObject MapPointer =>
            MapTableCamera.instance && MapTableCamera.instance.controllerPointer ? MapTableCamera.instance.controllerPointer.gameObject : null;

        /// <summary>Places the camera square above the sheet, far enough back to show all of it.</summary>
        private void Frame()
        {
            var surface = Current.Surface;
            Vector3 scale = surface.lossyScale;
            float halfHeight = Mathf.Abs(scale.y) / 2f, halfWidth = Mathf.Abs(scale.x) / 2f;
            float tan = Mathf.Tan(FieldOfView * Mathf.Deg2Rad / 2f);
            float aspect = Mathf.Max(0.1f, (float)Screen.width / Mathf.Max(1, Screen.height));
            float distance = Mathf.Max(halfHeight / tan, halfWidth / (tan * aspect)) * 1.04f;
            // Use the projected paper height, since a narrow window can shrink it too.
            float pixels = Screen.height * halfHeight / Mathf.Max(0.0001f, distance * tan);
            int limit = Mathf.Clamp(Mathf.FloorToInt(pixels / 60f), 9, 26);
            if (Ui.MenuRowLimit != limit) { Ui.MenuRowLimit = limit; dirty = true; }
            // The quad faces its -Z side, so the camera sits on that side looking along +Z.
            Vector3 targetPos = surface.position - surface.forward * distance;
            Quaternion targetRot = Quaternion.LookRotation(surface.forward, surface.up);
            if (hasEnterPose && enterElapsed < EnterDuration)
            {
                float u = Mathf.Clamp01(enterElapsed / EnterDuration);
                float ease = 1f - (1f - u) * (1f - u) * (1f - u);
                cam.transform.position = Vector3.Lerp(enterPos, targetPos, ease);
                cam.transform.rotation = Quaternion.Slerp(enterRot, targetRot, ease);
                cam.fieldOfView = Mathf.Lerp(enterFov, FieldOfView, ease);
            }
            else
            {
                hasEnterPose = false;
                cam.transform.position = targetPos;
                cam.transform.rotation = targetRot;
                cam.fieldOfView = FieldOfView;
            }
        }

        private void LateUpdate()
        {
            if (Current == null || !Current.Alive) { if (cam) End(); return; }
            // Rolled up or put away: the sheet is gone. Held or lying anywhere, it stays open.
            if (!Current.Surface || !Current.Surface.gameObject.activeInHierarchy) { End(); return; }
            // The settings menu stops time and owns the cursor; the chart waits. Closing the menu locks the cursor
            // for walking, so the chart takes it back.
            if (Time.timeScale == 0f) return;
            if (!GameState.inCursorMenu)
            {
                MouseLook.ToggleMouseLook(false);
                MouseLook.ToggleMouseLookAndCursor(false);
            }
            HideWalkingAids();
            if (hasEnterPose) enterElapsed += Time.unscaledDeltaTime;
            Frame(); // the boat moves; the camera rides along with the paper

            var chart = Current.Chart;
            if (chart == null) { End(); return; }
            Ui.MapMenu = Plugin.MapMenu.Value;
            Ui.VoyageMenu = Plugin.VoyageMenu.Value;
            if (!Ui.VoyageMenu && Ui.OpenMenu == "Voyage") Ui.OpenMenu = null;
            if (!Ui.MapMenu && Ui.OpenMenu == "Map") Ui.OpenMenu = null;
            Ui.DesktopSynced = Plugin.Store.IsSynced(Current.ItemId);
            Ui.DesktopSyncStatus = DesktopSync.StatusText(Current.ItemId);
            bool justOpened = Time.unscaledTime - openedAt < 0.25f;
            if (Ui.FocusedField != null) Type(chart);
            else
            {
                if (!justOpened && Plugin.ChartKey.Value.IsDown()) { End(); return; }
                if (Ui.TutorialStep >= 0)
                {
                    if (Input.GetKeyDown(KeyCode.RightArrow))
                    {
                        if (Ui.TutorialStep < SheetLayout.TutorialStepCount - 1) Ui.TutorialStep++;
                        else { Ui.TutorialStep = -1; MarkTutorialSeen(); }
                        dirty = true;
                    }
                    else if (Input.GetKeyDown(KeyCode.LeftArrow) && Ui.TutorialStep > 0)
                    {
                        Ui.TutorialStep--;
                        dirty = true;
                    }
                }
                if (Ui.FileMode == null && !Ui.TutorialWelcome) Shortcuts(chart);
            }

            var map = SheetLayout.Map(chart);
            var elements = SheetLayout.Build(chart, Ui);
            bool onSheet = PointerOnSheet(out Vector2 sheet);

            float scroll = Input.mouseScrollDelta.y;
            if (onSheet && Mathf.Abs(scroll) > 0.01f)
            {
                int rows = scroll > 0 ? -2 : 2;
                if (Ui.ScrollOverlay(sheet.x, sheet.y, rows)) dirty = true;
                else if (Ui.Placement != null) Ui.PlacementScale = ChartData.Clamp(Ui.PlacementScale * System.Math.Pow(1.2,scroll),0.001,1000);
                else if (Ui.LibraryOpen && SheetLayout.LibraryList(chart).Contains(sheet.x, sheet.y)) Ui.LibraryScroll += rows;
                else if (Ui.BoatsOpen && SheetLayout.BoatList(chart).Contains(sheet.x, sheet.y)) Ui.BoatScroll += rows;
                else if (chart.RightOpen && SheetLayout.ItemsList.Contains(sheet.x, sheet.y)) Ui.ItemsScroll += rows;
                else if (chart.LeftOpen && Ui.Tool == "art" && Ui.ArtFiles.Length > 1 && SheetLayout.InspectorArea(Ui).Contains(sheet.x, sheet.y))
                    ArtGallery.Browse(Ui, scroll > 0 ? "prev" : "next");
                else if (chart.LeftOpen && SheetLayout.InspectorArea(Ui).Contains(sheet.x, sheet.y)) Ui.InspectorScroll += rows * SheetLayout.Row;
                else if (map.Contains(sheet.x, sheet.y) && !SheetLayout.OnInterface(elements, sheet.x, sheet.y))
                    chart.ZoomAt(map, System.Math.Pow(1.2, scroll), sheet.x, sheet.y);
                dirty = true;
            }

            if (!justOpened && !Pressing && onSheet)
                for (int button = 0; button < 3; button++)
                    if (Input.GetMouseButtonDown(button)) { Press(chart, map, elements, sheet, button); break; }
            if (Pressing && Input.GetMouseButton(pressButton) && onSheet) DragTo(chart, map, sheet);
            if (Pressing && Input.GetMouseButtonUp(pressButton)) Release(chart, map);
            // Between the two clicks of a measurement, the line follows the pointer.
            if (Ui.Measuring && !Pressing && onSheet && map.Contains(sheet.x, sheet.y))
            {
                chart.ToWorld(map, sheet.x, sheet.y, out Ui.MeasureEndLon, out Ui.MeasureEndLat);
                dirty = true;
            }
            string prevHover = Ui.HoverTool;
            string hoveredTool = onSheet && !Pressing ? SheetLayout.HitToolRail(sheet.x, sheet.y, Ui) : null;
            if (prevHover != hoveredTool) { Ui.HoverTool = hoveredTool; dirty = true; }
            bool inRail = onSheet && !Pressing && !SheetLayout.ToolbarHorizontal && !Ui.ToolsExpanded && SheetLayout.Rail.Contains(sheet.x, sheet.y);
            if (!inRail)
            {
                railHoverSince = -1f;
                if (Ui.RailHoverExpanded) { Ui.RailHoverExpanded = false; dirty = true; }
            }
            else if (!Ui.RailHoverExpanded)
            {
                if (hoveredTool == null)
                {
                    railHoverSince = -1f;
                }
                else
                {
                    if (hoveredTool != prevHover || railHoverSince < 0f) railHoverSince = Time.unscaledTime;
                    else if (Time.unscaledTime - railHoverSince >= 0.85f) { Ui.RailHoverExpanded = true; dirty = true; }
                }
            }
            if ((Ui.Placement != null || Ui.Tool == "art" && Ui.Pending != null) && onSheet && map.Contains(sheet.x, sheet.y) && !SheetLayout.OnInterface(elements, sheet.x, sheet.y))
            {
                if (Ui.HoverX != sheet.x || Ui.HoverY != sheet.y) { Ui.HoverX = sheet.x; Ui.HoverY = sheet.y; dirty = true; }
            }
            else if (Ui.HoverX.HasValue) { Ui.HoverX = Ui.HoverY = null; dirty = true; }
            if (Ui.FlashAction != null && Time.unscaledTime >= flashUntil)
            {
                Ui.FlashAction = null;
                dirty = true;
            }

            if (dirty)
            {
                dirty = false;
                // A game chart's print only scrolls as far as it goes.
                chart.KeepOnPrint(SheetLayout.Map(chart));
                Current.Redraw();
            }
        }

        // --- Keyboard

        private static bool Ctrl => Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
        private static bool Shift => Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);

        /// <summary>The usual undo and redo keys, which work only while the chart is open.</summary>
        private void Shortcuts(ChartData chart)
        {
            if (!Ctrl) return;
            if (Input.GetKeyDown(KeyCode.Z)) dirty |= Shift ? chart.Redo() : chart.Undo();
            else if (Input.GetKeyDown(KeyCode.Y)) dirty |= chart.Redo();
        }

        /// <summary>Text boxes that take several lines, and how much each holds (desktop's limits: a note 20000, other notes 1000).</summary>
        private static int MultilineLimit(string field, ChartItem item) =>
            field == "positions" ? 200000 :
            field == "note-text" ? (item is ChartNote ? 20000 : 1000) : field == "notes" ? 1000 : 0;

        /// <summary>Whether an item has the text field, so a box it lacks never records an empty undo step.</summary>
        private static bool HasField(ChartItem item, string field)
        {
            switch (item)
            {
                case ChartFeature _: return field == "name" || field == "note-title" || field == "notes" || field == "note-text" || field == "day" || field == "time";
                case ChartRoutePoint _: return field == "name" || field == "notes" || field == "day" || field == "time";
                case ChartTrackPoint _:
                case ChartWind _: return field == "name" || field == "day" || field == "time";
                case ChartNote _: return field == "name" || field == "note-title" || field == "note-text" || field == "day" || field == "time";
                case ChartSavedRoute _: case ChartSearch _: case ChartDr _: case ChartNavigatorLeg _: return field == "name";
                default: return false;
            }
        }

        private void Type(ChartData chart)
        {
            int multiline = MultilineLimit(Ui.FocusedField, chart.Item(fieldItemId));
            int limit = multiline > 0 ? multiline : 100;
            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            if (ctrl)
            {
                if (Input.GetKeyDown(KeyCode.A))
                {
                    Ui.FieldAllSelected = Ui.FieldText.Length > 0;
                    dirty = true;
                    return;
                }
                if (Input.GetKeyDown(KeyCode.C))
                {
                    GUIUtility.systemCopyBuffer = Ui.FieldText ?? "";
                    return;
                }
                if (Input.GetKeyDown(KeyCode.X))
                {
                    GUIUtility.systemCopyBuffer = Ui.FieldText ?? "";
                    Ui.FieldText = "";
                    Ui.FieldAllSelected = false;
                    SyncSearchField();
                    dirty = true;
                    return;
                }
                if (Input.GetKeyDown(KeyCode.V))
                {
                    string clip = GUIUtility.systemCopyBuffer;
                    if (!string.IsNullOrEmpty(clip))
                    {
                        if (Ui.FocusedField == "positions" && clip.Length > limit - (Ui.FieldAllSelected ? 0 : Ui.FieldText.Length))
                        {
                            Ui.FileStatus = "Too much text. Use Import file for longer recordings.";
                            dirty = true;
                            return;
                        }
                        if (Ui.FieldAllSelected) { Ui.FieldText = ""; Ui.FieldAllSelected = false; }
                        clip = clip.Replace("\r\n", "\n").Replace('\r', '\n');
                        var sb = new System.Text.StringBuilder(Ui.FieldText);
                        foreach (char c in clip)
                        {
                            if (sb.Length >= limit) break;
                            if (c == '\n') sb.Append(multiline > 0 ? '\n' : ' ');
                            else if (c == '\t') sb.Append(' ');
                            else if (!char.IsControl(c)) sb.Append(c);
                        }
                        Ui.FieldText = sb.ToString();
                        SyncSearchField();
                        dirty = true;
                    }
                    return;
                }
            }
            string typed = Input.inputString;
            if (string.IsNullOrEmpty(typed)) return;
            foreach (char c in typed)
            {
                // A selected text is replaced by the first key typed, or cleared by Backspace.
                if (Ui.FieldAllSelected)
                {
                    Ui.FieldAllSelected = false;
                    if (c == '\b') { Ui.FieldText = ""; continue; }
                    if (c != '\n' && c != '\r' && !char.IsControl(c)) Ui.FieldText = "";
                }
                if (c == '\b') { if (Ui.FieldText.Length > 0) Ui.FieldText = Ui.FieldText.Substring(0, Ui.FieldText.Length - 1); }
                else if (c == '\n' || c == '\r')
                {
                    if (multiline > 0) Ui.FieldText += "\n";
                    else { CommitField(); dirty = true; return; }
                }
                else if (!char.IsControl(c) && Ui.FieldText.Length < limit) Ui.FieldText += c;
            }
            SyncSearchField();
            dirty = true;
        }

        private void SyncSearchField()
        {
            // The search boxes filter as you type.
            if (Ui.FocusedField == "search") { Ui.LibrarySearch = Ui.FieldText; Ui.LibraryScroll = 0; }
            if (Ui.FocusedField == "items-search") { Ui.ItemsSearch = Ui.FieldText; Ui.ItemsScroll = 0; }
            if (Ui.FocusedField == "boat-search") { Ui.BoatSearch = Ui.FieldText; Ui.BoatScroll = 0; }
        }

        /// <summary>Changes tool, dropping anything the last tool had under way.</summary>
        private void SetTool(string tool)
        {
            Ui.Resolving = null;
            Ui.MarkingTrack = Ui.PlottingFixes = false;
            Ui.Placement = null;
            Ui.Tool = tool;
            Ui.Draft = Ui.Pending = null;
            Ui.ArtPrev = Ui.ArtNext = null;
            Ui.HoverX = Ui.HoverY = null;
            Ui.Eraser = false;
            Ui.InspectorScroll = 0;
            if (tool == "art") ArtGallery.Browse(Ui, "refresh");
            Ui.Measuring = false;
            Ui.AreaDraft = null;
            Ui.SearchDraft = null;
            Ui.WindDraft = null;
            Ui.ExtendingRoute = null;
            if (tool != "dr") { Ui.DrPicked = null; Ui.DrMessage = null; }
            pressButton = -1;
            dragging = false;
            drag = Drag.None;
            dirty = true;
        }

        /// <summary>An item just placed has its name box ready, its name selected, so typing names it.</summary>
        private void NameNew(ChartData chart, string field = "name")
        {
            Focus(chart, field);
            Ui.FieldAllSelected = true;
        }

        private void Focus(ChartData chart, string field)
        {
            if (Ui.FocusedField == field) return;
            if (Ui.FocusedField != null) CommitField();
            Ui.FieldAllSelected = false;
            Ui.FocusedField = field;
            fieldItemId = field.StartsWith("note-") ? Ui.OpenNote : chart.PrimaryId;
            Ui.FieldText = FieldValue(chart, field, chart.Item(fieldItemId)) ?? "";
        }

        /// <summary>What a text box shows when it is not being typed in.</summary>
        private static string FieldValue(ChartData chart, string field, ChartItem item)
        {
            if (field.StartsWith("art-")) return ArtValue(field, Ui.Tool == "draw" ? Ui.Pen : item as ChartArt);
            switch (field)
            {
                case "positions": return Ui.PasteText;
                case "export-first": return Ui.ExportFirst;
                case "export-last": return Ui.ExportLast;
                case "route-tolerance": return Ui.RouteTolerance;
                case "file-name": return Ui.FileName;
                case "drawing-name": return (item as ChartArt)?.Name;
                case "search": return Ui.LibrarySearch;
                case "items-search": return Ui.ItemsSearch;
                case "boat-search": return Ui.BoatSearch;
                case "speed": return chart.MeasureSpeedKn.ToString("0.#", CultureInfo.InvariantCulture);
                case "route-speed": return SheetLayout.FormatNumber(chart.SpeedKn);
                case "dr-course": return Ui.DrCourse;
                case "dr-speed": return Ui.DrSpeed;
                case "dr-hours": return Ui.DrHours;
                case "dr-percent": return Ui.DrPercent;
                case "dr-day": return Ui.DrDay;
                case "dr-time": return Ui.DrTime;
            }
            switch (item)
            {
                case ChartFeature f:
                    switch (field)
                    {
                        case "name": case "note-title": return f.Name;
                        case "notes": case "note-text": return f.Notes;
                        case "day": return f.Day;
                        case "time": return f.Time;
                        case "range": return SheetLayout.FormatNumber(f.RangeNm);
                    }
                    break;
                case ChartRoutePoint p:
                    switch (field) { case "name": return p.Name; case "notes": return p.Notes; case "day": return p.Day; case "time": return p.Time; }
                    break;
                case ChartSavedRoute r: if (field == "name") return r.Name; break;
                case ChartSearch s:
                    switch (field)
                    {
                        case "name": return s.Label;
                        case "bearing": return ChartGeometry.FormatDirection(s.Bearing);
                        case "distance": return SheetLayout.FormatNumber(s.DistanceNm);
                        case "spread": return SheetLayout.FormatNumber(s.SpreadDeg);
                        case "tolerance": return SheetLayout.FormatNumber(s.TolerancePct);
                    }
                    break;
                case ChartTrackPoint p:
                    switch (field)
                    {
                        case "name": return p.Name;
                        case "day": return p.Day;
                        case "time": return p.Time;
                        case "track-wind": return SheetLayout.TrackWindFrom(p);
                    }
                    break;
                case ChartWind w:
                    switch (field) { case "name": return w.Label; case "bearing": return ChartGeometry.FormatDirection(w.Bearing); case "day": return w.Day; case "time": return w.Time; }
                    break;
                case ChartNote n:
                    switch (field) { case "name": case "note-title": return n.Name; case "note-text": return n.Text; case "day": return n.Day; case "time": return n.Time; }
                    break;
                case ChartDr d: if (field == "name") return d.Label; break;
                case ChartNavigatorLeg l: if (field == "name") return l.Name; break;
            }
            if (item != null && field == "lat") return SheetLayout.FormatDegrees(item.Lat);
            if (item != null && field == "lon") return SheetLayout.FormatDegrees(item.Lon);
            return "";
        }

        /// <summary>Puts what was typed into the item it was typed for, as one undoable change.</summary>
        private void CommitField()
        {
            string field = Ui.FocusedField, text = Ui.FieldText;
            Ui.FocusedField = null;
            Ui.FieldAllSelected = false;
            var chart = Current != null && Current.Alive ? Current.Chart : null;
            if (chart != null) chart.MarkSyncedDirty();
            if (chart == null) return;
            string trimmed = text.Trim();
            if (field == "positions") { Ui.PasteText = text; return; }
            if (field == "export-first") { Ui.ExportFirst = trimmed; return; }
            if (field == "export-last") { Ui.ExportLast = trimmed; return; }
            if (field == "route-tolerance") { Ui.RouteTolerance = trimmed; return; }
            if (field == "file-name") { Ui.FileName = trimmed; return; }
            if (field == "drawing-name" && chart.Item(fieldItemId) is ChartArt part && part.GroupId != null)
            {
                chart.Record();
                foreach (var p in chart.Art) if (p.GroupId == part.GroupId) p.Name = trimmed.Length > 0 ? trimmed : "Drawing";
                return;
            }
            if (field.StartsWith("art-"))
            {
                EditArt(chart, Ui.Tool == "draw" ? Ui.Pen : chart.Item(fieldItemId) as ChartArt, field, trimmed);
                return;
            }
            switch (field)
            {
                case "search": case "items-search": case "boat-search": return; // applied while typing
                case "speed":
                    if (trimmed != FieldValue(chart, field, null) && ChartGeometry.TryParseNumber(trimmed, 0.1, 30, out double knots)) chart.MeasureSpeedKn = knots;
                    return;
                case "route-speed":
                    if (trimmed != FieldValue(chart, field, null) && ChartGeometry.TryParseNumber(trimmed, 0.1, 30, out double speed)) chart.SpeedKn = speed;
                    return;
                case "dr-course": Ui.DrCourse = trimmed; return;
                case "dr-speed": Ui.DrSpeed = trimmed; return;
                case "dr-hours": Ui.DrHours = trimmed; return;
                case "dr-percent": Ui.DrPercent = trimmed; return;
                case "dr-day": Ui.DrDay = trimmed; return;
                case "dr-time": Ui.DrTime = trimmed; return;
            }
            var item = chart.Item(fieldItemId);
            // Unchanged text keeps the exact value rather than the rounded one shown.
            if (item == null || text == FieldValue(chart, field, item)) return;
            bool multiline = MultilineLimit(field, item) > 0;
            // Desktop disables the placement fields of a locked item.
            bool placement = field == "lat" || field == "lon" || field == "range" || field == "bearing" || field == "distance" || field == "spread" || field == "tolerance";
            if (placement && chart.IsItemLocked(item.Id)) return;
            string value = multiline ? text : trimmed;
            switch (field)
            {
                case "lat":
                case "lon":
                    if (!SheetLayout.TryParseDegrees(text, field == "lat" ? 90 : 180, out double degrees)) return;
                    chart.Record();
                    if (item is ChartTrackPoint movedTrack) movedTrack.RememberReading(movedTrack);
                    if (field == "lat") item.Lat = degrees; else item.Lon = degrees;
                    if (item is ChartSearch moved) moved.AnchorKind = moved.AnchorId = null;
                    chart.FollowAnchors();
                    return;
                case "track-wind":
                    if (!(item is ChartTrackPoint track)) return;
                    double from = 0;
                    if (trimmed.Length > 0 && !ChartGeometry.TryParseBearing(trimmed, out from)) return;
                    chart.Record();
                    track.WindDeg = trimmed.Length == 0 ? (double?)null : ChartVoyage.NormalizeDeg(from + 180);
                    track.Wind = track.WindDeg.HasValue ? ChartVoyage.CompassPoint(track.WindDeg.Value) : "";
                    return;
                case "range":
                    if (item is ChartFeature area && ChartGeometry.TryParseNumber(trimmed, 0.1, ChartGeometry.MaxRangeNm, out double range)) { chart.Record(); area.RangeNm = range; }
                    return;
                case "bearing":
                    if (!(item is ChartWind || item is ChartSearch) || !ChartGeometry.TryParseBearing(trimmed, out double bearing)) return;
                    chart.Record();
                    if (item is ChartWind wind) wind.Bearing = bearing;
                    if (item is ChartSearch heading) heading.Bearing = bearing;
                    return;
                case "distance":
                    if (item is ChartSearch far && ChartGeometry.TryParseNumber(trimmed, 0.1, ChartGeometry.MaxRangeNm, out double nm)) { chart.Record(); far.DistanceNm = nm; }
                    return;
                case "spread":
                    if (item is ChartSearch wide && ChartGeometry.TryParseNumber(trimmed, 0, 90, out double spread)) { chart.Record(); wide.SpreadDeg = spread; }
                    return;
                case "tolerance":
                    if (item is ChartSearch loose && ChartGeometry.TryParseNumber(trimmed, 0, 90, out double tolerance)) { chart.Record(); loose.TolerancePct = tolerance; }
                    return;
            }
            if (!HasField(item, field)) return;
            chart.Record();
            switch (item)
            {
                case ChartFeature f:
                    if (field == "name" || field == "note-title")
                    {
                        if (f.Name != value) { f.Name = value; chart.AnswerAreas(f); }
                    }
                    else if (field == "notes" || field == "note-text") f.Notes = value.Length > 1000 ? value.Substring(0, 1000) : value;
                    else if (field == "day") f.Day = value;
                    else if (field == "time") f.Time = value;
                    break;
                case ChartTrackPoint pt:
                    if (field == "name") pt.Name = value;
                    else
                    {
                        pt.RememberReading(pt);
                        if (field == "day") pt.Day = value; else pt.Time = value;
                        pt.T = ChartGeometry.ParseDayTime(pt.Day, pt.Time);
                    }
                    break;
                case ChartRoutePoint p:
                    if (field == "name") p.Name = value; else if (field == "notes") p.Notes = value; else if (field == "day") p.Day = value; else if (field == "time") p.Time = value;
                    break;
                case ChartSavedRoute r: if (field == "name") r.Name = value.Length > 0 ? value : "Saved route"; break;
                case ChartSearch s: if (field == "name") s.Label = value; break;
                case ChartWind w:
                    if (field == "name") w.Label = value; else if (field == "day") w.Day = value; else if (field == "time") w.Time = value;
                    break;
                case ChartNote n:
                    if (field == "name" || field == "note-title") n.Name = value; else if (field == "note-text") n.Text = value;
                    else if (field == "day") n.Day = value; else if (field == "time") n.Time = value;
                    break;
                case ChartDr d: if (field == "name") d.Label = value; break;
                case ChartNavigatorLeg l: if (field == "name") l.Name = value; break;
            }
        }

        // --- Mouse: left click uses the chosen tool, right click the tool set in the config, middle click pans.

        private static string RightClickTool()
        {
            switch (Plugin.RightClickTool.Value)
            {
                case "Add location": return "location";
                case "Select & pan": return "select";
                case "Add note": return "note";
                case "Encounter": return "encounter";
                case "Plot route": return "route";
                case "Rough area": return "area";
                case "Search area": return "search";
                case "Add wind": return "wind";
                default: return "measure";
            }
        }

        private void Press(ChartData chart, SheetRect map, List<SheetElement> elements, Vector2 at, int button)
        {
            dirty = true;
            var hit = SheetLayout.Hit(elements, at.x, at.y);
            if (Ui.FocusedField != null && (button != 0 || hit == null || hit.Action != "field:" + Ui.FocusedField)) CommitField();
            if ((Ui.FileMode != null || Ui.TutorialWelcome || Ui.ControlsOpen) && (hit == null || !hit.Overlay)) return;
            if (Ui.OpenMenu != null && (button != 0 || hit == null || (!hit.Overlay && !(hit.Action ?? "").StartsWith("menu:"))))
            {
                Ui.OpenMenu = null; // a click outside an open menu only closes it
                return;
            }
            if (Ui.OpenDropdown != null && (button != 0 || hit == null || !(hit.Action ?? "").StartsWith("set-") && hit.Action != "dropdown:" + Ui.OpenDropdown))
            {
                Ui.OpenDropdown = null; // as with menus, a click outside a drop-down only closes it
                return;
            }
            if (button == 0 && (hit?.Action == "opacity" || hit?.Action == "thickness" || hit?.Action == "climate-day"))
            {
                opacityTrack = hit.Rect;
                drag = hit.Action == "thickness" ? Drag.Thickness : hit.Action == "climate-day" ? Drag.ClimateDay : Drag.Opacity;
                pressButton = button;
                dragging = false;
                pressOpens = null;
                if (drag == Drag.ClimateDay) SetClimateDayFromX(chart, at.x);
                return;
            }
            if (hit != null) { if (button == 0 && hit.Action != null) Act(chart, map, hit.Action); return; }
            if (SheetLayout.OnInterface(elements, at.x, at.y) || !map.Contains(at.x, at.y)) return;

            // A press on the chart puts an open note away; clicking another note opens that one, and clicking the
            // open note's own icon only closes it.
            string wasOpen = Ui.OpenNote;
            Ui.OpenNote = null;
            pressButton = button;
            dragging = false;
            pressSheet = lastSheet = at;
            pressOpens = null;
            if (Ui.Placement != null && button != 2)
            {
                pressButton = -1;
                if (button == 0)
                {
                    chart.ToWorld(map, at.x, at.y, out double placeLon, out double placeLat);
                    try { chart.PlaceDrawing(Ui.Placement, Ui.FileName, placeLon, placeLat, Ui.PlacementScale); }
                    catch (System.IO.InvalidDataException error) { Ui.FileStatus = error.Message; return; }
                }
                SetTool("select");
                return;
            }
            if (button == 1 && Ui.Tool == "art" && Ui.Pending != null)
            {
                Ui.Pending = null;
                Ui.HoverX = Ui.HoverY = null;
                pressButton = -1;
                return;
            }
            string tool = button == 0 ? Ui.Tool : button == 1 ? RightClickTool() : "pan";
            // Any measure click finishes a measurement; middle-click panning in between keeps it, so its far end
            // can be off the map when it starts. Another tool drops it.
            if (Ui.Measuring && tool != "measure" && tool != "pan") Ui.Measuring = false;
            if (button == 0 && Ui.Resolving != null)
            {
                if (chart.PrimaryItem?.Id == Ui.Resolving)
                {
                    chart.ToWorld(map, at.x, at.y, out double targetLon, out double targetLat);
                    chart.Resolve(chart.PrimaryItem, new GeoPoint(targetLat, targetLon));
                }
                Ui.Resolving = null;
                pressButton = -1;
                return;
            }
            if (button == 0 && Ui.MarkingTrack)
            {
                var markAt = chart.Snap(map, at.x, at.y, Ui.PlottingFixes || Ctrl, out _, out _);
                if (Ui.PlottingFixes) chart.PlotFixes(markAt);
                else chart.AddManualTrackPoint(markAt.Lon, markAt.Lat);
                Ui.MarkingTrack = Ui.PlottingFixes = false;
                pressButton = -1;
                return;
            }
            if (tool == "draw" || tool == "art")
            {
                StartArt(chart, map, at, tool);
                return;
            }
            // Drawing clicks snap to charted marks and lines, as on desktop; Ctrl places freely.
            var target = tool == "pan" || tool == "select" ? default : chart.Snap(map, at.x, at.y, Ctrl, out pressAnchor, out _);
            pressPoint = target;
            switch (tool)
            {
                case "pan":
                    drag = Drag.Pan;
                    return;
                case "location":
                    chart.AddLocation(target.Lon, target.Lat);
                    if (button == 0) SetTool("select");
                    NameNew(chart);
                    pressButton = -1;
                    return;
                case "note":
                    var note = chart.AddNote(target.Lon, target.Lat);
                    if (button == 0) SetTool("select");
                    Ui.OpenNote = note.Id;
                    NameNew(chart, "note-title");
                    return;
                case "encounter":
                    var encounter = chart.AddFeature(new ChartFeature { Name = ChartIcons.Label("whales"), Icon = "whales" }, target.Lon, target.Lat);
                    if (button == 0) SetTool("select");
                    Ui.OpenNote = encounter.Id;
                    NameNew(chart, "note-title");
                    return;
                case "route":
                    chart.AddRoutePoint(target.Lon, target.Lat, chart.Item(Ui.ExtendingRoute) as ChartSavedRoute);
                    pressButton = -1;
                    return;
                case "dr":
                    chart.Select(null, false);
                    Ui.DrPicked = PickStart(chart, target);
                    Ui.DrMessage = null;
                    pressButton = -1;
                    return;
                case "area":
                    // The edge of an area resizes it, so an area can be adjusted without leaving the tool.
                    var edge = AreaEdgeAt(chart, map, at);
                    if (edge != null && !Shift)
                    {
                        chart.Select(edge.Id, false);
                        drag = Drag.Resize;
                        return;
                    }
                    chart.Select(null, false);
                    drag = Drag.Area;
                    Ui.AreaDraft = new ChartFeature { Lat = target.Lat, Lon = target.Lon };
                    return;
                case "search":
                    chart.Select(null, false);
                    drag = Drag.Search;
                    return;
                case "wind":
                    chart.Select(null, false);
                    drag = Drag.Wind;
                    return;
                case "measure":
                    // Pressing starts a line; letting go after a drag finishes it, otherwise the next click does.
                    if (Ui.Measuring)
                    {
                        FinishMeasure(chart, target.Lon, target.Lat);
                        pressButton = -1;
                        return;
                    }
                    if (button == 0) chart.Select(null, false);
                    Ui.Measuring = true;
                    Ui.MeasureLon = Ui.MeasureEndLon = target.Lon;
                    Ui.MeasureLat = Ui.MeasureEndLat = target.Lat;
                    drag = Drag.Measure;
                    return;
            }

            // Select & pan. The edge of a selected rough area resizes it.
            if (!Shift && chart.PrimaryItem is ChartArt image && !image.IsStroke && !image.Locked && chart.Shown(image))
            {
                image.SheetCenter(chart, map, out double cx, out double cy);
                int handle = image.Handle(at.x-cx, at.y-cy, chart.Zoom);
                if (handle != 0) { drag = handle == 1 ? Drag.ArtSize : Drag.ArtRotate; return; }
            }
            if (!Shift && OnSelectedAreaEdge(chart, map, at)) { drag = Drag.Resize; return; }
            var picked = NextHit(chart.HitList(map, at.x, at.y), at);
            if (picked != null)
            {
                string id = picked.Value.Id;
                lastEmptyClickTime = -10f;
                // A search's area or a DR position is selected and the chart pans, as they are pressed on so often.
                if (picked.Value.Passive)
                {
                    chart.Select(id, Shift);
                    if (Shift) pressButton = -1; else drag = Drag.Pan;
                    return;
                }
                if (Shift) { chart.Select(id, true); pressButton = -1; return; }
                if (!chart.IsSelected(id)) chart.Select(id, false);
                else { chart.Selection.Remove(id); chart.Selection.Add(id); } // becomes the one shown
                // A locked item, or a DR position, stays put, so pressing it pans.
                drag = chart.IsItemLocked(id) || chart.IsImmovable(id) ? Drag.Pan : Drag.Move;
                var item = chart.Item(id);
                if (chart.Selection.Count == 1 && id != wasOpen && (item is ChartNote || item is ChartFeature f && f.IsEncounter)) pressOpens = id;
                return;
            }
            if (Shift) { drag = Drag.Marquee; return; }
            chart.Select(null, false);
            drag = Drag.Pan;
            // Double-clicking open water adds a location there, as in desktop Chartroom.
            float now = Time.unscaledTime;
            if (now - lastEmptyClickTime <= DoubleClickTime && (at - lastEmptyClick).magnitude <= DoubleClickDistance)
            {
                chart.ToWorld(map, at.x, at.y, out double lon, out double lat);
                chart.AddLocation(lon, lat);
                NameNew(chart);
                lastEmptyClickTime = -10f;
                pressButton = -1;
                return;
            }
            lastEmptyClickTime = now;
            lastEmptyClick = at;
        }

        /// <summary>
        /// Repeated clicks on one spot step through the items stacked there, nearest first, as in desktop Chartroom.
        /// </summary>
        private ChartData.Hit? NextHit(List<ChartData.Hit> hits, Vector2 at)
        {
            if (hits.Count == 0) { cycleSignature = null; return null; }
            string signature = string.Join("|", hits.ConvertAll(h => h.Id + (h.Passive ? ":1" : ":0")).ToArray());
            int index = signature == cycleSignature && (at - cyclePoint).magnitude <= CycleDistance ? (cycleIndex + 1) % hits.Count : 0;
            cycleSignature = signature;
            cyclePoint = at;
            cycleIndex = index;
            return hits[index];
        }

        /// <summary>Whether the pointer is on the edge of the selected rough area, which dragging resizes.</summary>
        private static bool OnSelectedAreaEdge(ChartData chart, SheetRect map, Vector2 at) =>
            chart.PrimaryItem is ChartFeature area && OnAreaEdge(chart, map, area, at);

        private static bool OnAreaEdge(ChartData chart, SheetRect map, ChartFeature area, Vector2 at)
        {
            if (!area.IsArea || area.Locked || !chart.Shown(area)) return false;
            chart.ToSheet(map, area.Lon, area.Lat, out double x, out double y);
            double radius = area.RangeNm / ChartData.MilesPerDegree * chart.Zoom;
            double distance = System.Math.Sqrt((at.x - x) * (at.x - x) + (at.y - y) * (at.y - y));
            return System.Math.Abs(distance - radius) <= 6 * ChartData.SheetPerScreen;
        }

        /// <summary>The rough area whose edge is under the pointer, the selected one first; null when none.</summary>
        private static ChartFeature AreaEdgeAt(ChartData chart, SheetRect map, Vector2 at)
        {
            if (OnSelectedAreaEdge(chart, map, at)) return (ChartFeature)chart.PrimaryItem;
            // An area drawn too small to have an edge of its own is left to the selection, so a new area can start beside it.
            for (int i = chart.Features.Count - 1; i >= 0; i--)
                if (chart.Features[i].RangeNm / ChartData.MilesPerDegree * chart.Zoom > 14 * ChartData.SheetPerScreen && OnAreaEdge(chart, map, chart.Features[i], at))
                    return chart.Features[i];
            return null;
        }

        private void FinishMeasure(ChartData chart, double lon, double lat)
        {
            Ui.Measuring = false;
            // A click that never left its first end measures nothing.
            if (System.Math.Abs(lon - Ui.MeasureLon) * chart.Zoom < DragThreshold && System.Math.Abs(lat - Ui.MeasureLat) * chart.Zoom < DragThreshold) return;
            chart.SetMeasure(Ui.MeasureLon, Ui.MeasureLat, lon, lat);
        }

        /// <summary>A click with the Dead reckoning tool: a DR position starts from its own reckoning, else the point clicked.</summary>
        private static DrStart PickStart(ChartData chart, GeoPoint target)
        {
            foreach (var position in chart.DrPositions)
                if (chart.Shown(position) && position.Lat == target.Lat && position.Lon == target.Lon) return StartFrom(position);
            return new DrStart
            {
                Lat = target.Lat, Lon = target.Lon,
                Label = System.Math.Abs(target.Lat).ToString("0.000", CultureInfo.InvariantCulture) + "° " + (target.Lat < 0 ? "S" : "N") + " · " +
                        System.Math.Abs(target.Lon).ToString("0.000", CultureInfo.InvariantCulture) + "° " + (target.Lon < 0 ? "W" : "E")
            };
        }

        private static DrStart StartFrom(ChartDr position) => new DrStart
        {
            Lat = position.Lat, Lon = position.Lon, T = position.T, SigmaNm = position.SigmaNm,
            Label = (position.Label.Length > 0 ? position.Label : "DR position") + (position.T != null ? ", " + ChartGeometry.FormatGameTime(position.T) : "")
        };

        /// <summary>Desktop's searchFromDrag: the bearing snaps to the compass points in use, the distance to charted marks and lines.</summary>
        private ChartSearch SearchFromDrag(ChartData chart, SheetRect map, Vector2 at, bool free, out bool snapped)
        {
            chart.ToWorld(map, at.x, at.y, out double lon, out double lat);
            var cursor = new GeoPoint(lat, lon);
            double step = 360.0 / Plugin.SearchPoints.Value;
            double bearing = System.Math.Round(ChartGeometry.Bearing(pressPoint, cursor) / step) * step % 360;
            double? magnet = free ? null : chart.SnapAlongRay(map, pressPoint, bearing, at.x, at.y);
            snapped = magnet != null;
            var search = new ChartSearch
            {
                Lat = pressPoint.Lat, Lon = pressPoint.Lon, Bearing = bearing,
                DistanceNm = magnet == null ? System.Math.Max(1, System.Math.Round(ChartGeometry.DistanceNm(pressPoint, cursor))) : System.Math.Round(magnet.Value * 10) / 10,
                // A direction covers half the gap to the next either side. The distance margin carries over from the
                // last search, so a corrected default only has to be set once.
                SpreadDeg = step / 2,
                TolerancePct = chart.Searches.Count > 0 ? chart.Searches[chart.Searches.Count - 1].TolerancePct : ChartGeometry.DefaultTolerancePct
            };
            Anchor(chart, search, pressAnchor);
            return search;
        }

        /// <summary>Ties a search to the mark or waypoint it was drawn from, so it follows when that moves.</summary>
        private static void Anchor(ChartData chart, ChartSearch search, ChartItem anchor)
        {
            search.AnchorKind = anchor == null ? null : anchor is ChartFeature ? "feature" : chart.Route.Contains(anchor as ChartRoutePoint) ? "route" : "saved-point";
            search.AnchorId = anchor?.Id;
        }

        /// <summary>Desktop's windFromDrag: to the nearest compass point, or to a tenth of a degree with Ctrl.</summary>
        private ChartWind WindFromDrag(ChartData chart, SheetRect map, Vector2 at, bool free)
        {
            chart.ToWorld(map, at.x, at.y, out double lon, out double lat);
            double raw = ChartGeometry.Bearing(pressPoint, new GeoPoint(lat, lon));
            double bearing = free ? System.Math.Round(raw * 10) / 10 : System.Math.Round(raw / ChartGeometry.CompassStep) * ChartGeometry.CompassStep % 360;
            return new ChartWind { Lat = pressPoint.Lat, Lon = pressPoint.Lon, Bearing = bearing };
        }

        private double AreaRadius(ChartData chart, SheetRect map, Vector2 at)
        {
            var edge = chart.Snap(map, at.x, at.y, Ctrl, out _, out _);
            return System.Math.Min(ChartGeometry.MaxRangeNm, System.Math.Round(ChartGeometry.DistanceNm(pressPoint, edge) * 10) / 10);
        }

        private void DragTo(ChartData chart, SheetRect map, Vector2 at)
        {
            if (drag == Drag.ClimateDay)
            {
                SetClimateDayFromX(chart, at.x);
                return;
            }
            if (drag == Drag.Opacity || drag == Drag.Thickness)
            {
                var art = Ui.Tool == "draw" ? Ui.Pen : chart.PrimaryItem as ChartArt;
                if (art == null || art.Locked) return;
                float frac = Mathf.Clamp01((at.x - opacityTrack.X - 8) / (opacityTrack.W - 16));
                if (drag == Drag.Opacity)
                {
                    double value = Mathf.Round(100 * frac);
                    if (value == art.Opacity) return;
                    if (!dragging && art != Ui.Pen) chart.Record();
                    dragging = true;
                    art.Opacity = value;
                    if (art != Ui.Pen) chart.MarkSyncedDirty();
                }
                else
                {
                    double value = Mathf.Round(1 + 39 * frac);
                    if (value == art.Width) return;
                    if (!dragging && art != Ui.Pen) chart.Record();
                    dragging = true;
                    art.Width = value;
                    if (art != Ui.Pen) chart.MarkSyncedDirty();
                }
                dirty = true;
                return;
            }
            if (!dragging)
            {
                if (drag != Drag.Draw && (at - pressSheet).magnitude <= DragThreshold) return;
                dragging = true;
                lastEmptyClickTime = -10f; // a drag never counts as the first click of a double-click
                if (drag == Drag.Move || drag == Drag.Resize || drag == Drag.ArtSize || drag == Drag.ArtRotate) chart.Record(); // the whole drag is one change to undo
            }
            switch (drag)
            {
                case Drag.ArtSize:
                case Drag.ArtRotate:
                    if (chart.PrimaryItem is ChartArt image && !image.IsStroke && !image.Locked)
                    {
                        image.SheetCenter(chart, map, out double cx, out double cy);
                        image.Transform(at.x-cx, at.y-cy, chart.Zoom, drag == Drag.ArtRotate);
                    }
                    break;
                case Drag.Draw:
                    if (map.Contains(at.x, at.y)) Sample(chart, map, at);
                    break;
                case Drag.Pan: chart.Pan(at.x - lastSheet.x, at.y - lastSheet.y); break;
                case Drag.Move: chart.MoveSelected(map, at.x - lastSheet.x, at.y - lastSheet.y); break;
                case Drag.Marquee:
                    Ui.Marquee = new SheetRect(Mathf.Min(pressSheet.x, at.x), Mathf.Min(pressSheet.y, at.y),
                        Mathf.Abs(at.x - pressSheet.x), Mathf.Abs(at.y - pressSheet.y));
                    break;
                case Drag.Measure: chart.ToWorld(map, at.x, at.y, out Ui.MeasureEndLon, out Ui.MeasureEndLat); break;
                case Drag.Area: if (Ui.AreaDraft != null) Ui.AreaDraft.RangeNm = AreaRadius(chart, map, at); break;
                case Drag.Search:
                    Ui.SearchDraft = SearchFromDrag(chart, map, at, Ctrl, out bool snapped);
                    Ui.SearchDraftSnapped = snapped;
                    break;
                case Drag.Wind: Ui.WindDraft = WindFromDrag(chart, map, at, Ctrl); break;
                case Drag.Resize:
                    if (chart.PrimaryItem is ChartFeature area)
                    {
                        chart.ToWorld(map, at.x, at.y, out double lon, out double lat);
                        area.RangeNm = System.Math.Max(0.1, System.Math.Min(ChartGeometry.MaxRangeNm, System.Math.Round(ChartGeometry.DistanceNm(area.At, new GeoPoint(lat, lon)) * 10) / 10));
                    }
                    break;
            }
            lastSheet = at;
            dirty = true;
        }

        private void Release(ChartData chart, SheetRect map)
        {
            if (drag == Drag.Draw && Ui.Draft != null)
            {
                var points = Ui.Draft.Points;
                for (int i = 0; i < points.Count; i++) points[i] = System.Math.Round(points[i], 7);
                chart.Place(Ui.Draft);
                chart.Select(null, false);
                Ui.Draft = null;
            }
            if (drag == Drag.Marquee && dragging)
                foreach (var item in chart.ItemsIn(map, pressSheet.x, pressSheet.y, lastSheet.x, lastSheet.y))
                    if (!chart.IsSelected(item.Id)) chart.Select(item.Id,true);
            // A search dragged on its own snaps its origin to a mark, waypoint or line and ties to it, as on desktop.
            if (drag == Drag.Move && dragging && chart.Selection.Count == 1 && chart.PrimaryItem is ChartSearch lone && !lone.Locked)
            {
                chart.ToSheet(map, lone.Lon, lone.Lat, out double sx, out double sy);
                var snapped = chart.Snap(map, sx, sy, Ctrl, out var anchor, out _);
                lone.Lat = snapped.Lat;
                lone.Lon = snapped.Lon;
                Anchor(chart, lone, anchor);
            }
            if (drag == Drag.Measure && dragging)
            {
                var end = chart.Snap(map, lastSheet.x, lastSheet.y, Ctrl, out _, out _);
                FinishMeasure(chart, end.Lon, end.Lat);
            }
            // As on desktop, a click without a drag leaves no rough area, search or wind behind.
            if (drag == Drag.Area && dragging)
            {
                double range = AreaRadius(chart, map, lastSheet);
                if (range > 0)
                {
                    chart.AddFeature(new ChartFeature { Name = "Rough area", RangeNm = System.Math.Max(0.1, range) }, pressPoint.Lon, pressPoint.Lat);
                    NameNew(chart);
                }
            }
            if (drag == Drag.Search && dragging)
            {
                chart.AddSearch(SearchFromDrag(chart, map, lastSheet, Ctrl, out _));
                NameNew(chart);
            }
            if (drag == Drag.Wind && dragging)
            {
                var wind = WindFromDrag(chart, map, lastSheet, Ctrl);
                chart.AddWind(wind.Lon, wind.Lat, wind.Bearing);
                if (pressButton == 0) SetTool("select");
                NameNew(chart);
            }
            // Clicking a note or encounter without dragging it opens its popout.
            if (!dragging && pressOpens != null) Ui.OpenNote = pressOpens;
            Ui.Marquee = null;
            Ui.AreaDraft = null;
            Ui.SearchDraft = null;
            Ui.WindDraft = null;
            pressOpens = null;
            pressButton = -1;
            dragging = false;
            drag = Drag.None;
            dirty = true;
        }

    
        private void Act(ChartData chart, SheetRect map, string action)
        {
            if (chart != null) chart.MarkSyncedDirty();
            int colon = action.IndexOf(':');
            string verb = colon < 0 ? action : action.Substring(0, colon), arg = colon < 0 ? null : action.Substring(colon + 1);
            var item = chart.PrimaryItem;
            var feature = item as ChartFeature;
            var target = SheetLayout.LibraryTarget(chart);
            switch (verb)
            {
                case "resolve":
                    bool cancel = Ui.Resolving != null;
                    SetTool("select");
                    if (!cancel) Ui.Resolving = item?.Id;
                    break;
                case "group": chart.GroupDrawing(false); break;
                case "ungroup": chart.GroupDrawing(true); break;
                case "transfer":
                case "files": case "file-pick": case "file-refresh": case "file-accept": case "file-close": case "file-toggle":
                    FileAction(chart,verb,arg);
                    break;
                case "menu":
                    Ui.OpenMenu = Ui.OpenMenu == arg ? null : arg;
                    if (Ui.OpenMenu != null) Ui.LibraryOpen = Ui.BoatsOpen = Ui.CompareOpen = Ui.FollowConfirmOpen = false; // a library would show through the menu
                    return;
                case "items-group": Plugin.ToggleItemGroup(arg); return;
                case "items-hide": chart.ToggleUnlisted(); break;
                case "items-sort": Plugin.ItemSort.Value = arg; Ui.ItemsScroll = 0; return;
                case "items-filter": Ui.ItemsFilter = arg; Ui.ItemsScroll = 0; return;
                case "brush-group": Ui.BrushGroup = arg; return;
                case "favourite":
                    if (!Ui.Favourites.Remove(arg)) Ui.Favourites.Add(arg);
                    if (Ui.Favourites.Count == 0 && Ui.BrushGroup == "Favourites") Ui.BrushGroup = "Ink";
                    Plugin.FavouriteBrushes.Value = string.Join(",", Ui.Favourites);
                    return;
                case "brush":
                    EditArt(chart, Ui.Tool == "draw" ? Ui.Pen : item as ChartArt, "brush", arg);
                    return;
                case "gallery":
                    ArtGallery.Browse(Ui, arg);
                    if (arg == "refresh" || arg == "prev" || arg == "next")
                    {
                        Ui.FlashAction = action;
                        flashUntil = Time.unscaledTime + 0.14f;
                    }
                    return;
                case "art":
                case "tint":
                    if (arg == "erase") Ui.Eraser = !Ui.Eraser;
                    else EditArt(chart, Ui.Tool == "draw" ? Ui.Pen : item as ChartArt, verb == "tint" ? "art-color" : arg, arg);
                    return;
                case "field": Focus(chart, arg); return;
                case "tool":
                    // A fresh tool starts with nothing selected, so the panel shows the tool rather than an old item.
                    chart.Select(null, false);
                    SetTool(arg);
                    if (arg == "dr")
                    {
                        if (Ui.DrSpeed.Length == 0) Ui.DrSpeed = SheetLayout.FormatNumber(chart.SpeedKn);
                        Ui.DrPercent = SheetLayout.FormatNumber(chart.DrPercent);
                    }
                    break;
                case "undo": chart.Undo(); break;
                case "redo": chart.Redo(); break;
                case "lock": chart.SetLocked(true); break;
                case "unlock": chart.SetLocked(false); break;
                case "delete": chart.DeleteSelected(); break;
                case "fit": chart.Fit(map); break;
                case "paper-size":
                {
                    // The next size up, round to Normal; held, the chart stays hand-sized until it is put down.
                    int next = (System.Array.IndexOf(ChartStore.Sizes, Ui.PaperSize) + 1) % ChartStore.Sizes.Length;
                    Ui.PaperSize = ChartStore.Sizes[next];
                    Plugin.Store.SetSize(Current.ItemId, Ui.PaperSize);
                    Current.Resize();
                    return; // the View menu stays open, as when ticking
                }
                case "toggle-left": chart.LeftOpen = !chart.LeftOpen; break;
                case "toggle-tool-rail": Ui.ToolsExpanded = !Ui.ToolsExpanded; Ui.RailHoverExpanded = false; railHoverSince = -1f; break;
                case "toggle-toolbar": Ui.ToolbarHidden = !Ui.ToolbarHidden; SheetLayout.HorizontalToolbarHidden = Ui.ToolbarHidden; Ui.HoverTool = null; break;
                case "toggle-climate-panel": Ui.ClimatePanelHidden = !Ui.ClimatePanelHidden; break;
                case "toggle-right": chart.RightOpen = !chart.RightOpen; break;
                case "layer": chart.Layers[arg] = !chart.Layer(arg); return; // the View menu stays open while ticking
                case "item":
                    if (Ui.Tool == "draw" || Ui.Tool == "art") SetTool("select");
                    bool several = Shift || Ctrl;
                    SheetLayout.SelectRow(chart, Ui, arg, Shift, Ctrl);
                    if (!several && !(chart.Item(arg) is ChartArt pinnedArt && !pinnedArt.IsStroke && pinnedArt.Fixed)) chart.CenterOn(arg);
                    break;
                case "show-name": if (feature != null) { chart.Record(); feature.ShowName = !feature.ShowName; } break;
                case "show-island":
                    if (feature == null && !(item is ChartSearch)) return;
                    chart.Record();
                    if (feature != null) feature.ShowIsland = !feature.ShowIsland;
                    if (item is ChartSearch shown) shown.ShowIsland = !shown.ShowIsland;
                    break;
                case "dropdown":
                    Ui.OpenDropdown = Ui.OpenDropdown == arg ? null : arg;
                    return;
                case "set-type":
                    // Desktop's location type: a rough area starts at 10 nm across, a location has no radius.
                    Ui.OpenDropdown = null;
                    if (feature == null || feature.Locked || feature.IsArea == (arg == "area")) return;
                    chart.Record();
                    feature.RangeNm = arg == "area" ? 10 : 0;
                    chart.AnswerAreas(feature);
                    break;
                case "set-size":
                    Ui.OpenDropdown = null;
                    string size = string.IsNullOrEmpty(arg) ? null : arg;
                    if (feature == null && !(item is ChartNote)) return;
                    if ((feature?.Size ?? (item as ChartNote)?.Size) == size) return;
                    chart.Record();
                    if (feature != null) feature.Size = size;
                    if (item is ChartNote sized) sized.Size = size;
                    break;
                case "set-icon":
                    // The popout's list changes the encounter it belongs to, the inspector's the selected one. A name
                    // still saying what it was follows the new type.
                    var encounter = (Ui.OpenDropdown == "note-icon" ? chart.Item(Ui.OpenNote) : item) as ChartFeature;
                    Ui.OpenDropdown = null;
                    if (encounter == null || encounter.Icon == arg || !ChartIcons.IsIcon(arg)) return;
                    chart.Record();
                    if (encounter.Name == ChartIcons.Label(encounter.Icon) || encounter.Name == "New location" || encounter.Name == "") encounter.Name = ChartIcons.Label(arg);
                    encounter.Icon = arg;
                    return;
                case "set-color":
                    string color = string.IsNullOrEmpty(arg) ? null : arg;
                    var recolored = Ui.OpenDropdown == "popout-color" ? chart.Item(Ui.OpenNote) : item;
                    Ui.OpenDropdown = null;
                    if (recolored is ChartNote colored && colored.Color != color) { chart.Record(); colored.Color = color; }
                    // A line moved to a hidden colour shows that colour again, so it does not vanish while selected.
                    if (recolored is ChartLine line && color != null && line.Color != color) { chart.Record(); line.Color = color; chart.Reveal(line); }
                    return;
                case "keep-measure": chart.KeepMeasure(); break;
                case "route-visible": if (item is ChartSavedRoute hidden) { chart.Record(); hidden.Hidden = !hidden.Hidden; } break;
                case "extend-route":
                    if (!(item is ChartSavedRoute extended)) return;
                    SetTool("route");
                    Ui.ExtendingRoute = extended.Id;
                    break;
                case "save-route":
                    var saved = chart.SaveRoute(System.DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture));
                    if (saved != null) chart.Select(saved.Id, false);
                    break;
                case "clear-route": chart.ClearRoute(); break;
                case "open-note": Ui.OpenNote = chart.PrimaryId; break;
                case "close-note": Ui.OpenNote = null; break;
                case "reckon-from":
                    if (!(item is ChartDr from)) return;
                    Act(chart, map, "tool:dr");
                    Ui.DrPicked = StartFrom(from);
                    break;
                case "dr-latest": Ui.DrPicked = null; Ui.DrMessage = null; break;
                case "dr-plot": PlotDeadReckoning(chart); break;
                case "library": Ui.LibraryOpen = true; Ui.BoatsOpen = Ui.CompareOpen = false; Ui.LibraryScroll = 0; break;
                case "boats": Ui.BoatsOpen = true; Ui.LibraryOpen = Ui.CompareOpen = false; Ui.BoatScroll = 0; break;
                case "voyage-follow":
                    if (chart.FollowLive)
                    {
                        chart.FollowLive = false;
                        VoyageFollower.ResetChart(chart);
                    }
                    else
                    {
                        Ui.OpenMenu = null;
                        Ui.LibraryOpen = Ui.BoatsOpen = Ui.CompareOpen = false;
                        if (VoyageFollower.HasPrevious()) Ui.FollowConfirmOpen = true;
                        else Act(chart, map, "voyage-follow-live-only");
                    }
                    return;
                case "voyage-follow-import":
                    Ui.FollowConfirmOpen = false;
                    chart.FollowLive = true;
                    VoyageFollower.PollNow(chart, out _, importPrevious: true);
                    return;
                case "voyage-follow-live-only":
                    Ui.FollowConfirmOpen = false;
                    chart.FollowLive = true;
                    VoyageFollower.PollNow(chart, out _, importPrevious: false);
                    return;
                case "voyage-follow-cancel":
                    Ui.FollowConfirmOpen = false;
                    return;
                case "track-route":
                    if (ChartGeometry.TryParseNumber(Ui.RouteTolerance, 0, ChartGeometry.MaxRangeNm, out double tolerance))
                        chart.SaveTrackRoute(tolerance);
                    break;
                case "track-connect":
                    var picked = chart.SelectedTrack();
                    if (chart.CanConnect(picked)) { chart.Record(); picked[1].JoinPrevious = true; }
                    break;
                case "track-split":
                    if (item is ChartTrackPoint join && join.JoinPrevious) { chart.Record(); join.JoinPrevious = false; }
                    break;
                case "plot-fixes":
                case "voyage-mark":
                    bool stop = Ui.MarkingTrack;
                    SetTool("select");
                    Ui.MarkingTrack = !stop;
                    Ui.PlottingFixes = !stop && verb == "plot-fixes";
                    Ui.OpenMenu = null;
                    return;
                case "voyage-clear":
                    chart.ClearTrack();
                    Ui.OpenMenu = null;
                    break;
                case "sync-toggle":
                {
                    int itemId = Current.ItemId;
                    bool next = !Plugin.Store.IsSynced(itemId);
                    Plugin.Store.SetSynced(itemId, next);
                    DesktopSync.OnParchmentSyncChanged(itemId, next);
                    Ui.DesktopSynced = next;
                    Ui.DesktopSyncStatus = DesktopSync.StatusText(itemId);
                    return;
                }
                case "climate-latest":
                    chart.ClimateDay = null;
                    chart.MarkSyncedDirty();
                    return;
                case "climate-colourblind":
                    Plugin.ClimateWindsColourblind.Value = !Plugin.ClimateWindsColourblind.Value;
                    Ui.ClimateColourblind = Plugin.ClimateWindsColourblind.Value;
                    return;
                case "tutorial-start":
                    Ui.OpenMenu = null;
                    Ui.TutorialWelcome = false;
                    Ui.ControlsOpen = false;
                    Ui.LibraryOpen = Ui.BoatsOpen = Ui.CompareOpen = Ui.FollowConfirmOpen = false;
                    Ui.TutorialStep = 0;
                    return;
                case "tutorial-dismiss":
                    Ui.TutorialWelcome = false;
                    MarkTutorialSeen();
                    return;
                case "tutorial-skip":
                    Ui.TutorialStep = -1;
                    MarkTutorialSeen();
                    return;
                case "tutorial-back":
                    if (Ui.TutorialStep > 0) Ui.TutorialStep--;
                    return;
                case "tutorial-next":
                    if (Ui.TutorialStep < SheetLayout.TutorialStepCount - 1) Ui.TutorialStep++;
                    else { Ui.TutorialStep = -1; MarkTutorialSeen(); }
                    return;
                case "controls-open":
                    Ui.OpenMenu = null;
                    Ui.TutorialWelcome = false;
                    Ui.TutorialStep = -1;
                    Ui.LibraryOpen = Ui.BoatsOpen = Ui.CompareOpen = Ui.FollowConfirmOpen = false;
                    Ui.ControlsOpen = true;
                    return;
                case "controls-close":
                    Ui.ControlsOpen = false;
                    return;
                case "voyage-compare":
                    Ui.CompareOpen = true;
                    Ui.LibraryOpen = Ui.BoatsOpen = false;
                    Ui.OpenMenu = null;
                    Ui.CompareScroll = 0;
                    Ui.CompareMessage = "";
                    Ui.VoyageFiles = VoyageFollower.ListVoyageFiles().ToArray();
                    return;
                case "voyage-compare-start":
                    if (item is ChartTrackPoint tp && tp.Source == "voyage" && tp.HasTime)
                        chart.CompareStartId = chart.CompareStartId == tp.Id ? null : tp.Id;
                    return;
                case "fix-label":
                    if (item is ChartNavigatorFix fixItem) { chart.Record(); fixItem.ShowLabel = !fixItem.ShowLabel; }
                    return;
                case "compare-close": Ui.CompareOpen = false; break;
                case "compare-refresh":
                    Ui.VoyageFiles = VoyageFollower.ListVoyageFiles().ToArray();
                    Ui.CompareScroll = 0;
                    Ui.CompareMessage = "";
                    return;
                case "compare-add":
                    if (int.TryParse(arg, NumberStyles.Integer, CultureInfo.InvariantCulture, out int vIdx) && vIdx >= 0 && vIdx < Ui.VoyageFiles.Length)
                        Ui.CompareMessage = VoyageFollower.ImportComparison(chart, Ui.VoyageFiles[vIdx]) ?? "";
                    return;
                case "compare-toggle":
                    var toggledCmp = chart.FindComparison(arg);
                    if (toggledCmp != null) toggledCmp.Shown = !toggledCmp.Shown;
                    return;
                case "compare-remove":
                    chart.RemoveComparison(arg);
                    return;
                case "compare-align":
                    Ui.CompareAlign = !Ui.CompareAlign;
                    return;
                case "compare-scrub":
                    if (arg == "0") Ui.CompareElapsed = 0;
                    else if (double.TryParse(arg, NumberStyles.Float, CultureInfo.InvariantCulture, out double delta))
                        Ui.CompareElapsed = ChartData.Clamp(Ui.CompareElapsed + delta, 0, System.Math.Max(0, chart.LongestComparisonElapsed()));
                    return;
                case "boats-close": Ui.BoatsOpen = false; break;
                case "boats-clear":
                    if (SheetLayout.BoatIdsOf(target).Length == 0) return;
                    chart.Record();
                    SetBoats(target, new string[0]);
                    return;
                case "boat":
                    // Several boats can share a place, so the library stays open to pick more.
                    if (target == null) return;
                    var ids = new List<string>(SheetLayout.BoatIdsOf(target));
                    if (!ids.Remove(arg))
                    {
                        if (ids.Count >= BoatCatalog.MaxBoats) return;
                        ids.Add(arg);
                    }
                    chart.Record();
                    SetBoats(target, ids.ToArray());
                    chart.Layers["boats"] = true;
                    return;
                case "boat-provider":
                    var providers = BoatCatalog.Providers();
                    int nextProvider = Ui.BoatProvider == null ? 0 : providers.IndexOf(Ui.BoatProvider) + 1;
                    Ui.BoatProvider = nextProvider < providers.Count ? providers[nextProvider] : null;
                    Ui.BoatScroll = 0;
                    return;
                case "library-close": Ui.LibraryOpen = false; break;
                case "secrets": Ui.LibrarySecrets = !Ui.LibrarySecrets; return;
                case "region":
                    var regions = SheetLayout.Regions();
                    int nextRegion = Ui.LibraryRegion == null ? 0 : regions.IndexOf(Ui.LibraryRegion) + 1;
                    Ui.LibraryRegion = nextRegion < regions.Count ? regions[nextRegion] : null;
                    Ui.LibraryScroll = 0;
                    return;
                case "island":
                    if (target == null) return;
                    chart.Record();
                    var island = IslandCatalog.Find(arg);
                    if (target is ChartFeature place)
                    {
                        place.IslandId = island?.Id;
                        // Use no outline also stops a location named after an island from showing it, as on desktop.
                        place.ShowIsland = island != null;
                        // A location still carrying its starting name takes the island's, as in desktop Chartroom.
                        if (island != null && (place.Name == "New location" || place.Name == ""))
                        {
                            place.Name = island.Name;
                            chart.AnswerAreas(place);
                        }
                    }
                    else if (target is ChartSearch search)
                    {
                        search.IslandId = island?.Id;
                        search.ShowIsland = island != null;
                        if (island != null && search.Label == "") search.Label = island.Name;
                    }
                    Ui.LibraryOpen = false;
                    break;
            }
            Ui.OpenMenu = null;
        }

        private bool PointerOnSheet(out Vector2 sheet)
        {
            sheet = default;
            var surface = Current.Surface;
            var ray = cam.ScreenPointToRay(Input.mousePosition);
            var plane = new Plane(-surface.forward, surface.position);
            if (!plane.Raycast(ray, out float distance)) return false;
            Vector3 local = surface.InverseTransformPoint(ray.GetPoint(distance));
            if (local.x < -0.5f || local.x > 0.5f || local.y < -0.5f || local.y > 0.5f) return false;
            sheet = new Vector2((local.x + 0.5f) * SheetLayout.Width, (local.y + 0.5f) * SheetLayout.Height);
            return true;
        }

        private static void SetBoats(ChartItem item, string[] ids)
        {
            if (item is ChartFeature f) f.BoatIds = ids;
            else if (item is ChartSearch s) s.BoatIds = ids;
        }

        /// <summary>Desktop's plotDeadReckoning: where course, speed and hours sailed put you from the start.</summary>
        private static void PlotDeadReckoning(ChartData chart)
        {
            var start = SheetLayout.ReckoningStart(chart, Ui);
            string Fail(string message) => Ui.DrMessage = message;
            if (start == null) { Fail("First, click the chart where you are."); return; }
            if (!ChartGeometry.TryParseBearing(Ui.DrCourse, out double course)) { Fail("Course must be 0–360° or a compass point such as NE or NbE."); return; }
            if (!ChartGeometry.TryParseNumber(Ui.DrSpeed, 0, 40, out double speed)) { Fail("Enter the speed in knots from 0 to 40."); return; }
            if (!ChartGeometry.TryParseHours(Ui.DrHours, out double hours)) { Fail("Enter hours sailed above 0, such as 2.5 or 2:30."); return; }
            if (!ChartGeometry.TryParseNumber(Ui.DrPercent, 0, 100, out double percent)) { Fail("Enter the error as a percentage from 0 to 100."); return; }
            double? startT = start.T;
            if (Ui.DrDay.Length > 0 || Ui.DrTime.Length > 0)
            {
                startT = ChartGeometry.ParseDayTime(Ui.DrDay, Ui.DrTime);
                if (startT == null) { Fail("Enter both day and time, such as day 12 at 14:30, or leave both blank."); return; }
            }
            var end = ChartGeometry.DeadReckon(new GeoPoint(start.Lat, start.Lon), course, speed, hours, out double nm);
            chart.AddDr(new ChartDr
            {
                Lat = end.Lat, Lon = end.Lon, T = startT + hours, SigmaNm = ChartGeometry.DrSigma(start.SigmaNm, percent, nm),
                Course = course, SpeedKn = speed, Hours = hours, Percent = percent,
                FromLat = start.Lat, FromLon = start.Lon, FromLabel = start.Label,
                CreatedAt = System.DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture)
            });
            Ui.DrPicked = null;
            Ui.DrHours = Ui.DrDay = Ui.DrTime = "";
            Ui.DrMessage = "Plotted a DR position after " + nm.ToString("0.0", CultureInfo.InvariantCulture) + " nm. The next one starts here.";
        }

        private void SetClimateDayFromX(ChartData chart, float x)
        {
            float frac = Mathf.Clamp01((x - opacityTrack.X - 8f) / Mathf.Max(1f, opacityTrack.W - 16f));
            int year = ChartWinds.SettingsFor(chart).YearLength;
            int day = Mathf.Clamp(Mathf.RoundToInt(frac * (year - 1)), 0, year - 1);
            if (chart.ClimateDay == day) return;
            chart.ClimateDay = day;
            chart.MarkSyncedDirty();
            dirty = true;
        }

        private static void MarkTutorialSeen()
        {
            if (Plugin.TutorialSeen != null && !Plugin.TutorialSeen.Value)
                Plugin.TutorialSeen.Value = true;
        }
    }
}
