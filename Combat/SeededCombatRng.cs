using Rationalz;
using System.Numerics;

namespace Combat
{
    /// <summary>
    /// The RNG for a real combat. Everything it gives is really random, but it all comes from one seed,
    /// so a combat made again with the same seed and given the same choices goes the same way.
    /// The numbers come from Xoshiro256StarStar, which is written out in this project and not taken from .NET,
    /// so a seed keeps meaning the same fight whatever version of .NET it is run on.
    /// </summary>
    /// <remarks>Claude written, Romaji approved after formatting changes.</remarks>
    /// <param name="seed">What every result comes from. The same seed gives the same results in the same order</param>
    public class SeededCombatRng(ulong seed) : ICombatRng
    {
        private readonly Xoshiro256StarStar _random = new(unchecked((uint)seed));
        /// <summary>
        /// The seed this was made with.
        /// </summary>
        public ulong Seed { get; } = seed;

        /// <summary>
        /// Makes one with a seed nobody chose. This is the one place .NET's own randomness is used, and only to pick the seed, which Seed then says.
        /// </summary>
        public SeededCombatRng() : this((ulong)Random.Shared.NextInt64())
        {
        }
        /// <inheritdoc/>
        public bool Roll(double p, ReasonForRNG reason)
        {
            if (double.IsNaN(p))
            {
                throw new ArgumentException("A chance has to be a number", nameof(p));
            }
            if (p >= 1)
            {
                return true;
            }
            if (p <= 0)
            {
                return false;
            }
            return _random.NextDouble() < p;
        }
        /// <summary>
        /// Always none of it: in a real combat a roll that failed, failed.
        /// </summary>
        public Rational<long> FuzzyOutcome(double p, ReasonForRNG reason)
        {
            return Rational<long>.Zero;
        }
        /// <inheritdoc/>
        public T RandInRange<T>(T min, T max, ReasonForRNG reason) where T : INumber<T>
        {
            if (max < min)
            {
                throw new ArgumentException($"The top of the range ({max}) is below the bottom ({min})", nameof(max));
            }
            if (T.One / (T.One + T.One) == T.Zero)
            {
                //A whole-number type. Both ends can come up.
                long low = long.CreateChecked(min);
                long high = long.CreateChecked(max);
                ulong span = unchecked((ulong)(high - low)) + 1;
                //A span of 0 here means every 64 bit value is in range, which the count of them overflowed
                ulong picked = span == 0 ? _random.NextUInt64() : _random.NextBelow(span);
                return T.CreateChecked(unchecked(low + (long)picked));
            }
            double bottom = double.CreateChecked(min);
            double top = double.CreateChecked(max);
            return T.CreateChecked(bottom + (top - bottom) * _random.NextDouble());
        }
        /// <inheritdoc/>
        public HitQuality GetHitQuality(double hitRate)
        {
            double half = hitRate / 2;
            bool first = Roll(half, ReasonForRNG.HitRoll);
            bool second = Roll(half, ReasonForRNG.HitRoll);
            if (first && second)
            {
                return HitQuality.Direct;
            }
            return first || second ? HitQuality.Normal : HitQuality.Barely;
        }
    }
}
