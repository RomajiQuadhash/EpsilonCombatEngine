using Combatants;
using System.Globalization;
using System.Numerics;

namespace TestMachine
{
    /// <summary>
    /// With --describe, every combatant's timeline is written as a list of what is on it and not drawn in characters:
    /// a line for each combatant, and under it a line for each thing, with how far away it is.
    /// It is for a program that draws the timeline its own way, such as EpsilonDiscordHolder, and it can be read as it is.
    /// The words are about a chart and not about a fight, so that what draws it needs to know nothing of fights:
    ///   lane Brute           a combatant, by name. The lines after it, until the next lane, are on its timeline
    ///   mark 2 S             a mark at a moment: 2 from now. The key under the list says what each mark stands for
    ///   band 2..13 yellow    a color behind a stretch of the lane: yellow while its Guard is Staggered, red while it is Broken
    ///   tint 5..9 cyan       the lane itself in a color for a stretch: cyan while it has a status
    ///   faint 18..           the lane faint for a stretch: while it is down
    ///   bar 2..12 red        something running beside a stretch of the lane: a damage phase. With "cut" after the color (bar 2..18 red cut) it was cut short: its combatant went down while it was running
    /// A stretch is from..to. With nothing before the dots it began before now, and with nothing after them nothing forecast ends it.
    /// Times are how far away, as times are shown (TimeDisplay), with 0 for now. Marks at the same moment are in the order they happen.
    /// </summary>
    /// <remarks>
    /// With --discord too, the list is written between [image:lanes] and [/image], for the bot to draw (see DiscordPicture and Discord.md).
    /// It is only a command line flag and not an option on the options screen, like --discord, since it is for whatever starts the program.
    /// Claude written, Romaji approved
    /// </remarks>
    internal static class LaneDescription
    {
        /// <summary>
        /// The kind of picture the list is, after the colon in the line that starts it.
        /// </summary>
        private const string PictureKind = "lanes";
        /// <summary>
        /// True if the program was started with --describe.
        /// </summary>
        public static bool On { get; set; }
        /// <summary>
        /// Writes the list, and then the key.
        /// </summary>
        public static void Write<T>(LaneFacts<T> facts) where T : INumber<T>
        {
            Console.WriteLine("   Timeline, as a list (how far away each thing is, 0 is now, a..b is from a to b):");
            DiscordPicture.Begin(PictureKind);
            foreach (LaneFacts<T>.Lane lane in facts.Lanes)
            {
                Console.WriteLine($"   lane {lane.Name}");
                //In the order they happen, and most important first where they happen together, as the chart in characters has them
                foreach (LaneRecorder<T>.Moment moment in lane.Moments.OrderBy(m => m.Time).ThenByDescending(m => m.Weight))
                {
                    Console.WriteLine($"     mark {Away(moment.Time)} {moment.Mark}");
                }
                WriteStretches(lane, "band", " yellow", standing => standing.Guard == GuardState.Staggered);
                WriteStretches(lane, "band", " red", standing => standing.Guard == GuardState.Broken);
                WriteStretches(lane, "tint", " cyan", standing => standing.Status);
                WriteStretches(lane, "faint", "", standing => standing.Down);
                foreach (LaneFacts<T>.Bar bar in lane.Bars)
                {
                    Console.WriteLine($"     bar {(bar.HasStart ? Away(bar.Start) : "")}..{(bar.HasEnd ? Away(bar.End) : "")} red{(bar.Downed ? " cut" : "")}");
                }
            }
            DiscordPicture.Finish();
            Console.WriteLine();
            Console.WriteLine(LaneFacts<T>.MarksKey);
            Console.WriteLine("   yellow band: Guard Staggered   red band: Guard Broken   cyan: has a status   faint: down");
            Console.WriteLine("   red bar: damage running on it (two side by side: they overlap), cut, drawn ending in an X: ended by a KO");
        }
        /// <summary>
        /// Writes a line for each stretch of time during which a combatant is in some state, such as its Guard being Staggered: from when the state starts to when it ends.
        /// </summary>
        /// <param name="lane">The combatant's lane, with its timeline of events</param>
        /// <param name="word">The word the line starts with: band, tint or faint</param>
        /// <param name="color">Its color, with a space before it, or nothing for a kind that has none</param>
        /// <param name="holds">The test for the state: given how the combatant stood at a moment, true if it was in the state then.
        /// For the Staggered band it is standing => standing.Guard == GuardState.Staggered</param>
        private static void WriteStretches<T>(LaneFacts<T>.Lane lane, string word, string color, Func<LaneRecorder<T>.Standing, bool> holds) where T : INumber<T>
        {
            string? from = null;
            for (int i = 0; i < lane.Standings.Count; i++)
            {
                (T time, LaneRecorder<T>.Standing standing) = lane.Standings[i];
                if (holds(standing) && from is null)
                {
                    //So from the first, which is how it stands now, it began before
                    from = i == 0 || time <= T.Zero ? "" : Away(time);
                }
                else if (!holds(standing) && from is not null)
                {
                    Console.WriteLine($"     {word} {from}..{Away(time)}{color}");
                    from = null;
                }
            }
            if (from is not null)
            {
                Console.WriteLine($"     {word} {from}..{color}");
            }
        }
        /// <summary>
        /// How far away a moment is, as it is written: a whole number where it is one, and no more than three places after the point where it isn't.
        /// </summary>
        private static string Away<T>(T time) where T : INumber<T>
        {
            return TimeDisplay.Of(time).ToString("0.###", CultureInfo.InvariantCulture);
        }
    }
}
