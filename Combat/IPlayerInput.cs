using Combatants;
using CoreMetrics;
using System.Numerics;
using Timeline;

namespace Combat
{
    /// <summary>
    /// What a PlayerCommander asks for the player's choice. Whatever talks to the player implements this: a terminal, say.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    /// <typeparam name="T">The numeric type used for the timeline in the combat</typeparam>
    public interface IPlayerInput<T> where T : INumber<T>
    {
        /// <summary>
        /// Asks the player what a combatant does. It is called from inside Combat.Run, which waits for the answer.
        /// </summary>
        /// <param name="clonedCombatant">The clone of the combatant whose turn it is</param>
        /// <param name="simulationBase">A clone of the combat, for showing where things stand and for forecasting any of the candidates</param>
        /// <param name="candidates">Everything the combatant is allowed to do right now. Empty if there is nothing</param>
        /// <returns>The one the player picked. Null to wait for the Standard Delay</returns>
        Candidate<T>? Choose(Combatant<T> clonedCombatant, Combat<T> simulationBase, IReadOnlyList<Candidate<T>> candidates);
    }
}
