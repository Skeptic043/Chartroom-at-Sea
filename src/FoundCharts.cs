using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace ChartroomAtSea
{
    /// <summary>
    /// The order found charts turn up in, kept with each save: every chart once, in a random order, before any comes
    /// again. A chart added mid-round (a new file in the Found folder, or a kind turned back on) joins the current
    /// round at a random place; one switched off is skipped. A new round never starts with the chart found last.
    /// </summary>
    internal sealed class FoundBag
    {
        public const string Key = "Skeptic043.ChartroomAtSea.found.v1";

        private List<string> left = new List<string>();
        private readonly HashSet<string> taken = new HashSet<string>();
        private string last;

        /// <summary>The next chart from those available, or null when there are none. roll(n) gives 0..n-1.</summary>
        public string Next(IList<string> available, Func<int, int> roll)
        {
            if (available == null || available.Count == 0) return null;
            var open = new HashSet<string>(available);
            left.RemoveAll(key => !open.Contains(key));
            foreach (string key in available)
                if (!taken.Contains(key) && !left.Contains(key)) left.Insert(roll(left.Count + 1), key);
            if (left.Count == 0)
            {
                taken.Clear();
                left = new List<string>(open);
                for (int i = left.Count - 1; i > 0; i--)
                {
                    int j = roll(i + 1);
                    (left[i], left[j]) = (left[j], left[i]);
                }
                if (left.Count > 1 && left[0] == last)
                {
                    int j = 1 + roll(left.Count - 1);
                    (left[0], left[j]) = (left[j], left[0]);
                }
            }
            string next = left[0];
            left.RemoveAt(0);
            taken.Add(next);
            last = next;
            return next;
        }

        /// <summary>Reads the saved order. Returns an error, or null; on an error a new round starts.</summary>
        public string Load(string text)
        {
            left = new List<string>();
            taken.Clear();
            last = null;
            if (string.IsNullOrEmpty(text)) return null;
            try
            {
                var root = SimpleJson.ParseObject(text);
                foreach (var key in root?.Arr("left") ?? new List<object>()) if (key is string s) left.Add(s);
                foreach (var key in root?.Arr("taken") ?? new List<object>()) if (key is string s) taken.Add(s);
                last = root?.Str("last");
                return null;
            }
            catch (Exception error)
            {
                left.Clear();
                taken.Clear();
                return error.Message;
            }
        }

        public string Serialize() => SimpleJson.Stringify(new Dictionary<string, object>
        {
            ["left"] = new List<object>(left),
            ["taken"] = new List<object>(taken),
            ["last"] = last
        });

        public void WriteTo(IDictionary<string, string> modData)
        {
            if (modData == null) return;
            if (left.Count == 0 && taken.Count == 0) modData.Remove(Key);
            else modData[Key] = Serialize();
        }
    }

    /// <summary>
    /// Reads the charts in a found chart file: an editable PNG or JSON file from either Chartroom, or a desktop
    /// Chartroom export, which can hold several charts. Each chart has a key that stays the same for the same file.
    /// </summary>
    internal static class FoundChartFiles
    {
        public sealed class Entry
        {
            public string Key;
            public Dictionary<string, object> Portable;
            public ChartData Read() => ChartData.ReadPortable(Portable, false);
        }

        public static List<Entry> Read(string keyPrefix, byte[] bytes)
        {
            var entries = new List<Entry>();
            bool png = bytes.Length > 8 && bytes[0] == 0x89 && bytes[1] == (byte)'P';
            var file = png ? ExchangePng.Decode(bytes) : SimpleJson.ParseObject(Encoding.UTF8.GetString(bytes));
            if (file == null) throw new InvalidDataException("Not a Chartroom chart.");
            if (file.Arr("charts") is List<object> charts)
            {
                foreach (var item in charts)
                    if (item is Dictionary<string, object> chart)
                        entries.Add(new Entry
                        {
                            Key = keyPrefix + "#" + (chart.Str("id") ?? entries.Count.ToString()),
                            Portable = new Dictionary<string, object> { ["version"] = 1, ["kind"] = "chart", ["name"] = chart.Str("name") ?? "", ["data"] = chart }
                        });
            }
            else entries.Add(new Entry { Key = keyPrefix, Portable = file });
            return entries;
        }
    }
}
