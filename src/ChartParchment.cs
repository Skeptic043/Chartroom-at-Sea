using HarmonyLib;
using UnityEngine;

namespace ChartroomAtSea
{
    /// <summary>
    /// The parchment item. Unrolled, it shows its chart wherever it lies or hangs. Left click picks it up and puts it
    /// down as usual; right click rolls and unrolls it like Sailwind's own charts; the chart key (E by default)
    /// opens its chart. Each parchment is its own chart.
    /// </summary>
    internal sealed class ChartParchment : ShipItem
    {
        public const string SurfaceName = "chart surface";

        // Set on the template from the blank chart it is built from; copied to every parchment.
        public Mesh foldedMesh, unfoldedMesh;
        public Vector3 foldedColliderSize;
        private Vector3 unfoldedColliderSize;

        /// <summary>Rolled up: Sailwind keeps this in the item's saved amount, as it does for its own charts.</summary>
        public bool Rolled => amount > 0f;

        private RenderTexture texture;
        private Material material;
        private cakeslice.Outline outlineComponent;
        private bool wasHeld;
        public Transform Surface { get; private set; }

        public int ItemId => saveable ? saveable.instanceId : 0;

        /// <summary>This parchment's chart, created on first use. Null while it is unsold.</summary>
        public ChartData Chart => Plugin.Store.GetOrCreate(ItemId);

        public override void OnLoad()
        {
            base.OnLoad();
            Surface = transform.Find(SurfaceName);
            unfoldedColliderSize = GetComponent<BoxCollider>().size;
            if (!sold && ChartShops.IsRolledSpawner(transform.parent)) amount = 1f;
            SetRolled(Rolled);
            if (Surface && !texture)
            {
                texture = ChartRenderer.CreateTexture();
                var renderer = Surface.GetComponent<Renderer>();
                material = InkMaterial(renderer.sharedMaterial, texture);
                renderer.sharedMaterial = material;
            }
            Redraw();
        }

        /// <summary>
        /// The printed map's material, switched from cut-out to blended (the same Standard variant Sailwind's own
        /// chart ink uses), so faint ink and washes lie on the paper instead of covering it. The chart texture holds
        /// premultiplied ink, hence One rather than SrcAlpha.
        /// </summary>
        private static Material InkMaterial(Material printed, Texture ink)
        {
            var result = new Material(printed) { mainTexture = ink };
            result.SetFloat("_Mode", 2f);
            result.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
            result.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            result.SetInt("_ZWrite", 0);
            result.DisableKeyword("_ALPHATEST_ON");
            result.EnableKeyword("_ALPHABLEND_ON");
            result.SetOverrideTag("RenderType", "Transparent");
            result.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return result;
        }

        public override void OnAltActivate()
        {
            if (!sold) { base.OnAltActivate(); return; } // buys it, as with any shop item
            if (ChartMode.Current == this) return;
            SetRolled(!Rolled);
            UISoundPlayer.instance.PlayParchmentSound();
        }

        private void SetRolled(bool rolled)
        {
            amount = rolled ? 1f : 0f;
            if (foldedMesh && unfoldedMesh) GetComponent<MeshFilter>().sharedMesh = rolled ? foldedMesh : unfoldedMesh;
            GetComponent<BoxCollider>().size = rolled ? foldedColliderSize : unfoldedColliderSize;
            if (Surface) Surface.gameObject.SetActive(!rolled);
        }

        public override void ExtraLateUpdate()
        {
            base.ExtraLateUpdate();
            if (sold && held && !wasHeld && ItemId > 0) DesktopSync.NotifyActiveParchment(ItemId);
            wasHeld = held;
            if (ChartMode.Current == this)
            {
                // Sitting at the chart: no highlight around it.
                if (!outlineComponent) outlineComponent = GetComponent<cakeslice.Outline>();
                if (outlineComponent) outlineComponent.enabled = false;
                return;
            }
            var pointer = IsLookedAt() ? pointedAtBy : LockedPointer();
            if (sold && !held && !Rolled && pointer && !pointer.GetHeldItem() && Time.timeScale > 0f
                && !GameState.inCursorMenu && Plugin.ChartKey.Value.IsDown() && Surface && Chart != null)
                ChartMode.Open(this);
        }

        // The pointer aimed at this parchment while it is nailed, set by TargetLocked. Without the prompt it never
        // calls Look, so the chart key follows the pointer's own target instead.
        private GoPointer lockedPointer;

        private GoPointer LockedPointer() =>
            nailed && lockedPointer && PointerAccess.PointedAt(lockedPointer) == this ? lockedPointer : null;

        private static class PointerAccess
        {
            public static readonly AccessTools.FieldRef<GoPointer, RaycastHit> Hit =
                AccessTools.FieldRefAccess<GoPointer, RaycastHit>("hit");
            public static readonly AccessTools.FieldRef<GoPointer, GoPointerButton> PointedAt =
                AccessTools.FieldRefAccess<GoPointer, GoPointerButton>("pointedAtButton");
            public static readonly AccessTools.FieldRef<GoPointer, float> LookDistance =
                AccessTools.FieldRefAccess<GoPointer, float>("currentLookDistance");
        }

        /// <summary>
        /// GoPointer.DoRaycast postfix. With empty hands Sailwind targets only nailed crates, bottles and beds, so a
        /// parchment locked with a hammer could not be opened. Target it the same way, after the raycast has stored
        /// this frame's hit. Pickup still refuses nailed items. Look, and so the outline and prompt, only with
        /// <c>Show prompt when locked</c>.
        /// </summary>
        internal static void TargetLocked(GoPointer pointer)
        {
            if (pointer.type == GoPointer.PointerType.crosshairMouse && GameState.inCursorMenu) return;
            if (PointerAccess.PointedAt(pointer) != null || pointer.GetHeldItem() != null) return;
            if (GameState.sleeping || GameState.inBed != null || BoatCamera.on) return;
            var hit = PointerAccess.Hit(pointer);
            var collider = hit.collider;
            if (collider == null) return;
            if (collider.CompareTag("ItemSubcollider")) collider = collider.transform.parent.GetComponent<Collider>();
            var parchment = collider != null ? collider.GetComponent<ChartParchment>() : null;
            if (parchment == null || !parchment.sold || !parchment.nailed || parchment.unclickable) return;
            PointerAccess.PointedAt(pointer) = parchment;
            PointerAccess.LookDistance(pointer) = hit.distance;
            parchment.lockedPointer = pointer;
            if (Plugin.LockedPrompt.Value) parchment.Look(pointer);
        }

        private static class LookUiAccess
        {
            public static readonly AccessTools.FieldRef<LookUI, TextMesh> ControlsText =
                AccessTools.FieldRefAccess<LookUI, TextMesh>("controlsText");
            public static readonly AccessTools.FieldRef<LookUI, GoPointer> Pointer =
                AccessTools.FieldRefAccess<LookUI, GoPointer>("pointer");
            public static readonly System.Action<LookUI> HideIcons =
                AccessTools.MethodDelegate<System.Action<LookUI>>(AccessTools.Method(typeof(LookUI), "HideIcons"));
        }

        /// <summary>
        /// LookUI.ShowLookText postfix. Sailwind has no prompt branch for a nailed parchment and would offer
        /// "pick up", which a nailed item refuses, so only the open chart text stays, or nothing without the prompt.
        /// </summary>
        internal static void ClearLockedControls(LookUI lookUi, GoPointerButton button)
        {
            if (!(button is ChartParchment parchment) || !parchment.nailed) return;
            var pointer = LookUiAccess.Pointer(lookUi);
            if (pointer == null || pointer.GetHeldItem() != null) return;
            // The pointer shows any target's stored look text, Look or not, so without the prompt clear it all.
            if (!Plugin.LockedPrompt.Value) { lookUi.ClearText(); return; }
            LookUiAccess.HideIcons(lookUi);
            LookUiAccess.ControlsText(lookUi).text = "";
        }

        public override void UpdateLookText()
        {
            base.UpdateLookText();
            if (sold && !held && !Rolled) lookText = "open chart (" + Plugin.ChartKey.Value + ")";
        }

        /// <summary>
        /// Draws the chart onto the paper. The texture keeps it until something changes. The menus and panels show
        /// only while the chart is open; otherwise the map fills the sheet.
        /// </summary>
        public void Redraw()
        {
            if (!texture) return;
            ChartRenderer.Render(texture, Plugin.Store.Get(ItemId) ?? Blank, ChartMode.Current == this ? ChartMode.Ui : null);
        }

        private static readonly ChartData Blank = new ChartData();

        // Unity calls only this one, so it runs the native cleanup (the item's separate rigidbody) itself.
        public new void OnDestroy()
        {
            base.OnDestroy();
            if (ChartMode.Current == this) ChartMode.Close();
            if (texture) { texture.Release(); Destroy(texture); }
            if (material) Destroy(material);
        }
    }
}
