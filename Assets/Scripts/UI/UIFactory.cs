using System;
using UnityEngine;
using UnityEngine.UI;

namespace CozyShelf.UI
{
    /// <summary>Small code-driven uGUI builders (the project ships no prefabs).</summary>
    public static class UIFactory
    {
        public static readonly Vector2 ReferenceResolution = new Vector2(1080f, 1920f);

        public static Font Font => Art.DefaultFont;

        public static Canvas CreateCanvas(string name, int sortingOrder)
        {
            var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = ReferenceResolution;
            // width-based scaling: content always fills the screen edge to edge;
            // the extra height of tall phones is distributed by anchored layouts
            scaler.matchWidthOrHeight = 0f;
            return canvas;
        }

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            if (parent != null) rt.SetParent(parent, false);
            return rt;
        }

        public static void SetAnchors(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 pivot, Vector2 anchoredPos, Vector2 size)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
        }

        public static void Stretch(RectTransform rt, float left = 0, float right = 0,
            float top = 0, float bottom = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        public static Image Img(Transform parent, string name, Sprite sprite, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public static Text Label(Transform parent, string name, string text, int size,
            Color color, TextAnchor anchor = TextAnchor.MiddleCenter, bool bold = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            var label = go.GetComponent<Text>();
            label.font = Font;
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.alignment = anchor;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            if (bold) label.fontStyle = FontStyle.Bold;
            return label;
        }

        public static Button MakeButton(Transform parent, string name, Sprite background, Color bgColor,
            Action onClick, float width, float height)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.sizeDelta = new Vector2(width, height);
            var img = go.GetComponent<Image>();
            img.sprite = background;
            img.color = bgColor;
            img.raycastTarget = true;
            img.type = Image.Type.Sliced;
            var button = go.GetComponent<Button>();
            button.targetGraphic = img;
            if (onClick != null)
            {
                button.onClick.AddListener(() =>
                {
                    Juice.Sfx.Click();
                    onClick();
                });
            }
            return button;
        }

        /// <summary>Round icon button with an optional label under/inside.</summary>
        public static Button IconButton(Transform parent, string name, Sprite icon, Action onClick,
            float size, Color? background = null)
        {
            Button button = MakeButton(parent, name, Art.Get("slot_bg"),
                background ?? new Color(1f, 1f, 1f, 0.92f), onClick, size, size);
            var iconRt = Rect("icon", button.transform);
            float pad = size * 0.22f;
            Stretch(iconRt, pad, pad, pad, pad);
            var img = Img(iconRt, "img", icon, Color.white);
            Stretch((RectTransform)img.transform);
            return button;
        }

        /// <summary>Horizontal chip: icon + text (coins, stars, level).</summary>
        public static RectTransform Chip(Transform parent, string name, Sprite icon, string text,
            int fontSize, Color bg, out Text label)
        {
            var chip = Rect(name, parent);
            chip.sizeDelta = new Vector2(230f, 86f);
            var bgImg = Img(chip, "bg", Art.Get("plank"), bg);
            Stretch((RectTransform)bgImg.transform);
            bgImg.type = Image.Type.Sliced;

            var iconRt = Rect("icon", chip);
            SetAnchors(iconRt, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f),
                new Vector2(14f, 0f), new Vector2(56f, 56f));
            Img(iconRt, "img", icon, Color.white);

            var textRt = Rect("text", chip);
            SetAnchors(textRt, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 0.5f),
                new Vector2(80f, 0f), new Vector2(-16f, 60f));
            label = Label(textRt, "label", text, fontSize, Color.white, TextAnchor.MiddleLeft, true);
            Stretch(label.rectTransform);
            label.alignment = TextAnchor.MiddleLeft;
            return chip;
        }

        public static RectTransform Modal(Transform overlay, string name, float width, float height)
        {
            var dim = Img(overlay, name + "_dim", Art.Get("veil"), new Color(0.1f, 0.1f, 0.16f, 0.72f));
            Stretch((RectTransform)dim.transform);
            dim.raycastTarget = true;

            var panel = Rect(name, overlay);
            SetAnchors(panel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(width, height));
            var bg = Img(panel, "bg", Art.Get("plank"), new Color(0.99f, 0.96f, 0.9f, 1f));
            Stretch((RectTransform)bg.transform);
            bg.type = Image.Type.Sliced;
            return panel;
        }
    }
}
