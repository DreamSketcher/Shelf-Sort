using System.Collections;
using UnityEngine;

namespace CozyShelf.Juice
{
    /// <summary>Minimal coroutine tween helpers for UI juice.</summary>
    public static class Tween
    {
        private static MonoBehaviour _host;

        public static void Init(MonoBehaviour host)
        {
            if (_host == null) _host = host;
        }

        public static Coroutine Run(IEnumerator routine)
        {
            return _host != null ? _host.StartCoroutine(routine) : null;
        }

        public static float OutCubic(float t) => 1f - Mathf.Pow(1f - t, 3f);
        public static float OutBack(float t)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
        }

        public static IEnumerator Move(RectTransform rt, Vector2 to, float duration)
        {
            Vector2 from = rt.anchoredPosition;
            float t = 0f;
            while (t < duration && rt != null)
            {
                t += Time.unscaledDeltaTime;
                float k = OutCubic(Mathf.Clamp01(t / duration));
                rt.anchoredPosition = Vector2.LerpUnclamped(from, to, k);
                yield return null;
            }
            if (rt != null) rt.anchoredPosition = to;
        }

        public static IEnumerator MoveLocal(RectTransform rt, Vector3 to, float duration)
        {
            Vector3 from = rt.localPosition;
            float t = 0f;
            while (t < duration && rt != null)
            {
                t += Time.unscaledDeltaTime;
                float k = OutCubic(Mathf.Clamp01(t / duration));
                rt.localPosition = Vector3.LerpUnclamped(from, to, k);
                yield return null;
            }
            if (rt != null) rt.localPosition = to;
        }

        public static IEnumerator ScaleTo(RectTransform rt, Vector3 to, float duration)
        {
            Vector3 from = rt.localScale;
            float t = 0f;
            while (t < duration && rt != null)
            {
                t += Time.unscaledDeltaTime;
                float k = OutCubic(Mathf.Clamp01(t / duration));
                rt.localScale = Vector3.LerpUnclamped(from, to, k);
                yield return null;
            }
            if (rt != null) rt.localScale = to;
        }

        public static IEnumerator Punch(RectTransform rt, float peak, float duration)
        {
            Vector3 baseScale = rt.localScale;
            float t = 0f;
            while (t < duration && rt != null)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / duration);
                float s = Mathf.Lerp(peak, 1f, OutCubic(k));
                rt.localScale = baseScale * s;
                yield return null;
            }
            if (rt != null) rt.localScale = baseScale;
        }

        public static IEnumerator Fade(CanvasGroup group, float to, float duration)
        {
            float from = group.alpha;
            float t = 0f;
            while (t < duration && group != null)
            {
                t += Time.unscaledDeltaTime;
                group.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(t / duration));
                yield return null;
            }
            if (group != null) group.alpha = to;
        }

        public static IEnumerator Delay(float seconds, System.Action after)
        {
            yield return new WaitForSecondsRealtime(seconds);
            after?.Invoke();
        }
    }
}
