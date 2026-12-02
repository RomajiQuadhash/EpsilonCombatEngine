using Combat;
using Combatants;
using CoreMetrics;
using Meters;
using Rationalz;
using Timeline;
using Timeline.OkazoOptionalProperties;
namespace Combat_Test;

/// <summary>
/// Tests for predictions: a forecast being what then happens, the combat being left as it was, when each combatant next decides, Guard changes, and fatal bleeding.
/// </summary>
/// <remarks>Claude written, Romaji approved</remarks>
public class ForecastTests
{
    [Fact(DisplayName = "A forecast says what an attack does beyond doing nothing, leaves the combat as it was, and is what then happens")]
    public void ForecastIsWhatHappens()
    {
        Combat<int> combat = new(new SimulationRng(new SeededCombatRng(1)));
        //A real combat doesn't count time, so the test does
        int clock = 0;
        combat.TimeAdvanced += amount => clock += amount;
        StatModificationMeter<int> attackerDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> attackerHealth = new(combat.Timeline, 100, 0, 100, attackerDefense, combat.GroupCounter);
        Combatant<int> attacker = new(attackerHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 1, IsPlayerControlled = true };
        StatModificationMeter<int> targetDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> targetHealth = new(combat.Timeline, 100, 0, 100, targetDefense, combat.GroupCounter);
        Combatant<int> target = new(targetHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 2 };
        combat.RegisterNewCombatant(attacker, null);
        combat.RegisterNewCombatant(target, null);
        //Something already going on: the target loses 20 over the next 10 whatever is done
        combat.AddToTimeline(attacker.CreateDamagePhase(targetHealth, new ModInstance<int, int>(40, 2), 0, 10, PriorityRank.DamagePhaseStart, PriorityRank.DamagePhaseEnd));
        AttackParameters strike = new("Strike", new Rational<long>(4), new Rational<long>(10), new Rational<long>(6), Rational<long>.One,
            [new Beat(Rational<long>.Zero, [new DamageOverTime(new Rational<long>(300), new Rational<long>(10), 5)])]);
        IReadOnlyList<Combat.Action<int>> actions = new Choice("Strike", ChoiceKind.Attack, TargetKind.OneOpponent, strike).CreateActions(combat, attacker, [2]);

        Forecast<int> forecast = combat.ForecastFor(actions);

        Assert.Equal(80, forecast.IfNothing.Combatants[2].Health);
        Assert.Equal(50, forecast.WithActions.Combatants[2].Health);
        Assert.Equal(-30, forecast.HealthChange(2));
        Assert.Equal(0, forecast.HealthChange(1));
        Assert.Equal(TerminationType.NoEvents, forecast.WithActions.Ending);
        //Nothing was done to the real combat
        Assert.Equal(100, targetHealth.CurrentValue);
        Assert.Null(attacker.TurnCard);
        Assert.Equal(0, clock);

        Assert.True(combat.TryCommitTogether(actions, out _));
        combat.Run();
        Assert.Equal(50, targetHealth.CurrentValue);
    }
    [Fact(DisplayName = "The forecast of doing nothing is kept and handed back until the combat changes, and a clone made meanwhile starts with it")]
    public void ForecastOfNothingIsKeptWhileFresh()
    {
        Combat<int> combat = new(new SimulationRng(new SeededCombatRng(1)));
        StatModificationMeter<int> attackerDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> attackerHealth = new(combat.Timeline, 100, 0, 100, attackerDefense, combat.GroupCounter);
        Combatant<int> attacker = new(attackerHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 1, IsPlayerControlled = true };
        StatModificationMeter<int> targetDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> targetHealth = new(combat.Timeline, 100, 0, 100, targetDefense, combat.GroupCounter);
        Combatant<int> target = new(targetHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 2 };
        combat.RegisterNewCombatant(attacker, null);
        combat.RegisterNewCombatant(target, null);
        //The target loses 20 over the next 10 whatever is done
        combat.AddToTimeline(attacker.CreateDamagePhase(targetHealth, new ModInstance<int, int>(40, 2), 0, 10, PriorityRank.DamagePhaseStart, PriorityRank.DamagePhaseEnd));
        AttackParameters strike = new("Strike", new Rational<long>(4), new Rational<long>(10), new Rational<long>(6), Rational<long>.One,
            [new Beat(Rational<long>.Zero, [new DamageOverTime(new Rational<long>(300), new Rational<long>(10), 5)])]);
        IReadOnlyList<Combat.Action<int>> actions = new Choice("Strike", ChoiceKind.Attack, TargetKind.OneOpponent, strike).CreateActions(combat, attacker, [2]);

        Outcome<int> first = combat.ForecastNothing();

        //Asked again, by itself and through the things that read it, it is the same one and not another like it
        Assert.Same(first, combat.ForecastNothing());
        Assert.Same(first, combat.ForecastFor(actions).IfNothing);
        Assert.Equal(BleedOutlook.NotBleeding, combat.BleedOutlookFor(target));
        Assert.Same(first, ((Combat<int>)combat.CloneForSimulation()).ForecastNothing());
        Assert.Same(first, combat.ForecastNothing());

        //Told to forget it, the combat works it out again and comes to the same
        combat.ForgetForecast();
        Outcome<int> afterForgetting = combat.ForecastNothing();
        Assert.NotSame(first, afterForgetting);
        Assert.Equal(80, afterForgetting.Combatants[2].Health);

        //Taking actions changes what doing nothing more leads to
        Assert.True(combat.TryCommitTogether(actions, out _));
        Outcome<int> afterActing = combat.ForecastNothing();
        Assert.NotSame(afterForgetting, afterActing);
        Assert.Equal(50, afterActing.Combatants[2].Health);
        Assert.Same(afterActing, combat.ForecastNothing());

        //So does a step
        combat.Step();
        Outcome<int> afterStepping = combat.ForecastNothing();
        Assert.NotSame(afterActing, afterStepping);
        Assert.Same(afterStepping, combat.ForecastNothing());

        //And so does an event put on the timeline directly, without the combat being told
        combat.Timeline.AddEvent(new Card<int, string>(500, combat.Timeline, PriorityRank.None));
        Assert.NotSame(afterStepping, combat.ForecastNothing());
    }
    [Fact(DisplayName = "A forecast says when each combatant with a turn coming would next decide, and that a knock out happens and when")]
    public void ForecastSaysWhoDecidesNextAndWhoGoesDown()
    {
        int firstTurnDelay = RationalConversion.FromRational<int>(BattleTuning.FirstTurnDelay);
        Combat<int> combat = new(new SimulationRng(new SeededCombatRng(1)));
        RandomCommander<int> commander = new();
        StatModificationMeter<int> fastDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> fastHealth = new(combat.Timeline, 100, 0, 100, fastDefense, combat.GroupCounter);
        Combatant<int> fast = new(fastHealth, combat.SpeedAggregator, 20, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 1, IsPlayerControlled = true };
        StatModificationMeter<int> slowDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> slowHealth = new(combat.Timeline, 20, 0, 100, slowDefense, combat.GroupCounter);
        Combatant<int> slow = new(slowHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 2 };
        StatModificationMeter<int> otherDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> otherHealth = new(combat.Timeline, 100, 0, 100, otherDefense, combat.GroupCounter);
        Combatant<int> other = new(otherHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 3 };
        combat.RegisterNewCombatant(fast, commander);
        combat.RegisterNewCombatant(slow, commander);
        combat.RegisterNewCombatant(other, commander);
        while (combat.Step() != CombatStepResult.AwaitingTurn) { }
        //The fast one's turn comes after the First Turn Delay and the other two, at half the speed, after twice that.
        //A forecast counts from when it is made, so for it those are one First Turn Delay away.
        AttackParameters bolt = new("Bolt", new Rational<long>(4), Rational<long>.Zero, new Rational<long>(6), Rational<long>.One,
            [new Beat(Rational<long>.Zero, [new InstantDamage(new Rational<long>(300))])]);

        Forecast<int> forecast = combat.ForecastFor(new Choice(bolt.Name, ChoiceKind.Attack, TargetKind.OneOpponent, bolt).CreateActions(combat, combat.ConvertToCombatant[1], [2]));

        CombatantOutcome<int> struck = forecast.WithActions.Combatants[2];
        Assert.Equal(CombatantState.KnockedOut, struck.State);
        Assert.True(struck.WentDown);
        Assert.Equal(4, struck.WentDownAt);
        //Knocked out before its turn came, so it never decides
        Assert.False(struck.HasNextTurn);
        Assert.True(forecast.IfNothing.Combatants[2].HasNextTurn);
        Assert.Equal(firstTurnDelay, forecast.IfNothing.Combatants[2].NextTurnAt);
        Assert.Equal(firstTurnDelay, forecast.WithActions.Combatants[3].NextTurnAt);
        //The attacker's own next turn: 4 of windup and 6 after
        Assert.Equal(10, forecast.WithActions.Combatants[1].NextTurnAt);
        Assert.False(forecast.IfNothing.Combatants[1].HasNextTurn);
        Assert.Equal(1, forecast.WithActions.PlayerTurns);
        //One enemy is still up, so the fight isn't over
        Assert.Equal(TerminationType.NoEvents, forecast.WithActions.Ending);
    }
    [Fact(DisplayName = "A forecast gives each change of a Guard's state and when, and a forecast that ends the fight says how")]
    public void ForecastGivesGuardChangesAndTheEnding()
    {
        Combat<int> combat = new(new SimulationRng(new SeededCombatRng(1)));
        StatModificationMeter<int> attackerDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> attackerHealth = new(combat.Timeline, 100, 0, 100, attackerDefense, combat.GroupCounter);
        Combatant<int> attacker = new(attackerHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 1, IsPlayerControlled = true };
        StatModificationMeter<int> targetDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int>.BuildGuard(combat.Timeline, 5, new Rational<long>(-3), new Rational<long>(3), out LinearContinuousMeter<int, double> guard, out StatModificationMeter<int> guardStrength);
        HealthMeter<int> targetHealth = new(combat.Timeline, 20, 0, 100, targetDefense, combat.GroupCounter, guard, guardStrength);
        Combatant<int> target = new(targetHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 2 };
        combat.RegisterNewCombatant(attacker, null);
        combat.RegisterNewCombatant(target, null);
        //Fast enough to take the Guard of 5 to 0, and more than enough to finish its 20 health
        AttackParameters strike = new("Strike", new Rational<long>(4), new Rational<long>(10), new Rational<long>(6), Rational<long>.One,
            [new Beat(Rational<long>.Zero, [new DamageOverTime(new Rational<long>(1000), new Rational<long>(10), 5)])]);

        Forecast<int> forecast = combat.ForecastFor(new Choice(strike.Name, ChoiceKind.Attack, TargetKind.OneOpponent, strike).CreateActions(combat, combat.ConvertToCombatant[1], [2]));

        Assert.Equal(TerminationType.Victory, forecast.WithActions.Ending);
        Assert.Equal(TerminationType.NoEvents, forecast.IfNothing.Ending);
        GuardChange<int> staggered = Assert.Single(forecast.WithActions.Combatants[2].GuardChanges);
        Assert.Equal(new GuardChange<int>(4, GuardTransition.BecameStaggered), staggered);
        Assert.Empty(forecast.IfNothing.Combatants[2].GuardChanges);
    }
    [Fact(DisplayName = "A bleeding combatant is bleeding fatally if it dies when nothing is done, and only bleeding if it doesn't")]
    public void FatalBleeding()
    {
        foreach (bool fatal in new[] { false, true })
        {
            Combat<int> combat = new(new SimulationRng(new SeededCombatRng(1)));
            //A real combat doesn't count time, so the test does
            int clock = 0;
            combat.TimeAdvanced += amount => clock += amount;
            StatModificationMeter<int> attackerDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
            HealthMeter<int> attackerHealth = new(combat.Timeline, 100, 0, 100, attackerDefense, combat.GroupCounter);
            Combatant<int> attacker = new(attackerHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 1 };
            StatModificationMeter<int> victimDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
            HealthMeter<int> victimHealth = new(combat.Timeline, 20, 0, 100, victimDefense, combat.GroupCounter);
            Combatant<int> victim = new(victimHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 2, IsPlayerControlled = true, CanBeKilled = true };
            combat.RegisterNewCombatant(attacker, null);
            combat.RegisterNewCombatant(victim, null);
            Assert.Equal(BleedOutlook.NotBleeding, combat.BleedOutlookFor(victim));
            //10 health every 5 from 1. It dies at -10. For 40 that is far more than it can take; for 10 it is 20, which leaves it at 0.
            combat.AddToTimeline(attacker.CreateBleed(victim, new ModInstance<int, int>(100, 5), 1, fatal ? 40 : 10));
            Card<int, string> atThree = new(3, combat.Timeline, PriorityRank.None);
            combat.AddToTimeline(atThree);
            MostRecentEventHolder<int> reached = new();
            atThree.Occurring += reached.OnTrigger;
            while (reached.MostRecentEvent is null)
            {
                combat.Step();
            }

            Assert.True(victim.IsBleeding);
            Assert.Equal(fatal ? BleedOutlook.Fatal : BleedOutlook.Bleeding, combat.BleedOutlookFor(victim));
            //Asking changed nothing
            Assert.Equal(20, victimHealth.CurrentValue);
            Assert.Equal(3, clock);
        }
    }
    [Fact(DisplayName = "Only a simulation can be run to its outcome")]
    public void RealCombatIsNotRunToItsOutcome()
    {
        Combat<int> combat = new(new SeededCombatRng(1));

        Assert.Throws<InvalidOperationException>(() => combat.RunToOutcome());
    }
    [Fact(DisplayName = "A forecast counts the damage each combatant takes on its health meter, so damage to one that ends at 0 either way still shows when it went down sooner")]
    public void ForecastCountsDamageTaken()
    {
        Combat<int> combat = new(new SimulationRng(new SeededCombatRng(1)));
        StatModificationMeter<int> attackerDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> attackerHealth = new(combat.Timeline, 100, 0, 100, attackerDefense, combat.GroupCounter);
        Combatant<int> attacker = new(attackerHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 1, IsPlayerControlled = true };
        StatModificationMeter<int> targetDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> targetHealth = new(combat.Timeline, 100, 0, 100, targetDefense, combat.GroupCounter);
        Combatant<int> target = new(targetHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 2 };
        StatModificationMeter<int> bystanderDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> bystanderHealth = new(combat.Timeline, 100, 0, 100, bystanderDefense, combat.GroupCounter);
        Combatant<int> bystander = new(bystanderHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 3 };
        combat.RegisterNewCombatant(attacker, null);
        combat.RegisterNewCombatant(target, null);
        combat.RegisterNewCombatant(bystander, null);
        //Already going on, and enough to knock the target out whatever is done: 4 a tick, every 2, for 60. And 20 over 10 on the bystander, which it survives
        combat.AddToTimeline(attacker.CreateDamagePhase(targetHealth, new ModInstance<int, int>(40, 2), 0, 60, PriorityRank.DamagePhaseStart, PriorityRank.DamagePhaseEnd));
        combat.AddToTimeline(attacker.CreateDamagePhase(bystanderHealth, new ModInstance<int, int>(40, 2), 0, 10, PriorityRank.DamagePhaseStart, PriorityRank.DamagePhaseEnd));
        //30 more on the target over 10, from 4
        AttackParameters strike = new("Strike", new Rational<long>(4), new Rational<long>(10), new Rational<long>(6), Rational<long>.One,
            [new Beat(Rational<long>.Zero, [new DamageOverTime(new Rational<long>(300), new Rational<long>(10), 5)])]);
        IReadOnlyList<Combat.Action<int>> actions = new Choice("Strike", ChoiceKind.Attack, TargetKind.OneOpponent, strike).CreateActions(combat, attacker, [2]);

        Forecast<int> forecast = combat.ForecastFor(actions);

        //The target is knocked out either way, so its health at the end is 0 either way and says nothing
        Assert.Equal(0, forecast.IfNothing.Combatants[2].Health);
        Assert.Equal(0, forecast.WithActions.Combatants[2].Health);
        //and it loses all of its health either way, but it goes down sooner with the Strike
        Assert.Equal(100, forecast.IfNothing.Combatants[2].DamageTaken);
        Assert.Equal(100, forecast.WithActions.Combatants[2].DamageTaken);
        Assert.True(forecast.WithActions.Combatants[2].WentDownAt < forecast.IfNothing.Combatants[2].WentDownAt);
        //One that isn't knocked out shows what it took, which its health at the end shows too
        Assert.Equal(20, forecast.WithActions.Combatants[3].DamageTaken);
        Assert.Equal(80, forecast.WithActions.Combatants[3].Health);
        Assert.Equal(0, forecast.WithActions.Combatants[3].HealingTaken);
        Assert.Equal(0, forecast.WithActions.Combatants[1].DamageTaken);
    }
}
