using System.Collections.Generic;
using System.Linq;

namespace ZanJhat.Core
{
    /// <summary>
    /// Represents a parsed option and its associated argument values from the command line.
    /// </summary>
    public class ParsedOption
    {
        public string Identifier { get; }
        public IReadOnlyList<string> Values { get; }

        public ParsedOption(string identifier, IReadOnlyList<string> values)
        {
            Identifier = identifier;
            Values = values ?? new List<string>();
        }

        public override string ToString()
        {
            string prefix = Identifier.Length == 1 ? "-" : "--";
            if (Values.Count == 0)
                return $"{prefix}{Identifier}";
            return $"{prefix}{Identifier} {string.Join(" ", Values.Select(v => $"<{v}>"))}";
        }
    }
}
