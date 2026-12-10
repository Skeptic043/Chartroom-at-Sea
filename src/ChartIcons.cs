using System;
using System.Collections.Generic;

namespace ChartroomAtSea
{
    /// <summary>
    /// Desktop Chartroom's encounter icons (icons.mjs): things seen at sea, the encounters Random Encounters adds.
    /// Each glyph is drawn on a 20-unit square centred on the icon, y down as on desktop's canvas; a combined
    /// encounter is its two glyphs offset diagonally.
    /// </summary>
    internal static class ChartIcons
    {
        /// <summary>Icon ids in the picker's order, with their names and the glyphs they draw.</summary>
        public static readonly string[] Ids = { "flotsam", "whales", "fog", "fishing", "storm", "fog-whales", "flotsam-whales" };

        public static string Label(string id)
        {
            switch (id)
            {
                case "flotsam": return "Flotsam";
                case "whales": return "Whales";
                case "fog": return "Dense fog";
                case "fishing": return "Fishing bonanza";
                case "storm": return "Intense storm";
                case "fog-whales": return "Dense fog and whales";
                case "flotsam-whales": return "Flotsam and whales";
                default: return null;
            }
        }

        public static bool IsIcon(string id) => id != null && Array.IndexOf(Ids, id) >= 0;

        public static string[] Parts(string id) => id == null ? new string[0] : id.Split('-');

        /// <summary>One piece of a glyph: a run of points, closed or open, filled or only stroked.</summary>
        internal sealed class Piece
        {
            public float[] Points;
            public bool Closed, Fill, Stroke = true;
            /// <summary>Drawn in the paper colour, as the fish's eye is.</summary>
            public bool Paper;
        }

        /// <summary>A small path builder that flattens desktop's canvas curves into points.</summary>
        private sealed class Path
        {
            public readonly List<Piece> Pieces = new List<Piece>();
            private List<float> current;
            private float x, y;
            // Transform: rotation then scale, as the glyph's canvas calls apply them.
            public float Rotate, Scale = 1;

            private void Add(float px, float py)
            {
                float c = (float)Math.Cos(Rotate), s = (float)Math.Sin(Rotate);
                current.Add((px * c - py * s) * Scale);
                current.Add((px * s + py * c) * Scale);
            }

            public Path Move(float px, float py) { current = new List<float>(); Add(px, py); x = px; y = py; return this; }
            public Path Line(float px, float py) { Add(px, py); x = px; y = py; return this; }

            public Path Quad(float cx, float cy, float px, float py)
            {
                for (int i = 1; i <= 6; i++)
                {
                    float t = i / 6f, u = 1 - t;
                    Add(u * u * x + 2 * u * t * cx + t * t * px, u * u * y + 2 * u * t * cy + t * t * py);
                }
                x = px; y = py;
                return this;
            }

            /// <summary>Canvas arc, clockwise in canvas terms (angles growing), joined to the current point.</summary>
            public Path Arc(float cx, float cy, float r, double from, double to)
            {
                if (to < from) to += Math.PI * 2;
                int steps = Math.Max(4, (int)((to - from) / 0.25));
                for (int i = 0; i <= steps; i++)
                {
                    double a = from + (to - from) * i / steps;
                    float px = cx + r * (float)Math.Cos(a), py = cy + r * (float)Math.Sin(a);
                    if (current == null) Move(px, py); else Add(px, py);
                    x = px; y = py;
                }
                return this;
            }

            public void End(bool closed, bool fill, bool stroke = true, bool paper = false)
            {
                if (current == null) return;
                Pieces.Add(new Piece { Points = current.ToArray(), Closed = closed, Fill = fill, Stroke = stroke, Paper = paper });
                current = null;
            }

            public void Wave(float py, float from = -6.5f, float to = 6.5f)
            {
                Move(from, py);
                for (float px = from; px < to; px += 3.25f) Quad(px + 1.625f, py - 1.4f, px + 3.25f, py);
                End(false, false);
            }
        }

        /// <summary>The pieces of one glyph, in glyph units (20 across), y down.</summary>
        public static List<Piece> Glyph(string part)
        {
            var path = new Path();
            switch (part)
            {
                case "flotsam": // A crate riding a wave.
                    path.Rotate = -0.25f;
                    path.Move(-3.6f, -5.4f).Line(3.6f, -5.4f).Line(3.6f, 1f).Line(-3.6f, 1f).End(true, false);
                    path.Move(-3.6f, -5.4f).Line(3.6f, 1f).End(false, false);
                    path.Rotate = 0;
                    path.Wave(4.6f);
                    break;
                case "whales": // A whale's tail above the water.
                    path.Move(0, 3.2f).Quad(0.4f, -1, 0, -2.4f).Quad(-2.6f, -2.6f, -5.6f, -5.4f).Quad(-4.2f, -1.8f, 0, -1.2f)
                        .Quad(4.2f, -1.8f, 5.6f, -5.4f).Quad(2.6f, -2.6f, 0, -2.4f).End(true, true);
                    path.Wave(4.6f);
                    break;
                case "fog": // Three drifting banks of fog.
                    path.Wave(-4, -5.5f, 4.25f);
                    path.Wave(0);
                    path.Wave(4, -4.25f, 5.5f);
                    break;
                case "fishing": // A fish.
                    path.Scale = 1.25f;
                    path.Move(-6, 0).Quad(-1, -5, 3.6f, 0).Quad(-1, 5, -6, 0).End(true, true, false);
                    path.Move(3.6f, 0).Line(6.6f, -3.2f).Line(6.6f, 3.2f).End(true, true, false);
                    path.Arc(-3.6f, -0.6f, 0.7f, 0, Math.PI * 2).End(true, true, false, paper: true);
                    break;
                case "storm": // A storm cloud with lightning.
                    path.Move(-5.5f, 0.6f).Arc(-3.4f, -1.4f, 2.4f, Math.PI * 0.75, Math.PI * 1.6)
                        .Arc(0.4f, -3.2f, 3.2f, Math.PI * 1.05, Math.PI * 1.95)
                        .Arc(3.6f, -0.8f, 2.4f, Math.PI * 1.45, Math.PI * 0.35).End(true, false);
                    path.Move(0.6f, 0.8f).Line(-1.4f, 4).Line(0.8f, 4).Line(-1, 7).End(false, false);
                    break;
            }
            return path.Pieces;
        }
    }
}
