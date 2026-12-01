using Combat;

namespace TestMachine
{
    /// <summary>
    /// The rulesets that can be picked: the files in the "tuning" folder, each named by its file name without ".json".
    /// "initial", the numbers the engine was made with, is always there, with a file or without.
    /// Choosing a ruleset is for testing variants. The final version is meant to hardwire one in.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    internal sealed class Rulesets
    {
        /// <summary>
        /// The name of the folder the rulesets are in.
        /// </summary>
        public const string FolderName = "tuning";
        /// <summary>
        /// The ruleset with the numbers the engine was made with.
        /// </summary>
        public const string InitialName = "initial";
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
            string? folder = ScenarioMenu.FindFolder(FolderName);
            IEnumerable<string> files = folder is null ? [] : Directory.GetFiles(folder, "*.json").Select(file => Path.GetFileNameWithoutExtension(file));
            List<string> names = [InitialName, .. files.Where(name => name != InitialName).Order(StringComparer.OrdinalIgnoreCase)];
            return new Rulesets(folder, names);
        }
        /// <summary>
        /// Reads a ruleset by its name.
        /// </summary>
        /// <param name="name">Its name</param>
        /// <param name="problem">Why it couldn't be read, if it couldn't</param>
        /// <returns>The ruleset, or null if there is none by that name or its file can't be read</returns>
        public TuningConfig? Load(string name, out string? problem)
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
