using UnityEngine;

namespace ChartroomAtSea
{
    /// <summary>
    /// Shared helpers for Shift + 1-5 inventory opening (with a two-frame delay so Sailwind places the chart in hand
    /// at normal scale before ChartMode frames it and lifts the open sheet off the paper).
    /// </summary>
    internal static class QuickMap
    {
        private static ShipItem pendingOpenItem;
        private static int pendingOpenFrames;

        public static void Tick()
        {
            if (!pendingOpenItem) return;
            var pointer = UnityEngine.Object.FindObjectOfType<InventoryHotkeys>()?.GetComponent<GoPointer>();
            if (!GameState.playing || Time.timeScale <= 0f || GameState.inCursorMenu || ChartMode.Current != null
                || !pointer || pointer.GetHeldItem() != pendingOpenItem)
            {
                pendingOpenItem = null;
                pendingOpenFrames = 0;
                return;
            }
            if (--pendingOpenFrames > 0) return;
            var item = pendingOpenItem;
            pendingOpenItem = null;
            OpenItem(item);
        }

        public static bool IsHeldOpenChart(GoPointer pointer)
        {
            if (!pointer || ChartMode.Current == null) return false;
            var openItem = SheetItem(ChartMode.Current);
            return openItem && pointer.GetHeldItem() == openItem;
        }

        public static bool TryOpenHeldChart(PickupableItem held)
        {
            var ship = held ? held.GetComponent<ShipItem>() : null;
            if (!ship || !IsEligibleChart(ship)) return false;
            // Reset transient inventory scale immediately and wait two frames before ChartMode frames it.
            ship.transform.localScale = Vector3.one;
            if (ship.itemRigidbodyC) ship.itemRigidbodyC.transform.localScale = Vector3.one;
            if (ship is ChartParchment parchment) parchment.UnrollIfNeeded();
            else ship.GetComponent<GameChart>()?.UnfoldIfNeeded();
            pendingOpenItem = ship;
            pendingOpenFrames = 2;
            return true;
        }

        private static bool IsEligibleChart(ShipItem item)
        {
            if (!item || !item.sold) return false;
            if (item is ChartParchment parchment) return parchment.CanQuickOpen;
            if (Plugin.QuickMapGameCharts != null && Plugin.QuickMapGameCharts.Value)
            {
                var gameChart = item.GetComponent<GameChart>();
                return gameChart && gameChart.CanQuickOpen;
            }
            return false;
        }

        private static bool OpenItem(ShipItem item)
        {
            if (item is ChartParchment parchment) return parchment.OpenFromQuickMap();
            var gameChart = item.GetComponent<GameChart>();
            return gameChart && gameChart.OpenFromQuickMap();
        }

        private static ShipItem SheetItem(IChartSheet sheet)
        {
            if (sheet is ChartParchment parchment) return parchment;
            if (sheet is GameChart gameChart) return gameChart.GetComponent<ShipItem>();
            return null;
        }
    }
}
