using System.Globalization;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TrainIdle.Game
{
    /// <summary>
    /// Entry point of the game. Builds the <see cref="GameContext"/>, loads the save (or spawns the
    /// starter train on a fresh game), catches up on time away, drives the simulation clock and autosaves.
    /// Configured for a PC / Steam desktop widget that keeps running while unfocused.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class GameBootstrap : MonoBehaviour
    {
        public static GameBootstrap Instance { get; private set; }

        [SerializeField] private DefinitionDatabase definitions;
        [SerializeField] private GameBalance balance;
        [SerializeField, Min(5f)] private float autosaveIntervalSeconds = 30f;
        [Tooltip("A dated backup of the save is made at every start and then this often while playing.")]
        [SerializeField, Min(5f)] private float backupIntervalMinutes = 60f;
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

            // One way to write numbers everywhere ("14.0", "1.01K"), whatever the PC's language.
            cultureBefore = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

            SaveSystem.AllowEdited = Debug.isDebugBuild; // saves changed by hand are fine while developing
            BuildContext();
            LoadOrStartNewGame();
#if UNITY_EDITOR
            // A paused editor is not time away.
            UnityEditor.EditorApplication.pauseStateChanged += OnEditorPause;
#endif
        }

        private void BuildContext()
        {
            context = GameContext.Create(definitions, balance, new SystemTimeProvider(), SaveSlots.Game.OpenCurrent());
            if (balance != null && balance.previewUnlockAll)
            {
                context.Access.UnlockAll = true; // GameBalance ▸ Preview: unlock everything
                context.Access.ResetBaseline();  // don't announce every station as "new"
            }
        }

        private void LoadOrStartNewGame()
        {
            if (context.Saves.Load())
            {
                context.Fleet.EnsureStarterFleet(grantStartingMoney: false);
                context.KeepUsedStationsOpen();
                // Stations already open in the save shouldn't be announced again; ones that open while away are.
                context.Access.ResetBaseline();
                context.Saves.Files.Backup(); // the save as it was before this session
                context.CatchUp(context.Saves.LastSaveUtc.Value);
            }
            else
            {
                SaveLoadResult why = context.Saves.LoadResult;
                if (why == SaveLoadResult.AllDamaged) BuildContext(); // half of a broken save may be in the old one
                context.StartNotice = why;
                context.Fleet.EnsureStarterFleet(grantStartingMoney: true);
            }
            if (context.Saves.LoadResult == SaveLoadResult.LoadedOlderCopy) context.StartNotice = SaveLoadResult.LoadedOlderCopy;
            context.Saves.Save(); // at once, so time away can't be credited twice
            lastFrameUtc = context.Time.UtcNow;
        }

        private System.DateTime lastFrameUtc;
        private float backupTimer;

        private void Update()
        {
            if (context == null || restarting) return; // restarting: the save on disk is the one to load, leave it alone

            // A gap between two frames longer than any hitch: the PC slept. That is time away like a closed game.
            System.DateTime now = context.Time.UtcNow;
            System.DateTime before = lastFrameUtc;
            lastFrameUtc = now;
            if ((now - before).TotalSeconds > context.Ticks.LongestFrame && context.Ticks.TimeScale > 0d)
            {
                context.CatchUp(before);
                Save();
                return;
            }

            context.Ticks.Update(Time.unscaledDeltaTime);
            context.Saves.PlayedSeconds += Time.unscaledDeltaTime;
            AutoSave();
        }

        private void AutoSave()
        {
            autosaveTimer += Time.unscaledDeltaTime;
            backupTimer += Time.unscaledDeltaTime;
            float interval = Mathf.Max(5f, WidgetSettingsStore.Current != null ? WidgetSettingsStore.Current.autosaveSeconds : autosaveIntervalSeconds);
            // Big moments (a contract, a new line, research, a level) are kept within two seconds.
            if (autosaveTimer < interval && !(context.Saves.SaveRequested && autosaveTimer >= 2f)) return;
            if (!Save() || backupTimer < backupIntervalMinutes * 60f) return;
            backupTimer = 0f;
            context.Saves.Files.Backup();
        }

        private bool Save()
        {
            autosaveTimer = 0f;
            return context.Saves.Save();
        }

#if UNITY_EDITOR
        private void OnEditorPause(UnityEditor.PauseState state)
        {
            if (context != null) lastFrameUtc = context.Time.UtcNow;
        }
#endif

        /// <summary>
        /// Restarts the game (another save slot, a backup, the debug menu): optionally starts over (the old game stays in the backups), then reloads the scene so every system and
        /// view starts clean. With <paramref name="saveFirst"/> the current state is saved before reloading.
        /// </summary>
        public static void Restart(bool wipeSave, bool saveFirst = true)
        {
            GameBootstrap b = Instance;
            if (b == null) return;
            if ((wipeSave || saveFirst) && b.context != null) b.context.Saves.Save();
            if (wipeSave && b.context != null)
            {
                b.context.Saves.Files.Backup(own: true); // starting over can be undone from the backups
                b.context.Saves.DeleteSave();
            }
            b.restarting = true;
            Scene scene = SceneManager.GetActiveScene();
            Destroy(b.gameObject); // OnDestroy disposes the context
#if UNITY_EDITOR
            if (scene.buildIndex < 0)
            {
                UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path, new LoadSceneParameters(LoadSceneMode.Single));
                return;
            }
#endif
            SceneManager.LoadScene(scene.buildIndex);
        }

        private bool restarting;

        private void OnApplicationQuit()
        {
            if (context != null && Instance == this && !restarting) context.Saves.Save();
        }

        private CultureInfo cultureBefore;

        private void OnDestroy()
        {
            if (Instance == this && cultureBefore != null) CultureInfo.CurrentCulture = cultureBefore; // the Editor keeps its own
#if UNITY_EDITOR
            UnityEditor.EditorApplication.pauseStateChanged -= OnEditorPause;
#endif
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
