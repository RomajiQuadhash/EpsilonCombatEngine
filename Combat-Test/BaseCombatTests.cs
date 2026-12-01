using Combat;
using Combatants;
using CoreMetrics;
using Meters;
using Rationalz;
using Timeline;
using Timeline.OkazoOptionalProperties;
namespace Combat_Test;

/// <summary>
/// Tests for BaseCombat: who can be registered, removing, the clone made to simulate on, and the turn loop (Step, SubmitTurn, and who is given a turn when).
/// </summary>
/// <remarks>Claude written, Romaji approved</remarks>
public class BaseCombatTests
{
    [Fact(DisplayName = "A combatant that wasn't made with the combat's timeline, turn holder and speed aggregator is refused, and so is a second one in the same slot")]
    public void RegisteringRefusesWhatWouldGoWrongLater()
    {
        BaseCombat<int> combat = new(new SeededCombatRng(1));
        Timeline<int> otherTimeline = new();
        StatModificationMeter<int> strayDefense = new(otherTimeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> strayHealth = new(otherTimeline, 100, 0, 100, strayDefense, combat.GroupCounter);
        Combatant<int> onAnotherTimeline = new(strayHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder };
        StatModificationMeter<int> defense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> health = new(combat.Timeline, 100, 0, 100, defense, combat.GroupCounter);
        Combatant<int> withItsOwnHolder = new(health, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3));
        StatModificationMeter<int> secondDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> secondHealth = new(combat.Timeline, 100, 0, 100, secondDefense, combat.GroupCounter);
        Combatant<int> withItsOwnSpeeds = new(secondHealth, new MaxStatAggregator<int, SpeedMeter<int>>(), 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder };
        StatModificationMeter<int> goodDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> goodHealth = new(combat.Timeline, 100, 0, 100, goodDefense, combat.GroupCounter);
        Combatant<int> good = new(goodHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 1 };
        StatModificationMeter<int> twinDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> twinHealth = new(combat.Timeline, 100, 0, 100, twinDefense, combat.GroupCounter);
        Combatant<int> sameSlot = new(twinHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 1 };

        Assert.Throws<ArgumentException>(() => combat.RegisterNewCombatant(onAnotherTimeline, null));
        Assert.Throws<ArgumentException>(() => combat.RegisterNewCombatant(withItsOwnHolder, null));
        Assert.Throws<ArgumentException>(() => combat.RegisterNewCombatant(withItsOwnSpeeds, null));
        combat.RegisterNewCombatant(good, null);
        Assert.Throws<ArgumentException>(() => combat.RegisterNewCombatant(sameSlot, null));

        Assert.Same(good, Assert.Single(combat.Combatants));
        Assert.Same(good, combat.ConvertToCombatant[1]);
    }
    [Fact(DisplayName = "An enemy past the enemy cap is refused without throwing by TryRegisterNewCombatant, and the cap doesn't count players")]
    public void EnemyCapRefusesTheNextEnemy()
    {
        BaseCombat<int> combat = new(new SeededCombatRng(1)) { EnemyCap = 1 };
        StatModificationMeter<int> firstDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> firstHealth = new(combat.Timeline, 100, 0, 100, firstDefense, combat.GroupCounter);
        Combatant<int> firstEnemy = new(firstHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 1 };
        StatModificationMeter<int> secondDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> secondHealth = new(combat.Timeline, 100, 0, 100, secondDefense, combat.GroupCounter);
        Combatant<int> secondEnemy = new(secondHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 2 };
        StatModificationMeter<int> playerDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> playerHealth = new(combat.Timeline, 100, 0, 100, playerDefense, combat.GroupCounter);
        Combatant<int> player = new(playerHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 3, IsPlayerControlled = true };

        Assert.True(combat.TryRegisterNewCombatant<Combatant<int>>(firstEnemy, null));
        Assert.False(combat.TryRegisterNewCombatant<Combatant<int>>(secondEnemy, null));
        Assert.Throws<InvalidOperationException>(() => combat.RegisterNewCombatant(secondEnemy, null));
        Assert.True(combat.TryRegisterNewCombatant<Combatant<int>>(player, null));

        Assert.Equal(1, combat.EnemyCount);
        Assert.Equal(2, combat.Combatants.Count);
    }
    [Fact(DisplayName = "The first turn of everyone there at the start comes after the First Turn Delay stretched by their speed, so the fastest goes first")]
    public void FirstTurnsGoBySpeed()
    {
        int firstTurnDelay = RationalConversion.FromRational<int>(BattleTuning.FirstTurnDelay);
        BaseCombat<int> combat = new(new SeededCombatRng(1));
        //A real combat doesn't count time, so the test does
        int clock = 0;
        combat.TimeAdvanced += amount => clock += amount;
        RandomCommander<int> commander = new();
        StatModificationMeter<int> slowDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> slowHealth = new(combat.Timeline, 100, 0, 100, slowDefense, combat.GroupCounter);
        Combatant<int> slow = new(slowHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 1 };
        StatModificationMeter<int> fastDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> fastHealth = new(combat.Timeline, 100, 0, 100, fastDefense, combat.GroupCounter);
        Combatant<int> fast = new(fastHealth, combat.SpeedAggregator, 20, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 2 };
        combat.RegisterNewCombatant(slow, commander);
        combat.RegisterNewCombatant(fast, commander);

        while (combat.Step() != CombatStepResult.AwaitingTurn) { }

        //The First Turn Delay for the fastest
        Assert.Same(fast, combat.AwaitingTurn);
        Assert.Equal(firstTurnDelay, clock);
        Assert.Null(combat.TurnHolder.Current);
        combat.SubmitTurn([new TakeTimeAction<int>(2, 0, 0, 100)]);
        while (combat.Step() != CombatStepResult.AwaitingTurn) { }
        //Half the speed, so twice as long
        Assert.Same(slow, combat.AwaitingTurn);
        Assert.Equal(2 * firstTurnDelay, clock);
    }
    [Fact(DisplayName = "A combatant with no commander is never given a turn")]
    public void NoCommanderNoTurns()
    {
        BaseCombat<int> combat = new(new SeededCombatRng(1));
        //A real combat doesn't count time, so the test does
        int clock = 0;
        combat.TimeAdvanced += amount => clock += amount;
        StatModificationMeter<int> defense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> health = new(combat.Timeline, 100, 0, 100, defense, combat.GroupCounter);
        Combatant<int> alone = new(health, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 1 };
        combat.RegisterNewCombatant(alone, null);

        TerminationType ending = combat.Run();

        //Nothing was ever put on the timeline for it
        Assert.Equal(TerminationType.NoEvents, ending);
        Assert.Null(alone.TurnCard);
        Assert.Equal(0, clock);
    }
    [Fact(DisplayName = "Stepping while a turn is waiting throws, and so does submitting when none is")]
    public void TurnHasToBeAnsweredBeforeSteppingOn()
    {
        BaseCombat<int> combat = new(new SeededCombatRng(1));
        StatModificationMeter<int> defense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> health = new(combat.Timeline, 100, 0, 100, defense, combat.GroupCounter);
        Combatant<int> combatant = new(health, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 1 };
        combat.RegisterNewCombatant(combatant, new RandomCommander<int>());

        Assert.Throws<InvalidOperationException>(() => combat.SubmitTurn([]));
        while (combat.Step() != CombatStepResult.AwaitingTurn) { }
        Assert.Throws<InvalidOperationException>(() => combat.Step());

        combat.SubmitTurn([new TakeTimeAction<int>(1, 0, 0, 5)]);
        Assert.Null(combat.AwaitingTurn);
        Assert.Equal(CombatStepResult.Advanced, combat.Step());
    }
    [Fact(DisplayName = "A turn whose actions would leave an up combatant with no next turn throws, one for another combatant throws, and either way the turn is still waiting")]
    public void TurnHasToScheduleTheNextOne()
    {
        BaseCombat<int> combat = new(new SeededCombatRng(1));
        RandomCommander<int> commander = new();
        StatModificationMeter<int> firstDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> firstHealth = new(combat.Timeline, 100, 0, 100, firstDefense, combat.GroupCounter);
        Combatant<int> first = new(firstHealth, combat.SpeedAggregator, 20, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 1 };
        StatModificationMeter<int> secondDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> secondHealth = new(combat.Timeline, 100, 0, 100, secondDefense, combat.GroupCounter);
        Combatant<int> second = new(secondHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 2 };
        combat.RegisterNewCombatant(first, commander);
        combat.RegisterNewCombatant(second, commander);
        while (combat.Step() != CombatStepResult.AwaitingTurn) { }
        Assert.Same(first, combat.AwaitingTurn);

        Assert.Throws<InvalidActionException>(() => combat.SubmitTurn([new TakeTimeAction<int>(2, 0, 0, 5)]));
        //The turn is still waiting after that
        Assert.Same(first, combat.AwaitingTurn);
        MissingTurnException thrown = Assert.Throws<MissingTurnException>(() => combat.SubmitTurn([]));
        Assert.Same(first, thrown.Combatant);
        //Nothing was applied either time, so the turn is still there to be answered properly
        Assert.Same(first, combat.AwaitingTurn);
        combat.SubmitTurn([new TakeTimeAction<int>(1, 0, 0, 5)]);
        Assert.Null(combat.AwaitingTurn);
    }
    [Fact(DisplayName = "An Unaware combatant can't take an action that starts something new, and WhyNotAllowed says so without committing anything")]
    public void UnawareCannotStartAnything()
    {
        BaseCombat<int> combat = new(new SeededCombatRng(1));
        StatModificationMeter<int> defense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> health = new(combat.Timeline, 100, 0, 100, defense, combat.GroupCounter);
        Combatant<int> combatant = new(health, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 1 };
        combat.RegisterNewCombatant(combatant, null);
        TakeTimeAction<int> wait = new(1, 0, 0, 5);
        Assert.Null(wait.WhyNotAllowed(combat));
        StatusCard<int> unaware = new(combatant, StatusEffects.Unaware, null, 0, 50, PriorityRank.StatusEffectStart, PriorityRank.StatusEffectEnd, combat.Timeline);
        combat.AddToTimeline(unaware);
        MostRecentEventHolder<int> applied = new();
        unaware.Occurring += applied.OnTrigger;
        while (applied.MostRecentEvent is null)
        {
            combat.Step();
        }

        //Still active, which is why CommitAction's own check isn't enough
        Assert.True(combatant.IsActive);
        Assert.NotNull(wait.WhyNotAllowed(combat));
        Assert.False(wait.CommitAction(combat));
        Assert.Null(combatant.TurnCard);
        Assert.NotNull(new TakeTimeAction<int>(7, 0, 0, 5).WhyNotAllowed(combat));
        Assert.Throws<InvalidActionException>(() => new TakeTimeAction<int>(7, 0, 0, 5).CommitAction(combat));
    }
    [Fact(DisplayName = "A sleeping combatant's turn is skipped with nothing scheduled, and it gets a turn after the Standard Delay once it wakes")]
    public void SleeperGetsATurnAfterWaking()
    {
        int firstTurnDelay = RationalConversion.FromRational<int>(BattleTuning.FirstTurnDelay);
        int standardDelay = RationalConversion.FromRational<int>(BattleTuning.StandardDelay);
        BaseCombat<int> combat = new(new SeededCombatRng(1));
        //A real combat doesn't count time, so the test does
        int clock = 0;
        combat.TimeAdvanced += amount => clock += amount;
        StatModificationMeter<int> defense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> health = new(combat.Timeline, 100, 0, 100, defense, combat.GroupCounter);
        Combatant<int> sleeper = new(health, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 1 };
        combat.RegisterNewCombatant(sleeper, new RandomCommander<int>());
        //Asleep from 1 until 20 after its first turn comes
        int wakesAt = firstTurnDelay + 20;
        StatusCard<int> sleep = new(sleeper, StatusEffects.Sleep, null, 1, wakesAt - 1, PriorityRank.StatusEffectStart, PriorityRank.StatusEffectEnd, combat.Timeline);
        combat.AddToTimeline(sleep);

        while (combat.Step() != CombatStepResult.AwaitingTurn) { }

        //Its first turn passed while it slept, and the next came the Standard Delay after it woke
        Assert.Same(sleeper, combat.AwaitingTurn);
        Assert.Equal(wakesAt + standardDelay, clock);
    }
    [Fact(DisplayName = "A revived combatant gets a turn after the Standard Delay, and one that joins a fight under way does too")]
    public void RevivedAndLateJoinersGetAStandardDelay()
    {
        int standardDelay = RationalConversion.FromRational<int>(BattleTuning.StandardDelay);
        BaseCombat<int> combat = new(new SeededCombatRng(1));
        //A real combat doesn't count time, so the test does
        int clock = 0;
        combat.TimeAdvanced += amount => clock += amount;
        RandomCommander<int> commander = new();
        StatModificationMeter<int> defense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> health = new(combat.Timeline, 100, 0, 100, defense, combat.GroupCounter);
        Combatant<int> revived = new(health, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 1 };
        combat.RegisterNewCombatant(revived, commander);
        //Knocked out at 5 and brought back at 12
        combat.AddToTimeline(new InstantDamageEvent<int>(health, new Rational<long>(5000), 5, PriorityRank.InstantDamage, combat.Timeline));
        Card<int, int> revive = revived.CreateReviveCard(12, 50);
        combat.AddToTimeline(revive);
        MostRecentEventHolder<int> back = new();
        revive.Occurring += back.OnTrigger;
        while (back.MostRecentEvent is null)
        {
            combat.Step();
        }
        Assert.Equal(12, clock);
        StatModificationMeter<int> lateDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> lateHealth = new(combat.Timeline, 100, 0, 100, lateDefense, combat.GroupCounter);
        Combatant<int> late = new(lateHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 2 };
        combat.RegisterNewCombatant(late, commander);

        while (combat.Step() != CombatStepResult.AwaitingTurn) { }

        //Both the Standard Delay after 12, and the lower slot goes first
        Assert.Equal(12 + standardDelay, clock);
        Assert.Same(revived, combat.AwaitingTurn);
        combat.SubmitTurn([new TakeTimeAction<int>(1, 0, 0, 100)]);
        while (combat.Step() != CombatStepResult.AwaitingTurn) { }
        Assert.Equal(12 + standardDelay, clock);
        Assert.Same(late, combat.AwaitingTurn);
    }
    [Fact(DisplayName = "The clone to simulate on has clones of every combatant in the same slots, no commanders, a clock starting at 0, and a SimulationRng, and nobody takes a turn in it")]
    public void CloneForSimulationCopiesEverythingButTheCommanders()
    {
        int firstTurnDelay = RationalConversion.FromRational<int>(BattleTuning.FirstTurnDelay);
        BaseCombat<int> combat = new(new SeededCombatRng(1)) { EnemyCap = 4 };
        RandomCommander<int> commander = new();
        //A real combat doesn't count time, so the test does
        int clock = 0;
        combat.TimeAdvanced += amount => clock += amount;
        StatModificationMeter<int> firstDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> firstHealth = new(combat.Timeline, 100, 0, 100, firstDefense, combat.GroupCounter);
        Combatant<int> first = new(firstHealth, combat.SpeedAggregator, 20, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 1 };
        StatModificationMeter<int> secondDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> secondHealth = new(combat.Timeline, 100, 0, 100, secondDefense, combat.GroupCounter);
        Combatant<int> second = new(secondHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 2 };
        combat.RegisterNewCombatant(first, commander);
        combat.RegisterNewCombatant(second, commander);
        while (combat.Step() != CombatStepResult.AwaitingTurn) { }

        BaseCombat<int> clone = (BaseCombat<int>)combat.CloneForSimulation();

        Assert.True(clone.IsSimulation);
        Assert.False(combat.IsSimulation);
        Assert.IsType<SimulationRng>(clone.SharedRng);
        //The First Turn Delay has passed in the real fight, and the clone counts from when it was made
        Assert.Equal(0, clone.Clock);
        Assert.Equal(4, clone.EnemyCap);
        Assert.NotSame(combat.Timeline, clone.Timeline);
        Assert.Equal([1, 2], clone.Combatants.Select(c => c.UUID));
        Assert.NotSame(first, clone.ConvertToCombatant[1]);
        Assert.All(clone.CombatantsAndCommanders.Values, Assert.Null);
        Assert.Same(clone.TurnHolder, clone.ConvertToCombatant[1].TurnHolder);
        Assert.Null(clone.TurnHolder.Current);
        //The one whose turn it is has no turn scheduled in the clone. The other's comes the First Turn Delay later, at half the speed, and is only noted.
        Assert.Null(clone.ConvertToCombatant[1].TurnCard);
        Assert.Equal(TerminationType.NoEvents, clone.Run());
        Assert.Equal([new TurnNote<int>(2, firstTurnDelay)], clone.TurnsNoted);
        Assert.Equal(firstTurnDelay, clone.Clock);
        //The original is as it was
        Assert.Same(first, combat.AwaitingTurn);
        Assert.Equal(firstTurnDelay, clock);
        Assert.NotNull(second.TurnCard);
    }
    [Fact(DisplayName = "Removing a combatant has it leave the fight and empties its slot, so its turn never comes")]
    public void RemovingEmptiesTheSlot()
    {
        BaseCombat<int> combat = new(new SeededCombatRng(1));
        RandomCommander<int> commander = new();
        StatModificationMeter<int> firstDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> firstHealth = new(combat.Timeline, 100, 0, 100, firstDefense, combat.GroupCounter);
        Combatant<int> leaver = new(firstHealth, combat.SpeedAggregator, 20, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 1 };
        StatModificationMeter<int> secondDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> secondHealth = new(combat.Timeline, 100, 0, 100, secondDefense, combat.GroupCounter);
        Combatant<int> stays = new(secondHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 2 };
        combat.RegisterNewCombatant(leaver, commander);
        combat.RegisterNewCombatant(stays, commander);
        Assert.Equal(CombatStepResult.Advanced, combat.Step());
        Assert.NotNull(leaver.TurnCard);

        Assert.True(combat.RemoveCombatant(leaver));
        Assert.False(combat.RemoveCombatant(leaver));

        Assert.True(leaver.HasLeft);
        Assert.Null(leaver.TurnCard);
        Assert.False(combat.ConvertToCombatant.ContainsKey(1));
        Assert.Same(stays, Assert.Single(combat.Combatants));
        while (combat.Step() != CombatStepResult.AwaitingTurn) { }
        Assert.Same(stays, combat.AwaitingTurn);
    }
    [Fact(DisplayName = "A combatant given its own first turn delay waits that, stretched by its speed, in place of the First Turn Delay, and only for its first turn")]
    public void OwnFirstTurnDelay()
    {
        int firstTurnDelay = RationalConversion.FromRational<int>(BattleTuning.FirstTurnDelay);
        int standardDelay = RationalConversion.FromRational<int>(BattleTuning.StandardDelay);
        BaseCombat<int> combat = new(new SeededCombatRng(1));
        //A real combat doesn't count time, so the test does
        int clock = 0;
        combat.TimeAdvanced += amount => clock += amount;
        RandomCommander<int> commander = new();
        StatModificationMeter<int> usualDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> usualHealth = new(combat.Timeline, 100, 0, 100, usualDefense, combat.GroupCounter);
        Combatant<int> usual = new(usualHealth, combat.SpeedAggregator, 20, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 1 };
        StatModificationMeter<int> earlyDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> earlyHealth = new(combat.Timeline, 100, 0, 100, earlyDefense, combat.GroupCounter);
        Combatant<int> early = new(earlyHealth, combat.SpeedAggregator, 20, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 2 };
        StatModificationMeter<int> slowDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> slowHealth = new(combat.Timeline, 100, 0, 100, slowDefense, combat.GroupCounter);
        Combatant<int> slow = new(slowHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 3 };
        combat.RegisterNewCombatant(usual, commander);
        combat.RegisterNewCombatant(early, commander);
        combat.RegisterNewCombatant(slow, commander);
        //Both shorter than the First Turn Delay, so they come first
        int earlyWait = firstTurnDelay / 3;
        int slowWait = firstTurnDelay / 5;
        combat.SetFirstTurnDelay(2, earlyWait);
        combat.SetFirstTurnDelay(3, slowWait);
        Assert.Throws<ArgumentOutOfRangeException>(() => combat.SetFirstTurnDelay(1, -1));

        while (combat.Step() != CombatStepResult.AwaitingTurn) { }
        Assert.Same(early, combat.AwaitingTurn);
        Assert.Equal(earlyWait, clock);
        //Its next turn comes far later than anyone else's first, so the others' first turns come next
        combat.SubmitTurn([new TakeTimeAction<int>(2, 0, 0, 10 * firstTurnDelay)]);
        while (combat.Step() != CombatStepResult.AwaitingTurn) { }
        //Half the speed of the fastest, so its own delay is stretched to twice as long
        Assert.Same(slow, combat.AwaitingTurn);
        Assert.Equal(2 * slowWait, clock);
        combat.SubmitTurn([new TakeTimeAction<int>(3, 0, 0, 10 * firstTurnDelay)]);
        while (combat.Step() != CombatStepResult.AwaitingTurn) { }
        //One with no delay of its own still waits the First Turn Delay
        Assert.Same(usual, combat.AwaitingTurn);
        Assert.Equal(firstTurnDelay, clock);

        //Its own delay was for its first turn only: knocked out and revived, it waits the Standard Delay like anyone else
        combat.SubmitTurn([new TakeTimeAction<int>(1, 0, 0, 10 * firstTurnDelay)]);
        early.KnockOut();
        early.Revive(50);
        int revivedAt = clock;
        while (combat.Step() != CombatStepResult.AwaitingTurn) { }
        Assert.Same(early, combat.AwaitingTurn);
        Assert.Equal(revivedAt + standardDelay, clock);
    }
}
