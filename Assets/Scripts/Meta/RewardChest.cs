using System;
using CozyShelf.Analytics;
using CozyShelf.Core;
using CozyShelf.Save;

namespace CozyShelf.Meta
{
    /// <summary>Free coin chest every 4 hours (ТЗ §6.1 item 4).</summary>
    public static class RewardChest
    {
        private static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        public static long ReadyIn
        {
            get
            {
                long readyAt = SaveSystem.Data.chestAt + GameConfig.ChestCooldownSeconds;
                long left = readyAt - Now;
                return left > 0 ? left : 0;
            }
        }

        public static bool IsReady => ReadyIn == 0;

        public static int Claim()
        {
            if (!IsReady) return 0;
            SaveSystem.Data.chestAt = Now;
            SaveSystem.Save();
            SaveSystem.AddCoins(GameConfig.ChestCoins);
            Analytics.Analytics.Event("chest_claimed",
                "coins", GameConfig.ChestCoins.ToString());
            return GameConfig.ChestCoins;
        }

        public static string TimeLabel
        {
            get
            {
                long s = ReadyIn;
                if (s <= 0) return "✓";
                TimeSpan t = TimeSpan.FromSeconds(s);
                return t.Hours > 0 ? string.Format("{0}:{1:00}", t.Hours, t.Minutes)
                                   : string.Format("{0:00}:{1:00}", t.Minutes, t.Seconds);
            }
        }
    }
}
