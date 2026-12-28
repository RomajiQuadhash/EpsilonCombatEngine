using Meters;
using Rationalz;
using System.Numerics;

namespace Combat
{
    /// <summary>
    /// The RNG for a simulation. It isn't random, so that the same simulation always says the same thing:
    /// an attack with one roll to hit always hits, every hit is Normal, a range gives its middle, and a chance happens only if it is at least GuaranteedChance.
    /// A chance below that doesn't happen, but FuzzyOutcome says how much of it to count anyway, for an effect that can be applied in part.
    /// Each hit of an attack that rolls several times is a chance like any other: it lands if its hit rate is at least GuaranteedChance, and counts in part if not.
    /// Over several hits, counting each one for its share comes to what the attack is expected to do, where calling every one a hit would promise too much.
    /// The one thing that stays random is a commander making up its mind (AIDecisionMaking), which goes to the real combat's RNG.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    public class SimulationRng : ICombatRng
    {
        /// <summary>
        /// What GuaranteedChance is unless something else is given: 9/10, "pretty sure this will happen".
        /// </summary>
        public const double DefaultGuaranteedChance = 0.9;
        /// <summary>
        /// The lowest chance that a simulation counts as happening.
        /// </summary>
        public double GuaranteedChance { get; }
        /// <summary>
        /// The RNG that decisions are rolled with.
        /// </summary>
        public ICombatRng Decisions { get; }
        /// <param name="decisions">The RNG a commander's own decisions come from. Usually the real combat's</param>
        /// <param name="guaranteedChance">The lowest chance that counts as happening. More than 0 and at most 1</param>
        /// <exception cref="ArgumentOutOfRangeException">If guaranteedChance isn't more than 0 and at most 1</exception>
        public SimulationRng(ICombatRng decisions, double guaranteedChance = DefaultGuaranteedChance)
        {
            if (!(guaranteedChance > 0 && guaranteedChance <= 1))
            {
                throw new ArgumentOutOfRangeException(nameof(guaranteedChance), guaranteedChance, "The chance that counts as happening has to be more than 0 and at most 1");
            }
            //Decisions made inside a simulation of a simulation still come from the real thing
            Decisions = decisions is SimulationRng simulation ? simulation.Decisions : decisions;
            GuaranteedChance = guaranteedChance;
        }
        /// <summary>
        /// Pretends to roll a random chance (unless it is meant to make an AI decision)
        /// </summary>
        /// <param name="p"></param>
        /// <param name="reason">Why this is being rolled. Can impact what the estimations are</param>
        /// <returns></returns>
        /// <exception cref="ArgumentException"></exception>
        public bool Roll(double p, ReasonForRNG reason)
        {
            if (double.IsNaN(p))
            {
                throw new ArgumentException("A chance has to be a number", nameof(p));
            }
            return reason switch
            {
                ReasonForRNG.AIDecisionMaking => Decisions.Roll(p, reason),
                //Predictions assume an attack with one roll to hit lands. One hit of several is left to the guaranteed chance below.
                ReasonForRNG.HitRoll => p > 0,
                _ => p >= GuaranteedChance,
            };
        }
        /// <summary>
        /// For a chance that didn't count as happening: the chance itself, as the share of the effect to count anyway.
        /// That includes one hit of an attack that rolls several times. None for an attack's single roll to hit, or for a decision.
        /// </summary>
        public Rational<long> FuzzyOutcome(double p, ReasonForRNG reason)
        {
            if (reason is ReasonForRNG.AIDecisionMaking or ReasonForRNG.HitRoll || double.IsNaN(p) || p <= 0)
            {
                return Rational<long>.Zero;
            }
            return p >= 1 ? Rational<long>.One : RationalConversion.ToRational(p);
        }
        /// <summary>
        /// Picks the middle unless the reason is AIDecisionMaking
        /// </summary>
        /// <typeparam name="T">Numeric type of the range</typeparam>
        /// <param name="min"></param>
        /// <param name="max"></param>
        /// <param name="reason"></param>
        /// <returns></returns>
        /// <exception cref="ArgumentException"></exception>
        public T RandInRange<T>(T min, T max, ReasonForRNG reason) where T : INumber<T>
        {
            if (reason == ReasonForRNG.AIDecisionMaking)
            {
                return Decisions.RandInRange(min, max, reason);
            }
            if (max < min)
            {
                throw new ArgumentException($"The top of the range ({max}) is below the bottom ({min})", nameof(max));
            }
            return min + (max - min) / (T.One + T.One);
        }
        /// <summary>
        /// Always Normal.
        /// </summary>
        public HitQuality GetHitQuality(double hitRate)
        {
            return HitQuality.Normal;
        }
    }
}
