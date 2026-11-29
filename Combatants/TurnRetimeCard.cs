using CoreMetrics;
using System.Numerics;
using Timeline;
using Timeline.OkazoOptionalProperties;

namespace Combatants
{
    /// <summary>
    /// A card for the moment a combatant's attack ends. When it occurs it tells the combatant (through OnOccur), which sets its turn card again:
    /// the delay after the attack is worked out from the combatant's speed at that moment, not from what its speed was when the attack was chosen.
    /// Its face is that delay as it would be at the highest speed. Like the turn card, it can be held.
    /// </summary>
    /// <remarks>Claude written, Romaji approved after adding an underscore for unused properties</remarks>
    /// <typeparam name="T">The numeric type used for the timeline</typeparam>
    public class TurnRetimeCard<T> : HoldableCard<T, T> where T : INumber<T>
    {
        /// <summary>
        /// The combatant whose turn card this sets again.
        /// </summary>
        public AbstractCombatant<T> Combatant { get; private set; }
        /// <summary>
        /// How long after the attack the combatant's turn would come if it were the fastest. The combatant's speed stretches this when this card occurs.
        /// </summary>
        public T BaseDelay => Face!;
        /// <param name="combatant">The combatant whose turn card this sets again</param>
        /// <param name="baseDelay">How long after the attack the turn would come at the highest speed. 0 or more</param>
        /// <param name="timeToEvent">How long from now until the attack ends</param>
        /// <param name="priority">The priority of this card</param>
        /// <param name="owningTimeline">The timeline this is for. Must be the combatant's</param>
        /// <exception cref="ArgumentOutOfRangeException">If baseDelay is negative</exception>
        public TurnRetimeCard(AbstractCombatant<T> combatant, T baseDelay, T timeToEvent, PriorityRank? priority, Timeline<T> owningTimeline) : this(combatant, baseDelay, timeToEvent, priority, owningTimeline, false)
        {
            Occurring += combatant.OnOccur;
        }
        /// <summary>
        /// Constructor that only sets what it is given, for the public constructor and for clones. Nothing listens to the card it makes.
        /// </summary>
        /// <param name="_forSubclasses">Not used. It is here to tell this constructor apart from the public one</param>
        protected TurnRetimeCard(AbstractCombatant<T> combatant, T baseDelay, T timeToEvent, PriorityRank? priority, Timeline<T> owningTimeline, bool _forSubclasses) : base(timeToEvent, owningTimeline, priority)
        {
            if (T.IsNegative(baseDelay))
            {
                throw new ArgumentOutOfRangeException(nameof(baseDelay), baseDelay, "The delay after an attack can't be negative");
            }
            Combatant = combatant;
            Face = baseDelay;
        }
        protected override BaseCard<T> CreateEmptyForClone(T timeToEvent, Timeline<T> owningTimeline)
        {
            //There is no clone context here, so this starts with the original's combatant and CopyPropertiesForClone swaps it for the clone's
            return new TurnRetimeCard<T>(Combatant, BaseDelay, timeToEvent, Priority, owningTimeline, false);
        }
        protected override void CopyPropertiesForClone(BaseCard<T> clone, CloneContext context)
        {
            base.CopyPropertiesForClone(clone, context);
            if (clone is TurnRetimeCard<T> retimeClone)
            {
                retimeClone.Combatant = context.GetOrClone(Combatant);
                return;
            }
            throw new UnrecoverableCloneException("Somehow, we cloned a TurnRetimeCard and got a different type back. This should never happen.");
        }
        public override string ToString()
        {
            return $"Attack over for {Combatant}. " + base.ToString();
        }
    }
}
