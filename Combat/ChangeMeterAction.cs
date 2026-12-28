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
    /// Adds to or takes from one of the target's meters (MP, Charge, Progression, Vibe) all at once, now. A target without that meter is left alone.
    /// To take from the user's own meter as the price of something, use SpendMeterAction, which refuses when there isn't enough.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    /// <typeparam name="T">The numeric type used for the timeline inside</typeparam>
    /// <param name="CombatantUUID">The slot of the combatant causing it</param>
    /// <param name="TargetSlot">The slot of whoever's meter changes</param>
    /// <param name="Meter">Which meter</param>
    /// <param name="Amount">How much to add. Negative to take away</param>
    public sealed record ChangeMeterAction<T>(int CombatantUUID, int TargetSlot, MeterTypes Meter, Rational<long> Amount) : EffectAction<T>(CombatantUUID, TargetSlot) where T : INumber<T>
    {
        ///<inheritdoc/>
        public override EffectAction<T>? ScaledBy(Rational<long> share)
        {
            return this with { Amount = Scaled(Amount, share) };
        }
        ///<inheritdoc/>
        protected override void Apply(BaseCombat<T> combat, Combatant<T> user, Combatant<T> target)
        {
            if (target.AdditionalMeters.TryGetValue(Meter, out IMeter<T>? meter) && CombatMeters.CreateChangeEvent(meter, Amount, combat.Timeline) is Okazo<T> change)
            {
                combat.StartEvent(change);
            }
        }
    }
}
