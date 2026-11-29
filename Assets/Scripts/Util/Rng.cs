using System.Collections.Generic;

namespace CozyShelf.Util
{
    /// <summary>
    /// Deterministic RNG (mulberry32). Must stay bit-compatible with
    /// tools/generate_levels.mjs so level seeds reproduce the same deals.
    /// </summary>
    public sealed class Rng
    {
        private uint _state;

        public Rng(int seed)
        {
            _state = (uint)seed;
            if (_state == 0) _state = 0x9E3779B9u;
        }

        public uint NextUInt()
        {
            _state = _state + 0x6D2B79F5u;
            uint t = _state;
            t = (t ^ (t >> 15)) * (t | 1u);
            t ^= t + ((t ^ (t >> 7)) * (t | 61u));
            return t ^ (t >> 14);
        }

        public double NextDouble()
        {
            return NextUInt() / 4294967296.0;
        }

        public int Range(int maxExclusive)
        {
            if (maxExclusive <= 0) return 0;
            int v = (int)(NextDouble() * maxExclusive);
            return v >= maxExclusive ? maxExclusive - 1 : v;
        }

        public int Range(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive) return minInclusive;
            return minInclusive + Range(maxExclusive - minInclusive);
        }

        public T Pick<T>(IList<T> list)
        {
            return list[Range(list.Count)];
        }

        public void Shuffle<T>(IList<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Range(i + 1);
                T tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
        }
    }
}
