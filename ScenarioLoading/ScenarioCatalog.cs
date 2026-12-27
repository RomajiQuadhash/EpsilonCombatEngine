namespace ScenarioLoading
{
    /// <summary>Discovers scenario folders and reads their metadata without console interaction.</summary>
    /// <remarks>copilot written, romaji approved</remarks>
    public sealed class ScenarioCatalog
    {
        /// <summary>
        /// Filename of the guide in the scenario root folder. Used only by the console application
        /// </summary>
        public const string GuideFileName = "How to play.txt";
        /// <summary>
        /// What kinds of scenarios exist in the scenario root folder as subfolders, in the order they should be displayed.
        /// Will noy look for scenarios in other folders, even if they exist
        /// </summary>
        public static readonly IReadOnlyList<string> Groups = ["Example", "Battle"];
        /// <summary>
        /// What scenarios to display in the scenario selection menu
        /// </summary>
        public IReadOnlyList<(string Group, Scenario Scenario)> Entries { get; }
        /// <summary>
        /// Any issues encountered while loading the scenarios, such as missing files or invalid metadata. These are not fatal errors, but may indicate problems with the scenario data.
        /// </summary>
        public IReadOnlyList<string> Problems { get; }
        /// <summary>
        /// Where the help file is, if it exists.
        /// </summary>
        public string? GuidePath { get; }

        private ScenarioCatalog(List<(string, Scenario)> entries, List<string> problems, string? guidePath)
        {
            Entries = entries;
            Problems = problems;
            GuidePath = guidePath;
        }
        /// <summary>
        /// Finds the root folder of the scenarios, starting from the root of the project or the AppContext.BaseDirectory
        /// </summary>
        /// <param name="folderName">Provided folder name. Defaults to "scenario"</param>
        /// <returns></returns>
        public static string? FindRoot(string folderName = "scenario") => FindFolder(folderName);
        /// <summary>
        /// Finds a folder by name, starting from the root of the project or the AppContext.BaseDirectory
        /// </summary>
        /// <param name="name">The name of the folder to find</param>
        /// <returns>The path to the folder if found, otherwise null</returns>
        public static string? FindFolder(string name) => Find(name, Directory.Exists);
        /// <summary>
        /// Finds a file by name, starting from the root of the project or the AppContext.BaseDirectory
        /// </summary>
        /// <param name="name">The name of the file to find</param>
        /// <returns>The path to the file if found, otherwise null</returns>
        public static string? FindFile(string name) => Find(name, File.Exists);

        private static string? Find(string name, Func<string, bool> exists)
        {
            foreach (string start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
            {
                for (DirectoryInfo? at = new(start); at is not null; at = at.Parent)
                {
                    string candidate = Path.Combine(at.FullName, name);
                    if (exists(candidate))
                    {
                        return candidate;
                    }
                }
            }
            return null;
        }
        /// <summary>
        /// Loads all the scenarios from the given root folder, returning a ScenarioCatalog containing the loaded scenarios and any problems encountered.
        /// </summary>
        /// <param name="root">The root folder from which to load scenarios</param>
        /// <returns>A ScenarioCatalog containing the loaded scenarios and any problems encountered</returns>
        public static ScenarioCatalog Load(string root)
        {
            List<(string, Scenario)> entries = [];
            List<string> problems = [];
            foreach (string group in Groups)
            {
                string groupFolder = Path.Combine(root, group);
                if (!Directory.Exists(groupFolder))
                {
                    continue;
                }
                foreach (string folder in Directory.GetDirectories(groupFolder).Order(StringComparer.OrdinalIgnoreCase))
                {
                    try
                    {
                        entries.Add((group, Scenario.Load(folder)));
                    }
                    catch (Exception e) when (e is FormatException or IOException)
                    {
                        problems.Add(e.Message);
                    }
                }
            }
            string guide = Path.Combine(root, GuideFileName);
            return new ScenarioCatalog(entries, problems, File.Exists(guide) ? guide : null);
        }
    }
}
