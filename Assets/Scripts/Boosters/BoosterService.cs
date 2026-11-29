using System;
using CozyShelf.Analytics;
using CozyShelf.Core;
using CozyShelf.Save;
using UnityEngine;

namespace CozyShelf.Boosters
{
    /// <summary>
    /// Booster bookkeeping (ТЗ §3): the first 2 uses of every booster are free,
    /// afterwards they cost coins or a rewarded ad. Pure state — the effects
    /// themselves live in GameController.
    /// </summary>
    public static class BoosterService
    {
        public static string NameKey(BoosterId id)
        {
            switch (id)
            {
                case BoosterId.Undo: return "booster_undo";
                case BoosterId.AutoMatch: return "booster_auto";
                case BoosterId.Shuffle: return "booster_shuffle";
                default: return "booster_extra";
            }
        }

        public static string IconKey(BoosterId id)
        {
            switch (id)
            {
                case BoosterId.Undo: return "icon_undo";
                case BoosterId.AutoMatch: return "icon_wand";
                case BoosterId.Shuffle: return "icon_shuffle";
                default: return "icon_shelf_plus";
            }
        }

        public static int TotalUsed(BoosterId id)
        {
            int i = (int)id;
            var uses = SaveSystem.Data.boosterUses;
            return i >= 0 && i < uses.Length ? uses[i] : 0;
        }

        public static int FreeLeft(BoosterId id)
        {
            int i = (int)id;
            var d = SaveSystem.Data;
            int grants = i >= 0 && i < d.boosterAdGrants.Length ? d.boosterAdGrants[i] : 0;
            int left = GameConfig.FreeBoosterUses + grants - TotalUsed(id);
            return left < 0 ? 0 : left;
        }

        /// <summary>A rewarded ad adds one use to the free pool (ТЗ §3).</summary>
        public static void GrantAdUse(BoosterId id)
        {
            int i = (int)id;
            var d = SaveSystem.Data;
            if (i >= 0 && i < d.boosterAdGrants.Length) d.boosterAdGrants[i]++;
            SaveSystem.Save();
        }

        public static bool IsFree(BoosterId id) => FreeLeft(id) > 0;

        public static int CoinCost(BoosterId id)
        {
            int i = (int)id;
            return i >= 0 && i < GameConfig.BoosterCoinCost.Length
                ? GameConfig.BoosterCoinCost[i]
                : 100;
        }

        /// <summary>Registers a use (free or paid). Returns true on success.</summary>
        public static bool TryConsume(BoosterId id, bool free)
        {
            if (free && !IsFree(id)) return false;
            if (!free)
            {
                if (!SaveSystem.TrySpendCoins(CoinCost(id))) return false;
            }
            int i = (int)id;
            var d = SaveSystem.Data;
            if (i >= 0 && i < d.boosterUses.Length) d.boosterUses[i]++;
            SaveSystem.Save();
            Analytics.Analytics.Event("booster_used",
                "booster", id.ToString().ToLowerInvariant(),
                "free_left", FreeLeft(id).ToString(),
                "paid", free ? "0" : "1");
            return true;
        }

        /// <summary>Whether the player can activate the booster right now.</summary>
        public static bool CanUse(BoosterId id)
        {
            return IsFree(id) || SaveSystem.Data.coins >= CoinCost(id);
        }
    }
}
