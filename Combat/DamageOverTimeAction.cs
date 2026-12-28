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
    /// Starts damage over time on the target now: a damage phase, dealt by the user. Power × the user's Attack as it is right now is the total before Defense,
    /// spread evenly over the ticks to the nearest whole number, and at least 1 a tick. The target's health meter does the rest: it divides by Defense and Guard and chips the Guard.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    /// <typeparam name="T">The numeric type used for the timeline inside</typeparam>
    /// <param name="CombatantUUID">The slot of the combatant dealing it</param>
    /// <param name="TargetSlot">The slot of whoever it is dealt to</param>
    /// <param name="Power">How strong it is. With Attack equal to Defense and no Guard, this is the health it takes in total</param>
    /// <param name="Duration">How long the damage keeps coming. More than 0</param>
    /// <param name="Ticks">How many ticks it lands in. 1 or more, and the duration has to divide into them on a whole-number timeline</param>
    public sealed record DamageOverTimeAction<T>(int CombatantUUID, int TargetSlot, Rational<long> Power, T Duration, int Ticks) : EffectAction<T>(CombatantUUID, TargetSlot) where T : INumber<T>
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
            combat.StartEvent(user.CreateDamagePhase(target.HealthMeter, new ModInstance<T, int>(perTick, tickRate), T.Zero, Duration, PriorityRank.DamagePhaseStart, PriorityRank.DamagePhaseEnd));
        }
    }
}
