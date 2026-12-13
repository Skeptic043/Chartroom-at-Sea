using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChartroomAtSea
{
    /// <summary>
    /// Stocks a chart in three capitals' navigation shops, beside their own maps. Each spot gets a native
    /// ShopItemSpawner, as the shop's maps have, so the game prices it (the ocean chart's value, at the maps'
    /// price multiplier of 1), hides it at night, sells it through the shopkeeper and restocks it after a sale.
    /// Spots are on each island's scenery, so they follow the island wherever it is (Scrambled Seas included).
    /// </summary>
    internal static class ChartShops
    {
        private sealed class Spot
        {
            public int Island;
            public Vector3 Position, Rotation;
        }

        // Placed and nudged in game with shop markers (Fort Aestrin updated 2026-12-12), on the counters beside each shop's maps.
        private static readonly Spot[] Spots =
        {
            new Spot { Island = 15, Position = new Vector3(-76.13f, 2.50f, 44.73f), Rotation = new Vector3(11.9f, 186.8f, 359.1f) }, // Fort Aestrin
            new Spot { Island = 9, Position = new Vector3(-89.33f, 3.99f, -543.24f), Rotation = new Vector3(0f, 225.1f, 0f) },  // Dragon Cliffs
            new Spot { Island = 1, Position = new Vector3(1525.33f, 6.24f, -384.03f), Rotation = new Vector3(10f, 234.8f, 359.6f) }, // Gold Rock City
        };

        private const string SpawnerName = "sea chart spawner";

        public static void Install()
        {
            // An island's scenery arrives with its own scene, so each loaded scene is checked once.
            SceneManager.sceneLoaded += (scene, mode) =>
            {
                try { StockLoaded(); }
                catch (System.Exception error) { Plugin.Log.LogError(error); }
            };
        }

        /// <summary>Adds the spawners missing from loaded scenery. Also run once the item directory is ready.</summary>
        public static void StockLoaded()
        {
            var template = PrefabsDirectory.instance && PrefabsDirectory.instance.directory != null
                && PrefabsDirectory.instance.directory.Length > ParchmentTemplate.ItemIndex
                ? PrefabsDirectory.instance.directory[ParchmentTemplate.ItemIndex] : null;
            if (!template) return;
            foreach (var scenery in Object.FindObjectsOfType<IslandSceneryScene>())
                foreach (var spot in Spots)
                    if (spot.Island == scenery.parentIslandIndex && !scenery.transform.Find(SpawnerName))
                        AddSpawner(scenery.transform, spot, template);
        }

        private static void AddSpawner(Transform scenery, Spot spot, GameObject template)
        {
            var go = new GameObject(SpawnerName);
            go.SetActive(false); // set up before the spawner wakes
            go.transform.SetParent(scenery, false);
            go.transform.localPosition = spot.Position;
            go.transform.localRotation = Quaternion.Euler(spot.Rotation);
            // The game keeps a lying item at local scale 1, so under scaled scenery (Gold Rock City's is 0.5) the
            // chart would shrink with it. Undo the scenery's scale so the stocked chart is full size.
            Vector3 s = scenery.lossyScale;
            go.transform.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);
            var spawner = go.AddComponent<ShopItemSpawner>(); // brings the hidden renderer it requires
            spawner.itemPrefab = template;
            spawner.priceMult = 1f;
            spawner.availableAtNight = false;
            go.SetActive(true);
        }
    }
}
