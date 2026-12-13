using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using UnityEngine;

namespace ChartroomAtSea
{
    /// <summary>
    /// Tails Voyage Recorder's active save-slot JSONL log for any chart that has Follow live turned on, and loads
    /// .voyage.json comparison files from BepInEx/config/ChartroomAtSea/Voyages.
    /// </summary>
    internal sealed class VoyageFollower : MonoBehaviour
    {
        private const float PollIntervalSeconds = 2.5f;

        private sealed class FollowState
        {
            public string Path;
            public long Offset;
            public VoyageCarry Carry = new VoyageCarry();
            public bool Initialized;
        }

        private static readonly ConditionalWeakTable<ChartData, FollowState> States = new ConditionalWeakTable<ChartData, FollowState>();
        private float nextPoll;

        public static void Install(GameObject host)
        {
            if (host.GetComponent<VoyageFollower>() == null) host.AddComponent<VoyageFollower>();
        }

        public static string ActiveLogPath()
        {
            int slot = SaveSlots.currentSlot;
            if (slot < 0) return null;
            return Path.Combine(Path.Combine(Application.persistentDataPath, "Voyage Recorder"), "slot" + slot + ".jsonl");
        }

        public static string VoyagesFolder()
        {
            string path = Path.Combine(Path.Combine(BepInEx.Paths.ConfigPath, "ChartroomAtSea"), "Voyages");
            Directory.CreateDirectory(path);
            return path;
        }

        public static List<string> ListVoyageFiles()
        {
            var found = new List<string>();
            try
            {
                string folder = VoyagesFolder();
                foreach (var file in Directory.GetFiles(folder, "*.json", SearchOption.TopDirectoryOnly))
                    found.Add(file);
                found.Sort(StringComparer.OrdinalIgnoreCase);
            }
            catch (Exception error) { Plugin.Log.LogWarning("Could not list Voyages folder: " + error.Message); }
            return found;
        }

        public static string ImportComparison(ChartData chart, string filePath)
        {
            try
            {
                string text = File.ReadAllText(filePath, Encoding.UTF8);
                var json = SimpleJson.ParseObject(text);
                string fallback = Path.GetFileName(filePath);
                if (fallback.EndsWith(".voyage.json", StringComparison.OrdinalIgnoreCase))
                    fallback = fallback.Substring(0, fallback.Length - ".voyage.json".Length);
                else if (fallback.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                    fallback = fallback.Substring(0, fallback.Length - ".json".Length);
                chart.AddComparison(json, fallback);
                return null;
            }
            catch (Exception error) { return error.Message; }
        }

        public static void ResetChart(ChartData chart)
        {
            if (chart == null) return;
            chart.FollowStartOffset = 0;
            States.Remove(chart);
        }

        /// <summary>Polls a single chart immediately, e.g. right after Follow live is switched on.</summary>
        public static bool PollNow(ChartData chart, out string status, bool importPrevious = true)
        {
            status = null;
            if (chart == null || !chart.FollowLive) return false;
            string path = ActiveLogPath();
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                status = "No Voyage Recorder log found for this save slot yet.";
                return false;
            }
            if (!importPrevious)
            {
                SkipExisting(chart, path);
                return false;
            }
            chart.FollowStartOffset = 0;
            return PollChart(chart, path, out status);
        }

        private static void SkipExisting(ChartData chart, string path)
        {
            var state = States.GetOrCreateValue(chart);
            state.Path = path;
            state.Offset = 0;
            state.Carry = new VoyageCarry();
            state.Initialized = true;
            if (chart.Recording != null)
            {
                string g = chart.Recording.Str("game");
                if (!string.IsNullOrEmpty(g)) state.Carry.Game = g;
                state.Carry.Vanilla = chart.Recording.Obj("world")?.Str("kind") == "vanilla";
            }
            // Drain the entire log even when larger than the 16 MiB per-read chunk limit.
            while (true)
            {
                string chunk = ReadCompleteLines(path, ref state.Offset);
                if (string.IsNullOrEmpty(chunk)) break;
                ChartVoyage.ReadVoyageRecorder(chunk, state.Carry, latestGame: true, stopAtNewGame: false);
            }
            chart.FollowStartOffset = state.Offset;
        }

        private void Update()
        {
            if (Time.unscaledTime < nextPoll) return;
            nextPoll = Time.unscaledTime + PollIntervalSeconds;

            bool anyFollowing = false;
            foreach (var chart in Plugin.Store.All)
                if (chart.FollowLive) { anyFollowing = true; break; }
            if (!anyFollowing) return;

            string path = ActiveLogPath();
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;

            bool anyChanged = false;
            foreach (var chart in Plugin.Store.All)
            {
                if (!chart.FollowLive) continue;
                if (PollChart(chart, path, out _)) anyChanged = true;
            }
            if (anyChanged) RedrawParchments();
        }

        private static bool PollChart(ChartData chart, string path, out string status)
        {
            status = null;
            var state = States.GetOrCreateValue(chart);
            if (!string.Equals(state.Path, path, StringComparison.OrdinalIgnoreCase))
            {
                state.Path = path;
                state.Offset = chart.FollowStartOffset > 0 ? chart.FollowStartOffset : 0;
                state.Carry = new VoyageCarry();
                state.Initialized = chart.FollowStartOffset > 0;
                if (chart.Recording != null)
                {
                    string g = chart.Recording.Str("game");
                    if (!string.IsNullOrEmpty(g)) state.Carry.Game = g;
                    state.Carry.Vanilla = chart.Recording.Obj("world")?.Str("kind") == "vanilla";
                }
            }

            string chunk = ReadCompleteLines(path, ref state.Offset);
            if (string.IsNullOrEmpty(chunk)) return false;
            if (chart.FollowStartOffset > 0) chart.FollowStartOffset = state.Offset;

            bool firstRun = !state.Initialized;
            state.Initialized = true;
            var result = ChartVoyage.ReadVoyageRecorder(chunk, state.Carry, latestGame: firstRun, stopAtNewGame: !firstRun);
            if (result.StoppedAtNewGame)
            {
                chart.FollowLive = false;
                status = "A new game started in this slot. Follow live stopped.";
            }
            return ChartVoyage.ApplyToChart(chart, result, firstRun);
        }

        private static string ReadCompleteLines(string path, ref long offset)
        {
            try
            {
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    if (stream.Length < offset) offset = 0;
                    if (stream.Length == offset) return null;
                    stream.Seek(offset, SeekOrigin.Begin);
                    int toRead = (int)Math.Min(stream.Length - offset, 16 * 1024 * 1024);
                    var bytes = new byte[toRead];
                    int read = stream.Read(bytes, 0, toRead);
                    if (read <= 0) return null;
                    int lastNl = Array.LastIndexOf(bytes, (byte)'\n', read - 1);
                    if (lastNl < 0) return null; // wait until the line finishes writing
                    int count = lastNl + 1;
                    offset += count;
                    return Encoding.UTF8.GetString(bytes, 0, count);
                }
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        private static void RedrawParchments()
        {
            foreach (var parchment in FindObjectsOfType<ChartParchment>())
                parchment.Redraw();
        }
    }
}
