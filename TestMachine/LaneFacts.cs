using Combat;
using Combatants;
using System.Numerics;

namespace TestMachine
{
    /// <summary>
    /// What is on every combatant's timeline from now on, as facts with their exact times, each as how far away it is, so now is 0: the moments where something happens to it, how it stands in between,
    /// and the damage phases running on it. It is worked out once from what has happened and a forecast, and then written in one of two ways:
    /// LaneChart draws it in characters, and LaneDescription lists it.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    /// <typeparam name="T">The numeric type used for the combat's timeline</typeparam>
    internal sealed class LaneFacts<T> where T : INumber<T>
    {
        /// <summary>
        /// What the marks stand for. Both ways of writing the facts end with it.
        /// </summary>
        public const string MarksKey = "   > turn  * hit  S Staggered  B Broken  X KO  ^ up  small letter: a status starts";
        /// <summary>
        /// How much short of a whole time unit a time can be and still count as that whole unit. It is far smaller than any time the engine works in.
        /// On a floating point timeline a moment exactly 1 away can come out of a forecast as 0.9999999999999, and cut down that would be 0, a whole unit early.
        /// </summary>
        private const double RoundingSlack = 1e-9;
        /// <summary>
        /// The whole time units a moment is away, as times are shown (TimeDisplay), cut down: everything from 10 up to 11 away is 10.
        /// </summary>
        public static int WholeUnitsAway(T time) => (int)Math.Floor(TimeDisplay.Of(time) + RoundingSlack);
        /// <summary>
        /// A damage phase running on a combatant.
        /// </summary>
        /// <param name="HasStart">False if it was already running now, so it started before this timeline does</param>
        /// <param name="Start">When it starts, if it has a start</param>
        /// <param name="HasEnd">False if nothing forecast ends it</param>
        /// <param name="End">When it ends, if it has an end: by itself, or at the knock out that cut it short</param>
        /// <param name="Downed">True if its combatant going down is what ended it</param>
        public readonly record struct Bar(bool HasStart, T Start, bool HasEnd, T End, bool Downed);
        /// <summary>
        /// One combatant's timeline.
        /// </summary>
        /// <param name="Slot">The combatant's slot</param>
        /// <param name="Name">Its name</param>
        /// <param name="Moments">The key moments, in the order they were noted, which is the order they happen</param>
        /// <param name="Bars">The damage phases running on it now or starting later</param>
        /// <param name="Standings">How it stood from each moment on, in time order. The first is how it stands now</param>
        public sealed record Lane(int Slot, string Name, IReadOnlyList<LaneRecorder<T>.Moment> Moments, IReadOnlyList<Bar> Bars,
            IReadOnlyList<(T Time, LaneRecorder<T>.Standing Standing)> Standings);
        /// <summary>
        /// Every combatant's timeline, in the combat's order.
        /// </summary>
        public IReadOnlyList<Lane> Lanes { get; }
        private LaneFacts(IReadOnlyList<Lane> lanes)
        {
            Lanes = lanes;
        }
        /// <summary>
        /// Works out the facts.
        /// </summary>
        /// <param name="combat">The combat, for its combatants and their names</param>
        /// <param name="past">What has happened in the real fight, for when damage phases already running started. Its times are the fight's own</param>
        /// <param name="future">What a forecast from now says is on its way. Its times are counted from now, as a forecast's are</param>
        /// <param name="now">How long the real fight has been going. It is taken from the times in past, and from nothing else, so that they too are counted from now:
        /// a phase that started before now then started at less than 0</param>
        public static LaneFacts<T> Gather(Combat<T> combat, LaneRecorder<T> past, LaneRecorder<T> future, T now)
        {
            Dictionary<int, List<LaneRecorder<T>.Moment>> moments = combat.Combatants.ToDictionary(c => c.UUID, c => future.MomentsOf(c.UUID).ToList());
            //Damage phases still running now or starting later, joined across the two recorders by UUID.
            //One already running has no start on this timeline. One still running when its combatant goes down ends there, and says so
            Dictionary<int, List<Bar>> bars = combat.Combatants.ToDictionary(c => c.UUID, c => new List<Bar>());
            foreach (int uuid in past.Phases.Keys.Union(future.Phases.Keys))
            {
                past.Phases.TryGetValue(uuid, out LaneRecorder<T>.Phase? before);
                future.Phases.TryGetValue(uuid, out LaneRecorder<T>.Phase? after);
                LaneRecorder<T>.Phase any = before ?? after!;
                LaneRecorder<T>.Phase? startedIn = before is { HasStart: true } ? before : after is { HasStart: true } ? after : null;
                LaneRecorder<T>.Phase? endedIn = before is { HasEnd: true } ? before : after is { HasEnd: true } ? after : null;
                //When it starts and ends, counted from now whichever recorder saw it
                T start = startedIn is null ? T.Zero : ReferenceEquals(startedIn, before) ? startedIn.Start - now : startedIn.Start;
                T end = endedIn is null ? T.Zero : ReferenceEquals(endedIn, before) ? endedIn.End - now : endedIn.End;
                //One that has already ended, or ends within the time unit that is now having started before, is over: nothing of it is on this timeline
                bool startedBefore = startedIn is null || start < T.Zero;
                if (endedIn is not null && (end < T.Zero || (WholeUnitsAway(end) == 0 && startedBefore)))
                {
                    continue;
                }
                List<LaneRecorder<T>.Moment> downs = [.. moments[any.Slot].Where(m => m.Mark is 'X' or 'D' && (startedIn is null || m.Time >= start))];
                bool downed = downs.Count > 0 && (endedIn is null || end >= downs[0].Time);
                bars[any.Slot].Add(new Bar(!startedBefore, startedBefore ? T.Zero : start, downed || endedIn is not null, downed ? downs[0].Time : end, downed));
            }
            return new LaneFacts<T>([.. combat.Combatants.Select(c => new Lane(c.UUID, combat.NameOf(c.UUID), moments[c.UUID], bars[c.UUID], future.StandingsOf(c.UUID)))]);
        }
    }
}
