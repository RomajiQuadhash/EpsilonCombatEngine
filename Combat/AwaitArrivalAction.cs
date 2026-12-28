using Combatants;
using Meters;
using Rationalz;
using System.Numerics;
using Timeline;
using Timeline.OkazoOptionalProperties;

namespace Combat
{
    /// <summary>
    /// Uses up the combatant's turn by waiting for one of its own meters to get somewhere: it can set the meter moving, and its next turn comes when the meter
    /// reaches or passes the target in the direction it names, or when the estimated time is used up, whichever is first. The change it set up stops at that moment either way.
    /// Like TakeTimeAction it schedules the combatant's next turn, so an Option has one or the other, never both.
    /// </summary>
    /// <remarks>
    /// It is one action and not a change, a wait and a check put together, since the three only make sense as one thing: what ends the change is the turn coming,
    /// and what brings the turn is the meter the change is moving.
    /// The estimated time is not stretched by speed. Whatever fills in the rate (an Option worked out from stats, say) is what decides how long it should take.
    /// Only a meter that changes smoothly (Vibe) can be set moving, since that is the only kind there is a change over time for. With a rate of 0 this only waits,
    /// which works on any of the meters: for MP to build up to a cost, say.
    /// The direction is given and not worked out from the rate, so that what is refused doesn't depend on which way the meter happens to be moving:
    /// a meter already at or past the target in that direction is refused whatever the rate is. Wanting to get to a certain amount of Rage is refused
    /// for one that is already further into Rage than that, even if it is growing calmer. It also means nothing can take this turn after turn with no time passing.
    /// Claude written, Romaji approved
    /// </remarks>
    /// <typeparam name="T">The numeric type used for the timeline inside</typeparam>
    /// <param name="CombatantUUID">The slot of the combatant whose turn this uses up, and whose meter it is</param>
    /// <param name="Meter">Which of its meters to wait on</param>
    /// <param name="Target">Where the meter has to get to. Reaching it or passing it both count</param>
    /// <param name="Direction">
    /// Which way the meter has to be going to arrive: Up for rising to the target or above it, Down for falling to it or below it.
    /// Both for getting there from whichever side it is on, which is only refused for a meter that is exactly at the target
    /// </param>
    /// <param name="Rate">How much to add to how fast the meter changes while waiting, per unit of time. Negative to make it fall. 0 to leave the meter alone and only wait</param>
    /// <param name="EstimatedTime">The longest the wait can be: the turn comes after this much time if the meter hasn't arrived. 0 or more</param>
    public sealed record AwaitArrivalAction<T>(int CombatantUUID, MeterTypes Meter, Rational<long> Target, ThresholdDirection Direction, Rational<long> Rate, T EstimatedTime) : Action<T>(CombatantUUID) where T : INumber<T>
    {
        ///<inheritdoc/>
        protected override string? ReasonNotAllowed(AbstractCombat<T> combat, Combatant<T> combatant)
        {
            if (combat is not BaseCombat<T>)
            {
                return $"{combat.GetType().Name} isn't a kind of combat this action knows how to schedule a turn in";
            }
            if (T.IsNegative(EstimatedTime))
            {
                return "a length of time can't be negative";
            }
            if (combatant.HasStatus(StatusEffects.Unaware))
            {
                return "it is Unaware, so it can't start anything new";
            }
            if (combatant.TurnCard is not null)
            {
                return "it already has its next turn scheduled";
            }
            if (!combatant.AdditionalMeters.TryGetValue(Meter, out IMeter<T>? meter) || CombatMeters.ValueOf(meter) is not Rational<long> value)
            {
                return $"it has no {Meter}";
            }
            bool moving = Rate.Numerator != 0;
            if (meter is not (LinearContinuousMeter<T, double> or LinearDiscreteMeter<T, int>))
            {
                return $"its {Meter} isn't a kind of meter this knows how to wait on";
            }
            if (moving && meter is not LinearContinuousMeter<T, double>)
            {
                return $"its {Meter} moves in whole steps, and only a meter that changes smoothly can be set moving. With a rate of 0 this can still wait on it";
            }
            int side = RationalConversion.Compare(value, Target);
            //The rate plays no part in this: where the meter is and which way it was asked to arrive are all that count
            if (side == 0 || (side > 0 && Direction == ThresholdDirection.Up) || (side < 0 && Direction == ThresholdDirection.Down))
            {
                return $"its {Meter} is {value}, which is already at or past {Target}";
            }
            return null;
        }
        ///<inheritdoc/>
        protected override void CommitValidatedAction(AbstractCombat<T> combat, Combatant<T> combatant)
        {
            BaseCombat<T> baseCombat = (BaseCombat<T>)combat;
            //The turn for when the time is used up. All of it is time that speed doesn't change.
            TurnCard<T> turn = baseCombat.ScheduleTurn(combatant, T.Zero, EstimatedTime, T.Zero);
            IMeter<T> meter = combatant.AdditionalMeters[Meter];
            if (meter is LinearContinuousMeter<T, double> smooth)
            {
                TempContinuousChange<T, double>? change = null;
                if (Rate.Numerator != 0)
                {
                    change = new TempContinuousChange<T, double>(smooth, RationalConversion.FromRational<double>(Rate), T.Zero, EstimatedTime,
                        PriorityRank.MeterChangePhaseStart, PriorityRank.MeterChangePhaseEnd, baseCombat.Timeline);
                    baseCombat.StartEvent(change);
                }
                baseCombat.StartEvent(new ArrivalEvent<T, double>(smooth, RationalConversion.FromRational<double>(Target), combatant, turn, change, baseCombat.Timeline) { Direction = Direction });
            }
            else if (meter is LinearDiscreteMeter<T, int> stepped)
            {
                baseCombat.StartEvent(new DiscreteArrivalEvent<T, int>(stepped, RationalConversion.FromRational<int>(Target), combatant, turn, baseCombat.Timeline) { Direction = Direction });
            }
        }
    }
}
