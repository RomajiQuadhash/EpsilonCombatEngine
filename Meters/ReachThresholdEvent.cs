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
    /// Event triggered by a threshold being reached on a continuous meter (or instantaneous meter)
    /// </summary>
    /// <typeparam name="T">The numeric type used for the timeline</typeparam>
    /// <typeparam name="M">The numeric type used for the associated meter. Should be at least as precise as T if derivative is not always 0</typeparam>
    public class ReachThresholdEvent<T, M> : AbstractThresholdEvent<T, M> where T : INumber<T> where M : INumber<M>
    {
        /// <summary>
        /// The meter this event is watching. Note that if this is a discrete meter, you should use a discrete threshold event and not a ReachThresholdEvent.
        /// </summary>
        protected AbstractMeter<T, M> _owningMeter;
        /// <summary>
        /// If this event can be in the past (negative time remaining) or if it should only be in the future.Shouldn't be set by outside code, but can be set by subclasses that need to adjust how skipping past a threshold works.
        /// </summary>
        protected bool _allowNegative;
        /// <summary>
        /// Set to true if we changed instantly.
        /// </summary>
        protected bool _instantFlag;
        /// <summary>
        /// Set if we are subscribed properly
        /// </summary>
        protected bool _properlySubscribed;
        /// <summary>
        /// Set when the timeline moved forward by exactly the time this event had worked out, so the meter is at the threshold as far as this event goes.
        /// Rounding in the meter's own arithmetic can leave its value a hair to either side of the threshold (a double meter, or any meter on a double timeline),
        /// and without this the event would see a tiny amount of time still left, or already gone, when the timeline comes to trigger it.
        /// Never set on a whole-number timeline, where an event's time has its fraction dropped and arriving early is expected.
        /// </summary>
        protected bool _arrived;
        /// <summary>
        /// The time most recently worked out from where the meter is and how fast it is moving. Kept so that arriving can be recognized.
        /// </summary>
        private TimeOrNever<T> _predictedTime = new(true);
        /// <summary>
        /// The meter's value when _predictedTime was worked out.
        /// </summary>
        private M _predictedFrom = M.Zero;
        /// <summary>
        /// True if the timeline's number type has nothing between whole numbers.
        /// </summary>
        private static readonly bool TimeIsWholeNumbers = T.One / (T.One + T.One) == T.Zero;
        /// <summary>
        /// Creates a ReachThresholdEvent that will trigger when the owning meter reaches the threshold point, with the given priority and on the given timeline.
        /// </summary>
        /// <param name="owningMeter">What meter this event is watching</param>
        /// <param name="thresholdPoint">The threshold value to watch for</param>
        /// <param name="priority">The priority of this event</param>
        /// <param name="owningTimeline">The timeline this event belongs to</param>
        public ReachThresholdEvent(AbstractMeter<T, M> owningMeter, M thresholdPoint, PriorityRank? priority, Timeline<T> owningTimeline)
    : this(owningMeter, thresholdPoint, priority, owningTimeline, instantFlag: false, allowNegative: false) { }
        /// <summary>
        /// Clone constructor: carries over the clone-only state.
        /// </summary>
        protected ReachThresholdEvent(AbstractMeter<T, M> owningMeter, M thresholdPoint, PriorityRank? priority, Timeline<T> owningTimeline, bool instantFlag, bool allowNegative)
        {
            _owningMeter = owningMeter;
            ThresholdPoint = thresholdPoint;
            SettablePriority = priority;
            OwningTimeline = owningTimeline;
            _instantFlag = instantFlag;
            _allowNegative = allowNegative;
            SubscribeToAll();
        }
        /// <summary>
        /// Called on construction and should be called again if adding back to the Timeline
        /// </summary>
        public void SubscribeToAll()
        {
            OwningMeter.InstantChangeEvt += OnInstantChange;
            OwningMeter.ContinuousChangeEvt += OnContinuousChange;
            OwningTimeline.Advance += OnAdvance; //This doesn't do anything here, but we should always do it for events.
            _properlySubscribed = true;
        }
        /// <summary>
        /// The priority of this event, since Priority doesn't have a setter
        /// </summary>
        public PriorityRank? SettablePriority { get; set; }
        /// <summary>
        /// What the meter should be at for this event to trigger.
        /// </summary>
        public override M ThresholdPoint { get; set; }
        /// <summary>
        /// What timeline this event belongs to.
        /// </summary>
        public Timeline<T> OwningTimeline { get; }
        ///<inheritdoc/>
        public override PriorityRank? Priority => SettablePriority;

        /// <summary>
        /// What meter is this for? Note, assumes a continuous meter.
        /// </summary>
        public override AbstractMeter<T, M> OwningMeter => _owningMeter;
        /// <inheritdoc/>
        public override TransitionData<M>? TransitionData { get {
                TimeOrNever<T> timeRemaining = ComputeTimeRemaining();
                if (timeRemaining.IsNever)
                {
                    return null;
                }
                if (T.IsZero(timeRemaining.Time))
                {
                    if (_owningMeter.DidInstantlyCross(ThresholdPoint, true))
                    {
                        return new(_owningMeter.InstantChange, _owningMeter.CurrentValue, _owningMeter.Derivative, _owningMeter.Range, ThresholdPoint);
                    }
                    //Due now, but not from an instant change the meter still remembers. Either the time was rounded down to 0 on a whole-number timeline,
                    //or the instant change that made this due was forgotten when another event at the same moment occurred first (the meter forgets on every advance, even one of 0).
                    //What the meter remembers now is no use, so this goes by how fast the meter is moving, or says nothing if it isn't moving.
                    if (M.IsZero(_owningMeter.Derivative))
                    {
                        return null;
                    }
                }
                return new(M.Zero, ThresholdPoint, _owningMeter.Derivative, _owningMeter.Range, ThresholdPoint);
            } }
        /// <inheritdoc/>
        public override bool HaltsInstantAction { get; set; }
        /// <summary>
        /// Guarantee that there's at least one difference between two transition events
        /// UNLESS YOU'RE A UNIT TEST, NEVER SET THIS
        /// </summary>
        public override int UUID { get; set; } = Guid.NewGuid().GetHashCode();
        /// <inheritdoc/>
        public override void Trigger()
        {
            if (ComputeTimeRemaining() != new TimeOrNever<T>(false)) //Time of 0
            {
                throw new InvalidOperationException("Events should only occur at time zero.");
            }
            InvokeOccurring();

            //Unsubscribe the event (use SubscribeToAll if adding again)
            OwningTimeline.Advance -= OnAdvance;
            OwningMeter.InstantChangeEvt -= OnInstantChange;
            OwningMeter.ContinuousChangeEvt -= OnContinuousChange;
            _properlySubscribed = false;

            //Reset information
            _instantFlag = false;
            _allowNegative = false;
            _arrived = false;
            _predictedTime = new(true);
        }

        /// <summary>
        /// Standard clone method for a ReachThresholdEvent and subclasses. Subclasses override CreateEmptyForClone, and CopyPropertiesForClone if they have more to copy.
        /// </summary>
        /// <exception cref="UnrecoverableCloneException">Thrown when the owning timeline has not been cloned yet.</exception>
        public override object Clone(CloneContext context)
        {
            if (context.TryGet(this, out ReachThresholdEvent<T, M> existing)) return existing;
            if (!context.TryGet(OwningTimeline, out Timeline<T> clonedTimeline))
                throw new UnrecoverableCloneException("Timeline must be cloned before its threshold event.");
            ReachThresholdEvent<T, M> clone = CreateEmptyForClone(clonedTimeline, context);
            context.Register(this, clone);
            CopyPropertiesForClone(clone, context);
            return clone;
        }
        /// <summary>
        /// Makes a new instance of this class for the cloned timeline, on the clone of the meter, with the threshold, the priority and the clone-only state this has.
        /// A subclass overrides this to make one of itself with its own clone constructor.
        /// </summary>
        /// <param name="owningTimeline">The timeline that should own the clone</param>
        /// <param name="context">The clone context, for getting the clone of the meter</param>
        protected virtual ReachThresholdEvent<T, M> CreateEmptyForClone(Timeline<T> owningTimeline, CloneContext context)
        {
            return new ReachThresholdEvent<T, M>(context.GetOrClone(OwningMeter), ThresholdPoint, Priority, owningTimeline, _instantFlag, _allowNegative);
        }
        /// <summary>
        /// Override this method (but always call base.CopyPropertiesForClone) in subclasses to copy any additional properties to the clone.
        /// </summary>
        /// <param name="clone">The new clone to modify. Already registered with the context</param>
        /// <param name="context">The clone context, in case you need to clone or reference clones of any other objects</param>
        protected virtual void CopyPropertiesForClone(ReachThresholdEvent<T, M> clone, CloneContext context)
        {
            clone.UUID = UUID;
            clone.HaltsInstantAction = HaltsInstantAction;
            clone.Direction = Direction;
            clone.CouldOccur = CouldOccur;
            clone._arrived = _arrived;
            clone._predictedTime = _predictedTime;
            clone._predictedFrom = _predictedFrom;
        }
        /// <summary>
        /// Doesn't do anything here but is required by Okazo. The timeline will call this when it advances, and the meter will update its value and raise OnInstantChange or OnContinuousChange if it changed, which will then update the event's state.
        /// </summary>
        /// <param name="sender">The timeline that called this method</param>
        /// <param name="timeElapsed">The time that has elapsed since the last update</param>
        /// <exception cref="InvalidOperationException">If the sender is not the owning timeline or the event is not properly subscribed</exception>
        public override void OnAdvance(object? sender, T timeElapsed)
        {
            if (sender != OwningTimeline)
            {
                throw new InvalidOperationException("Don't subscribe an event to a timeline it doesn't belong to.");
            }
            if (_properlySubscribed==false)
            {
                throw new InvalidOperationException("Subscribe only with SubscribeToAll");
            }
            //Mostly we don't do anything else, since we recalculate based on the meter and its events.
            //The exception is arriving after so little time that the meter's value couldn't change, since then the meter has nothing to report.
            if (IsArrival(timeElapsed, OwningMeter.CurrentValue) && !T.IsZero(timeElapsed))
            {
                _arrived = true;
            }
        }
        /// <summary>
        /// True if the timeline just moved by exactly the time this event had worked out, starting from the value it was worked out from.
        /// Always false on a whole-number timeline.
        /// </summary>
        /// <param name="timeElapsed">How far the timeline moved</param>
        /// <param name="valueBefore">What the meter was before it moved</param>
        private bool IsArrival(T timeElapsed, M valueBefore)
        {
            return !TimeIsWholeNumbers && !_predictedTime.IsNever && valueBefore == _predictedFrom && timeElapsed == _predictedTime.Time;
        }
        /// <summary>
        /// String representation of the event, for debugging purposes. Shows the type, UUID, threshold point, owning meter, direction (if not both), and an estimate time to event.
        /// </summary>
        /// <returns></returns>
        public override string? ToString()
        {
            return $"{GetType()} (UUID: {UUID}) with ThresholdPoint {ThresholdPoint}, OwningMeter {OwningMeter},"
                +(Direction!=ThresholdDirection.Both ? $" Direction {Direction},": "")
                +$" and an estimate time to event of {ComputeTimeRemaining()}";
        }
        /// <inheritdoc/>
        protected override TimeOrNever<T> ComputeTimeRemaining()
        {
            _predictedTime = new(true); //Only the last line gives a time that moving the timeline by counts as arriving
            if (_instantFlag)
            {
                return new(false); //An instant change has told us we should occur as soon as possible
            }
            if (OwningMeter.Derivative < M.Zero && Direction==ThresholdDirection.Up)
            {
                //If it is going down, it can't cross through going up
                return new(true);
            }
            if (OwningMeter.Derivative > M.Zero && Direction==ThresholdDirection.Down)
            {
                //If it is going up, it can't cross through going down
                return new(true);
            }
            if (_arrived)
            {
                //The meter is at the threshold, give or take rounding. Checked after the two above, so turning the meter around still means Never.
                return new(false);
            }
            if (Direction != ThresholdDirection.Both && M.IsZero(OwningMeter.Derivative) && OwningMeter.CurrentValue != ThresholdPoint)
            {
                //A meter that isn't changing only reaches a threshold it isn't sitting on by jumping over it,
                //and the meter reports that whichever way the jump went. It only counts here if it went the right way.
                int jumpDirection = M.Sign(OwningMeter.InstantChange);
                if ((jumpDirection < 0 && Direction == ThresholdDirection.Up) || (jumpDirection > 0 && Direction == ThresholdDirection.Down))
                {
                    return new(true);
                }
            }
            _predictedFrom = OwningMeter.CurrentValue;
            _predictedTime = OwningMeter.ThresholdReach(ThresholdPoint, _allowNegative);
            return _predictedTime;
        }
        /// <summary>
        /// Called when an instant change occurs on the owning meter. Checks if the change crossed the threshold and sets the instant flag if so.
        /// </summary>
        /// <param name="sender">The meter that owns this event</param>
        /// <param name="before">The value before the change</param>
        /// <param name="after">The value after the change</param>
        /// <exception cref="InvalidOperationException">If the sender is not the owning meter or the event is not properly subscribed</exception>
        protected override void OnInstantChange(object sender, M before, M after)
        {
            if (sender != OwningMeter)
            {
                throw new InvalidOperationException($"Sender {sender} must be the OwningMeter {OwningMeter}." +
                                                "Don't manually subscribe to other objects");
            }
            if (_properlySubscribed == false)
            {
                throw new InvalidOperationException("Subscribe only with SubscribeToAll");
            }
            if (_arrived)
            {
                //The meter was at the threshold, so the change starts from there whatever rounding left its value as.
                before = ThresholdPoint;
                _arrived = false;
            }
            if (M.Sign(before-ThresholdPoint)*M.Sign(after-ThresholdPoint) > 0)
            {
                //No crossing or touching has occurred.
                return;
            }
            int changeDir=M.Sign(after-before);
            if (changeDir==-1 && Direction == ThresholdDirection.Up)
            {
                //We moved downward, so we should wipe marking it at all, since we only care about going up
                _instantFlag = false;
                return;
            }
            if (changeDir==1 && Direction== ThresholdDirection.Down)
            {
                //We moved upward, so we should wipe marking it at all, since we only care about going down
                _instantFlag = false;
                return;
            }
            _instantFlag=true; //We crossed or touched and the direction doesn't nullify it.
        }
        /// <summary>
        /// Raised after the meter has changed continuously. Checks if the change crossed the threshold and allows negative time remaining if so.
        /// </summary>
        /// <param name="sender">The meter that owns this event</param>
        /// <param name="timeElapsed">The time that has elapsed</param>
        /// <param name="before">The value before the change</param>
        /// <param name="after">The value after the change</param>
        /// <exception cref="InvalidOperationException">If the sender is not the owning meter or the event is not properly subscribed</exception>
        protected override void OnContinuousChange(object sender, T timeElapsed, M before, M after)
        {
            if (sender != OwningMeter)
            {
                throw new InvalidOperationException($"Sender {sender} must be the OwningMeter {OwningMeter}." +
                                                "Don't manually subscribe to other objects");
            }
            if (_properlySubscribed == false)
            {
                throw new InvalidOperationException("Subscribe only with SubscribeToAll");
            }
            //Default: Don't allow negative
            _allowNegative = false;
            //The timeline moved by exactly the time worked out from the value the meter had, so this is the meter arriving.
            _arrived = IsArrival(timeElapsed, before);
            if (_arrived)
            {
                return;
            }
            if (after<ThresholdPoint && Direction == ThresholdDirection.Up)
            {
                return; //We are below afterwards when we should move up
            }
            if (after>ThresholdPoint && Direction == ThresholdDirection.Down)
            {
                return; //We are above afterwards when we should be moving down
            }
            if (M.Sign(before - ThresholdPoint) * M.Sign(after - ThresholdPoint) > 0)
            {
                return; //We didn't cross so no negative
            }
            TimeOrNever<T> anticipatedTimeRemaining = OwningMeter.ThresholdReach(ThresholdPoint, true);
            if (new TimeOrNever<T>(-timeElapsed).CompareTo(anticipatedTimeRemaining)<=0)
            {
                //This means if we allowed negative, the value would be, at earliest, before advancing.
                _allowNegative = true;
            }
        }
    }
}
