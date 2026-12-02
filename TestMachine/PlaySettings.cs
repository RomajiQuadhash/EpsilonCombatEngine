using System.Text.Json;

namespace TestMachine
{
    /// <summary>
    /// How fights are played: who chooses for the players, the kind of timeline, how stat changes are shown, the seed, and the ruleset.
    /// They start from TestMachine.defaults.json, the command line changes them for one run, and the menu's options screen changes them for the rest of it,
    /// so someone who starts the program by double-clicking it never needs an argument.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    internal sealed class PlaySettings
    {
        /// <summary>
        /// True if an AI chooses for the players too. --auto
        /// </summary>
        public bool Auto { get; set; }
        /// <summary>
        /// True to show stat multipliers as the exact fractions they are (7:5) and not rounded against 1 (1.40:1). --exact
        /// </summary>
        public bool Exact { get; set; }
        /// <summary>
        /// True for a timeline of floating point times (double), false for whole numbers (int). --double
        /// </summary>
        public bool Floating { get; set; }
        /// <summary>
        /// The seed for every fight, in place of a scenario's own or a random one. Null to leave it to the scenario. --seed N
        /// </summary>
        public int? Seed { get; set; }
        /// <summary>
        /// True to draw every combatant's timeline as a lane at the start of each turn. --lanes
        /// </summary>
        public bool Lanes { get; set; }
        /// <summary>
        /// The ruleset for every fight, in place of each scenario's own. Null to leave it to the scenario, which is "initial" unless it names another. --tuning name
        /// </summary>
        public string? Tuning { get; set; }
        /// <summary>
        /// The ruleset for a scenario that doesn't name its own, when Tuning doesn't pick one for everything. "rules" in TestMachine.defaults.json, and initial without it.
        /// </summary>
        public string DefaultRules { get; set; } = Rulesets.InitialName;
        /// <summary>
        /// The name of the file of start-up settings, found the way the scenario folder is.
        /// </summary>
        public const string DefaultsFileName = "TestMachine.defaults.json";
        /// <summary>
        /// The rulesets that can be picked, for the options screen.
        /// </summary>
        public IReadOnlyList<string> RulesetNames { get; init; } = [Rulesets.InitialName];
        /// <summary>
        /// Reads the settings: TestMachine.defaults.json if there is one, then the command line on top.
        /// A flag on the command line only switches something on, and --int or --double picks the timeline, so the file says how a run starts and a flag changes one run.
        /// </summary>
        /// <param name="args">The command line</param>
        /// <param name="rulesetNames">The rulesets that can be picked</param>
        /// <param name="problem">What was wrong with the defaults file, if anything. Its settings are then left out</param>
        public static PlaySettings FromDefaultsAndArguments(string[] args, IReadOnlyList<string> rulesetNames, out string? problem)
        {
            PlaySettings settings = new() { RulesetNames = rulesetNames };
            problem = null;
            if (ScenarioMenu.FindFile(DefaultsFileName) is string path)
            {
                try
                {
                    //Read into a copy and only kept if the whole file can be read, so a file with a mistake is left out entirely and not halfway
                    PlaySettings read = new() { RulesetNames = rulesetNames };
                    read.ReadDefaults(File.ReadAllText(path));
                    settings = read;
                }
                catch (Exception e) when (e is JsonException or IOException or FormatException or InvalidOperationException)
                {
                    problem = $"Couldn't read {path}, so it was left out: {e.Message}";
                }
            }
            int seedAt = Array.IndexOf(args, "--seed");
            int tuningAt = Array.IndexOf(args, "--tuning");
            settings.Auto |= args.Contains("--auto");
            settings.Exact |= args.Contains("--exact");
            settings.Lanes |= args.Contains("--lanes");
            settings.Floating = args.Contains("--double") || (!args.Contains("--int") && settings.Floating);
            if (seedAt >= 0 && seedAt + 1 < args.Length && int.TryParse(args[seedAt + 1], out int given))
            {
                settings.Seed = given;
            }
            if (tuningAt >= 0 && tuningAt + 1 < args.Length)
            {
                settings.Tuning = args[tuningAt + 1];
            }
            return settings;
        }
        /// <summary>
        /// Takes the settings a defaults file gives. One it leaves out keeps the value it had.
        /// </summary>
        /// <exception cref="FormatException">If a setting is there but isn't something it can be</exception>
        private void ReadDefaults(string json)
        {
            using JsonDocument document = JsonDocument.Parse(json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            JsonElement root = document.RootElement;
            bool Flag(string name, bool fallback) => root.TryGetProperty(name, out JsonElement value)
                ? value.ValueKind switch { JsonValueKind.True => true, JsonValueKind.False => false, _ => throw new FormatException($"\"{name}\" has to be true or false") }
                : fallback;
            Auto = Flag("auto", Auto);
            Exact = Flag("exact", Exact);
            Lanes = Flag("lanes", Lanes);
            if (root.TryGetProperty("timeline", out JsonElement timeline))
            {
                Floating = timeline.GetString() switch { "double" => true, "int" => false, _ => throw new FormatException("\"timeline\" has to be \"int\" or \"double\"") };
            }
            if (root.TryGetProperty("seed", out JsonElement seed))
            {
                Seed = seed.ValueKind == JsonValueKind.Null ? null : seed.TryGetInt32(out int whole) ? whole : throw new FormatException("\"seed\" has to be a whole number or null");
            }
            if (root.TryGetProperty("rules", out JsonElement rules))
            {
                DefaultRules = rules.GetString() ?? Rulesets.InitialName;
            }
        }
        /// <summary>
        /// The settings in one line, for under the menu.
        /// </summary>
        public string Describe()
        {
            List<string> parts = [Floating ? "floating point timeline" : "whole-number timeline", Auto ? "AI plays your side" : "you choose"];
            if (Exact)
            {
                parts.Add("exact stat fractions");
            }
            if (Lanes)
            {
                parts.Add("lanes");
            }
            parts.Add(Seed is int seed ? $"seed {seed}" : "scenario's own seed");
            parts.Add(Tuning is string tuning ? $"{tuning} rules" : $"scenario's own rules ({DefaultRules} if it names none)");
            return string.Join(", ", parts);
        }
        /// <summary>
        /// Shows the options and lets them be changed one at a time, until 0 or nothing more to read.
        /// </summary>
        public void Edit()
        {
            while (true)
            {
                Console.WriteLine();
                Console.WriteLine("OPTIONS");
                Console.WriteLine($"   1. Timeline: {(Floating ? "floating point (double)" : "whole numbers (int)")}");
                Console.WriteLine($"   2. Who chooses for your side: {(Auto ? "the AI" : "you")}");
                Console.WriteLine($"   3. Stat changes shown as: {(Exact ? "exact fractions (7:5)" : "rounded against 1 (1.40:1)")}");
                Console.WriteLine($"   4. Seed: {(Seed is int seed ? seed.ToString() : "the scenario's own (Examples), or random (Battles)")}");
                Console.WriteLine($"   5. Rules: {Tuning ?? $"the scenario's own ({DefaultRules} unless it names another)"}");
                Console.WriteLine($"   6. Timeline lanes for each fighter at each turn: {(Lanes ? "on" : "off")}");
                Console.WriteLine("   0. back to the menu");
                DiscordButtons.Offer([("Timeline", "1"), ("Who chooses", "2"), ("Stat display", "3"), ("Seed", "4"), ("Rules", "5"), ("Lanes", "6"),
                    ("What each does", "?"), ("Back", "0")]);
                Console.Write("Pick a number to change it, ? for what each does, or 0 to go back: ");
                string? line = ConsoleLine.Read();
                switch (line?.Trim())
                {
                    case null or "0" or "":
                        return;
                    case "1":
                        Floating = !Floating;
                        break;
                    case "2":
                        Auto = !Auto;
                        break;
                    case "3":
                        Exact = !Exact;
                        break;
                    case "4":
                        //Discord won't send an empty message, so - means the scenario's own too
                        DiscordButtons.Offer([("Scenario's own", "-")]);
                        Console.Write("Seed (a whole number, or nothing or - for the scenario's own): ");
                        string? seedText = ConsoleLine.Read()?.Trim();
                        Seed = int.TryParse(seedText, out int given) ? given : null;
                        break;
                    case "6":
                        Lanes = !Lanes;
                        break;
                    case "?":
                        Console.WriteLine();
                        Console.WriteLine("   1. Timeline: whole numbers (int) or floating point times (double). The two can come out a few points apart.");
                        Console.WriteLine("   2. Who chooses for your side: you, or the AI (to watch a fight play out).");
                        Console.WriteLine("   3. Stat changes: rounded against 1 (1.50:1, 1:1.50) or as exact fractions (3:2, 2:3).");
                        Console.WriteLine("   4. Seed: the number the dice come from. The same seed and the same picks give the same fight.");
                        Console.WriteLine("      Examples have their own; Battles are random unless you set one.");
                        Console.WriteLine("   5. Rules: the tuning numbers fights are played under (how fast Guards heal, how far speed stretches...).");
                        Console.WriteLine("      For testing variants. Examples are made for initial and warn under anything else.");
                        Console.WriteLine("   6. Lanes: each fighter's timeline as a line of characters at each turn, to see overlaps coming.");
                        break;
                    case "5":
                        Console.WriteLine("   0. each scenario's own");
                        for (int i = 0; i < RulesetNames.Count; i++)
                        {
                            Console.WriteLine($"   {i + 1}. {RulesetNames[i]}");
                        }
                        DiscordButtons.Offer([("Each scenario's own", "0"), .. RulesetNames.Select((name, i) => (name, (i + 1).ToString()))]);
                        Console.Write("Rules: ");
                        string? rulesText = ConsoleLine.Read()?.Trim();
                        if (int.TryParse(rulesText, out int pick) && pick >= 0 && pick <= RulesetNames.Count)
                        {
                            Tuning = pick == 0 ? null : RulesetNames[pick - 1];
                        }
                        break;
                    default:
                        Console.WriteLine("That isn't one of the options.");
                        break;
                }
            }
        }
    }
}
