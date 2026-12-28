using CoreMetrics;
using System.Numerics;
using Timeline;
using Timeline.OkazoOptionalProperties;

namespace Combatants
{
    /// <summary>
    /// A card for a combatant being knocked out, killed or revived by something that isn't an event on the timeline: a direct call to KnockOut, Kill or Revive,
    /// or a bleed ending with its health at 0 or below. It occurs at the moment that happens, so that every way of going down or coming back
    /// shows among the events that occurred. Its face is which of the three it was.
    /// The combatant has already changed by the time this occurs. This card changes nothing. It is there to be seen and to be listened to.
    /// Going down the usual way (health reaching 0, or reaching the lowest it can go while bleeding) and a revive card are events already, so they get none of these.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    /// <typeparam name="T">The numeric type used for the timeline</typeparam>
    public class CombatantStateCard<T> : Card<T, CombatantStateChange> where T : INumber<T>
    {
        /// <summary>
        /// The combatant this happened to.
        /// </summary>
        public AbstractCombatant<T> Combatant { get; private set; }
        /// <summary>
        /// What happened to it.
        /// </summary>
        public CombatantStateChange Change => Face;
        /// <summary>
        /// Makes a card for a change that is happening right now. Its priority is the one the timeline has for that change:
        /// knock out, death or revive, for a player if a player controls the combatant and for an enemy if not.
        /// </summary>
        /// <param name="combatant">The combatant this happened to</param>
        /// <param name="change">What happened to it</param>
        /// <param name="owningTimeline">The timeline this is for. Must be the combatant's</param>
        public CombatantStateCard(AbstractCombatant<T> combatant, CombatantStateChange change, Timeline<T> owningTimeline)
            : base(T.Zero, owningTimeline, PriorityFor(combatant, change))
        {
            Combatant = combatant;
            Face = change;
        }
        private static PriorityRank PriorityFor(AbstractCombatant<T> combatant, CombatantStateChange change)
        {
            bool player = combatant.IsPlayerControlled;
            return change switch
            {
                CombatantStateChange.KnockedOut => player ? PriorityRank.PlayerKO : PriorityRank.EnemyKO,
                CombatantStateChange.Died => player ? PriorityRank.PlayerDeath : PriorityRank.EnemyDeath,
                _ => player ? PriorityRank.PlayerRes : PriorityRank.EnemyRes,
            };
        }
        /// <summary>
        /// Makes the Combatant state card
        /// </summary>
        /// <param name="timeToEvent"></param>
        /// <param name="owningTimeline"></param>
        /// <returns></returns>
        protected override BaseCard<T> CreateEmptyForClone(T timeToEvent, Timeline<T> owningTimeline)
        {
            //There is no clone context here, so this starts with the original's combatant and CopyPropertiesForClone swaps it for the clone's
            return new CombatantStateCard<T>(Combatant, Face, owningTimeline) { TimeToEvent = timeToEvent };
        }
        /// <summary>
        /// Brings over the combatant
        /// </summary>
        /// <param name="clone"></param>
        /// <param name="context"></param>
        /// <exception cref="UnrecoverableCloneException"></exception>
        protected override void CopyPropertiesForClone(BaseCard<T> clone, CloneContext context)
        {
            base.CopyPropertiesForClone(clone, context);
            if (clone is CombatantStateCard<T> cardClone)
            {
                cardClone.Combatant = context.GetOrClone(Combatant);
                return;
            }
            throw new UnrecoverableCloneException("Somehow, we cloned a CombatantStateCard and got a different type back. This should never happen.");
        }
        /// <summary>
        /// Adds what combatant and what change it is to the Card.
        /// </summary>
        /// <returns></returns>
        public override string ToString()
        {
            return $"{Change} for {Combatant}. " + base.ToString();
        }
    }
}
