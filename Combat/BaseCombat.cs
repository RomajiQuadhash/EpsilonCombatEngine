using Combatants;
using CoreMetrics;
using Meters;
using System.Numerics;
using Timeline;
using Timeline.OkazoOptionalProperties;

namespace Combat
{
    /// <summary>
    /// The least a combat can be: the combatants and who commands each, the things they all share (the timeline, whose turn it is, how speeds compare),
    /// running the timeline and handing out turns, and making a copy of all of it to simulate on.
    /// It knows nothing about what an action does or how a fight is won. Combat is built on this, the way Combatant is built on BaseCombatant.
    /// A slot is a place a combatant can be. For now a slot is a combatant's UUID: whatever is registered with that UUID is in that slot.
    /// A real combat holds the tuning (BattleTuning) from when it is made until its fight ends, so the fight is played under one ruleset from start to end.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    /// <typeparam name="T">The numeric type used for the timeline</typeparam>
    public class BaseCombat<T> : AbstractCombat<T>, IHoldsTuning where T : INumber<T>
    {
        //In the order they were registered, so that anything done to all of them is done in the same order every time
        private readonly List<Combatant<T>> _combatants = [];
        private readonly Dictionary<Combatant<T>, ICommander<T>?> _commanders = [];
        private readonly Dictionary<int, Combatant<T>> _bySlot = [];
        private readonly Dictionary<int, ICommandSeat<T>> _seats = [];
        /// <summary>
        /// The slots of the combatants that were there when the fight started and haven't had a turn yet.
        /// </summary>
        private readonly HashSet<int> _awaitingFirstTurn = [];
        /// <summary>
        /// The wait before the first turn of each slot that was given one of its own, in place of the First Turn Delay.
        /// </summary>
        private readonly Dictionary<int, T> _firstTurnDelays = [];
        private Timeline<T> _timeline;
        private CurrentTurnHolder<AbstractCombatant<T>> _turnHolder;
        private MaxStatAggregator<T, SpeedMeter<T>> _speeds;
        private ModifierGroupCounter _groupCounter;
        private ICombatRng _rng;

        ///<inheritdoc/>
        public override IReadOnlyDictionary<Combatant<T>, ICommander<T>?> CombatantsAndCommanders => _commanders;
        ///<inheritdoc/>
        public override IReadOnlyDictionary<int, Combatant<T>> ConvertToCombatant => _bySlot;
        /// <summary>
        /// The combatants in the order they were registered.
        /// </summary>
        public IReadOnlyList<Combatant<T>> Combatants => _combatants;
        ///<inheritdoc/>
        public override CurrentTurnHolder<AbstractCombatant<T>> TurnHolder => _turnHolder;
        ///<inheritdoc/>
        public override Timeline<T> Timeline => _timeline;
        /// <summary>
        /// What every speed in this combat is compared through. Every combatant registered here has to have been made with it.
        /// </summary>
        public MaxStatAggregator<T, SpeedMeter<T>> SpeedAggregator => _speeds;
        /// <summary>
        /// The counter every health meter in this combat is made with.
        /// </summary>
        public ModifierGroupCounter GroupCounter => _groupCounter;
        ///<inheritdoc/>
        public override bool IsSimulation => _isSimulation;
        private bool _isSimulation;
        ///<inheritdoc/>
        public override ICombatRng SharedRng => _rng;
        /// <summary>
        /// In a simulation, how much time has passed since the simulation was made. The timeline only knows times from now, so a simulation keeps count,
        /// and that is how a forecast says when something happens. Every clone starts at 0, whatever it was cloned from.
        /// In a real combat this is always 0. A real fight can go on for a long time, and a count that had been growing all the while would be at its least exact
        /// just when a simulation needed to add small times to it. Something that wants to know how long a fight has taken can add up TimeAdvanced for itself.
        /// </summary>
        public T Clock { get; private set; } = T.Zero;
        /// <summary>
        /// Goes up every time this combat does something that can change what happens next: a step, actions applied, an event put on the timeline,
        /// a combatant registered or removed. While it stays the same, anything worked out from the combat's state through the combat is still good,
        /// which is how Combat knows whether a forecast it kept is fresh.
        /// It doesn't see what is done to a combatant, a meter or the timeline directly, behind the combat's back.
        /// </summary>
        public int ChangeCount { get; private set; }
        /// <summary>
        /// Raised each time the timeline moves on, with how far it moved. Not raised for a move of no time at all.
        /// Whoever listens is not carried over to a clone.
        /// </summary>
        public event System.Action<T>? TimeAdvanced;
        /// <summary>
        /// The most combatants that aren't player controlled this combat can hold at once. Null for no limit.
        /// </summary>
        public int? EnemyCap { get; set; }
        /// <summary>
        /// The lowest chance a simulation made from this combat counts as happening. See SimulationRng.
        /// </summary>
        public double SimulationGuaranteedChance { get; set; } = SimulationRng.DefaultGuaranteedChance;

        /// <summary>
        /// Makes an empty combat with a timeline, turn holder, speed aggregator and group counter of its own.
        /// Combatants have to be made with those (OwningTimeline through their health meter, TurnHolder, SpeedAggregator, GroupCounter) before they are registered.
        /// </summary>
        /// <param name="rng">The RNG for everything in this combat that is down to luck</param>
        public BaseCombat(ICombatRng rng)
        {
            _rng = rng;
            _timeline = new Timeline<T>();
            _turnHolder = new CurrentTurnHolder<AbstractCombatant<T>>();
            _speeds = new MaxStatAggregator<T, SpeedMeter<T>>();
            _groupCounter = new ModifierGroupCounter();
            //From now until the fight ends the tuning can't change. A clone never holds it: it is made from a real combat, which already does
            BattleTuning.Hold(this);
        }
        /// <summary>
        /// True while this is a real combat whose fight hasn't ended: the tuning mustn't change, or the fight would be played under two rulesets.
        /// A simulation never holds it. A combat that is dropped without its fight ending stops holding it once it is collected.
        /// </summary>
        public bool IsHoldingTuning => !_isSimulation && _timeline.Phase != TimelinePhase.Terminated;
        /// <summary>
        /// Constructor that sets nothing, for clones. Clone fills everything in.
        /// </summary>
        /// <param name="forClone">Not used. It is here to tell this constructor apart from the public one</param>
        protected BaseCombat(bool forClone)
        {
            _rng = null!;
            _timeline = null!;
            _turnHolder = null!;
            _speeds = null!;
            _groupCounter = null!;
        }

        #region Combatant management
        /// <summary>
        /// How many combatants here aren't player controlled.
        /// </summary>
        public int EnemyCount => _combatants.Count(combatant => !combatant.IsPlayerControlled);
        /// <summary>
        /// Adds a combatant to the combat, in the slot of its UUID.
        /// One that joins before the fight has started gets its first turn after the First Turn Delay. One that joins later gets it after the Standard Delay.
        /// Either way it only gets turns if it has a commander.
        /// </summary>
        /// <typeparam name="C">What kind of combatant is added. Must match the types allowed by the commander if present</typeparam>
        /// <param name="combatant">The combatant to add</param>
        /// <param name="commander">The commander in charge of this combatant. Null means it takes no turns</param>
        /// <returns>
        /// True if it was added. False if it isn't player controlled and the combat already holds EnemyCap of those, in which case nothing changes.
        /// </returns>
        /// <exception cref="ArgumentException">
        /// If the combatant wasn't made with this combat's timeline, turn holder and speed aggregator, has left a fight, or its slot is already taken.
        /// Each of those would go wrong later without saying why. Nothing is changed in that case
        /// </exception>
        public bool TryRegisterNewCombatant<C>(C combatant, AbstractCommander<T, C>? commander) where C : Combatant<T>
        {
            if (!ReferenceEquals(combatant.OwningTimeline, _timeline))
            {
                throw new ArgumentException($"{combatant} is on another timeline than this combat's", nameof(combatant));
            }
            if (!ReferenceEquals(combatant.TurnHolder, _turnHolder))
            {
                throw new ArgumentException($"{combatant} wasn't made with this combat's turn holder", nameof(combatant));
            }
            if (!ReferenceEquals(combatant.Speed.SpeedAggregator, _speeds))
            {
                throw new ArgumentException($"{combatant} wasn't made with this combat's speed aggregator", nameof(combatant));
            }
            if (combatant.HasLeft)
            {
                throw new ArgumentException($"{combatant} has left a fight and can't join one", nameof(combatant));
            }
            if (_bySlot.ContainsKey(combatant.UUID))
            {
                throw new ArgumentException($"There is already a combatant in slot {combatant.UUID}", nameof(combatant));
            }
            if (!combatant.IsPlayerControlled && EnemyCap is int cap && EnemyCount >= cap)
            {
                return false;
            }
            _combatants.Add(combatant);
            ChangeCount++;
            _commanders[combatant] = commander;
            _bySlot[combatant.UUID] = combatant;
            if (commander is not null)
            {
                _seats[combatant.UUID] = new CommandSeat<T, C>(combatant.UUID, commander);
            }
            if (!HasStarted)
            {
                _awaitingFirstTurn.Add(combatant.UUID);
            }
            return true;
        }
        /// <summary>
        /// Adds a combatant to the combat. The same as TryRegisterNewCombatant, for when being over the enemy cap is a mistake and not something to carry on from.
        /// </summary>
        /// <exception cref="InvalidOperationException">If the combatant isn't player controlled and the combat already holds EnemyCap of those</exception>
        public override void RegisterNewCombatant<C>(C combatant, AbstractCommander<T, C>? commander)
        {
            if (!TryRegisterNewCombatant(combatant, commander))
            {
                throw new InvalidOperationException($"This combat already holds its limit of {EnemyCap} combatants that aren't player controlled");
            }
        }
        /// <summary>
        /// Takes a combatant out of the combat for good. It leaves the fight (see Combatant.Leave), so everything of it ends, and its slot is empty afterwards.
        /// To tag out, remove one and register another with the same UUID. The new one starts with nothing from the old one.
        /// </summary>
        /// <remarks>The timeline has to be Open, or in the middle of an event occurring, since this takes events off it.</remarks>
        /// <param name="combatant">The combatant to remove</param>
        /// <returns>True if it was removed. False if it isn't in this combat</returns>
        public override bool RemoveCombatant(Combatant<T> combatant)
        {
            if (!_commanders.ContainsKey(combatant))
            {
                return false;
            }
            combatant.Leave();
            _combatants.Remove(combatant);
            ChangeCount++;
            _commanders.Remove(combatant);
            _bySlot.Remove(combatant.UUID);
            _seats.Remove(combatant.UUID);
            _awaitingFirstTurn.Remove(combatant.UUID);
            _firstTurnDelays.Remove(combatant.UUID);
            if (ReferenceEquals(_turnHolder.Current, combatant))
            {
                _turnHolder.Clear();
            }
            if (ReferenceEquals(AwaitingTurn, combatant))
            {
                AwaitingTurn = null;
            }
            return true;
        }
        /// <summary>
        /// True if the combatant is in this combat and has a commander.
        /// </summary>
        public bool HasCommander(Combatant<T> combatant)
        {
            return _seats.ContainsKey(combatant.UUID) && ReferenceEquals(_bySlot[combatant.UUID], combatant);
        }
        #endregion
        #region Running the fight
        /// <summary>
        /// True once the fight has been run at all. Combatants registered before then get their first turn after the First Turn Delay.
        /// </summary>
        public bool HasStarted { get; private set; }
        /// <summary>
        /// The combatant whose turn has come and is waiting for its actions. Null when nobody is waiting.
        /// While this is set, SubmitTurn is the only way forward.
        /// </summary>
        public Combatant<T>? AwaitingTurn { get; private set; }
        /// <summary>
        /// In a simulation, every turn that came up, in order: whose it was and when. Nobody acts in a simulation,
        /// so the first one for a combatant is when it would next be able to decide something. Empty in a real combat.
        /// </summary>
        public IReadOnlyList<TurnNote<T>> TurnsNoted => _turnsNoted;
        private readonly List<TurnNote<T>> _turnsNoted = [];

        /// <summary>
        /// Runs the timeline until it terminates, asking each combatant's commander for its actions whenever its turn comes.
        /// The commander is handed a clone of the combat with the clone of its combatant, and what it hands back is applied here.
        /// </summary>
        /// <returns>What the timeline terminated with</returns>
        public override TerminationType Run()
        {
            while (true)
            {
                CombatStepResult result = Step();
                if (result == CombatStepResult.Ended)
                {
                    return _timeline.TerminationReason;
                }
                if (result == CombatStepResult.AwaitingTurn)
                {
                    AskCommanderForTurn();
                }
            }
        }
        /// <summary>
        /// Asks the commander of the combatant that is waiting what it does, and applies the answer.
        /// For whatever drives the combat with Step and wants a commander (an AI's, say) to answer a turn.
        /// </summary>
        /// <exception cref="InvalidOperationException">If no turn is waiting</exception>
        public void AskCommanderForTurn()
        {
            if (AwaitingTurn is null)
            {
                throw new InvalidOperationException("No turn is waiting for actions");
            }
            ICommandSeat<T> seat = _seats[AwaitingTurn.UUID];
            AbstractCombat<T> simulationBase = CloneForSimulation();
            //Made into a list before anything is applied, so a commander that works its answer out as it is read is finished first
            List<Action<T>> actions = [.. seat.AskForTurn(simulationBase)];
            SubmitTurn(actions);
        }
        /// <summary>
        /// Runs the timeline up to the next time it stops (one event occurring, and whatever happens at once because of it), then deals with a turn if one started.
        /// Use this with SubmitTurn to drive a combat from something that can't wait inside Run, such as a game's own loop.
        /// </summary>
        /// <returns>
        /// Ended if the timeline has terminated. AwaitingTurn if a combatant with a commander is waiting for its actions (AwaitingTurn says which).
        /// Advanced otherwise.
        /// </returns>
        /// <exception cref="InvalidOperationException">If a turn is waiting for its actions</exception>
        public CombatStepResult Step()
        {
            if (_timeline.Phase == TimelinePhase.Terminated)
            {
                return CombatStepResult.Ended;
            }
            if (AwaitingTurn is not null)
            {
                throw new InvalidOperationException($"{AwaitingTurn} is waiting for its actions. Call SubmitTurn before stepping again");
            }
            ChangeCount++;
            if (!HasStarted)
            {
                HasStarted = true;
                OnStarting();
                GiveTurnsToThoseWithout();
            }
            foreach (StepReport<T> report in _timeline.TakeSteps())
            {
                if (IsSimulation)
                {
                    Clock += report.AdvanceAmount;
                }
                if (!T.IsZero(report.AdvanceAmount))
                {
                    TimeAdvanced?.Invoke(report.AdvanceAmount);
                }
                OnStepTaken(report);
            }
            if (_timeline.Phase == TimelinePhase.Terminated)
            {
                OnEnded(_timeline.TerminationReason);
                return CombatStepResult.Ended;
            }
            _timeline.SetOpen();
            if (_turnHolder.Current is AbstractCombatant<T> holder)
            {
                //Taken out of the holder before anything else, so a clone made for this turn starts with nobody holding it
                _turnHolder.Clear();
                if (holder is Combatant<T> combatant && _commanders.ContainsKey(combatant))
                {
                    if (IsSimulation)
                    {
                        _turnsNoted.Add(new TurnNote<T>(combatant.UUID, Clock));
                    }
                    if (_seats.ContainsKey(combatant.UUID) && combatant.IsActive)
                    {
                        AwaitingTurn = combatant;
                        OnTurnStarted(combatant);
                        return CombatStepResult.AwaitingTurn;
                    }
                    //Nobody to ask, or it is asleep: the turn passes. One that is asleep gets a turn after it wakes.
                    OnTurnSkipped(combatant);
                }
            }
            GiveTurnsToThoseWithout();
            return CombatStepResult.Advanced;
        }
        /// <summary>
        /// Applies the actions for the turn that is waiting, in order, and ends that turn. It is all or nothing:
        /// the actions are tried on a clone first, and if any one of them isn't allowed there, or together they leave the combatant up with no next turn,
        /// none of them is applied here. The turn is then still waiting, so something else can be submitted for it.
        /// </summary>
        /// <remarks>
        /// One thing a combatant chooses can be several actions, and it should happen whole or not at all.
        /// They are tried in order on a clone, and not just checked one by one against the combat as it stands,
        /// since an action can be refused only because of one before it: a second cost that the first left too little for, say.
        /// </remarks>
        /// <param name="actions">What the combatant does this turn. One of them has to schedule its next turn</param>
        /// <param name="refusal">Null if the turn was taken. Otherwise which action wasn't allowed and why</param>
        /// <returns>True if the actions were applied and the turn is over. False if nothing was changed and the turn is still waiting</returns>
        /// <exception cref="InvalidOperationException">If no turn is waiting</exception>
        public bool TrySubmitTurn(IEnumerable<Action<T>> actions, out TurnRefusal<T>? refusal)
        {
            if (AwaitingTurn is null)
            {
                throw new InvalidOperationException("No turn is waiting for actions");
            }
            List<Action<T>> inOrder = [.. actions];
            refusal = TryOnAClone(inOrder, AwaitingTurn);
            if (refusal is not null)
            {
                if (refusal.Value.Action is Action<T> refused)
                {
                    OnActionCommitted(refused, false, refusal.Value.WhyNot);
                }
                return false;
            }
            ApplyForReal(inOrder);
            AwaitingTurn = null;
            GiveTurnsToThoseWithout();
            ChangeCount++;
            return true;
        }
        /// <summary>
        /// Applies some actions in order, all or nothing, outside of a turn: they are tried on a clone first, and if any one isn't allowed there, none is applied here.
        /// For setting something going that isn't anybody's turn, and for trying an Option on a simulation.
        /// </summary>
        /// <param name="actions">The actions, in order</param>
        /// <param name="refusal">Null if they were applied. Otherwise which action wasn't allowed and why</param>
        /// <returns>True if they were all applied. False if nothing was changed</returns>
        public bool TryCommitTogether(IEnumerable<Action<T>> actions, out TurnRefusal<T>? refusal)
        {
            List<Action<T>> inOrder = [.. actions];
            refusal = TryOnAClone(inOrder, null);
            if (refusal is not null)
            {
                return false;
            }
            ApplyForReal(inOrder);
            return true;
        }
        /// <summary>
        /// Says whether some actions could all be taken, in order, without taking them. This is the question to ask about an Option, which is several actions:
        /// asking each action by itself misses one that is only refused because of one before it.
        /// </summary>
        /// <param name="actions">The actions, in order</param>
        /// <returns>Null if they could all be taken. Otherwise which one couldn't and why</returns>
        public TurnRefusal<T>? WhyNotAllowedTogether(IEnumerable<Action<T>> actions)
        {
            return TryOnAClone([.. actions], null);
        }
        /// <summary>
        /// Tries some actions in order on a clone of this combat, and says what was wrong with them, if anything was.
        /// </summary>
        /// <param name="inOrder">The actions, in order</param>
        /// <param name="whoseTurn">
        /// The combatant whose turn these are for, or null if they aren't for a turn. For a turn, every action has to be that combatant's,
        /// and together they have to leave it with its next turn scheduled if it is still up
        /// </param>
        private TurnRefusal<T>? TryOnAClone(List<Action<T>> inOrder, Combatant<T>? whoseTurn)
        {
            BaseCombat<T> trial = (BaseCombat<T>)CloneForSimulation();
            foreach (Action<T> action in inOrder)
            {
                string? whyNot = whoseTurn is not null && action.CombatantUUID != whoseTurn.UUID
                    ? $"it is the turn of the combatant in slot {whoseTurn.UUID}, and this is for slot {action.CombatantUUID}"
                    : action.WhyNotAllowed(trial);
                if (whyNot is null && !action.CommitAction(trial))
                {
                    whyNot = "it wasn't allowed";
                }
                if (whyNot is not null)
                {
                    return new TurnRefusal<T>(action, whyNot);
                }
            }
            if (whoseTurn is not null && trial.ConvertToCombatant.TryGetValue(whoseTurn.UUID, out Combatant<T>? tried)
                && tried.State == CombatantState.Up && !tried.HasLeft && tried.TurnCard is null)
            {
                return new TurnRefusal<T>(null, "none of its actions schedules its next turn, so it would never act again");
            }
            return null;
        }
        private void ApplyForReal(List<Action<T>> inOrder)
        {
            ChangeCount++;
            foreach (Action<T> action in inOrder)
            {
                if (!action.CommitAction(this))
                {
                    throw new InvalidOperationException($"{action} was allowed on a clone of this combat and then refused here, which should never happen");
                }
                OnActionCommitted(action, true, null);
            }
        }
        /// <summary>
        /// The same as TrySubmitTurn, for when a refusal is a mistake and not something to carry on from: a commander handing back something its combatant can't do.
        /// </summary>
        /// <param name="actions">What the combatant does this turn. One of them has to schedule its next turn</param>
        /// <exception cref="InvalidOperationException">If no turn is waiting</exception>
        /// <exception cref="InvalidActionException">If one of the actions isn't allowed. None of them has been applied, and the turn is still waiting</exception>
        /// <exception cref="MissingTurnException">
        /// If the actions would leave the combatant up with no turn scheduled. Nothing would ever make it act again, which is wrong for one that is up.
        /// None of them has been applied, and the turn is still waiting
        /// </exception>
        public void SubmitTurn(IEnumerable<Action<T>> actions)
        {
            if (TrySubmitTurn(actions, out TurnRefusal<T>? refusal))
            {
                return;
            }
            if (refusal!.Value.Action is null)
            {
                throw new MissingTurnException(AwaitingTurn!);
            }
            throw new InvalidActionException($"{refusal.Value.Action} can't be taken, because {refusal.Value.WhyNot}. None of the turn's actions were applied");
        }
        /// <summary>
        /// Gives a turn to every combatant that should have one coming and doesn't: one that is able to act, has a commander, isn't Unaware and has no turn scheduled.
        /// That is one that hasn't had its first turn, has been revived, or has woken up.
        /// The first turn of one that was there when the fight started comes after the First Turn Delay, or its own if SetFirstTurnDelay gave it one. Any other comes after the Standard Delay.
        /// Both are stretched by the combatant's speed.
        /// </summary>
        /// <remarks>
        /// An Unaware combatant is left alone, since it gets a turn by itself the moment it stops being Unaware.
        /// A Paused one still has its turn, held. The timeline has to be Open.
        /// </remarks>
        protected void GiveTurnsToThoseWithout()
        {
            foreach (Combatant<T> combatant in _combatants)
            {
                if (!combatant.IsActive || combatant.TurnCard is not null || !_seats.ContainsKey(combatant.UUID) || combatant.HasStatus(StatusEffects.Unaware))
                {
                    continue;
                }
                bool first = _awaitingFirstTurn.Remove(combatant.UUID);
                T delay = first && _firstTurnDelays.TryGetValue(combatant.UUID, out T? ownDelay) && ownDelay is not null ? ownDelay
                    : RationalConversion.FromRational<T>(first ? BattleTuning.FirstTurnDelay : BattleTuning.StandardDelay);
                ScheduleTurn(combatant, T.Zero, T.Zero, delay);
            }
        }
        /// <summary>
        /// Gives the combatant in a slot its own wait before its first turn, in place of the First Turn Delay. It is stretched by the combatant's speed in the same way.
        /// It is for a fight where combatants with the same speed shouldn't all start at the same moment, without bringing speed into it.
        /// It only counts for a combatant that is there when the fight starts, and only for its first turn: one that joins later, or is revived, waits the Standard Delay.
        /// It belongs to the slot, so it is forgotten when the combatant there is removed.
        /// </summary>
        /// <param name="slot">The slot of the combatant</param>
        /// <param name="delay">How long to wait at the highest speed. 0 or more</param>
        /// <exception cref="ArgumentOutOfRangeException">If the delay is negative</exception>
        public void SetFirstTurnDelay(int slot, T delay)
        {
            if (T.IsNegative(delay))
            {
                throw new ArgumentOutOfRangeException(nameof(delay), delay, "A wait can't be negative");
            }
            _firstTurnDelays[slot] = delay;
        }
        /// <summary>
        /// Schedules a combatant's next turn and puts both of its cards on the timeline. See Combatant.CreateTurn for what the three times mean.
        /// The card for the end of the attack has the ComplexInstant priority.
        /// </summary>
        /// <param name="combatant">The combatant whose turn it is</param>
        /// <param name="windup">How long before the action starts, at the highest speed</param>
        /// <param name="ownTime">How long the action itself takes, which speed doesn't change</param>
        /// <param name="afterDelay">How long after the action until the turn, at the highest speed</param>
        /// <returns>The turn card</returns>
        public TurnCard<T> ScheduleTurn(Combatant<T> combatant, T windup, T ownTime, T afterDelay)
        {
            TurnCard<T> turn = combatant.CreateTurn(windup, ownTime, afterDelay, PriorityRank.ComplexInstant, out TurnRetimeCard<T> retime);
            AddToTimeline(turn);
            AddToTimeline(retime);
            return turn;
        }
        /// <summary>
        /// Puts an event on the timeline whichever way the timeline allows right now: AddEvent while it is Open, AddPossibleEvent while an event is occurring.
        /// </summary>
        public void AddToTimeline(Okazo<T> okazo)
        {
            ChangeCount++;
            if (_timeline.Phase == TimelinePhase.Open)
            {
                _timeline.AddEvent(okazo);
            }
            else
            {
                _timeline.AddPossibleEvent(okazo);
            }
        }
        #region For subclasses
        /// <summary>
        /// Called once, just before the first step of the fight, while the timeline is Open. Does nothing here.
        /// </summary>
        protected virtual void OnStarting()
        {
        }
        /// <summary>
        /// Called for every step the timeline takes. Does nothing here.
        /// </summary>
        protected virtual void OnStepTaken(StepReport<T> report)
        {
        }
        /// <summary>
        /// Called when a turn starts for a combatant that will be asked for actions. Does nothing here.
        /// </summary>
        protected virtual void OnTurnStarted(Combatant<T> combatant)
        {
        }
        /// <summary>
        /// Called when a combatant's turn comes and passes without it acting: it has no commander, or it isn't able to act. Does nothing here.
        /// </summary>
        protected virtual void OnTurnSkipped(Combatant<T> combatant)
        {
        }
        /// <summary>
        /// Called for each action of a turn as it is applied, and for the one action that got a turn refused. Does nothing here.
        /// </summary>
        /// <param name="action">The action</param>
        /// <param name="happened">False if it wasn't allowed, in which case none of the actions it came with were applied</param>
        /// <param name="whyNot">Why it wasn't allowed. Null if it happened</param>
        protected virtual void OnActionCommitted(Action<T> action, bool happened, string? whyNot)
        {
        }
        /// <summary>
        /// Called once the timeline has terminated. Does nothing here.
        /// </summary>
        protected virtual void OnEnded(TerminationType reason)
        {
        }
        #endregion
        #endregion
        #region What attacks ask of the combat
        /// <summary>
        /// Picks who an attack lands on when the one slot it was aimed at is empty.
        /// Here it is the next slot up from the empty one, looping back round to the lowest, whose combatant is on the same side as the one that left and isn't dead.
        /// A game will likely want a clearer rule of its own, and overrides this for it.
        /// </summary>
        /// <param name="emptySlot">The slot the attack was aimed at</param>
        /// <param name="wasPlayerControlled">Which side the combatant in that slot was on when the attack was chosen</param>
        /// <returns>The combatant to aim at instead. Null if there is nobody, in which case the attack does nothing</returns>
        public virtual Combatant<T>? PickReplacementTarget(int emptySlot, bool wasPlayerControlled)
        {
            Combatant<T>? lowest = null;
            Combatant<T>? nextUp = null;
            foreach (Combatant<T> candidate in _combatants)
            {
                if (candidate.IsPlayerControlled != wasPlayerControlled || candidate.IsDead || candidate.HasLeft)
                {
                    continue;
                }
                if (lowest is null || candidate.UUID < lowest.UUID)
                {
                    lowest = candidate;
                }
                if (candidate.UUID > emptySlot && (nextUp is null || candidate.UUID < nextUp.UUID))
                {
                    nextUp = candidate;
                }
            }
            return nextUp ?? lowest;
        }
        /// <summary>
        /// Called by a hit evaluator for its target, once it knows whether it hit and how well. Does nothing here.
        /// </summary>
        public virtual void NoteAttackResolved(AttackResolution<T> resolution)
        {
        }
        /// <summary>
        /// The face of the attack whose beat is being applied right now: its name, and who it is by and at. Null when no beat is.
        /// </summary>
        public ActionFace? BeatBeingApplied { get; private set; }
        private EventBundle<T, ActionFace>? _bundleBeingFilled;
        /// <summary>
        /// Called by a beat as it starts applying its actions, so that what they make joins its attack's bundle.
        /// </summary>
        /// <param name="face">The face of the attack</param>
        /// <param name="bundle">The attack's bundle, if it has one that is still open</param>
        public void BeginBeat(ActionFace face, EventBundle<T, ActionFace>? bundle)
        {
            BeatBeingApplied = face;
            _bundleBeingFilled = bundle;
        }
        /// <summary>
        /// Called by a beat once it has applied its actions.
        /// </summary>
        public void EndBeat()
        {
            BeatBeingApplied = null;
            _bundleBeingFilled = null;
        }
        /// <summary>
        /// Puts an event that an action has just made on the timeline. If a beat of an attack is being applied, the event also joins that attack's bundle.
        /// Actions use this for everything they make, so that an attack shows as one thing without any action having to know about bundles.
        /// </summary>
        public void StartEvent(Okazo<T> made)
        {
            if (_bundleBeingFilled is not null && !_bundleBeingFilled.HasEnded)
            {
                _bundleBeingFilled.Add(made);
            }
            AddToTimeline(made);
        }
        #endregion
        #region Cloning
        /// <summary>
        /// Clones the combat and everything in it to simulate on: the timeline with its events, every combatant, and the things they share.
        /// Commanders are not cloned, so in the clone nobody takes a turn. The clone is a simulation, with a SimulationRng,
        /// and it starts at the time this combat has reached.
        /// </summary>
        /// <remarks>The timeline has to be Open.</remarks>
        public override AbstractCombat<T> CloneForSimulation()
        {
            //The combat is what does the cloning, so it isn't an ICombatCloneable: nothing inside the clone scope is ever asked to clone it.
            //It makes the context, and puts its own clone in it for whatever inside names the combat.
            CloneContext context = new();
            BaseCombat<T> clone = CreateEmptyForClone(context);
            //Before the timeline is cloned: events on it that name this combat look up the combat's clone as they are cloned
            context.Register(this, clone);
            CopyPropertiesForClone(clone, context);
            _timeline.RewireAllEvents(context);
            return clone;
        }
        /// <summary>
        /// The clone of this combat that a context holds. For anything being cloned that names its combat, such as an event on the timeline:
        /// it can't ask the context to clone the combat, since the combat is what is doing the cloning, but the combat's clone is always there to be found,
        /// because CloneForSimulation registers it before anything else is cloned.
        /// </summary>
        /// <param name="context">The context of the cloning under way</param>
        /// <exception cref="UnrecoverableCloneException">If the context has no clone of this combat, which means the cloning wasn't started by this combat's CloneForSimulation</exception>
        public BaseCombat<T> CloneIn(CloneContext context)
        {
            if (context.TryGet(this, out BaseCombat<T> clone))
            {
                return clone;
            }
            throw new UnrecoverableCloneException("The context has no clone of this combat. Something that names the combat was cloned without the combat's CloneForSimulation starting it.");
        }
        /// <summary>
        /// Makes a new instance of this class with nothing set. A subclass overrides this to make one of itself.
        /// </summary>
        protected virtual BaseCombat<T> CreateEmptyForClone(CloneContext context)
        {
            return new BaseCombat<T>(true);
        }
        /// <summary>
        /// Fills in a clone to match this combat. Override this (but always call base.CopyPropertiesForClone first) in subclasses to copy any additional properties.
        /// </summary>
        /// <param name="clone">The new clone to modify. Already registered with the context</param>
        /// <param name="context">The clone context</param>
        protected virtual void CopyPropertiesForClone(BaseCombat<T> clone, CloneContext context)
        {
            clone._timeline = context.GetOrClone(_timeline);
            clone._turnHolder = context.GetOrClone(_turnHolder);
            clone._speeds = context.GetOrClone(_speeds);
            clone._groupCounter = context.GetOrClone(_groupCounter);
            foreach (Combatant<T> combatant in _combatants)
            {
                Combatant<T> combatantClone = (Combatant<T>)context.GetOrClone<AbstractCombatant<T>>(combatant);
                clone._combatants.Add(combatantClone);
                clone._commanders[combatantClone] = null;
                clone._bySlot[combatantClone.UUID] = combatantClone;
            }
            //So that a clone of a fight that hasn't started gives the same first turns
            clone._awaitingFirstTurn.UnionWith(_awaitingFirstTurn);
            foreach (KeyValuePair<int, T> delay in _firstTurnDelays)
            {
                clone._firstTurnDelays[delay.Key] = delay.Value;
            }
            clone._isSimulation = true;
            clone._rng = new SimulationRng(_rng, SimulationGuaranteedChance);
            clone.SimulationGuaranteedChance = SimulationGuaranteedChance;
            clone.EnemyCap = EnemyCap;
            //A clone of a fight that hasn't started hasn't started either, so whatever a subclass sets up at the start is set up in the clone too
            clone.HasStarted = HasStarted;
            //Whoever is waiting for actions here has no turn scheduled in the clone, which is what its commander needs to see
        }
        #endregion
        /// <summary>
        /// Describes what this combat has in it
        /// </summary>
        /// <returns></returns>
        public override string ToString()
        {
            return $"{GetType().Name} with {_combatants.Count} combatants" + (IsSimulation ? $" (a simulation, {Clock} in)" : "");
        }
    }
    /// <summary>
    /// What a step of a combat came to.
    /// </summary>
    public enum CombatStepResult
    {
        /// <summary>Time moved on or something occurred, and nothing needs answering</summary>
        Advanced,
        /// <summary>A combatant's turn has come and it is waiting for its actions</summary>
        AwaitingTurn,
        /// <summary>The timeline has terminated</summary>
        Ended
    }
    /// <summary>
    /// A turn that came up in a simulation.
    /// </summary>
    /// <typeparam name="T">The numeric type used for the timeline</typeparam>
    /// <param name="Slot">The slot of the combatant whose turn it was</param>
    /// <param name="Time">How long after the simulation was made it came</param>
    public readonly record struct TurnNote<T>(int Slot, T Time);
    /// <summary>
    /// Why a turn's actions weren't applied.
    /// </summary>
    /// <typeparam name="T">The numeric type used for the timeline</typeparam>
    /// <param name="Action">The action that wasn't allowed. Null if each of them was, and what was wrong is that together they schedule no next turn</param>
    /// <param name="WhyNot">The reason, worded to follow "it can't, because"</param>
    public readonly record struct TurnRefusal<T>(Action<T>? Action, string WhyNot) where T : INumber<T>;
}
