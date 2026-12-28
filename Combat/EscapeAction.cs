using Combatants;
using System.Numerics;
using Timeline;

namespace Combat
{
    /// <summary>
    /// Tries to escape from the fight. After the windup, if the combatant is still able to act, the fight ends with Escape. If it isn't, nothing happens.
    /// It doesn't use up the turn by itself: an Option to escape is this and a TakeTimeAction.
    /// Only allowed in a Combat that lets the combatant's side escape: PlayersCanEscape or EnemiesCanEscape.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    /// <typeparam name="T">The numeric type used for the timeline inside</typeparam>
    /// <param name="CombatantUUID">The slot of the combatant escaping</param>
    /// <param name="Windup">How long before the escape happens, at the highest speed. The combatant's speed stretches it. 0 or more</param>
    public sealed record EscapeAction<T>(int CombatantUUID, T Windup) : Action<T>(CombatantUUID) where T : INumber<T>
    {
        /// <summary>
        /// Notes if this is an illegal combat to escape from for this combatant and this time
        /// </summary>
        /// <param name="combat"></param>
        /// <param name="combatant"></param>
        /// <returns></returns>
        protected override string? ReasonNotAllowed(AbstractCombat<T> combat, Combatant<T> combatant)
        {
            if (combat is not Combat<T> withEndings)
            {
                return $"{combat.GetType().Name} isn't a kind of combat that can be escaped from";
            }
            if (!withEndings.CanEscape(combatant))
            {
                return "its side isn't allowed to escape from this fight";
            }
            if (T.IsNegative(Windup))
            {
                return "a length of time can't be negative";
            }
            return null;
        }
        /// <inheritdoc/>
        protected override void CommitValidatedAction(AbstractCombat<T> combat, Combatant<T> combatant)
        {
            Combat<T> withEndings = (Combat<T>)combat;
            withEndings.AddToTimeline(withEndings.CreateFightEndCard(TerminationType.Escape, combatant.SpeedAdjusted(Windup), combatant.UUID));
        }
    }
}
