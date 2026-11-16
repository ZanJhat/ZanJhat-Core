using System.Collections.Generic;

namespace ZanJhat.Core
{
    /// <summary>
    /// Describes a binding between a CLR property and a command input (parameter or option).
    /// </summary>
    public abstract class CommandInputDescriptor
    {
        public PropertyDescriptor Property { get; }
        public bool IsRequired { get; }
        public string Description { get; }
        public IInputConverter Converter { get; }
        public IReadOnlyList<IInputValidator> Validators { get; }

        public bool IsSequenceBased => Converter != null && Converter.CanConvertSequence;

        protected CommandInputDescriptor(
            PropertyDescriptor property,
            bool isRequired,
            string description,
            IInputConverter converter,
            IReadOnlyList<IInputValidator> validators)
        {
            Property = property;
            IsRequired = isRequired;
            Description = description;
            Converter = converter;
            Validators = validators ?? new List<IInputValidator>();
        }
    }
}
