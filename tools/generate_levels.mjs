#!/usr/bin/env node
/**
 * Cozy Shelf — level generator & validator (reference implementation).
 *
 * Mirrors Assets/Scripts/Generation/LevelGenerator.cs (C#) so the shipped
 * Assets/Resources/Levels/levels.json is validated before it reaches Unity.
 *
 * Pipeline (docs/ARCHITECTURE.md):
 *   1. Backward construction ("reverse assembly"): from an empty board repeatedly
 *        op1 (reverse of a match): put a triple of one type into an empty front row
 *        op2 (reverse of a slide):  push a full row one layer deeper
 *   2. Locks: frozen shelves, assigned before scatter so scatter never touches them.
 *   3. Scatter: random legal forward moves so the deal is not pre-grouped.
 *      Never empties a shelf front, never touches locked shelves, never leaves a
 *      completed triple in an unlocked front row.
 *   4. Secrets: "?" boxes sprinkled over existing cells (cosmetic — always tappable).
 *   5. Validation: replay the recorded certificate forward, honouring lock rules,
 *      auto-matches and slides. Only a deal that clears the board is shipped.
 *
 * Usage:
 *   node tools/generate_levels.mjs          regenerate levels.json + docs/BALANCE.md
 *   node tools/generate_levels.mjs --check  validate existing levels.json
 */
import { readFileSync, writeFileSync, mkdirSync, existsSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';

const ROOT = join(dirname(fileURLToPath(import.meta.url)), '..');
const LEVELS_PATH = join(ROOT, 'Assets/Resources/Levels/levels.json');
const BALANCE_PATH = join(ROOT, 'docs/BALANCE.md');

// ---------------------------------------------------------------------------
// RNG (mulberry32) — must stay in sync with Assets/Scripts/Util/Rng.cs
// ---------------------------------------------------------------------------
function makeRng(seed) {
  let a = seed >>> 0;
  if (a === 0) a = 0x9e3779b9;
  return function next() {
    a = (a + 0x6d2b79f5) | 0;
    let t = Math.imul(a ^ (a >>> 15), 1 | a);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}
class Rng {
  constructor(seed) { this._next = makeRng(seed); }
  double() { return this._next(); }
  range(maxExclusive) {
    if (maxExclusive <= 0) return 0;
    return Math.min(maxExclusive - 1, Math.floor(this._next() * maxExclusive));
  }
  rangeBetween(min, maxExclusive) { return min + this.range(maxExclusive - min); }
  pick(arr) { return arr[this.range(arr.length)]; }
  shuffle(arr) {
    for (let i = arr.length - 1; i > 0; i--) {
      const j = this.range(i + 1);
      const t = arr[i]; arr[i] = arr[j]; arr[j] = t;
    }
    return arr;
  }
}

// ---------------------------------------------------------------------------
// Balance table (ТЗ §2.3). S = shelves, L = depth, T = types, P = triples/type.
// N = T*P triples, items = 3N. Constraint N <= L*(S-1) guarantees at least one
// fully empty shelf (E = 3e free front slots) so the deal is always movable.
// ---------------------------------------------------------------------------
export function getSpec(level) {
  let S, L, T, P, locks = 0, goal = 0, secrets = 0, timer = 0, eBonus = 0;
  if (level <= 2)       { S = 3; L = 1; T = 2; P = 1; }                     // tutorial
  else if (level <= 5)  { S = 4; L = 1; T = 3; P = 1; }
  else if (level <= 6)  { S = 5; L = 2; T = 6; P = 1; eBonus = 1; }          // layers appear
  else if (level <= 7)  { S = 5; L = 2; T = 7; P = 1; }
  else if (level <= 9)  { S = 5; L = 2; T = 8; P = 1; }
  else if (level <= 12) { S = 6; L = 2; T = 5; P = 2; }
  else if (level <= 14) { S = 7; L = 2; T = 6; P = 2; }
  else if (level <= 19) { S = 7; L = 2; T = 6; P = 2; locks = 1; goal = 2; } // locks appear
  else if (level <= 24) { S = 8; L = 2; T = 7; P = 2; locks = 1; goal = 2; }
  else if (level <= 29) { S = 8; L = 2; T = 7; P = 2; locks = 1; goal = 2; secrets = 3; }  // secrets
  else if (level <= 34) { S = 8; L = 3; T = 8; P = 2; locks = 2; goal = 3; secrets = 4; }
  else if (level <= 39) { S = 8; L = 3; T = 7; P = 3; locks = 2; goal = 3; secrets = 5; }
  else if (level <= 44) { S = 8; L = 3; T = 6; P = 3; locks = 2; goal = 3; secrets = 5; }
  else                  { S = 8; L = 3; T = 7; P = 3; locks = 2; goal = 3; secrets = 6; }

  if (level > 50) { // gentle growth past the hand-tuned table, capped
    const extra = Math.floor((level - 50) / 8);
    const maxN = L * (S - 1);
    let N = T * P + extra;
    if (N > maxN) N = maxN;
    T = Math.min(T, N);
    while (N % T !== 0 && T > 3) T--;
    P = N / T;
    secrets = Math.min(8, secrets + Math.floor(extra / 2));
  }

  const N = T * P;
  const eMin = Math.max(1, S - N);
  const eMax = Math.floor(S - N / L);
  let e = Math.min(eMax, eMin + eBonus);
  if (e < eMin) e = eMin;
  if (e > eMax) e = eMax;

  const boss = level >= 40 && level % 5 === 0;
  if (boss) timer = 180;
  if (locks > 0 && goal === 0) goal = 2;

  return {
    id: level, shelves: S, depth: L, types: T, triplesPerType: P, triples: N,
    emptyFrontShelves: e, emptySlots: e * 3, locks, unlockGoal: goal,
    secrets, timerSec: timer, seed: (level * 7919 + 13) >>> 0,
  };
}

// ---------------------------------------------------------------------------
// Board helpers. Cell = null | { type, secret }. Row = 3 cells. Shelf = L rows.
// ---------------------------------------------------------------------------
const W = 3;
const emptyRow = () => [null, null, null];
const newBoard = (S, L) => Array.from({ length: S }, () => Array.from({ length: L }, emptyRow));
const rowFull = (r) => !!(r[0] && r[1] && r[2]);
const rowEmpty = (r) => !r[0] && !r[1] && !r[2];
const frontEmpty = (b, s) => rowEmpty(b[s][0]);
const frontFull = (b, s) => rowFull(b[s][0]);
const cloneBoard = (b) => b.map((sh) => sh.map((row) => row.map((c) => (c ? { ...c } : null))));
const rowHomogeneous = (r) => !!(r[0] && r[1] && r[2] && r[0].type === r[1].type && r[1].type === r[2].type);

// ---------------------------------------------------------------------------
// Phase 1 — backward construction
// ---------------------------------------------------------------------------
function construct(spec, rng) {
  const { shelves: S, depth: L, triples: N, emptyFrontShelves: e, types: T, triplesPerType: P } = spec;
  const board = newBoard(S, L);

  const reserved = new Set();          // last e shelves stay empty during construction
  for (let s = S - e; s < S; s++) reserved.add(s);
  const working = [];
  for (let s = 0; s < S; s++) if (!reserved.has(s)) working.push(s);

  const typeQueue = [];
  for (let t = 0; t < T; t++) for (let p = 0; p < P; p++) typeQueue.push(t);
  rng.shuffle(typeQueue);

  const b0target = N + e - S;          // exact number of layer0 -> layer1 pushes
  let b0done = 0, op1done = 0, fW = S - e;   // fW = working shelves with empty front
  const ops = [];                      // certificate, construction order
  const op1Hosts = [];

  const deeperAllFull = (s) => {
    for (let l = 1; l < L; l++) if (!rowFull(board[s][l])) return false;
    return true;
  };
  // op1 may only target a shelf whose next layer is empty, or one it would
  // COMPLETE — placing a triple in front of a partially-filled deeper stack
  // would freeze the shelf forever (no room to push it back).
  const op1Candidates = () => working.filter((s) => {
    if (!frontEmpty(board, s)) return false;
    if (L === 1) return true;
    return rowEmpty(board[s][1]) || deeperAllFull(s);
  });
  const i0Candidates = () => (L > 1 ? working.filter((s) => frontFull(board, s) && rowEmpty(board[s][1])) : []);
  const i1Candidates = () => {
    if (L < 3) return [];
    const out = [];
    for (let s = 0; s < S; s++) {
      if (frontEmpty(board, s) && rowFull(board[s][1]) && rowEmpty(board[s][2])) out.push(s);
    }
    return out;
  };

  for (let guard = 0; guard < 20000 && op1done < N; guard++) {
    const c1 = op1Candidates();
    // fW-based safety rule guarantees the exact b0 quota and fW = 0 at the end
    const safeOp1 = c1.length > 0 && typeQueue.length > 0
      && (fW >= 2 || b0done < b0target || op1done === N - 1);
    const canI0 = b0done < b0target && i0Candidates().length > 0;
    const canI1 = i1Candidates().length > 0;
    if (!safeOp1 && !canI0 && !canI1) return null;

    let choice;
    if (fW === 0) choice = 'i0';
    else if (fW === 1 && b0done >= b0target) choice = safeOp1 ? 'op1' : 'i1';
    else {
      const wOp1 = safeOp1 ? (fW >= 3 ? 0.70 : fW === 2 ? 0.55 : 0.35) : 0;
      const wI0 = canI0 ? (fW <= 1 ? 0.50 : 0.25) : 0;
      const wI1 = canI1 ? 0.20 : 0;
      const total = wOp1 + wI0 + wI1;
      if (total <= 0) return null;
      const r = rng.double() * total;
      choice = r < wOp1 ? 'op1' : r < wOp1 + wI0 ? 'i0' : 'i1';
      if (choice === 'op1' && !safeOp1) choice = canI0 ? 'i0' : 'i1';
      else if (choice === 'i0' && !canI0) choice = canI1 ? 'i1' : 'op1';
      else if (choice === 'i1' && !canI1) choice = safeOp1 ? 'op1' : 'i0';
      if (choice === 'op1' && !safeOp1) return null;
      if (choice === 'i0' && !canI0) return null;
      if (choice === 'i1' && !canI1) return null;
    }

    if (choice === 'op1') {
      if (c1.length === 0) return null;
      const shelf = rng.pick(c1);
      const type = typeQueue.pop();
      for (let c = 0; c < W; c++) board[shelf][0][c] = { type, secret: false };
      ops.push({ k: 1, s: shelf, t: type });
      op1Hosts.push(shelf);
      op1done++; fW--;
    } else if (choice === 'i0') {
      const cands = i0Candidates();
      if (cands.length === 0) return null;
      const shelf = rng.pick(cands);
      board[shelf][1] = board[shelf][0];
      board[shelf][0] = emptyRow();
      ops.push({ k: 2, s: shelf, i: 0, t: board[shelf][1][0].type });
      b0done++; fW++;
    } else {
      const cands = i1Candidates();
      if (cands.length === 0) return null;
      const shelf = rng.pick(cands);
      board[shelf][2] = board[shelf][1];
      board[shelf][1] = emptyRow();
      ops.push({ k: 2, s: shelf, i: 1, t: board[shelf][2][0].type });
    }
  }

  if (op1done < N || b0done !== b0target || fW !== 0) return null;
  for (const s of reserved) {          // reserved shelves must be completely empty
    for (let l = 0; l < L; l++) if (!rowEmpty(board[s][l])) return null;
  }
  return { board, ops, op1Hosts };
}

// ---------------------------------------------------------------------------
// Phase 2 — locked shelves (before scatter; scatter never touches them)
// ---------------------------------------------------------------------------
function assignLocks(spec, board, op1Hosts, rng) {
  const { locks, unlockGoal: goal, shelves: S, depth: L } = spec;
  if (locks <= 0) return [];
  const lastGoalHosts = new Set(op1Hosts.slice(Math.max(0, op1Hosts.length - goal)));
  const candidates = [];
  for (let s = 0; s < S; s++) {
    if (!frontFull(board, s)) continue;      // locked shelf must be full-front
    if (lastGoalHosts.has(s)) continue;      // first goal matches must live elsewhere
    candidates.push(s);
  }
  if (candidates.length < locks) return null;
  rng.shuffle(candidates);
  const locked = candidates.slice(0, locks).sort((a, b) => a - b);

  // at least `goal` types must be fully present on unlocked shelves
  const typeOnLocked = new Set();
  const typeCount = new Map();
  for (let s = 0; s < S; s++) {
    if (locked.includes(s)) {
      for (let l = 0; l < L; l++) for (const cell of board[s][l]) {
        if (cell) typeOnLocked.add(cell.type);
      }
    }
    for (let l = 0; l < L; l++) for (const cell of board[s][l]) {
      if (cell) typeCount.set(cell.type, (typeCount.get(cell.type) || 0) + 1);
    }
  }
  let complete = 0;
  for (const [t, n] of typeCount) {
    if (!typeOnLocked.has(t) && n % 3 === 0) complete++;
  }
  if (complete < goal) return null;
  return locked;
}

// ---------------------------------------------------------------------------
// Phase 3 — scatter: legal forward moves that de-group the deal
// ---------------------------------------------------------------------------
function scatter(spec, board, locked, rng) {
  const { shelves: S, depth: L, triples: N } = spec;
  const lockedSet = new Set(locked);
  const moves = [];

  // Snapshot of construction owners of every front slot. A type-T item may never
  // be moved into a slot whose construction owner also has type T (other than
  // its own slot): otherwise the certificate replay could assemble a completed
  // triple out of two different construction triples mid-undo and desync.
  const ownerType = [];
  for (let s = 0; s < S; s++) {
    ownerType.push(board[s][0].map((c) => (c ? c.type : -1)));
  }

  const frontCount = (s) => board[s][0].filter(Boolean).length;
  const emptySlotsFor = (type) => {
    const out = [];
    for (let s = 0; s < S; s++) {
      if (lockedSet.has(s)) continue;       // locked fronts are full anyway
      for (let c = 0; c < W; c++) {
        if (!board[s][0][c] && ownerType[s][c] !== type) out.push([s, c]);
      }
    }
    return out;
  };

  const moveOne = (srcS, srcC, dstS, dstC) => {
    const cell = board[srcS][0][srcC];
    board[srcS][0][srcC] = null;
    board[dstS][0][dstC] = cell;
    moves.push({ fs: srcS, fc: srcC, ts: dstS, tc: dstC });
  };

  // random moves (donors must keep at least one item — keeps fronts non-empty)
  const rounds = Math.max(6, Math.floor((N * rng.rangeBetween(1, 4)) / 2));
  for (let m = 0; m < rounds; m++) {
    const donors = [];
    for (let s = 0; s < S; s++) if (!lockedSet.has(s) && frontCount(s) >= 2) donors.push(s);
    if (donors.length === 0) break;
    const srcS = rng.pick(donors);
    const srcSlots = [];
    for (let c = 0; c < W; c++) if (board[srcS][0][c]) srcSlots.push(c);
    const srcC = rng.pick(srcSlots);
    const dests = emptySlotsFor(board[srcS][0][srcC].type);
    if (dests.length === 0) continue;
    const [dstS, dstC] = rng.pick(dests);
    moveOne(srcS, srcC, dstS, dstC);
  }

  // force-break every remaining completed triple in an unlocked front row
  for (let guard = 0; guard < 64; guard++) {
    const fullHomogeneous = [];
    for (let s = 0; s < S; s++) {
      if (!lockedSet.has(s) && rowHomogeneous(board[s][0])) fullHomogeneous.push(s);
    }
    if (fullHomogeneous.length === 0) break;
    let done = false;
    rng.shuffle(fullHomogeneous);
    for (const srcS of fullHomogeneous) {
      const srcSlots = [0, 1, 2].filter((c) => board[srcS][0][c]);
      rng.shuffle(srcSlots);
      for (const srcC of srcSlots) {
        const dests = emptySlotsFor(board[srcS][0][srcC].type);
        if (dests.length === 0) continue;
        const [dstS, dstC] = rng.pick(dests);
        moveOne(srcS, srcC, dstS, dstC);
        done = true;
        break;
      }
      if (done) break;
    }
    if (!done) return null;                 // no legal destination -> retry with a new seed
  }

  for (let s = 0; s < S; s++) {            // final safety: no unlocked pre-match
    if (!lockedSet.has(s) && rowHomogeneous(board[s][0])) return null;
  }
  return moves;
}

// ---------------------------------------------------------------------------
// Phase 4 — secret boxes (cosmetic: always revealable by tap)
// ---------------------------------------------------------------------------
function sprinkleSecrets(spec, board, rng) {
  const { secrets, shelves: S, depth: L } = spec;
  if (secrets <= 0) return;
  const cells = [];
  for (let s = 0; s < S; s++) for (let l = 0; l < L; l++) for (let c = 0; c < W; c++) {
    if (board[s][l][c]) cells.push([s, l, c]);
  }
  rng.shuffle(cells);
  for (let i = 0; i < Math.min(secrets, cells.length); i++) {
    const [s, l, c] = cells[i];
    board[s][l][c].secret = true;
  }
}

// ---------------------------------------------------------------------------
// Phase 5 — forward certificate replay (the solvability proof)
// ---------------------------------------------------------------------------
function replay(spec, deal, locked, certOps, scatterMoves) {
  const { shelves: S, depth: L, unlockGoal: goal } = spec;
  const board = cloneBoard(deal);
  const lockedSet = new Set(locked);
  let matches = 0;

  // forward op list: undo scatter first (reverse order), then construction ops
  const queue = [];
  for (let i = scatterMoves.length - 1; i >= 0; i--) {
    const mv = scatterMoves[i];
    queue.push({ k: 3, fs: mv.ts, fc: mv.tc, ts: mv.fs, tc: mv.fc, done: false });
  }
  for (let i = certOps.length - 1; i >= 0; i--) {
    queue.push({ ...certOps[i], done: false });
  }

  const emptyEverywhere = () => board.every((sh) => sh.every((row) => rowEmpty(row)));
  const layersEmptyBefore = (s, l) => {
    for (let k = 0; k < l; k++) if (!rowEmpty(board[s][k])) return false;
    return true;
  };

  const markMatchDone = (s, t) => {
    for (const op of queue) {
      if (!op.done && op.k === 1 && op.s === s && op.t === t) { op.done = true; return; }
    }
  };
  const markSlideDone = (s, i, t) => {
    for (const op of queue) {
      if (!op.done && op.k === 2 && op.s === s && op.i === i && op.t === t) { op.done = true; return; }
    }
  };

  const cascade = () => {
    for (let guard = 0; guard < 512; guard++) {
      let changed = false;
      if (matches >= goal) lockedSet.clear();
      for (let s = 0; s < S; s++) {
        if (lockedSet.has(s)) continue;
        const row = board[s][0];
        if (rowHomogeneous(row)) {
          const t = row[0].type;
          board[s][0] = emptyRow();
          matches++;
          markMatchDone(s, t);
          changed = true;
        }
      }
      if (matches >= goal) lockedSet.clear();
      for (let s = 0; s < S; s++) {
        for (let l = 0; l + 1 < L; l++) {
          if (rowEmpty(board[s][l]) && !rowEmpty(board[s][l + 1]) && layersEmptyBefore(s, l)) {
            const t = board[s][l + 1][0].type;
            board[s][l] = board[s][l + 1];
            board[s][l + 1] = emptyRow();
            markSlideDone(s, l, t);
            changed = true;
          }
        }
      }
      if (!changed) break;
    }
    if (matches >= goal) lockedSet.clear();
  };

  for (let pass = 0; pass < 256; pass++) {
    if (emptyEverywhere()) return { ok: true, matches };
    let progress = false;
    let lockBlocked = false;

    for (const op of queue) {
      if (op.done) continue;
      if (emptyEverywhere()) break;

      if (op.k === 3) { // scatter undo: move item back to its construction slot
        const cell = board[op.fs][0][op.fc];
        if (!cell) { continue; }            // item already consumed by a cascade match
        if (board[op.ts][0][op.tc]) { continue; }  // slot still occupied by a transit item — wait
        if (lockedSet.has(op.fs) || lockedSet.has(op.ts)) { lockBlocked = true; continue; }
        board[op.fs][0][op.fc] = null;
        board[op.ts][0][op.tc] = cell;
        op.done = true;
        progress = true;
        cascade();
      } else if (op.k === 1) { // reverse of op1 = match triple (s, t) in front row
        if (lockedSet.has(op.s)) { lockBlocked = true; continue; }
        const row = board[op.s][0];
        if (rowHomogeneous(row) && row[0].type === op.t) {
          board[op.s][0] = emptyRow();
          matches++;
          op.done = true;
          progress = true;
          cascade();
        } else if (row.some((c) => c && c.type === op.t)) {
          continue; // gathered partially — wait for scatter-undo / slide (earlier op)
        } else if (board[op.s].some((r) => r.some((c) => c && c.type === op.t))) {
          continue; // still behind a not-yet-executed slide
        } else {
          op.done = true; // triple already removed by a cascade — nothing to do
        }
      } else { // reverse of op2 = slide row of type t on shelf s, layer i
        if (lockedSet.has(op.s)) { lockBlocked = true; continue; }
        const l = op.i;
        if (rowEmpty(board[op.s][l]) && !rowEmpty(board[op.s][l + 1])
            && board[op.s][l + 1][0].type === op.t && layersEmptyBefore(op.s, l)) {
          board[op.s][l] = board[op.s][l + 1];
          board[op.s][l + 1] = emptyRow();
          op.done = true;
          progress = true;
          cascade();
        } else if (rowFull(board[op.s][l]) && board[op.s][l][0].type === op.t
                   && rowEmpty(board[op.s][l + 1])) {
          op.done = true; // slide already happened (cascade marked nothing — accept)
        } else if (rowFull(board[op.s][l]) && board[op.s][l][0].type === op.t
                   && rowFull(board[op.s][l + 1]) && board[op.s][l + 1][0].type === op.t) {
          op.done = true; // both layers hold the triple (P=2 same shelf) — treat as slid
        } else {
          continue; // waiting for an earlier op
        }
      }
    }

    if (emptyEverywhere()) return { ok: true, matches };
    if (!progress) {
      if (lockBlocked) continue; // nothing possible until unlock — but unlock needs matches
      break;                     // no progress and no lock excuse -> unsolvable certificate
    }
  }
  if (emptyEverywhere()) return { ok: true, matches };
  return { ok: false, reason: `not cleared (${countItems(board)} left, matches ${matches}/${goal})` };
}

function countItems(b) {
  let n = 0;
  for (const sh of b) for (const row of sh) for (const c of row) if (c) n++;
  return n;
}

// ---------------------------------------------------------------------------
// Full pipeline
// ---------------------------------------------------------------------------
export function generateLevel(level, maxAttempts = 400) {
  const spec = getSpec(level);
  for (let attempt = 0; attempt < maxAttempts; attempt++) {
    const seed = (spec.seed + attempt * 104729) >>> 0;
    const rng = new Rng(seed);
    const built = construct(spec, rng);
    if (!built) continue;
    const locked = assignLocks(spec, built.board, built.op1Hosts, rng);
    if (locked === null) continue;
    const moves = scatter(spec, built.board, locked, rng);
    if (!moves) continue;
    sprinkleSecrets(spec, built.board, rng);

    const check = replay(spec, built.board, locked, built.ops, moves);
    if (!check.ok) continue;

    const cells = [];
    for (let s = 0; s < spec.shelves; s++) {
      for (let l = 0; l < spec.depth; l++) {
        for (let c = 0; c < W; c++) {
          const cell = built.board[s][l][c];
          if (cell) cells.push({ s, l, c, t: cell.type, secret: !!cell.secret });
        }
      }
    }
    return {
      id: level, seed, attempt,
      shelves: spec.shelves, depth: spec.depth,
      types: spec.types, triplesPerType: spec.triplesPerType,
      emptySlots: spec.emptySlots,
      locked, unlockGoal: spec.unlockGoal,
      secrets: spec.secrets, timerSec: spec.timerSec,
      cells,
    };
  }
  return null;
}

/** Deterministically rebuild a stored level from its seed/attempt and verify it. */
function validateStored(lv) {
  const spec = getSpec(lv.id);
  const seed = lv.seed >>> 0;
  const rng = new Rng(seed);
  const built = construct(spec, rng);
  if (!built) return { ok: false, reason: 'construction failed on stored seed' };
  const locked = assignLocks(spec, built.board, built.op1Hosts, rng);
  if (locked === null || JSON.stringify(locked) !== JSON.stringify(lv.locked)) {
    return { ok: false, reason: 'lock mismatch vs stored level' };
  }
  const moves = scatter(spec, built.board, locked, rng);
  if (!moves) return { ok: false, reason: 'scatter failed on stored seed' };
  sprinkleSecrets(spec, built.board, rng);

  // compare with stored cells
  const builtCells = [];
  for (let s = 0; s < spec.shelves; s++) {
    for (let l = 0; l < spec.depth; l++) {
      for (let c = 0; c < W; c++) {
        const cell = built.board[s][l][c];
        if (cell) builtCells.push({ s, l, c, t: cell.type, secret: !!cell.secret });
      }
    }
  }
  const norm = (arr) => JSON.stringify([...arr].sort((a, b) => a.s - b.s || a.l - b.l || a.c - b.c));
  if (norm(builtCells) !== norm(lv.cells)) return { ok: false, reason: 'cells differ from regeneration' };

  const check = replay(spec, built.board, locked, built.ops, moves);
  if (!check.ok) return { ok: false, reason: check.reason || 'replay failed' };
  return { ok: true };
}

function writeBalance(levels) {
  const rows = levels.map((lv) => {
    const s = getSpec(lv.id);
    const lockCol = lv.locked.length ? `${lv.locked.length} (/${lv.unlockGoal})` : '—';
    return `| ${lv.id} | ${s.shelves} | ${s.depth} | ${s.types}×${s.triplesPerType} | ${s.types * s.triplesPerType * 3} | ${s.emptySlots} | ${lockCol} | ${s.secrets || '—'} | ${s.timerSec ? s.timerSec + 's' : '—'} |`;
  }).join('\n');
  const md = `# Баланс уровней «Cozy Shelf» (1–50)

Генерируется скриптом \`tools/generate_levels.mjs\`. Каждый уровень проверяется
сертификатом обратной сборки (см. docs/ARCHITECTURE.md) — все расклады гарантированно решаемы.

| Ур. | Полок | Слоёв | Типы×тройки | Предметов | Пустых ячеек | Замки (нужно троек) | Секреты | Таймер |
|----:|------:|------:|-------------|----------:|-------------:|---------------------|--------:|--------:|
${rows}

Прогрессия по ТЗ §2.3:
- **1–5** — обучение: 3–4 полки, 1 слой, без таймера.
- **6+** — 2-й и 3-й слой в глубине полок.
- **15+** — закрытые полки с замком (открываются за 2–3 тройки на других полках).
- **25+** — «Тайные коробки» со знаком вопроса.
- **40+** — на босс-уровнях (каждый 5-й) мягкий таймер 180 секунд.
`;
  mkdirSync(dirname(BALANCE_PATH), { recursive: true });
  writeFileSync(BALANCE_PATH, md);
}

function main() {
  const checkOnly = process.argv.includes('--check');

  if (checkOnly) {
    if (!existsSync(LEVELS_PATH)) { console.error('levels.json not found'); process.exit(1); }
    const data = JSON.parse(readFileSync(LEVELS_PATH, 'utf8'));
    let bad = 0;
    for (const lv of data.levels) {
      const res = validateStored(lv);
      if (!res.ok) { console.error(`level ${lv.id}: ${res.reason}`); bad++; }
    }
    console.log(bad === 0 ? `OK: ${data.levels.length} levels valid` : `FAILED: ${bad} levels`);
    process.exit(bad === 0 ? 0 : 1);
  }

  const levels = [];
  const failures = [];
  const count = 50;
  const t0 = Date.now();
  for (let i = 1; i <= count; i++) {
    const lv = generateLevel(i);
    if (!lv) { failures.push(i); continue; }
    levels.push(lv);
    process.stdout.write(`\rgenerated ${i}/${count} (${Date.now() - t0} ms)   `);
  }
  console.log('');
  if (failures.length) {
    console.error('FAILED levels:', failures.join(', '));
    process.exit(1);
  }
  mkdirSync(dirname(LEVELS_PATH), { recursive: true });
  writeFileSync(LEVELS_PATH, JSON.stringify({ version: 1, levels }) + '\n');
  console.log(`wrote ${LEVELS_PATH}`);
  writeBalance(levels);
  console.log(`wrote ${BALANCE_PATH}`);
}

export { construct, assignLocks, scatter, sprinkleSecrets, replay, Rng };

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  main();
}
