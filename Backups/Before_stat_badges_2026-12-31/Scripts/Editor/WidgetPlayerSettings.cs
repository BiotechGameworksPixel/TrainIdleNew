using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TrainIdle.EditorTools
{
    /// <summary>
    /// TrainIdle ▸ Build ▸ Apply Widget Player Settings — the Player Settings a see-through desktop widget build needs
    /// (from WidgetKit, as shipped in PixelGarden). Shows what will change and asks first.
    /// Changing the graphics API can make Unity ask to restart the Editor.
    /// </summary>
    public static class WidgetPlayerSettings
    {
        private const BuildTarget Win = BuildTarget.StandaloneWindows64;

        /// <summary>Settings that differ from what the widget needs (empty = all good).</summary>
        public static List<string> Differences()
        {
            List<string> d = new List<string>();
            GraphicsDeviceType[] apis = PlayerSettings.GetGraphicsAPIs(Win);
            if (PlayerSettings.GetUseDefaultGraphicsAPIs(Win) || apis.Length != 1 || apis[0] != GraphicsDeviceType.Direct3D11)
                d.Add($"Windows graphics API: {(PlayerSettings.GetUseDefaultGraphicsAPIs(Win) ? "Auto" : string.Join(", ", apis))} → Direct3D 11 only (the see-through window needs it)");
            if (PlayerSettings.useFlipModelSwapchain) d.Add("Flip-model swapchain: on → off (needed for transparency)");
            if (!PlayerSettings.runInBackground) d.Add("Run in background: off → on");
            if (!PlayerSettings.visibleInBackground) d.Add("Visible in background: off → on");
            if (PlayerSettings.fullScreenMode != FullScreenMode.Windowed) d.Add($"Fullscreen mode: {PlayerSettings.fullScreenMode} → Windowed");
            if (PlayerSettings.allowFullscreenSwitch) d.Add("Allow fullscreen switch (Alt+Enter): on → off");
            if (!PlayerSettings.forceSingleInstance) d.Add("Force single instance: off → on");
            if (PlayerSettings.SplashScreen.show) d.Add("Splash screen: shown → off (start straight into the widget)");
            return d;
        }

        [MenuItem("TrainIdle/Build/Check Widget Player Settings", priority = 200)]
        private static void Check()
        {
            List<string> d = Differences();
            EditorUtility.DisplayDialog("Widget Player Settings",
                d.Count == 0 ? "All set for a desktop widget build." : "To change:\n\n• " + string.Join("\n• ", d) +
                "\n\nUse TrainIdle ▸ Build ▸ Apply Widget Player Settings.", "OK");
        }

        [MenuItem("TrainIdle/Build/Apply Widget Player Settings…", priority = 201)]
        private static void ApplyFromMenu()
        {
            List<string> d = Differences();
            if (d.Count == 0) { EditorUtility.DisplayDialog("Widget Player Settings", "Already set.", "OK"); return; }
            if (!EditorUtility.DisplayDialog("Apply Widget Player Settings",
                    "These will change:\n\n• " + string.Join("\n• ", d) +
                    "\n\nChanging the graphics API may make Unity ask to restart the Editor.", "Apply", "Cancel")) return;
            Apply();
            Debug.Log("[TrainIdle] Widget Player Settings applied:\n• " + string.Join("\n• ", d));
        }

        /// <summary>Applies everything without asking (tools / CI).</summary>
        public static void Apply()
        {
            PlayerSettings.SetUseDefaultGraphicsAPIs(Win, false);
            PlayerSettings.SetGraphicsAPIs(Win, new[] { GraphicsDeviceType.Direct3D11 });
            PlayerSettings.useFlipModelSwapchain = false;
            PlayerSettings.runInBackground = true;
            PlayerSettings.visibleInBackground = true;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.allowFullscreenSwitch = false;
            PlayerSettings.forceSingleInstance = true;
            PlayerSettings.SplashScreen.show = false;
            AssetDatabase.SaveAssets();
        }
    }
}
