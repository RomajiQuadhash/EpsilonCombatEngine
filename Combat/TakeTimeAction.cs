using Combatants;
using System.Numerics;

namespace Combat
{
    /// <summary>
    /// Uses up the combatant's turn: it schedules the combatant's next turn for after a windup, the time what it is doing takes, and a delay.
    /// Every Option has exactly one action that schedules a turn: this, or AwaitArrivalAction, which waits on a meter. Waiting for a set time is this and nothing else.
    /// An Unaware combatant can't take it. It is still active, since it carries on with what it was doing, so this is the check that stops it starting anything new.
    /// It only works in a BaseCombat or something built on it, since that is what has a timeline to schedule on.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    /// <typeparam name="T">The numeric type used for the timeline inside</typeparam>
    /// <param name="CombatantUUID">The slot of the combatant whose turn this uses up</param>
    /// <param name="Windup">How long before what it is doing starts, at the highest speed. The combatant's speed stretches it. 0 or more</param>
    /// <param name="OwnTime">How long what it is doing takes once started, which speed doesn't change. 0 or more</param>
    /// <param name="DelayAfter">How long after that until its next turn, at the highest speed. The combatant's speed stretches it. 0 or more</param>
    public sealed record TakeTimeAction<T>(int CombatantUUID, T Windup, T OwnTime, T DelayAfter) : Action<T>(CombatantUUID) where T : INumber<T>
    {
        /// <inheritdoc/>
        protected override string? ReasonNotAllowed(AbstractCombat<T> combat, Combatant<T> combatant)
        {
            if (combat is not BaseCombat<T>)
            {
                return $"{combat.GetType().Name} isn't a kind of combat this action knows how to schedule a turn in";
            }
            if (T.IsNegative(Windup) || T.IsNegative(OwnTime) || T.IsNegative(DelayAfter))
            {
                return "a length of time can't be negative";
            }
            if (combatant.HasStatus(StatusEffects.Unaware))
            {
                return "it is Unaware, so it can't start anything new";
            }
            if (combatant.TurnCard is not null)
            {
                return "it already has its next turn scheduled";
            }
            return null;
        }
        /// <inheritdoc/>
        protected override void CommitValidatedAction(AbstractCombat<T> combat, Combatant<T> combatant)
        {
            ((BaseCombat<T>)combat).ScheduleTurn(combatant, Windup, OwnTime, DelayAfter);
        }
    }
}
