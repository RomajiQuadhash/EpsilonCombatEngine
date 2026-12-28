using CoreMetrics;
using Meters;
using System.Numerics;
using Timeline;
using Timeline.OkazoOptionalProperties;

namespace Combatants
{
    /// <summary>
    /// The Guard healing back what one source of damage chipped off it. It is a temporary change to the Guard meter's rate that can also be cancelled,
    /// for when the Guard is put back to full and nothing from before should carry on, or withdrawn, for when a new hit Staggers the Guard and takes over what it had left to heal.
    /// A HealthMeter makes these when a source of damage ends.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    /// <typeparam name="T">The numeric type used for the timeline</typeparam>
    /// <param name="guard">The Guard meter that heals</param>
    /// <param name="rate">How much the Guard heals per unit of time while this is applied</param>
    /// <param name="waitingTime">How long from now until the heal starts. 0 or more</param>
    /// <param name="applyTime">How long the heal lasts. 0 or more</param>
    /// <param name="applyPriority">The priority while it is waiting to start</param>
    /// <param name="removePriority">The priority while it is waiting to stop</param>
    /// <param name="owningTimeline">The timeline this is for. Must be the meter's</param>
    public class GuardHealEvent<T>(LinearContinuousMeter<T, double> guard, double rate, T waitingTime, T applyTime, PriorityRank? applyPriority, PriorityRank? removePriority, Timeline<T> owningTimeline) : TempContinuousChange<T, double>(guard, rate, waitingTime, applyTime, applyPriority, removePriority, owningTimeline) where T : INumber<T>
    {
        /// <summary>
        /// True once Cancel has been called. A cancelled heal still occurs when it was going to, but does nothing to the meter.
        /// </summary>
        public bool IsCancelled { get; private set; }
        /// <summary>
        /// Stops this from doing anything more to the Guard meter. It doesn't take back what it has already done:
        /// whoever cancels it is expected to set the meter's value and rate to what they should now be.
        /// </summary>
        /// <remarks>An event can't always be taken off the timeline right away, so it stays there and does nothing when its time comes.</remarks>
        public void Cancel()
        {
            IsCancelled = true;
        }
        /// <summary>
        /// Cancels this and says how much it still had to heal: all of it if it hadn't started, the rest if it was running, nothing if it had finished or was already cancelled.
        /// Like Cancel, it doesn't change the meter: whoever withdraws it sets the meter's rate to what it should now be.
        /// </summary>
        /// <returns>How much more the Guard would have healed by this</returns>
        public double Withdraw()
        {
            if (IsCancelled || IsFinished)
            {
                return 0;
            }
            //Waiting to start, the whole length is still to come. Running, only what is left of it
            T left = LifeCyclePhase == ApplyOrRemove.Apply ? ApplyTime : TimeToEvent;
            Cancel();
            return DerivativeChange * RationalConversion.ConvertChecked<T, double>(left);
        }
        /// <summary>
        /// Applies the change if not canceled
        /// </summary>
        protected override void ApplyChange()
        {
            if (!IsCancelled)
            {
                base.ApplyChange();
            }
        }
        /// <summary>
        /// Removes the change if it wasn't canceled
        /// </summary>
        protected override void RemoveChange()
        {
            if (!IsCancelled)
            {
                base.RemoveChange();
            }
        }
        /// <inheritdoc/>
        protected override TimedTempChange<T, double> CreateEmptyForClone(Timeline<T> owningTimeline, CloneContext context)
        {
            return new GuardHealEvent<T>(context.GetOrClone(MeterAppliedTo), DerivativeChange, WaitingTime, ApplyTime, ApplyPriority, RemovePriority, owningTimeline);
        }
        /// <summary>
        /// Copy the base properties and if this is canceled
        /// </summary>
        /// <param name="clone"></param>
        /// <param name="context"></param>
        /// <exception cref="UnrecoverableCloneException">If it isn't the right type</exception>
        protected override void CopyPropertiesForClone(TimedTempChange<T, double> clone, CloneContext context)
        {
            base.CopyPropertiesForClone(clone, context);
            if (clone is GuardHealEvent<T> healClone)
            {
                healClone.IsCancelled = IsCancelled;
                return;
            }
            throw new UnrecoverableCloneException("Somehow, we cloned a GuardHealEvent and got a different type back. This should never happen.");
        }
    }
}
