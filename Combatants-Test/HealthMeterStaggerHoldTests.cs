using Combatants;
using CoreMetrics;
using Meters;
using Rationalz;
using Timeline;
using Timeline.OkazoOptionalProperties;
namespace Combatants_Test;

/// <summary>
/// Tests for a Stagger holding the Guard at 0: a hit that Staggers the Guard takes over the heals that were running, and a heal that would start while it holds the Guard
/// waits for it, so the Stagger lasts as long as the hit that caused it.
/// The amounts chipped and the time a heal takes are worked out from BattleTuning, so the tests don't depend on what those are set to
/// (as long as a rate of 200 is enough to take a Guard of 10 to 0 and rates of 4 and 2 together aren't, and a heal takes at least 2).
/// </summary>
/// <remarks>Claude written, Romaji approved</remarks>
public class HealthMeterStaggerHoldTests
{
    [Fact(DisplayName = "A hit that Staggers the Guard while an earlier hit's heal is running stops that heal, holds the Guard at 0 until it ends, and then heals back all of both")]
    public void StaggeringHitTakesOverARunningHeal()
    {
        double scale = (double)BattleTuning.GuardScale.Numerator / BattleTuning.GuardScale.Denominator;
        int healTime = (int)(BattleTuning.GuardHealDuration.Numerator / BattleTuning.GuardHealDuration.Denominator);
        Timeline<int> timeline = new();
        StatModificationMeter<int> defense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        StatModificationMeter<int> guardStrength = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        LinearContinuousMeter<int, double> guard = new(timeline, 10, 0, 10);
        HealthMeter<int> health = new(timeline, 100000, 0, 100000, defense, new ModifierGroupCounter(), guard, guardStrength);
        Card<int, string> duringHeal = new(1, timeline, PriorityRank.None);
        timeline.AddEvent(duringHeal);
        Card<int, string> afterFirstHeal = new(healTime + 2, timeline, PriorityRank.None);
        timeline.AddEvent(afterFirstHeal);
        Card<int, string> afterSecondHeal = new(2 * healTime + 4, timeline, PriorityRank.None);
        timeline.AddEvent(afterSecondHeal);
        MostRecentEventHolder<int> reached = new();
        duringHeal.Occurring += reached.OnTrigger;
        afterFirstHeal.Occurring += reached.OnTrigger;
        afterSecondHeal.Occurring += reached.OnTrigger;
        ModifierKey first = health.AddDamage(new ModInstance<int, int>(20, 5));
        Assert.True(health.RemoveDamage(first));
        while (!ReferenceEquals(reached.MostRecentEvent, duringHeal))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        Assert.Equal(4 * scale / healTime, guard.Derivative, 9);

        ModifierKey staggering = health.AddDamage(new ModInstance<int, int>(1000, 5));

        Assert.Equal(0, guard.CurrentValue);
        Assert.Equal(0, guard.Derivative);
        Assert.True(health.IsGuardStaggered);

        //Past when the first heal would have finished, the Guard is still held at 0
        while (!ReferenceEquals(reached.MostRecentEvent, afterFirstHeal))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        Assert.Equal(0, guard.CurrentValue, 9);
        Assert.Equal(0, guard.Derivative);
        Assert.True(health.IsGuardStaggered);

        //What the Staggering hit took and what the first heal had left come back together, to full
        Assert.True(health.RemoveDamage(staggering));
        while (!ReferenceEquals(reached.MostRecentEvent, afterSecondHeal))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        Assert.Equal(10, guard.CurrentValue, 9);
        Assert.Equal(0, guard.Derivative, 9);
        Assert.Equal(GuardState.Up, health.CurrentGuardState);
    }
    [Fact(DisplayName = "A source of damage that ends while another holds the Guard Staggered doesn't heal until that one ends, and then heals back with it")]
    public void HealDuringAStaggerWaitsForTheStaggeringHit()
    {
        int healTime = (int)(BattleTuning.GuardHealDuration.Numerator / BattleTuning.GuardHealDuration.Denominator);
        Timeline<int> timeline = new();
        StatModificationMeter<int> defense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        StatModificationMeter<int> guardStrength = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        LinearContinuousMeter<int, double> guard = new(timeline, 10, 0, 10);
        HealthMeter<int> health = new(timeline, 100000, 0, 100000, defense, new ModifierGroupCounter(), guard, guardStrength);
        Card<int, string> afterFirstHeal = new(healTime + 2, timeline, PriorityRank.None);
        timeline.AddEvent(afterFirstHeal);
        Card<int, string> afterSecondHeal = new(2 * healTime + 4, timeline, PriorityRank.None);
        timeline.AddEvent(afterSecondHeal);
        MostRecentEventHolder<int> reached = new();
        afterFirstHeal.Occurring += reached.OnTrigger;
        afterSecondHeal.Occurring += reached.OnTrigger;
        ModifierKey first = health.AddDamage(new ModInstance<int, int>(20, 5));
        ModifierKey staggering = health.AddDamage(new ModInstance<int, int>(1000, 5));
        Assert.True(health.IsGuardStaggered);

        Assert.True(health.RemoveDamage(first));

        while (!ReferenceEquals(reached.MostRecentEvent, afterFirstHeal))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        Assert.Equal(0, guard.CurrentValue, 9);
        Assert.Equal(0, guard.Derivative);
        Assert.True(health.IsGuardStaggered);

        Assert.True(health.RemoveDamage(staggering));
        while (!ReferenceEquals(reached.MostRecentEvent, afterSecondHeal))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        Assert.Equal(10, guard.CurrentValue, 9);
        Assert.Equal(0, guard.Derivative, 9);
        Assert.Equal(GuardState.Up, health.CurrentGuardState);
    }
    [Fact(DisplayName = "A hit that chips the Guard without taking it to 0 leaves a running heal alone, and the Guard ends down by only the new hit's chip")]
    public void ChipThatDoesNotStaggerLeavesHealsRunning()
    {
        double scale = (double)BattleTuning.GuardScale.Numerator / BattleTuning.GuardScale.Denominator;
        int healTime = (int)(BattleTuning.GuardHealDuration.Numerator / BattleTuning.GuardHealDuration.Denominator);
        Timeline<int> timeline = new();
        StatModificationMeter<int> defense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        StatModificationMeter<int> guardStrength = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        LinearContinuousMeter<int, double> guard = new(timeline, 10, 0, 10);
        HealthMeter<int> health = new(timeline, 100000, 0, 100000, defense, new ModifierGroupCounter(), guard, guardStrength);
        Card<int, string> duringHeal = new(1, timeline, PriorityRank.None);
        timeline.AddEvent(duringHeal);
        Card<int, string> afterHeal = new(healTime + 2, timeline, PriorityRank.None);
        timeline.AddEvent(afterHeal);
        MostRecentEventHolder<int> reached = new();
        duringHeal.Occurring += reached.OnTrigger;
        afterHeal.Occurring += reached.OnTrigger;
        ModifierKey first = health.AddDamage(new ModInstance<int, int>(20, 5));
        Assert.True(health.RemoveDamage(first));
        while (!ReferenceEquals(reached.MostRecentEvent, duringHeal))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }

        //A rate of 2
        health.AddDamage(new ModInstance<int, int>(10, 5));

        Assert.Equal(4 * scale / healTime, guard.Derivative, 9);
        Assert.False(health.IsGuardStaggered);
        while (!ReferenceEquals(reached.MostRecentEvent, afterHeal))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        Assert.Equal(10 - 2 * scale, guard.CurrentValue, 9);
        Assert.Equal(0, guard.Derivative, 9);
    }
    [Fact(DisplayName = "Replacing a source of damage with one that Staggers the Guard takes over a running heal the same as a new hit that Staggers it")]
    public void ReplaceThatStaggersTakesOverARunningHeal()
    {
        int healTime = (int)(BattleTuning.GuardHealDuration.Numerator / BattleTuning.GuardHealDuration.Denominator);
        Timeline<int> timeline = new();
        StatModificationMeter<int> defense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        StatModificationMeter<int> guardStrength = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        LinearContinuousMeter<int, double> guard = new(timeline, 10, 0, 10);
        HealthMeter<int> health = new(timeline, 100000, 0, 100000, defense, new ModifierGroupCounter(), guard, guardStrength);
        Card<int, string> duringHeal = new(1, timeline, PriorityRank.None);
        timeline.AddEvent(duringHeal);
        Card<int, string> afterFirstHeal = new(healTime + 2, timeline, PriorityRank.None);
        timeline.AddEvent(afterFirstHeal);
        Card<int, string> afterSecondHeal = new(2 * healTime + 4, timeline, PriorityRank.None);
        timeline.AddEvent(afterSecondHeal);
        MostRecentEventHolder<int> reached = new();
        duringHeal.Occurring += reached.OnTrigger;
        afterFirstHeal.Occurring += reached.OnTrigger;
        afterSecondHeal.Occurring += reached.OnTrigger;
        ModifierKey first = health.AddDamage(new ModInstance<int, int>(20, 5));
        Assert.True(health.RemoveDamage(first));
        while (!ReferenceEquals(reached.MostRecentEvent, duringHeal))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        ModifierKey second = health.AddDamage(new ModInstance<int, int>(10, 5));
        Assert.False(health.IsGuardStaggered);

        Assert.True(health.ReplaceDamage(second, new ModInstance<int, int>(1000, 5)));

        Assert.Equal(0, guard.CurrentValue);
        Assert.Equal(0, guard.Derivative);
        Assert.True(health.IsGuardStaggered);
        while (!ReferenceEquals(reached.MostRecentEvent, afterFirstHeal))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        Assert.Equal(0, guard.CurrentValue, 9);
        Assert.True(health.IsGuardStaggered);

        Assert.True(health.RemoveDamage(second));
        while (!ReferenceEquals(reached.MostRecentEvent, afterSecondHeal))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        Assert.Equal(10, guard.CurrentValue, 9);
        Assert.Equal(GuardState.Up, health.CurrentGuardState);
    }
}
