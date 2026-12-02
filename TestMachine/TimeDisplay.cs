using Rationalz;
using System.Numerics;

namespace TestMachine
{
    /// <summary>
    /// A scale for how times are shown, and only shown: every time on screen is the timeline's own time multiplied by it.
    /// It is for trying out a different size of time unit (how long should a normal attack's damage phase be?) without changing a number in the engine or the files.
    /// Once a size is liked, tools/rescale-time.py bakes it into the numbers, and the scale goes back to 1.
    /// </summary>
    /// <remarks>
    /// It is used only on a floating point timeline, where it shows exactly what baking the scale in would give, since nothing there rounds to a whole unit.
    /// A whole-number timeline rounds at whole units, so baked in, a scale moves where it rounds and can change the fight a little: showing it scaled would pass off
    /// one fight as another. There, times are shown as they are.
    /// It is a setting of the whole program, like DiscordButtons.On, since it is set before each fight and everything that writes a time reads it.
    /// Claude written, Romaji approved
    /// </remarks>
    internal static class TimeDisplay
    {
        /// <summary>
        /// What every time shown is multiplied by. 1 shows times as they are. More than 0.
        /// </summary>
        public static Rational<long> Scale { get; set; } = Rational<long>.One;
        /// <summary>
        /// A time on the timeline as it is shown, for working out where it goes on screen.
        /// </summary>
        public static double Of<T>(T time) where T : INumber<T>
        {
            return double.CreateTruncating(time) * Scale.Numerator / Scale.Denominator;
        }
        /// <summary>
        /// A time from a config or a ruleset as it is shown, kept exact.
        /// </summary>
        public static Rational<long> Of(Rational<long> time)
        {
            return time * Scale;
        }
    }
}
