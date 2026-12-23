using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ChartroomAtSea
{
    internal static class VoyageTransfer
    {
        public static VoyageReadResult Read(string text)
        {
            text = (text ?? "").TrimStart(' ', '\t', '\n', '\r', '\uFEFF');
            if (text.StartsWith("{", StringComparison.Ordinal))
            {
                var result = ChartVoyage.ReadVoyageRecorder(text, latestGame: true);
                // An undo in a file must never remove a mark already on this parchment.
                result.Undone.Clear();
                result.Keys = null;
                if (result.Points.Count + result.Ports.Count + result.Fixes.Count + result.Legs.Count + result.Missions.Count +
                    result.Notes.Count + result.Visits.Count + result.Landfalls.Count == 0)
                    throw new FormatException("No recorded positions or discoveries found.");
                return result;
            }
            var found = new VoyageReadResult();
            string day = "";
            bool Number(string part, out double value) => double.TryParse(part.Replace(',', '.'), NumberStyles.Float,
                CultureInfo.InvariantCulture, out value) && !double.IsInfinity(value) && !double.IsNaN(value);
            foreach (var raw in text.Split('\n'))
            {
                string line = raw.Trim();
                if (line.StartsWith("Day:", StringComparison.OrdinalIgnoreCase)) { day = line.Substring(4).Trim(); continue; }
                var fields = line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                if (fields.Length == 1) fields = line.Split(',');
                if (fields.Length < 2 || !Number(fields[0], out double lat) || !Number(fields[1], out double lon)
                    || Math.Abs(lat) > 90 || Math.Abs(lon) > 360) continue;
                var p = new ChartTrackPoint { Id = ChartData.NewId("track"), Source = "plotted", Event = "mark",
                    Lat = lat, Lon = lon, Day = day, Locked = true };
                if (fields.Length >= 4 && Number(fields[2], out double hours) && hours >= 0 && hours < 24 && Number(fields[3], out double angle))
                {
                    p.Time = ChartVoyage.ClockText(hours);
                    if (int.TryParse(day, out int d) && d >= 0) p.T = d * 24.0 + hours;
                    p.WindDeg = ChartVoyage.NormalizeDeg(90 - angle);
                    p.Wind = ChartVoyage.CompassPoint(p.WindDeg.Value);
                }
                found.Points.Add(p);
            }
            if (found.Points.Count == 0) throw new FormatException("Enter one latitude and longitude per line.");
            return found;
        }

        // Apply the recorder rules to detached data. Its live path updates every undo
        // state, but importing a file must be a single reversible edit.
        public static int Import(ChartData chart, VoyageReadResult input)
        {
            var work = new ChartData();
            work.CopySyncedFrom(chart);
            foreach (var pair in chart.Layers) work.Layers[pair.Key] = pair.Value;
            if (work.Recording != null) work.Recording = new Dictionary<string, object>(work.Recording);
            string game = input.Session?.Str("game"), existing = work.Recording?.Str("game");
            bool different = !string.IsNullOrEmpty(existing) && !string.IsNullOrEmpty(game) && game != existing;
            if (different && chart.FollowLive) throw new FormatException("Stop live following before importing a different game.");
            if (!different)
            {
                // A partial paste may omit the session. Only a known switch of games
                // starts another export range on an existing recording.
                input.Points = work.NewPositions(input.Points);
                if (work.Track.Exists(p => p.Source == "voyage") && input.Points.Count > 0) input.Points[0].NewGame = false;
            }
            else if (input.Points.Count > 0) input.Points[0].NewGame = input.Points[0].NewSession = true;
            if (chart.FollowLive || input.Points.Count == 0) { input.Session = null; input.Climate = null; }
            if (!ChartVoyage.ApplyToChart(work, input, false)) return 0;
            chart.Record();
            chart.CopySyncedFrom(work);
            foreach (var pair in work.Layers) chart.Layers[pair.Key] = pair.Value;
            if (input.Points.Count > 0)
            {
                chart.Layers["trackVoyageRecorder"] = chart.Layers["trackVoyageManualLocations"] = true;
                chart.Layers["trackVoyageAutomaticLocations"] = true;
            }
            chart.Selection.RemoveAll(id => chart.Item(id) == null);
            return input.Points.Count;
        }

        public static string Export(ChartData chart, string name, int first, int last, string version)
        {
            var track = chart.ExportableTrackPoints();
            if (first < 1 || last > track.Count || last <= first || last - first >= ChartComparison.MaxComparedPoints)
                throw new FormatException("Choose at least two recorded positions in order.");
            var points = new List<object>();
            for (int i = first - 1; i < last; i++)
            {
                var p = track[i];
                var item = new Dictionary<string, object> { ["lat"] = p.Lat, ["lon"] = p.Lon, ["t"] = p.T.Value };
                if (i >= first && p.NewSession) item["newSession"] = true;
                if (p.WindDeg.HasValue) item["windFrom"] = ChartVoyage.NormalizeDeg(p.WindDeg.Value + 180);
                if (p.WindKnots.HasValue) item["windKnots"] = p.WindKnots.Value;
                if (p.WindSpeed.HasValue) item["windSpeed"] = p.WindSpeed.Value;
                if (p.Knots.HasValue) item["knots"] = p.Knots.Value;
                if (p.Course.HasValue) item["course"] = p.Course.Value;
                if (p.Hull.HasValue) item["hull"] = p.Hull.Value;
                if (!string.IsNullOrEmpty(p.Boat)) item["boat"] = p.Boat;
                if (!string.IsNullOrEmpty(p.Event)) item["event"] = p.Event;
                points.Add(item);
            }
            // Visits have no game id. Across saves, ambiguous overlapping dates
            // cannot safely be attributed without a recording timestamp.
            bool mixed = chart.LatestGameStart > 0;
            var file = new Dictionary<string, object>
            {
                ["format"] = "sailwind-voyage", ["version"] = 1, ["name"] = name,
                ["exported"] = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture), ["chartroom"] = version,
                ["world"] = chart.Recording?.Obj("world") ?? new Dictionary<string, object> { ["kind"] = "unknown" },
                ["game"] = "", ["points"] = points,
                ["visits"] = chart.Visits.FindAll(v => v.T >= track[first-1].T && v.T <= track[last-1].T &&
                    (!mixed || (v.Utc >= track[first-1].Utc && v.Utc <= track[last-1].Utc)))
                    .ConvertAll(v => (object)new Dictionary<string, object> { ["port"] = v.Port, ["kind"] = v.Kind, ["island"] = v.Island, ["t"] = v.T })
            };
            if (chart.Recording?.Obj("terraIncognita") is Dictionary<string, object> terra) file["terraIncognita"] = terra;
            string json = SimpleJson.Stringify(file);
            if (ChartVoyage.ParseVoyageFile(SimpleJson.ParseObject(json), name).Points.Count != points.Count)
                throw new FormatException("This selection contains invalid positions.");
            return json;
        }
    }
}
