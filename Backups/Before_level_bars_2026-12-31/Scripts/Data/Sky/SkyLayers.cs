using System;
using UnityEngine;

namespace TrainIdle.Data
{
    /// <summary>What the light and the weather do with each layer of a background, for the layers that leave it on Auto.</summary>
    public static class SkyLayers
    {
        private static bool Has(ParallaxLayerDef l, params string[] words)
        {
            foreach (string w in words)
            {
                if (l.name != null && l.name.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0) return true;
                if (l.sprite == null) continue;
                if (l.sprite.name.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        public static ParallaxLightKind KindOf(ParallaxLayerDef l)
        {
            if (l == null) return ParallaxLightKind.None;
            if (l.light != ParallaxLightKind.Auto) return l.light;
            if (l.mode == ParallaxLayerMode.Stretch) return ParallaxLightKind.Sky;
            if (l.mode == ParallaxLayerMode.Tile && l.parallax <= 0f && !l.isGround && !l.inFrontOfTrain) return ParallaxLightKind.Sky;
            if (Has(l, "cloud")) return ParallaxLightKind.Cloud;
            if (l.mode == ParallaxLayerMode.Occasional || l.mode == ParallaxLayerMode.Row || l.buildings != null) return ParallaxLightKind.Thing;
            return ParallaxLightKind.Land;
        }

        /// <summary>
        /// Do blue and yellow parts light up like windows at night? Not on balloons, birds and animals (Occasional layers): there
        /// it is only paint. Something with real windows, like an airship: set the layer's Light to Thing.
        /// </summary>
        public static bool HasWindows(ParallaxLayerDef l) => l != null && (l.mode != ParallaxLayerMode.Occasional || l.light == ParallaxLightKind.Thing);

        /// <summary>0 at the rails .. 1 the farthest mountains (from how slowly the layer moves).</summary>
        public static float FarOf(ParallaxLayerDef l) =>
            l == null || l.isGround || l.inFrontOfTrain ? 0f : Mathf.Clamp01(-Mathf.Log(Mathf.Clamp(l.parallax, 0.001f, 1f), 2f) / 8.2f);

        /// <summary>0 = stiff, 1 = a tree right beside the track.</summary>
        public static float SwayOf(ParallaxLayerDef l)
        {
            if (l == null || l.sway == ParallaxSwitch.Off || l.buildings != null) return 0f;
            float near = l.inFrontOfTrain ? 1f : Mathf.Clamp01(1.15f - FarOf(l) * 2.4f);
            if (l.sway == ParallaxSwitch.On) return Mathf.Max(0.35f, near);
            if (l.isGround || KindOf(l) != ParallaxLightKind.Land || Has(l, "hill", "mountain", "ground", "grassset", "prop")) return 0f;
            return Has(l, "tree", "forest", "bush", "front", "grass", "reed") ? near : 0f;
        }

        public static bool ThrowsShadow(ParallaxLayerDef l)
        {
            if (l == null || l.isGround || l.inFrontOfTrain) return false;
            if (l.shadow != ParallaxSwitch.Auto) return l.shadow == ParallaxSwitch.On;
            if (l.mode == ParallaxLayerMode.Occasional || l.mode == ParallaxLayerMode.Stretch || l.parallax < 0.28f) return false;
            if (l.buildings != null) return l.parallax >= 0.8f;
            if (l.mode == ParallaxLayerMode.Row) return true;
            return KindOf(l) == ParallaxLightKind.Land && Has(l, "tree", "prop", "fence", "house", "pole", "rock") && !Has(l, "hill", "mountain", "ground");
        }

        /// <summary>Where the far hills end and the sky begins (px above the bottom of the world).</summary>
        public static float HorizonOf(ParallaxBackgroundDef def)
        {
            if (def == null) return 84f;
            if (def.horizon > 0f) return def.horizon;
            float best = 0f;
            foreach (ParallaxLayerDef l in def.layers)
            {
                if (l == null || !l.enabled || l.isGround || l.inFrontOfTrain || l.mode != ParallaxLayerMode.Tile || l.sprite == null) continue;
                if (l.parallax > 0.2f || KindOf(l) != ParallaxLightKind.Land) continue;
                best = Mathf.Max(best, l.y + def.SpriteSize(l).y * 0.9f);
            }
            return best > 1f ? best : 84f;
        }
    }
}
