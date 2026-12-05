using UnityEngine;

namespace CozyShelf.Juice
{
    /// <summary>
    /// Haptic feedback (ТЗ §5): Light on placement, Medium on match.
    /// Android uses VibrationEffect where available; editor is a no-op.
    /// </summary>
    public static class Haptics
    {
        private static bool _enabled = true;

        public static void SetEnabled(bool enabled) => _enabled = enabled;

        public static void Light()
        {
            if (!_enabled) return;
            Vibrate(18);
        }

        public static void Medium()
        {
            if (!_enabled) return;
            Vibrate(35);
        }

        private static void Vibrate(int ms)
        {
#if UNITY_EDITOR
            return;
#elif UNITY_ANDROID
            try
            {
                using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                {
                    AndroidJavaObject activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                    AndroidJavaObject vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                    if (vibrator != null)
                    {
                        using (var effect = new AndroidJavaClass("android.os.VibrationEffect"))
                        {
                            AndroidJavaObject ve = effect.CallStatic<AndroidJavaObject>("createOneShot", ms, -1);
                            vibrator.Call("vibrate", ve);
                        }
                        return;
                    }
                }
            }
            catch { /* fall through */ }
            Handheld.Vibrate();
#else
            return; // WebGL / desktop: no vibration API
#endif
        }
    }
}
