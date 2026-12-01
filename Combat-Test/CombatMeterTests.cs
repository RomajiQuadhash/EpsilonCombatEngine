using Combat;
using Combatants;
using CoreMetrics;
using Meters;
using Rationalz;
using Timeline;
using Timeline.OkazoOptionalProperties;
namespace Combat_Test;

/// <summary>
/// Tests for the meters Combat gives meaning to: MP rising by itself and being paid when an attack is chosen, Silence, a meter having to be inside a range, and the effect that changes a meter.
/// </summary>
/// <remarks>Claude written, Romaji approved</remarks>
public class CombatMeterTests
{
    [Fact(DisplayName = "A rising meter gains by itself up to its maximum, and a Progression meter only moves when something changes it")]
    public void RisingAndProgression()
    {
        Timeline<int> timeline = new();
        LinearDiscreteMeter<int, int> mp = CombatMeters.CreateRisingMeter(timeline, 3, 6, 1, 5);
        LinearDiscreteMeter<int, int> progression = CombatMeters.CreateProgression(timeline, 0, 5);
        Card<int, string> atTwelve = new(12, timeline, PriorityRank.None);
        timeline.AddEvent(atTwelve);
        Card<int, string> atForty = new(40, timeline, PriorityRank.None);
        timeline.AddEvent(atForty);
        MostRecentEventHolder<int> reached = new();
        atTwelve.Occurring += reached.OnTrigger;
        atForty.Occurring += reached.OnTrigger;

        while (!ReferenceEquals(reached.MostRecentEvent, atTwelve))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        //One at 5 and one at 10
        Assert.Equal(new Rational<long>(5), CombatMeters.ValueOf(mp));
        Assert.True(CombatMeters.ChangeNow(progression, new Rational<long>(2)));
        while (!ReferenceEquals(reached.MostRecentEvent, atForty))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        Assert.Equal(6, mp.CurrentValue);
        Assert.Equal(2, progression.CurrentValue);
    }
    [Fact(DisplayName = "An attack's MP cost is paid when it is chosen, and it is refused when there isn't enough")]
    public void CostIsPaidWhenChosen()
    {
        Combat<int> combat = new(new SimulationRng(new SeededCombatRng(1)));
        StatModificationMeter<int> casterDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> casterHealth = new(combat.Timeline, 100, 0, 100, casterDefense, combat.GroupCounter);
        LinearDiscreteMeter<int, int> mp = CombatMeters.CreateRisingMeter(combat.Timeline, 5, 10, 0, 1);
        Combatant<int> caster = new(casterHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3), null, new Dictionary<MeterTypes, IMeter<int>> { [MeterTypes.MP] = mp })
            { TurnHolder = combat.TurnHolder, UUID = 1, IsPlayerControlled = true };
        StatModificationMeter<int> targetDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> targetHealth = new(combat.Timeline, 100, 0, 100, targetDefense, combat.GroupCounter);
        Combatant<int> target = new(targetHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 2 };
        combat.RegisterNewCombatant(caster, null);
        combat.RegisterNewCombatant(target, null);
        AttackParameters bolt = new("Bolt", new Rational<long>(4), Rational<long>.Zero, new Rational<long>(6), Rational<long>.One,
            [new Beat(Rational<long>.Zero, [new InstantDamage(new Rational<long>(300))])], Costs: [new MeterCost(MeterTypes.MP, 3)]);
        //The Option is three actions: spend the MP, the beat, and the time it takes
        IReadOnlyList<Combat.Action<int>> cast = new Choice("Bolt", ChoiceKind.Attack, TargetKind.OneOpponent, bolt).CreateActions(combat, caster, [2]);
        Assert.Equal(new SpendMeterAction<int>(1, MeterTypes.MP, 3), cast[0]);

        Assert.Null(combat.WhyNotAllowedTogether(cast));
        Assert.True(combat.TryCommitTogether(cast, out _));

        //Paid at once, long before the bolt lands
        Assert.Equal(2, mp.CurrentValue);
        Assert.Equal(100, targetHealth.CurrentValue);
        //Something still to come afterwards, so the fight isn't over when the bolt has landed
        combat.AddToTimeline(new Card<int, string>(100, combat.Timeline, PriorityRank.None));
        while (targetHealth.CurrentValue == 100)
        {
            combat.Step();
        }
        Assert.Equal(70, targetHealth.CurrentValue);
        //2 left and it costs 3
        Assert.Same(cast[0], combat.WhyNotAllowedTogether(cast)!.Value.Action);
        Assert.False(combat.TryCommitTogether(cast, out _));
        Assert.Equal(2, mp.CurrentValue);
    }
    [Fact(DisplayName = "A Silenced combatant can't take an attack that costs MP, and can still take one that doesn't")]
    public void SilenceStopsMP()
    {
        Combat<int> combat = new(new SimulationRng(new SeededCombatRng(1)));
        StatModificationMeter<int> casterDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> casterHealth = new(combat.Timeline, 100, 0, 100, casterDefense, combat.GroupCounter);
        LinearDiscreteMeter<int, int> mp = CombatMeters.CreateRisingMeter(combat.Timeline, 5, 10, 0, 1);
        Combatant<int> caster = new(casterHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3), null, new Dictionary<MeterTypes, IMeter<int>> { [MeterTypes.MP] = mp })
            { TurnHolder = combat.TurnHolder, UUID = 1, IsPlayerControlled = true };
        StatModificationMeter<int> targetDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> targetHealth = new(combat.Timeline, 100, 0, 100, targetDefense, combat.GroupCounter);
        Combatant<int> target = new(targetHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 2 };
        combat.RegisterNewCombatant(caster, null);
        combat.RegisterNewCombatant(target, null);
        AttackParameters bolt = new("Bolt", new Rational<long>(4), Rational<long>.Zero, new Rational<long>(6), Rational<long>.One,
            [new Beat(Rational<long>.Zero, [new InstantDamage(new Rational<long>(300))])], Costs: [new MeterCost(MeterTypes.MP, 3)]);
        AttackParameters punch = new("Punch", new Rational<long>(4), Rational<long>.Zero, new Rational<long>(6), Rational<long>.One,
            [new Beat(Rational<long>.Zero, [new InstantDamage(new Rational<long>(100))])]);
        StatusCard<int> silence = new(caster, StatusEffects.Silence, null, 0, 50, PriorityRank.StatusEffectStart, PriorityRank.StatusEffectEnd, combat.Timeline);
        combat.AddToTimeline(silence);
        MostRecentEventHolder<int> applied = new();
        silence.Occurring += applied.OnTrigger;
        while (applied.MostRecentEvent is null)
        {
            combat.Step();
        }
        //Actions are tried on a clone, and a clone can only be made of what the combat knows about, so the test stops listening first
        silence.Occurring -= applied.OnTrigger;

        Assert.NotNull(combat.WhyNotAllowedTogether(new Choice(bolt.Name, ChoiceKind.Attack, TargetKind.OneOpponent, bolt).CreateActions(combat, combat.ConvertToCombatant[1], [2])));
        Assert.False(combat.TryCommitTogether(new Choice(bolt.Name, ChoiceKind.Attack, TargetKind.OneOpponent, bolt).CreateActions(combat, combat.ConvertToCombatant[1], [2]), out _));
        Assert.Equal(5, mp.CurrentValue);
        Assert.Null(combat.WhyNotAllowedTogether(new Choice(punch.Name, ChoiceKind.Attack, TargetKind.OneOpponent, punch).CreateActions(combat, combat.ConvertToCombatant[1], [2])));
        Assert.True(combat.TryCommitTogether(new Choice(punch.Name, ChoiceKind.Attack, TargetKind.OneOpponent, punch).CreateActions(combat, combat.ConvertToCombatant[1], [2]), out _));
    }
    [Fact(DisplayName = "An attack that needs a meter inside a range is refused outside it, and the effect that changes a meter can bring it inside")]
    public void RangeOpensAndClosesAnAttack()
    {
        Combat<int> combat = new(new SimulationRng(new SeededCombatRng(1)));
        StatModificationMeter<int> userDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> userHealth = new(combat.Timeline, 100, 0, 100, userDefense, combat.GroupCounter);
        LinearDiscreteMeter<int, int> progression = CombatMeters.CreateProgression(combat.Timeline, 0, 5);
        Combatant<int> user = new(userHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3), null, new Dictionary<MeterTypes, IMeter<int>> { [MeterTypes.Progression] = progression })
            { TurnHolder = combat.TurnHolder, UUID = 1, IsPlayerControlled = true };
        StatModificationMeter<int> targetDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> targetHealth = new(combat.Timeline, 100, 0, 100, targetDefense, combat.GroupCounter);
        Combatant<int> target = new(targetHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 2 };
        combat.RegisterNewCombatant(user, null);
        combat.RegisterNewCombatant(target, null);
        //Needs Progression from 2 to 3
        AttackParameters finisher = new("Finisher", new Rational<long>(1), Rational<long>.Zero, new Rational<long>(6), Rational<long>.One,
            [new Beat(Rational<long>.Zero, [new InstantDamage(new Rational<long>(300))])], Requirements: [new MeterRange(MeterTypes.Progression, new Rational<long>(2), new Rational<long>(3))]);
        //Adds 2 to its own Progression, and tries to add to the target's MP, which the target doesn't have
        AttackParameters rally = new("Rally", new Rational<long>(1), Rational<long>.Zero, new Rational<long>(4), Rational<long>.One,
            [new Beat(Rational<long>.Zero, [new ChangeMeter(MeterTypes.Progression, new Rational<long>(2))], RollsToHit: false, OnUser: true),
             new Beat(Rational<long>.Zero, [new ChangeMeter(MeterTypes.MP, new Rational<long>(2))], RollsToHit: false)]);

        Assert.NotNull(combat.WhyNotAllowedTogether(new Choice(finisher.Name, ChoiceKind.Attack, TargetKind.OneOpponent, finisher).CreateActions(combat, combat.ConvertToCombatant[1], [2])));
        Assert.True(combat.TryCommitTogether(new Choice(rally.Name, ChoiceKind.Attack, TargetKind.OneOpponent, rally).CreateActions(combat, combat.ConvertToCombatant[1], [2]), out _));
        Card<int, string> atThree = new(3, combat.Timeline, PriorityRank.None);
        combat.AddToTimeline(atThree);
        MostRecentEventHolder<int> reached = new();
        atThree.Occurring += reached.OnTrigger;
        while (reached.MostRecentEvent is null)
        {
            combat.Step();
        }

        Assert.Equal(2, progression.CurrentValue);
        //Its next turn from Rally is still scheduled, so check the range by itself and not the whole action
        Assert.Null(CombatMeters.ReasonCannotAfford(user, finisher.Costs, finisher.Requirements));
        CombatMeters.ChangeNow(progression, new Rational<long>(2));
        Assert.NotNull(CombatMeters.ReasonCannotAfford(user, finisher.Costs, finisher.Requirements));
    }
    [Fact(DisplayName = "A meter requirement can ask for at least a value, at most a value, or both, and a value on the limit is allowed")]
    public void RequirementWorksEitherWay()
    {
        Combat<int> combat = new(new SeededCombatRng(1));
        StatModificationMeter<int> defense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> health = new(combat.Timeline, 100, 0, 100, defense, combat.GroupCounter);
        LinearDiscreteMeter<int, int> progression = CombatMeters.CreateProgression(combat.Timeline, 2, 5);
        Combatant<int> user = new(health, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3), null, new Dictionary<MeterTypes, IMeter<int>> { [MeterTypes.Progression] = progression })
            { TurnHolder = combat.TurnHolder, UUID = 1 };
        combat.RegisterNewCombatant(user, null);

        //Progression is 2. At least:
        Assert.Null(new RequireMeterAction<int>(1, MeterTypes.Progression, new Rational<long>(2), null).WhyNotAllowed(combat));
        Assert.NotNull(new RequireMeterAction<int>(1, MeterTypes.Progression, new Rational<long>(3), null).WhyNotAllowed(combat));
        //At most:
        Assert.Null(new RequireMeterAction<int>(1, MeterTypes.Progression, null, new Rational<long>(2)).WhyNotAllowed(combat));
        Assert.NotNull(new RequireMeterAction<int>(1, MeterTypes.Progression, null, new Rational<long>(1)).WhyNotAllowed(combat));
        //Both, and a limit that isn't a whole number
        Assert.Null(new RequireMeterAction<int>(1, MeterTypes.Progression, new Rational<long>(1), new Rational<long>(5, 2)).WhyNotAllowed(combat));
        Assert.NotNull(new RequireMeterAction<int>(1, MeterTypes.Progression, new Rational<long>(5, 2), new Rational<long>(4)).WhyNotAllowed(combat));
        //A meter it doesn't have is never inside a range
        Assert.NotNull(new RequireMeterAction<int>(1, MeterTypes.Vibe, null, new Rational<long>(1)).WhyNotAllowed(combat));
        //Taking it changes nothing
        Assert.True(new RequireMeterAction<int>(1, MeterTypes.Progression, new Rational<long>(2), null).CommitAction(combat));
        Assert.Equal(2, progression.CurrentValue);
    }
    [Fact(DisplayName = "If one of a turn's actions isn't allowed, none of them is applied, and the turn is still waiting for something else")]
    public void ATurnIsAllOrNothing()
    {
        Combat<int> combat = new(new SimulationRng(new SeededCombatRng(1)));
        StatModificationMeter<int> casterDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> casterHealth = new(combat.Timeline, 100, 0, 100, casterDefense, combat.GroupCounter);
        LinearDiscreteMeter<int, int> mp = CombatMeters.CreateRisingMeter(combat.Timeline, 5, 10, 0, 1);
        Combatant<int> caster = new(casterHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3), null, new Dictionary<MeterTypes, IMeter<int>> { [MeterTypes.MP] = mp })
            { TurnHolder = combat.TurnHolder, UUID = 1, IsPlayerControlled = true };
        StatModificationMeter<int> targetDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> targetHealth = new(combat.Timeline, 100, 0, 100, targetDefense, combat.GroupCounter);
        Combatant<int> target = new(targetHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 2 };
        combat.RegisterNewCombatant(caster, new RandomCommander<int>());
        combat.RegisterNewCombatant(target, null);
        AttackParameters bolt = new("Bolt", new Rational<long>(4), Rational<long>.Zero, new Rational<long>(6), Rational<long>.One,
            [new Beat(Rational<long>.Zero, [new InstantDamage(new Rational<long>(300))])], Costs: [new MeterCost(MeterTypes.MP, 3)]);
        Choice boltChoice = new("Bolt", ChoiceKind.Attack, TargetKind.OneOpponent, bolt);
        IReadOnlyList<Combat.Action<int>> first = boltChoice.CreateActions(combat, caster, [2]);
        IReadOnlyList<Combat.Action<int>> second = boltChoice.CreateActions(combat, caster, [2]);
        List<CommittedAction<int>> reported = [];
        combat.ActionCommitted += reported.Add;
        while (combat.Step() != CombatStepResult.AwaitingTurn) { }

        //Each Bolt is allowed by itself. The second one's cost is only refused once the first has been paid, which is why they are tried in order.
        Assert.Null(combat.WhyNotAllowedTogether(second));
        bool taken = combat.TrySubmitTurn([.. first, .. second], out TurnRefusal<int>? refusal);

        Assert.False(taken);
        Assert.Same(second[0], refusal!.Value.Action);
        Assert.Equal(5, mp.CurrentValue);
        Assert.Null(caster.TurnCard);
        Assert.Empty(caster.Bundles);
        Assert.Same(caster, combat.AwaitingTurn);
        CommittedAction<int> onlyReport = Assert.Single(reported);
        Assert.False(onlyReport.Happened);
        Assert.Same(second[0], onlyReport.Action);
        //SubmitTurn says the same by throwing, and still changes nothing
        Assert.Throws<InvalidActionException>(() => combat.SubmitTurn([.. first, .. second]));
        Assert.Equal(5, mp.CurrentValue);
        Assert.Same(caster, combat.AwaitingTurn);

        Assert.True(combat.TrySubmitTurn(first, out refusal));
        Assert.Null(refusal);
        Assert.Equal(2, mp.CurrentValue);
        Assert.NotNull(caster.TurnCard);
        Assert.Null(combat.AwaitingTurn);
    }
}
