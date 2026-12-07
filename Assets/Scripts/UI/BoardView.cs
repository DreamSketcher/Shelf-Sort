using System;
using System.Collections;
using System.Collections.Generic;
using CozyShelf.Core;
using CozyShelf.Juice;
using CozyShelf.Meta;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CozyShelf.UI
{
    /// <summary>Click target for one front-row slot.</summary>
    public sealed class SlotView : MonoBehaviour, IPointerClickHandler
    {
        public int Shelf;
        public int Slot;
        public Action<int, int> OnTap;

        public void OnPointerClick(PointerEventData eventData)
        {
            OnTap?.Invoke(Shelf, Slot);
        }
    }

    /// <summary>
    /// Renders a LevelModel: shelves, front/back rows, locks, secrets, selection
    /// and the flight/match/slide animations (ТЗ §2, §5).
    /// </summary>
    public sealed class BoardView : MonoBehaviour
    {
        private const float GapFactor = 0.16f;     // slot gap / slot size
        private const float DepthOffset = 0.44f;   // back-row y offset / slot size
        private const float MinSlot = 56f;
        private const float MaxSlot = 240f;        // fills the board area on 1080-wide canvas

        private LevelModel _model;
        private RectTransform _root;
        private Action<int, int> _tapHandler;
        private float _slot = 120f;

        private sealed class ShelfShell
        {
            public RectTransform Root;
            public RectTransform Plank;
            public GameObject LockOverlay;
            public readonly GameObject[] Slots = new GameObject[ShelfModel.Width];
        }

        private readonly List<ShelfShell> _shells = new List<ShelfShell>();
        private readonly Dictionary<int, RectTransform> _items = new Dictionary<int, RectTransform>();

        public void Init(RectTransform root, Action<int, int> tapHandler)
        {
            _root = root;
            _tapHandler = tapHandler;
        }

        private static int Key(int s, int l, int c) => s * 1000 + l * 10 + c;

        // ------------------------------------------------------------------
        // Build / sync
        // ------------------------------------------------------------------
        public void Build(LevelModel model)
        {
            _model = model;
            Rebuild();
        }

        public void SyncAll()
        {
            if (_model != null) Rebuild();
        }

        private void Rebuild()
        {
            foreach (ShelfShell shell in _shells)
                if (shell.Root != null) Destroy(shell.Root.gameObject);
            _shells.Clear();
            _items.Clear();

            int shelves = _model.Shelves.Count;
            if (shelves == 0) return;
            int depth = 0;
            for (int s = 0; s < shelves; s++)
                depth = Mathf.Max(depth, _model.Shelves[s].Depth);

            Rect rect = _root.rect;
            float unit = 1f + DepthOffset * (depth - 1);
            float fitH = rect.height / (shelves * unit + (shelves - 1) * 0.12f + 0.4f);
            float fitW = rect.width / (3f * (1f + GapFactor) + 0.5f);
            _slot = Mathf.Clamp(Mathf.Min(fitH, fitW), MinSlot, MaxSlot);

            float gap = _slot * 0.12f;
            float blockH = _slot * unit;
            // vertically centre the shelf stack in the board area so small
            // (shallow) levels do not leave a dead void under the top shelf
            float stack = shelves * blockH + (shelves - 1) * gap;
            float topPad = Mathf.Max(_slot * 0.15f, (rect.height - stack) / 2f);
            float topY = rect.yMax - topPad;

            for (int s = 0; s < shelves; s++)
            {
                var shell = new ShelfShell();
                var go = new GameObject("shelf_" + s, typeof(RectTransform));
                shell.Root = (RectTransform)go.transform;
                shell.Root.SetParent(_root, false);
                shell.Root.anchorMin = new Vector2(0.5f, 0.5f);
                shell.Root.anchorMax = new Vector2(0.5f, 0.5f);
                shell.Root.sizeDelta = new Vector2(rect.width, blockH);

                float cy = topY - s * (blockH + gap) - blockH / 2f;
                shell.Root.anchoredPosition = new Vector2(0f, cy);

                // plank behind the front row
                var plankGo = new GameObject("plank", typeof(RectTransform), typeof(Image));
                shell.Plank = (RectTransform)plankGo.transform;
                shell.Plank.SetParent(shell.Root, false);
                shell.Plank.sizeDelta = new Vector2(_slot * (3f + 2f * GapFactor) + _slot * 0.22f, _slot * 1.18f);
                shell.Plank.anchoredPosition = new Vector2(0f, -_slot * 0.06f);
                var plankImg = plankGo.GetComponent<Image>();
                plankImg.sprite = Art.Get("plank");
                plankImg.type = Image.Type.Sliced;
                plankImg.raycastTarget = false;
                plankImg.color = _model.Shelves[s].IsTemporary
                    ? new Color(0.55f, 0.75f, 0.95f, 0.9f)
                    : new Color(0.82f, 0.62f, 0.42f, 0.95f);

                // front slots
                for (int c = 0; c < ShelfModel.Width; c++)
                {
                    var slotGo = new GameObject("slot", typeof(RectTransform), typeof(Image), typeof(SlotView));
                    var slotRt = (RectTransform)slotGo.transform;
                    slotRt.SetParent(shell.Root, false);
                    slotRt.sizeDelta = new Vector2(_slot, _slot);
                    slotRt.anchoredPosition = SlotPos(0, c);
                    var img = slotGo.GetComponent<Image>();
                    img.sprite = Art.Get("slot_bg");
                    img.type = Image.Type.Sliced;
                    img.color = new Color(1f, 1f, 1f, 0.35f);

                    var view = slotGo.GetComponent<SlotView>();
                    view.Shelf = s;
                    view.Slot = c;
                    view.OnTap = _tapHandler;

                    bool usable = _model.CanUseShelf(s);
                    img.raycastTarget = usable;
                    shell.Slots[c] = slotGo;
                }

                // lock overlay
                if (_model.Shelves[s].Locked)
                {
                    var lockGo = new GameObject("lock", typeof(RectTransform), typeof(Image));
                    var lockRt = (RectTransform)lockGo.transform;
                    lockRt.SetParent(shell.Root, false);
                    lockRt.sizeDelta = new Vector2(rect.width, blockH);
                    lockRt.anchoredPosition = Vector2.zero;
                    var lockImg = lockGo.GetComponent<Image>();
                    lockImg.sprite = Art.Get("veil");
                    lockImg.raycastTarget = false;
                    lockImg.color = new Color(0.15f, 0.16f, 0.22f, 0.62f);

                    var iconGo = new GameObject("icon", typeof(RectTransform), typeof(Image));
                    var iconRt = (RectTransform)iconGo.transform;
                    iconRt.SetParent(lockRt, false);
                    iconRt.sizeDelta = new Vector2(_slot * 0.7f, _slot * 0.7f);
                    iconRt.anchoredPosition = new Vector2(0f, _slot * 0.1f);
                    var icon = iconGo.GetComponent<Image>();
                    icon.sprite = Art.Get("lock");
                    icon.raycastTarget = false;
                    shell.LockOverlay = lockGo;
                }

                _shells.Add(shell);
                SpawnShelfItems(s);
            }
        }

        private Vector2 SlotPos(int layer, int slotIndex)
        {
            float x = (slotIndex - 1) * (_slot * (1f + GapFactor));
            float frontY = -_slot * 0.06f;
            float y = frontY + layer * _slot * DepthOffset;
            return new Vector2(x, y);
        }

        private void SpawnShelfItems(int s)
        {
            ShelfModel shelf = _model.Shelves[s];
            int theme = ThemeCatalog.CurrentId;
            for (int l = 0; l < shelf.Depth; l++)
            {
                for (int c = 0; c < ShelfModel.Width; c++)
                {
                    Cell cell = shelf.Layers[l][c];
                    if (!cell.Filled) continue;
                    CreateItem(s, l, c, cell, theme);
                }
            }
        }

        private void CreateItem(int s, int l, int c, Cell cell, int theme)
        {
            ShelfShell shell = _shells[s];
            var go = new GameObject("item", typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(shell.Root, false);
            rt.sizeDelta = new Vector2(_slot * 0.94f, _slot * 0.94f);
            rt.anchoredPosition = SlotPos(l, c);
            float scale = 1f - 0.16f * l;
            rt.localScale = Vector3.one * scale;

            var img = go.GetComponent<Image>();
            img.sprite = Art.ItemSprite(theme, cell.Type, cell.Secret);
            img.raycastTarget = false;

            if (l > 0)
            {
                var cg = go.AddComponent<CanvasGroup>();
                cg.alpha = Mathf.Clamp01(0.85f - 0.2f * l);
                cg.blocksRaycasts = false;
            }

            _items[Key(s, l, c)] = rt;
        }

        // ------------------------------------------------------------------
        // Selection / taps
        // ------------------------------------------------------------------
        public void SetSelected(int shelf, int slot, bool on)
        {
            if (!_items.TryGetValue(Key(shelf, 0, slot), out RectTransform rt)) return;
            if (on)
            {
                var glow = rt.Find("glow");
                if (glow == null)
                {
                    var g = new GameObject("glow", typeof(RectTransform), typeof(Image));
                    var grt = (RectTransform)g.transform;
                    grt.SetParent(rt, false);
                    grt.sizeDelta = new Vector2(_slot * 1.22f, _slot * 1.22f);
                    grt.SetAsFirstSibling();
                    var gi = g.GetComponent<Image>();
                    gi.sprite = Art.Get("glow");
                    gi.color = new Color(1f, 0.95f, 0.55f, 0.85f);
                    gi.raycastTarget = false;
                }
                Tween.Run(Tween.ScaleTo(rt, Vector3.one * 1.15f, 0.1f));
            }
            else
            {
                Transform glow = rt.Find("glow");
                if (glow != null) Destroy(glow.gameObject);
                Tween.Run(Tween.ScaleTo(rt, Vector3.one, 0.1f));
            }
        }

        public void PunchSlot(int shelf, int slot)
        {
            if (_items.TryGetValue(Key(shelf, 0, slot), out RectTransform item))
            {
                Tween.Run(Tween.Punch(item, 1.18f, 0.16f));
                return;
            }
            ShelfShell shell = _shells[shelf];
            if (shell != null && shell.Slots[slot] != null)
                Tween.Run(Tween.Punch((RectTransform)shell.Slots[slot].transform, 1.1f, 0.14f));
        }

        public void RevealSecret(int shelf, int slot)
        {
            if (!_items.TryGetValue(Key(shelf, 0, slot), out RectTransform rt)) return;
            Cell cell = _model.Shelves[shelf].Layers[0][slot];
            var img = rt.GetComponent<Image>();
            if (img != null) img.sprite = Art.ItemSprite(ThemeCatalog.CurrentId, cell.Type, false);
            Tween.Run(Tween.Punch(rt, 1.25f, 0.2f));
        }

        // ------------------------------------------------------------------
        // Animations
        // ------------------------------------------------------------------
        public void AnimateMove(int fromShelf, int fromSlot, int toShelf, int toSlot, Action done)
        {
            int fromKey = Key(fromShelf, 0, fromSlot);
            if (!_items.TryGetValue(fromKey, out RectTransform rt))
            {
                done?.Invoke();
                return;
            }
            _items.Remove(fromKey);
            _items[Key(toShelf, 0, toSlot)] = rt;
            Vector2 target = SlotPos(0, toSlot);
            if (fromShelf != toShelf)
            {
                // move between shelf roots: reparent keeping visual position
                ShelfShell targetShell = _shells[toShelf];
                rt.SetParent(targetShell.Root, false);
                rt.anchoredPosition = SlotPos(0, fromSlot);
            }
            Tween.Run(MoveThen(rt, target, 0.14f, done));
        }

        private static IEnumerator MoveThen(RectTransform rt, Vector2 to, float duration, Action done)
        {
            yield return Tween.Move(rt, to, duration);
            done?.Invoke();
        }

        public void AnimateMatch(int shelf, Action done)
        {
            var targets = new List<RectTransform>();
            for (int c = 0; c < ShelfModel.Width; c++)
            {
                int k = Key(shelf, 0, c);
                if (_items.TryGetValue(k, out RectTransform rt))
                {
                    _items.Remove(k);
                    targets.Add(rt);
                }
            }
            Effects.BurstWorld(ShelfCenter(shelf), new Color(1f, 0.85f, 0.3f), 14, 110f);
            Tween.Run(MatchLife(targets, done));
        }

        private static IEnumerator MatchLife(List<RectTransform> targets, Action done)
        {
            float t = 0f;
            while (t < 0.22f)
            {
                t += Time.unscaledDeltaTime;
                float k = 1f - Mathf.Clamp01(t / 0.22f);
                foreach (RectTransform rt in targets)
                {
                    if (rt == null) continue;
                    rt.localScale = Vector3.one * k;
                    var img = rt.GetComponent<Image>();
                    if (img != null)
                    {
                        Color col = img.color;
                        col.a = k;
                        img.color = col;
                    }
                }
                yield return null;
            }
            foreach (RectTransform rt in targets)
                if (rt != null) Destroy(rt.gameObject);
            done?.Invoke();
        }

        public void AnimateSlide(int shelf, Action done)
        {
            ShelfModel model = _model.Shelves[shelf];
            bool moved = false;
            for (int l = 1; l < model.Depth; l++)
            {
                for (int c = 0; c < ShelfModel.Width; c++)
                {
                    if (!model.Layers[l][c].Filled) continue;
                    int fromKey = Key(shelf, l, c);
                    int toKey = Key(shelf, l - 1, c);
                    if (!_items.TryGetValue(fromKey, out RectTransform rt)) continue;
                    if (_items.ContainsKey(toKey)) { Destroy(rt.gameObject); _items.Remove(fromKey); continue; }
                    _items.Remove(fromKey);
                    _items[toKey] = rt;
                    Vector2 target = SlotPos(l - 1, c);
                    float targetScale = 1f - 0.16f * (l - 1);
                    Tween.Run(SlideItem(rt, target, targetScale, l - 1));
                    moved = true;
                }
            }
            if (!moved) done?.Invoke();
            else done?.Invoke();
        }

        private static IEnumerator SlideItem(RectTransform rt, Vector2 to, float scale, int layer)
        {
            Vector3 fromScale = rt.localScale;
            var cg = rt.GetComponent<CanvasGroup>();
            float fromAlpha = cg != null ? cg.alpha : 1f;
            float toAlpha = layer == 0 ? 1f : Mathf.Clamp01(0.85f - 0.2f * layer);
            float t = 0f;
            while (t < 0.24f && rt != null)
            {
                t += Time.unscaledDeltaTime;
                float k = Tween.OutCubic(Mathf.Clamp01(t / 0.24f));
                rt.anchoredPosition = Vector2.LerpUnclamped(rt.anchoredPosition, to, k);
                rt.localScale = Vector3.LerpUnclamped(fromScale, Vector3.one * scale, k);
                if (cg != null) cg.alpha = Mathf.Lerp(fromAlpha, toAlpha, k);
                yield return null;
            }
            if (rt == null) yield break;
            rt.anchoredPosition = to;
            rt.localScale = Vector3.one * scale;
            if (cg != null)
            {
                if (layer == 0) Destroy(cg);
                else cg.alpha = toAlpha;
            }
        }

        public void AnimateUnlock(int shelf, Action done)
        {
            if (shelf < 0 || shelf >= _shells.Count)
            {
                for (int s = 0; s < _shells.Count; s++) AnimateUnlockOne(s);
                done?.Invoke();
                return;
            }
            AnimateUnlockOne(shelf);
            done?.Invoke();
        }

        private void AnimateUnlockOne(int shelf)
        {
            ShelfShell shell = _shells[shelf];
            if (shell.LockOverlay == null) return;
            GameObject overlay = shell.LockOverlay;
            shell.LockOverlay = null;
            var img = overlay.GetComponent<Image>();
            Tween.Run(FadeDestroy(img, overlay));
            // slots become clickable again
            for (int c = 0; c < ShelfModel.Width; c++)
            {
                var slotImg = shell.Slots[c] != null ? shell.Slots[c].GetComponent<Image>() : null;
                if (slotImg != null) slotImg.raycastTarget = true;
            }
            Tween.Run(Tween.Punch(shell.Root, 1.05f, 0.25f));
        }

        private static IEnumerator FadeDestroy(Image img, GameObject go)
        {
            float t = 0f;
            while (t < 0.3f)
            {
                t += Time.unscaledDeltaTime;
                if (img != null)
                {
                    Color c = img.color;
                    c.a = Mathf.Lerp(c.a, 0f, t / 0.3f);
                    img.color = c;
                }
                yield return null;
            }
            if (go != null) Destroy(go);
        }

        // ------------------------------------------------------------------
        // Helpers for effects / controller
        // ------------------------------------------------------------------
        /// <summary>World-space center of a shelf's front row (for particles).</summary>
        public Vector3 ShelfCenter(int shelf)
        {
            if (shelf < 0 || shelf >= _shells.Count || _shells[shelf].Root == null)
                return _root != null ? _root.position : Vector3.zero;
            return _shells[shelf].Root.position;
        }

        public float SlotSize => _slot;
    }
}
