using Combatants;
using Rationalz;
using System.Numerics;

namespace Combat
{
    /// <summary>
    /// Everything about an attack that an Option makes its actions from, whoever takes it. "Attack" covers anything made of beats and effects, healing and buffs included.
    /// Times are held as exact fractions and turned into the timeline's kind of number when used, so one set of parameters serves any timeline.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    /// <param name="Name">What it is called, for showing</param>
    /// <param name="Windup">How long before it starts, at the highest speed. The user's speed stretches it. 0 or more</param>
    /// <param name="OwnTime">How long it takes once started, which speed doesn't change. Every beat's offset should fall inside it. 0 or more</param>
    /// <param name="DelayAfter">How long after it ends until the user's next turn, at the highest speed. 0 or more</param>
    /// <param name="Accuracy">The base hit rate, before the user's Precision and the target's Evasion are counted. 1 is 100%</param>
    /// <param name="Beats">The moments at which it does something. Empty for something that only takes time</param>
    /// <param name="DirectBonus">How much of the power a Direct Hit adds as instant damage. Null to use BattleTuning.DirectBonus</param>
    /// <param name="IsAnim">True if its bundle stands for an animation, which is the usual case</param>
    /// <param name="Costs">What it takes from the user's meters when it is chosen. The user has to have enough of each. Null for nothing</param>
    /// <param name="Requirements">Ranges the user's meters have to be inside for it to be allowed at all. Null for none</param>
    /// <param name="MissAnimation">The name of what to play when a roll to hit misses. Null to play nothing, in which case a miss puts nothing on the timeline at all</param>
    /// <param name="MissAnimationTime">How long that takes. Null counts as no time</param>
    public sealed record AttackParameters(string Name, Rational<long> Windup, Rational<long> OwnTime, Rational<long> DelayAfter, Rational<long> Accuracy,
        IReadOnlyList<Beat> Beats, Rational<long>? DirectBonus = null, bool IsAnim = true, IReadOnlyList<MeterCost>? Costs = null, IReadOnlyList<MeterRange>? Requirements = null,
        string? MissAnimation = null, Rational<long>? MissAnimationTime = null);
    /// <summary>
    /// An amount an action takes from one of its user's meters when it is chosen.
    /// </summary>
    /// <param name="Meter">Which meter</param>
    /// <param name="Amount">How much. More than 0</param>
    public sealed record MeterCost(MeterTypes Meter, int Amount);
    /// <summary>
    /// A range one of the user's meters has to be inside for an action to be allowed. This is how Progression opens and closes actions, and how Vibe gates them.
    /// </summary>
    /// <param name="Meter">Which meter</param>
    /// <param name="Min">The lowest value that is allowed. Null for no lower limit</param>
    /// <param name="Max">The highest value that is allowed. Null for no upper limit</param>
    public sealed record MeterRange(MeterTypes Meter, Rational<long>? Min, Rational<long>? Max);
    /// <summary>
    /// One moment of an attack at which it does something. The user's side is read then: its Attack as it is at that moment, and its roll to hit each target.
    /// </summary>
    /// <param name="Offset">How long after the attack starts this comes. 0 for the start</param>
    /// <param name="Effects">What it does to each target it hits</param>
    /// <param name="RollsToHit">False for something that can't miss, such as healing an ally. True unless given</param>
    /// <param name="OnUser">True if the effects are for the user and not for the targets. It never rolls to hit then. False unless given</param>
    public sealed record Beat(Rational<long> Offset, IReadOnlyList<Effect> Effects, bool RollsToHit = true, bool OnUser = false);
}
