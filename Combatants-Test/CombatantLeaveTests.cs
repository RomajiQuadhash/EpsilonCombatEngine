using Combatants;
using CoreMetrics;
using Meters;
using Rationalz;
using Timeline;
using Timeline.OkazoOptionalProperties;
namespace Combatants_Test;

/// <summary>
/// Tests for a combatant leaving the fight (Leave): everything of it ending, nothing happening to it afterwards, and nothing of it being handed to anyone else.
/// </summary>
/// <remarks>Claude written, Romaji approved</remarks>
public class CombatantLeaveTests
{
    [Fact(DisplayName = "A combatant that leaves has its turn dropped, stops what it was dealing, ends what it was keeping up, loses its statuses, and stops being hurt")]
    public void LeavingEndsEverythingOfIt()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        StatModificationMeter<int> leaverDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> leaverHealth = new(timeline, 500, 0, 1000, leaverDefense, new ModifierGroupCounter());
        //The faster of the two, so while it counts the other one's delays are doubled
        Combatant<int> leaver = new(leaverHealth, speeds, 20, new Rational<long>(-6), new Rational<long>(6)) { IsPlayerControlled = true };
        StatModificationMeter<int> otherDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> otherHealth = new(timeline, 500, 0, 1000, otherDefense, new ModifierGroupCounter());
        Combatant<int> other = new(otherHealth, speeds, 10, new Rational<long>(-6), new Rational<long>(6));
        //Its turn at 8
        timeline.AddEvent(leaver.CreateTurn(0, 0, 8, PriorityRank.None, out TurnRetimeCard<int> retime));
        timeline.AddEvent(retime);
        int turnsStarted = 0;
        leaver.TurnStarted += _ => turnsStarted++;
        //It deals 10 health every 5 to the other from 1, for 40
        timeline.AddEvent(leaver.CreateDamagePhase(otherHealth, new ModInstance<int, int>(100, 5), 1, 40, PriorityRank.DamagePhaseStart, PriorityRank.DamagePhaseEnd));
        //The other deals the same to it
        timeline.AddEvent(other.CreateDamagePhase(leaverHealth, new ModInstance<int, int>(100, 5), 1, 40, PriorityRank.DamagePhaseStart, PriorityRank.DamagePhaseEnd));
        //It is Cursed by the other, and it keeps the other Silenced for as long as it stays up
        timeline.AddEvent(new StatusCard<int>(leaver, StatusEffects.Cursed, other, 2, 100, PriorityRank.StatusEffectStart, PriorityRank.StatusEffectEnd, timeline));
        StatusCard<int> silence = new(other, StatusEffects.Silence, leaver, 2, 100, PriorityRank.StatusEffectStart, PriorityRank.StatusEffectEnd, timeline);
        timeline.AddEvent(silence);
        leaver.EndWhenDown(silence);
        Card<int, string> atSix = new(6, timeline, PriorityRank.None);
        timeline.AddEvent(atSix);
        Card<int, string> longAfter = new(60, timeline, PriorityRank.None);
        timeline.AddEvent(longAfter);
        MostRecentEventHolder<int> reached = new();
        atSix.Occurring += reached.OnTrigger;
        longAfter.Occurring += reached.OnTrigger;

        while (!ReferenceEquals(reached.MostRecentEvent, atSix))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        //One tick each way so far
        Assert.Equal(490, leaverHealth.CurrentValue);
        Assert.Equal(490, otherHealth.CurrentValue);
        Assert.True(leaver.HasStatus(StatusEffects.Cursed));
        Assert.True(other.HasStatus(StatusEffects.Silence));
        Assert.Equal(new Rational<long>(2), other.Speed.DelayMultiplier);

        Assert.True(leaver.Leave());

        Assert.True(leaver.HasLeft);
        Assert.False(leaver.IsActive);
        Assert.True(leaver.IsOtherwiseIncapacitated);
        Assert.False(leaver.IsKOd);
        Assert.Null(leaver.TurnCard);
        Assert.Null(leaver.TurnRetime);
        Assert.Null(leaver.PendingKnockOut);
        Assert.Empty(leaver.Dealing);
        Assert.Empty(leaver.StatusEffects);
        Assert.False(other.HasStatus(StatusEffects.Silence));
        //The other is the fastest of those still taking part
        Assert.Equal(new Rational<long>(1), other.Speed.DelayMultiplier);
        //Leaving twice changes nothing
        Assert.False(leaver.Leave());

        while (!ReferenceEquals(reached.MostRecentEvent, longAfter))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        Assert.Equal(0, turnsStarted);
        //Neither was hurt any more: what it was dealing ended, and time no longer moves its own health
        Assert.Equal(490, otherHealth.CurrentValue);
        Assert.Equal(490, leaverHealth.CurrentValue);
        //Nothing of it went to the other
        Assert.Empty(other.StatusEffects);
    }
    [Fact(DisplayName = "Nothing happens to a combatant that has left: it can't be knocked out, killed or revived, takes no turns, and ignores status effects aimed at it")]
    public void NothingHappensToOneThatHasLeft()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        StatModificationMeter<int> defense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> health = new(timeline, 80, 0, 100, defense, new ModifierGroupCounter());
        Combatant<int> combatant = new(health, speeds, 10, new Rational<long>(-6), new Rational<long>(6)) { CanBeKilled = true };
        //Paused from 2, which was put on the timeline before it left
        timeline.AddEvent(new StatusCard<int>(combatant, StatusEffects.Paused, null, 2, 10, PriorityRank.StatusEffectStart, PriorityRank.StatusEffectEnd, timeline));
        Card<int, string> after = new(5, timeline, PriorityRank.None);
        timeline.AddEvent(after);
        MostRecentEventHolder<int> reached = new();
        after.Occurring += reached.OnTrigger;

        combatant.Leave();

        Assert.False(combatant.KnockOut());
        Assert.False(combatant.Kill());
        Assert.False(combatant.Revive(50));
        Assert.Throws<InvalidOperationException>(() => combatant.CreateTurn(0, 0, 5, PriorityRank.None, out _));
        Assert.Equal(CombatantState.Up, combatant.State);
        Assert.DoesNotContain(timeline.PossibleEvents, e => e is CombatantStateCard<int>);
        while (reached.MostRecentEvent is null)
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        Assert.False(combatant.HasStatus(StatusEffects.Paused));
    }
    [Fact(DisplayName = "A combatant that is knocked out can leave, and can't be revived afterwards by a revive card that was already on the timeline")]
    public void KnockedOutCombatantCanLeave()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        StatModificationMeter<int> defense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> health = new(timeline, 80, 0, 100, defense, new ModifierGroupCounter());
        Combatant<int> combatant = new(health, speeds, 10, new Rational<long>(-6), new Rational<long>(6));
        combatant.KnockOut();
        timeline.AddEvent(combatant.CreateReviveCard(3, 50));
        Card<int, string> after = new(5, timeline, PriorityRank.None);
        timeline.AddEvent(after);
        MostRecentEventHolder<int> reached = new();
        after.Occurring += reached.OnTrigger;

        Assert.True(combatant.Leave());

        while (reached.MostRecentEvent is null)
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        Assert.True(combatant.IsKOd);
        Assert.True(combatant.HasLeft);
        Assert.False(combatant.IsOtherwiseIncapacitated);
    }
    [Fact(DisplayName = "The clone of a combatant that has left has left too")]
    public void CloneHasLeftToo()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        StatModificationMeter<int> defense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> health = new(timeline, 80, 0, 100, defense, new ModifierGroupCounter());
        Combatant<int> combatant = new(health, speeds, 10, new Rational<long>(-6), new Rational<long>(6));
        combatant.Leave();

        CloneContext context = new();
        timeline.Clone(context);
        Combatant<int> clone = (Combatant<int>)context.GetOrClone<AbstractCombatant<int>>(combatant);
        timeline.RewireAllEvents(context);

        Assert.True(clone.HasLeft);
        Assert.False(clone.IsActive);
        Assert.False(clone.Leave());
    }
}
