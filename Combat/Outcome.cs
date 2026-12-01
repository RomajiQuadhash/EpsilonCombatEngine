using Combatants;
using System.Numerics;
using Timeline;

namespace Combat
{
    /// <summary>
    /// What a simulation came to.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    /// <typeparam name="T">The numeric type used for the timeline</typeparam>
    /// <param name="Ending">How it ended. NoEvents means the fight was still going when nothing more was due to happen</param>
    /// <param name="EndTime">How long from when the forecast was made until it ended</param>
    /// <param name="Combatants">Each combatant at the end, by slot</param>
    /// <param name="Turns">Every turn that came up, in order. Nobody acted on them</param>
    /// <param name="PlayerTurns">How many of those turns were a player controlled combatant's</param>
    public sealed record Outcome<T>(TerminationType Ending, T EndTime, IReadOnlyDictionary<int, CombatantOutcome<T>> Combatants, IReadOnlyList<TurnNote<T>> Turns, int PlayerTurns) where T : INumber<T>
    {
        /// <summary>
        /// True if the fight ended with the players losing.
        /// </summary>
        public bool PlayersLost => Ending is TerminationType.Killed or TerminationType.DefeatedKO;
    }
}
