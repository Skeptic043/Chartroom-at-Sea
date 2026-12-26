using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ChartroomAtSea
{
    /// <summary>
    /// Desktop Chartroom's island library. Outlines are offsets in degrees (lon, lat pairs) from wherever the player
    /// places the island, as in Chartroom, so placing one never reveals where it really is.
    /// </summary>
    internal static partial class IslandCatalog
    {
        internal sealed class Shape
        {
            /// <summary>0 land, 1 town, 2 rock, 3 ice, as Chartroom fills them.</summary>
            public readonly int Kind;
            public readonly float[][] Rings;
            /// <summary>Optional Map layer switch required to draw this shape.</summary>
            public readonly string LayerKey;
            public Shape(int kind, float[][] rings, string layerKey = null) { Kind = kind; Rings = rings; LayerKey = layerKey; }
        }

        internal sealed class Island
        {
            public readonly string Id, Name, Group;
            public readonly bool Secret;
            public readonly Shape[] Shapes;
            /// <summary>Where the game puts the island (degrees), for the Map menu; NaN for library-only outlines.</summary>
            public float Lon = float.NaN, Lat = float.NaN;
            /// <summary>The game's island number, which Scrambled Seas moves it with; 0 for none.</summary>
            public int Number;
            /// <summary>The Map menu switch a mod's island waits for, or null.</summary>
            public string LayerKey;
            /// <summary>Whether the Map menu's Show map draws it.</summary>
            public bool OnMap;
            public Island(string id, string name, string group, bool secret, Shape[] shapes)
            {
                Id = id; Name = name; Group = group; Secret = secret; Shapes = shapes;
            }
        }

        private static Dictionary<string, Island> byName;

        /// <summary>The island of this name, matched as desktop Chartroom matches it (case, accents and punctuation aside).</summary>
        public static Island ByName(string name)
        {
            if (byName == null)
            {
                byName = new Dictionary<string, Island>();
                foreach (var island in All) byName[NormalizeName(island.Name)] = island; // a later duplicate wins, as on desktop
            }
            string key = NormalizeName(name);
            return key.Length > 0 && byName.TryGetValue(key, out var found) ? found : null;
        }

        public static string NormalizeName(string value)
        {
            var text = new StringBuilder();
            foreach (char c in (value ?? "").Normalize(NormalizationForm.FormKD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
                char lower = char.ToLowerInvariant(c);
                if (lower == '&') text.Append(" and ");
                else if ((lower >= 'a' && lower <= 'z') || (lower >= '0' && lower <= '9')) text.Append(lower);
                else text.Append(' ');
            }
            return string.Join(" ", text.ToString().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
        }

        /// <summary>
        /// The island a location stands for: the one chosen for it, or else the one it is named after, as in desktop
        /// Chartroom. Null when the location's outline is turned off.
        /// </summary>
        public static Island Shown(ChartFeature feature) =>
            feature.ShowIsland ? Find(feature.IslandId) ?? ByName(feature.Name) : null;

        /// <summary>Whether a point, in degrees from where the island is placed, is on its land.</summary>
        public static bool Contains(Island island, double dLon, double dLat)
        {
            foreach (var shape in island.Shapes)
            {
                if (shape.LayerKey != null) continue;
                int inside = 0;
                foreach (var ring in shape.Rings)
                    if (Triangulator.Contains(ring, dLon, dLat)) inside++;
                if (inside % 2 == 1) return true; // even-odd, so a hole in the land is water
            }
            return false;
        }

        private static readonly Dictionary<Island, float> sizes = new Dictionary<Island, float>();

        private static readonly Dictionary<Island, float> widths = new Dictionary<Island, float>();

        /// <summary>The island's east-west extent in degrees (land shapes only).</summary>
        public static float Width(Island island)
        {
            if (widths.TryGetValue(island, out float width)) return width;
            float min = float.MaxValue, max = float.MinValue;
            foreach (var shape in island.Shapes)
            {
                if (shape.LayerKey != null) continue;
                foreach (var ring in shape.Rings)
                    for (int i = 0; i + 1 < ring.Length; i += 2) { min = Math.Min(min, ring[i]); max = Math.Max(max, ring[i]); }
            }
            return widths[island] = max - min;
        }

        /// <summary>The island's larger extent in degrees (land shapes only).</summary>
        public static float Size(Island island)
        {
            if (sizes.TryGetValue(island, out float size)) return size;
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            foreach (var shape in island.Shapes)
            {
                if (shape.LayerKey != null) continue;
                foreach (var ring in shape.Rings)
                    for (int i = 0; i + 1 < ring.Length; i += 2)
                    {
                        minX = Math.Min(minX, ring[i]); maxX = Math.Max(maxX, ring[i]);
                        minY = Math.Min(minY, ring[i + 1]); maxY = Math.Max(maxY, ring[i + 1]);
                    }
            }
            return sizes[island] = Math.Max(maxX - minX, maxY - minY);
        }

        /// <summary>The island's larger extent including any optional layer shapes currently enabled.</summary>
        public static float Size(Island island, Func<string, bool> shapeShown)
        {
            if (shapeShown == null) return Size(island);
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            foreach (var shape in island.Shapes)
            {
                if (shape.LayerKey != null && !shapeShown(shape.LayerKey)) continue;
                foreach (var ring in shape.Rings)
                    for (int i = 0; i + 1 < ring.Length; i += 2)
                    {
                        minX = Math.Min(minX, ring[i]); maxX = Math.Max(maxX, ring[i]);
                        minY = Math.Min(minY, ring[i + 1]); maxY = Math.Max(maxY, ring[i + 1]);
                    }
            }
            return Math.Max(maxX - minX, maxY - minY);
        }

        public static Island Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var island in All)
                if (string.Equals(island.Id, id, StringComparison.Ordinal)) return island;
            return null;
        }
    }
}
