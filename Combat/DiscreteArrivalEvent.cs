using Combatants;
using CoreMetrics;
using Meters;
using System.Numerics;
using Timeline;
using Timeline.OkazoOptionalProperties;

namespace Combat
{
    /// <summary>
    /// Watches a meter that counts in whole steps (MP, Charge, Progression) for a combatant that is waiting on it. An AwaitArrivalAction makes it.
    /// When the meter reaches or passes the point, the combatant's turn comes at once.
    /// It is ArrivalEvent for the other kind of meter, which needs its own kind of threshold event. Nothing is set up to move a meter of this kind, so there is no change to stop.
    /// </summary>
    /// <remarks>
    /// Like ArrivalEvent, it only counts while the turn it would bring forward is still the one the combatant has coming, and is left on the timeline after that.
    /// Claude written, Romaji approved
    /// </remarks>
    /// <typeparam name="T">The numeric type used for the timeline</typeparam>
    /// <typeparam name="M">The numeric type the meter counts in</typeparam>
    public class DiscreteArrivalEvent<T, M> : DiscreteReachThresholdEvent<T, M> where T : INumber<T> where M : IBinaryInteger<M>
    {
        /// <summary>
        /// The combatant that is waiting.
        /// </summary>
        public Combatant<T> Waiter { get; private set; }
        /// <summary>
        /// The turn this would bring forward.
        /// </summary>
        public TurnCard<T> AwaitedTurn { get; private set; }
        /// <remarks>Like other events, it isn't put on the timeline. AwaitArrivalAction does that.</remarks>
        /// <param name="meter">The meter to watch</param>
        /// <param name="point">The point it has to reach or pass</param>
        /// <param name="waiter">The combatant that is waiting</param>
        /// <param name="awaitedTurn">The turn to bring forward, which has to be the one the combatant has scheduled</param>
        /// <param name="owningTimeline">The combat's timeline</param>
        public DiscreteArrivalEvent(LinearDiscreteMeter<T, M> meter, M point, Combatant<T> waiter, TurnCard<T> awaitedTurn, Timeline<T> owningTimeline)
            : base(meter, point, PriorityRank.MeterTriggerInstant, owningTimeline)
        {
            Waiter = waiter;
            AwaitedTurn = awaitedTurn;
        }
        /// <summary>
        /// Clone constructor: carries over the clone-only state.
        /// </summary>
        protected DiscreteArrivalEvent(LinearDiscreteMeter<T, M> meter, M point, Combatant<T> waiter, TurnCard<T> awaitedTurn, Timeline<T> owningTimeline, bool instantFlag, bool allowNegative)
            : base(meter, point, PriorityRank.MeterTriggerInstant, owningTimeline, instantFlag, allowNegative)
        {
            Waiter = waiter;
            AwaitedTurn = awaitedTurn;
        }
        /// <summary>
        /// False once the turn this would bring forward is no longer the one the combatant has coming.
        /// </summary>
        public override bool CouldOccur { get => base.CouldOccur && ArrivalWorking.IsStillAwaited(Waiter, AwaitedTurn); set => base.CouldOccur = value; }
        /// <summary>
        /// Brings the turn this is associated with forward
        /// </summary>
        public override void Trigger()
        {
            base.Trigger();
            ArrivalWorking.BringTurnForward(Waiter, AwaitedTurn);
        }
        #region Cloning
        /// <summary>
        /// Creates a DiscreteArrivalEvent boxed in a ReachThresholdEvent
        /// </summary>
        /// <param name="owningTimeline"></param>
        /// <param name="context"></param>
        /// <returns></returns>
        protected override ReachThresholdEvent<T, M> CreateEmptyForClone(Timeline<T> owningTimeline, CloneContext context)
        {
            //The combatant and its turn are the original's here. CopyPropertiesForClone swaps them for the clones.
            return new DiscreteArrivalEvent<T, M>(context.GetOrClone(OwningMeter), ThresholdPoint, Waiter, AwaitedTurn, owningTimeline, _instantFlag, _allowNegative);
        }
        /// <inheritdoc/>
        protected override void CopyPropertiesForClone(ReachThresholdEvent<T, M> clone, CloneContext context)
        {
            if (clone is not DiscreteArrivalEvent<T, M> arrivalClone)
            {
                throw new UnrecoverableCloneException("Somehow, we cloned a DiscreteArrivalEvent and got a different type back. This should never happen.");
            }
            //Before the base copies CouldOccur, which reads these
            arrivalClone.Waiter = (Combatant<T>)context.GetOrClone<AbstractCombatant<T>>(Waiter);
            arrivalClone.AwaitedTurn = (TurnCard<T>)context.GetOrClone<BaseCard<T>>(AwaitedTurn);
            base.CopyPropertiesForClone(clone, context);
            //The base copied what CouldOccur came to, which is false for one whose turn has come. What was set on the original is what should carry over.
            arrivalClone.CouldOccur = base.CouldOccur;
        }
        #endregion
        /// <summary>
        /// Notes what slot is waiting in addition to the subclass information
        /// </summary>
        /// <returns></returns>
        public override string ToString()
        {
            return $"Slot {Waiter.UUID} waiting for trigger:" + base.ToString();
        }
    }
}
