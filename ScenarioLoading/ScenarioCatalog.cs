namespace ScenarioLoading
{
    /// <summary>Discovers scenario folders and reads their metadata without console interaction.</summary>
    /// <remarks>copilot written, romaji approved</remarks>
    public sealed class ScenarioCatalog
    {
        public const string RootFolderName = "scenario";
        public const string GuideFileName = "How to play.txt";
        public static readonly IReadOnlyList<string> Groups = ["Example", "Battle"];

        public IReadOnlyList<(string Group, Scenario Scenario)> Entries { get; }
        public IReadOnlyList<string> Problems { get; }
        public string? GuidePath { get; }

        private ScenarioCatalog(List<(string, Scenario)> entries, List<string> problems, string? guidePath)
        {
            Entries = entries;
            Problems = problems;
            GuidePath = guidePath;
        }

        public static string? FindRoot() => FindFolder(RootFolderName);

        public static string? FindFolder(string name) => Find(name, Directory.Exists);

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
