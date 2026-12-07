using System;
using System.Collections;
using System.Collections.Generic;
using CozyShelf.Boosters;
using CozyShelf.Core;
using CozyShelf.Generation;
using CozyShelf.Juice;
using CozyShelf.UI;
using UnityEngine;

namespace CozyShelf.Core
{
    public struct WinResult
    {
        public int Level;
        public int Stars;
        public int Moves;
        public int MaxCombo;
        public int Seconds;
    }

    public enum BoosterTapResult
    {
        Applied,
        NeedChoice,   // no free uses and not enough coins -> ad/coins popup
        Unavailable   // nothing to do (e.g. undo history empty)
    }

    /// <summary>
    /// Orchestrates one playable level: tap input, moves, matches, slides,
    /// locks, secrets, combo, timer, win/fail, boosters and second chance.
    /// </summary>
    public sealed class GameController
    {
        private readonly MonoBehaviour _host;
        private BoardView _view;

        public LevelModel Model { get; private set; }
        public int LevelNumber { get; private set; }
        public int Moves { get; private set; }
        public int MaxCombo { get; private set; }
        public int ComboMultiplier { get; private set; } = 1;
        public bool Paused { get; set; }
        public bool Finished { get; private set; }
        public bool SecondChanceUsed { get; private set; }
        public bool Busy { get; private set; }
        public bool HasTimer => SpecTimer > 0;
        public float TimeLeft { get; private set; } = -1f;

        private int _selectedShelf = -1;
        private int _selectedSlot = -1;
        private readonly Stack<LevelModel> _history = new Stack<LevelModel>();
        private float _lastMatchAt = -99f;
        private int _chain;
        private float _levelStartedAt;
        private Coroutine _settleCo;
        private Coroutine _timerCo;

        // events consumed by the game screen
        public event Action<WinResult> Won;
        public event Action<FailReason> Lost;
        public event Action<int, int> ComboChanged;        // chain, multiplier
        public event Action<int, int> LockProgress;        // matches, goal
        public event Action<int, int> ProgressChanged;     // items cleared, total items
        public event Action<int> ShelfUnlocked;            // shelf index
        public event Action<int> TimerChanged;             // seconds left, -1 = off
        public event Action<bool> BusyChanged;
        public event Action SelectionCleared;

        /// <summary>Chain ≥ 3 within the combo window — double coins, hot visuals.</summary>
        public bool FeverActive =>
            _chain >= GameConfig.FeverChain &&
            Time.realtimeSinceStartup - _lastMatchAt <= GameConfig.ComboWindowSeconds;

        public GameController(MonoBehaviour host)
        {
            _host = host;
        }

        public int SpecTimer { get; private set; }

        // ------------------------------------------------------------------
        // Level lifecycle
        // ------------------------------------------------------------------
        public void StartLevel(int level, BoardView view)
        {
            LevelNumber = level;
            _view = view;
            ResolvedLevel resolved = LevelDatabase.Get(level);
            Model = LevelDatabase.BuildModel(resolved);
            SpecTimer = resolved.Spec.timerSec;
            Moves = 0;
            MaxCombo = 0;
            SecondChanceUsed = false;
            ComboMultiplier = 1;
            _chain = 0;
            Finished = false;
            _selectedShelf = _selectedSlot = -1;
            _history.Clear();
            _levelStartedAt = Time.realtimeSinceStartup;
            TimeLeft = SpecTimer > 0 ? SpecTimer : -1f;

            _view.Build(Model);
            CaptureStartItems();
            ReportProgress();
            SetBusy(false);

            Analytics.Analytics.Event("level_start",
                "level", level.ToString(),
                "timer", SpecTimer.ToString());

            if (SpecTimer > 0) StartTimer();
            else TimerChanged?.Invoke(-1);

            LockProgress?.Invoke(Model.UnlockedMatches, Model.UnlockGoal);
        }

        public void StopLevel()
        {
            if (_settleCo != null) { _host.StopCoroutine(_settleCo); _settleCo = null; }
            if (_timerCo != null) { _host.StopCoroutine(_timerCo); _timerCo = null; }
            SetBusy(false);
        }

        // ------------------------------------------------------------------
        // Input
        // ------------------------------------------------------------------
        public void OnSlotTap(int shelf, int slot)
        {
            if (Finished || Paused || Busy || Model == null) return;
            if (!Model.CanUseShelf(shelf)) return;

            Cell cell = Model.Shelves[shelf].Layers[0][slot];

            if (cell.Filled)
            {
                // tapping a secret box reveals it first (ТЗ §2.3)
                if (cell.Secret)
                {
                    Model.RevealSecret(shelf, slot);
                    _view.RevealSecret(shelf, slot);
                    Sfx.Click();
                }

                if (_selectedShelf == shelf && _selectedSlot == slot)
                {
                    ClearSelection();
                    return;
                }
                SetSelected(shelf, slot);
                Sfx.Pop();
                Haptics.Light();
                _view.PunchSlot(shelf, slot);
                return;
            }

            // empty slot: move the selected item here
            if (_selectedShelf < 0)
            {
                // tapping an empty slot with nothing selected: brief nudge
                _view.PunchSlot(shelf, slot);
                return;
            }

            int fromS = _selectedShelf, fromC = _selectedSlot;
            LevelModel snapshot = Model.Clone();
            if (!Model.MoveFront(fromS, fromC, shelf, slot))
            {
                Sfx.Error();
                _view.PunchSlot(shelf, slot);
                return;
            }

            PushHistory(snapshot);
            Moves++;
            ClearSelection();

            Sfx.Thud();
            Haptics.Light();
            _view.AnimateMove(fromS, fromC, shelf, slot, null);
            SetBusy(true);
            _settleCo = _host.StartCoroutine(SettleRoutine());
        }

        private void SetSelected(int shelf, int slot)
        {
            // switching selection must drop the previous glow, otherwise the
            // old highlight stays on the board forever (yellow ring bug)
            if (_selectedShelf >= 0 && (_selectedShelf != shelf || _selectedSlot != slot))
                _view.SetSelected(_selectedShelf, _selectedSlot, false);
            _selectedShelf = shelf;
            _selectedSlot = slot;
            _view.SetSelected(shelf, slot, true);
        }

        private void ClearSelection()
        {
            if (_selectedShelf >= 0) _view.SetSelected(_selectedShelf, _selectedSlot, false);
            _selectedShelf = _selectedSlot = -1;
            SelectionCleared?.Invoke();
        }

        private void PushHistory(LevelModel snapshot)
        {
            _history.Push(snapshot);
            // keep the stack bounded — undo is "last move" per ТЗ, cap for safety
            if (_history.Count > 20)
            {
                var arr = _history.ToArray();
                _history.Clear();
                for (int i = arr.Length - 1; i >= 1; i--) _history.Push(arr[i]);
            }
        }

        // ------------------------------------------------------------------
        // Settle: matches, slides, unlocks, lone-secret reveals, end check
        // ------------------------------------------------------------------
        private IEnumerator SettleRoutine()
        {
            yield return new WaitForSecondsRealtime(0.12f); // let the move tween land
            // shelves that still held items when this settle began (bonus bookkeeping)
            var hadItems = new bool[Model.Shelves.Count];
            for (int s = 0; s < hadItems.Length; s++)
                hadItems[s] = Model.Shelves[s].ItemCount() > 0;
            bool progress = true;
            while (progress)
            {
                progress = false;

                for (int s = 0; s < Model.Shelves.Count; s++)
                {
                    if (!Model.FrontRowIsTriple(s, out int type)) continue;

                    RegisterCombo();

                    _view.AnimateMatch(s, null);
                    Model.ClearFrontTriple(s);
                    Sfx.Bell();
                    Haptics.Medium();

                    bool unlocked = Model.RegisterMatch();
                    LockProgress?.Invoke(Model.UnlockedMatches, Model.UnlockGoal);
                    if (unlocked)
                    {
                        Sfx.Unlock();
                        for (int k = 0; k < Model.Shelves.Count; k++)
                            if (!Model.Shelves[k].Locked) _view.AnimateUnlock(k, null);
                        ShelfUnlocked?.Invoke(-1);
                    }

                    while (Model.SlideStep(s))
                    {
                        _view.AnimateSlide(s, null);
                        yield return new WaitForSecondsRealtime(0.12f);
                    }

                    yield return new WaitForSecondsRealtime(0.16f);
                    progress = true;
                    break; // rescan from the start
                }

                if (!progress && Model.RevealLoneSecrets())
                {
                    _view.SyncAll();
                    Sfx.Click();
                    progress = true;
                }
            }

            // shelf-clear bonus: a shelf that had items at settle start is now empty
            for (int s = 0; s < Model.Shelves.Count; s++)
            {
                if (!hadItems[s] || Model.Shelves[s].Locked || !Model.Shelves[s].IsCleared()) continue;
                Save.SaveSystem.AddCoins(GameConfig.ShelfClearCoins);
                Sfx.Coin();
                Vector3 pos = _view != null ? _view.ShelfCenter(s) : Vector3.zero;
                Effects.BurstWorld(pos, new Color(1f, 0.9f, 0.35f), 10, 90f);
                Effects.FloatTextWorld(pos, "+" + GameConfig.ShelfClearCoins,
                    new Color(1f, 0.85f, 0.3f));
            }

            _settleCo = null;
            SetBusy(false);
            ReportProgress();
            CheckEnd();
        }

        private void ReportProgress()
        {
            if (Model == null) return;
            ProgressChanged?.Invoke(_startItems - Model.CountItems(), _startItems);
        }

        private void RegisterCombo()
        {
            float now = Time.realtimeSinceStartup;
            if (now - _lastMatchAt <= GameConfig.ComboWindowSeconds) _chain++;
            else _chain = 1;
            _lastMatchAt = now;

            int mult = Mathf.Min(_chain, GameConfig.ComboMaxMultiplier);
            ComboMultiplier = mult;
            if (mult > MaxCombo) MaxCombo = mult;
            ComboChanged?.Invoke(_chain, mult);

            if (mult >= 2)
            {
                bool fever = _chain >= GameConfig.FeverChain;
                int bonus = 25 * (mult - 1) * (fever ? 2 : 1);
                Save.SaveSystem.AddCoins(bonus);
                Vector3 pos = _view != null ? _view.ShelfCenter(0) : Vector3.zero;
                Effects.ComboPopupWorld(pos, mult);
            }
        }

        private void SetBusy(bool busy)
        {
            Busy = busy;
            BusyChanged?.Invoke(busy);
        }

        private void CheckEnd()
        {
            if (Finished) return;
            if (Model.IsCleared())
            {
                FinishWin();
                return;
            }
            if (Model.IsDeadlock())
            {
                FinishFail(FailReason.Deadlock);
            }
        }

        // ------------------------------------------------------------------
        // Win / fail
        // ------------------------------------------------------------------
        private void FinishWin()
        {
            Finished = true;
            StopLevel();

            int stars = StarsForMoves();
            int seconds = Mathf.RoundToInt(Time.realtimeSinceStartup - _levelStartedAt);
            var result = new WinResult
            {
                Level = LevelNumber,
                Stars = stars,
                Moves = Moves,
                MaxCombo = MaxCombo,
                Seconds = seconds
            };

            Analytics.Analytics.Event("level_complete",
                "level", LevelNumber.ToString(),
                "moves", Moves.ToString(),
                "seconds", seconds.ToString(),
                "stars", stars.ToString(),
                "max_combo", MaxCombo.ToString());

            Won?.Invoke(result);
        }

        private int _startItems;

        public void CaptureStartItems()
        {
            _startItems = Model != null ? Model.CountItems() : 0;
        }

        private int StarsForMoves()
        {
            if (_startItems <= 0) return 3;
            if (Moves <= _startItems) return 3;
            if (Moves <= _startItems + Mathf.Max(4, _startItems / 3)) return 2;
            return 1;
        }

        private void FinishFail(FailReason reason)
        {
            if (Finished) return;
            Finished = true;
            StopLevel();

            Analytics.Analytics.Event("level_fail",
                "level", LevelNumber.ToString(),
                "reason", reason == FailReason.Timeout ? "timeout" : "deadlock",
                "moves", Moves.ToString());

            Lost?.Invoke(reason);
        }

        // ------------------------------------------------------------------
        // Timer
        // ------------------------------------------------------------------
        private void StartTimer()
        {
            if (_timerCo != null) _host.StopCoroutine(_timerCo);
            _timerCo = _host.StartCoroutine(TimerRoutine());
        }

        private IEnumerator TimerRoutine()
        {
            while (!Finished && TimeLeft > 0f)
            {
                yield return new WaitForSecondsRealtime(0.25f);
                if (Paused || Busy) continue;
                TimeLeft -= 0.25f;
                if (TimeLeft < 0f) TimeLeft = 0f;
                TimerChanged?.Invoke(Mathf.CeilToInt(TimeLeft));
                if (TimeLeft <= 0f)
                {
                    FinishFail(FailReason.Timeout);
                    yield break;
                }
            }
        }

        // ------------------------------------------------------------------
        // Boosters (ТЗ §3)
        // ------------------------------------------------------------------
        public bool CanApply(BoosterId id)
        {
            switch (id)
            {
                case BoosterId.Undo:
                    return _history.Count > 0;
                case BoosterId.AutoMatch:
                    return FindAutoMatch(out _, out _);
                case BoosterId.Shuffle:
                    return CountUsableFrontItems() >= 2;
                case BoosterId.ExtraSlot:
                    return Model != null && Model.ExtraShelfIndex < 0;
                default:
                    return false;
            }
        }

        public BoosterTapResult OnBoosterTapped(BoosterId id)
        {
            if (Finished || Paused || Busy || Model == null) return BoosterTapResult.Unavailable;
            if (!CanApply(id))
            {
                Sfx.Error();
                return BoosterTapResult.Unavailable;
            }
            if (BoosterService.IsFree(id))
            {
                if (!BoosterService.TryConsume(id, true)) return BoosterTapResult.Unavailable;
                ApplyBooster(id);
                return BoosterTapResult.Applied;
            }
            if (Save.SaveSystem.Data.coins >= BoosterService.CoinCost(id))
            {
                if (!BoosterService.TryConsume(id, false)) return BoosterTapResult.Unavailable;
                ApplyBooster(id);
                return BoosterTapResult.Applied;
            }
            return BoosterTapResult.NeedChoice;
        }

        /// <summary>Called after the player watched a rewarded ad for a booster.</summary>
        public bool OnBoosterAdGranted(BoosterId id)
        {
            if (Finished || Busy || Model == null || !CanApply(id)) return false;
            BoosterService.GrantAdUse(id);
            if (!BoosterService.TryConsume(id, true)) return false;
            ApplyBooster(id);
            return true;
        }

        private void ApplyBooster(BoosterId id)
        {
            switch (id)
            {
                case BoosterId.Undo:
                    ApplyUndo();
                    break;
                case BoosterId.AutoMatch:
                    ApplyAutoMatch();
                    break;
                case BoosterId.Shuffle:
                    ApplyShuffle();
                    break;
                case BoosterId.ExtraSlot:
                    Model.AddTemporaryShelf();
                    _view.Build(Model);
                    Sfx.Whoosh();
                    break;
            }
        }

        private void ApplyUndo()
        {
            if (_history.Count == 0) return;
            ClearSelection();
            Model.Restore(_history.Pop());
            _view.SyncAll();
            Sfx.Whoosh();
            Haptics.Light();
            SetBusy(true);
            _settleCo = _host.StartCoroutine(SettleRoutine());
        }

        private bool FindAutoMatch(out int type, out List<int[]> positions)
        {
            type = -1;
            positions = null;
            if (Model == null) return false;
            int[] counts = Model.CountByType();

            // prefer a type with at least 3 copies, best represented in front rows
            int bestFront = -1;
            for (int t = 0; t < counts.Length; t++)
            {
                if (counts[t] < 3) continue;
                int front = 0;
                for (int s = 0; s < Model.Shelves.Count; s++)
                {
                    if (!Model.CanUseShelf(s)) continue;
                    for (int c = 0; c < ShelfModel.Width; c++)
                    {
                        Cell cell = Model.Shelves[s].Layers[0][c];
                        if (cell.Filled && cell.Type == t) front++;
                    }
                }
                if (front > bestFront)
                {
                    bestFront = front;
                    type = t;
                }
            }
            if (type < 0) return false;

            positions = new List<int[]>();
            // front cells first, then deeper layers
            for (int pass = 0; pass < 2 && positions.Count < 3; pass++)
            {
                for (int s = 0; s < Model.Shelves.Count && positions.Count < 3; s++)
                {
                    if (!Model.CanUseShelf(s)) continue;
                    for (int l = 0; l < Model.Shelves[s].Depth && positions.Count < 3; l++)
                    {
                        if ((pass == 0) != (l == 0)) continue;
                        for (int c = 0; c < ShelfModel.Width && positions.Count < 3; c++)
                        {
                            Cell cell = Model.Shelves[s].Layers[l][c];
                            if (cell.Filled && cell.Type == type)
                                positions.Add(new[] { s, l, c });
                        }
                    }
                }
            }
            return positions.Count >= 3;
        }

        private void ApplyAutoMatch()
        {
            if (!FindAutoMatch(out _, out List<int[]> positions)) return;
            ClearSelection();
            for (int i = 0; i < 3 && i < positions.Count; i++)
            {
                int[] p = positions[i];
                Model.Shelves[p[0]].Layers[p[1]][p[2]] = Cell.Empty;
            }
            _view.SyncAll();
            Sfx.Bell();
            Haptics.Medium();
            Vector3 pos = _view.ShelfCenter(positions[0][0]);
            Effects.BurstWorld(pos, new Color(1f, 0.9f, 0.35f), 14, 110f);
            SetBusy(true);
            _settleCo = _host.StartCoroutine(SettleRoutine());
        }

        private int CountUsableFrontItems()
        {
            int n = 0;
            for (int s = 0; s < Model.Shelves.Count; s++)
            {
                if (!Model.CanUseShelf(s)) continue;
                n += Model.Shelves[s].FrontFilledCount();
            }
            return n;
        }

        private void ApplyShuffle()
        {
            ClearSelection();
            var slots = new List<int[]>();
            var types = new List<int>();
            for (int s = 0; s < Model.Shelves.Count; s++)
            {
                if (!Model.CanUseShelf(s)) continue;
                for (int c = 0; c < ShelfModel.Width; c++)
                {
                    slots.Add(new[] { s, c });
                    Cell cell = Model.Shelves[s].Layers[0][c];
                    types.Add(cell.Filled ? cell.Type : -1);
                }
            }
            for (int i = types.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                int tmp = types[i];
                types[i] = types[j];
                types[j] = tmp;
            }
            for (int i = 0; i < slots.Count; i++)
            {
                int[] p = slots[i];
                Model.Shelves[p[0]].Layers[0][p[1]] =
                    types[i] >= 0 ? Cell.Make(types[i]) : Cell.Empty;
            }
            _view.SyncAll();
            Sfx.Whoosh();
            Haptics.Medium();
            SetBusy(true);
            _settleCo = _host.StartCoroutine(SettleRoutine());
        }

        // ------------------------------------------------------------------
        // Second chance (ТЗ §6.1 — rewarded on fail)
        // ------------------------------------------------------------------
        /// <summary>Frees one shelf (removes a complete triple) and adds time.</summary>
        public bool ApplySecondChance()
        {
            if (Model == null || SecondChanceUsed) return false;
            int[] counts = Model.CountByType();
            int type = -1;
            int best = 2;
            for (int t = 0; t < counts.Length; t++)
                if (counts[t] > best) { best = counts[t]; type = t; }
            if (type < 0 || best < 3) return false;

            ClearSelection();
            var found = new List<int[]>();
            for (int pass = 0; pass < 2 && found.Count < 3; pass++)
            {
                for (int s = 0; s < Model.Shelves.Count && found.Count < 3; s++)
                {
                    if (!Model.CanUseShelf(s)) continue;
                    for (int l = 0; l < Model.Shelves[s].Depth && found.Count < 3; l++)
                    {
                        if ((pass == 0) != (l == 0)) continue;
                        for (int c = 0; c < ShelfModel.Width && found.Count < 3; c++)
                        {
                            Cell cell = Model.Shelves[s].Layers[l][c];
                            if (cell.Filled && cell.Type == type)
                                found.Add(new[] { s, l, c });
                        }
                    }
                }
            }
            if (found.Count < 3) return false;
            SecondChanceUsed = true;

            foreach (int[] p in found)
                Model.Shelves[p[0]].Layers[p[1]][p[2]] = Cell.Empty;

            Finished = false;
            if (SpecTimer > 0)
            {
                TimeLeft += GameConfig.SecondChanceBonusSeconds;
                TimerChanged?.Invoke(Mathf.CeilToInt(TimeLeft));
                if (_timerCo == null) StartTimer();
            }
            _view.SyncAll();
            Sfx.Unlock();
            Haptics.Medium();
            SetBusy(true);
            _settleCo = _host.StartCoroutine(SettleRoutine());
            return true;
        }

        /// <summary>Called when the player gives up after a second-chance offer.</summary>
        public void AbortToRetry()
        {
            Finished = true;
            StopLevel();
        }
    }
}
