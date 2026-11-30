namespace Combat
{
    /// <summary>
    /// The random number generator behind SeededCombatRng, written out here in full so that its results never depend on which version of .NET is running:
    /// the same seed gives the same numbers on every machine, for good. System.Random makes no such promise, and has changed before.
    /// The generator is xoshiro256** 1.0, by David Blackman and Sebastiano Vigna (2018). Its state is filled from the seed with SplitMix64, by Sebastiano Vigna (2015),
    /// which is what they suggest for a seed of 64 bits. Both were dedicated to the public domain by their authors. The reference versions are at https://prng.di.unimi.it/
    /// </summary>
    /// <remarks>
    /// Changing anything in NextUInt64 or in how the state is filled changes every fight that was ever recorded by its seed.
    /// The algorithm is Blackman's and Vigna's. This C# version of it is Claude written, Romaji approved
    /// </remarks>
    public sealed class Xoshiro256StarStar
    {
        private ulong _s0;
        private ulong _s1;
        private ulong _s2;
        private ulong _s3;
        /// <summary>
        /// Makes a generator from a seed. The same seed always gives the same numbers in the same order.
        /// </summary>
        /// <param name="seed">Any value at all</param>
        public Xoshiro256StarStar(ulong seed)
        {
            //SplitMix64 never gives the same value twice in a row of outputs, so the state can't come out all zero, which is the one state xoshiro can't start from
            ulong x = seed;
            _s0 = SplitMix64(ref x);
            _s1 = SplitMix64(ref x);
            _s2 = SplitMix64(ref x);
            _s3 = SplitMix64(ref x);
        }
        /// <summary>
        /// One step of SplitMix64, by Sebastiano Vigna: moves the state on and gives the next value.
        /// </summary>
        private static ulong SplitMix64(ref ulong x)
        {
            unchecked
            {
                ulong z = x += 0x9e3779b97f4a7c15UL;
                z = (z ^ (z >> 30)) * 0xbf58476d1ce4e5b9UL;
                z = (z ^ (z >> 27)) * 0x94d049bb133111ebUL;
                return z ^ (z >> 31);
            }
        }
        private static ulong RotateLeft(ulong x, int k)
        {
            return (x << k) | (x >> (64 - k));
        }
        /// <summary>
        /// The next 64 random bits. This is xoshiro256** exactly as its authors wrote it.
        /// </summary>
        public ulong NextUInt64()
        {
            unchecked
            {
                ulong result = RotateLeft(_s1 * 5, 7) * 9;
                ulong t = _s1 << 17;
                _s2 ^= _s0;
                _s3 ^= _s1;
                _s1 ^= _s2;
                _s0 ^= _s3;
                _s2 ^= t;
                _s3 = RotateLeft(_s3, 45);
                return result;
            }
        }
        /// <summary>
        /// A random number from 0 up to but not including 1, made from the top 53 bits of the next value, which is as many as a double holds exactly.
        /// </summary>
        public double NextDouble()
        {
            return (NextUInt64() >> 11) * (1.0 / (1UL << 53));
        }
        /// <summary>
        /// A random whole number from 0 up to but not including a bound, with every one of them exactly as likely as any other.
        /// </summary>
        /// <remarks>
        /// Taking a remainder alone would make the low numbers very slightly more likely whenever the bound doesn't divide 2^64.
        /// So the few values at the bottom that cause that are thrown away and rolled again. For any bound a fight would use, that almost never happens.
        /// </remarks>
        /// <param name="bound">More than 0</param>
        /// <exception cref="ArgumentOutOfRangeException">If bound is 0</exception>
        public ulong NextBelow(ulong bound)
        {
            if (bound == 0)
            {
                throw new ArgumentOutOfRangeException(nameof(bound), bound, "There are no whole numbers below 0 to pick from");
            }
            //2^64 mod bound, worked out without needing 2^64 itself
            ulong tooLow = unchecked(0UL - bound) % bound;
            while (true)
            {
                ulong value = NextUInt64();
                if (value >= tooLow)
                {
                    return value % bound;
                }
            }
        }
    }
}
