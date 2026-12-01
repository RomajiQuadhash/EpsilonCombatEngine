using Combatants;
using System.Numerics;

namespace Combat
{
    /// <summary>
    /// What the two kinds of arrival event share: they differ only in the kind of meter they watch.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    internal static class ArrivalWorking
    {
        /// <summary>
        /// True while a turn is still the one its combatant has coming. False once it has come, or the combatant has lost it by going down or leaving.
        /// </summary>
        public static bool IsStillAwaited<T>(Combatant<T> waiter, TurnCard<T> awaitedTurn) where T : INumber<T>
        {
            return ReferenceEquals(waiter.TurnCard, awaitedTurn);
        }
        /// <summary>
        /// Makes a combatant's scheduled turn come now. Does nothing if that turn is no longer the one it has coming.
        /// A Paused combatant's turn is held, and stays held: it comes when the pause is over.
        /// </summary>
        public static void BringTurnForward<T>(Combatant<T> waiter, TurnCard<T> awaitedTurn) where T : INumber<T>
        {
            if (!IsStillAwaited(waiter, awaitedTurn))
            {
                return;
            }
            //The card for the end of what it was doing would set the turn's time again when it came, so it is brought forward too.
            //It has no delay after it to add, so the turn stays at now whichever of the two goes first.
            if (waiter.TurnRetime is TurnRetimeCard<T> retime)
            {
                retime.TimeToEvent = T.Zero;
            }
            awaitedTurn.TimeToEvent = T.Zero;
        }
    }
}
