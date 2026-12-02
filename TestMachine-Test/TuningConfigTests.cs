using CoreMetrics;
using Rationalz;
using TestMachine;
namespace TestMachine_Test;

/// <summary>
/// Tests for reading a ruleset from JSON: what it leaves out is the initial number, exact numbers in any form, a warning for a time that isn't whole,
/// and refusing a key that isn't a number it has or a number that can't work. TuningConfig is TestMachine's, since choosing the tuning is up to whatever runs the fights.
/// </summary>
/// <remarks>Claude written, Romaji approved</remarks>
public class TuningConfigTests
{
    [Fact(DisplayName = "A ruleset only says what it changes: the rest is the initial numbers, and its numbers can be whole, decimal or a fraction")]
    public void ReadsWhatItChanges()
    {
        TuningConfig config = TuningConfig.Parse("""
            // Comments and trailing commas, like a fight's config
            {
              "guardHealDuration": 30,
              "directBonus": "1/2",
              "barelyMultiplier": 0.6,
            }
            """);

        Assert.Equal(new Rational<long>(30, 1), config.Values.GuardHealDuration);
        Assert.Equal(new Rational<long>(1, 2), config.Values.DirectBonus);
        Assert.Equal(new Rational<long>(3, 5), config.Values.BarelyMultiplier);
        Assert.Equal(TuningValues.Initial.FirstTurnDelay, config.Values.FirstTurnDelay);
        Assert.Equal(TuningValues.Initial.MinDefense, config.Values.MinDefense);
        Assert.Empty(config.Warnings);
        Assert.Equal(TuningValues.Initial, TuningConfig.Parse("{}").Values);
    }
    [Fact(DisplayName = "A length of time that isn't a whole number is kept, with a warning of the whole number a whole-number timeline uses: rounded down, or up for the leach time")]
    public void WarnsOfTimesThatArentWhole()
    {
        TuningConfig config = TuningConfig.Parse("""{ "firstTurnDelay": "25/2", "accuracyBonusMax": "5/2" }""");

        Assert.Equal(new Rational<long>(25, 2), config.Values.FirstTurnDelay);
        //Only lengths of time are warned about
        string warning = Assert.Single(config.Warnings);
        Assert.Contains("firstTurnDelay", warning);
        Assert.Contains("uses 12 (rounded down)", warning);
        //The leach time is rounded up where it is used, so its warning says so
        Assert.Contains("uses 13 (rounded up)", Assert.Single(TuningConfig.Parse("""{ "spilloverLeachTime": "25/2" }""").Warnings));
    }
    [Fact(DisplayName = "A ruleset's goal is kept as text and sets no number, an empty one is no goal, and one that isn't text is refused")]
    public void ReadsTheGoal()
    {
        TuningConfig config = TuningConfig.Parse("""{ "goal": " Do Guards matter if they're back at once? ", "guardHealDuration": 1 }""");

        Assert.Equal("Do Guards matter if they're back at once?", config.Goal);
        Assert.Equal(["guardHealDuration"], config.Sets.Keys);
        Assert.Null(TuningConfig.Parse("""{ "goal": "" }""").Goal);
        Assert.Null(TuningConfig.Parse("{}").Goal);
        Assert.Equal(TuningValues.Initial, TuningConfig.Parse("""{ "goal": "Nothing changes" }""").Values);
        Assert.Contains("goal", Assert.Throws<FormatException>(() => TuningConfig.Parse("""{ "goal": 3 }""")).Message);
    }
    [Fact(DisplayName = "A key that isn't a number a ruleset has, the two constants included, and a number that can't work are refused, saying which")]
    public void RefusesWhatItCantUse()
    {
        Assert.Contains("guardHealDurration", Assert.Throws<FormatException>(() => TuningConfig.Parse("""{ "guardHealDurration": 30 }""")).Message);
        Assert.Contains("guardBrokenFloor", Assert.Throws<FormatException>(() => TuningConfig.Parse("""{ "guardBrokenFloor": -5 }""")).Message);
        Assert.Contains(nameof(TuningValues.MinDefense), Assert.Throws<FormatException>(() => TuningConfig.Parse("""{ "minDefense": 0 }""")).Message);
        Assert.Throws<FormatException>(() => TuningConfig.Parse("""{ "standardDelay": "soon" }"""));
        Assert.Throws<FormatException>(() => TuningConfig.Parse("""[ 1, 2 ]"""));
    }
}
