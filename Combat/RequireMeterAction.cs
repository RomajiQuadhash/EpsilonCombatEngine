using Combatants;
using Rationalz;
using System.Numerics;

namespace Combat
{
    /// <summary>
    /// Changes nothing. It is only allowed while one of the combatant's own meters is inside a range, so an Option with this in it can only be picked then.
    /// This is how Progression opens and closes Options, and how Vibe gates them.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    /// <typeparam name="T">The numeric type used for the timeline inside</typeparam>
    /// <param name="CombatantUUID">The slot of the combatant whose meter is looked at</param>
    /// <param name="Meter">Which of its meters</param>
    /// <param name="Min">The lowest value that is allowed: the meter has to be at least this. Null for no lower limit</param>
    /// <param name="Max">The highest value that is allowed: the meter has to be at most this. Null for no upper limit</param>
    public sealed record RequireMeterAction<T>(int CombatantUUID, MeterTypes Meter, Rational<long>? Min, Rational<long>? Max) : Action<T>(CombatantUUID) where T : INumber<T>
    {
        /// <summary>
        /// Why this is out of range.
        /// </summary>
        /// <param name="combat"></param>
        /// <param name="combatant"></param>
        /// <returns></returns>
        protected override string? ReasonNotAllowed(AbstractCombat<T> combat, Combatant<T> combatant)
        {
            return CombatMeters.ReasonCannotAfford(combatant, null, [new MeterRange(Meter, Min, Max)]);
        }
        /// <summary>
        /// Does nothing. Only checks
        /// </summary>
        /// <param name="combat"></param>
        /// <param name="combatant"></param>
        protected override void CommitValidatedAction(AbstractCombat<T> combat, Combatant<T> combatant)
        {
        }
    }
}
