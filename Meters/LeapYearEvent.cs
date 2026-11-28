using CoreMetrics;
using Rationalz;
using System.Numerics;
using Timeline;
using Timeline.OkazoOptionalProperties;

namespace Meters
{
    /// <summary>
    /// The event a RateManagedMeter puts on its spillover to start or end a leap year.
    /// It is a ReachThresholdEvent that also knows its place when it is due at the same moment as that meter's tick card: after the card.
    /// The tick card is what starts the next tick with whatever is due by then, which changes how fast the spillover is moving,
    /// so going second means this event only occurs if it is still due on the schedule that is really running.
    /// Without a set order the two fell to their UUIDs, so the same combat could go either way, and so could a clone and its original.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    /// <typeparam name="T">The numeric type used for the timeline</typeparam>
    /// <typeparam name="M">The numeric type of the RateManagedMeter this is for (not of the spillover, which is always a Rational)</typeparam>
    public class LeapYearEvent<T, M> : ReachThresholdEvent<T, Rational<long>>, IOkTiebreaker<T> where T : INumber<T> where M : IBinaryInteger<M>
    {
        /// <param name="spillover">The spillover meter of the RateManagedMeter this is for</param>
        /// <param name="thresholdPoint">The spillover value this occurs at</param>
        /// <param name="priority">The priority of this event. The same as the tick card's, or the order between them is already decided</param>
        /// <param name="owningTimeline">The timeline this is for. Must be the spillover's</param>
        public LeapYearEvent(AbstractMeter<T, Rational<long>> spillover, Rational<long> thresholdPoint, PriorityRank? priority, Timeline<T> owningTimeline)
            : base(spillover, thresholdPoint, priority, owningTimeline) { }
        /// <summary>
        /// Clone constructor: carries over the clone-only state.
        /// </summary>
        protected LeapYearEvent(AbstractMeter<T, Rational<long>> spillover, Rational<long> thresholdPoint, PriorityRank? priority, Timeline<T> owningTimeline, bool instantFlag, bool allowNegative)
            : base(spillover, thresholdPoint, priority, owningTimeline, instantFlag, allowNegative) { }
        /// <summary>
        /// Puts this after the tick card of the meter whose spillover it watches. Says nothing about any other event.
        /// </summary>
        /// <param name="other">Another event at the same time and priority</param>
        /// <returns>Positive if this should come after other, 0 if this can't say</returns>
        public int Tiebreaker(Okazo<T> other)
        {
            if (other is Card<T, RateManagedMeter<T, M>> card && card.Face is not null && card.Face.IsSpillover(OwningMeter))
            {
                return 1;
            }
            return 0;
        }
        protected override ReachThresholdEvent<T, Rational<long>> CreateEmptyForClone(Timeline<T> owningTimeline, CloneContext context)
        {
            return new LeapYearEvent<T, M>(context.GetOrClone(OwningMeter), ThresholdPoint, Priority, owningTimeline, _instantFlag, _allowNegative);
        }
    }
}
