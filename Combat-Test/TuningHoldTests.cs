using Combat;
using Combatants;
using CoreMetrics;
using Meters;
using Rationalz;
using Timeline;
namespace Combat_Test;

/// <summary>
/// Tests for a fight keeping one ruleset from start to end: a real combat holds the tuning from when it is made until its fight ends, and a clone never does.
/// </summary>
/// <remarks>Claude written, Romaji approved</remarks>
[Collection(TuningCollection.Name)]
public class TuningHoldTests
{
    [Fact(DisplayName = "The tuning can't change from when a combat is made until its fight ends, a clone of it doesn't hold it, and after the end it can change")]
    public void AFightHoldsTheTuning()
    {
        //Anything other tests left behind is collected first, so that only this combat holds the tuning
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.False(BattleTuning.IsHeld);
        TuningValues changed = TuningValues.Initial with { StandardDelay = new(12, 1) };
        Combat<int> combat = new(new SeededCombatRng(1));
        try
        {
            StatModificationMeter<int> playerDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
            HealthMeter<int> playerHealth = new(combat.Timeline, 100, 0, 100, playerDefense, combat.GroupCounter);
            Combatant<int> player = new(playerHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 1, IsPlayerControlled = true };
            StatModificationMeter<int> enemyDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
            HealthMeter<int> enemyHealth = new(combat.Timeline, 100, 0, 100, enemyDefense, combat.GroupCounter);
            Combatant<int> enemy = new(enemyHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 2 };
            combat.RegisterNewCombatant(player, null);
            combat.RegisterNewCombatant(enemy, null);

            //Made but not yet started counts: its combatants were made under the tuning in use
            Assert.True(combat.IsHoldingTuning);
            Assert.Throws<InvalidOperationException>(() => BattleTuning.Use(changed));
            Assert.False(((Combat<int>)combat.CloneForSimulation()).IsHoldingTuning);

            enemy.KnockOut();
            Assert.Equal(TerminationType.Victory, combat.Run());

            Assert.False(combat.IsHoldingTuning);
            Assert.False(BattleTuning.IsHeld);
            BattleTuning.Use(changed);
            Assert.Same(changed, BattleTuning.Current);
        }
        finally
        {
            BattleTuning.Use(TuningValues.Initial);
        }
    }
}
