using System.Collections;
using System.Collections.Generic;
using CozyShelf.UI;
using UnityEngine;
using UnityEngine.UI;

namespace CozyShelf.Juice
{
    /// <summary>
    /// Particle bursts and combo popups built from uGUI images (ТЗ §5):
    /// stars/sparkles on match, x2/x3 combo multiplier callouts.
    /// </summary>
    public static class Effects
    {
        private static RectTransform _container;

        public static void Init(RectTransform container)
        {
            _container = container;
        }

        /// <summary>Burst at a world-space position (board objects).</summary>
        public static void BurstWorld(Vector3 worldPos, Color color, int count = 12, float spread = 90f)
        {
            if (_container == null) return;
            Camera cam = null;
            Vector2 local;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    _container, RectTransformUtility.WorldToScreenPoint(cam, worldPos), cam, out local))
                Burst(local, color, count, spread);
        }

        /// <summary>Combo popup at a world-space position.</summary>
        public static void ComboPopupWorld(Vector3 worldPos, int multiplier)
        {
            if (_container == null || multiplier < 2) return;
            Camera cam = null;
            Vector2 local;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    _container, RectTransformUtility.WorldToScreenPoint(cam, worldPos), cam, out local))
                ComboPopup(local, multiplier);
        }

        /// <summary>Star/confetti burst at a container-local position.</summary>
        public static void Burst(Vector2 position, Color color, int count = 12, float spread = 90f)
        {
            if (_container == null) return;
            Sprite star = Art.Get("star_small");
            Sprite dot = Art.Get("dot");
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("fx", typeof(Image));
                var img = go.GetComponent<Image>();
                img.sprite = i % 2 == 0 ? star : dot;
                img.color = color;
                img.raycastTarget = false;
                var rt = (RectTransform)go.transform;
                rt.SetParent(_container, false);
                rt.sizeDelta = new Vector2(26 + Random.Range(0, 16), 26 + Random.Range(0, 16));
                rt.anchoredPosition = position;
                float angle = Random.Range(0f, 360f) * Mathf.Deg2Rad;
                float dist = Random.Range(spread * 0.4f, spread);
                Vector2 target = position + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * dist;
                Tween.Run(FlyAndFade(rt, img, target, Random.Range(0.35f, 0.6f)));
            }
        }

        private static IEnumerator FlyAndFade(RectTransform rt, Image img, Vector2 target, float duration)
        {
            Vector2 from = rt.anchoredPosition;
            float rot = Random.Range(-140f, 140f);
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / duration);
                rt.anchoredPosition = Vector2.LerpUnclamped(from, target, Tween.OutCubic(k));
                rt.localRotation = Quaternion.Euler(0, 0, rot * k);
                Color c = img.color;
                c.a = 1f - k;
                img.color = c;
                yield return null;
            }
            Object.Destroy(rt.gameObject);
        }

        /// <summary>Short floating "+15" style text at a world-space position.</summary>
        public static void FloatTextWorld(Vector3 worldPos, string text, Color color)
        {
            if (_container == null) return;
            Camera cam = null;
            Vector2 local;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    _container, RectTransformUtility.WorldToScreenPoint(cam, worldPos), cam, out local))
                FloatText(local, text, color);
        }

        /// <summary>Bubble with arbitrary text (e.g. "+15" shelf bonus).</summary>
        public static void FloatText(Vector2 position, string text, Color color)
        {
            if (_container == null) return;
            var go = new GameObject("float", typeof(Image), typeof(Text));
            var rt = (RectTransform)go.transform;
            rt.SetParent(_container, false);
            rt.anchoredPosition = position;
            rt.sizeDelta = new Vector2(240, 120);

            var img = go.GetComponent<Image>();
            img.sprite = Art.Get("bubble");
            img.color = color;
            img.raycastTarget = false;

            var label = go.GetComponent<Text>();
            label.font = Art.DefaultFont;
            label.text = text;
            label.fontSize = 64;
            label.fontStyle = FontStyle.Bold;
            label.color = new Color(0.45f, 0.25f, 0.1f);
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;

            rt.localScale = Vector3.zero;
            Tween.Run(FloatLife(rt, label));
        }

        private static IEnumerator FloatLife(RectTransform rt, Text label)
        {
            yield return Tween.Punch(rt, 1.4f, 0.26f);
            yield return new WaitForSecondsRealtime(0.45f);
            float t = 0f;
            while (t < 0.3f && rt != null)
            {
                t += Time.unscaledDeltaTime;
                rt.anchoredPosition += new Vector2(0f, 60f * Time.unscaledDeltaTime);
                Color c = label.color;
                c.a = 1f - t / 0.3f;
                label.color = c;
                yield return null;
            }
            if (rt != null) Object.Destroy(rt.gameObject);
        }

        /// <summary>"x2" / "x3" combo callout that scales up and fades.</summary>
        public static void ComboPopup(Vector2 position, int multiplier)
        {
            if (_container == null || multiplier < 2) return;
            var go = new GameObject("combo", typeof(Image), typeof(Text));
            var rt = (RectTransform)go.transform;
            rt.SetParent(_container, false);
            rt.anchoredPosition = position;
            rt.sizeDelta = new Vector2(220, 120);

            var img = go.GetComponent<Image>();
            img.sprite = Art.Get("bubble");
            img.color = new Color(1f, 0.95f, 0.55f, 0.95f);
            img.raycastTarget = false;

            var text = go.GetComponent<Text>();
            text.font = Art.DefaultFont;
            text.text = "x" + multiplier;
            text.fontSize = 72;
            text.fontStyle = FontStyle.Bold;
            text.color = new Color(0.95f, 0.35f, 0.25f);
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;

            rt.localScale = Vector3.zero;
            Tween.Run(ComboLife(rt, text));
        }

        private static IEnumerator ComboLife(RectTransform rt, Text text)
        {
            yield return Tween.Punch(rt, 1.5f, 0.28f);
            yield return new WaitForSecondsRealtime(0.35f);
            float t = 0f;
            while (t < 0.3f)
            {
                t += Time.unscaledDeltaTime;
                Color c = text.color;
                c.a = 1f - t / 0.3f;
                text.color = c;
                yield return null;
            }
            Object.Destroy(rt.gameObject);
        }

        /// <summary>Flash a rect (selection glow / highlight).</summary>
        public static void Flash(RectTransform rt)
        {
            Tween.Run(Tween.Punch(rt, 1.15f, 0.16f));
        }
    }
}
