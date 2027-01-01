using System;
using System.IO;
using UnityEngine;

namespace TrainIdle.Core
{
    /// <summary>
    /// The player's saved game: saves/slot1 in the game's data folder, with its backups. The game had three slots to choose
    /// from once. Their folders stay where they are, and "current.txt" still says which one is being played (useful for tests). The whole "saves" folder can be synced by Steam Cloud.
    /// </summary>
    public sealed class SaveSlots
    {
        public const int Count = 3;

        private readonly string root;
        private readonly string oldSave;

        /// <param name="dataFolder">Application.persistentDataPath in the game.</param>
        public SaveSlots(string dataFolder)
        {
            root = Path.Combine(dataFolder, "saves");
            oldSave = Path.Combine(dataFolder, "save.json");
        }

        private static SaveSlots game;

        /// <summary>The slots of the running game.</summary>
        public static SaveSlots Game => game ?? (game = new SaveSlots(Application.persistentDataPath));

        public string Folder => root;
        private string CurrentFile => Path.Combine(root, "current.txt");

        /// <summary>Slot being played, 1 … <see cref="Count"/>.</summary>
        public int Current
        {
            get
            {
                try
                {
                    if (File.Exists(CurrentFile) && int.TryParse(File.ReadAllText(CurrentFile), out int n) && n >= 1 && n <= Count) return n;
                }
                catch (IOException) { }
                return 1;
            }
            set
            {
                if (value < 1 || value > Count) throw new ArgumentOutOfRangeException(nameof(value));
                Directory.CreateDirectory(root);
                File.WriteAllText(CurrentFile, value.ToString());
            }
        }

        public SaveSystem Open(int slot) => new SaveSystem(Path.Combine(root, $"slot{slot}", "save.json"));

        public SaveSystem OpenCurrent()
        {
            MoveOldSave();
            return Open(Current);
        }

        /// <summary>What is in a slot, for the save list. Null when it is empty or can't be read.</summary>
        public SaveData Peek(int slot) => Open(slot).Read();

        /// <summary>Before slots there was one save.json in the data folder: it becomes slot 1.</summary>
        private void MoveOldSave()
        {
            if (!File.Exists(oldSave)) return;
            SaveSystem first = Open(1);
            if (first.Exists) return;
            Directory.CreateDirectory(first.Folder);
            File.Copy(oldSave, first.FilePath);
            first.Backup(own: true); // the save exactly as the old version left it
            File.Delete(oldSave);
            if (File.Exists(oldSave + ".bak")) File.Move(oldSave + ".bak", first.FilePath + ".bak");
        }
    }
}
