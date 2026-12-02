using Rationalz;

namespace CoreMetrics
{
    /// <summary>
    /// One set of the numbers that tune how battles feel: a ruleset. BattleTuning reads whichever set is in use.
    /// Initial is the set the engine was made with. Another set is Initial with some of its numbers changed, so it only has to say what it changes.
    /// Being able to choose a set is for testing variants. The final version is meant to hardwire one set in.
    /// </summary>
    /// <remarks>
    /// It only holds numbers, like the rest of CoreMetrics. Reading a set from a file is TestMachine's job.
    /// GuardBrokenFloor and GuardRestoreThreshold aren't here: they aren't design numbers, so they stay constants in BattleTuning.
    /// Claude written, Romaji approved
    /// </remarks>
    public sealed record TuningValues
    {
        /// <summary>
        /// The numbers the engine was made with.
        /// </summary>
        public static TuningValues Initial { get; } = new();
        /// <summary>
        /// How many times longer than at the highest speed a delay can get, however slow the combatant is. Read by SpeedMeter. 1 or more.
        /// </summary>
        public Rational<long> MaxDelayMagnitude { get; init; } = new(3, 1);
        /// <summary>
        /// The lowest that Defense can count as, so that damage can't explode as a debuffed Defense gets close to 0. Read by HealthMeter. More than 0.
        /// Placeholder: the design hasn't chosen this value yet.
        /// </summary>
        public Rational<long> MinDefense { get; init; } = new(1, 1);
        /// <summary>
        /// Turns a source of damage's rate (damage per unit of time, before Defense) into how much it chips off the Guard when it starts. Read by HealthMeter. 0 or more.
        /// If every length of time in the game is multiplied by some number, multiply this by the same number.
        /// Placeholder: the design says to work it out from how many overlapping sources of damage a Guard Break should take (about 2 or 3).
        /// </summary>
        public Rational<long> GuardScale { get; init; } = new(1, 1);
        /// <summary>
        /// How long the Guard takes to heal back what one source of damage chipped off, from when that source ends. Read by HealthMeter. More than 0.
        /// Provisional: 20 isn't a design choice. It is long enough that the heal still takes several whole time units on a whole-number timeline.
        /// </summary>
        public Rational<long> GuardHealDuration { get; init; } = new(20, 1);
        /// <summary>
        /// How far below 0 a bleeding combatant's health can go before it dies, as a share of its maximum health. Read by combatants that can bleed. 0 or more.
        /// Provisional: a tenth isn't a final design choice.
        /// </summary>
        public Rational<long> BleedLimit { get; init; } = new(1, 10);
        /// <summary>
        /// How long a meter with nothing acting on it takes to pay off 1 of what its spillover still holds, for as long as that is 1 or more.
        /// Read by RateManagedMeter. 0 or less turns it off, and then what the spillover holds waits for the next thing that acts on the meter.
        /// Provisional: 50 isn't a design choice.
        /// </summary>
        public Rational<long> SpilloverLeachTime { get; init; } = new(50, 1);
        /// <summary>
        /// How long it takes a combatant to get back up after becoming able to act again, at the highest speed: the wait for its next turn after a revive or after waking up,
        /// and for the first turn of one that joins a fight already under way. It is stretched by the combatant's speed like any other delay. Read by the combat. 0 or more.
        /// Provisional: 10 isn't a final design choice.
        /// </summary>
        public Rational<long> StandardDelay { get; init; } = new(10, 1);
        /// <summary>
        /// How long before the first turn of a combatant that is there when the fight starts, at the highest speed. Used the same way as StandardDelay. Read by the combat. 0 or more.
        /// It is the larger of the two so that speed matters more at the start of a battle.
        /// Provisional: 30 isn't a final design choice.
        /// </summary>
        public Rational<long> FirstTurnDelay { get; init; } = new(30, 1);
        /// <summary>
        /// The most an attack's accuracy can be multiplied by for having more Precision than the target has Evasion. Having less divides by at most the same.
        /// The multiplier is close to Precision ÷ Evasion while that is close to 1, and levels off smoothly towards this. Read by the combat. More than 1.
        /// Provisional: 3 isn't a final design choice.
        /// </summary>
        public Rational<long> AccuracyBonusMax { get; init; } = new(3, 1);
        /// <summary>
        /// How late the accuracy multiplier starts to level off towards AccuracyBonusMax. Low values bend early and gently.
        /// High values follow Precision ÷ Evasion almost to the maximum and then turn sharply. Read by the combat. More than 0.
        /// </summary>
        public Rational<long> AccuracyBonusSharpness { get; init; } = new(7, 2);
        /// <summary>
        /// The lowest a hit rate can be, however outmatched the attacker is: 1%. Read by the combat. More than 0, and no more than MaxHitRate.
        /// </summary>
        public Rational<long> MinHitRate { get; init; } = new(1, 100);
        /// <summary>
        /// The highest a hit rate can be: 200%, at which every hit is a Direct Hit. Read by the combat.
        /// </summary>
        public Rational<long> MaxHitRate { get; init; } = new(2, 1);
        /// <summary>
        /// How much of an attack's power a Barely hit has. Read by the combat. From 0 to 1.
        /// </summary>
        public Rational<long> BarelyMultiplier { get; init; } = new(7, 10);
        /// <summary>
        /// How much of an attack's power a Direct Hit adds as instant damage, on top of what the attack does anyway. 0 or more.
        /// It is before Defense like every other amount of damage, and the Guard has no say in it, so it usually comes to more than this share of the damage dealt.
        /// Read by the combat. To make it settable per attack, AttackParameters has a DirectBonus of its own that is used when it is given, in place of this.
        /// </summary>
        public Rational<long> DirectBonus { get; init; } = new(2, 5);
        /// <summary>
        /// How far the Direct Hit bonus can vary either way, as a share of itself: a tenth means it lands between 90% and 110% of DirectBonus. Read by the combat. From 0 to 1.
        /// This is the only random variance in damage. Damage over time is exact.
        /// </summary>
        public Rational<long> DirectBonusVariance { get; init; } = new(1, 10);
        /// <summary>
        /// The names of the numbers that are lengths of time. On a whole-number timeline one that isn't a whole number is rounded to one when it is used:
        /// down, except SpilloverLeachTime, which RateManagedMeter.LeachTickRate rounds up.
        /// </summary>
        public static IReadOnlyList<string> TimeNames { get; } = [nameof(GuardHealDuration), nameof(SpilloverLeachTime), nameof(StandardDelay), nameof(FirstTurnDelay)];
        /// <summary>
        /// Says what is wrong with this set: each number that is outside what the engine can work with, and why.
        /// </summary>
        /// <returns>One line for each problem. Empty if there are none</returns>
        public IReadOnlyList<string> Problems()
        {
            Rational<long> zero = Rational<long>.Zero;
            Rational<long> one = Rational<long>.One;
            List<string> problems = [];
            void Check(bool fine, string why)
            {
                if (!fine)
                {
                    problems.Add(why);
                }
            }
            Check(MaxDelayMagnitude >= one, $"{nameof(MaxDelayMagnitude)} has to be 1 or more, since a slow combatant's delay can't be shorter than the fastest's. It is {MaxDelayMagnitude}");
            Check(MinDefense > zero, $"{nameof(MinDefense)} has to be more than 0, since damage is divided by it. It is {MinDefense}");
            Check(GuardScale >= zero, $"{nameof(GuardScale)} can't be negative, since a chip can't add to the Guard. It is {GuardScale}");
            Check(GuardHealDuration > zero, $"{nameof(GuardHealDuration)} has to be more than 0, since the Guard heals back over it. It is {GuardHealDuration}");
            Check(BleedLimit >= zero, $"{nameof(BleedLimit)} can't be negative, since it is how far below 0 a bleed can go. It is {BleedLimit}");
            Check(StandardDelay >= zero, $"{nameof(StandardDelay)} can't be negative, since it is a length of time. It is {StandardDelay}");
            Check(FirstTurnDelay >= zero, $"{nameof(FirstTurnDelay)} can't be negative, since it is a length of time. It is {FirstTurnDelay}");
            Check(AccuracyBonusMax > one, $"{nameof(AccuracyBonusMax)} has to be more than 1, since the accuracy curve bends towards it. It is {AccuracyBonusMax}");
            Check(AccuracyBonusSharpness > zero, $"{nameof(AccuracyBonusSharpness)} has to be more than 0. It is {AccuracyBonusSharpness}");
            Check(MinHitRate > zero, $"{nameof(MinHitRate)} has to be more than 0. It is {MinHitRate}");
            Check(MinHitRate <= MaxHitRate, $"{nameof(MinHitRate)} ({MinHitRate}) can't be more than {nameof(MaxHitRate)} ({MaxHitRate})");
            Check(BarelyMultiplier >= zero && BarelyMultiplier <= one, $"{nameof(BarelyMultiplier)} has to be from 0 to 1, since a Barely hit can't do more than a Normal one. It is {BarelyMultiplier}");
            Check(DirectBonus >= zero, $"{nameof(DirectBonus)} can't be negative. It is {DirectBonus}");
            Check(DirectBonusVariance >= zero && DirectBonusVariance <= one, $"{nameof(DirectBonusVariance)} has to be from 0 to 1. It is {DirectBonusVariance}");
            return problems;
        }
    }
}
