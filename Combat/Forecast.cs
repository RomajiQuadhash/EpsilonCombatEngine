using Combatants;
using System.Numerics;
using Timeline;

namespace Combat
{
    /// <summary>
    /// A prediction of what some actions would lead to, next to what doing nothing would lead to. What an action does is the difference between the two.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    /// <param name="WithActions">What the actions lead to</param>
    /// <param name="IfNothing">What doing nothing leads to</param>
    public sealed record Forecast<T>(Outcome<T> WithActions, Outcome<T> IfNothing) where T : INumber<T>
    {
        /// <summary>
        /// How much more health a combatant ends with because of the actions. Negative for damage dealt to it, positive for healing.
        /// </summary>
        /// <param name="slot">The combatant's slot</param>
        public int HealthChange(int slot)
        {
            return WithActions.Combatants[slot].Health - IfNothing.Combatants[slot].Health;
        }
    }
    /// <summary>
    /// How serious a combatant's bleeding is.
    /// </summary>
    public enum BleedOutlook
    {
        /// <summary>It isn't bleeding</summary>
        NotBleeding,
        /// <summary>It is bleeding, and isn't expected to die of it</summary>
        Bleeding,
        /// <summary>It is bleeding, and will die if nothing is done</summary>
        Fatal
    }
}
