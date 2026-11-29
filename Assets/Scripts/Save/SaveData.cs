using System;

namespace CozyShelf.Save
{
    /// <summary>Persistent player data (ТЗ §7 — local save as JSON).</summary>
    [Serializable]
    public sealed class SaveData
    {
        public int level = 1;
        public int coins = 150;          // small starter stash
        public int stars = 0;
        public int[] boosterUses = { 0, 0, 0, 0 };       // undo, auto, shuffle, extra
        public int[] boosterAdGrants = { 0, 0, 0, 0 };   // uses granted by rewarded ads
        public int[] furnitureOwned = Array.Empty<int>();
        public int[] themesOwned = { 0 };             // 0 = base theme
        public bool sound = true;
        public bool vibration = true;
        public string lang = "ru";
        public long chestAt = 0;          // unix seconds of last free chest claim
        public bool noAds = false;
        public long lastInterstitial = 0; // unix seconds
        public long lastRewarded = 0;     // unix seconds
        public int bestCombo = 0;

        public bool HasFurniture(int id) => Array.IndexOf(furnitureOwned, id) >= 0;
        public bool HasTheme(int id) => Array.IndexOf(themesOwned, id) >= 0;

        public void AddFurniture(int id)
        {
            if (HasFurniture(id)) return;
            var list = new System.Collections.Generic.List<int>(furnitureOwned) { id };
            furnitureOwned = list.ToArray();
        }

        public void AddTheme(int id)
        {
            if (HasTheme(id)) return;
            var list = new System.Collections.Generic.List<int>(themesOwned) { id };
            themesOwned = list.ToArray();
        }
    }
}
