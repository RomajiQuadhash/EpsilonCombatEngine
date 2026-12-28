using CoreMetrics;
using Rationalz;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;
using Timeline;

namespace Meters
{
    /// <summary>
    /// A meter specifically for the speed stat, including some key calculations and sharing of values
    /// </summary>
    /// <typeparam name="T">The numeric type used for the timeline</typeparam>
    public class SpeedMeter<T> : StatModificationMeter<T> where T : INumber<T>
    {
        /// <summary>
        /// The Aggregator that stores all the other speeds to compare to
        /// </summary>
        public MaxStatAggregator<T, SpeedMeter<T>> SpeedAggregator { get; }
        /// <summary>
        /// Creates a new speed meter.
        /// </summary>
        /// <param name="timeline">The timeline that owns this meter</param>
        /// <param name="baseStat">Positive value for what the stat is at no modification</param>
        /// <param name="minValue">Minimum Ratio this stat can be modified to</param>
        /// <param name="maxValue">Maximum Ratio this stat can be modified to</param>
        /// <param name="aggregator">A stat aggregator so that speeds involved can compare to each other. Share across the whole combat</param>
        public SpeedMeter(Timeline<T> timeline, int baseStat, Rational<long> minValue, Rational<long> maxValue, MaxStatAggregator<T, SpeedMeter<T>> aggregator)
            :base(timeline, baseStat, minValue, maxValue)
        {
            SpeedAggregator = aggregator;
            SpeedAggregator.Meters.Add(this); //In order for speed to work, all speeds must be aggregated.
        }
        /// <summary>
        /// Clone constructor: the same as the normal one, but takes the UUID so it is set before the meter adds itself to the aggregator.
        /// The aggregator keeps its meters in a set that finds them by UUID, so changing the UUID after joining would leave the meter filed in the wrong place,
        /// and the aggregator's own clone would then add it a second time.
        /// </summary>
        protected SpeedMeter(Timeline<T> timeline, int baseStat, Rational<long> minValue, Rational<long> maxValue, MaxStatAggregator<T, SpeedMeter<T>> aggregator, int uuid)
            : base(timeline, baseStat, minValue, maxValue)
        {
            UUID = uuid;
            SpeedAggregator = aggregator;
            SpeedAggregator.Meters.Add(this);
        }
        /// <summary>
        /// Whether this speed is one of those the fastest is picked from. True unless it is set otherwise.
        /// Set it to false for a combatant that can't act for now (knocked out, asleep and so on), so that the others aren't measured against someone who isn't taking part,
        /// and back to true when it can act again.
        /// </summary>
        /// <remarks>A speed that doesn't count is simply not in the aggregator. It is still measured against the ones that are.</remarks>
        public bool IsCounted
        {
            get => _isCounted;
            set
            {
                _isCounted = value;
                if (value)
                {
                    SpeedAggregator.Meters.Add(this);
                }
                else
                {
                    SpeedAggregator.Meters.Remove(this);
                }
            }
        }
        private bool _isCounted = true;
        /// <summary>
        /// The speed everything is measured against: the highest of the speeds that count.
        /// For one that doesn't count and is faster than all of those (or if none count), it is its own speed, so it is never treated as faster than the fastest.
        /// </summary>
        private Rational<long> FastestSpeed
        {
            get
            {
                Rational<long> fastestCounted = SpeedAggregator.GetMaximum();
                Rational<long> own = GetModifiedStat();
                return !IsCounted && own > fastestCounted ? own : fastestCounted;
            }
        }
        /// <summary>
        /// This speed/max speed. Never use the raw speed value for delay calculations, instead only this fraction
        /// </summary>
        public Rational<long> SpeedFraction { get => GetModifiedStat() / FastestSpeed; }
        /// <summary>
        /// One over SpeedFraction, maxed out at BattleTuning.MaxDelayMagnitude (how many times larger than the delay at max speed the delay can be).
        /// This effectively means SF below 1/MaxDelayMagnitude are all the same
        /// </summary>
        public Rational<long> DelayMultiplier { get =>Rational<long>.MinMagnitude(FastestSpeed/GetModifiedStat(),BattleTuning.MaxDelayMagnitude); }
        /// <inheritdoc/>
        public override object Clone(CloneContext context)
        {
            if (context.TryGet(this, out var existingClone))
            {
                return existingClone;
            }
            if (!context.TryGet(OwningTimeline, out Timeline<T> owningTimelineClone))
            {
                throw new UnrecoverableCloneException("Owning timeline must be cloned before cloning any meters.");
            }
            if (!context.TryGet(SpeedAggregator, out var aggregatorClone))
            {
                //We must be the first speed meter to be cloned. Note that cloning the aggregator will clone all the contents, including this
                SpeedAggregator.Clone(context);
                if (context.TryGet(this, out var newClone))
                {
                    return newClone;
                }
                //One that doesn't count isn't in the aggregator, so cloning the aggregator didn't reach it. It is cloned below like any other.
                if (IsCounted || !context.TryGet<MaxStatAggregator<T, SpeedMeter<T>>>(SpeedAggregator, out aggregatorClone)) //Explicitly specify the type because by default it would see the out variable as nullable, assume that's what the type should be, and warn.
                {
                    throw new UnrecoverableCloneException("Somehow, cloning the aggregator for speed didn't clone us.");
                }
                if (aggregatorClone is null)
                {
                    throw new UnrecoverableCloneException("TryGet said it got the aggregator but it gave null"); //This should never happen but in case someone breaks TryGet, give an error.
                }
            }
            //Okay so at this point, we have everything needed for the constructor
            SpeedMeter<T> clone = new(owningTimelineClone, BaseStat, MinValue, MaxValue, aggregatorClone, UUID);
            context.Register(this, clone);

            //Update to match.
            clone._currentValue = CurrentValue - InstantChange;
            clone.AddInstantChange(InstantChange); //Set instant change and bring CurrentValue back to where it is here
            clone.IsCounted = IsCounted; //The constructor put it in the aggregator, which is wrong for one that doesn't count
            return clone;
        }
    }
}
