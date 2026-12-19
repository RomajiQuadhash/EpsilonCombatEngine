namespace TestMachine
{
    /// <summary>
    /// The scenarios that can be picked from the menu, in two groups: Examples, which each teach one mechanic, and Battles, which are full fights.
    /// They are found in the folder called "scenario", in "Example" and "Battle", one folder each, in the order of their folder names.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    internal sealed class ScenarioMenu
    {
        /// <summary>
        /// The name of the folder the scenarios are in.
        /// </summary>
        public const string RootFolderName = "scenario";
        /// <summary>
        /// The groups, by the name of their folder, in the order the menu shows them.
        /// </summary>
        public static readonly IReadOnlyList<string> Groups = ["Example", "Battle"];
        /// <summary>
        /// Every scenario, group by group, each paired with the name of its group.
        /// </summary>
        public IReadOnlyList<(string Group, Scenario Scenario)> Entries { get; }
        /// <summary>
        /// Folders that looked like scenarios and couldn't be read, with why.
        /// </summary>
        public IReadOnlyList<string> Problems { get; }
        /// <summary>
        /// The name of the file in the scenario folder that explains how to play, shown with h from the menu.
        /// </summary>
        public const string GuideFileName = "How to play.txt";
        /// <summary>
        /// The guide to how to play, or null if the scenario folder has none.
        /// </summary>
        public string? GuidePath { get; }
        private ScenarioMenu(List<(string, Scenario)> entries, List<string> problems, string? guidePath)
        {
            Entries = entries;
            Problems = problems;
            GuidePath = guidePath;
        }
        /// <summary>
        /// Looks for the scenario folder in the working directory and the program's own, and in each folder above them,
        /// so it is found whether the program is run with dotnet run from the repository or from its build folder.
        /// </summary>
        /// <returns>The folder, or null if there is none</returns>
        public static string? FindRoot()
        {
            return FindFolder(RootFolderName);
        }
        /// <summary>
        /// Looks for a folder by name the way FindRoot looks for the scenario folder: in the working directory and the program's own, and in each folder above them.
        /// </summary>
        /// <returns>The folder, or null if there is none</returns>
        public static string? FindFolder(string name)
        {
            return Find(name, Directory.Exists);
        }
        /// <summary>
        /// Looks for a file by name the way FindFolder looks for a folder.
        /// </summary>
        /// <returns>The file, or null if there is none</returns>
        public static string? FindFile(string name)
        {
            return Find(name, File.Exists);
        }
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
        /// Reads every scenario under a root folder. One that can't be read is left out and noted in Problems, so one broken folder doesn't hide the rest.
        /// </summary>
        public static ScenarioMenu Load(string root)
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
            return new ScenarioMenu(entries, problems, File.Exists(guide) ? guide : null);
        }
        /// <summary>
        /// Writes the list of scenarios, group by group, and any folders that couldn't be read.
        /// </summary>
        private void PrintList()
        {
            Console.WriteLine();
            int width = Entries.Count == 0 ? 0 : Entries.Max(entry => entry.Scenario.Name.Length);
            string? group = null;
            for (int i = 0; i < Entries.Count; i++)
            {
                if (Entries[i].Group != group)
                {
                    group = Entries[i].Group;
                    Console.WriteLine();
                    Console.WriteLine(group == "Example" ? "EXAMPLES: each teaches one mechanic, and plays the same way every time. Starting here is recommended for new players." : "BATTLES: full fights, no clean solution. Likely more fun than EXAMPLES once you know the mechanics.");
                }
                //Stars made of characters every console can show: * for each point of difficulty, . for the rest
                string difficulty = Entries[i].Scenario.Difficulty is int rated ? new string('*', rated) + new string('.', 5 - rated) : "     ";
                Console.WriteLine($"  {i + 1,2}. {Entries[i].Scenario.Name.PadRight(width)}  {difficulty}  {Entries[i].Scenario.Description}");
            }
            foreach (string problem in Problems)
            {
                Console.WriteLine($"  (left out: {problem})");
            }
        }
        /// <summary>
        /// Shows the menu and asks for a number, or l to list the scenarios again, o to change the settings first, or h for how to play.
        /// </summary>
        /// <param name="settings">How fights are played, shown under the menu and changed from it</param>
        /// <returns>The scenario picked, or null to quit (also when there is nothing more to read)</returns>
        public Scenario? Ask(PlaySettings settings)
        {
            //The list is written when the menu opens, again after the options screen or the guide, which push it out of sight
            //(in Discord, behind messages of their own), and whenever l asks for it. Not after a line the menu doesn't understand: that would be 25 lines for a typo
            bool listShown = false;
            while (true)
            {
                if (!listShown)
                {
                    PrintList();
                    listShown = true;
                }
                Console.WriteLine();
                Console.WriteLine($"Playing with: {settings.Describe()}");
                //No button for each scenario: there are more than Discord fits in one message, so a scenario is picked by typing its number
                if (DiscordButtons.On)
                {
                    Console.WriteLine("Type a scenario's number to play it.");
                }
                DiscordButtons.Offer([("Scenarios", "l"), ("Options", "o"), .. (GuidePath is null ? new (string, string)[0] : [("How to play", "h")]), ("Quit", "q")]);
                Console.Write($"Pick a number, l to list them again, o for options,{(GuidePath is null ? "" : " h for how to play,")} or q to quit: ");
                string? line = ConsoleLine.Read();
                if (line is null || line.Trim().Equals("q", StringComparison.OrdinalIgnoreCase))
                {
                    return null;
                }
                if (line.Trim().Equals("l", StringComparison.OrdinalIgnoreCase))
                {
                    listShown = false;
                    continue;
                }
                if (line.Trim().Equals("o", StringComparison.OrdinalIgnoreCase))
                {
                    settings.Edit();
                    listShown = false;
                    continue;
                }
                if (line.Trim().Equals("h", StringComparison.OrdinalIgnoreCase) && GuidePath is not null)
                {
                    Console.WriteLine();
                    Console.WriteLine(File.ReadAllText(GuidePath).TrimEnd());
                    listShown = false;
                    continue;
                }
                if (int.TryParse(line.Trim(), out int pick) && pick >= 1 && pick <= Entries.Count)
                {
                    return Entries[pick - 1].Scenario;
                }
                Console.WriteLine($"That isn't a number from 1 to {Entries.Count}.");
            }
        }
    }
}
