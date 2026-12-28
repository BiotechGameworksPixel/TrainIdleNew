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

    [Serializable]
    public class SaveData
    {
        public int version = SaveSystem.CurrentVersion;

        /// <summary>UTC ticks of the moment the save was written (drives offline progress).</summary>
        public long lastSaveUtcTicks;

        public List<ModuleSave> modules = new List<ModuleSave>();
    }

    [Serializable]
    public class ModuleSave
    {
        public string key;
        public string json;
    }
}
