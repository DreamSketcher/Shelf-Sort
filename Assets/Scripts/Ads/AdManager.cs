using System;
using CozyShelf.Analytics;
using CozyShelf.Core;
using CozyShelf.Save;
using UnityEngine;

namespace CozyShelf.Ads
{
    /// <summary>
    /// Ad orchestration with the loyalty rules from ТЗ §6.1:
    ///  - interstitial only after "Next level", never on levels 1-3,
    ///    at most once per 120 s;
    ///  - a rewarded view pushes the interstitial timer by another 120 s;
    ///  - No-Ads purchase kills interstitials + banner (rewarded stays).
    /// </summary>
    public static class AdManager
    {
        public static IAdService Service;

        public static void Init(IAdService service)
        {
            Service = service;
        }

        private static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        public static bool BannerEnabled => !SaveSystem.Data.noAds;

        public static bool InterstitialAllowed(int justCompletedLevel)
        {
            var d = SaveSystem.Data;
            if (d.noAds) return false;
            if (justCompletedLevel < GameConfig.MinLevelForInterstitial) return false;
            long next = d.lastInterstitial + GameConfig.InterstitialCooldownSeconds;
            return Now >= next;
        }

        /// <summary>Shows an interstitial when allowed; onDone(false) = skipped.</summary>
        public static void ShowInterstitialIfAllowed(int justCompletedLevel, Action<bool> onDone)
        {
            if (Service == null || !InterstitialAllowed(justCompletedLevel))
            {
                onDone?.Invoke(false);
                return;
            }
            Service.ShowInterstitial(shown =>
            {
                if (shown)
                {
                    SaveSystem.Data.lastInterstitial = Now;
                    SaveSystem.Save();
                    Analytics.Analytics.Event("ad_interstitial_shown",
                        "level", justCompletedLevel.ToString());
                }
                onDone?.Invoke(shown);
            });
        }

        public static void ShowRewarded(AdPlacement placement, Action<bool> onRewarded)
        {
            if (Service == null)
            {
                onRewarded?.Invoke(false);
                return;
            }
            Service.ShowRewarded(placement, earned =>
            {
                if (earned)
                {
                    var d = SaveSystem.Data;
                    d.lastRewarded = Now;
                    // rewarded view pushes the interstitial timer forward
                    long pushed = Now + GameConfig.RewardedPushesInterstitialSeconds;
                    if (pushed > d.lastInterstitial + GameConfig.InterstitialCooldownSeconds)
                        d.lastInterstitial = pushed - GameConfig.InterstitialCooldownSeconds;
                    SaveSystem.Save();
                    Analytics.Analytics.Event("ad_rewarded_watched",
                        "placement", placement.ToString().ToLowerInvariant());
                }
                onRewarded?.Invoke(earned);
            });
        }

        public static void ShowBanner(Action<bool> onResult)
        {
            if (Service == null || !BannerEnabled)
            {
                onResult?.Invoke(false);
                return;
            }
            Service.ShowBanner(onResult);
        }

        public static void HideBanner()
        {
            Service?.HideBanner();
        }
    }
}
