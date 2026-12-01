using Combat;
using Combatants;
using Meters;
using Rationalz;
namespace Combat_Test;

/// <summary>
/// Tests for reading Choices, combatants and AI settings from JSON, and making a combatant from what was read.
/// </summary>
/// <remarks>Claude written, Romaji approved</remarks>
public class CombatConfigTests
{
    [Fact(DisplayName = "An exact number can be written as a whole number, a decimal or a fraction")]
    public void ExactNumbers()
    {
        Assert.Equal(new Rational<long>(3), CombatConfig.ParseExact("3"));
        Assert.Equal(new Rational<long>(7, 10), CombatConfig.ParseExact("7/10"));
        Assert.Equal(new Rational<long>(-1, 4), CombatConfig.ParseExact("-0.25"));
        Assert.Equal(new Rational<long>(3, 4), CombatConfig.ParseExact("1.5/2"));
        Assert.Null(CombatConfig.ParseExact("seven"));
        Assert.Null(CombatConfig.ParseExact("1/0"));
        Assert.Null(CombatConfig.ParseExact("1/2/3"));
    }
    [Fact(DisplayName = "A config with comments and trailing commas is read into Choices, combatants and AI settings, with defaults for what is left out")]
    public void ReadsAWholeConfig()
    {
        string json = """
            // A comment
            {
              "choices": [
                {
                  "name": "Strike", "targets": "OneOpponent", "windup": 4, "ownTime": 10, "delayAfter": 6, "accuracy": "19/20", "bias": 2.5,
                  "costs": [ { "meter": "MP", "amount": 3 } ],
                  "requirements": [ { "meter": "Progression", "min": 2 } ],
                  "beats": [
                    { "effects": [ { "type": "DamageOverTime", "power": 30, "duration": 10, "ticks": 5 } ] },
                    { "offset": "5/2", "rollsToHit": false, "onUser": true, "effects": [ { "type": "ChangeStat", "stat": "Attack", "ratioChange": "1/2", "duration": 40, "endsWhenUserDown": true, "chance": 0.75 } ] },
                  ],
                },
                { "name": "Wait", "kind": "Wait", "targets": "Self", "delayAfter": 5 },
              ],
              "ai": {
                "careful": { "preservation": 2 },
                "DEFAULT": { "temperature": 9, "hardLine": 40 },
                "loose": { "temperature": 30, "hardLine": null },
              },
              "combatants": [
                { "name": "Hero", "player": true, "canBeKilled": true, "health": 120, "speed": 14, "guard": 8, "attack": 12,
                  "mp": { "initial": 5, "max": 10, "gain": 1, "every": 8 }, "vibe": 0.5, "choices": [ "Strike", "Wait" ], "ai": "PLAYER" },
                { "name": "Grub", "ai": "careful", "choices": [ "Wait" ] },
                { "name": "Rock" },
                { "name": "Moth", "ai": "RANDOM" },
              ],
            }
            """;

        CombatConfig config = CombatConfig.Parse(json);

        Choice strike = config.Choices["Strike"];
        Assert.Equal(ChoiceKind.Attack, strike.Kind);
        Assert.Equal(TargetKind.OneOpponent, strike.Targets);
        Assert.Equal(TargetState.Up, strike.TargetState);
        Assert.Equal(new Rational<long>(5, 2), strike.Bias);
        Assert.Equal(new Rational<long>(4), strike.Parameters.Windup);
        Assert.Equal(new Rational<long>(19, 20), strike.Parameters.Accuracy);
        Assert.Null(strike.Parameters.DirectBonus);
        Assert.Equal(new MeterCost(MeterTypes.MP, 3), Assert.Single(strike.Parameters.Costs!));
        Assert.Equal(new MeterRange(MeterTypes.Progression, new Rational<long>(2), null), Assert.Single(strike.Parameters.Requirements!));
        Assert.Equal(2, strike.Parameters.Beats.Count);
        Assert.Equal(new DamageOverTime(new Rational<long>(30), new Rational<long>(10), 5), Assert.Single(strike.Parameters.Beats[0].Effects));
        Assert.True(strike.Parameters.Beats[0].RollsToHit);
        Assert.Equal(new Rational<long>(5, 2), strike.Parameters.Beats[1].Offset);
        Assert.True(strike.Parameters.Beats[1].OnUser);
        Assert.Equal(new ChangeStat(CombatStats.Attack, new Rational<long>(1, 2), new Rational<long>(40), true, new Rational<long>(3, 4)), Assert.Single(strike.Parameters.Beats[1].Effects));
        Assert.Equal(ChoiceKind.Wait, config.Choices["Wait"].Kind);
        Assert.Null(config.Choices["Wait"].Parameters.Costs);

        //The file's default starts from AiSettings' own values, and the named sets start from the file's default, wherever in the file it is
        Assert.Equal(new AiSettings() with { Temperature = 9, HardLine = 40 }, config.DefaultAi);
        Assert.Equal(new AiSettings() with { Temperature = 9, HardLine = 40, Preservation = 2 }, config.Ai["careful"]);
        //The one setting that can be nothing is turned off by saying so
        Assert.Equal(new AiSettings() with { Temperature = 30 }, config.Ai["loose"]);
        Assert.False(config.Ai.ContainsKey("DEFAULT"));
        //A combatant's ai is a set's name, or PLAYER, or RANDOM, and one that says nothing gets the default
        Assert.Equal("PLAYER", config.AiNameOf("Hero"));
        Assert.Equal("careful", config.AiNameOf("Grub"));
        Assert.Null(config.Combatants["Rock"].Ai);
        Assert.Equal("DEFAULT", config.AiNameOf("Rock"));
        Assert.Equal("RANDOM", config.AiNameOf("Moth"));

        CombatantDefinition hero = config.Combatants["Hero"];
        Assert.True(hero.IsPlayerControlled);
        Assert.Equal(120, hero.Health);
        Assert.Equal(8, hero.Guard);
        Assert.Null(hero.Evasion);
        Assert.Equal(new RisingMeterDefinition(5, 10, 1, new Rational<long>(8)), hero.MP);
        Assert.Null(hero.Charge);
        Assert.Equal(0.5, hero.Vibe);
        Assert.Equal(["Strike", "Wait"], hero.Choices);
        CombatantDefinition grub = config.Combatants["Grub"];
        Assert.False(grub.IsPlayerControlled);
        Assert.Equal(100, grub.Health);
        Assert.Null(grub.Guard);
        Assert.Equal("careful", grub.Ai);
    }
    [Fact(DisplayName = "A config that can't be understood says what is wrong: bad JSON, an unknown effect, a name that isn't there, a name used twice")]
    public void SaysWhatIsWrong()
    {
        Assert.Throws<FormatException>(() => CombatConfig.Parse("{ not json"));
        Assert.Contains("Explode", Assert.Throws<FormatException>(() => CombatConfig.Parse(
            """{ "choices": [ { "name": "Bad", "beats": [ { "effects": [ { "type": "Explode" } ] } ] } ] }""")).Message);
        Assert.Contains("Missing", Assert.Throws<FormatException>(() => CombatConfig.Parse(
            """{ "combatants": [ { "name": "Hero", "choices": [ "Missing" ] } ] }""")).Message);
        Assert.Contains("nobody", Assert.Throws<FormatException>(() => CombatConfig.Parse(
            """{ "combatants": [ { "name": "Hero", "ai": "nobody" } ] }""")).Message);
        //PLAYER and RANDOM are capitals only, like DEFAULT, and no set of AI settings can take either name
        Assert.Contains("player", Assert.Throws<FormatException>(() => CombatConfig.Parse(
            """{ "combatants": [ { "name": "Hero", "ai": "player" } ] }""")).Message);
        Assert.Contains("RANDOM", Assert.Throws<FormatException>(() => CombatConfig.Parse(
            """{ "ai": { "RANDOM": { "temperature": 3 } } }""")).Message);
        Assert.Contains("NULL", Assert.Throws<FormatException>(() => CombatConfig.Parse(
            """{ "ai": { "NULL": { "temperature": 3 } } }""")).Message);
        Assert.Contains("Twin", Assert.Throws<FormatException>(() => CombatConfig.Parse(
            """{ "choices": [ { "name": "Twin" }, { "name": "Twin" } ] }""")).Message);
        Assert.Throws<FormatException>(() => CombatConfig.Parse("""{ "choices": [ { "windup": 4 } ] }"""));
        Assert.Throws<FormatException>(() => CombatConfig.Parse("""{ "choices": [ { "name": "Odd", "targets": "Sideways" } ] }"""));
        Assert.Throws<FormatException>(() => CombatConfig.Parse("""{ "choices": [ { "name": "Odd", "windup": "soon" } ] }"""));
    }
    [Fact(DisplayName = "A combatant made from config is in its slot with its stats, meters, name and Choices, and one past the enemy cap isn't added")]
    public void MakesACombatantFromItsDefinition()
    {
        CombatConfig config = CombatConfig.Parse("""
            {
              "choices": [ { "name": "Wait", "kind": "Wait", "targets": "Self", "delayAfter": 5 } ],
              "combatants": [
                { "name": "Hero", "player": true, "canBeKilled": true, "health": 120, "speed": 14, "defense": 11, "guard": 8, "attack": 12, "precision": 9,
                  "mp": { "initial": 5, "max": 10, "gain": 1, "every": 8 }, "progression": { "initial": 1, "max": 5 }, "vibe": 0.5, "choices": [ "Wait" ] },
                { "name": "Grub", "choices": [ "Wait" ] }
              ]
            }
            """);
        Combat<int> combat = new(new SeededCombatRng(1)) { EnemyCap = 1 };

        RandomCommander<int> commander = new();

        Combatant<int>? hero = config.AddTo(combat, "Hero", 1, commander);
        Combatant<int>? grub = config.AddTo(combat, "Grub", 2, null);
        Combatant<int>? oneTooMany = config.AddTo(combat, "Grub", 3, null);

        Assert.NotNull(hero);
        Assert.Same(hero, combat.ConvertToCombatant[1]);
        Assert.Equal("Hero", combat.NameOf(1));
        Assert.True(hero.IsPlayerControlled);
        Assert.True(hero.CanBeKilled);
        Assert.Equal(120, hero.Health);
        Assert.Equal(120, hero.HealthMeter.MaxValue);
        Assert.Equal(new Rational<long>(11), hero.HealthMeter.Defense.GetModifiedStat());
        Assert.Equal(new Rational<long>(8), hero.HealthMeter.GuardStat);
        Assert.Equal(new Rational<long>(12), hero.ChangeableStats[CombatStats.Attack].GetModifiedStat());
        Assert.Equal(new Rational<long>(9), hero.ChangeableStats[CombatStats.Precision].GetModifiedStat());
        Assert.False(hero.ChangeableStats.ContainsKey(CombatStats.Evasion));
        Assert.Equal(new Rational<long>(5), CombatMeters.ValueOf(hero.AdditionalMeters[MeterTypes.MP]));
        Assert.Equal(new Rational<long>(1), CombatMeters.ValueOf(hero.AdditionalMeters[MeterTypes.Progression]));
        Assert.Equal(new Rational<long>(1, 2), CombatMeters.ValueOf(hero.AdditionalMeters[MeterTypes.Vibe]));
        //Its Choices went to its commander, which is what holds them. Nobody commands the grub, so its Choices went nowhere, and the config can still say what they are.
        Assert.Equal("Wait", Assert.Single(commander.ChoicesFor(1)).Name);
        Assert.Empty(commander.ChoicesFor(2));
        Assert.Equal("Wait", Assert.Single(config.ChoicesOf("Grub")).Name);
        Assert.NotNull(grub);
        Assert.Null(grub.HealthMeter.Guard);
        Assert.Null(oneTooMany);
        Assert.Equal(2, combat.Combatants.Count);
        Assert.Throws<ArgumentException>(() => config.AddTo(combat, "Nobody", 4, null));
        //A slot that is taken is refused before anything is made, so nothing of the one refused is left on the timeline
        int eventsBefore = combat.Timeline.Events.Count + combat.Timeline.PossibleEvents.Count;
        Assert.Contains("slot 1", Assert.Throws<ArgumentException>(() => config.AddTo(combat, "Hero", 1, null)).Message);
        Assert.Equal(eventsBefore, combat.Timeline.Events.Count + combat.Timeline.PossibleEvents.Count);
        Assert.Same(hero, combat.ConvertToCombatant[1]);
    }
    [Fact(DisplayName = "Commanders are made once from config and combatants with the same ai share one, so one player commander serves every player and carries no AI settings")]
    public void CombatantsShareACommanderByTheirAi()
    {
        CombatConfig config = CombatConfig.Parse("""
            {
              "choices": [ { "name": "Wait", "kind": "Wait", "targets": "Self", "delayAfter": 5 }, { "name": "Jab", "delayAfter": 3 } ],
              "ai": { "careful": { "preservation": 2 }, "unused": { "temperature": 1 } },
              "combatants": [
                { "name": "Hero", "player": true, "ai": "PLAYER", "choices": [ "Wait" ] },
                { "name": "Friend", "player": true, "ai": "PLAYER", "choices": [ "Jab" ] },
                { "name": "Grub", "ai": "careful", "choices": [ "Wait" ] },
                { "name": "Moth", "ai": "RANDOM" },
                { "name": "Rock" },
                { "name": "Post", "ai": "NULL", "choices": [ "Wait" ] },
              ]
            }
            """);
        Combat<int> combat = new(new SeededCombatRng(1));
        //A player's commander needs something to ask through, which config can't give
        Assert.Throws<ArgumentException>(() => config.CreateCommanders<int>());
        Assert.Throws<ArgumentException>(() => config.CreateCommander<int>("nobody"));
        Assert.Throws<ArgumentException>(() => config.CreateCommander<int>("NULL"));
        NeverAsked input = new();

        Dictionary<string, AbstractCommander<int, Combatant<int>>> commanders = config.CreateCommanders(input);
        Combatant<int> hero = config.AddWithCommander(combat, "Hero", 1, commanders)!;
        Combatant<int> friend = config.AddWithCommander(combat, "Friend", 2, commanders)!;
        Combatant<int> grub = config.AddWithCommander(combat, "Grub", 3, commanders)!;
        Combatant<int> moth = config.AddWithCommander(combat, "Moth", 4, commanders)!;
        Combatant<int> rock = config.AddWithCommander(combat, "Rock", 5, commanders)!;
        Combatant<int> post = config.AddWithCommander(combat, "Post", 6, commanders)!;
        ListCommander<int> ownCommander = new();
        Combatant<int> secondPost = config.AddTo(combat, "Post", 7, ownCommander)!;

        //One for each ai a combatant has, and none for a set nobody uses
        Assert.Equal(["DEFAULT", "PLAYER", "RANDOM", "careful"], commanders.Keys.Order(StringComparer.Ordinal));
        PlayerCommander<int> player = Assert.IsType<PlayerCommander<int>>(commanders["PLAYER"]);
        Assert.Same(input, player.Input);
        Assert.Same(config.Ai["careful"], Assert.IsType<ScoringCommander<int>>(commanders["careful"]).Settings);
        Assert.Same(config.DefaultAi, Assert.IsType<ScoringCommander<int>>(commanders["DEFAULT"]).Settings);
        Assert.IsType<RandomCommander<int>>(commanders["RANDOM"]);
        //Both players have the one commander, which holds each one's Choices by slot
        Assert.Same(player, combat.CombatantsAndCommanders[hero]);
        Assert.Same(player, combat.CombatantsAndCommanders[friend]);
        Assert.Equal("Wait", Assert.Single(player.ChoicesFor(1)).Name);
        Assert.Equal("Jab", Assert.Single(player.ChoicesFor(2)).Name);
        Assert.Same(commanders["careful"], combat.CombatantsAndCommanders[grub]);
        Assert.Same(commanders["RANDOM"], combat.CombatantsAndCommanders[moth]);
        //One that says nothing gets the default
        Assert.Same(commanders["DEFAULT"], combat.CombatantsAndCommanders[rock]);
        //NULL is no commander from the config: no commander was made for it and the combatant has none, or has one the config knows nothing about
        Assert.Equal("NULL", config.AiNameOf("Post"));
        Assert.Null(combat.CombatantsAndCommanders[post]);
        Assert.Same(ownCommander, combat.CombatantsAndCommanders[secondPost]);
        //The commander for its ai has to be among those handed over
        Assert.Throws<ArgumentException>(() => config.AddWithCommander(combat, "Grub", 8, new Dictionary<string, AbstractCommander<int, Combatant<int>>>()));
    }
    private sealed class NeverAsked : IPlayerInput<int>
    {
        public Candidate<int>? Choose(Combatant<int> combatant, Combat<int> combat, IReadOnlyList<Candidate<int>> candidates)
        {
            throw new InvalidOperationException("Nothing in this test takes a turn");
        }
    }
    [Fact(DisplayName = "A combatant's firstTurnDelay and deathWins are read and set on the combat for its slot, and a negative firstTurnDelay is refused")]
    public void FirstTurnDelayAndDeathWins()
    {
        CombatConfig config = CombatConfig.Parse("""
            {
              "choices": [ { "name": "Wait", "kind": "Wait", "targets": "Self", "delayAfter": 5 } ],
              "combatants": [
                { "name": "Hero", "player": true, "firstTurnDelay": 7, "choices": [ "Wait" ] },
                { "name": "Grub", "canBeKilled": true, "deathWins": true, "choices": [ "Wait" ] },
                { "name": "Slug", "choices": [ "Wait" ] }
              ]
            }
            """);
        Combat<int> combat = new(new SeededCombatRng(1));
        //A real combat doesn't count time, so the test does
        int clock = 0;
        combat.TimeAdvanced += amount => clock += amount;
        RandomCommander<int> commander = new();

        config.AddTo(combat, "Hero", 1, commander);
        config.AddTo(combat, "Grub", 2, null);
        config.AddTo(combat, "Slug", 3, null);

        Assert.Equal(new Rational<long>(7), config.Combatants["Hero"].FirstTurnDelay);
        Assert.Null(config.Combatants["Grub"].FirstTurnDelay);
        Assert.True(combat.DeathWins(2));
        Assert.False(combat.DeathWins(3));
        while (combat.Step() != CombatStepResult.AwaitingTurn) { }
        Assert.Equal(7, clock);
        Assert.Contains("firstTurnDelay", Assert.Throws<FormatException>(() => CombatConfig.Parse("""
            { "combatants": [ { "name": "Hero", "firstTurnDelay": -1 } ] }
            """)).Message);
    }
}
