using HarmonyLib;
using UnityEngine;

namespace ChartroomAtSea
{
    /// <summary>
    /// The parchment item. Unrolled, it shows its chart wherever it lies or hangs. Left click picks it up and puts it
    /// down as usual; right click rolls and unrolls it like Sailwind's own charts; the chart key (E by default)
    /// opens its chart. Each parchment is its own chart.
    /// </summary>
    internal sealed class ChartParchment : ShipItem, IChartSheet
    {
        public const string SurfaceName = "chart surface";

        // Set on the template from the blank chart it is built from; copied to every parchment.
        public Mesh foldedMesh, unfoldedMesh;
        public Vector3 foldedColliderSize, unfoldedColliderSize, colliderCenter;
        // The paper's size as shown: its saved size lying or hanging, normal in the hand or the inventory.
        private float size = 1f;
        private bool loaded;

        /// <summary>Rolled up: Sailwind keeps this in the item's saved amount, as it does for its own charts.</summary>
        public bool Rolled => amount > 0f;

        private RenderTexture texture;
        private Material material;
        private Material depth;
        private Transform oceanQuad;
        private Vector3 normalScale;
        private Vector3 normalPosition;
        private cakeslice.Outline outlineComponent;
        private bool wasHeld;
        private float ignoreAltUntil;
        public Transform Surface { get; private set; }

        internal void IgnoreAltActivate(float seconds) => ignoreAltUntil = Time.unscaledTime + seconds;

        public int ItemId => saveable ? saveable.instanceId : 0;
        public bool Alive => this;

        public void Spread(bool open)
        {
            ChartRenderer.Widen(ref texture, material, Surface, normalScale * size, normalPosition * size, open);
            if (open && Surface) Surface.GetComponent<MeshFilter>().sharedMesh = flatSheet;
            layeredAt = 0;
            UpdateBackground();
        }

        // The paper's flat middle in its mesh, and how far apart the closed chart's layers lie, in metres.
        private const float PaperFront = -0.0074f, LayerGap = 0.002f;
        private float layeredAt;
        private Mesh flatSheet;
        private static Mesh raisedSheet;

        /// <summary>
        /// Keeps the closed chart's ocean and ink the same real distance off the paper at any size, as an inventory slot
        /// shrinks the item to about a fifth.
        /// </summary>
        private void LayLayers()
        {
            float scale = Mathf.Max(0.02f, Mathf.Abs(transform.lossyScale.z));
            if (Mathf.Approximately(scale, layeredAt) || !Surface || ReferenceEquals(ChartMode.Current, this)) return;
            layeredAt = scale;
            if (!raisedSheet) raisedSheet = RaisedQuad(new Vector2(normalPosition.x / normalScale.x, normalPosition.y / normalScale.y));
            float paper = -PaperFront * size, gap = LayerGap / scale;
            Raise(Surface, raisedSheet, normalScale * size, paper + 2 * gap);
            if (oceanQuad) Raise(oceanQuad, raisedSheet, normalScale * size, paper + gap);
        }

        /// <summary>
        /// ItemRigidbody.LateUpdate postfix. The game puts an item at the middle of its inventory slot's see-through
        /// panel. Far from the map's middle the item's position is rounded by several millimetres and the panel's is
        /// not, so the panel kept passing in front of the flat chart's paper. This brings the chart straight towards the
        /// inventory's camera, clear of the panel and still centred on it. In VR the slots hang from the hand instead.
        /// </summary>
        internal void StandOffSlot(ItemRigidbody body)
        {
            var slot = body.GetCurrentInventorySlot();
            if (!slot) return;
            Vector3 at = body.transform.position;
            var eye = slot.root.Find("UI camera");
            transform.position = at + (eye ? (eye.position - at).normalized : -transform.forward) * 0.03f;
        }

        /// <summary>
        /// Lays a layer over the thing it hangs under by its mesh, not its position. Everything hangs under Sailwind's
        /// shifting world, tens of kilometres away, and each position is rounded at that distance: several millimetres
        /// far from the map's middle. Layers at their own positions rounded apart and flickered through each other as
        /// they moved; at one position they all round alike.
        /// </summary>
        internal static void Raise(Transform layer, Mesh raised, Vector3 scale, float height)
        {
            layer.GetComponent<MeshFilter>().sharedMesh = raised;
            layer.localPosition = Vector3.zero;
            layer.localScale = new Vector3(scale.x, scale.y, height);
        }

        /// <summary>Unity's quad moved sideways, and one unit out, so its depth scale is its height.</summary>
        internal static Mesh RaisedQuad(Vector2 shift)
        {
            Vector3 Corner(float x, float y) => new Vector3(x + shift.x, y + shift.y, -1f);
            var mesh = new Mesh { name = "raised chart sheet", hideFlags = HideFlags.HideAndDontSave };
            mesh.vertices = new[] { Corner(-.5f, -.5f), Corner(.5f, -.5f), Corner(-.5f, .5f), Corner(.5f, .5f) };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            mesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            mesh.tangents = new[] { new Vector4(1, 0, 0, -1), new Vector4(1, 0, 0, -1), new Vector4(1, 0, 0, -1), new Vector4(1, 0, 0, -1) };
            mesh.triangles = new[] { 0, 3, 1, 3, 0, 2 };
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Sizes the paper: how it looks, its click box, its physics box and the chart sheet on it, all from the
        /// item's middle. Sailwind sets every item's own scale back to 1 each frame and ships its paper meshes
        /// unreadable, so a scaled child draws the paper instead of the item. The saved size shows lying or hanging;
        /// in the hand, the inventory or open, the paper is its normal size, so it fits there and the open chart is
        /// framed as close as ever.
        /// </summary>
        public void Resize()
        {
            if (!loaded) return;
            bool normal = held || ReferenceEquals(ChartMode.Current, this) || (itemRigidbodyC && itemRigidbodyC.GetCurrentInventorySlot());
            float target = normal ? 1f : Plugin.Store.Size(ItemId);
            if (target == size) return;
            size = target;
            ShowPaper();
            if (Surface) Spread(ReferenceEquals(ChartMode.Current, this));
        }

        private Transform paper;

        private static readonly AccessTools.FieldRef<GoPointerTargeter, GameObject> Preview =
            AccessTools.FieldRefAccess<GoPointerTargeter, GameObject>("targeter");

        /// <summary>
        /// GoPointerTargeter.DisplayTargeter postfix. The outline showing where a held item will go (moved about by
        /// Deft Hands as well) is the item's own mesh at its normal size; a parchment held at normal size but saved
        /// larger shows the size it will lie or hang at.
        /// </summary>
        internal static void SizePreview(GoPointerTargeter targeter)
        {
            var preview = Preview(targeter);
            if (!preview) return;
            var parchment = targeter.GetComponent<GoPointer>()?.GetHeldItem() as ChartParchment;
            float size = parchment ? Plugin.Store.Size(parchment.ItemId) : 1f;
            preview.transform.localScale = Vector3.one * size;
            // Deft Hands' arrow over the preview keeps its own size.
            var arrow = preview.transform.Find("Deft Hands top arrow");
            if (arrow) arrow.localScale = Vector3.one / size;
        }

        private void ShowPaper()
        {
            bool rolled = Rolled;
            var filter = GetComponent<MeshFilter>();
            if (foldedMesh && unfoldedMesh) filter.sharedMesh = rolled ? foldedMesh : unfoldedMesh;
            var own = GetComponent<MeshRenderer>();
            if (size != 1f && !paper)
            {
                paper = new GameObject("chart paper") { layer = gameObject.layer }.transform;
                paper.SetParent(transform, false);
                paper.gameObject.AddComponent<MeshFilter>();
                var copy = paper.gameObject.AddComponent<MeshRenderer>();
                copy.sharedMaterials = own.sharedMaterials;
                copy.shadowCastingMode = own.shadowCastingMode;
                copy.receiveShadows = own.receiveShadows;
                copy.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Simple;
                copy.probeAnchor = DarkProbe();
            }
            if (paper)
            {
                paper.gameObject.SetActive(size != 1f);
                paper.localScale = Vector3.one * size;
                paper.GetComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            }
            own.enabled = size == 1f;
            UpdateBackground();
            // The look highlight draws whichever renderer the outline names.
            if (!outlineComponent) outlineComponent = GetComponent<cakeslice.Outline>();
            if (outlineComponent) outlineComponent.meshRenderer = size == 1f ? (Renderer)own : paper.GetComponent<MeshRenderer>();
            var box = GetComponent<BoxCollider>();
            box.size = (rolled ? foldedColliderSize : unfoldedColliderSize) * size;
            box.center = colliderCenter * size;
            // The game copies the item's box to its physics body once, when it spawns.
            var body = itemRigidbodyC ? itemRigidbodyC.GetComponent<BoxCollider>() : null;
            if (body) { body.size = box.size; body.center = box.center; }
        }

        /// <summary>This parchment's chart, created on first use. Null while it is unsold.</summary>
        public ChartData Chart => Plugin.Store.GetOrCreate(ItemId);

        public override void OnLoad()
        {
            base.OnLoad();
            Surface = transform.Find(SurfaceName);
            SetUpSurface(Surface);
            if (unfoldedColliderSize == Vector3.zero)
            {
                var box = GetComponent<BoxCollider>();
                if (box)
                {
                    unfoldedColliderSize = box.size;
                    colliderCenter = box.center;
                }
            }
            if (!sold && ChartShops.IsRolledSpawner(transform.parent)) amount = 1f;
            SetRolled(Rolled);
            if (Surface && !texture)
            {
                var own = GetComponent<MeshRenderer>();
                var originalPaperMat = own ? own.sharedMaterial : null;
                if (own && originalPaperMat)
                {
                    own.sharedMaterial = PaperTheme.GetPaperMaterial(originalPaperMat);
                    own.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Simple;
                    own.probeAnchor = DarkProbe();
                }
                texture = ChartRenderer.CreateTexture();
                normalScale = Surface.localScale;
                normalPosition = Surface.localPosition;
                flatSheet = Surface.GetComponent<MeshFilter>().sharedMesh;
                var renderer = Surface.GetComponent<Renderer>();
                material = InkMaterial(renderer.sharedMaterial, texture);
                depth = AddDepth(Surface, renderer.sharedMaterial, texture);
                renderer.sharedMaterial = material;
                if (!oceanQuad && originalPaperMat)
                {
                    var bg = new GameObject("chart background") { layer = gameObject.layer };
                    bg.transform.SetParent(transform, false);
                    bg.transform.localRotation = Quaternion.identity;
                    bg.AddComponent<MeshFilter>().sharedMesh = Surface.GetComponent<MeshFilter>().sharedMesh;
                    var bgRenderer = bg.AddComponent<MeshRenderer>();
                    bgRenderer.sharedMaterial = PaperTheme.GetOceanMaterial(originalPaperMat);
                    bgRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    bgRenderer.receiveShadows = true;
                    bgRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Simple;
                    bgRenderer.probeAnchor = DarkProbe();
                    oceanQuad = bg.transform;
                }
                UpdateBackground();
            }
            loaded = true;
            Resize();
            Redraw();
        }

        /// <summary>
        /// The ink sheet casts no shadow of its own onto the paper, and reflects nothing. Its ink is premultiplied,
        /// so the Standard shader's faint sky reflection would otherwise lie as a film over the paper where nothing
        /// is drawn; the game ships no variant without reflections, so the sheet takes them from a black probe.
        /// </summary>
        internal static void SetUpSurface(Transform surface)
        {
            var renderer = surface ? surface.GetComponent<Renderer>() : null;
            if (!renderer) return;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Simple;
            renderer.probeAnchor = DarkProbe();
        }

        private static ReflectionProbe darkProbe;

        // Far below the sea, where nothing else looks for a probe. Sailwind has no light probes, so moving the
        // sheet's probe anchor here changes nothing but its reflections.
        private static Transform DarkProbe()
        {
            if (darkProbe) return darkProbe.transform;
            var holder = new GameObject("Chartroom at Sea ink reflections") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(holder);
            holder.transform.position = new Vector3(0, -20000, 0);
            var black = new Cubemap(4, TextureFormat.RGBA32, false);
            var pixels = new Color[16];
            for (int face = 0; face < 6; face++) black.SetPixels(pixels, (CubemapFace)face);
            black.Apply();
            darkProbe = holder.AddComponent<ReflectionProbe>();
            darkProbe.mode = UnityEngine.Rendering.ReflectionProbeMode.Custom;
            darkProbe.customBakedTexture = black;
            darkProbe.size = new Vector3(1000, 1000, 1000);
            darkProbe.importance = 100;
            return darkProbe.transform;
        }

        /// <summary>
        /// The printed map's material, switched from cut-out to blended (the same Standard variant Sailwind's own
        /// chart ink uses), so faint ink and washes lie on the paper instead of covering it. The chart texture holds
        /// premultiplied ink, hence One rather than SrcAlpha.
        /// </summary>
        internal static Material InkMaterial(Material printed, Texture ink)
        {
            var result = new Material(printed) { mainTexture = ink };
            result.SetFloat("_Mode", 2f);
            // Ink only: no sheen of its own, which would lie as a faint film over the paper where nothing is drawn.
            result.SetFloat("_Glossiness", 0f);
            result.SetFloat("_GlossMapScale", 0f);
            result.SetFloat("_Metallic", 0f);
            result.SetFloat("_SpecularHighlights", 0f);
            result.SetFloat("_GlossyReflections", 0f);
            result.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
            result.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            result.SetInt("_ZWrite", 0);
            result.DisableKeyword("_ALPHATEST_ON");
            result.EnableKeyword("_ALPHABLEND_ON");
            result.SetOverrideTag("RenderType", "Transparent");
            // Closed, see-through as Sailwind's own chart ink; ChartRenderer.Widen moves an open sheet to the last
            // opaque slot, where it takes the paper's shadows.
            result.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            // Its shadow pass would dither faint ink into the camera's depth texture in that opaque slot.
            result.SetShaderPassEnabled("ShadowCaster", false);
            return result;
        }

        /// <summary>
        /// The ink sheet writes no depth, and open, in the opaque queue, it draws before the sea, which then drew over the
        /// panels wherever they stand off the paper. A copy of the sheet, cut out to the solid ink only (panels,
        /// bar buttons, full-strength lines), writes their depth first, so the sea stays behind them; the ink drawn
        /// over it covers it entirely, and the sheet's see-through parts still let the sea show.
        /// </summary>
        internal static Material AddDepth(Transform surface, Material printed, Texture ink)
        {
            var copy = new GameObject("chart depth") { layer = surface.gameObject.layer };
            copy.transform.SetParent(surface, false);
            copy.AddComponent<MeshFilter>().sharedMesh = surface.GetComponent<MeshFilter>().sharedMesh;
            var result = new Material(printed) { mainTexture = ink, color = Color.black };
            result.SetFloat("_Mode", 1f);
            result.SetFloat("_Cutoff", 0.99f);
            result.SetFloat("_Glossiness", 0f);
            result.SetFloat("_GlossMapScale", 0f);
            result.SetFloat("_Metallic", 0f);
            result.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
            result.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
            result.SetInt("_ZWrite", 1);
            result.EnableKeyword("_ALPHATEST_ON");
            result.DisableKeyword("_ALPHABLEND_ON");
            result.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            result.DisableKeyword("_EMISSION");
            result.SetOverrideTag("RenderType", "TransparentCutout");
            result.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            var renderer = copy.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = result;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Simple;
            renderer.probeAnchor = DarkProbe();
            // Only an open sheet needs it (ChartRenderer.Widen).
            renderer.enabled = false;
            return result;
        }

        public override void OnAltActivate()
        {
            if (!sold) { base.OnAltActivate(); return; } // buys it, as with any shop item
            if (ReferenceEquals(ChartMode.Current, this) || Time.unscaledTime < ignoreAltUntil) return;
            SetRolled(!Rolled);
            UISoundPlayer.instance.PlayParchmentSound();
        }

        private void SetRolled(bool rolled)
        {
            amount = rolled ? 1f : 0f;
            ShowPaper();
            if (Surface) Surface.gameObject.SetActive(!rolled);
            UpdateBackground();
        }

        internal void UpdateBackground()
        {
            if (!oceanQuad) return;
            // Closed: span the flat sheet inside the torn rim using the feathered-edge ocean texture.
            // Open: hide the backing quad so ChartRenderer draws the crisp ocean clipped to the exact Map viewport.
            bool show = !Rolled && !ReferenceEquals(ChartMode.Current, this) && PaperTheme.HasBackground;
            oceanQuad.gameObject.SetActive(show);
            LayLayers();
        }

        internal bool CanQuickOpen => sold && Surface && Chart != null;

        internal void UnrollIfNeeded()
        {
            if (Rolled) SetRolled(false);
        }

        internal bool OpenFromQuickMap()
        {
            if (!CanQuickOpen) return false;
            UnrollIfNeeded();
            ChartMode.Open(this);
            return ReferenceEquals(ChartMode.Current, this);
        }

        public override void ExtraLateUpdate()
        {
            base.ExtraLateUpdate();
            if (sold && held && !wasHeld && ItemId > 0) DesktopSync.NotifyActiveParchment(ItemId);
            wasHeld = held;
            Resize();
            LayLayers();
            if (ReferenceEquals(ChartMode.Current, this))
            {
                // Open: no highlight around it.
                if (!outlineComponent) outlineComponent = GetComponent<cakeslice.Outline>();
                if (outlineComponent) outlineComponent.enabled = false;
                return;
            }
            if (!sold || Rolled || Time.timeScale <= 0f || GameState.inCursorMenu || !Surface
                || !Plugin.ChartKey.Value.IsDown() || Chart == null) return;
            // Held in the hand, or lying somewhere and looked at with nothing in the hand.
            var pointer = IsLookedAt() ? pointedAtBy : LockedPointer();
            if (held || (pointer && !pointer.GetHeldItem())) ChartMode.Open(this);
        }

        // The pointer aimed at this parchment while it is nailed, set by TargetLocked. Without the prompt it never
        // calls Look, so the chart key follows the pointer's own target instead.
        private GoPointer lockedPointer;

        private GoPointer LockedPointer() =>
            nailed && lockedPointer && PointerAccess.PointedAt(lockedPointer) == this ? lockedPointer : null;

        /// <summary>What the pointer is aimed at, as the game keeps it.</summary>
        internal static GoPointerButton PointedAt(GoPointer pointer) => PointerAccess.PointedAt(pointer);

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
        /// parchment, or a game chart with its tools on, locked with a hammer could not be opened. Target it the same way, after the raycast has stored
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
            var item = collider != null ? collider.GetComponent<ShipItem>() : null;
            if (item == null || !item.sold || !item.nailed || item.unclickable) return;
            var parchment = item as ChartParchment;
            var gameChart = parchment ? null : item.GetComponent<GameChart>();
            if (!parchment && !(gameChart && gameChart.Usable)) return;
            PointerAccess.PointedAt(pointer) = item;
            PointerAccess.LookDistance(pointer) = hit.distance;
            if (parchment) parchment.lockedPointer = pointer;
            else gameChart.Lock(pointer);
            if (Plugin.LockedPrompt.Value) item.Look(pointer);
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
        /// LookUI.ShowLookText postfix. Sailwind has no prompt branch for a nailed chart and would offer
        /// "pick up", which a nailed item refuses, so only the open chart text stays, or nothing without the prompt.
        /// </summary>
        internal static void ClearLockedControls(LookUI lookUi, GoPointerButton button)
        {
            if (!(button is ShipItem item) || !item.nailed) return;
            if (!(item is ChartParchment) && !(item.GetComponent<GameChart>() is GameChart gameChart && gameChart.Usable)) return;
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
            ChartRenderer.Render(texture, Plugin.Store.Get(ItemId) ?? Blank, ReferenceEquals(ChartMode.Current, this) ? ChartMode.Ui : null);
        }

        private static readonly ChartData Blank = new ChartData();

        // Unity calls only this one, so it runs the native cleanup (the item's separate rigidbody) itself.
        public new void OnDestroy()
        {
            base.OnDestroy();
            if (ReferenceEquals(ChartMode.Current, this)) ChartMode.Close();
            if (texture) { texture.Release(); Destroy(texture); }
            if (material) Destroy(material);
            if (depth) Destroy(depth);
        }
    }
}
