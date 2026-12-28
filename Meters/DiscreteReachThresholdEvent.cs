using CoreMetrics;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;
using Timeline;
using Timeline.OkazoOptionalProperties;

namespace Meters
{
    /// <summary>
    /// Event for threshold crossing for a LinearDiscreteMeter. Necessary since ReachThresholdEvent doesn't know how to handle Ticks and will not properly fill TransitionData with DiscreteTransitionData.
    /// </summary>
    /// <typeparam name="T">The numeric type used for the timeline</typeparam>
    /// <typeparam name="M">The numeric type used for this meter's value. Integer</typeparam>
    public class DiscreteReachThresholdEvent<T, M> : ReachThresholdEvent<T, M> where T : INumber<T> where M : IBinaryInteger<M>
    {
        /// <summary>
        /// What meter is this for? We know it is a LinearDiscreteMeter, so we can cast it to that type for convenience.
        /// </summary>
        public new LinearDiscreteMeter<T, M> OwningMeter => (LinearDiscreteMeter<T, M>)_owningMeter;
        /// <summary>
        /// Computes the transition data for this event, if it is possible to compute it. If the meter is not going to reach the threshold, returns null.
        /// It is also null for an event that is due now on a meter that isn't changing any more: the tick that reached the threshold was the last of whatever was moving the meter,
        /// which stopped at that same moment. There is no change left to describe, so the event is put in order without it.
        /// </summary>
        public override DiscreteTransitionData<T,M>? TransitionData { get
            {
                TimeOrNever<T> timeRemaining = ComputeTimeRemaining();
                if (timeRemaining.IsNever)
                {
                    return null;
                }
                if (T.IsZero(timeRemaining.Time))
                {
                    if (M.IsZero(OwningMeter.InstantChange) && M.IsZero(OwningMeter.Derivative))
                    {
                        //Still due, but what brought the meter here has already stopped and nothing else is moving it, so there is no transition to give.
                        //TransitionData can't be made from no change at all, and comparing two of these at the same moment used to throw for that reason.
                        return null;
                    }
                    return new(OwningMeter.InstantChange,OwningMeter.CurrentValue,OwningMeter.Derivative,OwningMeter.Range,ThresholdPoint,OwningMeter.DerivativeDenominator,OwningMeter.TimeSinceLastIncrement==T.Zero);
                }
                //Add the time since last increment to the time remaining since it is subtracted by ThresholdReach, and we want the time we divide to be a whole number of ticks, since we're making it into an integer number that will get us past the threshold.
                M ticksUntilThreshold = M.CreateTruncating((timeRemaining.Time+OwningMeter.TimeSinceLastIncrement) / OwningMeter.DerivativeDenominator);
                M futureValue=OwningMeter.CurrentValue + (ticksUntilThreshold * OwningMeter.Derivative);
                //If we are seeing it in the future, then the tick is what we assume will change it, since InstantChange can't be predicted
                return new(M.Zero,futureValue,OwningMeter.Derivative,OwningMeter.Range,ThresholdPoint,OwningMeter.DerivativeDenominator,true);
            } }
        /// <summary>
        /// Creates a DiscreteReachThresholdEvent for a LinearDiscreteMeter. Will trigger when the meter reaches the threshold point, and will have a priority if specified.
        /// </summary>
        /// <param name="owningMeter">The LDM that owns this event</param>
        /// <param name="thresholdPoint">The point at which to trigger the event</param>
        /// <param name="priority">The priority of the event</param>
        /// <param name="owningTimeline">The timeline that owns this event</param>
        public DiscreteReachThresholdEvent(LinearDiscreteMeter<T, M> owningMeter, M thresholdPoint, PriorityRank? priority,Timeline<T> owningTimeline)
            : base(owningMeter, thresholdPoint, priority, owningTimeline)
        {
        }
        /// <summary>
        /// Constructor for cloning, allowing setting otherwise hidden properties. This is protected since it is only for cloning and not for public use.
        /// </summary>
        protected DiscreteReachThresholdEvent(LinearDiscreteMeter<T, M> owningMeter, M thresholdPoint, PriorityRank? priority, Timeline<T> owningTimeline, bool instantFlag, bool allowNegative)
            : base(owningMeter, thresholdPoint, priority, owningTimeline, instantFlag, allowNegative)
        {
        }
        /// <summary>
        /// Makes a new DiscreteReachThresholdEvent for the same meter, threshold point, and priority, but on a different timeline. Used for cloning.
        /// </summary>
        /// <param name="owningTimeline">The timeline that will own the cloned event</param>
        /// <param name="context">The context for cloning</param>
        /// <returns>A new instance of DiscreteReachThresholdEvent, boxed as a ReachThresholdEvent </returns>
        protected override ReachThresholdEvent<T, M> CreateEmptyForClone(Timeline<T> owningTimeline, CloneContext context)
        {
            return new DiscreteReachThresholdEvent<T, M>(context.GetOrClone(OwningMeter), ThresholdPoint, Priority, owningTimeline, _instantFlag, _allowNegative);
        }
    }
}
