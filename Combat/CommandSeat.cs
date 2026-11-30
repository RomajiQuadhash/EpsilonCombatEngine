using Combatants;
using CoreMetrics;
using Meters;
using System.Numerics;
using Timeline;
using Timeline.OkazoOptionalProperties;

namespace Combat
{
    /// <summary>
    /// What the combat keeps for each combatant that has a commander, so that it can ask that commander for a turn without knowing which kind of combatant it commands.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    /// <typeparam name="T">The numeric type used for the timeline</typeparam>
    internal interface ICommandSeat<T> where T : INumber<T>
    {
        /// <summary>
        /// Asks the commander what the combatant in this seat does, on a clone of the combat.
        /// </summary>
        /// <param name="simulationBase">A clone of the combat, which has the clone of the combatant in the same slot</param>
        IEnumerable<Action<T>> AskForTurn(AbstractCombat<T> simulationBase);
    }

    /// <summary>
    /// Implementation of ICommandSeat
    /// </summary>
    /// <typeparam name="T">The numeric type used for the timeline</typeparam>
    /// <typeparam name="C">Combatant type. At current moment, must be Combatant</typeparam>
    /// <param name="slot">The numerical identifier of where the combatant "is". UUID of the Combatant currently</param>
    /// <param name="commander">The commander on this seat</param>
    /// <remarks>Claude written, Romaji approved after adding documentation.</remarks>
    internal sealed class CommandSeat<T, C>(int slot, AbstractCommander<T, C> commander) : ICommandSeat<T> where T : INumber<T> where C : Combatant<T>
    {
        public IEnumerable<Action<T>> AskForTurn(AbstractCombat<T> simulationBase)
        {
            if (!simulationBase.ConvertToCombatant.TryGetValue(slot, out Combatant<T>? combatantClone) || combatantClone is not C typedClone)
            {
                throw new InvalidOperationException($"The clone of the combat has no combatant of type {typeof(C).Name} in slot {slot}");
            }
            return commander.TakeTurn(typedClone, simulationBase);
        }
    }
}
