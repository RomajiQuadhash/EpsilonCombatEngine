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
    /// Starts a bleed on the target now: damage over time that also lets the target's health go below 0 while it lasts. The amounts are worked out as for DamageOverTimeAction.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    /// <typeparam name="T">The numeric type used for the timeline inside</typeparam>
    /// <param name="CombatantUUID">The slot of the combatant causing it</param>
    /// <param name="TargetSlot">The slot of whoever bleeds</param>
    /// <param name="Power">How strong it is</param>
    /// <param name="Duration">How long the bleed lasts. More than 0</param>
    /// <param name="Ticks">How many ticks the damage lands in. 1 or more</param>
    public sealed record BleedAction<T>(int CombatantUUID, int TargetSlot, Rational<long> Power, T Duration, int Ticks) : EffectAction<T>(CombatantUUID, TargetSlot) where T : INumber<T>
    {
        /// <summary>
        /// Reduces the power by a rational fraction
        /// </summary>
        /// <param name="share">The fraction of the whole power</param>
        /// <returns>This record with the power scaled by Share</returns>
        public override EffectAction<T>? ScaledBy(Rational<long> share)
        {
            return this with { Power = Scaled(Power, share) };
        }
        ///<inheritdoc/>
        protected override void Apply(BaseCombat<T> combat, Combatant<T> user, Combatant<T> target)
        {
            T tickRate = AttackWorking.TickRate(Duration, Ticks, out int ticks);
            int perTick = AttackWorking.PerTick(AttackWorking.Total(Power, AttackWorking.AttackOf(user), Rational<long>.One), ticks);
            combat.StartEvent(user.CreateBleed(target, new ModInstance<T, int>(perTick, tickRate), T.Zero, Duration));
        }
    }
}
