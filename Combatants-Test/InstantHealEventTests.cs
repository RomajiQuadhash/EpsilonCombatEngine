using Combatants;
using CoreMetrics;
using Meters;
using Rationalz;
using Timeline;
using Timeline.OkazoOptionalProperties;
namespace Combatants_Test;

/// <summary>
/// Tests for InstantHealEvent, the event that heals a health meter all at once at a set time.
/// </summary>
/// <remarks>Claude written, Romaji approved</remarks>
public class InstantHealEventTests
{
    [Fact(DisplayName = "An instant heal event does nothing until its time, then heals its amount, and says how much health was gained")]
    public void HealsAtItsTime()
    {
        Timeline<int> timeline = new();
        StatModificationMeter<int> defense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> health = new(timeline, 50, 0, 100, defense, new ModifierGroupCounter());
        InstantHealEvent<int> heal = new(health, 30, 4, PriorityRank.InstantMeterChange, timeline);
        timeline.AddEvent(heal);
        Card<int, string> before = new(3, timeline, PriorityRank.None);
        timeline.AddEvent(before);
        Card<int, string> after = new(5, timeline, PriorityRank.None);
        timeline.AddEvent(after);
        MostRecentEventHolder<int> reached = new();
        before.Occurring += reached.OnTrigger;
        after.Occurring += reached.OnTrigger;

        Assert.Same(health, heal.MeterAppliedTo);
        Assert.Same(heal, heal.AsOkazo);
        Assert.Equal(30, heal.Amount);

        while (!ReferenceEquals(reached.MostRecentEvent, before))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        Assert.Equal(50, health.CurrentValue);
        Assert.False(heal.IsFinished);
        Assert.Equal(0, heal.AppliedHealing);

        while (!ReferenceEquals(reached.MostRecentEvent, after))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        //Not divided by the Defense
        Assert.Equal(80, health.CurrentValue);
        Assert.True(heal.IsFinished);
        Assert.Equal(30, heal.AppliedHealing);
    }
    [Fact(DisplayName = "An instant heal event only counts the health that fitted under the maximum, and heals nothing at all on a Cursed health meter")]
    public void StopsAtTheMaximumAndAtCursed()
    {
        Timeline<int> timeline = new();
        StatModificationMeter<int> defense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> nearlyFull = new(timeline, 90, 0, 100, defense, new ModifierGroupCounter());
        StatModificationMeter<int> cursedDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> cursed = new(timeline, 50, 0, 100, cursedDefense, new ModifierGroupCounter());
        cursed.StartCursed();
        InstantHealEvent<int> tooMuch = new(nearlyFull, 30, 2, PriorityRank.InstantMeterChange, timeline);
        timeline.AddEvent(tooMuch);
        InstantHealEvent<int> refused = new(cursed, 30, 2, PriorityRank.InstantMeterChange, timeline);
        timeline.AddEvent(refused);
        Card<int, string> after = new(3, timeline, PriorityRank.None);
        timeline.AddEvent(after);
        MostRecentEventHolder<int> reached = new();
        after.Occurring += reached.OnTrigger;

        while (reached.MostRecentEvent is null)
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }

        Assert.Equal(100, nearlyFull.CurrentValue);
        Assert.Equal(10, tooMuch.AppliedHealing);
        Assert.Equal(50, cursed.CurrentValue);
        Assert.Equal(0, refused.AppliedHealing);
        Assert.True(refused.IsFinished);
    }
    [Fact(DisplayName = "An instant heal event can't be made with a negative amount")]
    public void NegativeAmountIsRefused()
    {
        Timeline<int> timeline = new();
        StatModificationMeter<int> defense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> health = new(timeline, 50, 0, 100, defense, new ModifierGroupCounter());

        Assert.Throws<ArgumentOutOfRangeException>(() => new InstantHealEvent<int>(health, -1, 4, PriorityRank.InstantMeterChange, timeline));
    }
    [Fact(DisplayName = "A cloned instant heal event heals the cloned health meter, and the original health is untouched")]
    public void CloneHealsTheClonedHealth()
    {
        Timeline<int> timeline = new();
        StatModificationMeter<int> defense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> health = new(timeline, 50, 0, 100, defense, new ModifierGroupCounter());
        InstantHealEvent<int> heal = new(health, 30, 4, PriorityRank.InstantMeterChange, timeline);
        timeline.AddEvent(heal);
        Card<int, string> after = new(5, timeline, PriorityRank.None);
        timeline.AddEvent(after);
        MostRecentEventHolder<int> reached = new();
        after.Occurring += reached.OnTrigger;

        CloneContext context = new();
        timeline.Clone(context);
        MostRecentEventHolder<int> reachedClone = context.GetOrClone(reached);
        timeline.RewireAllEvents(context);
        Assert.True(context.TryGet(timeline, out Timeline<int> timelineClone));
        Assert.True(context.TryGet(health, out HealthMeter<int> healthClone));
        Assert.True(context.TryGet(heal, out InstantHealEvent<int> healClone));
        Assert.Same(healthClone, healClone.MeterAppliedTo);
        Assert.Equal(heal.UUID, healClone.UUID);

        while (reachedClone.MostRecentEvent is null)
        {
            foreach (StepReport<int> _ in timelineClone.TakeSteps()) { }
            timelineClone.SetOpen();
        }

        Assert.Equal(80, healthClone.CurrentValue);
        Assert.True(healClone.IsFinished);
        Assert.Equal(50, health.CurrentValue);
        Assert.False(heal.IsFinished);
    }
}
