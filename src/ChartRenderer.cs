using System.Collections.Generic;
using UnityEngine;

namespace ChartroomAtSea
{
    /// <summary>
    /// Draws a chart into a parchment's texture as ink on a transparent sheet, so the parchment's own paper, stains
    /// and torn edges show through. One hidden stage, far below the world and seen only by its own camera, is reused
    /// for every parchment. It renders only when a chart changes.
    /// </summary>
    internal static partial class ChartRenderer
    {
        private const int MapLayer = 29, UiLayer = 30; // unnamed in Sailwind's layer list
        private static readonly Vector3 StageOrigin = new Vector3(0f, -60000f, 0f);

        // Depths on the stage; the camera looks along +z from -10, so a more negative depth draws on top.
        private const float MapDepth = 0f, HaloDepth = -1f, LabelDepth = -1.5f;
        private const float UiDepth = -2f, UiTextDepth = -3f, OverlayDepth = -4f;
        // Each overlay (SheetElement.Tier) lies a step nearer the camera than the one before: its fill, then its
        // pictures, then its writing, so a later overlay covers all of an earlier one.
        private const float OverlayStep = 0.1f;
        private static float OverlayFill(int tier) => OverlayDepth - tier * OverlayStep;
        private static float OverlayPicture(int tier) => OverlayFill(tier) - OverlayStep * 0.3f;
        private static float OverlayText(int tier) => OverlayFill(tier) - OverlayStep * 0.6f;
        private static int drawingTier;

        private static GameObject stage;
        private static Camera camera;
        private static Mesh mapMesh, uiMesh;
        private static readonly List<Mesh> overlayMeshes = new List<Mesh>();
        private static Material fillMaterial;
        /// <summary>
        /// Dark writing. The font's own material blends a letter's alpha into the chart twice over, so the soft
        /// edges of every letter came out mostly clear and the parchment showed through the ink. Sprites/Default
        /// blends as the fills do (premultiplied), so the letters keep their full strength. It takes its colour
        /// from the font texture, which holds only alpha, so it is used for the dark inks alone.
        /// </summary>
        private static Material inkTextMaterial;
        private static Font font;
        /// <summary>Whether drawn lines, arrows and marks get a thin black edge (the `Line outlines` setting).</summary>
        public static bool LineOutlines = true;

        private static readonly List<TextMesh> mapTexts = new List<TextMesh>(), uiTexts = new List<TextMesh>();
        private static int mapTextsUsed, uiTextsUsed;

        public static RenderTexture CreateTexture(int width = SheetLayout.NormalWidth)
        {
            var texture = new RenderTexture(width, SheetLayout.Height, 16, RenderTextureFormat.ARGB32)
            {
                useMipMap = true,
                autoGenerateMips = true,
                antiAliasing = 1,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4,
                wrapMode = TextureWrapMode.Clamp
            };
            texture.Create();
            return texture;
        }

        /// <summary>
        /// Sizes a sheet's texture and quad to a width: wider than the paper while its chart is open, back to the
        /// closed sheet when it closes. The quad grows sideways about its middle; normalScale is its size at
        /// NormalWidth, and closedScale its closed size if that differs (a game chart's square print).
        /// </summary>
        internal static void Widen(ref RenderTexture texture, Material material, Transform surface, Vector3 normalScale, Vector3 normalPosition, bool open,
            int closedWidth = SheetLayout.NormalWidth, Vector3? closedScale = null)
        {
            if (!surface || !material) return;
            int width = open ? SheetLayout.Width : closedWidth;
            if (!texture || texture.width != width)
            {
                var old = texture;
                texture = CreateTexture(width);
                material.mainTexture = texture;
                // The sheet's depth copy (ChartParchment.AddDepth) cuts out the same ink.
                foreach (var copy in surface.GetComponentsInChildren<Renderer>(true))
                    if (copy.sharedMaterial && copy.sharedMaterial != material) copy.sharedMaterial.mainTexture = texture;
                if (old) { old.Release(); Object.Destroy(old); }
            }
            // Open, the sheet sits in the last opaque slot so its panels take the paper's shade, and its depth copy
            // holds the sea back behind them. Closed, both would let the game's ambient occlusion see the ink, which
            // then smudged every line and wash; there it draws see-through as it always did, out of the depth AO reads.
            material.renderQueue = (int)(open ? UnityEngine.Rendering.RenderQueue.GeometryLast : UnityEngine.Rendering.RenderQueue.Transparent);
            foreach (var copy in surface.GetComponentsInChildren<Renderer>(true))
                if (copy.transform != surface) copy.enabled = open;
            surface.localScale = open || closedScale == null
                ? new Vector3(normalScale.x * width / SheetLayout.NormalWidth, normalScale.y, normalScale.z)
                : closedScale.Value;
            // Open, it stands just off the paper, clear of the curled edges, which would otherwise cut through it.
            // Use a clamped local lift so a transient inventory scale can never distort the offset.
            if (open)
            {
                float parentZ = surface.parent ? Mathf.Max(0.25f, Mathf.Abs(surface.parent.lossyScale.z)) : 1f;
                surface.localPosition = new Vector3(normalPosition.x, normalPosition.y, normalPosition.z - OpenLift / parentZ);
            }
            else
            {
                surface.localPosition = normalPosition;
            }
        }

        private static bool exporting;
        private const float OpenLift = 0.06f;

        /// <summary>
        /// Draws the chart. While it is open (ui is given) the menus and panels show as the player left them;
        /// otherwise the map takes the whole sheet, which is what anyone glancing at the parchment wants to see. A
        /// closed chart is laid out on its own closed width, whatever chart is open.
        /// </summary>
        public static void Render(RenderTexture target, ChartData chart, ChartUiState ui, bool strokesOnly = false)
        {
            int laidOut = SheetLayout.Width;
            if (ui == null && !exporting) SheetLayout.Width = SheetLayout.ClosedWidth(chart);
            try { RenderSheet(target, chart, ui, strokesOnly); }
            finally { SheetLayout.Width = laidOut; }
        }

        private static void RenderSheet(RenderTexture target, ChartData chart, ChartUiState ui, bool strokesOnly)
        {
            EnsureStage();
            mapTextsUsed = uiTextsUsed = 0;
            var map = ui != null ? SheetLayout.Map(chart) : exporting ? SheetLayout.Closed : SheetLayout.ClosedMap(chart);

            var fills = new MeshBuilder();
            pendingLabels.Clear();
            labelBoxes.Clear();
            // Closed, a game chart's own picture is its map, so only an open chart or an export draws the print and
            // the map layers under the markings.
            bool baseMap = !strokesOnly && (chart.Print == null || ui != null || exporting);
            // Open sea charts draw their ocean background here so MapLayer viewport clipping keeps it inside the grid.
            DrawOceanBackground(!strokesOnly && chart.Print == null && ui != null ? PaperTheme.ActiveOceanTexture : null, map);
            DrawPrint(baseMap ? chart.Print : null, chart, map);
            if (baseMap && chart.Layer("grid")) DrawGrid(fills, chart, map);
            if (baseMap && ChartMap.Enabled && chart.Layer("tradeWinds"))
                DrawTradeWinds(fills, chart, map, chart.Layer("expandedWinds"), chart.Layer("climateWinds") || ChartWinds.CustomWindsFlag(chart) == true);
            if (baseMap && ChartMap.Enabled && chart.Layer("climateWinds"))
                DrawClimateWinds(fills, chart, map, ui?.ClimateColourblind ?? Plugin.ClimateWindsColourblind.Value);
            if (baseMap) DrawMapIslands(fills, chart, map);
            BeginArt();
            if (chart.Layer("artwork") && chart.Art.Exists(a => !a.IsStroke))
            {
                fills.Apply(backgroundMesh);
                fills = new MeshBuilder();
                foreach (var art in chart.Art)
                    if (!art.IsStroke) DrawImage(art, ArtAt(chart, map, art), (float)art.Span(chart.Zoom), false, false, null);
            }
            else backgroundMesh.Clear();
            if (chart.Layer("drawings"))
                foreach (var art in chart.Art)
                    if (art.IsStroke) DrawStroke(fills, chart, map, art, chart.IsSelected(art.Id));
            if (ui?.Placement != null && ui.HoverX.HasValue && ui.HoverY.HasValue)
            {
                chart.ToWorld(map,ui.HoverX.Value,ui.HoverY.Value,out double lon,out double lat);
                foreach (var p in ui.Placement.Positioned(lon,lat,ui.PlacementScale)) DrawStroke(fills,chart,map,p,false);
            }
            if (ui?.Draft != null) DrawStroke(fills, chart, map, ui.Draft, false);
            // Desktop's drawing order: areas and searches under winds and routes, places and notes on top.
            foreach (var feature in chart.Features)
                if (feature.IsArea && chart.Shown(feature)) DrawArea(fills, chart, map, feature, chart.IsSelected(feature.Id));
            var overlaps = chart.SearchLayout();
            foreach (var search in chart.Searches)
                if (chart.Shown(search))
                {
                    overlaps.TryGetValue(search, out var group);
                    DrawSearch(fills, chart, map, search, chart.IsSelected(search.Id), group);
                }
            foreach (var wind in chart.Winds)
                if (chart.Shown(wind)) DrawWind(fills, chart, map, wind, chart.IsSelected(wind.Id));
            DrawSavedRoutes(fills, chart, map);
            DrawRoute(fills, chart, map);
            foreach (var position in chart.DrPositions)
                if (chart.Shown(position)) DrawDr(fills, chart, map, position, chart.IsSelected(position.Id));
            DrawLocations(fills, chart, map);
            // Recorded tracks and navigator fixes draw above islands and location silhouettes.
            DrawComparisons(fills, chart, map, ui);
            DrawNavigatorTrack(fills, chart, map);
            DrawNavigatorFixes(fills, chart, map);
            DrawTrack(fills, chart, map);
            foreach (var note in chart.Notes)
                if (chart.Shown(note)) DrawNote(fills, chart, map, note, chart.IsSelected(note.Id) || ui?.OpenNote == note.Id);
            if (ui?.AreaDraft != null && ui.AreaDraft.RangeNm > 0) DrawArea(fills, chart, map, ui.AreaDraft, true);
            if (ui?.SearchDraft != null)
            {
                DrawSearch(fills, chart, map, ui.SearchDraft, true);
                if (ui.SearchDraftSnapped)
                {
                    var centre = ChartGeometry.SearchCentre(ui.SearchDraft);
                    fills.Ring(At(chart, map, centre.Lon, centre.Lat), 6 * S, 1.5f * S, Color(Ink.Accent));
                }
            }
            if (ui?.WindDraft != null) DrawWind(fills, chart, map, ui.WindDraft, true);
            if (chart.Measure != null && chart.Layer("measure") && !(ui?.Measuring ?? false))
                DrawMeasure(fills, chart, map, chart.Measure.Lon, chart.Measure.Lat, chart.Measure.EndLon, chart.Measure.EndLat, chart.IsSelected(chart.Measure.Id));
            foreach (var line in chart.Lines)
                if (chart.Shown(line)) DrawKeptLine(fills, chart, map, line, chart.IsSelected(line.Id));
            if (ui != null && ui.Measuring)
                DrawMeasure(fills, chart, map, ui.MeasureLon, ui.MeasureLat, ui.MeasureEndLon, ui.MeasureEndLat, true);
            // Draw artwork selection borders and adjustment handles on top of all other chart items.
            if (chart.Layer("artwork"))
                foreach (var art in chart.Art)
                    if (!art.IsStroke && chart.IsSelected(art.Id))
                        DrawImageSelection(art, ArtAt(chart, map, art), (float)art.Span(chart.Zoom), fills);
            // Cursor-following ghost preview while placing artwork.
            if (ui?.Tool == "art" && ui.Pending != null && ui.HoverX.HasValue && ui.HoverY.HasValue)
            {
                var pos = new Vector2(ui.HoverX.Value, ui.HoverY.Value);
                float w = (float)(ui.Pending.Width * S);
                DrawImage(ui.Pending, pos, w, false, false, null, 0.6f, MapDepth - 0.5f);
                DrawImageSelection(ui.Pending, pos, w, fills, handles: false);
            }
            PlaceLabels();
            if (ui?.Marquee is SheetRect box)
            {
                fills.Rect(box, Color(Ink.Wash));
                fills.Frame(box, 2, Color(Ink.Line));
            }
            fills.Apply(mapMesh);

            var under = new MeshBuilder();
            var over = new List<MeshBuilder>();
            // A closed game chart is its paper, with no frame drawn round it.
            if (!strokesOnly && !(chart.Print != null && ui == null) && chart.Layer("chartBorder")) under.Frame(map, 3, Color(Ink.Line));
            if (ui != null)
                foreach (var element in SheetLayout.Build(chart, ui))
                {
                    if (!element.Overlay) { DrawElement(element, under); continue; }
                    while (over.Count <= element.Tier) over.Add(new MeshBuilder());
                    DrawElement(element, over[element.Tier]);
                }
            under.Apply(uiMesh);
            while (overlayMeshes.Count < over.Count) overlayMeshes.Add(NewMesh("overlay " + overlayMeshes.Count, OverlayFill(overlayMeshes.Count), UiLayer));
            for (int i = 0; i < overlayMeshes.Count; i++) (i < over.Count ? over[i] : new MeshBuilder()).Apply(overlayMeshes[i]);
            EndArt();
            HideUnused();
            inkTextMaterial.mainTexture = font.material.mainTexture; // the font's letters are rebuilt as new ones are needed

            // The map through a viewport the size of the map, which cuts islands and labels off at its edge; then
            // the frame, panels and menus over the whole sheet.
            camera.targetTexture = target;
            camera.cullingMask = 1 << MapLayer;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.rect = new Rect(0, 0, 1, 1);
            var whole = new SheetRect(0, 0, SheetLayout.Width, SheetLayout.Height);
            Aim(whole);
            camera.cullingMask = 0;
            camera.Render(); // clears the whole sheet: clear, or what an export asks for, so what lies behind shows
            camera.cullingMask = 1 << MapLayer;
            camera.clearFlags = CameraClearFlags.Nothing;
            camera.rect = new Rect(map.X / SheetLayout.Width, map.Y / SheetLayout.Height, map.W / SheetLayout.Width, map.H / SheetLayout.Height);
            Aim(map);
            camera.Render();
            camera.cullingMask = 1 << UiLayer;
            camera.rect = new Rect(0, 0, 1, 1);
            Aim(whole);
            camera.Render();
            camera.targetTexture = null;
        }

        /// <summary>The pictures of the game's printed charts, by print, from the chart items themselves.</summary>
        internal static readonly Dictionary<string, Texture> Prints = new Dictionary<string, Texture>();
        private static GameObject printQuad, oceanBgQuad;
        private static Material printMaterial, oceanBgMaterial;

        private static void DrawOceanBackground(Texture tile, SheetRect map)
        {
            if (!tile)
            {
                if (oceanBgQuad) oceanBgQuad.SetActive(false);
                return;
            }
            if (!oceanBgQuad)
            {
                oceanBgQuad = new GameObject("chart ocean background") { layer = MapLayer };
                oceanBgQuad.transform.SetParent(stage.transform, false);
                var mesh = new Mesh { name = "chart ocean background" };
                mesh.vertices = new[] { new Vector3(-.5f, -.5f), new Vector3(.5f, -.5f), new Vector3(.5f, .5f), new Vector3(-.5f, .5f) };
                mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
                mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
                oceanBgQuad.AddComponent<MeshFilter>().sharedMesh = mesh;
                oceanBgMaterial = new Material(Shader.Find("Sprites/Default"));
                oceanBgQuad.AddComponent<MeshRenderer>().sharedMaterial = oceanBgMaterial;
            }
            oceanBgMaterial.mainTexture = tile;
            oceanBgMaterial.color = PaperTheme.ParchmentTintOpaque;
            oceanBgQuad.transform.localPosition = new Vector3(map.CenterX, map.CenterY, MapDepth + 0.95f);
            oceanBgQuad.transform.localScale = new Vector3(map.W, map.H, 1f);
            oceanBgQuad.SetActive(true);
        }

        /// <summary>A game chart's own print under everything else, where its lat/lon frame puts it.</summary>
        private static void DrawPrint(PrintedMap print, ChartData chart, SheetRect map)
        {
            Texture picture = null;
            if (print != null) Prints.TryGetValue(print.Id, out picture);
            if (!picture)
            {
                if (printQuad) printQuad.SetActive(false);
                return;
            }
            if (!printQuad)
            {
                printQuad = new GameObject("printed map") { layer = MapLayer };
                printQuad.transform.SetParent(stage.transform, false);
                var mesh = new Mesh { name = "printed map" };
                mesh.vertices = new[] { new Vector3(-.5f, -.5f), new Vector3(.5f, -.5f), new Vector3(.5f, .5f), new Vector3(-.5f, .5f) };
                mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
                mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
                printQuad.AddComponent<MeshFilter>().sharedMesh = mesh;
                printMaterial = new Material(Shader.Find("Sprites/Default"));
                printQuad.AddComponent<MeshRenderer>().sharedMaterial = printMaterial;
            }
            printMaterial.mainTexture = picture;
            var centre = At(chart, map, print.CenterLon, print.CenterLat);
            float size = (float)(print.Span * chart.Zoom);
            printQuad.transform.localPosition = new Vector3(centre.x, centre.y, MapDepth + 0.9f);
            printQuad.transform.localScale = new Vector3(size, size, 1);
            printQuad.SetActive(true);
        }

        private static void Aim(SheetRect area)
        {
            camera.transform.localPosition = new Vector3(area.CenterX, area.CenterY, -10f);
            camera.orthographicSize = area.H / 2f;
            camera.aspect = area.W / area.H;
        }

        // --- Interface

        private static void DrawElement(SheetElement e, MeshBuilder mesh)
        {
            bool overlay = e.Overlay;
            drawingTier = e.Tier;
            var r = e.Rect;
            switch (e.Kind)
            {
                case SheetElement.Kinds.Swatch:
                    mesh.Rect(r, e.WindSeason >= 0 ? SeasonalWind[e.WindSeason] : ArtColor(e.Text, 100));
                    break;
                case SheetElement.Kinds.Preview:
                    float pictureWidth = Mathf.Min(r.W, r.H * e.Preview.Width / e.Preview.Height);
                    DrawImage(new ChartArt { Asset = e.Preview }, new Vector2(r.CenterX, r.CenterY), pictureWidth, true, false, mesh, e.Ink == Ink.Muted ? 0.55f : 1f, e.Overlay ? OverlayPicture(e.Tier) : (float?)null);
                    break;
                case SheetElement.Kinds.Fill:
                    mesh.Rect(r, Color(e.Ink));
                    break;
                case SheetElement.Kinds.Frame:
                    mesh.Frame(r, 2, Color(e.Ink));
                    break;
                case SheetElement.Kinds.Boat:
                    DrawBoat(mesh, BoatCatalog.Find(e.Text), r, false, 2.2f, true);
                    break;
                case SheetElement.Kinds.Text:
                    // Panel text never runs past its column onto the chart or the next column: a label too long for
                    // the game's font is set a little smaller so it still reads in full.
                    float textSize = FitSize(e.Text, r.W, e.Size);
                    string fitted = FitLines(e.Text, r.W, textSize);
                    if (e.Center) Text(fitted, r.CenterX, r.CenterY, textSize, e.Ink, TextAnchor.MiddleCenter, overlay);
                    else if (e.Right) Text(fitted, r.Right, r.CenterY, textSize, e.Ink, TextAnchor.MiddleRight, overlay);
                    else Text(fitted, r.X, r.Top, textSize, e.Ink, TextAnchor.UpperLeft, overlay);
                    break;
                case SheetElement.Kinds.Button:
                    if (e.On) mesh.Rect(r, Color(Ink.Shade));
                    if (!e.Frameless) mesh.Frame(r, 2, Color(e.Action == null ? Ink.Disabled : Ink.Line));
                    if (e.Action == "opacity" || e.Action == "thickness" || e.Action == "climate-day")
                    {
                        mesh.Rect(new SheetRect(r.X + 8, r.CenterY - 2, r.W - 16, 4), Color(Ink.Muted));
                        mesh.Rect(new SheetRect(r.X + 2 + (r.W - 16)*e.Fraction, r.CenterY - 12, 12, 24), Color(Ink.Accent));
                        break;
                    }
                    if (e.Sample != null)
                    {
                        float labelWidth = r.W * .58f;
                        Text(e.Text, r.X + labelWidth/2, r.CenterY, FitSize(e.Text, labelWidth - 12, e.Size), e.Ink, TextAnchor.MiddleCenter, overlay);
                        BrushSample(mesh, e.Sample, e.SampleBrush, new SheetRect(r.X + labelWidth, r.Y, r.W-labelWidth, r.H));
                        break;
                    }
                    if (e.Action != null && e.Action.StartsWith("tool:", System.StringComparison.Ordinal))
                    {
                        if (e.On) mesh.Frame(r, 3, Color(Ink.Accent));
                        if (r.W > r.H * 1.4f)
                        {
                            var iconBox = new SheetRect(r.X + 8, r.Y, r.H, r.H);
                            var ink = e.On ? Ink.Accent : Ink.Text;
                            DrawToolIcon(mesh, e.Action.Substring(5), iconBox, ink);
                            float labelX = iconBox.Right + 6;
                            float labelW = r.Right - labelX - 8;
                            string single = FitText(e.Text, labelW, e.Size);
                            if (single == e.Text)
                            {
                                Text(e.Text, labelX, r.CenterY, e.Size, ink, TextAnchor.MiddleLeft, overlay);
                            }
                            else
                            {
                                int split = e.Text.LastIndexOf(' ');
                                if (split > 0 && split < e.Text.Length - 1)
                                {
                                    string line1 = e.Text.Substring(0, split);
                                    string line2 = e.Text.Substring(split + 1);
                                    float lineSz = Mathf.Min(FitSize(line1, labelW, e.Size), FitSize(line2, labelW, e.Size));
                                    float dy = lineSz * 0.56f;
                                    Text(FitText(line1, labelW, lineSz), labelX, r.CenterY + dy, lineSz, ink, TextAnchor.MiddleLeft, overlay);
                                    Text(FitText(line2, labelW, lineSz), labelX, r.CenterY - dy, lineSz, ink, TextAnchor.MiddleLeft, overlay);
                                }
                                else
                                {
                                    float sz = FitSize(e.Text, labelW, e.Size);
                                    Text(FitText(e.Text, labelW, sz), labelX, r.CenterY, sz, ink, TextAnchor.MiddleLeft, overlay);
                                }
                            }
                        }
                        else
                        {
                            DrawToolIcon(mesh, e.Action.Substring(5), r, e.On ? Ink.Accent : Ink.Text);
                        }
                        break;
                    }
                    if (e.Action == "toggle-left" || e.Action == "toggle-right")
                    {
                        // A window with its left or right strip shaded, as desktop's panel buttons show.
                        var window = new SheetRect(r.CenterX - 17, r.CenterY - 14, 34, 28);
                        mesh.Frame(window, 3, Color(e.Ink));
                        var strip = new SheetRect(e.Action == "toggle-left" ? window.X : window.Right - 12, window.Y, 12, window.H);
                        var shade = Color(e.Ink); shade.a *= 0.45f;
                        mesh.Rect(strip, shade);
                        break;
                    }
                    var buttonInk = e.Action == null ? Ink.Disabled : e.Ink;
                    if (e.Frameless) Text(FitText(e.Text, r.W - 28, e.Size), r.X + 14, r.CenterY, e.Size, buttonInk, TextAnchor.MiddleLeft, overlay);
                    else
                    {
                        float buttonSize = FitSize(e.Text, r.W - 16, e.Size);
                        Text(FitText(e.Text, r.W - 16, buttonSize), r.CenterX, r.CenterY, buttonSize, buttonInk, TextAnchor.MiddleCenter, overlay);
                    }
                    break;
                case SheetElement.Kinds.Check:
                    var tick = new SheetRect(r.X + 4, r.CenterY - 13, 26, 26);
                    var checkInk = e.Action == null ? Ink.Disabled : e.Ink;
                    mesh.Frame(tick, 2, Color(e.Action == null ? Ink.Disabled : Ink.Line));
                    if (e.On) mesh.Rect(new SheetRect(tick.X + 5, tick.Y + 5, tick.W - 10, tick.H - 10), Color(Ink.Text));
                    float checkSize = FitSize(e.Text, r.W - 48, e.Size);
                    Text(FitText(e.Text, r.W - 48, checkSize), r.X + 44, r.CenterY, checkSize, checkInk, TextAnchor.MiddleLeft, overlay);
                    break;
                case SheetElement.Kinds.Field:
                    mesh.Rect(r, Color(e.On ? Ink.Paper : Ink.Wash));
                    mesh.Frame(r, 2, Color(e.On ? Ink.Accent : Ink.Line));
                    DrawFieldText(e, overlay, mesh);
                    break;
                case SheetElement.Kinds.ClimateRamp:
                    DrawClimateRamp(mesh, r, e.On);
                    break;
            }
        }

        private static void DrawFieldText(SheetElement e, bool overlay, MeshBuilder mesh)
        {
            var r = e.Rect;
            float pad = 10, width = r.W - 2 * pad;
            if (e.Text.Length == 0 && !e.On)
            {
                if (e.Placeholder != null) Text(FitText(e.Placeholder, width, e.Size), r.X + pad, r.CenterY, e.Size, Ink.Muted, TextAnchor.MiddleLeft, overlay);
                return;
            }
            if (!e.Multiline)
            {
                // While typing, the end of the text stays in view.
                string shown = e.Text;
                if (e.AllSelected && shown.Length > 0)
                {
                    // Selected text sits on a shaded band, as a text box shows a selection.
                    shown = FitText(shown, width, e.Size);
                    mesh.Rect(new SheetRect(r.X + pad - 3, r.CenterY - e.Size * 0.6f, TextWidth(shown, e.Size) + 6, e.Size * 1.2f), Color(Ink.Shade));
                    Text(shown, r.X + pad, r.CenterY, e.Size, e.Ink, TextAnchor.MiddleLeft, overlay);
                    return;
                }
                if (e.On)
                {
                    shown += "|";
                    while (shown.Length > 1 && TextWidth(shown, e.Size) > width) shown = shown.Substring(1);
                }
                else shown = FitText(shown, width, e.Size);
                Text(shown, r.X + pad, r.CenterY, e.Size, e.Ink, TextAnchor.MiddleLeft, overlay);
                return;
            }
            string display = e.Text;
            if (e.Action == "field:positions" && display.Length > 2000)
                display = e.On ? "..." + display.Substring(display.Length - 2000) : display.Substring(0, 2000) + "...";
            var lines = SheetLayout.Wrap(display + (e.On ? "|" : ""), width, e.Size);
            float lineHeight = e.Size * 1.25f;
            int fit = Mathf.Max(1, (int)((r.H - pad) / lineHeight));
            int first = e.On ? Mathf.Max(0, lines.Count - fit) : 0; // typing keeps the last lines in view
            for (int i = 0; i < fit && first + i < lines.Count; i++)
                Text(lines[first + i], r.X + pad, r.Top - pad / 2 - i * lineHeight, e.Size, e.Ink, TextAnchor.UpperLeft, overlay);
        }

        // --- Map

        private static void DrawGrid(MeshBuilder fills, ChartData chart, SheetRect map)
        {
            double step = SheetLayout.GridStep(chart.Zoom);
            double fine = step / 4;
            bool showFine = fine * chart.Zoom >= 40;
            chart.ToWorld(map, map.X, map.Y, out double west, out double south);
            chart.ToWorld(map, map.Right, map.Top, out double east, out double north);
            // Lines get fainter, never fewer, as they crowd together.
            float crowd = Mathf.Clamp01((float)(step * chart.Zoom) / 40f);
            var major = Color(Ink.Grid);
            major.a *= Mathf.Lerp(0.35f, 1f, crowd);
            var minor = Color(Ink.GridFine);
            int labelEvery = Mathf.Max(1, Mathf.CeilToInt(110f / (float)(step * chart.Zoom)));
            double unit = showFine ? fine : step;
            for (double lon = System.Math.Ceiling(west / unit) * unit; lon <= east; lon += unit)
            {
                bool isMajor = NearlyMultiple(lon, step);
                chart.ToSheet(map, lon, 0, out double x, out _);
                fills.Rect(new SheetRect((float)x - (isMajor ? 1.2f : 0.6f), map.Y, isMajor ? 2.4f : 1.2f, map.H), isMajor ? major : minor);
                if (isMajor && chart.Layer("labels") && !SheetLayout.HideCoordinates && NearlyMultiple(lon, step * labelEvery))
                    MapLabel(SheetLayout.FormatGridLabel(lon, false, step), (float)x + 8, map.Top - 6, SheetLayout.GridLabel, Ink.Muted, TextAnchor.UpperLeft);
            }
            for (double lat = System.Math.Ceiling(south / unit) * unit; lat <= north; lat += unit)
            {
                bool isMajor = NearlyMultiple(lat, step);
                chart.ToSheet(map, 0, lat, out _, out double y);
                fills.Rect(new SheetRect(map.X, (float)y - (isMajor ? 1.2f : 0.6f), map.W, isMajor ? 2.4f : 1.2f), isMajor ? major : minor);
                if (isMajor && chart.Layer("labels") && !SheetLayout.HideCoordinates && NearlyMultiple(lat, step * labelEvery))
                    MapLabel(SheetLayout.FormatGridLabel(lat, true, step), map.X + 10, (float)y - 4, SheetLayout.GridLabel, Ink.Muted, TextAnchor.UpperLeft);
            }
        }

        /// <summary>
        /// Desktop's measure line: dashed, with a ring at each end and the distance, bearing and passage time beside
        /// its middle. A new measurement hides the kept line while it is drawn.
        /// </summary>
        private static void DrawMeasure(MeshBuilder fills, ChartData chart, SheetRect map, double lon, double lat, double endLon, double endLat, bool selected)
        {
            chart.ToSheet(map, lon, lat, out double ax, out double ay);
            chart.ToSheet(map, endLon, endLat, out double bx, out double by);
            Vector2 a = new Vector2((float)ax, (float)ay), b = new Vector2((float)bx, (float)by);
            var ink = selected ? Color(Ink.Accent) : WindColor;
            float length = (b - a).magnitude;
            var along = length > 0 ? (b - a) / length : Vector2.zero;
            fills.BeginOutline();
            // Only the part over the map is dashed, so a long line zoomed far in stays a small mesh.
            var view = new SheetRect(map.X - 40, map.Y - 40, map.W + 80, map.H + 80);
            if (ClipToRect(a, b, view, out float from, out float to))
            {
                fills.Line(a + along * (from * length), a + along * (to * length), selected ? 9 : 7, Color(Ink.LabelHalo));
                float first = Mathf.Floor(from * length / 22) * 22;
                for (float d = first; d < to * length; d += 22)
                    fills.Line(a + along * d, a + along * Mathf.Min(length, d + 13), selected ? 4 : 3, ink);
            }
            foreach (var end in new[] { a, b })
            {
                fills.Circle(end, selected ? 10 : 8, ink);
                fills.Circle(end, selected ? 6 : 5, Color(Ink.Paper));
            }
            fills.EndOutline();
            if (length < 1) return;
            // Distance and bearing beside the line; the passage time is in the inspector, keeping the chart clear.
            var line = new ChartMeasure { Lon = lon, Lat = lat, EndLon = endLon, EndLat = endLat };
            string bearing = SheetLayout.FormatBearing(SheetLayout.MeasureBearing(line));
            string text = SheetLayout.HideDistances ? bearing : SheetLayout.FormatNm(SheetLayout.MeasureNm(line)) + " nm\n" + bearing;
            // Beside the middle of the line on its upper side, pushed out by the label's own half-width as the line
            // steepens (desktop places it so), so the line never runs through it.
            string[] rows = text.Split('\n');
            float halfWidth = 0;
            foreach (var r in rows) halfWidth = Mathf.Max(halfWidth, TextWidth(r, SheetLayout.MapLabel));
            halfWidth = halfWidth / 2 + 6;
            float halfHeight = SheetLayout.MapLabel * (rows.Length > 1 ? 1.2f : 0.65f);
            var normal = new Vector2(-along.y, along.x);
            if (normal.y < 0) normal = -normal;
            float offset = Mathf.Abs(normal.x) * halfWidth + Mathf.Abs(normal.y) * halfHeight + 8;
            var centre = (a + b) / 2 + normal * offset;
            LabelWithHalo(text, centre.x, centre.y, selected ? Ink.Accent : Ink.Text, TextAnchor.MiddleCenter, selected);
        }

        /// <summary>The Map menu's islands under everything charted, their names giving way to every other label.</summary>
        private static void DrawToolIcon(MeshBuilder mesh, string tool, SheetRect r, Ink ink)
        {
            var color = Color(ink);
            float cx = r.CenterX, cy = r.CenterY, u = Mathf.Min(r.W, r.H) * 0.34f;
            const float w = 2.6f;
            Vector2 P(float dx, float dy) => new Vector2(cx + dx * u, cy + dy * u);
            switch (tool)
            {
                case "select":
                    mesh.Line(P(-0.45f, 0.75f), P(-0.45f, -0.65f), w, color);
                    mesh.Line(P(-0.45f, 0.75f), P(0.65f, -0.15f), w, color);
                    mesh.Line(P(-0.45f, -0.65f), P(0.0f, -0.25f), w, color);
                    mesh.Line(P(0.0f, -0.25f), P(0.65f, -0.15f), w, color);
                    mesh.Line(P(0.0f, -0.25f), P(0.32f, -0.82f), w, color);
                    break;
                case "location":
                    mesh.Ring(P(0f, 0.25f), u * 0.48f, w, color);
                    mesh.Circle(P(0f, 0.25f), u * 0.16f, color, 12);
                    mesh.Line(P(-0.40f, 0.0f), P(0f, -0.82f), w, color);
                    mesh.Line(P(0.40f, 0.0f), P(0f, -0.82f), w, color);
                    break;
                case "measure":
                    mesh.Line(P(-0.75f, -0.45f), P(0.75f, 0.45f), w + 0.6f, color);
                    mesh.Line(P(-0.55f, -0.33f), P(-0.40f, -0.58f), 2f, color);
                    mesh.Line(P(0.0f, 0.0f), P(0.15f, -0.25f), 2f, color);
                    mesh.Line(P(0.55f, 0.33f), P(0.70f, 0.08f), 2f, color);
                    break;
                case "dr":
                    mesh.Circle(P(-0.62f, 0.55f), u * 0.16f, color, 10);
                    mesh.Line(P(-0.50f, 0.43f), P(-0.05f, -0.02f), w, color);
                    mesh.Ring(P(0.28f, -0.35f), u * 0.42f, w, color);
                    mesh.Circle(P(0.28f, -0.35f), u * 0.14f, color, 10);
                    break;
                case "area":
                    mesh.Ring(P(0f, 0f), u * 0.72f, w, color);
                    mesh.Circle(P(0f, 0f), u * 0.16f, color, 12);
                    break;
                case "route":
                    mesh.Line(P(-0.65f, -0.55f), P(-0.05f, 0.55f), w, color);
                    mesh.Line(P(-0.05f, 0.55f), P(0.65f, -0.20f), w, color);
                    mesh.Circle(P(-0.65f, -0.55f), u * 0.19f, color, 12);
                    mesh.Circle(P(-0.05f, 0.55f), u * 0.19f, color, 12);
                    mesh.Circle(P(0.65f, -0.20f), u * 0.19f, color, 12);
                    break;
                case "search":
                    mesh.Line(P(0f, -0.72f), P(-0.68f, 0.55f), w, color);
                    mesh.Line(P(0f, -0.72f), P(0.68f, 0.55f), w, color);
                    mesh.Line(P(-0.68f, 0.55f), P(0.0f, 0.72f), w, color);
                    mesh.Line(P(0.0f, 0.72f), P(0.68f, 0.55f), w, color);
                    mesh.Circle(P(0f, -0.72f), u * 0.15f, color, 10);
                    break;
                case "encounter":
                    mesh.Line(P(-0.72f, -0.52f), P(-0.24f, -0.32f), w, color);
                    mesh.Line(P(-0.24f, -0.32f), P(0.24f, -0.52f), w, color);
                    mesh.Line(P(0.24f, -0.52f), P(0.72f, -0.32f), w, color);
                    mesh.Line(P(0f, -0.28f), P(0f, 0.35f), w, color);
                    mesh.Line(P(0f, 0.35f), P(-0.62f, 0.65f), w, color);
                    mesh.Line(P(0f, 0.35f), P(0.62f, 0.65f), w, color);
                    break;
                case "note":
                    mesh.Frame(new SheetRect(cx - u * 0.58f, cy - u * 0.72f, u * 1.16f, u * 1.44f), w, color);
                    mesh.Line(P(-0.34f, 0.32f), P(0.34f, 0.32f), 2f, color);
                    mesh.Line(P(-0.34f, 0.0f), P(0.34f, 0.0f), 2f, color);
                    mesh.Line(P(-0.34f, -0.32f), P(0.15f, -0.32f), 2f, color);
                    break;
                case "wind":
                    mesh.Line(P(-0.75f, 0.36f), P(0.35f, 0.36f), w, color);
                    mesh.Line(P(-0.75f, 0.0f), P(0.68f, 0.0f), w, color);
                    mesh.Line(P(-0.75f, -0.36f), P(0.15f, -0.36f), w, color);
                    mesh.Line(P(0.35f, 0.36f), P(0.18f, 0.55f), 2f, color);
                    mesh.Line(P(0.68f, 0.0f), P(0.48f, -0.20f), 2f, color);
                    break;
                case "draw":
                    mesh.Line(P(-0.68f, -0.68f), P(0.42f, 0.42f), w + 0.6f, color);
                    mesh.Line(P(0.42f, 0.42f), P(0.68f, 0.68f), w, color);
                    mesh.Line(P(-0.68f, -0.68f), P(-0.32f, -0.58f), 2f, color);
                    mesh.Line(P(-0.68f, -0.68f), P(-0.58f, -0.32f), 2f, color);
                    break;
                case "art":
                    mesh.Frame(new SheetRect(cx - u * 0.72f, cy - u * 0.58f, u * 1.44f, u * 1.16f), w, color);
                    mesh.Line(P(-0.66f, -0.45f), P(-0.18f, 0.12f), 2.2f, color);
                    mesh.Line(P(-0.18f, 0.12f), P(0.12f, -0.18f), 2.2f, color);
                    mesh.Line(P(0.12f, -0.18f), P(0.44f, 0.28f), 2.2f, color);
                    mesh.Line(P(0.44f, 0.28f), P(0.68f, -0.45f), 2.2f, color);
                    break;
            }
        }

        private static void DrawClimateRamp(MeshBuilder mesh, SheetRect r, bool colourblind)
        {
            const int slices = 24;
            float sw = r.W / slices;
            for (int i = 0; i < slices; i++)
            {
                float t = (i + 0.5f) / slices;
                Color c;
                if (colourblind)
                {
                    var ink = Color(Ink.Text);
                    c = new Color(ink.r, ink.g, ink.b, 0.25f + 0.75f * t);
                }
                else
                {
                    var rgb = ChartWinds.RampRgb(t);
                    c = new Color(rgb.R, rgb.G, rgb.B, 0.95f);
                }
                mesh.Rect(new SheetRect(r.X + i * sw, r.Y, sw + 0.5f, r.H), c);
            }
            mesh.Frame(r, 1.5f, Color(Ink.Line));
        }

        private static void DrawTradeWinds(MeshBuilder fills, ChartData chart, SheetRect map, bool borderExpander, bool skipClimateArea)
        {
            float spacing = 56f * S;
            float arrowLen = 22f * S;
            double step = 30;
            foreach (double candidate in new[] { 1.0, 2.0, 5.0, 10.0, 20.0 })
                if (candidate * chart.Zoom >= spacing) { step = candidate; break; }
            chart.ToWorld(map, map.X, map.Top, out double minLon, out double maxLat);
            chart.ToWorld(map, map.Right, map.Y, out double maxLon, out double minLat);
            double firstLat = System.Math.Floor(minLat / step) * step + step / 2.0;
            double firstLon = System.Math.Floor(minLon / step) * step + step / 2.0;
            var latitudes = new List<double>();
            for (double lat = firstLat; lat <= maxLat && lat < 90; lat += step) latitudes.Add(lat);
            if (step > 2)
            {
                latitudes.RemoveAll(lat => lat >= 30 && lat <= 33);
                if (31 >= minLat - step && 31 <= maxLat + step) latitudes.Add(31);
            }
            float half = arrowLen / 2f, head = 7f * S, wing = 4f * S, width = 1.5f * S;
            fills.BeginOutline();
            for (double lon = firstLon; lon <= maxLon; lon += step)
            {
                foreach (double lat in latitudes)
                {
                    if (skipClimateArea && ChartWinds.InsideClimateBox(lat, lon)) continue;
                    var wind = ChartWinds.TradeWindAt(lat, lon, borderExpander);
                    if (!wind.HasValue) continue;
                    var dir = new Vector2((float)wind.Value.East, (float)wind.Value.North);
                    if (dir.sqrMagnitude < 1e-6f) continue;
                    dir.Normalize();
                    var perp = new Vector2(-dir.y, dir.x);
                    var centre = At(chart, map, lon, lat);
                    if (centre.x < map.X - arrowLen || centre.x > map.Right + arrowLen || centre.y < map.Y - arrowLen || centre.y > map.Top + arrowLen) continue;
                    var c = TradeWindColor(wind.Value.Zone);
                    c.a = LineOutlines ? 0.95f : c.a * 0.55f;
                    var tip = centre + dir * half;
                    var left = tip - dir * head + perp * wing;
                    var notch = tip - dir * (head * 0.75f);
                    var right = tip - dir * head - perp * wing;
                    fills.Line(centre - dir * half, tip - dir * (head * 0.6f), width, c);
                    fills.Edge(c, tip, left, notch, right);
                    fills.Quad(tip, left, notch, right, c);
                }
            }
            fills.EndOutline();
        }

        private static Color TradeWindColor(string zone)
        {
            switch (zone)
            {
                case "alankh": return Highlight;
                case "emerald": return TrackDayColor;
                case "southEasterly": return RouteColor;
                case "southWesterly": return Color(Ink.NoteBlue);
                default: return WindColor;
            }
        }

        private static void DrawClimateWinds(MeshBuilder fills, ChartData chart, SheetRect map, bool colourblind)
        {
            var settings = ChartWinds.SettingsFor(chart);
            int day = ChartWinds.ClimateWindsDay(chart);
            double strongest = ChartWinds.StrongestClimateWind(settings);
            if (strongest < 1e-6) strongest = 1.0;
            float spacing = 40f * S;
            float maxArrow = 26f * S;
            int step = 10;
            foreach (int candidate in new[] { 1, 2, 5 })
                if (candidate * chart.Zoom >= spacing) { step = candidate; break; }
            float longest = Mathf.Min(maxArrow, (float)(step * chart.Zoom * 0.8));
            int startLat = (int)System.Math.Ceiling((double)ChartWinds.MinLat / step) * step;
            int startLon = (int)System.Math.Ceiling((double)ChartWinds.MinLon / step) * step;
            for (int lat = startLat; lat <= ChartWinds.MaxLat; lat += step)
            {
                for (int lon = startLon; lon <= ChartWinds.MaxLon; lon += step)
                {
                    var wind = ChartWinds.ClimateWind(lat, lon, day, settings);
                    if (!wind.HasValue) continue;
                    double speed = System.Math.Sqrt(wind.Value.East * wind.Value.East + wind.Value.North * wind.Value.North);
                    if (speed < 1e-6) continue;
                    var centre = At(chart, map, lon, lat);
                    if (centre.x < map.X - longest || centre.x > map.Right + longest || centre.y < map.Y - longest || centre.y > map.Top + longest) continue;
                    float strength = (float)System.Math.Min(1.0, speed / strongest);
                    Color c;
                    float lineWidth;
                    if (colourblind)
                    {
                        var ink = Color(Ink.Text);
                        c = new Color(ink.r, ink.g, ink.b, 0.25f + 0.75f * strength);
                        lineWidth = (1f + 1.6f * strength) * S;
                    }
                    else
                    {
                        var rgb = ChartWinds.RampRgb(strength);
                        c = new Color(rgb.R, rgb.G, rgb.B, 0.95f);
                        lineWidth = (1.4f + 0.8f * strength) * S;
                    }
                    float length = longest * (0.35f + 0.65f * strength);
                    float half = length / 2f;
                    float head = Mathf.Min((6f + 2f * strength) * S, length * 0.7f);
                    var dir = new Vector2((float)(wind.Value.East / speed), (float)(wind.Value.North / speed));
                    var perp = new Vector2(-dir.y, dir.x);
                    var tip = centre + dir * half;
                    if (length > head) fills.Line(centre - dir * half, tip - dir * (head * 0.6f), lineWidth, c);
                    fills.Quad(tip, tip - dir * head + perp * (head * 0.6f), tip - dir * (head * 0.75f), tip - dir * head - perp * (head * 0.6f), c);
                }
            }
        }

        private static void DrawMapIslands(MeshBuilder fills, ChartData chart, SheetRect map)
        {
            var drawnBoatIslands = new HashSet<string>();
            var drawnBoatNumbers = new HashSet<int>();
            bool showMapBoats = ChartMap.Enabled && chart.Layer("mapBoats");
            foreach (var placed in ChartMap.Islands(chart))
            {
                chart.ToSheet(map, placed.Lon, placed.Lat, out double x, out double y);
                float cullReach = IslandCatalog.Size(placed.Island, chart.Layer) * (float)chart.Zoom;
                float reach = IslandCatalog.Size(placed.Island) * (float)chart.Zoom;
                if (x + cullReach < map.X || x - cullReach > map.Right || y + cullReach < map.Y || y - cullReach > map.Top) continue;
                DrawIsland(fills, chart, map, placed.Island, placed.Lon, placed.Lat);
                // Zoomed far out an island is a speck, so it gets a dot to find it by, and its name at every zoom.
                if (reach < 5 * S) fills.Circle(new Vector2((float)x, (float)y), 2.2f * S, Color(Ink.LandEdge));
                if (chart.Layer("labels") && placed.Name != null)
                    LabelWithHalo(placed.Name, (float)x, (float)y - Mathf.Max(reach / 2, 3 * S) - 3 * S, Ink.Text, TextAnchor.UpperCenter, faint: true, rank: ChartMap.NameRank(placed.Island));
                if (showMapBoats && placed.Island.Number > 0 && !ChartMap.IsLagoonIslet(placed.Island) && drawnBoatNumbers.Add(placed.Island.Number))
                {
                    drawnBoatIslands.Add(placed.Island.Id);
                    DrawBoatRow(fills, ChartMap.BoatsAtIsland(placed.Island.Number), x, y, chart.IslandHalfWidth(placed.Island), chart.Zoom);
                }
            }
            if (!showMapBoats) return;
            foreach (var pair in ChartMap.LiveBoats(chart))
            {
                var placed = pair.Key;
                if (drawnBoatIslands.Contains(placed.Island.Id) || drawnBoatNumbers.Contains(placed.Island.Number)) continue;
                chart.ToSheet(map, placed.Lon, placed.Lat, out double x, out double y);
                double halfWidth = placed.Charted != null ? chart.IslandHalfWidth(placed.Island) : 0;
                if (x + halfWidth + 200 * S < map.X || x - 200 * S > map.Right || y + 100 * S < map.Y || y - 100 * S > map.Top) continue;
                // On an island the player charted, the live boats follow the ones marked there.
                var marked = placed.Charted != null && chart.Layer("boats") ? placed.Charted.BoatIds : new string[0];
                DrawBoatRow(fills, pair.Value, x, y, halfWidth, chart.Zoom, marked);
            }
        }

        private static void DrawBoatRow(MeshBuilder fills, string[] boatIds, double x, double y, double halfWidth, double zoom, string[] marked = null)
        {
            if (boatIds == null || boatIds.Length == 0) return;
            var ids = new List<string>(marked ?? new string[0]);
            ids.AddRange(boatIds);
            foreach (var boat in BoatCatalog.Row(ids.ToArray(), x, y, halfWidth, zoom))
            {
                if (marked != null && System.Array.IndexOf(marked, boat.Key.Id) >= 0) continue;
                BoatCatalog.MarkerSize(boat.Key, out float markerWidth, out _);
                DrawBoat(fills, boat.Key, boat.Value, false, 2.1f * Mathf.Clamp(boat.Value.W / (markerWidth * BoatCatalog.SheetPerScreen), 1, 3), false);
            }
        }

        /// <summary>Desktop's kept line colours on parchment.</summary>
        public static Color LineColor(string color)
        {
            switch (color)
            {
                case "blue": return new Color32(0x2F, 0x4F, 0x8F, 0xFF);
                case "green": return new Color32(0x3F, 0x73, 0x30, 0xFF);
                case "red": return new Color32(0xA3, 0x2B, 0x20, 0xFF);
                default: return Color(Ink.Text);
            }
        }

        /// <summary>
        /// A kept line as desktop draws it: red solid, blue dashed, green dash-dot, with its ends and measurement
        /// shown while it is selected.
        /// </summary>
        private static void DrawKeptLine(MeshBuilder fills, ChartData chart, SheetRect map, ChartLine line, bool selected)
        {
            chart.ToSheet(map, line.Lon, line.Lat, out double ax, out double ay);
            chart.ToSheet(map, line.EndLon, line.EndLat, out double bx, out double by);
            Vector2 a = new Vector2((float)ax, (float)ay), b = new Vector2((float)bx, (float)by);
            var ink = LineColor(line.Color);
            float length = (b - a).magnitude, width = (selected ? 3 : 2) * S;
            fills.BeginOutline();
            var along = length > 0 ? (b - a) / length : Vector2.zero;
            var view = new SheetRect(map.X - 40, map.Y - 40, map.W + 80, map.H + 80);
            if (ClipToRect(a, b, view, out float from, out float to))
            {
                if (selected) fills.Line(a + along * (from * length), a + along * (to * length), width + 3 * S, Color(Ink.Accent));
                float[] dashes = line.Color == "blue" ? new[] { 12f, 6f } : line.Color == "green" ? new[] { 12f, 5f, 1f, 5f } : null;
                if (dashes == null) fills.Line(a + along * (from * length), a + along * (to * length), width, ink);
                else
                {
                    float period = 0;
                    foreach (float dash in dashes) period += dash * S;
                    float d = Mathf.Floor(from * length / period) * period;
                    for (int i = 0; d < to * length; i = (i + 1) % dashes.Length)
                    {
                        float step = dashes[i] * S;
                        if (i % 2 == 0) fills.Line(a + along * Mathf.Max(0, d), a + along * Mathf.Min(length, d + step), width, ink);
                        d += step;
                    }
                }
            }
            fills.EndOutline();
            if (!selected || length < 1) return;
            foreach (var end in new[] { a, b }) { fills.Circle(end, 6.5f * S, Color(Ink.Halo)); fills.Circle(end, 4.5f * S, ink); }
            string bearing = SheetLayout.FormatBearing(SheetLayout.MeasureBearing(line));
            string text = SheetLayout.HideDistances ? bearing : SheetLayout.FormatNm(SheetLayout.MeasureNm(line)) + " nm\n" + bearing;
            var normal = new Vector2(-along.y, along.x);
            if (normal.y < 0) normal = -normal;
            string[] rows = text.Split('\n');
            float halfWidth = 0;
            foreach (var r in rows) halfWidth = Mathf.Max(halfWidth, TextWidth(r, SheetLayout.MapLabel));
            halfWidth = halfWidth / 2 + 6;
            float halfHeight = SheetLayout.MapLabel * (rows.Length > 1 ? 1.2f : 0.65f);
            var centre = (a + b) / 2 + normal * (Mathf.Abs(normal.x) * halfWidth + Mathf.Abs(normal.y) * halfHeight + 8);
            LabelWithHalo(text, centre.x, centre.y, Ink.Accent, TextAnchor.MiddleCenter, true);
        }

        /// <summary>The share of a segment, from and to between 0 and 1, that lies inside a rectangle.</summary>
        private static bool ClipToRect(Vector2 a, Vector2 b, SheetRect r, out float from, out float to)
        {
            from = 0; to = 1;
            var d = b - a;
            float[] p = { -d.x, d.x, -d.y, d.y };
            float[] q = { a.x - r.X, r.Right - a.x, a.y - r.Y, r.Top - a.y };
            for (int i = 0; i < 4; i++)
            {
                if (Mathf.Approximately(p[i], 0)) { if (q[i] < 0) return false; continue; }
                float t = q[i] / p[i];
                if (p[i] < 0) from = Mathf.Max(from, t); else to = Mathf.Min(to, t);
            }
            return from <= to;
        }

        /// <summary>A boat symbol filling a rectangle in sheet pixels: sails, hull and deck, outlined in ink.</summary>
        private static void DrawBoat(MeshBuilder fills, BoatCatalog.Boat boat, SheetRect r, bool selected, float lineWidth, bool full)
        {
            if (boat == null) return;
            BoatCatalog.Shapes(boat, full, out var sails, out var hull, out var lines, out var ports);
            var stroke = selected ? Color(Ink.Accent) : BoatColor;
            float[] Place(float[] points)
            {
                var placed = new float[points.Length];
                for (int i = 0; i + 1 < points.Length; i += 2)
                {
                    placed[i] = r.X + points[i] / 100f * r.W;
                    placed[i + 1] = r.Top - points[i + 1] / 48f * r.H; // desktop's shapes run downwards
                }
                return placed;
            }
            void Shape(float[] points, Color fill)
            {
                var placed = Place(points);
                fills.Flat(placed, Triangulator.Triangulate(placed), fill);
                fills.Stroke(placed, true, lineWidth, stroke);
            }
            foreach (var sail in sails) Shape(sail, Color(Ink.Halo));
            Shape(hull, Color(selected ? Ink.Accent : Ink.Shade));
            foreach (var structure in boat.Structures) Shape(structure, Color(Ink.Shade));
            foreach (var line in lines) fills.Stroke(Place(line), false, lineWidth, stroke);
            foreach (var port in ports)
            {
                var at = Place(port);
                fills.Circle(new Vector2(at[0], at[1]), Mathf.Max(1, r.W / 105), stroke);
            }
        }

        private static bool NearlyMultiple(double value, double step)
        {
            double r = System.Math.Abs(value / step - System.Math.Round(value / step));
            return r < 1e-6;
        }

        private static void DrawLocations(MeshBuilder fills, ChartData chart, SheetRect map)
        {
            foreach (var feature in chart.Features)
            {
                var island = chart.Shown(feature) ? chart.OutlineOf(feature) : null;
                if (island != null) DrawIsland(fills, chart, map, island, feature.Lon, feature.Lat);
            }
            foreach (var feature in chart.Features)
            {
                if (!chart.Shown(feature)) continue;
                chart.ToSheet(map, feature.Lon, feature.Lat, out double x, out double y);
                bool selected = chart.IsSelected(feature.Id);
                var island = chart.OutlineOf(feature);
                float scale = (float)ChartData.IconScale(feature.Size);
                bool icon = feature.IsEncounter && island == null;
                // Once the island itself is big enough to see, it marks the place and the dot steps aside.
                bool islandShows = island != null && IslandCatalog.Size(island) * chart.Zoom >= 40;
                if (icon)
                {
                    float radius = (float)chart.IconRadius * scale;
                    DrawIcon(fills, feature.Icon, (float)x, (float)y, radius, selected);
                    KeepClear((float)x, (float)y, radius);
                }
                else if (!islandShows || selected)
                {
                    float size = (selected ? 14 : 11) * (feature.IsArea ? 0.8f : scale);
                    KeepClear((float)x, (float)y, size);
                    fills.Diamond((float)x, (float)y, size + 4, Color(selected ? Ink.Halo : Ink.LabelHalo));
                    fills.Diamond((float)x, (float)y, size, Color(selected ? Ink.Accent : Ink.Text));
                }
                // Boats sit in a row to the right of the mark or island, as on desktop, in plain ink even when the
                // place is selected (the user found the highlighted boats too loud).
                if (chart.Layer("boats"))
                    foreach (var boat in BoatCatalog.Row(feature.BoatIds, x, y, chart.IslandHalfWidth(island), chart.Zoom))
                    {
                        BoatCatalog.MarkerSize(boat.Key, out float markerWidth, out _);
                        DrawBoat(fills, boat.Key, boat.Value, false, 2.1f * Mathf.Clamp(boat.Value.W / (markerWidth * BoatCatalog.SheetPerScreen), 1, 3), false);
                    }
                // The name sits centred just under the place, as desktop prints it.
                if (feature.ShowName && chart.Layer("labels") && !string.IsNullOrEmpty(feature.Name))
                {
                    float top = (float)y - (icon ? (float)chart.IconRadius * scale * 1.6f + 4 * S : 20);
                    var rankIsland = island ?? IslandCatalog.ByName(feature.Name);
                    int rank = rankIsland != null ? ChartMap.NameRank(rankIsland) : 2;
                    LabelWithHalo(feature.Name, (float)x, top, selected ? Ink.Accent : Ink.Text, TextAnchor.UpperCenter, selected, true, rank: rank);
                }
            }
        }

        // --- Chart items, ported from desktop's render.mjs in parchment ink. Desktop sizes are screen pixels, so
        // each is scaled by S to sheet pixels.

        private static float S => (float)ChartData.SheetPerScreen;

        private static Vector2 At(ChartData chart, SheetRect map, double lon, double lat)
        {
            chart.ToSheet(map, lon, lat, out double x, out double y);
            return new Vector2((float)x, (float)y);
        }

        private static Vector2 ArtAt(ChartData chart, SheetRect map, ChartArt art)
        {
            art.SheetCenter(chart, map, out double x, out double y);
            return new Vector2((float)x, (float)y);
        }

        private static SheetRect View(SheetRect map) => new SheetRect(map.X - 40, map.Y - 40, map.W + 80, map.H + 80);

        private static Color Fade(Color color, float alpha)
        {
            color.a *= alpha;
            return color;
        }

        /// <summary>Desktop's selectionHalo: a dotted ring around a selected point.</summary>
        private static void Halo(MeshBuilder fills, SheetRect map, Vector2 at) =>
            fills.Dashed(MeshBuilder.CirclePoints(at, 12 * S), true, 2 * S, 3 * S, 2 * S, Color(Ink.Accent), View(map));

        /// <summary>An arrowhead: its tip, the back of its barbs and the notch between them, along a direction.</summary>
        private static void Head(MeshBuilder fills, Vector2 at, Vector2 direction, float scale, float tip, float back, float notch, float half, Color color)
        {
            var side = new Vector2(-direction.y, direction.x);
            Vector2 P(float u, float v) => at + direction * (u * scale) + side * (v * scale);
            fills.Edge(color, P(tip, 0), P(back, -half), P(notch, 0), P(back, half));
            fills.Tri(P(tip, 0), P(back, -half), P(notch, 0), color);
            fills.Tri(P(tip, 0), P(notch, 0), P(back, half), color);
        }

        /// <summary>A rough area: a washed circle with a dashed edge, its radius in nautical miles.</summary>
        private static void DrawArea(MeshBuilder fills, ChartData chart, SheetRect map, ChartFeature area, bool selected)
        {
            var centre = At(chart, map, area.Lon, area.Lat);
            float radius = (float)(area.RangeNm / ChartData.MilesPerDegree * chart.Zoom);
            fills.Disc(centre, radius, Color(Ink.Wash));
            fills.BeginOutline();
            fills.Dashed(MeshBuilder.CirclePoints(centre, radius), true, 6 * S, 4 * S, (selected ? 2f : 1.4f) * S, Color(selected ? Ink.Accent : Ink.Muted), View(map));
            fills.EndOutline();
        }

        /// <summary>
        /// Desktop's drawSearchWedge: the wedge where the place may be, the dashed line from where it was given, and
        /// the island and boats looked for at its centre, with its label above them.
        /// </summary>
        private static void DrawSearch(MeshBuilder fills, ChartData chart, SheetRect map, ChartSearch search, bool selected, SearchOverlap group = null)
        {
            var centre = ChartGeometry.SearchCentre(search);
            fills.BeginOutline();
            if (group != null && group.Lead == search)
            {
                Vector2 Project(GeoPoint p) => At(chart, map, p.Lon, p.Lat);
                foreach (var strip in group.Strips)
                {
                    var a = Project(strip[0]);
                    var b = Project(strip[1]);
                    var c = Project(strip[2]);
                    var d = Project(strip[3]);
                    fills.Quad(a, d, c, b, Fade(Color(Ink.Accent), 0.25f));
                    fills.Line(a, b, 1.4f * S, Color(Ink.Accent));
                    fills.Line(c, d, 1.4f * S, Color(Ink.Accent));
                }
            }
            if (chart.ShowBoundary(search, group))
            {
                var outline = new List<Vector2>();
                foreach (var point in ChartGeometry.SearchOutline(search))
                {
                    var at = At(chart, map, point.Lon, point.Lat);
                    // A search with no distance margin closes on its origin; one corner there, not many.
                    if (outline.Count == 0 || (at - outline[outline.Count - 1]).sqrMagnitude > 0.01f) outline.Add(at);
                }
                if (outline.Count > 2 && (outline[0] - outline[outline.Count - 1]).sqrMagnitude <= 0.01f) outline.RemoveAt(outline.Count - 1);
                if (outline.Count >= 3)
                {
                    var flat = new float[outline.Count * 2];
                    for (int i = 0; i < outline.Count; i++) { flat[2 * i] = outline[i].x; flat[2 * i + 1] = outline[i].y; }
                    if (group == null) fills.Flat(flat, Triangulator.Triangulate(flat), Color(Ink.Wash));
                    fills.Round(outline, true, (selected ? 2f : 1.4f) * S, Color(selected ? Ink.Accent : Ink.Muted));
                }
            }
            var origin = At(chart, map, search.Lon, search.Lat);
            if (chart.Layer("searchLines"))
            {
                var end = chart.SearchLineEnd(search, group);
                fills.Dashed(new[] { origin, At(chart, map, end.Lon, end.Lat) }, false, 4 * S, 6 * S, 1 * S, Color(Ink.Muted), View(map));
                fills.Circle(origin, (float)chart.DotRadius, Color(Ink.Text));
                if (selected) Halo(fills, map, origin);
            }
            fills.EndOutline();
            var middle = At(chart, map, centre.Lon, centre.Lat);
            bool lead = group == null || group.Lead == search;
            var icon = group?.Centre ?? centre;
            float islandHalf = 0;
            if (lead)
            {
                var source = group?.Members.Find(s => chart.SearchIsland(s, out _) != null) ?? search;
                var island = chart.SearchIsland(source, out double scale, out double half);
                islandHalf = (float)half;
                if (island != null) DrawIsland(fills, chart, map, island, icon.Lon, icon.Lat, (float)scale, 0.62f);
            }
            float labelOffset = Mathf.Max(14 * S, islandHalf + 11 * S);
            // A boat belongs to its own clue, even when the island and name are shared.
            if (chart.Layer("boats"))
                foreach (var boat in BoatCatalog.Row(search.BoatIds, middle.x, middle.y, group == null ? islandHalf : 0, chart.Zoom))
                {
                    BoatCatalog.MarkerSize(boat.Key, out float markerWidth, out _);
                    DrawBoat(fills, boat.Key, boat.Value, false, 2.1f * Mathf.Clamp(boat.Value.W / (markerWidth * BoatCatalog.SheetPerScreen), 1, 3), false);
                    if (group == null) labelOffset = Mathf.Max(labelOffset, boat.Value.Top - middle.y + 8 * S);
                }
            if (!lead) return;
            middle = At(chart, map, icon.Lon, icon.Lat);
            if (chart.Layer("labels"))
            {
                string label = search.Label.Length > 0 ? search.Label
                    : ChartGeometry.FormatDirection(search.Bearing) + " · " + SheetLayout.FormatNm(search.DistanceNm) + " nm";
                LabelWithHalo(label, middle.x, middle.y + labelOffset, selected ? Ink.Accent : Ink.Text, TextAnchor.LowerCenter, selected);
            }
        }

        /// <summary>Desktop's drawWindIndicator: an arrow centred on its place, pointing where the wind blows.</summary>
        private static void DrawWind(MeshBuilder fills, ChartData chart, SheetRect map, ChartWind wind, bool selected)
        {
            chart.WindEnds(map, wind, out double ax, out double ay, out double bx, out double by);
            Vector2 a = new Vector2((float)ax, (float)ay), b = new Vector2((float)bx, (float)by);
            float size = (float)chart.WindLength / (34 * S);
            var ink = selected ? Color(Ink.Accent) : WindColor;
            var direction = (b - a).normalized;
            fills.BeginOutline();
            fills.Line(a, b - direction * (4 * S * Mathf.Max(size, 0.5f)), (selected ? 2.5f : 2f) * Mathf.Max(size, 0.6f) * S, ink);
            Head(fills, b, direction, Mathf.Max(size, 0.5f) * S, 0, -9, -6, 5, ink);
            var centre = At(chart, map, wind.Lon, wind.Lat);
            if (selected) Halo(fills, map, centre);
            fills.EndOutline();
            if (chart.Layer("labels") && wind.Label.Length > 0)
                LabelWithHalo(wind.Label, centre.x, centre.y - 12 * S, selected ? Ink.Accent : Ink.Text, TextAnchor.UpperCenter, selected);
        }

        /// <summary>A route's line with an arrow along each long enough leg and, if shown, each leg's distance.</summary>
        private static void DrawLegs(MeshBuilder fills, ChartData chart, SheetRect map, List<ChartRoutePoint> points, float width, Color ink, bool arrows)
        {
            var legs = ChartGeometry.Legs(points.ConvertAll(p => p.At));
            var line = points.ConvertAll(p => At(chart, map, p.Lon, p.Lat));
            if (line.Count > 1) fills.Round(line, false, width, ink);
            foreach (var leg in legs)
            {
                Vector2 a = line[leg.Index - 1], b = line[leg.Index];
                if (arrows && (b - a).magnitude >= 42 * S) Head(fills, (a + b) / 2, (b - a).normalized, S, 7, -4, -2, 4, ink);
                if (arrows && chart.Layer("routeDistances") && chart.Layer("labels"))
                {
                    var mid = (a + b) / 2;
                    LabelWithHalo(SheetLayout.RouteLegLabel(leg.Nm, leg.Bearing), mid.x, mid.y, Ink.Text, TextAnchor.MiddleCenter);
                }
            }
        }

        /// <summary>Saved routes sit back, fainter, until the route or one of its waypoints is selected.</summary>
        private static void DrawSavedRoutes(MeshBuilder fills, ChartData chart, SheetRect map)
        {
            foreach (var route in chart.SavedRoutes)
            {
                if (!chart.Shown(route)) continue;
                bool routeSelected = chart.IsSelected(route.Id);
                bool active = routeSelected || route.Points.Exists(p => chart.IsSelected(p.Id));
                float alpha = active ? 0.95f : 0.55f;
                fills.BeginOutline();
                DrawLegs(fills, chart, map, route.Points, (routeSelected ? 2.5f : 2f) * S, Fade(routeSelected ? Color(Ink.Accent) : RouteColor, alpha), active);
                foreach (var point in route.Points)
                {
                    var at = At(chart, map, point.Lon, point.Lat);
                    if (chart.IsSelected(point.Id)) Halo(fills, map, at);
                    fills.Circle(at, (float)chart.DotRadius, Fade(RouteColor, alpha));
                    if (point.Name.Length > 0 && chart.Layer("labels")) LabelWithHalo(point.Name, at.x, at.y - 10 * S, Ink.Text, TextAnchor.UpperCenter, chart.IsSelected(point.Id), true);
                }
                fills.EndOutline();
            }
        }

        /// <summary>The route being plotted: numbered waypoints joined by legs.</summary>
        private static void DrawRoute(MeshBuilder fills, ChartData chart, SheetRect map)
        {
            if (chart.Route.Count == 0 || !chart.Layer("routes")) return;
            var ink = RouteColor;
            fills.BeginOutline();
            DrawLegs(fills, chart, map, chart.Route, 2.5f * S, ink, true);
            float radius = (float)chart.WaypointRadius;
            for (int i = 0; i < chart.Route.Count; i++)
            {
                var point = chart.Route[i];
                var at = At(chart, map, point.Lon, point.Lat);
                bool selected = chart.IsSelected(point.Id);
                if (selected) Halo(fills, map, at);
                fills.Disc(at, radius, Color(Ink.Paper));
                fills.Ring(at, radius, 2 * S, selected ? Color(Ink.Accent) : RouteColor);
                // The waypoint number only fits once the waypoint is near full size.
                if (radius >= 4.5f * S) MapLabel((i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), at.x, at.y, 8 * S, Ink.Text, TextAnchor.MiddleCenter);
                if (point.Name.Length > 0 && chart.Layer("labels")) LabelWithHalo(point.Name, at.x, at.y - 12 * S, selected ? Ink.Accent : Ink.Text, TextAnchor.UpperCenter, selected, true);
            }
            fills.EndOutline();
        }

        /// <summary>
        /// Desktop's DR position: a dashed run from where it was reckoned from, a washed circle as wide as it may be
        /// off, and a half-ring mark with a dot.
        /// </summary>
        private static void DrawComparisons(MeshBuilder fills, ChartData chart, SheetRect map, ChartUiState ui)
        {
            if (chart.Comparisons.Count == 0) return;
            bool anyShown = false;
            foreach (var cmp in chart.Comparisons)
            {
                if (!cmp.Shown || cmp.Points.Count == 0) continue;
                anyShown = true;
                var ink = ArtColor(cmp.Color, 90);
                fills.BeginOutline();
                foreach (var seg in ChartVoyage.TrackSegments(cmp.Points))
                {
                    for (int i = 1; i < seg.Count; i++)
                    {
                        var a = At(chart, map, seg[i - 1].Lon, seg[i - 1].Lat);
                        var b = At(chart, map, seg[i].Lon, seg[i].Lat);
                        if (!SegmentVisible(map, a, b)) continue;
                        fills.Line(a, b, 2.2f * S, ink);
                    }
                }
                fills.EndOutline();
                if (ui != null && ui.CompareAlign)
                {
                    var pos = ChartVoyage.PositionAtElapsed(cmp.Points, cmp.Start, ui.CompareElapsed);
                    if (pos.HasValue)
                    {
                        var pt = At(chart, map, pos.Value.Lon, pos.Value.Lat);
                        if (map.Contains(pt.x, pt.y))
                        {
                            fills.Circle(pt, 7f * S, Color(Ink.Halo));
                            fills.Circle(pt, 5f * S, ink);
                            if (chart.Layer("labels"))
                                LabelWithHalo(cmp.Name, pt.x + 10 * S, pt.y, Ink.Text, TextAnchor.MiddleLeft, name: true);
                        }
                    }
                }
            }
            if (anyShown && ui != null && ui.CompareAlign && chart.OwnVoyageStart(out var ownPts, out double ownStart))
            {
                var pos = ChartVoyage.PositionAtElapsed(ownPts, ownStart, ui.CompareElapsed);
                if (pos.HasValue)
                {
                    var pt = At(chart, map, pos.Value.Lon, pos.Value.Lat);
                    if (map.Contains(pt.x, pt.y))
                    {
                        fills.Circle(pt, 8f * S, Color(Ink.Halo));
                        fills.Circle(pt, 5.5f * S, TrackDayColor);
                    }
                }
            }
        }

        private static bool SegmentVisible(SheetRect map, Vector2 a, Vector2 b)
        {
            float pad = 20f;
            float minX = Mathf.Min(a.x, b.x), maxX = Mathf.Max(a.x, b.x);
            float minY = Mathf.Min(a.y, b.y), maxY = Mathf.Max(a.y, b.y);
            return maxX >= map.X - pad && minX <= map.Right + pad && maxY >= map.Y - pad && minY <= map.Top + pad;
        }

        private static bool IsNightTime(string time)
        {
            if (string.IsNullOrEmpty(time)) return false;
            int colon = time.IndexOf(':');
            if (colon <= 0) return false;
            if (!int.TryParse(time.Substring(0, colon), out int hour)) return false;
            return hour < 6 || hour >= 18;
        }

        private static void DrawTrackWindArrow(MeshBuilder fills, Vector2 center, double windDeg, Color ink)
        {
            double rad = windDeg * System.Math.PI / 180.0;
            var dir = new Vector2((float)System.Math.Sin(rad), (float)System.Math.Cos(rad));
            var perp = new Vector2(-dir.y, dir.x);
            float length = 26f * S;
            float head = 10f * S;
            var start = center - dir * (length * 0.5f);
            var end = center + dir * (length * 0.5f);
            var shaftEnd = end - dir * (4f * S);
            var leftWing = end - dir * head + perp * (head * 0.55f);
            var rightWing = end - dir * head - perp * (head * 0.55f);
            var notch = end - dir * (head * 0.65f);

            fills.Line(start, shaftEnd, 2.2f * S, ink);
            fills.Edge(ink, end, leftWing, notch, rightWing);
            fills.Quad(end, leftWing, notch, rightWing, ink);
        }

        private static bool WindInk(ChartData chart, double? hours, int year, out Color ink)
        {
            ink = TrackWindColor;
            int season = ChartData.WindSeason(hours, year, out float blend);
            if (season < 0) return true;
            if (!chart.Layer("wind" + ChartData.Seasons[season])) return false;
            int neighbour = (season + (blend < 0 ? 3 : 1)) % 4;
            ink = Fade(UnityEngine.Color.Lerp(SeasonalWind[season], SeasonalWind[neighbour], Mathf.Abs(blend)), 0.95f);
            return true;
        }

        private static void DrawTrack(MeshBuilder fills, ChartData chart, SheetRect map)
        {
            if (!chart.Layer("track") || chart.Track.Count == 0) return;
            var visible = chart.Track.FindAll(p => chart.TrackPointVisible(p));
            if (visible.Count == 0) return;

            var lineInk = Fade(TrackDayColor, 0.95f);
            var nightInk = TrackNightColor;
            int year = ChartWinds.SettingsFor(chart).YearLength;

            var segments = ChartVoyage.TrackSegments(visible);
            fills.BeginOutline();
            if (chart.Layer("trackLines"))
            {
                foreach (var seg in segments)
                {
                    if (seg.Count < 2) continue;
                    var pts = new Vector2[seg.Count];
                    for (int i = 0; i < seg.Count; i++) pts[i] = At(chart, map, seg[i].Lon, seg[i].Lat);
                    fills.Dashed(pts, false, 1.8f * S, 4f * S, 5f * S, lineInk, View(map));
                }
            }

            Vector2? lastWind = null;
            float windSpacing = 70f * S;
            for (int i = 0; i < visible.Count; i++)
            {
                var tp = visible[i];
                var pt = At(chart, map, tp.Lon, tp.Lat);
                if (!map.Contains(pt.x, pt.y)) continue;
                bool selected = chart.IsSelected(tp.Id);

                if (chart.Layer("trackWinds") && tp.WindDeg.HasValue && (!lastWind.HasValue || Vector2.Distance(lastWind.Value, pt) >= windSpacing))
                {
                    if (WindInk(chart, tp.T, year, out var windInk))
                    {
                        lastWind = pt;
                        DrawTrackWindArrow(fills, pt, tp.WindDeg.Value, windInk);
                    }
                }

                if (chart.Layer("labels") && !string.IsNullOrEmpty(tp.Name))
                    LabelWithHalo(tp.Name, pt.x, pt.y + 12 * S, Ink.Text, TextAnchor.LowerCenter, selected);
                if (tp.JoinPrevious)
                    fills.Ring(pt, 5.5f * S, 1.4f * S, lineInk);

                // Match desktop Chartroom: filled circle for day positions, hollow circle for night positions.
                float radius = 3.4f * S;
                if (IsNightTime(tp.Time))
                    fills.Ring(pt, radius - 0.3f * S, 1.6f * S, nightInk);
                else
                    fills.Circle(pt, radius, lineInk);

                if (selected)
                    fills.Ring(pt, radius + 3.2f * S, 2.0f * S, Color(Ink.Accent));
            }

            // Latest position chevron pointing along heading, matching desktop drawLastPosition.
            var lastSeg = segments[segments.Count - 1];
            var latest = lastSeg[lastSeg.Count - 1];
            var lastPt = At(chart, map, latest.Lon, latest.Lat);
            if (map.Contains(lastPt.x, lastPt.y))
            {
                Vector2 dir = Vector2.up;
                if (lastSeg.Count >= 2)
                {
                    var prevPt = At(chart, map, lastSeg[lastSeg.Count - 2].Lon, lastSeg[lastSeg.Count - 2].Lat);
                    var delta = lastPt - prevPt;
                    if (delta.sqrMagnitude > 0.01f) dir = delta.normalized;
                }
                var right = new Vector2(dir.y, -dir.x);
                var tip = lastPt + dir * (9f * S);
                var left = lastPt - dir * (7f * S) - right * (6f * S);
                var rgt = lastPt - dir * (7f * S) + right * (6f * S);
                var notch = lastPt - dir * (4f * S);
                fills.Edge(lineInk, tip, left, notch, rgt);
                fills.Quad(tip, left, notch, rgt, lineInk);
            }
            fills.EndOutline();
        }

        // The navigator's dead reckoning in their fixes' color, dashed because it is only where they think the boat sailed.
        private static void DrawNavigatorTrack(MeshBuilder fills, ChartData chart, SheetRect map)
        {
            if (!chart.Layer("track") || !chart.Layer("navigatorTrack")) return;
            var ink = Fade(NavigatorFixColor, 0.95f);
            fills.BeginOutline();
            // A selected leg shows as a kept line does, on a stripe of the highlight color.
            foreach (var leg in chart.NavigatorTrack)
                if (chart.IsSelected(leg.Id))
                    fills.Line(At(chart, map, leg.FromLon, leg.FromLat), At(chart, map, leg.Lon, leg.Lat), 5 * S, Color(Ink.Accent));
            var run = new List<Vector2>();
            ChartNavigatorLeg end = null;
            void Draw() { if (run.Count > 1) fills.Dashed(run, false, 10 * S, 5 * S, 2f * S, ink, View(map)); }
            foreach (var leg in chart.NavigatorTrack)
            {
                // A leg that doesn't start where the last one ended begins again from a new fix or port.
                if (end == null || leg.FromLat != end.Lat || leg.FromLon != end.Lon)
                {
                    Draw();
                    run.Clear();
                    run.Add(At(chart, map, leg.FromLon, leg.FromLat));
                }
                run.Add(At(chart, map, leg.Lon, leg.Lat));
                end = leg;
            }
            Draw();
            fills.EndOutline();
            if (!chart.Layer("labels")) return;
            foreach (var leg in chart.NavigatorTrack)
            {
                if (leg.Name.Length == 0) continue;
                var middle = (At(chart, map, leg.FromLon, leg.FromLat) + At(chart, map, leg.Lon, leg.Lat)) / 2;
                bool selected = chart.IsSelected(leg.Id);
                LabelWithHalo(leg.Name, middle.x, middle.y - 8 * S, selected ? Ink.Accent : Ink.Text, TextAnchor.UpperCenter, selected);
            }
        }

        private static void DrawNavigatorFixes(MeshBuilder fills, ChartData chart, SheetRect map)
        {
            if (!chart.Layer("track") || !chart.Layer("navigatorFixes") || chart.NavigatorFixes.Count == 0) return;
            if (chart.FixOverlap(out var low, out var high))
            {
                var a = At(chart, map, low.Lon, low.Lat);
                var b = At(chart, map, high.Lon, high.Lat);
                var box = new SheetRect(a.x, a.y, b.x - a.x, b.y - a.y);
                fills.Rect(box, Fade(Color(Ink.Accent), 0.28f));
                fills.Frame(box, S * 2, Color(Ink.Accent));
            }
            var baseInk = Fade(NavigatorFixColor, 0.95f);
            foreach (var fix in chart.NavigatorFixes)
            {
                if (!chart.Shown(fix)) continue;
                bool selected = chart.IsSelected(fix.Id);
                var ink = selected ? Color(Ink.Accent) : baseInk;
                var focus = ChartVoyage.FixFocus(chart, fix, out bool anchored);
                var pt = At(chart, map, focus.Lon, focus.Lat);
                float half = (float)System.Math.Max(6 * S, ChartVoyage.FixLineHalfDeg * chart.Zoom);
                double spread = fix.Error + ChartVoyage.FixRoundingDeg;
                var nw = At(chart, map, focus.Lon - spread, focus.Lat + spread);
                var se = At(chart, map, focus.Lon + spread, focus.Lat - spread);
                fills.BeginOutline();

                if (fix.HasLat && fix.HasLon)
                {
                    if (selected)
                    {
                        var box = new SheetRect(Mathf.Min(nw.x, se.x), Mathf.Min(nw.y, se.y), Mathf.Abs(se.x - nw.x), Mathf.Abs(nw.y - se.y));
                        fills.Rect(box, Fade(ink, 0.16f));
                        fills.Frame(box, 1.6f * S, Fade(ink, 0.65f));
                    }
                    fills.Edge(ink, new Vector2(pt.x, pt.y - 7 * S), new Vector2(pt.x - 7 * S, pt.y), new Vector2(pt.x, pt.y + 7 * S), new Vector2(pt.x + 7 * S, pt.y));
                    fills.Diamond(pt.x, pt.y, 7f * S, Color(Ink.Halo));
                    fills.Diamond(pt.x, pt.y, 5f * S, ink);
                }
                else if (fix.HasLat)
                {
                    float x0 = anchored ? pt.x - half : map.X;
                    float x1 = anchored ? pt.x + half : map.Right;
                    if (selected)
                    {
                        var box = new SheetRect(x0, Mathf.Min(nw.y, se.y), x1 - x0, Mathf.Abs(nw.y - se.y));
                        fills.Rect(box, Fade(ink, 0.16f));
                        fills.Frame(box, 1.4f * S, Fade(ink, 0.6f));
                    }
                    if (anchored) fills.Line(new Vector2(x0, pt.y), new Vector2(x1, pt.y), 2.2f * S, ink);
                    else fills.Dashed(new[] { new Vector2(x0, pt.y), new Vector2(x1, pt.y) }, false, 2.0f * S, 6f * S, 4f * S, ink, View(map));
                }
                else if (fix.HasLon)
                {
                    float y0 = anchored ? pt.y - half : map.Y;
                    float y1 = anchored ? pt.y + half : map.Top;
                    if (selected)
                    {
                        var box = new SheetRect(Mathf.Min(nw.x, se.x), y0, Mathf.Abs(se.x - nw.x), y1 - y0);
                        fills.Rect(box, Fade(ink, 0.16f));
                        fills.Frame(box, 1.4f * S, Fade(ink, 0.6f));
                    }
                    if (anchored) fills.Line(new Vector2(pt.x, y0), new Vector2(pt.x, y1), 2.2f * S, ink);
                    else fills.Dashed(new[] { new Vector2(pt.x, y0), new Vector2(pt.x, y1) }, false, 2.0f * S, 6f * S, 4f * S, ink, View(map));
                }

                if (fix.WindFrom.HasValue && chart.Layer("trackWinds") && map.Contains(pt.x, pt.y) &&
                    WindInk(chart, fix.T, ChartWinds.SettingsFor(chart).YearLength, out var wind))
                    DrawTrackWindArrow(fills, pt, fix.WindFrom.Value, wind);
                fills.EndOutline();

                if (fix.ShowLabel && chart.Layer("labels") && map.Contains(pt.x, pt.y))
                {
                    string lbl = fix.Session.Length > 0 ? fix.Session : (fix.Day.Length > 0 ? "D-" + fix.Day + (fix.Time.Length > 0 ? " " + fix.Time : "") : fix.Tool);
                    LabelWithHalo(lbl, pt.x + 8 * S, pt.y + 6 * S, selected ? Ink.Accent : Ink.Text, TextAnchor.LowerLeft, selected);
                }
            }
        }

        private static void DrawDr(MeshBuilder fills, ChartData chart, SheetRect map, ChartDr position, bool selected)
        {
            var at = At(chart, map, position.Lon, position.Lat);
            var ink = selected ? Color(Ink.Accent) : WindColor;
            fills.BeginOutline();
            fills.Dashed(new[] { At(chart, map, position.FromLon, position.FromLat), at }, false, 6 * S, 4 * S, 1.5f * S, ink, View(map));
            float radius = (float)(position.SigmaNm / ChartData.MilesPerDegree * chart.Zoom);
            if (radius >= 3 * S)
            {
                fills.Disc(at, radius, Color(Ink.Wash));
                fills.Dashed(MeshBuilder.CirclePoints(at, radius), true, 3 * S, 4 * S, 1 * S, Color(Ink.Muted), View(map));
            }
            var arc = new List<Vector2>();
            for (int i = 0; i <= 12; i++) arc.Add(at + new Vector2(Mathf.Cos(i * Mathf.PI / 12), Mathf.Sin(i * Mathf.PI / 12)) * (6 * S));
            fills.Round(arc, false, (selected ? 2.4f : 1.8f) * S, ink);
            fills.Circle(at, 1.8f * S, ink);
            if (selected) Halo(fills, map, at);
            fills.EndOutline();
            if (chart.Layer("labels") && (selected || position.Label.Length > 0))
            {
                string when = ChartGeometry.FormatGameTime(position.T);
                LabelWithHalo(position.Label.Length > 0 ? position.Label : when.Length > 0 ? "DR · " + when : "DR", at.x, at.y - 10 * S, selected ? Ink.Accent : Ink.Text, TextAnchor.UpperCenter, selected);
            }
        }

        /// <summary>Desktop's note: a sheet of paper with a turned corner and three lines of writing.</summary>
        private static void DrawNote(MeshBuilder fills, ChartData chart, SheetRect map, ChartNote note, bool selected)
        {
            var at = At(chart, map, note.Lon, note.Lat);
            float half = Mathf.Clamp((float)chart.MarkRadius / S * 1.8f, 9, 14) * S * (float)ChartData.IconScale(note.Size);
            Vector2 P(float u, float v) => at + new Vector2(u * half, -v * half); // desktop's y runs down
            var sheet = new List<Vector2> { P(-0.75f, -1), P(0.4f, -1), P(0.75f, -0.65f), P(0.75f, 1), P(-0.75f, 1) };
            KeepClear(at.x, at.y, half);
            var flat = new float[sheet.Count * 2];
            for (int i = 0; i < sheet.Count; i++) { flat[2 * i] = sheet[i].x; flat[2 * i + 1] = sheet[i].y; }
            // A coloured note is a sheet of that colour, which stays when it is selected.
            fills.Flat(flat, Triangulator.Triangulate(flat), Color(SheetLayout.NoteInk(note.Color)));
            fills.Round(sheet, true, (selected ? 2.2f : 1.4f) * S, Color(selected ? Ink.Accent : Ink.Text));
            foreach (float row in new[] { -0.35f, 0.05f, 0.45f })
                fills.Line(P(-0.45f, row), P(0.45f, row), 1 * S, Color(Ink.Text));
        }

        /// <summary>
        /// Desktop's encounter icon: each glyph stroked broad in paper (the highlight when selected), then in ink;
        /// a combined encounter shows its two glyphs offset diagonally.
        /// </summary>
        private static void DrawIcon(MeshBuilder fills, string id, float x, float y, float radius, bool selected)
        {
            var parts = ChartIcons.Parts(id);
            float offset = parts.Length > 1 ? radius * 0.55f : 0, scale = radius / 10;
            for (int index = 0; index < parts.Length; index++)
            {
                float cx = x + (index > 0 ? offset : -offset), cy = y - (index > 0 ? offset : -offset);
                var glyph = ChartIcons.Glyph(parts[index]);
                // Only a selected icon gets a backing; unselected ones are plain ink, as nothing should look picked out.
                foreach (bool halo in selected ? new[] { true, false } : new[] { false })
                {
                    var colour = halo ? Color(Ink.Accent) : EncounterColor;
                    float width = (halo ? (selected ? 5 : 4) : 1.5f) * scale;
                    foreach (var piece in glyph)
                    {
                        var points = new List<Vector2>(piece.Points.Length / 2);
                        var flat = new float[piece.Points.Length];
                        for (int i = 0; i + 1 < piece.Points.Length; i += 2)
                        {
                            flat[i] = cx + piece.Points[i] * scale;
                            flat[i + 1] = cy - piece.Points[i + 1] * scale;
                            points.Add(new Vector2(flat[i], flat[i + 1]));
                        }
                        if (piece.Fill && points.Count >= 3) fills.Flat(flat, Triangulator.Triangulate(flat), !halo && piece.Paper ? Color(Ink.Paper) : colour);
                        if (piece.Stroke) fills.Round(points, piece.Closed, width, colour);
                    }
                }
            }
        }

        /// <summary>An island's outline placed at a point; a search's island is drawn larger and fainter, as desktop's preview.</summary>
        private static void DrawIsland(MeshBuilder fills, ChartData chart, SheetRect map, IslandCatalog.Island island, double lon, double lat, float scale = 1, float alpha = 1)
        {
            foreach (var shape in island.Shapes)
            {
                if (shape.LayerKey != null && !chart.Layer(shape.LayerKey)) continue;
                var ink = Fade(Color(shape.Kind == 1 ? Ink.Town : shape.Kind == 2 ? Ink.Rock : shape.Kind == 3 ? Ink.Ice : Ink.Land), alpha);
                var edge = Fade(Color(shape.Kind == 3 ? Ink.IceEdge : Ink.LandEdge), alpha);
                for (int r = 0; r < shape.Rings.Length; r++)
                {
                    var ring = shape.Rings[r];
                    // Chartroom fills even-odd: a ring inside another of the same shape is a hole. Ink cannot erase, so
                    // a hole is painted paper-coloured over the land around it.
                    bool hole = false;
                    for (int o = 0; o < shape.Rings.Length && !hole; o++)
                        if (o != r && ring.Length >= 2 && Triangulator.Contains(shape.Rings[o], ring[0], ring[1])) hole = true;
                    fills.Polygon(ring, IslandTriangles(ring), chart, map, lon, lat, hole ? Fade(Color(Ink.Halo), alpha) : ink, scale);
                    fills.Outline(ring, chart, map, lon, lat, 2.2f, edge, scale);
                }
            }
        }

        private static readonly Dictionary<float[], int[]> triangles = new Dictionary<float[], int[]>();

        private static int[] IslandTriangles(float[] ring)
        {
            if (!triangles.TryGetValue(ring, out var result)) triangles[ring] = result = Triangulator.Triangulate(ring);
            return result;
        }

        private sealed class PendingLabel
        {
            public string Text;
            public float X, Y;
            public Ink Ink;
            public TextAnchor Anchor;
        }

        private static readonly List<PendingLabel> pendingLabels = new List<PendingLabel>();
        private static readonly List<SheetLayout.Label> labelBoxes = new List<SheetLayout.Label>();

        /// <summary>
        /// Queues a map label. Every label on the chart gives way to the others by one rule (desktop's, for place
        /// names): selected labels first, then names, then the rest in drawing order, each drawn only if it does not
        /// cover one already kept. So zooming out thins the text instead of piling it up.
        /// </summary>
        private static void LabelWithHalo(string text, float x, float y, Ink ink, TextAnchor anchor, bool selected = false, bool name = false, bool faint = false, int rank = 2)
        {
            if (string.IsNullOrEmpty(text)) return;
            string[] lines = text.Split('\n');
            float width = 0;
            foreach (string line in lines) width = Mathf.Max(width, TextWidth(line, SheetLayout.MapLabel));
            float height = SheetLayout.MapLabel * 1.2f * lines.Length;
            float left = anchor == TextAnchor.UpperLeft || anchor == TextAnchor.MiddleLeft || anchor == TextAnchor.LowerLeft ? x : x - width / 2;
            float bottom = anchor == TextAnchor.LowerCenter || anchor == TextAnchor.LowerLeft ? y
                : anchor == TextAnchor.MiddleCenter || anchor == TextAnchor.MiddleLeft ? y - height / 2 : y - height;
            labelBoxes.Add(new SheetLayout.Label
            {
                Id = pendingLabels.Count.ToString(System.Globalization.CultureInfo.InvariantCulture), Text = text,
                Selected = selected, Name = name, Faint = faint, Rank = rank, Box = new SheetRect(left, bottom, width, height)
            });
            pendingLabels.Add(new PendingLabel { Text = text, X = x, Y = y, Ink = ink, Anchor = anchor });
        }

        /// <summary>A mark's place, which other items' labels give way to rather than covering it.</summary>
        private static void KeepClear(float x, float y, float radius)
        {
            float r = radius * 0.8f;
            labelBoxes.Add(new SheetLayout.Label { Id = "mark " + labelBoxes.Count, Mark = true, Box = new SheetRect(x - r, y - r, 2 * r, 2 * r) });
        }

        /// <summary>Draws the queued labels that are not covered by more important ones or by a mark.</summary>
        private static void PlaceLabels()
        {
            var shown = SheetLayout.VisibleLabels(labelBoxes);
            for (int i = 0; i < pendingLabels.Count; i++)
                if (shown.Contains(i.ToString(System.Globalization.CultureInfo.InvariantCulture))) DrawLabel(pendingLabels[i]);
            pendingLabels.Clear();
            labelBoxes.Clear();
        }

        private static void DrawLabel(PendingLabel label)
        {
            MapLabel(label.Text, label.X, label.Y, SheetLayout.MapLabel, label.Ink, label.Anchor);
        }

        private static void MapLabel(string text, float x, float y, float size, Ink ink, TextAnchor anchor) =>
            Place(mapTexts, ref mapTextsUsed, LabelDepth, MapLayer, text, x, y, size, ink, anchor);

        private static void Text(string text, float x, float y, float size, Ink ink, TextAnchor anchor, bool overlay) =>
            Place(uiTexts, ref uiTextsUsed, overlay ? OverlayText(drawingTier) : UiTextDepth, UiLayer, text, x, y, size, ink, anchor);

        private static void Place(List<TextMesh> pool, ref int used, float z, int layer, string text, float x, float y, float size, Ink ink, TextAnchor anchor)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (used == pool.Count) pool.Add(NewText(layer));
            var mesh = pool[used++];
            mesh.gameObject.SetActive(true);
            mesh.transform.localPosition = new Vector3(x, y, z);
            mesh.text = text;
            mesh.anchor = anchor;
            // fontSize 64 rasterises cleanly; characterSize scales a line to about 'size' sheet pixels.
            mesh.characterSize = size / 6.4f;
            mesh.color = Color(ink);
            bool dark = ink == Ink.Text || ink == Ink.Muted || ink == Ink.Line || ink == Ink.LandEdge || ink == Ink.Disabled;
            var renderer = mesh.GetComponent<MeshRenderer>();
            var material = dark ? inkTextMaterial : font.material;
            if (renderer.sharedMaterial != material) renderer.sharedMaterial = material;
        }

        /// <summary>How wide text is drawn at a size, in sheet pixels, measured from the font itself.</summary>
        public static float TextWidth(string text, float size)
        {
            EnsureStage();
            font.RequestCharactersInTexture(text, 64);
            float advance = 0;
            foreach (char c in text)
                if (font.GetCharacterInfo(c, out CharacterInfo info, 64)) advance += info.advance;
            return advance * size / 64f; // a TextMesh draws a font pixel at characterSize / 10, see Place
        }

        /// <summary>The size text is set at to fit a width: its own size, or down to three quarters of it.</summary>
        private static float FitSize(string text, float width, float size)
        {
            if (string.IsNullOrEmpty(text)) return size;
            float widest = 0;
            foreach (string line in text.Split('\n')) widest = Mathf.Max(widest, TextWidth(line, size));
            return widest <= width ? size : Mathf.Max(size * 0.75f, size * width / widest);
        }

        private static string FitLines(string text, float width, float size)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf('\n') < 0) return FitText(text, width, size);
            var lines = text.Split('\n');
            for (int i = 0; i < lines.Length; i++) lines[i] = FitText(lines[i], width, size);
            return string.Join("\n", lines);
        }

        /// <summary>Shortens text with an ellipsis until it fits a width.</summary>
        private static string FitText(string text, float width, float size)
        {
            if (string.IsNullOrEmpty(text) || TextWidth(text, size) <= width) return text;
            for (int n = text.Length - 1; n > 0; n--)
            {
                string cut = text.Substring(0, n).TrimEnd() + "…";
                if (TextWidth(cut, size) <= width) return cut;
            }
            return "…";
        }

        private static TextMesh NewText(int layer)
        {
            var go = new GameObject("text") { layer = layer };
            go.transform.SetParent(stage.transform, false);
            var text = go.AddComponent<TextMesh>();
            text.font = font;
            text.fontSize = 64;
            text.richText = false;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            return text;
        }

        private static void HideUnused()
        {
            for (int i = mapTextsUsed; i < mapTexts.Count; i++) mapTexts[i].gameObject.SetActive(false);
            for (int i = uiTextsUsed; i < uiTexts.Count; i++) uiTexts[i].gameObject.SetActive(false);
        }

        private static void EnsureStage()
        {
            if (stage) return;
            stage = new GameObject("Chartroom at Sea stage") { layer = MapLayer };
            Object.DontDestroyOnLoad(stage);
            stage.transform.position = StageOrigin;

            font = GameFont();
            SheetLayout.MeasureText = TextWidth; // panels wrap by the font they are drawn in
            fillMaterial = new Material(Shader.Find("Sprites/Default")) { mainTexture = BrushAtlas() };
            inkTextMaterial = new Material(fillMaterial) { mainTexture = font.material.mainTexture };
            backgroundMesh = NewMesh("map under artwork", MapDepth + 0.8f, MapLayer);
            mapMesh = NewMesh("map", MapDepth, MapLayer);
            uiMesh = NewMesh("interface", UiDepth, UiLayer);

            var cameraObject = new GameObject("camera") { layer = MapLayer };
            cameraObject.transform.SetParent(stage.transform, false);
            camera = cameraObject.AddComponent<Camera>();
            camera.enabled = false;
            camera.orthographic = true;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 50f;
            camera.backgroundColor = Clear;
            camera.allowHDR = false;
            camera.allowMSAA = false;
        }

        private static Mesh NewMesh(string name, float z, int layer)
        {
            var go = new GameObject(name) { layer = layer };
            go.transform.SetParent(stage.transform, false);
            go.transform.localPosition = new Vector3(0, 0, z);
            var mesh = new Mesh { name = name };
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = fillMaterial;
            return mesh;
        }

        /// <summary>
        /// The serif Sailwind prints its charts' and most of its labels in (IMMORTAL), so the chart reads as part of
        /// the game. Arial only if the game no longer has it.
        /// </summary>
        private static Font GameFont()
        {
            foreach (var candidate in Resources.FindObjectsOfTypeAll<Font>())
                if (candidate.name == "IMMORTAL") return candidate;
            Plugin.Log.LogWarning("Sailwind's IMMORTAL font was not found, so the chart uses Arial.");
            return Resources.GetBuiltinResource<Font>("Arial.ttf");
        }

        // The sheet starts empty. Ink is stored premultiplied by its alpha (Sprites/Default writes it that way), and
        // the parchment's material blends it as such, so translucent ink keeps the strength set below.
        private static readonly Color Clear = new Color(0f, 0f, 0f, 0f);

        public static readonly Color DefaultHighlight = new Color32(0x80, 0x1A, 0x0E, 0xFF);
        public static readonly Color DefaultInk = new Color32(12, 8, 4, 255);
        public static readonly Color DefaultGrid = new Color32(26, 32, 44, 215);
        public static readonly Color DefaultPanel = new Color32(172, 140, 124, 252);
        public static readonly Color DefaultParchment = UnityEngine.Color.white;
        // Routes, winds and encounters each have their own ink, so the black writing over them stays readable.
        // Vertex colours show lighter on the sheet than these values (see Ink.ChartPaper).
        public static readonly Color DefaultRoute = new Color32(60, 58, 55, 255);
        public static readonly Color DefaultWind = new Color32(46, 107, 102, 255);
        public static readonly Color DefaultEncounter = new Color32(96, 52, 24, 255);
        public static readonly Color DefaultBoat = new Color32(12, 8, 4, 255);
        public static readonly Color DefaultTrackDay = new Color32(0x1D, 0x45, 0x6B, 0xFF);
        public static readonly Color DefaultTrackNight = new Color32(0x3D, 0x4A, 0x8F, 0xFF);
        public static readonly Color DefaultTrackWind = new Color32(0x22, 0x6B, 0x48, 0xFF);
        public static readonly Color DefaultNavigatorFix = new Color32(0x5E, 0x43, 0x8A, 0xFF);

        /// <summary>Adjustable chart inks, from BepInEx config.</summary>
        public static Color Highlight = DefaultHighlight;
        public static Color InkColor = DefaultInk;
        public static Color GridColor = DefaultGrid;
        public static Color PanelColor = DefaultPanel;
        public static Color ParchmentColor = DefaultParchment;
        public static Color RouteColor = DefaultRoute;
        public static Color WindColor = DefaultWind;
        public static Color EncounterColor = DefaultEncounter;
        public static Color BoatColor = DefaultBoat;
        public static Color TrackDayColor = DefaultTrackDay;
        public static Color TrackNightColor = DefaultTrackNight;
        public static readonly Color[] SeasonalWind =
        {
            new Color32(31, 99, 168, 255), new Color32(0, 134, 106, 255),
            new Color32(176, 120, 0, 255), new Color32(192, 70, 26, 255)
        };
        public static Color TrackWindColor = DefaultTrackWind;
        public static Color NavigatorFixColor = DefaultNavigatorFix;

        // Dark ink, as on Sailwind's printed charts; washes are translucent so the paper's grain stays visible.
        public static Color Color(Ink ink)
        {
            switch (ink)
            {
                case Ink.Wash: return new Color(PanelColor.r * 0.52f, PanelColor.g * 0.47f, PanelColor.b * 0.31f, 34f / 255f);
                case Ink.Shade: return new Color(PanelColor.r * 0.52f, PanelColor.g * 0.47f, PanelColor.b * 0.31f, 80f / 255f);
                case Ink.Line: return new Color32(30, 24, 18, 235);
                case Ink.Grid: return GridColor;
                case Ink.GridFine: return new Color(GridColor.r, GridColor.g, GridColor.b, GridColor.a * 0.51f);
                case Ink.ToolGold: return new Color32(112, 76, 4, 255);
                case Ink.ToolPurple: return new Color32(90, 48, 115, 255);
                case Ink.ToolGrey: return new Color32(68, 69, 67, 255);
                case Ink.Dim: return new Color(0.06f, 0.05f, 0.04f, 0.45f);
                case Ink.Text: return InkColor;
                // Secondary writing stays close to the main ink so it never fades into the parchment.
                case Ink.Muted: return UnityEngine.Color.Lerp(InkColor, PanelColor, 0.14f);
                case Ink.Accent: return Highlight;
                case Ink.Land: return new Color32(118, 98, 66, 165);
                case Ink.LandEdge: return new Color(InkColor.r, InkColor.g, InkColor.b, 240f / 255f);
                case Ink.Town: return new Color32(92, 66, 38, 200);
                case Ink.Rock: return new Color32(70, 64, 56, 190);
                case Ink.Ice: return new Color32(218, 236, 248, 190);
                case Ink.IceEdge: return new Color32(105, 138, 160, 210);
                case Ink.Halo: return TintPaper(new Color32(222, 204, 166, 225));
                case Ink.Paper: return TintPaper(new Color32(226, 210, 172, 250));
                // Behind map labels: a thin, half-clear wash of parchment, enough to lift a label off a line without
                // drawing a pale outline around it.
                // Unavailable choices: the dark ink, mostly clear, so they read as greyed out.
                case Ink.Disabled: return new Color(InkColor.r, InkColor.g, InkColor.b, 150f / 255f);
                // Everything filled on the open chart (panels, bar buttons, popouts, menus, hints and the libraries):
                // the game's chart paper (its texture under its pinkish tint) under the light wash, tinted by
                // `Panel color`, that the panels had when they lay on the paper. Vertex colours reach the sheet
                // unconverted, so in the game's linear colour space they showed paler and greyer than the paper;
                // this one is converted so it matches.
                case Ink.Sheet:
                case Ink.ChartPaper:
                {
                    var wash = new Color(PanelColor.r * 0.52f, PanelColor.g * 0.47f, PanelColor.b * 0.31f);
                    var paper = TintPaper(UnityEngine.Color.Lerp(new Color32(222, 176, 161, 255), wash, 34f / 255f));
                    paper.a = 1f;
                    return QualitySettings.activeColorSpace == ColorSpace.Linear ? paper.linear : paper;
                }
                case Ink.LabelHalo: return TintPaper(new Color32(214, 196, 158, 120));
                case Ink.NoteRed: return new Color32(214, 104, 84, 252);
                case Ink.NoteBlue: return new Color32(104, 140, 214, 252);
                case Ink.NoteGreen: return new Color32(116, 178, 92, 252);
                default: return UnityEngine.Color.magenta;
            }
        }

        private static Color TintPaper(Color baseColor) =>
            new Color(baseColor.r * ParchmentColor.r, baseColor.g * ParchmentColor.g, baseColor.b * ParchmentColor.b, baseColor.a);

        /// <summary>Collects coloured triangles in draw order; later triangles paint over earlier ones.</summary>
        private sealed class MeshBuilder
        {
            private readonly List<Vector3> vertices = new List<Vector3>();
            private readonly List<Color32> colors = new List<Color32>();
            private List<int> indices = new List<int>();

            // While outlining, every solid line, circle and Edge also goes into this list a little larger in black. It
            // is put under the whole group at the end, so no piece's edge crosses its neighbour.
            private List<int> outline;
            private int outlineFrom;
            private static float EdgeWidth => 0.7f * S;
            private static readonly Color EdgeInk = new Color(0, 0, 0, 0.85f);

            public void BeginOutline()
            {
                if (!LineOutlines) return;
                outline = new List<int>();
                outlineFrom = indices.Count;
            }

            public void EndOutline()
            {
                if (outline == null) return;
                indices.InsertRange(outlineFrom, outline);
                outline = null;
            }

            /// <summary>Starts an outline piece. Washes, paper halos and faded ink get none, as black would show through them.</summary>
            private bool Under(Color color, out List<int> group)
            {
                group = outline;
                if (outline == null || color.a < 0.9f) return false;
                outline = null;
                var under = group;
                group = indices;
                indices = under;
                return true;
            }

            private void Over(List<int> group)
            {
                outline = indices;
                indices = group;
            }

            /// <summary>The outline of a solid shape drawn next, from its corners.</summary>
            public void Edge(Color color, params Vector2[] corners)
            {
                if (!Under(color, out var group)) return;
                for (int i = 0; i < corners.Length; i++)
                {
                    Line(corners[i], corners[(i + 1) % corners.Length], 2 * EdgeWidth, EdgeInk);
                    Circle(corners[i], EdgeWidth, EdgeInk, 8);
                }
                Over(group);
            }

            private List<Vector2> uv;
            public void Stamp(Vector2 centre, Vector2 dx, Vector2 dy, Color color, Rect rect)
            {
                if (uv == null) uv = new List<Vector2>();
                while (uv.Count < vertices.Count) uv.Add(Vector2.zero);
                Quad(centre-dx-dy, centre-dx+dy, centre+dx+dy, centre+dx-dy, color);
                uv.Add(new Vector2(rect.xMin,rect.yMin));
                uv.Add(new Vector2(rect.xMin,rect.yMax));
                uv.Add(new Vector2(rect.xMax,rect.yMax));
                uv.Add(new Vector2(rect.xMax,rect.yMin));
            }

            public void Rect(SheetRect r, Color color) =>
                Quad(new Vector2(r.X, r.Y), new Vector2(r.X, r.Top), new Vector2(r.Right, r.Top), new Vector2(r.Right, r.Y), color);

            public void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color color)
            {
                int i = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
                for (int k = 0; k < 4; k++) colors.Add(color);
                indices.Add(i); indices.Add(i + 1); indices.Add(i + 2);
                indices.Add(i); indices.Add(i + 2); indices.Add(i + 3);
            }

            /// <summary>A band of the given width just outside the rectangle.</summary>
            public void Frame(SheetRect r, float width, Color color)
            {
                Rect(new SheetRect(r.X - width, r.Y - width, r.W + 2 * width, width), color);
                Rect(new SheetRect(r.X - width, r.Top, r.W + 2 * width, width), color);
                Rect(new SheetRect(r.X - width, r.Y, width, r.H), color);
                Rect(new SheetRect(r.Right, r.Y, width, r.H), color);
            }

            public void Line(Vector2 from, Vector2 to, float width, Color color) => Line(from, to, width, color, EdgeWidth);

            private void Line(Vector2 from, Vector2 to, float width, Color color, float endEdge)
            {
                var along = to - from;
                if (along.sqrMagnitude < 1e-6f) return;
                if (Under(color, out var group))
                {
                    var past = along.normalized * endEdge;
                    Line(from - past, to + past, width + 2 * EdgeWidth, EdgeInk);
                    Over(group);
                }
                var side = new Vector2(-along.y, along.x).normalized * (width / 2);
                Quad(from - side, from + side, to + side, to - side, color);
            }

            // Adjacent sections share an edge. Stacking round discs at every sample darkens translucent ink.
            public void Pen(List<Vector2> points, float width, Color color)
            {
                if (points.Count < 2) return;
                float radius = width / 2;
                Vector2 Normal(Vector2 delta) => new Vector2(-delta.y, delta.x).normalized;
                var normal = Normal(points[1] - points[0]);
                var side = normal * radius;
                for (int i = 1; i < points.Count; i++)
                {
                    var next = i+1 < points.Count ? Normal(points[i+1] - points[i]) : normal;
                    var bisector = (normal + next).normalized;
                    var end = bisector * (radius / Mathf.Max(.5f, Vector2.Dot(normal, bisector)));
                    Quad(points[i-1]-side, points[i-1]+side, points[i]+end, points[i]-end, color);
                    side = end;
                    normal = next;
                }
            }

            // A half disc avoids doubling the opacity at the ends of translucent strokes.
            public void Cap(Vector2 centre, Vector2 inside, float radius, Color color)
            {
                var delta = centre - inside;
                float start = Mathf.Atan2(delta.y, delta.x) - Mathf.PI/2;
                int first = vertices.Count;
                vertices.Add(centre);
                colors.Add(color);
                for (int i = 0; i <= 10; i++)
                {
                    float angle = start + i*Mathf.PI/10;
                    vertices.Add(centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle))*radius);
                    colors.Add(color);
                    if (i > 0) { indices.Add(first); indices.Add(first+i+1); indices.Add(first+i); }
                }
            }

            public void Circle(Vector2 centre, float radius, Color color, int sides = 20)
            {
                if (Under(color, out var group))
                {
                    Circle(centre, radius + EdgeWidth, EdgeInk, sides);
                    Over(group);
                }
                int c = vertices.Count;
                vertices.Add(centre);
                colors.Add(color);
                for (int i = 0; i < sides; i++)
                {
                    float angle = i * Mathf.PI * 2 / sides;
                    vertices.Add(centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius);
                    colors.Add(color);
                }
                for (int i = 0; i < sides; i++) { indices.Add(c); indices.Add(c + 1 + (i + 1) % sides); indices.Add(c + 1 + i); }
            }

            public void Diamond(float x, float y, float size, Color color) =>
                Quad(new Vector2(x, y - size), new Vector2(x - size, y), new Vector2(x, y + size), new Vector2(x + size, y), color);

            public void Tri(Vector2 a, Vector2 b, Vector2 c, Color color)
            {
                int i = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c);
                colors.Add(color); colors.Add(color); colors.Add(color);
                indices.Add(i); indices.Add(i + 1); indices.Add(i + 2);
            }

            /// <summary>Points around a circle, closer together the bigger it is.</summary>
            public static List<Vector2> CirclePoints(Vector2 centre, float radius)
            {
                int sides = Mathf.Clamp(Mathf.CeilToInt(2 * Mathf.PI * radius / 6f), 24, 2048);
                var points = new List<Vector2>(sides);
                for (int i = 0; i < sides; i++)
                {
                    float angle = i * Mathf.PI * 2 / sides;
                    points.Add(centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius);
                }
                return points;
            }

            public void Disc(Vector2 centre, float radius, Color color)
            {
                var points = CirclePoints(centre, radius);
                int c = vertices.Count;
                vertices.Add(centre);
                colors.Add(color);
                foreach (var point in points) { vertices.Add(point); colors.Add(color); }
                for (int i = 0; i < points.Count; i++) { indices.Add(c); indices.Add(c + 1 + (i + 1) % points.Count); indices.Add(c + 1 + i); }
            }

            /// <summary>A solid circle's edge, as a paper-filled waypoint or a magnet ring.</summary>
            public void Ring(Vector2 centre, float radius, float width, Color color)
            {
                var points = CirclePoints(centre, radius);
                // Outlined by its segments alone: edging every join disc too would double a long track's mesh.
                if (Under(color, out var group))
                {
                    for (int i = 0; i < points.Count; i++) Line(points[i], points[(i + 1) % points.Count], width + 2 * EdgeWidth, EdgeInk);
                    Over(group);
                }
                var held = outline;
                outline = null;
                Round(points, true, width, color);
                outline = held;
            }

            /// <summary>Lines through points with rounded joins, so thick strokes have no notches at their corners.</summary>
            public void Round(IList<Vector2> points, bool closed, float width, Color color)
            {
                int n = points.Count, segments = closed && n > 2 ? n : n - 1;
                for (int i = 0; i < segments; i++) Line(points[i], points[(i + 1) % n], width, color);
                if (width > 2.5f) foreach (var point in points) Circle(point, width / 2, color);
            }

            /// <summary>
            /// A dashed line through points. Only dashes inside the view are made, so a line running far off the map
            /// stays small; the pattern is measured from the line's start, so it holds still as the chart pans.
            /// </summary>
            public void Dashed(IList<Vector2> points, bool closed, float dash, float gap, float width, Color color, SheetRect view)
            {
                // A short gap would close up if each dash's edge reached fully into it.
                float period = dash + gap, along = 0, endEdge = Mathf.Min(EdgeWidth, gap * 0.12f);
                int n = points.Count, segments = closed && n > 2 ? n : n - 1;
                for (int i = 0; i < segments; i++)
                {
                    Vector2 a = points[i], b = points[(i + 1) % n];
                    float length = (b - a).magnitude;
                    if (length < 1e-4f) continue;
                    var direction = (b - a) / length;
                    if (ClipToRect(a, b, view, out float from, out float to))
                    {
                        float start = along + from * length, end = along + to * length;
                        for (float d = Mathf.Floor(start / period) * period; d < end; d += period)
                        {
                            float s0 = Mathf.Max(d, start), s1 = Mathf.Min(d + dash, end);
                            if (s1 > s0) Line(a + direction * (s0 - along), a + direction * (s1 - along), width, color, endEdge);
                        }
                    }
                    along += length;
                }
            }

            public void Polygon(float[] ring, int[] triangles, ChartData chart, SheetRect map, double lon, double lat, Color color, float scale = 1)
            {
                int b = vertices.Count;
                for (int i = 0; i + 1 < ring.Length; i += 2)
                {
                    chart.ToSheet(map, lon + ring[i] * scale, lat + ring[i + 1] * scale, out double x, out double y);
                    vertices.Add(new Vector3((float)x, (float)y));
                    colors.Add(color);
                }
                foreach (int index in triangles) indices.Add(b + index);
            }

            /// <summary>A filled polygon already in sheet pixels.</summary>
            public void Flat(float[] points, int[] triangles, Color color)
            {
                int b = vertices.Count;
                for (int i = 0; i + 1 < points.Length; i += 2) { vertices.Add(new Vector3(points[i], points[i + 1])); colors.Add(color); }
                foreach (int index in triangles) indices.Add(b + index);
            }

            /// <summary>Lines through points already in sheet pixels, closed back to the first if asked.</summary>
            public void Stroke(float[] points, bool closed, float width, Color color)
            {
                int n = points.Length / 2, segments = closed && n > 2 ? n : n - 1;
                for (int i = 0; i < segments; i++)
                {
                    int j = (i + 1) % n;
                    Line(new Vector2(points[2 * i], points[2 * i + 1]), new Vector2(points[2 * j], points[2 * j + 1]), width, color);
                }
            }

            public void Outline(float[] ring, ChartData chart, SheetRect map, double lon, double lat, float width, Color color, float scale = 1)
            {
                int n = ring.Length / 2;
                if (n < 2) return;
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    chart.ToSheet(map, lon + ring[2 * i] * scale, lat + ring[2 * i + 1] * scale, out double x1, out double y1);
                    chart.ToSheet(map, lon + ring[2 * j] * scale, lat + ring[2 * j + 1] * scale, out double x2, out double y2);
                    Line(new Vector2((float)x1, (float)y1), new Vector2((float)x2, (float)y2), width, color);
                }
            }

            public void Apply(Mesh mesh)
            {
                mesh.Clear();
                mesh.indexFormat = vertices.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
                mesh.SetVertices(vertices);
                mesh.SetColors(colors);
                if (uv != null)
                {
                    while (uv.Count < vertices.Count) uv.Add(Vector2.zero);
                    mesh.SetUVs(0, uv);
                }
                mesh.SetTriangles(indices, 0);
                mesh.bounds = new Bounds(new Vector3(SheetLayout.Width / 2f, SheetLayout.Height / 2f), new Vector3(SheetLayout.Width * 4, SheetLayout.Height * 4, 10));
            }
        }
    }
}
