using System;

namespace ZanJhat.Core
{
    /// <summary>
    /// Binds a property to a positional parameter of a command.
    /// </summary>
    [AttributeUsage(AttributeTargets.Property, Inherited = true, AllowMultiple = false)]
    public class CommandParameterAttribute : CommandInputAttribute
    {
        /// <summary>
        /// Relative positional order (0, 1, 2...). Lower values appear earlier on the command line.
        /// </summary>
        public int Order { get; }

        /// <summary>
        /// Display name of the parameter in help screens (e.g. "x", "target").
        /// If omitted, inferred in kebab-case from the property name.
        /// </summary>
        public string Name { get; set; }

        public CommandParameterAttribute(int order)
        {
            Order = order;
        }
    }
}
