using CoreMetrics;
using Rationalz;
using ScenarioLoading;
namespace ScenarioLoading_Test;

/// <summary>
/// Tests for fusing rulesets: rulesets that change different numbers make one with all their changes,
/// and a fusion where two set the same number, one is named twice, or the numbers together can't work is refused, saying why.
/// </summary>
/// <remarks>copilot rewritten, romaji approved</remarks>
public class RulesetFusionTests
{
    [Fact(DisplayName = "Fusing rulesets that change different numbers makes every change each makes, and leaves the rest initial")]
    public void FusesWhatEachChanges()
    {
        TuningConfig guard = TuningConfig.Parse("""{ "guardScale": 2, "guardHealDuration": 40 }""");
        TuningConfig hits = TuningConfig.Parse("""{ "directBonus": "1/2" }""");

        TuningConfig fused = TuningConfig.Fuse([("guard", guard), ("hits", hits)]);

        Assert.Equal(new Rational<long>(2, 1), fused.Values.GuardScale);
        Assert.Equal(new Rational<long>(40, 1), fused.Values.GuardHealDuration);
        Assert.Equal(new Rational<long>(1, 2), fused.Values.DirectBonus);
        Assert.Equal(TuningValues.Initial.BarelyMultiplier, fused.Values.BarelyMultiplier);
        Assert.Equal(3, fused.Sets.Count);
        Assert.Empty(fused.Warnings);
    }
    [Fact(DisplayName = "Two rulesets that set the same number aren't fused, even when they set it the same, and the refusal names both and the number")]
    public void RefusesTwoThatSetTheSameNumber()
    {
        TuningConfig brittle = TuningConfig.Parse("""{ "guardScale": 2 }""");
        TuningConfig brawl = TuningConfig.Parse("""{ "guardScale": 2, "directBonus": "1/2" }""");

        string message = Assert.Throws<FormatException>(() => TuningConfig.Fuse([("brittle", brittle), ("brawl", brawl)])).Message;

        Assert.Contains("brittle and brawl both set guardScale", message);
    }
    [Fact(DisplayName = "The same ruleset named twice isn't fused with itself")]
    public void RefusesOneNamedTwice()
    {
        TuningConfig brittle = TuningConfig.Parse("""{ "guardScale": 2 }""");

        Assert.Contains("brittle", Assert.Throws<FormatException>(() => TuningConfig.Fuse([("brittle", brittle), ("brittle", brittle)])).Message);
    }
    [Fact(DisplayName = "Rulesets that each work alone but not together are refused, saying which numbers clash")]
    public void RefusesNumbersThatCantWorkTogether()
    {
        //Alone, each is fine against the initial numbers. Together the lowest hit rate is above the highest
        TuningConfig floor = TuningConfig.Parse("""{ "minHitRate": "1/2" }""");
        TuningConfig ceiling = TuningConfig.Parse("""{ "maxHitRate": "1/4" }""");

        string message = Assert.Throws<FormatException>(() => TuningConfig.Fuse([("floor", floor), ("ceiling", ceiling)])).Message;

        Assert.Contains(nameof(TuningValues.MinHitRate), message);
    }
    [Fact(DisplayName = "A fusion keeps each ruleset's warning for a length of time that isn't whole")]
    public void KeepsWarnings()
    {
        TuningConfig start = TuningConfig.Parse("""{ "firstTurnDelay": "25/2" }""");
        TuningConfig hits = TuningConfig.Parse("""{ "directBonus": "1/2" }""");

        TuningConfig fused = TuningConfig.Fuse([("start", start), ("hits", hits)]);

        Assert.Contains("firstTurnDelay", Assert.Single(fused.Warnings));
    }
    [Fact(DisplayName = "A fusion's goal is the goal of each of its rulesets that has one, by name")]
    public void KeepsEachGoal()
    {
        TuningConfig guard = TuningConfig.Parse("""{ "goal": "Do Guards matter if they're back at once?", "guardHealDuration": 1 }""");
        TuningConfig hits = TuningConfig.Parse("""{ "goal": "", "directBonus": "1/2" }""");
        TuningConfig start = TuningConfig.Parse("""{ "goal": "Who acts first?", "firstTurnDelay": 10 }""");

        TuningConfig fused = TuningConfig.Fuse([("guard", guard), ("hits", hits), ("start", start)]);

        Assert.Equal("guard: Do Guards matter if they're back at once?; start: Who acts first?", fused.Goal);
        Assert.Null(TuningConfig.Fuse([("hits", hits)]).Goal);
    }
    [Fact(DisplayName = "Every two rulesets in tuning/ that change different numbers fuse by their names joined with +, and two that share one are refused naming both")]
    public void EveryPairInTheFolderFusesOrIsRefused()
    {
        Rulesets rulesets = Rulesets.Find();
        List<(string Name, TuningConfig Ruleset)> read = [.. rulesets.Names.Select(name => (name, rulesets.Load(name, out _)!))];
        int fusedCount = 0;
        int refusedCount = 0;
        for (int i = 0; i < read.Count; i++)
        {
            for (int j = i + 1; j < read.Count; j++)
            {
                string name = $"{read[i].Name}+{read[j].Name}";
                List<string> shared = [.. read[i].Ruleset.Sets.Keys.Intersect(read[j].Ruleset.Sets.Keys)];
                TuningConfig? fused = rulesets.Load(name, out string? problem);
                if (shared.Count == 0)
                {
                    Assert.True(fused is not null, $"{name}: {problem}");
                    foreach ((string key, Rational<long> value) in read[i].Ruleset.Sets.Concat(read[j].Ruleset.Sets))
                    {
                        Assert.Equal(value, fused.Sets[key]);
                    }
                    fusedCount++;
                }
                else
                {
                    Assert.Null(fused);
                    Assert.Contains($"{read[i].Name} and {read[j].Name} both set {shared[0]}", problem);
                    refusedCount++;
                }
            }
        }
        //So the test can't pass by finding nothing to fuse, or nothing to refuse
        Assert.True(fusedCount > 0 && refusedCount > 0, $"{fusedCount} fused, {refusedCount} refused");
    }
    [Fact(DisplayName = "A name with + and nothing on one side of it, or a ruleset that isn't there, is refused, saying why")]
    public void RefusesNamesThatArentRulesets()
    {
        Rulesets rulesets = Rulesets.Find();

        Assert.Null(rulesets.Load($"{Rulesets.InitialName}+", out string? empty));
        Assert.Contains("no ruleset on one side", empty);
        Assert.Null(rulesets.Load($"{Rulesets.InitialName}+no-such-ruleset", out string? missing));
        Assert.Contains("no-such-ruleset", missing);
    }
}
