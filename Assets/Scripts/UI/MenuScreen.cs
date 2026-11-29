using CozyShelf.Juice;
using CozyShelf.Localization;
using CozyShelf.Meta;
using CozyShelf.Monetization;
using CozyShelf.Save;
using UnityEngine;
using UnityEngine.UI;

namespace CozyShelf.UI
{
    /// <summary>Main menu: play, shop, free chest, settings (ТЗ §4).</summary>
    public sealed class MenuScreen : MonoBehaviour
    {
        private GameRoot _root;
        private RectTransform _panel;
        private Text _coins;
        private Text _stars;
        private Text _playLabel;
        private Text _title;
        private Text _subtitle;
        private Text _shopLabel;
        private Text _chestLabel;
        private Text _langLabel;
        private Text _soundLabel;
        private Text _vibLabel;
        private Text _noAdsLabel;

        public void Init(GameRoot root, RectTransform canvasRoot)
        {
            _root = root;
            _panel = UIFactory.Rect("MenuScreen", canvasRoot);
            UIFactory.Stretch(_panel);
            _panel.gameObject.SetActive(false);
            Build();
        }

        private void Build()
        {
            var bg = UIFactory.Img(_panel, "bg", Art.Get("veil"), new Color(0.96f, 0.9f, 0.82f, 1f));
            UIFactory.Stretch((RectTransform)bg.transform);

            _title = UIFactory.Label(_panel, "title", Loc.T("app_title"), 96,
                new Color(0.45f, 0.3f, 0.2f), TextAnchor.MiddleCenter, true);
            var title = _title;
            UIFactory.SetAnchors(title.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(0.5f, 1), new Vector2(0, -170f), new Vector2(1000f, 130f));

            _subtitle = UIFactory.Label(_panel, "sub", Loc.T("app_subtitle"), 44,
                new Color(0.6f, 0.45f, 0.35f));
            var subtitle = _subtitle;
            UIFactory.SetAnchors(subtitle.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(0.5f, 1), new Vector2(0, -290f), new Vector2(1000f, 70f));

            var chips = UIFactory.Rect("chips", _panel);
            UIFactory.SetAnchors(chips, new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(0.5f, 1), new Vector2(0, -390f), new Vector2(700f, 90f));
            var coinChip = UIFactory.Chip(chips, "coins", Art.Get("icon_coin"), "0", 46,
                new Color(0.3f, 0.32f, 0.42f, 0.95f), out _coins);
            UIFactory.SetAnchors(coinChip, new Vector2(0, 0.5f), new Vector2(0, 0.5f),
                new Vector2(0, 0.5f), Vector2.zero, new Vector2(260f, 86f));
            var starChip = UIFactory.Chip(chips, "stars", Art.Get("icon_star"), "0", 46,
                new Color(0.3f, 0.32f, 0.42f, 0.95f), out _stars);
            UIFactory.SetAnchors(starChip, new Vector2(1, 0.5f), new Vector2(1, 0.5f),
                new Vector2(1, 0.5f), Vector2.zero, new Vector2(260f, 86f));

            Button play = UIFactory.MakeButton(_panel, "play", Art.Get("plank"),
                new Color(0.3f, 0.72f, 0.42f), () => _root.ShowGame(SaveSystem.Data.level), 760f, 220f);
            UIFactory.SetAnchors((RectTransform)play.transform, new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 130f), new Vector2(760f, 220f));
            _playLabel = UIFactory.Label(play.transform, "label", "", 60, Color.white,
                TextAnchor.MiddleCenter, true);
            UIFactory.Stretch(_playLabel.rectTransform);
            Tween.Run(Tween.Punch((RectTransform)play.transform, 1.04f, 1.2f));

            Button shop = UIFactory.MakeButton(_panel, "shop", Art.Get("plank"),
                new Color(0.95f, 0.75f, 0.3f), () => _root.ShowRoom(), 360f, 170f);
            UIFactory.SetAnchors((RectTransform)shop.transform, new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-200f, -140f),
                new Vector2(360f, 170f));
            var shopIcon = UIFactory.Img(shop.transform, "icon", Art.Get("icon_shop"), Color.white);
            UIFactory.SetAnchors((RectTransform)shopIcon.transform, new Vector2(0.5f, 1),
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -16f), new Vector2(74f, 74f));
            _shopLabel = UIFactory.Label(shop.transform, "label", Loc.T("btn_shop"), 40,
                new Color(0.35f, 0.28f, 0.15f), TextAnchor.MiddleCenter, true);
            var shopLabel = _shopLabel;
            UIFactory.SetAnchors(shopLabel.rectTransform, new Vector2(0.5f, 0),
                new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 16f),
                new Vector2(340f, 60f));

            Button chest = UIFactory.MakeButton(_panel, "chest", Art.Get("plank"),
                new Color(0.85f, 0.6f, 0.4f), () =>
                {
                    int got = RewardChest.Claim();
                    if (got > 0) Sfx.Coin();
                    Refresh();
                }, 360f, 170f);
            UIFactory.SetAnchors((RectTransform)chest.transform, new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(200f, -140f),
                new Vector2(360f, 170f));
            var chestIcon = UIFactory.Img(chest.transform, "icon", Art.Get("icon_chest"), Color.white);
            UIFactory.SetAnchors((RectTransform)chestIcon.transform, new Vector2(0.5f, 1),
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -16f), new Vector2(74f, 74f));
            _chestLabel = UIFactory.Label(chest.transform, "label", "", 38,
                new Color(0.3f, 0.2f, 0.1f), TextAnchor.MiddleCenter, true);
            UIFactory.SetAnchors(_chestLabel.rectTransform, new Vector2(0.5f, 0),
                new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 14f),
                new Vector2(340f, 60f));

            // settings row
            var settings = UIFactory.Rect("settings", _panel);
            UIFactory.SetAnchors(settings, new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                new Vector2(0.5f, 0), new Vector2(0, 150f), new Vector2(1000f, 130f));

            Button sound = UIFactory.MakeButton(settings, "sound", Art.Get("slot_bg"),
                new Color(1f, 1f, 1f, 0.9f), () =>
                {
                    SaveSystem.Data.sound = !SaveSystem.Data.sound;
                    SaveSystem.Save();
                    Sfx.SetMuted(!SaveSystem.Data.sound);
                    Refresh();
                }, 130f, 130f);
            UIFactory.SetAnchors((RectTransform)sound.transform, new Vector2(0, 0.5f),
                new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(130f, 130f));
            _soundLabel = UIFactory.Label(sound.transform, "label", "", 30,
                new Color(0.3f, 0.32f, 0.4f), TextAnchor.MiddleCenter, true);
            UIFactory.SetAnchors(_soundLabel.rectTransform, new Vector2(0.5f, 0),
                new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 6f),
                new Vector2(120f, 40f));
            var soundIcon = UIFactory.Img(sound.transform, "icon", Art.Get("icon_sound_on"), new Color(0.3f, 0.32f, 0.4f));
            UIFactory.SetAnchors((RectTransform)soundIcon.transform, new Vector2(0.5f, 1),
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -14f), new Vector2(64f, 64f));

            Button vib = UIFactory.MakeButton(settings, "vib", Art.Get("slot_bg"),
                new Color(1f, 1f, 1f, 0.9f), () =>
                {
                    SaveSystem.Data.vibration = !SaveSystem.Data.vibration;
                    SaveSystem.Save();
                    Haptics.SetEnabled(SaveSystem.Data.vibration);
                    Haptics.Light();
                    Refresh();
                }, 130f, 130f);
            UIFactory.SetAnchors((RectTransform)vib.transform, new Vector2(0, 0.5f),
                new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(160f, 0), new Vector2(130f, 130f));
            _vibLabel = UIFactory.Label(vib.transform, "label", "", 30,
                new Color(0.3f, 0.32f, 0.4f), TextAnchor.MiddleCenter, true);
            UIFactory.SetAnchors(_vibLabel.rectTransform, new Vector2(0.5f, 0),
                new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 6f),
                new Vector2(120f, 40f));
            var vibIcon = UIFactory.Img(vib.transform, "icon", Art.Get("icon_vib"), new Color(0.3f, 0.32f, 0.4f));
            UIFactory.SetAnchors((RectTransform)vibIcon.transform, new Vector2(0.5f, 1),
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -14f), new Vector2(64f, 64f));

            Button lang = UIFactory.MakeButton(settings, "lang", Art.Get("slot_bg"),
                new Color(1f, 1f, 1f, 0.9f), () =>
                {
                    Loc.SetLanguage(Loc.Lang == "ru" ? "en" : "ru");
                    _root.ReapplyLanguage();
                    Refresh();
                }, 130f, 130f);
            UIFactory.SetAnchors((RectTransform)lang.transform, new Vector2(0, 0.5f),
                new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(320f, 0), new Vector2(130f, 130f));
            _langLabel = UIFactory.Label(lang.transform, "label", Loc.Lang.ToUpperInvariant(), 44,
                new Color(0.3f, 0.32f, 0.4f), TextAnchor.MiddleCenter, true);
            UIFactory.Stretch(_langLabel.rectTransform);

            // No-Ads offer (ТЗ §6.2)
            Button noAds = UIFactory.MakeButton(_panel, "noads", Art.Get("plank"),
                new Color(0.55f, 0.5f, 0.75f), () =>
            {
                if (IapController.NoAdsOwned) return;
                IapController.BuyNoAds(ok =>
                {
                    if (ok) Sfx.Coin();
                    Refresh();
                });
            }, 520f, 110f);
            UIFactory.SetAnchors((RectTransform)noAds.transform, new Vector2(0.5f, 0),
                new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 40f), new Vector2(520f, 110f));
            _noAdsLabel = UIFactory.Label(noAds.transform, "label", "", 38, Color.white,
                TextAnchor.MiddleCenter, true);
            UIFactory.Stretch(_noAdsLabel.rectTransform);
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
            if (_title != null) _title.text = Loc.T("app_title");
            if (_subtitle != null) _subtitle.text = Loc.T("app_subtitle");
            if (_shopLabel != null) _shopLabel.text = Loc.T("btn_shop");
            _coins.text = SaveSystem.Data.coins.ToString();
            _stars.text = SaveSystem.Data.stars.ToString();
            _playLabel.text = Loc.TF("btn_play", SaveSystem.Data.level);
            _chestLabel.text = RewardChest.IsReady
                ? Loc.T("chest_ready")
                : RewardChest.TimeLabel;
            _langLabel.text = Loc.Lang.ToUpperInvariant();
            _soundLabel.text = SaveSystem.Data.sound ? Loc.T("state_on") : Loc.T("state_off");
            _vibLabel.text = SaveSystem.Data.vibration ? Loc.T("state_on") : Loc.T("state_off");
            _noAdsLabel.text = IapController.NoAdsOwned ? Loc.T("no_ads_owned") : Loc.T("btn_no_ads");
        }

        private void Update()
        {
            if (!_panel.gameObject.activeSelf) return;
            string chest = RewardChest.IsReady ? Loc.T("chest_ready") : RewardChest.TimeLabel;
            if (_chestLabel.text != chest) _chestLabel.text = chest;
        }
    }
}
