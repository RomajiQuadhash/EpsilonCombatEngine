namespace TestMachine
{
    /// <summary>
    /// Reads a line of input. When the input comes from a program and not a keyboard, nothing else ends the prompt's line, so this does:
    /// with --discord just a line ending, since EpsilonDiscordHolder already shows the player's message, and when piped in the line itself,
    /// so a log of a scripted run shows what was picked.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    internal static class ConsoleLine
    {
        /// <summary>
        /// Reads a line, and ends the prompt's line if the input isn't a keyboard: with the line itself when piped in, with nothing more with --discord.
        /// </summary>
        /// <returns>The line, or null if there is nothing more to read</returns>
        public static string? Read()
        {
            string? line = Console.ReadLine();
            if (line is not null && Console.IsInputRedirected)
            {
                Console.WriteLine(DiscordButtons.On ? "" : line);
            }
            return line;
        }
    }
}
