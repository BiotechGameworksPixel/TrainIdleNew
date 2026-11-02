using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game
{
    /// <summary>
    /// Entry point of the game. Builds the <see cref="GameContext"/>, loads the save, applies offline
    /// progress, drives the simulation clock and autosaves. Lives in the Bootstrap scene.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class GameBootstrap : MonoBehaviour
    {
        public static GameBootstrap Instance { get; private set; }

        [SerializeField] private DefinitionDatabase definitions;
        [SerializeField, Min(5f)] private float autosaveIntervalSeconds = 30f;
        [SerializeField] private int targetFrameRate = 60;

        [Header("Temporary (Phase 0 test)")]
        [Tooltip("Gives money per second through the simulation so save/offline progress can be verified. Remove in Phase 1.")]
        [SerializeField] private bool enableTestIncome = true;
        [SerializeField] private double testIncomePerSecond = 1d;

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
            Application.targetFrameRate = targetFrameRate;

            context = GameContext.Create(definitions, new SystemTimeProvider(), new SaveSystem(SaveSystem.DefaultPath));

            if (enableTestIncome)
                context.Ticks.Register(new TestIncome(context.Wallet, testIncomePerSecond));

            LoadAndCatchUp();
        }

        private void LoadAndCatchUp()
        {
            if (!context.Saves.Load()) return;

            ApplyOfflineProgress();
        }

        private void ApplyOfflineProgress()
        {
            if (context.Saves.LastSaveUtc.HasValue)
                context.Offline.Apply(context.Saves.LastSaveUtc.Value, context.Time, context.Ticks);

            // Save right away so the same away-time can never be credited twice (e.g. after a crash).
            context.Saves.Save();
        }

        private void Update()
        {
            if (context == null) return;

            context.Ticks.Update(Time.unscaledDeltaTime);

            autosaveTimer += Time.unscaledDeltaTime;
            if (autosaveTimer >= autosaveIntervalSeconds)
            {
                autosaveTimer = 0f;
                context.Saves.Save();
            }
        }

        // Mobile: backgrounding the app is the main "player left" signal.
        private void OnApplicationPause(bool paused)
        {
            if (context == null || Instance != this) return;

            if (paused) context.Saves.Save();
            else ApplyOfflineProgress();
        }

        private void OnApplicationQuit()
        {
            if (context != null && Instance == this) context.Saves.Save();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private sealed class TestIncome : ISimulated
        {
            private readonly Wallet wallet;
            private readonly double perSecond;

            public TestIncome(Wallet wallet, double perSecond)
            {
                this.wallet = wallet;
                this.perSecond = perSecond;
            }

            public void Simulate(double deltaSeconds) => wallet.Add(new BigNumber(perSecond * deltaSeconds));
        }
    }
}
