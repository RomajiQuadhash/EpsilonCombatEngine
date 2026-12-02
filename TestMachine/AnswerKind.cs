namespace TestMachine
{
    /// <summary>
    /// What kind of answer a player gave when asked to pick from a numbered list on their turn.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    internal enum AnswerKind
    {
        /// <summary>A number was picked: that one is chosen (or 0, to go back)</summary>
        Pick,
        /// <summary>?N: the player wants to know more about N without picking it</summary>
        About,
        /// <summary>? by itself: the player wants to know more about one of them, and hasn't said which yet</summary>
        Which,
        /// <summary>l: the player wants every combatant's lanes drawn as things stand, where that can be asked for</summary>
        Lanes,
        /// <summary>There is nothing more to read (piped input ran out)</summary>
        NothingMore,
    }
}
