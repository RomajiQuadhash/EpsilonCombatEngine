using Combatants;
using CoreMetrics;
using Meters;
using Rationalz;
using System.Numerics;

namespace Combat
{
    /// <summary>
    /// An option a combatant can pick on its turn. A Choice is set by configuration and fixed: whoever picks it decides who it is aimed at and nothing else,
    /// so nobody can decide how much power or accuracy their own attack has. An Action is the generic thing with parameters. A Choice is what makes Actions with the right ones.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    /// <param name="Name">What it is called, for showing</param>
    /// <param name="Kind">What sort of thing picking it does</param>
    /// <param name="Targets">Who it can be aimed at</param>
    /// <param name="Parameters">
    /// Everything about what it does. An Attack uses all of it. A Wait only uses DelayAfter. An Escape uses Windup and DelayAfter.
    /// </param>
    /// <param name="TargetState">Which state a combatant has to be in to be aimed at. Up unless given, and a revive wants KnockedOut</param>
    /// <param name="Bias">
    /// For an AI choosing: how much more this should count for than what it literally does, in percent of maximum health.
    /// For effects whose worth isn't obvious from damage. Negative makes it less likely to be picked. 0 unless given
    /// </param>
    public sealed record Choice(string Name, ChoiceKind Kind, TargetKind Targets, AttackParameters Parameters, TargetState TargetState = TargetState.Up, Rational<long> Bias = default)
    {
        /// <summary>
        /// The Bias as a plain number. A Choice made without a Bias holds an empty fraction (nothing over nothing), which this reads as 0.
        /// </summary>
        public double BiasAsNumber => Bias.Denominator == 0 ? 0 : RationalConversion.FromRational<double>(Bias);
        /// <summary>
        /// Makes the actions that picking this is, for a user and the slots it is aimed at. An Option is several actions, in this order:
        /// one for each range a meter has to be in, one for each cost, the escape if it is one, one for each beat, and last the one that uses up the turn.
        /// They are meant to be taken together, all or nothing.
        /// </summary>
        /// <remarks>
        /// A beat that rolls to hit holds one hit evaluator for each target, with what to do on a miss, a Barely, a Normal and a Direct Hit worked out here:
        /// a miss plays the miss animation if there is one, a Barely is every effect with its damage at BattleTuning.BarelyMultiplier,
        /// and a Direct Hit is every effect and then instant damage of the Direct bonus × the power of all the beat's damage, varied by BattleTuning.DirectBonusVariance.
        /// An effect with a chance of its own is wrapped in a ChanceAction.
        /// </remarks>
        /// <typeparam name="T">The numeric type used for the combat's timeline</typeparam>
        /// <param name="combat">The combat (or a clone of it) the user is in, for which side each target is on</param>
        /// <param name="user">The combatant picking this</param>
        /// <param name="targetSlots">The slots it is aimed at. One of the lists TargetOptions gives</param>
        public IReadOnlyList<Action<T>> CreateActions<T>(BaseCombat<T> combat, Combatant<T> user, IReadOnlyList<int> targetSlots) where T : INumber<T>
        {
            int slot = user.UUID;
            T windup = AttackWorking.ToTime<T>(Parameters.Windup);
            T delayAfter = AttackWorking.ToTime<T>(Parameters.DelayAfter);
            List<Action<T>> actions = [];
            foreach (MeterRange range in Parameters.Requirements ?? [])
            {
                actions.Add(new RequireMeterAction<T>(slot, range.Meter, range.Min, range.Max));
            }
            foreach (MeterCost cost in Parameters.Costs ?? [])
            {
                actions.Add(new SpendMeterAction<T>(slot, cost.Meter, cost.Amount));
            }
            switch (Kind)
            {
                case ChoiceKind.Wait:
                    actions.Add(new TakeTimeAction<T>(slot, T.Zero, T.Zero, delayAfter));
                    break;
                case ChoiceKind.Escape:
                    actions.Add(new EscapeAction<T>(slot, windup));
                    actions.Add(new TakeTimeAction<T>(slot, windup, T.Zero, delayAfter));
                    break;
                default:
                    AddBeats(actions, combat, user, targetSlots, windup);
                    actions.Add(new TakeTimeAction<T>(slot, windup, AttackWorking.ToTime<T>(Parameters.OwnTime), delayAfter));
                    break;
            }
            return actions;
        }
        private void AddBeats<T>(List<Action<T>> actions, BaseCombat<T> combat, Combatant<T> user, IReadOnlyList<int> targetSlots, T windup) where T : INumber<T>
        {
            int slot = user.UUID;
            ActionFace face = new(Name, slot, targetSlots);
            bool severalRolls = Parameters.Beats.Count(beat => beat.RollsToHit && !beat.OnUser) > 1;
            //Aimed at one slot, an attack finds someone else if that slot is empty. Aimed at several, it carries on without that one.
            EmptySlotRule ifEmpty = targetSlots.Count == 1 ? EmptySlotRule.PickAnother : EmptySlotRule.Skip;
            for (int order = 0; order < Parameters.Beats.Count; order++)
            {
                Beat beat = Parameters.Beats[order];
                List<Action<T>> held = [];
                if (beat.OnUser)
                {
                    //Assumes self-target is good. TODO: make this able to handle when that isn't true
                    held.AddRange(EffectActions<T>(beat, slot, slot, true, Rational<long>.One, false));
                }
                else
                {
                    foreach (int targetSlot in targetSlots)
                    {
                        bool targetIsPlayer = combat.ConvertToCombatant.TryGetValue(targetSlot, out Combatant<T>? target) && target.IsPlayerControlled;
                        //Assumes self-target is good. TODO: make this able to handle when that's not true
                        bool sameSide = targetIsPlayer == user.IsPlayerControlled;
                        if (!beat.RollsToHit)
                        {
                            held.AddRange(EffectActions<T>(beat, slot, targetSlot, sameSide, Rational<long>.One, false));
                            continue;
                        }
                        IReadOnlyList<Action<T>> onMiss = Parameters.MissAnimation is null ? []
                            : [new AnimationAction<T>(slot, targetSlot, Parameters.MissAnimation, AttackWorking.ToTime<T>(Parameters.MissAnimationTime ?? Rational<long>.Zero))];
                        held.Add(new HitEvaluatorAction<T>(slot, targetSlot, targetIsPlayer, ifEmpty, Parameters.Accuracy, severalRolls, onMiss,
                            EffectActions<T>(beat, slot, targetSlot, sameSide, BattleTuning.BarelyMultiplier, false),
                            EffectActions<T>(beat, slot, targetSlot, sameSide, Rational<long>.One, false),
                            EffectActions<T>(beat, slot, targetSlot, sameSide, Rational<long>.One, true)));
                    }
                }
                actions.Add(new BeatAction<T>(slot, windup, AttackWorking.ToTime<T>(beat.Offset), order, face, Parameters.IsAnim, held));
            }
        }
        /// <summary>
        /// The actions for one beat's effects against one target.
        /// </summary>
        /// <param name="positiveEffect">True if this should be considered a positive effect. Usually should be true if the target is an ally</param>
        /// <param name="powerMultiplier">What to multiply the power of any damage by</param>
        /// <param name="withDirectBonus">True to add the instant damage a Direct Hit gets, if the beat has any damage in it</param>
        /// <param name="beat">The beat to extract actions from</param>
        /// <param name="targetSlot">The slot of the target</param>
        /// <param name="userSlot">The slot of the user</param>
        private List<Action<T>> EffectActions<T>(Beat beat, int userSlot, int targetSlot, bool positiveEffect, Rational<long> powerMultiplier, bool withDirectBonus) where T : INumber<T>
        {
            List<Action<T>> made = [];
            Rational<long> damagePower = Rational<long>.Zero;
            foreach (Effect effect in beat.Effects)
            {
                damagePower += effect.DamagePower;
                EffectAction<T> action = effect.CreateAction<T>(userSlot, targetSlot, powerMultiplier);
                if (effect.ChanceToHappen is Rational<long> chance)
                {
                    made.Add(new ChanceAction<T>(userSlot, chance, positiveEffect ? ReasonForRNG.AdditionalPositiveEffect : ReasonForRNG.AdditionalNegativeEffect, [action]));
                }
                else
                {
                    made.Add(action);
                }
            }
            if (withDirectBonus && damagePower.Numerator > 0)
            {
                made.Add(new InstantDamageAction<T>(userSlot, targetSlot, damagePower * (Parameters.DirectBonus ?? BattleTuning.DirectBonus), BattleTuning.DirectBonusVariance));
            }
            return made;
        }
        /// <summary>
        /// Every set of slots this could be aimed at right now by a user: one list per single target for a Choice that takes one, one list of all of them for one that takes many.
        /// Empty if there is nobody it could be aimed at.
        /// </summary>
        /// <typeparam name="T">The numeric type used for the combat's timeline</typeparam>
        /// <param name="combat">The combat (or a clone of it) the user is in</param>
        /// <param name="user">The combatant picking</param>
        public IReadOnlyList<IReadOnlyList<int>> TargetOptions<T>(BaseCombat<T> combat, Combatant<T> user) where T : INumber<T>
        {
            if (Kind != ChoiceKind.Attack || Targets == TargetKind.Self)
            {
                return [[user.UUID]];
            }
            List<int> fitting = [];
            foreach (Combatant<T> other in combat.Combatants)
            {
                bool sameSide = other.IsPlayerControlled == user.IsPlayerControlled;
                bool rightSide = Targets switch
                {
                    TargetKind.OneOpponent or TargetKind.AllOpponents => !sameSide,
                    TargetKind.OneAlly or TargetKind.AllAllies => sameSide,
                    TargetKind.Anyone or TargetKind.Everyone => true,
                    _ => true,
                };
                bool rightState = TargetState switch
                {
                    TargetState.Up => other.State == CombatantState.Up,
                    TargetState.KnockedOut => other.State == CombatantState.KnockedOut,
                    _ => other.State != CombatantState.Dead,
                };
                if (rightSide && rightState && !other.HasLeft)
                {
                    fitting.Add(other.UUID);
                }
            }
            if (fitting.Count == 0)
            {
                return [];
            }
            if (Targets is TargetKind.OneOpponent or TargetKind.OneAlly or TargetKind.Anyone)
            {
                return fitting.Select(slot => (IReadOnlyList<int>)[slot]).ToList();
            }
            return [fitting];
        }
    }
    /// <summary>
    /// What sort of thing picking a Choice does.
    /// </summary>
    public enum ChoiceKind
    {
        /// <summary>Anything made of beats and effects: an attack, a heal, a buff</summary>
        Attack,
        /// <summary>Does nothing and takes the next turn after a delay</summary>
        Wait,
        /// <summary>Tries to leave the fight</summary>
        Escape
    }
    /// <summary>
    /// Who a Choice can be aimed at. An ally is anyone on the user's side, the user included.
    /// </summary>
    public enum TargetKind
    {
        /// <summary>
        /// If it can be only done to oneself
        /// </summary>
        Self,
        /// <summary>
        /// If it's against one opponent (like a normal attack)
        /// </summary>
        OneOpponent,
        /// <summary>
        /// For any one ally
        /// </summary>
        OneAlly,
        /// <summary>
        /// Targets any combatant. 
        /// </summary>
        Anyone,
        /// <summary>
        /// If it hits all the opponents
        /// </summary>
        AllOpponents,
        /// <summary>
        /// If it applies to all allies
        /// </summary>
        AllAllies,
        /// <summary>
        /// Impacts everyone
        /// </summary>
        Everyone
    }
    /// <summary>
    /// Which state a combatant has to be in to be aimed at.
    /// </summary>
    public enum TargetState
    {
        /// <summary>Up</summary>
        Up,
        /// <summary>Knocked out, for something that revives</summary>
        KnockedOut,
        /// <summary>Up or knocked out</summary>
        NotDead
    }
}
