using Combat;
using Combatants;
using CoreMetrics;
using Meters;
using Rationalz;
using Timeline;
using Timeline.OkazoOptionalProperties;
namespace Combat_Test;

/// <summary>
/// Tests for the commanders: what a combatant is offered, the random one picking from that, the scoring one's scores, its hard line and its pick, and the one that is handed its turns as a list.
/// </summary>
/// <remarks>Claude written, Romaji approved</remarks>
public class CommanderTests
{
    [Fact(DisplayName = "A combatant's candidates are each of its Choices with each target it could be aimed at, leaving out what isn't allowed right now")]
    public void CandidatesAreChoicesWithTargets()
    {
        Combat<int> combat = new(new SeededCombatRng(1));
        StatModificationMeter<int> userDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> userHealth = new(combat.Timeline, 100, 0, 100, userDefense, combat.GroupCounter);
        LinearDiscreteMeter<int, int> mp = CombatMeters.CreateRisingMeter(combat.Timeline, 1, 10, 0, 1);
        Combatant<int> user = new(userHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3), null, new Dictionary<MeterTypes, IMeter<int>> { [MeterTypes.MP] = mp })
            { TurnHolder = combat.TurnHolder, UUID = 1 };
        StatModificationMeter<int> allyDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> allyHealth = new(combat.Timeline, 100, 0, 100, allyDefense, combat.GroupCounter);
        Combatant<int> ally = new(allyHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 2 };
        StatModificationMeter<int> firstDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> firstHealth = new(combat.Timeline, 100, 0, 100, firstDefense, combat.GroupCounter);
        Combatant<int> firstPlayer = new(firstHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 3, IsPlayerControlled = true };
        StatModificationMeter<int> secondDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> secondHealth = new(combat.Timeline, 100, 0, 100, secondDefense, combat.GroupCounter);
        Combatant<int> secondPlayer = new(secondHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 4, IsPlayerControlled = true };
        combat.RegisterNewCombatant(user, null);
        combat.RegisterNewCombatant(ally, null);
        combat.RegisterNewCombatant(firstPlayer, null);
        combat.RegisterNewCombatant(secondPlayer, null);
        AttackParameters hit = new("Hit", new Rational<long>(1), Rational<long>.Zero, new Rational<long>(5), Rational<long>.One, [new Beat(Rational<long>.Zero, [new InstantDamage(new Rational<long>(100))])]);
        AttackParameters costly = new("Costly", new Rational<long>(1), Rational<long>.Zero, new Rational<long>(5), Rational<long>.One, [new Beat(Rational<long>.Zero, [new InstantDamage(new Rational<long>(100))])], Costs: [new MeterCost(MeterTypes.MP, 3)]);
        AttackParameters raise = new("Raise", new Rational<long>(1), Rational<long>.Zero, new Rational<long>(5), Rational<long>.One, [new Beat(Rational<long>.Zero, [new Revive(40)], RollsToHit: false)]);
        AttackParameters nothing = new("Wait", Rational<long>.Zero, Rational<long>.Zero, new Rational<long>(5), Rational<long>.One, []);
        //The commander holds the Choices. It doesn't have to be the one in the combat to say what they come to.
        RandomCommander<int> commander = new();
        commander.SetChoices(1,
        [
            new Choice("Hit", ChoiceKind.Attack, TargetKind.OneOpponent, hit),
            new Choice("Sweep", ChoiceKind.Attack, TargetKind.AllOpponents, hit),
            new Choice("Costly", ChoiceKind.Attack, TargetKind.OneOpponent, costly),
            new Choice("Raise", ChoiceKind.Attack, TargetKind.OneAlly, raise, TargetState.KnockedOut),
            new Choice("Anyone", ChoiceKind.Attack, TargetKind.Anyone, hit),
            new Choice("Wait", ChoiceKind.Wait, TargetKind.Self, nothing),
            new Choice("Run", ChoiceKind.Escape, TargetKind.Self, nothing),
        ]);

        IReadOnlyList<Candidate<int>> candidates = commander.CandidatesFor(combat, user);

        //Hit at each player, Sweep at both, and Wait. Costly needs 3 MP and it has 1, nobody on its side is knocked out to Raise, and nobody may escape.
        Assert.Equal(["Hit:3", "Hit:4", "Sweep:3,4", "Anyone:1", "Anyone:2", "Anyone:3", "Anyone:4", "Wait:1"], candidates.Select(c => $"{c.Choice.Name}:{string.Join(",", c.TargetSlots)}"));
        //An attack is its beat and then the time it takes. Waiting is only the time.
        Assert.Equal([typeof(BeatAction<int>), typeof(TakeTimeAction<int>)], candidates[0].Actions.Select(action => action.GetType()));
        Assert.IsType<TakeTimeAction<int>>(Assert.Single(candidates[7].Actions));
        ally.KnockOut();
        Assert.Contains(commander.CandidatesFor(combat, user), c => c.Choice.Name == "Raise" && c.TargetSlots.SequenceEqual([2]));
    }
    [Fact(DisplayName = "The random commander picks something its combatant is allowed to do, and waits for the Standard Delay when there is nothing")]
    public void RandomCommanderPicksFromWhatIsAllowed()
    {
        int standardDelay = RationalConversion.FromRational<int>(BattleTuning.StandardDelay);
        Combat<int> combat = new(new SeededCombatRng(1));
        RandomCommander<int> commander = new();
        StatModificationMeter<int> userDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> userHealth = new(combat.Timeline, 100, 0, 100, userDefense, combat.GroupCounter);
        Combatant<int> user = new(userHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 1 };
        StatModificationMeter<int> playerDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> playerHealth = new(combat.Timeline, 1000, 0, 1000, playerDefense, combat.GroupCounter);
        Combatant<int> player = new(playerHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 2, IsPlayerControlled = true };
        combat.RegisterNewCombatant(user, commander);
        combat.RegisterNewCombatant(player, null);
        List<Combat.Action<int>> taken = [];
        combat.ActionCommitted += committed => taken.Add(committed.Action);

        //Nothing to choose from on its first turn
        while (combat.Step() != CombatStepResult.AwaitingTurn) { }
        combat.AskCommanderForTurn();
        Assert.Equal(new TakeTimeAction<int>(1, 0, 0, standardDelay), Assert.Single(taken));

        AttackParameters hit = new("Hit", new Rational<long>(1), Rational<long>.Zero, new Rational<long>(5), Rational<long>.One, [new Beat(Rational<long>.Zero, [new InstantDamage(new Rational<long>(100))])]);
        AttackParameters jab = new("Jab", new Rational<long>(1), Rational<long>.Zero, new Rational<long>(3), Rational<long>.One, [new Beat(Rational<long>.Zero, [new InstantDamage(new Rational<long>(50))])]);
        commander.SetChoices(1, [new Choice("Hit", ChoiceKind.Attack, TargetKind.OneOpponent, hit), new Choice("Jab", ChoiceKind.Attack, TargetKind.OneOpponent, jab)]);
        for (int turn = 0; turn < 30; turn++)
        {
            while (combat.Step() != CombatStepResult.AwaitingTurn) { }
            combat.AskCommanderForTurn();
        }

        //Both came up, and nothing else did
        List<string> names = taken.Skip(1).OfType<BeatAction<int>>().Select(beat => beat.Face.Name).ToList();
        Assert.Equal(30, names.Count);
        Assert.Contains("Hit", names);
        Assert.Contains("Jab", names);
#pragma warning disable CA1861 // Avoid constant arrays as arguments
        Assert.All(names, name => Assert.Contains(name, new[] { "Hit", "Jab" }));
#pragma warning restore CA1861 // Avoid constant arrays as arguments
    }
    [Fact(DisplayName = "A forecast that ends with its side winning scores the victory value, less for each turn the other side gets first, whatever else is in it")]
    public void WinningScoresTheVictoryValue()
    {
        Timeline<int> timeline = new();
        StatModificationMeter<int> defense = new(timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> health = new(timeline, 100, 0, 100, defense, new ModifierGroupCounter());
        Combatant<int> enemy = new(health, new MaxStatAggregator<int, SpeedMeter<int>>(), 10, new Rational<long>(-3), new Rational<long>(3)) { UUID = 1 };
        ScoringCommander<int> commander = new(new AiSettings(VictoryValue: 1000, DecayScale: 1));
        Choice choice = new("Hit", ChoiceKind.Attack, TargetKind.OneOpponent, new AttackParameters("Hit", Rational<long>.Zero, Rational<long>.Zero, Rational<long>.Zero, Rational<long>.One, []), Bias: new Rational<long>(50));
        Dictionary<int, CombatantOutcome<int>> everyone = new()
        {
            //The one being commanded went down in it too, which a win doesn't care about
            [1] = new(1, false, 0, 100, CombatantState.KnockedOut, true, 5, false, 0, []),
            [2] = new(2, true, 0, 100, CombatantState.KnockedOut, true, 9, false, 0, []),
        };
        Outcome<int> ifNothing = new(TerminationType.NoEvents, 50, new Dictionary<int, CombatantOutcome<int>>
        {
            [1] = new(1, false, 100, 100, CombatantState.Up, false, 0, false, 0, []),
            [2] = new(2, true, 100, 100, CombatantState.Up, false, 0, false, 0, []),
        }, [], 0);

        double atOnce = commander.Score(new Outcome<int>(TerminationType.DefeatedKO, 9, everyone, [], 0), ifNothing, enemy, choice);
        double afterOneTurn = commander.Score(new Outcome<int>(TerminationType.Killed, 9, everyone, [new TurnNote<int>(2, 4)], 1), ifNothing, enemy, choice);
        double afterThreeTurns = commander.Score(new Outcome<int>(TerminationType.DefeatedKO, 9, everyone, [new TurnNote<int>(2, 4), new TurnNote<int>(2, 6), new TurnNote<int>(2, 8)], 3), ifNothing, enemy, choice);

        Assert.Equal(1000, atOnce, 9);
        Assert.Equal(500, afterOneTurn, 9);
        Assert.Equal(250, afterThreeTurns, 9);
    }
    [Fact(DisplayName = "A forecast that doesn't win scores damage and knock outs dealt, less its own side's losses and penalties times Preservation, plus the Choice's Bias")]
    public void ScoreAddsUpInPercentOfMaximumHealth()
    {
        Timeline<int> timeline = new();
        StatModificationMeter<int> defense = new(timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> health = new(timeline, 100, 0, 100, defense, new ModifierGroupCounter());
        Combatant<int> self = new(health, new MaxStatAggregator<int, SpeedMeter<int>>(), 10, new Rational<long>(-3), new Rational<long>(3)) { UUID = 1 };
        ScoringCommander<int> commander = new(new AiSettings(KoReward: 70, DownPenalty: 60, SelfPenalty: 100, Preservation: 2));
        Choice choice = new("Hit", ChoiceKind.Attack, TargetKind.OneOpponent, new AttackParameters("Hit", Rational<long>.Zero, Rational<long>.Zero, Rational<long>.Zero, Rational<long>.One, []), Bias: new Rational<long>(5));
        Outcome<int> ifNothing = new(TerminationType.NoEvents, 50, new Dictionary<int, CombatantOutcome<int>>
        {
            [1] = new(1, false, 50, 100, CombatantState.Up, false, 0, false, 0, []),
            [2] = new(2, false, 150, 200, CombatantState.Up, false, 0, false, 0, []),
            [3] = new(3, false, 40, 100, CombatantState.Up, false, 0, false, 0, []),
            [4] = new(4, true, 30, 100, CombatantState.Up, false, 0, false, 0, []),
            [5] = new(5, true, 80, 200, CombatantState.Up, false, 0, false, 0, []),
        }, [], 0);
        Outcome<int> outcome = new(TerminationType.NoEvents, 50, new Dictionary<int, CombatantOutcome<int>>
        {
            //Itself: down from 50 of 100. 50, and the self penalty of 100.
            [1] = new(1, false, 0, 100, CombatantState.KnockedOut, true, 5, false, 0, []),
            //One of its side healed by 20 of 200: -10.
            [2] = new(2, false, 170, 200, CombatantState.Up, false, 0, false, 0, []),
            //Another of its side down from 40 of 100. 40, and the down penalty of 60.
            [3] = new(3, false, 0, 100, CombatantState.KnockedOut, true, 7, false, 0, []),
            //An opponent knocked out from 30 of 100. 30, and the reward of 70.
            [4] = new(4, true, 0, 100, CombatantState.KnockedOut, true, 9, false, 0, []),
            //An opponent that lost 40 of 200: 20.
            [5] = new(5, true, 40, 200, CombatantState.Up, false, 0, false, 0, []),
        }, [], 0);

        double score = commander.Score(outcome, ifNothing, self, choice);

        //Good: 100 + 20. Bad: 150 - 10 + 100 = 240, doubled. Bias 5.
        Assert.Equal(120 - 480 + 5, score, 9);
    }
    [Fact(DisplayName = "With a temperature of 0 the scoring commander takes the best: here, finishing the weaker of two players")]
    public void ColdCommanderTakesTheBest()
    {
        Combat<int> combat = new(new SeededCombatRng(3));
        StatModificationMeter<int> enemyDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> enemyHealth = new(combat.Timeline, 100, 0, 100, enemyDefense, combat.GroupCounter);
        Combatant<int> enemy = new(enemyHealth, combat.SpeedAggregator, 20, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 1 };
        StatModificationMeter<int> strongDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> strongHealth = new(combat.Timeline, 100, 0, 100, strongDefense, combat.GroupCounter);
        Combatant<int> strong = new(strongHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 2, IsPlayerControlled = true };
        StatModificationMeter<int> weakDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> weakHealth = new(combat.Timeline, 20, 0, 100, weakDefense, combat.GroupCounter);
        Combatant<int> weak = new(weakHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 3, IsPlayerControlled = true };
        ScoringCommander<int> commander = new(new AiSettings(Temperature: 0));
        combat.RegisterNewCombatant(enemy, commander);
        combat.RegisterNewCombatant(strong, null);
        combat.RegisterNewCombatant(weak, null);
        AttackParameters hit = new("Hit", new Rational<long>(1), Rational<long>.Zero, new Rational<long>(5), Rational<long>.One, [new Beat(Rational<long>.Zero, [new InstantDamage(new Rational<long>(300))])]);
        AttackParameters nothing = new("Wait", Rational<long>.Zero, Rational<long>.Zero, new Rational<long>(5), Rational<long>.One, []);
        commander.SetChoices(1, [new Choice("Wait", ChoiceKind.Wait, TargetKind.Self, nothing), new Choice("Hit", ChoiceKind.Attack, TargetKind.OneOpponent, hit)]);
        List<Combat.Action<int>> taken = [];
        combat.ActionCommitted += committed => taken.Add(committed.Action);

        while (combat.Step() != CombatStepResult.AwaitingTurn) { }
        combat.AskCommanderForTurn();

        //30 from the strong one is worth 30. 20 from the weak one knocks it out: 20 and the reward of 70.
        BeatAction<int> attack = Assert.Single(taken.OfType<BeatAction<int>>());
        Assert.Equal([3], attack.Face.TargetSlots);
    }
    [Fact(DisplayName = "With a hard line set and something above it, the scoring commander never picks below it, however hot it runs")]
    public void HardLineDropsWhatIsBelowIt()
    {
        for (ulong seed = 1; seed <= 15; seed++)
        {
            Combat<int> combat = new(new SeededCombatRng(seed));
            StatModificationMeter<int> enemyDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
            HealthMeter<int> enemyHealth = new(combat.Timeline, 100, 0, 100, enemyDefense, combat.GroupCounter);
            Combatant<int> enemy = new(enemyHealth, combat.SpeedAggregator, 20, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 1 };
            StatModificationMeter<int> strongDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
            HealthMeter<int> strongHealth = new(combat.Timeline, 100, 0, 100, strongDefense, combat.GroupCounter);
            Combatant<int> strong = new(strongHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 2, IsPlayerControlled = true };
            StatModificationMeter<int> weakDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
            HealthMeter<int> weakHealth = new(combat.Timeline, 20, 0, 100, weakDefense, combat.GroupCounter);
            Combatant<int> weak = new(weakHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 3, IsPlayerControlled = true };
            //Hot enough that without the line all three candidates are close to equally likely
            ScoringCommander<int> commander = new(new AiSettings(Temperature: 10000, HardLine: 50));
            combat.RegisterNewCombatant(enemy, commander);
            combat.RegisterNewCombatant(strong, null);
            combat.RegisterNewCombatant(weak, null);
            AttackParameters hit = new("Hit", new Rational<long>(1), Rational<long>.Zero, new Rational<long>(5), Rational<long>.One, [new Beat(Rational<long>.Zero, [new InstantDamage(new Rational<long>(300))])]);
            AttackParameters nothing = new("Wait", Rational<long>.Zero, Rational<long>.Zero, new Rational<long>(5), Rational<long>.One, []);
            commander.SetChoices(1, [new Choice("Wait", ChoiceKind.Wait, TargetKind.Self, nothing), new Choice("Hit", ChoiceKind.Attack, TargetKind.OneOpponent, hit)]);
            List<Combat.Action<int>> taken = [];
            combat.ActionCommitted += committed => taken.Add(committed.Action);

            while (combat.Step() != CombatStepResult.AwaitingTurn) { }
            combat.AskCommanderForTurn();

            //Only the knock out, worth 90, is at or above 50
            BeatAction<int> attack = Assert.Single(taken.OfType<BeatAction<int>>());
            Assert.Equal([3], attack.Face.TargetSlots);
        }
    }
    [Fact(DisplayName = "Two AI sides fight to an ending with nobody choosing for them, the same way each time from the same seed")]
    public void TwoAiSidesFightItOut()
    {
        List<(TerminationType ending, int clock)> runs = [];
        for (int run = 0; run < 2; run++)
        {
            Combat<int> combat = new(new SeededCombatRng(11));
            //A real combat doesn't count time, so the test does
            int clock = 0;
            combat.TimeAdvanced += amount => clock += amount;
            AttackParameters strike = new("Strike", new Rational<long>(4), new Rational<long>(10), new Rational<long>(6), new Rational<long>(19, 20),
                [new Beat(Rational<long>.Zero, [new DamageOverTime(new Rational<long>(30), new Rational<long>(10), 5)])]);
            AttackParameters jab = new("Jab", new Rational<long>(1), new Rational<long>(4), new Rational<long>(3), Rational<long>.One,
                [new Beat(Rational<long>.Zero, [new DamageOverTime(new Rational<long>(10), new Rational<long>(4), 2)])]);
            List<Choice> choices = [new Choice("Strike", ChoiceKind.Attack, TargetKind.OneOpponent, strike), new Choice("Jab", ChoiceKind.Attack, TargetKind.OneOpponent, jab)];
            for (int slot = 1; slot <= 4; slot++)
            {
                StatModificationMeter<int> defense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
                HealthMeter<int> health = new(combat.Timeline, 60 + 10 * slot, 0, 60 + 10 * slot, defense, combat.GroupCounter);
                Dictionary<CombatStats, StatModificationMeter<int>> stats = new() { [CombatStats.Attack] = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3)) };
                Combatant<int> combatant = new(health, combat.SpeedAggregator, 8 + slot, new Rational<long>(-3), new Rational<long>(3), stats) { TurnHolder = combat.TurnHolder, UUID = slot, IsPlayerControlled = slot <= 2 };
                ChoiceCommander<int> commander = slot % 2 == 0 ? new RandomCommander<int>() : new ScoringCommander<int>();
                combat.RegisterNewCombatant(combatant, commander);
                commander.SetChoices(slot, choices);
            }

            TerminationType ending = combat.Run();

            Assert.Contains(ending, new[] { TerminationType.Victory, TerminationType.DefeatedKO });
            runs.Add((ending, clock));
        }
        Assert.Equal(runs[0], runs[1]);
    }
    [Fact(DisplayName = "The list commander takes the turns it was given in order, waits once they are used up, and the combat throws when the next one isn't allowed")]
    public void ListCommanderTakesItsTurnsInOrder()
    {
        int standardDelay = RationalConversion.FromRational<int>(BattleTuning.StandardDelay);
        Combat<int> combat = new(new SeededCombatRng(1));
        StatModificationMeter<int> userDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> userHealth = new(combat.Timeline, 100, 0, 100, userDefense, combat.GroupCounter);
        Combatant<int> user = new(userHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 1 };
        StatModificationMeter<int> playerDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> playerHealth = new(combat.Timeline, 1000, 0, 1000, playerDefense, combat.GroupCounter);
        Combatant<int> player = new(playerHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 2, IsPlayerControlled = true };
        AttackParameters jab = new("Jab", new Rational<long>(1), Rational<long>.Zero, new Rational<long>(3), Rational<long>.One, [new Beat(Rational<long>.Zero, [new InstantDamage(new Rational<long>(50))])]);
        IReadOnlyList<Combat.Action<int>> jabAtPlayer = new Choice("Jab", ChoiceKind.Attack, TargetKind.OneOpponent, jab).CreateActions(combat, user, [2]);
        //A turn made from a Choice, then one written out by hand
        ListCommander<int> commander = new([jabAtPlayer, [new TakeTimeAction<int>(1, 0, 0, 7)]]);
        combat.RegisterNewCombatant(user, commander);
        combat.RegisterNewCombatant(player, null);
        List<Combat.Action<int>> taken = [];
        combat.ActionCommitted += committed => taken.Add(committed.Action);

        while (combat.Step() != CombatStepResult.AwaitingTurn) { }
        combat.AskCommanderForTurn();
        Assert.Equal(jabAtPlayer, taken);
        Assert.Equal(1, commander.TurnsTaken);
        Assert.Equal(1, commander.TurnsLeft);

        taken.Clear();
        while (combat.Step() != CombatStepResult.AwaitingTurn) { }
        combat.AskCommanderForTurn();
        Assert.Equal(new TakeTimeAction<int>(1, 0, 0, 7), Assert.Single(taken));
        Assert.Equal(0, commander.TurnsLeft);

        //Nothing left in the list, so it waits for the Standard Delay, and that isn't a turn from the list
        taken.Clear();
        while (combat.Step() != CombatStepResult.AwaitingTurn) { }
        combat.AskCommanderForTurn();
        Assert.Equal(new TakeTimeAction<int>(1, 0, 0, standardDelay), Assert.Single(taken));
        Assert.Equal(2, commander.TurnsTaken);

        //A turn that isn't allowed (this one is for a combatant whose turn it isn't) is handed back all the same, and the combat throws
        commander.Add([new TakeTimeAction<int>(2, 0, 0, 5)]);
        while (combat.Step() != CombatStepResult.AwaitingTurn) { }
        Assert.Throws<InvalidActionException>(() => combat.AskCommanderForTurn());
    }
    [Fact(DisplayName = "A list commander told to wait holds on to a turn that isn't allowed yet, waiting the Standard Delay each time, and takes it once it is")]
    public void ListCommanderCanWaitForItsNextTurn()
    {
        int firstTurnDelay = RationalConversion.FromRational<int>(BattleTuning.FirstTurnDelay);
        int standardDelay = RationalConversion.FromRational<int>(BattleTuning.StandardDelay);
        Combat<int> combat = new(new SeededCombatRng(1));
        StatModificationMeter<int> userDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> userHealth = new(combat.Timeline, 100, 0, 100, userDefense, combat.GroupCounter);
        //2 MP to begin with, and 1 more when its sixth turn comes if it waits the Standard Delay on each before
        LinearDiscreteMeter<int, int> mp = CombatMeters.CreateRisingMeter(combat.Timeline, 2, 10, 1, firstTurnDelay + 5 * standardDelay);
        Combatant<int> user = new(userHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3), null, new Dictionary<MeterTypes, IMeter<int>> { [MeterTypes.MP] = mp })
            { TurnHolder = combat.TurnHolder, UUID = 1 };
        StatModificationMeter<int> playerDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> playerHealth = new(combat.Timeline, 1000, 0, 1000, playerDefense, combat.GroupCounter);
        Combatant<int> player = new(playerHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 2, IsPlayerControlled = true };
        AttackParameters costly = new("Costly", new Rational<long>(1), Rational<long>.Zero, new Rational<long>(5), Rational<long>.One, [new Beat(Rational<long>.Zero, [new InstantDamage(new Rational<long>(100))])], Costs: [new MeterCost(MeterTypes.MP, 3)]);
        ListCommander<int> commander = new([new Choice("Costly", ChoiceKind.Attack, TargetKind.OneOpponent, costly).CreateActions(combat, user, [2])], waitsWhenNotAllowed: true);
        combat.RegisterNewCombatant(user, commander);
        combat.RegisterNewCombatant(player, null);
        List<Combat.Action<int>> taken = [];
        combat.ActionCommitted += committed => taken.Add(committed.Action);

        //It can't pay on its first turn, so it waits and the turn stays in the list
        while (combat.Step() != CombatStepResult.AwaitingTurn) { }
        combat.AskCommanderForTurn();
        Assert.Equal(new TakeTimeAction<int>(1, 0, 0, standardDelay), Assert.Single(taken));
        Assert.Equal(1, commander.TurnsLeft);
        Assert.Equal(0, commander.TurnsTaken);

        //It goes on waiting, the Standard Delay at a time, until the third MP comes, and takes the turn on the first turn after that
        int waits = 1;
        while (commander.TurnsLeft > 0)
        {
            Assert.True(waits < 15, "It never took the turn it was waiting for");
            Assert.All(taken, action => Assert.Equal(new TakeTimeAction<int>(1, 0, 0, standardDelay), action));
            Assert.Equal(waits, taken.Count);
            while (combat.Step() != CombatStepResult.AwaitingTurn) { }
            combat.AskCommanderForTurn();
            waits++;
        }
        Assert.True(waits > 3);
        Assert.Equal(1, commander.TurnsTaken);
        Assert.Contains(new SpendMeterAction<int>(1, MeterTypes.MP, 3), taken);
        Assert.Equal(0, mp.CurrentValue);

        //A turn for another combatant is a list in the wrong order, which no waiting would put right, so that still throws
        commander.Add([new TakeTimeAction<int>(2, 0, 0, 5)]);
        while (combat.Step() != CombatStepResult.AwaitingTurn) { }
        Assert.Throws<InvalidActionException>(() => combat.AskCommanderForTurn());
    }
}
