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
            Run("a saved chart reloads exactly", SavedChartReloads);
            Run("loading an older save rolls the chart back", OlderSaveRollsBack);
            Run("an empty store leaves no mod data behind", EmptyStoreRemovesKey);
            Run("unreadable chart data is left untouched", UnreadableDataIsKept);
            Run("an unsold parchment has no chart", UnsoldHasNoChart);
            Run("zooming keeps the point under the pointer", ZoomKeepsPoint);
            Run("dragging moves the map with the pointer", PanFollowsPointer);
            Run("clicking a location finds it", HitFindsLocation);
            Run("undo and redo step through changes", UndoRedo);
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
            Console.WriteLine(failures == 0 ? "All tests passed." : failures + " test(s) failed.");
            return failures == 0 ? 0 : 1;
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
                Check(Math.Abs(eastwind.Lon - 0.21702) < 1e-4 && Math.Abs(eastwind.Lat - 40.91555) < 1e-4, "Eastwind is not where the game puts it");
                Check(!shown.Any(p => p.Island.Secret) && !shown.Any(p => p.Island.LayerKey != null), "secret or mod islands showed without their switches");
                chart.Layers["secretIslands"] = chart.Layers["modHuelva"] = true;
                shown = ChartMap.Islands(chart);
                Check(shown.Any(p => p.Island.Secret) && shown.Any(p => p.Island.Id == "age-of-exploration/huelva"), "secret islands or Huelva missing with their switches on");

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
    }
}
