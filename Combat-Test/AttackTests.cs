using Combat;
using Combatants;
using CoreMetrics;
using Meters;
using Rationalz;
using Timeline;
using Timeline.OkazoOptionalProperties;
namespace Combat_Test;

/// <summary>
/// Tests for attacks: what an attack deals, its attacker being read when the damage starts, what the attacker's state does to a beat that hasn't come yet,
/// hit rates and hit quality, who a beat lands on when its slot is empty, and the attack showing as one bundle.
/// </summary>
/// <remarks>Claude written, Romaji approved.</remarks>
public class AttackTests
{
    [Fact(DisplayName = "With Attack equal to Defense and no Guard an attack takes its power in health, starting after its windup, and schedules its user's next turn")]
    public void AnAttackDealsItsPower()
    {
        Combat<int> combat = new(new SimulationRng(new SeededCombatRng(1)));
        StatModificationMeter<int> attackerDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> attackerHealth = new(combat.Timeline, 100, 0, 100, attackerDefense, combat.GroupCounter);
        Dictionary<CombatStats, StatModificationMeter<int>> attackerStats = new() { [CombatStats.Attack] = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3)) };
        Combatant<int> attacker = new(attackerHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3), attackerStats) { TurnHolder = combat.TurnHolder, UUID = 1, IsPlayerControlled = true };
        StatModificationMeter<int> targetDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> targetHealth = new(combat.Timeline, 100, 0, 100, targetDefense, combat.GroupCounter);
        Combatant<int> target = new(targetHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 2 };
        combat.RegisterNewCombatant(attacker, null);
        combat.RegisterNewCombatant(target, null);
        //Windup 4, then 30 over 10 in 5 ticks, then 6 until the next turn
        AttackParameters strike = new("Strike", new Rational<long>(4), new Rational<long>(10), new Rational<long>(6), Rational<long>.One,
            [new Beat(Rational<long>.Zero, [new DamageOverTime(new Rational<long>(30), new Rational<long>(10), 5)])]);
        Card<int, string> atThree = new(3, combat.Timeline, PriorityRank.None);
        combat.AddToTimeline(atThree);
        Card<int, string> atNine = new(9, combat.Timeline, PriorityRank.None);
        combat.AddToTimeline(atNine);
        //Taken before anything of the test listens to a card: the actions are tried on a clone first, and a clone can only be made of what the combat knows about
        Assert.True(combat.TryCommitTogether(new Choice(strike.Name, ChoiceKind.Attack, TargetKind.OneOpponent, strike).CreateActions(combat, combat.ConvertToCombatant[1], [2]), out _));
        MostRecentEventHolder<int> reached = new();
        atThree.Occurring += reached.OnTrigger;
        atNine.Occurring += reached.OnTrigger;

        //Nothing of the damage exists yet. The turn does.
        Assert.Empty(attacker.Dealing);
        Assert.Equal(20, attacker.TurnCard!.TimeToEvent);
        while (!ReferenceEquals(reached.MostRecentEvent, atThree))
        {
            combat.Step();
        }
        Assert.Equal(100, targetHealth.CurrentValue);
        while (!ReferenceEquals(reached.MostRecentEvent, atNine))
        {
            combat.Step();
        }
        //Started at 4, with ticks of 6 at 6 and at 8
        Assert.Equal(88, targetHealth.CurrentValue);
        Assert.Single(attacker.Dealing);
        combat.Run();
        Assert.Equal(70, targetHealth.CurrentValue);
    }
    [Fact(DisplayName = "An attack deals what its attacker's Attack is when the damage starts, not what it was when the attack was chosen")]
    public void AttackIsReadWhenTheDamageStarts()
    {
        Combat<int> combat = new(new SimulationRng(new SeededCombatRng(1)));
        StatModificationMeter<int> attackerDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> attackerHealth = new(combat.Timeline, 100, 0, 100, attackerDefense, combat.GroupCounter);
        Dictionary<CombatStats, StatModificationMeter<int>> attackerStats = new() { [CombatStats.Attack] = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3)) };
        Combatant<int> attacker = new(attackerHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3), attackerStats) { TurnHolder = combat.TurnHolder, UUID = 1, IsPlayerControlled = true };
        StatModificationMeter<int> targetDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> targetHealth = new(combat.Timeline, 100, 0, 100, targetDefense, combat.GroupCounter);
        Combatant<int> target = new(targetHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 2 };
        combat.RegisterNewCombatant(attacker, null);
        combat.RegisterNewCombatant(target, null);
        AttackParameters strike = new("Strike", new Rational<long>(4), new Rational<long>(10), new Rational<long>(6), Rational<long>.One,
            [new Beat(Rational<long>.Zero, [new DamageOverTime(new Rational<long>(30), new Rational<long>(10), 5)])]);
        combat.TryCommitTogether(new Choice(strike.Name, ChoiceKind.Attack, TargetKind.OneOpponent, strike).CreateActions(combat, combat.ConvertToCombatant[1], [2]), out _);
        //Its Attack is doubled at 2, during the windup, and goes back at 3 after the damage has started
        combat.AddToTimeline(StatChange.Create(attacker, CombatStats.Attack, new Rational<long>(1), 2, 3, PriorityRank.MeterChangePhaseStart, PriorityRank.MeterChangePhaseEnd));

        combat.Run();

        Assert.Equal(40, targetHealth.CurrentValue);
    }
    [Fact(DisplayName = "A beat whose attacker is knocked out before it comes does nothing, and the attack's bundle never shows")]
    public void BeatIsAbandonedIfItsAttackerGoesDown()
    {
        Combat<int> combat = new(new SimulationRng(new SeededCombatRng(1)));
        StatModificationMeter<int> attackerDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> attackerHealth = new(combat.Timeline, 100, 0, 100, attackerDefense, combat.GroupCounter);
        Combatant<int> attacker = new(attackerHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 1, IsPlayerControlled = true };
        StatModificationMeter<int> allyDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> allyHealth = new(combat.Timeline, 100, 0, 100, allyDefense, combat.GroupCounter);
        Combatant<int> ally = new(allyHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 3, IsPlayerControlled = true };
        StatModificationMeter<int> targetDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> targetHealth = new(combat.Timeline, 100, 0, 100, targetDefense, combat.GroupCounter);
        Combatant<int> target = new(targetHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 2 };
        combat.RegisterNewCombatant(attacker, null);
        combat.RegisterNewCombatant(ally, null);
        combat.RegisterNewCombatant(target, null);
        AttackParameters strike = new("Strike", new Rational<long>(4), new Rational<long>(10), new Rational<long>(6), Rational<long>.One,
            [new Beat(Rational<long>.Zero, [new InstantDamage(new Rational<long>(30)), new ApplyStatus(StatusEffects.Silence, new Rational<long>(20))])]);
        combat.TryCommitTogether(new Choice(strike.Name, ChoiceKind.Attack, TargetKind.OneOpponent, strike).CreateActions(combat, combat.ConvertToCombatant[1], [2]), out _);
        //Knocked out at 2, in the windup
        combat.AddToTimeline(new InstantDamageEvent<int>(attackerHealth, new Rational<long>(5000), 2, PriorityRank.InstantDamage, combat.Timeline));
        int bundlesShown = 0;
        int resolutions = 0;
        combat.EventOccurred += occurred => bundlesShown += occurred.Event is EventBundle<int, ActionFace> ? 1 : 0;
        combat.AttackResolved += _ => resolutions++;

        combat.Run();

        Assert.Equal(100, targetHealth.CurrentValue);
        Assert.False(target.HasStatus(StatusEffects.Silence));
        Assert.Equal(0, resolutions);
        Assert.Equal(0, bundlesShown);
    }
    [Fact(DisplayName = "A beat waits while its attacker is Paused and carries on afterwards with the time it had left")]
    public void BeatWaitsOutAPause()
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
        AttackParameters bolt = new("Bolt", new Rational<long>(4), Rational<long>.Zero, new Rational<long>(6), Rational<long>.One,
            [new Beat(Rational<long>.Zero, [new InstantDamage(new Rational<long>(300))])]);
        combat.TryCommitTogether(new Choice(bolt.Name, ChoiceKind.Attack, TargetKind.OneOpponent, bolt).CreateActions(combat, combat.ConvertToCombatant[1], [2]), out _);
        //Paused from 1 to 11, with 3 of the windup left
        combat.AddToTimeline(new StatusCard<int>(attacker, StatusEffects.Paused, null, 1, 10, PriorityRank.StatusEffectStart, PriorityRank.StatusEffectEnd, combat.Timeline));
        int? landedAt = null;
        combat.AttackResolved += _ => landedAt = clock;

        combat.Run();

        Assert.Equal(14, landedAt);
        Assert.Equal(70, targetHealth.CurrentValue);
    }
    [Fact(DisplayName = "A Nullified attacker's beat still happens, but its instant damage deals nothing")]
    public void NullifiedInstantDamageDealsNothing()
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
        AttackParameters bolt = new("Bolt", new Rational<long>(4), Rational<long>.Zero, new Rational<long>(6), Rational<long>.One,
            [new Beat(Rational<long>.Zero, [new InstantDamage(new Rational<long>(30)), new ApplyStatus(StatusEffects.Silence, new Rational<long>(50))])]);
        combat.TryCommitTogether(new Choice(bolt.Name, ChoiceKind.Attack, TargetKind.OneOpponent, bolt).CreateActions(combat, combat.ConvertToCombatant[1], [2]), out _);
        combat.AddToTimeline(new StatusCard<int>(attacker, StatusEffects.Nullified, null, 1, 10, PriorityRank.StatusEffectStart, PriorityRank.StatusEffectEnd, combat.Timeline));
        Card<int, string> atFive = new(5, combat.Timeline, PriorityRank.None);
        combat.AddToTimeline(atFive);
        MostRecentEventHolder<int> reached = new();
        atFive.Occurring += reached.OnTrigger;

        while (reached.MostRecentEvent is null)
        {
            combat.Step();
        }

        Assert.Equal(100, targetHealth.CurrentValue);
        //The rest of the beat happened
        Assert.True(target.HasStatus(StatusEffects.Silence));
    }
    [Fact(DisplayName = "The accuracy bonus is 1 for even stats, grows with the ratio without passing it or the maximum, and swapping the two stats gives one over it")]
    public void AccuracyBonusShape()
    {
        //Nothing here says what the bonus comes to for a given ratio, only what has to stay true whatever AccuracyBonusMax and AccuracyBonusSharpness are set to.
        //Once those two are settled, the place for "a ratio of 2 comes to this much" is here.
        double max = RationalConversion.FromRational<double>(BattleTuning.AccuracyBonusMax);
        Assert.Equal(1, AttackWorking.AccuracyBonus(0), 12);
        double before = 1;
        foreach (double ratio in new[] { 1.01, 1.1, 1.5, 2, 5, 100, 1e6 })
        {
            double bonus = AttackWorking.AccuracyBonus(Math.Log(ratio));
            //More than at the ratio before, no more than the ratio itself, and under the maximum
            Assert.True(bonus > before, $"The bonus at a ratio of {ratio} is {bonus}, which isn't more than the {before} before it");
            Assert.True(bonus <= ratio * (1 + 1e-12), $"The bonus at a ratio of {ratio} is {bonus}, which is more than the ratio");
            Assert.True(bonus < max, $"The bonus at a ratio of {ratio} is {bonus}, which isn't under the maximum of {max}");
            //Evasion that far ahead of Precision instead gives one over it
            Assert.Equal(1 / bonus, AttackWorking.AccuracyBonus(-Math.Log(ratio)), 12);
            before = bonus;
        }
    }
    [Fact(DisplayName = "The hit rate uses Precision over Evasion when both are there, the one multiplier when only one is, and stays between the lowest and highest hit rate there can be")]
    public void HitRateFromPrecisionAndEvasion()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        StatModificationMeter<int> preciseDefense = new(timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> preciseHealth = new(timeline, 100, 0, 100, preciseDefense, new ModifierGroupCounter());
        StatModificationMeter<int> precision = new(timeline, 20, new Rational<long>(-3), new Rational<long>(3));
        Combatant<int> precise = new(preciseHealth, speeds, 10, new Rational<long>(-3), new Rational<long>(3), new Dictionary<CombatStats, StatModificationMeter<int>> { [CombatStats.Precision] = precision });
        StatModificationMeter<int> evasiveDefense = new(timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> evasiveHealth = new(timeline, 100, 0, 100, evasiveDefense, new ModifierGroupCounter());
        StatModificationMeter<int> evasion = new(timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        Combatant<int> evasive = new(evasiveHealth, speeds, 10, new Rational<long>(-3), new Rational<long>(3), new Dictionary<CombatStats, StatModificationMeter<int>> { [CombatStats.Evasion] = evasion });
        StatModificationMeter<int> plainDefense = new(timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> plainHealth = new(timeline, 100, 0, 100, plainDefense, new ModifierGroupCounter());
        Combatant<int> plain = new(plainHealth, speeds, 10, new Rational<long>(-3), new Rational<long>(3));

        //20 against 10
        Assert.Equal(Math.Log(2), AttackWorking.LogOfPrecisionOverEvasion(precise, evasive), 12);
        //With one stat missing, only what the other's buffs come to counts, and there are none yet
        Assert.Equal(0, AttackWorking.LogOfPrecisionOverEvasion(precise, plain), 12);
        Assert.Equal(0, AttackWorking.LogOfPrecisionOverEvasion(plain, evasive), 12);
        Assert.Equal(0, AttackWorking.LogOfPrecisionOverEvasion(plain, plain), 12);
        precision.AddInstantChange(new Rational<long>(1));
        evasion.AddInstantChange(new Rational<long>(1));
        Assert.Equal(Math.Log(2), AttackWorking.LogOfPrecisionOverEvasion(precise, plain), 12);
        Assert.Equal(-Math.Log(2), AttackWorking.LogOfPrecisionOverEvasion(plain, evasive), 12);

        Assert.Equal(0.9, AttackWorking.HitRate(plain, plain, new Rational<long>(9, 10)), 12);
        //An accuracy far under the lowest hit rate and one far over the highest come to those two, whatever they are set to
        Assert.Equal(RationalConversion.FromRational<double>(BattleTuning.MinHitRate), AttackWorking.HitRate(plain, plain, BattleTuning.MinHitRate / new Rational<long>(10)), 12);
        Assert.Equal(RationalConversion.FromRational<double>(BattleTuning.MaxHitRate), AttackWorking.HitRate(plain, plain, BattleTuning.MaxHitRate * new Rational<long>(10)), 12);
    }
    [Fact(DisplayName = "A miss does nothing at all to its target: no damage and none of the beat's other effects")]
    public void AMissDoesNothing()
    {
        //An accuracy far under the lowest hit rate there can be, so that is the hit rate. This seed's first roll misses, as almost any would.
        Combat<int> combat = new(new SeededCombatRng(5));
        StatModificationMeter<int> attackerDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> attackerHealth = new(combat.Timeline, 100, 0, 100, attackerDefense, combat.GroupCounter);
        Combatant<int> attacker = new(attackerHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 1, IsPlayerControlled = true };
        StatModificationMeter<int> targetDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> targetHealth = new(combat.Timeline, 100, 0, 100, targetDefense, combat.GroupCounter);
        Combatant<int> target = new(targetHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 2 };
        combat.RegisterNewCombatant(attacker, null);
        combat.RegisterNewCombatant(target, null);
        AttackParameters wild = new("Wild swing", new Rational<long>(4), new Rational<long>(10), new Rational<long>(6), BattleTuning.MinHitRate / new Rational<long>(10),
            [new Beat(Rational<long>.Zero, [new DamageOverTime(new Rational<long>(30), new Rational<long>(10), 5), new ChangeStat(CombatStats.Defense, new Rational<long>(-1), new Rational<long>(50)), new ApplyStatus(StatusEffects.Silence, new Rational<long>(50))])]);
        combat.TryCommitTogether(new Choice(wild.Name, ChoiceKind.Attack, TargetKind.OneOpponent, wild).CreateActions(combat, combat.ConvertToCombatant[1], [2]), out _);
        List<AttackResolution<int>> resolutions = [];
        combat.AttackResolved += resolutions.Add;
        Card<int, string> atTen = new(10, combat.Timeline, PriorityRank.None);
        combat.AddToTimeline(atTen);
        MostRecentEventHolder<int> reached = new();
        atTen.Occurring += reached.OnTrigger;

        while (reached.MostRecentEvent is null)
        {
            combat.Step();
        }

        AttackResolution<int> resolution = Assert.Single(resolutions);
        Assert.False(resolution.Hit);
        Assert.Equal(RationalConversion.FromRational<double>(BattleTuning.MinHitRate), resolution.HitRate, 12);
        Assert.Same(target, resolution.Target);
        Assert.Equal(100, targetHealth.CurrentValue);
        Assert.Equal(Rational<long>.One, targetDefense.GetMultiplier());
        Assert.False(target.HasStatus(StatusEffects.Silence));
        Assert.Empty(attacker.Dealing);
    }
    [Fact(DisplayName = "At the highest hit rate every hit is a Direct Hit, which adds instant damage of the Direct Bonus times the power, give or take its variance")]
    public void DirectHitAddsInstantDamage()
    {
        double bonus = 300 * RationalConversion.FromRational<double>(BattleTuning.DirectBonus);
        double variance = RationalConversion.FromRational<double>(BattleTuning.DirectBonusVariance);
        for (ulong seed = 1; seed <= 10; seed++)
        {
            Combat<int> combat = new(new SeededCombatRng(seed));
            StatModificationMeter<int> attackerDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
            HealthMeter<int> attackerHealth = new(combat.Timeline, 100, 0, 100, attackerDefense, combat.GroupCounter);
            Combatant<int> attacker = new(attackerHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 1, IsPlayerControlled = true };
            StatModificationMeter<int> targetDefense = new(combat.Timeline, 1, new Rational<long>(-3), new Rational<long>(3));
            HealthMeter<int> targetHealth = new(combat.Timeline, 1000, 0, 1000, targetDefense, combat.GroupCounter);
            Combatant<int> target = new(targetHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 2 };
            combat.RegisterNewCombatant(attacker, null);
            combat.RegisterNewCombatant(target, null);
            //Power 300 with no Attack stat and a Defense of 1, so the numbers are the health lost
            AttackParameters sure = new("Sure thing", new Rational<long>(4), new Rational<long>(10), new Rational<long>(6), BattleTuning.MaxHitRate * new Rational<long>(10),
                [new Beat(Rational<long>.Zero, [new DamageOverTime(new Rational<long>(300), new Rational<long>(10), 5)])]);
            combat.TryCommitTogether(new Choice(sure.Name, ChoiceKind.Attack, TargetKind.OneOpponent, sure).CreateActions(combat, combat.ConvertToCombatant[1], [2]), out _);
            List<AttackResolution<int>> resolutions = [];
            combat.AttackResolved += resolutions.Add;
            int healthRightAfterTheBeat = -1;
            combat.EventOccurred += occurred =>
            {
                if (occurred.Event is InstantDamageEvent<int>)
                {
                    healthRightAfterTheBeat = targetHealth.CurrentValue;
                }
            };

            combat.Run();

            AttackResolution<int> resolution = Assert.Single(resolutions);
            Assert.True(resolution.Hit);
            Assert.Equal(HitQuality.Direct, resolution.Quality);
            Assert.Equal(RationalConversion.FromRational<double>(BattleTuning.MaxHitRate), resolution.HitRate, 12);
            //The Direct Bonus times the power, give or take its variance, all at once at the start. Health is whole, so the two ends are rounded outwards
            Assert.InRange(1000 - healthRightAfterTheBeat, Math.Floor(bonus * (1 - variance)), Math.Ceiling(bonus * (1 + variance)));
            //And the 300 over time on top of it
            Assert.Equal(healthRightAfterTheBeat - 300, targetHealth.CurrentValue);
        }
    }
    [Fact(DisplayName = "An attack aimed at one slot that is empty when the beat comes lands on the next slot up on that side, looping round, and one aimed at several skips it")]
    public void EmptySlots()
    {
        foreach ((int[] aimedAt, int removed, int[] expectedHurt) in new[] { ([3], 3, [4]), ([4], 4, [3]), (new[] { 3, 4 }, 3, new[] { 4 }) })
        {
            Combat<int> combat = new(new SimulationRng(new SeededCombatRng(1)));
            StatModificationMeter<int> attackerDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
            HealthMeter<int> attackerHealth = new(combat.Timeline, 100, 0, 100, attackerDefense, combat.GroupCounter);
            Combatant<int> attacker = new(attackerHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 1, IsPlayerControlled = true };
            //On the attacker's own side, so never a stand-in for an enemy
            StatModificationMeter<int> allyDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
            HealthMeter<int> allyHealth = new(combat.Timeline, 100, 0, 100, allyDefense, combat.GroupCounter);
            Combatant<int> ally = new(allyHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 5, IsPlayerControlled = true };
            StatModificationMeter<int> thirdDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
            HealthMeter<int> thirdHealth = new(combat.Timeline, 100, 0, 100, thirdDefense, combat.GroupCounter);
            Combatant<int> third = new(thirdHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 3 };
            StatModificationMeter<int> fourthDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
            HealthMeter<int> fourthHealth = new(combat.Timeline, 100, 0, 100, fourthDefense, combat.GroupCounter);
            Combatant<int> fourth = new(fourthHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 4 };
            combat.RegisterNewCombatant(attacker, null);
            combat.RegisterNewCombatant(ally, null);
            combat.RegisterNewCombatant(third, null);
            combat.RegisterNewCombatant(fourth, null);
            //No Attack stat, so 300 before Defense, which a Defense of 10 makes 30
            AttackParameters bolt = new("Bolt", new Rational<long>(4), Rational<long>.Zero, new Rational<long>(6), Rational<long>.One,
                [new Beat(Rational<long>.Zero, [new InstantDamage(new Rational<long>(300))])]);
            combat.TryCommitTogether(new Choice(bolt.Name, ChoiceKind.Attack, aimedAt.Length == 1 ? TargetKind.OneOpponent : TargetKind.AllOpponents, bolt).CreateActions(combat, combat.ConvertToCombatant[1], aimedAt), out _);

            combat.RemoveCombatant(removed == 3 ? third : fourth);
            combat.Run();

            Assert.Equal(expectedHurt.Contains(3) ? 70 : 100, thirdHealth.CurrentValue);
            Assert.Equal(expectedHurt.Contains(4) ? 70 : 100, fourthHealth.CurrentValue);
            Assert.Equal(100, allyHealth.CurrentValue);
        }
    }
    [Fact(DisplayName = "An attack with two beats shows as one bundle, from its first beat to the end of the last thing it started, and both of its targets are hurt by each beat")]
    public void TwoBeatsOneBundle()
    {
        Combat<int> combat = new(new SimulationRng(new SeededCombatRng(1)));
        //A real combat doesn't count time, so the test does
        int clock = 0;
        combat.TimeAdvanced += amount => clock += amount;
        StatModificationMeter<int> attackerDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> attackerHealth = new(combat.Timeline, 100, 0, 100, attackerDefense, combat.GroupCounter);
        Combatant<int> attacker = new(attackerHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 1, IsPlayerControlled = true };
        StatModificationMeter<int> firstDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> firstHealth = new(combat.Timeline, 100, 0, 100, firstDefense, combat.GroupCounter);
        Combatant<int> first = new(firstHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 2 };
        StatModificationMeter<int> secondDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
        HealthMeter<int> secondHealth = new(combat.Timeline, 100, 0, 100, secondDefense, combat.GroupCounter);
        Combatant<int> second = new(secondHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 3 };
        combat.RegisterNewCombatant(attacker, null);
        combat.RegisterNewCombatant(first, null);
        combat.RegisterNewCombatant(second, null);
        //At 2: 10 at once. At 6: 20 over 4. No Attack stat, so the powers are ten times that, before a Defense of 10.
        AttackParameters sweep = new("Sweep", new Rational<long>(2), new Rational<long>(8), new Rational<long>(6), Rational<long>.One,
            [new Beat(Rational<long>.Zero, [new InstantDamage(new Rational<long>(100))]), new Beat(new Rational<long>(4), [new DamageOverTime(new Rational<long>(200), new Rational<long>(4), 2)])]);
        combat.TryCommitTogether(new Choice(sweep.Name, ChoiceKind.Attack, TargetKind.AllOpponents, sweep).CreateActions(combat, combat.ConvertToCombatant[1], [2, 3]), out _);
        List<(int time, bool finished, string name)> shown = [];
        combat.EventOccurred += occurred =>
        {
            if (occurred.Event is EventBundle<int, ActionFace> bundle)
            {
                shown.Add((clock, bundle.IsFinished, bundle.Face.Name));
                Assert.True(bundle.IsAnim);
                Assert.Equal(1, bundle.Face.UserSlot);
                Assert.Equal([2, 3], bundle.Face.TargetSlots);
            }
        };

        combat.Run();

        Assert.Equal([(2, false, "Sweep"), (10, true, "Sweep")], shown);
        Assert.Equal(70, firstHealth.CurrentValue);
        Assert.Equal(70, secondHealth.CurrentValue);
        Assert.Empty(attacker.Bundles);
    }
    [Fact(DisplayName = "In a simulation, each hit of an attack that rolls several times counts for its hit rate when that is below the guaranteed chance, and an attack with one roll still lands whole")]
    public void SimulatedMultiHitCountsInPart()
    {
        foreach (bool twoBeats in new[] { true, false })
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
            //A hit rate of 75%, below the 90% a simulation counts as sure. Each beat is 40 health if it lands whole, and also Silences.
            Beat beat = new(Rational<long>.Zero, [new InstantDamage(new Rational<long>(400)), new ApplyStatus(StatusEffects.Silence, new Rational<long>(50))]);
            List<Beat> beats = twoBeats ? [beat, beat with { Offset = new Rational<long>(2) }] : [beat];
            AttackParameters flurry = new("Flurry", new Rational<long>(4), new Rational<long>(2), new Rational<long>(6), new Rational<long>(3, 4), beats);
            combat.TryCommitTogether(new Choice(flurry.Name, ChoiceKind.Attack, TargetKind.OneOpponent, flurry).CreateActions(combat, combat.ConvertToCombatant[1], [2]), out _);
            List<AttackResolution<int>> resolutions = [];
            combat.AttackResolved += resolutions.Add;
            Card<int, string> atTen = new(10, combat.Timeline, PriorityRank.None);
            combat.AddToTimeline(atTen);
            MostRecentEventHolder<int> reached = new();
            atTen.Occurring += reached.OnTrigger;

            while (reached.MostRecentEvent is null)
            {
                combat.Step();
            }

            if (twoBeats)
            {
                //Three quarters of 40, twice. A status is all or nothing, so a part of a hit doesn't apply it.
                Assert.Equal(40, targetHealth.CurrentValue);
                Assert.Equal(2, resolutions.Count);
                Assert.All(resolutions, resolution => Assert.Equal(new Rational<long>(3, 4), resolution.Share));
                Assert.All(resolutions, resolution => Assert.True(resolution.Hit));
                Assert.False(target.HasStatus(StatusEffects.Silence));
            }
            else
            {
                Assert.Equal(60, targetHealth.CurrentValue);
                Assert.Equal(Rational<long>.One, Assert.Single(resolutions).Share);
                Assert.True(target.HasStatus(StatusEffects.Silence));
            }
        }
    }
    [Fact(DisplayName = "A hit evaluator applies the actions it holds for what was rolled, a Miss, a Barely, a Normal or a Direct Hit, and none of the others")]
    public void HitEvaluatorAppliesTheListForWhatWasRolled()
    {
        HashSet<string> seen = [];
        for (ulong seed = 1; seed <= 60; seed++)
        {
            Combat<int> combat = new(new SeededCombatRng(seed));
            StatModificationMeter<int> attackerDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
            HealthMeter<int> attackerHealth = new(combat.Timeline, 100, 0, 100, attackerDefense, combat.GroupCounter);
            Combatant<int> attacker = new(attackerHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 1, IsPlayerControlled = true };
            StatModificationMeter<int> targetDefense = new(combat.Timeline, 10, new Rational<long>(-3), new Rational<long>(3));
            HealthMeter<int> targetHealth = new(combat.Timeline, 50, 0, 100, targetDefense, combat.GroupCounter);
            Combatant<int> target = new(targetHealth, combat.SpeedAggregator, 10, new Rational<long>(-3), new Rational<long>(3)) { TurnHolder = combat.TurnHolder, UUID = 2 };
            combat.RegisterNewCombatant(attacker, null);
            combat.RegisterNewCombatant(target, null);
            //A hit rate of a half, so all four come up over the seeds. Each list heals the target by a different amount, to tell which was applied.
            HitEvaluatorAction<int> evaluator = new(1, 2, false, EmptySlotRule.Skip, new Rational<long>(1, 2), false,
                [new InstantHealAction<int>(1, 2, 1)], [new InstantHealAction<int>(1, 2, 2)], [new InstantHealAction<int>(1, 2, 3)], [new InstantHealAction<int>(1, 2, 4)]);
            List<AttackResolution<int>> resolutions = [];
            combat.AttackResolved += resolutions.Add;

            Assert.True(evaluator.CommitAction(combat));
            combat.Run();

            AttackResolution<int> resolution = Assert.Single(resolutions);
            string rolled = resolution.Hit ? resolution.Quality.ToString() : "Miss";
            int healed = rolled switch { "Miss" => 1, "Barely" => 2, "Normal" => 3, _ => 4 };
            Assert.Equal(50 + healed, targetHealth.CurrentValue);
            seen.Add(rolled);
        }
        Assert.Equal(["Barely", "Direct", "Miss", "Normal"], seen.Order());
    }
    [Fact(DisplayName = "An attack with a miss animation puts a card where the miss happens and another when the animation is over, and still does nothing to its target")]
    public void AMissPlaysItsAnimation()
    {
        //A hit rate of 1%. This seed's first roll misses, as almost any would.
        Combat<int> combat = new(new SeededCombatRng(5));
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
        //Windup 4, and a miss takes 3 to play
        AttackParameters wild = new("Wild swing", new Rational<long>(4), new Rational<long>(10), new Rational<long>(6), new Rational<long>(1, 1000),
            [new Beat(Rational<long>.Zero, [new DamageOverTime(new Rational<long>(30), new Rational<long>(10), 5)])], MissAnimation: "Whiff", MissAnimationTime: new Rational<long>(3));
        IReadOnlyList<Combat.Action<int>> actions = new Choice("Wild swing", ChoiceKind.Attack, TargetKind.OneOpponent, wild).CreateActions(combat, attacker, [2]);
        //What to do on a miss is in the hit evaluator the beat holds, next to what to do on each kind of hit
        HitEvaluatorAction<int> evaluator = Assert.IsType<HitEvaluatorAction<int>>(Assert.Single(Assert.IsType<BeatAction<int>>(actions[0]).Actions));
        Assert.Equal(new AnimationAction<int>(1, 2, "Whiff", 3), Assert.Single(evaluator.OnMiss));
        List<(AnimationCue cue, int time)> cues = [];
        combat.EventOccurred += occurred =>
        {
            if (occurred.Event is Card<int, AnimationCue> card)
            {
                cues.Add((card.Face!, clock));
            }
        };

        Assert.True(combat.TryCommitTogether(actions, out _));
        combat.Run();

        Assert.Equal([(new AnimationCue("Whiff", 1, 2, false), 4), (new AnimationCue("Whiff", 1, 2, true), 7)], cues);
        Assert.Equal(100, targetHealth.CurrentValue);
        Assert.Empty(attacker.Dealing);
    }
}
