using Combatants;
using CoreMetrics;
using System.Numerics;
using Timeline;
using Meters;
using Rationalz;

namespace Combat
{
    /// <summary>
    /// A combat with everything a BaseCombat leaves out: how a fight ends, each combatant's Choices, predictions, and what a UI needs to be told.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    /// <typeparam name="T">The numeric type used for the timeline</typeparam>
    public class Combat<T> : BaseCombat<T> where T : INumber<T>
    {
        /// <param name="rng">The RNG for everything in this combat that is down to luck</param>
        public Combat(ICombatRng rng) : base(rng)
        {
        }
        /// <summary>
        /// Constructor that sets nothing, for clones. Clone fills everything in.
        /// </summary>
        /// <param name="forClone">Not used. It is here to tell this constructor apart from the public one</param>
        protected Combat(bool forClone) : base(forClone)
        {
        }

        #region How the fight ends
        private FightEndWatch<T>? _lossWatch;
        private FightEndWatch<T>? _winWatch;
        /// <summary>
        /// True if player controlled combatants are allowed to escape. False unless it is set.
        /// </summary>
        public bool PlayersCanEscape { get; set; }
        /// <summary>
        /// True if combatants that aren't player controlled are allowed to escape. False unless it is set.
        /// </summary>
        public bool EnemiesCanEscape { get; set; }
        /// <summary>
        /// The combatants that are player controlled, in the order they were registered.
        /// </summary>
        public IEnumerable<Combatant<T>> Players => Combatants.Where(combatant => combatant.IsPlayerControlled);
        /// <summary>
        /// The combatants that aren't player controlled, in the order they were registered.
        /// </summary>
        public IEnumerable<Combatant<T>> Enemies => Combatants.Where(combatant => !combatant.IsPlayerControlled);
        /// <summary>
        /// Says whether the players have lost as things are right now, and how. The rules, in order:
        /// if a player is dead, the fight is lost (Killed). If not, and a player is bleeding, the fight stays open whatever else is true, since that bleed can still kill.
        /// If not, and every player is knocked out, the fight is lost (DefeatedKO).
        /// </summary>
        /// <returns>Killed or DefeatedKO if the fight is lost. Null if it isn't, which includes a combat with no players in it</returns>
        public TerminationType? LossDue()
        {
            bool anyPlayer = false;
            bool anyBleeding = false;
            bool allKnockedOut = true;
            foreach (Combatant<T> player in Players)
            {
                anyPlayer = true;
                if (player.IsDead)
                {
                    return TerminationType.Killed;
                }
                anyBleeding |= player.IsBleeding;
                allKnockedOut &= player.IsKOd;
            }
            if (!anyPlayer || anyBleeding || !allKnockedOut)
            {
                return null;
            }
            return TerminationType.DefeatedKO;
        }
        /// <summary>
        /// The slots whose enemy dying wins the fight.
        /// </summary>
        private readonly HashSet<int> _deathWins = [];
        /// <summary>
        /// Says whether the enemy in a slot dying wins the fight for the players, as well as the usual way of knocking out every enemy.
        /// It is for a fight that is won by killing one of them, such as enemies that revive each other faster than they can all be knocked out.
        /// It belongs to the slot, so whoever is in it counts. A player in that slot is never counted: a player dying loses the fight, and that comes first.
        /// Only a combatant that can be killed can die, so it means nothing for one that can't.
        /// </summary>
        /// <param name="slot">The slot</param>
        /// <param name="wins">True for its death to win the fight, false for it not to</param>
        public void SetDeathWins(int slot, bool wins = true)
        {
            if (wins)
            {
                _deathWins.Add(slot);
            }
            else
            {
                _deathWins.Remove(slot);
            }
            //What doing nothing leads to can change with it
            ForgetForecast();
        }
        /// <summary>
        /// True if the enemy in a slot dying wins the fight. See SetDeathWins.
        /// </summary>
        public bool DeathWins(int slot)
        {
            return _deathWins.Contains(slot);
        }
        /// <summary>
        /// Says whether the players have won as things are right now. They have if they haven't lost, no player is bleeding,
        /// and either every enemy is knocked out or dead, or an enemy whose death wins the fight (SetDeathWins) is dead.
        /// A revive that is still to come for an enemy doesn't hold the fight open.
        /// </summary>
        /// <returns>Victory if the fight is won. Null if it isn't, which includes a combat with no enemies in it</returns>
        public TerminationType? WinDue()
        {
            if (LossDue() is not null || Players.Any(player => player.IsBleeding))
            {
                return null;
            }
            if (Enemies.Any(enemy => enemy.IsDead && _deathWins.Contains(enemy.UUID)))
            {
                return TerminationType.Victory;
            }
            bool anyEnemy = false;
            foreach (Combatant<T> enemy in Enemies)
            {
                anyEnemy = true;
                if (!enemy.IsKOd && !enemy.IsDead)
                {
                    return null;
                }
            }
            return anyEnemy ? TerminationType.Victory : null;
        }
        /// <summary>
        /// Puts the two events that watch for the fight ending on the timeline.
        /// </summary>
        protected override void OnStarting()
        {
            base.OnStarting();
            _lossWatch = new FightEndWatch<T>(this, true, Timeline);
            _winWatch = new FightEndWatch<T>(this, false, Timeline);
            AddToTimeline(_lossWatch);
            AddToTimeline(_winWatch);
        }
        /// <summary>
        /// Makes a card that ends the fight when it occurs, with this combat listening to it. For an escape, or for an ending a game decides by itself.
        /// </summary>
        /// <remarks>Like other events, it isn't put on the timeline. Use AddToTimeline once it is made.</remarks>
        /// <param name="reason">How the fight ends: Victory, DefeatedKO, Killed, Escape or UnknownEnding</param>
        /// <param name="timeToEvent">How long from now until it ends</param>
        /// <param name="escaperSlot">The slot of a combatant that has to still be able to act when the card occurs, or the fight carries on. Null for nobody</param>
        /// <exception cref="ArgumentException">If reason is NotTerminated or NoEvents</exception>
        public FightEndCard<T> CreateFightEndCard(TerminationType reason, T timeToEvent, int? escaperSlot = null)
        {
            FightEndCard<T> card = new(reason, timeToEvent, escaperSlot, Timeline);
            card.Occurring += OnFightEndCard;
            return card;
        }
        /// <summary>
        /// A card that ends the fight is occurring. The fight ends, unless the card is for someone escaping who can no longer act.
        /// </summary>
        private void OnFightEndCard(object _, Okazo<T> okazo)
        {
            if (okazo is not FightEndCard<T> card)
            {
                return;
            }
            if (card.EscaperSlot is int slot && (!ConvertToCombatant.TryGetValue(slot, out Combatant<T>? escaper) || !escaper.IsActive))
            {
                return;
            }
            Timeline.Terminate(card.Reason);
        }
        /// <summary>
        /// True if a combatant is on a side that is allowed to escape: PlayersCanEscape for one that is player controlled, EnemiesCanEscape for one that isn't.
        /// </summary>
        public bool CanEscape(Combatant<T> combatant)
        {
            return combatant.IsPlayerControlled ? PlayersCanEscape : EnemiesCanEscape;
        }
        #endregion
        #region What a UI is told
        //None of these listeners is carried to a clone, the same as a combatant's TurnStarted. A simulation tells nobody unless something listens to it on purpose.
        //Since nothing here is cloned, a listener can be anything, a lambda included.

        /// <summary>
        /// Raised each time an event on the timeline occurs. Everything that happens in a fight comes through here:
        /// damage phases, status effects, Guard state cards, knock outs, bundles (whose face says which attack, and whose IsAnim says to play it as one animation).
        /// </summary>
        public event System.Action<OccurredEvent<T>>? EventOccurred;
        /// <summary>
        /// Raised when a combatant's turn has come and it is waiting for its actions.
        /// </summary>
        public event System.Action<Combatant<T>>? TurnStarted;
        /// <summary>
        /// Raised when a combatant's turn came and passed without it acting: it has no commander, or it isn't able to act.
        /// </summary>
        public event System.Action<Combatant<T>>? TurnSkipped;
        /// <summary>
        /// Raised after each action of a turn is tried, whether it happened or was refused.
        /// </summary>
        public event System.Action<CommittedAction<T>>? ActionCommitted;
        /// <summary>
        /// Raised for each target of each beat of an attack, once it is known whether it hit and how well.
        /// </summary>
        public event System.Action<AttackResolution<T>>? AttackResolved;
        /// <summary>
        /// Raised when a combatant goes from one of up, knocked out and dead to another, however that came about.
        /// </summary>
        public event System.Action<StateChange<T>>? CombatantStateChanged;
        /// <summary>
        /// Raised once, when the fight has ended.
        /// </summary>
        public event System.Action<TerminationType>? Ended;

        private readonly Dictionary<int, CombatantState> _lastSeenStates = [];
        private readonly Dictionary<int, string> _names = [];
        /// <summary>
        /// Gives the combatant in a slot a name to be shown by. The combat does nothing with it.
        /// </summary>
        public void SetName(int slot, string name)
        {
            _names[slot] = name;
        }
        /// <summary>
        /// The name of the combatant in a slot. If none was set, "Slot" and the slot's number.
        /// </summary>
        public string NameOf(int slot)
        {
            return _names.TryGetValue(slot, out string? name) ? name : $"Slot {slot}";
        }
        /// <summary>
        /// Announces what event happened and when.
        /// </summary>
        /// <param name="report">The report from the timeline</param>
        protected override void OnStepTaken(StepReport<T> report)
        {
            base.OnStepTaken(report);
            if (report.OccurredEvent is null)
            {
                return;
            }
            EventOccurred?.Invoke(new OccurredEvent<T>(Clock, report.OccurredEvent));
            RaiseStateChanges();
        }
        /// <summary>
        /// Compares each combatant's state with what it was the last time this looked, and raises CombatantStateChanged for each one that differs.
        /// Reading is the one way to catch every change, since a combatant can go down in ways that only show as some other event's side effect.
        /// </summary>
        private void RaiseStateChanges()
        {
            foreach (Combatant<T> combatant in Combatants)
            {
                CombatantState now = combatant.State;
                if (_lastSeenStates.TryGetValue(combatant.UUID, out CombatantState before) && before != now)
                {
                    CombatantStateChanged?.Invoke(new StateChange<T>(combatant, before, now, Clock));
                }
                _lastSeenStates[combatant.UUID] = now;
            }
        }
        /// <summary>
        /// Called when a combatant starts a turn. Announces to TurnStarted
        /// </summary>
        /// <param name="combatant"></param>
        protected override void OnTurnStarted(Combatant<T> combatant)
        {
            base.OnTurnStarted(combatant);
            TurnStarted?.Invoke(combatant);
        }
        /// <summary>
        /// Called when a combatant has their turn skipped. Announces to TurnSkipped
        /// </summary>
        /// <param name="combatant"></param>
        protected override void OnTurnSkipped(Combatant<T> combatant)
        {
            base.OnTurnSkipped(combatant);
            TurnSkipped?.Invoke(combatant);
        }
        /// <summary>
        /// Called when a set of actions are either accepted or refused.
        /// Announces to ActionCommitted and checks if state changes need to be announced
        /// </summary>
        /// <param name="action">The action</param>
        /// <param name="happened">False if it wasn't allowed, in which case none of the actions it came with were applied</param>
        /// <param name="whyNot">Why it wasn't allowed. Null if it happened</param>
        protected override void OnActionCommitted(Action<T> action, bool happened, string? whyNot)
        {
            base.OnActionCommitted(action, happened, whyNot);
            ActionCommitted?.Invoke(new CommittedAction<T>(action, happened, whyNot));
            //An action can change a state directly, with no event occurring for it until the timeline next runs
            RaiseStateChanges();
        }
        /// <summary>
        /// Called by a hit evaluator for its target, once it knows whether it hit and how well. Announces on AttackResolved
        /// </summary>
        /// <param name="resolution">How that attack hit</param>
        public override void NoteAttackResolved(AttackResolution<T> resolution)
        {
            base.NoteAttackResolved(resolution);
            AttackResolved?.Invoke(resolution);
        }
        /// <summary>
        /// Called once the timeline has terminated. Announces on Ended
        /// </summary>
        /// <param name="reason">The termination type of the timeline</param>
        protected override void OnEnded(TerminationType reason)
        {
            base.OnEnded(reason);
            Ended?.Invoke(reason);
        }
        /// <summary>
        /// Where a combatant stands right now, as plain data for showing. The Guard is given as its state and never as the meter's number.
        /// A stat is given as its multiplier, an exact fraction: 2 for doubled, 1/2 for halved. How to write that (2:1, say) is up to whatever shows it.
        /// </summary>
        /// <param name="combatant">The combatant, which has to be in this combat</param>
        public CombatantView<T> View(Combatant<T> combatant)
        {
            Dictionary<CombatStats, Rational<long>> stats = [];
            foreach (KeyValuePair<CombatStats, StatModificationMeter<T>> stat in combatant.ChangeableStats)
            {
                stats[stat.Key] = stat.Value.GetMultiplier();
            }
            Dictionary<MeterTypes, Rational<long>> meters = [];
            foreach (KeyValuePair<MeterTypes, IMeter<T>> meter in combatant.AdditionalMeters)
            {
                //The Guard's number is never shown
                if (meter.Key != MeterTypes.Guard && CombatMeters.ValueOf(meter.Value) is Rational<long> value)
                {
                    meters[meter.Key] = value;
                }
            }
            Dictionary<StatusEffects, int?> statuses = [];
            foreach (KeyValuePair<StatusEffects, AbstractCombatant<T>?> status in combatant.StatusEffects)
            {
                statuses[status.Key] = status.Value?.UUID;
            }
            TimeOrNever<T>? turn = combatant.TurnCard?.TimeRemaining;
            return new CombatantView<T>(combatant.UUID, NameOf(combatant.UUID), combatant.IsPlayerControlled, combatant.Health, combatant.HealthMeter.MaxValue, combatant.State,
                combatant.IsActive, combatant.IsBleeding, combatant.HealthMeter.Guard is null ? null : combatant.HealthMeter.CurrentGuardState,
                statuses, stats, meters, turn is not null && !turn.IsNever, turn is not null && !turn.IsNever ? turn.Time : T.Zero);
        }
        private void CopyEventStateTo(Combat<T> clone)
        {
            foreach (KeyValuePair<int, string> name in _names)
            {
                clone._names[name.Key] = name.Value;
            }
            foreach (Combatant<T> combatant in Combatants)
            {
                clone._lastSeenStates[combatant.UUID] = combatant.State;
            }
        }
        #endregion
        #region Predictions
        /// <summary>
        /// The most steps a simulation is allowed before it is taken to be stuck.
        /// </summary>
        public const int SimulationStepLimit = 1_000_000;
        /// <summary>
        /// Predicts what a set of actions would lead to, and what doing nothing would lead to, so that the two can be compared.
        /// What doing nothing leads to is only worked out the first time it is needed after the combat changes (see ForecastNothing).
        /// Each is a clone of this combat run forward until its timeline runs out of events or its fight ends. In a clone nobody takes a turn,
        /// so both show what happens if nobody decides anything more, and every hit is assumed to land and to be Normal.
        /// Actions that aren't allowed are left out, as they would be for real.
        /// </summary>
        /// <remarks>The timeline has to be Open. This combat is not changed.</remarks>
        /// <param name="actions">The actions to try, in order</param>
        public Forecast<T> ForecastFor(IEnumerable<Action<T>> actions)
        {
            return new Forecast<T>(OutcomeOf(actions), ForecastNothing());
        }
        /// <summary>
        /// Predicts what a set of actions would lead to, without also predicting what doing nothing leads to.
        /// For comparing many sets of actions against one ForecastNothing.
        /// </summary>
        /// <remarks>The timeline has to be Open. This combat is not changed.</remarks>
        /// <param name="actions">The actions to try, in order</param>
        public Outcome<T> OutcomeOf(IEnumerable<Action<T>> actions)
        {
            Combat<T> withActions = (Combat<T>)CloneForSimulation();
            withActions.TryCommitTogether(actions, out _);
            return withActions.RunToOutcome();
        }
        //The forecast of doing nothing is what every other forecast is compared with, and what says whether bleeding is fatal, so it is asked for far more often than it changes.
        //It is kept, with what the combat looked like when it was made, and handed back for as long as the combat still looks like that.
        private Outcome<T>? _keptNothing;
        private (int changes, int events, int possible) _keptNothingAt;
        /// <summary>
        /// What tells one moment of this combat from another as far as a forecast is concerned: how many times the combat has changed, and how many events its timeline holds.
        /// The count of events is there to catch something put on the timeline without going through the combat.
        /// </summary>
        private (int changes, int events, int possible) ForecastStamp => (ChangeCount, Timeline.Events.Count, Timeline.PossibleEvents.Count);
        /// <summary>
        /// Predicts what happens if nobody decides anything more from here.
        /// The answer is kept and handed back until the combat changes: a step is taken, actions are applied, an event is put on the timeline, or a combatant comes or goes.
        /// So it is cheap to ask again during one turn, and a clone made in the meantime starts with the same answer.
        /// </summary>
        /// <remarks>
        /// The timeline has to be Open. This combat is not changed.
        /// A change made behind the combat's back that adds no event (setting a meter directly, say) isn't noticed. Call ForgetForecast after one.
        /// </remarks>
        public Outcome<T> ForecastNothing()
        {
            if (_keptNothing is not null && _keptNothingAt == ForecastStamp)
            {
                return _keptNothing;
            }
            Outcome<T> made = ((Combat<T>)CloneForSimulation()).RunToOutcome();
            _keptNothing = made;
            _keptNothingAt = ForecastStamp;
            return made;
        }
        /// <summary>
        /// Throws away the forecast of doing nothing that this combat kept, so that the next one asked for is worked out again.
        /// Only needed after changing something in the fight directly, without the combat knowing.
        /// </summary>
        public void ForgetForecast()
        {
            _keptNothing = null;
        }
        /// <summary>
        /// Says whether a combatant is bleeding, and if so whether the bleeding will kill it if nothing is done.
        /// Working that out is a simulation, which is why it is asked for and not part of a combatant's view.
        /// It reads ForecastNothing, so asking about every combatant in turn is one simulation and not one each.
        /// </summary>
        /// <param name="combatant">The combatant, which has to be in this combat</param>
        public BleedOutlook BleedOutlookFor(Combatant<T> combatant)
        {
            if (!combatant.IsBleeding)
            {
                return BleedOutlook.NotBleeding;
            }
            return ForecastNothing().Combatants[combatant.UUID].State == CombatantState.Dead ? BleedOutlook.Fatal : BleedOutlook.Bleeding;
        }
        /// <summary>
        /// Runs this combat, which has to be a simulation, until it ends, and gathers what it came to.
        /// </summary>
        /// <exception cref="InvalidOperationException">If this isn't a simulation (running it would play the real fight out), or it didn't end within SimulationStepLimit steps</exception>
        public Outcome<T> RunToOutcome()
        {
            if (!IsSimulation)
            {
                throw new InvalidOperationException("Only a simulation can be run to its outcome. Clone the combat first");
            }
            Dictionary<int, List<GuardChange<T>>> guardChanges = [];
            Dictionary<int, T> wentDownAt = [];
            void NoteEvent(OccurredEvent<T> occurred)
            {
                if (occurred.Event is GuardStateCard<T> card && Combatants.FirstOrDefault(c => ReferenceEquals(c.HealthMeter, card.Health)) is Combatant<T> owner)
                {
                    if (!guardChanges.TryGetValue(owner.UUID, out List<GuardChange<T>>? changes))
                    {
                        guardChanges[owner.UUID] = changes = [];
                    }
                    changes.Add(new GuardChange<T>(occurred.Time, card.Face));
                }
            }
            void NoteState(StateChange<T> change)
            {
                if (change.Before == CombatantState.Up)
                {
                    wentDownAt.TryAdd(change.Combatant.UUID, change.Time);
                }
            }
            //Health lost and gained, read off each health meter every time something occurs. The meter and not Health, which shows 0 for anyone down
            Dictionary<int, (int Last, int Damage, int Healing)> healthFlow = Combatants.ToDictionary(c => c.UUID, c => (c.HealthMeter.CurrentValue, 0, 0));
            void NoteHealth()
            {
                foreach (Combatant<T> combatant in Combatants)
                {
                    int now = combatant.HealthMeter.CurrentValue;
                    (int last, int damage, int healing) = healthFlow.GetValueOrDefault(combatant.UUID, (now, 0, 0));
                    healthFlow[combatant.UUID] = (now, damage + Math.Max(0, last - now), healing + Math.Max(0, now - last));
                }
            }
            void NoteHealthAfter(OccurredEvent<T> occurred)
            {
                NoteHealth();
            }
            EventOccurred += NoteEvent;
            EventOccurred += NoteHealthAfter;
            CombatantStateChanged += NoteState;
            try
            {
                int steps = 0;
                while (Step() != CombatStepResult.Ended)
                {
                    NoteHealth();
                    if (++steps > SimulationStepLimit)
                    {
                        throw new InvalidOperationException($"The simulation didn't end within {SimulationStepLimit} steps");
                    }
                }
            }
            finally
            {
                EventOccurred -= NoteEvent;
                EventOccurred -= NoteHealthAfter;
                CombatantStateChanged -= NoteState;
            }
            Dictionary<int, CombatantOutcome<T>> combatants = [];
            int playerTurns = 0;
            Dictionary<int, T> nextTurnAt = [];
            foreach (TurnNote<T> turn in TurnsNoted)
            {
                nextTurnAt.TryAdd(turn.Slot, turn.Time);
                if (ConvertToCombatant.TryGetValue(turn.Slot, out Combatant<T>? whose) && whose.IsPlayerControlled)
                {
                    playerTurns++;
                }
            }
            foreach (Combatant<T> combatant in Combatants)
            {
                int slot = combatant.UUID;
                combatants[slot] = new CombatantOutcome<T>(slot, combatant.IsPlayerControlled, combatant.Health, combatant.HealthMeter.MaxValue, combatant.State,
                    wentDownAt.ContainsKey(slot), wentDownAt.GetValueOrDefault(slot, T.Zero), nextTurnAt.ContainsKey(slot), nextTurnAt.GetValueOrDefault(slot, T.Zero),
                    guardChanges.TryGetValue(slot, out List<GuardChange<T>>? changes) ? changes : [],
                    healthFlow.TryGetValue(slot, out (int Last, int Damage, int Healing) flow) ? flow.Damage : 0, flow.Healing);
            }
            return new Outcome<T>(Timeline.TerminationReason, Clock, combatants, TurnsNoted.ToList(), playerTurns);
        }
        #endregion
        #region Cloning
        /// <inheritdoc/>
        protected override BaseCombat<T> CreateEmptyForClone(CloneContext context)
        {
            return new Combat<T>(true);
        }
        /// <summary>
        /// Clones all the internal elements of the combat. 
        /// </summary>
        /// <param name="clone"></param>
        /// <param name="context"></param>
        /// <exception cref="UnrecoverableCloneException"></exception>
        protected override void CopyPropertiesForClone(BaseCombat<T> clone, CloneContext context)
        {
            base.CopyPropertiesForClone(clone, context);
            if (clone is not Combat<T> combatClone)
            {
                throw new UnrecoverableCloneException("Somehow, we cloned a Combat and got a different type back. This should never happen.");
            }
            combatClone.PlayersCanEscape = PlayersCanEscape;
            combatClone.EnemiesCanEscape = EnemiesCanEscape;
            combatClone._deathWins.UnionWith(_deathWins);
            CopyEventStateTo(combatClone);
            //A clone is this combat at this moment, so what doing nothing leads to is the same for both
            if (_keptNothing is not null && _keptNothingAt == ForecastStamp)
            {
                combatClone._keptNothing = _keptNothing;
                combatClone._keptNothingAt = combatClone.ForecastStamp;
            }
            combatClone._lossWatch = _lossWatch is null ? null : context.GetOrClone(_lossWatch);
            combatClone._winWatch = _winWatch is null ? null : context.GetOrClone(_winWatch);
        }
        #endregion
    }
}
