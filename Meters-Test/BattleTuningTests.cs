using CoreMetrics;
using Meters;
using Rationalz;
using System.Runtime.CompilerServices;
using Timeline;
using Timeline.OkazoOptionalProperties;
namespace Meters_Test;

/// <summary>
/// Tests for choosing the tuning in use: a set the engine can't work with is refused, a set in use is what every value reads,
/// it can't change while something holds it, and the one value a meter used to keep for itself follows a change.
/// </summary>
/// <remarks>Claude written, Romaji approved.</remarks>
[Collection(TuningCollection.Name)]
public class BattleTuningTests
{
    /// <summary>
    /// Holds the tuning for as long as it is told to.
    /// </summary>
    private sealed class Holder : IHoldsTuning
    {
        public bool IsHoldingTuning { get; set; } = true;
    }
    [Fact(DisplayName = "A set with a number the engine can't work with is refused, saying which, and the set in use stays")]
    public void RefusesNumbersThatCantWork()
    {
        TuningValues before = BattleTuning.Current;
        TuningValues broken = TuningValues.Initial with { MinDefense = Rational<long>.Zero, MinHitRate = new(3, 1) };

        ArgumentException refused = Assert.Throws<ArgumentException>(() => BattleTuning.Use(broken));

        Assert.Contains(nameof(TuningValues.MinDefense), refused.Message);
        Assert.Contains(nameof(TuningValues.MinHitRate), refused.Message);
        Assert.Equal(2, broken.Problems().Count);
        Assert.Empty(TuningValues.Initial.Problems());
        Assert.Same(before, BattleTuning.Current);
    }
    [Fact(DisplayName = "A set put in use is what every value reads, the two constants stay, and the initial set comes back when it is put back")]
    public void UseChangesWhatIsRead()
    {
        TuningValues changed = TuningValues.Initial with { GuardHealDuration = new(25, 1), FirstTurnDelay = new(15, 1), DirectBonus = new(1, 2) };
        Rational<long> floor = BattleTuning.GuardBrokenFloor;
        try
        {
            BattleTuning.Use(changed);

            Assert.Same(changed, BattleTuning.Current);
            Assert.Equal(new Rational<long>(25, 1), BattleTuning.GuardHealDuration);
            Assert.Equal(new Rational<long>(15, 1), BattleTuning.FirstTurnDelay);
            Assert.Equal(new Rational<long>(1, 2), BattleTuning.DirectBonus);
            //Not changed by this set
            Assert.Equal(TuningValues.Initial.StandardDelay, BattleTuning.StandardDelay);
            Assert.Equal(floor, BattleTuning.GuardBrokenFloor);
        }
        finally
        {
            BattleTuning.Use(TuningValues.Initial);
        }
        Assert.Equal(TuningValues.Initial.GuardHealDuration, BattleTuning.GuardHealDuration);
    }
    [Fact(DisplayName = "The tuning can't change while something holds it, can once it stops holding, and something dropped without stopping stops counting once it is collected")]
    public void HoldingStopsChanges()
    {
        TuningValues changed = TuningValues.Initial with { StandardDelay = new(12, 1) };
        //Anything other tests left behind is collected first, so that only what this test holds counts
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Holder holder = new();
        BattleTuning.Hold(holder);
        try
        {
            Assert.True(BattleTuning.IsHeld);
            Assert.Throws<InvalidOperationException>(() => BattleTuning.Use(changed));
            Assert.Same(TuningValues.Initial, BattleTuning.Current);

            holder.IsHoldingTuning = false;

            Assert.False(BattleTuning.IsHeld);
            BattleTuning.Use(changed);
            Assert.Same(changed, BattleTuning.Current);

            HoldWithSomethingDropped();
            Assert.True(BattleTuning.IsHeld);
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            Assert.False(BattleTuning.IsHeld);
        }
        finally
        {
            holder.IsHoldingTuning = false;
            BattleTuning.Use(TuningValues.Initial);
        }
    }
    /// <summary>
    /// Holds the tuning with something nothing keeps a reference to. In a method of its own and not inlined, so the reference is gone when it returns.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void HoldWithSomethingDropped()
    {
        BattleTuning.Hold(new Holder());
    }
    [Fact(DisplayName = "A meter leaches at the SpilloverLeachTime in use, not the one there was when the meter type was first used")]
    public void LeachFollowsTheTuning()
    {
        //Leaving something in the spillover the same way RateManagedMeterLeachTests does, first under the initial tuning, then under a changed one
        foreach (int leachTime in new[] { 50, 20 })
        {
            try
            {
                BattleTuning.Use(TuningValues.Initial with { SpilloverLeachTime = new(leachTime, 1) });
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

                Assert.True(meter.IsLeaching);
                Assert.Equal((-1, leachTime), (meter.Derivative, meter.DerivativeDenominator));
            }
            finally
            {
                BattleTuning.Use(TuningValues.Initial);
            }
        }
    }
}
