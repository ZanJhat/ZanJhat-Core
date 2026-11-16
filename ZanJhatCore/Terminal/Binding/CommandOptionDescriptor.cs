using System;
using System.Collections.Generic;
using System.Text;

namespace ZanJhat.Core
{
    /// <summary>
    /// Describes a binding between a CLR property and a named option of a command.
    /// </summary>
    public class CommandOptionDescriptor : CommandInputDescriptor
    {
        public string Name { get; }
        public char? ShortName { get; }
        public string EnvironmentVariable { get; }

        public bool IsBooleanSwitch =>
            Property.Type == typeof(bool) || Property.Type == typeof(bool?);

        public CommandOptionDescriptor(
            PropertyDescriptor property,
            string name,
            char? shortName,
            string environmentVariable,
            bool isRequired,
            string description,
            IInputConverter converter,
            IReadOnlyList<IInputValidator> validators)
            : base(property, isRequired, description, converter, validators)
        {
            Name = name;
            ShortName = shortName;
            EnvironmentVariable = environmentVariable;
        }

        public bool MatchesName(string name) =>
            !string.IsNullOrWhiteSpace(Name) &&
            string.Equals(Name, name, StringComparison.OrdinalIgnoreCase);

        public bool MatchesShortName(char? shortName) =>
            ShortName.HasValue && ShortName.Value == shortName;

        public bool MatchesIdentifier(string identifier) =>
            !string.IsNullOrEmpty(identifier) &&
            (MatchesName(identifier) || (identifier.Length == 1 && MatchesShortName(identifier[0])));

        public string ToString(
            bool includeKind,
            bool includeBothIdentifiers,
            bool includeValuePlaceholder)
        {
            var buffer = new StringBuilder();

            if (includeKind)
                buffer.Append("Option ");

            if (!IsRequired)
                buffer.Append('[');

            if (includeBothIdentifiers)
            {
                if (ShortName.HasValue)
                    buffer.Append('-').Append(ShortName.Value);

                if (ShortName.HasValue && !string.IsNullOrWhiteSpace(Name))
                    buffer.Append('|');

                if (!string.IsNullOrWhiteSpace(Name))
                    buffer.Append("--").Append(Name);
            }
            else
            {
                if (!string.IsNullOrWhiteSpace(Name))
                    buffer.Append("--").Append(Name);
                else if (ShortName.HasValue)
                    buffer.Append('-').Append(ShortName.Value);
            }

            if (includeValuePlaceholder && !IsBooleanSwitch)
            {
                buffer.Append(' ');
                if (IsSequenceBased)
                    buffer.Append("<values...>");
                else
                    buffer.Append("<value>");
            }

            if (!IsRequired)
                buffer.Append(']');

            return buffer.ToString();
        }

        public override string ToString() => ToString(true, true, true);
    }
}
