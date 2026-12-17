using System;
using System.Collections.Generic;
using System.Globalization;

namespace ChartroomAtSea
{
    // The normalized PNG and stroke offsets are immutable after placement. Undo copies only the placement.
    internal sealed class ArtAsset
    {
        public readonly string Id, Png;
        public readonly int Width, Height;

        private ArtAsset(string id, string png, int width, int height)
        {
            Id = id; Png = png; Width = width; Height = height;
        }

        // Check dimensions before decoding so huge compressed images cannot exhaust memory.
        public static bool CanImport(byte[] b)
        {
            int Word(int i) => b[i]*256 + b[i+1];
            int U16(int i) => b[i] | (b[i+1] << 8);
            uint U32(int i) => (uint)(b[i] | (b[i+1] << 8) | (b[i+2] << 16) | (b[i+3] << 24));
            bool Fits(long w, long h) => w > 0 && h > 0 && w <= 8192 && h <= 8192 && w * h <= 16777216;
            if (b == null || b.Length < 10) return false;
            // GIF87a / GIF89a
            if (b[0] == 'G' && b[1] == 'I' && b[2] == 'F' && b[3] == '8' && (b[4] == '7' || b[4] == '9') && b[5] == 'a')
                return Fits(U16(6), U16(8));
            // PNG
            if (b.Length >= 24 && Word(0) == 0x8950 && Word(2) == 0x4e47 && Word(4) == 0x0d0a && Word(6) == 0x1a0a)
                return Word(16) == 0 && Word(20) == 0 && Fits(Word(18), Word(22));
            // BMP
            if (b.Length >= 26 && b[0] == 'B' && b[1] == 'M')
            {
                uint dib = U32(14);
                if (dib == 12) return Fits(U16(18), U16(20));
                if (dib >= 40)
                {
                    int w = (int)U32(18), h = (int)U32(22);
                    return h != int.MinValue && Fits(w, Math.Abs(h));
                }
                return false;
            }
            // WebP (VP8, VP8L, VP8X)
            if (b.Length >= 25 && b[0] == 'R' && b[1] == 'I' && b[2] == 'F' && b[3] == 'F'
                && b[8] == 'W' && b[9] == 'E' && b[10] == 'B' && b[11] == 'P')
            {
                if (b[12] == 'V' && b[13] == 'P' && b[14] == '8' && b[15] == ' ' && b.Length >= 30
                    && (b[20] & 1) == 0 && b[23] == 0x9d && b[24] == 0x01 && b[25] == 0x2a)
                    return Fits(U16(26) & 0x3fff, U16(28) & 0x3fff);
                if (b[12] == 'V' && b[13] == 'P' && b[14] == '8' && b[15] == 'L' && b[20] == 0x2f)
                {
                    uint bits = U32(21);
                    return Fits((bits & 0x3fff) + 1, ((bits >> 14) & 0x3fff) + 1);
                }
                if (b[12] == 'V' && b[13] == 'P' && b[14] == '8' && b[15] == 'X' && b.Length >= 30)
                {
                    int w = (b[24] | (b[25] << 8) | (b[26] << 16)) + 1;
                    int h = (b[27] | (b[28] << 8) | (b[29] << 16)) + 1;
                    return Fits(w, h);
                }
                return false;
            }
            // JPEG
            if (b.Length < 24 || Word(0) != 0xffd8) return false;
            for (int i = 2; i+9 < b.Length && b[i] == 0xff;)
            {
                if (b[i+1] == 0xff) { i++; continue; }
                int marker = b[i+1], size = Word(i+2);
                if (size < 2 || i+2+size > b.Length || marker == 0xda) return false;
                if (marker >= 0xc0 && marker <= 0xc2) return size >= 8 && Fits(Word(i+7), Word(i+5));
                i += 2+size;
            }
            return false;
        }

        public static ArtAsset Read(string id, string png)
        {
            if (string.IsNullOrEmpty(id) || png == null || png.Length > 6000000 || !png.StartsWith("iVBORw0KGgoAAAANSUhEUg", StringComparison.Ordinal)) return null;
            try
            {
                var bytes = Convert.FromBase64String(png);
                if (bytes.Length < 45) return null;
                int Dimension(int i) => bytes[i] == 0 && bytes[i+1] == 0 ? bytes[i+2] * 256 + bytes[i+3] : 0;
                int width = Dimension(16), height = Dimension(20);
                return width > 0 && height > 0 && width <= 1024 && height <= 1024 ? new ArtAsset(id, png, width, height) : null;
            }
            catch (FormatException) { return null; }
        }
    }

    internal sealed class ChartArt : ChartItem
    {
        public ArtAsset Asset;
        public IList<double> Points;
        public IList<double> Pressures;
        public string GroupId;
        public string Name = "", Style = "original", Color = "#382718";
        public double Width = 3, Opacity = 100, BaseZoom = 30, Rotation;
        public double ScreenX = 0.5, ScreenY = 0.5;
        public bool Fixed;
        public bool IsStroke => Asset == null;
        public string Layer => IsStroke ? "drawings" : "artwork";
        public double Span(double zoom) => Width * (Fixed ? ChartData.SheetPerScreen : zoom / BaseZoom);

        public void SheetCenter(ChartData chart, SheetRect map, out double x, out double y)
        {
            if (!IsStroke && Fixed) { x = map.X + ScreenX * map.W; y = map.Top - ScreenY * map.H; }
            else chart.ToSheet(map, Lon, Lat, out x, out y);
        }
        public static bool ValidColor(string s) => s?.Length == 7 && s[0] == '#' &&
            int.TryParse(s.Substring(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out _);

        public const double Knob = 24 * ChartData.SheetPerScreen;

        // Rotate the pointer into the picture's local coordinates, where the corners stay axis-aligned.
        public int Handle(double dx, double dy, double zoom)
        {
            double a = Rotation * Math.PI / 180, c = Math.Cos(a), s = Math.Sin(a);
            double x = dx*c - dy*s, y = dx*s + dy*c;
            double w = Span(zoom)/2, h = w * Asset.Height/Asset.Width;
            double d = 9 * ChartData.SheetPerScreen;
            if (Math.Abs(x) <= d && Math.Abs(y-h-Knob) <= d) return 2;
            return Math.Abs(Math.Abs(x)-w) <= d && Math.Abs(Math.Abs(y)-h) <= d ? 1 : 0;
        }

        public void Transform(double dx, double dy, double zoom, bool rotate)
        {
            if (rotate) Rotation = Math.Round(Math.Atan2(dx,dy)*180/Math.PI);
            else
            {
                double ratio = (double)Asset.Height/Asset.Width;
                double diameter = 2*Math.Sqrt((dx*dx+dy*dy)/(1+ratio*ratio));
                Width = ChartData.Clamp(Math.Round(Width * diameter / Span(zoom)), 1, 2048);
            }
        }

        public bool Hit(ChartData chart, SheetRect map, double sx, double sy, double reach = 7)
        {
            if (!IsStroke)
            {
                SheetCenter(chart, map, out double cx, out double cy);
                double dx = sx - cx, dy = sy - cy, half = Span(chart.Zoom) / 2;
                double a = Rotation * Math.PI / 180, c = Math.Cos(a), s = Math.Sin(a);
                return Math.Abs(dx*c - dy*s) <= half && Math.Abs(dx*s + dy*c) <= half * Asset.Height / Asset.Width;
            }
            chart.ToWorld(map, sx, sy, out double lon, out double lat);
            return Hit(lon, lat, chart.Zoom, reach);
        }

        public bool Hit(double lon, double lat, double zoom, double reach = 7)
        {
            double x = (lon - Lon) * zoom, y = (lat - Lat) * zoom, half = Span(zoom) / 2;
            if (!IsStroke)
            {
                double a = Rotation * Math.PI / 180, c = Math.Cos(a), s = Math.Sin(a);
                return Math.Abs(x*c - y*s) <= half && Math.Abs(x*s + y*c) <= half * Asset.Height / Asset.Width;
            }
            if (Points.Count == 2)
            {
                x -= Points[0]*zoom; y -= Points[1]*zoom;
                return x*x+y*y <= (half+reach)*(half+reach);
            }
            for (int i = 2; i < Points.Count; i += 2)
                if (ChartData.SegmentDistance(x, y, Points[i-2]*zoom, Points[i-1]*zoom, Points[i]*zoom, Points[i+1]*zoom) <= half + reach) return true;
            return false;
        }

        private static double[] ReadDoubles(Dictionary<string, object> f, string key)
        {
            if (f == null || !f.TryGetValue(key, out object raw) || raw == null) return null;
            if (raw is IList<double> nums)
            {
                var copy = new double[nums.Count];
                for (int i = 0; i < nums.Count; i++) copy[i] = nums[i];
                return copy;
            }
            if (raw is List<object> list)
            {
                var copy = new double[list.Count];
                for (int i = 0; i < list.Count; i++)
                {
                    var v = list[i];
                    if (!(v is double || v is long || v is int)) return null;
                    copy[i] = Convert.ToDouble(v);
                }
                return copy;
            }
            return null;
        }

        public static ChartArt Read(Dictionary<string, object> f, bool stroke, Dictionary<string, ArtAsset> assets)
        {
            var art = new ChartArt
            {
                GroupId = stroke ? f.Str("groupId") : null,
                Name = f.Str("name", ""),
                Width = ChartData.Clamp(f.Num("width") ?? 3, 1, stroke ? 40 : 2048),
                BaseZoom = ChartData.Clamp(f.Num("baseZoom") ?? 30, 1, 100000),
                Opacity = ChartData.Clamp(f.Num("opacity") ?? 100, 0, 100)
            };
            if (ValidColor(f.Str("color"))) art.Color = f.Str("color");
            if (stroke)
            {
                string brush = f.Str("brush");
                art.Style = Brush.Find(brush) != null ? brush : "fountain";
                var pts = ReadDoubles(f, "points");
                if (pts == null || pts.Length < 2 || pts.Length > 32768 || pts.Length % 2 != 0) return null;
                for (int i = 0; i < pts.Length; i++)
                    if (!(Math.Abs(pts[i]) <= 720)) return null;
                art.Points = pts;
                var pv = ReadDoubles(f, "pressures");
                if (pv != null && pv.Length * 2 == art.Points.Count)
                {
                    for (int i = 0; i < pv.Length; i++) pv[i] = ChartData.Clamp(pv[i], 0.05, 1.0);
                    art.Pressures = pv;
                }
            }
            else
            {
                if (!assets.TryGetValue(f.Str("assetId", ""), out art.Asset)) return null;
                art.Name = f.Str("name", "");
                if (art.Name.Length > 100) art.Name = art.Name.Substring(0, 100);
                art.Fixed = f.Bool("fixed") == true;
                art.ScreenX = ChartData.Clamp(f.Num("screenX") ?? 0.5, 0, 1);
                art.ScreenY = ChartData.Clamp(f.Num("screenY") ?? 0.5, 0, 1);
                art.Rotation = (f.Num("rotation") ?? 0) % 360;
                if (f.Str("style") == "ink" || f.Str("style") == "parchment" || f.Str("style") == "oil") art.Style = f.Str("style");
            }
            return art;
        }
    }

    internal sealed partial class ChartData
    {
        public void Place(ChartArt art)
        {
            Record();
            if (!art.IsStroke)
                foreach (var other in Art)
                    if (other.Asset?.Png == art.Asset.Png) { art.Asset = other.Asset; break; }
            art.Lon = Clamp(art.Lon, -180, 180);
            art.Lat = Clamp(art.Lat, -90, 90);
            art.Id = NewId(art.IsStroke ? "stroke" : "art");
            Art.Add(art);
            Reveal(art);
            Select(art.Id, false);
        }

        private void WriteArt(Dictionary<string, object> json)
        {
            var assets = new List<object>();
            var seen = new HashSet<string>();
            var images = new List<object>();
            var strokes = new List<object>();
            foreach (var a in Art)
            {
                var item = Json(a);
                item["color"] = a.Color; item["opacity"] = a.Opacity;
                item["baseZoom"] = a.BaseZoom; item["width"] = a.Width;
                if (a.IsStroke)
                {
                    if (a.GroupId != null) { item["groupId"] = a.GroupId; item["name"] = a.Name; }
                    item["brush"] = a.Style;
                    item["points"] = a.Points;
                    if (a.Pressures != null && a.Pressures.Count * 2 == a.Points.Count)
                        item["pressures"] = a.Pressures;
                    strokes.Add(item);
                    continue;
                }
                if (seen.Add(a.Asset.Id)) assets.Add(new Dictionary<string, object> { ["id"] = a.Asset.Id, ["png"] = a.Asset.Png });
                item["assetId"] = a.Asset.Id; item["style"] = a.Style; item["name"] = a.Name;
                item["fixed"] = a.Fixed; item["rotation"] = a.Rotation;
                if (a.Fixed) { item["screenX"] = Math.Round(a.ScreenX, 6); item["screenY"] = Math.Round(a.ScreenY, 6); }
                images.Add(item);
            }
            json["imageAssets"] = assets;
            json["artwork"] = images;
            json["strokes"] = strokes;
        }
    }
}
