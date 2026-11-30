using Rationalz;

namespace CoreMetrics
{
    /// <summary>
    /// Every number that tunes how battles feel, kept in one place so they can be adjusted together.
    /// This is an exception to the rule that the lower projects know nothing about what the higher ones do with them:
    /// it names things (Defense, speed delays) that only mean something from Meters or Combatants upward.
    /// It is here anyway, since it has to be below everything that reads it, and one file is much easier to tune than values spread over the projects.
    /// Nothing else about those concepts belongs in CoreMetrics. Only the numbers.
    /// They are exact fractions, so any value can be set: new(3, 2) is one and a half.
    /// </summary>
    /// <remarks>Claude written, Romaji Approved</remarks>
    public static class BattleTuning
    {
        /// <summary>
        /// How many times longer than at the highest speed a delay can get, however slow the combatant is. Read by SpeedMeter.
        /// </summary>
        public static readonly Rational<long> MaxDelayMagnitude = new(3, 1);
        /// <summary>
        /// The lowest that Defense can count as, so that damage can't explode as a debuffed Defense gets close to 0. Read by HealthMeter.
        /// Placeholder: the design hasn't chosen this value yet.
        /// </summary>
        public static readonly Rational<long> MinDefense = new(1, 1);
        /// <summary>
        /// Turns a source of damage's rate (damage per unit of time, before Defense) into how much it chips off the Guard when it starts. Read by HealthMeter.
        /// If every length of time in the game is multiplied by some number, multiply this by the same number.
        /// Placeholder: the design says to work it out from how many overlapping sources of damage a Guard Break should take (about 2 or 3).
        /// </summary>
        public static readonly Rational<long> GuardScale = new(1, 1);
        /// <summary>
        /// How long the Guard takes to heal back what one source of damage chipped off, from when that source ends. Read by HealthMeter.
        /// Provisional: 20 isn't a design choice. It is long enough that the heal still takes several whole time units on a whole-number timeline.
        /// </summary>
        public static readonly Rational<long> GuardHealDuration = new(20, 1);
        /// <summary>
        /// The lowest the Guard meter can go while the Guard is Broken, standing in for "negative infinity". Read by HealthMeter.
        /// </summary>
        public static readonly Rational<long> GuardBrokenFloor = new(-1_000_000_000, 1);
        /// <summary>
        /// How far above 0 the Guard meter has to heal for a Guard Break to end. Read by HealthMeter.
        /// Small and positive, not 0: a Guard at exactly 0 with its floor back is Staggered, and a meter that should come back to 0 can land a hair above it.
        /// </summary>
        public static readonly Rational<long> GuardRestoreThreshold = new(1, 1_000_000);
        /// <summary>
        /// How far below 0 a bleeding combatant's health can go before it dies, as a fraction of its maximum health. Read by combatants that can bleed.
        /// Provisional: a tenth isn't a final design choice.
        /// </summary>
        public static readonly Rational<long> BleedLimit = new(1, 10);
        /// <summary>
        /// How long a meter with nothing acting on it takes to pay off 1 of what its spillover still holds, for as long as that is 1 or more.
        /// Read by RateManagedMeter. 0 or less turns it off, and then what the spillover holds waits for the next thing that acts on the meter.
        /// Provisional: 50 isn't a design choice.
        /// </summary>
        public static readonly Rational<long> SpilloverLeachTime = new(50, 1);
        /// <summary>
        /// How long it takes a combatant to get back up after becoming able to act again, at the highest speed: the wait for its next turn after a revive or after waking up,
        /// and for the first turn of one that joins a fight already under way. It is stretched by the combatant's speed like any other delay. Read by the combat.
        /// Provisional: 10 isn't a final design choice.
        /// </summary>
        public static readonly Rational<long> StandardDelay = new(10, 1);
        /// <summary>
        /// How long before the first turn of a combatant that is there when the fight starts, at the highest speed. Used the same way as StandardDelay. Read by the combat.
        /// It is the larger of the two so that speed matters more at the start of a battle.
        /// Provisional: 30 isn't a final design choice.
        /// </summary>
        public static readonly Rational<long> FirstTurnDelay = new(30, 1);
        /// <summary>
        /// The most an attack's accuracy can be multiplied by for having more Precision than the target has Evasion. Having less divides by at most the same.
        /// The multiplier is close to Precision ÷ Evasion while that is close to 1, and levels off smoothly towards this. Read by the combat.
        /// Provisional: 3 isn't a final design choice.
        /// </summary>
        public static readonly Rational<long> AccuracyBonusMax = new(3, 1);
        /// <summary>
        /// How late the accuracy multiplier starts to level off towards AccuracyBonusMax. Low values bend early and gently.
        /// High values follow Precision ÷ Evasion almost to the maximum and then turn sharply. Read by the combat.
        /// </summary>
        public static readonly Rational<long> AccuracyBonusSharpness = new(7, 2);
        /// <summary>
        /// The lowest a hit rate can be, however outmatched the attacker is: 1%. Read by the combat.
        /// </summary>
        public static readonly Rational<long> MinHitRate = new(1, 100);
        /// <summary>
        /// The highest a hit rate can be: 200%, at which every hit is a Direct Hit. Read by the combat.
        /// </summary>
        public static readonly Rational<long> MaxHitRate = new(2, 1);
        /// <summary>
        /// How much of an attack's power a Barely hit has. Read by the combat.
        /// </summary>
        public static readonly Rational<long> BarelyMultiplier = new(7, 10);
        /// <summary>
        /// How much of an attack's power a Direct Hit adds as instant damage, on top of what the attack does anyway.
        /// It is before Defense like every other amount of damage, and the Guard has no say in it, so it usually comes to more than this share of the damage dealt.
        /// Read by the combat. To make it settable per attack, AttackParameters has a DirectBonus of its own that is used when it is given, in place of this.
        /// </summary>
        public static readonly Rational<long> DirectBonus = new(2, 5);
        /// <summary>
        /// How far the Direct Hit bonus can vary either way, as a share of itself: a tenth means it lands between 90% and 110% of DirectBonus. Read by the combat.
        /// This is the only random variance in damage. Damage over time is exact.
        /// </summary>
        public static readonly Rational<long> DirectBonusVariance = new(1, 10);
    }
}
