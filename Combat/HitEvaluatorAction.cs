using Combatants;
using Rationalz;
using System.Numerics;

namespace Combat
{
    /// <summary>
    /// Rolls whether the user hits one target, and how well, and then applies the actions it holds for that outcome: one list each for a Miss, a Barely, a Normal and a Direct Hit.
    /// So everything an attack does on one roll is whatever was put in the list, and no action has to know about hitting.
    /// An attack on several targets has one of these for each.
    /// The roll happens when this is committed, which is normally when a BeatAction applies it at the moment the attack happens, so the user's Precision and the target's Evasion are read then.
    /// </summary>
    /// <remarks>
    /// The hit rate is the accuracy × a bonus from the user's Precision over the target's Evasion, kept between 1% and 200% (see AttackWorking.HitRate).
    /// It is rolled once to hit at all, and then GetHitQuality says Barely, Normal or Direct.
    /// If nobody is in the target slot, IfSlotEmpty decides: skip it, or pick someone else on the same side, in which case the held actions are aimed at them.
    /// In a simulation, a roll that doesn't count as a hit can still count for a share (one hit of an attack that rolls several times):
    /// the Normal list is then applied with each effect cut down to that share, leaving out anything that is all or nothing.
    /// Claude written, Romaji approved.
    /// </remarks>
    /// <typeparam name="T">The numeric type used for the timeline inside</typeparam>
    /// <param name="CombatantUUID">The slot of the combatant attacking</param>
    /// <param name="TargetSlot">The slot of whoever it is aimed at</param>
    /// <param name="TargetIsPlayer">Which side the combatant in that slot was on when the attack was chosen, for finding someone else if the slot is empty</param>
    /// <param name="IfSlotEmpty">What to do if nobody is in the slot when the roll comes</param>
    /// <param name="Accuracy">The base hit rate, before Precision and Evasion are counted. 1 is 100%</param>
    /// <param name="OneOfSeveral">True if this is one of several rolls to hit in the same attack, which a simulation doesn't simply assume to land</param>
    /// <param name="OnMiss">What to apply on a miss. Usually nothing but an animation of the attack missing</param>
    /// <param name="OnBarely">What to apply on a Barely hit</param>
    /// <param name="OnNormal">What to apply on a Normal hit</param>
    /// <param name="OnDirect">What to apply on a Direct Hit</param>
    public sealed record HitEvaluatorAction<T>(int CombatantUUID, int TargetSlot, bool TargetIsPlayer, EmptySlotRule IfSlotEmpty, Rational<long> Accuracy, bool OneOfSeveral,
        IReadOnlyList<Action<T>> OnMiss, IReadOnlyList<Action<T>> OnBarely, IReadOnlyList<Action<T>> OnNormal, IReadOnlyList<Action<T>> OnDirect)
        : Action<T>(CombatantUUID) where T : INumber<T>
    {
        /// <summary>
        /// Returns an error if this isn't in a BaseCombat subclass
        /// </summary>
        /// <param name="combat"></param>
        /// <param name="combatant"></param>
        /// <returns></returns>
        protected override string? ReasonNotAllowed(AbstractCombat<T> combat, Combatant<T> combatant)
        {
            return combat is BaseCombat<T> ? null : $"{combat.GetType().Name} isn't a kind of combat this action knows how to find a target in";
        }
        /// <inheritdoc/>
        protected override void CommitValidatedAction(AbstractCombat<T> combat, Combatant<T> combatant)
        {
            BaseCombat<T> baseCombat = (BaseCombat<T>)combat;
            bool aimedElsewhere = false;
            if (!combat.ConvertToCombatant.TryGetValue(TargetSlot, out Combatant<T>? target) || target.HasLeft)
            {
                target = IfSlotEmpty == EmptySlotRule.PickAnother ? baseCombat.PickReplacementTarget(TargetSlot, TargetIsPlayer) : null;
                if (target is null)
                {
                    return;
                }
                aimedElsewhere = true;
            }
            double hitRate = AttackWorking.HitRate(combatant, target, Accuracy);
            ReasonForRNG reason = OneOfSeveral ? ReasonForRNG.HitRollOfMultihit : ReasonForRNG.HitRoll;
            IReadOnlyList<Action<T>> outcome;
            HitQuality quality = HitQuality.Normal;
            Rational<long> share = Rational<long>.One;
            bool hit = true;
            if (combat.SharedRng.Roll(hitRate, reason))
            {
                quality = combat.SharedRng.GetHitQuality(hitRate);
                outcome = quality switch { HitQuality.Barely => OnBarely, HitQuality.Direct => OnDirect, _ => OnNormal };
            }
            else
            {
                share = combat.SharedRng.FuzzyOutcome(hitRate, reason);
                if (share.Numerator > 0)
                {
                    //Counted in part: what a Normal hit does, cut down to the share
                    outcome = OnNormal.Select(action => (action as EffectAction<T>)?.ScaledBy(share)).OfType<Action<T>>().ToList();
                }
                else
                {
                    hit = false;
                    share = Rational<long>.Zero;
                    outcome = OnMiss;
                }
            }
            foreach (Action<T> action in outcome)
            {
                (aimedElsewhere ? AimedAt(action, target.UUID) : action).CommitAsPart(combat);
            }
            baseCombat.NoteAttackResolved(new AttackResolution<T>(combatant, target, baseCombat.BeatBeingApplied, hit, quality, hitRate, share));
        }
        /// <summary>
        /// An action held by this evaluator, aimed at another slot than the one it was made for. Anything that isn't aimed at a slot comes back as it is.
        /// </summary>
        private static Action<T> AimedAt(Action<T> action, int slot)
        {
            return action switch
            {
                EffectAction<T> effect => effect with { TargetSlot = slot },
                ChanceAction<T> chance => chance with { IfItHappens = chance.IfItHappens.Select(held => AimedAt(held, slot)).ToList() },
                _ => action,
            };
        }
    }
    /// <summary>
    /// What an attack does about a target slot that has nobody in it when the attack arrives.
    /// </summary>
    public enum EmptySlotRule
    {
        /// <summary>Nothing happens for that slot. For an attack aimed at several</summary>
        Skip,
        /// <summary>The combat picks someone else on the same side, if there is anyone. For an attack aimed at one</summary>
        PickAnother
    }
}
