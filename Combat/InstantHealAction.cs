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
    /// Heals the target all at once, now. The amount isn't scaled by anything. A Cursed target isn't healed.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    /// <typeparam name="T">The numeric type used for the timeline inside</typeparam>
    /// <param name="CombatantUUID">The slot of the combatant healing</param>
    /// <param name="TargetSlot">The slot of whoever is healed</param>
    /// <param name="Amount">How much health. 0 or more</param>
    public sealed record InstantHealAction<T>(int CombatantUUID, int TargetSlot, int Amount) : EffectAction<T>(CombatantUUID, TargetSlot) where T : INumber<T>
    {
        /// <inheritdoc/>
        public override EffectAction<T>? ScaledBy(Rational<long> share)
        {
            return this with { Amount = RationalConversion.FromRational<int>(Scaled(new Rational<long>(Amount, 1), share)) };
        }
        /// <inheritdoc/>
        protected override void Apply(BaseCombat<T> combat, Combatant<T> user, Combatant<T> target)
        {
            if (Amount > 0)
            {
                combat.StartEvent(new InstantHealEvent<T>(target.HealthMeter, Amount, T.Zero, PriorityRank.InstantMeterChange, combat.Timeline));
            }
        }
    }
}
