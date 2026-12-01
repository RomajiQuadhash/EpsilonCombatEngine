using Combatants;
using CoreMetrics;
using Meters;
using Timeline;
using Timeline.OkazoOptionalProperties;

namespace Combat
{
    /// <summary>
    /// Thrown when a combatant's turn is over, it is still up, and nothing has scheduled its next turn. It might never act again.
    /// </summary>
    /// <remarks>Claude written, Romaji approved after small wording change</remarks>
    public class MissingTurnException : InvalidActionException
    {
        /// <summary>
        /// The combatant with no turn.
        /// </summary>
        public object? Combatant { get; }
        public MissingTurnException() { }
        public MissingTurnException(string message) : base(message) { }
        public MissingTurnException(string message, Exception innerException) : base(message, innerException) { }
        /// <param name="combatant">The combatant with no turn</param>
        public MissingTurnException(object combatant)
            : base($"{combatant} is up and its turn is over, but none of its actions scheduled its next turn. It might never act again.")
        {
            Combatant = combatant;
        }
    }
}
