using Combat;
using Rationalz;
namespace Combat_Test;

/// <summary>
/// Tests for the two RNGs: the real one giving the same results from the same seed, and the one for simulations not being random at all.
/// </summary>
/// <remarks>Claude written, Romaji approved</remarks>
public class CombatRngTests
{
    [Fact(DisplayName = "The generator gives exactly the numbers xoshiro256** gives from a state filled by SplitMix64, so a seed means the same fight on any version of .NET")]
    public void GeneratorIsPinned()
    {
        //Worked out separately from the reference versions of both, for the seed 1234567
        Xoshiro256StarStar generator = new(1234567UL);

        Assert.Equal(3504822795582309479UL, generator.NextUInt64());
        Assert.Equal(1819558768956484042UL, generator.NextUInt64());
        Assert.Equal(1250851346055027673UL, generator.NextUInt64());
        Assert.Equal(16940231675099994102UL, generator.NextUInt64());
        //And what the combat's own RNG makes of a seed, which is what a recorded fight depends on
        SeededCombatRng rng = new(42);
        Assert.Equal([43, 3, 10, 94, 77, 85], Enumerable.Range(0, 6).Select(_ => rng.RandInRange(1, 100, ReasonForRNG.Nonspecific)));
    }
    [Fact(DisplayName = "A bounded pick is never at or above its bound, comes out the same from the same seed, and refuses a bound of 0")]
    public void BoundedPick()
    {
        Xoshiro256StarStar first = new(7UL);
        Xoshiro256StarStar second = new(7UL);
        for (int i = 0; i < 200; i++)
        {
            ulong picked = first.NextBelow(6);
            Assert.InRange(picked, 0UL, 5UL);
            Assert.Equal(picked, second.NextBelow(6));
            Assert.InRange(first.NextDouble(), 0.0, 0.9999999999999999);
            second.NextDouble();
        }
        Assert.Throws<ArgumentOutOfRangeException>(() => first.NextBelow(0));
    }
    [Fact(DisplayName = "Two real RNGs made with the same seed give the same results in the same order")]
    public void SameSeedSameResults()
    {
        SeededCombatRng first = new(42);
        SeededCombatRng second = new(42);
        for (int i = 0; i < 50; i++)
        {
            Assert.Equal(first.Roll(0.5, ReasonForRNG.Nonspecific), second.Roll(0.5, ReasonForRNG.Nonspecific));
            Assert.Equal(first.RandInRange(1, 100, ReasonForRNG.DelaySize), second.RandInRange(1, 100, ReasonForRNG.DelaySize));
            Assert.Equal(first.GetHitQuality(1.0), second.GetHitQuality(1.0));
        }
    }
    [Fact(DisplayName = "A real roll at 1 or more always succeeds, at 0 or less always fails, and a failed roll counts for nothing")]
    public void RealRollEnds()
    {
        SeededCombatRng rng = new(7);
        for (int i = 0; i < 20; i++)
        {
            Assert.True(rng.Roll(1, ReasonForRNG.HitRoll));
            Assert.True(rng.Roll(1.5, ReasonForRNG.HitRoll));
            Assert.False(rng.Roll(0, ReasonForRNG.HitRoll));
            Assert.False(rng.Roll(-1, ReasonForRNG.HitRoll));
        }
        Assert.Throws<ArgumentException>(() => rng.Roll(double.NaN, ReasonForRNG.HitRoll));
        Assert.Equal(Rational<long>.Zero, rng.FuzzyOutcome(0.5, ReasonForRNG.AdditionalNegativeEffect));
    }
    [Fact(DisplayName = "A hit rate of 200% is always a Direct Hit and a hit rate of 0 is always a Barely")]
    public void HitQualityAtTheEnds()
    {
        SeededCombatRng rng = new(7);
        for (int i = 0; i < 20; i++)
        {
            Assert.Equal(HitQuality.Direct, rng.GetHitQuality(2));
            Assert.Equal(HitQuality.Direct, rng.GetHitQuality(3));
            Assert.Equal(HitQuality.Barely, rng.GetHitQuality(0));
        }
    }
    [Fact(DisplayName = "A real whole-number range can give both of its ends and nothing outside them")]
    public void WholeRangeIncludesBothEnds()
    {
        SeededCombatRng rng = new(7);
        HashSet<int> seen = [];
        for (int i = 0; i < 200; i++)
        {
            seen.Add(rng.RandInRange(3, 5, ReasonForRNG.BonusDamage));
        }
        Assert.Equal([3, 4, 5], seen.Order());
        Assert.Throws<ArgumentException>(() => rng.RandInRange(5, 3, ReasonForRNG.BonusDamage));
    }
    [Fact(DisplayName = "In a simulation an attack's single roll to hit always hits, every hit is Normal, and a range gives its middle")]
    public void SimulationIsNotRandom()
    {
        SimulationRng rng = new(new SeededCombatRng(1));

        Assert.True(rng.Roll(0.01, ReasonForRNG.HitRoll));
        Assert.False(rng.Roll(0, ReasonForRNG.HitRoll));
        Assert.Equal(HitQuality.Normal, rng.GetHitQuality(2));
        Assert.Equal(HitQuality.Normal, rng.GetHitQuality(0.1));
        Assert.Equal(1000, rng.RandInRange(900, 1100, ReasonForRNG.BonusDamage));
        Assert.Equal(1.5, rng.RandInRange(1.0, 2.0, ReasonForRNG.DelaySize));
    }
    [Fact(DisplayName = "In a simulation a chance happens only at or above the guaranteed chance, and one below it counts for its own share")]
    public void SimulationChanceThreshold()
    {
        SimulationRng usual = new(new SeededCombatRng(1));
        SimulationRng lenient = new(new SeededCombatRng(1), 0.5);

        Assert.Equal(0.9, usual.GuaranteedChance);
        Assert.True(usual.Roll(0.9, ReasonForRNG.AdditionalNegativeEffect));
        Assert.False(usual.Roll(0.75, ReasonForRNG.AdditionalNegativeEffect));
        Assert.True(lenient.Roll(0.75, ReasonForRNG.AdditionalNegativeEffect));
        Assert.Equal(new Rational<long>(3, 4), usual.FuzzyOutcome(0.75, ReasonForRNG.AdditionalNegativeEffect));
        //An attack's single roll to hit never counts in part
        Assert.Equal(Rational<long>.Zero, usual.FuzzyOutcome(0.75, ReasonForRNG.HitRoll));
        //One hit of several is a chance like any other: sure at or above the guaranteed chance, and a share below it
        Assert.True(usual.Roll(0.95, ReasonForRNG.HitRollOfMultihit));
        Assert.False(usual.Roll(0.75, ReasonForRNG.HitRollOfMultihit));
        Assert.Equal(new Rational<long>(3, 4), usual.FuzzyOutcome(0.75, ReasonForRNG.HitRollOfMultihit));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SimulationRng(new SeededCombatRng(1), 0));
    }
    [Fact(DisplayName = "A simulation's decisions come from the real RNG it was made with, even through a simulation of a simulation")]
    public void SimulationDecisionsAreReal()
    {
        SeededCombatRng real = new(99);
        SeededCombatRng same = new(99);
        SimulationRng nested = new(new SimulationRng(real));

        Assert.Same(real, nested.Decisions);
        for (int i = 0; i < 20; i++)
        {
            Assert.Equal(same.RandInRange(0, 1000, ReasonForRNG.AIDecisionMaking), nested.RandInRange(0, 1000, ReasonForRNG.AIDecisionMaking));
        }
    }
}
