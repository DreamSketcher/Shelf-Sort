using CozyShelf.Core;

namespace CozyShelf.Generation
{
    /// <summary>
    /// Difficulty curve (ТЗ §2.3). Mirrors tools/generate_levels.mjs::getSpec.
    /// Constraint: triples N &lt;= depth * (shelves - 1) guarantees at least one
    /// fully empty shelf (3e free front slots) so every deal is movable.
    /// </summary>
    public static class LevelBalance
    {
        public static LevelSpec GetSpec(int level)
        {
            int S, L, T, P, locks = 0, goal = 0, secrets = 0, timer = 0, eBonus = 0;

            if (level <= 2) { S = 3; L = 1; T = 2; P = 1; }
            else if (level <= 5) { S = 4; L = 1; T = 3; P = 1; }
            else if (level <= 6) { S = 5; L = 2; T = 6; P = 1; eBonus = 1; }
            else if (level <= 7) { S = 5; L = 2; T = 7; P = 1; }
            else if (level <= 9) { S = 5; L = 2; T = 8; P = 1; }
            else if (level <= 12) { S = 6; L = 2; T = 5; P = 2; }
            else if (level <= 14) { S = 7; L = 2; T = 6; P = 2; }
            else if (level <= 19) { S = 7; L = 2; T = 6; P = 2; locks = 1; goal = 2; }
            else if (level <= 24) { S = 8; L = 2; T = 7; P = 2; locks = 1; goal = 2; }
            else if (level <= 29) { S = 8; L = 2; T = 7; P = 2; locks = 1; goal = 2; secrets = 3; }
            else if (level <= 34) { S = 8; L = 3; T = 8; P = 2; locks = 2; goal = 3; secrets = 4; }
            else if (level <= 39) { S = 8; L = 3; T = 7; P = 3; locks = 2; goal = 3; secrets = 5; }
            else if (level <= 44) { S = 8; L = 3; T = 6; P = 3; locks = 2; goal = 3; secrets = 5; }
            else { S = 8; L = 3; T = 7; P = 3; locks = 2; goal = 3; secrets = 6; }

            if (level > 50)
            {
                int extra = (level - 50) / 8;
                int maxN = L * (S - 1);
                int N = T * P + extra;
                if (N > maxN) N = maxN;
                if (T > N) T = N;
                while (N % T != 0 && T > 3) T--;
                P = N / T;
                int secExtra = extra / 2;
                secrets = secrets + secExtra > 8 ? 8 : secrets + secExtra;
            }

            int triples = T * P;
            int eMin = S - triples > 1 ? S - triples : 1;
            int eMax = S - triples / L;
            int e = eMin + eBonus;
            if (e > eMax) e = eMax;
            if (e < eMin) e = eMin;

            bool boss = level >= GameConfig.BossFirstLevel && level % GameConfig.BossEvery == 0;
            if (boss) timer = GameConfig.BossSeconds;
            if (locks > 0 && goal == 0) goal = 2;

            return new LevelSpec
            {
                id = level,
                shelves = S,
                depth = L,
                types = T,
                triplesPerType = P,
                emptySlots = e * 3,
                locked = System.Array.Empty<int>(),
                unlockGoal = goal,
                secrets = secrets,
                timerSec = timer,
                seed = (int)((level * 7919u + 13u) & 0x7FFFFFFF)
            };
        }

        /// <summary>Empty front shelves count derived from emptySlots (always a multiple of 3).</summary>
        public static int EmptyFrontShelves(LevelSpec spec)
        {
            int e = spec.emptySlots / 3;
            return e < 1 ? 1 : e;
        }
    }
}
