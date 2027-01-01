using System;
using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Core
{
    /// <summary>How loading went, for the message the player gets.</summary>
    public enum SaveLoadResult
    {
        /// <summary>No save yet: a new game.</summary>
        NewGame,
        Loaded,
        /// <summary>The save was damaged; an older copy was loaded instead.</summary>
        LoadedOlderCopy,
        /// <summary>Nothing could be read. The files were kept in "damaged" and a new game starts.</summary>
        AllDamaged,
        /// <summary>The save is from a newer version of the game. It was kept and a new game starts.</summary>
        TooNew
    }

    /// <summary>Collects all <see cref="ISaveable"/> modules and persists them through <see cref="SaveSystem"/>.</summary>
    public sealed class SaveManager
    {
        private readonly SaveSystem system;
        private readonly ITimeProvider time;
        private readonly List<ISaveable> saveables = new List<ISaveable>();
        private bool failing;

        public SaveManager(SaveSystem system, ITimeProvider time)
        {
            this.system = system ?? throw new ArgumentNullException(nameof(system));
            this.time = time ?? throw new ArgumentNullException(nameof(time));
        }

        /// <summary>The files behind it: backups, folders.</summary>
        public SaveSystem Files => system;

        /// <summary>UTC time of the last load/save; the reference point for away rewards.</summary>
        public DateTime? LastSaveUtc { get; private set; }

        /// <summary>Real seconds this game has been open, over all sessions.</summary>
        public double PlayedSeconds { get; set; }

        /// <summary>Fills the line the save list shows (set by the game).</summary>
        public Func<SaveInfo> Describe { get; set; }

        public SaveLoadResult LoadResult { get; private set; } = SaveLoadResult.NewGame;

        /// <summary>When the loaded save was written (local time).</summary>
        public DateTime LoadedFrom { get; private set; }

        public bool HasSave => system.Exists;

        /// <summary>Something worth keeping happened: save in a moment instead of waiting for the autosave.</summary>
        public bool SaveRequested { get; private set; }

        public void RequestSave() => SaveRequested = true;

        public void Register(ISaveable saveable)
        {
            if (saveable == null) throw new ArgumentNullException(nameof(saveable));
            foreach (ISaveable existing in saveables)
                if (existing.SaveKey == saveable.SaveKey)
                    throw new InvalidOperationException($"Duplicate save key '{saveable.SaveKey}'.");
            saveables.Add(saveable);
        }

        /// <summary>
        /// Restores all registered modules from the newest copy that works. False when there is none (a new game;
        /// <see cref="LoadResult"/> says why). After <see cref="SaveLoadResult.AllDamaged"/> the modules may hold parts of a
        /// broken save: build them again before starting the new game.
        /// </summary>
        public bool Load()
        {
            LoadResult = SaveLoadResult.NewGame;
            List<string> candidates = system.Candidates();
            List<string> unusable = new List<string>();
            bool tooNew = false;

            foreach (string file in candidates)
            {
                SaveReadStatus status = SaveSystem.TryRead(file, out SaveData data);
                if (status == SaveReadStatus.Ok && TryRestore(data, file))
                {
                    LastSaveUtc = data.SavedUtc;
                    PlayedSeconds = data.playedSeconds;
                    LoadedFrom = data.SavedUtc.ToLocalTime();
                    foreach (string bad in unusable) system.SetAside(bad);
                    LoadResult = unusable.Count > 0 ? SaveLoadResult.LoadedOlderCopy : SaveLoadResult.Loaded;
                    EventBus.Publish(new GameEvents.GameLoaded());
                    return true;
                }
                if (status == SaveReadStatus.TooNew)
                {
                    tooNew = true; // older backups would throw away what the newer game did
                    break;
                }
                unusable.Add(file);
            }

            if (candidates.Count == 0) return false;
            // The new game must not write over any of this: the files wait in "damaged". A newer version's backups stay.
            foreach (string file in candidates)
                if (!tooNew || !IsBackup(file)) system.SetAside(file);
            LoadResult = tooNew ? SaveLoadResult.TooNew : SaveLoadResult.AllDamaged;
            return false;
        }

        private bool IsBackup(string file) => file.StartsWith(system.BackupFolder, StringComparison.OrdinalIgnoreCase);

        private bool TryRestore(SaveData data, string file)
        {
            foreach (ModuleSave module in data.modules)
            {
                ISaveable target = saveables.Find(s => s.SaveKey == module.key);
                if (target == null) continue; // module removed in a newer build: ignore its data
                try { target.Restore(module.json); }
                catch (Exception e)
                {
                    Debug.LogWarning($"Save '{file}' can't be used, its part '{module.key}' is broken: {e.Message}");
                    return false;
                }
            }
            return true;
        }

        /// <summary>Saves now. False when the disk refused (the save before is untouched and the next try follows soon).</summary>
        public bool Save()
        {
            SaveRequested = false;
            DateTime now = time.UtcNow;
            SaveData data = new SaveData
            {
                gameVersion = Application.version,
                lastSaveUtcTicks = now.Ticks,
                playedSeconds = PlayedSeconds,
                info = Describe?.Invoke() ?? new SaveInfo()
            };
            foreach (ISaveable saveable in saveables)
                data.modules.Add(new ModuleSave { key = saveable.SaveKey, json = saveable.Capture() });
            try
            {
                system.Write(data);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Saving failed: {e.Message}");
                if (!failing) EventBus.Publish(new GameEvents.SaveFailed(e.Message));
                failing = true;
                return false;
            }
            failing = false;
            LastSaveUtc = now;
            EventBus.Publish(new GameEvents.GameSaved());
            return true;
        }

        public void DeleteSave()
        {
            system.Delete();
            LastSaveUtc = null;
        }
    }
}
