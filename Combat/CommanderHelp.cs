using Combatants;
using CoreMetrics;
using System.Numerics;
using Timeline;

namespace Combat
{
    /// <summary>
    /// What the commanders here share.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    internal static class CommanderHelp
    {
        /// <summary>
        /// For a commander that forecasts, or shows a player where things stand: those are things a Combat does.
        /// </summary>
        public static Combat<T> AsCombat<T>(AbstractCombat<T> simulationBase) where T : INumber<T>
        {
            return simulationBase as Combat<T>
                ?? throw new InvalidOperationException($"This commander needs a Combat, which is what forecasts, and was handed a {simulationBase.GetType().Name}");
        }
        /// <summary>
        /// For a commander that only needs to know which of its Choices are allowed.
        /// </summary>
        public static BaseCombat<T> AsBaseCombat<T>(AbstractCombat<T> simulationBase) where T : INumber<T>
        {
            return simulationBase as BaseCombat<T>
                ?? throw new InvalidOperationException($"This commander needs a BaseCombat, which is what tries actions together, and was handed a {simulationBase.GetType().Name}");
        }
        public static IReadOnlyList<Action<T>> Wait<T>(int slot) where T : INumber<T>
        {
            return [new TakeTimeAction<T>(slot, T.Zero, T.Zero, AttackWorking.ToTime<T>(BattleTuning.StandardDelay))];
        }
    }
}
