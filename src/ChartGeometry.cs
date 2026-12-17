using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace ChartroomAtSea
{
    /// <summary>A latitude and longitude, in degrees.</summary>
    internal struct GeoPoint
    {
        public double Lat, Lon;
        public GeoPoint(double lat, double lon) { Lat = lat; Lon = lon; }
    }

    /// <summary>
    /// Desktop Chartroom's sums on Sailwind's flat chart (model.mjs, dead-reckoning.mjs, gametime.mjs): miles are
    /// straight-line degrees times 140, bearings run clockwise from north.
    /// </summary>
    internal static class ChartGeometry
    {
        public const double MaxRangeNm = 252000;
        public const double DefaultSpreadDeg = 11.25, DefaultTolerancePct = 10;

        public static double DistanceNm(GeoPoint a, GeoPoint b) =>
            Math.Sqrt((b.Lon - a.Lon) * (b.Lon - a.Lon) + (b.Lat - a.Lat) * (b.Lat - a.Lat)) * ChartData.MilesPerDegree;

        public static double Bearing(GeoPoint a, GeoPoint b) =>
            (Math.Atan2(b.Lon - a.Lon, b.Lat - a.Lat) * 180 / Math.PI + 360) % 360;

        public static GeoPoint Destination(GeoPoint origin, double bearing, double nm)
        {
            double radians = bearing * Math.PI / 180, degrees = nm / ChartData.MilesPerDegree;
            return new GeoPoint(origin.Lat + Math.Cos(radians) * degrees, origin.Lon + Math.Sin(radians) * degrees);
        }

        public static double Normalize(double degrees) => ((degrees % 360) + 360) % 360;

        // The 32 points of the compass, 11.25° apart: "NbE" is north by east.
        public static readonly string[] CompassPoints = { "N", "NbE", "NNE", "NEbN", "NE", "NEbE", "ENE", "EbN", "E", "EbS", "ESE", "SEbE", "SE", "SEbS", "SSE", "SbE", "S", "SbW", "SSW", "SWbS", "SW", "SWbW", "WSW", "WbS", "W", "WbN", "WNW", "NWbW", "NW", "NWbN", "NNW", "NbW" };
        public const double CompassStep = 360.0 / 32;

        public static string CompassPoint(double degrees) =>
            CompassPoints[(int)Math.Round(Normalize(degrees) / CompassStep) % CompassPoints.Length];

        /// <summary>A bearing typed as degrees (0–360) or a compass point such as NE or NbE; false when unreadable.</summary>
        public static bool TryParseBearing(string input, out double bearing)
        {
            bearing = 0;
            string text = (input ?? "").Trim().ToUpperInvariant().Replace(',', '.');
            if (text.Length == 0) return false;
            for (int i = 0; i < CompassPoints.Length; i++)
                if (CompassPoints[i].ToUpperInvariant() == text) { bearing = i * CompassStep; return true; }
            text = text.TrimEnd('°', ' ', 'T');
            if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) || value < 0 || value > 360) return false;
            bearing = value % 360;
            return true;
        }

        /// <summary>Desktop's formatDirection: a compass point when the bearing is one, otherwise its degrees.</summary>
        public static string FormatDirection(double bearing)
        {
            double r = Math.Abs(bearing / CompassStep - Math.Round(bearing / CompassStep));
            return r < 1e-6 ? CompassPoint(bearing) : (Math.Round(bearing * 10) / 10).ToString("0.#", CultureInfo.InvariantCulture);
        }
        public static bool TryParseNumber(string text, double min, double max, out double value) =>
            double.TryParse((text ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value) && value >= min && value <= max;

        /// <summary>Hours as 2.5 or 2:30, above zero.</summary>
        public static bool TryParseHours(string text, out double hours)
        {
            text = (text ?? "").Trim();
            var clock = Regex.Match(text, @"^(\d+):(\d{1,2})$");
            hours = clock.Success
                ? int.Parse(clock.Groups[1].Value, CultureInfo.InvariantCulture) + int.Parse(clock.Groups[2].Value, CultureInfo.InvariantCulture) / 60.0
                : TryParseNumber(text, 0, 1e6, out double plain) ? plain : double.NaN;
            return !double.IsNaN(hours) && hours > 0;
        }

        // --- Game time: absolute hours since day 0 (gametime.mjs).

        /// <summary>"14:05", "14:05:30", "14 05" or "14.5" as hours, or NaN.</summary>
        public static double ParseClock(string text)
        {
            string value = (text ?? "").Trim().Replace(',', '.');
            if (value.Length == 0) return double.NaN;
            var parts = new List<string>(Regex.Split(value, @"[:\sh]+"));
            parts.RemoveAll(p => p.Length == 0);
            if (parts.Count == 1)
                return double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out double hours) && hours >= 0 && hours < 24 ? hours : double.NaN;
            if (parts.Count > 3 || parts.Exists(p => !Regex.IsMatch(p, @"^\d+(\.\d+)?$"))) return double.NaN;
            double h = double.Parse(parts[0], CultureInfo.InvariantCulture), m = double.Parse(parts[1], CultureInfo.InvariantCulture);
            double s = parts.Count > 2 ? double.Parse(parts[2], CultureInfo.InvariantCulture) : 0;
            if (h >= 24 || m >= 60 || s >= 60) return double.NaN;
            return h + m / 60 + s / 3600;
        }

        /// <summary>Absolute hours from a day field and a time field, or null when either is missing or unreadable.</summary>
        public static double? ParseDayTime(string dayText, string timeText)
        {
            var day = Regex.Match((dayText ?? "").Trim(), @"^(?:day\s*)?(\d{1,6})$", RegexOptions.IgnoreCase);
            double hours = ParseClock(timeText);
            if (!day.Success || double.IsNaN(hours)) return null;
            return int.Parse(day.Groups[1].Value, CultureInfo.InvariantCulture) * 24 + hours;
        }

        public static string FormatGameTime(double? t)
        {
            if (t == null || double.IsNaN(t.Value) || double.IsInfinity(t.Value)) return "";
            int day = (int)Math.Floor(t.Value / 24);
            int minutes = (int)Math.Floor(((t.Value - day * 24) % 24 + 24) % 24 * 60 + 1e-6);
            return "day " + day + " " + (minutes / 60).ToString("00", CultureInfo.InvariantCulture) + ":" + (minutes % 60).ToString("00", CultureInfo.InvariantCulture);
        }

        // --- Routes (summarizeRoute). Charts here never take the short way round the world; a circumnavigation
        // chart from desktop keeps its setting but is drawn leg by leg as plotted.

        internal sealed class Leg
        {
            public int Index;
            public GeoPoint From, To, Mid;
            public double Nm, Bearing;
        }

        public static List<Leg> Legs(IList<GeoPoint> points)
        {
            var legs = new List<Leg>();
            for (int i = 1; i < points.Count; i++)
            {
                GeoPoint from = points[i - 1], to = points[i];
                legs.Add(new Leg
                {
                    Index = i, From = from, To = to, Mid = new GeoPoint((from.Lat + to.Lat) / 2, (from.Lon + to.Lon) / 2),
                    Nm = DistanceNm(from, to), Bearing = Bearing(from, to)
                });
            }
            return legs;
        }

        public static double TotalNm(IList<GeoPoint> points)
        {
            double total = 0;
            foreach (var leg in Legs(points)) total += leg.Nm;
            return total;
        }

        // --- Search areas: a rough heading and distance from where they were given.

        public static void SearchExtent(ChartSearch search, out double nearNm, out double farNm, out GeoPoint centre, out double widthNm)
        {
            double margin = search.DistanceNm * search.TolerancePct / 100;
            nearNm = Math.Max(0, search.DistanceNm - margin);
            farNm = search.DistanceNm + margin;
            centre = Destination(search.At, search.Bearing, search.DistanceNm);
            widthNm = 2 * farNm * Math.Sin(Math.Min(search.SpreadDeg, 90) * Math.PI / 180);
        }

        public static GeoPoint SearchCentre(ChartSearch search) => Destination(search.At, search.Bearing, search.DistanceNm);

        public static bool InsideSearch(ChartSearch search, GeoPoint point)
        {
            SearchExtent(search, out double near, out double far, out _, out _);
            double nm = DistanceNm(search.At, point);
            if (nm < near || nm > far) return false;
            double offset = Math.Abs(((Bearing(search.At, point) - search.Bearing + 540) % 360) - 180);
            return offset <= search.SpreadDeg;
        }

        /// <summary>The wedge's outline: the far arc out, then the near arc back.</summary>
        public static List<GeoPoint> SearchOutline(ChartSearch search)
        {
            SearchExtent(search, out double near, out double far, out _, out _);
            double from = search.Bearing - search.SpreadDeg, to = search.Bearing + search.SpreadDeg;
            int steps = Math.Max(2, (int)Math.Ceiling((to - from) / 2));
            var outline = new List<GeoPoint>();
            for (int i = 0; i <= steps; i++) outline.Add(Destination(search.At, from + (to - from) * i / steps, far));
            for (int i = 0; i <= steps; i++) outline.Add(Destination(search.At, to - (to - from) * i / steps, near));
            return outline;
        }

        // --- Dead reckoning (dead-reckoning.mjs).

        public static GeoPoint DeadReckon(GeoPoint origin, double course, double speedKn, double hours, out double nm)
        {
            nm = Math.Max(0, speedKn) * Math.Max(0, hours);
            var end = Destination(origin, course, nm);
            // A run across the chart's east or west edge comes back in from the other side.
            end.Lon = ((end.Lon + 180) % 360 + 360) % 360 - 180;
            return end;
        }

        /// <summary>The possible error: a share of every mile sailed, on top of the start's own error.</summary>
        public static double DrSigma(double originSigma, double percent, double nm) =>
            Math.Max(0, originSigma) + Math.Max(0, percent) / 100 * nm;
    }
}
