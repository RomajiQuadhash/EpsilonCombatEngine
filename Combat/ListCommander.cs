using Combatants;
using System.Numerics;

namespace Combat
{
    /// <summary>
    /// A commander that is told in advance what to do: a list of turns, each the actions to take on that turn, used up one per turn in the order the turns come.
    /// It decides nothing, so a test can say exactly what happens in a fight, and a set sequence can be played once.
    /// </summary>
    /// <remarks>
    /// It holds actions and not Choices, since the combat only works with actions. Choice.CreateActions makes a turn's actions from a Choice.
    /// An action names its combatant by slot, so a list written against the real combat works on the clone a commander is handed.
    /// One list serves every combatant this commander is given, so with more than one the turns have to be listed in the order they will come.
    /// Giving each combatant a commander of its own avoids having to know that order.
    /// Claude written, Romaji approved
    /// </remarks>
    /// <typeparam name="T">The numeric type used for the timeline in the combat</typeparam>
    public class ListCommander<T> : AbstractCommander<T, Combatant<T>> where T : INumber<T>
    {
        private readonly Queue<IReadOnlyList<Action<T>>> _turns = [];
        /// <summary>
        /// What happens when the next turn in the list isn't allowed as the fight stands.
        /// False, the default: the turn is handed back anyway and the combat throws, saying which action was refused and why. A test whose script has gone wrong should fail where it went wrong.
        /// True: the combatant waits for the Standard Delay and the same turn is tried again on its next one, which is what a set sequence wants.
        /// </summary>
        public bool WaitsWhenNotAllowed { get; }
        /// <summary>
        /// How many turns in the list haven't been taken yet.
        /// </summary>
        public int TurnsLeft => _turns.Count;
        /// <summary>
        /// How many turns from the list have been taken. Turns spent waiting aren't counted.
        /// </summary>
        public int TurnsTaken { get; private set; }
        /// <param name="turns">The turns to take, in order. Each is everything done on that turn, so one of its actions has to schedule the next turn (a TakeTimeAction does)</param>
        /// <param name="waitsWhenNotAllowed">Whether to wait when the next turn isn't allowed. If false, the combat throws</param>
        public ListCommander(IEnumerable<IEnumerable<Action<T>>>? turns = null, bool waitsWhenNotAllowed = false)
        {
            WaitsWhenNotAllowed = waitsWhenNotAllowed;
            foreach (IEnumerable<Action<T>> turn in turns ?? [])
            {
                Add(turn);
            }
        }
        /// <summary>
        /// Puts one more turn at the end of the list.
        /// </summary>
        /// <param name="turn">Everything done on that turn, in order</param>
        public void Add(IEnumerable<Action<T>> turn)
        {
            _turns.Enqueue([.. turn]);
        }
        /// <summary>
        /// Hands back the next turn in the list. With the list used up, the combatant waits for the Standard Delay, so a fight can carry on past the end of what was listed.
        /// </summary>
        /// <exception cref="InvalidOperationException">If the next turn has to be checked first (WaitsWhenNotAllowed) and the combat handed over isn't a BaseCombat</exception>
        public override IEnumerable<Action<T>> TakeTurn(Combatant<T> clonedCombatant, AbstractCombat<T> simulationBase)
        {
            if (_turns.Count == 0)
            {
                return CommanderHelp.Wait<T>(clonedCombatant.UUID);
            }
            IReadOnlyList<Action<T>> next = _turns.Peek();
            //A turn that belongs to another combatant is never waited for: it is a list in the wrong order, and waiting would never put it right
            if (WaitsWhenNotAllowed && next.All(action => action.CombatantUUID == clonedCombatant.UUID)
                && CommanderHelp.AsBaseCombat(simulationBase).WhyNotAllowedTogether(next) is not null)
            {
                return CommanderHelp.Wait<T>(clonedCombatant.UUID);
            }
            _turns.Dequeue();
            TurnsTaken++;
            return next;
        }
    }
}
