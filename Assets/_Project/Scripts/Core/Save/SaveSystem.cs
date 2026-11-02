using System;
using System.IO;
using UnityEngine;

namespace TrainIdle.Core
{
    /// <summary>
    /// Reads/writes <see cref="SaveData"/> as JSON. Writes go to a temp file first and the previous
    /// save is kept as ".bak", so a crash mid-write never destroys the player's progress.
    /// </summary>
    public sealed class SaveSystem
    {
        /// <summary>Bump when the save layout changes and add a step to <see cref="TryMigrate"/>.</summary>
        public const int CurrentVersion = 1;

        private readonly string path;
        private readonly string backupPath;
        private readonly string tempPath;

        public SaveSystem(string filePath)
        {
            path = filePath ?? throw new ArgumentNullException(nameof(filePath));
            backupPath = filePath + ".bak";
            tempPath = filePath + ".tmp";
        }

        public static string DefaultPath => Path.Combine(Application.persistentDataPath, "save.json");

        public bool Exists => File.Exists(path) || File.Exists(backupPath);

        public void Write(SaveData data)
        {
            string directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

            File.WriteAllText(tempPath, JsonUtility.ToJson(data));

            if (File.Exists(path)) File.Replace(tempPath, path, backupPath);
            else File.Move(tempPath, path);
        }

        /// <summary>Returns the save, falling back to the backup if the main file is unreadable. Null if none.</summary>
        public SaveData Read()
        {
            if (TryRead(path, out SaveData data)) return data;

            if (File.Exists(path)) Debug.LogWarning($"Save file '{path}' is unreadable, trying backup.");
            if (TryRead(backupPath, out data)) return data;

            return null;
        }

        public void Delete()
        {
            foreach (string p in new[] { path, backupPath, tempPath })
                if (File.Exists(p)) File.Delete(p);
        }

        private static bool TryRead(string filePath, out SaveData data)
        {
            data = null;
            if (!File.Exists(filePath)) return false;

            try
            {
                data = JsonUtility.FromJson<SaveData>(File.ReadAllText(filePath));
                if (data == null) return false;
                return TryMigrate(data);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Failed to read '{filePath}': {e.Message}");
                data = null;
                return false;
            }
        }

        /// <summary>Upgrades old saves step by step. Returns false for saves from a newer game version.</summary>
        public static bool TryMigrate(SaveData data)
        {
            if (data.version > CurrentVersion)
            {
                Debug.LogError($"Save version {data.version} is newer than supported version {CurrentVersion}.");
                return false;
            }

            // Example for the future:
            // if (data.version == 1) { /* transform data */ data.version = 2; }

            data.version = CurrentVersion;
            return true;
        }
    }
}
