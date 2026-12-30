using System;
using System.IO;
using Rebuild.Core;
using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>
    /// Local save. It writes a new file first and keeps the previous one as a backup, so a crash
    /// or a full disk in the middle of saving cannot destroy the player's progress.
    /// </summary>
    public sealed class SaveStore
    {
        private readonly string path;
        private readonly string backup;

        public SaveStore(string folder)
        {
            path = Path.Combine(folder, "progress.json");
            backup = Path.Combine(folder, "progress.bak.json");
        }

        public bool TrySave(SaveData data)
        {
            try
            {
                string fresh = path + ".new";
                File.WriteAllText(fresh, JsonUtility.ToJson(data));
                if (File.Exists(path)) File.Replace(fresh, path, backup);
                else File.Move(fresh, path);
                return true;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Debug.LogError($"Could not save progress: {error.Message}");
                return false;
            }
        }

        /// <summary>Puts the save out of use without destroying it.</summary>
        public void SetAside()
        {
            foreach (string file in new[] { path, backup })
            {
                if (!File.Exists(file)) continue;
                File.Copy(file, file + ".old", true);
                File.Delete(file);
            }
        }

        /// <summary>Returns the newest readable save, or null for a new player.</summary>
        public SaveData Load() => Read(path) ?? Read(backup);

        private static SaveData Read(string file)
        {
            if (!File.Exists(file)) return null;
            try
            {
                return JsonUtility.FromJson<SaveData>(File.ReadAllText(file));
            }
            catch (Exception error) when (error is IOException || error is ArgumentException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning($"Could not read {Path.GetFileName(file)}: {error.Message}");
                return null;
            }
        }
    }
}
