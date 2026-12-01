namespace Combat_Test;

/// <summary>
/// The tests that change the tuning in use, or need nothing else holding it. The tuning is shared by everything in the process,
/// so these run by themselves, after the tests that run in parallel, and put the initial tuning back when they finish.
/// </summary>
/// <remarks>Claude written, Romaji approved</remarks>
[CollectionDefinition(Name, DisableParallelization = true)]
public class TuningCollection
{
    public const string Name = "Changes the tuning";
}
