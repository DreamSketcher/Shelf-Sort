using System;
using CozyShelf.Save;
using UnityEngine;

namespace CozyShelf.Monetization
{
    /// <summary>
    /// In-app purchases (ТЗ §6.2). Unity IAP / RuStore billing is platform
    /// specific: this controller keeps the entitlement logic and leaves the
    /// store call behind a define so the project compiles out of the box.
    /// </summary>
    public static class IapController
    {
        public const string NoAdsSku = "no_ads";

        public static event Action<bool> NoAdsChanged;

        public static bool NoAdsOwned => SaveSystem.Data.noAds;

        /// <summary>Editor / debug path: grant the entitlement directly.</summary>
        public static void GrantNoAds()
        {
            SaveSystem.Data.noAds = true;
            SaveSystem.Save();
            NoAdsChanged?.Invoke(true);
        }

        public static void RevokeNoAds()
        {
            SaveSystem.Data.noAds = false;
            SaveSystem.Save();
            NoAdsChanged?.Invoke(false);
        }

        /// <summary>
        /// Purchases the No-Ads entitlement. With UNITY_IAP defined, wire
        /// IAppleExtensions/IGooglePlayBillingExtensions here; otherwise the
        /// editor grants it for testing.
        /// </summary>
        public static void BuyNoAds(Action<bool> onResult)
        {
#if UNITY_IAP
            // Initialize Unity IAP with NoAdsSku and call InitiatePurchase on success.
            onResult?.Invoke(false);
#elif UNITY_EDITOR
            GrantNoAds();
            onResult?.Invoke(true);
#else
            onResult?.Invoke(false);
#endif
        }
    }
}
