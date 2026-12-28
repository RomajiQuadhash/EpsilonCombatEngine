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
        /// The kind of picture whose lines are text with ANSI colors, to be drawn as a terminal would show them.
        /// </summary>
        public const string Ansi = "ansi";
        /// <summary>
        /// The line after a picture's lines.
        /// </summary>
        public const string End = "[/image]";
        private const char Escape = '\u001b';
        /// <summary>
        /// The ANSI color code for going back to no colors. Like the ones below it is fixed by the ANSI standard, which every terminal follows,
        /// and it says which color: none of them has anything to do with the times or sizes in what is drawn.
        /// </summary>
        private const int NoColors = 0;
        /// <summary>
        /// The ANSI color code of the first color, black, for the characters. The other seven follow it: 30 to 37.
        /// </summary>
        private const int FirstTextColor = 30;
        /// <summary>
        /// The ANSI color code of the first color, black, for what is behind the characters: 40 to 47.
        /// </summary>
        private const int FirstBackgroundColor = 40;
        /// <summary>
        /// How much higher a bright color's code is than the same color's normal one: 90 to 97 for the characters and 100 to 107 behind them.
        /// </summary>
        private const int BrightStep = 60;
        /// <summary>
        /// How many colors there are of each kind, normal and bright. A console's colors are numbered the same way: the eight dark ones, then the eight bright.
        /// </summary>
        private const int ColorsOfAKind = 8;
        /// <summary>
        /// Starts a picture, if --discord is on. Every line written until Finish is part of it.
        /// </summary>
        public static void Begin(string kind = Ansi)
        {
            if (DiscordButtons.On)
            {
                //No | in it, so it can't be taken for a line of buttons
                Console.WriteLine($"[image:{kind}]");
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
                Console.Write($"{Escape}[{NoColors};{Code(text, FirstTextColor)}{(background is ConsoleColor behind ? $";{Code(behind, FirstBackgroundColor)}" : "")}m");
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
                Console.Write($"{Escape}[{NoColors}m");
                return;
            }
            Console.ResetColor();
        }
        /// <summary>
        /// A console color's ANSI code. The two number their colors differently: a console counts blue, green, red and ANSI red, green, blue,
        /// so the first and third bits change places.
        /// </summary>
        /// <param name="color">One of the supported colors</param>
        /// <param name="first">FirstTextColor or FirstBackgroundColor, for which of the two the code is to set</param>
        private static int Code(ConsoleColor color, int first)
        {
            int console = (int)color;
            bool bright = console >= ColorsOfAKind;
            int ansi = ((console & 1) << 2) | (console & 2) | ((console & 4) >> 2);
            return first + ansi + (bright ? BrightStep : 0);
        }
    }
}
