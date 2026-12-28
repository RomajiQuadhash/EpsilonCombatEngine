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
    /// One beat of an attack, waiting for its moment. A BeatAction makes it. When it occurs it applies the actions it holds, one after another,
    /// and whatever they put on the timeline joins the attack's bundle.
    /// </summary>
    /// <remarks>
    /// The attacker's state decides what happens to a beat that hasn't come yet:
    /// if the attacker goes down or leaves, the beat is abandoned. It still occurs, at once, and does nothing.
    /// While the attacker is Paused the beat waits, and carries on afterwards with the time it had left, like the attacker's turn.
    /// A Nullified or Unaware attacker's beat happens as usual. What Nullified stops is in the actions themselves.
    /// When several are due at the same moment, the one with the most damage over time goes first, as damage phases do, so that a Guard Break happens whenever it can.
    /// Claude written, Romaji approved
    /// </remarks>
    /// <typeparam name="T">The numeric type used for the timeline</typeparam>
    public class BeatEvent<T> : Card<T, ActionFace>, IOkTiebreaker<T> where T : INumber<T>
    {
        /// <summary>
        /// The combat this is in.
        /// </summary>
        public BaseCombat<T> Combat { get; private set; }
        /// <summary>
        /// The combatant making the attack.
        /// </summary>
        public Combatant<T> Attacker { get; private set; }
        /// <summary>
        /// What to apply when the beat comes, in order. Actions never change, so a clone shares the list.
        /// </summary>
        public IReadOnlyList<Action<T>> Actions { get; }
        /// <summary>
        /// Which of the attack's beats this is, counting from 0.
        /// </summary>
        public int Order { get; }
        /// <summary>
        /// True once the attacker has been seen down or gone before this beat came. An abandoned beat does nothing when it occurs.
        /// </summary>
        public bool IsAbandoned { get; private set; }

        /// <remarks>Like other events, it isn't put on the timeline. BeatAction does that.</remarks>
        /// <param name="combat">The combat this is in</param>
        /// <param name="attacker">The combatant making the attack</param>
        /// <param name="actions">What to apply when the beat comes, in order</param>
        /// <param name="order">Which of the attack's beats this is, counting from 0</param>
        /// <param name="face">The face of the attack's bundle, which is how this finds that bundle later</param>
        /// <param name="timeToEvent">How long from now until the beat</param>
        /// <param name="owningTimeline">The combat's timeline</param>
        public BeatEvent(BaseCombat<T> combat, Combatant<T> attacker, IReadOnlyList<Action<T>> actions, int order, ActionFace face, T timeToEvent, Timeline<T> owningTimeline)
            : base(timeToEvent, owningTimeline, PriorityRank.DamagePhaseStart)
        {
            Combat = combat;
            Attacker = attacker;
            Actions = actions;
            Order = order;
            Face = face;
        }

        #region Waiting and being abandoned
        /// <summary>
        /// If the attacker this is aimed at is missing
        /// </summary>
        private bool AttackerIsGone => Attacker.State != CombatantState.Up || Attacker.HasLeft;
        private bool IsWaitingOutAPause => !IsAbandoned && Attacker.HasStatus(StatusEffects.Paused);
        /// <summary>
        /// Never while the attacker is Paused. Otherwise the time until the beat.
        /// </summary>
        public override TimeOrNever<T> TimeRemaining { get => IsWaitingOutAPause ? new(true) : base.TimeRemaining; set => base.TimeRemaining = value; }
        /// <summary>
        /// Sets time to 0 if abandoned or the attacker has vanished. Does nothing if waiting on a pause
        /// </summary>
        /// <param name="sender">The timeline</param>
        /// <param name="e">How much time has passed</param>
        public override void OnAdvance(object? sender, T e)
        {
            if (!IsAbandoned && AttackerIsGone)
            {
                //Like a damage phase that is ended early: it stays on the timeline with no time left, and occurs the next time the timeline runs, doing nothing
                IsAbandoned = true;
            }
            if (IsAbandoned)
            {
                TimeToEvent = T.Zero;
                return;
            }
            if (IsWaitingOutAPause)
            {
                return;
            }
            base.OnAdvance(sender, e);
        }
        #endregion
        #region Same-moment order
        /// <summary>
        /// All the damage over time this beat would deal to one target on a Normal hit, as it is before Defense, from the attacker's Attack right now.
        /// For a beat aimed at several targets, it is the most any one of them would get.
        /// </summary>
        public Rational<long> DamageOverTimeNow => RationalConversion.LimitDenominator(PowerOverTime(Actions) * RationalConversion.Widen(AttackWorking.AttackOf(Attacker)));
        /// <summary>
        /// Adds up the power of the damage over time in a list of actions. What a hit evaluator would do on a Normal hit counts, the largest of them if there are several.
        /// </summary>
        private static Rational<Int128> PowerOverTime(IEnumerable<Action<T>> actions)
        {
            Rational<Int128> direct = new(0, 1);
            Rational<Int128> largestEvaluated = new(0, 1);
            foreach (Action<T> action in actions)
            {
                switch (action)
                {
                    case DamageOverTimeAction<T> damage:
                        direct += RationalConversion.Widen(damage.Power);
                        break;
                    case BleedAction<T> bleed:
                        direct += RationalConversion.Widen(bleed.Power);
                        break;
                    case ChanceAction<T> chance:
                        direct += PowerOverTime(chance.IfItHappens);
                        break;
                    case HitEvaluatorAction<T> evaluator:
                        Rational<Int128> evaluated = PowerOverTime(evaluator.OnNormal);
                        if (evaluated > largestEvaluated)
                        {
                            largestEvaluated = evaluated;
                        }
                        break;
                }
            }
            return direct + largestEvaluated;
        }
        /// <summary>
        /// Puts beats (and damage phases waiting to start) that are due at the same moment in order of their damage over time, largest first.
        /// The biggest is then the one that Staggers a Guard, so whatever starts with it Breaks the Guard whenever that is possible at all.
        /// Beats with equal damage go by their attackers' slots, lowest first, and then by their place in the attack,
        /// so that the order (and with it the order the dice are rolled in) is the same every time.
        /// </summary>
        /// <param name="other">Another event at the same time and priority</param>
        /// <returns>Negative if this should come before other, 0 if this can't say, positive if it should come after</returns>
        public new int Tiebreaker(Okazo<T> other)
        {
            if (IsAbandoned)
            {
                return 0;
            }
            if (other is BeatEvent<T> otherBeat && !otherBeat.IsAbandoned)
            {
                int byDamage = RationalConversion.Compare(otherBeat.DamageOverTimeNow, DamageOverTimeNow);
                if (byDamage != 0)
                {
                    return byDamage;
                }
                int bySlot = Attacker.UUID.CompareTo(otherBeat.Attacker.UUID);
                return bySlot != 0 ? bySlot : Order.CompareTo(otherBeat.Order);
            }
            if (other is DamagePhaseEvent<T> { LifeCyclePhase: ApplyOrRemove.Apply, HasEndedEarly: false } phase)
            {
                return RationalConversion.Compare(phase.TotalDamage, DamageOverTimeNow);
            }
            return 0;
        }
        #endregion
        #region Occurring
        /// <summary>
        /// The bundle of the attack with this face that a combatant is making, as it is now. Null if there isn't one that is still open.
        /// A pause ends a combatant's bundles and makes new ones with the same face, so a bundle is looked up by its face each time and never held on to.
        /// </summary>
        public static EventBundle<T, ActionFace>? FindBundle(Combatant<T> attacker, ActionFace face)
        {
            foreach (IEventBundle<T> bundle in attacker.Bundles)
            {
                if (bundle is EventBundle<T, ActionFace> ours && ReferenceEquals(ours.Face, face))
                {
                    return ours;
                }
            }
            return null;
        }
        /// <summary>
        /// Applies the beat's actions (unless it was abandoned), with whatever they make joining the attack's bundle, and then tells whoever is listening.
        /// </summary>
        /// <remarks>
        /// BaseCard asks for Trigger not to be overridden, since cards are only meant to tell their listeners. This one has to apply its actions first:
        /// the attack's bundle is one of its listeners, and would end if it heard this beat finish before what the beat made was in it.
        /// </remarks>
        public override void Trigger()
        {
            if (TimeToEvent != T.Zero)
            {
                throw new InvalidOperationException("Events should only occur at time zero.");
            }
            if (!IsAbandoned && AttackerIsGone)
            {
                IsAbandoned = true;
            }
            EventBundle<T, ActionFace>? bundle = FindBundle(Attacker, Face!);
            if (IsAbandoned)
            {
                //An attack that never got as far as its first beat shouldn't show at all. Its bundle is ended before it has started, which ends it without it occurring,
                //and stops listening, since nothing holds an ended bundle and the attack's other beats are still on the timeline until they occur.
                if (bundle is { HasStarted: false })
                {
                    bundle.End();
                    bundle.StopListening();
                }
            }
            else
            {
                Combat.BeginBeat(Face!, bundle);
                try
                {
                    foreach (Action<T> action in Actions)
                    {
                        action.CommitAsPart(Combat);
                    }
                }
                finally
                {
                    Combat.EndBeat();
                }
            }
            base.Trigger();
        }
        #endregion
        #region Cloning
        /// <summary>
        /// Makes the beat event, with some parts needing to be replaced
        /// </summary>
        /// <param name="timeToEvent"></param>
        /// <param name="owningTimeline"></param>
        /// <returns></returns>
        protected override BaseCard<T> CreateEmptyForClone(T timeToEvent, Timeline<T> owningTimeline)
        {
            //There is no clone context here, so this starts with the original's combat and attacker. CopyPropertiesForClone swaps them for the clones.
            return new BeatEvent<T>(Combat, Attacker, Actions, Order, Face!, timeToEvent, owningTimeline);
        }
        /// <summary>
        /// Fix properties that are still the original in the clone
        /// </summary>
        /// <param name="clone"></param>
        /// <param name="context"></param>
        /// <exception cref="UnrecoverableCloneException"></exception>
        protected override void CopyPropertiesForClone(BaseCard<T> clone, CloneContext context)
        {
            base.CopyPropertiesForClone(clone, context);
            if (clone is BeatEvent<T> beatClone)
            {
                beatClone.Combat = Combat.CloneIn(context);
                beatClone.Attacker = (Combatant<T>)context.GetOrClone<AbstractCombatant<T>>(Attacker);
                beatClone.IsAbandoned = IsAbandoned;
                return;
            }
            throw new UnrecoverableCloneException("Somehow, we cloned a BeatEvent and got a different type back. This should never happen.");
        }
        #endregion
        /// <summary>
        /// What this attack is from and what beat it is in the sequence.
        /// </summary>
        /// <returns></returns>
        public override string ToString()
        {
            return $"Beat {Order + 1} of {Face?.Name} by slot {Attacker.UUID}" + (IsAbandoned ? " (abandoned). " : ". ") + base.ToString();
        }
    }
}
