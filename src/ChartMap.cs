using System;
using System.Collections.Generic;

namespace ChartroomAtSea
{
    /// <summary>
    /// Desktop Chartroom's Map menu: the game's islands drawn under the chart where this game has them, the mod
    /// islands behind their own switches, and the islands Terra Incognita built. Where Scrambled Seas moved the
    /// islands and which islands Terra Incognita built are read from the running game (see <see cref="GameWorld"/>).
    /// </summary>
    internal static class ChartMap
    {
        internal struct Placed
        {
            public IslandCatalog.Island Island;
            public double Lon, Lat;
            public string Name;
        }

        /// <summary>One island Terra Incognita built: its root's name, outline, quarter turn and position.</summary>
        internal sealed class TerraRoot
        {
            public string Name, Prefab;
            public int Yaw;
            public double Lon, Lat;
        }

        /// <summary>
        /// How far Scrambled Seas moved a game island, in degrees north and east: zero without it, null for an island
        /// its world leaves out (desktop leaves those off the map too).
        /// </summary>
        public static Func<int, GeoPoint?> ScrambledOffset = number => new GeoPoint(0, 0);

        /// <summary>The islands Terra Incognita built for the game being played; none without it.</summary>
        public static Func<List<TerraRoot>> TerraRoots = () => new List<TerraRoot>();

        /// <summary>The Map menu's switches, by desktop's layer names. They all start off.</summary>
        public static readonly string[] Layers = { "vanillaMap", "secretIslands", "modBottleneck", "modCapeMercy", "modCapeMercyIce", "modHuelva", "modTamarack", "terraIncognita", "tradeWinds", "expandedWinds", "climateWinds" };

        /// <summary>Whether the Map menu is on (Enable map menu); while it is off nothing is drawn, whatever a chart's switches say.</summary>
        public static bool Enabled;

        /// <summary>
        /// Whether the chart knows where this game's Terra Incognita islands are and what they look like: at least
        /// one was found with an outline the chart has. Its Map menu switch is only offered then.
        /// </summary>
        public static bool TerraDetected => TerraRoots().Exists(root => IslandCatalog.Find("terra-incognita/" + root.Prefab) != null);

        /// <summary>
        /// Names kept first when map names crowd: the capitals, then the islands standing alone outside an archipelago.
        /// Every other island's name gives way to these.
        /// </summary>
        private static readonly string[] Capitals = { "firefish/kicia_bay", "emerald/dragon_cliffs", "alankh/gold_rock_city", "aestrin/fort_aestrin", "chronos/chronos" };
        private static readonly string[] Standalone = { "bay/happy_bay", "alankh/oasis", "alankh/mirage_mountain", "alankh/saffron", "alankh/eleann_island" };

        /// <summary>0 for a capital, 1 for a standalone island, 2 for the rest.</summary>
        public static int NameRank(IslandCatalog.Island island) =>
            Array.IndexOf(Capitals, island.Id) >= 0 ? 0 : Array.IndexOf(Standalone, island.Id) >= 0 ? 1 : 2;

        public static bool Reveals(ChartData chart, ChartSearch search)
        {
            if (!Enabled) return false;
            var island = IslandCatalog.Find(search.IslandId) ?? IslandCatalog.ByName(search.Label);
            if (island == null || !island.OnMap || float.IsNaN(island.Lon)) return false;
            if (island.LayerKey != null ? !chart.Layer(island.LayerKey) : !chart.Layer("vanillaMap")) return false;
            return (!island.Secret || chart.Layer("secretIslands")) &&
                (island.Number <= 0 || ScrambledOffset(island.Number) != null);
        }

        public static List<Placed> Islands(ChartData chart)
        {
            var placed = new List<Placed>();
            if (!Enabled) return placed;
            // An island the player has charted themselves, drawn as a location's outline, is drawn by that item
            // instead, so it never appears twice.
            var charted = new HashSet<string>();
            foreach (var feature in chart.Features)
                if (chart.Shown(feature) && chart.OutlineOf(feature) is IslandCatalog.Island own) charted.Add(own.Id);
            bool vanilla = chart.Layer("vanillaMap");
            foreach (var island in IslandCatalog.All)
            {
                if (!island.OnMap || float.IsNaN(island.Lon) || charted.Contains(island.Id)) continue;
                if (island.LayerKey != null ? !chart.Layer(island.LayerKey) : !vanilla) continue;
                if (island.Secret && !chart.Layer("secretIslands")) continue;
                var moved = island.Number > 0 ? ScrambledOffset(island.Number) : new GeoPoint(0, 0);
                if (moved == null) continue;
                var offset = moved.Value;
                // The Fire Fish Lagoon's islets and sandbars are drawn but not named; the lagoon's four towns carry its names.
                string name = island.Id.StartsWith("firefish/fire_fish_islands/", StringComparison.Ordinal) ? null : island.Name;
                placed.Add(new Placed { Island = island, Lon = island.Lon + offset.Lon, Lat = island.Lat + offset.Lat, Name = name });
            }
            if (chart.Layer("terraIncognita"))
                foreach (var root in TerraRoots())
                {
                    var outline = IslandCatalog.Find("terra-incognita/" + root.Prefab);
                    if (outline == null) continue; // a variant the outlines don't have
                    placed.Add(new Placed { Island = Turned(outline, root.Yaw), Lon = root.Lon, Lat = root.Lat, Name = TerraName(root.Name) ?? outline.Name });
                }
            return placed;
        }

        /// <summary>"terra incognita SeaStacks (route) #12" is shown as "Sea Stacks #12", as on desktop.</summary>
        public static string TerraName(string rootName)
        {
            const string prefix = "terra incognita ";
            if (rootName == null || !rootName.StartsWith(prefix, StringComparison.Ordinal)) return null;
            string rest = rootName.Substring(prefix.Length);
            int space = rest.IndexOf(' '), hash = rest.LastIndexOf(" #", StringComparison.Ordinal);
            if (space <= 0 || hash < space) return null;
            string type = rest.Substring(0, space), words = "";
            for (int i = 0; i < type.Length; i++)
            {
                if (!char.IsLetter(type[i])) return null;
                if (i > 0 && char.IsUpper(type[i]) && char.IsLower(type[i - 1])) words += " ";
                words += type[i];
            }
            return words + rest.Substring(hash);
        }

        private static readonly Dictionary<string, IslandCatalog.Island> turned = new Dictionary<string, IslandCatalog.Island>();

        /// <summary>An outline turned as the game turned the island: a positive yaw turns north toward east.</summary>
        public static IslandCatalog.Island Turned(IslandCatalog.Island island, int yaw)
        {
            if (yaw % 360 == 0) return island;
            string key = island.Id + "@" + yaw;
            if (turned.TryGetValue(key, out var result)) return result;
            double angle = yaw * Math.PI / 180;
            float cos = (float)Math.Round(Math.Cos(angle)), sin = (float)Math.Round(Math.Sin(angle));
            var shapes = Array.ConvertAll(island.Shapes, shape => new IslandCatalog.Shape(shape.Kind, Array.ConvertAll(shape.Rings, ring =>
            {
                var rotated = new float[ring.Length];
                for (int i = 0; i + 1 < ring.Length; i += 2)
                {
                    rotated[i] = cos * ring[i] + sin * ring[i + 1];
                    rotated[i + 1] = cos * ring[i + 1] - sin * ring[i];
                }
                return rotated;
            })));
            return turned[key] = new IslandCatalog.Island(island.Id, island.Name, island.Group, island.Secret, shapes);
        }
    }
}
