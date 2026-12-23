using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace ChartroomAtSea
{
    /// <summary>A chart chart mode can open: a sea chart, or one of the game's own printed charts.</summary>
    internal interface IChartSheet
    {
        /// <summary>The quad the chart is drawn on, -0.5 to 0.5 across the sheet.</summary>
        Transform Surface { get; }
        int ItemId { get; }
        ChartData Chart { get; }
        void Redraw();
        /// <summary>False once the item is gone.</summary>
        bool Alive { get; }
        /// <summary>Open, the sheet is as wide as SheetLayout.Width and stands off the paper; closed, it lies on it.</summary>
        void Spread(bool open);
        /// <summary>Takes the paper size saved for it, as far as it can be resized.</summary>
        void Resize();
    }

    /// <summary>
    /// The chart tools on one of the game's own printed charts, behind the `Game charts` setting. The drawing lies
    /// on a sheet between the print and the game's own ink, and shows the print itself, held at its one scale, so
    /// the panels can be scrolled clear of it. Its chart is kept with the sea charts by item and never syncs.
    /// </summary>
    internal sealed class GameChart : MonoBehaviour, IChartSheet
    {
        private ShipItemFoldable item;
        private SaveablePrefab saveable;
        private PrintedMap printedMap;
        private Transform printed;
        private Renderer nativeInk;
        private RenderTexture texture;
        private Material material;
        private Material depth;
        private GoPointer lockedPointer;
        private Vector3 normalScale;
        private Vector3 normalPosition;
        private static Mesh raisedSheet;

        public Transform Surface { get; private set; }
        public int ItemId => saveable ? saveable.instanceId : 0;
        public bool Alive => this && item;

        public ChartData Chart
        {
            get
            {
                bool fresh = Plugin.Store.Get(ItemId) == null;
                var chart = Plugin.Store.GetOrCreate(ItemId);
                if (chart == null) return null;
                chart.Print = printedMap;
                // The print has its own grid, so a new chart does not draw a second one over it.
                if (fresh) chart.Layers["grid"] = false;
                return chart;
            }
        }

        private static readonly AccessTools.FieldRef<GoPointerButton, GoPointer> PointedAtBy =
            AccessTools.FieldRefAccess<GoPointerButton, GoPointer>("pointedAtBy");

        /// <summary>Gives a printed chart item its chart, once, as the game loads or spawns it.</summary>
        public static void Attach(ShipItemFoldable foldable)
        {
            if (!foldable || !foldable.allowCharting || foldable.GetComponent<GameChart>()) return;
            var save = foldable.GetComponent<SaveablePrefab>();
            var map = save ? PrintedMap.ForPrefab(save.prefabIndex) : null;
            var quad = foldable.transform.Find("Quad");
            if (map == null || !quad) return;
            var chart = foldable.gameObject.AddComponent<GameChart>();
            chart.item = foldable;
            chart.saveable = save;
            chart.printedMap = map;
            chart.printed = quad;
            chart.nativeInk = foldable.mapChart ? foldable.mapChart.chartRenderer : null;
            chart.Redraw();
        }

        /// <summary>
        /// A picture drawn on the chart's frame is on the paper: the game's own, or Scrambled Seas' or Climate's.
        /// Any other map would not line up with the chart, so the tools stay off it.
        /// </summary>
        private bool OwnPicture
        {
            get
            {
                var picture = printed ? printed.GetComponent<Renderer>()?.sharedMaterial?.mainTexture : null;
                if (!picture || !printedMap.Shows(picture.name)) return false;
                ChartRenderer.Prints[printedMap.Id] = picture;
                return true;
            }
        }

        /// <summary>Unfolded, sold, and the setting on: the chart key can open it.</summary>
        internal bool Usable => Plugin.GameCharts.Value && item.sold && printed && printed.gameObject.activeInHierarchy && OwnPicture;

        /// <summary>Sold, setting on, and recognized print (allows unfolding via the quick map key).</summary>
        internal bool CanQuickOpen => Plugin.GameCharts.Value && item && item.sold && printed && OwnPicture;

        internal void UnfoldIfNeeded()
        {
            if (item && item.amount > 0f) item.OnAltActivate();
        }

        internal bool OpenFromQuickMap()
        {
            if (!CanQuickOpen) return false;
            UnfoldIfNeeded();
            if (!Usable) return false;
            EnsureSheet();
            Surface.gameObject.SetActive(true);
            ChartMode.Open(this);
            if (!ReferenceEquals(ChartMode.Current, this)) { Redraw(); return false; }
            return true;
        }

        private void LateUpdate()
        {
            // Raised as a sea chart's layers are, but still under the game's ink.
            if (Surface && !ReferenceEquals(ChartMode.Current, this))
            {
                if (!raisedSheet) raisedSheet = ChartParchment.RaisedQuad(Vector2.zero);
                ChartParchment.Raise(Surface, raisedSheet, Vector3.one, -normalPosition.z / Mathf.Max(0.02f, Mathf.Abs(printed.lossyScale.z)));
            }
            if (!Plugin.ChartKey.Value.IsDown() || ReferenceEquals(ChartMode.Current, this) || Time.timeScale <= 0f || GameState.inCursorMenu
                || !Usable) return;
            // Held in the hand, or lying somewhere (or nailed up) and looked at with nothing in the hand.
            var pointer = item.IsLookedAt() ? PointedAtBy(item) : LockedPointer();
            if (!item.held && !(pointer && !pointer.GetHeldItem())) return;
            // A chart with nothing drawn on it has no sheet showing yet, and chart mode frames the sheet.
            EnsureSheet();
            Surface.gameObject.SetActive(true);
            ChartMode.Open(this);
            if (!ReferenceEquals(ChartMode.Current, this)) Redraw();
        }

        // A nailed chart is never pointed at by the game, so the pointer aimed at it is kept by TargetLocked.
        private GoPointer LockedPointer() =>
            item.nailed && lockedPointer && ChartParchment.PointedAt(lockedPointer) == item ? lockedPointer : null;

        internal void Lock(GoPointer pointer) => lockedPointer = pointer;

        public void Redraw()
        {
            if (!item) return;
            bool open = ReferenceEquals(ChartMode.Current, this);
            // Nothing drawn yet, the setting off, or another map on the paper: the game's chart as it always is.
            var stored = ItemId > 0 ? Plugin.Store.Get(ItemId) : null;
            if (!open && (!Plugin.GameCharts.Value || stored == null || !stored.HasItems || !OwnPicture))
            {
                if (Surface) Surface.gameObject.SetActive(false);
                ShowPaper(true);
                return;
            }
            var chart = Chart;
            if (chart == null) return;
            EnsureSheet();
            Surface.gameObject.SetActive(true);
            if (!open) chart.AlignToPrint(new SheetRect(0, 0, SheetLayout.Height, SheetLayout.Height));
            ChartRenderer.Render(texture, chart, open ? ChartMode.Ui : null);
            // Open, the chart draws the print itself, under its panels, on the item's plain paper as a sea chart
            // does. The game's picture and pencil would show round and through it.
            ShowPaper(!open);
        }

        // Closed, the sheet is the square print; open, it is as tall as a sea chart's sheet on the print's width.
        public void Spread(bool open)
        {
            if (open && Surface) Surface.GetComponent<MeshFilter>().sharedMesh = printed.GetComponent<MeshFilter>().sharedMesh;
            ChartRenderer.Widen(ref texture, material, Surface, normalScale, normalPosition, open, SheetLayout.Height, Vector3.one);
        }

        /// <summary>The game's own chart keeps the game's size.</summary>
        public void Resize() { }

        private void ShowPaper(bool shown)
        {
            var picture = printed ? printed.GetComponent<Renderer>() : null;
            if (picture) picture.enabled = shown;
            if (nativeInk) nativeInk.enabled = shown;
        }

        private void EnsureSheet()
        {
            if (Surface) return;
            var sheet = new GameObject(ChartParchment.SurfaceName) { layer = printed.gameObject.layer };
            sheet.transform.SetParent(printed, false);
            // Over the whole print, between it and the game's ink (0.001 in front of the print).
            sheet.transform.localPosition = new Vector3(0, 0, -0.0006f);
            sheet.transform.localRotation = Quaternion.identity;
            sheet.transform.localScale = Vector3.one;
            normalScale = new Vector3(1, (float)SheetLayout.Height / SheetLayout.NormalWidth, 1);
            normalPosition = sheet.transform.localPosition;
            sheet.AddComponent<MeshFilter>().sharedMesh = printed.GetComponent<MeshFilter>().sharedMesh;
            texture = ChartRenderer.CreateTexture(SheetLayout.Height);
            material = ChartParchment.InkMaterial(printed.GetComponent<Renderer>().sharedMaterial, texture);
            material.mainTextureScale = Vector2.one;
            material.mainTextureOffset = Vector2.zero;
            sheet.AddComponent<MeshRenderer>().sharedMaterial = material;
            depth = ChartParchment.AddDepth(sheet.transform, printed.GetComponent<Renderer>().sharedMaterial, texture);
            depth.mainTextureScale = Vector2.one;
            depth.mainTextureOffset = Vector2.zero;
            Surface = sheet.transform;
            ChartParchment.SetUpSurface(Surface);
        }

        /// <summary>The look text's chart key prompt, as on a sea chart.</summary>
        internal static void UpdateLookText(ShipItem shipItem)
        {
            if (!(shipItem is ShipItemFoldable) || shipItem.held) return;
            var chart = shipItem.GetComponent<GameChart>();
            if (chart && chart.Usable) shipItem.lookText = "open chart (" + Plugin.ChartKey.Value + ")";
        }

        /// <summary>Every printed chart in the scene, for redrawing them all.</summary>
        public static IEnumerable<GameChart> All() => FindObjectsOfType<GameChart>();

        private void OnDestroy()
        {
            if (ReferenceEquals(ChartMode.Current, this)) ChartMode.Close();
            if (texture) { texture.Release(); Destroy(texture); }
            if (material) Destroy(material);
            if (depth) Destroy(depth);
        }
    }
}
