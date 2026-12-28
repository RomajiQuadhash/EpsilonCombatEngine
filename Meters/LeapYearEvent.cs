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
    /// It can also be held until time moves (HoldUntilTimeMoves), which is how the meter keeps to one leap year event per moment on a whole-number timeline.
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
        /// <summary>
        /// True if the timeline's number type has nothing between whole numbers.
        /// </summary>
        private static readonly bool TimeIsWholeNumbers = T.One / (T.One + T.One) == T.Zero;
        /// <summary>
        /// Set by the meter when one of its leap year events has already occurred at this moment. Cleared as soon as the timeline moves.
        /// While it is set on a whole-number timeline, a time of now that was only worked out from how fast the spillover is moving counts as 1 instead.
        /// </summary>
        /// <remarks>
        /// On a whole-number timeline a time under 1 is rounded down to now, before the spillover has got to the threshold.
        /// One leap year event occurring that early is fine. But what it changes can leave the next one under 1 away too, and then that one's change the one after,
        /// with the timeline never moving. Holding the rest until time moves makes them late by under 1 time unit instead of early.
        /// An instant change that jumps the spillover over the threshold still makes this due at once, since that isn't rounding.
        /// On a floating point timeline times aren't rounded down, so this does nothing there.
        /// </remarks>
        public bool HoldUntilTimeMoves { get; set; }
        /// <summary>
        /// How much time is left until the leap year event is due
        /// </summary>
        /// <returns>The time remaining for event sorting</returns>
        protected override TimeOrNever<T> ComputeTimeRemaining()
        {
            TimeOrNever<T> time = base.ComputeTimeRemaining();
            if (HoldUntilTimeMoves && TimeIsWholeNumbers && !_instantFlag && !time.IsNever && time.Time <= T.Zero)
            {
                return new(T.One);
            }
            return time;
        }
        /// <summary>
        /// Lets go of the hold once the timeline has really moved. If the spillover got to the threshold or past it in that time, this is due now.
        /// </summary>
        /// <remarks>
        /// It is made due the way an instant change makes it due, so that it stays due until it occurs.
        /// A threshold event that was passed during an advance can't be relied on to notice on a whole-number timeline:
        /// how long ago it was passed rounds to 0, and the next advance of 0 (another event at the same moment occurring first) makes it forget.
        /// The spillover subscribed to the timeline before this did, so it has already moved by the time this is called.
        /// </remarks>
        public override void OnAdvance(object? sender, T timeElapsed)
        {
            base.OnAdvance(sender, timeElapsed);
            if (!HoldUntilTimeMoves || T.IsZero(timeElapsed))
            {
                return;
            }
            HoldUntilTimeMoves = false;
            if (!TimeIsWholeNumbers)
            {
                return;
            }
            int side = OwningMeter.CurrentValue.CompareTo(ThresholdPoint);
            if (side == 0 || (side > 0 && Direction != ThresholdDirection.Down) || (side < 0 && Direction != ThresholdDirection.Up))
            {
                _instantFlag = true;
            }
        }
        /// <summary>
        /// Makes a clone of this event, with the same state and the same meter and timeline. The clone is not on the timeline yet.
        /// </summary>
        /// <param name="owningTimeline">The timeline of the clone</param>
        /// <param name="context">The clone context</param>
        /// <returns>The cloned event as a ReachThresholdEvent</returns>
        protected override ReachThresholdEvent<T, Rational<long>> CreateEmptyForClone(Timeline<T> owningTimeline, CloneContext context)
        {
            return new LeapYearEvent<T, M>(context.GetOrClone(OwningMeter), ThresholdPoint, Priority, owningTimeline, _instantFlag, _allowNegative);
        }
        /// <summary>
        /// Copies relevant properties to the specified clone, including HoldUntilTimeMoves if applicable.
        /// </summary>
        /// <param name="clone">The ReachThresholdEvent instance to receive copied properties.</param>
        /// <param name="context">The context for the cloning operation.</param>
        protected override void CopyPropertiesForClone(ReachThresholdEvent<T, Rational<long>> clone, CloneContext context)
        {
            base.CopyPropertiesForClone(clone, context);
            if (clone is LeapYearEvent<T, M> leapYearClone)
            {
                leapYearClone.HoldUntilTimeMoves = HoldUntilTimeMoves;
            }
        }
    }
}
