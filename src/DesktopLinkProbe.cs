using System;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace ChartroomAtSea
{
    /// <summary>
    /// Prototype check for the live desktop link: can Sailwind's runtime hold a WebSocket conversation with desktop
    /// Chartroom on this PC? It knocks once on Chartroom's device port without pairing, so a working link is
    /// answered with Chartroom's "denied" reply. Nothing is sent beyond that and nothing is changed on either side.
    /// </summary>
    internal static class DesktopLinkProbe
    {
        private const int Port = 47821; // desktop Chartroom's device-link port

        // A runtime without ClientWebSocket fails when Probe is compiled, which this still reports.
        public static void Start() => Task.Run(async () =>
        {
            try { await Probe().ConfigureAwait(false); }
            catch (Exception error) { Plugin.Log.LogInfo("Desktop link check: WebSocket is unavailable here (" + error.Message + ")."); }
        });

        private static async Task Probe()
        {
            string address = "127.0.0.1:" + Port;
            try
            {
                using (var socket = new ClientWebSocket())
                using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10)))
                {
                    // Chartroom accepts a socket only from the page it served, named by address.
                    socket.Options.SetRequestHeader("Origin", "http://" + address);
                    await socket.ConnectAsync(new Uri("ws://" + address + "/"), timeout.Token).ConfigureAwait(false);
                    var hello = Encoding.UTF8.GetBytes("{\"type\":\"hello\"}");
                    await socket.SendAsync(new ArraySegment<byte>(hello), WebSocketMessageType.Text, true, timeout.Token).ConfigureAwait(false);
                    var buffer = new byte[4096];
                    var result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), timeout.Token).ConfigureAwait(false);
                    string reply = Encoding.UTF8.GetString(buffer, 0, result.Count);
                    Plugin.Log.LogInfo("Desktop link check: WebSocket works. Desktop Chartroom answered " + reply);
                }
            }
            catch (Exception error)
            {
                var inner = error;
                while (inner.InnerException != null) inner = inner.InnerException;
                Plugin.Log.LogInfo("Desktop link check: no conversation with desktop Chartroom (" + error.GetType().Name + ": " + inner.Message +
                    "). This is expected unless Chartroom is open with mobile devices allowed.");
            }
        }
    }
}
