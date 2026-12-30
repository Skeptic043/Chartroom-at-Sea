using System;
using System.Collections.Generic;

namespace ChartroomAtSea
{
    /// <summary>
    /// Sailwind's regional trade winds (including Border Expander's southern bands) and the Climate mod's seasonal
    /// wind model, matching desktop Chartroom's <c>tradeWindAt</c>, <c>climate-winds.mjs</c>, and <c>seasons.mjs</c>.
    /// </summary>
    internal static class ChartWinds
    {
        internal struct WindVector
        {
            public string Zone;
            public double East, North;
        }

        internal struct ClimateSettings
        {
            public int YearLength;
            public int MaxWindSpeed;
        }

        internal struct SeasonInfo
        {
            public string Label;
            public int SeasonDay;
            public int SeasonLength;
        }

        public const int MinLat = 25, MaxLat = 50, MinLon = -15, MaxLon = 35;
        public const int DefaultYearLength = 92, DefaultMaxWindSpeed = 22;

        private struct WindBand
        {
            public string Zone;
            public double MinLon, MaxLon, MinLat, MaxLat, East, North;
        }

        // Border Expander's trade winds sorted smallest-area first, so narrower bands win where they overlap.
        private static readonly WindBand[] BorderExpanderBands =
        {
            new WindBand { Zone = "emerald",       MinLon = -2,   MaxLon = 200, MinLat = 30,  MaxLat = 32,  East = -1,   North = -0.5 },
            new WindBand { Zone = "alankh",        MinLon = -200, MaxLon = -2,  MinLat = 30,  MaxLat = 33,  East = 0.75, North = 0.75 },
            new WindBand { Zone = "southWesterly", MinLon = -200, MaxLon = 200, MinLat = -60, MaxLat = -33, East = 1,    North = -0.5 },
            new WindBand { Zone = "southEasterly", MinLon = -200, MaxLon = 200, MinLat = -30, MaxLat = 15,  East = -1,   North = 0.5 },
            new WindBand { Zone = "aestrin",       MinLon = -200, MaxLon = 200, MinLat = 33,  MaxLat = 90,  East = 1,    North = 0.5 },
        };

        public static bool InsideClimateBox(double lat, double lon) =>
            lat >= MinLat && lat <= MaxLat && lon >= MinLon && lon <= MaxLon;

        public static WindVector? TradeWindAt(double lat, double lon, bool borderExpander)
        {
            if (borderExpander)
            {
                foreach (var band in BorderExpanderBands)
                    if (lon >= band.MinLon && lon < band.MaxLon && lat >= band.MinLat && lat < band.MaxLat)
                        return new WindVector { Zone = band.Zone, East = band.East, North = band.North };
                return null;
            }
            if (lat < 30) return null;
            if (lat > 33) return new WindVector { Zone = "aestrin", East = 1, North = 0.5 };
            if (lon < -2) return new WindVector { Zone = "alankh", East = 0.75, North = 0.75 };
            if (lat < 32) return new WindVector { Zone = "emerald", East = -1, North = -0.5 };
            return null;
        }

        // Climate's large pressure systems, each with winter and summer [lon, lat, amplitude, sx, sy, tiltDeg].
        private static readonly double[][][] PressureSystems =
        {
            new[] { new[] { -3.0, 27.0, 3.0, 5.0, 3.0, 45.0 },    new[] { -1.0, 27.0, 1.0, 7.0, 4.0, 45.0 } },
            new[] { new[] { 10.0, 33.0, 5.0, 15.0, 7.5, -10.0 },  new[] { 10.0, 36.0, 5.0, 15.0, 7.5, 10.0 } },
            new[] { new[] { -17.0, 36.0, 4.0, 4.0, 8.0, 0.0 },    new[] { -14.0, 33.0, -4.0, 5.0, 10.0, 0.0 } },
            new[] { new[] { -7.0, 41.0, -3.0, 5.0, 7.0, -45.0 },  new[] { -6.0, 39.0, -2.0, 4.0, 6.0, -30.0 } },
            new[] { new[] { 6.0, 44.0, -5.0, 12.0, 6.0, 0.0 },    new[] { 12.0, 46.0, -2.0, 10.0, 7.0, 0.0 } },
            new[] { new[] { 10.0, 5.0, -3.0, 20.0, 15.0, -10.0 }, new[] { 10.0, 20.0, -7.0, 20.0, 15.0, 10.0 } },
            new[] { new[] { -2.0, 33.0, -3.5, 5.0, 5.0, 0.0 },    new[] { -5.0, 35.0, 0.0, 5.0, 5.0, 0.0 } },
        };

        private const double DegToRad = Math.PI / 180.0;
        private static readonly double CosInflow = Math.Cos(15.0 * DegToRad);
        private static readonly double SinInflow = Math.Sin(15.0 * DegToRad);

        public static WindVector? ClimateWind(double lat, double lon, double day, ClimateSettings settings)
        {
            if (!InsideClimateBox(lat, lon)) return null;
            int year = settings.YearLength > 0 ? settings.YearLength : DefaultYearLength;
            int maxSpeed = settings.MaxWindSpeed > 0 ? settings.MaxWindSpeed : DefaultMaxWindSpeed;
            double alpha = 0.5 * (1.0 - Math.Cos(2.0 * Math.PI * day / year));
            double dPdLon = 0, dPdLat = 0;
            foreach (var pair in PressureSystems)
            {
                double[] w = pair[0], s = pair[1];
                double x0 = w[0] + (s[0] - w[0]) * alpha;
                double y0 = w[1] + (s[1] - w[1]) * alpha;
                double amp = w[2] + (s[2] - w[2]) * alpha;
                double sx = w[3] + (s[3] - w[3]) * alpha;
                double sy = w[4] + (s[4] - w[4]) * alpha;
                double tilt = (w[5] + (s[5] - w[5]) * alpha) * DegToRad;
                double sx2 = sx * sx, sy2 = sy * sy;
                double c = Math.Cos(tilt), sn = Math.Sin(tilt);
                double dx = lon - x0, dy = lat - y0;
                double xp = dx * c + dy * sn;
                double yp = -dx * sn + dy * c;
                double p = amp * Math.Exp(-0.5 * (xp * xp / sx2 + yp * yp / sy2));
                dPdLon += p * (-(xp * c / sx2) + (yp * sn / sy2));
                dPdLat += p * (-(xp * sn / sx2) - (yp * c / sy2));
            }
            double u = -maxSpeed * dPdLat;
            double v = maxSpeed * dPdLon;
            return new WindVector
            {
                Zone = "climate",
                East = u * CosInflow - v * SinInflow,
                North = u * SinInflow + v * CosInflow
            };
        }

        private static readonly Dictionary<long, double> strongestCache = new Dictionary<long, double>();

        public static double StrongestClimateWind(ClimateSettings settings)
        {
            int year = settings.YearLength > 0 ? settings.YearLength : DefaultYearLength;
            int maxSpeed = settings.MaxWindSpeed > 0 ? settings.MaxWindSpeed : DefaultMaxWindSpeed;
            long key = ((long)year << 32) | (uint)maxSpeed;
            if (strongestCache.TryGetValue(key, out double cached)) return cached;
            double strongest = 0;
            int step = Math.Max(1, (int)Math.Round(year / 46.0));
            for (int day = 0; day < year; day += step)
            {
                for (int lat = MinLat; lat <= MaxLat; lat++)
                {
                    for (int lon = MinLon; lon <= MaxLon; lon++)
                    {
                        var wind = ClimateWind(lat, lon, day, settings);
                        if (!wind.HasValue) continue;
                        double speed = Math.Sqrt(wind.Value.East * wind.Value.East + wind.Value.North * wind.Value.North);
                        if (speed > strongest) strongest = speed;
                    }
                }
            }
            strongestCache[key] = strongest;
            return strongest;
        }

        public static ClimateSettings SettingsFor(ChartData chart)
        {
            int year = DefaultYearLength, maxSpeed = DefaultMaxWindSpeed;
            var cl = chart?.Recording?.Obj("climate");
            if (cl != null)
            {
                double? yl = cl.Num("yearLength");
                if (yl.HasValue && Math.Round(yl.Value) == 365) year = 365;
                double? ms = cl.Num("maxWindSpeed");
                if (ms.HasValue && ms.Value > 0 && Math.Abs(ms.Value - Math.Round(ms.Value)) < 1e-6)
                    maxSpeed = (int)Math.Round(ms.Value);
            }
            return new ClimateSettings { YearLength = year, MaxWindSpeed = maxSpeed };
        }

        public static bool? CustomWindsFlag(ChartData chart)
        {
            var cl = chart?.Recording?.Obj("climate");
            if (cl != null && cl.TryGetValue("customWinds", out var raw) && raw is bool b) return b;
            return null;
        }

        public static int ClimateWindsDay(ChartData chart)
        {
            int year = SettingsFor(chart).YearLength;
            if (chart != null && chart.ClimateDay.HasValue)
                return ((chart.ClimateDay.Value % year) + year) % year;
            if (chart?.Track != null)
            {
                for (int i = chart.Track.Count - 1; i >= 0; i--)
                {
                    if (chart.Track[i].T.HasValue)
                    {
                        int d = (int)Math.Floor(chart.Track[i].T.Value / 24.0);
                        return ((d % year) + year) % year;
                    }
                }
            }
            return 0;
        }

        public static bool RealisticSkiesCalendar { get; set; }

        private static readonly (string Label, int Start)[] Climate92 =
        {
            ("Winter", 0), ("Spring", 23), ("Summer", 46), ("Autumn", 69)
        };

        private static readonly (string Label, int Start)[] RealisticSkies92 =
        {
            ("Autumn", 0), ("Winter", 23), ("Spring", 46), ("Summer", 69)
        };

        private static readonly (string Label, int Start)[] Climate365 =
        {
            ("Spring", 81), ("Summer", 172), ("Autumn", 264), ("Winter", 355)
        };

        public static SeasonInfo SeasonAt(int day, int yearLength)
        {
            int year = yearLength == 365 ? 365 : 92;
            var starts = year == 365 ? Climate365 : RealisticSkiesCalendar ? RealisticSkies92 : Climate92;
            int doy = ((day % year) + year) % year;
            int index = starts.Length - 1;
            for (int i = 0; i < starts.Length; i++)
                if (doy >= starts[i].Start) index = i;
            int start = starts[index].Start;
            int end = starts[(index + 1) % starts.Length].Start;
            int length = ((end - start) % year + year) % year;
            if (length == 0) length = year;
            int into = ((doy - start) % year + year) % year;
            return new SeasonInfo { Label = starts[index].Label, SeasonDay = into + 1, SeasonLength = length };
        }

        // Desktop's Climate wind-map colour stops: calm blue through green and yellow to strong red.
        public static readonly (float R, float G, float B)[] RampStops =
        {
            (0x3b / 255f, 0x6f / 255f, 0xd8 / 255f),
            (0x22 / 255f, 0xa7 / 255f, 0xc9 / 255f),
            (0x36 / 255f, 0xb3 / 255f, 0x6a / 255f),
            (0xd9 / 255f, 0xc2 / 255f, 0x3a / 255f),
            (0xe8 / 255f, 0x86 / 255f, 0x2f / 255f),
            (0xd2 / 255f, 0x3a / 255f, 0x2a / 255f),
        };

        public static (float R, float G, float B) RampRgb(double strength)
        {
            double clamped = Math.Max(0.0, Math.Min(1.0, strength));
            double pos = clamped * (RampStops.Length - 1);
            int idx = Math.Min(RampStops.Length - 2, (int)Math.Floor(pos));
            float t = (float)(pos - idx);
            var a = RampStops[idx];
            var b = RampStops[idx + 1];
            return (a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t);
        }

        // --- Leg and route prevailing wind analysis (mirrors desktop src/wind-analysis.mjs).

        internal sealed class ZoneShare
        {
            public string Zone, FromCompass;
            public double TowardDeg, Nm;
            public int Pct;
        }

        public const double MsToKnots = 1.943844;

        internal sealed class WindAnalysis
        {
            public string Mode, SeasonLabel, AvgFromCompass;
            public double TotalNm, CoveredNm, NoWindNm, OutsideCoverageNm;
            public double? AvgTowardDeg, AvgSpeedMs, AvgSpeedKn;
            public int DownwindPct, CrosswindPct, UpwindPct, NoWindPct, OutsideCoveragePct;
            public List<ZoneShare> Zones = new List<ZoneShare>();
        }

        private static readonly double[] ClimateLatBounds = { MinLat, MaxLat };
        private static readonly double[] ClimateLonBounds = { MinLon, MaxLon };
        private static readonly double[] VanillaLatBounds = { 30, 32, 33 };
        private static readonly double[] VanillaLonBounds = { -2 };
        private static readonly double[] ExpandedLatBounds = { -60, -33, -30, 15, 30, 32, 33, 90 };
        private static readonly double[] ExpandedLonBounds = { -200, -2, 200 };

        public static string ClassifyRelativeWind(double courseDeg, double windTowardDeg)
        {
            double diff = Math.Abs(((windTowardDeg - courseDeg + 540.0) % 360.0) - 180.0);
            if (diff <= 45.0) return "downwind";
            if (diff < 135.0) return "crosswind";
            return "upwind";
        }

        private static double TowardDegrees(double east, double north) =>
            (Math.Atan2(east, north) * 180.0 / Math.PI + 360.0) % 360.0;

        public static WindAnalysis AnalyzeLeg(GeoPoint from, GeoPoint to, ChartData chart, double speedKn = 0, double startNm = 0)
        {
            if (chart == null) return null;
            return AnalyzeLegs(new[] { new ChartGeometry.Leg { From = from, To = to, Nm = ChartGeometry.DistanceNm(from, to), Bearing = ChartGeometry.Bearing(from, to) } }, chart, speedKn, startNm);
        }

        public static WindAnalysis AnalyzeRoute(IList<GeoPoint> points, ChartData chart, double speedKn = 0)
        {
            if (chart == null || points == null || points.Count < 2) return null;
            double effectiveSpeed = speedKn > 0 ? speedKn : chart.SpeedKn;
            return AnalyzeLegs(ChartGeometry.Legs(points), chart, effectiveSpeed, 0);
        }

        public static WindAnalysis AnalyzeLegs(IList<ChartGeometry.Leg> legs, ChartData chart, double speedKn = 0, double startNm = 0)
        {
            if (chart == null || legs == null || legs.Count == 0) return null;
            bool climate = chart.Layer("climateWinds");
            bool trade = !climate && chart.Layer("tradeWinds");
            if (!climate && !trade) return null;
            bool borderExpander = chart.Layer("expandedWinds");
            int day = climate ? ClimateWindsDay(chart) : 0;
            ClimateSettings settings = climate ? SettingsFor(chart) : default;
            string seasonLabel = climate ? SeasonAt(day, settings.YearLength).Label : "";
            return AnalyzeLegsCore(legs, climate, borderExpander, day, settings, seasonLabel, speedKn, startNm);
        }

        private static string ClimateSeasonRangeLabel(double startDay, double elapsedDays, int yearLength, string fallback)
        {
            int year = yearLength > 0 ? yearLength : DefaultYearLength;
            if (elapsedDays >= year * 0.75) return "Year-round";
            string startSeason = SeasonAt((int)Math.Floor(startDay), year).Label;
            string endSeason = SeasonAt((int)Math.Floor(startDay + elapsedDays), year).Label;
            if (!string.IsNullOrEmpty(startSeason) && !string.IsNullOrEmpty(endSeason) && startSeason != endSeason)
                return startSeason + " to " + endSeason;
            return !string.IsNullOrEmpty(startSeason) ? startSeason : (fallback ?? "");
        }

        public static WindAnalysis AnalyzeLegsCore(IList<ChartGeometry.Leg> legs, bool isClimate, bool borderExpander, int climateDay, ClimateSettings climateSettings, string seasonLabel = "", double speedKn = 0, double startNm = 0)
        {
            if (legs == null || legs.Count == 0) return null;
            var valid = new List<(ChartGeometry.Leg Leg, double StartNm)>();
            double totalNm = 0;
            foreach (var leg in legs)
            {
                if (leg == null || leg.Nm <= 1e-6) continue;
                valid.Add((leg, totalNm));
                totalNm += leg.Nm;
            }
            if (valid.Count == 0 || totalNm <= 1e-9) return null;

            double offsetNm = startNm > 0 ? startNm : 0;
            double DayAtNm(double nm) => speedKn > 0 ? climateDay + (offsetNm + nm) / (speedKn * 24.0) : climateDay;

            double coveredNm = 0, noWindNm = 0, outsideNm = 0;
            double downwindNm = 0, crosswindNm = 0, upwindNm = 0;
            double speedSumNm = 0, eastSumNm = 0, northSumNm = 0;
            var zoneMap = new Dictionary<string, ZoneShare>();

            foreach (var (leg, legStartNm) in valid)
            {
                double legDays = isClimate && speedKn > 0 ? leg.Nm / (speedKn * 24.0) : 0;
                var splits = WindSplits(leg.From, leg.To, isClimate, borderExpander, legDays);
                for (int i = 0; i < splits.Count - 1; i++)
                {
                    double midT = (splits[i] + splits[i + 1]) * 0.5;
                    double subNm = leg.Nm * (splits[i + 1] - splits[i]);
                    double lat = leg.From.Lat + (leg.To.Lat - leg.From.Lat) * midT;
                    double lon = leg.From.Lon + (leg.To.Lon - leg.From.Lon) * midT;
                    double sampleDay = isClimate ? DayAtNm(legStartNm + leg.Nm * midT) : climateDay;
                    var wind = isClimate ? ClimateWind(lat, lon, sampleDay, climateSettings) : TradeWindAt(lat, lon, borderExpander);
                    double speed = wind.HasValue ? Math.Sqrt(wind.Value.East * wind.Value.East + wind.Value.North * wind.Value.North) : 0;
                    if (speed <= 1e-9)
                    {
                        if (isClimate) outsideNm += subNm;
                        else noWindNm += subNm;
                        continue;
                    }
                    coveredNm += subNm;
                    double toward = TowardDegrees(wind.Value.East, wind.Value.North);
                    string cat = ClassifyRelativeWind(leg.Bearing, toward);
                    if (cat == "downwind") downwindNm += subNm;
                    else if (cat == "crosswind") crosswindNm += subNm;
                    else upwindNm += subNm;
                    if (isClimate)
                    {
                        speedSumNm += speed * subNm;
                        eastSumNm += wind.Value.East * subNm;
                        northSumNm += wind.Value.North * subNm;
                    }
                    else if (zoneMap.TryGetValue(wind.Value.Zone, out var share)) share.Nm += subNm;
                    else zoneMap[wind.Value.Zone] = new ZoneShare
                    {
                        Zone = wind.Value.Zone,
                        TowardDeg = toward,
                        FromCompass = ChartGeometry.CompassPoint(toward + 180.0),
                        Nm = subNm
                    };
                }
            }

            int Pct(double nm) => (int)Math.Round(nm / totalNm * 100.0);

            string effectiveSeason = isClimate && speedKn > 0
                ? ClimateSeasonRangeLabel(DayAtNm(0), totalNm / (speedKn * 24.0), climateSettings.YearLength, seasonLabel)
                : (seasonLabel ?? "");

            var result = new WindAnalysis
            {
                Mode = isClimate ? "climate" : "trade",
                SeasonLabel = effectiveSeason,
                TotalNm = totalNm,
                CoveredNm = coveredNm,
                NoWindNm = noWindNm,
                OutsideCoverageNm = outsideNm,
                DownwindPct = Pct(downwindNm),
                CrosswindPct = Pct(crosswindNm),
                UpwindPct = Pct(upwindNm),
                NoWindPct = Pct(noWindNm),
                OutsideCoveragePct = Pct(outsideNm)
            };

            if (!isClimate)
            {
                var zones = new List<ZoneShare>(zoneMap.Values);
                zones.Sort((a, b) => b.Nm.CompareTo(a.Nm));
                foreach (var z in zones) z.Pct = Pct(z.Nm);
                result.Zones = zones;
            }
            else if (coveredNm > 1e-9)
            {
                double avgE = eastSumNm / coveredNm, avgN = northSumNm / coveredNm;
                if (Math.Sqrt(avgE * avgE + avgN * avgN) > 1e-9)
                {
                    double avgToward = TowardDegrees(avgE, avgN);
                    result.AvgTowardDeg = avgToward;
                    result.AvgFromCompass = ChartGeometry.CompassPoint(avgToward + 180.0);
                }
                result.AvgSpeedMs = speedSumNm / coveredNm;
                result.AvgSpeedKn = result.AvgSpeedMs.Value * MsToKnots;
            }
            return result;
        }

        private static List<double> WindSplits(GeoPoint p0, GeoPoint p1, bool isClimate, bool borderExpander, double legDays = 0)
        {
            double[] lats = isClimate ? ClimateLatBounds : borderExpander ? ExpandedLatBounds : VanillaLatBounds;
            double[] lons = isClimate ? ClimateLonBounds : borderExpander ? ExpandedLonBounds : VanillaLonBounds;
            var ts = new List<double> { 0.0, 1.0 };
            double dLat = p1.Lat - p0.Lat, dLon = p1.Lon - p0.Lon;
            // Include the coverage edges even when a Climate sample straddles them, and sample densely enough for multi-day passages.
            if (isClimate)
            {
                int geoSteps = (int)Math.Ceiling(Math.Sqrt(dLat * dLat + dLon * dLon) / 0.25);
                int timeSteps = legDays > 0 ? (int)Math.Ceiling(legDays / 2.0) : 1;
                int steps = Math.Min(120, Math.Max(geoSteps, timeSteps));
                for (int i = 1; i < steps; i++) ts.Add((double)i / steps);
            }
            if (Math.Abs(dLat) > 1e-12)
                foreach (double lat in lats) { double t = (lat - p0.Lat) / dLat; if (t > 1e-9 && t < 1.0 - 1e-9) ts.Add(t); }
            if (Math.Abs(dLon) > 1e-12)
                foreach (double lon in lons) { double t = (lon - p0.Lon) / dLon; if (t > 1e-9 && t < 1.0 - 1e-9) ts.Add(t); }
            ts.Sort();
            var unique = new List<double> { ts[0] };
            for (int i = 1; i < ts.Count; i++)
                if (ts[i] - unique[unique.Count - 1] > 1e-9) unique.Add(ts[i]);
            return unique;
        }
    }
}
