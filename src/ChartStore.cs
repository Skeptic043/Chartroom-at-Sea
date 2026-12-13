using System;
using System.Collections.Generic;

namespace ChartroomAtSea
{
    /// <summary>
    /// Every parchment's chart in the current game, keyed by the parchment's native instance ID. It lives in the
    /// game's own mod data, so a chart is saved and rolled back with the save like a native chart.
    /// </summary>
    internal sealed class ChartStore
    {
        public const string Key = "Skeptic043.ChartroomAtSea.v1";
        private const int Version = 1;

        private readonly Dictionary<int, ChartData> charts = new Dictionary<int, ChartData>();
        private readonly HashSet<int> synced = new HashSet<int>();

        /// <summary>Persistent save identity so parchments from different saves never collide in desktop Chartroom.</summary>
        public string GameId { get; private set; } = NewGameId();

        /// <summary>False when the saved data could not be read: it is then left exactly as it was.</summary>
        public bool Writable { get; private set; } = true;

        public int Count => charts.Count;
        public IEnumerable<ChartData> All => charts.Values;
        public IEnumerable<KeyValuePair<int, ChartData>> Entries => charts;

        public string ChartKey(int item) => "game:" + GameId + ":" + item;
        public bool IsSynced(int item) => synced.Contains(item);

        public void SetSynced(int item, bool enabled)
        {
            if (item <= 0) return;
            if (enabled) synced.Add(item);
            else synced.Remove(item);
        }

        private static string NewGameId() => Guid.NewGuid().ToString("D");

        /// <summary>Reads the saved text. Null means the save has no charts yet. Returns an error, or null.</summary>
        public string Load(string text)
        {
            charts.Clear();
            synced.Clear();
            GameId = NewGameId();
            Writable = true;
            if (string.IsNullOrEmpty(text)) return null;
            try
            {
                var root = SimpleJson.ParseObject(text) ?? throw new FormatException("not a JSON object");
                int version = root.Int("version") ?? 0;
                if (version != Version) throw new FormatException("unknown version " + version);
                string savedGameId = root.Str("gameId");
                if (!string.IsNullOrEmpty(savedGameId)) GameId = savedGameId;
                foreach (var entry in root.Arr("charts") ?? new List<object>())
                {
                    if (!(entry is Dictionary<string, object> record)) continue;
                    int? item = record.Int("item");
                    if (item == null || item.Value <= 0) continue;
                    charts[item.Value] = ChartData.FromJson(record.Obj("chart"));
                    if (record.Bool("sync") == true) synced.Add(item.Value);
                }
                return null;
            }
            catch (Exception error)
            {
                charts.Clear();
                synced.Clear();
                Writable = false;
                return error.Message;
            }
        }

        public string Serialize()
        {
            var list = new List<object>();
            var ids = new List<int>(charts.Keys);
            ids.Sort();
            foreach (int id in ids)
            {
                var entry = new Dictionary<string, object> { ["item"] = id, ["chart"] = charts[id].ToJson() };
                if (synced.Contains(id)) entry["sync"] = true;
                list.Add(entry);
            }
            return SimpleJson.Stringify(new Dictionary<string, object>
            {
                ["version"] = Version,
                ["gameId"] = GameId,
                ["charts"] = list
            });
        }

        /// <summary>Writes the charts into the game's mod data, as the game is about to save it.</summary>
        public void WriteTo(IDictionary<string, string> modData)
        {
            if (modData == null || !Writable) return;
            if (charts.Count == 0) modData.Remove(Key);
            else modData[Key] = Serialize();
        }

        public ChartData Get(int item) => charts.TryGetValue(item, out var chart) ? chart : null;

        public ChartData GetOrCreate(int item)
        {
            if (item <= 0) return null;
            if (!charts.TryGetValue(item, out var chart)) charts[item] = chart = new ChartData();
            return chart;
        }
    }
}
