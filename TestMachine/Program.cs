using Combat;
using Combatants;
using System.Numerics;
using Timeline;

namespace TestMachine
{
    /// <summary>
    /// A terminal sandbox for trying the engine as a whole. It lets you pick a scenario from a menu, or plays one it is given,
    /// prints what happens as a timeline, and asks for each player combatant's choice, showing what each one is predicted to do.
    /// It is not a game, and nothing should depend on it: a game talks to Combat.
    /// </summary>
    /// <remarks>
    /// Usage: TestMachine [scenario folder or config.json] [--auto] [--seed N] [--exact] [--double]
    /// With no path it shows the menu of scenarios found in the "scenario" folder, or plays fight.json next to the program if there is no such folder.
    /// A scenario folder holds fight.json and about.txt (see Scenario). A config file inside a scenario folder is played as that scenario.
    /// --auto lets an AI play the players too. --seed N plays with that seed in place of the scenario's own or a random one.
    /// --exact shows stat multipliers as the exact fractions they are (7:5) and not rounded against 1 (1.40:1).
    /// --double plays on a timeline of floating point times (double) and not whole numbers (int). Ticks and rounding fall differently on the two,
    /// so the same fight can come out a few points apart, and now and then differently.
    /// Every option can also be changed from the menu, so the program can be started by double-clicking it, with no arguments at all.
    /// Claude written, Romaji approved
    /// </remarks>
    internal class Program
    {
        static int Main(string[] args)
        {
            string? path = args.FirstOrDefault(arg => !arg.StartsWith("--") && !int.TryParse(arg, out _));
            PlaySettings settings = PlaySettings.FromArguments(args);
            try
            {
                if (path is not null)
                {
                    return Play(ScenarioAt(path), settings, false) is null ? 1 : 0;
                }
                string? root = ScenarioMenu.FindRoot();
                if (root is null)
                {
                    Console.WriteLine($"There is no \"{ScenarioMenu.RootFolderName}\" folder here, so this is the sample fight.");
                    TerminationType? ending = Play(new Scenario("Sample fight", "", null, "", Path.Combine(AppContext.BaseDirectory, "fight.json")), settings, true);
                    WaitBeforeClosing();
                    return ending is null ? 1 : 0;
                }
                ScenarioMenu menu = ScenarioMenu.Load(root);
                while (menu.Ask(settings) is Scenario picked)
                {
                    Play(picked, settings, true);
                    Console.WriteLine();
                    Console.Write("Press Enter for the menu.");
                    if (Console.ReadLine() is null)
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
                Console.Write("Press Enter to close.");
                Console.ReadLine();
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
        /// <param name="waitAfterTutorial">True to wait for Enter after the tutorial, so it can be read before the fight scrolls it away</param>
        /// <returns>How the fight ended, or null if its config couldn't be read</returns>
        static TerminationType? Play(Scenario scenario, PlaySettings settings, bool waitAfterTutorial)
        {
            return settings.Floating ? Play<double>(scenario, settings, waitAfterTutorial) : Play<int>(scenario, settings, waitAfterTutorial);
        }
        /// <summary>
        /// Plays one scenario to its end.
        /// </summary>
        /// <typeparam name="T">The numeric type used for the combat's timeline</typeparam>
        /// <param name="waitAfterTutorial">True to wait for Enter after the tutorial, so it can be read before the fight scrolls it away</param>
        /// <returns>How the fight ended, or null if its config couldn't be read</returns>
        static TerminationType? Play<T>(Scenario scenario, PlaySettings settings, bool waitAfterTutorial) where T : INumber<T>
        {
            bool auto = settings.Auto;
            CombatConfig config;
            try
            {
                config = CombatConfig.Load(scenario.FightPath);
            }
            catch (Exception e) when (e is FormatException or IOException)
            {
                Console.WriteLine($"Couldn't read {scenario.FightPath}: {e.Message}");
                return null;
            }
            int seed = settings.Seed ?? scenario.Seed ?? Random.Shared.Next();
            Console.WriteLine();
            Console.WriteLine($"=== {scenario.Name} === (seed {seed}, {typeof(T).Name.ToLowerInvariant()} timeline{(auto ? ", AI playing" : "")})");
            if (scenario.Tutorial.Length > 0)
            {
                Console.WriteLine();
                Console.WriteLine(scenario.Tutorial);
                if (waitAfterTutorial && !auto)
                {
                    Console.WriteLine();
                    Console.Write("Press Enter to start.");
                    Console.ReadLine();
                }
            }
            Combat<T> combat = new(new SeededCombatRng(seed)) { PlayersCanEscape = true };
            FightLog<T> log = new(combat, settings.Exact);
            ConsoleInput<T> input = new(log);
            //One commander for each different ai in the file, shared by every combatant that has it. With --auto the default AI stands in for the player
            Dictionary<string, AbstractCommander<T, Combatant<T>>> commanders = config.Combatants.Keys.Select(config.AiNameOf)
                .Where(name => name != CombatConfig.NullAiName).Distinct().ToDictionary(name => name,
                name => config.CreateCommander(auto && name == CombatConfig.PlayerAiName ? CombatConfig.DefaultAiName : name, input));
            int slot = 1;
            foreach (CombatantDefinition definition in config.Combatants.Values)
            {
                config.AddWithCommander(combat, definition.Name, slot++, commanders);
            }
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
            return ending;
        }
    }
}
