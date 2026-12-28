using CoreMetrics;
using System.Numerics;
using Timeline;
using Timeline.OkazoOptionalProperties;

namespace Meters
{
    /// <summary>
    /// An abstract placeholder for events that are triggered by crossing a threshold.
    /// Examples might be hitting the top or bottom of the range (like a KO, death, or max health/MP)
    /// or crossing a specific threshold (like getting a vibe meter to sufficiently rage/focus to perform an action).
    /// </summary>
    /// <typeparam name="T">The numeric type used for the timeline</typeparam>
    /// <typeparam name="M">The numeric type used for the associated meter</typeparam>
    public abstract class AbstractThresholdEvent<T,M> : Okazo<T>, IOkPriority,IOkTransition<M> where T : INumber<T> where M : INumber<M>
    {
        /// <summary>
        /// Used to get the transition data and compute the time remaining until the threshold is crossed.
        /// </summary>
        public abstract AbstractMeter<T,M> OwningMeter { get; }
        //Almost any priority could happen when a threshold is crossed, not just the ones that should always be from a threshold crossing.
        //So, no need to restrict the priority to a specific set of values, just use the general PriorityRank enum.
        /// <inheritdoc/>
        public abstract PriorityRank? Priority { get; }
        /// <inheritdoc/>
        public abstract TransitionData<M>? TransitionData { get; }
        /// <summary>
        /// Explicitly settable, since we might want to disable an event without removing it immediately
        /// (it will be removed when the timeline is cleaned (Open and PostEffect when TakeSteps is called))
        /// </summary>
        /// <remarks>
        /// Starts out true, so a threshold event stays on the timeline while its meter isn't heading for the threshold, ready for when it does.
        /// Set it to false for one that should be thrown away the first time it has no time to occur at.
        /// </remarks>
        public override bool CouldOccur { get; set; } = true;
        /// <summary>
        /// Gets the remaining time until the threshold event occurs, or a value indicating it will "never" occur.
        /// "Never" really means "not predicted to occur based on current properties", 
        /// since the meter might change in the future and make it possible for the threshold to be crossed.
        /// An event that has been told it can't occur (CouldOccur is false) is always Never, whatever its meter is doing.
        /// Otherwise one that was dropped while it had a time would stay on the timeline and still occur, for anything still listening to it.
        /// </summary>
        /// <remarks>The value is calculated by the ComputeTimeRemaining method. 
        /// Setting this property is illogical and will throw an InvalidOperationException.</remarks>
        public override TimeOrNever<T> TimeRemaining { get {return CouldOccur ? ComputeTimeRemaining() : new TimeOrNever<T>(true); } set { throw new InvalidOperationException(); } }
        /// <summary>
        /// Used to compute the remaining time until the threshold event occurs.
        /// </summary>
        /// <returns>The remaining time until the threshold event occurs, or Never if it isn't predicted to occur</returns>
        /// <remarks>Why not just call OwningMeter.ThresholdReach or OwningMeter.ThresholdPass?
        /// Well, which one is correct might depend of what the purpose of the threshold is, but there's another difficulty.
        /// We might want to call them with allowNegative=true sometimes, but usually with it false.
        /// </remarks>
        protected abstract TimeOrNever<T> ComputeTimeRemaining();

        /// <summary>
        /// Which way do we care about crossing? If only one way, then crossing over and back undoes the change
        /// </summary>
        public ThresholdDirection Direction { get; set; } = ThresholdDirection.Both;
        /// <summary>
        /// The value this threshold is defined by. Almost always should be settable, if not, set should throw a helpful exception
        /// </summary>
        public abstract M ThresholdPoint { get; set; }

        #region Subscriptions
        /// <summary>
        /// Called when an instant change occurs. Must be subscribed to in the constructor
        /// </summary>
        /// <param name="sender">Must be OwningMeter</param>
        /// <param name="before">What the meter was before the change</param>
        /// <param name="after">What the meter is after the change (should be the same as what it is now, but for completeness)</param>
        protected abstract void OnInstantChange(object sender, M before, M after);
        /// <summary>
        /// Called when a meter finishes updating from OnAdvance.
        /// </summary>
        /// <param name="sender">Must be OwningMeter</param>
        /// <param name="timeElapsed">How much time has the timeline advanced by?</param>
        /// <param name="before">What the meter was before the change</param>
        /// <param name="after">What the meter is after the change (should be the same as what it is now, but for completeness)</param>
        protected abstract void OnContinuousChange(object sender, T timeElapsed, M before, M after);
        #endregion
    }
    /// <summary>
    /// Which way do we want the meter to care about crossing? If only one way, crossing the other direction is undone
    /// </summary>
    public enum ThresholdDirection
    {
        /// <summary>
        /// Triggers when crossing the threshold in either direction. Crossing back and forth will trigger the event each time.
        /// </summary>
        Both,
        /// <summary>
        /// Triggers only when crossing the threshold in the positive direction. Crossing back in the negative direction will undo the change and not trigger the event.
        /// </summary>
        Up,
        /// <summary>
        /// Triggers only when crossing the threshold in the negative direction. Crossing back in the positive direction will undo the change and not trigger the event.
        /// </summary>
        Down,
    }
}
