using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game
{
    /// <summary>
    /// Entry point of the game. Builds the <see cref="GameContext"/>, loads the save (or spawns the
    /// starter train on a fresh game), applies offline progress, drives the simulation clock and autosaves.
    /// Configured for a PC / Steam desktop widget that keeps running while unfocused.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class GameBootstrap : MonoBehaviour
    {
        public static GameBootstrap Instance { get; private set; }

        [SerializeField] private DefinitionDatabase definitions;
        [SerializeField] private GameBalance balance;
        [SerializeField, Min(5f)] private float autosaveIntervalSeconds = 30f;
        [SerializeField] private int targetFrameRate = 60;

        private GameContext context;
        private float autosaveTimer;

        public GameContext Context => context;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            // Desktop widget must continue running while the player works in other apps.
            Application.runInBackground = true;
            WidgetSettingsStore.Load(); // before anything formats numbers or sizes the widget
            Application.targetFrameRate = targetFrameRate;

            context = GameContext.Create(definitions, balance, new SystemTimeProvider(), new SaveSystem(SaveSystem.DefaultPath));
            LoadOrStartNewGame();
        }

        private void LoadOrStartNewGame()
        {
            if (context.Saves.Load())
            {
                context.Fleet.EnsureStarterFleet(grantStartingMoney: false);
                // Stations already open in the save shouldn't be announced again; ones that open offline are.
                context.Access.ResetBaseline();
                ApplyOfflineProgress();
            }
            else
            {
                context.Fleet.EnsureStarterFleet(grantStartingMoney: true);
                context.Saves.Save();
            }
        }

        private void ApplyOfflineProgress()
        {
            if (context.Saves.LastSaveUtc.HasValue)
                context.Offline.Apply(context.Saves.LastSaveUtc.Value, context.Time, context.Ticks);

            // Persist immediately so away-time cannot be credited twice.
            context.Saves.Save();
        }

        private void Update()
        {
            if (context == null) return;

            context.Ticks.Update(Time.unscaledDeltaTime);

            autosaveTimer += Time.unscaledDeltaTime;
            float interval = Mathf.Max(5f, WidgetSettingsStore.Current != null ? WidgetSettingsStore.Current.autosaveSeconds : autosaveIntervalSeconds);
            if (autosaveTimer >= interval)
            {
                autosaveTimer = 0f;
                context.Saves.Save();
            }
        }

        private void OnApplicationQuit()
        {
            if (context != null && Instance == this) context.Saves.Save();
        }

        private void OnDestroy()
        {
            context?.Dispose();
            if (Instance == this)
            {
                Instance = null;
                GameContext.Clear();
            }
        }

#if UNITY_EDITOR
        public void SetEditorReferences(DefinitionDatabase db, GameBalance bal)
        {
            definitions = db;
            balance = bal;
        }
#endif
    }
}
