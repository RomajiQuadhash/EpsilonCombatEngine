using CoreMetrics;
using ScenarioLoading;
namespace ScenarioLoading_Test;

/// <summary>
/// Tests that the rulesets that come with TestMachine, the files in tuning/, can all be used: each reads, has only numbers that work, and warns of nothing.
/// They are read from the build folder, where the tuning folder is copied with the program.
/// </summary>
/// <remarks>copilot rewritten, romaji approved</remarks>
public class RulesetFilesTests
{
    [Fact(DisplayName = "Every ruleset in tuning/ reads with numbers that work and no warnings, initial and current are the initial numbers, and none is the same as another")]
    public void EveryRulesetCanBeUsed()
    {
        Rulesets rulesets = Rulesets.Find();
        List<TuningValues> read = [];

        foreach (string name in rulesets.Names)
        {
            TuningConfig? ruleset = rulesets.Load(name, out string? problem);
            Assert.True(ruleset is not null, $"{name}: {problem}");
            Assert.True(ruleset.Warnings.Count == 0, $"{name}: {string.Join("; ", ruleset.Warnings)}");
            Assert.Empty(ruleset.Values.Problems());
            read.Add(ruleset.Values);
        }

        Assert.Contains(Rulesets.InitialName, rulesets.Names);
        Assert.Contains("current", rulesets.Names);
        Assert.True(rulesets.Names.Count >= 20, $"Only {rulesets.Names.Count} rulesets were found");
        Assert.Equal(TuningValues.Initial, rulesets.Load(Rulesets.InitialName, out _)!.Values);
        //Besides initial and current, which start out the same, each ruleset tries something no other does
        Assert.Equal(read.Count - 1, read.Distinct().Count());
    }
}
