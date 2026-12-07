namespace CozyShelf.Core
{
    /// <summary>All gameplay & economy tuning in one place (ТЗ §3, §5, §6).</summary>
    public static class GameConfig
    {
        // --- level flow ---
        public const int TutorialLastLevel = 5;      // no locks/timer before this
        public const int LocksFirstLevel = 15;
        public const int SecretsFirstLevel = 25;
        public const int BossFirstLevel = 40;
        public const int BossEvery = 5;
        public const int BossSeconds = 180;
        public const int SecondChanceBonusSeconds = 30;

        // --- combo (ТЗ §5) ---
        public const float ComboWindowSeconds = 3f;
        public const int ComboMaxMultiplier = 3;
        public const int FeverChain = 3;               // chain this long = fever (x2 coins)
        public const int ShelfClearCoins = 15;         // emptied a whole shelf

        // --- boosters (ТЗ §3): first N uses of each are free ---
        public const int FreeBoosterUses = 2;
        public static readonly int[] BoosterCoinCost = { 80, 200, 120, 250 }; // undo, auto, shuffle, extra

        // --- economy (ТЗ §6) ---
        public const int WinCoinsBase = 50;
        public const int WinCoinsVideoMultiplier = 3;   // 50 -> 150 with a rewarded ad
        public const int ChestCoins = 100;
        public const long ChestCooldownSeconds = 4 * 60 * 60;

        // --- ads (ТЗ §6.1) ---
        public const int MinLevelForInterstitial = 4;   // no ads on levels 1-3
        public const int InterstitialCooldownSeconds = 120;
        public const int RewardedPushesInterstitialSeconds = 120;
        public const int BannerHeightPx = 50;
        public const int BannerGapPx = 20;              // safe gap above booster buttons

        // --- meta ---
        public const int StarsEfficiencyParFactor = 100; // moves <= items -> 3*

        // --- saves ---
        public const string SaveKey = "cozy_shelf_save_v1";
    }

    public enum BoosterId
    {
        Undo = 0,
        AutoMatch = 1,
        Shuffle = 2,
        ExtraSlot = 3
    }

    public enum FailReason
    {
        Deadlock,
        Timeout
    }

    public enum AdPlacement
    {
        Booster,
        SecondChance,
        DoubleReward,
        Other
    }
}
