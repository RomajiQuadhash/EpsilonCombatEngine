using Combat;
using Combatants;
using CoreMetrics;
using Meters;
using Rationalz;
using Timeline;
using Timeline.OkazoOptionalProperties;
namespace Combat_Test;

/// <summary>
/// Tests for how a Combat ends a fight: the order of the rules, a revive at the same moment as the last knock out, a bleeding player holding the fight open, and escaping.
/// </summary>
/// <remarks>Claude written, Romaji approved</remarks>
public class FightEndTests
{
    [Fact(DisplayName = "The fight is won at the moment the last enemy is knocked out, and lost at the moment the last player is")]
    public void LastOneDownEndsTheFight()
    {
        foreach (bool playersLose in new[] { false, true })
        {
            Combat<int> combat = new(new SeededCombatRng(1));
            //A real combat doesn't count time, so the test does
            int clock = 0;
            combat.TimeAdvanced += amount => clock += amount;
            StatModificationMeter<int> playerDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
            HealthMeter<int> playerHealth = new(combat.Timeline, 100, 0, 100, playerDefense, combat.GroupCounter);
            Combatant<int> player = new(playerHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 1, IsPlayerControlled = true };
            StatModificationMeter<int> firstDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
            HealthMeter<int> firstHealth = new(combat.Timeline, 100, 0, 100, firstDefense, combat.GroupCounter);
            Combatant<int> firstEnemy = new(firstHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 2 };
            StatModificationMeter<int> secondDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
            HealthMeter<int> secondHealth = new(combat.Timeline, 100, 0, 100, secondDefense, combat.GroupCounter);
            Combatant<int> secondEnemy = new(secondHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 3 };
            combat.RegisterNewCombatant(player, null);
            combat.RegisterNewCombatant(firstEnemy, null);
            combat.RegisterNewCombatant(secondEnemy, null);
            if (playersLose)
            {
                combat.AddToTimeline(new InstantDamageEvent<int>(playerHealth, new Rational<long>(5000), 7, PriorityRank.InstantDamage, combat.Timeline));
            }
            else
            {
                combat.AddToTimeline(new InstantDamageEvent<int>(firstHealth, new Rational<long>(5000), 5, PriorityRank.InstantDamage, combat.Timeline));
                combat.AddToTimeline(new InstantDamageEvent<int>(secondHealth, new Rational<long>(5000), 9, PriorityRank.InstantDamage, combat.Timeline));
            }
            //Something long after, which the fight should never reach
            combat.AddToTimeline(new Card<int, string>(100, combat.Timeline, PriorityRank.None));

            TerminationType ending = combat.Run();

            Assert.Equal(playersLose ? TerminationType.DefeatedKO : TerminationType.Victory, ending);
            Assert.Equal(playersLose ? 7 : 9, clock);
        }
    }
    [Fact(DisplayName = "A revive card due at the same moment as the last player's knock out keeps the fight from being lost")]
    public void ReviveAtTheSameMomentPreventsTheLoss()
    {
        Combat<int> combat = new(new SeededCombatRng(1));
        //A real combat doesn't count time, so the test does
        int clock = 0;
        combat.TimeAdvanced += amount => clock += amount;
        StatModificationMeter<int> firstDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> firstHealth = new(combat.Timeline, 100, 0, 100, firstDefense, combat.GroupCounter);
        Combatant<int> first = new(firstHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 1, IsPlayerControlled = true };
        StatModificationMeter<int> secondDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> secondHealth = new(combat.Timeline, 100, 0, 100, secondDefense, combat.GroupCounter);
        Combatant<int> second = new(secondHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 2, IsPlayerControlled = true };
        StatModificationMeter<int> enemyDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> enemyHealth = new(combat.Timeline, 100, 0, 100, enemyDefense, combat.GroupCounter);
        Combatant<int> enemy = new(enemyHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 3 };
        combat.RegisterNewCombatant(first, null);
        combat.RegisterNewCombatant(second, null);
        combat.RegisterNewCombatant(enemy, null);
        //The first goes down at 5. The second goes down at 9, the same moment the first is brought back.
        combat.AddToTimeline(new InstantDamageEvent<int>(firstHealth, new Rational<long>(5000), 5, PriorityRank.InstantDamage, combat.Timeline));
        combat.AddToTimeline(new InstantDamageEvent<int>(secondHealth, new Rational<long>(5000), 9, PriorityRank.InstantDamage, combat.Timeline));
        combat.AddToTimeline(first.CreateReviveCard(9, 50));
        combat.AddToTimeline(new InstantDamageEvent<int>(enemyHealth, new Rational<long>(5000), 20, PriorityRank.InstantDamage, combat.Timeline));

        TerminationType ending = combat.Run();

        Assert.Equal(TerminationType.Victory, ending);
        Assert.Equal(20, clock);
        Assert.Equal(50, first.Health);
        Assert.True(second.IsKOd);
    }
    [Fact(DisplayName = "A player dying ends the fight as Killed even while other players are up")]
    public void APlayerDyingEndsTheFight()
    {
        Combat<int> combat = new(new SeededCombatRng(1));
        //A real combat doesn't count time, so the test does
        int clock = 0;
        combat.TimeAdvanced += amount => clock += amount;
        StatModificationMeter<int> firstDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> firstHealth = new(combat.Timeline, 100, 0, 100, firstDefense, combat.GroupCounter);
        Combatant<int> first = new(firstHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 1, IsPlayerControlled = true, CanBeKilled = true };
        StatModificationMeter<int> secondDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> secondHealth = new(combat.Timeline, 100, 0, 100, secondDefense, combat.GroupCounter);
        Combatant<int> second = new(secondHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 2, IsPlayerControlled = true };
        combat.RegisterNewCombatant(first, null);
        combat.RegisterNewCombatant(second, null);
        Card<int, string> atFive = new(5, combat.Timeline, PriorityRank.None);
        combat.AddToTimeline(atFive);
        MostRecentEventHolder<int> reached = new();
        atFive.Occurring += reached.OnTrigger;
        combat.AddToTimeline(new Card<int, string>(100, combat.Timeline, PriorityRank.None));
        while (reached.MostRecentEvent is null)
        {
            combat.Step();
        }
        Assert.Null(combat.LossDue());

        first.Kill();

        Assert.Equal(TerminationType.Killed, combat.LossDue());
        Assert.Equal(TerminationType.Killed, combat.Run());
        Assert.Equal(5, clock);
    }
    [Fact(DisplayName = "While a player is bleeding the fight stays open, even with every player at 0 or knocked out, and ends when the bleeding does")]
    public void ABleedingPlayerHoldsTheFightOpen()
    {
        Combat<int> combat = new(new SeededCombatRng(1));
        //A real combat doesn't count time, so the test does
        int clock = 0;
        combat.TimeAdvanced += amount => clock += amount;
        StatModificationMeter<int> bleederDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> bleederHealth = new(combat.Timeline, 100, 0, 100, bleederDefense, combat.GroupCounter);
        Combatant<int> bleeder = new(bleederHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 1, IsPlayerControlled = true, CanBeKilled = true };
        StatModificationMeter<int> otherDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> otherHealth = new(combat.Timeline, 100, 0, 100, otherDefense, combat.GroupCounter);
        Combatant<int> other = new(otherHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 2, IsPlayerControlled = true };
        StatModificationMeter<int> enemyDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> enemyHealth = new(combat.Timeline, 100, 0, 100, enemyDefense, combat.GroupCounter);
        Combatant<int> enemy = new(enemyHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 3 };
        combat.RegisterNewCombatant(bleeder, null);
        combat.RegisterNewCombatant(other, null);
        combat.RegisterNewCombatant(enemy, null);
        //A slow bleed from 1 to 41: 1 health every 10
        combat.AddToTimeline(enemy.CreateBleed(bleeder, new ModInstance<int, int>(10, 10), 1, 40));
        //The other player is knocked out at 5, and the bleeder is taken to 0 at 6, where bleeding keeps it up
        combat.AddToTimeline(new InstantDamageEvent<int>(otherHealth, new Rational<long>(5000), 5, PriorityRank.InstantDamage, combat.Timeline));
        combat.AddToTimeline(new InstantDamageEvent<int>(bleederHealth, new Rational<long>(1000), 6, PriorityRank.InstantDamage, combat.Timeline));

        TerminationType ending = combat.Run();

        //Not at 6. The bleed ended at 41 with it below 0, which knocked it out.
        Assert.Equal(TerminationType.DefeatedKO, ending);
        Assert.Equal(41, clock);
        Assert.True(bleeder.IsKOd);
    }
    [Fact(DisplayName = "A combat with no enemies in it is never won, and one with no players in it is never lost")]
    public void OneSidedCombatsDontEnd()
    {
        Combat<int> combat = new(new SeededCombatRng(1));
        //A real combat doesn't count time, so the test does
        int clock = 0;
        combat.TimeAdvanced += amount => clock += amount;
        StatModificationMeter<int> defense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> health = new(combat.Timeline, 100, 0, 100, defense, combat.GroupCounter);
        Combatant<int> player = new(health, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 1, IsPlayerControlled = true };
        combat.RegisterNewCombatant(player, null);
        combat.AddToTimeline(new Card<int, string>(10, combat.Timeline, PriorityRank.None));

        Assert.Null(combat.WinDue());
        Assert.Equal(TerminationType.NoEvents, combat.Run());
        Assert.Equal(10, clock);
    }
    [Fact(DisplayName = "Escaping ends the fight after the windup for a side that is allowed to, is refused for one that isn't, and fails if the escaper can't act by then")]
    public void Escaping()
    {
        foreach (bool knockedOutFirst in new[] { false, true })
        {
            Combat<int> combat = new(new SeededCombatRng(1)) { PlayersCanEscape = true };
            StatModificationMeter<int> playerDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
            //A real combat doesn't count time, so the test does
            int clock = 0;
            combat.TimeAdvanced += amount => clock += amount;
            HealthMeter<int> playerHealth = new(combat.Timeline, 100, 0, 100, playerDefense, combat.GroupCounter);
            Combatant<int> player = new(playerHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 1, IsPlayerControlled = true };
            StatModificationMeter<int> allyDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
            HealthMeter<int> allyHealth = new(combat.Timeline, 100, 0, 100, allyDefense, combat.GroupCounter);
            Combatant<int> ally = new(allyHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 2, IsPlayerControlled = true };
            StatModificationMeter<int> enemyDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
            HealthMeter<int> enemyHealth = new(combat.Timeline, 100, 0, 100, enemyDefense, combat.GroupCounter);
            Combatant<int> enemy = new(enemyHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 3 };
            combat.RegisterNewCombatant(player, null);
            combat.RegisterNewCombatant(ally, null);
            combat.RegisterNewCombatant(enemy, null);
            combat.AddToTimeline(new Card<int, string>(50, combat.Timeline, PriorityRank.None));
            if (knockedOutFirst)
            {
                combat.AddToTimeline(new InstantDamageEvent<int>(playerHealth, new Rational<long>(5000), 3, PriorityRank.InstantDamage, combat.Timeline));
            }

            Assert.NotNull(new EscapeAction<int>(3, 8).WhyNotAllowed(combat));
            Assert.False(new EscapeAction<int>(3, 8).CommitAction(combat));
            Assert.True(new EscapeAction<int>(1, 8).CommitAction(combat));
            TerminationType ending = combat.Run();

            if (knockedOutFirst)
            {
                //The escape came to nothing and the fight ran on to the end of what was on the timeline
                Assert.Equal(TerminationType.NoEvents, ending);
                Assert.Equal(50, clock);
            }
            else
            {
                Assert.Equal(TerminationType.Escape, ending);
                Assert.Equal(8, clock);
            }
        }
    }
    [Fact(DisplayName = "A simulation ends its fight the same way the real combat would, and the real combat is left running")]
    public void SimulationEndsTheFightToo()
    {
        Combat<int> combat = new(new SeededCombatRng(1));
        StatModificationMeter<int> playerDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> playerHealth = new(combat.Timeline, 100, 0, 100, playerDefense, combat.GroupCounter);
        Combatant<int> player = new(playerHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 1, IsPlayerControlled = true };
        StatModificationMeter<int> enemyDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> enemyHealth = new(combat.Timeline, 100, 0, 100, enemyDefense, combat.GroupCounter);
        Combatant<int> enemy = new(enemyHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 2 };
        combat.RegisterNewCombatant(player, null);
        combat.RegisterNewCombatant(enemy, null);
        combat.AddToTimeline(new InstantDamageEvent<int>(enemyHealth, new Rational<long>(5000), 9, PriorityRank.InstantDamage, combat.Timeline));
        Assert.Equal(CombatStepResult.Advanced, combat.Step());

        Combat<int> simulation = (Combat<int>)combat.CloneForSimulation();
        TerminationType simulated = simulation.Run();

        //The knock out had just happened when the clone was made, so the fight ends with no more time passing
        Assert.Equal(TerminationType.Victory, simulated);
        Assert.Equal(0, simulation.Clock);
        Assert.Equal(TerminationType.NotTerminated, combat.Timeline.TerminationReason);
        Assert.Equal(TerminationType.Victory, combat.Run());
    }
    [Fact(DisplayName = "An enemy whose death wins the fight wins it the moment it dies, while the other enemies are still up; knocked out, or not marked, it doesn't")]
    public void AnEnemyWhoseDeathWins()
    {
        Combat<int> combat = new(new SeededCombatRng(1));
        StatModificationMeter<int> playerDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> playerHealth = new(combat.Timeline, 100, 0, 100, playerDefense, combat.GroupCounter);
        Combatant<int> player = new(playerHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 1, IsPlayerControlled = true };
        StatModificationMeter<int> markedDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> markedHealth = new(combat.Timeline, 100, 0, 100, markedDefense, combat.GroupCounter);
        Combatant<int> marked = new(markedHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 2, CanBeKilled = true };
        StatModificationMeter<int> unmarkedDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> unmarkedHealth = new(combat.Timeline, 100, 0, 100, unmarkedDefense, combat.GroupCounter);
        Combatant<int> unmarked = new(unmarkedHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 3, CanBeKilled = true };
        StatModificationMeter<int> bystanderDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> bystanderHealth = new(combat.Timeline, 100, 0, 100, bystanderDefense, combat.GroupCounter);
        Combatant<int> bystander = new(bystanderHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 4 };
        combat.RegisterNewCombatant(player, null);
        combat.RegisterNewCombatant(marked, null);
        combat.RegisterNewCombatant(unmarked, null);
        combat.RegisterNewCombatant(bystander, null);
        combat.SetDeathWins(2);
        //Marking a player's slot does nothing: a player dying loses the fight
        combat.SetDeathWins(1);
        Assert.True(combat.DeathWins(2));
        Assert.False(combat.DeathWins(3));

        unmarked.Kill();
        Assert.Null(combat.WinDue());
        marked.KnockOut();
        Assert.Null(combat.WinDue());
        //A clone made now has the same rule, so a forecast knows a kill wins
        Combat<int> simulation = (Combat<int>)combat.CloneForSimulation();
        simulation.ConvertToCombatant[2].Kill();
        Assert.Equal(TerminationType.Victory, simulation.WinDue());

        marked.Kill();

        Assert.Equal(TerminationType.Victory, combat.WinDue());
        Assert.True(bystander.IsActive);
        Assert.Equal(TerminationType.Victory, combat.Run());
        //Unmarked again, the same death wins nothing
        combat.SetDeathWins(2, false);
        Assert.False(combat.DeathWins(2));
        Assert.Null(combat.WinDue());
    }
}
