namespace Combatants
{
    /// <summary>
    /// Meters that a combatant could reasonably have but doesn't have to (unlike Health which all need to have)
    /// </summary>
    public enum MeterTypes
    {
        /// <summary>
        /// Generic magic/mental points resource. Called MP rather than Mana so it stays neutral across settings (magic points, mental points, etc.)
        /// </summary>
        MP,
        /// <summary>
        /// This meter determines if the Guard stat should be applied along with Defense. Any DOT should subtract from this value when it starts, then return to the prior level after the DOT ends "gradually" (define a constant for how long the heal should take). If the value is at 0, the guard is Staggered. If a new DOT starts while the guard is Staggered, it Breaks the guard (set the min to "negative infinity") and deals full damage. Once the guard climbs back above 0, set the minimum back to 0 and the break ends. This should exist on all but test combatants probably
        /// </summary>
        Guard,

        //Player Only
        /// <summary>
        /// Controls when a set of actions can be taken, represents a mood.
        /// </summary>
        Vibe,

        //AI Only
        /// <summary>
        /// Built up and spent on stronger attacks.
        /// </summary>
        Charge,
        /// <summary>
        /// Built up over a battle, represents phase changes.
        /// </summary>
        Progression,
    }
    /// <summary>
    /// Special flags not common enough to be hard coded in (like KO, Dead, or Bleeding). Events should set or unset these
    /// Note that stat changes are not Status Effects and they should be things that don't need extra information.
    /// </summary>
    public enum StatusEffects
    {
        /// <summary>
        /// Counts as incapacitated (IsOtherwiseIncapacitated), so its speed doesn't count towards who is fastest. It does nothing else yet. There is no waking mechanic in the code: it ends only when the status event that applied it removes it.
        /// </summary>
        Sleep,
        /// <summary>No MP can be used</summary>
        Silence,
        /// <summary>Can't start new actions until Unaware is cleared</summary>
        Unaware,
        /// <summary>Can't be dealt damage</summary>
        Intangible,
        /// <summary>Can't be healed</summary>
        Cursed,
        /// <summary>Can't deal damage</summary>
        Nullified,
        /// <summary>Doesn't do anything while paused, continues afterwards</summary>
        Paused,
    }
    /// <summary>
    /// These are the stats that can be scaled by buffs/debuffs by the "stages" stat buff/debuff system.
    /// This means Health and MP are not included since applying a multiplicative buff to those gets messy
    /// </summary>
    public enum CombatStats
    {
        /// <summary>
        /// Note that this is for all attacks, not just physical.
        /// </summary>
        Attack,
        /// <summary>
        /// Same here, there's no separate Resistance to psychic.
        /// </summary>
        Defense,
        /// <summary>
        /// Divisor: higher = guard takes less chip damage. Controls how hard the guard is to break, not the DEF bonus it provides while up, nor its maximum value. Likely shown to players as just "guard".
        /// </summary>
        GuardStrength,
        /// <summary>
        /// How fast the combatant is. See SpeedMeter for more details
        /// </summary>
        Speed,
        /// <summary>
        /// Precision encompasses both the chance to hit and the quality of the hit, more than just "accuracy".
        /// </summary>
        Precision,
        /// <summary>
        /// How much does this combatant reduce accuracy/precision?
        /// </summary>
        Evasion
    }
}