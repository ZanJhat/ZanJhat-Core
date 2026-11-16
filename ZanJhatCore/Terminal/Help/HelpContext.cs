using System.Collections.Generic;

namespace ZanJhat.Core
{
    /// <summary>
    /// Encapsulates all metadata needed to render a CliFx-style help screen for a command.
    /// </summary>
    public class HelpContext
    {
        public TerminalApplicationMetadata Metadata { get; }
        public CommandRootDescriptor Root { get; }
        public CommandDescriptor Command { get; }
        public IReadOnlyDictionary<CommandInputDescriptor, object> CommandDefaultValues { get; }

        public HelpContext(
            TerminalApplicationMetadata metadata,
            CommandRootDescriptor root,
            CommandDescriptor command,
            IReadOnlyDictionary<CommandInputDescriptor, object> commandDefaultValues)
        {
            Metadata = metadata;
            Root = root;
            Command = command;
            CommandDefaultValues = commandDefaultValues ?? new Dictionary<CommandInputDescriptor, object>();
        }
    }
}
