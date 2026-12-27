using Combat;
using CoreMetrics;
using Rationalz;
using System.Reflection;
using System.Text.Json;

namespace ScenarioLoading
{
    /// <summary>
    /// A ruleset read from JSON: a set of the numbers that tune how battles feel (TuningValues), kept in a file so variants can be tried without a build.
    /// A file only says what it changes. Everything it leaves out is the initial number.
    /// Rulesets that change different numbers can be fused into one that makes all their changes.
    /// Being able to choose a ruleset is for testing. The final version is meant to hardwire one in.
    /// </summary>
    /// <remarks>
    /// The file is one object. Its keys are the names of TuningValues' numbers with a small first letter (guardHealDuration, firstTurnDelay),
    /// and each value is an exact number: a whole number, a decimal, or a fraction in a string ("1/2"). It can have // comments and trailing commas, like a fight's config.
    /// A key that isn't one of those is refused, so a misspelled one doesn't silently do nothing.
    /// The one key that isn't a number is "goal": a line of text saying what the ruleset is for, the question it is there to answer.
    /// The comments at the top of a file say what it changes and what to expect, for someone reading the file. The goal is shown in the program.
    /// It isn't part of a fight's config: a ruleset is the same for every fight played under it, and a fight's config says what is in that one fight.
    /// It is here and not in Combat since choosing the tuning is up to whatever runs the fights, before it builds them: the engine never sets it.
    /// copilot rewritten, romaji approved
    /// </remarks>
    public sealed class TuningConfig
    {
        /// <summary>
        /// The numbers the ruleset comes to.
        /// </summary>
        public TuningValues Values { get; }
        /// <summary>
        /// The numbers the ruleset sets, by their keys in the file. The rest of Values is the initial numbers. Fusing reads it to know what each ruleset changes.
        /// </summary>
        public IReadOnlyDictionary<string, Rational<long>> Sets { get; }
        /// <summary>
        /// What the ruleset is for, or null if it doesn't say. A fusion has each of its rulesets' goals, by name.
        /// </summary>
        public string? Goal { get; }
        /// <summary>
        /// The key of the goal, the one key in a ruleset that isn't a number.
        /// </summary>
        public const string GoalKey = "goal";
        /// <summary>
        /// Things in the ruleset that work but may not do what was meant: a length of time that isn't a whole number, which a whole-number timeline rounds to one.
        /// </summary>
        public IReadOnlyList<string> Warnings { get; }
        /// <summary>
        /// Every number a ruleset can set, by its key: each Rational property of TuningValues that can be set, with a small first letter.
        /// </summary>
        private static readonly IReadOnlyDictionary<string, PropertyInfo> Numbers = typeof(TuningValues).GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => property.PropertyType == typeof(Rational<long>) && property.CanWrite)
            .ToDictionary(property => char.ToLowerInvariant(property.Name[0]) + property.Name[1..]);
        private TuningConfig(TuningValues values, IReadOnlyDictionary<string, Rational<long>> sets, IReadOnlyList<string> warnings, string? goal)
        {
            Values = values;
            Sets = sets;
            Warnings = warnings;
            Goal = goal;
        }
        /// <summary>
        /// Reads a ruleset from a file.
        /// </summary>
        /// <exception cref="FormatException">If something in the file can't be understood, or a number can't work. The message says what</exception>
        public static TuningConfig Load(string path)
        {
            return Parse(File.ReadAllText(path));
        }
        /// <summary>
        /// Reads a ruleset from JSON text.
        /// </summary>
        /// <exception cref="FormatException">If something in the text can't be understood, or a number can't work. The message says what</exception>
        public static TuningConfig Parse(string json)
        {
            JsonDocument document;
            try
            {
                document = JsonDocument.Parse(json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            }
            catch (JsonException e)
            {
                throw new FormatException($"The ruleset isn't valid JSON: {e.Message}", e);
            }
            using (document)
            {
                if (document.RootElement.ValueKind != JsonValueKind.Object)
                {
                    throw new FormatException("A ruleset is one JSON object of numbers");
                }
                Dictionary<string, Rational<long>> sets = [];
                string? goal = null;
                foreach (JsonProperty entry in document.RootElement.EnumerateObject())
                {
                    if (entry.Name == GoalKey)
                    {
                        goal = entry.Value.ValueKind == JsonValueKind.String
                            ? entry.Value.GetString()!.Trim()
                            : throw new FormatException($"\"{GoalKey}\" has to be text in a string, and is {entry.Value.GetRawText()}");
                        continue;
                    }
                    if (!Numbers.ContainsKey(entry.Name))
                    {
                        throw new FormatException($"A ruleset has no number called \"{entry.Name}\". The ones it has are {string.Join(", ", Numbers.Keys)}");
                    }
                    string text = entry.Value.ValueKind switch
                    {
                        JsonValueKind.Number => entry.Value.GetRawText(),
                        JsonValueKind.String => entry.Value.GetString()!,
                        _ => throw new FormatException($"\"{entry.Name}\" has to be a number or a fraction in a string, and is {entry.Value.GetRawText()}"),
                    };
                    sets[entry.Name] = CombatConfig.ParseExact(text)
                        ?? throw new FormatException($"\"{entry.Name}\" has to be a number or a fraction such as \"7/10\", and is {entry.Value.GetRawText()}");
                }
                //An empty goal is the place for one, not yet filled in
                return Build(sets, "The ruleset has", string.IsNullOrEmpty(goal) ? null : goal);
            }
        }
        /// <summary>
        /// Fuses rulesets into one that makes every change each of them makes.
        /// Only rulesets that change different numbers can be fused: if two set the same number, one would quietly undo the other, so that is refused,
        /// even when they set it the same. The same ruleset named twice is refused too, since that is a mistake and not a fusion.
        /// </summary>
        /// <param name="parts">The rulesets, each with its name for the messages</param>
        /// <exception cref="FormatException">If two set the same number, one is named twice, or the numbers together can't work. The message says which</exception>
        public static TuningConfig Fuse(IReadOnlyList<(string Name, TuningConfig Ruleset)> parts)
        {
            List<string> twice = [.. parts.GroupBy(part => part.Name).Where(group => group.Count() > 1).Select(group => group.Key)];
            if (twice.Count > 0)
            {
                throw new FormatException($"{string.Join(" and ", twice)} can't be fused with {(twice.Count == 1 ? "itself" : "themselves")}");
            }
            Dictionary<string, Rational<long>> sets = [];
            Dictionary<string, string> setBy = [];
            List<string> clashes = [];
            foreach ((string name, TuningConfig ruleset) in parts)
            {
                foreach ((string key, Rational<long> value) in ruleset.Sets)
                {
                    if (setBy.TryGetValue(key, out string? first))
                    {
                        clashes.Add($"{first} and {name} both set {key}");
                        continue;
                    }
                    setBy[key] = name;
                    sets[key] = value;
                }
            }
            if (clashes.Count > 0)
            {
                throw new FormatException($"Rulesets can only be fused when they change different numbers: {string.Join("; ", clashes)}");
            }
            List<string> goals = [.. parts.Where(part => part.Ruleset.Goal is not null).Select(part => $"{part.Name}: {part.Ruleset.Goal}")];
            return Build(sets, "Fused, they have", goals.Count == 0 ? null : string.Join("; ", goals));
        }
        /// <summary>
        /// Makes the ruleset that sets these numbers and leaves the rest initial, with a warning for each length of time that isn't whole.
        /// </summary>
        /// <param name="sets">The numbers it sets, by key</param>
        /// <param name="whose">The start of the message if the numbers can't work, saying what has them</param>
        /// <param name="goal">What the ruleset is for, or null</param>
        /// <exception cref="FormatException">If the numbers can't work. The message says why</exception>
        private static TuningConfig Build(Dictionary<string, Rational<long>> sets, string whose, string? goal)
        {
            //A copy of the initial set is changed one number at a time
            TuningValues values = TuningValues.Initial with { };
            List<string> warnings = [];
            foreach ((string key, Rational<long> value) in sets)
            {
                PropertyInfo number = Numbers[key];
                number.SetValue(values, value);
                if (TuningValues.TimeNames.Contains(number.Name) && value.Denominator != 1)
                {
                    //A whole-number timeline drops what is after the point, except for the leach time, which RateManagedMeter.LeachTickRate rounds up.
                    //A negative time is refused below, so only times above 0 get here whole
                    bool up = number.Name == nameof(TuningValues.SpilloverLeachTime);
                    long down = value.Numerator / value.Denominator;
                    warnings.Add($"\"{key}\" is {value}, which isn't a whole number, so a whole-number timeline uses {(up ? down + 1 : down)} (rounded {(up ? "up" : "down")})");
                }
            }
            IReadOnlyList<string> problems = values.Problems();
            if (problems.Count > 0)
            {
                throw new FormatException($"{whose} numbers that can't work: {string.Join("; ", problems)}");
            }
            return new TuningConfig(values, sets, warnings, goal);
        }
    }
}
