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
    /// Deals damage to the target all at once, now. Power × the user's Attack as it is right now is the amount before Defense. The Guard has no say in it and isn't chipped.
    /// A Nullified user's instant damage deals nothing.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    /// <typeparam name="T">The numeric type used for the timeline inside</typeparam>
    /// <param name="CombatantUUID">The slot of the combatant dealing it</param>
    /// <param name="TargetSlot">The slot of whoever it is dealt to</param>
    /// <param name="Power">How strong it is</param>
    /// <param name="Variance">
    /// How far the amount can vary either way, as a share of itself: a tenth means between 90% and 110%. 0 for none.
    /// This is rolled as bonus damage, and is what a Direct Hit's bonus uses. Nothing else in damage is random
    /// </param>
    public sealed record InstantDamageAction<T>(int CombatantUUID, int TargetSlot, Rational<long> Power, Rational<long> Variance = default) : EffectAction<T>(CombatantUUID, TargetSlot) where T : INumber<T>
    {
        /// <inheritdoc/>
        public override EffectAction<T>? ScaledBy(Rational<long> share)
        {
            return this with { Power = Scaled(Power, share) };
        }
        /// <inheritdoc/>
        protected override void Apply(BaseCombat<T> combat, Combatant<T> user, Combatant<T> target)
        {
            if (user.HasStatus(StatusEffects.Nullified))
            {
                return;
            }
            Rational<Int128> amount = AttackWorking.Total(Power, AttackWorking.AttackOf(user), Rational<long>.One);
            //A Variance that was never given is an empty fraction, nothing over nothing, which counts as none
            if (Variance.Denominator != 0 && Variance.Numerator > 0)
            {
                //Rolled in thousandths, so that the answer is an exact fraction whatever kind of number the RNG is happiest with
                int spread = RationalConversion.FromRational<int>(Variance * new Rational<long>(1000, 1));
                int rolled = combat.SharedRng.RandInRange(1000 - spread, 1000 + spread, ReasonForRNG.BonusDamage);
                amount *= new Rational<Int128>(rolled, 1000);
            }
            if (amount.Numerator <= 0)
            {
                return;
            }
            combat.StartEvent(new InstantDamageEvent<T>(target.HealthMeter, RationalConversion.LimitDenominator(amount), T.Zero, PriorityRank.InstantDamage, combat.Timeline));
        }
    }
}
