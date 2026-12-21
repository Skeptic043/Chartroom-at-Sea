using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace ChartroomAtSea
{
    internal sealed partial class ChartData
    {
        public List<ChartArt> SelectedStrokes() => Art.FindAll(a => a.IsStroke && IsSelected(a.Id));

        private void RefreshGroups()
        {
            Selection.RemoveAll(id => !Exists(id));
            var groups = new HashSet<string>();
            foreach (var part in SelectedStrokes()) if (part.GroupId != null) groups.Add(part.GroupId);
            foreach (var part in Art)
                if (groups.Contains(part.GroupId) && !IsSelected(part.Id)) Selection.Insert(0, part.Id);
        }

        public void GroupDrawing(bool split)
        {
            var parts = SelectedStrokes();
            if (parts.Count == 0 || parts.Exists(p => p.Locked) || (!split && parts.Count < 2)) return;
            Record();
            string id = split ? null : NewId("drawing");
            string name = split ? "" : parts.Find(p => p.Name.Length > 0)?.Name ?? "Drawing";
            // A drawing is one row in the chart items list: hidden there only when all its strokes were.
            bool unlisted = parts.TrueForAll(p => p.Unlisted);
            foreach (var p in parts) { p.GroupId = id; p.Name = name; if (!split) p.Unlisted = unlisted; }
            Select(parts[0].Id, false);
        }

        private ChartData FullSnapshot()
        {
            var copy = new ChartData { MilesClock = MilesClock };
            copy.ReplaceContent(this);
            return copy;
        }

        private void ReplaceContent(ChartData source)
        {
            CopySyncedFrom(source);
            ViewLon = source.ViewLon; ViewLat = source.ViewLat; Zoom = source.Zoom;
            Layers.Clear();
            foreach (var pair in source.Layers) Layers[pair.Key] = pair.Value;
            RecorderKeys = source.RecorderKeys;
            FollowLive = source.FollowLive; FollowStartOffset = source.FollowStartOffset;
            Selection.Clear();
        }

        public void ImportChart(ChartData source)
        {
            Record(new State { Replacement = FullSnapshot() });
            ReplaceContent(source);
        }

        // Rebuild a drawing from strokes only. No chart extras, geographic origin or original IDs travel with it.
        public ChartData DrawingOnly()
        {
            var result = new ChartData();
            foreach (var part in SelectedStrokes())
            {
                var p = (ChartArt)part.Clone();
                p.Id = "stroke-" + result.Art.Count;
                p.GroupId = null; p.Extra = null; p.Locked = false;
                result.Art.Add(p);
            }
            if (result.Art.Count == 0) throw new InvalidDataException("Select a drawing first.");
            result.Fit(new SheetRect(0, 0, 1, 1), true);
            foreach (var p in result.Art) { p.Lon -= result.ViewLon; p.Lat -= result.ViewLat; }
            result.ViewLat = result.ViewLon = 0;
            return result;
        }

        public List<ChartArt> Positioned(double lon, double lat, double scale)
        {
            var parts = new List<ChartArt>();
            foreach (var part in Art)
            {
                var p = (ChartArt)part.Clone();
                p.Lon = lon + part.Lon * scale; p.Lat = lat + part.Lat * scale;
                p.Points = new List<double>(part.Points).ConvertAll(v => v * scale);
                p.BaseZoom /= scale;
                parts.Add(p);
            }
            return parts;
        }

        public void PlaceDrawing(ChartData drawing, string name, double lon, double lat, double scale)
        {
            var parts = drawing.Positioned(lon, lat, scale);
            if (parts.Exists(p => Math.Abs(p.Lat) > 90 || Math.Abs(p.Lon) > 180 || p.BaseZoom < 1 || p.BaseZoom > 100000 ||
                new List<double>(p.Points).Exists(v => Math.Abs(v) > 720))) throw new InvalidDataException("Drawing outside chart or size limits.");
            Record();
            string group = NewId("drawing");
            foreach (var p in parts)
            {
                p.Id = NewId("stroke"); p.GroupId = group; p.Name = name;
                Art.Add(p);
            }
            Layers["drawings"] = true;
            Select(parts[0].Id, false);
        }

        public Dictionary<string, object> Portable(bool drawing, string name)
        {
            var json = ToJson();
            if (drawing) json = new Dictionary<string, object> { ["strokes"] = json["strokes"] };
            else
            {
                foreach (string key in new List<string>(json.Keys))
                    if (Array.IndexOf(ChartKeys, key) < 0 && Array.IndexOf(ChartSync.ChartFields, key) < 0) json.Remove(key);
                json.Remove("followLive"); json.Remove("recording");
            }
            return new Dictionary<string, object> { ["version"] = 1, ["kind"] = drawing ? "drawing" : "chart", ["name"] = name, ["data"] = json };
        }

        public static ChartData ReadPortable(Dictionary<string, object> file, bool drawing)
        {
            const string invalid = "Invalid or incomplete Chartroom file.";
            var data = file?.Obj("data");
            if (data == null || file.Num("version") != 1 || file.Str("kind") != (drawing ? "drawing" : "chart") ||
                data.Arr("strokes") == null || (drawing ? data.Count != 1 || data.Arr("strokes").Count == 0 : data.Arr("features") == null))
                throw new InvalidDataException(invalid);
            if (data.Arr("strokes").Count > 20000) throw new InvalidDataException(invalid);
            var groupLocks = new Dictionary<string, bool>();
            int count = 0;
            foreach (var entry in data.Arr("strokes"))
            {
                var row = entry as Dictionary<string, object>;
                var pts = row?.Arr("points");
                if (pts == null || (count += pts.Count) > 2000000 || pts.Count > 32768 || pts.Count < 2 ||
                    !(row.Num("baseZoom") >= 1 && row.Num("baseZoom") <= 100000) ||
                    !(row.Num("width") >= 1 && row.Num("width") <= 40) ||
                    !(Math.Abs(row.Num("lat") ?? 91) <= 90 && Math.Abs(row.Num("lon") ?? 181) <= 180) ||
                    row.Arr("pressures") is List<object> pressure && (pressure.Count * 2 != pts.Count ||
                        pressure.Exists(v => !(v is double || v is int || v is long))))
                    throw new InvalidDataException(invalid);
                if (row.Str("groupId") is string group)
                {
                    bool locked = row.Bool("locked") == true;
                    if (group.Length == 0 || group.Length > 120 || groupLocks.TryGetValue(group, out bool prior) && prior != locked)
                        throw new InvalidDataException(invalid);
                    groupLocks[group] = locked;
                }
            }
            var chart = FromJson(data);
            chart.FollowLive = false; chart.FollowStartOffset = 0; chart.Recording = null;
            chart.RecorderKeys = null;
            foreach (string key in new List<string>(chart.Extra.Keys))
                if (Array.IndexOf(ChartSync.ChartFields, key) < 0) chart.Extra.Remove(key);
            var roundTrip = chart.ToJson();
            foreach (string key in ChartSync.ItemLists)
                if ((data.Arr(key)?.Count ?? 0) != (roundTrip.Arr(key)?.Count ?? 0)) throw new InvalidDataException(invalid);
            if ((data.Arr("route")?.Count ?? 0) != chart.Route.Count) throw new InvalidDataException(invalid);
            for (int i = 0; i < chart.SavedRoutes.Count; i++)
                if ((data.Arr("savedRoutes")[i] as Dictionary<string, object>)?.Arr("points")?.Count != chart.SavedRoutes[i].Points.Count)
                    throw new InvalidDataException(invalid);
            for (int i = 0; i < chart.Comparisons.Count; i++)
                if ((data.Arr("comparisons")[i] as Dictionary<string, object>)?.Arr("points")?.Count != chart.Comparisons[i].Points.Count)
                    throw new InvalidDataException(invalid);
            if (chart.Searches.Exists(s => s.AnchorId != null && chart.Item(s.AnchorId) == null)) throw new InvalidDataException(invalid);
            // Shared from a game with another clock: in this game's miles, everything where it was drawn.
            chart.FollowClock(all: true);
            if (!drawing) return chart;
            foreach (var p in chart.Art) { p.Extra = null; p.GroupId = null; p.Locked = false; }
            return chart;
        }
    }

    // Private ancillary PNG chunk. Readers that don't know Chartroom skip it.
    internal static class ExchangePng
    {
        public const int Limit = 64 * 1024 * 1024;
        public static string[] ListFiles(string folder)
        {
            var pngs = new List<string>();
            foreach (string path in Directory.GetFiles(folder, "*", SearchOption.TopDirectoryOnly))
                if (string.Equals(Path.GetExtension(path), ".png", StringComparison.OrdinalIgnoreCase)) pngs.Add(path);
            pngs.Sort(StringComparer.OrdinalIgnoreCase);
            return pngs.ToArray();
        }

        private static int Read(byte[] b, int i) => b[i] << 24 | b[i + 1] << 16 | b[i + 2] << 8 | b[i + 3];
        private static void Put(byte[] b, int i, int n)
        {
            for (int j = 3; j >= 0; j--) { b[i + j] = (byte)n; n >>= 8; }
        }

        private static readonly uint[] CrcTable = BuildCrcTable();

        private static uint[] BuildCrcTable()
        {
            var table = new uint[256];
            for (uint i = 0; i < table.Length; i++)
            {
                uint value = i;
                for (int bit = 0; bit < 8; bit++)
                    value = (value >> 1) ^ ((value & 1) == 0 ? 0u : 0xedb88320u);
                table[i] = value;
            }
            return table;
        }

        private static int Crc(byte[] b, int start, int length)
        {
            uint crc = uint.MaxValue;
            for (int i = start; i < start + length; i++)
                crc = CrcTable[(crc ^ b[i]) & 255] ^ (crc >> 8);
            return (int)~crc;
        }

        public static byte[] Embed(byte[] png, Dictionary<string, object> file)
        {
            var text = Encoding.UTF8.GetBytes(SimpleJson.Stringify(file));
            if (text.Length > Limit / 2 || png.Length + text.Length + 12 > Limit) throw new InvalidDataException("File too large.");
            int at = png.Length - 12;
            var b = new byte[png.Length + text.Length + 12];
            Array.Copy(png, b, at);
            Put(b, at, text.Length); Put(b, at + 4, 0x73774368);
            text.CopyTo(b, at + 8);
            Put(b, at + 8 + text.Length, Crc(b, at + 4, text.Length + 4));
            Array.Copy(png, at, b, b.Length - 12, 12);
            return b;
        }
        public static Dictionary<string, object> Decode(byte[] b)
        {
            const string invalid = "Damaged or oversized PNG.";
            if (b.Length < 45 || b.Length > Limit || Read(b, 0) != unchecked((int)0x89504e47) || Read(b, 4) != 0x0d0a1a0a ||
                Read(b, 8) != 13 || Read(b, 12) != 0x49484452 || Read(b, 16) < 1 || Read(b, 20) < 1 || Read(b, 16) > 4096 || Read(b, 20) > 4096)
                throw new InvalidDataException(invalid);
            string text = null;
            bool pixels = false;
            for (int i = 8; i <= b.Length - 12;)
            {
                int n = Read(b, i), type = Read(b, i + 4);
                if (n < 0 || n > b.Length - i - 12 || Crc(b, i + 4, n + 4) != Read(b, i + n + 8)) throw new InvalidDataException(invalid);
                if (type == 0x49444154) pixels = true;
                if (type == 0x73774368)
                {
                    if (text != null || n > Limit / 2) throw new InvalidDataException(invalid);
                    text = new UTF8Encoding(false, true).GetString(b, i + 8, n);
                }
                i += n + 12;
                if (type == 0x49454e44 && i == b.Length && pixels && n == 0)
                {
                    if (text == null) throw new InvalidDataException("No editable Chartroom data in this image.");
                    return SimpleJson.ParseObject(text);
                }
            }
            throw new InvalidDataException(invalid);
        }
    }
}
