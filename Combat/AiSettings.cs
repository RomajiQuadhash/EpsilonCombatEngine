using Combatants;
using CoreMetrics;
using System.Numerics;
using Timeline;

namespace Combat
{
    /// <summary>
    /// The settings of a ScoringCommander. Every amount is in one unit: equivalent loss of health, as a percentage of maximum health. So 70 means "worth as much as 70% of someone's health".
    /// </summary>
    /// <remarks>
    /// You should probably set "default" in the config file instead of modifying these, these are hard coded fallbacks with no testing behind them
    /// Claude written, Romaji approved after a small note.
    /// </remarks>
    /// <param name="VictoryValue">What a forecast that ends with the commander's side winning is worth, before DecayScale</param>
    /// <param name="DecayScale">
    /// How fast a predicted win loses worth with each turn the other side gets before it: the win is worth VictoryValue × DecayScale ÷ (DecayScale + their turns).
    /// Each turn they get first makes the win less likely to really happen
    /// </param>
    /// <param name="KoReward">What knocking out an opponent is worth, on top of the damage that did it</param>
    /// <param name="DownPenalty">What another combatant on its own side going down costs, on top of the health it lost</param>
    /// <param name="SelfPenalty">What the commanded combatant itself going down costs, on top of the health it lost</param>
    /// <param name="Preservation">What everything bad for its own side is multiplied by. Above 1 plays safer, below 1 more recklessly</param>
    /// <param name="Temperature">
    /// How spread out its picks are. A gap of this much between two candidates makes the better one about 2.7 times as likely.
    /// 0 always takes the best
    /// </param>
    /// <param name="CandidateLimit">The most candidates it forecasts on one turn. With more than this to choose from, it looks at this many picked at random. If not positive, it will look at all, no matter how many (could be slow)</param>
    /// <param name="HardLine">If given, and at least one candidate scores above it, only candidates at or above it are considered. Null for none</param>
    public sealed record AiSettings(double VictoryValue = 1000, double DecayScale = 1, double KoReward = 70, double DownPenalty = 70, double SelfPenalty = 100,
        double Preservation = 1, double Temperature = 15, int CandidateLimit = 20, double? HardLine = null);
}
