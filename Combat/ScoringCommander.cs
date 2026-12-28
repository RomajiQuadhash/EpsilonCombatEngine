using Combatants;
using CoreMetrics;
using System.Numerics;
using Timeline;

namespace Combat
{
    /// <summary>
    /// An AI that forecasts what each thing its combatant could do would lead to, scores each forecast, and picks among them, usually one of the best.
    /// The score is what the candidate does beyond doing nothing, in percent of maximum health:
    /// damage to opponents and a reward for each one knocked out, less (times Preservation) damage to its own side and a penalty for each of them that goes down,
    /// plus the Choice's Bias. A forecast that ends with its side winning is worth VictoryValue, less for each turn the other side gets first, whatever else is in it.
    /// The pick is a soft max over the scores, at the Temperature. It needs a Combat, which is what forecasts.
    /// </summary>
    /// <remarks>
    /// Outside of testing, an AI commander only runs combatants that aren't player controlled. Nothing here depends on that:
    /// "its side" is everyone with the same IsPlayerControlled as its combatant.
    /// Claude written, Romaji approved with minor syntax changes
    /// </remarks>
    /// <typeparam name="T">The numeric type used for the timeline in the combat</typeparam>
    /// <param name="settings">The settings to score and pick with. Null for the defaults</param>
    public class ScoringCommander<T>(AiSettings? settings = null) : ChoiceCommander<T> where T : INumber<T>
    {
        /// <summary>
        /// The settings this commander scores and picks with.
        /// </summary>
        public AiSettings Settings { get; } = settings ?? new AiSettings();
        
        /// <summary>
        /// Scores each choice based on the settings
        /// </summary>
        /// <param name="clonedCombatant"></param>
        /// <param name="simulationBase"></param>
        /// <returns></returns>
        public override IEnumerable<Action<T>> TakeTurn(Combatant<T> clonedCombatant, AbstractCombat<T> simulationBase)
        {
            Combat<T> combat = CommanderHelp.AsCombat(simulationBase);
            List<Candidate<T>> candidates = [.. CandidatesFor(combat, clonedCombatant)];
            if (candidates.Count == 0)
            {
                return CommanderHelp.Wait<T>(clonedCombatant.UUID);
            }
            ICombatRng rng = combat.SharedRng;
            if (candidates.Count > Settings.CandidateLimit && Settings.CandidateLimit > 0)
            {
                //Move a random one to the front for each place there is, and keep only those
                for (int i = 0; i < Settings.CandidateLimit; i++)
                {
                    int pick = rng.RandInRange(i, candidates.Count - 1, ReasonForRNG.AIDecisionMaking);
                    (candidates[i], candidates[pick]) = (candidates[pick], candidates[i]);
                }
                candidates.RemoveRange(Settings.CandidateLimit, candidates.Count - Settings.CandidateLimit);
            }
            Outcome<T> ifNothing = combat.ForecastNothing();
            List<double> scores = [.. candidates.Select(candidate => Score(combat.OutcomeOf(candidate.Actions), ifNothing, clonedCombatant, candidate.Choice))];
            return candidates[Pick(scores, rng)].Actions;
        }
        /// <summary>
        /// Scores one forecast against doing nothing, for the combatant being commanded.
        /// </summary>
        /// <param name="outcome">What the candidate leads to</param>
        /// <param name="ifNothing">What doing nothing leads to</param>
        /// <param name="self">The combatant being commanded</param>
        /// <param name="choice">The Choice the candidate came from, for its Bias</param>
        public double Score(Outcome<T> outcome, Outcome<T> ifNothing, Combatant<T> self, Choice choice)
        {
            bool player = self.IsPlayerControlled;
            bool won = player ? outcome.Ending == TerminationType.Victory : outcome.PlayersLost;
            if (won)
            {
                int theirTurns = player ? outcome.Turns.Count - outcome.PlayerTurns : outcome.PlayerTurns;
                return Settings.VictoryValue * Settings.DecayScale / (Settings.DecayScale + theirTurns);
            }
            double good = 0;
            double bad = 0;
            foreach (CombatantOutcome<T> after in outcome.Combatants.Values)
            {
                if (!ifNothing.Combatants.TryGetValue(after.Slot, out CombatantOutcome<T>? otherwise) || after.MaxHealth <= 0)
                {
                    continue;
                }
                //Health counts as 0 for one that isn't up, so going down also counts as losing whatever health was left
                double lost = 100.0 * (otherwise.Health - after.Health) / after.MaxHealth;
                bool wentDownBecauseOfThis = after.State != CombatantState.Up && otherwise.State == CombatantState.Up;
                if (after.IsPlayerControlled != player)
                {
                    good += lost + (wentDownBecauseOfThis ? Settings.KoReward : 0);
                }
                else
                {
                    bad += lost;
                    if (wentDownBecauseOfThis)
                    {
                        bad += after.Slot == self.UUID ? Settings.SelfPenalty : Settings.DownPenalty;
                    }
                }
            }
            return good - bad * Settings.Preservation + choice.BiasAsNumber;
        }
        /// <summary>
        /// Picks one of the scores: the hard line first, then a soft max at the temperature.
        /// </summary>
        /// <returns>The index of the one picked</returns>
        private int Pick(List<double> scores, ICombatRng rng)
        {
            List<int> considered = Enumerable.Range(0, scores.Count).ToList();
            if (Settings.HardLine is double line && scores.Any(score => score > line))
            {
                considered = [.. considered.Where(i => scores[i] >= line)];
            }
            double best = considered.Max(i => scores[i]);
            if (Settings.Temperature <= 0)
            {
                return considered.First(i => scores[i] == best);
            }
            //The best score is taken away from each before the exponent, so that a very large score can't overflow
            List<double> weights = [.. considered.Select(i => Math.Exp((scores[i] - best) / Settings.Temperature))];
            double rolled = rng.RandInRange(0.0, 1.0, ReasonForRNG.AIDecisionMaking) * weights.Sum();
            for (int i = 0; i < considered.Count; i++)
            {
                rolled -= weights[i];
                if (rolled < 0)
                {
                    return considered[i];
                }
            }
            return considered[^1];
        }
    }
}
