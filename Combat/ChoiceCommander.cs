using Combatants;
using System.Numerics;

namespace Combat
{
    /// <summary>
    /// A commander that decides by picking among Choices. It holds the Choices of each combatant it commands, by slot,
    /// and turns them into the actions it hands back. The combat itself never sees a Choice: it only works with actions.
    /// </summary>
    /// <remarks>
    /// Choices are kept by slot because a commander is only ever handed a clone of its combatant, and the slot is what the clone and the original share.
    /// So whoever puts a new combatant in a slot this commander already has Choices for sets that combatant's Choices too: the old ones are still there until then.
    /// Choices never change and a commander isn't cloned, so nothing here has to be copied for a simulation.
    /// Claude written, Romaji approved
    /// </remarks>
    /// <typeparam name="T">The numeric type used for the timeline in the combat</typeparam>
    public abstract class ChoiceCommander<T> : AbstractCommander<T, Combatant<T>> where T : INumber<T>
    {
        private readonly Dictionary<int, IReadOnlyList<Choice>> _choices = [];
        /// <summary>
        /// Sets the Choices of the combatant in a slot, replacing any that were set for that slot before.
        /// </summary>
        /// <param name="slot">The slot of the combatant</param>
        /// <param name="choices">Everything it can pick from</param>
        public void SetChoices(int slot, IReadOnlyList<Choice> choices)
        {
            _choices[slot] = choices;
        }
        /// <summary>
        /// The Choices of the combatant in a slot. Empty if none were set.
        /// </summary>
        public IReadOnlyList<Choice> ChoicesFor(int slot)
        {
            return _choices.TryGetValue(slot, out IReadOnlyList<Choice>? choices) ? choices : [];
        }
        /// <summary>
        /// Forgets the Choices set for a slot, for when its combatant is gone and nobody is taking its place.
        /// </summary>
        /// <returns>True if there were any</returns>
        public bool ForgetChoices(int slot)
        {
            return _choices.Remove(slot);
        }
        /// <summary>
        /// Everything a combatant could do right now, from the Choices this commander holds for its slot. See Candidate.AllFor.
        /// </summary>
        /// <param name="combat">The combat (or a clone of it) the combatant is in</param>
        /// <param name="user">The combatant, as it is in that combat</param>
        public IReadOnlyList<Candidate<T>> CandidatesFor(BaseCombat<T> combat, Combatant<T> user)
        {
            return Candidate<T>.AllFor(combat, user, ChoicesFor(user.UUID));
        }
    }
}
