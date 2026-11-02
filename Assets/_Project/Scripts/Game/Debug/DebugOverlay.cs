#if UNITY_EDITOR || DEVELOPMENT_BUILD
using TrainIdle.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TrainIdle.Game
{
    /// <summary>Optional raw IMGUI readout (toggled with F12). Debug builds only.</summary>
    public sealed class DebugOverlay : MonoBehaviour
    {
        [SerializeField] private bool visible;
        private string lastOfflineMessage = "";

        private void OnEnable() => EventBus.Subscribe<GameEvents.OfflineProgressApplied>(OnOffline);
        private void OnDisable() => EventBus.Unsubscribe<GameEvents.OfflineProgressApplied>(OnOffline);

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.f12Key.wasPressedThisFrame)
                visible = !visible;
        }

        private void OnOffline(GameEvents.OfflineProgressApplied e)
        {
            lastOfflineMessage = $"Offline: away {e.AwaySeconds:0}s, simulated {e.SimulatedSeconds:0}s{(e.WasCapped ? " (capped)" : "")}";
        }

        private void OnGUI()
        {
            if (!visible) return;
            GameContext ctx = GameContext.Current;
            if (ctx == null) return;

            GUILayout.BeginArea(new Rect(10, 10, 360, 260), GUI.skin.box);
            GUILayout.Label($"Money: {ctx.Wallet.Money}   (lifetime {ctx.Wallet.LifetimeEarned})");
            GUILayout.Label($"Simulated: {ctx.Ticks.SimulatedSeconds:0}s   TimeScale: {ctx.Ticks.TimeScale}");
            if (!string.IsNullOrEmpty(lastOfflineMessage)) GUILayout.Label(lastOfflineMessage);

            if (GUILayout.Button("Save now")) ctx.Saves.Save();
            if (GUILayout.Button("Simulate 1h offline")) ctx.Ticks.FastForward(3600d);
            if (GUILayout.Button("Time x1 / x10")) ctx.Ticks.TimeScale = ctx.Ticks.TimeScale > 1d ? 1d : 10d;
            GUILayout.EndArea();
        }
    }
}
#endif
