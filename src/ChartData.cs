using System;
using System.Collections.Generic;

namespace ChartroomAtSea
{
    /// <summary>A rectangle on the sheet, in sheet pixels with the origin at the bottom left.</summary>
    internal struct SheetRect
    {
        public float X, Y, W, H;
        public SheetRect(float x, float y, float w, float h) { X = x; Y = y; W = w; H = h; }
        public float CenterX => X + W / 2;
        public float CenterY => Y + H / 2;
        public float Top => Y + H;
        public float Right => X + W;
        public bool Contains(double x, double y) => x >= X && x <= X + W && y >= Y && y <= Y + H;
    }

    /// <summary>
    /// Anything on the chart, with desktop Chartroom's fields of the same names. Extra holds the fields desktop
    /// writes that this mod does not use, so they come back unchanged when the chart is saved.
    /// </summary>
    internal abstract class ChartItem
    {
        public string Id;
        public double Lat, Lon;
        public bool Locked;
        public Dictionary<string, object> Extra;

        /// <summary>
        /// Kept in the chart items list's hidden group; the chart still shows it. Desktop's field, held in Extra so
        /// every kind saves it. Clones share Extra, so it is replaced, never changed in place.
        /// </summary>
        public bool Unlisted
        {
            get => Extra != null && Extra.TryGetValue("unlisted", out var value) && value is bool on && on;
            set
            {
                if (value == Unlisted) return;
                var extra = Extra == null ? new Dictionary<string, object>() : new Dictionary<string, object>(Extra);
                if (value) extra["unlisted"] = true;
                else extra.Remove("unlisted");
                Extra = extra;
            }
        }

        public GeoPoint At => new GeoPoint(Lat, Lon);
        public virtual ChartItem Clone() => (ChartItem)MemberwiseClone();
    }

    /// <summary>A charted location: a place, an encounter (with an icon) or a rough area (with a radius).</summary>
    internal sealed class ChartFeature : ChartItem
    {
        public string Name = "New location", Notes = "", Day = "", Time = "";
        public string IslandId;
        public bool ShowIsland = true, ShowName = true;
        /// <summary>The boats marked at this place, in the order they were added. Replaced, never changed in place.</summary>
        public string[] BoatIds = new string[0];
        /// <summary>A rough area's radius; 0 for a place.</summary>
        public double RangeNm;
        /// <summary>What was seen there, from <see cref="ChartIcons"/>; null for a plain mark.</summary>
        public string Icon;
        /// <summary>tiny, small, normal or large; null follows the default.</summary>
        public string Size;

        public bool IsArea => RangeNm > 0;
        public bool IsEncounter => Icon != null && !IsArea;
        public ChartFeature Copy() => (ChartFeature)Clone();
    }

    /// <summary>Desktop Chartroom's measure line: one per chart, kept until deleted or measured again.</summary>
    internal class ChartMeasure : ChartItem
    {
        public double EndLat, EndLon;
        public ChartMeasure Copy() => (ChartMeasure)Clone();
    }

    /// <summary>A measure line kept on the chart in red, blue or green (desktop's segments).</summary>
    internal sealed class ChartLine : ChartMeasure
    {
        public string Color = ChartData.Colors[0];
    }

    /// <summary>A waypoint of the route being plotted, or of a saved route.</summary>
    internal sealed class ChartRoutePoint : ChartItem
    {
        public string Name = "", Notes = "", Day = "", Time = "";
    }

    /// <summary>A route put aside with Save route. It stays editable and owns its waypoints.</summary>
    internal sealed class ChartSavedRoute : ChartItem
    {
        public string Name = "Saved route", CreatedAt = "";
        public bool Hidden;
        public List<ChartRoutePoint> Points = new List<ChartRoutePoint>();

        public override ChartItem Clone()
        {
            var copy = (ChartSavedRoute)MemberwiseClone();
            copy.Points = Points.ConvertAll(p => (ChartRoutePoint)p.Clone());
            return copy;
        }
    }

    /// <summary>A wind indicator: an arrow pointing where the wind blows toward.</summary>
    internal sealed class ChartWind : ChartItem
    {
        public double Bearing;
        public string Label = "", Day = "", Time = "";
    }

    /// <summary>A search area: "about 120 nm SSE" from where it was given.</summary>
    internal sealed class ChartSearch : ChartItem
    {
        public double Bearing, DistanceNm, SpreadDeg = ChartGeometry.DefaultSpreadDeg, TolerancePct = ChartGeometry.DefaultTolerancePct;
        public string Label = "", IslandId;
        public bool ShowIsland = true;
        public string[] BoatIds = new string[0];
        /// <summary>The mark or waypoint it was drawn from, which its origin follows: kind and id, or null.</summary>
        public string AnchorKind, AnchorId;
    }

    /// <summary>A note about a place.</summary>
    internal sealed class ChartNote : ChartItem
    {
        public string Name = "", Text = "", Day = "", Time = "", Size;
        /// <summary>red, blue or green, as kept lines are; null is plain ink.</summary>
        public string Color;
    }

    /// <summary>A dead reckoning position: where course, speed and hours sailed put the boat from its start.</summary>
    internal sealed class ChartDr : ChartItem
    {
        public double? T;
        public double SigmaNm, Course, SpeedKn, Hours, Percent;
        public string Label = "", CreatedAt = "";
        public double FromLat, FromLon;
        public string FromLabel = "";
    }

    /// <summary>
    /// One parchment's chart. Field names follow desktop Chartroom's chart format so charts move between the apps;
    /// anything desktop keeps that this mod does not show is carried along untouched. Selection and undo history
    /// belong to the open chart and are not saved.
    /// </summary>
    internal sealed partial class ChartData
    {
        public const double MinZoom = 6, MaxZoom = 20000;
        /// <summary>Sailwind's miles to a degree at the normal game clock, as desktop Chartroom counts them.</summary>
        public const double NormalMilesPerDegree = 140;
        public const double MinClockPercent = 1, MaxClockPercent = 1000;
        /// <summary>
        /// The game clock as a percentage of normal, set from the running game (the TimeScale mod changes it). A mile
        /// is what a 1 knot boat covers in a game hour, so a slower clock makes miles shorter: at 50%, 70 to a degree.
        /// It is saved as the chart's clockPercent so desktop Chartroom counts the same miles.
        /// </summary>
        public static double ClockPercent = 100;
        public static double MilesPerDegree => NormalMilesPerDegree * ClockPercent / 100;
        private const int UndoLimit = 10;

        // Opens on the archipelagos, about the size the game's own charts show.
        public double ViewLat = 36, ViewLon = 15, Zoom = 30;
        public bool LeftOpen = true, RightOpen = true;
        public List<ChartFeature> Features = new List<ChartFeature>();
        public ChartMeasure Measure;
        public List<ChartLine> Lines = new List<ChartLine>();
        public double MeasureSpeedKn = 6;
        /// <summary>Desktop's kept line colours, in its order.</summary>
        public static readonly string[] Colors = { "red", "blue", "green" };
        public List<ChartRoutePoint> Route = new List<ChartRoutePoint>();
        public List<ChartSavedRoute> SavedRoutes = new List<ChartSavedRoute>();
        public List<ChartWind> Winds = new List<ChartWind>();
        public List<ChartSearch> Searches = new List<ChartSearch>();
        public List<ChartArt> Art = new List<ChartArt>();
        public List<ChartNote> Notes = new List<ChartNote>();
        public List<ChartDr> DrPositions = new List<ChartDr>();
        public double DrPercent = 10;
        /// <summary>Whether 0.7.2 rescaled this chart's hand-placed search areas, and whether they have been checked
        /// against their ports since (<see cref="CheckDrawnSearches"/>). A new chart has nothing to check.</summary>
        internal bool SearchesKept = true, SearchesChecked = true;
        /// <summary>The game clock this chart's miles are in (<see cref="FollowClock"/>), saved as its clockPercent.</summary>
        internal double MilesClock = ClockPercent;
        // The clock the chart's miles were in when it was read, for the areas still waiting for their check.
        private double loadedClock = ClockPercent;
        // The game clock the chart was saved at, if it says: a chart from before 0.7.0 kept no game clock, and its
        // recorded missions kept Voyage Recorder's miles as they were read.
        private double? savedGameClock;
        // Read from a save and not yet checked: its doubtful areas wait for CheckDrawnSearches.
        private bool checkDue;
        private const double MaxDrHours = 1000;
        /// <summary>The route's planning speed (desktop's chart speedKn).</summary>
        public double SpeedKn = 6;
        /// <summary>Day of the year chosen on the Climate winds slider; null follows the latest recorded day.</summary>
        public int? ClimateDay;
        /// <summary>The View menu's layers, by desktop Chartroom's layer names; unknown ones are kept as they came.</summary>
        public readonly Dictionary<string, bool> Layers = DefaultLayers();
        /// <summary>Desktop's chart fields this mod does not use (tracks, kept lines, recording, ...), kept as they came.</summary>
        public Dictionary<string, object> Extra = new Dictionary<string, object>();

        /// <summary>Selected item ids, the primary (shown in the inspector) last.</summary>
        public readonly List<string> Selection = new List<string>();
        /// <summary>Monotonic counter bumped whenever synced chart content mutates, avoiding idle diff allocations.</summary>
        internal int SyncVersion;
        internal void MarkSyncedDirty() => SyncVersion++;

        internal sealed class State
        {
            public List<ChartFeature> Features;
            public ChartMeasure Measure;
            public List<ChartLine> Lines;
            public List<ChartRoutePoint> Route;
            public List<ChartSavedRoute> SavedRoutes;
            public List<ChartWind> Winds;
            public List<ChartSearch> Searches;
            public List<ChartArt> Art;
            public List<ChartNote> Notes;
            public List<ChartDr> DrPositions;
            public List<ChartTrackPoint> Track;
            public List<ChartNavigatorFix> NavigatorFixes;
            public List<ChartNavigatorLeg> NavigatorTrack;
            public List<ChartVisit> Visits;
            public Dictionary<string, object> Recording;
            public double DrPercent;
            public ChartData Replacement;
        }
        private readonly List<State> undo = new List<State>(), redo = new List<State>();

        public static readonly string[] LayerNames =
        {
            "locations", "locationIslands", "encounters", "routes", "routeDistances", "savedRoutes", "measure", "redLines", "blueLines", "greenLines", "areas", "areaIslands",
            "searches", "searchLines", "searchIslands", "deadReckoning", "notes", "drawings", "artwork", "winds", "grid", "chartBorder", "labels", "boats", "islands"
        };

        private static Dictionary<string, bool> DefaultLayers()
        {
            var layers = new Dictionary<string, bool>();
            layers["searchRedundantAreas"] = false;
            foreach (var name in LayerNames) layers[name] = true;
            foreach (var name in ChartVoyage.DefaultOnLayers) layers[name] = true;
            foreach (var name in ChartVoyage.DefaultOffLayers) layers[name] = false;
            foreach (var name in ChartMap.Layers) layers[name] = false; // the Map menu starts with nothing revealed
            return layers;
        }

        public bool Layer(string name) => !Layers.TryGetValue(name, out bool shown) || shown;

        // --- Finding items

        public ChartFeature Find(string id)
        {
            if (id == null) return null;
            foreach (var feature in Features)
                if (feature.Id == id) return feature;
            return null;
        }

        /// <summary>Every item on the chart, saved routes before their own waypoints.</summary>
        public IEnumerable<ChartItem> AllItems()
        {
            foreach (var item in Features) yield return item;
            foreach (var item in Route) yield return item;
            foreach (var route in SavedRoutes)
            {
                yield return route;
                foreach (var point in route.Points) yield return point;
            }
            if (Measure != null) yield return Measure;
            foreach (var item in Lines) yield return item;
            foreach (var item in Winds) yield return item;
            foreach (var item in Searches) yield return item;
            foreach (var item in Art) yield return item;
            foreach (var item in Notes) yield return item;
            foreach (var item in DrPositions) yield return item;
            foreach (var item in Track) yield return item;
            foreach (var item in NavigatorFixes) yield return item;
            foreach (var item in NavigatorTrack) yield return item;
        }

        public ChartItem Item(string id)
        {
            if (id == null) return null;
            foreach (var item in AllItems())
                if (item.Id == id) return item;
            return null;
        }

        /// <summary>Desktop's kind for an item: feature, route, saved-point, saved-route, measure, wind, search, note or dr.</summary>
        public string KindOf(ChartItem item)
        {
            switch (item)
            {
                case ChartFeature _: return "feature";
                case ChartRoutePoint point: return Route.Contains(point) ? "route" : "saved-point";
                case ChartSavedRoute _: return "saved-route";
                case ChartLine _: return "line";
                case ChartMeasure _: return "measure";
                case ChartWind _: return "wind";
                case ChartSearch _: return "search";
                case ChartArt a: return a.IsStroke ? "stroke" : "art";
                case ChartNote _: return "note";
                case ChartDr _: return "dr";
                case ChartTrackPoint _: return "track";
                case ChartNavigatorFix _: return "fix";
                case ChartNavigatorLeg _: return "leg";
                default: return null;
            }
        }

        public ChartSavedRoute SavedRouteOf(ChartRoutePoint point) => SavedRoutes.Find(route => route.Points.Contains(point));

        public string PrimaryId => Selection.Count > 0 ? Selection[Selection.Count - 1] : null;
        public ChartItem PrimaryItem => Item(PrimaryId);
        /// <summary>The selected location, when it is the item shown in the inspector.</summary>
        public ChartFeature Primary => Find(PrimaryId);
        /// <summary>The measure line, when it is the item shown in the inspector.</summary>
        public ChartMeasure PrimaryMeasure => PrimaryItem as ChartMeasure;
        public bool IsSelected(string id) => Selection.Contains(id);
        private bool Exists(string id) => Item(id) != null;

        /// <summary>A saved route is locked when all of its waypoints are.</summary>
        private bool IsLocked(ChartItem item) =>
            item is ChartSavedRoute route ? route.Points.TrueForAll(p => p.Locked) : item != null && item.Locked;

        public bool IsItemLocked(string id) => IsLocked(Item(id));

        /// <summary>DR positions, navigator fixes and their track stay where they were recorded: pressing one pans instead of moving it.</summary>
        public bool IsImmovable(string id) => Item(id) is ChartDr || Item(id) is ChartNavigatorFix || Item(id) is ChartNavigatorLeg;

        public void Select(string id, bool additive)
        {
            if (!additive) Selection.Clear();
            if (id == null) return;
            bool remove = additive && Selection.Contains(id);
            if (Item(id) is ChartArt stroke && stroke.GroupId != null)
                foreach (var part in Art)
                    if (part.GroupId == stroke.GroupId && part.Id != id)
                    {
                        Selection.Remove(part.Id);
                        if (!remove) Selection.Add(part.Id);
                    }
            if (remove) { Selection.Remove(id); return; }
            Selection.Add(id);
        }

        /// <summary>Whether a shown item is drawn and clickable. Hidden items stay listed under Chart items.</summary>
        public bool Shown(ChartItem item)
        {
            switch (item)
            {
                case ChartFeature f: return f.IsArea ? Layer("areas") : f.IsEncounter ? Layer("encounters") : Layer("locations");
                case ChartRoutePoint p: return Layer("routes") && (Route.Contains(p) || SavedRouteShown(SavedRouteOf(p)));
                case ChartSavedRoute r: return SavedRouteShown(r);
                case ChartLine l: return Layer("measure") && Layer(l.Color + "Lines");
                case ChartMeasure _: return Layer("measure");
                case ChartWind _: return Layer("winds");
                case ChartSearch s: return Layer("searches") && !(IsRecorded(s) && ChartMap.Reveals(this, s));
                case ChartArt a: return Layer(a.Layer);
                case ChartNote _: return Layer("notes");
                case ChartDr _: return Layer("deadReckoning");
                case ChartTrackPoint p: return TrackPointVisible(p);
                case ChartNavigatorFix f: return !f.Hidden && Layer("track") && Layer("navigatorFixes") && RecentFix(f);
                case ChartNavigatorLeg _: return Layer("track") && Layer("navigatorTrack");
                default: return false;
            }
        }

        private bool SavedRouteShown(ChartSavedRoute route) => route != null && !route.Hidden && Layer("routes") && Layer("savedRoutes");

        /// <summary>Turns a layer back on when a new item of its kind is added, so the item is never invisible.</summary>
        public void Reveal(ChartItem item)
        {
            switch (item)
            {
                case ChartFeature f: Layers[f.IsArea ? "areas" : f.IsEncounter ? "encounters" : "locations"] = true; break;
                case ChartRoutePoint p: Layers["routes"] = true; if (!Route.Contains(p)) Layers["savedRoutes"] = true; break;
                case ChartLine l: Layers["measure"] = Layers[l.Color + "Lines"] = true; break;
                case ChartMeasure _: Layers["measure"] = true; break;
                case ChartWind _: Layers["winds"] = true; break;
                case ChartSearch _: Layers["searches"] = true; break;
                case ChartArt a: Layers[a.Layer] = true; break;
                case ChartNote _: Layers["notes"] = true; break;
                case ChartDr _: Layers["deadReckoning"] = true; break;
                case ChartTrackPoint _: Layers["track"] = true; break;
                case ChartNavigatorFix _: Layers["track"] = Layers["navigatorFixes"] = true; break;
                case ChartNavigatorLeg _: Layers["track"] = Layers["navigatorTrack"] = true; break;
            }
        }

        // --- Undo: every change to the chart's items is recorded first, so Undo puts the items back as they were.

        /// <summary>Call before changing items.</summary>
        public void Record() => Record(Snapshot());

        private void Record(State snapshot)
        {
            SyncVersion++;
            undo.Add(snapshot);
            if (undo.Count > UndoLimit) undo.RemoveAt(0);
            redo.Clear();
        }

        public bool CanUndo => undo.Count > 0;
        public bool CanRedo => redo.Count > 0;
        public bool Undo() { bool ok = Swap(undo, redo); if (ok) SyncVersion++; return ok; }
        public bool Redo() { bool ok = Swap(redo, undo); if (ok) SyncVersion++; return ok; }

        /// <summary>Applies an outside live change (such as Voyage Recorder) to every undo/redo snapshot so Undo never erases live data.</summary>
        internal void ApplyToHistory(Action<State> mutate)
        {
            // An imported parchment has independent history on each side of the replacement.
            for (int i = undo.Count-1; i >= 0 && undo[i].Replacement == null; i--) mutate(undo[i]);
            for (int i = redo.Count-1; i >= 0 && redo[i].Replacement == null; i--) mutate(redo[i]);
        }

        internal void ReplaceSyncedContent(ChartData chosen)
        {
            Record(new State { Replacement = FullSnapshot() });
            CopySyncedFrom(chosen);
            MilesClock = chosen.MilesClock;
            // Desktop omits the game's migration marker. These distances are already converted.
            foreach (var search in Searches)
                if (IsRecorded(search)) search.Extra["clock"] = MilesClock;
            Selection.Clear();
        }

        /// <summary>Replaces all synced chart content from <paramref name="source"/> while keeping local view, panels, and layers intact.</summary>
        internal void CopySyncedFrom(ChartData source)
        {
            Features = CloneAll(source.Features);
            Measure = (ChartMeasure)source.Measure?.Clone();
            Lines = CloneAll(source.Lines);
            Route = CloneAll(source.Route);
            SavedRoutes = CloneAll(source.SavedRoutes);
            Winds = CloneAll(source.Winds);
            Searches = CloneAll(source.Searches);
            Art = CloneAll(source.Art);
            Notes = CloneAll(source.Notes);
            DrPositions = CloneAll(source.DrPositions);
            Track = CloneAll(source.Track);
            NavigatorFixes = CloneAll(source.NavigatorFixes);
            Comparisons = new List<ChartComparison>(source.Comparisons);
            NavigatorTrack = CloneAll(source.NavigatorTrack);
            Visits = new List<ChartVisit>(source.Visits);
            DismissedNotes = new List<string>(source.DismissedNotes);
            DismissedFixes = new List<string>(source.DismissedFixes);
            Recording = source.Recording;
            CompareStartId = source.CompareStartId;
            MeasureSpeedKn = source.MeasureSpeedKn;
            SpeedKn = source.SpeedKn;
            DrPercent = source.DrPercent;
            Extra = new Dictionary<string, object>(source.Extra);
            FollowAnchors();
            RefreshGroups();
            SyncVersion++;
        }

        // Desktop writes the public position fields. Keep the local log match across
        // edits of the same id, including changes applied to undo history.
        internal void PreserveReadings(List<ChartTrackPoint> previous)
        {
            var byId = new Dictionary<string, ChartTrackPoint>();
            foreach (var p in previous) if (p.Source == "voyage") byId[p.Id] = p;
            foreach (var p in Track)
                if (byId.TryGetValue(p.Id, out var old) && (old.Extra?.Obj("recordedPosition") != null ||
                    old.T != p.T || old.Lat != p.Lat || old.Lon != p.Lon)) p.RememberReading(old);
        }

        /// <summary>Applies incoming desktop/phone ops to every undo/redo snapshot so undoing a local edit never reverts external changes.</summary>
        internal void ApplyExternalOpsToHistory(List<object> ops)
        {
            ApplyToHistory(s =>
            {
                var temp = new ChartData
                {
                    Features = CloneAll(s.Features),
                    Measure = (ChartMeasure)s.Measure?.Clone(),
                    Lines = CloneAll(s.Lines),
                    Route = CloneAll(s.Route),
                    SavedRoutes = CloneAll(s.SavedRoutes),
                    Winds = CloneAll(s.Winds),
                    Searches = CloneAll(s.Searches),
                    Art = CloneAll(s.Art),
                    Notes = CloneAll(s.Notes),
                    DrPositions = CloneAll(s.DrPositions),
                    Track = CloneAll(s.Track),
                    NavigatorFixes = CloneAll(s.NavigatorFixes),
                    NavigatorTrack = CloneAll(s.NavigatorTrack),
                    Visits = new List<ChartVisit>(s.Visits), Recording = s.Recording,
                    DrPercent = s.DrPercent,
                    Extra = new Dictionary<string, object>(Extra)
                };
                var json = temp.ToJson();
                if (!ChartSync.ApplyOpsToJson(json, ops)) return;
                var updated = FromJson(json);
                updated.PreserveReadings(s.Track);
                s.Features = CloneAll(updated.Features);
                s.Measure = (ChartMeasure)updated.Measure?.Clone();
                s.Lines = CloneAll(updated.Lines);
                s.Route = CloneAll(updated.Route);
                s.SavedRoutes = CloneAll(updated.SavedRoutes);
                s.Winds = CloneAll(updated.Winds);
                s.Searches = CloneAll(updated.Searches);
                s.Art = CloneAll(updated.Art);
                s.Notes = CloneAll(updated.Notes);
                s.DrPositions = CloneAll(updated.DrPositions);
                s.Track = CloneAll(updated.Track);
                s.NavigatorFixes = CloneAll(updated.NavigatorFixes);
                s.NavigatorTrack = CloneAll(updated.NavigatorTrack);
                s.Visits = updated.Visits;
                s.Recording = updated.Recording;
                s.DrPercent = updated.DrPercent;
            });
        }

        private bool Swap(List<State> from, List<State> to)
        {
            if (from.Count == 0) return false;
            var state = from[from.Count - 1];
            to.Add(state.Replacement == null ? Snapshot() : new State { Replacement = FullSnapshot() });
            from.RemoveAt(from.Count - 1);
            if (state.Replacement != null)
            {
                ReplaceContent(state.Replacement);
                return true;
            }
            Features = CloneAll(state.Features);
            Measure = (ChartMeasure)state.Measure?.Clone();
            Lines = CloneAll(state.Lines);
            Route = CloneAll(state.Route);
            SavedRoutes = CloneAll(state.SavedRoutes);
            Winds = CloneAll(state.Winds);
            Searches = CloneAll(state.Searches);
            Art = CloneAll(state.Art);
            Notes = CloneAll(state.Notes);
            DrPositions = CloneAll(state.DrPositions);
            Track = CloneAll(state.Track);
            NavigatorFixes = CloneAll(state.NavigatorFixes);
            NavigatorTrack = CloneAll(state.NavigatorTrack);
            Visits = new List<ChartVisit>(state.Visits);
            Recording = state.Recording;
            DrPercent = state.DrPercent;
            RefreshGroups();
            return true;
        }

        private static List<T> CloneAll<T>(List<T> items) where T : ChartItem => items.ConvertAll(item => (T)item.Clone());

        private State Snapshot() => new State
        {
            Features = CloneAll(Features), Measure = (ChartMeasure)Measure?.Clone(), Lines = CloneAll(Lines), Route = CloneAll(Route),
            SavedRoutes = CloneAll(SavedRoutes), Winds = CloneAll(Winds), Searches = CloneAll(Searches),
            Art = CloneAll(Art), Notes = CloneAll(Notes), DrPositions = CloneAll(DrPositions),
            NavigatorTrack = CloneAll(NavigatorTrack),
            Visits = new List<ChartVisit>(Visits), Recording = Recording,
            Track = CloneAll(Track), NavigatorFixes = CloneAll(NavigatorFixes), DrPercent = DrPercent
        };

        // --- Adding items

        public static string NewId(string prefix) => prefix + "-" + Guid.NewGuid().ToString("N").Substring(0, 12);

        public ChartFeature AddLocation(double lon, double lat) => AddFeature(new ChartFeature(), lon, lat);

        /// <summary>Adds a location, encounter or rough area, selected, as one undoable change.</summary>
        public ChartFeature AddFeature(ChartFeature feature, double lon, double lat)
        {
            Record();
            feature.Id = NewId("feature");
            feature.Lat = Clamp(lat, -90, 90);
            feature.Lon = Clamp(lon, -180, 180);
            Features.Add(feature);
            Reveal(feature);
            Select(feature.Id, false);
            return feature;
        }

        /// <summary>Desktop's Keep as a chart line: the measure line becomes a kept line, so the next measurement no longer replaces it.</summary>
        public ChartLine KeepMeasure()
        {
            if (Measure == null) return null;
            Record();
            var line = new ChartLine { Id = NewId("line"), Lat = Measure.Lat, Lon = Measure.Lon, EndLat = Measure.EndLat, EndLon = Measure.EndLon, Locked = Measure.Locked };
            Measure = null;
            Lines.Add(line);
            Reveal(line);
            Select(line.Id, false);
            return line;
        }

        /// <summary>A new measurement replaces the last one and is selected, so Delete removes it.</summary>
        public ChartMeasure SetMeasure(double lon, double lat, double endLon, double endLat)
        {
            Record();
            Measure = new ChartMeasure
            {
                Id = NewId("measure"),
                Lon = Clamp(lon, -180, 180), Lat = Clamp(lat, -90, 90),
                EndLon = Clamp(endLon, -180, 180), EndLat = Clamp(endLat, -90, 90)
            };
            Reveal(Measure);
            Select(Measure.Id, false);
            return Measure;
        }

        /// <summary>Adds a waypoint to the active route, or to the end of a saved route being extended.</summary>
        public ChartRoutePoint AddRoutePoint(double lon, double lat, ChartSavedRoute extending = null)
        {
            Record();
            var point = new ChartRoutePoint { Id = NewId("route"), Lat = Clamp(lat, -90, 90), Lon = Clamp(lon, -180, 180) };
            if (extending != null && SavedRoutes.Contains(extending))
            {
                extending.Points.Add(point);
                extending.Hidden = false;
            }
            else Route.Add(point);
            Reveal(point);
            Select(point.Id, false);
            return point;
        }

        /// <summary>Save route: the active route's waypoints, ids and all, move into a saved route of their own.</summary>
        public ChartSavedRoute SaveRoute(string createdAt)
        {
            if (Route.Count == 0) return null;
            Record();
            var saved = new ChartSavedRoute { Id = NewId("saved-route"), Name = "Route " + (SavedRoutes.Count + 1), CreatedAt = createdAt, Points = Route };
            SavedRoutes.Add(saved);
            foreach (var search in Searches)
                if (search.AnchorKind == "route" && saved.Points.Exists(p => p.Id == search.AnchorId)) search.AnchorKind = "saved-point";
            Route = new List<ChartRoutePoint>();
            Layers["savedRoutes"] = true;
            return saved;
        }

        public void ClearRoute()
        {
            if (Route.Count == 0) return;
            Record();
            Route = new List<ChartRoutePoint>();
            FollowAnchors();
            Selection.RemoveAll(id => !Exists(id));
        }

        public ChartWind AddWind(double lon, double lat, double bearing)
        {
            Record();
            var wind = new ChartWind { Id = NewId("wind"), Lat = Clamp(lat, -90, 90), Lon = Clamp(lon, -180, 180), Bearing = ChartGeometry.Normalize(bearing) };
            Winds.Add(wind);
            Reveal(wind);
            Select(wind.Id, false);
            return wind;
        }

        public ChartSearch AddSearch(ChartSearch search)
        {
            Record();
            search.Id = NewId("search");
            Searches.Add(search);
            Reveal(search);
            Select(search.Id, false);
            return search;
        }

        public ChartNote AddNote(double lon, double lat)
        {
            Record();
            var note = new ChartNote { Id = NewId("note"), Lat = Clamp(lat, -90, 90), Lon = Clamp(lon, -180, 180) };
            Notes.Add(note);
            Reveal(note);
            Select(note.Id, false);
            return note;
        }

        public ChartDr AddDr(ChartDr position)
        {
            Record();
            position.Id = NewId("dr");
            DrPositions.Add(position);
            DrPercent = position.Percent;
            Reveal(position);
            Select(position.Id, false);
            return position;
        }

        // --- Changing items

        /// <summary>Deletes the selected items that are not locked.</summary>
        public void DeleteSelected()
        {
            var doomed = Selection.FindAll(id => Exists(id) && (!IsItemLocked(id) || Item(id) is ChartNavigatorFix || Item(id) is ChartNavigatorLeg));
            if (doomed.Count == 0) return;
            Record();
            foreach (var note in Notes)
                if (doomed.Contains(note.Id) && note.Extra != null && note.Extra.TryGetValue("recorderId", out var rid) && rid is string rs && !DismissedNotes.Contains(rs))
                    DismissedNotes.Add(rs);
            foreach (var fix in NavigatorFixes)
                if (doomed.Contains(fix.Id) && !DismissedFixes.Contains(fix.Key))
                    DismissedFixes.Add(fix.Key);
            foreach (var leg in NavigatorTrack)
                if (doomed.Contains(leg.Id) && !DismissedFixes.Contains(leg.Id))
                    DismissedFixes.Add(leg.Id);
            Features.RemoveAll(i => doomed.Contains(i.Id));
            Route.RemoveAll(i => doomed.Contains(i.Id));
            Winds.RemoveAll(i => doomed.Contains(i.Id));
            Searches.RemoveAll(i => doomed.Contains(i.Id));
            Art.RemoveAll(i => doomed.Contains(i.Id));
            Notes.RemoveAll(i => doomed.Contains(i.Id));
            DrPositions.RemoveAll(i => doomed.Contains(i.Id));
            RestoreFixes(doomed);
            Track.RemoveAll(i => doomed.Contains(i.Id));
            NavigatorFixes.RemoveAll(i => doomed.Contains(i.Id));
            NavigatorTrack.RemoveAll(i => doomed.Contains(i.Id));
            if (Measure != null && doomed.Contains(Measure.Id)) Measure = null;
            Lines.RemoveAll(i => doomed.Contains(i.Id));
            foreach (var route in SavedRoutes) route.Points.RemoveAll(p => doomed.Contains(p.Id));
            SavedRoutes.RemoveAll(route => doomed.Contains(route.Id) || route.Points.Count == 0);
            FollowAnchors();
            Selection.RemoveAll(id => !Exists(id));
        }

        public void SetLocked(bool locked)
        {
            if (!Selection.Exists(id => Exists(id) && IsItemLocked(id) != locked)) return;
            Record();
            foreach (var id in Selection)
            {
                var item = Item(id);
                if (item is ChartSavedRoute route) foreach (var point in route.Points) point.Locked = locked;
                else if (item != null) item.Locked = locked;
            }
        }

        /// <summary>
        /// Whether the chart items list has a row for the item: automatic track positions have none, and a saved
        /// route stands for its own waypoints.
        /// </summary>
        public bool IsListed(ChartItem item) =>
            item != null && !(item is ChartRoutePoint point && !Route.Contains(point)) && !(item is ChartTrackPoint tp && !tp.IsManual);

        /// <summary>The selected items the chart items list has a row for.</summary>
        public List<ChartItem> SelectedListed() => Selection.ConvertAll(Item).FindAll(IsListed);

        /// <summary>Moves the selected items to the list's hidden group, or back when they are all in it.</summary>
        public void ToggleUnlisted()
        {
            var items = SelectedListed();
            if (items.Count == 0) return;
            bool unlisted = !items.TrueForAll(i => i.Unlisted);
            Record();
            foreach (var item in items) item.Unlisted = unlisted;
        }

        /// <summary>The selected items that a drag moves: unlocked and movable, a saved route standing for its waypoints.</summary>
        private List<ChartItem> Moving()
        {
            var moving = new List<ChartItem>();
            foreach (var id in Selection)
            {
                var item = Item(id);
                if (item is ChartSavedRoute route) { foreach (var p in route.Points) if (!p.Locked && !moving.Contains(p)) moving.Add(p); }
                else if (item != null && !item.Locked && !(item is ChartDr) && !(item is ChartNavigatorFix) && !(item is ChartNavigatorLeg) && !moving.Contains(item)) moving.Add(item);
            }
            return moving;
        }

        /// <summary>Moves the selected unlocked items by a drag of (dx, dy) sheet pixels. Record once per drag.</summary>
        public void MoveSelected(double dx, double dy) => MoveSelected(SheetLayout.Map(this), dx, dy);

        /// <summary>Moves the selected unlocked items by a drag of (dx, dy) sheet pixels. Record once per drag.</summary>
        public void MoveSelected(SheetRect map, double dx, double dy)
        {
            var moving = Moving();
            foreach (var part in moving)
                if (part is ChartArt stroke && stroke.GroupId != null)
                {
                    dx = Clamp(dx,(-180-part.Lon)*Zoom,(180-part.Lon)*Zoom);
                    dy = Clamp(dy,(-90-part.Lat)*Zoom,(90-part.Lat)*Zoom);
                }
            foreach (var item in moving)
            {
                // A search moved with the mark it was drawn from simply follows it; moved alone, it lets go.
                if (item is ChartSearch search && search.AnchorId != null)
                {
                    if (moving.Exists(other => other.Id == search.AnchorId)) continue;
                    search.AnchorKind = search.AnchorId = null;
                }
                if (item is ChartArt pinned && !pinned.IsStroke && pinned.Fixed)
                {
                    pinned.ScreenX = Clamp(pinned.ScreenX + dx / map.W, 0, 1);
                    pinned.ScreenY = Clamp(pinned.ScreenY - dy / map.H, 0, 1);
                    continue;
                }
                if (item is ChartTrackPoint point) point.RememberReading(point);
                item.Lon = Clamp(item.Lon + dx / Zoom, -180, 180);
                item.Lat = Clamp(item.Lat + dy / Zoom, -90, 90);
                if (item is ChartMeasure line)
                {
                    // A measure line moves both of its ends.
                    line.EndLon = Clamp(line.EndLon + dx / Zoom, -180, 180);
                    line.EndLat = Clamp(line.EndLat + dy / Zoom, -90, 90);
                }
            }
            FollowAnchors();
        }

        /// <summary>A search drawn from a mark or waypoint keeps its origin on it; when that item is gone it lets go.</summary>
        public void FollowAnchors()
        {
            foreach (var search in Searches)
            {
                if (search.AnchorId == null || search.Locked) continue;
                var target = Item(search.AnchorId);
                if (target is ChartFeature || target is ChartRoutePoint) { search.Lat = target.Lat; search.Lon = target.Lon; }
                else search.AnchorKind = search.AnchorId = null;
            }
        }

        /// <summary>The point that stands for an item: where it is listed, centred and boxed.</summary>
        public GeoPoint FocusOf(ChartItem item)
        {
            switch (item)
            {
                case ChartMeasure line: return new GeoPoint((line.Lat + line.EndLat) / 2, (line.Lon + line.EndLon) / 2);
                case ChartSearch search: return ChartGeometry.SearchCentre(search);
                case ChartSavedRoute route when route.Points.Count > 0:
                    double lat = 0, lon = 0;
                    foreach (var p in route.Points) { lat += p.Lat; lon += p.Lon; }
                    return new GeoPoint(lat / route.Points.Count, lon / route.Points.Count);
                case ChartNavigatorFix fix:
                    return ChartVoyage.FixFocus(this, fix, out _);
                case ChartNavigatorLeg leg: return new GeoPoint((leg.FromLat + leg.Lat) / 2, (leg.FromLon + leg.Lon) / 2);
                default: return item.At;
            }
        }

        /// <summary>Brings an item into the middle of the map without changing the zoom.</summary>
        public void CenterOn(string id)
        {
            var item = Item(id);
            if (item == null) return;
            var at = FocusOf(item);
            ViewLon = at.Lon;
            ViewLat = at.Lat;
        }

        // The map's projection is Chartroom's: degrees scale linearly by the zoom, in sheet pixels per degree.
        public void ToSheet(SheetRect map, double lon, double lat, out double x, out double y)
        {
            x = map.CenterX + (lon - ViewLon) * Zoom;
            y = map.CenterY + (lat - ViewLat) * Zoom;
        }

        public void ToWorld(SheetRect map, double x, double y, out double lon, out double lat)
        {
            lon = ViewLon + (x - map.CenterX) / Zoom;
            lat = ViewLat + (y - map.CenterY) / Zoom;
        }

        /// <summary>Moves the map with the pointer: a drag of (dx, dy) sheet pixels.</summary>
        public void Pan(double dx, double dy)
        {
            ViewLon = Clamp(ViewLon - dx / Zoom, -180, 180);
            ViewLat = Clamp(ViewLat - dy / Zoom, -90, 90);
        }

        /// <summary>Zooms by a factor while keeping the point under (x, y) where it is.</summary>
        public void ZoomAt(SheetRect map, double factor, double x, double y)
        {
            if (Print != null) return; // a printed chart keeps the print's own scale
            ToWorld(map, x, y, out double lon, out double lat);
            Zoom = Clamp(Zoom * factor, MinZoom, MaxZoom);
            ViewLon = Clamp(lon - (x - map.CenterX) / Zoom, -180, 180);
            ViewLat = Clamp(lat - (y - map.CenterY) / Zoom, -90, 90);
        }

        /// <summary>Frames everything charted, as desktop's Fit chart data does.</summary>
        public void Fit(SheetRect map, bool export = false)
        {
            double west = double.MaxValue, east = double.MinValue, south = double.MaxValue, north = double.MinValue;
            void Take(double lat, double lon)
            {
                west = Math.Min(west, lon); east = Math.Max(east, lon);
                south = Math.Min(south, lat); north = Math.Max(north, lat);
            }
            foreach (var item in AllItems())
            {
                if (item is ChartSavedRoute || export && !Shown(item)) continue;
                if (item is ChartNavigatorFix fix)
                {
                    if (!Shown(fix)) continue;
                    var focus = ChartVoyage.FixFocus(this, fix, out _);
                    Take(focus.Lat, focus.Lon);
                    continue;
                }
                if ((item is ChartTrackPoint || item is ChartNavigatorLeg) && !Shown(item)) continue;
                if (item is ChartArt pinned && !pinned.IsStroke && pinned.Fixed) continue;
                Take(item.Lat, item.Lon);
                if (item is ChartArt art)
                {
                    if (art.IsStroke)
                    {
                        double pad = export ? art.Width / art.BaseZoom : 0;
                        for (int i = 0; i < art.Points.Count; i += 2)
                        {
                            double y = art.Lat + art.Points[i+1], x = art.Lon + art.Points[i];
                            Take(y-pad, x-pad); Take(y+pad, x+pad);
                        }
                    }
                    else if (!art.Fixed)
                    {
                        double a = art.Rotation * Math.PI / 180, c = Math.Abs(Math.Cos(a)), s = Math.Abs(Math.Sin(a));
                        double w = art.Width / (2 * art.BaseZoom), h = w * art.Asset.Height / art.Asset.Width;
                        double dx = w*c + h*s, dy = w*s + h*c;
                        Take(art.Lat-dy, art.Lon-dx);
                        Take(art.Lat+dy, art.Lon+dx);
                    }
                }
                if (export && item is ChartFeature feature && OutlineOf(feature) is IslandCatalog.Island outline)
                {
                    var radius = IslandCatalog.Size(outline);
                    Take(feature.Lat-radius,feature.Lon-radius);
                    Take(feature.Lat+radius,feature.Lon+radius);
                }
                if (item is ChartMeasure line) Take(line.EndLat, line.EndLon);
                if (item is ChartNavigatorLeg leg) Take(leg.FromLat, leg.FromLon);
                if (item is ChartSearch search) foreach (var p in ChartGeometry.SearchOutline(search)) Take(p.Lat, p.Lon);
                if (item is ChartFeature area && area.IsArea)
                {
                    double r = area.RangeNm / MilesPerDegree;
                    Take(area.Lat - r, area.Lon - r); Take(area.Lat + r, area.Lon + r);
                }
            }
            foreach (var cmp in Comparisons)
                if (cmp.Shown)
                    foreach (var p in cmp.Points) Take(p.Lat, p.Lon);
            if (export)
                foreach (var island in ChartMap.Islands(this))
                {
                    double radius = IslandCatalog.Size(island.Island);
                    Take(island.Lat-radius,island.Lon-radius);
                    Take(island.Lat+radius,island.Lon+radius);
                }
            if (west > east) return;
            ViewLon = (west + east) / 2;
            ViewLat = (south + north) / 2;
            double spanX = Math.Max(east - west, 0.05), spanY = Math.Max(north - south, 0.05);
            if (export) { Zoom = Math.Min(map.W / Math.Max(east-west, 0.0001), map.H / Math.Max(north-south, 0.0001)) * 0.8; return; }
            Zoom = Clamp(Math.Min(map.W / spanX, map.H / spanY) * 0.8, MinZoom, MaxZoom);
        }

        public bool HasItems => Features.Count > 0 || Measure != null || Lines.Count > 0 || Route.Count > 0 || SavedRoutes.Count > 0 || Winds.Count > 0 ||
                                Searches.Count > 0 || Art.Count > 0 || Notes.Count > 0 || DrPositions.Count > 0 || Track.Count > 0 || NavigatorFixes.Count > 0 || NavigatorTrack.Count > 0 || Comparisons.Count > 0;

        // --- Sizes and hits. Desktop works in screen pixels; the sheet is finer by SheetPerScreen.

        public const double SheetPerScreen = 22.0 / 13.0;

        /// <summary>
        /// Desktop's symbolSize: full size at its zoom 60, growing with the square root of the zoom within limits,
        /// in sheet pixels.
        /// </summary>
        public double Symbol(double full, double min, double max) =>
            Clamp(full * Math.Sqrt(Zoom / SheetPerScreen / 60), min, max) * SheetPerScreen;

        public double MarkRadius => Symbol(4, 2.5, 7);
        public double WaypointRadius => Symbol(5.5, 3, 5.5);
        public double DotRadius => Symbol(2, 2, 3.5);
        public double WindLength => Symbol(34, 10, 41);
        /// <summary>Encounter and note icons stay big enough to read far out (desktop's locationIconRadius).</summary>
        public double IconRadius => Clamp(MarkRadius / SheetPerScreen * 1.6, 7, 11) * SheetPerScreen;

        public static double IconScale(string size)
        {
            switch (size)
            {
                case "tiny": return 0.55;
                case "small": return 0.75;
                case "large": return 1.4;
                default: return 1;
            }
        }

        /// <summary>The two ends of a wind arrow, in sheet pixels, centred on its place.</summary>
        public void WindEnds(SheetRect map, ChartWind wind, out double ax, out double ay, out double bx, out double by)
        {
            ToSheet(map, wind.Lon, wind.Lat, out double x, out double y);
            double radians = wind.Bearing * Math.PI / 180, half = WindLength / 2;
            double dx = Math.Sin(radians) * half, dy = Math.Cos(radians) * half;
            ax = x - dx; ay = y - dy; bx = x + dx; by = y + dy;
        }

        /// <summary>Within this many sheet pixels a click picks an item, as desktop's 13 screen pixels.</summary>
        public const double Reach = 22;
        private const double LineReach = 10, SavedRouteReach = 8.5;

        internal struct Hit
        {
            public string Id;
            public double Distance;
            /// <summary>Pressing it selects it and pans the chart, as for a search's area or a DR position.</summary>
            public bool Passive;
        }

        /// <summary>The ids of every shown item under a point, nearest first.</summary>
        public List<string> Hits(SheetRect map, double x, double y) => HitList(map, x, y).ConvertAll(h => h.Id);

        /// <summary>
        /// Everything shown under a point, nearest first, as desktop Chartroom's findHits picks it: a location by its
        /// mark, island or boats; waypoints, notes and DR positions by their marks; a saved route or measure line
        /// along its length; a search by its origin or, passively, inside its area; a wind along its arrow.
        /// </summary>
        public List<Hit> HitList(SheetRect map, double x, double y)
        {
            var found = new List<Hit>();
            ToWorld(map, x, y, out double lon, out double lat);
            var world = new GeoPoint(lat, lon);
            double PointDistance(double plon, double plat)
            {
                ToSheet(map, plon, plat, out double px, out double py);
                return Math.Sqrt((px - x) * (px - x) + (py - y) * (py - y));
            }
            void Consider(string id, double distance, bool passive = false)
            {
                if (distance <= Reach) found.Add(new Hit { Id = id, Distance = distance, Passive = passive });
            }

            foreach (var feature in Features)
            {
                if (!Shown(feature)) continue;
                double distance = PointDistance(feature.Lon, feature.Lat);
                ToSheet(map, feature.Lon, feature.Lat, out double fx, out double fy);
                var island = OutlineOf(feature);
                if (island != null && IslandCatalog.Size(island) * Zoom >= 14 && IslandCatalog.Contains(island, lon - feature.Lon, lat - feature.Lat))
                    distance = 0;
                if (Layer("boats"))
                    foreach (var boat in BoatCatalog.Row(feature.BoatIds, fx, fy, IslandHalfWidth(island), Zoom))
                        if (boat.Value.Contains(x, y)) distance = 0;
                Consider(feature.Id, distance);
            }
            foreach (var point in Route) if (Shown(point)) Consider(point.Id, PointDistance(point.Lon, point.Lat));
            for (int i = Art.Count - 1; i >= 0; --i)
            {
                var art = Art[i];
                if (Shown(art) && art.Hit(this, map, x, y)) Consider(art.Id, art.IsStroke ? 6 : Reach);
            }
            foreach (var note in Notes) if (Shown(note)) Consider(note.Id, PointDistance(note.Lon, note.Lat));
            foreach (var route in SavedRoutes)
            {
                if (!Shown(route)) continue;
                foreach (var point in route.Points) Consider(point.Id, PointDistance(point.Lon, point.Lat));
                // Clicking a saved route's line picks the whole route; its waypoints win when they are as close.
                for (int i = 1; i < route.Points.Count; i++)
                {
                    ToSheet(map, route.Points[i - 1].Lon, route.Points[i - 1].Lat, out double ax, out double ay);
                    ToSheet(map, route.Points[i].Lon, route.Points[i].Lat, out double bx, out double by);
                    double distance = SegmentDistance(x, y, ax, ay, bx, by);
                    if (distance <= SavedRouteReach) { Consider(route.Id, distance + 5 * SheetPerScreen); break; }
                }
            }
            var overlaps = SearchLayout();
            foreach (var search in Searches)
            {
                if (!Shown(search)) continue;
                double origin = PointDistance(search.Lon, search.Lat);
                bool insideBoat = false;
                overlaps.TryGetValue(search, out var group);
                if (Layer("boats") && search.BoatIds.Length > 0)
                {
                    var centre = ChartGeometry.SearchCentre(search);
                    ToSheet(map, centre.Lon, centre.Lat, out double cx, out double cy);
                    double halfWidth = 0;
                    if (group == null) SearchIsland(search, out halfWidth);
                    foreach (var boat in BoatCatalog.Row(search.BoatIds, cx, cy, halfWidth, Zoom))
                        if (boat.Value.Contains(x, y)) insideBoat = true;
                }
                if (insideBoat || (Layer("searchLines") && origin <= Reach)) Consider(search.Id, insideBoat ? 0 : origin);
                else if (ShowBoundary(search, group) ? ChartGeometry.InsideSearch(search, world) : group.Contains(world)) Consider(search.Id, Reach * 12 / 13, true);
            }
            foreach (var wind in Winds)
            {
                if (!Shown(wind)) continue;
                WindEnds(map, wind, out double ax, out double ay, out double bx, out double by);
                Consider(wind.Id, SegmentDistance(x, y, ax, ay, bx, by));
            }
            // DR positions stay where they were reckoned, so pressing one selects it and pans the chart.
            foreach (var position in DrPositions)
                if (Shown(position))
                {
                    double distance = PointDistance(position.Lon, position.Lat);
                    if (distance <= 9 * SheetPerScreen) Consider(position.Id, distance + 1.7 * SheetPerScreen, true);
                }
            foreach (var fix in NavigatorFixes)
                if (Shown(fix))
                {
                    var focus = ChartVoyage.FixFocus(this, fix, out bool anchored);
                    ToSheet(map, focus.Lon, focus.Lat, out double fx, out double fy);
                    double dist;
                    if (fix.HasLat && fix.HasLon) dist = Math.Sqrt((fx - x) * (fx - x) + (fy - y) * (fy - y));
                    else
                    {
                        double half = Math.Max(6 * SheetPerScreen, ChartVoyage.FixLineHalfDeg * Zoom);
                        if (fix.HasLat)
                        {
                            double x0 = anchored ? fx - half : map.X, x1 = anchored ? fx + half : map.Right;
                            dist = SegmentDistance(x, y, x0, fy, x1, fy);
                        }
                        else
                        {
                            double y0 = anchored ? fy - half : map.Y, y1 = anchored ? fy + half : map.Top;
                            dist = SegmentDistance(x, y, fx, y0, fx, y1);
                        }
                    }
                    if (dist <= 10 * SheetPerScreen) Consider(fix.Id, dist + 2 * SheetPerScreen, true);
                }
            foreach (var leg in NavigatorTrack)
                if (Shown(leg))
                {
                    ToSheet(map, leg.FromLon, leg.FromLat, out double ax, out double ay);
                    ToSheet(map, leg.Lon, leg.Lat, out double bx, out double by);
                    double distance = SegmentDistance(x, y, ax, ay, bx, by);
                    // Fixes, track positions and other marks along it win when they are as close.
                    if (distance <= LineReach) Consider(leg.Id, distance + 4 * SheetPerScreen, true);
                }
            for (int i = Track.Count - 1; i >= 0; i--)
            {
                var tp = Track[i];
                if (!Shown(tp)) continue;
                double distance = PointDistance(tp.Lon, tp.Lat);
                if (distance <= 8 * SheetPerScreen) Consider(tp.Id, distance + 2.5 * SheetPerScreen, tp.Locked);
            }
            if (Measure != null && Shown(Measure))
            {
                ToSheet(map, Measure.Lon, Measure.Lat, out double ax, out double ay);
                ToSheet(map, Measure.EndLon, Measure.EndLat, out double bx, out double by);
                double distance = SegmentDistance(x, y, ax, ay, bx, by);
                if (distance <= LineReach) Consider(Measure.Id, distance + 3 * SheetPerScreen); // locations on the line win when as close
            }
            foreach (var line in Lines)
            {
                if (!Shown(line)) continue;
                ToSheet(map, line.Lon, line.Lat, out double ax, out double ay);
                ToSheet(map, line.EndLon, line.EndLat, out double bx, out double by);
                double distance = SegmentDistance(x, y, ax, ay, bx, by);
                if (distance <= LineReach) Consider(line.Id, distance + 3 * SheetPerScreen);
            }
            found.Sort((p, q) => p.Distance.CompareTo(q.Distance));
            return found;
        }

        /// <summary>A location's island outline, if it shows one: rough areas follow their own Islands layer.</summary>
        public IslandCatalog.Island OutlineOf(ChartFeature feature) =>
            Layer("islands") && Layer(feature.IsArea ? "areaIslands" : "locationIslands") ? IslandCatalog.Shown(feature) : null;

        /// <summary>
        /// The island a search shows at its centre, drawn up to eight times larger so a small one can be recognised
        /// (desktop's preview), with how much it is enlarged and half its drawn width, which its boats sit beside.
        /// </summary>
        public IslandCatalog.Island SearchIsland(ChartSearch search, out double halfWidth) => SearchIsland(search, out _, out halfWidth);

        public IslandCatalog.Island SearchIsland(ChartSearch search, out double scale, out double halfWidth)
        {
            scale = 1;
            halfWidth = 0;
            // The island chosen for it, or the one it is named after, as on desktop.
            var island = search.ShowIsland && Layer("searchIslands") && Layer("islands") ? IslandCatalog.Find(search.IslandId) ?? IslandCatalog.ByName(search.Label) : null;
            if (island == null) return null;
            scale = Clamp(28 * SheetPerScreen / Math.Max(1, IslandCatalog.Size(island) * Zoom), 1, 8);
            halfWidth = IslandHalfWidth(island) * scale;
            return island;
        }

        /// <summary>Half an island's drawn width in sheet pixels, which its boats sit beside.</summary>
        public double IslandHalfWidth(IslandCatalog.Island island) => island == null ? 0 : IslandCatalog.Width(island) * Zoom / 2;

        public static double SegmentDistance(double x, double y, double ax, double ay, double bx, double by)
        {
            double dx = bx - ax, dy = by - ay, length = dx * dx + dy * dy;
            double t = length > 0 ? Math.Max(0, Math.Min(1, ((x - ax) * dx + (y - ay) * dy) / length)) : 0;
            double px = ax + t * dx - x, py = ay + t * dy - y;
            return Math.Sqrt(px * px + py * py);
        }

        /// <summary>Every location inside a rectangle given by two corners in sheet pixels.</summary>
        public List<ChartFeature> FeaturesIn(SheetRect map, double x1, double y1, double x2, double y2) =>
            ItemsIn(map, x1, y1, x2, y2).FindAll(item => item is ChartFeature).ConvertAll(item => (ChartFeature)item);

        /// <summary>Every shown item whose focus point lies inside a rectangle given by two corners in sheet pixels.</summary>
        public List<ChartItem> ItemsIn(SheetRect map, double x1, double y1, double x2, double y2)
        {
            var found = new List<ChartItem>();
            foreach (var item in AllItems())
            {
                if (item is ChartSavedRoute || item is ChartNavigatorLeg || !Shown(item)) continue;
                double fx, fy;
                if (item is ChartArt pinned && !pinned.IsStroke && pinned.Fixed) pinned.SheetCenter(this, map, out fx, out fy);
                else { var at = FocusOf(item); ToSheet(map, at.Lon, at.Lat, out fx, out fy); }
                if (fx >= Math.Min(x1, x2) && fx <= Math.Max(x1, x2) && fy >= Math.Min(y1, y2) && fy <= Math.Max(y1, y2))
                    found.Add(item);
            }
            return found;
        }

        // --- Snapping (desktop's snapPoint): drawing clicks land on charted marks, then on charted lines.

        private const double PointMagnet = 11 * SheetPerScreen, LineMagnet = 7 * SheetPerScreen;

        /// <summary>Points new work snaps to: marks, waypoints, DR positions and search centres.</summary>
        private List<KeyValuePair<ChartItem, GeoPoint>> MagnetPoints()
        {
            var points = new List<KeyValuePair<ChartItem, GeoPoint>>();
            var groups = SearchLayout();
            foreach (var item in AllItems())
            {
                if (!Shown(item)) continue;
                if (item is ChartFeature || item is ChartRoutePoint || item is ChartDr) points.Add(new KeyValuePair<ChartItem, GeoPoint>(item, item.At));
                else if (item is ChartSearch search)
                {
                    groups.TryGetValue(search, out var group);
                    if (group == null || group.Lead == search)
                        points.Add(new KeyValuePair<ChartItem, GeoPoint>(null, group?.Centre ?? ChartGeometry.SearchCentre(search)));
                }
                else if (item is ChartLine line)
                {
                    points.Add(new KeyValuePair<ChartItem, GeoPoint>(null, line.At));
                    points.Add(new KeyValuePair<ChartItem, GeoPoint>(null, new GeoPoint(line.EndLat, line.EndLon)));
                }
            }
            return points;
        }

        /// <summary>Lines new work snaps to, in sheet pixels: search centre lines and route legs.</summary>
        private List<double[]> MagnetLines(SheetRect map)
        {
            var lines = new List<double[]>();
            void Add(GeoPoint a, GeoPoint b)
            {
                ToSheet(map, a.Lon, a.Lat, out double ax, out double ay);
                ToSheet(map, b.Lon, b.Lat, out double bx, out double by);
                lines.Add(new[] { ax, ay, bx, by });
            }
            var groups = SearchLayout();
            if (Layer("searchLines"))
                foreach (var search in Searches)
                    if (Shown(search))
                    {
                        groups.TryGetValue(search, out var group);
                        Add(search.At, SearchLineEnd(search, group));
                    }
            void Legs(List<ChartRoutePoint> points) { for (int i = 1; i < points.Count; i++) Add(points[i - 1].At, points[i].At); }
            if (Layer("routes")) Legs(Route);
            foreach (var route in SavedRoutes) if (Shown(route)) Legs(route.Points);
            foreach (var line in Lines) if (Shown(line)) Add(line.At, new GeoPoint(line.EndLat, line.EndLon));
            return lines;
        }

        /// <summary>
        /// Where a drawing click lands: on a charted mark close by, else where two charted lines cross, else on a
        /// single line, else where it was clicked. anchor names the mark or waypoint snapped to, if any.
        /// </summary>
        public GeoPoint Snap(SheetRect map, double x, double y, bool free, out ChartItem anchor, out bool snapped)
        {
            anchor = null;
            snapped = false;
            ToWorld(map, x, y, out double lon, out double lat);
            if (free) return new GeoPoint(lat, lon);
            double best = PointMagnet;
            GeoPoint? point = null;
            foreach (var magnet in MagnetPoints())
            {
                ToSheet(map, magnet.Value.Lon, magnet.Value.Lat, out double px, out double py);
                double distance = Math.Sqrt((px - x) * (px - x) + (py - y) * (py - y));
                if (distance < best) { best = distance; point = magnet.Value; anchor = magnet.Key is ChartFeature || magnet.Key is ChartRoutePoint ? magnet.Key : null; }
            }
            if (point != null) { snapped = true; return point.Value; }
            var near = new List<KeyValuePair<double, double[]>>();
            foreach (var line in MagnetLines(map))
            {
                Closest(line, x, y, out double cx, out double cy);
                double distance = Math.Sqrt((cx - x) * (cx - x) + (cy - y) * (cy - y));
                if (distance <= LineMagnet) near.Add(new KeyValuePair<double, double[]>(distance, line));
            }
            if (near.Count == 0) return new GeoPoint(lat, lon);
            near.Sort((a, b) => a.Key.CompareTo(b.Key));
            double tx, ty;
            if (near.Count >= 2 && Crossing(near[0].Value, near[1].Value, out double kx, out double ky) && Math.Sqrt((kx - x) * (kx - x) + (ky - y) * (ky - y)) <= PointMagnet)
            { tx = kx; ty = ky; }
            else Closest(near[0].Value, x, y, out tx, out ty);
            ToWorld(map, tx, ty, out lon, out lat);
            snapped = true;
            return new GeoPoint(lat, lon);
        }

        /// <summary>How far along a heading from the origin the nearest charted mark or line sits to the pointer, in nm; null if none is close.</summary>
        public double? SnapAlongRay(SheetRect map, GeoPoint origin, double bearing, double x, double y)
        {
            ToSheet(map, origin.Lon, origin.Lat, out double sx, out double sy);
            double radians = bearing * Math.PI / 180, ux = Math.Sin(radians), uy = Math.Cos(radians);
            double Along(double px, double py) => (px - sx) * ux + (py - sy) * uy;
            double Across(double px, double py) => Math.Abs((px - sx) * uy - (py - sy) * ux);
            var candidates = new List<double>();
            foreach (var magnet in MagnetPoints())
            {
                ToSheet(map, magnet.Value.Lon, magnet.Value.Lat, out double px, out double py);
                if (Across(px, py) <= PointMagnet) candidates.Add(Along(px, py));
            }
            foreach (var line in MagnetLines(map))
            {
                double? t = RayCrossing(sx, sy, ux, uy, line);
                if (t != null) candidates.Add(t.Value);
            }
            double cursor = Along(x, y);
            double? best = null;
            foreach (double t in candidates)
                if (t > 1 && (best == null || Math.Abs(t - cursor) < Math.Abs(best.Value - cursor))) best = t;
            return best != null && Math.Abs(best.Value - cursor) <= PointMagnet ? best.Value / Zoom * MilesPerDegree : (double?)null;
        }

        private static void Closest(double[] line, double x, double y, out double cx, out double cy)
        {
            double dx = line[2] - line[0], dy = line[3] - line[1], length = dx * dx + dy * dy;
            double t = length > 0 ? Math.Max(0, Math.Min(1, ((x - line[0]) * dx + (y - line[1]) * dy) / length)) : 0;
            cx = line[0] + dx * t;
            cy = line[1] + dy * t;
        }

        private static double? RayCrossing(double sx, double sy, double ux, double uy, double[] line)
        {
            double dx = line[2] - line[0], dy = line[3] - line[1];
            double denominator = ux * dy - uy * dx;
            if (Math.Abs(denominator) < 1e-9) return null;
            double wx = line[0] - sx, wy = line[1] - sy;
            double t = (wx * dy - wy * dx) / denominator, s = (wx * uy - wy * ux) / denominator;
            return t > 0 && s >= 0 && s <= 1 ? t : (double?)null;
        }

        private static bool Crossing(double[] first, double[] second, out double x, out double y)
        {
            x = y = 0;
            double dx = first[2] - first[0], dy = first[3] - first[1];
            double? t = RayCrossing(first[0], first[1], dx, dy, second);
            if (t == null || t.Value > 1) return false;
            x = first[0] + dx * t.Value;
            y = first[1] + dy * t.Value;
            return true;
        }

        private static string[] BoatIdsFrom(List<object> ids)
        {
            var found = new List<string>();
            if (ids != null)
                foreach (var id in ids)
                    // Unknown ids are kept, as desktop keeps them, so a boat this mod lacks survives a round trip.
                    if (id is string s && s.Trim().Length > 0 && !found.Contains(s.Trim()) && found.Count < BoatCatalog.MaxBoats) found.Add(s.Trim());
            return found.ToArray();
        }

        public static double Clamp(double value, double min, double max) =>
            double.IsNaN(value) ? min : value < min ? min : value > max ? max : value;

        // --- Saving, in desktop Chartroom's chart format.

        private static readonly string[] ChartKeys =
        {
            "view", "layout", "layers", "features", "measures", "segments", "measureSpeedKn", "route", "savedRoutes", "winds",
            "searches", "notes", "artwork", "imageAssets", "strokes", "drPositions", "drPercent", "speedKn", "climateDay",
            "track", "navigatorFixes", "navigatorTrack", "visits", "comparisons", "dismissedNotes", "dismissedFixes", "recording", "compareStartId", "followLive", "printedMap", "gameMiles", "searchesKept", "searchesChecked"
        };

        /// <summary>The fields of a JSON object other than the ones named, or null when there are none.</summary>
        private static Dictionary<string, object> Rest(Dictionary<string, object> json, params string[] known)
        {
            Dictionary<string, object> rest = null;
            foreach (var pair in json)
                if (Array.IndexOf(known, pair.Key) < 0) (rest ?? (rest = new Dictionary<string, object>()))[pair.Key] = pair.Value;
            return rest;
        }

        /// <summary>An item's JSON: what desktop wrote that this mod does not use, then the fields it does.</summary>
        private static Dictionary<string, object> Json(ChartItem item, string later = null)
        {
            var json = new Dictionary<string, object>();
            if (item.Extra != null)
                foreach (var pair in item.Extra)
                    if (pair.Key != later) json[pair.Key] = pair.Value; // a kept field written in its own place below
            json["id"] = item.Id;
            json["lat"] = item.Lat;
            json["lon"] = item.Lon;
            if (item.Locked) json["locked"] = true;
            return json;
        }

        private static string Text(Dictionary<string, object> json, string key, int max)
        {
            string value = (json.Str(key, "") ?? "").Trim();
            return value.Length > max ? value.Substring(0, max) : value;
        }

        private static readonly string[] Sizes = { "tiny", "small", "normal", "large" };

        /// <summary>
        /// Puts the chart's miles in the game clock's: every stored distance is converted by the ratio of the clocks,
        /// in the undo history too, so nothing moves on the map; only the miles it reads change. Areas still waiting
        /// for their one-time check (<see cref="CheckDrawnSearches"/>) are left to it, unless <paramref name="all"/>.
        /// </summary>
        internal void FollowClock(bool all = false)
        {
            if (MilesClock == ClockPercent) return;
            double ratio = ClockPercent / MilesClock;
            bool Waits(ChartSearch search) => !all && checkDue && (IsRecorded(search) ? !search.Extra.ContainsKey("clock") : !SearchesChecked);
            void Convert(List<ChartSearch> searches, List<ChartFeature> features, List<ChartDr> drs)
            {
                foreach (var search in searches)
                    if (!Waits(search)) search.DistanceNm = Math.Min(ChartGeometry.MaxRangeNm, search.DistanceNm * ratio);
                foreach (var feature in features) feature.RangeNm = Math.Min(ChartGeometry.MaxRangeNm, feature.RangeNm * ratio);
                // A dead reckoning's hours are game hours: the same sailing counts more of them on a faster clock.
                foreach (var dr in drs) { dr.SigmaNm = Math.Min(ChartGeometry.MaxRangeNm, dr.SigmaNm * ratio); dr.Hours = Math.Min(MaxDrHours, dr.Hours * ratio); }
            }
            Convert(Searches, Features, DrPositions);
            foreach (var history in new[] { undo, redo })
            foreach (var state in history)
            {
                if (state.Replacement != null) state.Replacement.FollowClock(true);
                else Convert(state.Searches, state.Features, state.DrPositions);
            }
            MilesClock = ClockPercent;
            MarkSyncedDirty();
        }

        /// <summary>
        /// Once per save load: converts the chart to the game clock, then settles the areas older versions left in
        /// doubt, straight to today's miles. Before 0.7.0 a chart counted 140 miles a degree whatever the clock;
        /// 0.7.0 moved hand-placed areas to the game's miles, 0.7.2 then halved every one of them, and recorded
        /// missions kept the miles of whatever clock Voyage Recorder read them at. Each doubtful area keeps the
        /// reading that puts it nearest the port it names, or the likeliest one with no port. Returns how many moved.
        /// </summary>
        internal int CheckDrawnSearches(Func<string, GeoPoint?> portAt)
        {
            FollowClock();
            if (!checkDue) return 0;
            double now = ClockPercent, saved = loadedClock, savedGame = savedGameClock ?? now;
            int changed = 0;
            foreach (var search in Searches)
            {
                double d = search.DistanceNm;
                double[] readings;
                if (IsRecorded(search))
                {
                    if (search.Extra.ContainsKey("clock")) continue;
                    // Read at the clock it was saved with, at the normal clock, or at today's.
                    readings = new[] { d * now / savedGame, d * now / 100, d };
                    search.Extra["clock"] = now;
                }
                else if (!SearchesChecked)
                    // 0.7.2's halving undone, or kept; drawn in game miles, or on the old 140-a-degree chart.
                    readings = SearchesKept ? new[] { d * now / saved, d * 100 / saved * now / saved } : new[] { d * now / 100, d * now / saved };
                else continue;
                var port = PortOf(search, portAt);
                double pick = readings[0];
                if (port != null)
                    foreach (double reading in readings)
                        if (Gap(search, reading, port.Value, MilesPerDegree) < Gap(search, pick, port.Value, MilesPerDegree)) pick = reading;
                pick = Math.Min(ChartGeometry.MaxRangeNm, pick);
                // Until now the area was drawn at its stored miles in today's clock.
                if (Math.Abs(pick - d) > 1e-9 * Math.Max(1, d)) changed++;
                search.DistanceNm = pick;
            }
            SearchesKept = SearchesChecked = true;
            loadedClock = now;
            savedGameClock = now;
            checkDue = false;
            return changed;
        }

        private static bool IsRecorded(ChartSearch search) =>
            search.Extra != null && search.Extra.TryGetValue("recorded", out var recorded) && recorded is bool kept && kept;

        private static GeoPoint? PortOf(ChartSearch search, Func<string, GeoPoint?> portAt) =>
            portAt(search.Label) ?? (search.IslandId != null ? portAt(IslandCatalog.Find(search.IslandId)?.Name) : null);

        // How far, in degrees, the area's centre would be from the port.
        private static double Gap(ChartSearch search, double nm, GeoPoint port, double milesPerDegree)
        {
            double radians = search.Bearing * Math.PI / 180, degrees = nm / milesPerDegree;
            return Math.Sqrt(Math.Pow(search.Lat + Math.Cos(radians) * degrees - port.Lat, 2) + Math.Pow(search.Lon + Math.Sin(radians) * degrees - port.Lon, 2));
        }

        public Dictionary<string, object> ToJson()
        {
            var json = new Dictionary<string, object>(Extra);
            json["clockPercent"] = MilesClock;
            json["gameMiles"] = true;
            if (SearchesKept) json["searchesKept"] = true;
            if (SearchesChecked) json["searchesChecked"] = true;
            if (Print != null) json["printedMap"] = Print.Id;
            var layers = new Dictionary<string, object>();
            foreach (var pair in Layers) layers[pair.Key] = pair.Value;
            json["view"] = new Dictionary<string, object> { ["lat"] = ViewLat, ["lon"] = ViewLon, ["zoom"] = Zoom };
            json["layout"] = new Dictionary<string, object> { ["leftOpen"] = LeftOpen, ["rightOpen"] = RightOpen };
            json["layers"] = layers;
            json["features"] = Features.ConvertAll(f =>
            {
                var item = Json(f);
                item["name"] = f.Name ?? ""; item["notes"] = f.Notes ?? ""; item["day"] = f.Day ?? ""; item["time"] = f.Time ?? "";
                item["rangeNm"] = f.RangeNm;
                item["showIsland"] = f.ShowIsland;
                if (f.IslandId != null) item["islandId"] = f.IslandId;
                if (!f.ShowName) item["showName"] = false;
                if (f.BoatIds.Length > 0) item["boatIds"] = new List<object>(f.BoatIds);
                if (f.Icon != null) item["icon"] = f.Icon;
                if (f.Size != null) item["size"] = f.Size;
                return (object)item;
            });
            json["measures"] = Measure == null ? new List<object>() : new List<object>
            {
                new Dictionary<string, object>
                {
                    ["id"] = Measure.Id, ["lat"] = Measure.Lat, ["lon"] = Measure.Lon,
                    ["end"] = new Dictionary<string, object> { ["lat"] = Measure.EndLat, ["lon"] = Measure.EndLon },
                    ["locked"] = Measure.Locked
                }
            };
            if (Measure != null && Measure.Unlisted) ((Dictionary<string, object>)((List<object>)json["measures"])[0])["unlisted"] = true;
            json["segments"] = Lines.ConvertAll(l =>
            {
                var item = Json(l);
                item["end"] = new Dictionary<string, object> { ["lat"] = l.EndLat, ["lon"] = l.EndLon };
                item["color"] = l.Color;
                return (object)item;
            });
            json["measureSpeedKn"] = MeasureSpeedKn;
            json["speedKn"] = SpeedKn;
            if (ClimateDay.HasValue) json["climateDay"] = ClimateDay.Value;
            json["route"] = Route.ConvertAll(RoutePointJson);
            json["savedRoutes"] = SavedRoutes.ConvertAll(r =>
            {
                var item = r.Extra != null ? new Dictionary<string, object>(r.Extra) : new Dictionary<string, object>();
                item["id"] = r.Id; item["name"] = r.Name; item["createdAt"] = r.CreatedAt; item["hidden"] = r.Hidden;
                item["points"] = r.Points.ConvertAll(RoutePointJson);
                return (object)item;
            });
            json["winds"] = Winds.ConvertAll(w =>
            {
                var item = Json(w);
                item["bearing"] = w.Bearing; item["label"] = w.Label; item["day"] = w.Day; item["time"] = w.Time;
                return (object)item;
            });
            json["searches"] = Searches.ConvertAll(s =>
            {
                var item = Json(s);
                item["bearing"] = s.Bearing; item["label"] = s.Label; item["distanceNm"] = s.DistanceNm;
                item["spreadDeg"] = s.SpreadDeg; item["tolerancePct"] = s.TolerancePct;
                if (s.IslandId != null) item["islandId"] = s.IslandId;
                if (!s.ShowIsland) item["showIsland"] = false;
                if (s.BoatIds.Length > 0) item["boatIds"] = new List<object>(s.BoatIds);
                if (s.AnchorId != null) item["anchor"] = new Dictionary<string, object> { ["kind"] = s.AnchorKind, ["id"] = s.AnchorId };
                return (object)item;
            });
            WriteArt(json);
            json["notes"] = Notes.ConvertAll(n =>
            {
                var item = Json(n, "t");
                item["name"] = n.Name; item["text"] = n.Text; item["day"] = n.Day; item["time"] = n.Time;
                // A note's game time comes from desktop and is kept as it came; desktop writes null when unknown.
                item["t"] = n.Extra != null && n.Extra.TryGetValue("t", out var t) ? t : null;
                if (n.Size != null) item["size"] = n.Size;
                if (n.Color != null) item["color"] = n.Color;
                return (object)item;
            });
            json["drPositions"] = DrPositions.ConvertAll(d =>
            {
                var item = Json(d);
                item["t"] = d.T.HasValue ? (object)d.T.Value : null;
                item["sigmaNm"] = d.SigmaNm; item["label"] = d.Label; item["course"] = d.Course; item["speedKn"] = d.SpeedKn;
                item["hours"] = d.Hours; item["percent"] = d.Percent; item["createdAt"] = d.CreatedAt;
                item["from"] = new Dictionary<string, object> { ["lat"] = d.FromLat, ["lon"] = d.FromLon, ["label"] = d.FromLabel };
                return (object)item;
            });
            json["drPercent"] = DrPercent;
            WriteVoyage(json);
            return json;
        }

        private static object RoutePointJson(ChartRoutePoint p)
        {
            var item = Json(p);
            item["name"] = p.Name; item["notes"] = p.Notes; item["day"] = p.Day; item["time"] = p.Time;
            return item;
        }

        public static ChartData FromJson(Dictionary<string, object> json)
        {
            var chart = new ChartData();
            if (json == null) return chart;
            chart.Extra = Rest(json, ChartKeys) ?? new Dictionary<string, object>();
            var view = json.Obj("view");
            if (view != null)
            {
                chart.ViewLat = Clamp(view.Num("lat") ?? chart.ViewLat, -90, 90);
                chart.ViewLon = Clamp(view.Num("lon") ?? chart.ViewLon, -180, 180);
                chart.Zoom = Clamp(view.Num("zoom") ?? chart.Zoom, MinZoom, MaxZoom);
            }
            var layout = json.Obj("layout");
            if (layout != null)
            {
                chart.LeftOpen = layout.Bool("leftOpen") ?? true;
                chart.RightOpen = layout.Bool("rightOpen") ?? true;
            }
            // Every layer is kept, desktop's own included, so a chart's view comes back as it went.
            var layers = json.Obj("layers");
            if (layers != null)
                foreach (var pair in layers)
                    if (pair.Value is bool shown) chart.Layers[pair.Key] = shown;
            double? climateDay = json.Num("climateDay");
            if (climateDay.HasValue) chart.ClimateDay = (int)Math.Round(climateDay.Value);

            var ids = new HashSet<string>();
            bool Take<T>(Dictionary<string, object> f, T item, params string[] known) where T : ChartItem
            {
                double? lat = f.Num("lat"), lon = f.Num("lon");
                string id = f.Str("id");
                if (lat == null || lon == null || string.IsNullOrEmpty(id) || !ids.Add(id)) return false;
                item.Id = id;
                item.Lat = Clamp(lat.Value, -90, 90);
                item.Lon = item is ChartNote || item is ChartDr ? Clamp(lon.Value, -360, 360) : Clamp(lon.Value, -180, 180); // desktop lets notes and DR run past the date line
                item.Locked = f.Bool("locked") ?? false;
                var all = new List<string> { "id", "lat", "lon", "locked" };
                all.AddRange(known);
                item.Extra = Rest(f, all.ToArray());
                return true;
            }
            IEnumerable<Dictionary<string, object>> Each(string key)
            {
                foreach (var entry in json.Arr(key) ?? new List<object>())
                    if (entry is Dictionary<string, object> f) yield return f;
            }

            foreach (var f in Each("features"))
            {
                string islandId = f.Str("islandId"), icon = f.Str("icon"), size = f.Str("size");
                var feature = new ChartFeature
                {
                    Name = Text(f, "name", 100), Notes = f.Str("notes", ""), Day = Text(f, "day", 30), Time = Text(f, "time", 30),
                    IslandId = string.IsNullOrEmpty(islandId) ? null : islandId, // kept even when unknown here, as desktop keeps its mod islands
                    ShowIsland = f.Bool("showIsland") ?? true, ShowName = f.Bool("showName") ?? true,
                    BoatIds = BoatIdsFrom(f.Arr("boatIds") ?? (f.Str("boatId") is string single ? new List<object> { single } : null)),
                    RangeNm = Clamp(f.Num("rangeNm") ?? 0, 0, ChartGeometry.MaxRangeNm),
                    Icon = ChartIcons.IsIcon(icon) ? icon : null,
                    Size = Array.IndexOf(Sizes, size) >= 0 ? size : null
                };
                if (Take(f, feature, "name", "notes", "day", "time", "islandId", "showIsland", "showName", "boatIds", "boatId", "rangeNm", "icon", "size"))
                    chart.Features.Add(feature);
            }
            var measures = json.Arr("measures");
            if (measures != null && measures.Count > 0 && measures[measures.Count - 1] is Dictionary<string, object> m)
            {
                var end = m.Obj("end");
                double? lat = m.Num("lat"), lon = m.Num("lon"), endLat = end?.Num("lat"), endLon = end?.Num("lon");
                if (lat != null && lon != null && endLat != null && endLon != null && !string.IsNullOrEmpty(m.Str("id")))
                    chart.Measure = new ChartMeasure
                    {
                        Id = m.Str("id"), Lat = Clamp(lat.Value, -90, 90), Lon = Clamp(lon.Value, -180, 180),
                        EndLat = Clamp(endLat.Value, -90, 90), EndLon = Clamp(endLon.Value, -180, 180), Locked = m.Bool("locked") ?? false,
                        Unlisted = m.Bool("unlisted") ?? false
                    };
            }
            foreach (var f in Each("segments"))
            {
                // Desktop's kept lines; older ones wrote their ends as a and b.
                var start = f.Obj("a") ?? f;
                var end = f.Obj("b") ?? f.Obj("end");
                double? lat = start.Num("lat"), lon = start.Num("lon"), endLat = end?.Num("lat"), endLon = end?.Num("lon");
                if (lat == null || lon == null || endLat == null || endLon == null) continue;
                string colour = (f.Str("color", "") ?? "").ToLowerInvariant();
                var line = new ChartLine
                {
                    EndLat = Clamp(endLat.Value, -90, 90), EndLon = Clamp(endLon.Value, -180, 180),
                    Color = Array.Find(Colors, c => colour.Contains(c)) ?? Colors[0]
                };
                var fields = new Dictionary<string, object>(f) { ["lat"] = lat.Value, ["lon"] = lon.Value };
                if (string.IsNullOrEmpty(fields.Str("id"))) fields["id"] = NewId("line");
                if (Take(fields, line, "end", "a", "b", "color")) chart.Lines.Add(line);
            }
            chart.MeasureSpeedKn = Clamp(json.Num("measureSpeedKn") ?? chart.MeasureSpeedKn, 0.1, 30);
            chart.SpeedKn = Clamp(json.Num("speedKn") ?? chart.SpeedKn, 0.1, 30);

            ChartRoutePoint RoutePoint(Dictionary<string, object> f)
            {
                var point = new ChartRoutePoint { Name = Text(f, "name", 100), Notes = Text(f, "notes", 1000), Day = Text(f, "day", 30), Time = Text(f, "time", 30) };
                return Take(f, point, "name", "notes", "day", "time") ? point : null;
            }
            foreach (var f in Each("route")) { var p = RoutePoint(f); if (p != null) chart.Route.Add(p); }
            foreach (var r in Each("savedRoutes"))
            {
                var route = new ChartSavedRoute
                {
                    Id = r.Str("id"), Name = Text(r, "name", 100), CreatedAt = r.Str("createdAt", ""), Hidden = r.Bool("hidden") ?? false,
                    Extra = Rest(r, "id", "name", "createdAt", "hidden", "points")
                };
                if (route.Name.Length == 0) route.Name = "Saved route";
                foreach (var entry in r.Arr("points") ?? new List<object>())
                    if (entry is Dictionary<string, object> f) { var p = RoutePoint(f); if (p != null) route.Points.Add(p); }
                if (!string.IsNullOrEmpty(route.Id) && route.Points.Count > 0 && ids.Add(route.Id)) chart.SavedRoutes.Add(route);
            }
            foreach (var f in Each("winds"))
            {
                double? bearing = f.Num("bearing");
                if (bearing == null) continue;
                var wind = new ChartWind { Bearing = ChartGeometry.Normalize(bearing.Value), Label = Text(f, "label", 100), Day = Text(f, "day", 30), Time = Text(f, "time", 30) };
                if (Take(f, wind, "bearing", "label", "day", "time")) chart.Winds.Add(wind);
            }
            foreach (var f in Each("searches"))
            {
                double? bearing = f.Num("bearing"), distance = f.Num("distanceNm");
                if (bearing == null || distance == null || distance.Value <= 0) continue;
                var anchor = f.Obj("anchor");
                string anchorKind = anchor?.Str("kind"), anchorId = anchor?.Str("id"), islandId = f.Str("islandId");
                var search = new ChartSearch
                {
                    Bearing = ChartGeometry.Normalize(bearing.Value), DistanceNm = distance.Value, Label = Text(f, "label", 100),
                    SpreadDeg = Clamp(f.Num("spreadDeg") ?? ChartGeometry.DefaultSpreadDeg, 0, 90),
                    TolerancePct = Clamp(f.Num("tolerancePct") ?? ChartGeometry.DefaultTolerancePct, 0, 90),
                    // Kept even when the catalog lacks it: the id is desktop's, and desktop may know it.
                    IslandId = string.IsNullOrEmpty(islandId) ? null : islandId,
                    ShowIsland = f.Bool("showIsland") ?? true,
                    BoatIds = BoatIdsFrom(f.Arr("boatIds")),
                    AnchorKind = anchorId != null && (anchorKind == "feature" || anchorKind == "route" || anchorKind == "saved-point") ? anchorKind : null
                };
                search.AnchorId = search.AnchorKind != null ? anchorId : null;
                if (Take(f, search, "bearing", "distanceNm", "label", "spreadDeg", "tolerancePct", "islandId", "showIsland", "boatIds", "anchor"))
                    chart.Searches.Add(search);
            }
            var assets = new Dictionary<string, ArtAsset>();
            foreach (var f in Each("imageAssets"))
            {
                var asset = ArtAsset.Read(f.Str("id"), f.Str("png"));
                if (asset != null) assets[asset.Id] = asset;
            }
            foreach (string key in new[] { "artwork", "strokes" })
                foreach (var f in Each(key))
                {
                    var art = ChartArt.Read(f, key == "strokes", assets);
                    if (art != null && Take(f, art, "groupId", "points", "pressures", "assetId", "color", "width", "opacity", "baseZoom", "name", "style", "rotation", "fixed", "screenX", "screenY"))
                        chart.Art.Add(art);
                }
            foreach (var f in Each("notes"))
            {
                string size = f.Str("size");
                var note = new ChartNote { Name = Text(f, "name", 100), Text = f.Str("text", ""), Day = Text(f, "day", 30), Time = Text(f, "time", 30), Size = Array.IndexOf(Sizes, size) >= 0 ? size : null };
                string noteColor = f.Str("color");
                note.Color = Array.IndexOf(Colors, noteColor) >= 0 ? noteColor : null;
                if (Take(f, note, "name", "text", "day", "time", "size", "color")) chart.Notes.Add(note);
            }
            foreach (var f in Each("drPositions"))
            {
                var from = f.Obj("from");
                // Desktop 0.8.0 kept the start beside the position rather than in "from"; with neither, it starts where it is.
                double? fromLat = from?.Num("lat") ?? f.Num("fromLat") ?? f.Num("lat"), fromLon = from?.Num("lon") ?? f.Num("fromLon") ?? f.Num("lon"), t = f.Num("t");
                var position = new ChartDr
                {
                    T = t != null && t.Value >= 0 ? t : null, SigmaNm = Clamp(f.Num("sigmaNm") ?? 0, 0, ChartGeometry.MaxRangeNm), Label = Text(f, "label", 100),
                    Course = ChartGeometry.Normalize(f.Num("course") ?? 0), SpeedKn = Clamp(f.Num("speedKn") ?? 0, 0, 40),
                    Hours = Clamp(f.Num("hours") ?? 0, 0, MaxDrHours), Percent = Clamp(f.Num("percent") ?? 0, 0, 100),
                    CreatedAt = f.Str("createdAt", ""), FromLat = fromLat.Value, FromLon = fromLon.Value, FromLabel = from?.Str("label", "") ?? ""
                };
                if (Take(f, position, "t", "sigmaNm", "label", "course", "speedKn", "hours", "percent", "createdAt", "from")) chart.DrPositions.Add(position);
            }
            chart.DrPercent = Clamp(json.Num("drPercent") ?? chart.DrPercent, 0, 100);
            chart.ReadVoyage(json, ids);
            chart.SearchesKept = json.Bool("searchesKept") ?? false;
            chart.SearchesChecked = json.Bool("searchesChecked") ?? false;
            // Before 0.7.0 a chart counted 140 miles a degree, the normal clock's, whatever the game clock.
            chart.MilesClock = chart.loadedClock = !(json.Bool("gameMiles") ?? false) ? 100
                : json.Num("clockPercent") is double saved ? Clamp(saved, MinClockPercent, MaxClockPercent) : ClockPercent;
            chart.savedGameClock = json.Bool("gameMiles") ?? false ? chart.MilesClock : (double?)null;
            chart.checkDue = true;
            chart.FollowAnchors();
            return chart;
        }
    }
}
