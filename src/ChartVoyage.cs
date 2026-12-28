using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ChartroomAtSea
{
    /// <summary>A recorded or manually marked position along the chart's track.</summary>
    internal sealed class ChartTrackPoint : ChartItem
    {
        public string Name = "";
        public string Day = "", Time = "", Wind = "", Boat = "", Source = "voyage", Event = "", MarkId = "";
        public double? T, Utc, WindDeg, WindKnots, WindSpeed, Course, Knots, Hull;
        public bool NewSession, NewGame, JoinPrevious;

        public bool HasTime => T.HasValue && !double.IsNaN(T.Value) && !double.IsInfinity(T.Value);
        public bool IsManual => Event == "mark" || Event == "race-start" || Event == "race-checkpoint" || Event == "race-finish" || Source == "manual";
        public ChartTrackPoint Copy() => (ChartTrackPoint)Clone();

        // A recording is replayed on reconnect. Retain the original reading when a
        // position moves so the edited tail still identifies the last imported line.
        public (double? Time, double Lat, double Lon) Reading
        {
            get
            {
                var raw = Extra?.Obj("recordedPosition");
                return raw == null ? (T, Lat, Lon) : (raw.Num("t"), raw.Num("lat") ?? Lat, raw.Num("lon") ?? Lon);
            }
        }

        public void RememberReading(ChartTrackPoint original)
        {
            if (Source != "voyage" || Extra?.Obj("recordedPosition") != null) return;
            var reading = original.Reading;
            Extra = Extra == null ? new Dictionary<string, object>() : new Dictionary<string, object>(Extra);
            Extra["recordedPosition"] = new Dictionary<string, object> { ["t"] = reading.Time, ["lat"] = reading.Lat, ["lon"] = reading.Lon };
        }
    }

    /// <summary>A Virtual Crew navigator position fix: latitude, longitude, or both, with error margin.</summary>
    internal sealed class ChartNavigatorFix : ChartItem
    {
        public double? T, Utc, FixLat, FixLon;
        public double Error;
        public string Source = "virtualcrew", Tool = "quadrant", Session = "", Navigator = "", Day = "", Time = "", Sky = "", Boat = "";
        public bool ShowLabel = true, Hidden;
        public double? Course, Knots, WindFrom, WindKnots, WindSpeed;

        public bool HasLat => FixLat.HasValue && !double.IsNaN(FixLat.Value);
        public bool HasLon => FixLon.HasValue && !double.IsNaN(FixLon.Value);

        public string Key =>
            !string.IsNullOrEmpty(Session)
                ? "session|" + Session
                : Tool + "|" + (T ?? 0).ToString("F4", CultureInfo.InvariantCulture) + "|" +
                  (HasLat ? FixLat.Value.ToString("G17", CultureInfo.InvariantCulture) : "") + "|" +
                  (HasLon ? FixLon.Value.ToString("G17", CultureInfo.InvariantCulture) : "");

        public static bool ShouldReplaceSession(ChartNavigatorFix existing, ChartNavigatorFix incoming)
        {
            if (existing == null) return true;
            if (incoming == null) return false;
            double existingT = existing.T ?? double.NaN;
            double incomingT = incoming.T ?? double.NaN;
            if (double.IsNaN(incomingT)) return false;
            if (double.IsNaN(existingT)) return true;
            bool existingHasUtc = existing.Utc.HasValue && existing.Utc.Value > 0;
            bool incomingHasUtc = incoming.Utc.HasValue && incoming.Utc.Value > 0;
            if (incomingT != existingT)
            {
                // The later recording wins: reloading an older save turns the game's clock back, and the sight is taken again.
                if (existingHasUtc && incomingHasUtc && incoming.Utc.Value != existing.Utc.Value) return incoming.Utc.Value > existing.Utc.Value;
                return incomingT > existingT;
            }
            // Equal game time: protect a complete fix from being replaced by a partial one.
            bool existingComplete = existing.HasLat && existing.HasLon;
            bool incomingComplete = incoming.HasLat && incoming.HasLon;
            if (existingComplete && !incomingComplete) return false;
            if (incomingComplete && !existingComplete) return true;
            // Same game time and completeness: prefer the later recording timestamp where available.
            if (existingHasUtc && incomingHasUtc) return incoming.Utc.Value > existing.Utc.Value;
            if (incomingHasUtc && !existingHasUtc) return true;
            return false;
        }

        public bool ApplyUpdateFrom(ChartNavigatorFix incoming)
        {
            if (!ShouldReplaceSession(this, incoming)) return false;
            T = incoming.T; Utc = incoming.Utc; Day = incoming.Day; Time = incoming.Time;
            Sky = incoming.Sky; Tool = incoming.Tool; Navigator = incoming.Navigator;
            FixLat = incoming.FixLat; FixLon = incoming.FixLon;
            Lat = incoming.Lat; Lon = incoming.Lon; Error = incoming.Error;
            Boat = incoming.Boat; Course = incoming.Course; Knots = incoming.Knots;
            WindFrom = incoming.WindFrom; WindKnots = incoming.WindKnots; WindSpeed = incoming.WindSpeed;
            return true;
        }

        public ChartNavigatorFix Copy() => (ChartNavigatorFix)Clone();
    }

    /// <summary>One leg of the Virtual Crew navigator's dead reckoning. Its place is the end of the leg; only its name can be changed.</summary>
    internal sealed class ChartNavigatorLeg : ChartItem
    {
        public string Name = "", Day = "", Time = "", Navigator = "";
        public double T, FromLat, FromLon, Heading, Knots, Hours, Error;

        /// <summary>A leg from a recording or a saved chart, or null without a time and both ends.</summary>
        public static ChartNavigatorLeg Read(Dictionary<string, object> json, double? t, string day, string time, string id = null)
        {
            double? fromLat = json.Num("fromLat"), fromLon = json.Num("fromLon"), lat = json.Num("lat"), lon = json.Num("lon");
            if (!t.HasValue || !ChartVoyage.RecordedCoord(fromLat, fromLon) || !ChartVoyage.RecordedCoord(lat, lon)) return null;
            double Measured(string key) => json.Num(key) is double value && value >= 0 ? value : 0;
            string F4(double value) => value.ToString("F4", CultureInfo.InvariantCulture);
            return new ChartNavigatorLeg
            {
                // From the recording itself, so desktop gives the same leg the same id.
                Id = string.IsNullOrEmpty(id) ? "leg-" + F4(t.Value) + "-" + F4(lat.Value) + "-" + F4(lon.Value) : id,
                T = t.Value, Day = day, Time = time,
                FromLat = fromLat.Value, FromLon = fromLon.Value, Lat = lat.Value, Lon = lon.Value,
                Heading = ChartVoyage.NormalizeDeg(json.Num("heading") ?? 0), Knots = Measured("knots"), Hours = Measured("hours"),
                Error = Measured("error"), Navigator = ChartVoyage.Clean(json.Str("navigator"), 60), Name = ChartVoyage.Clean(json.Str("name"), 100), Locked = json.Bool("locked") ?? false
            };
        }
    }

    /// <summary>A timed port arrival or departure from Voyage Recorder.</summary>
    internal sealed class ChartVisit
    {
        public string Kind = "arrive", Port = "";
        public int Island = -1;
        public double T;
        public double? Utc;

        public string Key => Kind + "|" + Port + "|" + T.ToString("F4", CultureInfo.InvariantCulture);
        public ChartVisit Clone() => (ChartVisit)MemberwiseClone();
    }

    /// <summary>Another player's (or earlier) .voyage.json overlaid on the chart for comparison.</summary>
    internal sealed class ChartComparison
    {
        public const int MaxComparisons = 12;
        public const int MaxComparedPoints = 200000;
        public static readonly string[] Palette = { "#56b4e9", "#cc3311", "#e69f00", "#882255", "#332288", "#999999" };

        public string Id = "", Name = "", Note = "", Color = "#56b4e9", Game = "";
        public bool Shown = true;
        public double Start;
        public bool DetailWind, DetailPorts = true, DetailNotes = true;
        public Dictionary<string, object> World;
        public List<ChartTrackPoint> Points = new List<ChartTrackPoint>();
        public List<ChartVisit> Visits = new List<ChartVisit>();
        public List<ChartNote> Notes = new List<ChartNote>();

        public double DurationHours => Points.Count >= 2 && Points[Points.Count - 1].HasTime ? Math.Max(0, Points[Points.Count - 1].T.Value - Start) : 0;

        public ChartComparison Clone()
        {
            var copy = (ChartComparison)MemberwiseClone();
            copy.Points = Points.ConvertAll(p => p.Copy());
            copy.Visits = Visits.ConvertAll(v => v.Clone());
            copy.Notes = Notes.ConvertAll(n => (ChartNote)n.Clone());
            return copy;
        }
    }

    /// <summary>State carried across incremental reads of a Voyage Recorder JSONL file.</summary>
    internal sealed class VoyageCarry
    {
        public bool NewSession;
        public string Game;
        public bool Vanilla;
    }

    internal sealed class VoyagePortEvent
    {
        public string Port = "", Day = "", Time = "";
        public int Island = -1;
        public double Lat, Lon;
        public double? OffsetLat, OffsetLon;
        public bool Vanilla;
        public string[] Boats;
    }

    internal sealed class VoyageLandfallEvent
    {
        public string Source = "", IslandId = "", Name = "", Day = "", Time = "", Prefab = "";
        public int? Yaw;
        public double Lat, Lon, IslandLat, IslandLon;
        public double? OffsetLat, OffsetLon;
        public bool Vanilla;
        public string[] Boats;
    }

    internal sealed class VoyageMissionEvent
    {
        public string Origin = "", Destination = "", Day = "", Time = "";
        public int DestinationIsland = -1;
        public double OriginLat, OriginLon;
        public double? Heading, Miles, ApproxLat, ApproxLon;
        // The game clock the miles were read at (Voyage Recorder 0.5.1 and later).
        public double? Clock;
        public int? Points, Decimals;
    }

    internal sealed class VoyageReadResult
    {
        public List<ChartTrackPoint> Points = new List<ChartTrackPoint>();
        public List<VoyagePortEvent> Ports = new List<VoyagePortEvent>();
        public List<VoyageLandfallEvent> Landfalls = new List<VoyageLandfallEvent>();
        public List<VoyageMissionEvent> Missions = new List<VoyageMissionEvent>();
        public List<ChartNote> Notes = new List<ChartNote>();
        public List<ChartVisit> Visits = new List<ChartVisit>();
        public List<ChartNavigatorFix> Fixes = new List<ChartNavigatorFix>();
        public List<ChartNavigatorLeg> Legs = new List<ChartNavigatorLeg>();
        public Dictionary<string, object> Session;
        public Dictionary<string, object> Climate;
        public Dictionary<string, string> Keys;
        public List<string> Undone = new List<string>();
        public bool StoppedAtNewGame;
    }

    internal struct SailedStatsResult
    {
        public double DistanceNm;
        public double MovingHours;
        public double? AverageKn;
    }

    /// <summary>
    /// Pure Voyage Recorder JSONL parser, discovery matcher, track segmentation, and .voyage.json comparison
    /// helpers, matching desktop Chartroom's model.mjs, track.mjs, discoveries.mjs and voyages.mjs.
    /// </summary>
    internal static class ChartVoyage
    {
        public static readonly string[] DefaultOnLayers =
        {
            "track", "trackLines", "trackVoyageRecorder", "trackVoyageAutomaticLocations",
            "trackVoyageManualLocations", "trackWinds", "navigatorFixes", "navigatorTrack"
        };

        public static readonly string[] DefaultOffLayers = { "trackKey", "keyOverlay" };

        public const double FixRoundingDeg = 0.125;
        public const double FixLineHalfDeg = 1.0;
        public const double FixAnchorHours = 12.0;

        private const double MaxPlausibleKn = 1000.0;
        private const double MaxGapHours = 24.0;
        private const double NearNm = 2.0;
        private const double UntimedJumpNm = 60.0;
        private const double SameOriginNm = 1.0;
        private const double SameIslandDeg = 0.001;
        private const int MaxNoteLength = 20000;

        public static double NormalizeDeg(double deg) => ((deg % 360.0) + 360.0) % 360.0;

        public static double WrappedLonDelta(double delta) => ((delta + 180.0) % 360.0 + 360.0) % 360.0 - 180.0;

        public static string ClockText(double hours)
        {
            // Rounded down as desktop does, so a synced item has the same time in both.
            int totalMinutes = (int)Math.Floor(hours * 60.0 + 1e-6);
            int h = ((totalMinutes / 60) % 24 + 24) % 24;
            int m = ((totalMinutes % 60) + 60) % 60;
            return h.ToString("00", CultureInfo.InvariantCulture) + ":" + m.ToString("00", CultureInfo.InvariantCulture);
        }

        private static readonly string[] Compass16 =
            { "N", "NNE", "NE", "ENE", "E", "ESE", "SE", "SSE", "S", "SSW", "SW", "WSW", "W", "WNW", "NW", "NNW" };

        public static string CompassPoint(double deg) => Compass16[(int)Math.Round(NormalizeDeg(deg) / 22.5) % 16];

        private static string[] StringsFrom(List<object> raw)
        {
            if (raw == null || raw.Count == 0) return null;
            var items = new List<string>(raw.Count);
            foreach (var entry in raw)
                if (entry is string s && s.Trim().Length > 0) items.Add(s.Trim());
            return items.Count > 0 ? items.ToArray() : null;
        }

        private static bool Finite(double? v) => v.HasValue && !double.IsNaN(v.Value) && !double.IsInfinity(v.Value);
        private static bool ValidCoord(double? lat, double? lon) => Finite(lat) && Finite(lon) && lat.Value >= -90 && lat.Value <= 90 && lon.Value >= -180 && lon.Value <= 180;
        internal static bool RecordedCoord(double? lat, double? lon) => Finite(lat) && Finite(lon) && lat.Value >= -90 && lat.Value <= 90 && lon.Value >= -360 && lon.Value <= 360;

        internal static string Clean(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = s.Trim();
            return s.Length > max ? s.Substring(0, max) : s;
        }

        public static string SameNameKey(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var sb = new StringBuilder(text.Length);
            foreach (char c in text)
                if (char.IsLetterOrDigit(c)) sb.Append(char.ToLowerInvariant(c));
            return sb.ToString();
        }

        public static bool SameName(string a, string b)
        {
            string ka = SameNameKey(a), kb = SameNameKey(b);
            return ka.Length > 0 && ka == kb;
        }

        private static Dictionary<string, string> ReadKeys(Dictionary<string, object> obj)
        {
            if (obj == null) return null;
            var map = new Dictionary<string, string>();
            foreach (var k in new[] { "record", "location", "marker" })
            {
                string val = Clean(obj.Str(k), 40);
                if (val.Length > 0) map[k] = val;
            }
            return map.Count > 0 ? map : null;
        }

        /// <summary>Parses a run of Voyage Recorder JSONL lines, updating <paramref name="carry"/>.</summary>
        public static VoyageReadResult ReadVoyageRecorder(string text, VoyageCarry carry = null, bool latestGame = false, bool stopAtNewGame = false)
        {
            carry = carry ?? new VoyageCarry();
            var result = new VoyageReadResult();
            bool newSession = carry.NewSession;
            string game = carry.Game;
            bool vanilla = carry.Vanilla;
            bool newGame = false;

            if (!string.IsNullOrEmpty(text))
            {
                foreach (var raw in text.Split('\n'))
                {
                    string line = raw.Trim();
                    if (!line.StartsWith("{", StringComparison.Ordinal)) continue;
                    Dictionary<string, object> rec;
                    try { rec = SimpleJson.ParseObject(line); }
                    catch { continue; }
                    if (rec == null) continue;

                    string type = rec.Str("type", "");
                    if (type == "session")
                    {
                        newSession = true;
                        string named = rec.Str("game", "") ?? "";
                        if (game != null && named != game)
                        {
                            if (stopAtNewGame)
                            {
                                result.StoppedAtNewGame = true;
                                break;
                            }
                            newGame = true;
                            if (latestGame)
                            {
                                result.Points.Clear();
                                result.Ports.Clear();
                                result.Landfalls.Clear();
                                result.Missions.Clear();
                                result.Notes.Clear();
                                result.Visits.Clear();
                                result.Fixes.Clear();
                                result.Legs.Clear();
                            }
                        }
                        game = named;
                        var session = new Dictionary<string, object> { ["game"] = named };
                        if (rec.Obj("world") is Dictionary<string, object> w) session["world"] = w;
                        if (rec.Arr("plugins") is List<object> pl) session["plugins"] = pl;
                        if (rec.Obj("climate") is Dictionary<string, object> cl) session["climate"] = cl;
                        if (rec.Obj("terraIncognita") is Dictionary<string, object> ti) session["terraIncognita"] = ti;
                        if (rec.Arr("islandOffsets") is List<object> io) session["islandOffsets"] = io;
                        if (rec.Obj("keys") is Dictionary<string, object> ks) session["keys"] = ks;
                        result.Session = session;
                        vanilla = rec.Obj("world")?.Str("kind") == "vanilla";
                        result.Climate = null;
                        var parsedKeys = ReadKeys(rec.Obj("keys"));
                        if (parsedKeys != null) result.Keys = parsedKeys;
                        continue;
                    }
                    if (type == "climate")
                    {
                        if (rec.Obj("climate") is Dictionary<string, object> cl)
                        {
                            if (result.Session != null) result.Session["climate"] = cl;
                            else result.Climate = cl;
                        }
                        continue;
                    }
                    if (type == "keys")
                    {
                        var parsedKeys = ReadKeys(rec.Obj("keys"));
                        if (parsedKeys != null) result.Keys = parsedKeys;
                        continue;
                    }
                    if (type == "undo")
                    {
                        string id = Clean(rec.Str("id"), 40);
                        if (id.Length > 0)
                        {
                            int idx = result.Points.FindIndex(p => p.MarkId == id);
                            if (idx >= 0) result.Points.RemoveAt(idx);
                            else result.Undone.Add(id);
                        }
                        continue;
                    }

                    int? dayInt = rec.Int("day");
                    string day = dayInt.HasValue && dayInt.Value >= 0 ? dayInt.Value.ToString(CultureInfo.InvariantCulture) : "";
                    double? hours = rec.Num("hour");
                    double? t = day.Length > 0 && Finite(hours) ? dayInt.Value * 24.0 + hours.Value : (double?)null;
                    string time = t.HasValue ? ClockText(hours.Value) : "";
                    double? utc = rec.Num("utc");
                    if (utc.HasValue && (!Finite(utc) || utc.Value <= 0)) utc = null;

                    if (type == "landfall")
                    {
                        double? lat = rec.Num("lat"), lon = rec.Num("lon");
                        double? iLat = rec.Num("islandLat"), iLon = rec.Num("islandLon");
                        string src = Clean(rec.Str("source"), 40), iid = Clean(rec.Str("islandId"), 120);
                        if (t.HasValue && hours.Value >= 0 && hours.Value < 24 && ValidCoord(lat, lon) && ValidCoord(iLat, iLon) && src.Length > 0 && iid.Length > 0)
                        {
                            double? oLat = rec.Num("offsetLat"), oLon = rec.Num("offsetLon");
                            result.Landfalls.Add(new VoyageLandfallEvent
                            {
                                Source = src, IslandId = iid, Name = Clean(rec.Str("name"), 100),
                                Day = day, Time = time, Lat = lat.Value, Lon = lon.Value,
                                IslandLat = iLat.Value, IslandLon = iLon.Value,
                                OffsetLat = src != "terra-incognita" && Finite(oLat) && Finite(oLon) ? oLat : null,
                                OffsetLon = src != "terra-incognita" && Finite(oLat) && Finite(oLon) ? oLon : null,
                                Prefab = Clean(rec.Str("prefab"), 80), Yaw = rec.Int("yaw"), Vanilla = vanilla,
                                Boats = StringsFrom(rec.Arr("boats"))
                            });
                        }
                        continue;
                    }
                    if (type == "fix")
                    {
                        string tool = Clean(rec.Str("tool"), 40);
                        double? fLat = rec.Num("lat"), fLon = rec.Num("lon"), err = rec.Num("error");
                        bool hasLat = Finite(fLat) && fLat.Value >= -90 && fLat.Value <= 90;
                        bool hasLon = Finite(fLon) && fLon.Value >= -360 && fLon.Value <= 360;
                        if (t.HasValue && tool.Length > 0 && (hasLat || hasLon) && Finite(err) && err.Value >= 0)
                        {
                            string sessionLabel = Clean(rec.Str("session"), 40);
                            var parsed = new ChartNavigatorFix
                            {
                                Id = sessionLabel.Length > 0 ? "fix-session-" + sessionLabel : ChartData.NewId("fix"),
                                T = t, Utc = utc, Day = day, Time = time,
                                Source = Clean(rec.Str("source", "virtualcrew"), 40),
                                Tool = tool, Session = sessionLabel,
                                Navigator = Clean(rec.Str("navigator"), 60),
                                Sky = Clean(rec.Str("sky"), 40),
                                FixLat = hasLat ? fLat : null, FixLon = hasLon ? fLon : null,
                                Lat = hasLat ? fLat.Value : double.NaN, Lon = hasLon ? fLon.Value : double.NaN,
                                Error = err.Value, Locked = true,
                                Boat = Clean(rec.Str("boat"), 60),
                                Course = Finite(rec.Num("course")) ? NormalizeDeg(rec.Num("course").Value) : (double?)null,
                                Knots = Finite(rec.Num("knots")) && rec.Num("knots").Value >= 0 ? rec.Num("knots") : null,
                                WindFrom = Finite(rec.Num("windFrom")) ? NormalizeDeg(rec.Num("windFrom").Value) : (double?)null,
                                WindKnots = Finite(rec.Num("windKnots")) && rec.Num("windKnots").Value >= 0 ? rec.Num("windKnots") : null,
                                WindSpeed = Finite(rec.Num("windSpeed")) && rec.Num("windSpeed").Value >= 0 ? rec.Num("windSpeed") : null
                            };
                            int sameSession = sessionLabel.Length > 0 ? result.Fixes.FindIndex(old => old.Session == sessionLabel) : -1;
                            if (sameSession >= 0)
                            {
                                if (ChartNavigatorFix.ShouldReplaceSession(result.Fixes[sameSession], parsed))
                                    result.Fixes[sameSession] = parsed;
                            }
                            else result.Fixes.Add(parsed);
                        }
                        continue;
                    }
                    if (type == "reckoning")
                    {
                        var leg = ChartNavigatorLeg.Read(rec, t, day, time);
                        if (leg != null) result.Legs.Add(leg);
                        continue;
                    }
                    if ((type == "port" || type == "depart") && Clean(rec.Str("port"), 100).Length > 0 && t.HasValue)
                    {
                        result.Visits.Add(new ChartVisit
                        {
                            Kind = type == "port" ? "arrive" : "depart",
                            Port = Clean(rec.Str("port"), 100),
                            Island = rec.Int("island") ?? -1,
                            T = t.Value, Utc = utc
                        });
                    }
                    if (type == "note")
                    {
                        double? lat = rec.Num("lat"), lon = rec.Num("lon");
                        string rid = Clean(rec.Str("id"), 40);
                        if (RecordedCoord(lat, lon) && rid.Length > 0)
                        {
                            string body = rec.Str("text", "") ?? "";
                            if (body.Length > MaxNoteLength) body = body.Substring(0, MaxNoteLength);
                            var extra = new Dictionary<string, object> { ["recorderId"] = rid };
                            if (t.HasValue) extra["t"] = t.Value;
                            result.Notes.Add(new ChartNote
                            {
                                Id = ChartData.NewId("note"),
                                Lat = lat.Value, Lon = lon.Value, Day = day, Time = time,
                                Name = "", Text = body, Extra = extra
                            });
                        }
                        continue;
                    }
                    if (type == "port")
                    {
                        double? lat = rec.Num("lat"), lon = rec.Num("lon");
                        string port = Clean(rec.Str("port"), 100);
                        if (ValidCoord(lat, lon) && port.Length > 0)
                        {
                            double? oLat = rec.Num("offsetLat"), oLon = rec.Num("offsetLon");
                            result.Ports.Add(new VoyagePortEvent
                            {
                                Port = port, Island = rec.Int("island") ?? -1,
                                Day = day, Time = time, Lat = lat.Value, Lon = lon.Value,
                                OffsetLat = Finite(oLat) && Finite(oLon) ? oLat : null,
                                OffsetLon = Finite(oLat) && Finite(oLon) ? oLon : null,
                                Vanilla = vanilla,
                                Boats = StringsFrom(rec.Arr("boats"))
                            });
                        }
                        continue;
                    }
                    if (type == "mission")
                    {
                        double? oLat = rec.Num("originLat"), oLon = rec.Num("originLon");
                        string dest = Clean(rec.Str("destination"), 100);
                        if (ValidCoord(oLat, oLon) && dest.Length > 0)
                        {
                            double? heading = rec.Num("heading"), miles = rec.Num("miles");
                            int? pts = rec.Int("points"), dec = rec.Int("decimals");
                            double? aLat = rec.Num("approxLat"), aLon = rec.Num("approxLon");
                            result.Missions.Add(new VoyageMissionEvent
                            {
                                Origin = Clean(rec.Str("origin"), 100), Destination = dest,
                                DestinationIsland = rec.Int("destinationIsland") ?? -1,
                                Day = day, Time = time, OriginLat = oLat.Value, OriginLon = oLon.Value,
                                Heading = Finite(heading) && pts.HasValue && pts.Value > 0 ? NormalizeDeg(heading.Value) : (double?)null,
                                Points = Finite(heading) && pts.HasValue && pts.Value > 0 ? pts : null,
                                Miles = Finite(miles) && miles.Value > 0 ? miles : null,
                                Clock = rec.Num("clock") is double clock && Finite(clock) && clock > 0 ? clock : (double?)null,
                                ApproxLat = ValidCoord(aLat, aLon) && dec.HasValue ? aLat : null,
                                ApproxLon = ValidCoord(aLat, aLon) && dec.HasValue ? aLon : null,
                                Decimals = ValidCoord(aLat, aLon) && dec.HasValue ? dec : null
                            });
                        }
                        continue;
                    }
                    if (type != "position") continue;
                    double? pLat = rec.Num("lat"), pLon = rec.Num("lon");
                    if (!RecordedCoord(pLat, pLon)) continue;

                    double? windFrom = rec.Num("windFrom");
                    double? windDeg = Finite(windFrom) ? NormalizeDeg(windFrom.Value + 180.0) : (double?)null;
                    double? knots = rec.Num("knots"), course = rec.Num("course"), hull = rec.Num("hull");
                    double? windKn = rec.Num("windKnots"), windSp = rec.Num("windSpeed");
                    var pt = new ChartTrackPoint
                    {
                        Id = ChartData.NewId("track"),
                        Locked = true,
                        Lat = pLat.Value, Lon = pLon.Value,
                        Day = day, Time = time, T = t, Utc = utc,
                        WindDeg = windDeg, Wind = windDeg.HasValue ? CompassPoint(windDeg.Value) : "",
                        WindKnots = Finite(windKn) && windKn.Value >= 0 ? windKn : null,
                        WindSpeed = Finite(windSp) && windSp.Value >= 0 ? windSp : null,
                        Boat = Clean(rec.Str("boat"), 60),
                        Course = Finite(course) ? NormalizeDeg(course.Value) : (double?)null,
                        Knots = Finite(knots) && knots.Value >= 0 ? knots : null,
                        Hull = Finite(hull) && hull.Value >= 0 && hull.Value <= 100 ? hull : null,
                        Event = Clean(rec.Str("event"), 30),
                        MarkId = Clean(rec.Str("id"), 40),
                        Source = "voyage",
                        NewSession = newSession,
                        NewGame = newGame
                    };
                    result.Points.Add(pt);
                    newSession = false;
                    newGame = false;
                }
            }

            carry.NewSession = newSession;
            carry.Game = game;
            carry.Vanilla = vanilla;
            return result;
        }

        // --- Track segmentation & stats (matching desktop track.mjs)

        private static double TrackLegNm(ChartTrackPoint a, ChartTrackPoint b)
        {
            double dx = WrappedLonDelta(b.Lon - a.Lon), dy = b.Lat - a.Lat;
            return Math.Sqrt(dx * dx + dy * dy) * ChartData.MilesPerDegree;
        }

        /// <summary>Whether a slot's log, in order, holds anything of this game beyond where its recording started.</summary>
        public static bool HasRecordingOf(IEnumerable<string> chunks, string game)
        {
            if (string.IsNullOrEmpty(game)) return false;
            var carry = new VoyageCarry();
            bool found = false;
            foreach (string chunk in chunks)
            {
                string before = carry.Game;
                var read = ReadVoyageRecorder(chunk, carry, latestGame: true);
                if (carry.Game != before) found = false;
                found |= read.Points.Exists(p => p.Event != "start") || read.Ports.Count + read.Landfalls.Count + read.Missions.Count
                    + read.Notes.Count + read.Visits.Count + read.Fixes.Count + read.Legs.Count > 0;
            }
            return found && carry.Game == game;
        }

        public static bool IsBreak(ChartTrackPoint previous, ChartTrackPoint point)
        {
            if (previous == null || (point.Source ?? "") != (previous.Source ?? "")) return true;
            if (point.JoinPrevious) return false;
            if (point.NewSession) return true;
            double nm = TrackLegNm(previous, point);
            if (!previous.HasTime || !point.HasTime) return nm > UntimedJumpNm;
            double hours = point.T.Value - previous.T.Value;
            if (hours < 0 || hours > MaxGapHours) return true;
            if (nm <= NearNm) return false;
            return hours == 0 || nm / hours > MaxPlausibleKn;
        }

        public static List<List<ChartTrackPoint>> TrackSegments(IList<ChartTrackPoint> points)
        {
            var segments = new List<List<ChartTrackPoint>>();
            List<ChartTrackPoint> current = null;
            ChartTrackPoint previous = null;
            for (int i = 0; i < points.Count; i++)
            {
                var p = points[i];
                if (IsBreak(previous, p))
                {
                    current = new List<ChartTrackPoint>();
                    segments.Add(current);
                }
                current.Add(p);
                previous = p;
            }
            return segments;
        }

        public static SailedStatsResult SailedStats(IList<ChartTrackPoint> points)
        {
            double dist = 0, timedNm = 0, hours = 0;
            ChartTrackPoint prev = null;
            for (int i = 0; i < points.Count; i++)
            {
                var p = points[i];
                if (prev != null && !IsBreak(prev, p))
                {
                    double nm = TrackLegNm(prev, p);
                    dist += nm;
                    if (prev.HasTime && p.HasTime)
                    {
                        timedNm += nm;
                        hours += p.T.Value - prev.T.Value;
                    }
                }
                prev = p;
            }
            return new SailedStatsResult { DistanceNm = dist, MovingHours = hours, AverageKn = hours > 0 ? timedNm / hours : (double?)null };
        }

        public static bool SameTrackPosition(ChartTrackPoint a, ChartTrackPoint b)
        {
            if (a.Source != b.Source || a.Event != b.Event || a.MarkId != b.MarkId || a.Utc != b.Utc) return false;
            var x = a.Reading;
            var y = b.Reading;
            if (Math.Abs(x.Lat - y.Lat) >= 1e-7 || Math.Abs(x.Lon - y.Lon) >= 1e-7) return false;
            return x.Time.HasValue ? y.Time.HasValue && Math.Abs(x.Time.Value - y.Time.Value) < 1e-6 : !y.Time.HasValue;
        }

        public static List<ChartTrackPoint> JoinRecording(List<ChartTrackPoint> existing, List<ChartTrackPoint> incoming, out bool matched)
        {
            matched = false;
            if (incoming == null || incoming.Count == 0) return new List<ChartTrackPoint>();
            string src = incoming[0].Source ?? "";
            ChartTrackPoint last = null;
            for (int i = existing.Count - 1; i >= 0; i--)
                if ((existing[i].Source ?? "") == src) { last = existing[i]; break; }
            if (last == null) return new List<ChartTrackPoint>(incoming);
            int idx = -1;
            for (int i = incoming.Count - 1; i >= 0; i--)
                if (SameTrackPosition(incoming[i], last)) { idx = i; break; }
            if (idx < 0) return new List<ChartTrackPoint>(incoming);
            matched = true;
            var fresh = new List<ChartTrackPoint>(incoming.Count - idx - 1);
            for (int i = idx + 1; i < incoming.Count; i++) fresh.Add(incoming[i]);
            return fresh;
        }

        // --- .voyage.json comparison parser & elapsed-time interpolation (matching voyages.mjs / compare.mjs)

        public static ChartComparison ParseVoyageFile(Dictionary<string, object> json, string fallbackName, int colorIndex = 0)
        {
            if (json == null) throw new FormatException("Not a valid voyage file.");
            if (json.Str("format") != "sailwind-voyage") throw new FormatException("Not a Sailwind voyage file.");
            int ver = json.Int("version") ?? 0;
            if (ver != 1) throw new FormatException("Unsupported voyage file version " + ver + ".");
            var rawPoints = json.Arr("points");
            if (rawPoints == null || rawPoints.Count < 2) throw new FormatException("Voyage file has fewer than two positions.");
            if (rawPoints.Count > ChartComparison.MaxComparedPoints) throw new FormatException("Voyage file has too many positions.");

            var points = new List<ChartTrackPoint>(rawPoints.Count);
            foreach (var entry in rawPoints)
            {
                if (!(entry is Dictionary<string, object> p)) continue;
                double? lat = p.Num("lat"), lon = p.Num("lon"), t = p.Num("t");
                if (!RecordedCoord(lat, lon) || !Finite(t)) continue;
                double? wf = p.Num("windFrom");
                double? wd = Finite(wf) ? NormalizeDeg(wf.Value + 180.0) : (double?)null;
                int day = (int)Math.Floor(t.Value / 24.0);
                double hr = t.Value - day * 24.0;
                points.Add(new ChartTrackPoint
                {
                    Id = ChartData.NewId("cmp"),
                    Locked = true,
                    Lat = lat.Value, Lon = lon.Value, T = t.Value, Utc = p.Num("utc"),
                    Day = day >= 0 ? day.ToString(CultureInfo.InvariantCulture) : "",
                    Time = ClockText(hr),
                    WindDeg = wd, Wind = wd.HasValue ? CompassPoint(wd.Value) : "",
                    WindKnots = p.Num("windKnots"), WindSpeed = p.Num("windSpeed"),
                    Boat = Clean(p.Str("boat"), 60),
                    Course = p.Num("course"), Knots = p.Num("knots"), Hull = p.Num("hull"),
                    Event = Clean(p.Str("event"), 30),
                    Source = "voyage",
                    NewSession = p.Bool("newSession") ?? false
                });
            }
            if (points.Count < 2) throw new FormatException("Voyage file has fewer than two valid positions.");

            var visits = new List<ChartVisit>();
            foreach (var entry in json.Arr("visits") ?? new List<object>())
            {
                if (!(entry is Dictionary<string, object> v)) continue;
                double? vt = v.Num("t");
                string port = Clean(v.Str("port"), 100);
                if (!Finite(vt) || port.Length == 0) continue;
                visits.Add(new ChartVisit
                {
                    Kind = v.Str("kind") == "depart" ? "depart" : "arrive",
                    Port = port, Island = v.Int("island") ?? -1, T = vt.Value, Utc = v.Num("utc")
                });
            }

            var notes = new List<ChartNote>();
            foreach (var entry in json.Arr("notes") ?? new List<object>())
            {
                if (!(entry is Dictionary<string, object> n)) continue;
                double? nLat = n.Num("lat"), nLon = n.Num("lon");
                if (!RecordedCoord(nLat, nLon)) continue;
                var extra = new Dictionary<string, object>();
                if (Finite(n.Num("t"))) extra["t"] = n.Num("t").Value;
                notes.Add(new ChartNote { Id = ChartData.NewId("note"), Lat = nLat.Value, Lon = nLon.Value, Text = n.Str("text", ""), Extra = extra.Count > 0 ? extra : null });
            }

            string name = Clean(json.Str("name"), 80);
            if (name.Length == 0) name = Clean(fallbackName, 80);
            if (name.Length == 0) name = "Voyage";
            string color = json.Str("color");
            if (string.IsNullOrEmpty(color) || Array.IndexOf(ChartComparison.Palette, color) < 0)
                color = ChartComparison.Palette[Math.Abs(colorIndex) % ChartComparison.Palette.Length];

            var details = json.Obj("details");
            return new ChartComparison
            {
                Id = Clean(json.Str("id"), 120) is string cid && cid.Length > 0 ? cid : ChartData.NewId("compare"),
                Name = name,
                Note = Clean(json.Str("note"), 500),
                Color = color,
                Shown = json.Bool("shown") ?? true,
                Start = Finite(json.Num("start")) ? json.Num("start").Value : points[0].T.Value,
                DetailWind = details?.Bool("wind") ?? false,
                DetailPorts = details?.Bool("ports") ?? true,
                DetailNotes = details?.Bool("notes") ?? true,
                Game = Clean(json.Str("game"), 64),
                World = json.Obj("world"),
                Points = points,
                Visits = visits,
                Notes = notes
            };
        }

        /// <summary>Interpolated position along a track at <paramref name="elapsedHours"/> after <paramref name="startT"/>.</summary>
        public static GeoPoint? PositionAtElapsed(IList<ChartTrackPoint> points, double startT, double elapsedHours)
        {
            if (points == null || points.Count == 0) return null;
            double target = startT + Math.Max(0, elapsedHours);
            ChartTrackPoint prev = null;
            for (int i = 0; i < points.Count; i++)
            {
                var p = points[i];
                if (!p.HasTime) continue;
                if (p.T.Value >= target)
                {
                    if (prev == null || IsBreak(prev, p) || p.T.Value <= prev.T.Value) return p.At;
                    double f = (target - prev.T.Value) / (p.T.Value - prev.T.Value);
                    return new GeoPoint(prev.Lat + (p.Lat - prev.Lat) * f, prev.Lon + WrappedLonDelta(p.Lon - prev.Lon) * f);
                }
                prev = p;
            }
            return prev?.At;
        }

        // --- Navigator fix anchor resolution (matching desktop fixes.mjs)

        public static GeoPoint FixFocus(ChartData chart, ChartNavigatorFix fix, out bool anchored)
        {
            anchored = false;
            if (fix.HasLat && fix.HasLon) return new GeoPoint(fix.FixLat.Value, fix.FixLon.Value);
            double? t = fix.T;
            double? bestLat = null, bestLon = null, bestT = null;
            if (t.HasValue)
            {
                void Consider(double candT, double? lat, double? lon)
                {
                    if (candT > t.Value || t.Value - candT > FixAnchorHours) return;
                    if (fix.HasLat ? !Finite(lon) : !Finite(lat)) return;
                    if (!bestT.HasValue || candT > bestT.Value) { bestT = candT; bestLat = lat; bestLon = lon; }
                }
                foreach (var p in chart.Track) if (p.HasTime) Consider(p.T.Value, p.Lat, p.Lon);
                foreach (var d in chart.DrPositions) if (d.T.HasValue) Consider(d.T.Value, d.Lat, d.Lon);
                foreach (var f in chart.NavigatorFixes) if (f.T.HasValue) Consider(f.T.Value, f.FixLat, f.FixLon);
            }
            if (fix.HasLat)
            {
                anchored = bestLon.HasValue;
                return new GeoPoint(fix.FixLat.Value, bestLon ?? chart.ViewLon);
            }
            anchored = bestLat.HasValue;
            return new GeoPoint(bestLat ?? chart.ViewLat, fix.FixLon ?? chart.ViewLon);
        }

        // --- Discovery application (matching desktop discoveries.mjs)

        private static IslandCatalog.Island IslandForNumber(int number)
        {
            if (number <= 0) return null;
            foreach (var isl in IslandCatalog.All)
                if (isl.Number == number) return isl;
            return null;
        }

        private static GeoPoint? DiscoveryOutline(IslandCatalog.Island island, double? offsetLat, double? offsetLon, bool vanilla)
        {
            if (island == null) return null;
            if (Finite(offsetLat) && Finite(offsetLon))
            {
                double lat = island.Lat + offsetLat.Value, lon = island.Lon + offsetLon.Value;
                if (ValidCoord(lat, lon)) return new GeoPoint(lat, lon);
            }
            return vanilla ? new GeoPoint(island.Lat, island.Lon) : (GeoPoint?)null;
        }

        private static bool NearRoot(double aLat, double aLon, double bLat, double bLon) =>
            Math.Sqrt((aLat - bLat) * (aLat - bLat) + (aLon - bLon) * (aLon - bLon)) <= SameIslandDeg;

        private static bool MatchesDiscovery(ChartFeature f, string source, string islandId, string catalogId, string name, double rootLat, double rootLon)
        {
            if (f.IsArea || f.IsEncounter) return false;
            if (f.Extra != null && f.Extra.TryGetValue("discovery", out var dObj) && dObj is Dictionary<string, object> d)
            {
                if (!string.IsNullOrEmpty(source))
                {
                    return d.Str("source") == source && d.Str("islandId") == islandId &&
                           NearRoot(d.Num("islandLat") ?? double.NaN, d.Num("islandLon") ?? double.NaN, rootLat, rootLon);
                }
                return d.Str("source") == "native" && SameName(f.Name, name) &&
                       NearRoot(d.Num("islandLat") ?? double.NaN, d.Num("islandLon") ?? double.NaN, rootLat, rootLon);
            }
            if (string.IsNullOrEmpty(source)) return SameName(f.Name, name);
            if (!string.IsNullOrEmpty(catalogId) && f.IslandId == catalogId && NearRoot(f.Lat, f.Lon, rootLat, rootLon)) return true;
            return SameName(f.Name, name) && NearRoot(f.Lat, f.Lon, rootLat, rootLon);
        }

        internal static void ResolveAreas(ChartData chart, string name, string catalogId, double? pLat = null, double? pLon = null, bool manual = false)
        {
            bool hasPoint = pLat.HasValue && pLon.HasValue;
            var pt = hasPoint ? new GeoPoint(pLat.Value, pLon.Value) : default;
            Predicate<ChartFeature> matchArea = area =>
                (!manual || !area.Locked) && area.IsArea && SameName(area.Name, name) &&
                (!hasPoint || ChartGeometry.DistanceNm(area.At, pt) <= area.RangeNm);
            Predicate<ChartSearch> matchSearch = search =>
                (!manual || !search.Locked) &&
                ((!string.IsNullOrEmpty(catalogId) && search.IslandId == catalogId) || SameName(search.Label, name)) &&
                (!hasPoint || ChartGeometry.InsideSearch(search, pt));
            chart.Features.RemoveAll(matchArea);
            chart.Searches.RemoveAll(matchSearch);
            if (manual) return;
            chart.ApplyToHistory(s => { s.Features.RemoveAll(matchArea); s.Searches.RemoveAll(matchSearch); });
        }

        /// <summary>Applies a parsed Voyage Recorder batch to <paramref name="chart"/> outside undo.</summary>
        public static bool ApplyToChart(ChartData chart, VoyageReadResult found, bool firstRun)
        {
            bool changed = false;

            if (found.Session != null)
            {
                chart.Recording = found.Session;
                chart.ApplyToHistory(s => s.Recording = found.Session);
                changed = true;
            }
            else if (found.Climate != null && chart.Recording != null) { chart.Recording["climate"] = found.Climate; changed = true; }
            if (found.Keys != null) { chart.RecorderKeys = found.Keys; changed = true; }

            // Undone manual marks leave the track.
            if (found.Undone.Count > 0)
            {
                var undone = new HashSet<string>(found.Undone);
                int removed = chart.Track.RemoveAll(p => !string.IsNullOrEmpty(p.MarkId) && undone.Contains(p.MarkId));
                chart.ApplyToHistory(s => s.Track.RemoveAll(p => !string.IsNullOrEmpty(p.MarkId) && undone.Contains(p.MarkId)));
                if (removed > 0) changed = true;
            }

            // New visits (deduped by visitKey).
            if (found.Visits.Count > 0)
            {
                var known = new HashSet<string>();
                foreach (var v in chart.Visits) known.Add(v.Key);
                foreach (var v in found.Visits)
                    if (known.Add(v.Key))
                    {
                        chart.Visits.Add(v);
                        chart.ApplyToHistory(s => { if (!s.Visits.Exists(old => old.Key == v.Key)) s.Visits.Add(v); });
                        changed = true;
                    }
            }

            // New recorder notes (deduped by recorderId and dismissedNotes).
            if (found.Notes.Count > 0)
            {
                var known = new HashSet<string>(chart.DismissedNotes);
                foreach (var n in chart.Notes)
                    if (n.Extra != null && n.Extra.TryGetValue("recorderId", out var r) && r is string rs) known.Add(rs);
                foreach (var n in found.Notes)
                {
                    string rid = n.Extra != null && n.Extra.TryGetValue("recorderId", out var r) ? r as string : null;
                    if (!string.IsNullOrEmpty(rid) && known.Add(rid))
                    {
                        chart.Notes.Add(n);
                        chart.ApplyToHistory(s => s.Notes.Add((ChartNote)n.Clone()));
                        chart.Reveal(n);
                        changed = true;
                    }
                }
            }

            // New or updated navigator fixes (deduped by navigatorFixKey and dismissedFixes; matching sessions refine in place).
            if (found.Fixes.Count > 0)
            {
                var dismissed = new HashSet<string>(chart.DismissedFixes);
                var known = new HashSet<string>(chart.DismissedFixes);
                foreach (var f in chart.NavigatorFixes) known.Add(f.Key);
                foreach (var f in found.Fixes)
                {
                    if (dismissed.Contains(f.Key)) continue;
                    var existing = f.Session.Length > 0 ? chart.NavigatorFixes.Find(old => old.Session == f.Session) : null;
                    if (existing != null)
                    {
                        if (existing.ApplyUpdateFrom(f))
                        {
                            chart.ApplyToHistory(s => s.NavigatorFixes.Find(old => old.Session == f.Session)?.ApplyUpdateFrom(f));
                            changed = true;
                        }
                        continue;
                    }
                    if (known.Add(f.Key))
                    {
                        chart.NavigatorFixes.Add(f);
                        chart.ApplyToHistory(s => s.NavigatorFixes.Add((ChartNavigatorFix)f.Clone()));
                        chart.Layers["track"] = true;
                        chart.Layers["navigatorFixes"] = true;
                        changed = true;
                    }
                }
            }

            // New legs of the navigator's track.
            foreach (var leg in found.Legs)
                if (!chart.NavigatorTrack.Exists(old => old.Id == leg.Id) && !chart.DismissedFixes.Contains(leg.Id))
                {
                    chart.NavigatorTrack.Add(leg);
                    chart.ApplyToHistory(s => s.NavigatorTrack.Add((ChartNavigatorLeg)leg.Clone()));
                    changed = true;
                }

            // Discovered ports.
            foreach (var visit in found.Ports)
            {
                var isl = IslandForNumber(visit.Island);
                string catalogId = isl?.Id;
                var outline = DiscoveryOutline(isl, visit.OffsetLat, visit.OffsetLon, visit.Vanilla);
                ResolveAreas(chart, visit.Port, catalogId);
                string src = visit.Island > 0 ? "native" : "";
                string iid = visit.Island > 0 ? visit.Island.ToString(CultureInfo.InvariantCulture) : "";
                if (!chart.Features.Exists(f => MatchesDiscovery(f, src, iid, catalogId, visit.Port, visit.Lat, visit.Lon)))
                {
                    var f = new ChartFeature
                    {
                        Id = ChartData.NewId("feature"),
                        Name = visit.Port, Day = visit.Day, Time = visit.Time,
                        Lat = outline?.Lat ?? visit.Lat, Lon = outline?.Lon ?? visit.Lon,
                        IslandId = catalogId, ShowIsland = outline.HasValue,
                        BoatIds = BoatCatalog.MapGameBoats(visit.Boats)
                    };
                    if (visit.Island > 0)
                        f.Extra = new Dictionary<string, object>
                        {
                            ["discovery"] = new Dictionary<string, object>
                            {
                                ["source"] = "native", ["islandId"] = iid, ["islandLat"] = visit.Lat, ["islandLon"] = visit.Lon
                            }
                        };
                    chart.Features.Add(f);
                    chart.ApplyToHistory(s => s.Features.Add((ChartFeature)f.Clone()));
                    chart.Reveal(f);
                    changed = true;
                }
            }

            // Discovered landfalls.
            foreach (var visit in found.Landfalls)
            {
                bool terra = visit.Source == "terra-incognita";
                int.TryParse(visit.IslandId, NumberStyles.Integer, CultureInfo.InvariantCulture, out int num);
                var isl = terra ? null : IslandForNumber(num);
                string catalogId = isl?.Id;
                string name = terra
                    ? (visit.Name.Length > 0 ? visit.Name : visit.IslandId)
                    : (isl?.Name ?? (visit.Name.Length > 0 ? visit.Name : "Island " + visit.IslandId));
                var outline = terra ? (GeoPoint?)null : DiscoveryOutline(isl, visit.OffsetLat, visit.OffsetLon, visit.Vanilla);
                ResolveAreas(chart, name, catalogId, visit.Lat, visit.Lon);
                if (!chart.Features.Exists(f => MatchesDiscovery(f, visit.Source, visit.IslandId, catalogId, name, visit.IslandLat, visit.IslandLon)))
                {
                    var disc = new Dictionary<string, object>
                    {
                        ["source"] = visit.Source, ["islandId"] = visit.IslandId,
                        ["islandLat"] = visit.IslandLat, ["islandLon"] = visit.IslandLon
                    };
                    if (visit.Prefab.Length > 0) { disc["prefab"] = visit.Prefab; if (visit.Yaw.HasValue) disc["yaw"] = visit.Yaw.Value; }
                    var f = new ChartFeature
                    {
                        Id = ChartData.NewId("feature"),
                        Name = name, Day = visit.Day, Time = visit.Time,
                        Lat = outline?.Lat ?? visit.Lat, Lon = outline?.Lon ?? visit.Lon,
                        IslandId = catalogId, ShowIsland = outline.HasValue,
                        BoatIds = BoatCatalog.MapGameBoats(visit.Boats),
                        Extra = new Dictionary<string, object> { ["discovery"] = disc }
                    };
                    chart.Features.Add(f);
                    chart.ApplyToHistory(s => s.Features.Add((ChartFeature)f.Clone()));
                    chart.Reveal(f);
                    changed = true;
                }
            }

            // Discovered mission hints (searches or rough areas).
            foreach (var m in found.Missions)
            {
                var isl = IslandForNumber(m.DestinationIsland);
                string catalogId = isl?.Id;
                bool alreadyCharted = chart.Features.Exists(f => !f.IsArea && !f.IsEncounter && ((!string.IsNullOrEmpty(catalogId) && f.IslandId == catalogId) || SameName(f.Name, m.Destination)));
                if (alreadyCharted) continue;
                if (m.Heading.HasValue && m.Miles.HasValue && m.Points.HasValue)
                {
                    var orig = new GeoPoint(m.OriginLat, m.OriginLon);
                    bool dup = chart.Searches.Exists(s => SameName(s.Label, m.Destination) && ChartGeometry.DistanceNm(s.At, orig) <= SameOriginNm);
                    if (dup) continue;
                    var search = new ChartSearch
                    {
                        Id = ChartData.NewId("search"),
                        Lat = m.OriginLat, Lon = m.OriginLon,
                        Bearing = m.Heading.Value,
                        // Miles read at another clock are converted to today's; without a clock the port check decides.
                        DistanceNm = m.Clock.HasValue ? Math.Min(ChartGeometry.MaxRangeNm, m.Miles.Value * ChartData.ClockPercent / m.Clock.Value) : m.Miles.Value,
                        SpreadDeg = 180.0 / m.Points.Value, Label = m.Destination,
                        IslandId = catalogId,
                        Extra = new Dictionary<string, object> { ["recorded"] = true }
                    };
                    if (m.Clock.HasValue) search.Extra["clock"] = ChartData.ClockPercent;
                    chart.Searches.Add(search);
                    chart.ApplyToHistory(s => s.Searches.Add((ChartSearch)search.Clone()));
                    chart.Reveal(search);
                    changed = true;
                }
                else if (m.ApproxLat.HasValue && m.ApproxLon.HasValue && m.Decimals.HasValue)
                {
                    double cellDeg = Math.Pow(10.0, -m.Decimals.Value);
                    double rangeNm = Math.Round(cellDeg / 2.0 * Math.Sqrt(2.0) * ChartData.MilesPerDegree * 10.0) / 10.0;
                    var approx = new GeoPoint(m.ApproxLat.Value, m.ApproxLon.Value);
                    bool dup = chart.Features.Exists(f => f.IsArea && SameName(f.Name, m.Destination) && ChartGeometry.DistanceNm(f.At, approx) <= SameOriginNm);
                    if (dup) continue;
                    var area = new ChartFeature
                    {
                        Id = ChartData.NewId("feature"),
                        Lat = m.ApproxLat.Value, Lon = m.ApproxLon.Value,
                        Name = m.Destination, Day = m.Day, Time = m.Time, RangeNm = rangeNm
                    };
                    chart.Features.Add(area);
                    chart.ApplyToHistory(s => s.Features.Add((ChartFeature)area.Clone()));
                    chart.Reveal(area);
                    changed = true;
                }
            }

            // Track positions.
            if (found.Points.Count > 0)
            {
                var fresh = found.Points;
                if (firstRun)
                {
                    fresh = JoinRecording(chart.Track, found.Points, out bool matched);
                    // A file may already contain a later sample than the last live
                    // point. Do not add that sample again when the log is replayed.
                    if (matched && fresh.Count > 0) fresh = chart.NewPositions(fresh);
                }
                // A poll contains only newly read lines. A matching tail does not
                // establish that the other lines in this batch were imported too.
                else if (chart.FollowLive && found.Points[0].Source == "voyage" && !found.Points[0].NewGame)
                {
                    var tail = chart.Track.FindLast(p => p.Source == "voyage");
                    if (tail != null && found.Points[0].T <= tail.Reading.Time)
                        fresh = chart.NewPositions(found.Points);
                }
                if (fresh.Count > 0)
                {
                    chart.Track.AddRange(fresh);
                    chart.ApplyToHistory(s => s.Track.AddRange(fresh.ConvertAll(p => (ChartTrackPoint)p.Clone())));
                    chart.Layers["track"] = true;
                    changed = true;
                }
            }

            if (changed) chart.MarkSyncedDirty();
            return changed;
        }
    }

    internal sealed partial class ChartData
    {
        public List<ChartTrackPoint> Track = new List<ChartTrackPoint>();
        public List<ChartNavigatorFix> NavigatorFixes = new List<ChartNavigatorFix>();
        public List<ChartNavigatorLeg> NavigatorTrack = new List<ChartNavigatorLeg>();
        public List<ChartVisit> Visits = new List<ChartVisit>();
        public List<ChartComparison> Comparisons = new List<ChartComparison>();
        public List<string> DismissedNotes = new List<string>();
        /// <summary>Deleted navigator fixes, by key, and legs of their track, by id, so the recording doesn't bring them back.</summary>
        public List<string> DismissedFixes = new List<string>();
        public Dictionary<string, object> Recording;
        public Dictionary<string, string> RecorderKeys;
        public string CompareStartId;
        public bool FollowLive;
        public long FollowStartOffset;

        /// <summary>Adds a manual position on the track (undoable), useful alongside Navigator fixes.</summary>
        public ChartTrackPoint AddManualTrackPoint(double lon, double lat)
        {
            Record();
            var pt = new ChartTrackPoint
            {
                Id = NewId("track"),
                Lat = Clamp(lat, -90, 90),
                Lon = Clamp(lon, -180, 180),
                Source = "plotted",
                Event = "mark",
                Locked = false
            };
            Track.Add(pt);
            Layers["track"] = true;
            Layers["trackVoyageRecorder"] = true;
            Layers["trackVoyageManualLocations"] = true;
            Select(pt.Id, false);
            return pt;
        }

        /// <summary>Clears the recorded track and the navigator's fixes and track as one undoable edit.</summary>
        public void ClearTrack()
        {
            if (Track.Count == 0 && NavigatorFixes.Count == 0 && NavigatorTrack.Count == 0) return;
            Record();
            Track = new List<ChartTrackPoint>();
            NavigatorFixes = new List<ChartNavigatorFix>();
            NavigatorTrack = new List<ChartNavigatorLeg>();
            Selection.RemoveAll(id => !Exists(id));
        }

        /// <summary>Adds a comparison voyage from parsed .voyage.json data (outside undo).</summary>
        public ChartComparison AddComparison(Dictionary<string, object> json, string fallbackName)
        {
            if (Comparisons.Count >= ChartComparison.MaxComparisons)
                throw new InvalidOperationException("A chart compares up to " + ChartComparison.MaxComparisons + " routes.");
            var cmp = ChartVoyage.ParseVoyageFile(json, fallbackName, Comparisons.Count);
            int total = cmp.Points.Count;
            foreach (var existing in Comparisons) total += existing.Points.Count;
            if (total > ChartComparison.MaxComparedPoints)
                throw new InvalidOperationException("Too many comparison positions on one chart.");
            Comparisons.Add(cmp);
            return cmp;
        }

        public bool RemoveComparison(string id) => Comparisons.RemoveAll(c => c.Id == id) > 0;

        public ChartComparison FindComparison(string id) => Comparisons.Find(c => c.Id == id);

        // File import and the next live poll can overlap. Two events at a stopped
        // boat can share both coordinates and game time, including a manual mark.
        public List<ChartTrackPoint> NewPositions(List<ChartTrackPoint> incoming)
        {
            var known = new HashSet<(string, (double?, double, double), string, string, double?)>();
            for (int i = LatestGameStart; i < Track.Count; i++)
            {
                var p = Track[i];
                known.Add((p.Source, p.Reading, p.Event, p.MarkId, p.Utc));
            }
            return incoming.FindAll(p => !known.Contains((p.Source, p.Reading, p.Event, p.MarkId, p.Utc)));
        }

        public int LatestGameStart => Math.Max(0, Track.FindLastIndex(p => p.NewGame && p.Source == "voyage"));

        public List<ChartTrackPoint> ExportableTrackPoints()
        {
            var points = new List<ChartTrackPoint>();
            for (int i = LatestGameStart; i < Track.Count; i++)
                if (Track[i].Source == "voyage" && Track[i].HasTime) points.Add(Track[i]);
            return points;
        }

        public bool OwnVoyageStart(out List<ChartTrackPoint> points, out double startT)
        {
            points = ExportableTrackPoints();
            startT = 0;
            if (points.Count == 0) return false;
            var picked = !string.IsNullOrEmpty(CompareStartId) ? points.Find(p => p.Id == CompareStartId) : null;
            if (picked != null) { startT = picked.T.Value; return true; }
            var segs = ChartVoyage.TrackSegments(points);
            startT = segs[segs.Count - 1][0].T.Value;
            return true;
        }

        public double LongestComparisonElapsed()
        {
            double max = 0;
            if (OwnVoyageStart(out var own, out double ownStart))
                max = Math.Max(max, own[own.Count - 1].T.Value - ownStart);
            foreach (var c in Comparisons)
                if (c.Shown) max = Math.Max(max, c.DurationHours);
            return max;
        }

        public bool TrackPointVisible(ChartTrackPoint p)
        {
            if (!Layer("track")) return false;
            if (p.Source == "voyage")
            {
                if (!Layer("trackVoyageRecorder")) return false;
                return p.IsManual ? Layer("trackVoyageManualLocations") : Layer("trackVoyageAutomaticLocations");
            }
            if (p.Source == "manual") return Layer("trackVoyageManualLocations");
            return true;
        }

        private void WriteVoyage(Dictionary<string, object> json)
        {
            json["track"] = Track.ConvertAll(p =>
            {
                var item = Json(p);
                if (p.Name.Length > 0) item["name"] = p.Name;
                item["day"] = p.Day ?? ""; item["time"] = p.Time ?? "";
                if (p.T.HasValue) item["t"] = p.T.Value;
                if (p.Utc.HasValue) item["utc"] = p.Utc.Value;
                if (p.WindDeg.HasValue) item["windDeg"] = p.WindDeg.Value;
                if (!string.IsNullOrEmpty(p.Wind)) item["wind"] = p.Wind;
                if (p.WindKnots.HasValue) item["windKnots"] = p.WindKnots.Value;
                if (p.WindSpeed.HasValue) item["windSpeed"] = p.WindSpeed.Value;
                if (!string.IsNullOrEmpty(p.Boat)) item["boat"] = p.Boat;
                if (p.Course.HasValue) item["course"] = p.Course.Value;
                if (p.Knots.HasValue) item["knots"] = p.Knots.Value;
                if (p.Hull.HasValue) item["hull"] = p.Hull.Value;
                if (!string.IsNullOrEmpty(p.Event)) item["event"] = p.Event;
                if (!string.IsNullOrEmpty(p.Source)) item["source"] = p.Source;
                if (!string.IsNullOrEmpty(p.MarkId)) item["markId"] = p.MarkId;
                if (p.NewSession) item["newSession"] = true;
                if (p.NewGame) item["newGame"] = true;
                if (p.JoinPrevious) item["joinPrevious"] = true;
                return (object)item;
            });
            json["navigatorFixes"] = NavigatorFixes.ConvertAll(f =>
            {
                var item = f.Extra != null ? new Dictionary<string, object>(f.Extra) : new Dictionary<string, object>();
                item["id"] = f.Id;
                if (f.T.HasValue) item["t"] = f.T.Value;
                if (f.Utc.HasValue) item["utc"] = f.Utc.Value;
                item["day"] = f.Day ?? ""; item["time"] = f.Time ?? "";
                item["source"] = f.Source ?? "virtualcrew";
                item["tool"] = f.Tool ?? "quadrant";
                if (!string.IsNullOrEmpty(f.Session)) item["session"] = f.Session;
                if (f.HasLat) item["lat"] = f.FixLat.Value;
                if (f.HasLon) item["lon"] = f.FixLon.Value;
                item["error"] = f.Error;
                if (!string.IsNullOrEmpty(f.Navigator)) item["navigator"] = f.Navigator;
                if (!string.IsNullOrEmpty(f.Sky)) item["sky"] = f.Sky;
                if (!f.ShowLabel) item["showLabel"] = false;
                if (f.Hidden) item["hidden"] = true;
                if (!string.IsNullOrEmpty(f.Boat)) item["boat"] = f.Boat;
                if (f.Course.HasValue) item["course"] = f.Course.Value;
                if (f.Knots.HasValue) item["knots"] = f.Knots.Value;
                if (f.WindFrom.HasValue) item["windFrom"] = f.WindFrom.Value;
                if (f.WindKnots.HasValue) item["windKnots"] = f.WindKnots.Value;
                if (f.WindSpeed.HasValue) item["windSpeed"] = f.WindSpeed.Value;
                return (object)item;
            });
            json["navigatorTrack"] = NavigatorTrack.ConvertAll(leg =>
            {
                var item = leg.Extra != null ? new Dictionary<string, object>(leg.Extra) : new Dictionary<string, object>();
                item["id"] = leg.Id; item["t"] = leg.T; item["day"] = leg.Day; item["time"] = leg.Time;
                item["fromLat"] = leg.FromLat; item["fromLon"] = leg.FromLon; item["lat"] = leg.Lat; item["lon"] = leg.Lon;
                item["heading"] = leg.Heading; item["knots"] = leg.Knots; item["hours"] = leg.Hours; item["error"] = leg.Error;
                if (leg.Navigator.Length > 0) item["navigator"] = leg.Navigator;
                if (leg.Name.Length > 0) item["name"] = leg.Name;
                if (leg.Locked) item["locked"] = true;
                return (object)item;
            });
            json["visits"] = Visits.ConvertAll(v =>
            {
                var item = new Dictionary<string, object> { ["kind"] = v.Kind, ["port"] = v.Port, ["island"] = v.Island, ["t"] = v.T };
                if (v.Utc.HasValue) item["utc"] = v.Utc.Value;
                return (object)item;
            });
            json["comparisons"] = Comparisons.ConvertAll(c =>
            {
                var item = new Dictionary<string, object>();
                item["id"] = c.Id; item["name"] = c.Name; item["note"] = c.Note;
                item["color"] = c.Color; item["shown"] = c.Shown; item["start"] = c.Start;
                item["game"] = c.Game ?? "";
                if (c.World != null) item["world"] = c.World;
                item["details"] = new Dictionary<string, object> { ["wind"] = c.DetailWind, ["ports"] = c.DetailPorts, ["notes"] = c.DetailNotes };
                item["points"] = c.Points.ConvertAll(p =>
                {
                    var po = new Dictionary<string, object> { ["t"] = p.T ?? 0, ["lat"] = p.Lat, ["lon"] = p.Lon };
                    if (p.Utc.HasValue) po["utc"] = p.Utc.Value;
                    if (p.Knots.HasValue) po["knots"] = p.Knots.Value;
                    if (p.Course.HasValue) po["course"] = p.Course.Value;
                    if (p.WindDeg.HasValue) po["windFrom"] = ChartVoyage.NormalizeDeg(p.WindDeg.Value + 180.0);
                    if (p.WindKnots.HasValue) po["windKnots"] = p.WindKnots.Value;
                    if (p.WindSpeed.HasValue) po["windSpeed"] = p.WindSpeed.Value;
                    if (!string.IsNullOrEmpty(p.Boat)) po["boat"] = p.Boat;
                    if (p.Hull.HasValue) po["hull"] = p.Hull.Value;
                    if (!string.IsNullOrEmpty(p.Event)) po["event"] = p.Event;
                    if (p.NewSession) po["newSession"] = true;
                    return (object)po;
                });
                if (c.Visits.Count > 0)
                    item["visits"] = c.Visits.ConvertAll(v => (object)new Dictionary<string, object> { ["kind"] = v.Kind, ["port"] = v.Port, ["island"] = v.Island, ["t"] = v.T });
                if (c.Notes.Count > 0)
                    item["notes"] = c.Notes.ConvertAll(n =>
                    {
                        var no = new Dictionary<string, object> { ["lat"] = n.Lat, ["lon"] = n.Lon, ["text"] = n.Text };
                        if (n.Extra != null && n.Extra.TryGetValue("t", out var nt)) no["t"] = nt;
                        return (object)no;
                    });
                return (object)item;
            });
            json["dismissedNotes"] = DismissedNotes.ConvertAll(s => (object)s);
            json["dismissedFixes"] = DismissedFixes.ConvertAll(s => (object)s);
            if (Recording != null) json["recording"] = Recording;
            if (!string.IsNullOrEmpty(CompareStartId)) json["compareStartId"] = CompareStartId;
            if (FollowLive) json["followLive"] = true;
            if (FollowStartOffset > 0) json["followStartOffset"] = FollowStartOffset;
        }

        private void ReadVoyage(Dictionary<string, object> json, HashSet<string> ids)
        {
            FollowLive = json.Bool("followLive") ?? false;
            FollowStartOffset = (long)(json.Num("followStartOffset") ?? 0);
            if (FollowStartOffset < 0) FollowStartOffset = 0;
            CompareStartId = json.Str("compareStartId");
            Recording = json.Obj("recording");
            if (Recording?.Obj("keys") is Dictionary<string, object> ks)
            {
                var map = new Dictionary<string, string>();
                foreach (var k in new[] { "record", "location", "marker" })
                    if (ks.Str(k) is string v && v.Trim().Length > 0) map[k] = v.Trim();
                if (map.Count > 0) RecorderKeys = map;
            }
            foreach (var s in json.Arr("dismissedNotes") ?? new List<object>())
                if (s is string str && str.Length > 0 && !DismissedNotes.Contains(str)) DismissedNotes.Add(str);
            foreach (var s in json.Arr("dismissedFixes") ?? new List<object>())
                if (s is string str && str.Length > 0 && !DismissedFixes.Contains(str)) DismissedFixes.Add(str);

            foreach (var entry in json.Arr("track") ?? new List<object>())
            {
                if (!(entry is Dictionary<string, object> f)) continue;
                double? lat = f.Num("lat"), lon = f.Num("lon");
                string id = f.Str("id");
                if (!lat.HasValue || !lon.HasValue || string.IsNullOrEmpty(id) || !ids.Add(id)) continue;
                var pt = new ChartTrackPoint
                {
                    Id = id, Name = Text(f, "name", 100), Lat = Clamp(lat.Value, -90, 90), Lon = Clamp(lon.Value, -360, 360),
                    Locked = f.Bool("locked") ?? false,
                    Day = Text(f, "day", 30), Time = Text(f, "time", 30),
                    T = f.Num("t"), Utc = f.Num("utc"),
                    WindDeg = f.Num("windDeg"), Wind = Text(f, "wind", 20),
                    WindKnots = f.Num("windKnots"), WindSpeed = f.Num("windSpeed"),
                    Boat = Text(f, "boat", 60), Course = f.Num("course"), Knots = f.Num("knots"), Hull = f.Num("hull"),
                    Event = Text(f, "event", 30), Source = Text(f, "source", 30), MarkId = Text(f, "markId", 40),
                    NewSession = f.Bool("newSession") ?? false, NewGame = f.Bool("newGame") ?? false,
                    JoinPrevious = f.Bool("joinPrevious") ?? false,
                    Extra = Rest(f, "id", "name", "lat", "lon", "locked", "day", "time", "t", "utc", "windDeg", "wind", "windKnots", "windSpeed", "boat", "course", "knots", "hull", "event", "source", "markId", "newSession", "newGame", "joinPrevious")
                };
                if (string.IsNullOrEmpty(pt.Source)) pt.Source = "voyage";
                Track.Add(pt);
            }

            foreach (var entry in json.Arr("navigatorFixes") ?? new List<object>())
            {
                if (!(entry is Dictionary<string, object> f)) continue;
                string id = f.Str("id");
                double? fLat = f.Num("lat"), fLon = f.Num("lon");
                if (string.IsNullOrEmpty(id) || (!fLat.HasValue && !fLon.HasValue) || !ids.Add(id)) continue;
                NavigatorFixes.Add(new ChartNavigatorFix
                {
                    Id = id,
                    FixLat = fLat, FixLon = fLon,
                    Lat = fLat ?? double.NaN, Lon = fLon ?? double.NaN,
                    T = f.Num("t"), Utc = f.Num("utc"),
                    Day = Text(f, "day", 30), Time = Text(f, "time", 30),
                    Source = Text(f, "source", 40), Tool = Text(f, "tool", 40), Session = Text(f, "session", 40),
                    Navigator = Text(f, "navigator", 60), Sky = Text(f, "sky", 40),
                    Error = Math.Max(0, f.Num("error") ?? 0),
                    ShowLabel = f.Bool("showLabel") ?? true, Hidden = f.Bool("hidden") ?? false,
                    Locked = true,
                    Boat = Text(f, "boat", 60), Course = f.Num("course"), Knots = f.Num("knots"),
                    WindFrom = f.Num("windFrom"), WindKnots = f.Num("windKnots"), WindSpeed = f.Num("windSpeed"),
                    Extra = Rest(f, "id", "lat", "lon", "t", "utc", "day", "time", "source", "tool", "session", "navigator", "sky", "error", "showLabel", "hidden", "boat", "course", "knots", "windFrom", "windKnots", "windSpeed")
                });
            }

            foreach (var entry in json.Arr("navigatorTrack") ?? new List<object>())
            {
                if (!(entry is Dictionary<string, object> f)) continue;
                var leg = ChartNavigatorLeg.Read(f, f.Num("t"), Text(f, "day", 30), Text(f, "time", 30), f.Str("id"));
                if (leg == null || !ids.Add(leg.Id)) continue;
                leg.Extra = Rest(f, "id", "t", "day", "time", "fromLat", "fromLon", "lat", "lon", "heading", "knots", "hours", "error", "navigator", "name", "locked");
                NavigatorTrack.Add(leg);
            }

            foreach (var entry in json.Arr("visits") ?? new List<object>())
            {
                if (!(entry is Dictionary<string, object> v)) continue;
                double? vt = v.Num("t");
                string port = Text(v, "port", 100);
                if (!vt.HasValue || port.Length == 0) continue;
                Visits.Add(new ChartVisit { Kind = v.Str("kind") == "depart" ? "depart" : "arrive", Port = port, Island = v.Int("island") ?? -1, T = vt.Value, Utc = v.Num("utc") });
            }

            int idx = 0;
            foreach (var entry in json.Arr("comparisons") ?? new List<object>())
            {
                if (!(entry is Dictionary<string, object> c) || Comparisons.Count >= ChartComparison.MaxComparisons) continue;
                var wrapped = new Dictionary<string, object>(c) { ["format"] = "sailwind-voyage", ["version"] = 1 };
                try { Comparisons.Add(ChartVoyage.ParseVoyageFile(wrapped, c.Str("name", "Voyage"), idx++)); }
                catch { }
            }
        }
    }
}
