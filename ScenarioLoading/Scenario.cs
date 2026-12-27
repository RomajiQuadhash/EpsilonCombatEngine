namespace ScenarioLoading
{
    /// <summary>
    /// A fight to play, with what the menu says about it: a folder holding the fight's config (fight.json) and about.txt.
    /// about.txt starts with "key: value" lines (name, description, seed, tuning, difficulty), then a blank line, then the tutorial text shown before the fight.
    /// Everything about a scenario is in its folder, so adding one is adding a folder, and the program knows nothing about any of them.
    /// </summary>
    /// <remarks>copilot rewritten, romaji approved</remarks>
    /// <param name="Name">What the menu calls it. The folder's name if about.txt gives none</param>
    /// <param name="Description">One line for the menu</param>
    /// <param name="Seed">The seed it is played with unless --seed says otherwise. Null for a random one</param>
    /// <param name="Tutorial">The text shown before the fight. Empty for none</param>
    /// <param name="FightPath">The fight's config</param>
    /// <param name="Tuning">
    /// The ruleset it was made for, which it is played under unless another is picked: a name, or names joined with + to fuse them. Null for none in particular, which is played under "initial".
    /// An Example names one, since it relies on exact numbers to have its one clean solution
    /// </param>
    /// <param name="Difficulty">How hard it is, from 1 to 5, for the menu. Null for not rated. scenario/Difficulty.md says why each is rated as it is</param>
    public sealed record Scenario(string Name, string Description, int? Seed, string Tutorial, string FightPath, string? Tuning = null, int? Difficulty = null)
    {
        /// <summary>
        /// The config file a scenario folder holds.
        /// </summary>
        public const string FightFileName = "fight.json";
        /// <summary>
        /// The file in a scenario folder with its name, description, seed and tutorial.
        /// </summary>
        public const string AboutFileName = "about.txt";
        /// <summary>
        /// Reads a scenario from its folder. A folder with no about.txt is still a scenario, named after the folder.
        /// </summary>
        /// <exception cref="FormatException">If the folder has no fight.json, or a seed in about.txt isn't a whole number</exception>
        public static Scenario Load(string folder)
        {
            string fightPath = Path.Combine(folder, FightFileName);
            if (!File.Exists(fightPath))
            {
                throw new FormatException($"{folder} has no {FightFileName}");
            }
            string name = Path.GetFileName(Path.TrimEndingDirectorySeparator(folder));
            string description = "";
            int? seed = null;
            string? tuning = null;
            int? difficulty = null;
            string tutorial = "";
            string aboutPath = Path.Combine(folder, AboutFileName);
            if (File.Exists(aboutPath))
            {
                string[] lines = File.ReadAllLines(aboutPath);
                int at = 0;
                //The header is the "key: value" lines up to the first blank one
                for (; at < lines.Length && lines[at].Trim().Length > 0; at++)
                {
                    int colon = lines[at].IndexOf(':');
                    if (colon < 0)
                    {
                        break;
                    }
                    string key = lines[at][..colon].Trim().ToLowerInvariant();
                    string value = lines[at][(colon + 1)..].Trim();
                    switch (key)
                    {
                        case "name":
                            name = value;
                            break;
                        case "description":
                            description = value;
                            break;
                        case "difficulty":
                            difficulty = int.TryParse(value, out int rated) && rated is >= 1 and <= 5 ? rated
                                : throw new FormatException($"The difficulty in {aboutPath} has to be a whole number from 1 to 5, and is {value}");
                            break;
                        case "tuning":
                            tuning = value;
                            break;
                        case "seed":
                            seed = int.TryParse(value, out int given) ? given : throw new FormatException($"The seed in {aboutPath} has to be a whole number, and is {value}");
                            break;
                    }
                }
                tutorial = string.Join(Environment.NewLine, lines.Skip(at)).Trim();
            }
            return new Scenario(name, description, seed, tutorial, fightPath, tuning, difficulty);
        }
    }
}
