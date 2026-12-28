using CoreMetrics;
using System.Numerics;
using Timeline;
using Timeline.OkazoOptionalProperties;

namespace Combatants
{
    /// <summary>
    /// A card that can be held: while it is held, time passing doesn't bring it any closer, and it has no time to occur at.
    /// When it is released it carries on with exactly the time it had left.
    /// For the parts of a combatant's schedule that stop when the combatant is Paused, however long that turns out to last.
    /// It can also be dropped, for a schedule that is never going to happen (the combatant was knocked out). A dropped card never occurs.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    /// <typeparam name="T">The numeric type used for the timeline</typeparam>
    /// <typeparam name="F">Type of the data stored on the card</typeparam>
    /// <param name="timeToEvent">How far in the future this card is</param>
    /// <param name="owningTimeline">What timeline this card should be owned by</param>
    /// <param name="priority">The priority of this card</param>
    public class HoldableCard<T, F>(T timeToEvent, Timeline<T> owningTimeline, PriorityRank? priority) : Card<T, F>(timeToEvent, owningTimeline, priority) where T : INumber<T>
    {
        /// <summary>
        /// Set to true to stop this card from counting down, and back to false to let it carry on from the time it had left.
        /// </summary>
        /// <remarks>A held card stays on the timeline. A card with no time to occur at is set aside by the timeline until it has one again.</remarks>
        public bool IsHeld { get; set; }
        /// <summary>
        /// True once Drop has been called. A dropped card never occurs, whatever IsHeld is set to.
        /// </summary>
        public bool IsDropped { get; private set; }
        /// <summary>
        /// Gives this card up for good. It never occurs after this. Does nothing if it has already been dropped.
        /// </summary>
        /// <remarks>
        /// It is taken off the timeline if the timeline allows that right now. If not, it says it can't occur and has no time to occur at,
        /// and the timeline throws it away the next time it clears out events like that.
        /// </remarks>
        public void Drop()
        {
            if (IsDropped)
            {
                return;
            }
            IsDropped = true;
            OwningTimeline.Advance -= OnAdvance;
            OwningTimeline.RemoveEvent(this);
        }
        /// <summary>
        /// False once dropped. Until then a card can always occur.
        /// </summary>
        public override bool CouldOccur { get => !IsDropped; set => base.CouldOccur = value; }
        /// <summary>
        /// Never while held or once dropped. Otherwise the time until this card occurs.
        /// </summary>
        public override TimeOrNever<T> TimeRemaining { get => IsHeld || IsDropped ? new(true) : base.TimeRemaining; set => base.TimeRemaining = value; }
        /// <summary>
        /// Moves the card forward if not held or dropped
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        /// <exception cref="InvalidOperationException"></exception>
        public override void OnAdvance(object? sender, T e)
        {
            if (IsHeld || IsDropped)
            {
                if (sender != OwningTimeline)
                {
                    throw new InvalidOperationException("Don't subscribe a card to a timeline it doesn't belong to.");
                }
                return;
            }
            base.OnAdvance(sender, e);
        }
        /// <summary>
        /// Makes the Holdable Card
        /// </summary>
        /// <param name="timeToEvent"></param>
        /// <param name="owningTimeline"></param>
        /// <returns></returns>
        protected override BaseCard<T> CreateEmptyForClone(T timeToEvent, Timeline<T> owningTimeline)
        {
            return new HoldableCard<T, F>(timeToEvent, owningTimeline, Priority);
        }
        /// <summary>
        /// Brings over if it is held and drops it if the original is dropped
        /// </summary>
        /// <param name="clone"></param>
        /// <param name="context"></param>
        /// <exception cref="UnrecoverableCloneException"></exception>
        protected override void CopyPropertiesForClone(BaseCard<T> clone, CloneContext context)
        {
            base.CopyPropertiesForClone(clone, context);
            if (clone is HoldableCard<T, F> holdableClone)
            {
                holdableClone.IsHeld = IsHeld;
                if (IsDropped)
                {
                    holdableClone.Drop();
                }
                return;
            }
            throw new UnrecoverableCloneException("Somehow, we cloned a HoldableCard and got a different type back. This should never happen.");
        }
        /// <summary>
        /// Add if it is dropped or held
        /// </summary>
        /// <returns></returns>
        public override string ToString()
        {
            return (IsDropped ? "Dropped: " : IsHeld ? "Held: " : "") + base.ToString();
        }
    }
}
