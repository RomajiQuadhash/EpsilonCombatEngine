using Combatants;
using System.Numerics;
using Timeline;

namespace Combat
{
    /// <summary>
    /// One combatant at the end of a simulation.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    /// <param name="Slot">Its slot</param>
    /// <param name="IsPlayerControlled">Which side it is on</param>
    /// <param name="Health">The health it counted as having at the end: 0 if it wasn't up</param>
    /// <param name="MaxHealth">The most health it can have</param>
    /// <param name="State">Up, knocked out or dead at the end</param>
    /// <param name="WentDown">True if it was up at the start and stopped being up at some point</param>
    /// <param name="WentDownAt">How long from when the forecast was made until that first happened. Means nothing unless WentDown</param>
    /// <param name="HasNextTurn">True if a turn came up for it. That is when it would next be able to decide something, and so how far the prediction can be trusted</param>
    /// <param name="NextTurnAt">How long from when the forecast was made until its first turn. Means nothing unless HasNextTurn</param>
    /// <param name="GuardChanges">Each change of its Guard's state and when. The Guard meter's number is never given</param>
    /// <param name="DamageTaken">
    /// How much health it lost over the simulation, counted on its health meter and not on Health, so it still shows for one that ended at 0 or below either way.
    /// The meter is read each time something occurs, so damage and healing running between two moments count only for what they come to together
    /// </param>
    /// <param name="HealingTaken">How much health it gained over the simulation, counted the same way. A revive counts as healing</param>
    public sealed record CombatantOutcome<T>(int Slot, bool IsPlayerControlled, int Health, int MaxHealth, CombatantState State, bool WentDown, T WentDownAt,
        bool HasNextTurn, T NextTurnAt, IReadOnlyList<GuardChange<T>> GuardChanges, int DamageTaken = 0, int HealingTaken = 0) where T : INumber<T>;
    /// <summary>
    /// A Guard changing state in a simulation.
    /// </summary>
    /// <param name="Time">How long from when the forecast was made until it changed</param>
    /// <param name="Transition">Which change it was</param>
    public readonly record struct GuardChange<T>(T Time, GuardTransition Transition) where T : INumber<T>;
}
