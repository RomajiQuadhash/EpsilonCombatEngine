using Combatants;
using CoreMetrics;
using Meters;
using Rationalz;
using Timeline;
using Timeline.OkazoOptionalProperties;
namespace Combatants_Test;

/// <summary>
/// Tests for bundles of events (EventBundle): a bundle occurring when the first of its events occurs and again when the last has finished,
/// and a Paused combatant's bundles ending and being made again when the pause is over.
/// Occurring is what a bundle is for, so these tests look for it among the events that occurred.
/// </summary>
/// <remarks>Claude written, Romaji approved</remarks>
public class CombatantBundleTests
{
    [Fact(DisplayName = "A bundle has no time to occur at until the first of its events occurs, occurs then for its start, and occurs again for its end when the last has finished")]
    public void StartsWithTheFirstAndEndsWithTheLast()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        StatModificationMeter<int> attackerDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> attackerHealth = new(timeline, 100, 0, 100, attackerDefense, new ModifierGroupCounter());
        Combatant<int> attacker = new(attackerHealth, speeds, 10, new Rational<long>(-6), new Rational<long>(6));
        StatModificationMeter<int> targetDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> targetHealth = new(timeline, 1000, 0, 1000, targetDefense, new ModifierGroupCounter());
        //One from 2 to 7 and one from 4 to 14
        DamagePhaseEvent<int> first = attacker.CreateDamagePhase(targetHealth, new ModInstance<int, int>(100, 5), 2, 5, PriorityRank.DamagePhaseStart, PriorityRank.DamagePhaseEnd);
        timeline.AddEvent(first);
        DamagePhaseEvent<int> second = attacker.CreateDamagePhase(targetHealth, new ModInstance<int, int>(100, 5), 4, 10, PriorityRank.DamagePhaseStart, PriorityRank.DamagePhaseEnd);
        timeline.AddEvent(second);
        Card<int, string> longAfter = new(20, timeline, PriorityRank.None);
        timeline.AddEvent(longAfter);
        MostRecentEventHolder<int> reached = new();
        longAfter.Occurring += reached.OnTrigger;

        EventBundle<int, string> bundle = attacker.CreateBundle("Slash", first, second);
        timeline.AddEvent(bundle);

        Assert.False(bundle.HasStarted);
        Assert.True(bundle.TimeRemaining.IsNever);
        Assert.Same(bundle, Assert.Single(attacker.Bundles));
        int clock = 0;
        //A bundle isn't finished after it has occurred for its start, and is after it has occurred for its end
        List<(int time, bool finished, string? face)> shown = [];
        while (reached.MostRecentEvent is null)
        {
            foreach (StepReport<int> report in timeline.TakeSteps())
            {
                clock += report.AdvanceAmount;
                if (report.OccurredEvent is EventBundle<int, string> occurred)
                {
                    Assert.Same(bundle, occurred);
                    shown.Add((clock, occurred.IsFinished, occurred.Face));
                }
            }
            timeline.SetOpen();
        }

        Assert.Equal([(2, false, "Slash"), (14, true, "Slash")], shown);
        Assert.True(bundle.HasEnded);
        Assert.Empty(bundle.Unfinished);
        Assert.Empty(attacker.Bundles);
        //It changed nothing: 10 for the first and 20 for the second
        Assert.Equal(970, targetHealth.CurrentValue);
    }
    [Fact(DisplayName = "A bundle of one thing that happens all at once starts and then ends at that moment, in that order")]
    public void SomethingInstantStartsThenEnds()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        StatModificationMeter<int> attackerDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> attackerHealth = new(timeline, 100, 0, 100, attackerDefense, new ModifierGroupCounter());
        Combatant<int> attacker = new(attackerHealth, speeds, 10, new Rational<long>(-6), new Rational<long>(6));
        StatModificationMeter<int> targetDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> targetHealth = new(timeline, 1000, 0, 1000, targetDefense, new ModifierGroupCounter());
        InstantDamageEvent<int> hit = new(targetHealth, new Rational<long>(50), 3, PriorityRank.InstantDamage, timeline);
        timeline.AddEvent(hit);
        Card<int, string> longAfter = new(10, timeline, PriorityRank.None);
        timeline.AddEvent(longAfter);
        MostRecentEventHolder<int> reached = new();
        longAfter.Occurring += reached.OnTrigger;
        timeline.AddEvent(attacker.CreateBundle("Jab", hit));

        int clock = 0;
        List<(int time, bool finished)> shown = [];
        while (reached.MostRecentEvent is null)
        {
            foreach (StepReport<int> report in timeline.TakeSteps())
            {
                clock += report.AdvanceAmount;
                if (report.OccurredEvent is EventBundle<int, string> occurred)
                {
                    shown.Add((clock, occurred.IsFinished));
                }
            }
            timeline.SetOpen();
        }

        Assert.Equal([(3, false), (3, true)], shown);
    }
    [Fact(DisplayName = "A bundle with a status effect and a stat change in it stays open until the last of them has been removed")]
    public void StatusesAndStatChangesKeepItOpen()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        StatModificationMeter<int> attackerDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> attackerHealth = new(timeline, 100, 0, 100, attackerDefense, new ModifierGroupCounter());
        Combatant<int> attacker = new(attackerHealth, speeds, 10, new Rational<long>(-6), new Rational<long>(6));
        StatModificationMeter<int> targetDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> targetHealth = new(timeline, 1000, 0, 1000, targetDefense, new ModifierGroupCounter());
        Combatant<int> target = new(targetHealth, speeds, 10, new Rational<long>(-6), new Rational<long>(6));
        //Silence from 1 to 6, and a Defense debuff from 2 to 12
        StatusCard<int> silence = new(target, StatusEffects.Silence, attacker, 1, 5, PriorityRank.StatusEffectStart, PriorityRank.StatusEffectEnd, timeline);
        timeline.AddEvent(silence);
        TempInstantChange<int, Rational<long>> debuff = StatChange.Create(target, CombatStats.Defense, new Rational<long>(-1, 2), 2, 10, PriorityRank.MeterChangePhaseStart, PriorityRank.MeterChangePhaseEnd);
        timeline.AddEvent(debuff);
        Card<int, string> longAfter = new(20, timeline, PriorityRank.None);
        timeline.AddEvent(longAfter);
        MostRecentEventHolder<int> reached = new();
        longAfter.Occurring += reached.OnTrigger;
        timeline.AddEvent(attacker.CreateBundle("Hex", silence.AsOkazo, debuff));

        int clock = 0;
        List<(int time, bool finished)> shown = [];
        while (reached.MostRecentEvent is null)
        {
            foreach (StepReport<int> report in timeline.TakeSteps())
            {
                clock += report.AdvanceAmount;
                if (report.OccurredEvent is EventBundle<int, string> occurred)
                {
                    shown.Add((clock, occurred.IsFinished));
                }
            }
            timeline.SetOpen();
        }

        Assert.Equal([(1, false), (12, true)], shown);
    }
    [Fact(DisplayName = "A bundle can be one of the events in another bundle, which then starts with it and ends when everything inside both has finished")]
    public void BundleInsideABundle()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        StatModificationMeter<int> attackerDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> attackerHealth = new(timeline, 100, 0, 100, attackerDefense, new ModifierGroupCounter());
        Combatant<int> attacker = new(attackerHealth, speeds, 10, new Rational<long>(-6), new Rational<long>(6));
        StatModificationMeter<int> targetDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> targetHealth = new(timeline, 1000, 0, 1000, targetDefense, new ModifierGroupCounter());
        //One from 2 to 7, bundled by itself, and one from 4 to 14 next to that bundle in a bigger one
        DamagePhaseEvent<int> first = attacker.CreateDamagePhase(targetHealth, new ModInstance<int, int>(100, 5), 2, 5, PriorityRank.DamagePhaseStart, PriorityRank.DamagePhaseEnd);
        timeline.AddEvent(first);
        DamagePhaseEvent<int> second = attacker.CreateDamagePhase(targetHealth, new ModInstance<int, int>(100, 5), 4, 10, PriorityRank.DamagePhaseStart, PriorityRank.DamagePhaseEnd);
        timeline.AddEvent(second);
        EventBundle<int, string> inner = attacker.CreateBundle("First hit", first);
        timeline.AddEvent(inner);
        EventBundle<int, string> outer = attacker.CreateBundle("Combo", inner, second);
        timeline.AddEvent(outer);
        Card<int, string> longAfter = new(20, timeline, PriorityRank.None);
        timeline.AddEvent(longAfter);
        MostRecentEventHolder<int> reached = new();
        longAfter.Occurring += reached.OnTrigger;

        int clock = 0;
        List<(int time, string? face, bool finished)> shown = [];
        while (reached.MostRecentEvent is null)
        {
            foreach (StepReport<int> report in timeline.TakeSteps())
            {
                clock += report.AdvanceAmount;
                if (report.OccurredEvent is EventBundle<int, string> occurred)
                {
                    shown.Add((clock, occurred.Face, occurred.IsFinished));
                }
            }
            timeline.SetOpen();
        }

        Assert.Equal([(2, "First hit", false), (2, "Combo", false), (7, "First hit", true), (14, "Combo", true)], shown);
    }
    [Fact(DisplayName = "A bundle that stands for an animation occurs with the animation priorities, and so do its clone and whatever carries it on")]
    public void AnimationBundleUsesTheAnimationPriorities()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        StatModificationMeter<int> attackerDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> attackerHealth = new(timeline, 100, 0, 100, attackerDefense, new ModifierGroupCounter());
        Combatant<int> attacker = new(attackerHealth, speeds, 10, new Rational<long>(-6), new Rational<long>(6));
        StatModificationMeter<int> targetDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> targetHealth = new(timeline, 1000, 0, 1000, targetDefense, new ModifierGroupCounter());
        //From 2 to 7
        DamagePhaseEvent<int> damagePhase = attacker.CreateDamagePhase(targetHealth, new ModInstance<int, int>(100, 5), 2, 5, PriorityRank.DamagePhaseStart, PriorityRank.DamagePhaseEnd);
        timeline.AddEvent(damagePhase);
        Card<int, string> whileRunning = new(4, timeline, PriorityRank.None);
        timeline.AddEvent(whileRunning);
        MostRecentEventHolder<int> reached = new();
        whileRunning.Occurring += reached.OnTrigger;

        EventBundle<int, string> animation = attacker.CreateBundle("Slash", true, damagePhase);
        timeline.AddEvent(animation);
        EventBundle<int, string> plain = attacker.CreateBundle("Slash", damagePhase);
        timeline.AddEvent(plain);

        Assert.True(animation.IsAnim);
        Assert.Equal(PriorityRank.AnimPhaseStart, animation.Priority);
        Assert.False(plain.IsAnim);
        Assert.Equal(PriorityRank.ComplexStart, plain.Priority);
        while (reached.MostRecentEvent is null)
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        //Both have occurred for their start
        Assert.Equal(PriorityRank.AnimPhaseEnd, animation.Priority);
        Assert.Equal(PriorityRank.ComplexEnd, plain.Priority);

        Assert.True(animation.CreateFollowUp([damagePhase]).IsAnim);
        CloneContext context = new();
        timeline.Clone(context);
        Assert.True(context.TryGet(animation, out EventBundle<int, string> animationClone));
        Assert.True(animationClone.IsAnim);
        Assert.Equal(PriorityRank.AnimPhaseEnd, animationClone.Priority);
    }
    [Fact(DisplayName = "When a combatant is Paused its bundle ends, and when the pause is over a new bundle with the same face is made for the damage that carries on")]
    public void PausedEndsTheBundleAndMakesANewOne()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        StatModificationMeter<int> attackerDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> attackerHealth = new(timeline, 100, 0, 100, attackerDefense, new ModifierGroupCounter());
        Combatant<int> attacker = new(attackerHealth, speeds, 10, new Rational<long>(-6), new Rational<long>(6));
        StatModificationMeter<int> targetDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> targetHealth = new(timeline, 1000, 0, 1000, targetDefense, new ModifierGroupCounter());
        //Would run from 1 to 21
        DamagePhaseEvent<int> damagePhase = attacker.CreateDamagePhase(targetHealth, new ModInstance<int, int>(100, 5), 1, 20, PriorityRank.DamagePhaseStart, PriorityRank.DamagePhaseEnd);
        timeline.AddEvent(damagePhase);
        //Paused from 8 to 18, when the damage phase had 13 left
        timeline.AddEvent(new StatusCard<int>(attacker, StatusEffects.Paused, null, 8, 10, PriorityRank.StatusEffectStart, PriorityRank.StatusEffectEnd, timeline));
        Card<int, string> duringPause = new(13, timeline, PriorityRank.None);
        timeline.AddEvent(duringPause);
        Card<int, string> afterPause = new(20, timeline, PriorityRank.None);
        timeline.AddEvent(afterPause);
        Card<int, string> longAfter = new(50, timeline, PriorityRank.None);
        timeline.AddEvent(longAfter);
        MostRecentEventHolder<int> reached = new();
        duringPause.Occurring += reached.OnTrigger;
        afterPause.Occurring += reached.OnTrigger;
        longAfter.Occurring += reached.OnTrigger;
        EventBundle<int, string> bundle = attacker.CreateBundle("Slash", damagePhase);
        timeline.AddEvent(bundle);

        int clock = 0;
        List<(int time, bool finished, string? face, bool fromTheFirstBundle)> shown = [];
        while (!ReferenceEquals(reached.MostRecentEvent, duringPause))
        {
            foreach (StepReport<int> report in timeline.TakeSteps())
            {
                clock += report.AdvanceAmount;
                if (report.OccurredEvent is EventBundle<int, string> occurred)
                {
                    shown.Add((clock, occurred.IsFinished, occurred.Face, ReferenceEquals(occurred, bundle)));
                }
            }
            timeline.SetOpen();
        }
        Assert.Equal([(1, false, "Slash", true), (8, true, "Slash", true)], shown);
        Assert.True(bundle.HasEnded);
        Assert.Empty(attacker.Bundles);

        while (!ReferenceEquals(reached.MostRecentEvent, afterPause))
        {
            foreach (StepReport<int> report in timeline.TakeSteps())
            {
                clock += report.AdvanceAmount;
                if (report.OccurredEvent is EventBundle<int, string> occurred)
                {
                    shown.Add((clock, occurred.IsFinished, occurred.Face, ReferenceEquals(occurred, bundle)));
                }
            }
            timeline.SetOpen();
        }
        //The damage carries on from 18, and so does a bundle of its own
        IEventBundle<int> carriedOn = Assert.Single(attacker.Bundles);
        Assert.NotSame(bundle, carriedOn);
        Assert.Same(Assert.Single(attacker.Dealing), Assert.Single(carriedOn.Unfinished));

        while (!ReferenceEquals(reached.MostRecentEvent, longAfter))
        {
            foreach (StepReport<int> report in timeline.TakeSteps())
            {
                clock += report.AdvanceAmount;
                if (report.OccurredEvent is EventBundle<int, string> occurred)
                {
                    shown.Add((clock, occurred.IsFinished, occurred.Face, ReferenceEquals(occurred, bundle)));
                }
            }
            timeline.SetOpen();
        }
        //The 13 that were left run from 18 to 31
        Assert.Equal([(1, false, "Slash", true), (8, true, "Slash", true), (18, false, "Slash", false), (31, true, "Slash", false)], shown);
        Assert.Empty(attacker.Bundles);
    }
    [Fact(DisplayName = "A cloned combatant has clones of its bundles, which occur on the cloned timeline and leave the original bundle as it was")]
    public void CloneHasItsOwnBundles()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        StatModificationMeter<int> attackerDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> attackerHealth = new(timeline, 100, 0, 100, attackerDefense, new ModifierGroupCounter());
        Combatant<int> attacker = new(attackerHealth, speeds, 10, new Rational<long>(-6), new Rational<long>(6));
        StatModificationMeter<int> targetDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> targetHealth = new(timeline, 1000, 0, 1000, targetDefense, new ModifierGroupCounter());
        //From 2 to 7
        DamagePhaseEvent<int> damagePhase = attacker.CreateDamagePhase(targetHealth, new ModInstance<int, int>(100, 5), 2, 5, PriorityRank.DamagePhaseStart, PriorityRank.DamagePhaseEnd);
        timeline.AddEvent(damagePhase);
        Card<int, string> longAfter = new(10, timeline, PriorityRank.None);
        timeline.AddEvent(longAfter);
        MostRecentEventHolder<int> reached = new();
        longAfter.Occurring += reached.OnTrigger;
        EventBundle<int, string> bundle = attacker.CreateBundle("Slash", damagePhase);
        timeline.AddEvent(bundle);

        CloneContext context = new();
        timeline.Clone(context);
        Combatant<int> attackerClone = (Combatant<int>)context.GetOrClone<AbstractCombatant<int>>(attacker);
        MostRecentEventHolder<int> reachedClone = context.GetOrClone(reached);
        timeline.RewireAllEvents(context);
        Assert.True(context.TryGet(timeline, out Timeline<int> timelineClone));
        Assert.True(context.TryGet(bundle, out EventBundle<int, string> bundleClone));
        Assert.NotSame(bundle, bundleClone);
        Assert.Same(bundleClone, Assert.Single(attackerClone.Bundles));

        List<bool> finishedOnTheClone = [];
        while (reachedClone.MostRecentEvent is null)
        {
            foreach (StepReport<int> report in timelineClone.TakeSteps())
            {
                if (report.OccurredEvent is EventBundle<int, string> occurred)
                {
                    Assert.Same(bundleClone, occurred);
                    Assert.Equal("Slash", occurred.Face);
                    finishedOnTheClone.Add(occurred.IsFinished);
                }
            }
            timelineClone.SetOpen();
        }

        Assert.Equal([false, true], finishedOnTheClone);
        Assert.True(bundleClone.HasEnded);
        Assert.False(bundle.HasStarted);
        Assert.Same(bundle, Assert.Single(attacker.Bundles));
    }
    [Fact(DisplayName = "An event added to a bundle that is under way keeps it open until that event has finished too, on the original and on a clone made after the add")]
    public void AddedEventKeepsTheBundleOpen()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        StatModificationMeter<int> attackerDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> attackerHealth = new(timeline, 100, 0, 100, attackerDefense, new ModifierGroupCounter());
        Combatant<int> attacker = new(attackerHealth, speeds, 10, new Rational<long>(-6), new Rational<long>(6));
        StatModificationMeter<int> targetDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> targetHealth = new(timeline, 1000, 0, 1000, targetDefense, new ModifierGroupCounter());
        //From 2 to 7
        DamagePhaseEvent<int> first = attacker.CreateDamagePhase(targetHealth, new ModInstance<int, int>(100, 5), 2, 5, PriorityRank.DamagePhaseStart, PriorityRank.DamagePhaseEnd);
        timeline.AddEvent(first);
        Card<int, string> atFive = new(5, timeline, PriorityRank.None);
        timeline.AddEvent(atFive);
        Card<int, string> longAfter = new(30, timeline, PriorityRank.None);
        timeline.AddEvent(longAfter);
        MostRecentEventHolder<int> reached = new();
        atFive.Occurring += reached.OnTrigger;
        longAfter.Occurring += reached.OnTrigger;
        EventBundle<int, string> bundle = attacker.CreateBundle("Slash", first);
        timeline.AddEvent(bundle);

        int clock = 0;
        List<(int time, bool finished)> shown = [];
        while (!ReferenceEquals(reached.MostRecentEvent, atFive))
        {
            foreach (StepReport<int> report in timeline.TakeSteps())
            {
                clock += report.AdvanceAmount;
                if (report.OccurredEvent is EventBundle<int, string> occurred)
                {
                    shown.Add((clock, occurred.IsFinished));
                }
            }
            timeline.SetOpen();
        }
        //At 5, something more for the same action: from 5 to 15
        DamagePhaseEvent<int> second = attacker.CreateDamagePhase(targetHealth, new ModInstance<int, int>(100, 5), 0, 10, PriorityRank.DamagePhaseStart, PriorityRank.DamagePhaseEnd);
        timeline.AddEvent(second);
        bundle.Add(second);
        bundle.Add(second); //Already in it, so this changes nothing
        Assert.Equal([first, second], bundle.Members);

        CloneContext context = new();
        timeline.Clone(context);
        context.GetOrClone<AbstractCombatant<int>>(attacker);
        MostRecentEventHolder<int> reachedClone = context.GetOrClone(reached);
        timeline.RewireAllEvents(context);
        Assert.True(context.TryGet(timeline, out Timeline<int> timelineClone));
        Assert.True(context.TryGet(bundle, out EventBundle<int, string> bundleClone));
        Assert.True(context.TryGet(longAfter, out Card<int, string> longAfterClone));

        while (!ReferenceEquals(reached.MostRecentEvent, longAfter))
        {
            foreach (StepReport<int> report in timeline.TakeSteps())
            {
                clock += report.AdvanceAmount;
                if (report.OccurredEvent is EventBundle<int, string> occurred)
                {
                    shown.Add((clock, occurred.IsFinished));
                }
            }
            timeline.SetOpen();
        }
        //Without the add it would have ended at 7, with the first damage phase
        Assert.Equal([(2, false), (15, true)], shown);

        int cloneClock = 5;
        List<(int time, bool finished)> shownOnTheClone = [];
        while (!ReferenceEquals(reachedClone.MostRecentEvent, longAfterClone))
        {
            foreach (StepReport<int> report in timelineClone.TakeSteps())
            {
                cloneClock += report.AdvanceAmount;
                if (report.OccurredEvent is EventBundle<int, string> occurred)
                {
                    Assert.Same(bundleClone, occurred);
                    shownOnTheClone.Add((cloneClock, occurred.IsFinished));
                }
            }
            timelineClone.SetOpen();
        }
        Assert.Equal([(15, true)], shownOnTheClone);
    }
    [Fact(DisplayName = "A bundle made with nothing in it waits, and starts at once when something already under way is added")]
    public void EmptyBundleStartsWhenSomethingUnderWayIsAdded()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        StatModificationMeter<int> attackerDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> attackerHealth = new(timeline, 100, 0, 100, attackerDefense, new ModifierGroupCounter());
        Combatant<int> attacker = new(attackerHealth, speeds, 10, new Rational<long>(-6), new Rational<long>(6));
        StatModificationMeter<int> targetDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> targetHealth = new(timeline, 1000, 0, 1000, targetDefense, new ModifierGroupCounter());
        //From 1 to 11
        DamagePhaseEvent<int> damagePhase = attacker.CreateDamagePhase(targetHealth, new ModInstance<int, int>(100, 5), 1, 10, PriorityRank.DamagePhaseStart, PriorityRank.DamagePhaseEnd);
        timeline.AddEvent(damagePhase);
        Card<int, string> atThree = new(3, timeline, PriorityRank.None);
        timeline.AddEvent(atThree);
        Card<int, string> longAfter = new(20, timeline, PriorityRank.None);
        timeline.AddEvent(longAfter);
        MostRecentEventHolder<int> reached = new();
        atThree.Occurring += reached.OnTrigger;
        longAfter.Occurring += reached.OnTrigger;
        EventBundle<int, string> bundle = attacker.CreateBundle("Slash");
        timeline.AddEvent(bundle);

        int clock = 0;
        List<(int time, bool finished)> shown = [];
        while (!ReferenceEquals(reached.MostRecentEvent, atThree))
        {
            foreach (StepReport<int> report in timeline.TakeSteps())
            {
                clock += report.AdvanceAmount;
                if (report.OccurredEvent is EventBundle<int, string> occurred)
                {
                    shown.Add((clock, occurred.IsFinished));
                }
            }
            timeline.SetOpen();
        }
        Assert.Empty(shown);
        Assert.False(bundle.HasStarted);
        Assert.False(bundle.HasEnded);
        Assert.Same(bundle, Assert.Single(attacker.Bundles));

        bundle.Add(damagePhase);
        Assert.True(bundle.HasStarted);

        while (!ReferenceEquals(reached.MostRecentEvent, longAfter))
        {
            foreach (StepReport<int> report in timeline.TakeSteps())
            {
                clock += report.AdvanceAmount;
                if (report.OccurredEvent is EventBundle<int, string> occurred)
                {
                    shown.Add((clock, occurred.IsFinished));
                }
            }
            timeline.SetOpen();
        }
        Assert.Equal([(3, false), (11, true)], shown);
    }
    [Fact(DisplayName = "A bundle that has ended refuses to be added to")]
    public void EndedBundleRefusesMore()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        StatModificationMeter<int> attackerDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> attackerHealth = new(timeline, 100, 0, 100, attackerDefense, new ModifierGroupCounter());
        Combatant<int> attacker = new(attackerHealth, speeds, 10, new Rational<long>(-6), new Rational<long>(6));
        StatModificationMeter<int> targetDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> targetHealth = new(timeline, 1000, 0, 1000, targetDefense, new ModifierGroupCounter());
        DamagePhaseEvent<int> first = attacker.CreateDamagePhase(targetHealth, new ModInstance<int, int>(100, 5), 2, 5, PriorityRank.DamagePhaseStart, PriorityRank.DamagePhaseEnd);
        DamagePhaseEvent<int> late = attacker.CreateDamagePhase(targetHealth, new ModInstance<int, int>(100, 5), 4, 5, PriorityRank.DamagePhaseStart, PriorityRank.DamagePhaseEnd);
        EventBundle<int, string> bundle = attacker.CreateBundle("Slash", first);
        bundle.End();

        Assert.Throws<InvalidOperationException>(() => bundle.Add(late));
        Assert.Equal([first], bundle.Members);
        Assert.Empty(late.GetOccurringSubscribers());
    }
    [Fact(DisplayName = "After a pause, the bundle it ended no longer listens to an event that outlived the pause, so the timeline can still be cloned")]
    public void BundleEndedByAPauseLetsGoOfWhatOutlivesIt()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        StatModificationMeter<int> attackerDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> attackerHealth = new(timeline, 100, 0, 100, attackerDefense, new ModifierGroupCounter());
        Combatant<int> attacker = new(attackerHealth, speeds, 10, new Rational<long>(-6), new Rational<long>(6));
        StatModificationMeter<int> targetDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> targetHealth = new(timeline, 1000, 0, 1000, targetDefense, new ModifierGroupCounter());
        Combatant<int> target = new(targetHealth, speeds, 10, new Rational<long>(-6), new Rational<long>(6));
        //Silenced from 1 to 41: a pause of the attacker doesn't stop this, so it is still unfinished when the pause is over
        StatusCard<int> silence = new(target, StatusEffects.Silence, attacker, 1, 40, PriorityRank.StatusEffectStart, PriorityRank.StatusEffectEnd, timeline);
        timeline.AddEvent(silence);
        //The attacker is Paused from 5 to 10
        timeline.AddEvent(new StatusCard<int>(attacker, StatusEffects.Paused, null, 5, 5, PriorityRank.StatusEffectStart, PriorityRank.StatusEffectEnd, timeline));
        Card<int, string> afterPause = new(15, timeline, PriorityRank.None);
        timeline.AddEvent(afterPause);
        MostRecentEventHolder<int> reached = new();
        afterPause.Occurring += reached.OnTrigger;
        EventBundle<int, string> bundle = attacker.CreateBundle("Hush", silence);
        timeline.AddEvent(bundle);

        while (reached.MostRecentEvent is null)
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        Assert.True(bundle.HasEnded);
        IEventBundle<int> carriedOn = Assert.Single(attacker.Bundles);
        Assert.NotSame(bundle, carriedOn);
        //Only the bundle that carries on listens to it now, along with its target
        Assert.DoesNotContain(bundle, silence.GetOccurringSubscribers());
        Assert.Contains(carriedOn, silence.GetOccurringSubscribers());

        CloneContext context = new();
        timeline.Clone(context);
        context.GetOrClone<AbstractCombatant<int>>(attacker);
        context.GetOrClone<AbstractCombatant<int>>(target);
        context.GetOrClone(reached);
        //This threw before, since the ended bundle was still listening and nothing cloned it
        timeline.RewireAllEvents(context);
        Assert.True(context.TryGet(silence, out StatusCard<int> silenceClone));
        Assert.Equal(2, silenceClone.GetOccurringSubscribers().Count);
    }
}
