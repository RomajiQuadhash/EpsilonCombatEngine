using CoreMetrics;
using Meters;
using Rationalz;
using System.Numerics;
using Timeline;
using Timeline.OkazoOptionalProperties;

namespace Meters_Test
{
    /// <summary>
    /// Tests for the leap years of a RateManagedMeter and for changes that wait for a tick to land.
    /// All of them run through the timeline's TakeSteps, since the point is that the timeline stops where the meter needs it to.
    /// </summary>
    /// <remarks>From Claude, with slightly more helper functions than I would do</remarks>
    public class RateManagedMeterLeapYearTests
    {
        /// <summary>
        /// Runs the timeline the way a game would, reopening it after each Display, until the given event has occurred.
        /// </summary>
        /// <remarks>A MostRecentEventHolder listening to that event is what says it has occurred. The step reports are only used for the list that is returned.</remarks>
        /// <returns>Every event that occurred, in order</returns>
        private static List<Okazo<T>> RunUntil<T>(Timeline<T> timeline, Okazo<T> stopAfter) where T : INumber<T>
        {
            MostRecentEventHolder<T> reached = new();
            stopAfter.Occurring += reached.OnTrigger;
            List<Okazo<T>> occurred = [];
            for (int round = 0; round < 10000; round++)
            {
                if (timeline.Phase == TimelinePhase.Display)
                {
                    timeline.SetOpen();
                }
                foreach (StepReport<T> report in timeline.TakeSteps())
                {
                    if (report.OccurredEvent is not null)
                    {
                        occurred.Add(report.OccurredEvent);
                    }
                }
                if (reached.MostRecentEvent is not null || timeline.Phase == TimelinePhase.Terminated)
                {
                    return occurred;
                }
            }
            Assert.Fail("The timeline never reached the event it was run until.");
            return occurred;
        }
        /// <summary>
        /// A card that does nothing but mark a time for a test to run until or look at the meter at.
        /// </summary>
        private static Card<T, string> Marker<T>(Timeline<T> timeline, T time, Action? whenItOccurs = null) where T : INumber<T>
        {
            Card<T, string> marker = new(time, timeline, PriorityRank.None) { Face = $"Test marker at {time}" };
            if (whenItOccurs is not null)
            {
                marker.Occurring += (_, _) => whenItOccurs();
            }
            timeline.AddEvent(marker);
            return marker;
        }
        private static Rational<long> Fraction(long numerator, long denominator = 1) => new(numerator, denominator);

        [Fact(DisplayName = "A rate of 7/25 ticking every 5 adds exactly 7 over 25, using a leap year to make up what rounding lost")]
        public void LeapYearMakesUpWhatRoundingLost()
        {
            Timeline<int> timeline = new();
            RateManagedMeter<int, int> meter = new(timeline, 0, -1000, 1000);
            meter.Add(new ModInstance<int, int>(1, 5));  //The strongest, so the meter ticks every 5
            meter.Add(new ModInstance<int, int>(2, 25)); //Together 7/25, which is 1 and 2/5 per tick
            Assert.Equal((1, 5), (meter.Derivative, meter.DerivativeDenominator));

            (int value, LeapYearState leapYear) at10 = default, at15 = default, at20 = default;
            Marker(timeline, 10, () => at10 = (meter.CurrentValue, meter.CurrentLeapYear));
            Marker(timeline, 15, () => at15 = (meter.CurrentValue, meter.CurrentLeapYear));
            Marker(timeline, 20, () => at20 = (meter.CurrentValue, meter.CurrentLeapYear));
            Card<int, string> end = Marker(timeline, 25);

            RunUntil(timeline, end);

            //Two ordinary ticks, then the spillover gets to 1 during the third
            Assert.Equal((2, LeapYearState.None), at10);
            //The third tick lands as an ordinary one, and the leap year starts from there
            Assert.Equal((3, LeapYearState.Positive), at15);
            Assert.Equal((5, LeapYearState.Positive), at20);
            //Two leap ticks pay it all back, so the leap year is over
            Assert.Equal(7, meter.CurrentValue);
            Assert.Equal(Fraction(0), meter.CurrentSpilloverFraction);
            Assert.Equal(LeapYearState.None, meter.CurrentLeapYear);
            Assert.Equal(1, meter.Derivative);
            Assert.Equal(0, meter.MidAdvanceRateChanges);
        }
        [Fact(DisplayName = "A falling rate uses a negative leap year the same way")]
        public void NegativeLeapYearMirrorsPositive()
        {
            Timeline<int> timeline = new();
            RateManagedMeter<int, int> meter = new(timeline, 0, -1000, 1000);
            meter.Add(new ModInstance<int, int>(-1, 5));
            meter.Add(new ModInstance<int, int>(-2, 25));

            (int value, LeapYearState leapYear) at15 = default;
            Marker(timeline, 15, () => at15 = (meter.CurrentValue, meter.CurrentLeapYear));
            Card<int, string> end = Marker(timeline, 25);

            RunUntil(timeline, end);

            Assert.Equal((-3, LeapYearState.Negative), at15);
            Assert.Equal(-7, meter.CurrentValue);
            Assert.Equal(Fraction(0), meter.CurrentSpilloverFraction);
            Assert.Equal(LeapYearState.None, meter.CurrentLeapYear);
            Assert.Equal(0, meter.MidAdvanceRateChanges);
        }
        [Fact(DisplayName = "Over a long run the meter plus its spillover is exactly what the rate earned, and the spillover stays small")]
        public void LongRunLosesNothing()
        {
            Timeline<int> timeline = new();
            RateManagedMeter<int, int> meter = new(timeline, 0, -100000, 100000);
            meter.Add(new ModInstance<int, int>(7, 3)); //Ticks every 3
            meter.Add(new ModInstance<int, int>(1, 4)); //Together 31/12, which is 7 and 3/4 per tick
            Rational<long> largestSpillover = Fraction(0);
            for (int time = 3; time < 600; time += 3)
            {
                Marker(timeline, time, () =>
                {
                    Rational<long> spilloverNow = Rational<long>.Abs(meter.CurrentSpilloverFraction);
                    if (spilloverNow > largestSpillover)
                    {
                        largestSpillover = spilloverNow;
                    }
                });
            }
            Card<int, string> end = Marker(timeline, 600);

            RunUntil(timeline, end);

            //600 is a tick, so nothing is partway built up and the two should add up exactly
            Assert.Equal(0, meter.TimeSinceLastIncrement);
            Assert.Equal(Fraction(31 * 600, 12), Fraction(meter.CurrentValue) + meter.CurrentSpilloverFraction);
            Assert.True(largestSpillover < Fraction(2), $"Spillover got as large as {largestSpillover}");
            Assert.Equal(0, meter.MidAdvanceRateChanges);
        }
        [Fact(DisplayName = "A rate that needs no rounding never puts anything on the timeline")]
        public void ExactRateStaysQuiet()
        {
            Timeline<int> timeline = new();
            RateManagedMeter<int, int> meter = new(timeline, 0, -1000, 1000);
            meter.Add(new ModInstance<int, int>(5, 2));
            Card<int, string> end = Marker(timeline, 20);

            List<Okazo<int>> occurred = RunUntil(timeline, end);

            Assert.Equal([end], occurred);
            Assert.Equal(50, meter.CurrentValue);
            Assert.Equal(LeapYearState.None, meter.CurrentLeapYear);
        }
        [Fact(DisplayName = "A new tick rate that has to wait stops the timeline at the tick it is waiting for")]
        public void WaitingRateChangeStopsTheTimelineAtTheTick()
        {
            Timeline<int> timeline = new();
            RateManagedMeter<int, int> meter = new(timeline, 0, -100000, 100000);
            ModifierKey key = meter.Add(new ModInstance<int, int>(50, 10));
            //At 4 the tick has 6 left, and a tick rate of 7 isn't sooner than that, so it waits
            Card<int, string> change = Marker(timeline, 4, () => meter.Replace(key, new ModInstance<int, int>(70, 7)));
            (int value, int tickRate) at10 = default;
            Marker(timeline, 10, () => at10 = (meter.CurrentValue, meter.DerivativeDenominator));
            Card<int, string> end = Marker(timeline, 30);

            List<Okazo<int>> occurred = RunUntil(timeline, end);

            //The tick in progress landed at 10 with the 20 it had built up by 4 and 60 for the 6 after it, and the new schedule started there
            Assert.Equal((80, 7), at10);
            //Then ticks of 70 at 17 and 24
            Assert.Equal(220, meter.CurrentValue);
            Assert.Equal(6, meter.TimeSinceLastIncrement);
            Assert.False(meter.IsRateChangePending);
            //The timeline stopped at the tick by itself instead of the meter having to split an advance
            Assert.Equal(0, meter.MidAdvanceRateChanges);
            Assert.Equal(4, occurred.Count); //The change, the meter's own card at the tick, and the markers at 10 and 30
            Assert.Same(change, occurred[0]);
            Assert.Same(meter, Assert.IsType<Card<int, RateManagedMeter<int, int>>>(occurred[1]).Face);
        }
        [Fact(DisplayName = "When the modifiers go away mid-tick, the tick in progress lands with what it had built up and then the meter stops")]
        public void LastTickLandsThenTheMeterStops()
        {
            Timeline<int> timeline = new();
            RateManagedMeter<int, int> meter = new(timeline, 0, -100000, 100000);
            ModifierKey key = meter.Add(new ModInstance<int, int>(50, 10));
            Marker(timeline, 4, () => meter.Remove(key));
            Card<int, string> end = Marker(timeline, 30);

            RunUntil(timeline, end);

            Assert.Equal(20, meter.CurrentValue);
            Assert.Equal(0, meter.Derivative);
            Assert.False(meter.IsRateChangePending);
            Assert.Equal(Fraction(0), meter.CurrentSpilloverFraction);
            Assert.Equal(0, meter.MidAdvanceRateChanges);
        }
        [Fact(DisplayName = "A change partway through a tick lands that tick with what built up before and after it, and the ticks after that add the new amount")]
        public void TickLandsWithWhatBuiltUpOverIt()
        {
            Timeline<int> timeline = new();
            RateManagedMeter<int, int> meter = new(timeline, 0, -100000, 100000);
            ModifierKey key = meter.Add(new ModInstance<int, int>(10, 4));
            //3 of the first tick's 4 at 10 a tick is 7 and 1/2. The 1 left at 40 a tick is 10.
            Marker(timeline, 3, () => meter.Replace(key, new ModInstance<int, int>(40, 4)));
            (int value, Rational<long> spillover) at4 = default;
            Marker(timeline, 4, () => at4 = (meter.CurrentValue, meter.CurrentSpilloverFraction));
            Card<int, string> end = Marker(timeline, 8);

            RunUntil(timeline, end);

            //17 and 1/2 built up, so the tick adds 17 and the half it dropped is in the spillover
            Assert.Equal((17, Fraction(1, 2)), at4);
            Assert.Equal(57, meter.CurrentValue);
            Assert.Equal(40, meter.Derivative);
            Assert.False(meter.IsRateChangePending);
            Assert.Equal(0, meter.MidAdvanceRateChanges);
        }
        [Fact(DisplayName = "Several changes during one tick each count for the time they lasted")]
        public void EachChangeCountsForTheTimeItLasted()
        {
            Timeline<int> timeline = new();
            RateManagedMeter<int, int> meter = new(timeline, 0, -100000, 100000);
            ModifierKey key = meter.Add(new ModInstance<int, int>(10, 4));
            Marker(timeline, 1, () => meter.Replace(key, new ModInstance<int, int>(20, 4)));
            Marker(timeline, 3, () => meter.Replace(key, new ModInstance<int, int>(40, 4)));
            Card<int, string> end = Marker(timeline, 4);

            RunUntil(timeline, end);

            //2 and 1/2 for the first 1, 10 for the next 2 and 10 for the last 1
            Assert.Equal(22, meter.CurrentValue);
            Assert.Equal(Fraction(1, 2), meter.CurrentSpilloverFraction);
            Assert.Equal(0, meter.MidAdvanceRateChanges);
        }
        [Fact(DisplayName = "A modifier added and removed between two ticks still delivers what it built up, when the tick lands")]
        public void AddedAndRemovedBetweenTicks()
        {
            Timeline<int> timeline = new();
            RateManagedMeter<int, int> meter = new(timeline, 0, -100000, 100000);
            meter.Add(new ModInstance<int, int>(8, 4));
            ModifierKey shortLived = default;
            Marker(timeline, 1, () => shortLived = meter.Add(new ModInstance<int, int>(40, 4)));
            (int value, int derivative) at3 = default;
            Marker(timeline, 3, () =>
            {
                meter.Remove(shortLived);
                at3 = (meter.CurrentValue, meter.Derivative);
            });
            Card<int, string> end = Marker(timeline, 8);

            RunUntil(timeline, end);

            //Nothing lands early. The tick at 4 carries the 8 it would have added anyway and 20 for the 2 the other modifier lasted.
            Assert.Equal((0, 28), at3);
            Assert.Equal(36, meter.CurrentValue); //That tick, and an ordinary 8 at 8
            Assert.Equal(Fraction(0), meter.CurrentSpilloverFraction);
            Assert.Equal(0, meter.MidAdvanceRateChanges);
        }
        [Fact(DisplayName = "On a floating point timeline, a change a hair before a tick lands lets the tick land as it was and starts from the next one")]
        public void ChangeAHairBeforeATick()
        {
            Timeline<double> timeline = new();
            RateManagedMeter<double, int> meter = new(timeline, 0, -100000, 100000);
            ModifierKey key = meter.Add(new ModInstance<double, int>(10, 1.0));
            //The largest double below 1, so the first tick has too little time left to be worth anything at any rate
            Marker(timeline, 0.9999999999999999, () => meter.Replace(key, new ModInstance<double, int>(20, 1.0)));
            Card<double, string> end = Marker(timeline, 2.5);

            RunUntil(timeline, end);

            Assert.Equal(30, meter.CurrentValue); //10 at 1, then 20 at 2
            Assert.Equal(Fraction(0), meter.CurrentSpilloverFraction);
        }
        [Fact(DisplayName = "When a leap year event and the meter's tick card are due at the same moment, the tick card goes first")]
        public void TickCardGoesBeforeALeapYearEvent()
        {
            Timeline<int> timeline = new();
            RateManagedMeter<int, int> meter = new(timeline, 0, -1000, 1000);
            ModifierKey key = meter.Add(new ModInstance<int, int>(1, 5));
            meter.Add(new ModInstance<int, int>(2, 25)); //7/25 together. The leap year that makes up for the rounding ends at 25, on a tick
            //Replacing a modifier with the same one leaves the rate alone, but as a change partway through a tick it has the meter keep a tick card at 25
            Marker(timeline, 22, () => meter.Replace(key, new ModInstance<int, int>(1, 5)));
            Card<int, string> end = Marker(timeline, 26);

            List<Okazo<int>> occurred = RunUntil(timeline, end);

            int tickCard = occurred.FindLastIndex(okazo => okazo is Card<int, RateManagedMeter<int, int>>);
            int leapYearEnd = occurred.FindLastIndex(okazo => okazo is ReachThresholdEvent<int, Rational<long>>);
            Assert.True(tickCard >= 0, "The tick card at 25 never occurred");
            Assert.True(leapYearEnd >= 0, "The leap year's end event never occurred");
            Assert.True(tickCard < leapYearEnd, "The leap year's end event occurred before the tick card");
            Assert.Equal(7, meter.CurrentValue);
            Assert.Equal(LeapYearState.None, meter.CurrentLeapYear);
        }
        [Fact(DisplayName = "What a cancelled tick had built up goes into a blend, not a leap year, when it divides evenly")]
        public void CancelledTickDoesNotStartALeapYearWhenItBlendsEvenly()
        {
            Timeline<int> timeline = new();
            RateManagedMeter<int, int> meter = new(timeline, 0, -100000, 100000);
            ModifierKey key = meter.Add(new ModInstance<int, int>(70, 7));
            //At 4 the tick has 3 left, and a tick rate of 2 is sooner than that, so the tick is cancelled with 40 built up.
            //3 time at a tick every 2 is 2 ticks, so each of those carries 20 extra.
            Marker(timeline, 4, () => meter.Replace(key, new ModInstance<int, int>(8, 2)));
            (int value, LeapYearState leapYear, int perTick, Rational<long> spillover) at5 = default;
            Marker(timeline, 5, () => at5 = (meter.CurrentValue, meter.CurrentLeapYear, meter.Derivative, meter.CurrentSpilloverFraction));
            Card<int, string> end = Marker(timeline, 10);

            RunUntil(timeline, end);

            //Nothing has landed yet at 5, and none of it had to go to the spillover
            Assert.Equal((0, LeapYearState.None, 28, Fraction(0)), at5);
            //Ticks of 28 at 6 and 8, then an ordinary 8 at 10
            Assert.Equal(64, meter.CurrentValue);
            Assert.Equal(Fraction(0), meter.CurrentSpilloverFraction);
            Assert.Equal(0, meter.MidAdvanceRateChanges);
        }
        [Fact(DisplayName = "On a whole-number timeline, a leap year whose end comes early while the spillover is still at -1 ends once, and the spillover is paid back without it")]
        public void EarlyEndDoesNotRestartTheLeapYear()
        {
            Timeline<int> timeline = new();
            RateManagedMeter<int, int> meter = new(timeline, 1000, 0, 10000);
            ModifierKey fast = meter.Add(new ModInstance<int, int>(-10, 1)); //The strongest, so the meter ticks every 1
            ModifierKey slow = meter.Add(new ModInstance<int, int>(-1, 3));  //Together -31/3, so each tick of -10 leaves 1/3 behind
            Card<int, string> at3 = Marker(timeline, 3);
            RunUntil(timeline, at3);
            timeline.SetOpen();
            //The spillover has just got to -1, and the negative leap year started with the tick that begins here
            Assert.Equal(Fraction(-1), meter.CurrentSpilloverFraction);
            Assert.Equal(LeapYearState.Negative, meter.CurrentLeapYear);

            //Now 21/2 the other way. In the negative leap year a tick adds 9, so the spillover rises by 3/2 per time unit
            //and would be back at 0 in 2/3 of one. On this timeline that is no time at all, so the end event occurs straight away at -1.
            meter.Remove(fast);
            meter.Remove(slow);
            meter.Add(new ModInstance<int, int>(10, 1));
            meter.Add(new ModInstance<int, int>(1, 2));
            Card<int, string> at7 = Marker(timeline, 4); //4 from now
            MostRecentEventHolder<int> reached = new();
            at7.Occurring += reached.OnTrigger;
            int steps = 0;
            while (reached.MostRecentEvent is null)
            {
                foreach (StepReport<int> _ in timeline.TakeSteps())
                {
                    Assert.True(++steps < 1000, "The leap year events kept setting each other off.");
                }
                timeline.SetOpen();
            }

            //-31 over the first 3 and +42 over the next 4
            Assert.Equal(Fraction(1011), Fraction(meter.CurrentValue) + meter.CurrentSpilloverFraction);
            Assert.True(Rational<long>.Abs(meter.CurrentSpilloverFraction) < Fraction(2), $"Spillover ended at {meter.CurrentSpilloverFraction}");
            Assert.Equal(0, meter.MidAdvanceRateChanges);
        }
        [Fact(DisplayName = "On a whole-number timeline only one leap year event occurs for a meter at any one moment, so a source joining partway through a slower tick can't set them off forever")]
        public void OneLeapYearEventPerMoment()
        {
            Timeline<int> timeline = new();
            RateManagedMeter<int, int> meter = new(timeline, 0, -1000, 1000);
            meter.Add(new ModInstance<int, int>(3, 3));
            //At 1 the tick has built up 1. Joined by -2 every 1, the meter ticks every 1 and loses 1 per time unit from then on.
            //The 1 that was built up starts a positive leap year, whose end is under 1 time unit away, which on this timeline is now.
            //Ending it there leaves the spillover where it was, which would start it again, and so on without the timeline moving.
            Marker(timeline, 1, () => meter.Add(new ModInstance<int, int>(-2, 1)));
            int at3 = 0;
            Marker(timeline, 3, () => at3 = meter.CurrentValue);
            Card<int, string> end = Marker(timeline, 14);
            MostRecentEventHolder<int> reached = new();
            end.Occurring += reached.OnTrigger;
            Dictionary<int, int> leapYearEventsAt = [];
            int clock = 0;
            int steps = 0;
            while (reached.MostRecentEvent is null)
            {
                foreach (StepReport<int> report in timeline.TakeSteps())
                {
                    Assert.True(++steps < 2000, "The leap year events kept setting each other off.");
                    clock += report.AdvanceAmount;
                    if (report.OccurredEvent is LeapYearEvent<int, int>)
                    {
                        leapYearEventsAt[clock] = leapYearEventsAt.GetValueOrDefault(clock) + 1;
                    }
                }
                timeline.SetOpen();
            }

            Assert.NotEmpty(leapYearEventsAt);
            Assert.All(leapYearEventsAt.Values, count => Assert.Equal(1, count));
            //1 built up by 1 and then -1 per time unit, so 2 less the time
            Assert.Equal(-1, at3);
            Assert.Equal(-12, meter.CurrentValue);
            Assert.Equal(Fraction(0), meter.CurrentSpilloverFraction);
        }
        [Fact(DisplayName = "On a whole-number timeline, a held leap year event that would be due now is due in 1 instead, and is due once the timeline has moved and the spillover has got to its threshold")]
        public void HeldLeapYearEventWaitsForTimeToMove()
        {
            Timeline<int> timeline = new();
            LinearContinuousMeter<int, Rational<long>> spillover = new(timeline, Fraction(1, 2), Fraction(-10), Fraction(10));
            spillover.SetDerivative(Fraction(3, 4)); //At 1 in 2/3 of a time unit, which on this timeline is now
            LeapYearEvent<int, int> start = new(spillover, Fraction(1), PriorityRank.MeterBookkeeping, timeline) { Direction = ThresholdDirection.Up };
            Assert.Equal(new TimeOrNever<int>(0), start.TimeRemaining);

            start.HoldUntilTimeMoves = true;
            Assert.Equal(new TimeOrNever<int>(1), start.TimeRemaining);

            //The timeline moves by 0 for each event at the same moment. That isn't time moving.
            spillover.OnAdvance(timeline, 0);
            start.OnAdvance(timeline, 0);
            Assert.True(start.HoldUntilTimeMoves);
            Assert.Equal(new TimeOrNever<int>(1), start.TimeRemaining);

            spillover.OnAdvance(timeline, 1);
            start.OnAdvance(timeline, 1);
            Assert.Equal(Fraction(5, 4), spillover.CurrentValue);
            Assert.False(start.HoldUntilTimeMoves);
            Assert.Equal(new TimeOrNever<int>(0), start.TimeRemaining);

            //It stays due while other events at this new moment occur first
            spillover.OnAdvance(timeline, 0);
            start.OnAdvance(timeline, 0);
            Assert.Equal(new TimeOrNever<int>(0), start.TimeRemaining);
        }
        [Fact(DisplayName = "A held leap year event is still due at once when an instant change takes the spillover over its threshold")]
        public void HeldLeapYearEventStillAnswersAnInstantChange()
        {
            Timeline<int> timeline = new();
            LinearContinuousMeter<int, Rational<long>> spillover = new(timeline, Fraction(1, 2), Fraction(-10), Fraction(10));
            LeapYearEvent<int, int> start = new(spillover, Fraction(1), PriorityRank.MeterBookkeeping, timeline)
            {
                Direction = ThresholdDirection.Up,
                HoldUntilTimeMoves = true
            };
            Assert.True(start.TimeRemaining.IsNever); //The spillover isn't moving

            spillover.AddInstantChange(Fraction(1));

            Assert.Equal(new TimeOrNever<int>(0), start.TimeRemaining);
        }
        [Fact(DisplayName = "On a floating point timeline holding a leap year event changes nothing, since its time is never rounded down to now")]
        public void HoldingDoesNothingOnAFloatingPointTimeline()
        {
            Timeline<double> timeline = new();
            LinearContinuousMeter<double, Rational<long>> spillover = new(timeline, Fraction(1), Fraction(-10), Fraction(10));
            spillover.SetDerivative(Fraction(1, 4));
            LeapYearEvent<double, int> start = new(spillover, Fraction(1), PriorityRank.MeterBookkeeping, timeline)
            {
                Direction = ThresholdDirection.Up,
                HoldUntilTimeMoves = true
            };

            //On the threshold, so due now, held or not
            Assert.Equal(new TimeOrNever<double>(0), start.TimeRemaining);
        }
        [Fact(DisplayName = "A clone of a held leap year event is held too")]
        public void CloneOfAHeldLeapYearEventIsHeld()
        {
            Timeline<int> timeline = new();
            LinearContinuousMeter<int, Rational<long>> spillover = new(timeline, Fraction(1, 2), Fraction(-10), Fraction(10));
            spillover.SetDerivative(Fraction(3, 4));
            LeapYearEvent<int, int> start = new(spillover, Fraction(1), PriorityRank.MeterBookkeeping, timeline)
            {
                Direction = ThresholdDirection.Up,
                HoldUntilTimeMoves = true
            };
            timeline.AddEvent(start);
            CloneContext context = new();
            timeline.Clone(context);

            Assert.True(context.TryGet(start, out ReachThresholdEvent<int, Rational<long>> clone));
            LeapYearEvent<int, int> startClone = Assert.IsType<LeapYearEvent<int, int>>(clone);
            Assert.True(startClone.HoldUntilTimeMoves);
            Assert.Equal(new TimeOrNever<int>(1), startClone.TimeRemaining);
        }
        [Fact(DisplayName = "On a floating point timeline a leap year can end partway through a tick, and nothing is lost")]
        public void FloatingPointTimelineLosesNothing()
        {
            Timeline<double> timeline = new();
            RateManagedMeter<double, int> meter = new(timeline, 0, -100000, 100000);
            meter.Add(new ModInstance<double, int>(1, 0.5)); //Ticks every half
            meter.Add(new ModInstance<double, int>(1, 4));   //Together 9/4, which is 1 and 1/8 per tick
            Card<double, string> end = Marker(timeline, 8.0);

            List<Okazo<double>> occurred = RunUntil(timeline, end);

            Assert.Equal(0.0, meter.TimeSinceLastIncrement);
            Assert.Equal(Fraction(18), Fraction(meter.CurrentValue) + meter.CurrentSpilloverFraction);
            Assert.True(Rational<long>.Abs(meter.CurrentSpilloverFraction) < Fraction(2), $"Spillover ended at {meter.CurrentSpilloverFraction}");
            Assert.Equal(0, meter.MidAdvanceRateChanges);
            Assert.True(occurred.Count > 1, "Expected leap year events to occur along the way");
        }
    }
}
