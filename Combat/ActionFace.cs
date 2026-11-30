using Combatants;
using Rationalz;
using System.Numerics;

namespace Combat
{
    /// <summary>
    /// What an attack's bundle carries, for whatever shows the timeline: which attack, by whom, at whom.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    /// <param name="Name">The attack's name</param>
    /// <param name="UserSlot">The slot of the combatant making it</param>
    /// <param name="TargetSlots">The slots it was aimed at when it was chosen</param>
    public sealed record ActionFace(string Name, int UserSlot, IReadOnlyList<int> TargetSlots);
}
