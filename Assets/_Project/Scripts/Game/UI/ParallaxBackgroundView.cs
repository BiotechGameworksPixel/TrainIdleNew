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
    /// </summary>
    public sealed class ParallaxBackgroundView : MonoBehaviour
    {
        [SerializeField] private ParallaxBackgroundDef background;
        [SerializeField] private RectTransform backRoot;
        [SerializeField] private RectTransform frontRoot;
        [SerializeField] private Image backgroundFill;

        private ParallaxBackgroundDef shown;
        private int shownVersion = -1;
        private ParallaxBackgroundDef overrideBackground;
        private readonly List<LayerView> layerViews = new List<LayerView>();
        private readonly List<ParallaxPlacement> placements = new List<ParallaxPlacement>();
        private readonly ParallaxSimulation simulation = new ParallaxSimulation();
        private float lastWidth = 1264f, lastHeight = 230f;

        private sealed class LayerView
        {
            public ParallaxLayerDef Layer;
            public RectTransform Root;
            public readonly List<Image> Images = new List<Image>();
        }

        /// <summary>The default background (the strip's own).</summary>
        public ParallaxBackgroundDef Background => background;
        /// <summary>What is drawn now (a region override or the default).</summary>
        public ParallaxBackgroundDef Active => overrideBackground != null ? overrideBackground : background;
        public bool HasBackground => Active != null;

        public void Configure(RectTransform back, RectTransform front, Image fill)
        {
            backRoot = back;
            frontRoot = front;
            backgroundFill = fill;
        }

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

        /// <summary>Positions every layer for a ground scroll distance (pixels) and a time (seconds, for drift).</summary>
        public void Tick(float groundScroll, float time)
        {
            ParallaxBackgroundDef def = Active;
            if (def != shown || (def != null && def.Version != shownVersion) || NeedsRebuild(def)) Rebuild(def);
            if (def == null || backRoot == null) return;

            float width = backRoot.rect.width;
            float height = backRoot.rect.height;
            lastWidth = width;
            lastHeight = height;
            simulation.Advance(def, groundScroll, time, width, height);
            foreach (LayerView lv in layerViews)
            {
                simulation.GetPlacements(def, lv.Layer, groundScroll, time, width, height, placements);
                EnsureImages(lv, placements.Count);
                for (int i = 0; i < lv.Images.Count; i++)
                {
                    Image img = lv.Images[i];
                    bool show = i < placements.Count;
                    if (img.gameObject.activeSelf != show) img.gameObject.SetActive(show);
                    if (!show) continue;
                    ParallaxPlacement p = placements[i];
                    Sprite s = lv.Layer.GetSprite(p.Variant);
                    if (img.sprite != s) img.sprite = s;
                    RectTransform rt = img.rectTransform;
                    // Pivot is bottom-centre so mirroring keeps the copy in place.
                    rt.anchoredPosition = new Vector2(Mathf.Round(p.X + p.Width * 0.5f), Mathf.Round(p.Y));
                    rt.sizeDelta = new Vector2(Mathf.Round(p.Width), Mathf.Round(p.Height));
                    rt.localScale = new Vector3(p.Flip ? -1f : 1f, 1f, 1f);
                    Color c = p.ColorFor(lv.Layer.tint);
                    if (img.color != c) img.color = c;
                }
            }
        }

        /// <summary>Layer list changed shape (added / removed / moved front-back) since the last build.</summary>
        private bool NeedsRebuild(ParallaxBackgroundDef def)
        {
            if (def == null) return false;
            int enabled = 0;
            foreach (ParallaxLayerDef l in def.layers) if (l != null) enabled++;
            return enabled != layerViews.Count;
        }

        private void Rebuild(ParallaxBackgroundDef def)
        {
            shown = def;
            shownVersion = def != null ? def.Version : -1;
            foreach (LayerView lv in layerViews)
                if (lv.Root != null) Destroy(lv.Root.gameObject);
            layerViews.Clear();

            if (backgroundFill != null)
            {
                bool fill = def != null && def.backgroundColor.a > 0.001f;
                backgroundFill.gameObject.SetActive(fill);
                if (fill) backgroundFill.color = def.backgroundColor;
            }
            if (def == null || backRoot == null) return;

            for (int i = 0; i < def.layers.Count; i++)
            {
                ParallaxLayerDef layer = def.layers[i];
                if (layer == null) continue;
                RectTransform parent = layer.inFrontOfTrain && frontRoot != null ? frontRoot : backRoot;
                GameObject go = new GameObject($"Layer_{i}_{layer.name}", typeof(RectTransform));
                RectTransform rt = (RectTransform)go.transform;
                rt.SetParent(parent, false);
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                layerViews.Add(new LayerView { Layer = layer, Root = rt });
                foreach (Image img in layerViews[layerViews.Count - 1].Images) img.color = layer.tint;
            }
        }

        private static void EnsureImages(LayerView lv, int count)
        {
            while (lv.Images.Count < count)
            {
                GameObject go = new GameObject("Tile", typeof(RectTransform));
                RectTransform rt = (RectTransform)go.transform;
                rt.SetParent(lv.Root, false);
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.zero;
                rt.pivot = new Vector2(0.5f, 0f);
                Image img = go.AddComponent<Image>();
                img.raycastTarget = false;
                img.preserveAspect = false;
                lv.Images.Add(img);
            }
        }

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
