using CoreMetrics;
using System.Numerics;
using Timeline;
using Timeline.OkazoOptionalProperties;

namespace Combat
{
    /// <summary>
    /// An event that sits on the timeline for the whole fight and ends it when one side has lost. A combat has two: one watching for the players losing,
    /// one watching for them winning. It has no time to occur at (Never) until its combat says its ending is due, and then it is due at once.
    /// When it occurs it terminates the timeline with the reason the combat gives.
    /// It works out nothing itself. It asks its combat, which reads the combatants as they are, so it covers every way of going down.
    /// </summary>
    /// <remarks>
    /// It always halts instant action. Without that it would run as an instant action the moment its ending became due,
    /// ahead of events at that same moment that are already on the timeline, whatever its priority: a revive card due at the moment of the last knock out would come too late.
    /// Halting makes it wait to be sorted with everything else at that moment, so its priority decides.
    /// Claude written, Romaji approved after minor formatting changes.
    /// </remarks>
    /// <typeparam name="T">The numeric type used for the timeline</typeparam>
    /// <remarks>Like other events, it isn't put on the timeline. The combat does that when the fight starts.</remarks>
    /// <param name="combat">The combat whose ending this watches for</param>
    /// <param name="forLoss">True to watch for the players losing, false to watch for them winning</param>
    /// <param name="owningTimeline">The combat's timeline</param>
    public class FightEndWatch<T>(Combat<T> combat, bool forLoss, Timeline<T> owningTimeline) : Okazo<T>, IOkPriority where T : INumber<T>
    {
        /// <summary>
        /// The combat whose ending this watches for.
        /// </summary>
        public Combat<T> Combat { get; private set; } = combat;
        /// <summary>
        /// True if this watches for the players losing, false if it watches for them winning.
        /// </summary>
        public bool ForLoss { get; } = forLoss;
        /// <summary>
        /// What timeline is being observed
        /// </summary>
        public Timeline<T> OwningTimeline { get; } = owningTimeline;
        /// <summary>
        /// True once this has occurred, which ended the fight.
        /// </summary>
        public bool HasOccurred { get; private set; }
        /// <summary>
        /// AllPlayerKO for the one watching for a loss, NoEnemiesRemain for the one watching for a win. So a loss is judged before a win at the same moment,
        /// and both after the knock outs, deaths and revives of that moment.
        /// </summary>
        public PriorityRank? Priority => ForLoss ? PriorityRank.AllPlayerKO : PriorityRank.NoEnemiesRemain;
        /// <summary>
        /// The ending that is due right now, or null if none is.
        /// </summary>
        private TerminationType? Due => HasOccurred ? null : ForLoss ? Combat.LossDue() : Combat.WinDue();
        /// <summary>
        /// No time at all while its ending is due. Never the rest of the time.
        /// </summary>
        public override TimeOrNever<T> TimeRemaining
        {
            get => new(Due is null);
            set { throw new InvalidOperationException("When a fight ends comes from its combatants."); }
        }
        /// <summary>
        /// True until it has occurred.
        /// </summary>
        public override bool CouldOccur
        {
            get => !HasOccurred;
            set { throw new InvalidOperationException("Whether a fight can end comes from its combatants."); }
        }
        /// <summary>
        /// Always. See the remarks on the class for why.
        /// </summary>
        public override bool HaltsInstantAction
        {
            get => true;
            set
            {
                //Setting it to what it already is has to be allowed, for anything that copies it across
                if (!value)
                {
                    throw new InvalidOperationException("A fight end watch always halts instant action.");
                }
            }
        }
        /// <summary>
        /// Guarantee that there's at least one difference between two events
        /// UNLESS YOU'RE A UNIT TEST, NEVER SET THIS
        /// </summary>
        public override int UUID { get; set; } = Guid.NewGuid().GetHashCode();

        /// <summary>
        /// Time passing changes nothing about it, since it has no time to count down.
        /// </summary>
        public override void OnAdvance(object? sender, T timeElapsed)
        {
        }
        /// <summary>
        /// Tells whoever is listening, then terminates the timeline with the ending that is due.
        /// </summary>
        /// <exception cref="InvalidOperationException">If no ending is due</exception>
        public override void Trigger()
        {
            if (Due is not TerminationType reason)
            {
                throw new InvalidOperationException("Events should only occur at time zero.");
            }
            InvokeOccurring();
            HasOccurred = true;
            OwningTimeline.Terminate(reason);
        }
        #region Cloning
        /// <summary>
        /// Makes a clone for this kind of event.
        /// </summary>
        /// <param name="context"></param>
        /// <returns></returns>
        /// <exception cref="UnrecoverableCloneException"></exception>
        public override object Clone(CloneContext context)
        {
            if (context.TryGet(this, out FightEndWatch<T> existingClone))
            {
                return existingClone;
            }
            if (!context.TryGet(OwningTimeline, out Timeline<T> owningTimelineClone))
            {
                throw new UnrecoverableCloneException("Owning timeline must be cloned before cloning any events.");
            }
            FightEndWatch<T> clone = CreateEmptyForClone(owningTimelineClone, context);
            context.Register(this, clone);
            CopyPropertiesForClone(clone, context);
            return clone;
        }
        /// <summary>
        /// Makes a new instance of this class for the cloned timeline. It starts with the original's combat, which CopyPropertiesForClone swaps for the clone's.
        /// </summary>
        protected virtual FightEndWatch<T> CreateEmptyForClone(Timeline<T> owningTimeline, CloneContext context)
        {
            return new FightEndWatch<T>(Combat, ForLoss, owningTimeline);
        }
        /// <summary>
        /// Fills in a clone to match this. Override this (but always call base.CopyPropertiesForClone) in subclasses to copy any additional properties.
        /// </summary>
        protected virtual void CopyPropertiesForClone(FightEndWatch<T> clone, CloneContext context)
        {
            clone.UUID = UUID;
            clone.HasOccurred = HasOccurred;
            clone.Combat = (Combat<T>)Combat.CloneIn(context);
        }
        #endregion
        /// <summary>
        /// Notes if this waiting for the players to win or lose.
        /// </summary>
        /// <returns></returns>
        public override string ToString()
        {
            return $"{GetType().Name} (UUID: {UUID}) watching for the players {(ForLoss ? "losing" : "winning")}" + (HasOccurred ? ", which happened" : "");
        }
    }
}
