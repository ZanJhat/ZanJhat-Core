using System.Collections.Generic;
using System.Text;

namespace ZanJhat.Core
{
    /// <summary>
    /// Describes a binding between a CLR property and a positional parameter of a command.
    /// </summary>
    public class CommandParameterDescriptor : CommandInputDescriptor
    {
        public int Order { get; }
        public string Name { get; }

        public CommandParameterDescriptor(
            PropertyDescriptor property,
            int order,
            string name,
            bool isRequired,
            string description,
            IInputConverter converter,
            IReadOnlyList<IInputValidator> validators)
            : base(property, isRequired, description, converter, validators)
        {
            Order = order;
            Name = name;
        }

        public string ToString(bool includeKind)
        {
            var buffer = new StringBuilder();

            if (includeKind)
                buffer.Append("Parameter ");

            if (!IsRequired)
                buffer.Append('[');

            if (IsSequenceBased)
                buffer.Append('<').Append(Name).Append("...>");
            else
                buffer.Append('<').Append(Name).Append('>');

            if (!IsRequired)
                buffer.Append(']');

            return buffer.ToString();
        }

        public override string ToString() => ToString(true);
    }
}
