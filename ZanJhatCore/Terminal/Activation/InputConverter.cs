using System.Collections.Generic;

namespace ZanJhat.Core
{
    /// <summary>
    /// Base class for strongly-typed command input converters.
    /// </summary>
    public abstract class InputConverter<T> : IInputConverter<T>
    {
        public abstract bool CanConvertSequence { get; }

        public abstract T Convert(IReadOnlyList<string> rawValues);

        object IInputConverter.Convert(IReadOnlyList<string> rawValues) => Convert(rawValues);
    }
}
