using System;
using System.Collections.Generic;

namespace TrainIdle.Core
{
    /// <summary>
    /// A gameplay module that persists itself. Each module owns its JSON blob, so adding a new
    /// system never touches a central "god" save class.
    /// </summary>
    public interface ISaveable
    {
        /// <summary>Stable unique key (never rename once shipped).</summary>
        string SaveKey { get; }

        string Capture();

        void Restore(string json);
    }

    /// <summary>What is on disk: a short description for the save list, then every module's own JSON.</summary>
    [Serializable]
    public class SaveData
    {
        public int version = SaveSystem.CurrentVersion;

        /// <summary>Application.version that wrote it (for bug reports).</summary>
        public string gameVersion;

        /// <summary>UTC ticks of the moment the save was written (drives away rewards).</summary>
        public long lastSaveUtcTicks;

        /// <summary>Real seconds this game has been open, over all sessions.</summary>
        public double playedSeconds;

        /// <summary>What the save list shows without loading the game.</summary>
        public SaveInfo info = new SaveInfo();

        public List<ModuleSave> modules = new List<ModuleSave>();

        /// <summary>Fingerprint of the modules (<see cref="SaveSystem.Fingerprint"/>). Empty in version 1 saves.</summary>
        public string checksum;

        public DateTime SavedUtc => new DateTime(lastSaveUtcTicks, DateTimeKind.Utc);
    }

    [Serializable]
    public class ModuleSave
    {
        public string key;
        public string json;
    }

    /// <summary>One line of progress for the save list.</summary>
    [Serializable]
    public class SaveInfo
    {
        public string money;
        public int managerLevel;
        public int trainLines;
    }
}
