using System;
using System.Collections.Generic;

namespace ChartroomAtSea
{
    /// <summary>
    /// One of the game's own printed charts: the patch of sea its picture covers. The picture is square, so its
    /// west edge, north edge and width in degrees place every point on it. Measured from each print's islands
    /// against Chartroom's island outlines, and from the printed grid on the ocean chart (see
    /// docs/research/items/maps-charts-and-editable-paper.md).
    /// </summary>
    internal sealed class PrintedMap
    {
        public readonly string Id;
        public readonly double West, North, Span;
        private readonly string[] pictures;

        private PrintedMap(string id, double west, double north, double span, params string[] pictures)
        {
            Id = id; West = west; North = north; Span = span; this.pictures = pictures;
        }

        private PrintedMap Showing(string id, params string[] others) => new PrintedMap(id, West, North, Span, others);

        /// <summary>
        /// A picture drawn on this frame: the game's own, or another mod's drawn to the same grid. Any other picture
        /// would put the chart's islands somewhere else on the paper.
        /// </summary>
        public bool Shows(string picture) => Array.IndexOf(pictures, picture) >= 0;

        public double CenterLon => West + Span / 2;
        public double CenterLat => North - Span / 2;

        private static readonly PrintedMap Ocean = new PrintedMap("ocean", -5.8716, 41.7735, 11.7388, "map world new", "map_ocean");

        private static readonly Dictionary<int, PrintedMap> ByPrefab = new Dictionary<int, PrintedMap>
        {
            // Scrambled Seas swaps in its own pictures (map_ocean and so on): the ocean's grid without islands,
            // and blank paper for the local charts.
            [115] = Ocean,
            [116] = new PrintedMap("alankh", -5.4884, 31.6110, 1.0516, "map alankh", "map_alankh"),
            [117] = new PrintedMap("emerald", 4.0911, 32.1869, 1.3723, "map local E", "map_emerald"),
            [118] = new PrintedMap("aestrin", 0.1499, 40.9663, 1.1362, "map local M new", "map_aestrin"),
            [119] = new PrintedMap("lagoon", 2.6807, 28.4527, 0.5739, "map lagoon", "map_alankh"),
            // The Climate mod's wind charts are drawn on the ocean chart's grid.
            [823] = Ocean.Showing("winter-winds", "WinterWindMap"),
            [824] = Ocean.Showing("spring-autumn-winds", "SpringAutumnWindMap"),
            [825] = Ocean.Showing("summer-winds", "SummerWindMap"),
        };

        /// <summary>The print a native chart item shows, by its prefab index, or null for anything else.</summary>
        public static PrintedMap ForPrefab(int prefabIndex) => ByPrefab.TryGetValue(prefabIndex, out var map) ? map : null;
    }

    internal sealed partial class ChartData
    {
        /// <summary>
        /// The game's printed chart this chart is drawn on, or null for a sea chart. Set from the item each time
        /// it is drawn; saved as printedMap only so a shared copy says what it was drawn on.
        /// </summary>
        public PrintedMap Print;

        /// <summary>
        /// Closed, the sheet lies over the paper, so the chart is drawn to the paper's own scale and place: the
        /// map is the whole square print.
        /// </summary>
        public void AlignToPrint(SheetRect closed)
        {
            if (Print == null) return;
            Zoom = closed.W / Print.Span;
            ViewLon = Print.CenterLon;
            ViewLat = Print.CenterLat;
        }

        /// <summary>Open, the chart starts on the middle of the print.</summary>
        public void OpenOnPrint(SheetRect map)
        {
            if (Print == null) return;
            ViewLon = Print.CenterLon;
            ViewLat = Print.CenterLat;
            KeepOnPrint(map);
        }

        /// <summary>Open, a printed chart shows the whole print between the panels, in the middle of the map.</summary>
        public void KeepOnPrint(SheetRect map)
        {
            if (Print == null) return;
            Zoom = Math.Min(map.W, map.H) / Print.Span;
            ViewLon = Print.CenterLon;
            ViewLat = Print.CenterLat;
        }
    }
}
