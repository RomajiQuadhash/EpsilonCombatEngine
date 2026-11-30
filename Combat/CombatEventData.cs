using Combatants;
using CoreMetrics;
using Meters;
using Rationalz;
using System.Numerics;
using Timeline;

namespace Combat
{
    /// <summary>
    /// An event on the timeline that occurred.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    /// <param name="Time">In a simulation, how long after the simulation was made it occurred. Always 0 in a real combat, which doesn't count time</param>
    /// <param name="Event">The event</param>
    public readonly record struct OccurredEvent<T>(T Time, Okazo<T> Event) where T : INumber<T>;
    /// <summary>
    /// An action of a turn that was tried.
    /// </summary>
    /// <param name="Action">The action</param>
    /// <param name="Happened">False if it wasn't allowed, in which case it changed nothing</param>
    /// <param name="WhyNot">Why it wasn't allowed. Null if it happened</param>
    public readonly record struct CommittedAction<T>(Action<T> Action, bool Happened, string? WhyNot) where T : INumber<T>;
    /// <summary>
    /// A combatant going from one of up, knocked out and dead to another.
    /// </summary>
    /// <param name="Combatant">The combatant</param>
    /// <param name="Before">What it was</param>
    /// <param name="Now">What it is</param>
    /// <param name="Time">In a simulation, how long after the simulation was made the change was seen. Always 0 in a real combat, which doesn't count time</param>
    public readonly record struct StateChange<T>(Combatant<T> Combatant, CombatantState Before, CombatantState Now, T Time) where T : INumber<T>;
}
