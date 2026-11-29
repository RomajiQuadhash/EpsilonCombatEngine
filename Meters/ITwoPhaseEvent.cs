namespace Meters
{
    /// <summary>
    /// An event that occurs twice: once to apply something and once to remove it again.
    /// This is the part of that which doesn't depend on what kind of meter or number is involved, for anything that only needs to know where such an event has got to.
    /// Temporary changes to a meter and status effect events both have it.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    public interface ITwoPhaseEvent
    {
        /// <summary>
        /// Whether this is going to apply next, or remove. While it is occurring, this is the one it is doing.
        /// </summary>
        ApplyOrRemove LifeCyclePhase { get; }
        /// <summary>
        /// True once this has occurred for the second time. After that it does nothing more.
        /// </summary>
        bool IsFinished { get; }
    }
}
