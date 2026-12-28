using Combatants;
using System.Numerics;

namespace Combat
{
    /// <summary>
    /// One moment of an attack: after a windup, applies the actions it holds, all at that moment. Nothing they do exists until then.
    /// So whatever those actions read of the user (its Attack, its roll to hit) is read when the attack happens, and not when it was chosen.
    /// This is the one action that makes something happen later. Committing it puts a BeatEvent on the timeline, which does the applying when it occurs,
    /// and puts that event in the attack's bundle, making the bundle if this is the attack's first beat.
    /// </summary>
    /// <remarks>
    /// "Attack" here covers anything done this way, healing and buffs included.
    /// What the user's state does to a beat that hasn't come yet is in BeatEvent.
    /// Claude written, Romaji approved
    /// </remarks>
    /// <typeparam name="T">The numeric type used for the timeline inside</typeparam>
    /// <param name="CombatantUUID">The slot of the combatant making the attack</param>
    /// <param name="Windup">How long before the attack starts, at the highest speed. The combatant's speed stretches it. 0 or more</param>
    /// <param name="Offset">How long after the attack starts this beat comes, which speed doesn't change. 0 for the start</param>
    /// <param name="Order">Which of the attack's beats this is, counting from 0. It only matters for beats that come at the same moment</param>
    /// <param name="Face">What the attack's bundle carries: the attack's name, and who it is by and at. Every beat of one attack has the same one, which is how they share a bundle</param>
    /// <param name="IsAnim">True if the attack's bundle stands for an animation, which is the usual case</param>
    /// <param name="Actions">What to apply when the beat comes, in order. Usually a HitEvaluatorAction for each target, or effects that can't miss</param>
    public sealed record BeatAction<T>(int CombatantUUID, T Windup, T Offset, int Order, ActionFace Face, bool IsAnim, IReadOnlyList<Action<T>> Actions)
        : Action<T>(CombatantUUID) where T : INumber<T>
    {
        ///<inheritdoc/>
        protected override string? ReasonNotAllowed(AbstractCombat<T> combat, Combatant<T> combatant)
        {
            if (combat is not BaseCombat<T>)
            {
                return $"{combat.GetType().Name} isn't a kind of combat this action knows how to put events in";
            }
            if (T.IsNegative(Windup) || T.IsNegative(Offset))
            {
                return "a length of time can't be negative";
            }
            return null;
        }
        ///<inheritdoc/>
        protected override void CommitValidatedAction(AbstractCombat<T> combat, Combatant<T> combatant)
        {
            BaseCombat<T> baseCombat = (BaseCombat<T>)combat;
            //The same call CreateTurn makes for the windup, at the same moment, so each beat stays lined up with the end of the attack
            T time = combatant.SpeedAdjusted(Windup) + Offset;
            BeatEvent<T> beat = new(baseCombat, combatant, Actions, Order, Face, time, baseCombat.Timeline);
            EventBundle<T, ActionFace>? bundle = BeatEvent<T>.FindBundle(combatant, Face);
            if (bundle is null)
            {
                bundle = combatant.CreateBundle(Face, IsAnim, beat);
                baseCombat.AddToTimeline(bundle);
            }
            else
            {
                bundle.Add(beat);
            }
            baseCombat.AddToTimeline(beat);
        }
    }
}
