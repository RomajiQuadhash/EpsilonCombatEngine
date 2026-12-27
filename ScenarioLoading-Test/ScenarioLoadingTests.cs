using ScenarioLoading;

namespace ScenarioLoading_Test;

/// <remarks>copilot written, romaji approved after adding fact comments</remarks>
public class ScenarioLoadingTests
{
    [Fact("Loading a scenario reads metadata even if the fight isn't present")]
    public void ScenarioLoadReadsMetadataAndTutorialFromFolder()
    {
        string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            File.WriteAllText(Path.Combine(folder, Scenario.FightFileName), "{}");
            File.WriteAllText(Path.Combine(folder, Scenario.AboutFileName), "name: Intro\ndescription: Learn\nseed: 17\ntuning: current\ndifficulty: 2\n\nRead this first.");

            Scenario scenario = Scenario.Load(folder);

            Assert.Equal("Intro", scenario.Name);
            Assert.Equal("Learn", scenario.Description);
            Assert.Equal(17, scenario.Seed);
            Assert.Equal("current", scenario.Tuning);
            Assert.Equal(2, scenario.Difficulty);
            Assert.Equal("Read this first.", scenario.Tutorial);
            Assert.Equal(Path.Combine(folder, Scenario.FightFileName), scenario.FightPath);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact("Any non-player commanders are created and wired up upon loading the scenario")]
    public void CombatSetupCreatesAndWiresConfiguredNonPlayerCommanders()
    {
        string path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.json");
        File.WriteAllText(path, """{ "combatants": [ { "name": "Scout", "ai": "RANDOM" } ] }""");
        try
        {
            Scenario scenario = new("Test", "", null, "", path);
            ScenarioCombat<int> setup = ScenarioCombat<int>.Load(scenario, 123);

            setup.AddCombatants();

            Assert.Single(setup.Combat.ConvertToCombatant);
            Assert.Equal("Scout", setup.Combat.NameOf(1));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact("ArgumentNullException is raised if a PLAYER is not provided by the host when the scenario has a PLAYER combatant")]
    public void PlayerCommanderMustBeProvidedByHost()
    {
        string path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.json");
        File.WriteAllText(path, """{ "combatants": [ { "name": "Player", "player": true, "ai": "PLAYER" } ] }""");
        try
        {
            ScenarioCombat<int> setup = ScenarioCombat<int>.Load(new Scenario("Test", "", null, "", path), 123);

            Assert.Throws<ArgumentNullException>(() => setup.AddCombatants());
            Assert.Empty(setup.Combat.ConvertToCombatant);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact("Loading can use different directories than the default")]
    public void FindRootAcceptsDifferentFolderNamesPerCall()
    {
        string installedName = $"installed-{Guid.NewGuid():N}";
        string downloadedName = $"downloaded-{Guid.NewGuid():N}";
        string installedPath = Path.Combine(Directory.GetCurrentDirectory(), installedName);
        string downloadedPath = Path.Combine(Directory.GetCurrentDirectory(), downloadedName);
        Directory.CreateDirectory(installedPath);
        Directory.CreateDirectory(downloadedPath);
        try
        {
            Assert.Equal(installedPath, ScenarioCatalog.FindRoot(installedName));
            Assert.Equal(downloadedPath, ScenarioCatalog.FindRoot(downloadedName));
        }
        finally
        {
            Directory.Delete(installedPath);
            Directory.Delete(downloadedPath);
        }
    }
}
