using System.Collections.Generic;
using CozyShelf.Core;

namespace CozyShelf.Generation
{
    /// <summary>
    /// Forward replay of the construction certificate — the solvability proof
    /// (mirrors replay() in tools/generate_levels.mjs). A deal is valid only if
    /// the replay clears the whole board honouring lock rules, auto-matches and
    /// slides.
    /// </summary>
    public static class LevelValidator
    {
        private sealed class Op
        {
            public int K;          // 1 = match, 2 = slide, 3 = scatter undo
            public int S, I, T;    // shelf / layer / type (k1,k2)
            public int Fs, Fc, Ts, Tc; // from-shelf/from-slot/to-shelf/to-slot (k3)
            public bool Done;
        }

        public static bool Replay(LevelSpec spec, Cell[][][] deal, int[] locked,
            List<int[]> certOps, List<int[]> scatterMoves)
        {
            int S = spec.shelves, L = spec.depth, goal = spec.unlockGoal;
            var board = Clone(deal);
            var lockedSet = new HashSet<int>(locked ?? new int[0]);
            int matches = 0;

            var queue = new List<Op>();
            for (int i = scatterMoves.Count - 1; i >= 0; i--)
            {
                int[] mv = scatterMoves[i]; // fs, fc, ts, tc
                queue.Add(new Op { K = 3, Fs = mv[2], Fc = mv[3], Ts = mv[0], Tc = mv[1] });
            }
            for (int i = certOps.Count - 1; i >= 0; i--)
            {
                int[] op = certOps[i];
                if (op[0] == 1) queue.Add(new Op { K = 1, S = op[1], T = op[3] });
                else queue.Add(new Op { K = 2, S = op[1], I = op[2], T = op[3] });
            }

            bool EmptyEverywhere()
            {
                for (int s = 0; s < S; s++)
                    for (int l = 0; l < L; l++)
                        for (int c = 0; c < ShelfModel.Width; c++)
                            if (board[s][l][c].Filled) return false;
                return true;
            }

            bool LayersEmptyBefore(int s, int l)
            {
                for (int k = 0; k < l; k++)
                    for (int c = 0; c < ShelfModel.Width; c++)
                        if (board[s][k][c].Filled) return false;
                return true;
            }

            void MarkMatchDone(int s, int t)
            {
                foreach (Op op in queue)
                    if (!op.Done && op.K == 1 && op.S == s && op.T == t) { op.Done = true; return; }
            }

            void MarkSlideDone(int s, int i, int t)
            {
                foreach (Op op in queue)
                    if (!op.Done && op.K == 2 && op.S == s && op.I == i && op.T == t) { op.Done = true; return; }
            }

            bool RowHomog(int s, int l)
            {
                Cell[] row = board[s][l];
                return row[0].Filled && row[1].Filled && row[2].Filled &&
                       row[0].Type == row[1].Type && row[1].Type == row[2].Type;
            }

            void Cascade()
            {
                for (int guard = 0; guard < 512; guard++)
                {
                    bool changed = false;
                    if (matches >= goal) lockedSet.Clear();
                    for (int s = 0; s < S; s++)
                    {
                        if (lockedSet.Contains(s)) continue;
                        if (RowHomog(s, 0))
                        {
                            int t = board[s][0][0].Type;
                            board[s][0] = new Cell[ShelfModel.Width];
                            matches++;
                            MarkMatchDone(s, t);
                            changed = true;
                        }
                    }
                    if (matches >= goal) lockedSet.Clear();
                    for (int s = 0; s < S; s++)
                    {
                        for (int l = 0; l + 1 < L; l++)
                        {
                            bool frontEmpty = !board[s][l][0].Filled && !board[s][l][1].Filled && !board[s][l][2].Filled;
                            bool nextEmpty = !board[s][l + 1][0].Filled && !board[s][l + 1][1].Filled && !board[s][l + 1][2].Filled;
                            if (frontEmpty && !nextEmpty && LayersEmptyBefore(s, l))
                            {
                                int t = board[s][l + 1][0].Type;
                                board[s][l] = board[s][l + 1];
                                board[s][l + 1] = new Cell[ShelfModel.Width];
                                MarkSlideDone(s, l, t);
                                changed = true;
                            }
                        }
                    }
                    if (!changed) break;
                }
                if (matches >= goal) lockedSet.Clear();
            }

            for (int pass = 0; pass < 256; pass++)
            {
                if (EmptyEverywhere()) return true;
                bool progress = false;
                bool lockBlocked = false;

                foreach (Op op in queue)
                {
                    if (op.Done) continue;
                    if (EmptyEverywhere()) break;

                    if (op.K == 3)
                    {
                        Cell cell = board[op.Fs][0][op.Fc];
                        if (!cell.Filled) continue;                 // consumed by a cascade match
                        if (board[op.Ts][0][op.Tc].Filled) continue; // slot held by a transit item — wait
                        if (lockedSet.Contains(op.Fs) || lockedSet.Contains(op.Ts)) { lockBlocked = true; continue; }
                        board[op.Fs][0][op.Fc] = Cell.Empty;
                        board[op.Ts][0][op.Tc] = cell;
                        op.Done = true;
                        progress = true;
                        Cascade();
                    }
                    else if (op.K == 1)
                    {
                        if (lockedSet.Contains(op.S)) { lockBlocked = true; continue; }
                        Cell[] row = board[op.S][0];
                        bool homog = row[0].Filled && row[1].Filled && row[2].Filled &&
                                     row[0].Type == op.T && row[1].Type == op.T && row[2].Type == op.T;
                        if (homog)
                        {
                            board[op.S][0] = new Cell[ShelfModel.Width];
                            matches++;
                            op.Done = true;
                            progress = true;
                            Cascade();
                        }
                        else
                        {
                            bool hasType = row[0].Filled && row[0].Type == op.T ||
                                           row[1].Filled && row[1].Type == op.T ||
                                           row[2].Filled && row[2].Type == op.T;
                            if (hasType) continue;                  // partially gathered — wait
                            bool shelfHasType = false;
                            for (int l = 0; l < L && !shelfHasType; l++)
                                for (int c = 0; c < ShelfModel.Width; c++)
                                    if (board[op.S][l][c].Filled && board[op.S][l][c].Type == op.T)
                                    { shelfHasType = true; break; }
                            if (shelfHasType) continue;             // behind a pending slide — wait
                            op.Done = true;                         // already removed by a cascade
                        }
                    }
                    else
                    {
                        if (lockedSet.Contains(op.S)) { lockBlocked = true; continue; }
                        int l = op.I;
                        bool frontEmpty = !board[op.S][l][0].Filled && !board[op.S][l][1].Filled && !board[op.S][l][2].Filled;
                        bool nextFilled = board[op.S][l + 1][0].Filled || board[op.S][l + 1][1].Filled || board[op.S][l + 1][2].Filled;
                        if (frontEmpty && nextFilled && board[op.S][l + 1][0].Type == op.T && LayersEmptyBefore(op.S, l))
                        {
                            board[op.S][l] = board[op.S][l + 1];
                            board[op.S][l + 1] = new Cell[ShelfModel.Width];
                            op.Done = true;
                            progress = true;
                            Cascade();
                        }
                        else
                        {
                            bool lFull = board[op.S][l][0].Filled && board[op.S][l][1].Filled && board[op.S][l][2].Filled;
                            bool lType = lFull && board[op.S][l][0].Type == op.T;
                            bool nextEmpty = !board[op.S][l + 1][0].Filled && !board[op.S][l + 1][1].Filled && !board[op.S][l + 1][2].Filled;
                            bool nextFull = board[op.S][l + 1][0].Filled && board[op.S][l + 1][1].Filled && board[op.S][l + 1][2].Filled;
                            bool nextIsTripleOfType = nextFull && board[op.S][l + 1][0].Type == op.T;
                            if (lType && nextEmpty) op.Done = true;                   // slide already happened
                            else if (lType && nextIsTripleOfType) op.Done = true;     // both layers hold the triple
                            else continue;                                            // waiting for an earlier op
                        }
                    }
                }

                if (EmptyEverywhere()) return true;
                if (!progress)
                {
                    if (lockBlocked) continue;
                    break;
                }
            }
            return EmptyEverywhere();
        }

        private static Cell[][][] Clone(Cell[][][] board)
        {
            var copy = new Cell[board.Length][][];
            for (int s = 0; s < board.Length; s++)
            {
                copy[s] = new Cell[board[s].Length][];
                for (int l = 0; l < board[s].Length; l++)
                {
                    copy[s][l] = new Cell[ShelfModel.Width];
                    for (int c = 0; c < ShelfModel.Width; c++) copy[s][l][c] = board[s][l][c];
                }
            }
            return copy;
        }
    }
}
