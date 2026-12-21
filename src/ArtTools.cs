using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ChartroomAtSea
{
    internal sealed partial class ChartMode
    {
        private void StartArt(ChartData chart, SheetRect map, Vector2 at, string tool)
        {
            chart.ToWorld(map, at.x, at.y, out double lon, out double lat);
            pressButton = -1;
            if (tool == "art")
            {
                if (Ui.Pending == null) return;
                Ui.Pending.Lon = lon; Ui.Pending.Lat = lat;
                Ui.Pending.BaseZoom = chart.Zoom / ChartData.SheetPerScreen;
                chart.Place(Ui.Pending);
                SetTool("select");
                return;
            }
            if (Ui.Eraser)
            {
                if (!chart.Layer("drawings")) return;
                for (int i = chart.Art.Count - 1; i >= 0; i--)
                {
                    var a = chart.Art[i];
                    if (!a.IsStroke || a.GroupId != null || a.Locked || !a.Hit(lon, lat, chart.Zoom, Ui.EraserRadius * ChartData.SheetPerScreen)) continue;
                    chart.Select(a.Id, false);
                    chart.DeleteSelected();
                    break;
                }
                return;
            }
            Ui.Draft = (ChartArt)Ui.Pen.Clone();
            Ui.Draft.BaseZoom = chart.Zoom / ChartData.SheetPerScreen;
            Ui.Draft.Lon = lon; Ui.Draft.Lat = lat;
            Ui.Draft.Points = new List<double> { 0, 0 };
            pressButton = 0;
            drag = Drag.Draw;
        }

        private static void Sample(ChartData chart, SheetRect map, Vector2 at)
        {
            var s = Ui.Draft;
            chart.ToWorld(map, at.x, at.y, out double lon, out double lat);
            double x = lon - s.Lon, y = lat - s.Lat;
            var p = s.Points;
            int n = p.Count;
            double dx = x - p[n-2], dy = y - p[n-1];
            if (n >= 32768 || (dx*dx + dy*dy)*chart.Zoom*chart.Zoom < 4*ChartData.SheetPerScreen*ChartData.SheetPerScreen) return;
            p.Add(x);
            p.Add(y);
        }

        private static string ArtValue(string field, ChartArt art)
        {
            if (art == null) return "";
            switch (field)
            {
                case "art-reach": return SheetLayout.FormatNumber(Ui.EraserRadius);
                case "art-name": return art.Name;
                case "art-width": return SheetLayout.FormatNumber(art.Width);
                case "art-opacity": return SheetLayout.FormatNumber(art.Opacity);
                case "art-rotation": return SheetLayout.FormatNumber(art.Rotation);
                default: return art.Color;
            }
        }

        private static void EditArt(ChartData chart, ChartArt art, string field, string value)
        {
            if (art == null) return;
            if (field == "copy")
            {
                var copy = (ChartArt)art.Clone();
                copy.Locked = copy.Unlisted = false;
                if (copy.Fixed) copy.ScreenX = ChartData.Clamp(copy.ScreenX + 0.03, 0, 1);
                else copy.Lon = Math.Min(180, copy.Lon + 16 * ChartData.SheetPerScreen / chart.Zoom);
                chart.Place(copy);
                return;
            }
            if (art.Locked || value == ArtValue(field, art)) return;
            void Record() { if (art != Ui.Pen) chart.Record(); }
            switch (field)
            {
                case "art-reach":
                    if (ChartGeometry.TryParseNumber(value, 1, 60, out double radius)) Ui.EraserRadius = radius;
                    break;
                case "brush":
                    if (Brush.Find(value) != null && art.Style != value) { Record(); art.Style = value; }
                    break;
                case "style": Record(); art.Style = art.Style == "original" ? "parchment" : art.Style == "parchment" ? "ink" : art.Style == "ink" ? "oil" : "original"; break;
                case "fixed":
                    Record();
                    var map = SheetLayout.Map(chart);
                    if (!art.Fixed)
                    {
                        chart.ToSheet(map, art.Lon, art.Lat, out double cx, out double cy);
                        art.ScreenX = ChartData.Clamp((cx - map.X) / map.W, 0, 1);
                        art.ScreenY = ChartData.Clamp((map.Top - cy) / map.H, 0, 1);
                        art.Width = ChartData.Clamp(Math.Round(art.Span(chart.Zoom) / ChartData.SheetPerScreen), 1, 2048);
                        art.Fixed = true;
                    }
                    else
                    {
                        art.SheetCenter(chart, map, out double cx, out double cy);
                        chart.ToWorld(map, cx, cy, out double lon, out double lat);
                        art.Lon = ChartData.Clamp(lon, -180, 180);
                        art.Lat = ChartData.Clamp(lat, -90, 90);
                        art.BaseZoom = ChartData.Clamp(chart.Zoom / ChartData.SheetPerScreen, 1, 100000);
                        art.Fixed = false;
                    }
                    break;
                case "art-name": Record(); art.Name = value; break;
                case "art-color":
                    if (!value.StartsWith("#")) value = "#" + value;
                    if (ChartArt.ValidColor(value)) { Record(); art.Color = value; }
                    break;
                case "art-width":
                    if (ChartGeometry.TryParseNumber(value, 1, art.IsStroke ? 40 : 2048, out double width)) {
                        Record();
                        art.Width = width;
                        if (art == Ui.Pen) art.BaseZoom = 0;
                    }
                    break;
                case "art-opacity":
                    if (ChartGeometry.TryParseNumber(value, 0, 100, out double opacity)) { Record(); art.Opacity = opacity; }
                    break;
                case "art-rotation":
                    if (ChartGeometry.TryParseNumber(value, -360, 360, out double angle)) { Record(); art.Rotation = angle; }
                    break;
            }
        }
    }

    internal static class ArtGallery
    {
        private static readonly Dictionary<string, ArtAsset> ThumbCache = new Dictionary<string, ArtAsset>(StringComparer.OrdinalIgnoreCase);

        public static void ClearCache() => ThumbCache.Clear();

        private static ArtAsset Thumbnail(string file)
        {
            if (ThumbCache.TryGetValue(file, out var cached)) return cached;
            try
            {
                if (new FileInfo(file).Length > 16 * 1024 * 1024) return ThumbCache[file] = null;
                return ThumbCache[file] = Import(File.ReadAllBytes(file), 192);
            }
            catch (Exception) { return ThumbCache[file] = null; }
        }

        public static void Browse(ChartUiState ui, string action)
        {
            ui.Pending = null;
            ui.ArtPrev = ui.ArtNext = null;
            try
            {
                if (action == "refresh")
                {
                    ThumbCache.Clear();
                    ui.ArtFiles = ImageDecoder.CollectImages(Plugin.PictureFolders?.Value);
                    ui.ArtIndex = 0;
                }
                if (action == "quality") ui.HighQuality = !ui.HighQuality;
                int count = ui.ArtFiles.Length;
                if (count == 0) { ui.ArtMessage = "Add folders in the config and refresh."; return; }
                ui.ArtIndex = (ui.ArtIndex + count + (action == "prev" ? -1 : action == "next" ? 1 : 0)) % count;
                string file = ui.ArtFiles[ui.ArtIndex];
                if (new FileInfo(file).Length > 16*1024*1024) { ui.ArtMessage = "File exceeds 16 MiB."; return; }
                var raw = File.ReadAllBytes(file);
                var asset = Import(raw, ui.HighQuality ? 1024 : 512);
                if (asset == null)
                {
                    ui.ArtMessage = ImageDecoder.IsWebP(raw) ? "WebP could not be decoded on this system." : "Invalid or oversized picture.";
                    return;
                }
                string name = Path.GetFileNameWithoutExtension(file);
                if (name.Length > 100) name = name.Substring(0, 100);
                ui.Pending = new ChartArt { Asset = asset, Name = name, Width = Math.Max(1, Math.Round(140.0*asset.Width / Math.Max(asset.Width, asset.Height))) };
                ui.ArtMessage = (ui.ArtIndex+1) + "/" + count + " " + name;
                if (count == 2) ui.ArtNext = Thumbnail(ui.ArtFiles[(ui.ArtIndex + 1) % 2]);
                else if (count >= 3)
                {
                    ui.ArtPrev = Thumbnail(ui.ArtFiles[(ui.ArtIndex + count - 1) % count]);
                    ui.ArtNext = Thumbnail(ui.ArtFiles[(ui.ArtIndex + 1) % count]);
                }
            }
            catch (Exception) { ui.ArtMessage = "Cannot read the artwork folder or picture."; }
        }

        internal static ArtAsset Import(byte[] bytes, int limit)
        {
            if (!ArtAsset.CanImport(bytes)) return null;
            Texture2D source = null;
            Texture2D result = null;
            var old = RenderTexture.active;
            RenderTexture target = null;
            try
            {
                if (ImageDecoder.IsPng(bytes) || ImageDecoder.IsJpeg(bytes))
                {
                    source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (!source.LoadImage(bytes, true)) return null;
                }
                else
                {
                    if (!ImageDecoder.TryDecodeRgba(bytes, out var rgba, out int sw, out int sh)) return null;
                    source = new Texture2D(sw, sh, TextureFormat.RGBA32, false);
                    source.LoadRawTextureData(rgba);
                    source.Apply(false, true);
                }
                float scale = Mathf.Min(1, (float)limit / Mathf.Max(source.width, source.height));
                int w = Mathf.Max(1, Mathf.RoundToInt(source.width*scale)), h = Mathf.Max(1, Mathf.RoundToInt(source.height*scale));
                target = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
                Graphics.Blit(source, target);
                RenderTexture.active = target;
                result = new Texture2D(w, h, TextureFormat.RGBA32, false);
                result.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                return ArtAsset.Read(ChartData.NewId("image"), Convert.ToBase64String(result.EncodeToPNG()));
            }
            finally
            {
                RenderTexture.active = old;
                if (target) RenderTexture.ReleaseTemporary(target);
                if (source) UnityEngine.Object.Destroy(source);
                if (result) UnityEngine.Object.Destroy(result);
            }
        }
    }
}
