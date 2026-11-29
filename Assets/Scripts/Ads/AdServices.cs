using System;
using System.Collections;
using CozyShelf.Core;
using UnityEngine;

namespace CozyShelf.Ads
{
    /// <summary>Ad SDK abstraction (Яндекс РСЯ / Appodeal / CAS.AI — ТЗ §6.1).</summary>
    public interface IAdService
    {
        void ShowBanner(Action<bool> onResult);
        void HideBanner();
        void ShowInterstitial(Action<bool> onClosed);
        void ShowRewarded(AdPlacement placement, Action<bool> onRewarded);
    }

    /// <summary>
    /// Development stand-in: instant "views", logs everything. Used in the
    /// editor and whenever no real SDK symbol (YA_GAMES / APPODEAL / CAS) is set.
    /// </summary>
    public sealed class MockAdService : IAdService
    {
        private readonly MonoBehaviour _host;

        public MockAdService(MonoBehaviour host)
        {
            _host = host;
        }

        public void ShowBanner(Action<bool> onResult)
        {
            Debug.Log("[ads] banner shown (mock)");
            onResult?.Invoke(true);
        }

        public void HideBanner()
        {
            Debug.Log("[ads] banner hidden (mock)");
        }

        public void ShowInterstitial(Action<bool> onClosed)
        {
            Debug.Log("[ads] interstitial shown (mock)");
            if (_host != null) _host.StartCoroutine(Delay(0.4f, () => onClosed?.Invoke(true)));
            else onClosed?.Invoke(true);
        }

        public void ShowRewarded(AdPlacement placement, Action<bool> onRewarded)
        {
            Debug.Log("[ads] rewarded shown (mock) placement=" + placement);
            if (_host != null) _host.StartCoroutine(Delay(0.6f, () => onRewarded?.Invoke(true)));
            else onRewarded?.Invoke(true);
        }

        private static IEnumerator Delay(float seconds, Action done)
        {
            yield return new WaitForSecondsRealtime(seconds);
            done();
        }
    }

#if YA_GAMES
    /// <summary>
    /// Yandex Games SDK adapter. Define the YA_GAMES scripting symbol after
    /// importing the SDK (Packages/YandexGamesPlugin) and adjust the calls to
    /// the exact SDK version you use.
    /// </summary>
    public sealed class YandexAdsService : IAdService
    {
        public void ShowBanner(Action<bool> onResult)
        {
            // YaGames.Sdk.MakeBannerAvailable();
            // YaGames.Sdk.ShowBanner();
            onResult?.Invoke(true);
        }

        public void HideBanner()
        {
            // YaGames.Sdk.HideBanner();
        }

        public void ShowInterstitial(Action<bool> onClosed)
        {
            // YaGames.Sdk.ShowFullscreenAdv(new YaGames.FullscreenAdvCallbacks
            // {
            //     onClose = dismissed => onClosed?.Invoke(!dismissed)
            // });
            onClosed?.Invoke(true);
        }

        public void ShowRewarded(AdPlacement placement, Action<bool> onRewarded)
        {
            // YaGames.Sdk.ShowRewardedVideo(new YaGames.RewardedVideoCallbacks
            // {
            //     onRewarded = () => onRewarded?.Invoke(true),
            //     onClose = () => onRewarded?.Invoke(false)
            // });
            onRewarded?.Invoke(true);
        }
    }
#endif

#if APPODEAL
    /// <summary>Appodeal adapter — wire Appodeal iOS/Android APIs here.</summary>
    public sealed class AppodealAdsService : IAdService
    {
        public void ShowBanner(Action<bool> onResult) => onResult?.Invoke(true);
        public void HideBanner() { }
        public void ShowInterstitial(Action<bool> onClosed) => onClosed?.Invoke(true);
        public void ShowRewarded(AdPlacement placement, Action<bool> onRewarded) => onRewarded?.Invoke(true);
    }
#endif

    public static class AdServices
    {
        public static IAdService Create(MonoBehaviour host)
        {
#if YA_GAMES
            return new YandexAdsService();
#elif APPODEAL
            return new AppodealAdsService();
#else
            return new MockAdService(host);
#endif
        }
    }
}
