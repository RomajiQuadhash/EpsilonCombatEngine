using Combatants;
using Meters;
using Rationalz;
using System.Numerics;
using Timeline;
using Timeline.OkazoOptionalProperties;

namespace Combat
{
    /// <summary>
    /// Makes and uses the meters a combatant only holds: MP, Charge, Progression and Vibe. Combat is what knows what they are for.
    /// MP and Charge build up over time and are taken from all at once. Progression only moves when something adds to it. Vibe runs from full Rage to full Focus.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    public static class CombatMeters
    {
        /// <summary>
        /// Vibe at full Rage.
        /// </summary>
        public const double FullRage = -1;
        /// <summary>
        /// Vibe at full Focus.
        /// </summary>
        public const double FullFocus = 1;
        /// <summary>
        /// Makes a meter that rises by itself and is spent all at once: MP, or Charge.
        /// </summary>
        /// <param name="timeline">The combat's timeline</param>
        /// <param name="initial">How much there is to begin with</param>
        /// <param name="max">The most it can hold</param>
        /// <param name="gain">How much it gains each time. 0 for one that doesn't rise by itself</param>
        /// <param name="every">How often it gains that. More than 0 if gain is more than 0</param>
        public static LinearDiscreteMeter<T, int> CreateRisingMeter<T>(Timeline<T> timeline, int initial, int max, int gain, T every) where T : INumber<T>
        {
            LinearDiscreteMeter<T, int> meter = new(timeline, initial, 0, max);
            if (gain > 0)
            {
                meter.SetDerivative(gain, every, out _);
            }
            return meter;
        }
        /// <summary>
        /// Makes a Progression meter: whole numbers from 0, moved only by what adds to it.
        /// </summary>
        /// <param name="timeline">The combat's timeline</param>
        /// <param name="initial">Where it starts</param>
        /// <param name="max">The most it can reach</param>
        public static LinearDiscreteMeter<T, int> CreateProgression<T>(Timeline<T> timeline, int initial, int max) where T : INumber<T>
        {
            return new LinearDiscreteMeter<T, int>(timeline, initial, 0, max);
        }
        /// <summary>
        /// Makes a Vibe meter, from FullRage (-1) to FullFocus (1).
        /// </summary>
        /// <param name="timeline">The combat's timeline</param>
        /// <param name="initial">Where it starts. 0 is neither</param>
        public static LinearContinuousMeter<T, double> CreateVibe<T>(Timeline<T> timeline, double initial) where T : INumber<T>
        {
            return new LinearContinuousMeter<T, double>(timeline, initial, FullRage, FullFocus);
        }
        /// <summary>
        /// What a meter holds right now, as a fraction, whichever kind of number it counts in. Null for a kind of meter this doesn't know how to read.
        /// </summary>
        public static Rational<long>? ValueOf<T>(IMeter<T> meter) where T : INumber<T>
        {
            return meter switch
            {
                AbstractMeter<T, int> whole => new Rational<long>(whole.CurrentValue, 1),
                AbstractMeter<T, double> floating => RationalConversion.ToRational(floating.CurrentValue),
                AbstractMeter<T, Rational<long>> exact => exact.CurrentValue,
                _ => null,
            };
        }
        /// <summary>
        /// Changes a meter by an amount right now. A whole-number meter gets the amount with any part less than 1 dropped.
        /// </summary>
        /// <returns>True if the meter is a kind this knows how to change</returns>
        public static bool ChangeNow<T>(IMeter<T> meter, Rational<long> amount) where T : INumber<T>
        {
            switch (meter)
            {
                case InstantChangeMeter<T, int> whole:
                    whole.AddInstantChange(RationalConversion.FromRational<int>(amount));
                    return true;
                case InstantChangeMeter<T, double> floating:
                    floating.AddInstantChange(RationalConversion.FromRational<double>(amount));
                    return true;
                case InstantChangeMeter<T, Rational<long>> exact:
                    exact.AddInstantChange(amount);
                    return true;
                default:
                    return false;
            }
        }
        /// <summary>
        /// Makes the event that changes a meter by an amount all at once, to occur right now. Null for a kind of meter this doesn't know how to change.
        /// </summary>
        /// <remarks>Like other events, it isn't put on the timeline.</remarks>
        public static Okazo<T>? CreateChangeEvent<T>(IMeter<T> meter, Rational<long> amount, Timeline<T> timeline) where T : INumber<T>
        {
            return meter switch
            {
                InstantChangeMeter<T, int> whole => new InstantChangeEvent<T, int>(whole, RationalConversion.FromRational<int>(amount), T.Zero, PriorityRank.InstantMeterChange, timeline),
                InstantChangeMeter<T, double> floating => new InstantChangeEvent<T, double>(floating, RationalConversion.FromRational<double>(amount), T.Zero, PriorityRank.InstantMeterChange, timeline),
                InstantChangeMeter<T, Rational<long>> exact => new InstantChangeEvent<T, Rational<long>>(exact, amount, T.Zero, PriorityRank.InstantMeterChange, timeline),
                _ => null,
            };
        }
        /// <summary>
        /// Says why a combatant can't pay an action's costs or doesn't meet its requirements, if it can't.
        /// Silence means no MP can be used, so a Silenced combatant can't take anything with an MP cost.
        /// Nothing is taken or changed: this only looks. Costs are checked first, in the order given, then requirements, and the first thing wrong is the one reported.
        /// </summary>
        /// <typeparam name="T">The numeric type used for the timeline</typeparam>
        /// <param name="combatant">The combatant whose own meters are looked at</param>
        /// <param name="costs">
        /// What would be taken: for each, the combatant has to have that meter with at least that much in it. A cost of 0 or less is passed over.
        /// Each cost is checked by itself against what the meter holds now, so two costs on the same meter are not added together. Null for none
        /// </param>
        /// <param name="requirements">
        /// Ranges its meters have to be inside: for each, the combatant has to have that meter, at or above the Min if there is one and at or below the Max if there is one.
        /// Null for none
        /// </param>
        /// <returns>Null if it can pay and meets every requirement. Otherwise the reason, worded to follow "it can't, because"</returns>
        public static string? ReasonCannotAfford<T>(Combatant<T> combatant, IReadOnlyList<MeterCost>? costs, IReadOnlyList<MeterRange>? requirements) where T : INumber<T>
        {
            IDictionary<MeterTypes, IMeter<T>> meters = combatant.AdditionalMeters;
            foreach (MeterCost cost in costs ?? [])
            {
                if (cost.Amount <= 0)
                {
                    continue;
                }
                if (cost.Meter == MeterTypes.MP && combatant.HasStatus(StatusEffects.Silence))
                {
                    return "it is Silenced, so it can't use MP";
                }
                if (!meters.TryGetValue(cost.Meter, out IMeter<T>? meter) || ValueOf(meter) is not Rational<long> has)
                {
                    return $"it has no {cost.Meter}";
                }
                if (RationalConversion.Compare(has, new Rational<long>(cost.Amount, 1)) < 0)
                {
                    return $"it needs {cost.Amount} {cost.Meter} and has {has}";
                }
            }
            foreach (MeterRange range in requirements ?? [])
            {
                if (!meters.TryGetValue(range.Meter, out IMeter<T>? meter) || ValueOf(meter) is not Rational<long> value)
                {
                    return $"it has no {range.Meter}";
                }
                if (range.Min is Rational<long> min && RationalConversion.Compare(value, min) < 0)
                {
                    return $"its {range.Meter} is {value}, below the {min} this needs";
                }
                if (range.Max is Rational<long> max && RationalConversion.Compare(value, max) > 0)
                {
                    return $"its {range.Meter} is {value}, above the {max} this allows";
                }
            }
            return null;
        }
        /// <summary>
        /// Takes an action's costs from a combatant's meters. Call ReasonCannotAfford first: this doesn't check anything.
        /// </summary>
        /// <typeparam name="T">The numeric type used for the timeline</typeparam>
        /// <param name="combatant">The combatant paying</param>
        /// <param name="costs">What to take. A cost of 0 or less, or one on a meter the combatant doesn't have, is passed over. Null for none</param>
        public static void Pay<T>(Combatant<T> combatant, IReadOnlyList<MeterCost>? costs) where T : INumber<T>
        {
            IDictionary<MeterTypes, IMeter<T>> meters = combatant.AdditionalMeters;
            foreach (MeterCost cost in costs ?? [])
            {
                if (cost.Amount > 0 && meters.TryGetValue(cost.Meter, out IMeter<T>? meter))
                {
                    ChangeNow(meter, new Rational<long>(-cost.Amount, 1));
                }
            }
        }
    }
}
