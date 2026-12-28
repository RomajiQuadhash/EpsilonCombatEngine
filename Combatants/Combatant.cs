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
    /// A combatant with everything a BaseCombatant only has stand-ins for, except turns:
    /// status effects, bleeding, the damage it is dealing to others, and whichever further stats and meters it was given.
    /// It still makes no decisions, and it is the same whether a player or an AI is in control of it.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    /// <typeparam name="T">The numeric type used for the timeline</typeparam>
    public class Combatant<T> : BaseCombatant<T> where T : INumber<T>
    {
        /// <summary>
        /// The priority this combatant's death event is given: PlayerDeath if a player controls it, EnemyDeath if not.
        /// </summary>
        public PriorityRank DeathPriority => IsPlayerControlled ? PriorityRank.PlayerDeath : PriorityRank.EnemyDeath;
        private readonly Dictionary<CombatStats, StatModificationMeter<T>> _otherStats;
        private readonly Dictionary<MeterTypes, IMeter<T>> _otherMeters;

        /// <summary>
        /// Creates a combatant that is up, with no status effects, not bleeding and dealing nothing.
        /// </summary>
        /// <param name="healthMeter">The meter for this combatant's health. The combatant is on this meter's timeline</param>
        /// <param name="speedAggregator">What every speed in the combat is compared through. Share one across the whole combat</param>
        /// <param name="speedStat">The speed with no buffs or debuffs. More than 0</param>
        /// <param name="minSpeedRatio">The lowest Ratio the speed can be debuffed to. 0 or less</param>
        /// <param name="maxSpeedRatio">The highest Ratio the speed can be buffed to. 0 or more</param>
        /// <param name="otherStats">
        /// The stats this combatant has besides Speed, Defense and GuardStrength (which come from its speed and health): any of Attack, Precision and Evasion.
        /// Leave out the ones it doesn't have, or all of them
        /// </param>
        /// <param name="otherMeters">The meters this combatant has besides health and Guard: any of MP, Vibe, Charge and Progression. Each has to be cloneable</param>
        /// <exception cref="ArgumentException">If otherStats has Speed, Defense or GuardStrength, or otherMeters has Guard, or one of the meters can't be cloned</exception>
        [SetsRequiredMembers]
        public Combatant(HealthMeter<T> healthMeter, MaxStatAggregator<T, SpeedMeter<T>> speedAggregator, int speedStat, Rational<long> minSpeedRatio, Rational<long> maxSpeedRatio,
            IReadOnlyDictionary<CombatStats, StatModificationMeter<T>>? otherStats = null, IReadOnlyDictionary<MeterTypes, IMeter<T>>? otherMeters = null)
            : base(healthMeter, speedAggregator, speedStat, minSpeedRatio, maxSpeedRatio)
        {
            _otherStats = [];
            _otherMeters = [];
            if (otherStats is not null)
            {
                foreach (KeyValuePair<CombatStats, StatModificationMeter<T>> stat in otherStats)
                {
                    if (stat.Key is CombatStats.Speed or CombatStats.Defense or CombatStats.GuardStrength)
                    {
                        throw new ArgumentException($"{stat.Key} comes from the combatant's speed or its health meter, so it can't be given again", nameof(otherStats));
                    }
                    _otherStats.Add(stat.Key, stat.Value);
                }
            }
            if (otherMeters is not null)
            {
                foreach (KeyValuePair<MeterTypes, IMeter<T>> meter in otherMeters)
                {
                    if (meter.Key == MeterTypes.Guard)
                    {
                        throw new ArgumentException("The Guard meter comes from the combatant's health meter, so it can't be given again", nameof(otherMeters));
                    }
                    if (meter.Value is not ICombatCloneable)
                    {
                        throw new ArgumentException($"The {meter.Key} meter can't be cloned, so a combat with this combatant in it couldn't be simulated", nameof(otherMeters));
                    }
                    _otherMeters.Add(meter.Key, meter.Value);
                }
            }
        }
        /// <summary>
        /// Constructor that only sets what it is given, for clones. It puts nothing on the timeline.
        /// </summary>
        [SetsRequiredMembers]
        protected Combatant(HealthMeter<T> healthMeter, SpeedMeter<T> speed, bool isPlayerControlled,
            Dictionary<CombatStats, StatModificationMeter<T>> otherStats, Dictionary<MeterTypes, IMeter<T>> otherMeters)
            : base(healthMeter, speed, isPlayerControlled)
        {
            _otherStats = otherStats;
            _otherMeters = otherMeters;
        }

        #region Combat stats and meters
        /// <summary>
        /// The combat stats this combatant has, whichever of its parts holds them: Speed, Defense, GuardStrength if its health has a Guard,
        /// and whichever of Attack, Precision and Evasion it was given.
        /// Made new each time it is read, so adding to or removing from it changes nothing.
        /// </summary>
        /// <remarks>Setting it is ignored. For anything about timing, use the Speed property and not the Speed entry here, which is only the raw speed.</remarks>
        public override IDictionary<CombatStats, StatModificationMeter<T>> ChangeableStats
        {
            get
            {
                IDictionary<CombatStats, StatModificationMeter<T>> stats = base.ChangeableStats;
                foreach (KeyValuePair<CombatStats, StatModificationMeter<T>> stat in _otherStats)
                {
                    stats[stat.Key] = stat.Value;
                }
                return stats;
            }
            set { }
        }
        /// <summary>
        /// The meters this combatant has besides health: the Guard meter if its health has a Guard, and whichever of MP, Vibe, Charge and Progression it was given.
        /// Made new each time it is read, so adding to or removing from it changes nothing.
        /// </summary>
        /// <remarks>Setting it is ignored.</remarks>
        public override IDictionary<MeterTypes, IMeter<T>> AdditionalMeters
        {
            get
            {
                IDictionary<MeterTypes, IMeter<T>> meters = base.AdditionalMeters;
                foreach (KeyValuePair<MeterTypes, IMeter<T>> meter in _otherMeters)
                {
                    meters[meter.Key] = meter.Value;
                }
                return meters;
            }
            set { }
        }
        #endregion
        #region Hearing events
        /// <summary>
        /// Called when an event that involves this combatant occurs, made by anyone. The status effect events and bleeds made for this combatant call it,
        /// once when they apply and once when they are removed. A dead combatant takes no notice of anything.
        /// Events this combatant made for itself (its turn, its knock out and so on) go to OnOccurSelf instead.
        /// </summary>
        public override void OnOccur(object _, Okazo<T> okazo)
        {
            if (IsDead || HasLeft)
            {
                return;
            }
            if (okazo is IStatusEvent<T> statusEvent && ReferenceEquals(statusEvent.Target, this))
            {
                OnStatusEvent(statusEvent);
            }
            else if (okazo is BleedEvent<T> bleed && ReferenceEquals(bleed.Target, this))
            {
                OnBleedEvent(bleed);
            }
        }
        /// <summary>
        /// Called when an event this combatant made for itself occurs: its turn card, the card for the end of its attack,
        /// the event that kills it while it is bleeding, and (in the base) its knock out event and revive cards.
        /// </summary>
        protected override void OnOccurSelf(object _, Okazo<T> okazo)
        {
            if (HasLeft)
            {
                return; //Nothing happens to one that has left
            }
            if (ReferenceEquals(okazo, _deathWatch))
            {
                //Its health has fallen to the lowest it can go while bleeding. That event is what shows the death, so no card is made.
                _deathWatch = null;
                KillFromItsOwnEvent();
            }
            else if (okazo is TurnRetimeCard<T> retime)
            {
                if (ReferenceEquals(retime, _turnRetime) && !IsDead)
                {
                    OnAttackOver(retime);
                }
            }
            else if (okazo is TurnCard<T> turn)
            {
                if (!ReferenceEquals(turn, _turnCard) || IsDead)
                {
                    return; //Not one this combatant still cares about
                }
                //The turn has come, so there is nothing scheduled until the next action is chosen
                _turnCard = null;
                _turnRetime = null;
                if (!HasStatus(Combatants.StatusEffects.Unaware))
                {
                    //Says whose turn it is. This throws if the last turn was never cleared.
                    TurnHolder.Claim(this);
                    TurnStarted?.Invoke(this);
                }
                //An Unaware combatant's turn passes with nobody told. It gets a new one the moment it stops being Unaware.
            }
            else
            {
                base.OnOccurSelf(_, okazo);
            }
        }
        #endregion
        #region Status effects
        private readonly Dictionary<StatusEffects, AbstractCombatant<T>?> _statusOwners = [];
        /// <summary>
        /// The event that applied each status this combatant has, so that it can be cancelled if the status is cleared some other way.
        /// </summary>
        private readonly Dictionary<StatusEffects, IStatusEvent<T>> _statusEvents = [];
        /// <summary>
        /// The status effects on this combatant, and for each one, the combatant that owns it (null if nobody does).
        /// Made new each time it is read, so adding to or removing from it changes nothing.
        /// </summary>
        /// <remarks>Setting it is ignored. Statuses come and go through status effect events.</remarks>
        public override IDictionary<StatusEffects, AbstractCombatant<T>?> StatusEffects
        {
            get => new Dictionary<StatusEffects, AbstractCombatant<T>?>(_statusOwners);
            set { }
        }
        /// <summary>
        /// True if this combatant has the status effect right now.
        /// </summary>
        public bool HasStatus(StatusEffects status)
        {
            return _statusOwners.ContainsKey(status);
        }
        /// <summary>
        /// The event that applied a status this combatant has, which is also the one that will remove it. Null if it doesn't have that status.
        /// Whoever owns the status can use this to change when it ends.
        /// </summary>
        public IStatusEvent<T>? StatusEventFor(StatusEffects status)
        {
            return _statusEvents.GetValueOrDefault(status);
        }
        /// <summary>
        /// True if the combatant is up but can't act: asleep, Paused, or gone from the fight. Never true for one that is knocked out or dead, whatever statuses it still has.
        /// Unaware isn't one of these. An Unaware combatant carries on with what it is doing, and only can't start anything new.
        /// </summary>
        public override bool IsOtherwiseIncapacitated => State == CombatantState.Up && (HasLeft || HasStatus(Combatants.StatusEffects.Sleep) || HasStatus(Combatants.StatusEffects.Paused));
        /// <summary>
        /// True if the combatant can act: up, and not asleep or Paused.
        /// Exactly one of this, IsOtherwiseIncapacitated, IsKOd and IsDead is true at any time.
        /// </summary>
        public override bool IsActive => State == CombatantState.Up && !IsOtherwiseIncapacitated;
        /// <summary>
        /// A status effect event for this combatant is applying or being removed.
        /// A status this combatant already has is not applied again: the second event is cancelled, so it never removes anything either.
        /// The one exception is a status that was taken over. Its new owner's event is kept, as the event that will remove it.
        /// A status is only removed by an event with the same owner as the status has.
        /// </summary>
        private void OnStatusEvent(IStatusEvent<T> statusEvent)
        {
            if (statusEvent.IsCancelled)
            {
                return;
            }
            StatusEffects status = statusEvent.Status;
            if (statusEvent.LifeCyclePhase == ApplyOrRemove.Apply)
            {
                if (_statusOwners.TryGetValue(status, out AbstractCombatant<T>? currentOwner))
                {
                    IStatusEvent<T> appliedBy = _statusEvents[status];
                    if (ReferenceEquals(currentOwner, statusEvent.Owner) && !ReferenceEquals(appliedBy.Owner, currentOwner))
                    {
                        //The status was taken over, and this is its new owner's event. It doesn't apply the status again.
                        //It becomes the event that removes it, in place of the old owner's, which could no longer do that anyway.
                        appliedBy.Cancel();
                        _statusEvents[status] = statusEvent;
                        return;
                    }
                    //Immune to what it already has
                    statusEvent.Cancel();
                    return;
                }
                _statusOwners[status] = statusEvent.Owner;
                _statusEvents[status] = statusEvent;
                OnStatusStarted(status);
                return;
            }
            if (_statusOwners.TryGetValue(status, out AbstractCombatant<T>? owner) && ReferenceEquals(owner, statusEvent.Owner))
            {
                _statusOwners.Remove(status);
                _statusEvents.Remove(status);
                OnStatusEnded(status);
            }
        }
        /// <summary>
        /// Called when this combatant has just got a status effect. Does what that status means for the parts of the combatant that exist so far:
        /// Intangible stops damage from reaching its health. Cursed stops healing from reaching it. Paused stops the damage it is dealing, and all of what was left is dealt once the pause ends.
        /// Nullified keeps the damage it is dealing from landing, while each attack carries on running, so what would have landed in that time is lost.
        /// The others are only recorded.
        /// </summary>
        protected virtual void OnStatusStarted(StatusEffects status)
        {
            switch (status)
            {
                case Combatants.StatusEffects.Intangible:
                    HealthMeter.StartIntangible();
                    break;
                case Combatants.StatusEffects.Cursed:
                    HealthMeter.StartCursed();
                    break;
                case Combatants.StatusEffects.Sleep:
                    //Nothing beyond counting as incapacitated, which is handled below. There is no waking mechanic.
                    break;
                case Combatants.StatusEffects.Paused:
                    PauseDealing();
                    HoldTurn(true);
                    break;
                case Combatants.StatusEffects.Nullified:
                    SuppressDealing();
                    break;
            }
            UpdateSpeedCounting(); //Being asleep or Paused decides whether its speed counts
        }
        /// <summary>
        /// Called when a status effect has just been removed from this combatant. Undoes what OnStatusStarted did for it, where there is something to undo.
        /// </summary>
        protected virtual void OnStatusEnded(StatusEffects status)
        {
            switch (status)
            {
                case Combatants.StatusEffects.Intangible:
                    HealthMeter.EndIntangible();
                    break;
                case Combatants.StatusEffects.Cursed:
                    HealthMeter.EndCursed();
                    break;
                case Combatants.StatusEffects.Paused:
                    ResumeDealing();
                    HoldTurn(false);
                    break;
                case Combatants.StatusEffects.Nullified:
                    UnsuppressDealing();
                    break;
                case Combatants.StatusEffects.Unaware:
                    TakeTurnNowIfNoneIsScheduled();
                    break;
            }
            UpdateSpeedCounting(); //Being asleep or Paused decides whether its speed counts
        }
        /// <summary>
        /// Hands a status effect this combatant has to a new owner. Nothing else about the status changes.
        /// The event that applied it belongs to the old owner, so from now on it no longer removes the status: not when its time comes,
        /// and not if the old owner goes down having said it should end then.
        /// The new owner decides when it ends. It can put a status effect event of its own for the same status on the timeline,
        /// which doesn't apply the status again but removes it when its time (or its meter) says so. Or it can end the status at once with EndStatus.
        /// </summary>
        /// <param name="status">The status to hand over</param>
        /// <param name="newOwner">The combatant that owns it from now on. Null for nobody</param>
        /// <returns>True if the owner was changed. False if this combatant doesn't have that status, in which case nothing changes</returns>
        public bool TakeOverStatus(StatusEffects status, AbstractCombatant<T>? newOwner)
        {
            if (!_statusOwners.ContainsKey(status))
            {
                return false;
            }
            _statusOwners[status] = newOwner;
            return true;
        }
        /// <summary>
        /// Ends one status effect event for this combatant now, whatever time it had left. If it is the event that applied a status this combatant has,
        /// the status comes off at once, unless another combatant has taken the status over since. If it hasn't applied yet, it never does.
        /// Either way the event is cancelled, so it does nothing later.
        /// Does nothing if the event has already finished or been cancelled.
        /// </summary>
        /// <param name="statusEvent">The event to end. Must be for this combatant</param>
        /// <exception cref="ArgumentException">If the event is for another combatant. Nothing is changed in that case</exception>
        public void EndStatus(IStatusEvent<T> statusEvent)
        {
            if (!ReferenceEquals(statusEvent.Target, this))
            {
                throw new ArgumentException($"{statusEvent} is for another combatant, so {this} can't end it", nameof(statusEvent));
            }
            if (statusEvent.IsFinished || statusEvent.IsCancelled)
            {
                return;
            }
            statusEvent.Cancel();
            StatusEffects status = statusEvent.Status;
            //A status that someone else has taken over since is no longer this event's to remove
            if (_statusEvents.TryGetValue(status, out IStatusEvent<T>? applied) && ReferenceEquals(applied, statusEvent)
                && ReferenceEquals(_statusOwners[status], statusEvent.Owner))
            {
                _statusOwners.Remove(status);
                _statusEvents.Remove(status);
                OnStatusEnded(status);
            }
        }
        /// <summary>
        /// Takes a status effect off this combatant now, on behalf of its owner. Whatever event was going to remove it is cancelled.
        /// Like a status effect event, this only removes a status that the combatant given owns.
        /// </summary>
        /// <param name="status">The status to take off</param>
        /// <param name="owner">The combatant ending it, which has to be the one that owns it. Null for a status nobody owns</param>
        /// <returns>True if the status was taken off. False if this combatant doesn't have it or someone else owns it, in which case nothing changes</returns>
        public bool EndStatus(StatusEffects status, AbstractCombatant<T>? owner)
        {
            if (!_statusOwners.TryGetValue(status, out AbstractCombatant<T>? currentOwner) || !ReferenceEquals(currentOwner, owner))
            {
                return false;
            }
            _statusEvents[status].Cancel();
            _statusOwners.Remove(status);
            _statusEvents.Remove(status);
            OnStatusEnded(status);
            return true;
        }
        /// <summary>
        /// Takes every status effect off this combatant at once, and cancels the events that applied them so that none of them does anything later.
        /// </summary>
        private void ClearStatuses()
        {
            foreach (IStatusEvent<T> statusEvent in _statusEvents.Values)
            {
                statusEvent.Cancel();
            }
            foreach (StatusEffects status in _statusOwners.Keys.ToList())
            {
                _statusOwners.Remove(status);
                _statusEvents.Remove(status);
                OnStatusEnded(status);
            }
        }
        #endregion
        #region Damage this combatant is dealing
        /// <summary>
        /// The damage phases and bleeds this combatant made that might still be running. Finished ones are cleared out whenever another is added.
        /// </summary>
        private readonly List<DamagePhaseEvent<T>> _dealing = [];
        /// <summary>
        /// The damage phases and bleeds that were stopped when this combatant was paused, to be carried on when the pause ends.
        /// </summary>
        private readonly List<DamagePhaseEvent<T>> _pausedDealing = [];
        /// <summary>
        /// The damage phases and bleeds this combatant is dealing right now, or is waiting to.
        /// </summary>
        public IReadOnlyList<DamagePhaseEvent<T>> Dealing
        {
            get
            {
                _dealing.RemoveAll(IsOver);
                return _dealing.ToList();
            }
        }
        private static bool IsOver(DamagePhaseEvent<T> damagePhase)
        {
            return damagePhase.IsFinished || damagePhase.HasEndedEarly;
        }
        /// <summary>
        /// Makes a damage phase that this combatant is dealing to some health, and remembers it, so that it stops if this combatant can no longer deal it
        /// (it is knocked out, killed or paused), and deals nothing while this combatant is nullified.
        /// </summary>
        /// <remarks>
        /// Like other events, it isn't put on the timeline. Use AddEvent or AddPossibleEvent once it is made.
        /// This doesn't check whether the combatant is able to deal damage right now. That is for whatever decides its actions.
        /// </remarks>
        /// <param name="targetHealth">The health the damage is dealt to</param>
        /// <param name="damage">The damage as it is before Defense: how much per tick (more than 0) and how often it ticks</param>
        /// <param name="waitingTime">How long from now until the damage starts</param>
        /// <param name="applyTime">How long the damage keeps coming. More than 0</param>
        /// <param name="applyPriority">The priority while it is waiting to start</param>
        /// <param name="removePriority">The priority while it is waiting to stop</param>
        public DamagePhaseEvent<T> CreateDamagePhase(HealthMeter<T> targetHealth, ModInstance<T, int> damage, T waitingTime, T applyTime, PriorityRank? applyPriority, PriorityRank? removePriority)
        {
            DamagePhaseEvent<T> damagePhase = new(targetHealth, damage, waitingTime, applyTime, applyPriority, removePriority, OwningTimeline);
            RememberDealing(damagePhase);
            return damagePhase;
        }
        /// <summary>
        /// Makes a bleed that this combatant causes on another (or on itself), owned by this combatant, and remembers it the same way as a damage phase.
        /// </summary>
        /// <remarks>
        /// Like other events, it isn't put on the timeline. Use AddEvent or AddPossibleEvent once it is made.
        /// Its priorities are the player's bleed priorities if a player controls the target, and the enemy's if not.
        /// </remarks>
        /// <param name="target">The combatant that will bleed</param>
        /// <param name="damage">The damage as it is before Defense: how much per tick (more than 0) and how often it ticks</param>
        /// <param name="waitingTime">How long from now until the bleed starts</param>
        /// <param name="applyTime">How long the bleed lasts. More than 0</param>
        public BleedEvent<T> CreateBleed(AbstractCombatant<T> target, ModInstance<T, int> damage, T waitingTime, T applyTime)
        {
            //The priorities go by who is bleeding, not by who caused it
            PriorityRank startPriority = target.IsPlayerControlled ? PriorityRank.PlayerBleedStart : PriorityRank.EnemyBleedStart;
            PriorityRank endPriority = target.IsPlayerControlled ? PriorityRank.PlayerBleedEnd : PriorityRank.EnemyBleedEnd;
            BleedEvent<T> bleed = new(target, this, damage, waitingTime, applyTime, startPriority, endPriority);
            RememberDealing(bleed);
            return bleed;
        }
        private void RememberDealing(DamagePhaseEvent<T> damagePhase)
        {
            _dealing.RemoveAll(IsOver);
            _dealing.Add(damagePhase);
            if (HasStatus(Combatants.StatusEffects.Nullified))
            {
                //Made while nullified, so it deals nothing until that ends
                damagePhase.Suppress();
            }
        }
        /// <summary>
        /// Keeps the damage of everything this combatant is dealing from landing, without stopping any of it. UnsuppressDealing lets it land again.
        /// </summary>
        private void SuppressDealing()
        {
            foreach (DamagePhaseEvent<T> damagePhase in _dealing)
            {
                damagePhase.Suppress();
            }
        }
        /// <summary>
        /// Lets the damage of everything this combatant is dealing land again. Each damage phase or bleed deals whatever is left of its own time, which may be nothing.
        /// </summary>
        private void UnsuppressDealing()
        {
            foreach (DamagePhaseEvent<T> damagePhase in _dealing)
            {
                damagePhase.Unsuppress();
            }
        }
        /// <summary>
        /// Ends every damage phase and bleed this combatant is dealing, for good. Nothing carries them on.
        /// </summary>
        private void EndDealing()
        {
            foreach (DamagePhaseEvent<T> damagePhase in _dealing)
            {
                damagePhase.EndEarly();
            }
            _dealing.Clear();
            _pausedDealing.Clear();
            //Nothing is carried on, so there is nothing to bundle again
            LetGoOfPausedBundles();
        }
        /// <summary>
        /// Ends every damage phase and bleed this combatant is dealing, and keeps them so that ResumeDealing can carry each one on for the time it had left.
        /// </summary>
        private void PauseDealing()
        {
            EndBundlesForPause();
            foreach (DamagePhaseEvent<T> damagePhase in _dealing)
            {
                if (IsOver(damagePhase))
                {
                    continue;
                }
                damagePhase.EndEarly();
                if (damagePhase.TimeLeftWhenEnded > T.Zero)
                {
                    _pausedDealing.Add(damagePhase);
                }
            }
            _dealing.Clear();
        }
        /// <summary>
        /// Carries on what PauseDealing stopped: each one gets a new damage phase (or bleed) for the time it had left, after whatever wait it still had,
        /// and that goes on the timeline.
        /// </summary>
        private void ResumeDealing()
        {
            Dictionary<DamagePhaseEvent<T>, DamagePhaseEvent<T>> continuations = [];
            foreach (DamagePhaseEvent<T> paused in _pausedDealing)
            {
                DamagePhaseEvent<T> continuation = paused.CreateContinuation(paused.WaitLeftWhenEnded);
                RememberDealing(continuation);
                OwningTimeline.AddPossibleEvent(continuation);
                continuations[paused] = continuation;
            }
            _pausedDealing.Clear();
            RemakeBundlesAfterPause(continuations);
        }
        #endregion
        #region Bundles
        //Bundles do nothing to the combat. They mark which of this combatant's events belong together, for whatever draws the timeline.
        private readonly List<IEventBundle<T>> _bundles = [];
        /// <summary>
        /// The bundles that were ended when this combatant was Paused, each with the damage phases in it that the pause stopped.
        /// </summary>
        private readonly List<(IEventBundle<T> Bundle, List<DamagePhaseEvent<T>> Stopped)> _pausedBundles = [];
        /// <summary>
        /// The bundles this combatant made that haven't ended yet.
        /// </summary>
        public IReadOnlyList<IEventBundle<T>> Bundles
        {
            get
            {
                _bundles.RemoveAll(bundle => bundle.HasEnded);
                return _bundles.ToList();
            }
        }
        /// <summary>
        /// Bundles a set of events together so that they show on the timeline as one thing. The bundle is an event of its own, which occurs when the first of them occurs
        /// and again when the last of them has finished. Use it for everything one of this combatant's actions sets going.
        /// It changes nothing about the events. If this combatant is Paused, the bundle is ended then, and a new one with the same face is made
        /// (and put on the timeline) when the pause ends, for what the pause stopped and whatever else in the bundle is still running.
        /// </summary>
        /// <remarks>Like other events, it isn't put on the timeline. Use AddEvent or AddPossibleEvent once it is made.</remarks>
        /// <typeparam name="F">Type of the data the bundle carries for display</typeparam>
        /// <param name="face">What to show for this set of events</param>
        /// <param name="members">The events. They don't have to be on the timeline yet</param>
        /// <returns>The bundle</returns>
        public EventBundle<T, F> CreateBundle<F>(F face, params Okazo<T>[] members)
        {
            return CreateBundle(face, false, members);
        }
        /// <summary>
        /// The same as the other CreateBundle, for when the bundle may stand for an animation.
        /// </summary>
        /// <typeparam name="F">Type of the data the bundle carries for display</typeparam>
        /// <param name="face">What to show for this set of events</param>
        /// <param name="isAnim">
        /// True if the bundle stands for an animation: a sequence of events that playback shows as one thing playing out.
        /// It then occurs with the animation priorities and not the Complex ones
        /// </param>
        /// <param name="members">The events. They don't have to be on the timeline yet</param>
        /// <returns>The bundle</returns>
        public EventBundle<T, F> CreateBundle<F>(F face, bool isAnim, params Okazo<T>[] members)
        {
            EventBundle<T, F> bundle = new(face, OwningTimeline, members) { IsAnim = isAnim };
            _bundles.RemoveAll(ended => ended.HasEnded);
            _bundles.Add(bundle);
            return bundle;
        }
        /// <summary>
        /// Ends every bundle this combatant has under way, and keeps them so that RemakeBundlesAfterPause can carry each one on.
        /// Called before the damage phases are stopped, while it can still be seen which of them each bundle was waiting on.
        /// </summary>
        private void EndBundlesForPause()
        {
            foreach (IEventBundle<T> bundle in _bundles)
            {
                if (bundle.HasEnded)
                {
                    continue;
                }
                List<DamagePhaseEvent<T>> stopped = bundle.Unfinished.OfType<DamagePhaseEvent<T>>().Where(_dealing.Contains).ToList();
                bundle.End();
                _pausedBundles.Add((bundle, stopped));
            }
            _bundles.Clear();
        }
        /// <summary>
        /// Makes a new bundle for each one the pause ended: the damage phases that carry on what it stopped, and whatever else in the old bundle hasn't finished.
        /// One with nothing left gets no new bundle.
        /// </summary>
        /// <param name="continuations">For each damage phase the pause stopped that had time left, the one that carries it on</param>
        private void RemakeBundlesAfterPause(Dictionary<DamagePhaseEvent<T>, DamagePhaseEvent<T>> continuations)
        {
            foreach ((IEventBundle<T> bundle, List<DamagePhaseEvent<T>> stopped) in _pausedBundles)
            {
                List<Okazo<T>> members = [.. bundle.Unfinished];
                foreach (DamagePhaseEvent<T> damagePhase in stopped)
                {
                    if (continuations.TryGetValue(damagePhase, out DamagePhaseEvent<T>? continuation))
                    {
                        members.Add(continuation);
                    }
                }
                if (members.Count > 0)
                {
                    IEventBundle<T> followUp = bundle.CreateFollowUp(members);
                    _bundles.Add(followUp);
                    OwningTimeline.AddPossibleEvent(followUp.AsOkazo);
                }
            }
            LetGoOfPausedBundles();
        }
        /// <summary>
        /// Forgets the bundles a pause ended, and stops each of them listening to its events.
        /// Until now they had to listen, to know what was still unfinished for their follow ups. Nothing holds them after this,
        /// so one that still listened to an event on the timeline couldn't be reached when the timeline was cloned.
        /// </summary>
        private void LetGoOfPausedBundles()
        {
            foreach ((IEventBundle<T> bundle, List<DamagePhaseEvent<T>> _) in _pausedBundles)
            {
                bundle.StopListening();
            }
            _pausedBundles.Clear();
        }
        #endregion
        #region Bleeding
        /// <summary>
        /// The bleeds on this combatant right now. Always empty for one that can't be killed, since bleeding doesn't exist for it.
        /// </summary>
        private readonly List<BleedEvent<T>> _bleeds = [];
        /// <summary>
        /// Occurs when a bleeding combatant's health falls to the lowest it can go, which kills it. Null unless it is bleeding.
        /// </summary>
        private DiscreteReachThresholdEvent<T, int>? _deathWatch;
        /// <summary>
        /// The event that will kill this combatant if its health falls to the lowest it can go while bleeding. Null unless it is bleeding.
        /// Something that wants to know when this combatant bleeds to death can listen to this, the way PendingKnockOut can be listened to.
        /// </summary>
        public DiscreteReachThresholdEvent<T, int>? PendingDeath => _deathWatch;
        /// <summary>
        /// True while there is at least one bleed on this combatant. It can then go below 0 health without being knocked out, and dies if it gets to BleedMinimum.
        /// </summary>
        public override bool IsBleeding => _bleeds.Count > 0;
        /// <summary>
        /// The health at which this combatant dies while bleeding: below 0 by BattleTuning.BleedLimit of its maximum health, rounded up to a whole number.
        /// </summary>
        public int BleedMinimum
        {
            get
            {
                Rational<long> limit = RationalConversion.NarrowExact(
                    new Rational<Int128>(HealthMeter.MaxValue, Int128.One) * RationalConversion.Widen(BattleTuning.BleedLimit));
                //At least 1 below 0, however small the maximum health is
                return -int.Max(RationalConversion.FromRational<int>(limit, FractionRounding.AtLeast), 1);
            }
        }
        /// <summary>
        /// A bleed on this combatant is starting or ending. Its damage is the health meter's business and happens whatever this does.
        /// A combatant that can't be killed takes no notice, so for it a bleed is only damage.
        /// </summary>
        private void OnBleedEvent(BleedEvent<T> bleed)
        {
            if (bleed.LifeCyclePhase == ApplyOrRemove.Apply)
            {
                //One that was ended before it started still occurs, with nothing to it
                if (!CanBeKilled || bleed.HasEndedEarly)
                {
                    return;
                }
                _bleeds.Add(bleed);
                if (_bleeds.Count == 1)
                {
                    StartBleeding();
                }
                return;
            }
            if (_bleeds.Remove(bleed) && _bleeds.Count == 0)
            {
                StopBleeding();
            }
        }
        /// <summary>
        /// Called when the first bleed starts. The health can now go below 0, down to BleedMinimum, and getting there kills.
        /// A combatant that is up stops being knocked out at 0. One that is already knocked out stays knocked out,
        /// but its health meter is started fresh at 0 so that it can fall (and be healed, which the combatant hides while it is knocked out).
        /// </summary>
        private void StartBleeding()
        {
            if (State == CombatantState.KnockedOut)
            {
                HealthMeter.Revive(0);
            }
            DropPendingKnockOut();
            HealthMeter.UpdateMin(BleedMinimum, false);
            _deathWatch = HealthMeter.CreateKnockOutEvent(HealthMeter.MinValue, DeathPriority);
            _deathWatch.Occurring += OnOccurSelf;
            OwningTimeline.AddPossibleEvent(_deathWatch);
        }
        /// <summary>
        /// Called when the last bleed ends. The health can't go below 0 any more.
        /// A combatant that is up and at 0 or below is knocked out now. One that was already knocked out has time stop changing its health again.
        /// </summary>
        private void StopBleeding()
        {
            DropDeathWatch();
            bool atZeroOrBelow = HealthMeter.CurrentValue <= 0;
            HealthMeter.UpdateMin(0, true);
            if (State == CombatantState.KnockedOut)
            {
                HealthMeter.KnockOut();
            }
            else if (State == CombatantState.Up)
            {
                if (atZeroOrBelow)
                {
                    State = CombatantState.KnockedOut;
                    UpdateSpeedCounting();
                    HealthMeter.KnockOut();
                    OnKnockedOut();
                    //No event is for this: the bleed that just ended only says the bleeding stopped
                    ShowStateChange(CombatantStateChange.KnockedOut);
                }
                else
                {
                    WatchForKnockOut();
                }
            }
        }
        /// <summary>
        /// Stops caring about the death event, if there is one.
        /// It can't always be taken off the timeline right away, so it is told it can't occur and is no longer listened to.
        /// </summary>
        private void DropDeathWatch()
        {
            if (_deathWatch is null)
            {
                return;
            }
            _deathWatch.Occurring -= OnOccurSelf;
            _deathWatch.CouldOccur = false;
            _deathWatch = null;
        }
        /// <summary>
        /// Ends every bleed on this combatant without going through what the last one ending would do, for when everything about it is being cleared.
        /// The bleeds are ended early, so their damage comes off its health.
        /// </summary>
        private void ClearBleeds()
        {
            DropDeathWatch();
            foreach (BleedEvent<T> bleed in _bleeds.ToList())
            {
                bleed.EndEarly();
            }
            _bleeds.Clear();
            if (HealthMeter.MinValue < 0)
            {
                HealthMeter.UpdateMin(0, true);
            }
        }
        #endregion
        #region Turns
        private TurnCard<T>? _turnCard;
        private TurnRetimeCard<T>? _turnRetime;
        /// <summary>
        /// Raised when this combatant's turn starts, with this combatant. This is what a combat listens to, to know a decision has to be made.
        /// Just before it is raised, this combatant is put in the TurnHolder. Whatever handles the turn clears the holder when the turn is over.
        /// Neither happens if the combatant is Unaware when its turn card occurs.
        /// </summary>
        /// <remarks>
        /// Unlike the events on the timeline, whoever listens to this is not carried over to a clone: a cloned combatant starts with nobody listening.
        /// Commanders aren't cloned, so whatever runs a simulation on the clone decides what, if anything, listens there.
        /// </remarks>
        public event Action<Combatant<T>>? TurnStarted;
        /// <summary>
        /// The priority this combatant's turn cards have: ReturnPlayerControl if a player controls it, ReturnAIControl if not.
        /// </summary>
        public PriorityRank TurnPriority => IsPlayerControlled ? PriorityRank.ReturnPlayerControl : PriorityRank.ReturnAIControl;
        /// <summary>
        /// The card for this combatant's next turn. Null if none is scheduled: before its first action, or once its turn has come and it hasn't chosen what to do yet.
        /// </summary>
        /// <remarks>Setting it is ignored. CreateTurn is what schedules a turn.</remarks>
        public override AbstractTurnCard<T, AbstractCombatant<T>>? TurnCard { get => _turnCard; set { } }
        /// <summary>
        /// The card for the end of the attack this combatant is making, which sets the turn card again when it occurs. Null once it has, or if no turn is scheduled.
        /// </summary>
        public TurnRetimeCard<T>? TurnRetime => _turnRetime;
        /// <summary>
        /// Stretches a length of time by this combatant's speed as it is right now: the time is multiplied by the speed's DelayMultiplier,
        /// which is 1 for the fastest combatant and more for anyone slower. If the timeline can't hold the answer exactly, it is the nearest time it can hold (halves go up).
        /// </summary>
        /// <param name="baseTime">How long it would take at the highest speed. 0 or more</param>
        /// <exception cref="ArgumentOutOfRangeException">If baseTime is negative</exception>
        public T SpeedAdjusted(T baseTime)
        {
            if (T.IsNegative(baseTime))
            {
                throw new ArgumentOutOfRangeException(nameof(baseTime), baseTime, "A length of time can't be negative");
            }
            Rational<Int128> exact = RationalConversion.Widen(RationalConversion.ToRational(baseTime)) * RationalConversion.Widen(Speed.DelayMultiplier);
            if (T.One / (T.One + T.One) == T.Zero)
            {
                //A whole-number timeline. Adding a half before the fraction is dropped gives the nearest whole number.
                return T.CreateChecked((exact.Numerator * 2 + exact.Denominator) / (exact.Denominator * 2));
            }
            return RationalConversion.FromRational<T>(RationalConversion.LimitDenominator(exact));
        }
        /// <summary>
        /// Schedules this combatant's next turn for an action it is taking now, and makes the card that sets that turn again when the attack ends.
        /// The windup is stretched by the combatant's speed now and is fixed from then on, so the attack ends at SpeedAdjusted(windup) + unaffectedTime whatever happens to its speed.
        /// The turn is put at that plus SpeedAdjusted(afterDelay), which is an estimate: when the attack ends, the delay after it is worked out again from the speed at that moment.
        /// Each of the two is rounded by itself, so the estimate is always the sum of times that can really happen.
        /// The turn card's priority is TurnPriority. If the combatant is Paused, both cards start out held.
        /// </summary>
        /// <remarks>Like other events, neither card is put on the timeline. Use AddEvent or AddPossibleEvent for both once they are made.</remarks>
        /// <param name="windup">How long before the attack starts, at the highest speed. 0 or more</param>
        /// <param name="unaffectedTime">How long the attack itself takes, which speed doesn't change. 0 or more</param>
        /// <param name="afterDelay">How long after the attack until the next turn, at the highest speed. 0 or more</param>
        /// <param name="retimePriority">The priority of the card for the end of the attack</param>
        /// <param name="retime">The card for the end of the attack</param>
        /// <returns>The turn card</returns>
        /// <exception cref="InvalidOperationException">If a turn is already scheduled, or the combatant has left the fight. Nothing is changed in that case</exception>
        /// <exception cref="ArgumentOutOfRangeException">If any of the three times is negative</exception>
        public TurnCard<T> CreateTurn(T windup, T unaffectedTime, T afterDelay, PriorityRank? retimePriority, out TurnRetimeCard<T> retime)
        {
            if (HasLeft)
            {
                throw new InvalidOperationException($"{this} has left the fight, so it takes no more turns");
            }
            if (_turnCard is not null)
            {
                throw new InvalidOperationException($"{this} already has a turn scheduled");
            }
            if (T.IsNegative(unaffectedTime))
            {
                throw new ArgumentOutOfRangeException(nameof(unaffectedTime), unaffectedTime, "A length of time can't be negative");
            }
            T attackEnds = SpeedAdjusted(windup) + unaffectedTime;
            T turnComes = attackEnds + SpeedAdjusted(afterDelay);
            TurnCard<T> turnCard = new(this, turnComes, TurnPriority, OwningTimeline);
            turnCard.Occurring += OnOccurSelf;
            retime = new TurnRetimeCard<T>(this, afterDelay, attackEnds, retimePriority, OwningTimeline);
            retime.Occurring += OnOccurSelf;
            _turnCard = turnCard;
            _turnRetime = retime;
            HoldTurn(HasStatus(Combatants.StatusEffects.Paused));
            return turnCard;
        }
        /// <summary>
        /// For when the combatant stops being Unaware: if its turn passed while it was (so none is scheduled), it gets a turn right now.
        /// The new turn card is put on the timeline here, with no time to wait. Nothing happens if a turn is still scheduled or the combatant isn't up.
        /// </summary>
        private void TakeTurnNowIfNoneIsScheduled()
        {
            //Up, and not IsActive: one that is also Paused still gets its turn, held until the pause is over
            if (_turnCard is not null || State != CombatantState.Up || HasLeft)
            {
                return;
            }
            TurnCard<T> turnCard = new(this, T.Zero, TurnPriority, OwningTimeline) { IsHeld = HasStatus(Combatants.StatusEffects.Paused) };
            turnCard.Occurring += OnOccurSelf;
            _turnCard = turnCard;
            OwningTimeline.AddPossibleEvent(turnCard);
        }
        /// <summary>
        /// Holds or lets go of whatever this combatant has scheduled: its turn and the end of its attack.
        /// </summary>
        private void HoldTurn(bool held)
        {
            if (_turnCard is not null)
            {
                _turnCard.IsHeld = held;
            }
            if (_turnRetime is not null)
            {
                _turnRetime.IsHeld = held;
            }
        }
        /// <summary>
        /// Gives up the turn this combatant had scheduled and the card for the end of its attack, so that neither ever occurs.
        /// It has no turn after this until CreateTurn is called again.
        /// </summary>
        private void DropTurn()
        {
            _turnCard?.Drop();
            _turnRetime?.Drop();
            _turnCard = null;
            _turnRetime = null;
        }
        /// <summary>
        /// The attack this combatant was making has ended, so the delay until its turn starts now, at the speed it has now.
        /// </summary>
        private void OnAttackOver(TurnRetimeCard<T> retime)
        {
            _turnRetime = null;
            if (_turnCard is not null)
            {
                _turnCard.TimeToEvent = SpeedAdjusted(retime.BaseDelay);
            }
        }
        #endregion
        #region What ends when this combatant goes down
        //Only the events that should end are kept here. Being in one of these lists is the whole of the choice: anything not handed to EndWhenDown runs its full time.
        private readonly List<IStatusEvent<T>> _statusesEndingWhenDown = [];
        private readonly List<TempInstantChange<T, Rational<long>>> _statChangesEndingWhenDown = [];
        /// <summary>
        /// The status effect events that will be ended if this combatant is knocked out or killed. Ones that are already over aren't listed.
        /// </summary>
        public IReadOnlyList<IStatusEvent<T>> StatusesEndingWhenDown
        {
            get
            {
                ForgetWhatIsOver();
                return _statusesEndingWhenDown.ToList();
            }
        }
        /// <summary>
        /// The stat changes that will be ended if this combatant is knocked out or killed. Ones that are already over aren't listed.
        /// </summary>
        public IReadOnlyList<TempInstantChange<T, Rational<long>>> StatChangesEndingWhenDown
        {
            get
            {
                ForgetWhatIsOver();
                return _statChangesEndingWhenDown.ToList();
            }
        }
        /// <summary>
        /// Says that a status effect event depends on this combatant staying up: if this combatant is knocked out or killed, the event is ended then,
        /// taking the status off whoever has it (or keeping it from ever applying). Use it for a status this combatant is keeping up on anyone, itself included.
        /// A status effect event that isn't handed to this runs its full time whatever happens to this combatant.
        /// </summary>
        /// <param name="statusEvent">The event to end. It can be for any combatant</param>
        public void EndWhenDown(IStatusEvent<T> statusEvent)
        {
            ForgetWhatIsOver();
            if (!_statusesEndingWhenDown.Contains(statusEvent))
            {
                _statusesEndingWhenDown.Add(statusEvent);
            }
        }
        /// <summary>
        /// Says that a stat change depends on this combatant staying up: if this combatant is knocked out or killed, the change is ended then,
        /// taking back what it added (or keeping it from ever applying). A stat change that isn't handed to this runs its full time whatever happens to this combatant.
        /// </summary>
        /// <param name="statChange">The change to end, as StatChange.Create makes them. It can be to any combatant's stat</param>
        public void EndWhenDown(TempInstantChange<T, Rational<long>> statChange)
        {
            ForgetWhatIsOver();
            if (!_statChangesEndingWhenDown.Contains(statChange))
            {
                _statChangesEndingWhenDown.Add(statChange);
            }
        }
        /// <summary>
        /// Drops the events that have finished or been ended some other way, so neither list keeps growing over a long combat.
        /// Called whenever another event is handed over and whenever either list is read.
        /// </summary>
        private void ForgetWhatIsOver()
        {
            _statusesEndingWhenDown.RemoveAll(statusEvent => statusEvent.IsFinished || statusEvent.IsCancelled);
            _statChangesEndingWhenDown.RemoveAll(statChange => statChange.IsFinished || statChange.HasEndedEarly);
        }
        /// <summary>
        /// Ends everything that was handed to EndWhenDown and forgets it.
        /// </summary>
        private void EndWhatEndsWhenDown()
        {
            foreach (IStatusEvent<T> statusEvent in _statusesEndingWhenDown.ToList())
            {
                if (statusEvent.Target is Combatant<T> target)
                {
                    target.EndStatus(statusEvent);
                }
                else
                {
                    //A combatant with no status effects of its own. Cancelling is all there is to do
                    statusEvent.Cancel();
                }
            }
            _statusesEndingWhenDown.Clear();
            foreach (TempInstantChange<T, Rational<long>> statChange in _statChangesEndingWhenDown)
            {
                statChange.EndEarly();
            }
            _statChangesEndingWhenDown.Clear();
        }
        #endregion
        #region Going down and coming back
        /// <summary>
        /// A knocked out combatant deals no damage, so everything it was dealing ends, and so does whatever was handed to EndWhenDown.
        /// The turn it had scheduled is dropped. If it is revived, it has no turn until one is made for it.
        /// The status effects on it stay (other than any of its own it was told to end), and are cleared if it is revived.
        /// </summary>
        protected override void OnKnockedOut()
        {
            EndDealing();
            EndWhatEndsWhenDown();
            DropTurn();
        }
        /// <summary>
        /// Kills the combatant, whether it was up or knocked out. Everything it was dealing ends, so does whatever was handed to EndWhenDown,
        /// and its status effects and bleeds are cleared, since nothing can happen to the dead.
        /// </summary>
        /// <returns>True if it is now dead. False if it can't be killed, in which case nothing changes</returns>
        public override bool Kill()
        {
            bool wasDead = IsDead;
            if (!base.Kill())
            {
                return false;
            }
            if (!wasDead)
            {
                EndDealing();
                EndWhatEndsWhenDown(); //Nothing left to end if it was knocked out first
                DropTurn();
                ClearStatuses();
                ClearBleeds();
            }
            return true;
        }
        /// <summary>
        /// Brings a knocked out combatant back up at the given health with nothing on it: no status effects, no bleeds, and nothing changing its health.
        /// </summary>
        /// <param name="newHealth">The health to come back at. Must be more than 0 and no more than the health meter's maximum</param>
        /// <returns>True if it was revived. False if it wasn't knocked out (it is up, or it is dead), in which case nothing changes</returns>
        /// <exception cref="ArgumentOutOfRangeException">If newHealth is 0 or less, or above the health meter's maximum. Nothing is changed in that case</exception>
        public override bool Revive(int newHealth)
        {
            if (State != CombatantState.KnockedOut || HasLeft || newHealth <= 0 || newHealth > HealthMeter.MaxValue)
            {
                //Nothing to clear. The base says no, or says what is wrong with the health.
                return base.Revive(newHealth);
            }
            ClearStatuses();
            ClearBleeds();
            return base.Revive(newHealth);
        }
        /// <summary>
        /// Takes this combatant out of the fight for good, whatever state it is in. Everything it was dealing ends, so does whatever was handed to EndWhenDown,
        /// its turn is dropped, and its status effects and bleeds are cleared. Time stops changing its health, so whatever was being done to it comes to nothing.
        /// Nothing of it is handed to anyone else: whatever takes its place starts with none of its status effects, stat changes or damage.
        /// </summary>
        /// <returns>True if it left. False if it had already left, in which case nothing changes</returns>
        public override bool Leave()
        {
            if (!base.Leave())
            {
                return false;
            }
            EndDealing();
            EndWhatEndsWhenDown();
            DropTurn();
            DropDeathWatch();
            ClearStatuses();
            ClearBleeds();
            return true;
        }
        #endregion
        #region Cloning
        /// <summary>
        /// Makes a real Combatant, including the meters
        /// </summary>
        /// <param name="context">Where the meters are cloned into</param>
        /// <returns></returns>
        protected override BaseCombatant<T> CreateEmptyForClone(CloneContext context)
        {
            Dictionary<CombatStats, StatModificationMeter<T>> otherStats = [];
            foreach (KeyValuePair<CombatStats, StatModificationMeter<T>> stat in _otherStats)
            {
                otherStats.Add(stat.Key, context.GetOrClone(stat.Value));
            }
            Dictionary<MeterTypes, IMeter<T>> otherMeters = [];
            foreach (KeyValuePair<MeterTypes, IMeter<T>> meter in _otherMeters)
            {
                //The constructor checked that every one of these can be cloned
                otherMeters.Add(meter.Key, (IMeter<T>)context.GetOrClone((ICombatCloneable)meter.Value));
            }
            return new Combatant<T>(context.GetOrClone(HealthMeter), context.GetOrClone(Speed), IsPlayerControlled, otherStats, otherMeters);
        }
        ///<inheritdoc/>
        protected override void CopyPropertiesForClone(BaseCombatant<T> clone, CloneContext context)
        {
            base.CopyPropertiesForClone(clone, context);
            if (clone is not Combatant<T> combatantClone)
            {
                throw new UnrecoverableCloneException("Somehow, we cloned a Combatant and got a different type back. This should never happen.");
            }
            //The clone doesn't listen to any of these events here. Rewiring the originals does that.
            foreach (KeyValuePair<StatusEffects, AbstractCombatant<T>?> status in _statusOwners)
            {
                combatantClone._statusOwners.Add(status.Key, status.Value is null ? null : context.GetOrClone(status.Value));
            }
            foreach (KeyValuePair<StatusEffects, IStatusEvent<T>> status in _statusEvents)
            {
                combatantClone._statusEvents.Add(status.Key, (IStatusEvent<T>)context.GetOrClone(status.Value.AsOkazo));
            }
            foreach (DamagePhaseEvent<T> damagePhase in _dealing)
            {
                if (!IsOver(damagePhase))
                {
                    combatantClone._dealing.Add(context.GetOrClone(damagePhase));
                }
            }
            foreach (DamagePhaseEvent<T> paused in _pausedDealing)
            {
                combatantClone._pausedDealing.Add(context.GetOrClone(paused));
            }
            foreach (BleedEvent<T> bleed in _bleeds)
            {
                combatantClone._bleeds.Add((BleedEvent<T>)context.GetOrClone<DamagePhaseEvent<T>>(bleed));
            }
            combatantClone._deathWatch = _deathWatch is null ? null : context.GetOrClone(_deathWatch);
            foreach (IEventBundle<T> bundle in Bundles)
            {
                combatantClone._bundles.Add(context.GetOrClone(bundle));
            }
            foreach ((IEventBundle<T> bundle, List<DamagePhaseEvent<T>> stopped) in _pausedBundles)
            {
                combatantClone._pausedBundles.Add((context.GetOrClone(bundle), stopped.Select(damagePhase => context.GetOrClone(damagePhase)).ToList()));
            }
            combatantClone._turnCard = _turnCard is null ? null : (TurnCard<T>)context.GetOrClone<BaseCard<T>>(_turnCard);
            combatantClone._turnRetime = _turnRetime is null ? null : (TurnRetimeCard<T>)context.GetOrClone<BaseCard<T>>(_turnRetime);
            //Whoever listens to TurnStarted is left behind on purpose
            foreach (IStatusEvent<T> statusEvent in StatusesEndingWhenDown)
            {
                combatantClone._statusesEndingWhenDown.Add((IStatusEvent<T>)context.GetOrClone(statusEvent.AsOkazo));
            }
            foreach (TempInstantChange<T, Rational<long>> statChange in StatChangesEndingWhenDown)
            {
                combatantClone._statChangesEndingWhenDown.Add((TempInstantChange<T, Rational<long>>)context.GetOrClone<TimedTempChange<T, Rational<long>>>(statChange));
            }
        }
        #endregion
        /// <summary>
        /// Adds the bleeding status and status effects to BaseCombatant
        /// </summary>
        /// <returns></returns>
        public override string ToString()
        {
            return base.ToString()
                + (IsBleeding ? $", bleeding from {_bleeds.Count}" : "")
                + (_statusOwners.Count > 0 ? $", with {string.Join(", ", _statusOwners.Keys)}" : "");
        }
    }
}
