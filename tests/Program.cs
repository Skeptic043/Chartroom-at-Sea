using System;
using System.Collections.Generic;
using System.Linq;

namespace ChartroomAtSea.Tests
{
    internal static class Program
    {
        private static int failures;

        private static int Main()
        {
            Run("wheel reaches both ends of small-screen menus", MenuWheel);
            Run("comparison file list accepts the wheel", ComparisonWheel);
            Run("parchment parity controls", () => {
                var chart = new ChartData();
                var ui = new ChartUiState { OpenMenu = "View" };
                Check(SheetLayout.Build(chart, ui).Any(e => e.Action == "layer:searchRedundantAreas"), "missing redundant searches");
            });
            Run("manual search resolution control", () => {
                var chart = new ChartData();
                chart.AddSearch(new ChartSearch { Label = "Cove", DistanceNm = 100 });
                Check(SheetLayout.Build(chart, new ChartUiState()).Any(e => e.Action == "resolve"), "missing resolve");
            });
            Run("voyage transfer controls", () => {
                var menu = SheetLayout.Build(new ChartData(), new ChartUiState { OpenMenu = "Voyage" });
                Check(menu.Any(e => e.Action == "transfer:paste"), "missing paste");
            });
            Run("track selection route control", () => {
                var c = new ChartData();
                c.AddManualTrackPoint(1, 1);
                c.AddManualTrackPoint(2, 2);
                c.Select(c.Track[0].Id, true);
                Check(SheetLayout.Build(c, new ChartUiState()).Any(e => e.Action == "track-route"), "missing save route");
            });
            Run("navigator plot control", () => {
                var c = new ChartData();
                c.NavigatorFixes.Add(new ChartNavigatorFix { Id = "f", Tool = "quadrant" });
                c.Select("f", false);
                Check(SheetLayout.Build(c, new ChartUiState()).Any(e => e.Action == "plot-fixes"), "missing plot");
            });

            Run("same-name overlap, clicks and cache", SearchParity);
            Run("manual resolution is one reversible edit", ResolveParity);
            Run("plotted fixes survive reload and return on deletion", FixParity);
            Run("track route, edits and replay", TrackParity);
            Run("voyage file import, undo, live append and export", TransferParity);
            Run("sync keeps the original recorded position for replay", TrackSyncReplay);
            Run("voyage dialogs and seasonal switches are clickable", TransferLayout);
            Run("live, reconnected and imported marks at the same position survive", SamePositionMarks);
            Run("a repeated live tail cannot swallow an earlier new point", LiveTailOverlap);
            Run("latest game boundary and imported discovery undo", ImportHistory);
            Run("joint search intersection and missing common region", JointSearch);
            Run("File is first and drawing export requires strokes", () => {
                var menu = SheetLayout.Build(new ChartData(), new ChartUiState { OpenMenu = "File" });
                Check(menu.First(e => e.Action?.StartsWith("menu:") == true).Action == "menu:File", "File missing");
                Check(menu.Any(e => e.Text == "Export drawing..." && e.Action == null), "empty drawing export enabled");
            });
            Run("drawing groups and portable PNGs round trip", ExchangeRoundTrip);
            Run("import folder refresh lists only top-level PNGs", ImportFolder);
            Run("a saved chart reloads exactly", SavedChartReloads);
            Run("loading an older save rolls the chart back", OlderSaveRollsBack);
            Run("an empty store leaves no mod data behind", EmptyStoreRemovesKey);
            Run("a parchment's paper size is saved with it and offered in View", PaperSizeSaved);
            Run("unreadable chart data is left untouched", UnreadableDataIsKept);
            Run("an unsold parchment has no chart", UnsoldHasNoChart);
            Run("zooming keeps the point under the pointer", ZoomKeepsPoint);
            Run("dragging moves the map with the pointer", PanFollowsPointer);
            Run("clicking a location finds it", HitFindsLocation);
            Run("artwork and freehand survive editing and reload", ArtRoundTrip);
            Run("undo and redo step through changes", UndoRedo);
            Run("only the ten most recent edits can be undone", UndoHistoryLimit);
            Run("shift-clicking adds to and takes from the selection", ShiftSelection);
            Run("locked locations survive Delete and dragging", LockedStayPut);
            Run("a selection box picks the locations inside it", MarqueeSelects);
            Run("menus and panels stay on the sheet and off the map", LayoutFits);
            Run("the island library searches and hides secrets", LibraryFilters);
            Run("clicking a menu's margin reaches nothing beneath it", MenuMarginBlocks);
            Run("the grid keeps whole degrees as you zoom out", GridKeepsDegrees);
            Run("a location named after an island shows that island", NamedIslandShows);
            Run("clicking anywhere on a location's island picks it", IslandClickPicksLocation);
            Run("stacked items are all found, nearest first", StackedHitsInOrder);
            Run("the measure line is kept, saved, undone and deleted", MeasureLineLifecycle);
            Run("measurements read as desktop Chartroom reads them", MeasureFormatting);
            Run("coordinates show to the hundredth", CoordinatesToHundredths);
            Run("crowded names give way, selected ones first", LabelsGiveWay);
            Run("a later overlay covers an earlier one, and encounter popouts put the type on its own row", OverlaysStack);
            Run("the Oil artwork style keeps edges and transparency", OilKeepsShapeAndAlpha);
            Run("boats are saved with their place and clicking one picks it", BoatsAtPlaces);
            Run("island outlines fill their whole area", IslandsTriangulate);
            Run("every kind of chart item is saved and reloads exactly", AllItemsReload);
            Run("unknown desktop fields survive a save", UnknownFieldsKept);
            Run("saving a route moves it into a saved route, undoably", SaveRouteUndo);
            Run("dead reckoning sails the course for the time given", DeadReckoningSails);
            Run("a search area holds its centre and not its origin", SearchCovers);
            Run("a search moved with its anchor follows it", SearchFollowsAnchor);
            Run("every item kind can be found by clicking it", EveryKindHits);
            Run("long notes wrap quickly and every line fits", LongTextWraps);
            Run("the Map menu draws the game's islands where this game has them", MapIslands);
            Run("Voyage Recorder log lines update track, discoveries, notes, fixes and dismissals", VoyageRecorderIntegration);
            Run("the navigator's track is read, synced, hidden and cleared", NavigatorTrack);
            Run("a leg of the navigator's track can be picked, named and deleted", NavigatorLegEditing);
            Run("chart items sort within their groups", ItemSorting);
            Run("only this save's own recording is offered for import", PreviousRecording);
            Run("mission miles follow the game clock, as TimeScale sets it", MissionMilesFollowClock);
            Run("a game chart lines up with its paper closed and shows its whole print open", GameChartView);
            Run("an open chart widens so its panels sit beside a square map", WideOpenSheet);
            Run("comparison .voyage.json files parse, interpolate and survive save/reload", VoyageComparisonRoundTrip);
            Run("Voyage menu holds all track toggles and fits on the sheet", VoyageMenuAndLayoutFit);
            Run("image decoders handle BMP, GIF and WebP headers and pixels", ImageDecodingChecks);
            Run("tool buttons use plain ink and Chart items search says Search...", ToolInkAndSearchChecks);
            Run("pinned artwork stays on view across pan, moves in view space, and reloads", PinnedArtworkStaysOnView);
            Run("chart items fold by type and move to the hidden group, kept with the chart", ItemGroupsAndHiding);
            Run("undo does not erase live Voyage Recorder positions", UndoKeepsLiveVoyagePositions);
            Run("save gameId and per-parchment sync opt-in persist across reloads", GameIdAndSyncOptInPersist);
            Run("ChartSync diffs, applies desktop ops safely across undo, and fits the Sync menu", ChartSyncRoundTripAndUndoSafety);
            Run("desktop gets the game clock back when it sends another", DesktopClockCorrected);
            Run("saves from 0.7.0 and 0.7.2 at 50% get each hand-placed search area back where it was drawn", ReleasedSaveSearchesComeBack);
            Run("missions recorded at another game clock land at their port", RecordedMissionsFollowTheirClock);
            Run("changing the game clock moves nothing on a chart", ClockChangeMovesNothing);
            Run("choosing desktop takes its edits in game clock miles", DesktopCopyInGameMiles);
            Run("realism toggles hide coordinates, time, and distance/bearing cleanly", RealismHideTogglesWork);
            Run("Map winds and Climate winds panel compute and lay out cleanly", WindsAndClimatePanelWork);
            Run("? menu, Controls card and spotlight tutorial fit and pass through clicks", QuestionMenuAndTutorialWork);
            Run("seamless ocean blend eliminates border seams and preserves mean color", SeamlessBlendChecks);
            Run("found charts all turn up once before any comes again", FoundBagRounds);
            Run("found charts added or switched off mid-round never repeat", FoundBagChanges);
            Run("the premade found charts and found chart files read as charts", FoundChartFilesRead);
            Run("found charts have no recording and synced ops/replacements keep custom items", FoundChartsAndSyncPreserveItems);
            Run("charts of items the game no longer has are not saved", StorePrunesGoneItems);
            Run("Virtual Crew 0.4.2 session fixes refine in place, survive reload, and stay dismissed", SessionFixesRefineAndPersist);
            Run("live boats show on charted islands too, once and without repeats", LiveBoatsOnChartedIslands);
            Run("prevailing wind analysis covers trade winds, Climate, and routes only when a wind layer is on", LegAndRouteWindAnalysis);
            Run("vertical tool rail stays visible when the left panel is hidden and shows hover tooltips", ToolRailVisibleWhenLeftPanelHidden);
            Console.WriteLine(failures == 0 ? "All tests passed." : failures + " test(s) failed.");
            return failures == 0 ? 0 : 1;
        }

        private static void LegAndRouteWindAnalysis()
        {
            var chart = new ChartData();
            Check(ChartWinds.AnalyzeLeg(new GeoPoint(31, -6), new GeoPoint(31, 2), chart) == null, "no wind analysis when wind layers are off");

            chart.Layers["tradeWinds"] = true;
            var trade = ChartWinds.AnalyzeLeg(new GeoPoint(31, -6), new GeoPoint(31, 2), chart);
            Check(trade != null && trade.Mode == "trade", "expected trade wind analysis");
            Check(trade.Zones.Count == 2 && trade.Zones[0].Pct == 50 && trade.Zones[1].Pct == 50, "expected exact 50/50 split at 2W");
            Check(trade.DownwindPct == 50 && trade.CrosswindPct == 0 && trade.UpwindPct == 50, "expected 50% downwind / 50% upwind");

            chart.Layers["climateWinds"] = true;
            chart.ClimateDay = 0;
            var west = ChartWinds.AnalyzeLeg(new GeoPoint(31, -15.1), new GeoPoint(31, -14.9), chart);
            Check(west.OutsideCoveragePct == 50, "half of the leg is outside the western Climate boundary");
            var north = ChartWinds.AnalyzeLeg(new GeoPoint(50.05, 0), new GeoPoint(49.85, 0), chart);
            Check(north.OutsideCoveragePct == 25, "a quarter of the leg is outside the northern Climate boundary");
            var winter = ChartWinds.AnalyzeLeg(new GeoPoint(31, -6), new GeoPoint(31, 2), chart);
            Check(winter != null && winter.Mode == "climate" && winter.AvgSpeedMs.HasValue && winter.AvgSpeedMs.Value > 12 && winter.AvgSpeedMs.Value < 18, "expected winter Climate speed ~14.6 m/s");
            chart.ClimateDay = 46;
            var summer = ChartWinds.AnalyzeLeg(new GeoPoint(31, -6), new GeoPoint(31, 2), chart);
            Check(summer != null && summer.AvgSpeedMs.HasValue && summer.AvgSpeedMs.Value > 6 && summer.AvgSpeedMs.Value < 11, "expected summer Climate speed ~8.1 m/s");

            // Long multi-day Climate passage advances the date along the route using speed and respects ClockPercent.
            chart.ClimateDay = 0;
            chart.SpeedKn = 2; // 1,120 nm at 2 kn = 23.3 days (Winter into Spring)
            var slowWinter = ChartWinds.AnalyzeRoute(new[] { new GeoPoint(31, -6), new GeoPoint(31, 2) }, chart);
            Check(slowWinter != null && slowWinter.SeasonLabel == "Winter to Spring", "23-day passage from day 0 should span Winter to Spring, got: " + slowWinter?.SeasonLabel);
            Check(Math.Abs(slowWinter.AvgSpeedMs.Value - winter.AvgSpeedMs.Value) > 0.5, "date-advancing Climate wind should differ from single-day snapshot");
            double savedClock = ChartData.ClockPercent;
            try
            {
                ChartData.ClockPercent = 50; // half game-clock miles => ~11.7 days (stays in Winter)
                var halfClock = ChartWinds.AnalyzeRoute(new[] { new GeoPoint(31, -6), new GeoPoint(31, 2) }, chart);
                Check(halfClock != null && halfClock.SeasonLabel == "Winter", "50% clock halves passage days and stays in Winter, got: " + halfClock?.SeasonLabel);
            }
            finally
            {
                ChartData.ClockPercent = savedClock;
                chart.SpeedKn = 6;
            }

            chart.SetMeasure(-6, 31, 2, 31);
            chart.Select(chart.Measure.Id, false);
            bool savedMapEnabled = ChartMap.Enabled;
            ChartMap.Enabled = true;
            List<SheetElement> elements;
            try
            {
                elements = SheetLayout.Build(chart, new ChartUiState());
                Check(elements.Any(e => e.Action == "toggle-climate-panel"), "Climate winds layer should show Winds toggle button in menu bar");
                Check(elements.Any(e => e.Action == "climate-day"), "Climate winds panel should render when not hidden");
                var hiddenClimate = SheetLayout.Build(chart, new ChartUiState { ClimatePanelHidden = true });
                Check(!hiddenClimate.Any(e => e.Action == "climate-day"), "ClimatePanelHidden should hide the Climate winds panel");
            }
            finally
            {
                ChartMap.Enabled = savedMapEnabled;
            }
            Check(elements.Any(e => e.Text != null && e.Text.Contains("kn")), "measure inspector should show Climate speed in knots");
            Check(elements.Any(e => e.Text == "Downwind"), "measure inspector should show Downwind sector column");
        }

        private static void ToolRailVisibleWhenLeftPanelHidden()
        {
            SheetLayout.Width = SheetLayout.OpenWidth;
            var chart = new ChartData { LeftOpen = false };
            var ui = new ChartUiState { HoverTool = "route" };
            var elements = SheetLayout.Build(chart, ui);
            int toolCount = elements.Count(e => e.Action != null && e.Action.StartsWith("tool:", StringComparison.Ordinal));
            Check(toolCount == SheetLayout.Tools.Length, "all tools should stay on the rail when LeftOpen is false");
            Check(elements.Any(e => e.Overlay && e.PassThrough && e.Text == "Plot route"), "hovering a rail tool should show its tooltip");
            var routeBtn = elements.First(e => e.Action == "tool:route");
            Check(SheetLayout.HitToolRail(routeBtn.Rect.CenterX, routeBtn.Rect.CenterY) == "route", "HitToolRail should identify hovered tool");

            // Expanded tool rail pushes Left panel right; RouteSummary must clear LeftFor(ui).
            var routeChart = new ChartData { LeftOpen = true };
            routeChart.AddRoutePoint(-6, 31, null);
            routeChart.AddRoutePoint(2, 31, null);
            var expandedUi = new ChartUiState { ToolsExpanded = true };
            var expandedElements = SheetLayout.Build(routeChart, expandedUi);
            var routeLabel = expandedElements.First(e => e.Overlay && e.Text == "Route");
            Check(routeLabel.Rect.X > SheetLayout.LeftFor(expandedUi).Right, "RouteSummary should clear expanded details panel");

            // Top and Bottom horizontal tool bars: snug over the map, no toggle button, side panels keep full height.
            try
            {
                SheetLayout.ToolbarPosition = SheetLayout.ToolbarTop;
                var topElements = SheetLayout.Build(routeChart, new ChartUiState { HoverTool = "measure" });
                Check(!topElements.Any(e => e.Action == "toggle-tool-rail"), "top tool bar should omit expand toggle");
                Check(topElements.Any(e => e.Action == "toggle-toolbar"), "top tool bar should show Tools hide toggle in menu bar");
                Check(Math.Abs(SheetLayout.Rail.X - SheetLayout.Map(routeChart).X) < 1f, "top tool bar should be left-aligned with the map");
                Check(SheetLayout.Rail.W < SheetLayout.Width - 2 * SheetLayout.Margin - 200, "top tool bar should be sized snugly to its buttons");
                Check(SheetLayout.Map(routeChart).Top < SheetLayout.Rail.Y, "map should sit below top tool bar");
                Check(SheetLayout.Left.Top > SheetLayout.Map(routeChart).Top, "left panel should keep full height with top tool bar");
                var topTip = topElements.First(e => e.Overlay && e.PassThrough && e.Text == "Measure");
                Check(topTip.Rect.Top < SheetLayout.Rail.Y, "top tool bar tooltip should appear below the bar");

                var hiddenTop = SheetLayout.Build(routeChart, new ChartUiState { ToolbarHidden = true });
                Check(!hiddenTop.Any(e => e.Action == "tool:measure"), "hidden horizontal tool bar should omit tool buttons");
                Check(Math.Abs(SheetLayout.Map(routeChart).Top - SheetLayout.Left.Top) < 1f, "hiding top tool bar should restore full map height");

                SheetLayout.ToolbarPosition = SheetLayout.ToolbarBottom;
                var bottomElements = SheetLayout.Build(routeChart, new ChartUiState { HoverTool = "measure" });
                Check(!bottomElements.Any(e => e.Action == "toggle-tool-rail"), "bottom tool bar should omit expand toggle");
                Check(Math.Abs(SheetLayout.Rail.X - SheetLayout.Map(routeChart).X) < 1f, "bottom tool bar should be left-aligned with the map");
                Check(SheetLayout.Rail.W < SheetLayout.Width - 2 * SheetLayout.Margin - 200, "bottom tool bar should be sized snugly to its buttons");
                Check(SheetLayout.Map(routeChart).Y > SheetLayout.Rail.Top, "map should sit above bottom tool bar");
                Check(SheetLayout.Left.Y < SheetLayout.Map(routeChart).Y, "left panel should keep full height with bottom tool bar");
                var bottomTip = bottomElements.First(e => e.Overlay && e.PassThrough && e.Text == "Measure");
                Check(bottomTip.Rect.Y > SheetLayout.Rail.Top, "bottom tool bar tooltip should appear above the bar");
            }
            finally
            {
                SheetLayout.ToolbarPosition = SheetLayout.ToolbarLeft;
                SheetLayout.HorizontalToolbarHidden = false;
            }
        }

        private static List<string> Draw(FoundBag bag, IList<string> available, int count, Random random)
        {
            var drawn = new List<string>();
            for (int i = 0; i < count; i++) drawn.Add(bag.Next(available, n => random.Next(n)));
            return drawn;
        }

        private static void FoundBagRounds()
        {
            var keys = Enumerable.Range(0, 7).Select(i => "chart" + i).ToList();
            for (int seed = 0; seed < 200; seed++)
            {
                var random = new Random(seed);
                var bag = new FoundBag();
                var first = Draw(bag, keys, 7, random);
                Check(first.Distinct().Count() == 7, "a chart repeated within the first round");
                // Saved and loaded between rounds, as when the player saves.
                var reloaded = new FoundBag();
                Check(reloaded.Load(bag.Serialize()) == null, "order did not reload");
                var second = Draw(reloaded, keys, 7, random);
                Check(second.Distinct().Count() == 7, "a chart repeated within the second round");
                Check(second[0] != first[6], "a new round began with the chart found last");
                // Saved mid-round: the round goes on where it was.
                var mid = new FoundBag();
                var start = Draw(mid, keys, 3, random);
                var resumed = new FoundBag();
                resumed.Load(mid.Serialize());
                var rest = Draw(resumed, keys, 4, random);
                Check(start.Concat(rest).Distinct().Count() == 7, "a reloaded round repeated a chart");
            }
            Check(new FoundBag().Next(new List<string>(), n => 0) == null, "a chart came from nothing");
            Check(new FoundBag().Load("not json") != null, "unreadable order was accepted");
        }

        private static void SessionFixesRefineAndPersist()
        {
            var chart = new ChartData();
            var first = ChartVoyage.ReadVoyageRecorder(
                "{\"type\":\"fix\",\"day\":5,\"hour\":10.0,\"source\":\"virtualcrew\",\"tool\":\"quadrant\",\"session\":\"D5-Day-1\",\"navigator\":\"Tobias\",\"lat\":31.25,\"error\":0.75}\n");
            Check(ChartVoyage.ApplyToChart(chart, first, firstRun: false), "first session fix should apply");
            Check(chart.NavigatorFixes.Count == 1, "expected 1 session fix");
            Check(chart.NavigatorFixes[0].Session == "D5-Day-1", "session label preserved");
            Check(chart.NavigatorFixes[0].Key == "session|D5-Day-1", "session key used");

            var second = ChartVoyage.ReadVoyageRecorder(
                "{\"type\":\"fix\",\"day\":5,\"hour\":11.5,\"source\":\"virtualcrew\",\"tool\":\"star-finder\",\"session\":\"D5-Day-1\",\"navigator\":\"Tobias\",\"lat\":31.32,\"lon\":-4.61,\"error\":0.35}\n");
            Check(ChartVoyage.ApplyToChart(chart, second, firstRun: false), "second sight in same session should refine in place");
            Check(chart.NavigatorFixes.Count == 1, "same session must not duplicate fix");
            Check(chart.NavigatorFixes[0].Tool == "star-finder", "custom instrument name updated");
            Check(Math.Abs((chart.NavigatorFixes[0].FixLat ?? 0) - 31.32) < 0.001, "combined lat updated");
            Check(Math.Abs((chart.NavigatorFixes[0].FixLon ?? 0) - (-4.61)) < 0.001, "combined lon updated");
            Check(Math.Abs(chart.NavigatorFixes[0].Error - 0.35) < 0.001, "combined error updated");

            var reloaded = ChartData.FromJson(chart.ToJson());
            Check(reloaded.NavigatorFixes.Count == 1 && reloaded.NavigatorFixes[0].Session == "D5-Day-1", "session survives save/reload");

            chart.DismissedFixes.Add("session|D5-Day-1");
            chart.NavigatorFixes.Clear();
            var third = ChartVoyage.ReadVoyageRecorder(
                "{\"type\":\"fix\",\"day\":5,\"hour\":12.0,\"source\":\"virtualcrew\",\"tool\":\"chronometer\",\"session\":\"D5-Day-1\",\"navigator\":\"Tobias\",\"lat\":31.30,\"lon\":-4.60,\"error\":0.25}\n");
            Check(!ChartVoyage.ApplyToChart(chart, third, firstRun: false), "dismissed session fix must stay dismissed");
            Check(chart.NavigatorFixes.Count == 0, "dismissed session must not re-add");

            // File parsing rejects older readings and protects complete fixes at equal game times.
            var outOfOrder = ChartVoyage.ReadVoyageRecorder(
                "{\"type\":\"fix\",\"utc\":1700000200,\"day\":6,\"hour\":12.0,\"source\":\"virtualcrew\",\"tool\":\"chronocompass\",\"session\":\"D6-Day-1\",\"navigator\":\"Tobias\",\"lat\":32.30,\"lon\":-5.60,\"error\":0.25}\n" +
                "{\"type\":\"fix\",\"utc\":1700000150,\"day\":6,\"hour\":10.0,\"source\":\"virtualcrew\",\"tool\":\"quadrant\",\"session\":\"D6-Day-1\",\"navigator\":\"Tobias\",\"lat\":32.25,\"error\":0.75}\n" +
                "{\"type\":\"fix\",\"utc\":1700000400,\"day\":6,\"hour\":12.0,\"source\":\"virtualcrew\",\"tool\":\"quadrant\",\"session\":\"D6-Day-1\",\"navigator\":\"Tobias\",\"lat\":32.99,\"error\":0.90}\n");
            Check(outOfOrder.Fixes.Count == 1, "expected 1 parsed fix for D6-Day-1");
            Check(Math.Abs((outOfOrder.Fixes[0].FixLat ?? 0) - 32.30) < 0.001, "older reading must not overwrite newer fix while parsing");
            Check(outOfOrder.Fixes[0].HasLon && Math.Abs((outOfOrder.Fixes[0].FixLon ?? 0) - (-5.60)) < 0.001, "partial reading at equal time must not overwrite complete fix");

            // Merging preserves ID and manual flags, prefers later utc on tie, and rejects older/partial downgrades.
            var orderChart = new ChartData();
            ChartVoyage.ApplyToChart(orderChart, ChartVoyage.ReadVoyageRecorder(
                "{\"type\":\"fix\",\"utc\":1700000100,\"day\":7,\"hour\":10.0,\"source\":\"virtualcrew\",\"tool\":\"quadrant\",\"session\":\"D7-Day-1\",\"navigator\":\"Tobias\",\"lat\":33.25,\"error\":0.75}\n"), firstRun: false);
            string origId = orderChart.NavigatorFixes[0].Id;
            orderChart.NavigatorFixes[0].ShowLabel = false;
            orderChart.NavigatorFixes[0].Hidden = true;
            orderChart.NavigatorFixes[0].Unlisted = true;

            // Equal time partial -> complete upgrades.
            Check(ChartVoyage.ApplyToChart(orderChart, ChartVoyage.ReadVoyageRecorder(
                "{\"type\":\"fix\",\"utc\":1700000100,\"day\":7,\"hour\":10.0,\"source\":\"virtualcrew\",\"tool\":\"star-finder\",\"session\":\"D7-Day-1\",\"navigator\":\"Tobias\",\"lat\":33.32,\"lon\":-6.61,\"error\":0.35}\n"), firstRun: false),
                "complete reading at equal time should upgrade partial fix");
            Check(orderChart.NavigatorFixes[0].Id == origId && !orderChart.NavigatorFixes[0].ShowLabel && orderChart.NavigatorFixes[0].Hidden && orderChart.NavigatorFixes[0].Unlisted,
                "refinement preserves id and manual visibility flags");

            // Equal time later utc (both complete) updates.
            Check(ChartVoyage.ApplyToChart(orderChart, ChartVoyage.ReadVoyageRecorder(
                "{\"type\":\"fix\",\"utc\":1700000250,\"day\":7,\"hour\":10.0,\"source\":\"virtualcrew\",\"tool\":\"chronocompass\",\"session\":\"D7-Day-1\",\"navigator\":\"Tobias\",\"lat\":33.35,\"lon\":-6.65,\"error\":0.20}\n"), firstRun: false),
                "later utc at equal time should update complete fix");
            // Equal time earlier utc is rejected.
            Check(!ChartVoyage.ApplyToChart(orderChart, ChartVoyage.ReadVoyageRecorder(
                "{\"type\":\"fix\",\"utc\":1700000150,\"day\":7,\"hour\":10.0,\"source\":\"virtualcrew\",\"tool\":\"chronocompass\",\"session\":\"D7-Day-1\",\"navigator\":\"Tobias\",\"lat\":33.01,\"lon\":-6.01,\"error\":0.99}\n"), firstRun: false),
                "earlier utc at equal time must be rejected");
            // Older game time is rejected.
            Check(!ChartVoyage.ApplyToChart(orderChart, ChartVoyage.ReadVoyageRecorder(
                "{\"type\":\"fix\",\"utc\":1700000050,\"day\":7,\"hour\":9.0,\"source\":\"virtualcrew\",\"tool\":\"chronocompass\",\"session\":\"D7-Day-1\",\"navigator\":\"Tobias\",\"lat\":30.00,\"lon\":-3.00,\"error\":1.00}\n"), firstRun: false),
                "older game time must be rejected");
            // Equal time partial is rejected.
            Check(!ChartVoyage.ApplyToChart(orderChart, ChartVoyage.ReadVoyageRecorder(
                "{\"type\":\"fix\",\"utc\":1700000999,\"day\":7,\"hour\":10.0,\"source\":\"virtualcrew\",\"tool\":\"quadrant\",\"session\":\"D7-Day-1\",\"navigator\":\"Tobias\",\"lat\":33.99,\"error\":0.50}\n"), firstRun: false),
                "partial reading at equal time must not overwrite complete fix");

            // Reloading an older save turns the game's clock back: the sight taken again replaces the abandoned one.
            const string abandoned = "{\"type\":\"fix\",\"utc\":1700000100,\"day\":8,\"hour\":11.0,\"source\":\"virtualcrew\",\"tool\":\"chronocompass\",\"session\":\"D8-Day-1\",\"lat\":31,\"lon\":-4,\"error\":0.25}\n";
            const string retaken = "{\"type\":\"fix\",\"utc\":1700009000,\"day\":8,\"hour\":10.5,\"source\":\"virtualcrew\",\"tool\":\"quadrant\",\"session\":\"D8-Day-1\",\"lat\":33,\"error\":0.5}\n";
            var bothSights = ChartVoyage.ReadVoyageRecorder(abandoned + retaken).Fixes;
            Check(bothSights.Count == 1 && bothSights[0].FixLat == 33, "a sight retaken after a reload must win while parsing");
            var reloadChart = new ChartData();
            ChartVoyage.ApplyToChart(reloadChart, ChartVoyage.ReadVoyageRecorder(abandoned), firstRun: false);
            Check(ChartVoyage.ApplyToChart(reloadChart, ChartVoyage.ReadVoyageRecorder(retaken), firstRun: false) &&
                reloadChart.NavigatorFixes[0].FixLat == 33 && !reloadChart.NavigatorFixes[0].HasLon, "a sight retaken after a reload must win on the chart");
            Check(!ChartVoyage.ApplyToChart(reloadChart, ChartVoyage.ReadVoyageRecorder(abandoned), firstRun: false), "the abandoned sight must not come back");
        }

        private static void LiveBoatsOnChartedIslands()
        {
            bool enabled = ChartMap.Enabled;
            var offset = ChartMap.ScrambledOffset;
            var stationed = ChartMap.BoatsAtIsland;
            try
            {
                ChartMap.Enabled = true;
                ChartMap.ScrambledOffset = number => new GeoPoint(0, 0);
                ChartMap.BoatsAtIsland = number => number == 1 ? new[] { "vanilla/dhow", "vanilla/brig" } : new string[0];
                var chart = new ChartData();
                chart.Layers["mapBoats"] = true;
                var gold = IslandCatalog.Find("alankh/gold_rock_city");
                Check(gold != null && gold.Number == 1, "Gold Rock City is island 1");
                Check(ChartMap.LiveBoats(chart).Count(row => row.Key.Island.Number == 1) == 1, "uncharted island shows its boats");
                var own = new ChartFeature { Id = ChartData.NewId("feature"), Name = "Gold Rock City", Lat = 12, Lon = 7, IslandId = gold.Id, ShowIsland = true, BoatIds = new[] { "vanilla/dhow" } };
                chart.Features.Add(own);
                var rows = ChartMap.LiveBoats(chart).Where(row => row.Key.Island.Number == 1).ToList();
                Check(rows.Count == 1, "charted island shows its boats once, found " + rows.Count);
                if (rows.Count != 1) return;
                Check(rows[0].Key.Lat == 12 && rows[0].Key.Lon == 7, "boats sit beside the player's own island");
                Check(rows[0].Value.SequenceEqual(new[] { "vanilla/brig" }), "a boat already marked there is not drawn twice");
                chart.Features.Add(new ChartFeature { Id = ChartData.NewId("feature"), Name = "Again", Lat = 13, Lon = 8, IslandId = gold.Id, ShowIsland = true });
                Check(ChartMap.LiveBoats(chart).Count(row => row.Key.Island.Number == 1) == 1, "an island charted twice shows its boats once");
                chart.Layers["boats"] = false;
                Check(ChartMap.LiveBoats(chart).Single(row => row.Key.Island.Number == 1).Value.Length == 2, "with marked boats hidden every live boat shows");
                // Fire Fish Lagoon islets share game island numbers 26/27/28 with the lagoon towns and must not duplicate boat rows.
                chart.Layers["boats"] = true;
                ChartMap.BoatsAtIsland = number => number == 26 ? new[] { "vanilla/dhow" } : number == 27 ? new[] { "vanilla/sanbuq" } : number == 28 ? new[] { "vanilla/junk" } : new string[0];
                var ffl = ChartMap.LiveBoats(chart);
                Check(ffl.Count(row => row.Key.Island.Number == 26) == 1 && ffl.Single(row => row.Key.Island.Number == 26).Key.Island.Id == "firefish/fire_fish_town",
                    "Fire Fish Town (26) shows its boats once, not on every islet");
                Check(ffl.Count(row => row.Key.Island.Number == 27) == 1 && ffl.Single(row => row.Key.Island.Number == 27).Key.Island.Id == "firefish/kicia_bay",
                    "Kicia Bay (27) shows its boats once, not on every islet");
                Check(ffl.Count(row => row.Key.Island.Number == 28) == 1 && ffl.Single(row => row.Key.Island.Number == 28).Key.Island.Id == "firefish/senna",
                    "Sen'na (28) shows its boats once, not on its islet");
                chart.Features.Add(new ChartFeature { Id = ChartData.NewId("feature"), IslandId = "firefish/fire_fish_islands/west_islet", ShowIsland = true });
                Check(ChartMap.LiveBoats(chart).Single(row => row.Key.Island.Number == 28).Key.Island.Id == "firefish/senna",
                    "charting Lagoon West Islet must leave Sen'na's boats at Sen'na");
                chart.Layers["mapBoats"] = false;
                Check(ChartMap.LiveBoats(chart).Count == 0, "switched off shows none");
            }
            finally { ChartMap.Enabled = enabled; ChartMap.ScrambledOffset = offset; ChartMap.BoatsAtIsland = stationed; }
        }

        private static void FoundBagChanges()
        {
            for (int seed = 0; seed < 200; seed++)
            {
                var random = new Random(seed);
                var bag = new FoundBag();
                var keys = new List<string> { "a", "b", "c", "d" };
                var drawn = Draw(bag, keys, 2, random);
                // A new custom chart joins the round; "a" or whichever is left is switched off for a while.
                keys.Add("e");
                string off = keys.First(k => !drawn.Contains(k));
                var fewer = keys.Where(k => k != off).ToList();
                drawn.AddRange(Draw(bag, fewer, 2, random));
                drawn.AddRange(Draw(bag, keys, 1, random));
                Check(drawn.Distinct().Count() == 5 && drawn.All(keys.Contains), "round with changes: " + string.Join(",", drawn));
                Check(!drawn.Take(4).Contains(off), "a switched-off chart turned up");
            }
        }

        private static void FoundChartFilesRead()
        {
            string folder = System.IO.Path.Combine(AppContext.BaseDirectory, "found");
            var files = System.IO.Directory.GetFiles(folder, "*.json", System.IO.SearchOption.AllDirectories);
            Check(files.Length >= 48, "premade charts missing: " + files.Length);
            foreach (string path in files)
            {
                var entries = FoundChartFiles.Read("premade:" + System.IO.Path.GetFileName(path), System.IO.File.ReadAllBytes(path));
                Check(entries.Count > 0, path + " has no chart");
                bool otherWorld = path.Contains(System.IO.Path.DirectorySeparatorChar + "other-worlds" + System.IO.Path.DirectorySeparatorChar);
                foreach (var entry in entries)
                {
                    var chart = entry.Read();
                    Check(chart.AllItems().Any(), path + " read as an empty chart");
                    Check(!string.IsNullOrEmpty(chart.Extra.Str("name")), path + " lost its name");
                    if (otherWorld)
                    {
                        Check(!chart.Layer("islands") && !chart.Layer("grid"), path + " should hide base map layers");
                        Check(chart.Art.Any(a => a.IsStroke), path + " should include drawn coastlines");
                    }
                }
            }
            // A chart shared as an editable PNG from either app is one chart, keyed by its file.
            var shared = new ChartData();
            shared.Features.Add(new ChartFeature { Id = "f", Name = "Rendezvous", Lat = 33, Lon = 12 });
            byte[] png = ExchangePng.Embed(Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII="), shared.Portable(false, "Rendezvous"));
            var read = FoundChartFiles.Read("custom:rendezvous.chart.png", png);
            Check(read.Count == 1 && read[0].Key == "custom:rendezvous.chart.png", "PNG key");
            var store = LoadedStore();
            store.Set(1, shared);
            store.SetSynced(1, true);
            store.Set(2, read[0].Read());
            store.Set(3, read[0].Read());
            Check(!store.IsSynced(2) && !store.IsSynced(3), "found chart opted itself in");
            store.SetSynced(2, true);
            store.Get(2).Features.Single().Name = "Changed";
            var reload = LoadedStore();
            Check(reload.Load(store.Serialize()) == null && reload.ChartKey(2) == store.ChartKey(2), "found chart identity");
            Check(reload.IsSynced(1) && reload.IsSynced(2) && !reload.IsSynced(3) && reload.ChartKey(1) != reload.ChartKey(2), "sync membership");
            Check(reload.Get(1).Features.Single().Name == "Rendezvous" && reload.Get(3).Features.Single().Name == "Rendezvous" &&
                reload.Get(2).Features.Single().Name == "Changed", "duplicate found charts shared edits");
        }

        private static void FoundChartsAndSyncPreserveItems()
        {
            var found = new ChartData();
            found.AddLocation(30, 1).Name = "Wreck";
            found.Recording = new Dictionary<string, object>
            {
                ["game"] = "save-1",
                ["world"] = new Dictionary<string, object> { ["kind"] = "scrambled" },
                ["islandOffsets"] = new List<object> { 9000.0, -18000.0 }
            };
            var portable = found.Portable(false, "Wreck");
            var read = FoundChartFiles.Read("custom:wreck.json", System.Text.Encoding.UTF8.GetBytes(SimpleJson.Stringify(portable)))[0].Read();
            Check(read.Recording == null, "found chart kept a recording");

            var main = new ChartData();
            main.AddLocation(30, 1).Name = "Mine";
            var line = new ChartLine { Id = "line-1", Lat = 30, Lon = 1, EndLat = 31, EndLon = 2, Color = "blue" };
            main.Lines.Add(line);
            main.Recording = found.Recording;
            var gameRef = new Dictionary<string, object>
            {
                ["gameId"] = "save-1", ["itemId"] = 1,
                ["layout"] = new Dictionary<string, object> { ["kind"] = "scrambled", ["islandOffsets"] = new List<object> { 9000.0, -18000.0 } }
            };
            main.Extra["gameRef"] = gameRef;
            var shadow = ChartSync.CreateShadow(main);

            // Clearing recording via desktop ops leaves custom items and gameRef intact and diffs cleanly.
            var clearRecording = new List<object>
            {
                new Dictionary<string, object> { ["op"] = "field", ["chartId"] = "game:save-1:1", ["key"] = "recording", ["value"] = null, ["base"] = main.Recording },
                new Dictionary<string, object> { ["op"] = "field", ["chartId"] = "game:save-1:1", ["key"] = "gameRef", ["value"] = null, ["base"] = gameRef }
            };
            Check(ChartSync.ApplyOps(main, clearRecording), "clearing recording failed");
            Check(main.Recording == null, "recording was not cleared");
            Check(main.Features.Single().Name == "Mine" && main.Lines.Single().Id == "line-1", "custom items lost when recording cleared");
            Check(main.Extra.ContainsKey("gameRef"), "gameRef op was not ignored by ChartSync");
            var diff = ChartSync.Diff(shadow, "game:save-1:1", main);
            Check(diff.OfType<Dictionary<string, object>>().Any(op => op.Str("op") == "field" && op.Str("key") == "recording"), "recording change not diffed");

            // Taking a desktop copy with recording: null preserves custom desktop items and refuses duplicate IDs across lists.
            var desktop = main.ToJson();
            desktop.Remove("recording");
            Check(ChartSync.TakeDesktopCopy(main, desktop) != null, "valid desktop copy without recording rejected");
            Check(main.Features.Single().Name == "Mine" && main.Lines.Single().Id == "line-1" && main.Extra.ContainsKey("gameRef"),
                "desktop copy without recording lost items or gameRef");

            var dup = main.ToJson();
            dup.Arr("segments")[0] = new Dictionary<string, object>(dup.Arr("segments")[0] as Dictionary<string, object>)
            {
                ["id"] = main.Features.Single().Id
            };
            Check(ChartSync.TakeDesktopCopy(main, dup) == null && main.Features.Single().Name == "Mine" && main.Lines.Single().Id == "line-1",
                "desktop copy with duplicate id across lists overwrote parchment");
        }

        private static void StorePrunesGoneItems()
        {
            var store = LoadedStore();
            store.Set(11, new ChartData());
            store.Set(22, new ChartData());
            store.SetSize(22, 2f);
            Check(store.Prune(new List<int>()) == 0 && store.Count == 2, "nothing known yet, yet charts were dropped");
            Check(store.Prune(new List<int> { 11, 99 }) == 1, "prune count");
            Check(store.Get(11) != null && store.Get(22) == null && store.Size(22) == 1f, "wrong chart dropped");
        }

        private static void Run(string name, Action test)
        {
            try { test(); Console.WriteLine("PASS " + name); }
            catch (Exception error) { failures++; Console.WriteLine("FAIL " + name + ": " + error.Message); }
        }

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }

        private static ChartStore LoadedStore(string text = null)
        {
            var store = new ChartStore();
            Check(store.Load(text) == null, "store did not load");
            return store;
        }

        private static SheetRect MapOf(ChartData chart) => SheetLayout.Map(chart);

        private static void SavedChartReloads()
        {
            var store = LoadedStore();
            var chart = store.GetOrCreate(42);
            chart.Pan(100, -50);
            chart.ZoomAt(MapOf(chart), 2, 300, 300);
            chart.LeftOpen = false;
            chart.Layers["grid"] = false;
            var feature = chart.AddLocation(18.25, 34.5);
            feature.Name = "Shark rock";
            feature.Notes = "two lines\nof notes";
            feature.Day = "12";
            feature.IslandId = IslandCatalog.All[0].Id;
            feature.ShowName = false;
            feature.Locked = true;
            var modData = new Dictionary<string, string>();
            store.WriteTo(modData);

            var reloaded = LoadedStore(modData[ChartStore.Key]).Get(42);
            Check(reloaded != null, "chart missing after reload");
            Check(Math.Abs(reloaded.ViewLon - chart.ViewLon) < 1e-9 && Math.Abs(reloaded.ViewLat - chart.ViewLat) < 1e-9, "view moved");
            Check(Math.Abs(reloaded.Zoom - chart.Zoom) < 1e-9, "zoom changed");
            Check(!reloaded.LeftOpen && reloaded.RightOpen, "panel state lost");
            Check(!reloaded.Layer("grid") && reloaded.Layer("labels"), "layers lost");
            var copy = reloaded.Find(feature.Id);
            Check(copy != null && copy.Name == "Shark rock" && copy.Notes == "two lines\nof notes" && copy.Day == "12", "location details lost");
            Check(copy.IslandId == IslandCatalog.All[0].Id && !copy.ShowName && copy.Locked, "location settings lost");
            Check(Math.Abs(copy.Lat - 34.5) < 1e-9 && Math.Abs(copy.Lon - 18.25) < 1e-9, "location moved");
        }

        private static void OlderSaveRollsBack()
        {
            var store = LoadedStore();
            store.GetOrCreate(7).AddLocation(10, 30);
            var modData = new Dictionary<string, string>();
            store.WriteTo(modData);
            string older = modData[ChartStore.Key];

            store.GetOrCreate(7).AddLocation(11, 31);
            store.GetOrCreate(8).AddLocation(12, 32);
            Check(store.Get(7).Features.Count == 2, "edit not applied");

            store.Load(older);
            Check(store.Get(7).Features.Count == 1, "later location survived the rollback");
            Check(store.Get(8) == null, "later parchment survived the rollback");
        }

        private static void EmptyStoreRemovesKey()
        {
            var modData = new Dictionary<string, string> { [ChartStore.Key] = "stale", ["other"] = "kept" };
            LoadedStore().WriteTo(modData);
            Check(!modData.ContainsKey(ChartStore.Key), "stale chart data was saved into a game without charts");
            Check(modData["other"] == "kept", "another mod's data was touched");
        }

        private static void PaperSizeSaved()
        {
            var store = LoadedStore();
            store.GetOrCreate(7);
            store.GetOrCreate(8);
            store.SetSize(7, 5f);
            var reloaded = LoadedStore(store.Serialize());
            Check(reloaded.Size(7) == 5f && reloaded.Size(8) == 1f && reloaded.Size(99) == 1f, "a paper size did not come back from the save");
            Check(LoadedStore(store.Serialize().Replace("\"size\":5", "\"size\":40")).Size(7) == 5f, "a paper size past 5x was not held to 5x");

            // Offered on a parchment, named after its size; never on a game chart, whose paper is the game's.
            var view = SheetLayout.Build(new ChartData(), new ChartUiState { OpenMenu = "View", PaperSize = 4f });
            Check(view.Any(e => e.Text == "Paper size - 4x" && e.Action == "paper-size"), "View does not offer the paper size");
            Check(!SheetLayout.Build(new ChartData(), new ChartUiState { OpenMenu = "View" }).Any(e => e.Action == "paper-size"), "a game chart offered a paper size");
        }

        private static void UnreadableDataIsKept()
        {
            var store = new ChartStore();
            Check(store.Load("{ not json") != null, "bad data was accepted");
            Check(!store.Writable, "bad data would be overwritten");
            var modData = new Dictionary<string, string> { [ChartStore.Key] = "{ not json" };
            store.GetOrCreate(1)?.AddLocation(0, 0);
            store.WriteTo(modData);
            Check(modData[ChartStore.Key] == "{ not json", "unreadable data was replaced");
        }

        private static void UnsoldHasNoChart()
        {
            Check(new ChartStore().GetOrCreate(0) == null, "an unsold parchment got a chart");
        }

        private static void ZoomKeepsPoint()
        {
            var chart = new ChartData();
            var map = MapOf(chart);
            chart.ToWorld(map, 600, 900, out double lon, out double lat);
            chart.ZoomAt(map, 1.2 * 1.2 * 1.2, 600, 900);
            chart.ToSheet(map, lon, lat, out double x, out double y);
            Check(Math.Abs(x - 600) < 1e-6 && Math.Abs(y - 900) < 1e-6, "point drifted to " + x + ", " + y);
            chart.ZoomAt(map, 1e9, 600, 900);
            Check(chart.Zoom == ChartData.MaxZoom, "zoom not limited");
        }

        private static void PanFollowsPointer()
        {
            var chart = new ChartData();
            var map = MapOf(chart);
            chart.ToWorld(map, 700, 500, out double lon, out double lat);
            chart.Pan(40, -25);
            chart.ToSheet(map, lon, lat, out double x, out double y);
            Check(Math.Abs(x - 740) < 1e-6 && Math.Abs(y - 475) < 1e-6, "map did not follow the drag");
        }

        private static ChartFeature AddAt(ChartData chart, double x, double y)
        {
            chart.ToWorld(MapOf(chart), x, y, out double lon, out double lat);
            return chart.AddLocation(lon, lat);
        }

        private static void HitFindsLocation()
        {
            var chart = new ChartData();
            var feature = AddAt(chart, 700, 400);
            Check(chart.Hits(MapOf(chart), 710, 395).FirstOrDefault() == feature.Id, "nearby click missed");
            Check(chart.Hits(MapOf(chart), 760, 400).Count == 0, "far click hit");
            chart.Layers["locations"] = false;
            Check(chart.Hits(MapOf(chart), 700, 400).Count == 0, "a hidden location was clicked");
            Check(chart.FeaturesIn(MapOf(chart), 600, 300, 800, 500).Count == 0, "a hidden location was boxed");
        }

        private static void ImportFolder()
        {
            var dir = System.IO.Directory.CreateTempSubdirectory();
            try
            {
                string FileAt(string name) => System.IO.Path.Combine(dir.FullName,name);
                System.IO.File.WriteAllText(FileAt("ignore.json"), "");
                dir.CreateSubdirectory("nested");
                System.IO.File.WriteAllText(FileAt("nested/hidden.png"), "");
                Check(ExchangePng.ListFiles(dir.FullName).Length == 0,"unrelated files shown");
                System.IO.File.WriteAllText(FileAt("z.png"), "");
                System.IO.File.WriteAllText(FileAt("A.PNG"), "");
                var files = ExchangePng.ListFiles(dir.FullName);
                Check(files.SequenceEqual(new[] { FileAt("A.PNG"), FileAt("z.png") }), "refresh missed PNGs");
                var ui = new ChartUiState { FileMode="Import drawing", Files=files };
                var list = SheetLayout.Build(new ChartData(),ui);
                Check(list.Any(e => e.Action=="file-pick:0" && e.Text=="A.PNG") && list.Any(e => e.Action=="file-refresh"),"picker actions");
            }
            finally { dir.Delete(true); }
        }

        private static void MenuWheel()
        {
            var c = new ChartData();
            var ui = new ChartUiState { MenuRowLimit = 10, PaperSize = 1 };
            foreach (string menu in new[] { "View", "Voyage" })
            {
                ui.OpenMenu = menu;
                string last = menu == "View" ? "paper-size" : "voyage-compare";
                var page = SheetLayout.Build(c, ui);
                Check(!page.Any(e => e.Action == last), "long menu exceeds small screen");
                var first = page.First(e => e.Overlay && e.Action != null);
                Check(!ui.ScrollOverlay(0, 0, 2), "wheel outside menu captured");
                Check(ui.ScrollOverlay(first.Rect.CenterX, first.Rect.CenterY, 100), "wheel ignored");
                var tail = SheetLayout.Build(c, ui);
                var end = tail.Single(e => e.Action == last).Rect;
                Check(SheetLayout.Hit(tail, end.CenterX, end.CenterY)?.Action == last, "last row not clickable");
                Check(!tail.Any(e => e.Action == first.Action), "first row still visible");
                ui.ScrollOverlay(end.CenterX, end.CenterY, -100);
                Check(SheetLayout.Build(c, ui).Any(e => e.Action == first.Action), "cannot return to first row");
                ui.ScrollOverlay(first.Rect.CenterX, first.Rect.CenterY, 100);
            }
        }

        private static void ComparisonWheel()
        {
            var c = new ChartData();
            var ui = new ChartUiState { CompareOpen = true, VoyageFiles = Enumerable.Range(0, 50).Select(i => i + ".voyage.json").ToArray() };
            var row = SheetLayout.Build(c, ui).Single(e => e.Action == "compare-add:0").Rect;
            Check(ui.ScrollOverlay(row.CenterX, row.CenterY, 100), "comparison list ignored wheel");
            Check(SheetLayout.Build(c, ui).Any(e => e.Action == "compare-add:49"), "last comparison file missing");
        }

        private static void JointSearch()
        {
            var c = new ChartData();
            foreach (double lat in new[] { 0.0, 0.08, 0.16 })
                c.AddSearch(new ChartSearch { Label = "Port", Bearing = 90, Lat = lat, DistanceNm = ChartData.MilesPerDegree, SpreadDeg = 6 });
            Check(c.SearchLayout().Count == 3, "three-way region missed");
            c.Searches[1].Lat = 0.16;
            c.Searches[2].Lat = 0.32;
            Check(c.SearchLayout().Count == 0, "pairwise chain falsely merged");
            c.Searches[2].Label = "Other";
            Check(c.SearchLayout().Count == 2, "renamed clue did not leave group");
            var restored = ChartData.ReadPortable(c.Portable(false, "Sample"), false);
            Check(restored.SearchLayout().Count == 2 && restored.Searches.Count == 3, "editable exchange lost clues");
        }

        private static void TrackSyncReplay()
        {
            var c = new ChartData();
            VoyageTransfer.Import(c, VoyageTransfer.Read(Positions));
            c.AddLocation(1, 1);
            var last = c.Track.Last();
            var ops = new List<object> { new Dictionary<string, object> {
                ["op"] = "put", ["list"] = "track", ["chartId"] = "game:test:1",
                ["item"] = new Dictionary<string, object> { ["id"] = last.Id, ["lat"] = 22.0, ["lon"] = 1.5,
                    ["t"] = 57.0, ["name"] = "New", ["source"] = "voyage" } } };
            Check(ChartSync.ApplyOps(c, ops), "desktop edit rejected");
            Check(c.Undo() && c.Track.Last().Name == "New", "undo overwrote synced edit");
            c = ChartData.FromJson(SimpleJson.ParseObject(SimpleJson.Stringify(c.ToJson())));
            ChartVoyage.ApplyToChart(c, VoyageTransfer.Read(Positions), true);
            Check(c.Track.Count == 3 && c.Track.Last().Lat == 22, "sync edit duplicated after save");
            Check(VoyageTransfer.Import(c, VoyageTransfer.Read(Positions)) == 0, "import duplicated edited tail");
        }

        private static void TransferLayout()
        {
            var c = new ChartData();
            c.Layers["trackKey"] = true;
            void Click(ChartUiState ui, params string[] actions)
            {
                var elements = SheetLayout.Build(c, ui);
                foreach (string action in actions)
                {
                    var r = elements.Single(e => e.Action == action).Rect;
                    Check(r.X >= 0 && r.Y >= 0 && r.Right <= SheetLayout.Width && r.Top <= SheetLayout.Height &&
                        SheetLayout.Hit(elements, r.CenterX, r.CenterY)?.Action == action, "unreachable " + action);
                }
            }
            Click(new ChartUiState(), "layer:windWinter", "layer:windSpring", "layer:windSummer", "layer:windAutumn");
            Click(new ChartUiState { FileMode = "Paste positions" }, "field:positions", "file-accept", "file-close");
            Click(new ChartUiState { FileMode = "Import track", Files = new[] { "sample.jsonl" } }, "file-pick:0", "file-refresh");
            Click(new ChartUiState { FileMode = "Import track", ImportPreview = VoyageTransfer.Read(Positions) }, "file-accept", "file-refresh");
            Click(new ChartUiState { FileMode = "Export voyage", ExportRange = "3 points" }, "field:file-name", "field:export-first", "field:export-last", "file-accept");
        }

        private static void SamePositionMarks()
        {
            const string sample = "{\"type\":\"position\",\"day\":1,\"hour\":8,\"lat\":20,\"lon\":1,\"utc\":100}";
            const string mark = "{\"type\":\"position\",\"day\":1,\"hour\":8,\"lat\":20,\"lon\":1,\"event\":\"mark\",\"id\":\"mark-1\",\"utc\":101}";
            foreach (string path in new[] { "poll", "reconnect", "import" })
            {
                var c = new ChartData { FollowLive = true };
                ChartVoyage.ApplyToChart(c, VoyageTransfer.Read(sample), false);
                var batch = VoyageTransfer.Read(path == "poll" ? mark : sample + "\n" + mark);
                if (path == "import") VoyageTransfer.Import(c, batch);
                else ChartVoyage.ApplyToChart(c, batch, path == "reconnect");
                Check(c.Track.Count == 2 && c.Track.Last().MarkId == "mark-1", path + " lost a mark");
                ChartVoyage.ApplyToChart(c, VoyageTransfer.Read(sample + "\n" + mark), true);
                Check(c.Track.Count == 2, path + " duplicated a mark on replay");
            }
        }

        private static void LiveTailOverlap()
        {
            var c = new ChartData { FollowLive = true };
            var existing = Positions.Split('\n').Last();
            ChartVoyage.ApplyToChart(c, VoyageTransfer.Read(existing), false);
            ChartVoyage.ApplyToChart(c, VoyageTransfer.Read(Positions), false);
            Check(c.Track.Count == 3 && c.Track.Any(p => p.Lon == 1) && c.Track.Any(p => p.Lon == 1.1), "lost new positions before a matching tail");
            ChartVoyage.ApplyToChart(c, VoyageTransfer.Read(Positions), true);
            Check(c.Track.Count == 3, "reconnecting repeated the imported tail");
        }

        private static void ImportHistory()
        {
            var c = new ChartData();
            string Log(string game) => "{\"type\":\"session\",\"game\":\"" + game + "\"}\n" + Positions;
            VoyageTransfer.Import(c, VoyageTransfer.Read(Log("first")));
            VoyageTransfer.Import(c, VoyageTransfer.Read(Log("next")));
            Check(c.Track.Count == 6 && c.ExportableTrackPoints().Count == 3, "new game joined to old game");
            Check(c.Undo() && c.Recording.Str("game") == "first" && c.Track.Count == 3, "undo mixed recording details");
            c.FollowLive = true;
            ChartVoyage.ApplyToChart(c, VoyageTransfer.Read(Positions), false);
            Check(c.Track.Count == 3, "live poll repeated imported data");
            try { VoyageTransfer.Import(c, VoyageTransfer.Read(Log("next"))); throw new Exception("mixed live games"); }
            catch (FormatException) { }
            Check(c.Track.Count == 3, "rejected import changed track");
            var found = VoyageTransfer.Read(Positions);
            found.Visits.Add(new ChartVisit { Port = "Port", T = 55 });
            found.Fixes.Add(new ChartNavigatorFix { Id = "fix", FixLat = 2 });
            VoyageTransfer.Import(c, found);
            Check(c.Visits.Count == 1 && c.NavigatorFixes.Count == 1, "missing imported data");
            Check(c.Undo() && c.Visits.Count == 0 && c.NavigatorFixes.Count == 0, "undo left imported data");
        }

        private static void SearchParity()
        {
            var c = new ChartData { Zoom = 180, ViewLat = 20, ViewLon = 0.7 };
            ChartSearch Add(double lat, string label) => c.AddSearch(new ChartSearch { Lat = lat, Label = label,
                Bearing = 90, DistanceNm = 100, SpreadDeg = 33, TolerancePct = 30 });
            var a = Add(19.78, "Dead Cove");
            var b = Add(20.22, "dead COVE");
            Add(20, "Other");
            Add(20, "");
            c.Select(null, false);
            var groups = c.SearchLayout();
            Check(groups.Count == 2 && groups[a] == groups[b] && groups[a].Contains(groups[a].Centre), "shared centre");
            c.Zoom *= 2;
            Check(ReferenceEquals(groups, c.SearchLayout()), "zoom invalidated overlap");
            var map = SheetLayout.Map(c);
            var outer = ChartGeometry.Destination(b.At, 65, 100);
            c.ToSheet(map, outer.Lon, outer.Lat, out double x, out double y);
            Check(!c.Hits(map, x, y).Contains(b.Id), "hidden wing clickable");
            c.Layers["searchRedundantAreas"] = true;
            Check(c.Hits(map, x, y).Contains(b.Id), "revealed wing unclickable");
            Check(ChartData.FromJson(c.ToJson()).Layer("searchRedundantAreas"), "lost toggle");
            c.Layers["searchRedundantAreas"] = false;
            c.Select(b.Id, false);
            Check(c.Hits(map, x, y).Contains(b.Id), "selected wing unclickable");
            b.Lat = 25;
            Check(c.SearchLayout().Count == 0, "stale group");
            a.Label = b.Label = "";
            Check(c.SearchLayout().Count == 0, "empty labels grouped");
        }

        private static void ResolveParity()
        {
            var c = new ChartData();
            c.AddSearch(new ChartSearch { Label = "Cove", DistanceNm = 70 });
            var b = c.AddSearch(new ChartSearch { Label = "COVE", DistanceNm = 80, BoatIds = new[] { "dhow" } });
            c.Resolve(b, new GeoPoint(12, 13));
            Check(c.Searches.Count == 0 && c.Features.Single().BoatIds[0] == "dhow", "resolve");
            Check(c.Undo() && c.Searches.Count == 2 && !c.Features.Any() && c.Redo(), "resolution history");
            c.Undo();
            var area = c.AddFeature(new ChartFeature { Name = "Cove", RangeNm = 3, Notes = "keep" }, 1, 1);
            c.Resolve(area, new GeoPoint(3, 4));
            Check(!area.IsArea && area.Lon == 4 && area.Notes == "keep" && c.Searches.Count == 0, "rough area");
            Check(c.Undo() && c.Features.Single().IsArea && c.Searches.Count == 2, "rough undo");
        }

        private static void FixParity()
        {
            var c = new ChartData();
            var a = new ChartNavigatorFix { Id = "a", FixLat = 20, T = 1, Error = 0.2 };
            var b = new ChartNavigatorFix { Id = "b", FixLon = 3, T = 2, Error = 0.1 };
            c.NavigatorFixes.AddRange(new[] { a, b });
            c.Select(a.Id, false);
            c.Select(b.Id, true);
            Check(c.FixOverlap(out var lo, out var hi) && lo.Lat < 20 && hi.Lon > 3, "intersection");
            b.FixLat = 25;
            Check(!c.FixOverlap(out _, out _), "disjoint fixes");
            b.FixLat = null;
            ChartData.RecentFixLimit = 1;
            try { Check(!c.Shown(a) && c.Shown(b), "per tool limit"); }
            finally { ChartData.RecentFixLimit = 0; }
            c.PlotFixes(new GeoPoint(20, 3));
            c = ChartData.FromJson(SimpleJson.ParseObject(SimpleJson.Stringify(c.ToJson())));
            Check(c.Track.Single().Source == "plotted" && c.NavigatorFixes.All(f => f.Hidden), "fix plot identity");
            c.Select(c.Track.Single().Id, false);
            c.DeleteSelected();
            Check(!c.Track.Any() && c.NavigatorFixes.All(f => !f.Hidden), "fixes did not return");
            Check(c.Undo() && c.NavigatorFixes.All(f => f.Hidden), "delete undo");
        }

        private const string Positions = "{\"type\":\"position\",\"lat\":20,\"lon\":1,\"day\":2,\"hour\":5,\"windFrom\":90,\"utc\":50}\n" +
            "{\"type\":\"position\",\"lat\":20,\"lon\":1.1,\"day\":2,\"hour\":6}\n" +
            "{\"type\":\"position\",\"lat\":20,\"lon\":1.2,\"day\":2,\"hour\":7}";

        private static void TrackParity()
        {
            var c = new ChartData();
            VoyageTransfer.Import(c, VoyageTransfer.Read(Positions));
            foreach (var p in c.Track) c.Select(p.Id, true);
            c.SaveTrackRoute(1);
            Check(c.SavedRoutes.Single().Points.Count == 2 && c.Track.Count == 3, "simplification");
            Check(c.Undo() && !c.SavedRoutes.Any(), "route undo");
            var last = c.Track.Last();
            last.Name = "Finish";
            last.Locked = false;
            c.Select(last.Id, false);
            c.MoveSelected(10, 2);
            c = ChartData.FromJson(c.ToJson());
            Check(c.Track.Last().Name == "Finish" && !c.Track.Last().Locked, "track edits lost");
            ChartVoyage.ApplyToChart(c, VoyageTransfer.Read(Positions), true);
            Check(c.Track.Count == 3, "edited tail duplicated");
            Check(ChartData.WindSeason(24*24, 92, out _) == 1 &&
                ChartData.WindSeason(24*24, 365, out _) == 0, "season calendar");
        }

        private static void TransferParity()
        {
            var c = new ChartData();
            var input = "{\"type\":\"session\",\"game\":\"one\"}\n" + Positions + "\n{\"type\":\"session\",\"game\":\"two\"}\n" + Positions;
            Check(VoyageTransfer.Import(c, VoyageTransfer.Read(input)) == 3, "latest game");
            Check(VoyageTransfer.Import(c, VoyageTransfer.Read(input)) == 0 && c.Track.Count == 3, "duplicates");
            string export = VoyageTransfer.Export(c, "Sample", 1, 2, "test");
            var parsed = ChartVoyage.ParseVoyageFile(SimpleJson.ParseObject(export), "Sample");
            Check(parsed.Points.Count == 2 && parsed.Points[0].WindDeg == 270 && !export.Contains("utc"), "comparison round trip");
            var live = VoyageTransfer.Read("{\"type\":\"position\",\"lat\":20,\"lon\":2,\"day\":2,\"hour\":8}");
            ChartVoyage.ApplyToChart(c, live, false);
            Check(c.Undo() && c.Track.Count == 1 && c.Track[0].Lon == 2, "undo lost live append");
            Check(c.Redo() && c.Track.Count == 4, "redo duplicated live append");
            Check(VoyageTransfer.Read("Day: 1\n20 3 6 0\n21, 4").Points.Count == 2, "pasted positions");
        }

        private static void ItemGroupsAndHiding()
        {
            var chart = new ChartData();
            var a = chart.AddLocation(15, 36); a.Name = "Alpha";
            var b = chart.AddLocation(16, 36); b.Name = "Beta";
            chart.AddRoutePoint(17, 36, null);
            chart.SetMeasure(14, 35, 16, 36);
            var ui = new ChartUiState { CollapsedGroups = new HashSet<string> { "hidden", "route" } };
            string Rows(ChartData from) => string.Join("|", SheetLayout.ItemRows(from, ui).Select(r => r.Id == null ? r.Text + " (" + r.Count + ")" : "*" + r.Text));
            Check(Rows(chart) == "- Locations (2)|*Alpha|*Beta|+ Waypoints (1)|- Measure line (1)|*Measure line", "groups: " + Rows(chart));

            chart.Select(null, false);
            Check(SheetLayout.Build(chart, ui).Single(e => e.Text == "Hide from list").Action == null, "hide offered with nothing selected");
            chart.Select(a.Id, false);
            chart.Select(chart.Measure.Id, true);
            var hide = SheetLayout.Build(chart, ui).Single(e => e.Action == "items-hide");
            Check(hide.Text == "Hide from list" && hide.Rect.Y >= SheetLayout.ItemsList.Top, "hide button label or place");
            chart.ToggleUnlisted();
            const string hidden = "- Locations (1)|*Beta|+ Waypoints (1)|+ Hidden from list (2)";
            Check(Rows(chart) == hidden, "hidden: " + Rows(chart));
            Check(SheetLayout.Build(chart, ui).Single(e => e.Action == "items-hide").Text == "Show in list", "show label");
            Check(SheetLayout.Build(chart, ui).Any(e => e.Text == "+ Hidden from list"), "hidden heading does not fit");
            Check(chart.Item(a.Id) != null && chart.Hits(MapOf(chart), MapOf(chart).CenterX, MapOf(chart).CenterY) != null, "hidden item left the chart");
            Check(Rows(ChartData.FromJson(chart.ToJson())) == hidden, "hidden group was not saved");
            Check(chart.Undo() && !chart.Item(a.Id).Unlisted && !chart.Measure.Unlisted && chart.Redo() && chart.Item(a.Id).Unlisted, "undo or redo");

            // Shift selects a range of rows, Ctrl adds or removes one, and a plain click starts over.
            var picking = new ChartUiState();
            string Picked() => string.Join("|", chart.Selection.Select(id => SheetLayout.ItemName(chart, chart.Item(id))));
            chart.ToggleUnlisted();
            SheetLayout.SelectRow(chart, picking, a.Id, false, false);
            SheetLayout.SelectRow(chart, picking, chart.Measure.Id, true, false);
            Check(Picked() == "Alpha|Beta|Waypoint 1|Measure line", "range: " + Picked());
            SheetLayout.SelectRow(chart, picking, b.Id, true, false);
            Check(Picked() == "Alpha|Beta", "shorter range: " + Picked());
            SheetLayout.SelectRow(chart, picking, a.Id, false, true);
            Check(Picked() == "Beta", "Ctrl removes: " + Picked());
            SheetLayout.SelectRow(chart, picking, chart.Measure.Id, false, false);
            SheetLayout.SelectRow(chart, picking, a.Id, false, true);
            Check(Picked() == "Measure line|Alpha", "Ctrl adds: " + Picked());
            chart.ToggleUnlisted();

            // Searching looks inside folded groups.
            ui.ItemsSearch = "alph";
            Check(Rows(chart) == "- Hidden from list (1)|*Alpha", "search: " + Rows(chart));
            ui.ItemsSearch = "";
            chart.ToggleUnlisted();
            Check(Rows(chart).StartsWith("- Locations (2)") && !Rows(chart).Contains("Hidden"), "show in list");

            // A kept line is a new item, and a drawing is hidden only when all its strokes were.
            chart.Select(chart.Measure.Id, false);
            chart.ToggleUnlisted();
            Check(!chart.KeepMeasure().Unlisted, "kept line started hidden");
            var strokes = new[] { "s1", "s2" }.Select(id => new ChartArt { Id = id, Style = "fountain", Lon = 15, Lat = 36, Points = new double[] { 0, 0, 1, 1 } }).ToArray();
            chart.Art.AddRange(strokes);
            chart.Select("s1", false);
            chart.ToggleUnlisted();
            chart.Select("s2", true);
            chart.GroupDrawing(false);
            Check(!strokes[0].Unlisted && !strokes[1].Unlisted, "partly hidden drawing");
            chart.ToggleUnlisted();
            Check(strokes[0].Unlisted && strokes[1].Unlisted, "a drawing hides whole");
            chart.ToggleUnlisted();
            chart.Select("s2", false);
            SheetLayout.SelectRow(chart, picking, a.Id, true, false);
            Check(chart.IsSelected("s1") && chart.IsSelected("s2") && chart.IsSelected(b.Id) && chart.PrimaryId == a.Id, "range from a grouped drawing: " + Picked());

            // Every other kind keeps the flag too.
            var kinds = ChartData.FromJson(SimpleJson.ParseObject(@"{""savedRoutes"":[{""id"":""r"",""name"":""R"",""unlisted"":true,""points"":[{""id"":""p"",""lat"":1,""lon"":1}]}],
                ""navigatorFixes"":[{""id"":""f"",""lat"":1,""t"":5,""tool"":""quadrant"",""unlisted"":true}],
                ""track"":[{""id"":""t"",""lat"":1,""lon"":1,""event"":""mark"",""unlisted"":true}]}"));
            Check(Rows(ChartData.FromJson(kinds.ToJson())) == "+ Hidden from list (3)", "other kinds: " + Rows(kinds));
        }

        private static void ExchangeRoundTrip()
        {
            var chart = new ChartData { FollowLive=true, FollowStartOffset=123 };
            chart.Extra["gameRef"] = "local only";
            chart.Notes.Add(new ChartNote { Id="note", Text="private note" });
            for (int i=0;i<3;i++)
                chart.Art.Add(new ChartArt { Id="s"+i, Style="fountain", Lon=30+i, Lat=40,
                    Points=new double[] { 0,0,1,2 }, Pressures=new double[] { .5,1 } });
            chart.Select("s0",false); chart.Select("s1",true);
            chart.GroupDrawing(false);
            chart.Select("s1",false);
            Check(chart.SelectedStrokes().Count==2 && SheetLayout.ItemRows(chart,new ChartUiState {ItemsFilter="drawings"}).Count(r=>r.Id!=null)==2,"group selection/list");
            chart.GroupDrawing(true);
            Check(chart.Undo() && chart.SelectedStrokes().Count==2,"undo split lost parts");
            chart.MoveSelected(99999,0);
            Check(chart.Art[1].Lon-chart.Art[0].Lon==1,"group distorted at edge");
            chart.Select("note",true);
            byte[] image=Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");
            var png=ExchangePng.Embed(image,chart.DrawingOnly().Portable(true,"Compass"));
            var file=ExchangePng.Decode(png);
            Check(file.Obj("data").Count==1 && !SimpleJson.Stringify(file).Contains("private note"),"drawing leaked chart data");
            var imported=ChartData.ReadPortable(file,true);
            Check(imported.Art.Count==2 && imported.Art[0].Pressures.Count==2 && Math.Abs(imported.Art[0].Lon)<2,"stroke data or origin");
            var target=new ChartData();
            target.PlaceDrawing(imported,"Compass",12,10,2);
            Check(target.Art[0].Id!="s0" && target.Art[0].GroupId==target.Art[1].GroupId && target.Art[0].Points[2]==2,"placement");
            Check(target.Undo() && target.Art.Count==0 && target.Redo(),"placement undo");
            png[png.Length-17]^=1;
            try { ExchangePng.Decode(png); Check(false,"bad CRC accepted"); } catch (System.IO.InvalidDataException) {}
            var whole=ExchangePng.Decode(ExchangePng.Embed(image,chart.Portable(false,"Map")));
            var copy=ChartData.ReadPortable(whole,false);
            Check(copy.Notes.Count==1 && copy.Art.Count==3 && !copy.FollowLive && copy.FollowStartOffset==0 && !copy.Extra.ContainsKey("gameRef"),"chart portability");
            target.FollowLive=true; target.FollowStartOffset=12; target.ViewLat=22; target.Layers["notes"]=false;
            target.ImportChart(copy);
            Check(target.Art.Count==3 && !target.FollowLive && target.Layer("notes"),"replace");
            Check(target.Undo() && target.Art.Count==2 && target.FollowLive && target.FollowStartOffset==12 && target.ViewLat==22 && !target.Layer("notes"),"replacement undo");
            Check(target.Redo() && target.Art.Count==3 && !target.FollowLive,"replacement redo");
            var point = new Dictionary<string,object> { ["id"]="same", ["lat"]=1, ["lon"]=2 };
            whole.Obj("data")["route"] = new List<object> { point,point };
            try { ChartData.ReadPortable(whole,false); Check(false,"duplicate waypoint accepted"); }
            catch (System.IO.InvalidDataException) {}
        }

        private static void ArtRoundTrip()
        {
            var chart = ChartData.FromJson(SimpleJson.ParseObject(@"{""strokes"":[{""id"":""s"",""lon"":15,""lat"":36,""points"":[0,0,2,1],""width"":4,""color"":""#2199af"",""opacity"":70,""baseZoom"":30}],""imageAssets"":[{""id"":""a"",""png"":""iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=""}],""artwork"":[{""id"":""p"",""lon"":10,""lat"":30,""assetId"":""a"",""name"":""Flag"",""style"":""ink"",""color"":""#112233"",""opacity"":60,""width"":120,""rotation"":45,""baseZoom"":30,""fixed"":true,""locked"":true}]}"));
            var map = MapOf(chart);
            Check(chart.Hits(map, map.CenterX + 30, map.CenterY + 15).Contains("s"), "missed the stroke between samples");
            chart.Select("s", false);
            chart.Record();
            chart.MoveSelected(30, 0);
            Check(chart.Item("s").Lon == 16 && chart.Undo() && chart.Item("s").Lon == 15, "stroke move undo");
            chart.Select("p", false);
            chart.DeleteSelected();
            Check(chart.Item("p") != null, "locked image was deleted");
            chart.SetLocked(false);
            chart.DeleteSelected();
            Check(chart.ToJson().Arr("imageAssets").Count == 0 && chart.Undo(), "orphaned artwork");
            var sample = (ChartArt)chart.Item("s");
            var ui = new ChartUiState { ItemsFilter = "drawings", OpenMenu = "View" };
            Check(SheetLayout.ItemRows(chart, ui).Single(r => r.Id != null).Id == "s", "drawings filter");
            ui.ItemsFilter = "artwork";
            Check(SheetLayout.ItemRows(chart, ui).Single(r => r.Id != null).Id == "p", "artwork filter");
            foreach (string layer in new[] { "artwork", "drawings", "chartBorder" })
            {
                var toggle = SheetLayout.Build(chart, ui).Single(e => e.Action == "layer:" + layer);
                Check(toggle.On && SheetLayout.Hit(SheetLayout.Build(chart, ui), toggle.Rect.CenterX, toggle.Rect.CenterY)?.Action == toggle.Action, "View toggle unavailable");
            }
            // The chart's square border starts shown and is kept with the chart when turned off.
            chart.Layers["chartBorder"] = false;
            Check(!ChartData.FromJson(chart.ToJson()).Layer("chartBorder"), "Chart border off was not kept with the chart");
            chart.Layers["chartBorder"] = true;
            Check(ui.Pen.Color == "#337bc7", "default ink should be readable on light and dark charts");
            Check(ui.Pen.Style == "fountain", "new drawing should use fountain pen");
            var picker = new ChartUiState { Tool = "draw" };
            foreach (var brush in Brush.All)
            {
                picker.BrushGroup = brush.Group;
                bool available = false;
                for (int scroll = 0; scroll < 800 && !available; scroll += 52)
                {
                    picker.InspectorScroll = scroll;
                    var rows = SheetLayout.Build(chart, picker);
                    var row = rows.FirstOrDefault(e => e.Action == "brush:" + brush.Id);
                    available = row != null && row.SampleBrush == brush &&
                        SheetLayout.Hit(rows, row.Rect.CenterX, row.Rect.CenterY)?.Action == row.Action &&
                        rows.Any(e => e.Action == "favourite:" + brush.Id);
                }
                Check(available, "unreachable brush " + brush.Id);
            }
            picker.Favourites.Add("charcoal");
            picker.BrushGroup = "Favourites";
            picker.InspectorScroll = 10000;
            Check(SheetLayout.Build(chart, picker).Single(e => e.Action == "favourite:charcoal").On, "missing favourite");
            picker.Eraser = true;
            Check(SheetLayout.Build(chart, picker).Any(e => e.Action == "field:art-reach"), "no eraser adjustment");
            var line = new ChartArt { Width = 2, BaseZoom = 100, Points = new double[] { 0, 0, 1, 0 } };
            Check(!line.Hit(.5, .2, 100, 5) && line.Hit(.5, .2, 100, 20), "eraser reach ignored");
            var controls = SheetLayout.Build(chart, new ChartUiState { Tool = "draw", InspectorScroll = 60 });
            Check(controls.Single(e => e.Sample != null && e.SampleBrush == null).Rect.Top < controls.Single(e => e.Action == "opacity").Rect.Y, "brush above opacity");
            foreach (var style in "fine fountain calligraphy dry-ink mechanical sketch graphite charcoal round flat bristle highlighter stipple sponge splatter rake".Split(' '))
            {
                sample.Style = style;
                var restored = ChartData.FromJson(SimpleJson.ParseObject(SimpleJson.Stringify(chart.ToJson())));
                Check(((ChartArt)restored.Item("s")).Style == style, "lost brush " + style);
            }
            sample.Style = "highlighter";
            sample.Points = new double[] { 0, 0 };
            var dot = (ChartArt)ChartData.FromJson(SimpleJson.ParseObject(SimpleJson.Stringify(chart.ToJson()))).Item("s");
            Check(dot != null && dot.Style == "highlighter" && dot.Hit(dot.Lon, dot.Lat, 50), "click mark lost");
            sample.Style = "graphite";
            sample.Points = new double[] { 0, 0, 0.1, 0.2 };
            string text = SimpleJson.Stringify(chart.ToJson());
            Check(text.Contains("[0,0,0.1,0.2]"), "simple pen offsets expanded in the save");
            var saved = SimpleJson.ParseObject(text);
            var again = ChartData.FromJson(saved);
            var stroke = (ChartArt)again.Item("s");
            Check(stroke.Style == "graphite", "lost graphite on reload");
            Check(stroke.Points.Count == 4 && stroke.Color == "#2199af" && stroke.Opacity == 70, "saved stroke geometry or colour lost");
            var art = (ChartArt)again.Item("p");
            Check(art.Hit(art.Lon, art.Lat, 50) && art.Span(30) == art.Span(100), "fixed image scaled");
            art.Transform(120 * ChartData.SheetPerScreen, 0, 30, true);
            Check(art.Rotation == 90 && art.Handle(art.Span(30)/2 + ChartArt.Knob, 0, 30) == 2, "rotation handle missed");
            double corner = art.Span(30)/2;
            Check(art.Handle(corner, corner, 30) == 1, "corner handle missed");
            art.Transform(corner*2, corner*2, 30, false);
            Check(art.Width == 240, "resize did not preserve aspect scale");
            again.Place((ChartArt)art.Clone());
            Check(again.ToJson().Arr("imageAssets").Count == 1, "duplicate embedded PNG");
            var bytes = Convert.FromBase64String(art.Asset.Png);
            Check(ArtAsset.CanImport(bytes), "small image rejected");
            bytes[17] = 1;
            Check(!ArtAsset.CanImport(bytes) && ArtAsset.Read("bad", Convert.ToBase64String(bytes)) == null, "oversized image accepted");
            var image = saved.Arr("artwork")[0] as Dictionary<string, object>;
            Check(image.Str("style") == "ink" && image.Bool("fixed") == true && image.Bool("locked") != true && saved.Arr("imageAssets").Count == 1, "image lost");
        }

        private static void UndoRedo()
        {
            var chart = new ChartData();
            var first = chart.AddLocation(10, 30);
            chart.Record();
            first.Name = "Renamed";
            chart.AddLocation(11, 31);
            Check(chart.Undo() && chart.Features.Count == 1, "undo did not remove the second location");
            Check(chart.Undo() && chart.Features[0].Name == "New location", "undo did not restore the name");
            Check(chart.Redo() && chart.Features[0].Name == "Renamed", "redo did not reapply the name");
            chart.AddLocation(12, 32);
            Check(!chart.CanRedo, "a new change left a stale redo");
            while (chart.Undo()) { }
            Check(chart.Features.Count == 0 && chart.Selection.Count == 0, "undoing everything left items or a stale selection");
        }

        private static void UndoHistoryLimit()
        {
            var chart = new ChartData();
            for (int i = 0; i < 11; i++) chart.AddLocation(i, 30);
            for (int i = 0; i < 10; i++) Check(chart.Undo(), "lost a recent edit");
            Check(!chart.CanUndo && !chart.Undo() && chart.Features.Count == 1, "the oldest edit should remain on the chart");
            for (int i = 0; i < 10; i++) Check(chart.Redo(), "lost a redo step");
            Check(!chart.CanRedo && chart.Features.Count == 11, "redo did not restore the chart");
        }

        private static void ShiftSelection()
        {
            var chart = new ChartData();
            var a = chart.AddLocation(10, 30);
            var b = chart.AddLocation(11, 31);
            chart.Select(a.Id, false);
            chart.Select(b.Id, true);
            Check(chart.Selection.Count == 2 && chart.Primary == b, "shift-click did not add");
            chart.Select(b.Id, true);
            Check(chart.Selection.Count == 1 && chart.Primary == a, "shift-click did not take away");
            chart.Select(b.Id, false);
            Check(chart.Selection.Count == 1 && chart.Primary == b, "plain click did not replace the selection");
        }

        private static void LockedStayPut()
        {
            var chart = new ChartData();
            var a = chart.AddLocation(10, 30);
            var b = chart.AddLocation(11, 31);
            chart.Select(a.Id, false);
            chart.SetLocked(true);
            chart.Select(b.Id, true);
            chart.MoveSelected(100, 0);
            Check(a.Lon == 10 && b.Lon > 11, "a locked location moved, or an unlocked one did not");
            chart.DeleteSelected();
            Check(chart.Find(a.Id) != null && chart.Find(b.Id) == null, "Delete took a locked location, or left an unlocked one");
        }

        private static void MarqueeSelects()
        {
            var chart = new ChartData();
            var inside = AddAt(chart, 600, 600);
            AddAt(chart, 900, 900);
            var found = chart.FeaturesIn(MapOf(chart), 650, 650, 550, 550);
            Check(found.Count == 1 && found[0] == inside, "selection box picked the wrong locations");
        }

        private static IEnumerable<ChartUiState> UiStates()
        {
            foreach (var menu in new[] { null, "Edit", "View", "Map" })
                yield return new ChartUiState { OpenMenu = menu, MapMenu = true };
            yield return new ChartUiState { LibraryOpen = true, LibrarySecrets = true };
            foreach (var tool in SheetLayout.Tools) yield return new ChartUiState { Tool = tool };
        }

        private static void LayoutFits()
        {
            foreach (bool left in new[] { true, false })
                foreach (bool right in new[] { true, false })
                {
                    var chart = new ChartData { LeftOpen = left, RightOpen = right };
                    var feature = chart.AddLocation(15, 36);
                    feature.IslandId = IslandCatalog.All[0].Id;
                    var map = MapOf(chart);
                    if (left) Check(SheetLayout.Left.Right < map.X, "map runs under the tools panel");
                    chart.SetMeasure(14, 35, 16, 37);
                    if (right) Check(map.Right < SheetLayout.Right.X, "map runs under the items panel");
                    Check(map.Top < SheetLayout.Bar.Y, "map runs under the menu bar");
                    var encounter = chart.AddFeature(new ChartFeature { Name = "Whales", Icon = "whales" }, 15.5, 36);
                    var area = chart.AddFeature(new ChartFeature { Name = "Rough area", RangeNm = 10 }, 15.2, 36.2);
                    chart.AddRoutePoint(15, 36, null);
                    chart.AddRoutePoint(16, 36.5, null);
                    var saved = chart.SaveRoute("2026-12-09T00:00:00.000Z");
                    var waypoint = chart.AddRoutePoint(17, 36, null);
                    var search = chart.AddSearch(new ChartSearch { Lat = 36, Lon = 15, Bearing = 45, DistanceNm = 120, SpreadDeg = 11.25, TolerancePct = 10 });
                    var wind = chart.AddWind(15, 36, 90);
                    var note = chart.AddNote(15.5, 35.5);
                    var dr = chart.AddDr(new ChartDr { Lat = 36.2, Lon = 15.4, Course = 45, SpeedKn = 6, Hours = 3, Percent = 10, T = 300 });
                    var ids = new[] { feature.Id, chart.Measure.Id, encounter.Id, area.Id, saved.Id, saved.Points[0].Id, waypoint.Id, search.Id, wind.Id, note.Id, dr.Id };
                    foreach (var primary in ids)
                    foreach (var ui in UiStates())
                    {
                        chart.Select(primary, false);
                        foreach (var e in SheetLayout.Build(chart, ui))
                        {
                            string name = "'" + (e.Text ?? e.Action) + "'";
                            Check(e.Rect.X >= 0 && e.Rect.Y >= 0 && e.Rect.Right <= SheetLayout.Width && e.Rect.Top <= SheetLayout.Height, name + " is off the sheet");
                            if (!e.Overlay && e.Kind != SheetElement.Kinds.Fill && !SheetLayout.Bar.Contains(e.Rect.CenterX, e.Rect.CenterY))
                                Check(!map.Contains(e.Rect.CenterX, e.Rect.CenterY), name + " sits on the map");
                            if (!e.Overlay && right && e.Rect.X >= SheetLayout.Right.X)
                                Check(e.Rect.Y >= SheetLayout.Right.Y - 1, name + " spills out of the items panel");
                            if (!e.Overlay && left && e.Rect.Right <= SheetLayout.Left.Right + 1 && e.Rect.Y < SheetLayout.Bar.Y)
                                Check(e.Rect.Y >= SheetLayout.Left.Y - 1, name + " spills out of the tools panel");
                        }
                    }
                }
        }

        private static void LibraryFilters()
        {
            var ui = new ChartUiState();
            var all = SheetLayout.LibraryIslands(ui);
            Check(all.Count > 20 && all.All(i => !i.Secret), "secret islands shown by default, or the library is empty");
            ui.LibrarySecrets = true;
            Check(SheetLayout.LibraryIslands(ui).Count > all.Count, "Show secret islands did not add any");
            ui.LibrarySearch = "eastw";
            var found = SheetLayout.LibraryIslands(ui);
            Check(found.Count >= 1 && found.All(i => i.Name.IndexOf("eastw", StringComparison.OrdinalIgnoreCase) >= 0 || i.Group.IndexOf("eastw", StringComparison.OrdinalIgnoreCase) >= 0), "search did not filter");
        }

        private static void MenuMarginBlocks()
        {
            var chart = new ChartData();
            chart.AddLocation(15, 36);
            var elements = SheetLayout.Build(chart, new ChartUiState { OpenMenu = "View", LibraryOpen = true });
            var box = elements.First(e => e.Overlay && e.Kind == SheetElement.Kinds.Fill && elements.IndexOf(e) > elements.FindLastIndex(x => x.Action != null && x.Action.StartsWith("island")));
            for (float x = box.Rect.X + 1; x < box.Rect.Right; x += 2)
                foreach (float y in new[] { box.Rect.Y + 2, box.Rect.Top - 2 })
                {
                    var hit = SheetLayout.Hit(elements, x, y);
                    Check(hit == null || hit.Overlay && elements.IndexOf(hit) > elements.IndexOf(box), "a click on the menu reached '" + (hit?.Action) + "' beneath it");
                }
        }

        private static void NamedIslandShows()
        {
            var chart = new ChartData();
            var feature = chart.AddLocation(15, 36);
            feature.Name = "  eastwind ";
            var island = IslandCatalog.Shown(feature);
            Check(island != null && island.Name == "Eastwind", "naming a location Eastwind did not show Eastwind");
            var library = SheetLayout.Build(chart, new ChartUiState { LibraryOpen = true });
            Check(library.Single(e => e.Text == "Use no outline").Action == "island:", "Use no outline was greyed out for a named island");
            feature.IslandId = IslandCatalog.All.First(i => i.Name != "Eastwind").Id;
            Check(IslandCatalog.Shown(feature).Id == feature.IslandId, "a chosen island lost to the name");
            feature.IslandId = null;
            feature.ShowIsland = false;
            Check(IslandCatalog.Shown(feature) == null, "Use no outline still showed the named island");

            // A search area named after an island shows it too, as on desktop; a chosen island still wins.
            var search = chart.AddSearch(new ChartSearch { Lat = 36, Lon = 15, Bearing = 45, DistanceNm = 120, Label = " eastwind" });
            Check(chart.SearchIsland(search, out double _)?.Name == "Eastwind", "naming a search area Eastwind did not show Eastwind");
            search.ShowIsland = false;
            Check(chart.SearchIsland(search, out double _) == null, "Use no outline still showed the search area's named island");
        }

        private static void IslandClickPicksLocation()
        {
            var chart = new ChartData { Zoom = 3000 };
            var feature = chart.AddLocation(chart.ViewLon, chart.ViewLat);
            feature.IslandId = "aestrin/eastwind";
            var island = IslandCatalog.Find(feature.IslandId);
            var map = MapOf(chart);
            // A point on the island's land, well away from the location's mark.
            var ring = island.Shapes[0].Rings[0];
            double best = 0, px = 0, py = 0;
            for (double dx = -IslandCatalog.Size(island); dx <= IslandCatalog.Size(island); dx += 0.002)
                for (double dy = -IslandCatalog.Size(island); dy <= IslandCatalog.Size(island); dy += 0.002)
                    if (IslandCatalog.Contains(island, dx, dy) && Math.Sqrt(dx * dx + dy * dy) > best) { best = Math.Sqrt(dx * dx + dy * dy); px = dx; py = dy; }
            Check(best * chart.Zoom > ChartData.Reach * 2, "island too small to test at this zoom");
            chart.ToSheet(map, feature.Lon + px, feature.Lat + py, out double x, out double y);
            Check(chart.Hits(map, x, y).FirstOrDefault() == feature.Id, "clicking the island missed its location");
            feature.ShowIsland = false;
            Check(chart.Hits(map, x, y).Count == 0, "a hidden outline was clickable");
        }

        private static void StackedHitsInOrder()
        {
            var chart = new ChartData();
            var far = AddAt(chart, 700, 400);
            var near = AddAt(chart, 708, 400);
            chart.SetMeasure(chart.ViewLon, chart.ViewLat, chart.ViewLon, chart.ViewLat);
            var hits = chart.Hits(MapOf(chart), 710, 400);
            Check(hits.Count == 2 && hits[0] == near.Id && hits[1] == far.Id, "stacked locations not found nearest first");
            var map = MapOf(chart);
            chart.ToWorld(map, 300, 700, out double lon, out double lat);
            chart.ToWorld(map, 500, 700, out double endLon, out double endLat);
            var line = chart.SetMeasure(lon, lat, endLon, endLat);
            Check(chart.Hits(map, 400, 706).FirstOrDefault() == line.Id, "the measure line was not picked beside it");
            Check(chart.Hits(map, 400, 716).Count == 0, "the measure line was picked well away from it");
        }

        private static void MeasureLineLifecycle()
        {
            var store = LoadedStore();
            var chart = store.GetOrCreate(5);
            var first = chart.SetMeasure(10, 30, 11, 31);
            var second = chart.SetMeasure(12, 32, 13, 33);
            Check(chart.Measure == second && chart.PrimaryMeasure == second, "a new measurement did not replace and select");
            chart.MeasureSpeedKn = 4.5;
            var modData = new Dictionary<string, string>();
            store.WriteTo(modData);
            var copy = LoadedStore(modData[ChartStore.Key]).Get(5);
            Check(copy.Measure != null && copy.Measure.Id == second.Id && copy.Measure.EndLat == 33 && copy.MeasureSpeedKn == 4.5, "measure line lost on reload");
            Check(chart.Undo() && chart.Measure.Id == first.Id, "undo did not bring back the earlier line");
            chart.Redo();
            chart.Select(second.Id, false);
            chart.MoveSelected(chart.Zoom, 0);
            Check(Math.Abs(chart.Measure.Lon - 13) < 1e-9 && Math.Abs(chart.Measure.EndLon - 14) < 1e-9, "dragging moved only one end");
            chart.DeleteSelected();
            Check(chart.Measure == null && chart.Selection.Count == 0, "Delete left the measure line");

            // Keeping a measure line turns it into a red line the next measurement leaves alone; its colour can change
            // and it saves as desktop's segments.
            chart.SetMeasure(20, 30, 21, 31);
            var kept = chart.KeepMeasure();
            chart.SetMeasure(22, 32, 23, 33);
            Check(chart.Measure != null && chart.Lines.Single() == kept && kept.Color == "red" && chart.PrimaryMeasure != kept, "keeping the measure line did not make a kept line");
            chart.Layers["blueLines"] = false;
            kept.Color = "blue";
            Check(!chart.Shown(kept), "a blue line showed with Blue lines off");
            store.WriteTo(modData);
            Check(modData[ChartStore.Key].Contains("\"segments\":[{") && modData[ChartStore.Key].Contains("\"color\":\"blue\""), "kept line not saved as a segment");
            var line = LoadedStore(modData[ChartStore.Key]).Get(5).Lines.Single();
            Check(line.Id == kept.Id && line.Color == "blue" && line.EndLon == 21, "kept line lost on reload");
            Check(chart.Undo() && chart.Lines.Count == 1 && chart.Undo() && chart.Lines.Count == 0 && chart.Measure != null, "undo did not take back keeping the line");
        }

        private static void MeasureFormatting()
        {
            var line = new ChartMeasure { Lon = 0, Lat = 0, EndLon = 1, EndLat = 1 };
            Check(SheetLayout.FormatNm(SheetLayout.MeasureNm(line)) == "198" && SheetLayout.FormatNm(15.6) == "16", "distance " + SheetLayout.FormatNm(SheetLayout.MeasureNm(line)));
            Check(SheetLayout.FormatBearing(SheetLayout.MeasureBearing(line)) == "045° NE", "bearing " + SheetLayout.FormatBearing(SheetLayout.MeasureBearing(line)));
            Check(SheetLayout.FormatDuration(2.05) == "2h 03m" && SheetLayout.FormatDuration(30) == "1d 6h" && SheetLayout.FormatDuration(0.5) == "30m", "durations");
            // Route legs read their heading as Measure does, compass point included.
            Check(SheetLayout.RouteLegLabel(198, 45) == "198 nm\n045° NE", "route leg " + SheetLayout.RouteLegLabel(198, 45));
            bool hidden = SheetLayout.HideDistances;
            try { SheetLayout.HideDistances = true; Check(SheetLayout.RouteLegLabel(198, 45) == "045° NE", "route leg without distance"); }
            finally { SheetLayout.HideDistances = hidden; }
        }

        private static void BoatsAtPlaces()
        {
            var store = LoadedStore();
            var chart = store.GetOrCreate(9);
            var feature = AddAt(chart, 700, 600);
            feature.BoatIds = new[] { "vanilla/dhow", "hms-leopard/leopard" };
            var modData = new Dictionary<string, string>();
            store.WriteTo(modData);
            string saved = modData[ChartStore.Key].Replace("\"vanilla/dhow\"", "\"vanilla/dhow\", \"no-such/boat\"");
            var copy = LoadedStore(saved).Get(9).Find(feature.Id);
            Check(copy.BoatIds.SequenceEqual(new[] { "vanilla/dhow", "no-such/boat", "hms-leopard/leopard" }), "boats lost, including one only desktop knows: " + string.Join(",", copy.BoatIds));
            var map = MapOf(chart);
            var row = BoatCatalog.Row(feature.BoatIds, 700, 600, 0, chart.Zoom);
            var additions = BoatCatalog.Row(new[] { "lowland-craft/heerenjacht", "coastal-craft/lemsteraak", "harun/harun-al-rashid", "the-starling/starling", "swan/cutter", "swan/ships-cutter", "swan/cygnet" }, 700, 600, 0, chart.Zoom);
            Check(additions.Select(pair => pair.Key.Name).SequenceEqual(new[] { "Heerenjacht", "Lemsteraak", "Harun al-Rashid", "The Starling", "Swan Cutter", "Ship's Cutter", "Cygnet" }), "mod boat markers missing or out of order");
            Check(BoatCatalog.Find("coastal-craft/lemsteraak").Provider == "Lowland Craft" && BoatCatalog.Find("lowland-craft/heerenjacht").Provider == "Lowland Craft", "Lowland Craft provider mismatch");
            Check(BoatCatalog.FindByGameName("BOAT medi medium (50)") == "vanilla/brig", "scene name match failed for brig");
            Check(BoatCatalog.FindByGameName("yacht") == "lowland-craft/heerenjacht", "scene name match failed for Heerenjacht");
            Check(BoatCatalog.FindByGameName("BOAT cutterboat (320)") == "swan/ships-cutter", "scene name match failed for Ship's Cutter");
            Check(BoatCatalog.FindByGameName("CYGNET") == "swan/cygnet", "scene name match failed for Cygnet");
            Check(BoatCatalog.FindByGameName("BOAT CUTTER (212)(Clone)") == null, "Leopard companion cutter should be excluded");
            Check(BoatCatalog.FindByGameName("Swan jolly boat") == null, "Swan jolly boat should be excluded");
            // Voyage Recorder port/landfall boats populate new discoveries and leave existing/manual entries untouched.
            var boatChart = new ChartData();
            string portLine = "{\"type\":\"port\",\"day\":1,\"hour\":9,\"port\":\"Gold Rock City\",\"island\":1,\"lat\":30,\"lon\":-2,\"boats\":[\"dhow small\",\"medi medium\",\"BOAT CUTTER (212)(Clone)\",\"dhow small\"]}";
            string landfallLine = "{\"type\":\"landfall\",\"day\":2,\"hour\":10,\"source\":\"native\",\"islandId\":\"23\",\"name\":\"Oracle Island\",\"lat\":38,\"lon\":10,\"islandLat\":38,\"islandLon\":10,\"boats\":[\"yacht\"]}";
            ChartVoyage.ApplyToChart(boatChart, ChartVoyage.ReadVoyageRecorder(portLine + "\n" + landfallLine + "\n", new VoyageCarry { Vanilla = true }), true);
            var grc = boatChart.Features.FirstOrDefault(f => f.Name == "Gold Rock City");
            Check(grc != null && grc.BoatIds.SequenceEqual(new[] { "vanilla/dhow", "vanilla/brig" }), "port discovery boats mismatch");
            var oracle = boatChart.Features.FirstOrDefault(f => f.Name == "Oracle");
            Check(oracle != null && oracle.BoatIds.SequenceEqual(new[] { "lowland-craft/heerenjacht" }), "landfall discovery boats mismatch");
            grc.BoatIds = new[] { "swan/swan" };
            string repeatPort = "{\"type\":\"port\",\"day\":3,\"hour\":12,\"port\":\"Gold Rock City\",\"island\":1,\"lat\":30,\"lon\":-2,\"boats\":[\"dhow small\",\"medi medium\"]}";
            ChartVoyage.ApplyToChart(boatChart, ChartVoyage.ReadVoyageRecorder(repeatPort + "\n", new VoyageCarry { Vanilla = true }), false);
            Check(grc.BoatIds.SequenceEqual(new[] { "swan/swan" }), "existing manual boats were overwritten or duplicated");
            // Ship Shuffle boat map resolves moored/held assignments, skips purchased Shuffle moves, and falls back to home islands.
            string shuffle = "1|seed|42\nmoored|10|BOAT%20dhow%20small%20(10)|9|port%20E%209%20(Dragon%20cliffs)|1|a|b|0|0|0|0\nheld|50|BOAT%20medi%20medium%20(50)|23|island%2023%20M%20oracle|0|0|0\nmoored|20|BOAT%20dhow%20medium%20(20)|15|port%20M%2015%20Fort|1|c|d|0|0|0|0";
            var built = ChartMap.BuildBoatMap(shuffle, new[]
            {
                (10, "BOAT dhow small (10)", false, 1),
                (20, "BOAT dhow medium (20)", true, 3),
                (50, "BOAT medi medium (50)", false, 15),
                (80, "BOAT junk medium (80)", false, 9),
                (212, "BOAT CUTTER (212)(Clone)", false, 15)
            }, portIdx => portIdx == 9 ? 9 : portIdx == 15 ? 15 : -1);
            Check(built.ContainsKey(9) && built[9].SequenceEqual(new[] { "vanilla/dhow", "vanilla/junk" }), "Ship Shuffle moored + staying boats mismatch at island 9");
            Check(built.ContainsKey(23) && built[23].SequenceEqual(new[] { "vanilla/brig" }), "Ship Shuffle portless island hold mismatch at island 23");
            Check(built.ContainsKey(3) && built[3].SequenceEqual(new[] { "vanilla/sanbuq" }), "purchased boat should follow live home island instead of old Shuffle assignment");
            Check(!built.ContainsKey(15), "island 15 should have neither relocated brig nor excluded companion cutter nor purchased sanbuq");
            // Disabling purchased boats after ownership resolution removes their markers without leaking old Shuffle entries.
            var withoutPurchased = ChartMap.BuildBoatMap(shuffle, new[]
            {
                (10, "BOAT dhow small (10)", false, 1),
                (20, "BOAT dhow medium (20)", true, 3),
                (50, "BOAT medi medium (50)", false, 15),
                (80, "BOAT junk medium (80)", false, 9),
                (212, "BOAT CUTTER (212)(Clone)", false, 15)
            }, portIdx => portIdx == 9 ? 9 : portIdx == 15 ? 15 : -1, includePurchased: false);
            Check(!withoutPurchased.ContainsKey(3), "purchased boat hidden when includePurchased is false");
            Check(!withoutPurchased.ContainsKey(15), "obsolete Shuffle assignment for purchased boat must not leak when includePurchased is false");
            Check(withoutPurchased.ContainsKey(9) && withoutPurchased[9].SequenceEqual(new[] { "vanilla/dhow", "vanilla/junk" }), "unpurchased boats remain visible");
            // Re-enabling after moving a purchased boat moves its marker to its new island.
            var movedPurchased = ChartMap.BuildBoatMap(shuffle, new[]
            {
                (10, "BOAT dhow small (10)", false, 1),
                (20, "BOAT dhow medium (20)", true, 23),
                (50, "BOAT medi medium (50)", false, 15)
            }, portIdx => portIdx == 9 ? 9 : portIdx == 15 ? 15 : -1, includePurchased: true);
            Check(movedPurchased.ContainsKey(23) && movedPurchased[23].SequenceEqual(new[] { "vanilla/brig", "vanilla/sanbuq" }) && !movedPurchased.ContainsKey(15) && !movedPurchased.ContainsKey(3),
                "relocated purchased boat shows at its new island");
            // ResolveBoatIsland follows the live boat location table.
            Check(ChartMap.ResolveBoatIsland(purchased: true, mooredIsland: 23, authoredIsland: 15, nearbyIsland: 9) == 23, "purchased moored uses live connected dock");
            Check(ChartMap.ResolveBoatIsland(purchased: true, mooredIsland: -1, authoredIsland: 15, nearbyIsland: 9) == 9, "purchased offshore uses nearby island");
            Check(ChartMap.ResolveBoatIsland(purchased: true, mooredIsland: -1, authoredIsland: 15, nearbyIsland: -1) == -1, "purchased underway offshore has no marker");
            Check(ChartMap.ResolveBoatIsland(purchased: false, mooredIsland: -1, authoredIsland: 15, nearbyIsland: 9) == 15, "unpurchased vanilla uses authored berth");
            // Manual boat marker remains untouched when live boats change.
            Check(grc.BoatIds.SequenceEqual(new[] { "swan/swan" }), "manual boat marker stays intact across live boat map checks");
            var leopard = row[1].Value;
            Check(leopard.X > 700 && row[0].Value.Right < leopard.X, "boats not in a row to the right");
            Check(chart.Hits(map, leopard.CenterX, leopard.CenterY).FirstOrDefault() == feature.Id, "clicking a boat missed its place");
            chart.Layers["boats"] = false;
            Check(leopard.CenterX - 700 > ChartData.Reach && chart.Hits(map, leopard.CenterX, leopard.CenterY).Count == 0, "a hidden boat was clickable");
        }

        private static void LabelsGiveWay()
        {
            SheetLayout.Label At(string id, float x, float y, bool selected = false) =>
                new SheetLayout.Label { Id = id, Text = id, Selected = selected, Box = new SheetRect(x, y, 200, 40) };
            var shown = SheetLayout.VisibleLabels(new List<SheetLayout.Label> { At("a", 0, 0), At("b", 50, 10), At("c", 0, 38), At("d", 400, 0), At("e", 20, 5, true), At("f", 30, 8, true) });
            Check(shown.SetEquals(new[] { "e", "c", "d" }), "kept " + string.Join(",", shown));

            // A route leg's distance drawn first still gives way to a place name over it, so names stay readable.
            var leg = At("leg", 0, 0);
            var name = At("name", 10, 5);
            name.Name = true;
            Check(SheetLayout.VisibleLabels(new List<SheetLayout.Label> { leg, name }).SetEquals(new[] { "name" }), "a leg label hid a place name");

            // Among the map's island names, a capital drawn later still wins over an archipelago island under it.
            var islet = At("islet", 0, 0); islet.Faint = true; islet.Rank = 2;
            var capital = At("capital", 10, 5); capital.Faint = true; capital.Rank = ChartMap.NameRank(IslandCatalog.Find("aestrin/fort_aestrin"));
            Check(SheetLayout.VisibleLabels(new List<SheetLayout.Label> { islet, capital }).SetEquals(new[] { "capital" }), "an island name hid a capital");

            // A label gives way to an encounter icon under it rather than covering it; a selected one stays.
            var distance = At("distance", 0, 0);
            var icon = new SheetLayout.Label { Id = "mark 1", Mark = true, Box = new SheetRect(90, 10, 20, 20) };
            Check(SheetLayout.VisibleLabels(new List<SheetLayout.Label> { distance, icon }).Count == 0, "a label covered an icon");
            distance.Selected = true;
            Check(SheetLayout.VisibleLabels(new List<SheetLayout.Label> { distance, icon }).SetEquals(new[] { "distance" }), "a selected label gave way to an icon");
            Check(SheetLayout.VisibleLabels(new List<SheetLayout.Label> { At("clear", 0, 100), icon }).SetEquals(new[] { "clear" }), "a label away from the icon was hidden");
        }

        private static void OverlaysStack()
        {
            // An open note over the route panel covers its writing as well as its fill.
            var chart = new ChartData();
            chart.AddRoutePoint(10, 30, null);
            chart.AddRoutePoint(11, 31, null);
            var encounter = chart.AddFeature(new ChartFeature { Name = "Whales", Icon = "whales" }, 10, 30);
            var ui = new ChartUiState { OpenNote = encounter.Id };
            var elements = SheetLayout.Build(chart, ui);
            int route = elements.First(e => e.Action == "save-route").Tier;
            int note = elements.First(e => e.Action == "close-note").Tier;
            Check(note > route, "the note popout is not stacked over the route panel");
            Check(elements.Where(e => e.Overlay && e.Tier == note).All(e => elements.IndexOf(e) > elements.IndexOf(elements.First(f => f.Action == "save-route"))), "the note's parts are mixed into the route panel's layer");

            // An encounter's title runs beside Close, with what was encountered on its own full row below.
            var title = elements.First(e => e.Action == "field:note-title").Rect;
            var close = elements.First(e => e.Action == "close-note").Rect;
            var type = elements.First(e => e.Action == "dropdown:note-icon").Rect;
            var text = elements.First(e => e.Action == "field:note-text").Rect;
            Check(Math.Abs(title.Y - close.Y) < 0.5f && title.Right < close.X, "the encounter title is not beside Close");
            Check(type.Top <= title.Y && type.X == title.X && Math.Abs(type.Right - close.Right) < 0.5f, "the encounter dropdown is not a full row under the title");
            Check(text.Top <= type.Y, "the note text is not under the encounter dropdown");
        }

        private static void OilKeepsShapeAndAlpha()
        {
            // Oil keeps a hard edge and every pixel's alpha, and changes the colours.
            int w = 64, h = 64;
            var picture = new byte[w * h * 4];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = (y * w + x) * 4;
                    byte v = (byte)(x < w / 2 ? 30 : 220);
                    picture[i] = picture[i + 1] = picture[i + 2] = v;
                    picture[i + 3] = (byte)(y * 4);
                }
            var oil = (byte[])picture.Clone();
            OilPaint.Apply(oil, w, h);
            bool alphaKept = true, changed = false;
            for (int i = 0; i < oil.Length; i += 4) { alphaKept &= oil[i + 3] == picture[i + 3]; changed |= oil[i] != picture[i]; }
            int row = (h / 2) * w * 4;
            Check(alphaKept && changed, "Oil changed alpha or left the colours alone");
            Check(oil[row + (w / 2 - 2) * 4] < 100 && oil[row + (w / 2 + 1) * 4] > 150, "Oil blurred the hard edge");
            // An Oil picture keeps its style through a save.
            var chart = ChartData.FromJson(SimpleJson.ParseObject(@"{""imageAssets"":[{""id"":""a"",""png"":""iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=""}],""artwork"":[{""id"":""p"",""lon"":10,""lat"":30,""assetId"":""a"",""style"":""oil"",""width"":120}]}"));
            Check(((ChartArt)ChartData.FromJson(chart.ToJson()).Item("p")).Style == "oil", "an Oil picture lost its style on reload");
        }

        private static void CoordinatesToHundredths()
        {
            Check(SheetLayout.FormatDegrees(36.123456) == "36.12" && SheetLayout.FormatDegrees(-5) == "-5.00", "coordinates not to the hundredth");
        }

        private static void GridKeepsDegrees()
        {
            for (double zoom = ChartData.MinZoom; zoom < 600; zoom *= 1.2)
                Check(SheetLayout.GridStep(zoom) == 1, "whole-degree lines dropped at zoom " + zoom);
            Check(SheetLayout.GridStep(5000) < 1, "no finer lines when zoomed far in");
        }

        // A figure-eight outline has no single correct ear-clipped fill to measure against.
        private static bool CrossesItself(float[] ring)
        {
            int n = ring.Length / 2;
            for (int i = 0; i < n; i++)
                for (int j = i + 2; j < n; j++)
                {
                    if (i == 0 && j == n - 1) continue;
                    if (Cross(ring, i, (i + 1) % n, j, (j + 1) % n)) return true;
                }
            return false;
        }

        private static bool Cross(float[] r, int a, int b, int c, int d)
        {
            double D(int p, int q, int s) => (r[q * 2] - r[p * 2]) * (r[s * 2 + 1] - r[p * 2 + 1]) - (r[q * 2 + 1] - r[p * 2 + 1]) * (r[s * 2] - r[p * 2]);
            return D(a, b, c) * D(a, b, d) < 0 && D(c, d, a) * D(c, d, b) < 0;
        }

        private static void IslandsTriangulate()
        {
            int rings = 0, poor = 0;
            foreach (var island in IslandCatalog.All)
                foreach (var shape in island.Shapes)
                    foreach (var ring in shape.Rings)
                    {
                        rings++;
                        int[] triangles = Triangulator.Triangulate(ring);
                        Check(triangles.All(i => i >= 0 && i < ring.Length / 2), island.Name + " has a bad index");
                        double covered = 0;
                        for (int t = 0; t < triangles.Length; t += 3)
                        {
                            int a = triangles[t] * 2, b = triangles[t + 1] * 2, c = triangles[t + 2] * 2;
                            covered += Math.Abs((ring[b] - ring[a]) * (ring[c + 1] - ring[a + 1]) - (ring[b + 1] - ring[a + 1]) * (ring[c] - ring[a])) / 2;
                        }
                        double area = Math.Abs(Triangulator.SignedArea(ring));
                        // An outline that crosses itself paints its crossing twice; only missing land counts.
                        if (area > 0 && covered < area * 0.98 && !CrossesItself(ring))
                        {
                            poor++;
                            Console.WriteLine($"  {island.Name}: {ring.Length / 2} points, {covered / area:P0} filled");
                        }
                    }
            Check(rings > 200, "catalog looks empty");
            Check(poor == 0, poor + " of " + rings + " outlines did not fill correctly");
        }

        /// <summary>A chart with one of every kind of item, each with its details set.</summary>
        private static ChartData FullChart(ChartStore store)
        {
            var chart = store.GetOrCreate(5);
            chart.AddFeature(new ChartFeature { Name = "Whales", Icon = "fog-whales", Size = "large" }, 15.5, 36);
            chart.AddFeature(new ChartFeature { Name = "Shoals", RangeNm = 12.5 }, 15.2, 36.2);
            chart.AddRoutePoint(15, 36);
            chart.AddRoutePoint(16, 36.5).Name = "Cape";
            chart.SaveRoute("2026-12-09T00:00:00.000Z").Hidden = true;
            chart.AddRoutePoint(17, 36).Notes = "reef";
            chart.AddSearch(new ChartSearch { Lat = 36, Lon = 15, Bearing = 45, DistanceNm = 120, SpreadDeg = 5.625, TolerancePct = 15, Label = "Fort", BoatIds = new[] { BoatCatalog.All[0].Id } });
            chart.AddWind(15, 36, 112.5).Label = "Trades";
            var note = chart.AddNote(15.5, 35.5);
            note.Text = "Fog\nevery morning";
            note.Color = "green";
            note.Size = "small";
            chart.AddDr(new ChartDr { Lat = 36.2, Lon = 15.4, Course = 45, SpeedKn = 6, Hours = 3, Percent = 10, SigmaNm = 1.8, T = 300, FromLat = 36, FromLon = 15, FromLabel = "Eastwind" });
            chart.Layers["searchLines"] = false;
            chart.SpeedKn = 7.5;
            return chart;
        }

        private static void AllItemsReload()
        {
            var store = LoadedStore();
            var chart = FullChart(store);
            string first = store.Serialize();
            var reloaded = LoadedStore(first).Get(5);
            Check(reloaded.Features.Count == 2 && reloaded.Features[0].Icon == "fog-whales" && reloaded.Features[0].Size == "large", "encounter lost");
            Check(Math.Abs(reloaded.Features[1].RangeNm - 12.5) < 1e-9, "rough area radius lost");
            Check(reloaded.SavedRoutes.Count == 1 && reloaded.SavedRoutes[0].Hidden && reloaded.SavedRoutes[0].Points.Count == 2 && reloaded.SavedRoutes[0].Points[1].Name == "Cape", "saved route lost");
            Check(reloaded.Route.Count == 1 && reloaded.Route[0].Notes == "reef", "active route lost");
            var search = reloaded.Searches.Single();
            Check(search.Label == "Fort" && search.Bearing == 45 && search.SpreadDeg == 5.625 && search.TolerancePct == 15 && search.BoatIds.Length == 1, "search lost");
            Check(reloaded.Winds.Single().Bearing == 112.5 && reloaded.Winds[0].Label == "Trades", "wind lost");
            Check(reloaded.Notes.Single().Text == "Fog\nevery morning" && reloaded.Notes[0].Size == "small" && reloaded.Notes[0].Color == "green", "note lost");
            var dr = reloaded.DrPositions.Single();
            Check(dr.T == 300 && dr.SigmaNm == 1.8 && dr.FromLabel == "Eastwind" && dr.FromLat == 36, "DR position lost");
            Check(!reloaded.Layer("searchLines") && reloaded.SpeedKn == 7.5, "chart settings lost");
            Check(LoadedStore(first).Serialize() == first, "a second save differs from the first");
        }

        private static void UnknownFieldsKept()
        {
            var store = LoadedStore();
            FullChart(store);
            string text = store.Serialize().Replace("\"label\":\"Trades\"", "\"label\":\"Trades\",\"colour\":\"#ff0000\"").Replace("\"winds\":", "\"climateDay\":40,\"winds\":");
            Check(text.Contains("colour") && text.Contains("climateDay"), "test data not edited");
            string again = LoadedStore(text).Serialize();
            Check(again.Contains("\"colour\":\"#ff0000\"") && again.Contains("\"climateDay\":40"), "desktop's fields were dropped");

            // A mod island this catalog lacks, and a DR position from desktop 0.8.0 with its start beside it.
            string older = again.Replace("\"name\":\"Whales\"", "\"name\":\"Whales\",\"islandId\":\"mod-islands/tamarack\"")
                .Replace("\"drPositions\":[", "\"drPositions\":[{\"id\":\"dr-old\",\"lat\":36,\"lon\":200,\"fromLat\":35.5,\"fromLon\":199},");
            var chart = LoadedStore(older).Get(5);
            Check(chart.Features.Any(f => f.IslandId == "mod-islands/tamarack"), "an unknown island id was dropped");
            var old = chart.DrPositions.FirstOrDefault(d => d.Id == "dr-old");
            Check(old != null && old.FromLat == 35.5 && old.Lon == 200, "an older DR position was dropped or moved");
        }

        private static void LongTextWraps()
        {
            string text = string.Concat(Enumerable.Repeat("Fog every morning near the reef, anchor north of the light. ", 330)) + "\n" + new string('x', 90);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var lines = SheetLayout.Wrap(text, 400, 30);
            Check(clock.ElapsedMilliseconds < 200, "wrapping a 20000 character note took " + clock.ElapsedMilliseconds + " ms");
            Check(lines.All(l => SheetLayout.MeasureText(l, 30) <= 400), "a wrapped line is wider than its box");
            Check(string.Join("", lines).Replace(" ", "") == text.Replace(" ", "").Replace("\n", ""), "wrapping lost or changed text");
        }
        private static void MapIslands()
        {
            var store = LoadedStore();
            var chart = store.GetOrCreate(8);
            ChartMap.Enabled = true;
            try
            {
                Check(ChartMap.Islands(chart).Count == 0, "the map showed before it was switched on");
                Check(!ChartMap.TerraDetected, "Terra Incognita detected without its islands");
                chart.Layers["vanillaMap"] = true;
                var shown = ChartMap.Islands(chart);
                var eastwind = shown.Single(p => p.Island.Id == "aestrin/eastwind");
                var mission = new ChartSearch { IslandId = eastwind.Island.Id, Extra = new Dictionary<string, object> { ["recorded"] = true } };
                Check(!chart.Shown(mission) && chart.Shown(new ChartSearch { IslandId = mission.IslandId }), "map must hide only recorded clues");
                chart.Layers["vanillaMap"] = false;
                Check(chart.Shown(mission), "mission did not return when map hidden");
                chart.Layers["vanillaMap"] = true;
                Check(Math.Abs(eastwind.Lon - 0.21702) < 1e-4 && Math.Abs(eastwind.Lat - 40.91555) < 1e-4, "Eastwind is not where the game puts it");
                Check(!shown.Any(p => p.Island.Secret) && !shown.Any(p => p.Island.LayerKey != null), "secret or mod islands showed without their switches");
                chart.Layers["secretIslands"] = chart.Layers["modHuelva"] = true;
                shown = ChartMap.Islands(chart);
                Check(shown.Any(p => p.Island.Secret) && shown.Any(p => p.Island.Id == "age-of-exploration/huelva"), "secret islands or Huelva missing with their switches on");
                Check(!shown.Any(p => p.Island.Id == "cape-mercy/cape-mercy"), "Cape Mercy showed without its switch");
                chart.Layers["modCapeMercy"] = true;
                var capeMercy = ChartMap.Islands(chart).Single(p => p.Island.Id == "cape-mercy/cape-mercy");
                Check(Math.Abs(capeMercy.Lon - -3) < 1e-4 && Math.Abs(capeMercy.Lat - 51) < 1e-4, "Cape Mercy is not where the mod puts it");
                Check(capeMercy.Island.Shapes.Length == 2 && capeMercy.Island.Shapes[0].LayerKey == "modCapeMercyIce", "Cape Mercy ice shape missing");
                Check(Triangulator.Triangulate(capeMercy.Island.Shapes[0].Rings[0]).Length > 0, "Cape Mercy ice outline failed to triangulate");
                Check(Triangulator.Triangulate(capeMercy.Island.Shapes[1].Rings[0]).Length > 0, "Cape Mercy land outline failed to triangulate");
                Check(IslandCatalog.Size(capeMercy.Island, chart.Layer) > IslandCatalog.Size(capeMercy.Island) == chart.Layer("modCapeMercyIce"), "ice size check");
                chart.Layers["modCapeMercyIce"] = true;
                Check(IslandCatalog.Size(capeMercy.Island, chart.Layer) > IslandCatalog.Size(capeMercy.Island), "enabled ice shape did not expand cull size");
                chart.Layers["vanillaMap"] = false;
                Check(ChartMap.Islands(chart).Select(p => p.Island.Id).OrderBy(id => id).SequenceEqual(new[] { "age-of-exploration/huelva", "cape-mercy/cape-mercy" }), "mod islands must show without Show map");
                chart.Layers["vanillaMap"] = true;

                // A location charting Dragon Cliffs replaces the map's Dragon Cliffs, unless locations are hidden.
                var cliffs = chart.AddLocation(1, 1); cliffs.Name = "Dragon Cliffs";
                Check(!ChartMap.Islands(chart).Any(p => p.Island.Id == "emerald/dragon_cliffs"), "Dragon Cliffs drawn twice");
                chart.Layers["locations"] = false;
                Check(ChartMap.Islands(chart).Any(p => p.Island.Id == "emerald/dragon_cliffs"), "Dragon Cliffs missing with locations hidden");
                chart.Layers["locations"] = true;
                chart.Select(cliffs.Id, false); chart.DeleteSelected();

                // Scrambled Seas moved island 19 (Eastwind) 9000 m east and 4500 m north.
                ChartMap.ScrambledOffset = number => number == 19 ? new GeoPoint(0.5, 1) : (GeoPoint?)new GeoPoint(0, 0);
                eastwind = ChartMap.Islands(chart).Single(p => p.Island.Id == "aestrin/eastwind");
                Check(Math.Abs(eastwind.Lon - 1.21702) < 1e-4 && Math.Abs(eastwind.Lat - 41.41555) < 1e-4, "Eastwind did not move with Scrambled Seas");

                var outline = IslandCatalog.All.First(i => i.Id.StartsWith("terra-incognita/"));
                ChartMap.TerraRoots = () => new List<ChartMap.TerraRoot> { new ChartMap.TerraRoot { Name = "terra incognita SeaStacks (route) #12", Prefab = outline.Id.Substring("terra-incognita/".Length), Yaw = 90, Lon = 5, Lat = 30 } };
                chart.Layers["terraIncognita"] = true;
                var terra = ChartMap.Islands(chart).Single(p => p.Lon == 5 && p.Lat == 30);
                Check(terra.Name == "Sea Stacks #12", "Terra Incognita island named " + terra.Name);
                Check(ChartMap.TerraDetected, "Terra Incognita islands not detected");
                var known = ChartMap.TerraRoots;
                ChartMap.TerraRoots = () => new List<ChartMap.TerraRoot> { new ChartMap.TerraRoot { Name = "terra incognita Odd (route) #1", Prefab = "no_such_99", Lon = 5, Lat = 30 } };
                Check(!ChartMap.TerraDetected, "Terra Incognita offered for islands the chart cannot place");
                ChartMap.TerraRoots = known;
                var lagoon = ChartMap.Islands(chart).Where(p => p.Island.Id.StartsWith("firefish/")).ToList();
                Check(lagoon.Where(p => p.Name != null).Select(p => p.Island.Id).OrderBy(id => id).SequenceEqual(new[] { "firefish/fire_fish_town", "firefish/kicia_bay", "firefish/onna", "firefish/senna" }) && lagoon.Count > 4, "lagoon names: " + string.Join(",", lagoon.Where(p => p.Name != null).Select(p => p.Name)));
                float east = outline.Shapes[0].Rings[0][0], north = outline.Shapes[0].Rings[0][1];
                Check(Math.Abs(terra.Island.Shapes[0].Rings[0][0] - north) < 1e-6 && Math.Abs(terra.Island.Shapes[0].Rings[0][1] + east) < 1e-6, "a quarter-turned island was not turned");

                var copy = LoadedStore(store.Serialize()).Get(8);
                Check(copy.Layer("vanillaMap") && copy.Layer("terraIncognita") && !copy.Layer("modTamarack"), "Map switches not saved with the chart");
                ChartMap.Enabled = false;
                Check(ChartMap.Islands(chart).Count == 0, "the map showed with the Map menu turned off");
            }
            finally
            {
                ChartMap.Enabled = false;
                ChartMap.ScrambledOffset = number => new GeoPoint(0, 0);
                ChartMap.TerraRoots = () => new List<ChartMap.TerraRoot>();
            }
        }
        private static void SaveRouteUndo()
        {
            var chart = new ChartData();
            chart.AddRoutePoint(15, 36);
            chart.AddRoutePoint(16, 36);
            var saved = chart.SaveRoute("2026-12-09T00:00:00.000Z");
            Check(saved != null && chart.Route.Count == 0 && chart.SavedRoutes.Single().Points.Count == 2 && saved.Name == "Route 1", "route not saved");
            Check(chart.Undo() && chart.Route.Count == 2 && chart.SavedRoutes.Count == 0, "undo did not bring the route back");
            Check(chart.Redo() && chart.SavedRoutes.Count == 1, "redo did not save it again");
        }

        private static void DeadReckoningSails()
        {
            var start = new GeoPoint(36, 15);
            var end = ChartGeometry.DeadReckon(start, 90, 6, 2.5, out double nm);
            Check(Math.Abs(nm - 15) < 1e-9, "distance run was " + nm);
            Check(Math.Abs(end.Lat - 36) < 1e-6 && end.Lon > 15, "east took us to " + end.Lat + ", " + end.Lon);
            Check(Math.Abs(ChartGeometry.DistanceNm(start, end) - 15) < 0.01, "ended " + ChartGeometry.DistanceNm(start, end) + " nm away");
            Check(ChartGeometry.TryParseHours("2:30", out double hours) && hours == 2.5, "2:30 is not two and a half hours");
            Check(ChartGeometry.TryParseBearing("NbE", out double bearing) && bearing == 11.25, "NbE read as " + bearing);
            Check(ChartGeometry.DrSigma(0, 10, 15) > 0, "no error grew from 10% of 15 nm");
        }

        private static void SearchCovers()
        {
            var search = new ChartSearch { Lat = 36, Lon = 15, Bearing = 45, DistanceNm = 120, SpreadDeg = 11.25, TolerancePct = 10 };
            Check(ChartGeometry.InsideSearch(search, ChartGeometry.SearchCentre(search)), "centre outside its own search");
            Check(!ChartGeometry.InsideSearch(search, search.At), "origin inside the search");
            Check(!ChartGeometry.InsideSearch(search, ChartGeometry.Destination(search.At, 90, 120)), "a point off to the side is inside");
            var outline = ChartGeometry.SearchOutline(search);
            Check(outline.Count >= 6, "outline too coarse");
        }

        private static void SearchFollowsAnchor()
        {
            var chart = new ChartData();
            var port = chart.AddLocation(15, 36);
            var search = chart.AddSearch(new ChartSearch { Lat = 36, Lon = 15, Bearing = 0, DistanceNm = 60, SpreadDeg = 11.25, TolerancePct = 10, AnchorKind = "feature", AnchorId = port.Id });
            chart.Select(port.Id, false);
            chart.Record();
            chart.MoveSelected(50, 0);
            Check(Math.Abs(search.Lon - port.Lon) < 1e-9 && Math.Abs(search.Lat - port.Lat) < 1e-9, "search stayed behind its port");
            chart.Select(search.Id, false);
            chart.MoveSelected(50, 0);
            Check(search.AnchorId == null && Math.Abs(search.Lon - port.Lon) > 1e-6, "a search moved alone kept its anchor");
        }

        private static void EveryKindHits()
        {
            var chart = new ChartData();
            var map = MapOf(chart);
            chart.ToWorld(map, map.CenterX, map.CenterY, out double lon, out double lat);
            ChartItem[] items =
            {
                chart.AddFeature(new ChartFeature { Name = "Whales", Icon = "whales" }, lon, lat),
                chart.AddWind(lon, lat, 90),
                chart.AddNote(lon, lat),
                chart.AddRoutePoint(lon, lat),
                chart.AddDr(new ChartDr { Lat = lat, Lon = lon, FromLat = lat, FromLon = lon })
            };
            var hits = chart.Hits(map, map.CenterX, map.CenterY);
            foreach (var item in items) Check(hits.Contains(item.Id), chart.KindOf(item) + " not found under the pointer");
            foreach (var item in items) chart.Layers[item is ChartFeature ? "encounters" : item is ChartWind ? "winds" : item is ChartNote ? "notes" : item is ChartDr ? "deadReckoning" : "routes"] = false;
            Check(chart.Hits(map, map.CenterX, map.CenterY).Count == 0, "hidden items were still clicked");
        }

        private static void WideOpenSheet()
        {
            var chart = new ChartData();
            try
            {
                SheetLayout.Width = SheetLayout.OpenWidth;
                Check(Math.Abs(SheetLayout.Right.Right - (SheetLayout.Width - SheetLayout.Margin)) < 0.01, "the right panel is not at the sheet's edge");
                // The map between the panels is square, so a game chart's print fits it snugly.
                var map = SheetLayout.Map(chart);
                Check(map.W >= map.H && map.W - map.H < 1, "the map between the panels is not square (" + map.W + " by " + map.H + ")");
                // The bar lines up with the map: the menus start over its left edge, the panel and help buttons
                // end over its right, and the panel buttons are icons.
                var bar = SheetLayout.Build(chart, new ChartUiState());
                var file = bar.Find(e => e.Action == "menu:File");
                var help = bar.Find(e => e.Kind == SheetElement.Kinds.Button && e.Action == "menu:?");
                var tools = bar.Find(e => e.Kind == SheetElement.Kinds.Button && e.Action == "toggle-left");
                Check(file != null && Math.Abs(file.Rect.X - map.X) < 0.01, "the menus do not start over the map's left edge");
                Check(help != null && Math.Abs(help.Rect.Right - map.Right) < 0.01, "the help button does not end over the map's right edge");
                Check(tools != null && tools.Text == "" && tools.Rect.Right <= help.Rect.X, "the Tools button is not an icon beside the help button");
                foreach (var e in SheetLayout.Build(chart, new ChartUiState()))
                    Check(e.Rect.X >= -0.01 && e.Rect.Right <= SheetLayout.Width + 0.01, "\"" + e.Text + "\" lies off the open sheet");
            }
            finally { SheetLayout.Width = SheetLayout.NormalWidth; }
        }

        private static void GameChartView()
        {
            var print = PrintedMap.ForPrefab(116);
            Check(print != null && print.Id == "alankh" && PrintedMap.ForPrefab(43100) == null, "Al'Ankh's print is not known, or a sea chart has one");
            // Scrambled Seas' blank charts and Climate's wind charts share the game's frames; another picture does not.
            Check(print.Shows("map alankh") && print.Shows("map_alankh") && !print.Shows("map lagoon"), "Al'Ankh's pictures are not recognised");
            var winds = PrintedMap.ForPrefab(824);
            Check(winds != null && winds.Shows("SpringAutumnWindMap") && winds.West == PrintedMap.ForPrefab(115).West && winds.Span == PrintedMap.ForPrefab(115).Span, "Climate's wind chart is not on the ocean chart's frame");
            // The ocean chart's printed grid puts Happy Bay (35.35° N, 3.58° E) at pixel 824, 561 of 1024.
            var ocean = PrintedMap.ForPrefab(115);
            Check(Math.Abs((3.5763 - ocean.West) / ocean.Span * 1024 - 824) < 2 && Math.Abs((ocean.North - 35.3492) / ocean.Span * 1024 - 561) < 2, "the ocean chart's frame is off its grid");

            var chart = new ChartData { Print = print };
            // Closed, the sheet covers the whole square print, so anything the open chart let the player put on the
            // print shows on the paper, right out to its corners.
            int laidOut = SheetLayout.Width;
            SheetLayout.Width = SheetLayout.ClosedWidth(chart);
            var closed = SheetLayout.ClosedMap(chart);
            SheetLayout.Width = laidOut;
            Check(closed.X == 0 && closed.Y == 0 && closed.W == SheetLayout.Height && closed.H == SheetLayout.Height, "the closed game chart's map is not the whole square sheet");
            chart.AlignToPrint(closed);
            chart.ToSheet(closed, print.West, print.North, out double x, out double y);
            Check(Math.Abs(x) < 0.01 && Math.Abs(y - closed.H) < 0.01, "the print's north-west corner is not on the closed sheet's corner (" + x + ", " + y + ")");
            chart.ToSheet(closed, print.West + print.Span, print.North - print.Span, out x, out y);
            Check(Math.Abs(x - closed.W) < 0.01 && Math.Abs(y) < 0.01, "the print's south-east corner is not on the closed sheet's corner (" + x + ", " + y + ")");
            Check(SheetLayout.ClosedWidth(new ChartData()) == SheetLayout.NormalWidth, "a sea chart's closed sheet changed width");

            // Open, the whole print fits between the panels, in the middle of the map, panels in or out.
            foreach (bool panels in new[] { false, true })
            {
                chart.LeftOpen = chart.RightOpen = panels;
                var map = SheetLayout.Map(chart);
                chart.OpenOnPrint(map);
                chart.Pan(-100000, -100000);
                chart.ZoomAt(map, 4, map.CenterX, map.CenterY);
                chart.KeepOnPrint(map);
                chart.ToSheet(map, print.West, print.North, out double west, out double north);
                chart.ToSheet(map, print.West + print.Span, print.North - print.Span, out double east, out double south);
                Check(west >= map.X - 0.01 && east <= map.Right + 0.01 && south >= map.Y - 0.01 && north <= map.Y + map.H + 0.01, "the whole print does not fit the open chart (panels " + panels + ")");
                Check(Math.Abs((west + east) / 2 - map.CenterX) < 0.01 && Math.Abs((north + south) / 2 - map.CenterY) < 0.01, "the print is not in the middle of the open chart (panels " + panels + ")");
                Check(Math.Abs(Math.Max(east - west, north - south) - Math.Min(map.W, map.H)) < 0.01, "the print does not fill the space between the panels (panels " + panels + ")");
            }

            // A shared copy says what it was drawn on; read back onto a sea chart, it is just a chart.
            Check((string)chart.ToJson()["printedMap"] == "alankh", "the print is not named in the chart's data");
            var copy = ChartData.FromJson(SimpleJson.Parse(SimpleJson.Stringify(chart.ToJson())) as Dictionary<string, object>);
            Check(copy.Print == null && !copy.ToJson().ContainsKey("printedMap"), "a sea chart kept another chart's print");

            // A game chart stays in the game: no Sync menu.
            var bar = SheetLayout.Build(chart, new ChartUiState { PrintedChart = true });
            Check(!bar.Any(e => e.Action == "menu:Sync") && SheetLayout.Build(new ChartData(), new ChartUiState()).Any(e => e.Action == "menu:Sync"), "Sync shows on a game chart, or not on a sea chart");
        }

        private static void MissionMilesFollowClock()
        {
            double before = ChartData.ClockPercent;
            try
            {
                // At half speed the game counts 70 miles to a degree, so a 70-mile mission due east is one degree away.
                ChartData.ClockPercent = 50;
                var chart = new ChartData();
                string log = string.Join("\n", new[]
                {
                    "{\"type\":\"header\",\"format\":\"voyage-recorder\",\"version\":1,\"mod\":\"0.5.1\",\"slot\":1}",
                    "{\"type\":\"session\",\"day\":1,\"hour\":7.0,\"game\":\"clock50\",\"world\":{\"kind\":\"vanilla\"}}",
                    "{\"type\":\"mission\",\"day\":1,\"hour\":8,\"origin\":\"Here\",\"originLat\":0,\"originLon\":0,\"destination\":\"There\",\"heading\":90,\"points\":16,\"miles\":70}"
                });
                ChartVoyage.ApplyToChart(chart, ChartVoyage.ReadVoyageRecorder(log, new VoyageCarry(), latestGame: true), firstRun: true);
                Check(chart.Searches.Count == 1, "mission search missing");
                var centre = ChartGeometry.SearchCentre(chart.Searches[0]);
                Check(Math.Abs(centre.Lon - 1) < 0.01 && Math.Abs(centre.Lat) < 0.01, "70 miles at 50% landed at " + centre.Lon + "° instead of 1°");
                Check(Math.Abs(ChartGeometry.DistanceNm(new GeoPoint(0, 0), new GeoPoint(0, 1)) - 70) < 0.01, "a degree is not 70 miles at 50%");
                Check(chart.ToJson()["clockPercent"] is double clock && clock == 50, "the chart does not carry the game clock to desktop");

                // A chart from before 0.6.1 drew a 140-mile area as one degree; read at 50% it stays one degree,
                // and one written now is read back as it is.
                var old = new ChartData();
                old.AddFeature(new ChartFeature { Name = "Somewhere", RangeNm = 140 }, 0, 0);
                var json = old.ToJson();
                json.Remove("gameMiles");
                var older = ChartData.FromJson(json);
                older.FollowClock();
                Check(older.Features[0].RangeNm == 70, "an older chart's area changed size on the chart");
                Check(ChartData.FromJson(old.ToJson()).Features[0].RangeNm == 140, "a current chart's area was rescaled");

                // In the game's save, search areas placed by hand before 0.7.2 stay where they were drawn, even on a
                // chart 0.7.0 already upgraded; recorded missions keep the game's miles. Once only. A chart from a file
                // is left alone, since a desktop chart's clock was always its player's.
                foreach (bool upgraded in new[] { false, true })
                {
                    var store = LoadedStore();
                    var placed = store.GetOrCreate(7);
                    placed.Searches.Add(new ChartSearch { Id = "s", Bearing = 90, DistanceNm = 140 });
                    placed.Searches.Add(new ChartSearch { Id = "r", Bearing = 90, DistanceNm = 140, Extra = new Dictionary<string, object> { ["recorded"] = true } });
                    string saved = store.Serialize().Replace(",\"searchesKept\":true", "").Replace(",\"searchesChecked\":true", "");
                    if (!upgraded) saved = saved.Replace(",\"gameMiles\":true", "");
                    Check(!saved.Contains("searchesKept") && saved.Contains("gameMiles") == upgraded, "the test save still marks its chart");
                    var loaded = LoadedStore(saved).Get(7);
                    loaded.CheckDrawnSearches(name => null);
                    Check(loaded.Searches[0].DistanceNm == 70 && loaded.Searches[1].DistanceNm == 140, (upgraded ? "an upgraded" : "an older") + " chart's search areas came back at " + loaded.Searches[0].DistanceNm + " and " + loaded.Searches[1].DistanceNm);
                    Check(LoadedStore(SaveOf(loaded)).Get(7).CheckDrawnSearches(name => null) == 0, "a search area was rescaled twice");
                }
            }
            finally { ChartData.ClockPercent = before; }
        }

        private static void VoyageRecorderIntegration()
        {
            var chart = new ChartData { FollowLive = true };
            // Pre-existing rough area that should be resolved when Gold Rock City port is reached.
            chart.AddFeature(new ChartFeature { Name = "Gold Rock City", RangeNm = 50 }, -2.5, 30.2);

            string log = string.Join("\n", new[]
            {
                "{\"type\":\"header\",\"format\":\"voyage-recorder\",\"version\":1,\"mod\":\"0.4.7\",\"slot\":1}",
                "{\"type\":\"session\",\"day\":12,\"hour\":7.0,\"game\":\"abc123\",\"world\":{\"kind\":\"vanilla\"},\"keys\":{\"record\":\"J\",\"location\":\"V\",\"marker\":\"V + LeftShift\"}}",
                "{\"type\":\"position\",\"day\":12,\"hour\":7.25,\"lat\":30.1,\"lon\":-2.6,\"boat\":\"medi medium\",\"course\":45,\"knots\":6.2,\"windFrom\":180,\"windKnots\":10.5}",
                "{\"type\":\"position\",\"day\":12,\"hour\":7.5,\"lat\":30.15,\"lon\":-2.55,\"event\":\"mark\",\"id\":\"deadbeef1111\"}",
                "{\"type\":\"position\",\"day\":12,\"hour\":7.75,\"lat\":30.2,\"lon\":-2.5,\"event\":\"mark\",\"id\":\"deadbeef2222\"}",
                "{\"type\":\"undo\",\"id\":\"deadbeef1111\"}",
                "{\"type\":\"port\",\"day\":12,\"hour\":8.0,\"port\":\"Gold Rock City\",\"island\":1,\"lat\":30.2,\"lon\":-2.5,\"offsetLat\":0,\"offsetLon\":0}",
                "{\"type\":\"mission\",\"day\":12,\"hour\":8.5,\"origin\":\"Gold Rock City\",\"originIsland\":1,\"originLat\":30.2,\"originLon\":-2.5,\"destination\":\"Fort Aestrin\",\"destinationIsland\":15,\"heading\":22.5,\"points\":16,\"miles\":214}",
                "{\"type\":\"note\",\"id\":\"note9999aaaa\",\"day\":12,\"hour\":9.0,\"lat\":30.25,\"lon\":-2.45,\"text\":\"Trade wind shifted\"}",
                "{\"type\":\"fix\",\"day\":12,\"hour\":10.0,\"source\":\"virtualcrew\",\"navigator\":\"Sam\",\"tool\":\"quadrant\",\"lat\":30.5,\"error\":0.75}",
                "{\"type\":\"fix\",\"day\":12,\"hour\":10.5,\"source\":\"virtualcrew\",\"navigator\":\"Sam\",\"tool\":\"chronocompass\",\"lat\":30.75,\"lon\":-2.25,\"error\":0.5}"
            });

            var carry = new VoyageCarry();
            var parsed = ChartVoyage.ReadVoyageRecorder(log, carry, latestGame: true);
            Check(ChartVoyage.ApplyToChart(chart, parsed, firstRun: true), "first batch did not apply");
            Check(chart.Track.Count == 2, "undone mark was not dropped (" + chart.Track.Count + ")");
            Check(chart.Track[0].NewSession && chart.Track[1].MarkId == "deadbeef2222", "track metadata wrong");
            Check(chart.Visits.Count == 1 && chart.Visits[0].Port == "Gold Rock City", "port visit missing");
            Check(chart.Features.Count == 1 && !chart.Features[0].IsArea && chart.Features[0].Name == "Gold Rock City", "port did not resolve area and plot location");
            Check(chart.Searches.Count == 1 && chart.Searches[0].Label == "Fort Aestrin", "mission search missing");
            Check(chart.Notes.Count == 1 && chart.Notes[0].Text == "Trade wind shifted", "recorder note missing");
            Check(chart.NavigatorFixes.Count == 2, "navigator fixes missing");
            Check(chart.RecorderKeys != null && chart.RecorderKeys["record"] == "J", "recorder keys missing");

            // Replaying the same log adds no duplicates.
            var replay = ChartVoyage.ReadVoyageRecorder(log, new VoyageCarry(), latestGame: true);
            ChartVoyage.ApplyToChart(chart, replay, firstRun: true);
            Check(chart.Track.Count == 2 && chart.Notes.Count == 1 && chart.NavigatorFixes.Count == 2 && chart.Visits.Count == 1, "replay duplicated items");

            // Deleting a recorder note and a navigator fix dismisses them so replay does not bring them back.
            chart.Select(chart.Notes[0].Id, false);
            chart.DeleteSelected();
            chart.Select(chart.NavigatorFixes[0].Id, false);
            chart.DeleteSelected();
            Check(chart.DismissedNotes.Contains("note9999aaaa") && chart.DismissedFixes.Count == 1, "dismissals not recorded");
            ChartVoyage.ApplyToChart(chart, ChartVoyage.ReadVoyageRecorder(log, new VoyageCarry(), latestGame: true), firstRun: true);
            Check(chart.Notes.Count == 0 && chart.NavigatorFixes.Count == 1, "dismissed items came back on replay");

            // New game in the same slot stops incremental following.
            var nextGame = ChartVoyage.ReadVoyageRecorder("{\"type\":\"session\",\"day\":1,\"hour\":6,\"game\":\"newgame999\"}", carry, latestGame: false, stopAtNewGame: true);
            Check(nextGame.StoppedAtNewGame, "new game did not stop following");
        }

        private static void NavigatorTrack()
        {
            string Leg(double hour, string from, string to) => "{\"type\":\"reckoning\",\"day\":4,\"hour\":" + hour.ToString(System.Globalization.CultureInfo.InvariantCulture) +
                ",\"source\":\"virtualcrew\",\"navigator\":\"Sam\"," + from + to + ",\"heading\":45,\"knots\":5.2,\"hours\":1.5,\"error\":0.8}";
            string log = string.Join("\n", new[]
            {
                "{\"type\":\"session\",\"day\":4,\"hour\":6,\"game\":\"g\"}",
                Leg(12.4958, "\"fromLat\":31,\"fromLon\":-2.25,", "\"lat\":31.05,\"lon\":-2.2"),
                Leg(14, "\"fromLat\":31.05,\"fromLon\":-2.2,", "\"lat\":31.1,\"lon\":-2.15"),
                Leg(15, "", "\"lat\":31.2,\"lon\":-2.1")
            });
            VoyageReadResult Read() => ChartVoyage.ReadVoyageRecorder(log, new VoyageCarry(), latestGame: true);
            var chart = new ChartData { FollowLive = true };
            chart.AddLocation(1, 2);
            chart.Layers["navigatorTrack"] = false;
            Check(ChartVoyage.ApplyToChart(chart, Read(), firstRun: true), "legs did not apply");
            ChartVoyage.ApplyToChart(chart, Read(), firstRun: true);
            Check(chart.NavigatorTrack.Count == 2 && chart.Track.Count == 0 && chart.NavigatorFixes.Count == 0 && chart.DrPositions.Count == 0,
                "legs missing, repeated, incomplete or mixed with the player's");
            Check(!chart.Layer("navigatorTrack"), "a new leg showed a layer the player hid");
            Check(chart.HasItems, "a chart with only legs can't be fitted or cleared");

            // Desktop gives the leg this id and these fields, so both reading one recording chart it once.
            var item = (Dictionary<string, object>)chart.ToJson().Arr("navigatorTrack")[0];
            Check(item.Str("id") == "leg-108.4958-31.0500--2.2000", "leg id differs from desktop: " + item.Str("id"));
            Check(string.Join(",", item.Keys.OrderBy(k => k, StringComparer.Ordinal)) == "day,error,fromLat,fromLon,heading,hours,id,knots,lat,lon,navigator,t,time" &&
                item.Str("time") == "12:29" && item.Str("day") == "4", "leg fields differ from desktop");

            Check(chart.Undo() && chart.NavigatorTrack.Count == 2, "undo erased live legs");
            Check(ChartData.FromJson(chart.ToJson()).NavigatorTrack.Count == 2, "legs lost on reload");

            // Synced as desktop's own list, and kept when an older desktop's copy has no such list.
            var ops = ChartSync.Diff(ChartSync.CreateShadow(new ChartData()), "game:1", chart).OfType<Dictionary<string, object>>();
            Check(ops.Count(op => op.Str("op") == "put" && op.Str("list") == "navigatorTrack") == 2, "legs not synced");
            var older = chart.ToJson();
            older.Remove("navigatorTrack");
            Check(ChartSync.TakeDesktopCopy(chart, older) != null && chart.NavigatorTrack.Count == 2, "an older desktop's copy was refused or dropped the legs");

            var menu = SheetLayout.Build(chart, new ChartUiState { OpenMenu = "Voyage" });
            Check(menu.Any(e => e.Action == "layer:navigatorTrack") && menu.Any(e => e.Action == "voyage-clear"), "Voyage menu can't hide or clear the navigator's track");
            chart.ClearTrack();
            Check(chart.NavigatorTrack.Count == 0 && chart.Undo() && chart.NavigatorTrack.Count == 2, "clear track or its undo missed the legs");

            Check(VoyageTransfer.Read(log).Legs.Count == 2, "a recording with only legs can't be imported");
        }

        private static void NavigatorLegEditing()
        {
            ChartNavigatorLeg Leg(double t, double from, double to) => new ChartNavigatorLeg { Id = "leg-" + t, T = t, Day = "4", Time = "12:00", FromLat = from, FromLon = 0, Lat = to, Lon = 0, Heading = 0, Knots = 5, Hours = 2 };
            var chart = new ChartData { ViewLat = 1, ViewLon = 0, Zoom = 200 };
            chart.NavigatorTrack.Add(Leg(108, 0, 1));
            chart.NavigatorTrack.Add(Leg(110, 1, 2));
            var map = SheetLayout.Map(chart);
            chart.ToSheet(map, 0, 0.4, out double x, out double y);
            var hit = chart.HitList(map, x, y);
            Check(hit.Count == 1 && hit[0].Id == "leg-108" && hit[0].Passive, "a leg can't be clicked along its length, or drags");
            chart.Layers["navigatorTrack"] = false;
            Check(chart.HitList(map, x, y).Count == 0, "a hidden leg can be clicked");
            chart.Layers["navigatorTrack"] = true;

            // A box around marks leaves the legs beside them alone, so the tools for those marks still show.
            chart.Track.Add(new ChartTrackPoint { Id = "tp", Lat = 0.6, Lon = 0, Source = "voyage" });
            Check(string.Join(",", chart.ItemsIn(map, map.X, map.Y, map.Right, map.Top).Select(i => i.Id)) == "tp", "a box picked up the navigator's track");
            chart.Track.Clear();

            chart.Select("leg-108", false);
            var ui = new ChartUiState();
            Check(SheetLayout.Build(chart, ui).Any(e => e.Action == "field:name") && SheetLayout.Build(chart, ui).Any(e => e.Action == "delete"), "a leg has no name box or Delete");
            Check(string.Join("|", SheetLayout.ItemRows(chart, ui).Where(r => r.Id != null).Select(r => r.Text)) == "Leg · D-4 12:00|Leg · D-4 12:00", "unnamed legs are not listed by their time");
            double lat = ((ChartNavigatorLeg)chart.Item("leg-108")).Lat;
            chart.MoveSelected(50, 50);
            Check(((ChartNavigatorLeg)chart.Item("leg-108")).Lat == lat, "a leg moved");

            chart.Record();
            ((ChartNavigatorLeg)chart.Item("leg-108")).Name = "Past the reef";
            Check(SheetLayout.ItemRows(chart, ui).Any(r => r.Id == "leg-108" && r.Text == "Past the reef"), "a named leg is not listed");
            var json = (Dictionary<string, object>)chart.ToJson().Arr("navigatorTrack")[0];
            Check(json.Str("name") == "Past the reef" && ((ChartNavigatorLeg)ChartData.FromJson(chart.ToJson()).Item("leg-108")).Name == "Past the reef", "a leg's name is not saved as desktop's field");
            Check(chart.Undo() && ((ChartNavigatorLeg)chart.Item("leg-108")).Name == "" && chart.Redo() && ((ChartNavigatorLeg)chart.Item("leg-108")).Name == "Past the reef", "naming a leg can't be undone");

            chart.Select("leg-108", false);
            chart.DeleteSelected();
            Check(chart.NavigatorTrack.Count == 1, "a leg can't be deleted");
            var again = new VoyageReadResult();
            again.Legs.Add(Leg(108, 0, 1));
            ChartVoyage.ApplyToChart(chart, again, firstRun: false);
            ChartVoyage.ApplyToChart(ChartData.FromJson(chart.ToJson()), again, firstRun: false);
            Check(chart.NavigatorTrack.Count == 1, "a deleted leg came back with the recording");
            Check(chart.Undo() && chart.NavigatorTrack.Count == 2, "deleting a leg can't be undone");
        }

        private static void PreviousRecording()
        {
            string Session(string game) => "{\"type\":\"session\",\"day\":0,\"hour\":8,\"game\":\"" + game + "\"}\n";
            string At(string more) => "{\"type\":\"position\",\"day\":0,\"hour\":9,\"lat\":30,\"lon\":1" + more + "}\n";
            bool Offers(params string[] chunks) => ChartVoyage.HasRecordingOf(chunks, "new");
            string old = Session("old") + At("");
            Check(!Offers(), "an empty log was offered");
            Check(!Offers(old), "an earlier game in the slot was offered to a fresh save");
            Check(!Offers(old, Session("new") + At(",\"event\":\"start\"")), "the point recording started at was offered as a previous voyage");
            Check(Offers(old, Session("new"), At("")) && Offers(old + Session("new") + At(""), Session("new")), "this save's own recording was not offered");
            Check(!ChartVoyage.HasRecordingOf(new[] { old }, null), "a save Voyage Recorder never saw was offered a recording");

            // Following from now on a fresh save goes on when its first session is written.
            var carry = new VoyageCarry();
            ChartVoyage.ReadVoyageRecorder(old, carry, latestGame: true);
            carry.Game = "new";
            var first = ChartVoyage.ReadVoyageRecorder(Session("new") + At(""), carry, stopAtNewGame: true);
            Check(!first.StoppedAtNewGame && first.Points.Count == 1, "a fresh save's first session stopped Follow live");
        }

        private static void ItemSorting()
        {
            var chart = new ChartData();
            foreach (string name in new[] { "Reef 10", "alcove", "Reef 2", "Bay" }) chart.AddLocation(1, 2).Name = name;
            chart.Winds.Add(new ChartWind { Id = "w1", Label = "Zephyr" });
            chart.Winds.Add(new ChartWind { Id = "w2", Label = "Gale" });
            var ui = new ChartUiState();
            string Rows() => string.Join("|", SheetLayout.ItemRows(chart, ui).Where(r => r.Id != null).Select(r => r.Text));
            Check(Rows() == "Reef 10|alcove|Reef 2|Bay|Zephyr|Gale", "the usual order changed: " + Rows());
            ui.ItemsSort = SheetLayout.SortNames;
            Check(Rows() == "alcove|Bay|Reef 2|Reef 10|Gale|Zephyr", "A to Z: " + Rows());
            ui.ItemsSort = SheetLayout.SortNewest;
            Check(Rows() == "Bay|Reef 2|alcove|Reef 10|Gale|Zephyr", "newest first: " + Rows());
            var button = SheetLayout.Build(chart, ui).Single(e => (e.Action ?? "").StartsWith("items-sort:"));
            Check(button.Text == "Sort - Newest first" && button.Action == "items-sort:" + SheetLayout.SortOldest, "sort button: " + button.Text + " " + button.Action);
            // Shift picks the rows between as they are listed.
            ui.ItemsSort = SheetLayout.SortNames;
            SheetLayout.SelectRow(chart, ui, chart.Features[1].Id, false, false);
            SheetLayout.SelectRow(chart, ui, chart.Features[2].Id, true, false);
            Check(chart.Selection.Count == 3 && !chart.IsSelected(chart.Features[0].Id), "Shift ignored the sorted order");
        }

        private static void VoyageComparisonRoundTrip()
        {
            var store = LoadedStore();
            var chart = store.GetOrCreate(99);
            chart.FollowLive = true;
            chart.AddManualTrackPoint(10.5, 31.25);
            string voyageJson = "{\"format\":\"sailwind-voyage\",\"version\":1,\"name\":\"Al'Ankh Run\",\"note\":\"Fast wind\",\"world\":{\"kind\":\"vanilla\"},\"game\":\"1122334455667788\",\"points\":[{\"t\":100,\"lat\":30.0,\"lon\":-2.0,\"knots\":5.0},{\"t\":102,\"lat\":31.0,\"lon\":-2.0,\"knots\":6.0}]}";
            var cmp = chart.AddComparison(SimpleJson.ParseObject(voyageJson), "fallback");
            Check(cmp.Name == "Al'Ankh Run" && cmp.Points.Count == 2, "comparison did not parse");
            var mid = ChartVoyage.PositionAtElapsed(cmp.Points, cmp.Start, 1.0);
            Check(mid.HasValue && Math.Abs(mid.Value.Lat - 30.5) < 1e-6 && Math.Abs(mid.Value.Lon - -2.0) < 1e-6, "elapsed position wrong");
            var stats = ChartVoyage.SailedStats(cmp.Points);
            Check(Math.Abs(stats.DistanceNm - ChartData.MilesPerDegree) < 0.01 && Math.Abs(stats.MovingHours - 2.0) < 1e-6, "sailed stats wrong");

            var modData = new Dictionary<string, string>();
            store.WriteTo(modData);
            var reloaded = LoadedStore(modData[ChartStore.Key]).Get(99);
            Check(reloaded.FollowLive && reloaded.Track.Count == 1 && reloaded.Comparisons.Count == 1, "voyage data lost on reload");
            Check(reloaded.Comparisons[0].Name == "Al'Ankh Run" && reloaded.Comparisons[0].Points.Count == 2, "comparison lost details on reload");
        }

        private static void VoyageMenuAndLayoutFit()
        {
            var chart = new ChartData { FollowLive = true };
            chart.Layers["trackKey"] = true;
            chart.Layers["keyOverlay"] = true;
            var tp = chart.AddManualTrackPoint(10, 32);
            chart.NavigatorFixes.Add(new ChartNavigatorFix { Id = ChartData.NewId("fix"), Tool = "quadrant", FixLat = 32.5, Lat = 32.5, Lon = double.NaN, Error = 0.5, T = 100, Day = "4", Time = "04:00" });
            string voyageJson = "{\"format\":\"sailwind-voyage\",\"version\":1,\"name\":\"Test\",\"points\":[{\"t\":10,\"lat\":30,\"lon\":10},{\"t\":12,\"lat\":31,\"lon\":11}]}";
            chart.AddComparison(SimpleJson.ParseObject(voyageJson), "Test");

            // All Recorded track toggles live in Voyage, not View.
            var viewUi = new ChartUiState { OpenMenu = "View" };
            var viewActions = new HashSet<string>(SheetLayout.Build(chart, viewUi).Where(e => e.Overlay && e.Action != null).Select(e => e.Action));
            Check(!viewActions.Contains("layer:track") && !viewActions.Contains("layer:navigatorFixes"), "track toggles leaked into View menu");

            var voyageUi = new ChartUiState { OpenMenu = "Voyage" };
            var voyageElements = SheetLayout.Build(chart, voyageUi);
            var voyageActions = new HashSet<string>(voyageElements.Where(e => e.Overlay && e.Action != null).Select(e => e.Action));
            foreach (var required in new[] { "voyage-follow", "layer:track", "layer:trackLines", "layer:trackVoyageRecorder", "layer:trackVoyageAutomaticLocations", "layer:trackVoyageManualLocations", "layer:trackWinds", "layer:navigatorFixes", "layer:trackKey", "layer:keyOverlay", "voyage-mark", "voyage-clear", "voyage-compare" })
                Check(voyageActions.Contains(required), "Voyage menu missing " + required);
            foreach (var e in voyageElements)
                Check(e.Rect.X >= 0 && e.Rect.Right <= SheetLayout.Width && e.Rect.Y >= 0 && e.Rect.Top <= SheetLayout.Height, "Voyage menu element outside sheet");

            var hiddenVoyageUi = new ChartUiState { VoyageMenu = false, MapMenu = true, OpenMenu = "Voyage" };
            var hiddenVoyageElems = SheetLayout.Build(chart, hiddenVoyageUi);
            Check(!hiddenVoyageElems.Exists(e => e.Action == "menu:Voyage"), "Voyage menu button still shown when VoyageMenu is false");
            Check(!hiddenVoyageElems.Exists(e => e.Overlay && e.Action == "voyage-follow"), "Voyage menu popout still shown when VoyageMenu is false");
            var mapBtn = hiddenVoyageElems.First(e => e.Action == "menu:Map");
            var viewBtn = hiddenVoyageElems.First(e => e.Action == "menu:View");
            Check(mapBtn.Rect.X > viewBtn.Rect.X && mapBtn.Rect.X - viewBtn.Rect.X < 130, "Map button did not compact into Voyage slot");

            // Compare overlay, TrackInspector and FixInspector fit on the sheet.
            var compareUi = new ChartUiState { CompareOpen = true, CompareAlign = true, VoyageFiles = new[] { "run.voyage.json" } };
            foreach (var e in SheetLayout.Build(chart, compareUi))
                Check(e.Rect.X >= 0 && e.Rect.Right <= SheetLayout.Width && e.Rect.Y >= 0 && e.Rect.Top <= SheetLayout.Height, "Compare overlay element outside sheet");

            chart.Select(tp.Id, false);
            foreach (var e in SheetLayout.Build(chart, new ChartUiState()))
                Check(e.Rect.X >= 0 && e.Rect.Right <= SheetLayout.Width && e.Rect.Y >= 0 && e.Rect.Top <= SheetLayout.Height, "Track inspector element outside sheet");

            chart.Select(chart.NavigatorFixes[0].Id, false);
            foreach (var e in SheetLayout.Build(chart, new ChartUiState()))
                Check(e.Rect.X >= 0 && e.Rect.Right <= SheetLayout.Width && e.Rect.Y >= 0 && e.Rect.Top <= SheetLayout.Height, "Fix inspector element outside sheet");
        }

        private static void ImageDecodingChecks()
        {
            // 1x1 24-bit red BMP
            var bmp = new byte[58];
            bmp[0] = (byte)'B'; bmp[1] = (byte)'M';
            bmp[2] = 58; bmp[10] = 54; bmp[14] = 40;
            bmp[18] = 1; bmp[22] = 1; bmp[26] = 1; bmp[28] = 24;
            bmp[54] = 0; bmp[55] = 0; bmp[56] = 255; // BGR = (0,0,255) -> red
            Check(ArtAsset.CanImport(bmp), "BMP header rejected");
            Check(ImageDecoder.TryDecodeBmp(bmp, out var bmpRgba, out int bw, out int bh) && bw == 1 && bh == 1, "BMP decode failed");
            Check(bmpRgba[0] == 255 && bmpRgba[1] == 0 && bmpRgba[2] == 0 && bmpRgba[3] == 255, "BMP pixel mismatch");

            // 1x1 transparent GIF89a
            var gif = Convert.FromBase64String("R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7");
            Check(ArtAsset.CanImport(gif), "GIF header rejected");
            Check(ImageDecoder.TryDecodeGif(gif, out var gifRgba, out int gw, out int gh) && gw == 1 && gh == 1, "GIF decode failed");
            Check(gifRgba[3] == 0, "GIF transparency lost");

            // Oversized GIF rejected before decode
            var hugeGif = (byte[])gif.Clone();
            hugeGif[6] = 0x28; hugeGif[7] = 0x23; // 9000 px wide
            Check(!ArtAsset.CanImport(hugeGif), "oversized GIF header accepted");

            // 1x1 lossless VP8L WebP
            var webp = Convert.FromBase64String("UklGRh4AAABXRUJQVlA4TBEAAAAvAAAAAAfQ//73v/+BiOh/AAA=");
            Check(ArtAsset.CanImport(webp), "WebP VP8L header rejected");
            if (OperatingSystem.IsWindows())
            {
                Check(ImageDecoder.TryDecodeRgba(webp, out var webpRgba, out int ww, out int wh) && ww == 1 && wh == 1 && webpRgba.Length == 4, "Windows WIC WebP decode failed");
            }

            // Folder parsing
            var parsed = ImageDecoder.ParseFolders("  \"C:\\Art\" | D:\\More | C:\\Art ");
            Check(parsed.Count == 2 && parsed[0] == "C:\\Art" && parsed[1] == "D:\\More", "folder parsing failed");
        }

        private static void ToolInkAndSearchChecks()
        {
            var chart = new ChartData();
            var ui = new ChartUiState { Tool = "art" };
            var elements = SheetLayout.Build(chart, ui);
            foreach (var e in elements)
                if (e.Action != null && e.Action.StartsWith("tool:", StringComparison.Ordinal))
                    Check(e.Ink == Ink.Text, "tool button " + e.Action + " used non-Text ink " + e.Ink);
            var search = elements.First(e => e.Action == "field:items-search");
            Check(search.Placeholder == "Search...", "Chart items search placeholder was '" + search.Placeholder + "'");

            // Capital city names beat nearby regular islands even when the regular island is listed first.
            var labels = new List<SheetLayout.Label>
            {
                new SheetLayout.Label { Id = "sunspire", Name = true, Faint = false, Rank = 2, Box = new SheetRect(100, 100, 120, 34) },
                new SheetLayout.Label { Id = "fort-aestrin", Name = true, Faint = false, Rank = 0, Box = new SheetRect(110, 100, 140, 34) }
            };
            var kept = SheetLayout.VisibleLabels(labels);
            Check(kept.Contains("fort-aestrin") && !kept.Contains("sunspire"), "capital city name was blocked by regular island");
        }

        private static void PinnedArtworkStaysOnView()
        {
            const string png = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=";
            var chart = new ChartData();
            var map = MapOf(chart);
            var asset = ArtAsset.Read("a", png);
            var art = new ChartArt { Asset = asset, Name = "Rose", Width = 100, Fixed = true, ScreenX = 0.85, ScreenY = 0.9 };
            chart.Place(art);

            art.SheetCenter(chart, map, out double x0, out double y0);
            chart.Pan(400, -300);
            art.SheetCenter(chart, map, out double x1, out double y1);
            Check(Math.Abs(x1 - x0) < 1e-6 && Math.Abs(y1 - y0) < 1e-6, "pinned artwork drifted when panning");
            Check(chart.Hits(map, x1, y1).Contains(art.Id), "pinned artwork could not be clicked after panning");

            chart.MoveSelected(map, -map.W * 0.1, map.H * 0.05);
            Check(Math.Abs(art.ScreenX - 0.75) < 1e-6 && Math.Abs(art.ScreenY - 0.85) < 1e-6, "dragging pinned artwork did not update screen position");

            var loc = chart.AddLocation(10, 20);
            chart.Fit(map);
            Check(Math.Abs(chart.ViewLon - 10) < 1e-3 && Math.Abs(chart.ViewLat - 20) < 1e-3, "Fit was pulled away by pinned artwork");

            var reloaded = ChartData.FromJson(chart.ToJson());
            var restored = reloaded.Art.First(a => !a.IsStroke);
            Check(restored.Fixed && Math.Abs(restored.ScreenX - 0.75) < 1e-5 && Math.Abs(restored.ScreenY - 0.85) < 1e-5, "pinned artwork coordinates did not survive reload");
        }

        private static void UndoKeepsLiveVoyagePositions()
        {
            var chart = new ChartData();
            chart.AddManualTrackPoint(10, 20);
            Check(chart.Track.Count == 1, "expected 1 manual track position");

            var carry = new VoyageCarry();
            var live1 = ChartVoyage.ReadVoyageRecorder("{\"type\":\"position\",\"day\":12,\"hour\":7.25,\"lat\":20.5,\"lon\":10.5}", carry, latestGame: false);
            ChartVoyage.ApplyToChart(chart, live1, firstRun: false);
            Check(chart.Track.Count == 2, "expected 2 positions after first live update");

            Check(chart.Undo(), "undo returned false");
            Check(chart.Track.Count == 1 && chart.Track[0].Source == "voyage", "undo erased live Voyage Recorder position (count=" + chart.Track.Count + ")");

            var live2 = ChartVoyage.ReadVoyageRecorder("{\"type\":\"position\",\"day\":12,\"hour\":7.5,\"lat\":21.0,\"lon\":11.0}", carry, latestGame: false);
            ChartVoyage.ApplyToChart(chart, live2, firstRun: false);
            Check(chart.Track.Count == 2, "expected 2 live positions after second live update (count=" + chart.Track.Count + ")");

            Check(chart.Redo(), "redo returned false");
            Check(chart.Track.Count == 3, "expected 3 positions after redo (count=" + chart.Track.Count + ")");
        }

        private static void GameIdAndSyncOptInPersist()
        {
            var storeA = LoadedStore();
            var storeB = LoadedStore();
            Check(!string.IsNullOrEmpty(storeA.GameId) && !string.IsNullOrEmpty(storeB.GameId), "missing generated gameId");
            Check(storeA.GameId != storeB.GameId, "two new saves shared the same gameId");

            storeA.GetOrCreate(10).AddLocation(10, 30);
            storeA.GetOrCreate(20).AddLocation(12, 32);
            storeA.SetSynced(10, true);
            Check(storeA.IsSynced(10) && !storeA.IsSynced(20), "sync opt-in state did not match");
            Check(storeA.ChartKey(10) == "game:" + storeA.GameId + ":10", "unexpected ChartKey");

            var modData = new Dictionary<string, string>();
            storeA.WriteTo(modData);
            var reloaded = LoadedStore(modData[ChartStore.Key]);
            Check(reloaded.GameId == storeA.GameId, "gameId changed across reload");
            Check(reloaded.IsSynced(10) && !reloaded.IsSynced(20), "sync opt-in did not persist");

            // Legacy v1 saves without gameId or sync flags load cleanly and receive a new gameId.
            string legacy = "{\"version\":1,\"charts\":[{\"item\":5,\"chart\":{}}]}";
            var fromLegacy = LoadedStore(legacy);
            Check(fromLegacy.Get(5) != null, "legacy chart failed to load");
            Check(!string.IsNullOrEmpty(fromLegacy.GameId), "legacy save did not receive a gameId");
            Check(!fromLegacy.IsSynced(5), "legacy chart defaulted to synced");
        }

        // The fixtures were written by the released code. Chartroom at Sea 0.5.7 saved a chart whose areas all start at
        // 30°N 10°E heading east, at 140 miles: "hand" (Chronos) and "halved" (Albacore Town) placed by hand one degree
        // east where their ports are, "nowhere" naming no port, and a recorded mission to Gold Rock City (the game's
        // miles, two degrees east at 50%). 0.7.0 at 50% then saved it after the player halved "halved" by hand and added
        // "added" (Old Ankh Town) from the mission screen at 70 game miles. 0.7.2 loaded that and saved it.
        private static readonly Dictionary<string, GeoPoint> FixturePorts = new Dictionary<string, GeoPoint>
        {
            [IslandCatalog.NormalizeName("Chronos")] = new GeoPoint(30, 11),
            [IslandCatalog.NormalizeName("Albacore Town")] = new GeoPoint(30, 11),
            [IslandCatalog.NormalizeName("Old Ankh Town")] = new GeoPoint(30, 11),
            [IslandCatalog.NormalizeName("Gold Rock City")] = new GeoPoint(30, 12)
        };

        private static GeoPoint? FixturePort(string name) =>
            name != null && FixturePorts.TryGetValue(IslandCatalog.NormalizeName(name), out var at) ? at : (GeoPoint?)null;

        private static ChartData CheckedFixture(string file)
        {
            var chart = LoadedStore(System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "fixtures", file))).Get(7);
            chart.CheckDrawnSearches(FixturePort);
            return chart;
        }

        private static void ReleasedSaveSearchesComeBack()
        {
            double before = ChartData.ClockPercent;
            try
            {
                foreach (double clock in new[] { 50.0, 100, 25 })
                foreach (string file in new[] { "save-0.7.0-timescale50.json", "save-0.7.2-timescale50.json" })
                {
                    ChartData.ClockPercent = clock;
                    var chart = CheckedFixture(file);
                    for (int load = 1; load <= 2; load++)
                    {
                        string Where(string id) { var c = ChartGeometry.SearchCentre(chart.Searches.First(x => x.Id == id)); return c.Lat.ToString("0.###") + "°N " + c.Lon.ToString("0.###") + "°E"; }
                        foreach (string id in new[] { "hand", "halved", "added", "nowhere" })
                            Check(Where(id) == "30°N 11°E", file + ": \"" + id + "\" is at " + Where(id) + ", not 30°N 11°E, at " + clock + "%, on load " + load);
                        Check(Where("recorded") == "30°N 12°E", file + ": the recorded mission is at " + Where("recorded") + ", on load " + load);
                        Check(Math.Abs(chart.Features.First(x => x.Id == "area").RangeNm / ChartData.MilesPerDegree - 10.0 / 70) < 1e-9, file + ": the rough area changed size at " + clock + "%, on load " + load);
                        // Saved and loaded again (checked once only, even with no port to go by).
                        chart = LoadedStore(SaveOf(chart)).Get(7);
                        Check(chart.CheckDrawnSearches(name => null) == 0, file + ": the search areas were checked twice");
                    }
                }
                // A synced edit from desktop leaves the chart checked.
                var synced = CheckedFixture("save-0.7.2-timescale50.json");
                ChartSync.ApplyOps(synced, new List<object> { new Dictionary<string, object> { ["op"] = "field", ["chartId"] = "c", ["key"] = "name", ["value"] = "Renamed", ["base"] = null } });
                Check(synced.SearchesChecked && synced.CheckDrawnSearches(FixturePort) == 0, "a synced edit undid the check");
                // At the normal clock the same places read the normal clock's miles.
                ChartData.ClockPercent = 100;
                var normal = CheckedFixture("save-0.7.2-timescale50.json");
                Check(normal.Searches.First(x => x.Id == "added").DistanceNm == 140 && normal.Searches.First(x => x.Id == "hand").DistanceNm == 140 && normal.SearchesChecked, "a 0.7.2 chart loaded at 100% does not read 100% miles");
            }
            finally { ChartData.ClockPercent = before; }
        }

        // Dixit's map (from their log): Gold Rock City at 36.88°N 18.75°E, Chronos at 41.66°N 17.57°E, Happy Bay at
        // 31.54°N 22.88°E. Missions to them read at 100% are 700 and 936 miles; at 50% they are half that. One more is
        // read by Voyage Recorder 0.5.1, which notes the clock.
        private static void RecordedMissionsFollowTheirClock()
        {
            double before = ChartData.ClockPercent;
            try
            {
                ChartData.ClockPercent = 50;
                var ports = new Dictionary<string, GeoPoint>
                {
                    [IslandCatalog.NormalizeName("Chronos")] = new GeoPoint(41.66, 17.57),
                    [IslandCatalog.NormalizeName("Happy Bay")] = new GeoPoint(31.54, 22.88),
                    [IslandCatalog.NormalizeName("Gold Rock City")] = new GeoPoint(36.88, 18.75),
                    [IslandCatalog.NormalizeName("Fish Island")] = new GeoPoint(37.71, 19.60)
                };
                GeoPoint? Port(string name) => name != null && ports.TryGetValue(IslandCatalog.NormalizeName(name), out var at) ? at : (GeoPoint?)null;
                string Mission(string dest, double heading, double miles, string clock) =>
                    "{\"type\":\"mission\",\"day\":1,\"hour\":8,\"origin\":\"Gold Rock City\",\"originLat\":36.88,\"originLon\":18.75,\"destination\":\"" + dest +
                    "\",\"heading\":" + heading + ",\"points\":16,\"miles\":" + miles + clock + "}";
                string log = string.Join("\n", new[]
                {
                    "{\"type\":\"header\",\"format\":\"voyage-recorder\",\"version\":1,\"mod\":\"0.5.0\",\"slot\":1}",
                    "{\"type\":\"session\",\"day\":1,\"hour\":7.0,\"game\":\"dixit\",\"world\":{\"kind\":\"vanilla\"}}",
                    Mission("Chronos", 337.5, 700, ""),
                    Mission("Happy Bay", 135, 936, ""),
                    Mission("Gold Rock City", 0, 280, ",\"clock\":100"),
                    // Read at 50% already: stays.
                    Mission("Fish Island", 45, 83, "")
                });
                var chart = new ChartData();
                ChartVoyage.ApplyToChart(chart, ChartVoyage.ReadVoyageRecorder(log, new VoyageCarry(), latestGame: true), firstRun: true);
                double Off(string label) { var c = ChartGeometry.SearchCentre(chart.Searches.First(x => x.Label == label)); var p = Port(label).Value; return Math.Sqrt(Math.Pow(c.Lat - p.Lat, 2) + Math.Pow(c.Lon - p.Lon, 2)); }
                // Noted clock: placed right away, 280 miles at 100% being 140 at 50%, two degrees north.
                var noted = chart.Searches.First(x => x.Label == "Gold Rock City");
                Check(noted.DistanceNm == 140, "a mission read at 100% kept " + noted.DistanceNm + " miles at 50%");
                for (int load = 1; load <= 2; load++)
                {
                    chart = LoadedStore(SaveOf(chart)).Get(7);
                    chart.CheckDrawnSearches(Port);
                    Check(chart.Searches.First(x => x.Label == "Fish Island").DistanceNm == 83, "a mission read at 50% was moved on load " + load);
                    foreach (string label in new[] { "Chronos", "Happy Bay", "Fish Island" })
                        Check(Off(label) < 1, label + " is " + Off(label).ToString("0.0") + "° from its port on load " + load);
                    Check(chart.Searches.First(x => x.Label == "Gold Rock City").DistanceNm == 140, "the mission with a noted clock was changed on load " + load);
                }
                // Checked once, and switching to the normal clock afterwards moves nothing.
                ChartData.ClockPercent = 100;
                Check(chart.CheckDrawnSearches(Port) == 0, "a recorded mission was checked twice");
                foreach (string label in new[] { "Chronos", "Happy Bay", "Fish Island" })
                    Check(Off(label) < 1, label + " is " + Off(label).ToString("0.0") + "° from its port after the clock went to 100%");
                Check(Math.Abs(chart.Searches.First(x => x.Label == "Chronos").DistanceNm - 700) < 1, "Chronos does not read the normal clock's miles");
            }
            finally { ChartData.ClockPercent = before; }
        }

        // Where everything clock-dependent on a chart is, in degrees: search centres, circle radii and DR legs.
        private static List<double> Places(ChartData chart)
        {
            var at = new List<double>();
            foreach (var s in chart.Searches) { var c = ChartGeometry.SearchCentre(s); at.Add(c.Lat); at.Add(c.Lon); }
            foreach (var f in chart.Features) at.Add(f.RangeNm / ChartData.MilesPerDegree);
            foreach (var d in chart.DrPositions) { at.Add(d.SigmaNm / ChartData.MilesPerDegree); at.Add(d.SpeedKn * d.Hours / ChartData.MilesPerDegree); }
            return at;
        }

        private static bool SamePlaces(List<double> a, List<double> b) =>
            a.Count == b.Count && a.Zip(b, (x, y) => Math.Abs(x - y)).All(gap => gap < 1e-6);

        // One of every distance kind, the clock switched mid-play, between saves and on import, in every order:
        // nothing may move, and Undo puts an area back where it was. Knots never change.
        private static void ClockChangeMovesNothing()
        {
            double before = ChartData.ClockPercent;
            try
            {
                var clocks = new[] { 100.0, 50, 25, 200, 100, 200, 25, 50, 100 };
                for (int path = 0; path < 3; path++)
                {
                    ChartData.ClockPercent = 100;
                    var chart = new ChartData();
                    chart.Searches.Add(new ChartSearch { Id = "hand", Lat = 30, Lon = 10, Bearing = 90, DistanceNm = 140, Label = "Chronos" });
                    chart.Searches.Add(new ChartSearch { Id = "recorded", Lat = 30, Lon = 10, Bearing = 0, DistanceNm = 280, Label = "Happy Bay",
                        Extra = new Dictionary<string, object> { ["recorded"] = true, ["clock"] = 100.0 } });
                    chart.Features.Add(new ChartFeature { Id = "area", Lat = 31, Lon = 11, RangeNm = 14 });
                    chart.DrPositions.Add(new ChartDr { Id = "dr", Lat = 31, Lon = 12, SigmaNm = 7, SpeedKn = 6, Hours = 3, Course = 90 });
                    // Recorded with no clock noted (desktop drops the note when it edits one): follows like the rest.
                    chart.Searches.Add(new ChartSearch { Id = "stripped", Lat = 30, Lon = 10, Bearing = 180, DistanceNm = 70, Label = "Nowhere",
                        Extra = new Dictionary<string, object> { ["recorded"] = true } });
                    chart.Record();
                    chart.Searches[0].DistanceNm = 70;
                    var start = Places(chart);
                    chart.Undo();
                    var undone = Places(chart);
                    chart.Redo();
                    foreach (double clock in clocks)
                    {
                        ChartData.ClockPercent = clock;
                        if (path == 0) chart.FollowClock();
                        else if (path == 1) { chart = LoadedStore(SaveOf(chart)).Get(7); chart.CheckDrawnSearches(name => null); }
                        else chart = ChartData.ReadPortable(chart.Portable(false, "Shared"), false);
                        string how = new[] { "mid-play", "after a reload", "after an import" }[path] + " at " + clock + "%";
                        Check(SamePlaces(Places(chart), start), "something moved " + how);
                        Check(chart.SpeedKn == 6 && chart.DrPositions[0].SpeedKn == 6, "a speed in knots changed " + how);
                        if (path == 0)
                        {
                            chart.Undo();
                            Check(SamePlaces(Places(chart), undone), "Undo put an area somewhere else " + how);
                            chart.Redo();
                        }
                    }
                }
                // An imported chart's Undo, after a clock change, brings back the old chart where it was.
                ChartData.ClockPercent = 50;
                var kept = new ChartData();
                kept.Features.Add(new ChartFeature { Id = "area", Lat = 31, Lon = 11, RangeNm = 7 });
                var keptPlaces = Places(kept);
                var shared = new ChartData();
                shared.Searches.Add(new ChartSearch { Id = "s", Lat = 30, Lon = 10, Bearing = 90, DistanceNm = 70 });
                kept.ImportChart(shared);
                ChartData.ClockPercent = 200;
                kept.FollowClock();
                kept.Undo();
                Check(SamePlaces(Places(kept), keptPlaces), "Undo of an import after a clock change put the old chart somewhere else");

                // A save made at 50% and loaded at 100%: a mission Voyage Recorder adds before the check runs is
                // placed once, in today's miles.
                ChartData.ClockPercent = 50;
                var early = new ChartData();
                early.Features.Add(new ChartFeature { Id = "area", Lat = 31, Lon = 11, RangeNm = 7 });
                ChartData.ClockPercent = 100;
                var reloaded = LoadedStore(SaveOf(early)).Get(7);
                string log = string.Join("\n", new[]
                {
                    "{\"type\":\"header\",\"format\":\"voyage-recorder\",\"version\":1,\"mod\":\"0.5.1\",\"slot\":1}",
                    "{\"type\":\"session\",\"day\":1,\"hour\":7.0,\"game\":\"early\",\"world\":{\"kind\":\"vanilla\"}}",
                    "{\"type\":\"mission\",\"day\":1,\"hour\":8,\"origin\":\"Here\",\"originLat\":0,\"originLon\":0,\"destination\":\"There\",\"heading\":90,\"points\":16,\"miles\":140,\"clock\":100}"
                });
                ChartVoyage.ApplyToChart(reloaded, ChartVoyage.ReadVoyageRecorder(log, new VoyageCarry(), latestGame: true), firstRun: true);
                reloaded.CheckDrawnSearches(name => null);
                var there = ChartGeometry.SearchCentre(reloaded.Searches.First(x => x.Label == "There"));
                Check(Math.Abs(there.Lon - 1) < 1e-6, "a mission added while the save loaded is at " + there.Lon + "° instead of 1°");
                Check(Math.Abs(reloaded.Features[0].RangeNm / ChartData.MilesPerDegree - 7.0 / 70) < 1e-9, "a rough area changed size across the load");

                // The next save says which clock its miles are in.
                ChartData.ClockPercent = 50;
                var saved = new ChartData();
                ChartData.ClockPercent = 100;
                saved.FollowClock();
                Check(saved.ToJson().Num("clockPercent") == 100, "a chart's clock did not follow the game");
            }
            finally { ChartData.ClockPercent = before; }
        }

        // The save text of a store holding one chart as item 7.
        private static string SaveOf(ChartData chart)
        {
            var json = SimpleJson.ParseObject(LoadedStore().Serialize());
            json["charts"] = new List<object> { new Dictionary<string, object> { ["item"] = 7, ["chart"] = chart.ToJson() } };
            return SimpleJson.Stringify(json);
        }

        private static void DesktopCopyInGameMiles()
        {
            double before = ChartData.ClockPercent;
            try
            {
                ChartData.ClockPercent = 50;
                string dir = System.IO.Path.Combine(AppContext.BaseDirectory, "fixtures");
                var chart = CheckedFixture("save-0.7.0-timescale50.json");
                var workspace = SimpleJson.ParseObject(System.IO.File.ReadAllText(System.IO.Path.Combine(dir, "desktop-workspace-0.17.9-timescale50.json")));
                var desktop = (Dictionary<string, object>)workspace.Arr("charts")[0];
                desktop["clockPercent"] = 100.0;
                desktop.Remove("view"); desktop.Remove("layers");
                desktop["name"] = "Desktop edits";
                var shadow = ChartSync.TakeDesktopCopy(chart, desktop);
                Check(chart.Extra.Str("name") == "Desktop edits", "desktop edits were ignored");
                var reloaded = LoadedStore(SaveOf(chart)).Get(7);
                Check(reloaded.Searches.First(x => x.Id == "recorded").Extra.ContainsKey("clock"), "recorded distance left for a second correction");
                Check(reloaded.CheckDrawnSearches(FixturePort) == 0, "desktop choice moved an area on reload");
                Check(chart.Searches.First(x => x.Id == "hand").DistanceNm == 70, "desktop's copy moved the game's hand-placed area");
                Check(shadow.Version != chart.SyncVersion, "the game's chart is not sent back");
                // What desktop holds once it takes the game's ops. A field the game leaves out is not sent as empty,
                // which desktop would read as a new name ("Uncharted Sea") and a difference next time.
                var ops = ChartSync.Diff(shadow, "c", chart);
                var gameJson = chart.ToJson();
                Check(!ops.OfType<Dictionary<string, object>>().Any(op => op.Str("op") == "field" && !gameJson.ContainsKey(op.Str("key"))), "the game sent desktop an empty field it never saved");
                ChartSync.ApplyOpsToJson(desktop, ops);
                var hand = desktop.Arr("searches").OfType<Dictionary<string, object>>().First(x => x.Str("id") == "hand");
                Check(hand.Num("distanceNm") == 70 && desktop.Num("clockPercent") == 50, "desktop still has " + hand.Num("distanceNm") + " miles at " + desktop.Num("clockPercent") + "%");
            }
            finally { ChartData.ClockPercent = before; }
        }

        private static void DesktopClockCorrected()
        {
            double before = ChartData.ClockPercent;
            try
            {
                ChartData.ClockPercent = 50;
                var chart = new ChartData();
                chart.AddLocation(10, 30);
                var clockOp = new List<object>
                {
                    new Dictionary<string, object> { ["op"] = "field", ["chartId"] = "game:test:1", ["key"] = "clockPercent", ["value"] = 100.0, ["base"] = 50.0 }
                };
                Check(ChartSync.ApplyOps(chart, clockOp), "ApplyOps ignored the clock op");
                var shadow = ChartSync.ShadowAfterDesktop(chart, clockOp);
                Check(SendsGameClock(shadow, chart), "desktop's 100% clock op was not answered with the game's 50%");

                var desktopChart = new ChartData().ToJson();
                desktopChart["clockPercent"] = 100.0;
                shadow = ChartSync.TakeDesktopCopy(chart, desktopChart);
                Check(SendsGameClock(shadow, chart), "desktop's 100% chart was not answered with the game's 50%");

                // Desktop already on the game's clock: nothing to send back.
                clockOp = new List<object>
                {
                    new Dictionary<string, object> { ["op"] = "field", ["chartId"] = "game:test:1", ["key"] = "clockPercent", ["value"] = 50.0, ["base"] = 100.0 }
                };
                ChartSync.ApplyOps(chart, clockOp);
                shadow = ChartSync.ShadowAfterDesktop(chart, clockOp);
                Check(shadow.Version == chart.SyncVersion || ChartSync.Diff(shadow, "game:test:1", chart).Count == 0, "a matching clock was sent again");
            }
            finally { ChartData.ClockPercent = before; }
        }

        // What DesktopSync sends next: nothing unless the chart moved on from the shadow.
        private static bool SendsGameClock(ChartSync.ChartShadow shadow, ChartData chart)
        {
            if (shadow.Version == chart.SyncVersion) return false;
            return ChartSync.Diff(shadow, "game:test:1", chart).OfType<Dictionary<string, object>>()
                .Any(op => op.Str("op") == "field" && op.Str("key") == "clockPercent" && op["value"] is double clock && clock == 50);
        }

        private static void ChartSyncRoundTripAndUndoSafety()
        {
            const string png = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=";
            var chart = new ChartData();
            chart.Pan(250, -120);
            chart.Layers["grid"] = false;
            double savedLon = chart.ViewLon, savedLat = chart.ViewLat, savedZoom = chart.Zoom;

            // Local edit #1 (undoable)
            var localLoc = chart.AddLocation(10, 30);
            localLoc.Name = "Local isle";

            var shadow = ChartSync.CreateShadow(chart);
            var secondLoc = chart.AddLocation(12, 32);
            secondLoc.Name = "Second isle";
            var outOps = ChartSync.Diff(shadow, "game:test:1", chart);
            Check(outOps.Count == 1, "expected 1 diff op for new location, got " + outOps.Count);

            // Incoming desktop op adds a note; must not clobber local view/layers and must survive Undo!
            var incomingOps = new List<object>
            {
                new Dictionary<string, object>
                {
                    ["op"] = "put",
                    ["chartId"] = "game:test:1",
                    ["list"] = "notes",
                    ["item"] = new Dictionary<string, object>
                    {
                        ["id"] = "note-desktop-1",
                        ["lat"] = 31.0,
                        ["lon"] = 11.0,
                        ["name"] = "Desktop note",
                        ["text"] = "Added from PC",
                        ["day"] = "",
                        ["time"] = ""
                    },
                    ["base"] = null,
                    ["after"] = null
                }
            };
            Check(ChartSync.ApplyOps(chart, incomingOps), "ApplyOps returned false");
            Check(chart.Notes.Count == 1 && chart.Notes[0].Id == "note-desktop-1", "desktop note missing");
            Check(Math.Abs(chart.ViewLon - savedLon) < 1e-9 && Math.Abs(chart.ViewLat - savedLat) < 1e-9 && Math.Abs(chart.Zoom - savedZoom) < 1e-9, "view changed on incoming op");
            Check(!chart.Layer("grid"), "layers changed on incoming op");

            // Undoing local edit #2 must remove Second isle while keeping Desktop note!
            Check(chart.Undo(), "undo failed");
            Check(chart.Features.Count == 1 && chart.Features[0].Id == localLoc.Id, "undo did not revert local location");
            Check(chart.Notes.Count == 1 && chart.Notes[0].Id == "note-desktop-1", "undo erased desktop note");

            // Asset deduplication omits PNG for known asset IDs.
            var asset = ArtAsset.Read("asset-1", png);
            chart.Place(new ChartArt { Asset = asset, Name = "Rose", Width = 64 });
            var payload = ChartSync.BuildChartPayload(chart, new HashSet<string> { "asset-1" });
            var assets = payload.Arr("imageAssets");
            Check(assets != null && assets.Count == 1 && ((Dictionary<string, object>)assets[0]).Str("png") == "", "known asset PNG was not omitted");

            // The chosen chart replaces editable content, retaining the local view.
            var desktopChart = new ChartData();
            desktopChart.AddLocation(15, 35).Name = "Desktop replacement";
            var incomplete = desktopChart.ToJson();
            incomplete.Remove("artwork");
            Check(ChartSync.TakeDesktopCopy(chart, incomplete) == null && chart.Features.Single().Id == localLoc.Id && chart.Art.Count > 0,
                "incomplete desktop replacement overwrote the parchment");
            ChartSync.TakeDesktopCopy(chart, desktopChart.ToJson());
            Check(chart.Features.Count == 1 && chart.Features[0].Name == "Desktop replacement" && Math.Abs(chart.ViewLon - savedLon) < 1e-9, "desktop replacement or local view lost");

            Check(chart.Undo() && chart.Features.Single().Id == localLoc.Id && chart.Art.Count > 0, "undo lost the replaced chart");
            Check(chart.Redo() && chart.Features.Single().Name == "Desktop replacement", "redo lost the chosen chart");

            // Multi-stroke sync: incoming stroke op preserves existing strokes and round-trips pressures.
            var stroke1 = new ChartArt { Id = "stroke-1", Lat = 10, Lon = 20, Style = "fountain", Width = 4, BaseZoom = 30, Points = new double[] { 0, 0, 1, 1 }, Pressures = new double[] { 0.3, 0.9 } };
            chart.Art.Add(stroke1);
            var incomingStroke = new List<object>
            {
                new Dictionary<string, object>
                {
                    ["op"] = "put",
                    ["chartId"] = "game:test:1",
                    ["list"] = "strokes",
                    ["item"] = new Dictionary<string, object>
                    {
                        ["id"] = "stroke-2", ["lat"] = 11.0, ["lon"] = 21.0, ["brush"] = "round",
                        ["color"] = "#337bc7", ["width"] = 5.0, ["opacity"] = 100.0, ["baseZoom"] = 30.0,
                        ["points"] = new List<object> { 0.0, 0.0, 0.5, 0.5 },
                        ["pressures"] = new List<object> { 0.2, 0.8 }
                    }
                }
            };
            Check(ChartSync.ApplyOps(chart, incomingStroke), "ApplyOps failed for incoming stroke");
            int strokeCount = 0;
            ChartArt syncedS2 = null;
            foreach (var a in chart.Art) if (a.IsStroke) { strokeCount++; if (a.Id == "stroke-2") syncedS2 = a; }
            Check(strokeCount == 2, "existing stroke was dropped when incoming stroke applied (count=" + strokeCount + ")");
            Check(syncedS2?.Pressures != null && syncedS2.Pressures.Count == 2 && Math.Abs(syncedS2.Pressures[1] - 0.8) < 1e-6, "stroke pressures did not round-trip");

            // Sync menu fits on the sheet and uses the updated wording.
            var ui = new ChartUiState { OpenMenu = "Sync", DesktopSynced = true, DesktopSyncStatus = "Connected", MapMenu = true };
            var elems = SheetLayout.Build(chart, ui);
            Check(elems.Exists(e => e.Text == "Sync with desktop app"), "Sync menu checkbox label mismatch");
            Check(elems.Exists(e => e.Text == "Connected"), "Sync menu status text mismatch");
            foreach (var e in elems)
                Check(e.Rect.X >= 0 && e.Rect.Y >= 0 && e.Rect.Right <= SheetLayout.Width && e.Rect.Top <= SheetLayout.Height, "Sync menu element overflowed sheet");
        }

        private static void RealismHideTogglesWork()
        {
            var chart = new ChartData();
            var loc = chart.AddLocation(10, 20);
            loc.Name = "Test Isle";
            chart.AddRoutePoint(10, 20);
            chart.AddRoutePoint(11, 21);
            chart.Select(loc.Id, false);
            var ui = new ChartUiState();
            try
            {
                SheetLayout.HideCoordinates = true;
                SheetLayout.HideTimeReadouts = true;
                SheetLayout.HideDistances = true;
                var elems = SheetLayout.Build(chart, ui);
                Check(!elems.Exists(e => e.Text == "Latitude" || e.Text == "Longitude"), "coordinates were not hidden");
                Check(!elems.Exists(e => e.Text == "Passage" || e.Text == "Speed kn"), "route time readouts were not hidden");
                Check(!elems.Exists(e => e.Text != null && e.Text.EndsWith(" nm")), "route distance readout was not hidden");
                // Measure line inspector hides distance when HideDistances is on, while keeping bearing visible.
                chart.Measure = new ChartMeasure { Id = "m1", Lat = 10, Lon = 20, EndLat = 11, EndLon = 21 };
                chart.Select("m1", false);
                var mElems = SheetLayout.Build(chart, ui);
                Check(!mElems.Exists(e => e.Text != null && e.Text.StartsWith("Distance")), "measure distance was not hidden");
                Check(mElems.Exists(e => e.Text != null && e.Text.StartsWith("Bearing")), "measure bearing should remain visible");
                // Follow live confirmation overlay fits on the sheet.
                var fElems = SheetLayout.Build(chart, new ChartUiState { FollowConfirmOpen = true });
                Check(fElems.Exists(e => e.Text == "Import previous") && fElems.Exists(e => e.Text == "Start from now") && fElems.Exists(e => e.Text == "Cancel"), "Follow live confirm buttons missing");
                foreach (var e in fElems)
                    Check(e.Rect.X >= 0 && e.Rect.Y >= 0 && e.Rect.Right <= SheetLayout.Width && e.Rect.Top <= SheetLayout.Height, "Follow live confirm overflowed sheet");
                foreach (var e in elems)
                    Check(e.Rect.X >= 0 && e.Rect.Y >= 0 && e.Rect.Right <= SheetLayout.Width && e.Rect.Top <= SheetLayout.Height, "hidden-info layout overflowed sheet");
            }
            finally
            {
                SheetLayout.HideCoordinates = false;
                SheetLayout.HideTimeReadouts = false;
                SheetLayout.HideDistances = false;
            }
        }

        private static void WindsAndClimatePanelWork()
        {
            // Trade winds (vanilla and Border Expander).
            var aestrin = ChartWinds.TradeWindAt(38, 0, false);
            Check(aestrin.HasValue && aestrin.Value.Zone == "aestrin", "expected aestrin wind north of 33N");
            Check(!ChartWinds.TradeWindAt(10, 0, false).HasValue, "vanilla should have no trade wind at 10N");
            var south = ChartWinds.TradeWindAt(10, 0, true);
            Check(south.HasValue && south.Value.Zone == "southEasterly", "Border Expander should have southEasterly wind at 10N");

            // Climate winds model & seasons.
            var settings = new ChartWinds.ClimateSettings { YearLength = 92, MaxWindSpeed = 22 };
            Check(!ChartWinds.ClimateWind(10, 0, 0, settings).HasValue, "Climate wind should be null outside its box");
            var cWind = ChartWinds.ClimateWind(36, 5, 0, settings);
            Check(cWind.HasValue && (Math.Abs(cWind.Value.East) > 0.01 || Math.Abs(cWind.Value.North) > 0.01), "Climate wind missing inside box");
            Check(ChartWinds.StrongestClimateWind(settings) > 1.0, "strongest Climate wind should be positive");
            var winter = ChartWinds.SeasonAt(0, 92);
            var summer = ChartWinds.SeasonAt(46, 92);
            Check(winter.Label == "Winter" && winter.SeasonDay == 1 && winter.SeasonLength == 23, "unexpected 92-day winter start");
            Check(summer.Label == "Summer" && summer.SeasonDay == 1, "unexpected 92-day summer start");
            var spring365 = ChartWinds.SeasonAt(81, 365);
            Check(spring365.Label == "Spring" && spring365.SeasonDay == 1, "unexpected 365-day spring start");

            // climateDay round-trips through JSON and Map menu shows the wind layers.
            var chart = new ChartData { ClimateDay = 52 };
            chart.Layers["climateWinds"] = true;
            var reloaded = ChartData.FromJson(chart.ToJson());
            Check(reloaded.ClimateDay == 52, "ClimateDay did not round-trip");
            Check(ChartWinds.ClimateWindsDay(reloaded) == 52, "ClimateWindsDay did not return explicit day");

            bool prevEnabled = ChartMap.Enabled;
            try
            {
                ChartMap.Enabled = true;
                var mapMenu = SheetLayout.Build(reloaded, new ChartUiState { MapMenu = true, OpenMenu = "Map" });
                Check(mapMenu.Exists(e => e.Action == "layer:tradeWinds"), "Trade winds missing from Map menu");
                Check(mapMenu.Exists(e => e.Action == "layer:expandedWinds"), "Border Expander winds missing from Map menu");
                Check(mapMenu.Exists(e => e.Action == "layer:climateWinds"), "Climate winds missing from Map menu");
                Check(mapMenu.Exists(e => e.Action == "climate-day"), "Climate winds slider overlay missing");
                Check(mapMenu.Exists(e => e.Kind == SheetElement.Kinds.ClimateRamp), "Climate winds key ramp missing");
                foreach (var e in mapMenu)
                    Check(e.Rect.X >= 0 && e.Rect.Y >= 0 && e.Rect.Right <= SheetLayout.Width && e.Rect.Top <= SheetLayout.Height, "Climate winds overlay overflowed sheet");

                ChartWinds.RealisticSkiesCalendar = true;
                var ui = new ChartUiState { MapMenu = true };
                foreach (var (day, label) in new[] { (0, "Autumn"), (23, "Winter"), (46, "Spring"), (69, "Summer"), (92, "Autumn") })
                {
                    reloaded.ClimateDay = day;
                    Check(SheetLayout.Build(reloaded, ui).Exists(e => e.Text == $"Day {day % 92} · {label} 1/23"),
                        $"Realistic Skies panel season on day {day}");
                    int season = ChartData.WindSeason(day * 24, 92, out float blend);
                    Check(ChartData.Seasons[season] == label && blend == -0.5f, $"Recorded wind season on day {day}");
                }
                reloaded.ClimateDay = 81;
                reloaded.Recording = new Dictionary<string, object> { ["climate"] = new Dictionary<string, object> { ["yearLength"] = 365.0 } };
                Check(SheetLayout.Build(reloaded, ui).Exists(e => e.Text == "Day 81 · Spring 1/91"), "365-day panel must keep Climate dates");
                Check(ChartData.WindSeason(80.5 * 24, 365, out float middle) == 2 && middle == 0, "Realistic Skies midsummer wind colour");
            }
            finally
            {
                ChartWinds.RealisticSkiesCalendar = false;
                ChartMap.Enabled = prevEnabled;
            }
        }

        private static void QuestionMenuAndTutorialWork()
        {
            var chart = new ChartData();
            var menu = SheetLayout.Build(chart, new ChartUiState { MapMenu = true, OpenMenu = "?" });
            Check(menu.Exists(e => e.Action == "menu:?"), "? menu button missing");
            Check(menu.Exists(e => e.Action == "tutorial-start"), "Tutorial entry missing from ? menu");
            Check(menu.Exists(e => e.Action == "controls-open"), "Controls entry missing from ? menu");

            var welcome = SheetLayout.Build(chart, new ChartUiState { TutorialWelcome = true });
            Check(welcome.Exists(e => e.Action == "tutorial-start") && welcome.Exists(e => e.Action == "tutorial-dismiss"), "Welcome buttons missing");
            foreach (var e in welcome)
                Check(e.Rect.X >= 0 && e.Rect.Y >= 0 && e.Rect.Right <= SheetLayout.Width && e.Rect.Top <= SheetLayout.Height, "Welcome overlay overflowed sheet");

            var controls = SheetLayout.Build(chart, new ChartUiState { ControlsOpen = true });
            Check(controls.Exists(e => e.Action == "controls-close"), "Controls close button missing");
            foreach (var e in controls)
                Check(e.Rect.X >= 0 && e.Rect.Y >= 0 && e.Rect.Right <= SheetLayout.Width && e.Rect.Top <= SheetLayout.Height, "Controls overlay overflowed sheet");

            for (int step = 0; step < SheetLayout.TutorialStepCount; step++)
            {
                var elems = SheetLayout.Build(chart, new ChartUiState { MapMenu = true, TutorialStep = step });
                Check(elems.Exists(e => e.Action == "tutorial-next") && elems.Exists(e => e.Action == "tutorial-skip"), "Tutorial nav buttons missing on step " + step);
                foreach (var e in elems)
                    Check(e.Rect.X >= 0 && e.Rect.Y >= 0 && e.Rect.Right <= SheetLayout.Width && e.Rect.Top <= SheetLayout.Height, "Tutorial step " + step + " overflowed sheet");
                // Dim backdrop must pass clicks through to underlying controls while the card itself still hits.
                var nextBtn = elems.First(e => e.Action == "tutorial-next");
                Check(SheetLayout.Hit(elems, nextBtn.Rect.CenterX, nextBtn.Rect.CenterY)?.Action == "tutorial-next", "Tutorial Next button did not hit on step " + step);
            }
            // On step 1 (Tools panel spotlighted), clicking the map's open area (under the dim band) must not be blocked by PassThrough.
            var step1 = SheetLayout.Build(chart, new ChartUiState { TutorialStep = 1 });
            var map = SheetLayout.Map(chart);
            Check(!SheetLayout.OnInterface(step1, map.CenterX, map.Y + 40), "Tutorial dim backdrop blocked map clicks");
        }

        private static void SeamlessBlendChecks()
        {
            const int size = 64;
            var rgba = new byte[size * size * 4];
            double origR = 0;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int o = (y * size + x) * 4;
                    // Strong diagonal gradient + wave that would produce harsh seams without blending.
                    byte r = (byte)Math.Clamp(70 + x * 2 + y, 0, 255);
                    byte g = (byte)Math.Clamp(110 + x + y * 2, 0, 255);
                    byte b = (byte)Math.Clamp(140 + (int)(20 * Math.Sin(x * 0.25)) + y, 0, 255);
                    rgba[o] = r; rgba[o + 1] = g; rgba[o + 2] = b; rgba[o + 3] = 255;
                    origR += r;
                }
            }
            origR /= size * size;

            double rawH = EdgeDiff(rgba, size, horizontal: true);
            double rawV = EdgeDiff(rgba, size, horizontal: false);

            SeamlessBlend.Apply(rgba, size);

            double hDiff = EdgeDiff(rgba, size, horizontal: true);
            double vDiff = EdgeDiff(rgba, size, horizontal: false);
            double outR = 0;
            for (int i = 0; i < size * size; i++) outR += rgba[i * 4];
            outR /= size * size;

            Check(hDiff < rawH * 0.05 && hDiff < 4.0, "horizontal seam step too large: " + hDiff + " (raw " + rawH + ")");
            Check(vDiff < rawV * 0.05 && vDiff < 4.0, "vertical seam step too large: " + vDiff + " (raw " + rawV + ")");
            Check(Math.Abs(outR - origR) < 4.0, "mean red shifted too much: " + outR + " vs " + origR);

            // Watercolor finish adds subtle organic variation while remaining deterministic and border-continuous.
            var flat = new byte[size * size * 4];
            for (int i = 0; i < size * size; i++)
            {
                int o = i * 4;
                flat[o] = 74; flat[o + 1] = 122; flat[o + 2] = 156; flat[o + 3] = 255;
            }
            var copy = (byte[])flat.Clone();
            SeamlessBlend.ApplyWatercolorFinish(flat, size, 194);
            SeamlessBlend.ApplyWatercolorFinish(copy, size, 194);
            Check(flat.SequenceEqual(copy), "watercolor finish is not deterministic");
            int minB = 255, maxB = 0;
            for (int i = 0; i < size * size; i++)
            {
                byte b = flat[i * 4 + 2];
                if (b < minB) minB = b;
                if (b > maxB) maxB = b;
            }
            Check(maxB - minB >= 12, "watercolor finish produced too little variation: " + (maxB - minB));
            Check(EdgeDiff(flat, size, horizontal: true) < 4.0 && EdgeDiff(flat, size, horizontal: false) < 4.0, "watercolor finish broke edge continuity");

            // Weathered closed cutout discards pixels outside the ragged border while keeping the center opaque.
            var weathered = SeamlessBlend.UpscaleBilinear(flat, size, size * 2);
            SeamlessBlend.ApplyWeatheredCutout(weathered, size * 2, 194, 210, 184, 168);
            Check(weathered[3] == 0, "corner pixel was not cut out");
            int bigCenter = (((size) * (size * 2)) + size) * 4;
            Check(weathered[bigCenter + 3] == 255, "center pixel was not kept opaque");
        }

        private static double EdgeDiff(byte[] rgba, int size, bool horizontal)
        {
            double diff = 0;
            for (int i = 0; i < size; i++)
            {
                int a = horizontal ? (i * size) * 4 : i * 4;
                int b = horizontal ? (i * size + (size - 1)) * 4 : ((size - 1) * size + i) * 4;
                diff += Math.Abs(rgba[a] - rgba[b]) + Math.Abs(rgba[a + 1] - rgba[b + 1]) + Math.Abs(rgba[a + 2] - rgba[b + 2]);
            }
            return diff / (size * 3.0);
        }
    }
}
