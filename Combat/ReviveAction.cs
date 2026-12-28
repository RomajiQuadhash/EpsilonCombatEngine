using Combatants;
using CoreMetrics;
using Meters;
using Rationalz;
using System.Numerics;
using Timeline;
using Timeline.OkazoOptionalProperties;

namespace Combat
{
    /// <summary>
    /// Brings a knocked out target back now. It does nothing to one that isn't knocked out. It is all or nothing.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    /// <typeparam name="T">The numeric type used for the timeline inside</typeparam>
    /// <param name="CombatantUUID">The slot of the combatant reviving</param>
    /// <param name="TargetSlot">The slot of whoever is revived</param>
    /// <param name="Health">The health to come back at. More than 0. Anything above the target's maximum counts as its maximum</param>
    public sealed record ReviveAction<T>(int CombatantUUID, int TargetSlot, int Health) : EffectAction<T>(CombatantUUID, TargetSlot) where T : INumber<T>
    {
        /// <inheritdoc/>
        protected override void Apply(BaseCombat<T> combat, Combatant<T> user, Combatant<T> target)
        {
            if (target.IsKOd)
            {
                combat.StartEvent(target.CreateReviveCard(T.Zero, int.Clamp(Health, 1, target.HealthMeter.MaxValue)));
            }
        }
    }
}
