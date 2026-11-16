using System.Collections.Generic;

namespace ZanJhat.Core
{
    /// <summary>
    /// Converts raw command-line string argument(s) into a target CLR type.
    /// </summary>
    public interface IInputConverter
    {
        bool CanConvertSequence { get; }
        object Convert(IReadOnlyList<string> rawValues);
    }

    public interface IInputConverter<out T> : IInputConverter
    {
        new T Convert(IReadOnlyList<string> rawValues);
    }
}
