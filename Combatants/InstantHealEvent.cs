using CoreMetrics;
using Meters;
using System.Numerics;
using Timeline;
using Timeline.OkazoOptionalProperties;

namespace Combatants
{
    /// <summary>
    /// An event that heals a HealthMeter all at once at a set time, and is then done.
    /// Healing isn't divided by anything. When it occurs, the health meter takes as much of it as fits under its maximum, or none of it while Cursed.
    /// A knocked out combatant's health can go up this way, but that doesn't bring the combatant back.
    /// Like a card, it isn't put on the timeline automatically. Use AddEvent or AddPossibleEvent once it is made.
    /// </summary>
    /// <remarks>Claude written, Romaji approved after a comment change</remarks>
    /// <typeparam name="T">The numeric type used for the timeline</typeparam>
    public class InstantHealEvent<T> : Okazo<T>, IOkPriority, IMeterChangeEvent<T, int> where T : INumber<T>
    {
        /// <param name="meter">The health that is healed</param>
        /// <param name="amount">How much to heal. 0 or more</param>
        /// <param name="timeToEvent">How long from now until the healing. Negative for one that should have happened in the past, which makes the timeline rewind to then</param>
        /// <param name="priority">The priority of this event. InstantMeterChange unless there is a reason for another</param>
        /// <param name="owningTimeline">The timeline this is for. Must be the meter's</param>
        /// <exception cref="ArgumentOutOfRangeException">If amount is negative</exception>
        public InstantHealEvent(HealthMeter<T> meter, int amount, T timeToEvent, PriorityRank? priority, Timeline<T> owningTimeline)
        {
            if (amount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(amount), amount, "Instant healing can't be negative");
            }
            MeterAppliedTo = meter;
            Amount = amount;
            TimeToEvent = timeToEvent;
            Priority = priority;
            OwningTimeline = owningTimeline;
            OwningTimeline.Advance += OnAdvance;
        }
        ///<inheritdoc/>
        public Timeline<T> OwningTimeline { get; }
        /// <summary>
        /// The HealthMeter that is healed.
        /// </summary>
        public HealthMeter<T> MeterAppliedTo { get; }
        AbstractMeter<T, int> IMeterChangeEvent<T, int>.MeterAppliedTo => MeterAppliedTo;
        ///<inheritdoc/>
        public Okazo<T> AsOkazo => this;
        /// <summary>
        /// How much this tries to heal.
        /// </summary>
        public int Amount { get; }
        /// <summary>
        /// How much health was actually gained: less than Amount if the maximum got in the way, and 0 if the health was Cursed. 0 until it occurs.
        /// </summary>
        public int AppliedHealing { get; private set; }
        /// <summary>
        /// True once the healing has happened. After that it is off the timeline and does nothing more.
        /// </summary>
        public bool IsFinished { get; private set; }
        /// <summary>
        /// The time until the healing.
        /// </summary>
        public T TimeToEvent { get; set; }
        ///<inheritdoc/>
        public PriorityRank? Priority { get; set; }
        /// <summary>
        /// TimeToEvent as a TimeOrNever
        /// </summary>
        public override TimeOrNever<T> TimeRemaining { get => new(TimeToEvent); set { throw new InvalidOperationException("Set the time with TimeToEvent"); } }
        /// <summary>
        /// Always True
        /// </summary>
        public override bool CouldOccur { get => true; set { throw new InvalidOperationException("An InstantHealEvent always can occur."); } }
        ///<inheritdoc/>
        public override bool HaltsInstantAction { get; set; } = false;
        /// <summary>
        /// Guarantee that there's at least one difference between two events
        /// UNLESS YOU'RE A UNIT TEST, NEVER SET THIS
        /// </summary>
        public override int UUID { get; set; } = Guid.NewGuid().GetHashCode();
        /// <summary>
        /// Reduces the amount of time remaining
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="timeElapsed"></param>
        /// <exception cref="InvalidOperationException"></exception>
        public override void OnAdvance(object? sender, T timeElapsed)
        {
            if (sender != OwningTimeline)
            {
                throw new InvalidOperationException("Don't subscribe an event to a timeline it doesn't belong to.");
            }
            TimeToEvent -= timeElapsed;
        }
        /// <summary>
        /// Tells whoever is listening, then heals.
        /// </summary>
        /// <exception cref="InvalidOperationException">If the time isn't zero</exception>
        public override void Trigger()
        {
            if (TimeToEvent != T.Zero)
            {
                throw new InvalidOperationException("Events should only occur at time zero.");
            }
            InvokeOccurring();
            OwningTimeline.Advance -= OnAdvance;
            AppliedHealing = MeterAppliedTo.ApplyInstantHealing(Amount);
            IsFinished = true;
        }
        #region Cloning
        /// <summary>
        /// Standard clone method for an InstantHealEvent and subclasses. Subclasses override CreateEmptyForClone, and CopyPropertiesForClone if they have more to copy.
        /// </summary>
        /// <exception cref="UnrecoverableCloneException">Thrown when the owning timeline has not been cloned yet.</exception>
        public override object Clone(CloneContext context)
        {
            if (context.TryGet(this, out InstantHealEvent<T> existingClone))
            {
                return existingClone;
            }
            if (!context.TryGet(OwningTimeline, out Timeline<T> owningTimelineClone))
            {
                throw new UnrecoverableCloneException("Owning timeline must be cloned before cloning any events.");
            }
            InstantHealEvent<T> clone = CreateEmptyForClone(owningTimelineClone, context);
            context.Register(this, clone);
            CopyPropertiesForClone(clone, context);
            return clone;
        }
        /// <summary>
        /// Makes a new instance of this class for the cloned timeline, on the clone of the health meter.
        /// A subclass overrides this to make one of itself.
        /// </summary>
        protected virtual InstantHealEvent<T> CreateEmptyForClone(Timeline<T> owningTimeline, CloneContext context)
        {
            return new InstantHealEvent<T>(context.GetOrClone(MeterAppliedTo), Amount, TimeToEvent, Priority, owningTimeline);
        }
        /// <summary>
        /// Override this method (but always call base.CopyPropertiesForClone) in subclasses to copy any additional properties to the clone.
        /// </summary>
        /// <param name="clone">The new clone to modify. Already registered with the context</param>
        /// <param name="context">The clone context, in case you need to clone or reference clones of any other objects</param>
        protected virtual void CopyPropertiesForClone(InstantHealEvent<T> clone, CloneContext context)
        {
            clone.UUID = UUID;
            clone.HaltsInstantAction = HaltsInstantAction;
            clone.AppliedHealing = AppliedHealing;
            clone.IsFinished = IsFinished;
            if (IsFinished)
            {
                //A finished one stopped listening to the timeline, and making the clone started it listening again.
                clone.OwningTimeline.Advance -= clone.OnAdvance;
            }
        }
        #endregion
        /// <summary>
        /// Includes the UUID, meter amount and if it's applied yet
        /// </summary>
        /// <returns></returns>
        public override string ToString()
        {
            return $"{GetType().Name} (UUID: {UUID}) of {Amount} on {MeterAppliedTo}, " + (IsFinished ? $"finished having healed {AppliedHealing}" : $"in {TimeToEvent}");
        }
    }
}
