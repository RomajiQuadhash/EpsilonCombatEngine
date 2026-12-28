using Combatants;
using CoreMetrics;
using Meters;
using Rationalz;
using System.Numerics;
using Timeline;
using Timeline.OkazoOptionalProperties;

namespace Combat
{
    /// <summary>
    /// Starts healing over time on the target now, spread evenly over the ticks to the nearest whole number, and at least 1 a tick.
    /// </summary>
    /// <remarks>Claude written, Romaji approved.</remarks>
    /// <typeparam name="T">The numeric type used for the timeline inside</typeparam>
    /// <param name="CombatantUUID">The slot of the combatant healing</param>
    /// <param name="TargetSlot">The slot of whoever is healed</param>
    /// <param name="Amount">How much health in total. More than 0</param>
    /// <param name="Duration">How long it takes. More than 0</param>
    /// <param name="Ticks">How many ticks it lands in. 1 or more</param>
    public sealed record HealOverTimeAction<T>(int CombatantUUID, int TargetSlot, Rational<long> Amount, T Duration, int Ticks) : EffectAction<T>(CombatantUUID, TargetSlot) where T : INumber<T>
    {
        /// <inheritdoc/>
        public override EffectAction<T>? ScaledBy(Rational<long> share)
        {
            return this with { Amount = Scaled(Amount, share) };
        }
        /// <inheritdoc/>
        protected override void Apply(BaseCombat<T> combat, Combatant<T> user, Combatant<T> target)
        {
            if (Amount.Numerator <= 0)
            {
                return;
            }
            T tickRate = AttackWorking.TickRate(Duration, Ticks, out int ticks);
            int perTick = AttackWorking.PerTick(RationalConversion.Widen(Amount), ticks);
            combat.StartEvent(new TempRMMChange<T, int>(target.HealthMeter, new ModInstance<T, int>(perTick, tickRate), T.Zero, Duration,
                PriorityRank.MeterChangePhaseStart, PriorityRank.MeterChangePhaseEnd, combat.Timeline));
        }
    }
}
