using System.Collections.Generic;

namespace ZanJhat.Core
{
    /// <summary>
    /// Configuration for <see cref="TerminalApplication" />.
    /// </summary>
    public class TerminalApplicationConfiguration
    {
        public IReadOnlyList<CommandDescriptor> Commands { get; }
        public string PreviewModeEnvironmentVariable { get; }

        public TerminalApplicationConfiguration(
            IReadOnlyList<CommandDescriptor> commands,
            string previewModeEnvironmentVariable = "ZANJHAT_PREVIEW")
        {
            Commands = commands;
            PreviewModeEnvironmentVariable = previewModeEnvironmentVariable;
        }
    }
}
