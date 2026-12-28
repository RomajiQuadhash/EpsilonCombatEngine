using CoreMetrics;
using Meters;
using Rationalz;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Timeline;
using Timeline.OkazoOptionalProperties;

namespace Combatants
{
    /// <summary>
    /// The bare minimum of a combatant: health, speed, and whether it is up, knocked out or dead.
    /// It has no Guard of its own, no attack and none of the other stats. Classes that add those are built on this, the way Card is built on BaseCard.
    /// It makes no decisions, and it is the same whether a player or an AI is in control of it.
    /// Everything else an AbstractCombatant has is here as a stand-in that does nothing: it reads as empty, null or false, and setting it is ignored.
    /// Each one says so. A subclass that implements one of them overrides it.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    /// <typeparam name="T">The numeric type used for the timeline</typeparam>
    public class BaseCombatant<T> : AbstractCombatant<T> where T : INumber<T>
    {
        /// <summary>
        /// The meter behind this combatant's health. Changes to health are made to this, whatever state the combatant is in.
        /// What the combatant counts as having is Health, which hides this while it is knocked out or dead.
        /// </summary>
        public override HealthMeter<T> HealthMeter { get; }
        /// <summary>
        /// How fast the combatant is, compared with the fastest in the combat. Made by this combatant from the speed stat it was given.
        /// </summary>
        public override SpeedMeter<T> Speed { get; }
        /// <summary>
        /// True if a player decides what this combatant does. False unless it is set as the combatant is made, which is the only time it can be.
        /// It only picks priorities, since the timeline orders a player's knock out, death, bleeding and turn differently from anyone else's.
        /// </summary>
        /// <remarks>
        /// The constructor has already put the knock out event on the timeline by the time this is set, so setting it gives that event its priority again.
        /// </remarks>
        public override bool IsPlayerControlled
        {
            get => _isPlayerControlled;
            init
            {
                _isPlayerControlled = value;
                if (PendingKnockOut is not null)
                {
                    PendingKnockOut.SettablePriority = KnockOutPriority;
                }
            }
        }
        private readonly bool _isPlayerControlled;
        /// <summary>
        /// The priority this combatant's knock out events are given: PlayerKO if a player controls it, EnemyKO if not.
        /// </summary>
        public PriorityRank KnockOutPriority => IsPlayerControlled ? PriorityRank.PlayerKO : PriorityRank.EnemyKO;
        /// <summary>
        /// Whether Kill does anything. Might be set per combatant or per battle (a human enemy that can't be killed while the aliens can).
        /// </summary>
        public override bool CanBeKilled { get; set; }
        /// <summary>
        /// Whether the combatant is up, knocked out or dead.
        /// </summary>
        public CombatantState State { get; protected set; } = CombatantState.Up;
        /// <summary>
        /// The health this combatant counts as having: what the health meter says while it is up, and 0 while it is knocked out or dead.
        /// </summary>
        /// <remarks>
        /// The meter itself is not protected while the combatant is down. An instant heal still changes it.
        /// But that changes nothing about the combatant, since this stays 0 and only Revive brings it back.
        /// </remarks>
        public int Health => State == CombatantState.Up ? HealthMeter.CurrentValue : 0;
        /// <summary>
        /// True if the combatant has been knocked out and not revived.
        /// </summary>
        public override bool IsKOd => State == CombatantState.KnockedOut;
        /// <summary>
        /// True if the combatant is dead. Nothing brings it back.
        /// </summary>
        public override bool IsDead => State == CombatantState.Dead;
        /// <summary>
        /// True if the combatant is up and hasn't left the fight, so it is able to do things.
        /// </summary>
        public override bool IsActive => State == CombatantState.Up && !HasLeft;
        /// <summary>
        /// True once Leave has been called. A combatant that has left takes no further part: nothing is scheduled for it, nothing happens to it,
        /// and it can't be knocked out, killed or revived. It never comes back. Whatever takes its place is a different combatant.
        /// </summary>
        public bool HasLeft { get; protected set; }
        /// <summary>
        /// The event that will knock this combatant out when its health falls to 0. Null while it is knocked out or dead.
        /// It occurs once. Reviving makes a new one.
        /// </summary>
        /// <remarks>Something that wants to know when this combatant is knocked out can listen to this, and to the new one after each revive.</remarks>
        public DiscreteReachThresholdEvent<T, int>? PendingKnockOut { get; protected set; }

        /// <summary>
        /// Creates a combatant that is up, makes its speed meter, and puts the event that will knock it out on the timeline.
        /// </summary>
        /// <param name="healthMeter">The meter for this combatant's health. The combatant is on this meter's timeline</param>
        /// <param name="speedAggregator">What every speed in the combat is compared through. Share one across the whole combat</param>
        /// <param name="speedStat">The speed with no buffs or debuffs. More than 0</param>
        /// <param name="minSpeedRatio">The lowest Ratio the speed can be debuffed to. 0 or less</param>
        /// <param name="maxSpeedRatio">The highest Ratio the speed can be buffed to. 0 or more</param>
        [SetsRequiredMembers]
        public BaseCombatant(HealthMeter<T> healthMeter, MaxStatAggregator<T, SpeedMeter<T>> speedAggregator, int speedStat, Rational<long> minSpeedRatio, Rational<long> maxSpeedRatio)
            : this(healthMeter, new SpeedMeter<T>(healthMeter.OwningTimeline, speedStat, minSpeedRatio, maxSpeedRatio, speedAggregator), false)
        {
            WatchForKnockOut();
        }
        /// <summary>
        /// Constructor that only sets what it is given, for the public constructor and for clones. It puts nothing on the timeline.
        /// </summary>
        /// <param name="healthMeter">The meter for this combatant's health</param>
        /// <param name="speed">This combatant's speed meter, already made</param>
        /// <param name="isPlayerControlled">True if a player decides what this combatant does</param>
        [SetsRequiredMembers]
        protected BaseCombatant(HealthMeter<T> healthMeter, SpeedMeter<T> speed, bool isPlayerControlled)
        {
            OwningTimeline = healthMeter.OwningTimeline;
            HealthMeter = healthMeter;
            Speed = speed;
            _isPlayerControlled = isPlayerControlled;
        }

        #region Combat stats
        /// <summary>
        /// The combat stats this combatant has, whichever of its parts holds them:
        /// Speed (the same meter the Speed property gives), Defense (which the health meter divides damage by),
        /// and GuardStrength if the health meter was made with a Guard.
        /// Made new each time it is read, so adding to or removing from it changes nothing.
        /// </summary>
        /// <remarks>
        /// Setting it is ignored. This combatant's stats are the ones its meters were made with.
        /// For anything about timing, use the Speed property and not the Speed entry here, which is only the raw speed.
        /// </remarks>
        public override IDictionary<CombatStats, StatModificationMeter<T>> ChangeableStats
        {
            get
            {
                Dictionary<CombatStats, StatModificationMeter<T>> stats = new()
                {
                    [CombatStats.Speed] = Speed,
                    [CombatStats.Defense] = HealthMeter.Defense
                };
                if (HealthMeter.GuardStrength is not null)
                {
                    stats[CombatStats.GuardStrength] = HealthMeter.GuardStrength;
                }
                return stats;
            }
            set { }
        }
        /// <summary>
        /// The meters this combatant has besides health: the Guard meter, if the health meter was made with one.
        /// Made new each time it is read, so adding to or removing from it changes nothing.
        /// </summary>
        /// <remarks>Setting it is ignored.</remarks>
        public override IDictionary<MeterTypes, IMeter<T>> AdditionalMeters
        {
            get
            {
                Dictionary<MeterTypes, IMeter<T>> meters = [];
                if (HealthMeter.Guard is not null)
                {
                    meters[MeterTypes.Guard] = HealthMeter.Guard;
                }
                return meters;
            }
            set { }
        }
        #endregion
        #region Not implemented here
        //Everything in this region is a stand-in. It reads as empty, null or false, and setting or calling it does nothing.
        /// <summary>
        /// Not implemented in BaseCombatant: it never bleeds, so this is always false.
        /// </summary>
        public override bool IsBleeding => false;
        /// <summary>
        /// True if the combatant is up but can't act. In BaseCombatant the one way that happens is having left the fight.
        /// </summary>
        public override bool IsOtherwiseIncapacitated => State == CombatantState.Up && HasLeft;
        /// <summary>
        /// Not implemented in BaseCombatant: it has no status effects. Always empty, made new each time it is read, and setting it is ignored.
        /// </summary>
        public override IDictionary<StatusEffects, AbstractCombatant<T>?> StatusEffects { get => new Dictionary<StatusEffects, AbstractCombatant<T>?>(); set { } }
        /// <summary>
        /// Not implemented in BaseCombatant: it takes no turns. Always null, and setting it is ignored.
        /// </summary>
        public override AbstractTurnCard<T, AbstractCombatant<T>>? TurnCard { get => null; set { } }
        /// <summary>
        /// The holder for whose turn it is. A combat gives every combatant the same one as they are made.
        /// A combatant that isn't given one has a holder of its own that nothing else shares. BaseCombatant takes no turns, so it never claims it.
        /// </summary>
        public override CurrentTurnHolder<AbstractCombatant<T>> TurnHolder { get => _turnHolder; init => _turnHolder = value; }
        private CurrentTurnHolder<AbstractCombatant<T>> _turnHolder = new();
        /// <summary>
        /// Not implemented in BaseCombatant: it does nothing about events it is told of.
        /// </summary>
        public override void OnOccur(object _, Okazo<T> okazo)
        {
        }
        /// <summary>
        /// Not implemented in BaseCombatant: it has no events specific to itself
        /// </summary>
        protected override void OnOccurSelf(object _, Okazo<T> okazo)
        {
            if (HasLeft)
            {
                return; //Nothing happens to one that has left
            }
            if (ReferenceEquals(okazo, PendingKnockOut))
            {
                PendingKnockOut = null;
                if (State == CombatantState.Up)
                {
                    State = CombatantState.KnockedOut;
                    UpdateSpeedCounting();
                    OnKnockedOut();
                }
            }
            else if (okazo.GetType() == typeof(Card<T, int>))
            {
                //A revive card, which is the only plain card with a number for a face that this combatant listens to this way.
                //The type is checked exactly since other cards a subclass makes can be cards with a number for a face too.
                //The revive card is the event for this revive, so no card is made for it.
                bool wasFromItsOwnEvent = _fromItsOwnEvent;
                _fromItsOwnEvent = true;
                try
                {
                    Revive(((Card<T, int>)okazo).Face);
                }
                finally
                {
                    _fromItsOwnEvent = wasFromItsOwnEvent;
                }
            }
        }
        /// <summary>
        /// Makes this combatant's speed count towards who is fastest only while it can act (IsActive).
        /// Called whenever that may have changed.
        /// </summary>
        protected void UpdateSpeedCounting()
        {
            Speed.IsCounted = IsActive;
        }
        #endregion
        #region Going down and coming back
        /// <summary>
        /// True while this combatant is being knocked out, killed or revived by one of its own events on the timeline.
        /// That event is what shows the change, so no card is made for it.
        /// </summary>
        private bool _fromItsOwnEvent;
        /// <summary>
        /// Puts a card on the timeline, to occur right now, for a change of state that no event on the timeline caused:
        /// something called KnockOut, Kill or Revive directly. Every way of going down or coming back then has an event that occurred for it.
        /// Does nothing when the change did come from one of this combatant's own events, which is already that event.
        /// </summary>
        /// <remarks>
        /// The state has already changed by the time the card occurs. The card is for showing the change and for anything that wants to listen for it.
        /// No card is made if the timeline can't take one right now (it has terminated, say).
        /// </remarks>
        /// <param name="change">What happened to this combatant</param>
        protected void ShowStateChange(CombatantStateChange change)
        {
            if (_fromItsOwnEvent)
            {
                return;
            }
            if (OwningTimeline.Phase is TimelinePhase.Open or TimelinePhase.Zeroed or TimelinePhase.InstantAction)
            {
                OwningTimeline.AddPossibleEvent(new CombatantStateCard<T>(this, change, OwningTimeline));
            }
        }
        /// <summary>
        /// Kills the combatant on behalf of one of its own events (the one for its health reaching the lowest it can go while bleeding).
        /// The same as Kill, except that no card is made, since that event is what shows the death.
        /// </summary>
        /// <returns>What Kill returns</returns>
        protected bool KillFromItsOwnEvent()
        {
            bool wasFromItsOwnEvent = _fromItsOwnEvent;
            _fromItsOwnEvent = true;
            try
            {
                return Kill();
            }
            finally
            {
                _fromItsOwnEvent = wasFromItsOwnEvent;
            }
        }
        /// <summary>
        /// Knocks the combatant out now, whatever its health is. This is for something that knocks out directly.
        /// Health reaching 0 does it without this, through the knock out event.
        /// Its health counts as 0 from now on and only a revive brings it back. A card for the knock out goes on the timeline to occur right now.
        /// </summary>
        /// <remarks>
        /// Time stops changing its health, unless it is bleeding. A knocked out combatant that is bleeding carries on bleeding, and can die of it.
        /// </remarks>
        /// <returns>True if it was knocked out. False if it wasn't up (it is knocked out already, or dead) or has left the fight, in which case nothing changes</returns>
        public virtual bool KnockOut()
        {
            if (State != CombatantState.Up || HasLeft)
            {
                return false;
            }
            DropPendingKnockOut();
            State = CombatantState.KnockedOut;
            UpdateSpeedCounting();
            if (!IsBleeding)
            {
                HealthMeter.KnockOut();
            }
            OnKnockedOut();
            ShowStateChange(CombatantStateChange.KnockedOut);
            return true;
        }
        /// <summary>
        /// Puts the event for health falling to 0 on the timeline, with this combatant listening to it.
        /// </summary>
        protected void WatchForKnockOut()
        {
            //The health meter listens to this first, and stops time from changing it. Then this combatant notes that it is knocked out.
            PendingKnockOut = HealthMeter.CreateKnockOutEvent(0, KnockOutPriority);
            PendingKnockOut.Occurring += OnOccurSelf;
            OwningTimeline.AddPossibleEvent(PendingKnockOut);
        }
        /// <summary>
        /// Stops caring about the pending knock out event, if there is one.
        /// It can't always be taken off the timeline right away, so it is told it can't occur and is no longer listened to.
        /// </summary>
        protected void DropPendingKnockOut()
        {
            if (PendingKnockOut is null)
            {
                return;
            }
            PendingKnockOut.Occurring -= OnOccurSelf;
            PendingKnockOut.CouldOccur = false;
            PendingKnockOut = null;
        }
        /// <summary>
        /// Called once this combatant has just been knocked out, for a subclass that has more to do then. Does nothing here.
        /// </summary>
        protected virtual void OnKnockedOut()
        {
        }
        /// <summary>
        /// Kills the combatant, whether it was up or knocked out. Its health counts as 0 from then on, time stops changing its health meter, and it can't be revived.
        /// A card for the death goes on the timeline to occur right now, unless one of this combatant's own events is what killed it.
        /// </summary>
        /// <returns>True if it is now dead. False if it can't be killed or has left the fight, in which case nothing changes</returns>
        public virtual bool Kill()
        {
            if (!CanBeKilled || HasLeft)
            {
                return false;
            }
            if (State == CombatantState.Dead)
            {
                return true;
            }
            DropPendingKnockOut();
            State = CombatantState.Dead;
            UpdateSpeedCounting();
            HealthMeter.KnockOut();
            ShowStateChange(CombatantStateChange.Died);
            return true;
        }
        /// <summary>
        /// Brings a knocked out combatant back up at the given health, with nothing changing its health, and able to be knocked out again.
        /// This is the only thing that brings a combatant back. Healing of any kind doesn't.
        /// A card for the revive goes on the timeline to occur right now, unless a revive card is what called this.
        /// </summary>
        /// <param name="newHealth">The health to come back at. Must be more than 0 and no more than the health meter's maximum</param>
        /// <returns>True if it was revived. False if it wasn't knocked out (it is up, or it is dead) or has left the fight, in which case nothing changes</returns>
        /// <exception cref="ArgumentOutOfRangeException">If newHealth is 0 or less, or above the health meter's maximum. Nothing is changed in that case</exception>
        public virtual bool Revive(int newHealth)
        {
            if (newHealth <= 0 || newHealth > HealthMeter.MaxValue)
            {
                throw new ArgumentOutOfRangeException(nameof(newHealth), newHealth, $"The health to come back at must be more than 0 and at most {HealthMeter.MaxValue}");
            }
            if (State != CombatantState.KnockedOut || HasLeft)
            {
                return false;
            }
            HealthMeter.Revive(newHealth);
            State = CombatantState.Up;
            UpdateSpeedCounting();
            WatchForKnockOut();
            ShowStateChange(CombatantStateChange.Revived);
            return true;
        }
        /// <summary>
        /// Makes the card that revives this combatant at a given health after a length of time. The health to come back at is the card's face.
        /// If the combatant isn't knocked out when the card occurs, the card does nothing.
        /// </summary>
        /// <remarks>
        /// Like other cards, it isn't put on the timeline. Use AddEvent or AddPossibleEvent once it is made.
        /// Its priority is PlayerRes if a player controls this combatant, and EnemyRes if not.
        /// </remarks>
        /// <param name="timeToEvent">How long from now until the revive</param>
        /// <param name="newHealth">The health to come back at. Must be more than 0 and no more than the health meter's maximum</param>
        /// <returns>The card, which revives this combatant when it occurs</returns>
        /// <exception cref="ArgumentOutOfRangeException">If newHealth is 0 or less, or above the health meter's maximum</exception>
        public Card<T, int> CreateReviveCard(T timeToEvent, int newHealth)
        {
            if (newHealth <= 0 || newHealth > HealthMeter.MaxValue)
            {
                throw new ArgumentOutOfRangeException(nameof(newHealth), newHealth, $"The health to come back at must be more than 0 and at most {HealthMeter.MaxValue}");
            }
            Card<T, int> revive = new(timeToEvent, OwningTimeline, IsPlayerControlled ? PriorityRank.PlayerRes : PriorityRank.EnemyRes) { Face = newHealth };
            revive.Occurring += OnOccurSelf;
            return revive;
        }
        /// <summary>
        /// Takes this combatant out of the fight for good, whatever state it is in. Its knock out event is dropped, its speed stops counting towards who is fastest,
        /// and time stops changing its health, so whatever was being done to it over time comes to nothing.
        /// Nothing of it is handed to anyone else. Whatever takes its place starts with nothing from it.
        /// </summary>
        /// <remarks>
        /// Events aimed at it that are already on the timeline still occur, and it takes no notice of them.
        /// An instant change aimed at its health meter still changes the meter, which no longer means anything.
        /// </remarks>
        /// <returns>True if it left. False if it had already left, in which case nothing changes</returns>
        public virtual bool Leave()
        {
            if (HasLeft)
            {
                return false;
            }
            HasLeft = true;
            DropPendingKnockOut();
            UpdateSpeedCounting();
            HealthMeter.KnockOut();
            return true;
        }
        #endregion
        #region Cloning
        /// <summary>
        /// Clones this combatant along with its meters and its pending knock out event.
        /// Subclasses override CreateEmptyForClone, and CopyPropertiesForClone if they have more to copy.
        /// </summary>
        /// <remarks>
        /// The timeline has to be cloned first, and the timeline's events rewired after every combatant is cloned.
        /// The clone doesn't listen to its events here. Rewiring does that, as for anything else that listens to an event.
        /// </remarks>
        /// <exception cref="UnrecoverableCloneException">If the owning timeline hasn't been cloned yet</exception>
        public override object Clone(CloneContext context)
        {
            if (context.TryGet(this, out BaseCombatant<T> existingClone))
            {
                return existingClone;
            }
            if (!context.TryGet(OwningTimeline, out Timeline<T> _))
            {
                throw new UnrecoverableCloneException("Owning timeline must be cloned before cloning any combatants.");
            }
            BaseCombatant<T> clone = CreateEmptyForClone(context);
            context.Register(this, clone);
            CopyPropertiesForClone(clone, context);
            return clone;
        }
        /// <summary>
        /// Makes a new instance of this class from the clones of this combatant's meters, with nothing else set.
        /// A subclass overrides this to make one of itself with its own clone constructor.
        /// </summary>
        /// <param name="context">The clone context, for the clones of the meters</param>
        protected virtual BaseCombatant<T> CreateEmptyForClone(CloneContext context)
        {
            return new BaseCombatant<T>(context.GetOrClone(HealthMeter), context.GetOrClone(Speed), IsPlayerControlled);
        }
        /// <summary>
        /// Fills in a clone to match this combatant. Override this (but always call base.CopyPropertiesForClone) in subclasses to copy any additional properties.
        /// </summary>
        /// <param name="clone">The new clone to modify. Already registered with the context</param>
        /// <param name="context">The clone context, for the clones of the events this combatant refers to</param>
        protected virtual void CopyPropertiesForClone(BaseCombatant<T> clone, CloneContext context)
        {
            clone.UUID = UUID;
            clone.CanBeKilled = CanBeKilled;
            clone.State = State;
            clone.HasLeft = HasLeft;
            clone.PendingKnockOut = PendingKnockOut is null ? null : context.GetOrClone(PendingKnockOut);
            //Here and not as the clone is made: if this combatant is the one being held, cloning the holder comes back for this combatant's clone
            clone._turnHolder = context.GetOrClone(_turnHolder);
        }
        #endregion
        /// <summary>
        /// Includes UUID, State, Health, and if they're out of the combat
        /// </summary>
        /// <returns></returns>
        public override string ToString()
        {
            return $"{GetType().Name} (UUID: {UUID}) that is {State} with {Health} health" + (HasLeft ? ", and has left the fight" : "");
        }
    }
    /// <summary>
    /// Whether a combatant is able to do things, and if not, whether it can come back.
    /// </summary>
    public enum CombatantState
    {
        /// <summary>Able to do things</summary>
        Up,
        /// <summary>Health reached 0. Nothing over time changes its health, and only a revive brings it back</summary>
        KnockedOut,
        /// <summary>Dead. Nothing brings it back</summary>
        Dead
    }
    /// <summary>
    /// A change of a combatant's state that a CombatantStateCard shows.
    /// </summary>
    public enum CombatantStateChange
    {
        /// <summary>It was knocked out by something other than its knock out event</summary>
        KnockedOut,
        /// <summary>It was killed by something other than its health reaching the lowest it can go while bleeding</summary>
        Died,
        /// <summary>It was revived by something other than a revive card</summary>
        Revived
    }
}
