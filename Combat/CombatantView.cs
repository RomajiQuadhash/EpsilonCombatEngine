using Combatants;
using CoreMetrics;
using Meters;
using Rationalz;
using System.Numerics;
using Timeline;

namespace Combat
{
    /// <summary>
    /// Where a combatant stands at one moment, as plain data for showing.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    /// <param name="Slot">Its slot</param>
    /// <param name="Name">The name it was given</param>
    /// <param name="IsPlayerControlled">Which side it is on</param>
    /// <param name="Health">The health it counts as having: 0 while it isn't up</param>
    /// <param name="MaxHealth">The most health it can have</param>
    /// <param name="State">Up, knocked out or dead</param>
    /// <param name="IsActive">True if it is able to act</param>
    /// <param name="IsBleeding">True if it is bleeding. Whether the bleed will kill it is a prediction: see Combat.BleedOutlookFor</param>
    /// <param name="Guard">The state of its Guard. Null if it has none</param>
    /// <param name="Statuses">Each status effect on it, with the slot of whoever owns it (null for nobody)</param>
    /// <param name="StatMultipliers">Each stat it has, with what its buffs and debuffs multiply it by. 1 is unchanged</param>
    /// <param name="Meters">Its other meters and what each holds. The Guard is left out</param>
    /// <param name="HasTurnComing">True if its next turn is on the timeline and counting down</param>
    /// <param name="TimeToTurn">How long until that turn, as it is estimated now. Means nothing unless HasTurnComing</param>
    public sealed record CombatantView<T>(int Slot, string Name, bool IsPlayerControlled, int Health, int MaxHealth, CombatantState State, bool IsActive, bool IsBleeding, GuardState? Guard,
        IReadOnlyDictionary<StatusEffects, int?> Statuses, IReadOnlyDictionary<CombatStats, Rational<long>> StatMultipliers, IReadOnlyDictionary<MeterTypes, Rational<long>> Meters,
        bool HasTurnComing, T TimeToTurn) where T : INumber<T>;
}
