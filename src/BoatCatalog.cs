using System;
using System.Collections.Generic;

namespace ChartroomAtSea
{
    /// <summary>
    /// Desktop Chartroom's boat library (boats.mjs): compact chart symbols, distinguishable at a glance, not
    /// measured drawings. Shapes are on a 100 by 48 box with y pointing down, as desktop draws them.
    /// </summary>
    internal static class BoatCatalog
    {
        public const int MaxBoats = 12; // desktop's limit for one place

        internal sealed class Rig
        {
            public float X, Top, Size, Direction = 1;
            public string Type;
            public int Tiers = 1;
            public bool Mast = true;
        }

        internal sealed class Boat
        {
            public string Id, Name, Provider, Size, Hull;
            public double LengthM;
            public Rig[] Rigs;
            public float[][] Structures = new float[0][];
            public bool Bowsprit, SternFlag, Outriggers;
            public int Gunports;
        }

        private sealed class HullShape
        {
            public float DeckY;
            public float[] Points;
        }

        private static readonly Dictionary<string, HullShape> Hulls = new Dictionary<string, HullShape>
        {
            ["dhow"] = H(32, 4, 31, 17, 33, 95, 28, 87, 38, 31, 42, 10, 38),
            ["sanbuq"] = H(29, 5, 28, 19, 30, 94, 27, 87, 42, 29, 45, 10, 39),
            ["baghlah"] = H(28, 4, 20, 17, 20, 25, 28, 94, 26, 86, 43, 29, 46, 9, 38),
            ["cog"] = H(29, 5, 25, 17, 28, 78, 28, 91, 23, 95, 29, 84, 43, 34, 46, 13, 40),
            ["brig"] = H(30, 3, 28, 18, 31, 97, 26, 88, 40, 25, 43, 8, 37),
            ["jong"] = H(27, 4, 20, 17, 23, 25, 28, 85, 27, 95, 21, 92, 33, 83, 44, 27, 46, 9, 38),
            ["junk"] = H(29, 5, 24, 18, 28, 83, 29, 94, 23, 91, 36, 82, 44, 29, 45, 10, 39),
            ["kakam"] = H(34, 8, 33, 28, 35, 92, 32, 83, 40, 30, 42, 13, 39),
            ["lemsteraak"] = H(34, 6, 29, 18, 32, 49, 34, 78, 31, 93, 26, 92, 35, 85, 41, 71, 44, 26, 44, 13, 40, 8, 35),
            ["heerenjacht"] = H(33, 9, 27, 15, 29, 36, 30, 39, 33, 72, 33, 84, 31, 91, 25, 89, 36, 81, 42, 54, 43, 24, 42, 13, 38, 10, 33),
            ["harun"] = H(28, 2, 17, 16, 19, 26, 27, 68, 28, 89, 24, 98, 20, 87, 36, 78, 41, 24, 43, 9, 36),
            ["happyBay"] = H(30, 4, 25, 18, 29, 86, 29, 96, 24, 91, 37, 81, 44, 28, 45, 9, 39),
            ["clipper"] = H(31, 2, 27, 17, 31, 98, 25, 89, 39, 22, 43, 7, 37),
            ["swan"] = H(30, 3, 24, 15, 24, 20, 30, 97, 26, 88, 40, 25, 43, 8, 37),
            ["cygnet"] = H(31, 6, 25, 22, 25, 27, 31, 94, 27, 86, 41, 26, 43, 9, 38),
            ["swanCutter"] = H(34, 8, 33, 26, 35, 92, 31, 84, 39, 30, 42, 13, 39),
            ["shipsCutter"] = H(34, 8, 33, 26, 36, 92, 31, 83, 40, 31, 42, 14, 39),
            ["starling"] = H(34, 6, 30, 18, 32, 38, 34, 68, 34, 83, 32, 86, 32, 82, 37, 75, 41, 64, 43, 20, 43, 11, 40, 7, 35),
            ["shba"] = H(31, 5, 29, 17, 32, 94, 27, 86, 40, 28, 43, 10, 38),
            ["gloriana"] = H(27, 3, 17, 18, 18, 27, 27, 95, 24, 88, 42, 28, 45, 8, 37),
            ["aelasyl"] = H(26, 3, 17, 18, 17, 25, 25, 88, 26, 97, 19, 92, 36, 84, 44, 25, 46, 7, 37),
            ["caelanor"] = H(29, 5, 25, 19, 29, 93, 26, 87, 41, 30, 45, 10, 39),
            ["gallus"] = H(33, 7, 31, 22, 34, 93, 29, 84, 40, 30, 43, 12, 39),
            ["leopard"] = H(25, 2, 18, 16, 19, 25, 25, 98, 22, 89, 41, 23, 44, 6, 35),
            ["santaMaria"] = H(27, 4, 16, 18, 17, 27, 27, 91, 25, 96, 29, 86, 43, 30, 46, 9, 38),
            ["asturias"] = H(24, 2, 14, 18, 15, 27, 24, 90, 23, 98, 17, 92, 36, 83, 45, 24, 46, 6, 35),
            ["cagafuego"] = H(25, 2, 12, 14, 13, 21, 18, 29, 25, 88, 24, 98, 18, 92, 37, 82, 46, 22, 47, 5, 36),
            ["paraw"] = H(35, 5, 34, 24, 36, 94, 31, 85, 39, 27, 41, 10, 38),
            ["sanJuan"] = H(28, 4, 20, 19, 21, 27, 28, 89, 26, 96, 29, 86, 42, 29, 45, 9, 38),
            ["cutter"] = H(35, 9, 34, 27, 36, 91, 32, 82, 40, 31, 42, 14, 39)
        };

        private static HullShape H(float deckY, params float[] points) => new HullShape { DeckY = deckY, Points = points };

        private static Rig R(float x, float top, string type, float size = 24, float direction = 1, int tiers = 1, bool mast = true) =>
            new Rig { X = x, Top = top, Type = type, Size = size, Direction = direction, Tiers = tiers, Mast = mast };

        private static float[] S(params float[] points) => points;

        /// <summary>In desktop's library order: stock boats by home region, then each mod's boats, small to large.</summary>
        public static readonly Boat[] All =
        {
            new Boat { Id = "vanilla/dhow", Name = "Dhow", Provider = "Vanilla", Size = "Small", LengthM = 13.2, Hull = "dhow", Rigs = new[] { R(52, 7, "lateen", 32, -1) }, Bowsprit = true },
            new Boat { Id = "vanilla/sanbuq", Name = "Sanbuq", Provider = "Vanilla", Size = "Medium", LengthM = 24.1, Hull = "sanbuq", Rigs = new[] { R(32, 11, "lateen", 21, -1), R(62, 5, "lateen", 29, -1) }, Structures = new[] { S(6, 22, 22, 22, 26, 29, 8, 29) }, Bowsprit = true },
            new Boat { Id = "vanilla/baghlah", Name = "Baghlah (Bigbuq)", Provider = "Vanilla", Size = "Large", LengthM = 27.8, Hull = "baghlah", Rigs = new[] { R(34, 10, "lateen", 22, -1), R(64, 5, "lateen", 30, -1) }, Structures = new[] { S(5, 17, 21, 17, 26, 27, 7, 27) }, Bowsprit = true, SternFlag = true },
            new Boat { Id = "vanilla/kakam", Name = "Kakam", Provider = "Vanilla", Size = "Small", LengthM = 12.5, Hull = "kakam", Rigs = new[] { R(58, 7, "junk", 25, -1) }, Structures = new[] { S(11, 27, 32, 27, 30, 32, 13, 32) } },
            new Boat { Id = "vanilla/junk", Name = "Junk", Provider = "Vanilla", Size = "Medium", LengthM = 24.0, Hull = "junk", Rigs = new[] { R(44, 5, "junk", 25, -1), R(74, 9, "junk", 21, -1) }, Structures = new[] { S(7, 22, 25, 22, 30, 29, 9, 29) } },
            new Boat { Id = "vanilla/jong", Name = "Jong", Provider = "Vanilla", Size = "Large", LengthM = 31.4, Hull = "jong", Rigs = new[] { R(32, 7, "junk", 20, -1), R(58, 2, "junk", 23, -1), R(81, 8, "junk", 18, -1) }, Structures = new[] { S(6, 20, 25, 20, 30, 28, 8, 28) } },
            new Boat { Id = "vanilla/cog", Name = "Cog", Provider = "Vanilla", Size = "Small", LengthM = 14.6, Hull = "cog", Rigs = new[] { R(52, 5, "square", 28), R(53, 8, "staysail", 34, 1, mast: false) }, Structures = new[] { S(7, 21, 24, 21, 29, 28, 8, 28) } },
            new Boat { Id = "vanilla/brig", Name = "Brig", Provider = "Vanilla", Size = "Medium", LengthM = 29.7, Hull = "brig", Rigs = new[] { R(40, 3, "square", 24, 1, 2), R(69, 5, "square", 22, 1, 2) }, Structures = new[] { S(5, 23, 24, 23, 29, 30, 7, 30) }, Bowsprit = true },

            new Boat { Id = "age-of-exploration/santa-maria", Name = "Santa Maria", Provider = "Age of Exploration", Size = "Medium", Hull = "santaMaria", Rigs = new[] { R(28, 10, "lateen", 19, -1), R(53, 3, "square", 24, 1, 2), R(76, 7, "square", 19) }, Structures = new[] { S(5, 14, 22, 14, 28, 26, 7, 26) }, Bowsprit = true, SternFlag = true },
            new Boat { Id = "age-of-exploration/asturias", Name = "Asturias", Provider = "Age of Exploration", Size = "Large", Hull = "asturias", Rigs = new[] { R(24, 9, "lateen", 17, -1), R(44, 3, "square", 20, 1, 2), R(63, 2, "square", 22, 1, 2), R(81, 6, "square", 18, 1, 2) }, Structures = new[] { S(3, 11, 20, 11, 27, 23, 5, 23) }, Bowsprit = true, Gunports = 6, SternFlag = true },
            new Boat { Id = "age-of-exploration/cagafuego", Name = "Cagafuego", Provider = "Age of Exploration", Size = "Large", LengthM = 43.3, Hull = "cagafuego", Rigs = new[] { R(18, 11, "lateen", 14, -1), R(34, 8, "lateen", 17, -1), R(55, 2, "square", 22, 1, 2), R(76, 4, "square", 19, 1, 2), R(86, 10, "staysail", 18, 1, mast: false) }, Structures = new[] { S(3, 10, 16, 10, 22, 18, 4, 18), S(16, 16, 24, 16, 29, 24, 18, 24) }, Bowsprit = true, Gunports = 8, SternFlag = true },
            new Boat { Id = "dinghies/cutter", Name = "Cutter", Provider = "Dinghies", Size = "Small", LengthM = 7.9, Hull = "cutter", Rigs = new[] { R(54, 9, "gaff", 23, -1), R(55, 12, "staysail", 30, 1, mast: false) }, Bowsprit = true },
            new Boat { Id = "happy-bay/boat", Name = "Happy Bay Boat", Provider = "Happy Bay Boat", Size = "Medium", LengthM = 18.6, Hull = "happyBay", Rigs = new[] { R(47, 5, "junk", 24, -1), R(71, 9, "junk", 19, -1), R(72, 11, "staysail", 22, 1, mast: false) }, Structures = new[] { S(5, 18, 24, 18, 30, 23, 28, 29, 6, 29) }, Bowsprit = true },
            new Boat { Id = "harun/harun-al-rashid", Name = "Harun al-Rashid", Provider = "Harun al-Rashid", Size = "Medium", LengthM = 27.0, Hull = "harun", Rigs = new[] { R(22, 9, "lateen", 19, -1), R(49, 2, "lateen", 29, -1), R(79, 5, "lateen", 25, -1) }, Gunports = 5, Bowsprit = true },
            new Boat { Id = "hms-leopard/leopard", Name = "HMS Leopard", Provider = "HMS Leopard", Size = "Large", LengthM = 53.0, Hull = "leopard", Rigs = new[] { R(30, 2, "square", 21, 1, 2), R(52, 1, "square", 24, 1, 2), R(74, 4, "square", 20, 1, 2) }, Structures = new[] { S(3, 12, 20, 12, 28, 24, 5, 24) }, Bowsprit = true, Gunports = 8, SternFlag = true },
            new Boat { Id = "lowland-craft/heerenjacht", Name = "Heerenjacht", Provider = "Lowland Craft", Size = "Small", LengthM = 14.4, Hull = "heerenjacht", Rigs = new[] { R(61, 3, "gaff", 33, -1), R(63, 7, "staysail", 31, 1, mast: false) }, Bowsprit = true },
            new Boat { Id = "coastal-craft/lemsteraak", Name = "Lemsteraak", Provider = "Lowland Craft", Size = "Small", LengthM = 16.0, Hull = "lemsteraak", Rigs = new[] { R(58, 3, "gaff", 37, -1), R(60, 7, "staysail", 33, 1, mast: false) }, Structures = new[] { S(24, 33, 29, 27, 52, 27, 56, 34) }, Bowsprit = true },
            new Boat { Id = "old-chronian/gallus", Name = "Gallus", Provider = "Old Chronian", Size = "Small", LengthM = 13.6, Hull = "gallus", Rigs = new[] { R(56, 6, "gaff", 26, -1) }, Structures = new[] { S(11, 25, 25, 25, 30, 33, 13, 33) }, Bowsprit = true },
            new Boat { Id = "old-chronian/caelanor", Name = "Caelanor", Provider = "Old Chronian", Size = "Medium", LengthM = 21.6, Hull = "caelanor", Rigs = new[] { R(42, 7, "gaff", 22, -1), R(69, 5, "square", 22) }, Structures = new[] { S(8, 20, 24, 20, 30, 29, 10, 29) }, Bowsprit = true },
            new Boat { Id = "old-chronian/gloriana", Name = "Gloriana", Provider = "Old Chronian", Size = "Large", LengthM = 35.5, Hull = "gloriana", Rigs = new[] { R(29, 8, "lateen", 20, -1), R(52, 2, "square", 25, 1, 2), R(75, 5, "square", 20, 1, 2) }, Structures = new[] { S(4, 14, 21, 14, 28, 26, 6, 26) }, Bowsprit = true, SternFlag = true },
            new Boat { Id = "old-chronian/aelasyl", Name = "Aelasyl", Provider = "Old Chronian", Size = "Large", LengthM = 43.4, Hull = "aelasyl", Rigs = new[] { R(29, 6, "lateen", 21, -1), R(53, 1, "square", 25, 1, 2), R(77, 6, "lateen", 21, -1) }, Structures = new[] { S(4, 14, 21, 14, 28, 25, 6, 25) }, Bowsprit = true, SternFlag = true },
            new Boat { Id = "paraw/paraw", Name = "Paraw", Provider = "Paraw", Size = "Small", LengthM = 14.4, Hull = "paraw", Rigs = new[] { R(50, 6, "crab", 28, 1) }, Outriggers = true },
            new Boat { Id = "san-juan/san-juan", Name = "San Juan", Provider = "San Juan", Size = "Medium", LengthM = 22.0, Hull = "sanJuan", Rigs = new[] { R(33, 6, "lateen", 24, -1), R(61, 8, "lateen", 22, -1), R(62, 11, "staysail", 29, 1, mast: false) }, Structures = new[] { S(6, 19, 23, 19, 28, 28, 8, 28) }, Bowsprit = true },
            new Boat { Id = "shattered-seas/shba", Name = "Sh'ba", Provider = "Shattered Seas", Size = "Medium", LengthM = 19.2, Hull = "shba", Rigs = new[] { R(44, 6, "gaff", 23, -1), R(72, 9, "lateen", 22, -1) }, Structures = new[] { S(8, 24, 23, 24, 29, 31, 10, 31) }, Bowsprit = true },
            new Boat { Id = "shattered-seas/clipper", Name = "Clipper", Provider = "Shattered Seas", Size = "Large", LengthM = 39.5, Hull = "clipper", Rigs = new[] { R(30, 3, "square", 22, 1, 2), R(52, 2, "square", 24, 1, 2), R(74, 5, "square", 20, 1, 2) }, Structures = new[] { S(4, 21, 21, 21, 27, 30, 6, 30) }, Bowsprit = true, SternFlag = true },
            new Boat { Id = "swan/cutter", Name = "Swan Cutter", Provider = "Swan", Size = "Small", LengthM = 7.5, Hull = "swanCutter", Rigs = new[] { R(58, 5, "lug", 31, -1) } },
            new Boat { Id = "swan/ships-cutter", Name = "Ship's Cutter", Provider = "Swan", Size = "Small", LengthM = 7.7, Hull = "shipsCutter", Rigs = new[] { R(54, 8, "gaff", 23, -1), R(56, 12, "staysail", 29, 1, mast: false) }, Bowsprit = true },
            new Boat { Id = "swan/cygnet", Name = "Cygnet", Provider = "Swan", Size = "Medium", LengthM = 20.2, Hull = "cygnet", Rigs = new[] { R(54, 3, "gaff", 34, -1), R(56, 6, "staysail", 33, 1, mast: false) }, Bowsprit = true, SternFlag = true },
            new Boat { Id = "swan/swan", Name = "Swan", Provider = "Swan", Size = "Large", LengthM = 34, Hull = "swan", Rigs = new[] { R(62, 2, "square", 26, 1, 2), R(41, 8, "gaff", 18, -1) }, Bowsprit = true, SternFlag = true },
            new Boat { Id = "the-starling/starling", Name = "The Starling", Provider = "The Starling", Size = "Medium", LengthM = 20.0, Hull = "starling", Rigs = new[] { R(52, 3, "gaff", 43, -1), R(54, 6, "staysail", 40, 1, mast: false), R(54, 14, "staysail", 27, 1, mast: false) }, Bowsprit = true }
        };

        public static Boat Find(string id)
        {
            foreach (var boat in All)
                if (boat.Id == id) return boat;
            return null;
        }

        // Maps Sailwind scene names (raw or stripped by Voyage Recorder's BoatName) to catalog ids.
        private static readonly Dictionary<string, string> GameNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["dhow small"] = "vanilla/dhow",
            ["dhow medium"] = "vanilla/sanbuq",
            ["dhow large"] = "vanilla/baghlah",
            ["junk small singleroof"] = "vanilla/kakam",
            ["junk medium"] = "vanilla/junk",
            ["junk large"] = "vanilla/jong",
            ["medi small"] = "vanilla/cog",
            ["medi medium"] = "vanilla/brig",
            ["santa maria"] = "age-of-exploration/santa-maria",
            ["asturias"] = "age-of-exploration/asturias",
            ["cagafuego"] = "age-of-exploration/cagafuego",
            ["dng cutter"] = "dinghies/cutter",
            ["happybayboat"] = "happy-bay/boat",
            ["harun al-rashid"] = "harun/harun-al-rashid",
            ["harun"] = "harun/harun-al-rashid",
            ["leopard"] = "hms-leopard/leopard",
            ["yacht"] = "lowland-craft/heerenjacht",
            ["heerenjacht"] = "lowland-craft/heerenjacht",
            ["lemsteraak"] = "coastal-craft/lemsteraak",
            ["gallus"] = "old-chronian/gallus",
            ["caelanor"] = "old-chronian/caelanor",
            ["gloriana"] = "old-chronian/gloriana",
            ["aelasyl"] = "old-chronian/aelasyl",
            ["paraw"] = "paraw/paraw",
            ["san juan"] = "san-juan/san-juan",
            ["shroud small"] = "shattered-seas/shba",
            ["shba"] = "shattered-seas/shba",
            ["clipper"] = "shattered-seas/clipper",
            ["swan"] = "swan/swan",
            ["cygnet"] = "swan/cygnet",
            ["cygnet_class"] = "swan/cygnet",
            ["swan cutter"] = "swan/cutter",
            ["cutterboat"] = "swan/ships-cutter",
            ["ship's cutter"] = "swan/ships-cutter",
            ["the starling"] = "the-starling/starling",
            ["starling"] = "the-starling/starling"
        };

        /// <summary>True for mounted/companion tenders that are locked to another ship and should not appear as separate boats.</summary>
        public static bool IsExcludedCompanion(string rawObjectName)
        {
            string s = (rawObjectName ?? "").Trim();
            if (s.IndexOf("BOAT CUTTER (212)", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (s.IndexOf("jolly", StringComparison.OrdinalIgnoreCase) >= 0 && s.IndexOf("swan", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (s.IndexOf("jollyboat", StringComparison.OrdinalIgnoreCase) >= 0 || s.IndexOf("jolly boat", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (s.IndexOf("starling", StringComparison.OrdinalIgnoreCase) >= 0 && s.IndexOf("rowboat", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        /// <summary>Normalizes a Sailwind scene object name ("BOAT medi medium (50)(Clone)") to its base type name ("medi medium").</summary>
        public static string CleanGameName(string objectName)
        {
            string name = (objectName ?? "").Trim();
            while (name.EndsWith("(Clone)", StringComparison.OrdinalIgnoreCase))
                name = name.Substring(0, name.Length - 7).TrimEnd();
            if (name.EndsWith(")", StringComparison.Ordinal))
            {
                int open = name.LastIndexOf('(');
                if (open >= 0 && open + 1 < name.Length - 1)
                {
                    bool digits = true;
                    for (int i = open + 1; i < name.Length - 1; i++)
                        if (name[i] < '0' || name[i] > '9') { digits = false; break; }
                    if (digits) name = name.Substring(0, open).TrimEnd();
                }
            }
            if (name.StartsWith("BOAT ", StringComparison.OrdinalIgnoreCase)) name = name.Substring(5).TrimStart();
            return name;
        }

        /// <summary>Matches a Sailwind scene object name or Voyage Recorder boat name to a catalog id, or null if unknown/excluded.</summary>
        public static string FindByGameName(string gameName)
        {
            if (string.IsNullOrWhiteSpace(gameName) || IsExcludedCompanion(gameName)) return null;
            string cleaned = CleanGameName(gameName);
            if (cleaned.Length == 0) return null;
            if (GameNames.TryGetValue(cleaned, out var id)) return id;
            foreach (var boat in All)
                if (string.Equals(boat.Id, cleaned, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(boat.Name, cleaned, StringComparison.OrdinalIgnoreCase))
                    return boat.Id;
            return null;
        }

        /// <summary>Maps recorded game boat names to unique catalog ids, capped at <see cref="MaxBoats"/>.</summary>
        public static string[] MapGameBoats(IEnumerable<string> names)
        {
            if (names == null) return new string[0];
            var found = new List<string>();
            foreach (var name in names)
            {
                string id = FindByGameName(name);
                if (id != null && !found.Contains(id))
                {
                    found.Add(id);
                    if (found.Count >= MaxBoats) break;
                }
            }
            return found.ToArray();
        }

        public static List<string> Providers()
        {
            var providers = new List<string> { "Vanilla" };
            var mods = new List<string>();
            foreach (var boat in All)
                if (boat.Provider != "Vanilla" && !mods.Contains(boat.Provider)) mods.Add(boat.Provider);
            mods.Sort(StringComparer.OrdinalIgnoreCase);
            providers.AddRange(mods);
            return providers;
        }

        /// <summary>Desktop's marker size in its own pixels: longer boats are drawn bigger, gently.</summary>
        public static void MarkerSize(Boat boat, out float width, out float height)
        {
            double length = boat.LengthM > 0 ? boat.LengthM : boat.Size == "Small" ? 12 : boat.Size == "Large" ? 38 : boat.Size == "Medium" ? 24 : 20;
            double minScaled = Math.Pow(7.9, 0.75), span = Math.Pow(53, 0.75) - minScaled;
            double scale = Math.Max(0, Math.Min(1, (Math.Pow(length, 0.75) - minScaled) / span));
            width = (float)Math.Round(20 + scale * 32);
            height = (float)Math.Round(11 + scale * 17);
        }

        /// <summary>Sheet pixels per desktop screen pixel: desktop's 13 pixel click reach is our 22.</summary>
        public const float SheetPerScreen = 22f / 13f;

        /// <summary>
        /// Where a location's boats sit, as desktop places them: a row just right of its mark or island, resting a
        /// little below its centre and growing gently with the zoom. Each rectangle is in sheet pixels.
        /// </summary>
        /// <summary>Half the width of the location's diamond and its halo, which the row starts clear of.</summary>
        public const float MarkHalfWidth = 18;

        public static List<KeyValuePair<Boat, SheetRect>> Row(string[] boatIds, double x, double y, double islandHalfWidth, double zoom)
        {
            var row = new List<KeyValuePair<Boat, SheetRect>>();
            if (boatIds == null || boatIds.Length == 0) return row;
            double screenZoom = zoom / SheetPerScreen;
            float scale = (float)Math.Max(0.35, Math.Min(1.5, 0.52 * Math.Sqrt(screenZoom / 60))) * SheetPerScreen;
            float left = (float)(x + Math.Max(islandHalfWidth, MarkHalfWidth) + 4 * SheetPerScreen);
            foreach (string id in boatIds)
            {
                var boat = Find(id);
                if (boat == null) continue;
                MarkerSize(boat, out float w, out float h);
                w *= scale; h *= scale;
                row.Add(new KeyValuePair<Boat, SheetRect>(boat, new SheetRect(left, (float)y - 6 * SheetPerScreen, w, h)));
                left += w + 3 * SheetPerScreen;
            }
            return row;
        }

        /// <summary>The boat's shapes, in its own 100 by 48 box (y down): sails, hull, then deck structures.</summary>
        /// <summary>Full detail is the library's picture: taller sail tiers, a stern flag and gunports.</summary>
        public static void Shapes(Boat boat, bool full, out List<float[]> sails, out float[] hull, out List<float[]> lines, out List<float[]> ports)
        {
            var shape = Hulls[boat.Hull];
            float deck = shape.DeckY;
            sails = new List<float[]>();
            lines = new List<float[]>();
            foreach (var rig in boat.Rigs)
            {
                float[] sail = Sail(rig, deck);
                sails.Add(sail);
                if (rig.Type == "junk")
                    foreach (float f in new[] { 0.25f, 0.5f, 0.75f })
                        lines.Add(new[] { sail[0] + (sail[2] - sail[0]) * f, sail[1] + (sail[3] - sail[1]) * f, sail[6] + (sail[4] - sail[6]) * f, sail[7] + (sail[5] - sail[7]) * f });
                else if (rig.Type == "square")
                    for (int tier = 1; tier < rig.Tiers; tier++)
                    {
                        var lower = (float[])sail.Clone();
                        for (int i = 1; i < lower.Length; i += 2) lower[i] += (full ? 10 : 9) * tier;
                        sails.Add(lower);
                    }
                if (rig.Mast) lines.Add(new[] { rig.X, rig.Type == "lateen" ? rig.Top + (deck - rig.Top) * 0.48f : rig.Top, rig.X, deck });
            }
            hull = shape.Points;
            if (boat.Bowsprit) lines.Add(new[] { 86, deck, 99, deck - 8 });
            if (boat.SternFlag && full) lines.Add(new[] { 13, deck - 5, 13, 8, 23, 11, 13, 14 });
            ports = new List<float[]>();
            if (full)
                for (int i = 0; i < boat.Gunports; i++)
                    ports.Add(new[] { 23 + i * (55f / Math.Max(1, boat.Gunports - 1)), 32 });
            if (boat.Outriggers)
            {
                lines.Add(new float[] { 17, 40, 83, 42 });
                lines.Add(new float[] { 27, 36, 20, 44, 14, 45, 25, 43, 34, 36 });
                lines.Add(new float[] { 69, 36, 77, 44, 85, 45, 77, 42, 61, 36 });
            }
        }

        private static float[] Sail(Rig m, float deck)
        {
            float x = m.X, top = m.Top, size = m.Size, d = m.Direction;
            switch (m.Type)
            {
                case "lateen": return new[] { x + d * size * 0.65f, top, x - d * size * 0.5f, deck - 3, x + d * size * 0.45f, deck - 5 };
                case "gaff": return new[] { x, top + 5, x, deck - 2, x + d * size, deck - 4, x + d * size * 0.85f, top + 1 };
                case "lug": return new[] { x - d * size * 0.25f, top + 7, x - d * size * 0.22f, deck - 2, x + d * size * 0.85f, deck - 4, x + d * size * 0.65f, top };
                case "crab": return new[] { x, top + 2, x - size * 0.8f, deck - 3, x + size, deck - 5 };
                case "junk": return new[] { x, top + 2, x, deck - 2, x + d * size, deck - 5, x + d * size * 0.85f, top + 5 };
                case "staysail": return new[] { x, top + 3, x + d * size, deck - 2, x, deck - 4 };
                default: return new[] { x - size * 0.55f, top + 4, x + size * 0.55f, top + 4, x + size * 0.48f, top + 13, x - size * 0.48f, top + 13 };
            }
        }
    }
}
