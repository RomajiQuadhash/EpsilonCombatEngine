using Combatants;
using CoreMetrics;
using System.Numerics;
using Timeline;

namespace Combat
{
    /// <summary>
    /// A commander that hands each decision to a player, through an IPlayerInput. This is for driving a combat with Run, which waits inside TakeTurn.
    /// Something that can't wait there (a game's own loop) uses Combat.Step and SubmitTurn and needs no commander of this kind.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    /// <typeparam name="T">The numeric type used for the timeline in the combat</typeparam>
    /// <param name="input">What asks the player</param>
    public class PlayerCommander<T>(IPlayerInput<T> input) : ChoiceCommander<T> where T : INumber<T>
    {
        /// <summary>
        /// What asks the player.
        /// </summary>
        public IPlayerInput<T> Input { get; } = input;
        /// <inheritdoc/>
        public override IEnumerable<Action<T>> TakeTurn(Combatant<T> clonedCombatant, AbstractCombat<T> simulationBase)
        {
            Combat<T> combat = CommanderHelp.AsCombat(simulationBase);
            Candidate<T>? chosen = Input.Choose(clonedCombatant, combat, CandidatesFor(combat, clonedCombatant));
            return chosen?.Actions ?? CommanderHelp.Wait<T>(clonedCombatant.UUID);
        }
    }
}
