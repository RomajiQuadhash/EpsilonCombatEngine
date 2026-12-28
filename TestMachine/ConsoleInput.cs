using Combat;
using Combatants;
using System.Numerics;
using Timeline;
using System.Diagnostics;
using ScenarioLoading;

namespace TestMachine
{
    /// <summary>
    /// Asks whoever is at the terminal what a player's combatant does, in two steps: first what to do, then at whom, so a long list of every pairing never has to be read.
    /// Each line says what it is predicted to lead to, and when the attack would land.
    /// ?N at either step shows more about choice N: what it does in full, and every combatant's lanes as they would be if it were taken.
    /// l when choosing what to do draws the lanes as things stand, whether or not they are switched on for every turn.
    /// </summary>
    /// <remarks>
    /// When there is nothing more to read (input was piped in and has run out), it takes the first of whatever it is asking.
    /// Claude written, Romaji approved
    /// </remarks>
    /// <typeparam name="T">The numeric type used for the combat's timeline</typeparam>
    /// <param name="log">What writes the fight, which also keeps its lanes</param>
    /// <param name="lanes">True to draw every combatant's lane at the start of each turn</param>
    /// <param name="logging">True to log the fight details at the end of the fight</param>
    internal sealed class ConsoleInput<T>(FightLog<T> log, bool lanes, bool logging) : IPlayerInput<T> where T : INumber<T>
    {
        /// <summary>
        /// If true, data is logged about the run so it can be added to a JSON record of the fight, for later analysis.
        /// </summary>
        public bool Logging { get; } = logging;
        /// <summary>
        /// Preliminary information about the run, updated as the run goes on. Merged with other information at the end.
        /// </summary>
        public LogRecord Record { get; private set; } = new LogRecord
        {
            Scenario = null, //Any null or empty values are filled in at the end, when the run is over and the final values are known
            Ruleset = "",
            TimelineNumberFormat = "",
            Outcome = "",
            Turns = 0,
            TimeScale = null,
            PromptSeconds = [],
            QuestionMarkNUses = 0,
            LanesUses = 0,
            ComingUpUses = 0,
        };
        public Candidate<T>? Choose(Combatant<T> clonedCombatant, Combat<T> simulationBase, IReadOnlyList<Candidate<T>> candidates)
        {
            string name = simulationBase.NameOf(clonedCombatant.UUID);
            Console.WriteLine();
            Console.WriteLine($"{FightLog<T>.Show(log.Now),5} ==== {name}'s turn ".PadRight(60, '='));
            log.PrintEveryone(simulationBase);
            FightLog<T>.PrintUpcoming(simulationBase);
            if (lanes)
            {
                log.PrintLanes(simulationBase);
            }
            if (candidates.Count == 0)
            {
                Console.WriteLine("   Nothing it can do. It waits.");
                if (Logging)
                {
                    Record = Record with { Turns = Record.Turns + 1 }; //The combatant still had a turn, even if it did nothing and so there was no time spent prompting for it
                }
                return null;
            }
            Outcome<T> ifNothing = simulationBase.ForecastNothing();
            //Grouped by Choice, in the order the combatant lists them
            List<List<Candidate<T>>> actions = [.. candidates.GroupBy(candidate => candidate.Choice).Select(group => group.ToList())];
            Dictionary<Candidate<T>, string> predictions = candidates.ToDictionary(candidate => candidate, candidate => Predict(simulationBase, clonedCombatant.UUID, candidate, ifNothing));
            var sw = Stopwatch.StartNew();
            try
            {
                while (true)
                {
                    Console.WriteLine("   What does it do?");
                    for (int i = 0; i < actions.Count; i++)
                    {
                        Choice choice = actions[i][0].Choice;
                        string detail = actions[i].Count == 1 ? $"{TargetsOf(simulationBase, actions[i][0])}{predictions[actions[i][0]]}" : $"pick one of {actions[i].Count} targets";
                        Console.WriteLine($"   {i + 1,2}. {choice.Name,-14} {Timing(clonedCombatant, choice),-26} {detail}");
                    }
                    Console.WriteLine("   (?N: what choice N does, and its timeline   l: the timeline as it stands)");
                    //One button for knowing more, which opens a list of its own, so there aren't two buttons for every choice
                    DiscordButtons.Offer([.. actions.Select((group, i) => (group[0].Choice.Name, (i + 1).ToString())), ("About a choice", "?"), ("Timeline", "l")]);
                    AnswerKind answer = Ask(actions.Count, false, true, out int action);
                    if (answer == AnswerKind.NothingMore)
                    {
                        return actions[0][0];
                    }
                    if (answer == AnswerKind.Lanes)
                    {
                        log.PrintLanes(simulationBase);
                        if (Logging)
                        {
                            Record = Record with { LanesUses = Record.LanesUses + 1 };
                        }
                        continue;
                    }
                    if (answer == AnswerKind.Which)
                    {
                        Console.WriteLine("   About which choice?");
                        DiscordButtons.Offer([.. actions.Select((group, i) => (group[0].Choice.Name, (i + 1).ToString())), ("Back", "0")]);
                        //Here a plain number means "about that one", as ?N does
                        AnswerKind which = Ask(actions.Count, true, false, out int about);
                        if (which == AnswerKind.NothingMore)
                        {
                            return actions[0][0];
                        }
                        if (which is AnswerKind.Pick or AnswerKind.About && about > 0)
                        {
                            Describe(simulationBase, clonedCombatant, actions[about - 1]);
                            if (Logging)
                            {
                                Record = Record with { QuestionMarkNUses = Record.QuestionMarkNUses + 1 };
                            }
                        }
                        continue;
                    }
                    List<Candidate<T>> targets = actions[action - 1];
                    if (answer == AnswerKind.About)
                    {
                        Describe(simulationBase, clonedCombatant, targets);
                        if (Logging)
                        {
                            Record = Record with { QuestionMarkNUses = Record.QuestionMarkNUses + 1 };
                        }
                        continue;
                    }
                    if (targets.Count == 1)
                    {
                        return targets[0];
                    }
                    while (true)
                    {
                        Console.WriteLine($"   {targets[0].Choice.Name} at whom? (?N for the timeline if you took it at N)");
                        for (int i = 0; i < targets.Count; i++)
                        {
                            Console.WriteLine($"   {i + 1,2}. {string.Join(", ", targets[i].TargetSlots.Select(simulationBase.NameOf)),-14} {predictions[targets[i]]}");
                        }
                        Console.WriteLine("    0. back");
                        List<string> targetNames = [.. targets.Select(target => string.Join(", ", target.TargetSlots.Select(simulationBase.NameOf)))];
                        DiscordButtons.Offer([.. targetNames.Select((name, i) => (name, (i + 1).ToString())), ("Preview", "?"), ("Back", "0")]);
                        AnswerKind answerTarget = Ask(targets.Count, true, false, out int target);
                        if (answerTarget == AnswerKind.NothingMore)
                        {
                            return targets[0];
                        }
                        if (answerTarget == AnswerKind.Which)
                        {
                            Console.WriteLine("   Preview at whom?");
                            DiscordButtons.Offer([.. targetNames.Select((name, i) => (name, (i + 1).ToString())), ("Back", "0")]);
                            //Here a plain number means "preview that one", as ?N does
                            AnswerKind which = Ask(targets.Count, true, false, out int previewed);
                            if (which == AnswerKind.NothingMore)
                            {
                                return targets[0];
                            }
                            if (which is AnswerKind.Pick or AnswerKind.About && previewed > 0)
                            {
                                Preview(simulationBase, targets[previewed - 1]);
                                if (Logging)
                                {
                                    Record = Record with { QuestionMarkNUses = Record.QuestionMarkNUses + 1 };
                                }
                            }
                            continue;
                        }
                        if (answerTarget == AnswerKind.About && target > 0)
                        {
                            Preview(simulationBase, targets[target - 1]);
                            if (Logging)
                            {
                                Record = Record with { QuestionMarkNUses = Record.QuestionMarkNUses + 1 };
                            }
                            continue;
                        }
                        if (answerTarget == AnswerKind.Pick && target > 0)
                        {
                            return targets[target - 1];
                        }
                        break;
                    }
                }
            }
            finally
            {
                sw.Stop();
                if (Logging)
                {
                    Record = Record with
                    {
                        PromptSeconds = [.. Record.PromptSeconds, sw.Elapsed.TotalSeconds],
                        Turns = Record.Turns + 1
                    };
                }
            }
        }
 
        /// <summary>
        /// Says what a choice does in full, and with one target draws the lanes as they would be if it were taken.
        /// </summary>
        /// <param name="simulationBase">The base simulation to preview the choice in</param>
        /// <param name="combatant">The combatant making the choice</param>
        /// <param name="targets">The choice's candidates, one for each target it could be aimed at</param>
        private void Describe(Combat<T> simulationBase, Combatant<T> combatant, List<Candidate<T>> targets)
        {
            foreach (string line in ChoiceInfo.Describe(targets[0].Choice, combatant))
            {
                Console.WriteLine($"   {line}");
            }
            if (targets.Count == 1)
            {
                Preview(simulationBase, targets[0]);
            }
            else
            {
                Console.WriteLine("   It has several targets: pick it, then ?N there for the timeline at each.");
            }
        }
        /// <summary>
        /// Draws every combatant's lanes as they would be if a candidate were taken, the way a game would preview a choice before it is made.
        /// </summary>
        private void Preview(Combat<T> simulationBase, Candidate<T> candidate)
        {
            Console.WriteLine($"   If you took {candidate.Choice.Name}{(candidate.TargetSlots.Count == 0 ? "" : " at " + string.Join(", ", candidate.TargetSlots.Select(simulationBase.NameOf)))}:");
            log.PrintLanes(simulationBase, candidate.Actions);
        }
        /// <summary>
        /// Asks for a number from 1 to the most there is, or 0 for going back if that is allowed, or ?N to know more about N, or ? to pick which to know more about,
        /// or l for the lanes if they can be asked for.
        /// </summary>
        /// <param name="most">The highest number that can be given</param>
        /// <param name="canGoBack">True if 0 goes back</param>
        /// <param name="lanesCanBeAsked">True if l asks for the lanes</param>
        /// <param name="number">The number given: picked (0 to go back), or asked about. 0 if there was none</param>
        /// <returns>What kind of answer it was</returns>
        private static AnswerKind Ask(int most, bool canGoBack, bool lanesCanBeAsked, out int number)
        {
            while (true)
            {
                Console.Write("   > ");
                string? line = ConsoleLine.Read();
                if (line is null)
                {
                    //Nothing more to read, which takes the first
                    Console.WriteLine("1");
                    number = 0;
                    return AnswerKind.NothingMore;
                }
                string text = line.Trim();
                if (text == "?")
                {
                    number = 0;
                    return AnswerKind.Which;
                }
                if (lanesCanBeAsked && text.Equals("l", StringComparison.OrdinalIgnoreCase))
                {
                    number = 0;
                    return AnswerKind.Lanes;
                }
                bool about = text.StartsWith('?');
                if (int.TryParse(about ? text[1..].Trim() : text, out number) && number >= (canGoBack && !about ? 0 : 1) && number <= most)
                {
                    return about ? AnswerKind.About : AnswerKind.Pick;
                }
                Console.WriteLine($"   That isn't a number from {(canGoBack ? 0 : 1)} to {most}, or ? and one from 1 to {most}, or ? alone{(lanesCanBeAsked ? ", or l" : "")}.");
            }
        }
        /// <summary>
        /// How long from now a Choice would land and the combatant would next decide, worked out from its speed right now.
        /// </summary>
        private string Timing(Combatant<T> combatant, Choice choice)
        {
            AttackParameters parameters = choice.Parameters;
            T windup = combatant.SpeedAdjusted(AttackWorking.ToTime<T>(parameters.Windup));
            T next = windup + AttackWorking.ToTime<T>(parameters.OwnTime) + combatant.SpeedAdjusted(AttackWorking.ToTime<T>(parameters.DelayAfter));
            string lands = parameters.Beats.Count == 0 ? "" : $"lands in {FightLog<T>.Show(windup + AttackWorking.ToTime<T>(parameters.Beats[0].Offset))}, ";
            string cost = parameters.Costs is null ? "" : " " + string.Join(" ", parameters.Costs.Select(cost => $"{cost.Meter}-{cost.Amount}"));
            return $"[{lands}next in {FightLog<T>.Show(next)}{cost}]";
        }
        private static string TargetsOf(Combat<T> simulationBase, Candidate<T> candidate)
        {
            return candidate.Choice.Kind != ChoiceKind.Attack || candidate.Choice.Targets == TargetKind.Self ? "" : $"at {string.Join(", ", candidate.TargetSlots.Select(simulationBase.NameOf))}: ";
        }
        /// <summary>
        /// What a candidate is predicted to lead to, against doing nothing, run to the end: the damage and healing each combatant takes (and what it would take without this choice),
        /// who goes down and how long from now, Guard changes, and the ending if it changes it. Times are how long from now.
        /// </summary>
        /// <remarks>
        /// Damage is counted on the health meter, since health shows 0 for anyone down: a hit on someone who goes down either way still shows, and so does them going down sooner.
        /// Someone on your side going down is shown even if it happens either way, since it is what most needs seeing.
        /// The prediction assumes every hit lands and is Normal, and that nobody decides anything more, so it is only good until someone's next turn.
        /// </remarks>
        /// <param name="slot">The slot of the combatant deciding</param>
        /// <param name="simulationBase">The base simulation to preview the choice in</param>
        /// <param name="candidate">The candidate choice to predict the outcome of</param>
        /// <param name="ifNothing">The outcome of doing nothing, to compare against</param>
        private string Predict(Combat<T> simulationBase, int slot, Candidate<T> candidate, Outcome<T> ifNothing)
        {
            Outcome<T> outcome = simulationBase.OutcomeOf(candidate.Actions);
            bool mySide = outcome.Combatants[slot].IsPlayerControlled;
            List<string> effects = [];
            foreach (CombatantOutcome<T> after in outcome.Combatants.Values)
            {
                CombatantOutcome<T> before = ifNothing.Combatants[after.Slot];
                List<string> parts = [];
                bool changed = after.DamageTaken != before.DamageTaken || after.HealingTaken != before.HealingTaken;
                if (after.DamageTaken > 0 || before.DamageTaken > 0)
                {
                    parts.Add((after.DamageTaken == 0 ? "no damage" : $"-{after.DamageTaken}") + (after.DamageTaken != before.DamageTaken ? $" ({before.DamageTaken} without it)" : ""));
                }
                if (after.HealingTaken > 0 || before.HealingTaken > 0)
                {
                    parts.Add((after.HealingTaken == 0 ? "no healing" : $"+{after.HealingTaken}") + (after.HealingTaken != before.HealingTaken ? $" ({before.HealingTaken} without it)" : ""));
                }
                string down = after.State == CombatantState.Dead ? "DEAD" : "KO";
                string downIn = $"in {FightLog<T>.Show(after.WentDownAt)}";
                if (after.State != before.State)
                {
                    parts.Add(after.WentDown ? $"{down} {downIn}" : "stays up");
                    changed = true;
                }
                else if (after.WentDown && before.WentDown && after.WentDownAt != before.WentDownAt)
                {
                    //Going down sooner (or later) is a change even when the end is the same
                    parts.Add($"{down} {downIn}, not in {FightLog<T>.Show(before.WentDownAt)}");
                    changed = true;
                }
                else if (after.WentDown && after.IsPlayerControlled == mySide)
                {
                    parts.Add($"{down} {downIn} anyway");
                    changed = true;
                }
                //A Guard that Breaks leaves Staggered at the same moment, which says nothing worth showing
                foreach (GuardChange<T> guard in after.GuardChanges.Where(g => !before.GuardChanges.Contains(g)
                    && !(g.Transition == GuardTransition.LeftStaggered && after.GuardChanges.Contains(new GuardChange<T>(g.Time, GuardTransition.BecameBroken)))))
                {
                    string transition = guard.Transition switch
                    {
                        GuardTransition.BecameStaggered => "Staggered",
                        GuardTransition.BecameBroken => "BROKEN",
                        GuardTransition.LeftStaggered => "unstaggered",
                        _ => "restored",
                    };
                    parts.Add($"Guard {transition} in {FightLog<T>.Show(guard.Time)}");
                    changed = true;
                }
                //Only those this choice makes a difference to, or who go down on your side
                if (changed)
                {
                    effects.Add($"{simulationBase.NameOf(after.Slot)} {string.Join(", ", parts)}");
                }
            }
            if (outcome.Ending != ifNothing.Ending && outcome.Ending != TerminationType.NoEvents)
            {
                effects.Add($"ends the fight: {outcome.Ending}");
            }
            return effects.Count == 0 ? "no change" : string.Join("; ", effects);
        }
    }
}
