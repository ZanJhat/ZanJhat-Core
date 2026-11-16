namespace ZanJhat.Core
{
    /// <summary>
    /// Represents a contextual autocomplete suggestion in the Survivalcraft 2 Terminal UI.
    /// </summary>
    public struct CompletionSuggestion
    {
        /// <summary>
        /// Label shown on the suggestion button/chip (e.g. "/tp", "--yaw", "Creative").
        /// </summary>
        public string DisplayText;

        /// <summary>
        /// Full command line text after applying this completion.
        /// </summary>
        public string ReplacementLine;

        /// <summary>
        /// Short hint or description for the suggestion.
        /// </summary>
        public string Description;
    }
}
