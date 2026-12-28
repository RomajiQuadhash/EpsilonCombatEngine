using Combatants;
using CoreMetrics;
using System.Numerics;
using Timeline;

namespace Combat
{
    /// <summary>
    /// The simplest AI: on each turn it picks at random among everything its combatant is allowed to do right now.
    /// If there is nothing, it waits for the Standard Delay.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    /// <typeparam name="T">The numeric type used for the timeline in the combat</typeparam>
    public class RandomCommander<T> : ChoiceCommander<T> where T : INumber<T>
    {
        /// <summary>
        /// Chooses a random action
        /// </summary>
        /// <param name="clonedCombatant"></param>
        /// <param name="simulationBase"></param>
        /// <returns></returns>
        public override IEnumerable<Action<T>> TakeTurn(Combatant<T> clonedCombatant, AbstractCombat<T> simulationBase)
        {
            BaseCombat<T> combat = CommanderHelp.AsBaseCombat(simulationBase);
            IReadOnlyList<Candidate<T>> candidates = CandidatesFor(combat, clonedCombatant);
            if (candidates.Count == 0)
            {
                return CommanderHelp.Wait<T>(clonedCombatant.UUID);
            }
            return candidates[combat.SharedRng.RandInRange(0, candidates.Count - 1, ReasonForRNG.AIDecisionMaking)].Actions;
        }
    }
}
