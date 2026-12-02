using Combat;
using CoreMetrics;
using Rationalz;
using System.Reflection;
using System.Text.Json;

namespace TestMachine
{
    /// <summary>
    /// A ruleset read from JSON: a set of the numbers that tune how battles feel (TuningValues), kept in a file so variants can be tried without a build.
    /// A file only says what it changes. Everything it leaves out is the initial number.
    /// Being able to choose a ruleset is for testing. The final version is meant to hardwire one in.
    /// </summary>
    /// <remarks>
    /// The file is one object. Its keys are the names of TuningValues' numbers with a small first letter (guardHealDuration, firstTurnDelay),
    /// and each value is an exact number: a whole number, a decimal, or a fraction in a string ("1/2"). It can have // comments and trailing commas, like a fight's config.
    /// A key that isn't one of those is refused, so a misspelled one doesn't silently do nothing.
    /// It isn't part of a fight's config: a ruleset is the same for every fight played under it, and a fight's config says what is in that one fight.
    /// It is here and not in Combat since choosing the tuning is up to whatever runs the fights, before it builds them: the engine never sets it.
    /// Claude written, Romaji approved
    /// </remarks>
    internal sealed class TuningConfig
    {
        /// <summary>
        /// The numbers the file comes to.
        /// </summary>
        public TuningValues Values { get; }
        /// <summary>
        /// Things in the file that work but may not do what was meant: a length of time that isn't a whole number, which a whole-number timeline cuts down.
        /// </summary>
        public IReadOnlyList<string> Warnings { get; }
        private TuningConfig(TuningValues values, IReadOnlyList<string> warnings)
        {
            Values = values;
            Warnings = warnings;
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
                //Every number a ruleset can set, by its key. A copy of the initial set is changed one number at a time.
                Dictionary<string, PropertyInfo> numbers = typeof(TuningValues).GetProperties(BindingFlags.Public | BindingFlags.Instance)
                    .Where(property => property.PropertyType == typeof(Rational<long>) && property.CanWrite)
                    .ToDictionary(property => char.ToLowerInvariant(property.Name[0]) + property.Name[1..]);
                TuningValues values = TuningValues.Initial with { };
                List<string> warnings = [];
                foreach (JsonProperty entry in document.RootElement.EnumerateObject())
                {
                    if (!numbers.TryGetValue(entry.Name, out PropertyInfo? number))
                    {
                        throw new FormatException($"A ruleset has no number called \"{entry.Name}\". The ones it has are {string.Join(", ", numbers.Keys)}");
                    }
                    string text = entry.Value.ValueKind switch
                    {
                        JsonValueKind.Number => entry.Value.GetRawText(),
                        JsonValueKind.String => entry.Value.GetString()!,
                        _ => throw new FormatException($"\"{entry.Name}\" has to be a number or a fraction in a string, and is {entry.Value.GetRawText()}"),
                    };
                    Rational<long> value = CombatConfig.ParseExact(text)
                        ?? throw new FormatException($"\"{entry.Name}\" has to be a number or a fraction such as \"7/10\", and is {entry.Value.GetRawText()}");
                    number.SetValue(values, value);
                    if (TuningValues.TimeNames.Contains(number.Name) && value.Denominator != 1)
                    {
                        warnings.Add($"\"{entry.Name}\" is {value}, which isn't a whole number: on a whole-number timeline it is cut down to one");
                    }
                }
                IReadOnlyList<string> problems = values.Problems();
                if (problems.Count > 0)
                {
                    throw new FormatException($"The ruleset has numbers that can't work: {string.Join("; ", problems)}");
                }
                return new TuningConfig(values, warnings);
            }
        }
    }
}
