using System;
using System.Collections.Generic;

namespace CozyShelf.Core
{
    /// <summary>Parameters of one level (also the JSON schema for levels.json).</summary>
    [Serializable]
    public sealed class LevelSpec
    {
        public int id;
        public int seed;
        public int attempt;
        public int shelves;
        public int depth;
        public int types;
        public int triplesPerType;
        public int emptySlots;
        public int[] locked = Array.Empty<int>();
        public int unlockGoal;
        public int secrets;
        public int timerSec;

        public int Triples => types * triplesPerType;

        public LevelSpec Clone()
        {
            return (LevelSpec)MemberwiseClone();
        }
    }

    /// <summary>Entry of levels.json: spec + the validated concrete deal.</summary>
    [Serializable]
    public sealed class LevelDto
    {
        public int id;
        public int seed;
        public int attempt;
        public int shelves;
        public int depth;
        public int types;
        public int triplesPerType;
        public int emptySlots;
        public int[] locked = Array.Empty<int>();
        public int unlockGoal;
        public int secrets;
        public int timerSec;
        public CellDto[] cells = Array.Empty<CellDto>();

        public LevelSpec ToSpec()
        {
            return new LevelSpec
            {
                id = id, seed = seed, attempt = attempt,
                shelves = shelves, depth = depth, types = types,
                triplesPerType = triplesPerType, emptySlots = emptySlots,
                locked = locked ?? Array.Empty<int>(), unlockGoal = unlockGoal,
                secrets = secrets, timerSec = timerSec
            };
        }
    }

    [Serializable]
    public sealed class CellDto
    {
        public int s;
        public int l;
        public int c;
        public int t;
        public bool secret;
    }

    [Serializable]
    public sealed class LevelsFileDto
    {
        public int version;
        public LevelDto[] levels = Array.Empty<LevelDto>();
    }

    /// <summary>Resolved level ready to be turned into a LevelModel.</summary>
    public sealed class ResolvedLevel
    {
        public LevelSpec Spec;
        public List<int[]> Cells;   // [shelf, layer, slot, type, secret]
        public int[] Locked;
    }
}
