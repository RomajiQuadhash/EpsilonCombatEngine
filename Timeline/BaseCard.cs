using CoreMetrics;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using Timeline.OkazoOptionalProperties;

namespace Timeline
{
    /// <summary>
    /// A basic "card" style event (as in, it holds how long in the future it is rather than computes it).
    /// Useful for unit tests, but you should probably use Card or a subclass, since a priority is useful.
    /// </summary>
    /// <typeparam name="T">The numeric type used for the timeline</typeparam>
    public class BaseCard<T> : Okazo<T> where T : INumber<T>
    {
        /// <summary>
        /// A card can always occur, since it is about a specific time in the future.
        /// </summary>
        public override bool CouldOccur { get => true; set { throw new InvalidOperationException("A BaseCard always can occur."); } }

        /// <inheritdoc/>
        public override bool HaltsInstantAction { get; set; } = false;
        /// <summary>
        /// The actual time until this event occurs. 
        /// Used to calculate the TimeRemaining, should be used instead of TimeRemaining whenever possible.
        /// </summary>
        public T TimeToEvent { get; set; }
        /// <summary>
        /// Always generates a time that is not Never, since this card is about a specific time in the future. Required by Okazo&lt;T&gt;
        /// </summary>
        public override TimeOrNever<T> TimeRemaining { get => new(TimeToEvent); set { throw new InvalidOperationException("Set the time with TimeToEvent"); } }
        /// <summary>
        /// What timeline this card belongs to
        /// </summary>
        /// <remarks>Okazo should have this property??? I'm only doing comment updates right now but what</remarks>
        public Timeline<T> OwningTimeline { get; }

        /// <summary>
        /// Guarantee that there's at least one difference between two cards
        /// UNLESS YOU'RE A UNIT TEST, NEVER SET THIS
        /// </summary>
        public override int UUID { get; set; } = Guid.NewGuid().GetHashCode();
        /// <summary>
        /// Makes a basic card with a time until it occurs. It will not be added to the timeline automatically, since sometimes you want to use AddPossibleEvent instead.
        /// </summary>
        /// <param name="timeToEvent">How long until occurring</param>
        /// <param name="owningTimeline">The timeline this belongs to</param>
        public BaseCard(T timeToEvent, Timeline<T> owningTimeline)
        {
            TimeToEvent = timeToEvent;
            OwningTimeline = owningTimeline;
            OwningTimeline.Advance += OnAdvance;
            //Note that we won't automatically add the event, since sometimes we'll want to use AddPossibleEvent instead and AddEvent will error if we're not in the Open phase
        }

        /// <summary>
        /// Reduces the time until this event occurs by the amount of time that has passed. Should only be called by the timeline, and only when the timeline advances.
        /// </summary>
        /// <param name="sender">The timeline this is owned by</param>
        /// <param name="e">The time that has passed</param>
        /// <exception cref="InvalidOperationException">If this is not the timeline that owns this card</exception>
        public override void OnAdvance(object? sender, T e)
        {
            if (sender != OwningTimeline)
            {
                throw new InvalidOperationException("Don't subscribe a card to a timeline it doesn't belong to.");
            }
            TimeToEvent -= e;
        }

        /// <summary>
        /// Used to mark that this event is occurring. Should only be called by the timeline, 
        /// and only when TimeToEvent is zero, since otherwise the event shouldn't be occurring yet.
        /// </summary>
        /// <remarks>Please don't override this method. Cards are only supposed to notify their listeners, not actually do anything else.
        /// </remarks>
        /// <exception cref="InvalidOperationException">If the time isn't zero when triggering the event, thrown</exception>
        public override void Trigger()
        {
            if (TimeToEvent != T.Zero)
            {
                throw new InvalidOperationException("Events should only occur at time zero.");
            }
            InvokeOccurring();
            OwningTimeline.Advance -= OnAdvance;
        }
        /// <summary>
        /// A basic string representation of the card, for debugging purposes. It shows the UUID and the time until it occurs.
        /// </summary>
        /// <returns>See summary</returns>
        public override string ToString()
        {
            return $"BaseCard (UUID: {UUID}) with TimeToEvent: {TimeToEvent}";
        }
        /// <summary>
        /// Standard clone method for a BaseCard and subclasses. Subclasses should override CreateEmptyForClone and CopyPropertiesForClone.
        /// </summary>
        /// <param name="context">The context for the cloning operation.</param>
        /// <returns>A clone of the current BaseCard instance.</returns>
        /// <exception cref="UnrecoverableCloneException">Thrown when the owning timeline has not been cloned yet.</exception>
        public override object Clone(CloneContext context)
        {
            if (context.TryGet(this, out BaseCard<T> existingClone))
            {
                return existingClone;
            }
            if (!context.TryGet(OwningTimeline, out Timeline<T> owningTimelineClone))
            {
                throw new UnrecoverableCloneException("Owning timeline must be cloned before cloning any events.");
            }
            var clone = CreateEmptyForClone(TimeToEvent, owningTimelineClone);
            context.Register(this, clone);
            CopyPropertiesForClone(clone,context);
            return clone;
        }
        /// <summary>
        /// Override this method in subclasses to create a new instance of the subclass instead of a BaseCard.
        /// Exists because we want Clone to work in subclasses
        /// </summary>
        /// <param name="timeToEvent">How long until this event?</param>
        /// <param name="owningTimeline">The timeline that should own the clone</param>
        /// <returns>The newly created instance of the subclass</returns>
        protected virtual BaseCard<T> CreateEmptyForClone(T timeToEvent, Timeline<T> owningTimeline)
        {
            return new BaseCard<T>(timeToEvent, owningTimeline);
        }
        /// <summary>
        /// Override this method (but always call base.CopyPropertiesForClone) in subclasses to copy any additional properties to the clone.
        /// </summary>
        /// <param name="clone">The new clone to modify</param>
        /// <param name="context">The clone context, in case you need to clone or reference clones of any other objects</param>
        protected virtual void CopyPropertiesForClone(BaseCard<T> clone, CloneContext context)
        {
            clone.UUID = UUID;
            clone.HaltsInstantAction = HaltsInstantAction;
        }
    }
}
