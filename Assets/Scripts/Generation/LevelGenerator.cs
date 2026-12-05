using System;
using System.Collections.Generic;
using CozyShelf.Core;
using CozyShelf.Util;

namespace CozyShelf.Generation
{
    /// <summary>
    /// Reverse-assembly level generator (ТЗ §7). Mirrors tools/generate_levels.mjs:
    ///   1. backward construction from an empty board (op1 = un-match, op2 = un-slide)
    ///   2. locks assigned on full-front shelves before scatter
    ///   3. scatter = legal forward moves that de-group the deal
    ///   4. secret boxes sprinkled on top
    ///   5. forward certificate replay proves the deal solvable, else retry.
    /// </summary>
    public static class LevelGenerator
    {
        private const int W = ShelfModel.Width;

        // ------------------------------------------------------------------
        // Construction
        // ------------------------------------------------------------------
        private sealed class BuildResult
        {
            public Cell[][][] Board;       // [shelf][layer][slot] -> Cell[3]
            public List<int[]> Ops;        // k=1: {1,shelf,0,type} / k=2: {2,shelf,i,type}
            public List<int> Op1Hosts;
            public HashSet<int> Reserved;
        }

        private static Cell[] EmptyRow()
        {
            return new Cell[W];
        }

        private static bool RowFull(Cell[] row) => row[0].Filled && row[1].Filled && row[2].Filled;
        private static bool RowEmpty(Cell[] row) => !row[0].Filled && !row[1].Filled && !row[2].Filled;
        private static bool RowHomogeneous(Cell[] row) =>
            row[0].Filled && row[1].Filled && row[2].Filled &&
            row[0].Type == row[1].Type && row[1].Type == row[2].Type;

        private static Cell[] CloneRow(Cell[] row)
        {
            var copy = new Cell[W];
            for (int c = 0; c < W; c++) copy[c] = row[c];
            return copy;
        }

        private static Cell[][][] NewBoard(int S, int L)
        {
            var board = new Cell[S][][];
            for (int s = 0; s < S; s++)
            {
                board[s] = new Cell[L][];
                for (int l = 0; l < L; l++) board[s][l] = EmptyRow();
            }
            return board;
        }

        private static Cell[][][] CloneBoard(Cell[][][] board)
        {
            var copy = new Cell[board.Length][][];
            for (int s = 0; s < board.Length; s++)
            {
                copy[s] = new Cell[board[s].Length][];
                for (int l = 0; l < board[s].Length; l++) copy[s][l] = CloneRow(board[s][l]);
            }
            return copy;
        }

        private static bool Construct(LevelSpec spec, Rng rng, out BuildResult result)
        {
            result = null;
            int S = spec.shelves, L = spec.depth, N = spec.Triples, T = spec.types, P = spec.triplesPerType;
            int e = LevelBalance.EmptyFrontShelves(spec);
            var board = NewBoard(S, L);

            var reserved = new HashSet<int>();
            for (int s = S - e; s < S; s++) reserved.Add(s);
            var working = new List<int>();
            for (int s = 0; s < S; s++) if (!reserved.Contains(s)) working.Add(s);

            var typeQueue = new List<int>();
            for (int t = 0; t < T; t++)
                for (int p = 0; p < P; p++) typeQueue.Add(t);
            rng.Shuffle(typeQueue);

            int b0target = N + e - S;
            int b0done = 0, op1done = 0, fW = S - e;
            var ops = new List<int[]>();
            var op1Hosts = new List<int>();

            bool DeeperAllFull(int s)
            {
                for (int l = 1; l < L; l++) if (!RowFull(board[s][l])) return false;
                return true;
            }

            // op1 may only target a shelf whose next layer is empty, or one it would
            // COMPLETE — otherwise the shelf freezes with no room to push back.
            List<int> Op1Candidates()
            {
                var list = new List<int>();
                foreach (int s in working)
                {
                    if (!RowEmpty(board[s][0])) continue;
                    if (L == 1 || RowEmpty(board[s][1]) || DeeperAllFull(s)) list.Add(s);
                }
                return list;
            }

            List<int> I0Candidates()
            {
                var list = new List<int>();
                if (L <= 1) return list;
                foreach (int s in working)
                    if (RowFull(board[s][0]) && RowEmpty(board[s][1])) list.Add(s);
                return list;
            }

            List<int> I1Candidates()
            {
                var list = new List<int>();
                if (L < 3) return list;
                for (int s = 0; s < S; s++)
                    if (RowEmpty(board[s][0]) && RowFull(board[s][1]) && RowEmpty(board[s][2])) list.Add(s);
                return list;
            }

            for (int guard = 0; guard < 20000 && op1done < N; guard++)
            {
                var c1 = Op1Candidates();
                bool safeOp1 = c1.Count > 0 && typeQueue.Count > 0 &&
                               (fW >= 2 || b0done < b0target || op1done == N - 1);
                var i0c = I0Candidates();
                bool canI0 = b0done < b0target && i0c.Count > 0;
                var i1c = I1Candidates();
                bool canI1 = i1c.Count > 0;
                if (!safeOp1 && !canI0 && !canI1) return false;

                string choice;
                if (fW == 0) choice = "i0";
                else if (fW == 1 && b0done >= b0target) choice = safeOp1 ? "op1" : "i1";
                else
                {
                    double wOp1 = safeOp1 ? (fW >= 3 ? 0.70 : fW == 2 ? 0.55 : 0.35) : 0;
                    double wI0 = canI0 ? (fW <= 1 ? 0.50 : 0.25) : 0;
                    double wI1 = canI1 ? 0.20 : 0;
                    double total = wOp1 + wI0 + wI1;
                    if (total <= 0) return false;
                    double r = rng.NextDouble() * total;
                    choice = r < wOp1 ? "op1" : r < wOp1 + wI0 ? "i0" : "i1";
                    if (choice == "op1" && !safeOp1) choice = canI0 ? "i0" : "i1";
                    else if (choice == "i0" && !canI0) choice = canI1 ? "i1" : "op1";
                    else if (choice == "i1" && !canI1) choice = safeOp1 ? "op1" : "i0";
                    if (choice == "op1" && !safeOp1) return false;
                    if (choice == "i0" && !canI0) return false;
                    if (choice == "i1" && !canI1) return false;
                }

                if (choice == "op1")
                {
                    if (c1.Count == 0) return false;
                    int shelf = rng.Pick(c1);
                    int type = typeQueue[typeQueue.Count - 1];
                    typeQueue.RemoveAt(typeQueue.Count - 1);
                    for (int c = 0; c < W; c++) board[shelf][0][c] = Cell.Make(type);
                    ops.Add(new[] { 1, shelf, 0, type });
                    op1Hosts.Add(shelf);
                    op1done++; fW--;
                }
                else if (choice == "i0")
                {
                    if (i0c.Count == 0) return false;
                    int shelf = rng.Pick(i0c);
                    board[shelf][1] = CloneRow(board[shelf][0]);
                    board[shelf][0] = EmptyRow();
                    ops.Add(new[] { 2, shelf, 0, board[shelf][1][0].Type });
                    b0done++; fW++;
                }
                else
                {
                    if (i1c.Count == 0) return false;
                    int shelf = rng.Pick(i1c);
                    board[shelf][2] = CloneRow(board[shelf][1]);
                    board[shelf][1] = EmptyRow();
                    ops.Add(new[] { 2, shelf, 1, board[shelf][2][0].Type });
                }
            }

            if (op1done < N || b0done != b0target || fW != 0) return false;
            foreach (int s in reserved)
                for (int l = 0; l < L; l++)
                    if (!RowEmpty(board[s][l])) return false;

            result = new BuildResult { Board = board, Ops = ops, Op1Hosts = op1Hosts, Reserved = reserved };
            return true;
        }

        // ------------------------------------------------------------------
        // Locks
        // ------------------------------------------------------------------
        private static bool AssignLocks(LevelSpec spec, Cell[][][] board, List<int> op1Hosts,
            Rng rng, out int[] locked)
        {
            locked = Array.Empty<int>();
            int locks = spec.locked != null ? spec.locked.Length : 0;
            if (locks <= 0) return true;

            int S = spec.shelves, L = spec.depth, goal = spec.unlockGoal;
            int hostFrom = op1Hosts.Count - goal;
            if (hostFrom < 0) hostFrom = 0;
            var lastGoalHosts = new HashSet<int>();
            for (int i = hostFrom; i < op1Hosts.Count; i++) lastGoalHosts.Add(op1Hosts[i]);

            var candidates = new List<int>();
            for (int s = 0; s < S; s++)
            {
                if (!RowFull(board[s][0])) continue;
                if (lastGoalHosts.Contains(s)) continue;
                candidates.Add(s);
            }
            if (candidates.Count < locks) return false;
            rng.Shuffle(candidates);
            var picked = candidates.GetRange(0, locks);
            picked.Sort();
            locked = picked.ToArray();

            var typeOnLocked = new HashSet<int>();
            var typeCount = new Dictionary<int, int>();
            for (int s = 0; s < S; s++)
            {
                for (int l = 0; l < L; l++)
                    for (int c = 0; c < W; c++)
                    {
                        Cell cell = board[s][l][c];
                        if (!cell.Filled) continue;
                        if (!typeCount.ContainsKey(cell.Type)) typeCount[cell.Type] = 0;
                        typeCount[cell.Type]++;
                        if (Array.IndexOf(locked, s) >= 0) typeOnLocked.Add(cell.Type);
                    }
            }
            int complete = 0;
            foreach (var kv in typeCount)
                if (!typeOnLocked.Contains(kv.Key) && kv.Value % 3 == 0) complete++;
            return complete >= goal;
        }

        // ------------------------------------------------------------------
        // Scatter
        // ------------------------------------------------------------------
        private static bool Scatter(LevelSpec spec, Cell[][][] board, int[] locked, Rng rng,
            out List<int[]> moves)
        {
            var movesList = new List<int[]>();
            moves = movesList;
            int S = spec.shelves, N = spec.Triples;
            var lockedSet = new HashSet<int>(locked ?? Array.Empty<int>());

            // Snapshot of construction owners per front slot: a type-T item may
            // never enter a slot whose construction owner is also type T.
            var ownerType = new int[S][];
            for (int s = 0; s < S; s++)
            {
                ownerType[s] = new int[W];
                for (int c = 0; c < W; c++) ownerType[s][c] = board[s][0][c].Filled ? board[s][0][c].Type : -1;
            }

            int FrontCount(int s)
            {
                int n = 0;
                for (int c = 0; c < W; c++) if (board[s][0][c].Filled) n++;
                return n;
            }

            List<int[]> EmptySlotsFor(int type)
            {
                var list = new List<int[]>();
                for (int s = 0; s < S; s++)
                {
                    if (lockedSet.Contains(s)) continue;
                    for (int c = 0; c < W; c++)
                        if (!board[s][0][c].Filled && ownerType[s][c] != type)
                            list.Add(new[] { s, c });
                }
                return list;
            }

            void MoveOne(int srcS, int srcC, int dstS, int dstC)
            {
                Cell cell = board[srcS][0][srcC];
                board[srcS][0][srcC] = Cell.Empty;
                board[dstS][0][dstC] = cell;
                movesList.Add(new[] { srcS, srcC, dstS, dstC });
            }

            int rounds = N * rng.Range(1, 4) / 2;
            if (rounds < 6) rounds = 6;
            for (int m = 0; m < rounds; m++)
            {
                var donors = new List<int>();
                for (int s = 0; s < S; s++)
                    if (!lockedSet.Contains(s) && FrontCount(s) >= 2) donors.Add(s);
                if (donors.Count == 0) break;
                int srcS = rng.Pick(donors);
                var srcSlots = new List<int>();
                for (int c = 0; c < W; c++) if (board[srcS][0][c].Filled) srcSlots.Add(c);
                if (srcSlots.Count == 0) continue;
                int srcC = rng.Pick(srcSlots);
                var dests = EmptySlotsFor(board[srcS][0][srcC].Type);
                if (dests.Count == 0) continue;
                int[] dst = rng.Pick(dests);
                MoveOne(srcS, srcC, dst[0], dst[1]);
            }

            // force-break remaining completed triples in unlocked front rows
            for (int guard = 0; guard < 64; guard++)
            {
                var fullHomogeneous = new List<int>();
                for (int s = 0; s < S; s++)
                    if (!lockedSet.Contains(s) && RowHomogeneous(board[s][0])) fullHomogeneous.Add(s);
                if (fullHomogeneous.Count == 0) break;

                bool done = false;
                rng.Shuffle(fullHomogeneous);
                foreach (int srcS in fullHomogeneous)
                {
                    var srcSlots = new List<int>();
                    for (int c = 0; c < W; c++) if (board[srcS][0][c].Filled) srcSlots.Add(c);
                    rng.Shuffle(srcSlots);
                    foreach (int srcC in srcSlots)
                    {
                        var dests = EmptySlotsFor(board[srcS][0][srcC].Type);
                        if (dests.Count == 0) continue;
                        int[] dst = rng.Pick(dests);
                        MoveOne(srcS, srcC, dst[0], dst[1]);
                        done = true;
                        break;
                    }
                    if (done) break;
                }
                if (!done) return false;
            }

            for (int s = 0; s < S; s++) // final safety: no unlocked pre-match
                if (!lockedSet.Contains(s) && RowHomogeneous(board[s][0])) return false;
            return true;
        }

        // ------------------------------------------------------------------
        // Secrets
        // ------------------------------------------------------------------
        private static void SprinkleSecrets(LevelSpec spec, Cell[][][] board, Rng rng)
        {
            if (spec.secrets <= 0) return;
            var cells = new List<int[]>();
            for (int s = 0; s < spec.shelves; s++)
                for (int l = 0; l < spec.depth; l++)
                    for (int c = 0; c < W; c++)
                        if (board[s][l][c].Filled) cells.Add(new[] { s, l, c });
            rng.Shuffle(cells);
            int n = Math.Min(spec.secrets, cells.Count);
            for (int i = 0; i < n; i++)
            {
                int[] p = cells[i];
                Cell cell = board[p[0]][p[1]][p[2]];
                cell.Secret = true;
                board[p[0]][p[1]][p[2]] = cell;
            }
        }

        // ------------------------------------------------------------------
        // Public entry
        // ------------------------------------------------------------------
        public static LevelDto Generate(LevelSpec baseSpec, int maxAttempts = 400)
        {
            for (int attempt = 0; attempt < maxAttempts; attempt++)
            {
                int seed = unchecked(baseSpec.seed + attempt * 104729);
                var rng = new Rng(seed);
                if (!Construct(baseSpec, rng, out BuildResult built)) continue;
                if (!AssignLocks(baseSpec, built.Board, built.Op1Hosts, rng, out int[] locked)) continue;
                if (!Scatter(baseSpec, built.Board, locked, rng, out List<int[]> moves)) continue;
                SprinkleSecrets(baseSpec, built.Board, rng);

                var check = LevelValidator.Replay(baseSpec, built.Board, locked, built.Ops, moves);
                if (!check) continue;

                var cells = new List<CellDto>();
                for (int s = 0; s < baseSpec.shelves; s++)
                    for (int l = 0; l < baseSpec.depth; l++)
                        for (int c = 0; c < W; c++)
                        {
                            Cell cell = built.Board[s][l][c];
                            if (!cell.Filled) continue;
                            cells.Add(new CellDto { s = s, l = l, c = c, t = cell.Type, secret = cell.Secret });
                        }

                return new LevelDto
                {
                    id = baseSpec.id,
                    seed = seed,
                    attempt = attempt,
                    shelves = baseSpec.shelves,
                    depth = baseSpec.depth,
                    types = baseSpec.types,
                    triplesPerType = baseSpec.triplesPerType,
                    emptySlots = baseSpec.emptySlots,
                    locked = locked,
                    unlockGoal = baseSpec.unlockGoal,
                    secrets = baseSpec.secrets,
                    timerSec = baseSpec.timerSec,
                    cells = cells.ToArray()
                };
            }
            return null;
        }

        public static LevelDto GenerateForLevel(int level)
        {
            return Generate(LevelBalance.GetSpec(level));
        }
    }
}
