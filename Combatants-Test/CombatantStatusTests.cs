using Combatants;
using Meters;
using Rationalz;
using Timeline;
using Timeline.OkazoOptionalProperties;
namespace Combatants_Test;

/// <summary>
/// Tests for the status effects on a Combatant: getting one from a status effect event and losing it when that event comes to remove it,
/// being immune to one it already has, and what each status does to the combatant.
/// </summary>
/// <remarks>Claude written, Romaji approved</remarks>
public class CombatantStatusTests
{
    [Fact(DisplayName = "A combatant has a status from when its event applies until that event removes it, and says who owns it and which event it was")]
    public void StatusComesAndGoesWithItsEvent()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        StatModificationMeter<int> defense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> health = new(timeline, 100, 0, 100, defense, new ModifierGroupCounter());
        Combatant<int> combatant = new(health, speeds, 10, new Rational<long>(-6), new Rational<long>(6)) { IsPlayerControlled = true };
        StatModificationMeter<int> ownerDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> ownerHealth = new(timeline, 100, 0, 100, ownerDefense, new ModifierGroupCounter());
        Combatant<int> owner = new(ownerHealth, speeds, 10, new Rational<long>(-6), new Rational<long>(6));
        //On from 2 to 7
        StatusCard<int> silence = new(combatant, StatusEffects.Silence, owner, 2, 5, PriorityRank.StatusEffectStart, PriorityRank.StatusEffectEnd, timeline);
        timeline.AddEvent(silence);
        Card<int, string> before = new(1, timeline, PriorityRank.None);
        timeline.AddEvent(before);
        Card<int, string> during = new(4, timeline, PriorityRank.None);
        timeline.AddEvent(during);
        Card<int, string> after = new(8, timeline, PriorityRank.None);
        timeline.AddEvent(after);
        MostRecentEventHolder<int> reached = new();
        before.Occurring += reached.OnTrigger;
        during.Occurring += reached.OnTrigger;
        after.Occurring += reached.OnTrigger;

        while (!ReferenceEquals(reached.MostRecentEvent, before))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        Assert.False(combatant.HasStatus(StatusEffects.Silence));
        Assert.Empty(combatant.StatusEffects);
        Assert.Null(combatant.StatusEventFor(StatusEffects.Silence));

        while (!ReferenceEquals(reached.MostRecentEvent, during))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        Assert.True(combatant.HasStatus(StatusEffects.Silence));
        Assert.Same(owner, combatant.StatusEffects[StatusEffects.Silence]);
        Assert.Same(silence, combatant.StatusEventFor(StatusEffects.Silence));
        Assert.Empty(owner.StatusEffects);

        while (!ReferenceEquals(reached.MostRecentEvent, after))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        Assert.False(combatant.HasStatus(StatusEffects.Silence));
        Assert.Empty(combatant.StatusEffects);
    }
    [Fact(DisplayName = "A combatant that already has a status doesn't get it again: the second event is cancelled, and the status stays until the first event removes it")]
    public void ImmuneToAStatusItAlreadyHas()
    {
        Timeline<int> timeline = new();
        StatModificationMeter<int> defense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> health = new(timeline, 100, 0, 100, defense, new ModifierGroupCounter());
        Combatant<int> combatant = new(health, new MaxStatAggregator<int, SpeedMeter<int>>(), 10, new Rational<long>(-6), new Rational<long>(6)) { IsPlayerControlled = true };
        //The first is on from 1 to 11. The second, from the same owner, would have been on from 2 to 5
        StatusCard<int> first = new(combatant, StatusEffects.Silence, combatant, 1, 10, PriorityRank.StatusEffectStart, PriorityRank.StatusEffectEnd, timeline);
        timeline.AddEvent(first);
        StatusCard<int> second = new(combatant, StatusEffects.Silence, combatant, 2, 3, PriorityRank.StatusEffectStart, PriorityRank.StatusEffectEnd, timeline);
        timeline.AddEvent(second);
        Card<int, string> afterSecondApplied = new(3, timeline, PriorityRank.None);
        timeline.AddEvent(afterSecondApplied);
        Card<int, string> afterSecondWouldEnd = new(6, timeline, PriorityRank.None);
        timeline.AddEvent(afterSecondWouldEnd);
        Card<int, string> afterFirstEnds = new(12, timeline, PriorityRank.None);
        timeline.AddEvent(afterFirstEnds);
        MostRecentEventHolder<int> reached = new();
        afterSecondApplied.Occurring += reached.OnTrigger;
        afterSecondWouldEnd.Occurring += reached.OnTrigger;
        afterFirstEnds.Occurring += reached.OnTrigger;

        while (!ReferenceEquals(reached.MostRecentEvent, afterSecondApplied))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        Assert.True(second.IsCancelled);
        Assert.True(second.IsFinished);
        Assert.False(first.IsCancelled);
        Assert.True(combatant.HasStatus(StatusEffects.Silence));
        Assert.Same(first, combatant.StatusEventFor(StatusEffects.Silence));

        while (!ReferenceEquals(reached.MostRecentEvent, afterSecondWouldEnd))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        Assert.True(combatant.HasStatus(StatusEffects.Silence));

        while (!ReferenceEquals(reached.MostRecentEvent, afterFirstEnds))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        Assert.False(combatant.HasStatus(StatusEffects.Silence));
    }
    [Fact(DisplayName = "Once a status has been removed, the combatant can get it again from a new event")]
    public void StatusCanBeAppliedAgainAfterItEnds()
    {
        Timeline<int> timeline = new();
        StatModificationMeter<int> defense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> health = new(timeline, 100, 0, 100, defense, new ModifierGroupCounter());
        Combatant<int> combatant = new(health, new MaxStatAggregator<int, SpeedMeter<int>>(), 10, new Rational<long>(-6), new Rational<long>(6)) { IsPlayerControlled = true };
        //On from 1 to 3, and then again from 5 to 9
        timeline.AddEvent(new StatusCard<int>(combatant, StatusEffects.Sleep, null, 1, 2, PriorityRank.StatusEffectStart, PriorityRank.StatusEffectEnd, timeline));
        StatusCard<int> again = new(combatant, StatusEffects.Sleep, null, 5, 4, PriorityRank.StatusEffectStart, PriorityRank.StatusEffectEnd, timeline);
        timeline.AddEvent(again);
        Card<int, string> between = new(4, timeline, PriorityRank.None);
        timeline.AddEvent(between);
        Card<int, string> duringSecond = new(7, timeline, PriorityRank.None);
        timeline.AddEvent(duringSecond);
        MostRecentEventHolder<int> reached = new();
        between.Occurring += reached.OnTrigger;
        duringSecond.Occurring += reached.OnTrigger;

        while (!ReferenceEquals(reached.MostRecentEvent, between))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        Assert.False(combatant.HasStatus(StatusEffects.Sleep));
        Assert.False(combatant.IsOtherwiseIncapacitated);

        while (!ReferenceEquals(reached.MostRecentEvent, duringSecond))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        Assert.True(combatant.HasStatus(StatusEffects.Sleep));
        Assert.False(again.IsCancelled);
        Assert.Null(combatant.StatusEffects[StatusEffects.Sleep]);
        //Asleep counts as unable to act without being knocked out or dead, so it isn't active
        Assert.True(combatant.IsOtherwiseIncapacitated);
        Assert.False(combatant.IsActive);
    }
    [Fact(DisplayName = "Whoever owns a status can change when it ends, through the event the combatant gives for it")]
    public void OwnerCanChangeWhenAStatusEnds()
    {
        Timeline<int> timeline = new();
        StatModificationMeter<int> defense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> health = new(timeline, 100, 0, 100, defense, new ModifierGroupCounter());
        Combatant<int> combatant = new(health, new MaxStatAggregator<int, SpeedMeter<int>>(), 10, new Rational<long>(-6), new Rational<long>(6)) { IsPlayerControlled = true };
        //Would be on from 1 to 21
        timeline.AddEvent(new StatusCard<int>(combatant, StatusEffects.Silence, combatant, 1, 20, PriorityRank.StatusEffectStart, PriorityRank.StatusEffectEnd, timeline));
        Card<int, string> changeAt = new(3, timeline, PriorityRank.None);
        timeline.AddEvent(changeAt);
        Card<int, string> afterNewEnd = new(6, timeline, PriorityRank.None);
        timeline.AddEvent(afterNewEnd);
        MostRecentEventHolder<int> reached = new();
        changeAt.Occurring += reached.OnTrigger;
        afterNewEnd.Occurring += reached.OnTrigger;
        while (!ReferenceEquals(reached.MostRecentEvent, changeAt))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }

        //Now it ends at 5
        StatusCard<int> statusEvent = Assert.IsType<StatusCard<int>>(combatant.StatusEventFor(StatusEffects.Silence));
        statusEvent.TimeToEvent = 2;

        while (!ReferenceEquals(reached.MostRecentEvent, afterNewEnd))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        Assert.False(combatant.HasStatus(StatusEffects.Silence));
        Assert.True(statusEvent.IsFinished);
    }
    [Fact(DisplayName = "While a combatant is Intangible, damage over time stops counting and healing carries on")]
    public void IntangibleStopsDamageAndNotHealing()
    {
        Timeline<int> timeline = new();
        StatModificationMeter<int> defense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> health = new(timeline, 50, 0, 100, defense, new ModifierGroupCounter());
        Combatant<int> combatant = new(health, new MaxStatAggregator<int, SpeedMeter<int>>(), 10, new Rational<long>(-6), new Rational<long>(6)) { IsPlayerControlled = true };
        //Damage of 10 a tick and healing of 5 a tick, so 5 down every 5
        health.AddDamage(new ModInstance<int, int>(100, 5));
        health.Add(new ModInstance<int, int>(5, 5));
        //Intangible from 3 to 10
        timeline.AddEvent(new StatusCard<int>(combatant, StatusEffects.Intangible, null, 3, 7, PriorityRank.StatusEffectStart, PriorityRank.StatusEffectEnd, timeline));
        Card<int, string> during = new(9, timeline, PriorityRank.None);
        timeline.AddEvent(during);
        Card<int, string> justAfter = new(11, timeline, PriorityRank.None);
        timeline.AddEvent(justAfter);
        Card<int, string> after = new(16, timeline, PriorityRank.None);
        timeline.AddEvent(after);
        MostRecentEventHolder<int> reached = new();
        during.Occurring += reached.OnTrigger;
        justAfter.Occurring += reached.OnTrigger;
        after.Occurring += reached.OnTrigger;

        while (!ReferenceEquals(reached.MostRecentEvent, during))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        //The tick at 5 took 3 for the time before and gave 2 for the healing after, so 1 down
        Assert.True(health.IsIntangible);
        Assert.False(health.IsPaused);
        Assert.Equal(49, combatant.Health);

        while (!ReferenceEquals(reached.MostRecentEvent, justAfter))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        //A tick of healing alone at 10
        Assert.False(health.IsIntangible);
        Assert.Equal(54, combatant.Health);

        while (!ReferenceEquals(reached.MostRecentEvent, after))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        //Back to 5 down every 5, counting from when it ended
        Assert.Equal(49, combatant.Health);
    }
    [Fact(DisplayName = "While a combatant is Cursed its health can't be healed, and it can again once that ends")]
    public void CursedStopsHealing()
    {
        Timeline<int> timeline = new();
        StatModificationMeter<int> defense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> health = new(timeline, 50, 0, 100, defense, new ModifierGroupCounter());
        Combatant<int> combatant = new(health, new MaxStatAggregator<int, SpeedMeter<int>>(), 10, new Rational<long>(-6), new Rational<long>(6));
        health.Add(new ModInstance<int, int>(5, 5)); //Healing of 5 a tick
        //Cursed from 5 to 15
        timeline.AddEvent(new StatusCard<int>(combatant, StatusEffects.Cursed, null, 5, 10, PriorityRank.StatusEffectStart, PriorityRank.StatusEffectEnd, timeline));
        Card<int, string> during = new(14, timeline, PriorityRank.None);
        timeline.AddEvent(during);
        Card<int, string> after = new(21, timeline, PriorityRank.None);
        timeline.AddEvent(after);
        MostRecentEventHolder<int> reached = new();
        during.Occurring += reached.OnTrigger;
        after.Occurring += reached.OnTrigger;

        while (!ReferenceEquals(reached.MostRecentEvent, during))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        //Only the tick at 5, from before
        Assert.True(health.IsCursed);
        Assert.Equal(55, combatant.Health);
        Assert.Equal(0, health.ApplyInstantHealing(10));

        while (!ReferenceEquals(reached.MostRecentEvent, after))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        //Healing again from 15, so a tick at 20
        Assert.False(health.IsCursed);
        Assert.Equal(60, combatant.Health);
    }
    [Fact(DisplayName = "A dead combatant takes no notice of a status effect event")]
    public void DeadCombatantGetsNoStatus()
    {
        Timeline<int> timeline = new();
        StatModificationMeter<int> defense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> health = new(timeline, 100, 0, 100, defense, new ModifierGroupCounter());
        Combatant<int> combatant = new(health, new MaxStatAggregator<int, SpeedMeter<int>>(), 10, new Rational<long>(-6), new Rational<long>(6)) { IsPlayerControlled = true, CanBeKilled = true };
        timeline.AddEvent(new StatusCard<int>(combatant, StatusEffects.Silence, null, 1, 20, PriorityRank.StatusEffectStart, PriorityRank.StatusEffectEnd, timeline));
        Card<int, string> during = new(3, timeline, PriorityRank.None);
        timeline.AddEvent(during);
        MostRecentEventHolder<int> reached = new();
        during.Occurring += reached.OnTrigger;
        Assert.True(combatant.Kill());

        while (reached.MostRecentEvent is null)
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        Assert.False(combatant.HasStatus(StatusEffects.Silence));
    }
    [Fact(DisplayName = "A knocked out combatant keeps its statuses, and reviving it clears them all and cancels their events, so it can get them afresh")]
    public void ReviveClearsStatuses()
    {
        Timeline<int> timeline = new();
        StatModificationMeter<int> defense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> health = new(timeline, 100, 0, 100, defense, new ModifierGroupCounter());
        Combatant<int> combatant = new(health, new MaxStatAggregator<int, SpeedMeter<int>>(), 10, new Rational<long>(-6), new Rational<long>(6)) { IsPlayerControlled = true };
        //Both would be on from 1 to 31
        StatusCard<int> silence = new(combatant, StatusEffects.Silence, null, 1, 30, PriorityRank.StatusEffectStart, PriorityRank.StatusEffectEnd, timeline);
        timeline.AddEvent(silence);
        StatusCard<int> intangible = new(combatant, StatusEffects.Intangible, null, 1, 30, PriorityRank.StatusEffectStart, PriorityRank.StatusEffectEnd, timeline);
        timeline.AddEvent(intangible);
        Card<int, string> knockOutAt = new(3, timeline, PriorityRank.None);
        timeline.AddEvent(knockOutAt);
        Card<int, string> reviveAt = new(5, timeline, PriorityRank.None);
        timeline.AddEvent(reviveAt);
        Card<int, string> longAfter = new(40, timeline, PriorityRank.None);
        timeline.AddEvent(longAfter);
        MostRecentEventHolder<int> reached = new();
        knockOutAt.Occurring += reached.OnTrigger;
        reviveAt.Occurring += reached.OnTrigger;
        longAfter.Occurring += reached.OnTrigger;
        while (!ReferenceEquals(reached.MostRecentEvent, knockOutAt))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        //Not instant damage, which an Intangible combatant can't be dealt. Taking the health away directly still knocks it out.
        health.AddInstantChange(-100);
        while (!ReferenceEquals(reached.MostRecentEvent, reviveAt))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        Assert.True(combatant.IsKOd);
        Assert.True(combatant.HasStatus(StatusEffects.Silence));
        Assert.True(combatant.HasStatus(StatusEffects.Intangible));

        Assert.True(combatant.Revive(60));

        Assert.Empty(combatant.StatusEffects);
        Assert.True(silence.IsCancelled);
        Assert.True(intangible.IsCancelled);
        Assert.False(health.IsIntangible);
        Assert.False(health.IsPaused);
        Assert.Equal(60, combatant.Health);

        //It isn't immune to what was cleared: on from 6 to 26
        StatusCard<int> silenceAgain = new(combatant, StatusEffects.Silence, null, 1, 20, PriorityRank.StatusEffectStart, PriorityRank.StatusEffectEnd, timeline);
        timeline.AddEvent(silenceAgain);
        Card<int, string> duringSecond = new(3, timeline, PriorityRank.None);
        timeline.AddEvent(duringSecond);
        duringSecond.Occurring += reached.OnTrigger;
        while (!ReferenceEquals(reached.MostRecentEvent, duringSecond))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        Assert.True(combatant.HasStatus(StatusEffects.Silence));
        Assert.False(silenceAgain.IsCancelled);
        Assert.Same(silenceAgain, combatant.StatusEventFor(StatusEffects.Silence));

        while (!ReferenceEquals(reached.MostRecentEvent, longAfter))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        Assert.Empty(combatant.StatusEffects);
        Assert.True(silence.IsFinished);
    }
    [Fact(DisplayName = "A status that another combatant takes over names the new owner, and the first owner's event no longer removes it, even if the first owner goes down")]
    public void TakenOverStatusIsNoLongerItsFirstOwners()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        StatModificationMeter<int> defense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> health = new(timeline, 100, 0, 100, defense, new ModifierGroupCounter());
        Combatant<int> combatant = new(health, speeds, 10, new Rational<long>(-6), new Rational<long>(6));
        StatModificationMeter<int> firstDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> firstHealth = new(timeline, 100, 0, 100, firstDefense, new ModifierGroupCounter());
        Combatant<int> firstOwner = new(firstHealth, speeds, 10, new Rational<long>(-6), new Rational<long>(6));
        StatModificationMeter<int> secondDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> secondHealth = new(timeline, 100, 0, 100, secondDefense, new ModifierGroupCounter());
        Combatant<int> secondOwner = new(secondHealth, speeds, 10, new Rational<long>(-6), new Rational<long>(6));
        //Would be on from 1 to 11, and sooner if its owner goes down
        StatusCard<int> silence = new(combatant, StatusEffects.Silence, firstOwner, 1, 10, PriorityRank.StatusEffectStart, PriorityRank.StatusEffectEnd, timeline);
        timeline.AddEvent(silence);
        firstOwner.EndWhenDown(silence);
        Card<int, string> takeOverAt = new(3, timeline, PriorityRank.None);
        timeline.AddEvent(takeOverAt);
        Card<int, string> afterKnockOut = new(6, timeline, PriorityRank.None);
        timeline.AddEvent(afterKnockOut);
        Card<int, string> longAfter = new(20, timeline, PriorityRank.None);
        timeline.AddEvent(longAfter);
        MostRecentEventHolder<int> reached = new();
        takeOverAt.Occurring += reached.OnTrigger;
        afterKnockOut.Occurring += reached.OnTrigger;
        longAfter.Occurring += reached.OnTrigger;
        while (!ReferenceEquals(reached.MostRecentEvent, takeOverAt))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        Assert.False(combatant.TakeOverStatus(StatusEffects.Sleep, secondOwner)); //It doesn't have that one

        Assert.True(combatant.TakeOverStatus(StatusEffects.Silence, secondOwner));

        Assert.Same(secondOwner, combatant.StatusEffects[StatusEffects.Silence]);
        firstHealth.ApplyInstantDamage(new Rational<long>(10000));
        while (!ReferenceEquals(reached.MostRecentEvent, afterKnockOut))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        Assert.True(firstOwner.IsKOd);
        Assert.True(combatant.HasStatus(StatusEffects.Silence));

        while (!ReferenceEquals(reached.MostRecentEvent, longAfter))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        //Past when the first owner's event would have removed it
        Assert.True(combatant.HasStatus(StatusEffects.Silence));
        Assert.Same(secondOwner, combatant.StatusEffects[StatusEffects.Silence]);
    }
    [Fact(DisplayName = "The new owner of a status it took over can put its own event on the timeline, which doesn't apply the status again and removes it when its time comes")]
    public void NewOwnersEventEndsATakenOverStatus()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        StatModificationMeter<int> defense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> health = new(timeline, 100, 0, 100, defense, new ModifierGroupCounter());
        Combatant<int> combatant = new(health, speeds, 10, new Rational<long>(-6), new Rational<long>(6));
        StatModificationMeter<int> firstDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> firstHealth = new(timeline, 100, 0, 100, firstDefense, new ModifierGroupCounter());
        Combatant<int> firstOwner = new(firstHealth, speeds, 10, new Rational<long>(-6), new Rational<long>(6));
        StatModificationMeter<int> secondDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> secondHealth = new(timeline, 100, 0, 100, secondDefense, new ModifierGroupCounter());
        Combatant<int> secondOwner = new(secondHealth, speeds, 10, new Rational<long>(-6), new Rational<long>(6));
        //Would be on from 1 to 11
        StatusCard<int> silence = new(combatant, StatusEffects.Silence, firstOwner, 1, 10, PriorityRank.StatusEffectStart, PriorityRank.StatusEffectEnd, timeline);
        timeline.AddEvent(silence);
        Card<int, string> takeOverAt = new(3, timeline, PriorityRank.None);
        timeline.AddEvent(takeOverAt);
        Card<int, string> pastTheFirstEnd = new(15, timeline, PriorityRank.None);
        timeline.AddEvent(pastTheFirstEnd);
        Card<int, string> pastTheSecondEnd = new(30, timeline, PriorityRank.None);
        timeline.AddEvent(pastTheSecondEnd);
        MostRecentEventHolder<int> reached = new();
        takeOverAt.Occurring += reached.OnTrigger;
        pastTheFirstEnd.Occurring += reached.OnTrigger;
        pastTheSecondEnd.Occurring += reached.OnTrigger;
        while (!ReferenceEquals(reached.MostRecentEvent, takeOverAt))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }

        Assert.True(combatant.TakeOverStatus(StatusEffects.Silence, secondOwner));
        //Takes effect at 4 and runs to 24
        StatusCard<int> secondOwners = new(combatant, StatusEffects.Silence, secondOwner, 1, 20, PriorityRank.StatusEffectStart, PriorityRank.StatusEffectEnd, timeline);
        timeline.AddEvent(secondOwners);

        while (!ReferenceEquals(reached.MostRecentEvent, pastTheFirstEnd))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        //The new owner's event was kept, as the one that will remove the status, and the first owner's is out of the picture
        Assert.True(combatant.HasStatus(StatusEffects.Silence));
        Assert.False(secondOwners.IsCancelled);
        Assert.Same(secondOwners, combatant.StatusEventFor(StatusEffects.Silence));
        Assert.True(silence.IsCancelled);

        while (!ReferenceEquals(reached.MostRecentEvent, pastTheSecondEnd))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        Assert.False(combatant.HasStatus(StatusEffects.Silence));
        Assert.True(secondOwners.IsFinished);
    }
    [Fact(DisplayName = "Only the combatant that owns a status can end it at once, and doing so cancels the event that was going to remove it")]
    public void OnlyTheOwnerEndsAStatusAtOnce()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        StatModificationMeter<int> defense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> health = new(timeline, 100, 0, 100, defense, new ModifierGroupCounter());
        Combatant<int> combatant = new(health, speeds, 10, new Rational<long>(-6), new Rational<long>(6));
        StatModificationMeter<int> firstDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> firstHealth = new(timeline, 100, 0, 100, firstDefense, new ModifierGroupCounter());
        Combatant<int> firstOwner = new(firstHealth, speeds, 10, new Rational<long>(-6), new Rational<long>(6));
        StatModificationMeter<int> secondDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> secondHealth = new(timeline, 100, 0, 100, secondDefense, new ModifierGroupCounter());
        Combatant<int> secondOwner = new(secondHealth, speeds, 10, new Rational<long>(-6), new Rational<long>(6));
        //Would be on from 1 to 31
        StatusCard<int> silence = new(combatant, StatusEffects.Silence, firstOwner, 1, 30, PriorityRank.StatusEffectStart, PriorityRank.StatusEffectEnd, timeline);
        timeline.AddEvent(silence);
        Card<int, string> whileOn = new(3, timeline, PriorityRank.None);
        timeline.AddEvent(whileOn);
        MostRecentEventHolder<int> reached = new();
        whileOn.Occurring += reached.OnTrigger;
        while (reached.MostRecentEvent is null)
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        Assert.True(combatant.TakeOverStatus(StatusEffects.Silence, secondOwner));

        Assert.False(combatant.EndStatus(StatusEffects.Silence, firstOwner));
        Assert.False(combatant.EndStatus(StatusEffects.Silence, null));
        Assert.False(combatant.EndStatus(StatusEffects.Sleep, secondOwner));
        Assert.True(combatant.HasStatus(StatusEffects.Silence));

        Assert.True(combatant.EndStatus(StatusEffects.Silence, secondOwner));

        Assert.False(combatant.HasStatus(StatusEffects.Silence));
        Assert.Null(combatant.StatusEventFor(StatusEffects.Silence));
        Assert.True(silence.IsCancelled);
    }
    [Fact(DisplayName = "A combatant is exactly one of active, otherwise incapacitated, knocked out and dead: Paused or asleep is incapacitated, Unaware is still active, and being knocked out or dead comes first")]
    public void ExactlyOneOfTheFourStates()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        StatModificationMeter<int> defense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> health = new(timeline, 100, 0, 100, defense, new ModifierGroupCounter());
        Combatant<int> combatant = new(health, speeds, 10, new Rational<long>(-6), new Rational<long>(6)) { CanBeKilled = true };
        //Unaware from 1 to 3, asleep from 5 to 7, and Paused from 9 on
        timeline.AddEvent(new StatusCard<int>(combatant, StatusEffects.Unaware, null, 1, 2, PriorityRank.StatusEffectStart, PriorityRank.StatusEffectEnd, timeline));
        timeline.AddEvent(new StatusCard<int>(combatant, StatusEffects.Sleep, null, 5, 2, PriorityRank.StatusEffectStart, PriorityRank.StatusEffectEnd, timeline));
        timeline.AddEvent(new StatusCard<int>(combatant, StatusEffects.Paused, null, 9, 50, PriorityRank.StatusEffectStart, PriorityRank.StatusEffectEnd, timeline));
        Card<int, string> whileUnaware = new(2, timeline, PriorityRank.None);
        timeline.AddEvent(whileUnaware);
        Card<int, string> whileAsleep = new(6, timeline, PriorityRank.None);
        timeline.AddEvent(whileAsleep);
        Card<int, string> inBetween = new(8, timeline, PriorityRank.None);
        timeline.AddEvent(inBetween);
        Card<int, string> whilePaused = new(10, timeline, PriorityRank.None);
        timeline.AddEvent(whilePaused);
        Card<int, string> afterKnockOut = new(12, timeline, PriorityRank.None);
        timeline.AddEvent(afterKnockOut);
        MostRecentEventHolder<int> reached = new();
        whileUnaware.Occurring += reached.OnTrigger;
        whileAsleep.Occurring += reached.OnTrigger;
        inBetween.Occurring += reached.OnTrigger;
        whilePaused.Occurring += reached.OnTrigger;
        afterKnockOut.Occurring += reached.OnTrigger;
        Assert.Equal((true, false, false, false), (combatant.IsActive, combatant.IsOtherwiseIncapacitated, combatant.IsKOd, combatant.IsDead));

        while (!ReferenceEquals(reached.MostRecentEvent, whileUnaware))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        //Still doing what it was doing. It only can't start anything new
        Assert.Equal((true, false, false, false), (combatant.IsActive, combatant.IsOtherwiseIncapacitated, combatant.IsKOd, combatant.IsDead));

        while (!ReferenceEquals(reached.MostRecentEvent, whileAsleep))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        Assert.Equal((false, true, false, false), (combatant.IsActive, combatant.IsOtherwiseIncapacitated, combatant.IsKOd, combatant.IsDead));

        while (!ReferenceEquals(reached.MostRecentEvent, inBetween))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        Assert.Equal((true, false, false, false), (combatant.IsActive, combatant.IsOtherwiseIncapacitated, combatant.IsKOd, combatant.IsDead));

        while (!ReferenceEquals(reached.MostRecentEvent, whilePaused))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        Assert.Equal((false, true, false, false), (combatant.IsActive, combatant.IsOtherwiseIncapacitated, combatant.IsKOd, combatant.IsDead));

        health.ApplyInstantDamage(new Rational<long>(10000));
        while (!ReferenceEquals(reached.MostRecentEvent, afterKnockOut))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        //It still has Paused, but knocked out is what it is
        Assert.True(combatant.HasStatus(StatusEffects.Paused));
        Assert.Equal((false, false, true, false), (combatant.IsActive, combatant.IsOtherwiseIncapacitated, combatant.IsKOd, combatant.IsDead));

        Assert.True(combatant.Kill());
        Assert.Equal((false, false, false, true), (combatant.IsActive, combatant.IsOtherwiseIncapacitated, combatant.IsKOd, combatant.IsDead));
    }
}
