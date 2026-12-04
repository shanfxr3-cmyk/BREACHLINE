using System;
using System.IO;
using UnityEngine;

namespace TacticalFPS
{
    [Serializable]
    public class TacticalSaveData
    {
        public int missionsCompleted;
        public float bestClearTimeSeconds;
        public int totalEliminations;
        public int totalHeadshots;
    }

    /// <summary>
    /// Persistent JSON save system storing mission stats and best clear time.
    /// </summary>
    public static class SaveSystem
    {
        private static string SavePath => Path.Combine(Application.persistentDataPath, "breachline_save.json");

        public static TacticalSaveData Load()
        {
            try
            {
                if (File.Exists(SavePath))
                {
                    string json = File.ReadAllText(SavePath);
                    var data = JsonUtility.FromJson<TacticalSaveData>(json);
                    if (data != null) return data;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveSystem] Load failed: {ex.Message}");
            }
            return new TacticalSaveData();
        }

        public static void Save(TacticalSaveData data)
        {
            try
            {
                string json = JsonUtility.ToJson(data, true);
                File.WriteAllText(SavePath, json);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveSystem] Save failed: {ex.Message}");
            }
        }
    }
}
