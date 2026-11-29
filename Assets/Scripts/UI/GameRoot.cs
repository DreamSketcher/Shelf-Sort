using CozyShelf.Ads;
using CozyShelf.Core;
using CozyShelf.Juice;
using CozyShelf.Localization;
using CozyShelf.Save;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CozyShelf.UI
{
    /// <summary>
    /// Application root: boots from any scene via RuntimeInitializeOnLoadMethod,
    /// builds the canvas, owns the screen router and shared services.
    /// </summary>
    public sealed class GameRoot : MonoBehaviour
    {
        public static GameRoot I { get; private set; }

        public GameController Controller { get; private set; }

        private Canvas _canvas;
        private RectTransform _canvasRoot;
        private MenuScreen _menu;
        private GameScreen _game;
        private RoomScreen _room;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBoot()
        {
            EnsureEventSystem();   // runs on every scene load — uGUI needs it
            if (I != null) return;
            var go = new GameObject("GameRoot");
            go.AddComponent<GameRoot>();
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            DontDestroyOnLoad(es);
        }

        private void Awake()
        {
            if (I != null && I != this)
            {
                Destroy(gameObject);
                return;
            }
            I = this;
            DontDestroyOnLoad(gameObject);
            EnsureEventSystem();

            SaveSystem.Load();
            Sfx.Init(transform);
            Tween.Init(this);
            Haptics.SetEnabled(SaveSystem.Data.vibration);
            Sfx.SetMuted(!SaveSystem.Data.sound);

            AdManager.Init(AdServices.Create(this));

            _canvas = UIFactory.CreateCanvas("Canvas", 0);
            _canvasRoot = (RectTransform)_canvas.transform;

            _menu = new GameObject("MenuScreen", typeof(RectTransform)).AddComponent<MenuScreen>();
            ((RectTransform)_menu.transform).SetParent(_canvasRoot, false);
            _game = new GameObject("GameScreen", typeof(RectTransform)).AddComponent<GameScreen>();
            ((RectTransform)_game.transform).SetParent(_canvasRoot, false);
            _room = new GameObject("RoomScreen", typeof(RectTransform)).AddComponent<RoomScreen>();
            ((RectTransform)_room.transform).SetParent(_canvasRoot, false);

            _menu.Init(this, _canvasRoot);
            _game.Init(this, _canvasRoot);
            _room.Init(this, _canvasRoot);

            // effects overlay lives above every screen
            var fx = UIFactory.Rect("FX", _canvasRoot);
            UIFactory.Stretch(fx);
            fx.SetAsLastSibling();
            Effects.Init(fx);

            Controller = new GameController(this);

            ShowMenu();
        }

        public void ShowMenu()
        {
            _game.Hide();
            _room.Hide();
            _menu.Show();
            AdManager.HideBanner();
        }

        public void ShowGame(int level)
        {
            _menu.Hide();
            _room.Hide();
            _game.Show(level);
        }

        public void ShowRoom()
        {
            _menu.Hide();
            _game.Hide();
            _room.Show();
            AdManager.HideBanner();
        }

        public void ReapplyLanguage()
        {
            _game.OnLanguageChanged();
            _menu.Refresh();
            if (_room.gameObject.activeSelf) _room.Refresh();
        }
    }
}
