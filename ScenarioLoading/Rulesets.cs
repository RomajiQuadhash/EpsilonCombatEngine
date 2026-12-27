using Combat;

namespace ScenarioLoading
{
    /// <summary>
    /// The rulesets that can be picked: the files in the "tuning" folder, each named by its file name without ".json".
    /// "initial", the numbers the engine was made with, is always there, with a file or without.
    /// Names joined with + (guard-brittle+bleed-deep) fuse those rulesets into one that makes all their changes, if they change different numbers.
    /// So a ruleset's own name can't have a + in it.
    /// Choosing a ruleset is for testing variants. The final version is meant to hardwire one in.
    /// </summary>
    /// <remarks>copilot rewritten, romaji approved</remarks>
    public sealed class Rulesets
    {
        /// <summary>
        /// The name of the folder the rulesets are in.
        /// </summary>
        public const string FolderName = "tuning";
        /// <summary>
        /// The ruleset with the numbers the engine was made with.
        /// </summary>
        public const string InitialName = "initial";
        /// <summary>
        /// What joins the names of rulesets to be fused.
        /// </summary>
        public const char FuseSeparator = '+';
        private readonly string? _folder;
        /// <summary>
        /// Every ruleset that can be picked, "initial" first and the rest by name.
        /// </summary>
        public IReadOnlyList<string> Names { get; }
        private Rulesets(string? folder, IReadOnlyList<string> names)
        {
            _folder = folder;
            Names = names;
        }
        /// <summary>
        /// Finds the tuning folder the same way the scenario folder is found, and lists what is in it. With no folder there is only "initial".
        /// </summary>
        public static Rulesets Find()
        {
            string? folder = ScenarioCatalog.FindFolder(FolderName);
            IEnumerable<string> files = folder is null ? [] : Directory.GetFiles(folder, "*.json").Select(file => Path.GetFileNameWithoutExtension(file));
            List<string> names = [InitialName, .. files.Where(name => name != InitialName).Order(StringComparer.OrdinalIgnoreCase)];
            return new Rulesets(folder, names);
        }
        /// <summary>
        /// Reads a ruleset by its name, or several joined with + fused into one.
        /// </summary>
        /// <param name="name">Its name, or their names joined with +</param>
        /// <param name="problem">Why it couldn't be read, if it couldn't</param>
        /// <returns>The ruleset, or null if there is none by that name, its file can't be read, or the rulesets named can't be fused</returns>
        public TuningConfig? Load(string name, out string? problem)
        {
            if (!name.Contains(FuseSeparator))
            {
                return LoadOne(name, out problem);
            }
            string[] names = name.Split(FuseSeparator, StringSplitOptions.TrimEntries);
            if (names.Any(part => part.Length == 0))
            {
                problem = $"\"{name}\" has a + with no ruleset on one side of it";
                return null;
            }
            List<(string, TuningConfig)> parts = [];
            foreach (string part in names)
            {
                if (LoadOne(part, out problem) is not TuningConfig ruleset)
                {
                    return null;
                }
                parts.Add((part, ruleset));
            }
            try
            {
                problem = null;
                return TuningConfig.Fuse(parts);
            }
            catch (FormatException e)
            {
                problem = $"Couldn't fuse {name}: {e.Message}";
                return null;
            }
        }
        /// <summary>
        /// What one ruleset is for, for showing next to its name.
        /// </summary>
        /// <param name="name">Its name</param>
        /// <returns>Its goal, or null if it doesn't say or can't be read</returns>
        public string? GoalOf(string name)
        {
            return LoadOne(name, out _)?.Goal;
        }
        /// <summary>
        /// Reads one ruleset by its name.
        /// </summary>
        /// <param name="name">Its name</param>
        /// <param name="problem">Why it couldn't be read, if it couldn't</param>
        /// <returns>The ruleset, or null if there is none by that name or its file can't be read</returns>
        private TuningConfig? LoadOne(string name, out string? problem)
        {
            problem = null;
            string? path = _folder is null ? null : Path.Combine(_folder, name + ".json");
            if (path is null || !File.Exists(path))
            {
                if (name == InitialName)
                {
                    //No file needed for the numbers the engine was made with
                    return TuningConfig.Parse("{}");
                }
                problem = $"There is no ruleset called {name}. The ones there are: {string.Join(", ", Names)}";
                return null;
            }
            try
            {
                return TuningConfig.Load(path);
            }
            catch (Exception e) when (e is FormatException or IOException)
            {
                problem = $"Couldn't read {path}: {e.Message}";
                return null;
            }
        }
    }
}
