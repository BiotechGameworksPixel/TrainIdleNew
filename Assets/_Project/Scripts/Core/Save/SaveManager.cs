using System;
using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Core
{
    /// <summary>Collects all <see cref="ISaveable"/> modules and persists them through <see cref="SaveSystem"/>.</summary>
    public sealed class SaveManager
    {
        private readonly SaveSystem system;
        private readonly ITimeProvider time;
        private readonly List<ISaveable> saveables = new List<ISaveable>();

        public SaveManager(SaveSystem system, ITimeProvider time)
        {
            this.system = system ?? throw new ArgumentNullException(nameof(system));
            this.time = time ?? throw new ArgumentNullException(nameof(time));
        }

        /// <summary>UTC time of the last load/save; the reference point for offline progress.</summary>
        public DateTime? LastSaveUtc { get; private set; }

        public bool HasSave => system.Exists;

        public void Register(ISaveable saveable)
        {
            if (saveable == null) throw new ArgumentNullException(nameof(saveable));
            foreach (ISaveable existing in saveables)
                if (existing.SaveKey == saveable.SaveKey)
                    throw new InvalidOperationException($"Duplicate save key '{saveable.SaveKey}'.");
            saveables.Add(saveable);
        }

        /// <summary>Restores all registered modules from disk. Returns false if there was no usable save.</summary>
        public bool Load()
        {
            SaveData data = system.Read();
            if (data == null) return false;

            foreach (ModuleSave module in data.modules)
            {
                ISaveable target = saveables.Find(s => s.SaveKey == module.key);
                if (target == null) continue; // module removed in a newer build: ignore its data

                try { target.Restore(module.json); }
                catch (Exception e) { Debug.LogError($"Failed to restore module '{module.key}': {e}"); }
            }

            LastSaveUtc = new DateTime(data.lastSaveUtcTicks, DateTimeKind.Utc);
            EventBus.Publish(new GameEvents.GameLoaded());
            return true;
        }

        public void Save()
        {
            DateTime now = time.UtcNow;
            SaveData data = new SaveData { lastSaveUtcTicks = now.Ticks };

            foreach (ISaveable saveable in saveables)
                data.modules.Add(new ModuleSave { key = saveable.SaveKey, json = saveable.Capture() });

            system.Write(data);
            LastSaveUtc = now;
            EventBus.Publish(new GameEvents.GameSaved());
        }

        public void DeleteSave()
        {
            system.Delete();
            LastSaveUtc = null;
        }
    }
}
