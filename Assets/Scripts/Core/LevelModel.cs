using System;
using System.Collections.Generic;

namespace CozyShelf.Core
{
    /// <summary>One board cell. Empty cell = Filled == false.</summary>
    public struct Cell : IEquatable<Cell>
    {
        public int Type;
        public bool Filled;
        public bool Secret;

        public static Cell Empty => default;

        public static Cell Make(int type, bool secret = false)
        {
            return new Cell { Type = type, Filled = true, Secret = secret };
        }

        public bool Equals(Cell other) =>
            Type == other.Type && Filled == other.Filled && Secret == other.Secret;
    }

    /// <summary>
    /// A shelf: Layers[0] is the front row (3 slots), deeper layers are frozen
    /// until the front row clears and slides forward.
    /// </summary>
    public sealed class ShelfModel
    {
        public const int Width = 3;

        public Cell[][] Layers;
        public bool Locked;
        public bool IsTemporary; // created by the Extra Slot booster

        public ShelfModel(int depth)
        {
            Layers = new Cell[depth][];
            for (int i = 0; i < depth; i++)
            {
                Layers[i] = new Cell[Width];
                for (int c = 0; c < Width; c++) Layers[i][c] = Cell.Empty;
            }
        }

        public int Depth => Layers.Length;

        public bool FrontEmpty()
        {
            for (int c = 0; c < Width; c++) if (Layers[0][c].Filled) return false;
            return true;
        }

        public bool FrontFull()
        {
            for (int c = 0; c < Width; c++) if (!Layers[0][c].Filled) return false;
            return true;
        }

        public int FrontFilledCount()
        {
            int n = 0;
            for (int c = 0; c < Width; c++) if (Layers[0][c].Filled) n++;
            return n;
        }

        public bool IsCleared()
        {
            for (int l = 0; l < Layers.Length; l++)
                for (int c = 0; c < Width; c++)
                    if (Layers[l][c].Filled) return false;
            return true;
        }

        public int ItemCount()
        {
            int n = 0;
            for (int l = 0; l < Layers.Length; l++)
                for (int c = 0; c < Width; c++)
                    if (Layers[l][c].Filled) n++;
            return n;
        }
    }

    /// <summary>
    /// Pure gameplay board: shelves, moves, matches, slides, locks, secrets,
    /// deadlock and win detection. No Unity dependencies — unit-testable.
    /// </summary>
    public sealed class LevelModel
    {
        public readonly List<ShelfModel> Shelves = new List<ShelfModel>();
        public int TypesCount;
        public int UnlockGoal;
        public int UnlockedMatches;

        public int ExtraShelfIndex = -1; // index of the temporary shelf, -1 if none

        public bool AllUnlocked
        {
            get
            {
                if (UnlockGoal <= 0) return true;
                return UnlockedMatches >= UnlockGoal;
            }
        }

        public bool HasLocks
        {
            get
            {
                for (int i = 0; i < Shelves.Count; i++) if (Shelves[i].Locked) return true;
                return false;
            }
        }

        public static LevelModel FromCells(int shelves, int depth, int types,
            IList<int[]> positions, IList<int> locked, int unlockGoal)
        {
            var model = new LevelModel { TypesCount = types, UnlockGoal = unlockGoal };
            for (int s = 0; s < shelves; s++) model.Shelves.Add(new ShelfModel(depth));
            if (locked != null)
                foreach (int s in locked)
                    if (s >= 0 && s < shelves) model.Shelves[s].Locked = true;
            if (positions != null)
                foreach (int[] p in positions) // [shelf, layer, slot, type, secret]
                    model.Shelves[p[0]].Layers[p[1]][p[2]] = Cell.Make(p[3], p[4] == 1);
            return model;
        }

        public bool InBounds(int s, int l, int c)
        {
            return s >= 0 && s < Shelves.Count && l >= 0 && l < Shelves[s].Depth && c >= 0 && c < ShelfModel.Width;
        }

        public bool CanUseShelf(int s)
        {
            return s >= 0 && s < Shelves.Count && !Shelves[s].Locked;
        }

        /// <summary>A front slot the player may place an item into.</summary>
        public bool IsFreeFrontSlot(int s, int c)
        {
            if (!CanUseShelf(s)) return false;
            return !Shelves[s].Layers[0][c].Filled;
        }

        public bool HasFreeFrontSlot(out int shelf, out int slot)
        {
            for (int s = 0; s < Shelves.Count; s++)
            {
                if (!CanUseShelf(s)) continue;
                for (int c = 0; c < ShelfModel.Width; c++)
                    if (!Shelves[s].Layers[0][c].Filled)
                    {
                        shelf = s; slot = c; return true;
                    }
            }
            shelf = -1; slot = -1; return false;
        }

        /// <summary>Move an item between two front slots. Returns false if illegal.</summary>
        public bool MoveFront(int fromShelf, int fromSlot, int toShelf, int toSlot)
        {
            if (!CanUseShelf(fromShelf) || !CanUseShelf(toShelf)) return false;
            Cell src = Shelves[fromShelf].Layers[0][fromSlot];
            if (!src.Filled) return false;
            if (Shelves[toShelf].Layers[0][toSlot].Filled) return false;
            Shelves[toShelf].Layers[0][toSlot] = src;
            Shelves[fromShelf].Layers[0][fromSlot] = Cell.Empty;
            return true;
        }

        public bool FrontRowIsTriple(int s, out int type)
        {
            type = -1;
            if (!CanUseShelf(s)) return false;
            Cell[] row = Shelves[s].Layers[0];
            if (!row[0].Filled || !row[1].Filled || !row[2].Filled) return false;
            if (row[0].Type != row[1].Type || row[1].Type != row[2].Type) return false;
            type = row[0].Type;
            return true;
        }

        /// <summary>Remove the completed triple from the front row of a shelf.</summary>
        public bool ClearFrontTriple(int s)
        {
            if (!FrontRowIsTriple(s, out _)) return false;
            for (int c = 0; c < ShelfModel.Width; c++) Shelves[s].Layers[0][c] = Cell.Empty;
            return true;
        }

        /// <summary>
        /// If the front row is empty, pull the next non-empty layer up (one step).
        /// Returns true when a slide happened.
        /// </summary>
        public bool SlideStep(int s)
        {
            if (!CanUseShelf(s)) return false;
            ShelfModel shelf = Shelves[s];
            if (!shelf.FrontEmpty()) return false;
            for (int l = 1; l < shelf.Depth; l++)
            {
                bool empty = true;
                for (int c = 0; c < ShelfModel.Width; c++)
                    if (shelf.Layers[l][c].Filled) { empty = false; break; }
                if (empty) continue;
                // everything above must be empty (it is, by construction of the loop)
                for (int c = 0; c < ShelfModel.Width; c++)
                {
                    shelf.Layers[l - 1][c] = shelf.Layers[l][c];
                    shelf.Layers[l][c] = Cell.Empty;
                }
                return true;
            }
            return false;
        }

        /// <summary>Count a completed match and unlock shelves when the goal is reached.</summary>
        public bool RegisterMatch()
        {
            UnlockedMatches++;
            if (UnlockedMatches < UnlockGoal) return false;
            bool any = false;
            for (int s = 0; s < Shelves.Count; s++)
                if (Shelves[s].Locked) { Shelves[s].Locked = false; any = true; }
            return any; // true when this match performed the unlock
        }

        public bool RevealSecret(int s, int c)
        {
            if (!CanUseShelf(s)) return false;
            Cell cell = Shelves[s].Layers[0][c];
            if (!cell.Filled || !cell.Secret) return false;
            cell.Secret = false;
            Shelves[s].Layers[0][c] = cell;
            return true;
        }

        /// <summary>Secret boxes in the front row auto-reveal when left alone in it.</summary>
        public bool RevealLoneSecrets()
        {
            bool any = false;
            for (int s = 0; s < Shelves.Count; s++)
            {
                if (!CanUseShelf(s)) continue;
                int filled = 0, secretIndex = -1;
                for (int c = 0; c < ShelfModel.Width; c++)
                {
                    Cell cell = Shelves[s].Layers[0][c];
                    if (!cell.Filled) continue;
                    filled++;
                    if (cell.Secret) secretIndex = c;
                }
                if (filled == 1 && secretIndex >= 0)
                {
                    RevealSecret(s, secretIndex);
                    any = true;
                }
            }
            return any;
        }

        public int CountItems()
        {
            int n = 0;
            for (int s = 0; s < Shelves.Count; s++) n += Shelves[s].ItemCount();
            return n;
        }

        public int[] CountByType()
        {
            var counts = new int[Math.Max(1, TypesCount)];
            for (int s = 0; s < Shelves.Count; s++)
            {
                ShelfModel shelf = Shelves[s];
                for (int l = 0; l < shelf.Depth; l++)
                    for (int c = 0; c < ShelfModel.Width; c++)
                    {
                        Cell cell = shelf.Layers[l][c];
                        if (cell.Filled && cell.Type >= 0 && cell.Type < counts.Length) counts[cell.Type]++;
                    }
            }
            return counts;
        }

        public bool IsCleared()
        {
            for (int s = 0; s < Shelves.Count; s++)
                if (!Shelves[s].IsCleared()) return false;
            return true;
        }

        /// <summary>
        /// Deadlock: no usable empty front slot and no completable triple left,
        /// or only locked shelves remain without reaching the unlock goal.
        /// </summary>
        public bool IsDeadlock()
        {
            bool unlockedItems = false;
            for (int s = 0; s < Shelves.Count; s++)
            {
                if (Shelves[s].Locked) continue;
                if (Shelves[s].ItemCount() > 0) unlockedItems = true;
            }
            if (!unlockedItems && HasLocks && !AllUnlocked) return true;

            for (int s = 0; s < Shelves.Count; s++)
            {
                if (!CanUseShelf(s)) continue;
                if (FrontRowIsTriple(s, out _)) return false;
                for (int c = 0; c < ShelfModel.Width; c++)
                    if (!Shelves[s].Layers[0][c].Filled) return false; // a move exists
            }
            return true;
        }

        /// <summary>Full board snapshot used by the Undo booster.</summary>
        public LevelModel Clone()
        {
            var copy = new LevelModel
            {
                TypesCount = TypesCount,
                UnlockGoal = UnlockGoal,
                UnlockedMatches = UnlockedMatches,
                ExtraShelfIndex = ExtraShelfIndex
            };
            for (int s = 0; s < Shelves.Count; s++)
            {
                var src = Shelves[s];
                var dst = new ShelfModel(src.Depth) { Locked = src.Locked, IsTemporary = src.IsTemporary };
                for (int l = 0; l < src.Depth; l++)
                    for (int c = 0; c < ShelfModel.Width; c++)
                        dst.Layers[l][c] = src.Layers[l][c];
                copy.Shelves.Add(dst);
            }
            return copy;
        }

        public void Restore(LevelModel snapshot)
        {
            Shelves.Clear();
            for (int s = 0; s < snapshot.Shelves.Count; s++)
            {
                var src = snapshot.Shelves[s];
                var dst = new ShelfModel(src.Depth) { Locked = src.Locked, IsTemporary = src.IsTemporary };
                for (int l = 0; l < src.Depth; l++)
                    for (int c = 0; c < ShelfModel.Width; c++)
                        dst.Layers[l][c] = src.Layers[l][c];
                Shelves.Add(dst);
            }
            TypesCount = snapshot.TypesCount;
            UnlockGoal = snapshot.UnlockGoal;
            UnlockedMatches = snapshot.UnlockedMatches;
            ExtraShelfIndex = snapshot.ExtraShelfIndex;
        }

        public int AddTemporaryShelf()
        {
            if (ExtraShelfIndex >= 0) return ExtraShelfIndex;
            var shelf = new ShelfModel(1) { IsTemporary = true };
            Shelves.Add(shelf);
            ExtraShelfIndex = Shelves.Count - 1;
            return ExtraShelfIndex;
        }
    }
}
