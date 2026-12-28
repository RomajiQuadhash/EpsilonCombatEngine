using CoreMetrics;
using System.Numerics;
using Timeline;
using Timeline.OkazoOptionalProperties;

namespace Combatants
{
    /// <summary>
    /// The card for a combatant's next turn. Its face is the combatant. It can be held, and its time is set again when the combatant's attack ends
    /// (see TurnRetimeCard), so until then where it sits on the timeline is an estimate.
    /// Nothing listens to it when it is made. The combatant that makes one for itself listens to it then.
    /// </summary>
    /// <remarks>Claude written, Romaji approved after using underscore to mark an unused parameter</remarks>
    /// <typeparam name="T">The numeric type used for the timeline</typeparam>
    public class TurnCard<T> : AbstractTurnCard<T, AbstractCombatant<T>>, IOkTiebreaker<T> where T : INumber<T>
    {
        /// <summary>
        /// The combatant whose turn this is.
        /// </summary>
        public AbstractCombatant<T> Combatant => Face!;
        /// <param name="combatant">The combatant whose turn this is</param>
        /// <param name="timeToEvent">How long from now until the turn</param>
        /// <param name="priority">Either ReturnAIControl or ReturnPlayerControl</param>
        /// <param name="owningTimeline">The timeline this is for. Must be the combatant's</param>
        /// <exception cref="ArgumentException">If the priority is neither of those two</exception>
        public TurnCard(AbstractCombatant<T> combatant, T timeToEvent, PriorityRank priority, Timeline<T> owningTimeline) : base(timeToEvent, owningTimeline, priority)
        {
            Priority = priority; //Through the setter, which refuses anything but the two priorities a turn can have
            Face = combatant;
        }
        /// <summary>
        /// Puts turns that come at the same moment with the same priority in order of their combatants' UUIDs, lowest first.
        /// Without this the order fell to the cards' own UUIDs, which are different every time a fight is run,
        /// so the same fight could go differently just because of who was asked first.
        /// </summary>
        /// <param name="other">Another event at the same time and priority</param>
        /// <returns>Negative if this should come before other, 0 if this can't say, positive if it should come after</returns>
        public new int Tiebreaker(Okazo<T> other)
        {
            return other is TurnCard<T> otherTurn ? Combatant.UUID.CompareTo(otherTurn.Combatant.UUID) : 0;
        }
        /// <summary>
        /// Makes a turn card copy with the face replaced later.
        /// </summary>
        /// <param name="timeToEvent"></param>
        /// <param name="owningTimeline"></param>
        /// <returns></returns>
        protected override BaseCard<T> CreateEmptyForClone(T timeToEvent, Timeline<T> owningTimeline)
        {
            //There is no clone context here, so this starts with the original's combatant. Copying the face swaps it for the clone's.
            return new TurnCard<T>(Combatant, timeToEvent, Priority!.Value, owningTimeline);
        }
    }
}
