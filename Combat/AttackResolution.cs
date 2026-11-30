using Combatants;
using Rationalz;
using System.Numerics;

namespace Combat
{
    /// <summary>
    /// How one roll to hit went against one target.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    /// <typeparam name="T">The numeric type used for the timeline</typeparam>
    /// <param name="Attacker">Who was attacking</param>
    /// <param name="Target">Who it was against. For a slot that was empty, whoever was picked in its place</param>
    /// <param name="Attack">The face of the attack this was part of: its name, and the slots it was aimed at. Null for a roll that wasn't part of a beat</param>
    /// <param name="Hit">False if it missed</param>
    /// <param name="Quality">How good the hit was. Means nothing for a miss</param>
    /// <param name="HitRate">The hit rate it was rolled against, where 1 is 100%</param>
    /// <param name="Share">
    /// How much of the hit counted: 1 for a hit and 0 for a miss. In a simulation, one hit of an attack that rolls several times can count for a share in between,
    /// when its hit rate is below what the simulation counts as sure
    /// </param>
    public readonly record struct AttackResolution<T>(Combatant<T> Attacker, Combatant<T> Target, ActionFace? Attack, bool Hit, HitQuality Quality, double HitRate, Rational<long> Share)
        where T : INumber<T>;
}
