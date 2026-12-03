using Combat;
using Combatants;
using System.Globalization;
using System.Numerics;

namespace TestMachine
{
    /// <summary>
    /// Draws each combatant's timeline from now on as a lane, like a subway map: the stops are the moments where something happens, in order,
    /// with the gaps between them roughly as long as the time between, squeezed to fit 80 columns. Clarity comes before exact timing.
    /// Above the lanes, how far away each stop is: "0" for now, then "4", "10". Just the number, to save space.
    /// </summary>
    /// <remarks>
    /// A stop is a whole number of time units from now as times are shown (TimeDisplay), cut down, so on a floating point timeline everything from 10 up to 11 away shares the stop "10".
    /// How far away is taken on the timeline first and scaled after, so the scale's rounding can't move a moment into the stop before.
    /// Inside a stop, what happens is written in the order it really happens, which is what the exact times are for.
    /// At a stop, a lane shows what happened to that combatant: ">" its turn, "*" an attack lands on it, "S" its Guard Staggered, "B" its Guard Broken,
    /// "X" knocked out, "D" dead, "^" back up, a small letter for a status starting on it (its first letter).
    /// Where a combatant has several things at one stop, they are written together in [ ], and the whole stop is then bracketed in every lane and in the times,
    /// so the columns stay lined up. Between stops the lane is "-", or "_" while the combatant is down.
    /// Damage phases running on a combatant are drawn above its lane as /===\ from where they start to where they end.
    /// One that overlaps another goes below as \===/, so an overlap, which is what Breaks a Guard, shows as one bracket over the other.
    /// A phase cut short by its combatant going down ends in X instead, at the knock out, which is why it ended.
    /// A phase already running now has no start mark, since it started before the timeline does. One that has already ended isn't shown.
    /// Colors: a yellow background while the Guard is Staggered and red while it is Broken, cyan while it has a status, gray while it is down,
    /// and the damage phases red. They show in a console, and with --discord in the picture EpsilonDiscordHolder draws of the times and lanes (DiscordPicture).
    /// Piped anywhere else, they are lost.
    /// Claude written, Romaji approved.
    /// </remarks>
    /// <typeparam name="T">The numeric type used for the combat's timeline</typeparam>
    internal static class LaneChart<T> where T : INumber<T>
    {
        /// <summary>
        /// How many columns a lane has. With the name in front it comes to under 80.
        /// </summary>
        public const int Width = 64;
        /// <summary>
        /// The longest a gap between two stops is drawn, however long the time between them.
        /// </summary>
        private const int LongestGap = 8;
        /// <summary>
        /// How much time a column of gap stands for. The smallest that lets every stop fit is used.
        /// </summary>
        private static readonly int[] Scales = [1, 2, 3, 5, 10, 20, 50];
        /// <summary>
        /// One stop: how far away it is in whole time units, where its block starts and how wide it is, whether it is bracketed, and its label.
        /// </summary>
        private sealed class Stop(int away)
        {
            public int Away { get; } = away;
            public int Column { get; set; }
            public int BlockWidth { get; set; } = 1;
            public bool Bracketed { get; set; }
            public string Label => Away.ToString(CultureInfo.InvariantCulture);
        }
        /// <summary>
        /// Draws the lanes of every combatant in a combat.
        /// </summary>
        /// <param name="combat">The combat, for its combatants and their names</param>
        /// <param name="past">What has happened in the real fight, for when damage phases already running started</param>
        /// <param name="future">What a forecast from now says is on its way</param>
        /// <param name="now">How long the real fight has been going</param>
        public static void Print(Combat<T> combat, LaneRecorder<T> past, LaneRecorder<T> future, T now)
        {
            double nowAt = TimeDisplay.Of(now);
            //How far away a moment is, as the stop it falls in: whole time units from now as shown, cut down.
            //The difference is taken on the timeline and then scaled, not scaled twice and then taken, so a moment a whole number of units away
            //isn't cut down to the stop before by the rounding of the two scaled times (at a scale of 1/10, 23 from 3 came out as 1.9999999999999998)
            int StopOf(T time) => (int)Math.Floor(TimeDisplay.Of(time - now));
            //What each lane has from now on, with the stop it falls in
            Dictionary<int, List<(int Stop, double Time, LaneRecorder<T>.Moment Moment)>> moments = combat.Combatants.ToDictionary(c => c.UUID,
                c => future.MomentsOf(c.UUID).Where(m => m.Time >= now).Select(m => (StopOf(m.Time), TimeDisplay.Of(m.Time), m)).ToList());
            //Damage phases still running now or starting later, joined across the two recorders by UUID.
            //One already running has no start on this timeline. One still running when its combatant goes down ends there, and says so
            List<(int Slot, int? Start, int? End, bool Downed)> phases = [];
            foreach (int uuid in past.Phases.Keys.Union(future.Phases.Keys))
            {
                past.Phases.TryGetValue(uuid, out LaneRecorder<T>.Phase? before);
                future.Phases.TryGetValue(uuid, out LaneRecorder<T>.Phase? after);
                LaneRecorder<T>.Phase any = before ?? after!;
                LaneRecorder<T>.Phase? startedIn = before is { HasStart: true } ? before : after is { HasStart: true } ? after : null;
                LaneRecorder<T>.Phase? endedIn = before is { HasEnd: true } ? before : after is { HasEnd: true } ? after : null;
                //One that has already ended, or ends right now having started before, is over: nothing of it is on this timeline
                bool startedBefore = startedIn is null || startedIn.Start < now;
                if (endedIn is not null && (endedIn.End < now || (StopOf(endedIn.End) == 0 && startedBefore)))
                {
                    continue;
                }
                List<LaneRecorder<T>.Moment> downs = [.. moments[any.Slot].Select(m => m.Moment).Where(m => m.Mark is 'X' or 'D' && (startedIn is null || m.Time >= startedIn.Start))];
                bool downed = downs.Count > 0 && (endedIn is null || endedIn.End >= downs[0].Time);
                int? last = downed ? StopOf(downs[0].Time) : endedIn is null ? null : StopOf(endedIn.End);
                phases.Add((any.Slot, startedBefore ? null : StopOf(startedIn!.Start), last, downed));
            }
            //The stops: now, every moment, and every phase start and end, each as whole time units away
            SortedSet<int> aways = [0];
            foreach ((int stop, double _, LaneRecorder<T>.Moment _) in moments.Values.SelectMany(list => list))
            {
                aways.Add(stop);
            }
            foreach ((int _, int? start, int? end, bool _) in phases)
            {
                if (start is int s)
                {
                    aways.Add(s);
                }
                if (end is int e)
                {
                    aways.Add(e);
                }
            }
            List<Stop> stops = [.. aways.Select(away => new Stop(away))];
            //Each stop's symbols in each lane, in the order they really happen, and most important first where they happen together
            Dictionary<(int Slot, int Stop), string> symbols = [];
            foreach ((int slot, List<(int Stop, double Time, LaneRecorder<T>.Moment Moment)> list) in moments)
            {
                foreach (IGrouping<int, (int Stop, double Time, LaneRecorder<T>.Moment Moment)> at in list.GroupBy(m => m.Stop))
                {
                    symbols[(slot, at.Key)] = new string([.. at.OrderBy(m => m.Time).ThenByDescending(m => m.Moment.Weight).Select(m => m.Moment.Mark)]);
                }
            }
            foreach (Stop stop in stops)
            {
                int most = combat.Combatants.Max(c => symbols.TryGetValue((c.UUID, stop.Away), out string? here) ? here.Length : 0);
                //Several things at once in any lane: bracket the stop in every lane and in the times, wide enough for the most and for the label
                stop.Bracketed = most > 1;
                stop.BlockWidth = stop.Bracketed ? Math.Max(most, stop.Label.Length) + 2 : 1;
            }
            //Lay the stops out with gaps roughly as long as the time between them, using the smallest scale that fits, and leaving off what is furthest away if none does
            bool cut = false;
            while (!Layout(stops) && stops.Count > 1)
            {
                stops.RemoveAt(stops.Count - 1);
                cut = true;
            }
            int width = Math.Min(Width, stops[^1].Column + stops[^1].BlockWidth + (cut ? 4 : 0));
            //The times. A bracketed stop's label goes inside its brackets, first, since it always has room, then 0, now, since every other time is counted from it.
            //Then each other stop's label where the stop is, if it fits in what is still free with a space either side, and left out if not.
            //The row runs a little past the last stop, so its label isn't cut
            char[] axis = Blank(width + 6);
            bool[] taken = new bool[axis.Length + 1];
            foreach (Stop stop in stops.Where(s => s.Bracketed))
            {
                Write(axis, stop.Column, "[" + stop.Label.PadRight(stop.BlockWidth - 2) + "]");
                Array.Fill(taken, true, stop.Column, Math.Min(stop.BlockWidth, axis.Length - stop.Column));
            }
            if (cut)
            {
                Write(axis, width - 3, "...");
                Array.Fill(taken, true, Math.Max(0, width - 3), 3);
            }
            foreach (Stop stop in stops.Where(s => !s.Bracketed).OrderBy(s => s.Away == 0 ? 0 : 1))
            {
                int end = stop.Column + stop.Label.Length;
                if (end < axis.Length && !taken.Skip(stop.Column).Take(stop.Label.Length + 1).Any(cell => cell) && (stop.Column == 0 || !taken[stop.Column - 1]))
                {
                    Write(axis, stop.Column, stop.Label);
                    Array.Fill(taken, true, stop.Column, stop.Label.Length + 1);
                }
            }
            Console.WriteLine("   Timeline (how far away, roughly to scale):");
            //The times and the lanes are the picture. The words around them stay as text, which can be read at any size
            DiscordPicture.Begin();
            Console.WriteLine($"   {"",-9} {new string(axis).TrimEnd()}");
            foreach (Combatant<T> combatant in combat.Combatants)
            {
                Console.WriteLine();
                PrintLane(combat, combatant, stops, width, cut, symbols, [.. phases.Where(p => p.Slot == combatant.UUID)], future, nowAt);
            }
            DiscordPicture.Finish();
            Console.WriteLine();
            Console.WriteLine("   > turn  * hit  S Staggered  B Broken  X KO  ^ up  small letter: a status starts");
            Console.WriteLine("   /===\\ and \\===/ damage running on it (one under the other: they overlap), X: ended by a KO");
            Console.WriteLine("   [ ] several at once, in the order they happen");
        }
        /// <summary>
        /// Gives each stop its column, with gaps as long as the time between stops over the smallest scale that fits.
        /// </summary>
        /// <returns>False if no scale fits them all</returns>
        private static bool Layout(List<Stop> stops)
        {
            foreach (int scale in Scales)
            {
                int column = 0;
                for (int i = 0; i < stops.Count; i++)
                {
                    if (i > 0)
                    {
                        //After 0, now, at least room for its label, since it is the one every other time is counted from
                        int shortest = stops[i - 1].Away == 0 && !stops[i - 1].Bracketed ? stops[i - 1].Label.Length - stops[i - 1].BlockWidth + 1 : 1;
                        int gap = (int)Math.Clamp(Math.Round((double)(stops[i].Away - stops[i - 1].Away) / scale), shortest, Math.Max(shortest, LongestGap));
                        column += stops[i - 1].BlockWidth + gap;
                    }
                    stops[i].Column = column;
                }
                //Room left at the end for "..." if the last stops have to go
                if (stops[^1].Column + stops[^1].BlockWidth <= Width - 4)
                {
                    return true;
                }
            }
            return false;
        }
        /// <summary>
        /// Draws one combatant: its damage phases above and below, and its lane between them.
        /// </summary>
        private static void PrintLane(Combat<T> combat, Combatant<T> combatant, List<Stop> stops, int width, bool cut, Dictionary<(int Slot, int Stop), string> symbols,
            List<(int Slot, int? Start, int? End, bool Downed)> phases, LaneRecorder<T> future, double nowAt)
        {
            //Phases to rows: the first free row, top then bottom, then further out. Each phase takes the columns from its start stop to its end stop
            List<List<(int From, int To, bool OpenStart, bool OpenEnd, bool Downed)>> rows = [];
            foreach ((int _, int? start, int? end, bool downed) in phases.OrderBy(p => p.Start ?? -1))
            {
                (int from, bool openStart) = start is int s && ColumnOf(stops, s) is int startColumn ? (startColumn, false) : (0, true);
                (int to, bool openEnd) = end is int e && ColumnOf(stops, e) is int endColumn ? (endColumn, false) : (width - 1, true);
                if (to < from)
                {
                    continue;
                }
                List<(int From, int To, bool OpenStart, bool OpenEnd, bool Downed)>? row = rows.FirstOrDefault(r => r.All(other => to < other.From || from > other.To));
                if (row is null)
                {
                    rows.Add(row = []);
                }
                row.Add((from, to, openStart, openEnd, downed));
            }
            //Rows 0, 2, 4... go above, the first nearest the lane; rows 1, 3, 5... below
            foreach (int index in Enumerable.Range(0, rows.Count).Where(i => i % 2 == 0).Reverse())
            {
                PrintPhaseRow(rows[index], width, true);
            }
            string name = combat.NameOf(combatant.UUID);
            Console.Write($"   {(name.Length > 9 ? name[..9] : name),-9} ");
            int column = 0;
            for (int i = 0; i < stops.Count; i++)
            {
                Stop stop = stops[i];
                //The track up to the stop, as it stood then
                for (; column < stop.Column; column++)
                {
                    double at = nowAt + stops[i - 1].Away + (stop.Away - stops[i - 1].Away) * (double)(column - stops[i - 1].Column) / Math.Max(1, stop.Column - stops[i - 1].Column);
                    LaneRecorder<T>.Standing between = StandingAt(future, combatant.UUID, at);
                    Draw(between.Down ? "_" : "-", between, false);
                }
                //As it stands once everything in the stop has happened
                LaneRecorder<T>.Standing standing = StandingAt(future, combatant.UUID, nowAt + stop.Away + 0.999);
                symbols.TryGetValue((combatant.UUID, stop.Away), out string? here);
                char track = standing.Down ? '_' : '-';
                string block = stop.Bracketed ? "[" + (here ?? "").PadRight(stop.BlockWidth - 2, track) + "]" : here ?? track.ToString();
                Draw(block, standing, here is not null);
                column += stop.BlockWidth;
            }
            DiscordPicture.Unpaint();
            Console.WriteLine(cut ? new string(' ', Math.Max(0, width - 3 - column)) + "..." : "");
            foreach (int index in Enumerable.Range(0, rows.Count).Where(i => i % 2 == 1))
            {
                PrintPhaseRow(rows[index], width, false);
            }
        }
        /// <summary>
        /// One row of damage phases: /===\ above the lane, \===/ below it, and X at the end of one cut short by a knock out.
        /// One already running now, or still running past the last stop, has no mark at that end.
        /// </summary>
        private static void PrintPhaseRow(List<(int From, int To, bool OpenStart, bool OpenEnd, bool Downed)> phases, int width, bool above)
        {
            char[] row = Blank(width);
            foreach ((int from, int to, bool openStart, bool openEnd, bool downed) in phases)
            {
                for (int column = from; column <= to && column < width; column++)
                {
                    row[column] = '=';
                }
                if (!openStart)
                {
                    row[from] = above ? '/' : '\\';
                }
                if (!openEnd && to < width)
                {
                    row[to] = downed ? 'X' : above ? '\\' : '/';
                }
            }
            Console.Write($"   {"",-9} ");
            DiscordPicture.Paint(ConsoleColor.Red);
            Console.Write(new string(row).TrimEnd());
            DiscordPicture.Unpaint();
            Console.WriteLine();
        }
        /// <summary>
        /// The column a stop starts at, by how far away it is. Null if it isn't one of the stops shown.
        /// </summary>
        private static int? ColumnOf(List<Stop> stops, int away)
        {
            return stops.FirstOrDefault(s => s.Away == away)?.Column;
        }
        /// <summary>
        /// How a combatant stood at a moment: the last standing noted at or before it, or the first one if none was.
        /// </summary>
        private static LaneRecorder<T>.Standing StandingAt(LaneRecorder<T> source, int slot, double at)
        {
            IReadOnlyList<(T Time, LaneRecorder<T>.Standing Standing)> standings = source.StandingsOf(slot);
            LaneRecorder<T>.Standing standing = standings.Count > 0 ? standings[0].Standing : default;
            foreach ((T time, LaneRecorder<T>.Standing each) in standings)
            {
                if (TimeDisplay.Of(time) > at)
                {
                    break;
                }
                standing = each;
            }
            return standing;
        }
        private static char[] Blank(int width) => new string(' ', Math.Max(0, width)).ToCharArray();
        private static void Write(char[] row, int at, string text)
        {
            for (int i = 0; i < text.Length && at + i < row.Length; i++)
            {
                if (at + i >= 0)
                {
                    row[at + i] = text[i];
                }
            }
        }
        private static void Draw(string text, LaneRecorder<T>.Standing standing, bool isMark)
        {
            ConsoleColor? background = standing.Guard switch
            {
                GuardState.Staggered => ConsoleColor.DarkYellow,
                GuardState.Broken => ConsoleColor.DarkRed,
                _ => null,
            };
            DiscordPicture.Paint(standing.Down ? ConsoleColor.DarkGray : standing.Status ? ConsoleColor.Cyan : isMark ? ConsoleColor.White : ConsoleColor.Gray, background);
            Console.Write(text);
        }
    }
}
