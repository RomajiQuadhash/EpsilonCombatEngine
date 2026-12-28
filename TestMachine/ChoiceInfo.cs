using Combat;
using Combatants;
using CoreMetrics;
using Rationalz;
using System.Numerics;

namespace TestMachine
{
    /// <summary>
    /// Says in words what a Choice does, for a player who asks with ?N: how its time is spent, what it costs and needs, how it rolls to hit,
    /// and each of its effects, worked out for the combatant who would use it (its Attack and its speed).
    /// </summary>
    /// <remarks>Claude written, Romaji approved after a wording tweak</remarks>
    internal static class ChoiceInfo
    {
        /// <summary>
        /// What each status does, in a line. The engine's own rules are in Combatants/Combatants.md.
        /// </summary>
        private static readonly Dictionary<StatusEffects, string> StatusMeanings = new()
        {
            [StatusEffects.Silence] = "can't choose anything that costs MP",
            [StatusEffects.Unaware] = "its turn passes if it comes, and it gets one the moment this ends",
            [StatusEffects.Intangible] = "damage can't reach its health",
            [StatusEffects.Cursed] = "healing can't reach its health",
            [StatusEffects.Nullified] = "its attacks keep running but deal nothing",
            [StatusEffects.Paused] = "everything it is doing waits, its turn too, and carries on afterwards",
            [StatusEffects.Sleep] = "can't act",
        };
        /// <summary>
        /// The lines that describe a Choice for a combatant.
        /// </summary>
        /// <typeparam name="T">The numeric type used for the combat's timeline</typeparam>
        /// <param name="choice">The Choice</param>
        /// <param name="user">The combatant who would use it, for its Attack and speed</param>
        public static IReadOnlyList<string> Describe<T>(Choice choice, Combatant<T> user) where T : INumber<T>
        {
            AttackParameters parameters = choice.Parameters;
            List<string> lines = [$"{choice.Name}: {Targets(choice)}"];
            T windup = user.SpeedAdjusted(AttackWorking.ToTime<T>(parameters.Windup));
            T delay = user.SpeedAdjusted(AttackWorking.ToTime<T>(parameters.DelayAfter));
            lines.Add($"  Takes {FightLog<T>.Show(windup)} to land, runs {Number(TimeDisplay.Of(parameters.OwnTime))} of its own time, then {FightLog<T>.Show(delay)} until your next turn"
                + " (the first and last are stretched by speed).");
            if (parameters.Costs is not null)
            {
                lines.Add($"  Costs {string.Join(", ", parameters.Costs.Select(cost => $"{cost.Amount} {cost.Meter}"))}, paid when chosen whatever happens after."
                    + (parameters.Costs.Any(cost => cost.Meter == MeterTypes.MP) ? " Silence stops it." : ""));
            }
            foreach (MeterRange range in parameters.Requirements ?? [])
            {
                string limits = range.Min is Rational<long> min && range.Max is Rational<long> max ? $"from {Number(min)} to {Number(max)}"
                    : range.Min is Rational<long> least ? $"at least {Number(least)}" : $"at most {Number(range.Max!.Value)}";
                lines.Add($"  Needs {range.Meter} {limits}.");
            }
            if (choice.Kind == ChoiceKind.Escape)
            {
                lines.Add("  Ends the fight as an escape when it lands, if you are still able to act.");
            }
            if (parameters.Beats.Any(beat => beat.RollsToHit && !beat.OnUser))
            {
                //From the ruleset in use, and the choice's own Direct bonus if it has one, since either can differ from the initial numbers
                Rational<long> directBonus = parameters.DirectBonus ?? BattleTuning.DirectBonus;
                lines.Add($"  Accuracy {Percent(parameters.Accuracy)}, before Precision and Evasion. Each hit's quality is rolled from half the hit rate, twice:"
                    + $" both fail is Barely ({Number(BattleTuning.BarelyMultiplier)} the damage), both succeed is Direct (instant damage of {Number(directBonus)} the power on top).");
            }
            Rational<long> attack = AttackWorking.AttackOf(user);
            foreach (Beat beat in parameters.Beats)
            {
                string when = parameters.Beats.Count == 1 && beat.Offset == Rational<long>.Zero ? "When it lands" : $"At {Number(TimeDisplay.Of(beat.Offset))} after it lands";
                string on = beat.OnUser ? "on you" : beat.RollsToHit ? "on each target it hits" : "on each target, guaranteed";
                lines.Add($"  {when}, {on}:");
                foreach (Effect effect in beat.Effects)
                {
                    lines.Add($"    - {Describe(effect, attack)}");
                }
            }
            if (parameters.Beats.Count == 0 && choice.Kind == ChoiceKind.Wait)
            {
                lines.Add("  Does nothing but let time pass.");
            }
            return lines;
        }
        private static string Targets(Choice choice)
        {
            string who = choice.Targets switch
            {
                TargetKind.Self => "on yourself",
                TargetKind.OneOpponent => "at one enemy",
                TargetKind.OneAlly => "at one ally (you included)",
                TargetKind.Anyone => "at anyone",
                TargetKind.AllOpponents => "at every enemy",
                TargetKind.AllAllies => "at your whole side",
                _ => choice.Targets.ToString(),
            };
            return choice.TargetState == TargetState.KnockedOut ? $"{who}, who has to be knocked out" : who;
        }
        /// <summary>
        /// One effect in words. Damage is given as its power and, for this user's Attack, the health it takes from a target whose Defense is 10 with no Guard,
        /// and damage over time as how much it chips off a Guard at full strength, which is what decides whether it Staggers one.
        /// Anything a ruleset sets (the Guard's chip scale, the revive delay) is read from the ruleset in use.
        /// </summary>
        private static string Describe(Effect effect, Rational<long> attack)
        {
            //A chip is the damage's rate times the ruleset's Guard scale. It isn't a time, so the time scale shown doesn't change it: baked in, a scale changes the Guard scale to match
            string chip(Rational<long> power, Rational<long> duration) => Number(power * attack / duration * BattleTuning.GuardScale);
            string chance(Rational<long>? chance) => chance is Rational<long> some ? $" ({Percent(some)} chance)" : "";
            string untilDown(bool ends) => ends ? ", ending early if you go down" : "";
            return effect switch
            {
                Bleed bleed => $"Bleed, power {Number(bleed.Power)} over {Number(TimeDisplay.Of(bleed.Duration))}: like damage over time, and health can go below 0 while it runs (only one that can die can bleed)."
                    + $" Chips a Guard by {chip(bleed.Power, bleed.Duration)} as it starts.",
                DamageOverTime dot => $"Damage over time, power {Number(dot.Power)} over {Number(TimeDisplay.Of(dot.Duration))} in {dot.Ticks} ticks: {Number(dot.Power * attack / 10)} health"
                    + $" against Defense 10, less while a Guard stands. Chips a Guard by {chip(dot.Power, dot.Duration)} as it starts.",
                InstantDamage instant => $"Instant damage, power {Number(instant.Power)}: {Number(instant.Power * attack / 10)} health against Defense 10. A Guard doesn't count against it.",
                InstantHeal heal => $"Heals {heal.Amount} at once.",
                HealOverTime heal => $"Heals {heal.Amount} over {Number(TimeDisplay.Of(heal.Duration))}.",
                ChangeStat stat => $"{stat.Stat} x{Number(Multiplier(stat.RatioChange))} for {Number(TimeDisplay.Of(stat.Duration))}{untilDown(stat.EndsWhenUserDown)}{chance(stat.Chance)}."
                    + (stat.Stat == CombatStats.Speed ? " Speed only stretches what is chosen afterwards." : stat.Stat == CombatStats.GuardStrength ? " A weaker Guard is chipped more." : ""),
                ApplyStatus status => $"{status.Status} for {Number(TimeDisplay.Of(status.Duration))}{untilDown(status.EndsWhenUserDown)}{chance(status.Chance)}:"
                    + $" {(StatusMeanings.TryGetValue(status.Status, out string? meaning) ? meaning : "a status")}.",
                Revive revive => $"Brings a knocked out ally back with {revive.Health} health. Its next turn comes {Number(TimeDisplay.Of(BattleTuning.StandardDelay))} later (stretched by speed).",
                ChangeMeter meter => $"{(meter.Amount < Rational<long>.Zero ? "Takes" : "Gives")} {Number(meter.Amount < Rational<long>.Zero ? Rational<long>.Zero - meter.Amount : meter.Amount)} {meter.Meter}.",
                _ => effect.GetType().Name,
            };
        }
        /// <summary>
        /// What a Ratio multiplies a stat by: 1 + r for a raise, 1 / (1 + |r|) for a cut.
        /// </summary>
        private static Rational<long> Multiplier(Rational<long> ratio)
        {
            return ratio >= Rational<long>.Zero ? Rational<long>.One + ratio : Rational<long>.One / (Rational<long>.One - ratio);
        }
        /// <summary>
        /// An exact number as it would be written in a config: whole, or a fraction.
        /// </summary>
        private static string Number(Rational<long> number)
        {
            return number.Denominator == 1 ? number.Numerator.ToString() : $"{number.Numerator}/{number.Denominator}";
        }
        private static string Percent(Rational<long> share)
        {
            return $"{(double)share.Numerator / share.Denominator:P0}";
        }
    }
}
