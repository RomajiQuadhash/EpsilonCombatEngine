using Rationalz;

namespace CoreMetrics
{
    /// <summary>
    /// Every number that tunes how battles feel, kept in one place so they can be adjusted together.
    /// This is an exception to the rule that the lower projects know nothing about what the higher ones do with them:
    /// it names things (Defense, speed delays) that only mean something from Meters or Combatants upward.
    /// It is here anyway, since it has to be below everything that reads it, and one file is much easier to tune than values spread over the projects.
    /// Nothing else about those concepts belongs in CoreMetrics. Only the numbers.
    /// They are exact fractions, so any value can be set: new(3, 2) is one and a half.
    /// </summary>
    /// <remarks>
    /// The design numbers come from whichever TuningValues are in use (Current), so that variants can be tried without a build for each.
    /// That is for testing only: the final version is meant to hardwire one set in.
    /// The tuning can't change while a fight is going on (see Use), so every fight is played under one set from start to end.
    /// Claude written, Romaji Approved
    /// </remarks>
    public static class BattleTuning
    {
        private static readonly object _lock = new();
        private static TuningValues _current = TuningValues.Initial;
        /// <summary>
        /// What has said it relies on the tuning staying as it is. Weak, so that something dropped without ending stops counting once it is collected.
        /// </summary>
        private static readonly List<WeakReference<IHoldsTuning>> _holders = [];
        /// <summary>
        /// The numbers in use. TuningValues.Initial unless Use changed them.
        /// </summary>
        public static TuningValues Current => _current;
        /// <summary>
        /// Puts a set of numbers in use for every fight from now on.
        /// </summary>
        /// <exception cref="ArgumentException">If the set has a number the engine can't work with. The message says which and why</exception>
        /// <exception cref="InvalidOperationException">If a fight is going on (something holding the tuning still says it is), which would then be played under two rulesets</exception>
        public static void Use(TuningValues values)
        {
            IReadOnlyList<string> problems = values.Problems();
            if (problems.Count > 0)
            {
                throw new ArgumentException($"These numbers can't be used: {string.Join("; ", problems)}", nameof(values));
            }
            lock (_lock)
            {
                if (IsHeldLocked())
                {
                    throw new InvalidOperationException("The tuning can't change while a fight is going on. End the fight first.");
                }
                _current = values;
            }
        }
        /// <summary>
        /// True while something holding the tuning says it is, so Use would refuse.
        /// </summary>
        public static bool IsHeld
        {
            get
            {
                lock (_lock)
                {
                    return IsHeldLocked();
                }
            }
        }
        /// <summary>
        /// Whether anything still holds the tuning. Clears out what no longer does on the way, so the list doesn't grow with every fight.
        /// </summary>
        private static bool IsHeldLocked()
        {
            _holders.RemoveAll(holder => !holder.TryGetTarget(out IHoldsTuning? held) || !held.IsHoldingTuning);
            return _holders.Count > 0;
        }
        /// <summary>
        /// Tells the tuning that something relies on it staying as it is, for as long as that thing's IsHoldingTuning is true.
        /// It is only held weakly, so it needn't say when it is done: once it stops holding, or is collected, it no longer counts.
        /// </summary>
        public static void Hold(IHoldsTuning holder)
        {
            lock (_lock)
            {
                //Cleared out now and then, so that many fights that are never asked about don't leave a long list behind
                if (_holders.Count >= 64)
                {
                    IsHeldLocked();
                }
                _holders.Add(new WeakReference<IHoldsTuning>(holder));
            }
        }
        /// <inheritdoc cref="TuningValues.MaxDelayMagnitude"/>
        public static Rational<long> MaxDelayMagnitude => _current.MaxDelayMagnitude;
        /// <inheritdoc cref="TuningValues.MinDefense"/>
        public static Rational<long> MinDefense => _current.MinDefense;
        /// <inheritdoc cref="TuningValues.GuardScale"/>
        public static Rational<long> GuardScale => _current.GuardScale;
        /// <inheritdoc cref="TuningValues.GuardHealDuration"/>
        public static Rational<long> GuardHealDuration => _current.GuardHealDuration;
        /// <summary>
        /// The lowest the Guard meter can go while the Guard is Broken, standing in for "negative infinity". Read by HealthMeter.
        /// A constant and not part of TuningValues, since it isn't a design number.
        /// </summary>
        public static readonly Rational<long> GuardBrokenFloor = new(-1_000_000_000, 1);
        /// <summary>
        /// How far above 0 the Guard meter has to heal for a Guard Break to end. Read by HealthMeter.
        /// Small and positive, not 0: a Guard at exactly 0 with its floor back is Staggered, and a meter that should come back to 0 can land a hair above it.
        /// A constant and not part of TuningValues, since it isn't a design number.
        /// </summary>
        public static readonly Rational<long> GuardRestoreThreshold = new(1, 1_000_000);
        /// <inheritdoc cref="TuningValues.BleedLimit"/>
        public static Rational<long> BleedLimit => _current.BleedLimit;
        /// <inheritdoc cref="TuningValues.SpilloverLeachTime"/>
        public static Rational<long> SpilloverLeachTime => _current.SpilloverLeachTime;
        /// <inheritdoc cref="TuningValues.StandardDelay"/>
        public static Rational<long> StandardDelay => _current.StandardDelay;
        /// <inheritdoc cref="TuningValues.FirstTurnDelay"/>
        public static Rational<long> FirstTurnDelay => _current.FirstTurnDelay;
        /// <inheritdoc cref="TuningValues.AccuracyBonusMax"/>
        public static Rational<long> AccuracyBonusMax => _current.AccuracyBonusMax;
        /// <inheritdoc cref="TuningValues.AccuracyBonusSharpness"/>
        public static Rational<long> AccuracyBonusSharpness => _current.AccuracyBonusSharpness;
        /// <inheritdoc cref="TuningValues.MinHitRate"/>
        public static Rational<long> MinHitRate => _current.MinHitRate;
        /// <inheritdoc cref="TuningValues.MaxHitRate"/>
        public static Rational<long> MaxHitRate => _current.MaxHitRate;
        /// <inheritdoc cref="TuningValues.BarelyMultiplier"/>
        public static Rational<long> BarelyMultiplier => _current.BarelyMultiplier;
        /// <inheritdoc cref="TuningValues.DirectBonus"/>
        public static Rational<long> DirectBonus => _current.DirectBonus;
        /// <inheritdoc cref="TuningValues.DirectBonusVariance"/>
        public static Rational<long> DirectBonusVariance => _current.DirectBonusVariance;
    }
}
