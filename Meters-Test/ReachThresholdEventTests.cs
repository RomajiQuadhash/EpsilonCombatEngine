using CoreMetrics;
using Meters;
using Rationalz;
using Timeline;
using Timeline.OkazoOptionalProperties;
namespace Meters_Test;

/// <summary>
/// Tests for ReachThresholdEvent, and for what DiscreteReachThresholdEvent adds for discrete meters.
/// Thresholds at and beyond a meter's limits are tested in MeterLimitTests, and ticks that jump over one in DiscreteThresholdSkipOverTests.
/// </summary>
/// <remarks>Claude written, Romaji approved after a formatting change</remarks>
public class ReachThresholdEventTests
{
    #region Time remaining
    [Fact(DisplayName = "A ReachThresholdEvent's time is when its meter will get to the threshold")]
    public void TimeComesFromTheMeter()
    {
        Timeline<int> timeline = new();
        LinearContinuousMeter<int, double> meter = new(timeline, 50, 0, 100);
        meter.SetDerivative(10);
        ReachThresholdEvent<int, double> threshold = new(meter, 80, PriorityRank.MeterLimit, timeline);

        Assert.Equal(new TimeOrNever<int>(3), threshold.TimeRemaining);
        Assert.Same(meter, threshold.OwningMeter);
        Assert.Equal(80, threshold.ThresholdPoint);
        Assert.Equal(PriorityRank.MeterLimit, threshold.Priority);
    }
    [Fact(DisplayName = "A ReachThresholdEvent's time follows the meter as its rate changes")]
    public void TimeFollowsTheMeter()
    {
        Timeline<int> timeline = new();
        LinearContinuousMeter<int, double> meter = new(timeline, 50, 0, 100);
        ReachThresholdEvent<int, double> threshold = new(meter, 80, PriorityRank.MeterLimit, timeline);
        Assert.True(threshold.TimeRemaining.IsNever); //The meter isn't moving

        meter.SetDerivative(10);
        Assert.Equal(new TimeOrNever<int>(3), threshold.TimeRemaining);

        meter.SetDerivative(15);
        Assert.Equal(new TimeOrNever<int>(2), threshold.TimeRemaining);

        meter.SetDerivative(-10);
        Assert.True(threshold.TimeRemaining.IsNever); //Now moving away
    }
    [Fact(DisplayName = "Moving the threshold point changes the time")]
    public void MovingTheThresholdPoint()
    {
        Timeline<int> timeline = new();
        LinearContinuousMeter<int, double> meter = new(timeline, 50, 0, 100);
        meter.SetDerivative(10);
        ReachThresholdEvent<int, double> threshold = new(meter, 80, PriorityRank.MeterLimit, timeline)
        {
            ThresholdPoint = 60
        };

        Assert.Equal(new TimeOrNever<int>(1), threshold.TimeRemaining);
    }
    [Fact(DisplayName = "A ReachThresholdEvent's time can't be set, since it comes from the meter")]
    public void TimeCannotBeSet()
    {
        Timeline<int> timeline = new();
        LinearContinuousMeter<int, double> meter = new(timeline, 50, 0, 100);
        ReachThresholdEvent<int, double> threshold = new(meter, 80, PriorityRank.MeterLimit, timeline);

        Assert.Throws<InvalidOperationException>(() => threshold.TimeRemaining = new TimeOrNever<int>(5));
    }
    [Fact(DisplayName = "A ReachThresholdEvent whose meter is already on the threshold has a time of zero")]
    public void AlreadyOnTheThreshold()
    {
        Timeline<int> timeline = new();
        InstantChangeMeter<int, int> meter = new(timeline, 50, 0, 100);
        ReachThresholdEvent<int, int> threshold = new(meter, 50, PriorityRank.MeterLimit, timeline);

        Assert.Equal(new TimeOrNever<int>(0), threshold.TimeRemaining);
    }
    #endregion
    #region Direction
    [Fact(DisplayName = "A threshold that only counts going up ignores a meter that is falling toward it")]
    public void UpOnlyIgnoresFalling()
    {
        Timeline<int> timeline = new();
        LinearContinuousMeter<int, double> meter = new(timeline, 50, 0, 100);
        meter.SetDerivative(-10);
        ReachThresholdEvent<int, double> threshold = new(meter, 20, PriorityRank.MeterLimit, timeline);
        Assert.Equal(new TimeOrNever<int>(3), threshold.TimeRemaining);

        threshold.Direction = ThresholdDirection.Up;
        Assert.True(threshold.TimeRemaining.IsNever);

        threshold.Direction = ThresholdDirection.Down;
        Assert.Equal(new TimeOrNever<int>(3), threshold.TimeRemaining);
    }
    [Fact(DisplayName = "A threshold that only counts going down ignores a meter that is rising toward it")]
    public void DownOnlyIgnoresRising()
    {
        Timeline<int> timeline = new();
        LinearContinuousMeter<int, double> meter = new(timeline, 50, 0, 100);
        meter.SetDerivative(10);
        ReachThresholdEvent<int, double> threshold = new(meter, 80, PriorityRank.MeterLimit, timeline) { Direction = ThresholdDirection.Down };

        Assert.True(threshold.TimeRemaining.IsNever);

        threshold.Direction = ThresholdDirection.Up;
        Assert.Equal(new TimeOrNever<int>(3), threshold.TimeRemaining);
    }
    #endregion
    #region Instant changes
    [Fact(DisplayName = "An instant change that takes the meter over the threshold makes the event due now")]
    public void InstantChangeAcrossMakesItDue()
    {
        Timeline<int> timeline = new();
        InstantChangeMeter<int, int> meter = new(timeline, 50, 0, 100);
        ReachThresholdEvent<int, int> threshold = new(meter, 60, PriorityRank.MeterLimit, timeline);
        Assert.True(threshold.TimeRemaining.IsNever);

        meter.AddInstantChange(30);

        Assert.Equal(new TimeOrNever<int>(0), threshold.TimeRemaining);
    }
    [Fact(DisplayName = "An instant change that lands exactly on the threshold makes the event due now")]
    public void InstantChangeOntoMakesItDue()
    {
        Timeline<int> timeline = new();
        InstantChangeMeter<int, int> meter = new(timeline, 50, 0, 100);
        ReachThresholdEvent<int, int> threshold = new(meter, 60, PriorityRank.MeterLimit, timeline);

        meter.AddInstantChange(10);

        Assert.Equal(new TimeOrNever<int>(0), threshold.TimeRemaining);
    }
    [Fact(DisplayName = "An instant change that stops short of the threshold doesn't make the event due")]
    public void InstantChangeShortOfIt()
    {
        Timeline<int> timeline = new();
        InstantChangeMeter<int, int> meter = new(timeline, 50, 0, 100);
        ReachThresholdEvent<int, int> threshold = new(meter, 60, PriorityRank.MeterLimit, timeline);

        meter.AddInstantChange(9);

        Assert.True(threshold.TimeRemaining.IsNever);
    }
    [Fact(DisplayName = "An event made due by an instant change stays due after time advances, until it occurs")]
    public void StaysDueAfterAdvancing()
    {
        Timeline<int> timeline = new();
        InstantChangeMeter<int, int> meter = new(timeline, 50, 0, 100);
        ReachThresholdEvent<int, int> threshold = new(meter, 60, PriorityRank.MeterLimit, timeline);
        meter.AddInstantChange(30);

        meter.OnAdvance(timeline, 0); //Clears the meter's record of the jump

        Assert.Equal(0, meter.InstantChange);
        Assert.Equal(new TimeOrNever<int>(0), threshold.TimeRemaining);
    }
    [Fact(DisplayName = "A threshold that only counts going up isn't made due by an instant change downward over it")]
    public void UpOnlyIgnoresAJumpDown()
    {
        Timeline<int> timeline = new();
        InstantChangeMeter<int, int> meter = new(timeline, 50, 0, 100);
        ReachThresholdEvent<int, int> threshold = new(meter, 40, PriorityRank.MeterLimit, timeline) { Direction = ThresholdDirection.Up };

        meter.AddInstantChange(-30);

        Assert.True(threshold.TimeRemaining.IsNever);
    }
    [Fact(DisplayName = "A threshold that only counts going up stops being due if the meter jumps back down over it before it occurs")]
    public void JumpingBackUndoesIt()
    {
        Timeline<int> timeline = new();
        InstantChangeMeter<int, int> meter = new(timeline, 50, 0, 100);
        ReachThresholdEvent<int, int> threshold = new(meter, 60, PriorityRank.MeterLimit, timeline) { Direction = ThresholdDirection.Up };
        meter.AddInstantChange(30);
        Assert.Equal(new TimeOrNever<int>(0), threshold.TimeRemaining);

        meter.AddInstantChange(-30);

        Assert.True(threshold.TimeRemaining.IsNever);
    }
    #endregion
    #region Occurring
    [Fact(DisplayName = "A ReachThresholdEvent occurs when the timeline reaches its time, with the meter on the threshold")]
    public void OccursWhenTheMeterGetsThere()
    {
        Timeline<int> timeline = new();
        LinearContinuousMeter<int, double> meter = new(timeline, 50, 0, 100);
        meter.SetDerivative(10);
        ReachThresholdEvent<int, double> threshold = new(meter, 80, PriorityRank.MeterLimit, timeline) { CouldOccur = true };
        timeline.AddEvent(threshold);
        MostRecentEventHolder<int> occurred = new();
        threshold.Occurring += occurred.OnTrigger;
        int totalAdvance = 0;

        foreach (StepReport<int> report in timeline.TakeSteps())
        {
            totalAdvance += report.AdvanceAmount;
        }

        Assert.Same(threshold, occurred.MostRecentEvent);
        Assert.Equal(3, totalAdvance);
        Assert.Equal(80, meter.CurrentValue);
    }
    [Fact(DisplayName = "On a whole-number timeline, a threshold reached partway through a time unit occurs at the start of that unit")]
    public void OccursEarlyOnAWholeNumberTimeline()
    {
        Timeline<int> timeline = new();
        LinearContinuousMeter<int, double> meter = new(timeline, 50, 0, 100);
        meter.SetDerivative(10);
        ReachThresholdEvent<int, double> threshold = new(meter, 85, PriorityRank.MeterLimit, timeline) { CouldOccur = true }; //Reached at 3 and a half
        timeline.AddEvent(threshold);
        MostRecentEventHolder<int> occurred = new();
        threshold.Occurring += occurred.OnTrigger;
        int totalAdvance = 0;

        foreach (StepReport<int> report in timeline.TakeSteps())
        {
            totalAdvance += report.AdvanceAmount;
        }

        Assert.Same(threshold, occurred.MostRecentEvent);
        Assert.Equal(3, totalAdvance);
        Assert.Equal(80, meter.CurrentValue);
    }
    [Fact(DisplayName = "An event made due by an instant change occurs without the timeline moving")]
    public void OccursAtOnceAfterAnInstantChange()
    {
        Timeline<int> timeline = new();
        InstantChangeMeter<int, int> meter = new(timeline, 50, 0, 100);
        ReachThresholdEvent<int, int> threshold = new(meter, 60, PriorityRank.MeterLimit, timeline) { CouldOccur = true };
        timeline.AddEvent(threshold);
        MostRecentEventHolder<int> occurred = new();
        threshold.Occurring += occurred.OnTrigger;
        meter.AddInstantChange(30);
        int totalAdvance = 0;

        foreach (StepReport<int> report in timeline.TakeSteps())
        {
            totalAdvance += report.AdvanceAmount;
        }

        Assert.Same(threshold, occurred.MostRecentEvent);
        Assert.Equal(0, totalAdvance);
    }
    [Fact(DisplayName = "After occurring, a ReachThresholdEvent is off the timeline and no longer follows its meter")]
    public void StopsListeningAfterOccurring()
    {
        Timeline<int> timeline = new();
        InstantChangeMeter<int, int> meter = new(timeline, 50, 0, 100);
        ReachThresholdEvent<int, int> threshold = new(meter, 60, PriorityRank.MeterLimit, timeline) { CouldOccur = true };
        timeline.AddEvent(threshold);
        meter.AddInstantChange(30);
        foreach (StepReport<int> _ in timeline.TakeSteps()) { }

        Assert.DoesNotContain(threshold, timeline.Events);
        Assert.DoesNotContain(threshold, timeline.PossibleEvents);
        Assert.DoesNotContain(threshold, timeline.GetAdvanceSubscribers());

        //Going back under and over again doesn't make it due a second time
        meter.AddInstantChange(-30);
        meter.AddInstantChange(30);
        Assert.True(threshold.TimeRemaining.IsNever);
    }
    [Fact(DisplayName = "SubscribeToAll makes a ReachThresholdEvent that has occurred follow its meter again, so it can be put back on the timeline")]
    public void SubscribeToAllArmsItAgain()
    {
        Timeline<int> timeline = new();
        InstantChangeMeter<int, int> meter = new(timeline, 50, 0, 100);
        ReachThresholdEvent<int, int> threshold = new(meter, 60, PriorityRank.MeterLimit, timeline) { CouldOccur = true };
        timeline.AddEvent(threshold);
        meter.AddInstantChange(30);
        foreach (StepReport<int> _ in timeline.TakeSteps()) { }
        timeline.SetOpen();
        meter.AddInstantChange(-30);
        MostRecentEventHolder<int> occurredAgain = new();
        threshold.Occurring += occurredAgain.OnTrigger;

        threshold.SubscribeToAll();
        timeline.AddEvent(threshold);
        meter.AddInstantChange(30);
        Assert.Equal(new TimeOrNever<int>(0), threshold.TimeRemaining);
        foreach (StepReport<int> _ in timeline.TakeSteps()) { }

        Assert.Same(threshold, occurredAgain.MostRecentEvent);
    }
    [Fact(DisplayName = "A ReachThresholdEvent can't be triggered before its meter is on the threshold")]
    public void CannotTriggerEarly()
    {
        Timeline<int> timeline = new();
        LinearContinuousMeter<int, double> meter = new(timeline, 50, 0, 100);
        meter.SetDerivative(10);
        ReachThresholdEvent<int, double> threshold = new(meter, 80, PriorityRank.MeterLimit, timeline);

        Assert.Throws<InvalidOperationException>(threshold.Trigger);
    }
    [Fact(DisplayName = "A ReachThresholdEvent refuses to be advanced by a timeline that isn't its own")]
    public void RefusesAnotherTimeline()
    {
        Timeline<int> timeline = new();
        Timeline<int> otherTimeline = new();
        InstantChangeMeter<int, int> meter = new(timeline, 50, 0, 100);
        ReachThresholdEvent<int, int> threshold = new(meter, 60, PriorityRank.MeterLimit, timeline);

        Assert.Throws<InvalidOperationException>(() => threshold.OnAdvance(otherTimeline, 1));
    }
    [Fact(DisplayName = "If the meter is moved past the threshold in one go, the event's time is how long ago it was crossed")]
    public void MovedPastGivesATimeInThePast()
    {
        Timeline<int> timeline = new();
        LinearContinuousMeter<int, double> meter = new(timeline, 50, 0, 1000);
        meter.SetDerivative(10);
        ReachThresholdEvent<int, double> threshold = new(meter, 80, PriorityRank.MeterLimit, timeline);

        meter.OnAdvance(timeline, 5); //To 100, which got to 80 two time units ago

        Assert.Equal(new TimeOrNever<int>(-2), threshold.TimeRemaining);
    }
    [Theory(DisplayName = "On a floating point timeline a ReachThresholdEvent occurs when its time comes, even if rounding leaves the meter a hair off the threshold")]
    [InlineData(49.0, 1.0)] //1/49 of a time unit at 49 per time unit comes to 0.9999999999999999
    [InlineData(4.9, 5.0)]  //5/4.9 of a time unit at 4.9 per time unit comes to 5.000000000000001
    public void OccursWhenRoundingLeavesTheMeterAHairOff(double rate, double thresholdPoint)
    {
        Timeline<double> timeline = new();
        LinearContinuousMeter<double, double> meter = new(timeline, 0, 0, 100);
        meter.SetDerivative(rate);
        ReachThresholdEvent<double, double> threshold = new(meter, thresholdPoint, PriorityRank.MeterLimit, timeline);
        timeline.AddEvent(threshold);
        MostRecentEventHolder<double> occurred = new();
        threshold.Occurring += occurred.OnTrigger;

        foreach (StepReport<double> _ in timeline.TakeSteps()) { }

        Assert.Same(threshold, occurred.MostRecentEvent);
        Assert.NotEqual(thresholdPoint, meter.CurrentValue); //If this fails the numbers above no longer round the way this test needs
    }
    [Fact(DisplayName = "A ReachThresholdEvent occurs when its time comes, even if that time is too short to move its meter at all")]
    public void OccursWhenTheTimeIsTooShortToMoveTheMeter()
    {
        Timeline<double> timeline = new();
        //A billionth below 0. A billionth of a time unit is read as the fraction 0, since no fraction with a small enough denominator is closer to it.
        LinearContinuousMeter<double, Rational<long>> meter = new(timeline, new Rational<long>(-1, 1_000_000_000), new Rational<long>(-1), new Rational<long>(1));
        meter.SetDerivative(Rational<long>.One);
        ReachThresholdEvent<double, Rational<long>> threshold = new(meter, Rational<long>.Zero, PriorityRank.MeterLimit, timeline) { Direction = ThresholdDirection.Up };
        timeline.AddEvent(threshold);
        MostRecentEventHolder<double> occurred = new();
        threshold.Occurring += occurred.OnTrigger;

        foreach (StepReport<double> _ in timeline.TakeSteps()) { }

        Assert.Same(threshold, occurred.MostRecentEvent);
    }
    #endregion
    #region Staying on the timeline
    [Fact(DisplayName = "A ReachThresholdEvent that can't currently occur is kept by the timeline, unless CouldOccur was set to false")]
    public void KeptUnlessCouldOccurIsFalse()
    {
        Timeline<int> timeline = new();
        InstantChangeMeter<int, int> meter = new(timeline, 50, 0, 100);
        ReachThresholdEvent<int, int> kept = new(meter, 60, PriorityRank.MeterLimit, timeline);
        ReachThresholdEvent<int, int> thrownAway = new(meter, 70, PriorityRank.MeterLimit, timeline) { CouldOccur = false };
        timeline.AddEvent(kept);
        timeline.AddEvent(thrownAway);
        timeline.AddEvent(new BaseCard<int>(5, timeline)); //So the timeline has something to do
        Assert.True(kept.CouldOccur); //What a threshold event starts as
        Assert.Contains(thrownAway, timeline.PossibleEvents);

        foreach (StepReport<int> _ in timeline.TakeSteps()) { }

        Assert.Contains(kept, timeline.PossibleEvents);
        Assert.DoesNotContain(thrownAway, timeline.PossibleEvents);
        Assert.DoesNotContain(thrownAway, timeline.Events);
    }
    [Fact(DisplayName = "A ReachThresholdEvent told it can't occur has no time even while its meter is heading for the threshold, so the timeline drops it and it never occurs")]
    public void CouldOccurFalseMeansNever()
    {
        Timeline<int> timeline = new();
        LinearContinuousMeter<int, double> meter = new(timeline, 50, 0, 100);
        meter.SetDerivative(10);
        ReachThresholdEvent<int, double> threshold = new(meter, 80, PriorityRank.MeterLimit, timeline);
        timeline.AddEvent(threshold);
        MostRecentEventHolder<int> occurred = new();
        threshold.Occurring += occurred.OnTrigger;
        Card<int, string> after = new(5, timeline, PriorityRank.None);
        timeline.AddEvent(after);
        MostRecentEventHolder<int> reached = new();
        after.Occurring += reached.OnTrigger;
        Assert.Equal(new TimeOrNever<int>(3), threshold.TimeRemaining);
        Assert.Contains(threshold, timeline.Events); //It had a time, so it is with the events that do

        threshold.CouldOccur = false;
        Assert.True(threshold.TimeRemaining.IsNever);

        while (reached.MostRecentEvent is null)
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }

        //The meter went through 80 at 3, and nobody was told
        Assert.Equal(100, meter.CurrentValue);
        Assert.Null(occurred.MostRecentEvent);
        Assert.DoesNotContain(threshold, timeline.Events);
        Assert.DoesNotContain(threshold, timeline.PossibleEvents);
    }
    #endregion
    #region Transition data
    [Fact(DisplayName = "A ReachThresholdEvent that isn't going to occur has no transition data")]
    public void NoTransitionDataWhenNever()
    {
        Timeline<int> timeline = new();
        LinearContinuousMeter<int, double> meter = new(timeline, 50, 0, 100);
        ReachThresholdEvent<int, double> threshold = new(meter, 80, PriorityRank.MeterLimit, timeline);

        Assert.Null(threshold.TransitionData);
    }
    [Fact(DisplayName = "A threshold the meter is moving steadily toward has transition data with only the rate of change")]
    public void TransitionDataForSteadyChange()
    {
        Timeline<int> timeline = new();
        LinearContinuousMeter<int, double> meter = new(timeline, 50, 0, 100);
        meter.SetDerivative(-10);
        ReachThresholdEvent<int, double> threshold = new(meter, 20, PriorityRank.MeterLimit, timeline);

        TransitionData<double>? data = threshold.TransitionData;

        Assert.NotNull(data);
        Assert.Equal(0, data.Before);
        Assert.Equal(0, data.After);
        Assert.Equal(10, data.ProgressiveChange); //Its size, whichever way the meter is going
        Assert.Equal(100, data.Range);
    }
    [Fact(DisplayName = "A threshold crossed by an instant change has transition data saying how far short it was before and how far past it is after")]
    public void TransitionDataForAnInstantChange()
    {
        Timeline<int> timeline = new();
        InstantChangeMeter<int, int> meter = new(timeline, 50, 0, 100);
        ReachThresholdEvent<int, int> threshold = new(meter, 60, PriorityRank.MeterLimit, timeline);
        meter.AddInstantChange(30);

        TransitionData<int>? data = threshold.TransitionData;

        Assert.NotNull(data);
        Assert.Equal(-10, data.Before);
        Assert.Equal(20, data.After);
        Assert.Equal(0, data.ProgressiveChange);
    }
    [Fact(DisplayName = "An event made due by an instant change has no transition data once its meter has forgotten the change and isn't moving")]
    public void NoTransitionDataOnceTheJumpIsForgotten()
    {
        Timeline<int> timeline = new();
        InstantChangeMeter<int, int> meter = new(timeline, 50, 0, 100);
        ReachThresholdEvent<int, int> threshold = new(meter, 60, PriorityRank.MeterLimit, timeline);
        meter.AddInstantChange(30);

        meter.OnAdvance(timeline, 0); //What another event at the same moment occurring first does

        Assert.Equal(new TimeOrNever<int>(0), threshold.TimeRemaining); //Still due
        Assert.Null(threshold.TransitionData);
    }
    [Fact(DisplayName = "An event made due by an instant change has transition data from its meter's rate once the meter has forgotten the change but is moving")]
    public void TransitionDataFromTheRateOnceTheJumpIsForgotten()
    {
        Timeline<int> timeline = new();
        LinearContinuousMeter<int, double> meter = new(timeline, 50, 0, 100);
        meter.SetDerivative(-10);
        ReachThresholdEvent<int, double> threshold = new(meter, 20, PriorityRank.MeterLimit, timeline);
        meter.AddInstantChange(-40);

        meter.OnAdvance(timeline, 0);

        Assert.Equal(new TimeOrNever<int>(0), threshold.TimeRemaining);
        TransitionData<double>? data = threshold.TransitionData;
        Assert.NotNull(data);
        Assert.Equal(0, data.Before);
        Assert.Equal(0, data.After);
        Assert.Equal(10, data.ProgressiveChange);
    }
    [Fact(DisplayName = "On a whole-number timeline, an event due now only because its time was rounded down has transition data from its meter's rate, whatever instant change the meter has just had")]
    public void TransitionDataWhenTheTimeWasRoundedDown()
    {
        Timeline<int> timeline = new();
        LinearContinuousMeter<int, double> meter = new(timeline, 50, 0, 100);
        meter.SetDerivative(40);
        ReachThresholdEvent<int, double> threshold = new(meter, 80, PriorityRank.MeterLimit, timeline);
        //A jump that stops well short of 80. From 55 it is 5/8 of a time unit away, which on this timeline is now
        meter.AddInstantChange(5);
        Assert.Equal(new TimeOrNever<int>(0), threshold.TimeRemaining);

        TransitionData<double>? data = threshold.TransitionData;

        Assert.NotNull(data);
        Assert.Equal(0, data.Before);
        Assert.Equal(0, data.After);
        Assert.Equal(40, data.ProgressiveChange);
    }
    #endregion
    #region Cloning
    [Fact(DisplayName = "A clone of a ReachThresholdEvent watches the clone of its meter and keeps its settings")]
    public void CloneWatchesTheClonedMeter()
    {
        Timeline<int> timeline = new();
        InstantChangeMeter<int, int> meter = new(timeline, 50, 0, 100);
        ReachThresholdEvent<int, int> threshold = new(meter, 60, PriorityRank.PlayerKO, timeline)
        {
            CouldOccur = true,
            Direction = ThresholdDirection.Up,
            HaltsInstantAction = true
        };
        timeline.AddEvent(threshold);
        CloneContext context = new();
        Timeline<int> timelineClone = (Timeline<int>)timeline.Clone(context);

        Assert.True(context.TryGet(threshold, out ReachThresholdEvent<int, int> clone));
        Assert.True(context.TryGet(meter, out InstantChangeMeter<int, int> meterClone)); //Cloning the event brought its meter along
        Assert.NotSame(threshold, clone);
        Assert.Same(meterClone, clone.OwningMeter);
        Assert.Same(timelineClone, clone.OwningTimeline);
        Assert.Equal(60, clone.ThresholdPoint);
        Assert.Equal(PriorityRank.PlayerKO, clone.Priority);
        Assert.Equal(ThresholdDirection.Up, clone.Direction);
        Assert.True(clone.CouldOccur);
        Assert.True(clone.HaltsInstantAction);
        Assert.Equal(threshold.UUID, clone.UUID);
        Assert.Contains(clone, timelineClone.PossibleEvents);
    }
    [Fact(DisplayName = "A cloned ReachThresholdEvent is made due by its own meter and not by the original")]
    public void CloneFollowsOnlyItsOwnMeter()
    {
        Timeline<int> timeline = new();
        InstantChangeMeter<int, int> meter = new(timeline, 50, 0, 100);
        ReachThresholdEvent<int, int> threshold = new(meter, 60, PriorityRank.MeterLimit, timeline) { CouldOccur = true };
        timeline.AddEvent(threshold);
        CloneContext context = new();
        timeline.Clone(context);
        Assert.True(context.TryGet(threshold, out ReachThresholdEvent<int, int> clone));
        Assert.True(context.TryGet(meter, out InstantChangeMeter<int, int> meterClone));

        meterClone.AddInstantChange(30);

        Assert.Equal(new TimeOrNever<int>(0), clone.TimeRemaining);
        Assert.True(threshold.TimeRemaining.IsNever);
    }
    [Fact(DisplayName = "A clone of an event that an instant change has already made due is due too")]
    public void CloneKeepsBeingDue()
    {
        Timeline<int> timeline = new();
        InstantChangeMeter<int, int> meter = new(timeline, 50, 0, 100);
        ReachThresholdEvent<int, int> threshold = new(meter, 60, PriorityRank.MeterLimit, timeline) { CouldOccur = true };
        timeline.AddEvent(threshold);
        meter.AddInstantChange(30);
        meter.OnAdvance(timeline, 0); //So the meter itself no longer remembers the jump
        CloneContext context = new();
        timeline.Clone(context);

        Assert.True(context.TryGet(threshold, out ReachThresholdEvent<int, int> clone));
        Assert.Equal(new TimeOrNever<int>(0), clone.TimeRemaining);
    }
    #endregion
    #region DiscreteReachThresholdEvent
    [Fact(DisplayName = "A DiscreteReachThresholdEvent's transition data for a tick still to come has the tick rate and counts that tick as the change")]
    public void DiscreteTransitionDataBeforeTheTick()
    {
        Timeline<int> timeline = new();
        LinearDiscreteMeter<int, int> meter = new(timeline, 97, 0, 1000);
        meter.SetDerivative(5, 10, out _);
        DiscreteReachThresholdEvent<int, int> threshold = new(meter, 100, PriorityRank.MeterLimit, timeline);

        DiscreteTransitionData<int, int>? data = threshold.TransitionData;

        Assert.NotNull(data);
        Assert.Equal(10, data.TickRate);
        Assert.True(data.JustTicked);
        Assert.Equal(0, data.InstantChange);
        Assert.Equal(5, data.ProgressiveChange);
        Assert.Equal(-3, data.Before); //97 is 3 short
        Assert.Equal(2, data.After);   //102 is 2 past
    }
    [Fact(DisplayName = "A DiscreteReachThresholdEvent's transition data is the same once that tick has landed")]
    public void DiscreteTransitionDataAfterTheTick()
    {
        Timeline<int> timeline = new();
        LinearDiscreteMeter<int, int> meter = new(timeline, 97, 0, 1000);
        meter.SetDerivative(5, 10, out _);
        DiscreteReachThresholdEvent<int, int> threshold = new(meter, 100, PriorityRank.MeterLimit, timeline);

        meter.OnAdvance(timeline, 10);
        DiscreteTransitionData<int, int>? data = threshold.TransitionData;

        Assert.Equal(new TimeOrNever<int>(0), threshold.TimeRemaining);
        Assert.NotNull(data);
        Assert.True(data.JustTicked);
        Assert.Equal(0, data.InstantChange);
        Assert.Equal(-3, data.Before);
        Assert.Equal(2, data.After);
    }
    [Fact(DisplayName = "A discrete threshold crossed by an instant change partway through a tick has transition data for the jump and not for a tick")]
    public void DiscreteTransitionDataForAnInstantChange()
    {
        Timeline<int> timeline = new();
        LinearDiscreteMeter<int, int> meter = new(timeline, 97, 0, 1000);
        meter.SetDerivative(5, 10, out _);
        DiscreteReachThresholdEvent<int, int> threshold = new(meter, 100, PriorityRank.MeterLimit, timeline);
        meter.OnAdvance(timeline, 4);

        meter.AddInstantChange(10);
        DiscreteTransitionData<int, int>? data = threshold.TransitionData;

        Assert.Equal(new TimeOrNever<int>(0), threshold.TimeRemaining);
        Assert.NotNull(data);
        Assert.False(data.JustTicked);
        Assert.Equal(10, data.InstantChange);
        Assert.Equal(10, data.TickRate);
        Assert.Equal(-3, data.Before);
        Assert.Equal(7, data.After);
    }
    [Fact(DisplayName = "A discrete threshold landed on by the last tick of a change that then stopped is still due, and has no transition data")]
    public void DiscreteNoTransitionDataOnceTheChangeHasStopped()
    {
        Timeline<int> timeline = new();
        LinearDiscreteMeter<int, int> meter = new(timeline, 95, 0, 1000);
        meter.SetDerivative(5, 10, out _);
        DiscreteReachThresholdEvent<int, int> threshold = new(meter, 100, PriorityRank.MeterLimit, timeline);
        meter.OnAdvance(timeline, 10); //Lands on 100 exactly

        meter.SetDerivative(0, 10, out _); //What moved it ends at the moment of that tick, as a damage phase does on its last one
        meter.OnAdvance(timeline, 0); //What another event at the same moment occurring first does

        Assert.Equal(new TimeOrNever<int>(0), threshold.TimeRemaining);
        Assert.Null(threshold.TransitionData);
    }
    [Fact(DisplayName = "Two discrete thresholds due at the same moment on meters that have both stopped changing can be put in order")]
    public void TwoStoppedDiscreteThresholdsCanBeCompared()
    {
        Timeline<int> timeline = new();
        LinearDiscreteMeter<int, int> firstMeter = new(timeline, 95, 0, 1000);
        firstMeter.SetDerivative(5, 10, out _);
        DiscreteReachThresholdEvent<int, int> first = new(firstMeter, 100, PriorityRank.MeterLimit, timeline) { UUID = 1 };
        LinearDiscreteMeter<int, int> secondMeter = new(timeline, 95, 0, 1000);
        secondMeter.SetDerivative(5, 10, out _);
        DiscreteReachThresholdEvent<int, int> second = new(secondMeter, 100, PriorityRank.MeterLimit, timeline) { UUID = 2 };
        firstMeter.OnAdvance(timeline, 10);
        secondMeter.OnAdvance(timeline, 10);
        firstMeter.SetDerivative(0, 10, out _);
        secondMeter.SetDerivative(0, 10, out _);
        firstMeter.OnAdvance(timeline, 0);
        secondMeter.OnAdvance(timeline, 0);

        //Neither has anything to say about how it was reached, so the order falls to the UUIDs
        Assert.True(first.CompareTo(second) < 0);
        Assert.True(second.CompareTo(first) > 0);
    }
    [Fact(DisplayName = "A clone of a DiscreteReachThresholdEvent is a DiscreteReachThresholdEvent on the clone of its meter")]
    public void DiscreteCloneKeepsItsKind()
    {
        Timeline<int> timeline = new();
        LinearDiscreteMeter<int, int> meter = new(timeline, 97, 0, 1000);
        meter.SetDerivative(5, 10, out _);
        DiscreteReachThresholdEvent<int, int> threshold = new(meter, 100, PriorityRank.MeterLimit, timeline) { CouldOccur = true };
        timeline.AddEvent(threshold);
        CloneContext context = new();
        timeline.Clone(context);

        Assert.True(context.TryGet(threshold, out DiscreteReachThresholdEvent<int, int> clone));
        Assert.True(context.TryGet(meter, out LinearDiscreteMeter<int, int> meterClone));
        Assert.Same(meterClone, clone.OwningMeter);
        Assert.Equal(threshold.UUID, clone.UUID);
        Assert.Equal(new TimeOrNever<int>(10), clone.TimeRemaining);
    }
    #endregion
}
