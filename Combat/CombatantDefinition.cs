using Combatants;
using Meters;
using Rationalz;
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using Timeline;

namespace Combat
{
    /// <summary>
    /// Everything needed to make a combatant, as config gives it.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    /// <param name="Name">What it is called</param>
    /// <param name="IsPlayerControlled">Which side it is on</param>
    /// <param name="CanBeKilled">Whether it can die, and so whether it can bleed</param>
    /// <param name="Health">Its maximum health, which it starts at</param>
    /// <param name="Speed">Its Speed stat</param>
    /// <param name="Defense">Its Defense stat</param>
    /// <param name="Guard">Its Guard stat. Null for no Guard</param>
    /// <param name="Attack">Its Attack stat. Null for none, in which case an attack's power alone decides its damage</param>
    /// <param name="Precision">Its Precision stat. Null for none</param>
    /// <param name="Evasion">Its Evasion stat. Null for none</param>
    /// <param name="MinRatio">The lowest Ratio any of its stats can be debuffed to. 0 or less</param>
    /// <param name="MaxRatio">The highest Ratio any of its stats can be buffed to. 0 or more</param>
    /// <param name="MP">Its MP meter. Null for none</param>
    /// <param name="Charge">Its Charge meter. Null for none</param>
    /// <param name="Progression">Its Progression meter. Null for none</param>
    /// <param name="Vibe">Where its Vibe starts, from -1 (full Rage) to 1 (full Focus). Null for no Vibe</param>
    /// <param name="Choices">The names of its Choices</param>
    /// <param name="Ai">
    /// What decides for it: the name of a set of AI settings, or PLAYER for a player, or RANDOM for picking at random,
    /// or NULL for no commander from the config.
    /// Null for none given, which means the config's DEFAULT set
    /// </param>
    /// <param name="FirstTurnDelay">
    /// How long it waits for its first turn at the highest speed, in place of the First Turn Delay, so that combatants with the same speed don't all start together.
    /// Stretched by its speed like the First Turn Delay. Null to use the First Turn Delay
    /// </param>
    /// <param name="DeathWins">True if its death wins the fight for the players (see Combat.SetDeathWins). Only means something for an enemy that can be killed</param>
    public sealed record CombatantDefinition(string Name, bool IsPlayerControlled, bool CanBeKilled, int Health, int Speed, int Defense, int? Guard, int? Attack, int? Precision, int? Evasion,
        Rational<long> MinRatio, Rational<long> MaxRatio, RisingMeterDefinition? MP, RisingMeterDefinition? Charge, RisingMeterDefinition? Progression, double? Vibe,
        IReadOnlyList<string> Choices, string? Ai, Rational<long>? FirstTurnDelay = null, bool DeathWins = false)
    {
        /// <summary>
        /// Makes the combatant for a combat: its meters on the combat's timeline, with the combat's turn holder, speed aggregator and group counter.
        /// It isn't registered. CombatConfig.AddTo does both.
        /// </summary>
        /// <remarks>
        /// This doesn't look at whether the slot is free, so that the replacement in a tag out can be made before the one it replaces is removed.
        /// Registering is what refuses a taken slot. A combatant that was made and then not registered has to be told to Leave,
        /// or its meters stay on the timeline and its speed goes on counting towards the highest speed.
        /// </remarks>
        /// <typeparam name="T">The numeric type used for the combat's timeline</typeparam>
        /// <param name="combat">The combat it is for</param>
        /// <param name="slot">The slot it will be in, which becomes its UUID</param>
        public Combatant<T> Build<T>(BaseCombat<T> combat, int slot) where T : INumber<T>
        {
            Timeline<T> timeline = combat.Timeline;
            StatModificationMeter<T> defense = new(timeline, Defense, MinRatio, MaxRatio);
            HealthMeter<T> health;
            if (Guard is int guardStat)
            {
                HealthMeter<T>.BuildGuard(timeline, guardStat, MinRatio, MaxRatio, out LinearContinuousMeter<T, double> guard, out StatModificationMeter<T> guardStrength);
                health = new HealthMeter<T>(timeline, Health, 0, Health, defense, combat.GroupCounter, guard, guardStrength);
            }
            else
            {
                health = new HealthMeter<T>(timeline, Health, 0, Health, defense, combat.GroupCounter);
            }
            Dictionary<CombatStats, StatModificationMeter<T>> stats = [];
            if (Attack is int attack)
            {
                stats[CombatStats.Attack] = new StatModificationMeter<T>(timeline, attack, MinRatio, MaxRatio);
            }
            if (Precision is int precision)
            {
                stats[CombatStats.Precision] = new StatModificationMeter<T>(timeline, precision, MinRatio, MaxRatio);
            }
            if (Evasion is int evasion)
            {
                stats[CombatStats.Evasion] = new StatModificationMeter<T>(timeline, evasion, MinRatio, MaxRatio);
            }
            Dictionary<MeterTypes, IMeter<T>> meters = [];
            if (MP is not null)
            {
                meters[MeterTypes.MP] = CombatMeters.CreateRisingMeter(timeline, MP.Initial, MP.Max, MP.Gain, AttackWorking.ToTime<T>(MP.Every));
            }
            if (Charge is not null)
            {
                meters[MeterTypes.Charge] = CombatMeters.CreateRisingMeter(timeline, Charge.Initial, Charge.Max, Charge.Gain, AttackWorking.ToTime<T>(Charge.Every));
            }
            if (Progression is not null)
            {
                meters[MeterTypes.Progression] = CombatMeters.CreateRisingMeter(timeline, Progression.Initial, Progression.Max, Progression.Gain, AttackWorking.ToTime<T>(Progression.Every));
            }
            if (Vibe is double vibe)
            {
                meters[MeterTypes.Vibe] = CombatMeters.CreateVibe(timeline, vibe);
            }
            return new Combatant<T>(health, combat.SpeedAggregator, Speed, MinRatio, MaxRatio, stats, meters)
            {
                TurnHolder = combat.TurnHolder,
                IsPlayerControlled = IsPlayerControlled,
                CanBeKilled = CanBeKilled,
                UUID = slot,
            };
        }
    }
    /// <summary>
    /// A meter that holds whole numbers from 0, as config gives it: MP, Charge or Progression.
    /// </summary>
    /// <param name="Initial">How much there is to begin with</param>
    /// <param name="Max">The most it can hold</param>
    /// <param name="Gain">How much it gains by itself each time. 0 for one that only moves when something changes it, which is the usual case for Progression</param>
    /// <param name="Every">How often it gains that</param>
    public sealed record RisingMeterDefinition(int Initial, int Max, int Gain, Rational<long> Every);
}
