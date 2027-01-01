using System.Collections.Generic;
using TrainIdle.Data;
using UnityEngine;
using Image = UnityEngine.UI.Image;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Draws a <see cref="ParallaxBackgroundDef"/> in the bottom strip with pooled UI Images: one container per layer
    /// under <see cref="backRoot"/> (behind the rails and train) or <see cref="frontRoot"/> (in front of them).
    /// <see cref="BottomStripWorldView"/> calls <see cref="Tick"/> every frame with the ground scroll distance.
    /// Edits to the asset (Parallax Simulator, Inspector) rebuild it live, also in Play mode.
    /// <para>
    /// Edit mode: the same scenery is drawn in the Scene and Game views (use "Preview scroll" to slide along), so the
    /// editor shows exactly what the game shows. The layer / tile objects are generated from the asset and are not
    /// saved with the scene: change the scenery in the Parallax Simulator, not by moving the tiles.
    /// </para>
    /// </summary>
    [ExecuteAlways]
    public sealed class ParallaxBackgroundView : MonoBehaviour
    {
        [SerializeField] private ParallaxBackgroundDef background;
        [SerializeField] private RectTransform backRoot;
        [SerializeField] private RectTransform frontRoot;
        [SerializeField] private Image backgroundFill;
        [Tooltip("Where Ground layers go (between the station and the train). Empty = behind the train with the scenery.")]
        [SerializeField] private RectTransform groundRoot;
        [Tooltip("The strip's built-in grass, ballast, sleepers and rails: hidden while the background draws its own ground (Own ground).")]
        [SerializeField] private List<GameObject> builtInGround = new List<GameObject>();
        [Header("Smooth movement")]
        [Tooltip("Shader material that lets pixel art glide between pixels (TrainIdle/UI/Pixel Art Smooth). Empty = whole-pixel steps.")]
        [SerializeField] private Material smoothMaterial;
        [Tooltip("Other moving things in the strip that should glide too (the station). Their images get the smooth material.")]
        [SerializeField] private List<GameObject> smoothExtras = new List<GameObject>();

#pragma warning disable CS0414 // used by the Edit-mode preview only (not in builds)
        [Header("Editor preview (Edit mode only)")]
        [Tooltip("Draw the scenery in the Scene / Game view while not playing, exactly as in the game.")]
        [SerializeField] private bool previewInEditMode = true;
        [Tooltip("Pixels the train has travelled: slide to see the scenery further along.")]
        [SerializeField] private float previewScroll;
        [Tooltip("Seconds of drift (clouds) for the preview.")]
        [SerializeField] private float previewTime;
        [Tooltip("The town at the platform in the preview: layers with a building kit show its houses. Empty = the first station.")]
        [SerializeField] private StationDef previewTown;

        private ParallaxBackgroundDef shown;
        private int shownVersion = -1;
        private int shownGroups = -1;
        private ParallaxBackgroundDef overrideBackground;
        private readonly List<LayerView> layerViews = new List<LayerView>();
        private readonly List<ParallaxPlacement> placements = new List<ParallaxPlacement>();
        private readonly ParallaxSimulation simulation = new ParallaxSimulation();
        private float lastWidth = 1264f, lastHeight = 230f;
        private float viewLook, viewMargin;
        private TrainLookDef trainLook;
        private LayerView trackView;
        private int shownLookVersion = -1;
        private bool previewDirty = true;
        private float previewWidth = -1f;
        private int previewHouses;
#pragma warning restore CS0414

        private sealed class LayerView
        {
            public ParallaxLayerDef Layer;
            public RectTransform Root;
            public readonly List<Image> Images = new List<Image>();

            // Day, night and weather (SkyView): one lit material per sprite sheet, and the shadows on the ground.
            public ParallaxLightKind Kind;
            public bool ThrowsShadow;
            public readonly Dictionary<Texture, Material> Lit = new Dictionary<Texture, Material>();
            public readonly List<SkyShadow> Shadows = new List<SkyShadow>();
        }

        private SkyView sky;
        private bool lit;               // the layers are in the light of the sky
        private RectTransform shadowRoot;
        private bool recheck;           // light maps are looked over once a second (they are lost when the graphics card restarts)
        private float recheckIn;

        public RectTransform BackRoot => backRoot;
        public RectTransform FrontRoot => frontRoot;
        public IReadOnlyList<GameObject> SmoothExtras => smoothExtras;

        /// <summary>Height of the top of the rails (px above the bottom of the world): shadows and splashes start there.</summary>
        public float GroundLine
        {
            get
            {
                ParallaxBackgroundDef def = Active;
                if (WantsTrack(def)) return trainLook.track.y + trainLook.track.sprite.rect.height * Mathf.Max(0.05f, trainLook.track.scale);
                if (def != null)
                    foreach (ParallaxLayerDef l in def.layers)
                        if (l != null && l.enabled && l.isGround && l.sprite != null && l.groundRole == ParallaxGroundRole.Rails) return l.y + def.SpriteSize(l).y;
                return trainLook != null ? trainLook.trainHeight + 4f : 33f;
            }
        }

        private readonly Vector3[] groundCorners = new Vector3[4];

        /// <summary>
        /// Height of the ground things stand on beside the track (px above the bottom of the world), whatever the
        /// background: its own ground, else the strip's built-in one, and never under the rails.
        /// </summary>
        public float GroundSurface
        {
            get
            {
                ParallaxBackgroundDef def = Active;
                float best = GroundLine;
                if (def != null && def.customGround) return Mathf.Max(best, def.GroundSurface);
                foreach (GameObject go in builtInGround)
                {
                    if (go == null || !go.activeInHierarchy || backRoot == null) continue;
                    ((RectTransform)go.transform).GetWorldCorners(groundCorners);
                    best = Mathf.Max(best, backRoot.InverseTransformPoint(groundCorners[1]).y - backRoot.rect.yMin);
                }
                return best;
            }
        }

        /// <summary>The default background (the strip's own).</summary>
        public ParallaxBackgroundDef Background => background;
        /// <summary>What's shown now (the region's override, else the default background).</summary>
        public ParallaxBackgroundDef ActiveBackground => Active;
        /// <summary>What is drawn now (a region override or the default).</summary>
        public ParallaxBackgroundDef Active => overrideBackground != null ? overrideBackground : background;
        public bool HasBackground => Active != null;

        public void Configure(RectTransform back, RectTransform front, Image fill)
        {
            backRoot = back;
            frontRoot = front;
            backgroundFill = fill;
        }

        /// <summary>Smooth (sub-pixel) movement: the shader material and the extra moving objects to apply it to.</summary>
        public void ConfigureSmooth(Material material, List<GameObject> extras)
        {
            smoothMaterial = material;
            smoothExtras = extras ?? new List<GameObject>();
            shown = null; // rebuild with the new material
        }

        public Material SmoothMaterial => smoothMaterial;

        private Material LayerMaterial => shown != null && !shown.snapToPixels ? smoothMaterial : null;

        /// <summary>
        /// The canvas snaps everything to whole pixels (Pixel Perfect). For smooth scrolling the strip's moving parts get
        /// their own nested canvas with that turned off, and the sharp-but-smooth pixel shader.
        /// </summary>
        private void ApplySmoothing(ParallaxBackgroundDef def)
        {
            bool smooth = def != null && !def.snapToPixels && smoothMaterial != null;
            foreach (RectTransform r in new[] { backRoot, frontRoot, groundRoot })
                if (r != null) SetSnap(r.gameObject, smooth, false);
            foreach (GameObject g in builtInGround) if (g != null) SetSnap(g, smooth, true);
            foreach (GameObject g in smoothExtras) if (g != null) SetSnap(g, smooth, true);
        }

        private void SetSnap(GameObject go, bool smooth, bool images)
        {
            Canvas c = go.GetComponent<Canvas>();
            if (c == null && Application.isPlaying && smooth)
            {
                c = go.AddComponent<Canvas>();
                if (go.GetComponent<UnityEngine.UI.GraphicRaycaster>() == null) go.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            }
            if (c != null)
            {
                if (!c.overridePixelPerfect) c.overridePixelPerfect = true;
                if (c.pixelPerfect != !smooth) c.pixelPerfect = !smooth;
                PixelEdges.Channel(c);
            }
            if (!images) return;
            foreach (Image img in go.GetComponentsInChildren<Image>(true))
            {
                if (smooth) PixelEdges.On(img);
                bool custom = img.material != img.defaultMaterial && img.material != smoothMaterial;
                if (custom) continue; // keep any other material someone set on purpose
                Material want = smooth ? smoothMaterial : null;
                if ((want == null && img.material == img.defaultMaterial) || img.material == want) continue;
                img.material = want;
            }
        }

        /// <summary>Ground layers' container and the strip's built-in ground objects (hidden when a background has its own ground).</summary>
        public void ConfigureGround(RectTransform ground, List<GameObject> builtIn)
        {
            groundRoot = ground;
            builtInGround = builtIn ?? new List<GameObject>();
            shownVersion = -1;
        }

        public RectTransform GroundRoot => groundRoot;

        /// <summary>True while the active background draws its own ground.</summary>
        public bool UsesOwnGround => Active != null && Active.customGround;

        public void SetBackground(ParallaxBackgroundDef def)
        {
            background = def;
            shownVersion = -1;
        }

        /// <summary>Region backgrounds win over the default; null goes back to the default.</summary>
        public void SetOverride(ParallaxBackgroundDef def)
        {
            if (overrideBackground == def) return;
            overrideBackground = def;
            shownVersion = -1;
        }

        /// <summary>
        /// Where the stations are: the one the train left or is docked at, and the next one. Layers with Towns ▸ "More near
        /// towns" thicken around them, and layers with a building kit show each town's own street.
        /// </summary>
        public void SetTowns(ParallaxTown previous, ParallaxTown next, float dockX, float motion) => simulation.SetTowns(previous, next, dockX, motion);

        /// <summary>
        /// Look-around offset (canvas px, + = looking ahead / right) and how far past each side of the strip the scenery
        /// is kept generated. Each layer moves by its own parallax (far mountains barely, ground fully).
        /// </summary>
        public void SetView(float look, float margin)
        {
            viewLook = look;
            viewMargin = Mathf.Max(0f, margin);
        }

        /// <summary>Positions every layer for a ground scroll distance (pixels) and a time (seconds, for drift).</summary>
        public void Tick(float groundScroll, float time) => Tick(groundScroll, time, groundScroll);

        /// <summary>
        /// Like <see cref="Tick(float, float)"/>, with the rails' own scroll for Ground layers (<paramref name="railScroll"/>):
        /// the scenery can be slowed in Settings, the ground under the train always moves with the rails.
        /// </summary>
        public void Tick(float sceneryScroll, float time, float railScroll)
        {
            ParallaxBackgroundDef def = Active;
            // Rebuild (destroy + recreate every layer and tile) only when the layer list changes shape. A plain edit
            // (a slider in the simulator, every frame while dragging) just refreshes the existing layers.
            if (def != shown || NeedsRebuild(def)) Rebuild(def);
            else if (def != null && def.Version != shownVersion) Refresh(def);
            UpdateBuiltInGround(def);
            if (def == null || backRoot == null) return;
            UpdateLight();

            float width = backRoot.rect.width;
            float height = backRoot.rect.height;
            lastWidth = width;
            lastHeight = height;
            simulation.Margin = viewMargin * 1.5f;
            simulation.Advance(def, sceneryScroll, time, width, height, railScroll);
            foreach (LayerView lv in layerViews)
            {
                float layerScroll = lv.Layer.isGround && !lv.Layer.inFrontOfTrain ? railScroll : sceneryScroll;
                // Camera pan: each layer slides by its depth; generate far enough out that panning never shows an edge.
                float depth = def.LookDepth(lv.Layer);
                if (lv.Root != null)
                {
                    Vector2 rp = lv.Root.anchoredPosition;
                    float rx = -viewLook * depth;
                    if (!Mathf.Approximately(rp.x, rx)) lv.Root.anchoredPosition = new Vector2(rx, rp.y);
                }
                if (lit && lv.Kind == ParallaxLightKind.Sky) continue; // SkyView draws the sky
                float reach = viewMargin * Mathf.Max(1f, Mathf.Abs(depth));
                simulation.GetPlacements(def, lv.Layer, layerScroll, time, -reach, width + reach, height, placements);
                if (lit && lv.Kind == ParallaxLightKind.Cloud) AddClouds(def, lv.Layer, layerScroll, time, -reach, width + reach, height);
                if (lv.Kind == ParallaxLightKind.Sky && lv.Layer.mode == ParallaxLayerMode.Tile) StretchUp(height);
                DrawImages(lv, def.snapToPixels);
                if (!lit) continue;
                float moved = ParallaxBackgroundDef.LayerScroll(lv.Layer, layerScroll, time) + viewLook * depth;
                foreach (Material m in lv.Lit.Values) SkyView.Move(m, moved);
                DrawShadows(lv, -viewLook * depth);
            }
            TickTrack(def, railScroll, time, width, height);
        }

        // ------------------------------------------------------------------ Day, night and weather

        /// <summary>A painted sky fills the picture up to the top, however high the sky is set.</summary>
        private void StretchUp(float top)
        {
            for (int i = 0; i < placements.Count; i++)
            {
                ParallaxPlacement p = placements[i];
                p.Height = Mathf.Max(p.Height, top - p.Y);
                placements[i] = p;
            }
        }

        private readonly List<ParallaxPlacement> moreClouds = new List<ParallaxPlacement>();

        /// <summary>
        /// Grey weather brings more of the layer's own clouds: other stretches of the same layer on top of it, a bit higher.
        /// They fade in one after the other while the sky closes, and out again when it opens.
        /// </summary>
        private void AddClouds(ParallaxBackgroundDef def, ParallaxLayerDef layer, float scroll, float time, float xMin, float xMax, float height)
        {
            float amount = sky.MoreClouds;
            if (amount <= 0.001f || layer.mode == ParallaxLayerMode.Stretch || layer.mode == ParallaxLayerMode.Occasional || layer.buildings != null) return;
            for (int set = 0; set < 3; set++)
            {
                float here = Mathf.Clamp01(amount * 1.8f - set * 0.4f); // the second and third stretch need a greyer sky
                if (here <= 0f) break;
                def.GetPlacements(layer, scroll, time, xMin, xMax, height, moreClouds, 733f * (set + 1));
                foreach (ParallaxPlacement cloud in moreClouds)
                {
                    float turn = ParallaxBackgroundDef.Hash01(layer.seed + 577 * (set + 1), cloud.CopyId);
                    float seen = Mathf.Clamp01((here * 1.25f - turn) / 0.25f);
                    if (seen <= 0.01f) continue;
                    ParallaxPlacement p = cloud;
                    p.Y += Mathf.Round(ParallaxBackgroundDef.Hash01(layer.seed + 31 * set, cloud.CopyId) * 26f - 4f);
                    if (turn * 7f % 1f > 0.5f) p.Flip = !p.Flip;
                    p.Fade = 1f - (1f - p.Fade) * seen;
                    placements.Add(p);
                }
            }
        }

        /// <summary>Follows the sky being switched on and off: lit materials, the painted sky and the shadows on the ground.</summary>
        private void UpdateLight()
        {
            if (sky == null) sky = GetComponentInParent<SkyView>(true);
            bool on = sky != null && sky.IsOn;
            recheckIn -= Application.isPlaying ? Time.unscaledDeltaTime : 1f;
            recheck = recheckIn <= 0f;
            if (recheck) recheckIn = 1f;
            if (on == lit) return;
            lit = on;
            foreach (LayerView lv in layerViews)
            {
                if (lv.Root != null && lv.Kind == ParallaxLightKind.Sky) lv.Root.gameObject.SetActive(!on);
                if (!on) Unlight(lv);
            }
            if (trackView != null && !on) Unlight(trackView);
            if (!on && shadowRoot != null) { DestroyObject(shadowRoot.gameObject); shadowRoot = null; }
        }

        private void Unlight(LayerView lv)
        {
            Material plain = LayerMaterial;
            foreach (Image i in lv.Images) if (i != null) i.material = plain;
            lv.Shadows.Clear();
            DropMaterials(lv);
        }

        private static void DropMaterials(LayerView lv)
        {
            foreach (Material m in lv.Lit.Values)
            {
                if (m == null) continue;
                if (Application.isPlaying) Destroy(m);
                else DestroyImmediate(m);
            }
            lv.Lit.Clear();
        }

        /// <summary>What the layer is for the light; looked up once per build and after every edit.</summary>
        private void Describe(LayerView lv, ParallaxBackgroundDef def)
        {
            lv.Kind = SkyLayers.KindOf(lv.Layer);
            lv.ThrowsShadow = SkyLayers.ThrowsShadow(lv.Layer);
            foreach (Material m in lv.Lit.Values) if (m != null) SkyView.Describe(m, lv.Layer, lv.Kind, sky != null ? sky.Def : null);
            if (lv.Root != null && lv != trackView && lv.Root.gameObject.activeSelf == (lit && lv.Kind == ParallaxLightKind.Sky))
                lv.Root.gameObject.SetActive(!(lit && lv.Kind == ParallaxLightKind.Sky));
        }

        private Material LitMaterial(LayerView lv, Sprite sprite, bool changed)
        {
            if (sprite == null || sprite.texture == null || lv.Kind == ParallaxLightKind.None) return LayerMaterial;
            bool made = !lv.Lit.TryGetValue(sprite.texture, out Material m) || m == null;
            if (made)
            {
                if (lv.Lit.Count > 24) SweepMaterials(lv); // houses of towns left behind
                m = sky.NewLayerMaterial(lv.Layer, lv.Kind);
                lv.Lit[sprite.texture] = m;
            }
            if (made || changed || recheck) sky.Light(m, sprite);
            return m;
        }

        private static readonly List<Texture> goneTextures = new List<Texture>();

        private static void SweepMaterials(LayerView lv)
        {
            goneTextures.Clear();
            foreach (KeyValuePair<Texture, Material> kv in lv.Lit) if (kv.Key == null) goneTextures.Add(kv.Key);
            foreach (Texture t in goneTextures)
            {
                Material m = lv.Lit[t];
                lv.Lit.Remove(t);
                if (m == null) continue;
                if (Application.isPlaying) Destroy(m);
                else DestroyImmediate(m);
            }
        }

        /// <summary>Shadows of the layer's sprites (trees, fences, houses near the track) on the ground in front of them.</summary>
        private void DrawShadows(LayerView lv, float slide)
        {
            bool show = lv.ThrowsShadow && sky.HasShadows;
            if (!show && lv.Shadows.Count == 0) return;
            RectTransform parent = groundRoot != null ? groundRoot : backRoot;
            if (shadowRoot == null)
            {
                lv.Shadows.Clear();
                GameObject go = new GameObject("Layer_Shadows", typeof(RectTransform));
                if (!Application.isPlaying) go.hideFlags = HideFlags.DontSave;
                shadowRoot = (RectTransform)go.transform;
                shadowRoot.SetParent(parent, false);
                shadowRoot.anchorMin = Vector2.zero;
                shadowRoot.anchorMax = Vector2.one;
                shadowRoot.offsetMin = Vector2.zero;
                shadowRoot.offsetMax = Vector2.zero;
            }
            int at = shadowRoot.parent.childCount - (trackView != null && trackView.Root != null && trackView.Root.parent == parent ? 2 : 1);
            if (at >= 0 && shadowRoot.GetSiblingIndex() != at) shadowRoot.SetSiblingIndex(at); // over the ground, under the rails
            Material material = show ? sky.GroundShadow(GroundLine) : null;
            int count = show ? placements.Count : 0;
            for (int i = 0; i < Mathf.Max(count, lv.Shadows.Count); i++)
            {
                SkyShadow s = i < lv.Shadows.Count ? lv.Shadows[i] : null;
                Sprite sprite = i < count ? lv.Layer.SpriteFor(placements[i]) : null;
                if (sprite == null) { if (s != null && s.enabled) s.enabled = false; continue; }
                if (s == null)
                {
                    s = SkyView.NewShadow("Shadow", shadowRoot, material);
                    if (i < lv.Shadows.Count) lv.Shadows[i] = s;
                    else lv.Shadows.Add(s);
                }
                if (!s.enabled) s.enabled = true;
                if (s.material != material) s.material = material;
                ParallaxPlacement p = placements[i];
                SkyView.Lay(s, sprite, new Vector2(p.X + slide, p.Y), new Vector2(Mathf.Round(p.Width), Mathf.Round(p.Height)), p.Flip);
                Color c = new Color(1f, 1f, 1f, p.ColorFor(lv.Layer.tint).a);
                if (s.color != c) s.color = c;
            }
        }

        /// <summary>Puts <see cref="placements"/> on the layer's pooled images (sprite, position, size, mirror, colour).</summary>
        private void DrawImages(LayerView lv, bool snap)
        {
            EnsureImages(lv, placements.Count);
            for (int i = 0; i < lv.Images.Count; i++)
            {
                Image img = lv.Images[i];
                bool show = i < placements.Count;
                if (img.enabled != show) img.enabled = show;
                if (show && !img.gameObject.activeSelf) img.gameObject.SetActive(true);
                if (!show) continue;
                ParallaxPlacement p = placements[i];
                Sprite s = lv.Layer.SpriteFor(p);
                bool other = img.sprite != s;
                if (other) img.sprite = s;
                if (lit)
                {
                    Material m = LitMaterial(lv, s, other);
                    if (img.material != m) img.material = m;
                }
                RectTransform rt = img.rectTransform;
                // Pivot is bottom-centre so mirroring keeps the copy in place. Smooth (sub-pixel) unless the background snaps.
                Vector2 pos = new Vector2(p.X + p.Width * 0.5f, p.Y);
                if (snap) pos = new Vector2(Mathf.Round(pos.x), Mathf.Round(pos.y));
                rt.anchoredPosition = pos;
                Vector2 size = new Vector2(Mathf.Round(p.Width), Mathf.Round(p.Height));
                if (rt.sizeDelta != size) rt.sizeDelta = size;
                Vector3 scale = new Vector3(p.Flip ? -1f : 1f, 1f, 1f);
                if (rt.localScale != scale) rt.localScale = scale;
                Color c = p.ColorFor(lv.Layer.tint);
                if (img.color != c) img.color = c;
                // The number belongs to the house, not to the pooled image, so its light stays when houses before it leave.
                if (lit && lv.Kind == ParallaxLightKind.Thing && img.TryGetComponent(out PixelEdges edges))
                    edges.SetLife(BuildingGenerator.Mix(p.CopyId), PixelEdges.Life.Building);
            }
        }

        // ------------------------------------------------------------------ Global track

        /// <summary>Shared train look (holds the global track). Set by the strip every frame; the editor preview finds it itself.</summary>
        public void SetTrainLook(TrainLookDef look) => trainLook = look;

        private bool WantsTrack(ParallaxBackgroundDef def) => trainLook != null && trainLook.HasTrack && def != null && !def.hideGlobalTrack;

        /// <summary>The global track: its own container, last in the ground container (over the ground, under the train).</summary>
        private void TickTrack(ParallaxBackgroundDef def, float railScroll, float time, float width, float height)
        {
            bool want = WantsTrack(def);
            if (!want)
            {
                if (trackView != null) { DropMaterials(trackView); if (trackView.Root != null) DestroyObject(trackView.Root.gameObject); trackView = null; }
                return;
            }
            RectTransform parent = groundRoot != null ? groundRoot : backRoot;
            if (trackView == null || trackView.Root == null)
            {
                GameObject go = new GameObject("Layer_Track (global)", typeof(RectTransform));
                if (!Application.isPlaying) go.hideFlags = HideFlags.DontSave;
                RectTransform rt = (RectTransform)go.transform;
                rt.SetParent(parent, false);
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                trackView = new LayerView { Root = rt };
            }
            trackView.Layer = trainLook.track;
            trackView.Kind = ParallaxLightKind.Thing; // steel and wood never turn green
            if (trackView.Root.GetSiblingIndex() != trackView.Root.parent.childCount - 1) trackView.Root.SetAsLastSibling();
            Vector2 rp = trackView.Root.anchoredPosition;
            if (!Mathf.Approximately(rp.x, -viewLook)) trackView.Root.anchoredPosition = new Vector2(-viewLook, rp.y);
            trainLook.GetTrackPlacements(railScroll, time, -viewMargin, width + viewMargin, height, placements);
            DrawImages(trackView, def.snapToPixels);
            if (lit) foreach (Material m in trackView.Lit.Values) SkyView.Move(m, ParallaxBackgroundDef.LayerScroll(trackView.Layer, railScroll, time) + viewLook);
        }

        /// <summary>
        /// Picks up edits without rebuilding: points each layer container at its (possibly re-created or reordered)
        /// layer, renames it, and re-applies the fill colour and smoothing. Tiles are re-placed by the next Tick.
        /// </summary>
        private void Refresh(ParallaxBackgroundDef def)
        {
            shownVersion = def.Version;
#if UNITY_EDITOR
            def.MeasureGround();
#endif
            int k = 0;
            for (int pass = 0; pass < 3; pass++)
            for (int i = 0; i < def.layers.Count; i++)
            {
                ParallaxLayerDef layer = def.layers[i];
                if (layer == null || layer.DrawGroup != pass || k >= layerViews.Count) continue;
                LayerView lv = layerViews[k++];
                lv.Layer = layer;
                if (lv.Root != null)
                {
                    string name = $"Layer_{i}_{layer.name}";
                    if (lv.Root.name != name) lv.Root.name = name;
                    lv.Root.SetAsLastSibling(); // in pass order, so a reordered layer list draws in the new order
                }
                Describe(lv, def);
            }
            if (backgroundFill != null)
            {
                bool fill = def.backgroundColor.a > 0.001f;
                if (backgroundFill.gameObject.activeSelf != fill) backgroundFill.gameObject.SetActive(fill);
                if (fill) backgroundFill.color = def.backgroundColor;
            }
            ApplySmoothing(def);
        }

        /// <summary>Layer list changed shape (added / removed / moved front-back) since the last build.</summary>
        private bool NeedsRebuild(ParallaxBackgroundDef def)
        {
            if (def == null) return false;
            int enabled = 0;
            foreach (ParallaxLayerDef l in def.layers) if (l != null) enabled++;
            return enabled != layerViews.Count || GroupSignature(def) != shownGroups;
        }

        /// <summary>Changes when a layer moves between scenery / ground / front (needs other containers).</summary>
        private static int GroupSignature(ParallaxBackgroundDef def)
        {
            if (def == null) return 0;
            unchecked
            {
                int h = 17;
                foreach (ParallaxLayerDef l in def.layers) h = h * 31 + (l == null ? 7 : l.DrawGroup + 1);
                return h;
            }
        }

        private void UpdateBuiltInGround(ParallaxBackgroundDef def)
        {
            if (builtInGround == null) return;
            bool show = def == null || !def.customGround;
            bool track = WantsTrack(def);
            foreach (GameObject go in builtInGround)
            {
                if (go == null) continue;
                bool isTrack = go.name.IndexOf("Rail", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                               go.name.IndexOf("Sleeper", System.StringComparison.OrdinalIgnoreCase) >= 0;
                bool on = show && !(isTrack && track); // the global track replaces the built-in rail and sleepers
                if (go.activeSelf != on) go.SetActive(on);
            }
        }

        private void Rebuild(ParallaxBackgroundDef def)
        {
            shown = def;
            shownVersion = def != null ? def.Version : -1;
            shownGroups = GroupSignature(def);
#if UNITY_EDITOR
            if (def != null) def.MeasureGround();
#endif
            DropLayers();

            if (backgroundFill != null)
            {
                bool fill = def != null && def.backgroundColor.a > 0.001f;
                backgroundFill.gameObject.SetActive(fill);
                if (fill) backgroundFill.color = def.backgroundColor;
            }
            ApplySmoothing(def);
            if (def == null || backRoot == null) return;

            // Scenery first, then ground (so ground draws over all scenery even when it shares the back container), then front.
            for (int pass = 0; pass < 3; pass++)
            for (int i = 0; i < def.layers.Count; i++)
            {
                ParallaxLayerDef layer = def.layers[i];
                if (layer == null || layer.DrawGroup != pass) continue;
                RectTransform parent = pass == 2 && frontRoot != null ? frontRoot
                    : pass == 1 && groundRoot != null ? groundRoot
                    : backRoot;
                GameObject go = new GameObject($"Layer_{i}_{layer.name}", typeof(RectTransform));
                if (!Application.isPlaying) go.hideFlags = HideFlags.DontSave;
                RectTransform rt = (RectTransform)go.transform;
                rt.SetParent(parent, false);
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                LayerView view = new LayerView { Layer = layer, Root = rt };
                layerViews.Add(view);
                Describe(view, def);
            }
        }

        private void EnsureImages(LayerView lv, int count)
        {
            while (lv.Images.Count < count)
            {
                GameObject go = new GameObject("Tile", typeof(RectTransform));
                if (!Application.isPlaying) go.hideFlags = HideFlags.DontSave;
                RectTransform rt = (RectTransform)go.transform;
                rt.SetParent(lv.Root, false);
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.zero;
                rt.pivot = new Vector2(0.5f, 0f);
                Image img = go.AddComponent<Image>();
                img.raycastTarget = false;
                img.preserveAspect = false;
                go.AddComponent<PixelEdges>();
                Material m = LayerMaterial;
                if (m != null && !lit) img.material = m;
                lv.Images.Add(img);
            }
        }

        private static void DestroyObject(GameObject go)
        {
            if (Application.isPlaying) Destroy(go);
            else DestroyImmediate(go);
        }

        private void OnDestroy()
        {
            simulation.Dispose();
            foreach (LayerView lv in layerViews) DropMaterials(lv);
            if (trackView != null) DropMaterials(trackView);
        }

        private void DropLayers()
        {
            foreach (LayerView lv in layerViews)
            {
                DropMaterials(lv);
                if (lv.Root != null) DestroyObject(lv.Root.gameObject);
            }
            layerViews.Clear();
            if (trackView != null)
            {
                DropMaterials(trackView);
                if (trackView.Root != null) DestroyObject(trackView.Root.gameObject);
            }
            trackView = null;
            if (shadowRoot != null) DestroyObject(shadowRoot.gameObject);
            shadowRoot = null;
        }

        /// <summary>Removes the generated layers (edit-mode preview off / component disabled).</summary>
        public void ClearGenerated()
        {
            DropLayers();
            shown = null;
            shownVersion = -1;
            // Leftovers from an earlier session (e.g. after a script reload) are found by their flags.
            foreach (RectTransform root in new[] { backRoot, frontRoot, groundRoot })
            {
                if (root == null || Application.isPlaying) continue;
                for (int i = root.childCount - 1; i >= 0; i--)
                {
                    GameObject c = root.GetChild(i).gameObject;
                    if ((c.hideFlags & HideFlags.DontSaveInEditor) != 0 && c.name.StartsWith("Layer_")) DestroyImmediate(c);
                }
            }
        }

#if UNITY_EDITOR
        private void OnEnable()
        {
            if (Application.isPlaying) return;
            previewDirty = true;
            UnityEditor.EditorApplication.update -= EditorTick;
            UnityEditor.EditorApplication.update += EditorTick;
        }

        private void OnDisable()
        {
            UnityEditor.EditorApplication.update -= EditorTick;
            UpdateBuiltInGround(null); // the strip's own ground comes back while this is off
            if (Application.isPlaying) return;
            simulation.Dispose(); // also before scripts reload: the houses' textures would stay behind
            previewDirty = true;
            // Not while Unity is deactivating the hierarchy: clean up on the next editor tick.
            UnityEditor.EditorApplication.delayCall += () =>
            {
                if (this != null && !isActiveAndEnabled && !Application.isPlaying) ClearGenerated();
            };
        }

        private void OnValidate() => previewDirty = true;

        /// <summary>
        /// The train stands at a station in the edited scene, so that town's houses are there too. Returns a number that
        /// changes when they look different (a building kit or the town was edited).
        /// </summary>
        private int PreviewTown(ParallaxBackgroundDef def)
        {
            if (def == null || !def.layers.Exists(l => l != null && l.buildings != null)) return 0;
            if (previewTown == null)
            {
                foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:StationDef"))
                {
                    previewTown = UnityEditor.AssetDatabase.LoadAssetAtPath<StationDef>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
                    if (previewTown != null) break;
                }
            }
            BottomStripWorldView strip = GetComponentInParent<BottomStripWorldView>();
            float dock = strip != null ? strip.DockedStationX : 580f;
            ParallaxTown town = ParallaxTown.At(dock, previewTown, previewTown != null ? previewTown.MaxTownLevel : 0);
            simulation.SetTowns(town, town, dock);
            unchecked
            {
                int h = town.Seed;
                foreach (ParallaxLayerDef l in def.layers) if (l != null && l.buildings != null) h = h * 31 + l.buildings.Version;
                if (previewTown == null) return h;
                if (previewTown.BuildingKit != null) h = h * 31 + previewTown.BuildingKit.Version;
                foreach (string s in previewTown.BuildingStyles) h = h * 31 + BuildingGenerator.Hash(s);
                return h;
            }
        }

        /// <summary>Draws the edited scene again (the sky changed).</summary>
        public void MarkPreviewDirty() => previewDirty = true;

        private float scrubScroll, scrubTime; // not saved with the scene

        /// <summary>Preview only: slides the edited scene along (the Sky And Weather window while it plays).</summary>
        public void ScrubPreview(float pixels, float seconds)
        {
            scrubScroll += pixels;
            scrubTime += seconds;
            previewDirty = true;
        }

        /// <summary>Edit-mode redraw when the asset, the strip size or the preview sliders change.</summary>
        private void EditorTick()
        {
            if (this == null) { UnityEditor.EditorApplication.update -= EditorTick; return; }
            if (Application.isPlaying || !isActiveAndEnabled) return;
            if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (trainLook == null)
            {
                GameBalance bal = UnityEditor.AssetDatabase.LoadAssetAtPath<GameBalance>("Assets/_Project/Data/GameBalance.asset");
                if (bal != null) trainLook = bal.trainLook;
            }
            BottomStripWorldView strip = GetComponentInParent<BottomStripWorldView>();
            if (strip != null)
            {
                strip.FollowTrainHeight(trainLook);
                strip.FollowGround();
            }
            if (!previewInEditMode)
            {
                if (layerViews.Count > 0) ClearGenerated();
                return;
            }
            ParallaxBackgroundDef def = Active;
            float width = backRoot != null ? backRoot.rect.width : 0f;
            int lookVersion = trainLook != null ? trainLook.Version : -1;
            int houses = PreviewTown(def);
            bool changed = previewDirty || houses != previewHouses || def != shown || (def != null && def.Version != shownVersion) || NeedsRebuild(def) ||
                           !Mathf.Approximately(width, previewWidth) || lookVersion != shownLookVersion;
            shownLookVersion = lookVersion;
            if (!changed) return;
            previewDirty = false;
            previewWidth = width;
            previewHouses = houses;
            if (layerViews.Count == 0) ClearGenerated(); // drop leftovers before building fresh
            Tick(previewScroll + scrubScroll, previewTime + scrubTime);
            if (sky != null) sky.MarkPreviewDirty(); // it draws over and under the new layers
            UnityEditor.SceneView.RepaintAll();
            UnityEditor.EditorApplication.QueuePlayerLoopUpdate();
        }
#endif

        /// <summary>
        /// Makes an Occasional layer appear right now (e.g. birds when the train leaves a station, fireworks on a
        /// level-up). Matches the layer's name, case-insensitive. Returns false if the active background has no such layer.
        /// </summary>
        public bool TriggerEvent(string layerName)
        {
            ParallaxBackgroundDef def = Active;
            if (def == null || string.IsNullOrEmpty(layerName)) return false;
            foreach (ParallaxLayerDef layer in def.layers)
            {
                if (layer == null || layer.mode != ParallaxLayerMode.Occasional) continue;
                if (!string.Equals(layer.name, layerName, System.StringComparison.OrdinalIgnoreCase)) continue;
                simulation.Trigger(def, layer, lastWidth, lastHeight);
                return true;
            }
            return false;
        }
    }
}
