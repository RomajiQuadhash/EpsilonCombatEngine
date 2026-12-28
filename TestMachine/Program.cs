using Combat;
using Combatants;
using CoreMetrics;
using Rationalz;
using System.Numerics;
using Timeline;
using ScenarioLoading;

namespace TestMachine
{
    /// <summary>
    /// A terminal sandbox for trying the engine as a whole. It lets you pick a scenario from a menu, or plays one it is given,
    /// prints what happens as a timeline, and asks for each player combatant's choice, showing what each one is predicted to do.
    /// It is not a game, and nothing should depend on it: a game talks to Combat.
    /// </summary>
    /// <remarks>
    /// Usage: TestMachine [scenario folder or config.json] [--auto] [--seed N] [--exact] [--int|--double] [--tuning name] [--time-scale k] 
    ///                     [--lanes] [--discord] [--log]
    /// With no path it shows the menu of scenarios found in the "scenario" folder, or plays fight.json next to the program if there is no such folder.
    /// A scenario folder holds fight.json and about.txt (see Scenario). A config file inside a scenario folder is played as that scenario.
    /// --auto lets an AI play the players too. --seed N plays with that seed in place of the scenario's own or a random one.
    /// --exact shows stat multipliers as the exact fractions they are (7:5) and not rounded against 1 (1.40:1).
    /// --double plays on a timeline of floating point times (double) and not whole numbers (int). Ticks and rounding fall differently on the two,
    /// so the same fight can come out a few points apart, and now and then differently.
    /// --lanes draws every combatant's timeline as a lane at the start of each turn.
    /// --discord writes a line of [name|key] buttons wherever the program waits for input, for EpsilonDiscordHolder (see DiscordButtons and Discord.md).
    /// It is for the bot that starts the program, so it is only on the command line and not on the options screen.
    /// --describe writes a timeline as a list of what is on each combatant's lane, with how far away each thing is, and not as a chart in characters.
    /// It is for a program that draws the timeline its own way (see LaneDescription). It too is only on the command line.
    /// The settings start from TestMachine.defaults.json, if there is one, and the command line changes them for that run (--int picks the whole-number timeline).
    /// --tuning name plays under a ruleset from the "tuning" folder in place of each scenario's own. Rulesets are for testing variants.
    /// Names joined with + (--tuning guard-brittle+bleed-deep) fuse rulesets that change different numbers into one.
    /// --time-scale k shows every time multiplied by k, on a floating point timeline, to try out a bigger or smaller time unit without changing the fight (see TimeDisplay).
    /// Every option can also be changed from the menu, so the program can be started by double-clicking it, with no arguments at all.
    /// --log leaves a "@@facts" line in the log after the run, a JSON version of LogRecord, for adding with player information to make a JSON record of the fight.
    /// Claude written, Romaji approved
    /// </remarks>
    internal class Program
    {
        static int Main(string[] args)
        {
            string? path = args.FirstOrDefault(arg => !arg.StartsWith("--") && !int.TryParse(arg, out _));
            Rulesets rulesets = Rulesets.Find();
            PlaySettings settings = PlaySettings.FromDefaultsAndArguments(args, rulesets, out string? defaultsProblem);
            if (defaultsProblem is not null)
            {
                Console.WriteLine(defaultsProblem);
            }
            DiscordButtons.On = args.Contains("--discord");
            LaneDescription.On = args.Contains("--describe");
            bool logging = args.Contains("--log");
            try
            {
                if (path is not null)
                {
                    return Play(ScenarioAt(path), settings, rulesets, false,logging) is null ? 1 : 0;
                }
                string scenarioFolderName = "scenario";
                string? root = ScenarioMenu.FindRoot(scenarioFolderName);
                if (root is null)
                {
                    Console.WriteLine($"There is no \"{scenarioFolderName}\" folder here, so this is the sample fight.");
                    TerminationType? ending = Play(new Scenario("Sample fight", "", null, "", Path.Combine(AppContext.BaseDirectory, "fight.json")), settings, rulesets, true,logging);
                    WaitBeforeClosing();
                    return ending is null ? 1 : 0;
                }
                ScenarioMenu menu = ScenarioMenu.Load(root);
                while (menu.Ask(settings) is Scenario picked)
                {
                    Play(picked, settings, rulesets, true,logging);
                    Console.WriteLine();
                    DiscordButtons.OfferContinue("Back to the menu");
                    Console.Write("Press Enter for the menu.");
                    if (ConsoleLine.Read() is null)
                    {
                        break;
                    }
                }
                return 0;
            }
            catch (Exception e)
            {
                //Started by double-clicking, the window would close at once and take the message with it
                Console.WriteLine();
                Console.WriteLine($"Something went wrong: {e}");
                WaitBeforeClosing();
                return 1;
            }
        }
        /// <summary>
        /// Waits for Enter before the program ends, so a window opened by double-clicking stays up long enough to be read.
        /// Not when input is piped in, since nobody is there to press it.
        /// </summary>
        static void WaitBeforeClosing()
        {
            if (!Console.IsInputRedirected)
            {
                Console.WriteLine();
                DiscordButtons.OfferContinue("Close");
                Console.Write("Press Enter to close.");
                ConsoleLine.Read();
            }
        }
        /// <summary>
        /// The scenario a path given on the command line stands for: a scenario folder, a config file in one, or a config file by itself.
        /// </summary>
        static Scenario ScenarioAt(string path)
        {
            if (Directory.Exists(path))
            {
                return Scenario.Load(path);
            }
            string? folder = Path.GetDirectoryName(Path.GetFullPath(path));
            if (Path.GetFileName(path) == Scenario.FightFileName && folder is not null && File.Exists(Path.Combine(folder, Scenario.AboutFileName)))
            {
                return Scenario.Load(folder);
            }
            return new Scenario(Path.GetFileNameWithoutExtension(path), "", null, "", path);
        }
        /// <summary>
        /// Plays one scenario to its end, on a timeline of floating point times or of whole numbers.
        /// </summary>
        /// <param name="scenario">The scenario to play</param>
        /// <param name="settings">What settings to use</param>
        /// <param name="rulesets">The rulesets to load from</param>
        /// <param name="waitAfterTutorial">True to wait for Enter after the tutorial, so it can be read before the fight scrolls it away</param>
        /// <param name="logging">True to log the fight details at the end of the fight</param>
        /// <returns>How the fight ended, or null if its config couldn't be read</returns>
        static TerminationType? Play(Scenario scenario, PlaySettings settings, Rulesets rulesets, bool waitAfterTutorial,bool logging)
        {
            string tuning = settings.Tuning ?? scenario.Tuning ?? settings.DefaultRules;
            if (rulesets.Load(tuning, out string? problem) is not TuningConfig ruleset)
            {
                Console.WriteLine(problem);
                return null;
            }
            foreach (string warning in ruleset.Warnings)
            {
                Console.WriteLine($"Ruleset {tuning}: {warning}");
            }
            if (scenario.Tuning is string madeFor && madeFor != tuning)
            {
                Console.WriteLine($"Warning: {scenario.Name} was made for the {madeFor} rules. Under {tuning} it might not work as intended.");
            }
            try
            {
                BattleTuning.Use(ruleset.Values);
            }
            catch (InvalidOperationException)
            {
                //The last fight was left without ending (it threw, say) and hasn't been collected yet. Nothing refers to it any more, so collecting lets it go
                GC.Collect();
                GC.WaitForPendingFinalizers();
                BattleTuning.Use(ruleset.Values);
            }
            //Times are only shown scaled on a floating point timeline, where that is exactly what baking the scale in would give
            TimeDisplay.Scale = settings.Floating ? settings.TimeScale : Rational<long>.One;
            if (!settings.Floating && settings.TimeScale != Rational<long>.One)
            {
                Console.WriteLine($"Times are shown as they are: the time scale (x{settings.TimeScale}) is only for a floating point timeline, where it is exact.");
            }
            return settings.Floating
                ? Play<double>(scenario, settings, tuning, ruleset.Goal, waitAfterTutorial, logging)
                : Play<int>(scenario, settings, tuning, ruleset.Goal, waitAfterTutorial, logging);
        }
        /// <summary>
        /// Plays one scenario to its end.
        /// </summary>
        /// <typeparam name="T">The numeric type used for the combat's timeline</typeparam>
        /// <param name="waitAfterTutorial">True to wait for Enter after the tutorial, so it can be read before the fight scrolls it away</param>
        /// <returns>How the fight ended, or null if its config couldn't be read</returns>
        /// <param name="scenario">The scenario to play</param>
        /// <param name="settings">What settings to use</param>
        /// <param name="tuning">The name of the ruleset in use, for showing</param>
        /// <param name="goal">What the ruleset in use is for, for showing, or null if it doesn't say</param>
        /// <param name="logging">True to log the fight details at the end of the fight</param>
        static TerminationType? Play<T>(Scenario scenario, PlaySettings settings, string tuning, string? goal, bool waitAfterTutorial, bool logging) where T : INumber<T>
        {
            bool auto = settings.Auto;
            LogRecord? baseRecord=null;
            ulong seed = (ulong)(settings.Seed ?? scenario.Seed ?? Random.Shared.NextInt64()); //Technically, this leaves out the upper half of ulong, but there's so many seeds that can occur (Over 9 quintillion) that it doesn't matter some that are never used. The seed is only for making the same fight happen again, not for security.
            ScenarioCombat<T> prepared;
            try
            {
                prepared = new(scenario, seed);
            }
            catch (Exception e) when (e is FormatException or IOException)
            {
                Console.WriteLine($"@@facts Couldn't read {scenario.FightPath}: {e.Message}"); //always censor the path from discord, since it is a local path and not a URL.
                //Technically, this isn't the right format, but as soon as it sees "@@facts" the bot knows not to send it on discord.
                if (DiscordButtons.On)
                {
                    Console.WriteLine("There is a critical error in the scenario file. Ask the administrator for help.");
                }
                return null;
            }
            if (logging)
            {
                baseRecord = new LogRecord
                {
                    Scenario = Path.GetFileName(Path.GetDirectoryName(scenario.FightPath)) ?? scenario.Name, //The folder name is the scenario's unique name
                    Seed = seed,
                    SetSeed = settings.Seed is not null || scenario.Seed is not null,
                    Ruleset = tuning,
                    TimelineNumberFormat = typeof(T) == typeof(int) ? "Integer" : "Double",
                    Outcome = "",
                    Turns = 0,
                    TimeScale = settings.Floating ? (double?)settings.TimeScale : null,
                    PromptSeconds = [],
                    QuestionMarkNUses = 0,
                    LanesUses = 0,
                    ComingUpUses = 0
                };
            }
            Console.WriteLine();
            Console.WriteLine($"=== {scenario.Name} === (seed {seed}, {(typeof(T) == typeof(int) ? "int" : typeof(T).Name.ToLowerInvariant())} timeline, {tuning} rules{(auto ? ", AI playing" : "")})");
            if (goal is not null)
            {
                Console.WriteLine($"Goal of the {tuning} rules: {goal}");
            }
            if (scenario.Tutorial.Length > 0)
            {
                Console.WriteLine();
                Console.WriteLine(scenario.Tutorial);
                if (waitAfterTutorial && !auto)
                {
                    Console.WriteLine();
                    DiscordButtons.OfferContinue("Start");
                    Console.Write("Press Enter to start.");
                    ConsoleLine.Read();
                }
            }
            Combat<T> combat = prepared.Combat;
            FightLog<T> log = new(combat, settings.Exact);
            ConsoleInput<T> input = new(log, settings.Lanes, logging);
            //If there are any players in the scenario, give our player commander unless Auto is on, in which case the AI plays them too. If there are no players, don't make one: the scenario has no player combatants.
            AbstractCommander<T, Combatant<T>>? playerCommander = prepared.Config.Combatants.Keys
                .Any(name => prepared.Config.AiNameOf(name) == CombatConfig.PlayerAiName)
                ? auto ? prepared.Config.CreateCommander<T>(CombatConfig.DefaultAiName) : new PlayerCommander<T>(input)
                : null;
            prepared.AddCombatants(playerCommander);
            log.Listen();
            Console.WriteLine();
            Console.WriteLine(" time    who        what");
            log.PrintEveryone(combat);
            TerminationType ending = combat.Run();
            Console.WriteLine();
            string verdict = ending switch
            {
                TerminationType.Victory => "You won",
                TerminationType.DefeatedKO or TerminationType.Killed => "You lost",
                TerminationType.Escape => "You got away",
                _ => "Nothing is left to happen",
            };
            string endedAt = FightLog<T>.Show(log.Now);
            Console.WriteLine($"{endedAt,5} ==== {verdict}: {ending} at {endedAt} ".PadRight(60, '='));
            log.PrintEveryone(combat);
            Console.WriteLine($"The fight ended at {endedAt}: {ending}");
            if (baseRecord is not null)
            {
                baseRecord = baseRecord with { Outcome = ending.ToString(), 
                    UsedTime=endedAt, PromptSeconds=input.Record?.PromptSeconds ?? [], 
                    Turns=input.Record?.Turns ?? 0, QuestionMarkNUses=input.Record?.QuestionMarkNUses ?? 0 ,
                    LanesUses=input.Record?.LanesUses ?? 0, ComingUpUses=input.Record?.ComingUpUses ?? 0 };
                Console.WriteLine($"@@facts {baseRecord.ToJson()}");
            }
            return ending;
        }
    }
}
