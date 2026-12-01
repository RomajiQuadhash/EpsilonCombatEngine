using Combat;
using Combatants;
using Meters;
using Rationalz;
using System.Globalization;
using Timeline;

namespace TestMachine
{
    /// <summary>
    /// A terminal sandbox for trying the engine as a whole. It builds a fight from a JSON config, prints what happens, and asks for each player combatant's choice,
    /// showing what each one is predicted to do. It is not a game, and nothing should depend on it: a game talks to Combat.
    /// </summary>
    /// <remarks>
    /// Usage: TestMachine [config.json] [--auto] [--seed N] [--exact]
    /// --auto lets an AI play the players too. Without a config path it uses fight.json next to the program.
    /// --exact shows stat multipliers as the exact fractions they are (7:5) and not rounded against 1 (1.40:1).
    /// Claude written, Romaji
    /// </remarks>
    internal class Program
    {
        /// <summary>
        /// How long the fight has been going. A real combat doesn't count time, so this adds up what it says each time the timeline moves on.
        /// </summary>
        static int Now;
        /// <summary>
        /// Whether stat multipliers are shown as the exact fractions they are. Set by --exact.
        /// </summary>
        static bool ExactRatios;
        static int Main(string[] args)
        {
            string path = args.FirstOrDefault(arg => !arg.StartsWith("--") && !int.TryParse(arg, out _)) ?? Path.Combine(AppContext.BaseDirectory, "fight.json");
            bool auto = args.Contains("--auto");
            ExactRatios = args.Contains("--exact");
            int seedAt = Array.IndexOf(args, "--seed");
            int seed = seedAt >= 0 && seedAt + 1 < args.Length && int.TryParse(args[seedAt + 1], out int given) ? given : Random.Shared.Next();
            CombatConfig config;
            try
            {
                config = CombatConfig.Load(path);
            }
            catch (Exception e) when (e is FormatException or IOException)
            {
                Console.WriteLine($"Couldn't read {path}: {e.Message}");
                return 1;
            }
            Console.WriteLine($"Fight from {path}, seed {seed}");
            Combat<int> combat = new(new SeededCombatRng(seed)) { PlayersCanEscape = true };
            ConsoleInput input = new();
            //One commander for each different ai in the file, shared by every combatant that has it. With --auto the default AI stands in for the player
            Dictionary<string, AbstractCommander<int, Combatant<int>>> commanders = config.Combatants.Keys.Select(config.AiNameOf)
                .Where(name => name != CombatConfig.NullAiName).Distinct().ToDictionary(name => name,
                name => config.CreateCommander(auto && name == CombatConfig.PlayerAiName ? CombatConfig.DefaultAiName : name, input));
            int slot = 1;
            foreach (CombatantDefinition definition in config.Combatants.Values)
            {
                config.AddWithCommander(combat, definition.Name, slot++, commanders);
            }
            combat.TimeAdvanced += amount => Now += amount;
            Listen(combat);
            PrintEveryone(combat);
            TerminationType ending = combat.Run();
            Console.WriteLine();
            Console.WriteLine($"The fight ended at {Now}: {ending}");
            PrintEveryone(combat);
            return 0;
        }
        /// <summary>
        /// Prints what the combat says happened. Everything here comes from the combat's own events.
        /// </summary>
        static void Listen(Combat<int> combat)
        {
            combat.ActionCommitted += committed =>
            {
                //One thing a combatant chooses is several actions. Only the one that says what it chose gets a line, and anything that was refused.
                string who = combat.NameOf(committed.Action.CombatantUUID);
                string? what = committed.Action switch
                {
                    BeatAction<int> { Order: 0 } beat => $"{beat.Face.Name} at {string.Join(", ", beat.Face.TargetSlots.Select(combat.NameOf))}",
                    TakeTimeAction<int> { Windup: 0, OwnTime: 0 } => "waits",
                    EscapeAction<int> => "tries to run away",
                    _ => null,
                };
                if (!committed.Happened)
                {
                    Console.WriteLine($"[{Now,4}] {who} can't ({what ?? committed.Action.GetType().Name}): {committed.WhyNot}");
                }
                else if (what is not null)
                {
                    Console.WriteLine($"[{Now,4}] {who}: {what}");
                }
            };
            combat.AttackResolved += resolved =>
            {
                string attacker = combat.NameOf(resolved.Attacker.UUID);
                string target = combat.NameOf(resolved.Target.UUID);
                string how = !resolved.Hit ? "misses" : resolved.Quality switch { HitQuality.Barely => "barely hits", HitQuality.Direct => "hits directly", _ => "hits" };
                Console.WriteLine($"[{Now,4}]   {attacker}'s {resolved.Attack?.Name ?? "attack"} {how} {target} (hit rate {resolved.HitRate:P0})");
            };
            combat.CombatantStateChanged += change =>
            {
                Console.WriteLine($"[{Now,4}]   {combat.NameOf(change.Combatant.UUID)} is now {Describe(change.Now)}");
            };
            combat.TurnSkipped += combatant => Console.WriteLine($"[{Now,4}] {combat.NameOf(combatant.UUID)}'s turn passes");
            combat.EventOccurred += occurred =>
            {
                switch (occurred.Event)
                {
                    case GuardStateCard<int> guard when combat.Combatants.FirstOrDefault(c => ReferenceEquals(c.HealthMeter, guard.Health)) is Combatant<int> owner:
                        Console.WriteLine($"[{Now,4}]   {combat.NameOf(owner.UUID)}'s Guard: {guard.Face}");
                        break;
                    case EventBundle<int, ActionFace> { IsFinished: true } bundle:
                        Console.WriteLine($"[{Now,4}]   {combat.NameOf(bundle.Face.UserSlot)}'s {bundle.Face.Name} is over");
                        break;
                    case IStatusEvent<int> { IsCancelled: false } status:
                        Console.WriteLine($"[{Now,4}]   {combat.NameOf(status.Target.UUID)} {(status.IsFinished ? "no longer has" : "has")} {status.Status}");
                        break;
                }
            };
        }
        static string Describe(CombatantState state)
        {
            return state switch { CombatantState.KnockedOut => "knocked out", CombatantState.Dead => "dead", _ => "up" };
        }
        /// <summary>
        /// A stat multiplier written as a ratio, the way ExactRatios says: against 1 unless --exact was given.
        /// </summary>
        static string AsRatio(Rational<long> multiplier)
        {
            return ExactRatios ? AsExactRatio(multiplier) : AsRatioToOne(multiplier);
        }
        /// <summary>
        /// A stat multiplier written against 1, which is how a player should see it: 1.40:1 for one that is raised, 1:1.40 for one lowered by as much, and 1:1 for neither.
        /// One side is always 1, so however many buffs and debuffs went into it, it reads as "this many times as much" or "one part in this many".
        /// </summary>
        static string AsRatioToOne(Rational<long> multiplier)
        {
            if (multiplier == Rational<long>.One)
            {
                return "1:1";
            }
            if (multiplier.Numerator == 0)
            {
                return "0:1";
            }
            static string Rounded(Rational<long> number) => RationalConversion.FromRational<double>(number).ToString("F2", CultureInfo.CurrentCulture);
            return multiplier > Rational<long>.One ? $"{Rounded(multiplier)}:1" : $"1:{Rounded(Rational<long>.One / multiplier)}";
        }
        /// <summary>
        /// A stat multiplier written as the exact fraction it is: 7:5. For a detail view, since several changes on one stat can come to a ratio that is hard to read.
        /// </summary>
        static string AsExactRatio(Rational<long> multiplier)
        {
            return $"{multiplier.Numerator}:{multiplier.Denominator}";
        }
        public static void PrintEveryone(Combat<int> combat)
        {
            foreach (Combatant<int> combatant in combat.Combatants)
            {
                CombatantView<int> view = combat.View(combatant);
                //A stat at neutral isn't shown at all
                string stats = string.Join(" ", view.StatMultipliers.Where(stat => stat.Value != Rational<long>.One).Select(stat => $"{stat.Key} {AsRatio(stat.Value)}"));
                string meters = string.Join(" ", view.Meters.Select(meter => $"{meter.Key} {meter.Value}"));
                string statuses = string.Join(" ", view.Statuses.Keys);
                string bleeding = combat.BleedOutlookFor(combatant) switch { BleedOutlook.Fatal => " BLEEDING OUT", BleedOutlook.Bleeding => " bleeding", _ => "" };
                string guard = view.Guard is null ? "" : $" Guard {view.Guard}";
                string turn = view.HasTurnComing ? $" turn in {view.TimeToTurn}" : "";
                Console.WriteLine($"  {(view.IsPlayerControlled ? "*" : " ")} {view.Name,-8} {view.Health,4}/{view.MaxHealth,-4} {Describe(view.State),-11}{guard}{bleeding}{turn} {stats} {meters} {statuses}".TrimEnd());
            }
        }
        /// <summary>
        /// Asks whoever is at the terminal what a player's combatant does.
        /// </summary>
        private sealed class ConsoleInput : IPlayerInput<int>
        {
            public Candidate<int>? Choose(Combatant<int> clonedCombatant, Combat<int> simulationBase, IReadOnlyList<Candidate<int>> candidates)
            {
                Console.WriteLine();
                Console.WriteLine($"[{Now,4}] {simulationBase.NameOf(clonedCombatant.UUID)}'s turn");
                PrintEveryone(simulationBase);
                if (candidates.Count == 0)
                {
                    Console.WriteLine("  Nothing it can do. It waits.");
                    return null;
                }
                Outcome<int> ifNothing = simulationBase.ForecastNothing();
                for (int i = 0; i < candidates.Count; i++)
                {
                    Candidate<int> candidate = candidates[i];
                    Outcome<int> outcome = simulationBase.OutcomeOf(candidate.Actions);
                    List<string> effects = [];
                    foreach (CombatantOutcome<int> after in outcome.Combatants.Values)
                    {
                        CombatantOutcome<int> otherwise = ifNothing.Combatants[after.Slot];
                        int change = after.Health - otherwise.Health;
                        string name = simulationBase.NameOf(after.Slot);
                        if (after.State != otherwise.State)
                        {
                            //A forecast's times are from now, so they are added to the fight's own time for showing
                            effects.Add($"{name} {Describe(after.State)}" + (after.WentDown ? $" at {Now + after.WentDownAt}" : ""));
                        }
                        else if (change != 0)
                        {
                            effects.Add($"{name} {change:+#;-#}");
                        }
                        foreach (GuardChange<int> guard in after.GuardChanges.Where(g => !otherwise.GuardChanges.Contains(g)))
                        {
                            effects.Add($"{name}'s Guard {guard.Transition} at {Now + guard.Time}");
                        }
                    }
                    if (outcome.Ending != ifNothing.Ending && outcome.Ending != TerminationType.NoEvents)
                    {
                        effects.Add($"ends the fight: {outcome.Ending}");
                    }
                    string targets = candidate.Choice.Targets == TargetKind.Self || candidate.Choice.Kind != ChoiceKind.Attack ? "" : " at " + string.Join(", ", candidate.TargetSlots.Select(simulationBase.NameOf));
                    Console.WriteLine($"  {i + 1,2}. {candidate.Choice.Name}{targets}: {(effects.Count == 0 ? "no change predicted" : string.Join("; ", effects))}");
                }
                //When each of the others is next able to decide, which is how far those predictions can be trusted
                string nextTurns = string.Join(", ", ifNothing.Combatants.Values.Where(o => o.HasNextTurn).OrderBy(o => o.NextTurnAt).Select(o => $"{simulationBase.NameOf(o.Slot)} at {Now + o.NextTurnAt}"));
                Console.WriteLine($"  Next to decide: {(nextTurns.Length == 0 ? "nobody" : nextTurns)}");
                while (true)
                {
                    Console.Write("  Pick a number: ");
                    string? line = Console.ReadLine();
                    if (line is null)
                    {
                        //Nothing more to read (input was piped in and has run out), so take the first
                        Console.WriteLine("1");
                        return candidates[0];
                    }
                    if (int.TryParse(line.Trim(), out int pick) && pick >= 1 && pick <= candidates.Count)
                    {
                        return candidates[pick - 1];
                    }
                    Console.WriteLine($"  That isn't a number from 1 to {candidates.Count}.");
                }
            }
        }
    }
}
