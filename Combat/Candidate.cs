using Combatants;
using System.Numerics;

namespace Combat
{
    /// <summary>
    /// One thing a combatant could do on its turn: a Choice, who it is aimed at, and the actions that makes.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    /// <typeparam name="T">The numeric type used for the timeline</typeparam>
    /// <param name="Choice">The Choice</param>
    /// <param name="TargetSlots">The slots it is aimed at</param>
    /// <param name="Actions">The actions to hand back for it</param>
    public sealed record Candidate<T>(Choice Choice, IReadOnlyList<int> TargetSlots, IReadOnlyList<Action<T>> Actions) where T : INumber<T>
    {
        /// <summary>
        /// Everything a combatant could do right now with some Choices: each Choice with each set of targets it could be aimed at, as the actions that would be,
        /// leaving out any whose actions aren't allowed. This is what a commander picks from and what a UI offers.
        /// A ChoiceCommander calls it with the Choices it holds. Something that drives a combat without one calls it with its own.
        /// </summary>
        /// <param name="combat">The combat (or a clone of it) the combatant is in</param>
        /// <param name="user">The combatant, as it is in that combat</param>
        /// <param name="choices">The Choices it has</param>
        public static IReadOnlyList<Candidate<T>> AllFor(BaseCombat<T> combat, Combatant<T> user, IEnumerable<Choice> choices)
        {
            List<Candidate<T>> candidates = [];
            foreach (Choice choice in choices)
            {
                foreach (IReadOnlyList<int> targets in choice.TargetOptions(combat, user))
                {
                    IReadOnlyList<Action<T>> actions = choice.CreateActions(combat, user, targets);
                    //Asked about together, since an Option is all or nothing
                    if (combat.WhyNotAllowedTogether(actions) is null)
                    {
                        candidates.Add(new Candidate<T>(choice, targets, actions));
                    }
                }
            }
            return candidates;
        }
    }
}
