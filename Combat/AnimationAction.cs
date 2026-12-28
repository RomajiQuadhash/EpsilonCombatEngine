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
    /// Changes nothing in the fight. It puts two cards on the timeline, one now with the AnimPhaseStart priority and one after a length of time with AnimPhaseEnd,
    /// for whatever shows the fight to play something between them. A swing that misses is the usual case: there is nothing else on the timeline to show for it.
    /// Each card's face says what to play and for whom. It is all or nothing.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    /// <typeparam name="T">The numeric type used for the timeline inside</typeparam>
    /// <param name="CombatantUUID">The slot of the combatant the animation is of</param>
    /// <param name="TargetSlot">The slot of whoever it is aimed at</param>
    /// <param name="Name">What to play, as the name whatever shows the fight knows it by</param>
    /// <param name="Duration">How long it takes. 0 or more</param>
    public sealed record AnimationAction<T>(int CombatantUUID, int TargetSlot, string Name, T Duration) : EffectAction<T>(CombatantUUID, TargetSlot) where T : INumber<T>
    {
        ///<inheritdoc/>
        protected override string? ReasonNotAllowed(AbstractCombat<T> combat, Combatant<T> combatant)
        {
            return T.IsNegative(Duration) ? "a length of time can't be negative" : base.ReasonNotAllowed(combat, combatant);
        }
        /// <inheritdoc/>
        protected override void Apply(BaseCombat<T> combat, Combatant<T> user, Combatant<T> target)
        {
            combat.StartEvent(new Card<T, AnimationCue>(T.Zero, combat.Timeline, PriorityRank.AnimPhaseStart) { Face = new AnimationCue(Name, user.UUID, target.UUID, false) });
            combat.StartEvent(new Card<T, AnimationCue>(Duration, combat.Timeline, PriorityRank.AnimPhaseEnd) { Face = new AnimationCue(Name, user.UUID, target.UUID, true) });
        }
    }
    /// <summary>
    /// The face of the two cards an AnimationAction makes.
    /// </summary>
    /// <param name="Name">What to play</param>
    /// <param name="UserSlot">The slot of the combatant it is of</param>
    /// <param name="TargetSlot">The slot of whoever it is aimed at</param>
    /// <param name="IsEnd">False on the card it starts at, true on the card it ends at</param>
    public sealed record AnimationCue(string Name, int UserSlot, int TargetSlot, bool IsEnd);
}
