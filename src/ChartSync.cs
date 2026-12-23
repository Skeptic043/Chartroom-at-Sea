using System;
using System.Collections.Generic;

namespace ChartroomAtSea
{
    /// <summary>
    /// Pure-data sync protocol matching desktop Sailwind Chartroom's src/sync.mjs.
    /// Decoupled from WebSocket transport so both DesktopSync (Phase 2) and any future in-game LAN host share it.
    /// </summary>
    internal static class ChartSync
    {
        public static readonly string[] ItemLists =
        {
            "features", "savedRoutes", "track", "measures", "winds", "searches",
            "segments", "drPositions", "notes", "imageAssets", "artwork", "strokes",
            "comparisons", "navigatorFixes", "navigatorTrack"
        };

        public static readonly string[] SetLists = { "visits", "dismissedNotes", "dismissedFixes" };

        public static readonly string[] ChartFields =
        {
            "name", "seed", "circumnavigation", "speedKn", "measureSpeedKn",
            "clockPercent", "drPercent", "route", "recording", "equipment",
            "compareStartId", "scramble"
        };

        internal sealed class ChartShadow
        {
            public readonly Dictionary<string, Dictionary<string, string>> Items = new Dictionary<string, Dictionary<string, string>>();
            public readonly Dictionary<string, HashSet<string>> Sets = new Dictionary<string, HashSet<string>>();
            public readonly Dictionary<string, string> Fields = new Dictionary<string, string>();
            public int Version;
        }

        public static ChartShadow CreateShadow(ChartData chart) => CreateShadow(chart.ToJson(), chart.SyncVersion);

        private static ChartShadow CreateShadow(Dictionary<string, object> json, int version)
        {
            var shadow = new ChartShadow { Version = version };
            foreach (string list in ItemLists)
            {
                var map = new Dictionary<string, string>();
                foreach (var item in ReadObjects(json, list))
                {
                    string id = item.Str("id");
                    if (!string.IsNullOrEmpty(id)) map[id] = SimpleJson.Stringify(item);
                }
                shadow.Items[list] = map;
            }
            foreach (string list in SetLists)
            {
                var set = new HashSet<string>();
                foreach (var entry in json.Arr(list) ?? new List<object>())
                    set.Add(SetKey(list, entry));
                shadow.Sets[list] = set;
            }
            foreach (string field in ChartFields)
            {
                json.TryGetValue(field, out var val);
                shadow.Fields[field] = SimpleJson.Stringify(val);
            }
            return shadow;
        }

        /// <summary>The shadow after taking desktop's ops (see <see cref="ShadowAfterDesktop(ChartData, object)"/>).</summary>
        public static ChartShadow ShadowAfterDesktop(ChartData chart, List<object> ops)
        {
            object clock = null;
            foreach (var entry in ops ?? new List<object>())
                if (entry is Dictionary<string, object> op && op.Str("op") == "field" && op.Str("key") == "clockPercent")
                    op.TryGetValue("value", out clock);
            return ShadowAfterDesktop(chart, clock);
        }

        /// <summary>Take the chosen edits, keeping the parchment's local settings and measuring in the game's miles.</summary>
        public static ChartShadow TakeDesktopCopy(ChartData chart, Dictionary<string, object> desktopChart)
        {
            // An absent collection is not a request to erase all of its items.
            if (desktopChart?.Arr("route") == null) return null;
            // A desktop from before the navigator's track leaves it out, so the parchment keeps its own.
            if (!desktopChart.ContainsKey("navigatorTrack"))
                desktopChart = new Dictionary<string, object>(desktopChart) { ["navigatorTrack"] = chart.ToJson().Arr("navigatorTrack") };
            foreach (string key in ItemLists) if (desktopChart.Arr(key) == null) return null;
            foreach (string key in SetLists) if (desktopChart.Arr(key) == null) return null;
            var content = chart.ToJson();
            foreach (var keys in new[] { ItemLists, SetLists, ChartFields })
                foreach (string key in keys)
                {
                    if (desktopChart.TryGetValue(key, out var value) && value != null) content[key] = value;
                    else content.Remove(key);
                }
            var chosen = ChartData.FromJson(content);
            chosen.FollowClock(all: true);
            var parsed = chosen.ToJson();
            foreach (string key in ItemLists)
                if (parsed.Arr(key)?.Count != desktopChart.Arr(key).Count) return null;
            if (chosen.Route.Count != desktopChart.Arr("route").Count) return null;
            chart.ReplaceSyncedContent(chosen);

            // Send only normalization and clock corrections back to the chosen desktop copy.
            var shadow = CreateShadow(desktopChart, chart.SyncVersion - 1);
            // A field the game leaves out (an unnamed parchment's name, defaults) is not sent as empty: desktop would
            // read an empty name as "Uncharted Sea" and find the chart differs again next time.
            var json = chart.ToJson();
            foreach (string field in ChartFields)
                if (!json.ContainsKey(field)) shadow.Fields[field] = SimpleJson.Stringify(null);
            return shadow;
        }

        /// <summary>
        /// The game owns the clock (TimeScale sets it), so a clockPercent desktop sends is never taken. The shadow keeps
        /// desktop's value instead, so the next Diff sends the game's back and desktop counts the same miles.
        /// </summary>
        private static ChartShadow ShadowAfterDesktop(ChartData chart, object desktopClock)
        {
            var shadow = CreateShadow(chart);
            string sent = SimpleJson.Stringify(desktopClock);
            if (desktopClock != null && sent != shadow.Fields["clockPercent"])
            {
                shadow.Fields["clockPercent"] = sent;
                shadow.Version = chart.SyncVersion - 1;
            }
            return shadow;
        }

        /// <summary>Diffs <paramref name="chart"/> against <paramref name="shadow"/>, returning desktop-compatible ops and updating the shadow.</summary>
        public static List<object> Diff(ChartShadow shadow, string chartId, ChartData chart)
        {
            var json = chart.ToJson();
            var ops = new List<object>();

            foreach (string list in ItemLists)
            {
                var before = shadow.Items[list];
                var after = new Dictionary<string, string>();
                var items = ReadObjects(json, list);
                string prevId = null;
                foreach (var item in items)
                {
                    string id = item.Str("id");
                    if (string.IsNullOrEmpty(id)) continue;
                    string now = SimpleJson.Stringify(item);
                    after[id] = now;
                    if (!before.TryGetValue(id, out string was))
                    {
                        ops.Add(new Dictionary<string, object>
                        {
                            ["op"] = "put",
                            ["chartId"] = chartId,
                            ["list"] = list,
                            ["item"] = SimpleJson.Parse(now),
                            ["base"] = null,
                            ["after"] = prevId
                        });
                    }
                    else if (was != now)
                    {
                        ops.Add(new Dictionary<string, object>
                        {
                            ["op"] = "put",
                            ["chartId"] = chartId,
                            ["list"] = list,
                            ["item"] = SimpleJson.Parse(now),
                            ["base"] = SimpleJson.Parse(was)
                        });
                    }
                    prevId = id;
                }
                foreach (var pair in before)
                {
                    if (after.ContainsKey(pair.Key)) continue;
                    ops.Add(new Dictionary<string, object>
                    {
                        ["op"] = "remove",
                        ["chartId"] = chartId,
                        ["list"] = list,
                        ["id"] = pair.Key,
                        ["base"] = SimpleJson.Parse(pair.Value)
                    });
                }
                shadow.Items[list] = after;
            }

            foreach (string list in SetLists)
            {
                var known = shadow.Sets[list];
                var added = new List<object>();
                foreach (var entry in json.Arr(list) ?? new List<object>())
                {
                    string key = SetKey(list, entry);
                    if (known.Add(key)) added.Add(entry);
                }
                if (added.Count > 0)
                {
                    ops.Add(new Dictionary<string, object>
                    {
                        ["op"] = "add",
                        ["chartId"] = chartId,
                        ["list"] = list,
                        ["values"] = added
                    });
                }
            }

            foreach (string field in ChartFields)
            {
                json.TryGetValue(field, out var val);
                string now = SimpleJson.Stringify(val);
                if (shadow.Fields.TryGetValue(field, out string was) && was == now) continue;
                ops.Add(new Dictionary<string, object>
                {
                    ["op"] = "field",
                    ["chartId"] = chartId,
                    ["key"] = field,
                    ["value"] = SimpleJson.Parse(now),
                    ["base"] = was != null ? SimpleJson.Parse(was) : null
                });
                shadow.Fields[field] = now;
            }

            shadow.Version = chart.SyncVersion;
            return ops;
        }

        /// <summary>Builds a chart JSON payload for desktop, omitting PNG bytes for asset IDs desktop already has.</summary>
        public static Dictionary<string, object> BuildChartPayload(ChartData chart, HashSet<string> knownAssetIds)
        {
            var json = chart.ToJson();
            if (knownAssetIds == null || knownAssetIds.Count == 0) return json;
            var assets = json.Arr("imageAssets");
            if (assets == null) return json;
            foreach (var entry in assets)
            {
                if (entry is Dictionary<string, object> asset && knownAssetIds.Contains(asset.Str("id") ?? ""))
                    asset["png"] = "";
            }
            return json;
        }

        /// <summary>Applies incoming desktop/phone ops to <paramref name="chart"/> without disturbing local view/layers or undo history.</summary>
        public static bool ApplyOps(ChartData chart, List<object> ops)
        {
            if (chart == null || ops == null || ops.Count == 0) return false;
            var json = chart.ToJson();
            if (!ApplyOpsToJson(json, ops)) return false;
            var updated = ChartData.FromJson(json);
            updated.PreserveReadings(chart.Track);
            chart.CopySyncedFrom(updated);
            chart.ApplyExternalOpsToHistory(ops);
            return true;
        }

        internal static bool ApplyOpsToJson(Dictionary<string, object> json, List<object> ops)
        {
            bool changed = false;
            var deferredAssetRemovals = new List<Dictionary<string, object>>();
            foreach (var entry in ops)
            {
                if (!(entry is Dictionary<string, object> op)) continue;
                string kind = op.Str("op");
                if (kind == "remove" && op.Str("list") == "imageAssets")
                {
                    deferredAssetRemovals.Add(op);
                    continue;
                }
                if (ApplySingleOp(json, op)) changed = true;
            }
            foreach (var op in deferredAssetRemovals)
            {
                if (ApplySingleOp(json, op)) changed = true;
            }
            return changed;
        }

        private static bool ApplySingleOp(Dictionary<string, object> json, Dictionary<string, object> op)
        {
            string kind = op.Str("op");
            if (kind == "put")
            {
                string list = op.Str("list");
                if (Array.IndexOf(ItemLists, list) < 0) return false;
                var item = op.Obj("item");
                string id = item?.Str("id");
                if (item == null || string.IsNullOrEmpty(id)) return false;
                var arr = EnsureList(json, list);
                int existing = FindById(arr, id);
                if (existing >= 0)
                {
                    arr[existing] = item;
                }
                else
                {
                    string afterId = op.Str("after");
                    int afterIndex = string.IsNullOrEmpty(afterId) ? -1 : FindById(arr, afterId);
                    if (afterIndex >= 0) arr.Insert(afterIndex + 1, item);
                    else arr.Add(item);
                }
                return true;
            }
            if (kind == "remove")
            {
                string list = op.Str("list");
                string id = op.Str("id");
                if (Array.IndexOf(ItemLists, list) < 0 || string.IsNullOrEmpty(id)) return false;
                var arr = EnsureList(json, list);
                int index = FindById(arr, id);
                if (index < 0) return false;
                arr.RemoveAt(index);
                return true;
            }
            if (kind == "add")
            {
                string list = op.Str("list");
                if (Array.IndexOf(SetLists, list) < 0) return false;
                var values = op.Arr("values");
                if (values == null || values.Count == 0) return false;
                var arr = EnsureList(json, list);
                var existing = new HashSet<string>();
                foreach (var entry in arr) existing.Add(SetKey(list, entry));
                bool added = false;
                foreach (var val in values)
                {
                    if (existing.Add(SetKey(list, val))) { arr.Add(val); added = true; }
                }
                return added;
            }
            if (kind == "field")
            {
                string key = op.Str("key");
                if (Array.IndexOf(ChartFields, key) < 0) return false;
                op.TryGetValue("value", out var val);
                if (val == null) json.Remove(key);
                else json[key] = val;
                return true;
            }
            return false;
        }

        private static List<Dictionary<string, object>> ReadObjects(Dictionary<string, object> json, string key)
        {
            var result = new List<Dictionary<string, object>>();
            foreach (var entry in json.Arr(key) ?? new List<object>())
                if (entry is Dictionary<string, object> obj) result.Add(obj);
            return result;
        }

        private static List<object> EnsureList(Dictionary<string, object> json, string key)
        {
            if (json.TryGetValue(key, out var raw) && raw is List<object> list) return list;
            var created = new List<object>();
            json[key] = created;
            return created;
        }

        private static int FindById(List<object> list, string id)
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i] is Dictionary<string, object> obj && obj.Str("id") == id) return i;
            return -1;
        }

        private static string SetKey(string list, object entry)
        {
            if (list == "visits" && entry is Dictionary<string, object> obj)
                return (obj.Str("island") ?? "") + "|" + (obj.Str("day") ?? "") + "|" + (obj.Str("hour") ?? "");
            return SimpleJson.Stringify(entry);
        }
    }
}
