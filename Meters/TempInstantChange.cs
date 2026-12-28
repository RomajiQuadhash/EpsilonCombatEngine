using CoreMetrics;
using System.Numerics;
using Timeline;
using Timeline.OkazoOptionalProperties;

namespace Meters
{
    /// <summary>
    /// A temporary change to a meter's value: an instant change when it applies, and the opposite instant change when it is removed.
    /// This is what a buff or debuff of a fixed size is. Works on any meter that supports instant changes, which is all of them.
    /// </summary>
    /// <typeparam name="T">The numeric type used for the timeline</typeparam>
    /// <typeparam name="M">The numeric type used for the affected meter</typeparam>
    /// <param name="meter">The meter the change applies to</param>
    /// <param name="change">How much to add to the meter while this is applied. Negative to take away</param>
    /// <param name="waitingTime">How long from now until the change applies. 0 or more</param>
    /// <param name="applyTime">How long the change stays applied before it is removed. 0 or more</param>
    /// <param name="applyPriority">The priority while it is waiting to apply</param>
    /// <param name="removePriority">The priority while it is waiting to be removed</param>
    /// <param name="owningTimeline">The timeline this is for. Must be the meter's</param>
    /// <remarks>Claude notice</remarks>
    public class TempInstantChange<T, M>(InstantChangeMeter<T, M> meter, M change, T waitingTime, T applyTime, PriorityRank? applyPriority, PriorityRank? removePriority, Timeline<T> owningTimeline) : TimedTempChange<T, M>(meter, waitingTime, applyTime, applyPriority, removePriority, owningTimeline) where T : INumber<T> where M : INumber<M>
    {
        /// <summary>
        /// The meter the change applies to, as the kind of meter this needs.
        /// </summary>
        public new InstantChangeMeter<T, M> MeterAppliedTo => (InstantChangeMeter<T, M>)base.MeterAppliedTo;
        /// <summary>
        /// How much this tries to add to the meter while it is applied.
        /// </summary>
        public M Change { get; } = change;
        /// <summary>
        /// How much it actually added when it applied, which is less than Change if the meter hit its minimum or maximum.
        /// This is what gets taken back off, so that removing it never takes more than it gave. 0 until it applies.
        /// </summary>
        public M AppliedChange { get; private set; } = M.Zero;
        /// <summary>
        /// True once EndEarly has been called on this before it finished by itself.
        /// </summary>
        public bool HasEndedEarly { get; private set; }
        /// <summary>
        /// Applies the change to the meter, as an instant change. If it has already applied, does nothing.
        /// </summary>
        protected override void ApplyChange()
        {
            if (HasEndedEarly)
            {
                //Ended before it applied, so it never makes its change. It is removed straight away, which finishes it.
                TimeToEvent = T.Zero;
                return;
            }
            M before = MeterAppliedTo.CurrentValue;
            MeterAppliedTo.AddInstantChange(Change);
            AppliedChange = MeterAppliedTo.CurrentValue - before;
        }
        /// <summary>
        /// Reverses the change previously applied to the meter.
        /// </summary>
        protected override void RemoveChange()
        {
            MeterAppliedTo.AddInstantChange(-AppliedChange);
        }
        /// <summary>
        /// Stops this change now, for when whatever it came from is gone. If it has applied, what it added comes off the meter at once,
        /// exactly as if its time had run out. If it hasn't applied yet, it never does. Does nothing if it has already finished or been ended early.
        /// </summary>
        /// <remarks>
        /// An event can't always be taken off the timeline right away. So this one stays on it with no time left, and occurs the next time the timeline runs, doing nothing.
        /// It isn't finished (IsFinished) until then.
        /// </remarks>
        public void EndEarly()
        {
            if (IsFinished || HasEndedEarly)
            {
                return;
            }
            HasEndedEarly = true;
            if (LifeCyclePhase == ApplyOrRemove.Remove)
            {
                RemoveChange();
                AppliedChange = M.Zero; //So that occurring later doesn't take it off again
            }
            TimeToEvent = T.Zero;
        }
        /// <inheritdoc/>
        protected override TimedTempChange<T, M> CreateEmptyForClone(Timeline<T> owningTimeline, CloneContext context)
        {
            return new TempInstantChange<T, M>(context.GetOrClone(MeterAppliedTo), Change, WaitingTime, ApplyTime, ApplyPriority, RemovePriority, owningTimeline);
        }
        /// <inheritdoc/>
        protected override void CopyPropertiesForClone(TimedTempChange<T, M> clone, CloneContext context)
        {
            base.CopyPropertiesForClone(clone, context);
            if (clone is TempInstantChange<T, M> instantClone)
            {
                instantClone.AppliedChange = AppliedChange;
                instantClone.HasEndedEarly = HasEndedEarly;
                return;
            }
            throw new UnrecoverableCloneException("Somehow, we cloned a TempInstantChange and got a different type back. This should never happen.");
        }
    }
}
