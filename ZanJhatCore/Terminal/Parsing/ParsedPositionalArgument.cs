namespace ZanJhat.Core
{
    /// <summary>
    /// Represents a parsed positional argument from the command line.
    /// </summary>
    public class ParsedPositionalArgument
    {
        public string Value { get; }

        public ParsedPositionalArgument(string value)
        {
            Value = value;
        }

        public override string ToString() => $"<{Value}>";
    }
}
