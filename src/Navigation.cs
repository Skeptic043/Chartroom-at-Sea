using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ChartroomAtSea
{
    // Slice the existing (concave) search outlines at vertices and crossings. Within
    // each strip the edges stay in order, so every common interval is a trapezoid.
    internal sealed class SearchOverlap
    {
        public readonly List<GeoPoint[]> Strips = new List<GeoPoint[]>();
        public GeoPoint Centre;
        public ChartSearch Lead;
        public List<ChartSearch> Members;
        public bool Contains(GeoPoint at) => Members.TrueForAll(s => ChartGeometry.InsideSearch(s, at));

        private struct Edge
        {
            public int Owner;
            public GeoPoint A, B;
            public double Y(double x) => A.Lat + (B.Lat - A.Lat) * ((x - A.Lon) / (B.Lon - A.Lon));
        }

        private static SearchOverlap Intersect(List<ChartSearch> members)
        {
            var result = new SearchOverlap { Members = members, Lead = members[0] };
            var cuts = new SortedSet<double>();
            var edges = new List<Edge>();
            for (int i = 0; i < members.Count; i++)
            {
                var ring = ChartGeometry.SearchOutline(members[i]);
                var a = ring[ring.Count - 1];
                foreach (var b in ring)
                {
                    cuts.Add(b.Lon);
                    if (a.Lon != b.Lon)
                    {
                        var edge = new Edge { Owner = i, A = a.Lon < b.Lon ? a : b, B = a.Lon < b.Lon ? b : a };
                        foreach (var other in edges)
                        {
                            if (other.Owner == i) continue;
                            double l = Math.Max(edge.A.Lon, other.A.Lon), r = Math.Min(edge.B.Lon, other.B.Lon);
                            if (l >= r) continue;
                            double dl = edge.Y(l) - other.Y(l), dr = edge.Y(r) - other.Y(r);
                            if (dl * dr < 0) cuts.Add(l + (r - l) * dl / (dl - dr));
                        }
                        edges.Add(edge);
                    }
                    a = b;
                }
            }
            double left = cuts.Min, best = 0, area = 0, sx = 0, sy = 0;
            var inside = new bool[members.Count];
            foreach (double right in cuts)
            {
                double mid = (left + right) / 2;
                if (right - left < 1e-12) { left = right; continue; }
                Array.Clear(inside, 0, inside.Length);
                int count = 0;
                Edge lower = default;
                foreach (var e in edges.Where(e => e.A.Lon < mid && e.B.Lon > mid).OrderBy(e => e.Y(mid)))
                {
                    if (count == members.Count)
                    {
                        double height = e.Y(mid) - lower.Y(mid);
                        if (height > 1e-12)
                        {
                            var point = new GeoPoint(lower.Y(mid) + height / 2, mid);
                            double weight = height * (right - left);
                            sx += weight * mid;
                            sy += weight * point.Lat;
                            area += weight;
                            if (weight > best && result.Contains(point)) { best = weight; result.Centre = point; }
                            result.Strips.Add(new[] { new GeoPoint(lower.Y(left), left), new GeoPoint(lower.Y(right), right),
                                new GeoPoint(e.Y(right), right), new GeoPoint(e.Y(left), left) });
                        }
                    }
                    inside[e.Owner] = !inside[e.Owner];
                    count += inside[e.Owner] ? 1 : -1;
                    lower = e;
                }
                left = right;
            }
            if (area <= 0) return null;
            var centre = new GeoPoint(sy / area, sx / area);
            if (result.Contains(centre)) result.Centre = centre;
            else if (best == 0) return null;
            return result;
        }

        public static Dictionary<ChartSearch, SearchOverlap> Build(IEnumerable<ChartSearch> visible)
        {
            var groups = new Dictionary<ChartSearch, SearchOverlap>();
            foreach (var named in visible.Where(s => !string.IsNullOrWhiteSpace(s.Label)).GroupBy(s => s.Label.Trim(), StringComparer.OrdinalIgnoreCase))
            {
                var rest = named.ToList();
                while (rest.Count > 1)
                {
                    var component = new List<ChartSearch> { rest[0] };
                    rest.RemoveAt(0);
                    SearchOverlap pair = null;
                    for (int i = 0; i < component.Count; i++)
                        for (int j = rest.Count - 1; j >= 0; j--)
                        {
                            var overlap = Intersect(new List<ChartSearch> { component[i], rest[j] });
                            if (overlap == null) continue;
                            pair = overlap;
                            component.Add(rest[j]);
                            rest.RemoveAt(j);
                        }
                    var shared = component.Count > 2 ? Intersect(component) : pair;
                    if (shared != null) foreach (var s in component) groups.Add(s, shared);
                }
            }
            return groups;
        }
    }

    internal sealed partial class ChartData
    {
        public static int RecentFixLimit;
        public static readonly string[] Seasons = { "Winter", "Spring", "Summer", "Autumn" };

        public static int WindSeason(double? hours, int year, out float blend)
        {
            blend = 0;
            if (!hours.HasValue) return -1;
            double day = hours.Value / 24;
            int whole = (int)Math.Floor(day);
            // Only the Climate panel keeps the 365-day calendar when Realistic Skies is selected.
            var season = ChartWinds.SeasonAt(whole, ChartWinds.RealisticSkiesCalendar ? 92 : year);
            blend = (float)((season.SeasonDay - 1 + (day - whole)) / season.SeasonLength - 0.5);
            return Array.IndexOf(Seasons, season.Label);
        }

        private bool RecentFix(ChartNavigatorFix fix)
        {
            if (RecentFixLimit <= 0) return true;
            int count = 0;
            for (int i = NavigatorFixes.Count - 1; i >= 0; i--)
            {
                var other = NavigatorFixes[i];
                if (other == fix) return true;
                if (!other.Hidden && other.Tool == fix.Tool && ++count >= RecentFixLimit) return false;
            }
            return false;
        }

        public List<ChartNavigatorFix> SelectedFixes() =>
            NavigatorFixes.FindAll(f => IsSelected(f.Id) && Shown(f));

        public bool FixOverlap(out GeoPoint low, out GeoPoint high)
        {
            low = new GeoPoint(-90, -180);
            high = new GeoPoint(90, 180);
            if (Selection.Count < 2) return false;
            var fixes = SelectedFixes();
            if (fixes.Count != Selection.Count) return false;
            foreach (var f in fixes)
            {
                double error = f.Error + ChartVoyage.FixRoundingDeg;
                if (f.HasLat)
                {
                    low.Lat = Math.Max(low.Lat, f.FixLat.Value - error);
                    high.Lat = Math.Min(high.Lat, f.FixLat.Value + error);
                }
                if (f.HasLon)
                {
                    low.Lon = Math.Max(low.Lon, f.FixLon.Value - error);
                    high.Lon = Math.Min(high.Lon, f.FixLon.Value + error);
                }
            }
            return low.Lat < high.Lat && low.Lon < high.Lon;
        }

        public void PlotFixes(GeoPoint at)
        {
            var fixes = SelectedFixes();
            if (fixes.Count == 0 || fixes.Count != Selection.Count) return;
            var latest = fixes.OrderBy(f => f.T).Last();
            var point = AddManualTrackPoint(at.Lon, at.Lat);
            point.Boat = latest.Boat;
            point.Course = latest.Course;
            point.Knots = latest.Knots;
            point.WindDeg = latest.WindFrom;
            point.WindKnots = latest.WindKnots;
            point.WindSpeed = latest.WindSpeed;
            point.Day = latest.Day;
            point.Time = latest.Time;
            point.T = latest.T;
            if (point.HasTime)
            {
                Track.Remove(point);
                int insert = Track.Count;
                for (int i = Track.Count - 1; i >= 0; i--)
                {
                    if (!Track[i].HasTime) continue;
                    if (Track[i].T <= point.T) { insert = i + 1; break; }
                    insert = i;
                }
                Track.Insert(insert, point);
            }
            point.Extra = new Dictionary<string, object> { ["fromFixes"] = fixes.ConvertAll(f => (object)f.Id) };
            foreach (var f in fixes) f.Hidden = true;
        }

        private void RestoreFixes(List<string> doomed)
        {
            foreach (var p in Track)
                if (doomed.Contains(p.Id) && p.Extra?.Arr("fromFixes") is List<object> ids)
                    foreach (var fix in NavigatorFixes)
                        if (ids.Contains(fix.Id)) fix.Hidden = false;
        }

        public List<ChartTrackPoint> SelectedTrack()
        {
            var ids = new HashSet<string>(Selection);
            return Track.FindAll(p => ids.Contains(p.Id));
        }

        public bool CanConnect(List<ChartTrackPoint> points) =>
            points.Count == 2 && points[0].Source == points[1].Source &&
            Track.IndexOf(points[1]) == Track.IndexOf(points[0]) + 1 && ChartVoyage.IsBreak(points[0], points[1]);

        public void SaveTrackRoute(double tolerance)
        {
            var points = SelectedTrack();
            if (points.Count < 2 || points.Count != Selection.Count) return;
            var route = new ChartSavedRoute { Id = NewId("saved-route"), Name = "Route " + (SavedRoutes.Count + 1),
                CreatedAt = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
                Points = new List<ChartRoutePoint>() };
            foreach (var segment in ChartVoyage.TrackSegments(points))
            {
                int n = segment.Count;
                var keep = new bool[n];
                var lon = new double[n];
                lon[0] = segment[0].Lon;
                for (int i = 1; i < n; i++)
                    lon[i] = lon[i-1] + ChartVoyage.WrappedLonDelta(segment[i].Lon - segment[i-1].Lon);
                keep[0] = keep[n-1] = true;
                var stack = new Stack<(int, int)>();
                stack.Push((0, n-1));
                while (stack.Count > 0)
                {
                    var (a, b) = stack.Pop();
                    double max = tolerance;
                    int split = -1;
                    for (int i = a + 1; i < b; i++)
                    {
                        double nm = SegmentDistance(lon[i], segment[i].Lat, lon[a], segment[a].Lat, lon[b], segment[b].Lat) * MilesPerDegree;
                        if (nm > max) { max = nm; split = i; }
                    }
                    if (split < 0) continue;
                    keep[split] = true;
                    stack.Push((a, split));
                    stack.Push((split, b));
                }
                for (int i = 0; i < n; i++)
                {
                    if (!keep[i]) continue;
                    var p = segment[i];
                    route.Points.Add(new ChartRoutePoint { Id = NewId("route"), Lat = p.Lat, Lon = ChartVoyage.WrappedLonDelta(p.Lon),
                        Day = p.Day, Time = p.Time });
                }
            }
            Record();
            SavedRoutes.Add(route);
            Layers["routes"] = Layers["savedRoutes"] = true;
            Select(route.Id, false);
        }

        private readonly List<ChartSearch> overlapSnapshot = new List<ChartSearch>();
        private readonly List<ChartSearch> overlapSources = new List<ChartSearch>();
        private Dictionary<ChartSearch, SearchOverlap> overlaps;
        private double overlapScale;
        public Dictionary<ChartSearch, SearchOverlap> SearchLayout()
        {
            int i = 0;
            bool same = overlapScale == MilesPerDegree;
            foreach (var s in Searches)
            {
                if (!Shown(s)) continue;
                if (i >= overlapSources.Count || overlapSources[i] != s) { same = false; break; }
                var old = overlapSnapshot[i++];
                if (s.Lat != old.Lat || s.Lon != old.Lon || s.Bearing != old.Bearing || s.DistanceNm != old.DistanceNm ||
                    s.SpreadDeg != old.SpreadDeg || s.TolerancePct != old.TolerancePct || s.Label != old.Label) { same = false; break; }
            }
            if (same && i == overlapSources.Count && overlaps != null) return overlaps;
            overlapScale = MilesPerDegree;
            overlapSources.Clear();
            overlapSnapshot.Clear();
            foreach (var s in Searches)
                if (Shown(s)) { overlapSources.Add(s); overlapSnapshot.Add((ChartSearch)s.Clone()); }
            return overlaps = SearchOverlap.Build(overlapSources);
        }

        public bool ShowBoundary(ChartSearch search, SearchOverlap group) =>
            group == null || IsSelected(search.Id) || Layer("searchRedundantAreas");

        public GeoPoint SearchLineEnd(ChartSearch search, SearchOverlap group)
        {
            if (!ShowBoundary(search, group)) return group.Centre;
            ChartGeometry.SearchExtent(search, out _, out double far, out _, out _);
            return ChartGeometry.Destination(search.At, search.Bearing, far);
        }

        public void AnswerAreas(ChartFeature place)
        {
            if (!place.IsArea && !place.IsEncounter)
                ChartVoyage.ResolveAreas(this, place.Name, place.IslandId, manual: true);
        }

        public void Resolve(ChartItem source, GeoPoint point)
        {
            if (source == null || source.Locked || Item(source.Id) != source) return;
            if (source is ChartSearch s)
            {
                ChartGeometry.SearchExtent(s, out double near, out double far, out _, out _);
                AddFeature(new ChartFeature { Name = string.IsNullOrWhiteSpace(s.Label) ? "Resolved location" : s.Label,
                    IslandId = s.IslandId, ShowIsland = s.ShowIsland, BoatIds = s.BoatIds,
                    Notes = $"Resolved from a {ChartGeometry.FormatDirection(s.Bearing)} search, {near:0.##} to {far:0.##} nm." }, point.Lon, point.Lat);
                Searches.RemoveAll(other => other == s || (!other.Locked && !string.IsNullOrWhiteSpace(s.Label) &&
                    string.Equals(s.Label.Trim(), other.Label.Trim(), StringComparison.OrdinalIgnoreCase)));
            }
            else if (source is ChartFeature area && area.IsArea)
            {
                Record();
                area.Lat = Clamp(point.Lat, -90, 90);
                area.Lon = Clamp(point.Lon, -180, 180);
                area.RangeNm = 0;
                Layers["locations"] = true;
                AnswerAreas(area);
                Select(area.Id, false);
            }
        }
    }
}
