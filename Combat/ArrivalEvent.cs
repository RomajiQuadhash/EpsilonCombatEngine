using Combatants;
using CoreMetrics;
using Meters;
using System.Numerics;
using Timeline;
using Timeline.OkazoOptionalProperties;

namespace Combat
{
    /// <summary>
    /// Watches a meter that changes smoothly (Vibe) for a combatant that is waiting on it. An AwaitArrivalAction makes it.
    /// When the meter reaches or passes the point, the combatant's turn comes at once, and the change that was moving the meter stops.
    /// </summary>
    /// <remarks>
    /// The combatant already has its turn scheduled for when the time it allowed runs out. This only brings that turn forward.
    /// So it only counts for as long as that same turn is still the one the combatant has coming: once the turn has come, or has been taken away
    /// (the combatant went down, or left), this can't occur any more. Like a death watch that is no longer wanted, it is left on the timeline, where it does nothing.
    /// Claude written, Romaji approved
    /// </remarks>
    /// <typeparam name="T">The numeric type used for the timeline</typeparam>
    /// <typeparam name="M">The numeric type the meter counts in</typeparam>
    public class ArrivalEvent<T, M> : ReachThresholdEvent<T, M> where T : INumber<T> where M : INumber<M>
    {
        /// <summary>
        /// The combatant that is waiting.
        /// </summary>
        public Combatant<T> Waiter { get; private set; }
        /// <summary>
        /// The turn this would bring forward.
        /// </summary>
        public TurnCard<T> AwaitedTurn { get; private set; }
        /// <summary>
        /// The change that is moving the meter while the combatant waits, which stops when the meter arrives. Null if nothing was set up to move it.
        /// </summary>
        public TimedTempChange<T, M>? Change { get; private set; }
        /// <remarks>Like other events, it isn't put on the timeline. AwaitArrivalAction does that.</remarks>
        /// <param name="meter">The meter to watch</param>
        /// <param name="point">The point it has to reach or pass</param>
        /// <param name="waiter">The combatant that is waiting</param>
        /// <param name="awaitedTurn">The turn to bring forward, which has to be the one the combatant has scheduled</param>
        /// <param name="change">The change that is moving the meter meanwhile. Null for none</param>
        /// <param name="owningTimeline">The combat's timeline</param>
        public ArrivalEvent(AbstractMeter<T, M> meter, M point, Combatant<T> waiter, TurnCard<T> awaitedTurn, TimedTempChange<T, M>? change, Timeline<T> owningTimeline)
            : base(meter, point, PriorityRank.MeterTriggerInstant, owningTimeline)
        {
            Waiter = waiter;
            AwaitedTurn = awaitedTurn;
            Change = change;
        }
        /// <summary>
        /// Clone constructor: carries over the clone-only state.
        /// </summary>
        protected ArrivalEvent(AbstractMeter<T, M> meter, M point, Combatant<T> waiter, TurnCard<T> awaitedTurn, TimedTempChange<T, M>? change, Timeline<T> owningTimeline,
            bool instantFlag, bool allowNegative)
            : base(meter, point, PriorityRank.MeterTriggerInstant, owningTimeline, instantFlag, allowNegative)
        {
            Waiter = waiter;
            AwaitedTurn = awaitedTurn;
            Change = change;
        }
        /// <summary>
        /// False once the turn this would bring forward is no longer the one the combatant has coming.
        /// </summary>
        public override bool CouldOccur { get => base.CouldOccur && ArrivalWorking.IsStillAwaited(Waiter, AwaitedTurn); set => base.CouldOccur = value; }
        /// <summary>
        /// Triggering moves the next turn event to start right now
        /// </summary>
        public override void Trigger()
        {
            base.Trigger();
            ArrivalWorking.BringTurnForward(Waiter, AwaitedTurn);
            //A change that is applied is waiting to be removed, and no time left to wait means it is removed now
            if (Change is { LifeCyclePhase: ApplyOrRemove.Remove } applied)
            {
                applied.TimeToEvent = T.Zero;
            }
        }
        #region Cloning
        /// <summary>
        /// Creates an Arrival event for cloning. 
        /// </summary>
        /// <param name="owningTimeline"></param>
        /// <param name="context"></param>
        /// <returns></returns>
        protected override ReachThresholdEvent<T, M> CreateEmptyForClone(Timeline<T> owningTimeline, CloneContext context)
        {
            //The combatant, its turn and the change are the original's here. CopyPropertiesForClone swaps them for the clones.
            //This is so we register as soon as possible
            return new ArrivalEvent<T, M>(context.GetOrClone(OwningMeter), ThresholdPoint, Waiter, AwaitedTurn, Change, owningTimeline, _instantFlag, _allowNegative);
        }
        /// <summary>
        /// Bring over the properties we filled temporarily earlier
        /// </summary>
        /// <param name="clone"></param>
        /// <param name="context"></param>
        /// <exception cref="UnrecoverableCloneException"></exception>
        protected override void CopyPropertiesForClone(ReachThresholdEvent<T, M> clone, CloneContext context)
        {
            if (clone is not ArrivalEvent<T, M> arrivalClone)
            {
                throw new UnrecoverableCloneException("Somehow, we cloned an ArrivalEvent and got a different type back. This should never happen.");
            }
            //Before the base copies CouldOccur, which reads these
            arrivalClone.Waiter = (Combatant<T>)context.GetOrClone<AbstractCombatant<T>>(Waiter);
            arrivalClone.AwaitedTurn = (TurnCard<T>)context.GetOrClone<BaseCard<T>>(AwaitedTurn);
            arrivalClone.Change = Change is null ? null : (TimedTempChange<T, M>)context.GetOrClone<AbstractTempChange<T, M>>(Change);
            base.CopyPropertiesForClone(clone, context);
            //The base copied what CouldOccur came to, which is false for one whose turn has come. What was set on the original is what should carry over.
            arrivalClone.CouldOccur = base.CouldOccur;
        }
        #endregion
        /// <summary>
        /// Explains the slot left waiting and then the base information
        /// </summary>
        /// <returns></returns>
        public override string ToString()
        {
            return $"Slot {Waiter.UUID} waiting on trigger from: " + base.ToString();
        }
    }
}
