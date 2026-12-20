using System;
using System.IO;
using UnityEngine;

namespace ChartroomAtSea
{
    internal sealed partial class ChartMode
    {
        private static void CloseFiles()
        {
            Ui.FileMode = Ui.FileStatus = null;
            Ui.FileContent = null;
            Ui.ImportPreview = null;
            Ui.PasteText = "";
            Ui.FilePreview = null;
            Ui.FilePixels = null;
            Ui.Files = Array.Empty<string>();
        }

        private void VoyageAction(ChartData chart, string verb, string arg)
        {
            try
            {
                Ui.FileStatus = "";
                if (verb == "transfer")
                {
                    CloseFiles();
                    SetTool("select");
                    Ui.OpenNote = null;
                    Ui.FileScroll = 0;
                    Ui.FileMode = arg == "paste" ? "Paste positions" : arg == "export" ? "Export voyage" : "Import track";
                    if (arg == "export")
                    {
                        var points = chart.ExportableTrackPoints();
                        Ui.FileName = "Voyage";
                        Ui.ExportRange = points.Count + " timed positions from the latest game";
                        int first = points.FindIndex(p => chart.IsSelected(p.Id));
                        int last = points.FindLastIndex(p => chart.IsSelected(p.Id));
                        Ui.ExportFirst = (first >= 0 && last > first ? first + 1 : 1).ToString();
                        Ui.ExportLast = (last > first ? last + 1 : points.Count).ToString();
                        return;
                    }
                }
                if (verb == "file-accept")
                {
                    if (Ui.FileMode == "Export voyage")
                    {
                        string name = Ui.FileName.Trim().TrimEnd('.');
                        if (name.Length == 0 || name.Length > 80 || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                            throw new FormatException("Choose a valid voyage name.");
                        if (!int.TryParse(Ui.ExportFirst, out int first) || !int.TryParse(Ui.ExportLast, out int last))
                            throw new FormatException("Enter the first and last position numbers.");
                        string json = VoyageTransfer.Export(chart, name, first, last, Plugin.Version);
                        string path = Path.Combine(VoyageFollower.VoyagesFolder(), name + ".voyage.json");
                        if (File.Exists(path)) throw new FormatException("File exists. Choose another name.");
                        using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write))
                        using (var writer = new StreamWriter(stream)) writer.Write(json);
                        Ui.FileStatus = "Saved " + Path.GetFileName(path);
                    }
                    else if (Ui.ImportPreview != null)
                    {
                        int count = VoyageTransfer.Import(chart, Ui.ImportPreview);
                        Ui.FileStatus = $"Added {count} new positions. Checked discoveries.";
                        Ui.ImportPreview = null;
                        Ui.PasteText = "";
                    }
                    else Ui.ImportPreview = VoyageTransfer.Read(Ui.PasteText);
                }
                else if (verb == "file-pick")
                {
                    if (!int.TryParse(arg, out int index) || index < 0 || index >= Ui.Files.Length) return;
                    Ui.ImportPreview = VoyageTransfer.Read(File.ReadAllText(Ui.Files[index]));
                }
                else
                {
                    Ui.ImportPreview = null;
                    if (Ui.FileMode != "Import track") return;
                    var files = Array.FindAll(Directory.GetFiles(VoyageFollower.VoyagesFolder()), path =>
                        path.EndsWith(".jsonl", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".txt", StringComparison.OrdinalIgnoreCase));
                    Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                    Ui.Files = files;
                }
            }
            catch (FormatException error) { Ui.FileStatus = error.Message; }
            catch (Exception) { Ui.FileStatus = "Could not read or write this voyage. Check the file and folder."; }
        }

        private void FileAction(ChartData chart, string verb, string arg)
        {
            if (verb == "file-close") { CloseFiles(); return; }
            if (verb == "file-toggle") { Ui.Editable = !Ui.Editable; return; }
            if (verb == "transfer" || SheetLayout.IsVoyageDialog(Ui.FileMode))
            {
                VoyageAction(chart, verb, arg);
                return;
            }
            if (verb == "files")
            {
                CloseFiles();
                SetTool("select");
                Ui.FileMode = arg;
                Ui.Editable = true;
                Ui.OpenNote = null;
            }
            bool drawing = Ui.FileMode.EndsWith("drawing"), saving = Ui.FileMode.StartsWith("Export");
            string folder = Path.Combine(BepInEx.Paths.ConfigPath, "ChartroomAtSea", drawing ? "Drawings" : "Charts");
            try
            {
                Directory.CreateDirectory(folder);
                Ui.FileStatus = "";
                if (verb == "file-accept")
                {
                    if (saving)
                    {
                        string name = Ui.FileName.Trim().TrimEnd('.');
                        if (name.Length == 0 || name.Length > 100 || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                            name.Contains("/") || name.Contains("\\")) throw new InvalidDataException("Choose a valid file name.");
                        string path = Path.Combine(folder, name + (drawing ? ".drawing.png" : ".chart.png"));
                        byte[] bytes = Ui.Editable ? ExchangePng.Embed(Ui.FilePixels, Ui.FileContent.Portable(drawing, name)) : Ui.FilePixels;
                        if (Ui.Editable) ChartData.ReadPortable(ExchangePng.Decode(bytes), drawing);
                        if (File.Exists(path)) { Ui.FileStatus = "File exists. Choose another name."; return; }
                        using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write)) stream.Write(bytes, 0, bytes.Length);
                        Ui.FileStatus = "Saved " + Path.GetFileName(path);
                        return;
                    }
                    if (drawing)
                    {
                        Ui.Placement = Ui.FileContent;
                        Ui.PlacementScale = 1;
                    }
                    else chart.ImportChart(Ui.FileContent);
                    CloseFiles();
                    return;
                }
                if (saving)
                {
                    Ui.FileName = drawing ? chart.SelectedStrokes()[0].Name : chart.Extra.Str("name");
                    if (string.IsNullOrWhiteSpace(Ui.FileName)) Ui.FileName = drawing ? "Drawing" : "Chart";
                    Ui.FileContent = drawing ? chart.DrawingOnly() : ChartData.FromJson(chart.ToJson());
                    Ui.FilePixels = ChartRenderer.ExportImage(Ui.FileContent, drawing);
                    Ui.FilePreview = ArtGallery.Import(Ui.FilePixels, 512);
                }
                else if (verb == "file-pick")
                {
                    string path = Ui.Files[int.Parse(arg)];
                    if (new FileInfo(path).Length > ExchangePng.Limit) throw new InvalidDataException("File too large.");
                    var bytes = File.ReadAllBytes(path);
                    var file = ExchangePng.Decode(bytes);
                    var content = ChartData.ReadPortable(file, drawing);
                    Ui.FileName = file.Str("name", Path.GetFileNameWithoutExtension(path));
                    if (Ui.FileName.Length > 100) Ui.FileName = Ui.FileName.Substring(0, 100);
                    Ui.FilePreview = ArtGallery.Import(bytes, 512);
                    Ui.FileContent = content;
                }
                else
                {
                    Ui.Files = ExchangePng.ListFiles(folder);
                    Ui.FileScroll = 0;
                }
            }
            catch (Exception error)
            {
                if (verb != "file-accept") Ui.FileContent = null;
                Ui.FileStatus = error is InvalidDataException ? error.Message : "Could not read or write this file.";
                Plugin.Log.LogWarning("Chartroom file operation failed: " + error.GetType().Name);
            }
        }
    }

    internal static partial class ChartRenderer
    {
        /// <summary>A chart's picture as a PNG, on the paper's own width.</summary>
        public static byte[] ExportImage(ChartData chart, bool drawing)
        {
            int laidOut = SheetLayout.Width;
            SheetLayout.Width = SheetLayout.NormalWidth;
            exporting = true;
            try { return ExportSheet(chart, drawing); }
            finally { SheetLayout.Width = laidOut; exporting = false; }
        }

        private static byte[] ExportSheet(ChartData chart, bool drawing)
        {
            var map = new SheetRect(SheetLayout.Margin, SheetLayout.Margin, SheetLayout.Width - 2 * SheetLayout.Margin, SheetLayout.Height - 2 * SheetLayout.Margin);
            double lon = chart.ViewLon, lat = chart.ViewLat, zoom = chart.Zoom;
            var old = RenderTexture.active;
            int w = SheetLayout.Width * 2, h = SheetLayout.Height * 2;
            var target = RenderTexture.GetTemporary(w, h, 16, RenderTextureFormat.ARGB32);
            Texture2D texture = null, crop = null;
            try
            {
                chart.Fit(map, true);
                if (!drawing) chart.Zoom = Math.Min(chart.Zoom, ChartData.MaxZoom);
                EnsureStage();
                camera.backgroundColor = drawing ? Clear : (Color)new Color32(226, 210, 172, 255);
                Render(target, chart, null, drawing);
                RenderTexture.active = target;
                texture = new Texture2D(w, h, TextureFormat.RGBA32, false);
                texture.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                if (!drawing) return texture.EncodeToPNG();
                var pixels = texture.GetPixels32();
                int left = w, right = -1, bottom = h, top = -1;
                for (int i = 0; i < pixels.Length; i++)
                {
                    if (pixels[i].a == 0) continue;
                    left = Math.Min(left, i % w); right = Math.Max(right, i % w);
                    bottom = Math.Min(bottom, i / w); top = Math.Max(top, i / w);
                    // Sprites/Default blends premultiplied colour. PNG stores straight alpha.
                    int alpha = pixels[i].a;
                    if (alpha < 255)
                    {
                        pixels[i].r = (byte)Math.Min(255, pixels[i].r * 255 / alpha);
                        pixels[i].g = (byte)Math.Min(255, pixels[i].g * 255 / alpha);
                        pixels[i].b = (byte)Math.Min(255, pixels[i].b * 255 / alpha);
                    }
                }
                if (right < 0) throw new InvalidDataException("No visible strokes.");
                int width = right - left + 17, height = top - bottom + 17;
                var trimmed = new Color32[width * height];
                for (int y = bottom; y <= top; y++) Array.Copy(pixels, y * w + left, trimmed, (y - bottom + 8) * width + 8, right - left + 1);
                crop = new Texture2D(width, height, TextureFormat.RGBA32, false);
                crop.SetPixels32(trimmed);
                crop.Apply();
                return crop.EncodeToPNG();
            }
            finally
            {
                chart.ViewLat = lat; chart.ViewLon = lon; chart.Zoom = zoom;
                if (camera != null) { camera.targetTexture = null; camera.backgroundColor = Clear; }
                RenderTexture.active = old;
                RenderTexture.ReleaseTemporary(target);
                if (texture != null) UnityEngine.Object.Destroy(texture);
                if (crop != null) UnityEngine.Object.Destroy(crop);
            }
        }
    }
}
