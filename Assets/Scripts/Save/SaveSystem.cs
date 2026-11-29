using System;
using System.IO;
using CozyShelf.Core;
using UnityEngine;

namespace CozyShelf.Save
{
    /// <summary>
    /// JSON save via PlayerPrefs with a file mirror in persistentDataPath
    /// (ТЗ §7: «Сохранение прогресса в JSON/PlayerPrefs»).
    /// </summary>
    public static class SaveSystem
    {
        private static SaveData _data;
        private static bool _dirty;

        public static SaveData Data
        {
            get
            {
                if (_data == null) Load();
                return _data;
            }
        }

        private static string FilePath => Path.Combine(Application.persistentDataPath, "cozy_shelf_save.json");

        public static void Load()
        {
            _data = null;
            string json = PlayerPrefs.GetString(GameConfig.SaveKey, "");
            if (!string.IsNullOrEmpty(json))
            {
                try { _data = JsonUtility.FromJson<SaveData>(json); }
                catch (Exception e) { Debug.LogWarning("Save parse failed: " + e.Message); }
            }
            if (_data == null && File.Exists(FilePath))
            {
                try { _data = JsonUtility.FromJson<SaveData>(File.ReadAllText(FilePath)); }
                catch { _data = null; }
            }
            if (_data == null) _data = new SaveData();
            Normalize(_data);
        }

        private static void Normalize(SaveData d)
        {
            if (d.boosterUses == null || d.boosterUses.Length < 4)
            {
                var arr = new int[4];
                if (d.boosterUses != null)
                    for (int i = 0; i < Math.Min(4, d.boosterUses.Length); i++) arr[i] = d.boosterUses[i];
                d.boosterUses = arr;
            }
            if (d.boosterAdGrants == null || d.boosterAdGrants.Length < 4)
            {
                var arr = new int[4];
                if (d.boosterAdGrants != null)
                    for (int i = 0; i < Math.Min(4, d.boosterAdGrants.Length); i++) arr[i] = d.boosterAdGrants[i];
                d.boosterAdGrants = arr;
            }
            if (d.level < 1) d.level = 1;
            if (d.lang != "en" && d.lang != "ru") d.lang = "ru";
            if (d.furnitureOwned == null) d.furnitureOwned = Array.Empty<int>();
            if (d.themesOwned == null || d.themesOwned.Length == 0) d.themesOwned = new[] { 0 };
        }

        public static void Save()
        {
            if (_data == null) return;
            string json = JsonUtility.ToJson(_data);
            PlayerPrefs.SetString(GameConfig.SaveKey, json);
            PlayerPrefs.Save();
            try { File.WriteAllText(FilePath, json); }
            catch (Exception e) { Debug.LogWarning("Save file write failed: " + e.Message); }
            _dirty = false;
        }

        /// <summary>Marks data as changed; call Save() after mutating batches.</summary>
        public static void MarkDirty() => _dirty = true;

        public static bool IsDirty => _dirty;

        public static void ResetAll()
        {
            _data = new SaveData();
            PlayerPrefs.DeleteKey(GameConfig.SaveKey);
            Save();
        }

        // ---- convenience economy helpers --------------------------------

        public static void AddCoins(int amount)
        {
            Data.coins = Math.Max(0, Data.coins + amount);
            Save();
        }

        public static bool TrySpendCoins(int amount)
        {
            if (Data.coins < amount) return false;
            Data.coins -= amount;
            Save();
            return true;
        }

        public static void AddStars(int amount)
        {
            Data.stars = Math.Max(0, Data.stars + amount);
            Save();
        }

        public static bool TrySpendStars(int amount)
        {
            if (Data.stars < amount) return false;
            Data.stars -= amount;
            Save();
            return true;
        }
    }
}
