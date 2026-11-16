using System;

namespace ZanJhat.Core
{
    /// <summary>
    /// Binds a property to a named option/flag of a command (e.g. <c>--yaw</c> or <c>-y</c>).
    /// </summary>
    [AttributeUsage(AttributeTargets.Property, Inherited = true, AllowMultiple = false)]
    public class CommandOptionAttribute : CommandInputAttribute
    {
        /// <summary>
        /// Long option name (e.g. "yaw" for <c>--yaw</c>).Case-insensitive.
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// Short single-character option name (e.g. 'y' for <c>-y</c>). Case-sensitive.
        /// </summary>
        public char? ShortName { get; }

        /// <summary>
        /// Terminal session environment variable used as fallback when the option is not explicitly passed.
        /// </summary>
        public string EnvironmentVariable { get; set; }

        protected CommandOptionAttribute(string name, char? shortName)
        {
            Name = string.IsNullOrWhiteSpace(name) ? null : name.Trim();
            ShortName = shortName;
        }

        public CommandOptionAttribute(string name, char shortName)
            : this(name, (char?)shortName)
        {
        }

        public CommandOptionAttribute(string name)
            : this(name, null)
        {
        }

        public CommandOptionAttribute(char shortName)
            : this(null, (char?)shortName)
        {
        }
    }
}
