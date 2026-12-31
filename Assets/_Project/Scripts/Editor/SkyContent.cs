using System.Collections.Generic;
using System.IO;
using TrainIdle.Data;
using TrainIdle.Game.UI;
using UnityEditor;
using UnityEngine;

namespace TrainIdle.EditorTools
{
    /// <summary>Factory defaults of the sky (colours by hour, weathers and how often they come) and its place on the train strip.</summary>
    public static class SkyContent
    {
        public const string SkyPath = "Assets/_Project/Data/Sky.asset", ShaderDir = "Assets/_Project/Shaders/Sky/";

        private static Color C(string hex) => ColorUtility.TryParseHtmlString("#" + hex, out Color c) ? c : Color.magenta;

        private static SkyKey K(float hour, string top, string middle, string horizon, string light, float strength, string shade, string haze, float hazeAmount,
            string cloudLight, string cloudShade, string glow, float glowStrength, float midday, float stars, float night) => new SkyKey
        {
            hour = hour, top = C(top), middle = C(middle), horizon = C(horizon), light = C(light), lightStrength = strength, shade = C(shade), haze = C(haze), hazeAmount = hazeAmount,
            cloudLight = C(cloudLight), cloudShade = C(cloudShade), glow = C(glow), glowStrength = glowStrength, midday = midday, stars = stars, night = night,
        };

        // hour, sky (top, middle, horizon), light, shade, haze, clouds (light, dark), glow, midday colours, stars, night
        private static SkyKey[] Keys() => new[]
        {
            K(0.0f, "0c1236", "1a2656", "33457c", "9fbcff", 0.34f, "3a4a86", "2a3a70", 0.62f, "6f82b8", "2b3566", "a9c4ff", 0.0f, 0.75f, 1.0f, 1.0f),
            K(4.2f, "101843", "23306a", "465690", "9fbcff", 0.30f, "3f4e8c", "384880", 0.62f, "7284ba", "303a6e", "a9c4ff", 0.0f, 0.70f, 0.9f, 0.95f),
            K(5.3f, "2b3673", "6a5a96", "d58a92", "d59aa8", 0.16f, "655f96", "96749a", 0.60f, "d99aa8", "5c4f86", "ff9c80", 0.45f, 0.40f, 0.35f, 0.55f),
            K(6.3f, "6478b2", "dba39f", "ffcf8c", "ffbd80", 0.46f, "a08fae", "eab296", 0.52f, "ffe0bc", "b9859c", "ffd080", 1.0f, 0.35f, 0.0f, 0.12f),
            K(7.8f, "4f9fe0", "97cdf0", "f3efce", "ffe6b4", 0.50f, "94aacb", "cfe2e2", 0.42f, "fffaf0", "b3c6e2", "fff2b8", 0.55f, 0.80f, 0.0f, 0.0f),
            K(10.0f, "2f8ae0", "6abcf4", "c6ebf6", "fff4d6", 0.50f, "92aed2", "b0d8f0", 0.36f, "ffffff", "aecbee", "fffbe0", 0.26f, 1.0f, 0.0f, 0.0f),
            K(14.5f, "2a84dc", "62b6f2", "c2e8f4", "fff2d0", 0.50f, "92aed2", "acd4ee", 0.36f, "ffffff", "aecbee", "fffbe0", 0.26f, 1.0f, 0.0f, 0.0f),
            K(16.6f, "5aa0d8", "a9cfe0", "ffeab4", "ffde98", 0.54f, "9ca6c4", "e2d8c0", 0.42f, "fff6de", "c2bcd0", "ffe79a", 0.70f, 0.62f, 0.0f, 0.0f),
            K(17.9f, "a094b4", "e8b394", "ffcf82", "ffbe62", 0.62f, "a792ae", "f6be82", 0.50f, "ffe4b8", "d49ca4", "ffd070", 1.15f, 0.10f, 0.0f, 0.05f),
            K(18.8f, "7d6aa2", "de8886", "ffab62", "ff9a54", 0.60f, "8d76a2", "e08e78", 0.54f, "ffc898", "a86a90", "ff9e50", 1.25f, 0.0f, 0.05f, 0.18f),
            K(19.5f, "443f84", "a75f92", "ee8274", "e8768a", 0.26f, "685f98", "a86a8c", 0.58f, "e08e9c", "60497e", "ff7a5c", 0.75f, 0.15f, 0.35f, 0.48f),
            K(20.5f, "172052", "3a3a78", "765a8e", "9fb0ee", 0.24f, "46508e", "50508a", 0.60f, "7c7cb4", "33396e", "c88ab8", 0.12f, 0.55f, 0.8f, 0.85f),
            K(22.0f, "0c1236", "1a2656", "33457c", "9fbcff", 0.34f, "3a4a86", "2a3a70", 0.62f, "6f82b8", "2b3566", "a9c4ff", 0.0f, 0.75f, 1.0f, 1.0f),
        };

        private static WeatherDef W(WeatherKind kind, WeatherMix mix, float temperate, float cold, float hot, float mountain, float coastal, bool lightning = false) => new WeatherDef
        {
            kind = kind, mix = mix, lightning = lightning, temperate = temperate, cold = cold, hot = hot, mountain = mountain, coastal = coastal,
        };

        private static WeatherDef[] Weathers() => new[]
        {
            W(WeatherKind.Clear, new WeatherMix { wind = 0.10f }, 34f, 26f, 60f, 26f, 32f),
            W(WeatherKind.Fair, new WeatherMix { wind = 0.18f, cover = 0.22f }, 22f, 16f, 16f, 20f, 22f),
            W(WeatherKind.Cloudy, new WeatherMix { wind = 0.22f, cover = 0.72f }, 10f, 14f, 4f, 14f, 10f),
            W(WeatherKind.Windy, new WeatherMix { wind = 0.90f, cover = 0.24f, leaves = 0.85f }, 10f, 8f, 8f, 12f, 14f),
            W(WeatherKind.Rain, new WeatherMix { wind = 0.32f, cover = 0.80f, rain = 0.43f, fog = 0.14f }, 12f, 5f, 3f, 9f, 14f),
            W(WeatherKind.Storm, new WeatherMix { wind = 0.80f, cover = 1f, rain = 0.9f, fog = 0.18f, leaves = 0.3f }, 4f, 1f, 3f, 5f, 5f, true),
            W(WeatherKind.Snow, new WeatherMix { wind = 0.18f, cover = 0.55f, snow = 0.75f }, 6f, 30f, 0f, 12f, 2f),
            W(WeatherKind.Fog, new WeatherMix { wind = 0.06f, cover = 0.35f, fog = 0.85f }, 5f, 5f, 1f, 9f, 8f),
        };

        [MenuItem("TrainIdle/Setup/Ensure Sky And Weather", priority = 32)]
        public static void EnsureFromMenu() => Debug.Log("[TrainIdle] " + Ensure());

        /// <summary>Makes the sky (if missing) and puts it on the strip prefab. Colours and weathers you changed stay.</summary>
        public static string Ensure()
        {
            SkyDef def = AssetDatabase.LoadAssetAtPath<SkyDef>(SkyPath);
            bool made = def == null;
            if (made)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(SkyPath) ?? "Assets");
                def = ScriptableObject.CreateInstance<SkyDef>();
                FillDefaults(def);
                AssetDatabase.CreateAsset(def, SkyPath);
            }
            def.litShader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderDir + "UI_PixelArtLit.shader");
            def.skyShader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderDir + "UI_Sky.shader");
            def.shadowShader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderDir + "UI_SunShadow.shader");
            def.lightMapShader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderDir + "BakeLightMap.shader");
            def.glowShader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderDir + "UI_WindowGlow.shader");
            def.glowMapShader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderDir + "BakeWindowGlow.shader");
            def.windowMapShader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderDir + "BakeWindowRects.shader");
            if (def.keys.Count < 2 || def.weathers.Count == 0) FillDefaults(def);
            EditorUtility.SetDirty(def);
            AssetDatabase.SaveAssetIfDirty(def);
            if (!def.IsComplete) return "Sky: a shader is missing in " + ShaderDir;
            return (made ? "Sky made, " : "Sky kept, ") + (Install(def) ? "strip prefab updated." : "strip prefab was ready.");
        }

        public static void FillDefaults(SkyDef def)
        {
            def.keys = new List<SkyKey>(Keys());
            def.weathers = new List<WeatherDef>(Weathers());
            def.MarkChanged();
        }

        public static void ResetKeys(SkyDef def) => def.keys = new List<SkyKey>(Keys());
        public static void ResetWeathers(SkyDef def) => def.weathers = new List<WeatherDef>(Weathers());

        /// <summary>SkyView on the strip prefab, and room for the extra numbers of SkyShadow and PixelEdges in its canvases.</summary>
        private static bool Install(SkyDef def)
        {
            string path = WidgetPrefabAndSceneBuilder.BottomStripPrefabPath;
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                bool changed = false;
                if (!root.TryGetComponent(out SkyView view)) { view = root.AddComponent<SkyView>(); changed = true; }
                if (view.Def == null) { view.Configure(def); changed = true; }
                foreach (Canvas canvas in root.GetComponentsInChildren<Canvas>(true))
                {
                    if ((canvas.additionalShaderChannels & AdditionalCanvasShaderChannels.TexCoord1) != 0) continue;
                    canvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1;
                    changed = true;
                }
                if (changed) PrefabUtility.SaveAsPrefabAsset(root, path);
                return changed;
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
