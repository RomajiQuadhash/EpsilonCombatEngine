using Combatants;
using Meters;
using Rationalz;
using System.Numerics;

namespace Combat
{
    /// <summary>
    /// What every action that does one thing to one target shares: damage, healing, a stat change, a status effect and so on.
    /// It happens the moment it is committed, to whoever is in its target slot then. If nobody is, it isn't allowed and does nothing.
    /// These are usually not committed on a turn directly. A BeatAction holds them until the moment an attack happens,
    /// often inside a HitEvaluatorAction that decides which of them apply.
    /// What one makes goes into the bundle of the beat that is applying it, through BaseCombat.StartEvent.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    /// <typeparam name="T">The numeric type used for the timeline inside</typeparam>
    /// <param name="CombatantUUID">The slot of the combatant doing it</param>
    /// <param name="TargetSlot">The slot of whoever it is done to. The same slot as CombatantUUID for something a combatant does to itself</param>
    public abstract record EffectAction<T>(int CombatantUUID, int TargetSlot) : Action<T>(CombatantUUID) where T : INumber<T>
    {
        /// <summary>
        /// This same effect cut down to a share of itself, for a simulation counting a chance in part. Null for an effect that is all or nothing, which is what this gives unless overridden.
        /// </summary>
        /// <param name="share">How much of it to keep. More than 0 and less than 1</param>
        public virtual EffectAction<T>? ScaledBy(Rational<long> share)
        {
            return null;
        }
        /// <summary>
        /// An amount cut down to a share of itself, for ScaledBy. The multiplying is done with room to spare and the answer brought back to a fraction of a sensible size:
        /// a share can have a denominator in the millions, and multiplying two fractions as they are can overflow or leave one too unwieldy to keep using.
        /// </summary>
        /// <param name="amount">The amount to cut down</param>
        /// <param name="share">How much of it to keep</param>
        protected static Rational<long> Scaled(Rational<long> amount, Rational<long> share)
        {
            return RationalConversion.LimitDenominator(RationalConversion.Widen(amount) * RationalConversion.Widen(share));
        }
        /// <inheritdoc/>
        protected override string? ReasonNotAllowed(AbstractCombat<T> combat, Combatant<T> combatant)
        {
            if (combat is not BaseCombat<T>)
            {
                return $"{combat.GetType().Name} isn't a kind of combat this action knows how to put events in";
            }
            if (!combat.ConvertToCombatant.TryGetValue(TargetSlot, out Combatant<T>? target) || target.HasLeft)
            {
                return $"there is nobody in slot {TargetSlot}";
            }
            return null;
        }
        /// <inheritdoc/>
        protected sealed override void CommitValidatedAction(AbstractCombat<T> combat, Combatant<T> combatant)
        {
            Apply((BaseCombat<T>)combat, combatant, combat.ConvertToCombatant[TargetSlot]);
        }
        /// <summary>
        /// Does the effect. The target is known to be there.
        /// </summary>
        /// <param name="combat">The combat. Anything made goes on its timeline through StartEvent</param>
        /// <param name="user">The combatant doing it</param>
        /// <param name="target">The combatant in the target slot</param>
        protected abstract void Apply(BaseCombat<T> combat, Combatant<T> user, Combatant<T> target);
    }
}
