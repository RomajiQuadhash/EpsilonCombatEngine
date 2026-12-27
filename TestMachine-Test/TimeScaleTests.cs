using Rationalz;
using ScenarioLoading;
using TestMachine;
namespace TestMachine_Test;

/// <summary>
/// Tests for the time scale, which only changes how times are shown: it is read from the command line as an exact number more than 0,
/// and multiplies times exactly.
/// </summary>
/// <remarks>Claude written, Romaji approved</remarks>
public class TimeScaleTests
{
    [Fact(DisplayName = "--time-scale takes a whole number, a decimal or a fraction, and one that isn't more than 0 leaves the scale as the defaults set it")]
    public void ReadsTheScale()
    {
        Rulesets rulesets = Rulesets.Find();
        Rational<long> fromDefaults = PlaySettings.FromDefaultsAndArguments([], rulesets, out _).TimeScale;

        Assert.Equal(new Rational<long>(10, 1), PlaySettings.FromDefaultsAndArguments(["--time-scale", "10"], rulesets, out _).TimeScale);
        Assert.Equal(new Rational<long>(5, 2), PlaySettings.FromDefaultsAndArguments(["--time-scale", "2.5"], rulesets, out _).TimeScale);
        Assert.Equal(new Rational<long>(3, 2), PlaySettings.FromDefaultsAndArguments(["--time-scale", "3/2"], rulesets, out _).TimeScale);
        Assert.Equal(fromDefaults, PlaySettings.FromDefaultsAndArguments(["--time-scale", "0"], rulesets, out _).TimeScale);
        Assert.Equal(fromDefaults, PlaySettings.FromDefaultsAndArguments(["--time-scale", "-2"], rulesets, out _).TimeScale);
        Assert.Equal(fromDefaults, PlaySettings.FromDefaultsAndArguments(["--time-scale", "soon"], rulesets, out _).TimeScale);
    }
    [Fact(DisplayName = "A time is shown multiplied by the scale, exactly for a time from a config and as a number for one on the timeline")]
    public void ScalesTimes()
    {
        Rational<long> before = TimeDisplay.Scale;
        try
        {
            TimeDisplay.Scale = new Rational<long>(3, 2);

            Assert.Equal(new Rational<long>(15, 1), TimeDisplay.Of(new Rational<long>(10, 1)));
            Assert.Equal(15.0, TimeDisplay.Of(10.0));
            Assert.Equal(15.0, TimeDisplay.Of(10));
        }
        finally
        {
            TimeDisplay.Scale = before;
        }
    }
}
