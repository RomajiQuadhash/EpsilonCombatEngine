namespace CoreMetrics
{
    /// <summary>
    /// Something that relies on the tuning staying as it is: a fight that has been made and hasn't ended.
    /// While one of these says it is holding, BattleTuning.Use refuses to change the tuning, so a fight is never played half under one ruleset and half under another.
    /// </summary>
    /// <remarks>
    /// It is here and not in Combat since BattleTuning has to ask it, and CoreMetrics knows nothing above it.
    /// Claude written, Romaji approved
    /// </remarks>
    public interface IHoldsTuning
    {
        /// <summary>
        /// True for as long as the tuning mustn't change.
        /// </summary>
        bool IsHoldingTuning { get; }
    }
}
