using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;

namespace ChartroomAtSea
{
    /// <summary>
    /// What the Map menu reads from the running game: how far Scrambled Seas moved each island, and the islands Terra
    /// Incognita built. Both are read as Voyage Recorder reads them (see the research notes on Scrambled Seas island
    /// offsets and Terra Incognita's islands).
    /// </summary>
    internal static class GameWorld
    {
        private const string ScrambledSeasId = "com.nandbrew.scrambledseas", TerraIncognitaId = "com.terraincognita";
        private const string TerraPrefix = "terra incognita ";
        private const double MetresPerDegree = 9000;

        private static bool resolved;
        private static FieldInfo scrambleEnabled;
        private static PropertyInfo saveContainer;

        public static void Install()
        {
            ChartMap.ScrambledOffset = ScrambledOffset;
            ChartMap.TerraRoots = TerraRoots;
            ChartMap.BoatsAtIsland = BoatsForIsland;
        }

        private static readonly Dictionary<int, string[]> boatCache = new Dictionary<int, string[]>();
        private static float nextBoatScan;
        private static string cachedShuffleData;
        private static bool cachedIncludePurchased;

        public static void ClearBoatCache()
        {
            boatCache.Clear();
            nextBoatScan = 0f;
            cachedShuffleData = null;
        }

        /// <summary>Live catalog boat ids stationed at a registered game island (Ship Shuffle assignments first, then authored cleats).</summary>
        private static string[] BoatsForIsland(int islandNumber)
        {
            if (islandNumber <= 0) return new string[0];
            bool includePurchased = Plugin.MapIncludePurchasedBoats == null || Plugin.MapIncludePurchasedBoats.Value;
            string shuffleData = GameState.modData != null && GameState.modData.TryGetValue("ShipShuffle", out var raw) ? raw : null;
            float now = Time.realtimeSinceStartup;
            if (now >= nextBoatScan || includePurchased != cachedIncludePurchased || !string.Equals(shuffleData, cachedShuffleData, StringComparison.Ordinal))
            {
                RebuildBoatCache(shuffleData, includePurchased);
                nextBoatScan = now + 5f;
                cachedShuffleData = shuffleData;
                cachedIncludePurchased = includePurchased;
            }
            return boatCache.TryGetValue(islandNumber, out var list) ? list : new string[0];
        }

        private static readonly FieldInfo MooredToSpringField = AccessTools.Field(typeof(PickupableBoatMooringRope), "mooredToSpring");

        private static void RebuildBoatCache(string shuffleData, bool includePurchased)
        {
            boatCache.Clear();
            var sceneBoats = new List<(int Index, string Name, bool Purchased, int HomeIsland)>();
            var portIslands = new Dictionary<int, int>();
            if (Port.ports != null)
                foreach (var port in Port.ports)
                {
                    if (port == null) continue;
                    int isl = IslandOfPort(port);
                    if (isl > 0) portIslands[port.portIndex] = isl;
                }

            foreach (var boat in Resources.FindObjectsOfTypeAll<PurchasableBoat>())
            {
                if (boat == null || !boat.gameObject.scene.IsValid() || !boat.gameObject.scene.isLoaded || boat.isHouse) continue;
                string rawName = boat.gameObject.name;
                if (BoatCatalog.IsExcludedCompanion(rawName)) continue;
                // isPurchased() reads this same flag, but throws for a boat that has not been active yet.
                var saveable = boat.GetComponent<SaveableObject>();
                bool purchased = saveable != null && saveable.extraSetting;
                int index = saveable != null ? saveable.sceneIndex : -1;
                int moored = MooredIslandOf(boat);
                int authored = purchased ? -1 : AuthoredIslandOf(boat);
                int nearby = moored > 0 || authored > 0 ? -1 : NearbyIslandOf(boat);
                int homeIsland = ChartMap.ResolveBoatIsland(purchased, moored, authored, nearby);
                sceneBoats.Add((index, rawName, purchased, homeIsland));
            }

            foreach (var pair in ChartMap.BuildBoatMap(shuffleData, sceneBoats, portIdx => portIslands.TryGetValue(portIdx, out var isl) ? isl : -1, includePurchased))
                boatCache[pair.Key] = pair.Value;
        }

        private static int IslandOfPort(Port port)
        {
            if (port == null) return -1;
            var isl = port.GetComponentInParent<IslandHorizon>();
            if (isl != null && isl.islandIndex > 0) return isl.islandIndex;
            isl = port.island != null ? port.island.GetComponentInParent<IslandHorizon>() : null;
            return isl != null && isl.islandIndex > 0 ? isl.islandIndex : -1;
        }

        private static int IslandOfCleat(GPButtonDockMooring cleat)
        {
            if (cleat == null) return -1;
            var parentPort = cleat.GetComponentInParent<Port>();
            if (parentPort != null)
            {
                int portIsl = IslandOfPort(parentPort);
                if (portIsl > 0) return portIsl;
            }
            var isl = cleat.GetComponentInParent<IslandHorizon>();
            if (isl != null && isl.islandIndex > 0) return isl.islandIndex;
            return -1;
        }

        private static int MooredIslandOf(PurchasableBoat boat)
        {
            var ropes = boat.GetComponent<BoatMooringRopes>();
            if (ropes?.ropes == null) return -1;
            foreach (var rope in ropes.ropes)
            {
                if (rope == null || !rope.IsMoored()) continue;
                var spring = MooredToSpringField?.GetValue(rope) as SpringJoint;
                var cleat = spring != null ? spring.GetComponentInParent<GPButtonDockMooring>() : null;
                int isl = IslandOfCleat(cleat);
                if (isl > 0) return isl;
            }
            return -1;
        }

        private static int AuthoredIslandOf(PurchasableBoat boat)
        {
            var ropes = boat.GetComponent<BoatMooringRopes>();
            if (ropes == null) return -1;
            foreach (var mooring in new[] { ropes.mooringFront, ropes.mooringBack })
            {
                if (mooring == null) continue;
                var isl = mooring.GetComponentInParent<IslandHorizon>();
                if (isl != null && isl.islandIndex > 0) return isl.islandIndex;
            }
            return -1;
        }

        private static int NearbyIslandOf(PurchasableBoat boat)
        {
            if (Refs.islands == null) return -1;
            int best = -1;
            float bestDist = 750f;
            Vector3 pos = boat.transform.position;
            for (int i = 1; i < Refs.islands.Length; i++)
            {
                Transform root = Refs.islands[i];
                if (root == null) continue;
                float dist = Vector3.Distance(pos, root.position);
                if (dist < bestDist) { bestDist = dist; best = i; }
            }
            return best;
        }

        private static void Resolve()
        {
            if (resolved) return;
            resolved = true;
            if (!Chainloader.PluginInfos.TryGetValue(ScrambledSeasId, out var info) || info.Instance == null) return;
            Type main = info.Instance.GetType().Assembly.GetType("ScrambledSeas.Main");
            scrambleEnabled = main?.GetField("pluginEnabled", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            saveContainer = main?.GetProperty("saveContainer", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            if (scrambleEnabled == null || saveContainer == null)
                Plugin.Log.LogWarning("Scrambled Seas was found, but not where it keeps its island moves, so the Map menu shows the islands where the game first puts them.");
        }

        // A missing plugin or a disabled scramble means vanilla. Unreadable save data is inconclusive.
        private static bool TryOffsets(out Vector3[] offsets)
        {
            offsets = null;
            if (!Chainloader.PluginInfos.ContainsKey(ScrambledSeasId)) return true;
            Resolve();
            if (!(scrambleEnabled?.GetValue(null) is bool on)) return false;
            if (!on) return true;
            object container = saveContainer?.GetValue(null, null);
            offsets = container?.GetType().GetProperty("islandOffsets")?.GetValue(container, null) as Vector3[];
            return offsets != null && offsets.Length > 0;
        }

        // Game Link uses the same east/north metre pairs as a Voyage Recorder session.
        public static Dictionary<string, object> MapLayout()
        {
            if (!TryOffsets(out var offsets)) return null;
            if (offsets == null) return new Dictionary<string, object> { ["kind"] = "vanilla" };
            var pairs = new List<object>(2 * offsets.Length);
            foreach (var offset in offsets)
            {
                pairs.Add((double)offset.x);
                pairs.Add((double)offset.z);
            }
            return new Dictionary<string, object> { ["kind"] = "scrambled", ["islandOffsets"] = pairs };
        }

        /// <summary>Scrambled Seas moves game island n by islandOffsets[n - 1], in metres east (x) and north (z).</summary>
        private static GeoPoint? ScrambledOffset(int number)
        {
            if (!TryOffsets(out var offsets) || offsets == null) return new GeoPoint(0, 0);
            if (number - 1 >= offsets.Length) return null; // not in this scrambled world
            var offset = offsets[number - 1];
            return new GeoPoint(offset.z / MetresPerDegree, offset.x / MetresPerDegree);
        }

        /// <summary>
        /// Terra Incognita's islands stand on the island tracker with island number 0, under roots named
        /// "terra incognita Type (origin) #n"; their rotated terrain names the outline and its quarter turn.
        /// </summary>
        private static List<ChartMap.TerraRoot> TerraRoots()
        {
            var roots = new List<ChartMap.TerraRoot>();
            if (!Chainloader.PluginInfos.ContainsKey(TerraIncognitaId) || IslandDistanceTracker.instance == null || FloatingOriginManager.instance == null) return roots;
            foreach (IslandHorizon island in IslandDistanceTracker.instance.islands)
            {
                if (island == null || island.islandIndex != 0 || !island.name.StartsWith(TerraPrefix, StringComparison.Ordinal)) continue;
                // An island's outline and turn never change, so its terrain is read once; only where it stands is read each time.
                if (!terraOutlines.TryGetValue(island, out var root)) terraOutlines[island] = root = TerraOutline(island);
                if (root == null) continue;
                Vector3 globe = FloatingOriginManager.instance.GetGlobeCoords(island.transform);
                roots.Add(new ChartMap.TerraRoot { Name = root.Name, Prefab = root.Prefab, Yaw = root.Yaw, Lon = globe.x, Lat = globe.z });
            }
            return roots;
        }

        private static readonly Dictionary<IslandHorizon, ChartMap.TerraRoot> terraOutlines = new Dictionary<IslandHorizon, ChartMap.TerraRoot>();

        private static ChartMap.TerraRoot TerraOutline(IslandHorizon island)
        {
            var data = island.GetComponentInChildren<Terrain>(true)?.terrainData;
            if (data == null) return null;
            const string suffix = "_terrain rot";
            int split = data.name.LastIndexOf(suffix, StringComparison.Ordinal);
            if (split <= 0 || !int.TryParse(data.name.Substring(split + suffix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out int yaw)) return null;
            return new ChartMap.TerraRoot { Name = island.name, Prefab = data.name.Substring(0, split), Yaw = yaw };
        }
    }
}
