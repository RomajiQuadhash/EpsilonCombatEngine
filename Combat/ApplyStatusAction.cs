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
    /// Puts a status effect on the target for a length of time, starting now, owned by the user. It is all or nothing, so a simulation counting a chance in part leaves it out.
    /// </summary>
    /// <remarks>Claude written, Romaji </remarks>
    /// <typeparam name="T">The numeric type used for the timeline inside</typeparam>
    /// <param name="CombatantUUID">The slot of the combatant causing it, which owns the status</param>
    /// <param name="TargetSlot">The slot of whoever gets the status</param>
    /// <param name="Status">Which status</param>
    /// <param name="Duration">How long it stays. 0 or more</param>
    /// <param name="EndsWhenUserDown">True if it ends early when the user is knocked out or killed</param>
    public sealed record ApplyStatusAction<T>(int CombatantUUID, int TargetSlot, StatusEffects Status, T Duration, bool EndsWhenUserDown = false)
        : EffectAction<T>(CombatantUUID, TargetSlot) where T : INumber<T>
    {
        /// <inheritdoc/>
        protected override void Apply(BaseCombat<T> combat, Combatant<T> user, Combatant<T> target)
        {
            StatusCard<T> card = new(target, Status, user, T.Zero, Duration, PriorityRank.StatusEffectStart, PriorityRank.StatusEffectEnd, combat.Timeline);
            if (EndsWhenUserDown)
            {
                user.EndWhenDown(card);
            }
            combat.StartEvent(card);
        }
    }
}
