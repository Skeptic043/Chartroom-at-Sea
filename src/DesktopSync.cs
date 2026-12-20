using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace ChartroomAtSea
{
    /// <summary>
    /// Live loopback WebSocket client connecting Chartroom at Sea to desktop Sailwind Chartroom
    /// (ws://127.0.0.1:&lt;port&gt;/game). All socket I/O and JSON framing run on a background thread;
    /// Unity's Update() marshals incoming ops and outgoing diffs onto the main thread.
    /// </summary>
    internal sealed class DesktopSync : MonoBehaviour
    {
        private const int MaxMessageBytes = 16 * 1024 * 1024;
        private const float DiffIntervalSeconds = 0.15f;

        private static DesktopSync instance;

        private readonly ConcurrentQueue<string> outgoing = new ConcurrentQueue<string>();
        private readonly ConcurrentQueue<Dictionary<string, object>> incoming = new ConcurrentQueue<Dictionary<string, object>>();
        private readonly SemaphoreSlim sendSignal = new SemaphoreSlim(0);
        private readonly Dictionary<int, ChartSync.ChartShadow> shadows = new Dictionary<int, ChartSync.ChartShadow>();
        private readonly List<Dictionary<string, object>> deferredMessages = new List<Dictionary<string, object>>();
        private readonly HashSet<string> knownAssetIds = new HashSet<string>();
        private readonly Dictionary<int, string> rejectedCopies = new Dictionary<int, string>();

        private CancellationTokenSource workerStop;
        private volatile bool connected;
        private volatile bool welcomeReceived;
        private bool handshakeComplete;
        private float nextDiffTime;
        private int batchCounter;
        private bool snapshotsPending, layoutPending;
        private int lastActiveItemId;

        public static bool IsConnected => instance != null && instance.connected && instance.handshakeComplete;
        public static bool IsEnabled => Plugin.DesktopSyncEnabled != null && Plugin.DesktopSyncEnabled.Value;

        public static void Install(GameObject host)
        {
            if (instance != null) return;
            instance = host.AddComponent<DesktopSync>();
        }

        private void OnEnable()
        {
            StartWorker();
        }

        private void OnDisable()
        {
            StopWorker();
        }

        private void OnDestroy()
        {
            StopWorker();
            if (instance == this) instance = null;
        }

        public static void OnSettingsChanged()
        {
            if (instance == null) return;
            instance.StopWorker();
            if (IsEnabled) instance.StartWorker();
            RedrawOpenParchment();
        }

        public static void OnSaveLoaded()
        {
            if (instance == null) return;
            instance.shadows.Clear();
            instance.deferredMessages.Clear();
            instance.rejectedCopies.Clear();
            if (instance.handshakeComplete)
            {
                instance.Enqueue(new Dictionary<string, object> { ["type"] = "game-save-unloaded" });
                instance.SendAllOptedInCharts();
            }
        }

        public static void OnParchmentSyncChanged(int itemId, bool enabled)
        {
            if (instance == null || itemId <= 0) return;
            if (enabled) instance.lastActiveItemId = itemId;
            if (!instance.handshakeComplete) return;
            if (enabled)
            {
                var chart = Plugin.Store.Get(itemId);
                if (chart != null)
                {
                    instance.SendChartSnapshot(itemId, chart);
                    instance.SendActiveChart(itemId);
                }
            }
            else
            {
                instance.shadows.Remove(itemId);
                instance.Enqueue(new Dictionary<string, object>
                {
                    ["type"] = "game-chart-removed",
                    ["chartId"] = Plugin.Store.ChartKey(itemId)
                });
            }
        }

        public static void NotifyActiveParchment(int itemId)
        {
            if (instance == null || itemId <= 0) return;
            instance.lastActiveItemId = itemId;
            if (!instance.handshakeComplete || !Plugin.Store.IsSynced(itemId)) return;
            instance.SendActiveChart(itemId);
        }

        public static string StatusText(int itemId)
        {
            if (!IsEnabled || itemId <= 0 || !Plugin.Store.IsSynced(itemId)) return "Not connected";
            return IsConnected ? "Connected" : "Waiting for link";
        }

        private void StartWorker()
        {
            if (!IsEnabled || workerStop != null) return;
            workerStop = new CancellationTokenSource();
            var token = workerStop.Token;
            Task.Run(() => RunLoopAsync(token), token);
        }

        private void StopWorker()
        {
            if (workerStop != null)
            {
                try { workerStop.Cancel(); } catch { }
                workerStop.Dispose();
                workerStop = null;
            }
            connected = false;
            welcomeReceived = false;
            handshakeComplete = false;
            shadows.Clear();
            knownAssetIds.Clear();
            deferredMessages.Clear();
            rejectedCopies.Clear();
            while (outgoing.TryDequeue(out _)) { }
        }

        private void Enqueue(Dictionary<string, object> message)
        {
            if (!connected) return;
            outgoing.Enqueue(SimpleJson.Stringify(message));
            try { sendSignal.Release(); } catch (ObjectDisposedException) { }
        }

        private void Update()
        {
            bool wasHandshake = handshakeComplete;
            if (!connected && handshakeComplete)
            {
                handshakeComplete = false;
                shadows.Clear();
                knownAssetIds.Clear();
                deferredMessages.Clear();
                rejectedCopies.Clear();
                RedrawOpenParchment();
            }

            // Drain messages from background thread.
            while (incoming.TryDequeue(out var msg))
                HandleMessage(msg);

            // Flush deferred ops once the player finishes an active stroke.
            if (deferredMessages.Count > 0 && !ChartMode.IsDrawingStroke)
            {
                var copy = new List<Dictionary<string, object>>(deferredMessages);
                deferredMessages.Clear();
                foreach (var msg in copy) HandleMessage(msg);
            }

            if (wasHandshake != handshakeComplete) RedrawOpenParchment();

            if (!handshakeComplete || Time.unscaledTime < nextDiffTime) return;
            nextDiffTime = Time.unscaledTime + DiffIntervalSeconds;
            if (ChartMode.IsDrawingStroke) return;
            if (snapshotsPending) SendAllOptedInCharts();
            else SendPendingDiffs();
        }

        private void HandleMessage(Dictionary<string, object> msg)
        {
            string type = msg.Str("type");
            if (type == "game-welcome")
            {
                welcomeReceived = true;
                RedrawOpenParchment();
                return;
            }
            if (type == "game-known-assets")
            {
                knownAssetIds.Clear();
                foreach (var entry in msg.Arr("assetIds") ?? new List<object>())
                    if (entry is string id && id.Length > 0) knownAssetIds.Add(id);
                handshakeComplete = true;
                shadows.Clear();
                SendAllOptedInCharts();
                RedrawOpenParchment();
                return;
            }
            if (type == "game-ops")
            {
                string chartId = msg.Str("chartId");
                if (!TryFindSyncedChart(chartId, out int itemId, out var chart)) return;
                if (ChartMode.IsDrawingStroke && ChartMode.Current != null && ChartMode.Current.ItemId == itemId)
                {
                    deferredMessages.Add(msg);
                    return;
                }
                var ops = msg.Arr("ops");
                if (ops != null)
                {
                    // Flush any unsent local edits first so incoming ops cannot swallow them when the shadow updates.
                    SendPendingDiffFor(itemId, chart);
                    if (ChartSync.ApplyOps(chart, ops))
                    {
                        shadows[itemId] = ChartSync.ShadowAfterDesktop(chart, ops);
                        RedrawParchment(itemId);
                    }
                }
                return;
            }
            if (type == "game-replace")
            {
                string chartId = msg.Str("chartId");
                if (!TryFindSyncedChart(chartId, out int itemId, out var chart)) return;
                if (ChartMode.IsDrawingStroke && ChartMode.Current != null && ChartMode.Current.ItemId == itemId)
                {
                    deferredMessages.Add(msg);
                    return;
                }
                var incomingChart = msg.Obj("chart");
                var shadow = ChartSync.TakeDesktopCopy(chart, incomingChart);
                if (shadow == null)
                {
                    string signature = SimpleJson.Stringify(incomingChart);
                    if (rejectedCopies.TryGetValue(itemId, out string last) && last == signature)
                    {
                        Plugin.Log.LogWarning("Incomplete desktop chart rejected again. Keeping the parchment without re-asking.");
                        return;
                    }
                    rejectedCopies[itemId] = signature;
                    Plugin.Log.LogWarning("Incomplete desktop chart. Keeping the parchment and requesting a new comparison.");
                    SendChartSnapshot(itemId, chart);
                    return;
                }
                rejectedCopies.Remove(itemId);
                shadows[itemId] = shadow;
                RedrawParchment(itemId);
            }
        }

        private void SendAllOptedInCharts()
        {
            // LoadModData can run before Scrambled Seas has moved the islands for this save.
            snapshotsPending = !Plugin.WorldReady;
            if (snapshotsPending) return;
            layoutPending = false;
            foreach (var pair in Plugin.Store.Entries)
            {
                if (!Plugin.Store.IsSynced(pair.Key)) continue;
                SendChartSnapshot(pair.Key, pair.Value);
            }
            int activeId = ChartMode.Current != null ? ChartMode.Current.ItemId : lastActiveItemId;
            if (activeId > 0 && Plugin.Store.IsSynced(activeId)) SendActiveChart(activeId);
        }

        private void SendActiveChart(int itemId)
        {
            Enqueue(new Dictionary<string, object>
            {
                ["type"] = "game-active-chart",
                ["chartId"] = Plugin.Store.ChartKey(itemId)
            });
        }

        private void SendChartSnapshot(int itemId, ChartData chart)
        {
            var layout = GameWorld.MapLayout();
            if (layout == null) layoutPending = true;
            var payload = ChartSync.BuildChartPayload(chart, knownAssetIds);
            shadows[itemId] = ChartSync.CreateShadow(chart);
            var message = new Dictionary<string, object>
            {
                ["type"] = "game-chart",
                ["gameId"] = Plugin.Store.GameId,
                ["itemId"] = itemId,
                ["saveSlot"] = SaveSlots.currentSlot,
                ["layout"] = layout,
                ["chart"] = payload
            };
            Enqueue(message);
        }

        private void SendPendingDiffs()
        {
            // The save may have loaded before Scrambled Seas exposes its offsets. Send only the
            // layout once available, without replaying chart contents or opening another conflict.
            if (layoutPending && Plugin.WorldReady && GameWorld.MapLayout() is Dictionary<string, object> layout)
            {
                layoutPending = false;
                foreach (int itemId in shadows.Keys)
                    Enqueue(new Dictionary<string, object>
                    {
                        ["type"] = "game-ops", ["chartId"] = Plugin.Store.ChartKey(itemId),
                        ["layout"] = layout, ["ops"] = new List<object>()
                    });
            }
            foreach (var pair in Plugin.Store.Entries)
            {
                int itemId = pair.Key;
                if (!Plugin.Store.IsSynced(itemId)) continue;
                SendPendingDiffFor(itemId, pair.Value);
            }
        }

        private void SendPendingDiffFor(int itemId, ChartData chart)
        {
            if (!shadows.TryGetValue(itemId, out var shadow))
            {
                SendChartSnapshot(itemId, chart);
                return;
            }
            if (shadow.Version == chart.SyncVersion) return;
            string chartId = Plugin.Store.ChartKey(itemId);
            var ops = ChartSync.Diff(shadow, chartId, chart);
            if (ops.Count == 0) return;
            batchCounter++;
            Enqueue(new Dictionary<string, object>
            {
                ["type"] = "game-ops",
                ["chartId"] = chartId,
                ["batch"] = batchCounter,
                ["ops"] = ops
            });
        }

        private static bool TryFindSyncedChart(string chartId, out int itemId, out ChartData chart)
        {
            itemId = 0;
            chart = null;
            if (string.IsNullOrEmpty(chartId)) return false;
            foreach (var pair in Plugin.Store.Entries)
            {
                if (!Plugin.Store.IsSynced(pair.Key)) continue;
                if (Plugin.Store.ChartKey(pair.Key) == chartId)
                {
                    itemId = pair.Key;
                    chart = pair.Value;
                    return true;
                }
            }
            return false;
        }

        private static void RedrawOpenParchment()
        {
            if (ChartMode.Current != null) ChartMode.Current.Redraw();
        }

        private static void RedrawParchment(int itemId)
        {
            foreach (var parchment in FindObjectsOfType<ChartParchment>())
                if (parchment.ItemId == itemId) parchment.Redraw();
        }

        private async Task RunLoopAsync(CancellationToken token)
        {
            int backoffMs = 2000;
            while (!token.IsCancellationRequested)
            {
                if (!IsEnabled)
                {
                    await DelayQuietly(2000, token);
                    continue;
                }
                int port = Plugin.DesktopSyncPort != null ? Plugin.DesktopSyncPort.Value : 47821;
                if (port <= 0 || port > 65535) port = 47821;
                using (var socket = new ClientWebSocket())
                {
                    try
                    {
                        using (var connectTimeout = CancellationTokenSource.CreateLinkedTokenSource(token))
                        {
                            connectTimeout.CancelAfter(5000);
                            await socket.ConnectAsync(new Uri("ws://127.0.0.1:" + port + "/game"), connectTimeout.Token);
                        }
                        connected = true;
                        welcomeReceived = false;
                        backoffMs = 2000;
                        while (outgoing.TryDequeue(out _)) { }

                        string hello = SimpleJson.Stringify(new Dictionary<string, object>
                        {
                            ["type"] = "game-hello",
                            ["name"] = "Chartroom at Sea",
                            ["version"] = Plugin.Version
                        });
                        await SendTextAsync(socket, hello, token);

                        using (var sessionStop = CancellationTokenSource.CreateLinkedTokenSource(token))
                        {
                            var writer = WriteLoopAsync(socket, sessionStop.Token);
                            await ReadLoopAsync(socket, sessionStop.Token);
                            sessionStop.Cancel();
                            try { sendSignal.Release(); } catch { }
                            try { await writer; } catch { }
                        }
                    }
                    catch (Exception)
                    {
                        // Desktop Chartroom may be closed or loopback link disabled; retry quietly with backoff.
                    }
                    finally
                    {
                        connected = false;
                        welcomeReceived = false;
                    }
                }
                await DelayQuietly(backoffMs, token);
                backoffMs = Math.Min(backoffMs * 2, 10000);
            }
        }

        private async Task WriteLoopAsync(ClientWebSocket socket, CancellationToken token)
        {
            while (!token.IsCancellationRequested && socket.State == WebSocketState.Open)
            {
                while (outgoing.TryDequeue(out string text))
                {
                    if (socket.State != WebSocketState.Open) return;
                    await SendTextAsync(socket, text, token);
                }
                try { await sendSignal.WaitAsync(token); }
                catch (OperationCanceledException) { return; }
            }
        }

        private async Task ReadLoopAsync(ClientWebSocket socket, CancellationToken token)
        {
            var chunk = new byte[16 * 1024];
            using (var buffer = new MemoryStream())
            {
                while (!token.IsCancellationRequested && socket.State == WebSocketState.Open)
                {
                    buffer.SetLength(0);
                    WebSocketReceiveResult result;
                    do
                    {
                        result = await socket.ReceiveAsync(new ArraySegment<byte>(chunk), token);
                        if (result.MessageType == WebSocketMessageType.Close) return;
                        buffer.Write(chunk, 0, result.Count);
                        if (buffer.Length > MaxMessageBytes) return;
                    } while (!result.EndOfMessage);

                    if (result.MessageType != WebSocketMessageType.Text) continue;
                    string text = Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
                    var parsed = SimpleJson.ParseObject(text);
                    if (parsed != null) incoming.Enqueue(parsed);
                }
            }
        }

        private static Task SendTextAsync(ClientWebSocket socket, string text, CancellationToken token)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(text);
            return socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, token);
        }

        private static async Task DelayQuietly(int ms, CancellationToken token)
        {
            try { await Task.Delay(ms, token); }
            catch (OperationCanceledException) { }
        }
    }
}
