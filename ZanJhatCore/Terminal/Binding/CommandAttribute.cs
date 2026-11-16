using System;

namespace ZanJhat.Core
{
    /// <summary>
    /// Binds a class implementing <see cref="ICommand" /> to a terminal command.
    /// Supports top-level commands (e.g. <c>"tp"</c>) and hierarchical subcommands (e.g. <c>"inv slot info"</c>).
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
    public class CommandAttribute : Attribute
    {
        /// <summary>
        /// Command name (e.g. "tp", "inv slot info"). Null or empty denotes the default root command.
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// Human-readable description displayed in the generated help screen.
        /// </summary>
        public string Description { get; set; }

        /// <summary>
        /// Optional alternative names/shorthands for this command (e.g. "pos", "where").
        /// </summary>
        public string[] Aliases { get; set; } = Array.Empty<string>();

        /// <summary>
        /// Optional category label for grouping commands in help overview (e.g. "World", "Player", "Inventory", "System").
        /// </summary>
        public string Category { get; set; } = "General";

        public CommandAttribute(string name = null)
        {
            Name = name?.Trim();
        }
    }
}
