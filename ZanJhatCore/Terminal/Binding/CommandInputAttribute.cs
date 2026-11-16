using System;

namespace ZanJhat.Core
{
    /// <summary>
    /// Base attribute for binding a C# property to a command input (parameter or option).
    /// </summary>
    public abstract class CommandInputAttribute : Attribute
    {
        /// <summary>
        /// Description of the input shown in the generated help screen.
        /// </summary>
        public string Description { get; set; }

        /// <summary>
        /// Custom converter type (must implement <see cref="IInputConverter" />).
        /// If null, the built-in converter for the property's CLR type is used automatically.
        /// </summary>
        public Type Converter { get; set; }

        /// <summary>
        /// Custom validator types (each must implement <see cref="IInputValidator" />).
        /// </summary>
        public Type[] Validators { get; set; } = Array.Empty<Type>();

        internal bool? ExplicitIsRequired { get; private set; }

        /// <summary>
        /// Whether this input is required. If not explicitly set, inferred automatically from property type/initializers.
        /// </summary>
        public bool IsRequired
        {
            get => ExplicitIsRequired ?? false;
            set => ExplicitIsRequired = value;
        }
    }
}
