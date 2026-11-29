using CoreMetrics;
using System.Numerics;
using Timeline;
using Timeline.OkazoOptionalProperties;

namespace Combatants
{
    /// <summary>
    /// The card for a combatant's next turn. Its face is the combatant. It can be held, and its time is set again when the combatant's attack ends
    /// (see TurnRetimeCard), so until then where it sits on the timeline is an estimate.
    /// It tells its combatant when it occurs (through OnOccur), as well as whoever else is listening.
    /// </summary>
    /// <remarks>Claude written, Romaji approved after using underscore to mark an unused parameter</remarks>
    /// <typeparam name="T">The numeric type used for the timeline</typeparam>
    public class TurnCard<T> : AbstractTurnCard<T, AbstractCombatant<T>> where T : INumber<T>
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
        public TurnCard(AbstractCombatant<T> combatant, T timeToEvent, PriorityRank priority, Timeline<T> owningTimeline) : this(combatant, timeToEvent, priority, owningTimeline, false)
        {
            Occurring += combatant.OnOccur;
        }
        /// <summary>
        /// Constructor that only sets what it is given, for the public constructor and for clones. Nothing listens to the card it makes.
        /// </summary>
        /// <param name="_forSubclasses">Not used. It is here to tell this constructor apart from the public one</param>
        protected TurnCard(AbstractCombatant<T> combatant, T timeToEvent, PriorityRank priority, Timeline<T> owningTimeline, bool _forSubclasses) : base(timeToEvent, owningTimeline, priority)
        {
            Priority = priority; //Through the setter, which refuses anything but the two priorities a turn can have
            Face = combatant;
        }
        protected override BaseCard<T> CreateEmptyForClone(T timeToEvent, Timeline<T> owningTimeline)
        {
            //There is no clone context here, so this starts with the original's combatant. Copying the face swaps it for the clone's.
            return new TurnCard<T>(Combatant, timeToEvent, Priority!.Value, owningTimeline, false);
        }
    }
}
