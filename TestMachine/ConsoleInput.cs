using Combat;
using Combatants;
using System.Numerics;
using Timeline;

namespace TestMachine
{
    /// <summary>
    /// Asks whoever is at the terminal what a player's combatant does, in two steps: first what to do, then at whom, so a long list of every pairing never has to be read.
    /// Each line says what it is predicted to lead to, and when the attack would land.
    /// </summary>
    /// <remarks>
    /// When there is nothing more to read (input was piped in and has run out), it takes the first of whatever it is asking.
    /// Claude written, Romaji approved
    /// </remarks>
    /// <typeparam name="T">The numeric type used for the combat's timeline</typeparam>
    internal sealed class ConsoleInput<T>(FightLog<T> log) : IPlayerInput<T> where T : INumber<T>
    {
        public Candidate<T>? Choose(Combatant<T> clonedCombatant, Combat<T> simulationBase, IReadOnlyList<Candidate<T>> candidates)
        {
            string name = simulationBase.NameOf(clonedCombatant.UUID);
            Console.WriteLine();
            Console.WriteLine($"{FightLog<T>.Show(log.Now),5} ==== {name}'s turn ".PadRight(60, '='));
            log.PrintEveryone(simulationBase);
            log.PrintUpcoming(simulationBase);
            if (candidates.Count == 0)
            {
                Console.WriteLine("   Nothing it can do. It waits.");
                return null;
            }
            Outcome<T> ifNothing = simulationBase.ForecastNothing();
            //Grouped by Choice, in the order the combatant lists them
            List<List<Candidate<T>>> actions = [.. candidates.GroupBy(candidate => candidate.Choice).Select(group => group.ToList())];
            Dictionary<Candidate<T>, string> predictions = candidates.ToDictionary(candidate => candidate, candidate => Predict(simulationBase, candidate, ifNothing));
            while (true)
            {
                Console.WriteLine("   What does it do?");
                for (int i = 0; i < actions.Count; i++)
                {
                    Choice choice = actions[i][0].Choice;
                    string detail = actions[i].Count == 1 ? $"{TargetsOf(simulationBase, actions[i][0])}{predictions[actions[i][0]]}" : $"pick one of {actions[i].Count} targets";
                    Console.WriteLine($"   {i + 1,2}. {choice.Name,-14} {Timing(clonedCombatant, choice),-26} {detail}");
                }
                int? action = Ask(actions.Count, false);
                if (action is null)
                {
                    return actions[0][0];
                }
                List<Candidate<T>> targets = actions[action.Value - 1];
                if (targets.Count == 1)
                {
                    return targets[0];
                }
                Console.WriteLine($"   {targets[0].Choice.Name} at whom?");
                for (int i = 0; i < targets.Count; i++)
                {
                    Console.WriteLine($"   {i + 1,2}. {string.Join(", ", targets[i].TargetSlots.Select(simulationBase.NameOf)),-14} {predictions[targets[i]]}");
                }
                Console.WriteLine("    0. back");
                int? target = Ask(targets.Count, true);
                if (target is null)
                {
                    return targets[0];
                }
                if (target.Value > 0)
                {
                    return targets[target.Value - 1];
                }
            }
        }
        /// <summary>
        /// Asks for a number from 1 to the most there is, or 0 for going back if that is allowed.
        /// </summary>
        /// <returns>The number, or null if there is nothing more to read</returns>
        private static int? Ask(int most, bool canGoBack)
        {
            while (true)
            {
                Console.Write("   > ");
                string? line = Console.ReadLine();
                if (line is null)
                {
                    Console.WriteLine("1");
                    return null;
                }
                //Echoed when piped in, so a log of a scripted run shows what was picked
                if (Console.IsInputRedirected)
                {
                    Console.WriteLine(line);
                }
                if (int.TryParse(line.Trim(), out int pick) && pick >= (canGoBack ? 0 : 1) && pick <= most)
                {
                    return pick;
                }
                Console.WriteLine($"   That isn't a number from {(canGoBack ? 0 : 1)} to {most}.");
            }
        }
        /// <summary>
        /// When a Choice would land and when the combatant would next decide, as times in the fight, worked out from its speed right now.
        /// </summary>
        private string Timing(Combatant<T> combatant, Choice choice)
        {
            AttackParameters parameters = choice.Parameters;
            T windup = combatant.SpeedAdjusted(AttackWorking.ToTime<T>(parameters.Windup));
            T next = windup + AttackWorking.ToTime<T>(parameters.OwnTime) + combatant.SpeedAdjusted(AttackWorking.ToTime<T>(parameters.DelayAfter));
            string lands = parameters.Beats.Count == 0 ? "" : $"lands {FightLog<T>.Show(log.Now + windup + AttackWorking.ToTime<T>(parameters.Beats[0].Offset))}, ";
            string cost = parameters.Costs is null ? "" : " " + string.Join(" ", parameters.Costs.Select(cost => $"{cost.Meter}-{cost.Amount}"));
            return $"[{lands}next {FightLog<T>.Show(log.Now + next)}{cost}]";
        }
        private static string TargetsOf(Combat<T> simulationBase, Candidate<T> candidate)
        {
            return candidate.Choice.Kind != ChoiceKind.Attack || candidate.Choice.Targets == TargetKind.Self ? "" : $"at {string.Join(", ", candidate.TargetSlots.Select(simulationBase.NameOf))}: ";
        }
        /// <summary>
        /// What a candidate is predicted to lead to, against doing nothing: health changes, who goes down and when, Guard changes, and the ending if it changes it.
        /// The prediction assumes every hit lands and is Normal, and that nobody decides anything more.
        /// </summary>
        private string Predict(Combat<T> simulationBase, Candidate<T> candidate, Outcome<T> ifNothing)
        {
            Outcome<T> outcome = simulationBase.OutcomeOf(candidate.Actions);
            List<string> effects = [];
            foreach (CombatantOutcome<T> after in outcome.Combatants.Values)
            {
                CombatantOutcome<T> otherwise = ifNothing.Combatants[after.Slot];
                int change = after.Health - otherwise.Health;
                string name = simulationBase.NameOf(after.Slot);
                if (after.State != otherwise.State)
                {
                    string state = after.State switch { CombatantState.KnockedOut => "KO", CombatantState.Dead => "DEAD", _ => "up" };
                    effects.Add($"{name} {state}" + (after.WentDown ? $" at {FightLog<T>.Show(log.Now + after.WentDownAt)}" : ""));
                }
                else if (change != 0)
                {
                    effects.Add($"{name} {change:+#;-#}");
                }
                foreach (GuardChange<T> guard in after.GuardChanges.Where(g => !otherwise.GuardChanges.Contains(g)))
                {
                    string transition = guard.Transition switch
                    {
                        GuardTransition.BecameStaggered => "Staggered",
                        GuardTransition.BecameBroken => "BROKEN",
                        GuardTransition.LeftStaggered => "unstaggered",
                        _ => "restored",
                    };
                    effects.Add($"{name}'s Guard {transition} at {FightLog<T>.Show(log.Now + guard.Time)}");
                }
            }
            if (outcome.Ending != ifNothing.Ending && outcome.Ending != TerminationType.NoEvents)
            {
                effects.Add($"ends the fight: {outcome.Ending}");
            }
            return effects.Count == 0 ? "no change predicted" : string.Join("; ", effects);
        }
    }
}
