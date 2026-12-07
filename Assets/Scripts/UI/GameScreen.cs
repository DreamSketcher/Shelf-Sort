using System;
using CozyShelf.Ads;
using CozyShelf.Boosters;
using CozyShelf.Core;
using CozyShelf.Juice;
using CozyShelf.Localization;
using CozyShelf.Save;
using UnityEngine;
using UnityEngine.UI;

namespace CozyShelf.UI
{
    /// <summary>
    /// Gameplay screen: top HUD, board, booster bar, bottom banner (with the
    /// 20px safe gap) and win/fail/pause/booster overlays (ТЗ §5, §6).
    /// </summary>
    public sealed class GameScreen : MonoBehaviour
    {
        private GameRoot _root;
        private GameController _controller;
        private BoardView _board;

        private RectTransform _panel;
        private RectTransform _boardRoot;
        private RectTransform _overlay;
        private RectTransform _banner;

        private Text _levelLabel;
        private Text _coinsLabel;
        private Text _timerLabel;
        private Text _hintLabel;
        private Text[] _boosterBadges = new Text[4];
        private Button[] _boosterButtons = new Button[4];

        // goal row (locks + remaining items) and transient combo chip
        private RectTransform _goalLockChip;
        private Text _lockLabel;
        private RectTransform _pill;
        private Image _pillFill;
        private Text _goalLabel;
        private RectTransform _comboChip;
        private Image _comboBg;
        private Text _comboLabel;
        private float _comboShownAt = -99f;
        private int _lastCleared;
        private int _lastTotal;

        private int _shownCoins = -1;
        private int _shownLevel = -1;
        private int _shownTimer = -999;
        private bool _hintHidden;

        public void Init(GameRoot root, RectTransform canvasRoot)
        {
            _root = root;
            _panel = UIFactory.Rect("GameScreen", canvasRoot);
            UIFactory.Stretch(_panel);
            _panel.gameObject.SetActive(false);

            BuildHud();
            BuildBoardArea();
            BuildBoosterBar();
            BuildBanner();
            BuildOverlayLayer();
        }

        // ------------------------------------------------------------------
        // Layout
        // ------------------------------------------------------------------
        private void BuildHud()
        {
            var hud = UIFactory.Rect("hud", _panel);
            UIFactory.SetAnchors(hud, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1),
                Vector2.zero, new Vector2(0, 150f));
            var bg = UIFactory.Img(hud, "bg", Art.Get("veil"), new Color(0.16f, 0.18f, 0.26f, 0.94f));
            UIFactory.Stretch((RectTransform)bg.transform);

            _levelLabel = UIFactory.Label(hud, "level", "Ур. 1", 54, Color.white, TextAnchor.MiddleLeft, true);
            UIFactory.SetAnchors(_levelLabel.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f),
                new Vector2(0, 0.5f), new Vector2(36f, 0f), new Vector2(300f, 70f));

            var timerRt = UIFactory.Rect("timer", hud);
            UIFactory.SetAnchors(timerRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(240f, 80f));
            var timerIcon = UIFactory.Img(timerRt, "icon", Art.Get("icon_timer"), Color.white);
            UIFactory.SetAnchors((RectTransform)timerIcon.transform, new Vector2(0, 0.5f),
                new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0), new Vector2(56f, 56f));
            _timerLabel = UIFactory.Label(timerRt, "text", "3:00", 50, Color.white, TextAnchor.MiddleLeft, true);
            UIFactory.SetAnchors(_timerLabel.rectTransform, new Vector2(0, 0.5f), new Vector2(1, 0.5f),
                new Vector2(0, 0.5f), new Vector2(70f, 0), new Vector2(-4f, 70f));
            timerRt.gameObject.SetActive(false);

            var coinsChip = UIFactory.Chip(hud, "coins", Art.Get("icon_coin"), "0", 46,
                new Color(0.28f, 0.3f, 0.4f, 0.95f), out _coinsLabel);
            UIFactory.SetAnchors(coinsChip, new Vector2(1, 0.5f), new Vector2(1, 0.5f),
                new Vector2(1, 0.5f), new Vector2(-210f, 0), new Vector2(230f, 86f));

            var pause = UIFactory.IconButton(hud, "pause", Art.Get("icon_pause"), OpenPause, 86f,
                new Color(0.28f, 0.3f, 0.4f, 0.95f));
            UIFactory.SetAnchors((RectTransform)pause.transform, new Vector2(1, 0.5f),
                new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-36f, 0), new Vector2(86f, 86f));

            // --- goal row under the HUD: lock chip + remaining-items pill ---
            var goalRow = UIFactory.Rect("goal", _panel);
            UIFactory.SetAnchors(goalRow, new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(0.5f, 1), new Vector2(0, -164f), new Vector2(960f, 46f));

            _goalLockChip = UIFactory.Rect("locks", goalRow);
            UIFactory.SetAnchors(_goalLockChip, new Vector2(0, 0.5f), new Vector2(0, 0.5f),
                new Vector2(0, 0.5f), Vector2.zero, new Vector2(170f, 46f));
            var lockBg = UIFactory.Img(_goalLockChip, "bg", Art.Get("veil"),
                new Color(0.16f, 0.18f, 0.26f, 0.94f));
            lockBg.type = Image.Type.Sliced;
            UIFactory.Stretch((RectTransform)lockBg.transform);
            var lockIcon = UIFactory.Img(_goalLockChip, "icon", Art.Get("lock"), Color.white);
            UIFactory.SetAnchors((RectTransform)lockIcon.transform, new Vector2(0, 0.5f),
                new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(12f, 0), new Vector2(30f, 30f));
            _lockLabel = UIFactory.Label(_goalLockChip, "text", "", 26, Color.white,
                TextAnchor.MiddleLeft, true);
            UIFactory.SetAnchors(_lockLabel.rectTransform, new Vector2(0, 0.5f),
                new Vector2(1, 0.5f), new Vector2(0, 0.5f), new Vector2(50f, 0), new Vector2(-6f, 40f));
            _goalLockChip.gameObject.SetActive(false);

            _pill = UIFactory.Rect("pill", goalRow);
            UIFactory.SetAnchors(_pill, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(90f, 0), new Vector2(760f, 44f));
            var pillBg = UIFactory.Img(_pill, "bg", Art.Get("veil"),
                new Color(0.16f, 0.18f, 0.26f, 0.94f));
            pillBg.type = Image.Type.Sliced;
            UIFactory.Stretch((RectTransform)pillBg.transform);
            _pillFill = UIFactory.Img(_pill, "fill", Art.Get("veil"),
                new Color(0.42f, 0.78f, 0.45f, 1f));
            _pillFill.type = Image.Type.Sliced;
            UIFactory.SetAnchors((RectTransform)_pillFill.transform, new Vector2(0, 0),
                new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(4f, 0), new Vector2(0f, -8f));
            _goalLabel = UIFactory.Label(_pill, "text", "", 28, Color.white,
                TextAnchor.MiddleCenter, true);
            UIFactory.Stretch(_goalLabel.rectTransform);

            // --- transient combo / fever chip (appears on x2+ matches) ---
            _comboChip = UIFactory.Rect("combo", _panel);
            UIFactory.SetAnchors(_comboChip, new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(0.5f, 1), new Vector2(0, -222f), new Vector2(470f, 62f));
            _comboBg = UIFactory.Img(_comboChip, "bg", Art.Get("veil"),
                new Color(1f, 0.92f, 0.55f, 0.96f));
            _comboBg.type = Image.Type.Sliced;
            UIFactory.Stretch((RectTransform)_comboBg.transform);
            _comboLabel = UIFactory.Label(_comboChip, "text", "", 44,
                new Color(0.55f, 0.25f, 0.15f), TextAnchor.MiddleCenter, true);
            UIFactory.Stretch(_comboLabel.rectTransform);
            _comboChip.gameObject.SetActive(false);
        }

        private void BuildBoardArea()
        {
            _boardRoot = UIFactory.Rect("board", _panel);
            // margins: HUD 150 on top; bottom keeps booster bar + banner + gaps
            _boardRoot.anchorMin = new Vector2(0, 0);
            _boardRoot.anchorMax = new Vector2(1, 1);
            _boardRoot.offsetMin = new Vector2(16f, 300f);
            _boardRoot.offsetMax = new Vector2(-16f, -218f); // clears HUD + goal row

            var boardGo = new GameObject("BoardView", typeof(RectTransform));
            _board = boardGo.AddComponent<BoardView>();
            ((RectTransform)boardGo.transform).SetParent(_boardRoot, false);
            UIFactory.Stretch((RectTransform)boardGo.transform);
            _board.Init(_boardRoot, OnSlotTap);

            var hintBg = UIFactory.Img(_panel, "hint_bg", Art.Get("plank"),
                new Color(0.15f, 0.16f, 0.24f, 0.88f));
            hintBg.type = Image.Type.Sliced;
            UIFactory.SetAnchors((RectTransform)hintBg.transform, new Vector2(0.5f, 0),
                new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 316f),
                new Vector2(920f, 66f));
            hintBg.gameObject.SetActive(false);

            _hintLabel = UIFactory.Label(_panel, "hint", "", 38,
                new Color(1f, 0.95f, 0.75f, 1f), TextAnchor.MiddleCenter, true);
            UIFactory.SetAnchors(_hintLabel.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                new Vector2(0.5f, 0), new Vector2(0, 316f), new Vector2(900f, 60f));
            _hintLabel.gameObject.SetActive(false);
        }

        private void BuildBoosterBar()
        {
            var bar = UIFactory.Rect("boosters", _panel);
            UIFactory.SetAnchors(bar, new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                new Vector2(0.5f, 0), new Vector2(0, 70f + GameConfig.BannerGapPx), new Vector2(1040f, 200f));

            for (int i = 0; i < 4; i++)
            {
                BoosterId id = (BoosterId)i;
                int index = i;
                Button btn = UIFactory.IconButton(bar, "booster_" + id,
                    Art.Get(BoosterService.IconKey(id)),
                    () => OnBoosterTap(index), 190f,
                    new Color(0.98f, 0.96f, 0.9f, 1f));
                UIFactory.SetAnchors((RectTransform)btn.transform, new Vector2(0, 0.5f),
                    new Vector2(0, 0.5f), new Vector2(0, 0.5f),
                    new Vector2(55f + i * 250f, 0), new Vector2(190f, 190f));
                _boosterButtons[i] = btn;

                var badge = UIFactory.Rect("badge", btn.transform);
                UIFactory.SetAnchors(badge, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1),
                    new Vector2(-8f, -8f), new Vector2(84f, 56f));
                var badgeBg = UIFactory.Img(badge, "bg", Art.Get("slot_bg"), new Color(0.2f, 0.22f, 0.3f, 0.95f));
                badgeBg.type = Image.Type.Sliced;
                UIFactory.Stretch((RectTransform)badgeBg.transform);
                _boosterBadges[i] = UIFactory.Label(badge, "text", "2", 36, Color.white, TextAnchor.MiddleCenter, true);
                UIFactory.Stretch(_boosterBadges[i].rectTransform);
            }
        }

        private void BuildBanner()
        {
            // Ad banner pinned to the very bottom (320x50), boosters sit 20px above (ТЗ §6.1)
            _banner = UIFactory.Rect("banner", _panel);
            UIFactory.SetAnchors(_banner, new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                new Vector2(0.5f, 0), new Vector2(0, 4f), new Vector2(320f, GameConfig.BannerHeightPx));
            var bg = UIFactory.Img(_banner, "bg", Art.Get("veil"), new Color(0.85f, 0.87f, 0.92f, 1f));
            bg.type = Image.Type.Sliced;
            UIFactory.Stretch((RectTransform)bg.transform);
            bg.raycastTarget = false;
            var label = UIFactory.Label(_banner, "text", "AD 320x50", 26,
                new Color(0.4f, 0.42f, 0.5f, 1f));
            UIFactory.Stretch(label.rectTransform);
            _banner.gameObject.SetActive(false);
        }

        private void BuildOverlayLayer()
        {
            _overlay = UIFactory.Rect("overlay", _panel);
            UIFactory.Stretch(_overlay);
        }

        // ------------------------------------------------------------------
        // Show / hide
        // ------------------------------------------------------------------
        public void Show(int level)
        {
            _panel.gameObject.SetActive(true);
            ClearOverlays();
            _hintHidden = false;

            _controller = _root.Controller;
            _controller.Won -= OnWin;
            _controller.Lost -= OnFail;
            _controller.TimerChanged -= OnTimer;
            _controller.ProgressChanged -= OnProgress;
            _controller.ComboChanged -= OnCombo;
            _controller.Won += OnWin;
            _controller.Lost += OnFail;
            _controller.TimerChanged += OnTimer;
            _controller.ProgressChanged += OnProgress;
            _controller.ComboChanged += OnCombo;

            if (_comboChip != null)
            {
                _comboShownAt = -99f;
                _comboChip.gameObject.SetActive(false);
            }

            _controller.StartLevel(level, _board);

            _shownCoins = -1;
            _shownLevel = -1;
            _shownTimer = -999;
            RefreshHud();

            bool tutorial = level <= 2;
            _hintLabel.gameObject.SetActive(tutorial);
            Transform hintBgT = _panel.Find("hint_bg");
            if (hintBgT != null) hintBgT.gameObject.SetActive(tutorial);
            if (tutorial) _hintLabel.text = Loc.T("hint_move");

            AdManager.ShowBanner(ok => { if (_banner != null) _banner.gameObject.SetActive(ok && AdManager.BannerEnabled); });
            if (!AdManager.BannerEnabled && _banner != null) _banner.gameObject.SetActive(false);
        }

        public void Hide()
        {
            _controller?.StopLevel();
            _panel.gameObject.SetActive(false);
        }

        private void OnSlotTap(int shelf, int slot)
        {
            _controller?.OnSlotTap(shelf, slot);
        }

        private void Update()
        {
            if (!_panel.gameObject.activeSelf || _controller == null) return;
            RefreshHud();
            // tutorial hint stays until the first match (or a few moves), not
            // until the first move — the player needs to see a triple happen
            if (_hintLabel.gameObject.activeSelf &&
                (_controller.Moves > 4 ||
                 (_controller.Model != null && _controller.Model.UnlockedMatches > 0)))
            {
                _hintHidden = true;
                _hintLabel.gameObject.SetActive(false);
                Transform hintBgT = _panel.Find("hint_bg");
                if (hintBgT != null) hintBgT.gameObject.SetActive(false);
            }

            if (_comboChip != null && _comboChip.gameObject.activeSelf &&
                Time.realtimeSinceStartup - _comboShownAt > GameConfig.ComboWindowSeconds)
                _comboChip.gameObject.SetActive(false);
        }

        /// <summary>Goal bar: remaining items + lock unlock progress.</summary>
        private void OnProgress(int cleared, int total)
        {
            if (_pill == null) return;
            _lastCleared = cleared;
            _lastTotal = total;
            LevelModel model = _controller != null ? _controller.Model : null;
            bool hasLocks = model != null && model.HasLocks && !model.AllUnlocked;

            if (_goalLockChip != null)
            {
                _goalLockChip.gameObject.SetActive(hasLocks);
                if (hasLocks)
                    _lockLabel.text = Loc.TF("goal_locks", model.UnlockedMatches, model.UnlockGoal);
            }

            float pillW = hasLocks ? 760f : 940f;
            _pill.anchoredPosition = new Vector2(hasLocks ? 90f : 0f, 0f);
            _pill.sizeDelta = new Vector2(pillW, 44f);

            float f = total > 0 ? Mathf.Clamp01(cleared / (float)total) : 1f;
            _pillFill.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                Mathf.Max(0f, (pillW - 8f) * f));
            _goalLabel.text = Loc.TF("goal_left", Mathf.Max(0, total - cleared));
        }

        /// <summary>Combo chip: series x2, fever x3 (chain >= 3 = doubled coins).</summary>
        private void OnCombo(int chain, int mult)
        {
            if (mult < 2 || _comboChip == null) return;
            _comboShownAt = Time.realtimeSinceStartup;
            bool fever = chain >= GameConfig.FeverChain;
            _comboChip.gameObject.SetActive(true);
            _comboLabel.text = Loc.TF(fever ? "combo_fever" : "combo_series", mult);
            _comboBg.color = fever
                ? new Color(1f, 0.62f, 0.3f, 0.96f)
                : new Color(1f, 0.92f, 0.55f, 0.96f);
            _comboLabel.color = fever ? Color.white : new Color(0.55f, 0.25f, 0.15f);
            Tween.Run(Tween.Punch(_comboChip, 1.08f, 0.25f));
        }

        private void RefreshHud()
        {
            if (_controller == null) return;
            if (_shownLevel != _controller.LevelNumber)
            {
                _shownLevel = _controller.LevelNumber;
                _levelLabel.text = Loc.TF("hud_level", _shownLevel);
            }
            int coins = SaveSystem.Data.coins;
            if (_shownCoins != coins)
            {
                _shownCoins = coins;
                _coinsLabel.text = coins.ToString();
            }
            for (int i = 0; i < 4; i++)
            {
                BoosterId id = (BoosterId)i;
                int free = BoosterService.FreeLeft(id);
                string badge = free > 0 ? "x" + free : BoosterService.CoinCost(id).ToString();
                if (_boosterBadges[i] != null && _boosterBadges[i].text != badge)
                    _boosterBadges[i].text = badge;
                if (_boosterBadges[i] != null)
                    _boosterBadges[i].color = free > 0
                        ? new Color(0.6f, 1f, 0.65f)
                        : new Color(1f, 0.85f, 0.4f);
            }
        }

        private void OnTimer(int seconds)
        {
            if (_timerLabel == null) return;
            Transform timerRoot = _timerLabel.transform.parent;
            if (seconds < 0)
            {
                timerRoot.gameObject.SetActive(false);
                return;
            }
            timerRoot.gameObject.SetActive(true);
            if (_shownTimer != seconds)
            {
                _shownTimer = seconds;
                int m = seconds / 60;
                int s = seconds % 60;
                _timerLabel.text = string.Format("{0}:{1:00}", m, s);
                _timerLabel.color = seconds <= 15 ? new Color(1f, 0.45f, 0.4f) : Color.white;
            }
        }

        // ------------------------------------------------------------------
        // Boosters
        // ------------------------------------------------------------------
        private void OnBoosterTap(int index)
        {
            BoosterId id = (BoosterId)index;
            BoosterTapResult result = _controller.OnBoosterTapped(id);
            switch (result)
            {
                case BoosterTapResult.Applied:
                    RefreshHud();
                    break;
                case BoosterTapResult.NeedChoice:
                    OpenBoosterPopup(id);
                    break;
                case BoosterTapResult.Unavailable:
                    // error sound already played inside the controller
                    break;
            }
        }

        private void OpenBoosterPopup(BoosterId id)
        {
            RectTransform panel = UIFactory.Modal(_overlay, "boosterPopup", 780f, 620f);
            var title = UIFactory.Label(panel, "title", Loc.T(BoosterService.NameKey(id)), 56,
                new Color(0.25f, 0.27f, 0.35f), TextAnchor.MiddleCenter, true);
            UIFactory.SetAnchors(title.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(0.5f, 1), new Vector2(0, -50f), new Vector2(700f, 70f));

            var sub = UIFactory.Label(panel, "sub", Loc.T("popup_booster_out"), 40,
                new Color(0.45f, 0.47f, 0.55f));
            UIFactory.SetAnchors(sub.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(0.5f, 1), new Vector2(0, -130f), new Vector2(700f, 60f));

            bool canAfford = SaveSystem.Data.coins >= BoosterService.CoinCost(id);

            Button videoBtn = UIFactory.MakeButton(panel, "video", Art.Get("plank"),
                new Color(0.35f, 0.75f, 0.45f), () =>
                {
                    ClosePanel(panel);
                    AdManager.ShowRewarded(AdPlacement.Booster, earned =>
                    {
                        if (earned && _controller.OnBoosterAdGranted(id)) RefreshHud();
                    });
                }, 640f, 130f);
            UIFactory.SetAnchors((RectTransform)videoBtn.transform, new Vector2(0.5f, 1),
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -240f), new Vector2(640f, 130f));
            var videoLabel = UIFactory.Label(videoBtn.transform, "label",
                Loc.T("btn_watch_video"), 46, Color.white, TextAnchor.MiddleCenter, true);
            UIFactory.Stretch(videoLabel.rectTransform);

            Button coinBtn = UIFactory.MakeButton(panel, "coins", Art.Get("plank"),
                canAfford ? new Color(0.95f, 0.75f, 0.3f) : new Color(0.7f, 0.7f, 0.72f), () =>
                {
                    if (!canAfford) return;
                    ClosePanel(panel);
                    BoosterTapResult r = _controller.OnBoosterTapped(id);
                    if (r == BoosterTapResult.Applied) RefreshHud();
                }, 640f, 130f);
            UIFactory.SetAnchors((RectTransform)coinBtn.transform, new Vector2(0.5f, 1),
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -390f), new Vector2(640f, 130f));
            var coinLabel = UIFactory.Label(coinBtn.transform, "label",
                string.Format("{0}  {1}", BoosterService.CoinCost(id), Loc.T("unit_coins")),
                44, Color.white, TextAnchor.MiddleCenter, true);
            UIFactory.Stretch(coinLabel.rectTransform);

            Button close = UIFactory.IconButton(panel, "close", Art.Get("icon_close"),
                () => ClosePanel(panel), 96f, new Color(0.9f, 0.5f, 0.45f));
            UIFactory.SetAnchors((RectTransform)close.transform, new Vector2(1, 1),
                new Vector2(1, 1), new Vector2(1, 1), new Vector2(20f, -20f), new Vector2(96f, 96f));
        }

        // ------------------------------------------------------------------
        // Win / fail / pause
        // ------------------------------------------------------------------
        private void OnWin(WinResult result)
        {
            RectTransform panel = UIFactory.Modal(_overlay, "win", 900f, 1000f);

            var title = UIFactory.Label(panel, "title", Loc.T("win_title"), 72,
                new Color(0.25f, 0.6f, 0.35f), TextAnchor.MiddleCenter, true);
            UIFactory.SetAnchors(title.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(0.5f, 1), new Vector2(0, -70f), new Vector2(820f, 90f));

            // stars
            var starsRow = UIFactory.Rect("stars", panel);
            UIFactory.SetAnchors(starsRow, new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(0.5f, 1), new Vector2(0, -200f), new Vector2(560f, 150f));
            for (int i = 0; i < 3; i++)
            {
                bool filled = i < result.Stars;
                var star = UIFactory.Img(starsRow, "star" + i, Art.Get("icon_star"),
                    filled ? Color.white : new Color(0.55f, 0.55f, 0.6f, 0.8f));
                UIFactory.SetAnchors((RectTransform)star.transform, new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2((i - 1) * 170f, 0), new Vector2(150f, 150f));
                if (filled) Tween.Run(Tween.Punch((RectTransform)star.transform, 1.2f, 0.4f));
            }

            var stats = UIFactory.Label(panel, "stats",
                Loc.TF("win_stats", result.Moves, result.MaxCombo, result.Seconds), 40,
                new Color(0.4f, 0.42f, 0.5f));
            UIFactory.SetAnchors(stats.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(0.5f, 1), new Vector2(0, -330f), new Vector2(820f, 60f));

            bool claimed = false;
            var claimRow = UIFactory.Rect("claim", panel);
            UIFactory.SetAnchors(claimRow, new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(0.5f, 1), new Vector2(0, -520f), new Vector2(840f, 320f));

            void Claim(int coins, bool video)
            {
                if (claimed) return;
                claimed = true;
                SaveSystem.AddCoins(coins);
                Sfx.Coin();
                RefreshHud();
                ShowNextButton(panel, result.Level);
                claimRow.gameObject.SetActive(false);
            }

            int baseCoins = GameConfig.WinCoinsBase;
            int videoCoins = GameConfig.WinCoinsVideoMultiplier * GameConfig.WinCoinsBase;

            Button claimBtn = UIFactory.MakeButton(claimRow, "claim_base", Art.Get("plank"),
                new Color(0.62f, 0.64f, 0.7f), () => Claim(baseCoins, false), 780f, 130f);
            UIFactory.SetAnchors((RectTransform)claimBtn.transform, new Vector2(0.5f, 1),
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, 0), new Vector2(780f, 130f));
            var claimLabel = UIFactory.Label(claimBtn.transform, "label",
                string.Format("{0} {1}", baseCoins, Loc.T("unit_coins")), 46, Color.white,
                TextAnchor.MiddleCenter, true);
            UIFactory.Stretch(claimLabel.rectTransform);

            Button videoBtn = UIFactory.MakeButton(claimRow, "claim_video", Art.Get("plank"),
                new Color(0.3f, 0.72f, 0.42f), () =>
                {
                    AdManager.ShowRewarded(AdPlacement.DoubleReward, earned =>
                    {
                        Claim(earned ? videoCoins : baseCoins, true);
                    });
                }, 780f, 170f);
            UIFactory.SetAnchors((RectTransform)videoBtn.transform, new Vector2(0.5f, 1),
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -160f), new Vector2(780f, 170f));
            var videoLabel = UIFactory.Label(videoBtn.transform, "label",
                string.Format("{0} {1}  [ {2} ]", videoCoins, Loc.T("unit_coins"), Loc.T("word_video")),
                46, Color.white, TextAnchor.MiddleCenter, true);
            UIFactory.Stretch(videoLabel.rectTransform);
            var videoIcon = UIFactory.Img(videoBtn.transform, "vicon", Art.Get("icon_video"), Color.white);
            UIFactory.SetAnchors((RectTransform)videoIcon.transform, new Vector2(0, 0.5f),
                new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(18f, 0), new Vector2(70f, 70f));
        }

        private void ShowNextButton(RectTransform panel, int level)
        {
            Button next = UIFactory.MakeButton(panel, "next", Art.Get("plank"),
                new Color(0.3f, 0.62f, 0.92f), () =>
                {
                    int finished = level;
                    SaveSystem.Data.level = Mathf.Max(SaveSystem.Data.level, finished + 1);
                    SaveSystem.Save();
                    AdManager.ShowInterstitialIfAllowed(finished, _ =>
                    {
                        _root.ShowGame(finished + 1);
                    });
                }, 700f, 150f);
            UIFactory.SetAnchors((RectTransform)next.transform, new Vector2(0.5f, 1),
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -860f), new Vector2(700f, 130f));
            var label = UIFactory.Label(next.transform, "label", Loc.T("btn_next"), 52,
                Color.white, TextAnchor.MiddleCenter, true);
            UIFactory.Stretch(label.rectTransform);
            Tween.Run(Tween.Punch((RectTransform)next.transform, 1.06f, 0.5f));
        }

        private void OnFail(FailReason reason)
        {
            RectTransform panel = UIFactory.Modal(_overlay, "fail", 860f, 900f);

            var title = UIFactory.Label(panel, "title",
                reason == FailReason.Timeout ? Loc.T("fail_timeout") : Loc.T("fail_deadlock"),
                66, new Color(0.85f, 0.35f, 0.3f), TextAnchor.MiddleCenter, true);
            UIFactory.SetAnchors(title.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(0.5f, 1), new Vector2(0, -80f), new Vector2(780f, 90f));

            var sub = UIFactory.Label(panel, "sub", Loc.T("fail_sub"), 40,
                new Color(0.45f, 0.47f, 0.55f));
            UIFactory.SetAnchors(sub.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(0.5f, 1), new Vector2(0, -180f), new Vector2(780f, 60f));

            // second chance (rewarded, ТЗ §6.1) — once per attempt
            Button chance = UIFactory.MakeButton(panel, "chance", Art.Get("plank"),
                _controller.SecondChanceUsed ? new Color(0.7f, 0.7f, 0.72f) : new Color(0.3f, 0.72f, 0.42f), () =>
                {
                    if (_controller.SecondChanceUsed) return;
                    AdManager.ShowRewarded(AdPlacement.SecondChance, earned =>
                    {
                        if (earned && _controller.ApplySecondChance())
                        {
                            ClosePanel(panel);
                            RefreshHud();
                        }
                    });
                }, 740f, 170f);
            UIFactory.SetAnchors((RectTransform)chance.transform, new Vector2(0.5f, 1),
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -320f), new Vector2(740f, 170f));
            var chanceLabel = UIFactory.Label(chance.transform, "label", Loc.T("btn_second_chance"),
                44, Color.white, TextAnchor.MiddleCenter, true);
            UIFactory.Stretch(chanceLabel.rectTransform);
            var videoIcon = UIFactory.Img(chance.transform, "vicon", Art.Get("icon_video"), Color.white);
            UIFactory.SetAnchors((RectTransform)videoIcon.transform, new Vector2(0, 0.5f),
                new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(16f, 0), new Vector2(64f, 64f));

            Button retry = UIFactory.MakeButton(panel, "retry", Art.Get("plank"),
                new Color(0.95f, 0.75f, 0.3f), () => _root.ShowGame(_controller.LevelNumber),
                740f, 140f);
            UIFactory.SetAnchors((RectTransform)retry.transform, new Vector2(0.5f, 1),
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -530f), new Vector2(740f, 140f));
            var retryLabel = UIFactory.Label(retry.transform, "label", Loc.T("btn_retry"),
                48, Color.white, TextAnchor.MiddleCenter, true);
            UIFactory.Stretch(retryLabel.rectTransform);

            Button menu = UIFactory.MakeButton(panel, "menu", Art.Get("plank"),
                new Color(0.55f, 0.57f, 0.65f), () => _root.ShowMenu(), 740f, 140f);
            UIFactory.SetAnchors((RectTransform)menu.transform, new Vector2(0.5f, 1),
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -700f), new Vector2(740f, 140f));
            var menuLabel = UIFactory.Label(menu.transform, "label", Loc.T("btn_menu"),
                48, Color.white, TextAnchor.MiddleCenter, true);
            UIFactory.Stretch(menuLabel.rectTransform);
        }

        private void OpenPause()
        {
            if (_controller != null) _controller.Paused = true;
            Sfx.Click();

            RectTransform panel = UIFactory.Modal(_overlay, "pause", 820f, 1000f);
            var title = UIFactory.Label(panel, "title", Loc.T("pause_title"), 64,
                new Color(0.25f, 0.27f, 0.35f), TextAnchor.MiddleCenter, true);
            UIFactory.SetAnchors(title.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(0.5f, 1), new Vector2(0, -70f), new Vector2(740f, 80f));

            void Row(int i, string key, Action action, bool toggle, Func<bool> state)
            {
                Button b = UIFactory.MakeButton(panel, "row" + i, Art.Get("plank"),
                    new Color(0.92f, 0.9f, 0.85f), action, 700f, 120f);
                UIFactory.SetAnchors((RectTransform)b.transform, new Vector2(0.5f, 1),
                    new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                    new Vector2(0, -170f - i * 135f), new Vector2(700f, 120f));
                string text = Loc.T(key);
                if (toggle) text += "  " + (state() ? Loc.T("state_on") : Loc.T("state_off"));
                var label = UIFactory.Label(b.transform, "label", text, 44,
                    new Color(0.25f, 0.27f, 0.35f), TextAnchor.MiddleCenter, true);
                UIFactory.Stretch(label.rectTransform);
            }

            Row(0, "btn_resume", ClosePauseAndResume, false, () => false);
            Row(1, "btn_restart", () => { CloseAllOverlays(); _root.ShowGame(_controller.LevelNumber); }, false, () => false);
            Row(2, "btn_sound", () =>
            {
                SaveSystem.Data.sound = !SaveSystem.Data.sound;
                SaveSystem.Save();
                Sfx.SetMuted(!SaveSystem.Data.sound);
                RefreshPausePanel(panel);
            }, true, () => SaveSystem.Data.sound);
            Row(3, "btn_vibration", () =>
            {
                SaveSystem.Data.vibration = !SaveSystem.Data.vibration;
                SaveSystem.Save();
                Haptics.SetEnabled(SaveSystem.Data.vibration);
                RefreshPausePanel(panel);
            }, true, () => SaveSystem.Data.vibration);
            Row(4, "btn_language", () =>
            {
                Loc.SetLanguage(Loc.Lang == "ru" ? "en" : "ru");
                _root.ReapplyLanguage();
                RefreshPausePanel(panel);
            }, false, () => false);
            Row(5, "btn_menu", () => { CloseAllOverlays(); _root.ShowMenu(); }, false, () => false);
        }

        private void RefreshPausePanel(RectTransform panel)
        {
            // simplest: close and reopen with fresh strings
            ClosePanel(panel);
            OpenPause();
        }

        private void ClosePauseAndResume()
        {
            CloseAllOverlays();
            if (_controller != null) _controller.Paused = false;
        }

        private void CloseAllOverlays()
        {
            for (int i = _overlay.childCount - 1; i >= 0; i--)
                Destroy(_overlay.GetChild(i).gameObject);
            if (_controller != null) _controller.Paused = false;
        }

        private void ClearOverlays()
        {
            if (_overlay == null) return;
            for (int i = _overlay.childCount - 1; i >= 0; i--)
                Destroy(_overlay.GetChild(i).gameObject);
        }

        private static void ClosePanel(RectTransform panel)
        {
            if (panel == null) return;
            Transform dim = panel.parent != null ? panel.parent.Find(panel.name + "_dim") : null;
            if (dim != null) Destroy(dim.gameObject);
            Destroy(panel.gameObject);
        }

        /// <summary>Forces HUD strings to re-localize after a language switch.</summary>
        public void OnLanguageChanged()
        {
            _shownLevel = -1;
            _shownCoins = -1;
            _shownTimer = -999;
            if (_controller != null && _controller.Model != null)
                OnProgress(_lastCleared, _lastTotal);
            if (_comboChip != null) _comboChip.gameObject.SetActive(false);
        }
    }
}
