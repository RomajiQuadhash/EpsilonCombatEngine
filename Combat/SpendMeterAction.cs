using Combatants;
using System.Numerics;

namespace Combat
{
    /// <summary>
    /// Takes an amount from one of the combatant's own meters (MP or Charge, say) all at once. Not allowed if it doesn't have that much.
    /// Silence means no MP can be used, so a Silenced combatant can't spend MP at all.
    /// Checking there is enough and taking it are one action on purpose, though a requirement and a change could be mixed to do the same:
    /// it makes no sense to do one without the other, and an Option would be harder to write if its cost had to be said twice and kept in step.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    /// <typeparam name="T">The numeric type used for the timeline inside</typeparam>
    /// <param name="CombatantUUID">The slot of the combatant paying</param>
    /// <param name="Meter">Which of its meters</param>
    /// <param name="Amount">How much. More than 0</param>
    public sealed record SpendMeterAction<T>(int CombatantUUID, MeterTypes Meter, int Amount) : Action<T>(CombatantUUID) where T : INumber<T>
    {
        /// <summary>
        /// Why the meter can't be spent
        /// </summary>
        /// <param name="combat"></param>
        /// <param name="combatant"></param>
        /// <returns></returns>
        protected override string? ReasonNotAllowed(AbstractCombat<T> combat, Combatant<T> combatant)
        {
            return CombatMeters.ReasonCannotAfford(combatant, [new MeterCost(Meter, Amount)], null);
        }
        /// <summary>
        /// Spends the meter
        /// </summary>
        /// <param name="combat"></param>
        /// <param name="combatant"></param>
        protected override void CommitValidatedAction(AbstractCombat<T> combat, Combatant<T> combatant)
        {
            CombatMeters.Pay(combatant, [new MeterCost(Meter, Amount)]);
        }
    }
}
