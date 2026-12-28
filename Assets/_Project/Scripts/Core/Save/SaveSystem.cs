using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace TrainIdle.Core
{
    public enum SaveReadStatus
    {
        Ok,
        Missing,
        /// <summary>Not readable, cut off, or its contents don't match its fingerprint.</summary>
        Damaged,
        /// <summary>Written by a newer version of the game.</summary>
        TooNew
    }

    /// <summary>
    /// One saved game on disk: the save itself, the one before it (".bak") and dated backups next to it.
    /// - Writing goes to a temp file that is flushed and read back before it replaces the save, so a crash or a full disk
    ///   never costs progress.
    /// - Files that can't be read are moved to "damaged", never written over.
    /// </summary>
    public sealed class SaveSystem
    {
        /// <summary>Bump when the save layout changes and add a step to <see cref="Migrations"/>.</summary>
        public const int CurrentVersion = 2;

        /// <summary>Automatic backups kept: the newest few, and one for each of the last days.</summary>
        public const int RecentBackups = 6, DailyBackups = 7, OwnBackups = 10;

        private const string StampFormat = "yyyy-MM-dd_HH-mm-ss";
        private const string OwnTag = "own";

        /// <summary>Step n turns a version n save into version n + 1. Never change a step that has shipped.</summary>
        private static readonly Dictionary<int, Action<SaveData>> Migrations = new Dictionary<int, Action<SaveData>>
        {
            { 1, data => { /* version 2 added the description, played time and fingerprint; version 1 modules load as they are */ } },
        };

        private readonly string path;
        private readonly string backupPath;
        private readonly string tempPath;

        public SaveSystem(string filePath)
        {
            path = filePath ?? throw new ArgumentNullException(nameof(filePath));
            backupPath = filePath + ".bak";
            tempPath = filePath + ".tmp";
        }

        public string FilePath => path;
        public string Folder => Path.GetDirectoryName(path);
        public string BackupFolder => Path.Combine(Folder, "backups");
        public string DamagedFolder => Path.Combine(Folder, "damaged");

        public bool Exists => File.Exists(path) || File.Exists(backupPath);

        // ------------------------------------------------------------------ Writing

        /// <summary>Writes the save. Throws when the disk refuses; the save on disk is then still the one before.</summary>
        public void Write(SaveData data)
        {
            Directory.CreateDirectory(Folder);
            data.checksum = Fingerprint(data);
            WriteThrough(tempPath, JsonUtility.ToJson(data));

            // Read it back before it replaces anything: a half-written file must never become the save.
            if (TryRead(tempPath, out SaveData written) == SaveReadStatus.Damaged || written != null && written.checksum != data.checksum)
                throw new IOException("The save could not be read back after writing it.");

            if (File.Exists(path)) File.Replace(tempPath, path, backupPath);
            else File.Move(tempPath, path);
        }

        private static void WriteThrough(string file, string text)
        {
            byte[] bytes = new UTF8Encoding(false).GetBytes(text);
            using (FileStream s = new FileStream(file, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                s.Write(bytes, 0, bytes.Length);
                s.Flush(true); // on the disk, not only in Windows' cache
            }
        }

        // ------------------------------------------------------------------ Reading

        /// <summary>The save, or the newest readable copy of it. Null if there is none.</summary>
        public SaveData Read()
        {
            foreach (string file in Candidates())
                if (TryRead(file, out SaveData data) == SaveReadStatus.Ok) return data;
            return null;
        }

        /// <summary>
        /// Files to try when loading, best first: the save, the one before it, then backups from new to old. Empty when
        /// there is no save: backups alone mean that the player started over.
        /// </summary>
        public List<string> Candidates()
        {
            List<string> files = new List<string>();
            if (!Exists) return files;
            if (File.Exists(path)) files.Add(path);
            if (File.Exists(backupPath)) files.Add(backupPath);
            foreach (SaveBackup b in Backups()) files.Add(b.Path);
            return files;
        }

        public static SaveReadStatus TryRead(string file, out SaveData data)
        {
            data = null;
            if (!File.Exists(file)) return SaveReadStatus.Missing;
            try
            {
                SaveData read = JsonUtility.FromJson<SaveData>(File.ReadAllText(file));
                if (read == null || read.modules == null) return SaveReadStatus.Damaged;
                if (read.version > CurrentVersion) return SaveReadStatus.TooNew;
                if (!string.IsNullOrEmpty(read.checksum) && read.checksum != Fingerprint(read) && !AllowEdited) return SaveReadStatus.Damaged;
                Migrate(read);
                data = read;
                return SaveReadStatus.Ok;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Can't read save '{file}': {e.Message}");
                return SaveReadStatus.Damaged;
            }
        }

        /// <summary>Accept saves whose fingerprint doesn't match: only for editing one by hand while developing.</summary>
        public static bool AllowEdited { get; set; }

        /// <summary>Brings an older save up to <see cref="CurrentVersion"/>, one version at a time.</summary>
        public static void Migrate(SaveData data)
        {
            while (data.version < CurrentVersion)
            {
                if (Migrations.TryGetValue(data.version, out Action<SaveData> step)) step(data);
                data.version++;
            }
        }

        /// <summary>FNV-1a over everything that matters in the save.</summary>
        public static string Fingerprint(SaveData data)
        {
            ulong h = 14695981039346656037UL;
            void Add(string s)
            {
                if (s != null)
                    foreach (char c in s) { h ^= c; h *= 1099511628211UL; }
                h ^= 0x1F; h *= 1099511628211UL; // keeps "ab"+"c" apart from "a"+"bc"
            }
            Add(data.lastSaveUtcTicks.ToString(CultureInfo.InvariantCulture));
            foreach (ModuleSave m in data.modules) { Add(m.key); Add(m.json); }
            return h.ToString("x16");
        }

        // ------------------------------------------------------------------ Damaged and too-new files

        /// <summary>Moves a file that can't be used out of the way so nothing overwrites it. Returns where it went.</summary>
        public string SetAside(string file)
        {
            if (!File.Exists(file)) return null;
            Directory.CreateDirectory(DamagedFolder);
            string target = Unique(Path.Combine(DamagedFolder, $"{Path.GetFileName(file)}_{DateTime.Now.ToString(StampFormat, CultureInfo.InvariantCulture)}"));
            File.Move(file, target);
            return target;
        }

        // ------------------------------------------------------------------ Backups

        /// <summary>Copies the current save to the backups. The player's own backups are kept longer than automatic ones.</summary>
        public SaveBackup Backup(bool own = false)
        {
            if (!File.Exists(path)) return null;
            Directory.CreateDirectory(BackupFolder);
            string name = DateTime.Now.ToString(StampFormat, CultureInfo.InvariantCulture) + (own ? "_" + OwnTag : "");
            string target = Unique(Path.Combine(BackupFolder, name + ".json"));
            File.Copy(path, target);
            foreach (SaveBackup old in TooMany(Backups(), DateTime.Now)) File.Delete(old.Path);
            return ReadBackupName(target);
        }

        /// <summary>Backups of this game, newest first.</summary>
        public List<SaveBackup> Backups()
        {
            List<SaveBackup> list = new List<SaveBackup>();
            if (!Directory.Exists(BackupFolder)) return list;
            foreach (string file in Directory.GetFiles(BackupFolder, "*.json"))
            {
                SaveBackup b = ReadBackupName(file);
                if (b != null) list.Add(b);
            }
            list.Sort((a, b) => b.Time != a.Time ? b.Time.CompareTo(a.Time) : string.CompareOrdinal(b.Path, a.Path));
            return list;
        }

        private static SaveBackup ReadBackupName(string file)
        {
            string name = Path.GetFileNameWithoutExtension(file);
            if (name.Length < StampFormat.Length ||
                !DateTime.TryParseExact(name.Substring(0, StampFormat.Length), StampFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime time))
                return null; // not one of ours: leave it alone
            return new SaveBackup(file, time, name.IndexOf("_" + OwnTag, StringComparison.Ordinal) >= 0);
        }

        /// <summary>Which backups to throw away: automatic ones beyond the newest few and the newest of each recent day, own ones beyond the newest ten.</summary>
        public static List<SaveBackup> TooMany(IEnumerable<SaveBackup> newestFirst, DateTime now)
        {
            List<SaveBackup> drop = new List<SaveBackup>();
            HashSet<DateTime> days = new HashSet<DateTime>();
            int recent = 0, own = 0;
            foreach (SaveBackup b in newestFirst)
            {
                if (b.Own)
                {
                    if (++own > OwnBackups) drop.Add(b);
                    continue;
                }
                bool firstOfDay = (now.Date - b.Time.Date).TotalDays < DailyBackups && days.Add(b.Time.Date);
                if (++recent > RecentBackups && !firstOfDay) drop.Add(b);
            }
            return drop;
        }

        /// <summary>Puts a backup in place of the save. The save it replaces becomes a backup first.</summary>
        public void Restore(SaveBackup backup)
        {
            if (backup == null || !File.Exists(backup.Path)) throw new FileNotFoundException("That backup is gone.");
            string keep = tempPath + ".restore";
            File.Copy(backup.Path, keep, true); // making room for the new backup may delete the one we want
            Backup(own: true);
            if (File.Exists(path)) File.Replace(keep, path, backupPath);
            else File.Move(keep, path);
        }

        private static string Unique(string file)
        {
            if (!File.Exists(file)) return file;
            string dir = Path.GetDirectoryName(file), name = Path.GetFileNameWithoutExtension(file), ext = Path.GetExtension(file);
            for (int i = 2; ; i++)
            {
                string next = Path.Combine(dir, $"{name}_{i}{ext}");
                if (!File.Exists(next)) return next;
            }
        }

        // ------------------------------------------------------------------ Deleting

        /// <summary>Removes the save itself. Backups stay unless <paramref name="withBackups"/>.</summary>
        public void Delete(bool withBackups = false)
        {
            foreach (string p in new[] { path, backupPath, tempPath })
                if (File.Exists(p)) File.Delete(p);
            if (withBackups)
                foreach (SaveBackup b in Backups()) File.Delete(b.Path);
        }
    }

    /// <summary>A dated copy of a save.</summary>
    public sealed class SaveBackup
    {
        public readonly string Path;
        public readonly DateTime Time;
        /// <summary>Made by the player (or before something risky), not by the clock.</summary>
        public readonly bool Own;

        public SaveBackup(string path, DateTime time, bool own)
        {
            Path = path;
            Time = time;
            Own = own;
        }
    }
}
