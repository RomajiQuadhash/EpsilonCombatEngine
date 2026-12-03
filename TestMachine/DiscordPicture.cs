namespace TestMachine
{
    /// <summary>
    /// With --discord, lines that should be shown as a picture are written between two marker lines, for EpsilonDiscordHolder to draw and post as an image:
    /// a phone wraps a wide code block, and a picture is made smaller to fit instead.
    /// Colors are also written here, since a console's colors are set on the console and never reach a program that reads the output.
    /// With --discord they are written into the text as ANSI escape codes, which the bot draws. Without it they are set on the console as before.
    /// TestMachine/Discord.md is the format, for whoever changes the bot.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    internal static class DiscordPicture
    {
        /// <summary>
        /// The line before a picture's lines. What follows the colon is how the lines are to be read: as text with ANSI colors.
        /// It has no | in it, so it can't be taken for a line of buttons.
        /// </summary>
        public const string Start = "[image:ansi]";
        /// <summary>
        /// The line after a picture's lines.
        /// </summary>
        public const string End = "[/image]";
        private const char Escape = '\u001b';
        /// <summary>
        /// Starts a picture, if --discord is on. Every line written until Finish is part of it.
        /// </summary>
        public static void Begin()
        {
            if (DiscordButtons.On)
            {
                Console.WriteLine(Start);
            }
        }
        /// <summary>
        /// Ends a picture, if --discord is on.
        /// </summary>
        public static void Finish()
        {
            if (DiscordButtons.On)
            {
                Console.WriteLine(End);
            }
        }
        /// <summary>
        /// Sets the colors of what is written next, in place of any set before.
        /// </summary>
        /// <param name="text">The color of the characters</param>
        /// <param name="background">The color behind them, or null for the console's own</param>
        public static void Paint(ConsoleColor text, ConsoleColor? background = null)
        {
            if (DiscordButtons.On)
            {
                //Back to no colors first, as below, so a background from before doesn't carry on
                Console.Write($"{Escape}[0;{Code(text, false)}{(background is ConsoleColor behind ? $";{Code(behind, true)}" : "")}m");
                return;
            }
            //Reset first, so a console with a light background keeps it where none is given
            Console.ResetColor();
            if (background is ConsoleColor color)
            {
                Console.BackgroundColor = color;
            }
            Console.ForegroundColor = text;
        }
        /// <summary>
        /// Goes back to no colors.
        /// </summary>
        public static void Unpaint()
        {
            if (DiscordButtons.On)
            {
                Console.Write($"{Escape}[0m");
                return;
            }
            Console.ResetColor();
        }
        /// <summary>
        /// A console color's ANSI code. The two number their colors differently: a console counts blue, green, red and ANSI red, green, blue,
        /// so the first and third bits change places. The bright ones are 60 higher.
        /// </summary>
        private static int Code(ConsoleColor color, bool background)
        {
            int console = (int)color;
            int ansi = ((console & 1) << 2) | (console & 2) | ((console & 4) >> 2);
            return (background ? 40 : 30) + ansi + (console >= 8 ? 60 : 0);
        }
    }
}
