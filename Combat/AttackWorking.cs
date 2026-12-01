using Combatants;
using CoreMetrics;
using Meters;
using Rationalz;
using System.Numerics;

namespace Combat
{
    /// <summary>
    /// The arithmetic of an attack, in one place: how Precision and Evasion become a hit rate, what each quality of hit does to the power,
    /// and how a total becomes whole damage per tick. Every number it uses is in BattleTuning.
    /// </summary>
    /// <remarks>Claude written, Romaji approved after a documentation addition</remarks>
    public static class AttackWorking
    {
        /// <summary>
        /// The natural log of a fraction, taken of its top and its bottom separately and subtracted.
        /// Dividing first can lose the small part of the fraction before the log is taken.
        /// </summary>
        public static double LogOf(Rational<long> fraction)
        {
            return Math.Log((double)fraction.Numerator) - Math.Log((double)fraction.Denominator);
        }
        /// <summary>
        /// What an attack's accuracy is multiplied by for the attacker's Precision against the target's Evasion.
        /// With r = Precision ÷ Evasion, x = ln r and L = ln(AccuracyBonusMax), it is exp(x ÷ (1 + |x ÷ L|^p)^(1/p)), where p is AccuracyBonusSharpness.
        /// So it is close to r while r is close to 1, never goes past AccuracyBonusMax or below one over it, and swapping the two stats gives exactly one over it.
        /// </summary>
        /// <param name="logOfRatio">ln of Precision ÷ Evasion, already worked out as a difference of logs</param>
        public static double AccuracyBonus(double logOfRatio)
        {
            double limit = LogOf(BattleTuning.AccuracyBonusMax);
            double sharpness = RationalConversion.FromRational<double>(BattleTuning.AccuracyBonusSharpness);
            double clamped = logOfRatio / Math.Pow(1 + Math.Pow(Math.Abs(logOfRatio / limit), sharpness), 1 / sharpness);
            return Math.Exp(clamped);
        }
        /// <summary>
        /// ln of the attacker's Precision ÷ the target's Evasion, both with their buffs and debuffs applied.
        /// If the target has no Evasion, the ratio is the attacker's Precision multiplier (what its buffs come to). If the attacker has no Precision,
        /// it is one over the target's Evasion multiplier. If neither has one, it is 1.
        /// </summary>
        public static double LogOfPrecisionOverEvasion<T>(AbstractCombatant<T> attacker, AbstractCombatant<T> target) where T : INumber<T>
        {
            bool hasPrecision = attacker.ChangeableStats.TryGetValue(CombatStats.Precision, out StatModificationMeter<T>? precision);
            bool hasEvasion = target.ChangeableStats.TryGetValue(CombatStats.Evasion, out StatModificationMeter<T>? evasion);
            if (hasPrecision && hasEvasion)
            {
                return LogOf(precision!.GetModifiedStat()) - LogOf(evasion!.GetModifiedStat());
            }
            if (hasPrecision)
            {
                return LogOf(precision!.GetMultiplier());
            }
            if (hasEvasion)
            {
                return -LogOf(evasion!.GetMultiplier());
            }
            return 0;
        }
        /// <summary>
        /// The hit rate of an attack against one target: its accuracy × the accuracy bonus, kept between MinHitRate and MaxHitRate.
        /// 1 is 100%. Anything of 1 or more always hits, and what is above 1 makes Direct Hits more likely.
        /// </summary>
        /// <remarks>It is floating point, since the bonus isn't a fraction and the RNG takes a double anyway. Damage stays exact.</remarks>
        public static double HitRate<T>(AbstractCombatant<T> attacker, AbstractCombatant<T> target, Rational<long> accuracy) where T : INumber<T>
        {
            double rate = RationalConversion.FromRational<double>(accuracy) * AccuracyBonus(LogOfPrecisionOverEvasion(attacker, target));
            double lowest = RationalConversion.FromRational<double>(BattleTuning.MinHitRate);
            double highest = RationalConversion.FromRational<double>(BattleTuning.MaxHitRate);
            return Math.Clamp(rate, lowest, highest);
        }
        /// <summary>
        /// What a hit's quality multiplies the attack's power by: BarelyMultiplier for a Barely, 1 for Normal and for Direct (whose bonus is separate).
        /// </summary>
        public static Rational<long> QualityMultiplier(HitQuality quality)
        {
            return quality == HitQuality.Barely ? BattleTuning.BarelyMultiplier : Rational<long>.One;
        }
        /// <summary>
        /// The attacker's Attack with its buffs and debuffs applied. 1 for a combatant with no Attack stat, so that power alone decides.
        /// </summary>
        public static Rational<long> AttackOf<T>(AbstractCombatant<T> attacker) where T : INumber<T>
        {
            return attacker.ChangeableStats.TryGetValue(CombatStats.Attack, out StatModificationMeter<T>? attack) ? attack.GetModifiedStat() : Rational<long>.One;
        }
        /// <summary>
        /// Power × Attack × a multiplier, worked out with room to spare so that nothing overflows on the way.
        /// </summary>
        public static Rational<Int128> Total(Rational<long> power, Rational<long> attack, Rational<long> multiplier)
        {
            return RationalConversion.Widen(power) * RationalConversion.Widen(attack) * RationalConversion.Widen(multiplier);
        }
        /// <summary>
        /// Splits a total evenly over a number of ticks: the nearest whole number per tick (halves go up), and at least 1 so that an attack that lands always does something.
        /// </summary>
        /// <param name="total">The total to spread. More than 0</param>
        /// <param name="ticks">How many ticks. 1 or more</param>
        public static int PerTick(Rational<Int128> total, int ticks)
        {
            Int128 bottom = total.Denominator * ticks;
            Int128 nearest = (total.Numerator * 2 + bottom) / (bottom * 2);
            return int.CreateChecked(Int128.Max(nearest, 1));
        }
        /// <summary>
        /// Turns a time held as a fraction into the timeline's kind of number.
        /// </summary>
        public static T ToTime<T>(Rational<long> time) where T : INumber<T>
        {
            return RationalConversion.FromRational<T>(time);
        }
        /// <summary>
        /// How often a tick comes when a length of time is split into ticks. If the timeline can't hold that (it would be less than one whole unit), the whole length is one tick.
        /// </summary>
        /// <param name="duration">The length of time, already as the timeline's kind of number. More than 0</param>
        /// <param name="ticks">How many ticks were asked for. 1 or more</param>
        /// <param name="ticksUsed">How many ticks there will be: ticks, or 1 if the timeline couldn't hold the tick rate</param>
        /// <returns>How long each tick will be</returns>
        public static T TickRate<T>(T duration, int ticks, out int ticksUsed) where T : INumber<T>
        {
            T rate = duration / T.CreateChecked(ticks);
            if (rate <= T.Zero)
            {
                ticksUsed = 1;
                return duration;
            }
            ticksUsed = ticks;
            return rate;
        }
    }
}
