using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ChartroomAtSea
{
    internal static partial class ChartRenderer
    {
        private static Mesh backgroundMesh;
        private static readonly List<Picture> pictures = new List<Picture>();
        private static readonly Dictionary<(ArtAsset, string), Sprite> sprites = new Dictionary<(ArtAsset, string), Sprite>();
        private static readonly HashSet<(ArtAsset, string)> used = new HashSet<(ArtAsset, string)>();
        private static int pictureCount;

        private static Color ArtColor(string hex, double opacity)
        {
            int rgb = Convert.ToInt32(hex.Substring(1), 16);
            return new Color((rgb >> 16)/255f, ((rgb >> 8)&255)/255f, (rgb&255)/255f, (float)(opacity/100));
        }

        private static void DrawStroke(MeshBuilder mesh, ChartData chart, SheetRect map, ChartArt art, bool selected)
        {
            var points = new List<Vector2>(art.Points.Count/2);
            for (int i = 0; i < art.Points.Count; i += 2)
                points.Add(At(chart, map, art.Lon + art.Points[i], art.Lat + art.Points[i+1]));
            float width = Mathf.Max(0.8f, (float)art.Span(chart.Zoom));
            if (selected && points.Count == 1) mesh.Circle(points[0], width/2+3, Color(Ink.Accent));
            else if (selected) mesh.Pen(points, width + 5, Color(Ink.Accent));
            var color = ArtColor(art.Color, art.Opacity);
            Paint(mesh, points, width, color, art);
        }

        private static void BrushSample(MeshBuilder mesh, ChartArt source, Brush miniature, SheetRect box)
        {
            var art = new ChartArt { Style = miniature?.Id ?? source.Style, Points = new List<double>(50), BaseZoom = 1, Width = miniature == null ? source.Width : 9 };
            var points = new List<Vector2>(25);
            float width = miniature == null ? (float)source.Width * S : 9*S;
            float pad = Mathf.Min(box.W/4, width*.7f + 3);
            for (int i = 0; i <= 24; i++)
            {
                float t = i/24f;
                float x = (box.W - 2*pad)*t, y = Mathf.Sin(t*2*Mathf.PI)*Mathf.Max(1, (box.H-width)*.23f);
                points.Add(new Vector2(box.X+pad+x, box.CenterY+y));
                art.Points.Add(x/S);
                art.Points.Add(y/S);
            }
            Paint(mesh, points, width, ArtColor(source.Color, miniature == null ? source.Opacity : 100), art);
        }

        // Sprites/Default uses white at UV (0,0) for ordinary coloured triangles.
        // Brush quads share the same draw order and sample their part of this texture.
        private static readonly Dictionary<string, Rect> tipRects = new Dictionary<string, Rect>();
        private static Texture2D BrushAtlas()
        {
            const int size = 1024;
            var atlas = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size*size];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255,255,255,(byte)(i < size*256 ? 255 : 0));
            int slot = 0;
            foreach (var brush in Brush.All)
            {
                if (brush.Tip == null) continue;
                byte[] bytes;
                using (var stream = typeof(Brush).Assembly.GetManifestResourceStream("brush/deevad-" + brush.Tip + ".png"))
                using (var reader = new System.IO.BinaryReader(stream))
                    bytes = reader.ReadBytes((int)stream.Length);
                var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                try
                {
                    if (!source.LoadImage(bytes)) throw new FormatException(brush.Tip);
                    int x = 20 + slot%3*336, y = 310 + slot/3*352;
                    int w = source.width, h = source.height;
                    var mask = source.GetPixels32();
                    for (int i = 0; i < mask.Length; i++)
                        pixels[(y+i/w)*size + x+i%w].a = (byte)(255-mask[i].r);
                    tipRects[brush.Id] = new Rect((float)x/size,(float)y/size,(float)w/size,(float)h/size);
                    slot++;
                }
                finally { Object.Destroy(source); }
            }
            atlas.SetPixels32(pixels);
            atlas.Apply(true, true);
            return atlas;
        }

        private static float PressureScale(ChartArt art, int index, float t = 0f)
        {
            if (art.Pressures == null || art.Pressures.Count == 0) return 1f;
            int a = Mathf.Clamp(index, 0, art.Pressures.Count - 1);
            int b = Mathf.Clamp(index + (t > 0f ? 1 : 0), 0, art.Pressures.Count - 1);
            float p = Mathf.Lerp((float)art.Pressures[a], (float)art.Pressures[b], t);
            return 0.25f + 0.95f * Mathf.Clamp(p, 0.05f, 1f);
        }

        private static void StampStroke(MeshBuilder mesh, List<Vector2> points, float width, Color color, ChartArt art, Brush brush)
        {
            var uv = tipRects[brush.Id];
            color.a *= brush.Opacity;
            long seed = 17;
            void Stamp(Vector2 centre, float scale)
            {
                float w = width * scale;
                float angle = brush.Rotate ? (seed = seed*16807%2147483647)/2147483647f * Mathf.PI*2 : 0;
                var dx = new Vector2(Mathf.Cos(angle), -Mathf.Sin(angle))*(w/2);
                var dy = new Vector2(-dx.y,dx.x)*(uv.height/uv.width);
                mesh.Stamp(centre, dx, dy, color, uv);
            }
            Stamp(points[0], PressureScale(art, 0));
            double spacing = Math.Max(.4, art.Width*brush.Spacing), next = spacing;
            for (int i = 1; i < points.Count; i++)
            {
                double dx = art.Points[2*i]-art.Points[2*i-2], dy = art.Points[2*i+1]-art.Points[2*i-1];
                double length = Math.Sqrt(dx*dx+dy*dy)*art.BaseZoom;
                for (; next <= length; next += Math.Max(spacing, length/128))
                {
                    float frac = (float)(next/length);
                    Stamp(Vector2.Lerp(points[i-1],points[i],frac), PressureScale(art, i - 1, frac));
                }
                next -= length;
            }
        }

        private static void Paint(MeshBuilder mesh, List<Vector2> points, float width, Color color, ChartArt art)
        {
            var brush = Brush.Find(art.Style);
            if (brush.Tip != null)
            {
                StampStroke(mesh, points, width, color, art, brush);
                return;
            }
            if (art.Style == "highlighter") color.a *= brush.Opacity;
            if (art.Style == "fine" || art.Style == "highlighter") width *= 2*brush.Radius;
            if (points.Count == 1)
            {
                float w0 = width * PressureScale(art, 0);
                var centre = points[0];
                if (art.Style == "flat" || art.Style == "calligraphy" || art.Style == "highlighter")
                {
                    var dx = (art.Style == "calligraphy" ? new Vector2(.8f,.6f) : Vector2.right)*w0/2;
                    var dy = new Vector2(-dx.y,dx.x)*.38f;
                    mesh.Quad(centre-dx-dy,centre-dx+dy,centre+dx+dy,centre+dx-dy,color);
                }
                else mesh.Circle(centre,Mathf.Max(.5f*S,w0*(art.Style == "mechanical" ? .14f : .5f)),color);
                return;
            }
            if (art.Style == "round" || art.Style == "fine")
            {
                if (art.Pressures != null && art.Pressures.Count == points.Count)
                {
                    for (int i = 1; i < points.Count; i++)
                    {
                        float r0 = width * PressureScale(art, i - 1) / 2f;
                        float r1 = width * PressureScale(art, i) / 2f;
                        var seg = points[i] - points[i - 1];
                        float len = seg.magnitude;
                        if (len > 0.001f)
                        {
                            var n = new Vector2(-seg.y, seg.x) / len;
                            mesh.Quad(points[i - 1] - n * r0, points[i - 1] + n * r0, points[i] + n * r1, points[i] - n * r1, color);
                        }
                        mesh.Circle(points[i - 1], r0, color);
                    }
                    mesh.Circle(points[points.Count - 1], width * PressureScale(art, points.Count - 1) / 2f, color);
                }
                else
                {
                    mesh.Pen(points, width, color);
                    mesh.Cap(points[0], points[1], width/2, color);
                    mesh.Cap(points[points.Count-1], points[points.Count-2], width/2, color);
                }
            }
            else if (art.Style == "highlighter")
            {
                int end = points.Count-1;
                points[0] += (points[0]-points[1]).normalized*(width/2);
                points[end] += (points[end]-points[end-1]).normalized*(width/2);
                mesh.Pen(points,width,color);
            }
            else PaintBrush(mesh, points, width, color, art, brush);
        }

        // Mirror brushes.mjs. Offsets use the original zoom and the sheet's upward Y axis.
        private static void PaintBrush(MeshBuilder mesh, List<Vector2> points, float width, Color color, ChartArt art, Brush brush)
        {
            long seed = 17;
            float Noise() => (seed = seed * 16807 % 2147483647) / 2147483647f;
            int count = brush.Strands;
            var left = new Vector2[count];
            var right = new Vector2[count];
            double distance = 0, total = 0;
            float opacity = color.a;
            string id = brush.Id;
            bool taper = id == "fountain" || id == "sketch" || id == "graphite" || id == "rake";
            if (taper)
                for (int i = 2; i < art.Points.Count; i += 2)
                {
                    double dx = art.Points[i]-art.Points[i-2], dy = art.Points[i+1]-art.Points[i-1];
                    total += Math.Sqrt(dx*dx+dy*dy)*art.BaseZoom;
                }
            for (int i = 1; i < points.Count; i++)
            {
                double dx = art.Points[i*2] - art.Points[i*2-2], dy = art.Points[i*2+1] - art.Points[i*2-1];
                double length = Math.Sqrt(dx*dx + dy*dy);
                if (length == 0) continue;
                double pixels = length * art.BaseZoom;
                var delta = points[i] - points[i-1];
                int steps = brush.Grain > 0 || brush.Jitter > 0 ? Math.Min(64, (int)Math.Ceiling(pixels/2)) : 1;
                var normal = new Vector2((float)(dy/length), (float)(-dx/length));
                float nib = id == "calligraphy" ? .88f : id == "flat" ? .24f : 0;
                var axis = (normal*(1-nib) + new Vector2(.8f,.6f)*nib)*width;
                float alignment = Mathf.Abs(.8f*normal.x+.6f*normal.y);
                float pressure = id == "fountain" ? .36f+.72f*alignment : id == "flat" ? .87f+.29f*alignment : 1;
                for (int j = distance > 0 ? 1 : 0; j <= steps; j++)
                {
                    float t = (float)j / steps;
                    float stylus = PressureScale(art, i - 1, t);
                    double at = distance+pixels*j/steps;
                    float fade = taper ? .15f+.85f*(float)Math.Min(1,Math.Min(at/art.Width,Math.Max(0,total-at)/(2*art.Width))) : 1;
                    var centre = points[i-1] + delta*t;
                    for (int k = 0; k < count; k++)
                    {
                        float offset = (k-(count-1)/2f)*brush.Pitch + (Noise()-.5f)*brush.Jitter;
                        float radius = brush.Radius*pressure*stylus*(1-brush.Grain*Noise())*fade;
                        var a = centre + axis*(offset-radius);
                        var b = centre + axis*(offset+radius);
                        if (distance > 0 || j > 0)
                        {
                            color.a = opacity*brush.Opacity*(1-brush.Grain*Noise());
                            mesh.Quad(left[k], right[k], b, a, color);
                        }
                        left[k] = a;
                        right[k] = b;
                    }
                }
                distance += pixels;
            }
        }

        private sealed class Picture
        {
            public readonly GameObject Go = new GameObject("chart artwork");
            public readonly SpriteRenderer Renderer;
            public Picture()
            {
                Go.transform.SetParent(stage.transform, false);
                Renderer = Go.AddComponent<SpriteRenderer>();
                Renderer.sharedMaterial = fillMaterial;
            }
        }

        private static void BeginArt()
        {
            if (pictures.Count > 0 && !pictures[0].Go) ReleaseArt();
            pictureCount = 0;
            used.Clear();
        }

        private static void EndArt()
        {
            while (pictures.Count > pictureCount)
            {
                var go = pictures[pictures.Count-1].Go;
                if (go) go.SetActive(false);
                Object.Destroy(go);
                pictures.RemoveAt(pictures.Count-1);
            }
            if (sprites.Count == used.Count) return;
            foreach (var key in new List<(ArtAsset, string)>(sprites.Keys))
                if (!used.Contains(key))
                {
                    var sprite = sprites[key];
                    if (sprite) { Object.Destroy(sprite.texture); Object.Destroy(sprite); }
                    sprites.Remove(key);
                }
        }

        public static void ReleaseArt()
        {
            pictureCount = 0;
            used.Clear();
            EndArt();
        }

        private static Sprite SpriteFor(ChartArt a)
        {
            var key = (a.Asset, a.Style == "ink" ? a.Color : a.Style);
            used.Add(key);
            if (sprites.TryGetValue(key, out var cached)) return cached;
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            try
            {
                if (!tex.LoadImage(Convert.FromBase64String(a.Asset.Png), a.Style == "original")) throw new FormatException();
                if (a.Style == "oil")
                {
                    // Custom Paintings' Oil look, on the picture's own pixels.
                    var pixels = tex.GetPixels32();
                    var data = new byte[pixels.Length * 4];
                    for (int i = 0; i < pixels.Length; i++) { var p = pixels[i]; data[4 * i] = p.r; data[4 * i + 1] = p.g; data[4 * i + 2] = p.b; data[4 * i + 3] = p.a; }
                    OilPaint.Apply(data, tex.width, tex.height);
                    for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(data[4 * i], data[4 * i + 1], data[4 * i + 2], data[4 * i + 3]);
                    tex.SetPixels32(pixels);
                    tex.Apply(false, true);
                }
                else if (a.Style != "original")
                {
                    var pixels = tex.GetPixels32();
                    Color32 tint = ArtColor(a.Color, 100);
                    for (int i = 0; i < pixels.Length; i++)
                    {
                        var p = pixels[i];
                        float light = (p.r*.30f + p.g*.59f + p.b*.11f)/255;
                        float f = .2f + .8f*light;
                        pixels[i] = a.Style == "ink" ? new Color32(tint.r, tint.g, tint.b, (byte)(p.a*(1-light))) :
                            new Color32((byte)(240*f), (byte)(210*f), (byte)(157*f), (byte)(p.a*.8f));
                    }
                    tex.SetPixels32(pixels);
                    tex.Apply(false, true);
                }
                return sprites[key] = Sprite.Create(tex, new Rect(0,0,tex.width,tex.height), new Vector2(.5f,.5f), 1, 0, SpriteMeshType.FullRect);
            }
            catch (Exception)
            {
                Object.Destroy(tex);
                return sprites[key] = null;
            }
        }

        private static void DrawImage(ChartArt art, Vector2 center, float width, bool preview, bool selected, MeshBuilder mesh, float alphaScale = 1f, float? depthOverride = null)
        {
            var sprite = SpriteFor(art);
            if (!sprite) return;
            if (pictures.Count == pictureCount) pictures.Add(new Picture());
            var pic = pictures[pictureCount++];
            float depth = depthOverride ?? (preview ? UiDepth - .5f : MapDepth + .7f / pictureCount);
            var rotation = Quaternion.Euler(0, 0, -(float)art.Rotation);
            pic.Go.layer = preview ? UiLayer : MapLayer;
            pic.Go.transform.localPosition = new Vector3(center.x, center.y, depth);
            pic.Go.transform.localRotation = rotation;
            pic.Go.transform.localScale = Vector3.one * (width/art.Asset.Width);
            pic.Renderer.sprite = sprite;
            pic.Renderer.color = new Color(1, 1, 1, (float)(art.Opacity/100) * alphaScale);
            if (selected && mesh != null) DrawImageSelection(art, center, width, mesh);
        }

        private static void DrawImageSelection(ChartArt art, Vector2 center, float width, MeshBuilder mesh, bool handles = true)
        {
            float height = width * art.Asset.Height / art.Asset.Width;
            var rotation = Quaternion.Euler(0, 0, -(float)art.Rotation);
            Vector2 u = rotation * Vector3.right * (width/2), v = rotation * Vector3.up * (height/2);
            var corners = new[] { center-u-v, center+u-v, center+u+v, center-u+v };
            mesh.Round(corners, true, 3, Color(Ink.Accent));
            if (handles && !art.Locked && ChartMode.Ui?.Tool == "select")
            {
                var knob = center + v + v.normalized * (float)ChartArt.Knob;
                mesh.Line(center + v, knob, 3, Color(Ink.Accent));
                mesh.Circle(knob, 10, Color(Ink.Accent));
                mesh.Circle(knob, 7, Color(Ink.Paper));
                foreach (var corner in corners)
                {
                    var box = new SheetRect(corner.x-6, corner.y-6, 12, 12);
                    mesh.Rect(box, Color(Ink.Paper));
                    mesh.Frame(box, 2, Color(Ink.Accent));
                }
            }
        }
    }
}
