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
            /// <summary>The player's own location drawing this island, or null.</summary>
            public ChartFeature Charted;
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

        /// <summary>Catalog boat ids currently stationed at a registered game island number.</summary>
        public static Func<int, string[]> BoatsAtIsland = _ => new string[0];

        /// <summary>
        /// Resolves a boat's live island from mooring state, authored berth, and nearby island proximity.
        /// Purchased boats never fall back to their authored berth, so underway purchased boats offshore have no marker.
        /// </summary>
        public static int ResolveBoatIsland(bool purchased, int mooredIsland, int authoredIsland, int nearbyIsland)
        {
            if (mooredIsland > 0) return mooredIsland;
            if (!purchased && authoredIsland > 0) return authoredIsland;
            return nearbyIsland > 0 ? nearbyIsland : -1;
        }

        /// <summary>
        /// Combines Ship Shuffle assignment lines with scanned scene boats into island-number -> unique catalog boat id lists.
        /// Ownership is preserved across assignment resolution so purchased boats reject obsolete Ship Shuffle entries
        /// even when <paramref name="includePurchased"/> is false.
        /// </summary>
        public static Dictionary<int, string[]> BuildBoatMap(
            string shuffleData,
            IEnumerable<(int Index, string Name, bool Purchased, int HomeIsland)> sceneBoats,
            Func<int, int> islandForPortIndex,
            bool includePurchased = true)
        {
            var result = new Dictionary<int, List<string>>();
            var handledIndices = new HashSet<int>();
            void Add(int island, string rawName)
            {
                if (island <= 0) return;
                string id = BoatCatalog.FindByGameName(rawName);
                if (id == null) return;
                if (!result.TryGetValue(island, out var list)) result[island] = list = new List<string>();
                if (!list.Contains(id) && list.Count < BoatCatalog.MaxBoats) list.Add(id);
            }

            var purchasedByIndex = new Dictionary<int, bool>();
            if (sceneBoats != null)
                foreach (var b in sceneBoats)
                    if (b.Index >= 0)
                        purchasedByIndex[b.Index] = (purchasedByIndex.TryGetValue(b.Index, out bool prev) && prev) || b.Purchased;

            if (!string.IsNullOrEmpty(shuffleData))
            {
                foreach (var rawLine in shuffleData.Split('\n'))
                {
                    var line = rawLine.TrimEnd('\r');
                    if (line.Length == 0) continue;
                    var fields = line.Split('|');
                    if (fields.Length < 5) continue;
                    string kind = fields[0];
                    if (kind != "moored" && kind != "held") continue;
                    if (!int.TryParse(fields[1], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int boatIndex)) continue;
                    if (!int.TryParse(fields[3], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int targetIndex)) continue;
                    string boatName = Uri.UnescapeDataString(fields[2]);
                    string targetName = Uri.UnescapeDataString(fields[4]);
                    if (purchasedByIndex.TryGetValue(boatIndex, out bool isPurchased) && isPurchased) continue;
                    int island = kind == "held" && targetName.StartsWith("island ", StringComparison.OrdinalIgnoreCase)
                        ? targetIndex
                        : (islandForPortIndex != null ? islandForPortIndex(targetIndex) : -1);
                    if (island <= 0) continue;
                    handledIndices.Add(boatIndex);
                    Add(island, boatName);
                }
            }

            if (sceneBoats != null)
                foreach (var b in sceneBoats)
                {
                    if (b.Index >= 0 && handledIndices.Contains(b.Index)) continue;
                    if (!includePurchased && b.Purchased) continue;
                    Add(b.HomeIsland, b.Name);
                }

            var finalMap = new Dictionary<int, string[]>();
            foreach (var pair in result) finalMap[pair.Key] = pair.Value.ToArray();
            return finalMap;
        }

        /// <summary>The Map menu's switches, by desktop's layer names. They all start off.</summary>
        public static readonly string[] Layers = { "vanillaMap", "secretIslands", "modBottleneck", "modCapeMercy", "modCapeMercyIce", "modHuelva", "modTamarack", "terraIncognita", "mapBoats", "tradeWinds", "expandedWinds", "climateWinds" };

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

        /// <summary>The Fire Fish Lagoon islets and sandbars share game island numbers with the lagoon towns and carry neither names nor live boat rows.</summary>
        internal static bool IsLagoonIslet(IslandCatalog.Island island) =>
            island.Id.StartsWith("firefish/fire_fish_islands/", StringComparison.Ordinal);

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
                string name = IsLagoonIslet(island) ? null : island.Name;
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

        /// <summary>
        /// Live boat rows, one for each island with boats. An island the player has charted has its row at their own
        /// outline, without the boats already marked there.
        /// </summary>
        public static List<KeyValuePair<Placed, string[]>> LiveBoats(ChartData chart)
        {
            var rows = new List<KeyValuePair<Placed, string[]>>();
            if (!Enabled || !chart.Layer("mapBoats")) return rows;
            var charted = new HashSet<string>();
            var seenNumbers = new HashSet<int>();
            foreach (var feature in chart.Features)
            {
                if (!chart.Shown(feature) || !(chart.OutlineOf(feature) is IslandCatalog.Island own) || !charted.Add(own.Id) || own.Number <= 0) continue;
                if (IsLagoonIslet(own) || !seenNumbers.Add(own.Number)) continue;
                var here = new List<string>(BoatsAtIsland(own.Number) ?? new string[0]);
                if (chart.Layer("boats")) here.RemoveAll(id => Array.IndexOf(feature.BoatIds, id) >= 0);
                if (here.Count > 0)
                    rows.Add(new KeyValuePair<Placed, string[]>(
                        new Placed { Island = own, Lon = feature.Lon, Lat = feature.Lat, Name = own.Name, Charted = feature }, here.ToArray()));
            }
            foreach (var island in IslandCatalog.All)
            {
                if (!island.OnMap || island.Number <= 0 || float.IsNaN(island.Lon) || charted.Contains(island.Id) || IsLagoonIslet(island)) continue;
                if (island.Secret && !chart.Layer("secretIslands")) continue;
                if (!seenNumbers.Add(island.Number)) continue;
                var moved = ScrambledOffset(island.Number);
                if (moved == null) continue;
                string[] boats = BoatsAtIsland(island.Number);
                if (boats == null || boats.Length == 0) continue;
                var offset = moved.Value;
                rows.Add(new KeyValuePair<Placed, string[]>(
                    new Placed { Island = island, Lon = island.Lon + offset.Lon, Lat = island.Lat + offset.Lat, Name = island.Name },
                    boats));
            }
            return rows;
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
