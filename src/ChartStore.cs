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
        // How large each parchment lies or hangs: the paper's own, so it is kept here rather than in the chart, which
        // desktop Chartroom shares.
        private readonly Dictionary<int, float> sizes = new Dictionary<int, float>();

        /// <summary>The paper sizes a parchment can take, as multiples of its normal size.</summary>
        public static readonly float[] Sizes = { 1f, 2f, 3f, 4f, 5f };

        public float Size(int item) => sizes.TryGetValue(item, out float size) ? size : 1f;

        public void SetSize(int item, float size)
        {
            if (item <= 0) return;
            if (size == 1f) sizes.Remove(item);
            else sizes[item] = size;
        }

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
            sizes.Clear();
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
                    var chart = ChartData.FromJson(record.Obj("chart"));
                    // In the game clock's miles from the start, so whatever is added before the check is too.
                    chart.FollowClock();
                    charts[item.Value] = chart;
                    if (record.Bool("sync") == true) synced.Add(item.Value);
                    double? size = record.Num("size");
                    if (size != null) SetSize(item.Value, Math.Max(Sizes[0], Math.Min(Sizes[Sizes.Length - 1], (float)size.Value)));
                }
                return null;
            }
            catch (Exception error)
            {
                charts.Clear();
                synced.Clear();
                sizes.Clear();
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
                if (sizes.TryGetValue(id, out float size)) entry["size"] = (double)size;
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

        /// <summary>Gives a new parchment a ready-made chart, such as a found one.</summary>
        public void Set(int item, ChartData chart)
        {
            if (item > 0 && chart != null) charts[item] = chart;
        }

        /// <summary>
        /// Forgets the charts of items the game no longer has (sold, broken, or found at sea and left behind), so
        /// they are not saved. <paramref name="items"/> is every item the game is about to save.
        /// </summary>
        public int Prune(ICollection<int> items)
        {
            if (items == null || items.Count == 0) return 0;
            int removed = 0;
            foreach (int id in new List<int>(charts.Keys))
            {
                if (items.Contains(id)) continue;
                charts.Remove(id);
                synced.Remove(id);
                sizes.Remove(id);
                removed++;
            }
            return removed;
        }

        public ChartData GetOrCreate(int item)
        {
            if (item <= 0) return null;
            if (!charts.TryGetValue(item, out var chart)) charts[item] = chart = new ChartData();
            return chart;
        }
    }
}
