using Combat;
using Combatants;
using CoreMetrics;
using Meters;
using Rationalz;
using Timeline;
using Timeline.OkazoOptionalProperties;
namespace Combat_Test;

/// <summary>
/// Tests for AwaitArrivalAction: waiting on a meter that it sets moving, the estimated time running out first, waiting on a meter that moves by itself, and what it refuses.
/// </summary>
/// <remarks>Claude written, Romaji approved</remarks>
public class AwaitArrivalTests
{
    [Fact(DisplayName = "Waiting on Vibe sets it moving, the turn comes when it arrives, sooner than the estimated time, and the change stops there. A forecast sees the same")]
    public void TurnComesWhenTheMeterArrives()
    {
        int firstTurnDelay = RationalConversion.FromRational<int>(BattleTuning.FirstTurnDelay);
        Combat<int> combat = new(new SeededCombatRng(1));
        //A real combat doesn't count time, so the test does
        int clock = 0;
        combat.TimeAdvanced += amount => clock += amount;
        StatModificationMeter<int> waiterDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> waiterHealth = new(combat.Timeline, 100, 0, 100, waiterDefense, combat.GroupCounter);
        LinearContinuousMeter<int, double> vibe = CombatMeters.CreateVibe(combat.Timeline, 0);
        Combatant<int> waiter = new(waiterHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3), null, new Dictionary<MeterTypes, IMeter<int>> { [MeterTypes.Vibe] = vibe })
            { TurnHolder = combat.TurnHolder, UUID = 1 };
        StatModificationMeter<int> playerDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> playerHealth = new(combat.Timeline, 1000, 0, 1000, playerDefense, combat.GroupCounter);
        Combatant<int> player = new(playerHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 2, IsPlayerControlled = true };
        //A sixteenth of Vibe for each unit of time, so a half takes 8. It allows itself 30.
        AwaitArrivalAction<int> focus = new(1, MeterTypes.Vibe, new Rational<long>(1, 2), ThresholdDirection.Up, new Rational<long>(1, 16), 30);
        combat.RegisterNewCombatant(waiter, new ListCommander<int>([[focus], [new TakeTimeAction<int>(1, 0, 0, 50)]]));
        combat.RegisterNewCombatant(player, null);
        while (combat.Step() != CombatStepResult.AwaitingTurn) { }
        Assert.Equal(firstTurnDelay, clock);

        //Asked before it is taken, and again once it is under way, a forecast says the turn comes in 8, so the wait works the same on a clone
        Assert.Equal(8, combat.ForecastFor([focus]).WithActions.Combatants[1].NextTurnAt);
        combat.AskCommanderForTurn();
        Assert.Equal(8, combat.ForecastNothing().Combatants[1].NextTurnAt);
        while (combat.Step() != CombatStepResult.AwaitingTurn) { }

        Assert.Same(waiter, combat.AwaitingTurn);
        Assert.Equal(firstTurnDelay + 8, clock);
        Assert.Equal(0.5, vibe.CurrentValue, 9);
        //The change stopped when the turn came, so Vibe is where it arrived for as long as nothing else moves it
        combat.AskCommanderForTurn();
        while (combat.Step() != CombatStepResult.AwaitingTurn) { }
        Assert.Equal(firstTurnDelay + 8 + 50, clock);
        Assert.Equal(0.5, vibe.CurrentValue, 9);
    }
    [Fact(DisplayName = "If the estimated time is used up first the turn comes then, the change stops, and the meter getting there later brings no turn")]
    public void TurnComesWhenTheTimeIsUsedUp()
    {
        int firstTurnDelay = RationalConversion.FromRational<int>(BattleTuning.FirstTurnDelay);
        Combat<int> combat = new(new SeededCombatRng(1));
        //A real combat doesn't count time, so the test does
        int clock = 0;
        combat.TimeAdvanced += amount => clock += amount;
        StatModificationMeter<int> waiterDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> waiterHealth = new(combat.Timeline, 100, 0, 100, waiterDefense, combat.GroupCounter);
        LinearContinuousMeter<int, double> vibe = CombatMeters.CreateVibe(combat.Timeline, 0);
        Combatant<int> waiter = new(waiterHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3), null, new Dictionary<MeterTypes, IMeter<int>> { [MeterTypes.Vibe] = vibe })
            { TurnHolder = combat.TurnHolder, UUID = 1 };
        StatModificationMeter<int> playerDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> playerHealth = new(combat.Timeline, 1000, 0, 1000, playerDefense, combat.GroupCounter);
        Combatant<int> player = new(playerHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 2, IsPlayerControlled = true };
        //Towards Rage this time: a sixteenth less for each unit of time, wanting three quarters of the way there and allowing itself only 4
        AwaitArrivalAction<int> rage = new(1, MeterTypes.Vibe, new Rational<long>(-3, 4), ThresholdDirection.Down, new Rational<long>(-1, 16), 4);
        combat.RegisterNewCombatant(waiter, new ListCommander<int>([[rage], [new TakeTimeAction<int>(1, 0, 0, 50)]]));
        combat.RegisterNewCombatant(player, null);
        while (combat.Step() != CombatStepResult.AwaitingTurn) { }
        combat.AskCommanderForTurn();

        while (combat.Step() != CombatStepResult.AwaitingTurn) { }

        //It got a quarter of the way in the 4 it allowed
        Assert.Same(waiter, combat.AwaitingTurn);
        Assert.Equal(firstTurnDelay + 4, clock);
        Assert.Equal(-0.25, vibe.CurrentValue, 9);
        combat.AskCommanderForTurn();
        //Something else then takes its Vibe past where it had been waiting for. That wait is over, so its next turn is still the one it just scheduled
        Assert.True(combat.TryCommitTogether([new ChangeMeterAction<int>(2, 1, MeterTypes.Vibe, new Rational<long>(-7, 10))], out _));
        while (combat.Step() != CombatStepResult.AwaitingTurn) { }
        Assert.Equal(firstTurnDelay + 4 + 50, clock);
        Assert.Equal(-0.95, vibe.CurrentValue, 9);
    }
    [Fact(DisplayName = "With a rate of 0 it only waits, which works on a meter that moves in whole steps: here, for MP to build up")]
    public void WaitsOnAMeterThatMovesByItself()
    {
        int firstTurnDelay = RationalConversion.FromRational<int>(BattleTuning.FirstTurnDelay);
        Combat<int> combat = new(new SeededCombatRng(1));
        //A real combat doesn't count time, so the test does
        int clock = 0;
        combat.TimeAdvanced += amount => clock += amount;
        StatModificationMeter<int> waiterDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> waiterHealth = new(combat.Timeline, 100, 0, 100, waiterDefense, combat.GroupCounter);
        //1 MP every 4
        LinearDiscreteMeter<int, int> mp = CombatMeters.CreateRisingMeter(combat.Timeline, 0, 1000, 1, 4);
        Combatant<int> waiter = new(waiterHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3), null, new Dictionary<MeterTypes, IMeter<int>> { [MeterTypes.MP] = mp })
            { TurnHolder = combat.TurnHolder, UUID = 1 };
        StatModificationMeter<int> playerDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> playerHealth = new(combat.Timeline, 1000, 0, 1000, playerDefense, combat.GroupCounter);
        Combatant<int> player = new(playerHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 2, IsPlayerControlled = true };
        combat.RegisterNewCombatant(waiter, new ListCommander<int>());
        combat.RegisterNewCombatant(player, null);
        while (combat.Step() != CombatStepResult.AwaitingTurn) { }
        //Three more MP than it has now, which is three more gains: more than 8 away and no more than 12
        int wanted = mp.CurrentValue + 3;
        int asked = clock;

        //A meter that moves in whole steps can't be set moving
        Assert.Contains("whole steps", new AwaitArrivalAction<int>(1, MeterTypes.MP, new Rational<long>(wanted), ThresholdDirection.Up, new Rational<long>(1), 100).WhyNotAllowed(combat));
        combat.SubmitTurn([new AwaitArrivalAction<int>(1, MeterTypes.MP, new Rational<long>(wanted), ThresholdDirection.Up, Rational<long>.Zero, 100)]);
        while (combat.Step() != CombatStepResult.AwaitingTurn) { }

        Assert.Same(waiter, combat.AwaitingTurn);
        Assert.Equal(wanted, mp.CurrentValue);
        Assert.InRange(clock - asked, 9, 12);
        Assert.Equal(firstTurnDelay, asked);
    }
    [Fact(DisplayName = "Waiting is refused for a meter the combatant doesn't have, one already at or past the target in the direction asked for whatever the rate, a negative time, and a turn that is already scheduled")]
    public void RefusesWhatCannotBeWaitedFor()
    {
        Combat<int> combat = new(new SeededCombatRng(1));
        StatModificationMeter<int> waiterDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> waiterHealth = new(combat.Timeline, 100, 0, 100, waiterDefense, combat.GroupCounter);
        LinearContinuousMeter<int, double> vibe = CombatMeters.CreateVibe(combat.Timeline, 0.5);
        Combatant<int> waiter = new(waiterHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3), null, new Dictionary<MeterTypes, IMeter<int>> { [MeterTypes.Vibe] = vibe })
            { TurnHolder = combat.TurnHolder, UUID = 1 };
        combat.RegisterNewCombatant(waiter, null);
        Rational<long> half = new(1, 2);
        Rational<long> up = new(1, 16);

        Rational<long> quarter = new(1, 4);
        Rational<long> threeQuarters = new(3, 4);
        Assert.Contains("no MP", new AwaitArrivalAction<int>(1, MeterTypes.MP, new Rational<long>(3), ThresholdDirection.Up, Rational<long>.Zero, 10).WhyNotAllowed(combat));
        //Its Vibe is a half. At the target is refused whichever way it was to arrive
        Assert.Contains("already", new AwaitArrivalAction<int>(1, MeterTypes.Vibe, half, ThresholdDirection.Up, up, 10).WhyNotAllowed(combat));
        Assert.Contains("already", new AwaitArrivalAction<int>(1, MeterTypes.Vibe, half, ThresholdDirection.Down, -up, 10).WhyNotAllowed(combat));
        Assert.Contains("already", new AwaitArrivalAction<int>(1, MeterTypes.Vibe, half, ThresholdDirection.Both, Rational<long>.Zero, 10).WhyNotAllowed(combat));
        //Past the target in the direction asked for is refused whatever the rate: rising to a quarter when it is above that, even if it would be set falling,
        //and falling to three quarters when it is below that, even if it would be set rising
        foreach (Rational<long> rate in new[] { up, Rational<long>.Zero, -up })
        {
            Assert.Contains("already", new AwaitArrivalAction<int>(1, MeterTypes.Vibe, quarter, ThresholdDirection.Up, rate, 10).WhyNotAllowed(combat));
            Assert.Contains("already", new AwaitArrivalAction<int>(1, MeterTypes.Vibe, threeQuarters, ThresholdDirection.Down, rate, 10).WhyNotAllowed(combat));
            //Short of the target in the direction asked for is somewhere to get to, whatever the rate
            Assert.Null(new AwaitArrivalAction<int>(1, MeterTypes.Vibe, threeQuarters, ThresholdDirection.Up, rate, 10).WhyNotAllowed(combat));
            Assert.Null(new AwaitArrivalAction<int>(1, MeterTypes.Vibe, quarter, ThresholdDirection.Down, rate, 10).WhyNotAllowed(combat));
            //From whichever side, only being exactly there is refused
            Assert.Null(new AwaitArrivalAction<int>(1, MeterTypes.Vibe, quarter, ThresholdDirection.Both, rate, 10).WhyNotAllowed(combat));
            Assert.Null(new AwaitArrivalAction<int>(1, MeterTypes.Vibe, threeQuarters, ThresholdDirection.Both, rate, 10).WhyNotAllowed(combat));
        }
        Assert.Contains("negative", new AwaitArrivalAction<int>(1, MeterTypes.Vibe, threeQuarters, ThresholdDirection.Up, up, -1).WhyNotAllowed(combat));
        //It schedules the turn, so it can't follow something that already has, and nothing that schedules one can follow it
        Assert.NotNull(combat.WhyNotAllowedTogether([new TakeTimeAction<int>(1, 0, 0, 5), new AwaitArrivalAction<int>(1, MeterTypes.Vibe, threeQuarters, ThresholdDirection.Up, up, 10)]));
        Assert.NotNull(combat.WhyNotAllowedTogether([new AwaitArrivalAction<int>(1, MeterTypes.Vibe, threeQuarters, ThresholdDirection.Up, up, 10), new TakeTimeAction<int>(1, 0, 0, 5)]));
    }
}
