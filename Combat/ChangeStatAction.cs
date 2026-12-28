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
    /// Changes one of the target's stats for a length of time, starting now. A target that doesn't have the stat is left alone.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    /// <typeparam name="T">The numeric type used for the timeline inside</typeparam>
    /// <param name="CombatantUUID">The slot of the combatant causing it</param>
    /// <param name="TargetSlot">The slot of whoever's stat changes</param>
    /// <param name="Stat">Which stat</param>
    /// <param name="RatioChange">How much Ratio to add. Negative for a debuff</param>
    /// <param name="Duration">How long it stays. 0 or more</param>
    /// <param name="EndsWhenUserDown">True if it ends early when the user is knocked out or killed</param>
    public sealed record ChangeStatAction<T>(int CombatantUUID, int TargetSlot, CombatStats Stat, Rational<long> RatioChange, T Duration, bool EndsWhenUserDown = false)
        : EffectAction<T>(CombatantUUID, TargetSlot) where T : INumber<T>
    {
        ///<inheritdoc/>
        public override EffectAction<T>? ScaledBy(Rational<long> share)
        {
            return this with { RatioChange = Scaled(RatioChange, share) };
        }
        ///<inheritdoc/>
        protected override void Apply(BaseCombat<T> combat, Combatant<T> user, Combatant<T> target)
        {
            if (RatioChange.Numerator == 0 || !target.ChangeableStats.ContainsKey(Stat))
            {
                return;
            }
            TempInstantChange<T, Rational<long>> change = StatChange.Create(target, Stat, RatioChange, T.Zero, Duration, PriorityRank.MeterChangePhaseStart, PriorityRank.MeterChangePhaseEnd);
            if (EndsWhenUserDown)
            {
                user.EndWhenDown(change);
            }
            combat.StartEvent(change);
        }
    }
}
