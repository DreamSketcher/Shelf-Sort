using System.Collections.Generic;
using CozyShelf.Core;
using UnityEngine;

namespace CozyShelf.Generation
{
    /// <summary>
    /// Loads levels from Resources/Levels/levels.json (ТЗ §7). Levels missing
    /// from the file are generated on device by the same reverse-assembly
    /// generator and validated by the certificate replay before use.
    /// </summary>
    public static class LevelDatabase
    {
        private static LevelsFileDto _file;
        private static bool _loaded;

        public static LevelsFileDto File
        {
            get
            {
                if (!_loaded) Load();
                return _file;
            }
        }

        private static void Load()
        {
            _loaded = true;
            _file = null;
            TextAsset asset = Resources.Load<TextAsset>("Levels/levels");
            if (asset != null)
            {
                try
                {
                    _file = JsonUtility.FromJson<LevelsFileDto>(asset.text);
                }
                catch (System.Exception e)
                {
                    Debug.LogWarning("levels.json parse failed: " + e.Message);
                }
            }
            if (_file == null) _file = new LevelsFileDto();
        }

        /// <summary>Clears the cache (editor tooling).</summary>
        public static void Reset()
        {
            _loaded = false;
            _file = null;
        }

        public static LevelDto FindDto(int level)
        {
            LevelsFileDto file = File;
            if (file.levels == null) return null;
            for (int i = 0; i < file.levels.Length; i++)
                if (file.levels[i].id == level) return file.levels[i];
            return null;
        }

        public static ResolvedLevel Get(int level)
        {
            LevelDto dto = FindDto(level);
            if (dto == null)
            {
                dto = LevelGenerator.GenerateForLevel(level);
                if (dto == null)
                {
                    // last resort: extremely unlucky RNG — fall back to a fresh spec attempt loop
                    dto = LevelGenerator.Generate(LevelBalance.GetSpec(level), 4000);
                }
                if (dto == null)
                {
                    Debug.LogError("Level generation failed for level " + level);
                    dto = FallbackDto(level);
                }
            }
            return ToResolved(dto);
        }

        public static ResolvedLevel ToResolved(LevelDto dto)
        {
            var cells = new List<int[]>();
            if (dto.cells != null)
                foreach (CellDto c in dto.cells)
                    cells.Add(new[] { c.s, c.l, c.c, c.t, c.secret ? 1 : 0 });
            return new ResolvedLevel
            {
                Spec = dto.ToSpec(),
                Cells = cells,
                Locked = dto.locked ?? new int[0]
            };
        }

        /// <summary>Guaranteed-deal fallback: 3 shelves, 2 types, one empty shelf.</summary>
        private static LevelDto FallbackDto(int level)
        {
            return new LevelDto
            {
                id = level, seed = 1, attempt = 0,
                shelves = 3, depth = 1, types = 2, triplesPerType = 1,
                emptySlots = 3, locked = new int[0], unlockGoal = 0,
                secrets = 0, timerSec = 0,
                cells = new[]
                {
                    new CellDto { s = 0, l = 0, c = 0, t = 0 },
                    new CellDto { s = 0, l = 0, c = 1, t = 1 },
                    new CellDto { s = 0, l = 0, c = 2, t = 0 },
                    new CellDto { s = 1, l = 0, c = 0, t = 1 },
                    new CellDto { s = 1, l = 0, c = 1, t = 0 },
                    new CellDto { s = 1, l = 0, c = 2, t = 1 }
                }
            };
        }

        public static LevelModel BuildModel(ResolvedLevel level)
        {
            return LevelModel.FromCells(
                level.Spec.shelves, level.Spec.depth, level.Spec.types,
                level.Cells, level.Locked, level.Spec.unlockGoal);
        }
    }
}
