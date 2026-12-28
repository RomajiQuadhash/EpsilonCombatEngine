using CoreMetrics;
using System.Numerics;
using Timeline;
using Timeline.OkazoOptionalProperties;

namespace Combat
{
    /// <summary>
    /// A card that ends the fight when it occurs, for an ending that something decides and no rule about who is still up does: an escape, or a win or loss a game scripts.
    /// Its face is how the fight ends. Its combat listens to it and terminates the timeline.
    /// If it is for a combatant escaping, the fight only ends if that combatant is still there and able to act when the card occurs.
    /// </summary>
    /// <remarks>
    /// Combat.CreateFightEndCard makes these, with the combat already listening.
    /// Claude written, Romaji approved after a comment on something I found confusing.
    /// </remarks>
    /// <typeparam name="T">The numeric type used for the timeline</typeparam>
    public class FightEndCard<T> : Card<T, TerminationType> where T : INumber<T>
    {
        /// <summary>
        /// How the fight ends when this occurs.
        /// </summary>
        public TerminationType Reason => Face;
        /// <summary>
        /// The slot of the combatant that is escaping, if this is an escape. Null if the ending doesn't depend on anyone.
        /// </summary>
        public int? EscaperSlot { get; }
        /// <param name="reason">How the fight ends. Not NotTerminated, and not NoEvents, which only the timeline itself gives</param>
        /// <param name="timeToEvent">How long from now until it ends</param>
        /// <param name="escaperSlot">The slot of the combatant that has to still be able to act for this to end the fight. Null for nobody</param>
        /// <param name="owningTimeline">The combat's timeline</param>
        /// <exception cref="ArgumentException">If reason is NotTerminated or NoEvents</exception>
        public FightEndCard(TerminationType reason, T timeToEvent, int? escaperSlot, Timeline<T> owningTimeline) : base(timeToEvent, owningTimeline, PriorityFor(reason))
        {
            Face = reason;
            EscaperSlot = escaperSlot;
        }
        /// <summary>
        /// The priority the timeline has for each way of ending: InstantLoss for either loss, InstantWin for a win, and Escape and UnknownEnding for themselves.
        /// </summary>
        private static PriorityRank PriorityFor(TerminationType reason)
        {
            return reason switch
            {
                TerminationType.DefeatedKO or TerminationType.Killed => PriorityRank.InstantLoss, //not Killed or AllPlayerKO since those would happen automatically.
                TerminationType.Victory => PriorityRank.InstantWin,
                TerminationType.Escape => PriorityRank.Escape,
                TerminationType.UnknownEnding => PriorityRank.UnknownEnding,
                _ => throw new ArgumentException($"A fight can't be ended by a card with {reason}", nameof(reason)),
            };
        }
        /// <summary>
        /// Creates a FightEndCard in a BaseCard box. Doesn't have a copy properties since it's all non-reference types
        /// </summary>
        /// <param name="timeToEvent"></param>
        /// <param name="owningTimeline"></param>
        /// <returns></returns>
        protected override BaseCard<T> CreateEmptyForClone(T timeToEvent, Timeline<T> owningTimeline)
        {
            return new FightEndCard<T>(Reason, timeToEvent, EscaperSlot, owningTimeline);
        }
        /// <summary>
        /// Contains what kind of ending an when
        /// </summary>
        /// <returns></returns>
        public override string ToString()
        {
            return $"The fight ends with {Reason}" + (EscaperSlot is int slot ? $" if the combatant in slot {slot} can still act. " : ". ") + base.ToString();
        }
    }
}
