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
    /// Rolls a chance now, and if it comes up, applies the actions it holds. This is for something an attack only does some of the time, on top of hitting.
    /// In a simulation a chance below what counts as sure doesn't come up, but the effects that can be cut down are applied at the chance as their share.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    /// <typeparam name="T">The numeric type used for the timeline inside</typeparam>
    /// <param name="CombatantUUID">The slot of the combatant whose actions these are</param>
    /// <param name="Chance">The chance, where 1 is always</param>
    /// <param name="Reason">Why it is being rolled: an additional good effect or an additional bad one, usually</param>
    /// <param name="IfItHappens">The actions to apply, in order, if the chance comes up</param>
    public sealed record ChanceAction<T>(int CombatantUUID, Rational<long> Chance, ReasonForRNG Reason, IReadOnlyList<Action<T>> IfItHappens) : Action<T>(CombatantUUID) where T : INumber<T>
    {
        /// <summary>
        /// Rolls the chance and adds the events if they happen
        /// </summary>
        /// <param name="combat">The combat to roll from</param>
        /// <param name="combatant">Ignored, required</param>
        protected override void CommitValidatedAction(AbstractCombat<T> combat, Combatant<T> combatant)
        {
            double chance = RationalConversion.FromRational<double>(Chance);
            if (combat.SharedRng.Roll(chance, Reason))
            {
                foreach (Action<T> action in IfItHappens)
                {
                    action.CommitAsPart(combat);
                }
                return;
            }
            Rational<long> share = combat.SharedRng.FuzzyOutcome(chance, Reason);
            if (share.Numerator <= 0)
            {
                return;
            }
            foreach (Action<T> action in IfItHappens)
            {
                (action as EffectAction<T>)?.ScaledBy(share)?.CommitAsPart(combat);
            }
        }
    }
}
