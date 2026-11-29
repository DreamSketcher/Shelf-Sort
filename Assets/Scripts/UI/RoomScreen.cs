using CozyShelf.Juice;
using CozyShelf.Localization;
using CozyShelf.Meta;
using CozyShelf.Save;
using UnityEngine;
using UnityEngine.UI;

namespace CozyShelf.UI
{
    /// <summary>
    /// «Мой магазин»: room preview + furniture bought for stars + item themes
    /// bought for coins (ТЗ §4 — meta game for retention).
    /// </summary>
    public sealed class RoomScreen : MonoBehaviour
    {
        private GameRoot _root;
        private RectTransform _panel;
        private RectTransform _lists;
        private RectTransform _preview;
        private Text _coins;
        private Text _stars;
        private Text _titleLabel;

        public void Init(GameRoot root, RectTransform canvasRoot)
        {
            _root = root;
            _panel = UIFactory.Rect("RoomScreen", canvasRoot);
            UIFactory.Stretch(_panel);
            _panel.gameObject.SetActive(false);
            Build();
        }

        private void Build()
        {
            var bg = UIFactory.Img(_panel, "bg", Art.Get("veil"), new Color(0.93f, 0.94f, 0.9f, 1f));
            UIFactory.Stretch((RectTransform)bg.transform);

            // header
            var header = UIFactory.Rect("header", _panel);
            UIFactory.SetAnchors(header, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1),
                Vector2.zero, new Vector2(0, 140f));
            var headerBg = UIFactory.Img(header, "bg", Art.Get("veil"), new Color(0.24f, 0.26f, 0.34f, 0.96f));
            UIFactory.Stretch((RectTransform)headerBg.transform);

            Button back = UIFactory.IconButton(header, "back", Art.Get("icon_close"),
                () => _root.ShowMenu(), 86f, new Color(0.85f, 0.5f, 0.45f));
            UIFactory.SetAnchors((RectTransform)back.transform, new Vector2(0, 0.5f),
                new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(24f, 0), new Vector2(86f, 86f));

            _titleLabel = UIFactory.Label(header, "title", Loc.T("room_title"), 56, Color.white,
                TextAnchor.MiddleCenter, true);
            var title = _titleLabel;
            UIFactory.SetAnchors(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(500f, 90f));

            var coinChip = UIFactory.Chip(header, "coins", Art.Get("icon_coin"), "0", 42,
                new Color(0.32f, 0.34f, 0.44f, 0.95f), out _coins);
            UIFactory.SetAnchors(coinChip, new Vector2(1, 0.5f), new Vector2(1, 0.5f),
                new Vector2(1, 0.5f), new Vector2(-200f, 0), new Vector2(230f, 82f));
            var starChip = UIFactory.Chip(header, "stars", Art.Get("icon_star"), "0", 42,
                new Color(0.32f, 0.34f, 0.44f, 0.95f), out _stars);
            UIFactory.SetAnchors(starChip, new Vector2(1, 0.5f), new Vector2(1, 0.5f),
                new Vector2(1, 0.5f), new Vector2(-450f, 0), new Vector2(230f, 82f));

            // room preview
            _preview = UIFactory.Rect("preview", _panel);
            UIFactory.SetAnchors(_preview, new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(0.5f, 1), new Vector2(0, -160f), new Vector2(1000f, 520f));
            var wall = UIFactory.Img(_preview, "wall", Art.Get("veil"), new Color(0.88f, 0.86f, 0.8f, 1f));
            wall.type = Image.Type.Sliced;
            UIFactory.Stretch((RectTransform)wall.transform);
            wall.name = "wall";
            var floor = UIFactory.Img(_preview, "floor", Art.Get("veil"), new Color(0.62f, 0.48f, 0.36f, 1f));
            floor.type = Image.Type.Sliced;
            UIFactory.SetAnchors((RectTransform)floor.transform, new Vector2(0, 0), new Vector2(1, 0),
                new Vector2(0.5f, 0), Vector2.zero, new Vector2(0, 170f));

            _lists = UIFactory.Rect("lists", _panel);
            UIFactory.Stretch(_lists, 30f, 30f, 700f, 40f);
        }

        private void RebuildLists()
        {
            for (int i = _lists.childCount - 1; i >= 0; i--)
                Destroy(_lists.GetChild(i).gameObject);

            // furniture grid (2 columns x 4 rows)
            var furn = RoomCatalog.All;
            for (int i = 0; i < furn.Length; i++)
            {
                var item = furn[i];
                bool owned = RoomCatalog.IsOwned(item.id);
                Button b = UIFactory.MakeButton(_lists, "furn" + item.id, Art.Get("plank"),
                    owned ? new Color(0.75f, 0.9f, 0.75f)
                          : (SaveSystem.Data.stars >= item.starPrice
                              ? new Color(0.97f, 0.93f, 0.8f)
                              : new Color(0.82f, 0.8f, 0.8f)),
                    () =>
                    {
                        if (RoomCatalog.TryBuy(item.id))
                        {
                            Sfx.Coin();
                            Haptics.Medium();
                        }
                        else Sfx.Error();
                        Refresh();
                    }, 460f, 150f);
                int col = i % 2, row = i / 2;
                UIFactory.SetAnchors((RectTransform)b.transform, new Vector2(0, 1),
                    new Vector2(0, 1), new Vector2(0, 1),
                    new Vector2(col * 480f, -row * 165f), new Vector2(460f, 150f));

                string text = Loc.T(item.key) + (owned
                    ? "  [" + Loc.T("state_owned") + "]"
                    : "  - " + item.starPrice + " " + Loc.T("unit_stars"));
                var label = UIFactory.Label(b.transform, "label", text, 36,
                    new Color(0.3f, 0.3f, 0.38f), TextAnchor.MiddleCenter, true);
                UIFactory.Stretch(label.rectTransform);
            }

            // themes row
            var themes = ThemeCatalog.All;
            for (int i = 0; i < themes.Length; i++)
            {
                var theme = themes[i];
                bool owned = ThemeCatalog.IsOwned(theme.id);
                bool active = ThemeCatalog.CurrentId == theme.id;
                Button b = UIFactory.MakeButton(_lists, "theme" + theme.id, Art.Get("plank"),
                    active ? new Color(0.55f, 0.8f, 0.6f)
                           : owned ? new Color(0.75f, 0.85f, 0.95f)
                           : new Color(0.95f, 0.9f, 0.8f),
                    () =>
                    {
                        if (!owned && ThemeCatalog.TryBuy(theme.id))
                        {
                            Sfx.Coin();
                            Haptics.Medium();
                        }
                        else if (!owned) Sfx.Error();
                        else Sfx.Click();
                        Refresh();
                    }, 990f, 140f);
                UIFactory.SetAnchors((RectTransform)b.transform, new Vector2(0, 1),
                    new Vector2(0, 1), new Vector2(0, 1),
                    new Vector2(0, -680f - i * 155f), new Vector2(990f, 140f));

                string text = Loc.T(theme.key) + (owned
                    ? (active ? "  [" + Loc.T("state_active") + "]" : "  [" + Loc.T("state_owned") + "]")
                    : "  - " + theme.coinPrice + " " + Loc.T("unit_coins"));
                var label = UIFactory.Label(b.transform, "label", text, 38,
                    new Color(0.3f, 0.3f, 0.38f), TextAnchor.MiddleCenter, true);
                UIFactory.Stretch(label.rectTransform);
            }
        }

        private void DrawRoom()
        {
            // repaint owned furniture into the preview
            for (int i = _preview.childCount - 1; i >= 0; i--)
            {
                Transform child = _preview.GetChild(i);
                if (child.name.StartsWith("item_")) Destroy(child.gameObject);
            }

            bool wallpaper = RoomCatalog.IsOwned(4);
            Transform wall = _preview.Find("wall");
            if (wall != null)
                wall.GetComponent<Image>().color = wallpaper
                    ? new Color(0.72f, 0.82f, 0.9f, 1f)
                    : new Color(0.88f, 0.86f, 0.8f, 1f);

            void Place(string name, Sprite sprite, Color color, Vector2 pos, Vector2 size)
            {
                var img = UIFactory.Img(_preview, "item_" + name, sprite, color);
                UIFactory.SetAnchors((RectTransform)img.transform, new Vector2(0.5f, 0),
                    new Vector2(0.5f, 0), new Vector2(0.5f, 0), pos, size);
            }

            if (RoomCatalog.IsOwned(0)) // rug
                Place("rug", Art.Get("slot_bg"), new Color(0.85f, 0.5f, 0.55f, 0.95f),
                    new Vector2(0, 40), new Vector2(420f, 90f));
            if (RoomCatalog.IsOwned(6)) // sofa
            {
                Place("sofa", Art.Get("plank"), new Color(0.45f, 0.55f, 0.8f),
                    new Vector2(-260, 130), new Vector2(330f, 140f));
            }
            if (RoomCatalog.IsOwned(1)) // plant
            {
                Place("plant_pot", Art.Get("slot_bg"), new Color(0.7f, 0.45f, 0.3f),
                    new Vector2(330, 120), new Vector2(90f, 80f));
                Place("plant_leaf", Art.Get("dot"), new Color(0.35f, 0.7f, 0.4f),
                    new Vector2(330, 230), new Vector2(130f, 130f));
            }
            if (RoomCatalog.IsOwned(3)) // lamp
            {
                Place("lamp_pole", Art.Get("plank"), new Color(0.5f, 0.5f, 0.55f),
                    new Vector2(-400, 240), new Vector2(30f, 300f));
                Place("lamp_head", Art.Get("dot"), new Color(1f, 0.95f, 0.7f),
                    new Vector2(-400, 400), new Vector2(110f, 110f));
            }
            if (RoomCatalog.IsOwned(2)) // clock
                Place("clock", Art.Get("icon_timer"), new Color(0.35f, 0.35f, 0.4f),
                    new Vector2(300, 400), new Vector2(110f, 110f));
            if (RoomCatalog.IsOwned(5)) // painting
                Place("painting", Art.Get("icon_flag"), new Color(0.9f, 0.8f, 0.6f),
                    new Vector2(-120, 390), new Vector2(150f, 120f));
            if (RoomCatalog.IsOwned(7)) // cat
            {
                Place("cat_body", Art.Get("dot"), new Color(0.95f, 0.7f, 0.35f),
                    new Vector2(140, 150), new Vector2(120f, 100f));
                Place("cat_head", Art.Get("dot"), new Color(0.95f, 0.7f, 0.35f),
                    new Vector2(140, 230), new Vector2(80f, 80f));
            }
        }

        public void Show()
        {
            _panel.gameObject.SetActive(true);
            Refresh();
        }

        public void Hide()
        {
            _panel.gameObject.SetActive(false);
        }

        public void Refresh()
        {
            if (_titleLabel != null) _titleLabel.text = Loc.T("room_title");
            _coins.text = SaveSystem.Data.coins.ToString();
            _stars.text = SaveSystem.Data.stars.ToString();
            DrawRoom();
            RebuildLists();
        }
    }
}
