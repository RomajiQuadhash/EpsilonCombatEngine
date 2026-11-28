using Combatants;
using CoreMetrics;
using Meters;
using Rationalz;
using Timeline;
using Timeline.OkazoOptionalProperties;
namespace Combatants_Test;

/// <summary>
/// Tests for the status effect events and stat changes a Combatant is told to end if it is knocked out or killed (EndWhenDown),
/// and for the ones it wasn't told about, which carry on.
/// </summary>
/// <remarks>Claude written, Romaji approved</remarks>
public class CombatantEndWhenDownTests
{
    [Fact(DisplayName = "When a combatant is knocked out, a status it was told to end comes off its target at once, and one it wasn't told about stays")]
    public void KnockOutEndsTheStatusesItWasToldTo()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        StatModificationMeter<int> ownerDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> ownerHealth = new(timeline, 100, 0, 100, ownerDefense, new ModifierGroupCounter());
        Combatant<int> owner = new(ownerHealth, speeds, 10, new Rational<long>(-6), new Rational<long>(6), PriorityRank.PlayerKO, PriorityRank.PlayerDeath);
        StatModificationMeter<int> targetDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> targetHealth = new(timeline, 100, 0, 100, targetDefense, new ModifierGroupCounter());
        Combatant<int> target = new(targetHealth, speeds, 10, new Rational<long>(-6), new Rational<long>(6), PriorityRank.EnemyKO, PriorityRank.EnemyDeath);
        //Both would be on from 1 to 31
        StatusCard<int> silence = new(target, StatusEffects.Silence, owner, 1, 30, PriorityRank.StatusEffectStart, PriorityRank.StatusEffectEnd, timeline);
        timeline.AddEvent(silence);
        StatusCard<int> sleep = new(target, StatusEffects.Sleep, owner, 1, 30, PriorityRank.StatusEffectStart, PriorityRank.StatusEffectEnd, timeline);
        timeline.AddEvent(sleep);
        owner.EndWhenDown(silence);
        Card<int, string> knockOutAt = new(3, timeline, PriorityRank.None);
        timeline.AddEvent(knockOutAt);
        Card<int, string> justAfter = new(5, timeline, PriorityRank.None);
        timeline.AddEvent(justAfter);
        MostRecentEventHolder<int> reached = new();
        knockOutAt.Occurring += reached.OnTrigger;
        justAfter.Occurring += reached.OnTrigger;
        while (!ReferenceEquals(reached.MostRecentEvent, knockOutAt))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        Assert.True(target.HasStatus(StatusEffects.Silence));
        Assert.Same(silence, Assert.Single(owner.StatusesEndingWhenDown));

        ownerHealth.ApplyInstantDamage(new Rational<long>(10000));
        while (!ReferenceEquals(reached.MostRecentEvent, justAfter))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }

        Assert.True(owner.IsKOd);
        Assert.False(target.HasStatus(StatusEffects.Silence));
        Assert.True(silence.IsCancelled);
        Assert.Empty(owner.StatusesEndingWhenDown);
        Assert.True(target.HasStatus(StatusEffects.Sleep));
        Assert.False(sleep.IsCancelled);
    }
    [Fact(DisplayName = "A status that hadn't applied yet when its owner was knocked out never applies")]
    public void KnockOutKeepsAWaitingStatusFromApplying()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        StatModificationMeter<int> ownerDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> ownerHealth = new(timeline, 100, 0, 100, ownerDefense, new ModifierGroupCounter());
        Combatant<int> owner = new(ownerHealth, speeds, 10, new Rational<long>(-6), new Rational<long>(6), PriorityRank.PlayerKO, PriorityRank.PlayerDeath);
        StatModificationMeter<int> targetDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> targetHealth = new(timeline, 100, 0, 100, targetDefense, new ModifierGroupCounter());
        Combatant<int> target = new(targetHealth, speeds, 10, new Rational<long>(-6), new Rational<long>(6), PriorityRank.EnemyKO, PriorityRank.EnemyDeath);
        //Would be on from 10 to 40
        StatusCard<int> silence = new(target, StatusEffects.Silence, owner, 10, 30, PriorityRank.StatusEffectStart, PriorityRank.StatusEffectEnd, timeline);
        timeline.AddEvent(silence);
        owner.EndWhenDown(silence);
        Card<int, string> knockOutAt = new(3, timeline, PriorityRank.None);
        timeline.AddEvent(knockOutAt);
        Card<int, string> whenItWouldBeOn = new(20, timeline, PriorityRank.None);
        timeline.AddEvent(whenItWouldBeOn);
        MostRecentEventHolder<int> reached = new();
        knockOutAt.Occurring += reached.OnTrigger;
        whenItWouldBeOn.Occurring += reached.OnTrigger;
        while (!ReferenceEquals(reached.MostRecentEvent, knockOutAt))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }

        ownerHealth.ApplyInstantDamage(new Rational<long>(10000));
        while (!ReferenceEquals(reached.MostRecentEvent, whenItWouldBeOn))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }

        Assert.False(target.HasStatus(StatusEffects.Silence));
        Assert.True(silence.IsFinished);
    }
    [Fact(DisplayName = "When a combatant is knocked out, a stat change it was told to end is taken back at once or never applies, and one it wasn't told about stays")]
    public void KnockOutEndsTheStatChangesItWasToldTo()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        StatModificationMeter<int> ownerDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> ownerHealth = new(timeline, 100, 0, 100, ownerDefense, new ModifierGroupCounter());
        Combatant<int> owner = new(ownerHealth, speeds, 10, new Rational<long>(-6), new Rational<long>(6), PriorityRank.PlayerKO, PriorityRank.PlayerDeath);
        StatModificationMeter<int> targetDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> targetHealth = new(timeline, 100, 0, 100, targetDefense, new ModifierGroupCounter());
        Combatant<int> target = new(targetHealth, speeds, 10, new Rational<long>(-6), new Rational<long>(6), PriorityRank.EnemyKO, PriorityRank.EnemyDeath);
        //Two buffs of 1 from 1 to 31, and one of 2 that would be on from 10 to 40
        TempInstantChange<int, Rational<long>> tiedToOwner = StatChange.Create(target, CombatStats.Defense, new Rational<long>(1), 1, 30, PriorityRank.MeterChangePhaseStart, PriorityRank.MeterChangePhaseEnd);
        timeline.AddEvent(tiedToOwner);
        TempInstantChange<int, Rational<long>> leftAlone = StatChange.Create(target, CombatStats.Defense, new Rational<long>(1), 1, 30, PriorityRank.MeterChangePhaseStart, PriorityRank.MeterChangePhaseEnd);
        timeline.AddEvent(leftAlone);
        TempInstantChange<int, Rational<long>> tiedAndWaiting = StatChange.Create(target, CombatStats.Defense, new Rational<long>(2), 10, 30, PriorityRank.MeterChangePhaseStart, PriorityRank.MeterChangePhaseEnd);
        timeline.AddEvent(tiedAndWaiting);
        owner.EndWhenDown(tiedToOwner);
        owner.EndWhenDown(tiedAndWaiting);
        Card<int, string> knockOutAt = new(3, timeline, PriorityRank.None);
        timeline.AddEvent(knockOutAt);
        Card<int, string> justAfter = new(5, timeline, PriorityRank.None);
        timeline.AddEvent(justAfter);
        Card<int, string> whenTheLastWouldBeOn = new(20, timeline, PriorityRank.None);
        timeline.AddEvent(whenTheLastWouldBeOn);
        MostRecentEventHolder<int> reached = new();
        knockOutAt.Occurring += reached.OnTrigger;
        justAfter.Occurring += reached.OnTrigger;
        whenTheLastWouldBeOn.Occurring += reached.OnTrigger;
        while (!ReferenceEquals(reached.MostRecentEvent, knockOutAt))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        Assert.Equal(new Rational<long>(2), targetDefense.CurrentValue);
        Assert.Equal(2, owner.StatChangesEndingWhenDown.Count);

        ownerHealth.ApplyInstantDamage(new Rational<long>(10000));
        while (!ReferenceEquals(reached.MostRecentEvent, justAfter))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        Assert.True(tiedToOwner.HasEndedEarly);
        Assert.False(leftAlone.HasEndedEarly);
        Assert.Equal(new Rational<long>(1), targetDefense.CurrentValue);
        Assert.Empty(owner.StatChangesEndingWhenDown);

        while (!ReferenceEquals(reached.MostRecentEvent, whenTheLastWouldBeOn))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        //The one that was waiting never applied
        Assert.Equal(new Rational<long>(1), targetDefense.CurrentValue);
        Assert.True(tiedAndWaiting.IsFinished);
    }
    [Fact(DisplayName = "Killing a combatant ends what it was told to end, the same as knocking it out")]
    public void KillEndsWhatItWasToldTo()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        StatModificationMeter<int> ownerDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> ownerHealth = new(timeline, 100, 0, 100, ownerDefense, new ModifierGroupCounter());
        Combatant<int> owner = new(ownerHealth, speeds, 10, new Rational<long>(-6), new Rational<long>(6), PriorityRank.PlayerKO, PriorityRank.PlayerDeath) { CanBeKilled = true };
        StatModificationMeter<int> targetDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> targetHealth = new(timeline, 100, 0, 100, targetDefense, new ModifierGroupCounter());
        Combatant<int> target = new(targetHealth, speeds, 10, new Rational<long>(-6), new Rational<long>(6), PriorityRank.EnemyKO, PriorityRank.EnemyDeath);
        //Both would be on from 1 to 31
        StatusCard<int> silence = new(target, StatusEffects.Silence, owner, 1, 30, PriorityRank.StatusEffectStart, PriorityRank.StatusEffectEnd, timeline);
        timeline.AddEvent(silence);
        TempInstantChange<int, Rational<long>> buff = StatChange.Create(target, CombatStats.Defense, new Rational<long>(1), 1, 30, PriorityRank.MeterChangePhaseStart, PriorityRank.MeterChangePhaseEnd);
        timeline.AddEvent(buff);
        owner.EndWhenDown(silence);
        owner.EndWhenDown(buff);
        Card<int, string> killAt = new(3, timeline, PriorityRank.None);
        timeline.AddEvent(killAt);
        MostRecentEventHolder<int> reached = new();
        killAt.Occurring += reached.OnTrigger;
        while (reached.MostRecentEvent is null)
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        Assert.True(target.HasStatus(StatusEffects.Silence));
        Assert.Equal(new Rational<long>(1), targetDefense.CurrentValue);

        Assert.True(owner.Kill());

        Assert.False(target.HasStatus(StatusEffects.Silence));
        Assert.Equal(new Rational<long>(0), targetDefense.CurrentValue);
    }
    [Fact(DisplayName = "A cloned combatant ends the clones of what its original was told to end, and the originals carry on")]
    public void CloneEndsItsOwnCopies()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        StatModificationMeter<int> ownerDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> ownerHealth = new(timeline, 100, 0, 100, ownerDefense, new ModifierGroupCounter());
        Combatant<int> owner = new(ownerHealth, speeds, 10, new Rational<long>(-6), new Rational<long>(6), PriorityRank.PlayerKO, PriorityRank.PlayerDeath) { CanBeKilled = true };
        StatModificationMeter<int> targetDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> targetHealth = new(timeline, 100, 0, 100, targetDefense, new ModifierGroupCounter());
        Combatant<int> target = new(targetHealth, speeds, 10, new Rational<long>(-6), new Rational<long>(6), PriorityRank.EnemyKO, PriorityRank.EnemyDeath);
        //Both would be on from 1 to 31
        StatusCard<int> silence = new(target, StatusEffects.Silence, owner, 1, 30, PriorityRank.StatusEffectStart, PriorityRank.StatusEffectEnd, timeline);
        timeline.AddEvent(silence);
        TempInstantChange<int, Rational<long>> buff = StatChange.Create(target, CombatStats.Defense, new Rational<long>(1), 1, 30, PriorityRank.MeterChangePhaseStart, PriorityRank.MeterChangePhaseEnd);
        timeline.AddEvent(buff);
        owner.EndWhenDown(silence);
        owner.EndWhenDown(buff);
        Card<int, string> cloneAt = new(3, timeline, PriorityRank.None);
        timeline.AddEvent(cloneAt);
        MostRecentEventHolder<int> reached = new();
        cloneAt.Occurring += reached.OnTrigger;
        while (reached.MostRecentEvent is null)
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }

        CloneContext context = new();
        timeline.Clone(context);
        Combatant<int> ownerClone = (Combatant<int>)context.GetOrClone<AbstractCombatant<int>>(owner);
        Combatant<int> targetClone = (Combatant<int>)context.GetOrClone<AbstractCombatant<int>>(target);
        context.GetOrClone(reached);
        timeline.RewireAllEvents(context);
        Assert.True(context.TryGet(targetDefense, out StatModificationMeter<int> targetDefenseClone));
        Assert.True(context.TryGet(silence, out StatusCard<int> silenceClone));
        Assert.True(context.TryGet(buff, out TempInstantChange<int, Rational<long>> buffClone));
        Assert.Same(silenceClone, Assert.Single(ownerClone.StatusesEndingWhenDown));
        Assert.Same(buffClone, Assert.Single(ownerClone.StatChangesEndingWhenDown));

        Assert.True(ownerClone.Kill());

        Assert.False(targetClone.HasStatus(StatusEffects.Silence));
        Assert.Equal(new Rational<long>(0), targetDefenseClone.CurrentValue);
        Assert.True(target.HasStatus(StatusEffects.Silence));
        Assert.Equal(new Rational<long>(1), targetDefense.CurrentValue);
        Assert.Same(silence, Assert.Single(owner.StatusesEndingWhenDown));
    }
}
