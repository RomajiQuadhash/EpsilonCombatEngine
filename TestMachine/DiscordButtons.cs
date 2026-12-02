namespace TestMachine
{
    /// <summary>
    /// With --discord, every place the program waits for input first writes a line of buttons, [name|key], for EpsilonDiscordHolder to turn into Discord buttons:
    /// pressing one sends its key as the player's line. Without --discord nothing is written, so a player at a terminal never sees them.
    /// TestMachine/Discord.md is the format, for whoever changes the bot.
    /// </summary>
    /// <remarks>
    /// It is only a command line flag and not an option on the options screen, since it is for the bot, which starts the program, and not for a player.
    /// Claude written, Romaji approved
    /// </remarks>
    internal static class DiscordButtons
    {
        /// <summary>
        /// True if the program was started with --discord.
        /// </summary>
        public static bool On { get; set; }
        /// <summary>
        /// Writes one line holding only the buttons, if --discord is on. A name loses any [, ] or |, which would break the line apart.
        /// </summary>
        /// <param name="buttons">Each button's name, as it should show, and the key it sends</param>
        public static void Offer(IEnumerable<(string Name, string Key)> buttons)
        {
            if (!On)
            {
                return;
            }
            static string Clean(string text) => text.Replace('[', '(').Replace(']', ')').Replace('|', '/').Trim();
            List<string> written = [.. buttons.Select(button => $"[{Clean(button.Name)}|{Clean(button.Key)}]")];
            if (written.Count > 0)
            {
                Console.WriteLine(string.Join(" ", written));
            }
        }
        /// <summary>
        /// The one button for a "Press Enter" moment. Discord won't send an empty message, and any line will do there, so it sends a dot.
        /// </summary>
        public static void OfferContinue(string name = "Continue")
        {
            Offer([(name, ".")]);
        }
    }
}
