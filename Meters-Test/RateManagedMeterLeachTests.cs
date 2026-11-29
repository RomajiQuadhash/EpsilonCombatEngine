using CoreMetrics;
using Meters;
using Rationalz;
using Timeline;
using Timeline.OkazoOptionalProperties;
namespace Meters_Test;

/// <summary>
/// Tests for a RateManagedMeter leaching: paying off what its spillover holds, 1 at a time, while nothing else is acting on it.
/// The leach is 1 every BattleTuning.SpilloverLeachTime, which these tests take to be 50.
/// Each test leaves something in the spillover the same way: a slow tick is cancelled partway through by a modifier that ticks every 1,
/// what it had built up is too little to blend, and then that modifier is removed too.
/// </summary>
/// <remarks>Claude written, Romaji approved</remarks>
public class RateManagedMeterLeachTests
{
    [Fact(DisplayName = "A meter with nothing acting on it and 1 or more in its spillover leaches 1 of it every 50 time units, and stops when less than 1 is left")]
    public void LeachesUntilLessThanOneIsLeft()
    {
        Timeline<int> timeline = new();
        RateManagedMeter<int, int> meter = new(timeline, 0, -1000, 1000);
        ModifierKey key = meter.Add(new ModInstance<int, int>(-35, 20));
        Card<int, string> at3 = new(3, timeline, PriorityRank.None);
        timeline.AddEvent(at3);
        MostRecentEventHolder<int> reached = new();
        at3.Occurring += reached.OnTrigger;
        while (reached.MostRecentEvent is null)
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        //By 3 the tick has built up -21/4. It had 17 left, which is 17 ticks of the new modifier, and -21/4 is too little to give each of them 1.
        meter.Replace(key, new ModInstance<int, int>(-1, 1));
        meter.Remove(key);
        Assert.Equal(new Rational<long>(-21, 4), meter.CurrentSpilloverFraction);
        Assert.True(meter.IsLeaching);
        Assert.Equal((-1, 50), (meter.Derivative, meter.DerivativeDenominator));

        //Times from now, which is 3
        Card<int, string> halfway = new(25, timeline, PriorityRank.None);
        timeline.AddEvent(halfway);
        Card<int, string> firstTick = new(50, timeline, PriorityRank.None);
        timeline.AddEvent(firstTick);
        Card<int, string> lastTick = new(250, timeline, PriorityRank.None);
        timeline.AddEvent(lastTick);
        Card<int, string> longAfter = new(400, timeline, PriorityRank.None);
        timeline.AddEvent(longAfter);
        halfway.Occurring += reached.OnTrigger;
        firstTick.Occurring += reached.OnTrigger;
        lastTick.Occurring += reached.OnTrigger;
        longAfter.Occurring += reached.OnTrigger;

        while (!ReferenceEquals(reached.MostRecentEvent, halfway))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        //Nothing has landed yet, but the half the tick has built up is already out of the spillover
        Assert.Equal(0, meter.CurrentValue);
        Assert.Equal(new Rational<long>(-19, 4), meter.CurrentSpilloverFraction);

        while (!ReferenceEquals(reached.MostRecentEvent, firstTick))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        Assert.Equal(-1, meter.CurrentValue);
        Assert.Equal(new Rational<long>(-17, 4), meter.CurrentSpilloverFraction);
        Assert.True(meter.IsLeaching);

        while (!ReferenceEquals(reached.MostRecentEvent, lastTick))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        //The fifth tick leaves 1/4, which isn't worth a tick
        Assert.Equal(-5, meter.CurrentValue);
        Assert.Equal(new Rational<long>(-1, 4), meter.CurrentSpilloverFraction);
        Assert.False(meter.IsLeaching);
        Assert.Equal(0, meter.Derivative);

        while (!ReferenceEquals(reached.MostRecentEvent, longAfter))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        Assert.Equal(-5, meter.CurrentValue);
        Assert.Equal(new Rational<long>(-1, 4), meter.CurrentSpilloverFraction);
        Assert.Equal(0, meter.MidAdvanceRateChanges);
    }
    [Fact(DisplayName = "A leach goes up when the spillover holds 1 or more above 0, and the meter and its spillover together stay what was earned")]
    public void LeachesUpward()
    {
        Timeline<int> timeline = new();
        RateManagedMeter<int, int> meter = new(timeline, 0, -1000, 1000);
        ModifierKey key = meter.Add(new ModInstance<int, int>(15, 10));
        Card<int, string> at1 = new(1, timeline, PriorityRank.None);
        timeline.AddEvent(at1);
        MostRecentEventHolder<int> reached = new();
        at1.Occurring += reached.OnTrigger;
        while (reached.MostRecentEvent is null)
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        //3/2 built up by 1, too little for the 9 ticks it would be blended over
        meter.Replace(key, new ModInstance<int, int>(1, 1));
        meter.Remove(key);
        Assert.Equal(new Rational<long>(3, 2), meter.CurrentSpilloverFraction);
        Assert.Equal((1, 50), (meter.Derivative, meter.DerivativeDenominator));

        Card<int, string> afterTheTick = new(60, timeline, PriorityRank.None);
        timeline.AddEvent(afterTheTick);
        afterTheTick.Occurring += reached.OnTrigger;
        while (!ReferenceEquals(reached.MostRecentEvent, afterTheTick))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }

        Assert.Equal(1, meter.CurrentValue);
        Assert.Equal(new Rational<long>(1, 2), meter.CurrentSpilloverFraction);
        Assert.False(meter.IsLeaching);
    }
    [Fact(DisplayName = "A meter with nothing acting on it and less than 1 in its spillover doesn't leach")]
    public void LessThanOneDoesNotLeach()
    {
        Timeline<int> timeline = new();
        RateManagedMeter<int, int> meter = new(timeline, 0, -1000, 1000);
        ModifierKey key = meter.Add(new ModInstance<int, int>(9, 10));
        Card<int, string> at1 = new(1, timeline, PriorityRank.None);
        timeline.AddEvent(at1);
        MostRecentEventHolder<int> reached = new();
        at1.Occurring += reached.OnTrigger;
        while (reached.MostRecentEvent is null)
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        meter.Replace(key, new ModInstance<int, int>(1, 1));
        meter.Remove(key);
        Assert.Equal(new Rational<long>(9, 10), meter.CurrentSpilloverFraction);
        Assert.False(meter.IsLeaching);
        Assert.Equal(0, meter.Derivative);

        Card<int, string> longAfter = new(200, timeline, PriorityRank.None);
        timeline.AddEvent(longAfter);
        longAfter.Occurring += reached.OnTrigger;
        while (!ReferenceEquals(reached.MostRecentEvent, longAfter))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }

        Assert.Equal(0, meter.CurrentValue);
        Assert.Equal(new Rational<long>(9, 10), meter.CurrentSpilloverFraction);
    }
    [Fact(DisplayName = "A modifier that arrives during a leach and ticks sooner cancels the leach tick, and what that tick had paid off goes back to the spillover")]
    public void SoonerModifierCancelsTheLeachTick()
    {
        Timeline<int> timeline = new();
        RateManagedMeter<int, int> meter = new(timeline, 0, -1000, 1000);
        ModifierKey key = meter.Add(new ModInstance<int, int>(25, 10));
        Card<int, string> at1 = new(1, timeline, PriorityRank.None);
        timeline.AddEvent(at1);
        MostRecentEventHolder<int> reached = new();
        at1.Occurring += reached.OnTrigger;
        while (reached.MostRecentEvent is null)
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        meter.Replace(key, new ModInstance<int, int>(1, 1));
        meter.Remove(key);
        Assert.Equal(new Rational<long>(5, 2), meter.CurrentSpilloverFraction);
        Assert.True(meter.IsLeaching);
        Card<int, string> partway = new(20, timeline, PriorityRank.None);
        timeline.AddEvent(partway);
        partway.Occurring += reached.OnTrigger;
        while (!ReferenceEquals(reached.MostRecentEvent, partway))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        //20 of the 50 through the leach tick, so 2/5 has left the spillover and nothing has landed
        Assert.Equal(new Rational<long>(21, 10), meter.CurrentSpilloverFraction);

        meter.Add(new ModInstance<int, int>(3, 1));

        Assert.False(meter.IsLeaching);
        Assert.Equal(1, meter.DerivativeDenominator);
        Assert.Equal(new Rational<long>(5, 2), meter.CurrentSpilloverFraction);
        Card<int, string> later = new(9, timeline, PriorityRank.None);
        timeline.AddEvent(later);
        later.Occurring += reached.OnTrigger;
        while (!ReferenceEquals(reached.MostRecentEvent, later))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        //The 5/2 from before and 9 ticks' worth of 3, some of it still in the spillover
        Assert.Equal(new Rational<long>(59, 2), new Rational<long>(meter.CurrentValue) + meter.CurrentSpilloverFraction);
    }
    [Fact(DisplayName = "A modifier that arrives during a leach but ticks no sooner leaves the leach tick to land when it was due, with what both built up")]
    public void SlowerModifierWaitsForTheLeachTick()
    {
        Timeline<int> timeline = new();
        RateManagedMeter<int, int> meter = new(timeline, 0, -1000, 1000);
        ModifierKey key = meter.Add(new ModInstance<int, int>(25, 10));
        Card<int, string> at1 = new(1, timeline, PriorityRank.None);
        timeline.AddEvent(at1);
        MostRecentEventHolder<int> reached = new();
        at1.Occurring += reached.OnTrigger;
        while (reached.MostRecentEvent is null)
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        meter.Replace(key, new ModInstance<int, int>(1, 1));
        meter.Remove(key);
        Card<int, string> partway = new(20, timeline, PriorityRank.None);
        timeline.AddEvent(partway);
        partway.Occurring += reached.OnTrigger;
        while (!ReferenceEquals(reached.MostRecentEvent, partway))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }

        //1 per time unit, ticking every 40. The leach tick lands in 30, which is sooner, so it keeps its place.
        meter.Add(new ModInstance<int, int>(40, 40));

        Assert.False(meter.IsLeaching); //It is no longer only a leach tick
        Assert.True(meter.IsRateChangePending);
        Assert.Equal(50, meter.DerivativeDenominator);
        Card<int, string> whenItLands = new(30, timeline, PriorityRank.None);
        timeline.AddEvent(whenItLands);
        whenItLands.Occurring += reached.OnTrigger;
        while (!ReferenceEquals(reached.MostRecentEvent, whenItLands))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        //The 5/2 from before and 30 from the new modifier, between the meter and its spillover
        Assert.Equal(new Rational<long>(65, 2), new Rational<long>(meter.CurrentValue) + meter.CurrentSpilloverFraction);
        Assert.True(meter.CurrentValue >= 30, $"The tick landed with only {meter.CurrentValue}");
        Assert.Equal(40, meter.DerivativeDenominator); //From here it ticks as the modifier asks
    }
    [Fact(DisplayName = "A clone taken during a leach is leaching too, and ends up exactly where its original does")]
    public void CloneCarriesOnLeaching()
    {
        Timeline<int> timeline = new();
        RateManagedMeter<int, int> meter = new(timeline, 0, -1000, 1000);
        ModifierKey key = meter.Add(new ModInstance<int, int>(-35, 20));
        Card<int, string> at3 = new(3, timeline, PriorityRank.None);
        timeline.AddEvent(at3);
        MostRecentEventHolder<int> reached = new();
        at3.Occurring += reached.OnTrigger;
        while (reached.MostRecentEvent is null)
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        meter.Replace(key, new ModInstance<int, int>(-1, 1));
        meter.Remove(key);
        Card<int, string> partway = new(70, timeline, PriorityRank.None);
        timeline.AddEvent(partway);
        Card<int, string> longAfter = new(400, timeline, PriorityRank.None);
        timeline.AddEvent(longAfter);
        partway.Occurring += reached.OnTrigger;
        longAfter.Occurring += reached.OnTrigger;
        while (!ReferenceEquals(reached.MostRecentEvent, partway))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }

        CloneContext context = new();
        timeline.Clone(context);
        context.GetOrClone(meter);
        MostRecentEventHolder<int> reachedClone = context.GetOrClone(reached);
        timeline.RewireAllEvents(context);
        Assert.True(context.TryGet(timeline, out Timeline<int> timelineClone));
        Assert.True(context.TryGet(meter, out RateManagedMeter<int, int> meterClone));
        Assert.True(context.TryGet(longAfter, out Card<int, string> longAfterClone));
        Assert.True(meterClone.IsLeaching);
        Assert.Equal(-1, meterClone.CurrentValue);

        while (!ReferenceEquals(reached.MostRecentEvent, longAfter))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        while (!ReferenceEquals(reachedClone.MostRecentEvent, longAfterClone))
        {
            foreach (StepReport<int> _ in timelineClone.TakeSteps()) { }
            timelineClone.SetOpen();
        }

        Assert.Equal(-5, meter.CurrentValue);
        Assert.Equal(-5, meterClone.CurrentValue);
        Assert.Equal(new Rational<long>(-1, 4), meterClone.CurrentSpilloverFraction);
        Assert.False(meterClone.IsLeaching);
    }
}
