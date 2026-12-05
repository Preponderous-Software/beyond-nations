namespace PetCore
{
    /// <summary>
    /// The one random source every client shares (SPEC section 10): mulberry32 on a 32-bit state, so
    /// a seed gives the same numbers in every language. Never use the platform's own Random for a
    /// rule that has test vectors.
    /// </summary>
#if PETCORE_PUBLIC
    public
#else
    internal
#endif
    sealed class PetRandom
    {
        private uint _state;

        public PetRandom(int seed)
        {
            _state = unchecked((uint)seed);
        }

        /// <summary>The next 32 random bits.</summary>
        public uint NextUInt()
        {
            unchecked
            {
                _state += 0x6D2B79F5u;
                uint t = _state;
                t = (t ^ (t >> 15)) * (t | 1u);
                t ^= t + (t ^ (t >> 7)) * (t | 61u);
                return t ^ (t >> 14);
            }
        }

        /// <summary>A number in [0, 1): NextUInt / 2^32.</summary>
        public double NextDouble() => NextUInt() / 4294967296.0;

        /// <summary>An integer in [0, n): floor(NextDouble * n). 0 when n is 0 or less.</summary>
        public int NextInt(int n) => n <= 0 ? 0 : (int)(NextDouble() * n);

        /// <summary>
        /// A stable number in [0, 1) from three integers, with no state (an FNV-1a style mix). Use it
        /// for "one roll per day" decisions so a reload cannot reroll.
        /// </summary>
        public static double Hash3(int a, int b, int c)
        {
            unchecked
            {
                uint h = 2166136261u;
                h = (h ^ (uint)a) * 16777619u;
                h = (h ^ (uint)b) * 16777619u;
                h = (h ^ (uint)c) * 16777619u;
                h ^= h >> 15;
                h *= 2246822519u;
                h ^= h >> 13;
                return (h & 0xFFFFFF) / (double)0x1000000;
            }
        }
    }
}
