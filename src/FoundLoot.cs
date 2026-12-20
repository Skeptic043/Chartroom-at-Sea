using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using UnityEngine;

namespace ChartroomAtSea
{
    /// <summary>
    /// Charts found at sea: in a bottle among Message in a Bottle's shipwrecks, and beside the book in Books &amp;
    /// Paints' castaway barrels. Both mods are optional; each is joined through its own loot API when it is there.
    /// A found chart is an ordinary sea chart, filled in with a premade chart or one from the Found folder.
    /// </summary>
    internal static class FoundLoot
    {
        public const string WrecksId = "vikingdmike.treasurehunt", BarrelsId = "vikingdmike.booksandpaints";
        private const string LootId = Plugin.Guid + ".foundchart";

        private static readonly (string Folder, string Label, string Description)[] PremadeTypes =
        {
            ("sailors", "Sailor charts", "Pre-drawn sailor's charts with routes, finds and searches."),
            ("surveys", "Regional surveys", "Anchorages, hazards, winds and measured distances."),
            ("trades", "Trade routes", "Merchant routes with bearings and dead reckoning."),
            ("voyages", "Voyage logs", "Logged passages with thinned tracks and notes."),
            ("other-worlds", "Unknown lands", "Charts of lands not in Sailwind, drawn coastline only.")
        };

        private static ConfigEntry<int> Chance;
        private static ConfigEntry<bool> Premade, Custom;
        private static readonly Dictionary<string, ConfigEntry<bool>> TypeToggles = new Dictionary<string, ConfigEntry<bool>>();
        internal static readonly FoundBag Bag = new FoundBag();
        private static readonly System.Random Random = new System.Random();
        private static List<FoundChartFiles.Entry> premade;
        private static readonly HashSet<string> Unreadable = new HashSet<string>();

        public static string Folder => Path.Combine(Paths.ConfigPath, "ChartroomAtSea", "Found");

        public static void Install(ConfigFile config)
        {
            Chance = config.Bind("Found charts", "Chance", 50, new ConfigDescription(
                "Chance in percent that a Message in a Bottle shipwreck brings a chart in a bottle, and that a Books & Paints castaway barrel holds a chart.",
                new AcceptableValueRange<int>(0, 100), new ConfigurationManagerAttributes { Order = 10 }));
            Premade = config.Bind("Found charts", "Premade charts", true, new ConfigDescription(
                "Charts that come with Chartroom at Sea can be found.", null, new ConfigurationManagerAttributes { Order = 9 }));
            Custom = config.Bind("Found charts", "Custom charts", true, new ConfigDescription(
                "Charts in BepInEx/config/ChartroomAtSea/Found can be found. Editable PNGs and JSON files from either Chartroom work.",
                null, new ConfigurationManagerAttributes { Order = 8 }));
            for (int i = 0; i < PremadeTypes.Length; i++)
            {
                var type = PremadeTypes[i];
                TypeToggles[type.Folder] = config.Bind("Found charts", type.Label, true, new ConfigDescription(
                    type.Description, null, new ConfigurationManagerAttributes { Order = 7 - i }));
            }
            try { Directory.CreateDirectory(Folder); }
            catch (Exception error) { Plugin.Log.LogWarning("The Found folder could not be made: " + error.Message); }
            Join(JoinWrecks);
            Join(JoinBarrels);
        }

        public static void Load(IDictionary<string, string> modData)
        {
            string text = null;
            modData?.TryGetValue(FoundBag.Key, out text);
            string error = Bag.Load(text);
            if (error != null) Plugin.Log.LogWarning("The found chart order in this save could not be read (" + error + "), so a new one starts.");
        }

        private static void Join(Action join)
        {
            try { join(); }
            catch (Exception error) { Plugin.Log.LogError("Found charts could not join another mod: " + error); }
        }

        private static bool TypeAllowed(string key)
        {
            if (!key.StartsWith("premade:", StringComparison.Ordinal)) return true;
            int slash = key.IndexOf('/', 8);
            if (slash < 0) return true;
            string folder = key.Substring(8, slash - 8);
            return !TypeToggles.TryGetValue(folder, out var toggle) || toggle.Value;
        }

        /// <summary>
        /// The loot chance the other mods ask for, on every wreck and barrel: none while there is nothing to find.
        /// Only checks that something is there; the files are read when a chart is actually found.
        /// </summary>
        private static float LootChance()
        {
            if (Chance.Value <= 0) return 0f;
            bool any = Premade.Value && PremadeCharts().Exists(entry => TypeAllowed(entry.Key));
            if (!any && Custom.Value && Directory.Exists(Folder))
                foreach (string path in Directory.GetFiles(Folder))
                {
                    string extension = Path.GetExtension(path).ToLowerInvariant();
                    if (extension == ".png" || extension == ".json") { any = true; break; }
                }
            return any ? Chance.Value / 100f : 0f;
        }

        private static List<FoundChartFiles.Entry> Available()
        {
            var entries = new List<FoundChartFiles.Entry>();
            if (Premade.Value) entries.AddRange(PremadeCharts().FindAll(entry => TypeAllowed(entry.Key)));
            if (!Custom.Value || !Directory.Exists(Folder)) return entries;
            foreach (string path in Directory.GetFiles(Folder))
            {
                string extension = Path.GetExtension(path).ToLowerInvariant();
                if (extension != ".png" && extension != ".json") continue;
                try
                {
                    if (new FileInfo(path).Length > ExchangePng.Limit) throw new InvalidDataException("File too large.");
                    entries.AddRange(FoundChartFiles.Read("custom:" + Path.GetFileName(path), File.ReadAllBytes(path)));
                }
                catch (Exception error)
                {
                    if (Unreadable.Add(path)) Plugin.Log.LogWarning("Found chart " + Path.GetFileName(path) + " could not be read: " + error.Message);
                }
            }
            return entries;
        }

        private static List<FoundChartFiles.Entry> PremadeCharts()
        {
            if (premade != null) return premade;
            premade = new List<FoundChartFiles.Entry>();
            var assembly = typeof(FoundLoot).Assembly;
            foreach (string name in assembly.GetManifestResourceNames())
            {
                if (!name.StartsWith("found/", StringComparison.Ordinal)) continue;
                try
                {
                    using (var stream = assembly.GetManifestResourceStream(name))
                    using (var memory = new MemoryStream())
                    {
                        stream.CopyTo(memory);
                        premade.AddRange(FoundChartFiles.Read("premade:" + name.Substring(6).Replace('\\', '/'), memory.ToArray()));
                    }
                }
                catch (Exception error) { Plugin.Log.LogError("Premade chart " + name + " could not be read: " + error.Message); }
            }
            return premade;
        }

        /// <summary>The next chart to find, or a blank chart when none can be found any more.</summary>
        public static ChartData Next()
        {
            List<FoundChartFiles.Entry> entries;
            try { entries = Available(); }
            catch (Exception error)
            {
                Plugin.Log.LogWarning("Found charts could not be listed: " + error.Message);
                return new ChartData();
            }
            var keys = entries.ConvertAll(entry => entry.Key);
            string key = Bag.Next(keys, Random.Next);
            var chosen = key == null ? null : entries[keys.IndexOf(key)];
            if (chosen == null) return new ChartData();
            try
            {
                Plugin.Log.LogInfo("Found chart: " + key);
                return chosen.Read();
            }
            catch (Exception error)
            {
                Plugin.Log.LogWarning("Found chart " + key + " could not be read: " + error.Message);
                return new ChartData();
            }
        }

        /// <summary>A sold sea chart holding the given chart, saved with the game and free to fall and float.</summary>
        public static ChartParchment SpawnChart(Vector3 position, Quaternion rotation, ChartData chart, bool rolled = true)
        {
            var template = Template(ParchmentTemplate.ItemIndex);
            if (!template) return null;
            var go = UnityEngine.Object.Instantiate(template, position, rotation);
            var item = go.GetComponent<ChartParchment>();
            item.sold = true;
            item.amount = rolled ? 1f : 0f;
            if (item.foldedMesh && item.unfoldedMesh)
                item.GetComponent<MeshFilter>().sharedMesh = rolled ? item.foldedMesh : item.unfoldedMesh;
            var saveable = go.GetComponent<SaveablePrefab>();
            saveable.RegisterToSave();
            Plugin.Store.Set(saveable.instanceId, chart);
            Plugin.Instance?.StartCoroutine(ReleaseAttachment(item));
            return item;
        }

        // ShipItem.LoadAfterDelay marks wallAttachment items attached on spawn, which freezes barrel charts in mid-air.
        private static IEnumerator ReleaseAttachment(ChartParchment item)
        {
            for (int i = 0; i < 10 && item && !item.itemRigidbodyC; i++)
                yield return null;
            yield return new WaitForEndOfFrame();
            if (item && item.itemRigidbodyC && !item.nailed) item.itemRigidbodyC.attached = false;
        }

        internal static GameObject Template(int index)
        {
            var slots = PrefabsDirectory.instance ? PrefabsDirectory.instance.directory : null;
            return slots != null && slots.Length > index ? slots[index] : null;
        }

        private static void JoinWrecks()
        {
            var api = Api(WrecksId, "MessageInABottle.Shipwrecks", typeof(Func<Vector3, Quaternion, ShipItem>));
            if (api == null) return;
            Func<float> chance = LootChance;
            Func<Vector3, Quaternion, ShipItem> spawn = ChartBottle.Spawn;
            api.Invoke(null, new object[] { LootId, chance, spawn });
            Plugin.Log.LogInfo("Charts in bottles can now be found among Message in a Bottle's shipwrecks.");
        }

        private static void JoinBarrels()
        {
            var api = Api(BarrelsId, "BooksAndPaints.CastawayBarrels", typeof(Func<Vector3, Quaternion, string>));
            if (api == null) return;
            Func<float> chance = LootChance;
            Func<Vector3, Quaternion, string> spawn = (position, rotation) => SpawnChart(position, rotation, Next()) ? "a sea chart" : null;
            api.Invoke(null, new object[] { LootId, chance, spawn });
            Plugin.Log.LogInfo("Charts can now be found in Books & Paints' castaway barrels.");
        }

        /// <summary>The mod's AddLoot(string, Func&lt;float&gt;, spawn), or null when it is not installed or has none.</summary>
        private static System.Reflection.MethodInfo Api(string guid, string typeName, Type spawnType)
        {
            if (!Chainloader.PluginInfos.TryGetValue(guid, out var info) || info.Instance == null) return null;
            var method = info.Instance.GetType().Assembly.GetType(typeName)?.GetMethod("AddLoot", new[] { typeof(string), typeof(Func<float>), spawnType });
            if (method == null) Plugin.Log.LogWarning(info.Metadata.Name + " is installed, but its loot API was not found, so no charts are found through it.");
            return method;
        }
    }
}
